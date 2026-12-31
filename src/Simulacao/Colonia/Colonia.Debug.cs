using Simulacao.Terreno;

namespace Simulacao.Colonia;

// O que só o modo debug usa: criar inimigos e Gelmos onde se quer e terminar as obras na hora.
public sealed partial class Colonia
{
    /// <summary>Com ela ligada, o que está marcado para construir fica pronto no tick seguinte, sem gastar material nem trabalho.</summary>
    /// <remarks>Não vai para o salvamento. As regras de lugar e de apoio continuam valendo.</remarks>
    public bool ConstrucaoInstantanea { get; set; }

    /// <summary>Cria um inimigo no lugar escolhido. Se pegar o Coração, ele foge por uma borda, como os outros.</summary>
    public Oco? CriarInimigo(string id, Celula perto)
    {
        var tipo = TipoDoInimigo(id);
        var c = _navegacao.Assentar(perto);
        if (!_navegacao.PodeFicar(c) || (AcharEntrada(BordaDoMapa.Norte) ?? AcharEntrada(BordaDoMapa.Sul)) is not { } saida) return null;
        return CriarOco(c, false, tipo, saida);
    }

    /// <summary>Cria um Gelmo pronto, sem casulo e sem olhar o limite da árvore-mãe.</summary>
    public Gelmo CriarGelmoNaHora(Celula perto)
    {
        var gelmo = CriarGelmo(NomeNovo(), perto);
        GelmoNasceu?.Invoke(gelmo);
        return gelmo;
    }

    private void ConstruirNaHora()
    {
        foreach (var posto in _postos.Where(p => !p.Pronto && p.Principal is null).ToList())
        {
            if (posto.Ponte is { } plano && Tracar(plano.A, plano.B, []) != ProblemaDePonte.Nenhum) continue;
            CancelarAutomaticas(t => t.Posto == posto || posto.Entradas.Contains(t.Destino));
            GastarEntradas(posto, posto.Receita);
            Inaugurar(posto);
        }

        // De baixo para cima, cada camada já serve de apoio para a seguinte.
        foreach (var tarefa in _tarefas.Where(t => t is { Tipo: TipoTarefa.Construir, Estado: not EstadoTarefa.Concluida }).OrderBy(t => t.Destino.Y).ToList())
            ErguerNaHora(tarefa);
    }

    private void ErguerNaHora(Tarefa tarefa)
    {
        var peca = tarefa.Peca;
        IReadOnlyList<Celula> lugar = peca?.Celulas ?? [tarefa.Destino];
        if (peca is null ? !Sustenta(tarefa.Destino) : !Mundo.Cabe(peca) || !Sustenta(peca)) return;
        if (lugar.Any(c => _navegacao.Cheio(c.X, c.Y, c.Z) || _navegacao.TemObstaculo(c))) return;
        if (_ocos.Exists(o => Pega(o.Celula))) return;
        var livre = true;
        foreach (var gelmo in _gelmos)
        {
            if (!Pega(gelmo.Celula)) continue;
            livre = false;
            if (gelmo.Tarefa is null) Afastar(gelmo, l => !lugar.Any(c => l.X == c.X && l.Z == c.Z) && !_obras.ContainsKey(l));
        }
        if (!livre) return;

        // Os blocos que já tinham chegado viram parte da obra.
        tarefa.Entregues = 0;
        ContarFeito(tarefa);
        Cancelar(tarefa);
        foreach (var c in lugar)
        {
            TirarPlanta(c);
            for (var y = c.Y - 1; y <= c.Y; y++) TirarEscada(c with { Y = y });
        }
        if (peca is null) Mundo.Definir(tarefa.Destino.X, tarefa.Destino.Y, tarefa.Destino.Z, _blocos!.IndiceDe(PedraTalhada));
        else Mundo.Colocar(peca);

        bool Pega(Celula pes) => lugar.Any(c => pes.X == c.X && pes.Z == c.Z && pes.Y <= c.Y && pes.Y >= c.Y - 1);
    }
}
