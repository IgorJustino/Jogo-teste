using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

internal static class Base
{
    public static readonly Catalogos Tudo = Catalogos.Carregar(Path.Combine(AppContext.BaseDirectory, "mods"), "base");
    public static CatalogoBlocos Blocos => Tudo.Blocos;
}

public class ObrasTestes
{
    private const int Chao = 8;

    private readonly Mundo _mundo = new(32, 32, 32);
    private readonly Colonia.Colonia _colonia;

    public ObrasTestes() => _colonia = Criar();

    private Colonia.Colonia Criar(params Planta[] plantas)
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:pedra"));
        return new Colonia.Colonia(new Navegacao(_mundo, 0, plantas), Base.Tudo, plantas);
    }

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static int Total(Colonia.Colonia colonia, string tipo) => colonia.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);

    private string BlocoEm(Celula c) => Base.Blocos[_mundo.Obter(c.X, c.Y, c.Z)].Id;

    [Fact]
    public void Cavar_2_pedras_rende_25_e_montes_vao_ate_100()
    {
        _colonia.CriarGelmo("A", Em(5, 5));
        for (var x = 10; x < 15; x++) Assert.NotNull(_colonia.PedirCavar(Em(x, 10, Chao - 1)));
        Assert.Null(_colonia.PedirCavar(Em(10, 10, Chao - 1)));
        Passar(_colonia, 50);
        Assert.Empty(_colonia.Tarefas);
        Assert.Equal(62, Total(_colonia, Colonia.Colonia.Cascalho));
        Assert.All(_colonia.Itens, i => Assert.InRange(i.Quantidade, 1, 100));
    }

    [Fact]
    public void Terra_rende_3_cascalhos_a_cada_4_blocos()
    {
        _colonia.CriarGelmo("A", Em(5, 5));
        for (var x = 10; x < 18; x++)
        {
            _mundo.Definir(x, Chao - 1, 10, Base.Blocos.IndiceDe("base:terra"));
            _colonia.PedirCavar(Em(x, 10, Chao - 1));
        }
        Passar(_colonia, 40);
        Assert.Empty(_colonia.Tarefas);
        Assert.Equal(6, Total(_colonia, Colonia.Colonia.Cascalho));
    }

    [Fact]
    public void Rocha_externa_rende_por_volume_e_acaba()
    {
        var colonia = Criar(new Planta("base:rocha", 10.5f, Chao, 10.5f, 0, 2f));
        Planta? removida = null;
        colonia.PlantaRemovida += p => removida = p;
        colonia.CriarGelmo("A", Em(5, 5));
        Assert.NotNull(colonia.PedirColeta(Em(10, 10)));
        Passar(colonia, 15);
        Assert.Equal(38, Total(colonia, Colonia.Colonia.Cascalho));
        Assert.NotNull(removida);
        Assert.Null(colonia.PedirColeta(Em(10, 10)));
    }

    [Theory]
    [InlineData("cobre", 50)]
    [InlineData("ferro", 50)]
    [InlineData("cobre", 20)]
    [InlineData("ferro", 10)]
    public void Rocha_de_minerio_encolhe_a_cada_10_ate_quebrar_com_uma_ordem_so(string metal, int rende)
    {
        var colonia = Criar(new Planta($"base:rocha_{metal}_{rende}", 10.5f, Chao, 10.5f, 0, 1f));
        colonia.CriarGelmo("A", Em(5, 5));
        var ordem = colonia.PedirColeta(Em(10, 10), "minerar");
        Assert.NotNull(ordem);
        var tamanhos = new List<int>();
        for (var i = 0; i < 40 * 20; i++)
        {
            colonia.Tick();
            var resta = colonia.Plantas.FirstOrDefault().Tipo is { } tipo ? int.Parse(tipo[(tipo.LastIndexOf('_') + 1)..]) : 0;
            // O que já caiu mais o que ainda está na pedra dá sempre o total.
            Assert.Equal(rende, resta + Total(colonia, "base:minerio_" + metal));
            if (tamanhos.Count == 0 || tamanhos[^1] != resta) tamanhos.Add(resta);
        }
        Assert.Equal(Enumerable.Range(0, rende / 10 + 1).Select(n => rende - n * 10), tamanhos);
        Assert.Empty(colonia.Tarefas);
        Assert.All(colonia.Itens, item => Assert.NotEqual(0, item.Quantidade));
    }

    [Fact]
    public void Rocha_de_minerio_gasta_pode_ser_largada_e_retomada()
    {
        var colonia = Criar(new Planta("base:rocha_cobre_50", 10.5f, Chao, 10.5f, 0, 1f));
        colonia.CriarGelmo("A", Em(5, 5));
        var ordem = colonia.PedirColeta(Em(10, 10))!;
        for (var i = 0; i < 60 * 20 && colonia.Plantas.First().Tipo != "base:rocha_cobre_30"; i++) colonia.Tick();
        colonia.Cancelar(ordem);
        Passar(colonia, 10);
        Assert.Equal("base:rocha_cobre_30", colonia.Plantas.Single().Tipo);
        Assert.NotNull(colonia.PedirColeta(Em(10, 10)));
        Passar(colonia, 20);
        Assert.Empty(colonia.Plantas);
        Assert.Equal(50, Total(colonia, "base:minerio_cobre"));
    }

    [Fact]
    public void Gelmo_leva_um_monte_cheio_de_cascalho_numa_viagem()
    {
        var gelmo = _colonia.CriarGelmo("A", Em(5, 5));
        var monte = _colonia.CriarItem(Colonia.Colonia.Cascalho, Em(8, 5), 100);
        _colonia.OrdenarPegar(gelmo, monte);
        Passar(_colonia, 3);
        Assert.Equal(100, gelmo.Item!.Quantidade);
        Assert.DoesNotContain(monte, _colonia.Itens.Where(i => i.Carregador is null));
    }

    [Fact]
    public void Caixa_com_100_cascalhos_vira_uma_pilha_de_4_pedras()
    {
        _colonia.CriarGelmo("A", Em(5, 5));
        // 90 não enchem a caixa: nada muda.
        _colonia.CriarItem(Colonia.Colonia.Cascalho, Em(12, 5), 90);
        var estrado = _colonia.CriarPosto("base:estrado", Em(5, 8))!;
        Assert.Null(_colonia.CriarPosto("base:estrado", Em(6, 8)));
        Passar(_colonia, 60);
        Assert.Equal((90, 0), (Total(_colonia, Colonia.Colonia.Cascalho), Total(_colonia, Colonia.Colonia.BlocoDePedra)));
        Assert.Single(_colonia.Itens);

        // A última viagem leva só o que falta, e o resto começa outra caixa.
        _colonia.CriarItem(Colonia.Colonia.Cascalho, Em(12, 8), 30);
        Passar(_colonia, 90);
        Assert.Equal((20, 4), (Total(_colonia, Colonia.Colonia.Cascalho), Total(_colonia, Colonia.Colonia.BlocoDePedra)));
        // As pedras saem da caixa para os lugares delas, e a caixa fica livre.
        Assert.All(_colonia.Itens, i => Assert.Equal(i.Tipo, _colonia.ItemGuardadoEm(i.Celula)));
        Assert.All(_colonia.Itens, i => Assert.Contains(i.Celula, estrado.Saidas));
        Assert.Empty(_colonia.Tarefas);
    }

    [Fact]
    public void Estrado_cheio_nao_perde_cascalho()
    {
        for (var i = 0; i < 3; i++) _colonia.CriarGelmo("M" + i, Em(5 + i, 5));
        for (var i = 0; i < 6; i++) _colonia.CriarItem(Colonia.Colonia.Cascalho, Em(10 + i, 5), 100);
        _colonia.CriarPosto("base:estrado", Em(5, 8));
        Passar(_colonia, 400);
        // Os dois lugares de pedra enchem e sobram pedras nas caixas; o resto espera no chão.
        var pedras = Total(_colonia, Colonia.Colonia.BlocoDePedra);
        Assert.InRange(pedras, 12, 16);
        Assert.Equal(600, Total(_colonia, Colonia.Colonia.Cascalho) + pedras * 25);
        Assert.All(_colonia.Gelmos, g => Assert.Null(g.Item));
    }

    [Fact]
    public void Armazem_recolhe_cada_material_na_caixa_dele()
    {
        for (var i = 0; i < 3; i++) _colonia.CriarGelmo("M" + i, Em(3 + i, 3));
        var armazem = _colonia.CriarPosto("base:armazem", Em(8, 8))!;
        _colonia.CriarItem("base:lenha", Em(6, 6), 4);
        foreach (var (tipo, x, quantos) in ((string, int, int)[])[("base:cascalho", 14, 100), ("base:minerio_ferro", 16, 100), ("base:minerio_cobre", 18, 55), ("base:fibra", 20, 35)])
            _colonia.CriarItem(tipo, Em(x, 14), quantos);
        _colonia.CriarItem("base:minerio_ferro", Em(16, 18), 30);
        Passar(_colonia, 300);
        Assert.True(armazem.Pronto);
        // Sem estrado por perto, as pedras ficam no lugar da caixa.
        Assert.Equal(("base:bloco_pedra", 4), Em(8, 8) is var c && _colonia.ItemEm(c) is { } p ? (p.Tipo, p.Quantidade) : default);
        Assert.Equal((100, 55, 35), (_colonia.ItemEm(Em(11, 8))!.Quantidade, _colonia.ItemEm(Em(8, 11))!.Quantidade, _colonia.ItemEm(Em(11, 11))!.Quantidade));
        Assert.Equal((130, 0), (Total(_colonia, "base:minerio_ferro"), Total(_colonia, "base:cascalho")));

        // Gastas as pedras, o lugar volta a receber cascalho.
        for (var i = 0; i < 4; i++) Assert.NotNull(_colonia.PedirConstruir(Em(20 + i, 24)));
        Passar(_colonia, 120);
        _colonia.CriarItem("base:cascalho", Em(14, 14), 10);
        Passar(_colonia, 40);
        Assert.Equal(("base:cascalho", 10), (_colonia.ItemEm(Em(8, 8))!.Tipo, _colonia.ItemEm(Em(8, 8))!.Quantidade));
    }

    [Fact]
    public void Sem_bloco_a_obra_espera_com_motivo()
    {
        _colonia.CriarGelmo("A", Em(5, 5));
        var obra = _colonia.PedirConstruir(Em(10, 10))!;
        Passar(_colonia, 5);
        Assert.Equal(Motivo.FaltaBloco, obra.Motivo);
        _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(7, 7));
        Passar(_colonia, 10);
        Assert.Equal(EstadoTarefa.Concluida, obra.Estado);
        Assert.Equal("base:pedra_talhada", BlocoEm(Em(10, 10)));
        Assert.Empty(_colonia.Itens);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    public void Muro_sobe_de_baixo_para_cima_mesmo_acima_do_alcance(int altura)
    {
        for (var i = 0; i < 4; i++) _colonia.CriarGelmo("M" + i, Em(5 + i, 5));
        for (var i = 0; i < 12; i++) _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(3 + i, 3), 4);
        var obras = new List<Tarefa>();
        for (var y = altura - 1; y >= 0; y--)
            for (var x = 10; x < 18; x++) obras.Add(_colonia.PedirConstruir(Em(x, 12, Chao + y))!);

        for (var i = 0; i < 400 * 20 && _colonia.Tarefas.Count > 0; i++) _colonia.Tick();
        Assert.All(obras, o => Assert.Equal(EstadoTarefa.Concluida, o.Estado));

        // Depois da obra, quem ficou no alto ainda consegue descer.
        _colonia.OrdenarIr(_colonia.Gelmos, Em(25, 25));
        Passar(_colonia, 60);
        Assert.All(_colonia.Gelmos, m => Assert.Equal(Chao, m.Celula.Y));
        Assert.Empty(_colonia.Escadas);
    }

    [Fact]
    public void Torre_oca_e_fechada_sem_prender_quem_constroi()
    {
        var gelmo = _colonia.CriarGelmo("A", Em(11, 11));
        _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(12, 11), 4);
        for (var i = 0; i < 6; i++) _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(20 + i, 11), 4);
        for (var y = 0; y < 2; y++)
        for (var z = 10; z < 14; z++)
        for (var x = 10; x < 14; x++)
            if (x is 10 or 13 || z is 10 or 13) _colonia.PedirConstruir(Em(x, z, Chao + y));

        Passar(_colonia, 300);
        Assert.Empty(_colonia.Tarefas);
        _colonia.OrdenarIr([gelmo], Em(25, 25));
        Passar(_colonia, 30);
        Assert.Equal(Em(25, 25), gelmo.Celula);
    }

    [Fact]
    public void Quem_esta_no_ultimo_vao_do_muro_sai_pelo_lado_que_alcanca()
    {
        // Sala fechada de 4x4 por fora; falta só um canto, com um Gelmo à toa em cima dele.
        for (var y = 0; y < 3; y++)
        for (var z = 10; z < 14; z++)
        for (var x = 10; x < 14; x++)
            if ((x is 10 or 13 || z is 10 or 13) && !(x == 13 && z == 13 && y > 0)) _mundo.Definir(x, Chao + y, z, Base.Blocos.IndiceDe("base:pedra_talhada"));
        var folgado = _colonia.CriarGelmo("Folgado", Em(13, 13, Chao + 1));
        _colonia.CriarGelmo("Pedreiro", Em(17, 17));
        _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(18, 17), 2);
        // Trabalho que o folgado não pega: ele fica à toa, parado no vão.
        _colonia.DefinirPrioridade(Categoria.Construir, Prioridade.Parada);
        Passar(_colonia, 1);
        var obra = _colonia.PedirConstruir(Em(13, 13, Chao + 1))!;
        _colonia.DefinirUrgencia(obra, true);
        for (var i = 0; i < 20 * 20 && _colonia.Tarefas.Count > 0; i++)
        {
            _colonia.Tick();
            Assert.True(_colonia.Tarefas.Count(t => t.Tipo == TipoTarefa.Ir) <= 1);
        }
        Assert.Equal(EstadoTarefa.Concluida, obra.Estado);
        Assert.Empty(_colonia.Tarefas);
    }

    [Fact]
    public void Buraco_fundo_nao_prende_ninguem()
    {
        for (var i = 0; i < 3; i++) _colonia.CriarGelmo("M" + i, Em(5 + i, 5));
        for (var y = 1; y <= 5; y++)
        for (var z = 10; z < 14; z++)
        for (var x = 10; x < 14; x++)
            Assert.NotNull(_colonia.PedirCavar(Em(x, z, Chao - y)));

        for (var i = 0; i < 900 * 20 && _colonia.Tarefas.Count > 0; i++) _colonia.Tick();
        Assert.Empty(_colonia.Tarefas);
        Assert.Equal(1000, Total(_colonia, Colonia.Colonia.Cascalho));

        _colonia.OrdenarIr(_colonia.Gelmos, Em(25, 25));
        Passar(_colonia, 60);
        Assert.All(_colonia.Gelmos, m => Assert.Equal(Chao, m.Celula.Y));
    }

    [Fact]
    public void Pilar_isolado_e_cavado_por_cima()
    {
        _colonia.CriarGelmo("A", Em(5, 5));
        for (var y = 0; y < 5; y++)
        {
            _mundo.Definir(15, Chao + y, 15, Base.Blocos.IndiceDe("base:pedra"));
            _colonia.PedirCavar(Em(15, 15, Chao + y));
        }
        Passar(_colonia, 120);
        Assert.Empty(_colonia.Tarefas);
        Assert.Equal(Chao, _mundo.AlturaDoChao(15, 15));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(14)]
    public void Coluna_isolada_e_erguida_com_escada_ao_lado(int altura)
    {
        for (var i = 0; i < 3; i++) _colonia.CriarGelmo("M" + i, Em(5 + i, 5));
        for (var i = 0; i < 4; i++) _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(5 + i, 8), 4);
        for (var y = 0; y < altura; y++) _colonia.PedirConstruir(Em(15, 15, Chao + y));
        for (var i = 0; i < 400 * 20 && _colonia.Tarefas.Count > 0; i++) _colonia.Tick();
        Assert.Empty(_colonia.Tarefas);
        Assert.Equal(Chao + altura, _mundo.AlturaDoChao(15, 15));

        _colonia.OrdenarIr(_colonia.Gelmos, Em(25, 25));
        Passar(_colonia, 60);
        Assert.All(_colonia.Gelmos, m => Assert.Equal(Chao, m.Celula.Y));
        Assert.Empty(_colonia.Escadas);
    }

    [Fact]
    public void Tirar_a_base_de_uma_coluna_alta_derruba_o_resto()
    {
        _colonia.CriarGelmo("A", Em(5, 5));
        for (var y = 0; y < 8; y++) _mundo.Definir(15, Chao + y, 15, Base.Blocos.IndiceDe("base:pedra_talhada"));
        _colonia.PedirCavar(Em(15, 15, Chao + 4));
        Passar(_colonia, 40);
        Assert.Empty(_colonia.Tarefas);
        Assert.Equal(Chao + 4, _mundo.AlturaDoChao(15, 15));
        Assert.Equal(4, Total(_colonia, Colonia.Colonia.BlocoDePedra));
    }

    [Fact]
    public void Arvore_em_cima_impede_cavar_com_motivo()
    {
        var colonia = Criar(new Planta("base:carvalho", 10.5f, Chao, 10.5f, 0, 1f));
        colonia.CriarGelmo("A", Em(5, 5));
        var tarefa = colonia.PedirCavar(Em(10, 10, Chao - 1))!;
        Passar(colonia, 5);
        Assert.Equal(Motivo.PlantaEmCima, tarefa.Motivo);
    }
}

/// <summary>Aceitação da etapa 2: 50 Gelmos e 500 tarefas de cavar, levar e construir, com o terreno mudando.</summary>
public class AceitacaoObrasTestes(ITestOutputHelper saida)
{
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Ninguem_trava_cavando_talhando_e_construindo(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, semente);
        var mundo = mapa.Mundo;
        var colonia = new Colonia.Colonia(new Navegacao(mundo, mapa.NivelAgua, mapa.Plantas), Base.Tudo, mapa.Plantas);
        var sorteio = new Random(semente);
        Celula NoChao(int x, int z) => new(x, mundo.AlturaDoChao(x, z), z);
        Celula Sortear(int raio) => NoChao(128 + sorteio.Next(-raio, raio), 128 + sorteio.Next(-raio, raio));

        for (var i = 0; i < 50; i++) colonia.CriarGelmo("M" + i, Sortear(18));
        for (var i = 0; i < 6; i++) Assert.NotNull(colonia.CriarPosto("base:estrado", NoChao(119 + i * 5, 124)));
        // O castelo pede 132 blocos, ou 3300 cascalhos; a pedreira quase só atravessa terra.
        // Sobra até uma caixa incompleta em cada lugar dos estrados, por isso a folga.
        for (var i = 0; i < 75; i++) colonia.CriarItem(Colonia.Colonia.Cascalho, NoChao(118 + i % 15, 119 + i / 15), 75);

        // Pedreira de 8x8x4, castelo oco de 12x12x3 e transportes: 500 tarefas ao todo.
        var tarefas = new List<Tarefa>();
        for (var y = 1; y <= 4; y++)
        for (var z = 0; z < 8; z++)
        for (var x = 0; x < 8; x++)
            tarefas.Add(colonia.PedirCavar(new Celula(110 + x, mundo.AlturaDoChao(110 + x, 112 + z) - y, 112 + z))!);
        for (var y = 0; y < 3; y++)
        for (var z = 0; z < 12; z++)
        for (var x = 0; x < 12; x++)
            if (x is 0 or 11 || z is 0 or 11) tarefas.Add(colonia.PedirConstruir(new Celula(132 + x, mundo.AlturaDoChao(132 + x, 132 + z) + y, 132 + z))!);
        while (tarefas.Count < 500) 
        {
            // Se cair sobre outro monte, junta-se a ele e deixa de existir: sorteia de novo.
            var lenha = colonia.CriarItem("base:lenha", Sortear(30));
            if (lenha.Quantidade > 0) tarefas.Add(colonia.PedirTransporte(lenha, Sortear(30)));
        }
        Assert.DoesNotContain(null, tarefas);

        var parados = colonia.Gelmos.ToDictionary(m => m, _ => (Posicao: Vector3.Zero, Trabalho: 0f, Desde: 0.0));
        double maiorParada = 0, soma = 0, pior = 0;
        var relogio = new System.Diagnostics.Stopwatch();
        const int ticks = 900 * 20;
        var feitos = 0;
        for (var tick = 0; tick < ticks && colonia.Tarefas.Count > 0; tick++, feitos++)
        {
            // A mudança fica fora do castelo para não ocupar os lugares da planta.
            if (tick % 20 == 0 && Sortear(40) is var c && (c.X < 130 || c.Z < 130))
            {
                if (sorteio.Next(2) == 0) mundo.Definir(c.X, c.Y, c.Z, Base.Blocos.IndiceDe("base:terra"));
                else mundo.Definir(c.X, c.Y - 1, c.Z, CatalogoBlocos.Ar);
            }

            relogio.Restart();
            colonia.Tick();
            soma += relogio.Elapsed.TotalMilliseconds;
            pior = Math.Max(pior, relogio.Elapsed.TotalMilliseconds);

            var haTarefaLivre = false;
            foreach (var t in colonia.Tarefas) haTarefaLivre |= t is { Estado: EstadoTarefa.Livre, Motivo: Motivo.Nenhum };
            foreach (var gelmo in colonia.Gelmos)
            {
                var (posicao, trabalho, desde) = parados[gelmo];
                var motivo = gelmo.Tarefa?.Motivo ?? gelmo.Motivo;
                if (gelmo.Posicao != posicao || gelmo.Trabalho != trabalho || motivo != Motivo.Nenhum || (gelmo.Tarefa is null && !haTarefaLivre))
                    parados[gelmo] = (gelmo.Posicao, gelmo.Trabalho, colonia.Agora);
                else maiorParada = Math.Max(maiorParada, colonia.Agora - desde);
            }
            foreach (var t in colonia.Reservas.Donos)
                if (!t.Ativa || t.Executor?.Tarefa != t) Assert.Fail($"Reserva órfã da tarefa {t.Id}.");
            foreach (var item in colonia.Itens)
                if (item.Quantidade < 1 || (item.Carregador is not null && item.Carregador.Item != item)) Assert.Fail($"Item {item.Id} inconsistente.");
        }

        string Resumo(TipoTarefa tipo) => $"{tipo} {tarefas.Count(t => t.Tipo == tipo && t.Estado == EstadoTarefa.Concluida)}/{tarefas.Count(t => t.Tipo == tipo)}";
        saida.WriteLine($"RESUMO {Resumo(TipoTarefa.Cavar)}, {Resumo(TipoTarefa.Construir)}, {Resumo(TipoTarefa.Levar)}; restantes: " +
            string.Join(", ", tarefas.Where(t => t.Estado != EstadoTarefa.Concluida).CountBy(t => (t.Tipo, t.Estado, t.Motivo))) +
            $"; {feitos / 20} s simulados; maior parada {maiorParada:0.0} s; tick médio {soma / feitos:0.00} ms, pior {pior:0.0} ms");

        Assert.True(maiorParada <= 10, $"Alguém ficou {maiorParada:0.0} s parado sem motivo.");
        Assert.All(tarefas, t => Assert.True(t.Estado == EstadoTarefa.Concluida || t.Motivo != Motivo.Nenhum || t.Ativa, $"Tarefa {t.Id} parada sem motivo."));
        Assert.All(tarefas.Where(t => t.Tipo == TipoTarefa.Construir), t => Assert.Equal(EstadoTarefa.Concluida, t.Estado));
        Assert.DoesNotContain(tarefas, t => t is { Tipo: TipoTarefa.Cavar, Motivo: Motivo.SemCaminho });
        Assert.True(tarefas.Count(t => t.Estado == EstadoTarefa.Concluida) >= 450);
    }
}
