using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// Janela que mostra números da partida. Duas vezes por segundo ela compara um resumo em texto do que mostraria e,
/// só se mudou, se monta de novo. Com o botão do mouse apertado, espera: senão o clique se perderia.
/// </summary>
public abstract partial class JanelaViva : Control
{
    private string? _mostrado;
    private double _espera;

    protected abstract string Resumir();
    protected abstract void Montar();
    protected virtual bool Aberta => Visible;

    /// <summary>Monta de novo no próximo quadro, porque o jogador mudou algo.</summary>
    public void Renovar() => (_mostrado, _espera) = (null, 0);

    public override void _Process(double delta)
    {
        _espera -= Relogio.Real;
        if (_espera > 0 || !Aberta || Input.IsMouseButtonPressed(MouseButton.Left)) return;
        _espera = 0.5;
        var resumo = Resumir();
        // Uma janela pode se fechar ao ver que a obra acabou.
        if (!Aberta || resumo == _mostrado) return;
        _mostrado = resumo;
        Montar();
    }
}

/// <summary>Estrela dos marcos, acesa ou apagada.</summary>
public partial class Estrela : Control
{
    private static readonly Vector2[] Pontas = [new(12, 2.5f), new(14.9f, 8.7f), new(21.6f, 9.5f), new(16.7f, 14.2f), new(18, 20.9f), new(12, 17.6f), new(6, 20.9f), new(7.3f, 14.2f), new(2.4f, 9.5f), new(9.1f, 8.7f)];
    private bool _acesa;
    public bool Destaque { get; init; }

    public bool Acesa
    {
        get => _acesa;
        set
        {
            if (_acesa == value) return;
            _acesa = value;
            QueueRedraw();
        }
    }

    public Estrela() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        var pontos = Array.ConvertAll(Pontas, p => p * Size.X / 24f);
        DrawColoredPolygon(pontos, _acesa ? new Color("ffc04d") : new Color("1a1410"));
        DrawPolyline([.. pontos, pontos[0], pontos[1]], Destaque ? new Color("fff0cf") : _acesa ? new Color("8a5118") : new Color("a5936f"), 1.6f * Size.X / 24f, true);
    }
}

/// <summary>Peças repetidas pelas janelas de setores, da obra e da colônia.</summary>
public static class Pecas
{
    public static readonly (string Nome, Color Cor)[] Niveis =
        [("Interrompida", new Color("a9a196")), ("Baixa", new Color("8fc1dd")), ("Neutra", new Color("efe4cc")), ("Alta", new Color("ffb547")), ("Muito alta", new Color("ff7f5c"))];

    private static readonly Color[] CoresDosSetores = [new("5fb8ff"), new("c79bff"), new("6fe0c0"), new("ff9d4a"), new("e8cf5a"), new("a6e060"), new("ff9fc4"), new("f27d72"), new("8fd0e8"), new("e6e37a")];
    private static readonly Color Cheia = new("e09238"), Feita = new("8fb84a"), Escura = new("14100d");

    public static Color CorDe(Setor? setor) => setor is null ? Silhueta.Azul : CoresDosSetores[(setor.Id - 1) % CoresDosSetores.Length];

    public static void Risco(Control pai, float y, float largura) => pai.Em(new ColorRect { Color = Estilo.Traco with { A = 0.18f }, MouseFilter = Control.MouseFilterEnum.Ignore }, 0, y, largura, 1);

    public static void Marca(Control pai, Setor? setor, float x, float y)
    {
        pai.Em(new ColorRect { Color = new Color(0, 0, 0, 0.5f), MouseFilter = Control.MouseFilterEnum.Ignore }, x - 1, y - 1, 14, 14);
        pai.Em(new ColorRect { Color = CorDe(setor), MouseFilter = Control.MouseFilterEnum.Ignore }, x, y, 12, 12);
    }

    public static void Barra(Control pai, float x, float y, float largura, float altura, float cheia, bool parada = false)
    {
        pai.Em(new ColorRect { Color = Escura, MouseFilter = Control.MouseFilterEnum.Ignore }, x, y, largura, altura);
        if (cheia > 0f) pai.Em(new ColorRect { Color = parada ? new Color("8c8273") : cheia >= 1f ? Feita : Cheia, MouseFilter = Control.MouseFilterEnum.Ignore }, x, y, largura * Mathf.Min(1f, cheia), altura);
    }

    public static Simbolo Nivel(Control pai, Prioridade nivel, float x, float y, float lado) => pai.Em(new Simbolo("p" + (int)nivel) { Cor = Niveis[(int)nivel].Cor }, x, y, lado, lado);

    /// <summary>Os cinco botões de prioridade. Larga, a fileira ocupa a janela; estreita, cabe numa linha de tabela.</summary>
    public static void Prioridades(Control pai, float x, float y, float largura, float altura, Prioridade atual, Action<Prioridade> aoEscolher)
    {
        var lado = (largura - 4 * 5) / 5f;
        for (var i = 0; i < Niveis.Length; i++)
        {
            var nivel = (Prioridade)i;
            var ligado = nivel == atual;
            var botao = Estilo.Botao(pai, "", x + i * (lado + 5), y, lado, altura, () => aoEscolher(nivel), Niveis[i].Nome,
                ligado ? new Color("4a3628") : new Color(0.1f, 0.078f, 0.063f, 0.7f), ligado ? Niveis[i].Cor : Estilo.Traco with { A = 0.33f }, ligado ? 2 : 1);
            var tamanho = altura * 0.62f;
            Nivel(botao, nivel, (lado - tamanho) / 2, (altura - tamanho) / 2, tamanho);
        }
    }

    public static float Medir(string texto, int tamanho) => (Estilo.Tema.DefaultFont ?? ThemeDB.FallbackFont).GetStringSize(texto, fontSize: tamanho).X;

    /// <summary>Texto seguido de outro, menor e apagado, sem se encostarem.</summary>
    public static void Dupla(Control pai, string texto, string nota, float x, float y, float altura)
    {
        var largura = Medir(texto, 16);
        Estilo.Texto(pai, texto, x, y, largura + 2, altura);
        Estilo.Texto(pai, nota, x + largura + 9, y, Medir(nota, 14) + 2, altura, 14, Estilo.Fraca);
    }

    /// <summary>Botão com um símbolo antes do texto. Devolve onde ele termina.</summary>
    public static float Botao(Control pai, string texto, string? simbolo, float x, float y, Action acao, string dica = "", bool ligado = false, float largura = 0)
    {
        if (largura == 0) largura = Medir(texto, 15) + (simbolo is null ? 18 : 38);
        var botao = Estilo.Botao(pai, "", x, y, largura, 28, acao, dica, ligado ? new Color("8a5118") : null, ligado ? Estilo.Laranja : Estilo.Traco with { A = 0.6f });
        if (simbolo is not null) botao.Em(new Simbolo(simbolo), 8, 6, 16, 16);
        Estilo.Texto(botao, texto, simbolo is null ? 0 : 29, 0, largura - (simbolo is null ? 0 : 31), 28, 15, lado: simbolo is null ? HorizontalAlignment.Center : HorizontalAlignment.Left);
        return x + largura;
    }

    /// <summary>Botões de menos e mais em volta de um número. Sem ação, o botão fica apagado.</summary>
    public static void MaisOuMenos(Control pai, float x, float y, int quantos, Action? menos, Action? mais, string dica)
    {
        Um("−", x, menos, "Tirar um: " + dica);
        Estilo.Texto(pai, quantos.ToString(), x + 28, y, 34, 28, 18, lado: HorizontalAlignment.Center);
        Um("+", x + 62, mais, "Pôr mais um: " + dica);

        void Um(string sinal, float onde, Action? acao, string texto)
        {
            var botao = Estilo.Botao(pai, sinal, onde, y, 28, 28, acao ?? (() => { }), texto, traco: Estilo.Traco with { A = 0.6f });
            botao.AddThemeFontSizeOverride("font_size", 19);
            if (acao is null) (botao.Disabled, botao.Modulate) = (true, new Color(1, 1, 1, 0.35f));
        }
    }

    /// <summary>Uma linha com ícone, nome e "feitos de total".</summary>
    public static void Linha(Control pai, float y, float largura, Texture2D? icone, string nome, int ha, int total, string nota = "", bool falta = false)
    {
        Estilo.Figura(pai, icone, 12, y + 3, 24);
        var rotulo = Estilo.Texto(pai, nome, 44, y, nota == "" ? largura - 134 : largura - 230, 30, 15);
        rotulo.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        if (nota != "") Estilo.Texto(pai, nota, largura - 200, y, 110, 30, 13, falta ? Estilo.Perigo : Estilo.Fraca, HorizontalAlignment.Right);
        Estilo.Texto(pai, $"{ha} de {total}", largura - 92, y, 80, 30, 15, ha >= total ? Estilo.Verde : Estilo.Tinta, HorizontalAlignment.Right);
    }

    /// <summary>Faixa do título, com o botão de fechar. Devolve a altura dela.</summary>
    public static float Titulo(Control pai, float largura, Texture2D? icone, string titulo, Action fechar, string nota = "")
    {
        pai.Em(new ColorRect { Color = new Color("5a402da8"), MouseFilter = Control.MouseFilterEnum.Ignore }, 2, 2, largura - 4, 36);
        Arrastavel(pai, largura);
        Estilo.Figura(pai, icone, 10, 5, 29);
        Estilo.Texto(pai, titulo, 48, 2, largura - 90, 36, 18).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        if (nota != "") Estilo.Texto(pai, nota, largura / 2, 2, largura / 2 - 42, 36, 15, Estilo.Fraca, HorizontalAlignment.Right);
        Estilo.Botao(pai, "", largura - 36, 7, 26, 26, fechar, "Fechar (Esc)", Colors.Transparent, Colors.Transparent).Em(new Simbolo("x"), 4, 4, 18, 18);
        return 38;
    }

    private const string Lugar = "lugar";

    /// <summary>Segurando a faixa do título, a janela vai junto com o mouse.</summary>
    private static void Arrastavel(Control janela, float largura)
    {
        var alca = janela.Em(new Control { MouseDefaultCursorShape = Control.CursorShape.Move, TooltipText = "Arraste para mover a janela" }, 2, 2, largura - 4, 36);
        alca.GuiInput += evento =>
        {
            if (evento is not InputEventMouseMotion movimento || (movimento.ButtonMask & MouseButtonMask.Left) == 0) return;
            var tela = janela.GetViewportRect().Size;
            // A faixa do título nunca sai da tela, para dar para puxar de volta.
            var pai = janela.GetParent<Control>().GlobalPosition;
            var nova = pai + janela.Position + movimento.Relative;
            janela.Position = new Vector2(Mathf.Clamp(nova.X, 0, tela.X - janela.Size.X), Mathf.Clamp(nova.Y, 0, tela.Y - 40)) - pai;
            janela.SetMeta(Lugar, janela.Position);
        };
    }

    /// <summary>Onde o jogador deixou a janela, ou o lugar de costume.</summary>
    public static Vector2 LugarDa(Control janela, Vector2 padrao) => janela.HasMeta(Lugar) ? janela.GetMeta(Lugar).AsVector2() : padrao;

    /// <summary>Caixa de texto para dar um nome. Enter ou clicar fora confirma.</summary>
    public static void Nomear(Control pai, string nome, float x, float y, float largura, float altura, Action<string> aoConfirmar)
    {
        var caixa = new LineEdit { Text = nome, MaxLength = 24, SelectAllOnFocus = true, ContextMenuEnabled = false };
        caixa.AddThemeFontSizeOverride("font_size", 16);
        caixa.AddThemeStyleboxOverride("normal", Estilo.Moldura(new Color("1a1410"), Estilo.Laranja, 1, 6));
        pai.Em(caixa, x, y, largura, altura);
        var pronto = false;
        void Confirmar()
        {
            if (pronto) return;
            pronto = true;
            aoConfirmar(caixa.Text);
        }
        caixa.TextSubmitted += _ => Confirmar();
        caixa.FocusExited += Confirmar;
        caixa.CallDeferred(Control.MethodName.GrabFocus);
    }

    /// <summary>Nome e ícone do que um setor conta: "forma:base:ameia", "planta:base:carvalho", "cavar".</summary>
    public static (string Nome, Texture2D? Icone) Servico(Catalogos catalogos, string servico)
    {
        var corte = servico.IndexOf(':');
        var id = corte < 0 ? "" : servico[(corte + 1)..];
        switch (corte < 0 ? servico : servico[..corte])
        {
            case "forma": return (catalogos.Formas[id].Nome, Estilo.Icone(id, "forma_"));
            case "posto": return (Maiuscula(catalogos.Postos[id].Nome), Estilo.Icone(id, "posto_"));
            case "ponte": return ("Ponte de corda", Estilo.Icone("ponte"));
            case "cavar": return ("Blocos", Estilo.Icone("cavar"));
            case "reparar": return ("Conserto", Estilo.Icone("martelo"));
        }
        var planta = catalogos.Plantas[id];
        var icone = planta.Grupo is "horta" or "cogumelo" ? null : Estilo.Icone(id, "planta_") ?? Estilo.Icone(id + "_plantado", "planta_");
        return (Maiuscula(planta.Nome), icone ?? Estilo.Icone(planta.Solta));
    }

    public static string Maiuscula(string texto) => char.ToUpper(texto[0]) + texto[1..];
}
