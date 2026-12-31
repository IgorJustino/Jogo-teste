using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Janela pequena do posto clicado: o que entra, o que sai, as opções e a fila. O mapa continua livre atrás dela.</summary>
public partial class JanelaBancada : Control
{
    private const int Vagas = 10;
    // Quanto a janela cresce, para cima, no posto com abas.
    private const float AlturaDasAbas = 28;

    private Colonia _colonia = null!;
    private CatalogoItens _itens = null!;
    private Action<Vector3> _focar = null!;
    // Na bancada de duas metades, a janela é uma só: _posto é a metade da opção escolhida.
    private Posto? _posto, _principal;
    private Receita? _mostrada;
    private bool _pronto;
    private int _escolha;
    private double _espera;
    private readonly List<(string Item, int Precisa, Label Texto)> _entradas = [];
    private readonly List<(Button Botao, string Nome, List<(Posto Dono, int Receita)> Receitas)> _abas = [];
    private readonly List<(Quadro Quadro, Label Fila, Posto Dono, int Receita)> _opcoes = [];
    private Panel _corpo = null!;
    private Control _miolo = null!;
    private ColorRect _avanco = null!;
    private float _larguraDoAvanco;
    private Label _estado = null!, _quantos = null!;
    private Quadro _urgente = null!;

    /// <summary>O posto que a janela mostra, ou null se está fechada.</summary>
    public Posto? Atual => Visible ? _principal : null;

    /// <summary>Tem algo a mostrar: produz, ou ainda está sendo montado. A obra se vê na ficha dela.</summary>
    public static bool Serve(Posto posto) => posto.Tipo.Porta is null && !posto.Tipo.Fixo && (posto.Tipo.Opcoes.Count > 0 || !posto.Pronto);

    public void Iniciar(Colonia colonia, CatalogoItens itens, Action<Vector3> focar)
    {
        (_colonia, _itens, _focar, Visible) = (colonia, itens, focar, false);
        MouseFilter = MouseFilterEnum.Ignore;
        (Position, Size) = (new Vector2(788, 784), new Vector2(344, 186));
    }

    public void Fechar() => Visible = false;

    public void Mostrar(Posto posto)
    {
        _principal = posto.Principal ?? posto;
        (_posto, _escolha, Visible) = (_principal, _principal.Escolhida, true);
        Montar();
    }

    private Receita ReceitaVista(Posto posto) => !posto.Pronto ? posto.Receita : posto.Tipo.Opcoes[posto.Tipo.SobEncomenda ? _escolha : posto.Escolhida];

    private void Montar()
    {
        var posto = _principal!;
        var opcoes = new List<(Posto Dono, int Receita)>();
        foreach (var dono in posto.Ala is { } ala ? (Posto[])[posto, ala] : [posto])
            for (var i = 0; i < dono.Tipo.Opcoes.Count; i++) opcoes.Add((dono, i));
        Estilo.Esvaziar(this);
        _opcoes.Clear();
        _abas.Clear();
        // Com muitas receitas, cada aba mostra as de um metal; a aberta é a da receita escolhida.
        var grupos = opcoes.GroupBy(o => Aba(o.Dono, o.Receita)).OrderBy(g => Ordem(g.Key)).ToList();
        var desce = grupos.Count > 1 ? AlturaDasAbas : 0f;
        (Position, Size) = (new Vector2(788, 784 - desce), new Vector2(344, 186 + desce));
        _pronto = posto.Pronto;
        _corpo = Estilo.Painel(this, 0, 0, 344, 186 + desce);
        _corpo.AddThemeStyleboxOverride("panel", Estilo.Moldura(new Color(0.118f, 0.098f, 0.082f, 0.94f), Estilo.Traco));
        _corpo.Em(new ColorRect { Color = new Color(0, 0, 0, 0.35f), MouseFilter = MouseFilterEnum.Ignore }, 2, 2, 340, 30);
        if (Estilo.FundoDoPosto(posto.Tipo.Id) is { } fundo)
        {
            var area = _corpo.Em(new TextureRect { Texture = fundo, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Tile,
                TextureFilter = TextureFilterEnum.Nearest, Modulate = new Color(0.8f, 0.8f, 0.8f), MouseFilter = MouseFilterEnum.Ignore }, 2, 32, 340, 78);
            area.ClipContents = true;
        }
        Estilo.Figura(_corpo, Estilo.Icone(posto.Tipo.Id, "posto_"), -6, -18, 94);
        Estilo.Texto(_corpo, char.ToUpper(posto.Tipo.Nome[0]) + posto.Tipo.Nome[1..], 88, 2, 170, 30, 17, lado: HorizontalAlignment.Center);
        Estilo.Botao(_corpo, "", 288, 5, 24, 24, () => _focar(Meio(posto)), "Levar a câmera até aqui", Colors.Transparent, Colors.Transparent)
            .Em(new TextureRect { Texture = Estilo.Icone("olho"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore }, 2, 2, 20, 20);
        Estilo.Botao(_corpo, "", 314, 5, 24, 24, Fechar, "Fechar (Esc)", Colors.Transparent, Colors.Transparent).Em(new Simbolo("x"), 4, 4, 16, 16);
        _miolo = _corpo.Em(new Control { MouseFilter = MouseFilterEnum.Ignore }, 0, 32, 344, 78);

        if (desce > 0f)
        {
            var aberta = Aba(_posto!, posto.Pronto && _posto!.Tipo.SobEncomenda ? _escolha : _posto!.Escolhida);
            opcoes = [.. grupos.First(g => g.Key == aberta)];
            var larga = 328f / grupos.Count;
            foreach (var (grupo, i) in grupos.Select((g, i) => (g, i)))
            {
                var (dono, qual) = grupo.First();
                var aba = Estilo.Botao(_corpo, "", 8 + i * larga, 116, larga - 3, 24, () => Abrir(dono, qual),
                    fundo: grupo.Key == aberta ? new Color("6b4a30") : new Color("2b221b"), traco: grupo.Key == aberta ? Estilo.Laranja : null);
                aba.AddThemeFontSizeOverride("font_size", 13);
                _abas.Add((aba, grupo.Key, [.. grupo]));
            }
        }

        for (var i = 0; i < Vagas; i++)
        {
            var x = 8 + i * 33;
            if (i >= opcoes.Count)
            {
                Estilo.Painel(_corpo, x, 116 + desce, 30, 30, true);
                continue;
            }
            var (dono, qual) = opcoes[i];
            var receita = dono.Tipo.Opcoes[qual];
            var quadro = Quadro.Criar(_corpo, IconeDaSaida(receita), x, 116 + desce, 30, () => Escolher(dono, qual), Descrever(receita));
            var fila = Estilo.Texto(quadro, "", 12, 14, 17, 16, 12, Estilo.Alerta, HorizontalAlignment.Right);
            fila.AddThemeColorOverride("font_outline_color", Colors.Black);
            fila.AddThemeConstantOverride("outline_size", 5);
            _opcoes.Add((quadro, fila, dono, qual));
        }

        _urgente = Quadro.Criar(_corpo, Estilo.Icone("urgente"), 8, 152 + desce, 28, () => { _colonia.DefinirUrgencia(posto, !posto.Urgente); Atualizar(); }, "Urgente: passa este posto na frente");
        var encomenda = posto.Tipo.SobEncomenda && posto.Pronto;
        _estado = Estilo.Texto(_corpo, "", 44, 152 + desce, encomenda ? 188 : 290, 28, 14, Estilo.Fraca);
        (_estado.TextOverrunBehavior, _estado.MouseFilter) = (TextServer.OverrunBehavior.TrimEllipsis, MouseFilterEnum.Stop);
        if (encomenda)
        {
            Estilo.Botao(_corpo, "−", 240, 153 + desce, 28, 26, () => Encomendar(-1), "Cancelar uma peça do último pedido deste tipo");
            _quantos = Estilo.Texto(_corpo, "", 270, 152 + desce, 36, 28, lado: HorizontalAlignment.Center);
            Estilo.Botao(_corpo, "+", 308, 153 + desce, 28, 26, () => Encomendar(1), "Encomendar uma peça no fim da fila");
        }
        MontarReceita(_posto!);
        Atualizar();
    }

    private static string Aba(Posto posto, int receita) => posto.Tipo.Opcoes[receita].Aba ?? "Outros";
    // Do primeiro metal ao último; as abas de um mod vêm depois.
    private static int Ordem(string aba) => Array.IndexOf(["Cobre", "Ferro", "Bronze", "Trilhos"], aba) is >= 0 and var i ? i : 99;

    private void Abrir(Posto posto, int qual)
    {
        Escolher(posto, qual);
        if (Visible) Montar();
    }

    private void MontarReceita(Posto posto)
    {
        var receita = _mostrada = ReceitaVista(posto);
        Estilo.Esvaziar(_miolo);
        _entradas.Clear();
        // Faixa escura para os números não se perderem na textura.
        _miolo.Em(new ColorRect { Color = new Color(0.08f, 0.06f, 0.05f, 0.72f), MouseFilter = MouseFilterEnum.Ignore }, 88, 55, 252, 18);
        var x = 96f;
        foreach (var (item, precisa) in receita.Entra)
        {
            Quadro.Criar(_miolo, Estilo.Icone(item), x, 8, 44, null, Maiuscula(_itens[item].Nome));
            var texto = Estilo.Texto(_miolo, "", x - 5, 54, 54, 18, 13, lado: HorizontalAlignment.Center);
            texto.AddThemeColorOverride("font_outline_color", Colors.Black);
            texto.AddThemeConstantOverride("outline_size", 4);
            _entradas.Add((item, precisa, texto));
            x += 52;
        }
        // Curta e no meio do espaço entre o que entra e o que sai.
        _larguraDoAvanco = Mathf.Min(288 - x - 10, 44);
        x += (280 - x - _larguraDoAvanco) / 2;
        _miolo.Em(new ColorRect { Color = new Color(0.06f, 0.05f, 0.04f), MouseFilter = MouseFilterEnum.Ignore }, x, 25, _larguraDoAvanco + 2, 10);
        _avanco = _miolo.Em(new ColorRect { Color = Estilo.Laranja, MouseFilter = MouseFilterEnum.Ignore }, x + 1, 26, 0, 8);
        Quadro.Criar(_miolo, posto.Pronto ? IconeDaSaida(receita) : Estilo.Icone(posto.Tipo.Id, "posto_"), 288, 8, 44, null, posto.Pronto ? Descrever(receita) : receita.Acao).Ligado = true;
        var faz = Estilo.Texto(_miolo, posto.Pronto && receita.Sai is not null ? $"faz {receita.Quantidade}" : "", 280, 54, 60, 18, 13, lado: HorizontalAlignment.Center);
        faz.AddThemeColorOverride("font_outline_color", Colors.Black);
        faz.AddThemeConstantOverride("outline_size", 4);
    }

    private static Texture2D? IconeDaSaida(Receita receita) => Estilo.Icone(receita.Sai ?? "gelmo");
    private static string Maiuscula(string texto) => char.ToUpper(texto[0]) + texto[1..];
    private static Vector3 Meio(Posto p) => new(p.Canto.X + p.Largura / 2f, p.Canto.Y, p.Canto.Z + p.Profundidade / 2f);

    private string Descrever(Receita receita)
    {
        var entra = string.Join(" + ", receita.Entra.Select(e => $"{e.Value} {_itens[e.Key].Nome}"));
        if (receita.Sai is not { } sai) return $"Um Gelmo novo\n{entra}\ncresce em {receita.Cresce / 60:0} min";
        var efeitos = new List<string>(3);
        if (_itens[sai].Equipamento is { } e)
        {
            if (e.Golpe > 0f) efeitos.Add($"golpe {e.Golpe:0.##}");
            if (e.Defesa > 0f) efeitos.Add($"defesa {e.Defesa * 100f:0.##}%");
            if (e.Tiro is { } tiro) efeitos.Add($"alcance {tiro.Alcance:0} blocos, um tiro a cada {tiro.Intervalo:0.#} s, leva {tiro.Aljava} flechas" + (tiro.Forca != 1f ? $", {tiro.Forca:0.#}x o dano da flecha" : "") + (tiro.Atravessa > 0f ? ", atravessa o primeiro inimigo" : ""));
            if (e.Lentidao > 0f) efeitos.Add($"anda {e.Lentidao * 100f:0.##}% mais devagar");
        }
        if (_itens[sai].Flecha > 0f) efeitos.Add($"dano {_itens[sai].Flecha:0.#}");
        return $"{Maiuscula(_itens[sai].Nome)}{(receita.Quantidade > 1 ? $" ({receita.Quantidade})" : "")}, {receita.Segundos:0} s\n{entra}" + (efeitos.Count > 0 ? "\n" + string.Join(", ", efeitos) : "");
    }

    private void Escolher(Posto posto, int qual)
    {
        if (!_colonia.Postos.Contains(posto)) return;
        (_posto, _escolha) = (posto, qual);
        if (!posto.Tipo.SobEncomenda) _colonia.EscolherReceita(posto, qual);
        Atualizar();
    }

    private void Encomendar(int passo)
    {
        if (_posto is not { } posto || !_colonia.Postos.Contains(posto)) return;
        if (passo > 0) _colonia.Encomendar(posto, _escolha);
        else if (posto.Encomendas.LastOrDefault(p => p.Receita == _escolha) is { } pedido) _colonia.CancelarEncomenda(posto, pedido, 1);
        Atualizar();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _espera -= Relogio.Real;
        if (_espera > 0) return;
        _espera = 0.15;
        Atualizar();
    }

    private void Atualizar()
    {
        if (_posto is not { } posto || !_colonia.Postos.Contains(posto) || !Serve(_principal!))
        {
            Fechar();
            return;
        }
        if (posto.Pronto != _pronto)
        {
            Montar();
            return;
        }
        if (_mostrada != ReceitaVista(posto)) MontarReceita(posto);

        foreach (var (item, precisa, texto) in _entradas)
        {
            var ha = 0;
            foreach (var c in posto.Entradas) if (_colonia.ItemEm(c) is { } monte && monte.Tipo == item) ha += monte.Quantidade;
            texto.Text = $"{ha} de {precisa}";
            texto.AddThemeColorOverride("font_color", ha >= precisa ? Estilo.Verde : Estilo.Tinta);
        }

        var emCurso = posto.Receita;
        var feito = posto.Crescimento;
        foreach (var g in _colonia.Gelmos)
            if (g.Trabalhando && g.Tarefa is { Tipo: TipoTarefa.Produzir } tarefa && tarefa.Posto == posto && emCurso.Segundos > 0) feito = Mathf.Min(1f, g.Trabalho / emCurso.Segundos);
        // Na bancada por encomenda, a peça mostrada pode não ser a que está sendo feita.
        _avanco.Size = new Vector2(_larguraDoAvanco * (emCurso == _mostrada ? feito : 0f), 8);

        for (var i = 0; i < _opcoes.Count; i++)
        {
            var (quadro, fila, dono, qual) = _opcoes[i];
            var pedidos = 0;
            foreach (var p in dono.Encomendas) if (p.Receita == qual) pedidos += p.Restante;
            quadro.Ligado = dono == posto && qual == (posto.Tipo.SobEncomenda ? _escolha : posto.Escolhida);
            fila.Text = pedidos > 0 ? pedidos.ToString() : "";
            if (quadro.Ligado && posto.Tipo.SobEncomenda && posto.Pronto) _quantos.Text = pedidos.ToString();
        }
        // A encomenda de outra aba continua à vista no nome dela.
        foreach (var (botao, nome, receitas) in _abas)
        {
            var pedidos = 0;
            foreach (var (dono, qual) in receitas)
                foreach (var p in dono.Encomendas) if (p.Receita == qual) pedidos += p.Restante;
            botao.Text = pedidos > 0 ? $"{nome} ({pedidos})" : nome;
        }
        _urgente.Ligado = posto.Urgente;
        _estado.Text = _estado.TooltipText = Estado(posto);
        _estado.AddThemeColorOverride("font_color", posto.Impedimento != Motivo.Nenhum || (posto.Falta is not null && posto.Crescido is null) ? Estilo.Alerta : Estilo.Fraca);
    }

    private string Estado(Posto posto) =>
        posto.Crescido is not null ? $"crescendo, {posto.Crescimento * 100:0}%"
        : posto.Impedimento != Motivo.Nenhum ? posto.Impedimento.Texto()
        : posto.EmUso ? posto.Receita.Acao
        : posto.Falta is { } falta ? $"falta {_itens[falta.Tipo].Nome} ({falta.Quantidade})"
        : posto.Pronto && posto.Tipo.SobEncomenda && posto.Encomendas.Count == 0 ? "sem encomendas"
        : "esperando um Gelmo";
}
