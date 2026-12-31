using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Salvamento;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

/// <summary>Regras próprias da Matriz: as Lascas que ela arremessa e os esporos. Não mede equilíbrio de ondas.</summary>
public class MatrizTestes(ITestOutputHelper saida)
{
    private const int Chao = 8;
    private const string Matriz = "base:matriz", Lasca = "base:lasca";
    private readonly Mundo _mundo = new(48, 32, 48);
    private Colonia.Colonia _colonia = null!;

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private Oco Criar(int x = 24, int z = 10, bool arvore = false)
    {
        for (var j = 0; j < 48; j++)
        for (var i = 0; i < 48; i++) _mundo.PreencherColuna(i, j, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        _colonia = new Colonia.Colonia(new Navegacao(_mundo, 0f, []), Base.Tudo) { ConstrucaoInstantanea = true };
        if (arvore) _colonia.CriarPosto("base:coracao", Em(23, 38));
        return _colonia.CriarInimigo(Matriz, Em(x, z))!;
    }

    private Gelmo Alvo(int x, int z)
    {
        var gelmo = _colonia.CriarGelmo("Alvo", Em(x, z));
        gelmo.SemLutarAte = 1e9;
        return gelmo;
    }

    private List<Oco> Lascas => _colonia.Ocos.Where(o => o.Tipo.Id == Lasca).ToList();

    private bool Ate(double segundos, Func<bool> pronto)
    {
        for (var i = 0; i < segundos * 20 && !pronto() && !_colonia.Acabou; i++) _colonia.Tick();
        return pronto();
    }

    [Fact]
    public void Arremessa_uma_Lasca_que_fere_se_abre_e_ataca()
    {
        var mae = Criar();
        var gelmo = Alvo(34, 10);
        Assert.True(Ate(5, () => _colonia.Pedras.Count > 0));
        Assert.Equal(Lasca, _colonia.Pedras[0].Cria);
        Assert.True(Ate(4, () => Lascas.Count == 1));
        Assert.Equal(93f, gelmo.Vida, 0.5f);
        var cria = Lascas[0];
        Assert.Equal(mae.Id, cria.Mae);
        var onde = cria.Posicao;
        Ate(Colonia.Colonia.TempoDeAbrir - 0.1, () => false);
        Assert.Equal((onde, 93f), (cria.Posicao, MathF.Round(gelmo.Vida)));
        Assert.True(Ate(5, () => gelmo.Vida < 90f));
    }

    [Fact]
    public void Tem_no_maximo_tres_vivas_e_so_faz_outra_quando_uma_cai()
    {
        var mae = Criar();
        for (var i = 0; i < 1600; i++)
        {
            // Sempre há um alvo inteiro à vista, fora do alcance das mãos dela.
            if (_colonia.Gelmos.Count == 0) Alvo(34, 10);
            _colonia.Gelmos[0].Vida = 100f;
            (mae.Celula, mae.Posicao) = (Em(24, 10), Em(24, 10).Centro);
            _colonia.Tick();
            Assert.True(Lascas.Count + _colonia.Pedras.Count <= 3);
        }
        Assert.Equal(3, Lascas.Count);
        _colonia.Derrubar(Lascas[0]);
        Assert.True(Ate(12, () => _colonia.Pedras.Count > 0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sem_Gelmo_a_vista_joga_na_porta_ou_no_muro_que_fecha_o_caminho(bool comPorta)
    {
        var mae = Criar(arvore: true);
        var porta = comPorta ? _colonia.CriarPosto("base:portao_reforcado", Em(24, 25))! : null;
        _colonia.Tick();
        for (var x = 0; x < 48; x++)
        for (var y = Chao; y < Chao + 4; y++)
            if (porta?.NoVao(Em(x, 26, y)) != true) _mundo.Definir(x, y, 26, Base.Blocos.IndiceDe("base:pedra_talhada"));
        Assert.True(Ate(30, () => Lascas.Count > 0));
        Assert.True(mae.Celula.Z < 24, "jogou de longe");
        Assert.InRange(Lascas[0].Celula.Z, 23, 25);
        if (porta is not null) Assert.Equal(36f, porta.Dano);
        Assert.True(Ate(200, () => _colonia.Ocos.Any(o => o.Arrancando)));
    }

    [Fact]
    public void Depois_de_jogar_ela_nao_fica_parada_esperando()
    {
        var mae = Criar();
        Alvo(35, 10);
        Assert.True(Ate(4, () => mae.Tiro is not null));
        Assert.True(Ate(4, () => mae.Tiro is null));
        var x = mae.Celula.X;
        Assert.True(Ate(3, () => mae.Celula.X > x));
    }

    [Fact]
    public void Esporos_deixam_lento_e_fraco_so_quem_esta_perto()
    {
        var mae = Criar();
        mae.ProximaPedrada = 1e9;
        var (perto, longe) = (Alvo(26, 10), Alvo(24, 30));
        _colonia.Tick();
        Assert.Equal(0.4f, perto.Esporos!.Lentidao);
        Assert.Null(longe.Esporos);
        perto.SemLutarAte = 0;
        _colonia.OrdenarAtacar([perto], mae);
        Assert.True(Ate(5, () => mae.Vida < 120f));
        Assert.Equal(120f - 0.75f * _colonia.GolpeDe(perto), mae.Vida, 0.01f);
        _colonia.Derrubar(mae);
        _colonia.Tick();
        Assert.Null(perto.Esporos);
    }

    [Fact]
    public void Um_Gelmo_no_soco_vence_a_Matriz_e_sai_ferido()
    {
        var mae = Criar();
        mae.ProximaPedrada = 1e9;
        var gelmo = _colonia.CriarGelmo("A", Em(28, 10));
        _colonia.OrdenarAtacar([gelmo], mae);
        Assert.True(Ate(60, () => _colonia.Ocos.Count == 0 || gelmo.Desmaiado));
        saida.WriteLine($"vida {gelmo.Vida:0}");
        Assert.InRange(gelmo.Vida, 35f, 45f);
    }

    [Fact]
    public void Partida_guarda_a_Lasca_no_ar_e_a_mae_das_que_ja_nasceram()
    {
        var mae = Criar();
        Alvo(34, 10);
        Assert.True(Ate(5, () => _colonia.Pedras.Count > 0));
        Colonia.Colonia Abrir() => Partidas.Carregar(Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"], "Teste", null).Gravar(), Base.Tudo, ["base"]).Colonia;
        var aberta = Abrir();
        for (var i = 0; i < 80; i++) aberta.Tick();
        Assert.Contains(aberta.Ocos, o => o.Tipo.Id == Lasca && o.Mae == mae.Id);
        Assert.True(Ate(4, () => Lascas.Count == 1));
        Assert.Equal(Lascas[0].AbreEm, Abrir().Ocos.Single(o => o.Tipo.Id == Lasca).AbreEm);
    }

    [Theory]
    [InlineData("\"pedrada\": { \"dano\": 1, \"alcance\": 5, \"intervalo\": 4, \"cria\": \"base:nada\", \"vivas\": 1 }")]
    [InlineData("\"pedrada\": { \"dano\": 1, \"alcance\": 5, \"intervalo\": 4, \"cria\": \"base:x\", \"vivas\": 1 }")]
    [InlineData("\"poros\": { \"raio\": 3, \"lentidao\": 1, \"fraqueza\": 0 }")]
    public void Catalogo_recusa_cria_e_poros_errados(string campo) => Assert.Throws<FormatException>(() =>
        new Catalogos().CarregarInimigos("base", $$"""[{ "id": "base:x", "nome": "X", "plural": "X", "vida": 1, "golpe": 1, {{campo}} }]"""));
}
