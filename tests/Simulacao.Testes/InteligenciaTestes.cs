using Simulacao.Colonia;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

/// <summary>Como o inimigo escolhe em que bater e por onde ir. Não mede equilíbrio: os Gelmos daqui não revidam.</summary>
public class InteligenciaTestes(ITestOutputHelper saida)
{
    private const int Chao = 8;
    private const string Vulto = "base:vulto", Madeira = "base:porta_madeira", Ferragens = "base:porta_ferragens", Portao = "base:portao_reforcado";
    private readonly Mundo _mundo = new(48, 32, 48);
    private Colonia.Colonia _colonia = null!;

    public static TheoryData<string> Tipos => new(Base.Tudo.Inimigos.Keys);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);
    private static byte Talhada => Base.Blocos.IndiceDe("base:pedra_talhada");
    private static byte Terra => Base.Blocos.IndiceDe("base:terra");

    /// <summary>Um plano de terra com a árvore-mãe no sul, em (23, 38). As obras ficam prontas na hora.</summary>
    private void Criar()
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++) _mundo.PreencherColuna(x, z, 0, Chao, Terra);
        _colonia = new Colonia.Colonia(new Navegacao(_mundo, 0f, []), Base.Tudo) { ConstrucaoInstantanea = true };
        Assert.NotNull(_colonia.CriarPosto("base:coracao", Em(23, 38)));
    }

    private Posto Por(string tipo, int x, int z, bool girado = false)
    {
        var posto = _colonia.CriarPosto(tipo, Em(x, z), girado)!;
        Assert.NotNull(posto);
        _colonia.Tick();
        Assert.True(posto.Pronto);
        return posto;
    }

    private Gelmo Alvo(int x, int z, int y = Chao)
    {
        var gelmo = _colonia.CriarGelmo("Alvo", Em(x, z, y));
        gelmo.SemLutarAte = 1e9;
        return gelmo;
    }

    /// <summary>Uma linha de muro que corta o mapa inteiro, menos nos vãos das portas.</summary>
    private void Muro(int z, byte bloco, params Posto[] portas)
    {
        for (var x = 0; x < 48; x++)
        for (var y = Chao; y < Chao + 3; y++)
            if (!portas.Any(p => p.NoVao(Em(x, z, y)))) _mundo.Definir(x, y, z, bloco);
    }

    private int BlocosEm(int z)
    {
        var total = 0;
        for (var x = 0; x < 48; x++)
        for (var y = Chao; y < Chao + 3; y++) if (_mundo.Obter(x, y, z) != 0) total++;
        return total;
    }

    private bool Ate(double segundos, Func<bool> pronto)
    {
        for (var i = 0; i < segundos * 20 && !pronto() && !_colonia.Acabou; i++) _colonia.Tick();
        return pronto();
    }

    [Theory, MemberData(nameof(Tipos))]
    public void Sem_ninguem_a_vista_vai_direto_a_arvore_mae(string tipo)
    {
        Criar();
        var oco = _colonia.CriarInimigo(tipo, Em(24, 10))!;
        Assert.True(Ate(30, () => oco.Arrancando));
        Assert.InRange(_colonia.Agora, 10, 22);
    }

    [Theory, MemberData(nameof(Tipos))]
    public void Gelmo_a_vista_tira_o_inimigo_do_caminho_e_depois_ele_volta(string tipo)
    {
        Criar();
        var gelmo = Alvo(35, 12);
        var oco = _colonia.CriarInimigo(tipo, Em(24, 10))!;
        Assert.True(Ate(40, () => gelmo.Desmaiado));
        Assert.False(oco.Arrancando);
        // Quem caiu ou se recupera não segura o inimigo ali.
        Assert.True(Ate(40, () => _colonia.Ocos.Any(o => o.Arrancando)));
    }

    [Fact]
    public void Larga_ate_a_arvore_mae_quando_aparece_um_Gelmo()
    {
        Criar();
        var oco = _colonia.CriarInimigo(Vulto, Em(24, 34))!;
        Assert.True(Ate(10, () => oco.Arrancando));
        var gelmo = Alvo(24, 28);
        Assert.True(Ate(10, () => gelmo.Vida < 100f));
        Assert.False(oco.ComCoracao);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Quem_ele_nao_alcanca_ou_nao_ve_nao_o_segura(bool noAlto)
    {
        Criar();
        if (noAlto) for (var y = Chao; y < Chao + 3; y++) _mundo.Definir(30, y, 14, Talhada);
        else
            for (var x = 28; x <= 32; x++)
            for (var z = 12; z <= 16; z++)
            for (var y = Chao; y < Chao + 3; y++) if (x is 28 or 32 || z is 12 or 16) _mundo.Definir(x, y, z, Talhada);
        var gelmo = Alvo(30, 14, noAlto ? Chao + 3 : Chao);
        var oco = _colonia.CriarInimigo(Vulto, Em(24, 10))!;
        Assert.True(Ate(25, () => oco.Arrancando));
        Assert.Equal(100f, gelmo.Vida);
    }

    [Theory, MemberData(nameof(Tipos))]
    public void Destroi_a_sentinela_que_ve_antes_de_seguir(string tipo)
    {
        Criar();
        var sentinela = Por("base:sentinela", 33, 14);
        var oco = _colonia.CriarInimigo(tipo, Em(24, 10))!;
        Assert.True(Ate(60, () => !_colonia.Postos.Contains(sentinela)));
        Assert.False(oco.ComCoracao);
        Assert.True(Ate(40, () => _colonia.Ocos.Any(o => o.Arrancando)));
    }

    [Fact]
    public void Gelmo_mais_perto_vem_antes_da_sentinela_e_a_sentinela_antes_da_estrutura()
    {
        Criar();
        var cama = Por("base:cama", 26, 12);
        var sentinela = Por("base:sentinela", 32, 12);
        var gelmo = Alvo(21, 12);
        _colonia.CriarInimigo(Vulto, Em(24, 10));
        Assert.True(Ate(60, () => gelmo.Desmaiado));
        Assert.Equal((0f, 0f), (sentinela.Dano, cama.Dano));
        Assert.True(Ate(60, () => !_colonia.Postos.Contains(sentinela)));
        Assert.True(Ate(60, () => !_colonia.Postos.Contains(cama)));
    }

    [Theory]
    [InlineData("base:cama", null, true)]
    [InlineData("base:bancada", null, true)]
    [InlineData("base:estrado", "base:cascalho", true)]
    [InlineData("base:estrado", null, false)]
    [InlineData("base:lanterna_ferro", null, false)]
    public void So_ataca_no_caminho_a_estrutura_que_tem_valor(string tipo, string? guarda, bool ataca)
    {
        Criar();
        var posto = Por(tipo, 26, 20);
        if (guarda is not null) _colonia.CriarItem(guarda, Em(26, 20), 10);
        var longe = Por("base:cama", 34, 20);
        var oco = _colonia.CriarInimigo(Vulto, Em(24, 10))!;
        Assert.True(Ate(60, () => oco.Arrancando));
        Assert.Equal(ataca, !_colonia.Postos.Contains(posto));
        Assert.Equal(ataca, posto.Dano > 0f);
        Assert.Equal(0f, longe.Dano);
    }

    [Theory]
    [InlineData(Madeira, Vulto, 24)]
    [InlineData(Ferragens, Vulto, 24)]
    [InlineData(Portao, Vulto, 24)]
    [InlineData(Portao, Vulto, 44)]
    [InlineData(Portao, "base:colosso", 44)]
    [InlineData(Portao, "base:lasca", 4)]
    public void Com_muro_no_caminho_ele_vai_a_porta(string tipo, string inimigo, int x)
    {
        Criar();
        var porta = Por(tipo, x, 26);
        Muro(26, Talhada, porta);
        var antes = BlocosEm(26);
        var oco = _colonia.CriarInimigo(inimigo, Em(24, 10))!;
        Assert.True(Ate(150, () => oco.Arrancando));
        Assert.DoesNotContain(porta, _colonia.Postos);
        Assert.Equal(antes, BlocosEm(26));
    }

    [Theory]
    [InlineData(Portao, 1, true)]
    [InlineData(Ferragens, 1, true)]
    [InlineData(Madeira, 1, false)]
    [InlineData(Portao, 2, false)]
    public void Com_duas_portas_reforcadas_ele_procura_o_muro_de_uma_camada(string tipo, int camadas, bool peloMuro)
    {
        Criar();
        // Dois muros com um corredor no meio; onde há uma camada só, o corredor é cheio até o segundo muro.
        var fora = Por(tipo, 24, 22);
        var dentro = Por(tipo, 24, 26);
        Muro(22, Talhada, fora);
        Muro(26, Talhada, dentro);
        if (camadas == 1)
            // No leste o muro de fora some e uma parede liga os dois: ali só falta uma camada.
            for (var y = Chao; y < Chao + 3; y++)
            {
                for (var x = 34; x < 48; x++) _mundo.Definir(x, y, 22, 0);
                for (var z = 22; z < 26; z++) _mundo.Definir(33, y, z, Talhada);
            }
        var antes = BlocosEm(22) + BlocosEm(26);
        var oco = _colonia.CriarInimigo(Vulto, Em(24, 10))!;
        Assert.True(Ate(240, () => oco.Arrancando));
        Assert.Equal(peloMuro, _colonia.Postos.Contains(fora) && _colonia.Postos.Contains(dentro));
        Assert.Equal(peloMuro, BlocosEm(22) + BlocosEm(26) < antes);
    }

    [Theory, MemberData(nameof(Tipos))]
    public void Preso_num_buraco_ele_cava_a_saida_na_terra(string tipo)
    {
        Criar();
        for (var y = Chao - 4; y < Chao; y++) _mundo.Definir(24, y, 12, 0);
        var oco = _colonia.CriarInimigo(tipo, Em(24, 12, Chao - 4))!;
        Assert.Equal(Chao - 4, oco.Celula.Y);
        Assert.True(Ate(200, () => oco.Arrancando));
        saida.WriteLine($"{tipo}: {_colonia.Agora:0} s");
    }

    [Theory]
    [InlineData("base:pedra")]
    [InlineData("base:terra")]
    public void Barranco_so_e_cavado_se_nao_houver_volta(string bloco)
    {
        Criar();
        Muro(26, Base.Blocos.IndiceDe(bloco));
        for (var y = Chao; y < Chao + 3; y++) _mundo.Definir(47, y, 26, 0);
        var antes = BlocosEm(26);
        var oco = _colonia.CriarInimigo(Vulto, Em(2, 10))!;
        Assert.True(Ate(90, () => oco.Arrancando));
        Assert.Equal(antes, BlocosEm(26));

        Criar();
        Muro(26, Base.Blocos.IndiceDe(bloco));
        antes = BlocosEm(26);
        oco = _colonia.CriarInimigo(Vulto, Em(24, 10))!;
        Assert.True(Ate(200, () => oco.Arrancando));
        Assert.True(BlocosEm(26) < antes);
    }

    [Theory, MemberData(nameof(Tipos))]
    public void Sobe_degraus_de_um_bloco_sem_quebrar_nada(string tipo)
    {
        Criar();
        for (var x = 0; x < 48; x++)
        for (var z = 20; z < 24; z++)
        for (var y = Chao; y <= Chao + Math.Min(z - 20, 23 - z); y++) _mundo.Definir(x, y, z, Talhada);
        int Blocos() => BlocosEm(20) + BlocosEm(21) + BlocosEm(22) + BlocosEm(23);
        var antes = Blocos();
        var oco = _colonia.CriarInimigo(tipo, Em(24, 10))!;
        Assert.True(Ate(40, () => oco.Arrancando));
        Assert.Equal(antes, Blocos());
    }

    [Fact]
    public void Muro_erguido_na_frente_o_faz_recalcular_em_vez_de_bater()
    {
        Criar();
        var oco = _colonia.CriarInimigo(Vulto, Em(24, 10))!;
        Assert.True(Ate(10, () => oco.Celula.Z == 18));
        Muro(26, Talhada);
        for (var y = Chao; y < Chao + 3; y++) _mundo.Definir(30, y, 26, 0);
        var antes = BlocosEm(26);
        Assert.True(Ate(40, () => oco.Arrancando));
        Assert.Equal(antes, BlocosEm(26));
    }

    [Fact]
    public void Quando_um_abre_a_porta_o_outro_desiste_do_que_ia_derrubar()
    {
        Criar();
        var (a, b) = (Por(Ferragens, 14, 26), Por(Ferragens, 34, 26));
        Muro(26, Talhada, a, b);
        a.Dano = 200f;
        var primeiro = _colonia.CriarInimigo(Vulto, Em(14, 18))!;
        var segundo = _colonia.CriarInimigo(Vulto, Em(34, 18))!;
        Assert.True(Ate(120, () => primeiro.Arrancando || segundo.Arrancando || primeiro.ComCoracao || segundo.ComCoracao));
        Assert.DoesNotContain(a, _colonia.Postos);
        Assert.Contains(b, _colonia.Postos);
    }
}
