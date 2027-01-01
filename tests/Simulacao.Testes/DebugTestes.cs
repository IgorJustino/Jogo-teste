using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Regras do modo debug: obras na hora e criação de inimigos e Gelmos. Ninguém luta aqui.</summary>
public class DebugTestes
{
    private const int Chao = 8;
    private readonly Mundo _mundo = new(48, 32, 48);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private Colonia.Colonia Criar()
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++) _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        return new Colonia.Colonia(new Navegacao(_mundo, 0f, []), Base.Tudo) { ConstrucaoInstantanea = true };
    }

    private static void Passar(Colonia.Colonia colonia, int ticks)
    {
        for (var i = 0; i < ticks; i++) colonia.Tick();
    }

    [Fact]
    public void Todo_posto_do_catalogo_fica_pronto_sem_material()
    {
        foreach (var tipo in Base.Tudo.Postos.Values.Where(t => t.Custo is { Count: > 0 } && t.Perto is null && t.Ala is null))
        {
            var colonia = Criar();
            if (tipo.Sentinela is not null) colonia.CriarPosto("base:coracao", Em(30, 30));
            var posto = colonia.CriarPosto(tipo.Id, Em(10, 10));
            Assert.True(posto is not null, tipo.Id);
            Passar(colonia, 2);
            Assert.True(posto.Pronto, tipo.Id);
        }
    }

    [Fact]
    public void Muro_inteiro_sobe_num_tick()
    {
        var colonia = Criar();
        for (var y = Chao; y < Chao + 5; y++)
        for (var x = 10; x < 20; x++) Assert.NotNull(colonia.PedirConstruir(Em(x, 10, y)));
        Passar(colonia, 1);
        for (var y = Chao; y < Chao + 5; y++)
        for (var x = 10; x < 20; x++) Assert.NotEqual(CatalogoBlocos.Ar, _mundo.Obter(x, y, 10));
        Assert.DoesNotContain(colonia.Tarefas, t => t.Tipo == TipoTarefa.Construir);
    }

    [Fact]
    public void Cada_forma_sobe_na_hora()
    {
        foreach (var forma in Base.Tudo.Formas.Todas.Values.Where(f => !f.Cubo && f.Fina is null))
        {
            var colonia = Criar();
            var plano = colonia.Planejar(forma.Id, Em(12, 12), Em(12, 12));
            if (colonia.Pedir(plano) != Motivo.Nenhum) continue; // Precisa de muro atrás.
            Passar(colonia, 2);
            Assert.True(_mundo.PecaEm(plano.Pecas[0].Ancora)?.Forma.Id == forma.Id, forma.Id);
            _mundo.Tirar(_mundo.PecaEm(plano.Pecas[0].Ancora)!);
        }
    }

    [Fact]
    public void Bloco_sem_apoio_continua_esperando()
    {
        var colonia = Criar();
        colonia.PedirConstruir(Em(10, 10, Chao + 6));
        Passar(colonia, 20);
        Assert.Equal(CatalogoBlocos.Ar, _mundo.Obter(10, Chao + 6, 10));
    }

    [Fact]
    public void Nao_ergue_em_cima_de_um_Gelmo_ele_sai_da_frente()
    {
        var colonia = Criar();
        var gelmo = colonia.CriarGelmo("A", Em(10, 10));
        colonia.PedirConstruir(Em(10, 10));
        Passar(colonia, 1);
        Assert.Equal(CatalogoBlocos.Ar, _mundo.Obter(10, Chao, 10));
        Passar(colonia, 200);
        Assert.NotEqual(CatalogoBlocos.Ar, _mundo.Obter(10, Chao, 10));
        Assert.NotEqual((10, 10), (gelmo.Celula.X, gelmo.Celula.Z));
    }

    [Fact]
    public void Ponte_abre_na_hora()
    {
        var colonia = Criar();
        for (var z = 0; z < 48; z++)
        for (var x = 14; x < 18; x++)
        for (var y = 3; y < Chao; y++) _mundo.Definir(x, y, z, CatalogoBlocos.Ar);
        Assert.NotNull(colonia.PedirPonte(Em(13, 10), Em(18, 10)));
        Passar(colonia, 2);
        Assert.Single(colonia.Pontes);
    }

    [Fact]
    public void Inimigo_nasce_onde_foi_pedido_e_foge_pela_borda()
    {
        var colonia = Criar();
        foreach (var id in Base.Tudo.Inimigos.Keys)
        {
            var oco = colonia.CriarInimigo(id, Em(24, 24))!;
            Assert.Equal(id, oco.Tipo.Id);
            Assert.Equal(Em(24, 24), oco.Celula);
            Assert.True(oco.Saida.Z is 0 or 47);
            Assert.False(oco.DaOnda);
        }
    }

    [Fact]
    public void Gelmo_na_hora_ganha_nome_proprio_e_avisa()
    {
        var colonia = Criar();
        var avisos = 0;
        colonia.GelmoNasceu += _ => avisos++;
        for (var i = 0; i < 12; i++) colonia.CriarGelmoNaHora(Em(24, 24));
        Assert.Equal(12, colonia.Gelmos.Select(g => g.Nome).Distinct().Count());
        Assert.Equal(12, avisos);
    }
}
