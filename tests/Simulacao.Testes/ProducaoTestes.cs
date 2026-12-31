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
    [InlineData("base:arbusto", "colher", Fibra, 15)]
    [InlineData("base:tufo", "colher", Fibra, 5)]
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
        // O toco ainda segura o lugar.
        Assert.Equal(Motivo.PlantaEmCima, cavar.Motivo);
        colonia.PedirColeta(Em(10, 10));
        Passar(colonia, 30);
        Assert.Equal(EstadoTarefa.Concluida, cavar.Estado);
    }

    [Fact]
    public void Bancada_e_montada_com_lenha_e_faz_corda_com_fibra()
    {
        var colonia = Criar(2);
        var bancada = colonia.CriarPosto("base:bancada", Em(10, 10))!;
        Passar(colonia, 2);
        Assert.False(bancada.Pronto);
        Assert.Equal((Lenha, 3), bancada.Falta);

        colonia.CriarItem(Lenha, Em(6, 6), 4);
        colonia.CriarItem(Fibra, Em(6, 9), 35);
        Passar(colonia, 90);
        Assert.True(bancada.Pronto);
        Assert.Equal(1, Total(colonia, Lenha));
        Assert.Equal(2, Total(colonia, Corda));
        Assert.Equal(5, Total(colonia, Fibra));
        Assert.Equal((Fibra, 10), bancada.Falta);
        Assert.Empty(colonia.Tarefas);
        // Ninguém atravessa nem fica em cima do corpo da bancada.
        colonia.OrdenarIr(colonia.Gelmos, Em(10, 10));
        Passar(colonia, 10);
        Assert.DoesNotContain(colonia.Gelmos, m => m.Celula == Em(10, 10) || m.Celula == Em(11, 10));
    }

    /// <summary>Bancada pronta em (10, 10): peça em (10, 10), folhas em (10, 11) e quem trabalha em (11, 11).</summary>
    private static Posto BancadaPronta(Colonia.Colonia colonia, int receita)
    {
        colonia.CriarItem(Lenha, Em(8, 14), 3);
        var bancada = colonia.CriarPosto("base:bancada", Em(10, 10))!;
        colonia.EscolherReceita(bancada, receita);
        for (var i = 0; i < 60 * 20 && !bancada.Pronto; i++) colonia.Tick();
        Assert.True(bancada.Pronto);
        return bancada;
    }

    [Fact]
    public void Bancada_faz_tecido_com_20_fibras_em_12_segundos()
    {
        var colonia = Criar(1);
        var bancada = BancadaPronta(colonia, 1);
        colonia.CriarItem(Fibra, Em(8, 11), 20);
        int? comecou = null;
        var i = 0;
        for (; i < 60 * 20 && colonia.ItemEm(Em(10, 10)) is null; i++)
        {
            if (colonia.Gelmos[0] is { Trabalhando: true, Tarefa.Tipo: TipoTarefa.Produzir })
            {
                comecou ??= i;
                Assert.Equal(Em(11, 11), colonia.Gelmos[0].Celula);
            }
            colonia.Tick();
        }
        Assert.Equal(("base:tecido", 1), (colonia.ItemEm(Em(10, 10))!.Tipo, colonia.ItemEm(Em(10, 10))!.Quantidade));
        Assert.InRange((i - comecou!.Value) / 20f, 11.8f, 12.3f);
        Assert.Equal(0, Total(colonia, Fibra));
    }

    [Fact]
    public void Peca_pronta_segura_a_bancada_ate_ser_tirada_da_maquina()
    {
        var colonia = Criar(3);
        var bancada = BancadaPronta(colonia, 0);
        colonia.CriarItem(Fibra, Em(8, 11), 90);
        var esperou = false;
        for (var i = 0; i < 120 * 20 && Total(colonia, Corda) < 6; i++)
        {
            colonia.Tick();
            var naMaquina = colonia.ItemEm(Em(10, 10));
            Assert.True(naMaquina is null or { Quantidade: 1, Tipo: Corda });
            if (naMaquina is null) continue;
            esperou = true;
            Assert.DoesNotContain(colonia.Gelmos, g => g is { Trabalhando: true, Tarefa.Tipo: TipoTarefa.Produzir });
        }
        Assert.True(esperou);
        Passar(colonia, 20);
        Assert.Equal((6, 0), (Total(colonia, Corda), Total(colonia, Fibra)));
        // Todas num monte só, ao lado, sem fechar a frente de quem trabalha.
        var monte = Assert.Single(colonia.Itens, m => m.Tipo == Corda);
        Assert.Null(colonia.ItemGuardadoEm(monte.Celula));
        Assert.InRange(monte.Celula.X, 8, 13);
        Assert.InRange(monte.Celula.Z, 8, 13);
        Assert.True(Navegacao.Distancia(monte.Celula, Em(11, 11)) > 1.5f);
    }

    [Fact]
    public void Bancada_para_com_um_monte_cheio_ao_lado_e_volta_quando_levam()
    {
        var colonia = Criar(3);
        var bancada = BancadaPronta(colonia, 0);
        colonia.CriarItem(Corda, Em(9, 10), 7);
        colonia.CriarItem(Fibra, Em(6, 9), 100);
        Passar(colonia, 90);
        Assert.Equal((9, Motivo.EstradoCheio), (Total(colonia, Corda), bancada.Impedimento));
        Assert.Equal(1, colonia.ItemEm(Em(10, 10))!.Quantidade);
        Assert.Equal(70, Total(colonia, Fibra));
        Assert.DoesNotContain(colonia.Gelmos, g => g.Trabalhando);
        var monte = colonia.Itens.Single(m => m is { Tipo: Corda, Quantidade: 8 });
        colonia.PedirTransporte(monte, Em(25, 25));
        Passar(colonia, 90);
        Assert.True(Total(colonia, Corda) > 9);
    }

    [Fact]
    public void Trocar_corda_por_tecido_solta_a_corda_da_maquina_sem_perder_nada()
    {
        var colonia = Criar(1);
        var bancada = BancadaPronta(colonia, 0);
        colonia.CriarItem(Fibra, Em(8, 11), 35);
        for (var i = 0; i < 60 * 20 && colonia.ItemEm(Em(10, 10)) is null; i++) colonia.Tick();
        colonia.EscolherReceita(bancada, 1);
        Assert.Null(colonia.ItemEm(Em(10, 10)));
        Passar(colonia, 60);
        Assert.Equal((1, 1, 0), (Total(colonia, Corda), Total(colonia, "base:tecido"), Total(colonia, Fibra)));
    }

    [Fact]
    public void Gelmo_parado_no_lugar_de_quem_trabalha_nao_trava_a_bancada()
    {
        var colonia = Criar(3);
        BancadaPronta(colonia, 0);
        // Um chega cansado de trabalhar e para bem ali; o material vem depois, pelas mãos dos outros.
        colonia.OrdenarIr([colonia.Gelmos[0]], Em(11, 11));
        Passar(colonia, 15);
        Assert.Equal(Em(11, 11), colonia.Gelmos[0].Celula);
        colonia.CriarItem(Fibra, Em(20, 20), 60);
        Passar(colonia, 90);
        Assert.Equal((4, 0), (Total(colonia, Corda), Total(colonia, Fibra)));
    }

    [Fact]
    public void Fornalha_funde_minerio_e_lenha_em_barra()
    {
        var colonia = Criar(3);
        for (var x = 10; x < 13; x++)
        {
            _mundo.Definir(x, Chao - 1, 20, Base.Blocos.IndiceDe("base:pedra_ferro"));
            colonia.PedirCavar(Em(x, 20, Chao - 1));
        }
        colonia.CriarItem(Bloco, Em(5, 8), 2);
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
        colonia.CriarItem(Bloco, Em(5, 8), 2);
        colonia.CriarItem(Lenha, Em(7, 8), 4);
        colonia.CriarItem(Lenha, Em(9, 8), 2);
        colonia.CriarItem(minerioDeCobre, Em(5, 12), 20);
        colonia.CriarItem(Minerio, Em(7, 12), 20);
        var fornalha = colonia.CriarPosto("base:fornalha", Em(14, 14))!;
        for (var i = 0; i < 200 * 20 && Total(colonia, barraDeCobre) == 0; i++) colonia.Tick();
        Assert.Equal((1, 0), (Total(colonia, barraDeCobre), Total(colonia, Barra)));

        // No meio da segunda barra de cobre.
        for (var i = 0; i < 400 && !colonia.Gelmos.Any(g => g.Trabalhando && g.Tarefa!.Posto == fornalha); i++) colonia.Tick();
        colonia.EscolherReceita(fornalha, 1);
        Passar(colonia, 120);
        Assert.Equal((1, 2), (Total(colonia, barraDeCobre), Total(colonia, Barra)));
        Assert.Equal((10, 0), (Total(colonia, minerioDeCobre), Total(colonia, Minerio)));
        Assert.DoesNotContain(colonia.Itens, i => i.Tipo is minerioDeCobre or barraDeCobre && fornalha.Entradas.Concat(fornalha.Saidas).Contains(i.Celula));
        Assert.Equal((Minerio, 10), fornalha.Falta);

        // De volta ao cobre, usa o que tinha sido devolvido.
        colonia.EscolherReceita(fornalha, 0);
        Passar(colonia, 60);
        Assert.Equal(2, Total(colonia, barraDeCobre));
        Assert.Empty(colonia.Tarefas);
    }

    [Fact]
    public void Serraria_faz_4_tabuas_por_tora_com_o_gelmo_no_lugar_dele()
    {
        var colonia = Criar(2);
        colonia.CriarItem(Lenha, Em(5, 8), 4);
        colonia.CriarItem(Bloco, Em(7, 8), 2);
        var serraria = colonia.CriarPosto("base:serraria", Em(14, 14))!;
        Passar(colonia, 60);
        Assert.True(serraria.Pronto);
        Assert.Equal(Em(15, 15), serraria.LugarDoTrabalhador);

        colonia.CriarItem(Lenha, Em(5, 12), 3);
        var trabalhou = 0;
        for (var i = 0; i < 120 * 20; i++)
        {
            colonia.Tick();
            foreach (var g in colonia.Gelmos)
                if (g.Trabalhando && g.Tarefa is { Tipo: TipoTarefa.Produzir })
                {
                    trabalhou++;
                    Assert.Equal(Em(15, 15), g.Celula);
                }
        }
        Assert.InRange(trabalhou, 3 * 6 * 20 - 10, 3 * 6 * 20 + 10);
        Assert.Equal((0, 12), (Total(colonia, Lenha), Total(colonia, "base:tabua")));
        Assert.Empty(colonia.Tarefas);
    }

    [Fact]
    public void Serraria_cheia_para_e_nao_gasta_toda_a_madeira()
    {
        var colonia = Criar(3);
        colonia.CriarItem(Bloco, Em(7, 8), 2);
        for (var i = 0; i < 6; i++) colonia.CriarItem(Lenha, Em(4 + i * 2, 5), 4);
        colonia.CriarPosto("base:serraria", Em(14, 14));
        Passar(colonia, 400);
        // Das 24 toras, 4 montam a serraria e 8 viram as 32 tábuas que cabem nela.
        Assert.Equal((12, 32), (Total(colonia, Lenha), Total(colonia, "base:tabua")));
        Assert.All(colonia.Gelmos, g => Assert.Null(g.Item));
    }

    [Fact]
    public void Deposito_recebe_toras_soltas_e_tabuas_prontas_e_a_serraria_usa_as_toras_dele()
    {
        var colonia = Criar(3);
        colonia.CriarItem(Bloco, Em(7, 8), 2);
        colonia.CriarItem(Lenha, Em(9, 8), 4);
        var serraria = colonia.CriarPosto("base:serraria", Em(14, 14))!;
        Passar(colonia, 60);
        Assert.True(serraria.Pronto);
        colonia.CriarItem(Lenha, Em(18, 10), 2);
        var deposito = colonia.CriarPosto("base:deposito_madeira", Em(20, 14))!;
        colonia.OrdenarIr(colonia.Gelmos, Em(19, 12));
        for (var i = 0; i < 60 * 20 && !deposito.Pronto; i++) colonia.Tick();
        Assert.True(deposito.Pronto);

        for (var i = 0; i < 4; i++) colonia.CriarItem(Lenha, Em(5 + i * 2, 20), 4);
        Passar(colonia, 500);
        int NoDeposito(string tipo) => colonia.Itens.Where(i => i.Tipo == tipo && deposito.Saidas.Contains(i.Celula)).Sum(i => i.Quantidade);
        // Nenhuma madeira some: cada tora vale 4 tábuas.
        Assert.Equal(16 * 4, Total(colonia, Lenha) * 4 + Total(colonia, "base:tabua"));
        Assert.Equal(32, NoDeposito("base:tabua"));
        Assert.Equal(64, Total(colonia, "base:tabua"));
        Assert.Empty(colonia.Tarefas);
    }

    [Fact]
    public void Muro_nao_rouba_os_blocos_da_fornalha()
    {
        var colonia = Criar(3);
        colonia.CriarItem(Bloco, Em(5, 8), 2);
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
        colonia.CriarItem(Fibra, Em(6, 9), 40);
        var bancada = colonia.CriarPosto("base:bancada", Em(10, 10))!;
        for (var i = 0; i < 2000 && Total(colonia, Corda) == 0; i++) colonia.Tick();
        colonia.RemoverPosto(bancada);
        Passar(colonia, 5);
        Assert.Empty(colonia.Postos);
        Assert.Empty(colonia.Tarefas);
        Assert.Equal((3, 25, 1), (Total(colonia, Lenha), Total(colonia, Fibra), Total(colonia, Corda)));
        Assert.All(colonia.Gelmos, m => Assert.Null(m.Item));
        Assert.NotNull(colonia.CriarPosto("base:estrado", Em(10, 10)));
    }

    [Fact]
    public void Gelmo_trabalha_ao_lado_do_que_o_posto_guarda()
    {
        var colonia = Criar(3);
        // Material de todos os lados, para que o caminho mais curto passasse por dentro do estrado.
        foreach (var (x, z) in ((int, int)[])[(6, 11), (15, 10), (10, 6), (11, 15)])
            colonia.CriarItem(Colonia.Colonia.Cascalho, Em(x, z), 100);
        var estrado = colonia.CriarPosto("base:estrado", Em(10, 10))!;
        Assert.Equal(Colonia.Colonia.Cascalho, colonia.ItemGuardadoEm(Em(10, 10)));
        Assert.Equal(Bloco, colonia.ItemGuardadoEm(Em(13, 13)));
        for (var i = 0; i < 200 * 20; i++)
        {
            colonia.Tick();
            Assert.All(colonia.Gelmos, g => Assert.DoesNotContain(g.Celula, estrado.Entradas.Concat(estrado.Saidas)));
        }
        Assert.Equal(16, Total(colonia, Bloco));

        colonia.RemoverPosto(estrado);
        Assert.Null(colonia.ItemGuardadoEm(Em(10, 10)));
    }

    [Fact]
    public void Guardar_no_unico_caminho_nao_prende_ninguem()
    {
        var colonia = Criar(1);
        // Um muro com uma abertura de quatro blocos, toda ocupada pelo estrado.
        for (var x = 0; x < 32; x++)
            if (x is < 10 or > 13)
                _mundo.PreencherColuna(x, 10, 0, Chao + 3, Base.Blocos.IndiceDe("base:pedra"));
        Assert.NotNull(colonia.CriarPosto("base:estrado", Em(10, 10)));
        colonia.OrdenarIr([colonia.Gelmos[0]], Em(10, 20));
        Passar(colonia, 40);
        Assert.Equal(Em(10, 20), colonia.Gelmos[0].Celula);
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
    [InlineData("""[{ "id": "base:x", "nome": "x", "lugares": [["1", ">", "x", "x"]], "receita": { "entra": { "base:lenha": 1 }, "sai": "base:corda", "acao": "x" } }]""")]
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
