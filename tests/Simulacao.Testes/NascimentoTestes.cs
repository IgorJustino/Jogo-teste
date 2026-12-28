using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class NascimentoTestes
{
    private const int Chao = 8;
    private const string Batata = "base:batata_geodo";
    private const string Lasca = "base:lasca_coracao";

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private static (Mundo, Colonia.Colonia) Criar(int gelmos = 2)
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo, 0, []), Base.Tudo);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(3 + i, 3));
        return (mundo, colonia);
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    /// <summary>Marca o posto, deixa o material dele por perto e espera a montagem.</summary>
    private static Posto Montar(Colonia.Colonia colonia, string tipo, Celula canto)
    {
        var posto = colonia.CriarPosto(tipo, canto)!;
        foreach (var (item, quantos) in posto.Tipo.Custo!) colonia.CriarItem(item, canto with { Z = canto.Z + 3 }, quantos);
        for (var i = 0; i < 120 * 20 && !posto.Pronto; i++) colonia.Tick();
        Assert.True(posto.Pronto);
        return posto;
    }

    private static void PorIngredientes(Colonia.Colonia colonia, int vezes)
    {
        colonia.CriarItem(Colonia.Colonia.Cascalho, Em(20, 20), 4 * vezes);
        for (var i = 0; i < vezes; i++) colonia.CriarItem(Lasca, Em(24, 20 + i));
    }

    [Fact]
    public void Com_cama_comida_e_lasca_nasce_um_gelmo_e_para_quando_as_camas_acabam()
    {
        var (_, colonia) = Criar();
        var nascidos = new List<Gelmo>();
        colonia.GelmoNasceu += nascidos.Add;
        var forja = Montar(colonia, "base:forja", Em(10, 10));
        for (var i = 0; i < 3; i++) Montar(colonia, "base:cama", Em(4 + i * 2, 16));
        PorIngredientes(colonia, 3);
        colonia.CriarItem(Batata, Em(16, 20), 16);
        Passar(colonia, 120);

        var novo = Assert.Single(nascidos);
        Assert.Equal(3, colonia.Gelmos.Count);
        Assert.Equal(12, colonia.Comida);
        Assert.Equal(Motivo.FaltaCama, forja.Impedimento);

        // O novo trabalha como os outros.
        colonia.OrdenarIr([novo], Em(28, 28));
        Passar(colonia, 30);
        Assert.Equal(Em(28, 28), novo.Celula);

        // Mais uma cama, mais um.
        Montar(colonia, "base:cama", Em(12, 16));
        Passar(colonia, 120);
        Assert.Equal(4, colonia.Gelmos.Count);
        Assert.Equal(4, colonia.Gelmos.Select(g => g.Nome).Distinct().Count());
    }

    [Fact]
    public void Sem_cama_a_forja_avisa_e_nao_recebe_material()
    {
        var (_, colonia) = Criar();
        var forja = Montar(colonia, "base:forja", Em(10, 10));
        PorIngredientes(colonia, 1);
        colonia.CriarItem(Batata, Em(16, 20), 16);
        Passar(colonia, 60);
        Assert.Equal(Motivo.FaltaCama, forja.Impedimento);
        Assert.All(forja.Entradas, c => Assert.Null(colonia.ItemEm(c)));
        Assert.Empty(colonia.Tarefas);
    }

    [Fact]
    public void Com_pouca_comida_ninguem_nasce_e_a_batata_da_forja_pode_ser_comida()
    {
        var (_, colonia) = Criar();
        var forja = Montar(colonia, "base:forja", Em(10, 10));
        for (var i = 0; i < 3; i++) Montar(colonia, "base:cama", Em(4 + i * 2, 16));
        // São 4 da receita e 3 de sobra: com 6 não dá.
        colonia.CriarItem(Batata, forja.Entradas[0], 6);
        PorIngredientes(colonia, 1);
        Passar(colonia, 60);
        Assert.Equal(Motivo.PoucaComida, forja.Impedimento);
        Assert.Equal(2, colonia.Gelmos.Count);

        Passar(colonia, 900);
        Assert.True(colonia.Comida < 6);
        Assert.All(colonia.Gelmos, g => Assert.False(g.ComFome));
    }

    [Fact]
    public void Duas_forjas_nao_disputam_a_mesma_cama()
    {
        var (_, colonia) = Criar(4);
        Montar(colonia, "base:forja", Em(10, 10));
        Montar(colonia, "base:forja", Em(16, 10));
        for (var i = 0; i < 5; i++) Montar(colonia, "base:cama", Em(2 + i * 2, 16));
        PorIngredientes(colonia, 2);
        colonia.CriarItem(Batata, Em(16, 20), 40);
        Passar(colonia, 200);
        Assert.Equal(5, colonia.Gelmos.Count);
    }

    [Fact]
    public void O_coracao_solta_lascas_ate_encher_e_nao_pode_ser_desmontado()
    {
        var (_, colonia) = Criar();
        var coracao = colonia.CriarPosto("base:coracao", Em(10, 10))!;
        Passar(colonia, 239);
        Assert.Null(colonia.ItemEm(coracao.Saidas[0]));
        Passar(colonia, 2);
        Assert.Equal(1, colonia.ItemEm(coracao.Saidas[0])!.Quantidade);
        Passar(colonia, 1000);
        Assert.Equal(2, colonia.Itens.Where(i => i.Tipo == Lasca).Sum(i => i.Quantidade));

        colonia.RemoverPosto(coracao);
        Assert.Contains(coracao, colonia.Postos);
    }

    [Fact]
    public void O_chao_do_coracao_nao_se_cava_e_se_ceder_ele_se_assenta_ao_lado()
    {
        var (mundo, colonia) = Criar();
        var coracao = colonia.CriarPosto("base:coracao", Em(10, 10))!;
        foreach (var lugar in (Celula[])[Em(11, 11, Chao - 1), Em(11, 12, Chao - 1)])
        {
            colonia.PedirCavar(lugar);
            Passar(colonia, 20);
            Assert.Equal(Motivo.PlantaEmCima, Assert.Single(colonia.Tarefas).Motivo);
            colonia.Cancelar(colonia.Tarefas[0]);
        }

        mundo.Definir(11, Chao - 1, 11, CatalogoBlocos.Ar);
        Passar(colonia, 2);
        var novo = Assert.Single(colonia.Postos);
        Assert.Equal("base:coracao", novo.Tipo.Id);
        Assert.NotEqual(coracao.Canto, novo.Canto);
        Assert.True(novo.Pronto);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void A_partida_comeca_com_o_coracao_e_uma_lasca(int semente)
    {
        var colonia = InicioDeJogo.Criar(GeradorTerreno.Gerar(Base.Blocos, semente), Base.Tudo);
        var coracao = Assert.Single(colonia.Postos);
        Assert.Equal("base:coracao", coracao.Tipo.Id);
        Assert.Equal(1, colonia.ItemEm(coracao.Saidas[0])!.Quantidade);
    }
}
