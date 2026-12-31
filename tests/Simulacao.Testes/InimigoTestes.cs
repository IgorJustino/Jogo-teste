using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>Tipos de inimigo: catálogo, mistura das ondas e salvamento. Nenhuma luta aqui.</summary>
public class InimigoTestes
{
    private static readonly Calendario Noites = new(Base.Tudo.Invasoes!);

    [Fact]
    public void Lasca_e_Vulto_vem_do_mod_base()
    {
        Assert.Equal((80f, 7f, 1f), (Base.Tudo.Inimigos["base:lasca"].Vida, Base.Tudo.Inimigos["base:lasca"].Golpe, Base.Tudo.Inimigos["base:lasca"].Altura));
        Assert.Equal(TipoInimigo.Vulto, Base.Tudo.Inimigos["base:vulto"]);
    }

    [Theory]
    [InlineData(1, 1, 0)]
    [InlineData(2, 1, 1)]
    [InlineData(3, 2, 1)]
    [InlineData(4, 3, 2)]
    [InlineData(5, 3, 3)]
    [InlineData(6, 3, 4, 0, 1)]
    [InlineData(8, 5, 6, 0, 1)]
    [InlineData(10, 5, 7, 1, 1)]
    [InlineData(11, 6, 7, 1, 1)]
    [InlineData(12, 4, 8, 1, 2, 1)]
    [InlineData(16, 7, 11, 1, 2, 1)]
    [InlineData(25, 9, 16, 2, 3, 2)]
    [InlineData(50, 13, 24, 3, 5, 3)]
    [InlineData(70, 19, 28, 3, 6, 4)]
    [InlineData(500, 19, 28, 3, 6, 4)]
    public void Cada_onda_diz_quantos_de_cada_tipo(int noite, int vultos, int lascas, int colossos = 0, int fundeiros = 0, int matrizes = 0)
    {
        var tipos = Noites.Tipos(noite).ToDictionary(t => t.Tipo, t => t.Quantos);
        int Quantos(string tipo) => tipos.GetValueOrDefault("base:" + tipo);
        Assert.Equal((vultos, lascas, colossos, fundeiros, matrizes), (Quantos("vulto"), Quantos("lasca"), Quantos("colosso"), Quantos("fundeiro"), Quantos("matriz")));
    }

    [Fact]
    public void Nenhum_tipo_diminui_de_uma_onda_para_a_outra_fora_o_Vulto()
    {
        for (var noite = 2; noite <= 80; noite++)
            foreach (var (tipo, quantos) in Noites.Tipos(noite - 1))
                if (tipo != "base:vulto") Assert.True(Noites.Tipos(noite).Single(t => t.Tipo == tipo).Quantos >= quantos);
    }

    [Fact]
    public void Quem_entra_em_cada_vez_soma_o_que_a_onda_anunciou_e_comeca_por_um_Vulto()
    {
        for (var noite = 1; noite <= 80; noite++)
        {
            var vezes = Enumerable.Range(0, Noites.Quantidade(noite)).Select(i => Noites.TipoNaVez(noite, i)).ToList();
            Assert.Equal("base:vulto", vezes[0]);
            foreach (var (tipo, quantos) in Noites.Tipos(noite)) Assert.Equal(quantos, vezes.Count(v => v == tipo));
        }
    }

    [Fact]
    public void Todos_entram_ate_a_metade_da_noite_em_bandos()
    {
        for (var noite = 1; noite <= 80; noite++)
        {
            var quantidade = Noites.Quantidade(noite);
            var intervalos = Enumerable.Range(1, quantidade - 1).Select(i => Noites.TicksEntreEntradas(quantidade, i)).ToList();
            Assert.All(intervalos, i => Assert.True(i >= 20));
            Assert.True(intervalos.Sum() <= Base.Tudo.Invasoes!.NoiteSegundos * 20L / 2);
        }
    }

    [Fact]
    public void Onda_grande_para_em_30_vivos_e_o_proximo_entra_quando_um_sai()
    {
        var mundo = new Mundo(48, 32, 48);
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++) mundo.PreencherColuna(x, z, 0, 8, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo), Base.Tudo);
        colonia.IniciarCalendario();
        while (colonia.Calendario!.Dia < 70 || colonia.Calendario.Fase == FaseDoDia.Dia) colonia.PularParaProximoEntardecer();
        // Fora da onda, não ocupa lugar.
        colonia.ChamarOco();
        for (var i = 0; i < 200 * 20; i++)
        {
            colonia.Tick();
            // Sem Coração no mapa eles desistiriam; aqui ficam esperando.
            foreach (var oco in colonia.Ocos) oco.Perdido = 0f;
        }
        Assert.Equal((30, 60, 30), (colonia.OndaAtual!.Entraram, colonia.OndaAtual.Quantidade, colonia.Ocos.Count(o => o.DaOnda)));
        colonia.Derrubar(colonia.Ocos.First(o => o.DaOnda));
        for (var i = 0; i < 20; i++) colonia.Tick();
        Assert.Equal((31, 30), (colonia.OndaAtual.Entraram, colonia.Ocos.Count(o => o.DaOnda)));
    }

    [Theory]
    [InlineData("\"base:nada\": 1")]
    [InlineData("\"base:lasca\": 2")]
    [InlineData("\"base:lasca\": -1")]
    [InlineData("\"base:vulto\": 1")]
    public void Onda_recusa_tipo_que_nao_existe_ou_quantidade_errada(string outros)
    {
        var catalogos = new Catalogos();
        catalogos.CarregarInimigos("base", """[{ "id": "base:lasca", "nome": "Lasca", "plural": "Lascas", "vida": 80, "golpe": 7 }]""");
        Assert.Throws<FormatException>(() => catalogos.CarregarInvasoes($$"""{ "diaSegundos": 360, "entardecerSegundos": 120, "noiteSegundos": 240, "primeiraNoite": 1, "intervaloNoites": 1, "ondas": [{ "onda": 1, "ocos": 1, "outros": { {{outros}} } }], "doisLadosDesdeNoite": 4, "intervaloEntradasSegundos": 15, "avisoSegundos": 60 }"""));
    }

    [Theory]
    [InlineData("""{ "id": "base:x", "nome": "X", "plural": "X", "vida": 0, "golpe": 1 }""")]
    [InlineData("""{ "id": "base:x", "nome": "X", "vida": 1, "golpe": 1 }""")]
    [InlineData("""{ "id": "outro:x", "nome": "X", "plural": "X", "vida": 1, "golpe": 1 }""")]
    public void Catalogo_recusa_inimigo_incompleto(string json) => Assert.Throws<FormatException>(() => new Catalogos().CarregarInimigos("base", $"[{json}]"));

    [Fact]
    public void Partida_guarda_o_tipo_e_a_antiga_abre_como_Vulto()
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++) mundo.PreencherColuna(x, z, 0, 8, Base.Blocos.IndiceDe("base:pedra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo, 0, []), Base.Tudo, []);
        Assert.Equal((80f, 7f), (colonia.ChamarOco("base:lasca")!.Vida, colonia.Ocos[0].Dano));
        colonia.ChamarOco();
        var arquivo = Partidas.Capturar(colonia, DateTimeOffset.UnixEpoch, ["base"], "Teste", null).Gravar();
        Assert.Equal(["base:lasca", "base:vulto"], Abrir(arquivo).Ocos.Select(o => o.Tipo.Id));

        using var texto = new MemoryStream();
        using (var gzip = new System.IO.Compression.GZipStream(new MemoryStream(arquivo), System.IO.Compression.CompressionMode.Decompress)) gzip.CopyTo(texto);
        var json = System.Text.Json.Nodes.JsonNode.Parse(texto.ToArray())!;
        foreach (var oco in json["ocos"]!.AsArray()) Assert.True(oco!.AsObject().Remove("tipo"));
        using var antiga = new MemoryStream();
        using (var gzip = new System.IO.Compression.GZipStream(antiga, System.IO.Compression.CompressionLevel.Fastest, true)) gzip.Write(System.Text.Encoding.UTF8.GetBytes(json.ToJsonString()));
        Assert.All(Abrir(antiga.ToArray()).Ocos, o => Assert.Equal("base:vulto", o.Tipo.Id));
    }

    private static Colonia.Colonia Abrir(byte[] bytes) => Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia;
}
