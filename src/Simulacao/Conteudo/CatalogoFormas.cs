using System.Text.Json;
using System.Text.Json.Serialization;
using Simulacao.Colonia;

namespace Simulacao.Conteudo;

/// <summary>Faces de uma peça com rotação 0: norte é z menor, oeste é x menor. Quem gira a peça gira as faces.</summary>
[Flags]
public enum Faces
{
    Nenhuma = 0,
    Cima = 1,
    Baixo = 2,
    Norte = 4,
    Sul = 8,
    Leste = 16,
    Oeste = 32,
}

/// <summary>Degraus iguais, que sobem do norte para o sul; Espelho é a altura de cada um.</summary>
public sealed record PerfilDeEscada(int Degraus, float Espelho);

/// <summary>
/// Meio-arco: a curva fica na célula [0, 0, 0], com a ponta para o norte. Cada ponto é (z, vão): ao longo da peça,
/// a partir da ponta, a altura livre embaixo da curva. Depois do último ponto, a peça é maciça.
/// </summary>
public sealed record PerfilDeArco(IReadOnlyList<(float Z, float Vao)> Curva);

/// <summary>Coluna: fuste octogonal com esta largura, e placas desta altura na base e no capitel.</summary>
public sealed record PerfilDeColuna(float Fuste, float Placa);

/// <summary>
/// Ameia, com a frente para o norte: caixa cheia até Caixa; acima, o beiral avança Beiral para fora. O topo é um
/// plano que vai de Fora, na borda do beiral, a Dentro, na face de trás. Com Cumeeira, o topo tem duas águas, com a
/// cumeeira no meio da espessura e Dentro na face de trás. No Canto, o beiral sai também para o oeste e o topo
/// desce para o canto de fora. O que passa da célula é só desenho.
/// </summary>
public sealed record PerfilDeAmeia(float Caixa, float Beiral, float Fora, float Dentro, float? Cumeeira = null, bool Canto = false);

/// <summary>Parapeito, com a frente para o norte: parede de Parede de espessura até Reta, e daí a consola curva até a largura toda, com uma Faixa reta no topo.</summary>
public sealed record PerfilDeParapeito(float Parede, float Reta, float Faixa);

/// <summary>Mão-francesa presa pelo sul, com a ponta para o norte: placa de Espessura; por baixo, a curva vai do VaoNaPonta, na ponta, ao chão, aos CurvaAte do comprimento.</summary>
public sealed record PerfilDeMaoFrancesa(float Espessura, float VaoNaPonta, float CurvaAte);

/// <summary>
/// Formato de uma peça de construção, separado do material de que ela é feita. Celulas são as que a peça
/// ocupa a partir da âncora (0, 0, 0); Custo é em blocos do material. Cheias são os lados que fecham a célula
/// por completo, por onde passa o apoio: as faces cheias em todas as células. Quando cada célula tem as suas,
/// elas estão em CheiasPorCelula, na ordem de Celulas. Escada só existe nas formas por onde se sobe.
/// SoNoApoio são faces cheias para o apoio que, no desenho, não tapam o vizinho: a peça encosta nele só em parte.
/// </summary>
public sealed record TipoForma(string Id, string Nome, IReadOnlyList<Celula> Celulas, int Custo, Faces Cheias,
    bool AndavelEmCima, bool Rotaciona, bool Espelha, PerfilDeEscada? Escada,
    IReadOnlyList<Faces>? CheiasPorCelula = null, PerfilDeArco? Arco = null, PerfilDeColuna? Coluna = null,
    Faces SoNoApoio = Faces.Nenhuma, PerfilDeAmeia? Ameia = null, PerfilDeParapeito? Parapeito = null, PerfilDeMaoFrancesa? MaoFrancesa = null,
    string? Viga = null, string? Material = null, bool Escora = false,
    string? Desenho = null, IReadOnlyList<(float X, float Z)>? Contorno = null, string? Fina = null, bool Oculta = false, string? EmPe = null)
{
    /// <summary>Parede ou piso fino: não ocupa a célula, fica na borda ou no chão dela.</summary>
    public const string Parede = "parede", Piso = "piso";

    /// <summary>Escadas que sobem por um lado só, em linha: as únicas que formam lance e se juntam de lado.</summary>
    public bool EscadaReta => Escada is not null && Desenho is null;

    /// <summary>As faces cheias da célula de número <paramref name="celula"/>, na ordem de Celulas.</summary>
    public Faces CheiasDe(int celula) => CheiasPorCelula?[celula] ?? Cheias;

    /// <summary>Um cubo comum. O mundo guarda só o material dele, como faz com o terreno.</summary>
    public bool Cubo { get; } = Celulas.Count == 1 && Custo == 1 && AndavelEmCima && !Rotaciona && !Espelha &&
        Cheias == (Faces.Cima | Faces.Baixo | Faces.Norte | Faces.Sul | Faces.Leste | Faces.Oeste);
}

/// <summary>As formas dos mods, pelo id de texto.</summary>
public sealed class CatalogoFormas
{
    // Campo desconhecido é erro: um nome digitado errado no mod não pode ser ignorado em silêncio.
    private static readonly JsonSerializerOptions Opcoes = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly Dictionary<string, Faces> NomesDasFaces = new()
    {
        ["cima"] = Faces.Cima, ["baixo"] = Faces.Baixo, ["norte"] = Faces.Norte,
        ["sul"] = Faces.Sul, ["leste"] = Faces.Leste, ["oeste"] = Faces.Oeste,
    };

    private readonly Dictionary<string, TipoForma> _formas = [];

    private sealed record FormaJson(string? Id, string? Nome, int[]?[]? Celulas, int Custo, JsonElement? Cheias,
        bool AndavelEmCima = false, bool Rotaciona = false, bool Espelha = false, string? Navegacao = null, PerfilDeEscada? Perfil = null,
        ArcoJson? Arco = null, PerfilDeColuna? Coluna = null, JsonElement? SoNoApoio = null, PerfilDeAmeia? Ameia = null,
        PerfilDeParapeito? Parapeito = null, PerfilDeMaoFrancesa? MaoFrancesa = null, int? Viga = null, string? Material = null, bool Escora = false,
        string? Desenho = null, float[]?[]? Contorno = null, string? Fina = null, bool Oculta = false, string? EmPe = null);

    private sealed record ArcoJson(float[]?[]? Curva);

    public IReadOnlyDictionary<string, TipoForma> Todas => _formas;

    public TipoForma this[string id] =>
        _formas.TryGetValue(id, out var forma) ? forma : throw new KeyNotFoundException($"Forma desconhecida: '{id}'.");

    /// <summary>Acrescenta as formas de um mod. Se uma for recusada, nenhuma entra, e o erro diz qual é.</summary>
    public void CarregarJson(string mod, string json)
    {
        using var documento = JsonDocument.Parse(json);
        if (documento.RootElement.ValueKind != JsonValueKind.Array)
            throw new FormatException($"As formas do mod '{mod}' devem estar numa lista.");

        var novas = new Dictionary<string, TipoForma>();
        foreach (var elemento in documento.RootElement.EnumerateArray())
        {
            foreach (var forma in Ler(mod, elemento))
                if (_formas.ContainsKey(forma.Id) || !novas.TryAdd(forma.Id, forma))
                    throw new FormatException($"Forma repetida: '{forma.Id}'.");
        }
        foreach (var (id, forma) in novas) _formas.Add(id, forma);
    }

    private static IEnumerable<TipoForma> Ler(string mod, JsonElement elemento)
    {
        // O id vem antes do resto, para aparecer até no erro de um campo com tipo errado.
        var id = elemento.ValueKind == JsonValueKind.Object && elemento.TryGetProperty("id", out var lido) && lido.ValueKind == JsonValueKind.String
            ? lido.GetString()! : "";
        if (!id.StartsWith(mod + ":", StringComparison.Ordinal) || id.Length == mod.Length + 1)
            throw new FormatException($"Forma '{id}' do mod '{mod}' deve começar com '{mod}:'.");

        void Exigir(bool certo, string problema)
        {
            if (!certo) throw new FormatException($"Forma '{id}': {problema}");
        }

        FormaJson forma;
        try
        {
            forma = elemento.Deserialize<FormaJson>(Opcoes)!;
        }
        catch (JsonException erro)
        {
            throw new FormatException($"Forma '{id}': {erro.Message}", erro);
        }

        Exigir(!string.IsNullOrWhiteSpace(forma.Nome), "falta o nome.");
        if (forma.Viga is { } maximo)
        {
            Exigir(maximo is >= 2 and <= 14, "o vão máximo da viga vai de 2 a 14.");
            Exigir(forma is { Celulas: null, Custo: 0, Cheias: null, Navegacao: null, Perfil: null, Arco: null, Coluna: null, SoNoApoio: null, Ameia: null, Parapeito: null, MaoFrancesa: null },
                "a viga só leva id, nome, viga, material e escora: o resto sai do comprimento.");
            return Vigas(id, forma.Nome!, forma.Material, maximo, forma.Escora);
        }
        Exigir(forma.Custo >= 1, "o custo deve ser pelo menos 1.");
        Exigir(forma.Celulas is { Length: > 0 } && forma.Celulas.All(c => c is { Length: 3 }), "cada célula precisa de três números: x, y e z.");
        var celulas = forma.Celulas!.Select(c => new Celula(c![0], c[1], c[2])).ToArray();
        Exigir(celulas.Distinct().Count() == celulas.Length, "há célula repetida.");
        Exigir(celulas.Contains(new Celula(0, 0, 0)), "falta a célula [0, 0, 0], a âncora.");
        Exigir(Ligadas(celulas), "as células devem se tocar pelos lados, porque a peça é um corpo só.");

        Exigir(forma.Cheias is { ValueKind: JsonValueKind.Array }, "falta cheias; use uma lista vazia se nenhuma face fecha a célula.");
        Faces LerFaces(JsonElement lista)
        {
            var faces = Faces.Nenhuma;
            foreach (var item in lista.EnumerateArray())
            {
                var nome = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
                var face = Faces.Nenhuma;
                Exigir(nome is not null && NomesDasFaces.TryGetValue(nome, out face), $"face desconhecida: '{nome ?? item.ToString()}'. Use {string.Join(", ", NomesDasFaces.Keys)}.");
                Exigir((faces & face) == 0, $"face repetida: '{nome}'.");
                faces |= face;
            }
            return faces;
        }
        // Uma lista de nomes vale para todas as células; uma lista de listas dá as faces de cada célula, na ordem delas.
        var lidas = forma.Cheias!.Value;
        Faces[]? porCelula = null;
        var cheias = Faces.Nenhuma;
        if (lidas.GetArrayLength() > 0 && lidas[0].ValueKind == JsonValueKind.Array)
        {
            Exigir(lidas.EnumerateArray().All(l => l.ValueKind == JsonValueKind.Array), "cheias mistura listas e nomes: use só nomes, ou uma lista por célula.");
            Exigir(lidas.GetArrayLength() == celulas.Length, $"cheias tem {lidas.GetArrayLength()} listas, mas a forma tem {celulas.Length} células.");
            porCelula = lidas.EnumerateArray().Select(LerFaces).ToArray();
            cheias = porCelula.Aggregate((a, b) => a & b);
        }
        else cheias = LerFaces(lidas);

        Exigir(forma.Navegacao is null or "escada", $"navegacao desconhecida: '{forma.Navegacao}'. Só existe 'escada'.");
        Exigir(forma.Navegacao is null == forma.Perfil is null, "navegacao 'escada' e perfil andam juntos.");
        if (forma.Perfil is { } perfil)
        {
            Exigir(celulas.Length == 1, "a escada ocupa uma célula só.");
            Exigir(!forma.AndavelEmCima, "na escada se sobe pelos degraus; tire andavelEmCima.");
            Exigir(perfil.Degraus >= 1 && Math.Abs(perfil.Degraus * perfil.Espelho - 1f) < 0.001f, "degraus vezes espelho deve dar 1, a altura da célula.");
        }

        var desenhos = (forma.Perfil is null ? 0 : 1) + (forma.Arco is null ? 0 : 1) + (forma.Coluna is null ? 0 : 1) + (forma.Ameia is null ? 0 : 1) +
            (forma.Parapeito is null ? 0 : 1) + (forma.MaoFrancesa is null ? 0 : 1);
        Exigir(desenhos <= 1, "uma forma tem um desenho só: escada, arco, coluna, ameia, parapeito ou mão-francesa.");

        var soNoApoio = Faces.Nenhuma;
        if (forma.SoNoApoio is { } apoio)
        {
            Exigir(apoio.ValueKind == JsonValueKind.Array, "soNoApoio é uma lista de faces.");
            soNoApoio = LerFaces(apoio);
            Exigir((soNoApoio & ~cheias) == 0, "as faces de soNoApoio precisam estar entre as cheias de todas as células.");
        }

        if (forma.Ameia is { } ameia)
        {
            Exigir(!forma.AndavelEmCima, "ninguém pisa na ameia; tire andavelEmCima.");
            Exigir(ameia.Caixa is > 0f and < 1f && ameia.Beiral is >= 0f and < 0.5f && ameia.Fora > ameia.Caixa && ameia.Dentro >= 1f,
                "a ameia tem caixa entre 0 e 1, beiral abaixo de 0,5, a borda de fora acima da caixa e a de dentro em 1 ou mais.");
            Exigir(ameia.Cumeeira is null || (ameia.Cumeeira > ameia.Dentro && ameia.Cumeeira > ameia.Fora), "a cumeeira fica acima das duas bordas.");
            Exigir(!(ameia.Canto && ameia.Cumeeira is not null), "a ameia de canto tem um plano só, sem cumeeira.");
            Exigir(celulas.All(c => c.Y == 0 && c.Z == 0) && (!ameia.Canto || celulas.Length == 1), "a ameia se estende ao longo do muro, no x; a de canto ocupa uma célula.");
        }
        if (forma.Parapeito is { } parapeito)
        {
            Exigir(!forma.AndavelEmCima, "ninguém pisa no parapeito; tire andavelEmCima.");
            Exigir(parapeito.Parede is > 0f and < 1f && parapeito.Reta is > 0f and < 1f && parapeito.Faixa is >= 0f && parapeito.Reta + parapeito.Faixa < 1f,
                "o parapeito tem parede e trecho reto entre 0 e 1, e a faixa do topo cabe acima do trecho reto.");
            Exigir(celulas.All(c => c.Y == 0 && c.Z == 0), "o parapeito se estende ao longo do muro, no x.");
        }
        if (forma.MaoFrancesa is { } mao)
        {
            Exigir(!forma.AndavelEmCima, "ninguém pisa na mão-francesa; tire andavelEmCima.");
            Exigir(celulas.Length == 1, "a mão-francesa ocupa uma célula.");
            Exigir(cheias.HasFlag(Faces.Sul), "a mão-francesa se prende pela face sul, que deve ser cheia.");
            Exigir(mao.Espessura is > 0f and < 1f && mao.VaoNaPonta is > 0f and < 1f && mao.CurvaAte is > 0f and <= 1f,
                "a mão-francesa tem espessura, vão na ponta e fim da curva entre 0 e 1.");
        }

        PerfilDeArco? arco = null;
        if (forma.Arco is { } arcoLido)
        {
            Exigir(celulas.Length == 2 && celulas.Contains(new Celula(0, 0, 1)), "o meio-arco ocupa [0, 0, 0], com a curva, e [0, 0, 1], maciça.");
            Exigir(!forma.Espelha, "o meio-arco é simétrico; tire espelha.");
            Exigir(arcoLido.Curva is { Length: >= 2 } && arcoLido.Curva.All(p => p is { Length: 2 }), "a curva precisa de pelo menos dois pontos [z, vão].");
            var pontos = arcoLido.Curva!.Select(p => (Z: p![0], Vao: p[1])).ToArray();
            Exigir(pontos[0].Z == 0f && pontos[^1].Vao == 0f && pontos[^1].Z <= 1f, "a curva começa em z 0, na ponta, e termina com vão 0, dentro da primeira célula.");
            for (var i = 0; i < pontos.Length; i++)
            {
                Exigir(pontos[i].Vao is >= 0f and < 1f, "o vão fica entre 0 e 1, abaixo do topo.");
                Exigir(i == 0 || (pontos[i].Z > pontos[i - 1].Z && pontos[i].Vao <= pontos[i - 1].Vao), "na curva, z cresce e o vão nunca aumenta.");
            }
            arco = new PerfilDeArco(pontos);
        }
        if (forma.Coluna is { } coluna)
        {
            Exigir(celulas.Length == 1, "a coluna ocupa uma célula; empilhe para subir.");
            Exigir(coluna.Fuste is > 0f and <= 1f && coluna.Placa is > 0f and < 0.5f, "o fuste vai de 0 a 1 e a placa fica abaixo de 0,5.");
        }

        Exigir(forma.Desenho is null or "canto_fora" or "canto_dentro" or "caracol" or "prisma" or "toras" or "parede" or "estrutura" or "tabuas" or "lajes",
            $"desenho desconhecido: '{forma.Desenho}'.");
        Exigir(forma.Desenho is not ("canto_fora" or "canto_dentro" or "caracol") || forma.Perfil is not null, "escada de canto e caracol precisam de navegacao 'escada' e perfil.");
        Exigir(forma.Desenho == "prisma" == forma.Contorno is not null, "o desenho 'prisma' e o contorno andam juntos.");
        (float X, float Z)[]? contorno = null;
        if (forma.Contorno is { } pontosDoContorno)
        {
            Exigir(pontosDoContorno is { Length: >= 3 } && pontosDoContorno.All(p => p is { Length: 2 }), "o contorno precisa de pelo menos três pontos [x, z].");
            contorno = pontosDoContorno.Select(p => (p![0], p[1])).ToArray();
        }
        Exigir(forma.Fina is null or TipoForma.Parede or TipoForma.Piso, $"fina desconhecida: '{forma.Fina}'. Use 'parede' ou 'piso'.");
        Exigir(forma.Fina is null || (celulas.Length == 1 && desenhos == 0 && forma.Desenho is not null), "parede e piso finos ocupam uma célula e dizem o desenho.");

        return [new TipoForma(id, forma.Nome!, celulas, forma.Custo, cheias, forma.AndavelEmCima, forma.Rotaciona, forma.Espelha, forma.Perfil,
            porCelula, arco, forma.Coluna, soNoApoio, forma.Ameia, forma.Parapeito, forma.MaoFrancesa,
            Material: forma.Material, Desenho: forma.Desenho, Contorno: contorno, Fina: forma.Fina, Oculta: forma.Oculta, EmPe: forma.EmPe)];
    }

    /// <summary>Uma viga é uma forma por comprimento, "id_1" até "id_maximo", para o salvamento guardar só o id. Custa 1 a cada 2 de vão.</summary>
    private static IEnumerable<TipoForma> Vigas(string id, string nome, string? material, int maximo, bool escora) =>
        Enumerable.Range(1, maximo).Select(n => new TipoForma($"{id}_{n}", nome, [.. Enumerable.Range(0, n).Select(z => new Celula(0, 0, z))], (n + 1) / 2,
            Faces.Cima | Faces.Baixo | Faces.Norte | Faces.Sul | Faces.Leste | Faces.Oeste, true, true, false, null, Viga: id, Material: material, Escora: escora,
            // A viga é fina: só a laje de cima esconde o vizinho.
            SoNoApoio: Faces.Baixo | Faces.Norte | Faces.Sul | Faces.Leste | Faces.Oeste));

    private static bool Ligadas(Celula[] celulas)
    {
        var faltam = celulas.ToHashSet();
        var fila = new Queue<Celula>([celulas[0]]);
        faltam.Remove(celulas[0]);
        while (fila.TryDequeue(out var c))
            foreach (var vizinha in (ReadOnlySpan<Celula>)[new(c.X + 1, c.Y, c.Z), new(c.X - 1, c.Y, c.Z), new(c.X, c.Y + 1, c.Z),
                new(c.X, c.Y - 1, c.Z), new(c.X, c.Y, c.Z + 1), new(c.X, c.Y, c.Z - 1)])
                if (faltam.Remove(vizinha)) fila.Enqueue(vizinha);
        return faltam.Count == 0;
    }
}
