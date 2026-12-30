namespace Simulacao.Colonia;

// O que a colônia já aguentou: as ondas vencidas fazem a árvore-mãe crescer e levam à vitória.
public sealed partial class Colonia
{
    /// <summary>
    /// Quantas ondas a colônia venceu. Uma onda está vencida quando todos os Ocos dela caíram, ou quando amanheceu
    /// e nenhum deles continua fugindo com o Coração.
    /// </summary>
    public int OndasVencidas { get; private set; }

    /// <summary>Quantas vezes a árvore-mãe já cresceu.</summary>
    public int EstagioDaArvore
    {
        get
        {
            var estagio = 0;
            if (Calendario?.Regras.LimitesDeGelmos is { } limites)
                for (var i = 1; i < limites.Length && OndasVencidas >= limites[i].OndasVencidas; i++) estagio = i;
            return estagio;
        }
    }

    /// <summary>Quantos Gelmos a árvore-mãe sustenta agora. Null se não há limite.</summary>
    public int? LimiteDeGelmos => Calendario?.Regras.LimitesDeGelmos is { Length: > 0 } limites ? limites[EstagioDaArvore].Gelmos : null;

    /// <summary>Quantas ondas vencidas fazem a árvore crescer de novo. Null se ela já está no maior tamanho.</summary>
    public int? OndaDoProximoLimite =>
        Calendario?.Regras.LimitesDeGelmos is { } limites && EstagioDaArvore + 1 < limites.Length ? limites[EstagioDaArvore + 1].OndasVencidas : null;

    /// <summary>A próxima meta de ondas, ou null se todas foram cumpridas.</summary>
    public int? ProximaMeta
    {
        get
        {
            foreach (var meta in Calendario?.Regras.Metas ?? [])
                if (meta > OndasVencidas) return meta;
            return null;
        }
    }

    private void ContarOndas(Calendario calendario)
    {
        if (Acabou) return;
        // Enquanto um Oco da onda estiver no mapa, ela ainda não acabou, mesmo que já tenha amanhecido.
        foreach (var oco in _ocos)
            if (oco.DaOnda) return;
        var vencidas = calendario.OndasAteOntem;
        if (OndaAtual is { Cancelada: false } onda && onda.Noite == calendario.Dia && onda.Entraram >= onda.Quantidade) vencidas++;
        OndasVencidas = Math.Max(OndasVencidas, vencidas);
    }
}
