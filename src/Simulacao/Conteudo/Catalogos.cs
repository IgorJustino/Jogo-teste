using System.Text.Json;

namespace Simulacao.Conteudo;

/// <summary>
/// Planta ou rocha que se coleta. Quantidade e Segundos valem para a escala 1. Só dá para plantar a que tem
/// Crescimento, em segundos até ficar adulta; Espaco é a distância mínima até outra árvore.
/// Com Rebrota, a colheita não mata a planta: ela rende de novo depois desses segundos.
/// </summary>
public sealed record TipoPlanta(string Id, string Nome, string Coleta, string Acao, string Solta, float Quantidade, float Segundos, float Crescimento = 0f, float Espaco = 1f, float Rebrota = 0f);

/// <summary>O que entra, o que sai e o tempo de trabalho. Com Nasce, o resultado é um Gelmo novo; sem nada disso, o próprio posto montado.</summary>
public sealed record Receita(Dictionary<string, int> Entra, string? Sai, float Segundos, string Acao, int Quantidade = 1, bool Nasce = false);

/// <summary>Item que o posto solta sozinho de tempos em tempos, enquanto há lugar para ele.</summary>
public sealed record Geracao(string Item, float Segundos);

/// <summary>
/// Lugar de trabalho que transforma itens, como estrado, bancada e fornalha. Lugares é a planta vista
/// de cima: cada célula diz o item que aceita, "#" é o corpo do posto, onde ninguém pisa, "@" é um assento e "=" é uma cama.
/// Uma mesa não tem receita, e sim Refeicao: quanto a comida rende ali em relação a comer em pé.
/// Posto Fixo não pode ser desmontado e, se perder o chão, se assenta em outro lugar.
/// </summary>
public sealed record TipoPosto(string Id, string Nome, string[][] Lugares, Receita? Receita, Dictionary<string, int>? Custo = null, float Montagem = 0f, int Vagas = 1, float Refeicao = 0f, Geracao? Gera = null, bool Fixo = false)
{
    public const string Corpo = "#";
    public const string Assento = "@";
    public const string Leito = "=";

    public bool Cama => Lugares.Any(l => l.Contains(Leito));

    public int Largura => Lugares[0].Length;
    public int Profundidade => Lugares.Length;
}

/// <summary>Todo o conteúdo carregado dos mods.</summary>
public sealed class Catalogos
{
    private static readonly JsonSerializerOptions Opcoes = new() { PropertyNameCaseInsensitive = true };

    private readonly Dictionary<string, TipoPlanta> _plantas = [];
    private readonly Dictionary<string, TipoPosto> _postos = [];

    public CatalogoBlocos Blocos { get; } = new();
    public CatalogoItens Itens { get; } = new();
    public IReadOnlyDictionary<string, TipoPlanta> Plantas => _plantas;
    public IReadOnlyDictionary<string, TipoPosto> Postos => _postos;

    public static Catalogos Carregar(string pastaDeMods, string mod)
    {
        var catalogos = new Catalogos();
        string Ler(string arquivo) => File.ReadAllText(Path.Combine(pastaDeMods, mod, arquivo));
        catalogos.Blocos.CarregarJson(mod, Ler("blocos.json"));
        catalogos.Itens.CarregarJson(mod, Ler("itens.json"));
        catalogos.CarregarPlantas(mod, Ler("plantas.json"));
        catalogos.CarregarPostos(mod, Ler("postos.json"));
        return catalogos;
    }

    public void CarregarPlantas(string mod, string json)
    {
        foreach (var planta in JsonSerializer.Deserialize<List<TipoPlanta>>(json, Opcoes) ?? [])
        {
            ConferirId(mod, planta.Id, _plantas.ContainsKey(planta.Id ?? ""));
            if (planta.Nome is null || planta.Coleta is null || planta.Acao is null || planta.Solta is null)
                throw new FormatException($"Planta '{planta.Id}' precisa de nome, coleta, acao e solta.");
            _ = Itens[planta.Solta];
            _plantas.Add(planta.Id!, planta);
        }
    }

    public void CarregarPostos(string mod, string json)
    {
        foreach (var posto in JsonSerializer.Deserialize<List<TipoPosto>>(json, Opcoes) ?? [])
        {
            ConferirId(mod, posto.Id, _postos.ContainsKey(posto.Id ?? ""));
            Conferir(posto);
            _postos.Add(posto.Id!, posto);
        }
    }

    /// <summary>Recusa na carga o posto que travaria no jogo, com uma mensagem para quem fez o mod.</summary>
    private void Conferir(TipoPosto posto)
    {
        void Exigir(bool certo, string problema)
        {
            if (!certo) throw new FormatException($"Posto '{posto.Id}': {problema}");
        }

        Exigir(posto.Nome is not null, "falta o nome.");
        Exigir(posto.Lugares is { Length: > 0 } && posto.Lugares[0].Length > 0 && posto.Lugares.All(l => l.Length == posto.Largura), "lugares deve ser um retângulo.");
        var papeis = (posto.Receita is null ? 0 : 1) + (posto.Refeicao > 0f ? 1 : 0) + (posto.Gera is null ? 0 : 1) + (posto.Cama ? 1 : 0);
        Exigir(papeis == 1, "precisa de uma coisa só: receita, refeicao, gera ou cama.");
        Exigir(posto.Receita is null || (posto.Receita is { Entra.Count: > 0, Acao: not null } && posto.Receita.Sai is null == posto.Receita.Nasce), "a receita precisa de entra, acao e de sai ou nasce.");
        Exigir(posto.Vagas > 0 && posto.Receita is not { Quantidade: <= 0 }, "vagas e quantidade devem ser pelo menos 1.");
        var lugares = posto.Lugares!.SelectMany(l => l).Where(l => l != TipoPosto.Corpo).ToList();
        Exigir(lugares.Contains(TipoPosto.Assento) == posto.Refeicao > 0f, "assentos e refeicao andam juntos.");
        foreach (var id in lugares)
            if (id is not (TipoPosto.Assento or TipoPosto.Leito)) _ = Itens[id];
        Exigir(posto.Gera is null || (posto.Gera.Segundos > 0f && lugares.Contains(posto.Gera.Item)), "gera precisa de segundos e de um lugar para o item.");
        if (posto.Receita is { } receita)
        {
            Exigir(receita.Nasce || lugares.Contains(receita.Sai!), "não há lugar para o que sai.");
            foreach (var (id, quantos) in receita.Entra)
                Exigir(quantos > 0 && quantos <= lugares.Count(l => l == id) * Itens[id].Pilha, $"não cabe '{id}' suficiente para a receita.");
        }
        Exigir((posto.Custo?.Count ?? 0) <= lugares.Count, "o custo tem mais itens diferentes do que lugares.");
        foreach (var (id, quantos) in posto.Custo ?? [])
            Exigir(quantos > 0 && quantos <= Itens[id].Pilha, $"o custo de '{id}' não cabe numa pilha.");
    }

    private static void ConferirId(string mod, string? id, bool repetido)
    {
        if (id is null || !id.StartsWith(mod + ":", StringComparison.Ordinal)) throw new FormatException($"'{id}' do mod '{mod}' deve começar com '{mod}:'.");
        if (repetido) throw new FormatException($"Id repetido: '{id}'.");
    }
}
