using System.Numerics;
using Simulacao.Conteudo;

namespace Simulacao.Colonia;

/// <summary>Uma flecha no ar. Ela já saiu certeira: acerta quando Falta chega a zero, a menos que o alvo caia antes.</summary>
public sealed class FlechaNoAr
{
    public required string Tipo { get; init; }
    public required Vector3 De { get; init; }
    public required Oco Alvo { get; init; }
    public required float Dano { get; init; }
    /// <summary>Até quantos blocos atrás do alvo ela ainda acerta outro, com metade da força.</summary>
    public float Atravessa { get; init; }
    /// <summary>Tiro de sentinela: voa reto, e o Tipo é o do posto.</summary>
    public bool Faisca { get; init; }
    /// <summary>Segundos de voo, do arco ao alvo.</summary>
    public required float Voo { get; init; }
    public float Falta { get; internal set; }

    /// <summary>Onde ela está, numa curva leve, daqui a <paramref name="depois"/> segundos.</summary>
    public Vector3 Em(float depois)
    {
        var t = Math.Clamp(1f - (Falta - depois) / Voo, 0f, 1f);
        return Vector3.Lerp(De, Colonia.PeitoDe(Alvo), t) + new Vector3(0f, (Faisca ? 0f : Voo) * 1.6f * t * (1f - t), 0f);
    }
}

// Quem atira: escolhe o alvo, confere se o vê, atira de onde está, guarda o lugar dele e busca as próprias flechas.
public sealed partial class Colonia
{
    private const float VelocidadeDaFlecha = 24f;
    private const float AlturaDoOlho = 1.5f;
    private const float MaximoPelaAltura = 6f;
    // Ninguém vai buscar flechas com um Oco a esta distância delas.
    private const float PerigoPertoDasFlechas = 8f;
    private const double EntreBuscasDeFlecha = 5;

    private readonly List<FlechaNoAr> _flechas = [];
    public IReadOnlyList<FlechaNoAr> Flechas => _flechas;

    /// <summary>Um Gelmo soltou a corda, ou uma sentinela atirou, neste ponto.</summary>
    public event Action<Vector3>? Atirou;

    internal static Vector3 PeitoDe(Oco oco) => oco.Posicao + new Vector3(0f, 0.55f * oco.Tipo.Altura, 0f);
    private static Vector3 OlhoDe(Gelmo gelmo) => gelmo.Posicao + new Vector3(0f, AlturaDoOlho, 0f);

    /// <summary>A arma de tiro que ele veste, ou null.</summary>
    public Tiro? TiroDe(Gelmo gelmo)
    {
        foreach (var item in gelmo._equipamentos.Values)
            if (_tiposDeItem![item.Tipo].Equipamento!.Tiro is { } tiro) return tiro;
        return null;
    }

    /// <summary>Alcance contra este Oco: cada bloco acima dele soma um, até seis.</summary>
    private static float Alcance(Gelmo gelmo, Tiro tiro, Oco oco) => tiro.Alcance + Math.Clamp(gelmo.Posicao.Y - oco.Posicao.Y, 0f, MaximoPelaAltura);

    private static float NoPlano(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    private bool PodeAcertar(Gelmo gelmo, Tiro tiro, Oco oco) => NoPlano(gelmo.Posicao, oco.Posicao) <= Alcance(gelmo, tiro, oco) && Ve(gelmo, oco);

    /// <summary>
    /// Uma linha reta do olho ao peito, célula por célula. Bloco e porta tapam; planta, posto e outro Gelmo, não.
    /// A ameia encostada em quem atira também não: ele atira por cima dela. Nem a beira do piso: ele se debruça para acertar quem está embaixo.
    /// </summary>
    private bool Ve(Gelmo gelmo, Oco oco) => LinhaLivre(OlhoDe(gelmo), PeitoDe(oco), gelmo.Celula);

    private bool LinhaLivre(Vector3 de, Vector3 ate, Celula? quem = null)
    {
        var rumo = ate - de;
        int x = (int)MathF.Floor(de.X), y = (int)MathF.Floor(de.Y), z = (int)MathF.Floor(de.Z);
        int fx = (int)MathF.Floor(ate.X), fy = (int)MathF.Floor(ate.Y), fz = (int)MathF.Floor(ate.Z);
        int sx = Math.Sign(rumo.X), sy = Math.Sign(rumo.Y), sz = Math.Sign(rumo.Z);
        static float Passo(float r) => r == 0f ? float.PositiveInfinity : Math.Abs(1f / r);
        static float Primeiro(float p, float r) => r == 0f ? float.PositiveInfinity : (r > 0f ? MathF.Floor(p) + 1f - p : p - MathF.Floor(p)) / Math.Abs(r);
        var (px, py, pz) = (Passo(rumo.X), Passo(rumo.Y), Passo(rumo.Z));
        var (tx, ty, tz) = (Primeiro(de.X, rumo.X), Primeiro(de.Y, rumo.Y), Primeiro(de.Z, rumo.Z));
        for (var restam = Math.Abs(fx - x) + Math.Abs(fy - y) + Math.Abs(fz - z); restam > 0; restam--)
        {
            if (tx <= ty && tx <= tz) (x, tx) = (x + sx, tx + px);
            else if (ty <= tz) (y, ty) = (y + sy, ty + py);
            else (z, tz) = (z + sz, tz + pz);
            var c = new Celula(x, y, z);
            if (TemPortaEm(c)) return false;
            if (!_navegacao.Cheio(x, y, z)) continue;
            if (quem is { } pes && Math.Abs(x - pes.X) <= 1 && Math.Abs(z - pes.Z) <= 1 && (y == pes.Y - 1 || Mundo.PecaEm(c)?.Forma.Ameia is not null)) continue;
            return false;
        }
        return true;
    }

    private bool TemPortaEm(Celula c)
    {
        if (_portas.Count == 0) return false;
        for (var abaixo = 0; abaixo < 4; abaixo++)
            if (_portas.TryGetValue(c with { Y = c.Y - abaixo }, out var porta) && abaixo < porta.Tipo.Porta!.Altura) return true;
        return false;
    }

    /// <summary>As flechas que já voam para ele bastam para derrubá-lo.</summary>
    private bool JaVaiCair(Oco oco)
    {
        var dano = 0f;
        foreach (var flecha in _flechas)
            if (flecha.Alvo == oco) dano += flecha.Dano;
        return dano >= oco.Vida;
    }

    /// <summary>Primeiro quem mexe no Coração, depois o mais perto. Quem já vai cair fica por último.</summary>
    private Oco? EscolherAlvo(Gelmo gelmo, Tiro tiro)
    {
        Oco? melhor = null;
        var menor = float.MaxValue;
        foreach (var oco in _ocos)
        {
            var distancia = NoPlano(gelmo.Posicao, oco.Posicao);
            var ordem = distancia + (oco.ComCoracao || oco.Arrancando ? 0f : 1000f);
            if (ordem < menor && JaVaiCair(oco)) ordem += 10000f;
            if (ordem < menor && PodeAcertar(gelmo, tiro, oco)) (melhor, menor) = (oco, ordem);
        }
        return melhor;
    }

    /// <summary>
    /// A vez de quem tem arma de tiro. True: está atirando. False: não luta agora, e pode buscar flechas ou voltar ao lugar.
    /// Null: vale a luta comum, de perto ou para chegar mais perto.
    /// </summary>
    private bool? Atirar(Gelmo gelmo, Tiro tiro)
    {
        gelmo.Atirando = false;
        if (_ocos.Count == 0)
        {
            PararDeLutar(gelmo);
            return null;
        }
        if (gelmo.Inimigo is null && (gelmo.Ferido || gelmo.Tarefa is { Dono: not null, Automatica: false } && !Avancando(gelmo))) return null;

        // Encostado, ele larga o tiro e se defende.
        if (gelmo.Inimigo is not { } atual || !AoAlcance(gelmo.Celula, atual))
            foreach (var oco in _ocos)
                if (AoAlcance(gelmo.Celula, oco))
                {
                    Mirar(gelmo, oco);
                    gelmo.Golpe = 0f;
                    break;
                }
        if (gelmo.Inimigo is { } colado && _ocos.Contains(colado) && AoAlcance(gelmo.Celula, colado)) return null;

        // Com uma flecha sem fim, a aljava vazia não o tira da luta: as especiais são um bônus.
        var semFlecha = gelmo.Flechas == 0 && _tiposDeItem!.FlechaSemFim is null;
        if (gelmo.Tarefa?.Tipo == TipoTarefa.Encher && semFlecha) return Esperar(gelmo);
        if (semFlecha)
        {
            if (Agora >= gelmo.ProximaFlecha)
            {
                if (AcharFlechas(gelmo) is not null) return Esperar(gelmo);
                gelmo.ProximaFlecha = Agora + EntreBuscasDeFlecha;
            }
            return gelmo.Guarda is null ? null : Esperar(gelmo);
        }
        if (gelmo.Guarda is { } lugar && gelmo.Celula != lugar && !gelmo.LutaOrdenada && (gelmo.Tarefa?.Tipo == TipoTarefa.Ir || Agora >= gelmo.ProximaVolta)) return Esperar(gelmo);

        var ordenado = gelmo.LutaOrdenada && gelmo.Inimigo is { } pedido && _ocos.Contains(pedido) ? pedido : null;
        if (ordenado is null && PosturaAgora(gelmo) == Postura.SemAtirar) return Esperar(gelmo);
        var alvo = ordenado ?? gelmo.Inimigo;
        var perdeu = alvo is null || !_ocos.Contains(alvo) || !PodeAcertar(gelmo, tiro, alvo) || (ordenado is null && JaVaiCair(alvo));
        if (perdeu && ordenado is null)
        {
            // Quem está sem alvo olha em volta 5 vezes por segundo; quem acabou de perder o seu, na hora.
            alvo = gelmo.Trabalho > 0f || (_tick + gelmo.Id) % 4 == 0 ? EscolherAlvo(gelmo, tiro) : null;
            perdeu = alvo is null;
        }
        if (!perdeu)
        {
            if (gelmo.Inimigo != alvo) Mirar(gelmo, alvo!);
            if (gelmo.Caminho.Count > 0 || gelmo.Busca != EstadoBusca.Nenhuma) LimparCaminho(gelmo);
            (gelmo.AvisoDoTiro, gelmo.Atirando) = (Motivo.Nenhum, true);
            gelmo.Trabalho = DuracaoDoTick;
            gelmo.Golpe = Math.Min(tiro.Intervalo, gelmo.Golpe + DuracaoDoTick * Ritmo(gelmo));
            if (gelmo.Golpe < tiro.Intervalo || JaVaiCair(alvo!)) return true;
            gelmo.Golpe = 0f;
            Soltar(gelmo, tiro, alvo!);
            return true;
        }

        if (ordenado is null && gelmo.Guarda is not null)
        {
            if ((_tick + gelmo.Id) % 4 == 0) gelmo.AvisoDoTiro = _ocos.Exists(o => NoPlano(gelmo.Posicao, o.Posicao) <= Alcance(gelmo, tiro, o)) ? Motivo.SemVisao : Motivo.Nenhum;
            return Esperar(gelmo);
        }
        // Quem defende atira de onde está, sem ir atrás.
        if (ordenado is null && PosturaAgora(gelmo) == Postura.Defensiva) return Esperar(gelmo);
        if (gelmo.Inimigo is not null && _ocos.Contains(gelmo.Inimigo))
        {
            // Vai chegando mais perto até ter o tiro.
            gelmo.Trabalho = 0f;
            gelmo.Golpe = 0f;
            if (gelmo.Busca == EstadoBusca.Falhou) gelmo.AvisoDoTiro = Motivo.SemVisao;
            return null;
        }
        if (Agora < gelmo.SemLutarAte) return Esperar(gelmo);
        Oco? perto = null;
        var menor = float.MaxValue;
        foreach (var oco in _ocos)
        {
            var distancia = Navegacao.Distancia(gelmo.Celula, oco.Celula);
            if (distancia < menor && distancia <= (oco.ComCoracao || oco.Arrancando ? AlcanceDaPerseguicao : tiro.Alcance)) (perto, menor) = (oco, distancia);
        }
        if (perto is null) return Esperar(gelmo);
        Mirar(gelmo, perto);
        return null;
    }

    private void Mirar(Gelmo gelmo, Oco oco)
    {
        var (tensao, mirava) = (gelmo.Golpe, gelmo.Inimigo is not null);
        Enfrentar(gelmo, oco);
        // Troca de alvo com a corda já puxada; quem começa agora puxa do zero.
        gelmo.Golpe = mirava ? tensao : 0f;
    }

    /// <summary>Sem luta por agora: sara devagar, como quem está à toa.</summary>
    private bool Esperar(Gelmo gelmo)
    {
        PararDeLutar(gelmo);
        gelmo.Golpe = 0f;
        Curar(gelmo);
        return false;
    }

    private void Soltar(Gelmo gelmo, Tiro tiro, Oco alvo)
    {
        var de = OlhoDe(gelmo) - new Vector3(0f, 0.45f, 0f);
        var voo = Math.Max(DuracaoDoTick, (PeitoDe(alvo) - de).Length() / VelocidadeDaFlecha);
        var tipo = gelmo.TipoDeFlecha ?? _tiposDeItem!.FlechaSemFim!;
        _flechas.Add(new FlechaNoAr { Tipo = tipo, De = de, Alvo = alvo, Dano = _tiposDeItem![tipo].Flecha * tiro.Forca * ForcaDe(gelmo), Voo = voo, Falta = voo, Atravessa = tiro.Atravessa });
        if (gelmo.Flechas > 0 && --gelmo.Flechas == 0) gelmo.TipoDeFlecha = null;
        Atirou?.Invoke(de);
    }

    private void VoarFlechas()
    {
        for (var i = _flechas.Count - 1; i >= 0; i--)
        {
            var flecha = _flechas[i];
            flecha.Falta -= DuracaoDoTick;
            // O alvo caiu com ela no ar: a flecha se perde.
            if (!_ocos.Contains(flecha.Alvo)) _flechas.RemoveAt(i);
            else if (flecha.Falta <= 0f)
            {
                _flechas.RemoveAt(i);
                // Antes de ferir: quem cai sai da lista.
                var atras = AtrasDoAlvo(flecha);
                if (!flecha.Faisca && _tiposDeItem![flecha.Tipo].Gruda is > 0f and var gruda) flecha.Alvo.GrudadoAte = Agora + gruda;
                Ferir(flecha.Alvo, flecha.Dano);
                if (atras is not null) Ferir(atras, flecha.Dano / 2f);
            }
        }
    }

    /// <summary>O primeiro Oco em fila com o alvo, no rumo da flecha que o atravessa. Null: ninguém, ou um muro no meio.</summary>
    private Oco? AtrasDoAlvo(FlechaNoAr flecha)
    {
        const float meiaLargura = 0.8f;
        if (flecha.Atravessa <= 0f) return null;
        var peito = PeitoDe(flecha.Alvo);
        var rumo = new Vector2(peito.X - flecha.De.X, peito.Z - flecha.De.Z);
        if (rumo.LengthSquared() < 1e-4f) return null;
        rumo = Vector2.Normalize(rumo);
        Oco? primeiro = null;
        var menor = flecha.Atravessa;
        foreach (var oco in _ocos)
        {
            if (oco == flecha.Alvo) continue;
            var ate = PeitoDe(oco) - peito;
            var (adiante, aoLado) = (ate.X * rumo.X + ate.Z * rumo.Y, Math.Abs(ate.X * rumo.Y - ate.Z * rumo.X));
            if (adiante >= 0f && adiante <= menor && aoLado <= meiaLargura && Math.Abs(ate.Y) <= 1.5f && LinhaLivre(peito, PeitoDe(oco))) (primeiro, menor) = (oco, adiante);
        }
        return primeiro;
    }

    // ---- Aljava e lugar de guarda ----

    /// <summary>O monte de flechas mais forte e, entre iguais, o mais perto. Com flechas na aljava, só serve o mesmo tipo ou um melhor.
    /// A flecha sem fim ninguém vai buscar.</summary>
    private Item? AcharFlechas(Gelmo gelmo)
    {
        Item? melhor = null;
        var (forca, menor) = (0f, float.MaxValue);
        var haLonge = false;
        var semFim = _tiposDeItem!.FlechaSemFim;
        var atual = gelmo.TipoDeFlecha is { } tem && tem != semFim ? _tiposDeItem[tem].Flecha : 0f;
        foreach (var item in _itens)
        {
            var dano = _tiposDeItem![item.Tipo].Flecha;
            if (dano <= 0f || item.Tipo == semFim || !Disponivel(item) || (item.Tipo != gelmo.TipoDeFlecha && dano <= atual) || dano < forca) continue;
            var distancia = Navegacao.Distancia(gelmo.Celula, item.Celula);
            if (dano == forca && distancia >= menor) continue;
            if (_ocos.Exists(o => Navegacao.Distancia(o.Celula, item.Celula) <= PerigoPertoDasFlechas))
            {
                haLonge = true;
                continue;
            }
            (melhor, forca, menor) = (item, dano, distancia);
        }
        if (gelmo.Flechas == 0 && semFim is null) gelmo.AvisoDoTiro = melhor is not null ? Motivo.Nenhum : haLonge ? Motivo.FlechasForaDeAlcance : Motivo.SemFlechas;
        return melhor;
    }

    /// <summary>De guarda e sem alvo: enche a aljava e volta ao lugar marcado.</summary>
    private void CuidarDaGuarda(Gelmo gelmo)
    {
        if (TiroDe(gelmo) is not { } tiro) return;
        // Quem tem a flecha sem fim só vai buscar as outras em tempo de paz.
        if (gelmo.Flechas < tiro.Aljava && (_ocos.Count == 0 || gelmo.Flechas == 0 && _tiposDeItem!.FlechaSemFim is null) && Agora >= gelmo.ProximaFlecha)
        {
            gelmo.ProximaFlecha = Agora + EntreBuscasDeFlecha;
            if (AcharFlechas(gelmo) is { } monte && Aceitar(gelmo, Registrar(TipoTarefa.Encher, monte.Celula, monte, gelmo, true, "buscando flechas"))) return;
        }
        if (gelmo.Guarda is not { } lugar || gelmo.Celula == lugar || Agora < gelmo.ProximaVolta) return;
        gelmo.ProximaVolta = Agora + EntreBuscasDeFlecha;
        // O muro caiu: ele guarda de onde estiver.
        if (!_navegacao.PodeFicar(lugar)) gelmo.Guarda = null;
        else Aceitar(gelmo, Registrar(TipoTarefa.Ir, lugar, null, gelmo, true, "voltando ao lugar"));
    }

    private void EncherAljava(Gelmo gelmo, Tarefa tarefa)
    {
        var monte = tarefa.Item!;
        // Ninguém reserva o monte: vários se servem dele ao mesmo tempo, e ele pode ter mudado de lugar ou acabado.
        if (TiroDe(gelmo) is not { } tiro || monte.Quantidade == 0 || !Disponivel(monte) || !_itens.Contains(monte) || !Junto(gelmo.Celula, monte.Celula))
        {
            Bloquear(tarefa, Motivo.ItemIndisponivel);
            return;
        }
        Concluir(tarefa);
        if (gelmo.TipoDeFlecha != monte.Tipo) EsvaziarAljava(gelmo);
        var pega = Math.Min(monte.Quantidade, tiro.Aljava - gelmo.Flechas);
        gelmo.TipoDeFlecha = monte.Tipo;
        gelmo.Flechas += pega;
        gelmo.AvisoDoTiro = Motivo.Nenhum;
        monte.Quantidade -= pega;
        if (monte.Quantidade == 0) Remover(monte);
        ReverTarefasDeItens();
    }

    /// <summary>As flechas voltam para o chão.</summary>
    private void EsvaziarAljava(Gelmo gelmo)
    {
        // As sem fim de uma partida antiga somem: no chão, só ocupariam lugar.
        if (gelmo is { Flechas: > 0, TipoDeFlecha: { } tipo } && tipo != _tiposDeItem!.FlechaSemFim) CriarItem(tipo, gelmo.Celula, gelmo.Flechas, true);
        (gelmo.Flechas, gelmo.TipoDeFlecha) = (0, null);
    }

    private void DeixarDeAtirar(Gelmo gelmo)
    {
        EsvaziarAljava(gelmo);
        (gelmo.Guarda, gelmo.AvisoDoTiro, gelmo.Golpe, gelmo.Atirando) = (null, Motivo.Nenhum, 0f, false);
    }
}
