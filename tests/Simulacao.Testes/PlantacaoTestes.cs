using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

public class PlantacaoTestes(ITestOutputHelper saida)
{
    private const int Chao = 8;
    private const string Batata = "base:batata_geodo", Pe = "base:batateira_plantada";

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    /// <summary>Plano de terra, com um rio de x = 24 em diante.</summary>
    private static (Mundo, Colonia.Colonia) Criar(int gelmos, int batatas, params Planta[] plantas)
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, x < 24 ? Chao : Chao - 3, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo, Chao - 0.3f, plantas), Base.Tudo, plantas);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(12 + i, 5));
        for (; batatas > 0; batatas -= 8) colonia.CriarItem(Batata, Em(14 + batatas / 8, 8), Math.Min(batatas, 8));
        return (mundo, colonia);
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    [Fact]
    public void So_perto_da_agua_e_em_terra_livre()
    {
        var (_, colonia) = Criar(1, 8, new Planta("base:batateira", 20.5f, Chao, 20.5f, 0, 1f));
        Assert.NotNull(colonia.PedirPlantio(Em(18, 10), Pe));
        Assert.Null(colonia.PedirPlantio(Em(18, 10), Pe));
        Assert.Null(colonia.PedirPlantio(Em(17, 10), Pe));
        Assert.Null(colonia.PedirPlantio(Em(20, 20), Pe));
        // Batata marcada não afasta as árvores.
        Assert.NotNull(colonia.PedirPlantio(Em(19, 11), "base:pinheiro"));
        Assert.Null(colonia.PedirPlantio(Em(12, 12), "base:batateira"));
    }

    [Theory]
    [InlineData("\"rebrota\": 9, \"semente\": \"base:nada\"")]
    [InlineData("\"semente\": \"base:batata_geodo\"")]
    public void Semente_que_travaria_o_jogo_e_recusada_na_carga(string campos)
    {
        var json = "[{ \"id\": \"meu:pe\", \"nome\": \"pé\", \"coleta\": \"alimento\", \"acao\": \"x\", \"solta\": \"base:batata_geodo\", " + campos + " }]";
        var catalogos = new Catalogos();
        catalogos.Itens.CarregarJson("base", "[{ \"id\": \"base:batata_geodo\", \"nome\": \"b\", \"cor\": \"#8a8378\", \"forma\": \"geodo\", \"pilha\": 8, \"carga\": 4 }]");
        Assert.ThrowsAny<Exception>(() => catalogos.CarregarPlantas("meu", json));
    }

    [Fact]
    public void Gasta_uma_batata_cresce_em_oito_minutos_e_e_colhida_sozinha()
    {
        var (_, colonia) = Criar(1, 4, new Planta("base:batateira", 20.5f, Chao, 20.5f, 0, 1f));
        colonia.PedirPlantio(Em(20, 10), Pe);
        Passar(colonia, 25);
        Assert.Empty(colonia.Tarefas);
        Assert.Equal(3, colonia.Comida);
        Assert.Null(colonia.Gelmos[0].Item);
        Passar(colonia, 440);
        Assert.Equal(3, colonia.Comida);
        Passar(colonia, 60);
        Assert.Equal(6, colonia.Comida);
        // Rebrota sem gastar outra; a selvagem continua no pé.
        Passar(colonia, 500);
        Assert.InRange(colonia.Comida, 8, 9);
        Assert.Equal([Em(20, 20)], colonia.ProntasPara("alimento"));
    }

    [Fact]
    public void Guarda_uma_batata_por_gelmo_e_retoma_quando_chega_mais()
    {
        var (_, colonia) = Criar(4, 6);
        for (var z = 10; z < 16; z++) colonia.PedirPlantio(Em(20, z), Pe);
        Passar(colonia, 60);
        Assert.Equal(4, colonia.Comida);
        Assert.Equal(4, colonia.Tarefas.Count);
        Assert.All(colonia.Tarefas, t => Assert.Equal(Motivo.FaltaSemente, t.Motivo));
        colonia.CriarItem(Batata, Em(15, 12), 4);
        Passar(colonia, 60);
        Assert.Empty(colonia.Tarefas);
        Assert.Equal(4, colonia.Comida);
    }

    [Fact]
    public void Com_fartura_a_colheita_espera_mas_o_jogador_pode_pedir()
    {
        var (_, colonia) = Criar(1, 4);
        colonia.PedirPlantio(Em(20, 10), Pe);
        Passar(colonia, 25);
        colonia.CriarItem(Batata, Em(5, 5), 8);
        colonia.CriarItem(Batata, Em(5, 7), 8);
        Passar(colonia, 520);
        Assert.InRange(colonia.Comida, 18, 19);
        Assert.Equal([Em(20, 10)], colonia.ProntasPara("alimento"));
        var antes = colonia.Comida;
        Assert.NotNull(colonia.PedirColeta(Em(20, 10), "alimento"));
        Passar(colonia, 30);
        Assert.InRange(colonia.Comida, antes + 2, antes + 3);
    }

    [Fact]
    public void Quem_e_mandado_ir_leva_a_batata_e_cancelar_encerra_o_pedido()
    {
        var (_, colonia) = Criar(1, 4);
        var gelmo = colonia.Gelmos[0];
        var plantio = colonia.PedirPlantio(Em(20, 14), Pe)!;
        for (var i = 0; i < 600 && gelmo.Item is null; i++) colonia.Tick();
        Assert.Equal(1, gelmo.Item?.Quantidade);
        var batata = gelmo.Item;
        colonia.OrdenarIr([gelmo], Em(4, 4));
        for (var i = 0; i < 600 && gelmo.Celula != Em(4, 4); i++) colonia.Tick();
        Assert.Same(batata, gelmo.Item);
        // Passada a espera, volta ao canteiro sozinho.
        Passar(colonia, 60);
        Assert.Equal(EstadoTarefa.Concluida, plantio.Estado);
        Assert.Equal(3, colonia.Comida);

        var outro = colonia.PedirPlantio(Em(20, 16), Pe)!;
        for (var i = 0; i < 600 && gelmo.Item is null; i++) colonia.Tick();
        colonia.Cancelar(outro);
        Passar(colonia, 5);
        Assert.Equal(3, colonia.Comida);
        Assert.Empty(colonia.Reservas.Donos);
    }

    [Fact]
    public void Muro_sobre_o_pe_maduro_vence_a_colheita_automatica()
    {
        var (mundo, colonia) = Criar(1, 4);
        colonia.PedirPlantio(Em(20, 10), Pe);
        Passar(colonia, 25);
        colonia.DefinirPrioridade(Categoria.Alimento, Prioridade.Parada);
        Passar(colonia, 500);
        Assert.Contains(colonia.Tarefas, t => t is { Automatica: true, Tipo: TipoTarefa.Coletar });
        colonia.CriarItem("base:bloco_pedra", Em(18, 10));
        Assert.NotNull(colonia.PedirConstruir(Em(20, 10)));
        Passar(colonia, 30);
        Assert.NotEqual(CatalogoBlocos.Ar, mundo.Obter(20, Chao, 10));
        Assert.Empty(colonia.Tarefas);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Oito_pes_sustentam_a_colonia_inicial(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, semente);
        var colonia = InicioDeJogo.Criar(mapa, Base.Tudo);
        var inicio = colonia.Gelmos[0].Celula;
        var lugares = new List<Celula>();
        for (var z = 0; z < mapa.Mundo.Profundidade; z++)
        for (var x = 0; x < mapa.Mundo.Largura; x++)
            if (new Celula(x, mapa.Mundo.AlturaDoChao(x, z), z) is var c && colonia.PodeCultivar(c, Pe)) lugares.Add(c);
        var campo = lugares.OrderBy(c => Navegacao.Distancia(inicio, c)).Take(8).ToList();
        foreach (var c in campo) Assert.NotNull(colonia.PedirPlantio(c, Pe));

        var comFome = 0;
        var maior = 0;
        double plantado = 0;
        for (var i = 0; i < 2400 * 20; i++)
        {
            colonia.Tick();
            maior = Math.Max(maior, colonia.Comida);
            if (colonia.Gelmos.Any(g => g.ComFome)) comFome++;
            if (plantado == 0 && !colonia.Tarefas.Any(t => t.Tipo == TipoTarefa.Plantar)) plantado = colonia.Agora;
        }
        saida.WriteLine($"RESUMO plantação {semente}: {lugares.Count} lugares, campo em {campo[0]} a {Navegacao.Distancia(inicio, campo[0]):0} m; os 8 plantados aos {plantado:0} s; sobram {colonia.Comida} batatas (pico {maior}); {comFome / 20} s com fome");
        Assert.True(comFome < 60 * 20);
        Assert.True(plantado > 0);
        // O que já estava marcado quando a comida bastou: os 8 pés e umas poucas frutíferas de perto.
        Assert.InRange(maior, 9, 10 * colonia.Gelmos.Count + 3 * 8 + 5 * 4);
    }
}
