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
    private double _acumulado;

    public override void _Ready()
    {
        var pastaDeMods = PastaDeMods();
        var catalogo = new CatalogoBlocos();
        catalogo.CarregarJson("base", File.ReadAllText(Path.Combine(pastaDeMods, "base", "blocos.json")));

        var mapa = GeradorTerreno.Gerar(catalogo, Semente);
        GetNode<VisualTerreno>("Terreno").Iniciar(mapa.Mundo, catalogo, pastaDeMods);
        GetNode<VisualPlantas>("Plantas").Iniciar(mapa.Plantas);
        var camera = GetNode<CameraEstrategia>("Camera");
        camera.Iniciar(mapa.Mundo);

        var itens = new CatalogoItens();
        itens.CarregarJson("base", File.ReadAllText(Path.Combine(pastaDeMods, "base", "itens.json")));
        _colonia = InicioDeJogo.Criar(mapa);
        _visual = GetNode<VisualColonia>("Colonia");
        _visual.Iniciar(_colonia, itens);
        GetNode<Controles>("Controles").Iniciar(mapa.Mundo, _colonia, itens, _visual, camera);

        // Só visual por enquanto: a água ainda não corre nem inunda.
        var agua = GetNode<MeshInstance3D>("Agua");
        agua.Position = new Vector3(mapa.Mundo.Largura / 2f, mapa.NivelAgua, mapa.Mundo.Profundidade / 2f);
        ((PlaneMesh)agua.Mesh).Size = new Vector2(mapa.Mundo.Largura, mapa.Mundo.Profundidade);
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
    }

    // Os mods ficam fora do pacote da Godot para que qualquer pessoa possa editá-los.
    private static string PastaDeMods() =>
        OS.HasFeature("editor")
            ? ProjectSettings.GlobalizePath("res://../mods")
            : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "mods");
}
