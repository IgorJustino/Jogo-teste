namespace Simulacao.Colonia;

/// <summary>Plataforma 2x2 onde o cascalho é guardado e talhado. Dois lugares são de cascalho e dois de blocos.</summary>
public sealed class Estrado
{
    public const int Lado = 2;

    public required int Id { get; init; }

    /// <summary>Canto de menor X e Z.</summary>
    public required Celula Canto { get; init; }

    public Celula[] LugaresDeCascalho => [Canto, Canto with { X = Canto.X + 1 }];
    public Celula[] LugaresDeBloco => [Canto with { Z = Canto.Z + 1 }, new(Canto.X + 1, Canto.Y, Canto.Z + 1)];
}
