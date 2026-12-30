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

/// <summary>O que entra, o que sai e o tempo de trabalho. Com Nasce, o resultado é um Gelmo novo, que cresce no posto pelos segundos de Cresce; sem nada disso, o próprio posto montado.</summary>
public sealed record Receita(Dictionary<string, int> Entra, string? Sai, float Segundos, string Acao, int Quantidade = 1, bool Nasce = false, float Cresce = 0f);

/// <summary>O posto só pode ser marcado com no máximo esta distância, em blocos livres, até um posto do outro tipo.</summary>
public sealed record Proximidade(string Posto, int Distancia);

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
/// "x" é onde fica quem trabalha; sem ele, basta estar ao lado do posto.
/// "*" é o corpo de uma máquina com a peça pronta à mostra: cabe uma só, e a próxima espera alguém tirá-la dali.
/// Posto Fixo não pode ser desmontado e, se perder o chão, se assenta em outro lugar.
/// Guarda só armazena: recolhe o que está solto e, quando um lugar enche, o item pode virar outro (ver Vira).
/// Lado é quantas células tem cada lado de um lugar. Com 2, o lugar tem 2x2: o item fica na célula mais perto da borda
/// do posto, ao alcance de quem chega, e as outras são "+", que não aceitam nada.
/// "#1", "#2" e "#>" são lugares dentro do corpo: ninguém pisa ali, e quem chega ao lado põe e tira. "#>>" é o abrigo da máquina,
/// que recebe o que ela fez quando a saída está enchendo. Cabe diz quantos vão em cada lugar, pelo texto dele; sem isso, vale a pilha do item.
/// "base:a|base:b", em quem guarda, é um lugar para um item ou outro: vazio, aceita qualquer um deles; ocupado, só o que já tem.
/// SobEncomenda só trabalha para a fila do jogador e só recebe os ingredientes da próxima peça.
/// Ala é a outra metade de uma bancada para dois: um posto do mesmo tamanho, com fila e trabalhador próprios, que nasce e some junto.
/// Em cada metade, as células da outra ficam em branco ("").
/// </summary>
public sealed record TipoPosto(string Id, string Nome, string[][] Lugares, Receita? Receita, Dictionary<string, int>? Custo = null, float Montagem = 0f, int Vagas = 1, float Refeicao = 0f, Geracao? Gera = null, bool Fixo = false, Receita[]? Receitas = null, Porta? Porta = null, bool SobEncomenda = false, bool Guarda = false, int Lado = 1, Proximidade? Perto = null, Dictionary<string, int>? Cabe = null, string? Ala = null)
{
    public const string Corpo = "#";
    public const string DaOutraMetade = "";
    public const string Assento = "@";
    public const string Leito = "=";
    public const string Saida = ">";
    public const string Vao = "|";
    public const string Trabalhador = "x";
    public const string Canteiro = ".";
    public const string Extensao = "+";
    public const string NaMaquina = "*";

    public const string Abrigo = "#>>";

    /// <summary>Lugar que guarda um item dentro do corpo do posto.</summary>
    public static bool NoCorpo(string lugar) => lugar.Length > 1 && lugar[0] == '#';

    /// <summary>"base:a|base:b": o lugar guarda um ou outro, sem misturar; vazio, aceita o que chegar primeiro.</summary>
    public static string[]? Alternativas(string lugar) => lugar.Length > 1 && lugar.Contains('|') ? lugar.Split('|') : null;

    /// <summary>As receitas entre as quais o jogador escolhe. Vazia nos postos que não produzem.</summary>
    public IReadOnlyList<Receita> Opcoes { get; } = Receitas ?? (Receita is null ? [] : [Receita]);

    /// <summary>A peça pronta fica à mostra no corpo do posto, e quem trabalha gira a máquina.</summary>
    public bool Maquina { get; } = Lugares?.Any(l => l.Contains(NaMaquina)) == true;

    /// <summary>O item que vai num lugar com esta receita, ou null se ela não usa o lugar.</summary>
    public static string? ItemDoLugar(string lugar, Receita? receita)
    {
        if (lugar is Saida or NaMaquina or "#>" or Abrigo) return receita?.Sai;
        if (Alternativas(lugar) is { } varios) return varios[0];
        if (Ingrediente(lugar) is not { } n) return NoCorpo(lugar) ? lugar[1..] : lugar;
        return receita is not null && n <= receita.Entra.Count ? receita.Entra.ElementAt(n - 1).Key : null;
    }

    internal static int? Ingrediente(string lugar) => lugar is [>= '1' and <= '9'] or ['#', >= '1' and <= '9'] ? lugar[^1] - '0' : null;

    /// <summary>A mesma planta com uma célula por texto, já com os lugares no tamanho deles.</summary>
    internal TipoPosto PorCelula()
    {
        if (Lado == 1) return this;
        // O item vai para o lado de fora do posto.
        int Fora(int lugar, int lugares) => lugar * 2 < lugares ? 0 : Lado - 1;
        var celulas = new string[Profundidade * Lado][];
        for (var z = 0; z < celulas.Length; z++)
        {
            celulas[z] = new string[Largura * Lado];
            for (var x = 0; x < celulas[z].Length; x++)
            {
                int px = x / Lado, pz = z / Lado;
                celulas[z][x] = Lugares[pz][px] == Corpo || (x % Lado == Fora(px, Largura) && z % Lado == Fora(pz, Profundidade)) ? Lugares[pz][px] : Extensao;
            }
        }
        return this with { Lugares = celulas };
    }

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

    /// <summary>O maior monte deste item que pode existir: no chão, nas costas ou num lugar de posto.</summary>
    public int MaiorMonte(string item)
    {
        var maior = Math.Max(Itens[item].Pilha, Itens[item].Carga);
        foreach (var posto in _postos.Values)
            foreach (var (lugar, quantos) in posto.Cabe ?? [])
                if (quantos > maior && (posto.Opcoes.Count == 0 ? lugar == item || TipoPosto.Alternativas(lugar)?.Contains(item) == true : posto.Opcoes.Any(r => TipoPosto.ItemDoLugar(lugar, r) == item))) maior = quantos;
        return maior;
    }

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
            _postos.Add(posto.Id!, posto.PorCelula());
        }
        foreach (var posto in _postos.Values)
            if (posto.Perto is { } perto && (perto.Posto is null || !_postos.ContainsKey(perto.Posto) || perto.Distancia < 0))
                throw new FormatException($"Posto '{posto.Id}': perto precisa de um posto que exista e de uma distância que não seja negativa.");
        foreach (var posto in _postos.Values) ConferirMetades(posto);
    }

    /// <summary>As duas metades de uma bancada se completam, sem sobra nem falta.</summary>
    private void ConferirMetades(TipoPosto posto)
    {
        if (posto.Ala is { } id)
        {
            if (!_postos.TryGetValue(id, out var ala) || ala.Ala is not null || ala.Custo is not null || !ala.SobEncomenda || !posto.SobEncomenda || _postos.Values.Count(p => p.Ala == id) != 1 ||
                ala.Largura != posto.Largura || ala.Profundidade != posto.Profundidade ||
                posto.Lugares.Zip(ala.Lugares).Any(l => l.First.Zip(l.Second).Any(c => c.First == TipoPosto.DaOutraMetade == (c.Second == TipoPosto.DaOutraMetade))))
                throw new FormatException($"Posto '{posto.Id}': a ala precisa ser outro posto sob encomenda, sem custo, do mesmo tamanho e com as células que faltam neste.");
        }
        else if (posto.Lugares.Any(l => l.Contains(TipoPosto.DaOutraMetade)) && !_postos.Values.Any(p => p.Ala == posto.Id))
            throw new FormatException($"Posto '{posto.Id}': célula em branco só vale numa bancada de duas metades.");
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
        var papeis = (posto.Receita is null ? 0 : 1) + (posto.Refeicao > 0f ? 1 : 0) + (posto.Gera is null ? 0 : 1) + (posto.Cama ? 1 : 0) + (posto.Porta is null ? 0 : 1) + (posto.Guarda ? 1 : 0);
        Exigir(papeis == 1, "precisa de uma coisa só: receita, refeicao, gera, cama, porta ou guarda.");
        Exigir(posto.Porta is null or { Altura: >= 2 and <= 4 }, "a altura da porta vai de 2 a 4.");
        Exigir(posto.Opcoes.All(r => r is { Entra.Count: > 0, Acao: not null, Quantidade: > 0 } && r.Sai is null == r.Nasce), "a receita precisa de entra, acao e de sai ou nasce.");
        Exigir(posto.Opcoes.All(r => r.Cresce == 0f || (r.Nasce && float.IsFinite(r.Cresce) && r.Cresce > 0f)), "cresce só vale em receita com nasce, em segundos.");
        Exigir(posto.Lado is 1 or 2 && (posto.Lado == 1 || posto.Guarda), "lado vai de 1 a 2, e só quem guarda pode mudar.");
        Exigir(posto.Vagas > 0, "vagas deve ser pelo menos 1.");
        Exigir(!posto.SobEncomenda || (posto.Vagas == 1 && posto.Opcoes.Count > 0 && posto.Opcoes.All(r => r.Sai is not null && r.Segundos > 0f)), "sob encomenda precisa de uma vaga e de receitas com saída e tempo positivo.");
        var lugares = posto.Lugares!.SelectMany(l => l).Where(l => l is not (TipoPosto.Corpo or TipoPosto.DaOutraMetade)).ToList();
        Exigir(lugares.Contains(TipoPosto.Assento) == posto.Refeicao > 0f, "assentos e refeicao andam juntos.");
        Exigir(!lugares.Contains(TipoPosto.Trabalhador) || (posto.Receita is not null && posto.Vagas == 1 && lugares.Count(l => l == TipoPosto.Trabalhador) == 1), "o lugar de quem trabalha é um só, em posto com receita e uma vaga.");
        Exigir(!lugares.Contains(TipoPosto.NaMaquina) || (lugares.Count(l => l == TipoPosto.NaMaquina) == 1 && lugares.Contains(TipoPosto.Trabalhador) && !lugares.Contains(TipoPosto.Saida) && !lugares.Any(TipoPosto.NoCorpo) &&
            !posto.SobEncomenda && posto.Opcoes.All(r => r.Sai is not null && r.Quantidade == 1)), "a peça na máquina é uma só, com lugar para quem trabalha, sem outra saída nem encomendas.");
        Exigir(lugares.Contains(TipoPosto.Vao) == posto.Porta is not null, "o vão e porta andam juntos.");
        Exigir(!lugares.Contains(TipoPosto.Abrigo) || lugares.Contains("#>"), "o abrigo '#>>' precisa de uma saída '#>'.");
        for (var z = 1; z < posto.Profundidade - 1; z++)
            for (var x = 1; x < posto.Largura - 1; x++)
                Exigir(!TipoPosto.NoCorpo(posto.Lugares![z][x]), $"ninguém alcança '{posto.Lugares[z][x]}' no meio do corpo: ponha na beirada.");
        foreach (var (lugar, quantos) in posto.Cabe ?? []) Exigir(quantos > 0 && lugares.Contains(lugar), $"cabe '{lugar}' precisa de um lugar que exista e de uma quantidade.");
        Exigir(posto.Guarda || !lugares.Any(l => TipoPosto.Alternativas(l) is not null), "só quem guarda tem lugar para um item ou outro.");
        foreach (var lugar in lugares.SelectMany(l => TipoPosto.Alternativas(l) ?? [l]))
        {
            var id = TipoPosto.NoCorpo(lugar) ? lugar[1..] : lugar;
            var livre = id is TipoPosto.Saida or TipoPosto.NaMaquina or ">>" || TipoPosto.Ingrediente(id) is not null;
            Exigir(!livre || posto.Receita is not null, $"o lugar '{id}' só vale em posto com receita.");
            if (!livre && id is not (TipoPosto.Assento or TipoPosto.Leito or TipoPosto.Vao or TipoPosto.Trabalhador or TipoPosto.Canteiro)) _ = Itens[id];
        }
        foreach (var id in posto.Guarda ? lugares.SelectMany(l => TipoPosto.Alternativas(l) ?? [l]).Distinct() : [])
            if (Itens[id].Vira is { } vira)
                Exigir(vira.Quantidade > 0 && vira.Quantidade <= Itens[vira.Item].Pilha, $"o que '{id}' vira não cabe no lugar.");
        Exigir(posto.Gera is null || (posto.Gera.Segundos > 0f && lugares.Contains(posto.Gera.Item)), "gera precisa de segundos e de um lugar para o item.");
        foreach (var receita in posto.Opcoes)
        {
            if (receita.Sai is not null) _ = Itens[receita.Sai];
            Exigir(receita.Nasce || lugares.Any(l => TipoPosto.ItemDoLugar(l, receita) == receita.Sai), "não há lugar para o que sai.");
            foreach (var (id, quantos) in receita.Entra)
                Exigir(quantos > 0 && quantos <= lugares.Where(l => TipoPosto.ItemDoLugar(l, receita) == id).Sum(l => posto.Cabe?.GetValueOrDefault(l) is > 0 and var cabe ? cabe : Itens[id].Pilha), $"não cabe '{id}' suficiente para a receita.");
        }
        Exigir((posto.Custo?.Count ?? 0) <= lugares.Count(l => l != TipoPosto.Trabalhador), "o custo tem mais itens diferentes do que lugares.");
        foreach (var (id, quantos) in posto.Custo ?? [])
            Exigir(quantos > 0 && quantos <= Itens[id].Pilha, $"o custo de '{id}' não cabe numa pilha.");
    }

    private static void ConferirId(string mod, string? id, bool repetido)
    {
        if (id is null || !id.StartsWith(mod + ":", StringComparison.Ordinal)) throw new FormatException($"'{id}' do mod '{mod}' deve começar com '{mod}:'.");
        if (repetido) throw new FormatException($"Id repetido: '{id}'.");
    }
}
