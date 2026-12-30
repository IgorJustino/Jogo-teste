using System.Collections.Generic;
using Godot;

namespace Jogo;

/// <summary>
/// A árvore-mãe e a semente dela, que são o desenho do Coração. O arquivo arvore.glb é gerado por ferramentas/arvore.py,
/// com a árvore já no lugar em relação ao canto do posto.
/// </summary>
public static class ArvoreMae
{
    private static readonly (Dictionary<string, Mesh> Malhas, Dictionary<string, Transform3D> Lugares) Arquivo = ModelosArmazem.Abrir("arvore");

    /// <summary>Tronco, enfeites e copa. A semente é outra malha, porque brilha e pode ser levada.</summary>
    public static ArrayMesh Arvore { get; } = (ArrayMesh)Arquivo.Malhas["Arvore"];

    /// <summary>A semente, com a origem no meio dela.</summary>
    public static ArrayMesh Semente { get; } = (ArrayMesh)Arquivo.Malhas["Semente"];

    /// <summary>Onde fica o meio da semente, no oco do tronco, e o tamanho dela ali.</summary>
    public static Vector3 NoOco { get; } = Arquivo.Lugares["LugarSemente"].Origin;
    public static float TamanhoNoOco { get; } = Arquivo.Lugares["LugarSemente"].Basis.Scale.X;
}
