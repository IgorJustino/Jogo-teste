namespace Simulacao.Colonia;

// O que o jogador manda nos armazéns: o que cada um aceita e a limpeza do que está solto no chão.
public sealed partial class Colonia
{
    /// <summary>Em Posto.SoAceita: o armazém não recebe nada e vai sendo esvaziado.</summary>
    public const string Nada = "";

    /// <summary>Escolhe o que um armazém aceita: null é tudo, Nada é nada, ou um item só.</summary>
    public void DefinirAceite(Posto posto, string? item)
    {
        if (!posto.Tipo.Universal || !_postos.Contains(posto) || posto.SoAceita == item) return;
        posto.SoAceita = item;
        CancelarAutomaticas(t => t.Tipo == TipoTarefa.Levar && t.Item is { Carregador: null } levado && _lugares.TryGetValue(t.Destino, out var lugar) && lugar.Posto == posto && !posto.Aceita(levado.Tipo));
        ReverTarefasDeItens();
    }

    /// <summary>Está guardado num armazém que já não quer este item.</summary>
    private bool Recusado(Item item) => _lugares.TryGetValue(item.Celula, out var lugar) && lugar.Posto is { } posto && !posto.Aceita(item.Tipo);

    /// <summary>Quantos montes esperam outro armazém para sair deste.</summary>
    public int EsperandoSair(Posto posto)
    {
        var total = 0;
        foreach (var (c, _) in posto.Celulas())
            if (ItemEm(c) is { } monte && !posto.Aceita(monte.Tipo)) total++;
        return total;
    }

    /// <summary>O item guardado no armazém, quantos há e quantos cabem, ou null se está vazio.</summary>
    public (string Tipo, int Quantidade, int Cabem)? Guardado(Posto posto)
    {
        (string Tipo, int Quantidade, int Cabem)? tudo = null;
        foreach (var (c, _) in posto.Celulas())
            if (ItemEm(c) is { Quantidade: > 0 } monte && (tudo is null || tudo.Value.Tipo == monte.Tipo))
                tudo = (monte.Tipo, (tudo?.Quantidade ?? 0) + monte.Quantidade, (tudo?.Cabem ?? 0) + Capacidade(c, monte.Tipo));
        return tudo;
    }

    /// <summary>
    /// Manda recolher na frente o que está solto na área, ou só um tipo de item. Devolve quantos montes foram marcados e
    /// quantos deles não têm hoje armazém que os receba: esses ficam marcados, esperando.
    /// </summary>
    public (int Marcados, int SemLugar) PedirLimpeza(Celula menor, Celula maior, string? tipo = null)
    {
        var (marcados, semLugar) = (0, 0);
        foreach (var item in _itensNoChao.Values)
        {
            if ((tipo is not null && item.Tipo != tipo) || !Solto(item) || !Dentro(item.Celula, menor, maior)) continue;
            item.Recolher = true;
            marcados++;
            if (!TemArmazemPara(item.Tipo)) semLugar++;
        }
        foreach (var tarefa in _tarefas)
            if (tarefa is { Tipo: TipoTarefa.Levar, Automatica: true, Item.Recolher: true }) tarefa.Propria = Prioridade.Alta;
        return (marcados, semLugar);
    }

    /// <summary>Desmarca a limpeza na área. Devolve quantos montes estavam marcados.</summary>
    public int CancelarLimpeza(Celula menor, Celula maior)
    {
        var total = 0;
        foreach (var item in _itensNoChao.Values)
        {
            if (!item.Recolher || !Dentro(item.Celula, menor, maior)) continue;
            item.Recolher = false;
            total++;
            foreach (var tarefa in _tarefas)
                if (tarefa.Item == item && tarefa.Tipo == TipoTarefa.Levar) tarefa.Propria = null;
        }
        return total;
    }

    /// <summary>Os montes que o jogador mandou recolher e ainda estão no chão.</summary>
    public IEnumerable<Item> ParaRecolher() => _itensNoChao.Values.Where(i => i.Recolher && i.Quantidade > 0);

    /// <summary>Há algum armazém pronto que aceite o item, com espaço.</summary>
    public bool TemArmazemPara(string tipo)
    {
        foreach (var (c, lugar) in _lugares)
        {
            if (lugar.Posto is not { Pronto: true, Tipo.Guarda: true } posto || !posto.Aceita(tipo)) continue;
            if (ItemEm(c) is not { } monte ? lugar.Tipo == tipo || posto.Tipo.Universal : monte.Tipo == tipo && monte.Quantidade < Capacidade(c, tipo)) return true;
        }
        return false;
    }

    private bool Solto(Item item) => item.Quantidade > 0 && item.Carregador is null && item.VestidoPor is null && item.Enxame is null && !_lugares.ContainsKey(item.Celula);

    // A altura não conta: a área vale do alto das encostas até o pé delas.
    private static bool Dentro(Celula c, Celula menor, Celula maior) => c.X >= menor.X && c.X <= maior.X && c.Z >= menor.Z && c.Z <= maior.Z;
}
