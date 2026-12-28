namespace Simulacao.Colonia;

internal enum TipoReserva { Item, Destino, Posicao }

/// <summary>Impede que duas tarefas disputem o mesmo item, destino ou posição de trabalho.</summary>
internal sealed class Reservas
{
    private readonly record struct Chave(TipoReserva Tipo, Celula Celula, int Item);

    private readonly Dictionary<Chave, Tarefa> _donos = [];
    private readonly List<Chave> _remover = [];

    public IReadOnlyCollection<Tarefa> Donos => _donos.Values;

    public Tarefa? DonoDoItem(Item item) => _donos.GetValueOrDefault(new Chave(TipoReserva.Item, default, item.Id));
    public Tarefa? DonoDoDestino(Celula c) => _donos.GetValueOrDefault(new Chave(TipoReserva.Destino, c, 0));
    public Tarefa? DonoDaPosicao(Celula c) => _donos.GetValueOrDefault(new Chave(TipoReserva.Posicao, c, 0));

    public void ReservarItem(Item item, Tarefa tarefa) => _donos.Add(new Chave(TipoReserva.Item, default, item.Id), tarefa);
    public void SoltarItem(Item item) => _donos.Remove(new Chave(TipoReserva.Item, default, item.Id));
    public void ReservarDestino(Celula c, Tarefa tarefa) => _donos.Add(new Chave(TipoReserva.Destino, c, 0), tarefa);

    public bool TentarPosicao(Celula c, Tarefa tarefa) =>
        _donos.TryAdd(new Chave(TipoReserva.Posicao, c, 0), tarefa) || DonoDaPosicao(c) == tarefa;

    public void Soltar(Tarefa tarefa, TipoReserva? somente = null)
    {
        _remover.Clear();
        foreach (var (chave, dono) in _donos)
            if (dono == tarefa && (somente is null || chave.Tipo == somente)) _remover.Add(chave);
        foreach (var chave in _remover) _donos.Remove(chave);
    }
}
