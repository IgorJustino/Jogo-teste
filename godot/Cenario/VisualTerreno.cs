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

    /// <summary>Todas as texturas de blocos, na ordem do catálogo.</summary>
    public Texture2DArray Texturas { get; private set; } = null!;
    private CatalogoBlocos? _catalogo;

    public void Iniciar(Mundo mundo, CatalogoBlocos catalogo, string pastaDeMods)
    {
        (_mundo, _catalogo) = (mundo, catalogo);
        _material.Shader = GD.Load<Shader>("res://Shaders/terreno.gdshader");
        var variacoes = new int[MaximoDeTexturas];
        Texturas = CarregarTexturas(catalogo, pastaDeMods, variacoes);
        _material.SetShaderParameter("variacao", variacoes);
        _material.SetShaderParameter("texturas", Texturas);
        AtualizarAlterados();
    }

    public override void _Process(double delta) => AtualizarAlterados();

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
            _instancias.Add(pedaco, instancia);
            AddChild(instancia);
        }

        var mesh = (ArrayMesh)instancia.Mesh;
        mesh.ClearSurfaces();
        if (_malha.Indices.Count == 0) return;

        var dados = new Godot.Collections.Array();
        dados.Resize((int)Mesh.ArrayType.Max);
        dados[(int)Mesh.ArrayType.Vertex] = ParaGodot(_malha.Vertices);
        dados[(int)Mesh.ArrayType.Normal] = ParaGodot(_malha.Normais);
        dados[(int)Mesh.ArrayType.TexUV] =
            MemoryMarshal.Cast<System.Numerics.Vector2, Vector2>(CollectionsMarshal.AsSpan(_malha.TexturaEBrilho)).ToArray();
        dados[(int)Mesh.ArrayType.Custom0] = MemoryMarshal.Cast<System.Numerics.Vector4, float>(CollectionsMarshal.AsSpan(_malha.NaPeca)).ToArray();
        dados[(int)Mesh.ArrayType.Index] = _malha.Indices.ToArray();
        // O canal extra leva quatro floats por vértice; a Godot precisa saber o formato.
        var formato = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
        // As quinas das peças que não são caixas só ocupam memória nos pedaços que têm alguma.
        if (_malha.Quinas[0].Count > 0)
            for (var i = 0; i < _malha.Quinas.Length; i++)
            {
                dados[(int)Mesh.ArrayType.Custom1 + i] = MemoryMarshal.Cast<System.Numerics.Vector4, float>(CollectionsMarshal.AsSpan(_malha.Quinas[i])).ToArray();
                formato |= (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << ((int)Mesh.ArrayFormat.FormatCustom1Shift + i * (int)Mesh.ArrayFormat.FormatCustomBits));
            }
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, dados, null, null, formato);
        mesh.SurfaceSetMaterial(0, _material);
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

    /// <summary>Junta as texturas dos mods numa pilha só, para o terreno usar um único material. Se existir
    /// "nome_2.png", ele é a segunda versão de "nome.png": vai para o fim da pilha, e variacoes diz onde ficou.</summary>
    private static Texture2DArray CarregarTexturas(CatalogoBlocos catalogo, string pastaDeMods, int[] variacoes)
    {
        var imagens = new Godot.Collections.Array<Image>();
        if (catalogo.Texturas.Count > MaximoDeTexturas) throw new System.InvalidOperationException($"O terreno aceita até {MaximoDeTexturas} texturas; há {catalogo.Texturas.Count}.");
        var nomes = new List<string>(catalogo.Texturas);
        for (var i = 0; i < catalogo.Texturas.Count; i++)
        {
            variacoes[i] = i;
            if (!File.Exists(CaminhoDaTextura(pastaDeMods, nomes[i] + "_2"))) continue;
            variacoes[i] = nomes.Count;
            nomes.Add(nomes[i] + "_2");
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
