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
        colonia.CriarItem(Colonia.Colonia.Cascalho, Em(20, 20), 25 * vezes);
        for (var i = 0; i < vezes; i++) colonia.CriarItem(Lasca, Em(24, 20 + i));
    }

    /// <summary>Longe do caminho dos Gelmos, mas perto o bastante para um casulo em (10, 10).</summary>
    private static Posto PorArvore(Colonia.Colonia colonia) => colonia.CriarPosto("base:coracao", Em(12, 5))!;

    /// <summary>Uma colônia de 2 Gelmos e 3 camas, com um casulo acabado de plantar.</summary>
    private static (Mundo Mundo, Colonia.Colonia Colonia, Posto Casulo, Posto Arvore) Plantado(int camas = 3)
    {
        var (mundo, colonia) = Criar();
        var arvore = PorArvore(colonia);
        var casulo = Montar(colonia, "base:casulo", Em(10, 10));
        for (var i = 0; i < camas; i++) Montar(colonia, "base:cama", Em(4 + i * 2, 16));
        colonia.CriarItem(Colonia.Colonia.Cascalho, Em(20, 20), 12);
        colonia.CriarItem(Lasca, Em(22, 20));
        colonia.CriarItem(Batata, Em(16, 20), 16);
        Plantar(colonia, casulo);
        return (mundo, colonia, casulo, arvore);
    }

    private static void Plantar(Colonia.Colonia colonia, Posto casulo)
    {
        for (var i = 0; i < 90 * 20 && casulo.Crescido is null; i++) colonia.Tick();
        Assert.NotNull(casulo.Crescido);
    }

    private static int Quanto(Colonia.Colonia colonia, string tipo) => colonia.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);

    [Fact]
    public void O_casulo_cresce_sozinho_por_quatro_minutos_e_abre()
    {
        var (_, colonia, casulo, _) = Plantado();
        Assert.Equal(12, colonia.Comida);
        Assert.Equal((0, 0), (Quanto(colonia, Colonia.Colonia.Cascalho), Quanto(colonia, Lasca)));
        Passar(colonia, 120);
        Assert.Equal(Motivo.Crescendo, casulo.Impedimento);
        Assert.InRange(casulo.Crescimento, 0.49f, 0.51f);
        Passar(colonia, 119);
        Assert.Equal(2, colonia.Gelmos.Count);
        Passar(colonia, 2);
        Assert.Equal(3, colonia.Gelmos.Count);
        Assert.Null(casulo.Crescido);
        Assert.InRange(colonia.Gelmos[2].Saciedade, 69f, 70f);
    }

    [Fact]
    public void Sem_cama_na_hora_de_abrir_ele_espera_fechado()
    {
        var (_, colonia, casulo, _) = Plantado();
        colonia.RemoverPosto(colonia.Postos.First(p => p.Tipo.Cama));
        Passar(colonia, 300);
        Assert.Equal((2, 1f, Motivo.FaltaCama), (colonia.Gelmos.Count, casulo.Crescimento, casulo.Impedimento));
        Montar(colonia, "base:cama", Em(14, 16));
        Passar(colonia, 1);
        Assert.Equal(3, colonia.Gelmos.Count);
    }

    [Fact]
    public void Quem_cresce_ja_reserva_a_cama()
    {
        var (_, colonia, casulo, _) = Plantado();
        var outro = Montar(colonia, "base:casulo", Em(16, 10));
        PorIngredientes(colonia, 1);
        Passar(colonia, 40);
        Assert.NotNull(casulo.Crescido);
        Assert.Equal((null, Motivo.FaltaCama), (outro.Crescido, outro.Impedimento));
    }

    [Fact]
    public void Se_a_comida_acaba_o_que_ja_foi_plantado_continua()
    {
        var (_, colonia, _, _) = Plantado();
        foreach (var monte in colonia.Itens.Where(i => i.Tipo == Batata).ToArray()) monte.Quantidade = 0;
        Passar(colonia, 241);
        Assert.Equal(3, colonia.Gelmos.Count);
    }

    [Fact]
    public void Sem_o_Coracao_o_crescimento_para_e_continua_de_onde_estava()
    {
        var (_, colonia, casulo, arvore) = Plantado();
        Passar(colonia, 30);
        arvore.SemCristal = true;
        Passar(colonia, 200);
        Assert.InRange(casulo.Crescido!.Value, 29f, 31f);
        Assert.Equal(Motivo.ArvoreSemSemente, casulo.Impedimento);
        arvore.SemCristal = false;
        Passar(colonia, 212);
        Assert.Equal(3, colonia.Gelmos.Count);
    }

    [Fact]
    public void Desmontar_devolve_o_custo_e_o_que_foi_plantado()
    {
        var (_, colonia, casulo, _) = Plantado();
        Passar(colonia, 30);
        colonia.RemoverPosto(casulo);
        Assert.Equal((2, 20, 16, 12, 1), (Quanto(colonia, "base:lenha"), Quanto(colonia, "base:fibra"), Quanto(colonia, Batata), Quanto(colonia, Colonia.Colonia.Cascalho), Quanto(colonia, Lasca)));
        Passar(colonia, 250);
        Assert.Equal(2, colonia.Gelmos.Count);
    }

    [Fact]
    public void Se_o_chao_cede_volta_metade_com_a_semente_e_se_a_arvore_muda_ele_continua()
    {
        var (mundo, colonia, casulo, arvore) = Plantado();
        mundo.Definir(arvore.Canto.X + 1, Chao - 1, arvore.Canto.Z + 1, CatalogoBlocos.Ar);
        Passar(colonia, 30);
        Assert.InRange(casulo.Crescido!.Value, 29f, 31f);
        mundo.Definir(casulo.Canto.X, Chao - 1, casulo.Canto.Z, CatalogoBlocos.Ar);
        Passar(colonia, 1);
        Assert.DoesNotContain(casulo, colonia.Postos);
        Assert.Equal((14, 6, 1), (Quanto(colonia, Batata), Quanto(colonia, Colonia.Colonia.Cascalho), Quanto(colonia, Lasca)));
    }

    [Fact]
    public void O_casulo_so_pode_ser_marcado_perto_da_arvore()
    {
        var (_, colonia) = Criar();
        Assert.Null(colonia.CriarPosto("base:casulo", Em(10, 10)));
        colonia.CriarPosto("base:coracao", Em(10, 10));
        // A árvore ocupa de 10 a 12: com 8 blocos livres no meio, o casulo começa no 21.
        Assert.Equal(8, colonia.LongeDe("base:casulo", Em(22, 10))!.Distancia);
        Assert.Null(colonia.CriarPosto("base:casulo", Em(22, 10)));
        Assert.Null(colonia.LongeDe("base:casulo", Em(21, 10)));
        Assert.NotNull(colonia.CriarPosto("base:casulo", Em(21, 10)));
        Assert.Null(colonia.LongeDe("base:cama", Em(30, 30)));
    }

    [Fact]
    public void Com_cama_comida_e_semente_nasce_um_gelmo_e_para_quando_as_camas_acabam()
    {
        var (_, colonia) = Criar();
        var nascidos = new List<Gelmo>();
        colonia.GelmoNasceu += nascidos.Add;
        PorArvore(colonia);
        var casulo = Montar(colonia, "base:casulo", Em(10, 10));
        for (var i = 0; i < 3; i++) Montar(colonia, "base:cama", Em(4 + i * 2, 16));
        PorIngredientes(colonia, 3);
        colonia.CriarItem(Batata, Em(16, 20), 16);
        Passar(colonia, 340);

        var novo = Assert.Single(nascidos);
        Assert.Equal(3, colonia.Gelmos.Count);
        Assert.Equal(12, colonia.Comida);
        Assert.Equal(Motivo.FaltaCama, casulo.Impedimento);

        // O novo trabalha como os outros.
        colonia.OrdenarIr([novo], Em(28, 28));
        Passar(colonia, 30);
        Assert.Equal(Em(28, 28), novo.Celula);

        // Mais uma cama, mais um.
        Montar(colonia, "base:cama", Em(12, 16));
        Passar(colonia, 340);
        Assert.Equal(4, colonia.Gelmos.Count);
        Assert.Equal(4, colonia.Gelmos.Select(g => g.Nome).Distinct().Count());
    }

    [Fact]
    public void Sem_cama_o_casulo_avisa_e_nao_recebe_material()
    {
        var (_, colonia) = Criar();
        PorArvore(colonia);
        var casulo = Montar(colonia, "base:casulo", Em(10, 10));
        PorIngredientes(colonia, 1);
        colonia.CriarItem(Batata, Em(16, 20), 16);
        Passar(colonia, 60);
        Assert.Equal(Motivo.FaltaCama, casulo.Impedimento);
        Assert.All(casulo.Entradas, c => Assert.Null(colonia.ItemEm(c)));
        Assert.Empty(colonia.Tarefas);
    }

    [Fact]
    public void Com_pouca_comida_ninguem_nasce_e_a_batata_do_casulo_pode_ser_comida()
    {
        var (_, colonia) = Criar();
        PorArvore(colonia);
        var casulo = Montar(colonia, "base:casulo", Em(10, 10));
        for (var i = 0; i < 3; i++) Montar(colonia, "base:cama", Em(4 + i * 2, 16));
        // São 4 da receita e 3 de sobra: com 6 não dá.
        colonia.CriarItem(Batata, casulo.Entradas[0], 6);
        PorIngredientes(colonia, 1);
        Passar(colonia, 60);
        Assert.Equal(Motivo.PoucaComida, casulo.Impedimento);
        Assert.Equal(2, colonia.Gelmos.Count);

        Passar(colonia, 900);
        Assert.True(colonia.Comida < 6);
        Assert.All(colonia.Gelmos, g => Assert.False(g.ComFome));
    }

    [Fact]
    public void Dois_casulos_nao_disputam_a_mesma_cama()
    {
        var (_, colonia) = Criar(4);
        PorArvore(colonia);
        Montar(colonia, "base:casulo", Em(10, 10));
        Montar(colonia, "base:casulo", Em(16, 10));
        for (var i = 0; i < 5; i++) Montar(colonia, "base:cama", Em(2 + i * 2, 16));
        PorIngredientes(colonia, 2);
        colonia.CriarItem(Batata, Em(16, 20), 40);
        Passar(colonia, 440);
        Assert.Equal(5, colonia.Gelmos.Count);
    }

    [Fact]
    public void O_coracao_solta_sementes_ate_encher_e_nao_pode_ser_desmontado()
    {
        var (_, colonia) = Criar();
        var coracao = colonia.CriarPosto("base:coracao", Em(10, 10))!;
        Passar(colonia, 719);
        Assert.Null(colonia.ItemEm(coracao.Saidas[0]));
        Passar(colonia, 2);
        Assert.Equal(1, colonia.ItemEm(coracao.Saidas[0])!.Quantidade);
        Passar(colonia, 2000);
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
    public void A_partida_comeca_com_o_coracao_e_uma_semente(int semente)
    {
        var colonia = InicioDeJogo.Criar(GeradorTerreno.Gerar(Base.Blocos, semente), Base.Tudo);
        var coracao = Assert.Single(colonia.Postos, p => p.Enxame is null);
        Assert.Equal("base:coracao", coracao.Tipo.Id);
        Assert.Equal(1, colonia.ItemEm(coracao.Saidas[0])!.Quantidade);
    }

    [Fact]
    public void Arvore_no_limite_nao_deixa_plantar_ate_crescer()
    {
        var (_, colonia) = Criar(10);
        PorArvore(colonia);
        colonia.IniciarCalendario();
        var casulo = Montar(colonia, "base:casulo", Em(10, 10));
        for (var i = 0; i < 11; i++) Montar(colonia, "base:cama", Em(2 + i * 2, 24));
        PorIngredientes(colonia, 1);
        for (var i = 0; i < 8; i++) colonia.CriarItem(Batata, Em(12 + i, 20), 8);
        Passar(colonia, 60);
        Assert.Null(casulo.Crescido);
        Assert.Equal(Motivo.ArvorePequena, casulo.Impedimento);
        while (colonia.OndasVencidas < 8) colonia.PularParaProximoEntardecer();
        Assert.Equal(15, colonia.LimiteDeGelmos);
        Plantar(colonia, casulo);
    }
}
