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
        // As formas ainda sem desenho próprio aparecem como cubos, e cubos tapam tudo.
        return mundo.PecaEm(new Celula(x, y, z)) is not { Subida: not null } escada || escada.FechaPara((int)normal.X, (int)normal.Y, (int)normal.Z);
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
