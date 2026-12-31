using Simulacao.Colonia;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

public class SetorTestes
{
    private const int Chao = 8;

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private static Colonia.Colonia Criar(int gelmos = 1)
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:pedra"));
        var plantas = Enumerable.Range(0, 5).Select(i => new Planta("base:tufo", 6.5f + i, Chao, 4.5f, 0, 1f)).Append(new Planta("base:carvalho", 25.5f, Chao, 25.5f, 0, 1f)).ToArray();
        var colonia = new Colonia.Colonia(new Navegacao(mundo, 0, plantas), Base.Tudo, plantas);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(4 + i, 6));
        return colonia;
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static Colonia.Colonia Reabrir(Colonia.Colonia colonia) =>
        Partidas.Carregar(Partidas.Capturar(colonia, DateTimeOffset.UnixEpoch, ["base"], "Teste", null).Gravar(), Base.Tudo, ["base"]).Colonia;

    [Fact]
    public void Cada_ordem_entra_no_setor_ativo_do_tipo_dela()
    {
        var colonia = Criar(0);
        var fibra = colonia.PedirColeta(Em(6, 4))!;
        var arvore = colonia.PedirColeta(Em(25, 25))!;
        var buraco = colonia.PedirCavar(Em(15, 15, Chao - 1))!;
        var bloco = colonia.PedirConstruir(Em(20, 20))!;
        var bancada = colonia.CriarPosto("base:bancada", Em(12, 20))!;
        Assert.Equal((TipoSetor.Colheita, TipoSetor.Derrubada, TipoSetor.Mineracao, TipoSetor.Obras), (fibra.Setor!.Tipo, arvore.Setor!.Tipo, buraco.Setor!.Tipo, bloco.Setor!.Tipo));
        Assert.Same(bloco.Setor, bancada.Setor);

        var norte = colonia.CriarSetor(TipoSetor.Obras);
        colonia.Renomear(norte, "  Muro norte ");
        Assert.Same(norte, colonia.PedirConstruir(Em(22, 20))!.Setor);
        Assert.Equal("Muro norte", norte.Nome);

        Assert.True(colonia.Mudar(bloco, norte));
        Assert.False(colonia.Mudar(fibra, norte));
        Assert.Equal(2, colonia.ResumirSetores()[norte].Total);
    }

    [Fact]
    public void Prioridade_do_setor_ordena_o_servico_e_a_da_obra_vale_mais()
    {
        var colonia = Criar();
        var fibras = Enumerable.Range(0, 5).Select(i => colonia.PedirColeta(Em(6 + i, 4))!).ToList();
        var arvore = colonia.PedirColeta(Em(25, 25))!;
        colonia.DefinirPrioridade(arvore.Setor!, Prioridade.Alta);
        Passar(colonia, 1);
        Assert.True(arvore.Ativa);

        colonia.DefinirPrioridade(fibras[0].Setor!, Prioridade.Parada);
        colonia.DefinirPrioridade(fibras[4], Prioridade.Normal);
        Passar(colonia, 90);
        Assert.Equal(EstadoTarefa.Concluida, arvore.Estado);
        Assert.Equal(EstadoTarefa.Concluida, fibras[4].Estado);
        Assert.Equal(Motivo.Pausada, fibras[0].Motivo);
        var resumo = colonia.ResumirSetores()[fibras[0].Setor!];
        Assert.Equal((1, 5, Motivo.Pausada), (resumo.Feitos, resumo.Total, resumo.Parado));
    }

    [Fact]
    public void Muito_alta_tira_o_gelmo_do_que_ele_ia_fazer()
    {
        var colonia = Criar();
        var arvore = colonia.PedirColeta(Em(25, 25))!;
        Passar(colonia, 1);
        Assert.True(arvore.Ativa);
        var fibra = colonia.PedirColeta(Em(6, 4))!;
        Passar(colonia, 0.5);
        Assert.True(arvore.Ativa);
        colonia.DefinirPrioridade(fibra.Setor!, Prioridade.MuitoAlta);
        Passar(colonia, 1.1);
        Assert.True(fibra.Ativa);
        Assert.Equal(EstadoTarefa.Livre, arvore.Estado);
        Passar(colonia, 90);
        Assert.Equal((EstadoTarefa.Concluida, EstadoTarefa.Concluida), (fibra.Estado, arvore.Estado));
    }

    [Fact]
    public void Gelmo_do_setor_faz_primeiro_o_dele_e_so_ajuda_se_puder()
    {
        var colonia = Criar();
        var fibra = colonia.PedirColeta(Em(6, 4))!;
        var arvore = colonia.PedirColeta(Em(25, 25))!;
        var setor = arvore.Setor!;
        setor.Ajudam = false;
        Assert.True(colonia.Designar(setor));
        Assert.False(colonia.Designar(setor));
        Assert.Equal(0, colonia.SemSetor);
        Passar(colonia, 1);
        Assert.True(arvore.Ativa);

        colonia.DefinirPrioridade(setor, Prioridade.Parada);
        colonia.Cancelar(arvore);
        arvore = colonia.PedirColeta(Em(25, 25))!;
        Passar(colonia, 5);
        Assert.Equal(EstadoTarefa.Livre, fibra.Estado);
        Assert.Equal(Motivo.SemServicoNoSetor, colonia.Gelmos[0].Motivo);

        setor.Ajudam = true;
        Passar(colonia, 5);
        Assert.NotEqual(EstadoTarefa.Livre, fibra.Estado);
        Assert.True(colonia.Dispensar(setor));
        Assert.Null(colonia.Gelmos[0].Setor);
    }

    [Fact]
    public void Resumo_conta_material_entregue_e_o_que_ficou_pronto()
    {
        var colonia = Criar(2);
        var bancada = colonia.CriarPosto("base:bancada", Em(10, 10))!;
        var setor = bancada.Setor!;
        var custo = bancada.Tipo.Custo!["base:lenha"];
        Assert.Equal((0, custo), colonia.ResumirSetores()[setor].Materiais["base:lenha"]);
        colonia.CriarItem("base:lenha", Em(8, 8), custo);
        for (var i = 0; i < 120 * 20 && !bancada.Pronto; i++) colonia.Tick();
        Assert.True(bancada.Pronto);
        Assert.Null(bancada.Setor);
        var resumo = colonia.ResumirSetores()[setor];
        Assert.Equal(1f, resumo.Andamento);
        Assert.Equal((custo, custo), resumo.Materiais["base:lenha"]);
        Assert.Equal((1, 1), resumo.Servicos["posto:base:bancada"]);
    }

    [Fact]
    public void Desfazer_o_setor_desmarca_o_que_falta_e_solta_os_gelmos()
    {
        var colonia = Criar();
        var bloco = colonia.PedirConstruir(Em(20, 20))!;
        colonia.CriarPosto("base:bancada", Em(12, 20));
        var setor = bloco.Setor!;
        colonia.Designar(setor);
        colonia.DesfazerSetor(setor);
        Assert.Empty(colonia.Setores);
        Assert.Empty(colonia.Postos);
        Assert.Null(colonia.Gelmos[0].Setor);
        Assert.Null(colonia.Ativo(TipoSetor.Obras));
        Passar(colonia, 1);
        Assert.Empty(colonia.Tarefas);
        Assert.Empty(Reabrir(colonia).Setores);
    }

    [Fact]
    public void Setores_nome_do_mundo_e_marcos_voltam_do_salvamento()
    {
        var colonia = Criar(5);
        colonia.BatizarMundo("Serra Alta");
        var bloco = colonia.PedirConstruir(Em(20, 20))!;
        var bancada = colonia.CriarPosto("base:bancada", Em(12, 20))!;
        colonia.DefinirPrioridade(bancada, Prioridade.Alta);
        colonia.DefinirPrioridade(bloco.Setor!, Prioridade.Baixa);
        colonia.Renomear(bloco.Setor!, "Muro norte");
        bloco.Setor!.Ajudam = false;
        colonia.Designar(bloco.Setor);
        var fibra = colonia.PedirColeta(Em(6, 4))!;
        Passar(colonia, 30);
        Assert.Equal(EstadoTarefa.Concluida, fibra.Estado);

        var outra = Reabrir(colonia);
        Assert.Equal("Serra Alta", outra.NomeDoMundo);
        var setor = outra.Ativo(TipoSetor.Obras)!;
        Assert.Equal(("Muro norte", Prioridade.Baixa, false), (setor.Nome, setor.Prioridade, setor.Ajudam));
        Assert.Equal(Prioridade.Alta, outra.Postos[0].Propria);
        var resumos = outra.ResumirSetores();
        Assert.Equal((0, 2, 1), (resumos[setor].Feitos, resumos[setor].Total, resumos[setor].Gelmos));
        Assert.Equal((1, 1), resumos[outra.Ativo(TipoSetor.Colheita)!].Servicos["planta:base:tufo"]);
        var cinco = outra.Marcos[0].Objetivos.Single(o => o.Conta == "gelmos");
        Assert.True(outra.Cumprido(cinco));
        Assert.Equal(0, outra.Estrelas);
        outra.DesfazerSetor(setor);
        Passar(outra, 5);
    }
}
