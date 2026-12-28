using System.Text.Json;

namespace Simulacao.Conteudo;

/// <summary>Tipo de item definido por um mod. Cor no formato #rrggbb; Forma escolhe o modelo provisório.</summary>
/// <remarks>Pilha é quantos cabem num lugar do chão; Carga é quantos um Gelmo leva por viagem. Alimento é quanto uma unidade mata da fome, de 0 a 100.</remarks>
public sealed record TipoItem(string Id, string Nome, string Cor, string Forma, int Pilha = 1, int Carga = 1, float Alimento = 0f, Equipamento? Equipamento = null);

/// <summary>Lugar no corpo (nome livre), golpe da arma e frações de dano evitado e de lentidão ao andar. Defesa e lentidão se somam entre peças.</summary>
public sealed record Equipamento(string Lugar, float Golpe = 0f, float Defesa = 0f, float Lentidao = 0f);

public sealed class CatalogoItens
{
    private static readonly JsonSerializerOptions Opcoes = new() { PropertyNameCaseInsensitive = true };

    private readonly Dictionary<string, TipoItem> _tipos = [];

    public IReadOnlyCollection<TipoItem> Todos => _tipos.Values;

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
            if (!_tipos.TryAdd(item.Id, item))
                throw new FormatException($"Item repetido: '{item.Id}'.");
        }
    }
}
