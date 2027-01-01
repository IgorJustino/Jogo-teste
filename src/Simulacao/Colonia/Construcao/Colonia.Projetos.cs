using Simulacao.Terreno;

namespace Simulacao.Colonia;

// Mover, copiar e repetir o que está marcado para construir. Um projeto é a lista das peças, cada uma no seu lugar;
// o bloco comum entra nela como a peça de cubo.
public sealed partial class Colonia
{
    private const string FormaDoCubo = "base:inteiro";

    /// <summary>As peças das obras de construir entre estas tarefas. O resto fica de fora.</summary>
    public IReadOnlyList<Peca> CopiarProjeto(IEnumerable<Tarefa> tarefas) =>
        [.. tarefas.Where(t => t.Tipo == TipoTarefa.Construir && t.Estado != EstadoTarefa.Concluida && !EhFina(t.Peca)).Select(t => t.Peca ??
            new Peca(0, _catalogos!.Formas[FormaDoCubo], _catalogos.Blocos.IndiceDe(PedraTalhada), t.Destino))];

    /// <summary>
    /// As peças deslocadas. As que cabem vão em Pecas, as outras em Recusadas. O que está em <paramref name="saindo"/>
    /// não atrapalha: é o próprio projeto sendo mudado de lugar.
    /// </summary>
    public PlanoDePecas PlanejarProjeto(IReadOnlyList<Peca> pecas, IReadOnlyList<Celula> passos, IReadOnlyList<Tarefa>? saindo = null)
    {
        var tiradas = new List<(Celula, Tarefa)>();
        foreach (var tarefa in saindo ?? [])
        foreach (var c in tarefa.Peca?.Celulas ?? [tarefa.Destino])
            if (_obras.GetValueOrDefault(c) == tarefa && _obras.Remove(c)) tiradas.Add((c, tarefa));

        var (boas, ruins, motivo, ocupadas) = (new List<Peca>(), new List<Peca>(), Motivo.Nenhum, new HashSet<Celula>());
        foreach (var passo in passos)
        foreach (var p in pecas)
        {
            var nova = new Peca(0, p.Forma, p.Material, new Celula(p.Ancora.X + passo.X, p.Ancora.Y + passo.Y, p.Ancora.Z + passo.Z), p.Rot, p.Espelho);
            var por = nova.Celulas.Any(ocupadas.Contains) ? Motivo.DestinoOcupado : Conferir(nova);
            if (por == Motivo.Nenhum)
            {
                boas.Add(nova);
                ocupadas.UnionWith(nova.Celulas);
            }
            else
            {
                ruins.Add(nova);
                if (motivo == Motivo.Nenhum) motivo = por;
            }
        }
        foreach (var (c, tarefa) in tiradas) _obras.Add(c, tarefa);
        return new PlanoDePecas(boas, [], motivo, ruins);
    }

    /// <summary>Marca as peças que cabem. Devolve quantas foram marcadas.</summary>
    public int ColarProjeto(PlanoDePecas plano) =>
        plano.Pecas.Count > 0 && Pedir(new PlanoDePecas(plano.Pecas, [], Motivo.Nenhum)) == Motivo.Nenhum ? plano.Pecas.Count : 0;

    /// <summary>Muda as obras de lugar, todas ou nenhuma. Os blocos que já tinham chegado voltam para o chão.</summary>
    public Motivo MoverProjeto(IReadOnlyList<Tarefa> tarefas, Celula passo)
    {
        var obras = tarefas.Where(t => t.Tipo == TipoTarefa.Construir && t.Estado != EstadoTarefa.Concluida && !EhFina(t.Peca)).ToList();
        var plano = PlanejarProjeto(CopiarProjeto(obras), [passo], obras);
        if (plano.Motivo != Motivo.Nenhum) return plano.Motivo;
        foreach (var tarefa in obras) Cancelar(tarefa);
        return Pedir(new PlanoDePecas(plano.Pecas, [], Motivo.Nenhum));
    }
}
