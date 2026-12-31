using Simulacao.Conteudo;

namespace Simulacao.Colonia;

// Marcos: os objetivos de longo prazo, em estrelas. O que cada um pede vem de marcos.json.
public sealed partial class Colonia
{
    private readonly Dictionary<string, int> _contadores = [];
    private readonly HashSet<string> _cumpridos = [];

    public IReadOnlyList<Marco> Marcos => _catalogos?.Marcos ?? [];

    /// <summary>Um objetivo cumprido continua cumprido, mesmo que a colônia diminua depois.</summary>
    public bool Cumprido(Objetivo objetivo) => _cumpridos.Contains(objetivo.Id);

    public bool Completo(Marco marco) => marco.Objetivos.All(Cumprido);

    /// <summary>Quantas estrelas estão acesas. Elas acendem em ordem.</summary>
    public int Estrelas => Marcos.TakeWhile(Completo).Count();

    private void Contar(string chave, int quantos = 1) => Somar(_contadores, chave, quantos);

    /// <summary>Quanto já se tem do que o objetivo conta.</summary>
    public int Progresso(Objetivo objetivo)
    {
        var (tipo, id) = objetivo.Conta.IndexOf(':') is > 0 and var corte ? (objetivo.Conta[..corte], objetivo.Conta[(corte + 1)..]) : (objetivo.Conta, "");
        return tipo switch
        {
            "gelmos" => _gelmos.Count,
            "invasoes" => OndasVencidas,
            "equipados" => _gelmos.Count(SoLuta),
            "posto" => _postos.Count(p => p.Pronto && p.Tipo.Id == id),
            "guardar" => _itens.Where(i => i.Tipo == id && i.VestidoPor is null).Sum(i => i.Quantidade),
            // "construir", "viagens" e "produzir:item" contam o que já aconteceu.
            _ => _contadores.GetValueOrDefault(objetivo.Conta),
        };
    }

    private void ConferirMarcos()
    {
        foreach (var marco in Marcos)
            foreach (var objetivo in marco.Objetivos)
                if (!Cumprido(objetivo) && Progresso(objetivo) >= objetivo.Quanto) _cumpridos.Add(objetivo.Id);
    }
}
