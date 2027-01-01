using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

// A viga: uma laje fina em cima, que fecha o piso, a alma estreita por baixo e um apoio em cada ponta.
public sealed partial class MalhaPedaco
{
    /// <summary>Alturas na célula: onde a laje começa e onde a alma acaba. Na largura, quanto sobra de cada lado da alma.</summary>
    private const float Laje = 0.84f, Alma = 0.40f, Recuo = 0.27f;

    // Onde começa cada faixa na imagem dos talhes, na altura; na largura, ela cobre 2 blocos. Iguais a GerarTexturas.cs.
    private const float FaixaDaAlma = 0f, FaixaDaLaje = 0.48f, FaixaDaMoldura = 0.68f, AlturaDaMoldura = 0.30f;

    private void Viga(Mundo mundo, TipoBloco tipo, Peca peca, Celula c, Vector3 origem)
    {
        var (ex, ez) = peca.Eixo!.Value;
        Vector3 rumo = new(ex, 0, ez), lado = new(-ez, 0, ex), cima = Vector3.UnitY;
        var tom = Tom(tipo, peca.Ancora);
        int i = Math.Abs(c.X - peca.Ancora.X) + Math.Abs(c.Z - peca.Ancora.Z), n = peca.Celulas.Count;
        bool Coberta(Vector3 d) => Tapa(mundo, c.X + (int)d.X, c.Y + (int)d.Y, c.Z + (int)d.Z, -d);

        // Local: a no sentido do vão, w de um lado ao outro, y para cima.
        Vector3 Em(float a, float y, float w) => new Vector3(0.5f, y, 0.5f) + rumo * (a - 0.5f) + lado * (w - 0.5f);
        void Lisa(Vector3 normal, int textura, float brilho, Vector3 a, Vector3 b, Vector3 d, Vector3 e) =>
            Poligono(origem, normal, textura, [a, b, d, e], [brilho, brilho, brilho, brilho]);
        // Uma face talhada: cada canto diz também onde fica na imagem. Sem imagem de talhes, é uma face comum.
        void Talhada(Vector3 normal, float brilho, Vector3 a, Vector2 ua, Vector3 b, Vector2 ub, Vector3 d, Vector2 ud, Vector3 e, Vector2 ue)
        {
            if (tipo.Talhe < 0)
            {
                Lisa(normal, tipo.Lado, brilho, a, b, d, e);
                return;
            }
            var inicio = NaPeca.Count;
            Lisa(normal, 100 + tipo.Talhe, brilho, a, b, d, e);
            foreach (var (k, uv) in (ReadOnlySpan<(int, Vector2)>)[(0, ua), (1, ub), (2, ud), (3, ue)])
                NaPeca[inicio + k] = new Vector4(uv.X, uv.Y, 0f, _semente);
        }
        // A face comprida de um dos lados, que segue o desenho de célula em célula.
        void Comprida(float w, Vector3 normal, float y0, float y1, float faixa, float topo)
        {
            float u0 = i / 2f, u1 = (i + 1) / 2f, v0 = faixa + topo - y1, v1 = faixa + topo - y0;
            Talhada(normal, tom, Em(0, y0, w), new(u0, v1), Em(1, y0, w), new(u1, v1), Em(1, y1, w), new(u1, v0), Em(0, y1, w), new(u0, v0));
        }

        if (!Coberta(cima)) Lisa(cima, tipo.Topo, tom, Em(0, 1, 0), Em(1, 1, 0), Em(1, 1, 1), Em(0, 1, 1));
        foreach (var (w, normal) in (ReadOnlySpan<(float, Vector3)>)[(0f, -lado), (1f, lado)])
            if (!Coberta(normal)) Comprida(w, normal, Laje, 1f, FaixaDaLaje, 1f);
        Lisa(-cima, tipo.Fundo, tom * 0.75f, Em(0, Laje, 0), Em(1, Laje, 0), Em(1, Laje, Recuo), Em(0, Laje, Recuo));
        Lisa(-cima, tipo.Fundo, tom * 0.75f, Em(0, Laje, 1 - Recuo), Em(1, Laje, 1 - Recuo), Em(1, Laje, 1), Em(0, Laje, 1));
        Comprida(Recuo, -lado, Alma, Laje, FaixaDaAlma, Laje);
        Comprida(1 - Recuo, lado, Alma, Laje, FaixaDaAlma, Laje);
        Lisa(-cima, tipo.Fundo, tom * 0.75f, Em(0, Alma, Recuo), Em(1, Alma, Recuo), Em(1, Alma, 1 - Recuo), Em(0, Alma, 1 - Recuo));
        foreach (var (a, normal, ponta) in (ReadOnlySpan<(float, Vector3, int)>)[(0f, -rumo, 0), (1f, rumo, n - 1)])
        {
            if (i != ponta) continue;
            if (!Coberta(normal))
            {
                Lisa(normal, tipo.Lado, tom * 0.9f, Em(a, Laje, 0), Em(a, Laje, 1), Em(a, 1, 1), Em(a, 1, 0));
                Lisa(normal, tipo.Lado, tom * 0.9f, Em(a, Alma, Recuo), Em(a, Alma, 1 - Recuo), Em(a, Laje, 1 - Recuo), Em(a, Laje, Recuo));
            }
            // Com coisa embaixo, a ponta já está apoiada e o apoio não caberia.
            if (c.Y > 0 && mundo.Obter(c.X, c.Y - 1, c.Z) == CatalogoBlocos.Ar) Apoio(a > 0f);
        }

        void Apoio(bool naFrente)
        {
            // No vão curto os dois apoios se encontrariam: encolhem juntos.
            var k = MathF.Min(1f, n / 2.2f);
            var dentro = naFrente ? -rumo : rumo;
            // x mede a distância da parede; y é o da célula, e encolhe puxado para a alma.
            Vector3 P(float x, float y, float w) => Em(naFrente ? 1 - x * k : x * k, Alma + (y - Alma) * k, w);
            Vector2 M(float u, float v) => new(u, FaixaDaMoldura + v * AlturaDaMoldura);
            void Caixa(float comprido, float y0, float y1, float w0, float w1, bool emPe)
            {
                foreach (var (w, normal) in (ReadOnlySpan<(float, Vector3)>)[(w0, -lado), (w1, lado)])
                {
                    // Na peça em pé a moldura gira junto.
                    var (b, d, e) = emPe ? (M(0, 1), M(1, 1), M(1, 0)) : (M(1, 1), M(1, 0), M(0, 0));
                    Talhada(normal, tom, P(0, y0, w), emPe ? M(0, 0) : M(0, 1), P(comprido, y0, w), b, P(comprido, y1, w), d, P(0, y1, w), e);
                }
                Lisa(dentro, tipo.Lado, tom * 0.9f, P(comprido, y0, w0), P(comprido, y0, w1), P(comprido, y1, w1), P(comprido, y1, w0));
                Lisa(-cima, tipo.Fundo, tom * 0.7f, P(0, y0, w0), P(comprido, y0, w0), P(comprido, y0, w1), P(0, y0, w1));
            }

            if (!peca.Forma.Escora)
            {
                // Mísula de pedra, em dois degraus.
                Caixa(0.7f, 0.1f, Alma, 0.2f, 0.8f, false);
                Caixa(0.35f, -0.2f, 0.1f, 0.2f, 0.8f, false);
                return;
            }
            // Escora de madeira: o pontalete encostado na parede e a peça inclinada.
            Caixa(0.2f, -0.45f, Alma, 0.3f, 0.7f, true);
            const float w0 = 0.33f, w1 = 0.67f;
            foreach (var (w, normal) in (ReadOnlySpan<(float, Vector3)>)[(w0, -lado), (w1, lado)])
                Talhada(normal, tom * 0.92f, P(0.2f, -0.42f, w), M(0, 1), P(0.75f, Alma, w), M(1, 1), P(1.03f, Alma, w), M(1, 0), P(0.2f, -0.14f, w), M(0, 0));
            var baixo = Vector3.Normalize(dentro * 0.82f - cima * 0.55f);
            Lisa(baixo, tipo.Lado, tom * 0.75f, P(0.2f, -0.42f, w0), P(0.75f, Alma, w0), P(0.75f, Alma, w1), P(0.2f, -0.42f, w1));
            Lisa(-baixo, tipo.Lado, tom, P(0.2f, -0.14f, w0), P(1.03f, Alma, w0), P(1.03f, Alma, w1), P(0.2f, -0.14f, w1));
        }
    }
}
