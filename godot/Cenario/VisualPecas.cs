using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Godot;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>Malhas de uma peça sozinha, para a prévia, as obras marcadas e as rachaduras.</summary>
public static class VisualPecas
{
    private static readonly Dictionary<(string Forma, bool Espelho), ArrayMesh> Modelos = [];

    /// <summary>A origem é o meio da célula da âncora. Leva os mesmos dados do terreno, para a silhueta ter a textura e as quinas da pedra pronta.</summary>
    public static ArrayMesh Modelo(CatalogoBlocos catalogo, TipoForma forma, bool espelho = false)
    {
        if (Modelos.TryGetValue((forma.Id, espelho), out var pronto)) return pronto;
        var malha = new MalhaPedaco();
        malha.MontarSozinha(catalogo, forma, catalogo.IndiceDe(forma.Material ?? "base:pedra_talhada"), espelho);
        var mesh = new ArrayMesh();
        VisualTerreno.Preencher(mesh, malha);
        Modelos.Add((forma.Id, espelho), mesh);
        return mesh;
    }

    /// <summary>Onde pôr o modelo para ele coincidir com a peça no mapa.</summary>
    public static Transform3D Lugar(Peca peca, float escala = 1f) => new(
        new Basis(Vector3.Up, -peca.Rot * Mathf.Pi / 2f).Scaled(Vector3.One * escala),
        VisualColonia.ParaGodot(peca.Ancora.Centro) + Vector3.Up * 0.5f);

    private static ShaderMaterial? _doTerreno;
    private static Shader? _fantasma;

    /// <summary>O material do terreno, para o que é bloco de verdade mas fica fora da grade.</summary>
    public static Material? DoTerreno => _doTerreno;

    /// <summary>O terreno empresta as texturas dele às silhuetas.</summary>
    internal static void Preparar(ShaderMaterial doTerreno, Shader inteiro)
    {
        _doTerreno = doTerreno;
        _fantasma ??= new Shader { Code = inteiro.Code.Replace("shader_type spatial;", "shader_type spatial;\n#define FANTASMA") };
    }

    /// <summary>A pedra de verdade, um pouco transparente. Quanto diz o peso da cor, que se multiplica pela de cada cópia.</summary>
    public static void Pintar(ShaderMaterial material, Color cor, float quanto)
    {
        material.Shader = _fantasma;
        foreach (var nome in (string[])["variacao", "versoes", "texturas", "manchas"]) material.SetShaderParameter(nome, _doTerreno!.GetShaderParameter(nome));
        material.SetShaderParameter("tinta", cor);
        material.SetShaderParameter("quanto_tinge", quanto);
    }
}
