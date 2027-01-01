using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class TiroTestes
{
    private const int Chao = 8;
    // A de mel é gasta e tem o dano da de pedra, que não acaba.
    private const string Arco = "base:arco", Flecha = "base:flecha_mel", DePedra = "base:flecha_pedra";
    private readonly Mundo _mundo = new(64, 32, 64);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);
    private static byte Pedra => Base.Blocos.IndiceDe("base:pedra_talhada");

    /// <summary>Plano com o Coração em (40, 30). O Oco do F9 entra pelo norte e vai até ele.</summary>
    private Colonia.Colonia Criar()
    {
        for (var z = 0; z < 64; z++)
        for (var x = 0; x < 64; x++) _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0f, []), Base.Tudo);
        colonia.CriarPosto("base:coracao", Em(30, 40));
        return colonia;
    }

    private static Gelmo Arqueiro(Colonia.Colonia colonia, Celula onde, int flechas = 20)
    {
        var gelmo = colonia.CriarGelmo("A", onde);
        colonia.OrdenarVestir(gelmo, colonia.CriarItem(Arco, onde));
        if (flechas > 0) colonia.CriarItem(Flecha, onde with { X = onde.X + 1 }, flechas);
        Ate(colonia, 20, () => gelmo.Flechas == flechas && gelmo.Equipamentos.Count == 1 && gelmo.Tarefa is null);
        Assert.Equal(flechas, gelmo.Flechas);
        return gelmo;
    }

    private static bool Ate(Colonia.Colonia colonia, double segundos, Func<bool> pronto)
    {
        for (var i = 0; i < segundos * 20 && !pronto(); i++) colonia.Tick();
        return pronto();
    }

    private static float Plano(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    [Fact]
    public void Acerta_de_longe_a_cada_dois_segundos_e_gasta_uma_flecha_por_tiro()
    {
        var colonia = Criar();
        var gelmo = Arqueiro(colonia, Em(31, 30));
        var tiros = new List<double>();
        colonia.Atirou += _ => tiros.Add(colonia.Agora);
        var oco = colonia.ChamarOco()!;
        var primeiro = 0f;
        colonia.Atirou += _ => primeiro = primeiro == 0f ? Plano(gelmo.Posicao, oco.Posicao) : primeiro;
        Assert.True(Ate(colonia, 40, () => tiros.Count == 4));
        Assert.InRange(primeiro, 10f, 18f);
        Assert.All(tiros.Zip(tiros.Skip(1), (a, b) => b - a), d => Assert.InRange(d, 1.95, 2.1));
        Assert.True(Ate(colonia, 2, () => colonia.Flechas.Count == 0));
        Assert.Equal((16, 96f, 100f), (gelmo.Flechas, oco.Vida, gelmo.Vida));
    }

    [Fact]
    public void De_guarda_no_muro_nao_desce_atira_por_cima_da_ameia_e_alcanca_mais_longe()
    {
        var colonia = Criar();
        for (var x = 28; x <= 34; x++)
        for (var z = 28; z <= 30; z++)
        for (var y = Chao; y < Chao + 4; y++) _mundo.Definir(x, y, z, Pedra);
        _mundo.Colocar(new Peca(1, Base.Tudo.Formas["base:ameia"], Pedra, Em(31, 28, Chao + 4)));
        var alto = Em(31, 29, Chao + 4);
        var gelmo = Arqueiro(colonia, alto);
        colonia.OrdenarIr([gelmo], alto);
        Ate(colonia, 5, () => gelmo.Tarefa is null);
        var oco = colonia.ChamarOco()!;
        var longe = 0f;
        colonia.Atirou += _ => longe = Math.Max(longe, Plano(gelmo.Posicao, oco.Posicao));
        for (var i = 0; i < 20 * 20; i++)
        {
            colonia.Tick();
            Assert.Equal(alto, gelmo.Celula);
        }
        // Puxa o arco por 2 s enquanto o Oco chega: do chão, o primeiro tiro sairia a menos de 16.
        Assert.InRange(longe, 17f, 22f);
        Assert.True(oco.Vida < oco.VidaCheia);
    }

    [Fact]
    public void Do_alto_do_muro_se_debruca_e_ve_quem_esta_ao_pe_dele()
    {
        var colonia = Criar();
        for (var z = 20; z <= 30; z++)
        for (var y = Chao; y < Chao + 3; y++) _mundo.Definir(31, y, z, Pedra);
        var gelmo = colonia.CriarGelmo("A", Em(31, 25, Chao + 3));
        var oco = colonia.ChamarOco()!;
        bool Ve(Celula onde)
        {
            typeof(Oco).GetProperty("Celula")!.SetValue(oco, onde);
            typeof(Oco).GetProperty("Posicao")!.SetValue(oco, onde.Centro);
            return (bool)typeof(Colonia.Colonia).GetMethod("Ve", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(colonia, [gelmo, oco])!;
        }
        Assert.True(Ve(Em(32, 27)));
        Assert.True(Ve(Em(33, 25)));
        // Mais adiante, encostado no muro, o próprio muro o esconde.
        Assert.False(Ve(Em(32, 29)));
    }

    [Fact]
    public void Muro_na_frente_tapa_e_quem_nao_guarda_da_a_volta_para_atirar()
    {
        var colonia = Criar();
        for (var x = 22; x <= 40; x++)
        for (var y = Chao; y < Chao + 3; y++) _mundo.Definir(x, y, 27, Pedra);
        var gelmo = Arqueiro(colonia, Em(31, 30));
        colonia.OrdenarIr([gelmo], Em(31, 30));
        Ate(colonia, 5, () => gelmo.Tarefa is null);
        var oco = colonia.ChamarOco()!;
        Assert.True(Ate(colonia, 30, () => gelmo.AvisoDoTiro == Motivo.SemVisao));
        Assert.Equal((Em(31, 30), 20), (gelmo.Celula, gelmo.Flechas));

        // Mandado atacar, ele sai do lugar até ver o Oco, sem encostar nele.
        colonia.OrdenarAtacar([gelmo], oco);
        Assert.True(Ate(colonia, 30, () => gelmo.Flechas < 20));
        Assert.True(Plano(gelmo.Posicao, oco.Posicao) > 2f);
    }

    [Fact]
    public void Encostado_se_defende_de_perto_e_leva_golpes()
    {
        var colonia = Criar();
        var gelmo = Arqueiro(colonia, Em(31, 33));
        var oco = colonia.ChamarOco()!;
        colonia.OrdenarIr([gelmo], Em(30, 38));
        Assert.True(Ate(colonia, 60, () => gelmo.Vida < 100f));
        var (vida, flechas) = (oco.Vida, gelmo.Flechas);
        Ate(colonia, 0.95, () => false);
        Assert.Equal(flechas, gelmo.Flechas);
        Assert.InRange(vida - oco.Vida, 8f, 16f);
    }

    [Fact]
    public void Sem_flechas_especiais_atira_as_de_pedra_que_nao_acabam()
    {
        var colonia = Criar();
        var gelmo = Arqueiro(colonia, Em(23, 30), 0);
        colonia.OrdenarIr([gelmo], Em(23, 30));
        Ate(colonia, 5, () => gelmo.Tarefa is null);
        var tipos = new List<string>();
        colonia.Atirou += _ => tipos.Add(colonia.Flechas[^1].Tipo);
        colonia.ChamarOco();
        Assert.True(Ate(colonia, 60, () => colonia.Ocos.Count == 0));
        Assert.All(tipos, t => Assert.Equal(DePedra, t));
        Assert.NotEmpty(tipos);
        Assert.Equal((0, Motivo.Nenhum), (gelmo.Flechas, gelmo.AvisoDoTiro));
        Assert.DoesNotContain(colonia.Itens, i => i.Tipo == DePedra);
    }

    [Fact]
    public void As_especiais_saem_primeiro_e_ele_so_busca_mais_em_tempo_de_paz()
    {
        var colonia = Criar();
        var gelmo = Arqueiro(colonia, Em(23, 30), 2);
        colonia.OrdenarIr([gelmo], Em(23, 30));
        Ate(colonia, 5, () => gelmo.Tarefa is null);
        var tipos = new List<string>();
        colonia.Atirou += _ => tipos.Add(colonia.Flechas[^1].Tipo);
        colonia.ChamarOco();
        Assert.True(Ate(colonia, 40, () => tipos.Count >= 1));
        var monte = colonia.CriarItem(Flecha, Em(10, 30), 30);
        Assert.True(Ate(colonia, 60, () => colonia.Ocos.Count == 0));
        // Duas especiais e o resto de pedra, sem sair do lugar para buscar as do monte.
        Assert.Equal([Flecha, Flecha], tipos.Take(2));
        Assert.All(tipos.Skip(2), t => Assert.Equal(DePedra, t));
        Assert.Equal(30, monte.Quantidade);
        Assert.True(Ate(colonia, 40, () => gelmo.Flechas == 20));
        Assert.Equal(10, monte.Quantidade);
        Assert.True(Ate(colonia, 40, () => gelmo.Celula == Em(23, 30)));
    }

    [Fact]
    public void Varios_enchem_a_aljava_no_mesmo_monte_ao_mesmo_tempo_sem_criar_nem_perder_flechas()
    {
        var colonia = Criar();
        var gelmos = Enumerable.Range(0, 4).Select(i => Arqueiro(colonia, Em(20 + 3 * i, 30), 0)).ToArray();
        colonia.CriarItem(Flecha, Em(25, 36), 70);
        Assert.True(Ate(colonia, 30, () => gelmos.Sum(g => g.Flechas) == 70));
        Assert.Equal([10, 20, 20, 20], gelmos.Select(g => g.Flechas).Order());
        Assert.DoesNotContain(colonia.Itens, i => i.Tipo == Flecha);
        // Tirar o arco devolve o que sobrou na aljava.
        foreach (var gelmo in gelmos) colonia.OrdenarTirar(gelmo);
        Assert.True(Ate(colonia, 10, () => gelmos.All(g => g.Flechas == 0)));
        Assert.Equal(70, colonia.Itens.Where(i => i.Tipo == Flecha).Sum(i => i.Quantidade));
    }

    [Fact]
    public void Ninguem_gasta_flecha_em_quem_ja_vai_cair()
    {
        var colonia = Criar();
        var gelmos = Enumerable.Range(0, 5).Select(i => Arqueiro(colonia, Em(24 + 3 * i, 30))).ToArray();
        var oco = colonia.ChamarOco()!;
        var tiros = 0;
        colonia.Atirou += _ => tiros++;
        Assert.True(Ate(colonia, 60, () => colonia.Ocos.Count == 0));
        // 10 flechas de 16 bastam para 160 de vida; um golpe de perto pode poupar alguma.
        Assert.InRange(tiros, 7, 10);
        Assert.Equal(100 - tiros, gelmos.Sum(g => g.Flechas));
    }

    [Fact]
    public void Arco_usa_as_duas_maos_e_nao_convive_com_espada_nem_escudo()
    {
        var colonia = Criar();
        var gelmo = colonia.CriarGelmo("A", Em(20, 20));
        foreach (var (tipo, esperado) in ((string, string[])[])[("base:espada", ["base:espada"]), ("base:escudo", ["base:escudo", "base:espada"]), ("base:capacete", ["base:capacete", "base:escudo", "base:espada"]),
            (Arco, [Arco, "base:capacete"]), ("base:escudo", ["base:capacete", "base:escudo"])])
        {
            var item = colonia.CriarItem(tipo, Em(22, 20));
            colonia.OrdenarVestir(gelmo, item);
            Assert.True(Ate(colonia, 10, () => item.VestidoPor == gelmo));
            Assert.Equal(esperado, gelmo.Equipamentos.Values.Select(i => i.Tipo).Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void Bancada_faz_arco_e_flechas_que_vao_para_o_armeiro_e_para_a_caixa()
    {
        var colonia = Criar();
        for (var i = 0; i < 3; i++) colonia.CriarGelmo("T" + i, Em(8 + i, 8));
        var bancada = Montar(colonia, "base:bancada_arco", Em(12, 12));
        Montar(colonia, "base:suporte_armas", Em(18, 18));
        Montar(colonia, "base:caixa_flechas", Em(22, 12));
        colonia.Encomendar(bancada, 0, 2);
        colonia.Encomendar(bancada, 1, 3);
        foreach (var (item, quantos) in ((string, int)[])[("base:lenha", 2), ("base:corda", 4), ("base:tabua", 3), ("base:cascalho", 15)]) colonia.CriarItem(item, Em(9, 11), quantos);
        Assert.True(Ate(colonia, 300, () => colonia.ItemEm(Em(22, 12))?.Quantidade == 60 && colonia.ItemEm(Em(18, 18))?.Quantidade == 2));
        Assert.Equal((DePedra, Arco), (colonia.ItemEm(Em(22, 12))!.Tipo, colonia.ItemEm(Em(18, 18))!.Tipo));
        Assert.Empty(bancada.Encomendas);
    }

    [Fact]
    public void O_gancho_guarda_espada_ou_arco_sem_misturar_e_troca_quando_esvazia()
    {
        var colonia = Criar();
        colonia.CriarGelmo("T", Em(8, 8));
        Montar(colonia, "base:suporte_armas", Em(18, 18));
        var gancho = Em(18, 18);
        colonia.CriarItem("base:espada", Em(10, 10));
        Assert.True(Ate(colonia, 30, () => colonia.ItemEm(gancho)?.Tipo == "base:espada"));
        colonia.CriarItem(Arco, Em(10, 10));
        Ate(colonia, 20, () => false);
        Assert.Equal(("base:espada", 1), (colonia.ItemEm(gancho)!.Tipo, colonia.ItemEm(gancho)!.Quantidade));
        colonia.OrdenarVestir(colonia.Gelmos[0], colonia.ItemEm(gancho)!);
        colonia.CriarGelmo("U", Em(8, 9));
        Assert.True(Ate(colonia, 40, () => colonia.ItemEm(gancho)?.Tipo == Arco));
        // Aberta de novo, a partida continua sabendo o que há no gancho.
        var aberta = Reabrir(colonia);
        aberta.CriarItem(Arco, Em(10, 10));
        Assert.True(Ate(aberta, 40, () => aberta.ItemEm(gancho)?.Quantidade == 2));
    }

    [Fact]
    public void Salvar_no_meio_do_tiroteio_guarda_aljava_lugar_e_flecha_no_ar()
    {
        var colonia = Criar();
        var gelmo = Arqueiro(colonia, Em(31, 30));
        colonia.OrdenarIr([gelmo], Em(31, 30));
        colonia.ChamarOco();
        Assert.True(Ate(colonia, 40, () => colonia.Flechas.Count > 0 && gelmo.Flechas < 18));
        var aberta = Reabrir(colonia);
        var outro = aberta.Gelmos[0];
        Assert.Equal((gelmo.Flechas, Flecha, gelmo.Guarda, 1), (outro.Flechas, outro.TipoDeFlecha, outro.Guarda, aberta.Flechas.Count));
        for (var i = 0; i < 200; i++)
        {
            colonia.Tick();
            aberta.Tick();
        }
        Assert.Equal((gelmo.Flechas, colonia.Ocos[0].Vida), (outro.Flechas, aberta.Ocos[0].Vida));
    }

    [Fact]
    public void Bancada_avancada_tem_dois_trabalhando_ao_mesmo_tempo_cada_um_na_sua_fila()
    {
        var colonia = Criar();
        for (var i = 0; i < 4; i++) colonia.CriarGelmo("T" + i, Em(8 + i, 8));
        var bancada = Montar(colonia, "base:bancada_avancada", Em(12, 12));
        var ala = bancada.Ala!;
        Assert.True(ala.Pronto);
        Assert.Same(bancada, ala.Principal);
        Montar(colonia, "base:suporte_armas", Em(18, 18));
        Montar(colonia, "base:caixa_flechas", Em(22, 12));
        colonia.Encomendar(bancada, 0);
        colonia.Encomendar(bancada, 1);
        colonia.Encomendar(ala, 3, 2);
        foreach (var (item, quantos) in ((string, int)[])[("base:tabua", 8), ("base:corda", 4), ("base:lenha", 1), ("base:barra_ferro", 4), ("base:barra_cobre", 2)]) colonia.CriarItem(item, Em(9, 11), quantos);
        var juntos = false;
        Assert.True(Ate(colonia, 300, () =>
        {
            juntos |= colonia.Gelmos.Count(g => g.Trabalhando && g.Tarefa is { Tipo: TipoTarefa.Produzir }) == 2;
            return colonia.ItemEm(Em(22, 12))?.Quantidade == 80 && bancada.Encomendas.Count == 0;
        }));
        Assert.True(juntos);
        Assert.Equal("base:flecha_liga", colonia.ItemEm(Em(22, 12))!.Tipo);
        Assert.True(Ate(colonia, 30, () => colonia.Itens.Count(i => i.Tipo is "base:besta" or Arco) == 2));
        Assert.DoesNotContain(colonia.Itens, i => i.Tipo is "base:barra_ferro" or "base:barra_cobre" or "base:tabua" or "base:corda");
    }

    [Fact]
    public void Falta_de_material_num_lado_nao_para_o_outro()
    {
        var colonia = Criar();
        for (var i = 0; i < 3; i++) colonia.CriarGelmo("T" + i, Em(8 + i, 8));
        var bancada = Montar(colonia, "base:bancada_avancada", Em(12, 12));
        colonia.Encomendar(bancada, 0);
        colonia.Encomendar(bancada.Ala!, 1);
        colonia.CriarItem("base:tabua", Em(9, 11), 1);
        colonia.CriarItem("base:barra_cobre", Em(9, 12), 1);
        // A única tábua pode ir para qualquer um dos lados: com mais quatro, os dois têm a sua.
        colonia.CriarItem("base:tabua", Em(9, 13), 4);
        Assert.True(Ate(colonia, 120, () => colonia.Itens.Any(i => i.Tipo == "base:flecha_cobre" && i.Quantidade == 20)));
        Assert.NotNull(bancada.Falta);
        Assert.Single(bancada.Encomendas);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void As_duas_metades_nascem_somem_e_se_salvam_juntas(bool pelaAla)
    {
        var colonia = Criar();
        colonia.CriarGelmo("T", Em(8, 8));
        // O pedaço da outra metade também precisa estar livre.
        _mundo.Definir(16, Chao, 13, Pedra);
        Assert.Null(colonia.CriarPosto("base:bancada_avancada", Em(12, 12)));
        _mundo.Definir(16, Chao, 13, 0);
        var antes = colonia.Postos.Count;
        var obra = Reabrir(colonia);
        obra.CriarPosto("base:bancada_avancada", Em(12, 12));
        Assert.False(Reabrir(obra).Postos.Single(p => p.Ala is not null).Ala!.Pronto);
        var bancada = Montar(colonia, "base:bancada_avancada", Em(12, 12));
        colonia.Encomendar(bancada.Ala!, 2, 3);
        colonia.DefinirUrgencia(bancada, true);
        var aberta = Reabrir(colonia);
        var outra = aberta.Postos.Single(p => p.Tipo.Id == "base:bancada_avancada");
        Assert.Equal((3, 2, true), (outra.Ala!.Encomendas[0].Restante, outra.Ala.Encomendas[0].Receita, outra.Ala.Urgente));
        aberta.RemoverPosto(pelaAla ? outra.Ala! : outra);
        Assert.Equal(antes, aberta.Postos.Count);
        Assert.Equal(16, aberta.Itens.Where(i => i.Tipo == "base:tabua").Sum(i => i.Quantidade));
        Assert.NotNull(aberta.CriarPosto("base:bancada_avancada", Em(12, 12)));
    }

    [Theory]
    [InlineData(2, 0, true)]
    [InlineData(5, 0, false)]
    [InlineData(2, 2, false)]
    public void Besta_atravessa_so_quem_esta_logo_atras_e_em_fila(int atras, int aoLado, bool acerta)
    {
        var colonia = Criar();
        var gelmo = colonia.CriarGelmo("A", Em(31, 30));
        colonia.OrdenarVestir(gelmo, colonia.CriarItem("base:besta", Em(31, 30)));
        colonia.CriarItem("base:flecha_ferro", Em(32, 30), 20);
        Assert.True(Ate(colonia, 20, () => gelmo.Flechas == 20 && gelmo.Tarefa is null));
        var (alvo, outro) = (colonia.ChamarOco()!, colonia.ChamarOco()!);
        void Por(Oco oco, Celula onde)
        {
            foreach (var (nome, valor) in ((string, object)[])[("Celula", onde), ("Posicao", onde.Centro), ("PosicaoAnterior", onde.Centro)]) typeof(Oco).GetProperty(nome)!.SetValue(oco, valor);
        }
        var vida = alvo.Vida;
        for (var i = 0; i < 20 * 12 && alvo.Vida == vida; i++)
        {
            Por(alvo, Em(31, 15));
            Por(outro, Em(31 + aoLado, 15 - atras));
            colonia.Tick();
        }
        Assert.Equal(57.6f, vida - alvo.Vida, 0.01f);
        Assert.Equal(acerta ? 28.8f : 0f, vida - outro.Vida, 0.01f);
    }

    [Fact]
    public void Besta_e_arco_nao_se_misturam_e_a_flecha_mais_forte_vem_primeiro()
    {
        var colonia = Criar();
        var gelmo = colonia.CriarGelmo("A", Em(20, 20));
        foreach (var (tipo, x) in ((string, int)[])[(Flecha, 21), ("base:flecha_liga", 26), ("base:flecha_cobre", 22)]) colonia.CriarItem(tipo, Em(x, 20), 30);
        colonia.OrdenarVestir(gelmo, colonia.CriarItem(Arco, Em(20, 20)));
        Assert.True(Ate(colonia, 30, () => gelmo.TipoDeFlecha == "base:flecha_liga"));
        colonia.OrdenarVestir(gelmo, colonia.CriarItem("base:besta", Em(20, 21)));
        Assert.True(Ate(colonia, 30, () => gelmo.Equipamentos.Values.Single().Tipo == "base:besta" && gelmo.Flechas == 20));
    }

    private static Posto Montar(Colonia.Colonia colonia, string tipo, Celula canto)
    {
        var posto = colonia.CriarPosto(tipo, canto)!;
        foreach (var (item, quantos) in posto.Tipo.Custo!) colonia.CriarItem(item, Em(10, 10), quantos);
        Assert.True(Ate(colonia, 120, () => posto.Pronto), tipo);
        return posto;
    }

    private static Colonia.Colonia Reabrir(Colonia.Colonia colonia) =>
        Partidas.Carregar(Partidas.Capturar(colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar(), Base.Tudo, ["base"]).Colonia;
}
