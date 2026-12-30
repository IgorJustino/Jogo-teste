using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// Barra de baixo. Cada botão é uma ordem ou um grupo de tipos, que abre em outra fileira.
/// As ordens são textos: "cavar", "forma:base:duplo", "posto:base:cama". Quem as cumpre são os Controles.
/// </summary>
public partial class BarraDeOrdens : Control
{
    private const float Lado = 50, Passo = 54;

    private sealed record Botao(string Nome, string Icone, string Tecla, string[] Ordens, string Dica);

    private static readonly Dictionary<string, string> Teclas = new()
    {
        ["colher"] = "G", ["batata"] = "J", ["plantar"] = "H", ["ponte"] = "K", ["posto:base:serraria"] = "F7", ["posto:base:bancada"] = "N", ["posto:base:fornalha"] = "M",
        ["posto:base:armeiro"] = "F2", ["posto:base:cama"] = "Y", ["posto:base:casulo"] = "I", ["posto:base:fogueira"] = "L",
    };

    private static readonly Dictionary<string, string> Textos = new()
    {
        ["colher"] = "Fibra de capim e arbustos.", ["batata"] = "Batata-geodo selvagem. A plantada é colhida sozinha.",
        ["plantar"] = "Carvalho no vale, pinheiro no alto.", ["plantar_batata"] = "Terra livre a até 6 blocos da água. Gasta 1 batata por pé.",
        ["ponte"] = "Ligue dois pontos firmes. O custo depende do comprimento.",
        ["forma:base:duplo"] = "A pedra padrão: 2 de largura e 1 de altura.", ["forma:base:inteiro"] = "Muro de cubos. R e F mudam a altura.",
        ["forma:base:escada"] = "Arraste no sentido da subida para fazer um lance.", ["forma:base:meio_arco"] = "Dois, de frente um para o outro, fecham um arco.",
        ["forma:base:coluna"] = "Sustenta o que fica em cima e deixa passagem dos lados.", ["forma:base:ameia"] = "Protege quem fica no alto do muro.",
        ["forma:base:ameia_dupla"] = "Duas ameias numa pedra só.", ["forma:base:ameia_canto"] = "Fecha a quina do muro.",
        ["forma:base:parapeito"] = "Mureta fina para a beira de um piso.", ["forma:base:mao_francesa"] = "Apoia um piso que avança para fora do muro.",
        ["posto:base:estrado"] = "Guarda cascalho e pedra. Não custa nada.", ["posto:base:armazem"] = "Quatro caixas: cascalho, ferro, cobre e folhas.",
        ["posto:base:deposito_madeira"] = "Guarda toras e tábuas.", ["posto:base:serraria"] = "Serra cada tora em 4 tábuas.", ["posto:base:bancada"] = "Trança folhas em corda ou tece pano.",
        ["posto:base:fornalha"] = "Funde minério em barras. Dois lado a lado viram um forno grande.", ["posto:base:fundicao"] = "Metade do minério por barra. Tem estoque e abrigo próprios.",
        ["posto:base:estrado_barras"] = "Guarda 32 barras de ferro e 32 de cobre.", ["posto:base:armeiro"] = "Faz espada, escudo, capacete e armadura, por encomenda.", ["posto:base:suporte_armas"] = "Guarda 5 espadas, arcos ou bestas, 5 escudos e 5 capacetes.",
        ["posto:base:bancada_arco"] = "Faz arco e flechas de pedra, por encomenda.", ["posto:base:bancada_avancada"] = "Dois Gelmos ao mesmo tempo: um faz besta e arco, o outro, flechas.", ["posto:base:caixa_flechas"] = "Guarda 100 flechas de um tipo. O arqueiro enche a aljava nela.",
        ["posto:base:cama"] = "Onde um Gelmo ferido se recupera.", ["posto:base:casulo"] = "Uma semente vira um Gelmo. Só perto da árvore-mãe.",
        ["posto:base:fogueira"] = "Quem come sentado aproveita melhor a comida.", ["posto:base:porta_madeira"] = "Gelmos passam. Clique nela para trancar.",
        ["posto:base:porta_ferragens"] = "Aguenta mais golpes que a de madeira.", ["posto:base:portao_reforcado"] = "Largo e alto. O que mais aguenta golpes.",
    };

    private Catalogos _catalogos = null!;
    private Controles _controles = null!;
    private Estoque _estoque = null!;
    private readonly List<(Botao Dados, Quadro Quadro)> _botoes = [];
    private readonly List<(string Ordem, Quadro Quadro)> _opcoes = [];
    private readonly List<(string Item, int Precisa, Label Texto)> _custos = [];
    private Panel _fileira = null!, _ficha = null!;
    private string? _ordemMostrada, _fichaMostrada, _sobOMouse;
    private Botao? _aberto;
    private double _espera;

    public bool Aberta => _aberto is not null;

    public void Iniciar(Catalogos catalogos, Controles controles, Estoque estoque)
    {
        (_catalogos, _controles, _estoque) = (catalogos, controles, estoque);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        string[] pedras = [.. catalogos.Formas.Todas.Values.OrderBy(f => f.Id == "base:duplo" ? 0 : f.Cubo ? 1 : 2).Select(f => "forma:" + f.Id)];
        string[] madeira = ["posto:base:porta_madeira", "posto:base:porta_ferragens", "posto:base:portao_reforcado", "ponte"], moradia = ["posto:base:cama", "posto:base:casulo", "posto:base:fogueira"];
        string[] guardar = [.. catalogos.Postos.Values.Where(p => p.Guarda).Select(p => "posto:" + p.Id)];
        // O que um mod acrescentar aparece nas oficinas.
        string[] oficinas = [.. catalogos.Postos.Values.Where(p => !p.Fixo && !catalogos.Postos.Values.Any(q => q.Ala == p.Id)).Select(p => "posto:" + p.Id).Except([.. madeira, .. moradia, .. guardar])];
        string[] defesa = ["forma:base:ameia", "forma:base:ameia_dupla", "forma:base:ameia_canto", "forma:base:parapeito", "posto:base:porta_ferragens", "posto:base:portao_reforcado"];

        Botao[] ordens =
        [
            new("Selecionar", "selecionar", "", [""], "Selecionar (Esc)"),
            new("Cavar", "cavar", "C", ["cavar"], "Cavar e minerar: arraste no terreno"),
            new("Cortar", "cortar", "V", ["cortar"], "Cortar árvores: arraste sobre elas"),
            new("Colher", "colher", "G", ["colher", "batata"], "Colher"),
            new("Plantar", "plantar", "H", ["plantar", "plantar_batata"], "Plantar"),
            new("Urgente", "urgente", "U", ["urgente"], "Urgente: passa a obra ou o posto na frente"),
            new("Desmontar", "desmontar", "Z", ["desmontar"], "Desmarcar obras ou desmontar o que clicar"),
        ];
        Botao[] grupos =
        [
            new("Pedra", "forma_duplo", "B", pedras, "Construir com pedra"),
            new("Madeira", "grupo_madeira", "O", madeira, "Construir com madeira"),
            new("Guardar", "posto_armazem", "P", guardar, "Guardar materiais"),
            new("Oficinas", "grupo_oficina", "", oficinas, "Oficinas e bancadas"),
            new("Moradia", "grupo_moradia", "", moradia, "Moradia"),
            new("Defesa", "grupo_defesa", "", defesa, "Defesa"),
        ];

        var largura = (ordens.Length + grupos.Length) * Passo + 24;
        var barra = Estilo.Painel(this, (1920 - largura) / 2, 1014, largura, 60);
        for (var i = 0; i < ordens.Length + grupos.Length; i++)
        {
            var grupo = i >= ordens.Length;
            var dados = grupo ? grupos[i - ordens.Length] : ordens[i];
            var quadro = Quadro.Criar(barra, Estilo.Icone(dados.Icone), 5 + i * Passo + (grupo ? 14 : 0), 5, Lado, () => Clicar(dados), dados.Dica, dados.Tecla, dados.Nome);
            _botoes.Add((dados, quadro));
        }
        barra.Em(new ColorRect { Color = Estilo.Traco with { A = 0.4f }, MouseFilter = MouseFilterEnum.Ignore }, 5 + ordens.Length * Passo + 4, 12, 1, 36);
        _fileira = Estilo.Painel(this, 0, 948, 60, 60);
        _ficha = Estilo.Painel(this, 0, 822, 320, 118);
        _fileira.Visible = _ficha.Visible = false;
    }

    private void Clicar(Botao botao)
    {
        if (botao.Ordens.Length > 1)
        {
            var abrir = _aberto != botao;
            // Trocar de grupo guarda a ferramenta do outro.
            if (!botao.Ordens.Contains(_controles.Ordem)) _controles.Ordenar("");
            Abrir(abrir ? botao : null);
            _ordemMostrada = _controles.Ordem;
            Marcar();
            return;
        }
        Abrir(null);
        _controles.Ordenar(botao.Ordens[0]);
    }

    public void Fechar() => Abrir(null);

    private void Abrir(Botao? grupo)
    {
        if (_aberto == grupo) return;
        _aberto = grupo;
        _sobOMouse = null;
        Estilo.Esvaziar(_fileira);
        _opcoes.Clear();
        _fileira.Visible = grupo is not null;
        if (grupo is not null)
        {
            _controles.FecharJanela();
            var largura = grupo.Ordens.Length * Passo + 6;
            (_fileira.Position, _fileira.Size) = (new Vector2((1920 - largura) / 2, 948), new Vector2(largura, 60));
            for (var i = 0; i < grupo.Ordens.Length; i++)
            {
                var ordem = grupo.Ordens[i];
                var quadro = Quadro.Criar(_fileira, Icone(ordem), 5 + i * Passo, 5, Lado, () => _controles.Ordenar(ordem), "", Teclas.GetValueOrDefault(ordem, ""), Nome(ordem));
                quadro.MouseEntered += () => _sobOMouse = ordem;
                quadro.MouseExited += () => { if (_sobOMouse == ordem) _sobOMouse = null; };
                _opcoes.Add((ordem, quadro));
            }
        }
        Marcar();
    }

    private void Marcar()
    {
        var ordem = _controles.Ordem;
        foreach (var (dados, quadro) in _botoes) quadro.Ligado = dados == _aberto || (_aberto is null && dados.Ordens.Contains(ordem) && (dados.Ordens.Length == 1 || ordem != ""));
        foreach (var (opcao, quadro) in _opcoes) quadro.Ligado = opcao == ordem;
    }

    public override void _Process(double delta)
    {
        if (_controles is null) return;
        if (_ordemMostrada != _controles.Ordem)
        {
            _ordemMostrada = _controles.Ordem;
            // Escolheu pelo teclado: abre o grupo da ordem. Guardou a ferramenta: fecha.
            if (_aberto?.Ordens.Contains(_ordemMostrada) != true) Abrir(_botoes.Find(b => b.Dados.Ordens.Length > 1 && b.Dados.Ordens.Contains(_ordemMostrada)).Dados);
            Marcar();
        }

        var mostrar = _aberto is null ? null : _sobOMouse ?? (_ordemMostrada == "" ? null : _ordemMostrada);
        if (mostrar != _fichaMostrada) MontarFicha(mostrar);
        _espera -= Relogio.Real;
        if (_espera > 0 || mostrar is null) return;
        _espera = 0.5;
        ContarCustos();
    }

    private static Texture2D? Icone(string ordem) => ordem switch
    {
        "batata" => Estilo.Icone("batata_geodo"), "plantar_batata" => Estilo.Icone("batata_geodo"),
        _ when ordem.StartsWith("forma:") => Estilo.Icone(ordem[6..], "forma_"),
        _ when ordem.StartsWith("posto:") => Estilo.Icone(ordem[6..], "posto_"),
        _ => Estilo.Icone(ordem),
    };

    private string Nome(string ordem) => ordem switch
    {
        "colher" => "Colher fibra", "batata" => "Colher batata-geodo", "plantar" => "Plantar árvores", "plantar_batata" => "Plantar batata-geodo", "ponte" => "Ponte de corda",
        _ when ordem.StartsWith("forma:") => _catalogos.Formas[ordem[6..]].Nome,
        _ when ordem.StartsWith("posto:") && _catalogos.Postos[ordem[6..]].Nome is var nome => char.ToUpper(nome[0]) + nome[1..],
        _ => ordem,
    };

    private void MontarFicha(string? ordem)
    {
        _fichaMostrada = ordem;
        Estilo.Esvaziar(_ficha);
        _custos.Clear();
        _ficha.Visible = ordem is not null;
        if (ordem is null) return;
        _ficha.Position = new Vector2(Mathf.Min(_fileira.Position.X, 1920 - 330), 822);
        _ficha.Em(new ColorRect { Color = new Color("4a3628"), MouseFilter = MouseFilterEnum.Ignore }, 2, 2, 316, 32);
        Estilo.Figura(_ficha, Icone(ordem), 9, 4, 28);
        Estilo.Texto(_ficha, Nome(ordem), 45, 2, 200, 32, 17);
        var texto = Estilo.Texto(_ficha, Textos.GetValueOrDefault(ordem, ""), 11, 38, 300, 40, 14);
        (texto.AutowrapMode, texto.VerticalAlignment) = (TextServer.AutowrapMode.WordSmart, VerticalAlignment.Top);
        texto.AddThemeConstantOverride("line_spacing", -2);

        var (gira, tempo) = (false, 0f);
        IEnumerable<KeyValuePair<string, int>> custo = [];
        if (ordem.StartsWith("forma:"))
        {
            var forma = _catalogos.Formas[ordem[6..]];
            (gira, custo) = (forma.Rotaciona, [new(Colonia.BlocoDePedra, forma.Custo)]);
        }
        else if (ordem.StartsWith("posto:"))
        {
            var posto = _catalogos.Postos[ordem[6..]];
            (gira, tempo, custo) = (posto.Porta is not null, posto.Montagem, posto.Custo ?? []);
        }
        else if (ordem == "ponte") custo = [new(Colonia.Corda, 0)];
        else if (ordem == "plantar_batata") custo = [new("base:batata_geodo", 1)];
        if (gira) Estilo.Texto(Estilo.Painel(_ficha, 254, 6, 58, 24, true), "R gira", 0, 0, 58, 24, 13, lado: HorizontalAlignment.Center);
        var x = 9f;
        // Com quatro materiais, eles se apertam para não cobrir o tempo.
        var passo = custo.Count() > 3 ? 64f : 88f;
        foreach (var (item, precisa) in custo)
        {
            Estilo.Figura(_ficha, Estilo.Icone(item), x, 82, 28);
            _custos.Add((item, precisa, Estilo.Texto(_ficha, "", x + 32, 82, 62, 28, 14)));
            x += passo;
        }
        if (tempo > 0)
        {
            Estilo.Figura(_ficha, Estilo.Icone("ampulheta"), 266, 85, 22);
            Estilo.Texto(_ficha, $"{tempo:0} s", 288, 82, 28, 28, 13);
        }
        ContarCustos();
    }

    private void ContarCustos()
    {
        foreach (var (item, precisa, texto) in _custos)
        {
            var ha = _estoque.De(item);
            texto.Text = precisa == 0 ? $"há {ha}" : $"{precisa} de {ha}";
            texto.AddThemeColorOverride("font_color", ha >= precisa ? Estilo.Verde : Estilo.Perigo);
        }
    }
}
