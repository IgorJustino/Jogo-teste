using System.Diagnostics;
using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

public class ColoniaTestes
{
    private const byte Pedra = 1;

    private readonly Mundo _mundo = Plano();
    private Colonia.Colonia? _colonia;

    private Colonia.Colonia Colonia => _colonia ??= new Colonia.Colonia(new Navegacao(_mundo));

    /// <summary>Chão plano de 32x32; anda-se na altura 4.</summary>
    private static Mundo Plano()
    {
        var mundo = new Mundo(32, 16, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, 4, Pedra);
        return mundo;
    }

    private static Celula Em(int x, int z) => new(x, 4, z);

    private void Passar(double segundos)
    {
        for (var i = 0; i < segundos * Simulacao.Colonia.Colonia.TicksPorSegundo; i++) Colonia.Tick();
    }

    private void Parede(int x, byte bloco)
    {
        for (var z = 0; z < 32; z++)
        for (var y = 4; y < 7; y++)
            _mundo.Definir(x, y, z, bloco);
    }

    [Fact]
    public void Vai_ate_o_destino_a_2_5_blocos_por_segundo()
    {
        var gelmo = Colonia.CriarGelmo("A", Em(2, 2));
        Colonia.OrdenarIr([gelmo], Em(12, 2));
        Passar(3.5);
        Assert.NotEqual(Em(12, 2), gelmo.Celula);
        Passar(1);
        Assert.Equal(Em(12, 2), gelmo.Celula);
        Assert.Empty(Colonia.Tarefas);
    }

    [Fact]
    public void Ordem_direta_comeca_a_andar_em_ate_0_2_segundo()
    {
        var gelmo = Colonia.CriarGelmo("A", Em(2, 2));
        Passar(1);
        var antes = gelmo.Posicao;
        Colonia.OrdenarIr([gelmo], Em(25, 25));
        Passar(0.2);
        Assert.NotEqual(antes, gelmo.Posicao);
    }

    [Fact]
    public void Grupo_recebe_lugares_diferentes()
    {
        var grupo = Enumerable.Range(0, 5).Select(i => Colonia.CriarGelmo("M", Em(2 + i, 2))).ToList();
        Colonia.OrdenarIr(grupo, Em(15, 15));
        Passar(15);
        Assert.Equal(5, grupo.Select(m => m.Celula).Distinct().Count());
        Assert.All(grupo, m => Assert.True(Navegacao.Distancia(m.Celula, Em(15, 15)) <= 2));
    }

    [Fact]
    public void Pega_e_larga()
    {
        var gelmo = Colonia.CriarGelmo("A", Em(2, 2));
        var item = Colonia.CriarItem("base:lenha", Em(6, 2));
        Colonia.OrdenarPegar(gelmo, item);
        Passar(4);
        Assert.Same(item, gelmo.Item);
        Assert.Null(Colonia.ItemEm(Em(6, 2)));

        Colonia.OrdenarLargar(gelmo, Em(10, 10));
        Passar(8);
        Assert.Null(gelmo.Item);
        Assert.Same(item, Colonia.ItemEm(Em(10, 10)));
    }

    [Fact]
    public void Dois_gelmos_nao_disputam_o_mesmo_item()
    {
        var a = Colonia.CriarGelmo("A", Em(2, 2));
        var b = Colonia.CriarGelmo("B", Em(2, 6));
        var item = Colonia.CriarItem("base:lenha", Em(10, 4));
        Colonia.OrdenarPegar(a, item);
        Colonia.OrdenarPegar(b, item);
        Assert.Equal(Motivo.ItemIndisponivel, b.Motivo);
        Passar(6);
        Assert.Same(item, a.Item);
        Assert.Equal(Motivo.ItemIndisponivel, b.Motivo);
    }

    [Fact]
    public void Sem_caminho_mostra_o_motivo_e_retoma_quando_abre()
    {
        Parede(10, Pedra);
        var gelmo = Colonia.CriarGelmo("A", Em(2, 2));
        Colonia.OrdenarIr([gelmo], Em(20, 2));
        Passar(1);
        Assert.Equal(Motivo.SemCaminho, gelmo.Motivo);
        Assert.Equal(EstadoTarefa.Bloqueada, Assert.Single(Colonia.Tarefas).Estado);

        for (var y = 4; y < 7; y++) _mundo.Definir(10, y, 2, CatalogoBlocos.Ar);
        Passar(11);
        Assert.Equal(Em(20, 2), gelmo.Celula);
    }

    [Fact]
    public void Parede_no_meio_do_caminho_faz_desviar()
    {
        var gelmo = Colonia.CriarGelmo("A", Em(2, 2));
        Colonia.OrdenarIr([gelmo], Em(20, 2));
        Passar(1);
        Parede(10, Pedra);
        for (var y = 4; y < 7; y++) _mundo.Definir(10, y, 12, CatalogoBlocos.Ar);
        Passar(20);
        Assert.Equal(Em(20, 2), gelmo.Celula);
    }

    [Fact]
    public void Transporte_e_assumido_por_quem_esta_livre_e_so_comeca_se_puder_entregar()
    {
        var gelmo = Colonia.CriarGelmo("A", Em(2, 2));
        var item = Colonia.CriarItem("base:lenha", Em(5, 5));
        Parede(10, Pedra);
        var impossivel = Colonia.PedirTransporte(item, Em(20, 5));
        Passar(3);
        Assert.Equal(Motivo.SemCaminho, impossivel.Motivo);
        Assert.Equal(Em(5, 5), item.Celula);
        Colonia.Cancelar(impossivel);

        var possivel = Colonia.PedirTransporte(item, Em(5, 20));
        Passar(15);
        Assert.Equal(EstadoTarefa.Concluida, possivel.Estado);
        Assert.Same(item, Colonia.ItemEm(Em(5, 20)));
        Assert.Null(gelmo.Item);
    }

    [Fact]
    public void Ordem_direta_interrompe_transporte_sem_perder_item_nem_reserva()
    {
        var gelmo = Colonia.CriarGelmo("A", Em(2, 2));
        var item = Colonia.CriarItem("base:lenha", Em(4, 2));
        var transporte = Colonia.PedirTransporte(item, Em(25, 2));
        Passar(4);
        Assert.Same(item, gelmo.Item);

        Colonia.OrdenarIr([gelmo], Em(4, 12));
        Assert.Null(gelmo.Item);
        Assert.Null(item.Carregador);
        Assert.Equal(EstadoTarefa.Livre, transporte.Estado);

        Passar(40);
        Assert.Equal(EstadoTarefa.Concluida, transporte.Estado);
        Assert.Empty(Colonia.Reservas.Donos);
    }

    [Fact]
    public void Item_e_gelmo_caem_quando_o_chao_some()
    {
        var gelmo = Colonia.CriarGelmo("A", Em(5, 5));
        var item = Colonia.CriarItem("base:lenha", Em(8, 8));
        _mundo.Definir(5, 3, 5, CatalogoBlocos.Ar);
        _mundo.Definir(8, 3, 8, CatalogoBlocos.Ar);
        Passar(0.1);
        Assert.Equal(3, gelmo.Celula.Y);
        Assert.Equal(3, item.Celula.Y);
        Assert.Same(item, Colonia.ItemEm(item.Celula));
    }

    [Fact]
    public void Busca_concorda_com_exploracao_completa_enquanto_o_terreno_muda()
    {
        var sorteio = new Random(5);
        // Paredes que abrem e fecham criam regiões que se ligam e se separam.
        void Alternar(int x, int z)
        {
            var bloco = _mundo.Obter(x, 4, z) == CatalogoBlocos.Ar ? Pedra : CatalogoBlocos.Ar;
            _mundo.Definir(x, 4, z, bloco);
            _mundo.Definir(x, 5, z, bloco);
        }
        for (var i = 0; i < 32; i++) { Alternar(8, i); Alternar(20, i); if (i is not (8 or 20)) Alternar(i, 16); }

        var navegacao = new Navegacao(_mundo);
        var buscador = new BuscadorDeCaminhos(navegacao);
        _mundo.BlocoMudou += buscador.AoMudarBloco;
        var gelmo = new Gelmo { Id = 1, Nome = "A" };
        int achou = 0, falhou = 0;

        for (var rodada = 0; rodada < 1500; rodada++)
        {
            var i = sorteio.Next(32);
            var (px, pz) = sorteio.Next(3) switch { 0 => (8, i), 1 => (20, i), _ => (i, 16) };
            // Fecha sempre e abre raramente, para sobrarem poucas brechas.
            if (_mundo.Obter(px, 4, pz) == CatalogoBlocos.Ar || sorteio.Next(25) == 0) Alternar(px, pz);

            Celula origem = Em(sorteio.Next(32), sorteio.Next(32)), destino = Em(sorteio.Next(32), sorteio.Next(32));
            if (!navegacao.PodeFicar(origem) || !navegacao.PodeFicar(destino)) continue;
            buscador.Pedir(gelmo, origem, [destino], false);
            buscador.Processar(int.MaxValue);

            var esperado = Alcanca(navegacao, origem, destino);
            Assert.Equal(esperado ? EstadoBusca.Achou : EstadoBusca.Falhou, gelmo.Busca);
            if (esperado) achou++; else falhou++;
        }
        Assert.True(achou > 100 && falhou > 100, $"Cenário pouco variado: {achou} e {falhou}.");
    }

    private static bool Alcanca(Navegacao navegacao, Celula origem, Celula destino)
    {
        var vistos = new HashSet<Celula> { origem };
        var fila = new Queue<Celula>([origem]);
        var vizinhos = new (Celula Celula, float Custo)[Navegacao.MaximoDeVizinhos];
        while (fila.TryDequeue(out var c))
        {
            if (c == destino) return true;
            for (var i = navegacao.Vizinhos(c, vizinhos) - 1; i >= 0; i--)
                if (vistos.Add(vizinhos[i].Celula)) fila.Enqueue(vizinhos[i].Celula);
        }
        return false;
    }

    [Fact]
    public void Raio_acha_o_bloco_e_a_face()
    {
        var impacto = Raio.Lancar(_mundo, new Vector3(5.5f, 10f, 5.5f), new Vector3(0, -1, 0), 50f);
        Assert.Equal(new Impacto(5, 3, 5, 0, 1, 0, 6f), impacto);
        Assert.Null(Raio.Lancar(_mundo, new Vector3(5.5f, 10f, 5.5f), new Vector3(0, 1, 0), 50f));
    }
}

/// <summary>Em classe própria para rodar em paralelo com os testes curtos.</summary>
public class AceitacaoTestes(ITestOutputHelper saida)
{
    private const byte Pedra = 1;

    /// <summary>Teste de aceitação de docs/mecanicas.md: 50 Gelmos, 500 tarefas, terreno mudando.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Ninguem_trava_com_50_gelmos_500_tarefas_e_terreno_mudando(int semente)
    {
        var catalogo = new CatalogoBlocos();
        catalogo.CarregarJson("base", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mods", "base", "blocos.json")));
        var mapa = GeradorTerreno.Gerar(catalogo, semente);
        var mundo = mapa.Mundo;
        var colonia = new Colonia.Colonia(new Navegacao(mundo, mapa.NivelAgua, mapa.Plantas));
        var sorteio = new Random(semente);
        Celula Sortear(int raio)
        {
            int x = 128 + sorteio.Next(-raio, raio), z = 128 + sorteio.Next(-raio, raio);
            return new Celula(x, mundo.AlturaDoChao(x, z), z);
        }

        for (var i = 0; i < 50; i++) colonia.CriarGelmo("M" + i, Sortear(20));
        // O raio de 60 alcança o rio e a outra margem: parte das tarefas é impossível de propósito.
        var tarefas = Enumerable.Range(0, 500)
            .Select(_ => colonia.PedirTransporte(colonia.CriarItem("base:lenha", Sortear(35)), Sortear(60))).ToList();

        var parados = colonia.Gelmos.ToDictionary(m => m, _ => (Posicao: Vector3.Zero, Desde: 0.0));
        var relogio = new Stopwatch();
        double pior = 0, maiorParada = 0;
        const int segundos = 600;
        for (var tick = 0; tick < segundos * 20; tick++)
        {
            if (tick % 10 == 0)
            {
                var c = Sortear(40);
                if (sorteio.Next(2) == 0) mundo.Definir(c.X, c.Y, c.Z, Pedra);
                else if (c.Y > 1) mundo.Definir(c.X, c.Y - 1, c.Z, CatalogoBlocos.Ar);
            }

            relogio.Restart();
            colonia.Tick();
            pior = Math.Max(pior, relogio.Elapsed.TotalMilliseconds);

            var haTarefaLivre = false;
            foreach (var t in colonia.Tarefas) haTarefaLivre |= t.Estado == EstadoTarefa.Livre;
            foreach (var gelmo in colonia.Gelmos)
            {
                var (posicao, desde) = parados[gelmo];
                var motivo = gelmo.Tarefa?.Motivo ?? gelmo.Motivo;
                var semTrabalho = gelmo.Tarefa is null && !haTarefaLivre;
                if (gelmo.Posicao != posicao || motivo != Motivo.Nenhum || semTrabalho) parados[gelmo] = (gelmo.Posicao, colonia.Agora);
                else maiorParada = Math.Max(maiorParada, colonia.Agora - desde);
            }
            foreach (var t in colonia.Reservas.Donos)
                if (!t.Ativa || t.Executor?.Tarefa != t) Assert.Fail($"Reserva órfã da tarefa {t.Id}.");
        }

        var concluidas = tarefas.Count(t => t.Estado == EstadoTarefa.Concluida);
        var motivos = string.Join(", ", tarefas.Where(t => t.Estado != EstadoTarefa.Concluida).CountBy(t => t.Motivo));
        saida.WriteLine($"concluídas {concluidas}/500; restantes: {motivos}; maior parada {maiorParada:0.0} s; pior tick {pior:0.0} ms");

        Assert.True(maiorParada <= 10, $"Alguém ficou {maiorParada:0.0} s parado sem motivo.");
        Assert.All(tarefas, t => Assert.True(t.Estado is EstadoTarefa.Concluida || t.Motivo != Motivo.Nenhum || t.Ativa, $"Tarefa {t.Id} parada sem motivo."));
        Assert.True(concluidas >= 250, $"Só {concluidas} tarefas concluídas.");
        Assert.Equal(500, colonia.Itens.Count);
        Assert.All(colonia.Itens, i => Assert.True(i.Carregador is null ? colonia.ItemEm(i.Celula) == i : i.Carregador.Item == i));
    }
}
