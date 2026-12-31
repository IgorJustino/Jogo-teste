using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>O que cavar para um túnel ficar como o molde. Pilares são os blocos deixados no meio porque o teto cairia sem eles.</summary>
public sealed record PlanoDeTunel(Tunel Molde, IReadOnlyList<Celula> Cavar, IReadOnlyList<(Celula Lugar, int Rot)> Escada, IReadOnlyList<Celula> Pilares, Motivo Motivo)
{
    public int Blocos => Cavar.Count + Escada.Count;
}

// Túneis: corredores que entram na rocha, com ramais e rampas de degraus de terra.
public sealed partial class Colonia
{
    /// <summary>Planeja o túnel sem marcar nada. O que já era do molde antigo não se mexe: o jogador pode ter construído lá dentro.</summary>
    public PlanoDeTunel PlanejarTunel(Tunel tunel, Tunel? antigo = null)
    {
        var celulas = tunel.Celulas();
        var antigas = antigo?.Celulas();
        var (cavar, escada) = (new HashSet<Celula>(), new Dictionary<Celula, int>());
        foreach (var (c, (_, _, rot)) in celulas)
        {
            if (c.X < 1 || c.Z < 1 || c.X > Mundo.Largura - 2 || c.Z > Mundo.Profundidade - 2 || c.Y < 1 || c.Y >= Mundo.Altura) return new(tunel, [], [], [], Motivo.DestinoInvalido);
            if (!_navegacao.Cheio(c.X, c.Y, c.Z) || (antigas?.ContainsKey(c) == true && CavarEm(c) is null)) continue;
            if (rot is { } giro) escada.Add(c, giro);
            else cavar.Add(c);
        }

        var pilares = new List<Celula>();
        var motivo = Escorar(cavar, escada, pilares) ? OcupadoPorPosto(c => cavar.Contains(c) || escada.ContainsKey(c)) ? Motivo.DestinoOcupado : Motivo.Nenhum : Motivo.SemApoio;
        return new(tunel, [.. cavar], [.. escada.Select(e => (e.Key, e.Value))], pilares, motivo);
    }

    /// <summary>Um posto está no lugar do que sairia, ou em cima dele.</summary>
    private bool OcupadoPorPosto(Func<Celula, bool> sai)
    {
        foreach (var p in _postos)
            for (var x = p.Canto.X; x < p.Canto.X + p.Largura; x++)
            for (var z = p.Canto.Z; z < p.Canto.Z + p.Profundidade; z++)
                if (sai(new(x, p.Canto.Y - 1, z)) || sai(new(x, p.Canto.Y, z))) return true;
        return false;
    }

    /// <summary>
    /// Num cruzamento, o meio do teto fica longe demais das paredes. Deixa ali uma coluna de rocha, a que segurar mais, até nada ficar solto.
    /// Devolve false se não sobrou rocha para isso.
    /// </summary>
    private bool Escorar(HashSet<Celula> cavar, Dictionary<Celula, int> escada, List<Celula> pilares)
    {
        var tetos = new List<Celula>();
        foreach (var c in cavar)
        {
            var acima = c with { Y = c.Y + 1 };
            if (!cavar.Contains(acima) && _navegacao.Cheio(acima.X, acima.Y, acima.Z)) tetos.Add(acima);
        }
        var soltos = tetos.FindAll(t => !Firme(t));
        while (soltos.Count > 0)
        {
            (Celula Topo, int Sobram, float Longe) melhor = (default, soltos.Count, 0);
            var (mx, mz) = (soltos.Average(s => (float)s.X), soltos.Average(s => (float)s.Z));
            var vistas = new HashSet<Celula>();
            foreach (var solto in soltos)
                for (var dz = -Estabilidade.Alcance; dz <= Estabilidade.Alcance; dz++)
                for (var dx = -Estabilidade.Alcance; dx <= Estabilidade.Alcance; dx++)
                {
                    var topo = new Celula(solto.X + dx, solto.Y - 1, solto.Z + dz);
                    if (!vistas.Add(topo) || Coluna(topo) is not { } coluna) continue;
                    cavar.ExceptWith(coluna);
                    var sobram = soltos.Count(s => !Firme(s));
                    cavar.UnionWith(coluna);
                    var longe = MathF.Abs(topo.X - mx) + MathF.Abs(topo.Z - mz);
                    if (sobram < melhor.Sobram || (sobram == melhor.Sobram && sobram < soltos.Count && longe < melhor.Longe)) melhor = (topo, sobram, longe);
                }
            if (melhor.Sobram == soltos.Count) return false;
            var pilar = Coluna(melhor.Topo)!;
            cavar.ExceptWith(pilar);
            pilares.AddRange(pilar);
            soltos.RemoveAll(Firme);
        }
        return true;

        // A coluna inteira, do teto ao piso. Só serve se nada dela já foi cavado e se não corta uma escada.
        List<Celula>? Coluna(Celula topo)
        {
            var coluna = new List<Celula>();
            var c = topo;
            for (; cavar.Contains(c); c = c with { Y = c.Y - 1 }) coluna.Add(c);
            return coluna.Count >= Tunel.Altura && _navegacao.Cheio(c.X, c.Y, c.Z) && !escada.ContainsKey(c) ? coluna : null;
        }

        // O mesmo balanço da Estabilidade, com o que será cavado já fora do lugar.
        bool Firme(Celula teto)
        {
            var (vistas, fila) = (new HashSet<Celula> { teto }, new Queue<(Celula, int)>([(teto, 0)]));
            while (fila.TryDequeue(out var atual))
            {
                var (c, passos) = atual;
                if (Fica(c with { Y = c.Y - 1 })) return true;
                if (passos == Estabilidade.Alcance) continue;
                foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
                {
                    var lado = new Celula(c.X + dx, c.Y, c.Z + dz);
                    if (Fica(lado) && vistas.Add(lado)) fila.Enqueue((lado, passos + 1));
                }
            }
            return false;
        }

        // Um degrau não segura nada em cima.
        bool Fica(Celula c) => _navegacao.Cheio(c.X, c.Y, c.Z) && !cavar.Contains(c) && !escada.ContainsKey(c);
    }

    /// <summary>Marca o túnel. Sem setor, cria um para ele; com um, aumenta o que ele já tinha.</summary>
    public int PedirTunel(PlanoDeTunel plano, Setor? setor = null)
    {
        if (plano.Motivo != Motivo.Nenhum) return 0;
        return MarcarMolde(TipoSetor.Mineracao, "Túnel", plano.Molde, setor, () =>
        {
            foreach (var c in plano.Cavar.Concat(plano.Escada.Select(e => e.Lugar)))
            {
                PedirColeta(c with { Y = c.Y + 1 });
                PedirCavar(c);
            }
            foreach (var (c, rot) in plano.Escada)
                if (CavarEm(c) is { } degrau) degrau.Degrau = rot;
        });
    }

    /// <summary>O que for marcado agora entra no setor do molde, criado se ainda não houver. Devolve quantas ordens de cavar nasceram.</summary>
    private int MarcarMolde(TipoSetor tipo, string nome, Molde molde, Setor? setor, Action marcar)
    {
        var antes = _obras.Values.Count(t => t.Tipo == TipoTarefa.Cavar);
        var novo = setor is null || !_setores.Contains(setor);
        if (novo) setor = NovoSetor(tipo, nome);
        _marcandoEm = setor;
        marcar();
        _marcandoEm = null;
        var total = _obras.Values.Count(t => t.Tipo == TipoTarefa.Cavar) - antes;
        if (novo && total <= 0)
        {
            _setores.Remove(setor!);
            return 0;
        }
        setor!.Molde = molde;
        _ativos[(int)tipo] = setor;
        SituarNoTunel(setor);
        return Math.Max(total, 0);
    }

    /// <summary>Diz a cada ordem de cavar do túnel em que trecho e fatia ela está: a frente avança fatia por fatia.</summary>
    private void SituarNoTunel(Setor setor)
    {
        if (setor.Molde is not Tunel tunel) return;
        var celulas = tunel.Celulas();
        foreach (var tarefa in _tarefas)
            if (tarefa.Setor == setor && tarefa.Tipo == TipoTarefa.Cavar && celulas.TryGetValue(tarefa.Destino, out var onde)) (tarefa.Ramo, tarefa.Fatia) = (onde.Trecho + 1, onde.Fatia);
        _mudouOQueCavar = true;
    }
}
