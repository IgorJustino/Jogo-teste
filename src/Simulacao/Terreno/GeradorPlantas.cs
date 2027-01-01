namespace Simulacao.Terreno;

/// <summary>Algo apoiado no chão. X e Z ficam no centro do bloco; Giro em radianos; Escala 1 é o tamanho do modelo.</summary>
public readonly record struct Planta(string Tipo, float X, int Y, float Z, float Giro, float Escala);

/// <summary>Espalha árvores, rochas e plantas baixas conforme altura, inclinação e distância da água.</summary>
internal static class GeradorPlantas
{
    private const int Pinheiros = 650;
    private const int Carvalhos = 250;
    private const int Rochas = 150;
    private const int MontesDePedra = 6, RochasPorMonte = 20;
    private const int Arbustos = 400;
    private const int GruposDeFlores = 45;
    private const int Batateiras = 70;
    private const int AreaDeBosqueNaEncosta = 9500;
    private const float ParteDeBosqueNoVale = 0.7f;
    private const float ParteComTufos = 0.1f;
    private const int InicioDaEncosta = 12 + GeradorTerreno.Fundo;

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
        // A pedra solta fica quase toda amontoada ao pé dos barrancos; uma ou outra sozinha.
        var montes = new List<(int X, int Z)>();
        var livre = (bool[,])gramado.Clone();
        for (var z = 0; z < lado; z++)
        for (var x = 0; x < lado; x++) livre[x, z] &= !ocupado[x, z];
        var opcoesDeMonte = todas.ToArray();
        sorteio.Shuffle(opcoesDeMonte);
        foreach (var (x, z) in opcoesDeMonte)
        {
            if (montes.Count == MontesDePedra) break;
            if (!livre[x, z] || montes.Any(m => (m.X - x) * (m.X - x) + (m.Z - z) * (m.Z - z) < 30 * 30)) continue;
            var lugares = GeradorMinerios.Amontoado(chao, livre, x, z, RochasPorMonte, sorteio, true);
            if (lugares.Count < RochasPorMonte) continue;
            foreach (var (a, b) in lugares) Colocar("base:rocha", a, b, 1f, 1.6f);
            montes.Add((x, z));
        }
        Plantar("base:rocha", todas, Rochas - montes.Count * RochasPorMonte, 2.5f, 1f, 2f, (x, z) => Vizinho(x, z, 3, (a, b) => chao[a, b] - chao[x, z] >= 3));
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

            // Este sorteio escolhia entre duas flores: continua aqui para os mapas conhecidos não mudarem.
            _ = sorteio.Next(2);
            foreach (var (a, b) in vagas.Take(sorteio.Next(5, 9))) Colocar(FlorDe(a, b), a, b, 0.85f, 1.15f);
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

        plantas.AddRange(Povoar(lado, (x, z) => chao[x, z], (x, z) => gramado[x, z] && !GeradorTerreno.NaAreaInicial(x, z), plantas, GeradorTerreno.NivelAgua, semente));
        plantas.AddRange(Mato(chao, gramado, plantas, semente));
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

    // Moitas de capim e arbustos a mais, e quantos deles ficam na área inicial.
    private const int MoitasDeCapim = 170, MoitasNoInicio = 22, ArbustosNoVale = 130, ArbustosNoInicio = 14;
    /// <summary>Em volta da árvore-mãe nada nasce: é onde ficam os primeiros montes e as primeiras construções.</summary>
    internal const float ClareiraDoInicio = 11f;

    /// <summary>
    /// Capim em grupos e arbustos pelo vale, também na área inicial, para haver fibra perto da colônia.
    /// Vem por último e com sorteio próprio: o resto do mapa de uma semente conhecida não muda.
    /// </summary>
    private static List<Planta> Mato(int[,] chao, bool[,] gramado, IEnumerable<Planta> existentes, int semente)
    {
        var lado = chao.GetLength(0);
        var sorteio = new Random(semente + 202);
        var novas = new List<Planta>();
        var ocupado = new bool[lado, lado];
        foreach (var p in existentes) ocupado[(int)p.X, (int)p.Z] = true;
        bool Serve(int x, int z) => x >= 2 && z >= 2 && x < lado - 2 && z < lado - 2 && gramado[x, z] && !ocupado[x, z] &&
            MathF.Pow(x - (lado - 1) / 2f, 2) + MathF.Pow(z - (lado - 1) / 2f, 2) > ClareiraDoInicio * ClareiraDoInicio;

        void Por(string tipo, int x, int z, float menor, float maior)
        {
            ocupado[x, z] = true;
            novas.Add(new Planta(tipo, x + 0.5f, chao[x, z], z + 0.5f, sorteio.NextSingle() * MathF.Tau, float.Lerp(menor, maior, sorteio.NextSingle())));
        }

        void Espalhar(int quantos, bool noInicio, Action<int, int> fazer)
        {
            for (var tentativa = 0; quantos > 0 && tentativa < 20000; tentativa++)
            {
                int x = sorteio.Next(lado), z = sorteio.Next(lado);
                if (!Serve(x, z) || GeradorTerreno.NaAreaInicial(x, z) != noInicio || chao[x, z] >= InicioDaEncosta) continue;
                fazer(x, z);
                quantos--;
            }
        }

        void Moita(int x, int z)
        {
            // Cheia no meio e rala na beira.
            for (var b = -2; b <= 2; b++)
            for (var a = -2; a <= 2; a++)
                if (sorteio.NextSingle() < 0.95f - (a * a + b * b) * 0.19f && Serve(x + a, z + b)) Por("base:tufo", x + a, z + b, 0.8f, 1.25f);
        }

        Espalhar(MoitasNoInicio, true, Moita);
        Espalhar(MoitasDeCapim, false, Moita);
        Espalhar(ArbustosNoInicio, true, (x, z) => Por("base:arbusto", x, z, 0.85f, 1.2f));
        Espalhar(ArbustosNoVale, false, (x, z) => Por("base:arbusto", x, z, 0.85f, 1.25f));
        return novas;
    }

    private static readonly string[] Flores = ["margarida", "papoula", "lavanda", "girassol", "tulipa", "hortensia", "lirio", "rosa", "sininho", "orquidea"];
    private static readonly string[] Hortalicas = ["cenoura", "beterraba", "repolho", "tomate", "trigo"];
    private static readonly string[] Cogumelos = ["cogumelo_vermelho", "cogumelo_bege", "cogumelo_azul"];
    private static readonly string[] Frutiferas = ["macieira", "mangueira", "laranjeira", "pessegueiro", "limoeiro", "goiabeira"];
    private static readonly string[] Cristais = ["ciano", "verde", "amarela", "vermelha", "branca", "preta", "cinza"];

    /// <summary>A flor de um lugar. Vizinhas costumam ser do mesmo tipo.</summary>
    public static string FlorDe(int x, int z) => "base:" + Flores[(int)(((uint)(x >> 2) * 73856093 ^ (uint)(z >> 2) * 19349663) >> 7) % Flores.Length];

    /// <summary>
    /// Hortaliças perto da água, cogumelos à sombra, frutíferas no vale e, longe do centro, os cristais.
    /// Serve ao mapa novo e às partidas de antes de elas existirem.
    /// </summary>
    public static List<Planta> Povoar(int lado, Func<int, int, int> chao, Func<int, int, bool> livre, IEnumerable<Planta> existentes, float agua, int semente)
    {
        var sorteio = new Random(semente + 101);
        var novas = new List<Planta>();
        var ocupado = new bool[lado, lado];
        var arvores = new bool[lado, lado];
        var recentes = new bool[lado, lado];
        foreach (var p in existentes)
        {
            ocupado[(int)p.X, (int)p.Z] = true;
            if (p.Tipo is "base:pinheiro" or "base:carvalho") arvores[(int)p.X, (int)p.Z] = true;
        }
        var opcoes = new List<(int X, int Z)>();
        for (var z = 2; z < lado - 2; z++)
        for (var x = 2; x < lado - 2; x++)
            if (!ocupado[x, z] && livre(x, z)) opcoes.Add((x, z));
        var celulas = opcoes.ToArray();
        sorteio.Shuffle(celulas);

        bool PertoDaAgua(int x, int z)
        {
            for (var b = Math.Max(z - 5, 0); b <= Math.Min(z + 5, lado - 1); b++)
            for (var a = Math.Max(x - 5, 0); a <= Math.Min(x + 5, lado - 1); a++)
                if (chao(a, b) < agua) return true;
            return false;
        }
        float DoCentro(int x, int z) => MathF.Sqrt((x - lado / 2f) * (x - lado / 2f) + (z - lado / 2f) * (z - lado / 2f));

        void Espalhar(string tipo, int quantos, float entreElas, float menor, float maior, Func<int, int, bool> serve, bool arvore = false)
        {
            foreach (var (x, z) in celulas)
            {
                if (quantos == 0) return;
                if (ocupado[x, z] || !Livre(recentes, x, z, entreElas) || !serve(x, z)) continue;
                ocupado[x, z] = recentes[x, z] = true;
                if (arvore) arvores[x, z] = true;
                novas.Add(new Planta(tipo, x + 0.5f, chao(x, z), z + 0.5f, sorteio.NextSingle() * MathF.Tau, float.Lerp(menor, maior, sorteio.NextSingle())));
                quantos--;
            }
        }

        // As árvores primeiro: são as que precisam de mais espaço.
        foreach (var tipo in Frutiferas) Espalhar($"base:{tipo}_carregada", 5, 6f, 0.9f, 1.1f, (x, z) => chao(x, z) < InicioDaEncosta && Livre(arvores, x, z, 5.5f), true);
        foreach (var cor in Cristais) Espalhar("base:cristaleira_" + cor, 2, 12f, 1f, 1f, (x, z) => DoCentro(x, z) > lado * 0.18f);
        foreach (var tipo in Hortalicas) Espalhar("base:pe_" + tipo, 12, 3f, 1f, 1f, PertoDaAgua);
        foreach (var tipo in Cogumelos) Espalhar("base:" + tipo, 16, 2f, 0.85f, 1.15f, (x, z) => !Livre(arvores, x, z, 3.2f));
        return novas;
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
