using Simulacao.Colonia;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Vigas: atravessam o vão entre dois apoios.</summary>
public class VigaTestes
{
    private const int Chao = 8;
    private const int Teto = Chao + 1;

    // Duas paredes de 2 de altura, em x = 10 e x = 17: vão de 6 entre elas, de z = 10 a 14.
    private readonly Colonia.Colonia _colonia;
    private readonly Mundo _mundo = new(32, 32, 32);

    public VigaTestes()
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        for (var z = 10; z <= 14; z++)
        {
            _mundo.PreencherColuna(10, z, Chao, Chao + 2, Base.Blocos.IndiceDe("base:pedra"));
            _mundo.PreencherColuna(17, z, Chao, Chao + 2, Base.Blocos.IndiceDe("base:pedra"));
        }
        _colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, []), Base.Tudo);
    }

    private static Celula Em(int x, int z, int y = Teto) => new(x, y, z);

    private PlanoDePecas Plano(string familia, int z, int ateZ) => _colonia.PlanejarVigas(familia, Em(11, z), Em(11, ateZ), (1, 0));

    private void Passar(double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) _colonia.Tick();
    }

    private Peca Por(string familia = "base:viga", int z = 12)
    {
        var viga = Assert.Single(Plano(familia, z, z).Pecas);
        _mundo.Colocar(viga);
        return viga;
    }

    [Fact]
    public void Arrastar_ao_longo_da_parede_faz_uma_viga_para_cada_vao()
    {
        _mundo.Definir(14, Teto, 13, Base.Blocos.IndiceDe("base:pedra"));
        var plano = Plano("base:viga", 10, 14);

        Assert.Equal(Motivo.Nenhum, plano.Motivo);
        // A de z = 13 bate num bloco solto no meio do caminho, que não é apoio.
        Assert.Equal([6, 6, 6, 6], plano.Pecas.Select(p => p.Celulas.Count));
        Assert.Equal(3, Assert.Single(plano.Recusadas!).Celulas.Count);
        Assert.All(plano.Pecas, p => Assert.Equal(3, p.Forma.Custo));
    }

    [Fact]
    public void Sem_sentido_apontado_ela_procura_a_parede_de_tras()
    {
        var plano = _colonia.PlanejarVigas("base:viga", Em(16, 12), Em(16, 12), null);

        Assert.Equal((-1, 0), Assert.Single(plano.Pecas).Eixo);
    }

    [Fact]
    public void Vao_maior_que_10_ou_sem_parede_do_outro_lado_e_recusado()
    {
        Assert.Equal(Motivo.VaoGrande, _colonia.PlanejarVigas("base:viga", Em(11, 12), Em(11, 12), (0, 1)).Motivo);
        _mundo.Definir(17, Teto, 12, 0);
        _mundo.Definir(17, Chao, 12, 0);

        var plano = Plano("base:viga", 12, 12);

        Assert.NotEqual(Motivo.Nenhum, plano.Motivo);
        Assert.Empty(plano.Pecas);
        Assert.Equal(plano.Motivo, _colonia.Pedir(plano));
        Assert.Empty(_colonia.Tarefas);
    }

    [Fact]
    public void Com_a_viga_o_vao_fica_de_pe_e_o_piso_ainda_avanca_3()
    {
        Por();
        var estabilidade = new Estabilidade(_mundo);
        var pedra = Base.Blocos.IndiceDe("base:pedra");

        for (var x = 11; x <= 16; x++) Assert.Equal(0, estabilidade.Distancia(x, Teto, 12));
        Assert.Equal(0, estabilidade.DistanciaSe(13, Teto + 1, 12));
        for (var z = 13; z <= 15; z++)
        {
            Assert.Equal(z - 12, estabilidade.DistanciaSe(13, Teto, z));
            _mundo.Definir(13, Teto, z, pedra);
        }
        Assert.Equal(Estabilidade.SemApoio, estabilidade.DistanciaSe(13, Teto, 16));
        Assert.Empty(estabilidade.Soltos);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(17)]
    public void Perder_uma_das_paredes_derruba_a_viga_e_o_que_ela_segurava(int parede)
    {
        var viga = Por();
        var pedra = Base.Blocos.IndiceDe("base:pedra");
        _mundo.Definir(13, Teto + 1, 12, pedra);
        Passar(1);
        Assert.Same(viga, _mundo.PecaEm(Em(14, 12)));

        _mundo.Definir(parede, Chao, 12, 0);
        Passar(5);

        for (var x = 11; x <= 16; x++) Assert.Equal(0, _mundo.Obter(x, Teto, 12));
        Assert.Equal(0, _mundo.Obter(13, Teto + 1, 12));
    }

    [Theory]
    [InlineData("base:viga", "base:bloco_pedra")]
    [InlineData("base:viga_madeira", "base:tabua")]
    public void Gelmos_levam_o_material_e_a_viga_aparece_inteira(string familia, string item)
    {
        _colonia.CriarGelmo("G", Em(13, 16, Chao));
        _colonia.CriarItem(item, Em(13, 18, Chao), 8);
        var plano = Plano(familia, 12, 12);
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(plano));

        Passar(120);

        Assert.Equal($"{familia}_6", _mundo.PecaEm(Em(14, 12))?.Forma.Id);
        // Seis de vão gastam três.
        Assert.Equal(5, _colonia.Itens.Where(i => i.Tipo == item).Sum(i => i.Quantidade));
    }

    [Fact]
    public void Toda_forma_se_desenha_sozinha()
    {
        foreach (var forma in Base.Tudo.Formas.Todas.Values)
        {
            var malha = new MalhaPedaco();
            malha.MontarSozinha(Base.Blocos, forma, Base.Blocos.IndiceDe(forma.Material ?? "base:pedra_talhada"));
            Assert.NotEmpty(malha.Vertices);
        }
    }

    [Fact]
    public void A_viga_salva_volta_de_pe()
    {
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:viga_6", "base:madeira_talhada", Em(11, 12), 3));
        var dados = Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();

        var carregada = Partidas.Carregar(dados, Base.Tudo, ["base"]).Colonia;
        for (var i = 0; i < 100; i++) carregada.Tick();

        Assert.Equal("base:viga_6", carregada.Mundo.PecaEm(Em(14, 12))?.Forma.Id);
        Assert.Empty(carregada.Quedas);
    }
}
