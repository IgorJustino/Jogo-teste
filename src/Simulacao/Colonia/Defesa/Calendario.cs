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
    public int Dia
    {
        get
        {
            // Os primeiros dias têm duração própria; do seguinte em diante, todos são iguais.
            var especiais = Regras.PrimeirosDias?.Length ?? 0;
            for (var dia = 1; dia <= especiais; dia++)
                if (Segundos < InicioDoDia(dia + 1)) return dia;
            return checked((int)((Segundos - InicioDoDia(especiais + 1)) / Regras.CicloSegundos) + especiais + 1);
        }
    }
    public double SegundosNoDia => Segundos - InicioDoDia(Dia);
    public FaseDoDia Fase => FaseEm(SegundosNoDia - Claro(Dia));
    public double FracaoDaFase
    {
        get
        {
            var claro = Claro(Dia);
            var passou = SegundosNoDia;
            return FaseEm(passou - claro) switch
            {
                FaseDoDia.Dia => passou / claro,
                FaseDoDia.Entardecer => (passou - claro) / Regras.EntardecerSegundos,
                _ => (passou - claro - Regras.EntardecerSegundos) / Regras.NoiteSegundos,
            };
        }
    }

    private FaseDoDia FaseEm(double depoisDoClaro) => depoisDoClaro < 0 ? FaseDoDia.Dia : depoisDoClaro < Regras.EntardecerSegundos ? FaseDoDia.Entardecer : FaseDoDia.Noite;

    /// <summary>Segundos de luz deste dia, antes do entardecer.</summary>
    private int Claro(int dia) => dia <= (Regras.PrimeirosDias?.Length ?? 0) ? Regras.PrimeirosDias![dia - 1] : Regras.DiaSegundos;

    public long InicioDoDia(int dia)
    {
        var inicio = (dia - 1L) * Regras.CicloSegundos;
        for (var i = 1; i < dia && i <= (Regras.PrimeirosDias?.Length ?? 0); i++) inicio += Claro(i) - Regras.DiaSegundos;
        return inicio;
    }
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
    public long InicioDaNoite(int noite) => InicioDoDia(noite) + Claro(noite) + Regras.EntardecerSegundos;
    public double SegundosAteProximoAtaque => InicioDaNoite(ProximaNoiteDeAtaque) - Segundos;
    public bool TemAtaque(int noite) => noite >= Regras.PrimeiraNoite && (noite - Regras.PrimeiraNoite) % Regras.IntervaloNoites == 0;
    /// <summary>Qual invasão é a desta noite: a primeira é 1.</summary>
    public int Onda(int noite) => Math.Max(0, noite - Regras.PrimeiraNoite) / Regras.IntervaloNoites + 1;

    /// <summary>Quantas noites de ataque já terminaram.</summary>
    public int OndasAteOntem => Dia <= Regras.PrimeiraNoite ? 0 : Onda(Dia - 1);

    public int Quantidade(int noite) => (int)NaOnda(noite, p => p.Ocos);

    /// <summary>Quantos de cada tipo vêm nesta noite, com o Vulto primeiro. Só entra na lista quem vem.</summary>
    public IReadOnlyList<(string Tipo, int Quantos)> Tipos(int noite)
    {
        var outros = Regras.Ondas.SelectMany(p => p.Outros?.Keys.ToArray() ?? []).Distinct()
            .Select(id => (Tipo: id, Quantos: (int)NaOnda(noite, p => p.Outros?.GetValueOrDefault(id) ?? 0))).ToList();
        outros.Insert(0, (TipoInimigo.Vulto.Id, Quantidade(noite) - outros.Sum(o => o.Quantos)));
        return outros.Where(o => o.Quantos > 0).ToList();
    }

    /// <summary>De que tipo é o inimigo que entra nesta vez, de 0 em diante. O primeiro é um Vulto; depois, os tipos chegam misturados.</summary>
    public string TipoNaVez(int noite, int vez)
    {
        var tipos = Tipos(noite);
        var (total, entraram, escolhido) = ((double)tipos.Sum(t => t.Quantos), new int[tipos.Count], 0);
        for (var i = 0; i <= vez; i++)
        {
            escolhido = 0;
            // Entra o tipo mais atrasado em relação à parte dele na onda.
            for (var t = 1; i > 0 && t < tipos.Count; t++)
                if (tipos[t].Quantos * (i + 1) / total - entraram[t] > tipos[escolhido].Quantos * (i + 1) / total - entraram[escolhido] + 1e-9) escolhido = t;
            entraram[escolhido]++;
        }
        return tipos[escolhido].Tipo;
    }

    private double NaOnda(int noite, Func<PontoDaOnda, double> valor)
    {
        var (onda, pontos) = (Onda(noite), Regras.Ondas);
        for (var i = 1; i < pontos.Length; i++)
        {
            var (de, ate) = (pontos[i - 1], pontos[i]);
            if (onda < ate.Onda) return valor(de) + (valor(ate) - valor(de)) * (onda - de.Onda) / (ate.Onda - de.Onda);
        }
        return valor(pontos[^1]);
    }

    /// <summary>
    /// Tempo até a próxima chegada, depois de tantas. Nas ondas grandes ele encolhe, para todos entrarem até a metade da noite,
    /// e eles vêm em bandos: um por segundo e, no fim do bando, uma pausa com o tempo que sobrou.
    /// </summary>
    public long TicksEntreEntradas(int quantidade, int entraram)
    {
        var normal = (long)Regras.IntervaloEntradasSegundos * Colonia.TicksPorSegundo;
        var media = (long)Regras.NoiteSegundos * Colonia.TicksPorSegundo / 2 / quantidade;
        if (media >= normal) return normal;
        return entraram % Regras.Grupo == 0 ? media * Regras.Grupo - (Regras.Grupo - 1L) * Colonia.TicksPorSegundo : Colonia.TicksPorSegundo;
    }

    internal void Atualizar(long tick) => Tick = tick;

    internal void Restaurar(long tick, long deslocamento) => (Tick, DeslocamentoTicks) = (tick, deslocamento);

    internal void PularParaEntardecer()
    {
        var dia = Fase == FaseDoDia.Dia ? Dia : Dia + 1;
        var destino = InicioDoDia(dia) + Claro(dia);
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
