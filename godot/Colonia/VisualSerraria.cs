using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>A tora no cavalete: a parte aberta cresce e a inteira encolhe conforme o trabalho anda.</summary>
public partial class VisualSerraria : Node3D
{
    // As mesmas medidas da pose em ferramentas/gelmo.py e do cavalete em ferramentas/madeira.py, em blocos.
    private const float CorteX = 0.22f, CorteZ = -0.66f, Eixo = 0.56f, Raio = 0.225f;
    private static readonly Basis AoComprido = new(Vector3.Up, -Mathf.Pi / 2f);

    private readonly MeshInstance3D _inteira = new() { Mesh = ModelosArmazem.Tora, Visible = false };
    private readonly MeshInstance3D _aberta = new() { Mesh = ModelosArmazem.ToraSerrada, Visible = false };
    private readonly CpuParticles3D _po = new()
    {
        Emitting = false, Amount = 14, Lifetime = 0.55, Position = new Vector3(CorteX, Eixo - 0.12f, CorteZ + 0.02f),
        EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.02f, 0.1f, 0.02f),
        Direction = new Vector3(0, 0.2f, 1f), Spread = 35f, InitialVelocityMin = 0.2f, InitialVelocityMax = 0.7f, Gravity = new Vector3(0, -5f, 0),
        Mesh = new BoxMesh { Size = Vector3.One * 0.022f },
        MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("e3c088"), Roughness = 1f },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    // Na serraria nova o cavalete é comprido e leva a tora quase inteira.
    private readonly float _comprida;

    /// <summary>Quem está serrando agora; o visual da colônia preenche a cada quadro.</summary>
    public Gelmo? Quem { get; set; }

    public VisualSerraria(Posto posto)
    {
        _comprida = posto.Tipo.Antigo ? 0.9f : 1.6f;
        var lugar = posto.LugarDoTrabalhador!.Value;
        var (x, z) = posto.NoDesenho(lugar);
        Position = new Vector3(x + 0.5f, 0, z + 0.5f);
        AddChild(_inteira);
        AddChild(_aberta);
        AddChild(_po);
    }

    public void Atualizar(Posto posto)
    {
        _inteira.Visible = _aberta.Visible = _po.Emitting = Quem is not null;
        if (Quem is null) return;
        // Nunca chega a zero nem ao fim: uma malha de comprimento zero não tem normais.
        var andou = Mathf.Clamp(Quem.Trabalho / posto.Receita.Segundos, 0.02f, 0.98f);
        var (corte, resto) = (_comprida * andou, _comprida * (1f - andou));
        // A parte aberta mede 1 no arquivo; a tora inteira mede 2, com a origem no meio.
        _aberta.Transform = new Transform3D(AoComprido * Basis.FromScale(new Vector3(corte, ModelosArmazem.Escala, ModelosArmazem.Escala)), new Vector3(CorteX, Eixo, CorteZ - corte));
        _inteira.Transform = new Transform3D(AoComprido * Basis.FromScale(new Vector3(resto / ModelosArmazem.ComprimentoDaTora, Raio / ModelosArmazem.RaioDaTora, Raio / ModelosArmazem.RaioDaTora)), new Vector3(CorteX, Eixo, CorteZ - corte - resto / 2f));
        Quem = null;
    }
}
