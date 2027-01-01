using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>
/// Bloco de construção com formato próprio. É uma coisa só, mesmo ocupando várias células: entra e sai inteiro.
/// Cubos simples e terreno não têm peça; deles, o mundo guarda só o material.
/// </summary>
public sealed class Peca
{
    public int Id { get; }
    public TipoForma Forma { get; }
    public byte Material { get; }
    public Celula Ancora { get; }

    /// <summary>Quartos de volta no sentido horário, visto de cima. Em 0, o comprimento cresce para o sul (z maior).</summary>
    public int Rot { get; }
    public bool Espelho { get; }

    /// <summary>Nas escadas, por onde se sobe vindo de baixo: um ou dois passos de X ou Z. Vazia nas outras formas.</summary>
    public IReadOnlyList<(int X, int Z)> Entradas { get; } = [];

    /// <summary>Nas escadas, os lados do alto: sair por um deles é andar no sentido do passo.</summary>
    public IReadOnlyList<(int X, int Z)> Saidas { get; } = [];

    /// <summary>Nas escadas, para que lado se sobe: um passo de X ou Z. Null nas outras formas.</summary>
    public (int X, int Z)? Subida { get; }

    /// <summary>As células que ela ocupa no mapa, na ordem em que a forma as descreve.</summary>
    public IReadOnlyList<Celula> Celulas { get; }

    public Peca(int id, TipoForma forma, byte material, Celula ancora, int rot = 0, bool espelho = false)
    {
        if (material == CatalogoBlocos.Ar) throw new ArgumentException($"A peça '{forma.Id}' precisa de um material.");
        if (rot is < 0 or > 3 || (rot != 0 && !forma.Rotaciona)) throw new ArgumentException($"A forma '{forma.Id}' não aceita a rotação {rot}.");
        if (espelho && !forma.Espelha) throw new ArgumentException($"A forma '{forma.Id}' não tem versão espelhada.");
        (Id, Forma, Material, Ancora, Rot, Espelho) = (id, forma, material, ancora, rot, espelho);
        if (forma.Escada is not null)
        {
            var passo = Girar(new Celula(0, 0, 1), rot, false);
            Subida = (passo.X, passo.Z);
            // A de canto sobe para o sul e para o oeste; a caracol entra pelo norte e sai pelo leste.
            var segundo = Girar(new Celula(forma.Desenho == "caracol" ? 1 : -1, 0, 0), rot, false);
            (Entradas, Saidas) = forma.Desenho switch
            {
                "canto_fora" or "canto_dentro" => ([(passo.X, passo.Z), (segundo.X, segundo.Z)], [(passo.X, passo.Z), (segundo.X, segundo.Z)]),
                "caracol" => (new (int, int)[] { (passo.X, passo.Z) }, new (int, int)[] { (segundo.X, segundo.Z) }),
                _ => (new (int, int)[] { (passo.X, passo.Z) }, new (int, int)[] { (passo.X, passo.Z) }),
            };
        }
        Celulas = forma.Celulas.Select(local =>
        {
            var d = Girar(local, rot, espelho);
            return new Celula(ancora.X + d.X, ancora.Y + d.Y, ancora.Z + d.Z);
        }).ToArray();
        for (var i = 0; i < Celulas.Count; i++)
        foreach (var (face, x, y, z) in Lados)
            if (forma.CheiasDe(i).HasFlag(face)) _cheias.Add((Celulas[i], Girar(new Celula(x, y, z), rot, espelho)));
        if (forma.Arco is not null)
        {
            var ponta = Girar(new Celula(0, 0, -1), rot, false);
            Ponta = (Celulas[0], (ponta.X, ponta.Z));
        }
        if (forma.MaoFrancesa is not null)
        {
            var presa = Girar(new Celula(0, 0, 1), rot, false);
            Presa = (presa.X, presa.Z);
        }
        if (forma.Viga is not null)
        {
            var eixo = Girar(new Celula(0, 0, 1), rot, false);
            Eixo = (eixo.X, eixo.Z);
        }
        foreach (var (face, x, y, z) in Lados)
            if (forma.SoNoApoio.HasFlag(face)) _soNoApoio.Add(Girar(new Celula(x, y, z), rot, espelho));
    }

    /// <summary>Na viga, o passo de X ou Z da primeira célula para a última. Null nas outras formas.</summary>
    public (int X, int Z)? Eixo { get; }

    /// <summary>Na mão-francesa, o lado do muro em que ela se prende. Null nas outras formas.</summary>
    public (int X, int Z)? Presa { get; }

    /// <summary>A face da célula no sentido (x, z) é a que prende a mão-francesa no muro?</summary>
    public bool PresaPara(int x, int z) => Presa == (x, z);

    private readonly List<Celula> _soNoApoio = [];

    /// <summary>A face do lado (x, y, z) do mapa tapa por completo o vizinho no desenho? Só se for cheia e não for só de apoio.</summary>
    public bool TapaPara(Celula celula, int x, int y, int z) => FechaPara(celula, x, y, z) && (_soNoApoio.Count == 0 || !_soNoApoio.Contains(new Celula(x, y, z)));

    /// <summary>No meio-arco, a célula da curva e para que lado a ponta olha. Null nas outras formas.</summary>
    public (Celula Celula, (int X, int Z) Lado)? Ponta { get; }

    /// <summary>A face da célula no sentido (x, z) é a ponta de um meio-arco?</summary>
    public bool PontaPara(Celula celula, int x, int z) => Ponta is { } p && p.Celula == celula && p.Lado == (x, z);

    private static readonly (Faces Face, int X, int Y, int Z)[] Lados =
        [(Faces.Cima, 0, 1, 0), (Faces.Baixo, 0, -1, 0), (Faces.Norte, 0, 0, -1), (Faces.Sul, 0, 0, 1), (Faces.Leste, 1, 0, 0), (Faces.Oeste, -1, 0, 0)];

    private readonly List<(Celula Celula, Celula Lado)> _cheias = [];

    /// <summary>Nesta célula da peça, do lado (x, y, z) do mapa, já com a rotação, a face está fechada por inteiro?</summary>
    public bool FechaPara(Celula celula, int x, int y, int z) => _cheias.Contains((celula, new Celula(x, y, z)));

    /// <summary>Leva uma célula da forma para o deslocamento no mapa: primeiro espelha leste com oeste, depois gira.</summary>
    public static Celula Girar(Celula local, int rot, bool espelho)
    {
        var x = espelho ? -local.X : local.X;
        return rot switch
        {
            0 => new(x, local.Y, local.Z),
            1 => new(-local.Z, local.Y, x),
            2 => new(-x, local.Y, -local.Z),
            3 => new(local.Z, local.Y, -x),
            _ => throw new ArgumentOutOfRangeException(nameof(rot)),
        };
    }
}
