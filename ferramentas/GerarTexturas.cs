#:property PublishAot=false
// Pinta as texturas do mod base. Uso: dotnet run ferramentas/GerarTexturas.cs -- mods/base/texturas
// Cada imagem cobre 4x4 blocos, com 128 px por bloco, e emenda consigo mesma nas bordas.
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

var pedra = new Tela(Lado, 3, "#85878A");
pedra.Facetas(["#7A7C80", "#85878A", "#8E9092"], 7);
pedra.Pinceladas(1500, ["#7A7C80", "#85878A", "#939597"], 5, 20, 0.5f, 0.9f, 0.3f);
pedra.Veios("#A9A59B", 9);
pedra.Salvar(pasta, "pedra");

var ferro = new Tela(Lado, 3, "#85878A");
// Ferrugem em boa parte da pedra, para o veio se destacar de longe no paredão.
ferro.Facetas(["#6F6A68", "#A65F38", "#85878A", "#B8683A"], 12);
ferro.Pinceladas(900, ["#7A7C80", "#A65F38", "#C27A48"], 5, 18, 0.5f, 0.9f, 0.4f);
ferro.Pedrinhas(160, "#CF8450", "#5E3220");
ferro.Salvar(pasta, "pedra_ferro");

var cobre = new Tela(Lado, 6, "#85878A");
// Malaquita: verde na pedra, com pontos de metal alaranjado, para não confundir com o ferro.
cobre.Facetas(["#6A7370", "#3F8C6B", "#85878A", "#57A582"], 12);
cobre.Pinceladas(900, ["#7A7C80", "#3F8C6B", "#6DBB97"], 5, 18, 0.5f, 0.9f, 0.4f);
cobre.Pedrinhas(130, "#D98A5C", "#6E3B22");
cobre.Salvar(pasta, "pedra_cobre");

var neve = new Tela(Lado, 4, "#E8EEF2");
neve.Manchas(["#DFE7ED", "#E8EEF2", "#F0F4F6"], 3);
neve.Salvar(pasta, "neve");

var talhada = new Tela(Lado, 5, "#9A968C");
talhada.Manchas(["#928E84", "#9A968C", "#A29E94"], 6);
talhada.Pinceladas(1300, ["#8E8A80", "#9A968C", "#A8A499"], 4, 16, 0.8f, 0.5f, 0.3f);
// Uma peça por bloco, com bisel claro em cima e escuro embaixo.
talhada.Biseis(Bloco, 7, "#B3AFA4", "#7B776E");
talhada.Salvar(pasta, "pedra_talhada");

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

    public Tela(int lado, int semente, string cor)
    {
        (_lado, _sorteio, _rgb) = (lado, new Random(semente), new float[lado * lado * 3]);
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

    public void Biseis(int peca, int largura, string clara, string escura)
    {
        for (var y = 0; y < _lado; y++)
        for (var x = 0; x < _lado; x++)
        {
            int px = x % peca, py = y % peca;
            var claro = Math.Min(px, py);
            var escuro = Math.Min(peca - 1 - px, peca - 1 - py);
            if (claro < escuro) Pintar(x, y, Cor(clara), 0.8f * (1 - Suave((float)claro / largura)));
            else Pintar(x, y, Cor(escura), 0.9f * (1 - Suave((float)escuro / largura)));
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
        var linhas = new byte[_lado * (_lado * 3 + 1)];
        for (var y = 0; y < _lado; y++)
        for (var x = 0; x < _lado * 3; x++)
            linhas[y * (_lado * 3 + 1) + 1 + x] = (byte)Math.Clamp(MathF.Round(_rgb[y * _lado * 3 + x] * 255), 0, 255);

        using var dados = new MemoryStream();
        using (var z = new ZLibStream(dados, CompressionLevel.SmallestSize, true)) z.Write(linhas);
        using var png = File.Create(Path.Combine(pasta, nome + ".png"));
        png.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        var cabecalho = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(cabecalho, _lado);
        BinaryPrimitives.WriteInt32BigEndian(cabecalho.AsSpan(4), _lado);
        (cabecalho[8], cabecalho[9]) = (8, 2);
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

    private void Elipse(int cx, int cy, float rx, float ry, float ang, float[] cor, float forca)
    {
        var (s, c) = MathF.SinCos(ang);
        var r = (int)MathF.Ceiling(MathF.Max(rx, ry)) + 1;
        for (var dy = -r; dy <= r; dy++)
        for (var dx = -r; dx <= r; dx++)
        {
            float u = (dx * c + dy * s) / rx, v = (dy * c - dx * s) / ry, d = MathF.Sqrt(u * u + v * v);
            if (d < 1) Pintar(cx + dx, cy + dy, cor, forca * Suave((1 - d) * 3f));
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
        var i = ((y % _lado + _lado) % _lado * _lado + (x % _lado + _lado) % _lado) * 3;
        for (var k = 0; k < 3; k++) _rgb[i + k] += (cor[k] - _rgb[i + k]) * Math.Clamp(forca, 0, 1);
    }

    private float Volta(float d) => d - _lado * MathF.Round(d / _lado);
    private static float Suave(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    private static float[] Cor(string h) => [Convert.ToInt32(h[1..3], 16) / 255f, Convert.ToInt32(h[3..5], 16) / 255f, Convert.ToInt32(h[5..7], 16) / 255f];
}
