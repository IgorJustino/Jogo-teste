namespace Simulacao.Colonia;

/// <summary>Tipos de trabalho que o jogador pode priorizar.</summary>
public enum Categoria { Construir, Produzir, Transportar, Cavar, Cortar, Colher, Plantar, Alimento }

public enum Prioridade { Parada, Baixa, Normal, Alta }

// O que fazer primeiro: urgente, depois a prioridade da categoria, depois o mais perto.
public sealed partial class Colonia
{
    private const int NivelUrgente = (int)Prioridade.Alta + 1;

    // Construir vem antes: só há tarefa pronta quando o material já existe.
    private readonly Prioridade[] _prioridades =
        [Prioridade.Alta, Prioridade.Normal, Prioridade.Normal, Prioridade.Normal, Prioridade.Normal, Prioridade.Normal, Prioridade.Normal, Prioridade.Alta];

    public Prioridade PrioridadeDe(Categoria categoria) => _prioridades[(int)categoria];

    /// <summary>Vale para as próximas escolhas; quem já começou uma tarefa termina.</summary>
    public void DefinirPrioridade(Categoria categoria, Prioridade prioridade)
    {
        _prioridades[(int)categoria] = prioridade;
        foreach (var tarefa in _tarefas)
            if (tarefa.Estado == EstadoTarefa.Livre && tarefa.Categoria == categoria) ConferirPausa(tarefa);
    }

    /// <summary>Urgente passa na frente de tudo, até de uma categoria parada. Num posto, vale também para o abastecimento.</summary>
    public void DefinirUrgencia(Tarefa tarefa, bool urgente)
    {
        tarefa.Urgente = urgente;
        if (tarefa.Estado == EstadoTarefa.Livre) ConferirPausa(tarefa);
    }

    public void DefinirUrgencia(Posto posto, bool urgente)
    {
        posto.Urgente = urgente;
        if (posto.Ala is { } ala) DefinirUrgencia(ala, urgente);
        foreach (var tarefa in _tarefas)
            if (tarefa.Automatica && PostoDe(tarefa) == posto) DefinirUrgencia(tarefa, urgente);
    }

    private int Nivel(Tarefa tarefa) => tarefa.Urgente ? NivelUrgente : (int)PrioridadeDe(tarefa.Categoria);

    /// <summary>Devolve true, com o motivo visível, se o jogador parou esse tipo de trabalho.</summary>
    private bool ConferirPausa(Tarefa tarefa)
    {
        var parada = tarefa.Dono is null && Nivel(tarefa) == (int)Prioridade.Parada;
        if (parada) tarefa.Motivo = Motivo.Pausada;
        else if (tarefa.Motivo == Motivo.Pausada) tarefa.Motivo = Motivo.Nenhum;
        return parada;
    }

    private Posto? PostoDe(Tarefa tarefa) =>
        tarefa.Posto ?? (_lugares.ContainsKey(tarefa.Destino) ? _postos.Find(p => p.Celulas().Any(c => c.Celula == tarefa.Destino)) : null);

    private void Classificar(Tarefa tarefa)
    {
        var posto = tarefa.Automatica ? PostoDe(tarefa) : null;
        tarefa.Urgente = posto?.Urgente ?? false;
        tarefa.Categoria = tarefa.Tipo switch
        {
            TipoTarefa.Construir => Categoria.Construir,
            TipoTarefa.Plantar => Categoria.Plantar,
            TipoTarefa.Cavar => Categoria.Cavar,
            TipoTarefa.Coletar => _plantas.TryGetValue(tarefa.Destino, out var planta) ? TipoDa(planta)?.Coleta switch
            {
                "cortar" => Categoria.Cortar,
                "colher" => Categoria.Colher,
                "alimento" => Categoria.Alimento,
                _ => Categoria.Cavar,
            } : Categoria.Cavar,
            // Levar material para montar um posto ou uma ponte já é construir.
            _ when posto is { Pronto: false } => Categoria.Construir,
            _ when posto is not null && (tarefa.Tipo == TipoTarefa.Produzir || EmEntrada(tarefa.Destino)) => Categoria.Produzir,
            _ => Categoria.Transportar,
        };
    }
}
