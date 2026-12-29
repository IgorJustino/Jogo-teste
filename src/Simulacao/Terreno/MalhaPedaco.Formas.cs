using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

// O que as peças têm de próprio no desenho: os degraus da escada e a junta no meio das compridas.
public sealed partial class MalhaPedaco
{
    private const float LarguraDaJunta = 0.035f;
    private const float TomDaJunta = 0.3f;

    /// <summary>
    /// Desenha uma peça sozinha, sem rotação, com o meio da célula da âncora na origem.
    /// Serve para a prévia, para as obras marcadas e para as rachaduras.
    /// </summary>
    public void MontarSozinha(CatalogoBlocos catalogo, TipoForma forma, byte material, bool espelho = false)
    {
        var mundo = new Mundo(Mundo.LadoPedaco, Mundo.LadoPedaco, Mundo.LadoPedaco);
        var meio = new Celula(7, 7, 7);
        mundo.Colocar(new Peca(0, forma, material, meio, 0, espelho));
        Montar(mundo, catalogo, default);
        var origem = new Vector3(meio.X + 0.5f, meio.Y + 0.5f, meio.Z + 0.5f);
        for (var i = 0; i < Vertices.Count; i++) Vertices[i] -= origem;
    }

    /// <summary>O que há na célula esconde por completo a face vizinha? Normal aponta da célula para quem olha.</summary>
    private static bool Tapa(Mundo mundo, int x, int y, int z, Vector3 normal)
    {
        if (mundo.Obter(x, y, z) == CatalogoBlocos.Ar) return false;
        var celula = new Celula(x, y, z);
        // Cubos tapam tudo; uma peça, só pelas faces cheias daquela célula.
        if (mundo.PecaEm(celula) is not { } peca) return true;
        int nx = (int)normal.X, ny = (int)normal.Y, nz = (int)normal.Z;
        // Entre duas células da mesma peça, o miolo fica escondido.
        return peca.FechaPara(celula, nx, ny, nz) || mundo.PecaEm(new Celula(x + nx, y + ny, z + nz)) == peca;
    }

    /// <summary>Uma face da peça comprida, com metade da junta na borda em que ela continua.</summary>
    private void AdicionarComJunta(Mundo mundo, Peca peca, in Face face, (int X, int Y, int Z) c, Vector3 origem, (int X, int Y, int Z) frente, int textura, float tom)
    {
        foreach (var eixo in Eixos)
        foreach (var lado in (ReadOnlySpan<Vector3>)[eixo, -eixo])
        {
            if (Vector3.Dot(eixo, face.Normal) != 0f || mundo.PecaEm(new Celula(c.X + (int)lado.X, c.Y + (int)lado.Y, c.Z + (int)lado.Z)) != peca) continue;
            Vector3 Pedra(Vector3 p) => Vector3.Dot(p - Vector3.One / 2f, lado) > 0f ? p - lado * LarguraDaJunta : p;
            Vector3 Junta(Vector3 p) => Vector3.Dot(p - Vector3.One / 2f, lado) < 0f ? p + lado * (1f - LarguraDaJunta) : p;
            Adicionar(mundo, face, new Face(face.Normal, Pedra(face.A), Pedra(face.B), Pedra(face.C), Pedra(face.D)), origem, frente, textura, tom);
            Adicionar(mundo, face, new Face(face.Normal, Junta(face.A), Junta(face.B), Junta(face.C), Junta(face.D)), origem, frente, textura, tom * TomDaJunta);
            return;
        }
        Adicionar(mundo, face, face, origem, frente, textura, tom);
    }

    /// <summary>
    /// A célula da curva do meio-arco: topo plano, a ponta só acima do vão, e a curva embaixo.
    /// A célula maciça é desenhada como um bloco comum, com as faces que a outra não cobre.
    /// </summary>
    private void Arco(Mundo mundo, TipoBloco tipo, Peca peca, Celula c, Vector3 origem)
    {
        var (frente, direita) = Eixos2D(peca.Ponta!.Value.Lado);
        var tom = Tom(peca.Ancora.X, peca.Ancora.Y, peca.Ancora.Z);
        var curva = peca.Forma.Arco!.Curva;
        // Local: x para a direita de quem olha a ponta de fora, y para cima, z da ponta para trás.
        Vector3 Em(float x, float y, float z) => new Vector3(0.5f, y, 0.5f) + direita * (x - 0.5f) - frente * (z - 0.5f);
        bool Coberta(Vector3 n) => Tapa(mundo, c.X + (int)n.X, c.Y + (int)n.Y, c.Z + (int)n.Z, -n);

        if (!Coberta(Vector3.UnitY)) Poligono(origem, Vector3.UnitY, tipo.Topo, [Em(0, 1, 0), Em(1, 1, 0), Em(1, 1, 1), Em(0, 1, 1)], [tom, tom, tom, tom]);
        var vao = curva[0].Vao;
        if (!Coberta(frente)) Poligono(origem, frente, tipo.Lado, [Em(0, vao, 0), Em(1, vao, 0), Em(1, 1, 0), Em(0, 1, 0)], [tom * 0.8f, tom * 0.8f, tom, tom]);
        var fim = curva[^1].Z;
        if (fim < 1f && c.Y > 0 && !Coberta(-Vector3.UnitY))
            Poligono(origem, -Vector3.UnitY, tipo.Fundo, [Em(0, 0, fim), Em(1, 0, fim), Em(1, 0, 1), Em(0, 0, 1)], [tom, tom, tom, tom]);

        // A face de baixo da curva, em faixas: mais escura no fundo, onde a luz chega menos.
        for (var i = 1; i < curva.Count; i++)
        {
            var (z0, y0) = curva[i - 1];
            var (z1, y1) = curva[i];
            var normal = Vector3.Normalize(-Vector3.UnitY * (z1 - z0) + frente * (y0 - y1));
            float t0 = tom * (0.55f + 0.3f * y0), t1 = tom * (0.55f + 0.3f * y1);
            Poligono(origem, normal, tipo.Fundo, [Em(0, y0, z0), Em(1, y0, z0), Em(1, y1, z1), Em(0, y1, z1)], [t0, t0, t1, t1]);
        }

        // Os lados, recortados pela curva: em leque a partir do canto de cima e de trás, que enxerga a curva toda.
        Span<Vector3> pontos = stackalloc Vector3[curva.Count + 3];
        Span<float> brilho = stackalloc float[curva.Count + 3];
        foreach (var (lado, x) in (ReadOnlySpan<(Vector3, float)>)[(-direita, 0f), (direita, 1f)])
        {
            if (Coberta(lado)) continue;
            var n = 0;
            pontos[n++] = Em(x, 1, 1);
            pontos[n++] = Em(x, 1, 0);
            foreach (var (z, y) in curva) pontos[n++] = Em(x, y, z);
            pontos[n++] = Em(x, 0, 1);
            for (var i = 0; i < n; i++) brilho[i] = tom * (0.85f + 0.15f * (pontos[i] - origem).Y);
            Poligono(origem, lado, tipo.Lado, pontos[..n], brilho[..n]);
        }
    }

    /// <summary>Para uma direção no chão: ela mesma como frente, e a direita de quem olha para ela de fora.</summary>
    private static (Vector3 Frente, Vector3 Direita) Eixos2D((int X, int Z) lado)
    {
        var frente = new Vector3(lado.X, 0, lado.Z);
        return (frente, new Vector3(-lado.Z, 0, lado.X));
    }

    /// <summary>
    /// Coluna: fuste octogonal, com base embaixo e capitel em cima quando o vizinho daquele lado não é coluna.
    /// As placas ocupam a célula inteira.
    /// </summary>
    private void Coluna(Mundo mundo, TipoBloco tipo, Peca peca, Celula c, Vector3 origem)
    {
        var perfil = peca.Forma.Coluna!;
        var tom = Tom(c.X, c.Y, c.Z);
        bool Coberta(Vector3 n) => Tapa(mundo, c.X + (int)n.X, c.Y + (int)n.Y, c.Z + (int)n.Z, -n);
        bool Continua(int dy) => mundo.PecaEm(c with { Y = c.Y + dy })?.Forma.Coluna is not null;
        bool comBase = !Continua(-1), comCapitel = !Continua(1);
        float baixo = comBase ? perfil.Placa : 0f, alto = comCapitel ? 1f - perfil.Placa : 1f;

        if (comBase) Caixa(0f, perfil.Placa, !Coberta(-Vector3.UnitY) && c.Y > 0, true);
        if (comCapitel) Caixa(alto, 1f, true, !Coberta(Vector3.UnitY));

        // O fuste: oito faces, com a largura medida entre faces opostas.
        var raio = perfil.Fuste / 2f / MathF.Cos(MathF.PI / 8f);
        for (var i = 0; i < 8; i++)
        {
            float a0 = MathF.PI / 8f + i * MathF.PI / 4f, a1 = a0 + MathF.PI / 4f, meio = (a0 + a1) / 2f;
            Vector3 p0 = new(0.5f + raio * MathF.Cos(a0), 0, 0.5f + raio * MathF.Sin(a0)), p1 = new(0.5f + raio * MathF.Cos(a1), 0, 0.5f + raio * MathF.Sin(a1));
            var normal = new Vector3(MathF.Cos(meio), 0, MathF.Sin(meio));
            // Um lado do fuste fica mais claro, como se a luz viesse sempre do mesmo canto.
            var t = tom * (0.8f + 0.12f * (normal.X + normal.Z + 1.5f) / 3f);
            Poligono(origem, normal, tipo.Lado,
                [p0 with { Y = baixo }, p1 with { Y = baixo }, p1 with { Y = alto }, p0 with { Y = alto }], [t * 0.9f, t * 0.9f, t, t]);
        }

        // Uma placa de altura y0 a y1, com os lados que o vizinho não tapa.
        void Caixa(float y0, float y1, bool fundo, bool topo)
        {
            if (topo) Poligono(origem, Vector3.UnitY, tipo.Topo, [new(0, y1, 0), new(1, y1, 0), new(1, y1, 1), new(0, y1, 1)], [tom, tom, tom, tom]);
            if (fundo) Poligono(origem, -Vector3.UnitY, tipo.Fundo, [new(0, y0, 0), new(1, y0, 0), new(1, y0, 1), new(0, y0, 1)], [tom * 0.7f, tom * 0.7f, tom * 0.7f, tom * 0.7f]);
            foreach (ref readonly var face in Faces.AsSpan())
            {
                if (face.Normal.Y != 0 || Coberta(face.Normal)) continue;
                Vector3 Ajustar(Vector3 p) => p with { Y = p.Y > 0 ? y1 : y0 };
                Poligono(origem, face.Normal, tipo.Lado, [Ajustar(face.A), Ajustar(face.B), Ajustar(face.C), Ajustar(face.D)], [tom * 0.85f, tom * 0.85f, tom * 0.85f, tom * 0.85f]);
            }
        }
    }

    private void Escada(Mundo mundo, TipoBloco tipo, Peca peca, Vector3 origem)
    {
        var c = peca.Ancora;
        var (sx, sz) = peca.Subida!.Value;
        Vector3 frente = new(-sx, 0, -sz), direita = new(sz, 0, -sx);
        var tom = Tom(c.X, c.Y, c.Z);
        var degraus = peca.Forma.Escada!.Degraus;

        // Local: x para a direita de quem desce, y para cima, z no sentido da subida.
        Vector3 Em(float x, float y, float z) => new Vector3(0.5f, y, 0.5f) + direita * (x - 0.5f) - frente * (z - 0.5f);
        bool Coberta(Vector3 n) => Tapa(mundo, c.X + (int)n.X, c.Y + (int)n.Y, c.Z + (int)n.Z, -n);
        bool Escondido(Vector3 n) => Coberta(n) || mundo.PecaEm(new Celula(c.X + (int)n.X, c.Y, c.Z + (int)n.Z)) is { Subida: { } outra } vizinha &&
            outra == peca.Subida && vizinha.Forma.Escada == peca.Forma.Escada;

        bool paredeE = Coberta(-direita), paredeD = Coberta(direita), escondeE = Escondido(-direita), escondeD = Escondido(direita);
        // Encostado numa parede, o canto do degrau fica mais escuro.
        float e = tom * (paredeE ? 0.82f : 1f), d = tom * (paredeD ? 0.82f : 1f);

        for (var i = 0; i < degraus; i++)
        {
            float y0 = i / (float)degraus, y1 = (i + 1) / (float)degraus, z0 = y0, z1 = y1;
            var ultimo = i == degraus - 1;
            if (i > 0 || !Coberta(frente))
                Poligono(origem, frente, tipo.Lado, [Em(0, y0, z0), Em(1, y0, z0), Em(1, y1, z0), Em(0, y1, z0)], [e * 0.68f, d * 0.68f, d * 0.92f, e * 0.92f]);
            if (!ultimo || !Coberta(Vector3.UnitY))
                Poligono(origem, Vector3.UnitY, tipo.Topo, [Em(0, y1, z0), Em(1, y1, z0), Em(1, y1, z1), Em(0, y1, z1)],
                    ultimo ? [e, d, d, e] : [e, d, d * 0.78f, e * 0.78f]);
            if (!escondeE) Poligono(origem, -direita, tipo.Lado, [Em(0, 0, z0), Em(0, 0, z1), Em(0, y1, z1), Em(0, y1, z0)], [tom * 0.85f, tom * 0.85f, tom, tom]);
            if (!escondeD) Poligono(origem, direita, tipo.Lado, [Em(1, 0, z0), Em(1, 0, z1), Em(1, y1, z1), Em(1, y1, z0)], [tom * 0.85f, tom * 0.85f, tom, tom]);
        }
        if (!Coberta(-frente)) Poligono(origem, -frente, tipo.Lado, [Em(0, 0, 1), Em(1, 0, 1), Em(1, 1, 1), Em(0, 1, 1)], [tom * 0.85f, tom * 0.85f, tom, tom]);
        if (c.Y > 0 && !Coberta(-Vector3.UnitY)) Poligono(origem, -Vector3.UnitY, tipo.Fundo, [Em(0, 0, 0), Em(1, 0, 0), Em(1, 0, 1), Em(0, 0, 1)], [tom, tom, tom, tom]);
    }
}
