using System;
using Godot;

namespace Jogo;

/// <summary>A área que a ferramenta vai pegar: uma folha quase transparente deitada no chão, com um traço fino em volta. Com altura, só as arestas de uma caixa.</summary>
public partial class AreaFina : Node3D
{
    public static readonly Color Comum = new("d6ecff"), Boa = new("8dffa8"), Ruim = new("ff6a55");

    private const float Folga = 0.05f;

    private readonly ImmediateMesh _folha = new(), _traco = new();
    private (Vector3I, Vector3I, Color, bool)? _atual;

    public AreaFina()
    {
        AddChild(Peca(_folha, 0));
        AddChild(Peca(_traco, 1));

        static MeshInstance3D Peca(Mesh malha, int ordem) => new()
        {
            Mesh = malha, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, NoDepthTest = ordem == 1, RenderPriority = ordem,
            },
        };
    }

    /// <summary>Do bloco menor ao maior, os dois inclusive. <paramref name="chao"/> dá a altura do chão em cada coluna; sem ele, é uma caixa.</summary>
    public void Mostrar(Vector3I menor, Vector3I maior, Color cor, Func<int, int, int>? chao)
    {
        Visible = true;
        // A cada meio segundo ela seria refeita de qualquer jeito: o chão quase nunca muda no meio de um arrasto.
        if (_atual == (menor, maior, cor, chao is null)) return;
        _atual = (menor, maior, cor, chao is null);
        _folha.ClearSurfaces();
        _traco.ClearSurfaces();
        _folha.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        _traco.SurfaceBegin(Mesh.PrimitiveType.Lines);
        if (chao is null) Caixa(menor, maior + Vector3I.One, cor);
        else Deitar(menor, maior, cor, chao);
        _folha.SurfaceEnd();
        _traco.SurfaceEnd();
    }

    public void Esconder() => (Visible, _atual) = (false, null);

    private void Deitar(Vector3I menor, Vector3I maior, Color cor, Func<int, int, int> chao)
    {
        for (var z = menor.Z; z <= maior.Z; z++)
        for (var x = menor.X; x <= maior.X; x++)
        {
            float y = chao(x, z) + Folga;
            Quadro(new(x, y, z), new(x + 1, y, z), new(x + 1, y, z + 1), new(x, y, z + 1), cor);
            if (z == menor.Z) Beira(x, z, 0, 0, 1, 0, x == menor.X ? null : chao(x - 1, z));
            if (z == maior.Z) Beira(x, z, 0, 1, 1, 1, x == menor.X ? null : chao(x - 1, z));
            if (x == menor.X) Beira(x, z, 0, 0, 0, 1, z == menor.Z ? null : chao(x, z - 1));
            if (x == maior.X) Beira(x, z, 1, 0, 1, 1, z == menor.Z ? null : chao(x, z - 1));

            // Entre dois blocos de alturas diferentes, o traço desce pela parede.
            void Beira(int bx, int bz, int x0, int z0, int x1, int z1, int? antes)
            {
                Linha(new(bx + x0, y, bz + z0), new(bx + x1, y, bz + z1), cor);
                if (antes is { } a && a + Folga != y) Linha(new(bx + x0, a + Folga, bz + z0), new(bx + x0, y, bz + z0), cor);
            }
        }
    }

    private void Caixa(Vector3 a, Vector3 b, Color cor)
    {
        (a, b) = (a - Vector3.One * 0.01f, b + Vector3.One * 0.02f);
        Vector3[] pe = [a, new(b.X, a.Y, a.Z), new(b.X, a.Y, b.Z), new(a.X, a.Y, b.Z)];
        var alto = Vector3.Up * (b.Y - a.Y);
        Quadro(pe[0] + alto, pe[1] + alto, pe[2] + alto, pe[3] + alto, cor);
        for (var i = 0; i < 4; i++)
        {
            var j = (i + 1) % 4;
            Linha(pe[i], pe[j], cor with { A = 0.5f });
            Linha(pe[i] + alto, pe[j] + alto, cor);
            Linha(pe[i], pe[i] + alto, cor with { A = 0.7f });
            Quadro(pe[i], pe[j], pe[j] + alto, pe[i] + alto, cor);
        }
    }

    private void Quadro(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color cor)
    {
        foreach (var p in (ReadOnlySpan<Vector3>)[a, b, c, a, c, d])
        {
            _folha.SurfaceSetColor(cor with { A = 0.16f });
            _folha.SurfaceAddVertex(p);
        }
    }

    private void Linha(Vector3 a, Vector3 b, Color cor)
    {
        foreach (var p in (ReadOnlySpan<Vector3>)[a, b])
        {
            _traco.SurfaceSetColor(cor);
            _traco.SurfaceAddVertex(p);
        }
    }
}
