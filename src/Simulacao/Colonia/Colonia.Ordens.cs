namespace Simulacao.Colonia;

// As ordens da roda do Gelmo: atacar quem está à vista, largar o que carrega, ficar parado e voltar ao trabalho.
public sealed partial class Colonia
{
    /// <summary>Cada um ataca o inimigo mais perto que enxerga. Devolve falso se ninguém vê nenhum.</summary>
    public bool OrdenarAtacarPerto(IReadOnlyList<Gelmo> grupo)
    {
        var alguem = false;
        foreach (var gelmo in grupo)
        {
            if (gelmo.Desmaiado || OcoPerto(gelmo) is not { } oco) continue;
            OrdenarAtacar([gelmo], oco);
            alguem = true;
        }
        return alguem;
    }

    private int QuantoFalta(Celula c, string tipo)
    {
        var lugar = _lugares[c];
        var ha = ItemEm(c);
        if (ha is not null && ha.Tipo != tipo) return 0;
        return (lugar.Posto is { Tipo.Universal: true } ? Capacidade(c, tipo) : lugar.Meta) - (ha?.Quantidade ?? 0);
    }

    /// <summary>
    /// Leva o que está na mão até o lugar do posto que o espera: material de uma obra, ingrediente de uma bancada ou
    /// forja, ou espaço num armazém. Devolve falso se o posto não precisa disso agora.
    /// </summary>
    public bool OrdenarEntregar(Gelmo gelmo, Posto posto)
    {
        if (gelmo.Item is not { } carga || gelmo.Desmaiado || SoLuta(gelmo)) return false;
        IEnumerable<Celula> lugares = posto.Ala is { } ala ? [.. posto.Celulas().Select(p => p.Celula), .. ala.Celulas().Select(p => p.Celula)] : posto.Celulas().Select(p => p.Celula);
        foreach (var c in lugares)
        {
            if (!_lugares.TryGetValue(c, out var lugar) || !(lugar.Entrada || lugar.Posto is { Pronto: true, Tipo.Guarda: true })) continue;
            if ((lugar.Tipo != carga.Tipo && !PodeTrocar(c, lugar, carga.Tipo)) || !PodeEntregar(c)) continue;
            Destinar(c, carga.Tipo);
            if (QuantoFalta(c, carga.Tipo) <= 0 || !Recebe(c, new Item { Id = 0, Tipo = carga.Tipo, Quantidade = 1 })) continue;
            OrdenarLargar(gelmo, c);
            return true;
        }
        return false;
    }

    /// <summary>Quem já tem o bloco, ou a semente, na mão vai direto fazer aquela obra.</summary>
    public bool OrdenarFazer(Gelmo gelmo, Tarefa obra)
    {
        // A pilha de tábuas só serve à viga, que gasta uma e devolve o resto à mão.
        if (gelmo.Item is not { } carga || (carga.Quantidade != 1 && obra.Peca?.Eixo is null) || gelmo.Desmaiado || SoLuta(gelmo) || !_tarefas.Contains(obra) || obra.Dono is not null) return false;
        if (obra.Tipo == TipoTarefa.Construir ? carga.Tipo != MaterialDaObra(obra.Peca) : LevaPara(obra) != carga.Tipo) return false;
        if (gelmo.Tarefa == obra) return true;
        // "Falta bloco" ou "falta semente" não valem para quem já está com um na mão.
        if (!Pronta(obra) && obra.Motivo is not (Motivo.FaltaBloco or Motivo.FaltaTabua or Motivo.FaltaSemente)) return false;
        CancelarOrdens(gelmo);
        PararDeLutar(gelmo);
        LargarOServico(gelmo);
        (gelmo.Parado, gelmo.Segurando, gelmo.EsperaAte) = (false, false, 0);
        // Quem ia fazer a mesma obra dá a vez, sem largar o que já pegou.
        if (obra.Executor is { } outro) LargarOServico(outro);
        obra.Estado = EstadoTarefa.Livre;
        return Assumir(gelmo, obra, carga);
    }

    /// <summary>Quem carrega algo larga: no ponto pedido, cada um num lugar, ou ali mesmo, onde está.</summary>
    public void OrdenarSoltar(IReadOnlyList<Gelmo> grupo, Celula? onde = null)
    {
        var usados = new HashSet<Celula>();
        foreach (var gelmo in grupo)
        {
            if (gelmo.Item is null || gelmo.Desmaiado) continue;
            var lugar = gelmo.Celula;
            if (onde is { } pedido) usados.Add(lugar = usados.Count == 0 ? pedido : _navegacao.Assentar(pedido, c => !usados.Contains(c)));
            OrdenarLargar(gelmo, lugar);
        }
    }

    /// <summary>
    /// Põe o grupo no setor; se todos já são dele, tira. Quem só luta fica de fora. Devolve quantos mudaram, e se entraram.
    /// </summary>
    public (int Quantos, bool Entraram) AlternarNoSetor(IReadOnlyList<Gelmo> grupo, Setor setor)
    {
        var podem = grupo.Where(g => !SoLuta(g)).ToList();
        if (!_setores.Contains(setor) || podem.Count == 0) return (0, false);
        var entram = podem.Any(g => g.Setor != setor);
        foreach (var gelmo in podem) gelmo.Setor = entram ? setor : null;
        // Quem estava parado volta a trabalhar, senão entrar no setor não faria nada.
        if (entram) OrdenarTrabalhar(podem);
        return (podem.Count, entram);
    }

    /// <summary>Para o que está fazendo e espera: não pega serviço nem passeia até receber outra ordem.</summary>
    public void OrdenarParar(IReadOnlyList<Gelmo> grupo)
    {
        foreach (var gelmo in grupo)
        {
            CancelarOrdens(gelmo);
            PararDeLutar(gelmo);
            LargarOServico(gelmo);
            gelmo.Parado = true;
            gelmo.Caminho.Clear();
            gelmo.Passo = 0;
            gelmo.Passeando = false;
        }
    }

    /// <summary>Desfaz o "ficar parado" e o "segurar": o Gelmo volta a escolher o serviço dele.</summary>
    public void OrdenarTrabalhar(IReadOnlyList<Gelmo> grupo)
    {
        foreach (var gelmo in grupo) (gelmo.Parado, gelmo.Segurando, gelmo.EsperaAte) = (false, false, 0);
    }
}
