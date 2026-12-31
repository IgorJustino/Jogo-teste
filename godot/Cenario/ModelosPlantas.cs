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
        if (tipo.StartsWith(RochaDeMinerio))
        {
            var partes = tipo[RochaDeMinerio.Length..].Split('_');
            RochaComMinerio(m, detalhe, partes[0], int.Parse(partes[1]));
            return m.Terminar();
        }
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

    private const string RochaDeMinerio = "base:rocha_";

    // Os blocos de pedra de cada tamanho: meio, raio e semente da forma. O tamanho é quanto minério ainda resta.
    private static readonly System.Collections.Generic.Dictionary<int, (Vector3 Meio, Vector3 Raio, int Forma)[]> Partes = new()
    {
        [50] = [(new(0, 0.62f, 0), new(0.62f, 0.86f, 0.56f), 11), (new(0.46f, 0.32f, 0.26f), new(0.38f, 0.46f, 0.36f), 5), (new(-0.42f, 0.26f, 0.3f), new(0.34f, 0.38f, 0.32f), 7), (new(-0.2f, 0.24f, -0.46f), new(0.36f, 0.34f, 0.3f), 3)],
        [40] = [(new(0, 0.5f, 0), new(0.6f, 0.66f, 0.55f), 11), (new(0.46f, 0.3f, 0.26f), new(0.36f, 0.42f, 0.35f), 5), (new(-0.42f, 0.24f, 0.3f), new(0.32f, 0.34f, 0.3f), 7), (new(-0.2f, 0.16f, -0.5f), new(0.24f, 0.2f, 0.2f), 3)],
        [30] = [(new(-0.04f, 0.38f, 0), new(0.55f, 0.5f, 0.5f), 11), (new(0.44f, 0.22f, 0.24f), new(0.32f, 0.3f, 0.3f), 5), (new(-0.46f, 0.12f, 0.34f), new(0.18f, 0.16f, 0.18f), 7)],
        [20] = [(new(0, 0.32f, 0), new(0.44f, 0.46f, 0.4f), 13), (new(0.34f, 0.14f, 0.2f), new(0.22f, 0.22f, 0.2f), 5)],
        [10] = [(new(0, 0.2f, 0), new(0.3f, 0.3f, 0.27f), 17)],
    };

    /// <summary>A mesma rocha, com pepitas do metal saindo da pedra. Minerada, ela encolhe de 10 em 10 até quebrar.</summary>
    private static void RochaComMinerio(ConstrutorMalha m, int detalhe, string metal, int resta)
    {
        var pedra = new Color("7d7c7a");
        // O cobre bruto tem verde da ferrugem e o metal alaranjado por baixo.
        var (cor, outra) = metal switch
        {
            "cobre" => (new Color("35b58b"), new Color("d9783f")),
            "ferro" => (new Color("c25a26"), new Color("8a3f22")),
            _ => (new Color("d5dee6"), new Color("aab6c2")),
        };
        foreach (var (meio, raio, forma) in Partes[resta])
        {
            m.Bola(meio, raio, detalhe == 0 && raio.Y > 0.3f ? 2 : 1, 0.24f, forma, pedra.Darkened(0.28f), pedra.Lightened(0.14f), true);
            // Cachos em espiral em volta da pedra, por todos os lados, menos embaixo: um pedaço maior e dois encostados nele.
            var cachos = Mathf.Max(3, Mathf.RoundToInt((raio.X + raio.Y) * 6.5f));
            for (var i = 0; i < cachos; i++)
            {
                var y = 0.92f - 1.15f * (i + 0.5f) / cachos;
                var ang = i * 2.4f + forma;
                for (var k = 0; k < (detalhe == 2 ? 1 : 3); k++)
                {
                    var (a, h) = (ang + (k == 0 ? 0f : k == 1 ? 0.34f : -0.2f), y + (k == 0 ? 0f : k == 1 ? 0.1f : -0.2f));
                    var fora = new Vector3(Mathf.Cos(a) * Mathf.Sqrt(1f - h * h), h, Mathf.Sin(a) * Mathf.Sqrt(1f - h * h));
                    var t = (k == 0 ? 0.13f : 0.08f) * (0.8f + 0.12f * ((i * 7 + forma + k) % 5));
                    var achatada = new Vector3(t * (1f + 0.3f * (i % 2)), t * (1.3f - 0.5f * (i % 2)), t);
                    var tom = (i + k) % 4 == 3 ? outra : cor;
                    m.Bola(meio + fora * raio * 0.88f, achatada, 0, 0.42f, i * 3 + k + forma, tom.Darkened(0.35f), tom.Lightened(0.22f), true);
                }
            }
        }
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
