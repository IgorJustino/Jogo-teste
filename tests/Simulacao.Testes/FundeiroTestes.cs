using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Regras próprias do Fundeiro: a pedrada em arco, o que a segura e quem escapa dela. Não mede equilíbrio.</summary>
public class FundeiroTestes
{
    private const int Chao = 8;
    private readonly Mundo _mundo = new(48, 32, 48);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    /// <summary>Um Gelmo que não vai brigar, a tantos blocos do Fundeiro, com um muro no meio.</summary>
    private (Colonia.Colonia Colonia, Gelmo Gelmo, Oco Oco) Criar(int distancia = 10, int muro = 0)
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++) _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        Muro(muro);
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0f, []), Base.Tudo, []);
        var gelmo = colonia.CriarGelmo("A", Em(20 + distancia, 24));
        gelmo.SemLutarAte = 1e9;
        return (colonia, gelmo, colonia.CriarInimigo("base:fundeiro", Em(20, 24))!);
    }

    private void Muro(int altura)
    {
        for (var y = Chao; y < Chao + altura; y++)
        for (var z = 0; z < 48; z++) _mundo.Definir(25, y, z, Base.Blocos.IndiceDe("base:pedra"));
    }

    private static void AteLancar(Colonia.Colonia colonia)
    {
        for (var i = 0; i < 100 && colonia.Pedras.Count == 0; i++) colonia.Tick();
        Assert.Single(colonia.Pedras);
    }

    private static void AteCair(Colonia.Colonia colonia)
    {
        for (var i = 0; i < 60 && colonia.Pedras.Count > 0; i++) colonia.Tick();
        Assert.Empty(colonia.Pedras);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(10)]
    [InlineData(12)]
    public void Pedrada_tira_20_de_quem_fica_parado_e_a_seguinte_vem_4_segundos_depois(int distancia)
    {
        var (colonia, gelmo, oco) = Criar(distancia);
        Assert.Equal((120f, 10f), (oco.Vida, oco.Dano));
        AteLancar(colonia);
        AteCair(colonia);
        Assert.InRange(gelmo.Vida, 80f, 80.5f);
        AteLancar(colonia);
        Assert.InRange(colonia.Agora, 5.0, 5.3);
        Assert.Equal(Em(20, 24), oco.Celula);
    }

    [Fact]
    public void Quem_sai_do_lugar_escapa()
    {
        var (colonia, gelmo, _) = Criar();
        AteLancar(colonia);
        gelmo.Celula = Em(30, 27);
        gelmo.Posicao = gelmo.PosicaoAnterior = gelmo.Celula.Centro;
        AteCair(colonia);
        Assert.Equal(100f, gelmo.Vida);
    }

    [Fact]
    public void Fora_do_alcance_nao_atira()
    {
        // A 16 blocos ele nem vê o Gelmo; a 14, vê e se aproxima até poder atirar.
        var (colonia, _, _) = Criar(16);
        for (var i = 0; i < 100; i++) { colonia.Tick(); Assert.Empty(colonia.Pedras); }
        var (perto, _, oco) = Criar(14);
        AteLancar(perto);
        Assert.True(oco.Celula.X > 20);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(4, false)]
    public void Muro_alto_esconde_o_Gelmo_e_por_cima_do_baixo_ele_atira(int altura, bool atira)
    {
        var (colonia, gelmo, _) = Criar(10, altura);
        var atirou = false;
        for (var i = 0; i < 60; i++) { colonia.Tick(); atirou |= colonia.Pedras.Count > 0; }
        Assert.Equal((atira, atira), (atirou, gelmo.Vida < 100f));
    }

    [Fact]
    public void Muro_no_caminho_segura_a_pedra_que_ja_saiu()
    {
        var (colonia, gelmo, _) = Criar();
        AteLancar(colonia);
        Muro(6);
        AteCair(colonia);
        Assert.Equal(100f, gelmo.Vida);
    }

    [Fact]
    public void Com_alguem_encostado_ele_bate_em_vez_de_atirar()
    {
        var (colonia, gelmo, _) = Criar(1);
        gelmo.Inimigo = colonia.Ocos[0];
        for (var i = 0; i < 40; i++) { colonia.Tick(); Assert.Empty(colonia.Pedras); }
        Assert.Equal(90f, gelmo.Vida, 0.5f);
    }

    [Fact]
    public void Partida_guarda_a_pedra_no_ar()
    {
        var (colonia, _, _) = Criar();
        AteLancar(colonia);
        for (var i = 0; i < 5; i++) colonia.Tick();
        var aberta = Partidas.Carregar(Partidas.Capturar(colonia, DateTimeOffset.UnixEpoch, ["base"], "Teste", null).Gravar(), Base.Tudo, ["base"]).Colonia;
        Assert.Equal(colonia.Pedras[0].Em(0f), aberta.Pedras[0].Em(0f));
        Assert.Equal(colonia.Pedras[0].DeQuem, aberta.Pedras[0].DeQuem);
        AteCair(aberta);
        Assert.InRange(aberta.Gelmos[0].Vida, 80f, 80.5f);
    }

    [Theory]
    [InlineData("\"dano\": 0, \"alcance\": 12, \"intervalo\": 4")]
    [InlineData("\"dano\": 20, \"alcance\": 12, \"intervalo\": 1")]
    [InlineData("\"dano\": 20, \"alcance\": 12, \"intervalo\": 4, \"solta\": 3")]
    public void Catalogo_recusa_pedrada_errada(string campos) => Assert.Throws<FormatException>(() =>
        new Catalogos().CarregarInimigos("base", $$"""[{ "id": "base:x", "nome": "X", "plural": "X", "vida": 1, "golpe": 1, "pedrada": { {{campos}} } }]"""));
}
