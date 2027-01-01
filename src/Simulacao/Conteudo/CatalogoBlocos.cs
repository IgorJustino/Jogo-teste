using System.Text.Json;

namespace Simulacao.Conteudo;

/// <summary>Tipo de bloco definido por um mod. Topo, Lado e Fundo são posições em <see cref="CatalogoBlocos.Texturas"/>.</summary>
/// <remarks>
/// Dureza é o tempo de escavação em segundos. Quantidade pode ser fração: 0,25 solta um item a cada quatro blocos.
/// Chanfro é quanto a quina exposta é cortada, em blocos; zero deixa o cubo reto, como em todo o terreno.
/// BordaDaPeca pede ao visual que marque onde cada pedra acaba, com um chanfro só na luz.
/// </remarks>
public sealed record TipoBloco(string Id, string Nome, int Topo, int Lado, int Fundo, float Dureza = 1f, string? Solta = null, float Quantidade = 0f, float Chanfro = 0f, bool BordaDaPeca = false, int Talhe = -1, int EmPe = -1);

/// <summary>
/// Traduz identificadores de texto ("base:pedra") para números pequenos, que é o que o
/// mundo guarda. O número depende da ordem de carga: salvamentos devem usar o texto.
/// </summary>
public sealed class CatalogoBlocos
{
    public const byte Ar = 0;

    private static readonly JsonSerializerOptions Opcoes = new() { PropertyNameCaseInsensitive = true };

    private readonly List<TipoBloco> _tipos = [new TipoBloco("ar", "Ar", 0, 0, 0)];
    private readonly Dictionary<string, byte> _indices = [];
    private readonly List<string> _texturas = [];

    private sealed record BlocoJson(string? Id, string? Nome, string? Textura, string? Topo, string? Lado, string? Fundo,
        float Dureza = 1f, string? Solta = null, float Quantidade = 0f, float Chanfro = 0f, bool BordaDaPeca = false, string? Talhe = null, string? EmPe = null);

    public TipoBloco this[byte indice] => _tipos[indice];

    internal string[] Nomes => _tipos.Select(t => t.Id).ToArray();

    /// <summary>Texturas usadas, no formato "mod:nome".</summary>
    public IReadOnlyList<string> Texturas => _texturas;

    public byte IndiceDe(string id) =>
        _indices.TryGetValue(id, out var indice)
            ? indice
            : throw new KeyNotFoundException($"Bloco desconhecido: '{id}'.");

    /// <summary>Acrescenta os blocos de um mod. O prefixo de cada id deve ser o nome do mod.</summary>
    public void CarregarJson(string mod, string json)
    {
        var blocos = JsonSerializer.Deserialize<List<BlocoJson>>(json, Opcoes) ?? [];
        foreach (var bloco in blocos)
        {
            if (bloco.Id is null || !bloco.Id.StartsWith(mod + ":", StringComparison.Ordinal))
                throw new FormatException($"Bloco '{bloco.Id}' do mod '{mod}' deve começar com '{mod}:'.");
            if (bloco.Chanfro is not (>= 0f and <= 0.2f))
                throw new FormatException($"Bloco '{bloco.Id}': o chanfro vai de 0 a 0,2.");
            if (_tipos.Count > byte.MaxValue)
                throw new InvalidOperationException("Limite de 255 tipos de bloco atingido.");
            if (!_indices.TryAdd(bloco.Id, (byte)_tipos.Count))
                throw new FormatException($"Bloco repetido: '{bloco.Id}'.");

            _tipos.Add(new TipoBloco(bloco.Id, bloco.Nome ?? bloco.Id,
                Textura(mod, bloco.Id, bloco.Topo ?? bloco.Textura),
                Textura(mod, bloco.Id, bloco.Lado ?? bloco.Textura),
                Textura(mod, bloco.Id, bloco.Fundo ?? bloco.Textura),
                bloco.Dureza, bloco.Solta, bloco.Quantidade, bloco.Chanfro, bloco.BordaDaPeca,
                bloco.Talhe is null ? -1 : Textura(mod, bloco.Id, bloco.Talhe),
                bloco.EmPe is null ? -1 : Textura(mod, bloco.Id, bloco.EmPe)));
        }
    }

    private int Textura(string mod, string id, string? nome)
    {
        // O nome vira caminho de arquivo: restringi-lo impede um mod de ler fora da própria pasta.
        if (string.IsNullOrEmpty(nome) || !nome.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_'))
            throw new FormatException($"Textura inválida em '{id}': use só letras minúsculas, números e '_'.");

        var completo = $"{mod}:{nome}";
        var indice = _texturas.IndexOf(completo);
        if (indice >= 0) return indice;
        _texturas.Add(completo);
        return _texturas.Count - 1;
    }
}
