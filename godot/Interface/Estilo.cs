using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>Tempo de verdade entre quadros. Pausa e velocidade mudam o delta do jogo; câmera e interface seguem este.</summary>
public static class Relogio
{
    private static ulong _antes;
    public static double Real { get; private set; }

    /// <summary>A raiz da cena chama no começo de cada quadro, antes dos filhos.</summary>
    public static void Avancar()
    {
        var agora = Time.GetTicksUsec();
        Real = _antes == 0 ? 0 : Math.Min((agora - _antes) / 1e6, 0.25);
        _antes = agora;
    }
}

/// <summary>Cores, molduras finas e ícones da interface. Tudo é posicionado na tela de 1920×1080, que a Godot estica.</summary>
public static class Estilo
{
    public static readonly Color Traco = new("c9b78f"), Fundo = new(0.169f, 0.137f, 0.114f, 0.88f), Leve = new(0.137f, 0.11f, 0.09f, 0.68f),
        Tinta = new("f1e8d6"), Fraca = new("c9bca4"), Laranja = new("ffad4a"), Alerta = new("ffd08a"), Roxo = new("dcbcff"), Perigo = new("ffab9d"), Verde = new("bfe07a");

    private static readonly Dictionary<string, Texture2D?> Icones = [];
    private static string _mods = "";
    public static Theme Tema { get; private set; } = new();

    public static void Iniciar(string pastaDeMods)
    {
        if (_mods == pastaDeMods) return;
        _mods = pastaDeMods;
        Tema = new Theme();
        // A letra é um arquivo do mod; sem ela, vale a letra da própria Godot.
        var letra = Path.Combine(pastaDeMods, "base", "interface", "letra.ttf");
        if (File.Exists(letra))
        {
            var fonte = new FontFile();
            if (fonte.LoadDynamicFont(letra) == Error.Ok) Tema.DefaultFont = fonte;
        }
        Tema.DefaultFontSize = 16;
        Tema.SetColor("font_color", "Label", Tinta);
        Tema.SetStylebox("panel", "TooltipPanel", Moldura(new Color(0.137f, 0.11f, 0.09f, 0.96f), Traco, 1, 8));
        Tema.SetColor("font_color", "TooltipLabel", Tinta);
        Tema.SetFontSize("font_size", "TooltipLabel", 15);
    }

    public static StyleBoxFlat Moldura(Color fundo, Color traco, int largura = 2, int margem = 0)
    {
        var caixa = new StyleBoxFlat { BgColor = fundo, BorderColor = traco, ShadowColor = new Color(0, 0, 0, 0.3f), ShadowSize = largura > 1 ? 3 : 0 };
        caixa.SetBorderWidthAll(largura);
        caixa.SetCornerRadiusAll(5);
        if (margem > 0)
        {
            caixa.SetContentMarginAll(margem * 0.75f);
            (caixa.ContentMarginLeft, caixa.ContentMarginRight) = (margem, margem);
        }
        return caixa;
    }

    /// <summary>Ícone do mod dono do id: "base:tora" lê mods/base/interface/icones/tora.png. O prefixo separa formas e postos.</summary>
    public static Texture2D? Icone(string id, string prefixo = "")
    {
        var partes = id.Contains(':') ? id.Split(':') : ["base", id];
        var chave = $"{partes[0]}:{prefixo}{partes[1]}";
        if (Icones.TryGetValue(chave, out var pronto)) return pronto;
        var caminho = Path.Combine(_mods, partes[0], "interface", "icones", prefixo + partes[1] + ".png");
        Texture2D? textura = null;
        if (File.Exists(caminho) && Image.LoadFromFile(caminho) is { } imagem)
        {
            // O arquivo tem 256; na tela o maior uso é de 94, e as versões menores evitam serrilhado.
            imagem.Resize(128, 128, Image.Interpolation.Lanczos);
            imagem.GenerateMipmaps();
            textura = ImageTexture.CreateFromImage(imagem);
        }
        return Icones[chave] = textura;
    }

    /// <summary>Fundo ladrilhado da janela de um posto, com pontos dobrados, ou null se o mod não trouxer.</summary>
    public static Texture2D? FundoDoPosto(string id)
    {
        var chave = "fundo " + id;
        if (Icones.TryGetValue(chave, out var pronto)) return pronto;
        var partes = id.Split(':');
        var caminho = Path.Combine(_mods, partes[0], "interface", $"fundo_{partes[1]}.png");
        Texture2D? textura = null;
        if (File.Exists(caminho) && Image.LoadFromFile(caminho) is { } imagem)
        {
            imagem.Resize(imagem.GetWidth() * 2, imagem.GetHeight() * 2, Image.Interpolation.Nearest);
            textura = ImageTexture.CreateFromImage(imagem);
        }
        return Icones[chave] = textura;
    }

    public static T Em<T>(this Control pai, T filho, float x, float y, float largura, float altura) where T : Control
    {
        pai.AddChild(filho);
        (filho.Position, filho.Size) = (new Vector2(x, y), new Vector2(largura, altura));
        return filho;
    }

    public static Panel Painel(Control pai, float x, float y, float largura, float altura, bool leve = false)
    {
        var painel = new Panel();
        painel.AddThemeStyleboxOverride("panel", leve ? Moldura(Leve, Traco with { A = 0.35f }) : Moldura(Fundo, Traco));
        return pai.Em(painel, x, y, largura, altura);
    }

    public static Label Texto(Control pai, string texto, float x, float y, float largura, float altura, int tamanho = 16, Color? cor = null, HorizontalAlignment lado = HorizontalAlignment.Left)
    {
        var rotulo = new Label { Text = texto, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = lado, MouseFilter = Control.MouseFilterEnum.Ignore };
        rotulo.AddThemeFontSizeOverride("font_size", tamanho);
        if (cor is { } c) rotulo.AddThemeColorOverride("font_color", c);
        return pai.Em(rotulo, x, y, largura, altura);
    }

    public static TextureRect Figura(Control pai, Texture2D? textura, float x, float y, float lado) => pai.Em(new TextureRect
    {
        Texture = textura, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore,
    }, x, y, lado, lado);

    public static Button Botao(Control pai, string texto, float x, float y, float largura, float altura, Action aoClicar, string dica = "", Color? fundo = null, Color? traco = null, int linha = 1)
    {
        var botao = new Button { Text = texto, TooltipText = dica, FocusMode = Control.FocusModeEnum.None, ClipContents = false };
        botao.AddThemeFontSizeOverride("font_size", 15);
        foreach (var estado in (string[])["font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color"]) botao.AddThemeColorOverride(estado, Tinta);
        Pintar(botao, fundo ?? new Color("4a3628"), traco ?? Traco, linha);
        botao.Pressed += aoClicar;
        return pai.Em(botao, x, y, largura, altura);
    }

    public static void Pintar(Button botao, Color fundo, Color traco, int linha = 1)
    {
        botao.AddThemeStyleboxOverride("normal", Moldura(fundo, traco, linha));
        botao.AddThemeStyleboxOverride("hover", Moldura(fundo.Lightened(0.14f), traco.Lightened(0.2f), linha));
        botao.AddThemeStyleboxOverride("pressed", Moldura(fundo.Darkened(0.15f), traco, linha));
        botao.AddThemeStyleboxOverride("disabled", Moldura(fundo, traco, linha));
    }

    public static void Esvaziar(Node pai)
    {
        foreach (var filho in pai.GetChildren())
        {
            pai.RemoveChild(filho);
            filho.QueueFree();
        }
    }
}

/// <summary>Quadrinho com ícone, tecla e estado ligado, usado na barra e nas janelas.</summary>
public partial class Quadro : Button
{
    private bool? _ligado;
    private Color _fundo;

    public static Quadro Criar(Control pai, Texture2D? icone, float x, float y, float lado, Action? aoClicar, string dica = "", string tecla = "", string? reserva = null, bool claro = false)
    {
        var quadro = new Quadro { FocusMode = FocusModeEnum.None, TooltipText = dica, _fundo = claro ? new Color("4a3628") : new Color(0.1f, 0.078f, 0.063f, 0.8f) };
        pai.Em(quadro, x, y, lado, lado);
        var margem = lado * 0.08f;
        if (icone is not null) Estilo.Figura(quadro, icone, margem, margem, lado - margem * 2);
        else if (reserva is { Length: > 0 }) Estilo.Texto(quadro, reserva[..Math.Min(2, reserva.Length)], 0, 0, lado, lado, 16, Estilo.Fraca, HorizontalAlignment.Center);
        if (tecla != "")
        {
            var letra = Estilo.Texto(quadro, tecla, 4, 0, 30, 17, 13, new Color("ffe9bd"));
            letra.AddThemeColorOverride("font_outline_color", Colors.Black);
            letra.AddThemeConstantOverride("outline_size", 4);
        }
        if (aoClicar is null) quadro.MouseDefaultCursorShape = CursorShape.Arrow;
        else quadro.Pressed += aoClicar;
        quadro.Ligado = false;
        return quadro;
    }

    public bool Ligado
    {
        get => _ligado ?? false;
        set
        {
            if (_ligado == value) return;
            _ligado = value;
            if (value) Estilo.Pintar(this, new Color("8a5118"), Estilo.Laranja, 2);
            else Estilo.Pintar(this, _fundo, Estilo.Traco with { A = 0.45f });
        }
    }
}

/// <summary>Símbolo de traço fino: pausa, velocidades, som, prioridades, menu.</summary>
public partial class Simbolo : Control
{
    private static Vector2[] Seta(float x) => [new(x, 3.5f), new(x + 5f, 8f), new(x, 12.5f)];
    private static Vector2[] Roda(float x, float y, float raio) => [.. System.Linq.Enumerable.Range(0, 17).Select(i => new Vector2(x, y) + Vector2.FromAngle(i * Mathf.Tau / 16f) * raio)];
    private static readonly Dictionary<string, Vector2[][]> Desenhos = new()
    {
        ["pausa"] = [[new(5.5f, 3.5f), new(5.5f, 12.5f)], [new(10.5f, 3.5f), new(10.5f, 12.5f)]],
        ["v1"] = [Seta(5.5f)], ["v2"] = [Seta(3f), Seta(8f)], ["v3"] = [Seta(0.8f), Seta(5.3f), Seta(9.8f)],
        ["som"] = [[new(2, 6), new(2, 10), new(4.5f, 10), new(8, 13), new(8, 3), new(4.5f, 6), new(2, 6)], [new(10.5f, 6), new(11.3f, 8), new(10.5f, 10)], [new(12.7f, 4), new(14.2f, 8), new(12.7f, 12)]],
        ["menu"] = [[new(3, 4.5f), new(13, 4.5f)], [new(3, 8), new(13, 8)], [new(3, 11.5f), new(13, 11.5f)]],
        ["abre"] = [[new(4, 6.5f), new(8, 10), new(12, 6.5f)]],
        // Prioridades, da interrompida à muito alta.
        ["p0"] = [[new(5.5f, 3.5f), new(5.5f, 12.5f)], [new(10.5f, 3.5f), new(10.5f, 12.5f)]], ["p1"] = [[new(3.5f, 6), new(8, 10.5f), new(12.5f, 6)]], ["p2"] = [[new(3.5f, 8), new(12.5f, 8)]],
        ["p3"] = [[new(3.5f, 10), new(8, 5.5f), new(12.5f, 10)]], ["p4"] = [[new(3.5f, 7.5f), new(8, 3), new(12.5f, 7.5f)], [new(3.5f, 13), new(8, 8.5f), new(12.5f, 13)]],
        ["mira"] = [Roda(8, 8, 4.5f), [new(8, 1.5f), new(8, 5)], [new(8, 11), new(8, 14.5f)], [new(1.5f, 8), new(5, 8)], [new(11, 8), new(14.5f, 8)]],
        ["lixo"] = [[new(3, 4.5f), new(13, 4.5f)], [new(6, 4.5f), new(6, 2.5f), new(10, 2.5f), new(10, 4.5f)], [new(4.5f, 4.5f), new(5.2f, 13.5f), new(10.8f, 13.5f), new(11.5f, 4.5f)]],
        ["laco"] = [[new(2.5f, 5), new(2.5f, 2.5f), new(5, 2.5f)], [new(7, 2.5f), new(9, 2.5f)], [new(11, 2.5f), new(13.5f, 2.5f), new(13.5f, 5)], [new(13.5f, 7), new(13.5f, 9)], [new(2.5f, 7), new(2.5f, 9)], [new(2.5f, 11), new(2.5f, 13.5f), new(5, 13.5f)], [new(8, 9), new(14, 11.5f), new(11.3f, 12.3f), new(10.2f, 15), new(8, 9)]],
        ["ok"] = [[new(3.5f, 8.5f), new(6.5f, 11.5f), new(12.5f, 4.5f)]],
        ["lapis"] = [[new(3, 13), new(3.6f, 10.3f), new(10.8f, 3.1f), new(12.9f, 5.2f), new(5.7f, 12.4f), new(3, 13)]],
        ["x"] = [[new(4.5f, 4.5f), new(11.5f, 11.5f)], [new(11.5f, 4.5f), new(4.5f, 11.5f)]],
    };

    private readonly string _nome;
    private Color _cor = Estilo.Tinta;

    public Simbolo() : this("menu") { }
    public Simbolo(string nome) => (_nome, MouseFilter) = (nome, MouseFilterEnum.Ignore);

    public Color Cor
    {
        get => _cor;
        set
        {
            if (_cor == value) return;
            _cor = value;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        var escala = Size.X / 16f;
        foreach (var linha in Desenhos[_nome])
        {
            var pontos = Array.ConvertAll(linha, p => p * escala);
            DrawPolyline(pontos, _cor, 1.7f * escala, true);
        }
    }
}

/// <summary>Quanto há de cada item e onde ele está. A interface confere duas vezes por segundo.</summary>
public sealed class Estoque(Colonia colonia)
{
    private readonly Dictionary<string, int> _total = [];

    /// <summary>Soma tudo o que não está vestido, inclusive o que alguém carrega.</summary>
    public void Contar()
    {
        _total.Clear();
        foreach (var item in colonia.Itens)
            if (item.VestidoPor is null) _total[item.Tipo] = _total.GetValueOrDefault(item.Tipo) + item.Quantidade;
        foreach (var posto in colonia.Postos)
            if (posto.Carrinho is { } carrinho)
                foreach (var (tipo, quantos) in carrinho.Carga) _total[tipo] = _total.GetValueOrDefault(tipo) + quantos;
    }

    public int De(string tipo) => _total.GetValueOrDefault(tipo);

    /// <summary>Lugares e quantidades, do maior para o menor.</summary>
    public string Onde(string tipo)
    {
        var lugares = new Dictionary<string, int>();
        foreach (var item in colonia.Itens)
        {
            if (item.Tipo != tipo || item.VestidoPor is not null || item.Quantidade == 0) continue;
            var lugar = item.Carregador is not null ? "nas mãos" : PostoEm(item.Celula)?.Tipo.Nome ?? "chão";
            lugares[lugar] = lugares.GetValueOrDefault(lugar) + item.Quantidade;
        }
        foreach (var posto in colonia.Postos)
            if (posto.Carrinho?.Carga.GetValueOrDefault(tipo) is > 0 and var levando) lugares["carrinho"] = lugares.GetValueOrDefault("carrinho") + levando;
        if (lugares.Count == 0) return "nada guardado";
        var ordem = new List<KeyValuePair<string, int>>(lugares);
        ordem.Sort((a, b) => b.Value.CompareTo(a.Value));
        return string.Join(", ", ordem.ConvertAll(l => ordem.Count == 1 ? l.Key : $"{l.Key} {l.Value}"));
    }

    /// <summary>Montes deste item, do maior para o menor, para a câmera visitar.</summary>
    public List<Celula> Montes(string tipo)
    {
        var montes = new List<Item>();
        foreach (var item in colonia.Itens)
            if (item.Tipo == tipo && item.VestidoPor is null && item.Quantidade > 0) montes.Add(item);
        montes.Sort((a, b) => b.Quantidade != a.Quantidade ? b.Quantidade.CompareTo(a.Quantidade) : a.Id.CompareTo(b.Id));
        return montes.ConvertAll(i => i.Carregador?.Celula ?? i.Celula);
    }

    private Posto? PostoEm(Celula c)
    {
        foreach (var p in colonia.Postos)
            if (c.Y == p.Canto.Y && c.X >= p.Canto.X && c.X < p.Canto.X + p.Largura && c.Z >= p.Canto.Z && c.Z < p.Canto.Z + p.Profundidade) return p;
        return null;
    }
}
