using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Flores, horta, frutíferas, cogumelos, colmeias, cristais, lanternas e vasos.</summary>
public class JardimTestes
{
    private const int Chao = 8;

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);
    private static Planta Pe(string tipo, int x, int z) => new("base:" + tipo, x + 0.5f, Chao, z + 0.5f, 0, 1f);

    /// <summary>Plano de grama, com um rio de x = 40 em diante.</summary>
    private static Colonia.Colonia Criar(int gelmos, params Planta[] plantas)
    {
        var mundo = new Mundo(48, 32, 48);
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++)
            mundo.PreencherColuna(x, z, 0, x < 40 ? Chao : Chao - 3, Base.Blocos.IndiceDe("base:grama"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo, Chao - 0.3f, plantas), Base.Tudo, plantas);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(10 + i, 5)).Saciedade = 100f;
        return colonia;
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static int Total(Colonia.Colonia colonia, string tipo) => colonia.Itens.Where(i => i.Tipo == "base:" + tipo).Sum(i => i.Quantidade);
    private static string? Planta(Colonia.Colonia colonia, int x, int z) => colonia.Plantas.Where(p => (int)p.X == x && (int)p.Z == z).Select(p => p.Tipo).SingleOrDefault();
    private static Planta[] Canteiro(int x, int z, int quantas, params string[] tipos) => [.. Enumerable.Range(0, quantas).Select(i => Pe(tipos[i % tipos.Length], x + i % 4, z + i / 4))];

    private static Posto Natural(Colonia.Colonia colonia, Celula onde) => colonia.CriarPosto("base:colmeia_natural", onde)!;

    private static Colonia.Colonia Reabrir(Colonia.Colonia colonia)
    {
        var bytes = Partidas.Capturar(colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();
        var aberta = Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia;
        Assert.Equal(bytes, Partidas.Capturar(aberta, DateTimeOffset.UnixEpoch, ["base"]).Gravar());
        return aberta;
    }

    [Fact]
    public void Tudo_o_que_se_planta_tem_grupo_e_tudo_o_que_vira_existe()
    {
        Assert.Equal(10, Base.Tudo.Plantas.Values.Count(p => p.Grupo == "flor"));
        Assert.Equal(7, Base.Tudo.Plantas.Values.Count(p => p.Grupo == "cristal"));
        Assert.All(Base.Tudo.Plantas.Values.Where(p => p.Plantavel), p => Assert.NotNull(p.Grupo));
        Assert.All(Base.Tudo.Plantas.Values.Where(p => p.Semente is not null), p => Assert.True(p.Grupo is not null));
    }

    [Theory]
    [InlineData("\"vira\": { \"planta\": \"meu:nada\", \"segundos\": 5 }")]
    [InlineData("\"vira\": { \"planta\": \"meu:pe\" }")]
    [InlineData("\"depois\": \"meu:nada\"")]
    public void Fase_que_nao_existe_e_recusada_na_carga(string campo)
    {
        var catalogos = new Catalogos();
        catalogos.Itens.CarregarJson("base", "[{ \"id\": \"base:x\", \"nome\": \"b\", \"cor\": \"#8a8378\", \"forma\": \"geodo\" }]");
        Assert.Throws<FormatException>(() => catalogos.CarregarPlantas("meu", "[{ \"id\": \"meu:pe\", \"nome\": \"pé\", \"coleta\": \"alimento\", \"acao\": \"x\", \"solta\": \"base:x\", " + campo + " }]"));
    }

    [Fact]
    public void Flor_e_plantada_de_graca_cresce_e_nao_e_colhida_nem_barra_o_caminho()
    {
        var colonia = Criar(1);
        Assert.NotNull(colonia.PedirPlantio(Em(12, 10), "base:margarida"));
        Passar(colonia, 20);
        Assert.Empty(colonia.Tarefas);
        Assert.Equal(1, colonia.Mudas);
        Passar(colonia, 245);
        Assert.Equal(0, colonia.Mudas);
        Assert.Null(colonia.PedirColeta(Em(12, 10)));
        colonia.OrdenarIr(colonia.Gelmos, Em(12, 10));
        Passar(colonia, 10);
        Assert.Equal(Em(12, 10), colonia.Gelmos[0].Celula);
        // Outra coisa pode tomar o lugar da flor.
        Assert.NotNull(colonia.PedirPlantio(Em(12, 10), "base:pinheiro"));
    }

    [Theory]
    [InlineData("tufo_plantado", 240, 5)]
    [InlineData("arbusto_plantado", 600, 15)]
    public void Capim_e_arbusto_se_plantam_com_uma_fibra_longe_da_agua_e_crescem_de_novo(string tipo, int segundos, int rende)
    {
        var colonia = Criar(1);
        Assert.NotNull(colonia.PedirPlantio(Em(12, 10), "base:" + tipo));
        Passar(colonia, 5);
        Assert.Equal(Motivo.FaltaSemente, Assert.Single(colonia.Tarefas).Motivo);
        colonia.CriarItem("base:fibra", Em(12, 8), 4);
        Passar(colonia, 20);
        Assert.Equal(3, Total(colonia, "fibra"));
        Assert.Null(colonia.PedirColeta(Em(12, 10), "colher"));
        colonia = Reabrir(colonia);
        for (var vez = 1; vez <= 2; vez++)
        {
            Passar(colonia, segundos + 5);
            Assert.Equal(0, colonia.Mudas);
            colonia.Gelmos[0].Saciedade = 100f;
            Assert.NotNull(colonia.PedirColeta(Em(12, 10), "colher"));
            Passar(colonia, 20);
            Assert.Equal(3 + rende * vez, Total(colonia, "fibra"));
            Assert.Equal("base:" + tipo, Planta(colonia, 12, 10));
        }
    }

    [Theory]
    [InlineData("cenoura", 3)]
    [InlineData("beterraba", 3)]
    [InlineData("repolho", 2)]
    [InlineData("tomate", 4)]
    [InlineData("trigo", 4)]
    public void Hortalica_gasta_uma_cresce_perto_da_agua_e_e_colhida_sozinha(string tipo, int rende)
    {
        var colonia = Criar(1);
        colonia.CriarItem("base:" + tipo, Em(30, 10), 4);
        Assert.Null(colonia.PedirPlantio(Em(20, 10), $"base:pe_{tipo}_plantada"));
        Assert.NotNull(colonia.PedirPlantio(Em(36, 10), $"base:pe_{tipo}_plantada"));
        Passar(colonia, 40);
        Assert.Equal(3, Total(colonia, tipo));
        colonia.Gelmos[0].Saciedade = 100f;
        Passar(colonia, 500);
        Assert.Equal(3 + rende, Total(colonia, tipo));
        Assert.Equal(1, colonia.Mudas);
    }

    [Fact]
    public void Cogumelo_so_se_planta_na_sombra()
    {
        var colonia = Criar(1, Pe("carvalho", 20, 20));
        colonia.CriarItem("base:item_cogumelo_azul", Em(12, 8), 4);
        const string tipo = "base:cogumelo_azul_plantado";
        Assert.False(colonia.PodeCultivar(Em(12, 20), tipo));
        Assert.True(colonia.PodeCultivar(Em(22, 21), tipo));
        colonia.Mundo.Definir(12, Chao + 3, 20, Base.Blocos.IndiceDe("base:pedra"));
        Assert.True(colonia.PodeCultivar(Em(12, 20), tipo));
        Assert.NotNull(colonia.PedirPlantio(Em(22, 21), tipo));
        Passar(colonia, 30);
        Assert.Equal(tipo, Planta(colonia, 22, 21));
        Assert.Equal(3, Total(colonia, "item_cogumelo_azul"));
    }

    [Fact]
    public void Frutifera_da_fruta_fica_em_pe_e_da_de_novo()
    {
        var colonia = Criar(1, Pe("macieira_carregada", 20, 10));
        Assert.NotNull(colonia.PedirColeta(Em(20, 10), "alimento"));
        Passar(colonia, 20);
        Assert.Equal(5, Total(colonia, "maca"));
        Assert.Equal("base:macieira", Planta(colonia, 20, 10));
        Assert.Null(colonia.PedirColeta(Em(20, 10), "alimento"));
        Passar(colonia, 485);
        Assert.Equal("base:macieira_carregada", Planta(colonia, 20, 10));
    }

    [Fact]
    public void Cortar_a_arvore_com_frutas_derruba_as_frutas_junto()
    {
        var colonia = Criar(1, Pe("mangueira_carregada", 20, 10));
        Assert.NotNull(colonia.PedirColeta(Em(20, 10), "cortar"));
        Passar(colonia, 20);
        Assert.Equal((5, 2), (Total(colonia, "manga"), Total(colonia, "lenha")));
        Assert.True(colonia.TocoEm(Em(20, 10)));
    }

    [Fact]
    public void Frutifera_plantada_vira_arvore_e_depois_carrega_e_so_perto_da_colonia_e_colhida_sozinha()
    {
        var colonia = Criar(1, Pe("laranjeira_carregada", 38, 40));
        colonia.CriarPosto("base:estrado", Em(6, 6));
        colonia.PedirPlantio(Em(14, 10), "base:limoeiro");
        for (var i = 0; i < 1300; i++)
        {
            Passar(colonia, 1);
            colonia.Gelmos[0].Saciedade = 100f;
        }
        Assert.True(Total(colonia, "limao") >= 4);
        Assert.Equal("base:laranjeira_carregada", Planta(colonia, 38, 40));
    }

    [Fact]
    public void Abelhas_visitam_as_flores_fazem_mel_e_se_multiplicam()
    {
        var colonia = Criar(0, Canteiro(20, 20, 8, "margarida", "rosa"));
        var colmeia = Natural(colonia, Em(24, 24));
        // 6 abelhas, 6 flores ao mesmo tempo: 0,3 visita por segundo. A abelha nova vem com 60.
        Passar(colonia, 195);
        Assert.Equal(6, colmeia.Enxame!.Abelhas);
        Passar(colonia, 15);
        Assert.Equal(7, colmeia.Enxame.Abelhas);
        Passar(colonia, 170);
        Assert.Equal(1, colmeia.Enxame.Favos);
        Passar(colonia, 3000);
        Assert.Equal((10, 6, Motivo.ColmeiaCheia), (colmeia.Enxame.Abelhas, colmeia.Enxame.Favos, colmeia.Impedimento));
    }

    [Fact]
    public void Sem_flores_ou_de_noite_a_colmeia_para()
    {
        var colonia = Criar(0);
        var colmeia = Natural(colonia, Em(24, 24));
        Passar(colonia, 30);
        Assert.Equal((0, Motivo.SemFlores), (colmeia.Enxame!.Visitas, colmeia.Impedimento));

        var outra = Criar(0, Canteiro(20, 20, 8, "lavanda"));
        outra.CriarPosto("base:coracao", Em(5, 5));
        var comFlores = Natural(outra, Em(24, 24));
        outra.IniciarCalendario();
        while (outra.Calendario!.Fase != FaseDoDia.Noite) outra.Tick();
        var ate = comFlores.Enxame!.Visitas;
        Assert.True(ate > 0);
        Passar(outra, 60);
        Assert.Equal(ate, comFlores.Enxame.Visitas);
    }

    [Fact]
    public void Cada_flor_e_de_uma_colmeia_so()
    {
        var colonia = Criar(0, Canteiro(20, 20, 8, "tulipa"));
        var (perto, longe) = (Natural(colonia, Em(24, 20)), Natural(colonia, Em(18, 20)));
        Passar(colonia, 10);
        Assert.Equal(8, colonia.FloresDe(perto) + colonia.FloresDe(longe));
        Assert.True(colonia.FloresDe(perto) > 0 && colonia.FloresDe(longe) > 0);
    }

    [Fact]
    public void Colmeia_construida_espera_abelhas_e_recebe_da_vizinha_cheia()
    {
        var colonia = Criar(1, Canteiro(20, 20, 12, "girassol"));
        colonia.CriarItem("base:tabua", Em(14, 8), 6);
        var nova = colonia.CriarPosto("base:colmeia", Em(20, 26))!;
        Passar(colonia, 40);
        Assert.Equal((true, Motivo.EsperandoAbelhas), (nova.Pronto, nova.Impedimento));
        var natural = Natural(colonia, Em(24, 24));
        for (var i = 0; i < 900; i++)
        {
            Passar(colonia, 1);
            colonia.Gelmos[0].Saciedade = 100f;
        }
        Assert.True(nova.Enxame!.Abelhas >= 4);
        // Com abelhas, não se desmonta.
        colonia.RemoverPosto(nova);
        Assert.Contains(nova, colonia.Postos);
        Assert.True(natural.Enxame!.Abelhas >= 6);
    }

    [Fact]
    public void Colmeia_e_levada_com_tudo_dentro_e_volta_a_funcionar()
    {
        var colonia = Criar(1);
        var colmeia = Natural(colonia, Em(24, 24));
        colmeia.Enxame!.Favos = 2;
        Assert.Null(colonia.MudarColmeia(colmeia, Em(24, 24)));
        Assert.NotNull(colonia.MudarColmeia(colmeia, Em(12, 12)));
        Assert.Empty(colonia.Postos);
        Passar(colonia, 12);
        colonia = Reabrir(colonia);
        Passar(colonia, 40);
        var posta = Assert.Single(colonia.Postos);
        Assert.Equal((Em(12, 12), 6, 2), (posta.Canto, posta.Enxame!.Abelhas, posta.Enxame.Favos));
        Assert.Empty(colonia.Itens);
    }

    [Fact]
    public void Colmeia_largada_no_caminho_se_assenta_ali()
    {
        var colonia = Criar(1);
        var ordem = colonia.MudarColmeia(Natural(colonia, Em(24, 24)), Em(12, 40))!;
        while (colonia.Gelmos[0].Item is null) colonia.Tick();
        Passar(colonia, 3);
        colonia.Cancelar(ordem);
        Passar(colonia, 2);
        Assert.Equal(6, Assert.Single(colonia.Postos).Enxame!.Abelhas);
        Assert.Null(colonia.Gelmos[0].Item);
    }

    [Fact]
    public void Com_pote_vem_mel_e_sem_pote_vem_favos()
    {
        var colonia = Criar(1);
        colonia.CriarPosto("base:estrado", Em(16, 16));
        colonia.CriarItem("base:batata_geodo", Em(12, 8), 8);
        var colmeia = Natural(colonia, Em(20, 20));
        colmeia.Enxame!.Favos = 3;
        Passar(colonia, 25);
        Assert.Equal((3, 0), (Total(colonia, "favo"), colmeia.Enxame.Favos));

        colonia.CriarItem(Colonia.Colonia.Pote, Em(12, 12), 2);
        colmeia.Enxame.Favos = 3;
        Passar(colonia, 30);
        Assert.Equal((1, 1, 3, 0), (Total(colonia, "pote"), Total(colonia, "pote_mel"), Total(colonia, "favo"), colmeia.Enxame.Favos));
        Assert.Null(colonia.Gelmos[0].Item);
    }

    [Fact]
    public void O_forno_faz_potes()
    {
        var colonia = Criar(1);
        colonia.CriarItem("base:bloco_pedra", Em(12, 8), 2);
        colonia.CriarItem("base:lenha", Em(14, 8), 4);
        colonia.CriarItem("base:cascalho", Em(16, 8), 25);
        var forno = colonia.CriarPosto("base:fornalha", Em(12, 12))!;
        colonia.EscolherReceita(forno, 2);
        Passar(colonia, 120);
        Assert.True(Total(colonia, "pote") >= 4);
    }

    [Fact]
    public void Cristal_espera_as_abelhas_amadurece_e_rende_tres_lascas()
    {
        var colonia = Criar(1, Pe("cristaleira_verde", 20, 20));
        colonia.CriarPosto("base:estrado", Em(10, 14));
        Passar(colonia, 60);
        Assert.Equal(3, colonia.VisitasQueFaltam(Em(20, 20)));
        Natural(colonia, Em(24, 20));
        Passar(colonia, 90);
        Assert.Equal("base:cristaleira_verde_fechada", Planta(colonia, 20, 20));
        colonia.Gelmos[0].Saciedade = 100f;
        Passar(colonia, 400);
        Assert.Equal(3, Total(colonia, "lasca_verde"));
        Assert.Equal("base:cristaleira_verde", Planta(colonia, 20, 20));
        Assert.Equal(1, colonia.Mudas);
        // A lasca planta outra da mesma cor.
        Assert.NotNull(colonia.PedirPlantio(Em(14, 20), "base:cristaleira_verde"));
        Passar(colonia, 30);
        Assert.Equal(2, Total(colonia, "lasca_verde"));
    }

    [Fact]
    public void Flor_no_vaso_conta_para_as_abelhas_e_cada_vaso_aceita_o_seu_grupo()
    {
        var colonia = Criar(1);
        colonia.CriarItem("base:cascalho", Em(12, 8), 25);
        var vaso = colonia.CriarPosto("base:vaso_pequeno", Em(14, 14))!;
        Assert.Null(colonia.VasoEm(Em(14, 14)));
        Passar(colonia, 25);
        Assert.Equal(vaso, colonia.VasoEm(Em(14, 14)));
        Assert.Null(colonia.PedirPlantio(Em(14, 14), "base:pinheiro"));
        Assert.NotNull(colonia.PedirPlantio(Em(14, 14), "base:orquidea"));
        Passar(colonia, 20);
        Assert.Equal("base:orquidea", vaso.Planta);
        var colmeia = Natural(colonia, Em(18, 14));
        Passar(colonia, 30);
        Assert.Equal(1, colonia.FloresDe(colmeia));
        Assert.True(colmeia.Enxame!.Visitas > 0);
        colonia = Reabrir(colonia);
        Assert.Equal("base:orquidea", colonia.VasoEm(Em(14, 14))!.Planta);
        colonia.RemoverPosto(colonia.VasoEm(Em(14, 14))!);
        Assert.Equal(25, Total(colonia, "cascalho"));
    }

    [Fact]
    public void Lanterna_em_pe_barra_a_pendurada_nao_e_sem_apoio_as_duas_caem()
    {
        var colonia = Criar(1);
        colonia.CriarItem("base:barra_ferro", Em(12, 8), 2);
        Assert.Null(colonia.CriarPosto("base:lanterna_ferro", Em(16, 14), true));
        colonia.Mundo.Definir(16, Chao + 3, 13, Base.Blocos.IndiceDe("base:pedra"));
        for (var y = Chao; y < Chao + 3; y++) colonia.Mundo.Definir(16, y, 13, Base.Blocos.IndiceDe("base:pedra"));
        colonia.Mundo.Definir(16, Chao + 3, 14, Base.Blocos.IndiceDe("base:pedra"));
        var pendurada = colonia.CriarPosto("base:lanterna_ferro", Em(16, 14), true)!;
        var emPe = colonia.CriarPosto("base:lanterna_ferro", Em(12, 14))!;
        Passar(colonia, 40);
        Assert.True(pendurada is { Pronto: true, Pendurada: true } && emPe.Pronto);
        colonia = Reabrir(colonia);
        colonia.OrdenarIr(colonia.Gelmos, Em(16, 14));
        Passar(colonia, 15);
        Assert.Equal(Em(16, 14), colonia.Gelmos[0].Celula);
        colonia.Mundo.Definir(16, Chao + 3, 14, CatalogoBlocos.Ar);
        colonia.Mundo.Definir(12, Chao - 1, 14, CatalogoBlocos.Ar);
        Assert.Empty(colonia.Postos);
        Assert.Equal(2, Total(colonia, "barra_ferro"));
    }

    [Fact]
    public void Salva_e_abre_no_meio_de_cada_fase()
    {
        var colonia = Criar(2, [Pe("cristaleira_preta", 20, 20), Pe("goiabeira", 30, 30), .. Canteiro(22, 22, 6, "sininho")]);
        var colmeia = Natural(colonia, Em(24, 20));
        colmeia.Enxame!.Favos = 4;
        colonia.CriarItem(Colonia.Colonia.Pote, Em(12, 12), 1);
        colonia.CriarItem("base:batata_geodo", Em(12, 8), 8);
        colonia.CriarPosto("base:estrado", Em(16, 16));
        for (var i = 0; i < 6; i++)
        {
            Passar(colonia, 3);
            colonia = Reabrir(colonia);
        }
        Passar(colonia, 100);
        Assert.Equal(1, Total(colonia, "pote_mel"));
        Assert.Equal("base:cristaleira_preta_fechada", Planta(colonia, 20, 20));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(42)]
    public void O_mapa_novo_traz_o_jardim_e_as_colmeias_com_flores_ao_alcance(int semente)
    {
        var colonia = InicioDeJogo.Criar(GeradorTerreno.Gerar(Base.Blocos, semente), Base.Tudo);
        var porTipo = colonia.Plantas.CountBy(p => p.Tipo).ToDictionary();
        foreach (var tipo in new[] { "pe_cenoura", "pe_trigo", "cogumelo_azul", "macieira_carregada", "goiabeira_carregada" }) Assert.True(porTipo["base:" + tipo] >= 3, tipo);
        Assert.Equal(7, porTipo.Keys.Count(t => t.StartsWith("base:cristaleira_")));
        var colmeias = colonia.Postos.Where(p => p.Enxame is not null).ToArray();
        Assert.InRange(colmeias.Length, 4, 5);
        Assert.Contains(colmeias, c => colonia.ArvoreDaColmeia(c) is not null);
        Passar(colonia, 2);
        Assert.All(colmeias, c => Assert.True(colonia.FloresDe(c) >= 3));
    }
}
