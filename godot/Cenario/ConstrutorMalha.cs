using System;
using System.Collections.Generic;
using Godot;

namespace Jogo;

/// <summary>Acumula triângulos soltos, sempre virados para o lado da normal informada.</summary>
internal sealed class ConstrutorMalha
{
    private readonly List<Vector3> _vertices = [];
    private readonly List<Vector3> _normais = [];
    private readonly List<Color> _cores = [];

    public ArrayMesh Terminar()
    {
        var dados = new Godot.Collections.Array();
        dados.Resize((int)Mesh.ArrayType.Max);
        dados[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
        dados[(int)Mesh.ArrayType.Normal] = _normais.ToArray();
        dados[(int)Mesh.ArrayType.Color] = _cores.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, dados);
        return mesh;
    }

    public void Tronco(Vector3 pe, Vector3 topo, float raioPe, float raioTopo, int lados, Color clara, Color escura)
    {
        var eixo = (topo - pe).Normalized();
        var u = eixo.Cross(Mathf.Abs(eixo.X) < 0.9f ? Vector3.Right : Vector3.Forward).Normalized();
        var v = eixo.Cross(u);
        for (var i = 0; i < lados; i++)
        {
            var a = Direcao(i);
            var b = Direcao(i + 1);
            var cor = i % 2 == 0 ? clara : escura;
            Triangulo(pe + a * raioPe, pe + b * raioPe, topo + b * raioTopo, a, b, b, escura, escura, cor);
            Triangulo(pe + a * raioPe, topo + b * raioTopo, topo + a * raioTopo, a, b, a, escura, cor, cor);
        }

        Vector3 Direcao(int i)
        {
            var ang = i % lados * Mathf.Tau / lados;
            return u * Mathf.Cos(ang) + v * Mathf.Sin(ang);
        }
    }

    /// <summary>Cone de galhos com a barra recortada em pontas.</summary>
    public void Saia(float baixo, float alto, float raio, int lados, float giro, Color escura, Color clara)
    {
        var ponta = new Vector3(0, alto, 0);
        var miolo = new Vector3(0, baixo + (alto - baixo) * 0.22f, 0);
        for (var i = 0; i < lados; i++)
        {
            var a = Borda(i);
            var b = Borda(i + 1);
            Triangulo(a, b, ponta, Normal(a), Normal(b), Normal(a + b), i % 2 == 0 ? clara : escura.Lerp(clara, 0.6f), i % 2 == 0 ? escura.Lerp(clara, 0.6f) : clara, escura.Lerp(clara, 0.5f));
            Triangulo(a, b, miolo, Vector3.Down, Vector3.Down, Vector3.Down, escura, escura, escura.Darkened(0.2f));
        }

        Vector3 Borda(int i)
        {
            i %= lados;
            var ang = giro + i * Mathf.Tau / lados;
            var r = raio * (i % 2 == 0 ? 1f : 0.74f);
            return new Vector3(Mathf.Cos(ang) * r, baixo + (i % 2 == 0 ? 0f : 0.2f), Mathf.Sin(ang) * r);
        }

        static Vector3 Normal(Vector3 p) => new Vector3(p.X, new Vector2(p.X, p.Z).Length() * 0.5f, p.Z).Normalized();
    }

    /// <summary>Esfera deformada feita de triângulos (icosfera). "Facetada" dá aparência de pedra.</summary>
    public void Bola(Vector3 centro, Vector3 raio, int divisoes, float deformacao, int semente, Color escura, Color clara, bool facetada = false)
    {
        var t = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] p =
        [
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t),
            new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        ];
        ReadOnlySpan<int> faces =
        [
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        ];
        for (var i = 0; i < faces.Length; i += 3)
            Dividir(p[faces[i]].Normalized(), p[faces[i + 1]].Normalized(), p[faces[i + 2]].Normalized(), divisoes);

        void Dividir(Vector3 a, Vector3 b, Vector3 c, int resta)
        {
            if (resta > 0)
            {
                Vector3 ab = (a + b).Normalized(), bc = (b + c).Normalized(), ca = (c + a).Normalized();
                Dividir(a, ab, ca, resta - 1);
                Dividir(ab, b, bc, resta - 1);
                Dividir(ca, bc, c, resta - 1);
                Dividir(ab, bc, ca, resta - 1);
                return;
            }

            Vector3 pa = Ponto(a), pb = Ponto(b), pc = Ponto(c);
            if (facetada)
            {
                var n = (pb - pa).Cross(pc - pa).Normalized();
                if (n.Dot(a + b + c) < 0) n = -n;
                var cor = Tom(n.Y, a);
                Triangulo(pa, pb, pc, n, n, n, cor, cor, cor);
            }
            else
            {
                Triangulo(pa, pb, pc, a, b, c, Tom(a.Y, a), Tom(b.Y, b), Tom(c.Y, c));
            }
        }

        Vector3 Ponto(Vector3 d) => centro + d * raio * (1f + (Acaso(d) - 0.5f) * 2f * deformacao);

        // Mais claro em cima, em quatro tons.
        Color Tom(float altura, Vector3 d) =>
            escura.Lerp(clara, Mathf.Clamp(Mathf.Round((altura * 0.5f + 0.5f) * 3f + (Acaso(d) - 0.5f) * 1.4f) / 3f, 0f, 1f));

        float Acaso(Vector3 d)
        {
            var v = Mathf.Sin(d.X * 12.9f + d.Y * 78.2f + d.Z * 37.7f + semente * 4.1f) * 437.58f;
            return v - Mathf.Floor(v);
        }
    }

    public void Caixa(Vector3 centro, Vector3 tamanho, Color lateral, Color topo)
    {
        foreach (var n in (ReadOnlySpan<Vector3>)[Vector3.Up, Vector3.Down, Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back])
        {
            var u = new Vector3(n.Y, n.Z, n.X);
            var v = n.Cross(u);
            var cor = n.Y > 0 ? topo : lateral;
            var meio = tamanho / 2f;
            Vector3 a = centro + (n - u - v) * meio, b = centro + (n + u - v) * meio, c = centro + (n + u + v) * meio, d = centro + (n - u + v) * meio;
            Triangulo(a, b, c, n, n, n, cor, cor, cor);
            Triangulo(a, c, d, n, n, n, cor, cor, cor);
        }
    }

    /// <summary>Placa recortada no plano XY, fechada atrás e com a frente facetada voltada para -Z.</summary>
    public void Placa(Vector3 centro, ReadOnlySpan<Vector2> contorno, float espessura, Color frente, Color lateral)
    {
        var miolo = centro + Vector3.Forward * espessura;
        var fundo = centro + Vector3.Back * espessura * 0.5f;
        for (var i = 0; i < contorno.Length; i++)
        {
            var a = centro + new Vector3(contorno[i].X, contorno[i].Y, 0);
            var b = centro + new Vector3(contorno[(i + 1) % contorno.Length].X, contorno[(i + 1) % contorno.Length].Y, 0);
            var atrasA = a + Vector3.Back * espessura * 0.5f;
            var atrasB = b + Vector3.Back * espessura * 0.5f;
            var n = new Vector3((a + b).X / 2f - centro.X, (a + b).Y / 2f - centro.Y, 0).Normalized();
            Triangulo(a, b, miolo, Vector3.Forward, Vector3.Forward, Vector3.Forward, frente.Darkened(0.08f * (i % 2)), frente, frente.Lightened(0.1f));
            Triangulo(atrasA, atrasB, fundo, Vector3.Back, Vector3.Back, Vector3.Back, lateral, lateral, lateral);
            Triangulo(a, b, atrasB, n, n, n, lateral, lateral, lateral);
            Triangulo(a, atrasB, atrasA, n, n, n, lateral, lateral, lateral);
        }
    }

    /// <summary>Face plana de quatro cantos, com a normal voltada para fora.</summary>
    public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color cor)
    {
        Triangulo(a, b, c, normal, normal, normal, cor, cor, cor);
        Triangulo(a, c, d, normal, normal, normal, cor, cor, cor);
    }

    /// <summary>Faceta triangular, com a normal voltada para fora.</summary>
    public void Faceta(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color cor) =>
        Triangulo(a, b, c, normal, normal, normal, cor, cor, cor);

    /// <summary>Folha triangular. A normal aponta para cima para receber a mesma luz do chão.</summary>
    public void Folha(Vector3 pe, Vector3 ponta, float largura, Color corPe, Color corPonta)
    {
        var lado = (ponta - pe).Cross(Vector3.Up);
        lado = (lado.LengthSquared() < 1e-6f ? Vector3.Right : lado.Normalized()) * largura / 2f;
        Triangulo(pe - lado, pe + lado, ponta, Vector3.Up, Vector3.Up, Vector3.Up, corPe, corPe, corPonta);
    }

    private void Triangulo(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Color ca, Color cb, Color cc)
    {
        // Sentido horário visto de fora: o produto vetorial aponta para dentro.
        if ((b - a).Cross(c - a).Dot(na + nb + nc) > 0) (b, c, nb, nc, cb, cc) = (c, b, nc, nb, cc, cb);
        _vertices.AddRange([a, b, c]);
        _normais.AddRange([na, nb, nc]);
        _cores.AddRange([ca, cb, cc]);
    }
}
