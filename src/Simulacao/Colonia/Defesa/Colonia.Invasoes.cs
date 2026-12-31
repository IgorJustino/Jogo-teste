using Simulacao.Conteudo;

namespace Simulacao.Colonia;

public sealed partial class Colonia
{
    public Calendario? Calendario { get; private set; }
    public Onda? OndaAtual { get; private set; }
    private int _ultimoDiaDoCalendario = 1;

    // Só o montador da partida liga o calendário; colônias isoladas conservam seu comportamento.
    internal void IniciarCalendario()
    {
        Calendario = new Calendario(_catalogos?.Invasoes ?? throw new InvalidOperationException("Falta invasoes.json no catálogo da partida."));
        Calendario.Atualizar(_tick);
    }

    /// <summary>F10: só muda o calendário. Trabalho, fome e plantas continuam no mesmo tick.</summary>
    public void PularParaProximoEntardecer()
    {
        if (Calendario is null || Acabou) return;
        Calendario.PularParaEntardecer();
        AtualizarInvasoes();
    }

    private void AtualizarInvasoes()
    {
        if (Calendario is not { } calendario) return;
        calendario.Atualizar(_tick);
        if (calendario.Dia != _ultimoDiaDoCalendario)
        {
            for (var i = _ocos.Count - 1; i >= 0; i--)
                if (_ocos[i] is { DaOnda: true, ComCoracao: false }) Derrubar(_ocos[i]);
            _pedras.RemoveAll(p => p is { Cria: not null, DaOnda: true });
            if (OndaAtual is { } antiga) antiga.Cancelada = true;
            _ultimoDiaDoCalendario = calendario.Dia;
        }
        ContarOndas(calendario);

        var noite = calendario.Fase == FaseDoDia.Noite && calendario.TemAtaque(calendario.Dia)
            ? calendario.Dia : calendario.ProximaNoiteDeAtaque;
        var falta = calendario.InicioDaNoite(noite) - calendario.Segundos;
        if (falta > calendario.Regras.AvisoSegundos) return;
        if (OndaAtual?.Noite != noite)
        {
            var quantidade = calendario.Quantidade(noite);
            var lados = noite >= calendario.Regras.DoisLadosDesdeNoite ? 2 : 1;
            var entradas = new List<EntradaDaOnda>(lados);
            var ataque = calendario.Onda(noite) - 1;
            // Primeiro as bordas de onde se chega a pé à árvore-mãe; atrás de água funda, só se faltar lado.
            var ligadas = _navegacao.ColunasLigadas(MeioDaColonia());
            foreach (var aPe in (ReadOnlySpan<bool>)[true, false])
                for (var i = 0; i < 4 && entradas.Count < lados; i++)
                {
                    var borda = (BordaDoMapa)((ataque + i) % 4);
                    if (entradas.Exists(e => e.Borda == borda)) continue;
                    if (AcharEntrada(borda, aPe ? ligadas : null) is { } c) entradas.Add(new EntradaDaOnda(borda, c));
                }
            OndaAtual = new Onda(noite, quantidade, entradas.ToArray(), calendario.InicioDaNoite(noite) * TicksPorSegundo);
            if (entradas.Count < lados)
                OndaAtual.Motivo = entradas.Count == 0 ? "Onda esperando: nenhuma borda permite a entrada"
                    : "Onda esperando: falta uma segunda borda para entrar";
        }

        var onda = OndaAtual;
        var ladosEsperados = noite >= calendario.Regras.DoisLadosDesdeNoite ? 2 : 1;
        if (onda.Cancelada || onda.Entradas.Count < ladosEsperados || falta > 0 || onda.Entraram >= onda.Quantidade) return;
        var tickCalendario = calendario.Tick + calendario.DeslocamentoTicks;
        if (tickCalendario < onda.ProximaEntradaTick) return;
        var vivos = 0;
        foreach (var oco in _ocos)
            if (oco.DaOnda) vivos++;
        // Sem lugar no mapa, o próximo espera na borda até um deles cair.
        if (vivos >= calendario.Regras.VivosAoMesmoTempo) return;
        var entrada = onda.Entradas[onda.Entraram % onda.Entradas.Count];
        // Tampar o ponto anunciado não segura a onda: entram pelo lugar livre mais perto, na mesma borda.
        var celula = _navegacao.PodeFicar(entrada.Celula) && !OcoOcupa(entrada.Celula, null) ? entrada.Celula : AcharEntrada(entrada.Borda);
        if (celula is not { } c0)
        {
            onda.Motivo = "Onda esperando: a borda anunciada está bloqueada";
            return;
        }
        onda.Motivo = null;
        CriarOco(c0, true, TipoDoInimigo(calendario.TipoNaVez(noite, onda.Entraram)));
        onda.Entraram++;
        onda.ProximaEntradaTick = tickCalendario + calendario.TicksEntreEntradas(onda.Quantidade, onda.Entraram);
    }

    private Celula MeioDaColonia()
    {
        foreach (var posto in _postos)
            if (posto.Tipo.Id == Coracao) return posto.Canto;
        return new Celula(_navegacao.Mundo.Largura / 2, 0, _navegacao.Mundo.Profundidade / 2);
    }

    /// <summary>O lugar livre da borda mais perto do meio da colônia. Com as colunas ligadas, só entre elas.</summary>
    private Celula? AcharEntrada(BordaDoMapa borda, bool[]? ligadas = null)
    {
        var mundo = _navegacao.Mundo;
        var meio = MeioDaColonia();
        var horizontal = borda is BordaDoMapa.Norte or BordaDoMapa.Sul;
        var tamanho = horizontal ? mundo.Largura : mundo.Profundidade;
        var centro = horizontal ? meio.X : meio.Z;
        for (var i = 0; i < 2 * tamanho; i++)
        {
            var p = centro + (i % 2 == 0 ? i / 2 : -(i + 1) / 2);
            if (p < 0 || p >= tamanho) continue;
            var x = horizontal ? p : borda == BordaDoMapa.Oeste ? 0 : mundo.Largura - 1;
            var z = !horizontal ? p : borda == BordaDoMapa.Norte ? 0 : mundo.Profundidade - 1;
            if (ligadas is not null && !ligadas[x + mundo.Largura * z]) continue;
            var c = new Celula(x, mundo.AlturaDoChao(x, z), z);
            if (_navegacao.PodeFicar(c) && c.Y <= meio.Y + 8 && !OcoOcupa(c, null)) return c;
        }
        return null;
    }

    /// <summary>O tipo do catálogo. Sem catálogo só existe o Vulto.</summary>
    public TipoInimigo TipoDoInimigo(string id) => _catalogos?.Inimigos.GetValueOrDefault(id) ?? (id == TipoInimigo.Vulto.Id ? TipoInimigo.Vulto : throw new FormatException($"Não existe o inimigo '{id}'."));

    private Oco CriarOco(Celula c, bool daOnda, TipoInimigo tipo, Celula? saida = null)
    {
        var oco = new Oco { Tipo = tipo, Id = _proximoId++, Saida = saida ?? c, Celula = c, Posicao = c.Centro, PosicaoAnterior = c.Centro, DaOnda = daOnda,
            Vida = tipo.Vida, VidaCheia = tipo.Vida, Dano = tipo.Golpe };
        _ocos.Add(oco);
        return oco;
    }
}
