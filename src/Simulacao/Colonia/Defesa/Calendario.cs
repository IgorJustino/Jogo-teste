using Simulacao.Conteudo;

namespace Simulacao.Colonia;

public enum FaseDoDia { Dia, Entardecer, Noite }
public enum BordaDoMapa { Norte, Sul, Leste, Oeste }

/// <summary>Estado simples, derivado do tick. O deslocamento de teste não envelhece plantas nem tarefas.</summary>
public sealed class Calendario(TipoInvasoes regras)
{
    public TipoInvasoes Regras { get; } = regras;
    public long DeslocamentoTicks { get; private set; }
    public long Tick { get; private set; }
    public double Segundos => (Tick + DeslocamentoTicks) / (double)Colonia.TicksPorSegundo;
    public int Dia => checked((int)(Segundos / Regras.CicloSegundos) + 1);
    public double SegundosNoDia => Segundos % Regras.CicloSegundos;
    public FaseDoDia Fase => SegundosNoDia < Regras.DiaSegundos ? FaseDoDia.Dia
        : SegundosNoDia < Regras.DiaSegundos + (long)Regras.EntardecerSegundos ? FaseDoDia.Entardecer : FaseDoDia.Noite;
    public double FracaoDaFase => Fase switch
    {
        FaseDoDia.Dia => SegundosNoDia / Regras.DiaSegundos,
        FaseDoDia.Entardecer => (SegundosNoDia - Regras.DiaSegundos) / Regras.EntardecerSegundos,
        _ => (SegundosNoDia - Regras.DiaSegundos - Regras.EntardecerSegundos) / Regras.NoiteSegundos,
    };
    public int ProximaNoiteDeAtaque
    {
        get
        {
            var noite = Regras.PrimeiraNoite;
            if (Dia > noite) noite += (Dia - noite + Regras.IntervaloNoites - 1) / Regras.IntervaloNoites * Regras.IntervaloNoites;
            if (noite == Dia && Fase == FaseDoDia.Noite) noite += Regras.IntervaloNoites;
            return noite;
        }
    }
    public double InicioDaNoite(int noite) => (noite - 1L) * Regras.CicloSegundos + Regras.DiaSegundos + Regras.EntardecerSegundos;
    public double SegundosAteProximoAtaque => InicioDaNoite(ProximaNoiteDeAtaque) - Segundos;
    public bool TemAtaque(int noite) => noite >= Regras.PrimeiraNoite && (noite - Regras.PrimeiraNoite) % Regras.IntervaloNoites == 0;
    public int Quantidade(int noite) => (int)Math.Min(Regras.QuantidadeMaxima,
        Regras.QuantidadeInicial + (long)Math.Max(0, (noite - Regras.PrimeiraNoite) / Regras.IntervaloNoites) * Regras.AumentoPorAtaque);

    internal void Atualizar(long tick) => Tick = tick;

    internal void Restaurar(long tick, long deslocamento) => (Tick, DeslocamentoTicks) = (tick, deslocamento);

    internal void PularParaEntardecer()
    {
        var destino = (Dia - 1L) * Regras.CicloSegundos + Regras.DiaSegundos;
        if (Fase != FaseDoDia.Dia) destino += Regras.CicloSegundos;
        DeslocamentoTicks = destino * Colonia.TicksPorSegundo - Tick;
    }
}

/// <summary>Entrada anunciada; a célula fica fixa até a onda acabar.</summary>
public readonly record struct EntradaDaOnda(BordaDoMapa Borda, Celula Celula);

/// <summary>Plano da noite, com progresso e motivo visíveis. Basta guardar estes valores para salvar depois.</summary>
public sealed class Onda(int noite, int quantidade, EntradaDaOnda[] entradas, long proximaEntradaTick)
{
    public int Noite { get; } = noite;
    public int Quantidade { get; } = quantidade;
    public IReadOnlyList<EntradaDaOnda> Entradas { get; } = Array.AsReadOnly(entradas);
    public int Entraram { get; internal set; }
    public long ProximaEntradaTick { get; internal set; } = proximaEntradaTick;
    public bool Cancelada { get; internal set; }
    public string? Motivo { get; internal set; }
}
