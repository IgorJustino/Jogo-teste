namespace Simulacao.Colonia;

// Consertar o que apanhou dos inimigos: o jogador marca, um Gelmo martela e o estrago some. Não gasta material.
public sealed partial class Colonia
{
    // Quanto leva o conserto de algo quase caindo, além do primeiro segundo.
    private const float SegundosPorEstragoInteiro = 6f;

    /// <summary>Marca o conserto do que há de danificado na célula: um posto, uma porta, um bloco ou uma peça.</summary>
    public Tarefa? PedirReparo(Celula c)
    {
        var posto = _postos.Find(p => p.Dano > 0f && p.Principal is null && p.Ocupa(c with { Y = p.Canto.Y }) && c.Y >= p.Canto.Y && c.Y < p.Canto.Y + (p.Tipo.Porta?.Altura ?? 1));
        var alvo = posto?.Canto;
        if (alvo is null && _navegacao.Cheio(c.X, c.Y, c.Z))
            foreach (var parte in Conjunto(c))
                if (_danos.ContainsKey(parte)) { alvo = parte; break; }
        // A peça inteira leva uma marca só.
        if (alvo is not { } lugar || (posto is null && Conjunto(lugar).Any(p => _obras.GetValueOrDefault(p)?.Tipo == TipoTarefa.Reparar))) return null;
        return RegistrarObra(TipoTarefa.Reparar, lugar, "consertando");
    }

    /// <summary>Marca o conserto de tudo o que está danificado na área, em qualquer altura. Devolve quantas marcas.</summary>
    public int PedirReparos(Celula menor, Celula maior)
    {
        var total = 0;
        foreach (var c in _danos.Keys.Where(c => Dentro(c, menor, maior)).ToArray())
            if (PedirReparo(c) is not null) total++;
        foreach (var posto in _postos.Where(p => p.Dano > 0f && p.Principal is null).ToArray())
            if (posto.Celulas().Any(p => Dentro(p.Celula, menor, maior)) && PedirReparo(posto.Canto) is not null) total++;
        return total;
    }

    private Posto? PostoEmReparo(Celula c) => _postos.Find(p => p.Dano > 0f && p.Principal is null && p.Canto == c);

    /// <summary>As células do que está sendo consertado: ninguém trabalha de dentro delas.</summary>
    public IReadOnlyList<Celula> CelulasDoReparo(Tarefa tarefa) =>
        PostoEmReparo(tarefa.Destino) is { } posto ? [.. posto.Celulas().Select(p => p.Celula)] : Conjunto(tarefa.Destino);

    /// <summary>Quanto falta consertar, de 0 (inteiro) a 1 (quase caindo).</summary>
    private float Estrago(Tarefa tarefa)
    {
        if (PostoEmReparo(tarefa.Destino) is { } posto) return Math.Clamp(posto.Dano / (posto.Tipo.Porta?.Resistencia ?? ResistenciaDePosto), 0f, 1f);
        if (!_navegacao.Cheio(tarefa.Destino.X, tarefa.Destino.Y, tarefa.Destino.Z)) return 0f;
        var dano = 0f;
        foreach (var c in Conjunto(tarefa.Destino)) dano += _danos.GetValueOrDefault(c);
        return dano <= 0f ? 0f : Math.Clamp(dano / ((TipoEm(tarefa.Destino)?.Dureza ?? 1f) * ResistenciaPorDureza), 0.01f, 1f);
    }

    private void Consertar(Tarefa tarefa)
    {
        if (PostoEmReparo(tarefa.Destino) is { } posto) posto.Dano = 0f;
        else foreach (var c in Conjunto(tarefa.Destino)) _danos.Remove(c);
        Encerrar(tarefa);
    }

    /// <summary>A marca cujo alvo caiu, ou já não está estragado, some.</summary>
    private void EsquecerReparosPerdidos()
    {
        for (var i = _tarefas.Count - 1; i >= 0; i--)
            if (_tarefas[i] is { Tipo: TipoTarefa.Reparar, Estado: not EstadoTarefa.Concluida } t && Estrago(t) <= 0f) Cancelar(t);
    }
}
