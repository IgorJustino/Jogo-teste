using System.Diagnostics;
using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

public class AguaTestes(ITestOutputHelper saida)
{
    private const int Chao = 8, Leito = 4;
    private const float Nivel = 6.7f;

    private readonly Mundo _mundo = new(32, 32, 32);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);
    private static byte Pedra => Base.Blocos.IndiceDe("base:pedra");

    /// <summary>Plano de terra, com um rio de 6 de largura (x de 20 a 25) de ponta a ponta.</summary>
    private Colonia.Colonia Criar(int gelmos = 1)
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, x is >= 20 and <= 25 ? Leito : Chao, Base.Blocos.IndiceDe("base:terra"));
        _navegacao = new Navegacao(_mundo, Nivel, []);
        var colonia = new Colonia.Colonia(_navegacao, Base.Tudo);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(5 + i, 5));
        return colonia;
    }

    private Navegacao _navegacao = null!;
    private Agua Agua => _navegacao.Agua;

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private void Cavar(int x, int z, int deY, int ateY = Chao - 1)
    {
        for (var y = ateY; y >= deY; y--) _mundo.Definir(x, y, z, CatalogoBlocos.Ar);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void O_rio_do_mapa_corre_sem_transbordar_nem_mudar_os_vaus(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, semente);
        var navegacao = new Navegacao(mapa.Mundo, mapa.NivelAgua, mapa.Plantas);
        var agua = navegacao.Agua;
        var rio = new List<(int X, int Z)>();
        for (var z = 0; z < 256; z++)
        for (var x = 0; x < 256; x++)
            if (agua.Profundidade(x, z) > 0f) rio.Add((x, z));

        float menor = 99, maior = 0;
        var relogio = Stopwatch.StartNew();
        const int passos = 5000;
        for (var i = 0; i < passos; i++)
        {
            agua.Avancar();
            if (i % 100 != 0) continue;
            foreach (var (x, z) in rio) (menor, maior) = (Math.Min(menor, agua.Superficie(x, z)), Math.Max(maior, agua.Superficie(x, z)));
        }
        var custo = relogio.Elapsed.TotalMilliseconds / passos;
        var molhadas = 0;
        for (var z = 0; z < 256; z++)
        for (var x = 0; x < 256; x++)
            if (agua.Profundidade(x, z) > 0f) molhadas++;
        float Ponta(int fila) => rio.Where(c => c.Z == fila).Average(c => agua.Superficie(c.X, c.Z));
        saida.WriteLine($"RESUMO rio {semente}: {rio.Count} colunas, {molhadas} depois de 8 min; nível de {menor:0.00} a {maior:0.00}; pontas {Ponta(0):0.00} e {Ponta(255):0.00}; vaus mudados {navegacao.Agua.Mudancas.Count}; {custo:0.000} ms por passo");
        Assert.InRange(menor, 30.1f, 30.7f);
        Assert.InRange(maior, 30.7f, 31.1f);
        Assert.Equal(rio.Count, molhadas);
        Assert.Empty(agua.Mudancas);
        Assert.True(Ponta(0) > Ponta(255));
    }

    [Fact]
    public void Um_canal_leva_a_agua_e_permite_plantar_longe_do_rio()
    {
        var colonia = Criar();
        var longe = Em(5, 18);
        Assert.False(colonia.PodeCultivar(longe, "base:batateira_plantada"));
        for (var x = 8; x < 19; x++) Cavar(x, 16, 6);
        Passar(colonia, 30);
        Assert.Equal(0f, Agua.Profundidade(12, 16));

        Cavar(19, 16, 6);
        Passar(colonia, 120);
        for (var x = 8; x < 20; x++) Assert.InRange(Agua.Superficie(x, 16), 6.4f, 7f);
        Assert.True(colonia.PodeCultivar(longe, "base:batateira_plantada"));
        // Canal raso: os Gelmos atravessam a pé.
        Assert.True(_navegacao.PodeFicar(Em(12, 16, 6)));

        // Tampado e seco, volta a não dar.
        for (var x = 8; x < 20; x++)
        for (var y = 6; y < Chao; y++) _mundo.Definir(x, y, 16, Pedra);
        Passar(colonia, 5);
        Assert.False(colonia.PodeCultivar(longe, "base:batateira_plantada"));
    }

    [Fact]
    public void Represa_sobe_de_um_lado_baixa_do_outro_e_nao_inunda()
    {
        var colonia = Criar();
        for (var x = 20; x <= 25; x++)
        for (var y = Leito; y < Chao; y++) _mundo.Definir(x, y, 16, Pedra);
        Passar(colonia, 600);
        Assert.InRange(Agua.Superficie(22, 4), 7.4f, Nivel + Agua.SubidaMaxima + 0.05f);
        Assert.True(Agua.Superficie(22, 28) < 5.6f);
        // No lado baixo já dá para atravessar; no alto, não.
        Assert.True(_navegacao.PodeFicar(Em(22, 28, Leito)));
        Assert.False(_navegacao.PodeFicar(Em(22, 4, Leito)));
        for (var x = 0; x < 20; x++) Assert.Equal(0f, Agua.Profundidade(x, 8));

        for (var x = 20; x <= 25; x++) Cavar(x, 16, Leito);
        Passar(colonia, 300);
        Assert.InRange(Agua.Superficie(22, 4), 6.4f, 7f);
        Assert.InRange(Agua.Superficie(22, 28), 6.4f, 7f);
    }

    [Fact]
    public void Uma_vala_isolada_guarda_a_agua_que_recebeu()
    {
        var colonia = Criar();
        for (var x = 10; x < 20; x++) Cavar(x, 16, 5);
        Passar(colonia, 60);
        for (var y = 5; y < Chao; y++) _mundo.Definir(19, y, 16, Pedra);
        float Total() => Enumerable.Range(10, 9).Sum(x => Agua.Profundidade(x, 16));
        var antes = Total();
        Assert.True(antes > 10f);
        Passar(colonia, 200);
        Assert.InRange(Total(), antes - 0.01f, antes + 0.01f);
        Assert.InRange(Agua.Superficie(10, 16) - Agua.Superficie(18, 16), -0.05f, 0.05f);
    }

    [Fact]
    public void Tunel_sob_o_rio_fica_seco_ate_alguem_abrir_para_a_agua()
    {
        var colonia = Criar();
        for (var x = 16; x < 30; x++)
        for (var y = 1; y < 3; y++) _mundo.Definir(x, y, 16, CatalogoBlocos.Ar);
        Passar(colonia, 20);
        Assert.True(_navegacao.PodeFicar(Em(22, 16, 1)));
        Assert.InRange(Agua.Superficie(22, 16), 6.4f, 7f);

        // Uma boca lateral, encostada no rio, deixa a água entrar.
        for (var y = 4; y < 6; y++) _mundo.Definir(19, y, 10, CatalogoBlocos.Ar);
        Passar(colonia, 20);
        Assert.False(_navegacao.PodeFicar(Em(19, 10, 4)));
        Assert.Equal(Chao, _mundo.AlturaDoChao(19, 10));
    }

    [Fact]
    public void Quem_e_pego_pela_agua_sai_nadando_e_os_itens_boiam()
    {
        var colonia = Criar();
        for (var z = 10; z < 20; z++)
        for (var x = 12; x < 19; x++) Cavar(x, z, 4);
        var gelmo = colonia.CriarGelmo("Fundo", Em(15, 15, 4));
        var item = colonia.CriarItem("base:lenha", Em(14, 13, 4), 2);
        Assert.Equal(4, gelmo.Celula.Y);
        for (var z = 12; z < 16; z++) Cavar(19, z, 4);

        var maiorSalto = 0f;
        for (var i = 0; i < 60 * 20; i++)
        {
            colonia.Tick();
            maiorSalto = Math.Max(maiorSalto, (gelmo.Posicao - gelmo.PosicaoAnterior).Length());
        }
        Assert.True(Agua.Profundidade(15, 15) > 2f);
        Assert.True(_navegacao.PodeFicar(gelmo.Celula));
        Assert.False(gelmo.Nadando);
        Assert.True(maiorSalto < 0.2f);
        Assert.True(_navegacao.PodeFicar(item.Celula));
        Assert.Equal(2, item.Quantidade);
        // De volta ao normal, obedece.
        colonia.OrdenarIr([gelmo], Em(5, 25));
        Passar(colonia, 40);
        Assert.Equal(Em(5, 25), gelmo.Celula);
    }

    [Fact]
    public void Sem_agua_por_perto_a_plantacao_para_de_crescer()
    {
        var colonia = Criar();
        for (var x = 10; x < 20; x++) Cavar(x, 16, 6);
        Passar(colonia, 60);
        colonia.CriarItem("base:batata_geodo", Em(8, 8), 4);
        Assert.NotNull(colonia.PedirPlantio(Em(5, 16), "base:batateira_plantada"));
        Passar(colonia, 60);
        Assert.Equal(1, colonia.Mudas);
        for (var x = 10; x < 20; x++)
        for (var y = 6; y < Chao; y++) _mundo.Definir(x, y, 16, Pedra);
        Passar(colonia, 700);
        Assert.InRange(colonia.Comida, 1, 3);
        // A água volta: amadurece, e a colônia colhe.
        for (var x = 10; x < 20; x++) Cavar(x, 16, 6);
        Passar(colonia, 90);
        Assert.InRange(colonia.Comida, 4, 6);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Os_gelmos_constroem_uma_represa_no_rio_do_mapa(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, semente);
        var mundo = mapa.Mundo;
        var navegacao = new Navegacao(mundo, mapa.NivelAgua, mapa.Plantas);
        var agua = navegacao.Agua;
        var colonia = new Colonia.Colonia(navegacao, Base.Tudo, mapa.Plantas);
        var z = Enumerable.Range(90, 80).MinBy(f => Enumerable.Range(0, 256).Count(x => agua.Profundidade(x, f) > 0f));
        var rio = Enumerable.Range(0, 256).Where(x => agua.Profundidade(x, z) > 0f).ToList();
        var margem = new Celula(rio[^1] + 6, mundo.AlturaDoChao(rio[^1] + 6, z), z);
        for (var i = 0; i < 5; i++) colonia.CriarGelmo("G" + i, margem);

        var blocos = 0;
        for (var x = rio[0] - 3; x <= rio[^1] + 3; x++)
        for (var y = mundo.AlturaDoChao(x, z); y < 32; y++)
            if (colonia.PedirConstruir(new Celula(x, y, z)) is not null) blocos++;
        for (var i = 0; i < blocos; i += 4) colonia.CriarItem("base:bloco_pedra", margem, 4);

        double pronta = 0;
        for (var i = 0; i < 900 * 20; i++)
        {
            colonia.Tick();
            if (pronta == 0 && !colonia.Tarefas.Any(t => t.Tipo == TipoTarefa.Construir)) pronta = colonia.Agora;
        }
        var faltam = colonia.Tarefas.Where(t => t.Tipo == TipoTarefa.Construir).GroupBy(t => t.Motivo).Select(g => $"{g.Key} {g.Count()}");
        float Nivel(int fila) => Enumerable.Range(rio[0] - 12, rio.Count + 24).Where(x => agua.Profundidade(x, fila) > 0.3f).Select(x => agua.Superficie(x, fila)).DefaultIfEmpty(0).Average();
        saida.WriteLine($"RESUMO represa {semente}: z {z}, {rio.Count} de largura, {blocos} blocos, pronta aos {pronta:0} s; acima {Nivel(z - 5):0.00}, abaixo {Nivel(z + 5):0.00}; faltam [{string.Join(", ", faltam)}]");
        Assert.True(pronta > 0);
        Assert.True(Nivel(z - 5) > 31.1f);
        Assert.True(Nivel(z + 5) < 30.4f);
        Assert.All(colonia.Gelmos, g => Assert.True(navegacao.PodeFicar(g.Celula)));
    }
}
