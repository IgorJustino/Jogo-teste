using Simulacao.Conteudo;

namespace Simulacao.Colonia;

/// <summary>Um pedido na fila, na ordem de chegada. Restante inclui a peça em produção.</summary>
public sealed class Encomenda
{
    public required int Id { get; init; }
    public required int Receita { get; init; }
    public int Restante { get; internal set; }

    /// <summary>O nome do conjunto de que a peça faz parte, ou null se foi pedida solta.</summary>
    public string? Conjunto { get; internal set; }

    /// <summary>Separa um conjunto do outro, igual e pedido em seguida. Zero nas peças soltas.</summary>
    public int Lote { get; internal set; }
}

public sealed partial class Colonia
{
    private bool RecebeEncomenda(Celula c, Item item)
    {
        if (!_lugares.TryGetValue(c, out var lugar) || lugar is not { Entrada: true, Posto.PorFila: true }) return true;
        var guardado = ItemEm(c)?.Quantidade ?? 0;
        return guardado < lugar.Meta && (item.Carregador is null || guardado + item.Quantidade <= lugar.Meta);
    }

    /// <summary>Se o posto aceita uma fila de pedidos: os de encomenda e os que têm mais de uma receita para escolher.</summary>
    public static bool AceitaFila(TipoPosto tipo) =>
        tipo.SobEncomenda || (tipo.Opcoes.Count > 1 && tipo.Vagas == 1 && tipo.Opcoes.All(r => r.Sai is not null && r.Segundos > 0f));

    /// <summary>
    /// Acrescenta um pedido ao fim da fila; aceita pedidos enquanto a bancada é montada. O posto que produzia sem parar
    /// passa a fazer só o que está na fila.
    /// </summary>
    public Encomenda Encomendar(Posto posto, int receita, int quantidade = 1)
    {
        if (!_postos.Contains(posto) || !AceitaFila(posto.Tipo)) throw new ArgumentException("O posto não aceita encomendas.", nameof(posto));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)receita, (uint)posto.Tipo.Opcoes.Count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantidade);
        if (!posto.Tipo.SobEncomenda) posto.SoFila = true;
        var pedido = new Encomenda { Id = _proximoId++, Receita = receita, Restante = quantidade };
        posto._encomendas.Add(pedido);
        if (posto._encomendas.Count == 1) AtualizarEncomenda(posto);
        return pedido;
    }

    /// <summary>Mais uma peça no fim da fila: o clique repetido soma no mesmo pedido.</summary>
    public void Pedir(Posto posto, int receita)
    {
        if (posto._encomendas is [.., var ultimo] && ultimo.Receita == receita && ultimo.Lote == 0) ultimo.Restante++;
        else Encomendar(posto, receita);
    }

    /// <summary>Põe na fila, uma a uma, todas as peças do conjunto.</summary>
    public void EncomendarConjunto(Posto posto, Conjunto conjunto)
    {
        var lote = posto._encomendas.Count == 0 ? 1 : posto._encomendas.Max(p => p.Lote) + 1;
        foreach (var peca in conjunto.Pecas)
        {
            var receita = 0;
            while (receita < posto.Tipo.Opcoes.Count && posto.Tipo.Opcoes[receita].Sai != peca) receita++;
            var pedido = Encomendar(posto, receita);
            (pedido.Conjunto, pedido.Lote) = (conjunto.Nome, lote);
        }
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

    /// <summary>Tira uma peça do pedido. Se ainda sobram outras iguais nele, o trabalho e o material ficam como estão.</summary>
    public void TirarPeca(Posto posto, Encomenda pedido)
    {
        if (posto._encomendas.Contains(pedido) && pedido.Restante > 1) pedido.Restante--;
        else CancelarEncomenda(posto, pedido, 1);
    }

    /// <summary>Esvazia a fila. O posto fica parado até um novo pedido.</summary>
    public void LimparFila(Posto posto)
    {
        if (!_postos.Contains(posto) || !AceitaFila(posto.Tipo)) return;
        (posto.SoFila, posto.Repetir) = (!posto.Tipo.SobEncomenda, false);
        posto._encomendas.Clear();
        AtualizarEncomenda(posto);
    }

    /// <summary>
    /// Com Repetir, a peça pronta volta para o fim da fila. Ligado num posto de fila vazia que não é de encomenda,
    /// ele volta a produzir sem parar a última receita.
    /// </summary>
    public void DefinirRepetir(Posto posto, bool repetir)
    {
        if (!_postos.Contains(posto) || !posto.PorFila) return;
        if (repetir && posto.SoFila && posto._encomendas.Count == 0)
        {
            (posto.SoFila, posto.Repetir) = (false, false);
            AtualizarEncomenda(posto);
        }
        else posto.Repetir = repetir;
    }

    /// <summary>Uma peça do primeiro pedido ficou pronta.</summary>
    private void BaixarEncomenda(Posto posto)
    {
        var pedido = posto._encomendas[0];
        if (posto.Repetir)
        {
            var ultimo = posto._encomendas[^1];
            if (ultimo.Receita == pedido.Receita && ultimo.Lote == pedido.Lote) ultimo.Restante++;
            else posto._encomendas.Add(new Encomenda { Id = _proximoId++, Receita = pedido.Receita, Restante = 1, Conjunto = pedido.Conjunto, Lote = pedido.Lote });
        }
        if (--pedido.Restante == 0)
        {
            posto._encomendas.RemoveAt(0);
            AtualizarEncomenda(posto);
        }
        else Escalar(posto);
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
