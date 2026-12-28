using Simulacao.Conteudo;

namespace Simulacao.Colonia;

// Montes de itens e estrados.
public sealed partial class Colonia
{
    public const string Cascalho = "base:cascalho";
    public const string BlocoDePedra = "base:bloco_pedra";
    public const int CascalhosPorBloco = 4;

    private const int TicksEntreOrganizacoes = 10;

    private readonly CatalogoItens? _tiposDeItem;
    private readonly List<Estrado> _estrados = [];

    // Lugares dos estrados e o único tipo de item que cada um aceita.
    private readonly Dictionary<Celula, string> _lugares = [];
    private bool _haBloco;

    public IReadOnlyList<Estrado> Estrados => _estrados;

    /// <summary>Põe um estrado com o canto na célula. Devolve null se os quatro lugares não forem planos e livres.</summary>
    public Estrado? CriarEstrado(Celula canto)
    {
        var estrado = new Estrado { Id = _proximoId++, Canto = canto };
        foreach (var c in (Celula[])[.. estrado.LugaresDeCascalho, .. estrado.LugaresDeBloco])
            if (!_navegacao.PodeFicar(c) || !_navegacao.Cheio(c.X, c.Y - 1, c.Z) || _lugares.ContainsKey(c) || _obras.ContainsKey(c)) return null;

        foreach (var c in estrado.LugaresDeCascalho) _lugares[c] = Cascalho;
        foreach (var c in estrado.LugaresDeBloco) _lugares[c] = BlocoDePedra;
        _estrados.Add(estrado);

        foreach (var c in (Celula[])[.. estrado.LugaresDeCascalho, .. estrado.LugaresDeBloco])
        {
            TirarPlanta(c);
            if (_itensNoChao.TryGetValue(c, out var item) && item.Tipo != _lugares[c])
            {
                _itensNoChao.Remove(c);
                PorNoChao(item, c);
                if (_reservas.DonoDoItem(item)?.Executor is { } musgo) BuscarCaminho(musgo);
            }
        }
        return estrado;
    }

    private int Pilha(string tipo) => _tiposDeItem?[tipo].Pilha ?? 1;

    private bool Disponivel(Item item) => item.Carregador is null && item.Quantidade > 0 && _reservas.DonoDoItem(item) is null;

    private bool Cabe(Celula c, string tipo) =>
        (!_lugares.TryGetValue(c, out var aceito) || aceito == tipo) &&
        (ItemEm(c) is not { } monte || (monte.Tipo == tipo && monte.Quantidade < Pilha(tipo)));

    private Motivo Lotado(Celula c) => _lugares.ContainsKey(c) ? Motivo.EstradoCheio : Motivo.DestinoOcupado;

    /// <summary>Tira do monte o que cabe numa viagem. O que sobra continua no chão, livre para outro.</summary>
    private void Pegar(Musgo musgo, Tarefa tarefa)
    {
        var monte = tarefa.Item!;
        var carga = _tiposDeItem?[monte.Tipo].Carga ?? 1;
        var levado = monte;
        if (monte.Quantidade > carga)
        {
            monte.Quantidade -= carga;
            levado = new Item { Id = _proximoId++, Tipo = monte.Tipo, Quantidade = carga };
            _itens.Add(levado);
            _reservas.SoltarItem(monte);
            _reservas.ReservarItem(levado, tarefa);
            tarefa.Item = levado;
        }
        else
        {
            _itensNoChao.Remove(monte.Celula);
        }

        levado.Carregador = musgo;
        musgo.Item = levado;
    }

    /// <summary>Larga perto do ponto, juntando com montes do mesmo tipo até o limite da pilha.</summary>
    private void PorNoChao(Item item, Celula perto, bool juntar = false)
    {
        item.Carregador = null;
        if (juntar && MonteVizinho(item, perto) is { } vizinho) perto = vizinho;
        while (item.Quantidade > 0)
        {
            var lugar = _navegacao.Assentar(perto, c => Cabe(c, item.Tipo) && !_navegacao.TemEscada(c) && (c == perto || (!_obras.ContainsKey(c) && !_lugares.ContainsKey(c))));
            if (_itensNoChao.TryGetValue(lugar, out var monte) && monte.Tipo == item.Tipo && monte.Quantidade < Pilha(item.Tipo))
            {
                var passa = Math.Min(item.Quantidade, Pilha(item.Tipo) - monte.Quantidade);
                monte.Quantidade += passa;
                item.Quantidade -= passa;
                if (item.Quantidade == 0) Remover(item, monte);
                continue;
            }

            var excesso = item.Quantidade - Pilha(item.Tipo);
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

    /// <summary>Cria as tarefas automáticas: abastecer os estrados e talhar.</summary>
    private void Organizar()
    {
        if (_estrados.Count == 0) return;

        for (var i = _tarefas.Count - 1; i >= 0; i--)
        {
            var t = _tarefas[i];
            if (!t.Automatica || t.Ativa || t.Estado == EstadoTarefa.Concluida) continue;
            var valida = t.Item is { Carregador: null, Quantidade: > 0 } item &&
                (t.Tipo == TipoTarefa.Talhar ? item.Quantidade >= CascalhosPorBloco : !_lugares.ContainsKey(item.Celula) && Cabe(t.Destino, item.Tipo));
            if (!valida) Cancelar(t);
        }

        var comTarefa = new HashSet<Item>();
        var aCaminho = new Dictionary<Celula, int>();
        foreach (var t in _tarefas)
        {
            if (t.Item is null || t.Estado == EstadoTarefa.Concluida) continue;
            comTarefa.Add(t.Item);
            if (t.Tipo == TipoTarefa.Levar)
                aCaminho[t.Destino] = aCaminho.GetValueOrDefault(t.Destino) + Math.Min(t.Item.Quantidade, _tiposDeItem?[t.Item.Tipo].Carga ?? 1);
        }

        foreach (var estrado in _estrados)
            foreach (var lugar in estrado.LugaresDeCascalho)
                if (ItemEm(lugar) is { Quantidade: >= CascalhosPorBloco } monte && comTarefa.Add(monte))
                    Registrar(TipoTarefa.Talhar, lugar, monte, null, true);

        // O laço pode criar tarefas, mas não muda a lista de itens.
        foreach (var item in _itens)
        {
            if (item.Tipo is not (Cascalho or BlocoDePedra) || !Disponivel(item) || _lugares.ContainsKey(item.Celula) || comTarefa.Contains(item)) continue;
            var carga = Math.Min(item.Quantidade, _tiposDeItem?[item.Tipo].Carga ?? 1);
            Celula? melhor = null;
            var menor = float.MaxValue;
            foreach (var (lugar, tipo) in _lugares)
            {
                if (tipo != item.Tipo || (ItemEm(lugar)?.Quantidade ?? 0) + aCaminho.GetValueOrDefault(lugar) + carga > Pilha(tipo)) continue;
                var distancia = Navegacao.Distancia(item.Celula, lugar);
                if (distancia < menor) (melhor, menor) = (lugar, distancia);
            }
            if (melhor is not { } destino) continue;
            aCaminho[destino] = aCaminho.GetValueOrDefault(destino) + carga;
            Registrar(TipoTarefa.Levar, destino, item, null, true);
        }
    }
}
