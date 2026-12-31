using System.Collections.Generic;
using Godot;

namespace Jogo;

/// <summary>
/// Armas, escudos, capacetes e armaduras dos soldados. Os arquivos soldados.glb e soldados_animacoes.glb são gerados por
/// ferramentas/soldados.py, com os mesmos ossos do Gelmo: vestida, a peça usa o esqueleto dele e acompanha cada movimento.
/// O nome de cada peça no arquivo é a forma do item.
/// </summary>
public static class ModelosSoldado
{
    /// <summary>Osso do escudo, filho do antebraço: ele fica em pé, dobre o braço como dobrar. Só existe aqui.</summary>
    public const string OssoDoEscudo = "osso_escudo";

    private static readonly Color CorDaPedra = new("ff9a2e");
    private static readonly Dictionary<string, (Mesh Malha, Skin? Pele, Transform3D Lugar)> Pecas = Carregar();
    private static readonly Dictionary<string, StandardMaterial3D> Materiais = [];
    // Sem ninguém dentro, a pedra do peito fica apagada.
    private static readonly StandardMaterial3D PedraApagada = new() { AlbedoColor = CorDaPedra.Darkened(0.55f), Roughness = 0.3f };
    // O âmbar do ferro com bronze aparece de dia e acende à noite.
    private static readonly StandardMaterial3D Ambar = new() { AlbedoColor = new Color("ff8a1a"), Roughness = 0.25f, EmissionEnabled = true, Emission = new Color("ff7a10"), EmissionEnergyMultiplier = 0.55f };

    public static bool Tem(string forma) => Pecas.ContainsKey(forma);

    public static bool Espada(string forma) => forma.StartsWith("espada");
    public static bool Lanca(string forma) => forma.StartsWith("lanca");
    public static bool Escudo(string forma) => forma.StartsWith("escudo");

    /// <summary>Uma peça de perto ou a versão leve ("_longe"), pronta para entrar no esqueleto de um Gelmo. A pedra do peito usa o material dele.</summary>
    public static MeshInstance3D Vestida(string nome, Material? pedra = null)
    {
        var (malha, pele, _) = Pecas[nome];
        var peca = new MeshInstance3D { Mesh = malha, Skin = pele, Skeleton = ".." };
        for (var i = 0; i < malha.GetSurfaceCount(); i++) peca.SetSurfaceOverrideMaterial(i, Material(nome, i, pedra));
        return peca;
    }

    /// <summary>A arma não tem osso: vem com o lugar dela na mão, no espaço de repouso do Gelmo. O cabo vai ao longo de Y.</summary>
    public static (ArrayMesh Malha, Transform3D NaMao) Arma(string nome)
    {
        if (!Armas.TryGetValue(nome, out var malha)) Armas[nome] = malha = Girada(nome, Basis.Identity, Vector3.Zero);
        return (malha, Pecas[nome].Lugar);
    }
    private static readonly Dictionary<string, ArrayMesh> Armas = [];

    /// <summary>Onde a mão direita segura uma arma, no espaço de repouso do Gelmo.</summary>
    public static Vector3 Palma => Pecas["espada"].Lugar.Origin;

    /// <summary>A peça largada no chão: capacete em pé, as outras deitadas, com a origem no pé.</summary>
    public static ArrayMesh Solta(string nome) => Virada(nome,
        nome.StartsWith("capacete") ? Basis.Identity
        // O peito fica para cima.
        : nome.StartsWith("armadura") ? new Basis(Vector3.Right, Mathf.Pi / 2f)
        // No braço, o escudo olha para fora (-X); no chão, para cima.
        : Escudo(nome) ? new Basis(Vector3.Forward, Mathf.Pi / 2f)
        : new Basis(Vector3.Back, Mathf.Pi / 2f));

    /// <summary>A peça sem ninguém dentro, girada, com a origem no pé.</summary>
    public static ArrayMesh Virada(string nome, Basis giro)
    {
        var malha = Pecas[nome].Malha;
        // A caixa pronta da malha tem folga para as animações, e a peça ficaria flutuando.
        var (menor, maior) = (Vector3.Inf, -Vector3.Inf);
        foreach (var ponto in malha.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array())
            (menor, maior) = (menor.Min(giro * ponto), maior.Max(giro * ponto));
        return Girada(nome, giro, ((menor + maior) / 2f) with { Y = menor.Y });
    }

    private static ArrayMesh Girada(string nome, Basis giro, Vector3 centro)
    {
        var malha = Pecas[nome].Malha;
        var solta = new ArrayMesh();
        for (var superficie = 0; superficie < malha.GetSurfaceCount(); superficie++)
        {
            var dados = malha.SurfaceGetArrays(superficie);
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
            solta.SurfaceSetMaterial(superficie, Material(nome, superficie, nome.StartsWith("armadura") ? PedraApagada : null));
        }
        return solta;
    }

    private static Dictionary<string, (Mesh, Skin?, Transform3D)> Carregar()
    {
        var modelo = GD.Load<PackedScene>("res://modelos/soldados.glb").Instantiate();
        var pecas = new Dictionary<string, (Mesh, Skin?, Transform3D)>();
        foreach (var no in modelo.FindChildren("*", "MeshInstance3D", true, false))
            if (no is MeshInstance3D m) pecas.Add(m.Name, (m.Mesh, m.Skin, m.Transform));
        modelo.Free();
        return pecas;
    }

    private static Material Material(string nome, int superficie, Material? pedra)
    {
        var importado = (BaseMaterial3D)Pecas[nome].Malha.SurfaceGetMaterial(superficie);
        if (importado.ResourceName == "Ambar") return pedra ?? Ambar;
        nome = nome.Replace("_longe", "");
        if (Materiais.TryGetValue(nome, out var material)) return material;
        // Linho e malha são foscos; chapa e lâmina brilham um pouco.
        var fosco = nome is "armadura_gibao" or "armadura_cobre" or "escudo_cobre";
        return Materiais[nome] = new StandardMaterial3D
        {
            Roughness = fosco ? 0.7f : 0.48f,
            Metallic = fosco ? 0.05f : 0.25f,
            // Elmo e armadura são cascas: por dentro também se vê.
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoTexture = importado.AlbedoTexture,
            NormalEnabled = true,
            NormalTexture = importado.NormalTexture,
        };
    }

    private static (AnimationLibrary Movimentos, Transform3D Escudo)? _animacoes;

    /// <summary>Junta os movimentos dos soldados aos do Gelmo e cria no esqueleto o osso do escudo.</summary>
    public static int Ensinar(AnimationPlayer animacao, Skeleton3D esqueleto)
    {
        if (_animacoes is null)
        {
            var modelo = GD.Load<PackedScene>("res://modelos/soldados_animacoes.glb").Instantiate();
            var origem = (Skeleton3D)modelo.FindChild("Skeleton3D", true, false);
            _animacoes = (((AnimationPlayer)modelo.FindChild("AnimationPlayer", true, false)).GetAnimationLibrary(""), origem.GetBoneRest(origem.FindBone(OssoDoEscudo)));
            modelo.Free();
        }
        var (movimentos, repouso) = _animacoes.Value;
        // A biblioteca do Gelmo é uma só para todos eles.
        var dele = animacao.GetAnimationLibrary("");
        foreach (var nome in movimentos.GetAnimationList())
            if (!dele.HasAnimation(nome)) dele.AddAnimation(nome, movimentos.GetAnimation(nome));
        var osso = esqueleto.AddBone(OssoDoEscudo);
        esqueleto.SetBoneParent(osso, esqueleto.FindBone("antebraco_e"));
        esqueleto.SetBoneRest(osso, repouso);
        esqueleto.ResetBonePose(osso);
        return osso;
    }
}
