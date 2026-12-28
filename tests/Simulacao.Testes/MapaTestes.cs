using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Confere o mapa contra os números de docs/visao.md, em várias sementes.</summary>
public class MapaTestes
{
    private const int Lado = GeradorTerreno.Lado;

    private static readonly CatalogoBlocos Catalogo = CriarCatalogo();

    private static CatalogoBlocos CriarCatalogo()
    {
        var catalogo = new CatalogoBlocos();
        catalogo.CarregarJson("base", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mods", "base", "blocos.json")));
        return catalogo;
    }

    private static string Superficie(Mundo mundo, int x, int z) => Catalogo[mundo.Obter(x, mundo.AlturaDoChao(x, z) - 1, z)].Id;

    [Fact]
    public void Mesma_semente_gera_o_mesmo_mapa()
    {
        var a = GeradorTerreno.Gerar(Catalogo, 7);
        var b = GeradorTerreno.Gerar(Catalogo, 7);
        Assert.Equal(a.Plantas, b.Plantas);
        Assert.NotEqual(a.Plantas, GeradorTerreno.Gerar(Catalogo, 8).Plantas);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(1234)]
    public void Relevo_segue_a_especificacao(int semente)
    {
        var mundo = GeradorTerreno.Gerar(Catalogo, semente).Mundo;
        int minimo = int.MaxValue, maximo = 0;
        for (var z = 0; z < Lado; z++)
        for (var x = 0; x < Lado; x++)
        {
            var chao = mundo.AlturaDoChao(x, z);
            minimo = Math.Min(minimo, chao);
            maximo = Math.Max(maximo, chao);
            Assert.Equal(chao > 40, Superficie(mundo, x, z) == "base:neve");
        }

        Assert.InRange(maximo - minimo, 44, 48);

        var inicio = (Lado - GeradorTerreno.LadoAreaInicial) / 2;
        var alturas = from x in Enumerable.Range(inicio, 40) from z in Enumerable.Range(inicio, 40) select mundo.AlturaDoChao(x, z);
        Assert.Single(alturas.Distinct());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(1234)]
    public void Plantas_seguem_a_especificacao(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Catalogo, semente);
        var porTipo = mapa.Plantas.CountBy(p => p.Tipo).ToDictionary();
        Assert.InRange(porTipo["base:pinheiro"] + porTipo["base:carvalho"], 800, 1000);
        Assert.InRange(porTipo["base:rocha"], 130, 170);
        Assert.InRange(porTipo["base:arbusto"], 350, 450);
        Assert.InRange(porTipo["base:batateira"], 50, 70);
        Assert.InRange(porTipo["base:flor_amarela"] + porTipo["base:flor_rosa"], 100, 360);

        var inicio = (Lado - GeradorTerreno.LadoAreaInicial) / 2;
        Assert.All(mapa.Plantas, p =>
        {
            Assert.Equal("base:grama", Superficie(mapa.Mundo, (int)p.X, (int)p.Z));
            Assert.Equal(mapa.Mundo.AlturaDoChao((int)p.X, (int)p.Z), p.Y);
            Assert.False(p.X > inicio && p.X < inicio + 40 && p.Z > inicio && p.Z < inicio + 40, "Área inicial deve ficar vazia.");
        });
    }
}
