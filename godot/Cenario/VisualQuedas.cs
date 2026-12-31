using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>Desenha os blocos que estão caindo e a poeira de quando batem no chão.</summary>
public partial class VisualQuedas : Node3D
{
    // Num desabamento grande, algumas nuvens bastam para contar a história.
    private const int MaximoDeNuvens = 16;

    private readonly MultiMesh _blocos = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        UseCustomData = true,
        Mesh = new BoxMesh { Size = Vector3.One },
    };

    private readonly StandardMaterial3D _poeira = new()
    {
        AlbedoColor = new Color(0.72f, 0.66f, 0.56f, 0.45f),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    private Colonia _colonia = null!;
    private CatalogoBlocos _catalogo = null!;
    private SphereMesh _grao = null!;
    private Curve _sumico = null!;
    private int _nuvens;

    public void Iniciar(Colonia colonia, CatalogoBlocos catalogo, Texture2DArray texturas)
    {
        (_colonia, _catalogo) = (colonia, catalogo);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/queda.gdshader") };
        material.SetShaderParameter("texturas", texturas);
        // As posições mudam a todo quadro: uma caixa fixa do tamanho do mapa evita recalcular os limites.
        AddChild(new MultiMeshInstance3D { Multimesh = _blocos, MaterialOverride = material, CustomAabb = new Aabb(Vector3.Zero, new Vector3(GeradorTerreno.Lado, GeradorTerreno.Altura, GeradorTerreno.Lado)) });

        _grao = new SphereMesh { Radius = 0.22f, Height = 0.44f, RadialSegments = 6, Rings = 3, Material = _poeira };
        _sumico = new Curve();
        _sumico.AddPoint(new Vector2(0, 0.5f));
        _sumico.AddPoint(new Vector2(0.3f, 1f));
        _sumico.AddPoint(new Vector2(1, 0));
        colonia.BlocoCaiu += LevantarPoeira;
    }

    public override void _ExitTree()
    {
        if (_colonia is not null) _colonia.BlocoCaiu -= LevantarPoeira;
    }

    public void Atualizar(float mistura)
    {
        var quedas = _colonia.Quedas;
        if (_blocos.InstanceCount < quedas.Count) _blocos.InstanceCount = Mathf.Max(quedas.Count, _blocos.InstanceCount * 2);
        for (var i = 0; i < quedas.Count; i++)
        {
            var queda = quedas[i];
            var altura = Mathf.Lerp(queda.AlturaAnterior, queda.Altura, mistura);
            // Uma leve inclinação, diferente em cada bloco, cresce enquanto ele cai.
            var giro = Mathf.Min(queda.Tombo * 0.12f, 0.6f);
            var eixo = new Vector3(Mathf.Sin(queda.Id * 2.4f), 0, Mathf.Cos(queda.Id * 2.4f));
            _blocos.SetInstanceTransform(i, new Transform3D(new Basis(eixo, giro), new Vector3(queda.X + 0.5f, altura + 0.5f, queda.Z + 0.5f)));
            _blocos.SetInstanceCustomData(i, new Color(_catalogo[queda.Bloco].Lado, queda.X % 4, queda.Z % 4));
        }
        _blocos.VisibleInstanceCount = quedas.Count;
    }

    private void LevantarPoeira(System.Numerics.Vector3 lugar)
    {
        if (_nuvens >= MaximoDeNuvens) return;
        _nuvens++;
        var nuvem = new CpuParticles3D
        {
            Mesh = _grao,
            Position = new Vector3(lugar.X, lugar.Y + 0.2f, lugar.Z),
            OneShot = true,
            Explosiveness = 0.95f,
            Amount = 10,
            Lifetime = 0.9,
            Direction = Vector3.Up,
            Spread = 80f,
            InitialVelocityMin = 0.8f,
            InitialVelocityMax = 2.2f,
            Gravity = new Vector3(0, -1.2f, 0),
            ScaleAmountMin = 0.6f,
            ScaleAmountMax = 1.4f,
            ScaleAmountCurve = _sumico,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        nuvem.Finished += () =>
        {
            _nuvens--;
            nuvem.QueueFree();
        };
        AddChild(nuvem);
        nuvem.Emitting = true;
    }
}
