using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class PortaTestes
{
    private const int Chao = 8, Muro = 16;

    private readonly Mundo _mundo = new(32, 32, 32);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private Colonia.Colonia Criar(int gelmos = 2)
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, []), Base.Tudo);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(10 + i, 5));
        return colonia;
    }

    private void Erguer(int x, int z, int altura = 4) => _mundo.PreencherColuna(x, z, Chao, Chao + altura, Base.Blocos.IndiceDe("base:pedra"));

    /// <summary>Um muro de ponta a ponta do mapa, com um vão.</summary>
    private void Dividir(int vao, int largura = 2)
    {
        for (var x = 0; x < 32; x++)
            if (x < vao || x >= vao + largura) Erguer(x, Muro);
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static Posto Montar(Colonia.Colonia colonia, string tipo, Celula canto, bool girado = false)
    {
        var porta = colonia.CriarPosto(tipo, canto, girado)!;
        foreach (var (item, quantos) in porta.Tipo.Custo!) colonia.CriarItem(item, Em(12, 8), quantos);
        for (var i = 0; i < 90 * 20 && !porta.Pronto; i++) colonia.Tick();
        Assert.True(porta.Pronto);
        return porta;
    }

    [Theory]
    [InlineData("base:porta_madeira", false)]
    [InlineData("base:porta_ferragens", false)]
    [InlineData("base:portao_reforcado", false)]
    [InlineData("base:porta_ferragens", true)]
    [InlineData("base:portao_reforcado", true)]
    public void Cada_porta_e_montada_com_o_seu_custo_e_deixa_passar(string tipo, bool girado)
    {
        var colonia = Criar();
        if (girado)
        {
            for (var z = 0; z < 32; z++)
                if (z < 10 || z >= 12) Erguer(Muro, z);
        }
        else
        {
            Dividir(10);
        }
        var porta = Montar(colonia, tipo, girado ? Em(Muro, 10) : Em(10, Muro), girado);
        Assert.Empty(colonia.Itens);

        var longe = girado ? Em(28, 11) : Em(11, 28);
        colonia.OrdenarIr([colonia.Gelmos[0]], longe);
        Passar(colonia, 30);
        Assert.Equal(longe, colonia.Gelmos[0].Celula);

        colonia.RemoverPosto(porta);
        Assert.Equal(porta.Tipo.Custo!.Values.Sum(), colonia.Itens.Sum(i => i.Quantidade));
    }

    [Fact]
    public void Porta_fica_pronta_com_tabuas_em_montes_de_tamanhos_diferentes()
    {
        var colonia = Criar(1);
        var porta = colonia.CriarPosto("base:porta_madeira", Em(10, 14))!;
        // 4 + 8 deixam espaço só para meia viagem: a porta não pode ficar esperando para sempre.
        colonia.CriarItem("base:tabua", Em(12, 8), 4);
        Passar(colonia, 15);
        colonia.CriarItem("base:tabua", Em(12, 8), 14);
        Passar(colonia, 60);
        Assert.True(porta.Pronto);
        Assert.Equal(2, colonia.Itens.Sum(i => i.Quantidade));
    }

    [Fact]
    public void Trancada_ninguem_passa_o_motivo_aparece_e_destrancar_resolve()
    {
        var colonia = Criar();
        Dividir(10);
        var porta = Montar(colonia, "base:porta_madeira", Em(10, Muro));
        colonia.Trancar(porta, true);

        var gelmo = colonia.Gelmos[0];
        colonia.OrdenarIr([gelmo], Em(10, 28));
        Passar(colonia, 20);
        Assert.True(gelmo.Celula.Z < Muro);
        Assert.Equal(Motivo.PortaTrancada, gelmo.Motivo);
        Assert.Empty(colonia.Escadas);

        colonia.Trancar(porta, false);
        Passar(colonia, 30);
        Assert.Equal(Em(10, 28), gelmo.Celula);
    }

    [Fact]
    public void Trancar_com_alguem_no_vao_ou_a_caminho_nao_prende_ninguem_na_porta()
    {
        var colonia = Criar();
        Dividir(10);
        var porta = Montar(colonia, "base:porta_madeira", Em(10, Muro));
        var gelmo = colonia.Gelmos[0];
        colonia.OrdenarIr([gelmo], Em(10, 28));
        for (var i = 0; i < 400 && gelmo.Celula != Em(10, Muro); i++) colonia.Tick();
        Assert.Equal(Em(10, Muro), gelmo.Celula);
        colonia.Trancar(porta, true);
        Passar(colonia, 1);
        Assert.NotEqual(Em(10, Muro), gelmo.Celula);
    }

    [Fact]
    public void Trancados_num_patio_pequeno_nao_montam_escada_para_fugir()
    {
        var colonia = Criar();
        for (var i = 6; i <= 14; i++)
        {
            Erguer(i, 2);
            if (i is not (10 or 11)) Erguer(i, 10);
            Erguer(6, i - 4);
            Erguer(14, i - 4);
        }
        var porta = Montar(colonia, "base:porta_madeira", Em(10, 10));
        Assert.All(colonia.Gelmos, g => Assert.InRange(g.Celula.Z, 3, 11));
        colonia.OrdenarIr(colonia.Gelmos, Em(9, 5));
        Passar(colonia, 10);
        colonia.Trancar(porta, true);
        var cavar = colonia.PedirCavar(Em(25, 25, Chao - 1))!;
        Passar(colonia, 40);
        Assert.Empty(colonia.Escadas);
        Assert.Equal(Motivo.PortaTrancada, cavar.Motivo);

        colonia.Trancar(porta, false);
        Passar(colonia, 60);
        Assert.Equal(EstadoTarefa.Concluida, cavar.Estado);
    }

    [Fact]
    public void O_muro_desenhado_por_cima_pula_o_vao_e_fecha_a_verga()
    {
        var colonia = Criar();
        Montar(colonia, "base:porta_madeira", Em(10, Muro));
        Assert.Null(colonia.PedirConstruir(Em(10, Muro)));
        Assert.Null(colonia.PedirConstruir(Em(10, Muro, Chao + 2)));
        for (var y = Chao; y < Chao + 4; y++)
        for (var x = 8; x <= 13; x++) colonia.PedirConstruir(Em(x, Muro, y));
        for (var i = 0; i < 6; i++) colonia.CriarItem("base:bloco_pedra", Em(4 + i * 2, 8), 4);
        Passar(colonia, 300);
        Assert.Empty(colonia.Tarefas);
        Assert.NotEqual(CatalogoBlocos.Ar, _mundo.Obter(10, Chao + 3, Muro));
        Assert.Equal(CatalogoBlocos.Ar, _mundo.Obter(10, Chao + 2, Muro));

        // Com um bloco no alto do vão, ela não cabe.
        _mundo.Definir(21, Chao + 1, 20, Base.Blocos.IndiceDe("base:pedra"));
        Assert.Null(colonia.CriarPosto("base:portao_reforcado", Em(20, 20)));
    }

    [Fact]
    public void Porta_ocupa_so_o_vao_mesmo_em_obra()
    {
        var colonia = Criar();
        var porta = colonia.CriarPosto("base:porta_ferragens", Em(10, Muro))!;
        Assert.Equal((2, 1), (porta.Largura, porta.Profundidade));
        Assert.NotNull(colonia.CriarPosto("base:bancada", Em(10, Muro - 2)));
        Assert.NotNull(colonia.CriarPosto("base:bancada", Em(10, Muro + 1)));
        Assert.NotNull(colonia.PedirConstruir(Em(9, Muro)));
        Assert.NotNull(colonia.PedirConstruir(Em(12, Muro)));
        Assert.All(Base.Tudo.Postos.Values.Where(p => p is { Porta: not null, Antigo: false }), p => Assert.Equal((2, 3), (p.Largura, p.Porta!.Altura)));
        Assert.Equal(["base:tabua"], Base.Tudo.Postos["base:porta_madeira"].Custo!.Keys);
    }
}
