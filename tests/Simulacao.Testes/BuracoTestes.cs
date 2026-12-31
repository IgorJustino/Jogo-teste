using Simulacao.Colonia;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class BuracoTestes
{
    private const int Chao = 14;

    private static Colonia.Colonia Criar(Func<int, int, int>? altura = null, params Planta[] plantas)
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++) mundo.PreencherColuna(x, z, 0, altura?.Invoke(x, z) ?? Chao, Base.Blocos.IndiceDe("base:pedra"));
        return new(new Navegacao(mundo, 0, plantas), Base.Tudo, plantas);
    }

    /// <summary>Tira os blocos do plano de uma vez e devolve de onde se chega andando a partir do lado de fora, sem escada de mão.</summary>
    private static HashSet<Celula> Abrir(Colonia.Colonia colonia, PlanoDeBuraco plano, Celula fora)
    {
        var mundo = colonia.Mundo;
        foreach (var c in plano.Cavar) mundo.Definir(c.X, c.Y, c.Z, 0);
        foreach (var (c, rot) in plano.Escada)
        {
            mundo.Definir(c.X, c.Y, c.Z, 0);
            mundo.Colocar(colonia.NovoDegrau(c, rot));
        }
        var nav = new Navegacao(mundo, 0, []);
        var (vistas, fila) = (new HashSet<Celula> { fora }, new Queue<Celula>([fora]));
        Span<(Celula, float)> vizinhos = stackalloc (Celula, float)[Navegacao.MaximoDeVizinhos];
        while (fila.TryDequeue(out var c))
            foreach (var (v, _) in vizinhos[..nav.Vizinhos(c, vizinhos)])
                if (vistas.Add(v)) fila.Enqueue(v);
        return vistas;
    }

    [Theory]
    [InlineData(5, 5, 4)]
    [InlineData(8, 5, 12)]
    [InlineData(4, 4, 12)]
    [InlineData(3, 4, 9)]
    [InlineData(2, 6, 4)]
    [InlineData(1, 6, 5)]
    [InlineData(10, 10, 1)]
    public void Pela_escada_se_chega_a_todo_o_fundo_de_qualquer_lado(int largura, int profundidade, int fundura)
    {
        var lados = 0;
        for (var lado = 0; lado < Colonia.Colonia.LadosDaEscada; lado++)
        {
            var colonia = Criar();
            var plano = colonia.PlanejarBuraco(new(10, 0, 10), new(9 + largura, 0, 9 + profundidade), Chao - fundura, lado);
            Assert.Equal(fundura, plano.Escada.Count);
            if (plano.Lado != lado) continue;
            lados++;
            var alcance = Abrir(colonia, plano, new(3, Chao, 3));
            for (var z = 10; z < 10 + profundidade; z++)
            for (var x = 10; x < 10 + largura; x++)
                if (colonia.Mundo.AlturaDoChao(x, z) == plano.Fundo) Assert.Contains(new Celula(x, plano.Fundo, z), alcance);
            Assert.All(plano.Escada, e => Assert.Contains(e.Lugar with { Y = e.Lugar.Y + 1 }, alcance));
        }
        Assert.True(lados >= 2, $"só {lados} lados");
    }

    [Fact]
    public void Sem_espaco_o_buraco_fica_sem_escada()
    {
        var plano = Criar().PlanejarBuraco(new(10, 0, 10), new(11, 0, 11), 4, 0);
        Assert.Equal((-1, 0, 40), (plano.Lado, plano.Escada.Count, plano.Cavar.Count));
    }

    [Fact]
    public void Numa_encosta_a_escada_segue_o_terreno()
    {
        var colonia = Criar((x, _) => 10 + x / 4);
        var plano = colonia.PlanejarBuraco(new(10, 0, 10), new(17, 0, 16), 7, 0);
        Assert.NotEqual(-1, plano.Lado);
        var alcance = Abrir(colonia, plano, new(3, 10, 3));
        Assert.Contains(new Celula(13, 7, 13), alcance);
    }

    [Fact]
    public void O_botao_muda_a_escada_de_lugar_e_volta_ao_comeco()
    {
        var colonia = Criar();
        var vistos = new HashSet<int>();
        var lado = 0;
        while (vistos.Add(lado)) lado = colonia.ProximoLado(colonia.PlanejarBuraco(new(10, 0, 10), new(15, 0, 15), Chao - 4, lado));
        Assert.Equal((8, 0), (vistos.Count, lado));
    }

    [Theory]
    [InlineData(5, 5, 4)]
    [InlineData(6, 6, 7)]
    public void Os_Gelmos_cavam_o_buraco_deixam_a_escada_de_terra_e_saem(int largura, int profundidade, int fundura)
    {
        var colonia = Criar(null, new Planta("base:carvalho", 12.5f, Chao, 12.5f, 0f, 1f));
        for (var i = 0; i < 3; i++) colonia.CriarGelmo($"G{i}", new(5 + i, Chao, 5));
        var plano = colonia.PlanejarBuraco(new(10, 0, 10), new(9 + largura, 0, 9 + profundidade), Chao - fundura, 0);
        Assert.Equal(plano.Blocos, colonia.PedirBuraco(plano));
        Assert.Equal(0, colonia.PedirBuraco(plano));

        // No meio do serviço, salvar e abrir de novo não perde a escada.
        for (var i = 0; i < 20 * 20; i++) TickPorCamadas(colonia);
        colonia = Partidas.Carregar(Partidas.Capturar(colonia, DateTimeOffset.UnixEpoch, ["base"], "Teste", null).Gravar(), Base.Tudo, ["base"]).Colonia;

        var segundos = 0;
        for (; segundos < 900 && colonia.Tarefas.Any(t => t.Tipo == TipoTarefa.Cavar); segundos++)
            for (var i = 0; i < 20; i++) TickPorCamadas(colonia);
        Assert.True(segundos < 900, string.Join(", ", colonia.Tarefas.Select(t => $"{t.Tipo} {t.Destino} {t.Motivo}")));
        Assert.All(plano.Escada, e =>
        {
            var peca = colonia.Mundo.PecaEm(e.Lugar);
            Assert.Equal(("base:escada", "base:terra", e.Rot), (peca?.Forma.Id, Base.Blocos[colonia.Mundo.Obter(e.Lugar.X, e.Lugar.Y, e.Lugar.Z)].Id, peca?.Rot));
        });
        Assert.All(plano.Apoio, c => Assert.NotEqual(0, colonia.Mundo.Obter(c.X, c.Y, c.Z)));

        // Sem escada de mão: espera as provisórias sumirem e manda todos para fora.
        for (var i = 0; i < 40 * 20; i++) colonia.Tick();
        colonia.OrdenarIr(colonia.Gelmos, new(12, plano.Fundo, 12));
        for (var i = 0; i < 20 * 20; i++) colonia.Tick();
        Assert.All(colonia.Gelmos, g => Assert.Equal(plano.Fundo, g.Celula.Y));
        colonia.OrdenarIr(colonia.Gelmos, new(4, Chao, 4));
        for (var i = 0; i < 40 * 20; i++) colonia.Tick();
        Assert.All(colonia.Gelmos, g => Assert.Equal(Chao, g.Celula.Y));
        Assert.Empty(colonia.Escadas);
        Console.WriteLine($"{largura}x{profundidade}x{fundura}: {segundos + 20} s");
    }

    /// <summary>Avança um tick e confere que nada saiu de uma camada enquanto a de cima ainda tinha bloco.</summary>
    private static void TickPorCamadas(Colonia.Colonia colonia)
    {
        var antes = Marcadas(colonia);
        colonia.Tick();
        // Com a de terra pronta, ninguém fica preso e precisa da escada de madeira.
        Assert.Empty(colonia.Escadas);
        var depois = Marcadas(colonia);
        antes.ExceptWith(depois);
        if (antes.Count > 0 && depois.Count > 0) Assert.True(antes.Min(c => c.Y) >= depois.Max(c => c.Y), $"saiu {antes.MinBy(c => c.Y)} antes de {depois.MaxBy(c => c.Y)}");

        static HashSet<Celula> Marcadas(Colonia.Colonia colonia) => [.. colonia.Tarefas.Where(t => t.Tipo == TipoTarefa.Cavar && t.Estado != EstadoTarefa.Concluida).Select(t => t.Destino)];
    }

    [Fact]
    public void Um_bloco_travado_em_cima_nao_para_o_buraco()
    {
        // Ninguém mandou cortar a árvore: só a coluna dela fica esperando.
        var colonia = Criar(null, new Planta("base:carvalho", 11.5f, Chao, 11.5f, 0f, 1f));
        for (var i = 0; i < 2; i++) colonia.CriarGelmo($"G{i}", new(6 + i, Chao, 6));
        for (var y = Chao - 2; y < Chao; y++)
        for (var z = 10; z < 13; z++)
        for (var x = 10; x < 13; x++) colonia.PedirCavar(new(x, y, z));
        for (var i = 0; i < 150 * 20; i++) colonia.Tick();
        Assert.All(colonia.Tarefas.Where(t => t.Tipo == TipoTarefa.Cavar), t => Assert.Equal((11, 11), (t.Destino.X, t.Destino.Z)));
    }

    [Fact]
    public void Cada_buraco_desce_no_seu_ritmo()
    {
        // O segundo começa mais baixo, e não espera o primeiro.
        var colonia = Criar((x, _) => x < 16 ? Chao : Chao - 1);
        colonia.CriarGelmo("G", new(24, Chao - 1, 6));
        colonia.PedirCavar(new(3, Chao - 1, 10));
        colonia.PedirCavar(new(25, Chao - 2, 6));
        for (var i = 0; i < 8 * 20; i++) colonia.Tick();
        Assert.Equal(0, colonia.Mundo.Obter(25, Chao - 2, 6));
    }

    [Fact]
    public void Nao_se_cava_embaixo_de_um_posto()
    {
        var colonia = Criar();
        Assert.NotNull(colonia.CriarPosto("base:estrado", new(12, Chao, 12)));
        var plano = colonia.PlanejarBuraco(new(10, 0, 10), new(15, 0, 15), Chao - 3, 0);
        Assert.Equal((Motivo.DestinoOcupado, 0), (plano.Motivo, colonia.PedirBuraco(plano)));
    }
}
