using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Ameias, parapeito e mão-francesa: o alto do muro.</summary>
public class MuralhaTestes
{
    private const string Talhada = "base:pedra_talhada";
    private static readonly Catalogos Catalogos = Simulacao.Testes.Base.Tudo;
    private readonly Mundo _mundo = new(32, 32, 32);
    private readonly Colonia.Colonia _colonia;

    public MuralhaTestes()
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, 8, Catalogos.Blocos.IndiceDe("base:pedra"));
        _colonia = new Colonia.Colonia(new Navegacao(_mundo), Catalogos);
    }

    private static Celula Em(int x, int z, int y = 8) => new(x, y, z);
    private byte Pedra => Catalogos.Blocos.IndiceDe(Talhada);

    private void Coluna(int x, int z, int ate)
    {
        for (var y = 8; y <= ate; y++) _mundo.Definir(x, y, z, Pedra);
    }

    private void Ticks(int quantos = 4)
    {
        for (var i = 0; i < quantos; i++) _colonia.Tick();
    }

    // ---- Dados ----

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 0, 1)]
    [InlineData(2, -1, 0)]
    [InlineData(3, 0, -1)]
    public void Ameia_dupla_e_parapeito_seguem_o_muro_ao_girar(int rot, int x, int z)
    {
        foreach (var forma in (string[])["base:ameia_dupla", "base:parapeito"])
        {
            var peca = new Peca(1, Catalogos.Formas[forma], Pedra, Em(10, 10), rot);
            Assert.Equal([Em(10, 10), Em(10 + x, 10 + z)], peca.Celulas);
        }
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(1, -1, 0)]
    [InlineData(2, 0, -1)]
    [InlineData(3, 1, 0)]
    public void Mao_francesa_se_prende_pelas_costas_e_gira_com_a_peca(int rot, int x, int z) =>
        Assert.Equal((x, z), new Peca(1, Catalogos.Formas["base:mao_francesa"], Pedra, Em(10, 10), rot).Presa);

    [Theory]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": ["baixo"], "soNoApoio": ["cima"] }""", "soNoApoio")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": ["baixo"], "andavelEmCima": true, "ameia": { "caixa": 0.6, "beiral": 0.19, "fora": 0.75, "dentro": 1.43 } }""", "pisa")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": ["cima"], "maoFrancesa": { "espessura": 0.3, "vaoNaPonta": 0.8, "curvaAte": 0.7 } }""", "sul")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,1]], "custo": 2, "cheias": ["baixo"], "parapeito": { "parede": 0.3, "reta": 0.45, "faixa": 0.15 } }""", "ao longo do muro")]
    public void Forma_de_muralha_mal_descrita_e_recusada_com_o_id(string forma, string trecho)
    {
        var erro = Assert.Throws<FormatException>(() => new CatalogoFormas().CarregarJson("base", $"[{forma}]"));
        Assert.Contains("base:x", erro.Message);
        Assert.Contains(trecho, erro.Message);
    }

    // ---- Mão-francesa ----

    /// <summary>Muro em z 10 até y 10; blocos em balanço para o sul, em y 10, a partir de z 11.</summary>
    private Motivo QuartaObra(bool comMaoFrancesa)
    {
        Coluna(10, 10, 10);
        if (comMaoFrancesa) Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:mao_francesa", Talhada, Em(10, 11, 9), 2));
        for (var z = 11; z <= 13; z++) _mundo.Definir(10, 10, z, Pedra);
        Ticks();
        Assert.Empty(_colonia.Quedas);
        var plano = _colonia.Planejar("base:inteiro", Em(10, 14, 10), Em(10, 14, 10)) with { Base = [] };
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(plano));
        _colonia.CriarGelmo("A", Em(8, 8));
        Ticks(20);
        return _colonia.Tarefas[^1].Motivo;
    }

    [Fact]
    public void Sem_mao_francesa_a_quarta_obra_em_balanco_espera_apoio() => Assert.Equal(Motivo.SemApoio, QuartaObra(false));

    [Fact]
    public void Com_mao_francesa_a_quarta_obra_em_balanco_e_aceita() => Assert.Equal(Motivo.FaltaBloco, QuartaObra(true));

    [Fact]
    public void Mao_francesa_presa_num_bloco_em_balanco_soma_so_o_que_falta()
    {
        // Muro em z 10 até y 9; dois blocos em balanço em y 9 (a 1 e a 2), e a mão-francesa presa no segundo.
        Coluna(10, 10, 9);
        _mundo.Definir(10, 9, 11, Pedra);
        _mundo.Definir(10, 9, 12, Pedra);
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:mao_francesa", Talhada, Em(10, 13, 9), 2));
        // Em cima dela o bloco fica a 2, e não a 0: o seguinte a 3 fica, o outro a 4 cai.
        for (var z = 13; z <= 15; z++) _mundo.Definir(10, 10, z, Pedra);
        Ticks();
        Assert.Single(_colonia.Quedas);
        Assert.Equal(CatalogoBlocos.Ar, _mundo.Obter(10, 10, 15));
        Assert.NotEqual(CatalogoBlocos.Ar, _mundo.Obter(10, 10, 14));
        Assert.Single(_mundo.Pecas);
    }

    [Fact]
    public void Tirar_o_muro_derruba_a_mao_francesa_e_o_que_ela_segura()
    {
        Coluna(10, 10, 9);
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:mao_francesa", Talhada, Em(10, 11, 9), 2));
        _mundo.Definir(10, 10, 11, Pedra);
        Ticks();
        Assert.Empty(_colonia.Quedas);
        _mundo.Definir(10, 9, 10, CatalogoBlocos.Ar);
        Ticks();
        Assert.Empty(_mundo.Pecas);
        Assert.Equal(CatalogoBlocos.Ar, _mundo.Obter(10, 10, 11));
    }

    [Theory]
    [InlineData(2, Motivo.Nenhum)]   // costas no muro, ao norte
    [InlineData(0, Motivo.SemMuroAtras)]
    [InlineData(1, Motivo.SemMuroAtras)]
    public void Mao_francesa_so_e_marcada_com_um_muro_atras_e_fica_no_ar(int rot, Motivo esperado)
    {
        Coluna(10, 10, 10);
        var plano = _colonia.Planejar("base:mao_francesa", Em(10, 11, 10), Em(10, 11, 10), rot);
        Assert.Equal(esperado, plano.Motivo);
        // Não se enche o vão até o chão embaixo dela.
        Assert.Empty(plano.Base);
    }

    [Fact]
    public void Mao_francesa_aceita_muro_ainda_marcado_para_construir()
    {
        Coluna(10, 10, 9);
        Assert.NotNull(_colonia.PedirConstruir(Em(10, 10, 10)));
        Assert.Equal(Motivo.Nenhum, _colonia.Planejar("base:mao_francesa", Em(10, 11, 10), Em(10, 11, 10), 2).Motivo);
    }

    // ---- Ameias e parapeito ----

    [Fact]
    public void Ameia_fica_de_pe_no_muro_e_nao_aceita_nada_em_cima()
    {
        Coluna(10, 10, 9);
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:ameia", Talhada, Em(10, 10, 10)));
        Ticks();
        Assert.Empty(_colonia.Quedas);
        Assert.Equal(Motivo.NadaEmCima, _colonia.Planejar("base:inteiro", Em(10, 10, 11), Em(10, 10, 11)).Motivo);
        Assert.Equal(Motivo.NadaEmCima, _colonia.Planejar("base:ameia", Em(10, 10, 11), Em(10, 10, 11)).Motivo);
        Assert.Null(_colonia.PedirConstruir(Em(10, 10, 11)));
    }

    [Fact]
    public void Ameia_nao_vai_embaixo_de_algo_nem_de_obra_marcada()
    {
        _mundo.Definir(12, 9, 10, Pedra);
        Assert.Equal(Motivo.NadaEmCima, _colonia.Planejar("base:ameia", Em(12, 10), Em(12, 10)).Motivo);
        Assert.NotNull(_colonia.PedirConstruir(Em(14, 10, 9)));
        Assert.Equal(Motivo.NadaEmCima, _colonia.Planejar("base:ameia_dupla", Em(13, 10), Em(13, 10)).Motivo);
        Assert.Equal(Motivo.Nenhum, _colonia.Planejar("base:ameia_dupla", Em(15, 10), Em(15, 10)).Motivo);
    }

    [Fact]
    public void Sobre_ameia_marcada_nao_se_marca_bloco()
    {
        var plano = _colonia.Planejar("base:ameia", Em(10, 10), Em(10, 10));
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(plano));
        Assert.Null(_colonia.PedirConstruir(Em(10, 10, 9)));
    }

    [Theory]
    [InlineData("base:ameia")]
    [InlineData("base:ameia_dupla")]
    [InlineData("base:ameia_canto")]
    [InlineData("base:parapeito")]
    [InlineData("base:mao_francesa")]
    public void Ninguem_pisa_nem_passa_pelas_pecas_do_alto_do_muro(string forma)
    {
        var nav = new Navegacao(_mundo);
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca(forma, Talhada, Em(10, 10)));
        Assert.False(nav.PodeFicar(Em(10, 10, 9)));
        Assert.False(nav.PodePassar(Em(10, 9), Em(10, 10)));
        // Do lado de dentro do muro se anda normalmente.
        Assert.True(nav.PodeFicar(Em(10, 11)));
    }

    [Fact]
    public void Gelmo_anda_atras_da_ameia_sem_subir_nela()
    {
        // Caminho de muralha em y 9, de x 8 a 14, com ameias na fileira de fora (z 9).
        for (var x = 8; x <= 14; x++)
        {
            _mundo.Definir(x, 8, 10, Pedra);
            _mundo.Definir(x, 8, 9, Pedra);
            Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:ameia", Talhada, Em(x, 9, 9)));
        }
        var gelmo = _colonia.CriarGelmo("A", Em(8, 10, 9));
        _colonia.OrdenarIr([gelmo], Em(14, 10, 9));
        var pisou = false;
        for (var i = 0; i < 400 && gelmo.Celula != Em(14, 10, 9); i++)
        {
            _colonia.Tick();
            pisou |= gelmo.Celula.Z == 9;
        }
        Assert.Equal(Em(14, 10, 9), gelmo.Celula);
        Assert.False(pisou);
    }

    [Fact]
    public void Parapeito_se_apoia_no_muro_e_cai_sem_ele()
    {
        Coluna(10, 10, 9);
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:parapeito", Talhada, Em(10, 10, 10)));
        // Em cima dele, o topo cheio segura um bloco.
        _mundo.Definir(11, 11, 10, Pedra);
        Ticks();
        Assert.Empty(_colonia.Quedas);
        _mundo.Definir(10, 9, 10, CatalogoBlocos.Ar);
        Ticks();
        Assert.Empty(_mundo.Pecas);
    }

    // ---- Desenho ----

    private static MalhaPedaco Desenho(Mundo mundo)
    {
        var malha = new MalhaPedaco();
        malha.Montar(mundo, Catalogos.Blocos, new PosicaoPedaco(0, 0, 0));
        return malha;
    }

    [Fact]
    public void Beiral_so_aparece_com_a_frente_vazia()
    {
        var mundo = new Mundo(16, 16, 16);
        mundo.Colocar(new Peca(1, Catalogos.Formas["base:ameia"], Catalogos.Blocos.IndiceDe(Talhada), new Celula(4, 4, 4)));
        bool Beiral(MalhaPedaco m) => m.Vertices.Any(v => MathF.Abs(v.Z - (4f - 0.19f)) < 0.001f);
        Assert.True(Beiral(Desenho(mundo)));
        // A ameia sobe até 1,43 atrás, além da célula.
        Assert.Contains(Desenho(mundo).Vertices, v => MathF.Abs(v.Y - 5.43f) < 0.001f && MathF.Abs(v.Z - 5f) < 0.001f);
        mundo.Definir(4, 4, 3, Catalogos.Blocos.IndiceDe(Talhada));
        var alterados = new List<PosicaoPedaco>();
        mundo.RetirarAlterados(alterados);
        Assert.Contains(new PosicaoPedaco(0, 0, 0), alterados);
        Assert.False(Beiral(Desenho(mundo)));
    }

    [Fact]
    public void Faces_so_de_apoio_nao_escondem_o_muro_atras_da_mao_francesa()
    {
        var mundo = new Mundo(16, 16, 16);
        mundo.Definir(4, 4, 4, Catalogos.Blocos.IndiceDe(Talhada));
        var sem = Desenho(mundo).Indices.Count;
        // A mão-francesa encosta no lado sul do bloco: a face dele continua desenhada, porque a placa é estreita.
        mundo.Colocar(new Peca(1, Catalogos.Formas["base:mao_francesa"], Catalogos.Blocos.IndiceDe(Talhada), new Celula(4, 4, 5), 2));
        var malha = Desenho(mundo);
        Assert.Contains(malha.Normais, n => n.Z > 0.99f);
        Assert.True(malha.Indices.Count > sem);
    }

    [Theory]
    [InlineData("base:ameia", 28)]
    [InlineData("base:ameia_canto", 28)]
    [InlineData("base:ameia_dupla", 28)]
    [InlineData("base:parapeito", 70)]
    [InlineData("base:mao_francesa", 48)]
    public void Pecas_do_alto_do_muro_cabem_no_orcamento_de_triangulos(string forma, int maximo)
    {
        var malha = new MalhaPedaco();
        malha.MontarSozinha(Catalogos.Blocos, Catalogos.Formas[forma], Catalogos.Blocos.IndiceDe(Talhada));
        Assert.InRange(malha.Indices.Count / 3, 1, maximo);
    }

    [Fact]
    public void Salvar_e_carregar_guarda_as_pecas_do_alto_do_muro()
    {
        Coluna(10, 10, 9);
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:parapeito", Talhada, Em(10, 10, 10), 3));
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca("base:mao_francesa", Talhada, Em(10, 11, 9), 2));
        var volta = Partidas.Carregar(Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar(), Catalogos, ["base"]).Colonia;
        var pecas = volta.Mundo.Pecas.OrderBy(p => p.Forma.Id).ToArray();
        Assert.Equal(["base:mao_francesa", "base:parapeito"], pecas.Select(p => p.Forma.Id));
        Assert.Equal(((0, -1), 3), (pecas[0].Presa!.Value, pecas[1].Rot));
    }
}
