using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

// Cavar, coletar, construir e as escadas provisórias.
public sealed partial class Colonia
{
    private const string PedraTalhada = "base:pedra_talhada";
    private const int AlcanceVertical = 2;
    private const int AlcanceNaAgua = 5;
    private const float DuracaoDaMontagem = 1f;

    private const int AlturaMaximaDaEscada = 8;
    private const int AlturaMaximaDoAndaime = 24;
    private const int TamanhoDeRegiaoPresa = 150;
    private const double DuracaoDaEscadaSemUso = 30;

    private readonly CatalogoBlocos? _blocos;
    private readonly Dictionary<Celula, Planta> _plantas = [];
    private readonly Dictionary<Celula, Tarefa> _obras = [];
    private readonly Dictionary<string, float> _sobraDaQueda = [];
    private readonly Dictionary<Celula, double> _usoDaEscada = [];

    public event Action<Planta>? PlantaRemovida;

    public IReadOnlyCollection<Celula> Escadas => _navegacao.Escadas;

    /// <summary>Vale para o que for marcado daqui em diante: guardar o que se cava, ou deixar no chão.</summary>
    public bool GuardarCavado { get; set; } = true;

    /// <summary>Marca um bloco para escavação. Devolve null se não houver bloco ou ele já tiver obra.</summary>
    public Tarefa? PedirCavar(Celula bloco)
    {
        // O fundo do mapa não se cava: seria um buraco para fora do mundo.
        if (bloco.Y < 1 || !_navegacao.Cheio(bloco.X, bloco.Y, bloco.Z)) return null;
        // Uma ordem basta para a peça inteira, em qualquer parte dela.
        return CavarEm(bloco) is null ? RegistrarObra(TipoTarefa.Cavar, bloco) : null;
    }

    /// <summary>Marca um bloco só, do terreno ou de uma construção, ou a rocha em cima dele. De novo, desmarca. Null se ali não se cava.</summary>
    public bool? AlternarCavar(Celula bloco)
    {
        var acima = bloco with { Y = bloco.Y + 1 };
        // Rocha, toco ou árvore ocupam o bloco: o que se destrói é isso, e a terra fica.
        var ocupado = TocoEm(acima) || _navegacao.TemObstaculo(acima);
        var marcada = CavarEm(bloco) ?? (_obras.GetValueOrDefault(acima) is { Tipo: TipoTarefa.Coletar, Automatica: false } em && (ocupado || em.Categoria == Categoria.Cavar) ? em : null);
        if (marcada is not null)
        {
            Cancelar(marcada);
            return false;
        }
        var tarefa = PedirColeta(acima, ocupado ? null : Minerar) ?? (OcupadoPorPosto(c => c == bloco) ? null : PedirCavar(bloco));
        if (tarefa is null) return null;
        tarefa.Demolir = true;
        return true;
    }

    // Até quanto o terreno pode subir ou descer em relação ao ponto em que a área começou.
    private const int DesnivelDaMineracao = 6;

    /// <summary>
    /// Marca as rochas, a pedra e os minérios à mostra na área. Terra, grama e construções ficam: para elas há o buraco e o clique num bloco.
    /// </summary>
    public int PedirMinerar(Celula a, Celula b)
    {
        var total = 0;
        for (var z = Math.Min(a.Z, b.Z); z <= Math.Max(a.Z, b.Z); z++)
        for (var x = Math.Min(a.X, b.X); x <= Math.Max(a.X, b.X); x++)
        {
            if (!Mundo.Contem(x, 0, z)) continue;
            var chao = Mundo.AlturaDoChao(x, z);
            if (Math.Abs(chao - a.Y) > DesnivelDaMineracao) continue;
            if (PedirColeta(new(x, chao, z), Minerar) is not null) total++;
            foreach (var c in BlocosAMinerar(x, chao, z))
                if (PedirCavar(c) is not null) total++;
        }
        return total;
    }

    /// <summary>Os blocos que minerar uma coluna pega, de cima para baixo. Serve também à prévia.</summary>
    public IEnumerable<Celula> BlocosAMinerar(int x, int chao, int z)
    {
        // Do minério empilhado sai a pilha; da pedra comum, só a camada de cima.
        for (var c = new Celula(x, chao - 1, z); c.Y >= 1; c = c with { Y = c.Y - 1 })
        {
            var id = _catalogos!.Blocos[Mundo.Obter(c.X, c.Y, c.Z)].Id;
            if (!id.StartsWith(PedraBruta) || id == BlocoTalhado || Mundo.PecaEm(c) is not null || OcupadoPorPosto(o => o == c)) yield break;
            yield return c;
            if (id == PedraBruta) yield break;
        }
    }

    /// <summary>Quanto o chão de uma coluna pode sair do ponto onde a área de mineração começou.</summary>
    public static bool AoAlcanceDaMineracao(int chao, int inicio) => Math.Abs(chao - inicio) <= DesnivelDaMineracao;

    // Os minérios são "base:pedra_ferro" e semelhantes.
    private const string PedraBruta = "base:pedra", BlocoTalhado = "base:pedra_talhada";

    /// <summary>Marca um lugar para receber um bloco de pedra talhada.</summary>
    public Tarefa? PedirConstruir(Celula lugar)
    {
        if (!_navegacao.Mundo.Contem(lugar.X, lugar.Y, lugar.Z) || _navegacao.Cheio(lugar.X, lugar.Y, lugar.Z) || _lugares.ContainsKey(lugar) ||
            NoTrilho(lugar) || NoTrilho(lugar with { Y = lugar.Y - 1 }) || _navegacao.TemPonte(lugar) || _navegacao.TemPonte(lugar with { Y = lugar.Y - 1 }) || _postos.Exists(p => p.NoVao(lugar)) ||
            AmeiaEm(lugar with { Y = lugar.Y - 1 })) return null;
        return RegistrarObra(TipoTarefa.Construir, lugar);
    }

    private const string Minerar = "minerar";

    /// <summary>Marca uma planta ou rocha para coleta. Com <paramref name="coleta"/>, só se for desse jeito: "cortar", "colher" ou "minerar".</summary>
    /// <remarks>A árvore com frutas também se corta: as frutas caem junto.</remarks>
    public Tarefa? PedirColeta(Celula celula, string? coleta = null)
    {
        if (_mudas.ContainsKey(celula) || !_plantas.TryGetValue(celula, out var planta) || TipoDa(planta) is not { Coleta: not TipoPlanta.Enfeite } tipo) return null;
        if (coleta is null || tipo.Coleta == coleta) return RegistrarObra(TipoTarefa.Coletar, celula, tipo.Acao);
        return coleta == "cortar" && tipo is { Vida: > 0f, Depois: { } nua } ? RegistrarObra(TipoTarefa.Coletar, celula, _catalogos!.Plantas[nua].Acao, nua) : null;
    }

    /// <summary>Plantas de um tipo de coleta que já podem ser colhidas e ainda não foram marcadas.</summary>
    public IEnumerable<Celula> ProntasPara(string coleta)
    {
        foreach (var (c, planta) in _plantas)
            if (TipoDa(planta)?.Coleta == coleta && !_mudas.ContainsKey(c) && !_obras.ContainsKey(c)) yield return c;
    }

    private TipoPlanta? TipoDa(Planta planta) => _catalogos?.Plantas.GetValueOrDefault(planta.Tipo);

    private Tarefa? RegistrarObra(TipoTarefa tipo, Celula celula, string? descricao = null, string? especie = null, bool automatica = false)
    {
        if (_obras.TryGetValue(celula, out var atual))
        {
            // O pedido do jogador toma o lugar da colheita que a colônia marcou sozinha.
            if (!atual.Automatica || automatica) return null;
            Cancelar(atual);
        }
        var tarefa = Registrar(tipo, celula, null, null, automatica, descricao: descricao, especie: especie);
        // Só o que vem da pá e da picareta: cortar e colher continuam indo para o armazém.
        tarefa.Deixar = !automatica && !GuardarCavado && (tipo == TipoTarefa.Cavar || (tipo == TipoTarefa.Coletar && _plantas.TryGetValue(celula, out var rocha) && TipoDa(rocha)?.Coleta == Minerar));
        _obras.Add(celula, tarefa);
        _mudouOQueCavar |= tipo == TipoTarefa.Cavar;
        return tarefa;
    }

    private void EsquecerObra(Tarefa tarefa)
    {
        if (tarefa.Tipo == TipoTarefa.Cavar) TirarDoGrupo(tarefa);
        if (_obras.GetValueOrDefault(tarefa.Destino) == tarefa) _obras.Remove(tarefa.Destino);
        if (tarefa.Peca is not { } peca) return;
        if (EhFina(peca))
        {
            var borda = Borda.De(peca);
            if (_obrasFinas.GetValueOrDefault(borda) != tarefa) return;
            _obrasFinas.Remove(borda);
            // A estrutura é parte da obra; a parede pronta fica.
            if (Mundo.FinaEm(borda) is { Forma.Oculta: true }) Mundo.TirarFina(borda);
            return;
        }
        foreach (var c in peca.Celulas)
            if (_obras.GetValueOrDefault(c) == tarefa) _obras.Remove(c);
    }

    /// <summary>Cava-se de cima para baixo e constrói-se de baixo para cima. O que espera a vez mostra o motivo.</summary>
    private bool Pronta(Tarefa tarefa)
    {
        var espera = Motivo.Nenhum;
        var c = tarefa.Destino;
        if (tarefa.Tipo == TipoTarefa.Cavar)
        {
            // Roda a cada tick para cada ordem: o bloco comum não cria lista nenhuma.
            var peca = Mundo.PecaEm(c);
            var partes = peca?.Celulas;
            if ((partes is null ? (tarefa.Ramo == 0 && MarcadoAcima(c)) || !Exposto(tarefa) : partes.Any(MarcadoAcima) || !partes.Any(Exposto)) || AguardaCamadaDeCima(tarefa, peca)) espera = Motivo.AguardaCamada;
        }
        else if (tarefa.Tipo == TipoTarefa.Construir)
        {
            if (tarefa.Peca is { Forma.Fina: not null } fina)
            {
                var borda = Borda.De(fina);
                if (!Apoiada(borda)) espera = Apoiada(borda, prevendo: true) ? Motivo.AguardaCamada : Motivo.SemApoio;
                else if (MaterialDaObra(fina) is var daFina && !HaMaterial(daFina)) espera = FaltaDe(daFina);
            }
            else if (tarefa.Peca is { } peca ? EsperaEmbaixo(tarefa, peca) : ConstruirEm(c with { Y = c.Y - 1 }) is not null) espera = Motivo.AguardaCamada;
            else if (tarefa.Peca is { } nova ? !Sustenta(nova) : !Sustenta(c))
                espera = (tarefa.Peca is { Eixo: not null } viga ? ApoioPrevisto(viga) : tarefa.Peca?.Celulas.All(TeraApoio) ?? TeraApoio(c)) ? Motivo.AguardaCamada : Motivo.SemApoio;
            else if (MaterialDaObra(tarefa.Peca) is var material && !HaMaterial(material)) espera = FaltaDe(material);
        }
        else if (LevaPara(tarefa) is { } semente)
        {
            espera = EsperaDaSemente(semente);
            // Alguém está se servindo do monte: é só esperar a vez, sem alarme.
            if (espera == Motivo.ItemIndisponivel)
            {
                tarefa.Motivo = Motivo.Nenhum;
                return false;
            }
        }

        if (espera != Motivo.Nenhum) tarefa.Motivo = espera;
        else if (tarefa.Motivo is Motivo.AguardaCamada or Motivo.FaltaBloco or Motivo.FaltaTabua or Motivo.SemApoio or Motivo.FaltaSemente) tarefa.Motivo = Motivo.Nenhum;
        return espera == Motivo.Nenhum;
    }

    private bool Sustenta(Celula c) => _estabilidade.DistanciaSe(c.X, c.Y, c.Z) <= Estabilidade.Alcance;

    private bool MarcadoAcima(Celula c)
    {
        var acima = c with { Y = c.Y + 1 };
        if (_obras.GetValueOrDefault(acima)?.Tipo == TipoTarefa.Coletar) return true;
        // Numa peça alta, o que está em cima pode ser ela mesma.
        return CavarEm(acima) is { } cavar && cavar != CavarEm(c);
    }

    private bool Exposto(Celula c) =>
        !_navegacao.Cheio(c.X, c.Y + 1, c.Z) || !_navegacao.Cheio(c.X + 1, c.Y, c.Z) || !_navegacao.Cheio(c.X - 1, c.Y, c.Z) ||
        !_navegacao.Cheio(c.X, c.Y, c.Z + 1) || !_navegacao.Cheio(c.X, c.Y, c.Z - 1);

    /// <summary>Num túnel também se cava o teto, por baixo.</summary>
    private bool Exposto(Tarefa tarefa) => Exposto(tarefa.Destino) || (tarefa.Ramo > 0 && !_navegacao.Cheio(tarefa.Destino.X, tarefa.Destino.Y - 1, tarefa.Destino.Z));

    private Motivo ImpedimentoDeObra(Gelmo gelmo, Tarefa tarefa, bool comItem = false)
    {
        if (gelmo.Item is not null && !comItem && !CabeNaBolsa(gelmo, tarefa)) return Motivo.MaosCheias;
        var c = tarefa.Destino;
        switch (tarefa.Tipo)
        {
            case TipoTarefa.Cavar:
                if (!_navegacao.Cheio(c.X, c.Y, c.Z)) return Motivo.DestinoInvalido;
                return Conjunto(c).Any(p => _navegacao.TemObstaculo(p with { Y = p.Y + 1 }) || SobPostoFixo(p)) ? Motivo.PlantaEmCima : Motivo.Nenhum;
            case TipoTarefa.Coletar:
                return _plantas.ContainsKey(c) ? Motivo.Nenhum : Motivo.DestinoInvalido;
            case TipoTarefa.Plantar:
                if (!PodePlantar(c) && VasoEm(c) is null) return Motivo.DestinoInvalido;
                return !comItem && SementeDe(tarefa) is { } semente ? EsperaDaSemente(semente) : Motivo.Nenhum;
            case TipoTarefa.ColherMel:
                return !TemMel(tarefa) ? Motivo.DestinoInvalido : !comItem && tarefa.Especie is { } pote ? EsperaDaSemente(pote) : Motivo.Nenhum;
            case TipoTarefa.Empurrar:
                return Motivo.Nenhum;
            case TipoTarefa.Produzir:
                return ImpedimentoDeProducao(tarefa.Posto!);
            case TipoTarefa.Reparar:
                return Estrago(tarefa) > 0f ? Motivo.Nenhum : Motivo.DestinoInvalido;
            default:
                if (EhFina(tarefa.Peca))
                {
                    // Um objeto na mesma célula pode ficar; árvore e rocha saem antes.
                    if (_navegacao.Cheio(c.X, c.Y, c.Z)) return Motivo.DestinoOcupado;
                    if (_navegacao.TemObstaculo(c) && _plantas.ContainsKey(c)) return Motivo.PlantaEmCima;
                }
                else
                {
                    if (tarefa.Peca is { } peca)
                    {
                        if (!Mundo.Cabe(peca)) return Motivo.DestinoOcupado;
                        if (peca.Celulas.Any(_navegacao.TemObstaculo)) return Motivo.PlantaEmCima;
                    }
                    if (_navegacao.Cheio(c.X, c.Y, c.Z)) return Motivo.DestinoOcupado;
                    if (_navegacao.TemObstaculo(c)) return Motivo.PlantaEmCima;
                }
                var material = MaterialDaObra(tarefa.Peca);
                if (comItem || AcharItem(gelmo, material) is not null) return Motivo.Nenhum;
                _haMaterial[material] = false;
                return FaltaDe(material);
        }
    }

    private Item? AcharItem(Gelmo gelmo, string tipo)
    {
        Item? melhor = null;
        var menor = float.MaxValue;
        foreach (var item in _itens)
        {
            if (item.Tipo != tipo || !Disponivel(item) || EmEntrada(item.Celula)) continue;
            var distancia = Navegacao.Distancia(gelmo.Celula, item.Celula);
            if (distancia < menor) (melhor, menor) = (item, distancia);
        }
        return melhor;
    }

    private float Duracao(Tarefa tarefa) => tarefa.Tipo switch
    {
        TipoTarefa.Cavar => TipoEm(tarefa.Destino)?.Dureza ?? 1f,
        TipoTarefa.Coletar => _plantas.TryGetValue(tarefa.Destino, out var planta) && TipoDa(planta) is { } tipo ? tipo.Segundos * planta.Escala : 1f,
        TipoTarefa.Produzir => tarefa.Posto!.Receita.Segundos,
        TipoTarefa.Comer => DuracaoDaRefeicao,
        TipoTarefa.Plantar => DuracaoDoPlantio,
        TipoTarefa.ColherMel => DuracaoDeColherMel,
        TipoTarefa.Construir => DuracaoDaMontagem,
        TipoTarefa.Reparar => 1f + SegundosPorEstragoInteiro * Estrago(tarefa),
        _ => DuracaoDoManuseio,
    };

    private TipoBloco? TipoEm(Celula c)
    {
        var bloco = _navegacao.Mundo.Obter(c.X, c.Y, c.Z);
        return bloco == CatalogoBlocos.Ar ? null : _blocos?[bloco];
    }

    /// <summary>Antes de erguer o bloco: ninguém no lugar, e quem constrói não pode ficar fechado.</summary>
    private bool PodeErguer(Gelmo gelmo, Tarefa tarefa)
    {
        if (EhFina(tarefa.Peca))
        {
            if (gelmo.Trabalho > 0f || !FicariaMurado(gelmo, tarefa.Peca!)) return true;
            gelmo.PosicoesRecusadas.Add(gelmo.Celula);
            BuscarCaminho(gelmo);
            return false;
        }
        // Ainda falta bloco para a peça: por ora, este só fica ao lado.
        if (tarefa.Peca is { } peca && tarefa.Entregues + 1 < peca.Forma.Custo) return true;
        IReadOnlyList<Celula> lugar = tarefa.Peca?.Celulas ?? [tarefa.Destino];
        foreach (var outro in _gelmos)
        {
            var o = outro.Celula;
            if (!lugar.Any(c => o.X == c.X && o.Z == c.Z && o.Y <= c.Y && o.Y >= c.Y - 1)) continue;
            // Quem está à toa abre espaço. Se não abrir, a regra dos 10 s devolve a tarefa.
            if (outro.Tarefa is null) Afastar(outro, l => !lugar.Any(c => l.X == c.X && l.Z == c.Z) && !_obras.ContainsKey(l) && _reservas.DonoDaPosicao(l) is null);
            return false;
        }

        // Basta conferir ao começar: a montagem dura um segundo.
        if (gelmo.Trabalho > 0f || !FicariaPreso(gelmo.Celula, lugar)) return true;
        gelmo.PosicoesRecusadas.Add(gelmo.Celula);
        BuscarCaminho(gelmo);
        return false;
    }

    /// <summary>Manda quem está à toa para o lugar aceito mais perto, andando. Um pedido por vez.</summary>
    private void Afastar(Gelmo gelmo, Func<Celula, bool> aceita)
    {
        if (gelmo.Inimigo is not null || gelmo.Desmaiado) return;
        if (_tarefas.Exists(t => t.Dono == gelmo && t.Estado != EstadoTarefa.Concluida)) return;
        // Se não há saída a pé, o pedido segue mesmo assim: sem caminho, ele monta uma escada.
        var destino = AndandoAte(gelmo.Celula, aceita) ?? _navegacao.Assentar(gelmo.Celula, aceita);
        Registrar(TipoTarefa.Ir, destino, null, gelmo, true);
        Escolher(gelmo);
    }

    private Celula? AndandoAte(Celula origem, Func<Celula, bool> aceita)
    {
        var vistas = new HashSet<Celula> { origem };
        var fila = new Queue<Celula>([origem]);
        Span<(Celula Celula, float Custo)> vizinhos = stackalloc (Celula, float)[Navegacao.MaximoDeVizinhos];
        while (vistas.Count < 400 && fila.TryDequeue(out var c))
        {
            if (aceita(c)) return c;
            foreach (var (v, _) in vizinhos[.._navegacao.Vizinhos(c, vizinhos)])
                if (vistas.Add(v)) fila.Enqueue(v);
        }
        return null;
    }

    private bool FicariaPreso(Celula posicao, IReadOnlyList<Celula> novoBloco) =>
        RegiaoPequena(posicao, novoBloco) is not null && RegiaoPequena(posicao, null) is null;

    /// <summary>Células ligadas à origem, se forem poucas; null se a região for grande o bastante para não ser uma prisão.</summary>
    private HashSet<Celula>? RegiaoPequena(Celula origem, IReadOnlyList<Celula>? bloqueio)
    {
        var vistas = new HashSet<Celula> { origem };
        var fila = new Queue<Celula>([origem]);
        Span<(Celula Celula, float Custo)> vizinhos = stackalloc (Celula, float)[Navegacao.MaximoDeVizinhos];
        while (fila.TryDequeue(out var c))
            foreach (var (v, _) in vizinhos[.._navegacao.Vizinhos(c, vizinhos)])
            {
                if (bloqueio is not null && Fecha(bloqueio, v)) continue;
                if (!vistas.Add(v)) continue;
                if (vistas.Count >= TamanhoDeRegiaoPresa) return null;
                fila.Enqueue(v);
            }
        return vistas;

        static bool Fecha(IReadOnlyList<Celula> blocos, Celula v)
        {
            for (var i = 0; i < blocos.Count; i++)
                if (blocos[i] is var b && v.X == b.X && v.Z == b.Z && (v.Y == b.Y || v.Y == b.Y - 1)) return true;
            return false;
        }
    }

    private void TerminarObra(Gelmo gelmo, Tarefa tarefa)
    {
        if (!tarefa.Deixar && tarefa.Tipo is TipoTarefa.Cavar or TipoTarefa.Coletar && Rende(tarefa) is not null)
            (_coletor, _coletando) = (gelmo, tarefa.Destino);
        _deixando = tarefa.Deixar;
        Fazer(gelmo, tarefa);
        (_coletor, _deixando) = (null, false);
        // Encheu no meio de uma rocha grande: leva o que tem, e o resto dela fica para depois.
        if (gelmo.Tarefa == tarefa && gelmo is { Recolhendo: true, Item: { } levado } && levado.Quantidade >= CargaDe(levado.Tipo))
            Soltar(tarefa, EstadoTarefa.Livre);
    }

    private void Fazer(Gelmo gelmo, Tarefa tarefa)
    {
        var c = tarefa.Destino;
        var mundo = _navegacao.Mundo;
        switch (tarefa.Tipo)
        {
            case TipoTarefa.Cavar:
                if (tarefa.Degrau is { } rot) CavarDegrau(tarefa, rot);
                else Desmanchar(c);
                break;

            case TipoTarefa.Coletar when _plantas.TryGetValue(c, out var rocha) && TipoDa(rocha) is { Coleta: Minerar, Depois: { } menor } inteira:
                // Soltou um pedaço e ficou menor: a mesma ordem segue até a rocha quebrar.
                SoltarFruto(c, rocha, inteira);
                TrocarPlanta(c, menor);
                break;

            case TipoTarefa.Coletar:
                var soOFruto = Corta(tarefa) is null;
                Encerrar(tarefa);
                var haPlanta = _plantas.TryGetValue(c, out var colhida);
                if (haPlanta && soOFruto && TipoDa(colhida) is { Depois: { } depois })
                {
                    ColherFruto(c, colhida, depois);
                    break;
                }
                ColherPlanta(c, gelmo);
                if (haPlanta) Rebrotar(c, colhida);
                // No lugar de um buraco, o toco também precisa sair.
                if (TocoEm(c) && CavarEm(c with { Y = c.Y - 1 }) is not null) PedirColeta(c);
                break;

            case TipoTarefa.Plantar:
                var pode = PodePlantar(c) || VasoEm(c) is not null;
                if (pode && gelmo.Item is { } plantada)
                {
                    gelmo.Item = null;
                    plantada.Quantidade = 0;
                    _itens.Remove(plantada);
                }
                Encerrar(tarefa);
                if (pode) TerminarPlantio(tarefa);
                break;

            case TipoTarefa.Reparar:
                Consertar(tarefa);
                break;

            case TipoTarefa.Produzir:
                TerminarProducao(tarefa);
                break;

            case TipoTarefa.ColherMel:
                TerminarDeColherMel(gelmo, tarefa);
                break;

            default:
                if (tarefa.Peca is { } peca)
                {
                    TerminarPeca(gelmo, tarefa, peca);
                    return;
                }
                if (_navegacao.Cheio(c.X, c.Y, c.Z))
                {
                    Bloquear(tarefa, Motivo.DestinoOcupado);
                    return;
                }
                if (!Sustenta(c))
                {
                    Bloquear(tarefa, Motivo.SemApoio);
                    return;
                }
                var usado = gelmo.Item!;
                gelmo.Item = null;
                Encerrar(tarefa);
                usado.Quantidade = 0;
                _itens.Remove(usado);
                TirarPlanta(c);
                for (var y = c.Y - 1; y <= c.Y; y++) TirarEscada(c with { Y = y });
                mundo.Definir(c.X, c.Y, c.Z, _blocos!.IndiceDe(PedraTalhada));
                break;
        }
    }

    /// <summary>Tira a planta do mapa e solta o que ela rende. A árvore cai para o lado oposto ao de quem a cortou.</summary>
    private void ColherPlanta(Celula c, Gelmo? quem = null)
    {
        if (!_plantas.TryGetValue(c, out var planta)) return;
        var nova = _mudas.ContainsKey(c);
        TirarPlanta(c);
        if (TipoDa(planta) is not { } tipo) return;
        // Derrubada com frutas: elas caem junto com a madeira.
        if (tipo is { Vida: > 0f, Depois: { } nua })
        {
            SoltarFruto(c, planta, tipo);
            tipo = _catalogos!.Plantas[nua];
        }
        var rende = tipo.Quantidade * planta.Escala;
        // A rocha que se quebra de uma vez solta tudo o que ainda tinha.
        for (var resto = tipo; resto is { Coleta: Minerar, Depois: { } menor };)
        {
            resto = _catalogos!.Plantas[menor];
            rende += resto.Quantidade * planta.Escala;
        }
        var total = (int)(nova ? MathF.Floor(rende) : MathF.Round(rende));
        if (total <= 0) return;
        if (tipo.Vida <= 0f) Render(tipo.Solta, c, total);
        else Derrubar(c, planta, tipo, total, quem);
    }

    private void Encerrar(Tarefa tarefa)
    {
        EsquecerObra(tarefa);
        ContarFeito(tarefa);
        Concluir(tarefa);
    }

    private static Celula CelulaDa(Planta p) => new((int)p.X, p.Y, (int)p.Z);

    private void TirarPlanta(Celula c)
    {
        if (!_plantas.Remove(c, out var planta)) return;
        _mudas.Remove(c);
        _cultivos.Remove(c);
        _fases.Remove(c);
        _cortes.Remove(c);
        if (_navegacao.TemObstaculo(c))
        {
            _navegacao.TirarObstaculo(c);
            _buscador.AoMudarBloco(c.X, c.Y, c.Z);
            TestarDeNovo(m => m is Motivo.PlantaEmCima or Motivo.SemCaminho or Motivo.SemEspaco);
        }
        PlantaRemovida?.Invoke(planta);
    }

    // ---- Escadas ----

    /// <summary>
    /// Sem caminho, tenta uma escada provisória em dois casos: o Gelmo está preso num buraco ou no
    /// alto de um muro, ou a obra fica num nível que ele não alcança.
    /// </summary>
    private bool TentarEscada(Gelmo gelmo, Tarefa tarefa)
    {
        if (gelmo.JaTentouEscada || !_buscador.ConheceRegiao(gelmo.Celula)) return false;
        gelmo.JaTentouEscada = true;

        if (RegiaoPequena(gelmo.Celula, null) is { } prisao)
        {
            // Trancado pelo jogador não é preso: ninguém pula o muro do próprio castelo.
            if (TocaPortaTrancada(prisao)) return false;
            foreach (var c in prisao)
                if (LigarPorEscada(c, outra => !prisao.Contains(outra))) return true;
        }
        else if (tarefa.Tipo is TipoTarefa.Cavar or TipoTarefa.Construir)
        {
            // Se a obra fica no fundo de um buraco, a escada pode sair de qualquer ponto dele.
            if (gelmo.Candidatas.Count > 0 && RegiaoPequena(gelmo.Candidatas[0], null) is { } buraco)
            {
                if (TocaPortaTrancada(buraco)) return false;
                foreach (var c in buraco)
                    if (LigarPorEscada(c, _buscador.Alcancavel)) return true;
            }
            foreach (var c in gelmo.Candidatas)
                if (LigarPorEscada(c, _buscador.Alcancavel)) return true;
        }
        return false;
    }

    /// <summary>Obra alta sem nenhum lugar para ficar de pé ao lado: encosta uma escada nela.</summary>
    private bool MontarAndaime(Celula obra)
    {
        foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
        {
            var topo = new Celula(obra.X + dx, obra.Y - 1, obra.Z + dz);
            var pe = topo;
            // Não atravessa outra obra: o bloco dela tiraria a escada.
            while (pe.Y > 0 && topo.Y - pe.Y < AlturaMaximaDoAndaime && !_navegacao.Cheio(pe.X, pe.Y - 1, pe.Z) && !_obras.ContainsKey(pe)) pe = pe with { Y = pe.Y - 1 };
            if (_navegacao.Cheio(pe.X, pe.Y - 1, pe.Z) && _navegacao.PodeFicar(pe) && !_obras.ContainsKey(pe) && Montar(pe, topo.Y)) return true;
        }
        return false;
    }

    /// <summary>Liga a célula a outra mais alta ou mais baixa, ao lado, que atenda à condição.</summary>
    private bool LigarPorEscada(Celula c, Func<Celula, bool> serve)
    {
        foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
        {
            // Para cima: a escada fica na coluna de c.
            for (var alto = c.Y + 2; alto <= c.Y + AlturaMaximaDaEscada; alto++)
            {
                if (_navegacao.Cheio(c.X, alto, c.Z)) break;
                var saida = new Celula(c.X + dx, alto, c.Z + dz);
                if (_navegacao.PodeFicar(saida) && serve(saida) && Montar(c, alto - 1)) return true;
            }

            // Para baixo: a escada fica na coluna ao lado.
            var pe = new Celula(c.X + dx, c.Y, c.Z + dz);
            if (_navegacao.Cheio(pe.X, pe.Y, pe.Z) || _navegacao.Cheio(pe.X, pe.Y + 1, pe.Z)) continue;
            while (pe.Y > c.Y - AlturaMaximaDaEscada && pe.Y > 0 && !_navegacao.Cheio(pe.X, pe.Y - 1, pe.Z)) pe = pe with { Y = pe.Y - 1 };
            if (pe.Y <= c.Y - 2 && _navegacao.PodeFicar(pe) && serve(pe) && Montar(pe, c.Y - 1)) return true;
        }
        return false;
    }

    private bool Montar(Celula pe, int ateY)
    {
        for (var y = pe.Y; y <= ateY + 2; y++)
            if (_navegacao.Cheio(pe.X, y, pe.Z)) return false;

        for (var y = pe.Y; y <= ateY; y++)
        {
            var degrau = pe with { Y = y };
            _navegacao.PorEscada(degrau);
            _usoDaEscada[degrau] = Agora;
        }
        for (var y = pe.Y; y <= ateY; y++) _buscador.AoMudarBloco(pe.X, y, pe.Z);
        TestarDeNovo(m => m is Motivo.SemCaminho);
        return true;
    }

    private void UsarEscada(Gelmo gelmo)
    {
        if (_usoDaEscada.Count == 0) return;
        // Quem ficou sem tarefa desce, para a escada poder ser recolhida.
        if (gelmo.Tarefa is null && gelmo.Motivo == Motivo.Nenhum && (_tick + gelmo.Id) % 40 == 0 && _navegacao.TemEscada(gelmo.Celula))
        {
            Afastar(gelmo, l => !_navegacao.TemEscada(l) && !_obras.ContainsKey(l));
        }
        for (var c = gelmo.Celula; _usoDaEscada.ContainsKey(c); c = c with { Y = c.Y - 1 }) _usoDaEscada[c] = Agora;
        for (var c = gelmo.Celula with { Y = gelmo.Celula.Y + 1 }; _usoDaEscada.ContainsKey(c); c = c with { Y = c.Y + 1 }) _usoDaEscada[c] = Agora;

        // Uma verificação por tick basta para recolher as que ninguém usa.
        if (gelmo != _gelmos[0]) return;
        foreach (var (c, uso) in _usoDaEscada)
        {
            if (Agora - uso < DuracaoDaEscadaSemUso || _gelmos.Exists(m => m.Caminho.Contains(c))) continue;
            TirarEscada(c);
            break;
        }
    }

    private void TirarEscada(Celula c)
    {
        _navegacao.TirarEscada(c);
        _usoDaEscada.Remove(c);
    }
}
