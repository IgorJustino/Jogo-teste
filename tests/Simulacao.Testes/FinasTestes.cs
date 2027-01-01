using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Parede e piso finos, e as alturas das formas.</summary>
public class FinasTestes
{
    private const int Chao = 8;
    private const string Parede = "base:parede_madeira", Estrutura = "base:parede_estrutura", Piso = "base:piso_madeira", Tabua = "base:tabua";
    private readonly Mundo _mundo = new(32, 32, 32);
    private readonly Colonia.Colonia _colonia;
    private readonly Navegacao _nav;

    public FinasTestes()
    {
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++) _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:pedra"));
        _nav = new Navegacao(_mundo, 0f, []);
        _colonia = new Colonia.Colonia(_nav, Base.Tudo);
    }

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private void Passar(double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) _colonia.Tick();
    }

    private Motivo Marcar(string forma, Celula onde, int rot = 0) => _colonia.Pedir(_colonia.Planejar(forma, onde, onde, rot));

    private int Tabuas => _colonia.Itens.Where(i => i.Tipo == Tabua).Sum(i => i.Quantidade);

    private static Borda Norte(Celula c) => new(c, Borda.Norte);

    [Fact]
    public void Parede_sobe_em_dois_estagios_e_gasta_tres_tabuas()
    {
        _colonia.CriarGelmo("A", Em(5, 5));
        _colonia.CriarItem(Tabua, Em(6, 5), 1);
        Assert.Equal(Motivo.Nenhum, Marcar(Parede, Em(10, 10)));
        Assert.Null(_mundo.FinaEm(Norte(Em(10, 10))));
        Passar(30);
        // Com uma tábua, só a estrutura, que já fecha a passagem.
        Assert.Equal(Estrutura, _mundo.FinaEm(Norte(Em(10, 10)))!.Forma.Id);
        Assert.False(_nav.PodePassar(Em(10, 10), Em(10, 9)));
        _colonia.CriarItem(Tabua, Em(6, 5), 2);
        Passar(60);
        Assert.Equal(Parede, _mundo.FinaEm(Norte(Em(10, 10)))!.Forma.Id);
        Assert.Empty(_colonia.Tarefas.Where(t => t.Estado != EstadoTarefa.Concluida));
        Assert.Equal(0, Tabuas);
    }

    [Fact]
    public void Cancelar_a_parede_tira_a_estrutura_e_devolve_a_tabua()
    {
        _colonia.CriarGelmo("A", Em(5, 5));
        _colonia.CriarItem(Tabua, Em(6, 5), 1);
        Marcar(Parede, Em(10, 10));
        Passar(30);
        _colonia.Cancelar(_colonia.Tarefas.Single(t => t.Tipo == TipoTarefa.Construir));
        Assert.Empty(_mundo.Finas);
        Assert.Equal(1, Tabuas);
    }

    [Fact]
    public void Parede_fica_na_borda_e_divide_so_aquele_lado()
    {
        _colonia.ConstrucaoInstantanea = true;
        // Rotações 0 a 3: norte, leste, sul e oeste da célula.
        Assert.Equal(Motivo.Nenhum, Marcar(Parede, Em(10, 10), 0));
        Assert.Equal(Motivo.Nenhum, Marcar(Parede, Em(10, 10), 1));
        Passar(1);
        Assert.Equal(2, _mundo.Finas.Count);
        Assert.False(_nav.PodePassar(Em(10, 10), Em(10, 9)));
        Assert.False(_nav.PodePassar(Em(10, 10), Em(11, 10)));
        Assert.False(_nav.PodePassar(Em(10, 10), Em(11, 9)));
        Assert.True(_nav.PodePassar(Em(10, 10), Em(9, 10)));
        Assert.True(_nav.PodePassar(Em(10, 10), Em(10, 11)));
        Assert.True(_nav.PodeFicar(Em(10, 10)) && _nav.PodeFicar(Em(10, 9)));
        // A mesma borda, vista do vizinho, já está tomada.
        Assert.NotEqual(Motivo.Nenhum, Marcar(Parede, Em(10, 9), 2));
        // Bloco na célula do lado continua podendo.
        Assert.NotNull(_colonia.PedirConstruir(Em(10, 9)));
        Assert.Equal(Motivo.Nenhum, Marcar(Piso, Em(10, 10)));
    }

    [Fact]
    public void Parede_arrastada_segue_a_propria_borda_e_o_piso_enche_o_retangulo()
    {
        Assert.Equal(4, _colonia.Planejar(Parede, Em(10, 10), Em(13, 12), 0).Pecas.Count);
        Assert.Equal(3, _colonia.Planejar(Parede, Em(10, 10), Em(13, 12), 1).Pecas.Count);
        Assert.Equal(12, _colonia.Planejar(Piso, Em(10, 10), Em(13, 12)).Pecas.Count);
    }

    [Fact]
    public void Objeto_grande_nao_se_parte_com_parede()
    {
        _colonia.ConstrucaoInstantanea = true;
        Marcar(Parede, Em(11, 10), 3);
        Passar(1);
        Assert.Null(_colonia.CriarPosto("base:estrado", Em(10, 10)));
        Assert.NotNull(_colonia.CriarPosto("base:estrado", Em(11, 10)));
        Assert.Equal(Motivo.DestinoOcupado, Marcar(Parede, Em(12, 10), 3));
    }

    [Fact]
    public void Segundo_andar_apoia_nas_paredes_anda_se_e_cai_sem_elas()
    {
        _colonia.ConstrucaoInstantanea = true;
        var alto = Em(10, 10, Chao + 2);
        Marcar(Parede, Em(10, 10), 0);
        Passar(1);
        Assert.Equal(Motivo.Nenhum, Marcar(Piso, alto));
        Passar(1);
        Assert.NotNull(_mundo.FinaEm(new Borda(alto, Borda.Chao)));
        // Em cima se fica; embaixo passam os dois blocos de altura.
        Assert.True(_nav.PodeFicar(alto));
        Assert.True(_nav.PodeFicar(Em(10, 10)));
        Assert.False(_nav.PodeFicar(Em(10, 10, Chao + 1)));
        var antes = Tabuas;
        Assert.True(_colonia.RemoverFina(Norte(Em(10, 10))));
        Assert.Empty(_mundo.Finas);
        // Três da parede e uma do piso que caiu.
        Assert.Equal(antes + 4, Tabuas);
    }

    [Fact]
    public void Piso_avanca_tres_alem_do_apoio()
    {
        _colonia.ConstrucaoInstantanea = true;
        var y = Chao + 3;
        for (var h = Chao; h < y; h++) _mundo.Definir(10, h, 10, Base.Blocos.IndiceDe("base:pedra"));
        for (var x = 11; x <= 16; x++) Marcar(Piso, Em(x, 10, y));
        Passar(1);
        Assert.Equal([11, 12, 13, 14], _mundo.Finas.Keys.Select(b => b.Celula.X).Order());
    }

    [Fact]
    public void Inimigo_derruba_a_parede_que_o_fecha()
    {
        _colonia.ConstrucaoInstantanea = true;
        _colonia.CriarPosto("base:coracao", Em(16, 16));
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(_colonia.Planejar(Parede, Em(12, 14), Em(20, 14), 0)));
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(_colonia.Planejar(Parede, Em(12, 19), Em(20, 19), 2)));
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(_colonia.Planejar(Parede, Em(12, 14), Em(12, 19), 3)));
        Assert.Equal(Motivo.Nenhum, _colonia.Pedir(_colonia.Planejar(Parede, Em(20, 14), Em(20, 19), 1)));
        Passar(1);
        var inteiras = _mundo.Finas.Count;
        Assert.NotNull(_colonia.CriarInimigo("base:vulto", Em(16, 5)));
        Passar(90);
        Assert.True(_mundo.Finas.Count < inteiras);
    }

    [Fact]
    public void Salvamento_guarda_paredes_pisos_e_a_obra_pela_metade()
    {
        _colonia.CriarGelmo("A", Em(5, 5));
        _colonia.CriarItem(Tabua, Em(6, 5), 2);
        Marcar(Piso, Em(12, 12));
        Passar(30);
        Marcar(Parede, Em(10, 10));
        Passar(30);
        var bytes = Salvamento.Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"], "Teste", null).Gravar();
        var outra = Salvamento.Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia;
        Assert.Equal(Estrutura, outra.Mundo.FinaEm(Norte(Em(10, 10)))!.Forma.Id);
        Assert.Equal(Piso, outra.Mundo.FinaEm(new Borda(Em(12, 12), Borda.Chao))!.Forma.Id);
        Assert.Equal(Parede, outra.FinaMarcada(Norte(Em(10, 10)))!.Forma.Id);
    }

    [Fact]
    public void Tora_em_pe_ocupa_dois_blocos_de_altura()
    {
        _colonia.ConstrucaoInstantanea = true;
        Assert.Equal(Motivo.Nenhum, Marcar(Base.Tudo.Formas["base:toras"].EmPe!, Em(10, 10)));
        Passar(1);
        Assert.Equal("base:toras_em_pe", _mundo.PecaEm(Em(10, 10, Chao + 1))!.Forma.Id);
        Assert.True(_nav.PodeFicar(Em(10, 10, Chao + 2)));
        Assert.True(_nav.PodeFicar(Em(10, 11)));
    }

    // De que lados da célula se sobe nela, e para que lados se sai lá em cima.
    [Theory]
    [InlineData("base:escada_canto", new[] { 0, -1, 1, 0 }, new[] { 0, 1, -1, 0 })]
    [InlineData("base:escada_canto_dentro", new[] { 0, -1, 1, 0 }, new[] { 0, 1, -1, 0 })]
    [InlineData("base:escada_caracol", new[] { 0, -1 }, new[] { 1, 0 })]
    public void Escadas_que_viram_sobem_um_bloco(string forma, int[] pes, int[] altos)
    {
        var aqui = Em(10, 10);
        Assert.Equal(Motivo.Nenhum, _colonia.ColocarPeca(forma, "base:pedra_talhada", aqui));
        var emCima = aqui with { Y = Chao + 1 };
        for (var i = 0; i < altos.Length; i += 2)
        {
            var alto = Em(10 + altos[i], 10 + altos[i + 1], Chao + 1);
            _mundo.Definir(alto.X, Chao, alto.Z, Base.Blocos.IndiceDe("base:pedra"));
            Assert.True(_nav.PodePassar(emCima, alto), $"sair por {alto}");
        }
        for (var i = 0; i < pes.Length; i += 2)
            Assert.True(_nav.PodePassar(Em(10 + pes[i], 10 + pes[i + 1]), emCima), $"entrar pelo passo {pes[i]},{pes[i + 1]}");
    }

    [Theory]
    [InlineData("base:inteiro", 1f)]
    [InlineData("base:duplo", 1f)]
    [InlineData("base:escada", 1f)]
    [InlineData("base:escada_canto", 1f)]
    [InlineData("base:escada_canto_dentro", 1f)]
    [InlineData("base:escada_caracol", 1f)]
    [InlineData("base:meio_arco", 1f)]
    [InlineData("base:ponta_redonda", 1f)]
    [InlineData("base:quina_redonda", 1f)]
    [InlineData("base:quarto_redondo", 1f)]
    [InlineData("base:coluna", 1f)]
    [InlineData("base:mao_francesa", 1f)]
    [InlineData("base:parapeito", 1f)]
    [InlineData("base:toras", 1f)]
    [InlineData("base:toras_em_pe", 2f)]
    [InlineData("base:ameia", 1.43f)]
    [InlineData("base:ameia_canto", 1.43f)]
    [InlineData("base:ameia_dupla", 1.43f)]
    [InlineData("base:parede_madeira", 2f)]
    [InlineData("base:parede_estrutura", 2f)]
    [InlineData("base:piso_madeira", 0.1f)]
    [InlineData("base:piso_pedra", 0.09f)]
    public void Cada_forma_tem_a_altura_certa_e_parte_do_chao(string forma, float altura)
    {
        var tipo = Base.Tudo.Formas[forma];
        var malha = new MalhaPedaco();
        malha.MontarSozinha(Base.Blocos, tipo, Base.Blocos.IndiceDe(tipo.Material ?? "base:pedra_talhada"));
        var baixo = malha.Vertices.Min(v => v.Y);
        // Sozinha, a peça sai centrada na célula da âncora.
        Assert.Equal(-0.5f, baixo, 2);
        Assert.Equal(altura, malha.Vertices.Max(v => v.Y) - baixo, 2);
    }

    [Fact]
    public void Toda_forma_nova_esta_na_lista_de_alturas()
    {
        var listadas = typeof(FinasTestes).GetMethod(nameof(Cada_forma_tem_a_altura_certa_e_parte_do_chao))!
            .GetCustomAttributesData().Where(a => a.AttributeType == typeof(InlineDataAttribute))
            .Select(a => (string)((IReadOnlyCollection<System.Reflection.CustomAttributeTypedArgument>)a.ConstructorArguments[0].Value!).First().Value!);
        Assert.Equal(Base.Tudo.Formas.Todas.Values.Where(f => f.Viga is null).Select(f => f.Id).Order(StringComparer.Ordinal), listadas.Order(StringComparer.Ordinal));
    }
}
