using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Porta de uma folha só. Abre sozinha para quem chega perto, a menos que esteja trancada.</summary>
public partial class VisualPorta : Node3D
{
    private const float DistanciaQueAbre = 1.7f;
    // Medidas do modelo, feito em ferramentas/portas.py: o batente tem 2 de largura por 3 de altura.
    private const float LarguraDoModelo = 2f, AlturaDoModelo = 3f, Dobradica = 0.84f;

    private static readonly Dictionary<string, Mesh> Modelos = ModelosArmazem.Abrir("portas").Malhas;
    private static readonly StandardMaterial3D Material = new() { VertexColorUseAsAlbedo = true, Roughness = 0.75f };
    private static readonly ShaderMaterial Fantasma = Silhueta.De(Silhueta.Azul);

    private readonly Posto? _posto;
    private readonly Node3D _folha;
    private readonly MeshInstance3D[] _malhas;
    private readonly MeshInstance3D _tranca;
    private float _abertura;
    // Para que lado a folha vai: sempre para longe de quem chegou.
    private float _lado = 1f;

    public TipoPosto Tipo { get; }
    /// <summary>A silhueta enquanto a porta está em obra; muda com o foco.</summary>
    public Material Obra { get; set; } = Fantasma;

    public VisualPorta(Posto posto) : this(posto.Tipo)
    {
        _posto = posto;
        // Origem no meio do vão, no chão. O nó fica dentro do modelo do posto, que tem a origem no canto.
        Position = new Vector3(posto.Largura / 2f, 0, posto.Profundidade / 2f);
        if (posto.Girado) Rotation = new Vector3(0, Mathf.Pi / 2f, 0);
    }

    /// <summary>Sem posto, é a silhueta que acompanha o cursor.</summary>
    public VisualPorta(TipoPosto tipo)
    {
        Tipo = tipo;
        var largura = tipo.Largura;
        float altura = tipo.Porta!.Altura;

        var modelo = tipo.Custo?.ContainsKey("base:barra_ferro") != true ? "madeira" : tipo.Porta.Resistencia >= 500f ? "reforcada" : "ferro";
        // As portas das partidas antigas são menores: o mesmo modelo, encolhido.
        var corpo = new Node3D { Scale = new Vector3(largura / LarguraDoModelo, altura / AlturaDoModelo, 1f) };
        _folha = new Node3D { Position = new Vector3(-Dobradica, 0, 0) };
        _malhas = [new MeshInstance3D { Mesh = Modelos["Folha_" + modelo] }, new MeshInstance3D { Mesh = Modelos["Batente_" + modelo] }];
        _folha.AddChild(_malhas[0]);
        corpo.AddChild(_folha);
        corpo.AddChild(_malhas[1]);
        AddChild(corpo);

        _tranca = new MeshInstance3D { Mesh = Tranca(largura), MaterialOverride = Material, Position = new Vector3(0, altura * 0.45f, 0), Visible = false };
        AddChild(_tranca);
        foreach (var malha in _malhas) malha.MaterialOverride = Fantasma;
    }

    /// <summary>Põe a silhueta com o canto na célula.</summary>
    public void Por(Vector3I canto, bool girado)
    {
        var (l, p) = girado ? (Tipo.Profundidade, Tipo.Largura) : (Tipo.Largura, Tipo.Profundidade);
        Position = canto + new Vector3(l / 2f, 0, p / 2f);
        Rotation = new Vector3(0, girado ? Mathf.Pi / 2f : 0f, 0);
    }

    public void Atualizar(Colonia colonia, float delta)
    {
        if (_posto is null) return;
        foreach (var malha in _malhas) malha.MaterialOverride = _posto.Pronto ? Material : Obra;
        _tranca.Visible = _posto is { Pronto: true, Trancada: true };

        var perto = false;
        if (_posto is { Pronto: true, Trancada: false })
        {
            var meio = new Vector3(_posto.Canto.X + _posto.Largura / 2f, _posto.Canto.Y, _posto.Canto.Z + _posto.Profundidade / 2f);
            foreach (var gelmo in colonia.Gelmos)
            {
                var onde = VisualColonia.ParaGodot(gelmo.Posicao);
                if (onde.DistanceTo(meio) >= DistanciaQueAbre + _posto.Tipo.Largura / 2f - 0.5f) continue;
                // Com a porta fechada, o primeiro a chegar escolhe o lado.
                if (!perto && _abertura <= 0f) _lado = (onde - meio).Dot(GlobalBasis.Z) < 0f ? -1f : 1f;
                perto = true;
            }
        }
        _abertura = Mathf.MoveToward(_abertura, perto ? 1f : 0f, delta / (perto ? 0.4f : 0.6f));
        var angulo = Mathf.SmoothStep(0f, 1f, _abertura) * Mathf.DegToRad(100f) * _lado;
        _folha.Rotation = new Vector3(0, angulo, 0);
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
