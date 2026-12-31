using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Regras da sentinela: carga, visão, limite e salvamento. O inimigo só serve de alvo; não há ondas nem Gelmos lutando.</summary>
public class SentinelaTestes
{
    private const int Chao = 8;
    private const string Sentinela = "base:sentinela", Ciano = "base:lasca_ciano", Verde = "base:lasca_verde";
    private readonly Mundo _mundo = new(64, 32, 64);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private Colonia.Colonia Criar()
    {
        for (var z = 0; z < 64; z++)
        for (var x = 0; x < 64; x++) _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0f, []), Base.Tudo);
        colonia.CriarPosto("base:coracao", Em(30, 40));
        return colonia;
    }

    /// <summary>Já montada e com as lascas dentro, sem precisar de Gelmos.</summary>
    private static Posto Pronta(Colonia.Colonia colonia, Celula onde, params string[] lascas)
    {
        var posto = colonia.CriarPosto(Sentinela, onde)!;
        colonia.CriarItem("base:lenha", onde, 4);
        var gelmo = colonia.CriarGelmo("A", onde with { X = onde.X + 2 });
        Assert.True(Ate(colonia, 60, () => posto.Pronto));
        Assert.True(Ate(colonia, 5, () => gelmo.Tarefa is null));
        posto.Lascas.AddRange(lascas);
        return posto;
    }

    private static bool Ate(Colonia.Colonia colonia, double segundos, Func<bool> pronto)
    {
        for (var i = 0; i < segundos * 20 && !pronto(); i++) colonia.Tick();
        return pronto();
    }

    [Fact]
    public void Gelmo_monta_e_recarrega_com_lascas_de_cores_diferentes()
    {
        var colonia = Criar();
        var posto = Pronta(colonia, Em(31, 30));
        Assert.True(Ate(colonia, 1, () => posto.Falta?.Tipo == Ciano));
        colonia.CriarItem(Ciano, Em(34, 30), 2);
        colonia.CriarItem(Verde, Em(28, 30), 3);
        Assert.True(Ate(colonia, 60, () => posto.Lascas.Count == 4));
        Assert.Equal(Verde, posto.Lascas.GroupBy(l => l).Select(g => (g.Key, g.Count())).Single(g => g.Key != Ciano).Key);
        Ate(colonia, 2, () => false);
        Assert.Null(posto.Falta);
        // O que não coube continua no mundo.
        Assert.Equal(1, colonia.Itens.Where(i => i.Tipo is Ciano or Verde).Sum(i => i.Quantidade));
    }

    [Fact]
    public void Atira_a_cada_um_segundo_e_meio_dentro_do_alcance_e_gasta_uma_lasca_a_cada_dez_tiros()
    {
        var colonia = Criar();
        var posto = Pronta(colonia, Em(31, 30), Ciano);
        var (tiros, distancias) = (new List<double>(), new List<float>());
        var oco = colonia.ChamarOco()!;
        colonia.Atirou += de =>
        {
            tiros.Add(colonia.Agora);
            distancias.Add(new Vector2(de.X - oco.Posicao.X, de.Z - oco.Posicao.Z).Length());
        };
        Assert.True(Ate(colonia, 40, () => tiros.Count == 3));
        Assert.InRange(distancias[0], 12.5f, 14f);
        Assert.All(tiros.Zip(tiros.Skip(1), (a, b) => b - a), d => Assert.InRange(d, 1.45, 1.6));
        Assert.True(Ate(colonia, 1.2, () => colonia.Flechas.Count == 0));
        Assert.Equal((130f, 3, 1), (oco.Vida, posto.Tiros, posto.Lascas.Count));

        posto.Tiros = 9;
        Assert.True(Ate(colonia, 5, () => posto.Lascas.Count == 0));
        var ate = tiros.Count;
        Ate(colonia, 4, () => false);
        Assert.Equal((ate, 0), (tiros.Count, posto.Tiros));
    }

    [Fact]
    public void Nao_atira_atraves_de_muro()
    {
        var colonia = Criar();
        var posto = Pronta(colonia, Em(31, 30), Ciano, Ciano);
        for (var x = 0; x < 64; x++)
        for (var y = Chao; y < Chao + 4; y++) _mundo.Definir(x, y, 26, Base.Blocos.IndiceDe("base:pedra_talhada"));
        var oco = colonia.ChamarOco()!;
        Assert.True(Ate(colonia, 40, () => Math.Abs(oco.Posicao.Z - 26f) < 4f));
        Ate(colonia, 1, () => false);
        Assert.Equal((0, 160f), (posto.Tiros, oco.Vida));
    }

    [Fact]
    public void A_arvore_mae_limita_quantas_existem_e_o_cristal_precisa_de_espaco()
    {
        var colonia = Criar();
        _mundo.Definir(20, Chao + 2, 20, Base.Blocos.IndiceDe("base:pedra_talhada"));
        Assert.Null(colonia.CriarPosto(Sentinela, Em(20, 20)));
        Assert.Equal(2, colonia.LimiteDe(Sentinela));
        Assert.Null(colonia.LimiteDe("base:cama"));
        var primeira = colonia.CriarPosto(Sentinela, Em(10, 10))!;
        Assert.NotNull(colonia.CriarPosto(Sentinela, Em(12, 10)));
        Assert.True(colonia.NoLimite(Sentinela));
        Assert.Null(colonia.CriarPosto(Sentinela, Em(14, 10)));
        colonia.RemoverPosto(primeira);
        Assert.NotNull(colonia.CriarPosto(Sentinela, Em(14, 10)));
    }

    [Fact]
    public void Desmontada_devolve_as_lascas_na_cor_que_entraram()
    {
        var colonia = Criar();
        colonia.RemoverPosto(Pronta(colonia, Em(31, 30), Ciano, Verde, Verde));
        int Ha(string tipo) => colonia.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);
        Assert.Equal((1, 2, 4), (Ha(Ciano), Ha(Verde), Ha("base:lenha")));
    }

    [Fact]
    public void Salvamento_guarda_a_carga_e_o_tiro_no_ar()
    {
        var colonia = Criar();
        var posto = Pronta(colonia, Em(31, 30), Ciano, Verde);
        posto.Tiros = 4;
        colonia.ChamarOco();
        Assert.True(Ate(colonia, 40, () => colonia.Flechas.Count == 1));
        var bytes = Partidas.Capturar(colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();
        var aberta = Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia;
        var de_volta = aberta.Postos.Single(p => p.Tipo.Id == Sentinela);
        Assert.Equal([Ciano, Verde], de_volta.Lascas);
        Assert.Equal((5, true), (de_volta.Tiros, aberta.Flechas.Single().Faisca));
        Assert.Equal(bytes, Partidas.Capturar(aberta, DateTimeOffset.UnixEpoch, ["base"]).Gravar());
        for (var i = 0; i < 40; i++) aberta.Tick();
        Assert.Empty(aberta.Flechas);
    }
}
