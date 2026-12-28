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
    private const float Alcance = 500f;
    private const int MaximoDeProblemas = 6;
    private const string Ajuda =
        "Clique: selecionar Musgo ou item (Shift soma)   1 a 5: escolher Musgo   T: todos   Esc: soltar seleção\n" +
        "Botão direito: ir ou pegar   Ctrl + direito: largar   X: cancelar ordens\n" +
        "Item selecionado + direito no chão: pedir que alguém leve";

    private readonly List<Tarefa> _problemas = [];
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

    public void Iniciar(Mundo mundo, Colonia colonia, CatalogoItens itens, VisualColonia visual, CameraEstrategia camera)
    {
        (_mundo, _colonia, _itens, _visual, _camera) = (mundo, colonia, itens, visual, camera);

        _som = new AudioStreamPlayer { Stream = CriarBipe(), VolumeDb = -14f };
        AddChild(_som);
        _marcador = VisualColonia.CriarAnel(0.7f, new Color("8fe388"));
        AddChild(_marcador);

        var interfaceDoJogo = GetNode<CanvasLayer>("../Interface");
        var ajuda = new Label { Text = Ajuda, MouseFilter = Control.MouseFilterEnum.Ignore };
        ajuda.AddThemeFontSizeOverride("font_size", 18);
        ajuda.AddThemeColorOverride("font_outline_color", Colors.Black);
        ajuda.AddThemeConstantOverride("outline_size", 6);
        interfaceDoJogo.AddChild(ajuda);
        ajuda.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize, 16);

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
            if (tarefa.Motivo != Motivo.Nenhum && _problemas.Count < MaximoDeProblemas) _problemas.Add(tarefa);

        for (var i = 0; i < MaximoDeProblemas; i++)
        {
            _botoes[i].Visible = i < _problemas.Count;
            if (i < _problemas.Count) _botoes[i].Text = Descrever(_problemas[i]);
        }
    }

    private string Descrever(Tarefa tarefa)
    {
        var item = tarefa.Item is null ? "" : " " + _itens[tarefa.Item.Tipo].Nome;
        var acao = tarefa.Tipo switch { TipoTarefa.Ir => "ir", TipoTarefa.Pegar => "pegar", TipoTarefa.Largar => "largar", _ => "levar" };
        return $"{tarefa.Dono?.Nome ?? "Colônia"}, {acao}{item}: {tarefa.Motivo.Texto()}";
    }

    private void MostrarProblema(int indice)
    {
        if (indice >= _problemas.Count) return;
        var tarefa = _problemas[indice];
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
