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

    private readonly Dictionary<Planta, (MultiMesh[] Lotes, int Indice, Vector3 Origem)> _lotes = [];

    /// <summary>O que foi plantado ou mudou durante o jogo: um lote por espécie e região, refeito quando algo nele muda.</summary>
    private sealed class LoteNovo
    {
        public required MultiMesh[] Niveis { get; init; }
        public required Vector3 Origem { get; init; }
        public List<Planta> Plantas { get; } = [];
        public bool Mudou { get; set; }
    }

    private readonly Dictionary<(string Tipo, int X, int Z), LoteNovo> _novas = [];
    private static (string, int, int) Chave(Planta p) => (p.Tipo, (int)p.X / Lado(p.Tipo), (int)p.Z / Lado(p.Tipo));

    // Arbustos são poucos: uma região maior junta mais deles em cada envio à placa de vídeo.
    private static int Lado(string tipo) => ModelosJardim.Arbusto(tipo) ? LadoDaRegiao * 2 : LadoDaRegiao;

    // O machado acertou: a árvore inclina depressa para longe dele e volta devagar.
    private const float Balanco = 1.3f * Mathf.Pi / 180f, Ida = 0.05f, Volta = 0.3f;
    private readonly Dictionary<Planta, (Vector3 Eixo, float Tempo)> _balancos = [];
    private readonly List<Planta> _balancando = [];
    private StandardMaterial3D _material = null!;
    private StandardMaterial3D _folhas = null!;

    private static readonly float[] LimitesDasGrandes = [70f, 150f, 0f];
    // A copa folhuda tem mais triângulos: o detalhe cheio fica só para as árvores perto da câmera.
    private static readonly float[] LimitesDasArvores = [38f, 95f, 0f];
    private static readonly float[] LimitesDasPequenas = [26f, 85f];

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

        plantas = [.. plantas.Select(Vestir)];
        foreach (var doTipo in plantas.Concat(plantas.Select(Chao).OfType<Planta>()).GroupBy(p => p.Tipo))
        {
            var limites = Limites(doTipo.Key);
            var modelos = limites.Select((_, detalhe) => Modelo(doTipo.Key, detalhe)).ToArray();

            foreach (var regiao in doTipo.GroupBy(p => ((int)p.X / Lado(p.Tipo), (int)p.Z / Lado(p.Tipo))))
                CriarLotes(regiao.ToArray(), regiao.Key, modelos, limites);
        }
    }

    private static readonly float[] LimitesDoJardim = [32f, 120f], LimiteDaRelva = [90f], LimitesDosArbustos = [42f, 0f];

    private static float[] Limites(string tipo) =>
        tipo == ModelosJardim.Relva ? LimiteDaRelva : ModelosJardim.Capim(tipo) ? LimitesDasPequenas : ModelosJardim.Arbusto(tipo) ? LimitesDosArbustos : ModelosJardim.TemPlanta(tipo) ? LimitesDoJardim : ModelosArvores.DoArquivo(tipo) ? LimitesDasArvores : LimitesDasGrandes;

    /// <summary>Nulo quando a malha já traz os próprios materiais.</summary>
    private Material? Material(string tipo, Mesh malha) =>
        ModelosJardim.TemPlanta(tipo) ? null : ModelosArvores.DoArquivo(tipo) ? ModelosArvores.Material(malha) : tipo == ModelosPlantas.Canteiro ? ModelosPlantas.MaterialDaTerra : tipo is Batateira or Plantada ? _folhas : _material;

    // A flor, o capim e os arbustos são pequenos demais para a sombra valer o que custa.
    private static bool Sombra(string tipo) => tipo != ModelosPlantas.Canteiro && !ModelosJardim.TemPlanta(tipo);

    /// <summary>As árvores vêm do Blender, com a própria imagem; o resto é feito por código, com a cor nos vértices.</summary>
    private static Mesh Modelo(string tipo, int detalhe) => ModelosJardim.TemPlanta(tipo) ? ModelosJardim.Planta(tipo, detalhe) : ModelosArvores.DoArquivo(tipo) ? ModelosArvores.Malha(tipo, detalhe) : tipo == ModelosPlantas.Canteiro ? ModelosPlantas.TerraArada : ModelosPlantas.Criar(tipo, detalhe);

    // A terra arada e a relva têm sempre o mesmo tamanho, por mais nova que seja a planta.
    private static Planta? Chao(Planta planta) => ModelosJardim.Chao(planta.Tipo) is { } chao ? planta with { Tipo = chao, Escala = 1f, Giro = 0f } : null;

    /// <summary>A simulação conhece só "arbusto"; aqui ele ganha um dos desenhos.</summary>
    private static Planta Vestir(Planta planta) => planta with { Tipo = ModelosJardim.Desenho(planta.Tipo, planta.X, planta.Z) };

    public void Criar(Planta planta)
    {
        planta = Vestir(planta);
        if (Chao(planta) is { } chao) Criar(chao);
        if (!_novas.TryGetValue(Chave(planta), out var lote))
        {
            var limites = Limites(planta.Tipo);
            var niveis = limites.Select((_, detalhe) => new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Modelo(planta.Tipo, detalhe) }).ToArray();
            var (_, x, z) = Chave(planta);
            var origem = new Vector3((x + 0.5f) * Lado(planta.Tipo), planta.Y, (z + 0.5f) * Lado(planta.Tipo));
            _novas.Add(Chave(planta), lote = new LoteNovo { Niveis = niveis, Origem = origem });
            for (var i = 0; i < niveis.Length; i++) AddChild(Instancia(niveis[i], planta.Tipo, origem, limites, i));
        }
        lote.Plantas.Add(planta);
        lote.Mudou = true;
    }

    public void Balancar(Planta planta, (int X, int Z) rumo) => _balancos[Vestir(planta)] = (Vector3.Up.Cross(new Vector3(rumo.X, 0, rumo.Z).Normalized()), 0f);

    private void Balancar(float delta)
    {
        if (_balancos.Count == 0) return;
        _balancando.Clear();
        _balancando.AddRange(_balancos.Keys);
        foreach (var planta in _balancando)
        {
            var (eixo, tempo) = _balancos[planta];
            tempo += delta;
            var quanto = tempo < Ida ? tempo / Ida : Mathf.Max(0f, 1f - (tempo - Ida) / Volta);
            if (tempo >= Ida + Volta) _balancos.Remove(planta);
            else _balancos[planta] = (eixo, tempo);
            var pose = Pose(planta);
            // O eixo vira nulo se quem bateu estava na mesma coluna.
            if (eixo != Vector3.Zero) pose.Basis = new Basis(eixo, Balanco * quanto) * pose.Basis;
            if (_lotes.TryGetValue(planta, out var lugar))
                foreach (var lote in lugar.Lotes) lote.SetInstanceTransform(lugar.Indice, pose with { Origin = pose.Origin - lugar.Origem });
            else if (_novas.TryGetValue(Chave(planta), out var novo) && novo.Plantas.IndexOf(planta) is var i and >= 0)
                foreach (var lote in novo.Niveis)
                    if (i < lote.VisibleInstanceCount) lote.SetInstanceTransform(i, pose with { Origin = pose.Origin - novo.Origem });
        }
    }

    // Acima do corte da visão por camadas, a planta fica longe e minúscula, como as que saíram do mapa.
    private static Transform3D Pose(Planta p) => Corte.Esconde(p.Y) ? new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.0001f), Vector3.Down * 100f) : new(new Basis(Vector3.Up, p.Giro).Scaled(Vector3.One * p.Escala), new Vector3(p.X, p.Tipo == ModelosJardim.Relva ? p.Y + 0.012f : p.Y, p.Z));

    private int _versaoDoCorte = Corte.Versao;
    private float _alturaDoCorte = float.MaxValue;

    private void Cortar()
    {
        if (_versaoDoCorte == Corte.Versao) return;
        _versaoDoCorte = Corte.Versao;
        var (antes, agora) = (_alturaDoCorte, Corte.Ligado ? Corte.Altura : float.MaxValue);
        _alturaDoCorte = agora;
        foreach (var (planta, lugar) in _lotes)
        {
            // Só mexe nas que passaram de um lado para o outro.
            if (planta.Y > antes == planta.Y > agora) continue;
            var pose = Pose(planta);
            foreach (var lote in lugar.Lotes) lote.SetInstanceTransform(lugar.Indice, pose with { Origin = pose.Origin - lugar.Origem });
        }
        foreach (var lote in _novas.Values) lote.Mudou = true;
    }

    public override void _Process(double delta)
    {
        Cortar();
        foreach (var lote in _novas.Values)
        {
            if (!lote.Mudou) continue;
            lote.Mudou = false;
            foreach (var nivel in lote.Niveis)
            {
                if (nivel.InstanceCount < lote.Plantas.Count) nivel.InstanceCount = lote.Plantas.Count * 2;
                nivel.VisibleInstanceCount = lote.Plantas.Count;
                for (var i = 0; i < lote.Plantas.Count; i++)
                    nivel.SetInstanceTransform(i, Pose(lote.Plantas[i]) is var pose ? pose with { Origin = pose.Origin - lote.Origem } : default);
            }
        }
        Balancar((float)delta);
    }

    /// <summary>Esconde uma planta colhida, minerada ou coberta por construção.</summary>
    public void Remover(Planta planta)
    {
        planta = Vestir(planta);
        if (Chao(planta) is { } chao) Remover(chao);
        _balancos.Remove(planta);
        if (_novas.TryGetValue(Chave(planta), out var novo) && novo.Plantas.Remove(planta))
        {
            novo.Mudou = true;
            return;
        }
        if (!_lotes.Remove(planta, out var lugar)) return;
        foreach (var lote in lugar.Lotes)
            lote.SetInstanceTransform(lugar.Indice, new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.0001f), Vector3.Down * 100f));
    }

    private void CriarLotes(Planta[] plantas, (int X, int Z) regiao, Mesh[] modelos, float[] limites)
    {
        var origem = new Vector3((regiao.X + 0.5f) * Lado(plantas[0].Tipo), plantas.Average(p => (float)p.Y), (regiao.Z + 0.5f) * Lado(plantas[0].Tipo));
        var lotes = new MultiMesh[modelos.Length];
        for (var i = 0; i < plantas.Length; i++) _lotes[plantas[i]] = (lotes, i, origem);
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
                var pose = Pose(plantas[i]);
                lote.SetInstanceTransform(i, pose with { Origin = pose.Origin - origem });
            }

            lotes[detalhe] = lote;
            AddChild(Instancia(lote, plantas[0].Tipo, origem, limites, detalhe));
        }
    }

    private MultiMeshInstance3D Instancia(MultiMesh lote, string tipo, Vector3 origem, float[] limites, int detalhe) => new()
    {
        Multimesh = lote,
        Position = origem,
        MaterialOverride = Material(tipo, lote.Mesh),
        CastShadow = Sombra(tipo) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        VisibilityRangeBegin = detalhe == 0 ? 0f : limites[detalhe - 1],
        VisibilityRangeEnd = limites[detalhe],
    };
}
