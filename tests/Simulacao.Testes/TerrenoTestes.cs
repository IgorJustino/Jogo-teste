using System.Numerics;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class TerrenoTestes
{
    private const byte Pedra = 1;

    private static CatalogoBlocos CatalogoBase()
    {
        var catalogo = new CatalogoBlocos();
        catalogo.CarregarJson("base", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mods", "base", "blocos.json")));
        return catalogo;
    }

    private static List<PosicaoPedaco> Alterados(Mundo mundo)
    {
        var lista = new List<PosicaoPedaco>();
        mundo.RetirarAlterados(lista);
        return lista;
    }

    [Fact]
    public void Catalogo_carrega_o_mod_base()
    {
        var catalogo = CatalogoBase();
        Assert.Equal("Pedra", catalogo[catalogo.IndiceDe("base:pedra")].Nome);
        Assert.Throws<KeyNotFoundException>(() => catalogo.IndiceDe("base:inexistente"));
    }

    [Theory]
    [InlineData("""[{"id":"outro:x","textura":"x"}]""")]
    [InlineData("""[{"textura":"x"}]""")]
    [InlineData("""[{"id":"base:x","textura":"../x"}]""")]
    [InlineData("""[{"id":"base:x","textura":"x"},{"id":"base:x","textura":"x"}]""")]
    public void Catalogo_recusa_conteudo_invalido(string json) =>
        Assert.Throws<FormatException>(() => new CatalogoBlocos().CarregarJson("base", json));

    [Fact]
    public void Fora_do_mapa_e_ar_e_nao_pode_ser_alterado()
    {
        var mundo = new Mundo(16, 16, 16);
        Assert.Equal(CatalogoBlocos.Ar, mundo.Obter(-1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => mundo.Definir(16, 0, 0, Pedra));
    }

    [Fact]
    public void Mudanca_no_meio_altera_um_pedaco_e_na_borda_altera_o_vizinho()
    {
        var mundo = new Mundo(32, 16, 16);
        mundo.Definir(5, 5, 5, Pedra);
        Assert.Equal([new PosicaoPedaco(0, 0, 0)], Alterados(mundo));

        mundo.Definir(15, 5, 5, Pedra);
        Assert.Equal(2, Alterados(mundo).Count);

        mundo.Definir(15, 5, 5, Pedra);
        Assert.Empty(Alterados(mundo));
    }

    [Fact]
    public void Mudanca_no_canto_altera_os_oito_pedacos_que_se_tocam()
    {
        var mundo = new Mundo(32, 32, 32);
        mundo.Definir(15, 15, 15, Pedra);
        Assert.Equal(8, Alterados(mundo).Count);
    }

    [Fact]
    public void Malha_so_tem_faces_visiveis_e_viradas_para_fora()
    {
        var mundo = new Mundo(16, 16, 16);
        mundo.Definir(5, 5, 5, Pedra);
        mundo.Definir(6, 5, 5, Pedra);
        var malha = new MalhaPedaco();
        malha.Montar(mundo, CatalogoBase(), new PosicaoPedaco(0, 0, 0));

        // Dois cubos têm 12 faces; as 2 encostadas somem.
        Assert.Equal(10 * 4, malha.Vertices.Count);
        Assert.Equal(10 * 6, malha.Indices.Count);

        for (var i = 0; i < malha.Indices.Count; i += 3)
        {
            var a = malha.Vertices[malha.Indices[i]];
            var b = malha.Vertices[malha.Indices[i + 1]];
            var c = malha.Vertices[malha.Indices[i + 2]];
            Assert.Equal(-malha.Normais[malha.Indices[i]], Vector3.Cross(b - a, c - b));
        }
    }
}
