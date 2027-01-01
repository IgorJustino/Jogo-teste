using System.Numerics;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>Peças a construir e os blocos comuns que faltam embaixo delas. Motivo diz por que não dá, se não der.</summary>
public sealed record PlanoDePecas(IReadOnlyList<Peca> Pecas, IReadOnlyList<Celula> Base, Motivo Motivo, IReadOnlyList<Peca>? Recusadas = null);

// Peças de construção: o que vale para uma célula delas vale para a peça inteira.
public sealed partial class Colonia
{
    /// <summary>Põe uma peça pronta no mapa. Se não couber, nada muda e o motivo diz por quê.</summary>
    internal Motivo ColocarPeca(string forma, string material, Celula ancora, int rot = 0, bool espelho = false)
    {
        var peca = new Peca(_proximoId, _catalogos!.Formas[forma], _catalogos.Blocos.IndiceDe(material), ancora, rot, espelho);
        if (!Mundo.Cabe(peca)) return Motivo.NaoCabe;
        _proximoId++;
        Mundo.Colocar(peca);
        return Motivo.Nenhum;
    }

    // ---- Marcar e construir ----

    private const int LadoMaximoDoPlano = 40;

    /// <summary>
    /// O que nasce de um arrasto com uma peça na mão: uma fila dela na direção em que o arrasto foi maior.
    /// Escadas arrastadas no sentido da subida viram um lance, um bloco mais alto a cada passo. O vão até o chão
    /// é preenchido com blocos comuns. Nada muda no mapa; serve para a prévia e para o pedido.
    /// </summary>
    public PlanoDePecas Planejar(string forma, Celula inicio, Celula fim, int rot = 0, bool espelho = false)
    {
        var tipo = _catalogos!.Formas[forma];
        if (tipo.Fina is not null) return PlanejarFinas(tipo, inicio, fim, rot);
        if (tipo.Viga is { } familia) return PlanejarVigas(familia, inicio, fim, Rumos[rot]);
        var material = _catalogos.Blocos.IndiceDe(tipo.Material ?? PedraTalhada);
        var modelo = new Peca(0, tipo, material, inicio, rot, espelho);
        int dx = fim.X - inicio.X, dz = fim.Z - inicio.Z;
        var emX = Math.Abs(dx) >= Math.Abs(dz);
        var (sentido, tamanho) = (Math.Sign(emX ? dx : dz), emX
            ? modelo.Celulas.Max(c => c.X) - modelo.Celulas.Min(c => c.X) + 1
            : modelo.Celulas.Max(c => c.Z) - modelo.Celulas.Min(c => c.Z) + 1);
        var total = Math.Min(Math.Abs(emX ? dx : dz), LadoMaximoDoPlano - 1) / tamanho + 1;
        var (px, pz) = emX ? (sentido * tamanho, 0) : (0, sentido * tamanho);
        var sobe = tipo.EscadaReta && modelo.Subida is { } s ? Math.Sign(s.X * px + s.Z * pz) : 0;

        // O lance parte do chão na ponta mais baixa, esteja ela no começo ou no fim do arrasto.
        var pe = inicio.Y;
        if (sobe < 0)
        {
            int x = inicio.X + px * (total - 1), z = inicio.Z + pz * (total - 1);
            while (pe > 1 && !_navegacao.Cheio(x, pe - 1, z)) pe--;
            while (_navegacao.Cheio(x, pe, z)) pe++;
        }

        var (pecas, fundacao, ocupadas, motivo) = (new List<Peca>(), new List<Celula>(), new HashSet<Celula>(), Motivo.Nenhum);
        for (var i = 0; i < total; i++)
        {
            var y = sobe == 0 ? inicio.Y : pe + (sobe > 0 ? i : total - 1 - i);
            var peca = new Peca(0, tipo, material, new Celula(inicio.X + px * i, y, inicio.Z + pz * i), rot, espelho);
            pecas.Add(peca);
            ocupadas.UnionWith(peca.Celulas);
            if (motivo == Motivo.Nenhum) motivo = Conferir(peca);
        }
        foreach (var peca in pecas)
        {
            // Quem se segura pelos lados fica em balanço; blocos embaixo, só no lance de escada ou no que cairia.
            if (sobe == 0 && TemApoio(peca, ocupadas)) continue;
            foreach (var parte in peca.Celulas)
            // Só se enche o vão embaixo de uma face de baixo cheia: a curva do arco e a mão-francesa ficam no ar.
            if (peca.FechaPara(parte, 0, -1, 0))
            for (var c = parte with { Y = parte.Y - 1 }; c.Y >= 1 && Mundo.Contem(c.X, c.Y, c.Z) && !_navegacao.Cheio(c.X, c.Y, c.Z) && ocupadas.Add(c); c = c with { Y = c.Y - 1 })
            {
                // O que já está marcado para construir serve de base do mesmo jeito.
                if (ConstruirEm(c) is not null) continue;
                fundacao.Add(c);
                if (motivo == Motivo.Nenhum && Tomado(c)) motivo = Motivo.DestinoOcupado;
            }
        }
        return new PlanoDePecas(pecas, fundacao, motivo);
    }

    /// <summary>
    /// A peça se sustenta contando o que já está marcado e o resto do mesmo arrasto? Anda pelos lados, até o
    /// alcance do balanço, atrás de um bloco firme ou de uma coluna que chegue ao chão.
    /// </summary>
    private bool TemApoio(Peca peca, HashSet<Celula> plano)
    {
        bool Previsto(Celula c) => plano.Contains(c) || ConstruirEm(c) is not null;

        foreach (var parte in peca.Celulas)
        {
            var vistas = new HashSet<Celula> { parte };
            var fila = new Queue<(Celula Celula, int Passos)>([(parte, 0)]);
            var firme = false;
            while (!firme && fila.TryDequeue(out var aqui))
            {
                var baixo = aqui.Celula with { Y = aqui.Celula.Y - 1 };
                while (baixo.Y >= 0 && Previsto(baixo) && !_navegacao.Cheio(baixo.X, baixo.Y, baixo.Z)) baixo = baixo with { Y = baixo.Y - 1 };
                if (baixo.Y < 0 || _navegacao.Cheio(baixo.X, baixo.Y, baixo.Z))
                {
                    firme = aqui.Passos + (baixo.Y < 0 ? 0 : _estabilidade.Distancia(baixo.X, baixo.Y, baixo.Z)) <= Estabilidade.Alcance;
                    if (firme) break;
                }
                foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
                {
                    var lado = aqui.Celula with { X = aqui.Celula.X + dx, Z = aqui.Celula.Z + dz };
                    if (!vistas.Add(lado)) continue;
                    if (_navegacao.Cheio(lado.X, lado.Y, lado.Z))
                        firme |= aqui.Passos + 1 + _estabilidade.Distancia(lado.X, lado.Y, lado.Z) <= Estabilidade.Alcance;
                    else if (Previsto(lado) && aqui.Passos < Estabilidade.Alcance) fila.Enqueue((lado, aqui.Passos + 1));
                }
            }
            if (!firme) return false;
        }
        return true;
    }

    /// <summary>Marca o plano inteiro para construção, ou nada, se uma parte dele não couber.</summary>
    public Motivo Pedir(PlanoDePecas plano)
    {
        if (plano.Pecas.Count == 0 && plano.Motivo != Motivo.Nenhum) return plano.Motivo;
        // O mapa pode ter mudado desde a prévia.
        foreach (var peca in plano.Pecas)
            if (Conferir(peca) is not Motivo.Nenhum and var motivo) return motivo;
        if (plano.Base.Any(c => _navegacao.Cheio(c.X, c.Y, c.Z) || Tomado(c))) return Motivo.DestinoOcupado;

        foreach (var c in plano.Base) PedirConstruir(c);
        foreach (var peca in plano.Pecas)
        {
            if (peca.Forma.Cubo)
            {
                PedirConstruir(peca.Ancora);
                continue;
            }
            if (EhFina(peca))
            {
                var fina = new Peca(_proximoId++, peca.Forma, peca.Material, peca.Ancora, peca.Rot);
                _obrasFinas.Add(Borda.De(fina), Registrar(TipoTarefa.Construir, peca.Ancora, null, null, descricao: peca.Forma.Nome.ToLowerInvariant(), peca: fina));
                continue;
            }
            // Só sobraram colheitas que a colônia marcou sozinha; o pedido do jogador toma o lugar delas.
            foreach (var c in peca.Celulas)
                if (_obras.GetValueOrDefault(c) is { } automatica) Cancelar(automatica);
            var nova = new Peca(_proximoId++, peca.Forma, peca.Material, peca.Ancora, peca.Rot, peca.Espelho);
            var tarefa = Registrar(TipoTarefa.Construir, peca.Ancora, null, null, descricao: peca.Forma.Nome.ToLowerInvariant(), peca: nova);
            foreach (var c in nova.Celulas) _obras.Add(c, tarefa);
        }
        return Motivo.Nenhum;
    }

    private Motivo Conferir(Peca peca)
    {
        if (EhFina(peca)) return ConferirFina(peca);
        if (!Mundo.Cabe(peca)) return Motivo.NaoCabe;
        if (peca.Celulas.Any(Tomado)) return Motivo.DestinoOcupado;
        foreach (var c in peca.Celulas)
        {
            if (AmeiaEm(c with { Y = c.Y - 1 })) return Motivo.NadaEmCima;
            var acima = c with { Y = c.Y + 1 };
            if (peca.Forma.Ameia is not null && (_navegacao.Cheio(acima.X, acima.Y, acima.Z) || ConstruirEm(acima) is not null)) return Motivo.NadaEmCima;
        }
        if (peca.Presa is { } presa)
        {
            var c = peca.Ancora;
            if (!FechaPara(new Celula(c.X + presa.X, c.Y, c.Z + presa.Z), -presa.X, -presa.Z)) return Motivo.SemMuroAtras;
        }
        return Motivo.Nenhum;
    }

    /// <summary>Há uma ameia, de pé ou marcada para construir, nesta célula?</summary>
    private bool AmeiaEm(Celula c) => Mundo.PecaEm(c)?.Forma.Ameia is not null || ConstruirEm(c)?.Peca?.Forma.Ameia is not null;

    /// <summary>A célula tem, ou vai ter, uma face cheia virada para o lado (x, z)? Cubo e terreno fecham todas.</summary>
    private bool FechaPara(Celula c, int x, int z)
    {
        if (ConstruirEm(c) is { } obra) return obra.Peca?.FechaPara(c, x, 0, z) ?? true;
        if (!_navegacao.Cheio(c.X, c.Y, c.Z)) return false;
        return Mundo.PecaEm(c)?.FechaPara(c, x, 0, z) ?? true;
    }

    /// <summary>Lugar livre no mapa, mas já em uso por um posto, uma ponte ou outra ordem do jogador.</summary>
    private bool Tomado(Celula c) =>
        _lugares.ContainsKey(c) || NoTrilho(c) || NoTrilho(c with { Y = c.Y - 1 }) || _navegacao.TemPonte(c) || _navegacao.TemPonte(c with { Y = c.Y - 1 }) ||
        _postos.Exists(p => p.NoVao(c)) || _obras.GetValueOrDefault(c) is { Automatica: false };

    /// <summary>Há um bloco ou uma peça marcada para construir aqui? Outra pode ser marcada em cima.</summary>
    public bool Marcado(Celula c) => ConstruirEm(c) is not null;

    private Tarefa? ConstruirEm(Celula c) => _obras.GetValueOrDefault(c) is { Tipo: TipoTarefa.Construir } obra ? obra : null;

    /// <summary>Falta construir algo logo abaixo de alguma parte da peça.</summary>
    private bool EsperaEmbaixo(Tarefa tarefa, Peca peca)
    {
        for (var i = 0; i < peca.Celulas.Count; i++)
            if (ConstruirEm(peca.Celulas[i] with { Y = peca.Celulas[i].Y - 1 }) is { } outra && outra != tarefa) return true;
        return false;
    }

    /// <summary>A peça ficaria de pé? O apoio de fora entra pelas faces cheias dela e passa de uma parte às outras como entre blocos comuns.</summary>
    private bool Sustenta(Peca peca)
    {
        var partes = peca.Celulas;
        Span<int> distancias = stackalloc int[partes.Count];
        for (var i = 0; i < partes.Count; i++) distancias[i] = _estabilidade.DistanciaSe(partes[i].X, partes[i].Y, partes[i].Z, peca);
        for (var passo = 1; passo < partes.Count; passo++)
        for (var i = 0; i < partes.Count; i++)
        for (var j = 0; j < partes.Count; j++)
        {
            Celula a = partes[i], b = partes[j];
            if (a.X == b.X && a.Z == b.Z && a.Y == b.Y + 1) distancias[i] = Math.Min(distancias[i], distancias[j]);
            else if (a.Y == b.Y && Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z) == 1) distancias[i] = Math.Min(distancias[i], distancias[j] + 1);
        }
        foreach (var distancia in distancias)
            if (distancia > Estabilidade.Alcance) return false;
        return true;
    }

    /// <summary>Chegou um bloco. A peça só aparece no mapa, inteira, quando chega o último.</summary>
    private void TerminarPeca(Gelmo gelmo, Tarefa tarefa, Peca peca)
    {
        if (EhFina(peca))
        {
            TerminarFina(gelmo, tarefa, peca);
            return;
        }
        var ultimo = tarefa.Entregues + 1 >= peca.Forma.Custo;
        // Quem veio com uma pilha de tábuas gasta uma e segue com o resto.
        if (ultimo && !Mundo.Cabe(peca))
        {
            Bloquear(tarefa, Motivo.DestinoOcupado);
            return;
        }
        if (ultimo && !Sustenta(peca))
        {
            Bloquear(tarefa, Motivo.SemApoio);
            return;
        }
        GastarUm(gelmo, tarefa);
        if (!ultimo)
        {
            tarefa.Entregues++;
            // Volta ao quadro para alguém trazer o próximo.
            Soltar(tarefa, EstadoTarefa.Livre);
            return;
        }
        tarefa.Entregues = 0;
        Encerrar(tarefa);
        foreach (var c in peca.Celulas)
        {
            TirarPlanta(c);
            for (var y = c.Y - 1; y <= c.Y; y++) TirarEscada(c with { Y = y });
        }
        Mundo.Colocar(peca);
    }

    private void GastarUm(Gelmo gelmo, Tarefa tarefa)
    {
        var usado = gelmo.Item!;
        if (--usado.Quantidade == 0)
        {
            gelmo.Item = null;
            _itens.Remove(usado);
        }
        else tarefa.Item = null;
    }

    /// <summary>
    /// Altura dos pés para desenhar quem anda. A simulação vai de centro a centro das células; na escada
    /// de pedra, o caminho é uma rampa que começa e termina nas bordas dela.
    /// </summary>
    public float AlturaDosPes(Gelmo gelmo, Vector3 posicao) =>
        gelmo.Caindo || gelmo.Voando ? posicao.Y : AlturaDosPes(gelmo.Celula, gelmo.Passo < gelmo.Caminho.Count ? gelmo.Caminho[gelmo.Passo] : null, posicao);

    public float AlturaDosPes(Oco oco, Vector3 posicao) => oco.InicioDaQueda is not null ? posicao.Y :
        AlturaDosPes(oco.Celula, oco.Passo < oco.Rota.Count ? oco.Rota[oco.Passo] : null, posicao);

    internal float AlturaDosPes(Celula onde, Celula? proxima, Vector3 posicao)
    {
        var sobe = Mundo.SubidaSob(onde);
        // Em cima do piso fino, os pés ficam sobre a espessura dele.
        if (sobe is null && (proxima is not { } destino || Mundo.SubidaSob(destino) is null)) return Mundo.TemPiso(onde) ? posicao.Y + 0.09f : posicao.Y;
        var c = proxima is { } p && p.X == (int)posicao.X && p.Z == (int)posicao.Z ? p : onde;
        if (Mundo.SubidaSob(c) is not { } s) return c.Y;
        var avanco = 0.5f + (posicao.X - c.X - 0.5f) * s.X + (posicao.Z - c.Z - 0.5f) * s.Z;
        // Um pouco acima da rampa, para os pés não entrarem nos degraus.
        return c.Y - 1 + Math.Clamp(Math.Min(avanco * 1.5f, avanco + 0.125f), 0f, 1f);
    }

    // ---- Tirar ----

    /// <summary>Quanto cada bloco danificado já perdeu, de 0 a 1. Na peça, todas as células mostram o mesmo.</summary>
    public IEnumerable<(Celula Celula, float Dano)> Rachaduras()
    {
        foreach (var (c, dano) in _danos)
        {
            // Plantas também levam golpes, mas não racham.
            if (TipoEm(c) is not { } tipo) continue;
            var fracao = dano / (tipo.Dureza * ResistenciaPorDureza);
            if (Mundo.PecaEm(c) is not { } peca) yield return (c, fracao);
            else foreach (var parte in peca.Celulas) yield return (parte, fracao);
        }
    }

    /// <summary>A peça que uma ordem de cavar vai tirar; null no bloco comum e nas outras ordens.</summary>
    public Peca? PecaCavada(Tarefa tarefa) => tarefa.Tipo == TipoTarefa.Cavar ? Mundo.PecaEm(tarefa.Destino) : null;

    /// <summary>As células que saem junto com esta: a peça toda, ou só ela.</summary>
    private IReadOnlyList<Celula> Conjunto(Celula c) => Mundo.PecaEm(c)?.Celulas ?? [c];

    /// <summary>A ordem de cavar marcada em qualquer parte do bloco ou da peça.</summary>
    private Tarefa? CavarEm(Celula c)
    {
        if (Mundo.PecaEm(c) is not { } peca) return _obras.GetValueOrDefault(c) is { Tipo: TipoTarefa.Cavar } cavar ? cavar : null;
        foreach (var parte in peca.Celulas)
            if (_obras.GetValueOrDefault(parte) is { Tipo: TipoTarefa.Cavar } daPeca) return daPeca;
        return null;
    }

    /// <summary>Tira do mapa o bloco, ou a peça inteira, e deixa o material no chão.</summary>
    private void Desmanchar(Celula c)
    {
        var bloco = Mundo.Obter(c.X, c.Y, c.Z);
        if (CavarEm(c) is { } cavar) Encerrar(cavar);
        foreach (var parte in Conjunto(c)) TirarPlanta(parte with { Y = parte.Y + 1 });
        var peca = Mundo.PecaEm(c);
        if (peca is null) Mundo.Definir(c.X, c.Y, c.Z, CatalogoBlocos.Ar);
        else Mundo.Tirar(peca);
        SoltarMaterial(bloco, c, peca?.Forma.Custo ?? 1);
    }
}
