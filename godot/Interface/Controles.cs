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
    private enum Ferramenta { Nenhuma, Cavar, Construir, Peca, Posto, Cortar, Colher, Batata, Plantar, PlantarBatata, Ponte, Urgente, Desmarcar }

    private const int AlturaMaxima = 12;
    private const int LadoMaximo = 40;
    private const float Alcance = 500f;
    private const int MaximoDeProblemas = 6;
    private const string Ajuda =
        "Clique: selecionar Gelmo ou item (Shift soma)     1 a 9: escolher Gelmo     T: todos     Esc: soltar\n" +
        "Botão direito: ir, pegar ou vestir equipamento     Ctrl + direito: largar     X: cancelar ordens\n" +
        "Item selecionado + direito no chão: pedir que alguém leve\n" +
        "Clique numa bancada: ver receita, opções e fila     Clique numa porta: trancar ou abrir\n\n" +
        "Barra de baixo: as teclas estão nos botões. Tocar de novo a mesma tecla passa para o tipo seguinte\n" +
        "Com a ferramenta na mão: arraste com o esquerdo     R gira ou sobe     F desce     Direito ou Esc guarda\n\n" +
        "Espaço: pausar e continuar     WASD e Q/E: câmera     Roda: aproximar\n" +
        "F3: tirar equipamento dos Gelmos selecionados\n" +
        "F5: salvar     F6: carregar ou apagar     Automático ao amanhecer (3 últimos)     F4: volume do som\n" +
        "F9 (teste): chamar um Oco. Botão direito nele: atacar     F10 (teste): próximo entardecer\n\n" +
        "F1: fechar esta ajuda";

    // Dali para cima o mapa é de pinheiros; no vale, de carvalhos.
    private const int AlturaDosPinheiros = 12;

    private readonly List<(string Texto, Celula Lugar, int Total)> _problemas = [];

    private Mundo _mundo = null!;
    private Colonia? _colonia;
    private Catalogos _catalogos = null!;
    private CatalogoItens _itens = null!;
    private static readonly string[] Guardas = ["base:estrado", "base:armazem", "base:deposito_madeira", "base:estrado_barras", "base:caixa_flechas"];
    private static readonly string[] Portas = ["base:porta_madeira", "base:porta_ferragens", "base:portao_reforcado"];

    private TipoPosto _posto = null!;
    private bool _girado;

    // Formatos de bloco além do cubo, na ordem do catálogo.
    private readonly List<TipoForma> _formas = [];
    private TipoForma _forma = null!;
    private int _rot;
    private bool _espelho;
    private Vector2 _cursor;
    private readonly MultiMeshInstance3D _previaDasPecas = CriarPrevia();
    private readonly MultiMeshInstance3D _previaDaBase = CriarPrevia();
    private readonly StandardMaterial3D _pecaBoa = VisualPecas.Material(new Color(0.55f, 1f, 0.6f, 0.65f));
    private readonly StandardMaterial3D _pecaRuim = VisualPecas.Material(new Color(1f, 0.3f, 0.25f, 0.65f));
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
    private MeshInstance3D _previa = null!;
    private MeshInstance3D _previaDaPonte = null!;
    private (Celula, Celula)? _pontasDaPrevia;
    private const string BatataPlantada = "base:batateira_plantada";

    private readonly ShaderMaterial _corNormal = VisualColonia.MaterialDeObra(new Color(1f, 0.88f, 0.25f, 0.42f));
    private readonly ShaderMaterial _corBoa = VisualColonia.MaterialDeObra(new Color(0.25f, 1f, 0.4f, 0.45f));
    private readonly ShaderMaterial _corRuim = VisualColonia.MaterialDeObra(new Color(1f, 0.22f, 0.18f, 0.5f));
    private Label _aviso = null!;
    private readonly JanelaBancada _janela = new() { Name = "Bancada" };
    private readonly PainelTopo _topo = new() { Name = "Topo" };
    private readonly BarraDeOrdens _barra = new() { Name = "Ordens" };
    private readonly MeshInstance3D _cantos = new() { Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private Posto? _postoMarcado;
    private Principal _jogo = null!;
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

        _previa = new MeshInstance3D { Mesh = new BoxMesh(), Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_previa);
        _previaDaPonte = new MeshInstance3D { Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_previaDaPonte);
        foreach (var forma in catalogos.Formas.Todas.Values)
            if (!forma.Cubo) _formas.Add(forma);
        AddChild(_previaDasPecas);
        AddChild(_previaDaBase);
        _previaDaBase.Multimesh.Mesh = new BoxMesh { Size = Vector3.One * 0.98f };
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
        _aviso.AddThemeFontSizeOverride("font_size", 20);
        _aviso.AddThemeColorOverride("font_outline_color", Colors.Black);
        _aviso.AddThemeConstantOverride("outline_size", 8);
        interfaceDoJogo.AddChild(_aviso);
        _motivo.AddThemeFontSizeOverride("font_size", 22);
        _motivo.AddThemeColorOverride("font_color", new Color(1f, 0.55f, 0.5f));
        _motivo.AddThemeColorOverride("font_outline_color", Colors.Black);
        _motivo.AddThemeConstantOverride("outline_size", 8);
        interfaceDoJogo.AddChild(_motivo);

        // Entre os itens guardados e o relógio, abaixo do aviso de invasão.
        (_aviso.Position, _aviso.Size, _aviso.AutowrapMode) = (new Vector2(890, 84), new Vector2(700, 30), TextServer.AutowrapMode.WordSmart);

        var estoque = new Estoque(colonia);
        interfaceDoJogo.AddChild(_topo);
        _topo.Iniciar(jogo, colonia, _itens, estoque, camera.Focar, sons, () => _ajuda.Visible = !_ajuda.Visible);
        interfaceDoJogo.AddChild(_barra);
        _barra.Iniciar(catalogos, this, estoque);
        interfaceDoJogo.AddChild(_janela);
        _janela.Iniciar(colonia, _itens, camera.Focar);
        interfaceDoJogo.MoveChild(_ajuda, -1);
        _cantos.MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Estilo.Laranja };
        AddChild(_cantos);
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
        if (_postoMarcado != _janela.Atual) MarcarPosto(_janela.Atual);
        _espera -= Relogio.Real;
        if (_colonia is null || _espera > 0) return;
        _espera = 0.25;
        AtualizarProblemas(_colonia);
        _topo.MostrarDiario(_problemas);
        Destacar(_colonia);
    }

    private void Destacar(Colonia colonia)
    {
        var total = 0;
        if (_ferramenta == Ferramenta.Batata)
        {
            var ponta = Basis.FromEuler(new Vector3(Mathf.Pi, 0, 0));
            foreach (var c in colonia.ProntasPara("alimento"))
            {
                if (total == _destaques.InstanceCount) break;
                _destaques.SetInstanceTransform(total++, new Transform3D(ponta, VisualColonia.ParaGodot(c.Centro) + Vector3.Up * 1.8f));
            }
        }
        _destaques.VisibleInstanceCount = total;
    }

    public override void _UnhandledInput(InputEvent evento)
    {
        if (_colonia is null) return;
        if (_ferramenta != Ferramenta.Nenhuma && Desenhar(_colonia, evento)) return;
        switch (evento)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } clique:
                Selecionar(_colonia, clique);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } clique:
                Mandar(_colonia, clique);
                break;
            case InputEventKey { Pressed: true, Echo: false } tecla:
                Teclar(_colonia, tecla);
                break;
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
            case Key.C:
                Empunhar(Ferramenta.Cavar, 1);
                break;
            case Key.B:
                // Cada toque passa para a forma seguinte; depois da última, guarda a ferramenta.
                // A pedra de 2, primeira da lista, é a principal: vem antes do cubo.
                var proxima = _ferramenta switch
                {
                    Ferramenta.Construir => 1,
                    Ferramenta.Peca when _forma == _formas[0] => -1,
                    Ferramenta.Peca => _formas.IndexOf(_forma) + 1,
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
                AlternarPosto(Guardas);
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
            case Key.F9:
                _aviso.Text = colonia.ChamarOco() is null ? "Nenhum Oco achou por onde entrar" : "";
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
                _ajuda.Visible = !_ajuda.Visible;
                break;
            case Key.U:
                Empunhar(Ferramenta.Urgente, AlturaMaxima);
                break;
            case Key.H:
                // De novo passa para as batatas; mais uma vez guarda a ferramenta.
                Empunhar(_ferramenta is Ferramenta.Plantar or Ferramenta.PlantarBatata ? Ferramenta.PlantarBatata : Ferramenta.Plantar, 1);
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
            case Key.Z:
                Empunhar(Ferramenta.Desmarcar, AlturaMaxima);
                break;
            case Key.R when _ferramenta == Ferramenta.Posto:
                _girado = !_girado;
                MudarAltura(0);
                break;
            case Key.R when _ferramenta == Ferramenta.Peca:
                if (_forma.Rotaciona) _rot = (_rot + 1) % 4;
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
            case Key.Escape when _janela.Visible || _barra.Aberta || _ajuda.Visible:
                _ajuda.Visible = false;
                _janela.Fechar();
                _barra.Fechar();
                break;
            case Key.Escape:
                _visual.ItemSelecionado = null;
                _visual.Selecionados.Clear();
                break;
            case Key.X:
                foreach (var gelmo in _visual.Selecionados) colonia.CancelarOrdens(gelmo);
                break;
        }
    }

    private void Selecionar(Colonia colonia, InputEventMouseButton clique)
    {
        var (gelmo, item, _) = Apontar(colonia, clique.Position);
        var posto = PostoSobOCursor(colonia, clique.Position);
        // Quem está atrás de uma porta não rouba o clique dela.
        var portaNaFrente = posto?.Tipo.Porta is not null && gelmo is not null &&
            Ocupa(posto).GetCenter().DistanceTo(_camera.GlobalPosition) < VisualColonia.ParaGodot(gelmo.Posicao).DistanceTo(_camera.GlobalPosition);
        // Quem trabalha fica colado na bancada: ali só vale o clique bem em cima dele.
        var naBancada = posto is not null && gelmo is not null && JanelaBancada.Serve(posto) && !EmCima(gelmo, clique.Position);
        if (gelmo is not null && !portaNaFrente && !naBancada)
        {
            Escolher(gelmo, clique.ShiftPressed);
            return;
        }

        if (!clique.ShiftPressed) _visual.Selecionados.Clear();
        _visual.ItemSelecionado = item;
        if (posto is null)
        {
            _janela.Fechar();
            return;
        }
        if (posto.Tipo.Porta is not null)
        {
            colonia.Trancar(posto, !posto.Trancada);
            _aviso.Text = $"{posto.Tipo.Nome}: {(posto.Trancada ? "trancada, ninguém passa" : "destrancada")}";
            _sons.Confirmar();
        }
        else if (JanelaBancada.Serve(posto))
        {
            _barra.Fechar();
            _janela.Mostrar(posto);
        }
        else _janela.Fechar();
    }

    private bool EmCima(Gelmo gelmo, Vector2 tela)
    {
        var ate = VisualColonia.ParaGodot(gelmo.Posicao) + Vector3.Up * 0.75f - _camera.ProjectRayOrigin(tela);
        var direcao = _camera.ProjectRayNormal(tela);
        return (ate - direcao * ate.Dot(direcao)).Length() < 0.4f;
    }

    /// <summary>Espaço que o posto ocupa. A porta pronta é só o vão, sem os lados que serviram à obra.</summary>
    private static Aabb Ocupa(Posto posto)
    {
        var canto = new Vector3(posto.Canto.X, posto.Canto.Y, posto.Canto.Z);
        var tamanho = new Vector3(posto.Largura, posto.Tipo.Porta?.Altura ?? 1.2f, posto.Profundidade);
        if (posto is { Pronto: true, Tipo.Porta: not null })
        {
            var eixo = posto.Girado ? Vector3.Right : Vector3.Back;
            (canto, tamanho) = (canto + eixo, tamanho - eixo * 2f);
        }
        return new Aabb(canto, tamanho);
    }

    private Posto? PostoSobOCursor(Colonia colonia, Vector2 tela)
    {
        var (origem, direcao) = (_camera.ProjectRayOrigin(tela), _camera.ProjectRayNormal(tela));
        Posto? melhor = null;
        var menor = Alcance;
        foreach (var posto in colonia.Postos)
        {
            var caixa = Ocupa(posto);
            var distancia = origem.DistanceTo(caixa.GetCenter());
            if (distancia >= menor || !caixa.IntersectsSegment(origem, origem + direcao * Alcance)) continue;
            (melhor, menor) = (posto, distancia);
        }
        return melhor;
    }

    private void Escolher(Gelmo gelmo, bool somar)
    {
        _visual.ItemSelecionado = null;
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
        if (!clique.CtrlPressed && item is not null && _itens[item.Tipo].Equipamento is not null && _visual.Selecionados.Count > 0)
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
            return;
        }
        else if (clique.CtrlPressed)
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
        var impacto = Raio.Lancar(_mundo, new(origem.X, origem.Y, origem.Z), new(direcao.X, direcao.Y, direcao.Z), Alcance);
        var limite = (impacto?.Distancia ?? Alcance) + 1f;

        var gelmo = MaisPertoDoRaio(colonia.Gelmos, m => VisualColonia.ParaGodot(m.Posicao) + Vector3.Up * 0.75f, 0.75f);
        var item = MaisPertoDoRaio(colonia.Itens.Where(i => i.Carregador is null && i.VestidoPor is null && i.Quantidade > 0), i => VisualColonia.ParaGodot(i.Celula.Centro) + Vector3.Up * 0.2f, 0.5f);

        Celula? celula = null;
        if (impacto is { } b)
        {
            var c = new Celula(b.X + b.NormalX, b.Y + b.NormalY, b.Z + b.NormalZ);
            // Clicou na lateral de um bloco: desce até o chão em frente.
            while (c.Y > 0 && _mundo.Obter(c.X, c.Y - 1, c.Z) == CatalogoBlocos.Ar) c = c with { Y = c.Y - 1 };
            celula = c;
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
        var trocar = _ferramenta == Ferramenta.Posto && _posto.Id != id;
        _posto = _catalogos.Postos[id];
        if (trocar) MudarAltura(0);
        else Empunhar(Ferramenta.Posto, 1);
    }

    private string DescreverPosto()
    {
        var custo = string.Join(" e ", (_posto.Custo ?? []).Select(c => $"{c.Value} {_itens[c.Key].Nome}"));
        return $"{char.ToUpper(_posto.Nome[0])}{_posto.Nome[1..]}: clique num lugar plano" + (_posto.Porta is null ? "" : ", R gira") + (_posto.Perto is { } perto ? $" a até {perto.Distancia} blocos de: {_catalogos.Postos[perto.Posto].Nome}" : "") + (custo == "" ? "" : $" (custa {custo})");
    }

    private void Empunhar(Ferramenta ferramenta, int altura)
    {
        _ferramenta = _ferramenta == ferramenta ? Ferramenta.Nenhuma : ferramenta;
        (_altura, _inicio, _previa.Visible) = (altura, null, false);
        MudarAltura(0);
    }

    private static MultiMeshInstance3D CriarPrevia() => new()
    {
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Visible = false,
    };

    private PlanoDePecas Plano(Colonia colonia) => colonia.Planejar(_forma.Id, ParaCelula(_inicio ?? _fim), ParaCelula(_fim), _rot, _espelho);

    private string DescreverPeca() =>
        $"{_forma.Nome}: " + (_forma.Escada is null ? "arraste para fazer uma fileira" : "arraste no sentido da subida para um lance; de lado, para alargar") +
        (_forma.Rotaciona ? ", R gira" : "") + (_forma.Espelha ? ", T espelha" : "") + $" ({_forma.Custo} {(_forma.Custo == 1 ? "bloco" : "blocos")} cada)";

    private void MostrarPreviaDasPecas(Colonia colonia)
    {
        var plano = Plano(colonia);
        _previaDasPecas.Multimesh.Mesh = VisualPecas.Modelo(_catalogos.Blocos, _forma, _espelho);
        Preencher(_previaDasPecas, plano.Pecas.Count, i => VisualPecas.Lugar(plano.Pecas[i], 1.01f));
        Preencher(_previaDaBase, plano.Base.Count, i => new Transform3D(Basis.Identity, VisualColonia.ParaGodot(plano.Base[i].Centro) + Vector3.Up * 0.5f));
        var cabe = plano.Motivo == Motivo.Nenhum;
        _previaDasPecas.MaterialOverride = cabe ? _pecaBoa : _pecaRuim;
        _previaDaBase.MaterialOverride = cabe ? _corNormal : _corRuim;
        _motivo.Visible = !cabe;
        if (cabe) return;
        _motivo.Text = plano.Motivo.Texto();
        _motivo.Position = _cursor + new Vector2(24, 8);

        static void Preencher(MultiMeshInstance3D previa, int total, Func<int, Transform3D> lugar)
        {
            var lote = previa.Multimesh;
            if (lote.InstanceCount < total) lote.InstanceCount = total * 2;
            for (var i = 0; i < total; i++) lote.SetInstanceTransform(i, lugar(i));
            lote.VisibleInstanceCount = total;
            previa.Visible = total > 0;
        }
    }

    private void MudarAltura(int passo)
    {
        _altura = Mathf.Clamp(_altura + passo, 1, AlturaMaxima);
        _aviso.Text = _ferramenta switch
        {
            Ferramenta.Cavar => $"Cavar: {_altura} de profundidade",
            Ferramenta.Construir => $"Muro: {_altura} de altura",
            Ferramenta.Peca => DescreverPeca(),
            Ferramenta.Posto => DescreverPosto(),
            Ferramenta.Cortar => "Cortar árvores",
            Ferramenta.Plantar => "Plantar árvores: carvalho no vale, pinheiro no alto",
            Ferramenta.PlantarBatata => "Plantar batata-geodo: terra livre a até 6 blocos da água, 1 batata por pé",
            Ferramenta.Ponte => "Ponte: escolha o primeiro ponto",
            Ferramenta.Batata => "Colher batata-geodo: os pés ficam perto da água",
            Ferramenta.Colher => "Colher fibra de capim e arbustos",
            Ferramenta.Urgente => "Urgente: passe sobre obras ou postos",
            Ferramenta.Desmarcar => "Desmarcar obras, ou desmontar o posto ou a ponte clicada",
            _ => "",
        };
        Ordem = _ferramenta switch
        {
            Ferramenta.Nenhuma => "", Ferramenta.Construir => "forma:base:inteiro", Ferramenta.Peca => "forma:" + _forma.Id, Ferramenta.Posto => "posto:" + _posto.Id,
            Ferramenta.PlantarBatata => "plantar_batata", Ferramenta.Desmarcar => "desmontar", _ => _ferramenta.ToString().ToLowerInvariant(),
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
            var ferramenta = ordem switch { "plantar_batata" => Ferramenta.PlantarBatata, "desmontar" => Ferramenta.Desmarcar, _ => Enum.Parse<Ferramenta>(ordem, true) };
            Empunhar(ferramenta, ferramenta is Ferramenta.Urgente or Ferramenta.Desmarcar ? AlturaMaxima : 1);
        }
    }

    public void FecharJanela() => _janela.Fechar();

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
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
                Empunhar(Ferramenta.Nenhuma, 1);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } clique:
                if (Mirar(colonia, clique.Position) is var (c, lateral))
                {
                    _fim = c;
                    // Na ponte, o segundo clique marca a outra ponta em vez de recomeçar.
                    if (clique.Pressed && (_ferramenta != Ferramenta.Ponte || _inicio is null)) (_inicio, _naLateral) = (_fim, lateral);
                }
                MostrarPrevia();
                if (!clique.Pressed && _ferramenta == Ferramenta.Ponte)
                {
                    if (_inicio is { } ponta && ponta != _fim) LigarPonte(colonia, ParaCelula(ponta), ParaCelula(_fim));
                    return true;
                }
                if (!clique.Pressed && _ferramenta == Ferramenta.Desmarcar && _inicio == _fim &&
                    VisualPontes.NaTela(colonia, _camera, clique.Position) is { } ponte)
                {
                    colonia.RemoverPonte(ponte);
                    Confirmar(VisualColonia.ParaGodot(ponte.A.Centro));
                    _inicio = null;
                    return true;
                }
                if (!clique.Pressed && _inicio is not null)
                {
                    Aplicar(colonia);
                    _inicio = null;
                    _previa.Visible = _previaDasPecas.Visible = _previaDaBase.Visible = _motivo.Visible = false;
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

    private void MostrarPreviaDaPonte(Colonia colonia)
    {
        Celula a = ParaCelula(_inicio!.Value), b = ParaCelula(_fim);
        if (_pontasDaPrevia == (a, b)) return;
        _pontasDaPrevia = (a, b);
        var problema = colonia.ConferirPonte(a, b);
        _previaDaPonte.Visible = problema is not (ProblemaDePonte.CurtaDemais or ProblemaDePonte.LongaDemais);
        if (_previaDaPonte.Visible) VisualPontes.Encaixar(_previaDaPonte, a, b);
        _previaDaPonte.MaterialOverride = problema == ProblemaDePonte.Nenhum ? _corBoa : _corRuim;
        _aviso.Text = problema == ProblemaDePonte.Nenhum
            ? $"Ponte: {Colonia.Comprimento(a, b):0} blocos, custa {Colonia.CordasPara(a, b)} corda(s)"
            : "Ponte: " + Explicar(problema);
    }

    /// <summary>Onde a ferramenta age. A de cavar pega o próprio bloco apontado, também pela lateral.</summary>
    private (Vector3I Celula, bool Lateral)? Mirar(Colonia colonia, Vector2 tela)
    {
        if (_ferramenta != Ferramenta.Cavar)
            return Apontar(colonia, tela).Celula is { } c ? (new Vector3I(c.X, c.Y, c.Z), false) : null;

        var origem = _camera.ProjectRayOrigin(tela);
        var direcao = _camera.ProjectRayNormal(tela);
        return Raio.Lancar(_mundo, new(origem.X, origem.Y, origem.Z), new(direcao.X, direcao.Y, direcao.Z), Alcance) is { } b
            ? (new Vector3I(b.X, b.Y + 1, b.Z), b.NormalY == 0)
            : null;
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
                (menor.Y, maior.Y) = (inicio.Y - _altura, inicio.Y - 1);
                break;
            case Ferramenta.Construir:
                maior.Y = inicio.Y + _altura - 1;
                break;
            case Ferramenta.Posto:
                if (_posto.Porta is null)
                {
                    (menor, maior) = (_fim, _fim + new Vector3I(_posto.Largura - 1, 0, _posto.Profundidade - 1));
                    break;
                }
                // Na porta, o vão fica sob o cursor.
                menor = _fim - (_girado ? new Vector3I(1, 0, 0) : new Vector3I(0, 0, 1));
                maior = menor + (_girado ? new Vector3I(_posto.Profundidade - 1, _posto.Porta.Altura - 1, _posto.Largura - 1) : new Vector3I(_posto.Largura - 1, _posto.Porta.Altura - 1, _posto.Profundidade - 1));
                break;
            // Um clique só pega também em volta: acertar o pé de uma árvore é difícil.
            case Ferramenta.Cortar or Ferramenta.Colher or Ferramenta.Batata when inicio.X == fim.X && inicio.Z == fim.Z:
                (menor, maior) = (menor - new Vector3I(1, 0, 1), maior + new Vector3I(1, 0, 1));
                break;
            case Ferramenta.Desmarcar or Ferramenta.Urgente:
                (menor.Y, maior.Y) = (inicio.Y - _altura, inicio.Y + _altura);
                break;
        }
        return (menor, maior);
    }

    private void MostrarPrevia()
    {
        _previa.Visible = _ferramenta != Ferramenta.Nenhuma && _fim != Vector3I.Zero;
        _previaDasPecas.Visible = _previaDaBase.Visible = _motivo.Visible = false;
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
        var tamanho = (Vector3)(maior - menor + Vector3I.One);
        _previa.Position = (Vector3)menor + tamanho / 2f;
        ((BoxMesh)_previa.Mesh).Size = tamanho + Vector3.One * 0.08f;
        if (_ferramenta == Ferramenta.Posto && _colonia?.LongeDe(_posto.Id, ParaCelula(menor)) is not null)
        {
            _previa.MaterialOverride = _corRuim;
            return;
        }
        _previa.MaterialOverride = _ferramenta != Ferramenta.PlantarBatata || _colonia is null ? _corNormal : Cultivaveis(_colonia, menor, maior).Any() ? _corBoa : _corRuim;
    }

    private IEnumerable<Celula> Cultivaveis(Colonia colonia, Vector3I menor, Vector3I maior)
    {
        for (var z = menor.Z; z <= maior.Z; z++)
        for (var x = menor.X; x <= maior.X; x++)
        {
            var c = new Celula(x, _mundo.AlturaDoChao(x, z), z);
            if (colonia.PodeCultivar(c, BatataPlantada)) yield return c;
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
            _aviso.Text = $"{_forma.Nome}: {plano.Pecas.Count} marcada(s), {blocos} bloco(s) no total";
        }
        else if (_ferramenta == Ferramenta.Posto)
        {
            if (colonia.CriarPosto(_posto.Id, new Celula(menor.X, menor.Y, menor.Z), _girado) is null)
            {
                _aviso.Text = colonia.LongeDe(_posto.Id, ParaCelula(menor)) is { } perto
                    ? $"Longe demais: precisa ficar a até {perto.Distancia} blocos de: {_catalogos.Postos[perto.Posto].Nome}"
                    : _posto.Porta is { } porta
                    ? $"Aqui não cabe: a porta precisa de {_posto.Largura}x{porta.Altura} livre e de chão plano na frente e atrás"
                    : $"Aqui não cabe: precisa de {_posto.Largura}x{_posto.Profundidade} plano e livre";
                return;
            }
        }
        else if (_ferramenta is Ferramenta.Cortar or Ferramenta.Colher or Ferramenta.Batata)
        {
            var (coleta, verbo) = _ferramenta switch { Ferramenta.Cortar => ("cortar", "cortar"), Ferramenta.Batata => ("alimento", "colher"), _ => ("colher", "colher") };
            var total = 0;
            for (var z = menor.Z; z <= maior.Z; z++)
            for (var x = menor.X; x <= maior.X; x++)
                if (colonia.PedirColeta(new Celula(x, _mundo.AlturaDoChao(x, z), z), coleta) is not null) total++;
            _aviso.Text = total == 0 ? $"Nada para {verbo} aqui" : $"Marcadas para {verbo}: {total}";
            if (total == 0) return;
        }
        else if (_ferramenta == Ferramenta.Urgente)
        {
            if (MarcarUrgentes(colonia, menor, maior) == 0) return;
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
        else if (_ferramenta == Ferramenta.PlantarBatata)
        {
            var total = Cultivaveis(colonia, menor, maior).Count(c => colonia.PedirPlantio(c, BatataPlantada) is not null);
            _aviso.Text = total == 0 ? "Aqui não dá: a batata-geodo precisa de terra livre a até 6 blocos da água" : $"Batatas a plantar: {total}";
            if (total == 0) return;
        }
        else if (_ferramenta == Ferramenta.Desmarcar)
        {
            // Só com um clique, para uma área grande não levar os postos junto sem querer.
            if (menor.X == maior.X && menor.Z == maior.Z)
                foreach (var posto in colonia.Postos.Where(p => Ocupa(p).HasPoint(new Vector3(menor.X + 0.5f, p.Canto.Y + 0.5f, menor.Z + 0.5f))).ToList())
                {
                    if (posto.Tipo.Fixo) _aviso.Text = $"Isto não pode ser desmontado: {posto.Tipo.Nome}";
                    colonia.RemoverPosto(posto);
                }
            foreach (var t in colonia.Tarefas.Where(t => t.Dono is null && !t.Automatica && Dentro(t.Destino)).ToList()) colonia.Cancelar(t);
        }
        else
        {
            for (var z = menor.Z; z <= maior.Z; z++)
            for (var x = menor.X; x <= maior.X; x++)
            {
                if (_ferramenta == Ferramenta.Cavar)
                {
                    // No chão, pega também o que está um pouco acima: terreno em degraus e rochas soltas.
                    // Na lateral de um muro, só os blocos apontados.
                    for (var y = maior.Y + (_naLateral ? 0 : 3); y >= menor.Y; y--)
                    {
                        colonia.PedirCavar(new Celula(x, y, z));
                        colonia.PedirColeta(new Celula(x, y, z), "minerar");
                    }
                }
                else
                {
                    // Em terreno irregular, a base do muro desce até encontrar o chão.
                    var baixo = menor.Y;
                    while (baixo > 1 && _mundo.Obter(x, baixo - 1, z) == CatalogoBlocos.Ar) baixo--;
                    for (var y = baixo; y <= maior.Y; y++) colonia.PedirConstruir(new Celula(x, y, z));
                }
            }
        }
        Confirmar(new Vector3((menor.X + maior.X + 1) / 2f, _inicio!.Value.Y, (menor.Z + maior.Z + 1) / 2f));

        bool Dentro(Celula c) => c.X >= menor.X && c.X <= maior.X && c.Y >= menor.Y && c.Y <= maior.Y && c.Z >= menor.Z && c.Z <= maior.Z;
    }

    /// <summary>Marca como urgente tudo o que está na área; se já estava tudo marcado, desmarca.</summary>
    private int MarcarUrgentes(Colonia colonia, Vector3I menor, Vector3I maior)
    {
        var tarefas = colonia.Tarefas.Where(t => t.Dono is null && !t.Automatica &&
            t.Destino.X >= menor.X && t.Destino.X <= maior.X && t.Destino.Z >= menor.Z && t.Destino.Z <= maior.Z).ToList();
        var postos = colonia.Postos.Where(p => p.Principal is null && p.Canto.X <= maior.X && p.Canto.X + p.Largura > menor.X &&
            p.Canto.Z <= maior.Z && p.Canto.Z + p.Profundidade > menor.Z).ToList();
        var total = tarefas.Count + postos.Count;
        var urgente = tarefas.Exists(t => !t.Urgente) || postos.Exists(p => !p.Urgente);
        foreach (var t in tarefas) colonia.DefinirUrgencia(t, urgente);
        foreach (var p in postos) colonia.DefinirUrgencia(p, urgente);
        _aviso.Text = total == 0 ? "Nada marcado aqui" : urgente ? $"Urgente: {total}" : $"Sem urgência: {total}";
        return total;
    }

    private void Confirmar(Vector3 ponto)
    {
        _sons.Confirmar();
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
            if (posto is { Pronto: true, Tipo.SobEncomenda: true } && posto.Encomendas.Count > 0)
            {
                if (posto.Impedimento != Motivo.Nenhum) Juntar($"{posto.Tipo.Nome}: {posto.Impedimento.Texto()}", posto.Canto);
                else if (posto.Falta is { } falta) Juntar($"{posto.Tipo.Nome}: falta {_itens[falta.Tipo].Nome} ({falta.Quantidade})", posto.Canto);
            }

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
            TipoTarefa.Coletar or TipoTarefa.Produzir or TipoTarefa.Plantar => tarefa.Descricao, TipoTarefa.Construir => tarefa.Descricao is { } forma ? $"construir {forma}" : "construir", _ => "levar" };
        return $"{tarefa.Dono?.Nome ?? "Colônia"}, {acao}{item}: {tarefa.Motivo.Texto()}";
    }
}
