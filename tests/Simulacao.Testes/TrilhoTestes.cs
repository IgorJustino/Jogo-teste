using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class TrilhoTestes
{
    private const int Chao = 8;
    private const string Ferro = "base:trilho_ferro", Cobre = "base:trilho_cobre";
    private readonly Mundo _mundo = new(48, 32, 48);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    /// <summary>Terra plana; altura diz os degraus.</summary>
    private Colonia.Colonia Criar(Func<int, int, int>? altura = null, int gelmos = 1)
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++) _mundo.PreencherColuna(x, z, 0, altura?.Invoke(x, z) ?? Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0f, []), Base.Tudo, []);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(5 + i, 5));
        return colonia;
    }

    private static void Passar(Colonia.Colonia colonia, float segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static int Total(Colonia.Colonia colonia, string tipo) => colonia.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);

    private static (FormaDoTrilho, int) Forma(Colonia.Colonia colonia, Celula c) => Colonia.Colonia.FormaEm(c, colonia.NoTrilho);

    [Fact]
    public void Arrastado_em_L_monta_retas_e_uma_curva_e_gasta_um_item_por_bloco()
    {
        var colonia = Criar();
        colonia.CriarItem(Ferro, Em(6, 8), 16);
        var plano = colonia.PlanejarTrilho(Em(10, 10), Em(15, 13));
        Assert.Equal(ProblemaDeTrilho.Nenhum, plano.Problema);
        Assert.Equal(9, colonia.PedirTrilho(Ferro, plano));
        Assert.Equal(3, colonia.Postos.Count);
        // Um lugar marcado não aceita bloco, plantio nem outro posto.
        Assert.Null(colonia.PedirConstruir(Em(12, 10)));
        Assert.Null(colonia.CriarPosto("base:estrado", Em(12, 10)));

        Passar(colonia, 90);
        Assert.Empty(colonia.Postos);
        Assert.Equal(plano.Celulas.ToHashSet(), colonia.Trilhos.Keys.ToHashSet());
        Assert.Equal(7, Total(colonia, Ferro));
        Assert.Equal((FormaDoTrilho.Reto, 0), Forma(colonia, Em(12, 10)));
        // Entra por -X e sai por +Z.
        Assert.Equal((FormaDoTrilho.Curva, 1), Forma(colonia, Em(15, 10)));
        Assert.Equal((FormaDoTrilho.Reto, 1), Forma(colonia, Em(15, 12)));
        Assert.Equal((FormaDoTrilho.Reto, 1), Forma(colonia, Em(15, 13)));
        // Por cima do que já existe, não gasta de novo.
        Assert.Equal(1, colonia.PedirTrilho(Cobre, colonia.PlanejarTrilho(Em(10, 10), Em(9, 10))));
    }

    [Fact]
    public void Acompanha_o_chao_para_cima_e_para_baixo()
    {
        var colonia = Criar((x, _) => x is >= 14 and < 20 ? Chao + 1 : Chao);
        var plano = colonia.PlanejarTrilho(Em(10, 10), Em(24, 10));
        Assert.Equal(ProblemaDeTrilho.Nenhum, plano.Problema);
        Assert.Equal(15, colonia.PedirTrilho(Ferro, plano));
        Assert.Equal((FormaDoTrilho.Subida, 0), Forma(colonia, Em(13, 10)));
        Assert.Equal((FormaDoTrilho.Reto, 0), Forma(colonia, Em(14, 10, Chao + 1)));
        // Do outro lado, a peça inclinada é a de baixo, virada para trás.
        Assert.Equal((FormaDoTrilho.Subida, 2), Forma(colonia, Em(20, 10)));
    }

    [Fact]
    public void Diz_por_que_nao_da()
    {
        var colonia = Criar((x, z) => x == 20 ? Chao + 2 : x == 30 && z == 10 ? Chao - 1 : Chao);
        var alto = colonia.PlanejarTrilho(Em(10, 10), Em(22, 10));
        Assert.Equal((ProblemaDeTrilho.DegrauAlto, 10), (alto.Problema, alto.Celulas.Count));
        Assert.Equal(0, colonia.PedirTrilho(Ferro, alto));
        // Um buraco de um bloco subiria para os dois lados.
        Assert.Equal(ProblemaDeTrilho.CurvaNaSubida, colonia.PlanejarTrilho(Em(26, 10), Em(34, 10)).Problema);
        colonia.CriarPosto("base:estrado", Em(12, 20));
        Assert.Equal(ProblemaDeTrilho.Obstruido, colonia.PlanejarTrilho(Em(10, 20), Em(16, 20)).Problema);
    }

    [Fact]
    public void Escolhe_a_quina_que_nao_cai_na_subida()
    {
        // Indo primeiro em X, a curva cairia no pé do degrau; indo primeiro em Z, não.
        var colonia = Criar((x, z) => x is >= 14 and <= 18 && z >= 12 && z < 14 ? Chao + 1 : Chao);
        var plano = colonia.PlanejarTrilho(Em(8, 11), Em(16, 13));
        Assert.Equal(ProblemaDeTrilho.Nenhum, plano.Problema);
        Assert.Equal(Em(8, 13), plano.Celulas[2]);
    }

    [Fact]
    public void Desfeito_ou_sem_chao_devolve_o_item()
    {
        var colonia = Criar();
        colonia.CriarItem(Cobre, Em(6, 8), 4);
        colonia.PedirTrilho(Cobre, colonia.PlanejarTrilho(Em(10, 10), Em(13, 10)));
        Passar(colonia, 40);
        Assert.Equal(4, colonia.Trilhos.Count);
        Assert.Equal(0, Total(colonia, Cobre));
        Assert.True(colonia.RemoverTrilho(Em(10, 10)));
        Assert.False(colonia.RemoverTrilho(Em(10, 10)));
        _mundo.Definir(13, Chao - 1, 10, CatalogoBlocos.Ar);
        Passar(colonia, 1);
        Assert.Equal(2, colonia.Trilhos.Count);
        Assert.Equal(2, Total(colonia, Cobre));
        // Os itens soltos não ficam em cima do trilho.
        Assert.DoesNotContain(colonia.Itens, i => colonia.Trilhos.ContainsKey(i.Celula));
    }

    [Fact]
    public void Lugar_perdido_durante_a_obra_nao_trava_nem_some_com_o_item()
    {
        var colonia = Criar();
        colonia.PedirTrilho(Ferro, colonia.PlanejarTrilho(Em(10, 10), Em(13, 10)));
        _mundo.Definir(12, Chao - 1, 10, CatalogoBlocos.Ar);
        colonia.CriarItem(Ferro, Em(6, 8), 4);
        Passar(colonia, 40);
        Assert.Empty(colonia.Postos);
        Assert.Equal(3, colonia.Trilhos.Count);
        Assert.Equal(1, Total(colonia, Ferro));
    }

    [Fact]
    public void Com_poucos_trilhos_completa_um_trecho_por_vez()
    {
        var colonia = Criar(gelmos: 4);
        for (var i = 0; i < 6; i++) colonia.CriarItem(Ferro, Em(6 + i * 3, 30), 1);
        colonia.PedirTrilho(Ferro, colonia.PlanejarTrilho(Em(10, 10), Em(33, 10)));
        Passar(colonia, 90);
        Assert.Equal(4, colonia.Trilhos.Count);
        Assert.Single(colonia.Itens.Where(i => i.Celula.Z == 10));
        // O urgente passa na frente do que já tinha começado.
        var ultimo = colonia.Postos[^1];
        colonia.DefinirUrgencia(ultimo, true);
        colonia.CriarItem(Ferro, Em(20, 30), 4);
        Passar(colonia, 60);
        Assert.DoesNotContain(ultimo, colonia.Postos);
        Assert.Equal(8, colonia.Trilhos.Count);
    }

    [Fact]
    public void A_forja_faz_quatro_com_uma_barra_e_uma_tabua()
    {
        foreach (var (trilho, barra) in new[] { (Ferro, "base:barra_ferro"), (Cobre, "base:barra_cobre") })
        {
            var receita = Assert.Single(Base.Tudo.Postos["base:armeiro"].Opcoes, r => r.Sai == trilho);
            Assert.Equal(4, receita.Quantidade);
            Assert.Equal([(barra, 1), ("base:tabua", 1)], receita.Entra.Select(e => (e.Key, e.Value)));
        }
        var colonia = Criar();
        colonia.ConstrucaoInstantanea = true;
        var forja = colonia.CriarPosto("base:armeiro", Em(10, 10))!;
        Passar(colonia, 1);
        colonia.CriarItem("base:barra_ferro", Em(6, 8), 1);
        colonia.CriarItem("base:tabua", Em(6, 9), 1);
        colonia.Encomendar(forja, forja.Tipo.Opcoes.ToList().FindIndex(r => r.Sai == Ferro));
        colonia.PedirTrilho(Ferro, colonia.PlanejarTrilho(Em(20, 10), Em(23, 10)));
        colonia.ConstrucaoInstantanea = false;
        // Da forja, os trilhos vão direto para a obra que os espera.
        Passar(colonia, 90);
        Assert.Equal(4, colonia.Trilhos.Count);
        Assert.Equal((0, 0, 0), (Total(colonia, "base:barra_ferro"), Total(colonia, "base:tabua"), Total(colonia, Ferro)));
    }

    [Fact]
    public void Salva_o_trilho_pronto_e_o_que_falta()
    {
        var colonia = Criar();
        colonia.CriarItem(Ferro, Em(6, 8), 4);
        colonia.PedirTrilho(Ferro, colonia.PlanejarTrilho(Em(10, 10), Em(15, 10)));
        Passar(colonia, 40);
        Assert.Equal((4, 1), (colonia.Trilhos.Count, colonia.Postos.Count));
        var carregada = IdaEVolta(colonia);
        Assert.Equal(colonia.Trilhos.OrderBy(t => t.Key.X), carregada.Trilhos.OrderBy(t => t.Key.X));
        Assert.True(carregada.NoTrilho(Em(15, 10)));
        carregada.CriarItem(Ferro, Em(6, 8), 2);
        Passar(carregada, 40);
        Assert.Equal((6, 0), (carregada.Trilhos.Count, carregada.Postos.Count));
    }

    [Fact]
    public void Construir_na_hora_vale_para_o_trilho()
    {
        var colonia = Criar();
        colonia.ConstrucaoInstantanea = true;
        colonia.PedirTrilho(Ferro, colonia.PlanejarTrilho(Em(10, 10), Em(19, 10)));
        Passar(colonia, 1);
        Assert.Equal(10, colonia.Trilhos.Count);
    }

    private static Colonia.Colonia IdaEVolta(Colonia.Colonia colonia)
    {
        var bytes = Partidas.Capturar(colonia, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), ["base"], "Teste").Gravar();
        return Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia;
    }
}
