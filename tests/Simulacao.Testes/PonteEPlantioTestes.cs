using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

public class PonteEPlantioTestes(ITestOutputHelper saida)
{
    private const int Chao = 12;
    private const string Corda = Colonia.Colonia.Corda;

    private readonly Mundo _mundo = new(48, 32, 48);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    /// <summary>Terreno plano de grama, com um abismo de x = 16 a 27 e a margem leste mais alta, se pedido.</summary>
    private Colonia.Colonia Criar(bool abismo = true, int subida = 0, params Planta[] plantas)
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++)
        {
            var topo = abismo && x is >= 16 and < 28 ? 2 : x >= 28 ? Chao + subida : Chao;
            _mundo.PreencherColuna(x, z, 0, topo - 1, Base.Blocos.IndiceDe("base:pedra"));
            _mundo.PreencherColuna(x, z, topo - 1, topo, Base.Blocos.IndiceDe("base:grama"));
        }
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, plantas), Base.Tudo, plantas);
        for (var i = 0; i < 3; i++) colonia.CriarGelmo("M" + i, Em(4 + i, 10));
        return colonia;
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static int Total(Colonia.Colonia colonia, string tipo) => colonia.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);

    [Theory]
    [InlineData(20, 20, 0, false)]
    [InlineData(20, 20, 0, true)]
    [InlineData(12, 29, 0, false)]
    [InlineData(20, 23, 3, false)]
    [InlineData(12, 27, 4, true)]
    public void Ponte_liga_os_dois_lados_em_qualquer_direcao(int zA, int zB, int subida, bool comecaDoOutroLado)
    {
        var colonia = Criar(subida: subida);
        Celula a = Em(15, zA), b = Em(28, zB, Chao + subida);
        var obra = comecaDoOutroLado ? colonia.PedirPonte(b, a) : colonia.PedirPonte(a, b);
        Assert.NotNull(obra);
        Assert.Equal(a, obra.Canto);
        Passar(colonia, 3);
        Assert.Equal((Corda, Colonia.Colonia.CordasPara(a, b)), obra.Falta);

        colonia.CriarItem(Corda, Em(5, 14), 8);
        colonia.OrdenarIr([colonia.Gelmos[0]], Em(40, 30, Chao + subida));
        Passar(colonia, 120);
        Assert.Single(colonia.Pontes);
        Assert.Empty(colonia.Postos);
        Assert.Empty(colonia.Tarefas);
        Assert.Equal(8 - Colonia.Colonia.CordasPara(a, b), Total(colonia, Corda));
        Assert.Equal(Em(40, 30, Chao + subida), colonia.Gelmos[0].Celula);
        colonia.OrdenarIr(colonia.Gelmos, Em(5, 5));
        Passar(colonia, 60);
        Assert.All(colonia.Gelmos, m => Assert.True(m.Celula.X < 16));
    }

    [Fact]
    public void Ponte_impossivel_e_recusada_com_motivo()
    {
        var colonia = Criar(subida: 6, plantas: new Planta("base:pinheiro", 20.5f, 8, 30.5f, 0, 1f));
        Assert.Equal(ProblemaDePonte.IngremeDemais, colonia.ConferirPonte(Em(15, 20), Em(28, 20, Chao + 6)));
        Assert.Equal(ProblemaDePonte.LongaDemais, colonia.ConferirPonte(Em(2, 20), Em(40, 20, Chao + 6)));
        Assert.Equal(ProblemaDePonte.CurtaDemais, colonia.ConferirPonte(Em(4, 20), Em(5, 20)));
        Assert.Equal(ProblemaDePonte.PontaSemChao, colonia.ConferirPonte(Em(15, 20), Em(20, 20)));
        for (var y = 2; y < 20; y++) _mundo.Definir(21, y, 10, Base.Blocos.IndiceDe("base:pedra"));
        Assert.Equal(ProblemaDePonte.Obstruida, colonia.ConferirPonte(Em(15, 8), Em(30, 12, Chao + 6) with { X = 34 }));
        Assert.Null(colonia.PedirPonte(Em(4, 20), Em(5, 20)));
        Assert.Empty(colonia.Postos);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ponte_desfeita_devolve_a_corda_e_quem_estava_nela_cai(bool perdeAPonta)
    {
        var colonia = Criar();
        colonia.CriarItem(Corda, Em(5, 14), 4);
        colonia.PedirPonte(Em(15, 20), Em(28, 20));
        Passar(colonia, 60);
        var ponte = Assert.Single(colonia.Pontes);
        colonia.OrdenarIr([colonia.Gelmos[0]], Em(22, 20));
        Passar(colonia, 20);
        Assert.Equal(Em(22, 20), colonia.Gelmos[0].Celula);

        if (perdeAPonta) _mundo.Definir(28, Chao - 1, 20, CatalogoBlocos.Ar);
        else colonia.RemoverPonte(ponte);
        Passar(colonia, 5);
        Assert.Empty(colonia.Pontes);
        Assert.Equal(4, Total(colonia, Corda));
        Assert.Equal(2, colonia.Gelmos[0].Celula.Y);
        Assert.False(colonia.Gelmos[0].Caindo);
    }

    [Fact]
    public void Arvore_plantada_cresce_barra_o_caminho_e_rende_lenha()
    {
        var colonia = Criar(abismo: false);
        Assert.NotNull(colonia.PedirPlantio(Em(20, 20), "base:carvalho"));
        Assert.Null(colonia.PedirPlantio(Em(22, 20), "base:carvalho"));
        Assert.Null(colonia.PedirPlantio(Em(30, 30), "base:rocha"));
        Passar(colonia, 30);
        Assert.Empty(colonia.Tarefas);
        Assert.Equal(1, colonia.Mudas);
        Assert.Null(colonia.PedirColeta(Em(20, 20)));
        // A muda não barra ninguém, e o que foi largado nela é empurrado quando ela cresce.
        colonia.CriarItem("base:cascalho", Em(20, 20));
        Passar(colonia, 900);
        Assert.Equal(0, colonia.Mudas);
        Assert.Null(colonia.ItemEm(Em(20, 20)));
        Assert.Equal(1, Total(colonia, "base:cascalho"));
        Assert.NotNull(colonia.PedirColeta(Em(20, 20), "cortar"));
        Passar(colonia, 30);
        Assert.InRange(Total(colonia, "base:lenha"), 2, 2);
        Assert.Null(colonia.PedirPlantio(Em(20, 20), "base:pinheiro"));
        Assert.NotNull(colonia.PedirColeta(Em(20, 20), "cortar"));
        Passar(colonia, 20);
        Assert.NotNull(colonia.PedirPlantio(Em(20, 20), "base:pinheiro"));
    }

    [Fact]
    public void Nao_se_planta_em_pedra_nem_sob_teto_a_arvore_cresce()
    {
        var colonia = Criar(abismo: false);
        _mundo.Definir(10, Chao - 1, 30, Base.Blocos.IndiceDe("base:pedra"));
        Assert.Null(colonia.PedirPlantio(Em(10, 30), "base:pinheiro"));
        colonia.PedirPlantio(Em(20, 20), "base:carvalho");
        Passar(colonia, 30);
        for (var y = 0; y < 5; y++) _mundo.Definir(21, Chao + y, 20, Base.Blocos.IndiceDe("base:pedra"));
        _mundo.Definir(20, Chao + 4, 20, Base.Blocos.IndiceDe("base:pedra"));
        Passar(colonia, 700);
        Assert.Equal(1, colonia.Mudas);
        _mundo.Definir(20, Chao + 4, 20, CatalogoBlocos.Ar);
        Passar(colonia, 10);
        Assert.Equal(0, colonia.Mudas);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Ponte_atravessa_o_rio_do_mapa(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, semente);
        var mundo = mapa.Mundo;
        var colonia = InicioDeJogo.Criar(mapa, Base.Tudo);
        Celula NoChao(int x, int z) => new(x, mundo.AlturaDoChao(x, z), z);

        // Procura, como o jogador faria, a travessia mais curta com as duas pontas secas.
        (Celula A, Celula B)? melhor = null;
        var testadas = 0;
        for (var z = 100; z < 156; z++)
        for (var x = 60; x < 118; x++)
        for (var largura = 6; largura <= 30; largura++)
        {
            Celula oeste = NoChao(x, z), leste = NoChao(x + largura, z);
            if (oeste.Y < 31 || leste.Y < 31 || NoChao(x + largura / 2, z).Y >= 30) continue;
            if (melhor is { } m && Colonia.Colonia.Comprimento(m.A, m.B) <= largura) break;
            testadas++;
            if (colonia.ConferirPonte(leste, oeste) != ProblemaDePonte.Nenhum) continue;
            melhor = (leste, oeste);
            break;
        }
        Assert.NotNull(melhor);
        var (a, b) = melhor.Value;
        colonia.CriarItem(Corda, NoChao(125, 125), 8);
        var outroLado = new Celula(b.X - 3, 0, b.Z);
        outroLado = NoChao(outroLado.X, outroLado.Z);
        colonia.OrdenarIr([colonia.Gelmos[0]], outroLado);
        Passar(colonia, 5);
        Assert.Equal(Motivo.SemCaminho, colonia.Tarefas[0].Motivo);
        // Marcada de propósito a partir da margem que ninguém alcança.
        Assert.NotNull(colonia.PedirPonte(b, a));
        for (var i = 0; i < 240 * 20 && colonia.Tarefas.Any(t => t.Tipo == TipoTarefa.Ir); i++) colonia.Tick();
        saida.WriteLine($"PONTE semente {semente}: {a} a {b}, {Colonia.Colonia.Comprimento(a, b):0} m, {Colonia.Colonia.CordasPara(a, b)} cordas; atravessou aos {colonia.Agora:0} s");
        Assert.Single(colonia.Pontes);
        Assert.True(colonia.Gelmos[0].Celula.X <= b.X);
    }
}
