namespace Simulacao.Colonia;

// Equipamento não é carga: sai dos itens soltos e continua no corpo durante o trabalho e o desmaio.
public sealed partial class Colonia
{
    /// <summary>Ordem direta de buscar e vestir. Uma reserva de outra tarefa faz o pedido esperar com motivo.</summary>
    public Tarefa OrdenarVestir(Gelmo gelmo, Item item) => Ordenar(gelmo, TipoTarefa.Vestir, item.Celula, item);

    /// <summary>Ordem direta de tirar a peça deste lugar do corpo e deixá-la no chão.</summary>
    public Tarefa OrdenarTirar(Gelmo gelmo, string lugar)
    {
        var tarefa = Ordenar(gelmo, TipoTarefa.Tirar, gelmo.Celula);
        tarefa.LugarDoCorpo = lugar;
        return tarefa;
    }

    public float GolpeDe(Gelmo gelmo)
    {
        var golpe = 0f;
        foreach (var item in gelmo._equipamentos.Values)
            golpe = Math.Max(golpe, _tiposDeItem![item.Tipo].Equipamento!.Golpe);
        return golpe > 0f ? golpe : _tiposDeItem?["base:martelo"].Equipamento?.Golpe ?? 0f;
    }

    /// <summary>Soma das frações de defesa; no máximo todo o dano recebido.</summary>
    public float DefesaDe(Gelmo gelmo)
    {
        var defesa = 0f;
        foreach (var item in gelmo._equipamentos.Values) defesa += _tiposDeItem![item.Tipo].Equipamento!.Defesa;
        return Math.Min(1f, defesa);
    }

    /// <summary>Soma das frações de lentidão ao andar, limitada a 100%. Não altera trabalho, golpes, nado ou queda.</summary>
    public float LentidaoDe(Gelmo gelmo)
    {
        var lentidao = 0f;
        foreach (var item in gelmo._equipamentos.Values) lentidao += _tiposDeItem![item.Tipo].Equipamento!.Lentidao;
        return Math.Min(1f, lentidao);
    }

    private void Vestir(Gelmo gelmo, Tarefa tarefa)
    {
        var item = tarefa.Item!;
        if (item.Quantidade == 0 || item.Carregador is not null || item.VestidoPor is not null || !_itens.Contains(item))
        {
            Bloquear(tarefa, Motivo.ItemIndisponivel);
            return;
        }
        var lugar = _tiposDeItem![item.Tipo].Equipamento!.Lugar;
        Tirar(gelmo, lugar);
        _itensNoChao.Remove(item.Celula);
        _itens.Remove(item);
        item.VestidoPor = gelmo;
        gelmo._equipamentos.Add(lugar, item);
        Concluir(tarefa);
        ReverTarefasDeItens();
    }

    private void Tirar(Gelmo gelmo, string lugar)
    {
        if (!gelmo._equipamentos.Remove(lugar, out var antiga)) return;
        antiga.VestidoPor = null;
        _itens.Add(antiga);
        PorNoChao(antiga, gelmo.Celula);
    }
}
