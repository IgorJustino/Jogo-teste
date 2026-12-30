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
    private void Dividir(int vao, int largura = 1)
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
    [InlineData("base:porta_madeira", 1, false)]
    [InlineData("base:porta_ferragens", 1, false)]
    [InlineData("base:portao_reforcado", 2, false)]
    [InlineData("base:porta_ferragens", 1, true)]
    [InlineData("base:portao_reforcado", 2, true)]
    public void Cada_porta_e_montada_com_o_seu_custo_e_deixa_passar(string tipo, int largura, bool girado)
    {
        var colonia = Criar();
        if (girado)
        {
            for (var z = 0; z < 32; z++)
                if (z < 10 || z >= 10 + largura) Erguer(Muro, z);
        }
        else
        {
            Dividir(10, largura);
        }
        var porta = Montar(colonia, tipo, girado ? Em(Muro - 1, 10) : Em(10, Muro - 1), girado);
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
        var porta = Montar(colonia, "base:porta_madeira", Em(10, Muro - 1));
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
        var porta = Montar(colonia, "base:porta_madeira", Em(10, Muro - 1));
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
            if (i != 10) Erguer(i, 10);
            Erguer(6, i - 4);
            Erguer(14, i - 4);
        }
        var porta = Montar(colonia, "base:porta_madeira", Em(10, 9));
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
        Montar(colonia, "base:porta_madeira", Em(10, Muro - 1));
        Assert.Null(colonia.PedirConstruir(Em(10, Muro)));
        Assert.Null(colonia.PedirConstruir(Em(10, Muro, Chao + 1)));
        for (var y = Chao; y < Chao + 3; y++)
        for (var x = 9; x <= 11; x++) colonia.PedirConstruir(Em(x, Muro, y));
        for (var i = 0; i < 3; i++) colonia.CriarItem("base:bloco_pedra", Em(4 + i * 2, 8), 4);
        Passar(colonia, 200);
        Assert.Empty(colonia.Tarefas);
        Assert.NotEqual(CatalogoBlocos.Ar, _mundo.Obter(10, Chao + 2, Muro));
        Assert.Equal(CatalogoBlocos.Ar, _mundo.Obter(10, Chao + 1, Muro));

        // Sem altura para o portão embaixo de uma verga de 2.
        Assert.Null(colonia.CriarPosto("base:portao_reforcado", Em(10, Muro - 1)));
    }

    [Fact]
    public void Porta_pronta_libera_os_lados_para_outro_posto()
    {
        var colonia = Criar();
        Dividir(10);
        var porta = Montar(colonia, "base:porta_ferragens", Em(10, Muro - 1));
        var bancada = colonia.CriarPosto("base:bancada", Em(10, Muro - 2))!;
        Assert.NotNull(bancada);
        colonia.RemoverPosto(porta);
        // A bancada continua dona do lugar que um dia foi canteiro da porta.
        Assert.Null(colonia.CriarPosto("base:bancada", Em(10, Muro - 1)));
        Assert.Contains(bancada, colonia.Postos);
    }
}
