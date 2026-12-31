using System.Collections.Generic;
using Godot;

namespace Jogo;

/// <summary>Barras, setas e bolas de uma cor só, juntas numa malha.</summary>
internal sealed class Tracado
{
    public static MeshInstance3D Peca() => new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };

    public static StandardMaterial3D Tinta(float brilho, int ordem) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, AlbedoColor = new Color(brilho, brilho, brilho),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        // Aparece por cima da terra: quase tudo aqui fica embaixo do chão.
        NoDepthTest = true, RenderPriority = ordem,
    };

    private readonly List<Vector3> _pontos = [];
    private readonly List<Color> _cores = [];

    private void Triangulo(Vector3 a, Vector3 b, Vector3 c, Color cor)
    {
        _pontos.AddRange([a, b, c]);
        _cores.AddRange([cor, cor, cor]);
    }

    public void Quadro(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color cor)
    {
        Triangulo(a, b, c, cor);
        Triangulo(a, c, d, cor);
    }

    /// <summary>Uma caixa de ponta a ponta, que passa meia grossura para fechar as quinas.</summary>
    public void Barra(Vector3 de, Vector3 ate, float grossura, Color cor)
    {
        var rumo = (ate - de).Normalized() * grossura / 2f;
        var lado = (Mathf.Abs(rumo.Y) > Mathf.Abs(rumo.X) + Mathf.Abs(rumo.Z) ? Vector3.Right : rumo.Cross(Vector3.Up).Normalized()) * grossura / 2f;
        var alto = rumo.Cross(lado).Normalized() * grossura / 2f;
        (de, ate) = (de - rumo, ate + rumo);
        Vector3[] volta = [lado + alto, lado - alto, -lado - alto, -lado + alto];
        for (var i = 0; i < 4; i++) Quadro(de + volta[i], ate + volta[i], ate + volta[(i + 1) % 4], de + volta[(i + 1) % 4], i % 2 == 0 ? cor : cor.Darkened(0.12f));
    }

    public void Seta(Vector3 onde, Vector3 rumo, float tamanho, Color cor, Vector3? lado = null)
    {
        var aberta = (lado ?? rumo.Cross(Vector3.Up)) * tamanho * 0.62f;
        Triangulo(onde + aberta, onde - aberta, onde + rumo * tamanho * 0.75f, cor);
    }

    /// <summary>Um ">" de traço grosso, com o bico em rumo e a abertura em lado.</summary>
    public void Divisa(Vector3 meio, Vector3 rumo, Vector3 lado, float tamanho, Color cor)
    {
        var (bico, traco) = (meio + rumo * tamanho * 0.55f, rumo * tamanho * 0.5f);
        foreach (var ponta in (Vector3[])[lado, -lado])
        {
            var fora = meio + ponta * tamanho * 0.62f - rumo * tamanho * 0.07f;
            Quadro(bico, fora, fora - traco, bico - traco, cor);
        }
    }

    public void Bola(Vector3 centro, float raio, Color cor)
    {
        const int voltas = 10;
        for (var i = 0; i < voltas; i++)
        for (var j = 0; j < voltas / 2; j++) Quadro(Ponto(i, j), Ponto(i + 1, j), Ponto(i + 1, j + 1), Ponto(i, j + 1), cor);

        Vector3 Ponto(int i, int j)
        {
            var (giro, queda) = (i * Mathf.Tau / voltas, j * Mathf.Pi / (voltas / 2));
            return centro + new Vector3(Mathf.Cos(giro) * Mathf.Sin(queda), Mathf.Cos(queda), Mathf.Sin(giro) * Mathf.Sin(queda)) * raio;
        }
    }

    public ArrayMesh Fechar()
    {
        var dados = new Godot.Collections.Array();
        dados.Resize((int)Mesh.ArrayType.Max);
        (dados[(int)Mesh.ArrayType.Vertex], dados[(int)Mesh.ArrayType.Color]) = (_pontos.ToArray(), _cores.ToArray());
        var malha = new ArrayMesh();
        malha.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, dados);
        return malha;
    }
}
