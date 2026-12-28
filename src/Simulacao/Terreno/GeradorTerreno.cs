using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>Mapa recém-gerado: os blocos, o que cresce sobre eles e a altura da água.</summary>
public sealed record Mapa(Mundo Mundo, IReadOnlyList<Planta> Plantas, float NivelAgua);

/// <summary>
/// Cria um vale de rio com encostas em degraus. A mesma semente gera sempre o mesmo mapa.
/// As alturas são a do chão, ou seja, a do primeiro espaço livre acima do bloco do topo.
/// </summary>
public static class GeradorTerreno
{
    public const int Lado = 256;
    public const int Altura = 64;
    public const int LadoAreaInicial = 40;

    internal const float NivelAgua = 6.7f;
    internal const int AlturaDaNeve = 40;

    private const int ChaoMinimo = 3;
    private const int ChaoMaximo = 51;
    private const int ChaoInicial = 9;
    private const int CamadaDeTerra = 3;
    private const int VeiosDeFerro = 420;
    private const int VeiosDeCobre = 520;
    private const int FunduraDoCobre = 10;
    private const int BlocosPorVeio = 14;
    private const float InclinacaoDaRocha = 1.19f; // tangente de 50°

    public static Mapa Gerar(CatalogoBlocos catalogo, int semente)
    {
        var alturas = new float[Lado, Lado];
        for (var z = 0; z < Lado; z++)
        for (var x = 0; x < Lado; x++)
            alturas[x, z] = AlturaEm(x, z, semente);

        var mundo = new Mundo(Lado, Altura, Lado);
        var pedra = catalogo.IndiceDe("base:pedra");
        var terra = catalogo.IndiceDe("base:terra");
        var grama = catalogo.IndiceDe("base:grama");
        var neve = catalogo.IndiceDe("base:neve");
        var chao = new int[Lado, Lado];
        var gramado = new bool[Lado, Lado];

        for (var z = 0; z < Lado; z++)
        for (var x = 0; x < Lado; x++)
        {
            var topo = (int)MathF.Round(alturas[x, z]);
            chao[x, z] = topo;

            if (topo > AlturaDaNeve)
            {
                mundo.PreencherColuna(x, z, 0, topo - 1, pedra);
                mundo.PreencherColuna(x, z, topo - 1, topo, neve);
            }
            else if (Inclinacao(alturas, x, z) > InclinacaoDaRocha)
            {
                mundo.PreencherColuna(x, z, 0, topo, pedra);
            }
            else
            {
                gramado[x, z] = topo > NivelAgua;
                mundo.PreencherColuna(x, z, 0, topo - 1 - CamadaDeTerra, pedra);
                mundo.PreencherColuna(x, z, topo - 1 - CamadaDeTerra, topo - 1, terra);
                mundo.PreencherColuna(x, z, topo - 1, topo, gramado[x, z] ? grama : terra);
            }
        }

        // O cobre é comum e raso; o ferro aparece menos nos paredões e vai até o fundo.
        EspalharVeios(mundo, chao, pedra, catalogo.IndiceDe("base:pedra_ferro"), new Random(semente + 31), VeiosDeFerro, 4, Altura);
        EspalharVeios(mundo, chao, pedra, catalogo.IndiceDe("base:pedra_cobre"), new Random(semente + 57), VeiosDeCobre, 2, FunduraDoCobre);
        mundo.MarcarTudo();
        return new Mapa(mundo, GeradorPlantas.Gerar(chao, gramado, semente), NivelAgua);
    }

    /// <summary>
    /// Veios de minério dentro da pedra. Um a cada tantos começa num paredão, para dar para ver de fora;
    /// os outros ficam até a fundura dada abaixo do chão.
    /// </summary>
    private static void EspalharVeios(Mundo mundo, int[,] chao, byte pedra, byte minerio, Random sorteio, int veios, int umExpostoACada, int fundura)
    {
        var paredes = new List<(int X, int Z)>();
        for (var z = 1; z < Lado - 1; z++)
        for (var x = 1; x < Lado - 1; x++)
            if (mundo.Obter(x, chao[x, z] - 1, z) == pedra) paredes.Add((x, z));

        for (var veio = 0; veio < veios; veio++)
        {
            var exposto = veio % umExpostoACada == 0 && paredes.Count > 0;
            var (x, z) = exposto ? paredes[sorteio.Next(paredes.Count)] : (sorteio.Next(Lado), sorteio.Next(Lado));
            var y = exposto ? chao[x, z] - 1 : sorteio.Next(Math.Max(1, chao[x, z] - fundura), chao[x, z]);
            for (var i = 0; i < BlocosPorVeio; i++)
            {
                if (mundo.Obter(x, y, z) == pedra) mundo.PreencherColuna(x, z, y, y + 1, minerio);
                var passo = sorteio.Next(2) * 2 - 1;
                switch (sorteio.Next(3))
                {
                    case 0: x = Math.Clamp(x + passo, 0, Lado - 1); break;
                    case 1: y = Math.Clamp(y + passo, 1, Altura - 1); break;
                    default: z = Math.Clamp(z + passo, 0, Lado - 1); break;
                }
            }
        }
    }

    /// <summary>Quadrado plano no centro do mapa, reservado para o começo do jogo.</summary>
    internal static bool NaAreaInicial(int x, int z) =>
        Math.Abs(x - (Lado - 1) / 2f) < LadoAreaInicial / 2f && Math.Abs(z - (Lado - 1) / 2f) < LadoAreaInicial / 2f;

    private static float AlturaEm(int x, int z, int semente)
    {
        var fase = semente % 100;
        var rio = 78f + 10f * MathF.Sin(z / 38f + fase) + 4f * MathF.Sin(z / 15f + fase * 2);
        var distancia = x - rio;

        // Quanto se subiu da encosta: 0 no vale, 1 no alto. O lado leste tem um vale mais largo.
        var recorte = Ruido.Em(x / 24f, z / 24f, semente) * 14f;
        var subida = distancia < 0
            ? (-distancia - 22f - recorte) / 42f
            : (distancia - 78f - recorte) / 66f;
        subida = Math.Clamp(subida, 0f, 1f);

        var altura = 8.4f + Ruido.Em(x / 20f, z / 20f, semente + 1) * 1.8f;
        altura += 44f * MathF.Pow(subida, 1.15f) * (0.6f + 0.55f * Ruido.Em(x / 27f, z / 27f, semente + 2));

        const float degrau = 5f;
        var parte = altura / degrau;
        var emDegraus = (MathF.Floor(parte) + Ruido.Suavizar((parte - MathF.Floor(parte) - 0.5f) / 0.5f)) * degrau;
        altura = float.Lerp(altura, emDegraus, 0.8f * Ruido.Suavizar(subida * 8f));

        var foraDaArea = Math.Max(Math.Abs(x - (Lado - 1) / 2f), Math.Abs(z - (Lado - 1) / 2f)) - LadoAreaInicial / 2f;
        altura = float.Lerp(altura, ChaoInicial, Ruido.Suavizar(1f - foraDaArea / 8f));

        var margem = float.Lerp(ChaoMinimo, 8.4f, Ruido.Suavizar((Math.Abs(distancia) - 3.5f) / 6f));
        if (Math.Abs(distancia) < 9.5f) altura = Math.Min(altura, margem);

        return Math.Clamp(altura, ChaoMinimo, ChaoMaximo);
    }

    private static float Inclinacao(float[,] alturas, int x, int z)
    {
        int x0 = Math.Max(x - 1, 0), x1 = Math.Min(x + 1, Lado - 1);
        int z0 = Math.Max(z - 1, 0), z1 = Math.Min(z + 1, Lado - 1);
        var dx = (alturas[x1, z] - alturas[x0, z]) / (x1 - x0);
        var dz = (alturas[x, z1] - alturas[x, z0]) / (z1 - z0);
        return MathF.Sqrt(dx * dx + dz * dz);
    }
}
