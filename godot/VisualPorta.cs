using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Porta com uma ou duas folhas. Abre sozinha para quem chega perto, a menos que esteja trancada.</summary>
public partial class VisualPorta : Node3D
{
    private const float DistanciaQueAbre = 1.7f;
    private const float Espessura = 0.14f;

    private static readonly StandardMaterial3D Material = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.85f };
    private static readonly StandardMaterial3D Fantasma = VisualColonia.MaterialFantasma(new Color(0.55f, 0.8f, 1f, 0.35f));

    private readonly Posto _posto;
    private readonly Node3D[] _folhas;
    private readonly MeshInstance3D[] _malhas;
    private readonly MeshInstance3D _tranca;
    private float _abertura;

    public VisualPorta(Posto posto)
    {
        _posto = posto;
        var largura = posto.Tipo.Largura;
        float altura = posto.Tipo.Porta!.Altura;
        // Origem no meio do vão, no chão. O nó fica dentro do modelo do posto, que tem a origem no canto.
        Position = new Vector3(posto.Largura / 2f, 0, posto.Profundidade / 2f);
        if (posto.Girado) Rotation = new Vector3(0, Mathf.Pi / 2f, 0);

        var folhas = largura > 1 ? 2 : 1;
        _folhas = new Node3D[folhas];
        _malhas = new MeshInstance3D[folhas + 1];
        for (var i = 0; i < folhas; i++)
        {
            var lado = i == 0 ? 1f : -1f;
            _folhas[i] = new Node3D { Position = new Vector3(-lado * (largura / 2f - 0.07f), 0, 0) };
            _malhas[i] = new MeshInstance3D { Mesh = Folha(posto.Tipo, (largura - 0.14f) / folhas - 0.01f, altura - 0.12f, lado) };
            _folhas[i].AddChild(_malhas[i]);
            AddChild(_folhas[i]);
        }
        _malhas[folhas] = new MeshInstance3D { Mesh = Batente(largura, altura) };
        AddChild(_malhas[folhas]);

        _tranca = new MeshInstance3D { Mesh = Tranca(largura), MaterialOverride = Material, Position = new Vector3(0, altura * 0.45f, 0), Visible = false };
        AddChild(_tranca);
    }

    public void Atualizar(Colonia colonia, float delta)
    {
        foreach (var malha in _malhas) malha.MaterialOverride = _posto.Pronto ? Material : Fantasma;
        _tranca.Visible = _posto is { Pronto: true, Trancada: true };

        var perto = false;
        if (_posto is { Pronto: true, Trancada: false })
        {
            var meio = new Vector3(_posto.Canto.X + _posto.Largura / 2f, _posto.Canto.Y, _posto.Canto.Z + _posto.Profundidade / 2f);
            foreach (var gelmo in colonia.Gelmos)
                perto |= VisualColonia.ParaGodot(gelmo.Posicao).DistanceTo(meio) < DistanciaQueAbre + _posto.Tipo.Largura / 2f - 0.5f;
        }
        _abertura = Mathf.MoveToward(_abertura, perto ? 1f : 0f, delta / (perto ? 0.25f : 0.5f));
        var angulo = Mathf.SmoothStep(0f, 1f, _abertura) * Mathf.DegToRad(100f);
        for (var i = 0; i < _folhas.Length; i++) _folhas[i].Rotation = new Vector3(0, i == 0 ? angulo : -angulo, 0);
    }

    private static ArrayMesh Folha(TipoPosto tipo, float largura, float altura, float lado)
    {
        var madeira = new Color("7a5638");
        var ferro = new Color("5b626b");
        var cobre = new Color("c9764a");
        var m = new ConstrutorMalha();
        const int tabuas = 4;
        for (var i = 0; i < tabuas; i++)
        {
            var x = lado * largura * (i + 0.5f) / tabuas;
            m.Caixa(new Vector3(x, 0.03f + altura / 2f, 0), new Vector3(largura / tabuas - 0.015f, altura, Espessura * 0.6f), madeira.Darkened(0.12f + 0.07f * (i % 3)), madeira);
        }

        var temFerro = tipo.Custo?.ContainsKey("base:barra_ferro") == true;
        var temCobre = tipo.Custo?.ContainsKey("base:barra_cobre") == true;
        var faixa = temFerro ? ferro : madeira.Darkened(0.35f);
        var faixas = tipo.Porta!.Altura > 2 ? 4 : temFerro ? 3 : 2;
        for (var i = 0; i < faixas; i++)
        {
            var y = altura * (i + 0.6f) / (faixas + 0.2f);
            m.Caixa(new Vector3(lado * largura / 2f, y, 0), new Vector3(largura * 0.98f, 0.13f, Espessura), faixa.Darkened(0.15f), faixa.Lightened(0.1f));
            if (!temFerro) continue;
            // Rebites.
            for (var r = 0; r < 3; r++)
                m.Caixa(new Vector3(lado * largura * (0.2f + 0.3f * r), y, 0), new Vector3(0.05f, 0.05f, Espessura + 0.05f), temCobre ? cobre : ferro.Lightened(0.3f), ferro.Lightened(0.3f));
        }
        m.Caixa(new Vector3(lado * largura * 0.86f, altura * 0.47f, 0), new Vector3(0.07f, 0.2f, Espessura + 0.12f), temCobre ? cobre : faixa.Darkened(0.3f), temCobre ? cobre.Lightened(0.2f) : faixa);
        return m.Terminar();
    }

    private static ArrayMesh Batente(float largura, float altura)
    {
        var madeira = new Color("4b3424");
        var m = new ConstrutorMalha();
        foreach (var x in (float[])[-largura / 2f + 0.04f, largura / 2f - 0.04f])
            m.Caixa(new Vector3(x, altura / 2f, 0), new Vector3(0.08f, altura, 0.3f), madeira, madeira.Lightened(0.1f));
        m.Caixa(new Vector3(0, altura - 0.05f, 0), new Vector3(largura, 0.1f, 0.3f), madeira, madeira.Lightened(0.1f));
        return m.Terminar();
    }

    /// <summary>Barra atravessada, visível dos dois lados.</summary>
    private static ArrayMesh Tranca(float largura)
    {
        var m = new ConstrutorMalha();
        foreach (var z in (float[])[-0.15f, 0.15f])
            m.Caixa(new Vector3(0, 0, z), new Vector3(largura * 1.02f, 0.16f, 0.1f), new Color("8a5a2e"), new Color("b07a42"));
        return m.Terminar();
    }
}
