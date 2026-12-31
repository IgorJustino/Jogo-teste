namespace Simulacao.Colonia;

// Quem ficou com um item na mão e sem serviço: pensa um pouco, procura onde usá-lo e, se não achar, guarda.
public sealed partial class Colonia
{
    /// <summary>Por quanto tempo procura um uso para o item antes de guardá-lo, em segundos.</summary>
    public const float TempoPensando = 3f;
    private const int TicksEntreIdeias = 10;

    private void PensarNoItem(Gelmo gelmo)
    {
        var item = gelmo.Item!;
        gelmo.Motivo = Motivo.Pensando;
        if (gelmo.PensandoNo != item) (gelmo.PensandoNo, gelmo.PensandoDesde) = (item, Agora);
        var cansou = Agora - gelmo.PensandoDesde >= TempoPensando;
        if (!cansou && (_tick + gelmo.Id) % TicksEntreIdeias != 0) return;

        if (ObraPara(gelmo, item) is { } obra && Assumir(gelmo, obra, item)) return;
        // Antes dos 3 segundos, só leva a quem precisa. Depois, qualquer lugar de guardar serve.
        if (LugarQuePrecisa(item, false) is { } destino && (cansou || _lugares[destino].Entrada) && PodeEntregar(destino))
        {
            Destinar(destino, item.Tipo);
            _aCaminho[destino] = _aCaminho.GetValueOrDefault(destino) + Viagem(item);
            if (Assumir(gelmo, Registrar(TipoTarefa.Levar, destino, item, null, true), item)) return;
        }
        if (!cansou || gelmo.Item != item || gelmo.Tarefa is not null) return;

        gelmo.Item = null;
        gelmo.PensandoNo = null;
        gelmo.Motivo = Motivo.Nenhum;
        PorNoChao(item, gelmo.Celula, true);
        ReverTarefasDeItens();
    }

    /// <summary>A obra livre mais perto que gasta exatamente o que ele tem na mão.</summary>
    private Tarefa? ObraPara(Gelmo gelmo, Item item)
    {
        if (item.Quantidade != 1) return null;
        Tarefa? melhor = null;
        var menor = float.MaxValue;
        // O bloco que falta à obra é este: não importa se há outro no chão.
        var haBloco = _haBloco;
        _haBloco = true;
        foreach (var tarefa in _tarefas)
        {
            if (tarefa.Dono is not null || tarefa.Estado != EstadoTarefa.Livre) continue;
            if (tarefa.Tipo == TipoTarefa.Construir ? item.Tipo != BlocoDePedra || !Pronta(tarefa) : LevaPara(tarefa) != item.Tipo) continue;
            if (ConferirPausa(tarefa) || ImpedimentoDeObra(gelmo, tarefa, true) != Motivo.Nenhum) continue;
            var distancia = Navegacao.Distancia(gelmo.Celula, tarefa.Local);
            if (distancia < menor) (melhor, menor) = (tarefa, distancia);
        }
        _haBloco = haBloco;
        return melhor;
    }

    /// <summary>Desfeita a tarefa, o item ainda serve para outra: fica na mão. Se a ordem veio do jogador ou não há caminho, vai para o chão.</summary>
    private static bool FicaComOItem(Tarefa tarefa, EstadoTarefa novoEstado) => novoEstado switch
    {
        EstadoTarefa.Cancelada => tarefa is { Tipo: TipoTarefa.Construir or TipoTarefa.Plantar or TipoTarefa.ColherMel } or { Tipo: TipoTarefa.Levar, Automatica: true },
        EstadoTarefa.Bloqueada => tarefa.Tipo is TipoTarefa.Construir or TipoTarefa.Plantar or TipoTarefa.ColherMel,
        _ => false,
    };
}
