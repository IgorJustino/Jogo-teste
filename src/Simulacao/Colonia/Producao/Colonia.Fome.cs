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
    private const float DistanciaMaximaDaMesa = 30f;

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

        // Há comida, mas outro está se servindo do monte: espera a vez, sem alarme.
        if (gelmo.ComidasRecusadas.Count == 0 && _itens.Exists(i => EhComida(i) && i.Carregador is null))
        {
            gelmo.MotivoDaFome = Motivo.Nenhum;
            gelmo.ProximaRefeicao = Agora + 1;
            return false;
        }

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
            if (!EhComida(item) || !Disponivel(item) || (EmEntrada(item.Celula) && !EmCasuloParado(item.Celula)) || gelmo.ComidasRecusadas.Contains(item)) continue;
            var distancia = Navegacao.Distancia(gelmo.Celula, item.Celula);
            if (distancia < menor) (melhor, menor) = (item, distancia);
        }
        return melhor;
    }

    /// <summary>Com a comida na mão, reserva o assento livre mais próximo. Falso se não houver mesa por perto.</summary>
    private bool EscolherAssento(Gelmo gelmo, Tarefa tarefa)
    {
        var menor = DistanciaMaximaDaMesa;
        foreach (var posto in _postos)
        {
            if (!posto.Mesa) continue;
            foreach (var c in posto.Assentos)
            {
                var distancia = Navegacao.Distancia(gelmo.Celula, c);
                if (distancia >= menor || !_navegacao.PodeFicar(c) || _reservas.DonoDoDestino(c) is not null || _reservas.DonoDaPosicao(c) is not null) continue;
                (menor, tarefa.Assento, tarefa.Posto) = (distancia, c, posto);
            }
        }
        if (tarefa.Assento is not { } assento) return false;
        _reservas.ReservarDestino(assento, tarefa);
        return true;
    }

    /// <summary>A mesa ficou fora de alcance no meio do caminho: come onde está.</summary>
    private void ComerEmPe(Gelmo gelmo, Tarefa tarefa)
    {
        _reservas.Soltar(tarefa, TipoReserva.Destino);
        _reservas.Soltar(tarefa, TipoReserva.Posicao);
        (tarefa.Assento, tarefa.Posto) = (null, null);
        tarefa.Estado = EstadoTarefa.EmExecucao;
        LimparCaminho(gelmo);
    }

    private void TerminarRefeicao(Gelmo gelmo, Tarefa tarefa)
    {
        var porcao = gelmo.Item!;
        gelmo.Item = null;
        // Refeição quente, sentado à mesa, sustenta por mais tempo.
        var rende = tarefa.Posto?.Tipo.Refeicao ?? 1f;
        gelmo.Saciedade = Math.Min(100f, gelmo.Saciedade + _tiposDeItem![porcao.Tipo].Alimento * rende);
        gelmo.MotivoDaFome = Motivo.Nenhum;
        gelmo.ComidasRecusadas.Clear();
        porcao.Quantidade = 0;
        _itens.Remove(porcao);
        Concluir(tarefa);
    }
}
