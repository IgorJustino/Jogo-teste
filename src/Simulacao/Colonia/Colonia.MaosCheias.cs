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
        // Quem juntou a própria carga já sabe o que fazer com ela: leva sem parar para pensar.
        var cansou = gelmo.Recolhendo || Agora - gelmo.PensandoDesde >= TempoPensando;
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
        var haBloco = HaMaterial(item.Tipo);
        _haMaterial[item.Tipo] = true;
        foreach (var tarefa in _tarefas)
        {
            if (tarefa.Dono is not null || tarefa.Estado != EstadoTarefa.Livre) continue;
            if (tarefa.Tipo == TipoTarefa.Construir ? item.Tipo != MaterialDaObra(tarefa.Peca) || !Pronta(tarefa) : LevaPara(tarefa) != item.Tipo) continue;
            if (ConferirPausa(tarefa) || ImpedimentoDeObra(gelmo, tarefa, true) != Motivo.Nenhum) continue;
            var distancia = Navegacao.Distancia(gelmo.Celula, tarefa.Local);
            if (distancia < menor) (melhor, menor) = (tarefa, distancia);
        }
        _haMaterial[item.Tipo] = haBloco;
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

// A bolsa: o que o Gelmo colhe, minera ou cava entra direto nela, e ele segue no serviço até encher.
public sealed partial class Colonia
{
    /// <summary>Até que distância vai atrás de mais do mesmo antes de levar o que já juntou.</summary>
    private const float AlcanceDaBolsa = 64f;

    // Quem está terminando a coleta agora, e onde: o que cair ali vai para a bolsa dele.
    private Gelmo? _coletor;
    private Celula _coletando;
    private bool _soParaABolsa;

    /// <summary>O item que a tarefa põe na mão de quem a faz. Árvore derrubada fica no chão.</summary>
    private string? Rende(Tarefa tarefa)
    {
        var c = tarefa.Destino;
        if (tarefa.Tipo == TipoTarefa.Cavar) return _blocos?[Mundo.Obter(c.X, c.Y, c.Z)].Solta;
        if (tarefa.Tipo != TipoTarefa.Coletar || !_plantas.TryGetValue(c, out var planta) || TipoDa(planta) is not { } tipo) return null;
        return tipo.Vida > 0f && Corta(tarefa) is not null ? null : tipo.Solta;
    }

    // A escavação em curso é de deixar no chão.
    private bool _deixando;

    private bool CabeNaBolsa(Gelmo gelmo, Tarefa tarefa) =>
        !tarefa.Deixar && gelmo is { Recolhendo: true, Item: { } levado } && Rende(tarefa) == levado.Tipo && levado.Quantidade < CargaDe(levado.Tipo);

    private int CargaDe(string tipo) => _tiposDeItem?[tipo].Carga ?? 1;

    /// <summary>O que a coleta rendeu: primeiro na bolsa de quem colheu, e o que não couber no chão.</summary>
    private void Render(string tipo, Celula onde, int total)
    {
        if (_coletor is { } gelmo && onde.X == _coletando.X && onde.Z == _coletando.Z && (gelmo.Item is null || (gelmo.Recolhendo && gelmo.Item.Tipo == tipo)))
        {
            var passa = Math.Min(total, CargaDe(tipo) - (gelmo.Item?.Quantidade ?? 0));
            if (passa > 0)
            {
                if (gelmo.Item is { } levado) levado.Quantidade += passa;
                else
                {
                    gelmo.Item = new Item { Id = _proximoId++, Tipo = tipo, Quantidade = passa, Celula = gelmo.Celula, Carregador = gelmo };
                    _itens.Add(gelmo.Item);
                }
                gelmo.Recolhendo = true;
                total -= passa;
            }
        }
        if (total <= 0) return;
        var caiu = CriarItem(tipo, onde, total, true);
        if (!_deixando) return;
        // Juntou-se a um monte que já estava ali: é o monte que passa a ficar.
        if (caiu.Quantidade == 0 && ItemEm(caiu.Celula) is { } monte) caiu = monte;
        caiu.Fica = true;
        // A organização pode já ter mandado alguém buscar.
        CancelarAutomaticas(t => t.Tipo == TipoTarefa.Levar && t.Item == caiu);
    }

    /// <summary>Com a bolsa pela metade, procura por perto mais do mesmo.</summary>
    private bool ContinuarRecolhendo(Gelmo gelmo)
    {
        if (!gelmo.Recolhendo || gelmo.ComFome) return false;
        // Serviço mais urgente passa na frente: leva o que tem e fica livre para ele.
        var urgencia = MaisProxima(gelmo) is { } outra ? Nivel(outra) : 0;
        _soParaABolsa = true;
        var aceitou = false;
        while (!aceitou && MaisProxima(gelmo) is { } tarefa && Nivel(tarefa) >= urgencia && Navegacao.Distancia(gelmo.Celula, tarefa.Local) <= AlcanceDaBolsa)
            aceitou = Aceitar(gelmo, tarefa);
        _soParaABolsa = false;
        return aceitou;
    }
}
