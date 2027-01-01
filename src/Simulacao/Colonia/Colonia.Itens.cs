using Simulacao.Conteudo;

using Simulacao.Terreno;

namespace Simulacao.Colonia;

// Montes de itens: pegar, largar e juntar.
public sealed partial class Colonia
{
    public const string Cascalho = "base:cascalho";
    public const string BlocoDePedra = "base:bloco_pedra";

    private readonly Catalogos? _catalogos;
    private readonly CatalogoItens? _tiposDeItem;
    private readonly Dictionary<string, bool> _haMaterial = [];

    /// <summary>O que se leva à obra: o que o material dela solta ao ser desfeito. Bloco de pedra, ou tábua na viga de madeira.</summary>
    public string MaterialDaObra(Peca? peca) => peca is null ? BlocoDePedra : _blocos?[peca.Material].Solta ?? BlocoDePedra;

    private static Motivo FaltaDe(string material) => material == BlocoDePedra ? Motivo.FaltaBloco : Motivo.FaltaTabua;

    // Vale por um tick: várias obras perguntam o mesmo.
    private bool HaMaterial(string tipo) =>
        _haMaterial.TryGetValue(tipo, out var ha) ? ha : _haMaterial[tipo] = _itens.Exists(i => i.Tipo == tipo && Disponivel(i) && !EmEntrada(i.Celula));

    private int Pilha(string tipo) => _tiposDeItem?[tipo].Pilha ?? 1;

    private bool Disponivel(Item item) => item.Carregador is null && item.VestidoPor is null && item.Quantidade > 0 && Agora >= item.PousaEm && _reservas.DonoDoItem(item) is null;

    // Nos degraus não se guarda nada: é passagem.
    private bool Cabe(Celula c, string tipo) =>
        Mundo.SubidaSob(c) is null && (!_lugares.TryGetValue(c, out var aceito) || (aceito.Tipo == tipo && aceito.Posto?.Aceita(tipo) != false)) &&
        (ItemEm(c) is not { } monte || (monte.Tipo == tipo && monte.Quantidade < Capacidade(c, tipo)));

    private Motivo Lotado(Celula c) => _lugares.ContainsKey(c) ? Motivo.EstradoCheio : Motivo.DestinoOcupado;

    /// <summary>Tira do monte o que cabe numa viagem. O que sobra continua no chão, livre para outro.</summary>
    private void Pegar(Gelmo gelmo, Tarefa tarefa)
    {
        var monte = tarefa.Item!;
        var carga = tarefa.Tipo is TipoTarefa.Comer or TipoTarefa.Plantar or TipoTarefa.ColherMel or TipoTarefa.Construir ? 1 : _tiposDeItem?[monte.Tipo].Carga ?? 1;
        if (tarefa.Tipo == TipoTarefa.Levar && _lugares.TryGetValue(tarefa.Destino, out var lugar) && lugar is { Entrada: true } or { Posto.Tipo.Guarda: true } or { Abrigo: true })
            carga = Math.Min(carga, (lugar.Posto is { Tipo.SobEncomenda: true } ? lugar.Meta : Capacidade(tarefa.Destino, monte.Tipo)) - (ItemEm(tarefa.Destino)?.Quantidade ?? 0));
        if (carga <= 0)
        {
            Bloquear(tarefa, Motivo.EstradoCheio);
            return;
        }
        var levado = monte;
        if (monte.Quantidade > carga)
        {
            monte.Quantidade -= carga;
            levado = new Item { Id = _proximoId++, Tipo = monte.Tipo, Quantidade = carga };
            _itens.Add(levado);
            _reservas.SoltarItem(monte);
            _reservas.ReservarItem(levado, tarefa);
            tarefa.Item = levado;
            // O jogador pediu o monte inteiro: o resto vira outra viagem.
            if (tarefa is { Tipo: TipoTarefa.Levar, Automatica: false }) Registrar(TipoTarefa.Levar, tarefa.Destino, monte, null);
        }
        else
        {
            _itensNoChao.Remove(monte.Celula);
        }

        levado.Carregador = gelmo;
        (levado.Recolher, levado.Fica) = (false, false);
        gelmo.Item = levado;
    }

    /// <summary>
    /// Num vão baixo demais para um Gelmo, como o da pedra tirada do pé de um muro, o item sai para o lado, no mesmo nível.
    /// Sem isto ele subiria pela coluna e apareceria em cima do muro.
    /// </summary>
    private Celula SairDeBaixo(Celula c)
    {
        if (_navegacao.Cheio(c.X, c.Y, c.Z) || !_navegacao.Cheio(c.X, c.Y + 1, c.Z)) return c;
        foreach (var (x, z) in AoLado)
        {
            var lado = c with { X = c.X + x, Z = c.Z + z };
            if (_navegacao.PodeFicar(lado) && !_obras.ContainsKey(lado) && !_lugares.ContainsKey(lado)) return lado;
        }
        return c;
    }

    /// <summary>Larga perto do ponto, juntando com montes do mesmo tipo até o limite da pilha.</summary>
    private void PorNoChao(Item item, Celula perto, bool juntar = false)
    {
        item.Carregador = null;
        if (NoCorpo(perto) && _lugares[perto].Tipo == item.Tipo && PorNoCorpo(item, perto))
        {
            ReverTarefasDeItens();
            return;
        }
        if (juntar && MonteVizinho(item, perto) is { } vizinho) perto = vizinho;
        else perto = SairDeBaixo(perto);
        while (item.Quantidade > 0)
        {
            var lugar = _navegacao.Assentar(perto, c => Cabe(c, item.Tipo) && !_navegacao.TemEscada(c) && !_navegacao.TemPonte(c) && !_trilhos.ContainsKey(c) && (c == perto || (!_obras.ContainsKey(c) && !_lugares.ContainsKey(c))));
            if (_itensNoChao.TryGetValue(lugar, out var monte) && monte.Tipo == item.Tipo && monte.Quantidade < Capacidade(lugar, item.Tipo))
            {
                var passa = Math.Min(item.Quantidade, Capacidade(lugar, item.Tipo) - monte.Quantidade);
                monte.Quantidade += passa;
                item.Quantidade -= passa;
                if (item.Quantidade == 0) Remover(item, monte);
                continue;
            }

            var excesso = item.Quantidade - Capacidade(lugar, item.Tipo);
            item.Celula = lugar;
            // Sem lugar nenhum em volta, fica sobreposto: melhor do que perder o item.
            _itensNoChao.TryAdd(lugar, item);
            if (excesso > 0)
            {
                item.Quantidade -= excesso;
                CriarItem(item.Tipo, perto, excesso, juntar);
            }
            break;
        }
        ReverTarefasDeItens();
    }

    /// <summary>Põe num lugar em que ninguém pisa. Devolve falso se sobrou algo, que fica para o chão em volta.</summary>
    private bool PorNoCorpo(Item item, Celula c)
    {
        var livre = _lugares[c].Meta - (ItemEm(c)?.Quantidade ?? 0);
        if (ItemEm(c) is { } monte)
        {
            if (monte.Tipo != item.Tipo) return false;
            var passa = Math.Clamp(livre, 0, item.Quantidade);
            monte.Quantidade += passa;
            item.Quantidade -= passa;
            if (item.Quantidade == 0) Remover(item, monte);
            return item.Quantidade == 0;
        }
        if (item.Quantidade > livre)
        {
            var sobra = item.Quantidade - livre;
            item.Quantidade = livre;
            (item.Celula, _itensNoChao[c]) = (c, item);
            CriarItem(item.Tipo, c, sobra);
            return true;
        }
        (item.Celula, _itensNoChao[c]) = (c, item);
        return true;
    }

    /// <summary>Monte do mesmo tipo, com espaço, a até 2 blocos de distância.</summary>
    private Celula? MonteVizinho(Item item, Celula perto)
    {
        for (var raio = 0; raio <= 2; raio++)
        for (var dy = -2; dy <= 2; dy++)
        for (var dz = -raio; dz <= raio; dz++)
        for (var dx = -raio; dx <= raio; dx++)
        {
            var c = new Celula(perto.X + dx, perto.Y + dy, perto.Z + dz);
            if (!_lugares.ContainsKey(c) && ItemEm(c) is { } monte && monte.Tipo == item.Tipo && monte.Quantidade < Pilha(item.Tipo)) return c;
        }
        return null;
    }

    private void Remover(Item item, Item? substituto = null)
    {
        _itens.Remove(item);
        if (_itensNoChao.GetValueOrDefault(item.Celula) == item) _itensNoChao.Remove(item.Celula);
        foreach (var tarefa in _tarefas)
            if (tarefa.Item == item && !tarefa.Ativa) tarefa.Item = substituto ?? item;
    }
}
