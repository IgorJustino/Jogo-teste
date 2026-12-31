using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Regras próprias do Colosso: três golpes derrubam um Gelmo, e o segundo o arremessa. Não mede equilíbrio.</summary>
public class ColossoTestes
{
    private const int Chao = 8;
    private readonly Mundo _mundo = new(48, 32, 48);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private Colonia.Colonia Criar()
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++) _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        return new Colonia.Colonia(new Navegacao(_mundo, 0f, []), Base.Tudo, []);
    }

    /// <summary>Um Gelmo a dois blocos do Colosso, até ele sair do chão.</summary>
    private static (Gelmo Gelmo, Celula De) AteVoar(Colonia.Colonia colonia)
    {
        var gelmo = colonia.CriarGelmo("A", Em(26, 24));
        var oco = colonia.CriarInimigo("base:colosso", Em(24, 24))!;
        Assert.Equal((600f, 34f), (oco.Vida, oco.Dano));
        for (var i = 0; i < 20 * 10; i++)
        {
            var antes = gelmo.Celula;
            colonia.Tick();
            if (gelmo.Voando) return (gelmo, antes);
        }
        throw new Exception("não arremessou");
    }

    [Fact]
    public void Arremessa_a_dois_de_altura_e_quatro_de_distancia_e_ele_cai_tonto()
    {
        var colonia = Criar();
        var (gelmo, de) = AteVoar(colonia);
        Assert.Equal(2, Math.Abs(de.X - 24));
        Assert.Equal(100f - 2 * 34f, gelmo.Vida, 0.5f);
        Assert.Equal(de with { X = de.X + 4 }, gelmo.Celula);
        var topo = 0f;
        for (var i = 0; i < 40 && gelmo.Voando; i++) { colonia.Tick(); topo = Math.Max(topo, gelmo.Posicao.Y - Chao); }
        Assert.InRange(topo, 1.95f, 2.01f);
        Assert.True(gelmo.Tonto);
        Assert.Equal(gelmo.Celula.Centro, gelmo.Posicao);
    }

    [Theory]
    [InlineData(4, 28)] // Alto: bate nele e cai antes.
    [InlineData(1, 30)] // Baixo: passa por cima.
    public void Muro_segura_o_voo_so_se_for_alto(int altura, int onde)
    {
        var colonia = Criar();
        for (var y = Chao; y < Chao + altura; y++)
        for (var z = 14; z < 34; z++) _mundo.Definir(29, y, z, Base.Blocos.IndiceDe("base:pedra"));
        Assert.Equal(onde, AteVoar(colonia).Gelmo.Celula.X);
    }

    [Fact]
    public void Terceiro_golpe_derruba_o_Gelmo_sem_armadura()
    {
        var colonia = Criar();
        var (gelmo, _) = AteVoar(colonia);
        for (var i = 0; i < 20 * 20 && !gelmo.Desmaiado; i++) colonia.Tick();
        Assert.True(gelmo.Desmaiado);
    }

    [Fact]
    public void Nao_alcanca_ninguem_do_outro_lado_de_um_muro()
    {
        var colonia = Criar();
        for (var y = Chao; y < Chao + 4; y++)
        for (var z = 0; z < 48; z++) _mundo.Definir(25, y, z, Base.Blocos.IndiceDe("base:pedra"));
        var gelmo = colonia.CriarGelmo("A", Em(26, 24));
        colonia.CriarInimigo("base:colosso", Em(24, 24));
        for (var i = 0; i < 20 * 6; i++) colonia.Tick();
        Assert.Equal(100f, gelmo.Vida);
    }

    [Fact]
    public void Partida_salva_no_meio_do_voo_abre_com_ele_no_chao_e_o_Colosso_de_pe()
    {
        var colonia = Criar();
        var (gelmo, _) = AteVoar(colonia);
        for (var i = 0; i < 8; i++) colonia.Tick();
        var aberta = Partidas.Carregar(Partidas.Capturar(colonia, DateTimeOffset.UnixEpoch, ["base"], "Teste", null).Gravar(), Base.Tudo, ["base"]).Colonia;
        Assert.Equal("base:colosso", aberta.Ocos[0].Tipo.Id);
        for (var i = 0; i < 30; i++) aberta.Tick();
        Assert.False(aberta.Gelmos[0].Caindo);
        Assert.Equal(Chao, aberta.Gelmos[0].Posicao.Y, 0.01f);
    }

    [Fact]
    public void Abre_a_porta_que_fecha_o_unico_caminho()
    {
        var colonia = Criar();
        colonia.ConstrucaoInstantanea = true;
        colonia.CriarPosto("base:coracao", Em(23, 38));
        var porta = colonia.CriarPosto("base:porta_madeira", Em(24, 29))!;
        colonia.Tick();
        for (var y = Chao; y < Chao + 5; y++)
        for (var x = 0; x < 48; x++)
            if (!porta.NoVao(Em(x, 30, y))) _mundo.Definir(x, y, 30, Base.Blocos.IndiceDe("base:pedra"));
        var oco = colonia.CriarInimigo("base:colosso", Em(24, 20))!;
        for (var i = 0; i < 20 * 60 && !oco.Arrancando; i++) colonia.Tick();
        Assert.True(oco.Arrancando);
        Assert.DoesNotContain(porta, colonia.Postos);
    }

    [Theory]
    [InlineData("\"corpo\": 3")]
    [InlineData("\"intervalo\": 0")]
    [InlineData("\"arremesso\": { \"altura\": 2, \"distancia\": 0 }")]
    public void Catalogo_recusa_numeros_errados(string campo) => Assert.Throws<FormatException>(() =>
        new Catalogos().CarregarInimigos("base", $$"""[{ "id": "base:x", "nome": "X", "plural": "X", "vida": 1, "golpe": 1, {{campo}} }]"""));
}
