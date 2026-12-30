using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

// Peças do alto do muro: ameias, parapeito e mão-francesa. Cada uma é desenhada num referencial próprio:
// x para a direita de quem olha a frente de fora, y para cima, z da frente (0) para trás (1).
public sealed partial class MalhaPedaco
{
    private const int PassosDaCurva = 6;

    /// <summary>Para onde olha a frente da peça: o norte, girado com ela.</summary>
    private static (int X, int Z) FrenteDe(Peca peca)
    {
        var f = Peca.Girar(new Celula(0, 0, -1), peca.Rot, false);
        return (f.X, f.Z);
    }

    /// <summary>
    /// Ameia: caixa cheia embaixo, beiral para fora acima dela e topo inclinado. O beiral só sai para o lado em que a
    /// célula vizinha está vazia; por isso a célula se redesenha quando esse vizinho muda. A ameia de várias células
    /// é desenhada inteira pela âncora, em trechos de beiral igual.
    /// </summary>
    private void Ameia(Mundo mundo, TipoBloco tipo, Peca peca, Celula c, Vector3 origem)
    {
        if (c != peca.Ancora) return;
        var p = peca.Forma.Ameia!;
        var (frente, direita) = Eixos2D(FrenteDe(peca));
        var tom = Tom(tipo, peca.Ancora);
        var q = new Quadro(frente, direita);
        Vector3 Em(float x, float y, float z) => q.Em(x, y, z);
        bool Coberta(Celula parte, Vector3 n) => Tapa(mundo, parte.X + (int)n.X, parte.Y + (int)n.Y, parte.Z + (int)n.Z, -n);
        var partes = peca.Celulas;
        var x0 = p.Canto && LivreAoLado(mundo, c, -direita) ? -p.Beiral : 0f;
        var caixa = p.Caixa;
        float f0 = tom * 0.75f, f1 = tom * 0.9f, s0 = tom * 0.85f, s1 = tom, sombra = tom * 0.55f;

        float Altura(float x, float z)
        {
            if (p.Canto)
            {
                // Um plano só, que desce do canto de dentro para o canto de fora.
                var queda = (p.Dentro - p.Fora) / (2f * (1f + p.Beiral));
                return p.Dentro + queda * (x + z - 2f);
            }
            if (p.Cumeeira is { } topo)
                return z <= 0.5f ? p.Fora + (topo - p.Fora) * (z + p.Beiral) / (0.5f + p.Beiral) : topo + (p.Dentro - topo) * (z - 0.5f) / 0.5f;
            return p.Fora + (p.Dentro - p.Fora) * (z + p.Beiral) / (1f + p.Beiral);
        }
        float Beiral(int i) => LivreAoLado(mundo, partes[i], frente) ? -p.Beiral : 0f;

        Span<float> cortes = stackalloc float[3];
        Span<Vector3> pontos = stackalloc Vector3[5];
        Span<float> brilho = stackalloc float[5];
        for (var i0 = 0; i0 < partes.Count;)
        {
            var z0 = Beiral(i0);
            var i1 = i0 + 1;
            while (i1 < partes.Count && Beiral(i1) == z0) i1++;
            float xa = i0 == 0 ? x0 : i0, xb = i1;

            // O topo: um plano, ou duas águas com a cumeeira no meio da espessura.
            var n = 0;
            cortes[n++] = z0;
            if (p.Cumeeira is not null) cortes[n++] = 0.5f;
            cortes[n++] = 1f;
            for (var i = 0; i < n - 1; i++)
            {
                float za = cortes[i], zb = cortes[i + 1];
                Vector3 a = Em(xa, Altura(xa, za), za), b = Em(xb, Altura(xb, za), za), d = Em(xb, Altura(xb, zb), zb), e = Em(xa, Altura(xa, zb), zb);
                var normal = Vector3.Normalize(Vector3.Cross(d - a, b - a));
                if (normal.Y < 0f) normal = -normal;
                Poligono(origem, normal, tipo.Topo, [a, b, d, e], [tom, tom, tom, tom]);
            }

            // A caixa: cada célula tem os seus vizinhos, e as descobertas seguidas viram uma face só.
            foreach (var sentido in (ReadOnlySpan<Vector3>)[-Vector3.UnitY, frente, -frente])
                for (var i = i0; i < i1;)
                {
                    if (Coberta(partes[i], sentido) || (sentido.Y < 0f && partes[i].Y == 0)) { i++; continue; }
                    var j = i + 1;
                    while (j < i1 && !Coberta(partes[j], sentido)) j++;
                    if (sentido.Y < 0f) Poligono(origem, sentido, tipo.Fundo, [Em(i, 0, 0), Em(j, 0, 0), Em(j, 0, 1), Em(i, 0, 1)], [tom * 0.7f, tom * 0.7f, tom * 0.7f, tom * 0.7f]);
                    else if (sentido == frente) Poligono(origem, sentido, tipo.Lado, [Em(i, 0, 0), Em(j, 0, 0), Em(j, caixa, 0), Em(i, caixa, 0)], [f0, f0, f1, f1]);
                    else Poligono(origem, sentido, tipo.Lado, [Em(i, 0, 1), Em(j, 0, 1), Em(j, caixa, 1), Em(i, caixa, 1)], [s0, s0, s1, s1]);
                    i = j;
                }

            // Acima da caixa: a frente do beiral (ou a mesma face, sem beiral), o fundo dele e as costas.
            Poligono(origem, frente, tipo.Lado, [Em(xa, caixa, z0), Em(xb, caixa, z0), Em(xb, Altura(xb, z0), z0), Em(xa, Altura(xa, z0), z0)], [f1, f1, tom, tom]);
            if (z0 < 0f) Poligono(origem, -Vector3.UnitY, tipo.Fundo, [Em(xa, caixa, z0), Em(xb, caixa, z0), Em(xb, caixa, 0), Em(xa, caixa, 0)], [sombra, sombra, sombra, sombra]);
            if (xa < 0f) Poligono(origem, -Vector3.UnitY, tipo.Fundo, [Em(xa, caixa, 0), Em(0, caixa, 0), Em(0, caixa, 1), Em(xa, caixa, 1)], [sombra, sombra, sombra, sombra]);
            Poligono(origem, -frente, tipo.Lado, [Em(xa, caixa, 1), Em(xb, caixa, 1), Em(xb, Altura(xb, 1), 1), Em(xa, Altura(xa, 1), 1)], [s1, s1, s1, s1]);

            // Os lados seguem o perfil. Nas pontas da peça, somem ao lado de uma ameia igual; entre dois trechos, fica só o de cima.
            foreach (var (lado, x, ponta) in (ReadOnlySpan<(Vector3, float, int)>)[(-direita, xa, i0 == 0 ? 0 : -1), (direita, xb, i1 == partes.Count ? partes.Count - 1 : -1)])
            {
                if (ponta >= 0)
                {
                    if (Igual(mundo, peca, partes[ponta], lado, z0)) continue;
                    var xCaixa = ponta == 0 && lado == -direita ? 0f : ponta + 1f;
                    if (!Coberta(partes[ponta], lado)) Poligono(origem, lado, tipo.Lado, [Em(xCaixa, 0, 0), Em(xCaixa, 0, 1), Em(xCaixa, caixa, 1), Em(xCaixa, caixa, 0)], [s0, s0, s0, s0]);
                }
                n = 0;
                pontos[n++] = Em(x, caixa, z0);
                pontos[n++] = Em(x, caixa, 1);
                pontos[n++] = Em(x, Altura(x, 1), 1);
                if (p.Cumeeira is not null) pontos[n++] = Em(x, Altura(x, 0.5f), 0.5f);
                pontos[n++] = Em(x, Altura(x, z0), z0);
                for (var i = 0; i < n; i++) brilho[i] = i < 2 ? s0 : s1;
                Poligono(origem, lado, tipo.Lado, pontos[..n], brilho[..n]);
            }
            i0 = i1;
        }
    }

    /// <summary>A célula vizinha nesse sentido, no chão, está vazia?</summary>
    private static bool LivreAoLado(Mundo mundo, Celula c, Vector3 sentido) =>
        mundo.Obter(c.X + (int)sentido.X, c.Y, c.Z + (int)sentido.Z) == CatalogoBlocos.Ar;

    /// <summary>Do lado (x, z) há outra parte da mesma peça, ou uma peça igual, virada igual e com o mesmo beiral?</summary>
    private static bool Igual(Mundo mundo, Peca peca, Celula c, Vector3 lado, float? beiral = null)
    {
        var vizinha = new Celula(c.X + (int)lado.X, c.Y, c.Z + (int)lado.Z);
        if (mundo.PecaEm(vizinha) is not { } outra) return false;
        if (outra == peca) return true;
        if (outra.Forma != peca.Forma || outra.Rot != peca.Rot || peca.Forma.Ameia is { Canto: true }) return false;
        if (beiral is not { } meu) return true;
        var (fx, fz) = FrenteDe(outra);
        return (mundo.Obter(vizinha.X + fx, vizinha.Y, vizinha.Z + fz) == CatalogoBlocos.Ar) == meu < 0f;
    }

    /// <summary>Parapeito: parede fina na fachada de fora, que abre numa consola curva até a largura toda no topo.</summary>
    private void Parapeito(Mundo mundo, TipoBloco tipo, Peca peca, Celula c, Vector3 origem)
    {
        var p = peca.Forma.Parapeito!;
        var (frente, direita) = Eixos2D(FrenteDe(peca));
        var tom = Tom(tipo, peca.Ancora);
        var q = new Quadro(frente, direita);
        Vector3 Em(float x, float y, float z) => q.Em(x, y, z);
        bool Coberta(Vector3 n) => Tapa(mundo, c.X + (int)n.X, c.Y + (int)n.Y, c.Z + (int)n.Z, -n);
        float fimDaCurva = 1f - p.Faixa;

        // O perfil, a partir do canto de cima e de fora, que enxerga a consola toda.
        Span<(float Z, float Y)> perfil = stackalloc (float, float)[PassosDaCurva + 5];
        var n = 0;
        perfil[n++] = (0f, 1f);
        perfil[n++] = (0f, 0f);
        perfil[n++] = (p.Parede, 0f);
        for (var i = 0; i <= PassosDaCurva; i++)
        {
            var t = i / (float)PassosDaCurva * MathF.PI / 2f;
            perfil[n++] = (1f - (1f - p.Parede) * MathF.Cos(t), p.Reta + (fimDaCurva - p.Reta) * MathF.Sin(t));
        }
        perfil[n++] = (1f, 1f);

        float s0 = tom * 0.85f, s1 = tom;
        if (!Coberta(frente)) Poligono(origem, frente, tipo.Lado, [Em(0, 0, 0), Em(1, 0, 0), Em(1, 1, 0), Em(0, 1, 0)], [tom * 0.8f, tom * 0.8f, tom, tom]);
        if (!Coberta(Vector3.UnitY)) Poligono(origem, Vector3.UnitY, tipo.Topo, [Em(0, 1, 0), Em(1, 1, 0), Em(1, 1, 1), Em(0, 1, 1)], [tom, tom, tom, tom]);
        if (c.Y > 0 && !Coberta(-Vector3.UnitY))
            Poligono(origem, -Vector3.UnitY, tipo.Fundo, [Em(0, 0, 0), Em(1, 0, 0), Em(1, 0, p.Parede), Em(0, 0, p.Parede)], [tom * 0.7f, tom * 0.7f, tom * 0.7f, tom * 0.7f]);
        Poligono(origem, -frente, tipo.Lado, [Em(0, 0, p.Parede), Em(1, 0, p.Parede), Em(1, p.Reta, p.Parede), Em(0, p.Reta, p.Parede)], [s0 * 0.8f, s0 * 0.8f, s0, s0]);
        if (!Coberta(-frente)) Poligono(origem, -frente, tipo.Lado, [Em(0, fimDaCurva, 1), Em(1, fimDaCurva, 1), Em(1, 1, 1), Em(0, 1, 1)], [s1, s1, s1, s1]);
        Curva(origem, tipo, q, perfil[3..(4 + PassosDaCurva)], 0f, 1f, tom);
        Lados(mundo, peca, c, origem, tipo, q, perfil[..n], 0f, 1f, s0, s1, true);
    }

    /// <summary>Mão-francesa: placa estreita presa no muro, com a curva por baixo indo da ponta à parede.</summary>
    private void MaoFrancesa(Mundo mundo, TipoBloco tipo, Peca peca, Celula c, Vector3 origem)
    {
        var p = peca.Forma.MaoFrancesa!;
        var (sx, sz) = peca.Presa!.Value;
        var (frente, direita) = Eixos2D((-sx, -sz));
        var tom = Tom(tipo, peca.Ancora);
        var q = new Quadro(frente, direita);
        Vector3 Em(float x, float y, float z) => q.Em(x, y, z);
        bool Coberta(Vector3 n) => Tapa(mundo, c.X + (int)n.X, c.Y + (int)n.Y, c.Z + (int)n.Z, -n);
        float e0 = (1f - p.Espessura) / 2f, e1 = (1f + p.Espessura) / 2f;

        // O perfil, a partir do canto de cima junto do muro, que enxerga a curva toda.
        Span<(float Z, float Y)> perfil = stackalloc (float, float)[PassosDaCurva + 4];
        var n = 0;
        perfil[n++] = (1f, 1f);
        perfil[n++] = (0f, 1f);
        for (var i = 0; i <= PassosDaCurva; i++)
        {
            var t = i / (float)PassosDaCurva * MathF.PI / 2f;
            perfil[n++] = (p.CurvaAte * MathF.Sin(t), p.VaoNaPonta * MathF.Cos(t));
        }
        perfil[n++] = (1f, 0f);

        float s0 = tom * 0.85f, s1 = tom;
        if (!Coberta(Vector3.UnitY)) Poligono(origem, Vector3.UnitY, tipo.Topo, [Em(e0, 1, 0), Em(e1, 1, 0), Em(e1, 1, 1), Em(e0, 1, 1)], [tom, tom, tom, tom]);
        Poligono(origem, frente, tipo.Lado, [Em(e0, p.VaoNaPonta, 0), Em(e1, p.VaoNaPonta, 0), Em(e1, 1, 0), Em(e0, 1, 0)], [s0, s0, s1, s1]);
        if (p.CurvaAte < 1f && c.Y > 0 && !Coberta(-Vector3.UnitY))
            Poligono(origem, -Vector3.UnitY, tipo.Fundo, [Em(e0, 0, p.CurvaAte), Em(e1, 0, p.CurvaAte), Em(e1, 0, 1), Em(e0, 0, 1)], [tom * 0.6f, tom * 0.6f, tom * 0.6f, tom * 0.6f]);
        if (!Coberta(-frente)) Poligono(origem, -frente, tipo.Lado, [Em(e0, 0, 1), Em(e1, 0, 1), Em(e1, 1, 1), Em(e0, 1, 1)], [s0, s0, s1, s1]);
        Curva(origem, tipo, q, perfil[2..(3 + PassosDaCurva)], e0, e1, tom);
        Lados(mundo, peca, c, origem, tipo, q, perfil[..n], e0, e1, s0, s1, false);
    }

    /// <summary>O referencial de uma peça: x para a direita de quem olha a frente, y para cima, z da frente para trás.</summary>
    private readonly record struct Quadro(Vector3 Frente, Vector3 Direita)
    {
        public Vector3 Em(float x, float y, float z) => new Vector3(0.5f, y, 0.5f) + Direita * (x - 0.5f) - Frente * (z - 0.5f);
    }

    /// <summary>A face de baixo de uma curva, em faixas de x0 a x1: mais escura onde a luz chega menos.</summary>
    private void Curva(Vector3 origem, TipoBloco tipo, in Quadro q, ReadOnlySpan<(float Z, float Y)> curva, float x0, float x1, float tom)
    {
        for (var i = 1; i < curva.Length; i++)
        {
            var (z0, y0) = curva[i - 1];
            var (z1, y1) = curva[i];
            // A normal aponta para o vão, que fica embaixo da curva.
            var normal = Vector3.Normalize(Vector3.UnitY * -(z1 - z0) - q.Frente * (y1 - y0));
            float t0 = tom * (0.55f + 0.3f * y0), t1 = tom * (0.55f + 0.3f * y1);
            Poligono(origem, normal, tipo.Fundo, [q.Em(x0, y0, z0), q.Em(x1, y0, z0), q.Em(x1, y1, z1), q.Em(x0, y1, z1)], [t0, t0, t1, t1]);
        }
    }

    /// <summary>Os dois lados com o perfil. Com <paramref name="escondem"/>, some o lado que encosta num bloco ou numa peça igual.</summary>
    private void Lados(Mundo mundo, Peca peca, Celula c, Vector3 origem, TipoBloco tipo, in Quadro q,
        ReadOnlySpan<(float Z, float Y)> perfil, float x0, float x1, float s0, float s1, bool escondem)
    {
        Span<Vector3> pontos = stackalloc Vector3[perfil.Length];
        Span<float> brilho = stackalloc float[perfil.Length];
        foreach (var (lado, x) in (ReadOnlySpan<(Vector3, float)>)[(-q.Direita, x0), (q.Direita, x1)])
        {
            if (escondem && (Tapa(mundo, c.X + (int)lado.X, c.Y, c.Z + (int)lado.Z, -lado) || Igual(mundo, peca, c, lado))) continue;
            for (var i = 0; i < perfil.Length; i++)
            {
                pontos[i] = q.Em(x, perfil[i].Y, perfil[i].Z);
                brilho[i] = s0 + (s1 - s0) * perfil[i].Y;
            }
            Poligono(origem, lado, tipo.Lado, pontos, brilho);
        }
    }
}
