using Simulacao.Conteudo;

namespace Simulacao.Colonia;

// Postos de trabalho: montagem, abastecimento e produção.
public sealed partial class Colonia
{
    private const int TicksEntreOrganizacoes = 10;

    /// <summary>O que uma célula de posto aceita. Meta é quantos a colônia tenta manter ali.</summary>
    private readonly record struct Lugar(string Tipo, bool Entrada, int Meta, Posto? Posto = null);

    private readonly List<Posto> _postos = [];
    private readonly Dictionary<Celula, Lugar> _lugares = [];

    // Reaproveitados a cada organização.
    private readonly HashSet<Item> _comTarefa = [];
    private readonly Dictionary<Celula, int> _aCaminho = [];

    public IReadOnlyList<Posto> Postos => _postos;

    /// <summary>Marca um posto com o canto na célula. Devolve null se o lugar não for plano e livre.</summary>
    public Posto? CriarPosto(string tipo, Celula canto, bool girado = false) =>
        Colocar(new Posto(_proximoId++, _catalogos!.Postos[tipo], canto) { Girado = girado && _catalogos.Postos[tipo].Porta is not null });

    private Posto? Colocar(Posto posto)
    {
        foreach (var (c, _) in posto.Celulas())
            if (!_navegacao.PodeFicar(c) || !_navegacao.Cheio(c.X, c.Y - 1, c.Z) || Mundo.SubidaSob(c) is not null || _lugares.ContainsKey(c) || _obras.ContainsKey(c)) return null;
        // O vão precisa estar livre até em cima, e ninguém pode ter marcado um bloco ali.
        foreach (var c in posto.Vao())
            for (var y = c.Y + 1; y < c.Y + posto.Tipo.Porta!.Altura; y++)
                if (_navegacao.Cheio(c.X, y, c.Z) || _obras.ContainsKey(c with { Y = y })) return null;

        foreach (var (c, _) in posto.Celulas()) TirarPlanta(c);
        _postos.Add(posto);
        DefinirLugares(posto);
        return posto;
    }

    /// <summary>Desfaz o posto e devolve o material da montagem. O que estava nele fica no chão.</summary>
    public void RemoverPosto(Posto posto)
    {
        if (!posto.Tipo.Fixo) Retirar(posto);
    }

    private void Retirar(Posto posto, float devolve = 1f)
    {
        if (!_postos.Remove(posto)) return;
        foreach (var (c, _) in posto.Celulas())
        {
            _lugares.Remove(c);
            if (!_navegacao.TemObstaculo(c)) continue;
            _navegacao.TirarObstaculo(c);
            _buscador.AoMudarBloco(c.X, c.Y, c.Z);
        }
        CancelarAutomaticas(t => t.Posto == posto || posto.Celulas().Any(p => p.Celula == t.Destino));
        TestarDeNovo(m => m is Motivo.PlantaEmCima or Motivo.SemCaminho or Motivo.SemEspaco);
        if (!posto.Pronto) return;
        foreach (var (tipo, quantos) in posto.Tipo.Custo ?? [])
            if ((int)(quantos * devolve) is > 0 and var volta) CriarItem(tipo, posto.Canto, volta);
    }

    /// <summary>Troca o que o posto produz. O trabalho em andamento para, e o material que não serve mais sai do posto.</summary>
    public void EscolherReceita(Posto posto, int qual)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)qual, (uint)posto.Tipo.Opcoes.Count);
        if (posto.Tipo.SobEncomenda) throw new ArgumentException("Este posto usa a fila de encomendas.", nameof(posto));
        if (posto.Escolhida == qual || !_postos.Contains(posto)) return;
        posto.Escolhida = qual;
        if (!posto.Pronto) return;
        CancelarAutomaticas(t => t.Posto == posto);
        DefinirLugares(posto);
        ReverTarefasDeItens();
    }

    private void DesfazerPostoSobre(int x, int y, int z)
    {
        var lugar = new Celula(x, y + 1, z);
        if (!_lugares.ContainsKey(lugar) || _navegacao.Cheio(x, y, z)) return;
        var posto = _postos.Find(p => p.Celulas().Any(c => c.Celula == lugar))!;
        Retirar(posto);
        if (posto.Tipo.Fixo) _semChao.Add(posto);
    }

    private bool EmEntrada(Celula c) => _lugares.TryGetValue(c, out var lugar) && lugar.Entrada;

    /// <summary>
    /// Diz o que cada célula aceita na etapa atual. Na montagem, os itens do custo ocupam os lugares
    /// em ordem; depois vale a planta do posto, e o corpo vira obstáculo.
    /// </summary>
    private void DefinirLugares(Posto posto)
    {
        var custo = new Queue<KeyValuePair<string, int>>(posto.Pronto ? [] : posto.Receita.Entra);
        var entradas = new List<Celula>();
        var saidas = new List<Celula>();
        var assentos = new List<Celula>();
        foreach (var (c, tipo) in posto.Celulas())
        {
            var lugar = new Lugar("", false, 0);
            if (tipo == TipoPosto.Corpo)
            {
                if (posto.Pronto) _navegacao.PorObstaculo(c);
            }
            else if (posto.Pronto && tipo is TipoPosto.Assento or TipoPosto.Leito or TipoPosto.Vao)
            {
                if (tipo == TipoPosto.Assento) assentos.Add(c);
            }
            else if (posto.Pronto)
            {
                var receitaDoLugar = posto.Tipo.SobEncomenda && tipo == TipoPosto.Saida ? posto.Tipo.Opcoes[posto.Escolhida] : posto.Receita;
                if (TipoPosto.ItemDoLugar(tipo, receitaDoLugar) is { } aceito)
                {
                    var entra = posto.Receita.Entra.TryGetValue(aceito, out var pede);
                    // Forja e encomendas guardam só uma rodada: o restante continua disponível à colônia.
                    lugar = new Lugar(aceito, entra, (posto.Receita.Nasce || posto.Tipo.SobEncomenda) && entra ? pede : Pilha(aceito), posto);
                    (lugar.Entrada ? entradas : saidas).Add(c);
                }
            }
            else if (custo.TryDequeue(out var parte))
            {
                lugar = new Lugar(parte.Key, true, parte.Value);
                entradas.Add(c);
            }
            _lugares[c] = lugar;
        }
        (posto.Entradas, posto.Saidas, posto.Assentos) = (entradas, saidas, assentos);

        CancelarAutomaticas(t => t.Item is not null && _lugares.TryGetValue(t.Destino, out var l) && l.Tipo != t.Item.Tipo);
        foreach (var (c, _) in posto.Celulas())
        {
            _buscador.AoMudarBloco(c.X, c.Y, c.Z);
            if (!_itensNoChao.TryGetValue(c, out var item) || item.Tipo == _lugares[c].Tipo) continue;
            _itensNoChao.Remove(c);
            PorNoChao(item, c);
            if (_reservas.DonoDoItem(item)?.Executor is { } gelmo) BuscarCaminho(gelmo);
        }
    }

    private void CancelarAutomaticas(Func<Tarefa, bool> quais)
    {
        for (var i = _tarefas.Count - 1; i >= 0; i--)
            if (_tarefas[i] is { Automatica: true, Estado: not EstadoTarefa.Concluida } t && quais(t)) Cancelar(t);
    }

    private int Estoque(Posto posto, string tipo)
    {
        var total = 0;
        foreach (var c in posto.Entradas)
            if (ItemEm(c) is { } monte && monte.Tipo == tipo) total += monte.Quantidade;
        return total;
    }

    /// <summary>Quantas vezes dá para fazer a receita com o que já está no posto.</summary>
    private int Rodadas(Posto posto)
    {
        var rodadas = int.MaxValue;
        foreach (var (tipo, quantos) in posto.Receita.Entra) rodadas = Math.Min(rodadas, Estoque(posto, tipo) / quantos);
        return rodadas;
    }

    private Celula? SaidaLivre(Posto posto)
    {
        foreach (var c in posto.Saidas)
            if (Cabe(c, posto.Receita.Sai!)) return c;
        return null;
    }

    private Motivo ImpedimentoDeProducao(Posto posto)
    {
        if (posto.Pronto && posto.Tipo.SobEncomenda && posto.Encomendas.Count == 0) return Motivo.ItemIndisponivel;
        if (posto.Ponte is { } ponte && Tracar(ponte.A, ponte.B, []) != ProblemaDePonte.Nenhum) return Motivo.PonteObstruida;
        var emAndamento = 0;
        foreach (var t in _tarefas)
            if (t.Posto == posto && t.Ativa) emAndamento++;
        if (Rodadas(posto) <= emAndamento) return Motivo.ItemIndisponivel;
        if (posto.Receita.Nasce) return ImpedimentoDoNascimento(posto);
        return posto.Pronto && SaidaLivre(posto) is null ? Motivo.EstradoCheio : Motivo.Nenhum;
    }

    private void TerminarProducao(Tarefa tarefa)
    {
        var posto = tarefa.Posto!;
        var receita = posto.Receita;
        var saida = posto.Pronto && !receita.Nasce ? SaidaLivre(posto) : posto.Canto;
        if (posto.Ponte is { } plano && Tracar(plano.A, plano.B, []) != ProblemaDePonte.Nenhum)
        {
            Bloquear(tarefa, Motivo.PonteObstruida);
            return;
        }
        if (Rodadas(posto) == 0 || saida is null)
        {
            Bloquear(tarefa, saida is null ? Motivo.EstradoCheio : Motivo.ItemIndisponivel);
            return;
        }
        if (receita.Nasce && ImpedimentoDoNascimento(posto) is var impedimento and not Motivo.Nenhum)
        {
            Bloquear(tarefa, impedimento);
            return;
        }

        Concluir(tarefa);
        foreach (var (tipo, quantos) in receita.Entra)
        {
            var falta = quantos;
            foreach (var c in posto.Entradas)
            {
                if (falta == 0) break;
                if (ItemEm(c) is not { } monte || monte.Tipo != tipo) continue;
                var gasto = Math.Min(falta, monte.Quantidade);
                monte.Quantidade -= gasto;
                falta -= gasto;
                if (monte.Quantidade == 0) Remover(monte);
            }
        }

        if (receita.Nasce)
        {
            _nascimentos.Add(posto.Entradas[0]);
            return;
        }
        if (posto.Pronto)
        {
            CriarItem(receita.Sai!, saida.Value, receita.Quantidade);
            if (posto.Tipo.SobEncomenda)
            {
                var pedido = posto._encomendas[0];
                if (--pedido.Restante == 0)
                {
                    posto._encomendas.RemoveAt(0);
                    AtualizarEncomenda(posto);
                }
                else Escalar(posto);
            }
            return;
        }
        if (posto.Ponte is { } ponte)
        {
            RemoverPosto(posto);
            AbrirPonte(ponte);
            return;
        }
        foreach (var (c, lugar) in posto.Celulas())
            if (lugar == TipoPosto.Canteiro) _lugares.Remove(c);
        posto.Pronto = true;
        DefinirLugares(posto);
        if (posto.Trancada) FecharVao(posto);
        ReverTarefasDeItens();
    }

    /// <summary>Cria as tarefas automáticas: abastecer os postos e trabalhar neles.</summary>
    private void Organizar()
    {
        CuidarDaPlantacao();
        DevolverCoracao();
        if (_postos.Count == 0) return;

        CancelarAutomaticas(t => !t.Ativa && t.Tipo switch
        {
            TipoTarefa.Produzir => Rodadas(t.Posto!) == 0 || t.Posto!.Impedimento != Motivo.Nenhum,
            TipoTarefa.Levar => t.Item is not { Carregador: null, VestidoPor: null, Quantidade: > 0 } item || EmEntrada(item.Celula) || !Recebe(t.Destino, item) || EmForjaParada(t.Destino),
            _ => false,
        });

        _comTarefa.Clear();
        _aCaminho.Clear();
        foreach (var t in _tarefas)
        {
            if (t.Item is null || t.Estado == EstadoTarefa.Concluida) continue;
            _comTarefa.Add(t.Item);
            if (t.Tipo == TipoTarefa.Levar) _aCaminho[t.Destino] = _aCaminho.GetValueOrDefault(t.Destino) + Viagem(t.Item);
        }

        foreach (var posto in _postos) Escalar(posto);

        // Abastecer cria tarefas, mas não muda a lista de itens.
        foreach (var item in _itens)
        {
            if (!Disponivel(item) || _comTarefa.Contains(item)) continue;
            var guardado = _lugares.TryGetValue(item.Celula, out var atual) && atual.Tipo == item.Tipo;
            if (guardado && atual.Entrada && !EmForjaParada(item.Celula)) continue;
            if (LugarQuePrecisa(item, guardado) is not { } destino) continue;
            _aCaminho[destino] = _aCaminho.GetValueOrDefault(destino) + Viagem(item);
            Registrar(TipoTarefa.Levar, destino, item, null, true);
        }
    }

    private int Viagem(Item item) => Math.Min(item.Quantidade, _tiposDeItem?[item.Tipo].Carga ?? 1);

    /// <summary>Quem produz tem preferência; saída de posto só recebe o que está solto pelo chão.</summary>
    private Celula? LugarQuePrecisa(Item item, bool guardado)
    {
        Celula? melhor = null;
        var menor = float.MaxValue;
        foreach (var (c, lugar) in _lugares)
        {
            // Saída sob encomenda guarda apenas o que a própria bancada produziu, sem recolher peças do chão.
            if (lugar is { Entrada: false, Posto.Tipo.SobEncomenda: true }) continue;
            if (lugar.Tipo != item.Tipo || (guardado && !lugar.Entrada) || lugar is { Entrada: true, Posto.Impedimento: not Motivo.Nenhum }) continue;
            var previsto = (ItemEm(c)?.Quantidade ?? 0) + _aCaminho.GetValueOrDefault(c);
            if (previsto >= lugar.Meta || previsto + Viagem(item) > Pilha(item.Tipo)) continue;
            var distancia = Navegacao.Distancia(item.Celula, c) + (lugar.Entrada ? 0f : 10000f);
            if (distancia < menor) (melhor, menor) = (c, distancia);
        }
        return melhor;
    }

    private void Escalar(Posto posto)
    {
        if (posto is { Pronto: true, Tipo.SobEncomenda: true } && posto.Encomendas.Count == 0)
        {
            posto.Falta = null;
            posto.Impedimento = Motivo.Nenhum;
            posto.EmUso = false;
            return;
        }
        posto.Falta = null;
        foreach (var (tipo, quantos) in posto.Receita.Entra)
            if (Estoque(posto, tipo) is var ha && ha < quantos)
            {
                posto.Falta = (tipo, quantos - ha);
                break;
            }

        var tarefas = 0;
        posto.EmUso = false;
        foreach (var t in _tarefas)
        {
            if (t.Posto != posto || t.Estado == EstadoTarefa.Concluida) continue;
            tarefas++;
            posto.EmUso |= t.Ativa;
        }
        if (posto is { Pronto: true, Tipo.Receita: null }) return;
        posto.Impedimento = posto.Receita.Nasce ? ImpedimentoDoNascimento(posto) : Motivo.Nenhum;
        if (posto is { Pronto: true, Tipo.SobEncomenda: true } && SaidaLivre(posto) is null) posto.Impedimento = Motivo.EstradoCheio;
        if (posto.Impedimento != Motivo.Nenhum) return;
        for (var vagas = Math.Min(posto.Pronto ? posto.Tipo.Vagas : 1, Rodadas(posto)); tarefas < vagas; tarefas++)
            Registrar(TipoTarefa.Produzir, posto.Entradas[tarefas % posto.Entradas.Count], null, null, true, posto.Receita.Acao, posto);
    }
}
