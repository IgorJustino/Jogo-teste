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
            [{ "id": "base:teste_l", "nome": "L", "celulas": [[0,0,0],[0,0,1],[1,0,1],[0,1,0]], "custo": 4, "cheias": ["baixo"], "rotaciona": true, "espelha": true }]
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
        Assert.Equal(2, Blocos());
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
        Assert.Equal(2, Blocos());
    }

    [Fact]
    public void Peca_sem_apoio_cai_sem_deixar_pedaco_e_devolve_os_blocos()
    {
        _colonia.ColocarPeca("base:duplo", Talhada, Em(12, 12, 12));
        _colonia.Tick();
        Assert.Empty(_mundo.Pecas);
        Assert.Equal(2, _colonia.Quedas.Count);
        Ate(() => _colonia.Quedas.Count == 0);
        Assert.Equal(2, Blocos());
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
