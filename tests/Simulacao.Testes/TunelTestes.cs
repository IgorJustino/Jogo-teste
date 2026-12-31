using Simulacao.Colonia;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class TunelTestes
{
    private const int Chao = 14, Topo = 30, Parede = 12;

    // Um paredão que começa em z = 12.
    private static Colonia.Colonia Criar(int gelmos = 0)
    {
        var mundo = new Mundo(48, 48, 48);
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++) mundo.PreencherColuna(x, z, 0, z < Parede ? Chao : Topo, Base.Blocos.IndiceDe("base:pedra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo, 0, []), Base.Tudo, []);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo($"G{i}", new(20 + i, Chao, 8));
        return colonia;
    }

    private static Tunel Entrar(int largura, int passo = 0, int comprimento = Tunel.ComprimentoInicial) => Tunel.Novo(largura, new(22, Chao, Parede), 0, 1, passo, comprimento);

    private static Colonia.Colonia Reabrir(Colonia.Colonia colonia) =>
        Partidas.Carregar(Partidas.Capturar(colonia, DateTimeOffset.UnixEpoch, ["base"], "Teste", null).Gravar(), Base.Tudo, ["base"]).Colonia;

    private static int CavarTudo(Colonia.Colonia colonia, int limite = 1500)
    {
        var segundos = 0;
        for (; segundos < limite && colonia.Tarefas.Any(t => t.Tipo == TipoTarefa.Cavar && t.Estado != EstadoTarefa.Concluida); segundos++)
            for (var i = 0; i < 20; i++)
            {
                colonia.Tick();
                Assert.Empty(colonia.Escadas);
            }
        Assert.True(segundos < limite, string.Join(", ", colonia.Tarefas.Where(t => t.Tipo == TipoTarefa.Cavar).Take(12).Select(t => $"{t.Destino} {t.Estado} {t.Motivo}")));
        Assert.Empty(colonia.Quedas);
        return segundos;
    }

    /// <summary>Todo lugar de pisar do molde se alcança andando de fora, menos onde ficou um pilar.</summary>
    private static void Percorrer(Colonia.Colonia colonia, Tunel tunel, IReadOnlyList<Celula> pilares)
    {
        var nav = new Navegacao(colonia.Mundo, 0, []);
        var fora = new Celula(22, Chao, 5);
        var (vistas, fila) = (new HashSet<Celula> { fora }, new Queue<Celula>([fora]));
        Span<(Celula, float)> vizinhos = stackalloc (Celula, float)[Navegacao.MaximoDeVizinhos];
        while (fila.TryDequeue(out var c))
            foreach (var (v, _) in vizinhos[..nav.Vizinhos(c, vizinhos)])
                if (vistas.Add(v)) fila.Enqueue(v);
        foreach (var t in tunel.Trechos)
            for (var i = 0; i < t.Comprimento; i++)
            for (var s = -tunel.Raio; s <= tunel.Raio; s++)
            {
                var c = t.Meio(i);
                c = new(c.X - t.Dz * s, c.Y + Math.Max(t.Passo, 0), c.Z + t.Dx * s);
                if (pilares.Any(p => p.X == c.X && p.Z == c.Z)) continue;
                Assert.True(vistas.Contains(c), $"não se chega a {c}, fatia {i} de {t}");
            }
    }

    [Theory]
    [InlineData(3, 18)]
    [InlineData(5, 30)]
    public void O_molde_novo_tem_a_largura_pedida_tres_de_altura_e_dois_de_fundo(int largura, int blocos)
    {
        var plano = Criar().PlanejarTunel(Entrar(largura));
        Assert.Equal((Motivo.Nenhum, blocos, 0, 0), (plano.Motivo, plano.Cavar.Count, plano.Escada.Count, plano.Pilares.Count));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(5, 0)]
    [InlineData(3, -1)]
    [InlineData(3, 1)]
    [InlineData(5, -1)]
    [InlineData(5, 1)]
    public void Puxando_de_quatro_em_quatro_os_Gelmos_chegam_ao_fim(int largura, int passo)
    {
        var colonia = Criar(4);
        var tunel = Entrar(largura).Puxar(0, passo, Tunel.PassoDePuxar);
        var ultimo = tunel.Trechos.Count - 1;
        tunel = tunel.Puxar(ultimo, passo, Tunel.PassoDePuxar);
        Assert.Equal(10, tunel.Comprimento);
        var plano = colonia.PlanejarTunel(tunel);
        Assert.Equal(Motivo.Nenhum, plano.Motivo);
        Assert.Equal(passo == 0 ? 0 : 8 * largura, plano.Escada.Count);
        Assert.Equal(plano.Blocos, colonia.PedirTunel(plano));

        for (var i = 0; i < 20 * 20; i++) colonia.Tick();
        colonia = Reabrir(colonia);
        CavarTudo(colonia);
        Assert.All(plano.Escada, e => Assert.Equal("base:escada", colonia.Mundo.PecaEm(e.Lugar)?.Forma.Id));
        Percorrer(colonia, tunel, plano.Pilares);
    }

    [Fact]
    public void A_frente_avanca_inteira_uma_fatia_por_vez()
    {
        var colonia = Criar(4);
        colonia.PedirTunel(colonia.PlanejarTunel(Entrar(3, comprimento: 10)));
        for (var i = 0; i < 20 * 400 && colonia.Tarefas.Any(t => t.Tipo == TipoTarefa.Cavar); i++)
        {
            colonia.Tick();
            var fatias = colonia.Tarefas.Where(t => t.Tipo == TipoTarefa.Cavar && t.Estado != EstadoTarefa.Concluida).Select(t => t.Destino.Z).ToList();
            if (fatias.Count == 0) break;
            for (var z = fatias.Min() + 2; z < Parede + 10; z++)
                for (var y = Chao; y < Chao + 3; y++) Assert.NotEqual(0, colonia.Mundo.Obter(22, y, z));
        }
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(5, 0)]
    [InlineData(3, -1)]
    [InlineData(5, 1)]
    public void O_ramal_sai_da_lateral_sem_o_teto_cair(int largura, int passo)
    {
        var colonia = Criar(4);
        var tunel = Entrar(largura, comprimento: 14);
        Assert.True(tunel.AceitaRamal(0));
        foreach (var lado in new[] { -1, 1 }) tunel = tunel with { Trechos = [.. tunel.Trechos, tunel.Ramal(0, lado, 7, passo, 8)] };
        var plano = colonia.PlanejarTunel(tunel);
        Assert.Equal(Motivo.Nenhum, plano.Motivo);
        colonia.PedirTunel(plano);
        CavarTudo(colonia, 3000);
        Percorrer(colonia, tunel, plano.Pilares);
    }

    [Fact]
    public void O_molde_fica_depois_de_cavado_e_pode_crescer()
    {
        var colonia = Criar(3);
        colonia.PedirTunel(colonia.PlanejarTunel(Entrar(3)));
        var setor = Assert.Single(colonia.Setores);
        Assert.Equal((TipoSetor.Mineracao, "Túnel 1"), (setor.Tipo, setor.Nome));
        CavarTudo(colonia);
        colonia = Reabrir(colonia);
        setor = Assert.Single(colonia.Setores);
        var antigo = Assert.IsType<Tunel>(setor.Molde);
        var resumo = colonia.ResumirSetores()[setor];
        Assert.Equal((18, 18), (resumo.Feitos, resumo.Total));

        // O que o jogador construiu lá dentro não vira ordem de cavar.
        colonia.Mundo.Definir(21, Chao, Parede, Base.Blocos.IndiceDe("base:pedra"));
        var maior = antigo.Puxar(0, 0, Tunel.PassoDePuxar);
        Assert.Equal(36, colonia.PedirTunel(colonia.PlanejarTunel(maior, antigo), setor));
        Assert.Same(setor, Assert.Single(colonia.Setores));
        resumo = colonia.ResumirSetores()[setor];
        Assert.Equal((18, 54), (resumo.Feitos, resumo.Total));
        CavarTudo(colonia);
        Assert.NotEqual(0, colonia.Mundo.Obter(21, Chao, Parede));

        colonia.DesfazerSetor(setor);
        Assert.Empty(colonia.Setores);
    }

    [Fact]
    public void O_buraco_tambem_fica_e_cresce_com_a_mesma_escada()
    {
        var colonia = Criar(3);
        colonia.PedirBuraco(colonia.PlanejarBuraco(new(20, 0, 2), new(25, 0, 7), Chao - 3, 0));
        CavarTudo(colonia);
        colonia = Reabrir(colonia);
        var setor = Assert.Single(colonia.Setores);
        var antigo = Assert.IsType<Buraco>(setor.Molde);
        Assert.Equal("Buraco 1", setor.Nome);

        var plano = colonia.PlanejarBuraco(antigo.Menor, antigo.Maior with { X = antigo.Maior.X + 3 }, antigo.Menor.Y - 2, antigo.Lado, antigo);
        Assert.Equal((Motivo.Nenhum, antigo.Lado, 5), (plano.Motivo, plano.Lado, plano.Escada.Count));
        Assert.True(colonia.PedirBuraco(plano, setor) > 0);
        Assert.Same(setor, Assert.Single(colonia.Setores));
        CavarTudo(colonia);
        for (var i = 0; i < plano.Escada.Count; i++) Assert.Equal("base:escada", colonia.Mundo.PecaEm(plano.Escada[i].Lugar)?.Forma.Id);
        for (var x = 20; x <= 28; x++) Assert.True(colonia.Mundo.AlturaDoChao(x, 5) <= Chao - 1, $"coluna {x}");
        Assert.Equal(Chao - 5, colonia.Mundo.AlturaDoChao(27, 5));
    }

    [Fact]
    public void Cada_molde_tem_o_seu_item_e_a_ordem_avulsa_nao_entra_nele()
    {
        var colonia = Criar();
        colonia.PedirTunel(colonia.PlanejarTunel(Entrar(3)));
        colonia.PedirTunel(colonia.PlanejarTunel(Tunel.Novo(5, new(35, Chao, Parede), 0, 1, 0, 2)));
        colonia.PedirBuraco(colonia.PlanejarBuraco(new(2, 0, 2), new(6, 0, 6), Chao - 3, 0));
        var avulso = colonia.PedirCavar(new(40, Chao - 1, 4))!;
        Assert.Equal(["Túnel 1", "Túnel 2", "Buraco 1", "Mineração 1"], colonia.Setores.Select(s => s.Nome));
        Assert.Null(avulso.Setor!.Molde);
        // Repetir um molde não cria item vazio.
        Assert.Equal(0, colonia.PedirTunel(colonia.PlanejarTunel(Entrar(3))));
        Assert.Equal(4, colonia.Setores.Count);
    }

    [Fact]
    public void A_picareta_marca_minerio_e_pedra_a_mostra_e_poupa_terra_e_construcao()
    {
        var colonia = Criar();
        void Por(int x, int y, string bloco) => colonia.Mundo.Definir(x, y, 4, Base.Blocos.IndiceDe(bloco));
        Por(10, Chao - 1, "base:grama");
        Por(11, Chao - 1, "base:grama");
        Por(11, Chao, "base:pedra_cobre");
        Por(11, Chao + 1, "base:pedra_cobre");
        Por(12, Chao, "base:pedra_talhada");
        Assert.Equal(3, colonia.PedirMinerar(new(10, Chao, 4), new(13, Chao, 4)));
        Assert.Equal([(11, Chao), (11, Chao + 1), (13, Chao - 1)], colonia.Tarefas.Select(t => (t.Destino.X, t.Destino.Y)).Order());
    }

    [Fact]
    public void Um_bloco_do_chao_ou_da_construcao_se_marca_e_desmarca()
    {
        var colonia = Criar();
        colonia.Mundo.Definir(12, Chao, 4, Base.Blocos.IndiceDe("base:pedra_talhada"));
        foreach (var c in new Celula[] { new(10, Chao - 1, 4), new(12, Chao, 4) })
        {
            Assert.True(colonia.AlternarCavar(c));
            Assert.Equal(c, Assert.Single(colonia.Tarefas).Destino);
            Assert.False(colonia.AlternarCavar(c));
            Assert.DoesNotContain(colonia.Tarefas, t => t.Estado != EstadoTarefa.Concluida);
        }
        colonia.CriarPosto("base:bancada", new(20, Chao, 4));
        Assert.Null(colonia.AlternarCavar(new(20, Chao - 1, 4)));
        Assert.Null(colonia.AlternarCavar(new(10, 0, 4)));
    }

    [Fact]
    public void Nao_se_abre_tunel_fora_do_mapa_nem_embaixo_de_um_posto()
    {
        var colonia = Criar();
        Assert.Equal(Motivo.DestinoInvalido, colonia.PlanejarTunel(Entrar(3, comprimento: 40)).Motivo);
        colonia.CriarPosto("base:bancada", new(21, Chao, 8));
        var plano = colonia.PlanejarTunel(Tunel.Novo(3, new(22, Chao - 3, 7), 0, 1, 0, 6));
        Assert.Equal(Motivo.DestinoOcupado, plano.Motivo);
        Assert.Equal(0, colonia.PedirTunel(plano));
    }
}
