using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Fornos que guardam tudo dentro do corpo, o abrigo da fundição e o estrado de barras.</summary>
public class FundicaoTestes
{
    private const int Chao = 8;
    private const string Lenha = "base:lenha", Ferro = "base:minerio_ferro", Barra = "base:barra_ferro", Cobre = "base:barra_cobre";

    private readonly Mundo _mundo = new(32, 32, 32);

    private Colonia.Colonia Criar(int gelmos)
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:pedra"));
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, []), Base.Tudo, []);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("M" + i, Em(3 + i, 3));
        return colonia;
    }

    private static Celula Em(int x, int z) => new(x, Chao, z);

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static int Total(Colonia.Colonia colonia, string tipo) => colonia.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);
    private static int Em(Colonia.Colonia colonia, int x, int z) => colonia.ItemEm(Em(x, z))?.Quantidade ?? 0;

    /// <summary>Monta de verdade, com o material do custo.</summary>
    private static Posto Montar(Colonia.Colonia colonia, string tipo, Celula canto)
    {
        var posto = colonia.CriarPosto(tipo, canto)!;
        var x = 3;
        foreach (var (item, quantos) in posto.Tipo.Custo!) colonia.CriarItem(item, Em(x += 2, 6), quantos);
        for (var i = 0; i < 180 * 20 && !posto.Pronto; i++) colonia.Tick();
        Assert.True(posto.Pronto);
        return posto;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Quem_funde_fica_na_frente_da_boca_ou_ao_lado_com_a_frente_tapada(bool tapada)
    {
        var colonia = Criar(1);
        var forno = Montar(colonia, "base:fornalha", Em(14, 14));
        if (tapada)
            for (var x = 13; x < 17; x++) _mundo.Definir(x, Chao, 16, Base.Blocos.IndiceDe("base:pedra"));
        colonia.EscolherReceita(forno, 1);
        colonia.CriarItem(Ferro, Em(10, 10), 20);
        colonia.CriarItem(Lenha, Em(12, 10), 2);
        for (var i = 0; i < 200 * 20 && !colonia.Gelmos.Any(g => g.Trabalhando && g.Tarefa?.Posto == forno); i++) colonia.Tick();
        var quem = colonia.Gelmos.Single(g => g.Trabalhando);
        Assert.Equal(tapada, quem.Celula != Em(14, 16));
        Passar(colonia, 90);
        Assert.Equal(2, Total(colonia, Barra));
    }

    [Fact]
    public void Forno_cheio_para_com_quatro_barras_e_nao_devolve_o_minerio()
    {
        var colonia = Criar(3);
        var forno = Montar(colonia, "base:fornalha", Em(14, 14));
        colonia.EscolherReceita(forno, 1);
        colonia.CriarItem(Ferro, Em(10, 10), 100);
        colonia.CriarItem(Lenha, Em(12, 10), 4);
        colonia.CriarItem(Lenha, Em(8, 10), 4);
        Passar(colonia, 300);
        Assert.Equal((4, 4), (Total(colonia, Barra), Em(colonia, 14, 15)));
        Assert.Equal(Motivo.EstradoCheio, forno.Impedimento);
        Assert.Equal((40, 4), (Em(colonia, 14, 14), Em(colonia, 15, 14)));
        Assert.DoesNotContain(colonia.Tarefas, t => t.Ativa);
        Assert.All(colonia.Gelmos, g => Assert.False(g.Celula is { X: 14 or 15, Z: 14 or 15 }));
    }

    [Fact]
    public void Barras_vao_de_quatro_em_quatro_para_o_estrado_ate_32()
    {
        var colonia = Criar(3);
        Montar(colonia, "base:estrado_barras", Em(20, 20));
        for (var i = 0; i < 5; i++) colonia.CriarItem(Barra, Em(5 + 2 * i, 10), 8);
        var maior = 0;
        for (var i = 0; i < 180 * 20; i++)
        {
            colonia.Tick();
            maior = Math.Max(maior, colonia.Gelmos.Max(g => g.Item?.Quantidade ?? 0));
        }
        Assert.Equal(4, maior);
        Assert.Equal((32, 40), (colonia.Itens.Where(i => colonia.ItemGuardadoEm(i.Celula) == Barra).Sum(i => i.Quantidade), Total(colonia, Barra)));

        // Desmontado, nenhum monte do chão passa da pilha.
        colonia.RemoverPosto(colonia.Postos[0]);
        Assert.Equal(40, Total(colonia, Barra));
        Assert.All(colonia.Itens.Where(i => i.Tipo == Barra), i => Assert.InRange(i.Quantidade, 1, 8));
    }

    [Fact]
    public void Fundicao_enche_a_frente_depois_o_abrigo_e_so_entao_para()
    {
        var colonia = Criar(4);
        var fundicao = Montar(colonia, "base:fundicao", Em(14, 14));
        colonia.EscolherReceita(fundicao, 1);
        var abrigou = 0;
        for (var s = 0; s < 900 && fundicao.Impedimento != Motivo.EstradoCheio; s++)
        {
            if (Total(colonia, Ferro) < 60) colonia.CriarItem(Ferro, Em(10, 10), 60);
            if (Total(colonia, Lenha) < 4) colonia.CriarItem(Lenha, Em(12, 10), 4);
            Passar(colonia, 1);
            var frente = Em(colonia, 15, 16) + Em(colonia, 16, 16) + Em(colonia, 17, 16);
            var abrigo = Em(colonia, 14, 14) + Em(colonia, 14, 15) + Em(colonia, 14, 16);
            if (abrigou == 0 && abrigo > 0) abrigou = frente + abrigo;
            Assert.True(frente <= 18 && abrigo <= 24);
        }
        // Só leva para o abrigo quando a frente está enchendo.
        Assert.InRange(abrigou, 15, 18);
        Assert.Equal(Motivo.EstradoCheio, fundicao.Impedimento);
        Assert.Equal(42, Total(colonia, Barra));
        Assert.Equal((8, 8, 8), (Em(colonia, 14, 14), Em(colonia, 14, 15), Em(colonia, 14, 16)));
    }

    [Fact]
    public void Fundicao_gasta_cinco_de_minerio_por_barra()
    {
        var colonia = Criar(3);
        var fundicao = Montar(colonia, "base:fundicao", Em(14, 14));
        colonia.EscolherReceita(fundicao, 1);
        colonia.CriarItem(Ferro, Em(10, 10), 40);
        colonia.CriarItem(Lenha, Em(12, 10), 4);
        Passar(colonia, 200);
        Assert.Equal((8, 0, 0), (Total(colonia, Barra), Total(colonia, Ferro), Total(colonia, Lenha)));
        Assert.Empty(colonia.Tarefas);
    }

    [Fact]
    public void Trocar_o_metal_da_fundicao_solta_o_estoque_e_as_barras_sem_perder_nada()
    {
        var colonia = Criar(3);
        var fundicao = Montar(colonia, "base:fundicao", Em(14, 14));
        colonia.EscolherReceita(fundicao, 1);
        colonia.CriarItem(Ferro, Em(10, 10), 90);
        colonia.CriarItem(Lenha, Em(12, 10), 1);
        Passar(colonia, 90);
        Assert.Equal((2, 80), (Total(colonia, Barra), Total(colonia, Ferro)));
        colonia.EscolherReceita(fundicao, 0);
        Assert.Equal((2, 80), (Total(colonia, Barra), Total(colonia, Ferro)));
        Assert.DoesNotContain(colonia.Itens, i => i.Tipo is Barra or Ferro && colonia.ItemGuardadoEm(i.Celula) is not null);
        Assert.DoesNotContain(colonia.Itens, i => i.Tipo == Ferro && i.Quantidade > 100);
    }

    [Fact]
    public void Fundicao_desmontada_devolve_tudo()
    {
        var colonia = Criar(3);
        var fundicao = Montar(colonia, "base:fundicao", Em(14, 14));
        colonia.EscolherReceita(fundicao, 1);
        colonia.CriarItem(Ferro, Em(10, 10), 100);
        colonia.CriarItem(Ferro, Em(8, 10), 50);
        Passar(colonia, 90);
        Assert.Equal(150, Em(colonia, 18, 16));
        colonia.RemoverPosto(fundicao);
        Assert.Equal((150, 4, 4, 16), (Total(colonia, Ferro), Total(colonia, Barra), Total(colonia, Cobre), Total(colonia, "base:tabua")));
        Assert.All(colonia.Itens, i => Assert.True(i.Quantidade <= Base.Tudo.Itens[i.Tipo].Pilha));
        // Alguém volta a poder andar por ali.
        var ir = colonia.OrdenarPegar(colonia.Gelmos[0], colonia.Itens.First(i => i.Tipo == Ferro));
        Passar(colonia, 20);
        Assert.Equal(EstadoTarefa.Concluida, ir.Estado);
    }

    [Fact]
    public void Lugar_no_meio_do_corpo_e_recusado()
    {
        var catalogos = Catalogos.Carregar(Path.Combine(AppContext.BaseDirectory, "mods"), "base");
        var erro = Assert.Throws<FormatException>(() => catalogos.CarregarPostos("base",
            """[{ "id": "base:x", "nome": "x", "lugares": [["#", "#", "#"], ["#", "#1", "#"], ["#", "#>", "#"]], "receita": { "entra": { "base:minerio_ferro": 10 }, "sai": "base:barra_ferro", "segundos": 1, "acao": "a" } }]"""));
        Assert.Contains("ninguém alcança", erro.Message);
    }

    [Theory]
    [InlineData("""{ "#9": 4 }""")]
    [InlineData("""{ "#1": 0 }""")]
    [InlineData("""{ "#1": 9 }""")]
    public void Capacidade_que_nao_serve_e_recusada(string cabe)
    {
        var json = """[{ "id": "base:x", "nome": "x", "lugares": [["#1", "#>"]], "cabe": CABE, "receita": { "entra": { "base:minerio_ferro": 10 }, "sai": "base:barra_ferro", "segundos": 1, "acao": "a" } }]""";
        var catalogos = Catalogos.Carregar(Path.Combine(AppContext.BaseDirectory, "mods"), "base");
        catalogos.CarregarPostos("base", json.Replace("base:x", "base:bom").Replace("CABE", """{ "#1": 10 }"""));
        Assert.Throws<FormatException>(() => catalogos.CarregarPostos("base", json.Replace("CABE", cabe)));
    }

    [Fact]
    public void Armeiro_guarda_cinco_de_cada_e_quem_veste_leva_uma_so()
    {
        const string Espada = "base:espada";
        var colonia = Criar(3);
        Montar(colonia, "base:suporte_armas", Em(16, 16));
        for (var i = 0; i < 7; i++) colonia.CriarItem(Espada, Em(6 + i, 10));
        Passar(colonia, 120);
        Assert.Equal((5, 7), (Em(colonia, 16, 16), Total(colonia, Espada)));

        var gelmo = colonia.Gelmos[0];
        colonia.OrdenarVestir(gelmo, colonia.ItemEm(Em(16, 16))!);
        for (var i = 0; i < 60 * 20 && gelmo.Equipamentos.Count == 0; i++) colonia.Tick();
        Assert.Equal((1, 6), (gelmo.Equipamentos["mao_d"].Quantidade, Total(colonia, Espada)));
        // A que sobrou no chão ocupa o gancho vago.
        Passar(colonia, 60);
        Assert.Equal(5, Em(colonia, 16, 16));
    }

    [Fact]
    public void Forja_leva_a_peca_da_bigorna_para_o_armeiro_e_faz_a_seguinte()
    {
        var colonia = Criar(3);
        var forja = Montar(colonia, "base:armeiro", Em(12, 12));
        Montar(colonia, "base:suporte_armas", Em(18, 18));
        colonia.Encomendar(forja, 0, 2);
        colonia.Encomendar(forja, 2);
        colonia.CriarItem(Barra, Em(8, 10), 8);
        colonia.CriarItem(Barra, Em(9, 10), 4);
        colonia.CriarItem("base:tabua", Em(10, 10), 4);
        for (var i = 0; i < 300 * 20 && !(Em(colonia, 18, 18) == 2 && Em(colonia, 20, 18) == 1); i++)
        {
            colonia.Tick();
            Assert.All(colonia.Gelmos, g => Assert.False(g.Celula is { X: >= 12 and <= 14, Z: 12 }));
            if (colonia.Gelmos.FirstOrDefault(g => g.Trabalhando && g.Tarefa?.Tipo == TipoTarefa.Produzir) is { } ferreiro) Assert.Equal(Em(14, 13), ferreiro.Celula);
        }
        Assert.Equal((2, 1), (Em(colonia, 18, 18), Em(colonia, 20, 18)));
    }

    [Fact]
    public void A_liga_junta_tres_metais_e_a_fundicao_nao_segura_todas_as_barras()
    {
        var colonia = Criar(3);
        var fundicao = Montar(colonia, "base:fundicao", Em(14, 14));
        colonia.EscolherReceita(fundicao, fundicao.Tipo.Opcoes.ToList().FindIndex(r => r.Sai == "base:barra_bronze"));
        for (var i = 0; i < 4; i++) colonia.CriarItem(Barra, Em(8 + i, 10), 8);
        colonia.CriarItem(Cobre, Em(8, 8), 8);
        Passar(colonia, 90);
        Assert.Equal(8, Em(colonia, 18, 16));
        Assert.Equal(("base:barra_estanho", 1), fundicao.Falta);
        colonia.CriarItem("base:barra_estanho", Em(8, 6), 2);
        Passar(colonia, 150);
        Assert.Equal((8, 24, 2, 0), (Total(colonia, "base:barra_bronze"), Total(colonia, Barra), Total(colonia, Cobre), Total(colonia, "base:barra_estanho")));
    }

    [Fact]
    public void Estanho_vira_barra_na_fornalha_e_o_estrado_guarda_os_quatro_metais()
    {
        var colonia = Criar(3);
        Montar(colonia, "base:estrado_barras", Em(18, 18));
        var fornalha = Montar(colonia, "base:fornalha", Em(14, 14));
        colonia.EscolherReceita(fornalha, fornalha.Tipo.Opcoes.ToList().FindIndex(r => r.Sai == "base:barra_estanho"));
        colonia.CriarItem("base:minerio_estanho", Em(10, 10), 20);
        colonia.CriarItem(Lenha, Em(12, 10), 2);
        colonia.CriarItem("base:barra_bronze", Em(8, 10), 4);
        Passar(colonia, 150);
        Assert.Equal((2, 4), (Guardadas("base:barra_estanho"), Guardadas("base:barra_bronze")));

        int Guardadas(string tipo) => colonia.Itens.Where(i => i.Tipo == tipo && colonia.ItemGuardadoEm(i.Celula) == tipo).Sum(i => i.Quantidade);
    }
}
