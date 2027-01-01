using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>
/// Põe o minério no mapa. O começo vem de amontoados de rochas ao pé dos barrancos; o grosso, de poucas jazidas grandes:
/// cobre nos barrancos, ferro nas montanhas e estanho fundo, só nas montanhas altas. Cobre e ferro ainda afloram em
/// manchas nas paredes. O ferro só toma o lugar de pedra; o cobre também, mais raramente, o de terra.
/// </summary>
internal sealed class GeradorMinerios(Mundo mundo, int[,] chao, bool[,] gramado, CatalogoBlocos catalogo, int semente)
{
    /// <summary>
    /// Jazidas de um minério. DeLonge e AteLonge são a distância do meio do mapa; ChaoMinimo, a altura do terreno sem contar o Fundo.
    /// As primeiras AVista começam num paredão; as outras não aparecem de fora. Pistas são rochas pequenas por cima.
    /// </summary>
    private readonly record struct Jazidas(string Minerio, int Quantas, int Blocos, float DeLonge, float AteLonge, int ChaoMinimo, int DeFundo, int AteFundo, int AVista, float EntreElas, int Pistas);

    private static readonly Jazidas[] NoFundo =
    [
        new("base:pedra_cobre", 14, 34, 34f, 95f, 12, 2, 7, 10, 18f, 0),
        new("base:pedra_ferro", 10, 60, 62f, 150f, 20, 5, 14, 3, 18f, 0),
        new("base:pedra_estanho", 4, 35, 92f, 180f, 28, 10, 20, 0, 50f, 3),
    ];

    private const float EntreMineriosDiferentes = 10f, EntreRochas = 6f, EntreMontes = 22f, EntreManchas = 5f, CobreNaTerra = 0.25f;

    private readonly int _lado = chao.GetLength(0);
    private readonly Random _sorteio = new(semente + 31);
    private readonly byte _pedra = catalogo.IndiceDe("base:pedra"), _terra = catalogo.IndiceDe("base:terra");
    private readonly byte _cobre = catalogo.IndiceDe("base:pedra_cobre"), _ferro = catalogo.IndiceDe("base:pedra_ferro");
    private readonly List<(string Minerio, int X, int Z)> _jazidas = [];
    private readonly List<Planta> _rochas = [];

    /// <summary>Enterra as jazidas e devolve as rochas soltas, para as plantas crescerem em volta delas.</summary>
    public List<Planta> Espalhar()
    {
        var paredoes = new List<(int X, int Z)>();
        for (var z = 4; z < _lado - 4; z++)
        for (var x = 4; x < _lado - 4; x++)
            if (mundo.Obter(x, chao[x, z] - 1, z) == _pedra) paredoes.Add((x, z));

        foreach (var tipo in NoFundo) Enterrar(tipo, paredoes);

        // Do lado da colônia no rio: dão para a forja, as ferramentas e os primeiros soldados.
        // Quase tudo em amontoados; uma ou outra solta.
        Amontoados("cobre", 3, 3, 10, 28f, 95f);
        Amontoados("ferro", 2, 2, 12, 34f, 120f);
        Rochas("cobre", 20, 2, 23f, 75f);
        Rochas("cobre", 10, 4, 24f, 115f);
        Rochas("ferro", 10, 4, 34f, 125f);

        // Fora das jazidas, uns blocos perdidos na pedra: quem cava por outro motivo também acha alguma coisa.
        Soltos("base:pedra_cobre", 140, 20f, 180f, 0, 1, 14, false);
        Soltos("base:pedra_ferro", 130, 34f, 180f, 0, 3, 14, false);
        Soltos("base:pedra_estanho", 24, 92f, 180f, 24, 7, 20, true);

        var paredes = Paredes();
        Aflorar("base:pedra_cobre", 90, 20f, 180f, paredes);
        Aflorar("base:pedra_ferro", 70, 34f, 180f, paredes);
        return _rochas;
    }

    private void Enterrar(Jazidas tipo, List<(int X, int Z)> paredoes)
    {
        var minerio = catalogo.IndiceDe(tipo.Minerio);
        for (int feitas = 0, tentativa = 0; feitas < tipo.Quantas && tentativa < 60000; tentativa++)
        {
            // Sem paredão que sirva, na segunda metade das tentativas ela nasce escondida.
            var aVista = feitas < tipo.AVista && tentativa < 30000 && paredoes.Count > 0;
            var (x, z) = aVista ? paredoes[_sorteio.Next(paredoes.Count)] : (_sorteio.Next(8, _lado - 8), _sorteio.Next(8, _lado - 8));
            var longe = DoMeio(x, z);
            if (longe < tipo.DeLonge || longe > tipo.AteLonge || chao[x, z] < tipo.ChaoMinimo + GeradorTerreno.Fundo) continue;
            if (_jazidas.Any(j => Perto(j.X, j.Z, x, z, j.Minerio == tipo.Minerio ? tipo.EntreElas : EntreMineriosDiferentes))) continue;
            var y = chao[x, z] - (aVista ? 1 : _sorteio.Next(tipo.DeFundo, tipo.AteFundo + 1));
            if (y < 2) continue;
            var lugares = Bolsao(x, y, z, tipo.Blocos, minerio, !aVista);
            if (lugares.Count < tipo.Blocos) continue;

            foreach (var (a, b, c) in lugares) mundo.PreencherColuna(a, c, b, b + 1, minerio);
            _jazidas.Add((tipo.Minerio, x, z));
            feitas++;
            for (int pistas = 0, vez = 0; pistas < tipo.Pistas && vez < 200; vez++)
                if (Pousar(tipo.Minerio.Replace("base:pedra_", ""), 10, x + _sorteio.Next(-4, 5), z + _sorteio.Next(-4, 5))) pistas++;
        }
    }

    /// <summary>Grupinhos de 1 a 3 blocos, até somar a quantidade pedida. Escondido: nenhum aparece de fora.</summary>
    private void Soltos(string id, int blocos, float deLonge, float ateLonge, int chaoMinimo, int deFundo, int ateFundo, bool escondido)
    {
        var minerio = catalogo.IndiceDe(id);
        for (var tentativa = 0; blocos > 0 && tentativa < 40000; tentativa++)
        {
            var (x, z) = (_sorteio.Next(4, _lado - 4), _sorteio.Next(4, _lado - 4));
            var longe = DoMeio(x, z);
            var y = chao[x, z] - _sorteio.Next(deFundo, ateFundo + 1);
            if (longe < deLonge || longe > ateLonge || chao[x, z] < chaoMinimo + GeradorTerreno.Fundo || y < 2 || !Serve(minerio, mundo.Obter(x, y, z))) continue;
            foreach (var (a, b, c) in Bolsao(x, y, z, Math.Min(blocos, _sorteio.Next(1, 4)), minerio, escondido))
            {
                mundo.PreencherColuna(a, c, b, b + 1, minerio);
                blocos--;
            }
        }
    }

    /// <summary>Os lugares mais perto do meio, com a beira irregular e um pouco achatado.</summary>
    private List<(int X, int Y, int Z)> Bolsao(int x, int y, int z, int quantos, byte minerio, bool escondido)
    {
        var opcoes = new List<(float Ordem, int X, int Y, int Z)>();
        const int raio = 5;
        for (var c = Math.Max(z - raio, 1); c <= Math.Min(z + raio, _lado - 2); c++)
        for (var a = Math.Max(x - raio, 1); a <= Math.Min(x + raio, _lado - 2); a++)
        for (var b = Math.Max(y - raio, 1); b <= y + raio; b++)
        {
            var bloco = mundo.Obter(a, b, c);
            if (!Serve(minerio, bloco) || escondido && b >= MenorChaoEmVolta(a, c) - 1) continue;
            opcoes.Add(((a - x) * (a - x) + (b - y) * (b - y) * 1.7f + (c - z) * (c - z) + _sorteio.NextSingle() * 5f, a, b, c));
        }
        return [.. opcoes.OrderBy(o => o.Ordem).Take(quantos).Select(o => (o.X, o.Y, o.Z))];
    }

    /// <summary>O que o minério pode substituir. Na terra o cobre é mais raro, e o ferro não nasce.</summary>
    private bool Serve(byte minerio, byte bloco)
    {
        if (bloco == _pedra) return true;
        if (bloco != _terra || minerio == _ferro) return false;
        return minerio != _cobre || _sorteio.NextSingle() < CobreNaTerra;
    }

    /// <summary>Os blocos de pedra e de terra com a face de lado à mostra: os paredões e os degraus do terreno.</summary>
    private List<(int X, int Y, int Z)> Paredes()
    {
        var faces = new List<(int X, int Y, int Z)>();
        for (var z = 2; z < _lado - 2; z++)
        for (var x = 2; x < _lado - 2; x++)
        {
            var vizinho = Math.Min(Math.Min(chao[x - 1, z], chao[x + 1, z]), Math.Min(chao[x, z - 1], chao[x, z + 1]));
            for (var y = Math.Max(vizinho, 2); y < chao[x, z]; y++)
                if (mundo.Obter(x, y, z) == _pedra || mundo.Obter(x, y, z) == _terra) faces.Add((x, y, z));
        }
        return faces;
    }

    /// <summary>Manchas de 3 a 8 blocos que se espalham pela face das paredes, para o minério ser visto de longe.</summary>
    private void Aflorar(string id, int manchas, float deLonge, float ateLonge, List<(int X, int Y, int Z)> paredes)
    {
        var minerio = catalogo.IndiceDe(id);
        var aVista = paredes.ToHashSet();
        var feitas = new List<(int X, int Y, int Z)>();
        for (var tentativa = 0; manchas > 0 && paredes.Count > 0 && tentativa < 20000; tentativa++)
        {
            var inicio = paredes[_sorteio.Next(paredes.Count)];
            var longe = DoMeio(inicio.X, inicio.Z);
            if (longe < deLonge || longe > ateLonge || feitas.Any(m => Perto(m.X, m.Z, inicio.X, inicio.Z, EntreManchas) && Math.Abs(m.Y - inicio.Y) < 3)) continue;
            if (!Serve(minerio, mundo.Obter(inicio.X, inicio.Y, inicio.Z))) continue;

            var beira = new List<(int X, int Y, int Z)> { inicio };
            var vistos = new HashSet<(int X, int Y, int Z)> { inicio };
            for (var faltam = _sorteio.Next(3, 9); faltam > 0 && beira.Count > 0;)
            {
                var qual = _sorteio.Next(beira.Count);
                var (x, y, z) = beira[qual];
                beira.RemoveAt(qual);
                var bloco = mundo.Obter(x, y, z);
                if (bloco != minerio && !Serve(minerio, bloco)) continue;
                mundo.PreencherColuna(x, z, y, y + 1, minerio);
                faltam--;
                for (var dy = -1; dy <= 1; dy++)
                for (var dz = -1; dz <= 1; dz++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    var perto = (x + dx, y + dy, z + dz);
                    if (aVista.Contains(perto) && vistos.Add(perto)) beira.Add(perto);
                }
            }
            feitas.Add(inicio);
            manchas--;
        }
    }

    /// <summary>
    /// Rochas encostadas umas nas outras, ao pé de um barranco: as maiores (20) no meio, as pequenas (10) em volta.
    /// </summary>
    private void Amontoados(string metal, int montes, int grandes, int pequenas, float deLonge, float ateLonge)
    {
        var meios = new List<(int X, int Z)>();
        for (var tentativa = 0; montes > 0 && tentativa < 60000; tentativa++)
        {
            var (x, z) = Sortear(ateLonge);
            var longe = DoMeio(x, z);
            if (longe < deLonge || longe > ateLonge || x < GeradorTerreno.Rio(z) + 14f || x < 6 || z < 6 || x >= _lado - 6 || z >= _lado - 6) continue;
            if (meios.Any(m => Perto(m.X, m.Z, x, z, EntreMontes)) || _rochas.Any(r => Perto((int)r.X, (int)r.Z, x, z, EntreRochas))) continue;
            // Na segunda metade das tentativas serve qualquer gramado plano.
            var lugares = Amontoado(chao, gramado, x, z, grandes + pequenas, _sorteio, tentativa < 40000);
            if (lugares.Count < grandes + pequenas) continue;

            for (var i = 0; i < lugares.Count; i++) Pousar(metal, i < grandes ? 20 : 10, lugares[i].X, lugares[i].Z);
            // Nada nasce encostado no amontoado.
            foreach (var (a, c) in lugares)
                for (var dz = -1; dz <= 1; dz++)
                for (var dx = -1; dx <= 1; dx++) gramado[a + dx, c + dz] = false;
            meios.Add((x, z));
            montes--;
        }
    }

    /// <summary>
    /// Lugares juntos em volta de um gramado, na mesma altura e fora da área inicial, do meio para fora e com a
    /// beira irregular. Vazio se ali não é gramado ou, pedindo barranco, se não há um do lado.
    /// </summary>
    internal static List<(int X, int Z)> Amontoado(int[,] chao, bool[,] gramado, int x, int z, int quantos, Random sorteio, bool noBarranco)
    {
        var lado = chao.GetLength(0);
        const int raio = 4;
        if (x < raio + 2 || z < raio + 2 || x >= lado - raio - 2 || z >= lado - raio - 2 || !gramado[x, z]) return [];
        if (noBarranco)
        {
            var temBarranco = false;
            for (var c = z - 3; c <= z + 3; c++)
            for (var a = x - 3; a <= x + 3; a++) temBarranco |= chao[a, c] - chao[x, z] >= 3;
            if (!temBarranco) return [];
        }

        var opcoes = new List<(float Ordem, int X, int Z)>();
        for (var c = z - raio; c <= z + raio; c++)
        for (var a = x - raio; a <= x + raio; a++)
            if (gramado[a, c] && chao[a, c] == chao[x, z] && !GeradorTerreno.NaAreaInicial(a, c))
                opcoes.Add(((a - x) * (a - x) + (c - z) * (c - z) + sorteio.NextSingle() * 6f, a, c));
        return [.. opcoes.OrderBy(o => o.Ordem).Take(quantos).Select(o => (o.X, o.Z))];
    }

    private int MenorChaoEmVolta(int x, int z)
    {
        var menor = int.MaxValue;
        for (var c = z - 1; c <= z + 1; c++)
        for (var a = x - 1; a <= x + 1; a++) menor = Math.Min(menor, chao[a, c]);
        return menor;
    }

    private void Rochas(string metal, int rende, int quantas, float deLonge, float ateLonge)
    {
        for (var tentativa = 0; quantas > 0 && tentativa < 20000; tentativa++)
        {
            var (x, z) = Sortear(ateLonge);
            var longe = DoMeio(x, z);
            if (longe < deLonge || longe > ateLonge || x < GeradorTerreno.Rio(z) + 14f || !Plano(x, z)) continue;
            if (_rochas.Any(r => Perto((int)r.X, (int)r.Z, x, z, EntreRochas)) || !Pousar(metal, rende, x, z)) continue;
            // A grande passa um pouco do bloco dela: nada nasce encostado.
            for (var c = z - 1; c <= z + 1; c++)
            for (var a = x - 1; a <= x + 1; a++) gramado[a, c] = false;
            quantas--;
        }
    }

    private bool Pousar(string metal, int rende, int x, int z)
    {
        if (x < 2 || z < 2 || x >= _lado - 2 || z >= _lado - 2 || GeradorTerreno.NaAreaInicial(x, z) || chao[x, z] < GeradorTerreno.NivelAgua) return false;
        if (_rochas.Any(r => (int)r.X == x && (int)r.Z == z)) return false;
        _rochas.Add(new Planta($"base:rocha_{metal}_{rende}", x + 0.5f, chao[x, z], z + 0.5f, _sorteio.NextSingle() * MathF.Tau, 1f));
        gramado[x, z] = false;
        return true;
    }

    /// <summary>Gramado e na mesma altura em volta, sem sair da área livre.</summary>
    private bool Plano(int x, int z)
    {
        for (var c = z - 1; c <= z + 1; c++)
        for (var a = x - 1; a <= x + 1; a++)
            if (!gramado[a, c] || chao[a, c] != chao[x, z] || GeradorTerreno.NaAreaInicial(a, c)) return false;
        return true;
    }

    private (int X, int Z) Sortear(float raio)
    {
        int de = Math.Max(4, (int)(_lado / 2f - raio)), ate = Math.Min(_lado - 4, (int)(_lado / 2f + raio));
        return (_sorteio.Next(de, ate), _sorteio.Next(de, ate));
    }

    private float DoMeio(int x, int z) => MathF.Sqrt((x - (_lado - 1) / 2f) * (x - (_lado - 1) / 2f) + (z - (_lado - 1) / 2f) * (z - (_lado - 1) / 2f));

    private static bool Perto(int x, int z, int a, int b, float distancia) => (x - a) * (x - a) + (z - b) * (z - b) < distancia * distancia;
}
