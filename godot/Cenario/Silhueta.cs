using Godot;

namespace Jogo;

/// <summary>A silhueta de obra em três passadas: o que está escondido, a profundidade da casca e, por fim, a cor.</summary>
public static class Silhueta
{
    public static readonly Color Azul = new("22c4ff");

    private static readonly Shader Cor = GD.Load<Shader>("res://Shaders/silhueta.gdshader");
    private static readonly Shader Fundo = GD.Load<Shader>("res://Shaders/silhueta_fundo.gdshader");
    private static readonly Shader RaioX = GD.Load<Shader>("res://Shaders/silhueta_raiox.gdshader");

    public static ShaderMaterial Envolver(Material cor)
    {
        cor.RenderPriority = 0;
        var fundo = new ShaderMaterial { Shader = Fundo, RenderPriority = -1, NextPass = cor };
        // Antes de todas as cascas: assim só aparece atrás do que é opaco.
        return new ShaderMaterial { Shader = RaioX, RenderPriority = -2, NextPass = fundo };
    }

    private static readonly System.Collections.Generic.Dictionary<Color, ShaderMaterial> Prontas = [];

    /// <summary>A silhueta de obra que não está em foco: o mesmo azul, mais fraco.</summary>
    public static readonly Color Discreta = new("22c4ff73");

    /// <summary>Uma só por cor, para os modelos dividirem o material.</summary>
    public static ShaderMaterial Com(Color cor) => Prontas.TryGetValue(cor, out var pronta) ? pronta : Prontas[cor] = De(cor, cor.A < 1f ? cor.A : 0.7f);

    public static ShaderMaterial De(Color cor, float alfa = 0.7f)
    {
        var material = new ShaderMaterial { Shader = Cor };
        material.SetShaderParameter("cor", cor with { A = alfa });
        return Envolver(material);
    }

    /// <summary>Põe a silhueta em todas as malhas de um modelo já montado.</summary>
    public static void Vestir(Node no, Material material)
    {
        if (no is GeometryInstance3D geometria)
        {
            geometria.MaterialOverride = material;
            geometria.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        if (no is Label3D or Light3D) return;
        foreach (var filho in no.GetChildren()) Vestir(filho, material);
    }
}
