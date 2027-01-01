namespace Simulacao.Colonia;

/// <summary>Tipos de trabalho que o jogador pode priorizar.</summary>
public enum Categoria { Construir, Produzir, Transportar, Cavar, Cortar, Colher, Plantar, Alimento }

public enum Prioridade { Parada, Baixa, Normal, Alta, MuitoAlta }

// O que fazer primeiro: a prioridade da obra ou do setor dela, depois a da categoria, depois o mais perto.
public sealed partial class Colonia
{
    private const int NivelMuitoAlto = 9;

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

    /// <summary>Prioridade só desta obra; null segue a do setor. Muito alta passa na frente de tudo, até de uma categoria parada.</summary>
    public void DefinirPrioridade(Tarefa tarefa, Prioridade? prioridade)
    {
        tarefa.Propria = prioridade;
        if (tarefa.Estado == EstadoTarefa.Livre) ConferirPausa(tarefa);
    }

    /// <summary>Num posto, vale também para o abastecimento dele.</summary>
    public void DefinirPrioridade(Posto posto, Prioridade? prioridade)
    {
        posto.Propria = prioridade;
        if (posto.Ala is { } ala) DefinirPrioridade(ala, prioridade);
        RepassarPrioridade(posto);
    }

    public void DefinirPrioridade(Setor setor, Prioridade prioridade)
    {
        setor.Prioridade = prioridade;
        foreach (var tarefa in _tarefas)
            if (tarefa.Setor == setor && tarefa.Estado == EstadoTarefa.Livre) ConferirPausa(tarefa);
        if (prioridade == Prioridade.Parada) LiberarMaterial();
    }

    public void DefinirUrgencia(Tarefa tarefa, bool urgente) => DefinirPrioridade(tarefa, urgente ? Prioridade.MuitoAlta : null);

    public void DefinirUrgencia(Posto posto, bool urgente) => DefinirPrioridade(posto, urgente ? Prioridade.MuitoAlta : null);

    /// <summary>As tarefas automáticas de um posto seguem a prioridade e o setor dele.</summary>
    private void RepassarPrioridade(Posto posto)
    {
        foreach (var tarefa in _tarefas)
        {
            if (!tarefa.Automatica || PostoDe(tarefa) != posto) continue;
            (tarefa.Propria, tarefa.Setor) = (posto.Propria, posto.Setor);
            if (tarefa.Estado == EstadoTarefa.Livre) ConferirPausa(tarefa);
        }
        if (PrioridadeDaObra(posto) == Prioridade.Parada) LiberarMaterial();
    }

    /// <summary>O que ia para obras paradas fica disponível para as outras.</summary>
    private void LiberarMaterial() =>
        CancelarAutomaticas(t => t is { Tipo: TipoTarefa.Levar, Ativa: false } && (t.Propria ?? t.Setor?.Prioridade) == Prioridade.Parada);

    public Prioridade PrioridadeDaObra(Posto posto) => posto.Propria ?? posto.Setor?.Prioridade ?? Prioridade.Normal;

    public Prioridade PrioridadeDaObra(Tarefa tarefa) => tarefa.Propria ?? tarefa.Setor?.Prioridade ?? Prioridade.Normal;

    /// <summary>De 0, parado, a 9. Neutra vale o mesmo que a categoria; as outras ficam acima ou abaixo de todas elas.</summary>
    private int Nivel(Tarefa tarefa)
    {
        var categoria = PrioridadeDe(tarefa.Categoria);
        return PrioridadeDaObra(tarefa) switch
        {
            Prioridade.Parada => 0,
            Prioridade.MuitoAlta => NivelMuitoAlto,
            _ when categoria == Prioridade.Parada => 0,
            Prioridade.Baixa => 1,
            Prioridade.Alta => NivelMuitoAlto - 1,
            _ => categoria == Prioridade.MuitoAlta ? NivelMuitoAlto : (int)categoria + 1,
        };
    }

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
        tarefa.Propria = posto?.Propria;
        tarefa.Setor = posto?.Setor;
        tarefa.Categoria = tarefa.Tipo switch
        {
            TipoTarefa.Construir or TipoTarefa.Reparar => Categoria.Construir,
            TipoTarefa.Plantar => Categoria.Plantar,
            TipoTarefa.Cavar => Categoria.Cavar,
            TipoTarefa.ColherMel => Categoria.Alimento,
            TipoTarefa.Coletar when tarefa.Especie is not null => Categoria.Cortar,
            TipoTarefa.Coletar => _plantas.TryGetValue(tarefa.Destino, out var planta) ? TipoDa(planta)?.Coleta switch
            {
                "cortar" => Categoria.Cortar,
                "colher" or "cristal" => Categoria.Colher,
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
