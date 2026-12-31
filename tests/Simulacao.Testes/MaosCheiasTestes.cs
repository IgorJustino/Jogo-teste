using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Ninguém fica parado com um item na mão: usa em outra tarefa ou guarda.</summary>
public class MaosCheiasTestes
{
    private const int Chao = 8;
    private const string Bloco = Colonia.Colonia.BlocoDePedra;

    private readonly Mundo _mundo = new(32, 32, 32);
    private readonly Colonia.Colonia _colonia;

    public MaosCheiasTestes()
    {
        for (var z = 0; z < 32; z++) for (var x = 0; x < 32; x++) _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:pedra"));
        _colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, []), Base.Tudo, []);
    }

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private void Passar(double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) _colonia.Tick();
    }

    private Gelmo Carregando(string tipo, int quantos = 1)
    {
        var gelmo = _colonia.CriarGelmo("A", Em(5, 5));
        _colonia.OrdenarPegar(gelmo, _colonia.CriarItem(tipo, Em(6, 5), quantos));
        for (var i = 0; i < 200 && (gelmo.Item is null || gelmo.Tarefa is not null); i++) _colonia.Tick();
        Assert.NotNull(gelmo.Item);
        // O que foi pego por ordem ele segura; liberado, passa a procurar o que fazer.
        _colonia.OrdenarTrabalhar([gelmo]);
        return gelmo;
    }

    [Fact]
    public void Obra_feita_por_outro_ele_leva_a_pedra_para_a_obra_vizinha()
    {
        var gelmo = _colonia.CriarGelmo("A", Em(5, 5));
        _colonia.CriarItem(Bloco, Em(6, 5));
        var perdida = _colonia.PedirConstruir(Em(20, 5))!;
        for (var i = 0; i < 400 && gelmo.Item is null; i++) _colonia.Tick();
        var pedra = gelmo.Item;
        Assert.NotNull(pedra);

        // Alguém chegou antes.
        _colonia.Cancelar(perdida);
        Assert.Same(pedra, gelmo.Item);
        _colonia.PedirConstruir(Em(12, 8));
        Passar(1);
        Assert.Equal(TipoTarefa.Construir, gelmo.Tarefa?.Tipo);
        Assert.Same(pedra, gelmo.Item);
        Passar(15);
        Assert.True(_mundo.Obter(12, Chao, 8) != 0);
        Assert.Null(gelmo.Item);
        Assert.Empty(_colonia.Itens);
    }

    [Fact]
    public void Sem_uso_pensa_3_segundos_e_larga()
    {
        var gelmo = Carregando(Bloco);
        Passar(2);
        Assert.NotNull(gelmo.Item);
        Assert.Equal(Motivo.Pensando, gelmo.Motivo);
        Passar(1.5);
        Assert.Null(gelmo.Item);
        Assert.Equal(1, Assert.Single(_colonia.Itens).Quantidade);
    }

    [Fact]
    public void Depois_de_guardar_vai_para_a_proxima_tarefa()
    {
        var gelmo = Carregando("base:lenha");
        _colonia.PedirCavar(Em(9, 9, Chao - 1));
        Passar(20);
        Assert.Null(gelmo.Item);
        Assert.Equal(0, _mundo.Obter(9, Chao - 1, 9));
    }

    [Fact]
    public void Quem_esta_com_material_abastece_o_posto_que_precisa_dele()
    {
        var gelmo = Carregando("base:lenha", 2);
        var posto = _colonia.CriarPosto("base:serraria", Em(12, 12))!;
        Passar(1);
        Assert.Equal(TipoTarefa.Levar, gelmo.Tarefa?.Tipo);
        Assert.NotNull(gelmo.Item);
        Passar(15);
        Assert.Contains(_colonia.Itens, i => i.Tipo == "base:lenha" && posto.Ocupa(i.Celula));
    }

    [Fact]
    public void Obra_impossivel_nao_prende_ninguem()
    {
        var gelmo = Carregando(Bloco);
        // Longe de qualquer apoio.
        _colonia.PedirConstruir(Em(15, 15, Chao + 6));
        Passar(4);
        Assert.Null(gelmo.Item);
    }
}
