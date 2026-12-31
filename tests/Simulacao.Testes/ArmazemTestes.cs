using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>O armazém único: 2x2, para qualquer item, um tipo por vez.</summary>
public class ArmazemTestes
{
    private const int Chao = 8;
    private const string Deposito = "base:deposito", Tora = "base:lenha", Tabua = "base:tabua", Cascalho = "base:cascalho", Pedra = "base:bloco_pedra";

    private readonly Colonia.Colonia _colonia = Criar();

    private static Celula Em(int x, int z, int y = Chao) => new(x, y, z);

    private static Colonia.Colonia Criar(int gelmos = 3)
    {
        var mundo = new Mundo(32, 32, 32);
        for (var z = 0; z < 32; z++)
        for (var x = 0; x < 32; x++)
            mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo, 0, []), Base.Tudo) { ConstrucaoInstantanea = true };
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("G" + i, Em(10 + i, 5));
        return colonia;
    }

    private void Passar(double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) _colonia.Tick();
    }

    private Posto Armazem(int x, int z) => _colonia.CriarPosto(Deposito, Em(x, z))!;

    [Fact]
    public void E_um_lugar_so_de_2x2_e_o_unico_que_se_constroi()
    {
        var tipo = Base.Tudo.Postos[Deposito];
        Assert.Equal((2, 2), (tipo.Largura, tipo.Profundidade));
        Assert.Equal([Deposito], Base.Tudo.Postos.Values.Where(p => p is { Guarda: true, Carrinho: 0, Descarga: false, Antigo: false }).Select(p => p.Id));
        Armazem(14, 14);
        Assert.Single(_colonia.Postos);
    }

    [Theory]
    [InlineData(Tora, 9)]
    [InlineData(Tabua, 64)]
    [InlineData(Pedra, 4)]
    [InlineData("base:minerio_ferro", 100)]
    [InlineData("base:barra_ferro", 32)]
    [InlineData("base:maca", 32)]
    [InlineData("base:flecha_pedra", 100)]
    [InlineData("base:espada", 4)]
    public void Enche_com_o_que_chegar_e_nao_passa_do_limite(string item, int cabe)
    {
        var armazem = Armazem(14, 14);
        var pilha = Base.Tudo.Itens[item].Pilha;
        var falta = cabe + 1;
        for (var x = 4; falta > 0; x++)
        {
            _colonia.CriarItem(item, Em(x % 24 + 2, 20 + x / 24 * 2), Math.Min(falta, pilha));
            falta -= pilha;
        }
        Passar(150);
        Assert.Equal((item, cabe), (_colonia.ItemEm(armazem.Canto)!.Tipo, _colonia.ItemEm(armazem.Canto)!.Quantidade));
        Assert.Equal(cabe + 1, _colonia.Itens.Sum(i => i.Quantidade));
    }

    [Fact]
    public void Um_tipo_por_vez_e_vazio_ele_troca()
    {
        var (a, b) = (Armazem(14, 14), Armazem(20, 14));
        _colonia.CriarItem(Tora, Em(6, 12), 4);
        _colonia.CriarItem("base:fibra", Em(6, 14), 40);
        Passar(60);
        Assert.Equal([Tora, "base:fibra"], new[] { a, b }.Select(p => _colonia.ItemEm(p.Canto)!.Tipo).OrderByDescending(t => t));

        // As toras vão embora na serraria; o armazém fica livre para outra coisa.
        var dasToras = _colonia.ItemEm(a.Canto)!.Tipo == Tora ? a : b;
        _colonia.CriarPosto("base:serraria", Em(14, 20));
        Passar(90);
        Assert.NotEqual(Tora, _colonia.ItemEm(dasToras.Canto)?.Tipo);
    }

    [Fact]
    public void Cheio_de_cascalho_vira_pedra_e_a_partida_salva_continua_igual()
    {
        var armazem = Armazem(14, 14);
        _colonia.CriarItem(Cascalho, Em(8, 14), 100);
        Passar(60);
        Assert.Equal((Pedra, 4), (_colonia.ItemEm(armazem.Canto)!.Tipo, _colonia.ItemEm(armazem.Canto)!.Quantidade));

        var bytes = Salvamento.Partidas.Capturar(_colonia, DateTimeOffset.UnixEpoch, ["base"]).Gravar();
        var aberta = Salvamento.Partidas.Carregar(bytes, Base.Tudo, ["base"]).Colonia;
        Assert.Equal(4, aberta.ItemEm(armazem.Canto)!.Quantidade);
        aberta.CriarItem(Cascalho, Em(8, 14), 50);
        for (var i = 0; i < 400; i++) aberta.Tick();
        Assert.Equal(Pedra, aberta.ItemEm(armazem.Canto)!.Tipo);
    }

    [Fact]
    public void Lasca_do_coracao_fica_na_arvore()
    {
        Armazem(14, 14);
        _colonia.CriarItem("base:lasca_coracao", Em(8, 14), 1);
        Passar(20);
        Assert.Empty(_colonia.Tarefas);
    }
}
