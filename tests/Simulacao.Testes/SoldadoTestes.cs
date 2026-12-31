using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Até onde chega cada arma: a espada bate no bloco vizinho e a lança, a dois blocos. Não mede equilíbrio.</summary>
public class SoldadoTestes
{
    private const int Chao = 8;
    private readonly Mundo _mundo = new(48, 32, 48);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private Colonia.Colonia Criar()
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++) _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        return new Colonia.Colonia(new Navegacao(_mundo, 0f, []), Base.Tudo, []);
    }

    private static int Distancia(Celula a, Celula b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z));

    /// <summary>A que distância ele estava no primeiro golpe que acertou, ou nulo se não acertou nenhum.</summary>
    private static int? PrimeiroGolpe(Colonia.Colonia colonia, Gelmo gelmo, Oco oco, int segundos = 20)
    {
        for (var i = 0; i < Colonia.Colonia.TicksPorSegundo * segundos; i++)
        {
            var vida = oco.Vida;
            colonia.Tick();
            if (oco.Vida < vida) return Distancia(gelmo.Celula, oco.Celula);
        }
        return null;
    }

    /// <summary>Os custos definidos para cada conjunto: barras de cobre, de ferro e de bronze.</summary>
    [Theory]
    [InlineData("guerreiro de cobre", 10, 0, 0, 11, 2)]
    [InlineData("lanceiro de ferro", 0, 4, 0, 6, 5)]
    [InlineData("guerreiro de ferro", 0, 18, 0, 10, 0)]
    [InlineData("guerreiro de bronze", 0, 0, 18, 10, 0)]
    [InlineData("lanceiro de bronze", 0, 1, 19, 22, 0)]
    public void Cada_conjunto_se_faz_na_forja(string soldado, int cobre, int ferro, int bronze, int tabuas, int tecidos)
    {
        var receitas = Colonia.Colonia.Soldados[soldado].Select(peca => Base.Tudo.Postos["base:armeiro"].Opcoes.Single(r => r.Sai == peca)).ToList();
        int Gasta(string item) => receitas.Sum(r => r.Entra.GetValueOrDefault("base:" + item));
        Assert.Equal((cobre, ferro, bronze, tabuas, tecidos), (Gasta("barra_cobre"), Gasta("barra_ferro"), Gasta("barra_bronze"), Gasta("tabua"), Gasta("tecido")));
    }

    [Fact]
    public void A_lanca_de_bronze_junta_tres_materiais_na_forja()
    {
        var colonia = Criar();
        colonia.CriarGelmo("G", Em(10, 10));
        var forja = colonia.CriarPosto("base:armeiro", Em(14, 14))!;
        foreach (var (tipo, quantos) in forja.Tipo.Custo!) colonia.CriarItem(tipo, Em(10, 14), quantos);
        colonia.Encomendar(forja, forja.Tipo.Opcoes.ToList().FindIndex(r => r.Sai == "base:lanca_liga"));
        foreach (var (tipo, quantos) in new[] { ("base:tabua", 6), ("base:barra_ferro", 1), ("base:barra_bronze", 1) }) colonia.CriarItem(tipo, Em(10, 17), quantos);
        for (var i = 0; i < 120 * Colonia.Colonia.TicksPorSegundo; i++) colonia.Tick();
        Assert.Equal("base:lanca_liga", Assert.Single(colonia.Itens).Tipo);
    }

    [Fact]
    public void O_lanceiro_de_bronze_aguenta_uma_vez_e_meia_o_guerreiro()
    {
        var colonia = Criar();
        float Passa(string soldado, int x) => 1f - colonia.DefesaDe(colonia.CriarSoldadoNaHora(soldado, Em(x, 24)));
        Assert.Equal(1.5f, Passa("guerreiro de bronze", 20) / Passa("lanceiro de bronze", 24), 0.1f);
    }

    [Theory]
    [InlineData("guerreiro de cobre", 1)]
    [InlineData("guerreiro de ferro", 1)]
    [InlineData("guerreiro de bronze", 1)]
    public void Cada_arma_acerta_na_sua_distancia(string soldado, int blocos)
    {
        var colonia = Criar();
        var gelmo = colonia.CriarSoldadoNaHora(soldado, Em(30, 24));
        Assert.Equal(blocos, colonia.AlcanceDe(gelmo));
        Assert.Equal(blocos, PrimeiroGolpe(colonia, gelmo, colonia.CriarInimigo("base:vulto", Em(24, 24))!));
    }

    [Theory]
    [InlineData("guerreiro de ferro", 0f)]
    [InlineData("lanceiro de ferro", 2.5f)]
    public void Vindo_de_qualquer_lado_o_golpe_nao_sai_no_vazio(string soldado, float limite)
    {
        foreach (var (x, z) in new[] { (30, 30), (18, 30), (31, 27), (24, 17), (17, 21) })
        {
            var colonia = Criar();
            var gelmo = colonia.CriarSoldadoNaHora(soldado, Em(x, z));
            var oco = colonia.CriarInimigo("base:vulto", Em(24, 24))!;
            Assert.NotNull(PrimeiroGolpe(colonia, gelmo, oco));
            var (dx, dz) = (gelmo.Posicao.X - oco.Posicao.X, gelmo.Posicao.Z - oco.Posicao.Z);
            if (soldado.StartsWith("lanceiro")) Assert.InRange(MathF.Sqrt(dx * dx + dz * dz), 0f, limite + 0.15f);
            else Assert.Equal(1, Distancia(gelmo.Celula, oco.Celula));
        }
    }

    [Fact]
    public void Lanca_nao_atravessa_muro()
    {
        var colonia = Criar();
        // O Gelmo fica preso a dois blocos do inimigo, com um muro no meio.
        for (var y = Chao; y < Chao + 3; y++)
        for (var z = 22; z <= 26; z++)
        for (var x = 25; x <= 28; x++)
            if (x is 25 or 28 || z is 22 or 26) _mundo.Definir(x, y, z, Base.Blocos.IndiceDe("base:pedra"));
        var gelmo = colonia.CriarSoldadoNaHora("lanceiro de ferro", Em(26, 24));
        Assert.Equal(Em(26, 24), gelmo.Celula);
        Assert.Null(PrimeiroGolpe(colonia, gelmo, colonia.CriarInimigo("base:vulto", Em(24, 24))!, 2));
    }

    /// <summary>Cada golpe no inimigo: quando, a que distância do centro dele e quanto tirou.</summary>
    private static List<(double Quando, float Longe, float Dano)> Golpes(Colonia.Colonia colonia, Gelmo gelmo, Oco oco, float segundos)
    {
        var golpes = new List<(double, float, float)>();
        for (var i = 0; i < Colonia.Colonia.TicksPorSegundo * segundos && colonia.Ocos.Contains(oco); i++)
        {
            var vida = oco.Vida;
            colonia.Tick();
            var (dx, dz) = (gelmo.Celula.Centro.X - oco.Posicao.X, gelmo.Celula.Centro.Z - oco.Posicao.Z);
            if (oco.Vida < vida) golpes.Add((colonia.Agora, MathF.Sqrt(dx * dx + dz * dz), vida - oco.Vida));
        }
        return golpes;
    }

    [Theory]
    [InlineData("lanceiro de ferro", "base:vulto", 19, 24, 10)]
    [InlineData("lanceiro de ferro", "base:vulto", 23, 16, 10)]
    [InlineData("lanceiro de ferro", "base:lasca", 19, 24, 10)]
    [InlineData("lanceiro de ferro", "base:colosso", 19, 24, 10)]
    [InlineData("lanceiro de bronze", "base:vulto", 19, 24, 13)]
    [InlineData("lanceiro de bronze", "base:colosso", 20, 28, 13)]
    public void Lanca_acerta_um_critico_quando_ele_entra_e_outro_quando_sai(string soldado, string inimigo, int x, int z, float fraco)
    {
        var colonia = Criar();
        // O lanceiro está no caminho entre o inimigo e o Coração.
        colonia.CriarPosto("base:coracao", Em(39, 23));
        var gelmo = colonia.CriarSoldadoNaHora(soldado, Em(31, 24));
        var oco = colonia.CriarInimigo(inimigo, Em(x, z))!;
        var golpes = Golpes(colonia, gelmo, oco, 9);
        var corpo = oco.Tipo.Corpo;
        Assert.True(golpes.Count >= 3, "poucos golpes");
        // Entrando no segundo bloco, saindo dele e, daí em diante, fraco.
        Assert.InRange(golpes[0].Longe, corpo + 1.3f, corpo + 1.51f);
        Assert.InRange(golpes[1].Longe, corpo + 0.49f, corpo + 0.85f);
        Assert.Equal([2 * fraco, 2 * fraco], golpes.Take(2).Select(g => g.Dano));
        Assert.Equal(fraco, golpes[2].Dano, 0.01f);
        Assert.InRange(golpes[2].Quando - golpes[1].Quando, 0.85, 1);
    }

    [Theory]
    [InlineData("lanceiro de ferro", 24, 14)]
    [InlineData("lanceiro de bronze", 24, 14)]
    [InlineData("lanceiro de ferro", 20, 34)]
    [InlineData("lanceiro de bronze", 26, 33)]
    public void Lanceiro_alcanca_quem_passa_andando(string soldado, int x, int z)
    {
        var colonia = Criar();
        colonia.CriarPosto("base:coracao", Em(43, 23));
        var oco = colonia.CriarInimigo("base:vulto", Em(18, 24))!;
        var gelmo = colonia.CriarSoldadoNaHora(soldado, Em(x, z));
        var golpes = Golpes(colonia, gelmo, oco, 11);
        Assert.True(golpes.Count >= 2, "não alcançou");
        Assert.All(golpes.Take(2), g => Assert.InRange(g.Longe, 1.4f, 2.61f));
    }

    [Fact]
    public void Inimigo_parado_a_dois_blocos_nao_leva_critico_sem_parar()
    {
        var colonia = Criar();
        var gelmo = colonia.CriarSoldadoNaHora("lanceiro de ferro", Em(30, 24));
        var oco = colonia.CriarInimigo("base:colosso", Em(24, 24))!;
        // Sem isto ele iria para cima do lanceiro.
        oco.Inalcancaveis[gelmo] = 1e9;
        var golpes = Golpes(colonia, gelmo, oco, 20);
        // Uma dupla e um descanso, várias vezes: no fim, menos dano por segundo que a espada de ferro.
        Assert.All(golpes.Zip(golpes.Skip(2)), p => Assert.True(p.Second.Quando - p.First.Quando > 2.6));
        var porSegundo = golpes.Skip(1).Sum(g => g.Dano) / (golpes[^1].Quando - golpes[0].Quando);
        Assert.InRange(porSegundo, 12 / 0.9, 16 / 0.9);
    }

    [Fact]
    public void Encostada_a_lanca_fica_entre_o_martelo_e_a_espada_de_cobre_e_a_de_bronze_passa_um_pouco()
    {
        var colonia = Criar();
        float Golpe(string soldado) => colonia.GolpeDe(colonia.CriarSoldadoNaHora(soldado, Em(20, 20)));
        var (nada, cobre) = (colonia.GolpeDe(colonia.CriarGelmo("A", Em(10, 10))), Golpe("guerreiro de cobre"));
        Assert.InRange(Golpe("lanceiro de ferro"), nada + 1f, cobre - 1f);
        Assert.InRange(Golpe("lanceiro de bronze"), cobre + 0.5f, cobre + 2f);
    }

    [Fact]
    public void Lanceiro_de_bronze_aguenta_mais_que_o_guerreiro_de_bronze()
    {
        var colonia = Criar();
        float Defesa(string soldado) => colonia.DefesaDe(colonia.CriarSoldadoNaHora(soldado, Em(20, 20)));
        Assert.True(1f - Defesa("lanceiro de bronze") <= 0.8f * (1f - Defesa("guerreiro de bronze")));
    }

    [Fact]
    public void Soldado_vem_vestido_e_so_luta()
    {
        var colonia = Criar();
        foreach (var (soldado, pecas) in Colonia.Colonia.Soldados)
        {
            var gelmo = colonia.CriarSoldadoNaHora(soldado, Em(20, 20));
            Assert.Equal(pecas.Order(StringComparer.Ordinal), gelmo.Equipamentos.Values.Select(i => i.Tipo).Order(StringComparer.Ordinal));
            Assert.True(colonia.SoLuta(gelmo));
        }
    }
}
