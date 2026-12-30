using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

public class DesabamentoTestes(ITestOutputHelper saida)
{
    private const int Chao = 8;
    private static readonly byte Pedra = Base.Blocos.IndiceDe("base:pedra");
    private static readonly byte Talhada = Base.Blocos.IndiceDe("base:pedra_talhada");

    private static Mundo Plano(int lado = 32)
    {
        var mundo = new Mundo(lado, 32, lado);
        for (var z = 0; z < lado; z++)
        for (var x = 0; x < lado; x++)
            mundo.PreencherColuna(x, z, 0, Chao, Pedra);
        return mundo;
    }

    private static Colonia.Colonia Criar(Mundo mundo) => new(new Navegacao(mundo), Base.Tudo);

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static int Total(Colonia.Colonia colonia, string tipo) => colonia.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);

    [Fact]
    public void Balanco_de_3_fica_e_o_quarto_cai()
    {
        var mundo = Plano();
        var colonia = Criar(mundo);
        for (var y = 0; y < 5; y++) mundo.Definir(10, Chao + y, 10, Talhada);
        for (var x = 11; x <= 14; x++) mundo.Definir(x, Chao + 4, 10, Talhada);
        Passar(colonia, 5);
        Assert.Equal(Talhada, mundo.Obter(13, Chao + 4, 10));
        Assert.Equal(CatalogoBlocos.Ar, mundo.Obter(14, Chao + 4, 10));
        Assert.Empty(colonia.Quedas);
        Assert.Equal(1, Total(colonia, Colonia.Colonia.BlocoDePedra));
    }

    [Fact]
    public void Cortar_o_pilar_derruba_tudo_sem_perder_material()
    {
        var mundo = Plano();
        var colonia = Criar(mundo);
        for (var y = 0; y < 5; y++) mundo.Definir(10, Chao + y, 10, Talhada);
        for (var dz = -1; dz <= 1; dz++)
        for (var dx = -1; dx <= 1; dx++)
            mundo.Definir(10 + dx, Chao + 5, 10 + dz, Talhada);
        Passar(colonia, 1);
        Assert.Empty(colonia.Itens);

        mundo.Definir(10, Chao, 10, CatalogoBlocos.Ar);
        Passar(colonia, 5);
        Assert.Equal(13, Total(colonia, Colonia.Colonia.BlocoDePedra));
        Assert.Equal(Chao, mundo.AlturaDoChao(10, 10));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Atualizar_aos_poucos_da_o_mesmo_que_calcular_do_zero(int semente)
    {
        var mundo = Plano(16);
        var estabilidade = new Estabilidade(mundo);
        var sorteio = new Random(semente);
        for (var rodada = 0; rodada < 60; rodada++)
        {
            for (var i = 0; i < 50; i++)
                mundo.Definir(sorteio.Next(16), sorteio.Next(3, 16), sorteio.Next(16), sorteio.Next(5) < 2 ? CatalogoBlocos.Ar : Pedra);
            var doZero = new Estabilidade(mundo);
            for (var y = 0; y < 32; y++)
            for (var z = 0; z < 16; z++)
            for (var x = 0; x < 16; x++)
                if (doZero.Distancia(x, y, z) != estabilidade.Distancia(x, y, z)) Assert.Fail($"({x}, {y}, {z}) na rodada {rodada}");
            Assert.True(doZero.Soltos.ToHashSet().SetEquals(estabilidade.Soltos));
        }
    }

    [Fact]
    public void Obra_longe_do_apoio_espera_com_motivo()
    {
        var mundo = Plano();
        var colonia = Criar(mundo);
        colonia.CriarGelmo("A", new Celula(5, Chao, 5));
        for (var i = 0; i < 3; i++) colonia.CriarItem(Colonia.Colonia.BlocoDePedra, new Celula(6 + i, Chao, 6), 4);
        for (var y = 0; y < 2; y++) mundo.Definir(10, Chao + y, 10, Talhada);
        // Marcados de fora para dentro: os três primeiros esperam a vez, o último nunca terá apoio.
        var obras = Enumerable.Range(0, 4).Select(i => colonia.PedirConstruir(new Celula(14 - i, Chao + 1, 10))!).ToList();
        Passar(colonia, 60);
        Assert.Equal(Motivo.SemApoio, obras[0].Motivo);
        Assert.All(obras.Skip(1), o => Assert.Equal(EstadoTarefa.Concluida, o.Estado));
        Assert.Empty(colonia.Quedas);

        mundo.Definir(14, Chao, 10, Talhada);
        Passar(colonia, 30);
        Assert.Equal(EstadoTarefa.Concluida, obras[0].Estado);
    }

    [Fact]
    public void Quem_estava_em_cima_cai_e_volta_a_obedecer()
    {
        var mundo = Plano();
        var colonia = Criar(mundo);
        for (var y = 0; y < 6; y++) mundo.Definir(10, Chao + y, 10, Talhada);
        var gelmo = colonia.CriarGelmo("A", new Celula(10, Chao + 6, 10));
        var cavar = colonia.PedirCavar(new Celula(10, Chao + 3, 10))!;
        mundo.Definir(10, Chao, 10, CatalogoBlocos.Ar);
        colonia.Tick();
        colonia.Tick();
        Assert.True(gelmo.Caindo);
        Assert.InRange(gelmo.Posicao.Y, Chao + 5f, Chao + 6f);
        Passar(colonia, 5);
        Assert.False(gelmo.Caindo);
        Assert.Equal(EstadoTarefa.Concluida, cavar.Estado);
        colonia.OrdenarIr([gelmo], new Celula(20, Chao, 20));
        Passar(colonia, 15);
        Assert.Equal(new Celula(20, Chao, 20), gelmo.Celula);
    }

    [Fact]
    public void Estrado_sem_chao_se_desfaz_e_solta_o_que_tinha()
    {
        var mundo = Plano();
        var colonia = Criar(mundo);
        colonia.CriarGelmo("A", new Celula(5, Chao, 5));
        colonia.CriarPosto("base:estrado", new Celula(10, Chao, 10));
        colonia.CriarItem(Colonia.Colonia.Cascalho, new Celula(8, Chao, 8), 3);
        Passar(colonia, 20);
        mundo.Definir(10, Chao - 1, 10, CatalogoBlocos.Ar);
        Passar(colonia, 5);
        Assert.Empty(colonia.Postos);
        Assert.Empty(colonia.Tarefas);
        Assert.Equal(3, Total(colonia, Colonia.Colonia.Cascalho));
    }

    [Fact]
    public void Gelmos_cavam_sob_uma_laje_e_ninguem_trava_quando_ela_cai()
    {
        var mundo = Plano(48);
        // Laje de 20x20x4 sobre pilares de 2x2 a cada 6 blocos.
        for (var z = 14; z < 34; z++)
        for (var x = 14; x < 34; x++)
        {
            mundo.PreencherColuna(x, z, Chao + 3, Chao + 7, Pedra);
            if (x % 6 < 2 && z % 6 < 2) mundo.PreencherColuna(x, z, Chao, Chao + 3, Pedra);
        }
        var colonia = Criar(mundo);
        for (var i = 0; i < 30; i++) colonia.CriarGelmo("M" + i, new Celula(2 + i % 10, Chao, 2 + i / 10));
        // A borda da laje já nasce fora do alcance e cai logo no começo.
        var antes = Blocos();
        Passar(colonia, 10);
        Assert.InRange(Blocos(), 1, antes - 1);
        var tarefas = new List<Tarefa>();
        for (var y = 2; y >= 0; y--)
        for (var z = 14; z < 34; z++)
        for (var x = 14; x < 34; x++)
            if (mundo.Obter(x, Chao + y, z) != CatalogoBlocos.Ar) tarefas.Add(colonia.PedirCavar(new Celula(x, Chao + y, z))!);

        double pior = 0;
        var maximo = 0;
        var relogio = new System.Diagnostics.Stopwatch();
        for (var i = 0; i < 300 * 20; i++)
        {
            relogio.Restart();
            colonia.Tick();
            pior = Math.Max(pior, relogio.Elapsed.TotalMilliseconds);
            maximo = Math.Max(maximo, colonia.Quedas.Count);
        }
        var depois = Blocos();
        saida.WriteLine($"DESABOU de {antes} para {depois} blocos; até {maximo} no ar; pior tick {pior:0.0} ms; restam {colonia.Tarefas.Count}");
        Assert.Empty(colonia.Quedas);
        Assert.Empty(colonia.Tarefas);
        Assert.True(antes - depois > 1000);
        Assert.Equal((antes - depois) * 25 / 2, Total(colonia, Colonia.Colonia.Cascalho));

        colonia.OrdenarIr(colonia.Gelmos, new Celula(40, Chao, 40));
        Passar(colonia, 90);
        Assert.Empty(colonia.Tarefas);

        int Blocos()
        {
            var total = 0;
            for (var y = Chao; y < 32; y++)
            for (var z = 0; z < 48; z++)
            for (var x = 0; x < 48; x++)
                if (mundo.Obter(x, y, z) != CatalogoBlocos.Ar) total++;
            return total;
        }
    }
}
