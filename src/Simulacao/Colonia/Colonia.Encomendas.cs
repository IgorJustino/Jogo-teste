namespace Simulacao.Colonia;

/// <summary>Um pedido na fila, na ordem de chegada. Restante inclui a peça em produção.</summary>
public sealed class Encomenda
{
    public required int Id { get; init; }
    public required int Receita { get; init; }
    public int Restante { get; internal set; }
}

public sealed partial class Colonia
{
    private bool RecebeEncomenda(Celula c, Item item)
    {
        if (!_lugares.TryGetValue(c, out var lugar) || lugar is not { Entrada: true, Posto.Tipo.SobEncomenda: true }) return true;
        var guardado = ItemEm(c)?.Quantidade ?? 0;
        return guardado < lugar.Meta && (item.Carregador is null || guardado + item.Quantidade <= lugar.Meta);
    }

    /// <summary>Acrescenta um pedido ao fim da fila; aceita pedidos enquanto a bancada é montada.</summary>
    public Encomenda Encomendar(Posto posto, int receita, int quantidade = 1)
    {
        if (!_postos.Contains(posto) || !posto.Tipo.SobEncomenda) throw new ArgumentException("O posto precisa produzir sob encomenda.", nameof(posto));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)receita, (uint)posto.Tipo.Opcoes.Count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantidade);
        var pedido = new Encomenda { Id = _proximoId++, Receita = receita, Restante = quantidade };
        posto._encomendas.Add(pedido);
        if (posto._encomendas.Count == 1) AtualizarEncomenda(posto);
        return pedido;
    }

    /// <summary>Cancela até esta quantidade do que falta, incluindo trabalho parcial. Material entregue volta ao chão.</summary>
    public void CancelarEncomenda(Posto posto, Encomenda pedido, int quantidade = int.MaxValue)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantidade);
        if (!_postos.Contains(posto) || !posto._encomendas.Contains(pedido)) return;
        var primeira = posto._encomendas[0] == pedido;
        pedido.Restante -= Math.Min(quantidade, pedido.Restante);
        if (pedido.Restante == 0) posto._encomendas.Remove(pedido);
        if (primeira) AtualizarEncomenda(posto);
    }

    private void AtualizarEncomenda(Posto posto)
    {
        if (posto._encomendas.Count > 0) posto.Escolhida = posto._encomendas[0].Receita;
        if (!posto.Pronto) return;
        CancelarAutomaticas(t => t.Posto == posto || posto.Entradas.Contains(t.Destino));
        // Esvazia antes de redefinir os lugares, para o material liberado não ficar retido como entrada.
        foreach (var c in posto.Entradas)
        {
            if (!_itensNoChao.Remove(c, out var item)) continue;
            PorNoChao(item, posto.Canto);
        }
        DefinirLugares(posto);
        Escalar(posto);
        ReverTarefasDeItens();
    }
}
