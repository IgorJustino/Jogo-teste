using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>
/// Monta a malha (triângulos) de um pedaço, só com as faces que encostam no ar.
/// Reutilize a mesma instância: as listas são mantidas para evitar alocações.
/// </summary>
public sealed partial class MalhaPedaco
{
    private readonly record struct Face(Vector3 Normal, Vector3 A, Vector3 B, Vector3 C, Vector3 D);

    // Vértices em sentido horário vistos de fora: é assim que a Godot reconhece a frente.
    private static readonly Face[] Faces =
    [
        new(new(0, 1, 0), new(0, 1, 0), new(1, 1, 0), new(1, 1, 1), new(0, 1, 1)),
        new(new(0, -1, 0), new(0, 0, 1), new(1, 0, 1), new(1, 0, 0), new(0, 0, 0)),
        new(new(1, 0, 0), new(1, 0, 0), new(1, 0, 1), new(1, 1, 1), new(1, 1, 0)),
        new(new(-1, 0, 0), new(0, 0, 0), new(0, 1, 0), new(0, 1, 1), new(0, 0, 1)),
        new(new(0, 0, 1), new(0, 0, 1), new(0, 1, 1), new(1, 1, 1), new(1, 0, 1)),
        new(new(0, 0, -1), new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0)),
    ];

    public List<Vector3> Vertices { get; } = [];
    public List<Vector3> Normais { get; } = [];

    /// <summary>X é a posição da textura no catálogo; Y é o brilho, de 0 a 1.</summary>
    public List<Vector2> TexturaEBrilho { get; } = [];

    /// <summary>
    /// Lugar do vértice dentro da peça, para o visual desenhar a borda só onde ela acaba: X e Y na face, em blocos;
    /// Z é a largura da face mais 8 vezes a altura; W é a semente da peça, de 0 a 1, que também varia o matiz.
    /// Sem borda, X, Y e Z são zero; fora da pedra talhada, W também. Com Z negativo, a face é de uma peça que não é caixa:
    /// X e Y são o lugar no plano dela, as bordas estão em Quinas e Z sem o sinal é o tamanho do chanfro, sendo 1 o do bloco.
    /// </summary>
    public List<Vector4> NaPeca { get; } = [];

    public List<int> Indices { get; } = [];

    // A do bloco que está sendo desenhado.
    private float _semente;

    public void Montar(Mundo mundo, CatalogoBlocos catalogo, PosicaoPedaco pedaco)
    {
        Vertices.Clear();
        Normais.Clear();
        TexturaEBrilho.Clear();
        NaPeca.Clear();
        Indices.Clear();
        foreach (var lista in Quinas) lista.Clear();

        const int lado = Mundo.LadoPedaco;
        for (var ly = 0; ly < lado; ly++)
        for (var lz = 0; lz < lado; lz++)
        for (var lx = 0; lx < lado; lx++)
        {
            int x = pedaco.X * lado + lx, y = pedaco.Y * lado + ly, z = pedaco.Z * lado + lz;
            var bloco = mundo.Obter(x, y, z);
            if (bloco == CatalogoBlocos.Ar) continue;

            var tipo = catalogo[bloco];
            var peca = mundo.PecaEm(new Celula(x, y, z));
            _semente = tipo.BordaDaPeca ? Semente(peca?.Ancora ?? new Celula(x, y, z)) : 0f;
            if (tipo.BordaDaPeca && peca is not null && TemQuinasProprias(peca))
            {
                ComecarQuinas(new Vector3(lx, ly, lz));
                Desenhar(mundo, catalogo, tipo, peca, (x, y, z), (lx, ly, lz));
                TerminarQuinas(mundo, peca, new Celula(x, y, z));
            }
            else Desenhar(mundo, catalogo, tipo, peca, (x, y, z), (lx, ly, lz));
        }
        if (Quinas[0].Count > 0)
            foreach (var lista in Quinas)
                while (lista.Count < Vertices.Count) lista.Add(default);
    }

    /// <summary>Desenha uma célula cheia: x, y, z é o lugar no mapa; lx, ly, lz, no pedaço.</summary>
    private void Desenhar(Mundo mundo, CatalogoBlocos catalogo, TipoBloco tipo, Peca? peca, (int, int, int) noMapa, (int, int, int) noPedaco)
    {
        var (x, y, z) = noMapa;
        var (lx, ly, lz) = noPedaco;
        if (peca?.Forma.Viga is not null)
        {
            Viga(mundo, tipo, peca, new Celula(x, y, z), new Vector3(lx, ly, lz));
            return;
        }
        if (peca?.Forma.Desenho is not null)
        {
            Desenhado(tipo, peca, new Celula(x, y, z), new Vector3(lx, ly, lz));
            return;
        }
        if (peca?.Subida is not null)
        {
            Escada(mundo, tipo, peca, new Vector3(lx, ly, lz));
            return;
        }
        if (peca?.Forma.Coluna is not null)
        {
            Coluna(mundo, tipo, peca, new Celula(x, y, z), new Vector3(lx, ly, lz));
            return;
        }
        if (peca is { Forma: var forma } && (forma.Ameia is not null || forma.Parapeito is not null || forma.MaoFrancesa is not null))
        {
            var c = new Celula(x, y, z);
            var origem = new Vector3(lx, ly, lz);
            if (forma.Ameia is not null) Ameia(mundo, tipo, peca, c, origem);
            else if (forma.Parapeito is not null) Parapeito(mundo, tipo, peca, c, origem);
            else MaoFrancesa(mundo, tipo, peca, c, origem);
            return;
        }
        if (peca?.Ponta is { } ponta && ponta.Celula == new Celula(x, y, z))
        {
            Arco(mundo, tipo, peca, ponta.Celula, new Vector3(lx, ly, lz));
            return;
        }
        foreach (ref readonly var face in Faces.AsSpan())
        {
            int fx = x + (int)face.Normal.X, fy = y + (int)face.Normal.Y, fz = z + (int)face.Normal.Z;
            // O fundo do mapa nunca é visto.
            if (fy < 0 || Tapa(mundo, fx, fy, fz, -face.Normal)) continue;

            var textura = face.Normal.Y > 0 ? tipo.Topo : face.Normal.Y < 0 ? tipo.Fundo : tipo.Lado;
            if (peca is not null)
            {
                Adicionar(mundo, face, face, new Vector3(lx, ly, lz), (fx, fy, fz), textura, Tom(tipo, peca.Ancora));
                Localizar(tipo, peca, new Celula(x, y, z), face);
                continue;
            }
            var desenho = tipo.Chanfro > 0f ? Encolher(mundo, face, (x, y, z), tipo.Chanfro) : face;
            Adicionar(mundo, face, desenho, new Vector3(lx, ly, lz), (fx, fy, fz), textura, Tom(tipo, new Celula(x, y, z)));
            Localizar(tipo, null, new Celula(x, y, z), face);
        }
        if (tipo.Chanfro > 0f && peca is null) Chanfrar(mundo, catalogo, tipo, (x, y, z), new Vector3(lx, ly, lz));
    }

    private void Adicionar(Mundo mundo, in Face face, in Face desenho, Vector3 origem, (int X, int Y, int Z) frente, int textura, float tom)
    {
        var inicio = Vertices.Count;
        var a = Luz(mundo, face.Normal, face.A, frente);
        var b = Luz(mundo, face.Normal, face.B, frente);
        var c = Luz(mundo, face.Normal, face.C, frente);
        var d = Luz(mundo, face.Normal, face.D, frente);

        Vertices.Add(origem + desenho.A);
        Vertices.Add(origem + desenho.B);
        Vertices.Add(origem + desenho.C);
        Vertices.Add(origem + desenho.D);
        TexturaEBrilho.Add(new Vector2(textura, a * tom));
        TexturaEBrilho.Add(new Vector2(textura, b * tom));
        TexturaEBrilho.Add(new Vector2(textura, c * tom));
        TexturaEBrilho.Add(new Vector2(textura, d * tom));
        for (var i = 0; i < 4; i++) Normais.Add(face.Normal);

        // Corta o quadrado pela diagonal mais clara, para o sombreamento ficar simétrico.
        var desvio = a + c >= b + d ? 0 : 1;
        Indices.Add(inicio + desvio);
        Indices.Add(inicio + desvio + 1);
        Indices.Add(inicio + desvio + 2);
        Indices.Add(inicio + desvio);
        Indices.Add(inicio + desvio + 2);
        Indices.Add(inicio + (desvio + 3) % 4);
    }

    /// <summary>Diz onde os quatro vértices recém-criados ficam na face da peça inteira. A direção é a da textura no terreno.</summary>
    private void Localizar(TipoBloco tipo, Peca? peca, Celula c, in Face face)
    {
        if (!tipo.BordaDaPeca || _recolhendo)
        {
            // Na metade maciça do meio-arco, a face segue junto com as da curva.
            if (_recolhendo) _recortes.Add(new Recorte(GuardarFace(face.Normal, [face.A, face.B, face.C, face.D]), Vertices.Count - 4, 4));
            for (var i = 0; i < 4; i++) NaPeca.Add(new Vector4(0f, 0f, 0f, _semente));
            return;
        }
        Celula de = c, ate = c;
        if (peca is not null)
            for (var i = 0; i < peca.Celulas.Count; i++)
            {
                var p = peca.Celulas[i];
                de = new Celula(Math.Min(de.X, p.X), Math.Min(de.Y, p.Y), Math.Min(de.Z, p.Z));
                ate = new Celula(Math.Max(ate.X, p.X), Math.Max(ate.Y, p.Y), Math.Max(ate.Z, p.Z));
            }
        var lado = new Vector3(ate.X - de.X + 1, ate.Y - de.Y + 1, ate.Z - de.Z + 1);
        var tamanho = face.Normal.Y != 0 ? new Vector2(lado.X, lado.Z) : new Vector2(face.Normal.X != 0 ? lado.Z : lado.X, lado.Y);
        foreach (var canto in (ReadOnlySpan<Vector3>)[face.A, face.B, face.C, face.D])
        {
            var p = canto + new Vector3(c.X - de.X, c.Y - de.Y, c.Z - de.Z);
            var (u, v) = face.Normal.Y != 0 ? (p.X, p.Z) : (face.Normal.X != 0 ? p.Z : p.X, lado.Y - p.Y);
            NaPeca.Add(new Vector4(u, v, tamanho.X + 8f * tamanho.Y, _semente));
        }
    }

    /// <summary>Oclusão de ambiente: escurece o canto cercado por blocos, o que dá leitura aos degraus.</summary>
    private static float Luz(Mundo mundo, Vector3 normal, Vector3 canto, (int X, int Y, int Z) frente)
    {
        int sx = canto.X > 0 ? 1 : -1, sy = canto.Y > 0 ? 1 : -1, sz = canto.Z > 0 ? 1 : -1;
        bool Cheio(int dx, int dy, int dz) =>
            mundo.Obter(frente.X + dx, frente.Y + dy, frente.Z + dz) != CatalogoBlocos.Ar;

        bool lado1, lado2, diagonal;
        if (normal.Y != 0) (lado1, lado2, diagonal) = (Cheio(sx, 0, 0), Cheio(0, 0, sz), Cheio(sx, 0, sz));
        else if (normal.X != 0) (lado1, lado2, diagonal) = (Cheio(0, sy, 0), Cheio(0, 0, sz), Cheio(0, sy, sz));
        else (lado1, lado2, diagonal) = (Cheio(sx, 0, 0), Cheio(0, sy, 0), Cheio(sx, sy, 0));

        var cercado = lado1 && lado2 ? 3 : (lado1 ? 1 : 0) + (lado2 ? 1 : 0) + (diagonal ? 1 : 0);
        return 1f - cercado * 0.15f;
    }

    // Pequena diferença de tom, para dar para contar os blocos sem desenhar contorno.
    // A pedra talhada varia o dobro, para o muro não parecer uma placa só; no terreno, isso viraria um xadrez.
    private static float Tom(TipoBloco tipo, Celula c) =>
        1f - (1f - (Sorte(c.X, c.Y, c.Z) >> 8 & 15) / 15f) * (tipo.BordaDaPeca ? 0.12f : 0.06f);

    private static float Semente(Celula c) => (Sorte(c.X, c.Y, c.Z) >> 12 & 1023) / 1024f;

    private static uint Sorte(int x, int y, int z) => unchecked((uint)(x * 73856093 ^ y * 19349663 ^ z * 83492791));
}
