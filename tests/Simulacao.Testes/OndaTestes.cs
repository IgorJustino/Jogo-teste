using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

public class OndaTestes(ITestOutputHelper saida)
{
    private static Colonia.Colonia Criar(bool calendario = true, bool coracao = false, Mundo? terreno = null)
    {
        var mundo = terreno ?? new Mundo(48, 32, 48);
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++) mundo.PreencherColuna(x, z, 0, 8, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo), Base.Tudo);
        if (coracao) colonia.CriarPosto("base:coracao", new Celula(23, 8, 23));
        if (calendario) colonia.IniciarCalendario();
        return colonia;
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < (int)Math.Round(segundos * Colonia.Colonia.TicksPorSegundo); i++) colonia.Tick();
    }

    private static void Entardecer(Colonia.Colonia colonia, int noite)
    {
        while (colonia.Calendario!.Dia < noite || colonia.Calendario.Fase == FaseDoDia.Dia)
            colonia.PularParaProximoEntardecer();
    }

    private static void Por(Oco oco, int x, int z)
    {
        oco.Celula = new Celula(x, 8, z);
        oco.Posicao = oco.PosicaoAnterior = oco.Celula.Centro;
        oco.Rota.Clear();
        oco.Busca = null;
        oco.Passo = 0;
    }

    [Fact]
    public void Fases_horarios_e_ataques_aos_15_aos_28_e_a_cada_12_minutos()
    {
        var calendario = new Calendario(Base.Tudo.Invasoes!);
        void Conferir(double minuto, int dia, FaseDoDia fase, double fracao, double ateOAtaque)
        {
            calendario.Atualizar((long)(minuto * 60 * 20));
            Assert.Equal((dia, fase), (calendario.Dia, calendario.Fase));
            Assert.Equal(fracao, calendario.FracaoDaFase, 6);
            Assert.Equal(ateOAtaque * 60, calendario.SegundosAteProximoAtaque, 6);
        }
        Conferir(0, 1, FaseDoDia.Dia, 0, 15);
        Conferir(13, 1, FaseDoDia.Entardecer, 0, 2);
        Conferir(14, 1, FaseDoDia.Entardecer, 0.5, 1);
        Conferir(15, 1, FaseDoDia.Noite, 0, 13);
        Conferir(19, 2, FaseDoDia.Dia, 0, 9);
        Conferir(28, 2, FaseDoDia.Noite, 0, 12);
        Conferir(32, 3, FaseDoDia.Dia, 0, 8);
        Conferir(35, 3, FaseDoDia.Dia, 0.5, 5);
        Conferir(40, 3, FaseDoDia.Noite, 0, 12);
        Assert.Equal(100 * 60, calendario.InicioDaNoite(8));
        Assert.Equal(304 * 60, calendario.InicioDaNoite(25));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(8, 8)]
    [InlineData(9, 8)]
    [InlineData(10, 9)]
    [InlineData(16, 12)]
    [InlineData(25, 16)]
    [InlineData(50, 25)]
    [InlineData(70, 30)]
    [InlineData(500, 30)]
    public void A_quantidade_sobe_ate_a_onda_70(int onda, int ocos)
    {
        var calendario = new Calendario(Base.Tudo.Invasoes!);
        Assert.Equal((onda, ocos), (calendario.Onda(onda), calendario.Quantidade(onda)));
    }

    [Theory]
    [InlineData(1, 250, 10)]
    [InlineData(2, 277, 11)]
    [InlineData(4, 330, 13)]
    [InlineData(6, 390, 15)]
    [InlineData(7, 495, 19.5)]
    [InlineData(8, 600, 24)]
    [InlineData(25, 950, 36)]
    [InlineData(500, 1050, 40)]
    public void Vida_e_golpe_sobem_com_a_onda(int onda, float vida, float golpe)
    {
        var calendario = new Calendario(Base.Tudo.Invasoes!);
        Assert.Equal((vida, golpe), (calendario.Vida(onda), calendario.Golpe(onda)));
    }

    [Fact]
    public void Oco_da_onda_entra_mais_forte_e_o_chamado_por_teste_continua_comum()
    {
        var colonia = Criar();
        Entardecer(colonia, 8);
        Passar(colonia, 120);
        var oco = Assert.Single(colonia.Ocos);
        Assert.Equal((600f, 600f, 24f), (oco.Vida, oco.VidaCheia, oco.Dano));
        var comum = colonia.ChamarOco()!;
        Assert.Equal((Oco.VidaComum, Oco.VidaComum, Oco.GolpeComum), (comum.Vida, comum.VidaCheia, comum.Dano));
        // Um Gelmo com o cristal na mão, ao lado dele, leva o golpe desta onda.
        colonia.Ocos.ToList().ForEach(o => Por(o, o == oco ? 20 : 40, 20));
        var gelmo = colonia.CriarGelmo("Alvo", new Celula(21, 8, 20));
        colonia.OrdenarAtacar([gelmo], oco);
        for (var i = 0; i < 60 && gelmo.Vida >= 100f; i++) colonia.Tick();
        Assert.InRange(gelmo.Vida, 75.9f, 76.5f);
    }

    [Theory]
    [InlineData(1, 1, 1, 300)]
    [InlineData(2, 2, 1, 300)]
    [InlineData(3, 3, 1, 300)]
    [InlineData(4, 4, 2, 300)]
    [InlineData(8, 8, 2, 300)]
    [InlineData(16, 12, 2, 200)]
    [InlineData(25, 16, 2, 150)]
    [InlineData(70, 30, 2, 80)]
    public void Noites_quantidades_lados_e_intervalo_real_entre_as_chegadas(int noite, int quantidade, int lados, int ticks)
    {
        var colonia = Criar();
        Entardecer(colonia, noite);
        Passar(colonia, 59.95);
        Assert.Null(colonia.OndaAtual?.Noite == noite ? colonia.OndaAtual : null);
        colonia.Tick();
        var onda = colonia.OndaAtual!;
        Assert.Equal((noite, quantidade, lados), (onda.Noite, onda.Quantidade, onda.Entradas.Count));
        Assert.Empty(colonia.Ocos);
        Passar(colonia, 60);
        Assert.Equal(1, onda.Entraram);
        Assert.Equal(onda.Entradas[0].Celula, colonia.Ocos[0].Saida);
        Por(colonia.Ocos[0], 20, 20);
        for (var i = 1; i < quantidade; i++)
        {
            for (var t = 1; t < ticks; t++) colonia.Tick();
            Assert.Equal(i, onda.Entraram);
            colonia.Tick();
            Assert.Equal(i + 1, onda.Entraram);
            Assert.Contains(colonia.Ocos, o => o.Saida == onda.Entradas[i % lados].Celula);
            Por(colonia.Ocos[^1], 10 + i % 10 * 2, 20 + i / 10 * 2);
        }
        Assert.Equal(FaseDoDia.Noite, colonia.Calendario!.Fase);
        Assert.True(colonia.Calendario.FracaoDaFase <= 0.5);
        Assert.True(colonia.Calendario.TemAtaque(noite + 1));
    }

    [Fact]
    public void Aviso_escolhe_bordas_deterministas_e_com_coordenadas_corretas()
    {
        var vistas = new HashSet<BordaDoMapa>();
        for (var noite = 1; noite <= 4; noite++)
        {
            var a = Criar();
            var b = Criar();
            Entardecer(a, noite);
            Entardecer(b, noite);
            Passar(a, 60);
            Passar(b, 60);
            Assert.Equal(a.OndaAtual!.Entradas, b.OndaAtual!.Entradas);
            foreach (var entrada in a.OndaAtual.Entradas)
            {
                vistas.Add(entrada.Borda);
                Assert.True(entrada.Borda switch
                {
                    BordaDoMapa.Norte => entrada.Celula.Z == 0,
                    BordaDoMapa.Sul => entrada.Celula.Z == 47,
                    BordaDoMapa.Oeste => entrada.Celula.X == 0,
                    _ => entrada.Celula.X == 47,
                });
            }
        }
        Assert.Equal(4, vistas.Count);
    }

    [Fact]
    public void Sem_borda_ou_sem_segundo_lado_o_motivo_fica_visivel()
    {
        var colonia = new Colonia.Colonia(new Navegacao(new Mundo(16, 16, 16)), Base.Tudo);
        colonia.IniciarCalendario();
        Entardecer(colonia, 1);
        Passar(colonia, 120);
        Assert.NotNull(colonia.OndaAtual!.Motivo);
        Assert.Empty(colonia.Ocos);
        Assert.Equal(0, colonia.OndaAtual.Entraram);
    }

    [Theory]
    [InlineData(BordaDoMapa.Norte)]
    [InlineData(BordaDoMapa.Sul)]
    [InlineData(BordaDoMapa.Leste)]
    [InlineData(BordaDoMapa.Oeste)]
    public void Usa_so_borda_com_entrada_e_mostra_quando_falta_o_segundo_lado(BordaDoMapa borda)
    {
        var mundo = new Mundo(16, 16, 16);
        var x = borda == BordaDoMapa.Oeste ? 0 : borda == BordaDoMapa.Leste ? 15 : 8;
        var z = borda == BordaDoMapa.Norte ? 0 : borda == BordaDoMapa.Sul ? 15 : 8;
        mundo.PreencherColuna(x, z, 0, 8, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo), Base.Tudo);
        colonia.IniciarCalendario();
        Entardecer(colonia, 1);
        Passar(colonia, 120);
        Assert.Null(colonia.OndaAtual!.Motivo);
        Assert.Equal(borda, Assert.Single(colonia.OndaAtual.Entradas).Borda);
        Assert.Equal(new Celula(x, 8, z), Assert.Single(colonia.Ocos).Saida);
        Entardecer(colonia, 4);
        Passar(colonia, 120);
        Assert.NotNull(colonia.OndaAtual!.Motivo);
        Assert.Single(colonia.OndaAtual.Entradas);
        Assert.Equal(0, colonia.OndaAtual.Entraram);
    }

    [Fact]
    public void Amanhecer_natural_emite_evento_e_preserva_o_oco_do_F9()
    {
        var colonia = Criar(coracao: true);
        Entardecer(colonia, 1);
        Passar(colonia, 120);
        var natural = Assert.Single(colonia.Ocos);
        var manual = colonia.ChamarOco()!;
        var caiu = new List<Oco>();
        colonia.OcoCaiu += caiu.Add;
        for (var i = 0; i < 240 * 20 - 1; i++)
        {
            Por(natural, 10, 10);
            Por(manual, 10, 12);
            colonia.Tick();
        }
        Assert.Contains(natural, colonia.Ocos);
        Assert.Empty(caiu);
        colonia.Tick();
        Assert.Equal(2, colonia.Calendario!.Dia);
        Assert.Equal(FaseDoDia.Dia, colonia.Calendario.Fase);
        Assert.Equal(natural, Assert.Single(caiu));
        Assert.Contains(manual, colonia.Ocos);
        Assert.True(colonia.OndaAtual!.Cancelada);
    }

    [Fact]
    public void Amanhecer_desfaz_so_os_da_onda_sem_cristal_e_cancela_as_entradas()
    {
        var colonia = Criar();
        Entardecer(colonia, 4);
        Passar(colonia, 120);
        var natural = Assert.Single(colonia.Ocos);
        var manual = colonia.ChamarOco()!;
        var caiu = new List<Oco>();
        colonia.OcoCaiu += caiu.Add;
        var onda = colonia.OndaAtual!;
        // O pulo cruza o amanhecer sem executar os segundos restantes da noite.
        colonia.PularParaProximoEntardecer();
        Assert.True(onda.Cancelada);
        Assert.Equal(1, onda.Entraram);
        Assert.Contains(natural, caiu);
        Assert.DoesNotContain(manual, caiu);
        Assert.Contains(manual, colonia.Ocos);
    }

    [Fact]
    public void Portador_da_onda_continua_no_amanhecer_natural()
    {
        var colonia = Criar();
        Entardecer(colonia, 1);
        Passar(colonia, 120);
        var portador = Assert.Single(colonia.Ocos);
        portador.ComCoracao = true;
        Por(portador, 24, 24);
        // Chega ao último tick da noite pelo relógio, sem acelerar a fuga.
        var calendario = colonia.Calendario!;
        // Mantém o portador longe da saída para isolar a regra do amanhecer.
        for (var i = 0; i < 240 * 20; i++)
        {
            Por(portador, 24, 24);
            colonia.Tick();
        }
        Assert.Equal(2, calendario.Dia);
        Assert.Contains(portador, colonia.Ocos);
        Assert.True(portador.ComCoracao);
        Assert.False(colonia.Acabou);
    }

    [Fact]
    public void F9_funciona_de_dia_e_de_noite_sem_ligar_calendario()
    {
        var colonia = Criar(false);
        Assert.False(colonia.ChamarOco()!.DaOnda);
        Passar(colonia, 120);
        Assert.Null(colonia.Calendario);
        Assert.Null(colonia.OndaAtual);
        var partida = Criar();
        Assert.False(partida.ChamarOco()!.DaOnda);
        Entardecer(partida, 1);
        Passar(partida, 120);
        Assert.False(partida.ChamarOco()!.DaOnda);
    }

    [Fact]
    public void Colonia_sem_calendario_nao_recebe_ondas()
    {
        var colonia = Criar(false);
        for (var i = 0; i < 20; i++) colonia.PularParaProximoEntardecer();
        Passar(colonia, 120);
        Assert.Empty(colonia.Ocos);
        Assert.Null(colonia.OndaAtual);
        Assert.Null(colonia.Calendario);
    }

    [Fact]
    public void Ponto_tampado_nao_segura_a_onda_ela_entra_ao_lado_na_mesma_borda()
    {
        var mundo = new Mundo(48, 32, 48);
        var colonia = Criar(terreno: mundo);
        Entardecer(colonia, 2);
        Passar(colonia, 60);
        var onda = colonia.OndaAtual!;
        var entrada = Assert.Single(onda.Entradas);
        mundo.Definir(entrada.Celula.X, entrada.Celula.Y, entrada.Celula.Z, Base.Blocos.IndiceDe("base:pedra_talhada"));
        mundo.Definir(entrada.Celula.X, entrada.Celula.Y + 1, entrada.Celula.Z, Base.Blocos.IndiceDe("base:pedra_talhada"));
        Passar(colonia, 62);
        var oco = Assert.Single(colonia.Ocos);
        Assert.Null(onda.Motivo);
        Assert.NotEqual(entrada.Celula, oco.Saida);
        Assert.True(entrada.Borda is BordaDoMapa.Norte or BordaDoMapa.Sul ? oco.Saida.Z == entrada.Celula.Z : oco.Saida.X == entrada.Celula.X);
    }

    [Fact]
    public void Borda_toda_tampada_espera_com_motivo_retoma_e_nao_acumula_chegadas()
    {
        var mundo = new Mundo(48, 32, 48);
        var colonia = Criar(terreno: mundo);
        Entardecer(colonia, 2);
        Passar(colonia, 60);
        var onda = colonia.OndaAtual!;
        var (borda, entrada) = Assert.Single(onda.Entradas);
        void Tampar(byte bloco)
        {
            for (var i = 0; i < 48; i++)
            for (var y = entrada.Y; y < 32; y++)
                if (borda is BordaDoMapa.Norte or BordaDoMapa.Sul) mundo.Definir(i, y, entrada.Z, bloco);
                else mundo.Definir(entrada.X, y, i, bloco);
        }
        Tampar(Base.Blocos.IndiceDe("base:pedra_talhada"));
        Passar(colonia, 90);
        Assert.NotNull(onda.Motivo);
        Assert.Equal(0, onda.Entraram);
        Tampar(CatalogoBlocos.Ar);
        colonia.Tick();
        Assert.Equal(1, onda.Entraram);
        Assert.Null(onda.Motivo);
        // As chegadas perdidas não entram todas de uma vez.
        Passar(colonia, 10);
        Assert.Equal(1, onda.Entraram);
        Passar(colonia, 6);
        Assert.Equal(2, onda.Entraram);
        Assert.Equal(2, colonia.Ocos.Select(o => o.Saida).Distinct().Count());
    }

    [Fact]
    public void Pular_entardecer_nao_avanca_tick_fome_planta_ou_tarefa()
    {
        var colonia = Criar(coracao: true);
        var gelmo = colonia.CriarGelmo("Teste", new Celula(18, 8, 18));
        Assert.NotNull(colonia.PedirPlantio(new Celula(12, 8, 12), "base:pinheiro"));
        Passar(colonia, 20);
        Assert.Equal(1, colonia.Mudas);
        var cresceu = 0;
        colonia.PlantaCriada += _ => cresceu++;
        colonia.OrdenarIr([gelmo], new Celula(30, 8, 30));
        var tarefa = colonia.Tarefas.Single();
        var validade = tarefa.ValidadeDasReservas;
        var agora = colonia.Agora;
        var saciedade = gelmo.Saciedade;
        var celula = gelmo.Celula;
        Entardecer(colonia, 1);
        Assert.Equal(agora, colonia.Agora);
        Assert.Equal(saciedade, gelmo.Saciedade);
        Assert.Equal(validade, tarefa.ValidadeDasReservas);
        Assert.Equal(FaseDoDia.Entardecer, colonia.Calendario!.Fase);
        Assert.Equal(0, colonia.Calendario.FracaoDaFase);
        Assert.Equal(120, colonia.Calendario.SegundosAteProximoAtaque);
        Assert.Equal(celula, gelmo.Celula);
        Assert.Same(tarefa, gelmo.Tarefa);
        Passar(colonia, 1);
        Assert.Equal(1, colonia.Mudas);
        Assert.Equal(0, cresceu);
    }

    [Fact]
    public void Dois_arrancando_nao_duplicam_cristal_e_o_outro_escolta()
    {
        var colonia = Criar(false, true);
        var a = colonia.ChamarOco()!;
        var b = colonia.ChamarOco()!;
        Por(a, 22, 24);
        Por(b, 24, 22);
        a.Tempo = b.Tempo = 4;
        colonia.Tick();
        Assert.Single(colonia.Ocos, o => o.ComCoracao);
        Passar(colonia, 1);
        var escolta = Assert.Single(colonia.Ocos, o => !o.ComCoracao);
        Assert.True(escolta.Escoltando);
        Assert.Equal(0, escolta.Perdido);
        Assert.DoesNotContain(colonia.Itens, i => i.Tipo == Colonia.Colonia.CristalDoCoracao);
        for (var i = 0; i < 200; i++)
        {
            colonia.Tick();
            Assert.Single(colonia.Ocos, o => o.ComCoracao);
            Assert.Equal(colonia.Ocos.Count, colonia.Ocos.Select(o => o.Celula).Distinct().Count());
        }
    }

    [Fact]
    public void Escolta_luta_com_gelmo_a_quatro_blocos_do_portador()
    {
        var colonia = Criar(false, true);
        var portador = colonia.ChamarOco()!;
        var escolta = colonia.ChamarOco()!;
        portador.ComCoracao = true;
        colonia.Postos.Single().SemCristal = true;
        Por(portador, 21, 20);
        Por(escolta, 21, 22);
        var gelmo = colonia.CriarGelmo("Ameaça", new Celula(22, 8, 23));
        // Ordem direta evita que a defesa automática escolha o inimigo por nós.
        colonia.OrdenarIr([gelmo], gelmo.Celula);
        for (var i = 0; i < 30; i++)
        {
            Por(portador, 21, 20);
            colonia.Tick();
        }
        Assert.True(escolta.Escoltando);
        Assert.True(gelmo.Vida < 100);
    }

    [Fact]
    public void Portador_cai_e_outro_pega_o_cristal_do_chao()
    {
        var colonia = Criar(false, true);
        var portador = colonia.ChamarOco()!;
        var outro = colonia.ChamarOco()!;
        portador.ComCoracao = true;
        colonia.Postos.Single().SemCristal = true;
        Por(portador, 21, 20);
        Por(outro, 22, 20);
        portador.Vida = 8;
        var gelmo = colonia.CriarGelmo("Defensor", new Celula(20, 8, 20));
        colonia.OrdenarAtacar([gelmo], portador);
        gelmo.Golpe = 1;
        colonia.Tick();
        Assert.DoesNotContain(portador, colonia.Ocos);
        Assert.Single(colonia.Itens, i => i.Tipo == Colonia.Colonia.CristalDoCoracao);
        colonia.OrdenarIr([gelmo], new Celula(5, 8, 5));
        Passar(colonia, 2);
        Assert.True(outro.ComCoracao);
        Assert.DoesNotContain(colonia.Itens, i => i.Tipo == Colonia.Colonia.CristalDoCoracao);
    }

    [Fact]
    public void Dois_ocos_atravessam_a_mesma_porta_e_o_portador_consegue_voltar()
    {
        var mundo = new Mundo(48, 32, 48);
        var colonia = Criar(false, true, mundo);
        var porta = colonia.CriarPosto("base:porta_madeira", new Celula(24, 8, 19))!;
        var gelmo = colonia.CriarGelmo("Montador", new Celula(20, 8, 16));
        foreach (var (item, quantidade) in porta.Tipo.Custo!) colonia.CriarItem(item, new Celula(20, 8, 18), quantidade);
        for (var i = 0; i < 60 * 20 && !porta.Pronto; i++) colonia.Tick();
        Assert.True(porta.Pronto);
        colonia.OrdenarIr([gelmo], new Celula(3, 8, 3));
        for (var x = 0; x < 48; x++)
        for (var y = 8; y < 12; y++)
            if (x != 24) mundo.Definir(x, y, 20, Base.Blocos.IndiceDe("base:pedra_talhada"));
        var a = colonia.ChamarOco()!;
        var b = colonia.ChamarOco()!;
        Por(a, 24, 17);
        Por(b, 24, 16);
        var inicio = colonia.Agora;
        while (!colonia.Acabou && colonia.Agora - inicio < 120)
        {
            colonia.Tick();
            Assert.NotEqual(a.Celula, b.Celula);
            Assert.InRange(colonia.Ocos.Count(o => o.ComCoracao), 0, 1);
        }
        Assert.DoesNotContain(porta, colonia.Postos);
        Assert.True(colonia.Acabou, "O portador precisa conseguir sair de volta pela passagem.");
    }

    [Fact]
    public void Caminho_quente_da_escolta_e_do_movimento_reaproveita_buffers()
    {
        var colonia = Criar(false, true);
        var portador = colonia.ChamarOco()!;
        var escolta = colonia.ChamarOco()!;
        portador.ComCoracao = true;
        colonia.Postos.Single().SemCristal = true;
        Por(portador, 20, 20);
        Por(escolta, 19, 22);
        var atualizar = typeof(Colonia.Colonia).GetMethod("AtualizarOcos", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .CreateDelegate<Action>(colonia);
        // Aquece o A*, as listas e o código compilado antes de medir o trecho repetido.
        for (var i = 0; i < 10; i++)
        {
            Por(portador, 20, 20);
            Por(escolta, 19, 22);
            for (var passo = 0; passo < 30; passo++) atualizar();
        }
        var antes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 10; i++)
        {
            Por(portador, 20, 20);
            Por(escolta, 19, 22);
            for (var passo = 0; passo < 30; passo++) atualizar();
        }
        var alocados = GC.GetAllocatedBytesForCurrentThread() - antes;
        Assert.Equal(0, alocados);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(1, 3)]
    [InlineData(1, 4)]
    [InlineData(7, 1)]
    [InlineData(7, 2)]
    [InlineData(7, 3)]
    [InlineData(7, 4)]
    [InlineData(42, 1)]
    [InlineData(42, 2)]
    [InlineData(42, 3)]
    [InlineData(42, 4)]
    public void Mapa_real_primeira_onda_vencida_e_relatorio_das_demais(int semente, int quantidade)
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, semente);
        var colonia = InicioDeJogo.Criar(mapa, Base.Tudo);
        Entardecer(colonia, quantidade);
        Passar(colonia, 120);
        var inicio = colonia.Agora;
        while (!colonia.Acabou && colonia.Agora - inicio < 240 &&
            (colonia.Ocos.Count > 0 || colonia.OndaAtual!.Entraram < quantidade)) colonia.Tick();
        var coracao = colonia.Postos.Single(p => p.Tipo.Id == Colonia.Colonia.Coracao);
        saida.WriteLine($"ONDA semente {semente}, {quantidade} Ocos: entraram {colonia.OndaAtual!.Entraram}, fim em {colonia.Agora - inicio:0.0} s; derrota {colonia.Acabou}, Ocos restantes {colonia.Ocos.Count}, Coração fora {coracao.SemCristal}; desmaiados {colonia.Gelmos.Count(g => g.Desmaiado)}, feridos {colonia.Gelmos.Count(g => g.Ferido)}; vidas [{string.Join(", ", colonia.Gelmos.Select(g => g.Vida.ToString("0.0")))}]");
        if (quantidade == 1)
        {
            Assert.False(colonia.Acabou);
            Assert.Empty(colonia.Ocos);
            Assert.False(coracao.SemCristal);
            Assert.True(colonia.Agora - inicio < 240, "A defesa precisa vencer antes do amanhecer.");
        }
    }

    [Theory]
    [InlineData("""[{ "onda": 2, "ocos": 1 }]""")]
    [InlineData("""[{ "onda": 1, "ocos": 0 }]""")]
    [InlineData("""[{ "onda": 1, "ocos": 5 }, { "onda": 8, "ocos": 4 }]""")]
    [InlineData("""[{ "onda": 1, "ocos": 1 }, { "onda": 1, "ocos": 4 }]""")]
    [InlineData("""[{ "onda": 1, "ocos": 500 }]""")]
    [InlineData("""[{ "onda": 1, "ocos": 1, "vida": 0 }]""")]
    [InlineData("""[{ "onda": 1, "ocos": 1, "vida": 300 }, { "onda": 8, "ocos": 4, "vida": 250 }]""")]
    [InlineData("""[{ "onda": 1, "ocos": 1, "golpe": 12 }, { "onda": 8, "ocos": 4, "golpe": 11 }]""")]
    [InlineData("[]")]
    public void Catalogo_recusa_ondas_fora_de_ordem_ou_que_nao_cabem_na_noite(string ondas) => Assert.Throws<FormatException>(() => new Catalogos().CarregarInvasoes(
        $$"""{ "diaSegundos": 360, "entardecerSegundos": 120, "noiteSegundos": 240, "primeiraNoite": 1, "intervaloNoites": 1, "ondas": {{ondas}}, "doisLadosDesdeNoite": 4, "intervaloEntradasSegundos": 15, "avisoSegundos": 60 }"""));

    [Fact]
    public void Onda_e_vencida_quando_todos_caem_ou_quando_amanhece()
    {
        var colonia = Criar(coracao: true);
        Assert.Equal((0, 0, 10, 8, 25), (colonia.OndasVencidas, colonia.EstagioDaArvore, colonia.LimiteDeGelmos!.Value, colonia.OndaDoProximoLimite!.Value, colonia.ProximaMeta!.Value));
        Entardecer(colonia, 1);
        Passar(colonia, 120);
        var oco = Assert.Single(colonia.Ocos);
        Assert.Equal(0, colonia.OndasVencidas);
        // Cai ainda de noite: a onda já conta, e uma vez só.
        oco.Vida = 0.5f;
        Por(oco, 10, 10);
        var gelmo = colonia.CriarGelmo("Defensor", new Celula(11, 8, 10));
        colonia.OrdenarAtacar([gelmo], oco);
        for (var i = 0; i < 60 && colonia.Ocos.Count > 0; i++) colonia.Tick();
        colonia.Tick();
        Assert.Equal((1, FaseDoDia.Noite), (colonia.OndasVencidas, colonia.Calendario!.Fase));
        Entardecer(colonia, 2);
        Assert.Equal(1, colonia.OndasVencidas);
        // Da segunda, ninguém caiu: vale quando amanhece.
        Passar(colonia, 125);
        Assert.Equal(1, colonia.OndasVencidas);
        Entardecer(colonia, 3);
        Assert.Equal(2, colonia.OndasVencidas);
    }

    [Fact]
    public void Onda_nao_e_vencida_enquanto_um_oco_foge_com_o_coracao()
    {
        var colonia = Criar(coracao: true);
        Entardecer(colonia, 1);
        Passar(colonia, 120);
        var portador = Assert.Single(colonia.Ocos);
        portador.ComCoracao = true;
        colonia.Postos.Single().SemCristal = true;
        Entardecer(colonia, 2);
        Por(portador, 24, 24);
        Passar(colonia, 5);
        Assert.Equal(0, colonia.OndasVencidas);
        for (var i = 0; i < 120 * 20 && !colonia.Acabou; i++) colonia.Tick();
        Assert.True(colonia.Acabou);
        Assert.Equal(0, colonia.OndasVencidas);
    }

    [Theory]
    [InlineData(7, 0, 10, 8, 25)]
    [InlineData(8, 1, 15, 16, 25)]
    [InlineData(16, 2, 20, 50, 25)]
    [InlineData(25, 2, 20, 50, 50)]
    [InlineData(50, 3, 23, null, 70)]
    [InlineData(70, 3, 23, null, null)]
    public void Arvore_cresce_e_as_metas_avancam_com_as_ondas_vencidas(int vencidas, int estagio, int limite, int? proximo, int? meta)
    {
        var colonia = Criar();
        Entardecer(colonia, vencidas + 1);
        Assert.Equal((vencidas, estagio, limite, proximo, meta),
            (colonia.OndasVencidas, colonia.EstagioDaArvore, colonia.LimiteDeGelmos!.Value, colonia.OndaDoProximoLimite, colonia.ProximaMeta));
    }

    [Theory]
    [InlineData("\"metas\": [25, 25]")]
    [InlineData("\"metas\": [0]")]
    [InlineData("\"limitesDeGelmos\": [{ \"ondasVencidas\": 1, \"gelmos\": 10 }]")]
    [InlineData("\"limitesDeGelmos\": [{ \"ondasVencidas\": 0, \"gelmos\": 10 }, { \"ondasVencidas\": 8, \"gelmos\": 9 }]")]
    public void Catalogo_recusa_metas_e_limites_fora_de_ordem(string campo) => Assert.Throws<FormatException>(() => new Catalogos().CarregarInvasoes(
        $$"""{ "diaSegundos": 360, "entardecerSegundos": 120, "noiteSegundos": 240, "primeiraNoite": 1, "intervaloNoites": 1, "ondas": [{ "onda": 1, "ocos": 1 }], "doisLadosDesdeNoite": 4, "intervaloEntradasSegundos": 15, "avisoSegundos": 60, {{campo}} }"""));

    [Theory]
    [InlineData("{}")]
    [InlineData("null")]
    public void Catalogo_recusa_invasoes_incompletas(string json) => Assert.Throws<FormatException>(() => new Catalogos().CarregarInvasoes(json));
}
