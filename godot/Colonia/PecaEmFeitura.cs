using System;
using System.Linq;
using Godot;

namespace Jogo;

/// <summary>A peça que toma forma em cima da mesa ou da bigorna: a silhueta inteira e, por dentro, só a parte já feita.</summary>
public partial class PecaEmFeitura : Node3D
{
    private static readonly Shader NaBigorna = GD.Load<Shader>("res://Shaders/na_bigorna.gdshader");
    private static readonly StandardMaterial3D Silhueta = VisualColonia.MaterialFantasma(new Color(0.45f, 0.85f, 0.9f, 0.25f));

    private readonly Func<string, Mesh> _modelo;
    private readonly MeshInstance3D _vulto = new() { MaterialOverride = Silhueta, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private readonly MeshInstance3D _peca = new();
    private readonly ShaderMaterial _feito = new() { Shader = NaBigorna };
    private string _fazendo = "";

    /// <summary>Calor: 1 deixa em brasa o que acabou de ser batido; 0 é trabalho a frio.</summary>
    public PecaEmFeitura(Func<string, Mesh> modelo, float calor)
    {
        _modelo = modelo;
        _feito.SetShaderParameter("calor", calor);
        _peca.MaterialOverride = _feito;
        AddChild(_vulto);
        AddChild(_peca);
        Visible = false;
    }

    /// <summary>Item nulo: não há nada sendo feito.</summary>
    public void Mostrar(string? item, float feito)
    {
        Visible = item is not null;
        if (item is null) return;
        if (_fazendo != item)
        {
            _fazendo = item;
            var malha = _modelo(item);
            _vulto.Mesh = _peca.Mesh = malha;
            _feito.SetShaderParameter("imagem", (malha.SurfaceGetMaterial(0) as BaseMaterial3D)?.AlbedoTexture!);
            var pontos = malha.GetFaces();
            _feito.SetShaderParameter("de", pontos.Min(p => p.X));
            _feito.SetShaderParameter("ate", pontos.Max(p => p.X));
        }
        _feito.SetShaderParameter("feito", Mathf.Clamp(feito, 0.02f, 1f));
    }
}
