using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>Fita no chão que mostra por onde cada Gelmo selecionado vai passar até o objetivo dele. Quem passeia ou está parado não tem linha.</summary>
public partial class LinhaDoCaminho : MeshInstance3D
{
    private const float MeiaLargura = 0.1f, Altura = 0.09f, RaioDoFim = 0.3f;
    private const int LadosDoFim = 20;

    private readonly ImmediateMesh _malha = new();
    private readonly List<Vector3> _pontos = [];

    public override void _Ready()
    {
        // Atrás de árvores e muros a linha continua visível, mais fraca.
        var escondida = Material(0.28f);
        (escondida.NoDepthTest, escondida.RenderPriority) = (true, -1);
        var material = Material(0.95f);
        material.NextPass = escondida;
        (Mesh, MaterialOverride, CastShadow) = (_malha, material, ShadowCastingSetting.Off);
        // A malha muda todo quadro; sem isto ela sumiria quando a câmera olhasse para outra parte dela.
        CustomAabb = new Aabb(Vector3.One * -500f, Vector3.One * 1500f);
    }

    private static StandardMaterial3D Material(float alfa) => new()
    {
        AlbedoColor = Estilo.Laranja with { A = alfa },
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    public void Mostrar(Colonia colonia, IEnumerable<Gelmo> selecionados, VisualColonia visual)
    {
        _malha.ClearSurfaces();
        var aberta = false;
        foreach (var gelmo in selecionados)
        {
            if (!gelmo.TemObjetivo) continue;
            if (!aberta) _malha.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            aberta = true;
            Tracar(colonia, gelmo, visual.LugarDe(gelmo));
        }
        if (aberta) _malha.SurfaceEnd();
        Visible = aberta;
    }

    private void Tracar(Colonia colonia, Gelmo gelmo, Vector3 pes)
    {
        _pontos.Clear();
        _pontos.Add(pes);
        for (var i = gelmo.Passo; i < gelmo.Caminho.Count; i++)
        {
            var centro = gelmo.Caminho[i].Centro;
            var ponto = VisualColonia.ParaGodot(centro);
            ponto.Y = colonia.Mundo.SubidaSob(gelmo.Caminho[i]) is null ? ponto.Y : colonia.AlturaDosPes(gelmo, centro);
            var antes = _pontos[^1];
            // Degrau: a linha segue o chão, sobe ou desce na quina e continua.
            if (Mathf.Abs(ponto.Y - antes.Y) > 0.6f)
            {
                var meio = antes.Lerp(ponto, 0.5f);
                _pontos.Add(meio with { Y = antes.Y });
                _pontos.Add(meio with { Y = ponto.Y });
            }
            _pontos.Add(ponto);
        }

        var lado = Vector3.Right;
        for (var i = 1; i < _pontos.Count; i++)
        {
            var (a, b) = (_pontos[i - 1], _pontos[i]);
            var rumo = new Vector3(b.X - a.X, 0, b.Z - a.Z);
            if (rumo.LengthSquared() > 1e-5f)
            {
                rumo = rumo.Normalized();
                lado = new Vector3(-rumo.Z, 0, rumo.X) * MeiaLargura;
            }
            else rumo = Vector3.Zero;
            // As pontas se cobrem um pouco, para a curva não abrir falha.
            var folga = rumo * MeiaLargura * 0.6f;
            Quadro(a - folga - lado, a - folga + lado, b + folga + lado, b + folga - lado);
        }

        // Um anel marca a chegada.
        var fim = _pontos[^1];
        for (var i = 0; i < LadosDoFim; i++)
        {
            var (s1, c1) = Mathf.SinCos(Mathf.Tau * i / LadosDoFim);
            var (s2, c2) = Mathf.SinCos(Mathf.Tau * (i + 1) / LadosDoFim);
            Vector3 d1 = new(c1, 0, s1), d2 = new(c2, 0, s2);
            Quadro(fim + d1 * (RaioDoFim - 0.08f), fim + d1 * RaioDoFim, fim + d2 * RaioDoFim, fim + d2 * (RaioDoFim - 0.08f));
        }
    }

    private void Quadro(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var alto = Vector3.Up * Altura;
        foreach (var v in (System.ReadOnlySpan<Vector3>)[a, b, c, a, c, d]) _malha.SurfaceAddVertex(v + alto);
    }
}
