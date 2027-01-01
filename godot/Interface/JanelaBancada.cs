using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// Janela do posto clicado: o que entra e sai, os conjuntos, as peças e a fila, uma peça por quadro, na ordem em que
/// será feita. O mapa continua livre atrás dela.
/// </summary>
public partial class JanelaBancada : JanelaViva
{
    private const float Largura = 620, Chao = 978, Lado = 58, Passo = 65;
    private const int PorLinha = 9, MaisNaFila = 18;
    // Uma cor por conjunto na fila, para se ver onde um acaba e o outro começa.
    private static readonly Color[] CoresDosConjuntos = [new("ffad4a"), new("8fd0ff"), new("bfe07a"), new("dcbcff")];

    private Colonia _colonia = null!;
    private CatalogoItens _itens = null!;
    private Estoque _estoque = null!;
    private Action<Vector3> _focar = null!;
    // Na bancada de duas metades, a janela é uma só: _posto é a metade da opção escolhida.
    private Posto? _posto, _principal;
    private int _escolha;
    private string _aba = "";
    private Panel _corpo = null!;
    private Label _custo = null!;
    private readonly List<(ColorRect Barra, Posto Dono, float Largura)> _avancos = [];

    /// <summary>O posto que a janela mostra, ou null se está fechada.</summary>
    public Posto? Atual => Visible ? _principal : null;

    protected override bool Aberta => Visible;

    /// <summary>Tem algo a mostrar: produz, ou ainda está sendo montado. A obra se vê na ficha dela.</summary>
    public static bool Serve(Posto posto) => posto.Tipo.Porta is null && !posto.Tipo.Fixo && (posto.Tipo.Opcoes.Count > 0 || !posto.Pronto);

    public void Iniciar(Colonia colonia, CatalogoItens itens, Estoque estoque, Action<Vector3> focar)
    {
        (_colonia, _itens, _estoque, _focar, Visible) = (colonia, itens, estoque, focar, false);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Fechar() => Visible = false;

    public void Mostrar(Posto posto)
    {
        _principal = posto.Principal ?? posto;
        (_posto, _escolha, Visible) = (_principal, _principal.Escolhida, true);
        _aba = _principal.Tipo.Opcoes.Count > 0 ? Aba(_principal.Tipo.Opcoes[_escolha]) : "";
        Montar();
        Renovar();
    }

    private IEnumerable<Posto> Metades => _principal!.Ala is { } ala ? [_principal, ala] : [_principal!];

    private static string Aba(Receita receita) => receita.Aba ?? "Outros";
    // Do primeiro metal ao último; as abas de um mod vêm depois.
    private static int Ordem(string aba) => Array.IndexOf(["Cobre", "Ferro", "Bronze", "Trilhos"], aba) is >= 0 and var i ? i : 99;

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (_principal is null || !_colonia.Postos.Contains(_principal) || !Serve(_principal))
        {
            Fechar();
            return;
        }
        base._Process(delta);
        foreach (var (barra, dono, largura) in _avancos)
        {
            var emCurso = dono.Receita;
            var feito = dono.Crescimento;
            foreach (var g in _colonia.Gelmos)
                if (g.Trabalhando && g.Tarefa is { Tipo: TipoTarefa.Produzir } tarefa && tarefa.Posto == dono && emCurso.Segundos > 0) feito = Mathf.Min(1f, g.Trabalho / emCurso.Segundos);
            barra.Size = new Vector2(largura * feito, barra.Size.Y);
        }
    }

    protected override string Resumir()
    {
        var texto = new StringBuilder().Append(_principal!.Id).Append(_aba).Append(_escolha).Append(_posto!.Id);
        foreach (var dono in Metades)
        {
            texto.Append($"|{dono.Pronto} {dono.Escolhida} {dono.PorFila} {dono.Repetir} {dono.Urgente} {Estado(dono)}");
            foreach (var p in dono.Encomendas) texto.Append($" {p.Receita}x{p.Restante}.{p.Lote}");
            foreach (var c in dono.Entradas) if (_colonia.ItemEm(c) is { } monte) texto.Append($" {monte.Tipo}{monte.Quantidade}");
        }
        return texto.ToString();
    }

    protected override void Montar()
    {
        if (_principal is not { } posto || _posto is not { } metade) return;
        Estilo.Esvaziar(this);
        _avancos.Clear();
        _corpo = Estilo.Painel(this, 0, 0, Largura, 200);
        _corpo.AddThemeStyleboxOverride("panel", Estilo.Moldura(new Color(0.118f, 0.098f, 0.082f, 0.96f), Estilo.Traco));
        var y = Titulo(posto);

        var opcoes = Metades.SelectMany(d => Enumerable.Range(0, d.Tipo.Opcoes.Count).Select(i => (Dono: d, Receita: i)))
            .Where(o => !SemFim(o.Dono.Tipo.Opcoes[o.Receita])).ToList();
        var abas = opcoes.Select(o => Aba(o.Dono.Tipo.Opcoes[o.Receita])).Distinct().OrderBy(Ordem).ToList();
        if (abas.Count > 1)
        {
            var larga = (Largura - 32) / abas.Count;
            for (var i = 0; i < abas.Count; i++)
            {
                var nome = abas[i];
                var pedidos = Metades.Sum(d => d.Encomendas.Where(p => Aba(d.Tipo.Opcoes[p.Receita]) == nome).Sum(p => p.Restante));
                var botao = Estilo.Botao(_corpo, pedidos > 0 ? $"{nome} ({pedidos})" : nome, 20 + i * larga, y, larga - 8, 40, () => { _aba = nome; Renovar(); },
                    fundo: nome == _aba ? new Color("6b4a30") : new Color("2b221b"), traco: nome == _aba ? Estilo.Laranja : null, linha: nome == _aba ? 2 : 1);
                botao.AddThemeFontSizeOverride("font_size", 19);
            }
            opcoes = [.. opcoes.Where(o => Aba(o.Dono.Tipo.Opcoes[o.Receita]) == _aba)];
            y += 48;
        }

        y = Receita(metade, y);
        var fila = posto.Tipo.SobEncomenda || Colonia.AceitaFila(posto.Tipo);
        if (fila)
        {
            y = Conjuntos(posto, abas.Count > 1, y);
            y = Opcoes(opcoes, y);
            y = Fila(y);
        }
        y = Rodape(posto, metade, fila, y);

        _corpo.Size = new Vector2(Largura, y);
        (Position, Size) = (new Vector2((1920 - Largura) / 2, Chao - y), new Vector2(Largura, y));
    }

    private float Titulo(Posto posto)
    {
        _corpo.Em(new ColorRect { Color = new Color(0, 0, 0, 0.35f), MouseFilter = MouseFilterEnum.Ignore }, 2, 2, Largura - 4, 52);
        Estilo.Figura(_corpo, Estilo.Icone(posto.Tipo.Id, "posto_"), 12, 6, 44);
        Estilo.Texto(_corpo, Pecas.Maiuscula(posto.Tipo.Nome), 66, 2, 420, 52, 25);
        Estilo.Botao(_corpo, "", Largura - 96, 9, 38, 38, () => _focar(Meio(posto)), "Levar a câmera até aqui", Colors.Transparent, Colors.Transparent)
            .Em(new TextureRect { Texture = Estilo.Icone("olho"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, TextureFilter = TextureFilterEnum.LinearWithMipmaps, MouseFilter = MouseFilterEnum.Ignore }, 3, 3, 32, 32);
        Estilo.Botao(_corpo, "", Largura - 50, 9, 38, 38, Fechar, "Fechar (Esc)", Colors.Transparent, Colors.Transparent).Em(new Simbolo("x"), 7, 7, 24, 24);
        return 64;
    }

    private Receita ReceitaVista(Posto posto) => !posto.Pronto && posto.Tipo.Opcoes.Count == 0 || !posto.Pronto && !Colonia.AceitaFila(posto.Tipo) ? posto.Receita
        : posto.Encomendas.Count > 0 ? posto.Tipo.Opcoes[posto.Encomendas[0].Receita]
        : Vista(posto, posto.PorFila ? _escolha : posto.Escolhida);

    // A flecha sem fim não se encomenda: sem fila, a janela mostra a primeira receita que faz sentido.
    private bool SemFim(Receita receita) => receita.Sai is { } sai && _itens[sai].SemFim;

    private Receita Vista(Posto posto, int escolha) =>
        SemFim(posto.Tipo.Opcoes[escolha]) ? posto.Tipo.Opcoes.First(r => !SemFim(r)) : posto.Tipo.Opcoes[escolha];

    /// <summary>O que entra, o quanto já chegou e o que sai.</summary>
    private float Receita(Posto posto, float y)
    {
        var receita = ReceitaVista(posto);
        var x = 24f;
        foreach (var (item, precisa) in receita.Entra)
        {
            Quadro.Criar(_corpo, Estilo.Icone(item), x, y, 72, null, Pecas.Maiuscula(_itens[item].Nome));
            var ha = 0;
            foreach (var c in posto.Entradas) if (_colonia.ItemEm(c) is { } monte && monte.Tipo == item) ha += monte.Quantidade;
            Estilo.Texto(_corpo, $"{ha} de {precisa}", x - 10, y + 74, 92, 26, 18, ha >= precisa ? Estilo.Verde : Estilo.Tinta, HorizontalAlignment.Center);
            x += 86;
        }
        var largura = Mathf.Min(Largura - 130 - x, 120);
        Avanco(posto, x + 8, y + 30, largura, 12);
        Quadro.Criar(_corpo, posto.Pronto || Colonia.AceitaFila(posto.Tipo) ? IconeDaSaida(receita) : Estilo.Icone(posto.Tipo.Id, "posto_"), Largura - 96, y, 72, null,
            posto.Pronto ? Descrever(receita) : receita.Acao).Ligado = true;
        if (receita.Sai is not null && (posto.Pronto || Colonia.AceitaFila(posto.Tipo))) Estilo.Texto(_corpo, $"faz {receita.Quantidade}", Largura - 110, y + 74, 100, 26, 18, Estilo.Fraca, HorizontalAlignment.Center);
        return y + 108;
    }

    private void Avanco(Posto dono, float x, float y, float largura, float altura)
    {
        _corpo.Em(new ColorRect { Color = new Color(0.06f, 0.05f, 0.04f), MouseFilter = MouseFilterEnum.Ignore }, x - 1, y - 1, largura + 2, altura + 2);
        _avancos.Add((_corpo.Em(new ColorRect { Color = Estilo.Laranja, MouseFilter = MouseFilterEnum.Ignore }, x, y, 0, altura), dono, largura));
    }

    private float Conjuntos(Posto posto, bool comAbas, float y)
    {
        var conjuntos = (posto.Tipo.Conjuntos ?? []).Where(c => !comAbas || (c.Aba ?? "Outros") == _aba).ToList();
        if (conjuntos.Count == 0) return y;
        Estilo.Texto(_corpo, "Conjuntos completos", 20, y, 300, 28, 18, Estilo.Fraca);
        y += 32;
        var x = 20f;
        foreach (var conjunto in conjuntos)
        {
            var custo = Custo(posto, conjunto);
            var botao = Quadro.Criar(_corpo, null, x, y, 112, () => { _colonia.EncomendarConjunto(posto, conjunto); Renovar(); }, custo);
            botao.Size = new Vector2(112, 128);
            for (var i = 0; i < conjunto.Pecas.Length && i < 4; i++) Estilo.Figura(botao, Estilo.Icone(conjunto.Pecas[i]), 8 + i % 2 * 50, 6 + i / 2 * 48, 46);
            Estilo.Texto(botao, conjunto.Nome, 0, 100, 112, 26, 17, lado: HorizontalAlignment.Center);
            botao.MouseEntered += () => _custo.Text = custo;
            x += 124;
        }
        _custo = Estilo.Texto(_corpo, Custo(posto, conjuntos[0]), x + 8, y, Largura - x - 24, 128, 16, Estilo.Fraca);
        _custo.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        // O rótulo se alarga para caber o texto antes de quebrar linhas; agora volta à largura certa.
        _custo.Size = new Vector2(Largura - x - 24, 128);
        return y + 140;
    }

    private string Custo(Posto posto, Conjunto conjunto)
    {
        var total = new Dictionary<string, int>();
        var segundos = 0f;
        foreach (var peca in conjunto.Pecas)
        {
            var receita = posto.Tipo.Opcoes.First(r => r.Sai == peca);
            segundos += receita.Segundos;
            foreach (var (item, quantos) in receita.Entra) total[item] = total.GetValueOrDefault(item) + quantos;
        }
        return $"{conjunto.Nome} ({conjunto.Pecas.Length} peças, {segundos:0} s)\n"
            // Dois materiais por linha: o conjunto do arqueiro gasta seis.
            + string.Join("\n", total.Select(t => $"{t.Value} {_itens[t.Key].Nome} (tem {_estoque.De(t.Key)})").Chunk(total.Count > 3 ? 2 : 1).Select(linha => string.Join("  ·  ", linha)));
    }

    /// <summary>Cada clique soma uma peça na fila; o botão direito tira a última daquele tipo.</summary>
    private float Opcoes(List<(Posto Dono, int Receita)> opcoes, float y)
    {
        Estilo.Texto(_corpo, "Fazer · clique soma 1, botão direito tira 1", 20, y, Largura - 40, 28, 18, Estilo.Fraca);
        y += 34;
        for (var i = 0; i < opcoes.Count; i++)
        {
            var (dono, qual) = opcoes[i];
            var receita = dono.Tipo.Opcoes[qual];
            var quadro = Quadro.Criar(_corpo, IconeDaSaida(receita), 20 + i % PorLinha * Passo, y + i / PorLinha * Passo, Lado, () =>
            {
                (_posto, _escolha) = (dono, qual);
                _colonia.Pedir(dono, qual);
                Renovar();
            }, Descrever(receita));
            AoBotaoDireito(quadro, () =>
            {
                if (dono.Encomendas.LastOrDefault(p => p.Receita == qual) is { } pedido) _colonia.TirarPeca(dono, pedido);
            });
            var pedidos = dono.Encomendas.Where(p => p.Receita == qual).Sum(p => p.Restante);
            quadro.Ligado = dono.PorFila ? pedidos > 0 : dono.Escolhida == qual;
            if (pedidos > 0) Selo(quadro, pedidos.ToString());
        }
        return y + (opcoes.Count + PorLinha - 1) / PorLinha * Passo + 4;
    }

    private static void Selo(Control quadro, string numero)
    {
        var selo = Estilo.Painel(quadro, Lado - 20, -9, 30, 26);
        selo.MouseFilter = MouseFilterEnum.Ignore;
        var bolinha = Estilo.Moldura(Estilo.Laranja, new Color("1a1410"), 1);
        bolinha.SetCornerRadiusAll(13);
        selo.AddThemeStyleboxOverride("panel", bolinha);
        Estilo.Texto(selo, numero, 0, 0, 30, 26, 17, new Color("1e1915"), HorizontalAlignment.Center);
    }

    private void AoBotaoDireito(Control quadro, Action acao) => quadro.GuiInput += evento =>
    {
        if (evento is not InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: false }) return;
        acao();
        Renovar();
    };

    /// <summary>A fila, uma peça por quadro. Na bancada de duas metades, uma fileira para cada.</summary>
    private float Fila(float y)
    {
        var metades = Metades.ToList();
        foreach (var dono in metades)
        {
            var titulo = metades.Count == 1 ? "Fila · feita nesta ordem" : dono.Principal is null ? "Fila das armas" : "Fila das flechas";
            Estilo.Texto(_corpo, titulo, 20, y, Largura - 40, 28, 18, Estilo.Fraca);
            y += 34;
            if (!dono.PorFila)
            {
                // Sem pedido nenhum, faz sempre a mesma coisa.
                var quadro = Quadro.Criar(_corpo, IconeDaSaida(dono.Tipo.Opcoes[dono.Escolhida]), 20, y, Lado, null, "Sem parar, enquanto houver material");
                Selo(quadro, "∞");
                y += Lado + 22;
                continue;
            }
            var pecas = dono.Encomendas.SelectMany(p => Enumerable.Repeat(p, p.Restante)).ToList();
            var linhas = Mathf.Clamp((pecas.Count + PorLinha - 1) / PorLinha, 1, MaisNaFila / PorLinha);
            var cabem = linhas * PorLinha;
            for (var i = 0; i < cabem; i++)
            {
                var (x, alto) = (20 + i % PorLinha * Passo, y + i / PorLinha * (Lado + 22));
                if (i >= pecas.Count)
                {
                    Estilo.Painel(_corpo, x, alto, Lado, Lado, true);
                    continue;
                }
                var pedido = pecas[i];
                var receita = dono.Tipo.Opcoes[pedido.Receita];
                if (i == cabem - 1 && pecas.Count > cabem)
                {
                    var resto = Estilo.Painel(_corpo, x, alto, Lado, Lado, true);
                    Estilo.Texto(resto, $"+{pecas.Count - cabem + 1}", 0, 0, Lado, Lado, 20, lado: HorizontalAlignment.Center);
                    continue;
                }
                var quadro = Quadro.Criar(_corpo, IconeDaSaida(receita), x, alto, Lado, () => { _colonia.TirarPeca(dono, pedido); Renovar(); },
                    $"{Pecas.Maiuscula(_itens[receita.Sai!].Nome)}{(pedido.Conjunto is null ? "" : $" · {pedido.Conjunto}")}\nClique para tirar da fila");
                quadro.Ligado = i == 0;
                Estilo.Texto(quadro, (i + 1).ToString(), 4, 0, 30, 18, 13, Estilo.Fraca);
                if (i == 0) Avanco(dono, x, alto + Lado + 3, Lado, 5);
                if (pedido.Lote > 0)
                {
                    var cor = CoresDosConjuntos[pedido.Lote % CoresDosConjuntos.Length];
                    var comeca = i % PorLinha == 0 || pecas[i - 1].Lote != pedido.Lote;
                    var segue = i % PorLinha < PorLinha - 1 && i + 1 < pecas.Count && pecas[i + 1].Lote == pedido.Lote;
                    _corpo.Em(new ColorRect { Color = cor, MouseFilter = MouseFilterEnum.Ignore }, x, alto + Lado + 10, segue ? Passo : Lado, 4);
                    if (comeca) Estilo.Texto(_corpo, pedido.Conjunto!, x, alto + Lado + 12, 140, 18, 14, cor);
                }
            }
            y += linhas * (Lado + 22) + 10;
        }
        return y;
    }

    private float Rodape(Posto posto, Posto metade, bool fila, float y)
    {
        var urgente = Quadro.Criar(_corpo, Estilo.Icone("urgente"), 20, y, 48, () => { _colonia.DefinirUrgencia(posto, !posto.Urgente); Renovar(); }, "Urgente: passa este posto na frente");
        urgente.Ligado = posto.Urgente;
        var estado = Estilo.Texto(_corpo, Estado(metade), 80, y, fila ? Largura - 380 : Largura - 100, 48, 17,
            metade.Impedimento != Motivo.Nenhum || (metade.Falta is not null && metade.Crescido is null) ? Estilo.Alerta : Estilo.Fraca);
        (estado.TextOverrunBehavior, estado.MouseFilter, estado.TooltipText) = (TextServer.OverrunBehavior.TrimEllipsis, MouseFilterEnum.Stop, estado.Text);
        if (fila)
        {
            var repete = Metades.All(d => !d.PorFila || d.Repetir);
            var botao = Estilo.Botao(_corpo, "↻ Repetir", Largura - 288, y, 150, 48, () =>
            {
                foreach (var dono in Metades) _colonia.DefinirRepetir(dono, !repete || (dono.PorFila && dono.Encomendas.Count == 0));
                Renovar();
            }, "A peça pronta volta para o fim da fila", repete ? new Color("8a5118") : null, repete ? Estilo.Laranja : null, repete ? 2 : 1);
            botao.AddThemeFontSizeOverride("font_size", 19);
            Estilo.Botao(_corpo, "Limpar", Largura - 128, y, 108, 48, () =>
            {
                foreach (var dono in Metades) _colonia.LimparFila(dono);
                Renovar();
            }, "Esvaziar a fila").AddThemeFontSizeOverride("font_size", 19);
        }
        return y + 62;
    }

    private static Texture2D? IconeDaSaida(Receita receita) => Estilo.Icone(receita.Sai ?? "gelmo");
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
            if (e.Tiro is { } tiro) efeitos.Add($"alcance {tiro.Alcance:0} blocos, um tiro a cada {tiro.Intervalo:0.#} s, leva {tiro.Aljava} flechas especiais (a de pedra não acaba)" + (tiro.Forca != 1f ? $", {tiro.Forca:0.#}x o dano da flecha" : "") + (tiro.Atravessa > 0f ? ", atravessa o primeiro inimigo" : ""));
            if (e.Lentidao > 0f) efeitos.Add($"anda {e.Lentidao * 100f:0.##}% mais devagar");
        }
        if (_itens[sai].Flecha > 0f) efeitos.Add($"dano {_itens[sai].Flecha:0.#}");
        return $"{Pecas.Maiuscula(_itens[sai].Nome)}{(receita.Quantidade > 1 ? $" ({receita.Quantidade})" : "")}, {receita.Segundos:0} s\n{entra}" + (efeitos.Count > 0 ? "\n" + string.Join(", ", efeitos) : "");
    }

    private string Estado(Posto posto) =>
        posto.Crescido is not null ? $"crescendo, {posto.Crescimento * 100:0}%"
        : posto.Impedimento != Motivo.Nenhum ? posto.Impedimento.Texto()
        : posto.EmUso ? posto.Receita.Acao
        : posto.Falta is { } falta ? $"falta {_itens[falta.Tipo].Nome} ({falta.Quantidade})"
        : posto.Pronto && posto.PorFila && posto.Encomendas.Count == 0 ? "sem pedidos"
        : "esperando um Gelmo";
}
