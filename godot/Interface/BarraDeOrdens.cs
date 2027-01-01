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
    public const float Lado = 60, Passo = 65;
    private const float Vao = 14;
    private const float Altura = Lado + 14, Topo = 1078 - Altura;
    // Os tipos de planta são muitos: quebram em fileiras.
    private const int PorFileira = 16;
    private static readonly Color Marrom = new("7a5232");

    private sealed record Botao(string Nome, string Icone, string Tecla, string[] Ordens, string Dica);

    private static readonly Dictionary<string, string> Teclas = new()
    {
        ["colher"] = "G", ["batata"] = "J", ["plantar"] = "H", ["ponte"] = "K", ["posto:base:serraria"] = "F7", ["posto:base:bancada"] = "N", ["posto:base:fornalha"] = "M",
        ["posto:base:armeiro"] = "F2", ["posto:base:cama"] = "Y", ["posto:base:casulo"] = "I", ["posto:base:fogueira"] = "L",
    };

    private static readonly Dictionary<string, string> Textos = new()
    {
        ["colher"] = "Fibra de capim e arbustos.", ["limpar"] = "Arraste uma área: o que está solto vai na frente para o armazém.", ["aplainar"] = "Comece o arrasto na altura certa: o que sobra é cavado e o que falta leva pedra.", ["reparar"] = "Arraste sobre muros, peças, portas e postos danificados. Não gasta material.", ["batata"] = "Batatas, hortaliças, cogumelos e frutas. O que é plantado é colhido sozinho.", ["cristal"] = "Só os maduros. Perto da colônia, são colhidos sozinhos.",
        ["plantar"] = "Carvalho no vale, pinheiro no alto.",
        ["ponte"] = "Ligue dois pontos firmes. O custo depende do comprimento.",
        ["forma:base:duplo"] = "A pedra padrão: 2 de largura e 1 de altura.", ["forma:base:inteiro"] = "Muro de cubos. R e F mudam a altura.",
        ["forma:base:viga_2"] = "Atravessa o vão de uma parede à outra, até 10. Segura o teto.", ["forma:base:viga_madeira_2"] = "Atravessa o vão de uma parede à outra, até 10. Gasta tábua.",
        ["forma:base:escada"] = "Arraste no sentido da subida para fazer um lance.", ["forma:base:meio_arco"] = "Dois, de frente um para o outro, fecham um arco.",
        ["forma:base:coluna"] = "Sustenta o que fica em cima e deixa passagem dos lados.", ["forma:base:ameia"] = "Protege quem fica no alto do muro.",
        ["forma:base:ameia_dupla"] = "Duas ameias numa pedra só.", ["forma:base:ameia_canto"] = "Fecha a quina do muro.",
        ["forma:base:parapeito"] = "Mureta fina para a beira de um piso.", ["forma:base:mao_francesa"] = "Apoia um piso que avança para fora do muro.",
        ["forma:base:escada_canto"] = "Vira a escada na quina de fora.", ["forma:base:escada_canto_dentro"] = "Vira a escada na quina de dentro.",
        ["forma:base:escada_caracol"] = "Sobe um bloco virando um quarto de volta.", ["forma:base:ponta_redonda"] = "Fim de muro arredondado.",
        ["forma:base:quina_redonda"] = "Canto de torre. T espelha.", ["forma:base:quarto_redondo"] = "Quatro formam uma torre redonda de 2x2.",
        ["forma:base:piso_pedra"] = "Placa fina. Faz o andar de cima e avança até 3 além do apoio.", ["forma:base:toras"] = "Quatro toras empilhadas, 2 de comprimento.",
        ["forma:base:parede_madeira"] = "Fina, na borda do bloco, com 2 de altura. Sobe em dois estágios.",
        ["forma:base:piso_madeira"] = "Placa fina. Faz o andar de cima e avança até 3 além do apoio.",
        ["posto:base:deposito"] = "Guarda qualquer coisa, um tipo por vez: fica do jeito do que os Gelmos puserem nele.",
        ["posto:base:serraria"] = "Serra cada tora em 4 tábuas.", ["posto:base:bancada"] = "Trança folhas em corda ou tece pano.",
        ["posto:base:fornalha"] = "Funde minério em barras. Dois lado a lado viram um forno grande.", ["posto:base:fundicao"] = "Metade do minério por barra, e a única que mistura ferro, cobre e estanho em bronze.",
        ["posto:base:armeiro"] = "Faz armas, escudos, capacetes, armaduras e trilhos, por encomenda.",
        ["posto:base:bancada_arco"] = "Faz arco e flechas de pedra, por encomenda.", ["posto:base:bancada_avancada"] = "Dois Gelmos ao mesmo tempo: um faz besta e arco, o outro, flechas.",
        ["posto:base:cama"] = "Onde um Gelmo ferido se recupera.", ["posto:base:casulo"] = "Uma semente vira um Gelmo. Só perto da árvore-mãe.",
        ["posto:base:fogueira"] = "Quem come sentado aproveita melhor a comida.", ["posto:base:porta_madeira"] = "Gelmos passam. Clique nela para trancar.",
        ["posto:base:colmeia"] = "Começa vazia. Recebe abelhas de uma colmeia cheia a até 8 blocos.", ["posto:base:lanterna_ferro"] = "Acende ao anoitecer. R pendura num teto.", ["posto:base:lanterna_cobre"] = "Luz verde-água, ao anoitecer. R pendura num teto.",
        ["posto:base:vaso_pequeno"] = "Para uma flor. As abelhas também a visitam.", ["posto:base:vaso_medio"] = "Para cogumelos, mesmo sem sombra.", ["posto:base:vaso_grande"] = "Para uma muda, que não cresce.",
        ["posto:base:porta_ferragens"] = "Aguenta mais golpes que a de madeira.", ["posto:base:portao_reforcado"] = "Quatro barras de ferro. A que mais aguenta golpes.",
        ["posto:base:trilho_ferro"] = "Arraste no chão. Curva e subida se fazem sozinhas. A forja faz 4 por vez.", ["posto:base:trilho_cobre"] = "Igual ao de ferro. A forja faz 4 por vez.",
        ["posto:base:estacao_carga"] = "Já vem com o carrinho. Ponha ao lado do trilho.", ["posto:base:estacao_descarga"] = "Esvazia o carrinho nos armazéns a até 3 blocos.",
        ["posto:base:sentinela"] = "Atira sozinha no que enxerga, a até 14 blocos. Gasta lascas de cristal, que os Gelmos trazem.",
    };

    private Catalogos _catalogos = null!;
    private Controles _controles = null!;
    private Estoque _estoque = null!;
    private readonly List<(Botao Dados, Quadro? Quadro)> _botoes = [];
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

        string[] pedras = [.. catalogos.Formas.Todas.Values.Where(f => f.Id == "base:viga_2" || (f is { Viga: null, Oculta: false } && f.Material is null or "base:pedra_talhada")).OrderBy(f => f.Id == "base:duplo" ? 0 : f.Cubo ? 1 : 2).Select(f => "forma:" + f.Id)];
        string[] construcao = ["forma:base:toras", "forma:base:parede_madeira", "forma:base:piso_madeira", "forma:base:viga_madeira_2"];
        string[] madeira = ["posto:base:porta_madeira", "posto:base:porta_ferragens", "posto:base:portao_reforcado", "ponte"], moradia = ["posto:base:cama", "posto:base:casulo", "posto:base:fogueira"];
        string[] guardar = [.. catalogos.Postos.Values.Where(p => p is { Guarda: true, Carrinho: 0, Descarga: false, Antigo: false }).Select(p => "posto:" + p.Id)];
        string[] jardim = [.. catalogos.Postos.Values.Where(p => p.Enfeite is not null || p.Colmeia is { Natural: false }).Select(p => "posto:" + p.Id)];
        string[] sentinelas = [.. catalogos.Postos.Values.Where(p => p.Sentinela is not null).Select(p => "posto:" + p.Id)];
        string[] trilhos = [.. catalogos.Postos.Values.Where(p => p.Trilho || p.Carrinho > 0 || p.Descarga).Select(p => "posto:" + p.Id)];
        string[] grupoDasPlantas = ["arvore", "mato", "horta", "cogumelo", "flor", "cristal"];
        // As árvores comuns já estão em "plantar", que escolhe pela altura; aqui elas servem também para os vasos.
        string[] plantar = ["plantar", .. catalogos.Plantas.Values.Where(p => p.Plantavel).OrderBy(p => Array.IndexOf(grupoDasPlantas, p.Grupo)).Select(p => "plantar:" + p.Id)];
        // O que um mod acrescentar aparece nas oficinas.
        string[] oficinas = [.. catalogos.Postos.Values.Where(p => !p.Fixo && !p.Antigo && p.Colmeia is null && p.Enfeite is null && !catalogos.Postos.Values.Any(q => q.Ala == p.Id)).Select(p => "posto:" + p.Id).Except([.. madeira, .. moradia, .. guardar, .. sentinelas, .. trilhos])];
        string[] defesa = ["forma:base:ameia", "forma:base:ameia_dupla", "forma:base:ameia_canto", "forma:base:parapeito", "posto:base:porta_ferragens", "posto:base:portao_reforcado", .. sentinelas];

        string[] limpar = ["limpar", .. ((string[])["lenha", "bloco_pedra", "cascalho", "fibra", "minerio_cobre", "minerio_ferro", "minerio_estanho"]).Select(i => "limpar:base:" + i)];

        Botao[] ordens =
        [
            new("Selecionar", "selecionar", "", [""], "Selecionar (Esc)"),
        ];
        Botao[] grupos =
        [
            new("Pedra", "forma_duplo", "B", pedras, "Construir com pedra"),
            new("Madeira", "grupo_construcao_madeira", "", construcao, "Construir com madeira"),
            new("Portas", "grupo_madeira", "O", madeira, "Portas e ponte"),
            new("Guardar", "posto_armazem", "P", guardar, "Guardar materiais"),
            new("Limpar", "limpar", "Z", limpar, "Recolher o que está solto no chão"),
            new("Reparar", "reparar", "", ["reparar"], "Consertar o que está rachado"),
            new("Aplainar", "aplainar", "", ["aplainar"], "Deixar o terreno na mesma altura"),
            new("Trilhos", "posto_trilho_ferro", "", trilhos, "Trilhos, carrinho e estações"),
            new("Oficinas", "grupo_oficina", "", oficinas, "Oficinas e bancadas"),
            new("Moradia", "grupo_moradia", "", moradia, "Moradia"),
            new("Defesa", "grupo_defesa", "", defesa, "Defesa"),
            new("Jardim", "posto_vaso_pequeno", "", jardim, "Colmeia, lanternas e vasos"),
        ];

        // O serviço que se marca no mapa tem botões à direita, mas as opções dele abrem na mesma fileira.
        Botao[] daDireita = [new("Colher", "colher", "G", ["colher", "batata", "cristal"], ""), new("Plantar", "plantar", "H", plantar, "")];
        foreach (var dados in daDireita) _botoes.Add((dados, null));

        // Um vão separa cada função: construir, cuidar do terreno, produzir, e morar e defender.
        string[] abrem = ["Pedra", "Guardar", "Trilhos", "Moradia"];
        var largura = (ordens.Length + grupos.Length) * Passo + abrem.Length * Vao + 5;
        // Chega para a esquerda o quanto for preciso para não encostar nos botões de serviço, à direita.
        var barra = Estilo.Painel(this, Mathf.Min((1920 - largura) / 2, 1920 - PainelSetores.LarguraDaBarra - 20 - largura), Topo, largura, Altura);
        barra.AddThemeStyleboxOverride("panel", Estilo.Moldura(Marrom, Estilo.Traco));
        var vaos = 0;
        for (var i = 0; i < ordens.Length + grupos.Length; i++)
        {
            var grupo = i >= ordens.Length;
            var dados = grupo ? grupos[i - ordens.Length] : ordens[i];
            if (abrem.Contains(dados.Nome))
            {
                barra.Em(new ColorRect { Color = Estilo.Traco with { A = 0.4f }, MouseFilter = MouseFilterEnum.Ignore }, 5 + i * Passo + vaos * Vao + 4, 14, 1, Lado - 14);
                vaos++;
            }
            var quadro = Quadro.Criar(barra, Estilo.Icone(dados.Icone), 5 + i * Passo + vaos * Vao, 7, Lado, () => Clicar(dados), dados.Dica, dados.Tecla, dados.Nome, claro: true);
            _botoes.Add((dados, quadro));
        }
        _fileira = Estilo.Painel(this, 0, Topo - 92, 60, 60);
        _fileira.AddThemeStyleboxOverride("panel", Estilo.Moldura(Marrom, Estilo.Traco));
        _ficha = Estilo.Painel(this, 0, Topo - 220, 320, 118);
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
            var colunas = Mathf.Min(grupo.Ordens.Length, PorFileira);
            var fileiras = (grupo.Ordens.Length + PorFileira - 1) / PorFileira;
            var largura = colunas * Passo + 6;
            (_fileira.Position, _fileira.Size) = (new Vector2((1920 - largura) / 2, Topo - 8 - (6 + fileiras * Passo)), new Vector2(largura, 6 + fileiras * Passo));
            for (var i = 0; i < grupo.Ordens.Length; i++)
            {
                var ordem = grupo.Ordens[i];
                var quadro = Quadro.Criar(_fileira, Icone(ordem), 5 + i % PorFileira * Passo, 5 + i / PorFileira * Passo, Lado, () => _controles.Ordenar(ordem), "", Teclas.GetValueOrDefault(ordem, ""), Nome(ordem), claro: true);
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
        foreach (var (dados, quadro) in _botoes)
            if (quadro is not null) quadro.Ligado = dados == _aberto || (_aberto is null && dados.Ordens.Contains(ordem) && (dados.Ordens.Length == 1 || ordem != ""));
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

    private Texture2D? Icone(string ordem) => ordem switch
    {
        "batata" => Estilo.Icone("maca"), "cristal" => Estilo.Icone("lasca_ciano"),
        // Da horta se mostra o que se colhe; das outras plantas, a própria planta.
        _ when ordem.StartsWith("plantar:") && _catalogos.Plantas[ordem[8..]] is var planta => planta.Grupo is "horta" or "cogumelo" ? Estilo.Icone(planta.Solta) : Estilo.Icone(planta.Id, "planta_"),
        _ when ordem.StartsWith("forma:") => Estilo.Icone(ordem[6..], "forma_"),
        _ when ordem.StartsWith("limpar:") => Estilo.Icone(ordem[7..]),
        "reparar" => Estilo.Icone("reparar"),
        "aplainar" => Estilo.Icone("aplainar"),
        _ when ordem.StartsWith("posto:") => Estilo.Icone(ordem[6..], "posto_"),
        _ => Estilo.Icone(ordem),
    };

    private string Nome(string ordem) => ordem switch
    {
        "colher" => "Colher fibra", "batata" => "Colher comida", "cristal" => "Colher cristais", "plantar" => "Plantar árvores",
        _ when ordem.StartsWith("plantar:") && _catalogos.Plantas[ordem[8..]].Nome is var nome => char.ToUpper(nome[0]) + nome[1..],
        "ponte" => "Ponte de corda",
        "limpar" => "Recolher tudo",
        "reparar" => "Reparar",
        "aplainar" => "Aplainar",
        _ when ordem.StartsWith("limpar:") => "Recolher só " + _catalogos.Itens[ordem[7..]].Nome,
        _ when ordem.StartsWith("forma:") => _catalogos.Formas[ordem[6..]].Nome,
        _ when ordem.StartsWith("posto:") && _catalogos.Postos[ordem[6..]].Nome is var nome => char.ToUpper(nome[0]) + nome[1..],
        _ => ordem,
    };

    /// <summary>A explicação de uma ordem que não depende da partida, ou vazio.</summary>
    public static string Descricao(string ordem) => Textos.GetValueOrDefault(ordem, "");

    private string Explicar(string ordem)
    {
        if (!ordem.StartsWith("plantar:")) return "";
        var tipo = _catalogos.Plantas[ordem[8..]];
        return tipo.Grupo switch
        {
            "arvore" when tipo.Vira is not null => "Terra livre, longe de outras árvores. Dá frutas de novo depois de cada colheita.",
            "arvore" => "Terra livre, longe de outras árvores, ou o vaso grande.",
            "mato" => $"Terra livre. Rende {tipo.Quantidade:0} fibras e cresce de novo depois de colhido.",
            "cogumelo" => "Perto de uma árvore ou sob um teto, ou o vaso médio.",
            "flor" => "Terra livre ou o vaso pequeno. As abelhas fazem mel dela.",
            "cristal" => "Terra livre. Depois de 3 visitas de abelhas, dá um fruto com 3 lascas.",
            _ => $"Terra livre a até {tipo.Agua} blocos da água.",
        };
    }

    private void MontarFicha(string? ordem)
    {
        _fichaMostrada = ordem;
        Estilo.Esvaziar(_ficha);
        _custos.Clear();
        _ficha.Visible = ordem is not null;
        if (ordem is null) return;
        _ficha.Position = new Vector2(Mathf.Min(_fileira.Position.X, 1920 - 330), _fileira.Position.Y - 126);
        _ficha.Em(new ColorRect { Color = new Color("4a3628"), MouseFilter = MouseFilterEnum.Ignore }, 2, 2, 316, 32);
        Estilo.Figura(_ficha, Icone(ordem), 9, 4, 28);
        Estilo.Texto(_ficha, Nome(ordem), 45, 2, 200, 32, 17);
        var texto = Estilo.Texto(_ficha, Textos.GetValueOrDefault(ordem) ?? Explicar(ordem), 11, 38, 300, 40, 14);
        (texto.AutowrapMode, texto.VerticalAlignment) = (TextServer.AutowrapMode.WordSmart, VerticalAlignment.Top);
        texto.AddThemeConstantOverride("line_spacing", -2);
        // Antes de quebrar linhas o rótulo se alarga para caber o texto todo; agora volta à largura certa.
        texto.Size = new Vector2(300, 40);

        var (gira, tempo) = (false, 0f);
        IEnumerable<KeyValuePair<string, int>> custo = [];
        if (ordem.StartsWith("forma:"))
        {
            var forma = _catalogos.Formas[ordem[6..]];
            // O lado da viga sai da face apontada; o custo mostrado é o da menor.
            var material = _catalogos.Blocos[_catalogos.Blocos.IndiceDe(forma.Material ?? "base:pedra_talhada")].Solta!;
            (gira, custo) = (forma.Rotaciona && forma.Viga is null, [new(material, forma.Custo)]);
        }
        else if (ordem.StartsWith("posto:"))
        {
            var posto = _catalogos.Postos[ordem[6..]];
            (gira, tempo, custo) = (posto.Porta is not null || posto.Enfeite?.Luz is not null, posto.Trilho ? 0f : posto.Montagem, posto.Custo ?? []);
        }
        else if (ordem == "ponte") custo = [new(Colonia.Corda, 0)];
        else if (ordem.StartsWith("plantar:") && _catalogos.Plantas[ordem[8..]].Semente is { } semente) custo = [new(semente, 1)];
        if (gira) Estilo.Texto(Estilo.Painel(_ficha, 254, 6, 58, 24, true), ordem.Contains("lanterna") ? "R teto" : "R gira", 0, 0, 58, 24, 13, lado: HorizontalAlignment.Center);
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
