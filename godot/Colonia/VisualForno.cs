using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>
/// Forno de pedra ou fundição: o corpo, as barras prontas, o contorno das que faltam, o fogo e a fumaça. Dois fornos de pedra lado
/// a lado aparecem como um só, mas cada um continua com o próprio trabalho: o da esquerda desenha o corpo dos dois.
/// </summary>
public partial class VisualForno : Node3D
{
    // As medidas da mesa e das pilhas em ferramentas/fundicao.py, nas unidades do arquivo.
    private const float Mesa = 0.53f, Frente = 0.3f, Abrigo = 0.26f, MinerioBaixo = 1.25f, MinerioAlto = 5.05f;
    private const int NaMesa = 4, NaFrente = 6, NoAbrigo = 8;

    private static readonly Shader Derretido = GD.Load<Shader>("res://Shaders/metal_derretido.gdshader"), Minerio = GD.Load<Shader>("res://Shaders/minerio_no_cofre.gdshader");
    private static readonly StandardMaterial3D Brasa = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
    private static readonly StandardMaterial3D Contorno = VisualColonia.MaterialFantasma(new Color(0.45f, 0.85f, 0.9f, 0.22f));
    private static readonly StandardMaterial3D Fumaca = new() { VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 1f };
    private static readonly SphereMesh Bolinha = new() { Radius = 0.17f, Height = 0.34f, RadialSegments = 8, Rings = 4, Material = Fumaca };
    private static readonly Curve Cresce = CriarCurva();
    private static readonly Gradient Some = new() { Offsets = [0f, 0.25f, 1f], Colors = [new Color(0.7f, 0.68f, 0.65f, 0f), new Color(0.75f, 0.73f, 0.7f, 0.5f), new Color(0.85f, 0.84f, 0.82f, 0f)] };

    private readonly Posto _posto;
    private readonly bool _fundicao;
    private readonly MeshInstance3D _corpo = new(), _fogo = new() { MaterialOverride = Brasa, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private readonly MeshInstance3D? _roda, _tanque, _estoque;
    private readonly ShaderMaterial? _metal, _minerio;
    private readonly MultiMesh _barras = Lote(), _vagas = Lote();
    private readonly MeshInstance3D [] _novas = [new() { Visible = false }, new() { Visible = false }, new() { Visible = false }, new() { Visible = false }];
    private readonly OmniLight3D _luz = new() { LightColor = new Color("ff9a45"), OmniRange = 4.5f };
    private readonly CpuParticles3D _fumaca = CriarFumaca();
    private readonly List<Transform3D> _lugares = [];
    private readonly List<(Celula Celula, int Primeiro, int Cabem, bool Mostra)> _pilhas = [];

    private ModelosForno.Modelo _modelo = null!;
    private VisualForno? _parceiro;
    private bool _escondido;
    private string _barra = "";
    private int _desenhado = -1;
    private float _nivel, _calor, _tempo;

    /// <summary>Quem está fundindo agora; o visual da colônia preenche a cada quadro.</summary>
    public Gelmo? Quem { get; set; }

    public VisualForno(Posto posto)
    {
        _posto = posto;
        _fundicao = posto.Tipo.Id == "base:fundicao";
        foreach (var no in (Node3D[])[_corpo, _fogo, .. _novas, _luz, _fumaca]) AddChild(no);
        AddChild(new MultiMeshInstance3D { Multimesh = _barras });
        AddChild(new MultiMeshInstance3D { Multimesh = _vagas, MaterialOverride = Contorno, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        if (_fundicao)
        {
            var pecas = ModelosForno.Fundicao.Pecas;
            AddChild(_roda = new MeshInstance3D { Mesh = pecas["Roda"] });
            AddChild(_tanque = new MeshInstance3D { Mesh = pecas["Metal"], MaterialOverride = _metal = Tinta(Derretido, pecas["Metal"]), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            AddChild(_estoque = new MeshInstance3D { Mesh = pecas["Estoque"], MaterialOverride = _minerio = Tinta(Minerio, pecas["Estoque"]), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        Unir(null, false);
    }

    /// <summary>Junta este forno ao vizinho. Quem está à direita só guarda as barras do lado dele.</summary>
    public void Unir(VisualForno? parceiro, bool aDireita)
    {
        if (_lugares.Count > 0 && _parceiro == parceiro && _escondido == aDireita) return;
        (_parceiro, _escondido, _desenhado) = (parceiro, aDireita, -1);
        _modelo = _fundicao ? ModelosForno.Fundicao : parceiro is null ? ModelosForno.Simples : ModelosForno.Duplo;
        var lugar = aDireita ? _modelo.NoPosto.Translated(Vector3.Left * _posto.Largura) : _modelo.NoPosto;
        (_corpo.Mesh, _corpo.Transform) = (_modelo.Pecas["Corpo"], lugar);
        (_fogo.Mesh, _fogo.Transform) = (_modelo.Pecas["Fogo"], lugar);
        _corpo.Visible = !aDireita;
        _fumaca.Position = lugar * _modelo.Chamine;
        _luz.Position = _fundicao ? lugar * new Vector3(0f, 1.2f, -1.2f) : new Vector3(1f, 0.8f, 1.2f);
        if (_roda is not null) _roda.Transform = lugar * new Transform3D(Basis.Identity, _modelo.Lugar("Roda"));
        if (_tanque is not null) _tanque.Transform = _estoque!.Transform = lugar;

        _lugares.Clear();
        _pilhas.Clear();
        if (_fundicao)
        {
            for (var i = 0; i < _posto.Saidas.Count; i++) Pilha(_posto.Saidas[i], NaFrente, true, lugar * new Vector3((i - 1) * 1.99f, Frente, -1.02f));
            // A célula do fundo é a última pilha do abrigo.
            for (var i = 0; i < _posto.Profundidade; i++)
                Pilha(_posto.Canto with { Z = _posto.Canto.Z + _posto.Profundidade - 1 - i }, NoAbrigo, false, lugar * new Vector3(-3.97f, Abrigo, -(1.03f + i * 1.83f)));
        }
        else
        {
            _pilhas.Add((_posto.Saidas[0], 0, NaMesa, true));
            var (largura, porFila) = parceiro is null ? (4f, 2) : (8f, 4);
            for (var fila = 0; fila < 2; fila++)
                for (var i = aDireita ? 2 : 0; i < (aDireita ? 4 : 2); i++)
                    _lugares.Add(new Transform3D(Basis.Identity, lugar * new Vector3(-largura / 2f + 0.1f + (i + 0.5f) * (largura - 0.2f) / porFila, Mesa, -(0.6f + fila * 0.95f)) + Vector3.Up * ModelosForno.Alta / 2f));
        }
        if (_barras.InstanceCount < _lugares.Count) _barras.InstanceCount = _vagas.InstanceCount = _lugares.Count;
    }

    private void Pilha(Celula celula, int cabem, bool mostra, Vector3 chao)
    {
        _pilhas.Add((celula, _lugares.Count, cabem, mostra));
        for (var i = 0; i < cabem; i++) _lugares.Add(ModelosForno.NaPilha(i, chao));
    }

    public void Atualizar(Colonia colonia, float delta)
    {
        var aceso = _posto.EmUso || _parceiro is { _posto.EmUso: true };
        _fogo.Visible = aceso && !_escondido;
        _fumaca.Emitting = aceso && !_escondido;
        _luz.Visible = _posto.EmUso;
        if (aceso)
        {
            _tempo += delta;
            var tremor = 0.94f + 0.05f * Mathf.Sin(_tempo * 11f + _posto.Id) + 0.04f * Mathf.Sin(_tempo * 23f);
            // Cresce a partir da grelha, e não do chão.
            const float grelha = 0.66f;
            _fogo.Transform = _corpo.Transform * new Transform3D(Basis.FromScale(new Vector3(1f, tremor, 1f)), Vector3.Up * grelha * (1f - tremor));
            _luz.LightEnergy = 1.7f * tremor;
        }

        var sai = _posto.Receita.Sai!;
        if (_barra != sai)
        {
            (_barra, _desenhado) = (sai, -1);
            _barras.Mesh = _vagas.Mesh = ModelosForno.Barra(sai);
            foreach (var nova in _novas) nova.Mesh = _barras.Mesh;
            var (escuro, meio, claro, veio) = sai.Contains("cobre") ? ("a8431c", "ee7b3e", "ffc08e", "4c9a78") : sai.Contains("estanho") ? ("5f6675", "aab2c4", "eef1f8", "c3cad8")
                : sai.Contains("bronze") ? ("8a4a12", "e39a2c", "ffdf8a", "a8623c") : ("20262d", "56636f", "b4c2cf", "a8623c");
            _metal?.SetShaderParameter("escuro", new Color(escuro));
            _metal?.SetShaderParameter("meio", new Color(meio));
            _metal?.SetShaderParameter("claro", new Color(claro));
            _minerio?.SetShaderParameter("veio", new Color(veio));
        }

        // O número junta as quantidades e se há trabalho: só com mudança as barras são postas de novo.
        var conta = _posto.EmUso ? 1 : 0;
        foreach (var p in _pilhas) conta = conta * 40 + Quantas(colonia, p.Celula);
        if (conta != _desenhado) PorBarras(colonia, conta);

        var fazendo = Quem is not null && _posto.Receita.Segundos > 0f;
        var feito = fazendo ? Mathf.Clamp(Quem!.Trabalho / _posto.Receita.Segundos, 0.03f, 1f) : 0f;
        var novas = 0;
        if (fazendo)
            foreach (var (celula, primeiro, cabem, mostra) in _pilhas)
            {
                var ha = Quantas(colonia, celula);
                if (!mostra || ha + _posto.Receita.Quantidade > cabem) continue;
                for (; novas < Mathf.Min(_posto.Receita.Quantidade, _novas.Length); novas++)
                {
                    // O metal enche a forma de baixo para cima.
                    var lugar = _lugares[primeiro + ha + novas];
                    lugar.Origin += Vector3.Down * ModelosForno.Alta * (1f - feito) / 2f;
                    _novas[novas].Transform = lugar.ScaledLocal(new Vector3(1f, feito, 1f));
                }
                break;
            }
        for (var i = 0; i < _novas.Length; i++) _novas[i].Visible = i < novas;

        if (_fundicao) MoverFundicao(colonia, delta);
        Quem = null;
    }

    private void MoverFundicao(Colonia colonia, float delta)
    {
        var ha = 0;
        foreach (var c in _posto.Entradas)
            if (colonia.ItemEm(c) is { } monte && monte.Tipo.Contains("minerio")) ha += monte.Quantidade;
        // Sobe e desce aos poucos, e não de uma viagem para a outra.
        _nivel = Mathf.MoveToward(_nivel, ha, delta * Mathf.Max(12f, Mathf.Abs(ha - _nivel) * 2f));
        _estoque!.Visible = _nivel > 0f;
        _minerio!.SetShaderParameter("nivel", MinerioBaixo + (MinerioAlto - MinerioBaixo) * _nivel / 150f);
        _calor = Mathf.MoveToward(_calor, _posto.EmUso ? 1f : 0f, delta * 0.4f);
        _metal!.SetShaderParameter("calor", _calor);
        // A correia do estoque só anda com a fundição acesa.
        if (_posto.EmUso) _roda!.RotateObjectLocal(Vector3.Right, delta * 1.6f);
    }

    private static int Quantas(Colonia colonia, Celula c) => colonia.ItemEm(c)?.Quantidade ?? 0;

    private void PorBarras(Colonia colonia, int conta)
    {
        _desenhado = conta;
        var (prontas, vagas) = (0, 0);
        foreach (var (celula, primeiro, cabem, mostra) in _pilhas)
        {
            var ha = Quantas(colonia, celula);
            for (var i = 0; i < cabem; i++)
                if (i < ha) _barras.SetInstanceTransform(prontas++, _lugares[primeiro + i]);
                else if (mostra && _posto.EmUso) _vagas.SetInstanceTransform(vagas++, _lugares[primeiro + i]);
        }
        (_barras.VisibleInstanceCount, _vagas.VisibleInstanceCount) = (prontas, vagas);
    }

    private static MultiMesh Lote() => new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };

    private static ShaderMaterial Tinta(Shader shader, Mesh malha)
    {
        var tinta = new ShaderMaterial { Shader = shader };
        if (malha.SurfaceGetMaterial(0) is BaseMaterial3D pele) tinta.SetShaderParameter("imagem", pele.AlbedoTexture);
        return tinta;
    }

    public static CpuParticles3D CriarFumaca() => new()
    {
        Emitting = false, Amount = 9, Lifetime = 3.2, Mesh = Bolinha, Direction = Vector3.Up, Spread = 9f, InitialVelocityMin = 0.45f, InitialVelocityMax = 0.7f,
        Gravity = new Vector3(0.12f, 0.05f, 0f), ScaleAmountMin = 0.7f, ScaleAmountMax = 1.1f, ScaleAmountCurve = Cresce, ColorRamp = Some, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    private static Curve CriarCurva()
    {
        var curva = new Curve { MaxValue = 3f };
        curva.AddPoint(new Vector2(0f, 0.5f));
        curva.AddPoint(new Vector2(1f, 2.3f));
        return curva;
    }
}
