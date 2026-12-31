using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class PrioridadeTestes
{
    private const int Chao = 8;

    private readonly Mundo _mundo = new(32, 32, 32);
    private readonly Colonia.Colonia _colonia;

    public PrioridadeTestes()
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:pedra"));
        var plantas = Enumerable.Range(0, 5).Select(i => new Planta("base:tufo", 6.5f + i, Chao, 4.5f, 0, 1f)).Append(new Planta("base:carvalho", 25.5f, Chao, 25.5f, 0, 1f)).ToArray();
        _colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, plantas), Base.Tudo, plantas);
        _colonia.CriarGelmo("A", Em(4, 4));
    }

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private void Passar(double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) _colonia.Tick();
    }

    private (List<Tarefa> Fibras, Tarefa Arvore) Marcar() =>
        (Enumerable.Range(0, 5).Select(i => _colonia.PedirColeta(Em(6 + i, 4))!).ToList(), _colonia.PedirColeta(Em(25, 25))!);

    [Fact]
    public void Sem_mexer_em_nada_vai_a_mais_proxima()
    {
        var (fibras, arvore) = Marcar();
        Passar(1);
        Assert.True(fibras[0].Ativa);
        Assert.False(arvore.Ativa);
        Assert.Equal((Categoria.Colher, Categoria.Cortar), (fibras[0].Categoria, arvore.Categoria));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Alta_ou_urgente_passa_na_frente_mesmo_longe(bool urgente)
    {
        var (fibras, arvore) = Marcar();
        if (urgente) _colonia.DefinirUrgencia(arvore, true);
        else _colonia.DefinirPrioridade(Categoria.Cortar, Prioridade.Alta);
        Passar(1);
        Assert.True(arvore.Ativa);
        Passar(60);
        Assert.All(fibras, f => Assert.Equal(EstadoTarefa.Concluida, f.Estado));
    }

    [Fact]
    public void Prioridade_alta_bloqueada_nao_segura_as_outras()
    {
        var obra = _colonia.PedirConstruir(Em(20, 20))!;
        var (fibras, _) = Marcar();
        Passar(1);
        Assert.Equal(Motivo.FaltaBloco, obra.Motivo);
        Assert.True(fibras[0].Ativa);
    }

    [Fact]
    public void Categoria_parada_espera_com_motivo_e_urgente_fura_a_pausa()
    {
        _colonia.DefinirPrioridade(Categoria.Colher, Prioridade.Parada);
        var (fibras, arvore) = Marcar();
        Passar(40);
        Assert.Equal(EstadoTarefa.Concluida, arvore.Estado);
        Assert.All(fibras, f => Assert.Equal(Motivo.Pausada, f.Motivo));

        _colonia.DefinirUrgencia(fibras[4], true);
        Passar(20);
        Assert.Equal(EstadoTarefa.Concluida, fibras[4].Estado);
        Assert.Equal(EstadoTarefa.Livre, fibras[0].Estado);

        _colonia.DefinirPrioridade(Categoria.Colher, Prioridade.Baixa);
        Assert.Equal(Motivo.Nenhum, fibras[0].Motivo);
        Passar(20);
        Assert.Empty(_colonia.Tarefas);
    }

    [Fact]
    public void Posto_urgente_recebe_o_material_primeiro()
    {
        _colonia.DefinirPrioridade(Categoria.Construir, Prioridade.Baixa);
        var bancada = _colonia.CriarPosto("base:bancada", Em(20, 20))!;
        _colonia.DefinirUrgencia(bancada, true);
        _colonia.CriarItem("base:lenha", Em(24, 18), 3);
        var (fibras, _) = Marcar();
        for (var i = 0; i < 100 * 20 && !bancada.Pronto; i++) _colonia.Tick();
        Assert.True(bancada.Pronto);
        Assert.True(fibras.Count(f => f.Estado == EstadoTarefa.Concluida) <= 1);
    }

    [Fact]
    public void Tombo_so_deixa_tonto_e_a_ordem_continua()
    {
        for (var y = 0; y < 5; y++) _mundo.Definir(10, Chao + y, 10, Base.Blocos.IndiceDe("base:pedra_talhada"));
        var gelmo = _colonia.CriarGelmo("B", Em(10, 10, Chao + 5));
        _colonia.OrdenarPegar(gelmo, _colonia.CriarItem("base:lenha", Em(10, 10, Chao + 5)));
        Passar(2);
        var carga = gelmo.Item;
        Assert.NotNull(carga);
        _mundo.Definir(10, Chao, 10, CatalogoBlocos.Ar);
        _colonia.OrdenarIr([gelmo], Em(20, 5));
        Passar(2);
        Assert.True(gelmo.Tonto);
        Assert.Same(carga, gelmo.Item);
        for (var i = 0; i < 20 * 20 && gelmo.Celula != Em(20, 5); i++) _colonia.Tick();
        Assert.False(gelmo.Tonto);
        Assert.Equal(Em(20, 5), gelmo.Celula);
        Assert.Same(carga, gelmo.Item);
    }
}
