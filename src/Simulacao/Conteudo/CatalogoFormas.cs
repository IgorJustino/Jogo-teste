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
/// Formato de uma peça de construção, separado do material de que ela é feita. Celulas são as que a peça
/// ocupa a partir da âncora (0, 0, 0); Custo é em blocos do material. Cheias são os lados da peça que
/// fecham a célula por completo, por onde passa o apoio. Escada só existe nas formas por onde se sobe.
/// </summary>
public sealed record TipoForma(string Id, string Nome, IReadOnlyList<Celula> Celulas, int Custo, Faces Cheias,
    bool AndavelEmCima, bool Rotaciona, bool Espelha, PerfilDeEscada? Escada)
{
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

    private sealed record FormaJson(string? Id, string? Nome, int[]?[]? Celulas, int Custo, string?[]? Cheias,
        bool AndavelEmCima = false, bool Rotaciona = false, bool Espelha = false, string? Navegacao = null, PerfilDeEscada? Perfil = null);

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
            var forma = Ler(mod, elemento);
            if (_formas.ContainsKey(forma.Id) || !novas.TryAdd(forma.Id, forma))
                throw new FormatException($"Forma repetida: '{forma.Id}'.");
        }
        foreach (var (id, forma) in novas) _formas.Add(id, forma);
    }

    private static TipoForma Ler(string mod, JsonElement elemento)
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
        Exigir(forma.Custo >= 1, "o custo deve ser pelo menos 1.");
        Exigir(forma.Celulas is { Length: > 0 } && forma.Celulas.All(c => c is { Length: 3 }), "cada célula precisa de três números: x, y e z.");
        var celulas = forma.Celulas!.Select(c => new Celula(c![0], c[1], c[2])).ToArray();
        Exigir(celulas.Distinct().Count() == celulas.Length, "há célula repetida.");
        Exigir(celulas.Contains(new Celula(0, 0, 0)), "falta a célula [0, 0, 0], a âncora.");
        Exigir(Ligadas(celulas), "as células devem se tocar pelos lados, porque a peça é um corpo só.");

        Exigir(forma.Cheias is not null, "falta cheias; use uma lista vazia se nenhuma face fecha a célula.");
        var cheias = Faces.Nenhuma;
        foreach (var nome in forma.Cheias!)
        {
            var face = Faces.Nenhuma;
            Exigir(nome is not null && NomesDasFaces.TryGetValue(nome, out face), $"face desconhecida: '{nome}'. Use {string.Join(", ", NomesDasFaces.Keys)}.");
            Exigir((cheias & face) == 0, $"face repetida: '{nome}'.");
            cheias |= face;
        }

        Exigir(forma.Navegacao is null or "escada", $"navegacao desconhecida: '{forma.Navegacao}'. Só existe 'escada'.");
        Exigir(forma.Navegacao is null == forma.Perfil is null, "navegacao 'escada' e perfil andam juntos.");
        if (forma.Perfil is { } perfil)
        {
            Exigir(celulas.Length == 1, "a escada ocupa uma célula só.");
            Exigir(!forma.AndavelEmCima, "na escada se sobe pelos degraus; tire andavelEmCima.");
            Exigir(perfil.Degraus >= 1 && Math.Abs(perfil.Degraus * perfil.Espelho - 1f) < 0.001f, "degraus vezes espelho deve dar 1, a altura da célula.");
        }

        return new TipoForma(id, forma.Nome!, celulas, forma.Custo, cheias, forma.AndavelEmCima, forma.Rotaciona, forma.Espelha, forma.Perfil);
    }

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
