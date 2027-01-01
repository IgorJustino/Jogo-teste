using Simulacao.Colonia;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Agressivo, defensivo, não atirar e mover atacando.</summary>
public class PosturaTestes
{
    private const int Chao = 8;

    private readonly Colonia.Colonia _colonia;
    private readonly Mundo _mundo = new(48, 32, 48);
    private readonly Gelmo _gelmo;

    public PosturaTestes()
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        _colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, []), Base.Tudo);
        _gelmo = _colonia.CriarGelmo("G", Em(10, 10));
        _colonia.OrdenarParar([_gelmo]);
    }

    private static Celula Em(int x, int z) => new(x, Chao, z);

    private Oco Inimigo(int x, int z)
    {
        var oco = _colonia.CriarInimigo("base:lasca", Em(x, z));
        Assert.NotNull(oco);
        return oco;
    }

    private bool Lutou(double segundos)
    {
        var lutou = false;
        for (var i = 0; i < segundos * 20; i++)
        {
            _colonia.Tick();
            lutou |= _gelmo.Inimigo is not null;
        }
        return lutou;
    }

    [Theory]
    [InlineData(Postura.Agressiva, true)]
    [InlineData(Postura.Defensiva, false)]
    [InlineData(Postura.SemAtirar, false)]
    public void So_o_agressivo_vai_atras_de_quem_esta_longe(Postura postura, bool vai)
    {
        _colonia.OrdenarPostura([_gelmo], postura);
        Inimigo(19, 10);

        Assert.Equal(vai, Lutou(0.5));
    }

    [Fact]
    public void Quem_defende_revida_de_perto_e_volta_para_o_lugar()
    {
        var soldado = _colonia.CriarSoldadoNaHora("guerreiro de bronze", Em(30, 30));
        var lugar = soldado.Celula;
        _colonia.OrdenarPostura([soldado], Postura.Defensiva);
        var oco = Inimigo(33, 30);

        for (var i = 0; i < 60 * 20; i++) _colonia.Tick();

        Assert.DoesNotContain(oco, _colonia.Ocos);
        Assert.Equal(lugar, soldado.Celula);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mover_atacando_luta_no_caminho_e_depois_segue(bool avancando)
    {
        var soldado = _colonia.CriarSoldadoNaHora("guerreiro de bronze", Em(5, 30));
        var oco = Inimigo(20, 31);
        // Sem a ordem de avançar, o soldado só vai até lá.
        if (avancando) _colonia.OrdenarAvancar([soldado], Em(35, 30));
        else _colonia.OrdenarIr([soldado], Em(35, 30));

        var lutou = false;
        for (var i = 0; i < 8 * 20 && !lutou; i++)
        {
            _colonia.Tick();
            lutou = soldado.Inimigo == oco;
        }
        Assert.Equal(avancando, lutou);
        if (!avancando) return;

        for (var i = 0; i < 90 * 20 && soldado.Celula != Em(35, 30); i++) _colonia.Tick();
        Assert.Equal(Em(35, 30), soldado.Celula);
    }

    [Fact]
    public void A_postura_vai_no_salvamento()
    {
        _colonia.OrdenarPostura([_gelmo], Postura.Defensiva);
        var dados = Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();

        var carregada = Partidas.Carregar(dados, Base.Tudo, ["base"]).Colonia;

        Assert.Equal(Postura.Defensiva, Assert.Single(carregada.Gelmos).Postura);
    }

    [Fact]
    public void Quem_avancava_continua_avancando_depois_de_carregar()
    {
        _colonia.OrdenarAvancar([_gelmo], Em(30, 10));
        var bytes = Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();
        var aberta = Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia;
        var lido = Assert.Single(aberta.Gelmos);
        Assert.NotNull(aberta.CriarInimigo("base:lasca", Em(19, 10)));

        var lutou = false;
        for (var i = 0; i < 40 && !lutou; i++)
        {
            aberta.Tick();
            lutou = lido.Inimigo is not null;
        }

        Assert.True(lutou);
    }
}
