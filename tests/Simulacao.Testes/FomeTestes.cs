using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

public class FomeTestes(ITestOutputHelper saida)
{
    private const int Chao = 8;
    private const string Batata = "base:batata_geodo";

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private static (Mundo, Colonia.Colonia) Criar(params Planta[] plantas)
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        return (mundo, new Colonia.Colonia(new Navegacao(mundo, 0, plantas), Base.Tudo, plantas));
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    [Fact]
    public void Come_uma_batata_a_cada_dez_minutos()
    {
        var (_, colonia) = Criar();
        var gelmo = colonia.CriarGelmo("A", Em(5, 5));
        colonia.CriarItem(Batata, Em(12, 5), 8);
        for (var i = 0; i < 3700 * 20; i++)
        {
            colonia.Tick();
            Assert.False(gelmo.ComFome);
        }
        // Primeira refeição aos 10 min; em pouco mais de uma hora, seis.
        Assert.Equal(2, colonia.Comida);
        Assert.Empty(colonia.Tarefas);
    }

    [Fact]
    public void Sem_comida_fica_mais_lento_avisa_e_nao_morre()
    {
        var (_, colonia) = Criar();
        var gelmo = colonia.CriarGelmo("A", Em(2, 5));
        double Percorrer(int x)
        {
            var inicio = colonia.Agora;
            colonia.OrdenarIr([gelmo], Em(x, 5));
            while (gelmo.Celula != Em(x, 5)) colonia.Tick();
            return colonia.Agora - inicio;
        }

        var normal = Percorrer(27);
        Passar(colonia, 2000);
        Assert.Equal(0f, gelmo.Saciedade);
        Assert.Equal(Motivo.FaltaComida, gelmo.MotivoDaFome);
        Assert.InRange(Percorrer(2) / normal, 1.38, 1.48);

        colonia.CriarItem(Batata, Em(4, 5), 1);
        Passar(colonia, 20);
        Assert.False(gelmo.ComFome);
        Assert.Equal(Motivo.Nenhum, gelmo.MotivoDaFome);
        Assert.Equal(0, colonia.Comida);
    }

    [Fact]
    public void Varios_comem_do_mesmo_monte_e_o_trabalho_continua()
    {
        var (_, colonia) = Criar();
        for (var i = 0; i < 5; i++) colonia.CriarGelmo("G" + i, Em(5 + i, 5));
        foreach (var g in colonia.Gelmos) g.Saciedade = 20f;
        colonia.CriarItem(Batata, Em(12, 8), 5);
        var obras = Enumerable.Range(0, 10).Select(i => colonia.PedirCavar(Em(3 + i, 15, Chao - 1))!).ToList();
        Passar(colonia, 90);
        Assert.All(colonia.Gelmos, g => Assert.False(g.ComFome));
        Assert.Equal(0, colonia.Comida);
        Assert.All(obras, o => Assert.Equal(EstadoTarefa.Concluida, o.Estado));
    }

    [Fact]
    public void Comida_ilhada_e_pulada_e_a_ordem_direta_vem_antes()
    {
        var (mundo, colonia) = Criar();
        // A batata mais próxima está no alto de um pilar.
        for (var y = 0; y < 4; y++) mundo.Definir(8, Chao + y, 5, Base.Blocos.IndiceDe("base:pedra_talhada"));
        colonia.CriarItem(Batata, Em(8, 5, Chao + 4), 1);
        colonia.CriarItem(Batata, Em(20, 5), 1);
        var gelmo = colonia.CriarGelmo("A", Em(5, 5));
        gelmo.Saciedade = 30f;
        colonia.OrdenarIr([gelmo], Em(5, 25));
        Passar(colonia, 6);
        Assert.Equal(TipoTarefa.Ir, gelmo.Tarefa?.Tipo);
        Passar(colonia, 60);
        Assert.True(gelmo.Saciedade > 60f);
        Assert.Equal(1, colonia.Comida);
    }

    [Fact]
    public void Ordem_no_meio_da_refeicao_nao_some_com_a_batata()
    {
        var (_, colonia) = Criar();
        var gelmo = colonia.CriarGelmo("A", Em(5, 5));
        gelmo.Saciedade = 30f;
        colonia.CriarItem(Batata, Em(6, 5), 3);
        while (gelmo.Item is null) colonia.Tick();
        Assert.Equal(3, colonia.Comida);
        colonia.OrdenarIr([gelmo], Em(20, 20));
        Assert.Null(gelmo.Item);
        Assert.Equal(3, colonia.Comida);
        Passar(colonia, 60);
        Assert.Equal(2, colonia.Comida);
    }

    [Fact]
    public void Batateira_rende_duas_e_rebrota_em_oito_minutos()
    {
        var (_, colonia) = Criar(new Planta("base:batateira", 10.5f, Chao, 10.5f, 0, 1f));
        colonia.CriarGelmo("A", Em(5, 5));
        Assert.Null(colonia.PedirColeta(Em(10, 10), "colher"));
        Assert.Null(colonia.PedirPlantio(Em(10, 10), "base:pinheiro"));
        Assert.Equal([Em(10, 10)], colonia.ProntasPara("alimento"));
        var coleta = colonia.PedirColeta(Em(10, 10), "alimento")!;
        Assert.Empty(colonia.ProntasPara("alimento"));
        Assert.Equal(Categoria.Alimento, coleta.Categoria);
        Passar(colonia, 20);
        Assert.Equal(2, colonia.Comida);
        Assert.Null(colonia.PedirColeta(Em(10, 10)));
        Passar(colonia, 450);
        Assert.Null(colonia.PedirColeta(Em(10, 10)));
        Passar(colonia, 30);
        Assert.NotNull(colonia.PedirColeta(Em(10, 10)));
        Passar(colonia, 20);
        Assert.Equal(4, colonia.Comida);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Colonia_inicial_se_sustenta_com_batata_selvagem(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, semente);
        var colonia = InicioDeJogo.Criar(mapa, Base.Tudo);
        var pes = mapa.Plantas.Where(p => p.Tipo == "base:batateira").Select(p => new Celula((int)p.X, p.Y, (int)p.Z)).ToList();
        var inicio = colonia.Gelmos[0].Celula;
        // O jogador marca, de vez em quando, os 12 pés mais próximos.
        var perto = pes.OrderBy(c => Navegacao.Distancia(inicio, c)).Take(12).ToList();
        var comFome = 0;
        for (var i = 0; i < 2400 * 20; i++)
        {
            if (i % (120 * 20) == 0) foreach (var c in perto) colonia.PedirColeta(c, "alimento");
            colonia.Tick();
            if (colonia.Gelmos.Any(g => g.ComFome)) comFome++;
        }
        saida.WriteLine($"RESUMO semente {semente}: {pes.Count} pés, 12 mais próximos de {Navegacao.Distancia(inicio, perto[0]):0} a {Navegacao.Distancia(inicio, perto[^1]):0} m; sobram {colonia.Comida} batatas em 40 min; {comFome / 20} s com alguém com fome; presas {colonia.Tarefas.Count(t => t.Motivo != Motivo.Nenhum)}");
        Assert.True(comFome < 60 * 20);
        Assert.True(colonia.Comida > 0);
    }
}
