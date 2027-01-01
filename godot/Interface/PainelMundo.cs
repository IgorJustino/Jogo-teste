using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>A placa do alto: o nome do mundo, dois botões de cada lado e as estrelas dos marcos. Cada botão abre uma janela.</summary>
public partial class PainelMundo : JanelaViva
{
    private enum Janela { Nenhuma, Colonia, Estoque, Marcos, Invasoes }

    private const float Topo = 124;

    private Colonia _colonia = null!;
    private Catalogos _catalogos = null!;
    private Estoque _estoque = null!;
    private PainelSetores _setores = null!;
    private Action<Vector3> _focar = null!;
    private Janela _janela;
    private Panel _placa = null!, _corpo = null!;
    private Button _nome = null!;
    private readonly Dictionary<Janela, Quadro> _botoes = [];
    private readonly List<Estrela> _estrelas = [];
    private double _espera;
    private int _marco = -1;
    private float _rolado;

    /// <summary>Uma janela do meio abriu: o que estava ali cede o lugar.</summary>
    public event Action? Abriu;
    // Quanto havia no começo do dia, para a coluna "hoje".
    private readonly Dictionary<string, int> _noComeco = [];
    private int _diaContado;

    /// <summary>O espaço entre os botões da placa do mundo.</summary>
    public Control MeioDaPlaca { get; private set; } = null!;
    private Panel _cantoDoNome = null!;

    protected override bool Aberta => _janela != Janela.Nenhuma;
    public bool TemJanela => Aberta;

    public void Iniciar(Colonia colonia, Catalogos catalogos, Estoque estoque, PainelSetores setores, Action<Vector3> focar)
    {
        (_colonia, _catalogos, _estoque, _setores, _focar) = (colonia, catalogos, estoque, setores, focar);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        _placa = Estilo.Painel(this, 786, 6, 348, 50);
        Botao(Janela.Colonia, 6, "gelmo", "Colônia: quem trabalha onde");
        Botao(Janela.Estoque, 48, "posto_armazem", "Estoque: o que há e o que as obras pedem");
        _botoes[Janela.Marcos] = Quadro.Criar(_placa, null, 262, 6, 38, () => Abrir(Janela.Marcos), "Marcos: os objetivos da colônia", claro: true);
        _botoes[Janela.Marcos].Em(new Estrela { Acesa = true }, 4, 4, 30, 30);
        Botao(Janela.Invasoes, 304, "oco", "Invasões e defesa");
        // O meio da placa é dos botões de tempo (PainelTopo); o nome do mundo fica no canto direito do alto.
        MeioDaPlaca = _placa.Em(new Control { MouseFilter = MouseFilterEnum.Ignore }, 90, 5, 168, 40);
        _cantoDoNome = Estilo.Painel(this, 1788, 8, 124, 28);
        _nome = Estilo.Botao(_cantoDoNome, "", 2, 1, 120, 26, Rebatizar, "Nome do mundo: clique para mudar", Colors.Transparent, Colors.Transparent);
        _nome.AddThemeFontSizeOverride("font_size", 15);
        (_nome.ClipText, _nome.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);

        var marcos = colonia.Marcos;
        if (marcos.Count > 0)
        {
            var largura = marcos.Count * 23 + 25;
            var fileira = Estilo.Botao(this, "", 960 - largura / 2f, 58, largura, 26, () => Abrir(Janela.Marcos), "Marcos", Estilo.Leve, Estilo.Traco with { A = 0.35f }, 2);
            for (var i = 0; i < marcos.Count; i++) _estrelas.Add(fileira.Em(new Estrela(), 15 + i * 23, 4, 18, 18));
        }
        _corpo = Estilo.Painel(this, 720, Topo, 480, 200);
        _corpo.AddThemeStyleboxOverride("panel", Estilo.Moldura(Estilo.Fundo with { A = 0.95f }, Estilo.Traco));
        _corpo.Visible = false;
        MostrarPlaca();

        void Botao(Janela janela, float x, string icone, string dica) => _botoes[janela] = Quadro.Criar(_placa, Estilo.Icone(icone), x, 6, 38, () => Abrir(janela), dica, claro: true);
    }

    public void Fechar() => Abrir(Janela.Nenhuma);

    private void Abrir(Janela janela)
    {
        _janela = _janela == janela ? Janela.Nenhuma : janela;
        foreach (var (qual, quadro) in _botoes) quadro.Ligado = qual == _janela;
        _corpo.Visible = Aberta;
        if (Aberta) Abriu?.Invoke();
        _rolado = 0;
        // Começa pelo primeiro marco ainda aberto.
        _marco = Mathf.Min(_colonia.Estrelas, _colonia.Marcos.Count - 1);
        Renovar();
    }

    private void Rebatizar()
    {
        _nome.Visible = false;
        Pecas.Nomear(_cantoDoNome, _colonia.NomeDoMundo, 2, 1, 120, 26, nome =>
        {
            _colonia.BatizarMundo(nome);
            _cantoDoNome.GetChildren().OfType<LineEdit>().ToList().ForEach(c => c.QueueFree());
            _nome.Visible = true;
            MostrarPlaca();
        });
    }

    private void MostrarPlaca()
    {
        _nome.Text = _colonia.NomeDoMundo;
        var acesas = _colonia.Estrelas;
        for (var i = 0; i < _estrelas.Count; i++) _estrelas[i].Acesa = i < acesas;
    }

    public override void _Process(double delta)
    {
        if (_colonia is null) return;
        if ((_espera -= Relogio.Real) <= 0)
        {
            _espera = 0.5;
            MostrarPlaca();
            if (_colonia.Calendario is { } calendario && calendario.Dia != _diaContado)
            {
                _diaContado = calendario.Dia;
                _noComeco.Clear();
                foreach (var tipo in _catalogos.Itens.Todos) _noComeco[tipo.Id] = _estoque.De(tipo.Id);
            }
        }
        base._Process(delta);
    }

    protected override string Resumir() => _janela switch
    {
        Janela.Colonia => $"{_colonia.SemSetor} {_colonia.Gelmos.Count} {_colonia.Camas} {string.Join(" ", Enum.GetValues<Categoria>().Select(_colonia.PrioridadeDe))}" +
            string.Join("|", _colonia.Setores.Select(s => $"{s.Id} {s.Nome} {s.Prioridade} {_setores.Resumo(s) is var r} {r.Gelmos} {r.Feitos}/{r.Total} {r.Parado}")),
        Janela.Estoque => string.Join("|", Pedidos().Select(p => $"{p.Key} {p.Value}")) + string.Join("|", _catalogos.Itens.Todos.Select(i => _estoque.De(i.Id))),
        Janela.Marcos => $"{_marco} " + string.Join("|", _colonia.Marcos.SelectMany(m => m.Objetivos).Select(o => $"{_colonia.Progresso(o)} {_colonia.Cumprido(o)}")),
        _ => $"{(int)(_colonia.Calendario?.SegundosAteProximoAtaque ?? 0)} {_colonia.OndasVencidas} {_colonia.Ocos.Count} {_colonia.Gelmos.Count(_colonia.SoLuta)}",
    };

    protected override void Montar()
    {
        if (_corpo.GetChildren().OfType<ScrollContainer>().FirstOrDefault() is { } antes) _rolado = antes.ScrollVertical;
        Estilo.Esvaziar(_corpo);
        var largura = _janela == Janela.Colonia ? 1060f : 480f;
        (_corpo.Position, _corpo.Size) = (Pecas.LugarDa(_corpo, new Vector2(_janela == Janela.Colonia ? 430 : 720, Topo)), new Vector2(largura, 200));
        var altura = _janela switch { Janela.Colonia => MontarColonia(largura), Janela.Estoque => MontarEstoque(largura), Janela.Marcos => MontarMarcos(largura), _ => MontarInvasoes(largura) };
        _corpo.Size = new Vector2(largura, altura);
    }

    /// <summary>Lista que rola quando não cabe. Devolve onde pôr as linhas; <see cref="Ajustar"/> acerta a altura.</summary>
    private Control Lista(float y, float largura)
    {
        var rolagem = _corpo.Em(new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }, 2, y, largura - 4, 100);
        var lista = new Control { MouseFilter = MouseFilterEnum.Ignore };
        rolagem.AddChild(lista);
        return lista;
    }

    private float Ajustar(Control lista, float altura, float limite)
    {
        var rolagem = lista.GetParent<ScrollContainer>();
        lista.CustomMinimumSize = new Vector2(rolagem.Size.X - 12, altura);
        rolagem.Size = new Vector2(rolagem.Size.X, Mathf.Min(altura, limite));
        rolagem.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, (int)_rolado);
        return rolagem.Position.Y + rolagem.Size.Y;
    }

    // ---- Colônia ----

    private static readonly (Categoria Qual, string Nome, string Icone)[] Rotina =
        [(Categoria.Produzir, "Produzir nas bancadas", "martelo"), (Categoria.Transportar, "Carregar e guardar", "posto_armazem"), (Categoria.Alimento, "Colher comida madura", "batata_geodo"),
        (Categoria.Construir, "Construir", "obras"), (Categoria.Cavar, "Cavar", "cavar"), (Categoria.Cortar, "Cortar", "cortar"), (Categoria.Colher, "Colher", "colher"), (Categoria.Plantar, "Plantar", "plantar")];

    private float MontarColonia(float largura)
    {
        var casulos = _colonia.Postos.Count(p => p.Crescido is not null);
        var y = Pecas.Titulo(_corpo, largura, Estilo.Icone("gelmo"), "Colônia: quem trabalha onde", Fechar,
            $"{_colonia.Gelmos.Count} Gelmos, {_colonia.SemSetor} sem setor, {_colonia.Camas} {(_colonia.Camas == 1 ? "cama" : "camas")}" + (casulos > 0 ? $", {casulos} em casulo" : ""));
        void Cabeca(string texto, float x) => Estilo.Texto(_corpo, texto, x, y, 200, 30, 14, Estilo.Fraca);
        Cabeca("Setor", 14); Cabeca("Prioridade", 300); Cabeca("Gelmos", 510); Cabeca("Andamento", 630); Cabeca("Aviso", 830);
        y += 30;
        var lista = Lista(y, largura);
        var h = 0f;
        foreach (var setor in _colonia.Setores)
        {
            var r = _setores.Resumo(setor);
            Pecas.Risco(lista, h, largura);
            var nome = Estilo.Botao(lista, "", 6, h + 3, 280, 36, () => { Fechar(); _setores.Abrir(setor); }, "Abrir o setor", Colors.Transparent, Colors.Transparent);
            Estilo.Figura(nome, Estilo.Icone(setor.Tipo switch { TipoSetor.Obras => "obras", TipoSetor.Escavacao => "buraco", TipoSetor.Mineracao => setor.Molde is null ? "cavar" : "tunel", TipoSetor.Derrubada => "cortar", TipoSetor.Colheita => "colher", _ => "plantar" }), 6, 5, 26);
            Pecas.Marca(nome, setor, 42, 12);
            Estilo.Texto(nome, setor.Nome, 63, 0, 212, 36).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            Pecas.Prioridades(lista, 298, h + 7, 180, 28, setor.Prioridade, p => { _colonia.DefinirPrioridade(setor, p); Renovar(); });
            Pecas.MaisOuMenos(lista, 508, h + 7, r.Gelmos, r.Gelmos > 0 ? () => { _colonia.Dispensar(setor); Contar(); } : null, _colonia.SemSetor > 0 ? () => { _colonia.Designar(setor); Contar(); } : null, "Gelmos deste setor");
            Pecas.Barra(lista, 628, h + 18, 130, 7, r.Andamento, setor.Prioridade == Prioridade.Parada);
            Estilo.Texto(lista, $"{(int)(r.Andamento * 100)}%", 764, h, 46, 42, 14, Estilo.Fraca);
            var aviso = r.Total == 0 ? "Vazio" : r.Feitos == r.Total ? "Terminado" : r.Parado == Motivo.Nenhum ? "" : r.Parado == Motivo.Pausada ? "Interrompido por você" : Pecas.Maiuscula(r.Parado.Texto());
            var texto = Estilo.Texto(lista, aviso, 828, h, 212, 42, 15, r.Total > 0 && r.Feitos == r.Total ? Estilo.Verde : Estilo.Alerta);
            (texto.TextOverrunBehavior, texto.TooltipText, texto.MouseFilter) = (TextServer.OverrunBehavior.TrimEllipsis, aviso, MouseFilterEnum.Pass);
            h += 42;
        }
        if (_colonia.Setores.Count == 0)
        {
            Estilo.Texto(lista, "Nenhum setor ainda. O primeiro nasce quando você marcar algo no mapa.", 12, h, largura - 24, 42, 15, Estilo.Fraca);
            h += 42;
        }
        Pecas.Risco(lista, h, largura);
        Estilo.Texto(lista, "Serviço de rotina, que não pertence a nenhum setor", 12, h + 4, 500, 26, 14, Estilo.Fraca);
        h += 30;
        foreach (var (qual, nome, icone) in Rotina)
        {
            var atual = _colonia.PrioridadeDe(qual);
            // As outras só aparecem se uma partida antiga as deixou paradas, para o jogador poder religar.
            if (qual is not (Categoria.Produzir or Categoria.Transportar or Categoria.Alimento) && atual != Prioridade.Parada) continue;
            Estilo.Figura(lista, Estilo.Icone(icone), 12, h + 7, 26);
            Estilo.Texto(lista, nome, 48, h, 240, 42);
            Pecas.Prioridades(lista, 298, h + 7, 180, 28, atual, p => { _colonia.DefinirPrioridade(qual, p); Renovar(); });
            h += 42;
        }
        y = Ajustar(lista, h, 760);
        Pecas.Risco(_corpo, y, largura);
        Estilo.Figura(_corpo, Estilo.Icone("descanso"), 12, y + 8, 24);
        Estilo.Texto(_corpo, "Quem está sem setor pega o serviço mais perto, na ordem das prioridades.", 46, y, largura - 60, 40, 15, Estilo.Fraca);
        return y + 42;
    }

    private void Contar()
    {
        _setores.Atualizar();
        Renovar();
    }

    // ---- Estoque ----

    /// <summary>O que ainda falta entregar nas obras marcadas.</summary>
    private Dictionary<string, int> Pedidos()
    {
        var pedidos = new Dictionary<string, int>();
        foreach (var setor in _colonia.Setores)
            foreach (var (item, (ha, total)) in _setores.Resumo(setor).Materiais)
                if (total > ha) pedidos[item] = pedidos.GetValueOrDefault(item) + total - ha;
        return pedidos;
    }

    private float MontarEstoque(float largura)
    {
        var y = Pecas.Titulo(_corpo, largura, Estilo.Icone("posto_armazem"), "Estoque", Fechar);
        void Numero(Control pai, string texto, float x, float topo, float altura, int tamanho, Color cor) => Estilo.Texto(pai, texto, x - 90, topo, 90, altura, tamanho, cor, HorizontalAlignment.Right);
        Estilo.Texto(_corpo, "Material", 14, y, 150, 30, 14, Estilo.Fraca);
        Numero(_corpo, "Tem", 266, y, 30, 14, Estilo.Fraca); Numero(_corpo, "Hoje", 340, y, 30, 14, Estilo.Fraca); Numero(_corpo, "Obras pedem", 458, y, 30, 14, Estilo.Fraca);
        y += 30;
        var lista = Lista(y, largura);
        var pedidos = Pedidos();
        var h = 0f;
        foreach (var tipo in _catalogos.Itens.Todos)
        {
            int ha = _estoque.De(tipo.Id), pede = pedidos.GetValueOrDefault(tipo.Id), hoje = ha - _noComeco.GetValueOrDefault(tipo.Id);
            if (ha == 0 && pede == 0 && hoje == 0) continue;
            Pecas.Risco(lista, h, largura);
            Estilo.Figura(lista, Estilo.Icone(tipo.Id), 12, h + 4, 26);
            Estilo.Texto(lista, Pecas.Maiuscula(tipo.Nome), 48, h, 160, 34, 15).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            Numero(lista, ha.ToString(), 264, h, 34, 16, Estilo.Tinta);
            if (hoje != 0) Numero(lista, (hoje > 0 ? "+" : "−") + Math.Abs(hoje), 338, h, 34, 15, hoje > 0 ? Estilo.Verde : Estilo.Perigo);
            if (pede > 0) Numero(lista, pede.ToString(), 456, h, 34, 15, pede > ha ? Estilo.Perigo : Estilo.Fraca);
            h += 34;
        }
        return Ajustar(lista, h, 760) + 4;
    }

    // ---- Marcos ----

    private float MontarMarcos(float largura)
    {
        var marcos = _colonia.Marcos;
        if (marcos.Count == 0) return Pecas.Titulo(_corpo, largura, null, "Marcos", Fechar) + 10;
        _corpo.Em(new ColorRect { Color = new Color("5a402d80"), MouseFilter = MouseFilterEnum.Ignore }, 2, 2, largura - 4, 78);
        Estilo.Botao(_corpo, "", largura - 36, 7, 26, 26, Fechar, "Fechar (Esc)", Colors.Transparent, Colors.Transparent).Em(new Simbolo("x"), 4, 4, 18, 18);
        var passo = (largura - 48) / marcos.Count;
        for (var i = 0; i < marcos.Count; i++)
        {
            var qual = i;
            var botao = Estilo.Botao(_corpo, "", 8 + i * passo, 6, passo, 72, () => { _marco = qual; Renovar(); }, "", Colors.Transparent, Colors.Transparent);
            botao.Em(new Estrela { Acesa = i < _colonia.Estrelas, Destaque = i == _marco }, (passo - 40) / 2, 4, 40, 40);
            Estilo.Texto(botao, marcos[i].Nome, 0, 46, passo, 22, 14, i == _marco ? Estilo.Alerta : Estilo.Fraca, HorizontalAlignment.Center);
        }
        Pecas.Risco(_corpo, 80, largura);
        var marco = marcos[_marco];
        Estilo.Texto(_corpo, marco.Nome, 14, 86, 260, 34, 19);
        Estilo.Texto(_corpo, $"{marco.Objetivos.Count(_colonia.Cumprido)} de {marco.Objetivos.Length} feitos", largura - 214, 86, 200, 34, 15, Estilo.Fraca, HorizontalAlignment.Right);
        var y = 122f;
        foreach (var objetivo in marco.Objetivos)
        {
            var feito = _colonia.Cumprido(objetivo);
            var ha = feito ? objetivo.Quanto : Math.Min(objetivo.Quanto, _colonia.Progresso(objetivo));
            Estilo.Figura(_corpo, Estilo.Icone(objetivo.Icone), 14, y + 5, 30);
            Estilo.Texto(_corpo, objetivo.Texto, 54, y + 2, 310, 26);
            if (feito) _corpo.Em(new Simbolo("ok") { Cor = Estilo.Verde }, largura - 32, y + 6, 18, 18);
            else Estilo.Texto(_corpo, $"{ha} de {objetivo.Quanto}", largura - 124, y + 2, 110, 26, 14, Estilo.Fraca, HorizontalAlignment.Right);
            Pecas.Barra(_corpo, 54, y + 31, largura - 68, 5, ha / (float)objetivo.Quanto);
            y += 44;
        }
        if (_marco > _colonia.Estrelas)
        {
            Estilo.Texto(_corpo, "A estrela acende depois das anteriores.", 14, y, largura - 28, 28, 14, Estilo.Fraca);
            y += 28;
        }
        return y + 10;
    }

    // ---- Invasões ----

    private float MontarInvasoes(float largura)
    {
        var meta = _colonia.ProximaMeta;
        var y = Pecas.Titulo(_corpo, largura, Estilo.Icone("oco"), "Invasões", Fechar, _colonia.OndasVencidas == 0 && meta is null ? "" : $"{_colonia.OndasVencidas} vencidas" + (meta is { } ate ? $" de {ate}" : "")) + 10;
        if (_colonia.Calendario is { } calendario)
        {
            var falta = (int)Math.Ceiling(calendario.SegundosAteProximoAtaque);
            Estilo.Figura(_corpo, Estilo.Icone("ampulheta"), 14, y, 28);
            Estilo.Texto(_corpo, $"A próxima chega em {falta / 60}:{falta % 60:00}", 52, y, 290, 28, 18);
            var onda = _colonia.OndaAtual is { Cancelada: false } o && o.Noite >= calendario.Dia ? o : null;
            if (onda is { Entradas.Count: > 0 }) Pecas.Botao(_corpo, "Ver de onde", "mira", largura - 136, y, () => _focar(VisualColonia.ParaGodot(onda.Entradas[0].Celula.Centro)), "Levar a câmera até a entrada", largura: 122);
            y += 34;
            var quem = "Vem aí: " + PainelInvasao.QuemVem(_colonia, calendario.ProximaNoiteDeAtaque) +
                (onda is null ? "." : ", por " + string.Join(" e ", onda.Entradas.Select(e => e.Borda.ToString().ToLowerInvariant())) + ".");
            var texto = Estilo.Texto(_corpo, _colonia.Ocos.Count > 0 ? $"{_colonia.Ocos.Count} {(_colonia.Ocos.Count == 1 ? "inimigo" : "inimigos")} no mapa agora." : quem, 14, y, largura - 28, 44, 15, Estilo.Fraca);
            (texto.AutowrapMode, texto.VerticalAlignment) = (TextServer.AutowrapMode.WordSmart, VerticalAlignment.Top);
            texto.Size = new Vector2(largura - 28, 44);
            y += 50;
        }
        Pecas.Risco(_corpo, y, largura);
        Estilo.Texto(_corpo, "Sua defesa", 12, y + 6, 200, 20, 14, Estilo.Fraca);
        y += 28;
        var sentinelas = _colonia.Postos.Where(p => p.Pronto && p.Tipo.Sentinela is not null).ToList();
        Linha("espada", "Gelmos equipados", _colonia.Gelmos.Count(_colonia.SoLuta));
        Linha("posto_sentinela", "Sentinelas de cristal", sentinelas.Count);
        Linha("flecha_pedra", "Flechas guardadas", _catalogos.Itens.Todos.Where(i => i.Flecha > 0f).Sum(i => _estoque.De(i.Id)));
        return y + 6;

        void Linha(string icone, string nome, int quantos)
        {
            Estilo.Figura(_corpo, Estilo.Icone(icone), 12, y + 3, 24);
            Estilo.Texto(_corpo, nome, 44, y, 300, 30, 15);
            Estilo.Texto(_corpo, quantos.ToString(), largura - 112, y, 100, 30, 16, lado: HorizontalAlignment.Right);
            y += 30;
        }
    }
}
