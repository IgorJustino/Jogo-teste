#:property PublishAot=false
// Cria os sons do mod base por síntese: nada foi gravado nem copiado. Uso: dotnet run ferramentas/GerarSons.cs -- mods/base/sons
// "nome_2.wav" e "nome_3.wav" são variações de "nome.wav", sorteadas na hora de tocar.
// Impactos são "modos": senos que somem rápido, como o material vibra ao ser atingido, mais um estalo de ruído.
using System.Buffers.Binary;

var pasta = args[0];
Directory.CreateDirectory(pasta);

// Notas do jogo, todas da mesma escala (ré pentatônica), para os avisos combinarem entre si.
const float Re = 293.66f, Mi = 329.63f, La = 440f, Si = 493.88f;

// Trabalho
for (var v = 1; v <= 3; v++)
{
    var desvio = 1f + (v - 2) * 0.07f;

    var pedra = new Som(0.35f, 10 + v);
    pedra.Estalo(0, 0.012f, 1800, 7000, 0.9f);
    pedra.Modos(0, [(820 * desvio, 0.030f, 0.7f), (1730 * desvio, 0.022f, 0.6f), (2890 * desvio, 0.016f, 0.45f), (4350 * desvio, 0.010f, 0.3f)]);
    pedra.Modos(0, [(170 * desvio, 0.035f, 0.7f)]);
    pedra.Graos(0.03f, 0.18f, 9, 1800, 5200, 0.12f);
    pedra.Salvar(pasta, Nome("bater_pedra", v), 0.8f);

    var madeira = new Som(0.35f, 20 + v);
    madeira.Estalo(0, 0.010f, 700, 3200, 0.7f);
    madeira.Modos(0, [(210 * desvio, 0.055f, 1f), (468 * desvio, 0.040f, 0.6f), (905 * desvio, 0.022f, 0.35f), (1420 * desvio, 0.012f, 0.2f)]);
    madeira.Salvar(pasta, Nome("bater_madeira", v), 0.8f);

    var terra = new Som(0.4f, 30 + v);
    terra.Modos(0, [(95 * desvio, 0.045f, 0.9f)]);
    terra.Estalo(0, 0.07f, 250, 1500, 0.8f);
    terra.Graos(0.03f, 0.22f, 16, 900, 3000, 0.14f);
    terra.Salvar(pasta, Nome("cavar_terra", v), 0.7f);

    var metal = new Som(0.9f, 40 + v);
    metal.Estalo(0, 0.006f, 2500, 9000, 0.6f);
    metal.Modos(0, [(1046 * desvio, 0.16f, 0.5f), (2210 * desvio, 0.13f, 0.4f), (3390 * desvio, 0.09f, 0.28f), (5120 * desvio, 0.05f, 0.18f), (240, 0.03f, 0.6f)]);
    metal.Salvar(pasta, Nome("bater_metal", v), 0.65f);

    var golpe = new Som(0.7f, 50 + v);
    golpe.Estalo(0, 0.02f, 900, 6000, 0.9f);
    golpe.Modos(0, [(130 * desvio, 0.07f, 1f), (612 * desvio, 0.10f, 0.45f), (1337 * desvio, 0.09f, 0.35f), (2475 * desvio, 0.06f, 0.25f)]);
    golpe.Salvar(pasta, Nome("golpe", v), 0.85f);
}

// Serrada: os dentes mordem a madeira um a um na ida, e a volta é só um sopro.
for (var v = 1; v <= 3; v++)
{
    var desvio = 1f + (v - 2) * 0.08f;
    var serrar = new Som(0.95f, 65 + v);
    serrar.Sopro(0, 0.44f, 700 * desvio, 3400 * desvio, 0.55f);
    for (var t = 0.03f; t < 0.4f; t += 0.017f / desvio)
    {
        serrar.Estalo(t, 0.006f, 900, 4200, 0.3f);
        serrar.Modos(t, [(310 * desvio, 0.012f, 0.16f), (640 * desvio, 0.009f, 0.1f)]);
    }
    serrar.Sopro(0.5f, 0.38f, 1300 * desvio, 4600 * desvio, 0.16f);
    serrar.Salvar(pasta, Nome("serrar", v), 0.5f);
}

for (var v = 1; v <= 2; v++)
{
    var desvio = v == 1 ? 1f : 0.92f;

    // Folhas: três puxões curtos de ruído agudo.
    var colher = new Som(0.45f, 60 + v);
    foreach (var (t, f) in ((float, float)[])[(0, 0.5f), (0.09f * desvio, 0.8f), (0.2f, 0.5f)]) colher.Sopro(t, 0.14f, 1600, 6500, f);
    colher.Salvar(pasta, Nome("colher", v), 0.45f);

    // Bloco assentado: baque grave, raspada curta e a lasca de cristal que responde.
    var bloco = new Som(0.8f, 70 + v);
    bloco.Sopro(0, 0.09f, 500, 2200, 0.35f);
    bloco.Modos(0.07f, [(88 * desvio, 0.07f, 1f), (176 * desvio, 0.05f, 0.6f), (690 * desvio, 0.025f, 0.4f), (1510 * desvio, 0.015f, 0.25f)]);
    bloco.Estalo(0.07f, 0.02f, 400, 2600, 0.5f);
    bloco.Cristal(0.1f, v == 1 ? La * 4 : Si * 4, 0.05f, 0.25f);
    bloco.Salvar(pasta, Nome("colocar_bloco", v), 0.8f);

    var desmoronar = new Som(1.1f, 80 + v);
    desmoronar.Modos(0, [(62 * desvio, 0.12f, 1f), (110 * desvio, 0.08f, 0.6f)]);
    desmoronar.Estalo(0, 0.12f, 150, 1400, 0.8f);
    desmoronar.Graos(0.02f, 0.8f, 55, 500, 3200, 0.22f);
    desmoronar.Salvar(pasta, Nome("desmoronar", v), 0.85f);
}

// Árvore: estalos da madeira cedendo, o vento da copa e o baque.
var arvore = new Som(2.4f, 90);
foreach (var t in (float[])[0, 0.13f, 0.22f, 0.36f, 0.42f, 0.5f])
{
    arvore.Estalo(t, 0.008f, 800, 4500, 0.4f);
    arvore.Modos(t, [(330 + 300 * t, 0.03f, 0.3f), (760 + 400 * t, 0.02f, 0.2f)]);
}
arvore.Sopro(0.45f, 0.85f, 500, 3500, 0.4f);
arvore.Modos(1.15f, [(58, 0.16f, 1f), (121, 0.09f, 0.6f)]);
arvore.Estalo(1.15f, 0.15f, 150, 1800, 0.6f);
arvore.Graos(1.2f, 0.7f, 30, 1200, 4500, 0.08f);
arvore.Salvar(pasta, "arvore_cai", 0.85f);

// Interface e acontecimentos: cristal é aliado.
var confirmar = new Som(0.45f, 100);
confirmar.Modos(0, [(420, 0.02f, 0.5f), (980, 0.012f, 0.3f)]);
confirmar.Cristal(0.01f, La * 2, 0.07f, 0.5f);
confirmar.Cristal(0.06f, Mi * 4, 0.07f, 0.35f);
confirmar.Salvar(pasta, "confirmar", 0.5f);

var pronto = new Som(1.6f, 101);
pronto.Modos(0, [(150, 0.05f, 0.7f), (420, 0.03f, 0.4f)]);
pronto.Cristal(0.04f, Re * 2, 0.3f, 0.5f);
pronto.Cristal(0.16f, La * 2, 0.4f, 0.5f);
pronto.Salvar(pasta, "posto_pronto", 0.6f);

// Nascimento: gelatina que salta (nota que sobe) e três notas de cristal.
var nascer = new Som(2.4f, 102);
nascer.Deslize(0, 0.22f, 130, 420, 0.7f);
nascer.Deslize(0.24f, 0.16f, 190, 520, 0.4f);
nascer.Cristal(0.35f, Re * 2, 0.4f, 0.4f);
nascer.Cristal(0.5f, La * 2, 0.4f, 0.4f);
nascer.Cristal(0.65f, Re * 4, 0.6f, 0.45f);
nascer.Salvar(pasta, "nascer", 0.65f);

var amanhecer = new Som(4.5f, 103);
foreach (var (t, nota) in ((float, float)[])[(0, Re), (0.45f, La), (0.9f, Re * 2), (1.35f, Mi * 2)]) amanhecer.Cristal(t, nota, 0.9f, 0.4f);
amanhecer.Salvar(pasta, "amanhecer", 0.55f);

var entardecer = new Som(4.5f, 104);
foreach (var (t, nota) in ((float, float)[])[(0, La * 2), (0.6f, Mi * 2), (1.2f, Si)]) entardecer.Cristal(t, nota, 0.9f, 0.4f);
entardecer.Trompa(1.2f, 2.4f, Mi / 4, 0.25f);
entardecer.Salvar(pasta, "entardecer", 0.55f);

// Ameaça: trompa grave e um semitom que não resolve.
var alerta = new Som(3.4f, 105);
alerta.Trompa(0, 1.1f, Re / 4, 0.7f);
alerta.Trompa(1.0f, 2.0f, Re / 4, 0.7f);
alerta.Trompa(1.0f, 2.0f, Re / 4 * 1.0595f, 0.45f);
alerta.Salvar(pasta, "alerta", 0.75f);

// O Oco se desmancha: armadura caindo aos pedaços e a névoa indo embora.
var oco = new Som(2f, 106);
foreach (var (t, f) in ((float, float)[])[(0, 1f), (0.13f, 0.82f), (0.21f, 1.2f), (0.4f, 0.9f), (0.62f, 1.35f)])
{
    oco.Modos(t, [(190 * f, 0.09f, 0.6f), (540 * f, 0.12f, 0.35f), (1270 * f, 0.09f, 0.25f), (2310 * f, 0.05f, 0.15f)]);
    oco.Estalo(t, 0.01f, 1200, 6000, 0.3f);
}
oco.Sopro(0.2f, 1.6f, 200, 1200, 0.45f);
oco.Salvar(pasta, "oco_cai", 0.8f);

var derrota = new Som(5.5f, 107);
foreach (var (t, nota) in ((float, float)[])[(0, La), (0.8f, Mi), (1.6f, Re)]) derrota.Cristal(t, nota, 1f, 0.4f);
derrota.Trompa(1.6f, 3.6f, Re / 4, 0.5f);
derrota.Trompa(1.6f, 3.6f, Re / 4 * 1.189f, 0.35f);
derrota.Salvar(pasta, "derrota", 0.7f);

// Ambientes: emendam consigo mesmos.
var dia = new Som(24f, 200, 22050);
dia.Vento(24f, 120, 700, 0.35f, 3);
dia.Passaros(24f, 9, 0.16f);
dia.Emendar(2f);
dia.Salvar(pasta, "ambiente_dia", 0.5f);

var noite = new Som(18f, 201, 22050);
noite.Vento(18f, 80, 400, 0.3f, 2);
noite.Grilos(18f, 0.09f);
noite.Emendar(2f);
noite.Salvar(pasta, "ambiente_noite", 0.45f);

var agua = new Som(12f, 202, 22050);
agua.Vento(12f, 350, 2600, 0.3f, 7);
agua.Vento(12f, 100, 500, 0.3f, 4);
agua.Bolhas(12f, 170, 0.09f);
agua.Emendar(1.5f);
agua.Salvar(pasta, "ambiente_agua", 0.5f);

var fogo = new Som(10f, 203, 22050);
fogo.Vento(10f, 60, 380, 0.4f, 9);
fogo.Graos(0, 10f, 120, 900, 6000, 0.3f);
fogo.Emendar(1f);
fogo.Salvar(pasta, "ambiente_fogo", 0.5f);

static string Nome(string nome, int versao) => versao == 1 ? nome : $"{nome}_{versao}";

// Colher arbusto ou capim: a mão entra na folhagem, um puxão seco e as folhas voltando.
for (var v = 1; v <= 3; v++)
{
    var d = 1f + (v - 2) * 0.09f;
    var r = new Random(100 + v);
    float Entre(float a, float b) => a + (b - a) * r.NextSingle();

    var arbusto = new Som(0.34f, 100 + v);
    arbusto.Modos(0, [(105 * d, 0.020f, 0.45f)]);
    for (var i = 0; i < 46; i++)
    {
        var u = r.NextSingle();
        arbusto.Estalo(u * u * 0.22f, Entre(0.0015f, 0.006f), Entre(2200, 3800) * d, Entre(6500, 10000), 0.65f * (1f - 0.7f * u) * r.NextSingle());
    }
    arbusto.Sopro(0, 0.10f, 1500 * d, 7000, 0.35f);
    arbusto.Estalo(0.045f * d, 0.010f, 700, 3800, 0.75f);
    arbusto.Sopro(0.10f, 0.20f, 2500, 8000, 0.12f);
    arbusto.Salvar(pasta, Nome("colher_arbusto", v), 0.5f);
}

// Colher plantação: a mão passa nas folhas, corta o talo num "tec" e puxa. Leve e curto.
for (var v = 1; v <= 3; v++)
{
    var d = 1f + (v - 2) * 0.09f;
    var r = new Random(200 + v);
    float Entre(float a, float b) => a + (b - a) * r.NextSingle();

    var planta = new Som(0.26f, 200 + v);
    planta.Sopro(0, 0.085f, 1800 * d, 6500, 0.55f);
    for (var i = 0; i < 24; i++) planta.Estalo(Entre(0, 0.07f), Entre(0.0015f, 0.004f), Entre(2500, 3500) * d, 9000, 0.35f * r.NextSingle());
    planta.Estalo(0.075f * d, 0.006f, 1100 * d, 5200, 1f);
    planta.Modos(0.075f * d, [(640 * d, 0.008f, 0.25f), (190 * d, 0.014f, 0.2f)]);
    planta.Sopro(0.085f, 0.14f, 1200 * d, 5000, 0.28f);
    for (var i = 0; i < 10; i++) planta.Estalo(Entre(0.10f, 0.20f), Entre(0.0015f, 0.004f), 2000, 7500, 0.25f * r.NextSingle());
    planta.Salvar(pasta, Nome("colher_plantacao", v), 0.45f);
}

// Golpe de espada: o choque seco e a lâmina cantando.
for (var v = 1; v <= 3; v++)
{
    var d = 1f + (v - 2) * 0.07f;

    // Espada: o choque seco e a lâmina cantando.
    var g = new Som(1.15f, 310 + v);
    g.Sopro(0, 0.09f, 2500, 8000, 0.18f);
    g.Estalo(0.06f, 0.010f, 1800, 9000, 0.9f);
    g.Estalo(0.06f, 0.030f, 300, 2500, 0.45f);
    g.Modos(0.06f, [(140 * d, 0.035f, 0.55f)]);
    // Pares quase iguais batem entre si e o metal "vibra".
    g.Modos(0.06f, [(1780 * d, 0.34f, 0.30f), (1794 * d, 0.30f, 0.20f), (2085 * d, 0.16f, 0.12f), (2930 * d, 0.18f, 0.24f),
        (3615 * d, 0.30f, 0.34f), (3633 * d, 0.26f, 0.22f), (4120 * d, 0.14f, 0.20f), (5240 * d, 0.16f, 0.12f)]);
    g.Salvar(pasta, Nome("espada", v), 0.6f);
}

// Vestir uma peça, de perto: pano e couro, o escudo assentando, a malha, a fivela e a correia rangendo.
for (var v = 1; v <= 3; v++)
{
    var d = 1f + (v - 2) * 0.08f;
    var r = new Random(400 + v);
    float Entre(float a, float b) => a + (b - a) * r.NextSingle();

    // Equipar, de perto: pano e couro, o escudo de madeira assentando, a malha de ferro, a fivela e a correia rangendo.
    var e = new Som(1.0f, 400 + v);
    e.Sopro(0, 0.16f, 350, 2400, 0.30f);
    e.Sopro(0.05f, 0.11f, 1500, 6000, 0.12f);
    // Madeira: quase tudo ruído em faixas estreitas, que soa menos "eletrônico" que um seno.
    const float Bate = 0.15f;
    e.Estalo(Bate, 0.030f, 90, 260, 1.0f);
    e.Estalo(Bate, 0.022f, 300, 620, 0.8f);
    e.Estalo(Bate, 0.014f, 750, 1400, 0.55f);
    e.Estalo(Bate, 0.004f, 2000, 8000, 0.7f);
    e.Modos(Bate, [(163 * d, 0.030f, 0.45f), (287 * d, 0.020f, 0.25f), (521 * d, 0.014f, 0.15f)]);
    // O quique do escudo.
    e.Estalo(Bate + 0.085f * d, 0.016f, 250, 900, 0.35f);
    // Malha: dezenas de anéis pequenos se tocando.
    for (var i = 0; i < 70; i++)
    {
        var u = r.NextSingle();
        var t = 0.17f + 0.38f * u * u;
        var forca = 0.11f * (1f - 0.8f * u) * r.NextSingle();
        e.Modos(t, [(Entre(3200, 8200), Entre(0.003f, 0.012f), forca)]);
        e.Estalo(t, 0.0012f, 4000, 11000, forca * 1.6f);
    }
    // Fivela.
    foreach (var (t, f) in ((float, float)[])[(0.50f, 0.45f), (0.565f, 0.3f)])
    {
        e.Estalo(t * d, 0.003f, 2500, 9000, f);
        e.Modos(t * d, [(2630 * d, 0.020f, f * 0.16f), (4410 * d, 0.012f, f * 0.1f)]);
    }
    // Correia de couro apertando: estalinhos cada vez mais juntos.
    for (var (t, passo) = (0.60f, 0.022f); t < 0.82f; t += passo, passo *= 0.9f)
        e.Estalo(t + Entre(-0.003f, 0.003f), 0.004f, 500, 1900, 0.22f * MathF.Sin(MathF.PI * (t - 0.59f) / 0.24f));
    e.Salvar(pasta, Nome("equipar", v), 0.7f);
}

// Grito dos inimigos, um médio, um agudo e um grave: na morte e na chegada da onda.
foreach (var (versao, semente, dur, f0, subida, boca) in ((int, int, float, float, float, float)[])[(1, 5, 1.15f, 190, 1.9f, 1f), (2, 9, 0.95f, 250, 1.6f, 1.15f), (3, 17, 1.30f, 135, 2.1f, 0.85f)])
{
    var grito = new Som(dur + 0.25f, semente);
    grito.Grito(dur, f0, subida, boca);
    grito.Salvar(pasta, Nome("grito", versao), 0.7f, 1.8f);
}

// Inimigo pequeno (a Lasca) morrendo: um "iááu" fino e curto, que sobe um nada e despenca.
foreach (var (versao, semente, dur, tom, subida, boca) in ((int, int, float, float, float, float)[])[(1, 41, 0.32f, 500, 1.3f, 2.0f), (2, 43, 0.27f, 600, 1.4f, 2.25f), (3, 47, 0.37f, 440, 1.25f, 1.85f)])
{
    var grito = new Som(dur + 0.16f, semente);
    grito.Grito(dur, tom, subida, boca);
    grito.Salvar(pasta, Nome("grito_pequeno", versao), 0.6f, 1.6f);
}

// Cristal colhido: um chacoalhar de lascas que sobe, com um sopro grave por baixo.
{
    var cristal = new Som(0.95f, 500);
    var r = new Random(500);
    float Entre(float x, float y) => x + (y - x) * r.NextSingle();
    float[] escala = [1174.66f, 1318.51f, 1760f, 1975.53f, 2349.32f, 2637.02f, 3520f];
    cristal.Sopro(0, 0.55f, 60, 260, 0.35f);
    for (var i = 0; i < 60; i++)
    {
        var u = i / 60f;
        var nota = escala[Math.Clamp((int)(u * 5) + r.Next(3), 0, escala.Length - 1)] * 2;
        cristal.Modos(0.05f + u * 0.6f + Entre(-0.012f, 0.012f), [(nota * Entre(0.995f, 1.005f), Entre(0.012f, 0.045f), 0.05f + 0.10f * MathF.Sin(MathF.PI * u))]);
    }
    cristal.Salvar(pasta, "colher_cristal", 0.4f, 1.2f);
}

// Golpe dos inimigos (pedra contra pedra) e machado na árvore.
for (var v = 1; v <= 3; v++)
{
    var d = 1f + (v - 2) * 0.09f;
    var r = new Random(700 + v);
    float Entre(float x, float y) => x + (y - x) * r.NextSingle();

    // Pedra contra pedra: o "crac" do choque, um segundo quique, o baque e as lascas caindo.
    var p = new Som(0.75f, 700 + v);
    void Choque(float t, float f)
    {
        p.Estalo(t, 0.0025f, 3000, 11000, 3.0f * f);
        p.Estalo(t, 0.012f, 900 * d, 1500 * d, 3.2f * f);
        p.Estalo(t, 0.009f, 1900 * d, 2800 * d, 2.8f * f);
        p.Estalo(t, 0.006f, 3300 * d, 4600 * d, 1.8f * f);
        p.Modos(t, [(1130 * d, 0.010f, 0.45f * f), (1870 * d, 0.008f, 0.35f * f), (2790 * d, 0.006f, 0.25f * f)]);
    }
    Choque(0, 1f);
    Choque(0.038f * d, 0.55f);
    p.Estalo(0.002f, 0.030f, 140, 520, 0.35f);
    p.Modos(0.002f, [(110 * d, 0.030f, 0.22f), (205 * d, 0.020f, 0.12f)]);
    for (var i = 0; i < 26; i++)
    {
        var u = r.NextSingle();
        var t = 0.07f + 0.45f * u * u;
        var f = 1.3f * (1f - 0.8f * u) * r.NextSingle();
        var hz = Entre(900, 3800);
        p.Estalo(t, Entre(0.0015f, 0.005f), hz, hz * 1.7f, f);
    }
    p.Salvar(pasta, Nome("golpe_pedra", v), 0.9f, 1.8f);

    // Machado na árvore: a lâmina morde a madeira ("tchac"), o tronco responde grave e saltam lascas.
    var m = new Som(0.45f, 710 + v);
    m.Estalo(0, 0.004f, 1800, 8000, 2.6f);
    m.Estalo(0.002f, 0.016f, 600 * d, 2600 * d, 3.0f);
    m.Estalo(0.004f, 0.035f, 180, 520, 1.0f);
    m.Modos(0.004f, [(96 * d, 0.038f, 0.4f), (262 * d, 0.030f, 0.55f), (431 * d, 0.018f, 0.4f), (1760 * d, 0.006f, 0.2f)]);
    for (var i = 0; i < 9; i++) m.Estalo(Entre(0.03f, 0.16f), Entre(0.0015f, 0.004f), 1500, 5000, 0.16f * r.NextSingle());
    m.Salvar(pasta, Nome("machado", v), 0.8f, 1.6f);
}

// Árvore marcada para cortar: folhas e galhos mexendo, um galho que parte e o resto assentando.
{
    var marcar = new Som(2.2f, 7);
    var r = new Random(7);
    float Entre(float a, float b) => a + (b - a) * r.NextSingle();
    void Folhas(float de, float ate, int quantas, float grave, float agudo, float forca)
    {
        for (var i = 0; i < quantas; i++)
        {
            var u = r.NextSingle();
            var meio = MathF.Sin(MathF.PI * (0.08f + 0.84f * u));
            marcar.Estalo(de + u * (ate - de), Entre(0.0015f, 0.007f), Entre(grave, grave * 1.6f), Entre(agudo * 0.7f, agudo), forca * meio * MathF.Pow(r.NextSingle(), 2f));
        }
    }
    void Graveto(float t, float forca)
    {
        marcar.Estalo(t, 0.004f, 900, 5200, forca);
        marcar.Modos(t, [(Entre(520, 900), 0.012f, forca * 0.12f), (Entre(1500, 2300), 0.008f, forca * 0.08f)]);
    }

    Folhas(0.00f, 0.30f, 40, 2200, 8000, 0.22f);
    marcar.Sopro(0.30f, 0.22f, 500, 3200, 0.30f);
    Folhas(0.30f, 0.55f, 70, 1800, 7000, 0.75f);
    Graveto(0.39f, 0.8f);
    Folhas(0.50f, 1.40f, 260, 2800, 9500, 0.42f);
    marcar.Sopro(0.50f, 0.95f, 2500, 7500, 0.07f);
    foreach (var t in (float[])[0.66f, 0.91f, 1.04f, 1.22f]) Graveto(t + Entre(-0.03f, 0.03f), Entre(0.25f, 0.5f));

    // O galho principal parte.
    Graveto(1.40f, 0.6f);
    marcar.Estalo(1.47f, 0.028f, 220, 4200, 1f);
    marcar.Modos(1.47f, [(128, 0.035f, 0.28f), (470, 0.018f, 0.16f), (815, 0.012f, 0.1f)]);
    marcar.Estalo(1.47f, 0.05f, 400, 2600, 0.9f);
    marcar.Estalo(1.455f, 0.012f, 1500, 7000, 0.6f);
    Folhas(1.50f, 1.75f, 70, 2000, 8000, 0.35f);
    Folhas(1.74f, 2.10f, 80, 700, 3200, 0.45f);
    Graveto(1.83f, 0.45f);
    Graveto(1.97f, 0.35f);
    marcar.Salvar(pasta, "marcar_arvore", 0.72f);
}

sealed class Som(float segundos, int semente, int taxa = 44100)
{
    private float[] _a = new float[(int)(segundos * taxa)];
    private readonly Random _sorteio = new(semente);

    private float Acaso(float de, float ate) => de + (ate - de) * _sorteio.NextSingle();

    private void Somar(float inicio, float[] outra)
    {
        var i0 = (int)(inicio * taxa);
        for (var i = 0; i < outra.Length && i0 + i < _a.Length; i++) _a[i0 + i] += outra[i];
    }

    /// <summary>Senos que somem: frequência, tempo até cair a um terço, e força.</summary>
    public void Modos(float inicio, (float Hz, float Queda, float Forca)[] modos)
    {
        var i0 = (int)(inicio * taxa);
        foreach (var (hz, queda, forca) in modos)
            for (var i = 0; i0 + i < _a.Length && i < queda * 9 * taxa; i++)
            {
                var t = i / (float)taxa;
                // Meio milissegundo de subida, para não dar clique.
                _a[i0 + i] += forca * MathF.Min(1f, t / 0.0005f) * MathF.Exp(-t / queda) * MathF.Sin(MathF.Tau * hz * t);
            }
    }

    /// <summary>Sino de cristal: parciais fora da série harmônica e um leve batimento.</summary>
    public void Cristal(float inicio, float nota, float queda, float forca) => Modos(inicio,
        [(nota, queda, forca), (nota * 1.003f, queda, forca * 0.5f), (nota * 2.76f, queda * 0.5f, forca * 0.3f), (nota * 5.4f, queda * 0.22f, forca * 0.14f)]);

    private float[] Ruido(int total, float grave, float agudo)
    {
        var r = new float[total];
        for (var i = 0; i < total; i++) r[i] = Acaso(-1, 1);
        Filtrar(r, grave, true);
        Filtrar(r, agudo, false);
        // Banda estreita fica fraca: iguala o volume.
        var media = MathF.Sqrt(r.Sum(x => x * x) / Math.Max(total, 1));
        for (var i = 0; i < total; i++) r[i] *= 0.35f / MathF.Max(media, 1e-5f);
        return r;
    }

    /// <summary>Filtro de segunda ordem (Butterworth): tira o que está abaixo ou acima do corte.</summary>
    private void Filtrar(float[] r, float corte, bool passaAlta)
    {
        var w = MathF.Tau * MathF.Min(corte, taxa * 0.45f) / taxa;
        float cos = MathF.Cos(w), alfa = MathF.Sin(w) / 1.4142f, a0 = 1 + alfa;
        var b1 = (passaAlta ? -(1 + cos) : 1 - cos) / a0;
        var b0 = MathF.Abs(b1) / 2;
        float a1 = -2 * cos / a0, a2 = (1 - alfa) / a0, x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (var i = 0; i < r.Length; i++)
        {
            var y = b0 * r[i] + b1 * x1 + b0 * x2 - a1 * y1 - a2 * y2;
            (x2, x1, y2, y1) = (x1, r[i], y1, y);
            r[i] = y;
        }
    }

    /// <summary>Ruído que começa forte e some.</summary>
    public void Estalo(float inicio, float queda, float grave, float agudo, float forca)
    {
        var r = Ruido((int)(queda * 7 * taxa), grave, agudo);
        for (var i = 0; i < r.Length; i++) r[i] *= forca * MathF.Exp(-i / (queda * taxa));
        Somar(inicio, r);
    }

    /// <summary>Ruído que cresce e some, como pano ou folhas.</summary>
    public void Sopro(float inicio, float duracao, float grave, float agudo, float forca)
    {
        var r = Ruido((int)(duracao * taxa), grave, agudo);
        for (var i = 0; i < r.Length; i++) r[i] *= forca * MathF.Pow(MathF.Sin(MathF.PI * i / r.Length), 2f);
        Somar(inicio, r);
    }

    /// <summary>Pedrinhas: estalos curtos espalhados, mais fortes no começo.</summary>
    public void Graos(float inicio, float duracao, int quantos, float grave, float agudo, float forca)
    {
        for (var n = 0; n < quantos; n++)
        {
            var u = duracao > 5f ? Acaso(0, 1) : MathF.Pow(Acaso(0, 1), 1.7f);
            var hz = Acaso(grave, agudo);
            Modos(inicio + u * duracao, [(hz, Acaso(0.002f, 0.009f), forca * Acaso(0.2f, 1f) * (duracao > 5f ? 1f : 1f - 0.7f * u))]);
        }
    }

    /// <summary>Nota que escorrega de uma altura a outra.</summary>
    public void Deslize(float inicio, float duracao, float de, float ate, float forca)
    {
        var r = new float[(int)(duracao * taxa)];
        var fase = 0f;
        for (var i = 0; i < r.Length; i++)
        {
            var u = i / (float)r.Length;
            fase += MathF.Tau * (de + (ate - de) * u * u) / taxa;
            r[i] = forca * MathF.Sin(MathF.PI * MathF.Sqrt(u)) * (MathF.Sin(fase) + 0.25f * MathF.Sin(2 * fase));
        }
        Somar(inicio, r);
    }

    /// <summary>Trompa: harmônicos que se abrem com a força do sopro.</summary>
    public void Trompa(float inicio, float duracao, float nota, float forca)
    {
        var r = new float[(int)(duracao * taxa)];
        for (var i = 0; i < r.Length; i++)
        {
            var t = i / (float)taxa;
            var ar = MathF.Min(1f, t / 0.18f) * MathF.Min(1f, (duracao - t) / 0.5f);
            var vibrato = 0.25f * MathF.Sin(MathF.Tau * 4.6f * t);
            for (var h = 1; h <= 10; h++) r[i] += MathF.Pow(ar, 1 + h * 0.25f) / MathF.Pow(h, 0.9f) * MathF.Sin(MathF.Tau * nota * h * t + h * vibrato);
            r[i] *= forca * 0.4f;
        }
        Somar(inicio, r);
    }

    /// <summary>Ruído contínuo com rajadas lentas.</summary>
    public void Vento(float duracao, float grave, float agudo, float forca, int rajadas)
    {
        var r = Ruido((int)(duracao * taxa), grave, agudo);
        float f1 = Acaso(0, 6), f2 = Acaso(0, 6);
        for (var i = 0; i < r.Length; i++)
        {
            var u = i / (float)r.Length;
            r[i] *= forca * (0.65f + 0.22f * MathF.Sin(MathF.Tau * rajadas * u + f1) + 0.13f * MathF.Sin(MathF.Tau * (rajadas * 2 + 1) * u + f2));
        }
        Somar(0, r);
    }

    /// <summary>Cantos curtos e espaçados: cada pássaro repete a própria frase.</summary>
    public void Passaros(float duracao, int cantos, float forca)
    {
        for (var n = 0; n < cantos; n++)
        {
            var inicio = (n + Acaso(0.1f, 0.8f)) * duracao / cantos;
            float baixo = Acaso(2300, 3600), alto = baixo * Acaso(1.15f, 1.5f), longe = Acaso(0.35f, 1f);
            var sobe = _sorteio.Next(2) == 0;
            var notas = _sorteio.Next(2, 6);
            for (var k = 0; k < notas; k++) Deslize(inicio + k * 0.15f, Acaso(0.06f, 0.11f), sobe ? baixo : alto, sobe ? alto : baixo, forca * longe);
        }
    }

    /// <summary>Três grilos, cada um com o seu ritmo: grupos de três pulsos agudos.</summary>
    public void Grilos(float duracao, float forca)
    {
        foreach (var (hz, ritmo, volume) in ((float, float, float)[])[(4150, 0.62f, 1f), (4480, 0.83f, 0.6f), (3820, 1.1f, 0.45f)])
            for (var t = Acaso(0, ritmo); t < duracao; t += ritmo * Acaso(0.95f, 1.08f))
                for (var k = 0; k < 3; k++)
                {
                    var r = new float[(int)(0.028f * taxa)];
                    for (var i = 0; i < r.Length; i++) r[i] = forca * volume * MathF.Sin(MathF.PI * i / r.Length) * MathF.Sin(MathF.Tau * hz * i / taxa);
                    Somar(t + k * 0.045f, r);
                }
    }

    /// <summary>Bolhas: notas curtas que sobem, o som de água correndo.</summary>
    public void Bolhas(float duracao, int quantas, float forca)
    {
        for (var n = 0; n < quantas; n++)
        {
            var hz = Acaso(380, 1300);
            Deslize(Acaso(0, duracao), Acaso(0.025f, 0.08f), hz, hz * Acaso(1.2f, 1.7f), forca * Acaso(0.2f, 1f));
        }
    }

    /// <summary>Mistura o fim no começo e corta a sobra: o último instante passa a continuar no primeiro.</summary>
    public void Emendar(float tempo)
    {
        var sobra = (int)(tempo * taxa);
        var fim = _a.Length - sobra;
        for (var i = 0; i < sobra; i++)
        {
            var u = i / (float)sobra;
            // Potência constante: sons diferentes somados assim não perdem volume no meio.
            _a[i] = _a[i] * MathF.Sin(u * MathF.PI / 2) + _a[fim + i] * MathF.Cos(u * MathF.PI / 2);
        }
        _a = _a[..fim];
        _continuo = true;
    }

    private bool _continuo;

    /// <summary>Cordas vocais (dente de serra trêmulo) nas ressonâncias de uma garganta, com sopro e um eco curto.</summary>
    public void Grito(float duracao, float tom, float subida, float boca)
    {
        var n = (int)(duracao * taxa);
        var fonte = new float[n];
        float fase = 0, fase2 = 0, tremor = 0;
        for (var i = 0; i < n; i++)
        {
            var u = i / (float)n;
            // Sobe depressa, segura tremendo e despenca.
            var altura = u < 0.3f ? 1 + (subida - 1) * MathF.Sin(u / 0.3f * MathF.PI / 2) : subida * (1 - 0.55f * MathF.Pow((u - 0.3f) / 0.7f, 2));
            tremor += (Acaso(-1, 1) - tremor) * 0.004f;
            var hz = tom * 1.25f * altura * (1 + 0.5f * tremor + 0.025f * MathF.Sin(MathF.Tau * 7.5f * i / taxa));
            fase = (fase + hz / taxa) % 1f;
            fase2 = (fase2 + hz * 0.503f / taxa) % 1f;
            var rouco = 0.7f + 0.3f * MathF.Sin(MathF.Tau * 43 * i / taxa + 5 * tremor);
            fonte[i] = ((2 * fase - 1) + 0.55f * (2 * fase2 - 1)) * rouco + Acaso(-0.5f, 0.5f) * (0.35f + 0.9f * u * u);
        }
        // Realça os agudos: sem isto o grito sai abafado.
        for (var i = n - 1; i > 0; i--) fonte[i] -= 0.92f * fonte[i - 1];

        var voz = new float[n];
        foreach (var (hz, largura, forca) in ((float, float, float)[])[(430, 110, 0.7f), (760, 130, 1.3f), (1150, 180, 0.9f), (2600, 400, 0.12f)])
        {
            float y1 = 0, y2 = 0;
            for (var i = 0; i < n; i++)
            {
                var u = i / (float)n;
                // A boca abre no começo e fecha no fim.
                var f = hz * boca * (0.78f + 0.3f * MathF.Sin(MathF.PI * MathF.Min(1, u * 1.2f)));
                var p = MathF.Exp(-MathF.PI * largura / taxa);
                var y = (1 - p) * fonte[i] + 2 * p * MathF.Cos(MathF.Tau * f / taxa) * y1 - p * p * y2;
                (y2, y1) = (y1, y);
                voz[i] += forca * y;
            }
        }

        for (var i = 0; i < n && i < _a.Length; i++)
        {
            var u = i / (float)n;
            _a[i] += voz[i] * MathF.Min(1, u / 0.06f) * MathF.Min(1, (1 - u) / 0.22f);
        }
        foreach (var (atraso, ganho) in ((float, float)[])[(0.047f, 0.28f), (0.083f, 0.2f), (0.131f, 0.14f)])
            for (var i = _a.Length - 1; i >= (int)(atraso * taxa); i--) _a[i] += ganho * _a[i - (int)(atraso * taxa)];
    }

    public void Salvar(string pasta, string nome, float pico, float saturacao = 1.4f)
    {
        var maior = _a.Max(MathF.Abs);
        for (var i = 0; i < _a.Length; i++)
        {
            // Satura de leve, para o corpo do som aparecer mais do que o estalo.
            _a[i] = MathF.Tanh(_a[i] / maior * saturacao) / MathF.Tanh(saturacao) * pico;
            if (!_continuo) _a[i] *= MathF.Min(1f, (_a.Length - 1 - i) / (0.02f * taxa));
        }

        var bytes = new byte[44 + _a.Length * 2];
        "RIFF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), bytes.Length - 8);
        "WAVEfmt "u8.CopyTo(bytes.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), taxa);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), taxa * 2);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(34), 16);
        "data"u8.CopyTo(bytes.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(40), _a.Length * 2);
        for (var i = 0; i < _a.Length; i++) BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(44 + i * 2), (short)(_a[i] * 32767f));
        File.WriteAllBytes(Path.Combine(pasta, nome + ".wav"), bytes);
        Console.WriteLine($"{nome}: {_a.Length / (float)taxa:0.00} s");
    }
}
