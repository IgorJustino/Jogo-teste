using System.Text.Json;

namespace Simulacao.Conteudo;

/// <summary>
/// Uma estrela do jogo: um nome e os objetivos que a acendem.
/// </summary>
public sealed record Marco(string Nome, Objetivo[] Objetivos)
{
    private static readonly string[] SemItem = ["gelmos", "invasoes", "equipados", "construir", "viagens"];

    internal static Marco[] Ler(string json, Catalogos catalogos)
    {
        var marcos = JsonSerializer.Deserialize<Marco[]>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        var ids = new HashSet<string>();
        foreach (var marco in marcos)
        {
            if (string.IsNullOrWhiteSpace(marco.Nome) || marco.Objetivos is not { Length: > 0 }) throw new FormatException("Marcos: cada um precisa de nome e de objetivos.");
            foreach (var o in marco.Objetivos)
            {
                if (string.IsNullOrWhiteSpace(o.Id) || !ids.Add(o.Id) || string.IsNullOrWhiteSpace(o.Texto) || o.Icone is null || o.Quanto < 1)
                    throw new FormatException($"Marco '{marco.Nome}': o objetivo '{o.Id}' precisa de id único, texto, icone e quanto positivo.");
                var partes = o.Conta?.Split(':', 2) ?? [];
                var certo = partes.Length == 1 ? SemItem.Contains(o.Conta) : partes.Length == 2 &&
                    (partes[0] == "posto" ? catalogos.Postos.ContainsKey(partes[1]) : partes[0] is "produzir" or "guardar" && catalogos.Itens.Todos.Any(i => i.Id == partes[1]));
                if (!certo) throw new FormatException($"Marco '{marco.Nome}': não sei contar '{o.Conta}'.");
            }
        }
        return marcos;
    }
}

/// <summary>
/// Conta diz o que se mede: "gelmos", "invasoes" vencidas, "equipados", "construir" (peças de pedra), "viagens" de carrinho,
/// "posto:id" prontos, "produzir:item" nos postos ou "guardar:item" na colônia. Icone é o nome do arquivo em interface/icones.
/// </summary>
public sealed record Objetivo(string Id, string Texto, string Icone, string Conta, int Quanto);
