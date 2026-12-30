namespace Simulacao.Colonia;

// Equipamento não é carga: sai dos itens soltos e continua no corpo durante o desmaio.
// Com peça de combate no corpo, o Gelmo só luta: anda, come, descansa e troca de peça, mas não trabalha nem carrega.
public sealed partial class Colonia
{
    /// <summary>Ordem direta de buscar e vestir. Uma reserva de outra tarefa faz o pedido esperar com motivo.</summary>
    public Tarefa OrdenarVestir(Gelmo gelmo, Item item) => Ordenar(gelmo, TipoTarefa.Vestir, item.Celula, item);

    /// <summary>Verdadeiro com qualquer peça de combate no corpo; ferramentas não contam.</summary>
    public bool SoLuta(Gelmo gelmo)
    {
        foreach (var item in gelmo._equipamentos.Values)
            if (!_tiposDeItem![item.Tipo].Equipamento!.Ferramenta) return true;
        return false;
    }

    /// <summary>Há trabalho livre no quadro, mas toda a colônia está equipada para a luta.</summary>
    public bool TrabalhoSemNinguem =>
        _gelmos.Count > 0 && _gelmos.TrueForAll(SoLuta) &&
        _tarefas.Exists(t => t.Dono is null && t.Estado == EstadoTarefa.Livre && Nivel(t) != (int)Prioridade.Parada);

    private static bool EhTrabalho(TipoTarefa tipo) => tipo is TipoTarefa.Pegar or TipoTarefa.Levar or >= TipoTarefa.Cavar;

    /// <summary>Salvamentos antigos podem ter um Gelmo equipado no meio de um trabalho: a tarefa volta ao quadro e a carga, ao chão.</summary>
    private void PararTrabalhoDeQuemSoLuta()
    {
        foreach (var gelmo in _gelmos)
            if (SoLuta(gelmo) && (gelmo.Tarefa is { } tarefa && EhTrabalho(tarefa.Tipo) || gelmo.Item is not null && gelmo.Tarefa?.Tipo != TipoTarefa.Comer))
                LargarTudo(gelmo);
    }

    /// <summary>Ordem direta de tirar a peça deste lugar do corpo e deixá-la no chão. Sem lugar, tira todas.</summary>
    public Tarefa OrdenarTirar(Gelmo gelmo, string? lugar = null)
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

    /// <summary>Soma das frações de lentidão ao andar, limitada a 100%. Não altera golpes, nado ou queda.</summary>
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
