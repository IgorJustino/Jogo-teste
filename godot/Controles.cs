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
    private enum Ferramenta { Nenhuma, Cavar, Construir, Estrado, Desmarcar }

    private const int AlturaMaxima = 12;
    private const int LadoMaximo = 40;
    private const float Alcance = 500f;
    private const int MaximoDeProblemas = 6;
    private const string Ajuda =
        "Clique: selecionar Musgo ou item (Shift soma)   1 a 5: escolher Musgo   T: todos   Esc: soltar seleção\n" +
        "Botão direito: ir ou pegar   Ctrl + direito: largar   X: cancelar ordens\n" +
        "Item selecionado + direito no chão: pedir que alguém leve\n" +
        "Obras (arraste com o botão esquerdo):   C: cavar ou minerar rocha   B: muro   P: estrado   Z: desmarcar   R/F: altura";

    private readonly List<(string Texto, Tarefa Primeira, int Total)> _problemas = [];
    private readonly Button[] _botoes = new Button[MaximoDeProblemas];

    private Mundo _mundo = null!;
    private Colonia? _colonia;
    private CatalogoItens _itens = null!;
    private VisualColonia _visual = null!;
    private CameraEstrategia _camera = null!;
    private AudioStreamPlayer _som = null!;
    private MeshInstance3D _marcador = null!;
    private Tween? _animacao;
    private double _espera;

    private Ferramenta _ferramenta;
    private int _altura = 1;
    private Vector3I? _inicio;
    private Vector3I _fim;
    private bool _naLateral;
    private MeshInstance3D _previa = null!;
    private Label _aviso = null!;

    public void Iniciar(Mundo mundo, Colonia colonia, CatalogoItens itens, VisualColonia visual, CameraEstrategia camera)
    {
        (_mundo, _colonia, _itens, _visual, _camera) = (mundo, colonia, itens, visual, camera);

        _som = new AudioStreamPlayer { Stream = CriarBipe(), VolumeDb = -14f };
        AddChild(_som);
        _marcador = VisualColonia.CriarAnel(0.7f, new Color("8fe388"));
        AddChild(_marcador);

        _previa = new MeshInstance3D { Mesh = new BoxMesh(), Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_previa);

        var interfaceDoJogo = GetNode<CanvasLayer>("../Interface");
        var ajuda = new Label { Text = Ajuda, MouseFilter = Control.MouseFilterEnum.Ignore };
        ajuda.AddThemeFontSizeOverride("font_size", 18);
        ajuda.AddThemeColorOverride("font_outline_color", Colors.Black);
        ajuda.AddThemeConstantOverride("outline_size", 6);
        interfaceDoJogo.AddChild(ajuda);
        ajuda.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 16);

        _aviso = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        _aviso.AddThemeFontSizeOverride("font_size", 26);
        _aviso.AddThemeColorOverride("font_outline_color", Colors.Black);
        _aviso.AddThemeConstantOverride("outline_size", 8);
        interfaceDoJogo.AddChild(_aviso);
        _aviso.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide, Control.LayoutPresetMode.Minsize, 16);

        var painel = new VBoxContainer { Name = "Problemas", MouseFilter = Control.MouseFilterEnum.Ignore };
        interfaceDoJogo.AddChild(painel);
        painel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight, Control.LayoutPresetMode.Minsize, 16);
        painel.GrowHorizontal = Control.GrowDirection.Begin;
        for (var i = 0; i < MaximoDeProblemas; i++)
        {
            var indice = i;
            var botao = new Button { Visible = false, FocusMode = Control.FocusModeEnum.None, Alignment = HorizontalAlignment.Left };
            botao.Pressed += () => MostrarProblema(indice);
            painel.AddChild(botao);
            _botoes[i] = botao;
        }
    }

    public override void _Process(double delta)
    {
        _espera -= delta;
        if (_colonia is null || _espera > 0) return;
        _espera = 0.25;
        AtualizarProblemas(_colonia);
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
                if (indice < colonia.Musgos.Count) Escolher(colonia.Musgos[indice], tecla.ShiftPressed);
                break;
            case Key.T:
                _visual.ItemSelecionado = null;
                _visual.Selecionados.UnionWith(colonia.Musgos);
                break;
            case Key.C:
                Empunhar(Ferramenta.Cavar, 1);
                break;
            case Key.B:
                Empunhar(Ferramenta.Construir, 3);
                break;
            case Key.P:
                Empunhar(Ferramenta.Estrado, 1);
                break;
            case Key.Z:
                Empunhar(Ferramenta.Desmarcar, AlturaMaxima);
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
            case Key.Escape:
                _visual.ItemSelecionado = null;
                _visual.Selecionados.Clear();
                break;
            case Key.X:
                foreach (var musgo in _visual.Selecionados) colonia.CancelarOrdens(musgo);
                break;
        }
    }

    private void Selecionar(Colonia colonia, InputEventMouseButton clique)
    {
        var (musgo, item, _) = Apontar(colonia, clique.Position);
        if (musgo is not null)
        {
            Escolher(musgo, clique.ShiftPressed);
            return;
        }

        if (!clique.ShiftPressed) _visual.Selecionados.Clear();
        _visual.ItemSelecionado = item;
    }

    private void Escolher(Musgo musgo, bool somar)
    {
        _visual.ItemSelecionado = null;
        if (!somar) _visual.Selecionados.Clear();
        if (!_visual.Selecionados.Add(musgo)) _visual.Selecionados.Remove(musgo);
    }

    private void Mandar(Colonia colonia, InputEventMouseButton clique)
    {
        var (_, item, celula) = Apontar(colonia, clique.Position);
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
            var perto = _visual.Selecionados.MinBy(m => (m.Item is null ? 0f : 10000f) + Navegacao.Distancia(m.Celula, item.Celula))!;
            colonia.OrdenarPegar(perto, item);
            destino = item.Celula;
        }
        else
        {
            colonia.OrdenarIr(_visual.Selecionados.ToList(), destino);
        }

        Confirmar(VisualColonia.ParaGodot(destino.Centro));
    }

    /// <summary>O que está sob o cursor: o Musgo ou item mais próximo do raio, e o lugar livre no terreno.</summary>
    private (Musgo? Musgo, Item? Item, Celula? Celula) Apontar(Colonia colonia, Vector2 tela)
    {
        var origem = _camera.ProjectRayOrigin(tela);
        var direcao = _camera.ProjectRayNormal(tela);
        var impacto = Raio.Lancar(_mundo, new(origem.X, origem.Y, origem.Z), new(direcao.X, direcao.Y, direcao.Z), Alcance);
        var limite = (impacto?.Distancia ?? Alcance) + 1f;

        var musgo = MaisPertoDoRaio(colonia.Musgos, m => VisualColonia.ParaGodot(m.Posicao) + Vector3.Up * 0.75f, 0.75f);
        var item = MaisPertoDoRaio(colonia.Itens.Where(i => i.Carregador is null), i => VisualColonia.ParaGodot(i.Celula.Centro) + Vector3.Up * 0.2f, 0.5f);

        Celula? celula = null;
        if (impacto is { } b)
        {
            var c = new Celula(b.X + b.NormalX, b.Y + b.NormalY, b.Z + b.NormalZ);
            // Clicou na lateral de um bloco: desce até o chão em frente.
            while (c.Y > 0 && _mundo.Obter(c.X, c.Y - 1, c.Z) == CatalogoBlocos.Ar) c = c with { Y = c.Y - 1 };
            celula = c;
        }
        return (musgo, item, celula);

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

    private void Empunhar(Ferramenta ferramenta, int altura)
    {
        _ferramenta = _ferramenta == ferramenta ? Ferramenta.Nenhuma : ferramenta;
        (_altura, _inicio, _previa.Visible) = (altura, null, false);
        MudarAltura(0);
    }

    private void MudarAltura(int passo)
    {
        _altura = Mathf.Clamp(_altura + passo, 1, AlturaMaxima);
        _aviso.Text = _ferramenta switch
        {
            Ferramenta.Cavar => $"Cavar: {_altura} de profundidade",
            Ferramenta.Construir => $"Muro: {_altura} de altura",
            Ferramenta.Estrado => "Estrado: clique num lugar plano",
            Ferramenta.Desmarcar => "Desmarcar obras",
            _ => "",
        };
        MostrarPrevia();
    }

    /// <summary>Trata o mouse quando há ferramenta na mão. Devolve true se o evento foi usado.</summary>
    private bool Desenhar(Colonia colonia, InputEvent evento)
    {
        switch (evento)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
                Empunhar(Ferramenta.Nenhuma, 1);
                return true;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } clique:
                if (Mirar(colonia, clique.Position) is var (c, lateral))
                {
                    _fim = c;
                    if (clique.Pressed) (_inicio, _naLateral) = (_fim, lateral);
                }
                MostrarPrevia();
                if (!clique.Pressed && _inicio is not null)
                {
                    Aplicar(colonia);
                    _inicio = null;
                    _previa.Visible = false;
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
            case Ferramenta.Estrado:
                (menor, maior) = (_fim, _fim + new Vector3I(1, 0, 1));
                break;
            case Ferramenta.Desmarcar:
                (menor.Y, maior.Y) = (inicio.Y - _altura, inicio.Y + _altura);
                break;
        }
        return (menor, maior);
    }

    private void MostrarPrevia()
    {
        _previa.Visible = _ferramenta != Ferramenta.Nenhuma && _fim != Vector3I.Zero;
        if (!_previa.Visible) return;
        var (menor, maior) = Area();
        var tamanho = (Vector3)(maior - menor + Vector3I.One);
        _previa.Position = (Vector3)menor + tamanho / 2f;
        ((BoxMesh)_previa.Mesh).Size = tamanho + Vector3.One * 0.08f;
        _previa.MaterialOverride ??= VisualColonia.MaterialFantasma(new Color(1f, 1f, 0.7f, 0.35f));
    }

    private void Aplicar(Colonia colonia)
    {
        var (menor, maior) = Area();
        if (_ferramenta == Ferramenta.Estrado)
        {
            if (colonia.CriarEstrado(new Celula(menor.X, menor.Y, menor.Z)) is null)
            {
                _aviso.Text = "Aqui não cabe: o estrado precisa de 2x2 plano e livre";
                return;
            }
        }
        else if (_ferramenta == Ferramenta.Desmarcar)
        {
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
                        colonia.PedirMinerar(new Celula(x, y, z));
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

    private void Confirmar(Vector3 ponto)
    {
        _som.Play();
        _marcador.Position = ponto + Vector3.Up * 0.06f;
        _marcador.Scale = Vector3.One * 1.4f;
        _marcador.Visible = true;
        _animacao?.Kill();
        _animacao = CreateTween();
        _animacao.TweenProperty(_marcador, "scale", Vector3.One * 0.5f, 0.6f).SetTrans(Tween.TransitionType.Cubic);
        _animacao.TweenCallback(Callable.From(() => _marcador.Visible = false));
    }

    private void AtualizarProblemas(Colonia colonia)
    {
        _problemas.Clear();
        foreach (var tarefa in colonia.Tarefas)
            // Esperar a vez da camada faz parte da obra; não é problema para o jogador resolver.
            if (tarefa.Motivo is not (Motivo.Nenhum or Motivo.AguardaCamada))
                Juntar(tarefa);

        for (var i = 0; i < MaximoDeProblemas; i++)
        {
            _botoes[i].Visible = i < _problemas.Count;
            if (i < _problemas.Count) _botoes[i].Text = _problemas[i].Total > 1 ? $"{_problemas[i].Texto} ({_problemas[i].Total})" : _problemas[i].Texto;
        }

        void Juntar(Tarefa tarefa)
        {
            var texto = Descrever(tarefa);
            var igual = _problemas.FindIndex(p => p.Texto == texto);
            if (igual >= 0) _problemas[igual] = _problemas[igual] with { Total = _problemas[igual].Total + 1 };
            else if (_problemas.Count < MaximoDeProblemas) _problemas.Add((texto, tarefa, 1));
        }
    }

    private string Descrever(Tarefa tarefa)
    {
        var item = tarefa.Item is null ? "" : " " + _itens[tarefa.Item.Tipo].Nome;
        var acao = tarefa.Tipo switch { TipoTarefa.Ir => "ir", TipoTarefa.Pegar => "pegar", TipoTarefa.Largar => "largar", TipoTarefa.Cavar => "cavar",
            TipoTarefa.Minerar => "minerar", TipoTarefa.Talhar => "talhar", TipoTarefa.Construir => "construir", _ => "levar" };
        return $"{tarefa.Dono?.Nome ?? "Colônia"}, {acao}{item}: {tarefa.Motivo.Texto()}";
    }

    private void MostrarProblema(int indice)
    {
        if (indice >= _problemas.Count) return;
        var tarefa = _problemas[indice].Primeira;
        _camera.Focar(VisualColonia.ParaGodot(tarefa.Local.Centro));
    }

    /// <summary>Bipe curto gerado por código: duas notas que somem rápido.</summary>
    private static AudioStreamWav CriarBipe()
    {
        const int taxa = 22050;
        var dados = new byte[taxa / 8 * 2];
        for (var i = 0; i < dados.Length / 2; i++)
        {
            var t = i / (float)taxa;
            var nota = t < 0.05f ? 660f : 880f;
            var amostra = (short)(Mathf.Sin(t * nota * Mathf.Tau) * Mathf.Exp(-t * 28f) * 20000f);
            BitConverter.TryWriteBytes(dados.AsSpan(i * 2), amostra);
        }
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = taxa, Data = dados };
    }
}
