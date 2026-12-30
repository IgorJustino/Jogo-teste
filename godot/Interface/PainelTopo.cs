using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>O alto da tela: colônia e diário à esquerda, itens guardados no meio, dia, velocidade e invasão à direita.</summary>
public partial class PainelTopo : Control
{
    private const int LinhasDoDiario = 5;
    private static readonly (string Nome, string[] Itens)[] Tipos =
    [
        ("Pedra", ["base:bloco_pedra", "base:cascalho"]),
        ("Madeira", ["base:lenha", "base:tabua"]),
        ("Folhas, corda e tecido", ["base:fibra", "base:corda", "base:tecido"]),
        ("Metal", ["base:barra_ferro", "base:barra_cobre", "base:minerio_ferro", "base:minerio_cobre"]),
        ("Comida", ["base:batata_geodo"]),
        ("Sementes", ["base:lasca_coracao"]),
        ("Equipamento", ["base:escudo", "base:espada", "base:capacete", "base:armadura", "base:martelo"]),
    ];

    private sealed record Faixa(string Nome, string[] Itens, Label Total, Button Botao, Panel? Lista, Label[] Quantidades);

    private Colonia _colonia = null!;
    private Principal _jogo = null!;
    private CatalogoItens _itens = null!;
    private Estoque _estoque = null!;
    private Action<Vector3> _focar = null!;
    private readonly List<Faixa> _faixas = [];
    private int _aberta = -1;
    private Panel _detalhe = null!;
    private readonly List<(string Item, Label Lugar, Label Total)> _linhasDoDetalhe = [];
    private readonly Dictionary<string, int> _visita = [];

    private Label _gelmos = null!, _trabalhando = null!, _atoa = null!, _lutando = null!, _camas = null!, _feridos = null!, _casulos = null!;
    private ColorRect _ocupacao = null!;
    private Label _dia = null!, _fase = null!, _relogio = null!, _invasao = null!;
    private TextureRect _astro = null!;
    private BarraDoDia _barra = null!;
    private readonly Simbolo[] _velocidades = new Simbolo[4];
    private Simbolo _somLigado = null!;
    private PanelContainer _diario = null!;
    private readonly Label[] _linhas = new Label[LinhasDoDiario];
    private readonly Celula?[] _lugares = new Celula?[LinhasDoDiario];
    private readonly List<(int Dia, string Texto, Color Cor, Celula? Lugar)> _fatos = [];
    private readonly HashSet<int> _postosProntos = [];
    private int _vencidas, _estagio;
    private Panel _menu = null!, _prioridades = null!;
    private Sons _sons = null!;
    private double _espera;

    public void Iniciar(Principal jogo, Colonia colonia, CatalogoItens itens, Estoque estoque, Action<Vector3> focar, Sons sons, Action ajuda)
    {
        (_jogo, _colonia, _itens, _estoque, _focar, _sons) = (jogo, colonia, itens, estoque, focar, sons);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        MontarColonia();
        MontarItens();
        MontarTempo(ajuda);
        foreach (var posto in colonia.Postos.Where(p => p.Pronto)) _postosProntos.Add(posto.Id);
        (_vencidas, _estagio) = (colonia.OndasVencidas, colonia.EstagioDaArvore);
        colonia.GelmoNasceu += AoNascer;
        Atualizar();
    }

    public override void _ExitTree()
    {
        if (_colonia is not null) _colonia.GelmoNasceu -= AoNascer;
    }

    private void AoNascer(Gelmo gelmo) => Anotar($"{gelmo.Nome} saiu do casulo.", Estilo.Verde, gelmo.Celula);

    private void Anotar(string texto, Color cor, Celula? lugar = null)
    {
        _fatos.Insert(0, (_colonia.Calendario?.Dia ?? 1, texto, cor, lugar));
        if (_fatos.Count > LinhasDoDiario) _fatos.RemoveAt(LinhasDoDiario);
    }

    // ---- Colônia e diário ----

    private void MontarColonia()
    {
        var nome = Estilo.Painel(this, 8, 8, 236, 28);
        _ocupacao = nome.Em(new ColorRect { Color = new Color("5f7d2f88"), MouseFilter = MouseFilterEnum.Ignore }, 2, 2, 0, 24);
        Estilo.Figura(nome, Estilo.Icone("posto_coracao"), 7, 2, 24);
        Estilo.Texto(nome, "Pedravento", 38, 0, 110, 28);
        _gelmos = Estilo.Texto(nome, "", 140, 0, 88, 28, lado: HorizontalAlignment.Right);
        nome.TooltipText = "Gelmos na colônia e quantos a árvore-mãe sustenta";

        Label Dado(Control pai, int coluna, string icone, string dica)
        {
            var area = pai.Em(new Control { TooltipText = dica }, 2 + coluna * 77, 0, 77, 28);
            Estilo.Figura(area, Estilo.Icone(icone), 7, 3, 22);
            return Estilo.Texto(area, "", 35, 0, 40, 28);
        }
        var trabalho = Estilo.Painel(this, 8, 40, 236, 28);
        _trabalhando = Dado(trabalho, 0, "martelo", "Trabalhando");
        _atoa = Dado(trabalho, 1, "descanso", "À toa");
        _lutando = Dado(trabalho, 2, "espada", "Lutando");
        var saude = Estilo.Painel(this, 8, 72, 236, 28);
        _camas = Dado(saude, 0, "posto_cama", "Camas");
        _feridos = Dado(saude, 1, "ferido", "Feridos");
        _casulos = Dado(saude, 2, "posto_casulo", "Gelmos crescendo em casulos");

        _diario = new PanelContainer { Visible = false };
        _diario.AddThemeStyleboxOverride("panel", Estilo.Moldura(Estilo.Leve, Estilo.Traco with { A = 0.35f }, 2, 8));
        this.Em(_diario, 8, 104, 236, 0);
        var coluna = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        coluna.AddThemeConstantOverride("separation", 2);
        _diario.AddChild(coluna);
        for (var i = 0; i < LinhasDoDiario; i++)
        {
            var qual = i;
            var linha = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(218, 0), Visible = false, MouseFilter = MouseFilterEnum.Stop };
            linha.AddThemeFontSizeOverride("font_size", 14);
            linha.AddThemeConstantOverride("line_spacing", -2);
            linha.GuiInput += evento =>
            {
                if (evento is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && _lugares[qual] is { } lugar) _focar(VisualColonia.ParaGodot(lugar.Centro));
            };
            coluna.AddChild(linha);
            _linhas[i] = linha;
        }
    }

    /// <summary>Primeiro o que está parado agora; depois, o que aconteceu.</summary>
    public void MostrarDiario(List<(string Texto, Celula Lugar, int Total)> problemas)
    {
        var mudou = false;
        for (var i = 0; i < LinhasDoDiario; i++)
        {
            var texto = "";
            var cor = Estilo.Tinta;
            _lugares[i] = null;
            if (i < problemas.Count)
            {
                var p = problemas[i];
                (texto, cor, _lugares[i]) = (Maiuscula(p.Total > 1 ? $"{p.Texto} ({p.Total})" : p.Texto), Estilo.Alerta, p.Lugar);
            }
            else if (i - problemas.Count < _fatos.Count)
            {
                var f = _fatos[i - problemas.Count];
                (texto, cor, _lugares[i]) = ($"dia {f.Dia}  {f.Texto}", f.Cor, f.Lugar);
            }
            if (_linhas[i].Text == texto && _linhas[i].Visible == (texto != "")) continue;
            mudou = true;
            (_linhas[i].Text, _linhas[i].Visible) = (texto, texto != "");
            _linhas[i].AddThemeColorOverride("font_color", cor);
            _linhas[i].MouseDefaultCursorShape = _lugares[i] is null ? CursorShape.Arrow : CursorShape.PointingHand;
        }
        if (!mudou) return;
        _diario.Visible = _linhas[0].Visible;
        _diario.ResetSize();
    }

    // ---- Itens guardados ----

    private void MontarItens()
    {
        for (var k = 0; k < Tipos.Length; k++)
        {
            var (nome, itens) = Tipos[k];
            var (qual, x) = (k, 252 + k * 90);
            var botao = Estilo.Botao(this, "", x, 8, 84, 28, () => Abrir(qual), $"{nome}: clique para ver onde está", Estilo.Fundo, linha: 2);
            Estilo.Figura(botao, Estilo.Icone(itens[0]), 6, 2, 24);
            var total = Estilo.Texto(botao, "", 35, 0, 34, 28);
            botao.Em(new Simbolo("abre") { Cor = Estilo.Traco }, 67, 8, 12, 12);
            Panel? lista = null;
            var quantidades = new Label[itens.Length];
            if (itens.Length > 1)
            {
                lista = Estilo.Painel(this, x + 6, 38, 72, 8 + 24 * itens.Length, true);
                for (var i = 0; i < itens.Length; i++)
                {
                    var linha = lista.Em(new Control { TooltipText = Nome(itens[i]) }, 0, 4 + 24 * i, 72, 24);
                    Estilo.Figura(linha, Estilo.Icone(itens[i]), 7, 2, 20);
                    quantidades[i] = Estilo.Texto(linha, "", 33, 0, 38, 24, 15);
                }
            }
            _faixas.Add(new Faixa(nome, itens, total, botao, lista, quantidades));
        }
        _detalhe = Estilo.Painel(this, 0, 38, 250, 40);
        _detalhe.Visible = false;
    }

    private string Nome(string item) => Maiuscula(_itens[item].Nome);
    private static string Maiuscula(string texto) => char.ToUpper(texto[0]) + texto[1..];

    private void Abrir(int qual)
    {
        _aberta = _aberta == qual ? -1 : qual;
        for (var k = 0; k < _faixas.Count; k++) Estilo.Pintar(_faixas[k].Botao, Estilo.Fundo, k == _aberta ? Estilo.Laranja : Estilo.Traco, 2);
        Estilo.Esvaziar(_detalhe);
        _linhasDoDetalhe.Clear();
        _detalhe.Visible = _aberta >= 0;
        if (_aberta >= 0)
        {
            var itens = _faixas[_aberta].Itens;
            (_detalhe.Position, _detalhe.Size) = (new Vector2(252 + _aberta * 90, 38), new Vector2(262, 6 + 42 * itens.Length));
            for (var i = 0; i < itens.Length; i++)
            {
                var (item, y) = (itens[i], 3 + 42 * i);
                if (i > 0) _detalhe.Em(new ColorRect { Color = Estilo.Traco with { A = 0.2f } }, 6, y, 250, 1);
                Estilo.Figura(_detalhe, Estilo.Icone(item), 8, y + 6, 30);
                Estilo.Texto(_detalhe, Nome(item), 46, y + 1, 130, 22, 15);
                var lugar = Estilo.Texto(_detalhe, "", 46, y + 21, 176, 17, 13, Estilo.Fraca);
                (lugar.TextOverrunBehavior, lugar.MouseFilter) = (TextServer.OverrunBehavior.TrimEllipsis, MouseFilterEnum.Stop);
                var total = Estilo.Texto(_detalhe, "", 176, y + 1, 46, 22, lado: HorizontalAlignment.Right);
                var ver = Estilo.Botao(_detalhe, "", 228, y + 9, 26, 24, () => Visitar(item), "Levar a câmera até lá. De novo: o próximo monte", Colors.Transparent, Colors.Transparent);
                Estilo.Figura(ver, Estilo.Icone("olho"), 3, 2, 20);
                _linhasDoDetalhe.Add((item, lugar, total));
            }
        }
        Atualizar();
    }

    private void Visitar(string item)
    {
        var montes = _estoque.Montes(item);
        if (montes.Count == 0) return;
        var vez = _visita.GetValueOrDefault(item) % montes.Count;
        _visita[item] = vez + 1;
        _focar(VisualColonia.ParaGodot(montes[vez].Centro));
    }

    // ---- Dia, velocidade e invasão ----

    private void MontarTempo(Action ajuda)
    {
        var dia = Estilo.Painel(this, 1602, 8, 180, 28);
        _astro = Estilo.Figura(dia, Estilo.Icone("sol"), 8, 3, 22);
        _dia = Estilo.Texto(dia, "", 38, 0, 80, 28);
        _fase = Estilo.Texto(dia, "", 100, 0, 72, 28, 15, Estilo.Fraca, HorizontalAlignment.Right);

        var velocidade = Estilo.Painel(this, 1788, 8, 124, 28);
        string[] dicas = ["Pausar (Espaço). Dá para olhar o mapa e dar ordens", "Velocidade normal", "Duas vezes mais rápido", "Três vezes mais rápido"];
        for (var i = 0; i < 4; i++)
        {
            var qual = i;
            var botao = Estilo.Botao(velocidade, "", 3 + i * 30, 2, 28, 24, () => _jogo.Velocidade = qual, dicas[i], Colors.Transparent, Colors.Transparent);
            _velocidades[i] = botao.Em(new Simbolo(i == 0 ? "pausa" : "v" + i), 5, 3, 18, 18);
        }

        _barra = Estilo.Painel(this, 1602, 40, 180, 28).Em(new BarraDoDia { MouseFilter = MouseFilterEnum.Ignore }, 2, 2, 176, 24);
        var falta = Estilo.Painel(this, 1788, 40, 124, 28);
        falta.TooltipText = "Tempo até a próxima invasão";
        Estilo.Figura(falta, Estilo.Icone("ampulheta"), 8, 3, 22);
        _relogio = Estilo.Texto(falta, "", 38, 0, 80, 28);
        _invasao = Estilo.Texto(Estilo.Painel(this, 1602, 72, 180, 28, true), "", 0, 0, 180, 28, 14, lado: HorizontalAlignment.Center);

        var botoes = Estilo.Painel(this, 1788, 72, 124, 28, true);
        Simbolo Botao(int coluna, string nome, string dica, Action aoClicar) =>
            Estilo.Botao(botoes, "", 5 + coluna * 39, 2, 36, 24, aoClicar, dica, Colors.Transparent, Colors.Transparent).Em(new Simbolo(nome), 9, 3, 18, 18);
        _somLigado = Botao(0, "som", "Volume do som (F4)", _sons.TrocarVolume);
        Botao(1, "lista", "Prioridades dos trabalhos", () => Alternar(_prioridades));
        Botao(2, "menu", "Salvar, carregar e ajuda", () => Alternar(_menu));

        _prioridades = Estilo.Painel(this, 1656, 106, 256, 262);
        _prioridades.Visible = false;
        var lista = new PainelPrioridades { Name = "Prioridades" };
        _prioridades.Em(lista, 8, 6, 240, 0);
        lista.Iniciar(_colonia);

        _menu = Estilo.Painel(this, 1752, 106, 160, 106);
        _menu.Visible = false;
        (string, Action)[] opcoes = [("Salvar (F5)", _jogo.SalvarAgora), ("Carregar (F6)", _jogo.MostrarSalvamentos), ("Ajuda (F1)", ajuda)];
        for (var i = 0; i < opcoes.Length; i++)
        {
            var acao = opcoes[i].Item2;
            Estilo.Botao(_menu, opcoes[i].Item1, 8, 8 + i * 31, 144, 28, () => { _menu.Visible = false; acao(); });
        }
    }

    private void Alternar(Panel painel)
    {
        var abrir = !painel.Visible;
        _menu.Visible = _prioridades.Visible = false;
        painel.Visible = abrir;
    }

    public override void _Process(double delta)
    {
        if (_colonia is null) return;
        for (var i = 0; i < 4; i++) _velocidades[i].Cor = i == _jogo.Velocidade ? Estilo.Laranja : Estilo.Tinta;
        _somLigado.Cor = _sons.Volume == 0 ? Estilo.Fraca with { A = 0.45f } : Estilo.Tinta;
        _espera -= Relogio.Real;
        if (_espera > 0) return;
        _espera = 0.5;
        Atualizar();
    }

    private void Atualizar()
    {
        _estoque.Contar();
        for (var k = 0; k < _faixas.Count; k++)
        {
            var faixa = _faixas[k];
            var total = 0;
            for (var i = 0; i < faixa.Itens.Length; i++)
            {
                var ha = _estoque.De(faixa.Itens[i]);
                total += ha;
                if (faixa.Lista is not null) faixa.Quantidades[i].Text = ha.ToString();
            }
            faixa.Total.Text = total.ToString();
            // A lista curta cede o lugar à detalhada, inclusive a de uma faixa vizinha que ela cobriria.
            if (faixa.Lista is not null) faixa.Lista.Visible = total > 0 && !(_aberta >= 0 && k >= _aberta && k <= _aberta + 2);
        }
        foreach (var (item, lugar, total) in _linhasDoDetalhe)
        {
            total.Text = _estoque.De(item).ToString();
            lugar.Text = lugar.TooltipText = _estoque.Onde(item);
        }

        int trabalhando = 0, atoa = 0, lutando = 0, feridos = 0, casulos = 0;
        foreach (var g in _colonia.Gelmos)
        {
            if (g.Ferido || g.Desmaiado) feridos++;
            else if (g.Inimigo is not null) lutando++;
            else if (g.Tarefa is not null) trabalhando++;
            else atoa++;
        }
        foreach (var p in _colonia.Postos) if (p.Crescido is not null) casulos++;
        (_trabalhando.Text, _atoa.Text, _lutando.Text) = (trabalhando.ToString(), atoa.ToString(), lutando.ToString());
        (_camas.Text, _feridos.Text, _casulos.Text) = (_colonia.Camas.ToString(), feridos.ToString(), casulos.ToString());
        _feridos.AddThemeColorOverride("font_color", feridos > 0 ? Estilo.Perigo : Estilo.Tinta);
        var limite = _colonia.LimiteDeGelmos;
        _gelmos.Text = limite is null ? _colonia.Gelmos.Count.ToString() : $"{_colonia.Gelmos.Count} de {limite}";
        _ocupacao.Size = new Vector2(232f * Mathf.Min(1f, _colonia.Gelmos.Count / (float)(limite ?? _colonia.Gelmos.Count)), 24);
        // Comida para menos de uma refeição por Gelmo chama a atenção.
        _faixas[4].Total.AddThemeColorOverride("font_color", _colonia.Comida < _colonia.Gelmos.Count ? new Color("ffb347") : Estilo.Tinta);

        AtualizarTempo();
        AnotarNovidades();
    }

    private void AtualizarTempo()
    {
        if (_colonia.Calendario is not { } tempo) return;
        var noite = tempo.Fase == FaseDoDia.Noite;
        _dia.Text = $"Dia {tempo.Dia}";
        _fase.Text = tempo.Fase switch { FaseDoDia.Dia => "dia", FaseDoDia.Entardecer => "tarde", _ => "noite" };
        _astro.Texture = Estilo.Icone(noite ? "lua" : "sol");
        var falta = (int)Math.Ceiling(tempo.SegundosAteProximoAtaque);
        var perto = falta <= 60 || _colonia.Ocos.Count > 0;
        _relogio.Text = $"{falta / 60}:{falta % 60:00}";
        _relogio.AddThemeColorOverride("font_color", falta <= 60 ? Estilo.Roxo : new Color("ffc872"));
        var numero = tempo.Onda(tempo.ProximaNoiteDeAtaque);
        _invasao.Text = _colonia.Ocos.Count > 0 ? $"{_colonia.Ocos.Count} {(_colonia.Ocos.Count == 1 ? "Oco" : "Ocos")} no mapa"
            : $"Invasão {numero}" + (_colonia.ProximaMeta is { } meta && numero <= meta ? $" de {meta}" : "");
        _invasao.AddThemeColorOverride("font_color", perto ? Estilo.Roxo : Estilo.Tinta);
        double inicio = tempo.InicioDoDia(tempo.Dia), total = tempo.InicioDoDia(tempo.Dia + 1) - inicio, escurece = tempo.InicioDaNoite(tempo.Dia) - inicio;
        _barra.Mostrar((float)(tempo.SegundosNoDia / total), (float)((escurece - tempo.Regras.EntardecerSegundos) / total), (float)(escurece / total), tempo.TemAtaque(tempo.Dia));
    }

    private void AnotarNovidades()
    {
        if (_colonia.OndasVencidas > _vencidas) Anotar($"Invasão {_colonia.OndasVencidas} vencida.", Estilo.Verde);
        _vencidas = _colonia.OndasVencidas;
        if (_colonia.EstagioDaArvore > _estagio) Anotar($"A árvore-mãe cresceu: sustenta {_colonia.LimiteDeGelmos} Gelmos.", Estilo.Verde);
        _estagio = _colonia.EstagioDaArvore;
        foreach (var posto in _colonia.Postos)
            if (posto is { Pronto: true, Principal: null } && _postosProntos.Add(posto.Id)) Anotar($"Pronto: {posto.Tipo.Nome}.", Estilo.Tinta, posto.Canto);
    }
}

/// <summary>O dia de hoje em cores, com a marca de agora e a do ataque.</summary>
public partial class BarraDoDia : Control
{
    private float _agora = -1, _tarde, _noite;
    private bool _ataque;

    public void Mostrar(float agora, float tarde, float noite, bool ataque)
    {
        // Meio ponto de diferença não aparece.
        if (Mathf.Abs(agora - _agora) * Size.X < 0.5f && ataque == _ataque) return;
        (_agora, _tarde, _noite, _ataque) = (agora, tarde, noite, ataque);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_agora < 0) return;
        Color dia = new("e3b154"), tarde = new("cf7434"), noite = new("5d4a8d"), funda = new("3d3468");
        Faixa(0, _tarde, new Color("dcb65a"), dia);
        Faixa(_tarde, _noite, dia.Lerp(tarde, 0.6f), tarde);
        Faixa(_noite, 1, noite, funda);
        DrawRect(new Rect2(0, 0, _agora * Size.X, Size.Y), new Color(0.1f, 0.08f, 0.06f, 0.5f));
        if (_ataque && Estilo.Icone("oco") is { } oco) DrawTextureRect(oco, new Rect2(_noite * Size.X - 6, 1, 22, 22), false);
        DrawRect(new Rect2(_agora * Size.X - 2, 0, 4, Size.Y), new Color(0, 0, 0, 0.5f));
        DrawRect(new Rect2(_agora * Size.X - 1, 0, 2, Size.Y), new Color("fff6df"));

        void Faixa(float de, float ate, Color a, Color b)
        {
            var (x, fim) = (de * Size.X, ate * Size.X);
            DrawPolygon([new(x, 0), new(fim, 0), new(fim, Size.Y), new(x, Size.Y)], [a, b, b, a]);
        }
    }
}
