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
    private Label _relogio = null!;
    private int _bordaMostrada;
    private Button _carregar = null!;

    public void Iniciar(Colonia colonia, Action<Vector3> focar, Action recomecar, Action carregar)
    {
        (_colonia, _focar) = (colonia, focar);
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _relogio = new Label { CustomMinimumSize = new Vector2(310, 46), MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center };
        _relogio.AddThemeFontSizeOverride("font_size", 16);
        _relogio.AddThemeColorOverride("font_outline_color", Colors.Black);
        _relogio.AddThemeConstantOverride("outline_size", 5);
        AddChild(_relogio);
        _relogio.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterTop, LayoutPresetMode.Minsize, 8);
        _relogio.GrowHorizontal = GrowDirection.Both;

        _aviso = new Button { Visible = false, FocusMode = FocusModeEnum.None };
        _aviso.AddThemeFontSizeOverride("font_size", 22);
        _aviso.Pressed += () =>
        {
            if (Onde() is { } lugar) _focar(lugar);
            _bordaMostrada++;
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
        denovo.Pressed += recomecar;
        coluna.AddChild(denovo);
        _carregar = new Button { Text = "Carregar o último salvamento", Visible = false, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, FocusMode = FocusModeEnum.None };
        _carregar.Pressed += carregar;
        coluna.AddChild(_carregar);
        _fim = fundo;
    }

    public void OferecerCarregamento(bool haSalvamento) => _carregar.Visible = haSalvamento;

    public override void _Process(double delta)
    {
        var onda = _colonia.OndaAtual;
        var anunciada = onda is { Cancelada: false } && _colonia.Calendario is { Fase: not FaseDoDia.Noite } calendario && calendario.Dia == onda.Noite;
        if (_colonia.Calendario is { } tempo)
        {
            var fase = tempo.Fase switch { FaseDoDia.Dia => "dia", FaseDoDia.Entardecer => "tarde", _ => "noite" };
            var falta = (int)Math.Ceiling(tempo.SegundosAteProximoAtaque);
            _relogio.Text = $"Dia {tempo.Dia}, {fase}\nPróximo ataque em {falta / 60}:{falta % 60:00}";
        }
        _fim.Visible = _colonia.Acabou;
        var semCristal = _colonia.Postos.Any(p => p.SemCristal);
        var (texto, cor) = _colonia.Acabou ? ("", "ffffff")
            : onda is { Cancelada: false, Motivo: not null } ? (onda.Motivo, "ffcf5a")
            : anunciada ? ($"À noite {(onda!.Quantidade == 1 ? "vem 1 Oco" : $"vêm {onda.Quantidade} Ocos")}: {string.Join(" e ", onda.Entradas.Select(e => e.Borda.ToString().ToLowerInvariant()))}  (clique para ver)", "cdb4ff")
            : _colonia.Ocos.Any(o => o.ComCoracao) ? ("Um Oco está fugindo com o Coração!  (clique para ver)", "ff8f7a")
            : _colonia.Ocos.Any(o => o.Arrancando) ? ("Um Oco está arrancando o Coração!  (clique para ver)", "ff8f7a")
            : semCristal ? ("O Coração está fora da caldeira  (clique para ver)", "ffcf5a")
            : _colonia.Ocos.Count > 0 ? ((_colonia.Ocos.Count == 1 ? "Um Oco vem" : $"{_colonia.Ocos.Count} Ocos vêm") + " buscar o Coração  (clique para ver)", "cdb4ff")
            : ("", "ffffff");
        _aviso.Visible = texto != "";
        if (_aviso.Text == texto) return;
        _aviso.Text = texto;
        foreach (var estado in (string[])["font_color", "font_hover_color", "font_pressed_color"]) _aviso.AddThemeColorOverride(estado, new Color(cor));
    }

    private Vector3? Onde()
    {
        if (_colonia.OndaAtual is { Cancelada: false, Entradas.Count: > 0 } onda &&
            (_colonia.Calendario?.Fase != FaseDoDia.Noite || onda.Motivo is not null))
            return VisualColonia.ParaGodot(onda.Entradas[_bordaMostrada % onda.Entradas.Count].Celula.Centro);
        var oco = _colonia.Ocos.FirstOrDefault(o => o.ComCoracao || o.Arrancando) ?? _colonia.Ocos.FirstOrDefault();
        if (oco is not null) return VisualColonia.ParaGodot(oco.Posicao);
        return _colonia.Itens.FirstOrDefault(i => i.Tipo == Colonia.CristalDoCoracao) is { } cristal ? VisualColonia.ParaGodot((cristal.Carregador?.Celula ?? cristal.Celula).Centro) : null;
    }
}
