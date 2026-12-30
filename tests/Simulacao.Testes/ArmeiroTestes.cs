using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

public class ArmeiroTestes(ITestOutputHelper saida)
{
    private const string Espada = "base:espada", Escudo = "base:escudo", Barra = "base:barra_ferro", Lenha = "base:lenha", Tabua = "base:tabua";
    private const string Capacete = "base:capacete", Armadura = "base:armadura", Cobre = "base:barra_cobre", Fibra = "base:fibra";
    private readonly Mundo _mundo = new(48, 32, 48);
    private static Celula Em(int x, int z, int y = 8) => new(x, y, z);

    private Colonia.Colonia Criar(int gelmos = 1, Catalogos? catalogos = null)
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++) _mundo.PreencherColuna(x, z, 0, 8, Base.Blocos.IndiceDe("base:pedra"));
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0, []), catalogos ?? Base.Tudo);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(6 + i, 6));
        return colonia;
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * Colonia.Colonia.TicksPorSegundo; i++) colonia.Tick();
    }

    private static void Ate(Colonia.Colonia colonia, Func<bool> condicao, double limite = 120)
    {
        var fim = colonia.Agora + limite;
        while (!condicao() && colonia.Agora < fim && !colonia.Acabou) colonia.Tick();
        Assert.True(condicao(), $"Condição não atendida aos {colonia.Agora:0.0} s: " + string.Join(", ", colonia.Tarefas.Select(t => $"{t.Tipo}: {t.Motivo}")));
    }

    private static int Total(Colonia.Colonia colonia, string tipo) => colonia.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);

    private static Posto Montar(Colonia.Colonia colonia)
    {
        var posto = colonia.CriarPosto("base:armeiro", Em(12, 12))!;
        Assert.NotNull(posto);
        foreach (var (tipo, quantos) in posto.Tipo.Custo!) colonia.CriarItem(tipo, Em(8, 10), quantos);
        Ate(colonia, () => posto.Pronto);
        return posto;
    }

    private static Item Vestir(Colonia.Colonia colonia, Gelmo gelmo, string tipo)
    {
        var item = colonia.CriarItem(tipo, gelmo.Celula);
        var tarefa = colonia.OrdenarVestir(gelmo, item);
        Ate(colonia, () => tarefa.Estado == EstadoTarefa.Concluida);
        return item;
    }

    [Fact]
    public void Sem_encomenda_nao_puxa_material()
    {
        var colonia = Criar(3);
        var posto = Montar(colonia);
        colonia.CriarItem(Barra, Em(8, 8), 4);
        colonia.CriarItem(Lenha, Em(8, 9), 4);
        var solta = colonia.CriarItem(Espada, Em(8, 7));
        Passar(colonia, 60);
        Assert.Empty(posto.Entradas);
        Assert.Empty(posto.Encomendas);
        Assert.Empty(colonia.Tarefas);
        Assert.Equal((4, 4, 1, 0), (Total(colonia, Barra), Total(colonia, Lenha), Total(colonia, Espada), Total(colonia, Escudo)));
        Assert.Same(solta, colonia.ItemEm(Em(8, 7)));
    }

    [Fact]
    public void Produz_a_quantidade_pedida_e_para()
    {
        var colonia = Criar(3);
        var posto = Montar(colonia);
        colonia.CriarItem(Barra, Em(8, 8), 8);
        colonia.CriarItem(Lenha, Em(8, 9), 4);
        var pedido = colonia.Encomendar(posto, 0, 2);
        Ate(colonia, () => Total(colonia, Espada) == 1);
        var primeira = colonia.Itens.Single(i => i.Tipo == Espada);
        Assert.Contains(primeira.Celula, posto.Saidas);
        var vestir = colonia.OrdenarVestir(colonia.Gelmos[0], primeira);
        Ate(colonia, () => vestir.Estado == EstadoTarefa.Concluida && pedido.Restante == 0);
        Passar(colonia, 60);
        Assert.Empty(posto.Encomendas);
        Assert.Equal(1, Total(colonia, Espada));
        Assert.Single(colonia.Gelmos[0].Equipamentos);
        Assert.Equal((4, 2), (Total(colonia, Barra), Total(colonia, Lenha)));
        Assert.Empty(colonia.Tarefas);
        Assert.Empty(colonia.Reservas.Donos);
    }

    [Fact]
    public void Encomendas_esperam_na_ordem_e_saida_cheia_mostra_motivo()
    {
        var colonia = Criar(3);
        var posto = Montar(colonia);
        var primeira = colonia.Encomendar(posto, 0);
        var segunda = colonia.Encomendar(posto, 1);
        Passar(colonia, 2);
        Assert.Equal((Barra, 2), posto.Falta);
        colonia.CriarItem(Espada, posto.Saidas[0]);
        colonia.CriarItem(Barra, Em(8, 8), 3);
        colonia.CriarItem(Lenha, Em(8, 9));
        colonia.CriarItem(Tabua, Em(9, 8), 8);
        Passar(colonia, 5);
        Assert.Equal(Motivo.EstradoCheio, posto.Impedimento);
        Assert.Equal(1, primeira.Restante);
        Assert.Equal(1, segunda.Restante);
        var vestir = colonia.OrdenarVestir(colonia.Gelmos[0], colonia.Itens.Single(i => i.Tipo == Espada));
        Ate(colonia, () => vestir.Estado == EstadoTarefa.Concluida && primeira.Restante == 0);
        Assert.Equal(1, segunda.Restante);
        Ate(colonia, () => segunda.Restante == 0);
        Assert.Equal((1, 1), (Total(colonia, Espada), Total(colonia, Escudo)));
    }

    [Fact]
    public void Cancelar_no_meio_devolve_material_e_libera_a_bancada()
    {
        var colonia = Criar(3);
        var posto = Montar(colonia);
        colonia.CriarItem(Barra, Em(8, 8), 4);
        colonia.CriarItem(Lenha, Em(8, 9), 4);
        var pedido = colonia.Encomendar(posto, 0, 2);
        Ate(colonia, () => colonia.Gelmos.Any(g => g.Trabalhando && g.Tarefa?.Posto == posto));
        Passar(colonia, 3);
        colonia.CancelarEncomenda(posto, pedido);
        Passar(colonia, 10);
        Assert.Equal((4, 4, 0), (Total(colonia, Barra), Total(colonia, Lenha), Total(colonia, Espada)));
        Assert.Empty(posto.Entradas);
        Assert.Empty(colonia.Reservas.Donos);
        colonia.CriarItem(Tabua, Em(9, 8), 10);
        var novo = colonia.Encomendar(posto, 1);
        Ate(colonia, () => novo.Restante == 0);
        Assert.Equal((3, 4, 2, 1), (Total(colonia, Barra), Total(colonia, Lenha), Total(colonia, Tabua), Total(colonia, Escudo)));
    }

    [Fact]
    public void Cancelar_durante_entrega_nao_perde_carga_nem_reservas()
    {
        var colonia = Criar(3);
        var posto = Montar(colonia);
        colonia.CriarItem(Barra, Em(3, 3), 4);
        colonia.CriarItem(Lenha, Em(3, 4), 4);
        var pedido = colonia.Encomendar(posto, 0);
        Ate(colonia, () => colonia.Gelmos.Any(g => g.Item?.Tipo == Barra));
        colonia.CancelarEncomenda(posto, pedido);
        Passar(colonia, 15);
        Assert.Equal((4, 4), (Total(colonia, Barra), Total(colonia, Lenha)));
        Assert.All(colonia.Gelmos, g => Assert.Null(g.Item));
        Assert.Empty(colonia.Reservas.Donos);
        Assert.Empty(colonia.Tarefas);
    }

    [Fact]
    public void So_recebe_os_ingredientes_da_proxima_peca_e_cancelar_avanca_a_fila()
    {
        var colonia = Criar(3);
        var posto = Montar(colonia);
        colonia.CriarItem(Barra, Em(8, 8), 4);
        colonia.CriarItem(Lenha, Em(8, 9), 4);
        colonia.CriarItem(Tabua, Em(9, 8), 16);
        var primeiro = colonia.Encomendar(posto, 1, 2);
        var depois = colonia.Encomendar(posto, 0);
        Ate(colonia, () => colonia.Gelmos.Any(g => g.Trabalhando && g.Tarefa?.Posto == posto));
        Assert.Equal(1, posto.Entradas.Sum(c => colonia.ItemEm(c) is { Tipo: Barra } i ? i.Quantidade : 0));
        Assert.Equal(8, posto.Entradas.Sum(c => colonia.ItemEm(c) is { Tipo: Tabua } i ? i.Quantidade : 0));
        colonia.CancelarEncomenda(posto, primeiro);
        Assert.Same(depois, Assert.Single(posto.Encomendas));
        Ate(colonia, () => depois.Restante == 0);
        Assert.Equal((2, 3, 16, 1, 0), (Total(colonia, Barra), Total(colonia, Lenha), Total(colonia, Tabua), Total(colonia, Espada), Total(colonia, Escudo)));
    }

    [Fact]
    public void Pode_encomendar_antes_de_terminar_a_montagem()
    {
        var colonia = Criar(3);
        var posto = colonia.CriarPosto("base:armeiro", Em(12, 12))!;
        var pedido = colonia.Encomendar(posto, 1);
        foreach (var (tipo, quantos) in posto.Tipo.Custo!) colonia.CriarItem(tipo, Em(8, 10), quantos);
        Ate(colonia, () => posto.Pronto);
        Assert.Equal(1, pedido.Restante);
        colonia.CriarItem(Barra, Em(8, 8));
        colonia.CriarItem(Tabua, Em(8, 9), 8);
        Ate(colonia, () => pedido.Restante == 0);
        Assert.Equal(1, Total(colonia, Escudo));
    }

    [Fact]
    public void Menos_cancela_so_o_restante_escolhido()
    {
        var colonia = Criar(3);
        var posto = Montar(colonia);
        var espada = colonia.Encomendar(posto, 0, 3);
        var escudo = colonia.Encomendar(posto, 1, 2);
        colonia.CancelarEncomenda(posto, escudo, 1);
        Assert.Equal(1, escudo.Restante);
        colonia.CancelarEncomenda(posto, espada, 2);
        Assert.Equal(1, espada.Restante);
        colonia.CriarItem(Barra, Em(8, 8), 3);
        colonia.CriarItem(Lenha, Em(8, 9));
        colonia.CriarItem(Tabua, Em(9, 8), 8);
        Ate(colonia, () => posto.Encomendas.Count == 0);
        Assert.Equal((1, 1), (Total(colonia, Espada), Total(colonia, Escudo)));
    }

    [Fact]
    public void Vestir_trocar_e_tirar_devolve_o_gelmo_ao_trabalho()
    {
        var colonia = Criar();
        var gelmo = colonia.Gelmos[0];
        var antiga = Vestir(colonia, gelmo, Espada);
        Assert.DoesNotContain(antiga, colonia.Itens);
        Assert.NotSame(antiga, colonia.ItemEm(antiga.Celula));
        Assert.Null(gelmo.Item);
        var nova = Vestir(colonia, gelmo, Espada);
        Assert.Same(nova, gelmo.Equipamentos["mao_d"]);
        Assert.Null(antiga.VestidoPor);
        Assert.Contains(antiga, colonia.Itens);
        Vestir(colonia, gelmo, Escudo);
        var cavar = colonia.PedirCavar(Em(8, 8, 7))!;
        var lenha = colonia.CriarItem(Lenha, Em(9, 9), 2);
        var levar = colonia.PedirTransporte(lenha, Em(16, 16));
        Passar(colonia, 30);
        // Equipado, não assume nada: as tarefas seguem livres para outro Gelmo, com aviso na tela.
        Assert.Null(gelmo.Tarefa);
        Assert.Null(gelmo.Item);
        Assert.Equal((EstadoTarefa.Livre, EstadoTarefa.Livre), (cavar.Estado, levar.Estado));
        Assert.True(colonia.TrabalhoSemNinguem);
        var tirar = colonia.OrdenarTirar(gelmo, "mao_d");
        Ate(colonia, () => tirar.Estado == EstadoTarefa.Concluida);
        Assert.False(gelmo.Equipamentos.ContainsKey("mao_d"));
        Passar(colonia, 5);
        // Ainda com o escudo: continua só lutando.
        Assert.Equal((EstadoTarefa.Livre, EstadoTarefa.Livre), (cavar.Estado, levar.Estado));
        colonia.OrdenarTirar(gelmo);
        Ate(colonia, () => cavar.Estado == EstadoTarefa.Concluida && levar.Estado == EstadoTarefa.Concluida);
        Assert.Equal(2, colonia.ItemEm(Em(16, 16))!.Quantidade);
        Assert.False(colonia.TrabalhoSemNinguem);
        Assert.Contains(nova, colonia.Itens);
        Assert.Same(nova, colonia.ItemEm(nova.Celula));
        Assert.Equal(8f, colonia.GolpeDe(gelmo));
        Assert.Empty(colonia.Reservas.Donos);
    }

    [Fact]
    public void Equipado_recusa_carregar_com_motivo_mas_anda_come_e_o_colega_trabalha()
    {
        var colonia = Criar(2);
        var (guarda, colega) = (colonia.Gelmos[0], colonia.Gelmos[1]);
        Vestir(colonia, guarda, Capacete);
        var pegar = colonia.OrdenarPegar(guarda, colonia.CriarItem(Lenha, Em(10, 10)));
        Assert.Equal((EstadoTarefa.Bloqueada, Motivo.Equipado), (pegar.Estado, pegar.Motivo));
        Assert.Contains(pegar, colonia.Tarefas);
        var cavar = colonia.PedirCavar(Em(8, 8, 7))!;
        Assert.False(colonia.TrabalhoSemNinguem);
        Ate(colonia, () => cavar.Executor is not null);
        Assert.Same(colega, cavar.Executor);
        colonia.OrdenarIr([guarda], Em(20, 20));
        Ate(colonia, () => guarda.Celula == Em(20, 20));
        guarda.Saciedade = 20f;
        colonia.CriarItem("base:batata_geodo", Em(22, 20), 2);
        Ate(colonia, () => guarda.Saciedade > 30f);
        Assert.Single(guarda.Equipamentos);
    }

    [Fact]
    public void Tirar_tudo_deixa_cada_peca_no_chao()
    {
        var colonia = Criar();
        var gelmo = colonia.Gelmos[0];
        foreach (var tipo in (string[])[Espada, Escudo, Capacete, Armadura]) Vestir(colonia, gelmo, tipo);
        var tirar = colonia.OrdenarTirar(gelmo);
        Ate(colonia, () => tirar.Estado == EstadoTarefa.Concluida);
        Assert.Empty(gelmo.Equipamentos);
        Assert.False(colonia.SoLuta(gelmo));
        Assert.Equal(4, colonia.Itens.Select(i => i.Celula).Distinct().Count());
        Assert.All(colonia.Itens, i => Assert.Same(i, colonia.ItemEm(i.Celula)));
    }

    [Fact]
    public void Martelo_e_ferramenta_e_nao_impede_o_trabalho()
    {
        var colonia = Criar();
        Vestir(colonia, colonia.Gelmos[0], "base:martelo");
        var cavar = colonia.PedirCavar(Em(8, 8, 7))!;
        Ate(colonia, () => cavar.Estado == EstadoTarefa.Concluida);
        Assert.Single(colonia.Gelmos[0].Equipamentos);
    }

    [Fact]
    public void Item_ja_reservado_espera_e_volta_a_tentar()
    {
        var colonia = Criar(2);
        var item = colonia.CriarItem(Espada, Em(10, 10));
        var pegar = colonia.OrdenarPegar(colonia.Gelmos[0], item);
        var vestir = colonia.OrdenarVestir(colonia.Gelmos[1], item);
        Assert.Equal(EstadoTarefa.Bloqueada, vestir.Estado);
        Assert.Equal(Motivo.ItemIndisponivel, vestir.Motivo);
        Assert.Same(pegar, colonia.Reservas.DonoDoItem(item));
        colonia.Cancelar(pegar);
        Ate(colonia, () => vestir.Estado == EstadoTarefa.Concluida);
        Assert.Same(colonia.Gelmos[1], item.VestidoPor);
        var outra = colonia.OrdenarVestir(colonia.Gelmos[0], item);
        Assert.Equal(Motivo.ItemIndisponivel, outra.Motivo);
    }

    [Fact]
    public void Peca_que_some_e_caminho_impossivel_mantem_ordem_com_motivo()
    {
        var colonia = Criar();
        // Parede de uma borda à outra, alta demais para transpor.
        for (var z = 0; z < 48; z++)
        for (var y = 8; y < 16; y++) _mundo.Definir(24, y, z, Base.Blocos.IndiceDe("base:pedra_talhada"));
        var item = colonia.CriarItem(Espada, Em(30, 6));
        var vestir = colonia.OrdenarVestir(colonia.Gelmos[0], item);
        Ate(colonia, () => vestir.Estado == EstadoTarefa.Bloqueada);
        Assert.Equal(Motivo.SemCaminho, vestir.Motivo);
        Assert.Contains(vestir, colonia.Tarefas);
        colonia.Cancelar(vestir);
        item = colonia.CriarItem(Escudo, Em(12, 6));
        vestir = colonia.OrdenarVestir(colonia.Gelmos[0], item);
        item.Quantidade = 0;
        Ate(colonia, () => vestir.Estado == EstadoTarefa.Bloqueada);
        Assert.Equal(Motivo.ItemIndisponivel, vestir.Motivo);
        Assert.Empty(colonia.Reservas.Donos);
    }

    [Fact]
    public void Golpe_e_defesa_vem_do_json_e_defesas_de_lugares_diferentes_somam()
    {
        var catalogos = Catalogos.Carregar(Path.Combine(AppContext.BaseDirectory, "mods"), "base");
        // Uma peça fictícia de mod verifica a extensão para lugares livres.
        catalogos.Itens.CarregarJson("teste", """[{"id":"teste:peca","nome":"peça","cor":"#ffffff","forma":"bloco","equipamento":{"lugar":"outro","defesa":0.2}}]""");
        var colonia = Criar(catalogos: catalogos);
        var gelmo = colonia.Gelmos[0];
        Assert.Equal(8f, colonia.GolpeDe(gelmo));
        Vestir(colonia, gelmo, Espada);
        Vestir(colonia, gelmo, Escudo);
        Assert.Equal(16f, colonia.GolpeDe(gelmo));
        Assert.Equal(0.3f, colonia.DefesaDe(gelmo));
        Vestir(colonia, gelmo, "teste:peca");
        Assert.Equal(0.5f, colonia.DefesaDe(gelmo));
    }

    [Theory]
    [InlineData(false, 10f)]
    [InlineData(true, 7f)]
    public void Escudo_reduz_o_dano_recebido_de_cada_golpe(bool comEscudo, float esperado)
    {
        var colonia = Criar();
        colonia.CriarPosto("base:coracao", Em(23, 23));
        var gelmo = colonia.Gelmos[0];
        Vestir(colonia, gelmo, Espada);
        if (comEscudo) Vestir(colonia, gelmo, Escudo);
        var oco = colonia.ChamarOco()!;
        colonia.OrdenarAtacar([gelmo], oco);
        Ate(colonia, () => oco.Vida < Oco.VidaComum);
        Assert.Equal(Oco.VidaComum - 16f, oco.Vida);
        Ate(colonia, () => gelmo.Vida < 100f);
        Assert.Equal(100f - esperado, gelmo.Vida);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sozinho_com_espada_perde_e_com_espada_e_escudo_vence(bool comEscudo)
    {
        var colonia = Criar();
        colonia.CriarPosto("base:coracao", Em(23, 23));
        var gelmo = colonia.Gelmos[0];
        Vestir(colonia, gelmo, Espada);
        if (comEscudo) Vestir(colonia, gelmo, Escudo);
        var oco = colonia.ChamarOco()!;
        colonia.OrdenarAtacar([gelmo], oco);
        Ate(colonia, () => gelmo.Desmaiado || colonia.Ocos.Count == 0);
        saida.WriteLine($"Espada{(comEscudo ? " e escudo" : "")}: Gelmo {gelmo.Vida:0.00}, Oco {oco.Vida:0.00}, desmaiou {gelmo.Desmaiado}, tempo {colonia.Agora:0.00} s.");
        Assert.Equal(!comEscudo, gelmo.Desmaiado);
        Assert.Equal(comEscudo, colonia.Ocos.Count == 0);
        Assert.Equal(comEscudo ? 2 : 1, gelmo.Equipamentos.Count);
    }

    [Fact]
    public void Capacete_e_armadura_usam_dois_ingredientes_e_a_mesma_fila_de_encomendas()
    {
        var colonia = Criar(3);
        var posto = Montar(colonia);
        Assert.Equal(4, posto.Tipo.Opcoes.Count);
        var capacete = posto.Tipo.Opcoes[2];
        var armadura = posto.Tipo.Opcoes[3];
        Assert.Equal(Capacete, capacete.Sai);
        Assert.Equal(Armadura, armadura.Sai);
        Assert.Equal(15f, capacete.Segundos);
        Assert.Equal(30f, armadura.Segundos);
        Assert.Equal(2, capacete.Entra.Count);
        Assert.Equal(2, armadura.Entra.Count);
        Assert.Equal((1, 1), (capacete.Entra[Barra], capacete.Entra[Cobre]));
        Assert.Equal((3, 10), (armadura.Entra[Barra], armadura.Entra[Fibra]));
        foreach (var receita in posto.Tipo.Opcoes)
        {
            Assert.Equal(receita.Entra.Keys.First(), TipoPosto.ItemDoLugar("1", receita));
            Assert.Equal(receita.Entra.Keys.Last(), TipoPosto.ItemDoLugar("2", receita));
        }
        colonia.CriarItem(Barra, Em(8, 8), 4);
        colonia.CriarItem(Cobre, Em(8, 9));
        colonia.CriarItem(Fibra, Em(8, 7), 10);
        var primeiro = colonia.Encomendar(posto, 2);
        var segundo = colonia.Encomendar(posto, 3);
        Ate(colonia, () => primeiro.Restante == 0);
        Assert.Equal(1, segundo.Restante);
        Assert.Equal(1, Total(colonia, Capacete));
        Assert.Equal(0, Total(colonia, Armadura));
        Ate(colonia, () => segundo.Restante == 0);
        Passar(colonia, 40);
        Assert.Equal((1, 1), (Total(colonia, Capacete), Total(colonia, Armadura)));
        Assert.Equal((0, 0, 0), (Total(colonia, Barra), Total(colonia, Cobre), Total(colonia, Fibra)));
        Assert.Empty(posto.Encomendas);
        Assert.Empty(posto.Entradas);
        Assert.Empty(colonia.Tarefas);
        Assert.Empty(colonia.Reservas.Donos);
    }

    [Fact]
    public void Quatro_pecas_coexistem_em_lugares_diferentes_e_somam_65_porcento_de_defesa()
    {
        var colonia = Criar();
        var gelmo = colonia.Gelmos[0];
        foreach (var tipo in (string[])[Espada, Escudo, Capacete, Armadura])
        {
            var definicao = Base.Tudo.Itens[tipo];
            Assert.Equal((1, 1), (definicao.Pilha, definicao.Carga));
            var item = Vestir(colonia, gelmo, tipo);
            Assert.Same(item, gelmo.Equipamentos[definicao.Equipamento!.Lugar]);
            Assert.Same(gelmo, item.VestidoPor);
            Assert.DoesNotContain(item, colonia.Itens);
        }
        Assert.Equal(4, gelmo.Equipamentos.Count);
        Assert.Equal(new[] { "antebraco_e", "cabeca", "mao_d", "peito" }, gelmo.Equipamentos.Keys.Order().ToArray());
        Assert.Equal(0.65f, colonia.DefesaDe(gelmo), 5);
        Assert.Equal(16f, colonia.GolpeDe(gelmo));
        Assert.Equal(0.1f, colonia.LentidaoDe(gelmo));
        Assert.Null(gelmo.Item);
    }

    private static float MedirPasso(Colonia.Colonia colonia, Gelmo gelmo)
    {
        colonia.OrdenarIr([gelmo], Em(40, 6));
        Ate(colonia, () => (gelmo.Posicao - gelmo.PosicaoAnterior).Length() > 0.01f);
        colonia.Tick();
        return (gelmo.Posicao - gelmo.PosicaoAnterior).Length() * Colonia.Colonia.TicksPorSegundo;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Armadura_reduz_so_o_andar_em_dez_porcento_e_tirar_restaura(bool comFome)
    {
        var colonia = Criar();
        var gelmo = colonia.Gelmos[0];
        Vestir(colonia, gelmo, Capacete);
        gelmo.Saciedade = comFome ? 20f : 100f;
        var normal = MedirPasso(colonia, gelmo);
        Vestir(colonia, gelmo, Armadura);
        var lenta = MedirPasso(colonia, gelmo);
        Assert.Equal(normal * 0.9f, lenta, 4);
        var tirar = colonia.OrdenarTirar(gelmo, "peito");
        Ate(colonia, () => tirar.Estado == EstadoTarefa.Concluida);
        Assert.Equal(normal, MedirPasso(colonia, gelmo), 4);
        Assert.Equal(0f, colonia.LentidaoDe(gelmo));
    }

    [Theory]
    [InlineData("-0.1")]
    [InlineData("1.01")]
    [InlineData("1e39")]
    public void Catalogo_recusa_lentidao_fora_da_faixa_ou_nao_finita(string valor)
    {
        var itens = new CatalogoItens();
        var json = """[{"id":"teste:peca","nome":"peça","cor":"#ffffff","forma":"bloco","equipamento":{"lugar":"peito","lentidao":VALOR}}]""".Replace("VALOR", valor);
        var erro = Assert.Throws<FormatException>(() => itens.CarregarJson("teste", json));
        Assert.Contains("lentidão", erro.Message);
    }

    [Theory]
    [InlineData("""{"peca":"","cores":["#ffffff"]}""")]
    [InlineData("""{"peca":"Redondo"}""")]
    [InlineData("""{"peca":"Redondo","cores":[]}""")]
    [InlineData("""{"peca":"Redondo","cores":["verde"]}""")]
    public void Catalogo_recusa_recheio_sem_peca_ou_com_cor_errada(string recheio)
    {
        var json = """[{"id":"teste:fruta","nome":"fruta","cor":"#ffffff","forma":"geodo","recheio":VALOR}]""".Replace("VALOR", recheio);
        var erro = Assert.Throws<FormatException>(() => new CatalogoItens().CarregarJson("teste", json));
        Assert.Contains("recheio", erro.Message);
    }

    [Fact]
    public void Lentidao_e_opcional_soma_entre_pecas_e_limita_a_cem_porcento()
    {
        var catalogos = Catalogos.Carregar(Path.Combine(AppContext.BaseDirectory, "mods"), "base");
        Assert.Equal(0f, catalogos.Itens[Capacete].Equipamento!.Lentidao);
        catalogos.Itens.CarregarJson("teste", """
            [
            {"id":"teste:leve","nome":"leve","cor":"#ffffff","forma":"bloco","equipamento":{"lugar":"outro","lentidao":0.2}},
            {"id":"teste:pesada","nome":"pesada","cor":"#ffffff","forma":"bloco","equipamento":{"lugar":"mais_um","lentidao":0.9}}
            ]
            """);
        var colonia = Criar(catalogos: catalogos);
        var gelmo = colonia.Gelmos[0];
        Vestir(colonia, gelmo, Armadura);
        Vestir(colonia, gelmo, "teste:leve");
        Assert.Equal(0.3f, colonia.LentidaoDe(gelmo), 5);
        Assert.Equal(2.5f * 0.7f, MedirPasso(colonia, gelmo), 4);
        Vestir(colonia, gelmo, "teste:pesada");
        Assert.Equal(1f, colonia.LentidaoDe(gelmo));
        colonia.OrdenarIr([gelmo], Em(40, 6));
        var antes = gelmo.Posicao;
        Passar(colonia, 2);
        Assert.Equal(antes, gelmo.Posicao);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Armadura_nao_muda_o_ritmo_dos_golpes(bool comArmadura)
    {
        var colonia = Criar();
        var gelmo = colonia.Gelmos[0];
        Vestir(colonia, gelmo, Espada);
        if (comArmadura) Vestir(colonia, gelmo, Armadura);
        colonia.CriarPosto("base:coracao", Em(23, 23));
        var oco = colonia.ChamarOco()!;
        colonia.OrdenarAtacar([gelmo], oco);
        Ate(colonia, () => oco.Vida < Oco.VidaComum);
        var primeiroGolpe = colonia.Agora;
        var vida = oco.Vida;
        Ate(colonia, () => oco.Vida < vida);
        Assert.InRange(colonia.Agora - primeiroGolpe, 0.9, 1.0);
    }

    [Fact]
    public void Conjunto_completo_sozinho_vence_um_oco()
    {
        var colonia = Criar();
        colonia.CriarPosto("base:coracao", Em(23, 23));
        var gelmo = colonia.Gelmos[0];
        foreach (var tipo in (string[])[Espada, Escudo, Capacete, Armadura]) Vestir(colonia, gelmo, tipo);
        var oco = colonia.ChamarOco()!;
        colonia.OrdenarAtacar([gelmo], oco);
        Ate(colonia, () => gelmo.Vida < 100f);
        Assert.Equal(96.5f, gelmo.Vida, 4);
        Ate(colonia, () => gelmo.Desmaiado || colonia.Ocos.Count == 0);
        saida.WriteLine($"Conjunto completo: Gelmo {gelmo.Vida:0.00}, Oco {oco.Vida:0.00}, desmaiou {gelmo.Desmaiado}, tempo {colonia.Agora:0.00} s.");
        Assert.Empty(colonia.Ocos);
        Assert.False(gelmo.Desmaiado);
        Assert.Equal(4, gelmo.Equipamentos.Count);
        // A aproximação deste cenário permite 11 golpes de 3,5: resultado medido 61,5, em vez dos 58 estimados.
        Assert.Equal(61.5f, gelmo.Vida, 4);
    }
}
