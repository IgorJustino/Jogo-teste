using Godot;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// Modelos provisórios do Gelmo e dos itens, até existirem os do Blender. O Gelmo segue
/// docs/identidade-forja-de-cristal.md: 1,5 bloco de altura, largo, mãos grandes. Olha para -Z.
/// Vem em três partes porque cada uma tem um material: gelatina, partes sólidas e cristal.
/// </summary>
public static class ModelosColonia
{
    /// <summary>Corpo translúcido, com barba e sobrancelhas que escorrem.</summary>
    public static ArrayMesh GelmoGelatina()
    {
        var gelatina = new Color("5fc9b8");
        var funda = gelatina.Darkened(0.22f);
        var clara = gelatina.Lightened(0.12f);
        var barba = gelatina.Darkened(0.38f);
        var m = new ConstrutorMalha();
        m.Bola(new Vector3(0, 0.6f, 0), new Vector3(0.33f, 0.37f, 0.28f), 2, 0f, 1, funda, clara);
        m.Bola(new Vector3(0, 1.13f, -0.01f), new Vector3(0.27f, 0.25f, 0.25f), 2, 0f, 2, funda, clara);
        m.Bola(new Vector3(0, 1.08f, -0.27f), new Vector3(0.075f, 0.06f, 0.06f), 1, 0f, 3, gelatina, clara);
        m.Bola(new Vector3(0, 0.97f, -0.2f), new Vector3(0.19f, 0.09f, 0.1f), 2, 0f, 4, barba, funda);
        foreach (var (x, fim) in ((float, float)[])[(-0.15f, 0.8f), (-0.07f, 0.86f), (0.02f, 0.88f), (0.09f, 0.84f), (0.16f, 0.78f)])
        {
            m.Tronco(new Vector3(x, 0.97f, -0.23f), new Vector3(x * 1.1f, fim, -0.29f), 0.05f, 0.025f, 6, barba, funda);
            m.Bola(new Vector3(x * 1.1f, fim, -0.29f), Vector3.One * 0.032f, 1, 0f, 5, barba, funda);
        }
        foreach (var lado in (float[])[-1f, 1f])
        {
            m.Tronco(new Vector3(lado * 0.16f, 0.06f, 0), new Vector3(lado * 0.15f, 0.36f, 0), 0.14f, 0.13f, 8, gelatina, funda);
            m.Bola(new Vector3(lado * 0.17f, 0.075f, -0.04f), new Vector3(0.145f, 0.085f, 0.18f), 1, 0f, 6, funda, gelatina);
            m.Tronco(new Vector3(lado * 0.28f, 0.84f, 0), new Vector3(lado * 0.35f, 0.52f, -0.05f), 0.1f, 0.085f, 8, gelatina, funda);
            m.Bola(new Vector3(lado * 0.11f, 1.215f, -0.245f), new Vector3(0.085f, 0.03f, 0.045f), 1, 0f, 7, barba, funda);
        }
        return m.Terminar();
    }

    /// <summary>Casca de pedra na cabeça e nos ombros, avental, luvas e olhos.</summary>
    public static ArrayMesh GelmoSolido()
    {
        var casca = new Color("a9a59b");
        var couro = new Color("6e4a30");
        var olho = new Color("16302e");
        var m = new ConstrutorMalha();
        m.Bola(new Vector3(0, 1.31f, 0.05f), new Vector3(0.29f, 0.18f, 0.265f), 1, 0.06f, 1, casca.Darkened(0.3f), casca.Lightened(0.1f), true);
        m.Bola(new Vector3(0, 1.17f, 0.17f), new Vector3(0.24f, 0.18f, 0.14f), 1, 0.06f, 2, casca.Darkened(0.35f), casca, true);
        // Faixa da função: sem tinta, até existirem os equipamentos.
        m.Bola(new Vector3(0, 1.27f, 0.045f), new Vector3(0.302f, 0.05f, 0.278f), 2, 0f, 3, couro.Darkened(0.2f), couro);
        foreach (var lado in (float[])[-1f, 1f])
        {
            m.Bola(new Vector3(lado * 0.3f, 0.87f, 0.01f), new Vector3(0.14f, 0.1f, 0.17f), 1, 0.08f, 4, casca.Darkened(0.3f), casca.Lightened(0.1f), true);
            m.Bola(new Vector3(lado * 0.35f, 0.47f, -0.07f), new Vector3(0.115f, 0.125f, 0.125f), 1, 0f, 5, couro.Darkened(0.3f), couro.Lightened(0.1f));
            m.Bola(new Vector3(lado * 0.105f, 1.135f, -0.235f), new Vector3(0.042f, 0.052f, 0.03f), 1, 0f, 6, olho, olho);
            m.Bola(new Vector3(lado * 0.105f + 0.012f, 1.155f, -0.262f), Vector3.One * 0.012f, 1, 0f, 7, Colors.White, Colors.White);
            m.Tronco(new Vector3(lado * 0.15f, 0.56f, -0.27f), new Vector3(lado * 0.24f, 0.85f, -0.16f), 0.028f, 0.028f, 5, couro, couro.Darkened(0.2f));
        }
        m.Bola(new Vector3(0, 0.43f, -0.13f), new Vector3(0.25f, 0.21f, 0.2f), 2, 0f, 8, couro.Darkened(0.25f), couro.Lightened(0.05f));
        return m.Terminar();
    }

    /// <summary>Cristal do peito. O brilho mostra o estado do Gelmo.</summary>
    public static ArrayMesh GelmoCristal()
    {
        var m = new ConstrutorMalha();
        m.Tronco(new Vector3(0, 0.7f, -0.285f), new Vector3(0, 0.79f, -0.285f), 0.075f, 0.06f, 6, Colors.White, new Color(0.82f, 0.82f, 0.82f));
        m.Tronco(new Vector3(0, 0.79f, -0.285f), new Vector3(0, 0.84f, -0.285f), 0.06f, 0.001f, 6, Colors.White, new Color(0.9f, 0.9f, 0.9f));
        m.Tronco(new Vector3(0, 0.7f, -0.285f), new Vector3(0, 0.63f, -0.285f), 0.075f, 0.001f, 6, new Color(0.8f, 0.8f, 0.8f), new Color(0.7f, 0.7f, 0.7f));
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

    /// <summary>Modelo do posto pronto, com a origem no canto. Posto de mod sem modelo próprio usa o estrado.</summary>
    public static ArrayMesh Posto(TipoPosto tipo)
    {
        var madeira = new Color("7a5638");
        var pedra = new Color("8c8a84");
        var m = new ConstrutorMalha();
        switch (tipo.Id)
        {
            case "base:bancada":
                foreach (var x in (float[])[0.2f, 1.8f])
                    foreach (var z in (float[])[0.25f, 0.8f])
                        m.Caixa(new Vector3(x, 0.36f, z), new Vector3(0.13f, 0.72f, 0.13f), madeira.Darkened(0.35f), madeira);
                for (var i = 0; i < 3; i++)
                    m.Caixa(new Vector3(1f, 0.77f, 0.24f + i * 0.28f), new Vector3(1.9f, 0.1f, 0.26f), madeira.Darkened(0.2f), madeira.Lightened(0.06f * i));
                // Torno de trançar corda.
                m.Tronco(new Vector3(0.45f, 0.82f, 0.5f), new Vector3(0.45f, 1.25f, 0.5f), 0.05f, 0.04f, 6, madeira, madeira.Darkened(0.2f));
                m.Tronco(new Vector3(1.4f, 0.82f, 0.5f), new Vector3(1.4f, 1.12f, 0.5f), 0.13f, 0.13f, 8, new Color("c2a26a"), new Color("a5854f"));
                Piso(new Vector3(0.5f, 0, 1.5f));
                Piso(new Vector3(1.5f, 0, 1.5f));
                break;
            case "base:fornalha":
                m.Caixa(new Vector3(0.5f, 0.55f, 0.5f), new Vector3(0.98f, 1.1f, 0.98f), pedra.Darkened(0.12f), pedra.Lightened(0.08f));
                m.Caixa(new Vector3(0.5f, 1.25f, 0.5f), new Vector3(0.7f, 0.3f, 0.7f), pedra.Darkened(0.2f), pedra);
                m.Caixa(new Vector3(0.5f, 1.7f, 0.5f), new Vector3(0.42f, 0.7f, 0.42f), pedra.Darkened(0.28f), new Color("2a2522"));
                // Boca virada para o lado do minério.
                m.Caixa(new Vector3(0.5f, 0.36f, 0.985f), new Vector3(0.5f, 0.46f, 0.05f), new Color("2a2522"), new Color("2a2522"));
                m.Caixa(new Vector3(0.5f, 0.24f, 1.0f), new Vector3(0.4f, 0.18f, 0.05f), new Color("ff8a2e"), new Color("ffb04a"));
                Piso(new Vector3(1.5f, 0, 0.5f));
                Piso(new Vector3(0.5f, 0, 1.5f));
                Piso(new Vector3(1.5f, 0, 1.5f));
                break;
            case "base:fogueira":
                for (var i = 0; i < 8; i++)
                {
                    var ang = i * Mathf.Tau / 8f;
                    m.Bola(new Vector3(1.5f + Mathf.Cos(ang) * 0.38f, 0.08f, 0.5f + Mathf.Sin(ang) * 0.38f), new Vector3(0.14f, 0.12f, 0.12f), 1, 0.2f, i, pedra.Darkened(0.25f), pedra.Lightened(0.1f), true);
                }
                for (var i = 0; i < 3; i++)
                {
                    var ang = i * Mathf.Pi / 3f;
                    var fora = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * 0.27f;
                    m.Tronco(new Vector3(1.5f, 0.08f, 0.5f) - fora, new Vector3(1.5f, 0.14f, 0.5f) + fora, 0.055f, 0.05f, 6, madeira.Darkened(0.3f), madeira.Darkened(0.5f));
                }
                foreach (var z in (float[])[1.35f, 3.65f])
                    m.Caixa(new Vector3(1.5f, 0.27f, z), new Vector3(0.6f, 0.54f, 0.24f), pedra.Darkened(0.2f), pedra);
                for (var i = 0; i < 3; i++)
                    m.Caixa(new Vector3(1.2f + i * 0.3f, 0.59f, 2.5f), new Vector3(0.28f, 0.1f, 2.9f), madeira.Darkened(0.2f), madeira.Lightened(0.06f * i));
                // Assentos baixos de pedra, e um estrado de cada lado do fogo para as batatas.
                foreach (var x in (float[])[0.5f, 2.5f])
                {
                    Piso(new Vector3(x, 0, 0.5f));
                    for (var z = 1; z <= 3; z++)
                        m.Bola(new Vector3(x, 0.02f, z + 0.5f), new Vector3(0.36f, 0.07f, 0.36f), 1, 0.06f, z, pedra.Darkened(0.15f), pedra.Lightened(0.05f), true);
                }
                break;
            default:
                return Estrado();
        }
        return m.Terminar();

        void Piso(Vector3 centro) => m.Caixa(centro + Vector3.Up * 0.03f, new Vector3(0.9f, 0.06f, 0.9f), madeira.Darkened(0.35f), madeira.Darkened(0.1f));
    }

    /// <summary>Labaredas da fogueira, com a origem no chão.</summary>
    public static ArrayMesh Chama()
    {
        var m = new ConstrutorMalha();
        foreach (var (x, z, altura, raio) in ((float, float, float, float)[])[(0f, 0f, 0.75f, 0.17f), (0.13f, 0.06f, 0.5f, 0.11f), (-0.12f, 0.08f, 0.55f, 0.11f), (0.02f, -0.13f, 0.45f, 0.1f)])
        {
            m.Tronco(new Vector3(x, 0, z), new Vector3(x, altura * 0.3f, z), raio * 0.6f, raio, 6, new Color("ffd36a"), new Color("ffb347"));
            m.Tronco(new Vector3(x, altura * 0.3f, z), new Vector3(x * 0.6f, altura, z * 0.6f), raio, 0.002f, 6, new Color("ff8a2e"), new Color("ffb347"));
        }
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
        else if (tipo.Forma == "feixe")
        {
            for (var i = 0; i < 9; i++)
            {
                var z = (i % 3 - 1) * 0.09f;
                var y = 0.06f + i / 3 * 0.07f;
                m.Tronco(new Vector3(-0.32f, y, z * 1.5f), new Vector3(0.34f, y + 0.03f, z * 1.2f), 0.035f, 0.02f, 4, cor.Lightened(0.05f * (i % 3)), cor.Darkened(0.2f));
            }
            m.Caixa(new Vector3(0, 0.13f, 0), new Vector3(0.07f, 0.26f, 0.34f), cor.Darkened(0.4f), cor.Darkened(0.3f));
        }
        else if (tipo.Forma == "rolo")
        {
            for (var volta = 0; volta < 3; volta++)
                for (var i = 0; i < 10; i++)
                {
                    float a = i * Mathf.Tau / 10, b = (i + 1) * Mathf.Tau / 10, raio = 0.24f - volta * 0.02f, y = 0.05f + volta * 0.08f;
                    m.Tronco(new Vector3(Mathf.Cos(a) * raio, y, Mathf.Sin(a) * raio), new Vector3(Mathf.Cos(b) * raio, y, Mathf.Sin(b) * raio), 0.05f, 0.05f, 5, cor.Lightened(0.05f * volta), cor.Darkened(0.2f));
                }
        }
        else if (tipo.Forma == "barra")
        {
            m.Caixa(new Vector3(0, 0.07f, -0.11f), new Vector3(0.56f, 0.13f, 0.17f), cor.Darkened(0.2f), cor.Lightened(0.15f));
            m.Caixa(new Vector3(0, 0.07f, 0.11f), new Vector3(0.56f, 0.13f, 0.17f), cor.Darkened(0.25f), cor.Lightened(0.1f));
            m.Caixa(new Vector3(0, 0.2f, 0), new Vector3(0.56f, 0.13f, 0.17f), cor.Darkened(0.15f), cor.Lightened(0.2f));
        }
        else if (tipo.Forma == "geodo")
        {
            ModelosPlantas.Geodo(m, new Vector3(-0.13f, 0.12f, 0.06f), 0.14f, 1);
            ModelosPlantas.Geodo(m, new Vector3(0.15f, 0.11f, 0.09f), 0.13f, 2);
            ModelosPlantas.Geodo(m, new Vector3(0.02f, 0.11f, -0.16f), 0.13f, 3);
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
