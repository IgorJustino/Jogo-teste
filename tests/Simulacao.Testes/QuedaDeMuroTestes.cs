using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>A pedra construída cai quando some a última pedra que a segurava por baixo, e o que está em cima vai junto.</summary>
public class QuedaDeMuroTestes
{
    private const int Chao = 8;
    private static readonly byte Pedra = Base.Blocos.IndiceDe("base:pedra");
    private static readonly byte Talhada = Base.Blocos.IndiceDe("base:pedra_talhada");
    private readonly Mundo _mundo = new(32, 32, 32);
    private readonly Colonia.Colonia _colonia;
    private int _id = 5000;

    public QuedaDeMuroTestes()
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++) _mundo.PreencherColuna(x, z, 0, Chao, Pedra);
        _colonia = new(new Navegacao(_mundo), Base.Tudo);
    }

    private void Por(string forma, int x, int y, int z = 10) => _mundo.Colocar(new Peca(_id++, Base.Tudo.Formas[forma], Talhada, new Celula(x, Chao + y, z), forma == "base:duplo" ? 3 : 0, false));
    private void Quebrar(int x, int y, int z = 10) => _mundo.Tirar(_mundo.PecaEm(new Celula(x, Chao + y, z))!);
    private bool Ha(int x, int y, int z = 10) => _mundo.Obter(x, Chao + y, z) == Talhada;
    private int NoChao() => _colonia.Itens.Where(i => i.Tipo == Colonia.Colonia.BlocoDePedra).Sum(i => i.Quantidade);

    private void Passar(double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) _colonia.Tick();
    }

    /// <summary>Pedras de 2 ao longo de x, a partir de 8. A fileira pode começar uma casa depois.</summary>
    private void Fileira(int y, int pedras, int desvio = 0)
    {
        for (var i = 0; i < pedras; i++) Por("base:duplo", 8 + desvio + i * 2, y);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(14)]
    public void Pedras_enfileiradas_caem_com_a_de_baixo_e_as_vizinhas_ficam(int x)
    {
        for (var y = 0; y < 3; y++) Fileira(y, 4);
        Quebrar(x, 0);
        Passar(4);
        for (var y = 0; y < 3; y++)
        for (var i = 8; i < 16; i++) Assert.Equal(i != x && i != x + 1, Ha(i, y));
        Assert.Equal(2, NoChao());
        Assert.Empty(_colonia.Quedas);
    }

    [Fact]
    public void Pedra_sobreposta_so_cai_quando_as_duas_de_baixo_se_vao()
    {
        Fileira(0, 4);
        Fileira(1, 4);
        // Encaixada: a do meio ocupa 11 e 12, metade em cada uma das de baixo.
        Fileira(2, 3, 1);
        Quebrar(10, 1);
        Passar(4);
        Assert.True(Ha(11, 2) && Ha(12, 2) && Ha(9, 2));
        Quebrar(12, 1);
        Passar(4);
        Assert.False(Ha(11, 2) || Ha(12, 2));
        Assert.True(Ha(9, 2) && Ha(13, 2));
        Assert.Equal(1, NoChao());
    }

    [Fact]
    public void Pedra_tirada_do_pe_do_muro_fica_no_chao_e_nao_em_cima_dele()
    {
        for (var y = 0; y < 4; y++) Fileira(y, 4, y % 2);
        _colonia.CriarGelmo("A", new Celula(12, Chao, 13));
        Assert.NotNull(_colonia.PedirCavar(new Celula(12, Chao, 10)));
        Passar(30);
        Assert.False(Ha(12, 0));
        Assert.True(Ha(12, 1) && Ha(12, 3));
        Assert.All(_colonia.Itens, i => Assert.Equal(Chao, i.Celula.Y));
        Assert.Equal(1, NoChao());
    }

    [Fact]
    public void O_que_nasceu_em_balanco_continua_preso_de_lado()
    {
        for (var y = 0; y < 3; y++) Por("base:inteiro", 8, y);
        for (var x = 9; x <= 11; x++) _mundo.Definir(x, Chao + 2, 10, Talhada);
        // Um bloco solto embaixo, sem encostar, não era apoio de ninguém.
        _mundo.Definir(10, Chao, 10, Talhada);
        _mundo.Definir(10, Chao, 10, CatalogoBlocos.Ar);
        Passar(4);
        Assert.True(Ha(9, 2) && Ha(10, 2) && Ha(11, 2));
    }

    [Fact]
    public void Terreno_segue_a_regra_antiga()
    {
        _mundo.Definir(10, Chao - 3, 10, CatalogoBlocos.Ar);
        Passar(4);
        Assert.Equal(Pedra, _mundo.Obter(10, Chao - 2, 10));
        // Mas o muro em cima do buraco cai.
        Por("base:inteiro", 20, 0);
        _mundo.Definir(20, Chao - 1, 10, CatalogoBlocos.Ar);
        Passar(4);
        Assert.False(Ha(20, 0));
    }

    [Fact]
    public void Escada_que_sai_debaixo_nao_derruba_o_piso()
    {
        for (var y = 0; y < 3; y++) Por("base:inteiro", 8, y);
        Por("base:inteiro", 9, 2);
        Por("base:inteiro", 9, 0);
        Por("base:escada", 9, 1);
        Quebrar(9, 1);
        Passar(4);
        Assert.True(Ha(9, 2));
    }

    private Oco EmCimaDaTorre(string tipo, int altura)
    {
        for (var y = 0; y < altura; y++)
        for (var z = 9; z < 12; z++)
        for (var x = 9; x < 12; x++) _mundo.Definir(x, Chao + y, z, Talhada);
        var oco = _colonia.CriarInimigo(tipo, new Celula(10, Chao + altura, 10))!;
        Assert.Equal(Chao + altura, oco.Celula.Y);
        for (var z = 9; z < 12; z++)
        for (var x = 9; x < 12; x++) _mundo.Definir(x, Chao, z, CatalogoBlocos.Ar);
        return oco;
    }

    [Fact]
    public void Inimigo_cai_com_peso_e_se_fere_pela_altura()
    {
        var oco = EmCimaDaTorre("base:vulto", 5);
        var ticks = 0;
        while (oco.Posicao.Y > Chao && ticks < 100) { _colonia.Tick(); ticks++; }
        // 5 blocos em queda livre levam uns 0,85 s; andando, levariam mais de 2 s.
        Assert.InRange(ticks, 14, 24);
        Assert.Null(oco.InicioDaQueda);
        Assert.Equal(110f, oco.Vida, 1f);
    }

    [Fact]
    public void Lasca_fraca_morre_na_queda_alta()
    {
        var oco = EmCimaDaTorre("base:lasca", 9);
        Passar(3);
        Assert.DoesNotContain(oco, _colonia.Ocos);
    }

    [Fact]
    public void Pedra_na_cabeca_fere_o_inimigo_e_so_deixa_o_Gelmo_tonto()
    {
        // O teto fica preso ao pilar pelos lados, e o pilar sai.
        foreach (var x in (int[])[10, 20])
        {
            for (var y = 0; y < 5; y++) _mundo.Definir(x, Chao + y, 10, Talhada);
            _mundo.Definir(x + 1, Chao + 4, 10, Talhada);
        }
        var oco = _colonia.CriarInimigo("base:vulto", new Celula(11, Chao, 10))!;
        var gelmo = _colonia.CriarGelmo("A", new Celula(21, Chao, 10));
        var vida = gelmo.Vida;
        foreach (var x in (int[])[10, 20]) _mundo.Definir(x, Chao, 10, CatalogoBlocos.Ar);
        var tonto = false;
        for (var i = 0; i < 40; i++)
        {
            // Os dois ficam parados debaixo do teto.
            (oco.Celula, oco.Posicao) = (new Celula(11, Chao, 10), new Celula(11, Chao, 10).Centro);
            (gelmo.Celula, gelmo.Posicao) = (new Celula(21, Chao, 10), new Celula(21, Chao, 10).Centro);
            _colonia.Tick();
            tonto |= gelmo.Tonto;
        }
        Assert.Equal(145f, oco.Vida, 1f);
        Assert.True(tonto);
        Assert.Equal(vida, gelmo.Vida, 1f);
    }

    [Fact]
    public void Construcao_que_cai_e_destruida_e_devolve_metade()
    {
        _mundo.Definir(10, Chao, 10, Talhada);
        _colonia.CriarGelmo("A", new Celula(13, Chao, 10));
        var posto = _colonia.CriarPosto("base:sentinela", new Celula(10, Chao + 1, 10))!;
        _colonia.CriarItem("base:lenha", new Celula(12, Chao, 12), 4);
        for (var i = 0; i < 20 * 60 && !posto.Pronto; i++) _colonia.Tick();
        Assert.True(posto.Pronto);
        posto.Lascas.AddRange(["base:lasca_ciano", "base:lasca_ciano"]);
        _mundo.Definir(10, Chao, 10, CatalogoBlocos.Ar);
        Passar(3);
        Assert.Empty(_colonia.Postos);
        int Quantos(string tipo) => _colonia.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);
        Assert.Equal((2, 1), (Quantos("base:lenha"), Quantos("base:lasca_ciano")));
    }
}
