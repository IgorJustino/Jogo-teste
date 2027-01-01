using Simulacao.Conteudo;

namespace Simulacao.Colonia;

// Postos de trabalho: montagem, abastecimento e produção.
public sealed partial class Colonia
{
    private const int TicksEntreOrganizacoes = 10;
    // Quantos blocos a mais vale andar até um lugar quase cheio.
    private const float AtracaoDoCheio = 10f, EsperaDoVazio = 60f;

    /// <summary>O que uma célula de posto aceita. Meta é quantos a colônia tenta manter ali.</summary>
    private readonly record struct Lugar(string Tipo, bool Entrada, int Meta, Posto? Posto = null, bool NaMaquina = false, bool NoCorpo = false, bool Abrigo = false, string[]? Aceita = null);

    private readonly List<Posto> _postos = [];
    private readonly Dictionary<Celula, Lugar> _lugares = [];

    // Reaproveitados a cada organização.
    private readonly HashSet<Item> _comTarefa = [];
    private readonly Dictionary<Celula, int> _aCaminho = [];
    private readonly List<Celula> _cheios = [];
    private readonly List<Celula> _emVolta = [];

    public IReadOnlyList<Posto> Postos => _postos;

    /// <summary>Marca um posto com o canto na célula. Devolve null se o lugar não for plano e livre, se for longe demais (ver LongeDe) ou se a árvore-mãe não sustentar mais um (ver NoLimite).</summary>
    public Posto? CriarPosto(string tipo, Celula canto, bool girado = false, int giro = 0) =>
        LongeDe(tipo, canto) is not null || NoLimite(tipo) ? null : PorNoSetor(Colocar(new Posto(_proximoId++, _catalogos!.Postos[tipo], canto) { Girado = girado && SoVira(_catalogos.Postos[tipo]), Giro = SoVira(_catalogos.Postos[tipo]) ? 0 : giro & 3 }));

    /// <summary>Porta só tem as duas direções do muro, e a lanterna, em pé ou pendurada. O resto gira para os quatro lados.</summary>
    public static bool SoVira(TipoPosto tipo) => tipo is { Porta: not null } or { Enfeite.Luz: not null };

    private Posto? Colocar(Posto posto)
    {
        if (posto.Tipo.Ala is { } outra) posto.Juntar(new Posto(_proximoId++, _catalogos!.Postos[outra], posto.Canto) { Giro = posto.Giro });
        foreach (var (c, _) in posto.Celulas().Concat(posto.Ala?.Celulas() ?? []))
            if (!_navegacao.PodeFicar(c) || !_navegacao.Cheio(c.X, c.Y - 1, c.Z) || Mundo.SubidaSob(c) is not null || _lugares.ContainsKey(c) || _obras.ContainsKey(c) || NoTrilho(c)) return null;
        if (posto.Pendurada && TetoDe(posto.Canto) is null) return null;
        if (ParedeNoMeio(posto) || (posto.Ala is { } anexo && ParedeNoMeio(anexo))) return null;
        // O cristal da sentinela precisa de espaço em cima do pé.
        if (posto.Tipo.Sentinela is { } sentinela)
            for (var y = posto.Canto.Y + 1; y <= posto.Canto.Y + sentinela.Altura; y++)
                if (_navegacao.Cheio(posto.Canto.X, y, posto.Canto.Z) || _obras.ContainsKey(posto.Canto with { Y = y })) return null;
        // O vão precisa estar livre até em cima, e ninguém pode ter marcado um bloco ali.
        foreach (var c in posto.Vao())
            for (var y = c.Y + 1; y < c.Y + posto.Tipo.Porta!.Altura; y++)
                if (_navegacao.Cheio(c.X, y, c.Z) || _obras.ContainsKey(c with { Y = y })) return null;

        foreach (var parte in posto.Ala is { } ala ? (Posto[])[posto, ala] : [posto])
        {
            foreach (var (c, _) in parte.Celulas()) TirarPlanta(c);
            _postos.Add(parte);
            DefinirLugares(parte);
        }
        return posto;
    }

    /// <summary>Desfaz o posto e devolve o material da montagem. O que estava nele fica no chão.</summary>
    /// <remarks>Colmeia com abelhas não se desmonta: ela é levada para outro lugar.</remarks>
    public void RemoverPosto(Posto posto)
    {
        if (!posto.Tipo.Fixo && posto.Enxame is not { Abelhas: > 0 }) Retirar(posto);
    }

    /// <summary>Onde uma lanterna se prende: o bloco logo acima, com até 3 de corrente. Nulo se não houver teto.</summary>
    public int? TetoDe(Celula c)
    {
        for (var y = c.Y + 2; y <= c.Y + 4; y++)
            if (_navegacao.Cheio(c.X, y, c.Z)) return y;
        return null;
    }

    private void SoltarPendurada(int x, int y, int z)
    {
        if (_navegacao.Cheio(x, y, z)) return;
        if (_postos.Find(p => p.Pendurada && p.Canto.X == x && p.Canto.Z == z && p.Canto.Y < y && TetoDe(p.Canto) is null) is { } solta) Retirar(solta);
    }

    private void Retirar(Posto posto, float devolve = 1f)
    {
        if (posto.Principal is { } principal)
        {
            Retirar(principal, devolve);
            return;
        }
        if (posto.Ala is { } ala)
        {
            (posto.Ala, ala.Principal) = (null, null);
            Retirar(ala, devolve);
        }
        if (!_postos.Remove(posto)) return;
        if (posto.Carrinho is { } carrinho)
        {
            Tombar(posto, carrinho);
            posto.Carrinho = null;
        }
        if (posto.Trecho is { } trecho)
        {
            _trilhosMarcados.ExceptWith(trecho);
            VersaoDosTrilhos++;
        }
        // Há algo sendo plantado no vaso.
        if (posto.Tipo.Enfeite is not null && _obras.TryGetValue(posto.Canto, out var plantio)) Cancelar(plantio);
        foreach (var (c, _) in posto.Celulas())
        {
            _lugares.Remove(c);
            _navegacao.MarcarPilha(c, false);
            if (!_navegacao.TemObstaculo(c)) continue;
            _navegacao.TirarObstaculo(c);
            _buscador.AoMudarBloco(c.X, c.Y, c.Z);
        }
        // Um lugar de posto pode guardar mais do que cabe no chão: o excesso se espalha em volta.
        foreach (var (c, _) in posto.Celulas())
            if (ItemEm(c) is { } monte && monte.Quantidade > Pilha(monte.Tipo) && _itensNoChao.Remove(c)) PorNoChao(monte, c);
        CancelarAutomaticas(t => t.Posto == posto || posto.Celulas().Any(p => p.Celula == t.Destino));
        TestarDeNovo(m => m is Motivo.PlantaEmCima or Motivo.SemCaminho or Motivo.SemEspaco);
        if (!posto.Pronto) return;
        if (posto.Enxame is { } enxame)
        {
            if (enxame.Abelhas > 0)
            {
                CriarItem(posto.Tipo.Id, posto.Canto).Enxame = enxame;
                return;
            }
            if (enxame.Favos > 0) CriarItem(Favo, posto.Canto, enxame.Favos);
        }
        foreach (var (tipo, quantos) in posto.Tipo.Custo ?? [])
            if ((int)(quantos * devolve) is > 0 and var volta) CriarItem(tipo, posto.Canto, volta);
        foreach (var lasca in posto.Lascas.Take((int)(posto.Lascas.Count * devolve))) CriarItem(lasca, posto.Canto, 1, true);
        if (posto.Crescido is null) return;
        // O que foi plantado volta também, e nunca menos de um de cada: a semente não se perde.
        foreach (var (tipo, quantos) in posto.Receita.Entra) CriarItem(tipo, posto.Canto, Math.Max(1, (int)(quantos * devolve)));
    }

    /// <summary>Troca o que o posto produz. O trabalho em andamento para, e o material que não serve mais sai do posto.</summary>
    public void EscolherReceita(Posto posto, int qual)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)qual, (uint)posto.Tipo.Opcoes.Count);
        if (posto.Tipo.SobEncomenda) throw new ArgumentException("Este posto usa a fila de encomendas.", nameof(posto));
        if (posto.Escolhida == qual || !_postos.Contains(posto)) return;
        posto.Escolhida = qual;
        // Escolher uma receita sem fila é o modo de sempre: sem parar.
        if (posto.SoFila && posto._encomendas.Count == 0) posto.SoFila = false;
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
        // Caiu junto com o chão: como no que os inimigos derrubam, só metade se aproveita. Lanternas e vasos voltam inteiros.
        Retirar(posto, posto.Tipo.Fixo || posto.Tipo.Enfeite is not null ? 1f : 0.5f);
        if (posto.Tipo.Fixo) _semChao.Add(posto);
    }

    /// <summary>O item que um posto pronto guarda nesta célula, ou null se ela não guarda nada.</summary>
    public string? ItemGuardadoEm(Celula c) => _lugares.TryGetValue(c, out var lugar) && lugar.Posto is not null ? lugar.Tipo : null;

    /// <summary>A célula diante da boca de um forno pronto, onde quem funde fica parado. Nula nos outros postos.</summary>
    private Celula? FrenteDoCorpo(Posto posto) =>
        posto.Pronto && posto.Saidas.Count > 0 && _lugares[posto.Saidas[0]].NoCorpo ? posto.CelulaEm(posto.NoDesenho(posto.Saidas[posto.Saidas.Count / 2]).X, posto.Tipo.Profundidade) : null;

    private Celula OndeSeTrabalha(Posto posto, int vaga)
    {
        if (posto.LugarDoTrabalhador is { } lugar) return lugar;
        if (FrenteDoCorpo(posto) is not { } frente) return posto.Entradas[vaga % posto.Entradas.Count];
        // Com a frente tapada, trabalha ao lado das barras, de onde alcançar.
        return _navegacao.PodeFicar(frente) ? frente : posto.Saidas[posto.Saidas.Count / 2];
    }

    private bool NoCorpo(Celula c) => _lugares.TryGetValue(c, out var lugar) && (lugar.NoCorpo || lugar.Posto is { Pronto: true, Tipo.Universal: true });

    /// <summary>
    /// O armazém é um caixote fechado: o que se guarda nele é alcançado por qualquer lado, não só pelo canto onde a
    /// simulação anota o monte. Nulo se a célula não é de um.
    /// </summary>
    private IReadOnlyList<Celula>? CaixoteEm(Celula c) =>
        _lugares.TryGetValue(c, out var lugar) && lugar.Posto is { Pronto: true, Tipo.Universal: true } posto ? [.. posto.Celulas().Select(p => p.Celula)] : null;

    /// <summary>Quantos deste item vão na célula: o que o posto diz, ou a pilha comum.</summary>
    private int Capacidade(Celula c, string tipo) => _lugares.TryGetValue(c, out var lugar) && lugar.Posto is { Tipo.Universal: true } deTudo ? deTudo.Tipo.Capacidade("", tipo, Pilha(tipo)) : lugar.Posto is { Tipo.Cabe: not null } or { Tipo.Sentinela: not null } ? lugar.Meta : Pilha(tipo);

    /// <summary>O lugar passa a ser deste item.</summary>
    private void Destinar(Celula c, string tipo)
    {
        if (_lugares.TryGetValue(c, out var lugar) && lugar.Tipo != tipo) _lugares[c] = lugar with { Tipo = tipo, Meta = lugar.Posto is { Tipo.Universal: true } ? Capacidade(c, tipo) : lugar.Meta };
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
        posto.LugarDoTrabalhador = null;
        foreach (var (c, tipo) in posto.Celulas())
        {
            var lugar = new Lugar("", false, 0);
            if (tipo is TipoPosto.Corpo or TipoPosto.NaMaquina && posto.Pronto || (posto.Pronto && TipoPosto.NoCorpo(tipo) && !posto.Pendurada) || (posto.Pronto && posto.Tipo.Universal)) _navegacao.PorObstaculo(c);
            if (posto is { Pronto: true, Tipo.Sentinela: { } sentinela })
            {
                lugar = new Lugar(sentinela.Municao[0], true, sentinela.Carga - posto.Lascas.Count, posto, NoCorpo: true, Aceita: sentinela.Municao);
            }
            else if (tipo == TipoPosto.Corpo || (tipo == TipoPosto.CorpoDaObra && posto.Pronto))
            {
                // Parede: não guarda nada.
            }
            else if (tipo == TipoPosto.NaMaquina && posto.Pronto)
            {
                lugar = new Lugar((posto.PorFila ? posto.Tipo.Opcoes[posto.Escolhida] : posto.Receita).Sai!, false, 1, posto, true);
                saidas.Add(c);
            }
            else if (tipo == TipoPosto.Extensao)
            {
                // Parte de um lugar maior: o item fica na outra célula.
            }
            else if (tipo == TipoPosto.Trabalhador)
            {
                if (posto.Pronto) posto.LugarDoTrabalhador = c;
            }
            else if (posto.Pronto && tipo is TipoPosto.Assento or TipoPosto.Leito or TipoPosto.Vao)
            {
                if (tipo == TipoPosto.Assento) assentos.Add(c);
            }
            else if (posto.Pronto)
            {
                var receitaDoLugar = posto.PorFila && tipo is TipoPosto.Saida or "#>" ? posto.Tipo.Opcoes[posto.Escolhida] : posto.Receita;
                if (TipoPosto.ItemDoLugar(tipo, receitaDoLugar) is { } aceito)
                {
                    var entra = posto.Receita.Entra.TryGetValue(aceito, out var pede);
                    // Casulo e encomendas guardam só uma rodada: o restante continua disponível à colônia.
                    lugar = new Lugar(aceito, entra, (posto.Receita.Nasce || posto.PorFila) && entra ? pede : posto.Tipo.QuantoCabe(tipo, aceito) is > 0 and var cabe ? cabe : Pilha(aceito), posto,
                        NoCorpo: TipoPosto.NoCorpo(tipo), Abrigo: tipo == TipoPosto.Abrigo, Aceita: TipoPosto.Alternativas(tipo));
                    if (lugar.Aceita is not null && ItemEm(c) is { } ja && lugar.Aceita.Contains(ja.Tipo)) lugar = lugar with { Tipo = ja.Tipo };
                    if (posto.Tipo.Universal) lugar = lugar with { Meta = posto.Tipo.Capacidade(tipo, lugar.Tipo, Pilha(lugar.Tipo)) };
                    if (!lugar.Abrigo) (lugar.Entrada ? entradas : saidas).Add(c);
                }
            }
            else if (custo.TryDequeue(out var parte))
            {
                lugar = new Lugar(parte.Key, true, parte.Value);
                entradas.Add(c);
            }
            _lugares[c] = lugar;
            _navegacao.MarcarPilha(c, lugar is { Posto: not null, NaMaquina: false, NoCorpo: false } || (posto.Pronto && tipo == TipoPosto.Extensao));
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
            if (_lugares[c].NoCorpo ? ItemEm(c) is not { } ha || (ha.Tipo == posto.Receita.Sai && ha.Quantidade + posto.Receita.Quantidade <= _lugares[c].Meta)
                : Cabe(c, posto.Receita.Sai!) && !(_lugares[c].NaMaquina && ItemEm(c) is not null)) return c;
        return null;
    }

    private Motivo ImpedimentoDeProducao(Posto posto)
    {
        if (posto.Pronto && posto.PorFila && posto.Encomendas.Count == 0) return Motivo.ItemIndisponivel;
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

        var gelmoAoLado = tarefa.Executor?.Celula ?? posto.Canto;
        Concluir(tarefa);
        GastarEntradas(posto, receita);

        if (receita.Nasce)
        {
            if (receita.Cresce > 0f)
            {
                posto.Crescido = 0f;
                Escalar(posto);
            }
            else _nascimentos.Add(LugarDeNascer(posto));
            return;
        }
        if (posto.Pronto)
        {
            if (_lugares[saida.Value].NaMaquina)
            {
                // Ninguém pisa na máquina, então a peça não passa pela regra de largar no chão.
                var peca = new Item { Id = _proximoId++, Tipo = receita.Sai!, Quantidade = 1, Celula = saida.Value };
                _itens.Add(peca);
                _itensNoChao[saida.Value] = peca;
            }
            else CriarItem(receita.Sai!, saida.Value, receita.Quantidade);
            Contar("produzir:" + receita.Sai, receita.Quantidade);
            foreach (var (volta, quantos) in receita.Devolve ?? []) CriarItem(volta, gelmoAoLado, quantos, true);
            if (posto.PorFila) BaixarEncomenda(posto);
            return;
        }
        Inaugurar(posto);
    }

    private void GastarEntradas(Posto posto, Receita receita)
    {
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
    }

    /// <summary>A montagem acabou: o posto passa a funcionar, e a ponte se abre.</summary>
    private void Inaugurar(Posto posto)
    {
        ContarFeito(posto);
        if (posto.Ponte is { } ponte)
        {
            RemoverPosto(posto);
            AbrirPonte(ponte);
            return;
        }
        if (posto.Trecho is not null)
        {
            RemoverPosto(posto);
            AbrirTrilhos(posto);
            return;
        }
        foreach (var (c, lugar) in posto.Celulas())
            if (lugar == TipoPosto.Canteiro) _lugares.Remove(c);
        posto.Pronto = true;
        DefinirLugares(posto);
        if (posto.Ala is { } ala)
        {
            ala.Pronto = true;
            DefinirLugares(ala);
        }
        if (posto.Trancada) FecharVao(posto);
        ReverTarefasDeItens();
    }

    /// <summary>Cria as tarefas automáticas: abastecer os postos e trabalhar neles.</summary>
    private void Organizar()
    {
        CuidarDaPlantacao();
        DevolverCoracao();
        AssentarColmeias();
        CuidarDoMel();
        EsquecerReparosPerdidos();
        if (_postos.Count == 0) return;
        TransformarCheios();
        CuidarDosCarrinhos();

        CancelarAutomaticas(t => !t.Ativa && t.Tipo switch
        {
            TipoTarefa.Produzir => Rodadas(t.Posto!) == 0 || t.Posto!.Impedimento != Motivo.Nenhum || (t.Destino == FrenteDoCorpo(t.Posto) && !_navegacao.PodeFicar(t.Destino)),
            TipoTarefa.Levar => t.Item is not { Carregador: null, VestidoPor: null, Quantidade: > 0 } item || EmEntrada(item.Celula) || !Recebe(t.Destino, item) || EmCasuloParado(t.Destino),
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

        EscolherTrechos();
        // Abastecer cria tarefas, mas não muda a lista de itens.
        foreach (var item in _itens)
        {
            if (!Disponivel(item) || _comTarefa.Contains(item) || (item.Fica && !item.Recolher)) continue;
            var guardado = _lugares.TryGetValue(item.Celula, out var atual) && atual.Tipo == item.Tipo && !Recusado(item);
            if (guardado && atual.Entrada && !EmCasuloParado(item.Celula)) continue;
            if ((LugarQuePrecisa(item, guardado) ?? (guardado && atual.NaMaquina ? MonteAoLado(atual.Posto!, item) : null)) is not { } destino) continue;
            Destinar(destino, item.Tipo);
            _aCaminho[destino] = _aCaminho.GetValueOrDefault(destino) + Viagem(item);
            var viagem = Registrar(TipoTarefa.Levar, destino, item, null, true);
            if (item.Recolher) viagem.Propria = Prioridade.Alta;
        }
    }

    /// <summary>Nos postos que só guardam, o lugar cheio de um item que vira outro se transforma ali mesmo.</summary>
    private void TransformarCheios()
    {
        _cheios.Clear();
        foreach (var (c, lugar) in _lugares)
            if (lugar.Posto is { Tipo: { Guarda: true, Carrinho: 0 } } && ItemEm(c) is { } monte && monte.Tipo == lugar.Tipo && monte.Quantidade >= Capacidade(c, monte.Tipo) &&
                _tiposDeItem?[monte.Tipo].Vira is not null && Disponivel(monte)) _cheios.Add(c);
        foreach (var c in _cheios)
        {
            var monte = ItemEm(c)!;
            var vira = _tiposDeItem![monte.Tipo].Vira!;
            CancelarAutomaticas(t => t.Tipo == TipoTarefa.Levar && t.Destino == c);
            // Quem largou a carga ao ser cancelado pode ter mexido no monte, mas não o tirou daqui.
            monte.Quantidade = 0;
            Remover(monte);
            var novo = new Item { Id = _proximoId++, Tipo = vira.Item, Quantidade = vira.Quantidade, Celula = c };
            _itens.Add(novo);
            _itensNoChao[c] = novo;
            if (_lugares[c].Posto is { Tipo.Universal: true }) Destinar(c, vira.Item);
        }
        if (_cheios.Count > 0) ReverTarefasDeItens();
    }

    private int Viagem(Item item) => Math.Min(item.Quantidade, _tiposDeItem?[item.Tipo].Carga ?? 1);

    /// <summary>Vazio e sem ninguém a caminho, o lugar que aceita um item ou outro muda para o que chegar.</summary>
    private bool PodeTrocar(Celula c, Lugar lugar, string tipo) => lugar.Aceita?.Contains(tipo) == true && ItemEm(c) is null && !_aCaminho.ContainsKey(c);

    /// <summary>Quem produz tem preferência; saída de posto só recebe o que está solto pelo chão.</summary>
    private Celula? LugarQuePrecisa(Item item, bool guardado)
    {
        Celula? melhor = null;
        var menor = float.MaxValue;
        // O que um posto produziu vai para onde se guarda, quando já dá uma viagem cheia.
        // Da máquina sai de uma em uma: esperar juntar mais seria parar a produção.
        var prontos = guardado && _lugares[item.Celula] is { Posto.Tipo.Guarda: false } origem && (origem.NaMaquina || item.Quantidade >= Math.Min(_tiposDeItem?[item.Tipo].Carga ?? 1, origem.Meta));
        // A saída de dentro do corpo só recebe o que a própria máquina faz, e o abrigo dela só o que sai dali.
        var enchendo = guardado && _lugares[item.Celula] is { NoCorpo: true, Entrada: false, Abrigo: false, Posto.PorFila: false } saida && prontos && Enchendo(saida.Posto!) ? saida.Posto : null;
        foreach (var (c, lugar) in _lugares)
        {
            // Saída sob encomenda guarda apenas o que a própria bancada produziu, sem recolher peças do chão.
            if (lugar is { Entrada: false, Posto.PorFila: true } or { NaMaquina: true } or { NoCorpo: true, Entrada: false, Abrigo: false }) continue;
            if (lugar.Abrigo && lugar.Posto != enchendo) continue;
            if (lugar.Posto?.Aceita(item.Tipo) == false) continue;
            if ((lugar.Tipo != item.Tipo && !PodeTrocar(c, lugar, item.Tipo)) || (guardado && !lugar.Entrada && !lugar.Abrigo && !(prontos && lugar.Posto is { Tipo.Guarda: true })) || lugar is { Entrada: true, Posto: { Impedimento: not Motivo.Nenhum, Tipo.Cabe: null } }) continue;
            if (_trechosEmEspera.Contains(c)) continue;
            var importancia = lugar.Entrada && lugar.Posto is { } destino ? PrioridadeDaObra(destino) : Prioridade.Normal;
            if (importancia == Prioridade.Parada) continue;
            var ha = ItemEm(c);
            // Cheio de outra coisa, como as pedras que o cascalho virou: espera alguém levar.
            if (ha is not null && ha.Tipo != item.Tipo) continue;
            var previsto = (ha?.Quantidade ?? 0) + _aCaminho.GetValueOrDefault(c);
            var deTudo = lugar.Posto is { Tipo.Universal: true };
            // Quem consome ou só guarda aceita a última viagem incompleta: só assim o lugar chega a encher.
            if (previsto >= (deTudo ? Capacidade(c, item.Tipo) : lugar.Meta) || (!lugar.Entrada && !lugar.Abrigo && lugar.Posto is not { Tipo.Guarda: true } && previsto + Viagem(item) > Pilha(item.Tipo))) continue;
            var distancia = Navegacao.Distancia(item.Celula, c) + (lugar.Entrada ? 0f : lugar.Abrigo ? 20000f : 10000f) + (Prioridade.Normal - importancia) * 1000f;
            // Entre vizinhos, primeiro o mais cheio: um lugar completo vale mais que dois pela metade.
            if (lugar.Posto is { Tipo.Guarda: true }) distancia -= AtracaoDoCheio * previsto / Capacidade(c, item.Tipo);
            // Antes de ocupar um armazém vazio, enche o que já tem disso.
            if (deTudo && previsto == 0) distancia += EsperaDoVazio;
            if (distancia < menor) (melhor, menor) = (c, distancia);
        }
        return melhor;
    }

    /// <summary>Na saída falta menos do que uma viagem para encher: é hora de levar um tanto para o abrigo.</summary>
    private bool Enchendo(Posto posto)
    {
        var falta = 0;
        foreach (var c in posto.Saidas) falta += _lugares[c].Meta - (ItemEm(c)?.Quantidade ?? 0);
        // Quem já leva barras para o abrigo está abrindo espaço: um de cada vez basta.
        foreach (var (c, tipo) in posto.Celulas())
            if (tipo == TipoPosto.Abrigo) falta += _aCaminho.GetValueOrDefault(c);
        return falta < (_tiposDeItem?[posto.Receita.Sai!].Carga ?? 1);
    }

    /// <summary>
    /// Sem quem precise da peça, ela vai para um monte ao lado da máquina, num lugar a que quem trabalha chega andando.
    /// Um monte cheio basta: aí a máquina para, e a colônia não gasta todo o material nela.
    /// </summary>
    private Celula? MonteAoLado(Posto posto, Item item)
    {
        const int alcance = 2;
        var meio = posto.LugarDoTrabalhador!.Value;
        Celula? livre = null;
        var ha = 0;
        _emVolta.Clear();
        _emVolta.Add(meio);
        for (var i = 0; i < _emVolta.Count; i++)
        {
            var c = _emVolta[i];
            if (!_lugares.ContainsKey(c))
            {
                if (ItemEm(c) is { } monte)
                {
                    if (monte.Tipo == item.Tipo)
                    {
                        ha += monte.Quantidade + _aCaminho.GetValueOrDefault(c);
                        if (ha < Pilha(item.Tipo)) return c;
                    }
                }
                // Longe um passo de quem trabalha, para não fechar a frente da máquina.
                else if (livre is null && Navegacao.Distancia(c, meio) > 1.5f && !_plantas.ContainsKey(c) && !_obras.ContainsKey(c) && Mundo.SubidaSob(c) is null &&
                    !_navegacao.TemEscada(c) && !_navegacao.TemPonte(c) && !NoTrilho(c) && _reservas.DonoDoDestino(c) is null) livre = c;
            }
            foreach (var v in (ReadOnlySpan<Celula>)[c with { X = c.X + 1 }, c with { X = c.X - 1 }, c with { Z = c.Z + 1 }, c with { Z = c.Z - 1 }])
                if (v.X >= posto.Canto.X - alcance && v.X < posto.Canto.X + posto.Largura + alcance && v.Z >= posto.Canto.Z - alcance && v.Z < posto.Canto.Z + posto.Profundidade + alcance &&
                    _navegacao.PodeFicar(v) && !_emVolta.Contains(v)) _emVolta.Add(v);
        }
        return ha < Pilha(item.Tipo) ? livre : null;
    }

    private void Escalar(Posto posto)
    {
        if (posto is { Pronto: true, PorFila: true } && posto.Encomendas.Count == 0)
        {
            posto.Falta = null;
            posto.Impedimento = Motivo.Nenhum;
            posto.EmUso = false;
            return;
        }
        posto.Falta = null;
        // Quem se monta é o principal.
        if (posto.Principal is { Pronto: false }) return;
        foreach (var (tipo, quantos) in posto.Receita.Entra)
            if (posto.Crescido is null && Estoque(posto, tipo) is var ha && ha < quantos)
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
        if (posto is { Pronto: true, Tipo.Sentinela: { } sentinela, Lascas.Count: 0 }) posto.Falta = (sentinela.Municao[0], sentinela.Carga);
        if (posto is { Pronto: true, Tipo.Receita: null }) return;
        posto.Impedimento = posto.Receita.Nasce ? ImpedimentoDoNascimento(posto) : Motivo.Nenhum;
        if (posto is { Pronto: true, PorFila: true } && SaidaLivre(posto) is null) posto.Impedimento = Motivo.EstradoCheio;
        if (posto.Pronto && posto.Saidas.Count > 0 && _lugares[posto.Saidas[0]].NoCorpo && SaidaLivre(posto) is null) posto.Impedimento = Motivo.EstradoCheio;
        // A peça anterior ainda está na máquina: só é problema quando não há mais onde pôr outra.
        if (posto.Pronto && posto.Saidas.Count > 0 && _lugares[posto.Saidas[0]].NaMaquina && ItemEm(posto.Saidas[0]) is { } peca)
        {
            if (!_comTarefa.Contains(peca) && LugarQuePrecisa(peca, true) is null && MonteAoLado(posto, peca) is null) posto.Impedimento = Motivo.EstradoCheio;
            return;
        }
        if (posto.Impedimento != Motivo.Nenhum) return;
        for (var vagas = Math.Min(posto.Pronto ? posto.Tipo.Vagas : 1, Rodadas(posto)); tarefas < vagas; tarefas++)
            Registrar(TipoTarefa.Produzir, OndeSeTrabalha(posto, tarefas), null, null, true, posto.Receita.Acao, posto);
    }
}
