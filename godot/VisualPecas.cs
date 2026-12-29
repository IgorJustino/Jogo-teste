using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>Malhas de uma peça sozinha, para a prévia, as obras marcadas e as rachaduras.</summary>
public static class VisualPecas
{
    private static readonly Dictionary<(string Forma, bool Espelho), ArrayMesh> Modelos = [];

    /// <summary>A origem é o meio da célula da âncora. O brilho da malha vira cor de vértice.</summary>
    public static ArrayMesh Modelo(CatalogoBlocos catalogo, TipoForma forma, bool espelho = false)
    {
        if (Modelos.TryGetValue((forma.Id, espelho), out var pronto)) return pronto;
        var malha = new MalhaPedaco();
        malha.MontarSozinha(catalogo, forma, catalogo.IndiceDe("base:pedra_talhada"), espelho);
        var dados = new Godot.Collections.Array();
        dados.Resize((int)Mesh.ArrayType.Max);
        dados[(int)Mesh.ArrayType.Vertex] = malha.Vertices.Select(VisualColonia.ParaGodot).ToArray();
        dados[(int)Mesh.ArrayType.Normal] = malha.Normais.Select(VisualColonia.ParaGodot).ToArray();
        dados[(int)Mesh.ArrayType.Color] = malha.TexturaEBrilho.Select(t => new Color(t.Y, t.Y, t.Y)).ToArray();
        dados[(int)Mesh.ArrayType.Index] = malha.Indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, dados);
        Modelos.Add((forma.Id, espelho), mesh);
        return mesh;
    }

    /// <summary>Onde pôr o modelo para ele coincidir com a peça no mapa.</summary>
    public static Transform3D Lugar(Peca peca, float escala = 1f) => new(
        new Basis(Vector3.Up, -peca.Rot * Mathf.Pi / 2f).Scaled(Vector3.One * escala),
        VisualColonia.ParaGodot(peca.Ancora.Centro) + Vector3.Up * 0.5f);

    /// <summary>Translúcido, mas com luz e sombra, para dar para ver os degraus.</summary>
    public static StandardMaterial3D Material(Color cor) => new()
    {
        AlbedoColor = cor,
        VertexColorUseAsAlbedo = true,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        EmissionEnabled = true,
        Emission = new Color(cor, 1f) * 0.35f,
    };
}
