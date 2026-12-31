using System.Collections.Generic;
using Godot;

namespace Jogo;

/// <summary>
/// Arco, besta, aljava e flechas. O arquivo arqueiro.glb é gerado por ferramentas/arqueiro.py: as armas e a aljava vêm no lugar
/// delas em relação ao Gelmo em repouso. A corda não vem no arquivo, porque é a mão que a estica.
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

    /// <summary>Para onde a besta aponta na animação "besta" (MIRA_DA_BESTA, em gelmo.py).</summary>
    public static readonly float MiraDaBesta = Mathf.Atan2(0.8f, 0.6f);
    // Na besta, -Z é para onde ela aponta e Y é o lado da corda.
    private static readonly Vector3 PontaDaBesta = new(0.385f, 0.03f, -0.187f);
    public static readonly Vector3 CordaSolta = new(0f, 0.064f, -0.2f), CordaArmada = new(0f, 0.076f, -0.03f);

    /// <summary>A flecha deste tipo; um mod que não traz a dele usa a de pedra.</summary>
    public static Mesh Flecha(string? tipo) => tipo == "base:flecha_mel" ? DeMel : Arquivo.Malhas[tipo switch { "base:flecha_cobre" => "FlechaCobre", "base:flecha_ferro" => "FlechaFerro", "base:flecha_liga" => "FlechaLiga", _ => "Flecha" }];
    /// <summary>A de pedra com um torrão de mel atrás da ponta.</summary>
    private static readonly ArrayMesh DeMel = ModelosArmazem.Juntar([(Arquivo.Malhas["Flecha"], Transform3D.Identity), (ModelosJardim.MelDaFlecha, Transform3D.Identity)]);
    public static (Mesh Malha, Transform3D Lugar) Peca(string nome) => (Arquivo.Malhas[nome], Arquivo.Lugares[nome]);

    /// <summary>O arco com a corda, deitado ao longo de X, com a origem no chão.</summary>
    public static ArrayMesh Solto { get; } = Montar(new Transform3D(new Basis(Vector3.Down, Vector3.Right, Vector3.Back).Scaled(Vector3.One * Escala), new Vector3(0f, 0.04f, -0.06f)));

    /// <summary>O arco com a corda, em pé e de perfil, com a origem no punho.</summary>
    public static ArrayMesh EmPe { get; } = Montar(new Transform3D(new Basis(Vector3.Up, -Mathf.Pi / 2f).Scaled(Vector3.One * Escala), Vector3.Zero));

    /// <summary>O arco com a corda e o lugar dele nas costas, ao lado da aljava, no espaço do Gelmo em repouso.</summary>
    public static ArrayMesh Guardado { get; } = Montar(Transform3D.Identity);
    public static Transform3D NasCostas { get; } = new(new Basis(Vector3.Back, 0.3f) * new Basis(Vector3.Up, Mathf.Pi / 2f), new Vector3(-0.17f, 0.66f, 0.345f));

    /// <summary>A besta deitada ao longo de X, com a origem no chão; em pé, de frente, com a origem na pega; e o lugar dela nas costas.</summary>
    public static ArrayMesh BestaSolta { get; } = MontarBesta(new Transform3D(new Basis(Vector3.Back, Vector3.Up, Vector3.Left).Scaled(Vector3.One * Escala), new Vector3(-0.15f, 0.1f, 0f)));
    public static ArrayMesh BestaEmPe { get; } = MontarBesta(new Transform3D(DePe.Scaled(Vector3.One * Escala), Vector3.Zero));
    public static ArrayMesh BestaGuardada { get; } = MontarBesta(Transform3D.Identity);
    public static Transform3D BestaNasCostas { get; } = new(new Basis(Vector3.Back, 0.45f) * DePe, new Vector3(-0.08f, 0.55f, 0.43f));
    private static Basis DePe => new(Vector3.Right, Vector3.Back, Vector3.Down);

    private static ArrayMesh MontarBesta(Transform3D lugar) => ModelosArmazem.Juntar(
        [(Arquivo.Malhas["Besta"], lugar), (Fio, lugar * CordaDaBesta(1f, CordaSolta)), (Fio, lugar * CordaDaBesta(-1f, CordaSolta))]);

    /// <summary>Metade da corda da besta, da ponta de um lado até onde ela está presa.</summary>
    public static Transform3D CordaDaBesta(float lado, Vector3 ate) => Linha(PontaDaBesta with { X = PontaDaBesta.X * lado }, ate, 1.7f);

    private static ArrayMesh Montar(Transform3D lugar) => ModelosArmazem.Juntar(
        [(Arquivo.Malhas["Arco"], lugar), (Fio, lugar * Corda(1f, Vector3.Back * Ponta.Z)), (Fio, lugar * Corda(-1f, Vector3.Back * Ponta.Z))]);

    /// <summary>Metade da corda, da ponta de cima (1) ou de baixo (-1) até onde ela é puxada.</summary>
    public static Transform3D Corda(float lado, Vector3 ate) => Linha(Ponta with { Y = Ponta.Y * lado }, ate);

    private static Transform3D Linha(Vector3 de, Vector3 ate, float grossura = 1f)
    {
        var linha = ate - de;
        var giro = new Basis(new Quaternion(Vector3.Up, linha.Normalized()));
        return new Transform3D(giro * Basis.FromScale(new Vector3(grossura, linha.Length(), grossura)), (de + ate) / 2f);
    }

    /// <summary>Flechas deitadas lado a lado, ao longo de X: uma no desenho para cada cinco do monte.</summary>
    public static ArrayMesh Feixe(string tipo, int quantas)
    {
        var partes = new List<(Mesh, Transform3D)>();
        for (var i = 0; i < quantas; i++)
        {
            var (fila, camada) = (i % 5, i / 5);
            var giro = new Basis(Vector3.Up, -Mathf.Pi / 2f + 0.05f * ((i * 7 % 5) - 2)).Scaled(Vector3.One * Escala);
            var lugar = new Transform3D(giro, new Vector3(-0.38f + 0.02f * (i * 3 % 4), 0.045f + 0.06f * camada, (fila - 2) * 0.085f));
            partes.Add((Flecha(tipo), lugar));
        }
        return ModelosArmazem.Juntar(partes);
    }
}

/// <summary>Uma arma de tiro no Gelmo: nas costas ou, enquanto ele atira, na mão.</summary>
public interface IArmaDeTiro
{
    Node3D[] Partes { get; }
    MeshInstance3D Arma { get; }
    /// <summary>A animação de um tiro inteiro, que começa quando a flecha parte.</summary>
    string Animacao { get; }
    /// <summary>Para onde ela aponta nessa animação, à esquerda da frente do Gelmo.</summary>
    float Mira { get; }

    /// <summary>Momento: em que ponto do tiro ele está, de 0 a 1, ou nulo se não atira.</summary>
    void Atualizar(float? momento, int flechas, string? tipo);
}

/// <summary>A besta: a mão esquerda segura o braço de ferro, e a direita arma a corda pela alavanca e põe a flecha no trilho.</summary>
public sealed class BestaNaMao : IArmaDeTiro
{
    // Momentos da animação "besta", em gelmo.py: a mão começa e acaba de armar, sai das costas com a flecha e a põe no trilho.
    private const float Alavanca = 0.12f, Armada = 0.42f, Pegou = 0.56f, NoTrilho = 0.72f;

    private readonly Skeleton3D _esqueleto;
    private readonly int _esquerda, _direita;
    private readonly Transform3D _daBesta;
    private readonly Vector3 _palma;
    private readonly MeshInstance3D _umLado = ArcoNaMao.Peca(ModelosArqueiro.Fio), _outroLado = ArcoNaMao.Peca(ModelosArqueiro.Fio), _flecha = ArcoNaMao.Peca(null);
    private readonly MeshInstance3D _naAljava, _guardada;

    public Node3D[] Partes { get; }
    public MeshInstance3D Arma { get; }
    public string Animacao => "besta";
    public float Mira => ModelosArqueiro.MiraDaBesta;

    public BestaNaMao(Skeleton3D esqueleto, System.Func<string, Mesh, Transform3D, MeshInstance3D> prender)
    {
        _esqueleto = esqueleto;
        (_esquerda, _direita) = (esqueleto.FindBone("mao_e"), esqueleto.FindBone("mao_d"));
        var (besta, lugar) = ModelosArqueiro.Peca("Besta");
        _daBesta = esqueleto.GetBoneGlobalRest(_esquerda).AffineInverse() * lugar;
        _palma = esqueleto.GetBoneGlobalRest(_direita).AffineInverse() * ModelosCavaleiro.Espada().NaMao.Origin;
        Arma = prender("mao_e", besta, lugar);
        foreach (var no in (Node3D[])[_umLado, _outroLado, _flecha]) Arma.AddChild(no);
        (var aljava, _naAljava) = ArcoNaMao.Aljava(prender);
        _guardada = prender("peito", ModelosArqueiro.BestaGuardada, ModelosArqueiro.BestaNasCostas);
        Partes = [Arma.GetParent<Node3D>(), aljava.GetParent<Node3D>(), _naAljava.GetParent<Node3D>(), _guardada.GetParent<Node3D>()];
        Atualizar(null, 0, null);
    }

    public void Atualizar(float? momento, int flechas, string? tipo)
    {
        _naAljava.Visible = flechas > 0;
        (Arma.Visible, _guardada.Visible) = (momento is not null, momento is null);
        if (momento is not { } agora) return;
        // A cada puxão da alavanca a corda recua metade do caminho.
        const float meio = (Alavanca + Armada) / 2f;
        var puxada = 0.5f * Mathf.SmoothStep(Alavanca, meio - 0.04f, agora) + 0.5f * Mathf.SmoothStep(meio, Armada - 0.04f, agora);
        var corda = ModelosArqueiro.CordaSolta.Lerp(ModelosArqueiro.CordaArmada, puxada);
        _umLado.Transform = ModelosArqueiro.CordaDaBesta(1f, corda);
        _outroLado.Transform = ModelosArqueiro.CordaDaBesta(-1f, corda);
        _flecha.Visible = agora >= Pegou && flechas > 0;
        if (!_flecha.Visible) return;
        _flecha.Mesh = ModelosArqueiro.Flecha(tipo);
        var mao = (_esqueleto.GetBoneGlobalPose(_esquerda) * _daBesta).AffineInverse() * (_esqueleto.GetBoneGlobalPose(_direita) * _palma);
        // Da mão para o trilho, à frente da noz, sempre apontada para onde vai.
        var trilho = ModelosArqueiro.CordaArmada with { Y = 0.073f };
        _flecha.Transform = new Transform3D(Basis.Identity, mao.Lerp(trilho, Mathf.SmoothStep(NoTrilho - 0.05f, NoTrilho, agora)));
    }
}

/// <summary>O arco nas costas ou, no tiro, na mão esquerda, com a corda que a outra mão puxa, a flecha encaixada e a aljava nas costas.</summary>
public sealed class ArcoNaMao : IArmaDeTiro
{
    // Momentos da animação "atirar", em gelmo.py: a mão sai da aljava com a flecha e depois a encaixa.
    private const float Pegou = 0.29f, Encaixou = 0.49f;

    private readonly Skeleton3D _esqueleto;
    private readonly int _esquerda, _direita;
    private readonly Transform3D _doArco;
    private readonly Vector3 _palma;
    private readonly MeshInstance3D _cima = Peca(ModelosArqueiro.Fio), _baixo = Peca(ModelosArqueiro.Fio), _flecha = Peca(null);
    private readonly MeshInstance3D _naAljava, _guardado;

    public Node3D[] Partes { get; }
    public MeshInstance3D Arma { get; }
    public string Animacao => "atirar";
    public float Mira => ModelosArqueiro.Mira;

    public ArcoNaMao(Skeleton3D esqueleto, System.Func<string, Mesh, Transform3D, MeshInstance3D> prender)
    {
        _esqueleto = esqueleto;
        (_esquerda, _direita) = (esqueleto.FindBone("mao_e"), esqueleto.FindBone("mao_d"));
        var (arco, lugar) = ModelosArqueiro.Peca("Arco");
        _doArco = esqueleto.GetBoneGlobalRest(_esquerda).AffineInverse() * lugar;
        // A espada vem do arquivo com a origem bem na palma da mão direita.
        _palma = esqueleto.GetBoneGlobalRest(_direita).AffineInverse() * ModelosCavaleiro.Espada().NaMao.Origin;
        Arma = prender("mao_e", arco, lugar);
        foreach (var no in (Node3D[])[_cima, _baixo, _flecha]) Arma.AddChild(no);
        (var corpo, _naAljava) = Aljava(prender);
        _guardado = prender("peito", ModelosArqueiro.Guardado, ModelosArqueiro.NasCostas);
        Partes = [Arma.GetParent<Node3D>(), corpo.GetParent<Node3D>(), _naAljava.GetParent<Node3D>(), _guardado.GetParent<Node3D>()];
        Atualizar(null, 0, null);
    }

    /// <summary>A aljava nas costas e as flechas dentro dela.</summary>
    internal static (MeshInstance3D Corpo, MeshInstance3D Flechas) Aljava(System.Func<string, Mesh, Transform3D, MeshInstance3D> prender)
    {
        var (aljava, costas) = ModelosArqueiro.Peca("Aljava");
        var (flechas, dentro) = ModelosArqueiro.Peca("AljavaFlechas");
        return (prender("peito", aljava, costas), prender("peito", flechas, dentro));
    }

    public void Atualizar(float? momento, int flechas, string? tipo)
    {
        _naAljava.Visible = flechas > 0;
        _flecha.Visible = momento >= Pegou;
        (Arma.Visible, _guardado.Visible) = (momento is not null, momento is null);
        if (momento is null) return;
        // Tudo no espaço do arco, onde a flecha vai para -Z.
        var mao = (_esqueleto.GetBoneGlobalPose(_esquerda) * _doArco).AffineInverse() * (_esqueleto.GetBoneGlobalPose(_direita) * _palma);
        var puxa = momento >= Encaixou ? new Vector3(0f, 0f, Mathf.Max(mao.Z, 0.122f)) : new Vector3(0f, 0f, 0.122f);
        _cima.Transform = ModelosArqueiro.Corda(1f, puxa);
        _baixo.Transform = ModelosArqueiro.Corda(-1f, puxa);
        if (!_flecha.Visible) return;
        _flecha.Mesh = ModelosArqueiro.Flecha(tipo);
        var onde = momento >= Encaixou ? puxa : mao;
        // Passa rente ao punho, por cima da mão.
        var rumo = new Vector3(0.03f, 0.05f, 0f) - onde;
        _flecha.Transform = new Transform3D(Basis.LookingAt(rumo, Mathf.Abs(rumo.Normalized().Y) > 0.95f ? Vector3.Right : Vector3.Up), onde);
    }

    internal static MeshInstance3D Peca(Mesh? malha) => new() { Mesh = malha, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
}
