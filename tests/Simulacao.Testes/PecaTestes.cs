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
}
