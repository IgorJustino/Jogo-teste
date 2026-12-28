using System;
using Godot;

namespace Jogo;

/// <summary>
/// Modelos originais das plantas, feitos por código. O detalhe vai de 0 (perto) a 2 (longe).
/// A cor fica nos vértices, em 3 ou 4 tons por material.
/// </summary>
public static class ModelosPlantas
{
    private static readonly Color Casca = new("6b4a32");
    private static readonly Color CascaEscura = new("523724");

    /// <summary>A terra revolvida embaixo do que foi plantado. Não é uma planta: só aparece junto com uma.</summary>
    public const string Canteiro = "canteiro";

    public static ArrayMesh Criar(string tipo, int detalhe)
    {
        var m = new ConstrutorMalha();
        switch (tipo)
        {
            case "base:pinheiro": Pinheiro(m, detalhe); break;
            case "base:carvalho": Carvalho(m, detalhe); break;
            case "base:rocha": Rocha(m, detalhe); break;
            case "base:arbusto": Arbusto(m, detalhe); break;
            case "base:flor_amarela": Flor(m, new Color("d9a441"), detalhe); break;
            case "base:flor_rosa": Flor(m, new Color("b5546a"), detalhe); break;
            case "base:tufo": Tufo(m, detalhe); break;
            case "base:batateira" or "base:batateira_plantada": Batateira(m, detalhe); break;
            case Canteiro: TerraArada(m); break;
            default: throw new ArgumentException($"Planta sem modelo: '{tipo}'.");
        }
        return m.Terminar();
    }

    // 8 blocos de altura, copa com 3 de diâmetro.
    private static void Pinheiro(ConstrutorMalha m, int detalhe)
    {
        var lados = detalhe switch { 0 => 12, 1 => 8, _ => 5 };
        var saias = detalhe switch { 0 => 6, 1 => 4, _ => 2 };
        var cor = new Color("3f5e3a");
        m.Tronco(Vector3.Zero, new Vector3(0, 3f, 0), 0.26f, 0.16f, detalhe == 0 ? 7 : 4, Casca, CascaEscura);
        for (var i = 0; i < saias; i++)
        {
            var t = i / (float)saias;
            var baixo = 1.5f + t * 5.1f;
            var alto = i == saias - 1 ? 8f : baixo + 6.5f / saias + 0.9f;
            m.Saia(baixo, alto, Mathf.Lerp(1.5f, 0.55f, t), lados, i * 0.7f, cor.Darkened(0.28f), cor.Lightened(0.05f + t * 0.1f));
        }
    }

    // 5,5 blocos de altura, copa com 5 de diâmetro.
    private static void Carvalho(ConstrutorMalha m, int detalhe)
    {
        var cor = new Color("6e8436");
        var lados = detalhe == 0 ? 8 : 5;
        m.Tronco(Vector3.Zero, new Vector3(0.1f, 2.6f, 0), 0.42f, 0.26f, lados, Casca, CascaEscura);
        if (detalhe < 2)
        {
            m.Tronco(new Vector3(0.1f, 1.9f, 0), new Vector3(1.3f, 3.2f, 0.3f), 0.18f, 0.1f, 4, Casca, CascaEscura);
            m.Tronco(new Vector3(0.1f, 2.1f, 0), new Vector3(-1.1f, 3.3f, -0.5f), 0.17f, 0.1f, 4, Casca, CascaEscura);
        }

        if (detalhe == 2)
        {
            m.Bola(new Vector3(0, 3.8f, 0), new Vector3(2.4f, 1.7f, 2.4f), 1, 0.12f, 3, cor.Darkened(0.3f), cor.Lightened(0.12f));
            return;
        }

        var divisoes = detalhe == 0 ? 2 : 1;
        ReadOnlySpan<(Vector3 Centro, float Raio)> copas =
        [
            (new(0, 4.05f, 0), 1.45f), (new(1.2f, 3.5f, 0.35f), 1.25f), (new(-1.15f, 3.6f, -0.45f), 1.3f), (new(0.2f, 3.45f, -1.25f), 1.2f),
        ];
        for (var i = 0; i < copas.Length; i++)
        {
            var raio = copas[i].Raio;
            m.Bola(copas[i].Centro, new Vector3(raio, raio * 0.92f, raio), i == 0 ? divisoes : Math.Min(divisoes, detalhe == 0 ? 2 : 1),
                0.12f, i, cor.Darkened(0.32f), cor.Lightened(0.06f + 0.05f * (i % 3)));
        }
    }

    // 1 bloco; a escala leva até 2.
    private static void Rocha(ConstrutorMalha m, int detalhe)
    {
        var cor = new Color("85878a");
        m.Bola(new Vector3(0, 0.36f, 0), new Vector3(0.52f, 0.6f, 0.46f), detalhe == 0 ? 2 : 1, 0.3f, 11, cor.Darkened(0.25f), cor.Lightened(0.12f), true);
        if (detalhe < 2)
            m.Bola(new Vector3(0.42f, 0.14f, 0.25f), new Vector3(0.24f, 0.25f, 0.22f), 1, 0.3f, 5, cor.Darkened(0.25f), cor.Lightened(0.08f), true);
    }

    private static void Arbusto(ConstrutorMalha m, int detalhe)
    {
        var cor = new Color("5f7a38");
        m.Bola(new Vector3(0, 0.38f, 0), new Vector3(0.48f, 0.42f, 0.46f), detalhe == 0 ? 2 : 1, 0.16f, 21, cor.Darkened(0.35f), cor.Lightened(0.1f));
        if (detalhe == 0)
            m.Bola(new Vector3(0.32f, 0.24f, 0.18f), new Vector3(0.28f, 0.25f, 0.28f), 1, 0.16f, 22, cor.Darkened(0.35f), cor.Lightened(0.04f));
    }

    private static void Flor(ConstrutorMalha m, Color petala, int detalhe)
    {
        var caule = new Color("5c7030");
        m.Folha(Vector3.Zero, new Vector3(0.04f, 0.42f, 0), 0.05f, caule, caule);
        if (detalhe == 0)
        {
            m.Folha(Vector3.Zero, new Vector3(0.18f, 0.2f, 0.05f), 0.08f, caule, caule.Lightened(0.1f));
            m.Folha(Vector3.Zero, new Vector3(-0.15f, 0.24f, -0.08f), 0.08f, caule, caule.Lightened(0.1f));
        }

        var centro = new Vector3(0.04f, 0.42f, 0);
        var petalas = detalhe == 0 ? 6 : 4;
        for (var i = 0; i < petalas; i++)
        {
            var ang = i * Mathf.Tau / petalas;
            m.Folha(centro, centro + new Vector3(Mathf.Cos(ang) * 0.17f, 0.06f, Mathf.Sin(ang) * 0.17f), 0.13f, petala.Darkened(0.15f), petala.Lightened(0.12f));
        }
    }

    // Três leiras de terra escura.
    private static void TerraArada(ConstrutorMalha m)
    {
        var terra = new Color("5a3f2b");
        m.Caixa(new Vector3(0, 0.015f, 0), new Vector3(0.98f, 0.03f, 0.98f), terra.Darkened(0.3f), terra.Darkened(0.2f));
        for (var i = -1; i <= 1; i++)
            m.Caixa(new Vector3(0, 0.05f, i * 0.32f), new Vector3(0.94f, 0.1f, 0.2f), terra.Darkened(0.15f), terra.Lightened(0.08f));
    }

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

    private static void Tufo(ConstrutorMalha m, int detalhe)
    {
        var cor = new Color("7a8b3c");
        var folhas = detalhe == 0 ? 7 : 4;
        for (var i = 0; i < folhas; i++)
        {
            var ang = i * 2.4f;
            var abre = 0.1f + 0.05f * (i % 3);
            var pe = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * 0.08f;
            m.Folha(pe, pe * (1 + abre * 12) + Vector3.Up * (0.26f + 0.07f * (i % 3)), 0.08f, cor.Darkened(0.12f), cor.Lightened(0.12f));
        }
    }
}
