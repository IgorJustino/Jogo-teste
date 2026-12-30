using System.Collections.Generic;
using Godot;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// O que o Gelmo leva nas costas: o shoiko, para pedra, toras, tábuas e barras, e o cesto, para todo o resto. Os arquivos shoiko.glb
/// e cesto.glb são gerados por ferramentas/mochilas.py, no lugar certo em relação ao Gelmo em repouso.
/// </summary>
public static class ModelosCarga
{
    /// <summary>Pouco, médio e cheio.</summary>
    public const int Fases = 3;

    private static readonly (Dictionary<string, Mesh> Malhas, Dictionary<string, Transform3D> Lugares) Shoiko = ModelosArmazem.Abrir("shoiko"), Cesto = ModelosArmazem.Abrir("cesto");
    private static readonly Dictionary<(string Tipo, int Quanto), (ArrayMesh Perto, ArrayMesh Longe)> Prontas = [];

    /// <summary>Onde pousa, no cesto, o item que não tem recheio e aparece com o próprio modelo.</summary>
    public static Transform3D BocaDoCesto { get; } = new(Basis.Identity, Cesto.Lugares["Nivel3"].Origin);

    /// <summary>O item aparece com o modelo dele, deitado na boca do cesto.</summary>
    public static bool PorCima(TipoItem tipo) => tipo.Recheio is null && NoShoiko(tipo.Forma) is null;

    private static (string Peca, int PorCamada)? NoShoiko(string forma) =>
        forma switch { "bloco" => ("Pedra", 1), "tora" => ("Tora", 2), "tabua" => ("Tabua", 2), "barra" => ("Barra", 1), _ => null };

    /// <summary>A mochila com a carga: uma malha para perto e uma, leve, para longe.</summary>
    public static (ArrayMesh Perto, ArrayMesh Longe) Montar(TipoItem tipo, int quantidade)
    {
        var quanto = NoShoiko(tipo.Forma) is not null ? quantidade
            : tipo.Recheio is null ? 0 : Mathf.Clamp((quantidade * Fases + tipo.Carga - 1) / tipo.Carga, 1, Fases);
        if (Prontas.TryGetValue((tipo.Id, quanto), out var pronta)) return pronta;

        var carga = new List<(Mesh, Transform3D)>();
        List<(Mesh, Transform3D)> perto, longe;
        if (NoShoiko(tipo.Forma) is var (peca, porCamada))
        {
            var cabem = 0;
            while (Shoiko.Lugares.ContainsKey($"Lugar{peca}{cabem}")) cabem++;
            quanto = Mathf.Min(quanto, cabem);
            for (var i = 0; i < quanto; i++)
            {
                var lugar = Shoiko.Lugares[$"Lugar{peca}{i}"];
                // Sozinha na camada, a peça fica no meio.
                if (porCamada == 2 && i % 2 == 0 && i == quanto - 1) lugar.Origin = (lugar.Origin + Shoiko.Lugares[$"Lugar{peca}{i + 1}"].Origin) / 2f;
                carga.Add((peca == "Barra" ? ModelosForno.Barra(tipo.Id) : ModelosArmazem.Peca(peca + i % 2), lugar));
            }
            perto = [(Shoiko.Malhas["Shoiko"], Transform3D.Identity), (Shoiko.Malhas[$"Corda{peca}{(quanto + porCamada - 1) / porCamada}"], Transform3D.Identity), .. carga];
            longe = [(Shoiko.Malhas["ShoikoLonge"], Transform3D.Identity), .. carga];
        }
        else
        {
            if (quanto > 0) carga.Add((ModelosRecheio.Cesto(tipo), Cesto.Lugares[$"Nivel{quanto}"]));
            perto = [(Cesto.Malhas["Cesto"], Transform3D.Identity), .. carga];
            longe = [(Cesto.Malhas["CestoLonge"], Transform3D.Identity), .. carga];
        }
        return Prontas[(tipo.Id, quantidade)] = Prontas[(tipo.Id, quanto)] = (ModelosArmazem.Juntar(perto), ModelosArmazem.Juntar(longe));
    }
}
