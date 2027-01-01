using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Deixar uma área toda na mesma altura.</summary>
public class AplainarTestes
{
    private const int Chao = 8;

    private readonly Colonia.Colonia _colonia;
    private readonly Mundo _mundo = new(32, 32, 32);

    public AplainarTestes()
    {
        var terra = Base.Blocos.IndiceDe("base:terra");
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, terra);
        // Um calombo de dois blocos e um buraco de um.
        _mundo.PreencherColuna(14, 14, Chao, Chao + 2, terra);
        _mundo.PreencherColuna(15, 14, Chao, Chao + 1, terra);
        _mundo.Definir(17, Chao - 1, 14, 0);
        _colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, []), Base.Tudo);
        for (var i = 0; i < 2; i++) _colonia.CriarGelmo("G" + i, new Celula(10 + i, Chao, 14));
        _colonia.CriarItem("base:bloco_pedra", new Celula(11, Chao, 17), 4);
    }

    private PlanoDeAplainar Plano() => _colonia.PlanejarAplainar(new Celula(12, Chao, 12), new Celula(18, Chao, 16));

    [Fact]
    public void O_plano_separa_o_que_sai_do_que_entra()
    {
        var plano = Plano();

        Assert.Equal(3, plano.Cortar.Count);
        Assert.Equal(new Celula(17, Chao - 1, 14), Assert.Single(plano.Encher));
        Assert.Equal((3, 1), _colonia.PedirAplainar(plano));
    }

    [Fact]
    public void Os_gelmos_deixam_a_area_toda_na_altura_escolhida()
    {
        _colonia.PedirAplainar(Plano());

        for (var i = 0; i < 180 * 20; i++) _colonia.Tick();

        for (var z = 12; z <= 16; z++)
        for (var x = 12; x <= 18; x++)
            Assert.Equal(Chao, _mundo.AlturaDoChao(x, z));
        Assert.True(Plano().Vazio);
    }

    [Fact]
    public void Muro_construido_nao_e_cortado()
    {
        _mundo.Definir(13, Chao, 13, Base.Blocos.IndiceDe("base:pedra_talhada"));

        Assert.DoesNotContain(new Celula(13, Chao, 13), Plano().Cortar);
    }
}
