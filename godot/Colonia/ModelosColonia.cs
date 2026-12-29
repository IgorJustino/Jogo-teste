using Godot;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Modelos provisórios dos itens e postos, feitos por código. O Gelmo vem de ferramentas/gelmo.py.</summary>
public static class ModelosColonia
{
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
        var bronze = new Color("a8733d");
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
            case "base:coracao":
                // Caldeira de bronze sobre um degrau de pedra; o cristal é outra malha, porque brilha.
                m.Tronco(new Vector3(1.5f, 0, 1.2f), new Vector3(1.5f, 0.3f, 1.2f), 1.25f, 1.12f, 10, pedra.Darkened(0.2f), pedra);
                m.Tronco(new Vector3(1.5f, 0.3f, 1.2f), new Vector3(1.5f, 0.42f, 1.2f), 1.0f, 0.95f, 10, pedra.Darkened(0.05f), pedra.Lightened(0.1f));
                // Tampos: o tronco é aberto em cima.
                m.Bola(new Vector3(1.5f, 0.29f, 1.2f), new Vector3(1.14f, 0.03f, 1.14f), 2, 0f, 1, pedra, pedra);
                m.Bola(new Vector3(1.5f, 0.41f, 1.2f), new Vector3(0.96f, 0.03f, 0.96f), 2, 0f, 2, pedra.Lightened(0.1f), pedra.Lightened(0.1f));
                m.Tronco(new Vector3(1.5f, 0.42f, 1.2f), new Vector3(1.5f, 0.95f, 1.2f), 0.5f, 0.78f, 10, bronze.Darkened(0.35f), bronze);
                m.Tronco(new Vector3(1.5f, 0.95f, 1.2f), new Vector3(1.5f, 1.07f, 1.2f), 0.86f, 0.86f, 10, bronze, bronze.Lightened(0.15f));
                m.Bola(new Vector3(1.5f, 1.06f, 1.2f), new Vector3(0.72f, 0.05f, 0.72f), 1, 0f, 1, new Color("2a2522"), new Color("2a2522"));
                for (var i = 0; i < 3; i++)
                {
                    // Garras que seguram o cristal.
                    var ang = i * Mathf.Tau / 3f - Mathf.Pi / 2f;
                    var fora = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                    var meio = new Vector3(1.5f, 0, 1.2f);
                    m.Tronco(meio + fora * 0.8f + Vector3.Up * 1f, meio + fora * 0.74f + Vector3.Up * 1.6f, 0.1f, 0.08f, 6, bronze.Darkened(0.1f), bronze.Darkened(0.3f));
                    m.Tronco(meio + fora * 0.74f + Vector3.Up * 1.58f, meio + fora * 0.42f + Vector3.Up * 1.95f, 0.08f, 0.03f, 6, bronze, bronze.Darkened(0.2f));
                }
                foreach (var x in (float[])[0.42f, 2.58f])
                {
                    m.Caixa(new Vector3(x, 0.3f, 2.55f), new Vector3(0.5f, 0.6f, 0.5f), pedra.Darkened(0.2f), pedra.Lightened(0.05f));
                    m.Caixa(new Vector3(x, 0.66f, 2.55f), new Vector3(0.36f, 0.12f, 0.36f), bronze.Darkened(0.2f), bronze);
                }
                m.Caixa(new Vector3(1.5f, 0.04f, 2.55f), new Vector3(0.8f, 0.08f, 0.7f), bronze.Darkened(0.3f), bronze.Darkened(0.1f));
                break;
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
            case "base:forja":
                m.Caixa(new Vector3(1.5f, 0.25f, 0.5f), new Vector3(2.9f, 0.5f, 0.92f), pedra.Darkened(0.2f), pedra.Lightened(0.05f));
                // Molde de bronze com a forma de um Gelmo deitado, cheio de gelatina.
                m.Caixa(new Vector3(1.95f, 0.58f, 0.5f), new Vector3(1.7f, 0.16f, 0.84f), bronze.Darkened(0.25f), bronze);
                var gelatina = new Color("e07c36");
                m.Bola(new Vector3(1.75f, 0.66f, 0.5f), new Vector3(0.42f, 0.09f, 0.27f), 2, 0f, 1, gelatina, gelatina.Lightened(0.2f));
                m.Bola(new Vector3(2.38f, 0.66f, 0.5f), new Vector3(0.23f, 0.09f, 0.21f), 2, 0f, 2, gelatina, gelatina.Lightened(0.2f));
                // Fornalha ao lado, com a boca para a frente.
                m.Caixa(new Vector3(0.55f, 0.95f, 0.5f), new Vector3(0.86f, 0.9f, 0.84f), pedra.Darkened(0.15f), pedra.Lightened(0.08f));
                m.Caixa(new Vector3(0.55f, 1.44f, 0.5f), new Vector3(0.94f, 0.1f, 0.92f), bronze.Darkened(0.2f), bronze);
                m.Caixa(new Vector3(0.55f, 1.8f, 0.42f), new Vector3(0.4f, 0.65f, 0.4f), pedra.Darkened(0.28f), new Color("2a2522"));
                m.Caixa(new Vector3(0.55f, 0.88f, 0.925f), new Vector3(0.5f, 0.46f, 0.03f), new Color("2a2522"), new Color("2a2522"));
                m.Caixa(new Vector3(0.55f, 0.77f, 0.945f), new Vector3(0.4f, 0.2f, 0.03f), new Color("7fe3ff"), new Color("c4f2ff"));
                for (var x = 0; x < 3; x++) Piso(new Vector3(x + 0.5f, 0, 1.5f));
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

    /// <summary>O cristal do Coração, com a origem no centro: um grande e lascas em volta da base.</summary>
    public static ArrayMesh Cristal()
    {
        Color clara = new("8fe0f7"), escura = new("2f9cc7");
        var m = new ConstrutorMalha();
        m.Tronco(new Vector3(0, -0.75f, 0), new Vector3(0, 0.25f, 0), 0.2f, 0.44f, 6, escura, new Color("4fc3ea"));
        m.Tronco(new Vector3(0, 0.25f, 0), new Vector3(0, 1f, 0), 0.44f, 0.002f, 6, new Color("4fc3ea"), clara);
        for (var i = 0; i < 4; i++)
        {
            var ang = i * Mathf.Tau / 4f + 0.5f;
            var fora = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            m.Tronco(fora * 0.25f + Vector3.Down * 0.7f, fora * (0.55f + 0.05f * (i % 2)) + Vector3.Up * (0.05f + 0.12f * (i % 3)), 0.14f, 0.002f, 5, escura, clara);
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
        if (tipo.Forma is "espada" or "escudo" or "capacete" or "armadura")
        {
            var equipamento = Equipamento(tipo);
            // Capacete em pé, demais peças deitadas. A mesma malha acompanha o osso quando vestida.
            var dados = equipamento.SurfaceGetArrays(0);
            var vertices = dados[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normais = dados[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var giro = tipo.Forma switch
            {
                "capacete" => Basis.Identity,
                // A abertura frontal fica para cima, visível também na saída da bancada.
                "armadura" => new Basis(Vector3.Right, Mathf.Pi / 2f),
                _ => new Basis(Vector3.Right, -Mathf.Pi / 2f),
            };
            var baixo = float.MaxValue;
            for (var i = 0; i < vertices.Length; i++)
            {
                vertices[i] = giro * vertices[i];
                normais[i] = giro * normais[i];
                baixo = Mathf.Min(baixo, vertices[i].Y);
            }
            var altura = tipo.Forma is "capacete" or "armadura" ? 0.03f - baixo : 0.08f;
            for (var i = 0; i < vertices.Length; i++) vertices[i] += Vector3.Up * altura;
            dados[(int)Mesh.ArrayType.Vertex] = vertices;
            dados[(int)Mesh.ArrayType.Normal] = normais;
            var deitado = new ArrayMesh();
            deitado.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, dados);
            return deitado;
        }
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
        else if (tipo.Forma == "coracao")
        {
            return Cristal();
        }
        else if (tipo.Forma == "lasca")
        {
            m.Tronco(new Vector3(0, 0.02f, 0), new Vector3(0.03f, 0.2f, 0), 0.07f, 0.13f, 5, cor.Darkened(0.15f), cor);
            m.Tronco(new Vector3(0.03f, 0.2f, 0), new Vector3(0.09f, 0.55f, 0.02f), 0.13f, 0.002f, 5, cor, cor.Lightened(0.6f));
            m.Tronco(new Vector3(-0.08f, 0.02f, 0.05f), new Vector3(-0.2f, 0.26f, 0.1f), 0.07f, 0.002f, 5, cor.Darkened(0.1f), cor.Lightened(0.5f));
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

    /// <summary>Modelos originais. Origem na empunhadura, no centro do escudo, da testa ou do peito; o encaixe fica em BonecoGelmo.</summary>
    public static ArrayMesh Equipamento(TipoItem tipo)
    {
        var m = new ConstrutorMalha();
        var ferro = new Color(tipo.Cor);
        var madeira = new Color("76563e");
        if (tipo.Forma == "espada")
        {
            m.Caixa(new Vector3(0, -0.1f, 0), new Vector3(0.055f, 0.21f, 0.055f), madeira.Darkened(0.25f), madeira);
            m.Caixa(new Vector3(0, -0.22f, 0), new Vector3(0.085f, 0.055f, 0.075f), ferro.Darkened(0.25f), ferro);
            m.Caixa(new Vector3(0, 0.025f, 0), new Vector3(0.28f, 0.055f, 0.07f), ferro.Darkened(0.2f), ferro.Lightened(0.1f));
            m.Placa(new Vector3(0, 0.4f, 0), [new(-0.055f, -0.34f), new(-0.055f, 0.21f), new(0, 0.42f), new(0.055f, 0.21f), new(0.055f, -0.34f)], 0.025f, ferro, ferro.Darkened(0.25f));
            // Nervura central: a lâmina fica legível mesmo vista de longe.
            m.Caixa(new Vector3(0, 0.33f, -0.025f), new Vector3(0.018f, 0.5f, 0.012f), ferro.Lightened(0.2f), ferro.Lightened(0.35f));
        }
        else if (tipo.Forma == "escudo")
        {
            m.Placa(Vector3.Zero, [new(-0.25f, 0.2f), new(-0.2f, 0.32f), new(0.2f, 0.32f), new(0.25f, 0.2f), new(0.19f, -0.16f), new(0, -0.38f), new(-0.19f, -0.16f)], 0.045f, ferro, ferro.Darkened(0.3f));
            m.Placa(new Vector3(0, 0, -0.05f), [new(-0.21f, 0.18f), new(-0.17f, 0.28f), new(0.17f, 0.28f), new(0.21f, 0.18f), new(0.15f, -0.14f), new(0, -0.32f), new(-0.15f, -0.14f)], 0.02f, madeira, madeira.Darkened(0.3f));
            m.Caixa(new Vector3(0, 0.02f, -0.08f), new Vector3(0.04f, 0.49f, 0.025f), ferro.Darkened(0.1f), ferro);
            foreach (var x in (float[])[-0.16f, 0.16f])
                foreach (var y in (float[])[0.21f, -0.09f])
                    m.Bola(new Vector3(x, y, -0.08f), new Vector3(0.024f, 0.024f, 0.02f), 0, 0, 0, ferro, ferro.Lightened(0.3f), true);
            m.Caixa(new Vector3(0, 0.02f, 0.07f), new Vector3(0.2f, 0.06f, 0.06f), madeira.Darkened(0.4f), madeira);
        }
        else if (tipo.Forma == "capacete")
        {
            // Calota de doze gomos com friso de cobre: envolve toda a casca de pedra, inclusive a crista.
            // Frente alta e nuca baixa deixam olhos e barba livres. Coordenadas relativas a (0, 1.24, -0.01).
            var cobre = new Color("c9764a");
            for (var i = 0; i < 12; i++)
            {
                var a = Borda(i);
                var b = Borda(i + 1);
                var c = Alto(i + 1);
                var d = Alto(i);
                var normal = new Vector3((a + b).X, 0.3f, (a + b).Z).Normalized();
                m.Face(a, b, c, d, normal, i % 3 == 0 ? ferro.Lightened(0.12f) : ferro);
                var topo = new Vector3(0, 0.29f, 0.01f);
                var normalDoTopo = (c - d).Cross(topo - d).Normalized();
                if (normalDoTopo.Y < 0) normalDoTopo = -normalDoTopo;
                m.Faceta(d, c, topo, normalDoTopo, ferro.Lightened(0.18f));
                m.Tronco(a, b, 0.018f, 0.018f, 5, cobre, cobre.Darkened(0.25f));
                if (i % 3 == 0)
                    m.Bola(a + Vector3.Up * 0.04f, Vector3.One * 0.022f, 0, 0, 0, cobre.Darkened(0.15f), cobre.Lightened(0.2f), true);
            }
            // Nervura curta e larga, com desenho próprio; nenhuma pala sobre o rosto.
            m.Caixa(new Vector3(0, 0.29f, 0.01f), new Vector3(0.1f, 0.045f, 0.2f), cobre.Darkened(0.2f), cobre);

            static Vector3 Borda(int i)
            {
                var angulo = i * Mathf.Tau / 12f;
                var frente = Mathf.Cos(angulo);
                return new Vector3(Mathf.Sin(angulo) * 0.305f, -0.19f * Mathf.Max(0, -frente), -frente * 0.325f + 0.01f);
            }

            static Vector3 Alto(int i)
            {
                var angulo = i * Mathf.Tau / 12f;
                return new Vector3(Mathf.Sin(angulo) * 0.245f, 0.18f, -Mathf.Cos(angulo) * 0.26f + 0.01f);
            }
        }
        else if (tipo.Forma == "armadura")
        {
            // Couraça curva que envolve a caldeira: aberta na frente, para a janela do cristal, e cavada sob os furos dos braços.
            // Relativa ao peito em (0, 0.7, 0). Gomo 0 é a frente; os lados se espelham.
            var fibra = new Color("a8925c");
            var alturas = (float[])[0f, 0.09f, 0.09f, -0.05f, -0.05f, 0.09f, 0.12f, 0.12f];
            for (var i = -8; i < 8; i++)
            {
                // Os dois gomos da frente não existem: ali fica a janela.
                if (i is 0 or -1) continue;
                var alto = alturas[i >= 0 ? i : -i - 1];
                var (a, b) = (Volta(i, -0.31f), Volta(i + 1, -0.31f));
                var (c, d) = (Volta(i + 1, alto), Volta(i, alto));
                var normal = new Vector3((a + b).X, 0, (a + b).Z).Normalized();
                m.Face(a, b, c, d, normal, i % 2 == 0 ? ferro : ferro.Darkened(0.1f));
                m.Face(a * 0.96f, b * 0.96f, c * 0.96f, d * 0.96f, -normal, ferro.Darkened(0.45f));
                // Debrum na borda de cima, na de baixo e nos degraus entre um gomo e outro.
                m.Tronco(d, c, 0.014f, 0.014f, 5, fibra, fibra.Darkened(0.25f));
                m.Tronco(a, b, 0.017f, 0.017f, 5, ferro.Lightened(0.12f), ferro.Darkened(0.2f));
                if (i is 1 or -2) m.Tronco(Volta(i == 1 ? 1 : -1, -0.31f), Volta(i == 1 ? 1 : -1, alto), 0.016f, 0.016f, 5, fibra, fibra.Darkened(0.25f));
                var vizinho = i == -2 ? alto : alturas[i + 1 >= 8 ? 7 : i + 1 >= 0 ? i + 1 : -i - 2];
                if (Mathf.Abs(vizinho - alto) > 0.01f) m.Tronco(c, Volta(i + 1, vizinho), 0.014f, 0.014f, 5, fibra, fibra.Darkened(0.25f));
            }
            foreach (var lado in (float[])[-1f, 1f])
            {
                // Alças por cima da caldeira, entre a gola e os furos dos braços.
                var alca = (Vector3[])[new(lado * 0.17f, 0.08f, -0.275f), new(lado * 0.165f, 0.215f, -0.14f), new(lado * 0.165f, 0.215f, 0.14f), new(lado * 0.17f, 0.11f, 0.265f)];
                for (var i = 0; i < 3; i++) m.Tronco(alca[i], alca[i + 1], 0.025f, 0.025f, 5, fibra.Darkened(0.2f), fibra);
                foreach (var y in (float[])[-0.22f, -0.03f])
                    m.Bola(Volta(3 * (int)lado, y) * new Vector3(1.03f, 1f, 1.03f), Vector3.One * 0.02f, 0, 0, 0, fibra.Darkened(0.2f), fibra, true);
            }

            static Vector3 Volta(int i, float y)
            {
                var angulo = i * Mathf.Tau / 16f;
                // Acompanha a barriga da caldeira, mais larga no meio, com folga para os aros.
                var raio = 0.352f - 0.55f * (y + 0.15f) * (y + 0.15f);
                return new Vector3(Mathf.Sin(angulo) * raio, y, -Mathf.Cos(angulo) * (raio - 0.015f));
            }
        }
        else return Item(tipo);
        return m.Terminar();
    }
}
