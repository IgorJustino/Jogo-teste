using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>Mapa recém-gerado: os blocos, o que cresce sobre eles e a altura da água.</summary>
public sealed record Mapa(Mundo Mundo, IReadOnlyList<Planta> Plantas, float NivelAgua);

/// <summary>
/// Cria o mundo Três picos: campo aberto com um rio, montanhas nos cantos e encostas em degraus.
/// A semente muda os detalhes; as montanhas ficam sempre no mesmo canto. A mesma semente gera sempre o mesmo mapa.
/// As alturas são a do chão, ou seja, a do primeiro espaço livre acima do bloco do topo.
/// </summary>
public static class GeradorTerreno
{
    public const int Lado = 256;
    public const int Altura = 96;
    public const int LadoAreaInicial = 40;

    /// <summary>Camadas de pedra a mais embaixo do relevo. Do chão do começo até o fundo, que não se cava, são 32.</summary>
    internal const int Fundo = 24;

    internal const float NivelAgua = 6.7f + Fundo;
    internal const int AlturaDaNeve = 40 + Fundo;

    private const int ChaoMinimo = 3;
    private const int ChaoMaximo = 51;
    private const int ChaoInicial = 9;
    private const int CamadaDeTerra = 3;
    private const float InclinacaoDaRocha = 1.19f; // tangente de 50°

    public static Mapa Gerar(CatalogoBlocos catalogo, int semente)
    {
        var alturas = new float[Lado, Lado];
        for (var z = 0; z < Lado; z++)
        for (var x = 0; x < Lado; x++)
            alturas[x, z] = AlturaEm(x, z, semente) + Fundo;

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

        var rochas = new GeradorMinerios(mundo, chao, gramado, catalogo, semente).Espalhar();
        mundo.MarcarTudo();
        return new Mapa(mundo, [.. rochas, .. GeradorPlantas.Gerar(chao, gramado, semente)], NivelAgua);
    }

    /// <summary>Quadrado plano no centro do mapa, reservado para o começo do jogo.</summary>
    internal static bool NaAreaInicial(int x, int z) =>
        Math.Abs(x - (Lado - 1) / 2f) < LadoAreaInicial / 2f && Math.Abs(z - (Lado - 1) / 2f) < LadoAreaInicial / 2f;

    /// <summary>Onde passa o meio do rio nesta fila.</summary>
    internal static float Rio(float z) => 80f + 13f * MathF.Sin(z / 36f + 2f) + 4f * MathF.Sin(z / 14f);

    // As montanhas: meio, raio e altura acima do campo. A primeira é o morro do cobre, encostado na maior delas.
    private static readonly (float X, float Z, float Raio, float Altura)[] Montes =
        [(182, 88, 36, 19), (214, 30, 62, 44), (26, 206, 58, 34), (22, 36, 56, 46), (226, 214, 34, 15)];

    private static float AlturaEm(int x, int z, int semente)
    {
        var altura = 8.4f + Camadas(x, z, 22f, semente) * 3.2f;
        for (var i = 0; i < Montes.Length; i++)
        {
            var (mx, mz, raio, alto) = Montes[i];
            // O ruído recorta a beirada e quebra o cume, para não ficar um cone.
            var longe = MathF.Sqrt((x - mx) * (x - mx) + (z - mz) * (z - mz)) / raio + (Camadas(x, z, 26f, semente + 40 + i) - 0.5f) * 0.75f;
            altura += alto * MathF.Pow(Ruido.Suavizar(1.08f - longe), 0.85f) * (0.72f + 0.5f * Camadas(x, z, 18f, semente + 60 + i));
        }

        // Perto do rio a montanha abre um vale, com a encosta irregular.
        var doRio = MathF.Abs(x - Rio(z));
        altura = Math.Min(altura, 8.4f + Math.Max(0f, doRio - 12f) * (0.5f + 1.9f * Camadas(x, z, 20f, semente + 80)));

        if (altura > 13f)
        {
            const float degrau = 5f;
            var parte = altura / degrau;
            var emDegraus = (MathF.Floor(parte) + Ruido.Suavizar((parte - MathF.Floor(parte) - 0.5f) / 0.5f)) * degrau;
            altura = float.Lerp(altura, emDegraus, 0.75f);
        }

        var foraDaArea = Math.Max(Math.Abs(x - (Lado - 1) / 2f), Math.Abs(z - (Lado - 1) / 2f)) - LadoAreaInicial / 2f;
        altura = float.Lerp(altura, ChaoInicial, Ruido.Suavizar(1f - foraDaArea / 8f));

        var margem = float.Lerp(ChaoMinimo, 8.4f, Ruido.Suavizar((doRio - 3.5f) / 6f));
        if (doRio < 9.5f) altura = Math.Min(altura, margem);

        return Math.Clamp(altura, ChaoMinimo, ChaoMaximo);
    }

    /// <summary>Três ruídos somados, do grande ao pequeno, de 0 a 1.</summary>
    private static float Camadas(float x, float z, float tamanho, int semente) =>
        (Ruido.Em(x / tamanho, z / tamanho, semente) * 4f + Ruido.Em(x / tamanho * 2f, z / tamanho * 2f, semente + 9) * 2f
            + Ruido.Em(x / tamanho * 4f, z / tamanho * 4f, semente + 17)) / 7f;

    private static float Inclinacao(float[,] alturas, int x, int z)
    {
        int x0 = Math.Max(x - 1, 0), x1 = Math.Min(x + 1, Lado - 1);
        int z0 = Math.Max(z - 1, 0), z1 = Math.Min(z + 1, Lado - 1);
        var dx = (alturas[x1, z] - alturas[x0, z]) / (x1 - x0);
        var dz = (alturas[x, z1] - alturas[x, z0]) / (z1 - z0);
        return MathF.Sqrt(dx * dx + dz * dz);
    }
}
