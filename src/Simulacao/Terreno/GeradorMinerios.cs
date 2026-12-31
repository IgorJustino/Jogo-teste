using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>
/// Põe o minério no mapa. O começo vem de rochas soltas no campo; o grosso, de poucas jazidas grandes:
/// cobre nos barrancos, ferro nas montanhas e estanho fundo, só nas montanhas altas.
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

    private const float EntreMineriosDiferentes = 10f, EntreRochas = 6f;

    private readonly int _lado = chao.GetLength(0);
    private readonly Random _sorteio = new(semente + 31);
    private readonly byte _pedra = catalogo.IndiceDe("base:pedra"), _terra = catalogo.IndiceDe("base:terra");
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
        Rochas("cobre", 50, 5, 23f, 60f);
        Rochas("ferro", 50, 3, 30f, 75f);
        Rochas("cobre", 20, 8, 23f, 75f);
        Rochas("ferro", 20, 5, 30f, 90f);
        Rochas("cobre", 10, 13, 24f, 115f);
        Rochas("ferro", 10, 5, 34f, 125f);

        // Fora das jazidas, uns blocos perdidos na pedra: quem cava por outro motivo também acha alguma coisa.
        Soltos("base:pedra_cobre", 140, 20f, 180f, 0, 1, 14, false);
        Soltos("base:pedra_ferro", 130, 34f, 180f, 0, 3, 14, false);
        Soltos("base:pedra_estanho", 24, 92f, 180f, 24, 7, 20, true);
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
            var lugares = Bolsao(x, y, z, tipo.Blocos, !aVista);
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
            if (longe < deLonge || longe > ateLonge || chao[x, z] < chaoMinimo + GeradorTerreno.Fundo || y < 2 || mundo.Obter(x, y, z) != _pedra) continue;
            foreach (var (a, b, c) in Bolsao(x, y, z, Math.Min(blocos, _sorteio.Next(1, 4)), escondido))
            {
                mundo.PreencherColuna(a, c, b, b + 1, minerio);
                blocos--;
            }
        }
    }

    /// <summary>Os lugares mais perto do meio, com a beira irregular e um pouco achatado.</summary>
    private List<(int X, int Y, int Z)> Bolsao(int x, int y, int z, int quantos, bool escondido)
    {
        var opcoes = new List<(float Ordem, int X, int Y, int Z)>();
        const int raio = 5;
        for (var c = Math.Max(z - raio, 1); c <= Math.Min(z + raio, _lado - 2); c++)
        for (var a = Math.Max(x - raio, 1); a <= Math.Min(x + raio, _lado - 2); a++)
        for (var b = Math.Max(y - raio, 1); b <= y + raio; b++)
        {
            var bloco = mundo.Obter(a, b, c);
            if (bloco != _pedra && bloco != _terra || escondido && b >= MenorChaoEmVolta(a, c) - 1) continue;
            opcoes.Add(((a - x) * (a - x) + (b - y) * (b - y) * 1.7f + (c - z) * (c - z) + _sorteio.NextSingle() * 5f, a, b, c));
        }
        return [.. opcoes.OrderBy(o => o.Ordem).Take(quantos).Select(o => (o.X, o.Y, o.Z))];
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
