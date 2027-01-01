using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class PecaTestes
{
    private const string Talhada = "base:pedra_talhada";
    private readonly Mundo _mundo = new(32, 32, 32);
    private readonly Colonia.Colonia _colonia;

    // Comprida, em L e alta, só para testar: nenhuma forma do jogo tem espelho ainda.
    private static readonly Catalogos ComL = CriarComL();

    private static Catalogos CriarComL()
    {
        var catalogos = Catalogos.Carregar(Path.Combine(AppContext.BaseDirectory, "mods"), "base");
        catalogos.Formas.CarregarJson("base", """
            [{ "id": "base:teste_l", "nome": "L", "celulas": [[0,0,0],[0,0,1],[1,0,1],[0,1,0]], "custo": 4, "cheias": ["baixo"], "rotaciona": true, "espelha": true },
             { "id": "base:teste_caro", "nome": "Caro", "celulas": [[0,0,0],[0,0,1]], "custo": 2, "cheias": ["cima", "baixo", "norte", "sul", "leste", "oeste"], "rotaciona": true }]
            """);
        return catalogos;
    }

    public PecaTestes()
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, 8, Base.Blocos.IndiceDe("base:pedra"));
        _colonia = new Colonia.Colonia(new Navegacao(_mundo), ComL);
    }

    private static Celula Em(int x, int z, int y = 8) => new(x, y, z);
    private static Peca Nova(string forma, Celula ancora, int rot = 0, bool espelho = false) =>
        new(1, ComL.Formas[forma], ComL.Blocos.IndiceDe(Talhada), ancora, rot, espelho);

    private void Ate(Func<bool> condicao, int segundos = 60)
    {
        for (var i = 0; i < segundos * 20 && !condicao(); i++) _colonia.Tick();
        Assert.True(condicao());
    }

    private int Blocos() => _colonia.Itens.Where(i => i.Tipo == Colonia.Colonia.BlocoDePedra).Sum(i => i.Quantidade);

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(1, -1, 0)]
    [InlineData(2, 0, -1)]
    [InlineData(3, 1, 0)]
    public void Duplo_gira_no_sentido_horario(int rot, int x, int z) =>
        Assert.Equal([Em(10, 10), Em(10 + x, 10 + z)], Nova("base:duplo", Em(10, 10), rot).Celulas);

    [Theory]
    [InlineData(0, false, 1, 1)]
    [InlineData(1, false, -1, 1)]
    [InlineData(2, false, -1, -1)]
    [InlineData(3, false, 1, -1)]
    [InlineData(0, true, -1, 1)]
    [InlineData(1, true, -1, -1)]
    [InlineData(2, true, 1, -1)]
    [InlineData(3, true, 1, 1)]
    public void Espelho_troca_o_lado_e_a_altura_nao_muda(int rot, bool espelho, int x, int z)
    {
        Assert.Equal(new Celula(x, 0, z), Peca.Girar(new Celula(1, 0, 1), rot, espelho));
        Assert.Equal(new Celula(0, 1, 0), Peca.Girar(new Celula(0, 1, 0), rot, espelho));
    }

    [Fact]
    public void Rotacao_espelho_e_material_impossiveis_sao_recusados()
    {
        Assert.Throws<ArgumentException>(() => Nova("base:inteiro", Em(5, 5), 1));
        Assert.Throws<ArgumentException>(() => Nova("base:duplo", Em(5, 5), 4));
        Assert.Throws<ArgumentException>(() => Nova("base:duplo", Em(5, 5), 0, true));
        Assert.Throws<ArgumentException>(() => new Peca(1, ComL.Formas["base:duplo"], CatalogoBlocos.Ar, Em(5, 5)));
    }

    [Fact]
    public void Peca_entra_e_sai_inteira()
    {
        var peca = Nova("base:teste_l", Em(10, 10));
        var avisos = 0;
        _mundo.BlocoMudou += (_, _, _) => avisos++;
        _mundo.Colocar(peca);
        Assert.Equal(4, avisos);
        Assert.All(peca.Celulas, c => Assert.Same(peca, _mundo.PecaEm(c)));
        Assert.Same(peca, Assert.Single(_mundo.Pecas));
        Assert.Throws<InvalidOperationException>(() => _mundo.Definir(10, 8, 11, CatalogoBlocos.Ar));
        Assert.Throws<InvalidOperationException>(() => _mundo.Colocar(Nova("base:duplo", Em(10, 9))));

        _mundo.Tirar(peca);
        Assert.Empty(_mundo.Pecas);
        Assert.All(peca.Celulas, c => Assert.Equal(CatalogoBlocos.Ar, _mundo.Obter(c.X, c.Y, c.Z)));
        Assert.Throws<InvalidOperationException>(() => _mundo.Tirar(peca));
    }

    [Theory]
    [InlineData(5, 31, 0)]
    [InlineData(5, 0, 2)]
    [InlineData(0, 5, 1)]
    [InlineData(31, 5, 3)]
    public void Duplo_que_sai_do_mapa_e_recusado_com_motivo(int x, int z, int rot)
    {
        var motivo = _colonia.ColocarPeca("base:duplo", Talhada, Em(x, z), rot);
        Assert.Equal("não cabe aqui", motivo.Texto());
        Assert.Empty(_mundo.Pecas);
        Assert.Equal(CatalogoBlocos.Ar, _mundo.Obter(x, 8, z));
    }

    [Fact]
    public void Lugar_meio_ocupado_e_recusado_e_o_cubo_nao_vira_peca()
    {
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:inteiro", Talhada, Em(10, 11)));
        Assert.Null(_mundo.PecaEm(Em(10, 11)));
        Assert.Equal(Motivo.NaoCabe, _colonia.ColocarPeca("base:duplo", Talhada, Em(10, 10)));
        Assert.Equal(CatalogoBlocos.Ar, _mundo.Obter(10, 8, 10));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Cavar_qualquer_parte_tira_a_peca_e_devolve_o_custo(int parte)
    {
        _colonia.ColocarPeca("base:duplo", Talhada, Em(12, 12));
        _colonia.CriarGelmo("A", Em(9, 9));
        Assert.NotNull(_colonia.PedirCavar(Em(12, 12 + parte)));
        Assert.Null(_colonia.PedirCavar(Em(12, 13 - parte)));
        Ate(() => _colonia.Tarefas.Count == 0);
        Assert.Empty(_mundo.Pecas);
        Assert.Equal((CatalogoBlocos.Ar, CatalogoBlocos.Ar), (_mundo.Obter(12, 8, 12), _mundo.Obter(12, 8, 13)));
        Assert.Equal(1, Blocos());
    }

    [Fact]
    public void Tira_a_peca_pela_ponta_livre_quando_a_marcada_esta_cercada()
    {
        _colonia.ColocarPeca("base:duplo", Talhada, Em(12, 12));
        foreach (var (x, z) in new[] { (11, 11), (12, 11), (13, 11), (11, 12), (13, 12), (11, 13), (13, 13) })
        for (var y = 8; y < 12; y++) _mundo.Definir(x, y, z, Base.Blocos.IndiceDe("base:pedra"));
        _colonia.CriarGelmo("A", Em(12, 16));
        _colonia.PedirCavar(Em(12, 12));
        Ate(() => _colonia.Tarefas.Count == 0);
        Assert.Empty(_mundo.Pecas);
        Assert.Empty(_colonia.Escadas);
    }

    [Fact]
    public void Bloco_embaixo_espera_a_peca_marcada_em_cima()
    {
        _colonia.ColocarPeca("base:duplo", Talhada, Em(12, 12));
        var embaixo = _colonia.PedirCavar(Em(12, 13, 7))!;
        _colonia.PedirCavar(Em(12, 12));
        _colonia.CriarGelmo("A", Em(9, 9));
        // Quem está à toa olha o quadro a cada 4 ticks.
        for (var i = 0; i < 4; i++) _colonia.Tick();
        Assert.Equal(Motivo.AguardaCamada, embaixo.Motivo);
        Ate(() => _colonia.Tarefas.Count == 0);
        Assert.Equal(1, Blocos());
    }

    [Fact]
    public void Peca_sem_apoio_cai_sem_deixar_pedaco_e_devolve_o_custo()
    {
        _colonia.ColocarPeca("base:duplo", Talhada, Em(12, 12, 12));
        _colonia.Tick();
        Assert.Empty(_mundo.Pecas);
        Assert.Equal(2, _colonia.Quedas.Count);
        Ate(() => _colonia.Quedas.Count == 0);
        // As duas metades são uma pedra só.
        Assert.Equal(1, Blocos());
    }

    [Fact]
    public void Salvar_e_carregar_guarda_a_peca_girada_e_espelhada_por_texto()
    {
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:teste_l", Talhada, Em(10, 10), 3, true));
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:duplo", Talhada, Em(20, 20), 1));
        var bytes = Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();
        var volta = Partidas.Carregar(bytes, ComL, ["base"]).Colonia;

        static string Descrever(Peca p) => $"{p.Id} {p.Forma.Id} {p.Material} {p.Ancora} {p.Rot} {p.Espelho} {string.Join(' ', p.Celulas)}";
        Assert.Equal(_mundo.Pecas.Select(Descrever).Order(), volta.Mundo.Pecas.Select(Descrever).Order());
        Assert.Equal(bytes, Partidas.Capturar(volta, DateTimeOffset.UnixEpoch, ["base"]).Gravar());

        // Sem a forma no jogo, o erro diz qual falta.
        Assert.Contains("base:teste_l", Assert.Throws<FormatException>(() => Partidas.Carregar(bytes, Base.Tudo, ["base"])).Message);
    }

    // ---- Escada de pedra ----

    private static Celula Ao(Celula c, (int X, int Z) lado, int passos, int sobe = 0) => new(c.X + lado.X * passos, c.Y + sobe, c.Z + lado.Z * passos);

    /// <summary>Três peças em fila, com pilares embaixo, até um piso 3 blocos acima. Devolve para que lado sobe.</summary>
    private (int X, int Z) EscadaDeTres(Celula pe, int rot)
    {
        var d = Peca.Girar(new Celula(0, 0, 1), rot, false);
        var sobe = (d.X, d.Z);
        for (var i = 0; i < 4; i++)
        {
            var c = Ao(pe, sobe, i);
            for (var y = 0; y < Math.Min(i, 3); y++) _mundo.Definir(c.X, c.Y + y, c.Z, Base.Blocos.IndiceDe(Talhada));
            if (i < 3) Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:escada", Talhada, c with { Y = c.Y + i }, rot));
        }
        return sobe;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Gelmo_sobe_e_desce_tres_de_altura_pela_escada(int rot)
    {
        var pe = Em(16, 16);
        var sobe = EscadaDeTres(pe, rot);
        var (embaixo, emCima) = (Ao(pe, sobe, -4), Ao(pe, sobe, 3, 3));
        var gelmo = _colonia.CriarGelmo("A", embaixo);
        var pisou = new HashSet<Celula>();
        foreach (var destino in new[] { emCima, embaixo })
        {
            pisou.Clear();
            _colonia.OrdenarIr([gelmo], destino);
            Ate(() => { pisou.Add(gelmo.Celula); return gelmo.Celula == destino; });
            for (var i = 0; i < 3; i++) Assert.Contains(Ao(pe, sobe, i, i + 1), pisou);
        }
        // Não precisou de escada provisória.
        Assert.Empty(_colonia.Escadas);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Na_escada_se_entra_pela_frente_ou_por_tras_e_nunca_de_lado(int rot)
    {
        _colonia.ColocarPeca("base:escada", Talhada, Em(16, 16), rot);
        var nav = new Navegacao(_mundo);
        var d = Peca.Girar(new Celula(0, 0, 1), rot, false);
        var (sobe, lado) = ((d.X, d.Z), (d.Z, d.X));
        var topo = Em(16, 16, 9);
        void Passa(Celula a, Celula b, bool sim)
        {
            Assert.Equal(sim, nav.PodePassar(a, b));
            Assert.Equal(sim, nav.PodePassar(b, a));
        }

        Passa(Ao(topo, sobe, -1, -1), topo, true);
        Passa(Ao(topo, sobe, 1, -1), topo, true);
        Passa(Ao(topo, lado, 1, -1), topo, false);
        Passa(Ao(topo, lado, -1, -1), topo, false);

        // Um muro da mesma altura: por trás é plano; na frente e ao lado, os degraus ficam mais baixos.
        foreach (var c in new[] { Ao(topo, sobe, 1), Ao(topo, sobe, -1), Ao(topo, lado, 1) }) _mundo.Definir(c.X, 8, c.Z, Base.Blocos.IndiceDe(Talhada));
        Passa(Ao(topo, sobe, 1), topo, true);
        Passa(Ao(topo, sobe, -1), topo, false);
        Passa(Ao(topo, lado, 1), topo, false);
        // Nem cortando a quina.
        Passa(Ao(Ao(topo, lado, 1), sobe, 1), topo, false);
    }

    [Fact]
    public void Duas_iguais_lado_a_lado_formam_uma_escada_larga()
    {
        _colonia.ColocarPeca("base:escada", Talhada, Em(16, 16));
        _colonia.ColocarPeca("base:escada", Talhada, Em(17, 16));
        _colonia.ColocarPeca("base:escada", Talhada, Em(18, 16), 2);
        var nav = new Navegacao(_mundo);
        Assert.True(nav.PodePassar(Em(16, 16, 9), Em(17, 16, 9)));
        Assert.False(nav.PodePassar(Em(17, 16, 9), Em(18, 16, 9)));
    }

    [Fact]
    public void Nos_degraus_nao_cabe_item_nem_posto()
    {
        _colonia.ColocarPeca("base:escada", Talhada, Em(16, 16));
        var item = _colonia.CriarItem("base:lenha", Em(16, 16, 9));
        Assert.NotEqual(Em(16, 16, 9), item.Celula);
        for (var x = 15; x < 18; x++) for (var z = 15; z < 18; z++) if ((x, z) != (16, 16)) _mundo.Definir(x, 8, z, Base.Blocos.IndiceDe(Talhada));
        Assert.Null(_colonia.CriarPosto("base:estrado", Em(16, 16, 9)));
    }

    [Fact]
    public void Escada_carregada_do_salvamento_continua_valendo_e_tirada_deixa_de_valer()
    {
        EscadaDeTres(Em(16, 16), 1);
        var volta = Partidas.Carregar(Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar(), ComL, ["base"]).Colonia;
        var nav = new Navegacao(volta.Mundo);
        Assert.False(nav.PodePassar(Em(16, 15), Em(16, 16, 9)));
        Assert.True(nav.PodePassar(Em(17, 16), Em(16, 16, 9)));
        foreach (var peca in volta.Mundo.Pecas.ToList()) volta.Mundo.Tirar(peca);
        Assert.Null(volta.Mundo.SubidaSob(Em(16, 16, 9)));
    }

    // ---- Construir peças ----

    private void Pedir(string forma, Celula inicio, Celula fim, int rot = 0) =>
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(_colonia.Planejar(forma, inicio, fim, rot)));

    [Fact]
    public void Uma_pedra_faz_um_duplo_inteiro()
    {
        _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(8, 8), 1);
        _colonia.CriarGelmo("A", Em(9, 9));
        Pedir("base:duplo", Em(14, 14), Em(14, 14), 3);
        Ate(() => _colonia.Tarefas.Count == 0);
        Assert.Equal([Em(14, 14), Em(15, 14)], Assert.Single(_mundo.Pecas).Celulas);
        Assert.Equal(0, Blocos());
    }

    [Fact]
    public void Peca_de_custo_2_espera_os_dois_blocos_e_aparece_inteira()
    {
        _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(8, 8), 1);
        _colonia.CriarGelmo("A", Em(9, 9));
        Pedir("base:teste_caro", Em(14, 14), Em(14, 14), 3);
        var tarefa = Assert.Single(_colonia.Tarefas);
        Ate(() => tarefa.Entregues == 1);
        for (var i = 0; i < 100; i++) _colonia.Tick();
        // Com um bloco só, a peça espera com motivo, e nada aparece pela metade.
        Assert.Equal((Motivo.FaltaBloco, 0), (tarefa.Motivo, Blocos()));
        Assert.Empty(_mundo.Pecas);

        _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(8, 8), 2);
        Ate(() => _colonia.Tarefas.Count == 0);
        Assert.Equal([Em(14, 14), Em(15, 14)], Assert.Single(_mundo.Pecas).Celulas);
        Assert.Equal(1, Blocos());
    }

    [Fact]
    public void Cancelar_devolve_o_bloco_que_ja_tinha_chegado_e_libera_o_lugar()
    {
        _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(8, 8), 1);
        _colonia.CriarGelmo("A", Em(9, 9));
        Pedir("base:teste_caro", Em(14, 14), Em(14, 14));
        var tarefa = _colonia.Tarefas[0];
        Ate(() => tarefa.Entregues == 1);
        Assert.Equal(Motivo.DestinoOcupado, _colonia.Planejar("base:duplo", Em(14, 15), Em(14, 15)).Motivo);
        _colonia.Cancelar(tarefa);
        Assert.Equal(1, Blocos());
        Assert.Equal(Motivo.Nenhum, _colonia.Planejar("base:duplo", Em(14, 15), Em(14, 15)).Motivo);
    }

    [Theory]
    [InlineData("base:inteiro", 0)]
    [InlineData("base:duplo", 3)]
    public void Peca_presa_de_lado_fica_em_balanco_sem_blocos_embaixo(string forma, int rot)
    {
        for (var y = 8; y < 10; y++) _mundo.Definir(13, y, 14, ComL.Blocos.IndiceDe(Talhada));
        _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(8, 8), 1);
        _colonia.CriarGelmo("A", Em(9, 9));
        var plano = _colonia.Planejar(forma, Em(14, 14, 9), Em(14, 14, 9), rot);
        Assert.Empty(plano.Base);
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(plano));
        Ate(() => _colonia.Tarefas.Count == 0);
        Assert.NotEqual(0, _mundo.Obter(14, 9, 14));
        Assert.Equal(0, _mundo.Obter(14, 8, 14));
    }

    [Fact]
    public void Fileira_em_balanco_so_ganha_blocos_embaixo_alem_do_alcance()
    {
        for (var y = 8; y < 10; y++) _mundo.Definir(13, y, 14, ComL.Blocos.IndiceDe(Talhada));
        Assert.Empty(_colonia.Planejar("base:inteiro", Em(14, 14, 9), Em(16, 14, 9)).Base);
        Assert.Equal([Em(17, 14, 8)], _colonia.Planejar("base:inteiro", Em(14, 14, 9), Em(17, 14, 9)).Base);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Lance_de_escada_e_construido_e_serve_para_subir(int rot)
    {
        var d = Peca.Girar(new Celula(0, 0, 1), rot, false);
        var (pe, topo) = (Em(16, 16), new Celula(16 + 2 * d.X, 8, 16 + 2 * d.Z));
        // Arrastar de baixo para cima ou de cima para baixo dá no mesmo.
        var plano = _colonia.Planejar("base:escada", topo, pe, rot);
        Assert.Equal(_colonia.Planejar("base:escada", pe, topo, rot).Pecas.Select(p => p.Ancora).Order(PorAltura), plano.Pecas.Select(p => p.Ancora).Order(PorAltura));
        Assert.Equal((3, 3), (plano.Pecas.Count, plano.Base.Count));

        for (var i = 0; i < 3; i++) _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(8, 8 + i), 4);
        for (var i = 0; i < 3; i++) _colonia.CriarGelmo("G" + i, Em(9 + i, 7));
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(plano));
        Ate(() => _colonia.Tarefas.Count == 0, 180);
        Assert.Equal((3, 6), (_mundo.Pecas.Count(), Blocos()));
        // O alto do lance alcança o que estiver encostado atrás dele.
        var gelmo = _colonia.Gelmos[0];
        var emCima = topo with { Y = 11 };
        _colonia.OrdenarIr([gelmo], emCima);
        Ate(() => gelmo.Celula == emCima);
    }

    private static readonly Comparer<Celula> PorAltura = Comparer<Celula>.Create((a, b) => a.Y.CompareTo(b.Y));

    [Fact]
    public void Plano_recusado_nao_marca_nada_e_diz_o_motivo()
    {
        _mundo.Definir(16, 8, 18, Base.Blocos.IndiceDe("base:terra"));
        var plano = _colonia.Planejar("base:duplo", Em(16, 14), Em(16, 19));
        Assert.Equal((3, Motivo.NaoCabe), (plano.Pecas.Count, plano.Motivo));
        Assert.Equal(Motivo.NaoCabe, _colonia.Pedir(plano));
        Assert.Empty(_colonia.Tarefas);
    }

    [Fact]
    public void Duplo_em_balanco_segue_o_limite_de_apoio()
    {
        _mundo.Definir(10, 8, 10, Base.Blocos.IndiceDe(Talhada));
        _mundo.Definir(10, 9, 10, Base.Blocos.IndiceDe(Talhada));
        Tarefa Marcar(int z)
        {
            var plano = _colonia.Planejar("base:duplo", Em(10, z, 9), Em(10, z, 9)) with { Base = [] };
            Assert.Equal(Motivo.Nenhum, _colonia.Pedir(plano));
            return _colonia.Tarefas[^1];
        }
        var (primeiro, segundo) = (Marcar(11), Marcar(13));
        _colonia.CriarGelmo("A", Em(8, 8));
        for (var i = 0; i < 20; i++) _colonia.Tick();
        // Um e dois blocos além do apoio: pode. O seguinte teria a ponta no quarto.
        Assert.Equal(Motivo.FaltaBloco, primeiro.Motivo);
        Assert.Equal(Motivo.SemApoio, segundo.Motivo);
    }

    private void Coluna(int x, int z, int ate)
    {
        for (var y = 8; y <= ate; y++) _mundo.Definir(x, y, z, Base.Blocos.IndiceDe(Talhada));
    }

    [Fact]
    public void Bloco_em_cima_da_escada_nao_tem_apoio_e_cai()
    {
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:escada", Talhada, Em(10, 10)));
        _mundo.Definir(10, 9, 10, Base.Blocos.IndiceDe(Talhada));
        _colonia.Tick();
        Assert.Single(_mundo.Pecas);
        Assert.Single(_colonia.Quedas);
    }

    [Theory]
    [InlineData(11, true)] // a coluna fica atrás: as costas da escada são cheias
    [InlineData(9, false)] // a coluna fica na frente, do lado dos degraus
    public void Escada_no_ar_se_segura_so_pelas_costas(int zDaColuna, bool fica)
    {
        Coluna(10, zDaColuna, 9);
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:escada", Talhada, Em(10, 10, 9)));
        _colonia.Tick();
        Assert.Equal(fica, _mundo.Pecas.Any());
    }

    [Theory]
    [InlineData("base:escada", false)]
    [InlineData("base:inteiro", true)]
    public void Pelo_lado_da_escada_o_apoio_nao_passa(string forma, bool fica)
    {
        Coluna(10, 11, 9);
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca(forma, Talhada, Em(10, 10, 9)));
        _mundo.Definir(11, 9, 10, Base.Blocos.IndiceDe(Talhada));
        _colonia.Tick();
        Assert.Equal(fica, _mundo.Obter(11, 9, 10) != CatalogoBlocos.Ar);
    }

    [Theory]
    [InlineData(0, Motivo.FaltaBloco)] // costas na coluna
    [InlineData(2, Motivo.SemApoio)]   // degraus virados para a coluna
    public void Obra_de_escada_no_ar_espera_apoio_pelas_costas(int rot, Motivo esperado)
    {
        Coluna(10, 11, 9);
        var plano = _colonia.Planejar("base:escada", Em(10, 10, 9), Em(10, 10, 9), rot) with { Base = [] };
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(plano));
        _colonia.CriarGelmo("A", Em(8, 8));
        for (var i = 0; i < 20; i++) _colonia.Tick();
        Assert.Equal(esperado, _colonia.Tarefas[^1].Motivo);
    }

    [Fact]
    public void Obra_em_cima_da_escada_espera_com_sem_apoio()
    {
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:escada", Talhada, Em(10, 10)));
        var plano = _colonia.Planejar("base:inteiro", Em(10, 10, 9), Em(10, 10, 9)) with { Base = [] };
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(plano));
        _colonia.CriarGelmo("A", Em(8, 8));
        for (var i = 0; i < 20; i++) _colonia.Tick();
        Assert.Equal(Motivo.SemApoio, _colonia.Tarefas[^1].Motivo);
    }

    // ---- Meio-arco e coluna ----

    /// <summary>Arco completo em y 9 sobre o vão z 11 e 12, com pilares em z 10 e 13.</summary>
    private (Peca Esquerda, Peca Direita) ArcoCompleto()
    {
        _mundo.Definir(10, 8, 10, Base.Blocos.IndiceDe(Talhada));
        _mundo.Definir(10, 8, 13, Base.Blocos.IndiceDe(Talhada));
        // A ponta da esquerda olha para o sul, a da direita para o norte: as duas se encontram no meio.
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:meio_arco", Talhada, Em(10, 11, 9), 2));
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:meio_arco", Talhada, Em(10, 12, 9), 0));
        var esquerda = _mundo.PecaEm(Em(10, 10, 9))!;
        var direita = _mundo.PecaEm(Em(10, 13, 9))!;
        Assert.Equal((Em(10, 11, 9), Em(10, 12, 9)), (esquerda.Ponta!.Value.Celula, direita.Ponta!.Value.Celula));
        return (esquerda, direita);
    }

    [Fact]
    public void Arco_completo_com_dois_pilares_fica_de_pe_e_segura_o_que_vai_em_cima()
    {
        ArcoCompleto();
        _mundo.Definir(10, 10, 11, Base.Blocos.IndiceDe(Talhada));
        _mundo.Definir(10, 10, 12, Base.Blocos.IndiceDe(Talhada));
        for (var i = 0; i < 4; i++) _colonia.Tick();
        Assert.Equal(2, _mundo.Pecas.Count());
        Assert.Empty(_colonia.Quedas);
    }

    [Fact]
    public void Arco_sem_um_pilar_derruba_a_metade_daquele_lado()
    {
        var (esquerda, _) = ArcoCompleto();
        _colonia.Tick();
        _mundo.Definir(10, 8, 13, CatalogoBlocos.Ar);
        _colonia.Tick();
        // Pela ponta custa 2: a curva fica a 3, e a célula maciça do outro lado a 4.
        Assert.Equal([esquerda], _mundo.Pecas);
        Assert.Equal(2, _colonia.Quedas.Count);
    }

    [Fact]
    public void Bloco_embaixo_da_ponta_nao_sustenta_o_meio_arco()
    {
        _mundo.Definir(10, 8, 10, Base.Blocos.IndiceDe(Talhada));
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:meio_arco", Talhada, Em(10, 10, 9)));
        _colonia.Tick();
        Assert.Empty(_mundo.Pecas);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Ponta_encostada_num_bloco_custa_dois(bool blocoAtras, bool fica)
    {
        // A ponta encosta numa coluna firme ao norte; a célula maciça fica a 3, o bloco atrás dela ficaria a 4.
        Coluna(10, 9, 9);
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:meio_arco", Talhada, Em(10, 10, 9)));
        if (blocoAtras) _mundo.Definir(10, 9, 12, Base.Blocos.IndiceDe(Talhada));
        _colonia.Tick();
        Assert.Single(_mundo.Pecas);
        Assert.Equal(fica, _colonia.Quedas.Count == 0);
    }

    [Fact]
    public void Coluna_empilhada_fica_de_pe_e_nao_segura_nada_pelos_lados()
    {
        for (var y = 8; y <= 10; y++) Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:coluna", Talhada, Em(10, 10, y)));
        _mundo.Definir(11, 10, 10, Base.Blocos.IndiceDe(Talhada));
        _colonia.Tick();
        Assert.Equal(3, _mundo.Pecas.Count());
        Assert.Single(_colonia.Quedas);
    }

    [Fact]
    public void Coluna_tapa_a_passagem_e_se_anda_em_cima()
    {
        var nav = new Navegacao(_mundo);
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:coluna", Talhada, Em(10, 10)));
        Assert.False(nav.PodeFicar(Em(10, 10)));
        Assert.False(nav.PodePassar(Em(9, 10), Em(10, 10)));
        Assert.True(nav.PodeFicar(Em(10, 10, 9)));
    }

    [Fact]
    public void Coluna_tem_base_e_capitel_so_nas_pontas_da_pilha()
    {
        var mundo = new Mundo(16, 16, 16);
        var coluna = ComL.Formas["base:coluna"];
        for (var y = 5; y <= 7; y++) mundo.Colocar(new Peca(y, coluna, ComL.Blocos.IndiceDe(Talhada), new Celula(4, y, 4)));
        mundo.Colocar(new Peca(9, coluna, ComL.Blocos.IndiceDe(Talhada), new Celula(10, 2, 10)));
        var malha = new MalhaPedaco();
        malha.Montar(mundo, ComL.Blocos, new PosicaoPedaco(0, 0, 0));
        bool Ha(float x, float y) => malha.Vertices.Any(v => MathF.Abs(v.Y - y) < 0.001f && MathF.Abs(v.X - x) < 1.5f);
        // Pilha de três em x 4: base em 5,2 e capitel em 7,8, nada no meio. Sozinha em x 10: as duas placas.
        Assert.True(Ha(4.5f, 5.2f) && Ha(4.5f, 7.8f));
        Assert.False(Ha(4.5f, 6.2f) || Ha(4.5f, 6.8f) || Ha(4.5f, 5.8f));
        Assert.True(Ha(10.5f, 2.2f) && Ha(10.5f, 2.8f));
    }

    [Fact]
    public void Meio_arco_tem_curva_e_esconde_so_o_que_a_face_cheia_cobre()
    {
        var malha = new MalhaPedaco();
        malha.MontarSozinha(ComL.Blocos, ComL.Formas["base:meio_arco"], ComL.Blocos.IndiceDe(Talhada));
        // A ponta (norte, z menor) só vai do vão 0,75 ao topo; a curva passa pelos pontos do perfil.
        var ponta = malha.Vertices.Where(v => MathF.Abs(v.Z + 0.5f) < 0.001f).ToArray();
        Assert.Equal(0.25f, ponta.Min(v => v.Y), 3);
        Assert.Contains(malha.Vertices, v => MathF.Abs(v.Z - (0.6f - 0.5f)) < 0.001f && MathF.Abs(v.Y - (0.43f - 0.5f)) < 0.001f);
        Assert.True(malha.Indices.Count / 3 < 80);
    }

    [Fact]
    public void Obra_de_peca_salva_no_meio_continua_depois_de_carregar()
    {
        _colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Em(8, 8), 2);
        _colonia.CriarGelmo("A", Em(9, 9));
        Pedir("base:teste_caro", Em(14, 14), Em(14, 14), 1);
        Ate(() => _colonia.Tarefas[0].Entregues == 1);
        var volta = Partidas.Carregar(Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar(), ComL, ["base"]).Colonia;
        Assert.Equal((1, 1), (volta.Tarefas[0].Entregues, volta.Tarefas[0].Peca!.Rot));
        Assert.Equal(Motivo.DestinoOcupado, volta.Planejar("base:escada", Em(13, 14), Em(13, 14)).Motivo);
        for (var i = 0; i < 1200 && volta.Tarefas.Count > 0; i++) volta.Tick();
        Assert.Equal([Em(14, 14), Em(13, 14)], Assert.Single(volta.Mundo.Pecas).Celulas);
        Partidas.Carregar(Partidas.Capturar(volta, DateTimeOffset.UnixEpoch, ["base"]).Gravar(), ComL, ["base"]);
    }

    // ---- Subir carregado ----

    private double Subida(bool carregado, bool escada)
    {
        for (var z = 16; z < 24; z++) for (var x = 0; x < 32; x++) _mundo.Definir(x, 8, z, Base.Blocos.IndiceDe("base:pedra"));
        if (escada) for (var x = 0; x < 32; x++) Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:escada", Talhada, Em(x, 15)));
        var gelmo = _colonia.CriarGelmo("A", Em(16, 14));
        if (carregado)
        {
            _colonia.OrdenarPegar(gelmo, _colonia.CriarItem("base:lenha", Em(16, 14)));
            Ate(() => gelmo.Item is not null && gelmo.Tarefa is null);
        }
        _colonia.OrdenarIr([gelmo], Em(16, 17, 9));
        var inicio = _colonia.Agora;
        Ate(() => gelmo.Celula == Em(16, 17, 9));
        return _colonia.Agora - inicio;
    }

    [Theory]
    [InlineData(false, false, 1.4f)]
    [InlineData(true, true, 1.95f)]
    [InlineData(true, false, 2.7f)]
    public void Quem_carrega_sobe_devagar_no_bloco_e_normal_na_escada(bool carregado, bool escada, float segundos) =>
        Assert.InRange(Subida(carregado, escada), segundos - 0.2, segundos + 0.2);

    [Fact]
    public void Carregado_prefere_a_escada_ao_lado()
    {
        for (var z = 16; z < 24; z++) for (var x = 0; x < 32; x++) _mundo.Definir(x, 8, z, Base.Blocos.IndiceDe("base:pedra"));
        _colonia.ColocarPeca("base:escada", Talhada, Em(17, 15));
        var gelmo = _colonia.CriarGelmo("A", Em(16, 12));
        _colonia.OrdenarPegar(gelmo, _colonia.CriarItem("base:lenha", Em(16, 12)));
        Ate(() => gelmo.Item is not null && gelmo.Tarefa is null);
        _colonia.OrdenarIr([gelmo], Em(16, 19, 9));
        var usou = false;
        Ate(() => { usou |= gelmo.Celula == Em(17, 15, 9); return gelmo.Celula == Em(16, 19, 9); });
        Assert.True(usou);
    }

    [Fact]
    public void Pes_acompanham_a_rampa_sem_dar_saltos()
    {
        _colonia.ColocarPeca("base:escada", Talhada, Em(16, 16));
        _mundo.Definir(16, 8, 17, Base.Blocos.IndiceDe(Talhada));
        Celula[] passos = [Em(16, 15), Em(16, 16, 9), Em(16, 17, 9)];
        var antes = 8f;
        for (var i = 0; i < 2; i++)
        for (var parte = 0f; parte < 1f; parte += 0.02f)
        {
            var altura = _colonia.AlturaDosPes(passos[i], passos[i + 1], System.Numerics.Vector3.Lerp(passos[i].Centro, passos[i + 1].Centro, parte));
            Assert.InRange(altura - antes, -0.001f, 0.05f);
            antes = altura;
        }
        Assert.Equal(9f, antes, 0.01f);
    }

    // ---- Desenho das formas ----

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Escada_tem_degraus_fechados_e_poucos_triangulos(int rot)
    {
        var mundo = new Mundo(16, 16, 16);
        mundo.Colocar(Nova("base:escada", Em(7, 7), rot));
        var malha = new MalhaPedaco();
        malha.Montar(mundo, Base.Blocos, default);
        Fechada(malha);
        Assert.InRange(malha.Indices.Count / 3, 1, 40);
        // A frente é o lado baixo.
        var sobe = Peca.Girar(new Celula(0, 0, 1), rot, false);
        var meio = new System.Numerics.Vector3(7.5f, 8.5f, 7.5f);
        Assert.All(malha.Vertices.Where(v => v.Y > 8.8f), v => Assert.True((v.X - meio.X) * sobe.X + (v.Z - meio.Z) * sobe.Z >= 0.2f));

        // Sobre um bloco e com outra igual ao lado, as faces entre elas somem dos dois lados.
        mundo.Definir(7, 7, 7, Base.Blocos.IndiceDe(Talhada));
        mundo.Colocar(Nova("base:escada", new Celula(7 + Math.Abs(sobe.Z), 8, 7 + Math.Abs(sobe.X)), rot));
        malha.Montar(mundo, Base.Blocos, default);
        Fechada(malha);
        Assert.DoesNotContain(Enumerable.Range(0, malha.Vertices.Count), i => malha.Vertices[i].Y == 8f && malha.Normais[i].Y == 1f);
    }

    [Fact]
    public void Bloco_atras_da_escada_perde_a_face_e_o_da_frente_nao()
    {
        int Faces(int z, float normal)
        {
            var mundo = new Mundo(16, 16, 16);
            mundo.Colocar(Nova("base:escada", Em(7, 7)));
            mundo.Definir(7, 8, z, Base.Blocos.IndiceDe("base:terra"));
            var malha = new MalhaPedaco();
            malha.Montar(mundo, Base.Blocos, default);
            var terra = Base.Blocos[Base.Blocos.IndiceDe("base:terra")].Lado;
            return Enumerable.Range(0, malha.Vertices.Count).Count(i => malha.TexturaEBrilho[i].X == terra && malha.Normais[i].Z == normal) / 4;
        }
        Assert.Equal((0, 1), (Faces(8, -1f), Faces(6, 1f)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Duplo_e_uma_pedra_so_com_borda_apenas_onde_a_peca_acaba(int rot)
    {
        var mundo = new Mundo(16, 16, 16);
        mundo.Colocar(Nova("base:duplo", Em(7, 7), rot));
        var malha = new MalhaPedaco();
        malha.Montar(mundo, Base.Blocos, default);
        Fechada(malha);
        Assert.Equal(malha.Vertices.Count, malha.NaPeca.Count);
        // Nenhuma junta: o tom é um só.
        Assert.Single(malha.TexturaEBrilho.Select(t => t.Y).Distinct());
        Assert.Single(malha.NaPeca.Select(p => p.W).Distinct());
        var menor = malha.Vertices.Aggregate(System.Numerics.Vector3.Min);
        var maior = malha.Vertices.Aggregate(System.Numerics.Vector3.Max);
        for (var i = 0; i < malha.Vertices.Count; i++)
        {
            var (v, n, p) = (malha.Vertices[i], malha.Normais[i], malha.NaPeca[i]);
            var (u, w, largo, alto) = n.Y != 0 ? (v.X - menor.X, v.Z - menor.Z, maior.X - menor.X, maior.Z - menor.Z)
                : n.X != 0 ? (v.Z - menor.Z, maior.Y - v.Y, maior.Z - menor.Z, 1f) : (v.X - menor.X, maior.Y - v.Y, maior.X - menor.X, 1f);
            Assert.Equal(new System.Numerics.Vector4(u, w, largo + 8 * alto, p.W), p);
        }
    }

    [Fact]
    public void Lateral_do_arco_tem_o_mesmo_brilho_em_qualquer_altura()
    {
        float[] Brilhos(int y)
        {
            var mundo = new Mundo(16, 32, 16);
            var arco = new Peca(1, ComL.Formas["base:meio_arco"], Base.Blocos.IndiceDe(Talhada), new Celula(7, y, 7));
            mundo.Colocar(arco);
            var malha = new MalhaPedaco();
            malha.Montar(mundo, Base.Blocos, default);
            // Cada altura sorteia outro tom; dividir pelo mais claro deixa só o sombreado.
            var claro = malha.TexturaEBrilho.Max(t => t.Y);
            return [.. malha.TexturaEBrilho.Select(t => MathF.Round(t.Y / claro, 4))];
        }
        Assert.Equal(Brilhos(1), Brilhos(12));
    }

    [Fact]
    public void Tom_da_pedra_talhada_varia_mais_que_o_do_terreno()
    {
        (float Menor, float Maior) Tons(string bloco)
        {
            var mundo = new Mundo(16, 16, 16);
            // Blocos soltos, para nenhum escurecer o canto do outro.
            for (var x = 1; x < 16; x += 3) for (var z = 1; z < 16; z += 3) for (var y = 1; y < 16; y += 3) mundo.Definir(x, y, z, Base.Blocos.IndiceDe(bloco));
            var malha = new MalhaPedaco();
            malha.Montar(mundo, Base.Blocos, default);
            return (malha.TexturaEBrilho.Min(t => t.Y), malha.TexturaEBrilho.Max(t => t.Y));
        }
        var (talhada, terra) = (Tons(Talhada), Tons("base:terra"));
        Assert.InRange(talhada.Menor, 0.8799f, 0.9f);
        Assert.InRange(terra.Menor, 0.9399f, 0.95f);
        Assert.True(talhada.Maior <= 1f && terra.Maior <= 1f);
    }

    [Fact]
    public void So_a_pedra_talhada_reta_tem_borda_e_vizinhas_tem_sementes_diferentes()
    {
        var mundo = new Mundo(16, 16, 16);
        mundo.Definir(3, 8, 3, Base.Blocos.IndiceDe("base:terra"));
        mundo.Definir(7, 8, 3, Base.Blocos.IndiceDe(Talhada));
        mundo.Definir(8, 8, 3, Base.Blocos.IndiceDe(Talhada));
        mundo.Colocar(Nova("base:escada", Em(3, 10)));
        var malha = new MalhaPedaco();
        malha.Montar(mundo, Base.Blocos, default);
        Assert.Equal(malha.Vertices.Count, malha.NaPeca.Count);
        Assert.All(Enumerable.Range(0, malha.Vertices.Count), i => Assert.Equal(malha.Vertices[i].X >= 7f, malha.NaPeca[i].Z == 9f));
        Assert.Equal(2, malha.NaPeca.Where(p => p.Z > 0f).Select(p => p.W).Distinct().Count());
    }

    /// <summary>As quinas que a malha entregou ao vértice, no plano da face dele.</summary>
    private static List<(System.Numerics.Vector2 A, System.Numerics.Vector2 B)> QuinasDe(MalhaPedaco malha, int vertice)
    {
        var lista = new List<(System.Numerics.Vector2, System.Numerics.Vector2)>();
        foreach (var canal in malha.Quinas)
        {
            var q = canal[vertice];
            if (q.X != 0f) lista.Add((MalhaPedaco.Desempacotar(q.X), MalhaPedaco.Desempacotar(q.Y)));
            if (q.Z != 0f) lista.Add((MalhaPedaco.Desempacotar(q.Z), MalhaPedaco.Desempacotar(q.W)));
        }
        return lista;
    }

    private static bool NaQuina(MalhaPedaco malha, int vertice)
    {
        var p = new System.Numerics.Vector2(malha.NaPeca[vertice].X, malha.NaPeca[vertice].Y);
        return QuinasDe(malha, vertice).Any(q =>
        {
            var ab = q.B - q.A;
            var t = Math.Clamp(System.Numerics.Vector2.Dot(p - q.A, ab) / ab.LengthSquared(), 0f, 1f);
            return System.Numerics.Vector2.Distance(p, q.A + ab * t) < 0.003f;
        });
    }

    [Theory]
    [InlineData("base:escada")]
    [InlineData("base:coluna")]
    [InlineData("base:meio_arco")]
    [InlineData("base:ameia")]
    [InlineData("base:ameia_dupla")]
    [InlineData("base:ameia_canto")]
    [InlineData("base:parapeito")]
    [InlineData("base:mao_francesa")]
    public void Peca_que_nao_e_caixa_tem_quinas_em_todo_giro(string forma)
    {
        for (var rot = 0; rot < (ComL.Formas[forma].Rotaciona ? 4 : 1); rot++)
        {
            var mundo = new Mundo(16, 16, 16);
            mundo.Colocar(new Peca(1, ComL.Formas[forma], ComL.Blocos.IndiceDe(Talhada), new Celula(7, 7, 7), rot));
            var malha = new MalhaPedaco();
            malha.Montar(mundo, ComL.Blocos, default);
            Assert.Equal(malha.Vertices.Count, malha.NaPeca.Count);
            Assert.All(malha.Quinas, q => Assert.Equal(malha.Vertices.Count, q.Count));
            Assert.All(malha.NaPeca, p => Assert.True(p.Z < 0f && p.X >= 0f && p.Y >= 0f));
            for (var i = 0; i < malha.Indices.Count; i += 3)
            {
                int a = malha.Indices[i], b = malha.Indices[i + 1];
                // O shader lê as quinas sem interpolar: os vértices do triângulo têm de concordar.
                Assert.All(malha.Quinas, q => Assert.Equal(q[a], q[b]));
                float noMundo = System.Numerics.Vector3.Distance(malha.Vertices[a], malha.Vertices[b]);
                Assert.Equal(noMundo, System.Numerics.Vector2.Distance(new(malha.NaPeca[a].X, malha.NaPeca[a].Y), new(malha.NaPeca[b].X, malha.NaPeca[b].Y)), 3);
            }
            // Toda ponta de cima da peça solta é quina.
            var topo = malha.Vertices.Max(v => v.Y);
            Assert.All(Enumerable.Range(0, malha.Vertices.Count).Where(i => malha.Vertices[i].Y > topo - 0.001f), i => Assert.True(NaQuina(malha, i)));
        }
    }

    [Fact]
    public void Emenda_dentro_da_peca_nao_e_quina()
    {
        // A quina curta do degrau tem 0,25; as emendas entre as faixas da lateral, na altura toda, não podem aparecer.
        var malha = new MalhaPedaco();
        malha.MontarSozinha(ComL.Blocos, ComL.Formas["base:escada"], ComL.Blocos.IndiceDe(Talhada));
        for (var i = 0; i < malha.Vertices.Count; i++)
        {
            var v = malha.Vertices[i];
            // No chão, no meio da lateral, só existe a quina de baixo: nenhuma sobe dali.
            if (MathF.Abs(malha.Normais[i].X) < 0.9f || v.Y > -0.499f || MathF.Abs(v.Z) > 0.49f) continue;
            var p = new System.Numerics.Vector2(malha.NaPeca[i].X, malha.NaPeca[i].Y);
            Assert.DoesNotContain(QuinasDe(malha, i), q => MathF.Abs(q.A.X - q.B.X) < 0.003f && MathF.Abs(q.A.X - p.X) < 0.003f && MathF.Min(q.A.Y, q.B.Y) < p.Y + 0.01f);
        }

        // Na pilha de colunas, a junta entre duas é quina das duas; o encontro do fuste com a base não é.
        var mundo = new Mundo(16, 16, 16);
        for (var y = 5; y <= 6; y++) mundo.Colocar(new Peca(y, ComL.Formas["base:coluna"], ComL.Blocos.IndiceDe(Talhada), new Celula(4, y, 4)));
        malha.Montar(mundo, ComL.Blocos, default);
        var fuste = Enumerable.Range(0, malha.Vertices.Count).Where(i => malha.Normais[i].Y == 0f && Math.Abs(malha.Vertices[i].X - 4.5f) < 0.45f && Math.Abs(malha.Vertices[i].Z - 4.5f) < 0.45f).ToArray();
        bool Deitada(int i, float y) => QuinasDe(malha, i).Any(q => MathF.Abs(q.A.Y - q.B.Y) < 0.003f && MathF.Abs(q.A.Y - malha.NaPeca[i].Y - (y - malha.Vertices[i].Y)) < 0.003f);
        Assert.Equal(64, fuste.Length);
        Assert.All(fuste, i => Assert.True(Deitada(i, 6f)));
        Assert.All(fuste, i => Assert.False(Deitada(i, 5.2f) || Deitada(i, 6.8f)));
    }

    [Fact]
    public void Quinas_reaproveitadas_sao_iguais_as_achadas_na_hora()
    {
        // Peças iguais em lugares e vizinhanças diferentes, antes e depois de um vizinho esconder faces.
        var mundo = new Mundo(16, 16, 16);
        var id = 0;
        foreach (var forma in new[] { "base:escada", "base:coluna", "base:meio_arco", "base:ameia_dupla", "base:parapeito", "base:mao_francesa" })
        {
            for (var k = 0; k < 2; k++) mundo.Colocar(new Peca(++id, ComL.Formas[forma], ComL.Blocos.IndiceDe(Talhada), new Celula(2 + id, 1 + id, 3 + k * 7)));
        }
        var usada = new MalhaPedaco();
        for (var volta = 0; volta < 2; volta++)
        {
            usada.Montar(mundo, ComL.Blocos, default);
            usada.Montar(mundo, ComL.Blocos, default);
            var nova = new MalhaPedaco();
            nova.Montar(mundo, ComL.Blocos, default);
            Assert.Equal(nova.NaPeca, usada.NaPeca);
            for (var i = 0; i < nova.Quinas.Length; i++) Assert.Equal(nova.Quinas[i], usada.Quinas[i]);
            foreach (var peca in mundo.Pecas.ToArray())
                if (peca.Celulas[0] is var c && mundo.Obter(c.X + 1, c.Y, c.Z) == 0) mundo.Definir(c.X + 1, c.Y, c.Z, ComL.Blocos.IndiceDe(Talhada));
        }
    }

    [Fact]
    public void Pedaco_sem_essas_pecas_nao_gasta_memoria_com_quinas()
    {
        var mundo = new Mundo(16, 16, 16);
        mundo.Colocar(Nova("base:duplo", Em(7, 7)));
        var malha = new MalhaPedaco();
        malha.Montar(mundo, Base.Blocos, default);
        Assert.All(malha.Quinas, Assert.Empty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Duplo_corta_cada_face_pela_diagonal_mais_clara(int rot)
    {
        // Cada combinação de até três vizinhos mais altos muda quais cantos do topo escurecem.
        var volta = (from x in Enumerable.Range(4, 7) from z in Enumerable.Range(4, 7) select new Celula(x, 9, z)).ToArray();
        var malha = new MalhaPedaco();
        var tortas = 0;
        for (var semente = 0; semente < 150; semente++)
        {
            var mundo = new Mundo(16, 16, 16);
            mundo.Colocar(Nova("base:duplo", Em(7, 7), rot));
            foreach (var c in volta.OrderBy(c => (c.X * 7919 + c.Z * 104729 + semente * 6151 + c.X * c.Z * semente) % 997).Take(12))
                if (mundo.Obter(c.X, 8, c.Z) == 0) mundo.Definir(c.X, 9, c.Z, Base.Blocos.IndiceDe(Talhada));
            malha.Montar(mundo, Base.Blocos, default);
            for (var i = 0; i < malha.Indices.Count; i += 6)
            {
                var q = malha.Indices.Skip(i).Take(6).ToArray();
                float Brilho(int v) => malha.TexturaEBrilho[v].Y;
                // Os dois triângulos dividem q[0] e q[2]; os outros dois cantos são q[1] e q[5].
                float corte = Brilho(q[0]) + Brilho(q[2]), outra = Brilho(q[1]) + Brilho(q[5]);
                Assert.True(corte >= outra - 1e-4f, $"rot {rot}, semente {semente}: {corte} < {outra}");
                if (corte > outra + 1e-4f) tortas++;
            }
        }
        Assert.True(tortas > 100);
    }

    // ---- Rachaduras e chanfro ----

    [Fact]
    public void Golpes_racham_o_muro_aos_poucos_e_somem_com_o_bloco()
    {
        var mundo = new Mundo(48, 32, 48);
        for (var z = 0; z < 48; z++) for (var x = 0; x < 48; x++) mundo.PreencherColuna(x, z, 0, 8, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo), Base.Tudo);
        colonia.CriarPosto("base:coracao", Em(23, 23));
        for (var i = 20; i <= 28; i++)
        for (var y = 8; y < 11; y++)
        foreach (var (x, z) in new[] { (i, 20), (i, 28), (20, i), (28, i) }) mundo.Definir(x, y, z, Base.Blocos.IndiceDe(Talhada));
        colonia.ChamarOco();

        var maior = 0f;
        for (var i = 0; i < 20 * 200 && maior < 0.9f; i++)
        {
            colonia.Tick();
            foreach (var (c, dano) in colonia.Rachaduras())
            {
                Assert.InRange(dano, 0.001f, 0.999f);
                Assert.NotEqual(CatalogoBlocos.Ar, mundo.Obter(c.X, c.Y, c.Z));
                maior = Math.Max(maior, dano);
            }
        }
        Assert.True(maior >= 0.9f);
    }

    // O jogo usa quinas retas; aqui a pedra talhada tem chanfro, que um mod pode ligar.
    private static readonly CatalogoBlocos Chanfrados = CriarChanfrados();

    private static CatalogoBlocos CriarChanfrados()
    {
        var blocos = new CatalogoBlocos();
        blocos.CarregarJson("base", """
            [{ "id": "base:pedra", "textura": "pedra" }, { "id": "base:pedra_talhada", "textura": "pedra", "chanfro": 0.05 }]
            """);
        return blocos;
    }

    [Fact]
    public void Chanfro_fora_do_limite_e_recusado() =>
        Assert.Throws<FormatException>(() => new CatalogoBlocos().CarregarJson("base", """[{ "id": "base:x", "textura": "x", "chanfro": 0.6 }]"""));

    private static MalhaPedaco Malha(Mundo mundo)
    {
        var malha = new MalhaPedaco();
        malha.Montar(mundo, Chanfrados, new PosicaoPedaco(0, 0, 0));
        return malha;
    }

    /// <summary>Numa casca sem fresta, cada aresta é percorrida uma vez em cada sentido.</summary>
    private static void SemFresta(MalhaPedaco malha)
    {
        var arestas = new Dictionary<(System.Numerics.Vector3, System.Numerics.Vector3), int>();
        static System.Numerics.Vector3 Arredondar(System.Numerics.Vector3 v) => new(MathF.Round(v.X, 3), MathF.Round(v.Y, 3), MathF.Round(v.Z, 3));
        for (var i = 0; i < malha.Indices.Count; i += 3)
        for (var k = 0; k < 3; k++)
        {
            var (a, b) = (Arredondar(malha.Vertices[malha.Indices[i + k]]), Arredondar(malha.Vertices[malha.Indices[i + (k + 1) % 3]]));
            arestas[(a, b)] = arestas.GetValueOrDefault((a, b)) + 1;
            arestas[(b, a)] = arestas.GetValueOrDefault((b, a)) - 1;
        }
        Assert.All(arestas.Values, v => Assert.Equal(0, v));
    }

    /// <summary>
    /// Num degrau, uma aresta longa encosta em várias curtas, e não dá para casar uma a uma. Mas numa casca
    /// fechada as áreas de todos os lados se anulam; faltando um pedaço, sobra a área dele.
    /// </summary>
    private static void Fechada(MalhaPedaco malha)
    {
        var soma = System.Numerics.Vector3.Zero;
        for (var i = 0; i < malha.Indices.Count; i += 3)
        {
            var (a, b, c) = (malha.Vertices[malha.Indices[i]], malha.Vertices[malha.Indices[i + 1]], malha.Vertices[malha.Indices[i + 2]]);
            soma += System.Numerics.Vector3.Cross(b - a, c - a);
        }
        Assert.True(soma.Length() < 0.0001f, $"Sobrou {soma}.");
    }

    [Fact]
    public void Bloco_construido_tem_quina_cortada_e_o_terreno_continua_reto()
    {
        var mundo = new Mundo(16, 16, 16);
        mundo.Definir(5, 5, 5, Chanfrados.IndiceDe("base:pedra"));
        Assert.Equal(12 * 3, Malha(mundo).Indices.Count);

        mundo.Definir(5, 5, 5, Chanfrados.IndiceDe(Talhada));
        var malha = Malha(mundo);
        // 6 faces, 12 quinas e 8 pontas.
        Assert.Equal((12 + 24 + 8) * 3, malha.Indices.Count);
        SemFresta(malha);
    }

    [Theory]
    [InlineData("6,5,5")]
    [InlineData("6,5,5 7,5,5 7,6,5")]
    [InlineData("5,6,5 5,7,5 6,5,5 5,5,6")]
    [InlineData("6,5,5 5,5,6 6,5,6 6,6,6")]
    public void Muro_chanfrado_nao_tem_fresta(string outros)
    {
        var mundo = new Mundo(16, 16, 16);
        mundo.Definir(5, 5, 5, Chanfrados.IndiceDe(Talhada));
        foreach (var texto in outros.Split(' '))
        {
            var n = texto.Split(',').Select(int.Parse).ToArray();
            mundo.Definir(n[0], n[1], n[2], Chanfrados.IndiceDe(Talhada));
        }
        Fechada(Malha(mundo));
    }

    [Fact]
    public void Muro_encostado_no_terreno_nao_tem_fresta()
    {
        var mundo = new Mundo(16, 16, 16);
        mundo.Definir(5, 5, 5, Chanfrados.IndiceDe("base:pedra"));
        mundo.Definir(6, 5, 5, Chanfrados.IndiceDe(Talhada));
        var malha = Malha(mundo);
        Fechada(malha);
    }
}
