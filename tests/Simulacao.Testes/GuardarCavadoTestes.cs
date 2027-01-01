using Simulacao.Colonia;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Escolher se o que foi cavado vai para o armazém.</summary>
public class GuardarCavadoTestes
{
    private const int Chao = 8;

    private readonly Colonia.Colonia _colonia;
    private readonly Mundo _mundo = new(32, 32, 32);

    public GuardarCavadoTestes()
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        for (var x = 14; x <= 16; x++) _mundo.PreencherColuna(x, 14, Chao, Chao + 1, Base.Blocos.IndiceDe("base:pedra"));
        _colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, []), Base.Tudo);
        _colonia.CriarGelmo("G", new Celula(10, Chao, 14));
        _colonia.ConstrucaoInstantanea = true;
        _colonia.CriarPosto("base:deposito", new Celula(6, Chao, 6));
        for (var i = 0; i < 20; i++) _colonia.Tick();
        _colonia.ConstrucaoInstantanea = false;
    }

    private void Cavar()
    {
        for (var x = 14; x <= 16; x++) Assert.NotNull(_colonia.PedirCavar(new Celula(x, Chao, 14)));
        for (var i = 0; i < 120 * 20; i++) _colonia.Tick();
        for (var x = 14; x <= 16; x++) Assert.Equal(0, _mundo.Obter(x, Chao, 14));
    }

    private IEnumerable<Item> Cascalho => _colonia.Itens.Where(i => i.Tipo == "base:cascalho" && i.Quantidade > 0);
    private static bool NoArmazem(Item i) => i.Celula.X < 10 && i.Celula.Z < 10;

    [Fact]
    public void Por_padrao_o_que_se_cava_vai_para_o_armazem()
    {
        Cavar();

        Assert.NotEmpty(Cascalho);
        Assert.All(Cascalho, i => Assert.True(NoArmazem(i)));
    }

    [Fact]
    public void Sem_guardar_fica_no_chao_ate_a_limpeza()
    {
        _colonia.GuardarCavado = false;
        Cavar();

        Assert.NotEmpty(Cascalho);
        Assert.All(Cascalho, i => Assert.False(NoArmazem(i)));
        Assert.All(_colonia.Gelmos, g => Assert.Null(g.Item));

        // A marca vai no salvamento, e a limpeza passa por cima dela.
        var dados = Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();
        var carregada = Partidas.Carregar(dados, Base.Tudo, ["base"]).Colonia;
        Assert.Contains(carregada.Itens, i => i.Fica);

        _colonia.PedirLimpeza(new Celula(10, Chao - 2, 10), new Celula(20, Chao + 2, 18));
        for (var i = 0; i < 120 * 20; i++) _colonia.Tick();

        Assert.All(Cascalho, i => Assert.True(NoArmazem(i)));
    }
}
