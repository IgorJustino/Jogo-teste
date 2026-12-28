namespace Simulacao.Terreno;

/// <summary>Algo apoiado no chão. X e Z ficam no centro do bloco; Giro em radianos; Escala 1 é o tamanho do modelo.</summary>
public readonly record struct Planta(string Tipo, float X, int Y, float Z, float Giro, float Escala);

/// <summary>Espalha árvores, rochas e plantas baixas conforme altura, inclinação e distância da água.</summary>
internal static class GeradorPlantas
{
    private const int Pinheiros = 650;
    private const int Carvalhos = 250;
    private const int Rochas = 150;
    private const int Arbustos = 400;
    private const int GruposDeFlores = 45;
    private const int Batateiras = 70;
    private const int AreaDeBosqueNaEncosta = 9500;
    private const float ParteDeBosqueNoVale = 0.7f;
    private const float ParteComTufos = 0.1f;
    private const int InicioDaEncosta = 12;

    public static List<Planta> Gerar(int[,] chao, bool[,] gramado, int semente)
    {
        var lado = chao.GetLength(0);
        var sorteio = new Random(semente);
        var plantas = new List<Planta>();
        var ocupado = new bool[lado, lado];
        var bosque = new bool[lado, lado];

        var celulas = new List<(int X, int Z)>();
        for (var z = 2; z < lado - 2; z++)
        for (var x = 2; x < lado - 2; x++)
            if (gramado[x, z] && !GeradorTerreno.NaAreaInicial(x, z))
                celulas.Add((x, z));

        // O ruído decide onde há bosque; o que fica abaixo do corte vira clareira.
        float Mata((int X, int Z) c) => Ruido.Em(c.X / 15f, c.Z / 15f, semente + 7);
        var encosta = celulas.Where(c => chao[c.X, c.Z] >= InicioDaEncosta).OrderByDescending(Mata).ToList();
        var vale = celulas.Where(c => chao[c.X, c.Z] < InicioDaEncosta).OrderByDescending(Mata).ToList();
        var pinheiral = encosta.Take(AreaDeBosqueNaEncosta).ToArray();
        var carvalhal = vale.Take((int)(vale.Count * ParteDeBosqueNoVale)).ToArray();
        foreach (var (x, z) in pinheiral) bosque[x, z] = true;
        foreach (var (x, z) in carvalhal) bosque[x, z] = true;

        void Plantar(string tipo, (int X, int Z)[] opcoes, int quantidade, float espaco, float escalaMinima, float escalaMaxima, Func<int, int, bool>? serve = null)
        {
            sorteio.Shuffle(opcoes);
            foreach (var (x, z) in opcoes)
            {
                if (quantidade == 0) return;
                if (!Livre(ocupado, x, z, espaco) || serve?.Invoke(x, z) == false) continue;
                Colocar(tipo, x, z, escalaMinima, escalaMaxima);
                quantidade--;
            }
        }

        void Colocar(string tipo, int x, int z, float escalaMinima, float escalaMaxima)
        {
            ocupado[x, z] = true;
            plantas.Add(new Planta(tipo, x + 0.5f, chao[x, z], z + 0.5f,
                sorteio.NextSingle() * MathF.Tau, float.Lerp(escalaMinima, escalaMaxima, sorteio.NextSingle())));
        }

        Plantar("base:carvalho", carvalhal, Carvalhos, 6.5f, 0.91f, 1.09f);
        Plantar("base:pinheiro", pinheiral, Pinheiros, 3f, 0.875f, 1.125f);

        var todas = celulas.ToArray();
        Plantar("base:rocha", todas, Rochas, 2.5f, 1f, 2f, (x, z) => Vizinho(x, z, 3, (a, b) => chao[a, b] - chao[x, z] >= 3));
        Plantar("base:arbusto", todas, Arbustos, 1.5f, 0.85f, 1.15f, (x, z) => !bosque[x, z] && Vizinho(x, z, 2, (a, b) => bosque[a, b]));

        var grupos = 0;
        sorteio.Shuffle(todas);
        foreach (var (x, z) in todas)
        {
            if (grupos == GruposDeFlores) break;
            if (!Vizinho(x, z, 4, (a, b) => chao[a, b] < GeradorTerreno.NivelAgua)) continue;

            var vagas = new List<(int X, int Z)>();
            for (var b = z - 1; b <= z + 1; b++)
            for (var a = x - 1; a <= x + 1; a++)
                if (Dentro(a, b) && gramado[a, b] && !ocupado[a, b]) vagas.Add((a, b));
            if (vagas.Count < 8) continue;

            var tipo = sorteio.Next(2) == 0 ? "base:flor_amarela" : "base:flor_rosa";
            foreach (var (a, b) in vagas.Take(sorteio.Next(5, 9))) Colocar(tipo, a, b, 0.85f, 1.15f);
            grupos++;
        }

        foreach (var (x, z) in celulas)
            if (!ocupado[x, z] && sorteio.NextSingle() < ParteComTufos)
                Colocar("base:tufo", x, z, 0.7f, 1.2f);

        // Por último, para não mudar o resto do mapa de uma semente já conhecida.
        // A distância vale só entre elas: capim há em todo lugar.
        var pes = new bool[lado, lado];
        Plantar("base:batateira", todas, Batateiras, 1f, 1f, 1f, (x, z) =>
            Livre(pes, x, z, 4f) && Vizinho(x, z, 6, (a, b) => chao[a, b] < GeradorTerreno.NivelAgua) && (pes[x, z] = true));

        return plantas;

        bool Dentro(int x, int z) => x >= 0 && z >= 0 && x < lado && z < lado;

        bool Vizinho(int x, int z, int raio, Func<int, int, bool> condicao)
        {
            for (var b = z - raio; b <= z + raio; b++)
            for (var a = x - raio; a <= x + raio; a++)
                if (Dentro(a, b) && condicao(a, b)) return true;
            return false;
        }
    }

    private static bool Livre(bool[,] ocupado, int x, int z, float espaco)
    {
        var raio = (int)MathF.Ceiling(espaco) - 1;
        var lado = ocupado.GetLength(0);
        for (var b = Math.Max(z - raio, 0); b <= Math.Min(z + raio, lado - 1); b++)
        for (var a = Math.Max(x - raio, 0); a <= Math.Min(x + raio, lado - 1); a++)
            if (ocupado[a, b] && (a - x) * (a - x) + (b - z) * (b - z) < espaco * espaco)
                return false;
        return true;
    }
}
