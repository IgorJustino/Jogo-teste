namespace Simulacao.Colonia;

// Fome: gasto com o tempo, ir comer sozinho e o aviso quando não dá.
public sealed partial class Colonia
{
    /// <summary>Abaixo disto o Gelmo fica com fome: trabalha e anda 30% mais devagar.</summary>
    public const float LimiteDaFome = 25f;

    private const float SaciedadeQueLevaAComer = 40f;
    private const float FomePorSegundo = 0.1f;
    private const float RitmoComFome = 0.7f;
    private const float DuracaoDaRefeicao = 3f;
    private const double EsperaSemComida = 10;

    private readonly bool _haFome;

    private bool EhComida(Item item) => _tiposDeItem is not null && _tiposDeItem[item.Tipo].Alimento > 0f;

    /// <summary>Quantas porções existem na colônia, no chão ou nas mãos de alguém.</summary>
    public int Comida
    {
        get
        {
            var total = 0;
            foreach (var item in _itens)
                if (EhComida(item)) total += item.Quantidade;
            return total;
        }
    }

    private void SentirFome(Gelmo gelmo)
    {
        if (_haFome) gelmo.Saciedade = Math.Max(0f, gelmo.Saciedade - FomePorSegundo * DuracaoDoTick);
    }

    private static float Ritmo(Gelmo gelmo) => gelmo.ComFome ? RitmoComFome : 1f;

    /// <summary>Entre uma tarefa e outra, vai até a comida mais próxima. Ordem direta do jogador vem antes.</summary>
    private bool IrComer(Gelmo gelmo)
    {
        if (!_haFome || gelmo.Saciedade > SaciedadeQueLevaAComer || Agora < gelmo.ProximaRefeicao) return false;
        if (gelmo.Item is not null)
        {
            gelmo.MotivoDaFome = Motivo.MaosCheias;
            return false;
        }

        while (ComidaMaisProxima(gelmo) is { } comida)
            if (Aceitar(gelmo, Registrar(TipoTarefa.Comer, comida.Celula, comida, gelmo, true, "comendo"))) return true;

        // Nada ao alcance: volta ao trabalho, com o aviso na tela, e procura de novo mais tarde.
        gelmo.MotivoDaFome = gelmo.ComidasRecusadas.Count > 0 ? Motivo.SemCaminho : Motivo.FaltaComida;
        gelmo.ComidasRecusadas.Clear();
        gelmo.ProximaRefeicao = Agora + EsperaSemComida;
        return false;
    }

    private Item? ComidaMaisProxima(Gelmo gelmo)
    {
        Item? melhor = null;
        var menor = float.MaxValue;
        foreach (var item in _itens)
        {
            if (!EhComida(item) || !Disponivel(item) || EmEntrada(item.Celula) || gelmo.ComidasRecusadas.Contains(item)) continue;
            var distancia = Navegacao.Distancia(gelmo.Celula, item.Celula);
            if (distancia < menor) (melhor, menor) = (item, distancia);
        }
        return melhor;
    }

    private void TerminarRefeicao(Gelmo gelmo, Tarefa tarefa)
    {
        var porcao = gelmo.Item!;
        gelmo.Item = null;
        gelmo.Saciedade = Math.Min(100f, gelmo.Saciedade + _tiposDeItem![porcao.Tipo].Alimento);
        gelmo.MotivoDaFome = Motivo.Nenhum;
        gelmo.ComidasRecusadas.Clear();
        porcao.Quantidade = 0;
        _itens.Remove(porcao);
        Concluir(tarefa);
    }
}
