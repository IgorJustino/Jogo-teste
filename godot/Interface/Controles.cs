using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>Transforma cliques e teclas em ordens, com resposta imediata: som e marcador no chão.</summary>
public partial class Controles : Node
{
    private enum Ferramenta { Nenhuma, Cavar, Buraco, Tunel, Construir, Peca, Posto, Cortar, Colher, Batata, Plantar, Semear, Ponte, Urgente, Cristal, Criar, Trilho, Setor, Limpar, Reparar, Aplainar }

    private const int AlturaMaxima = 12;
    private const int LadoMaximo = 40;
    private const float Alcance = 500f;
    public const string CriarGelmo = "gelmo";
    private const int MaximoDeProblemas = 6;
    private const string Ajuda =
        "Direito num Gelmo: escolher (Shift soma)     Arraste o direito: vários     1 a 9: um Gelmo     T: todos     Esquerdo ou Esc: soltar\n" +
        "Esquerdo: escolher Gelmos; no vazio, soltar. Arraste sobre obras: escolher     Delete: desmarcar ou desmontar     Clique num item: selecionar\n" +
        "Com Gelmos escolhidos, botão direito: ir, pegar, atacar, entregar numa obra ou bancada o que têm na mão     Shift + direito no chão: largar     X: cancelar\n" +
        "Botão direito segurado: roda de ferramentas, ou, com Gelmos escolhidos, ordens para eles (ir, entrar na tarefa, atacar, pegar, largar, parar)\n" +
        "Item selecionado + direito no chão: pedir que alguém leve\n" +
        "Clique numa bancada: ver receita, opções e fila     Clique numa porta: trancar ou abrir\n" +
        "Clique numa colmeia: ver abelhas e mel; depois, direito no chão: levar para lá\n\n" +
        "Clique numa silhueta: ver a obra, o setor e a prioridade dela     Botões da direita: setores de cada serviço\n" +
        "Barra de baixo: as teclas estão nos botões. Tocar de novo a mesma tecla passa para o tipo seguinte\n" +
        "Com a ferramenta na mão: arraste com o esquerdo     R gira ou sobe     F desce     Direito ou Esc guarda\n\n" +
        "Buraco (C): arraste a área, puxe as bordas e a bolinha do fundo; T muda a escada, Enter confirma\n" +
        "Túnel (C de novo): clique na parede, puxe as bolinhas de 4 em 4; T desce, segue reto ou sobe; F volta um; Enter confirma\n" +
        "Clique num túnel ou buraco já marcado, com a ferramenta na mão, para aumentar\n" +
        "Picareta (C outra vez): arraste sobre minérios e pedras da superfície; R passa a cavar o chão também\n" +
        "Limpar (Z): arraste a área e o que está solto vai na frente para o armazém; Ctrl + direito desmarca\n" +
        "Clique num armazém pronto: escolher o que ele aceita\n" +
        "Reparar (martelo verde na barra, ou a roda): arraste sobre o que está rachado; o conserto não gasta material\n" +
        "Ctrl + direito num projeto: apaga; puxando, apaga os da área. Num bloco sem projeto: marca para tirar\n" +
        "Espaço: pausar e continuar     WASD e Q/E: câmera     Roda: aproximar\n" +
        "Ctrl + roda: ver por camadas, dentro de túneis, cavernas e casas; Home mostra tudo\n" +
        "F3: tirar equipamento dos Gelmos selecionados\n" +
        "F5: salvar     F6: carregar ou apagar     Automático ao amanhecer (3 últimos)     F4: volume do som\n" +
        "Esc sem nada na mão: menu do jogo, com salvar, som, sombras e modo debug\n" +
        "No modo debug: F9 chama um Vulto, Shift+F9 uma Lasca, F10 vai para o entardecer\n\n" +
        "F1: fechar esta ajuda";

    // Dali para cima o mapa é de pinheiros; no vale, de carvalhos.
    private const int AlturaDosPinheiros = 19;

    private readonly List<(string Texto, Celula Lugar, int Total)> _problemas = [];

    private Mundo _mundo = null!;
    private Colonia? _colonia;
    private Catalogos _catalogos = null!;
    private CatalogoItens _itens = null!;
    private static readonly string[] Portas = ["base:porta_madeira", "base:porta_ferragens", "base:portao_reforcado"];

    private TipoPosto _posto = null!;
    // Quartos de volta do posto na mão: R avança um, e arrastar com o botão esquerdo escolhe para onde vira.
    private int _giro;
    private Vector2 _apertou;
    /// <summary>A porta só tem as duas direções do muro, e a lanterna vira "pendurada".</summary>
    private bool _girado => _giro % 2 == 1 && Colonia.SoVira(_posto);
    private int Giro => Colonia.SoVira(_posto) ? 0 : _giro;
    private const float ArrastoQueGira = 24f;

    // Formatos de bloco além do cubo, na ordem do catálogo.
    private readonly List<TipoForma> _formas = [];
    private TipoForma _forma = null!;
    private int _rot;
    // A lateral em que a mira encostou, em (x, z); zero quando é por cima.
    private Vector2I _face;
    // A face em que o arrasto começou: é dela que a viga sai.
    private Vector2I _rumo;
    private bool _espelho;
    private Vector2 _cursor;
    private readonly MultiMeshInstance3D _previaDasPecas = CriarPrevia();
    private readonly MultiMeshInstance3D _previaDaBase = CriarPrevia();
    private readonly MultiMeshInstance3D _previaDoCorte = CriarPrevia();
    private readonly ShaderMaterial _pecaBoa = new(), _pecaRuim = new(), _vigaBoa = new();
    private Panel _guardar = null!;

    private void MontarGuardar()
    {
        Estilo.Esvaziar(_guardar);
        var sim = _colonia.GuardarCavado;
        Pecas.Botao(_guardar, sim ? "Guardar o que cavar: sim" : "Guardar o que cavar: não", null, 8, 7, () => { _colonia.GuardarCavado = !_colonia.GuardarCavado; MontarGuardar(); },
            "Com \"não\", a terra e o minério ficam no chão. A limpeza (Z) recolhe depois.", !sim, largura: 286);
    }

    private readonly Node3D _previaDasVigas = new() { Visible = false };
    private readonly Label _motivo = new() { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
    private VisualColonia _visual = null!;
    private CameraEstrategia _camera = null!;
    private Sons _sons = null!;
    private MeshInstance3D _marcador = null!;
    private Tween? _animacao;
    private double _espera;

    private Ferramenta _ferramenta;
    private int _altura = 1;
    private Vector3I? _inicio;
    private Vector3I _fim;
    private bool _naLateral;
    private VisualPorta? _previaDaPorta;
    // O desenho azul da construção na mão; refeito quando muda o tipo, o giro ou o lugar.
    private Node3D? _previaDoPosto;
    private (TipoPosto Tipo, int Giro, Vector3I Canto) _postoDaPrevia;
    private readonly AreaFina _previa = new() { Name = "Area", Visible = false };
    // O que a mineração vai pegar: a casca nos blocos e cantoneiras nas pedras soltas.
    private readonly AreaDeCavar _previaDosBlocos = new() { Name = "PreviaDosBlocos", Visible = false };
    private readonly MultiMeshInstance3D _previaDasRochas = new() { Name = "PreviaDasRochas", Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private static readonly Color CorDeMinerar = new("ffb52e");
    private MeshInstance3D _previaDaPonte = null!;
    private readonly LoteDeTrilhos _previaDoTrilho = new() { Visible = false };
    private (Celula, Celula, string, int)? _trilhoDaPrevia;
    private (Celula, Celula)? _pontasDaPrevia;
    // O que a ferramenta de plantar põe na terra; a de árvores comuns escolhe pela altura.
    private string _especie = "base:batateira_plantada";
    // O que o modo debug cria no clique: o id de um inimigo ou CriarGelmo.
    private string _criar = CriarGelmo;
    // A colmeia clicada: o botão direito no chão a leva para lá.
    private Posto? _colmeia;

    private readonly ShaderMaterial _corBoa = VisualColonia.MaterialDeObra(new Color(0.25f, 1f, 0.4f, 0.45f));
    private readonly ShaderMaterial _corRuim = VisualColonia.MaterialDeObra(new Color(1f, 0.22f, 0.18f, 0.5f));
    private Label _aviso = null!;
    private readonly JanelaBancada _janela = new() { Name = "Bancada" };
    private readonly PainelTopo _topo = new() { Name = "Topo" };
    private readonly BarraDeOrdens _barra = new() { Name = "Ordens" };
    private readonly PainelSetores _setores = new() { Name = "Setores" };
    private readonly FichaDaObra _ficha = new() { Name = "Ficha" };
    private readonly PainelMundo _placa = new() { Name = "Mundo" };
    private Setor? _setorQueRecebe;
    private readonly MeshInstance3D _cantos = new() { Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private Posto? _postoMarcado;
    private Principal _jogo = null!;
    // O botão direito apertado: um toque manda ou guarda a ferramenta; segurado, abre a roda de ordens.
    private const double EsperaDaRoda = 0.22;
    private readonly MenuRadial _roda = new() { Name = "Roda" };
    private readonly LinhaDoCaminho _linha = new() { Name = "LinhaDoCaminho" };
    private readonly FerramentaBuraco _buraco = new() { Name = "Buraco" };
    private readonly FerramentaTunel _tunel = new() { Name = "Tunel" };
    private int _moldeDoTunel = Tunel.Larguras[0];
    private Panel _camada = null!;
    private Label _nomeDaCamada = null!;
    private int _corte = -1;
    private InputEventMouseButton? _direito;
    private double _segurando;
    private readonly PopupMenu _equipamento = new() { Name = "TirarEquipamento" };
    private readonly List<(Gelmo[] Gelmos, string? Lugar)> _pecasParaTirar = [];

    // Setas sobre os pés de batata prontos, visíveis até através das árvores.
    private readonly MultiMesh _destaques = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        Mesh = new PrismMesh { Size = new Vector3(0.9f, 0.9f, 0.9f) },
        InstanceCount = 128,
        VisibleInstanceCount = 0,
    };
    private PanelContainer _ajuda = null!;

    /// <summary>A ferramenta na mão, no nome que a barra de baixo usa; vazio quando não há nenhuma.</summary>
    public string Ordem { get; private set; } = "";

    public void Iniciar(Mundo mundo, Colonia colonia, Catalogos catalogos, VisualColonia visual, CameraEstrategia camera, Sons sons, Principal jogo)
    {
        _jogo = jogo;
        (_mundo, _colonia, _catalogos, _itens, _visual, _camera, _sons) = (mundo, colonia, catalogos, catalogos.Itens, visual, camera, sons);

        _marcador = VisualColonia.CriarAnel(0.7f, new Color("8fe388"));
        AddChild(_marcador);

        AddChild(_previa);
        _previaDaPonte = new MeshInstance3D { Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_previaDaPonte);
        AddChild(_previaDoTrilho);
        foreach (var forma in catalogos.Formas.Todas.Values)
            // A viga entra uma vez: o comprimento quem escolhe é o vão.
            if (!forma.Cubo && !forma.Oculta && (forma.Viga is null || forma.Id == forma.Viga + "_2")) _formas.Add(forma);
        VisualPecas.Pintar(_pecaBoa, new Color(1f, 1f, 1f, 0.88f), 0.05f);
        VisualPecas.Pintar(_vigaBoa, Silhueta.Azul with { A = 0.82f }, 0.94f);
        VisualPecas.Pintar(_pecaRuim, new Color(1f, 0.25f, 0.2f, 0.75f), 0.55f);
        AddChild(_previaDasPecas);
        AddChild(_previaDaBase);
        AddChild(_previaDoCorte);
        _previaDoCorte.Multimesh.Mesh = VisualPecas.Modelo(catalogos.Blocos, catalogos.Formas["base:inteiro"]);
        AddChild(_previaDasVigas);
        _previaDaBase.Multimesh.Mesh = VisualPecas.Modelo(catalogos.Blocos, catalogos.Formas["base:inteiro"]);
        var destaque = VisualColonia.MaterialFantasma(new Color(0.5f, 0.89f, 1f, 0.85f));
        destaque.NoDepthTest = true;
        AddChild(new MultiMeshInstance3D { Name = "Destaques", Multimesh = _destaques, MaterialOverride = destaque, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        var interfaceDoJogo = GetNode<CanvasLayer>("../Interface");
        _ajuda = new PanelContainer { Visible = false };
        _ajuda.AddThemeStyleboxOverride("panel", Estilo.Moldura(Estilo.Fundo with { A = 0.95f }, Estilo.Traco, 2, 22));
        _ajuda.AddChild(new Label { Text = Ajuda });
        interfaceDoJogo.AddChild(_ajuda);
        _ajuda.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.Minsize);

        _aviso = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        _aviso.AddThemeFontSizeOverride("font_size", 18);
        _aviso.AddThemeColorOverride("font_outline_color", Colors.Black);
        _aviso.AddThemeConstantOverride("outline_size", 8);
        interfaceDoJogo.AddChild(_aviso);
        _motivo.AddThemeFontSizeOverride("font_size", 22);
        _motivo.AddThemeColorOverride("font_color", new Color(1f, 0.55f, 0.5f));
        _motivo.AddThemeColorOverride("font_outline_color", Colors.Black);
        _motivo.AddThemeConstantOverride("outline_size", 8);
        interfaceDoJogo.AddChild(_motivo);

        // Entre a placa do mundo e o relógio.
        (_aviso.Position, _aviso.Size, _aviso.AutowrapMode) = (new Vector2(1144, 6), new Vector2(448, 30), TextServer.AutowrapMode.WordSmart);

        var estoque = new Estoque(colonia);
        interfaceDoJogo.AddChild(_topo);
        interfaceDoJogo.AddChild(_barra);
        _barra.Iniciar(catalogos, this, estoque);
        interfaceDoJogo.AddChild(_janela);
        _janela.Iniciar(colonia, _itens, estoque, camera.Focar);
        interfaceDoJogo.AddChild(_setores);
        _setores.Iniciar(colonia, catalogos, this, estoque, camera.Focar);
        interfaceDoJogo.AddChild(_ficha);
        _ficha.Iniciar(colonia, catalogos, estoque, _setores);
        _visual.AoEscolherSetor = setor =>
        {
            _ficha.Fechar();
            _setores.Abrir(setor);
            _setores.Atualizar();
        };
        _visual.AoDesignar = setor =>
        {
            var quantos = colonia.Designar(_visual.Selecionados, setor);
            _aviso.Text = quantos == 0 ? $"{setor.Nome}: nenhum dos escolhidos pode trabalhar agora" : $"{quantos} {(quantos == 1 ? "Gelmo designado" : "Gelmos designados")} para {setor.Nome}";
        };
        interfaceDoJogo.AddChild(_placa);
        _placa.Iniciar(colonia, catalogos, estoque, _setores, camera.Focar);
        // Depois da placa: os botões de tempo moram no meio dela.
        _topo.Iniciar(jogo, colonia, _itens, estoque, camera.Focar, sons, _placa.MeioDaPlaca);
        _placa.Abriu += () =>
        {
            _ficha.Fechar();
            _janela.Fechar();
        };
        interfaceDoJogo.MoveChild(_ajuda, -1);
        _cantos.MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Estilo.Laranja };
        AddChild(_cantos);
        IniciarSelecao(interfaceDoJogo);
        var balao = new BalaoDoItem { Name = "Balao" };
        interfaceDoJogo.AddChild(balao);
        interfaceDoJogo.MoveChild(balao, 0);
        balao.Iniciar(camera, _itens, _visual.Selecionados);
        interfaceDoJogo.AddChild(_roda);
        AddChild(_linha);
        AddChild(_buraco);
        var telaDoBuraco = new Control { Name = "Buraco", MouseFilter = Control.MouseFilterEnum.Ignore };
        interfaceDoJogo.AddChild(telaDoBuraco);
        interfaceDoJogo.MoveChild(telaDoBuraco, 0);
        _buraco.Iniciar(colonia, camera, catalogos, telaDoBuraco, () => ConfirmarBuraco(colonia), _buraco.Fechar);
        AddChild(_tunel);
        _tunel.Iniciar(colonia, camera, catalogos, telaDoBuraco, () => ConfirmarTunel(colonia), _tunel.Soltar);
        _camada = new Panel { Visible = false };
        _camada.AddThemeStyleboxOverride("panel", Estilo.Moldura(Estilo.Fundo, Estilo.Traco));
        interfaceDoJogo.AddChild(_camada);
        (_camada.Position, _camada.Size) = (new Vector2(8, 1004), new Vector2(300, 42));
        _nomeDaCamada = Estilo.Texto(_camada, "", 12, 0, 180, 42, 16);
        Pecas.Botao(_camada, "Ver tudo", "x", 192, 7, Corte.MostrarTudo, "Volta a mostrar o mapa inteiro (Home)", largura: 100);
        // Aparece com a pá, o buraco ou o túnel na mão, em cima dos serviços.
        _guardar = new Panel { Visible = false };
        _guardar.AddThemeStyleboxOverride("panel", Estilo.Moldura(Estilo.Fundo, Estilo.Traco));
        interfaceDoJogo.AddChild(_guardar);
        (_guardar.Position, _guardar.Size) = (new Vector2(1610, 962), new Vector2(302, 42));
        MontarGuardar();
        interfaceDoJogo.AddChild(_equipamento);
        _equipamento.IdPressed += id =>
        {
            var (gelmos, lugar) = _pecasParaTirar[(int)id];
            foreach (var gelmo in gelmos) colonia.OrdenarTirar(gelmo, lugar);
            Confirmar(VisualColonia.ParaGodot(gelmos[0].Posicao));
        };
    }

    public override void _Process(double delta)
    {
        if (_corte != Corte.Versao)
        {
            (_corte, _camada.Visible) = (Corte.Versao, Corte.Ligado);
            _nomeDaCamada.Text = $"Vendo até a altura {Corte.Altura}";
        }
        if (_colmeia is not null && _colonia?.Postos.Contains(_colmeia) != true) _colmeia = null;
        var marcado = _janela.Atual ?? _ficha.Posto ?? _colmeia;
        if (_postoMarcado != marcado) MarcarPosto(marcado);
        _visual.ObraEscolhida = _ficha.Tarefa;
        // Com uma ferramenta na mão, o que já foi pedido fica discreto; a cor volta para quem o jogador olha.
        _visual.PostoEscolhido = _ficha.Posto;
        _visual.SetorEmFoco = _buraco.Setor ?? _setores.EmFoco;
        _visual.CrachasClicaveis = _ferramenta == Ferramenta.Nenhuma;
        if (_direito is { CtrlPressed: false } && !_roda.Aberto && !_arrastandoDireito && (_segurando += Relogio.Real) >= EsperaDaRoda) AbrirRoda();
        if (_colonia is not null) _linha.Mostrar(_colonia, _visual.Selecionados, _visual);
        _espera -= Relogio.Real;
        if (_colonia is null || _espera > 0) return;
        _espera = 0.25;
        AtualizarProblemas(_colonia);
        _topo.MostrarDiario(_problemas);
        MostrarEscolha(_colonia);
        Destacar(_colonia);
    }

    private void Destacar(Colonia colonia)
    {
        var total = 0;
        if (_ferramenta is Ferramenta.Batata or Ferramenta.Cristal)
        {
            var ponta = Basis.FromEuler(new Vector3(Mathf.Pi, 0, 0));
            foreach (var c in colonia.ProntasPara(_ferramenta == Ferramenta.Batata ? "alimento" : "cristal"))
            {
                if (total == _destaques.InstanceCount) break;
                _destaques.SetInstanceTransform(total++, new Transform3D(ponta, VisualColonia.ParaGodot(c.Centro) + Vector3.Up * 1.8f));
            }
        }
        _destaques.VisibleInstanceCount = total;
    }

    public override void _Input(InputEvent evento)
    {
        // Clicar em qualquer outro lugar, no mapa ou na interface, confirma o nome que estava sendo escrito.
        if (evento is InputEventMouseButton { Pressed: true } fora && GetViewport().GuiGetFocusOwner() is LineEdit nome && !nome.GetGlobalRect().HasPoint(nome.GetCanvasTransform().AffineInverse() * fora.Position)) nome.ReleaseFocus();
        if (_colonia is not null) Arrastar(_colonia, evento);
        // Antes da interface: a roda pode abrir por cima de um painel, e o botão pode ser solto sobre ele.
        if (_direito is null) return;
        if (evento is InputEventMouseMotion && _roda.Aberto) _roda.Apontar(_roda.GetLocalMousePosition());
        // Arrastar antes de a roda abrir vira o retângulo que escolhe Gelmos.
        if (evento is InputEventMouseMotion movimento && !_roda.Aberto && (_ferramenta == Ferramenta.Nenhuma || _direito.CtrlPressed))
        {
            _arrastandoDireito |= movimento.Position.DistanceTo(_direito.Position) > ArrastoMinimo;
            if (_arrastandoDireito)
            {
                var area = Area(_direito.Position, movimento.Position);
                (_retangulo.Visible, _retangulo.Position, _retangulo.Size) = (true, area.Position, area.Size);
            }
        }
        if (evento is not InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Right } solto) return;
        var clique = _direito;
        _direito = null;
        GetViewport().SetInputAsHandled();
        if (clique.CtrlPressed)
        {
            var arrastou = _arrastandoDireito;
            (_arrastandoDireito, _retangulo.Visible) = (false, false);
            if (_colonia is null) return;
            if (arrastou) ApagarProjetos(_colonia, Area(clique.Position, solto.Position));
            else if (!ApagarProjeto(_colonia, clique.Position)) MarcarBloco(_colonia, clique.Position);
        }
        else if (_arrastandoDireito)
        {
            (_arrastandoDireito, _retangulo.Visible) = (false, false);
            if (_colonia is not null) EscolherGelmos(_colonia, Area(clique.Position, solto.Position), clique.ShiftPressed);
        }
        else if (_roda.Aberto)
        {
            // A ordem que já está na mão continua nela.
            if (_roda.Fechar() is not { } ordem) return;
            if (ordem.StartsWith(PrefixoDoGelmo)) { if (_colonia is not null) OrdenarAosGelmos(_colonia, ordem); }
            else if (ordem != Ordem) Ordenar(ordem);
        }
        else if (_ferramenta != Ferramenta.Nenhuma) Empunhar(Ferramenta.Nenhuma, 1);
        else if (_colonia is not null) ClicarComODireito(_colonia, clique);
    }

    public override void _UnhandledInput(InputEvent evento)
    {
        if (_colonia is null) return;
        if (_projeto is not null && MexerNoProjeto(_colonia, evento)) return;
        if (evento is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } direito)
        {
            // Com Ctrl, o botão direito apaga projetos: age ao soltar, para dar tempo de puxar a área.
            (_direito, _segurando) = (direito, 0);
            return;
        }
        if (evento is InputEventMouseButton { Pressed: true, CtrlPressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } roda)
        {
            var (o, d) = (_camera.ProjectRayOrigin(roda.Position), _camera.ProjectRayNormal(roda.Position));
            if (Corte.Ligado || Raio.Lancar(_mundo, new(o.X, o.Y, o.Z), new(d.X, d.Y, d.Z), Alcance) is not null)
                Corte.Mudar(roda.ButtonIndex == MouseButton.WheelUp ? 1 : -1, Raio.Lancar(_mundo, new(o.X, o.Y, o.Z), new(d.X, d.Y, d.Z), Alcance)?.Y ?? 0);
            return;
        }
        if (_ferramenta == Ferramenta.Buraco && MexerNoBuraco(_colonia, evento)) return;
        if (_ferramenta == Ferramenta.Tunel && MexerNoTunel(_colonia, evento)) return;
        if (_ferramenta != Ferramenta.Nenhuma && Desenhar(_colonia, evento)) return;
        switch (evento)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } clique:
                (_esquerdo, _arrastando) = (clique, false);
                break;
            case InputEventKey { Pressed: true, Echo: false } tecla:
                Teclar(_colonia, tecla);
                break;
        }
    }

    /// <summary>Um bloco só, sem trocar o que está na mão.</summary>
    private void MarcarBloco(Colonia colonia, Vector2 tela)
    {
        Vector3 o = _camera.ProjectRayOrigin(tela), d = _camera.ProjectRayNormal(tela);
        var impacto = Raio.Lancar(_mundo, new(o.X, o.Y, o.Z), new(d.X, d.Y, d.Z), Alcance, Corte.Altura);
        // A parede ou o piso fino na frente do bloco sai primeiro, na hora.
        if (FinaSobOCursor(colonia, o, d, impacto?.Distancia ?? Alcance) is { } fina && colonia.RemoverFina(fina))
        {
            _aviso.Text = "Desmontado: o material ficou no chão";
            _sons.Confirmar();
            return;
        }
        if (impacto is not { } b) return;
        var marcou = colonia.AlternarCavar(new(b.X, b.Y, b.Z));
        _aviso.Text = marcou switch { true => "Bloco marcado para tirar", false => "Bloco desmarcado", _ => "Este bloco não pode ser tirado: há algo montado aqui" };
        if (marcou is not null) Confirmar(new Vector3(b.X + 0.5f, b.Y + 1, b.Z + 0.5f));
    }

    private bool MexerNoBuraco(Colonia colonia, InputEvent evento)
    {
        switch (evento)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } clique:
                if (clique.Pressed) _buraco.Apertar(clique.Position);
                else _buraco.Soltar(clique.Position);
                if (_buraco.TemArea) _aviso.Text = "Puxe as bordas ou a bolinha do fundo. Enter confirma, Esc desiste da área";
                return true;
            case InputEventMouseMotion movimento when (movimento.ButtonMask & MouseButtonMask.Middle) == 0:
                _buraco.Mover(movimento.Position);
                return true;
            case InputEventKey { Pressed: true } tecla when _buraco.TemArea:
                switch (tecla.PhysicalKeycode)
                {
                    case Key.R: _buraco.Aprofundar(1); return true;
                    case Key.F: _buraco.Aprofundar(-1); return true;
                    case Key.T when !tecla.Echo: _buraco.MudarEscada(); return true;
                    case Key.Enter or Key.KpEnter when !tecla.Echo: ConfirmarBuraco(colonia); return true;
                    case Key.Escape when !tecla.Echo: _buraco.Fechar(); return true;
                }
                return false;
            default:
                return false;
        }
    }

    private bool MexerNoTunel(Colonia colonia, InputEvent evento)
    {
        switch (evento)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } clique:
                var antes = _tunel.Setor;
                if (clique.Pressed) _tunel.Apertar(clique.Position);
                else _tunel.SoltarBotao();
                if (_tunel.Setor is { } aberto && aberto != antes) _setores.Abrir(aberto);
                if (_tunel.TemMolde) _aviso.Text = "Puxe as bolinhas de 4 em 4. Enter confirma";
                return true;
            case InputEventMouseMotion movimento when (movimento.ButtonMask & MouseButtonMask.Middle) == 0:
                _tunel.Mover(movimento.Position);
                return true;
            case InputEventKey { Pressed: true, Echo: false } tecla when _tunel.TemMolde:
                switch (tecla.PhysicalKeycode)
                {
                    case Key.T: _tunel.Inclinar(); return true;
                    case Key.F: _tunel.Voltar(); return true;
                    case Key.Enter or Key.KpEnter: ConfirmarTunel(colonia); return true;
                    case Key.Escape: _tunel.Soltar(); return true;
                }
                return false;
            default:
                return false;
        }
    }

    private void ConfirmarTunel(Colonia colonia)
    {
        if (_tunel.Plano is not { } plano || !_tunel.TemMolde) return;
        if (plano.Motivo != Motivo.Nenhum)
        {
            _aviso.Text = "Este túnel não dá: veja o aviso em vermelho";
            return;
        }
        var setor = _tunel.Setor;
        var total = colonia.PedirTunel(plano, setor);
        if (total == 0 && setor is null)
        {
            _aviso.Text = "Não há nada para cavar aqui";
            return;
        }
        setor ??= colonia.Ativo(TipoSetor.Mineracao)!;
        _aviso.Text = total == 0 ? "Puxe uma bolinha para aumentar o túnel" : $"{setor.Nome}: {total} blocos marcados";
        if (total > 0) Confirmar(VisualColonia.ParaGodot(plano.Molde.Trechos[0].Entrada.Centro));
        // O molde continua na mão, pronto para crescer mais.
        _tunel.Abrir(setor);
        _setores.Abrir(setor);
        _setores.Atualizar();
    }

    /// <summary>Traz de volta o molde de um setor, com a ferramenta dele na mão, para aumentar.</summary>
    public void AbrirMolde(Setor setor)
    {
        if (setor.Molde is Tunel)
        {
            if (_ferramenta != Ferramenta.Tunel) Empunhar(Ferramenta.Tunel, 1);
            _tunel.Abrir(setor);
        }
        else if (setor.Molde is Buraco)
        {
            if (_ferramenta != Ferramenta.Buraco) Empunhar(Ferramenta.Buraco, 1);
            _buraco.Abrir(setor);
        }
    }

    private void ConfirmarBuraco(Colonia colonia)
    {
        if (_buraco.Plano is not { } plano) return;
        if (plano.Motivo != Motivo.Nenhum)
        {
            _aviso.Text = "Há uma construção na área do buraco: desmonte antes";
            return;
        }
        var setor = _buraco.Setor;
        var total = colonia.PedirBuraco(plano, setor);
        _aviso.Text = total == 0 ? "Isso já estava marcado" : $"Buraco marcado: {total} blocos" + (plano.Escada.Count > 0 ? $", com escada de {plano.Escada.Count} degraus" : ", sem escada");
        Confirmar(new Vector3((plano.Menor.X + plano.Maior.X + 1) / 2f, plano.Maior.Y, (plano.Menor.Z + plano.Maior.Z + 1) / 2f));
        // A ferramenta continua na mão, pronta para o próximo; este aparece na aba, de onde dá para aumentá-lo.
        _buraco.Fechar();
        if ((setor ?? colonia.Ativo(TipoSetor.Escavacao)) is { Molde: not null } dele)
        {
            _setores.Abrir(dele);
            _setores.Atualizar();
        }
    }

    private void Teclar(Colonia colonia, InputEventKey tecla)
    {
        switch (tecla.PhysicalKeycode)
        {
            case >= Key.Key1 and <= Key.Key9:
                var indice = (int)(tecla.PhysicalKeycode - Key.Key1);
                if (indice < colonia.Gelmos.Count) Escolher(colonia.Gelmos[indice], tecla.ShiftPressed);
                break;
            case Key.T when _ferramenta == Ferramenta.Peca && _forma.Espelha:
                _espelho = !_espelho;
                MudarAltura(0);
                break;
            case Key.T:
                _visual.ItemSelecionado = null;
                _visual.Selecionados.UnionWith(colonia.Gelmos);
                break;
            case Key.C when tecla.CtrlPressed && ObrasParaMudar.Count > 0:
                CopiarEscolha(colonia);
                break;
            case Key.V when tecla.CtrlPressed && _copiado.Count > 0:
                PegarProjeto(colonia, Jeito.Copiar, _copiado);
                break;
            case Key.C:
                // A pá do buraco; de novo, o túnel; depois a picareta dos blocos avulsos; mais uma vez guarda.
                Empunhar(_ferramenta switch { Ferramenta.Buraco => Ferramenta.Tunel, Ferramenta.Tunel or Ferramenta.Cavar => Ferramenta.Cavar, _ => Ferramenta.Buraco }, 1);
                break;
            case Key.Home:
                Corte.MostrarTudo();
                break;
            case Key.B:
                // Cada toque passa para a forma seguinte; depois da última, guarda a ferramenta.
                // A pedra de 2, primeira da lista, é a principal: vem antes do cubo.
                var proxima = _ferramenta switch
                {
                    Ferramenta.Construir => 1,
                    Ferramenta.Peca when _forma == _formas[0] => -1,
                    Ferramenta.Peca => _formas.IndexOf(Deitada(_forma)) + 1,
                    _ => 0,
                };
                if (proxima < 0) Empunhar(Ferramenta.Construir, 3);
                else if (proxima == _formas.Count) Empunhar(Ferramenta.Nenhuma, 1);
                else
                {
                    (_forma, _rot, _espelho) = (_formas[proxima], _formas[proxima].Rotaciona ? _rot : 0, false);
                    if (_ferramenta == Ferramenta.Peca) MudarAltura(0);
                    else Empunhar(Ferramenta.Peca, 1);
                }
                break;
            case Key.P:
                EmpunharPosto("base:deposito");
                break;
            case Key.N:
                EmpunharPosto("base:bancada");
                break;
            case Key.M:
                EmpunharPosto("base:fornalha");
                break;
            case Key.L:
                EmpunharPosto("base:fogueira");
                break;
            case Key.Y:
                EmpunharPosto("base:cama");
                break;
            case Key.I:
                EmpunharPosto("base:casulo");
                break;
            case Key.O:
                AlternarPosto(Portas);
                break;
            case Key.V:
                Empunhar(Ferramenta.Cortar, 1);
                break;
            case Key.Z:
                Empunhar(Ferramenta.Limpar, 1);
                break;
            case Key.F9 or Key.F10 when !_jogo.Debug:
                _aviso.Text = "Tecla do modo debug: ligue em Esc, Modo debug";
                break;
            case Key.F9:
                _aviso.Text = colonia.ChamarOco(tecla.ShiftPressed ? "base:lasca" : "base:vulto") is null ? "Nenhum inimigo achou por onde entrar" : "";
                break;
            case Key.F10:
                colonia.PularParaProximoEntardecer();
                break;
            case Key.F7:
                EmpunharPosto("base:serraria");
                break;
            case Key.F2:
                EmpunharPosto("base:armeiro");
                break;
            case Key.F3:
                MostrarEquipamento();
                break;
            case Key.F4:
                _sons.TrocarVolume();
                _aviso.Text = _sons.Volume == 0 ? "Som desligado" : $"Som: {_sons.Volume}%";
                break;
            case Key.Space:
                _jogo.Pausar();
                break;
            case Key.F1:
                AlternarAjuda();
                break;
            case Key.U:
                Empunhar(Ferramenta.Urgente, AlturaMaxima);
                break;
            case Key.H:
                // De novo passa para a horta e as flores, na última espécie usada; mais uma vez guarda a ferramenta.
                Empunhar(_ferramenta is Ferramenta.Plantar or Ferramenta.Semear ? Ferramenta.Semear : Ferramenta.Plantar, 1);
                break;
            case Key.K:
                Empunhar(Ferramenta.Ponte, 1);
                break;
            case Key.J:
                Empunhar(Ferramenta.Batata, 1);
                break;
            case Key.G:
                Empunhar(Ferramenta.Colher, 1);
                break;
            case Key.Delete when TemEscolha:
                ApagarEscolha(colonia);
                break;
            case Key.R when _ferramenta == Ferramenta.Posto:
                _giro = (_giro + 1) % 4;
                MudarAltura(0);
                break;
            case Key.R when _ferramenta == Ferramenta.Peca:
                // Depois dos quatro lados, quem tem versão em pé se levanta; mais um toque e deita de novo.
                if (_forma.EmPe is { } levantada && _rot == 3) (_forma, _rot) = (_catalogos.Formas[levantada], 0);
                else if (Deitada(_forma) is var deitada && deitada != _forma) (_forma, _rot) = (deitada, 0);
                else if (_forma.Rotaciona) _rot = (_rot + 1) % 4;
                MudarAltura(0);
                break;
            case Key.R when _ferramenta != Ferramenta.Nenhuma:
                MudarAltura(1);
                break;
            case Key.F when _ferramenta != Ferramenta.Nenhuma:
                MudarAltura(-1);
                break;
            case Key.Escape when _ferramenta != Ferramenta.Nenhuma:
                Empunhar(Ferramenta.Nenhuma, 1);
                break;
            case Key.Escape when TemEscolha:
                LargarEscolha();
                break;
            case Key.Escape when _janela.Visible || _barra.Aberta || _ajuda.Visible || _ficha.Visible || _setores.TemAba || _placa.TemJanela:
                _ajuda.Visible = false;
                _ficha.Fechar();
                _setores.Fechar();
                _placa.Fechar();
                _janela.Fechar();
                _barra.Fechar();
                break;
            case Key.Escape when _visual.Selecionados.Count == 0 && _visual.ItemSelecionado is null && _colmeia is null:
                _jogo.AbrirMenu();
                break;
            case Key.Escape:
                (_visual.ItemSelecionado, _colmeia) = (null, null);
                _visual.Selecionados.Clear();
                break;
            case Key.X:
                foreach (var gelmo in _visual.Selecionados) colonia.CancelarOrdens(gelmo);
                break;
        }
    }

    public void AlternarAjuda() => _ajuda.Visible = !_ajuda.Visible;

    private void Selecionar(Colonia colonia, InputEventMouseButton clique)
    {
        var (_, item, _) = Apontar(colonia, clique.Position);
        var posto = PostoSobOCursor(colonia, clique.Position);
        _visual.ItemSelecionado = item;
        _colmeia = null;
        _ficha.Fechar();
        _placa.Fechar();
        if (posto is { Pronto: false })
        {
            _janela.Fechar();
            _barra.Fechar();
            _ficha.Mostrar(posto);
            return;
        }
        if (posto is { Tipo.Universal: true })
        {
            _janela.Fechar();
            _barra.Fechar();
            _ficha.Mostrar(posto);
            return;
        }
        if (posto is null)
        {
            _janela.Fechar();
            if (item is null && ObraSobOCursor(colonia, clique.Position) is { } obra)
            {
                _barra.Fechar();
                _ficha.Mostrar(obra);
            }
            return;
        }
        if (posto.Tipo.Porta is not null)
        {
            colonia.Trancar(posto, !posto.Trancada);
            _aviso.Text = $"{posto.Tipo.Nome}: {(posto.Trancada ? "trancada, ninguém passa" : "destrancada")}";
            _sons.Confirmar();
        }
        else if (posto is { Pronto: true, Enxame: { } enxame })
        {
            _janela.Fechar();
            (_colmeia, _visual.ItemSelecionado) = (posto, null);
            _visual.Selecionados.Clear();
            var estado = posto.Impedimento == Motivo.Nenhum ? "" : $", {posto.Impedimento.Texto()}";
            _aviso.Text = $"{char.ToUpper(posto.Tipo.Nome[0])}{posto.Tipo.Nome[1..]}: {enxame.Abelhas} de {Colonia.LimiteDeAbelhas} abelhas, {enxame.Favos} de {Colonia.FavosPorColmeia} favos, {colonia.FloresDe(posto)} flores por perto{estado}. Botão direito no chão: levar para lá";
        }
        else if (posto is { Pronto: true, Carrinho: { } carrinho })
        {
            _janela.Fechar();
            var estado = colonia.AvisoDoCarrinho(posto);
            var carga = string.Join(", ", System.Linq.Enumerable.Select(carrinho.Carga, c => $"{c.Value} de {_itens[c.Key].Nome}"));
            _aviso.Text = $"Carrinho: {(carga == "" ? "" : $"{carga}, ")}cabem {posto.Tipo.Carrinho}{(estado == "" ? "" : $"; {estado}")}";
        }
        else if (JanelaBancada.Serve(posto))
        {
            _barra.Fechar();
            _janela.Mostrar(posto);
        }
        else
        {
            _janela.Fechar();
            if (posto is { Pronto: true, Tipo.Enfeite.Vaso: { } grupo } && posto.Planta is null) _aviso.Text = $"{char.ToUpper(posto.Tipo.Nome[0])}{posto.Tipo.Nome[1..]}: escolha em Plantar {(grupo == "flor" ? "uma flor" : grupo == "arvore" ? "uma árvore" : "um cogumelo")} e clique aqui";
        }
    }

    private bool EmCima(Gelmo gelmo, Vector2 tela)
    {
        var ate = VisualColonia.ParaGodot(gelmo.Posicao) + Vector3.Up * 0.75f - _camera.ProjectRayOrigin(tela);
        var direcao = _camera.ProjectRayNormal(tela);
        return (ate - direcao * ate.Dot(direcao)).Length() < 0.4f;
    }

    /// <summary>Espaço que o posto ocupa. A porta estreita das partidas antigas é só o vão, sem os lados que serviram à obra.</summary>
    private static Aabb Ocupa(Posto posto)
    {
        var canto = new Vector3(posto.Canto.X, posto.Canto.Y, posto.Canto.Z);
        var tamanho = new Vector3(posto.Largura, posto.Tipo.Porta?.Altura ?? 1.2f, posto.Profundidade);
        if (posto is { Pronto: true, Tipo: { Porta: not null, Antigo: true } })
        {
            var eixo = posto.Girado ? Vector3.Right : Vector3.Back;
            (canto, tamanho) = (canto + eixo, tamanho - eixo * 2f);
        }
        return new Aabb(canto, tamanho);
    }

    /// <summary>O espaço que uma parede ou um piso fino ocupa, com um pouco de folga para o clique.</summary>
    private static Aabb Caixa(Borda borda)
    {
        var c = borda.Celula;
        var canto = new Vector3(c.X, c.Y, c.Z);
        return borda.Eixo switch
        {
            Borda.Oeste => new(canto + new Vector3(-0.1f, 0, 0), new Vector3(0.2f, Mundo.AlturaDaParede, 1)),
            Borda.Norte => new(canto + new Vector3(0, 0, -0.1f), new Vector3(1, Mundo.AlturaDaParede, 0.2f)),
            _ => new(canto, new Vector3(1, 0.12f, 1)),
        };
    }

    /// <summary>A que distância o raio entra na caixa; nulo se passa por fora.</summary>
    private static float? NaCaixa(Aabb caixa, Vector3 origem, Vector3 direcao)
    {
        var (entra, sai) = (0f, Alcance);
        for (var eixo = 0; eixo < 3; eixo++)
        {
            var (a, b) = ((caixa.Position[eixo] - origem[eixo]) / direcao[eixo], (caixa.End[eixo] - origem[eixo]) / direcao[eixo]);
            (entra, sai) = (Mathf.Max(entra, Mathf.Min(a, b)), Mathf.Min(sai, Mathf.Max(a, b)));
        }
        return entra < sai ? entra : null;
    }

    private Borda? FinaSobOCursor(Colonia colonia, Vector3 origem, Vector3 direcao, float limite)
    {
        Borda? melhor = null;
        limite += 0.15f;
        foreach (var borda in colonia.Mundo.Finas.Keys)
            if (!Corte.Esconde(borda.Celula.Y) && NaCaixa(Caixa(borda), origem, direcao) is { } ate && ate < limite) (melhor, limite) = (borda, ate);
        return melhor;
    }

    /// <summary>A célula do piso fino que o cursor vê por cima, antes de bater no terreno.</summary>
    private Celula? PisoSobOCursor(Colonia colonia, Vector3 origem, Vector3 direcao, float limite)
    {
        if (direcao.Y >= 0) return null;
        Celula? melhor = null;
        foreach (var borda in colonia.Mundo.Finas.Keys)
        {
            var c = borda.Celula;
            if (borda.Eixo != Borda.Chao || Corte.Esconde(c.Y)) continue;
            var ate = (c.Y + 0.09f - origem.Y) / direcao.Y;
            if (ate <= 0 || ate >= limite) continue;
            var ponto = origem + direcao * ate;
            if (Mathf.FloorToInt(ponto.X) == c.X && Mathf.FloorToInt(ponto.Z) == c.Z) (melhor, limite) = (c, ate);
        }
        return melhor;
    }

    /// <summary>A marca de obra mais à frente sob o cursor, sem atravessar o terreno.</summary>
    private Tarefa? ObraSobOCursor(Colonia colonia, Vector2 tela)
    {
        var (origem, direcao) = (_camera.ProjectRayOrigin(tela), _camera.ProjectRayNormal(tela));
        var limite = (Raio.Lancar(_mundo, new(origem.X, origem.Y, origem.Z), new(direcao.X, direcao.Y, direcao.Z), Alcance, Corte.Altura)?.Distancia ?? Alcance) + 0.3f;
        Tarefa? melhor = null;
        foreach (var tarefa in colonia.Tarefas)
        {
            if (tarefa.Automatica || tarefa.Dono is not null || tarefa.Setor is null) continue;
            if (tarefa.Peca is { Forma.Fina: not null } fina)
            {
                if (NaCaixa(Caixa(Borda.De(fina)), origem, direcao) is { } ate && ate < limite) (melhor, limite) = (tarefa, ate);
            }
            else if ((tarefa.Peca ?? colonia.PecaCavada(tarefa)) is { } peca) foreach (var c in peca.Celulas) Testar(c, 1f);
            // Da planta marcada vale o corpo todo; do canteiro, só o chão.
            else Testar(tarefa.Destino, tarefa.Tipo switch { TipoTarefa.Coletar => tarefa.Categoria == Categoria.Cortar ? 3.5f : 1f, TipoTarefa.Plantar => 0.4f, _ => 1f });

            void Testar(Celula c, float altura)
            {
                // Entre que distâncias o raio está dentro da caixa, eixo por eixo.
                Vector3 menor = new(c.X - 0.02f, c.Y, c.Z - 0.02f), maior = new(c.X + 1.02f, c.Y + altura + 0.02f, c.Z + 1.02f);
                var (entra, sai) = (0f, limite);
                for (var eixo = 0; eixo < 3; eixo++)
                {
                    var (a, b) = ((menor[eixo] - origem[eixo]) / direcao[eixo], (maior[eixo] - origem[eixo]) / direcao[eixo]);
                    (entra, sai) = (Mathf.Max(entra, Mathf.Min(a, b)), Mathf.Min(sai, Mathf.Max(a, b)));
                }
                if (entra < sai) (melhor, limite) = (tarefa, entra);
            }
        }
        return melhor;
    }

    private Posto? PostoSobOCursor(Colonia colonia, Vector2 tela)
    {
        var (origem, direcao) = (_camera.ProjectRayOrigin(tela), _camera.ProjectRayNormal(tela));
        Posto? melhor = null;
        var menor = Alcance;
        foreach (var posto in colonia.Postos)
        {
            // Ponte e trilho em obra ocupam uma linha de blocos, e não o retângulo do posto.
            if (posto.Pronto || (posto.Trecho ?? (IReadOnlyList<Celula>?)posto.Ponte?.Celulas) is not { } linha) Testar(Ocupa(posto));
            else foreach (var c in linha) Testar(new Aabb(new Vector3(c.X, c.Y, c.Z), new Vector3(1f, 0.3f, 1f)));

            void Testar(Aabb caixa)
            {
                var distancia = origem.DistanceTo(caixa.GetCenter());
                if (distancia < menor && caixa.IntersectsSegment(origem, origem + direcao * Alcance)) (melhor, menor) = (posto, distancia);
            }
        }
        return melhor;
    }

    private void Escolher(Gelmo gelmo, bool somar)
    {
        (_visual.ItemSelecionado, _colmeia) = (null, null);
        if (!somar) _visual.Selecionados.Clear();
        if (!_visual.Selecionados.Add(gelmo)) _visual.Selecionados.Remove(gelmo);
    }

    private void MostrarEquipamento()
    {
        _equipamento.Clear();
        _pecasParaTirar.Clear();
        // Equipado só luta: tirar tudo de uma vez é o caminho de volta ao trabalho.
        var equipados = _visual.Selecionados.Where(g => g.Equipamentos.Count > 0).OrderBy(g => g.Id).ToArray();
        if (equipados.Length > 1) Juntar("Todos: tirar tudo", equipados, null);
        foreach (var gelmo in equipados)
        {
            if (gelmo.Equipamentos.Count > 1) Juntar($"{gelmo.Nome}: tirar tudo", [gelmo], null);
            foreach (var (lugar, item) in gelmo.Equipamentos) Juntar($"{gelmo.Nome}: tirar {_itens[item.Tipo].Nome}", [gelmo], lugar);
        }
        if (_pecasParaTirar.Count == 0)
        {
            _aviso.Text = "Selecione um Gelmo com equipamento para tirar uma peça";
            return;
        }
        _equipamento.ResetSize();
        _equipamento.Popup(new Rect2I((Vector2I)GetViewport().GetMousePosition(), Vector2I.Zero));

        void Juntar(string texto, Gelmo[] gelmos, string? lugar)
        {
            _equipamento.AddItem(texto, _pecasParaTirar.Count);
            _pecasParaTirar.Add((gelmos, lugar));
        }
    }

    private void Mandar(Colonia colonia, InputEventMouseButton clique)
    {
        var (_, item, celula) = Apontar(colonia, clique.Position);
        if (!clique.ShiftPressed && item is not null && _itens[item.Tipo].Equipamento is not null && _visual.Selecionados.Count > 0)
        {
            var perto = _visual.Selecionados.MinBy(g => Navegacao.Distancia(g.Celula, item.Celula))!;
            colonia.OrdenarVestir(perto, item);
            Confirmar(VisualColonia.ParaGodot(item.Celula.Centro));
            return;
        }
        if (_visual.Selecionados.Count > 0 && OcoSobOCursor(colonia, clique.Position) is { } oco)
        {
            colonia.OrdenarAtacar(_visual.Selecionados.ToList(), oco);
            Confirmar(VisualColonia.ParaGodot(oco.Posicao));
            return;
        }
        if (celula is not { } destino) return;

        if (_visual.ItemSelecionado is { } levar)
        {
            colonia.PedirTransporte(levar, destino);
            _visual.ItemSelecionado = null;
        }
        else if (_visual.Selecionados.Count == 0)
        {
            if (_colmeia is not { } colmeia) return;
            if (colonia.MudarColmeia(colmeia, destino) is null)
            {
                _aviso.Text = "A colmeia não cabe aí: precisa de 1 bloco livre em chão firme";
                return;
            }
            (_colmeia, _aviso.Text) = (null, "Levando a colmeia. Perto de flores ela faz mel");
        }
        else if (clique.ShiftPressed)
        {
            // Só um item cabe em cada lugar: quem está de mãos vazias não entra na conta.
            var primeiro = _visual.Selecionados.FirstOrDefault(m => m.Item is not null) ?? _visual.Selecionados.First();
            colonia.OrdenarLargar(primeiro, destino);
        }
        else if (item is not null)
        {
            var perto = _visual.Selecionados.MinBy(m => (m.Item is null && !colonia.SoLuta(m) ? 0f : 10000f) + Navegacao.Distancia(m.Celula, item.Celula))!;
            colonia.OrdenarPegar(perto, item);
            destino = item.Celula;
        }
        else
        {
            colonia.OrdenarIr(_visual.Selecionados.ToList(), destino);
        }

        Confirmar(VisualColonia.ParaGodot(destino.Centro));
    }

    /// <summary>Num Gelmo, escolhe (Shift soma); com Gelmos escolhidos, manda: atacar, pegar ou ir.</summary>
    private void ClicarComODireito(Colonia colonia, InputEventMouseButton clique)
    {
        var posto = PostoSobOCursor(colonia, clique.Position);
        var gelmo = GelmoSobOCursor(colonia, clique.Position, posto);
        // O inimigo vem antes de um Gelmo que esteja na frente dele.
        var atacando = _visual.Selecionados.Count > 0 && OcoSobOCursor(colonia, clique.Position) is not null;
        if (gelmo is not null && !atacando) EscolherGelmo(gelmo, clique.ShiftPressed);
        else if (atacando || clique.ShiftPressed || !(Entregar(colonia, clique, posto) || PegarDoArmazem(colonia, posto))) Mandar(colonia, clique);
    }

    /// <summary>Clique numa obra, bancada ou armazém com a mão cheia: leva o item até lá. Falso se o clique é só para andar.</summary>
    private bool Entregar(Colonia colonia, InputEventMouseButton clique, Posto? posto)
    {
        var comCarga = _visual.Selecionados.Where(g => g.Item is not null && !colonia.SoLuta(g)).ToList();
        if (comCarga.Count == 0) return false;
        if (posto is not null)
        {
            posto = posto.Principal ?? posto;
            var foram = comCarga.Where(g => colonia.OrdenarEntregar(g, posto)).ToList();
            if (foram.Count > 0)
            {
                _aviso.Text = $"{string.Join(", ", foram.Select(g => g.Nome))}: levando {_itens[foram[0].Item!.Tipo].Nome} para {posto.Tipo.Nome}";
                Confirmar(new Vector3(posto.Canto.X + posto.Largura / 2f, posto.Canto.Y, posto.Canto.Z + posto.Profundidade / 2f));
                return true;
            }
            // Numa obra ou bancada que não quer aquilo, ele fica onde está e o aviso diz por quê.
            if (posto.Entradas.Count == 0 && !posto.Tipo.Guarda) return false;
            _aviso.Text = $"{posto.Tipo.Nome}: não precisa de {_itens[comCarga[0].Item!.Tipo].Nome} agora";
            return true;
        }
        if (ObraSobOCursor(colonia, clique.Position) is not { } obra) return false;
        var quem = comCarga.OrderBy(g => Navegacao.Distancia(g.Celula, obra.Destino)).FirstOrDefault(g => colonia.OrdenarFazer(g, obra));
        if (quem is null) return false;
        _aviso.Text = $"{quem.Nome}: levando {_itens[quem.Item!.Tipo].Nome} para a obra";
        Confirmar(VisualColonia.ParaGodot(obra.Destino.Centro));
        return true;
    }

    /// <summary>Clique num armazém ou monte: quem está de mãos vazias vai pegar. Falso se não há o que pegar ou quem pegue.</summary>
    private bool PegarDoArmazem(Colonia colonia, Posto? posto)
    {
        if (posto is not { Pronto: true, Tipo.Guarda: true }) return false;
        var canto = posto.Canto;
        var guardado = colonia.Itens.FirstOrDefault(i => i.Carregador is null && i.VestidoPor is null && i.Quantidade > 0 && i.Celula.Y == canto.Y &&
            i.Celula.X >= canto.X && i.Celula.X < canto.X + posto.Largura && i.Celula.Z >= canto.Z && i.Celula.Z < canto.Z + posto.Profundidade);
        var livres = _visual.Selecionados.Where(m => m.Item is null && !colonia.SoLuta(m)).ToList();
        if (guardado is null || livres.Count == 0) return false;
        var quem = livres.MinBy(m => Navegacao.Distancia(m.Celula, guardado.Celula))!;
        colonia.OrdenarPegar(quem, guardado);
        _aviso.Text = $"{quem.Nome} vai pegar {_itens[guardado.Tipo].Nome}";
        Confirmar(VisualColonia.ParaGodot(guardado.Celula.Centro));
        return true;
    }

    private void AbrirRoda()
    {
        // Segurar em cima de um Gelmo já o escolhe.
        if (_colonia is not null && _ferramenta == Ferramenta.Nenhuma && _visual.Selecionados.Count == 0 && Apontar(_colonia, _direito!.Position).Gelmo is { } apontado)
            _visual.Selecionados.Add(apontado);
        var aosGelmos = _ferramenta == Ferramenta.Nenhuma && _visual.Selecionados.Count > 0;
        if (!aosGelmos || _colonia is not { } colonia)
        {
            _roda.Abrir(_roda.GetLocalMousePosition(), false);
            return;
        }

        // A roda dos Gelmos vale para o lugar onde o botão foi apertado.
        var tela = _direito!.Position;
        var (_, item, chao) = Apontar(colonia, tela);
        var setor = ObraSobOCursor(colonia, tela)?.Setor ?? (PostoSobOCursor(colonia, tela) is { Pronto: false } obra ? obra.Setor : null) ?? _setores.EmFoco;
        _naRoda = (item, chao, OcoSobOCursor(colonia, tela), setor);

        var grupo = _visual.Selecionados;
        Dictionary<string, string> semUso = [], nomes = [];
        if (chao is null) semUso["gelmo:ir"] = "Não dá para ir aí";
        if (item is null) semUso["gelmo:pegar"] = "Nenhum item aqui";
        else nomes["gelmo:pegar"] = (_itens[item.Tipo].Equipamento is null ? "Pegar " : "Vestir ") + _itens[item.Tipo].Nome;
        if (grupo.All(g => g.Item is null)) semUso["gelmo:soltar"] = "Mãos vazias";
        if (grupo.All(g => g.Equipamentos.Count == 0)) semUso["gelmo:tirar"] = "Sem arma nem roupa";
        if (setor is null) semUso["gelmo:entrar"] = "Nenhuma tarefa aqui";
        else nomes["gelmo:entrar"] = (grupo.All(g => g.Setor == setor) ? "Sair de " : "Entrar em ") + setor.Nome;
        if (_naRoda.Oco is not null) nomes["gelmo:atacar"] = "Atacar este";
        if (chao is null) semUso["gelmo:avancar"] = "Não dá para ir aí";
        // A postura de agora vem marcada.
        foreach (var qual in (string[])["agressivo", "defensivo", "naoatirar"])
            if (grupo.All(g => g.Postura == PosturaDa(qual))) nomes["gelmo:" + qual] = "✓ " + NomeDaPostura(PosturaDa(qual));
        _roda.Abrir(_roda.GetLocalMousePosition(), true, semUso, nomes);
    }

    private (Item? Item, Celula? Chao, Oco? Oco, Setor? Setor) _naRoda;

    private static Postura PosturaDa(string fatia) => fatia switch { "defensivo" => Postura.Defensiva, "naoatirar" => Postura.SemAtirar, _ => Postura.Agressiva };
    private static string NomeDaPostura(Postura postura) => postura switch { Postura.Defensiva => "Defensivo", Postura.SemAtirar => "Não atirar", _ => "Agressivo" };

    private const string PrefixoDoGelmo = "gelmo:";

    private void OrdenarAosGelmos(Colonia colonia, string ordem)
    {
        var grupo = _visual.Selecionados.ToList();
        if (grupo.Count == 0) return;
        switch (ordem[PrefixoDoGelmo.Length..])
        {
            case "ir" when _naRoda.Chao is { } destino:
                colonia.OrdenarIr(grupo, destino);
                _aviso.Text = "A caminho";
                break;
            case "entrar" when _naRoda.Setor is { } setor:
                var (quantos, entraram) = colonia.AlternarNoSetor(grupo, setor);
                _aviso.Text = quantos == 0 ? "Quem está equipado para lutar não entra em tarefa" : $"{quantos} {(entraram ? "em" : "fora de")} {setor.Nome}";
                _setores.Atualizar();
                break;
            case "avancar" when _naRoda.Chao is { } frente:
                colonia.OrdenarAvancar(grupo, frente);
                _aviso.Text = "Avançando: luta com quem aparecer";
                break;
            case "agressivo" or "defensivo" or "naoatirar":
                var postura = PosturaDa(ordem[PrefixoDoGelmo.Length..]);
                colonia.OrdenarPostura(grupo, postura);
                _aviso.Text = "Postura: " + NomeDaPostura(postura).ToLowerInvariant();
                break;
            case "atacar":
                if (_naRoda.Oco is { } alvo && colonia.Ocos.Contains(alvo))
                {
                    colonia.OrdenarAtacar(grupo, alvo);
                    _aviso.Text = "Atacando";
                }
                else _aviso.Text = colonia.OrdenarAtacarPerto(grupo) ? "Atacando" : "Nenhum inimigo à vista";
                break;
            case "pegar" when _naRoda.Item is { Quantidade: > 0 } item:
                if (_itens[item.Tipo].Equipamento is not null) colonia.OrdenarVestir(grupo.MinBy(g => Navegacao.Distancia(g.Celula, item.Celula))!, item);
                else colonia.OrdenarPegar(grupo.MinBy(g => (g.Item is null && !colonia.SoLuta(g) ? 0f : 10000f) + Navegacao.Distancia(g.Celula, item.Celula))!, item);
                _aviso.Text = $"Indo pegar {_itens[item.Tipo].Nome}";
                break;
            case "soltar":
                colonia.OrdenarSoltar(grupo, _naRoda.Chao);
                _aviso.Text = "Levando até aí para largar";
                break;
            case "parar":
                colonia.OrdenarParar(grupo);
                _aviso.Text = "Parado até outra ordem";
                break;
            case "trabalhar":
                colonia.OrdenarTrabalhar(grupo);
                _aviso.Text = "De volta ao trabalho";
                break;
            case "tirar":
                foreach (var gelmo in grupo.Where(g => g.Equipamentos.Count > 0)) colonia.OrdenarTirar(gelmo);
                break;
        }
        _sons.Confirmar();
    }

    private Oco? OcoSobOCursor(Colonia colonia, Vector2 tela)
    {
        var (origem, direcao) = (_camera.ProjectRayOrigin(tela), _camera.ProjectRayNormal(tela));
        return colonia.Ocos.FirstOrDefault(o =>
        {
            var ate = VisualColonia.ParaGodot(o.Posicao) + Vector3.Up - origem;
            return (ate - direcao * ate.Dot(direcao)).Length() < 0.9f;
        });
    }

    /// <summary>O que está sob o cursor: o Gelmo ou item mais próximo do raio, e o lugar livre no terreno.</summary>
    private (Gelmo? Gelmo, Item? Item, Celula? Celula) Apontar(Colonia colonia, Vector2 tela)
    {
        var origem = _camera.ProjectRayOrigin(tela);
        var direcao = _camera.ProjectRayNormal(tela);
        var impacto = Raio.Lancar(_mundo, new(origem.X, origem.Y, origem.Z), new(direcao.X, direcao.Y, direcao.Z), Alcance, Corte.Altura);
        var limite = (impacto?.Distancia ?? Alcance) + 1f;

        var gelmo = MaisPertoDoRaio(colonia.Gelmos, m => VisualColonia.ParaGodot(m.Posicao) + Vector3.Up * 0.75f, 0.75f);
        var item = MaisPertoDoRaio(colonia.Itens.Where(i => i.Carregador is null && i.VestidoPor is null && i.Quantidade > 0), i => VisualColonia.ParaGodot(i.Celula.Centro) + Vector3.Up * 0.2f, 0.5f);

        Celula? celula = PisoSobOCursor(colonia, origem, direcao, impacto?.Distancia ?? Alcance);
        if (celula is null && impacto is { } b)
        {
            var c = new Celula(b.X + b.NormalX, b.Y + b.NormalY, b.Z + b.NormalZ);
            // Clicou na lateral de um bloco: desce até o chão em frente.
            while (c.Y > 0 && _mundo.Obter(c.X, c.Y - 1, c.Z) == CatalogoBlocos.Ar) c = c with { Y = c.Y - 1 };
            // No corte da visão por camadas, o topo de um bloco cheio não é lugar de ficar.
            celula = _mundo.Obter(c.X, c.Y, c.Z) == CatalogoBlocos.Ar ? c : null;
        }
        return (gelmo, item, celula);

        T? MaisPertoDoRaio<T>(IEnumerable<T> opcoes, Func<T, Vector3> centro, float raio) where T : class
        {
            T? melhor = null;
            var menor = raio;
            foreach (var opcao in opcoes)
            {
                var ate = centro(opcao) - origem;
                var aoLongo = ate.Dot(direcao);
                if (aoLongo < 0 || aoLongo > limite) continue;
                var desvio = (ate - direcao * aoLongo).Length();
                if (desvio < menor) (melhor, menor) = (opcao, desvio);
            }
            return melhor;
        }
    }

    // ---- Ferramentas de área ----

    /// <summary>Cada toque passa para o posto seguinte da lista; depois do último, guarda a ferramenta.</summary>
    private void AlternarPosto(string[] ids)
    {
        var atual = _ferramenta == Ferramenta.Posto ? Array.IndexOf(ids, _posto.Id) : -1;
        if (atual == ids.Length - 1) Empunhar(Ferramenta.Nenhuma, 1);
        else EmpunharPosto(ids[atual + 1]);
    }

    private void EmpunharPosto(string id)
    {
        var trocar = _ferramenta is Ferramenta.Posto && _posto.Id != id;
        _posto = _catalogos.Postos[id];
        if (_posto.Trilho) Empunhar(Ferramenta.Trilho, 1);
        else if (trocar) MudarAltura(0);
        else Empunhar(Ferramenta.Posto, 1);
    }

    private string DescreverPosto()
    {
        var custo = string.Join(" e ", (_posto.Custo ?? []).Select(c => $"{c.Value} {_itens[c.Key].Nome}"));
        return $"{char.ToUpper(_posto.Nome[0])}{_posto.Nome[1..]}: clique num lugar plano" + (_posto.Porta is null ? _posto.Enfeite?.Luz is null ? "" : _girado ? ", R põe em pé" : ", R pendura no teto" : ", R ou arrastar com o botão esquerdo gira") + (_posto.Perto is { } perto ? $" a até {perto.Distancia} blocos de: {_catalogos.Postos[perto.Posto].Nome}" : "") + (custo == "" ? "" : $" (custa {custo})");
    }

    private void Empunhar(Ferramenta ferramenta, int altura)
    {
        _ferramenta = _ferramenta == ferramenta ? Ferramenta.Nenhuma : ferramenta;
        // A picareta começa só com o que está à mostra.
        if (_ferramenta == Ferramenta.Cavar) altura = 0;
        (_altura, _inicio, _previa.Visible) = (altura, null, false);
        LargarEscolha();
        LargarProjeto();
        _buraco.Fechar();
        if (_ferramenta == Ferramenta.Tunel) _tunel.Empunhar(_moldeDoTunel);
        else _tunel.Fechar();
        // O buraco começa no chão: ele precisa estar à vista.
        if (_ferramenta == Ferramenta.Buraco) Corte.MostrarTudo();
        MudarAltura(0);
    }

    private static MultiMeshInstance3D CriarPrevia() => new()
    {
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Visible = false,
    };

    private PlanoDePecas Plano(Colonia colonia)
    {
        if (_forma.Viga is { } viga)
        {
            var rumo = _inicio is null ? _face : _rumo;
            return colonia.PlanejarVigas(viga, ParaCelula(_inicio ?? _fim), ParaCelula(_fim), rumo == Vector2I.Zero ? null : (rumo.X, rumo.Y));
        }
        var fora = ParaForaDaFace();
        return colonia.Planejar(_forma.Id, ParaCelula((_inicio ?? _fim) + fora), ParaCelula(_fim + fora), _rot, _espelho);
    }

    /// <summary>Peça comprida encostada de lado: anda para fora o quanto entraria no muro, e a outra ponta é que encosta.</summary>
    private Vector3I ParaForaDaFace()
    {
        if (_face == Vector2I.Zero) return Vector3I.Zero;
        var peca = new Peca(0, _forma, _catalogos.Blocos.IndiceDe("base:pedra"), ParaCelula(_fim), _rot, _espelho);
        var dentro = System.Linq.Enumerable.Min(peca.Celulas, p => (p.X - _fim.X) * _face.X + (p.Z - _fim.Z) * _face.Y);
        return dentro < 0 ? new Vector3I(-dentro * _face.X, 0, -dentro * _face.Y) : Vector3I.Zero;
    }

    /// <summary>Cada viga tem o seu comprimento, e portanto a sua malha: as que cabem em azul, as outras em vermelho.</summary>
    private void MostrarPreviaDasVigas(PlanoDePecas plano)
    {
        _previaDasPecas.Visible = _previaDaBase.Visible = false;
        var recusadas = plano.Recusadas ?? [];
        var total = plano.Pecas.Count + recusadas.Count;
        while (_previaDasVigas.GetChildCount() < total) _previaDasVigas.AddChild(new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        for (var i = 0; i < _previaDasVigas.GetChildCount(); i++)
        {
            var desenho = _previaDasVigas.GetChild<MeshInstance3D>(i);
            desenho.Visible = i < total;
            if (i >= total) continue;
            var cabe = i < plano.Pecas.Count;
            var peca = cabe ? plano.Pecas[i] : recusadas[i - plano.Pecas.Count];
            (desenho.Mesh, desenho.Transform, desenho.MaterialOverride) = (VisualPecas.Modelo(_catalogos.Blocos, peca.Forma, peca.Espelho), VisualPecas.Lugar(peca, 1.01f), cabe ? _vigaBoa : _pecaRuim);
        }
        _previaDasVigas.Visible = true;
        _motivo.Visible = plano.Motivo != Motivo.Nenhum;
        if (!_motivo.Visible) return;
        _motivo.Text = plano.Motivo.Texto();
        _motivo.Position = _cursor + new Vector2(24, 8);
    }

    /// <summary>A forma como aparece na barra: a versão em pé responde pela deitada.</summary>
    private TipoForma Deitada(TipoForma forma) => _formas.Find(f => f.EmPe == forma.Id) ?? forma;

    private string DescreverPeca()
    {
        if (_forma.Viga is not null) return $"{_forma.Nome}: aponte a lateral de uma parede e arraste";
        var gesto = _forma.Fina switch
        {
            TipoForma.Parede => "arraste para fazer uma fileira, R escolhe o lado do bloco",
            TipoForma.Piso => "arraste para encher a área",
            _ => (_forma.EscadaReta ? "arraste no sentido da subida para um lance; de lado, para alargar" : "arraste para fazer uma fileira") + (Deitada(_forma).EmPe is not null ? ", R gira e põe em pé" : _forma.Rotaciona ? ", R gira" : ""),
        };
        var (um, muitos) = _forma.Material switch { "base:madeira_talhada" => ("tábua", "tábuas"), "base:tronco" => ("tora", "toras"), _ => ("bloco", "blocos") };
        return $"{_forma.Nome}: {gesto}" + (_forma.Espelha ? ", T espelha" : "") + $" ({_forma.Custo} {(_forma.Custo == 1 ? um : muitos)} cada)";
    }

    private void MostrarPreviaDasPecas(Colonia colonia)
    {
        var plano = Plano(colonia);
        if (_forma.Viga is not null)
        {
            MostrarPreviaDasVigas(plano);
            return;
        }
        _previaDasVigas.Visible = false;
        _previaDasPecas.Multimesh.Mesh = VisualPecas.Modelo(_catalogos.Blocos, _forma, _espelho);
        Preencher(_previaDasPecas, plano.Pecas.Count, i => VisualPecas.Lugar(plano.Pecas[i], 1.01f));
        Preencher(_previaDaBase, plano.Base.Count, i => new Transform3D(Basis.Identity, VisualColonia.ParaGodot(plano.Base[i].Centro) + Vector3.Up * 0.5f));
        var cabe = plano.Motivo == Motivo.Nenhum;
        _previaDasPecas.MaterialOverride = cabe ? _pecaBoa : _pecaRuim;
        _previaDaBase.MaterialOverride = cabe ? _pecaBoa : _pecaRuim;
        _motivo.Visible = !cabe;
        if (cabe) return;
        _motivo.Text = plano.Motivo.Texto();
        _motivo.Position = _cursor + new Vector2(24, 8);
    }

    private void MudarAltura(int passo)
    {
        _altura = Mathf.Clamp(_altura + passo, _ferramenta == Ferramenta.Cavar ? 0 : 1, AlturaMaxima);
        _aviso.Text = _ferramenta switch
        {
            Ferramenta.Cavar => _altura == 0 ? "Minerar: arraste sobre minérios e pedras" : $"Minerar tudo, também a terra: {_altura} de profundidade",
            Ferramenta.Buraco => "Buraco: arraste para marcar a área",
            Ferramenta.Tunel => $"Túnel de {_moldeDoTunel}: clique numa parede de rocha",
            Ferramenta.Construir => $"Muro: {_altura} de altura",
            Ferramenta.Peca => DescreverPeca(),
            Ferramenta.Posto => DescreverPosto(),
            Ferramenta.Trilho => $"{NomeDoPosto}: arraste de um ponto ao outro",
            Ferramenta.Cortar => "Cortar árvores",
            Ferramenta.Reparar => "Consertar: arraste sobre o que está rachado",
            Ferramenta.Aplainar => "Aplainar: comece onde a altura está certa e arraste",
            Ferramenta.Limpar => _limpar is null ? "Limpar: arraste sobre o que está no chão" : $"Limpar, só {_itens[_limpar].Nome}: arraste sobre a área",
            Ferramenta.Plantar => "Plantar árvores: carvalho no vale, pinheiro no alto",
            Ferramenta.Semear => DescreverPlantio(),
            Ferramenta.Cristal => "Colher cristais: só os maduros",
            Ferramenta.Criar => $"Criar {NomeDoCriado()}: clique no chão",
            Ferramenta.Ponte => "Ponte: escolha o primeiro ponto",
            Ferramenta.Batata => "Colher comida: batatas, hortaliças, cogumelos e frutas",
            Ferramenta.Colher => "Colher fibra de capim e arbustos",
            Ferramenta.Urgente => "Muito alta: passe sobre obras ou postos",
            Ferramenta.Setor => $"Pôr em {_setorQueRecebe?.Nome}: arraste sobre o que já está marcado",
            _ => "",
        };
        _guardar.Visible = _ferramenta is Ferramenta.Cavar or Ferramenta.Buraco or Ferramenta.Tunel;
        Ordem = _ferramenta switch
        {
            Ferramenta.Nenhuma => "", Ferramenta.Construir => "forma:base:inteiro", Ferramenta.Peca => "forma:" + Deitada(_forma).Id, Ferramenta.Posto or Ferramenta.Trilho => "posto:" + _posto.Id,
            Ferramenta.Semear => "plantar:" + _especie, Ferramenta.Limpar when _limpar is not null => "limpar:" + _limpar, Ferramenta.Criar => "criar:" + _criar, Ferramenta.Tunel => $"tunel:{_moldeDoTunel}", _ => _ferramenta.ToString().ToLowerInvariant(),
        };
        MostrarPrevia();
    }

    /// <summary>Pega a ferramenta de uma ordem da barra; a que já está na mão é guardada.</summary>
    public void Ordenar(string ordem)
    {
        var guardar = ordem == Ordem;
        _ferramenta = Ferramenta.Nenhuma;
        if (guardar || ordem == "") Empunhar(Ferramenta.Nenhuma, 1);
        else if (ordem.StartsWith("posto:")) EmpunharPosto(ordem[6..]);
        else if (ordem.StartsWith("criar:"))
        {
            _criar = ordem[6..];
            Empunhar(Ferramenta.Criar, 1);
        }
        else if (ordem.StartsWith("tunel:"))
        {
            _moldeDoTunel = int.Parse(ordem[6..]);
            Empunhar(Ferramenta.Tunel, 1);
        }
        else if (ordem == "limpar" || ordem.StartsWith("limpar:"))
        {
            _limpar = ordem.Length > 7 ? ordem[7..] : null;
            Empunhar(Ferramenta.Limpar, 1);
        }
        else if (ordem.StartsWith("plantar:"))
        {
            _especie = ordem[8..];
            Empunhar(Ferramenta.Semear, 1);
        }
        else if (ordem.StartsWith("forma:"))
        {
            var forma = _catalogos.Formas[ordem[6..]];
            if (forma.Cubo)
            {
                Empunhar(Ferramenta.Construir, 3);
                return;
            }
            (_forma, _rot, _espelho) = (forma, forma.Rotaciona ? _rot : 0, false);
            Empunhar(Ferramenta.Peca, 1);
        }
        else
        {
            var ferramenta = Enum.Parse<Ferramenta>(ordem, true);
            Empunhar(ferramenta, ferramenta is Ferramenta.Urgente ? AlturaMaxima : 1);
        }
    }

    // O tipo que a limpeza recolhe; nulo é tudo.
    private string? _limpar;

    private string NomeDoCriado() => _criar == CriarGelmo ? "Gelmo" : Colonia.Soldados.ContainsKey(_criar) ? _criar : _catalogos.Inimigos[_criar].Nome;

    private string DescreverPlantio()
    {
        var tipo = _catalogos.Plantas[_especie];
        var onde = tipo.Crescimento > 0f ? "terra livre, longe de outras árvores" : tipo.Sombra ? "terra livre à sombra, perto de uma árvore ou sob um teto" : tipo.Agua > 0 ? $"terra livre a até {tipo.Agua} blocos da água" : "terra livre";
        var vaso = tipo.Grupo is "flor" or "cogumelo" or "arvore" ? ", ou o vaso certo" : "";
        return $"Plantar {tipo.Nome}: {onde}{vaso}" + (tipo.Semente is { } semente ? $". Gasta 1 {_itens[semente].Nome}" : "");
    }

    public void FecharJanela() => _janela.Fechar();

    public bool BarraAberta => _barra.Aberta;

    /// <summary>Ferramenta que traz para o setor o que já está marcado no mapa.</summary>
    public void PorNoSetor(Setor setor)
    {
        _setorQueRecebe = setor;
        Empunhar(Ferramenta.Setor, AlturaMaxima);
    }

    /// <summary>Quatro cantos laranja no chão, em volta do posto aberto na janela.</summary>
    private void MarcarPosto(Posto? posto)
    {
        _postoMarcado = posto;
        _cantos.Visible = posto is not null;
        if (posto is null) return;
        var caixa = Ocupa(posto).Grow(0.12f);
        var malha = new SurfaceTool();
        malha.Begin(Mesh.PrimitiveType.Triangles);
        for (var i = 0; i < 4; i++)
        {
            var (x, z) = (i % 2, i / 2);
            var quina = new Vector3(caixa.Position.X + x * caixa.Size.X, posto.Canto.Y + 0.05f, caixa.Position.Z + z * caixa.Size.Z);
            Vector3 dentroX = new(x == 0 ? 1 : -1, 0, 0), dentroZ = new(0, 0, z == 0 ? 1 : -1);
            foreach (var lado in (Vector3[])[dentroX, dentroZ, Vector3.Up])
                malha.AppendFrom(new BoxMesh { Size = Vector3.One * 0.06f + lado.Abs() * 0.45f }, 0, new Transform3D(Basis.Identity, quina + lado * 0.225f));
        }
        _cantos.Mesh = malha.Commit();
    }

    /// <summary>Trata o mouse quando há ferramenta na mão. Devolve true se o evento foi usado.</summary>
    private bool Desenhar(Colonia colonia, InputEvent evento)
    {
        if (evento is InputEventMouse mouse) _cursor = mouse.Position;
        switch (evento)
        {
            // Com um posto na mão, apertar fixa o lugar, arrastar o vira e soltar o põe.
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } clique when _ferramenta == Ferramenta.Posto && !_posto.Trilho:
                if (clique.Pressed)
                {
                    if (Mirar(colonia, clique.Position) is var (onde, _)) (_fim, _inicio, _apertou) = (onde, onde, clique.Position);
                }
                else if (_inicio is not null)
                {
                    Aplicar(colonia);
                    _inicio = null;
                }
                MostrarPrevia();
                return true;
            case InputEventMouseMotion arrasto when _ferramenta == Ferramenta.Posto && !_posto.Trilho && _inicio is not null && (arrasto.ButtonMask & MouseButtonMask.Left) != 0:
                VirarPeloArrasto(arrasto.Position);
                MostrarPrevia();
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } clique:
                if (Mirar(colonia, clique.Position) is var (c, lateral))
                {
                    _fim = c;
                    // Na ponte, o segundo clique marca a outra ponta em vez de recomeçar.
                    if (clique.Pressed && (_ferramenta != Ferramenta.Ponte || _inicio is null)) (_inicio, _naLateral, _rumo) = (_fim, lateral, _face);
                }
                MostrarPrevia();
                if (!clique.Pressed && _ferramenta == Ferramenta.Ponte)
                {
                    if (_inicio is { } ponta && ponta != _fim) LigarPonte(colonia, ParaCelula(ponta), ParaCelula(_fim));
                    return true;
                }
                if (!clique.Pressed && _inicio is not null)
                {
                    Aplicar(colonia);
                    _inicio = null;
                    _previaDoCorte.Visible = _previa.Visible = _previaDasPecas.Visible = _previaDaBase.Visible = _previaDasVigas.Visible = _previaDoTrilho.Visible = _motivo.Visible = false;
                }
                return true;
            case InputEventMouseMotion movimento when (movimento.ButtonMask & MouseButtonMask.Middle) == 0:
                if (Mirar(colonia, movimento.Position) is var (sob, _))
                {
                    _fim = sob;
                    MostrarPrevia();
                }
                return true;
            default:
                return false;
        }
    }

    private static Celula ParaCelula(Vector3I v) => new(v.X, v.Y, v.Z);

    /// <summary>A frente do posto acompanha o rumo em que o mouse foi arrastado, no chão.</summary>
    private void VirarPeloArrasto(Vector2 tela)
    {
        // Na lanterna o giro é "pendurada": não muda num arrasto.
        if (_posto.Enfeite?.Luz is not null || tela.DistanceTo(_apertou) < ArrastoQueGira) return;
        var chao = new Plane(Vector3.Up, _fim.Y);
        if (chao.IntersectsRay(_camera.ProjectRayOrigin(_apertou), _camera.ProjectRayNormal(_apertou)) is not { } de ||
            chao.IntersectsRay(_camera.ProjectRayOrigin(tela), _camera.ProjectRayNormal(tela)) is not { } ate) return;
        var rumo = ate - de;
        _giro = Mathf.Abs(rumo.X) > Mathf.Abs(rumo.Z) ? rumo.X > 0 ? 1 : 3 : rumo.Z > 0 ? 0 : 2;
    }

    private void LigarPonte(Colonia colonia, Celula a, Celula b)
    {
        var problema = colonia.ConferirPonte(a, b);
        if (problema == ProblemaDePonte.Nenhum)
        {
            colonia.PedirPonte(a, b);
            Confirmar(VisualColonia.ParaGodot(b.Centro));
            _inicio = null;
            MudarAltura(0);
            return;
        }
        // Mantém a primeira ponta, para tentar outro lugar do lado de lá.
        _aviso.Text = "Ponte: " + Explicar(problema);
    }

    private static string Explicar(ProblemaDePonte problema) => problema switch
    {
        ProblemaDePonte.PontaSemChao => "as duas pontas precisam de chão firme e livre",
        ProblemaDePonte.CurtaDemais => "escolha o segundo ponto",
        ProblemaDePonte.LongaDemais => $"longe demais, o máximo é {Colonia.ComprimentoMaximoDaPonte} blocos",
        ProblemaDePonte.IngremeDemais => "íngreme demais, aproxime a altura das pontas",
        ProblemaDePonte.Obstruida => "há terreno, árvore ou água no caminho",
        ProblemaDePonte.LugarOcupado => "uma das pontas já está em uso",
        _ => "",
    };

    private string NomeDoPosto => char.ToUpper(_posto.Nome[0]) + _posto.Nome[1..];

    private void MostrarPreviaDoTrilho(Colonia colonia)
    {
        _previaDoTrilho.Visible = true;
        var (a, b) = (ParaCelula(_inicio ?? _fim), ParaCelula(_fim));
        var plano = colonia.PlanejarTrilho(a, b);
        var cabe = plano.Problema == ProblemaDeTrilho.Nenhum;
        _motivo.Visible = !cabe;
        _motivo.Text = Explicar(plano.Problema);
        _motivo.Position = _cursor + new Vector2(24, 8);
        if (_trilhoDaPrevia == (a, b, _posto.Id, colonia.VersaoDosTrilhos)) return;
        _trilhoDaPrevia = (a, b, _posto.Id, colonia.VersaoDosTrilhos);
        _previaDoTrilho.DeObra = cabe ? _corBoa : _corRuim;
        // O bloco que parou o traçado também aparece, em vermelho.
        var celulas = cabe || plano.Celulas.Contains(plano.Onde) ? plano.Celulas : [.. plano.Celulas, plano.Onde];
        var todas = celulas.ToHashSet();
        _previaDoTrilho.Mostrar(celulas.Where(c => !colonia.NoTrilho(c)).Select(c => (c, _posto.Id)), c => todas.Contains(c) || colonia.NoTrilho(c));
        var novos = plano.Celulas.Count(c => !colonia.NoTrilho(c));
        _aviso.Text = cabe ? $"{NomeDoPosto}: {novos} {(novos == 1 ? "bloco" : "blocos")}, um trilho em cada" : $"{NomeDoPosto}: {Explicar(plano.Problema)}";
    }

    private static string Explicar(ProblemaDeTrilho problema) => problema switch
    {
        ProblemaDeTrilho.Obstruido => "há algo no caminho",
        ProblemaDeTrilho.DegrauAlto => "o trilho só sobe ou desce 1 bloco por vez",
        ProblemaDeTrilho.CurvaNaSubida => "a subida precisa de trilho reto dos dois lados",
        _ => "",
    };

    private void MostrarPreviaDaPonte(Colonia colonia)
    {
        Celula a = ParaCelula(_inicio!.Value), b = ParaCelula(_fim);
        if (_pontasDaPrevia == (a, b)) return;
        _pontasDaPrevia = (a, b);
        var problema = colonia.ConferirPonte(a, b);
        _previaDaPonte.Visible = problema is not (ProblemaDePonte.CurtaDemais or ProblemaDePonte.LongaDemais);
        if (_previaDaPonte.Visible) VisualPontes.Encaixar(_previaDaPonte, a, b);
        // As mesmas cores das outras prévias: azul onde pode, vermelho onde não.
        _previaDaPonte.MaterialOverride = Silhueta.Com(problema == ProblemaDePonte.Nenhum ? Silhueta.Azul : new Color(1f, 0.28f, 0.22f, 0.62f));
        _aviso.Text = problema == ProblemaDePonte.Nenhum
            ? $"Ponte: {Colonia.Comprimento(a, b):0} blocos, custa {Colonia.CordasPara(a, b)} corda(s)"
            : "Ponte: " + Explicar(problema);
    }

    /// <summary>Onde a ferramenta age. A de cavar pega o próprio bloco apontado, também pela lateral.</summary>
    private (Vector3I Celula, bool Lateral)? Mirar(Colonia colonia, Vector2 tela)
    {
        // Arrastando piso, o cursor fica na altura em que o arrasto começou.
        if (_ferramenta == Ferramenta.Peca && _forma.Fina == TipoForma.Piso && _inicio is { } comeco)
        {
            Vector3 olho = _camera.ProjectRayOrigin(tela), rumo = _camera.ProjectRayNormal(tela);
            if (rumo.Y < -0.01f && (comeco.Y - olho.Y) / rumo.Y is > 0 and var ate)
            {
                var ponto = olho + rumo * ate;
                return (new Vector3I(Mathf.FloorToInt(ponto.X), comeco.Y, Mathf.FloorToInt(ponto.Z)), false);
            }
        }
        if (_ferramenta is Ferramenta.Peca or Ferramenta.Construir) return Empilhar(colonia, tela);
        if (_ferramenta != Ferramenta.Cavar)
            return Apontar(colonia, tela).Celula is { } c ? (new Vector3I(c.X, c.Y, c.Z), false) : null;

        var origem = _camera.ProjectRayOrigin(tela);
        var direcao = _camera.ProjectRayNormal(tela);
        return Raio.Lancar(_mundo, new(origem.X, origem.Y, origem.Z), new(direcao.X, direcao.Y, direcao.Z), Alcance, Corte.Altura) is { } b
            ? (new Vector3I(b.X, b.Y + 1, b.Z), b.NormalY == 0)
            : null;
    }

    /// <summary>Com pedra na mão, o cursor também para nas pedras marcadas: em cima delas vai a próxima. Ao lado, desce até o chão ou até outra pedra.</summary>
    private (Vector3I Celula, bool Lateral)? Empilhar(Colonia colonia, Vector2 tela)
    {
        Vector3 o = _camera.ProjectRayOrigin(tela), d = _camera.ProjectRayNormal(tela);
        var bloco = Raio.Lancar(_mundo, new(o.X, o.Y, o.Z), new(d.X, d.Y, d.Z), Alcance, Corte.Altura, colonia.Marcado);
        // Em cima de um piso fino se constrói como em cima de um bloco.
        if (PisoSobOCursor(colonia, o, d, bloco?.Distancia ?? Alcance) is { } piso)
        {
            _face = Vector2I.Zero;
            return (new Vector3I(piso.X, piso.Y, piso.Z), false);
        }
        if (bloco is not { } b) return null;
        var c = new Celula(b.X + b.NormalX, b.Y + b.NormalY, b.Z + b.NormalZ);
        _face = b.NormalY == 0 ? new Vector2I(b.NormalX, b.NormalZ) : Vector2I.Zero;
        // Por cima, a peça assenta no que houver embaixo. Pela lateral, fica na altura clicada, em balanço.
        if (_face == Vector2I.Zero)
            while (c.Y > 0 && !Firme(c with { Y = c.Y - 1 })) c = c with { Y = c.Y - 1 };
        return Firme(c) ? null : (new Vector3I(c.X, c.Y, c.Z), false);

        bool Firme(Celula onde) => _mundo.Obter(onde.X, onde.Y, onde.Z) != CatalogoBlocos.Ar || colonia.Marcado(onde);
    }

    /// <summary>Caixa desenhada pelo jogador. O muro é uma linha no eixo em que o arrasto foi maior.</summary>
    private (Vector3I Menor, Vector3I Maior) Area()
    {
        var inicio = _inicio ?? _fim;
        var fim = new Vector3I(
            Mathf.Clamp(_fim.X, inicio.X - LadoMaximo + 1, inicio.X + LadoMaximo - 1), inicio.Y,
            Mathf.Clamp(_fim.Z, inicio.Z - LadoMaximo + 1, inicio.Z + LadoMaximo - 1));
        if (_ferramenta == Ferramenta.Construir)
        {
            if (Mathf.Abs(fim.X - inicio.X) >= Mathf.Abs(fim.Z - inicio.Z)) fim.Z = inicio.Z;
            else fim.X = inicio.X;
        }

        var menor = new Vector3I(Mathf.Min(inicio.X, fim.X), inicio.Y, Mathf.Min(inicio.Z, fim.Z));
        var maior = new Vector3I(Mathf.Max(inicio.X, fim.X), inicio.Y, Mathf.Max(inicio.Z, fim.Z));
        switch (_ferramenta)
        {
            case Ferramenta.Cavar:
                (menor.Y, maior.Y) = (inicio.Y - Mathf.Max(1, _altura), inicio.Y - 1);
                break;
            case Ferramenta.Construir:
                maior.Y = inicio.Y + _altura - 1;
                break;
            case Ferramenta.Posto:
                if (_posto.Porta is null)
                {
                    var (largura, fundo) = Giro % 2 == 1 ? (_posto.Profundidade, _posto.Largura) : (_posto.Largura, _posto.Profundidade);
                    (menor, maior) = (_fim, _fim + new Vector3I(largura - 1, 0, fundo - 1));
                    break;
                }
                // Na porta, o vão fica sob o cursor.
                menor = _fim;
                maior = menor + (_girado ? new Vector3I(_posto.Profundidade - 1, _posto.Porta.Altura - 1, _posto.Largura - 1) : new Vector3I(_posto.Largura - 1, _posto.Porta.Altura - 1, _posto.Profundidade - 1));
                break;
            // Um clique só pega também em volta: acertar o pé de uma árvore é difícil.
            case Ferramenta.Cortar or Ferramenta.Colher or Ferramenta.Batata or Ferramenta.Cristal or Ferramenta.Limpar or Ferramenta.Reparar when inicio.X == fim.X && inicio.Z == fim.Z:
                (menor, maior) = (menor - new Vector3I(1, 0, 1), maior + new Vector3I(1, 0, 1));
                break;
            case Ferramenta.Criar:
                (menor, maior) = (_fim, _fim);
                break;
            case Ferramenta.Urgente or Ferramenta.Setor:
                (menor.Y, maior.Y) = (inicio.Y - _altura, inicio.Y + _altura);
                break;
        }
        return (menor, maior);
    }

    private void MostrarPrevia()
    {
        _previa.Visible = _ferramenta is not (Ferramenta.Nenhuma or Ferramenta.Buraco or Ferramenta.Tunel) && _fim != Vector3I.Zero;
        _previaDoCorte.Visible = _previaDasPecas.Visible = _previaDaBase.Visible = _previaDasVigas.Visible = _motivo.Visible = _previaDoTrilho.Visible = false;
        _previaDosBlocos.Visible = _previaDasRochas.Visible = false;
        if (_previaDoPosto is not null) _previaDoPosto.Visible = false;
        if (_previaDaPorta is { } antes && !(_previa.Visible && _ferramenta == Ferramenta.Posto && antes.Tipo == _posto))
        {
            antes.QueueFree();
            _previaDaPorta = null;
        }
        if (_ferramenta == Ferramenta.Trilho && _colonia is not null)
        {
            if (_previa.Visible) MostrarPreviaDoTrilho(_colonia);
            _previa.Visible = _previaDaPonte.Visible = false;
            _pontasDaPrevia = null;
            return;
        }
        if (_ferramenta == Ferramenta.Peca && _colonia is not null)
        {
            if (_previa.Visible) MostrarPreviaDasPecas(_colonia);
            _previa.Visible = _previaDaPonte.Visible = false;
            _pontasDaPrevia = null;
            return;
        }
        if (_ferramenta == Ferramenta.Ponte && _inicio is not null && _colonia is not null)
        {
            _previa.Visible = false;
            MostrarPreviaDaPonte(_colonia);
            return;
        }
        (_previaDaPonte.Visible, _pontasDaPrevia) = (false, null);
        if (!_previa.Visible) return;
        var (menor, maior) = Area();
        if (_ferramenta == Ferramenta.Aplainar && _colonia is { } daArea)
        {
            // Azul o que vai ser posto, vermelho o que vai sair.
            var plano = daArea.PlanejarAplainar(ParaCelula(_inicio ?? _fim), ParaCelula(_fim));
            Blocos(_previaDaBase, plano.Encher, _vigaBoa, 1f);
            Blocos(_previaDoCorte, plano.Cortar, _pecaRuim, 1.02f);
            _previa.Visible = plano.Vazio;
            return;

            static void Blocos(MultiMeshInstance3D desenho, IReadOnlyList<Celula> celulas, Material material, float escala)
            {
                desenho.MaterialOverride = material;
                Preencher(desenho, celulas.Count, i => new Transform3D(Basis.FromScale(Vector3.One * escala), VisualColonia.ParaGodot(celulas[i].Centro) + Vector3.Up * 0.5f));
            }
        }
        if (_ferramenta == Ferramenta.Construir && _colonia is { } daObra)
        {
            // O muro já aparece com as pedras que ele vai ter, menos as que estão de pé ou marcadas.
            _previa.Visible = false;
            var blocos = DoMuro(menor, maior).Where(c => _mundo.Obter(c.X, c.Y, c.Z) == CatalogoBlocos.Ar && !daObra.Marcado(c)).ToList();
            _previaDaBase.MaterialOverride = _pecaBoa;
            Preencher(_previaDaBase, blocos.Count, i => new Transform3D(Basis.Identity, VisualColonia.ParaGodot(blocos[i].Centro) + Vector3.Up * 0.5f));
            return;
        }
        if (_ferramenta == Ferramenta.Posto && _posto.Porta is not null)
        {
            // A silhueta da porta é ela mesma.
            if (_previaDaPorta is null) AddChild(_previaDaPorta = new VisualPorta(_posto));
            _previaDaPorta.Por(menor, _girado);
            _previa.Visible = false;
            return;
        }
        var cor = AreaFina.Comum;
        if (_colonia is { } colonia)
        {
            if (_ferramenta == Ferramenta.Posto && (colonia.LongeDe(_posto.Id, ParaCelula(menor)) is not null || colonia.NoLimite(_posto.Id) || colonia.ParedeNoMeio(_posto.Id, ParaCelula(menor), _girado, Giro) || (_girado && _posto.Enfeite?.Luz is not null && colonia.TetoDe(ParaCelula(menor)) is null))) cor = AreaFina.Ruim;
            else if (_ferramenta == Ferramenta.Semear && _catalogos.Plantas[_especie].Crescimento <= 0f) cor = Cultivaveis(colonia, menor, maior).Any() ? AreaFina.Boa : AreaFina.Ruim;
        }
        // Cavar para baixo ou pela lateral pega um volume; o resto é uma área no chão.
        var volume = _ferramenta == Ferramenta.Cavar && (_altura > 0 || _naLateral);
        if (_ferramenta == Ferramenta.Cavar) cor = CorDeMinerar;
        if (_ferramenta == Ferramenta.Posto) MostrarPreviaDoPosto(menor, cor == AreaFina.Ruim);
        _previa.Mostrar(menor, maior, cor, volume ? null : _ferramenta == Ferramenta.Posto || Corte.Ligado ? (_, _) => (_inicio ?? _fim).Y : _mundo.AlturaDoChao);
        if (_ferramenta == Ferramenta.Cavar && _colonia is { } mineradora) MostrarPreviaDaMineracao(mineradora, menor, maior);
    }

    private void MostrarPreviaDoPosto(Vector3I canto, bool ruim)
    {
        if (_previaDoPosto is null || _postoDaPrevia != (_posto, _giro, canto))
        {
            _previaDoPosto?.QueueFree();
            AddChild(_previaDoPosto = _visual.PreviaDoPosto(_posto, ParaCelula(canto), _girado, Giro));
            _postoDaPrevia = (_posto, _giro, canto);
        }
        _previaDoPosto.Visible = true;
        // Vermelho onde não pode: o mesmo aviso da área no chão.
        Silhueta.Vestir(_previaDoPosto, Silhueta.Com(ruim ? new Color(1f, 0.28f, 0.22f, 0.62f) : Silhueta.Azul));
    }

    /// <summary>Segue as mesmas escolhas de <see cref="Aplicar"/>, sem marcar nada.</summary>
    private void MostrarPreviaDaMineracao(Colonia colonia, Vector3I menor, Vector3I maior)
    {
        if (_previaDosBlocos.GetParent() is null)
        {
            _previaDasRochas.Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = VisualColonia.Moldura(0.98f, 0.09f) };
            var tinta = VisualColonia.MaterialFantasma(CorDeMinerar);
            tinta.NoDepthTest = true;
            _previaDasRochas.MaterialOverride = tinta;
            AddChild(_previaDosBlocos);
            AddChild(_previaDasRochas);
        }
        var soMinerio = _altura == 0 && !(_naLateral && _inicio == _fim) && !Corte.Ligado;
        var inicio = (_inicio ?? _fim).Y;
        var cor = CorDeMinerar.SrgbToLinear();
        _previaDosBlocos.Comecar();
        for (var z = menor.Z; z <= maior.Z; z++)
        for (var x = menor.X; x <= maior.X; x++)
        {
            if (!_mundo.Contem(x, 0, z)) continue;
            if (soMinerio)
            {
                var chao = _mundo.AlturaDoChao(x, z);
                if (!Colonia.AoAlcanceDaMineracao(chao, inicio)) continue;
                foreach (var c in colonia.BlocosAMinerar(x, chao, z)) _previaDosBlocos.Marcar(c, cor);
            }
            else
                for (var y = maior.Y + (_naLateral || Corte.Ligado ? 0 : 3); y >= menor.Y; y--)
                    if (y >= 1 && _mundo.Contem(x, y, z) && _mundo.Obter(x, y, z) != CatalogoBlocos.Ar) _previaDosBlocos.Marcar(new Celula(x, y, z), cor);
        }
        _previaDosBlocos.Terminar();
        _previaDosBlocos.Visible = true;

        var rochas = colonia.Plantas.Where(p => _catalogos.Plantas[p.Tipo].Coleta == "minerar"
            && p.X >= menor.X && p.X < maior.X + 1 && p.Z >= menor.Z && p.Z < maior.Z + 1
            && (soMinerio ? Colonia.AoAlcanceDaMineracao(p.Y, inicio) : p.Y >= menor.Y && p.Y <= maior.Y + 3)).ToList();
        Preencher(_previaDasRochas, rochas.Count, i => new Transform3D(Basis.Identity, new Vector3(Mathf.Floor(rochas[i].X) + 0.5f, rochas[i].Y + 0.5f, Mathf.Floor(rochas[i].Z) + 0.5f)));
    }

    /// <summary>Os blocos do muro. Em terreno irregular, a base desce até encontrar o chão.</summary>
    private IEnumerable<Celula> DoMuro(Vector3I menor, Vector3I maior)
    {
        for (var z = menor.Z; z <= maior.Z; z++)
        for (var x = menor.X; x <= maior.X; x++)
        {
            var baixo = menor.Y;
            while (baixo > 1 && _mundo.Obter(x, baixo - 1, z) == CatalogoBlocos.Ar) baixo--;
            for (var y = baixo; y <= maior.Y; y++) yield return new Celula(x, y, z);
        }
    }

    private static void Preencher(MultiMeshInstance3D previa, int total, Func<int, Transform3D> lugar)
    {
        var lote = previa.Multimesh;
        if (lote.InstanceCount < total) lote.InstanceCount = total * 2;
        for (var i = 0; i < total; i++) lote.SetInstanceTransform(i, lugar(i));
        lote.VisibleInstanceCount = total;
        previa.Visible = total > 0;
    }

    private IEnumerable<Celula> Cultivaveis(Colonia colonia, Vector3I menor, Vector3I maior)
    {
        for (var z = menor.Z; z <= maior.Z; z++)
        for (var x = menor.X; x <= maior.X; x++)
        {
            var c = new Celula(x, _mundo.AlturaDoChao(x, z), z);
            if (colonia.PodeCultivar(c, _especie) || colonia.VasoEm(c)?.Tipo.Enfeite!.Vaso == _catalogos.Plantas[_especie].Grupo) yield return c;
        }
    }

    private void Aplicar(Colonia colonia)
    {
        var (menor, maior) = Area();
        if (_ferramenta == Ferramenta.Peca)
        {
            var plano = Plano(colonia);
            if (colonia.Pedir(plano) is not Motivo.Nenhum and var motivo)
            {
                _aviso.Text = $"{_forma.Nome}: {motivo.Texto()}";
                return;
            }
            var blocos = plano.Pecas.Sum(p => p.Forma.Custo) + plano.Base.Count;
            _aviso.Text = $"{_forma.Nome}: {plano.Pecas.Count} marcada(s), {blocos} {(_forma.Material is null ? "bloco(s)" : "tábua(s)")} no total";
        }
        else if (_ferramenta == Ferramenta.Trilho)
        {
            var plano = colonia.PlanejarTrilho(ParaCelula(_inicio ?? _fim), ParaCelula(_fim));
            var marcados = colonia.PedirTrilho(_posto.Id, plano);
            _aviso.Text = $"{NomeDoPosto}: " + (plano.Problema != ProblemaDeTrilho.Nenhum ? Explicar(plano.Problema) : marcados == 0 ? "já há trilho aí" : $"{marcados} marcado(s)");
            if (marcados == 0) return;
        }
        else if (_ferramenta == Ferramenta.Posto)
        {
            if (colonia.CriarPosto(_posto.Id, new Celula(menor.X, menor.Y, menor.Z), _girado, Giro) is null)
            {
                _aviso.Text = colonia.LongeDe(_posto.Id, ParaCelula(menor)) is { } perto
                    ? $"Longe demais: precisa ficar a até {perto.Distancia} blocos de: {_catalogos.Postos[perto.Posto].Nome}"
                    : colonia.ParedeNoMeio(_posto.Id, new Celula(menor.X, menor.Y, menor.Z), _girado, Giro)
                    ? "Aqui não cabe: tem parede no meio"
                    : colonia.NoLimite(_posto.Id)
                    ? $"A árvore-mãe já sustenta {colonia.LimiteDe(_posto.Id)} de: {_posto.Nome}" + (colonia.OndaDoProximoLimite is { } onda ? $". Ela cresce depois da invasão {onda}" : ", o máximo")
                    : _posto.Sentinela is not null
                    ? "Aqui não cabe: precisa de um bloco livre, com espaço em cima para o cristal"
                    : _girado && _posto.Enfeite?.Luz is not null && colonia.TetoDe(ParaCelula(menor)) is null
                    ? "Para pendurar, precisa de um teto de 2 a 4 blocos acima do chão. R põe em pé"
                    : _posto.Porta is { } porta
                    ? $"Aqui não cabe: a porta precisa de {_posto.Largura}x{porta.Altura} livre e de chão plano na frente e atrás"
                    : $"Aqui não cabe: precisa de {(Giro % 2 == 1 ? _posto.Profundidade : _posto.Largura)}x{(Giro % 2 == 1 ? _posto.Largura : _posto.Profundidade)} plano e livre";
                return;
            }
        }
        else if (_ferramenta is Ferramenta.Cortar or Ferramenta.Colher or Ferramenta.Batata or Ferramenta.Cristal)
        {
            var (coleta, verbo) = _ferramenta switch { Ferramenta.Cortar => ("cortar", "cortar"), Ferramenta.Batata => ("alimento", "colher"), Ferramenta.Cristal => ("cristal", "colher"), _ => ("colher", "colher") };
            var total = 0;
            for (var z = menor.Z; z <= maior.Z; z++)
            for (var x = menor.X; x <= maior.X; x++)
                if (colonia.PedirColeta(new Celula(x, _mundo.AlturaDoChao(x, z), z), coleta) is not null) total++;
            _aviso.Text = total == 0 ? $"Nada para {verbo} aqui" : $"Marcadas para {verbo}: {total}";
            if (total == 0) return;
        }
        else if (_ferramenta == Ferramenta.Aplainar)
        {
            var (cavados, postos) = colonia.PedirAplainar(colonia.PlanejarAplainar(ParaCelula(_inicio ?? _fim), ParaCelula(_fim)));
            _aviso.Text = cavados + postos == 0 ? "Aí o chão já está na altura" : $"Aplainar: {cavados} bloco(s) a cavar, {postos} de pedra a pôr";
            if (cavados + postos == 0) return;
        }
        else if (_ferramenta == Ferramenta.Reparar)
        {
            var total = colonia.PedirReparos(ParaCelula(menor), ParaCelula(maior));
            _aviso.Text = total == 0 ? "Nada danificado aqui" : $"A consertar: {total}";
            if (total == 0) return;
        }
        else if (_ferramenta == Ferramenta.Limpar)
        {
            var (total, semLugar) = colonia.PedirLimpeza(ParaCelula(menor), ParaCelula(maior), _limpar);
            _aviso.Text = total == 0 ? "Nada solto no chão aqui"
                : semLugar == 0 ? $"Montes a recolher: {total}"
                : $"Montes a recolher: {total}. Sem armazém que os receba: {semLugar}, que esperam marcados";
            if (total == 0) return;
        }
        else if (_ferramenta == Ferramenta.Criar)
        {
            if (_criar == CriarGelmo) colonia.CriarGelmoNaHora(ParaCelula(_fim));
            else if (Colonia.Soldados.ContainsKey(_criar)) colonia.CriarSoldadoNaHora(_criar, ParaCelula(_fim));
            else if (colonia.CriarInimigo(_criar, ParaCelula(_fim)) is null)
            {
                _aviso.Text = "Aqui não cabe um inimigo";
                return;
            }
        }
        else if (_ferramenta == Ferramenta.Urgente)
        {
            if (MarcarUrgentes(colonia, menor, maior) == 0) return;
        }
        else if (_ferramenta == Ferramenta.Setor)
        {
            var total = 0;
            if (_setorQueRecebe is { } setor)
            {
                var (tarefas, postos) = MarcadosEm(colonia, menor, maior);
                total = tarefas.Count(t => colonia.Mudar(t, setor)) + postos.Count(p => colonia.Mudar(p, setor));
            }
            _setores.Atualizar();
            _aviso.Text = total == 0 ? "Nada deste serviço marcado aqui" : $"Agora em {_setorQueRecebe!.Nome}: {total}";
            if (total == 0) return;
        }
        else if (_ferramenta == Ferramenta.Plantar)
        {
            var total = 0;
            for (var z = menor.Z; z <= maior.Z; z++)
            for (var x = menor.X; x <= maior.X; x++)
            {
                var y = _mundo.AlturaDoChao(x, z);
                if (colonia.PedirPlantio(new Celula(x, y, z), y >= AlturaDosPinheiros ? "base:pinheiro" : "base:carvalho") is not null) total++;
            }
            _aviso.Text = total == 0 ? "Aqui não dá para plantar: precisa de grama ou terra, longe de outras árvores" : $"Árvores a plantar: {total}";
            if (total == 0) return;
        }
        else if (_ferramenta == Ferramenta.Semear)
        {
            var total = 0;
            for (var z = menor.Z; z <= maior.Z; z++)
            for (var x = menor.X; x <= maior.X; x++)
                if (colonia.PedirPlantio(new Celula(x, _mundo.AlturaDoChao(x, z), z), _especie) is not null) total++;
            _aviso.Text = total == 0 ? "Aqui não dá. " + DescreverPlantio() : $"A plantar, {_catalogos.Plantas[_especie].Nome}: {total}";
            if (total == 0) return;
        }
        else if (_ferramenta == Ferramenta.Cavar && _altura == 0 && !(_naLateral && _inicio == _fim) && !Corte.Ligado)
        {
            var total = colonia.PedirMinerar(new(menor.X, _inicio!.Value.Y, menor.Z), new(maior.X, _inicio.Value.Y, maior.Z));
            _aviso.Text = total == 0 ? "Nenhum minério nem pedra à mostra aqui. R cava o chão também" : $"Marcados para minerar: {total}";
            if (total == 0) return;
        }
        else if (_ferramenta == Ferramenta.Cavar)
        {
            for (var z = menor.Z; z <= maior.Z; z++)
            for (var x = menor.X; x <= maior.X; x++)
                // No chão, pega também o que está um pouco acima: terreno em degraus e rochas soltas.
                // Na lateral de um muro, só os blocos apontados. Na visão por camadas também: o que está acima não se vê.
                for (var y = maior.Y + (_naLateral || Corte.Ligado ? 0 : 3); y >= menor.Y; y--)
                {
                    colonia.PedirCavar(new Celula(x, y, z));
                    colonia.PedirColeta(new Celula(x, y, z), "minerar");
                    if (colonia.TocoEm(new Celula(x, y, z))) colonia.PedirColeta(new Celula(x, y, z), "cortar");
                }
        }
        else foreach (var c in DoMuro(menor, maior).ToList()) colonia.PedirConstruir(c);
        Confirmar(new Vector3((menor.X + maior.X + 1) / 2f, _inicio!.Value.Y, (menor.Z + maior.Z + 1) / 2f));
        if (_ferramenta == Ferramenta.Cortar) _sons.MarcarCorte();
    }

    /// <summary>Tudo o que está marcado na área, em qualquer altura.</summary>
    private static (List<Tarefa> Tarefas, List<Posto> Postos) MarcadosEm(Colonia colonia, Vector3I menor, Vector3I maior)
    {
        var tarefas = colonia.Tarefas.Where(t => t.Dono is null && !t.Automatica &&
            t.Destino.X >= menor.X && t.Destino.X <= maior.X && t.Destino.Z >= menor.Z && t.Destino.Z <= maior.Z).ToList();
        var postos = colonia.Postos.Where(p => p.Trecho is { } trecho ? trecho.Any(c => c.X >= menor.X && c.X <= maior.X && c.Z >= menor.Z && c.Z <= maior.Z) : p.Principal is null && p.Canto.X <= maior.X && p.Canto.X + p.Largura > menor.X &&
            p.Canto.Z <= maior.Z && p.Canto.Z + p.Profundidade > menor.Z).ToList();
        return (tarefas, postos);
    }

    /// <summary>Dá prioridade muito alta a tudo o que está na área; se já estava, volta à do setor.</summary>
    private int MarcarUrgentes(Colonia colonia, Vector3I menor, Vector3I maior)
    {
        var (tarefas, postos) = MarcadosEm(colonia, menor, maior);
        var total = tarefas.Count + postos.Count;
        var urgente = tarefas.Exists(t => !t.Urgente) || postos.Exists(p => !p.Urgente);
        foreach (var t in tarefas) colonia.DefinirUrgencia(t, urgente);
        foreach (var p in postos) colonia.DefinirUrgencia(p, urgente);
        _aviso.Text = total == 0 ? "Nada marcado aqui" : urgente ? $"Prioridade muito alta: {total}" : $"De volta à prioridade do setor: {total}";
        return total;
    }

    private void Confirmar(Vector3 ponto)
    {
        if (_ferramenta != Ferramenta.Cortar) _sons.Confirmar();
        _marcador.Position = ponto + Vector3.Up * 0.06f;
        _marcador.Scale = Vector3.One * 1.4f;
        _marcador.Visible = true;
        _animacao?.Kill();
        _animacao = CreateTween().SetIgnoreTimeScale();
        _animacao.TweenProperty(_marcador, "scale", Vector3.One * 0.5f, 0.6f).SetTrans(Tween.TransitionType.Cubic);
        _animacao.TweenCallback(Callable.From(() => _marcador.Visible = false));
    }

    private void AtualizarProblemas(Colonia colonia)
    {
        _problemas.Clear();
        foreach (var tarefa in colonia.Tarefas)
            // Esperar a vez da camada faz parte da obra; não é problema para o jogador resolver.
            if (tarefa.Motivo is not (Motivo.Nenhum or Motivo.AguardaCamada or Motivo.Pausada))
                Juntar(Descrever(tarefa), tarefa.Local);
        foreach (var gelmo in colonia.Gelmos)
            if (gelmo.MotivoDaFome != Motivo.Nenhum) Juntar($"Comer: {gelmo.MotivoDaFome.Texto()}", gelmo.Celula);
        if (colonia.TrabalhoSemNinguem) Juntar("Há trabalho parado: todos estão equipados e só lutam (F3 tira)", colonia.Gelmos[0].Celula);
        foreach (var posto in colonia.Postos)
            if (posto is { Pronto: true, PorFila: true } && posto.Encomendas.Count > 0)
            {
                if (posto.Impedimento != Motivo.Nenhum) Juntar($"{posto.Tipo.Nome}: {posto.Impedimento.Texto()}", posto.Canto);
                else if (posto.Falta is { } falta) Juntar($"{posto.Tipo.Nome}: falta {_itens[falta.Tipo].Nome} ({falta.Quantidade})", posto.Canto);
            }

        foreach (var posto in colonia.Postos)
            if (posto.Carrinho is { Motivo: not Motivo.Nenhum and var parado }) Juntar($"{posto.Tipo.Nome}: {parado.Texto()}", posto.Canto);

        void Juntar(string texto, Celula lugar)
        {
            var igual = _problemas.FindIndex(p => p.Texto == texto);
            if (igual >= 0) _problemas[igual] = _problemas[igual] with { Total = _problemas[igual].Total + 1 };
            else if (_problemas.Count < MaximoDeProblemas) _problemas.Add((texto, lugar, 1));
        }
    }

    private string Descrever(Tarefa tarefa)
    {
        var item = tarefa.Item is null ? "" : " " + _itens[tarefa.Item.Tipo].Nome;
        var acao = tarefa.Tipo switch { TipoTarefa.Ir => "ir", TipoTarefa.Pegar => "pegar", TipoTarefa.Vestir => "vestir", TipoTarefa.Tirar => "tirar equipamento", TipoTarefa.Largar => "largar", TipoTarefa.Cavar => "cavar",
            TipoTarefa.Coletar or TipoTarefa.Produzir or TipoTarefa.Plantar or TipoTarefa.ColherMel or TipoTarefa.Empurrar => tarefa.Descricao, TipoTarefa.Construir => tarefa.Descricao is { } forma ? $"construir {forma}" : "construir", _ => "levar" };
        return $"{tarefa.Dono?.Nome ?? "Colônia"}, {acao}{item}: {tarefa.Motivo.Texto()}";
    }
}
