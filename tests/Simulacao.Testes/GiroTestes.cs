using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Bancadas viradas para os quatro lados, e o armazém como um caixote em que ninguém entra.</summary>
public class GiroTestes
{
    private const int Chao = 8;

    private static Celula Em(int x, int z) => new(x, Chao, z);

    private static Colonia.Colonia Criar(int gelmos = 3)
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo, 0, []), Base.Tudo) { ConstrucaoInstantanea = true };
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(5 + i, 5));
        return colonia;
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    [Theory]
    [InlineData("base:serraria")]
    [InlineData("base:fundicao")]
    [InlineData("base:armeiro")]
    [InlineData("base:bancada_avancada")]
    public void Vira_para_os_quatro_lados_dentro_da_pegada_e_continua_virada_depois_de_salvar(string tipo)
    {
        for (var giro = 0; giro < 4; giro++)
        {
            var colonia = Criar();
            var posto = colonia.CriarPosto(tipo, Em(14, 14), giro: giro)!;
            var t = posto.Tipo;
            Assert.Equal(giro % 2 == 0 ? (t.Largura, t.Profundidade) : (t.Profundidade, t.Largura), (posto.Largura, posto.Profundidade));
            for (var z = 0; z < t.Profundidade; z++)
            for (var x = 0; x < t.Largura; x++)
            {
                var c = posto.CelulaEm(x, z);
                Assert.Equal((x, z), posto.NoDesenho(c));
                Assert.InRange(c.X, 14, 14 + posto.Largura - 1);
                Assert.InRange(c.Z, 14, 14 + posto.Profundidade - 1);
            }

            var bytes = Partidas.Capturar(colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();
            var aberta = Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia;
            Assert.All(aberta.Postos, p => Assert.Equal(giro, p.Giro));
            Assert.Equal(posto.Entradas, aberta.Postos[0].Entradas);
            Assert.Equal(posto.Saidas, aberta.Postos[0].Saidas);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Serraria_serra_em_qualquer_direcao(int giro)
    {
        var colonia = Criar();
        var serraria = colonia.CriarPosto("base:serraria", Em(14, 14), giro: giro)!;
        colonia.CriarItem("base:lenha", Em(9, 9), 2);
        Passar(colonia, 120);
        Assert.Contains(colonia.Itens, i => i.Tipo == "base:tabua");
    }

    [Fact]
    public void Gelmo_da_a_volta_no_armazem_e_nao_passa_por_dentro()
    {
        var colonia = Criar(1);
        for (var x = 10; x <= 18; x += 2) colonia.CriarPosto("base:deposito", Em(x, 14));
        var caixotes = colonia.Postos.SelectMany(p => Enumerable.Range(0, 4).Select(i => p.CelulaEm(i % 2, i / 2))).ToHashSet();
        colonia.CriarItem("base:lenha", Em(14, 20), 1);
        for (var i = 0; i < 60 * 20; i++)
        {
            colonia.Tick();
            Assert.All(colonia.Gelmos, g => Assert.DoesNotContain(g.Celula, caixotes));
        }
        // E mesmo assim guarda o que estava do outro lado.
        Assert.Contains(colonia.Itens, i => i.Tipo == "base:lenha" && caixotes.Contains(i.Celula));
    }
}
