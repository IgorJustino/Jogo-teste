#:property PublishAot=false
// Pinta as texturas do mod base. Uso: dotnet run ferramentas/GerarTexturas.cs -- mods/base/texturas
// Cada imagem cobre 4x4 blocos, com 128 px por bloco, e emenda consigo mesma nas bordas.
// Transparência quer dizer luz própria: opaco não brilha, transparente brilha na cor do pixel.
using System.Buffers.Binary;
using System.IO.Compression;

const int Bloco = 128;
const int Lado = Bloco * 4;
const string CorTalhada = "#857F74";
const float ForcaTalhada = 0.04f;
var pasta = args[0];

// O chão é desenhado em quadradinhos de 1/12 de bloco e depois ampliado com a beirada macia. São várias versões de cada um: com três ou
// mais, o terreno as recorta em pedaços de 2x2 blocos e os sorteia, gira e espelha. Por isso nenhum detalhe cruza a borda de um pedaço.
const int Miudo = 48;
string[] tonsDaGrama = ["#30531F", "#3B6124", "#456C28", "#4F772D", "#608A39"];
for (var versao = 1; versao <= 6; versao++)
{
    var g = new Tela(Miudo, 40 + versao, tonsDaGrama[2]);
    g.Salpicos(tonsDaGrama, 5);
    g.Folhinhas(versao == 1 ? 24 : 30, "#6B983F", "#2C4F22");
    // A primeira versão é só mato, para o olho descansar entre um detalhe e outro.
    if (versao is 2 or 6) g.Trevos(12, "#74A446", "#558734");
    if (versao is 3 or 6) g.Seixos(versao == 3 ? 15 : 7, "#A8A79B", "#82837E", "#2A471C");
    if (versao is 4) g.Margaridas(9, "#F2F1E4", "#BCD2CC", "#EFB93A");
    if (versao is 5 or 3) g.FolhasCaidas(versao == 5 ? 13 : 5, ["#B9853A", "#A5642E", "#C7A044", "#8A6A34"]);
    if (versao is 5) g.Falhas(6, ["#7A5836", "#6B4A2F", "#8A6844"]);
    g.Ampliar(Lado, 0.45f, 0.02f, true).Salvar(pasta, versao == 1 ? "grama_topo" : "grama_topo_" + versao);
}

for (var versao = 1; versao <= 3; versao++)
    TerraMiuda(60 + versao, versao).Ampliar(Lado, 0.45f, 0.02f, true).Salvar(pasta, versao == 1 ? "terra" : "terra_" + versao);

// Franja de grama no alto de cada um dos 4 blocos, com pontas irregulares.
for (var versao = 1; versao <= 2; versao++)
{
    var l = TerraMiuda(70 + versao, versao);
    l.FranjaMiuda(Miudo / 4, tonsDaGrama);
    l.Ampliar(Lado, 0.5f, 0.02f).Salvar(pasta, versao == 1 ? "grama_lado" : "grama_lado_" + versao);
}

var pedra = Pedra();
pedra.Salvar(pasta, "pedra");
// Segunda versão, com o final "_2": o terreno sorteia uma das duas a cada 4x4 blocos, para a encosta não repetir
// os veios. A borda é igual à da primeira, então as duas emendam entre si.
var pedra2 = Pedra2();
pedra2.Salvar(pasta, "pedra_2");

// Minério: a mesma pedra em volta, para o bloco emendar com os vizinhos, e de nenhum a dois aglomerados de pepitas em cada bloco.
var ferro = Pedra();
ferro.Pepitas(Bloco, 21, "#5A4335", "#4A2718", "#A0522D", "#D98A4E");
ferro.Salvar(pasta, "pedra_ferro");
ferro = Pedra2();
ferro.Pepitas(Bloco, 23, "#5A4335", "#4A2718", "#A0522D", "#D98A4E");
ferro.Salvar(pasta, "pedra_ferro_2");

var cobre = Pedra();
cobre.Pepitas(Bloco, 22, "#4E8C7A", "#1F5A4B", "#C8743A", "#F0A873", "#3F9C80");
cobre.Salvar(pasta, "pedra_cobre");
cobre = Pedra2();
cobre.Pepitas(Bloco, 24, "#4E8C7A", "#1F5A4B", "#C8743A", "#F0A873", "#3F9C80");
cobre.Salvar(pasta, "pedra_cobre_2");

var estanho = Pedra();
estanho.Pepitas(Bloco, 25, "#8D92A3", "#3A3E4E", "#C3CAD8", "#F6F8FC", "#A9A4C4");
estanho.Salvar(pasta, "pedra_estanho");
estanho = Pedra2();
estanho.Pepitas(Bloco, 26, "#8D92A3", "#3A3E4E", "#C3CAD8", "#F6F8FC", "#A9A4C4");
estanho.Salvar(pasta, "pedra_estanho_2");

var neve = new Tela(Lado, 4, "#E8EEF2");
neve.Manchas(["#DFE7ED", "#E8EEF2", "#F0F4F6"], 3);
neve.Miudar(8, 0.03f).Ampliar(Lado, 0.6f, 0.01f).Salvar(pasta, "neve");

// Pedra dos Gelmos: cor quase lisa, com nuvens fracas e marcas de desgaste, como camadas finas que se soltaram. As bordas não estão aqui: quem as desenha é o
// terreno.gdshader, que sabe onde cada peça acaba e escolhe um pedaço diferente desta imagem para cada uma.
var talhada = new Tela(Lado, 5, CorTalhada);
talhada.Nuvens(ForcaTalhada, 6);
talhada.Desgaste(7, 0.05f);
talhada.Desgaste(11, 0.035f);
talhada.Salvar(pasta, "pedra_talhada");

var laje = new Tela(Lado, 8, CorTalhada);
laje.Nuvens(ForcaTalhada, 6);
laje.Desgaste(7, 0.05f);
laje.Desgaste(11, 0.035f);
laje.Salvar(pasta, "pedra_talhada_topo");

// Madeira da viga: um tronco esquadrejado, sem emendas, com os veios correndo deitados.
var madeira = new Tela(Lado, 9, "#9A6A3F");
madeira.Nuvens(0.05f, 6);
madeira.Veios(520, ["#7C5230", "#87592F", "#B0804E", "#6B4528"]);
madeira.Salvar(pasta, "madeira_talhada");

// O bloco de toras: casca com veios ao comprido e, no corte, os anéis. Cada tora tem meio bloco de largura.
var casca = new Tela(Lado, 12, "#5C3C24");
casca.Nuvens(0.07f, 7);
casca.Veios(900, ["#47301C", "#6E4A2C", "#3B2716", "#7A5433"]);
casca.Salvar(pasta, "casca");
// Na tora em pé, os mesmos veios correm para cima.
casca.Deitar().Salvar(pasta, "casca_em_pe");
var corte = new Tela(Lado, 13, "#C9975C");
corte.Nuvens(0.05f, 8);
corte.Talhar((x, y) =>
{
    var r = MathF.Sqrt(MathF.Pow(x % 64 - 31.5f, 2) + MathF.Pow(y % 64 - 31.5f, 2)) / 64f;
    return r < 0.05f || (r >= 0.15f && r < 0.2f) || (r >= 0.29f && r < 0.33f) || r >= 0.43f;
});
corte.Salvar(pasta, "tronco_topo");

// Os talhes da viga. Aqui a imagem tem 2 blocos deitados e 1 de altura, em três faixas: a viga (de 0 a 0,46),
// a beirada da laje (até 0,66) e a almofada das escoras e dos degraus (o resto). As alturas se repetem em MalhaPedaco.Viga.cs.
foreach (var (nome, origem, deMadeira) in new[] { ("viga_talhe_madeira", madeira, true), ("viga_talhe_pedra", talhada, false) })
{
    var t = new Tela(Lado, 1, "#000000");
    t.Estirar(origem);
    t.Talhar((x, y) =>
    {
        float a = x / (Lado / 2f), v = y / (float)Lado, u = a % 1, du = MathF.Abs(u - 0.5f);
        static bool Entre(float n, float de, float ate) => n >= de && n < ate;
        if (v < 0.46f)
        {
            var dv = MathF.Abs(v - 0.235f);
            // Frisos em cima e embaixo; no meio, um desenho por bloco.
            if (Entre(v, 0.045f, 0.075f) || Entre(v, 0.375f, 0.405f)) return true;
            if (deMadeira)
            {
                var losango = du / 1.5f + dv;
                return Entre(losango, 0.078f, 0.108f) || losango < 0.032f || MathF.Sqrt(MathF.Pow(MathF.Abs(du - 0.41f), 2) + dv * dv) < 0.036f;
            }
            var almofada = MathF.Max(du * 0.55f, dv);
            return Entre(almofada, 0.088f, 0.118f) || MathF.Max(du, dv) < 0.045f || u < 0.022f;
        }
        var faixa = v - 0.48f;
        // A fileira de dentes na beirada da laje.
        if (v < 0.66f) return Entre(faixa, 0.035f, 0.055f) || (Entre(faixa, 0.085f, 0.16f) && u * 5 % 1 >= 0.5f);
        // A moldura, em frações do lado de quem a usa.
        float p = a / 2, q = (v - 0.68f) / 0.3f;
        return Entre(p, 0.05f, 0.95f) && Entre(q, 0.14f, 0.86f) && !(Entre(p, 0.09f, 0.91f) && Entre(q, 0.28f, 0.72f));
    });
    t.Salvar(pasta, nome);
}

// Um desenho por bloco. O tom é a hora em que cada ponto racha: preto no primeiro golpe, branco nunca.
var rachaduras = new Tela(Lado, 9, "#FFFFFF");
rachaduras.Rachaduras(Bloco);
rachaduras.Salvar(pasta, "rachaduras");

static Tela Pedra2()
{
    var t = Pedra(30);
    t.CopiarBorda(Pedra());
    return t;
}

static Tela Pedra(int semente = 3)
{
    var t = new Tela(Lado, semente, "#85878A");
    t.Facetas(["#7A7C80", "#85878A", "#8E9092"], 7);
    t.Pinceladas(1500, ["#7A7C80", "#85878A", "#939597"], 5, 20, 0.5f, 0.9f, 0.3f);
    t.Veios("#A9A59B", 9);
    // A mesma semente em todas: a borda precisa sair igual nas duas versões e nos minérios.
    return t.Miudar(8, 0.09f).Ampliar(Lado, 0.5f, 0.02f);
}

static Tela TerraMiuda(int semente, int versao)
{
    string[] tons = ["#583A24", "#63442B", "#6E4D31", "#7A5838", "#876544"];
    var t = new Tela(Miudo, semente, tons[2]);
    t.Salpicos(tons, 4);
    t.Seixos(versao == 2 ? 15 : 7, "#A6957C", "#86775F", "#4A301D");
    if (versao != 1) t.Folhinhas(8, "#94724C", "#4E3320");
    return t;
}

sealed class Tela
{
    private readonly int _lado;
    private readonly Random _sorteio;
    private readonly float[] _rgb;
    private readonly float[] _luz;

    public Tela(int lado, int semente, string cor)
    {
        (_lado, _sorteio, _rgb, _luz) = (lado, new Random(semente), new float[lado * lado * 3], new float[lado * lado]);
        for (var y = 0; y < lado; y++) for (var x = 0; x < lado; x++) Pintar(x, y, Cor(cor), 1);
    }

    /// <summary>Cada quadradinho com um tom, em grupinhos: a mancha manda na escolha e o sorteio a quebra.</summary>
    public void Salpicos(string[] tons, int celulas)
    {
        var a = Ruido(celulas); var b = Ruido(celulas * 4);
        for (var y = 0; y < _lado; y++)
        for (var x = 0; x < _lado; x++)
        {
            var v = 0.5f + (a(x, y) - 0.5f) * 0.15f + (b(x, y) - 0.5f) * 0.75f + (_sorteio.NextSingle() - 0.5f) * 0.6f;
            Pintar(x, y, Cor(tons[Math.Clamp((int)(v * tons.Length), 0, tons.Length - 1)]), 1);
        }
    }

    // Um lugar em que cabe um desenho deste tamanho sem cruzar a borda do pedaço de 2x2 blocos nem encostar em outro.
    private readonly HashSet<(int, int)> _usados = [];
    private bool Lugar(int largura, int altura, out int x, out int y)
    {
        var pedaco = _lado / 2;
        for (var tentativa = 0; tentativa < 40; tentativa++)
        {
            x = _sorteio.Next(2) * pedaco + 1 + _sorteio.Next(pedaco - largura - 1);
            y = _sorteio.Next(2) * pedaco + 1 + _sorteio.Next(pedaco - altura - 1);
            var livre = true;
            for (var b = y - 1; b <= y + altura && livre; b++)
            for (var a = x - 1; a <= x + largura && livre; a++) livre = !_usados.Contains((a, b));
            if (!livre) continue;
            for (var b = y; b < y + altura; b++) for (var a = x; a < x + largura; a++) _usados.Add((a, b));
            return true;
        }
        (x, y) = (0, 0);
        return false;
    }

    /// <summary>Desenho em letras: cada letra é uma cor, e o ponto não pinta.</summary>
    private void Carimbo(string[] linhas, params string[] cores)
    {
        if (!Lugar(linhas[0].Length, linhas.Length, out var x, out var y)) return;
        var espelha = _sorteio.Next(2) == 0;
        for (var b = 0; b < linhas.Length; b++)
        for (var a = 0; a < linhas[b].Length; a++)
            if (linhas[b][espelha ? linhas[b].Length - 1 - a : a] is >= 'a' and var letra) Pintar(x + a, y + b, Cor(cores[letra - 'a']), 1);
    }

    private void Um(params string[][] desenhos) => _desenho = desenhos[_sorteio.Next(desenhos.Length)];
    private string[] _desenho = [];

    /// <summary>Tracinhos de folha, um claro com a sombra ao lado.</summary>
    public void Folhinhas(int quantidade, string clara, string sombra)
    {
        for (var n = 0; n < quantidade; n++) { Um(["ab"], ["a", "b"], ["a.", "ab"], [".a", "ab"]); Carimbo(_desenho, clara, sombra); }
    }

    public void Trevos(int quantidade, string clara, string media)
    {
        for (var n = 0; n < quantidade; n++) { Um(["aa.", "aab", ".bb"], [".a.", "aba", ".a."], ["aa", "ab"], ["aa..", "abaa", "..ab"]); Carimbo(_desenho, clara, media); }
    }

    public void Seixos(int quantidade, string clara, string media, string sombra)
    {
        for (var n = 0; n < quantidade; n++) { Um(["ab", "cc"], ["aab", "abb", "ccc"], ["aab", "abb", "ccc"], ["a", "c"], [".aa.", "aabb", "abbb", ".ccc"], ["aa.b", "ab.c", "cc.."]); Carimbo(_desenho, clara, media, sombra); }
    }

    public void Margaridas(int quantidade, string petala, string sombra, string miolo)
    {
        for (var n = 0; n < quantidade; n++) { Um([".a.", "aca", ".a."], ["bab", "aca", "bab"], [".a.", "aca", ".a."]); Carimbo(_desenho, petala, sombra, miolo); }
    }

    public void FolhasCaidas(int quantidade, string[] tons)
    {
        for (var n = 0; n < quantidade; n++)
        {
            var i = _sorteio.Next(tons.Length);
            Um([".a", "ab"], ["aa.", ".ab"], ["a.", "ab", ".b"], ["ab"]);
            Carimbo(_desenho, tons[i], tons[(i + 1) % tons.Length]);
        }
    }

    /// <summary>Lugares onde a grama rareou e a terra aparece, com a beirada roída.</summary>
    public void Falhas(int quantidade, string[] tons)
    {
        for (var n = 0; n < quantidade; n++)
        {
            int l = 4 + _sorteio.Next(4), a = 3 + _sorteio.Next(3);
            if (!Lugar(l, a, out var x0, out var y0)) continue;
            for (var y = 0; y < a; y++)
            for (var x = 0; x < l; x++)
            {
                float u = (x + 0.5f) / l * 2 - 1, v = (y + 0.5f) / a * 2 - 1;
                if (u * u + v * v + _sorteio.NextSingle() * 0.5f < 1.05f) Pintar(x0 + x, y0 + y, Cor(tons[_sorteio.Next(tons.Length)]), 0.9f);
            }
        }
    }

    public void FranjaMiuda(int bloco, string[] tons)
    {
        for (var topo = 0; topo < _lado; topo += bloco)
        for (var x = 0; x < _lado; x++)
        {
            var ponta = 2 + _sorteio.Next(2) + (_sorteio.Next(3) == 0 ? 2 : 0);
            for (var y = 0; y < ponta; y++) Pintar(x, topo + y, Cor(tons[Math.Clamp(4 - y + _sorteio.Next(-1, 2), 0, tons.Length - 1)]), 1);
            Pintar(x, topo + ponta, Cor("#3E2817"), 0.55f);
        }
    }

    /// <summary>Uma tela menor, com a média de cada quadrado e uma pequena diferença de brilho entre vizinhos.</summary>
    public Tela Miudar(int passo, float diferenca)
    {
        var menor = new Tela(_lado / passo, 77, "#000000");
        for (var y = 0; y < menor._lado; y++)
        for (var x = 0; x < menor._lado; x++)
        {
            var brilho = 1 + (menor._sorteio.NextSingle() * 2 - 1) * diferenca;
            for (var k = 0; k < 3; k++)
            {
                var soma = 0f;
                for (var b = 0; b < passo; b++) for (var a = 0; a < passo; a++) soma += _rgb[Indice(x * passo + a, y * passo + b) * 3 + k];
                menor._rgb[menor.Indice(x, y) * 3 + k] = soma / (passo * passo) * brilho;
            }
        }
        return menor;
    }

    /// <summary>Amplia os quadradinhos. maciez: quanto da largura de cada um se mistura com o vizinho, de 0 (degrau seco) a 1 (borrado).
    /// Em pedaços, os da beirada de cada quadrante não se misturam com os do quadrante ao lado, que no jogo será outro.</summary>
    public Tela Ampliar(int lado, float maciez, float grao, bool emPedacos = false)
    {
        var maior = new Tela(lado, 78, "#000000");
        var passo = (float)lado / _lado;
        for (var y = 0; y < lado; y++)
        for (var x = 0; x < lado; x++)
        {
            float u = (x + 0.5f) / passo - 0.5f, v = (y + 0.5f) / passo - 0.5f;
            int x0 = (int)MathF.Floor(u), y0 = (int)MathF.Floor(v);
            int x1 = x0 + 1, y1 = y0 + 1;
            if (emPedacos)
            {
                // O pedaço é o do ponto que se pinta; quem cair fora dele volta para a beirada.
                int cx = x * 2 / lado * (_lado / 2), cy = y * 2 / lado * (_lado / 2), fim = _lado / 2 - 1;
                (x0, x1, y0, y1) = (Math.Max(x0, cx), Math.Min(x1, cx + fim), Math.Max(y0, cy), Math.Min(y1, cy + fim));
            }
            float fx = Suave((u - MathF.Floor(u) - 0.5f) / maciez + 0.5f), fy = Suave((v - MathF.Floor(v) - 0.5f) / maciez + 0.5f);
            var brilho = 1 + (maior._sorteio.NextSingle() * 2 - 1) * grao;
            for (var k = 0; k < 3; k++)
                maior._rgb[(y * lado + x) * 3 + k] = brilho * float.Lerp(
                    float.Lerp(_rgb[Indice(x0, y0) * 3 + k], _rgb[Indice(x1, y0) * 3 + k], fx),
                    float.Lerp(_rgb[Indice(x0, y1) * 3 + k], _rgb[Indice(x1, y1) * 3 + k], fx), fy);
        }
        return maior;
    }

    /// <summary>Áreas grandes de tom, com borda suave.</summary>
    public void Manchas(string[] tons, int celulas)
    {
        var a = Ruido(celulas); var b = Ruido(celulas * 3);
        for (var y = 0; y < _lado; y++)
        for (var x = 0; x < _lado; x++)
        {
            var v = Math.Clamp((a(x, y) * 0.7f + b(x, y) * 0.3f - 0.25f) * 2f, 0, 0.999f) * (tons.Length - 1);
            var i = (int)v;
            Pintar(x, y, Cor(tons[i]), 1);
            Pintar(x, y, Cor(tons[i + 1]), Suave((v - i - 0.3f) / 0.4f));
        }
    }

    /// <summary>Traz a beirada de outra tela, com contorno irregular, para as duas emendarem lado a lado.</summary>
    public void CopiarBorda(Tela outra)
    {
        var onda = Ruido(16);
        for (var y = 0; y < _lado; y++)
        for (var x = 0; x < _lado; x++)
        {
            var borda = Math.Min(Math.Min(x, _lado - 1 - x), Math.Min(y, _lado - 1 - y));
            var i = Indice(x, y) * 3;
            Pintar(x, y, outra._rgb[i..(i + 3)], 1 - Suave((borda - 6 - onda(x, y) * 40f) / 8f));
        }
    }

    /// <summary>Toques de pincel: elipses finas. Ângulo 0 é vertical.</summary>
    public void Pinceladas(int quantidade, string[] tons, float largura, float comprimento, float angulo, float variacao, float forca)
    {
        for (var n = 0; n < quantidade; n++)
        {
            var cor = Cor(tons[_sorteio.Next(tons.Length)]);
            var ang = angulo + (_sorteio.NextSingle() - 0.5f) * 2 * variacao;
            var escala = 0.6f + _sorteio.NextSingle() * 0.8f;
            Elipse(_sorteio.Next(_lado), _sorteio.Next(_lado), largura * escala, comprimento * escala, ang, cor, forca);
        }
    }

    /// <summary>Planos de rocha: cada ponto usa o tom do centro mais próximo.</summary>
    public void Facetas(string[] tons, int celulas)
    {
        var centros = new (float X, float Y, float[] Cor)[celulas * celulas];
        var passo = (float)_lado / celulas;
        for (var i = 0; i < centros.Length; i++)
            centros[i] = ((i % celulas + _sorteio.NextSingle()) * passo, (i / celulas + _sorteio.NextSingle()) * passo, Cor(tons[_sorteio.Next(tons.Length)]));
        for (var y = 0; y < _lado; y++)
        for (var x = 0; x < _lado; x++)
        {
            float d1 = float.MaxValue, d2 = float.MaxValue; int i1 = 0, i2 = 0;
            for (var i = 0; i < centros.Length; i++)
            {
                float dx = Volta(x - centros[i].X), dy = Volta(y - centros[i].Y) * 1.5f, d = MathF.Sqrt(dx * dx + dy * dy);
                if (d < d1) { (d2, i2) = (d1, i1); (d1, i1) = (d, i); } else if (d < d2) (d2, i2) = (d, i);
            }
            Pintar(x, y, centros[i1].Cor, 1);
            Pintar(x, y, centros[i2].Cor, 0.5f * (1 - Suave((d2 - d1) / 5f)));
        }
    }

    /// <summary>Linhas claras e finas onde o ruído cruza o valor médio.</summary>
    public void Veios(string cor, int celulas)
    {
        var a = Ruido(celulas / 3); var b = Ruido(celulas); var onde = Ruido(4);
        for (var y = 0; y < _lado; y++)
        for (var x = 0; x < _lado; x++)
        {
            var v = MathF.Abs(a(x, y) * 0.75f + b(x, y) * 0.25f - 0.5f);
            Pintar(x, y, Cor(cor), (1 - Suave(v / 0.013f)) * Suave((onde(x, y) - 0.35f) / 0.25f) * 0.85f);
        }
    }

    /// <summary>Clareia e escurece em áreas grandes, sem borda. forca: quanto o brilho muda, para mais e para menos.</summary>
    /// <summary>Riscos deitados, compridos e finos, que somem nas pontas. Emendam nas bordas.</summary>
    /// <summary>Uma cópia virada: o que corria para o lado passa a correr para cima.</summary>
    public Tela Deitar()
    {
        var virada = new Tela(_lado, 0, "#000000");
        for (var y = 0; y < _lado; y++)
        for (var x = 0; x < _lado; x++) virada.Pintar(x, y, [_rgb[Indice(y, x) * 3], _rgb[Indice(y, x) * 3 + 1], _rgb[Indice(y, x) * 3 + 2]], 1);
        return virada;
    }

    public void Veios(int quantidade, string[] tons)
    {
        for (var n = 0; n < quantidade; n++)
        {
            var (x, y, comprido, alto) = (_sorteio.Next(_lado), _sorteio.Next(_lado), _sorteio.Next(30, 150), _sorteio.Next(1, 4));
            var cor = Cor(tons[_sorteio.Next(tons.Length)]);
            var forca = 0.35f + _sorteio.NextSingle() * 0.45f;
            for (var a = 0; a < comprido; a++)
            for (var b = 0; b < alto; b++)
                Pintar((x + a) % _lado, (y + b) % _lado, cor, forca * MathF.Sin(MathF.PI * (a + 0.5f) / comprido));
        }
    }

    public void Nuvens(float forca, int celulas)
    {
        var a = Ruido(celulas); var b = Ruido(celulas * 2);
        var v = new float[_lado * _lado];
        for (var i = 0; i < v.Length; i++) v[i] = a(i % _lado, i / _lado) * 0.75f + b(i % _lado, i / _lado) * 0.25f;
        float menor = v.Min(), maior = v.Max();
        for (var i = 0; i < v.Length; i++)
        for (var k = 0; k < 3; k++) _rgb[i * 3 + k] *= 1 + forca * ((v[i] - menor) / (maior - menor) * 2 - 1);
    }

    /// <summary>Camadas finas gastas: um contorno torto, nítido do lado de fora e com uma sombra que some para dentro. A média não muda.</summary>
    public void Desgaste(int celulas, float forca)
    {
        var a = Ruido(celulas); var b = Ruido(celulas * 3); var onde = Ruido(celulas / 2 + 1);
        var v = new float[_lado * _lado];
        for (var i = 0; i < v.Length; i++)
        {
            int x = i % _lado, y = i / _lado;
            var d = a(x, y) * 0.8f + b(x, y) * 0.2f - 0.52f;
            // Em partes do contorno a marca se apaga, para não virar uma ilha fechada.
            var firme = Suave((onde(x, y) - 0.3f) / 0.35f);
            v[i] = d <= 0 ? 0 : -Suave(d / 0.012f) * MathF.Exp(-d / 0.09f) * firme;
        }
        var media = v.Average();
        for (var i = 0; i < v.Length; i++)
        for (var k = 0; k < 3; k++) _rgb[i * 3 + k] *= 1 + forca * 2 * (v[i] - media);
    }

    /// <summary>A outra imagem inteira na largura, e um quarto dela na altura: o veio fica do tamanho certo numa faixa baixa.</summary>
    public void Estirar(Tela outra)
    {
        for (var y = 0; y < _lado; y++)
        for (var x = 0; x < _lado; x++) Pintar(x, y, outra._rgb[(Indice(x, y / 4) * 3)..(Indice(x, y / 4) * 3 + 3)], 1);
    }

    /// <summary>Corte de cinzel: escuro dentro, com a beirada de baixo clara, como quem recebe a luz de cima.</summary>
    public void Talhar(Func<int, int, bool> corte)
    {
        var dentro = new bool[_lado * _lado];
        for (var i = 0; i < dentro.Length; i++) dentro[i] = corte(i % _lado, i / _lado);
        for (var y = 0; y < _lado; y++)
        for (var x = 0; x < _lado; x++)
        {
            var i = y * _lado + x;
            var forca = dentro[i] ? 0.58f : dentro[(y - 6 + _lado) % _lado * _lado + x] ? 1.32f : dentro[(y + 5) % _lado * _lado + x] ? 0.82f : 1f;
            for (var k = 0; k < 3; k++) _rgb[i * 3 + k] = Math.Clamp(_rgb[i * 3 + k] * forca, 0f, 1f);
        }
    }

    public void Rachaduras(int bloco)
    {
        for (var by = 0; by < _lado; by += bloco)
        for (var bx = 0; bx < _lado; bx += bloco)
        {
            float x = bloco * (0.35f + _sorteio.NextSingle() * 0.3f), y = bloco * (0.35f + _sorteio.NextSingle() * 0.3f);
            var bracos = 4 + _sorteio.Next(2);
            var giro = _sorteio.NextSingle() * MathF.Tau;
            for (var i = 0; i < bracos; i++) Fenda(bx, by, bloco, x, y, giro + (i + _sorteio.NextSingle() * 0.5f) * MathF.Tau / bracos, i * 0.09f, 4f);
        }
    }

    private void Fenda(int bx, int by, int bloco, float x, float y, float rumo, float hora, float raio)
    {
        while (hora < 0.95f && raio > 0.9f && x >= 0 && y >= 0 && x < bloco && y < bloco)
        {
            // Trechos retos com quebras secas, como pedra parte.
            var curva = rumo + (_sorteio.NextSingle() - 0.5f) * 1.3f;
            var trecho = 7 + _sorteio.Next(9);
            for (var n = 0; n < trecho; n++)
            {
                for (var dy = -4; dy <= 4; dy++)
                for (var dx = -4; dx <= 4; dx++)
                {
                    int px = (int)x + dx, py = (int)y + dy;
                    if (px < 0 || py < 0 || px >= bloco || py >= bloco || dx * dx + dy * dy > raio * raio) continue;
                    var i = Indice(bx + px, by + py) * 3;
                    for (var k = 0; k < 3; k++) _rgb[i + k] = MathF.Min(_rgb[i + k], hora);
                }
                (x, y, hora, raio) = (x + MathF.Cos(curva), y + MathF.Sin(curva), hora + 0.0085f, raio - 0.02f);
            }
            if (raio > 1.6f && _sorteio.Next(2) == 0) Fenda(bx, by, bloco, x, y, curva + (_sorteio.Next(2) == 0 ? 0.9f : -0.9f), hora + 0.05f, raio * 0.7f);
        }
    }

    /// <summary>De nenhum a dois aglomerados de pepitas por bloco, fora do centro. Nada passa da borda dele, para não ser cortado.</summary>
    public void Pepitas(int bloco, int semente, string halo, string sombra, string metal, string brilho, string? patina = null)
    {
        var sorteio = new Random(semente);
        // A quantidade é repartida, e não sorteada bloco a bloco: 2 dos 16 vazios, cerca de 15%, em toda textura.
        int[] aglomerados = [0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2];
        sorteio.Shuffle(aglomerados);
        for (var by = 0; by < _lado; by += bloco)
        for (var bx = 0; bx < _lado; bx += bloco)
        {
            var total = aglomerados[by / bloco * 4 + bx / bloco];
            // O centro foge até 25% do bloco; se forem dois, vão para lados opostos.
            float cx = (sorteio.NextSingle() - 0.5f) * bloco / 2f, cy = (sorteio.NextSingle() - 0.5f) * bloco / 2f;
            if (total == 2) (cx, cy) = (MathF.CopySign(bloco * (0.15f + sorteio.NextSingle() * 0.1f), cx), MathF.CopySign(bloco * (0.15f + sorteio.NextSingle() * 0.1f), cy));
            for (var n = 0; n < total; n++, cx = -cx, cy = -cy)
            {
                var tamanho = total == 2 ? 0.72f : 1f;
                var quantas = total == 2 ? 3 + sorteio.Next(2) : 5 + sorteio.Next(3);
                var (rumoY, rumoX) = MathF.SinCos(sorteio.NextSingle() * MathF.PI);
                for (var i = 0; i < quantas; i++)
                {
                    var t = (i + 0.5f) / quantas - 0.5f;
                    var r = tamanho * (9f + 10f * (1 - MathF.Abs(t) * 1.6f) * (0.6f + sorteio.NextSingle() * 0.5f));
                    var limite = bloco / 2f - r * 1.7f;
                    float dx = t * 84 * rumoX + (sorteio.NextSingle() - 0.5f) * 26, dy = t * 84 * rumoY + (sorteio.NextSingle() - 0.5f) * 26;
                    var x = bx + bloco / 2 + (int)Math.Clamp(cx + dx * tamanho, -limite, limite);
                    var y = by + bloco / 2 + (int)Math.Clamp(cy + dy * tamanho, -limite, limite);
                    var ang = sorteio.Next();
                    Elipse(x, y, r * 1.6f, r * 1.6f, 0, Cor(halo), 0.55f);
                    Lasca(x + 1, y + 2, r * 1.2f, ang, Cor(sombra), Cor(sombra));
                    if (patina is not null) Lasca(x, y, r * 1.12f, ang, Cor(patina), Cor("#7CCBB0"));
                    Lasca(x, y, r * (patina is null ? 1f : 0.62f), ang, Cor(metal), Cor(brilho));
                }
            }
        }
    }

    /// <summary>Pepita bruta, de cinco ou seis lados desiguais e topo achatado. O mesmo formato repete a silhueta.</summary>
    private void Lasca(int cx, int cy, float raio, int formato, float[] cor, float[] brilho)
    {
        var sorteio = new Random(formato);
        var lados = new (float C, float S, float R)[5 + sorteio.Next(2)];
        var giro = sorteio.NextSingle() * 3f;
        for (var i = 0; i < lados.Length; i++)
        {
            var (s, c) = MathF.SinCos(giro + (i + (sorteio.NextSingle() - 0.5f) * 0.6f) * MathF.Tau / lados.Length);
            lados[i] = (c, s, 0.62f + sorteio.NextSingle() * 0.42f);
        }
        var r = (int)(raio * 1.3f) + 2;
        for (var dy = -r; dy <= r; dy++)
        for (var dx = -r; dx <= r; dx++)
        {
            float d = 0; var lado = lados[0];
            foreach (var l in lados)
                if ((dx * l.C + dy * l.S) / (raio * l.R) is var v && v > d) (d, lado) = (v, l);
            if (d >= 1) continue;
            var luz = d < 0.45f ? 0.55f : Math.Clamp((-lado.S * 0.8f - lado.C * 0.6f) * 0.55f + 0.3f, 0, 1);
            float[] tom = [float.Lerp(cor[0], brilho[0], luz), float.Lerp(cor[1], brilho[1], luz), float.Lerp(cor[2], brilho[2], luz)];
            Pintar(cx + dx, cy + dy, tom, Suave((1 - d) * raio * 0.6f));
        }
    }

    public void Salvar(string pasta, string nome)
    {
        var canais = _luz.Any(l => l > 0) ? 4 : 3;
        var linhas = new byte[_lado * (_lado * canais + 1)];
        for (var y = 0; y < _lado; y++)
        for (var x = 0; x < _lado; x++)
        {
            var i = y * _lado + x;
            var saida = y * (_lado * canais + 1) + 1 + x * canais;
            for (var k = 0; k < 3; k++) linhas[saida + k] = Byte(_rgb[i * 3 + k]);
            if (canais == 4) linhas[saida + 3] = Byte(1 - _luz[i]);
        }

        using var dados = new MemoryStream();
        using (var z = new ZLibStream(dados, CompressionLevel.SmallestSize, true)) z.Write(linhas);
        using var png = File.Create(Path.Combine(pasta, nome + ".png"));
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        var cabecalho = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(cabecalho, _lado);
        BinaryPrimitives.WriteInt32BigEndian(cabecalho.AsSpan(4), _lado);
        (cabecalho[8], cabecalho[9]) = (8, (byte)(canais == 4 ? 6 : 2));
        Parte(png, "IHDR"u8, cabecalho); Parte(png, "IDAT"u8, dados.ToArray()); Parte(png, "IEND"u8, []);
        Console.WriteLine(png.Name);
    }

    private static void Parte(Stream saida, ReadOnlySpan<byte> tipo, byte[] dados)
    {
        byte[] corpo = [.. tipo, .. dados];
        var numero = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(numero, dados.Length); saida.Write(numero);
        saida.Write(corpo);
        BinaryPrimitives.WriteUInt32BigEndian(numero, Crc(corpo)); saida.Write(numero);
    }

    private static uint Crc(byte[] dados)
    {
        var c = 0xFFFFFFFFu;
        foreach (var b in dados) { c ^= b; for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; }
        return ~c;
    }

    private void Elipse(int cx, int cy, float rx, float ry, float ang, float[] cor, float forca, float luz = 0)
    {
        var (s, c) = MathF.SinCos(ang);
        var r = (int)MathF.Ceiling(MathF.Max(rx, ry)) + 1;
        for (var dy = -r; dy <= r; dy++)
        for (var dx = -r; dx <= r; dx++)
        {
            float u = (dx * c + dy * s) / rx, v = (dy * c - dx * s) / ry, d = MathF.Sqrt(u * u + v * v);
            if (d >= 1) continue;
            Pintar(cx + dx, cy + dy, cor, forca * Suave((1 - d) * 3f));
            ref var brilho = ref _luz[Indice(cx + dx, cy + dy)];
            brilho = MathF.Max(brilho, luz * Suave((1 - d) * 3f));
        }
    }

    private Func<int, int, float> Ruido(int celulas)
    {
        var pontos = new float[celulas * celulas];
        for (var i = 0; i < pontos.Length; i++) pontos[i] = _sorteio.NextSingle();
        return (x, y) =>
        {
            float px = (float)x * celulas / _lado, py = (float)y * celulas / _lado;
            int x0 = (int)px, y0 = (int)py, x1 = (x0 + 1) % celulas, y1 = (y0 + 1) % celulas;
            float fx = Suave(px - x0), fy = Suave(py - y0);
            return float.Lerp(float.Lerp(pontos[y0 * celulas + x0], pontos[y0 * celulas + x1], fx),
                float.Lerp(pontos[y1 * celulas + x0], pontos[y1 * celulas + x1], fx), fy);
        };
    }

    private void Pintar(int x, int y, float[] cor, float forca)
    {
        var i = Indice(x, y) * 3;
        for (var k = 0; k < 3; k++) _rgb[i + k] += (cor[k] - _rgb[i + k]) * Math.Clamp(forca, 0, 1);
    }

    private int Indice(int x, int y) => (y % _lado + _lado) % _lado * _lado + (x % _lado + _lado) % _lado;
    private float Volta(float d) => d - _lado * MathF.Round(d / _lado);
    private static byte Byte(float v) => (byte)Math.Clamp(MathF.Round(v * 255), 0, 255);
    private static float Suave(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    private static float[] Cor(string h) => [Convert.ToInt32(h[1..3], 16) / 255f, Convert.ToInt32(h[3..5], 16) / 255f, Convert.ToInt32(h[5..7], 16) / 255f];
}
