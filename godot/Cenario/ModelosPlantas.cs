using System;
using Godot;

namespace Jogo;

/// <summary>
/// Modelos originais das plantas pequenas e das rochas, feitos por código; as árvores estão em ModelosArvores. O detalhe vai de 0 (perto) a 2 (longe).
/// A cor fica nos vértices, em 3 ou 4 tons por material.
/// </summary>
public static class ModelosPlantas
{
    /// <summary>A terra revolvida embaixo do que foi plantado. Não é uma planta: só aparece junto com uma.</summary>
    public const string Canteiro = "canteiro";

    public static ArrayMesh Criar(string tipo, int detalhe)
    {
        var m = new ConstrutorMalha();
        switch (tipo)
        {
            case "base:rocha": Rocha(m, detalhe); break;
            case "base:batateira" or "base:batateira_plantada": Batateira(m, detalhe); break;
            default: throw new ArgumentException($"Planta sem modelo: '{tipo}'.");
        }
        return m.Terminar();
    }

    // 1 bloco; a escala leva até 2.
    private static void Rocha(ConstrutorMalha m, int detalhe)
    {
        var cor = new Color("85878a");
        m.Bola(new Vector3(0, 0.36f, 0), new Vector3(0.52f, 0.6f, 0.46f), detalhe == 0 ? 2 : 1, 0.3f, 11, cor.Darkened(0.25f), cor.Lightened(0.12f), true);
        if (detalhe < 2)
            m.Bola(new Vector3(0.42f, 0.14f, 0.25f), new Vector3(0.24f, 0.25f, 0.22f), 1, 0.3f, 5, cor.Darkened(0.25f), cor.Lightened(0.08f), true);
    }

    /// <summary>Um bloco de terra arada, com leiras que emendam no vizinho. Vem de horta.glb, gerado por ferramentas/horta.py.</summary>
    public static Mesh TerraArada { get; } = ModelosArmazem.Abrir("horta").Malhas["Canteiro"];

    /// <summary>A imagem da terra, com a cor dos vértices por cima.</summary>
    public static StandardMaterial3D MaterialDaTerra { get; } = new()
    {
        VertexColorUseAsAlbedo = true,
        AlbedoTexture = ((BaseMaterial3D)TerraArada.SurfaceGetMaterial(0)).AlbedoTexture,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
        Roughness = 1f,
        MetallicSpecular = 0.1f,
    };

    // Folhas largas e azuladas em volta de duas batatas que despontam da terra, com o miolo de cristal à mostra.
    private static void Batateira(ConstrutorMalha m, int detalhe)
    {
        var folha = new Color("4f8f6e");
        var folhas = detalhe == 0 ? 9 : 5;
        for (var i = 0; i < folhas; i++)
        {
            var ang = i * Mathf.Tau / folhas + 0.3f * (i % 2);
            var fora = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            var meio = fora * 0.22f + Vector3.Up * (0.42f + 0.1f * (i % 2));
            m.Tronco(fora * 0.05f, meio, 0.02f, 0.015f, 3, folha.Darkened(0.3f), folha.Darkened(0.2f));
            m.Folha(meio - fora * 0.06f, meio + fora * 0.34f + Vector3.Down * 0.14f, 0.3f, folha.Darkened(0.2f), folha.Lightened(0.18f));
        }
        Geodo(m, new Vector3(0.24f, 0.08f, 0.22f), 0.15f, 1);
        Geodo(m, new Vector3(-0.27f, 0.07f, 0.12f), 0.13f, 2);
    }

    /// <summary>Uma batata-geodo: casca de pedra, com cristais claros saindo por cima.</summary>
    internal static void Geodo(ConstrutorMalha m, Vector3 centro, float raio, int semente)
    {
        var casca = new Color("8a8378");
        var cristal = new Color("7fe3ff");
        m.Bola(centro, new Vector3(raio * 1.25f, raio * 0.9f, raio), 1, 0.12f, semente, casca.Darkened(0.3f), casca.Lightened(0.1f), true);
        for (var i = 0; i < 3; i++)
        {
            var ang = i * 2.1f + semente;
            var pe = centro + new Vector3(Mathf.Cos(ang) * raio * 0.35f, raio * 0.6f, Mathf.Sin(ang) * raio * 0.35f);
            m.Tronco(pe, pe + new Vector3(Mathf.Cos(ang) * raio * 0.3f, raio * 0.75f, Mathf.Sin(ang) * raio * 0.3f), raio * 0.28f, 0.002f, 4, cristal.Lightened(0.25f), cristal.Darkened(0.1f));
        }
    }
}
