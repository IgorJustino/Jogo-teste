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
    private LuzDoDia? _luz;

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
        _luz = new LuzDoDia(GetNode<DirectionalLight3D>("Sol"), GetNode<WorldEnvironment>("Ambiente"));
        _colonia.PlantaCriada += GetNode<VisualPlantas>("Plantas").Criar;
        _colonia.PlantaRemovida += GetNode<VisualPlantas>("Plantas").Remover;
        _visual = GetNode<VisualColonia>("Colonia");
        _visual.Iniciar(_colonia, catalogos.Itens);
        GetNode<Controles>("Controles").Iniciar(mapa.Mundo, _colonia, catalogos, _visual, camera);

        AddChild(_quedas);
        var invasao = new PainelInvasao { Name = "Invasao" };
        GetNode("Interface").AddChild(invasao);
        invasao.Iniciar(_colonia, camera.Focar);
        var pontes = new VisualPontes { Name = "Pontes" };
        AddChild(pontes);
        pontes.Iniciar(_colonia);
        _quedas.Iniciar(_colonia, catalogo, GetNode<VisualTerreno>("Terreno").Texturas);
        // A malha que está na cena era a água parada; quem desenha agora é o VisualAgua.
        GetNode<MeshInstance3D>("Agua").Visible = false;
        var agua = new VisualAgua { Name = "AguaCorrente" };
        AddChild(agua);
        agua.Iniciar(_colonia.Agua, mapa.Mundo);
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
        if (_colonia.Calendario is { } calendario) _luz?.Atualizar(calendario, (float)delta);
    }

    // Os mods ficam fora do pacote da Godot para que qualquer pessoa possa editá-los.
    private static string PastaDeMods() =>
        OS.HasFeature("editor")
            ? ProjectSettings.GlobalizePath("res://../mods")
            : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "mods");
}
