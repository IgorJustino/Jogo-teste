using Simulacao.Colonia;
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
            Assert.Equal(chao > 64, Superficie(mundo, x, z) == "base:neve");
        }

        Assert.InRange(maximo - minimo, 44, 48);

        var inicio = (Lado - GeradorTerreno.LadoAreaInicial) / 2;
        var alturas = from x in Enumerable.Range(inicio, 40) from z in Enumerable.Range(inicio, 40) select mundo.AlturaDoChao(x, z);
        // Uma camada é o fundo, que não se cava: sobram 32.
        Assert.Equal(33, Assert.Single(alturas.Distinct()));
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
        Assert.InRange(porTipo["base:arbusto"], 480, 600);
        Assert.InRange(porTipo["base:batateira"], 50, 70);
        Assert.InRange(mapa.Plantas.Count(p => Base.Tudo.Plantas[p.Tipo] is { Flor: true, Grupo: "flor" }), 100, 360);

        var inicio = (Lado - GeradorTerreno.LadoAreaInicial) / 2;
        Assert.All(mapa.Plantas, p =>
        {
            // Só a pista do estanho fica também na pedra e na neve.
            if (p.Tipo != "base:rocha_estanho_10") Assert.Equal("base:grama", Superficie(mapa.Mundo, (int)p.X, (int)p.Z));
            Assert.Equal(mapa.Mundo.AlturaDoChao((int)p.X, (int)p.Z), p.Y);
            var noInicio = p.X > inicio && p.X < inicio + 40 && p.Z > inicio && p.Z < inicio + 40;
            Assert.True(!noInicio || p.Tipo is "base:tufo" or "base:arbusto", "Na área inicial só há mato para colher.");
            Assert.True(MathF.Pow(p.X - Lado / 2f, 2) + MathF.Pow(p.Z - Lado / 2f, 2) > 100f, "Em volta da árvore-mãe fica vazio.");
        });
        var perto = mapa.Plantas.Where(p => p.X > inicio && p.X < inicio + 40 && p.Z > inicio && p.Z < inicio + 40).CountBy(p => p.Tipo).ToDictionary();
        Assert.InRange(perto["base:tufo"], 80, 260);
        Assert.InRange(perto["base:arbusto"], 10, 14);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(1234)]
    public void Minerio_e_raro_o_comeco_fica_a_mao_e_o_estanho_escondido(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Catalogo, semente);
        var mundo = mapa.Mundo;
        List<(int X, int Y, int Z, float Longe, bool AVista)> Blocos(string id)
        {
            var (indice, achados) = (Catalogo.IndiceDe(id), new List<(int, int, int, float, bool)>());
            for (var x = 1; x < Lado - 1; x++)
            for (var z = 1; z < Lado - 1; z++)
            for (var y = 1; y < mundo.AlturaDoChao(x, z); y++)
            {
                if (mundo.Obter(x, y, z) != indice) continue;
                var aVista = mundo.Obter(x, y + 1, z) == 0 || mundo.Obter(x + 1, y, z) == 0 || mundo.Obter(x - 1, y, z) == 0 || mundo.Obter(x, y, z + 1) == 0 || mundo.Obter(x, y, z - 1) == 0;
                achados.Add((x, y, z, MathF.Sqrt(MathF.Pow(x - 127.5f, 2) + MathF.Pow(z - 127.5f, 2)), aVista));
            }
            return achados;
        }

        var (cobre, ferro, estanho) = (Blocos("base:pedra_cobre"), Blocos("base:pedra_ferro"), Blocos("base:pedra_estanho"));
        // Nas jazidas, 476, 600 e 140; o resto são blocos soltos e, no cobre e no ferro, as manchas das paredes.
        Assert.InRange(cobre.Count, 476 + 140 + 200, 476 + 140 + 720);
        Assert.InRange(ferro.Count, 600 + 130 + 150, 600 + 130 + 560);
        Assert.Equal(140 + 24, estanho.Count);
        Assert.InRange(cobre.Count(b => b.AVista && b.Longe < 90f), 20, 450);
        Assert.InRange(ferro.Count(b => b.AVista), 100, 900);
        // O ferro não toma lugar de terra: nas colunas com gramado, só aparece abaixo da camada dela.
        var grama = Catalogo.IndiceDe("base:grama");
        Assert.DoesNotContain(ferro, b => mundo.Obter(b.X, mundo.AlturaDoChao(b.X, b.Z) - 1, b.Z) == grama && b.Y >= mundo.AlturaDoChao(b.X, b.Z) - 4);
        Assert.DoesNotContain(estanho, b => b.AVista || b.Longe < 80f);

        // Rochas: 560 minérios de cobre e 360 de ferro, quase tudo em amontoados e umas poucas soltas.
        static float Longe(Planta p) => MathF.Sqrt(MathF.Pow(p.X - 128f, 2) + MathF.Pow(p.Z - 128f, 2));
        var rochas = mapa.Plantas.Where(p => p.Tipo.StartsWith("base:rocha_")).ToLookup(p => p.Tipo["base:rocha_".Length..]);
        Assert.Equal((11, 34), (rochas["cobre_20"].Count(), rochas["cobre_10"].Count()));
        Assert.Equal((4, 28), (rochas["ferro_20"].Count(), rochas["ferro_10"].Count()));
        // As grandes dos amontoados têm outras encostadas.
        var encostadas = mapa.Plantas.Where(p => p.Tipo.StartsWith("base:rocha_cobre")).ToList();
        Assert.True(encostadas.Count(p => encostadas.Count(o => o != p && Math.Abs(o.X - p.X) <= 2 && Math.Abs(o.Z - p.Z) <= 2) >= 3) >= 30);

        // Do estanho só se veem as três pedras em cima de cada jazida.
        Assert.Equal(12, rochas["estanho_10"].Count());
        Assert.All(rochas["estanho_10"], p => Assert.Contains(estanho, b => Math.Abs(b.X - p.X) <= 6 && Math.Abs(b.Z - p.Z) <= 6));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(1234)]
    public void Nenhuma_onda_nasce_do_outro_lado_do_rio(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, semente);
        var colonia = InicioDeJogo.Criar(mapa, Base.Tudo);
        var ligadas = new Navegacao(mapa.Mundo, mapa.NivelAgua, mapa.Plantas).ColunasLigadas(colonia.Postos.First(p => p.Tipo.Id == "base:coracao").Canto);
        Assert.DoesNotContain(true, Enumerable.Range(0, Lado).Select(z => ligadas[Lado * z]));
        for (var noite = 1; noite <= 4; noite++)
        {
            // O aviso com os lados sai no meio do entardecer.
            colonia.PularParaProximoEntardecer();
            for (var i = 0; i < 65 * 20 && colonia.OndaAtual?.Noite != noite; i++) colonia.Tick();
            Assert.Equal(noite, colonia.OndaAtual!.Noite);
            Assert.Equal(noite < 4 ? 1 : 2, colonia.OndaAtual.Entradas.Count);
            Assert.All(colonia.OndaAtual.Entradas, e => Assert.True(ligadas[e.Celula.X + Lado * e.Celula.Z] && e.Borda != BordaDoMapa.Oeste));
        }
    }
}
