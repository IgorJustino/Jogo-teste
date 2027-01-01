using System.Text.Json;

namespace Simulacao.Conteudo;

/// <summary>Tipo de item definido por um mod. Cor no formato #rrggbb; Forma escolhe o modelo provisório.</summary>
/// <remarks>Pilha é quantos cabem num lugar do chão; Carga é quantos um Gelmo leva por viagem. Alimento é quanto uma unidade mata da fome, de 0 a 100. Flecha é o dano de quem é atirado por um arco; Gruda é por quantos segundos ela deixa o alvo lento. ForaDoArmazem é o que o lugar "*tudo" não aceita. SemFim é a flecha que o arqueiro atira sem gastar quando a aljava está vazia.</remarks>
public sealed record TipoItem(string Id, string Nome, string Cor, string Forma, int Pilha = 1, int Carga = 1, float Alimento = 0f, Equipamento? Equipamento = null, Vira? Vira = null, Recheio? Recheio = null, float Flecha = 0f, float Gruda = 0f, bool ForaDoArmazem = false, bool SemFim = false);

/// <summary>Como o item aparece solto dentro de uma vasilha: a peça do molde e as cores que se misturam nela, no formato #rrggbb.</summary>
/// <remarks>As peças do jogo base são Pedra, Folha, Cristal e Redondo. Caixa: nos postos, o item fica num caixote. Brilho: a peça acende.</remarks>
public sealed record Recheio(string Peca, string[] Cores, bool Caixa = true, bool Brilho = false);

/// <summary>No que um lugar cheio deste item se transforma, nos postos que só guardam.</summary>
public sealed record Vira(string Item, int Quantidade);

/// <summary>Lugar no corpo (nome livre), golpe da arma e frações de dano evitado e de lentidão ao andar. Defesa e lentidão se somam entre peças.</summary>
/// <remarks>Ferramenta: quem a usa continua trabalhando. Qualquer outra peça é de combate, e quem a veste só luta.
/// Ocupa são outros lugares que ela não divide com ninguém, como a mão e o braço de quem usa um arco.
/// Alcance é a quantos blocos o golpe chega: 1 é o vizinho. Critico multiplica o golpe em quem está mais longe que o vizinho.</remarks>
public sealed record Equipamento(string Lugar, float Golpe = 0f, float Defesa = 0f, float Lentidao = 0f, bool Ferramenta = false, Tiro? Tiro = null, string[]? Ocupa = null, int Alcance = 1, float Critico = 1f);

/// <summary>Arma de tiro: alcance em blocos, segundos entre um tiro e outro, quantas vezes o dano da flecha e quantas flechas vão na aljava.</summary>
/// <remarks>Atravessa: até quantos blocos atrás do alvo a flecha ainda acerta mais um, com metade da força.</remarks>
public sealed record Tiro(float Alcance, float Intervalo, float Forca = 1f, int Aljava = 20, float Atravessa = 0f);

public sealed class CatalogoItens
{
    private static readonly JsonSerializerOptions Opcoes = new() { PropertyNameCaseInsensitive = true };

    private readonly Dictionary<string, TipoItem> _tipos = [];

    public IReadOnlyCollection<TipoItem> Todos => _tipos.Values;

    /// <summary>A flecha que nunca acaba, ou nulo se o mod não tem uma: aí o arqueiro só atira o que levar.</summary>
    public string? FlechaSemFim => _tipos.Values.FirstOrDefault(i => i.SemFim && i.Flecha > 0f)?.Id;

    public TipoItem this[string id] =>
        _tipos.TryGetValue(id, out var tipo) ? tipo : throw new KeyNotFoundException($"Item desconhecido: '{id}'.");

    public void CarregarJson(string mod, string json)
    {
        foreach (var item in JsonSerializer.Deserialize<List<TipoItem>>(json, Opcoes) ?? [])
        {
            if (item.Id is null || !item.Id.StartsWith(mod + ":", StringComparison.Ordinal))
                throw new FormatException($"Item '{item.Id}' do mod '{mod}' deve começar com '{mod}:'.");
            if (item.Nome is null || item.Cor is null || item.Forma is null)
                throw new FormatException($"Item '{item.Id}' precisa de nome, cor e forma.");
            if (item.Pilha < 1 || item.Carga < 1)
                throw new FormatException($"Item '{item.Id}': pilha e carga devem ser pelo menos 1.");
            if (item.Equipamento is { } equipamento && (string.IsNullOrWhiteSpace(equipamento.Lugar) ||
                !float.IsFinite(equipamento.Golpe) || equipamento.Golpe < 0f || !float.IsFinite(equipamento.Defesa) || equipamento.Defesa is < 0f or > 1f ||
                !float.IsFinite(equipamento.Lentidao) || equipamento.Lentidao is < 0f or > 1f || item.Pilha != 1 || item.Carga != 1))
                throw new FormatException($"Item '{item.Id}': equipamento precisa de lugar, golpe não negativo, defesa e lentidão de 0 a 1, pilha e carga 1.");
            if (item.Equipamento is { } arma && !(arma.Critico is >= 1f and <= 10f)) throw new FormatException($"Item '{item.Id}': o crítico vai de 1 a 10 vezes o golpe.");
            if (item.Equipamento?.Alcance is < 1 or > 4) throw new FormatException($"Item '{item.Id}': o alcance do golpe vai de 1 a 4 blocos.");
            if (item.Equipamento?.Tiro is { } tiro && !(tiro.Alcance is > 0f and <= 64f && tiro.Intervalo is >= 0.1f and <= 60f && tiro.Forca is > 0f and <= 100f && tiro.Aljava is > 0 and <= 1000 && tiro.Atravessa is >= 0f and <= 16f))
                throw new FormatException($"Item '{item.Id}': tiro precisa de alcance até 64, intervalo de 0,1 a 60, força positiva, aljava de 1 a 1000 e atravessa até 16.");
            if (!float.IsFinite(item.Flecha) || item.Flecha < 0f || item.Gruda is not (>= 0f and <= 60f)) throw new FormatException($"Item '{item.Id}': o dano da flecha não pode ser negativo.");
            if (item.Recheio is { } recheio && (string.IsNullOrWhiteSpace(recheio.Peca) || recheio.Cores is not { Length: >= 1 and <= 5 } || !recheio.Cores.All(EhCor)))
                throw new FormatException($"Item '{item.Id}': recheio precisa de uma peça e de 1 a 5 cores no formato #rrggbb.");
            if (!_tipos.TryAdd(item.Id, item))
                throw new FormatException($"Item repetido: '{item.Id}'.");
        }
    }

    private static bool EhCor(string? cor) => cor is { Length: 7 } && cor[0] == '#' && cor.Skip(1).All(char.IsAsciiHexDigit);
}
