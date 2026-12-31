using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Godot;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>Desenha o mundo: uma malha por pedaço, refeita só quando o pedaço muda.</summary>
public partial class VisualTerreno : Node3D
{
    private const int LadoDaTextura = 512;
    // O mesmo tamanho da lista em terreno.gdshader.
    private const int MaximoDeTexturas = 64;

    private readonly Dictionary<PosicaoPedaco, MeshInstance3D> _instancias = [];
    private readonly List<PosicaoPedaco> _alterados = [];
    private readonly MalhaPedaco _malha = new();
    private readonly ShaderMaterial _material = new();

    /// <summary>De 0, dia claro, a 1, noite: o cristal nas juntas aparece no escuro.</summary>
    public float Escuridao { set => _material.SetShaderParameter("escuridao", value); }

    private Mundo? _mundo;

    // A visão por camadas usa outra versão do shader: descartar pontos custa desempenho, e só ela precisa.
    private Shader _inteiro = null!, _cortado = null!;
    private MeshInstance3D _fundo = null!;
    private int _corte = -1;

    private void AtualizarCorte()
    {
        if (_corte == Corte.Versao) return;
        _corte = Corte.Versao;
        _fundo.Visible = Corte.Ligado;
        _material.Shader = Corte.Ligado ? _cortado : _inteiro;
        if (Corte.Ligado) _material.SetShaderParameter("altura_do_corte", Corte.Altura);
        foreach (var (pedaco, instancia) in _instancias) instancia.Visible = pedaco.Y * Mundo.LadoPedaco < Corte.Altura;
    }

    /// <summary>Todas as texturas de blocos, na ordem do catálogo.</summary>
    public Texture2DArray Texturas { get; private set; } = null!;
    private CatalogoBlocos? _catalogo;

    public void Iniciar(Mundo mundo, CatalogoBlocos catalogo, string pastaDeMods)
    {
        (_mundo, _catalogo) = (mundo, catalogo);
        _material.Shader = _inteiro = GD.Load<Shader>("res://Shaders/terreno.gdshader");
        _cortado = new Shader { Code = _inteiro.Code.Replace("shader_type spatial;", "shader_type spatial;\n#define CORTE") };
        // O mapa não tem face embaixo: esta fecha o fundo quando se olha por dentro da terra.
        _fundo = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(mundo.Largura, mundo.Profundidade), FlipFaces = true }, MaterialOverride = _material, Visible = false,
            Position = new Vector3(mundo.Largura / 2f, 0f, mundo.Profundidade / 2f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_fundo);
        var (variacoes, quantas) = (new int[MaximoDeTexturas], new int[MaximoDeTexturas]);
        Texturas = CarregarTexturas(catalogo, pastaDeMods, variacoes, quantas);
        _material.SetShaderParameter("variacao", variacoes);
        _material.SetShaderParameter("versoes", quantas);
        _material.SetShaderParameter("texturas", Texturas);
        _material.SetShaderParameter("manchas", Manchas());
        VisualPecas.Preparar(_material, _inteiro);
        AtualizarAlterados();
    }

    /// <summary>Nuvens de claro e escuro que emendam consigo mesmas. No jogo cobrem 64x64 blocos.</summary>
    private static ImageTexture Manchas()
    {
        const int lado = 128;
        var sorteio = new System.Random(5);
        var imagem = Image.CreateEmpty(lado, lado, false, Image.Format.R8);
        var (largas, miudas) = (Pontos(9), Pontos(30));
        for (var y = 0; y < lado; y++)
        for (var x = 0; x < lado; x++)
        {
            var tom = Ler(largas, 9, x, y) * 0.6f + Ler(miudas, 30, x, y) * 0.4f;
            tom = Mathf.SmoothStep(0.2f, 0.8f, tom);
            imagem.SetPixel(x, y, new Color(tom, tom, tom));
        }
        return ImageTexture.CreateFromImage(imagem);

        float[] Pontos(int n)
        {
            var pontos = new float[n * n];
            for (var i = 0; i < pontos.Length; i++) pontos[i] = sorteio.NextSingle();
            return pontos;
        }

        static float Ler(float[] pontos, int n, int x, int y)
        {
            float u = (float)x * n / lado, v = (float)y * n / lado;
            int x0 = (int)u, y0 = (int)v, x1 = (x0 + 1) % n, y1 = (y0 + 1) % n;
            float fx = Mathf.SmoothStep(0f, 1f, u - x0), fy = Mathf.SmoothStep(0f, 1f, v - y0);
            return Mathf.Lerp(Mathf.Lerp(pontos[y0 * n + x0], pontos[y0 * n + x1], fx), Mathf.Lerp(pontos[y1 * n + x0], pontos[y1 * n + x1], fx), fy);
        }
    }

    public override void _Process(double delta)
    {
        AtualizarAlterados();
        AtualizarCorte();
    }

    private void AtualizarAlterados()
    {
        if (_mundo is null || _catalogo is null) return;

        _alterados.Clear();
        _mundo.RetirarAlterados(_alterados);
        foreach (var pedaco in _alterados)
        {
            _malha.Montar(_mundo, _catalogo, pedaco);
            Aplicar(pedaco);
        }
    }

    private void Aplicar(PosicaoPedaco pedaco)
    {
        if (!_instancias.TryGetValue(pedaco, out var instancia))
        {
            if (_malha.Indices.Count == 0) return;
            instancia = new MeshInstance3D
            {
                Position = new Vector3(pedaco.X, pedaco.Y, pedaco.Z) * Mundo.LadoPedaco,
                Mesh = new ArrayMesh(),
            };
            instancia.Visible = pedaco.Y * Mundo.LadoPedaco < Corte.Altura;
            _instancias.Add(pedaco, instancia);
            AddChild(instancia);
        }

        var mesh = (ArrayMesh)instancia.Mesh;
        mesh.ClearSurfaces();
        if (_malha.Indices.Count == 0) return;
        Preencher(mesh, _malha);
        mesh.SurfaceSetMaterial(0, _material);
    }

    internal static void Preencher(ArrayMesh mesh, MalhaPedaco malha)
    {
        var dados = new Godot.Collections.Array();
        dados.Resize((int)Mesh.ArrayType.Max);
        dados[(int)Mesh.ArrayType.Vertex] = ParaGodot(malha.Vertices);
        dados[(int)Mesh.ArrayType.Normal] = ParaGodot(malha.Normais);
        dados[(int)Mesh.ArrayType.TexUV] =
            MemoryMarshal.Cast<System.Numerics.Vector2, Vector2>(CollectionsMarshal.AsSpan(malha.TexturaEBrilho)).ToArray();
        dados[(int)Mesh.ArrayType.Custom0] = MemoryMarshal.Cast<System.Numerics.Vector4, float>(CollectionsMarshal.AsSpan(malha.NaPeca)).ToArray();
        dados[(int)Mesh.ArrayType.Index] = malha.Indices.ToArray();
        // O canal extra leva quatro floats por vértice; a Godot precisa saber o formato.
        var formato = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
        // As quinas das peças que não são caixas só ocupam memória nos pedaços que têm alguma.
        if (malha.Quinas[0].Count > 0)
            for (var i = 0; i < malha.Quinas.Length; i++)
            {
                dados[(int)Mesh.ArrayType.Custom1 + i] = MemoryMarshal.Cast<System.Numerics.Vector4, float>(CollectionsMarshal.AsSpan(malha.Quinas[i])).ToArray();
                formato |= (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << ((int)Mesh.ArrayFormat.FormatCustom1Shift + i * (int)Mesh.ArrayFormat.FormatCustomBits));
            }
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, dados, null, null, formato);
    }

    public static ImageTexture CarregarTextura(string pastaDeMods, string id)
    {
        var imagem = LerImagem(pastaDeMods, id);
        imagem.GenerateMipmaps();
        return ImageTexture.CreateFromImage(imagem);
    }

    private static string CaminhoDaTextura(string pastaDeMods, string id)
    {
        var partes = id.Split(':');
        return Path.Combine(pastaDeMods, partes[0], "texturas", partes[1] + ".png");
    }

    private static Image LerImagem(string pastaDeMods, string id)
    {
        var caminho = CaminhoDaTextura(pastaDeMods, id);
        return Image.LoadFromFile(caminho) ?? throw new FileNotFoundException("Textura não encontrada.", caminho);
    }

    /// <summary>Junta as texturas dos mods numa pilha só, para o terreno usar um único material. "nome_2.png", "nome_3.png"... são outras
    /// versões de "nome.png": vão para o fim da pilha; variacoes diz onde a primeira delas ficou, e quantas, o total com a original.
    /// Com duas, o terreno troca a cada 4x4 blocos, e a borda delas precisa ser igual. Com três ou mais, ele recorta pedaços de 2x2, gira e espelha.</summary>
    private static Texture2DArray CarregarTexturas(CatalogoBlocos catalogo, string pastaDeMods, int[] variacoes, int[] quantas)
    {
        var imagens = new Godot.Collections.Array<Image>();
        if (catalogo.Texturas.Count > MaximoDeTexturas) throw new System.InvalidOperationException($"O terreno aceita até {MaximoDeTexturas} texturas; há {catalogo.Texturas.Count}.");
        var nomes = new List<string>(catalogo.Texturas);
        for (var i = 0; i < catalogo.Texturas.Count; i++)
        {
            (variacoes[i], quantas[i]) = (i, 1);
            while (File.Exists(CaminhoDaTextura(pastaDeMods, $"{nomes[i]}_{quantas[i] + 1}")))
            {
                if (quantas[i] == 1) variacoes[i] = nomes.Count;
                nomes.Add($"{nomes[i]}_{++quantas[i]}");
            }
        }
        foreach (var textura in nomes)
        {
            var imagem = LerImagem(pastaDeMods, textura);
            // A pilha exige imagens do mesmo formato e tamanho.
            // A transparência não apaga nada: é onde o bloco tem luz própria.
            imagem.Convert(Image.Format.Rgba8);
            if (imagem.GetWidth() != LadoDaTextura || imagem.GetHeight() != LadoDaTextura)
                imagem.Resize(LadoDaTextura, LadoDaTextura);
            imagem.GenerateMipmaps();
            imagens.Add(imagem);
        }

        var pilha = new Texture2DArray();
        pilha.CreateFromImages(imagens);
        return pilha;
    }

    // Os dois tipos são três floats em sequência, então basta copiar a memória.
    private static Vector3[] ParaGodot(List<System.Numerics.Vector3> lista) =>
        MemoryMarshal.Cast<System.Numerics.Vector3, Vector3>(CollectionsMarshal.AsSpan(lista)).ToArray();
}
