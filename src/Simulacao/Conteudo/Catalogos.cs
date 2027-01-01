using System.Text.Json;

namespace Simulacao.Conteudo;

/// <summary>
/// Planta ou rocha que se coleta. Quantidade e Segundos valem para a escala 1. Só dá para plantar a que tem
/// Crescimento, em segundos até ficar adulta; Espaco é a distância mínima até outra árvore.
/// Com Rebrota, a colheita não mata a planta: ela rende de novo depois desses segundos.
/// Com Semente, é de plantação: plantar gasta um desses itens, e a colônia colhe sozinha. Agua é a distância máxima até o rio, em blocos.
/// Com Vida, é uma árvore de corte: cada golpe tira um tanto, os Segundos não contam, e ela cai deixando o Toco, que é outra planta.
/// Com Vira, a planta crescida se transforma em outra: com o tempo, com visitas de abelhas, ou com os dois.
/// Com Depois, a colheita só tira o fruto, e a planta passa a ser essa outra; numa rocha, é como ela fica depois de perder um pedaço. Flor conta para as abelhas. Sombra pede árvore ou teto por perto.
/// Grupo é onde ela aparece no menu de plantar e o vaso que a aceita; quem tem Grupo, Rebrota e nenhuma Semente se planta de graça.
/// Coleta "enfeite" é o que não se colhe.
/// </summary>
public sealed record TipoPlanta(string Id, string Nome, string Coleta, string Acao, string Solta, float Quantidade, float Segundos, float Crescimento = 0f, float Espaco = 1f, float Rebrota = 0f,
    string? Semente = null, int Agua = 0, float Vida = 0f, string? Toco = null, Virada? Vira = null, string? Depois = null, bool Flor = false, bool Sombra = false, string? Grupo = null)
{
    public const string Enfeite = "enfeite";

    /// <summary>O jogador pode mandar plantar.</summary>
    public bool Plantavel => Crescimento > 0f || Semente is not null || (Grupo is not null && Rebrota > 0f);

    /// <summary>Ocupa o bloco inteiro: ninguém passa por ela.</summary>
    public bool Barra => Vida > 0f || Coleta == "minerar";
}

/// <summary>No que a planta se transforma, depois de quantos segundos e de quantas visitas de abelhas.</summary>
public sealed record Virada(string Planta, float Segundos = 0f, int Visitas = 0);

/// <summary>O que entra, o que sai e o tempo de trabalho. Devolve volta junto com o que sai, como o pote vazio. Com Nasce, o resultado é um Gelmo novo, que cresce no posto pelos segundos de Cresce; sem nada disso, o próprio posto montado. Aba junta as receitas parecidas na janela do posto.</summary>
public sealed record Receita(Dictionary<string, int> Entra, string? Sai, float Segundos, string Acao, int Quantidade = 1, bool Nasce = false, float Cresce = 0f, Dictionary<string, int>? Devolve = null, string? Aba = null);

/// <summary>Colmeia: não produz por receita, e sim com as visitas das abelhas às flores. Abelhas é com quantas ela começa. A Natural não se constrói nem se desmonta.</summary>
public sealed record TipoColmeia(int Abelhas = 0, bool Natural = false);

/// <summary>Só enfeita: Luz é a cor da lanterna, e Vaso é o grupo de plantas que cabe nele.</summary>
public sealed record TipoEnfeite(string? Luz = null, string? Vaso = null);

/// <summary>
/// Sentinela: atira sozinha no que enxerga, de Altura blocos acima do pé. Carga é quantas lascas cabem, de qualquer tipo de Municao, e cada uma rende
/// TirosPorLasca. PorEstagio diz quantas a árvore-mãe sustenta em cada tamanho dela.
/// </summary>
public sealed record TipoSentinela(float Alcance, float Intervalo, float Dano, string[] Municao, int Carga = 4, int TirosPorLasca = 10, int[]? PorEstagio = null, float Altura = 2.3f);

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
/// Se a chave for um ingrediente, vale para ele em qualquer lugar de entrada: 150 minérios, mas só 8 barras.
/// "base:a|base:b", em quem guarda, é um lugar para um item ou outro: vazio, aceita qualquer um deles; ocupado, só o que já tem.
/// SobEncomenda só trabalha para a fila do jogador e só recebe os ingredientes da próxima peça.
/// Ala é a outra metade de uma bancada para dois: um posto do mesmo tamanho, com fila e trabalhador próprios, que nasce e some junto.
/// Em cada metade, as células da outra ficam em branco ("").
/// Trilho é marcado em linha: cada bloco gasta o custo e a montagem, e o que fica no mapa é só o trilho.
/// Carrinho, em quem guarda, é quanto leva o carrinho que sai dali pelo trilho; Descarga marca onde ele se esvazia.
/// "*tudo", em quem guarda, aceita qualquer item, um tipo por vez. Num lugar de Lado 2 cabem quatro pilhas, ou o que Cabe disser para o item.
/// Antigo existe só para as partidas salvas: não aparece para construir.
/// "#." é corpo do posto pronto e, durante a obra, recebe o material dela.
/// </summary>
/// <summary>Peças que a bancada faz de uma vez, com um clique: o equipamento inteiro de um soldado.</summary>
/// <remarks>Aba: a aba das receitas em que o conjunto aparece.</remarks>
public sealed record Conjunto(string Nome, string[] Pecas, string? Aba = null);

public sealed record TipoPosto(string Id, string Nome, string[][] Lugares, Receita? Receita, Dictionary<string, int>? Custo = null, float Montagem = 0f, int Vagas = 1, float Refeicao = 0f, Geracao? Gera = null, bool Fixo = false, Receita[]? Receitas = null, Porta? Porta = null, bool SobEncomenda = false, bool Guarda = false, int Lado = 1, Proximidade? Perto = null, Dictionary<string, int>? Cabe = null, string? Ala = null, TipoColmeia? Colmeia = null, TipoEnfeite? Enfeite = null, TipoSentinela? Sentinela = null, bool Trilho = false, int Carrinho = 0, bool Descarga = false, bool Antigo = false, Conjunto[]? Conjuntos = null)
{
    public const string Tudo = "*tudo";

    public const string Corpo = "#";
    public const string CorpoDaObra = "#.";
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

    /// <summary>Quantos deste item vão no lugar, ou 0 se o posto não diz e vale a pilha.</summary>
    internal int QuantoCabe(string lugar, string item) =>
        Cabe is null ? 0 : (Universal || Ingrediente(lugar) is not null) && Cabe.TryGetValue(item, out var doItem) ? doItem : Cabe.GetValueOrDefault(lugar);

    /// <summary>Guarda qualquer coisa: o jogo mostra o que ele tem dentro.</summary>
    public bool Universal { get; init; }

    /// <summary>Quantos cabem no lugar: o que o posto diz, ou a pilha do item, que num armazém para tudo vai em cada bloco dele.</summary>
    internal int Capacidade(string lugar, string item, int pilha) => QuantoCabe(lugar, item) is > 0 and var cabe ? cabe : Universal ? pilha * Lado * Lado : pilha;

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
    private readonly Dictionary<string, TipoInimigo> _inimigos = [];

    public CatalogoBlocos Blocos { get; } = new();
    public CatalogoFormas Formas { get; } = new();
    public CatalogoItens Itens { get; } = new();
    public TipoInvasoes? Invasoes { get; private set; }
    public IReadOnlyList<Marco> Marcos { get; private set; } = [];
    public IReadOnlyDictionary<string, TipoPlanta> Plantas => _plantas;
    public IReadOnlyDictionary<string, TipoPosto> Postos => _postos;
    public IReadOnlyDictionary<string, TipoInimigo> Inimigos => _inimigos;

    /// <summary>O maior monte deste item que pode existir: no chão, nas costas ou num lugar de posto.</summary>
    public int MaiorMonte(string item)
    {
        var maior = Math.Max(Itens[item].Pilha, Itens[item].Carga);
        foreach (var posto in _postos.Values)
        {
            if (posto.Cabe is null && !posto.Universal) continue;
            foreach (var lugar in posto.Lugares.SelectMany(l => l).Distinct())
                if (posto.Opcoes.Count == 0 ? lugar == item || TipoPosto.Alternativas(lugar)?.Contains(item) == true : posto.Opcoes.Any(r => TipoPosto.ItemDoLugar(lugar, r) == item)) maior = Math.Max(maior, posto.Universal ? posto.Capacidade(lugar, item, Itens[item].Pilha) : posto.QuantoCabe(lugar, item));
        }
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
        catalogos.CarregarInimigos(mod, Ler("inimigos.json"));
        catalogos.CarregarInvasoes(Ler("invasoes.json"));
        if (File.Exists(Path.Combine(pastaDeMods, mod, "marcos.json"))) catalogos.CarregarMarcos(Ler("marcos.json"));
        return catalogos;
    }

    public void CarregarMarcos(string json) => Marcos = Marco.Ler(json, this);

    /// <summary>Depois dos inimigos: as ondas só chamam tipos que existem.</summary>
    public void CarregarInvasoes(string json)
    {
        var invasoes = TipoInvasoes.Ler(json);
        foreach (var id in invasoes.Ondas.SelectMany(o => o.Outros?.Keys.ToArray() ?? []))
            if (!_inimigos.ContainsKey(id)) throw new FormatException($"Invasões: não existe o inimigo '{id}'.");
        Invasoes = invasoes;
    }

    public void CarregarInimigos(string mod, string json)
    {
        foreach (var tipo in JsonSerializer.Deserialize<List<TipoInimigo>>(json, Opcoes) ?? [])
        {
            ConferirId(mod, tipo.Id, _inimigos.ContainsKey(tipo.Id ?? ""));
            if (string.IsNullOrWhiteSpace(tipo.Nome) || string.IsNullOrWhiteSpace(tipo.Plural)) throw new FormatException($"Inimigo '{tipo.Id}' precisa de nome e plural.");
            if (!((float[])[tipo.Vida, tipo.Golpe, tipo.Velocidade, tipo.VelocidadeComCoracao, tipo.Altura, tipo.Intervalo, tipo.Obra]).All(v => float.IsFinite(v) && v > 0f))
                throw new FormatException($"Inimigo '{tipo.Id}': vida, golpe, velocidades, altura, intervalo e obra devem ser positivos.");
            if (tipo.Corpo is < 1 or > 2 || tipo.Arremesso is { } a && !(a.Altura is > 0f and <= 8f && a.Distancia is >= 1 and <= 12 && a.ACada >= 1))
                throw new FormatException($"Inimigo '{tipo.Id}': corpo é 1 ou 2, e o arremesso tem altura até 8, distância até 12 e aCada positivo.");
            if (tipo.Pedrada is { } p && !(p.Dano is > 0f and <= 1000f && p.Alcance is >= 2f and <= 40f && p.Solta > 0f && p.Solta < p.Duracao && p.Duracao <= p.Intervalo && p.Intervalo <= 600f))
                throw new FormatException($"Inimigo '{tipo.Id}': a pedrada tem dano positivo, alcance de 2 a 40, e solta antes do fim da duração, que cabe no intervalo.");
            if (tipo.Pedrada is { } ninhada && (ninhada.Cria is null ? ninhada.Vivas != 0 : ninhada.Vivas is < 1 or > 20 || !(ninhada.Obra is >= 0f and <= 1000f)))
                throw new FormatException($"Inimigo '{tipo.Id}': quem cria diz quantas vivas, de 1 a 20, e uma obra que não seja negativa.");
            if (tipo.Poros is { } poros && !(poros.Raio is > 0f and <= 20f && poros.Lentidao is >= 0f and < 1f && poros.Fraqueza is >= 0f and < 1f))
                throw new FormatException($"Inimigo '{tipo.Id}': os poros têm raio até 20, e lentidão e fraqueza de 0 até menos de 1.");
            _inimigos.Add(tipo.Id!, tipo);
        }
        foreach (var tipo in _inimigos.Values)
            if (tipo.Pedrada?.Cria is { } cria && (!_inimigos.TryGetValue(cria, out var filho) || filho.Pedrada?.Cria is not null))
                throw new FormatException($"Inimigo '{tipo.Id}': a cria '{cria}' precisa existir e não pode criar outros.");
    }

    public void CarregarPlantas(string mod, string json)
    {
        foreach (var planta in JsonSerializer.Deserialize<List<TipoPlanta>>(json, Opcoes) ?? [])
        {
            ConferirId(mod, planta.Id, _plantas.ContainsKey(planta.Id ?? ""));
            if (planta.Nome is null || planta.Coleta is null || planta.Acao is null || planta.Solta is null)
                throw new FormatException($"Planta '{planta.Id}' precisa de nome, coleta, acao e solta.");
            _ = Itens[planta.Solta];
            if (planta.Semente is not null) _ = Itens[planta.Semente];
            if (planta.Vira is { } vira && (vira.Segundos < 0f || vira.Visitas < 0 || vira.Segundos + vira.Visitas <= 0f)) throw new FormatException($"Planta '{planta.Id}': vira precisa de segundos ou de visitas.");
            if (planta.Semente is not null && planta.Rebrota <= 0f) throw new FormatException($"Planta '{planta.Id}' tem semente e precisa de rebrota, o tempo para amadurecer.");
            _plantas.Add(planta.Id!, planta);
        }
        foreach (var planta in _plantas.Values)
        foreach (var outra in (ReadOnlySpan<string?>)[planta.Vira?.Planta, planta.Depois])
            if (outra is not null && !_plantas.ContainsKey(outra)) throw new FormatException($"Planta '{planta.Id}' vira uma que não existe: '{outra}'.");
        foreach (var planta in _plantas.Values)
            if (planta.Toco is { } toco && !_plantas.ContainsKey(toco)) throw new FormatException($"Planta '{planta.Id}' deixa um toco que não existe: '{toco}'.");
    }

    public void CarregarPostos(string mod, string json)
    {
        foreach (var lido in JsonSerializer.Deserialize<List<TipoPosto>>(json, Opcoes) ?? [])
        {
            if (lido is { Receitas: not null, Receita: not null } or { Receitas.Length: 0 }) throw new FormatException($"Posto '{lido.Id}': use receita ou receitas, com pelo menos uma.");
            var posto = lido.Receitas is null ? lido : lido with { Receita = lido.Receitas[0] };
            if (posto is { Guarda: true, Lugares: not null } && posto.Lugares.Any(l => l.Contains(TipoPosto.Tudo)))
            {
                var tudo = string.Join('|', Itens.Todos.Where(i => !i.ForaDoArmazem).Select(i => i.Id));
                posto = posto with { Universal = true, Lugares = [.. posto.Lugares.Select(l => l.Select(c => c == TipoPosto.Tudo ? tudo : c).ToArray())] };
            }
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
        var papeis = (posto.Receita is null ? 0 : 1) + (posto.Refeicao > 0f ? 1 : 0) + (posto.Gera is null ? 0 : 1) + (posto.Cama ? 1 : 0) + (posto.Porta is null ? 0 : 1) + (posto.Guarda ? 1 : 0) + (posto.Colmeia is null ? 0 : 1) + (posto.Enfeite is null ? 0 : 1) + (posto.Sentinela is null ? 0 : 1) + (posto.Trilho ? 1 : 0);
        Exigir(papeis == 1, "precisa de uma coisa só: receita, refeicao, gera, cama, porta, guarda, colmeia, enfeite, sentinela ou trilho.");
        Exigir(!posto.Trilho || (posto.Lugares is [["."]] && posto.Custo is { Count: 1 } && posto.Custo.Values.All(q => q > 0) && posto.Montagem > 0f), "o trilho tem um lugar só, \".\", e custa um tipo de item, com montagem positiva.");
        Exigir(posto.Carrinho >= 0 && ((posto.Carrinho == 0 && !posto.Descarga) || (posto.Guarda && (posto.Carrinho == 0 || !posto.Descarga))), "carrinho e descarga valem em quem guarda, e nunca os dois juntos.");
        Exigir(posto.Porta is null or { Altura: >= 2 and <= 4 }, "a altura da porta vai de 2 a 4.");
        Exigir(posto.Opcoes.All(r => r is { Entra.Count: > 0, Acao: not null, Quantidade: > 0 } && r.Sai is null == r.Nasce), "a receita precisa de entra, acao e de sai ou nasce.");
        Exigir((posto.Conjuntos ?? []).All(c => c is { Nome.Length: > 0, Pecas.Length: > 0 } && c.Pecas.All(peca => posto.Opcoes.Any(r => r.Sai == peca))), "cada peça de um conjunto precisa ser feita por uma receita do posto.");
        Exigir(posto.Opcoes.All(r => r.Cresce == 0f || (r.Nasce && float.IsFinite(r.Cresce) && r.Cresce > 0f)), "cresce só vale em receita com nasce, em segundos.");
        Exigir(posto.Lado is 1 or 2 && (posto.Lado == 1 || posto.Guarda), "lado vai de 1 a 2, e só quem guarda pode mudar.");
        Exigir(posto.Vagas > 0, "vagas deve ser pelo menos 1.");
        Exigir(!posto.SobEncomenda || (posto.Vagas == 1 && posto.Opcoes.Count > 0 && posto.Opcoes.All(r => r.Sai is not null && r.Segundos > 0f)), "sob encomenda precisa de uma vaga e de receitas com saída e tempo positivo.");
        Exigir((posto.Colmeia is null && posto.Enfeite is null && posto.Sentinela is null) || (posto.Largura == 1 && posto.Profundidade == 1 && TipoPosto.NoCorpo(posto.Lugares![0][0] + ".")), "colmeia, enfeite e sentinela ocupam um bloco só, de corpo.");
        if (posto.Sentinela is { } sentinela)
        {
            Exigir(sentinela is { Alcance: > 0f and <= 64f, Intervalo: > 0f and <= 60f, Dano: > 0f and <= 1e6f, Altura: > 0f and < 8f, Carga: > 0, TirosPorLasca: > 0 }, "alcance, intervalo, dano, altura, carga e tiros por lasca da sentinela devem ser positivos.");
            Exigir(sentinela.Municao is { Length: > 0 } && sentinela.PorEstagio is null or { Length: > 0 }, "a sentinela precisa de municao, e porEstagio não pode ser vazio.");
            foreach (var id in sentinela.Municao) Exigir(sentinela.Carga <= Itens[id].Pilha, $"a carga de '{id}' não cabe numa pilha.");
        }
        Exigir(posto.Colmeia is null || Itens.Todos.Any(i => i.Id == posto.Id), "a colmeia precisa de um item com o mesmo id, para ser carregada.");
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
        foreach (var (lugar, quantos) in posto.Cabe ?? []) Exigir(quantos > 0 && (lugares.Contains(lugar) || (posto.Universal && Itens[lugar] is not null) || posto.Opcoes.Any(r => r.Entra.ContainsKey(lugar))), $"cabe '{lugar}' precisa de um lugar ou ingrediente que exista e de uma quantidade.");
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
            foreach (var (volta, quantos) in receita.Devolve ?? []) Exigir(quantos > 0 && quantos <= Itens[volta].Pilha, $"não cabe '{volta}' que a receita devolve.");
            Exigir(receita.Nasce || lugares.Any(l => TipoPosto.ItemDoLugar(l, receita) == receita.Sai), "não há lugar para o que sai.");
            foreach (var (id, quantos) in receita.Entra)
                Exigir(quantos > 0 && quantos <= lugares.Where(l => TipoPosto.ItemDoLugar(l, receita) == id).Sum(l => posto.QuantoCabe(l, id) is > 0 and var cabe ? cabe : Itens[id].Pilha), $"não cabe '{id}' suficiente para a receita.");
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
