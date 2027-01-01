using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>
/// Os Gelmos, os itens e o quadro de tarefas. Avança em ticks fixos.
/// Regra central: toda ordem é executada, espera com motivo visível ou é cancelada pelo jogador.
/// </summary>
public sealed partial class Colonia
{
    public const int TicksPorSegundo = 20;
    public const float DuracaoDoTick = 1f / TicksPorSegundo;

    private const float Velocidade = 2.5f;
    private const float VelocidadeComCarga = 1.8f;
    // Atrás de um inimigo, e de mãos livres, ele corre.
    private const float VelocidadeCorrendo = 3.5f;
    /// <summary>Quanto leva para pegar um item; a animação "pegar" dura o mesmo.</summary>
    public const float DuracaoDoManuseio = 0.4f;
    private const int CelulasDeBuscaPorTick = 8000;

    private const double EsperaNovoCaminho = 3;
    private const double EsperaOutraPosicao = 6;
    private const double ValidadeDaReserva = 10;
    private const double IntervaloDeTeste = 15;
    private const double IntervaloMinimoDeTeste = 2;

    private readonly Navegacao _navegacao;
    private readonly BuscadorDeCaminhos _buscador;
    private readonly Reservas _reservas = new();
    private readonly List<Gelmo> _gelmos = [];
    private readonly List<Item> _itens = [];
    private readonly List<Tarefa> _tarefas = [];
    private readonly Dictionary<Celula, Item> _itensNoChao = [];
    private bool _haConcluidas;
    private long _tick;
    private int _proximoId = 1;

    public IReadOnlyList<Gelmo> Gelmos => _gelmos;
    public IReadOnlyList<Item> Itens => _itens;

    /// <summary>Tarefas ainda não concluídas nem canceladas, na ordem em que foram pedidas.</summary>
    public IReadOnlyList<Tarefa> Tarefas => _tarefas;

    /// <summary>Segundos simulados desde o começo.</summary>
    public double Agora => _tick * (double)DuracaoDoTick;

    internal Reservas Reservas => _reservas;

    /// <remarks>Sem catálogos, cavar não solta nada e cada item ocupa um lugar.</remarks>
    public Colonia(Navegacao navegacao, Catalogos? catalogos = null, IEnumerable<Planta>? plantas = null)
    {
        _navegacao = navegacao;
        (_catalogos, _blocos, _tiposDeItem) = (catalogos, catalogos?.Blocos, catalogos?.Itens);
        _haFome = _tiposDeItem?.Todos.Any(t => t.Alimento > 0f) ?? false;
        foreach (var planta in plantas ?? [])
        {
            _plantas[CelulaDa(planta)] = planta;
            Acompanhar(CelulaDa(planta), planta);
            if (TipoDa(planta)?.Barra == true) navegacao.PorObstaculo(CelulaDa(planta));
        }
        _buscador = new BuscadorDeCaminhos(navegacao);
        // Antes da colônia, para ela já encontrar as distâncias atualizadas.
        _estabilidade = new Estabilidade(navegacao.Mundo);
        navegacao.Mundo.BlocoMudou += AoMudarBloco;
        navegacao.Mundo.FinaMudou += AoMudarFina;
    }

    public Gelmo CriarGelmo(string nome, Celula perto)
    {
        var celula = _navegacao.Assentar(perto);
        var gelmo = new Gelmo { Id = _proximoId++, Nome = nome, Celula = celula, Posicao = celula.Centro, PosicaoAnterior = celula.Centro };
        _gelmos.Add(gelmo);
        return gelmo;
    }

    /// <summary>Quanto um Gelmo mandado a um lugar espera por outra ordem, em segundos.</summary>
    public const double EsperaPorOrdem = 8;

    public Item CriarItem(string tipo, Celula perto, int quantidade = 1, bool juntar = false)
    {
        var item = new Item { Id = _proximoId++, Tipo = tipo, Quantidade = quantidade };
        _itens.Add(item);
        PorNoChao(item, perto, juntar);
        return item;
    }

    public Item? ItemEm(Celula celula) => _itensNoChao.GetValueOrDefault(celula);

    // ---- Ordens ----

    /// <summary>Manda um grupo para perto de um ponto; cada um recebe um lugar próprio.</summary>
    public void OrdenarIr(IReadOnlyList<Gelmo> grupo, Celula destino)
    {
        var usados = new HashSet<Celula>();
        foreach (var gelmo in grupo)
        {
            var lugar = usados.Count == 0 ? destino : _navegacao.Assentar(destino, c => !usados.Contains(c));
            usados.Add(lugar);
            Ordenar(gelmo, TipoTarefa.Ir, lugar);
            if (TiroDe(gelmo) is not null) gelmo.Guarda = lugar;
        }
    }

    public Tarefa OrdenarPegar(Gelmo gelmo, Item item)
    {
        // Ordem direta vence tarefa de área que já tinha separado o item.
        if (_reservas.DonoDoItem(item) is { Dono: null } outra) Soltar(outra, EstadoTarefa.Livre);
        return Ordenar(gelmo, TipoTarefa.Pegar, item.Celula, item);
    }

    public Tarefa OrdenarLargar(Gelmo gelmo, Celula destino) => Ordenar(gelmo, TipoTarefa.Largar, destino);

    /// <summary>Pede que qualquer Gelmo livre leve o item até o destino.</summary>
    public Tarefa PedirTransporte(Item item, Celula destino) => Registrar(TipoTarefa.Levar, destino, item, null);

    public void Cancelar(Tarefa tarefa)
    {
        if (!_tarefas.Remove(tarefa)) return;
        Soltar(tarefa, EstadoTarefa.Cancelada);
        EsquecerObra(tarefa);
        // Os blocos que já tinham chegado voltam para o chão.
        if (tarefa.Entregues > 0) CriarItem(MaterialDaObra(tarefa.Peca), tarefa.Destino, tarefa.Entregues, true);
        tarefa.Entregues = 0;
    }

    public void CancelarOrdens(Gelmo gelmo)
    {
        for (var i = _tarefas.Count - 1; i >= 0; i--)
            if (_tarefas[i].Dono == gelmo) Cancelar(_tarefas[i]);
    }

    private Tarefa Ordenar(Gelmo gelmo, TipoTarefa tipo, Celula destino, Item? item = null)
    {
        CancelarOrdens(gelmo);
        PararDeLutar(gelmo);
        // Quem só vai a um lugar, entrega ou para, leva junto o que carrega; as outras ordens precisam das mãos.
        if (tipo is TipoTarefa.Ir or TipoTarefa.Largar) LargarOServico(gelmo);
        else if (gelmo.Tarefa is { } deArea) Soltar(deArea, EstadoTarefa.Livre);
        (gelmo.Parado, gelmo.Segurando, gelmo.EsperaAte) = (false, false, 0);
        var tarefa = Registrar(tipo, destino, item, gelmo);
        Escolher(gelmo);
        return tarefa;
    }

    /// <summary>Tira o Gelmo do serviço do quadro sem que ele largue a carga.</summary>
    private void LargarOServico(Gelmo gelmo)
    {
        if (gelmo.Tarefa is not { } tarefa) return;
        // Duas exceções: a comida, que na mão ninguém mais comeria, e o transporte que o jogador pediu, que segue com outro.
        var fica = tarefa is not ({ Tipo: TipoTarefa.Comer } or { Tipo: TipoTarefa.Levar, Automatica: false }) && gelmo.Item is not null && tarefa.Item == gelmo.Item;
        if (fica) tarefa.Item = null;
        // Um transporte sem o item não tem mais o que fazer: quem o tem agora segue a ordem nova.
        if (fica && tarefa.Tipo == TipoTarefa.Levar) Cancelar(tarefa);
        else Soltar(tarefa, EstadoTarefa.Livre);
    }

    private Tarefa Registrar(TipoTarefa tipo, Celula destino, Item? item, Gelmo? dono, bool automatica = false, string? descricao = null, Posto? posto = null, string? especie = null, Terreno.Peca? peca = null)
    {
        var tarefa = new Tarefa { Id = _proximoId++, Tipo = tipo, Destino = destino, Item = item, Dono = dono, Automatica = automatica, Descricao = descricao, Posto = posto, Especie = especie, Peca = peca };
        Classificar(tarefa);
        PorNoSetor(tarefa);
        _tarefas.Add(tarefa);
        return tarefa;
    }

    // ---- Tick ----

    public void Tick()
    {
        if (Acabou) return;
        RetomarAposCarga();
        _tick++;
        AtualizarInvasoes();
        if (ConstrucaoInstantanea) ConstruirNaHora();

        foreach (var tarefa in _tarefas)
        {
            if (tarefa.Estado == EstadoTarefa.Bloqueada && Agora >= tarefa.ProximoTeste)
                tarefa.Estado = EstadoTarefa.Livre;
            else if (tarefa.Ativa && Agora >= tarefa.ValidadeDasReservas)
                Bloquear(tarefa, tarefa.Motivo == Motivo.Nenhum ? Motivo.SemProgresso : tarefa.Motivo);
        }

        Desabar();
        if (_tick % TicksPorPassoDaAgua == 0) CorrerAgua();
        if (_mudas.Count > 0 && _tick % TicksPorSegundo == 0) Crescer();
        if (_tick % TicksPorSegundo == 0)
        {
            MudarDeFase();
            CuidarDasColmeias();
            ConferirMarcos();
        }
        SararArvores();
        if (_tick % TicksEntreOrganizacoes == 0) Organizar();
        _sementes.Clear();
        _haMaterial.Clear();
        _buscador.Processar(CelulasDeBuscaPorTick);
        if (_tick % TicksPorSegundo == 0) ChamarParaMuitoAlta();
        SoltarEsporos();
        foreach (var gelmo in _gelmos) Atualizar(gelmo);
        AtualizarOcos();
        CuidarDasSentinelas();
        VoarFlechas();
        VoarPedras();
        MoverCarrinhos();
        Gerar();
        CrescerCasulos();
        Nascer();
        SoltarSemBase();

        if (!_haConcluidas) return;
        _tarefas.RemoveAll(t => t.Estado == EstadoTarefa.Concluida);
        _haConcluidas = false;
    }

    private void Atualizar(Gelmo gelmo)
    {
        gelmo.PosicaoAnterior = gelmo.Posicao;
        SentirFome(gelmo);
        if (Voar(gelmo)) return;
        if (SairDaAgua(gelmo)) return;
        if (!_navegacao.PodeFicar(gelmo.Celula)) Reposicionar(gelmo);
        if (CairGelmo(gelmo)) return;
        var erguendo = Erguer(gelmo);
        if (Recuperar(gelmo) || erguendo || Lutar(gelmo)) return;
        UsarEscada(gelmo);
        // Quem está à toa olha o quadro 5 vezes por segundo, cada um na sua vez.
        if (gelmo.Tarefa is null && (_tick + gelmo.Id) % 4 == 0) Escolher(gelmo);
        if (gelmo.Tarefa is not { } tarefa)
        {
            if (!gelmo.Parado && Agora >= gelmo.EsperaAte) Passear(gelmo);
            return;
        }

        switch (gelmo.Busca)
        {
            case EstadoBusca.Falhou:
                if (tarefa.Assento is not null) ComerEmPe(gelmo, tarefa);
                else if (TentarEscada(gelmo, tarefa)) BuscarCaminho(gelmo);
                else Bloquear(tarefa, PortaTrancadaSepara(gelmo) ? Motivo.PortaTrancada : Motivo.SemCaminho);
                return;
            case EstadoBusca.Achou:
                AdotarCaminho(gelmo, tarefa);
                break;
            case EstadoBusca.Nenhuma when gelmo.Passo < gelmo.Caminho.Count:
                Andar(gelmo);
                break;
            case EstadoBusca.Nenhuma:
                Trabalhar(gelmo, tarefa);
                break;
        }

        if (gelmo.Tarefa == tarefa) Socorrer(gelmo);
    }

    // ---- Escolha ----

    private void Escolher(Gelmo gelmo)
    {
        gelmo.Motivo = gelmo.Desmaiado ? Motivo.Desmaiado : Motivo.Nenhum;
        if (gelmo.Desmaiado) return;

        for (var i = 0; i < _tarefas.Count; i++)
        {
            var tarefa = _tarefas[i];
            if (tarefa.Dono != gelmo) continue;
            if (tarefa.Estado == EstadoTarefa.Livre && Aceitar(gelmo, tarefa)) return;
            gelmo.Motivo = tarefa.Motivo;
        }

        if (IrComer(gelmo)) return;
        if (gelmo.Ferido)
        {
            IrDescansar(gelmo);
            return;
        }

        // De guarda: as tarefas do quadro ficam livres para quem está sem equipamento.
        if (SoLuta(gelmo))
        {
            CuidarDaGuarda(gelmo);
            return;
        }

        if (gelmo.Parado)
        {
            gelmo.Motivo = Motivo.ParadoPorOrdem;
            return;
        }

        // Acabou de chegar aonde foi mandado: espera ali, com o que carrega, antes de voltar ao que fazia.
        if (Agora < gelmo.EsperaAte) return;

        if (gelmo.Item is null) (gelmo.Segurando, gelmo.Recolhendo) = (false, false);
        else if (gelmo.Segurando) return;
        else
        {
            if (ContinuarRecolhendo(gelmo)) return;
            PensarNoItem(gelmo);
            return;
        }
        gelmo.PensandoNo = null;
        while (MaisProxima(gelmo) is { } tarefa)
            if (Aceitar(gelmo, tarefa)) return;
    }

    /// <summary>Quem tem setor olha primeiro o serviço dele, e só depois ajuda os outros.</summary>
    private Tarefa? MaisProxima(Gelmo gelmo)
    {
        if (gelmo.Setor is not { } setor) return MaisProxima(gelmo, null);
        if (MaisProxima(gelmo, setor) is { } dele) return dele;
        if (setor.Ajudam || !TemServico(setor)) return MaisProxima(gelmo, null);
        gelmo.Motivo = Motivo.SemServicoNoSetor;
        return null;
    }

    private Tarefa? MaisProxima(Gelmo gelmo, Setor? setor)
    {
        Tarefa? melhor = null;
        var menor = float.MaxValue;
        var maiorNivel = 0;
        foreach (var tarefa in _tarefas)
        {
            if (tarefa.Dono is not null || tarefa.Estado != EstadoTarefa.Livre || (setor is not null && tarefa.Setor != setor)) continue;
            if (_soParaABolsa && !CabeNaBolsa(gelmo, tarefa)) continue;
            if (tarefa.Setor is { } daTarefa && daTarefa != gelmo.Setor && SoDosDesignados(daTarefa)) continue;
            var nivel = Nivel(tarefa);
            if (nivel < maiorNivel || ConferirPausa(tarefa) || !Pronta(tarefa)) continue;
            var distancia = Navegacao.Distancia(gelmo.Celula, tarefa.Local);
            if (nivel > maiorNivel || distancia < menor) (melhor, menor, maiorNivel) = (tarefa, distancia, nivel);
        }
        return melhor;
    }

    private bool Aceitar(Gelmo gelmo, Tarefa tarefa)
    {
        var motivo = Impedimento(gelmo, tarefa);
        if (motivo != Motivo.Nenhum)
        {
            Bloquear(tarefa, motivo);
            return false;
        }

        if (tarefa.Tipo == TipoTarefa.Construir) tarefa.Item = AcharItem(gelmo, MaterialDaObra(tarefa.Peca));
        if (LevaPara(tarefa) is { } semente)
        {
            tarefa.Item = AcharItem(gelmo, semente);
            _sementes.Clear();
        }
        return Assumir(gelmo, tarefa, tarefa.Item);
    }

    /// <summary>Entrega a tarefa ao Gelmo, com o item reservado para ela, esteja ele no chão ou já na mão.</summary>
    private bool Assumir(Gelmo gelmo, Tarefa tarefa, Item? item)
    {
        tarefa.Item = item;
        gelmo.PensandoNo = null;
        tarefa.Estado = EstadoTarefa.Reservada;
        tarefa.Executor = gelmo;
        tarefa.UltimoTeste = Agora;
        if (tarefa.Item is not null && tarefa.Tipo != TipoTarefa.Encher) _reservas.ReservarItem(tarefa.Item, tarefa);
        if (tarefa.Tipo is TipoTarefa.Largar or TipoTarefa.Levar && !_lugares.ContainsKey(tarefa.Destino))
            _reservas.ReservarDestino(tarefa.Destino, tarefa);
        gelmo.JaTentouEscada = false;

        gelmo.Tarefa = tarefa;
        gelmo.Motivo = Motivo.Nenhum;
        gelmo.PosicoesRecusadas.Clear();
        RegistrarProgresso(gelmo);
        BuscarCaminho(gelmo);
        return gelmo.Tarefa == tarefa;
    }

    private Motivo Impedimento(Gelmo gelmo, Tarefa tarefa)
    {
        if (gelmo.Desmaiado) return Motivo.Desmaiado;
        if (EhTrabalho(tarefa.Tipo) && SoLuta(gelmo)) return Motivo.Equipado;
        if (tarefa.Tipo >= TipoTarefa.Cavar) return ImpedimentoDeObra(gelmo, tarefa);
        if (tarefa.Tipo == TipoTarefa.Vestir && _tiposDeItem?[tarefa.Item!.Tipo].Equipamento is null) return Motivo.NaoEVestivel;
        if (tarefa.Tipo is TipoTarefa.Pegar or TipoTarefa.Levar or TipoTarefa.Comer or TipoTarefa.Vestir or TipoTarefa.Encher)
        {
            if (gelmo.Item is not null) return Motivo.MaosCheias;
            if (tarefa.Item!.Carregador is not null || tarefa.Item.VestidoPor is not null || tarefa.Item.Quantidade == 0 || !_itens.Contains(tarefa.Item) || _reservas.DonoDoItem(tarefa.Item) is not null) return Motivo.ItemIndisponivel;
        }
        if (tarefa.Tipo == TipoTarefa.Largar && gelmo.Item is null) return Motivo.MaosVazias;
        if (tarefa.Tipo is TipoTarefa.Largar or TipoTarefa.Levar)
        {
            if (!PodeEntregar(tarefa.Destino)) return Motivo.DestinoInvalido;
            if (_reservas.DonoDoDestino(tarefa.Destino) is not null) return Motivo.DestinoOcupado;
            if (ItemEm(tarefa.Destino) != tarefa.Item && !Recebe(tarefa.Destino, (gelmo.Item ?? tarefa.Item)!)) return Lotado(tarefa.Destino);
        }
        return Motivo.Nenhum;
    }

    private bool PodeEntregar(Celula c) => _navegacao.PodeFicar(c) || NoCorpo(c);

    // ---- Caminho ----

    private void BuscarCaminho(Gelmo gelmo)
    {
        var tarefa = gelmo.Tarefa!;
        _reservas.Soltar(tarefa, TipoReserva.Posicao);
        gelmo.ConferindoEntrega = false;
        LimparCaminho(gelmo);
        Procurar(gelmo, tarefa, gelmo.Celula, AlvoAtual(gelmo, tarefa));
    }

    private void Procurar(Gelmo gelmo, Tarefa tarefa, Celula origem, Celula alvo, bool podeMontar = true)
    {
        var livres = new List<Celula>();
        var haviaLugar = false;
        var obra = alvo == tarefa.Destino && tarefa.Tipo is TipoTarefa.Cavar or TipoTarefa.Construir or TipoTarefa.Reparar && !BuscandoItem(gelmo, tarefa);
        var raio = tarefa.Tipo is TipoTarefa.Ir or TipoTarefa.Descansar or TipoTarefa.Empurrar || tarefa.Assento is not null || (tarefa.Tipo == TipoTarefa.Produzir && (tarefa.Destino == tarefa.Posto!.LugarDoTrabalhador || tarefa.Destino == FrenteDoCorpo(tarefa.Posto))) ? 0 : 1;
        // Dentro da água, a pedra é solta de cima e afunda até o lugar.
        var submersa = obra && tarefa.Tipo == TipoTarefa.Construir && (tarefa.Peca?.Celulas.Any(_navegacao.FundoDemais) ?? _navegacao.FundoDemais(alvo));
        var alturas = submersa ? AlcanceNaAgua : obra ? AlcanceVertical : raio;
        // Numa peça comprida se trabalha ao lado de qualquer parte dela.
        var peca = !obra ? CaixoteEm(alvo) : tarefa.Tipo == TipoTarefa.Reparar ? CelulasDoReparo(tarefa) : (tarefa.Peca ?? Mundo.PecaEm(alvo))?.Celulas;
        gelmo.Candidatas.Clear();
        for (var parte = 0; parte < (peca?.Count ?? 1); parte++)
        for (var dy = -alturas; dy <= alturas; dy++)
        for (var dz = -raio; dz <= raio; dz++)
        for (var dx = -raio; dx <= raio; dx++)
        {
            // Ninguém constrói onde está, e cavar o próprio chão fica para o último caso.
            if (obra && dx == 0 && dz == 0) continue;
            var centro = peca?[parte] ?? alvo;
            var c = new Celula(centro.X + dx, centro.Y + dy, centro.Z + dz);
            if (peca is not null && (livres.Contains(c) || peca.Any(p => p.X == c.X && p.Z == c.Z))) continue;
            if (!_navegacao.PodeFicar(c)) continue;
            haviaLugar = true;
            if (gelmo.PosicoesRecusadas.Contains(c)) continue;
            if (_reservas.DonoDaPosicao(c) is { } dono && dono != tarefa) continue;
            livres.Add(c);
        }
        // Pilar isolado: o único jeito é subir nele e cavar para baixo.
        var emCima = alvo with { Y = alvo.Y + 1 };
        if (obra && !haviaLugar && tarefa.Tipo == TipoTarefa.Cavar && _navegacao.PodeFicar(emCima)) livres.Add(emCima);
        if (obra && !haviaLugar && livres.Count == 0 && podeMontar && MontarAndaime(alvo))
        {
            Procurar(gelmo, tarefa, origem, alvo, false);
            return;
        }
        gelmo.Candidatas.AddRange(livres);
        if (livres.Count == 0 && tarefa.Assento is not null)
        {
            ComerEmPe(gelmo, tarefa);
            return;
        }

        if (livres.Count == 0) Bloquear(tarefa, haviaLugar ? Motivo.SemEspaco : Motivo.SemCaminho);
        else _buscador.Pedir(gelmo, origem, livres, tarefa.Dono is not null, gelmo.Item is not null || gelmo.ConferindoEntrega);
    }

    private static Celula AlvoAtual(Gelmo gelmo, Tarefa tarefa) =>
        BuscandoItem(gelmo, tarefa) ? tarefa.Item!.Celula : tarefa.Assento ?? tarefa.Destino;

    /// <summary>Durante a conferência da entrega, vale como se o item já estivesse nas mãos.</summary>
    private static bool BuscandoItem(Gelmo gelmo, Tarefa tarefa) =>
        tarefa.Item is not null && tarefa.Item != gelmo.Item && !gelmo.ConferindoEntrega;

    private void AdotarCaminho(Gelmo gelmo, Tarefa tarefa)
    {
        gelmo.Busca = EstadoBusca.Nenhuma;
        if (!gelmo.ConferindoEntrega)
        {
            gelmo.Caminho.Clear();
            gelmo.Caminho.AddRange(gelmo.Rota);
            gelmo.Passo = 0;
            var fim = gelmo.Caminho.Count > 0 ? gelmo.Caminho[^1] : gelmo.Celula;
            if (!_reservas.TentarPosicao(fim, tarefa))
            {
                BuscarCaminho(gelmo);
                return;
            }

            // Antes de sair, confere se também dá para chegar do item até a entrega.
            if (tarefa.Tipo is TipoTarefa.Levar or TipoTarefa.Construir or TipoTarefa.Plantar or TipoTarefa.ColherMel && tarefa.Item is not null && gelmo.Item is null && tarefa.Estado == EstadoTarefa.Reservada)
            {
                gelmo.ConferindoEntrega = true;
                Procurar(gelmo, tarefa, fim, tarefa.Destino);
                return;
            }
        }

        gelmo.ConferindoEntrega = false;
        tarefa.Estado = EstadoTarefa.EmExecucao;
        tarefa.Motivo = Motivo.Nenhum;
    }

    private void Andar(Gelmo gelmo)
    {
        var resta = (gelmo.Passeando ? VelocidadeDoPasseio : gelmo.Item is not null ? VelocidadeComCarga : gelmo.Inimigo is not null ? VelocidadeCorrendo : Velocidade) * Ritmo(gelmo) * (1f - LentidaoDe(gelmo)) * (1f - (gelmo.Esporos?.Lentidao ?? 0f)) * DuracaoDoTick;
        while (resta > 0f && gelmo.Passo < gelmo.Caminho.Count)
        {
            var proxima = gelmo.Caminho[gelmo.Passo];
            if (!_navegacao.PodePassar(gelmo.Celula, proxima))
            {
                if (gelmo.Tarefa is null) LimparCaminho(gelmo);
                else BuscarCaminho(gelmo);
                return;
            }

            var falta = proxima.Centro - gelmo.Posicao;
            var distancia = falta.Length();
            var ritmo = gelmo.Item is null ? 1f : _navegacao.Ritmo(gelmo.Celula, proxima);
            if (distancia > resta * ritmo)
            {
                gelmo.Posicao += falta * (resta * ritmo / distancia);
                return;
            }

            resta -= distancia / ritmo;
            gelmo.Posicao = proxima.Centro;
            gelmo.Celula = proxima;
            gelmo.Passo++;
            if (gelmo.Tarefa is not null) RegistrarProgresso(gelmo);
        }
    }

    // ---- Trabalho ----

    private void Trabalhar(Gelmo gelmo, Tarefa tarefa)
    {
        if (tarefa.Tipo == TipoTarefa.Tirar)
        {
            var lugar = tarefa.LugarDoCorpo;
            if (lugar is null ? gelmo._equipamentos.Count == 0 : !gelmo._equipamentos.ContainsKey(lugar)) Bloquear(tarefa, Motivo.SemEquipamento);
            else
            {
                if (lugar is not null) Tirar(gelmo, lugar);
                else foreach (var peca in gelmo._equipamentos.Keys.ToArray()) Tirar(gelmo, peca);
                Concluir(tarefa);
            }
            return;
        }
        if (tarefa.Tipo == TipoTarefa.Ir)
        {
            Concluir(tarefa);
            gelmo.ProximoPasseio = Agora + EsperaDepoisDaOrdem;
            if (!tarefa.Automatica) gelmo.EsperaAte = Agora + EsperaPorOrdem;
            return;
        }

        if (tarefa.Tipo == TipoTarefa.Descansar)
        {
            Descansar(gelmo, tarefa);
            return;
        }

        if (tarefa.Tipo == TipoTarefa.Empurrar)
        {
            Empurrar(gelmo, tarefa);
            return;
        }

        var pegando = BuscandoItem(gelmo, tarefa);
        if (!pegando && tarefa.Tipo == TipoTarefa.Construir && !PodeErguer(gelmo, tarefa)) return;

        var antes = gelmo.Trabalho;
        gelmo.Trabalho += DuracaoDoTick * Ritmo(gelmo);
        RegistrarProgresso(gelmo);
        if (!pegando && tarefa.Tipo == TipoTarefa.Coletar && Corta(tarefa) is { } arvore)
        {
            if (!Golpear(gelmo, tarefa.Destino, arvore, antes)) return;
        }
        else if (gelmo.Trabalho < (pegando ? DuracaoDoManuseio : Duracao(tarefa))) return;
        gelmo.Trabalho = 0f;

        if (pegando)
        {
            if (tarefa.Tipo == TipoTarefa.Vestir)
            {
                Vestir(gelmo, tarefa);
                return;
            }
            if (tarefa.Tipo == TipoTarefa.Encher)
            {
                EncherAljava(gelmo, tarefa);
                return;
            }
            // O posto pode ter gasto o monte enquanto alguém vinha buscá-lo.
            if (tarefa.Item!.Quantidade == 0)
            {
                Bloquear(tarefa, Motivo.ItemIndisponivel);
                return;
            }
            Pegar(gelmo, tarefa);
            if (gelmo.Tarefa != tarefa) return;
            ReverTarefasDeItens();
            if (tarefa.Tipo == TipoTarefa.Pegar)
            {
                gelmo.Segurando = !tarefa.Automatica;
                Concluir(tarefa);
            }
            // Sem mesa por perto, come ali mesmo.
            else if (tarefa.Tipo != TipoTarefa.Comer || EscolherAssento(gelmo, tarefa)) BuscarCaminho(gelmo);
            return;
        }

        if (tarefa.Tipo == TipoTarefa.Comer)
        {
            TerminarRefeicao(gelmo, tarefa);
            return;
        }

        if (tarefa.Tipo >= TipoTarefa.Cavar)
        {
            TerminarObra(gelmo, tarefa);
            return;
        }

        if (!PodeEntregar(tarefa.Destino) || !Recebe(tarefa.Destino, gelmo.Item!))
        {
            Bloquear(tarefa, PodeEntregar(tarefa.Destino) ? Lotado(tarefa.Destino) : Motivo.DestinoInvalido);
            return;
        }

        var carga = gelmo.Item!;
        // Entregando numa obra ou bancada, fica só o que falta ali; o resto continua na mão.
        if (tarefa.Tipo == TipoTarefa.Largar && _lugares.TryGetValue(tarefa.Destino, out var alvo) && alvo is { Entrada: true, NoCorpo: false } &&
            QuantoFalta(tarefa.Destino, carga.Tipo) is var falta && falta > 0 && falta < carga.Quantidade)
        {
            carga.Quantidade -= falta;
            var entregue = new Item { Id = _proximoId++, Tipo = carga.Tipo, Quantidade = falta, Celula = gelmo.Celula };
            _itens.Add(entregue);
            Concluir(tarefa);
            PorNoChao(entregue, tarefa.Destino);
            return;
        }
        gelmo.Item = null;
        Concluir(tarefa);
        if (!Reacender(carga, tarefa.Destino)) PorNoChao(carga, tarefa.Destino);
    }

    // ---- Fim, bloqueio e socorro ----

    private void Concluir(Tarefa tarefa)
    {
        _haConcluidas = true;
        Soltar(tarefa, EstadoTarefa.Concluida);
    }

    private void Bloquear(Tarefa tarefa, Motivo motivo)
    {
        // Pedido interno, como abrir espaço ou comer: se não deu, desfaz-se, e quem precisar pede de novo.
        if (tarefa is { Automatica: true, Dono: { } dono })
        {
            if (tarefa is { Tipo: TipoTarefa.Comer, Item: { } comida }) dono.ComidasRecusadas.Add(comida);
            Concluir(tarefa);
            return;
        }

        tarefa.Motivo = motivo;
        tarefa.UltimoTeste = Agora;
        tarefa.ProximoTeste = Agora + IntervaloDeTeste;
        Soltar(tarefa, EstadoTarefa.Bloqueada);
    }

    /// <summary>Tira a tarefa de quem a executa, devolvendo tudo o que estava reservado.</summary>
    private void Soltar(Tarefa tarefa, EstadoTarefa novoEstado)
    {
        tarefa.Estado = novoEstado;
        _reservas.Soltar(tarefa);
        if (tarefa.Executor is not { } gelmo) return;

        tarefa.Executor = null;
        gelmo.Tarefa = null;
        gelmo.Motivo = tarefa.Dono == gelmo ? tarefa.Motivo : Motivo.Nenhum;
        LimparCaminho(gelmo);
        if (tarefa.Tipo is TipoTarefa.Levar or TipoTarefa.Construir or TipoTarefa.Plantar or TipoTarefa.ColherMel or TipoTarefa.Comer && gelmo.Item is { } carga && carga == tarefa.Item && !FicaComOItem(tarefa, novoEstado))
        {
            gelmo.Item = null;
            PorNoChao(carga, gelmo.Celula, true);
        }
        if (tarefa.Tipo is TipoTarefa.Construir or TipoTarefa.Plantar or TipoTarefa.ColherMel) tarefa.Item = null;
    }

    private void LimparCaminho(Gelmo gelmo)
    {
        _buscador.Desistir(gelmo);
        gelmo.Busca = EstadoBusca.Nenhuma;
        gelmo.Caminho.Clear();
        gelmo.Passo = 0;
        gelmo.Trabalho = 0f;
    }

    private void RegistrarProgresso(Gelmo gelmo)
    {
        gelmo.UltimoProgresso = Agora;
        gelmo.EtapaDeSocorro = 0;
        gelmo.Tarefa!.ValidadeDasReservas = Agora + ValidadeDaReserva;
    }

    /// <summary>Sem progresso: 3 s, novo caminho; 6 s, outra posição. Aos 10 s a reserva vence e a tarefa é devolvida.</summary>
    private void Socorrer(Gelmo gelmo)
    {
        if (gelmo.Busca == EstadoBusca.Pendente) return;
        var parado = Agora - gelmo.UltimoProgresso;
        if (parado >= EsperaOutraPosicao && gelmo.EtapaDeSocorro < 2)
        {
            gelmo.EtapaDeSocorro = 2;
            if (gelmo.Caminho.Count > 0) gelmo.PosicoesRecusadas.Add(gelmo.Caminho[^1]);
            BuscarCaminho(gelmo);
        }
        else if (parado >= EsperaNovoCaminho && gelmo.EtapaDeSocorro < 1)
        {
            gelmo.EtapaDeSocorro = 1;
            BuscarCaminho(gelmo);
        }
    }

    // ---- Mudanças no terreno e nos itens ----

    private void AoMudarBloco(int x, int y, int z)
    {
        _buscador.AoMudarBloco(x, y, z);
        _danos.Remove(new Celula(x, y, z));
        DesfazerPostoSobre(x, y, z);
        PerderBase(x, y, z);
        SoltarPendurada(x, y, z);
        if (_pontes.Count > 0) ConferirPontes(x, y, z);
        if (_trilhos.Count > 0) ConferirTrilhos(x, y, z);
        ConferirFinas(x, y, z);

        foreach (var gelmo in _gelmos)
            if (gelmo.Tarefa is not null && gelmo.Busca != EstadoBusca.Pendente && CaminhoPassaPor(gelmo, x, y, z))
                BuscarCaminho(gelmo);

        foreach (var c in (ReadOnlySpan<Celula>)[new(x, y, z), new(x, y - 1, z), new(x, y + 1, z)])
        {
            if (PodeEntregar(c) || !_itensNoChao.Remove(c, out var item)) continue;
            PorNoChao(item, c);
            // O item mudou de lugar: quem ia buscá-lo precisa de outra rota.
            if (_reservas.DonoDoItem(item)?.Executor is { } gelmo) BuscarCaminho(gelmo);
        }

        TestarDeNovo(m => m is Motivo.SemCaminho or Motivo.PortaTrancada or Motivo.SemEspaco or Motivo.SemProgresso or Motivo.DestinoInvalido or Motivo.PlantaEmCima or Motivo.SemApoio);
    }

    private static bool CaminhoPassaPor(Gelmo gelmo, int x, int y, int z)
    {
        for (var i = gelmo.Passo; i < gelmo.Caminho.Count; i++)
        {
            var c = gelmo.Caminho[i];
            if (Math.Abs(c.X - x) <= 1 && Math.Abs(c.Z - z) <= 1 && y >= c.Y - 1 && y <= c.Y + 2) return true;
        }
        return false;
    }

    private void ReverTarefasDeItens() =>
        TestarDeNovo(m => m is Motivo.ItemIndisponivel or Motivo.MaosCheias or Motivo.MaosVazias or Motivo.DestinoOcupado or Motivo.EstradoCheio or Motivo.FaltaBloco or Motivo.FaltaTabua or Motivo.FaltaSemente);

    private void TestarDeNovo(Func<Motivo, bool> afeta)
    {
        foreach (var tarefa in _tarefas)
            if (tarefa.Estado == EstadoTarefa.Bloqueada && afeta(tarefa.Motivo))
                tarefa.ProximoTeste = Math.Min(tarefa.ProximoTeste, tarefa.UltimoTeste + IntervaloMinimoDeTeste);
    }

    private void Reposicionar(Gelmo gelmo)
    {
        var altura = gelmo.Posicao.Y;
        gelmo.Celula = _navegacao.Assentar(gelmo.Celula);
        if (!gelmo.Caindo) (gelmo.VelocidadeDeQueda, gelmo.InicioDaQueda) = (0f, altura);
        gelmo.Caindo = altura > gelmo.Celula.Y;
        gelmo.Posicao = gelmo.Celula.Centro with { Y = Math.Max(altura, gelmo.Celula.Y) };
        if (gelmo.Tarefa is not null) BuscarCaminho(gelmo);
    }
}
