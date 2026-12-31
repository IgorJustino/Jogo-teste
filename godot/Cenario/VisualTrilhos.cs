using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Reta, curva e subida, em ferro e em cobre. O arquivo trilho.glb é gerado por ferramentas/trilho.py, com a origem no meio do bloco.</summary>
public static class ModelosTrilho
{
    /// <summary>Do chão ao alto da barra.</summary>
    public const float Altura = 0.16f;
    private const int TrilhosPorPeca = 2, PecasNoMonte = 6;
    private const float EscalaNoMonte = 0.6f;

    private static readonly StandardMaterial3D Tinta = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1f, MetallicSpecular = 0.1f };
    private static readonly Dictionary<string, Mesh> Malhas = Vestir();
    private static readonly Dictionary<(string, int), ArrayMesh> Montes = [];

    private static Dictionary<string, Mesh> Vestir()
    {
        var malhas = ModelosArmazem.Abrir("trilho").Malhas;
        foreach (var malha in malhas.Values)
            for (var i = 0; i < malha.GetSurfaceCount(); i++) malha.SurfaceSetMaterial(i, Tinta);
        return malhas;
    }

    /// <summary>Detalhe 0 é o de perto e 1, o de longe. O trilho de um mod sem modelo aparece como o de ferro.</summary>
    public static Mesh Peca(FormaDoTrilho forma, string tipo, int detalhe)
    {
        var nome = forma.ToString().ToLowerInvariant() + "_";
        return Malhas.GetValueOrDefault(nome + tipo[(tipo.IndexOf('_') + 1)..] + detalhe) ?? Malhas[nome + "ferro" + detalhe];
    }

    /// <summary>Trilhos soltos, empilhados em cruz.</summary>
    public static ArrayMesh Monte(TipoItem tipo, int quantidade)
    {
        var pecas = Mathf.Clamp((quantidade + TrilhosPorPeca - 1) / TrilhosPorPeca, 1, PecasNoMonte);
        if (Montes.TryGetValue((tipo.Id, pecas), out var pronto)) return pronto;
        var partes = new List<(Mesh, Transform3D)>();
        for (var i = 0; i < pecas; i++)
            partes.Add((Peca(FormaDoTrilho.Reto, tipo.Id, 0), new Transform3D(new Basis(Vector3.Up, i % 2 * Mathf.Pi / 2f).Scaled(Vector3.One * EscalaNoMonte), Vector3.Up * (i * Altura * EscalaNoMonte))));
        return Montes[(tipo.Id, pecas)] = ModelosArmazem.Juntar(partes);
    }
}

/// <summary>Um conjunto de trilhos desenhados juntos: um lote por forma, tipo e pedaço do mapa.</summary>
public partial class LoteDeTrilhos : Node3D
{
    private const int LadoDoPedaco = 16;
    private const float TrocaPeloLeve = 34f, SomeEm = 190f;

    /// <summary>Material da obra; nulo para os trilhos prontos.</summary>
    public Material? DeObra { get; set; }

    /// <summary>tem: quais células contam como trilho na hora de escolher a forma de cada um.</summary>
    public void Mostrar(IEnumerable<(Celula Celula, string Tipo)> trilhos, Func<Celula, bool> tem)
    {
        foreach (var filho in GetChildren())
        {
            RemoveChild(filho);
            filho.QueueFree();
        }
        foreach (var grupo in trilhos.Select(t => (t.Celula, t.Tipo, Colonia.FormaEm(t.Celula, tem).Forma, Colonia.FormaEm(t.Celula, tem).Giro))
            .GroupBy(t => (t.Tipo, t.Forma, X: t.Celula.X / LadoDoPedaco, Z: t.Celula.Z / LadoDoPedaco)))
        {
            // A origem fica no pedaço: a troca pela versão leve mede a distância a partir dela.
            var origem = new Vector3((grupo.Key.X + 0.5f) * LadoDoPedaco, grupo.First().Celula.Y, (grupo.Key.Z + 0.5f) * LadoDoPedaco);
            var lugares = grupo.Select(t => new Transform3D(new Basis(Vector3.Up, -t.Giro * Mathf.Pi / 2f), VisualColonia.ParaGodot(t.Celula.Centro) - origem)).ToArray();
            for (var detalhe = 0; detalhe < 2; detalhe++)
            {
                var lote = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = ModelosTrilho.Peca(grupo.Key.Forma, grupo.Key.Tipo, detalhe), InstanceCount = lugares.Length };
                for (var i = 0; i < lugares.Length; i++) lote.SetInstanceTransform(i, lugares[i]);
                AddChild(new MultiMeshInstance3D
                {
                    Multimesh = lote, Position = origem, MaterialOverride = DeObra,
                    CastShadow = DeObra is null && detalhe == 0 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                    // Sem margem: um lote novo que nasce dentro dela não aparece em nenhuma das duas versões.
                    VisibilityRangeBegin = detalhe == 0 ? 0f : TrocaPeloLeve, VisibilityRangeEnd = detalhe == 0 ? TrocaPeloLeve : SomeEm,
                });
            }
        }
    }
}

/// <summary>Os trilhos do mapa: prontos e marcados.</summary>
public partial class VisualTrilhos : Node3D
{
    private Colonia _colonia = null!;
    private int _versao = -1;
    private readonly LoteDeTrilhos _prontos = new();
    // Os marcados, um lote por setor, na cor dele.
    private readonly Dictionary<Setor, LoteDeTrilhos> _marcados = [];
    private int _setores;

    public void Iniciar(Colonia colonia)
    {
        _colonia = colonia;
        AddChild(_prontos);
    }

    public override void _Process(double delta)
    {
        if (_colonia is null) return;
        // Mudar um trecho de setor muda a cor, sem mudar os trilhos.
        var setores = 17 + Corte.Versao * 7919;
        foreach (var posto in _colonia.Postos)
            if (posto.Trecho is not null) setores = setores * 31 + (posto.Setor?.Id ?? 0);
        if (_versao == _colonia.VersaoDosTrilhos && _setores == setores) return;
        (_versao, _setores) = (_colonia.VersaoDosTrilhos, setores);
        _prontos.Mostrar(_colonia.Trilhos.Where(t => !Corte.Esconde(t.Key.Y)).Select(t => (t.Key, t.Value)), _colonia.NoTrilho);
        var trechos = _colonia.Postos.Where(p => p is { Trecho: not null, Setor: not null }).ToLookup(p => p.Setor!);
        foreach (var (setor, lote) in _marcados.ToList())
            if (!trechos.Contains(setor))
            {
                lote.QueueFree();
                _marcados.Remove(setor);
            }
        foreach (var grupo in trechos)
        {
            if (!_marcados.TryGetValue(grupo.Key, out var lote)) AddChild(_marcados[grupo.Key] = lote = new LoteDeTrilhos { DeObra = VisualColonia.MaterialDeObra(Pecas.CorDe(grupo.Key) with { A = 0.4f }) });
            lote.Mostrar(grupo.SelectMany(p => p.Trecho!.Select(c => (c, p.Tipo.Id))), _colonia.NoTrilho);
        }
    }

    /// <summary>Quem anda pelo trilho sobe e desce a peça inclinada junto com ela, em vez de pular o degrau.</summary>
    public static Vector3 Ajustar(Colonia colonia, Vector3 pes)
    {
        if (colonia.Trilhos.Count == 0) return pes;
        var (x, z) = (Mathf.FloorToInt(pes.X), Mathf.FloorToInt(pes.Z));
        for (var y = Mathf.FloorToInt(pes.Y + 0.01f) - 1; y <= pes.Y + 1f; y++)
        {
            var c = new Celula(x, y, z);
            if (!colonia.Trilhos.ContainsKey(c)) continue;
            var (forma, giro) = Colonia.FormaEm(c, colonia.NoTrilho);
            var (dx, dz) = (pes.X - x - 0.5f, pes.Z - z - 0.5f);
            // Para onde sobe: +X, +Z, -X e -Z.
            var (aoLongo, deLado) = giro switch { 0 => (dx, dz), 1 => (dz, dx), 2 => (-dx, dz), _ => (-dz, dx) };
            if (forma != FormaDoTrilho.Subida)
                // Do meio da subida ao meio do trilho de cima, a regra do jogo o leva em linha reta por baixo do chão.
                return Mathf.Abs(pes.Y - y) < 0.55f ? pes with { Y = y } : pes;
            if (pes.Y > y + 1.1f) return pes;
            // Quem atravessa de lado sobe aos poucos.
            return pes with { Y = Mathf.Lerp(pes.Y, y + 0.5f + aoLongo, Mathf.Clamp((0.5f - Mathf.Abs(deLado)) / 0.3f, 0f, 1f)) };
        }
        return pes;
    }
}
