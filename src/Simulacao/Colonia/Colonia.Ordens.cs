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

    /// <summary>Larga o que carrega ali mesmo, onde está.</summary>
    public void OrdenarSoltar(IReadOnlyList<Gelmo> grupo)
    {
        foreach (var gelmo in grupo)
            if (gelmo.Item is not null && !gelmo.Desmaiado) OrdenarLargar(gelmo, gelmo.Celula);
    }

    /// <summary>Para o que está fazendo e espera: não pega serviço nem passeia até receber outra ordem.</summary>
    public void OrdenarParar(IReadOnlyList<Gelmo> grupo)
    {
        foreach (var gelmo in grupo)
        {
            CancelarOrdens(gelmo);
            PararDeLutar(gelmo);
            if (gelmo.Tarefa is { } deArea) Soltar(deArea, EstadoTarefa.Livre);
            gelmo.Parado = true;
            gelmo.Caminho.Clear();
            gelmo.Passo = 0;
            gelmo.Passeando = false;
        }
    }

    /// <summary>Desfaz o "ficar parado" e o "segurar": o Gelmo volta a escolher o serviço dele.</summary>
    public void OrdenarTrabalhar(IReadOnlyList<Gelmo> grupo)
    {
        foreach (var gelmo in grupo) (gelmo.Parado, gelmo.Segurando) = (false, false);
    }
}
