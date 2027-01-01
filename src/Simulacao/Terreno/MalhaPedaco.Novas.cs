using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

// Escadas de canto e caracol, peças redondas, bloco de toras, parede fina e pisos.
public sealed partial class MalhaPedaco
{
    /// <summary>
    /// Desenha a célula da âncora de uma forma com desenho próprio; as outras células da peça não desenham nada.
    /// As medidas são da forma sem giro: x de 0 a 1 para leste, z de 0 em diante para o sul, y a partir do chão da célula.
    /// </summary>
    private void Desenhado(TipoBloco tipo, Peca peca, Celula c, Vector3 origem)
    {
        if (c != peca.Ancora) return;
        var tom = Tom(tipo, c);
        var forma = peca.Forma;

        Vector3 Vetor(float x, float y, float z)
        {
            if (peca.Espelho) x = -x;
            return peca.Rot switch { 1 => new(-z, y, x), 2 => new(-x, y, -z), 3 => new(z, y, -x), _ => new(x, y, z) };
        }
        Vector3 Em(float x, float y, float z) => new Vector3(0.5f, 0, 0.5f) + Vetor(x - 0.5f, y, z - 0.5f);

        void Face(int textura, float brilho, Vector3 normal, params Vector3[] pontos)
        {
            Span<float> tons = stackalloc float[pontos.Length];
            tons.Fill(tom * brilho);
            Poligono(origem, normal, textura, pontos, tons);
        }

        // Um prisma de base (x, z): a base precisa ser vista inteira a partir do primeiro ponto.
        void Prisma((float X, float Z)[] base_, float y0, float y1, bool fundo = true)
        {
            var area = 0f;
            for (var i = 0; i < base_.Length; i++)
            {
                var (a, b) = (base_[i], base_[(i + 1) % base_.Length]);
                area += a.X * b.Z - b.X * a.Z;
            }
            Face(tipo.Topo, 1f, Vector3.UnitY, [.. base_.Select(p => Em(p.X, y1, p.Z))]);
            if (fundo) Face(tipo.Fundo, 0.7f, -Vector3.UnitY, [.. base_.Select(p => Em(p.X, y0, p.Z))]);
            for (var i = 0; i < base_.Length; i++)
            {
                var (a, b) = (base_[i], base_[(i + 1) % base_.Length]);
                var (dx, dz) = (b.X - a.X, b.Z - a.Z);
                if (dx == 0f && dz == 0f) continue;
                var fora = Vector3.Normalize(Vetor(dz, 0, -dx) * Math.Sign(area));
                Face(tipo.Lado, 0.86f, fora, Em(a.X, y0, a.Z), Em(b.X, y0, b.Z), Em(b.X, y1, b.Z), Em(a.X, y1, a.Z));
            }
        }

        void Caixa(float x0, float x1, float y0, float y1, float z0, float z1) => Prisma([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], y0, y1);

        switch (forma.Desenho)
        {
            case "canto_fora":
            case "canto_dentro":
                var degraus = forma.Escada!.Degraus;
                for (var i = 0; i < degraus; i++)
                {
                    float y0 = i / (float)degraus, y1 = (i + 1) / (float)degraus, d = i / (float)degraus;
                    if (forma.Desenho == "canto_fora") Prisma([(0, d), (1 - d, d), (1 - d, 1), (0, 1)], y0, y1, i == 0);
                    else if (i == 0) Prisma([(0, 0), (1, 0), (1, 1), (0, 1)], y0, y1);
                    else Prisma([(0, 1), (0, 0), (1 - d, 0), (1 - d, d), (1, d), (1, 1)], y0, y1, false);
                }
                break;
            case "caracol":
                // Gomos em volta do canto nordeste: entra-se pelo norte, no mais baixo, e sai-se pelo leste.
                var quantos = forma.Escada!.Degraus;
                (float, float) Borda(float a)
                {
                    float cos = MathF.Cos(a), sen = MathF.Sin(a);
                    var t = MathF.Min(cos > 0.001f ? 1f / cos : 9f, sen > 0.001f ? 1f / sen : 9f);
                    return (MathF.Round(1f - cos * t, 4), MathF.Round(sen * t, 4));
                }
                for (var i = 0; i < quantos; i++)
                {
                    var passo = MathF.PI / 2f / quantos;
                    Prisma([(1, 0), Borda(i * passo), Borda((i + 1) * passo)], 0, (i + 1) / (float)quantos);
                }
                break;
            case "prisma":
                Prisma([.. forma.Contorno!], 0, 1);
                break;
            case "toras":
                // Deitadas, as toras correm para o sul; em pé, para cima.
                var emPe = forma.Celulas.Max(p => p.Y) > 0;
                var fim = (emPe ? forma.Celulas.Max(p => p.Y) : forma.Celulas.Max(p => p.Z)) + 1f;
                var casca = emPe && tipo.EmPe >= 0 ? tipo.EmPe : tipo.Lado;
                var (inicio, ponta) = emPe ? (0f, fim) : (0.01f, fim - 0.01f);
                Vector3 Na(float x, float y, float t) => emPe ? Em(x, t, y) : Em(x, y, t);
                Vector3 Rumo(float x, float y, float t) => emPe ? Vetor(x, t, y) : Vetor(x, y, t);
                // De oito faces, com uma deitada em cada lado: a pilha fecha o bloco inteiro, do chão ao topo.
                const int Lados = 8;
                const float Raio = 0.2706f;
                Span<Vector3> frente = stackalloc Vector3[Lados], atras = stackalloc Vector3[Lados];
                foreach (var (cx, cy) in (ReadOnlySpan<(float, float)>)[(0.25f, 0.25f), (0.75f, 0.25f), (0.25f, 0.75f), (0.75f, 0.75f)])
                {
                    for (var i = 0; i < Lados; i++)
                    {
                        var a = (i + 0.5f) * MathF.Tau / Lados;
                        float x = cx + Raio * MathF.Cos(a), y = cy + Raio * MathF.Sin(a);
                        (frente[i], atras[i]) = (Na(x, y, inicio), Na(x, y, ponta));
                    }
                    for (var i = 0; i < Lados; i++)
                    {
                        var meio = (i + 1f) * MathF.Tau / Lados;
                        var j = (i + 1) % Lados;
                        Face(casca, 0.8f + 0.2f * MathF.Sin(meio), Rumo(MathF.Cos(meio), MathF.Sin(meio), 0), frente[i], frente[j], atras[j], atras[i]);
                    }
                    Face(tipo.Topo, 1f, Rumo(0, 0, -1), frente.ToArray());
                    Face(tipo.Topo, 1f, Rumo(0, 0, 1), atras.ToArray());
                }
                break;
            case "estrutura":
            case "parede":
                // Em cima da borda norte da célula, metade para cada lado, com dois blocos de altura.
                const float Alto = 2f, Meia = 0.065f;
                Caixa(0, 0.1f, 0, Alto, -Meia, Meia);
                Caixa(0.9f, 1, 0, Alto, -Meia, Meia);
                Caixa(0.1f, 0.9f, 0, 0.1f, -Meia + 0.006f, Meia - 0.006f);
                Caixa(0.1f, 0.9f, Alto - 0.1f, Alto, -Meia + 0.006f, Meia - 0.006f);
                if (forma.Desenho == "estrutura")
                {
                    // A diagonal, do pé de um montante ao alto do outro.
                    (float X, float Y)[] d = [(0.1f, 0.1f), (0.19f, 0.1f), (0.9f, Alto - 0.1f), (0.81f, Alto - 0.1f)];
                    foreach (var (z, normal) in (ReadOnlySpan<(float, float)>)[(-0.035f, -1f), (0.035f, 1f)])
                        Face(tipo.Lado, 0.9f, Vetor(0, 0, normal), [.. d.Select(p => Em(p.X, p.Y, z))]);
                    for (var i = 0; i < 4; i += 2)
                    {
                        var (a, b) = i == 0 ? (d[1], d[2]) : (d[3], d[0]);
                        var fora = Vector3.Normalize(new Vector3(b.Y - a.Y, a.X - b.X, 0));
                        Face(tipo.Lado, 0.75f, Vetor(fora.X, fora.Y, 0), Em(a.X, a.Y, -0.035f), Em(b.X, b.Y, -0.035f), Em(b.X, b.Y, 0.035f), Em(a.X, a.Y, 0.035f));
                    }
                }
                else
                {
                    for (var i = 0; i < 4; i++) Caixa(0.102f + i * 0.199f, 0.102f + (i + 1) * 0.199f - 0.008f, 0.1f, Alto - 0.1f, -0.035f, 0.035f);
                    Caixa(0.02f, 0.98f, 0.95f, 1.05f, -Meia - 0.008f, Meia + 0.008f);
                }
                break;
            case "tabuas":
                for (var i = 0; i < 4; i++) Caixa(0.004f, 0.996f, 0.01f, 0.1f, i * 0.25f + 0.007f, (i + 1) * 0.25f - 0.007f);
                Caixa(0.08f, 0.18f, 0, 0.01f, 0, 1);
                Caixa(0.82f, 0.92f, 0, 0.01f, 0, 1);
                break;
            case "lajes":
                foreach (var (x0, x1, z0, z1) in (ReadOnlySpan<(float, float, float, float)>)[(0, 0.6f, 0, 0.5f), (0.6f, 1, 0, 0.5f), (0, 0.4f, 0.5f, 1), (0.4f, 1, 0.5f, 1)])
                    Caixa(x0 + 0.01f, x1 - 0.01f, 0, 0.09f, z0 + 0.01f, z1 - 0.01f);
                break;
        }
    }
}
