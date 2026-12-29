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
        }
        foreach (var (face, x, y, z) in Lados)
            if (forma.Cheias.HasFlag(face)) _cheias.Add(Girar(new Celula(x, y, z), rot, espelho));
        Celulas = forma.Celulas.Select(local =>
        {
            var d = Girar(local, rot, espelho);
            return new Celula(ancora.X + d.X, ancora.Y + d.Y, ancora.Z + d.Z);
        }).ToArray();
    }

    private static readonly (Faces Face, int X, int Y, int Z)[] Lados =
        [(Faces.Cima, 0, 1, 0), (Faces.Baixo, 0, -1, 0), (Faces.Norte, 0, 0, -1), (Faces.Sul, 0, 0, 1), (Faces.Leste, 1, 0, 0), (Faces.Oeste, -1, 0, 0)];

    private readonly List<Celula> _cheias = [];

    /// <summary>Do lado (x, y, z) do mapa, já com a rotação, a peça fecha a face inteira?</summary>
    public bool FechaPara(int x, int y, int z) => _cheias.Contains(new Celula(x, y, z));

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
