#:property PublishAot=false
// Pinta as texturas do mod base. Uso: dotnet run ferramentas/GerarTexturas.cs -- mods/base/texturas
// Cada imagem cobre 4x4 blocos, com 128 px por bloco, e emenda consigo mesma nas bordas.
// Transparência quer dizer luz própria: opaco não brilha, transparente brilha na cor do pixel.
using System.Buffers.Binary;
using System.IO.Compression;

const int Bloco = 128;
const int Lado = Bloco * 4;
var pasta = args[0];

var grama = new Tela(Lado, 1, "#7A8B3C");
grama.Manchas(["#728338", "#7A8B3C", "#839444"], 5);
grama.Pinceladas(5200, ["#6C7D34", "#7A8B3C", "#87984A"], 3, 13, 0, 0.7f, 0.45f);
grama.Salvar(pasta, "grama_topo");

var terra = new Tela(Lado, 2, "#6B4A2F");
Terra(terra);
terra.Salvar(pasta, "terra");

var lado = new Tela(Lado, 2, "#6B4A2F");
Terra(lado);
// Franja de grama no alto de cada um dos 4 blocos, com pontas irregulares.
for (var linha = 0; linha < 4; linha++)
{
    lado.Franja(linha * Bloco, 34, "#66762F");
    lado.Franja(linha * Bloco, 25, "#7A8B3C");
    lado.Franja(linha * Bloco, 10, "#87984A");
}
lado.Salvar(pasta, "grama_lado");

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

var neve = new Tela(Lado, 4, "#E8EEF2");
neve.Manchas(["#DFE7ED", "#E8EEF2", "#F0F4F6"], 3);
neve.Salvar(pasta, "neve");

// Alvenaria dos Gelmos: fiadas de meio bloco, junta desencontrada e marcas de cinzel. Eles talham
// com cristal, e às vezes uma lasca fica presa na junta: é a parte que brilha.
var talhada = new Tela(Lado, 5, "#9A968C");
talhada.Alvenaria(Bloco, Bloco / 2, true, ["#8D897F", "#96928A", "#9F9B90", "#A8A296"]);
// Dois fios em cada quarto da imagem, sem encostar na borda dele: o terreno sorteia quais aparecem.
talhada.FioDeCristal([(78, 128), (128, 128), (128, 192), (166, 192)]);
talhada.FioDeCristal([(192, 112), (192, 64), (232, 64)]);
talhada.FioDeCristal([(320, 74), (320, 128), (424, 128)]);
talhada.FioDeCristal([(384, 152), (384, 192), (448, 192), (448, 232)]);
talhada.FioDeCristal([(64, 328), (64, 384), (128, 384), (128, 438)]);
talhada.FioDeCristal([(136, 320), (192, 320), (192, 372)]);
talhada.FioDeCristal([(300, 448), (384, 448), (384, 392)]);
talhada.FioDeCristal([(400, 320), (448, 320), (448, 376)]);
talhada.Salvar(pasta, "pedra_talhada");

// Por cima, uma laje por bloco: é onde se anda e se conta a grade.
var laje = new Tela(Lado, 8, "#9A968C");
laje.Alvenaria(Bloco, Bloco, false, ["#948F86", "#9A968C", "#A09C92"]);
laje.Salvar(pasta, "pedra_talhada_topo");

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
    return t;
}

static void Terra(Tela t)
{
    t.Manchas(["#61422A", "#6B4A2F", "#755337"], 6);
    t.Pinceladas(2200, ["#5E4028", "#6B4A2F", "#7A583B"], 5, 11, 1.57f, 1.2f, 0.4f);
    t.Pedrinhas(110, "#8C7961", "#4F3622");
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

    public void Pedrinhas(int quantidade, string clara, string sombra)
    {
        for (var n = 0; n < quantidade; n++)
        {
            int x = _sorteio.Next(_lado), y = _sorteio.Next(_lado);
            var r = 3f + _sorteio.NextSingle() * 5f;
            var ang = _sorteio.NextSingle() * 3f;
            Elipse(x + 1, y + 2, r * 1.15f, r * 1.4f, ang, Cor(sombra), 0.8f);
            Elipse(x, y, r, r * 1.25f, ang, Cor(clara), 0.9f);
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

    /// <summary>Pedras assentadas em fiadas. Desencontrada: a junta anda meia pedra a cada fiada.</summary>
    public void Alvenaria(int comprimento, int altura, bool desencontrada, string[] tons)
    {
        for (var fiada = 0; fiada < _lado / altura; fiada++)
        for (var n = 0; n < _lado / comprimento; n++)
        {
            var x0 = n * comprimento + (desencontrada && fiada % 2 == 1 ? comprimento / 2 : 0);
            // De vez em quando, duas pedras curtas no lugar de uma comprida.
            if (desencontrada && _sorteio.Next(5) == 0)
            {
                PedraTalhada(x0, fiada * altura, comprimento / 2, altura, tons);
                PedraTalhada(x0 + comprimento / 2, fiada * altura, comprimento / 2, altura, tons);
            }
            else PedraTalhada(x0, fiada * altura, comprimento, altura, tons);
        }
    }

    private void PedraTalhada(int x0, int y0, int largura, int altura, string[] tons)
    {
        var tom = Cor(tons[_sorteio.Next(tons.Length)]);
        float[] claro = Cor("#C2BCAD"), escuro = Cor("#716C62"), junta = Cor("#5E5A52");
        for (var y = 0; y < altura; y++) for (var x = 0; x < largura; x++) Pintar(x0 + x, y0 + y, tom, 1);

        // Cinzel: riscos curtos e paralelos, num ângulo próprio de cada pedra. Claro em cima, sombra embaixo.
        var angulo = (_sorteio.Next(2) == 0 ? 0.6f : -0.6f) + (_sorteio.NextSingle() - 0.5f) * 0.5f;
        for (var i = 0; i < largura * altura / 260; i++)
        {
            int x = x0 + 9 + _sorteio.Next(largura - 18), y = y0 + 9 + _sorteio.Next(altura - 18);
            var comprido = 5f + _sorteio.NextSingle() * 5f;
            var ang = angulo + (_sorteio.NextSingle() - 0.5f) * 0.25f;
            Elipse(x + 1, y + 2, 1.7f, comprido, ang, escuro, 0.32f);
            Elipse(x, y, 1.6f, comprido, ang, claro, 0.34f);
        }

        // Quinas lascadas à mão: a borda entra e sai um pouco, e os cantos são cortados.
        float f1 = _sorteio.NextSingle() * 6, f2 = _sorteio.NextSingle() * 6, corte = 5f + _sorteio.NextSingle() * 6f;
        for (var y = 0; y < altura; y++)
        for (var x = 0; x < largura; x++)
        {
            var onda = 0.9f * MathF.Sin(x * 0.13f + f1) + 0.9f * MathF.Sin(y * 0.17f + f2);
            float esq = x + 0.5f, dir = largura - esq, cima = y + 0.5f, baixo = altura - cima;
            var lateral = MathF.Min(esq, dir); var vertical = MathF.Min(cima, baixo);
            var borda = MathF.Min(MathF.Min(lateral, vertical), (lateral + vertical - corte) * 0.7f) + onda;
            // Abaulada: o meio recebe luz, a beirada perde.
            Pintar(x0 + x, y0 + y, claro, 0.16f * Suave((borda - 8) / 16f));
            var luz = cima < baixo && cima <= lateral + 3 || esq < dir && esq < vertical;
            Pintar(x0 + x, y0 + y, luz ? claro : escuro, (luz ? 0.62f : 0.6f) * (1 - Suave((borda - 3.5f) / 5f)));
            Pintar(x0 + x, y0 + y, junta, 1 - Suave((borda - 1.6f) / 1.6f));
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

    /// <summary>Lasca de cristal presa na junta, seguindo os pontos dados. É a única parte que emite luz.</summary>
    public void FioDeCristal((int X, int Y)[] pontos)
    {
        for (var i = 1; i < pontos.Length; i++)
        {
            var (a, b) = (pontos[i - 1], pontos[i]);
            var passos = Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
            for (var p = 0; p <= passos; p++)
            {
                float x = float.Lerp(a.X, b.X, (float)p / passos), y = float.Lerp(a.Y, b.Y, (float)p / passos);
                // De 5 a 10 px de espessura: mais grosso no meio de cada trecho e fino nas pontas, como um veio que escorreu.
                var raio = 2.7f + 2.1f * MathF.Sin(MathF.PI * p / passos) + 0.2f * MathF.Sin(p * 0.5f);
                // O contorno também conta como cristal, para sumir junto onde o terreno não o sorteia.
                Elipse((int)x, (int)y, raio + 1.5f, raio + 1.5f, 0, Cor("#3E7C90"), 0.5f, 1f);
                Elipse((int)x, (int)y, raio, raio, 0, Cor("#7FE3FF"), 0.8f, 1f);
                Elipse((int)x - 1, (int)y - 1, raio * 0.4f, raio * 0.4f, 0, Cor("#E4FAFF"), 0.7f);
            }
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

    public void Franja(int topo, float altura, string cor)
    {
        for (var x = _sorteio.Next(6); x < _lado; x += 5 + _sorteio.Next(5))
        {
            var ponta = altura * (0.65f + _sorteio.NextSingle() * 0.7f);
            var meia = 5f + _sorteio.NextSingle() * 4f;
            for (var y = 0; y < ponta; y++)
            {
                var largura = meia * MathF.Sqrt(1 - y / ponta);
                for (var dx = (int)-largura; dx <= largura; dx++) Pintar(x + dx, topo + y, Cor(cor), 0.95f);
            }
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
