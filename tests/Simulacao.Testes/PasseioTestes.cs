using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Simulacao.Testes;

/// <summary>O que o Gelmo faz quando não tem o que fazer, e como ele se levanta do chão.</summary>
public class PasseioTestes
{
    private const int Chao = 8;
    private readonly Mundo _mundo = new(48, 32, 48);

    private static Celula Em(int x, int z) => new(x, Chao, z);

    private Colonia.Colonia Criar(bool comArvore = true)
    {
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++) _mundo.PreencherColuna(x, z, 0, Chao, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(_mundo, 0f, []), Base.Tudo, []);
        if (comArvore) colonia.CriarPosto("base:coracao", Em(23, 23));
        return colonia;
    }

    [Fact]
    public void Ocioso_passeia_perto_da_arvore_senta_e_levanta()
    {
        var colonia = Criar();
        var gelmo = colonia.CriarGelmo("A", Em(20, 20));
        int passeios = 0, sentadas = 0, levantou = 0;
        var (andava, sentava) = (false, false);
        for (var i = 0; i < 20 * 60 * 3; i++)
        {
            colonia.Tick();
            if (gelmo.Passeando && !andava) passeios++;
            if (gelmo.Sentado && !sentava) sentadas++;
            if (!gelmo.Sentado && sentava) levantou++;
            (andava, sentava) = (gelmo.Passeando, gelmo.Sentado);
            Assert.False(gelmo.TemObjetivo);
            // Sentado ou se levantando, não sai do lugar.
            if (gelmo.Levantada < 1f) Assert.Equal(gelmo.PosicaoAnterior, gelmo.Posicao);
            Assert.InRange(gelmo.Celula.X, 12, 36);
            Assert.InRange(gelmo.Celula.Z, 12, 36);
        }
        Assert.True(passeios >= 5 && sentadas >= 2 && levantou >= 1, $"{passeios} passeios, {sentadas} sentadas, {levantou} levantadas");
    }

    [Fact]
    public void Sem_arvore_fica_onde_esta()
    {
        var colonia = Criar(false);
        var gelmo = colonia.CriarGelmo("A", Em(20, 20));
        for (var i = 0; i < 20 * 30; i++) colonia.Tick();
        Assert.Equal(Em(20, 20), gelmo.Celula);
    }

    [Fact]
    public void Sentado_levanta_antes_de_cumprir_a_ordem()
    {
        var colonia = Criar();
        var gelmo = colonia.CriarGelmo("A", Em(20, 20));
        for (var i = 0; i < 20 * 180 && !(gelmo.Sentado && gelmo.Levantada <= 0.5f); i++) colonia.Tick();
        Assert.True(gelmo.Sentado);
        var lugar = gelmo.Posicao;
        colonia.OrdenarIr([gelmo], Em(40, 40));
        for (var i = 0; i < 10; i++) colonia.Tick();
        Assert.InRange(gelmo.Levantada, 0.6f, 0.99f);
        Assert.Equal(lugar, gelmo.Posicao);
        for (var i = 0; i < 20; i++) colonia.Tick();
        Assert.True(gelmo.TemObjetivo);
        for (var i = 0; i < 20 * 25 && gelmo.Tarefa is not null; i++) colonia.Tick();
        Assert.Equal(Em(40, 40), gelmo.Celula);
        // Quem foi mandado a um lugar fica um pouco nele antes de voltar a passear.
        for (var i = 0; i < 20 * 15; i++) colonia.Tick();
        Assert.Equal(Em(40, 40), gelmo.Celula);
    }

    [Fact]
    public void Arremessado_fica_deitado_e_se_levanta_ate_a_tontura_passar()
    {
        var colonia = Criar(false);
        var gelmo = colonia.CriarGelmo("A", Em(26, 24));
        colonia.CriarInimigo("base:colosso", Em(24, 24));
        for (var i = 0; i < 20 * 20 && !gelmo.Voando; i++) colonia.Tick();
        for (var i = 0; i < 40 && gelmo.Voando; i++) colonia.Tick();
        Assert.True(gelmo.Tonto);
        Assert.Equal(0f, gelmo.Levantada);
        var antes = 0f;
        while (gelmo.Tonto)
        {
            Assert.True(gelmo.Levantada >= antes);
            antes = gelmo.Levantada;
            colonia.Tick();
        }
        Assert.InRange(gelmo.Levantada, 0.9f, 1f);
    }
}
