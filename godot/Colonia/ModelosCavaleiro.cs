using System.Collections.Generic;
using Godot;

namespace Jogo;

/// <summary>
/// O conjunto do cavaleiro. O arquivo cavaleiro.glb é gerado por ferramentas/cavaleiro.py, preso aos mesmos ossos
/// do Gelmo: vestida, a peça usa o esqueleto dele e acompanha cada movimento.
/// </summary>
public static class ModelosCavaleiro
{
    private static readonly Color CorDaPedra = new("ff9a2e");
    private static readonly Dictionary<string, (Mesh Malha, Skin? Pele, Transform3D Lugar)> Pecas = Carregar();
    private static readonly Dictionary<string, StandardMaterial3D> Materiais = [];
    // Sem ninguém dentro, a pedra do medalhão fica apagada.
    private static readonly StandardMaterial3D PedraApagada = new() { AlbedoColor = CorDaPedra.Darkened(0.55f), Roughness = 0.3f };

    /// <summary>Nome da peça no arquivo, ou nulo se a forma não é do conjunto.</summary>
    public static string? Peca(string forma) => forma switch
    {
        "espada" => "Espada",
        "escudo" => "Escudo",
        "capacete" => "Elmo",
        "armadura" => "Couraca",
        _ => null,
    };

    /// <summary>Uma peça de perto, a versão leve ("Longe") ou a "Pedra", pronta para entrar no esqueleto de um Gelmo.</summary>
    public static MeshInstance3D Vestida(string nome)
    {
        var (malha, pele, _) = Pecas[nome];
        return new MeshInstance3D { Mesh = malha, Skin = pele, Skeleton = "..", MaterialOverride = nome == "Pedra" ? null : Material(nome) };
    }

    /// <summary>A espada não tem osso: vem com o lugar dela na mão, no espaço de repouso do Gelmo.</summary>
    public static (Mesh Malha, Material Material, Transform3D NaMao) Espada()
    {
        var (malha, _, lugar) = Pecas["Espada"];
        return (malha, Material("Espada"), lugar);
    }

    /// <summary>A peça largada no chão: capacete em pé, as outras deitadas, com a origem no pé.</summary>
    public static ArrayMesh Solta(string nome) => Virada(nome, nome switch
        {
            "Elmo" => Basis.Identity,
            // O peito fica para cima.
            "Couraca" => new Basis(Vector3.Right, Mathf.Pi / 2f),
            // No braço, o escudo olha para fora (-X); no chão, para cima.
            "Escudo" => new Basis(Vector3.Forward, Mathf.Pi / 2f),
            _ => new Basis(Vector3.Back, Mathf.Pi / 2f),
        });

    /// <summary>A peça sem ninguém dentro, girada, com a origem no pé.</summary>
    public static ArrayMesh Virada(string nome, Basis giro)
    {
        var malha = Pecas[nome].Malha;
        // A caixa pronta da malha tem folga para as animações, e a peça ficaria flutuando.
        var (menor, maior) = (Vector3.Inf, -Vector3.Inf);
        foreach (var ponto in malha.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
            (menor, maior) = (menor.Min(giro * ponto), maior.Max(giro * ponto));
        var centro = ((menor + maior) / 2f) with { Y = menor.Y };
        var solta = new ArrayMesh();
        Juntar(solta, malha, giro, centro, Material(nome));
        if (nome == "Couraca") Juntar(solta, Pecas["Pedra"].Malha, giro, centro, PedraApagada);
        return solta;
    }

    private static void Juntar(ArrayMesh solta, Mesh malha, Basis giro, Vector3 centro, Material material)
    {
        var dados = malha.SurfaceGetArrays(0);
        var vertices = dados[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normais = dados[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var tangentes = dados[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
        for (var i = 0; i < vertices.Length; i++)
        {
            vertices[i] = giro * vertices[i] - centro;
            normais[i] = giro * normais[i];
            if (tangentes.Length == 0) continue;
            var t = giro * new Vector3(tangentes[i * 4], tangentes[i * 4 + 1], tangentes[i * 4 + 2]);
            (tangentes[i * 4], tangentes[i * 4 + 1], tangentes[i * 4 + 2]) = (t.X, t.Y, t.Z);
        }
        dados[(int)Mesh.ArrayType.Vertex] = vertices;
        dados[(int)Mesh.ArrayType.Normal] = normais;
        if (tangentes.Length > 0) dados[(int)Mesh.ArrayType.Tangent] = tangentes;
        dados[(int)Mesh.ArrayType.Bones] = default;
        dados[(int)Mesh.ArrayType.Weights] = default;
        solta.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, dados);
        solta.SurfaceSetMaterial(solta.GetSurfaceCount() - 1, material);
    }

    private static Dictionary<string, (Mesh, Skin?, Transform3D)> Carregar()
    {
        var modelo = GD.Load<PackedScene>("res://modelos/cavaleiro.glb").Instantiate();
        var pecas = new Dictionary<string, (Mesh, Skin?, Transform3D)>();
        foreach (var no in modelo.FindChildren("*", "MeshInstance3D", true, false))
            if (no is MeshInstance3D m) pecas.Add(m.Name, (m.Mesh, m.Skin, m.Transform));
        modelo.Free();
        return pecas;
    }

    private static StandardMaterial3D Material(string nome)
    {
        nome = nome.Replace("Longe", "");
        if (Materiais.TryGetValue(nome, out var material)) return material;
        var importado = (BaseMaterial3D)Pecas[nome].Malha.SurfaceGetMaterial(0);
        return Materiais[nome] = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 0.62f,
            Metallic = 0.15f,
            // O elmo e a couraça são cascas: por dentro também se vê.
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoTexture = importado.AlbedoTexture,
            NormalEnabled = true,
            NormalTexture = importado.NormalTexture,
        };
    }
}
