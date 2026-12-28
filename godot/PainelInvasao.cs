using System;
using System.Linq;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>Aviso de invasão no alto da tela e a tela de fim quando o Coração sai do mapa.</summary>
public partial class PainelInvasao : Control
{
    private Colonia _colonia = null!;
    private Action<Vector3> _focar = null!;
    private Button _aviso = null!;
    private Control _fim = null!;

    public void Iniciar(Colonia colonia, Action<Vector3> focar)
    {
        (_colonia, _focar) = (colonia, focar);
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _aviso = new Button { Visible = false, FocusMode = FocusModeEnum.None };
        _aviso.AddThemeFontSizeOverride("font_size", 22);
        _aviso.Pressed += () =>
        {
            if (Onde() is { } lugar) _focar(lugar);
        };
        AddChild(_aviso);
        _aviso.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 60);
        _aviso.GrowHorizontal = GrowDirection.Both;

        var fundo = new ColorRect { Color = new Color(0.05f, 0.03f, 0.09f, 0.72f), Visible = false };
        AddChild(fundo);
        fundo.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var coluna = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        fundo.AddChild(coluna);
        coluna.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var (texto, tamanho) in ((string, int)[])[("O Coração se foi", 52), ("Um Oco saiu do mapa com ele, e a forja se apagou.", 24)])
        {
            var rotulo = new Label { Text = texto, HorizontalAlignment = HorizontalAlignment.Center };
            rotulo.AddThemeFontSizeOverride("font_size", tamanho);
            coluna.AddChild(rotulo);
        }
        var denovo = new Button { Text = "Começar de novo", SizeFlagsHorizontal = SizeFlags.ShrinkCenter, FocusMode = FocusModeEnum.None };
        denovo.AddThemeFontSizeOverride("font_size", 24);
        denovo.Pressed += () => GetTree().ReloadCurrentScene();
        coluna.AddChild(denovo);
        _fim = fundo;
    }

    public override void _Process(double delta)
    {
        _fim.Visible = _colonia.Acabou;
        var semCristal = _colonia.Postos.Any(p => p.SemCristal);
        var (texto, cor) = _colonia.Acabou ? ("", "ffffff")
            : _colonia.Ocos.Any(o => o.ComCoracao) ? ("Um Oco está fugindo com o Coração!  (clique para ver)", "ff8f7a")
            : _colonia.Ocos.Any(o => o.Arrancando) ? ("Um Oco está arrancando o Coração!  (clique para ver)", "ff8f7a")
            : semCristal ? ("O Coração está fora da caldeira  (clique para ver)", "ffcf5a")
            : _colonia.Ocos.Count > 0 ? ("Um Oco vem buscar o Coração  (clique para ver)", "cdb4ff")
            : ("", "ffffff");
        _aviso.Visible = texto != "";
        if (_aviso.Text == texto) return;
        _aviso.Text = texto;
        foreach (var estado in (string[])["font_color", "font_hover_color", "font_pressed_color"]) _aviso.AddThemeColorOverride(estado, new Color(cor));
    }

    private Vector3? Onde()
    {
        var oco = _colonia.Ocos.FirstOrDefault(o => o.ComCoracao || o.Arrancando) ?? _colonia.Ocos.FirstOrDefault();
        if (oco is not null) return VisualColonia.ParaGodot(oco.Posicao);
        return _colonia.Itens.FirstOrDefault(i => i.Tipo == Colonia.CristalDoCoracao) is { } cristal ? VisualColonia.ParaGodot((cristal.Carregador?.Celula ?? cristal.Celula).Centro) : null;
    }
}
