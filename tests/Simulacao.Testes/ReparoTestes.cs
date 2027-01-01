using System.Reflection;
using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Consertar o que os inimigos estragaram.</summary>
public class ReparoTestes
{
    private const int Chao = 8;

    private readonly Colonia.Colonia _colonia;
    private readonly Mundo _mundo = new(32, 32, 32);

    public ReparoTestes()
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        _mundo.PreencherColuna(14, 14, Chao, Chao + 2, Base.Blocos.IndiceDe("base:pedra"));
        _colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, []), Base.Tudo) { ConstrucaoInstantanea = true };
        _colonia.CriarGelmo("G", Em(10, 5));
    }

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private void Passar(double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) _colonia.Tick();
    }

    private void Rachar(Celula c, float dano) =>
        ((Dictionary<Celula, float>)typeof(Colonia.Colonia).GetField("_danos", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(_colonia)!)[c] = dano;

    [Fact]
    public void Gelmo_conserta_o_bloco_rachado_sem_gastar_nada()
    {
        var alto = Em(14, 14, Chao + 1);
        Rachar(alto, 50f);
        Assert.Null(_colonia.PedirReparo(Em(14, 14)));

        Assert.Equal(1, _colonia.PedirReparos(Em(10, 10), Em(20, 20)));
        Assert.Equal(0, _colonia.PedirReparos(Em(10, 10), Em(20, 20)));
        Passar(30);

        Assert.Empty(_colonia.Rachaduras());
        Assert.DoesNotContain(_colonia.Tarefas, t => t.Tipo == TipoTarefa.Reparar && t.Estado != EstadoTarefa.Concluida);
        Assert.NotEqual(0, _mundo.Obter(14, Chao + 1, 14));
    }

    [Fact]
    public void Gelmo_conserta_o_posto_danificado()
    {
        var armazem = _colonia.CriarPosto("base:deposito", Em(20, 20))!;
        armazem.GetType().GetProperty("Dano")!.SetValue(armazem, 90f);

        Assert.Equal(1, _colonia.PedirReparos(Em(21, 21), Em(21, 21)));
        Passar(30);

        Assert.Equal(0f, armazem.Dano);
    }

    [Fact]
    public void A_marca_some_se_o_que_ia_ser_consertado_cair()
    {
        var alto = Em(14, 14, Chao + 1);
        Rachar(alto, 50f);
        _colonia.OrdenarParar([.. _colonia.Gelmos]);
        var marca = _colonia.PedirReparo(alto)!;

        _mundo.Definir(alto.X, alto.Y, alto.Z, 0);
        Passar(2);

        Assert.DoesNotContain(marca, _colonia.Tarefas);
    }
}
