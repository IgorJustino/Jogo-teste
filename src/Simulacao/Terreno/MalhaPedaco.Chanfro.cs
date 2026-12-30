using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

// Quinas cortadas dos blocos construídos. Só as quinas expostas: entre blocos vizinhos o muro continua liso.
public sealed partial class MalhaPedaco
{
    private static readonly Vector3[] Eixos = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];

    private static bool Ar(Mundo mundo, (int X, int Y, int Z) c, Vector3 d) =>
        c.Y + (int)d.Y >= 0 && mundo.Obter(c.X + (int)d.X, c.Y + (int)d.Y, c.Z + (int)d.Z) == CatalogoBlocos.Ar;

    /// <summary>As duas faces aparecem e não há bloco encostado na quina entre elas.</summary>
    private static bool Convexa(Mundo mundo, (int X, int Y, int Z) c, Vector3 n, Vector3 m) =>
        Ar(mundo, c, n) && Ar(mundo, c, m) && Ar(mundo, c, n + m);

    /// <summary>O canto do cubo, recuado dentro da face n em cada lado que tem chanfro.</summary>
    private static Vector3 Ponta(Mundo mundo, (int X, int Y, int Z) c, Vector3 n, Vector3 sinais, float chanfro)
    {
        var ponto = (sinais + Vector3.One) / 2f;
        foreach (var eixo in Eixos)
        {
            var m = eixo * sinais;
            if (Vector3.Dot(eixo, n) == 0f && Convexa(mundo, c, n, m)) ponto -= m * chanfro;
        }
        return ponto;
    }

    private static Face Encolher(Mundo mundo, in Face face, (int X, int Y, int Z) c, float chanfro)
    {
        var n = face.Normal;
        Vector3 P(Vector3 canto) => Ponta(mundo, c, n, canto * 2f - Vector3.One, chanfro);
        return new Face(n, P(face.A), P(face.B), P(face.C), P(face.D));
    }

    private void Chanfrar(Mundo mundo, CatalogoBlocos catalogo, TipoBloco tipo, (int X, int Y, int Z) c, Vector3 origem)
    {
        var tom = Tom(tipo, new Celula(c.X, c.Y, c.Z));
        float Brilho(Vector3 n, Vector3 sinais) => tom * Luz(mundo, n, (sinais + Vector3.One) / 2f, (c.X + (int)n.X, c.Y + (int)n.Y, c.Z + (int)n.Z));

        // As 12 quinas: um plano inclinado entre as duas faces.
        for (var k = 0; k < 3; k++)
        for (var lado = 0; lado < 4; lado++)
        {
            Vector3 comprido = Eixos[k], n = Eixos[(k + 1) % 3] * ((lado & 1) * 2 - 1), m = Eixos[(k + 2) % 3] * ((lado & 2) - 1);
            if (!Convexa(mundo, c, n, m)) continue;
            Vector3 s0 = n + m - comprido, s1 = n + m + comprido;
            Poligono(origem, Vector3.Normalize(n + m), tipo.Lado,
                [Ponta(mundo, c, n, s0, tipo.Chanfro), Ponta(mundo, c, n, s1, tipo.Chanfro), Ponta(mundo, c, m, s1, tipo.Chanfro), Ponta(mundo, c, m, s0, tipo.Chanfro)],
                [Brilho(n, s0), Brilho(n, s1), Brilho(m, s1), Brilho(m, s0)]);

            // Onde o vizinho segue reto, o corte abriria uma fresta: um triângulo a fecha.
            foreach (var fim in (ReadOnlySpan<Vector3>)[-comprido, comprido])
            {
                if (Ar(mundo, c, fim)) continue;
                var v = (X: c.X + (int)fim.X, Y: c.Y + (int)fim.Y, Z: c.Z + (int)fim.Z);
                if (v.Y < 0) continue;
                var vizinho = catalogo[mundo.Obter(v.X, v.Y, v.Z)];
                if (vizinho.Chanfro == tipo.Chanfro && Convexa(mundo, v, n, m)) continue;
                var s = n + m + fim;
                Poligono(origem, -fim, fim.Y < 0 ? vizinho.Topo : vizinho.Lado,
                    [Ponta(mundo, c, n, s, tipo.Chanfro), Ponta(mundo, c, m, s, tipo.Chanfro), (s + Vector3.One) / 2f], [tom, tom, tom]);
            }
        }

        // As 8 pontas, onde três quinas se encontram.
        for (var i = 0; i < 8; i++)
        {
            var s = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1);
            Vector3 x = Vector3.UnitX * s, y = Vector3.UnitY * s, z = Vector3.UnitZ * s;
            if (!Convexa(mundo, c, x, y) || !Convexa(mundo, c, y, z) || !Convexa(mundo, c, x, z)) continue;
            Poligono(origem, Vector3.Normalize(s), tipo.Lado,
                [Ponta(mundo, c, x, s, tipo.Chanfro), Ponta(mundo, c, y, s, tipo.Chanfro), Ponta(mundo, c, z, s, tipo.Chanfro)], [tom, tom, tom]);
        }
    }

    /// <summary>Junta um triângulo ou quadrado, virando-o se preciso para a frente ficar do lado da normal.</summary>
    private void Poligono(Vector3 origem, Vector3 normal, int textura, ReadOnlySpan<Vector3> pontos, ReadOnlySpan<float> brilho)
    {
        if (_recolhendo)
        {
            var face = GuardarFace(normal, pontos);
            // Um contorno comprido tem quinas demais para uma face só: cada triângulo leva as que estão perto dele.
            if (pontos.Length > 4)
            {
                for (var i = 1; i < pontos.Length - 1; i++)
                {
                    _recortes.Add(new Recorte(face, Vertices.Count, 3));
                    Leque(origem, normal, textura, [pontos[0], pontos[i], pontos[i + 1]], [brilho[0], brilho[i], brilho[i + 1]]);
                }
                return;
            }
            _recortes.Add(new Recorte(face, Vertices.Count, pontos.Length));
        }
        Leque(origem, normal, textura, pontos, brilho);
    }

    private void Leque(Vector3 origem, Vector3 normal, int textura, ReadOnlySpan<Vector3> pontos, ReadOnlySpan<float> brilho)
    {
        var inicio = Vertices.Count;
        for (var i = 0; i < pontos.Length; i++)
        {
            Vertices.Add(origem + pontos[i]);
            Normais.Add(normal);
            TexturaEBrilho.Add(new Vector2(textura, brilho[i]));
            NaPeca.Add(new Vector4(0f, 0f, 0f, _semente));
        }
        var virar = Vector3.Dot(Vector3.Cross(pontos[1] - pontos[0], pontos[2] - pontos[0]), normal) > 0f;
        for (var i = 1; i < pontos.Length - 1; i++)
        {
            Indices.Add(inicio);
            Indices.Add(inicio + (virar ? i + 1 : i));
            Indices.Add(inicio + (virar ? i : i + 1));
        }
    }
}
