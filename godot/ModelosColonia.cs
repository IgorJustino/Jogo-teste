using Godot;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// Modelos provisórios do Musgo e dos itens, até existirem os do Blender.
/// O Musgo já segue docs/visao.md: 1,5 bloco de altura, cabeça com 1/3 e mãos grandes. Olha para -Z.
/// </summary>
public static class ModelosColonia
{
    public static ArrayMesh Musgo()
    {
        var pele = new Color("9c7b5a");
        var peleEscura = pele.Darkened(0.25f);
        var musgo = new Color("6f8f4e");
        var linho = new Color("cdbb98");
        var couro = new Color("6e4a30");
        var olho = new Color("2a1d14");
        var m = new ConstrutorMalha();

        foreach (var lado in (float[])[-1f, 1f])
        {
            m.Tronco(new Vector3(lado * 0.14f, 0.05f, 0), new Vector3(lado * 0.13f, 0.4f, 0), 0.09f, 0.11f, 6, pele, peleEscura);
            m.Bola(new Vector3(lado * 0.15f, 0.07f, -0.05f), new Vector3(0.11f, 0.08f, 0.16f), 1, 0f, 1, couro.Darkened(0.3f), couro);
            m.Tronco(new Vector3(lado * 0.2f, 0.88f, 0), new Vector3(lado * 0.33f, 0.56f, -0.06f), 0.09f, 0.075f, 6, linho, linho.Darkened(0.2f));
            m.Bola(new Vector3(lado * 0.34f, 0.5f, -0.07f), Vector3.One * 0.105f, 1, 0f, 2, peleEscura, pele);
            m.Folha(new Vector3(lado * 0.2f, 1.24f, 0), new Vector3(lado * 0.44f, 1.36f, 0.04f), 0.16f, peleEscura, pele.Lightened(0.1f));
            m.Bola(new Vector3(lado * 0.09f, 1.26f, -0.225f), Vector3.One * 0.032f, 1, 0f, 3, olho, olho);
            m.Bola(new Vector3(lado * 0.08f, 1.08f, -0.2f), new Vector3(0.1f, 0.1f, 0.07f), 1, 0.15f, 4, musgo.Darkened(0.25f), musgo);
        }

        m.Tronco(new Vector3(0, 0.3f, 0), new Vector3(0, 0.96f, 0), 0.31f, 0.2f, 10, linho, linho.Darkened(0.12f));
        m.Bola(new Vector3(0, 0.55f, -0.17f), new Vector3(0.2f, 0.27f, 0.13f), 2, 0f, 5, couro.Darkened(0.2f), couro.Lightened(0.08f));
        m.Bola(new Vector3(0, 1.22f, 0), new Vector3(0.25f, 0.25f, 0.24f), 2, 0f, 6, peleEscura, pele);
        m.Bola(new Vector3(0, 1.18f, -0.26f), Vector3.One * 0.07f, 1, 0f, 7, pele, pele.Lightened(0.15f));
        m.Bola(new Vector3(0, 1.0f, -0.18f), new Vector3(0.13f, 0.17f, 0.08f), 1, 0.15f, 8, musgo.Darkened(0.25f), musgo);
        // Capuz sem tinta: a cor da profissão virá com o equipamento.
        m.Bola(new Vector3(0, 1.255f, 0.06f), new Vector3(0.285f, 0.25f, 0.24f), 2, 0f, 9, couro.Darkened(0.15f), couro.Lightened(0.18f));
        return m.Terminar();
    }

    /// <summary>Plataforma de tábuas de 2x2, com a origem no canto.</summary>
    public static ArrayMesh Estrado()
    {
        var madeira = new Color("4b3424").Lightened(0.15f);
        var m = new ConstrutorMalha();
        foreach (var z in (float[])[0.25f, 1.75f])
            m.Caixa(new Vector3(1f, 0.03f, z), new Vector3(1.9f, 0.06f, 0.16f), madeira.Darkened(0.35f), madeira.Darkened(0.2f));
        for (var i = 0; i < 7; i++)
            m.Caixa(new Vector3(0.18f + i * 0.273f, 0.085f, 1f), new Vector3(0.24f, 0.05f, 1.92f), madeira.Darkened(0.2f), madeira.Lightened(0.05f * (i % 3)));
        return m.Terminar();
    }

    /// <summary>Um bloco de altura de escada, de pé no centro da célula.</summary>
    public static ArrayMesh Escada()
    {
        var madeira = new Color("8a6440");
        var m = new ConstrutorMalha();
        foreach (var x in (float[])[-0.24f, 0.24f])
            m.Caixa(new Vector3(x, 0.5f, 0), new Vector3(0.07f, 1f, 0.07f), madeira.Darkened(0.25f), madeira);
        for (var i = 0; i < 3; i++)
            m.Caixa(new Vector3(0, 0.17f + i * 0.33f, 0), new Vector3(0.5f, 0.06f, 0.05f), madeira.Darkened(0.2f), madeira.Lightened(0.12f));
        return m.Terminar();
    }

    public static ArrayMesh Item(TipoItem tipo)
    {
        var cor = new Color(tipo.Cor);
        var m = new ConstrutorMalha();
        if (tipo.Forma == "tora")
        {
            m.Tronco(new Vector3(-0.34f, 0.1f, 0.1f), new Vector3(0.34f, 0.1f, 0.1f), 0.1f, 0.1f, 7, cor, cor.Darkened(0.2f));
            m.Tronco(new Vector3(-0.32f, 0.1f, -0.11f), new Vector3(0.36f, 0.1f, -0.11f), 0.1f, 0.1f, 7, cor.Lightened(0.08f), cor.Darkened(0.2f));
            m.Tronco(new Vector3(-0.35f, 0.27f, 0), new Vector3(0.33f, 0.27f, 0), 0.1f, 0.1f, 7, cor.Lightened(0.12f), cor.Darkened(0.1f));
            foreach (var x in (float[])[-0.36f, 0.36f])
                foreach (var (y, z) in ((float, float)[])[(0.1f, 0.1f), (0.1f, -0.11f), (0.27f, 0f)])
                    m.Bola(new Vector3(x, y, z), new Vector3(0.015f, 0.085f, 0.085f), 1, 0f, 1, cor.Lightened(0.35f), cor.Lightened(0.45f));
        }
        else if (tipo.Forma == "bloco")
        {
            m.Caixa(new Vector3(0, 0.22f, 0), new Vector3(0.44f, 0.44f, 0.44f), cor.Darkened(0.15f), cor.Lightened(0.12f));
        }
        else
        {
            for (var i = 0; i < 6; i++)
            {
                var ang = i * 1.26f;
                var centro = i == 5 ? new Vector3(0, 0.22f, 0) : new Vector3(Mathf.Cos(ang) * 0.18f, 0.09f, Mathf.Sin(ang) * 0.18f);
                m.Bola(centro, Vector3.One * (0.12f + 0.02f * (i % 3)), 1, 0.25f, i, cor.Darkened(0.25f), cor.Lightened(0.12f), true);
            }
        }
        return m.Terminar();
    }
}
