using System.Text.Json;

namespace Simulacao.Conteudo;

/// <summary>Quantos Ocos vêm numa onda, a vida de cada um e o golpe deles nos Gelmos. Entre um ponto e outro, os três sobem aos poucos.</summary>
public sealed record PontoDaOnda(int Onda, int Ocos, float Vida = Colonia.Oco.VidaComum, float Golpe = Colonia.Oco.GolpeComum);

/// <summary>Quantos Gelmos a árvore-mãe sustenta depois de tantas ondas vencidas.</summary>
public sealed record LimiteDeGelmos(int OndasVencidas, int Gelmos);

/// <summary>
/// Tempos do calendário e progressão das ondas, em segundos e noites. PrimeirosDias troca a duração da parte clara dos
/// primeiros dias, para o começo ser mais calmo. Depois do último ponto de Ondas, a quantidade não muda mais.
/// Vencer a onda da primeira meta é a vitória; as metas seguintes são desafio. Sem LimitesDeGelmos, a árvore não limita ninguém.
/// </summary>
public sealed record TipoInvasoes(int DiaSegundos, int EntardecerSegundos, int NoiteSegundos,
    int PrimeiraNoite, int IntervaloNoites, PontoDaOnda[] Ondas,
    int DoisLadosDesdeNoite, int IntervaloEntradasSegundos, int AvisoSegundos, int[]? PrimeirosDias = null,
    int[]? Metas = null, LimiteDeGelmos[]? LimitesDeGelmos = null)
{
    public long CicloSegundos => (long)DiaSegundos + EntardecerSegundos + NoiteSegundos;
    public int QuantidadeMaxima => Ondas[^1].Ocos;

    internal static TipoInvasoes Ler(string json)
    {
        var tipo = JsonSerializer.Deserialize<TipoInvasoes>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new FormatException("Invasões: falta a configuração.");
        var ondas = tipo.Ondas ?? [];
        var crescem = ondas.Length > 0 && ondas[0] is { Onda: 1, Ocos: > 0, Vida: > 0f, Golpe: > 0f };
        for (var i = 1; i < ondas.Length && crescem; i++) crescem = ondas[i] is { } p && ondas[i - 1] is var antes &&
            p.Onda > antes.Onda && p.Ocos >= antes.Ocos && p.Vida >= antes.Vida && p.Golpe >= antes.Golpe && float.IsFinite(p.Vida) && float.IsFinite(p.Golpe);
        if (!crescem) throw new FormatException("Invasões: ondas começa na onda 1, com pelo menos 1 Oco, vida e golpe, e as seguintes vêm em ordem, sem diminuir.");
        if (tipo.DiaSegundos <= 0 || tipo.EntardecerSegundos <= 0 || tipo.NoiteSegundos <= 0 || (tipo.PrimeirosDias ?? []).Any(d => d <= 0) ||
            tipo.PrimeiraNoite < 1 || tipo.IntervaloNoites < 1 ||
            tipo.DoisLadosDesdeNoite < tipo.PrimeiraNoite || tipo.IntervaloEntradasSegundos < 1 ||
            tipo.AvisoSegundos < 1 || tipo.AvisoSegundos > (tipo.PrimeirosDias ?? []).Append(tipo.DiaSegundos).Min() + (long)tipo.EntardecerSegundos ||
            tipo.QuantidadeMaxima > tipo.NoiteSegundos / 2)
            throw new FormatException("Invasões: as durações devem ser positivas, com o aviso antes da noite e no máximo 1 Oco por segundo na primeira metade dela.");
        var metas = tipo.Metas ?? [];
        for (var i = 0; i < metas.Length; i++)
            if (metas[i] <= (i == 0 ? 0 : metas[i - 1])) throw new FormatException("Invasões: metas são números de ondas, em ordem.");
        var limites = tipo.LimitesDeGelmos ?? [];
        for (var i = 0; i < limites.Length; i++)
            if (limites[i] is not { Gelmos: > 0 } l || (i == 0 ? l.OndasVencidas != 0 : l.OndasVencidas <= limites[i - 1].OndasVencidas || l.Gelmos < limites[i - 1].Gelmos))
                throw new FormatException("Invasões: limitesDeGelmos começa em 0 ondas vencidas, e os seguintes vêm em ordem, sem diminuir.");
        return tipo;
    }
}
