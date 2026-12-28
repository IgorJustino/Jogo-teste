using System.IO;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>Ponto de entrada: carrega o conteúdo, cria o mundo e o entrega ao visual.</summary>
public partial class Principal : Node3D
{
    // Se o jogo engasgar, a simulação atrasa em vez de acumular ticks sem fim.
    private const int MaximoDeTicksPorQuadro = 5;

    [Export] public int Semente { get; set; } = 7;

    private Colonia? _colonia;
    private VisualColonia? _visual;
    private readonly VisualQuedas _quedas = new() { Name = "Quedas" };
    private double _acumulado;

    public override void _Ready()
    {
        var pastaDeMods = PastaDeMods();
        var catalogos = Catalogos.Carregar(pastaDeMods, "base");
        var catalogo = catalogos.Blocos;

        var mapa = GeradorTerreno.Gerar(catalogo, Semente);
        GetNode<VisualTerreno>("Terreno").Iniciar(mapa.Mundo, catalogo, pastaDeMods);
        GetNode<VisualPlantas>("Plantas").Iniciar(mapa.Plantas);
        var camera = GetNode<CameraEstrategia>("Camera");
        camera.Iniciar(mapa.Mundo);

        _colonia = InicioDeJogo.Criar(mapa, catalogos);
        _colonia.PlantaCriada += GetNode<VisualPlantas>("Plantas").Criar;
        _colonia.PlantaRemovida += GetNode<VisualPlantas>("Plantas").Remover;
        _visual = GetNode<VisualColonia>("Colonia");
        _visual.Iniciar(_colonia, catalogos.Itens);
        GetNode<Controles>("Controles").Iniciar(mapa.Mundo, _colonia, catalogos, _visual, camera);

        AddChild(_quedas);
        var pontes = new VisualPontes { Name = "Pontes" };
        AddChild(pontes);
        pontes.Iniciar(_colonia);
        _quedas.Iniciar(_colonia, catalogo, GetNode<VisualTerreno>("Terreno").Texturas);
        CriarAgua(mapa);
    }

    public override void _Process(double delta)
    {
        if (_colonia is null || _visual is null) return;
        _acumulado = Mathf.Min(_acumulado + delta, MaximoDeTicksPorQuadro * Colonia.DuracaoDoTick);
        while (_acumulado >= Colonia.DuracaoDoTick)
        {
            _acumulado -= Colonia.DuracaoDoTick;
            _colonia.Tick();
        }
        _visual.Atualizar((float)(_acumulado / Colonia.DuracaoDoTick), (float)delta);
        _quedas.Atualizar((float)(_acumulado / Colonia.DuracaoDoTick));
    }

    // Só visual por enquanto, e só onde o rio está: a água ainda não corre nem inunda.
    private void CriarAgua(Mapa mapa)
    {
        var superficie = new SurfaceTool();
        superficie.Begin(Mesh.PrimitiveType.Triangles);
        superficie.SetNormal(Vector3.Up);
        for (var z = 0; z < mapa.Mundo.Profundidade; z++)
        for (var x = 0; x < mapa.Mundo.Largura; x++)
        {
            if (mapa.Mundo.AlturaDoChao(x, z) >= mapa.NivelAgua) continue;
            foreach (var (dx, dz) in (System.ReadOnlySpan<(int, int)>)[(0, 0), (1, 0), (1, 1), (0, 0), (1, 1), (0, 1)])
                superficie.AddVertex(new Vector3(x + dx, mapa.NivelAgua, z + dz));
        }

        var agua = GetNode<MeshInstance3D>("Agua");
        agua.MaterialOverride = agua.GetActiveMaterial(0);
        agua.Mesh = superficie.Commit();
    }

    // Os mods ficam fora do pacote da Godot para que qualquer pessoa possa editá-los.
    private static string PastaDeMods() =>
        OS.HasFeature("editor")
            ? ProjectSettings.GlobalizePath("res://../mods")
            : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "mods");
}
