using System.Collections.Generic;
using Godot;

namespace Jogo;

/// <summary>
/// Bancada de corda e tecido, de ferramentas/corda.py. A origem é o lugar de quem trabalha, e cada peça que gira
/// já vem com a origem no próprio eixo. O arquivo tem 2 unidades por bloco, como o do armazém.
/// </summary>
public static class ModelosBancada
{
    private static readonly (Dictionary<string, Mesh> Malhas, Dictionary<string, Transform3D> Lugares) Arquivo = ModelosArmazem.Abrir("bancada");

    /// <summary>Do espaço do arquivo para o do posto, que começa no canto dele.</summary>
    public static readonly Transform3D NoPosto = new(Basis.FromScale(Vector3.One * ModelosArmazem.Escala), new Vector3(1.5f, 0f, 1.5f));

    /// <summary>O que não se move, com a origem no canto do posto.</summary>
    public static ArrayMesh Parado { get; } = ModelosArmazem.Juntar([(Arquivo.Malhas["Parado"], NoPosto)]);

    /// <summary>Rolo de pano deitado no chão.</summary>
    public static ArrayMesh Tecido { get; } = ModelosArmazem.Juntar([(Arquivo.Malhas["Tecido"], new Transform3D(Basis.FromScale(Vector3.One * 0.4f), new Vector3(0f, 0.15f, 0f)))]);

    public static Mesh Peca(string nome) => Arquivo.Malhas[nome];
    public static Vector3 Lugar(string nome) => Arquivo.Lugares[nome].Origin;
}
