using System.Text.Json;

namespace Simulacao.Conteudo;

/// <summary>Tempos do calendário e progressão das ondas, em segundos e noites.</summary>
public sealed record TipoInvasoes(int DiaSegundos, int EntardecerSegundos, int NoiteSegundos,
    int PrimeiraNoite, int IntervaloNoites, int QuantidadeInicial, int AumentoPorAtaque,
    int QuantidadeMaxima, int DoisLadosDesdeNoite, int IntervaloEntradasSegundos, int AvisoSegundos)
{
    public long CicloSegundos => (long)DiaSegundos + EntardecerSegundos + NoiteSegundos;

    internal static TipoInvasoes Ler(string json)
    {
        var tipo = JsonSerializer.Deserialize<TipoInvasoes>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new FormatException("Invasões: falta a configuração.");
        if (tipo.DiaSegundos <= 0 || tipo.EntardecerSegundos <= 0 || tipo.NoiteSegundos <= 0 ||
            tipo.PrimeiraNoite < 1 || tipo.IntervaloNoites < 1 || tipo.QuantidadeInicial < 1 ||
            tipo.AumentoPorAtaque < 1 || tipo.QuantidadeMaxima < tipo.QuantidadeInicial ||
            tipo.DoisLadosDesdeNoite < tipo.PrimeiraNoite || tipo.IntervaloEntradasSegundos < 1 ||
            tipo.AvisoSegundos < 1 || tipo.AvisoSegundos > tipo.DiaSegundos + (long)tipo.EntardecerSegundos ||
            (tipo.QuantidadeMaxima - 1L) * tipo.IntervaloEntradasSegundos >= tipo.NoiteSegundos)
            throw new FormatException("Invasões: durações e progressão devem ser positivas; aviso antes da noite e entradas dentro dela.");
        return tipo;
    }
}
