using System;
using Godot;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>
/// Desenha a água. As alturas vão para a placa de vídeo numa textura pequena, com um ponto por coluna do mapa,
/// e o shader levanta a superfície. Assim nenhuma malha é refeita quando o nível muda.
/// </summary>
public partial class VisualAgua : Node3D
{
    private const int LadoDaRegiao = 32;

    private Agua _agua = null!;
    private int _largura, _fundo, _versao = -1;
    private float[] _valores = [];
    private byte[] _bytes = [];
    private Image _imagem = null!;
    private ImageTexture _textura = null!;
    private MeshInstance3D[] _regioes = [];
    private ShaderMaterial _material = null!;
    private int _corte = Corte.Versao;

    public void Iniciar(Agua agua, Mundo mundo)
    {
        (_agua, _largura, _fundo) = (agua, mundo.Largura, mundo.Profundidade);
        _valores = new float[_largura * _fundo * 2];
        _bytes = new byte[_valores.Length * sizeof(float)];
        _imagem = Image.CreateEmpty(_largura, _fundo, false, Image.Format.Rgf);
        _textura = ImageTexture.CreateFromImage(_imagem);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/agua.gdshader") };
        material.SetShaderParameter("colunas", _textura);

        _material = material;

        var malha = Quadriculado(mundo.Altura);
        _regioes = new MeshInstance3D[_largura / LadoDaRegiao * (_fundo / LadoDaRegiao)];
        for (var i = 0; i < _regioes.Length; i++)
        {
            var (z, x) = Math.DivRem(i, _largura / LadoDaRegiao);
            _regioes[i] = new MeshInstance3D
            {
                Mesh = malha, MaterialOverride = material, Visible = false,
                Position = new Vector3(x * LadoDaRegiao, 0, z * LadoDaRegiao), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_regioes[i]);
        }
    }

    public override void _Process(double delta)
    {
        if (_corte != Corte.Versao)
        {
            _corte = Corte.Versao;
            _material.SetShaderParameter("corte", Corte.Ligado ? Corte.Altura : 1000f);
        }
        if (_agua is null || _versao == _agua.Versao) return;
        _versao = _agua.Versao;
        Span<bool> molhadas = stackalloc bool[_regioes.Length];
        for (var z = 0; z < _fundo; z++)
        for (var x = 0; x < _largura; x++)
        {
            var i = 2 * (x + _largura * z);
            var fundura = _agua.Profundidade(x, z);
            _valores[i + 1] = fundura;
            if (fundura <= 0f) continue;
            _valores[i] = _agua.Superficie(x, z);
            molhadas[x / LadoDaRegiao + _largura / LadoDaRegiao * (z / LadoDaRegiao)] = true;
        }
        Buffer.BlockCopy(_valores, 0, _bytes, 0, _bytes.Length);
        _imagem.SetData(_largura, _fundo, false, Image.Format.Rgf, _bytes);
        _textura.Update(_imagem);
        for (var i = 0; i < _regioes.Length; i++) _regioes[i].Visible = molhadas[i];
    }

    /// <summary>Um quadrado por coluna, sem vértices compartilhados, para cada uma poder sumir quando seca.</summary>
    private static ArrayMesh Quadriculado(int altura)
    {
        var superficie = new SurfaceTool();
        superficie.Begin(Mesh.PrimitiveType.Triangles);
        superficie.SetNormal(Vector3.Up);
        for (var z = 0; z < LadoDaRegiao; z++)
        for (var x = 0; x < LadoDaRegiao; x++)
        {
            superficie.SetUV2(new Vector2(x, z));
            foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(0, 0), (1, 0), (1, 1), (0, 0), (1, 1), (0, 1)])
                superficie.AddVertex(new Vector3(x + dx, 0, z + dz));
        }
        superficie.Index();
        var malha = superficie.Commit();
        // O shader muda a altura: sem isto, a Godot esconderia a água achando que ela está em y = 0.
        malha.CustomAabb = new Aabb(Vector3.Zero, new Vector3(LadoDaRegiao, altura, LadoDaRegiao));
        return malha;
    }
}
