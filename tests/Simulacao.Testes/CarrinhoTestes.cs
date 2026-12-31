using Simulacao.Colonia;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class CarrinhoTestes
{
    private const int Chao = 8;
    private const string Ferro = "base:trilho_ferro", Cascalho = "base:cascalho", MinerioFerro = "base:minerio_ferro", MinerioCobre = "base:minerio_cobre";
    private readonly Mundo _mundo = new(64, 32, 48);

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private Colonia.Colonia Criar(Func<int, int, int>? altura = null, int gelmos = 2)
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 64; x++) _mundo.PreencherColuna(x, z, 0, altura?.Invoke(x, z) ?? Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0f, []), Base.Tudo, []);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(5 + i, 5));
        colonia.ConstrucaoInstantanea = true;
        return colonia;
    }

    /// <summary>Carga em x 10 a 13, descarga onde for pedido, e trilho na linha de baixo delas.</summary>
    private static Posto Ligar(Colonia.Colonia colonia, Celula descarga, Celula de, Celula ate)
    {
        var carga = colonia.CriarPosto("base:estacao_carga", Em(10, 10))!;
        Assert.NotNull(colonia.CriarPosto("base:estacao_descarga", descarga));
        var plano = colonia.PlanejarTrilho(de, ate);
        Assert.Equal(ProblemaDeTrilho.Nenhum, plano.Problema);
        colonia.PedirTrilho(Ferro, plano);
        Passar(colonia, 1);
        return carga;
    }

    private static void Passar(Colonia.Colonia colonia, float segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static int Ate(Colonia.Colonia colonia, Func<bool> quando, int segundos = 180)
    {
        for (var i = 0; i < segundos * 20; i++)
        {
            if (quando()) return i;
            colonia.Tick();
        }
        Assert.Fail("não aconteceu: " + string.Join("; ", colonia.Tarefas.Select(t => $"{t.Tipo} {t.Estado} {t.Motivo}")) + " / " + string.Join("; ", colonia.Postos.Where(p => p.Carrinho is not null).Select(p => $"{p.Carrinho!.Etapa} {p.Carrinho.Motivo} {p.Carrinho.Total} {p.Carrinho.Andado}")));
        return 0;
    }

    private static int Total(Colonia.Colonia colonia, string tipo) =>
        colonia.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade) + colonia.Postos.Sum(p => p.Carrinho?.Carga.GetValueOrDefault(tipo) ?? 0);

    [Fact]
    public void Leva_a_carga_por_curva_e_subida_e_volta_vazio()
    {
        var colonia = Criar((x, _) => x >= 24 ? Chao + 1 : Chao);
        var carga = Ligar(colonia, Em(45, 16, Chao + 1), Em(9, 12), Em(44, 22, Chao + 1));
        colonia.CriarItem(Cascalho, Em(11, 5), 60);
        colonia.CriarItem(MinerioFerro, Em(13, 5), 30);
        Ate(colonia, () => carga.Carrinho is { Etapa: EtapaDoCarrinho.Indo });
        Assert.Equal((60, 30), (carga.Carrinho!.Carga[Cascalho], carga.Carrinho.Carga[MinerioFerro]));
        var antes = carga.Carrinho.Ponto(carga.Carrinho.Andado);
        Ate(colonia, () =>
        {
            Assert.Equal((60, 30), (Total(colonia, Cascalho), Total(colonia, MinerioFerro)));
            var agora = carga.Carrinho.Ponto(carga.Carrinho.Andado);
            // Anda sem saltos, também na curva e na rampa, com o Gelmo sempre atrás.
            Assert.InRange((agora - antes).Length(), 0f, 0.16f);
            if (carga.Carrinho.Andado > 0f && colonia.Gelmos.Any(g => g.Tarefa?.Tipo == TipoTarefa.Empurrar && g.Trabalhando))
                Assert.InRange((colonia.Gelmos.First(g => g.Tarefa?.Tipo == TipoTarefa.Empurrar).Posicao - agora).Length(), 0.7f, 1.6f);
            antes = agora;
            return carga.Carrinho.Etapa == EtapaDoCarrinho.Descarregando;
        });
        Ate(colonia, () => carga.Carrinho.Etapa == EtapaDoCarrinho.Voltando);
        Assert.Empty(carga.Carrinho.Carga);
        Assert.Equal((60, 30), (Total(colonia, Cascalho), Total(colonia, MinerioFerro)));
        Assert.All(colonia.Itens, i => Assert.True(i.Celula.X >= 40));
        Ate(colonia, () => carga.Carrinho.Etapa == EtapaDoCarrinho.Carregando);
        Assert.Equal(0f, carga.Carrinho.Andado);
    }

    [Fact]
    public void Descarrega_no_armazem_ao_lado_e_espera_quando_tudo_enche()
    {
        var colonia = Criar();
        var carga = Ligar(colonia, Em(24, 10), Em(10, 12), Em(27, 12));
        var armazem = colonia.CriarPosto("base:armazem", Em(24, 6))!;
        Passar(colonia, 1);
        for (var i = 0; i < 4; i++) colonia.CriarItem(MinerioFerro, Em(10 + i, 15), 100);
        Ate(colonia, () => carga.Carrinho is { Motivo: Motivo.ArmazemCheio }, 400);
        Assert.Equal(400, Total(colonia, MinerioFerro));
        Assert.Equal(100, colonia.Itens.Where(i => i.Tipo == MinerioFerro && armazem.Ocupa(i.Celula)).Sum(i => i.Quantidade));
        Assert.True(carga.Carrinho.Total > 0);
        // Abriu espaço: continua sozinho.
        colonia.CriarPosto("base:armazem", Em(28, 14));
        colonia.CriarPosto("base:armazem", Em(29, 8));
        Ate(colonia, () => carga.Carrinho.Etapa == EtapaDoCarrinho.Voltando);
    }

    [Fact]
    public void Diz_o_que_falta()
    {
        var colonia = Criar();
        var carga = colonia.CriarPosto("base:estacao_carga", Em(10, 10))!;
        Passar(colonia, 1);
        Assert.Equal(Motivo.SemTrilho, carga.Carrinho!.Motivo);
        colonia.PedirTrilho(Ferro, colonia.PlanejarTrilho(Em(10, 12), Em(20, 12)));
        Passar(colonia, 2);
        Assert.Equal(Motivo.SemDescarga, carga.Carrinho.Motivo);
        colonia.CriarPosto("base:estacao_descarga", Em(18, 10));
        Passar(colonia, 2);
        // Para perto do meio da estação.
        Assert.Equal((Motivo.Nenhum, Em(12, 12)), (carga.Carrinho.Motivo, carga.Carrinho.Celula));
        // A segunda estação de carga na mesma linha espera a vez.
        var outra = colonia.CriarPosto("base:estacao_carga", Em(14, 13))!;
        Passar(colonia, 2);
        Assert.Equal(Motivo.TrilhoOcupado, outra.Carrinho!.Motivo);
    }

    [Fact]
    public void Trilho_tirado_no_caminho_derruba_a_carga_sem_perder_nada()
    {
        var colonia = Criar();
        var carga = Ligar(colonia, Em(40, 10), Em(10, 12), Em(43, 12));
        colonia.CriarItem(MinerioCobre, Em(11, 5), 50);
        Ate(colonia, () => carga.Carrinho is { Andado: > 8f });
        // Longe dele: para e diz por quê.
        colonia.RemoverTrilho(Em(35, 12));
        Passar(colonia, 3);
        Assert.Equal(Motivo.SemDescarga, carga.Carrinho!.Motivo);
        Assert.Equal(50, carga.Carrinho.Total);
        Assert.DoesNotContain(colonia.Gelmos, g => g.Tarefa?.Tipo == TipoTarefa.Empurrar);
        colonia.RemoverTrilho(carga.Carrinho.Celula);
        Passar(colonia, 1);
        Assert.Equal((0, 50), (carga.Carrinho.Total, Total(colonia, MinerioCobre)));
        // Desmontar a estação também devolve a carga.
        colonia.RemoverPosto(carga);
        Assert.Equal(50, Total(colonia, MinerioCobre));
    }

    [Fact]
    public void Ordem_do_jogador_tira_quem_empurra_e_outro_continua_dali()
    {
        var colonia = Criar();
        var carga = Ligar(colonia, Em(40, 10), Em(10, 12), Em(43, 12));
        colonia.CriarItem(MinerioCobre, Em(11, 5), 50);
        Ate(colonia, () => carga.Carrinho is { Andado: > 8f });
        var quem = colonia.Gelmos.Single(g => g.Tarefa?.Tipo == TipoTarefa.Empurrar);
        colonia.OrdenarIr([quem], Em(5, 40));
        var onde = carga.Carrinho!.Andado;
        Passar(colonia, 1);
        Assert.Equal(onde, carga.Carrinho.Andado);
        Ate(colonia, () => carga.Carrinho.Andado > onde + 1f, 60);
        Ate(colonia, () => carga.Carrinho.Etapa == EtapaDoCarrinho.Voltando);
    }

    [Fact]
    public void Salvo_no_meio_do_caminho_continua_a_viagem()
    {
        var colonia = Criar();
        var carga = Ligar(colonia, Em(40, 10), Em(10, 12), Em(43, 12));
        colonia.CriarItem(MinerioCobre, Em(11, 5), 50);
        Ate(colonia, () => carga.Carrinho is { Andado: > 8.3f });
        var bytes = Partidas.Capturar(colonia, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), ["base"], "Teste").Gravar();
        var carregada = Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia;
        var carrinho = carregada.Postos.Single(p => p.Carrinho is not null).Carrinho!;
        Assert.Equal((carga.Carrinho!.Andado, 50), (carrinho.Andado, carrinho.Carga[MinerioCobre]));
        Ate(carregada, () => carrinho.Etapa == EtapaDoCarrinho.Voltando);
        Assert.Equal(50, Total(carregada, MinerioCobre));
    }
}
