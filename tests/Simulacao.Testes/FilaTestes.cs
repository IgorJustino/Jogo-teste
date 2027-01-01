using Simulacao.Colonia;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>A fila das bancadas: peça por peça, conjuntos inteiros e o Repetir.</summary>
public class FilaTestes
{
    private const int Chao = 8;
    private const string Corda = "base:corda", Tecido = "base:tecido", Fibra = "base:fibra";

    private readonly Colonia.Colonia _colonia = Criar();

    private static Celula Em(int x, int z) => new(x, Chao, z);

    private static Colonia.Colonia Criar()
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo, 0, []), Base.Tudo) { ConstrucaoInstantanea = true };
        for (var i = 0; i < 3; i++) colonia.CriarGelmo("G" + i, Em(5 + i, 5));
        return colonia;
    }

    private Posto Pronto(string tipo)
    {
        var posto = _colonia.CriarPosto(tipo, Em(14, 14))!;
        for (var i = 0; i < 3; i++) _colonia.Tick();
        Assert.True(posto.Pronto);
        return posto;
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private int Total(string item) => _colonia.Itens.Where(i => i.Tipo == item).Sum(i => i.Quantidade);

    private static int Receita(Posto posto, string sai) => Enumerable.Range(0, posto.Tipo.Opcoes.Count).First(i => posto.Tipo.Opcoes[i].Sai == sai);

    private void Fibras() { for (var i = 0; i < 6; i++) _colonia.CriarItem(Fibra, Em(5 + i * 2, 20), 20); }

    [Fact]
    public void Faz_as_cordas_e_depois_os_tecidos_e_para()
    {
        var bancada = Pronto("base:bancada");
        for (var i = 0; i < 3; i++) _colonia.Pedir(bancada, Receita(bancada, Corda));
        for (var i = 0; i < 3; i++) _colonia.Pedir(bancada, Receita(bancada, Tecido));
        Assert.Equal([3, 3], bancada.Encomendas.Select(p => p.Restante));
        Fibras();
        Fibras();
        Passar(_colonia, 400);
        Assert.Equal((3, 3), (Total(Corda), Total(Tecido)));
        Assert.Empty(bancada.Encomendas);
        Assert.True(bancada.PorFila);
    }

    [Fact]
    public void Sem_pedido_a_bancada_produz_sem_parar_como_antes()
    {
        var bancada = Pronto("base:bancada");
        Fibras();
        Passar(_colonia, 200);
        Assert.False(bancada.PorFila);
        Assert.True(Total(Corda) > 1);
    }

    [Fact]
    public void Repetir_devolve_a_peca_pronta_ao_fim_da_fila_e_continua_depois_de_salvar()
    {
        var bancada = Pronto("base:bancada");
        _colonia.Pedir(bancada, Receita(bancada, Corda));
        _colonia.Pedir(bancada, Receita(bancada, Tecido));
        _colonia.DefinirRepetir(bancada, true);
        Fibras();
        Fibras();
        Passar(_colonia, 300);
        Assert.True(Total(Corda) >= 2 && Total(Tecido) >= 1);
        Assert.Equal(2, bancada.Encomendas.Sum(p => p.Restante));

        var bytes = Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();
        var aberta = Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia.Postos[0];
        Assert.True(aberta is { Repetir: true, PorFila: true });
        Assert.Equal(bancada.Encomendas.Select(p => (p.Receita, p.Restante)), aberta.Encomendas.Select(p => (p.Receita, p.Restante)));
    }

    [Theory]
    [InlineData("base:armeiro")]
    [InlineData("base:bancada_arco")]
    public void Conjunto_entra_na_fila_peca_por_peca_e_volta_da_partida_salva(string tipo)
    {
        var posto = Pronto(tipo);
        Assert.NotEmpty(posto.Tipo.Conjuntos!);
        foreach (var conjunto in posto.Tipo.Conjuntos!) _colonia.EncomendarConjunto(posto, conjunto);
        _colonia.EncomendarConjunto(posto, posto.Tipo.Conjuntos[0]);

        var esperado = posto.Tipo.Conjuntos.Append(posto.Tipo.Conjuntos[0]).SelectMany(c => c.Pecas);
        Assert.Equal(esperado, posto.Encomendas.Select(p => posto.Tipo.Opcoes[p.Receita].Sai!));
        Assert.Equal(posto.Tipo.Conjuntos.Length + 1, posto.Encomendas.Select(p => p.Lote).Distinct().Count());

        var bytes = Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();
        var aberta = Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia.Postos[0];
        Assert.Equal(posto.Encomendas.Select(p => (p.Receita, p.Conjunto, p.Lote)), aberta.Encomendas.Select(p => (p.Receita, p.Conjunto, p.Lote)));
    }

    [Fact]
    public void O_conjunto_do_arqueiro_sai_inteiro_da_bancada_de_arco()
    {
        var bancada = Pronto("base:bancada_arco");
        Assert.Equal(["base:arco", "base:flecha_pedra", "base:capacete_chapeu", "base:armadura_gibao"], bancada.Tipo.Conjuntos![0].Pecas);
        _colonia.EncomendarConjunto(bancada, bancada.Tipo.Conjuntos[0]);
        var x = 4;
        foreach (var (item, quantos) in (( string, int)[])[("base:lenha", 1), (Corda, 2), ("base:tabua", 1), ("base:cascalho", 5), ("base:barra_ferro", 2), (Tecido, 5)])
            _colonia.CriarItem(item, Em(x += 2, 20), quantos);
        _colonia.CriarPosto("base:deposito", Em(8, 10));
        _colonia.CriarPosto("base:deposito", Em(20, 10));
        _colonia.CriarPosto("base:deposito", Em(20, 20));
        _colonia.CriarPosto("base:deposito", Em(24, 14));
        Passar(_colonia, 300);
        Assert.Empty(bancada.Encomendas);
        Assert.Equal((1, 20, 1, 1), (Total("base:arco"), Total("base:flecha_pedra"), Total("base:capacete_chapeu"), Total("base:armadura_gibao")));
    }

    [Fact]
    public void Tirar_uma_peca_de_um_pedido_com_varias_nao_solta_o_material()
    {
        var bancada = Pronto("base:bancada");
        for (var i = 0; i < 3; i++) _colonia.Pedir(bancada, Receita(bancada, Corda));
        _colonia.TirarPeca(bancada, bancada.Encomendas[0]);
        Assert.Equal(2, bancada.Encomendas[0].Restante);
        _colonia.LimparFila(bancada);
        Assert.Empty(bancada.Encomendas);
        Fibras();
        Passar(_colonia, 100);
        Assert.Equal(0, Total(Corda));
    }
}
