using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

public class ProducaoTestes(ITestOutputHelper saida)
{
    private const int Chao = 8;
    private const string Lenha = "base:lenha", Fibra = "base:fibra", Corda = "base:corda", Minerio = "base:minerio_ferro", Barra = "base:barra_ferro";
    private const string Bloco = Colonia.Colonia.BlocoDePedra;

    private readonly Mundo _mundo = new(32, 32, 32);

    private Colonia.Colonia Criar(int gelmos, params Planta[] plantas)
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:pedra"));
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, plantas), Base.Tudo, plantas);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("M" + i, Em(3 + i, 3));
        return colonia;
    }

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static int Total(Colonia.Colonia colonia, string tipo) => colonia.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);

    [Theory]
    [InlineData("base:pinheiro", "cortar", Lenha, 4)]
    [InlineData("base:carvalho", "cortar", Lenha, 6)]
    [InlineData("base:arbusto", "colher", Fibra, 3)]
    [InlineData("base:tufo", "colher", Fibra, 1)]
    public void Planta_coletada_rende_e_some(string tipo, string coleta, string item, int quantos)
    {
        var colonia = Criar(1, new Planta(tipo, 10.5f, Chao, 10.5f, 0, 1f));
        Assert.Null(colonia.PedirColeta(Em(10, 10), "minerar"));
        Assert.NotNull(colonia.PedirColeta(Em(10, 10), coleta));
        Passar(colonia, 20);
        Assert.Empty(colonia.Tarefas);
        Assert.Equal(quantos, Total(colonia, item));
        Assert.Null(colonia.PedirColeta(Em(10, 10)));
    }

    [Fact]
    public void Arvore_cortada_libera_a_escavacao_que_esperava()
    {
        var colonia = Criar(2, new Planta("base:carvalho", 10.5f, Chao, 10.5f, 0, 1f));
        var cavar = colonia.PedirCavar(Em(10, 10, Chao - 1))!;
        Passar(colonia, 3);
        Assert.Equal(Motivo.PlantaEmCima, cavar.Motivo);
        colonia.PedirColeta(Em(10, 10));
        Passar(colonia, 30);
        Assert.Equal(EstadoTarefa.Concluida, cavar.Estado);
    }

    [Fact]
    public void Bancada_e_montada_com_lenha_e_faz_corda_com_3_fibras()
    {
        var colonia = Criar(2);
        var bancada = colonia.CriarPosto("base:bancada", Em(10, 10))!;
        Passar(colonia, 2);
        Assert.False(bancada.Pronto);
        Assert.Equal((Lenha, 3), bancada.Falta);

        colonia.CriarItem(Lenha, Em(6, 6), 4);
        colonia.CriarItem(Fibra, Em(6, 9), 7);
        Passar(colonia, 90);
        Assert.True(bancada.Pronto);
        Assert.Equal(1, Total(colonia, Lenha));
        Assert.Equal(2, Total(colonia, Corda));
        Assert.Equal(1, Total(colonia, Fibra));
        Assert.Equal((Fibra, 2), bancada.Falta);
        Assert.Empty(colonia.Tarefas);
        // Ninguém atravessa nem fica em cima do corpo da bancada.
        colonia.OrdenarIr(colonia.Gelmos, Em(10, 10));
        Passar(colonia, 10);
        Assert.DoesNotContain(colonia.Gelmos, m => m.Celula == Em(10, 10) || m.Celula == Em(11, 10));
    }

    [Fact]
    public void Fornalha_funde_2_minerios_e_1_lenha_em_1_barra()
    {
        var colonia = Criar(3);
        for (var x = 10; x < 13; x++)
        {
            _mundo.Definir(x, Chao - 1, 20, Base.Blocos.IndiceDe("base:pedra_ferro"));
            colonia.PedirCavar(Em(x, 20, Chao - 1));
        }
        colonia.CriarItem(Bloco, Em(5, 8), 4);
        colonia.CriarItem(Lenha, Em(7, 8), 4);
        colonia.CriarItem(Lenha, Em(9, 8), 1);
        var fornalha = colonia.CriarPosto("base:fornalha", Em(14, 14))!;
        // Escolhida antes de montar: já começa certa.
        colonia.EscolherReceita(fornalha, 1);
        Passar(colonia, 200);
        Assert.True(fornalha.Pronto);
        Assert.Equal(3, Total(colonia, Barra));
        Assert.Equal(0, Total(colonia, Minerio) + Total(colonia, Lenha) + Total(colonia, Bloco));
        Assert.Empty(colonia.Tarefas);
    }

    [Fact]
    public void Trocar_a_receita_para_o_trabalho_e_devolve_o_material()
    {
        const string minerioDeCobre = "base:minerio_cobre", barraDeCobre = "base:barra_cobre";
        var colonia = Criar(3);
        colonia.CriarItem(Bloco, Em(5, 8), 4);
        colonia.CriarItem(Lenha, Em(7, 8), 4);
        colonia.CriarItem(Lenha, Em(9, 8), 2);
        colonia.CriarItem(minerioDeCobre, Em(5, 12), 4);
        colonia.CriarItem(Minerio, Em(7, 12), 4);
        var fornalha = colonia.CriarPosto("base:fornalha", Em(14, 14))!;
        for (var i = 0; i < 200 * 20 && Total(colonia, barraDeCobre) == 0; i++) colonia.Tick();
        Assert.Equal((1, 0), (Total(colonia, barraDeCobre), Total(colonia, Barra)));

        // No meio da segunda barra de cobre.
        for (var i = 0; i < 400 && !colonia.Gelmos.Any(g => g.Trabalhando && g.Tarefa!.Posto == fornalha); i++) colonia.Tick();
        colonia.EscolherReceita(fornalha, 1);
        Passar(colonia, 120);
        Assert.Equal((1, 2), (Total(colonia, barraDeCobre), Total(colonia, Barra)));
        Assert.Equal((2, 0), (Total(colonia, minerioDeCobre), Total(colonia, Minerio)));
        Assert.DoesNotContain(colonia.Itens, i => i.Tipo is minerioDeCobre or barraDeCobre && fornalha.Entradas.Concat(fornalha.Saidas).Contains(i.Celula));
        Assert.Equal((Minerio, 2), fornalha.Falta);

        // De volta ao cobre, usa o que tinha sido devolvido.
        colonia.EscolherReceita(fornalha, 0);
        Passar(colonia, 60);
        Assert.Equal(2, Total(colonia, barraDeCobre));
        Assert.Empty(colonia.Tarefas);
    }

    [Fact]
    public void Muro_nao_rouba_os_blocos_da_fornalha()
    {
        var colonia = Criar(3);
        colonia.CriarItem(Bloco, Em(5, 8), 4);
        var fornalha = colonia.CriarPosto("base:fornalha", Em(10, 10))!;
        Passar(colonia, 40);
        var muro = colonia.PedirConstruir(Em(20, 20))!;
        Passar(colonia, 20);
        Assert.Equal(Motivo.FaltaBloco, muro.Motivo);
        Assert.Equal((Lenha, 2), fornalha.Falta);
    }

    [Fact]
    public void Posto_desmontado_devolve_tudo()
    {
        var colonia = Criar(2);
        colonia.CriarItem(Lenha, Em(6, 6), 3);
        colonia.CriarItem(Fibra, Em(6, 9), 8);
        var bancada = colonia.CriarPosto("base:bancada", Em(10, 10))!;
        for (var i = 0; i < 2000 && Total(colonia, Corda) == 0; i++) colonia.Tick();
        colonia.RemoverPosto(bancada);
        Passar(colonia, 5);
        Assert.Empty(colonia.Postos);
        Assert.Empty(colonia.Tarefas);
        Assert.Equal((3, 5, 1), (Total(colonia, Lenha), Total(colonia, Fibra), Total(colonia, Corda)));
        Assert.All(colonia.Gelmos, m => Assert.Null(m.Item));
        Assert.NotNull(colonia.CriarPosto("base:estrado", Em(10, 10)));
    }

    [Fact]
    public void Jogador_pede_e_o_monte_vai_inteiro()
    {
        var colonia = Criar(1);
        colonia.PedirTransporte(colonia.CriarItem(Colonia.Colonia.Cascalho, Em(6, 6), 7), Em(15, 15));
        Passar(colonia, 40);
        Assert.Empty(colonia.Tarefas);
        Assert.Equal(7, colonia.ItemEm(Em(15, 15))!.Quantidade);
    }

    [Theory]
    [InlineData("""[{ "id": "base:x", "nome": "x", "lugares": [["base:lenha"]], "receita": { "entra": { "base:lenha": 1 }, "sai": "base:corda", "acao": "x" } }]""")]
    [InlineData("""[{ "id": "base:x", "nome": "x", "lugares": [["base:lenha", "base:corda"]], "receita": { "entra": { "base:lenha": 9 }, "sai": "base:corda", "acao": "x" } }]""")]
    [InlineData("""[{ "id": "outro:x", "nome": "x", "lugares": [["base:lenha", "base:corda"]], "receita": { "entra": { "base:lenha": 1 }, "sai": "base:corda", "acao": "x" } }]""")]
    [InlineData("""[{ "id": "base:x", "nome": "x", "lugares": [["base:lenha", "#"]], "refeicao": 1.5 }]""")]
    [InlineData("""[{ "id": "base:x", "nome": "x", "lugares": [["base:lenha", "base:corda", "@"]], "receita": { "entra": { "base:lenha": 1 }, "sai": "base:corda", "acao": "x" } }]""")]
    [InlineData("""[{ "id": "base:x", "nome": "x", "lugares": [["1", ">"]], "receitas": [{ "entra": { "base:lenha": 1, "base:fibra": 1 }, "sai": "base:corda", "acao": "x" }] }]""")]
    [InlineData("""[{ "id": "base:x", "nome": "x", "lugares": [["1", "="]] }]""")]
    [InlineData("""[{ "id": "base:x", "nome": "x", "lugares": [["1", ">"]], "receitas": [] }]""")]
    public void Posto_impossivel_e_recusado_na_carga(string json)
    {
        var catalogos = Catalogos.Carregar(Path.Combine(AppContext.BaseDirectory, "mods"), "base");
        Assert.Throws<FormatException>(() => catalogos.CarregarPostos("base", json));
    }

    /// <summary>Do começo real da partida até ter corda e ferro, só marcando obras.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Colonia_sai_do_zero_ate_o_cobre_e_o_ferro(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, semente);
        var mundo = mapa.Mundo;
        var colonia = InicioDeJogo.Criar(mapa, Base.Tudo);
        Celula NoChao(int x, int z) => new(x, mundo.AlturaDoChao(x, z), z);
        float Longe(Celula c) => Navegacao.Distancia(c, new Celula(128, 9, 128));

        Assert.NotNull(colonia.CriarPosto("base:estrado", NoChao(124, 124)));
        Assert.NotNull(colonia.CriarPosto("base:bancada", NoChao(130, 124)));
        var fornalha = colonia.CriarPosto("base:fornalha", NoChao(136, 124))!;
        void Marcar(string tipo, int quantos)
        {
            foreach (var p in mapa.Plantas.Where(p => p.Tipo == tipo).OrderBy(p => Longe(new((int)p.X, p.Y, (int)p.Z))).Take(quantos))
                Assert.NotNull(colonia.PedirColeta(new((int)p.X, p.Y, (int)p.Z)));
        }
        Marcar("base:carvalho", 4);
        Marcar("base:tufo", 12);

        // Só a margem leste, a da área inicial: o rio não tem ponte.
        List<Celula> Expostos(string bloco)
        {
            var minerio = Base.Blocos.IndiceDe(bloco);
            var expostos = new List<Celula>();
            for (var y = 1; y < 60; y++)
            for (var z = 1; z < 255; z++)
            for (var x = 129; x < 255; x++)
                if (mundo.Obter(x, y, z) == minerio && mundo.Obter(x, y + 1, z) == CatalogoBlocos.Ar) expostos.Add(new(x, y, z));
            return [.. expostos.OrderBy(Longe)];
        }
        var ferro = Expostos("base:pedra_ferro");
        var cobre = Expostos("base:pedra_cobre");
        foreach (var c in ferro.Take(4).Concat(cobre.Take(4))) colonia.PedirCavar(c);

        var quando = 0.0;
        for (var i = 0; i < 900 * 20 && quando == 0; i++)
        {
            colonia.Tick();
            // Uma fornalha só: primeiro o cobre, depois o ferro.
            if (Total(colonia, "base:barra_cobre") >= 2) colonia.EscolherReceita(fornalha, 1);
            if (Total(colonia, Corda) >= 3 && Total(colonia, Barra) >= 2 && Total(colonia, "base:barra_cobre") >= 2) quando = colonia.Agora;
        }
        saida.WriteLine($"FERRO semente {semente}: {ferro.Count} blocos de ferro e {cobre.Count} de cobre expostos, os mais perto a {Longe(ferro[0]):0} m e {Longe(cobre[0]):0} m; corda {Total(colonia, Corda)}, barras {Total(colonia, Barra)} e {Total(colonia, "base:barra_cobre")} em {quando:0} s; " +
            string.Join(", ", colonia.Tarefas.CountBy(t => (t.Tipo, t.Estado, t.Motivo))));
        Assert.True(quando > 0);
    }
}
