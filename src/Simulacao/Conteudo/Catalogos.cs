using System.Text.Json;

namespace Simulacao.Conteudo;

/// <summary>
/// Planta ou rocha que se coleta. Quantidade e Segundos valem para a escala 1. Só dá para plantar a que tem
/// Crescimento, em segundos até ficar adulta; Espaco é a distância mínima até outra árvore.
/// Com Rebrota, a colheita não mata a planta: ela rende de novo depois desses segundos.
/// Com Semente, é de plantação: plantar gasta um desses itens, e a colônia colhe sozinha. Agua é a distância máxima até o rio, em blocos.
/// </summary>
public sealed record TipoPlanta(string Id, string Nome, string Coleta, string Acao, string Solta, float Quantidade, float Segundos, float Crescimento = 0f, float Espaco = 1f, float Rebrota = 0f,
    string? Semente = null, int Agua = 0);

/// <summary>O que entra, o que sai e o tempo de trabalho. Com Nasce, o resultado é um Gelmo novo; sem nada disso, o próprio posto montado.</summary>
public sealed record Receita(Dictionary<string, int> Entra, string? Sai, float Segundos, string Acao, int Quantidade = 1, bool Nasce = false);

/// <summary>Item que o posto solta sozinho de tempos em tempos, enquanto há lugar para ele.</summary>
public sealed record Geracao(string Item, float Segundos);

/// <summary>Porta: Gelmos passam por ela, a menos que o jogador a tranque. Altura do vão, em blocos, e quanto dano aguenta.</summary>
public sealed record Porta(int Altura, float Resistencia = 100f);

/// <summary>
/// Lugar de trabalho que transforma itens, como estrado, bancada e fornalha. Lugares é a planta vista
/// de cima: cada célula diz o item que aceita, "#" é o corpo do posto, onde ninguém pisa, "@" é um assento e "=" é uma cama.
/// Com várias Receitas, o jogador escolhe uma, e os lugares se adaptam: "1" é o primeiro ingrediente
/// da receita escolhida, "2" o segundo, e ">" é o que sai.
/// Uma mesa não tem receita, e sim Refeicao: quanto a comida rende ali em relação a comer em pé.
/// Na porta, "|" é o vão e "." guarda material só durante a obra; depois fica livre.
/// Posto Fixo não pode ser desmontado e, se perder o chão, se assenta em outro lugar.
/// SobEncomenda só trabalha para a fila do jogador e só recebe os ingredientes da próxima peça.
/// </summary>
public sealed record TipoPosto(string Id, string Nome, string[][] Lugares, Receita? Receita, Dictionary<string, int>? Custo = null, float Montagem = 0f, int Vagas = 1, float Refeicao = 0f, Geracao? Gera = null, bool Fixo = false, Receita[]? Receitas = null, Porta? Porta = null, bool SobEncomenda = false)
{
    public const string Corpo = "#";
    public const string Assento = "@";
    public const string Leito = "=";
    public const string Saida = ">";
    public const string Vao = "|";
    public const string Canteiro = ".";

    /// <summary>As receitas entre as quais o jogador escolhe. Vazia nos postos que não produzem.</summary>
    public IReadOnlyList<Receita> Opcoes { get; } = Receitas ?? (Receita is null ? [] : [Receita]);

    /// <summary>O item que vai num lugar com esta receita, ou null se ela não usa o lugar.</summary>
    public static string? ItemDoLugar(string lugar, Receita? receita)
    {
        if (lugar == Saida) return receita?.Sai;
        if (Ingrediente(lugar) is not { } n) return lugar;
        return receita is not null && n <= receita.Entra.Count ? receita.Entra.ElementAt(n - 1).Key : null;
    }

    internal static int? Ingrediente(string lugar) => lugar is [>= '1' and <= '9'] ? lugar[0] - '0' : null;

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
    public CatalogoFormas Formas { get; } = new();
    public CatalogoItens Itens { get; } = new();
    public TipoInvasoes? Invasoes { get; private set; }
    public IReadOnlyDictionary<string, TipoPlanta> Plantas => _plantas;
    public IReadOnlyDictionary<string, TipoPosto> Postos => _postos;

    public static Catalogos Carregar(string pastaDeMods, string mod)
    {
        var catalogos = new Catalogos();
        string Ler(string arquivo) => File.ReadAllText(Path.Combine(pastaDeMods, mod, arquivo));
        catalogos.Blocos.CarregarJson(mod, Ler("blocos.json"));
        catalogos.Formas.CarregarJson(mod, Ler("formas.json"));
        catalogos.Itens.CarregarJson(mod, Ler("itens.json"));
        catalogos.CarregarPlantas(mod, Ler("plantas.json"));
        catalogos.CarregarPostos(mod, Ler("postos.json"));
        catalogos.CarregarInvasoes(Ler("invasoes.json"));
        return catalogos;
    }

    public void CarregarInvasoes(string json) => Invasoes = TipoInvasoes.Ler(json);

    public void CarregarPlantas(string mod, string json)
    {
        foreach (var planta in JsonSerializer.Deserialize<List<TipoPlanta>>(json, Opcoes) ?? [])
        {
            ConferirId(mod, planta.Id, _plantas.ContainsKey(planta.Id ?? ""));
            if (planta.Nome is null || planta.Coleta is null || planta.Acao is null || planta.Solta is null)
                throw new FormatException($"Planta '{planta.Id}' precisa de nome, coleta, acao e solta.");
            _ = Itens[planta.Solta];
            if (planta.Semente is not null) _ = Itens[planta.Semente];
            if (planta.Semente is not null && planta.Rebrota <= 0f) throw new FormatException($"Planta '{planta.Id}' tem semente e precisa de rebrota, o tempo para amadurecer.");
            _plantas.Add(planta.Id!, planta);
        }
    }

    public void CarregarPostos(string mod, string json)
    {
        foreach (var lido in JsonSerializer.Deserialize<List<TipoPosto>>(json, Opcoes) ?? [])
        {
            if (lido is { Receitas: not null, Receita: not null } or { Receitas.Length: 0 }) throw new FormatException($"Posto '{lido.Id}': use receita ou receitas, com pelo menos uma.");
            var posto = lido.Receitas is null ? lido : lido with { Receita = lido.Receitas[0] };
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
        var papeis = (posto.Receita is null ? 0 : 1) + (posto.Refeicao > 0f ? 1 : 0) + (posto.Gera is null ? 0 : 1) + (posto.Cama ? 1 : 0) + (posto.Porta is null ? 0 : 1);
        Exigir(papeis == 1, "precisa de uma coisa só: receita, refeicao, gera, cama ou porta.");
        Exigir(posto.Porta is null or { Altura: >= 2 and <= 4 }, "a altura da porta vai de 2 a 4.");
        Exigir(posto.Opcoes.All(r => r is { Entra.Count: > 0, Acao: not null, Quantidade: > 0 } && r.Sai is null == r.Nasce), "a receita precisa de entra, acao e de sai ou nasce.");
        Exigir(posto.Vagas > 0, "vagas deve ser pelo menos 1.");
        Exigir(!posto.SobEncomenda || (posto.Vagas == 1 && posto.Opcoes.Count > 0 && posto.Opcoes.All(r => r.Sai is not null && r.Quantidade == 1 && r.Segundos > 0f)), "sob encomenda precisa de uma vaga e receitas de uma peça com tempo positivo.");
        var lugares = posto.Lugares!.SelectMany(l => l).Where(l => l != TipoPosto.Corpo).ToList();
        Exigir(lugares.Contains(TipoPosto.Assento) == posto.Refeicao > 0f, "assentos e refeicao andam juntos.");
        Exigir(lugares.Contains(TipoPosto.Vao) == posto.Porta is not null, "o vão e porta andam juntos.");
        foreach (var id in lugares)
        {
            var livre = id == TipoPosto.Saida || TipoPosto.Ingrediente(id) is not null;
            Exigir(!livre || posto.Receita is not null, $"o lugar '{id}' só vale em posto com receita.");
            if (!livre && id is not (TipoPosto.Assento or TipoPosto.Leito or TipoPosto.Vao or TipoPosto.Canteiro)) _ = Itens[id];
        }
        Exigir(posto.Gera is null || (posto.Gera.Segundos > 0f && lugares.Contains(posto.Gera.Item)), "gera precisa de segundos e de um lugar para o item.");
        foreach (var receita in posto.Opcoes)
        {
            if (receita.Sai is not null) _ = Itens[receita.Sai];
            Exigir(receita.Nasce || lugares.Any(l => TipoPosto.ItemDoLugar(l, receita) == receita.Sai), "não há lugar para o que sai.");
            foreach (var (id, quantos) in receita.Entra)
                Exigir(quantos > 0 && quantos <= lugares.Count(l => TipoPosto.ItemDoLugar(l, receita) == id) * Itens[id].Pilha, $"não cabe '{id}' suficiente para a receita.");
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
