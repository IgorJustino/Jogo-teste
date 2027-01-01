using System;
using Godot;

namespace Jogo;

/// <summary>O crachá de uma obra: a ferramenta num disco da cor do setor e quantos Gelmos trabalham nela, preso por um fio ao lugar no mapa.</summary>
public partial class Cracha : Control
{
    private const float Subida = 62f, Raio = 17f;
    private static readonly Color Papel = new("f3e7c9"), Tinta = new("4a3020"), Ambar = new("ffc21f"), Sombra = new(0.1f, 0.06f, 0.03f, 0.28f);
    private static readonly StyleBoxFlat Fundo = new() { BgColor = Papel, CornerRadiusTopLeft = 12, CornerRadiusTopRight = 12, CornerRadiusBottomLeft = 12, CornerRadiusBottomRight = 12, AntiAliasing = true,
        BorderColor = Tinta, BorderWidthTop = 2, BorderWidthBottom = 2, BorderWidthLeft = 2, BorderWidthRight = 2, ShadowColor = Sombra, ShadowSize = 3, ShadowOffset = new(0, 2) };

    private Texture2D? _icone;
    // Destruir não tem imagem: é a lixeira desenhada sobre o disco vermelho.
    private bool _destruir;
    private string _texto = "";
    private Color _anel;

    /// <summary>O ponto do mapa que o fio toca.</summary>
    public Vector3 Ponto { get; set; }
    public bool Ligado { get; set; }

    private Action? _aoClicar;
    /// <summary>Sem ação, o crachá deixa o clique passar para o mapa.</summary>
    public Action? AoClicar
    {
        set
        {
            _aoClicar = value;
            MouseFilter = value is null ? MouseFilterEnum.Ignore : MouseFilterEnum.Pass;
            MouseDefaultCursorShape = value is null ? CursorShape.Arrow : CursorShape.PointingHand;
        }
    }

    /// <summary>Com Gelmos escolhidos, o clique com qualquer botão os manda para o serviço do crachá.</summary>
    public Action? AoDesignar { get; set; }

    // Os botões de tirar e pôr Gelmos, à direita do número. Só em alguns crachás.
    private Action? _menos, _mais;
    private static readonly Vector2 Menos = new(68, -Subida), Mais = new(94, -Subida);
    private const float RaioDoBotao = 12f;

    public void Ajustes(Action? menos, Action? mais)
    {
        if ((_menos is null) != (menos is null)) QueueRedraw();
        (_menos, _mais) = (menos, mais);
    }

    public override bool _HasPoint(Vector2 point) => new Rect2(-36, -Subida - Raio, 74, Raio * 2).HasPoint(point) ||
        (_menos is not null && (point.DistanceTo(Menos) <= RaioDoBotao || point.DistanceTo(Mais) <= RaioDoBotao));

    public override void _GuiInput(InputEvent evento)
    {
        if (evento is not InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } clique) return;
        // O direito só é do crachá quando há quem designar; senão é uma ordem no mapa.
        if (clique.ButtonIndex == MouseButton.Right && AoDesignar is null) return;
        AcceptEvent();
        if (!clique.Pressed) return;
        if (_menos is not null && clique.Position.DistanceTo(Menos) <= RaioDoBotao) _menos();
        else if (_mais is not null && clique.Position.DistanceTo(Mais) <= RaioDoBotao) _mais();
        else if (AoDesignar is { } designar) designar();
        else _aoClicar?.Invoke();
    }

    public Cracha()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Mostrar(Vector3 ponto, string icone, int trabalhando, int gelmos, Color anel)
    {
        (Ponto, Ligado) = (ponto, true);
        var (figura, texto) = (icone == "destruir" ? null : Estilo.Icone(icone), $"x {trabalhando}/{gelmos}");
        if (_destruir != (icone == "destruir")) (_destruir, _texto) = (icone == "destruir", "");
        if (figura == _icone && texto == _texto && anel == _anel) return;
        (_icone, _texto, _anel) = (figura, texto, anel);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        var camera = GetViewport().GetCamera3D();
        Visible = Ligado && camera is not null && !camera.IsPositionBehind(Ponto);
        if (Visible) Position = camera!.UnprojectPosition(Ponto).Round();
    }

    // A origem do controle é o ponto no mapa; o crachá fica acima dele.
    public override void _Draw()
    {
        var disco = new Vector2(-18, -Subida);
        DrawLine(Vector2.Zero, new Vector2(0, -Subida + Raio + 6), Ambar with { A = 0.85f }, 2f, true);
        DrawCircle(Vector2.Zero, 3.5f, Ambar, true, -1f, true);
        DrawStyleBox(Fundo, new Rect2(disco.X, disco.Y - 12, 72, 24));
        DrawString(ThemeDB.FallbackFont, new Vector2(disco.X + Raio + 3, disco.Y + 6), _texto, HorizontalAlignment.Left, -1, 16, Tinta);
        DrawCircle(disco + new Vector2(0, 2), Raio + 2, Sombra, true, -1f, true);
        DrawCircle(disco, Raio, _anel.Darkened(0.35f), true, -1f, true);
        DrawCircle(disco, Raio, Tinta, false, 2f, true);
        if (_destruir)
        {
            var canto = disco - Vector2.One * 11;
            foreach (var traco in (Vector2[][])[[new(3, 5), new(19, 5)], [new(8, 5), new(8, 2), new(14, 2), new(14, 5)], [new(5, 5), new(6.5f, 20), new(15.5f, 20), new(17, 5)], [new(9, 9), new(9.5f, 16)], [new(13, 9), new(12.5f, 16)]])
                DrawPolyline(Array.ConvertAll(traco, p => canto + p), Papel, 2f, true);
        }
        if (_icone is not null) DrawTextureRect(_icone, new Rect2(disco - Vector2.One * 13, Vector2.One * 26), false);
        if (_menos is not null)
            foreach (var (centro, sinal) in (ReadOnlySpan<(Vector2, bool)>)[(Menos, false), (Mais, true)])
            {
                DrawCircle(centro + new Vector2(0, 2), RaioDoBotao + 1, Sombra, true, -1f, true);
                DrawCircle(centro, RaioDoBotao, Papel, true, -1f, true);
                DrawCircle(centro, RaioDoBotao, Tinta, false, 2f, true);
                DrawLine(centro - new Vector2(6, 0), centro + new Vector2(6, 0), Tinta, 2.5f, true);
                if (sinal) DrawLine(centro - new Vector2(0, 6), centro + new Vector2(0, 6), Tinta, 2.5f, true);
            }
        DrawColoredPolygon([new(-7, -Subida + Raio), new(7, -Subida + Raio), new(0, -Subida + Raio + 8)], Ambar);
    }
}
