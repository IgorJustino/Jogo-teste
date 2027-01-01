using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// Estrado, madeira e pilhas de material. O arquivo armazem.glb é gerado por ferramentas/armazem.py e o madeira.glb por
/// ferramentas/madeira.py; aqui as peças deles são empilhadas conforme a quantidade, e cada camada cruza a de baixo.
/// </summary>
public static class ModelosArmazem
{
    /// <summary>Altura do piso do estrado: o que se guarda nele é desenhado a partir daí.</summary>
    public const float Piso = 0.11f;

    /// <summary>Tábuas e serraria ficam na metade do tamanho do arquivo. Pedra, tora, estrado e caixote ficam no tamanho real.</summary>
    public const float Escala = 0.5f;
    private const float AltoDoModelo = 0.2f;

    /// <summary>A tora tem 2 blocos de comprimento em todo lugar, como a pedra. As mesmas medidas de ferramentas/arvores.py.</summary>
    public const float RaioDaTora = 0.32f, ComprimentoDaTora = 2f;
    /// <summary>Lugar de uma coluna só: num estrado de 1 bloco de largura, cada célula empilha as toras de um lado.</summary>
    public const int EmColuna = -1;
    /// <summary>Armazém de toras: três colunas lado a lado, todas no mesmo sentido, entre as estacas.</summary>
    public const int EmFileira = -3;

    private static readonly (Dictionary<string, Mesh> Malhas, Dictionary<string, Transform3D> Lugares) Arquivo = Abrir("armazem", "madeira", "toras");
    private static readonly Dictionary<string, Mesh> Pecas = Arquivo.Malhas;
    private static readonly HashSet<Mesh> ComEstrado = [];
    private static readonly Dictionary<(int, int), ArrayMesh> Estrados = [];
    private static readonly Dictionary<(string Item, int Quantidade, int Lado), ArrayMesh> Prontas = [];

    /// <summary>Plataforma do tamanho pedido, feita de estrados de cerca de 2x2, com a origem no canto.</summary>
    public static ArrayMesh Estrado(int largura, int profundidade)
    {
        if (Estrados.TryGetValue((largura, profundidade), out var pronto)) return pronto;
        var (colunas, linhas) = (Mathf.Max(1, largura / 2), Mathf.Max(1, profundidade / 2));
        var (l, p) = ((float)largura / colunas, (float)profundidade / linhas);
        var partes = new List<(Mesh, Transform3D)>();
        for (var z = 0; z < linhas; z++)
            for (var x = 0; x < colunas; x++)
                partes.Add((Pecas["Estrado"], new Transform3D(Basis.FromScale(new Vector3(l / 2f, Piso / AltoDoModelo, p / 2f)), new Vector3((x + 0.5f) * l, 0f, (z + 0.5f) * p))));
        ComEstrado.Add(pronto = Juntar(partes));
        return Estrados[(largura, profundidade)] = pronto;
    }

    /// <summary>
    /// Toras à esquerda, entre estacas, e tábuas à direita, com o cavalete comprido no meio. Quem serra fica na frente, fora das pilhas.
    /// </summary>
    public static ArrayMesh Serraria { get; } = Juntar(
    [
        (Pecas["Estrado"], new Transform3D(Basis.FromScale(new Vector3(0.5f, Piso / AltoDoModelo, 1f)), new Vector3(0.5f, 0f, 1f))),
        (Pecas["Estrado"], new Transform3D(Basis.FromScale(new Vector3(0.5f, Piso / AltoDoModelo, 1f)), new Vector3(2.5f, 0f, 1f))),
        // Esticado a partir de onde a serra entra: a tora inteira cabe nele.
        (Pecas["Cavalete"], new Transform3D(Basis.FromScale(new Vector3(Escala, Escala, Escala * EsticaCavalete)), new Vector3(1.5f, 0f, 2.5f + 0.66f * (EsticaCavalete - 1f)))),
        .. from x in (float[])[-0.17f, 1.17f] from z in (float[])[0.3f, 1.5f]
           select (Pecas["Estaca"], new Transform3D(Basis.FromScale(new Vector3(Escala, 0.75f, Escala)), new Vector3(x, 0f, z))),
    ]);
    private const float EsticaCavalete = 1.8f;

    /// <summary>A serraria de antes, das partidas antigas: um estrado de cada lado e o cavalete no meio, com a origem no canto.</summary>
    public static ArrayMesh SerrariaEstreita { get; } = Juntar(
    [
        (Pecas["Estrado"], new Transform3D(Basis.FromScale(new Vector3(0.5f, Piso / AltoDoModelo, 1f)), new Vector3(0.5f, 0f, 1f))),
        (Pecas["Estrado"], new Transform3D(Basis.FromScale(new Vector3(0.5f, Piso / AltoDoModelo, 1f)), new Vector3(2.5f, 0f, 1f))),
        (Pecas["Cavalete"], new Transform3D(Basis.FromScale(Vector3.One * Escala), new Vector3(1.5f, 0f, 1.5f))),
    ]);

    /// <summary>Estrado com estacas dos lados, que seguram as toras.</summary>
    public static ArrayMesh DepositoDeMadeira { get; } = Juntar([(Estrado(2, 2), Transform3D.Identity), .. Estacas()]);

    public static Mesh Tora => Pecas["Tora0"];
    public static Mesh ToraSerrada => Pecas["ToraSerrada"];

    /// <summary>A serra e o lugar dela na mão direita, no espaço de repouso do Gelmo.</summary>
    public static (Mesh Malha, Transform3D NaMao) Serra => (Pecas["Serra"], Arquivo.Lugares["Serra"]);

    /// <summary>O que se guarda neste posto fica em cima de um estrado.</summary>
    public static bool TemEstrado(Mesh? posto) => posto is not null && (posto == Serraria || posto == SerrariaEstreita || posto == DepositoDeMadeira || ComEstrado.Contains(posto));

    /// <summary>Uma peça do armazém ou da serraria, pelo nome que ela tem no arquivo.</summary>
    public static Mesh Peca(string nome) => Pecas[nome];

    private static IEnumerable<(Mesh, Transform3D)> Estacas()
    {
        foreach (var x in (float[])[0f, 2f])
            foreach (var z in (float[])[0.1f, 1f, 1.9f])
                yield return (Pecas["Estaca"], new Transform3D(Basis.FromScale(new Vector3(Escala, x == 0f ? 1.15f : Escala, Escala)), new Vector3(x, 0f, z)));
    }

    /// <summary>Caixote de um lugar de 2x2, com a origem no meio do fundo.</summary>
    public static Mesh Caixote => Pecas["Caixote"];

    // Altura do recheio em cada nível: um quarto, metade, três quartos e cheio.
    private static readonly float[] Niveis = [0.33f, 0.66f, 0.99f, 1.32f];

    /// <summary>Nos postos, este item fica dentro de um caixote.</summary>
    public static bool EmCaixa(TipoItem tipo) => tipo.Recheio is { Caixa: true };

    /// <summary>A que altura do fundo do caixote fica o recheio, em quatro níveis, num lugar de 2x2.</summary>
    public static float AlturaDoRecheio(TipoItem tipo, int quantidade) =>
        Niveis[Mathf.Clamp((quantidade * 4 + tipo.Pilha - 1) / tipo.Pilha, 1, 4) - 1];

    /// <summary>Os itens que formam camadas ficam alinhados com o estrado; os outros são largados de qualquer jeito.</summary>
    public static bool EmCamadas(string forma) => forma is "bloco" or "tora" or "tabua" or "barra";

    /// <summary>O desenho de tantos itens num lugar, com a origem no chão, ou nulo se a forma não muda com a quantidade.</summary>
    public static ArrayMesh? Pilha(TipoItem tipo, int quantidade, int lado = 1)
    {
        if (Prontas.TryGetValue((tipo.Id, quantidade, lado), out var pronta)) return pronta;
        if (lado == 2 && ModelosJardim.Caixotes(tipo, quantidade) is { } feira) return Prontas[(tipo.Id, quantidade, lado)] = feira;
        // Num armazém, o que não tem arrumação própria vai em quatro montes, um por bloco.
        if (lado == 2 && tipo.Forma is not ("bloco" or "barra" or "tora" or "flecha"))
        {
            var montes = new List<(Mesh, Transform3D)>();
            for (var (k, resta) = (0, quantidade); k < 4 && resta > 0; k++, resta -= tipo.Pilha)
                montes.Add((Pilha(tipo, Mathf.Min(resta, tipo.Pilha)) ?? ModelosColonia.Item(tipo), new Transform3D(Basis.Identity, new Vector3(k % 2 - 0.5f, 0f, k / 2 - 0.5f))));
            return Prontas[(tipo.Id, quantidade, lado)] = Juntar(montes);
        }
        if (tipo.Forma == "flecha")
        {
            var quantas = Mathf.Clamp((quantidade + 4) / 5, 1, 20);
            return Prontas.TryGetValue((tipo.Id, quantas, 1), out var feixe) ? feixe : Prontas[(tipo.Id, quantas, 1)] = ModelosArqueiro.Feixe(tipo.Id, quantas);
        }
        if (ModelosJardim.Monte(tipo, quantidade) is { } monte) return monte;
        if (!EmCamadas(tipo.Forma)) return ModelosRecheio.Monte(tipo, quantidade);

        var partes = new List<(Mesh, Transform3D)>();
        if (tipo.Forma == "barra")
        {
            for (var i = 0; i < quantidade; i++) partes.Add((ModelosForno.Barra(tipo.Id), lado > 1 ? ModelosForno.NoEstrado(i) : ModelosForno.NaPilha(i, Vector3.Zero)));
            return Prontas[(tipo.Id, quantidade, lado)] = Juntar(partes);
        }
        // A pedra tem o mesmo tamanho em todo lugar: no muro, no chão, no estrado e na mochila.
        // Meia largura entre vizinhos, meia altura da peça e quanto cada camada sobe, já no tamanho final.
        var (afastado, meio, sobe) = tipo.Forma switch
        {
            "bloco" => (0.5f, 0.5f, 1f),
            "tora" => (RaioDaTora + 0.01f, RaioDaTora, RaioDaTora * 1.94f),
            _ => (0.5f * Escala, 0.111f * Escala, 0.222f * Escala),
        };
        for (var i = 0; i < quantidade; i++)
        {
            if (lado == EmFileira)
            {
                partes.Add((Pecas["Tora" + i % 2], new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2f), new Vector3((i % 3 - 1) * 2f * afastado, meio + i / 3 * sobe, 0f))));
                continue;
            }
            if (lado == EmColuna)
            {
                partes.Add((Pecas["Tora" + i % 2], new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2f), Vector3.Up * (meio + i * sobe))));
                continue;
            }
            var (camada, desvio) = (i / 2, i % 2 == 0 ? -afastado : afastado);
            // Sozinha na camada, a peça fica no meio.
            if (i % 2 == 0 && i == quantidade - 1) desvio = 0f;
            var giro = new Basis(Vector3.Up, camada % 2 * Mathf.Pi / 2f);
            var lugar = giro * new Vector3(0f, 0f, desvio) + Vector3.Up * (meio + camada * sobe);
            var malha = tipo.Forma switch { "bloco" => Pecas["Pedra" + i % 2], "tora" => Pecas["Tora" + i % 2], _ => Pecas["Tabua" + i % 2] };
            partes.Add((malha, new Transform3D(tipo.Forma is "bloco" or "tora" ? giro : giro.Scaled(Vector3.One * Escala), lugar)));
        }
        return Prontas[(tipo.Id, quantidade, lado)] = Juntar(partes);
    }

    /// <summary>Uma malha só, com uma superfície por material: a pilha inteira custa poucas chamadas de desenho.</summary>
    public static ArrayMesh Juntar(List<(Mesh Malha, Transform3D Lugar)> partes)
    {
        var grupos = new List<(Material? Material, SurfaceTool Uniao)>();
        foreach (var (malha, lugar) in partes)
            for (var i = 0; i < malha.GetSurfaceCount(); i++)
            {
                var material = malha.SurfaceGetMaterial(i);
                var grupo = grupos.FindIndex(g => g.Material == material);
                if (grupo < 0)
                {
                    grupo = grupos.Count;
                    grupos.Add((material, new SurfaceTool()));
                }
                grupos[grupo].Uniao.AppendFrom(malha, i, lugar);
            }
        var pronta = new ArrayMesh();
        foreach (var (material, uniao) in grupos)
        {
            uniao.SetMaterial(material);
            uniao.Commit(pronta);
        }
        return pronta;
    }

    /// <summary>As malhas e os lugares, por nome, de arquivos da pasta de modelos. Os lugares incluem os pontos sem malha.
    /// Se dois arquivos têm uma peça de mesmo nome, vale a do último.</summary>
    public static (Dictionary<string, Mesh> Malhas, Dictionary<string, Transform3D> Lugares) Abrir(params string[] arquivos)
    {
        var (malhas, lugares) = (new Dictionary<string, Mesh>(), new Dictionary<string, Transform3D>());
        foreach (var arquivo in arquivos)
        {
            var modelo = GD.Load<PackedScene>($"res://modelos/{arquivo}.glb").Instantiate();
            foreach (var no in modelo.FindChildren("*", "Node3D", true, false))
            {
                if (no is not Node3D ponto) continue;
                lugares[no.Name] = ponto.Transform;
                if (no is MeshInstance3D m) malhas[m.Name] = m.Mesh;
            }
            modelo.Free();
        }
        return (malhas, lugares);
    }
}
