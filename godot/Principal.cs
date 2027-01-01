using System.IO;
using System.Linq;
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
    private readonly VisualCarrinhos _carrinhos = new() { Name = "Carrinhos" };
    private double _acumulado;
    private LuzDoDia? _luz;
    public bool Sombras => _luz?.Sombras ?? true;
    public void TrocarSombras() => _luz?.TrocarSombras();
    private int _velocidade = 1, _antesDaPausa = 1;

    /// <summary>0 pausa, 1 é o normal, 2 e 3 aceleram. Vale para regras e animações; câmera e interface seguem o Relogio.</summary>
    public int Velocidade
    {
        get => _velocidade;
        set
        {
            if (value > 0) _antesDaPausa = value;
            Engine.TimeScale = _velocidade = value;
        }
    }

    private bool _debug;

    /// <summary>Mostra o painel de testes. Desligar também volta às obras normais. Não vai para o salvamento.</summary>
    public bool Debug
    {
        get => _debug;
        set
        {
            _painelDebug.Visible = _debug = value;
            if (value) return;
            _colonia!.ConstrucaoInstantanea = false;
            var controles = GetNode<Controles>("Controles");
            if (controles.Ordem.StartsWith("criar:")) controles.Ordenar("");
        }
    }

    public void Pausar() => Velocidade = _velocidade == 0 ? _antesDaPausa : 0;

    public override void _Ready()
    {
        var pastaDeMods = PastaDeMods();
        Velocidade = 1;
        Corte.MostrarTudo();
        Estilo.Iniciar(pastaDeMods);
        GetWindow().Theme = Estilo.Tema;
        var catalogos = Catalogos.Carregar(pastaDeMods, "base");
        _catalogos = catalogos;
        var catalogo = catalogos.Blocos;

        var escolhida = _partidaEscolhida;
        _partidaEscolhida = null;
        var inicial = _comecarNoMenu && escolhida is null;
        _comecarNoMenu = false;
        var mapa = escolhida is null ? GeradorTerreno.Gerar(catalogo, Semente)
            : new Mapa(escolhida.Colonia.Mundo, escolhida.Colonia.Plantas.ToArray(), 0);
        GetNode<VisualTerreno>("Terreno").Iniciar(mapa.Mundo, catalogo, pastaDeMods);
        GetNode<VisualPlantas>("Plantas").Iniciar(mapa.Plantas);
        var camera = GetNode<CameraEstrategia>("Camera");
        _camera = camera;
        camera.Iniciar(mapa.Mundo);
        if (escolhida?.Camera is { } cameraSalva) camera.Restaurar(cameraSalva);

        _colonia = escolhida?.Colonia ?? InicioDeJogo.Criar(mapa, catalogos);
        _luz = new LuzDoDia(GetNode<DirectionalLight3D>("Sol"), GetNode<WorldEnvironment>("Ambiente"), GetNode<VisualTerreno>("Terreno"));
        if (escolhida is not null && _colonia.Calendario is { } tempo) _luz.Atualizar(tempo, 100f);
        _colonia.PlantaCriada += GetNode<VisualPlantas>("Plantas").Criar;
        _colonia.PlantaRemovida += GetNode<VisualPlantas>("Plantas").Remover;
        _colonia.ArvoreGolpeada += GetNode<VisualPlantas>("Plantas").Balancar;
        _visual = GetNode<VisualColonia>("Colonia");
        _visual.Iniciar(_colonia, catalogos, VisualTerreno.CarregarTextura(pastaDeMods, "base:rachaduras"));
        var sons = new Sons { Name = "Sons" };
        AddChild(sons);
        sons.Iniciar(_colonia, _visual, camera, pastaDeMods);
        GetNode<Controles>("Controles").Iniciar(mapa.Mundo, _colonia, catalogos, _visual, camera, sons, this);

        AddChild(_quedas);
        var invasao = new PainelInvasao { Name = "Invasao" };
        _invasao = invasao;
        GetNode("Interface").AddChild(invasao);
        invasao.Iniciar(_colonia, camera.Focar, Recomecar, () => { if (_ultimoSalvamento is { } caminho) CarregarSalvamento(caminho); });
        var pontes = new VisualPontes { Name = "Pontes" };
        AddChild(pontes);
        pontes.Iniciar(_colonia);
        var finas = new VisualFinas { Name = "Finas" };
        AddChild(finas);
        finas.Iniciar(_colonia, catalogo);
        var trilhos = new VisualTrilhos { Name = "Trilhos" };
        AddChild(trilhos);
        trilhos.Iniciar(_colonia);
        AddChild(_carrinhos);
        _carrinhos.Iniciar(_colonia);
        _quedas.Iniciar(_colonia, catalogo, GetNode<VisualTerreno>("Terreno").Texturas);
        // A malha que está na cena era a água parada; quem desenha agora é o VisualAgua.
        GetNode<MeshInstance3D>("Agua").Visible = false;
        var agua = new VisualAgua { Name = "AguaCorrente" };
        AddChild(agua);
        agua.Iniciar(_colonia.Agua, mapa.Mundo);
        GetNode("Interface").AddChild(_painelDebug);
        _painelDebug.Iniciar(_colonia, catalogos, GetNode<Controles>("Controles"));
        AddChild(_menu);
        _menu.Iniciar(this, sons, GetNode<Controles>("Controles").AlternarAjuda, inicial);
        if (inicial) PrepararMenuInicial();
        IniciarSalvamentos();
    }

    public override void _Process(double delta)
    {
        Relogio.Avancar();
        if (_colonia is null || _visual is null) return;
        AtualizarSalvamentos();
        // Uma partida carregada troca a cena na hora: esta aqui já saiu.
        if (!IsInsideTree()) return;
        if (_menu.Inicial)
        {
            // O mundo novo já está pronto atrás do menu, parado no primeiro instante.
            _camera.Passear((float)Relogio.Real);
            _visual.Atualizar(0f, (float)delta);
            _carrinhos.Atualizar(0f, (float)delta);
            if (_colonia.Calendario is { } comeco) _luz?.Atualizar(comeco, (float)delta);
            return;
        }
        if (_menu.Aberto || _salvamentos.Aberto || _invasao.Comemorando || _fecharDepois || _recomecarDepois) return;
        _acumulado = Mathf.Min(_acumulado + delta, MaximoDeTicksPorQuadro * Colonia.DuracaoDoTick);
        while (_acumulado >= Colonia.DuracaoDoTick)
        {
            _acumulado -= Colonia.DuracaoDoTick;
            _colonia.Tick();
            ConferirAmanhecer();
        }
        _visual.Atualizar((float)(_acumulado / Colonia.DuracaoDoTick), (float)delta);
        _carrinhos.Atualizar((float)(_acumulado / Colonia.DuracaoDoTick), (float)delta);
        _quedas.Atualizar((float)(_acumulado / Colonia.DuracaoDoTick));
        if (_colonia.Calendario is { } calendario) _luz?.Atualizar(calendario, (float)delta);
    }

    // Os mods ficam fora do pacote da Godot para que qualquer pessoa possa editá-los.
    private static string PastaDeMods() =>
        OS.HasFeature("editor")
            ? ProjectSettings.GlobalizePath("res://../mods")
            : Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "mods");
}
