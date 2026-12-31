using System;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Aviso de invasão no alto da tela, a tela de fim quando o Coração sai do mapa e a de vitória quando uma meta é cumprida.</summary>
public partial class PainelInvasao : Control
{
    private const float MeioDoAviso = 960;

    private Colonia _colonia = null!;
    private Action<Vector3> _focar = null!;
    private Button _aviso = null!;
    private Control _fim = null!;
    private int _bordaMostrada;
    private Button _carregar = null!, _continuar = null!;
    private Label _titulo = null!, _explicacao = null!;
    private int? _meta;
    private int _estagio;
    private double _tempoDoCrescimento;

    /// <summary>A tela de vitória está aberta: o jogo espera até o jogador continuar.</summary>
    public bool Comemorando { get; private set; }

    public void Iniciar(Colonia colonia, Action<Vector3> focar, Action recomecar, Action carregar)
    {
        (_colonia, _focar) = (colonia, focar);
        // O que a partida carregada já cumpriu não é novidade.
        (_meta, _estagio) = (colonia.ProximaMeta, colonia.EstagioDaArvore);
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _aviso = new Button { Visible = false, FocusMode = FocusModeEnum.None };
        _aviso.AddThemeFontSizeOverride("font_size", 16);
        Estilo.Pintar(_aviso, Estilo.Fundo, Estilo.Traco);
        _aviso.Pressed += () =>
        {
            if (Onde() is { } lugar) _focar(lugar);
            _bordaMostrada++;
        };
        AddChild(_aviso);
        // Abaixo da placa do mundo e das estrelas.
        _aviso.Position = new Vector2(MeioDoAviso, 88);

        var fundo = new ColorRect { Color = new Color(0.05f, 0.03f, 0.09f, 0.72f), Visible = false };
        AddChild(fundo);
        fundo.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var coluna = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        fundo.AddChild(coluna);
        coluna.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Label Rotulo(string texto, int tamanho)
        {
            var rotulo = new Label { Text = texto, HorizontalAlignment = HorizontalAlignment.Center };
            rotulo.AddThemeFontSizeOverride("font_size", tamanho);
            coluna.AddChild(rotulo);
            return rotulo;
        }
        _titulo = Rotulo("", 52);
        _explicacao = Rotulo("", 24);
        _continuar = new Button { Text = "Continuar jogando", Visible = false, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, FocusMode = FocusModeEnum.None };
        _continuar.AddThemeFontSizeOverride("font_size", 24);
        _continuar.Pressed += () => Comemorando = false;
        coluna.AddChild(_continuar);
        var denovo = new Button { Text = "Começar de novo", SizeFlagsHorizontal = SizeFlags.ShrinkCenter, FocusMode = FocusModeEnum.None };
        denovo.AddThemeFontSizeOverride("font_size", 24);
        denovo.Pressed += recomecar;
        coluna.AddChild(denovo);
        _carregar = new Button { Text = "Carregar o último salvamento", Visible = false, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, FocusMode = FocusModeEnum.None };
        _carregar.Pressed += carregar;
        coluna.AddChild(_carregar);
        _fim = fundo;
    }

    private bool _haSalvamento;

    public void OferecerCarregamento(bool haSalvamento) => _haSalvamento = haSalvamento;

    private void ConferirProgresso(double delta)
    {
        if (!_colonia.Acabou && _meta is { } cumprida && _colonia.OndasVencidas >= cumprida)
        {
            var primeira = cumprida == _colonia.Calendario!.Regras.Metas![0];
            _meta = _colonia.ProximaMeta;
            Comemorando = true;
            _titulo.Text = primeira ? "Vitória!" : "Desafio vencido!";
            _explicacao.Text = $"A colônia aguentou {cumprida} invasões, e a árvore-mãe continua de pé."
                + (_meta is { } proxima ? $"\nSe quiser um desafio, tente chegar à invasão {proxima}." : "\nNão há meta maior que esta.");
        }
        else if (_colonia.Acabou)
        {
            _titulo.Text = "O Coração se foi";
            _explicacao.Text = "Um contaminado saiu do mapa com ele, e a árvore-mãe não solta mais sementes."
                + (_colonia.OndasVencidas is > 1 and var vencidas ? $"\nA colônia venceu {vencidas} invasões." : "");
        }
        _fim.Visible = _colonia.Acabou || Comemorando;
        _continuar.Visible = Comemorando;
        _carregar.Visible = _haSalvamento && !Comemorando;

        _tempoDoCrescimento -= Relogio.Real;
        if (_colonia.EstagioDaArvore == _estagio) return;
        _estagio = _colonia.EstagioDaArvore;
        _tempoDoCrescimento = 15;
    }

    public override void _Process(double delta)
    {
        ConferirProgresso(delta);
        var onda = _colonia.OndaAtual;
        var anunciada = onda is { Cancelada: false } && _colonia.Calendario is { Fase: not FaseDoDia.Noite } calendario && calendario.Dia == onda.Noite;
        var semCristal = _colonia.Postos.Any(p => p.SemCristal);
        var (texto, cor) = _fim.Visible ? ("", "ffffff")
            : onda is { Cancelada: false, Motivo: not null } ? (onda.Motivo, "ffcf5a")
            : anunciada ? ($"À noite {(onda!.Quantidade == 1 ? "vem" : "vêm")} {QuemVem(_colonia, onda.Noite)}, por {string.Join(" e ", onda.Entradas.Select(e => e.Borda.ToString().ToLowerInvariant()))}  (clique para ver)", "cdb4ff")
            : _colonia.Ocos.FirstOrDefault(o => o.ComCoracao) is { } ladrao ? ($"{Um(ladrao)} está fugindo com o Coração!  (clique para ver)", "ff8f7a")
            : _colonia.Ocos.FirstOrDefault(o => o.Arrancando) is { } arranca ? ($"{Um(arranca)} está arrancando o Coração!  (clique para ver)", "ff8f7a")
            : semCristal ? ("O Coração está fora da árvore  (clique para ver)", "ffcf5a")
            : _colonia.Ocos.Count > 0 ? ((_colonia.Ocos.Count == 1 ? $"{Um(_colonia.Ocos[0])} vem" : $"{_colonia.Ocos.Count} inimigos vêm") + " buscar o Coração" + Faltam(onda) + "  (clique para ver)", "cdb4ff")
            : _tempoDoCrescimento > 0 ? ($"A árvore-mãe cresceu: agora ela sustenta {_colonia.LimiteDeGelmos} Gelmos  (clique para ver)", "c8f08a")
            : ("", "ffffff");
        _aviso.Visible = texto != "";
        if (_aviso.Text == texto) return;
        _aviso.Text = texto;
        _aviso.Size = _aviso.GetCombinedMinimumSize() + new Vector2(28, 0);
        _aviso.Position = new Vector2(MeioDoAviso - _aviso.Size.X / 2f, 88);
        foreach (var estado in (string[])["font_color", "font_hover_color", "font_pressed_color"]) _aviso.AddThemeColorOverride(estado, new Color(cor));
    }

    /// <summary>Quantos da onda ainda não entraram no mapa.</summary>
    private static string Faltam(Onda? onda) => onda is { Cancelada: false } && onda.Quantidade - onda.Entraram is > 0 and var faltam
        ? faltam == 1 ? ", e falta chegar 1" : $", e faltam chegar {faltam}" : "";

    private static string Um(Oco oco) => $"{(oco.Tipo.Feminino ? "Uma" : "Um")} {oco.Tipo.Nome}";

    /// <summary>"6 Vultos, 7 Lascas e 1 Colosso".</summary>
    public static string QuemVem(Colonia colonia, int noite)
    {
        var calendario = colonia.Calendario!;
        var partes = calendario.Tipos(noite).Select(t =>
        {
            var tipo = colonia.TipoDoInimigo(t.Tipo);
            return $"{t.Quantos} {(t.Quantos == 1 ? tipo.Nome : tipo.Plural)}";
        }).ToList();
        return partes.Count < 2 ? string.Concat(partes) : string.Join(", ", partes.SkipLast(1)) + " e " + partes[^1];
    }

    private Vector3? Onde()
    {
        if (_colonia.OndaAtual is { Cancelada: false, Entradas.Count: > 0 } onda &&
            (_colonia.Calendario?.Fase != FaseDoDia.Noite || onda.Motivo is not null))
            return VisualColonia.ParaGodot(onda.Entradas[_bordaMostrada % onda.Entradas.Count].Celula.Centro);
        var oco = _colonia.Ocos.FirstOrDefault(o => o.ComCoracao || o.Arrancando) ?? _colonia.Ocos.FirstOrDefault();
        if (oco is not null) return VisualColonia.ParaGodot(oco.Posicao);
        return _colonia.Itens.FirstOrDefault(i => i.Tipo == Colonia.CristalDoCoracao) is { } cristal ? VisualColonia.ParaGodot((cristal.Carregador?.Celula ?? cristal.Celula).Centro)
            : _colonia.Postos.FirstOrDefault(p => p.Tipo.Id == Colonia.Coracao) is { } arvore ? VisualColonia.ParaGodot(arvore.Canto.Centro) : null;
    }
}
