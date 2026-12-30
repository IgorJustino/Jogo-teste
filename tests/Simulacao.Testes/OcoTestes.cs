using System.Diagnostics;
using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

public class OcoTestes(ITestOutputHelper saida)
{
    private const int Chao = 8;

    private readonly Mundo _mundo = new(48, 32, 48);
    private Posto _coracao = null!;

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);
    private static byte Talhada => Base.Blocos.IndiceDe("base:pedra_talhada");

    /// <summary>Plano de terra com o Coração no meio, de (23, 23) a (25, 25).</summary>
    private Colonia.Colonia Criar(int gelmos, float nivelAgua = 0f, int fosso = 0)
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++)
        {
            var longe = Math.Max(Math.Abs(x - 24), Math.Abs(z - 24));
            _mundo.PreencherColuna(x, z, 0, fosso > 0 && longe >= fosso && longe < fosso + 3 ? Chao - 5 : Chao, Base.Blocos.IndiceDe("base:terra"));
        }
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, nivelAgua, []), Base.Tudo);
        _coracao = colonia.CriarPosto("base:coracao", Em(23, 23))!;
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(20 + i * 2, 28));
        return colonia;
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static double Ate(Colonia.Colonia colonia, double limite, Func<bool> condicao)
    {
        var inicio = colonia.Agora;
        while (!condicao() && colonia.Agora - inicio < limite && !colonia.Acabou) colonia.Tick();
        return colonia.Agora - inicio;
    }

    /// <summary>Muro de 3 de altura em volta do Coração, com um vão de porta ao norte.</summary>
    private void Murar(int largura)
    {
        for (var i = 20; i <= 28; i++)
        for (var y = Chao; y < Chao + 3; y++)
        {
            if (i < 24 || i >= 24 + largura) _mundo.Definir(i, y, 20, Talhada);
            _mundo.Definir(i, y, 28, Talhada);
            _mundo.Definir(20, y, i, Talhada);
            _mundo.Definir(28, y, i, Talhada);
        }
    }

    [Fact]
    public void Sem_defesa_ele_leva_o_coracao_e_a_partida_acaba()
    {
        var colonia = Criar(0);
        var oco = colonia.ChamarOco()!;
        Assert.Equal(0, oco.Celula.Z);
        Ate(colonia, 60, () => oco.ComCoracao);
        Assert.True(_coracao.SemCristal);
        Assert.False(colonia.Acabou);
        var maior = 0f;
        while (!colonia.Acabou && colonia.Agora < 120)
        {
            colonia.Tick();
            maior = Math.Max(maior, (oco.Posicao - oco.PosicaoAnterior).Length());
        }
        Assert.True(colonia.Acabou);
        Assert.True(maior < 0.11f);
        var fim = colonia.Agora;
        Passar(colonia, 1);
        Assert.Equal(fim, colonia.Agora);
    }

    [Fact]
    public void Tres_gelmos_largam_o_trabalho_vencem_e_voltam_a_ele()
    {
        var colonia = Criar(3);
        var obras = Enumerable.Range(0, 12).Select(i => colonia.PedirCavar(Em(16 + i, 32, Chao - 1))!).ToList();
        var oco = colonia.ChamarOco()!;
        Ate(colonia, 90, () => colonia.Ocos.Count == 0);
        Assert.Empty(colonia.Ocos);
        Assert.False(_coracao.SemCristal);
        Passar(colonia, 90);
        Assert.All(colonia.Gelmos, g => Assert.Null(g.Inimigo));
        Assert.All(obras, o => Assert.Equal(EstadoTarefa.Concluida, o.Estado));
        Assert.Empty(colonia.Reservas.Donos);
    }

    [Fact]
    public void Sozinho_o_gelmo_desmaia_e_depois_se_recupera_na_cama()
    {
        var colonia = Criar(1);
        var gelmo = colonia.Gelmos[0];
        var cama = colonia.CriarPosto("base:cama", Em(30, 34))!;
        colonia.CriarItem("base:tabua", Em(32, 36), 8);
        colonia.CriarItem("base:fibra", Em(33, 36), 15);
        Ate(colonia, 60, () => cama.Pronto);
        colonia.OrdenarAtacar([gelmo], colonia.ChamarOco()!);
        Ate(colonia, 90, () => gelmo.Desmaiado);
        Assert.True(gelmo.Desmaiado);
        Assert.True(gelmo.Deitado);
        // Desmaiado, a ordem espera com o motivo à vista.
        colonia.OrdenarIr([gelmo], Em(35, 35));
        Assert.Equal(Motivo.Desmaiado, gelmo.Motivo);
        colonia.CancelarOrdens(gelmo);
        for (var i = 0; i < 5; i++) colonia.CriarGelmo("R" + i, Em(20 + i, 18));

        Ate(colonia, 40, () => gelmo.Tarefa?.Tipo == TipoTarefa.Descansar && gelmo.Deitado);
        Assert.Equal(cama.Canto, gelmo.Celula);
        Ate(colonia, 60, () => !gelmo.Ferido);
        Assert.Equal(100f, gelmo.Vida);
    }

    [Fact]
    public void Sem_cama_descansa_no_chao_e_volta_a_trabalhar()
    {
        var colonia = Criar(1);
        var gelmo = colonia.Gelmos[0];
        colonia.ChamarOco();
        Ate(colonia, 90, () => gelmo.Desmaiado);
        // Derruba o ladrão com reforço, para a partida continuar.
        for (var i = 0; i < 5; i++) colonia.CriarGelmo("R" + i, Em(20 + i, 18));
        Ate(colonia, 90, () => colonia.Ocos.Count == 0);
        Passar(colonia, 100);
        Assert.False(gelmo.Ferido);
        Assert.False(colonia.Acabou);
    }

    [Fact]
    public void Derrotado_na_fuga_larga_o_cristal_e_os_gelmos_o_devolvem()
    {
        var colonia = Criar(0);
        var oco = colonia.ChamarOco()!;
        Ate(colonia, 60, () => oco.ComCoracao);
        Passar(colonia, 5);
        var lascas = colonia.Itens.Sum(i => i.Quantidade);
        for (var i = 0; i < 4; i++) colonia.CriarGelmo("G" + i, Em(20 + i * 2, 12));
        Ate(colonia, 40, () => colonia.Ocos.Count == 0);
        Assert.False(colonia.Acabou);
        Assert.Single(colonia.Itens, i => i.Tipo == Colonia.Colonia.CristalDoCoracao);
        Ate(colonia, 40, () => !_coracao.SemCristal);
        Assert.False(_coracao.SemCristal);
        Assert.DoesNotContain(colonia.Itens, i => i.Tipo == Colonia.Colonia.CristalDoCoracao);
        // De volta ao lugar, solta lascas de novo.
        Passar(colonia, 730);
        Assert.True(colonia.Itens.Sum(i => i.Quantidade) > lascas);
        Assert.Empty(colonia.Tarefas);
    }

    [Theory]
    [InlineData("base:porta_madeira", 1, 9, 16)]
    [InlineData("base:porta_ferragens", 1, 22, 32)]
    [InlineData("base:portao_reforcado", 2, 55, 72)]
    public void Cada_porta_segura_por_um_tempo_e_cai(string tipo, int largura, double de, double ate)
    {
        var colonia = Criar(1);
        Murar(largura);
        var porta = colonia.CriarPosto(tipo, Em(24, 19))!;
        foreach (var (item, quantos) in porta.Tipo.Custo!) colonia.CriarItem(item, Em(18, 16), quantos);
        Ate(colonia, 120, () => porta.Pronto);
        Assert.True(porta.Pronto);
        colonia.OrdenarIr([colonia.Gelmos[0]], Em(45, 45));
        Passar(colonia, 30);
        // Uma ordem que não termina o mantém longe da briga.
        var oco = colonia.ChamarOco()!;
        Ate(colonia, 60, () => porta.Dano > 0f);
        var golpe = Ate(colonia, 120, () => !colonia.Postos.Contains(porta));
        saida.WriteLine($"{tipo}: {golpe:0} s; muro em pé: {_mundo.Obter(20, Chao, 24) != CatalogoBlocos.Ar}");
        Assert.InRange(golpe, de, ate);
        // Metade do material sobra.
        Assert.Equal(porta.Tipo.Custo!.Values.Sum(q => q / 2), colonia.Itens.Where(i => i.Tipo != "base:lasca_coracao").Sum(i => i.Quantidade));
        Ate(colonia, 60, () => oco.ComCoracao);
        Assert.True(oco.ComCoracao);
    }

    [Fact]
    public void Murado_por_completo_ele_abre_um_buraco()
    {
        var colonia = Criar(0);
        Murar(0);
        var oco = colonia.ChamarOco()!;
        var tempo = Ate(colonia, 240, () => oco.ComCoracao);
        saida.WriteLine($"muro: {tempo:0} s até o Coração");
        Assert.True(oco.ComCoracao);
        Assert.InRange(tempo, 60, 180);
    }

    [Fact]
    public void Fosso_de_agua_o_detem_e_a_ponte_o_deixa_passar()
    {
        var colonia = Criar(1, Chao - 1.3f, 8);
        var oco = colonia.ChamarOco()!;
        Ate(colonia, 40, () => oco.SemCaminho);
        Assert.True(oco.SemCaminho);
        Assert.Contains(oco, colonia.Ocos);
        Ate(colonia, 90, () => colonia.Ocos.Count == 0);
        Assert.Empty(colonia.Ocos);
        Assert.False(_coracao.SemCristal);

        // Um caminho de pedra sobre a água, e o próximo passa.
        for (var z = 14; z < 17; z++)
        for (var y = Chao - 5; y < Chao; y++) _mundo.Definir(24, y, z, Talhada);
        for (var z = 32; z < 35; z++)
        for (var y = Chao - 5; y < Chao; y++) _mundo.Definir(24, y, z, Talhada);
        colonia.OrdenarIr(colonia.Gelmos, Em(17, 24));
        var outro = colonia.ChamarOco()!;
        Ate(colonia, 90, () => outro.ComCoracao || colonia.Gelmos[0].Desmaiado);
        Assert.True(outro.ComCoracao || colonia.Gelmos[0].Desmaiado);
    }

    [Fact]
    public void Ordem_direta_tira_da_luta_e_atacar_vale_de_longe()
    {
        var colonia = Criar(2);
        var (a, b) = (colonia.Gelmos[0], colonia.Gelmos[1]);
        var oco = colonia.ChamarOco()!;
        colonia.OrdenarAtacar([a], oco);
        Assert.Same(oco, a.Inimigo);
        Assert.Null(b.Inimigo);
        Ate(colonia, 40, () => oco.Vida < Oco.VidaComum);
        Assert.True(oco.Celula.Z < 20);
        colonia.OrdenarIr([a], Em(44, 44));
        Assert.Null(a.Inimigo);
        Passar(colonia, 3);
        Assert.Equal(TipoTarefa.Ir, a.Tarefa?.Tipo);
    }

    [Fact]
    public void Porta_trancada_separa_e_ninguem_fica_preso_tentando()
    {
        var colonia = Criar(0);
        Murar(1);
        for (var i = 0; i < 2; i++) colonia.CriarGelmo("G" + i, Em(21 + i, 22));
        var porta = colonia.CriarPosto("base:portao_reforcado", Em(24, 19));
        Assert.Null(porta);
        porta = colonia.CriarPosto("base:porta_ferragens", Em(24, 19))!;
        foreach (var (item, quantos) in porta.Tipo.Custo!) colonia.CriarItem(item, Em(22, 26), quantos);
        Ate(colonia, 120, () => porta.Pronto);
        colonia.OrdenarIr(colonia.Gelmos, Em(22, 26));
        Passar(colonia, 10);
        colonia.Trancar(porta, true);
        colonia.ChamarOco();
        Ate(colonia, 60, () => porta.Dano > 100f);
        Assert.True(porta.Dano > 100f);
        Ate(colonia, 120, () => colonia.Gelmos.Any(g => g.Vida < 100f));
        Assert.Contains(colonia.Gelmos, g => g.Vida < 100f);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Na_partida_inicial_os_cinco_vencem_o_primeiro(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, semente);
        var colonia = InicioDeJogo.Criar(mapa, Base.Tudo);
        var oco = colonia.ChamarOco()!;
        double pior = 0, chegou = 0;
        var parado = 0;
        var maiorParada = 0;
        while (colonia.Ocos.Count > 0 && !colonia.Acabou && colonia.Agora < 400)
        {
            var antes = Stopwatch.GetTimestamp();
            colonia.Tick();
            pior = Math.Max(pior, Stopwatch.GetElapsedTime(antes).TotalMilliseconds);
            if (chegou == 0 && colonia.Gelmos.Any(g => g.Inimigo is not null)) chegou = colonia.Agora;
            parado = oco.Posicao == oco.PosicaoAnterior && oco.Golpe is null && !oco.Arrancando ? parado + 1 : 0;
            maiorParada = Math.Max(maiorParada, parado);
        }
        var fim = colonia.Agora;
        saida.WriteLine($"RESUMO oco {semente}: luta aos {chegou:0} s, fim aos {fim:0} s; desmaiados {colonia.Gelmos.Count(g => g.Desmaiado)}, vidas [{string.Join(", ", colonia.Gelmos.Select(g => (int)g.Vida))}]; roubou {oco.ComCoracao}; parado no máximo {maiorParada / 20.0:0.0} s; pior tick {pior:0.0} ms");
        Assert.False(colonia.Acabou);
        Assert.Empty(colonia.Ocos);
        Assert.True(maiorParada < 10 * 20);
        Passar(colonia, 120);
        Assert.All(colonia.Gelmos, g => Assert.False(g.Ferido));
        Assert.False(colonia.Postos.Single(p => p.Tipo.Id == Colonia.Colonia.Coracao).SemCristal);
    }
}
