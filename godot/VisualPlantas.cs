using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>
/// Desenha as plantas em lotes: um MultiMesh envia o modelo uma vez e o repete em várias
/// posições. Cada região do mapa tem um lote por nível de detalhe (LOD), trocado pela distância.
/// </summary>
public partial class VisualPlantas : Node3D
{
    private const int LadoDaRegiao = 32;

    private static readonly float[] LimitesDasGrandes = [70f, 150f, 0f];
    private static readonly float[] LimitesDasPequenas = [45f, 110f];

    public void Iniciar(IReadOnlyList<Planta> plantas)
    {
        var material = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.95f,
            MetallicSpecular = 0.2f,
        };
        var folhas = (StandardMaterial3D)material.Duplicate();
        folhas.CullMode = BaseMaterial3D.CullModeEnum.Disabled;

        foreach (var doTipo in plantas.GroupBy(p => p.Tipo))
        {
            var pequena = doTipo.Key is "base:tufo" or "base:flor_amarela" or "base:flor_rosa";
            var limites = pequena ? LimitesDasPequenas : LimitesDasGrandes;
            var modelos = limites.Select((_, detalhe) => ModelosPlantas.Criar(doTipo.Key, detalhe)).ToArray();

            foreach (var regiao in doTipo.GroupBy(p => ((int)p.X / LadoDaRegiao, (int)p.Z / LadoDaRegiao)))
                CriarLotes(regiao.ToArray(), regiao.Key, modelos, limites, pequena ? folhas : material, !pequena);
        }
    }

    private void CriarLotes(Planta[] plantas, (int X, int Z) regiao, ArrayMesh[] modelos, float[] limites, Material material, bool sombra)
    {
        var origem = new Vector3((regiao.X + 0.5f) * LadoDaRegiao, plantas.Average(p => (float)p.Y), (regiao.Z + 0.5f) * LadoDaRegiao);
        for (var detalhe = 0; detalhe < modelos.Length; detalhe++)
        {
            var lote = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = modelos[detalhe],
                InstanceCount = plantas.Length,
            };
            for (var i = 0; i < plantas.Length; i++)
            {
                var p = plantas[i];
                var basis = new Basis(Vector3.Up, p.Giro).Scaled(Vector3.One * p.Escala);
                lote.SetInstanceTransform(i, new Transform3D(basis, new Vector3(p.X, p.Y, p.Z) - origem));
            }

            AddChild(new MultiMeshInstance3D
            {
                Multimesh = lote,
                Position = origem,
                MaterialOverride = material,
                CastShadow = sombra ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeBegin = detalhe == 0 ? 0f : limites[detalhe - 1],
                VisibilityRangeEnd = limites[detalhe],
            });
        }
    }
}
