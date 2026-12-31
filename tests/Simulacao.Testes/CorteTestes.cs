using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class CorteTestes
{
    private const int Chao = 8;
    private const string Lenha = "base:lenha";

    private readonly Mundo _mundo = new(32, 32, 32);

    private Colonia.Colonia Criar(int gelmos, params Planta[] plantas)
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:grama"));
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, plantas), Base.Tudo, plantas);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("M" + i, Em(3 + i, 3));
        return colonia;
    }

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);
    private static Planta Arvore(string tipo) => new(tipo, 10.5f, Chao, 10.5f, 0, 1f);

    private static void Ate(Colonia.Colonia colonia, Func<bool> pronto, double segundos = 60)
    {
        for (var i = 0; i < segundos * 20 && !pronto(); i++) colonia.Tick();
        Assert.True(pronto());
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    [Theory]
    [InlineData("base:carvalho", 2)]
    [InlineData("base:pinheiro", 3)]
    public void Arvore_cai_no_terceiro_golpe_solta_as_toras_e_deixa_o_toco(string tipo, int toras)
    {
        var colonia = Criar(1, Arvore(tipo));
        var gelmo = colonia.Gelmos[0];
        var golpes = new List<double>();
        (Item Item, (int X, int Z) Rumo, double Quando)? queda = null;
        colonia.ArvoreGolpeada += (_, _) => golpes.Add(colonia.Agora);
        colonia.ArvoreDerrubada += (p, item, rumo) => { Assert.Equal(tipo, p.Tipo); queda = (item, rumo, colonia.Agora); };
        Assert.Null(colonia.PedirColeta(Em(10, 10), "minerar"));
        Assert.NotNull(colonia.PedirColeta(Em(10, 10), "cortar"));
        Ate(colonia, () => gelmo.Trabalhando);
        var comeco = colonia.Agora;
        Ate(colonia, () => queda is not null);

        // Acerta aos 0,42 s de cada golpe, com a folga de um tick.
        Assert.Equal(2, golpes.Count);
        Assert.InRange(golpes[0] - comeco, 0.3, 0.46);
        Assert.InRange(golpes[1] - golpes[0], 0.94, 1.06);
        Assert.InRange(queda!.Value.Quando - golpes[1], 0.94, 1.06);

        var (caido, rumoDaQueda, _) = queda.Value;
        Assert.Equal(toras, caido.Quantidade);
        // Cai para o lado oposto ao de quem cortou.
        Assert.Equal((Math.Sign(10 - gelmo.Celula.X), Math.Sign(10 - gelmo.Celula.Z)), rumoDaQueda);
        Assert.Equal(Em(10 + rumoDaQueda.X * toras, 10 + rumoDaQueda.Z * toras), caido.Celula);

        Assert.True(colonia.TocoEm(Em(10, 10)));
        Assert.Null(colonia.VidaDaArvore(Em(10, 10)));
        Assert.Null(colonia.PedirPlantio(Em(10, 10), "base:carvalho"));
        Assert.NotNull(colonia.PedirColeta(Em(10, 10), "cortar"));
        Passar(colonia, 20);
        Assert.False(colonia.TocoEm(Em(10, 10)));
        Assert.Equal(toras, colonia.Itens.Where(i => i.Tipo == Lenha).Sum(i => i.Quantidade));
        Assert.NotNull(colonia.PedirPlantio(Em(10, 10), "base:carvalho"));
    }

    [Fact]
    public void Arvore_largada_se_recupera_depois_de_vinte_segundos()
    {
        var colonia = Criar(1, Arvore("base:carvalho"));
        var tarefa = colonia.PedirColeta(Em(10, 10))!;
        Ate(colonia, () => colonia.VidaDaArvore(Em(10, 10)) == 60f);
        colonia.Cancelar(tarefa);
        Passar(colonia, 19.5);
        Assert.Equal(60f, colonia.VidaDaArvore(Em(10, 10)));
        Passar(colonia, 1);
        Assert.Equal(120f, colonia.VidaDaArvore(Em(10, 10)));
        Passar(colonia, 2);
        Assert.Equal(180f, colonia.VidaDaArvore(Em(10, 10)));
        Passar(colonia, 10);
        Assert.Equal(180f, colonia.VidaDaArvore(Em(10, 10)));
    }

    [Fact]
    public void Ninguem_recolhe_as_toras_enquanto_elas_caem()
    {
        var colonia = Criar(3, Arvore("base:carvalho"));
        Item? caido = null;
        var quando = 0.0;
        colonia.ArvoreDerrubada += (_, item, _) => (caido, quando) = (item, colonia.Agora);
        Assert.NotNull(colonia.CriarPosto("base:estrado", Em(14, 14)));
        colonia.PedirColeta(Em(10, 10));
        Ate(colonia, () => caido is not null);
        while (colonia.Agora < quando + 3.9)
        {
            colonia.Tick();
            Assert.Null(caido!.Carregador);
            Assert.DoesNotContain(colonia.Tarefas, t => t.Item == caido && t.Executor is not null);
        }
    }

    [Fact]
    public void Arvore_que_perde_o_chao_nao_deixa_toco()
    {
        var colonia = Criar(0, Arvore("base:pinheiro"));
        var caiu = false;
        colonia.ArvoreDerrubada += (_, _, rumo) => { caiu = true; Assert.Equal((0, 0), rumo); };
        // Uma laje solta no ar: sem apoio, o bloco sob a árvore cai.
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
        for (var y = 1; y < Chao - 1; y++)
            _mundo.Definir(x, y, z, CatalogoBlocos.Ar);
        Ate(colonia, () => caiu, 120);
        Assert.False(colonia.TocoEm(Em(10, 10)));
    }
}
