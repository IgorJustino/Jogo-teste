using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Marcar pedra em cima de pedra que ainda não foi erguida.</summary>
public class EmpilharTestes
{
    private const int Chao = 8;

    [Fact]
    public void O_clique_para_na_pedra_marcada_e_a_de_cima_se_apoia_nela()
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo, 0, []), Base.Tudo);
        Impacto Clicar() => Raio.Lancar(mundo, new Vector3(10.5f, 20f, 10.5f), -Vector3.UnitY, 50f, tambem: colonia.Marcado)!.Value;

        Assert.Equal(Chao - 1, Clicar().Y);
        for (var y = Chao; y < Chao + 3; y++)
        {
            Assert.NotNull(colonia.PedirConstruir(new Celula(10, y, 10)));
            Assert.True(colonia.Marcado(new Celula(10, y, 10)));
            Assert.Equal((y, 1), (Clicar().Y, Clicar().NormalY));
        }

        for (var i = 0; i < 3; i++) colonia.CriarGelmo("G" + i, new Celula(12 + i, Chao, 12));
        colonia.CriarItem("base:bloco_pedra", new Celula(14, Chao, 10), 4);
        for (var i = 0; i < 20 * 90; i++) colonia.Tick();
        Assert.Empty(colonia.Tarefas);
        for (var y = Chao; y < Chao + 3; y++) Assert.NotEqual(Conteudo.CatalogoBlocos.Ar, mundo.Obter(10, y, 10));
    }
}
