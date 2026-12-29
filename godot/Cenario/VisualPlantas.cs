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
    // Tem folhas finas, que precisam aparecer dos dois lados.
    private const string Batateira = "base:batateira";
    private const string Plantada = "base:batateira_plantada";

    private readonly Dictionary<Planta, (MultiMesh[] Lotes, int Indice)> _lotes = [];

    /// <summary>Árvores plantadas durante o jogo: um lote por espécie, refeito quando alguma muda.</summary>
    private sealed class LoteNovo
    {
        public required MultiMesh Malha { get; init; }
        public List<Planta> Plantas { get; } = [];
        public bool Mudou { get; set; }
    }

    private readonly Dictionary<string, LoteNovo> _novas = [];
    private StandardMaterial3D _material = null!;
    private StandardMaterial3D _folhas = null!;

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
        _material = material;
        var folhas = (StandardMaterial3D)material.Duplicate();
        folhas.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        _folhas = folhas;

        foreach (var doTipo in plantas.GroupBy(p => p.Tipo))
        {
            var pequena = doTipo.Key is "base:tufo" or "base:flor_amarela" or "base:flor_rosa";
            var limites = pequena ? LimitesDasPequenas : LimitesDasGrandes;
            var modelos = limites.Select((_, detalhe) => ModelosPlantas.Criar(doTipo.Key, detalhe)).ToArray();

            foreach (var regiao in doTipo.GroupBy(p => ((int)p.X / LadoDaRegiao, (int)p.Z / LadoDaRegiao)))
                CriarLotes(regiao.ToArray(), regiao.Key, modelos, limites, pequena || doTipo.Key == Batateira ? folhas : material, !pequena);
        }
    }

    // A terra arada tem sempre o mesmo tamanho, por mais nova que seja a planta.
    private static Planta Terra(Planta planta) => planta with { Tipo = ModelosPlantas.Canteiro, Escala = 1f, Giro = 0f };

    public void Criar(Planta planta)
    {
        if (planta.Tipo == Plantada) Criar(Terra(planta));
        if (!_novas.TryGetValue(planta.Tipo, out var lote))
        {
            var malha = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = ModelosPlantas.Criar(planta.Tipo, 1) };
            _novas.Add(planta.Tipo, lote = new LoteNovo { Malha = malha });
            AddChild(new MultiMeshInstance3D { Multimesh = malha, MaterialOverride = planta.Tipo is Batateira or Plantada ? _folhas : _material });
        }
        lote.Plantas.Add(planta);
        lote.Mudou = true;
    }

    public override void _Process(double delta)
    {
        foreach (var lote in _novas.Values)
        {
            if (!lote.Mudou) continue;
            lote.Mudou = false;
            if (lote.Malha.InstanceCount < lote.Plantas.Count) lote.Malha.InstanceCount = lote.Plantas.Count * 2;
            lote.Malha.VisibleInstanceCount = lote.Plantas.Count;
            for (var i = 0; i < lote.Plantas.Count; i++)
            {
                var p = lote.Plantas[i];
                lote.Malha.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, p.Giro).Scaled(Vector3.One * p.Escala), new Vector3(p.X, p.Y, p.Z)));
            }
        }
    }

    /// <summary>Esconde uma planta colhida, minerada ou coberta por construção.</summary>
    public void Remover(Planta planta)
    {
        if (planta.Tipo == Plantada) Remover(Terra(planta));
        if (_novas.TryGetValue(planta.Tipo, out var novo) && novo.Plantas.Remove(planta))
        {
            novo.Mudou = true;
            return;
        }
        if (!_lotes.Remove(planta, out var lugar)) return;
        foreach (var lote in lugar.Lotes)
            lote.SetInstanceTransform(lugar.Indice, new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.0001f), Vector3.Down * 100f));
    }

    private void CriarLotes(Planta[] plantas, (int X, int Z) regiao, ArrayMesh[] modelos, float[] limites, Material material, bool sombra)
    {
        var origem = new Vector3((regiao.X + 0.5f) * LadoDaRegiao, plantas.Average(p => (float)p.Y), (regiao.Z + 0.5f) * LadoDaRegiao);
        var lotes = new MultiMesh[modelos.Length];
        for (var i = 0; i < plantas.Length; i++) _lotes[plantas[i]] = (lotes, i);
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

            lotes[detalhe] = lote;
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
