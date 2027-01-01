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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Com_o_item_na_mao_entrega_o_que_falta_na_obra_e_fica_com_o_resto(bool noMeioDeOutroServico)
    {
        _colonia.ConstrucaoInstantanea = false;
        var obra = _colonia.CriarPosto("base:deposito", Em(20, 20))!;
        var (material, falta) = obra.Receita.Entra.Single();
        // Parado, para pegar só quando mandado e não ir sozinho abastecer a obra.
        _colonia.OrdenarParar([_gelmo]);
        var monte = _colonia.CriarItem(material, Em(8, 5), falta);
        _colonia.OrdenarPegar(_gelmo, monte);
        for (var i = 0; i < 400 && _gelmo.Item is null; i++) _colonia.Tick();
        Assert.NotNull(_gelmo.Item);
        // Com mais do que a obra pede, o que sobra não fica lá.
        _gelmo.Item!.GetType().GetProperty("Quantidade")!.SetValue(_gelmo.Item, falta + 1);
        if (noMeioDeOutroServico) _colonia.OrdenarParar([_gelmo]);

        Assert.True(_colonia.OrdenarEntregar(_gelmo, obra));
        for (var i = 0; i < 600 && _colonia.ItemEm(obra.Entradas[0]) is null; i++) _colonia.Tick();

        Assert.Equal(falta, _colonia.ItemEm(obra.Entradas[0])!.Quantidade);
        Assert.Equal(1, _gelmo.Item?.Quantidade);
        Assert.False(_colonia.OrdenarEntregar(_gelmo, obra));
    }

    [Fact]
    public void Quem_tem_o_bloco_na_mao_vai_fazer_a_obra_apontada()
    {
        _colonia.ConstrucaoInstantanea = false;
        _colonia.OrdenarParar([_gelmo]);
        _colonia.OrdenarPegar(_gelmo, _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(8, 5), 1));
        Passar(10);
        var perto = _colonia.PedirConstruir(Em(12, 8))!;
        var longe = _colonia.PedirConstruir(Em(24, 24))!;

        Assert.True(_colonia.OrdenarFazer(_gelmo, longe));
        Passar(30);

        Assert.DoesNotContain(longe, _colonia.Tarefas);
        Assert.Contains(perto, _colonia.Tarefas);
    }

    [Fact]
    public void Designar_os_escolhidos_leva_cada_um_para_o_setor()
    {
        _colonia.OrdenarParar([_gelmo]);
        _colonia.ConstrucaoInstantanea = false;
        _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(8, 5), 1);
        var tarefa = _colonia.PedirConstruir(Em(20, 20))!;
        _colonia.Tick();

        Assert.Equal(1, _colonia.Designar([_gelmo], tarefa.Setor!));

        Assert.Same(tarefa.Setor, _gelmo.Setor);
        Assert.Same(tarefa, _gelmo.Tarefa);
    }

    [Fact]
    public void Apontar_o_chao_debaixo_de_um_toco_manda_arrancar_o_toco()
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo, 0, []), Base.Tudo, [new Planta("base:toco", 20.5f, Chao, 20.5f, 0f, 1f)]);
        var chao = new Celula(20, Chao - 1, 20);

        Assert.True(colonia.AlternarCavar(chao));

        var tarefa = Assert.Single(colonia.Tarefas);
        Assert.Equal((TipoTarefa.Coletar, true), (tarefa.Tipo, tarefa.Demolir));
        Assert.False(colonia.AlternarCavar(chao));
        Assert.Empty(colonia.Tarefas);
    }

    [Fact]
    public void Na_derrubada_com_alguem_designado_os_outros_nao_entram()
    {
        var setor = _colonia.CriarSetor(TipoSetor.Derrubada);
        Assert.False(_colonia.SoDosDesignados(setor));
        _colonia.CriarGelmo("H", Em(11, 5));
        Assert.True(_colonia.Designar(setor));
        Assert.True(_colonia.SoDosDesignados(setor));
        Assert.Single(_colonia.Gelmos, g => g.Setor == setor);
        Assert.True(_colonia.Dispensar(setor));
        Assert.False(_colonia.SoDosDesignados(setor));
        // Em obra, designar continua sem fechar a porta para os outros.
        var obras = _colonia.CriarSetor(TipoSetor.Obras);
        _colonia.Designar(obras);
        Assert.False(_colonia.SoDosDesignados(obras));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_meio_de_um_servico_ir_ou_parar_nao_faz_largar_a_carga(bool parar)
    {
        _colonia.ConstrucaoInstantanea = false;
        _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(8, 5), 1);
        _colonia.PedirConstruir(Em(22, 5));
        for (var i = 0; i < 400 && _gelmo.Item is null; i++) _colonia.Tick();
        var carga = _gelmo.Item;
        Assert.NotNull(carga);

        if (parar) _colonia.OrdenarParar([_gelmo]);
        else _colonia.OrdenarIr([_gelmo], Em(10, 20));
        if (parar)
        {
            Passar(30);
            Assert.Same(carga, _gelmo.Item);
            // A obra continua marcada, esperando outro bloco.
            Assert.Single(_colonia.Tarefas, t => t.Tipo == TipoTarefa.Construir);
            return;
        }
        for (var i = 0; i < 600 && _gelmo.Celula != Em(10, 20); i++) _colonia.Tick();
        // Chegando, espera com a carga por outra ordem, e depois volta à obra com o mesmo bloco.
        Passar(Colonia.Colonia.EsperaPorOrdem - 1);
        Assert.Same(carga, _gelmo.Item);
        Assert.Equal(Em(10, 20), _gelmo.Celula);
        Passar(40);
        Assert.Null(_gelmo.Item);
        Assert.Empty(_colonia.Tarefas);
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
    public void Soltar_num_ponto_leva_o_item_ate_la()
    {
        var armazem = ArmazemComToras();
        _colonia.OrdenarPegar(_gelmo, _colonia.ItemEm(armazem.Canto)!);
        Passar(30);
        _colonia.OrdenarSoltar([_gelmo], Em(24, 24));
        for (var i = 0; i < 600 && _gelmo.Item is not null; i++) _colonia.Tick();
        Assert.Null(_gelmo.Item);
        // Depois disso o armazém pode vir buscar: o que vale é onde foi deixado.
        Assert.Equal(Tora, _colonia.ItemEm(Em(24, 24))?.Tipo);
    }

    [Fact]
    public void Entrar_na_tarefa_poe_no_setor_e_repetir_tira()
    {
        _colonia.OrdenarParar([_gelmo]);
        var setor = _colonia.CriarSetor(TipoSetor.Escavacao);
        Assert.Equal((1, true), _colonia.AlternarNoSetor([_gelmo], setor));
        Assert.Same(setor, _gelmo.Setor);
        Assert.False(_gelmo.Parado);
        Assert.Equal((1, false), _colonia.AlternarNoSetor([_gelmo], setor));
        Assert.Null(_gelmo.Setor);
    }

    [Fact]
    public void O_que_cava_vai_para_a_bolsa_e_so_depois_ele_leva()
    {
        _colonia.ConstrucaoInstantanea = false;
        var pedra = Base.Blocos.IndiceDe("base:pedra");
        var blocos = new[] { Em(20, 20), Em(21, 20), Em(22, 20) };
        foreach (var c in blocos) _colonia.Mundo.Definir(c.X, c.Y, c.Z, pedra);
        var tarefas = blocos.Select(c => _colonia.PedirCavar(c)!).ToList();

        for (var i = 0; i < 60 * 20 && tarefas.Count(t => t.Estado == EstadoTarefa.Concluida) < 2; i++) _colonia.Tick();

        // Dois blocos cavados e nada no chão: está tudo com ele.
        Assert.Equal(Colonia.Colonia.Cascalho, _gelmo.Item?.Tipo);
        Assert.True(_gelmo.Item!.Quantidade > 1);
        Assert.DoesNotContain(_colonia.Itens, i => i.Tipo == Colonia.Colonia.Cascalho && i.Carregador is null);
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
