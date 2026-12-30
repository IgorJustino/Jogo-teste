using System.Collections.Generic;
using Godot;

namespace Jogo;

/// <summary>
/// Arco, aljava e flecha. O arquivo arqueiro.glb é gerado por ferramentas/arqueiro.py: o arco e a aljava vêm no lugar
/// deles em relação ao Gelmo em repouso. A corda não vem no arquivo, porque é a mão que a estica.
/// </summary>
public static class ModelosArqueiro
{
    /// <summary>Do espaço do Gelmo para o do mundo (ESCALA, em gelmo.py).</summary>
    public const float Escala = 1.7f / 1.47f;
    /// <summary>Para onde o arco aponta na animação "atirar", à esquerda da frente do Gelmo (MIRA, em gelmo.py).</summary>
    public static readonly float Mira = Mathf.Atan2(0.985f, 0.17f);

    // No arco, Y vai ao longo dele e -Z é para onde ele aponta.
    private static readonly Vector3 Ponta = new(0f, 0.485f, 0.122f);
    private static readonly (Dictionary<string, Mesh> Malhas, Dictionary<string, Transform3D> Lugares) Arquivo = ModelosArmazem.Abrir("arqueiro");
    public static readonly Mesh Fio = new CylinderMesh
    {
        TopRadius = 0.006f, BottomRadius = 0.006f, Height = 1f, RadialSegments = 5, Rings = 1, CapTop = false, CapBottom = false,
        Material = new StandardMaterial3D { AlbedoColor = new Color("e8e2d2"), Roughness = 0.9f },
    };

    public static Mesh Flecha => Arquivo.Malhas["Flecha"];
    public static (Mesh Malha, Transform3D Lugar) Peca(string nome) => (Arquivo.Malhas[nome], Arquivo.Lugares[nome]);

    /// <summary>O arco com a corda, deitado ao longo de X, com a origem no chão.</summary>
    public static ArrayMesh Solto { get; } = Montar(new Transform3D(new Basis(Vector3.Down, Vector3.Right, Vector3.Back).Scaled(Vector3.One * Escala), new Vector3(0f, 0.04f, -0.06f)));

    /// <summary>O arco com a corda, em pé e de perfil, com a origem no punho.</summary>
    public static ArrayMesh EmPe { get; } = Montar(new Transform3D(new Basis(Vector3.Up, -Mathf.Pi / 2f).Scaled(Vector3.One * Escala), Vector3.Zero));

    /// <summary>O arco com a corda e o lugar dele nas costas, ao lado da aljava, no espaço do Gelmo em repouso.</summary>
    public static ArrayMesh Guardado { get; } = Montar(Transform3D.Identity);
    public static Transform3D NasCostas { get; } = new(new Basis(Vector3.Back, 0.3f) * new Basis(Vector3.Up, Mathf.Pi / 2f), new Vector3(-0.17f, 0.66f, 0.345f));

    private static ArrayMesh Montar(Transform3D lugar) => ModelosArmazem.Juntar(
        [(Arquivo.Malhas["Arco"], lugar), (Fio, lugar * Corda(1f, Vector3.Back * Ponta.Z)), (Fio, lugar * Corda(-1f, Vector3.Back * Ponta.Z))]);

    /// <summary>Metade da corda, da ponta de cima (1) ou de baixo (-1) até onde ela é puxada.</summary>
    public static Transform3D Corda(float lado, Vector3 ate)
    {
        var de = Ponta with { Y = Ponta.Y * lado };
        var linha = ate - de;
        var giro = new Basis(new Quaternion(Vector3.Up, linha.Normalized()));
        return new Transform3D(giro * Basis.FromScale(new Vector3(1f, linha.Length(), 1f)), (de + ate) / 2f);
    }

    /// <summary>Flechas deitadas lado a lado, ao longo de X: uma no desenho para cada cinco do monte.</summary>
    public static ArrayMesh Feixe(int quantas)
    {
        var partes = new List<(Mesh, Transform3D)>();
        for (var i = 0; i < quantas; i++)
        {
            var (fila, camada) = (i % 5, i / 5);
            var giro = new Basis(Vector3.Up, -Mathf.Pi / 2f + 0.05f * ((i * 7 % 5) - 2)).Scaled(Vector3.One * Escala);
            partes.Add((Flecha, new Transform3D(giro, new Vector3(-0.38f + 0.02f * (i * 3 % 4), 0.045f + 0.06f * camada, (fila - 2) * 0.085f))));
        }
        return ModelosArmazem.Juntar(partes);
    }
}

/// <summary>O arco nas costas ou, no tiro, na mão esquerda, com a corda que a outra mão puxa, a flecha encaixada e a aljava nas costas.</summary>
public sealed class ArcoNaMao
{
    // Momentos da animação "atirar", em gelmo.py: a mão sai da aljava com a flecha e depois a encaixa.
    private const float Pegou = 0.29f, Encaixou = 0.49f;

    private readonly Skeleton3D _esqueleto;
    private readonly int _esquerda, _direita;
    private readonly Transform3D _doArco;
    private readonly Vector3 _palma;
    private readonly MeshInstance3D _cima = Peca(ModelosArqueiro.Fio), _baixo = Peca(ModelosArqueiro.Fio), _flecha = Peca(ModelosArqueiro.Flecha);
    private readonly MeshInstance3D _naAljava, _guardado;

    public Node3D[] Partes { get; }
    public MeshInstance3D Arco { get; }

    public ArcoNaMao(Skeleton3D esqueleto, System.Func<string, Mesh, Transform3D, MeshInstance3D> prender)
    {
        _esqueleto = esqueleto;
        (_esquerda, _direita) = (esqueleto.FindBone("mao_e"), esqueleto.FindBone("mao_d"));
        var (arco, lugar) = ModelosArqueiro.Peca("Arco");
        _doArco = esqueleto.GetBoneGlobalRest(_esquerda).AffineInverse() * lugar;
        // A espada vem do arquivo com a origem bem na palma da mão direita.
        _palma = esqueleto.GetBoneGlobalRest(_direita).AffineInverse() * ModelosCavaleiro.Espada().NaMao.Origin;
        Arco = prender("mao_e", arco, lugar);
        foreach (var no in (Node3D[])[_cima, _baixo, _flecha]) Arco.AddChild(no);
        var (aljava, costas) = ModelosArqueiro.Peca("Aljava");
        var (flechas, dentro) = ModelosArqueiro.Peca("AljavaFlechas");
        var corpo = prender("peito", aljava, costas);
        _naAljava = prender("peito", flechas, dentro);
        _guardado = prender("peito", ModelosArqueiro.Guardado, ModelosArqueiro.NasCostas);
        Partes = [Arco.GetParent<Node3D>(), corpo.GetParent<Node3D>(), _naAljava.GetParent<Node3D>(), _guardado.GetParent<Node3D>()];
        Atualizar(null, 0);
    }

    /// <summary>Momento: em que ponto do tiro ele está, de 0 a 1, ou nulo se não atira.</summary>
    public void Atualizar(float? momento, int flechas)
    {
        _naAljava.Visible = flechas > 0;
        _flecha.Visible = momento >= Pegou;
        (Arco.Visible, _guardado.Visible) = (momento is not null, momento is null);
        if (momento is null) return;
        // Tudo no espaço do arco, onde a flecha vai para -Z.
        var mao = (_esqueleto.GetBoneGlobalPose(_esquerda) * _doArco).AffineInverse() * (_esqueleto.GetBoneGlobalPose(_direita) * _palma);
        var puxa = momento >= Encaixou ? new Vector3(0f, 0f, Mathf.Max(mao.Z, 0.122f)) : new Vector3(0f, 0f, 0.122f);
        _cima.Transform = ModelosArqueiro.Corda(1f, puxa);
        _baixo.Transform = ModelosArqueiro.Corda(-1f, puxa);
        if (!_flecha.Visible) return;
        var onde = momento >= Encaixou ? puxa : mao;
        // Passa rente ao punho, por cima da mão.
        var rumo = new Vector3(0.03f, 0.05f, 0f) - onde;
        _flecha.Transform = new Transform3D(Basis.LookingAt(rumo, Mathf.Abs(rumo.Normalized().Y) > 0.95f ? Vector3.Right : Vector3.Up), onde);
    }

    private static MeshInstance3D Peca(Mesh malha) => new() { Mesh = malha, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
}
