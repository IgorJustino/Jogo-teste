using Godot;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Modelos provisórios dos itens e postos, feitos por código. O Gelmo vem de ferramentas/gelmo.py.</summary>
public static class ModelosColonia
{
    /// <summary>Modelo do posto pronto, com a origem no canto. Posto de mod sem modelo próprio usa o estrado.</summary>
    public static ArrayMesh Posto(TipoPosto tipo)
    {
        var madeira = new Color("7a5638");
        var pedra = new Color("8c8a84");
        var m = new ConstrutorMalha();
        switch (tipo.Id)
        {
            case "base:armeiro":
                // Mesa larga sobre pés de pedra, com bigorna baixa e um suporte vazado para as peças.
                foreach (var x in (float[])[0.2f, 1.8f])
                    foreach (var z in (float[])[0.2f, 0.8f])
                        m.Caixa(new Vector3(x, 0.34f, z), new Vector3(0.22f, 0.68f, 0.22f), pedra.Darkened(0.2f), pedra);
                for (var i = 0; i < 4; i++)
                    m.Caixa(new Vector3(1f, 0.74f, 0.16f + i * 0.23f), new Vector3(2f, 0.14f, 0.21f), madeira.Darkened(0.2f), madeira.Lightened(0.04f * i));
                var ferro = new Color("646f7b");
                m.Caixa(new Vector3(0.6f, 0.88f, 0.5f), new Vector3(0.48f, 0.14f, 0.42f), ferro.Darkened(0.25f), ferro);
                m.Caixa(new Vector3(0.6f, 1.01f, 0.5f), new Vector3(0.24f, 0.18f, 0.26f), ferro.Darkened(0.2f), ferro);
                m.Caixa(new Vector3(0.64f, 1.14f, 0.5f), new Vector3(0.78f, 0.1f, 0.32f), ferro, ferro.Lightened(0.35f));
                m.Tronco(new Vector3(0.98f, 1.14f, 0.5f), new Vector3(1.24f, 1.17f, 0.5f), 0.13f, 0.005f, 4, ferro, ferro.Lightened(0.2f));
                foreach (var x in (float[])[1.45f, 1.85f])
                    m.Caixa(new Vector3(x, 1.08f, 0.2f), new Vector3(0.055f, 0.62f, 0.055f), madeira.Darkened(0.3f), madeira);
                m.Caixa(new Vector3(1.65f, 1.3f, 0.2f), new Vector3(0.5f, 0.07f, 0.08f), madeira.Darkened(0.2f), madeira);
                foreach (var centro in (Vector3[])[new(0.5f, 0, 1.5f), new(1.5f, 0, 1.5f), new(2.5f, 0, 0.5f)]) Piso(centro);
                break;
            case "base:bancada":
                // As peças que giram são outras (ver VisualBancada).
                return ModelosBancada.Parado;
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
            case "base:coracao":
                return ArvoreMae.Arvore;
            case "base:cama":
                // Berço de pedra forrado de fibra.
                var fibra = new Color("9aa552");
                foreach (var x in (float[])[0.09f, 0.91f])
                    m.Caixa(new Vector3(x, 0.15f, 1f), new Vector3(0.12f, 0.3f, 1.84f), pedra.Darkened(0.2f), pedra.Lightened(0.05f));
                m.Caixa(new Vector3(0.5f, 0.24f, 0.1f), new Vector3(0.94f, 0.48f, 0.14f), pedra.Darkened(0.2f), pedra.Lightened(0.08f));
                m.Caixa(new Vector3(0.5f, 0.13f, 1.9f), new Vector3(0.94f, 0.26f, 0.12f), pedra.Darkened(0.2f), pedra);
                m.Caixa(new Vector3(0.5f, 0.09f, 1f), new Vector3(0.72f, 0.18f, 1.7f), fibra.Darkened(0.3f), fibra.Darkened(0.08f));
                for (var i = 0; i < 5; i++)
                    m.Tronco(new Vector3(0.18f, 0.19f, 0.75f + i * 0.24f), new Vector3(0.82f, 0.19f, 0.7f + i * 0.25f), 0.05f, 0.04f, 5, fibra.Lightened(0.05f * (i % 3)), fibra.Darkened(0.15f));
                m.Bola(new Vector3(0.5f, 0.24f, 0.4f), new Vector3(0.28f, 0.1f, 0.17f), 2, 0.05f, 3, new Color("c2a26a").Darkened(0.2f), new Color("d8c092"));
                break;
            case "base:casulo":
                // Só a terra remexida dos ingredientes: o casulo é outra peça, que cresce (ver VisualCasulo).
                for (var x = 0; x < 3; x++)
                    m.Bola(new Vector3(x + 0.5f, 0f, 1.5f), new Vector3(0.47f, 0.07f, 0.42f), 2, 0.08f, x, new Color("4a3524"), new Color("6b4d33"));
                break;
            case "base:serraria":
                return ModelosArmazem.Serraria;
            case "base:deposito_madeira":
                return ModelosArmazem.DepositoDeMadeira;
            default:
                return ModelosArmazem.Estrado(tipo.Largura, tipo.Profundidade);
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

    /// <summary>O item no chão ou nas mãos. Pedras, toras, barras e montes mudam com a quantidade.</summary>
    public static ArrayMesh Item(TipoItem tipo, int quantidade = 1)
    {
        if (ModelosArmazem.Pilha(tipo, quantidade) is { } pilha) return pilha;
        if (tipo.Forma == "tecido") return ModelosBancada.Tecido;
        if (ModelosCavaleiro.Peca(tipo.Forma) is { } peca) return ModelosCavaleiro.Solta(peca);
        var cor = new Color(tipo.Cor);
        var m = new ConstrutorMalha();
        if (tipo.Forma == "feixe")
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
        else if (tipo.Forma == "geodo")
        {
            ModelosPlantas.Geodo(m, new Vector3(-0.13f, 0.12f, 0.06f), 0.14f, 1);
            ModelosPlantas.Geodo(m, new Vector3(0.15f, 0.11f, 0.09f), 0.13f, 2);
            ModelosPlantas.Geodo(m, new Vector3(0.02f, 0.11f, -0.16f), 0.13f, 3);
        }
        else if (tipo.Forma == "martelo")
        {
            var cabo = new Color("7a5638");
            m.Tronco(new Vector3(-0.34f, 0.08f, 0), new Vector3(0.2f, 0.12f, 0), 0.035f, 0.03f, 8, cabo, cabo.Darkened(0.15f));
            m.Caixa(new Vector3(0.22f, 0.12f, 0), new Vector3(0.16f, 0.2f, 0.38f), cor.Darkened(0.2f), cor.Lightened(0.1f));
        }
        else if (tipo.Forma == "coracao")
        {
            return ArvoreMae.Semente;
        }
        else if (tipo.Forma == "lasca")
        {
            m.Tronco(new Vector3(0, 0.02f, 0), new Vector3(0.03f, 0.2f, 0), 0.07f, 0.13f, 5, cor.Darkened(0.15f), cor);
            m.Tronco(new Vector3(0.03f, 0.2f, 0), new Vector3(0.09f, 0.55f, 0.02f), 0.13f, 0.002f, 5, cor, cor.Lightened(0.6f));
            m.Tronco(new Vector3(-0.08f, 0.02f, 0.05f), new Vector3(-0.2f, 0.26f, 0.1f), 0.07f, 0.002f, 5, cor.Darkened(0.1f), cor.Lightened(0.5f));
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
