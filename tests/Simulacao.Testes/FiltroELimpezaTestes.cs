using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>O que o jogador manda no armazém: o que ele aceita e o que recolher do chão.</summary>
public class FiltroELimpezaTestes
{
    private const int Chao = 8;
    private const string Tora = "base:lenha", Fibra = "base:fibra";

    private readonly Colonia.Colonia _colonia;

    public FiltroELimpezaTestes()
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        _colonia = new Colonia.Colonia(new Navegacao(mundo, 0, []), Base.Tudo) { ConstrucaoInstantanea = true };
        _colonia.CriarGelmo("G", Em(10, 5));
    }

    private static Celula Em(int x, int z) => new(x, Chao, z);

    private void Passar(double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) _colonia.Tick();
    }

    private Posto Armazem(int x, int z) => _colonia.CriarPosto("base:deposito", Em(x, z))!;

    private int Guardado(Posto armazem, string tipo)
    {
        var total = 0;
        for (var z = 0; z < armazem.Profundidade; z++)
        for (var x = 0; x < armazem.Largura; x++)
            if (_colonia.ItemEm(Em(armazem.Canto.X + x, armazem.Canto.Z + z)) is { } monte && monte.Tipo == tipo) total += monte.Quantidade;
        return total;
    }

    [Fact]
    public void Armazem_so_recebe_o_que_aceita()
    {
        var armazem = Armazem(14, 14);
        _colonia.DefinirAceite(armazem, Fibra);
        _colonia.CriarItem(Tora, Em(6, 12), 2);
        _colonia.CriarItem(Fibra, Em(8, 12), 5);
        Passar(60);

        Assert.Equal(0, Guardado(armazem, Tora));
        Assert.Equal(5, Guardado(armazem, Fibra));
    }

    [Fact]
    public void Armazem_mandado_esvaziar_passa_o_que_tinha_para_outro()
    {
        var velho = Armazem(14, 14);
        _colonia.CriarItem(Tora, Em(6, 12), 2);
        Passar(40);
        Assert.Equal(2, Guardado(velho, Tora));

        _colonia.DefinirAceite(velho, Colonia.Colonia.Nada);
        Passar(10);
        // Sem outro lugar, o monte espera onde está, e o jogador vê quantos esperam.
        Assert.Equal(2, Guardado(velho, Tora));
        Assert.Equal(1, _colonia.EsperandoSair(velho));

        var novo = Armazem(20, 20);
        Passar(60);
        Assert.Equal(2, Guardado(novo, Tora));
        Assert.Equal(0, Guardado(velho, Tora));
        Assert.Equal(0, _colonia.EsperandoSair(velho));
    }

    [Fact]
    public void Limpeza_marca_so_o_tipo_pedido_e_espera_armazem()
    {
        var tora = _colonia.CriarItem(Tora, Em(6, 12), 1);
        var fibra = _colonia.CriarItem(Fibra, Em(8, 12), 5);
        _colonia.CriarItem(Fibra, Em(25, 25), 5);

        Assert.Equal((1, 1), _colonia.PedirLimpeza(Em(0, 0), Em(15, 15), Fibra));
        Assert.True(fibra.Recolher);
        Assert.False(tora.Recolher);
        Assert.Equal([fibra], _colonia.ParaRecolher());

        var armazem = Armazem(14, 20);
        // Cada armazém guarda um tipo por vez: este fica só para a fibra.
        _colonia.DefinirAceite(armazem, Fibra);
        Passar(60);
        Assert.Equal(10, Guardado(armazem, Fibra));
        Assert.Empty(_colonia.ParaRecolher());
    }

    [Fact]
    public void Limpeza_desmarcada_volta_ao_normal()
    {
        _colonia.CriarItem(Tora, Em(6, 12), 1);
        Assert.Equal(1, _colonia.PedirLimpeza(Em(0, 0), Em(15, 15)).Marcados);
        Assert.Equal(1, _colonia.CancelarLimpeza(Em(0, 0), Em(15, 15)));
        Assert.Empty(_colonia.ParaRecolher());
    }
}
