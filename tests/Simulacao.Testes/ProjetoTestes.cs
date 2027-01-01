using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Mover, copiar e repetir o que está marcado para construir.</summary>
public class ProjetoTestes
{
    private const int Chao = 8;

    private readonly Colonia.Colonia _colonia;
    private readonly Mundo _mundo = new(32, 32, 32);

    public ProjetoTestes()
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        _colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, []), Base.Tudo);
        // Dois cubos e uma pedra de 2.
        _colonia.PedirConstruir(new Celula(10, Chao, 10));
        _colonia.PedirConstruir(new Celula(11, Chao, 10));
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(_colonia.Planejar("base:duplo", new Celula(12, Chao, 10), new Celula(12, Chao, 10), 3)));
    }

    private List<Tarefa> Obras => [.. _colonia.Tarefas.Where(t => t.Tipo == TipoTarefa.Construir)];
    private static Celula Passo(int x, int z, int y = 0) => new(x, y, z);

    [Fact]
    public void Mover_leva_o_projeto_mesmo_por_cima_de_onde_ele_estava()
    {
        Assert.Equal(Motivo.Nenhum, _colonia.MoverProjeto(Obras, Passo(1, 0)));

        Assert.False(_colonia.Marcado(new Celula(10, Chao, 10)));
        Assert.All(new[] { 11, 12, 13, 14 }, x => Assert.True(_colonia.Marcado(new Celula(x, Chao, 10))));
        Assert.Equal(3, Obras.Count);
    }

    [Fact]
    public void Se_uma_peca_nao_cabe_nada_se_move()
    {
        _mundo.Definir(15, Chao, 10, Base.Blocos.IndiceDe("base:terra"));

        Assert.NotEqual(Motivo.Nenhum, _colonia.MoverProjeto(Obras, Passo(2, 0)));

        Assert.True(_colonia.Marcado(new Celula(10, Chao, 10)));
        Assert.Equal(3, Obras.Count);
    }

    [Fact]
    public void Copiar_repete_as_pecas_e_pula_o_que_nao_cabe()
    {
        _mundo.Definir(10, Chao, 12, Base.Blocos.IndiceDe("base:terra"));
        var plano = _colonia.PlanejarProjeto(_colonia.CopiarProjeto(Obras), [Passo(0, 2), Passo(0, 4)]);

        Assert.Equal(5, _colonia.ColarProjeto(plano));

        Assert.Single(plano.Recusadas!);
        Assert.Equal(8, Obras.Count);
        Assert.Contains(Obras, t => t.Peca is { } peca && peca.Ancora == new Celula(12, Chao, 14) && peca.Rot == 3);
    }
}
