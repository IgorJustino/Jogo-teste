using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>As ordens dadas direto ao Gelmo.</summary>
public class OrdensTestes
{
    private const int Chao = 8;
    private const string Tora = "base:lenha";

    private readonly Colonia.Colonia _colonia;
    private readonly Gelmo _gelmo;

    public OrdensTestes()
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        _colonia = new Colonia.Colonia(new Navegacao(mundo, 0, []), Base.Tudo) { ConstrucaoInstantanea = true };
        _gelmo = _colonia.CriarGelmo("G", Em(10, 5));
    }

    private static Celula Em(int x, int z) => new(x, Chao, z);

    private void Passar(double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) _colonia.Tick();
    }

    private Posto ArmazemComToras()
    {
        var armazem = _colonia.CriarPosto("base:deposito", Em(14, 14))!;
        _colonia.CriarItem(Tora, Em(6, 12), 2);
        Passar(40);
        Assert.Equal(Tora, _colonia.ItemEm(armazem.Canto)!.Tipo);
        return armazem;
    }

    [Fact]
    public void O_que_pegou_por_ordem_fica_na_mao_ate_outra_ordem()
    {
        var armazem = ArmazemComToras();
        _colonia.OrdenarPegar(_gelmo, _colonia.ItemEm(armazem.Canto)!);
        Passar(30);
        Assert.Equal(Tora, _gelmo.Item?.Tipo);
        Assert.Null(_colonia.ItemEm(armazem.Canto));

        _colonia.OrdenarTrabalhar([_gelmo]);
        Passar(30);
        Assert.Null(_gelmo.Item);
        Assert.Equal(2, _colonia.ItemEm(armazem.Canto)!.Quantidade);
    }

    [Fact]
    public void Soltar_deixa_o_item_no_chao_onde_ele_esta()
    {
        var armazem = ArmazemComToras();
        _colonia.OrdenarPegar(_gelmo, _colonia.ItemEm(armazem.Canto)!);
        Passar(30);
        var onde = _gelmo.Celula;
        _colonia.OrdenarSoltar([_gelmo]);
        Passar(1);
        Assert.Null(_gelmo.Item);
        Assert.Contains(_colonia.Itens, i => i.Tipo == Tora && Navegacao.Distancia(i.Celula, onde) < 3);
    }

    [Fact]
    public void Parado_nao_pega_servico_e_continua_parado_na_partida_salva()
    {
        _colonia.ConstrucaoInstantanea = false;
        _colonia.OrdenarParar([_gelmo]);
        var cavar = _colonia.PedirCavar(new Celula(20, Chao - 1, 20))!;
        var onde = _gelmo.Celula;
        Passar(20);
        Assert.Equal(onde, _gelmo.Celula);
        Assert.Null(cavar.Dono);
        Assert.Equal(Motivo.ParadoPorOrdem, _gelmo.Motivo);

        var bytes = Salvamento.Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();
        var aberta = Salvamento.Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia;
        Assert.True(aberta.Gelmos[0].Parado);

        _colonia.OrdenarTrabalhar([_gelmo]);
        Passar(30);
        Assert.Empty(_colonia.Tarefas);
    }

    [Fact]
    public void Uma_ordem_de_ir_tira_do_parado()
    {
        _colonia.OrdenarParar([_gelmo]);
        _colonia.OrdenarIr([_gelmo], Em(20, 20));
        Passar(20);
        Assert.False(_gelmo.Parado);
    }

    [Fact]
    public void Sem_inimigo_a_vista_atacar_avisa()
    {
        Assert.False(_colonia.OrdenarAtacarPerto([_gelmo]));
        var oco = _colonia.CriarInimigo("base:vulto", Em(16, 5))!;
        Assert.True(_colonia.OrdenarAtacarPerto([_gelmo]));
        Assert.Same(oco, _gelmo.Inimigo);
    }
}
