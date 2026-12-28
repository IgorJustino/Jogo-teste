using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>
/// Os Musgos, os itens e o quadro de tarefas. Avança em ticks fixos.
/// Regra central: toda ordem é executada, espera com motivo visível ou é cancelada pelo jogador.
/// </summary>
public sealed partial class Colonia
{
    public const int TicksPorSegundo = 20;
    public const float DuracaoDoTick = 1f / TicksPorSegundo;

    private const float Velocidade = 2.5f;
    private const float VelocidadeComCarga = 1.8f;
    private const float DuracaoDoManuseio = 0.4f;
    private const int CelulasDeBuscaPorTick = 8000;

    private const double EsperaNovoCaminho = 3;
    private const double EsperaOutraPosicao = 6;
    private const double ValidadeDaReserva = 10;
    private const double IntervaloDeTeste = 15;
    private const double IntervaloMinimoDeTeste = 2;

    private readonly Navegacao _navegacao;
    private readonly BuscadorDeCaminhos _buscador;
    private readonly Reservas _reservas = new();
    private readonly List<Musgo> _musgos = [];
    private readonly List<Item> _itens = [];
    private readonly List<Tarefa> _tarefas = [];
    private readonly Dictionary<Celula, Item> _itensNoChao = [];
    private bool _haConcluidas;
    private long _tick;
    private int _proximoId = 1;

    public IReadOnlyList<Musgo> Musgos => _musgos;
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
        foreach (var planta in plantas ?? []) _plantas[CelulaDa(planta)] = planta;
        _buscador = new BuscadorDeCaminhos(navegacao);
        // Antes da colônia, para ela já encontrar as distâncias atualizadas.
        _estabilidade = new Estabilidade(navegacao.Mundo);
        navegacao.Mundo.BlocoMudou += AoMudarBloco;
    }

    public Musgo CriarMusgo(string nome, Celula perto)
    {
        var celula = _navegacao.Assentar(perto);
        var musgo = new Musgo { Id = _proximoId++, Nome = nome, Celula = celula, Posicao = celula.Centro, PosicaoAnterior = celula.Centro };
        _musgos.Add(musgo);
        return musgo;
    }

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
    public void OrdenarIr(IReadOnlyList<Musgo> grupo, Celula destino)
    {
        var usados = new HashSet<Celula>();
        foreach (var musgo in grupo)
        {
            var lugar = usados.Count == 0 ? destino : _navegacao.Assentar(destino, c => !usados.Contains(c));
            usados.Add(lugar);
            Ordenar(musgo, TipoTarefa.Ir, lugar);
        }
    }

    public Tarefa OrdenarPegar(Musgo musgo, Item item)
    {
        // Ordem direta vence tarefa de área que já tinha separado o item.
        if (_reservas.DonoDoItem(item) is { Dono: null } outra) Soltar(outra, EstadoTarefa.Livre);
        return Ordenar(musgo, TipoTarefa.Pegar, item.Celula, item);
    }

    public Tarefa OrdenarLargar(Musgo musgo, Celula destino) => Ordenar(musgo, TipoTarefa.Largar, destino);

    /// <summary>Pede que qualquer Musgo livre leve o item até o destino.</summary>
    public Tarefa PedirTransporte(Item item, Celula destino) => Registrar(TipoTarefa.Levar, destino, item, null);

    public void Cancelar(Tarefa tarefa)
    {
        if (!_tarefas.Remove(tarefa)) return;
        Soltar(tarefa, EstadoTarefa.Cancelada);
        EsquecerObra(tarefa);
    }

    public void CancelarOrdens(Musgo musgo)
    {
        for (var i = _tarefas.Count - 1; i >= 0; i--)
            if (_tarefas[i].Dono == musgo) Cancelar(_tarefas[i]);
    }

    private Tarefa Ordenar(Musgo musgo, TipoTarefa tipo, Celula destino, Item? item = null)
    {
        CancelarOrdens(musgo);
        if (musgo.Tarefa is { } deArea) Soltar(deArea, EstadoTarefa.Livre);
        var tarefa = Registrar(tipo, destino, item, musgo);
        Escolher(musgo);
        return tarefa;
    }

    private Tarefa Registrar(TipoTarefa tipo, Celula destino, Item? item, Musgo? dono, bool automatica = false, string? descricao = null, Posto? posto = null, string? especie = null)
    {
        var tarefa = new Tarefa { Id = _proximoId++, Tipo = tipo, Destino = destino, Item = item, Dono = dono, Automatica = automatica, Descricao = descricao, Posto = posto, Especie = especie };
        Classificar(tarefa);
        _tarefas.Add(tarefa);
        return tarefa;
    }

    // ---- Tick ----

    public void Tick()
    {
        _tick++;

        foreach (var tarefa in _tarefas)
        {
            if (tarefa.Estado == EstadoTarefa.Bloqueada && Agora >= tarefa.ProximoTeste)
                tarefa.Estado = EstadoTarefa.Livre;
            else if (tarefa.Ativa && Agora >= tarefa.ValidadeDasReservas)
                Bloquear(tarefa, tarefa.Motivo == Motivo.Nenhum ? Motivo.SemProgresso : tarefa.Motivo);
        }

        Desabar();
        if (_mudas.Count > 0 && _tick % TicksPorSegundo == 0) Crescer();
        if (_tick % TicksEntreOrganizacoes == 0) Organizar();
        _haBloco = _itens.Exists(i => i.Tipo == BlocoDePedra && Disponivel(i) && !EmEntrada(i.Celula));
        _buscador.Processar(CelulasDeBuscaPorTick);
        foreach (var musgo in _musgos) Atualizar(musgo);

        if (!_haConcluidas) return;
        _tarefas.RemoveAll(t => t.Estado == EstadoTarefa.Concluida);
        _haConcluidas = false;
    }

    private void Atualizar(Musgo musgo)
    {
        musgo.PosicaoAnterior = musgo.Posicao;
        if (!_navegacao.PodeFicar(musgo.Celula)) Reposicionar(musgo);
        if (CairMusgo(musgo) || Recuperar(musgo)) return;
        UsarEscada(musgo);
        // Quem está à toa olha o quadro 5 vezes por segundo, cada um na sua vez.
        if (musgo.Tarefa is null && (_tick + musgo.Id) % 4 == 0) Escolher(musgo);
        if (musgo.Tarefa is not { } tarefa) return;

        switch (musgo.Busca)
        {
            case EstadoBusca.Falhou:
                if (TentarEscada(musgo, tarefa)) BuscarCaminho(musgo);
                else Bloquear(tarefa, Motivo.SemCaminho);
                return;
            case EstadoBusca.Achou:
                AdotarCaminho(musgo, tarefa);
                break;
            case EstadoBusca.Nenhuma when musgo.Passo < musgo.Caminho.Count:
                Andar(musgo);
                break;
            case EstadoBusca.Nenhuma:
                Trabalhar(musgo, tarefa);
                break;
        }

        if (musgo.Tarefa == tarefa) Socorrer(musgo);
    }

    // ---- Escolha ----

    private void Escolher(Musgo musgo)
    {
        musgo.Motivo = Motivo.Nenhum;

        for (var i = 0; i < _tarefas.Count; i++)
        {
            var tarefa = _tarefas[i];
            if (tarefa.Dono != musgo) continue;
            if (tarefa.Estado == EstadoTarefa.Livre && Aceitar(musgo, tarefa)) return;
            musgo.Motivo = tarefa.Motivo;
        }

        while (MaisProxima(musgo) is { } tarefa)
        {
            if (musgo.Item is not null)
            {
                musgo.Motivo = Motivo.MaosCheias;
                return;
            }
            if (Aceitar(musgo, tarefa)) return;
        }
    }

    private Tarefa? MaisProxima(Musgo musgo)
    {
        Tarefa? melhor = null;
        var menor = float.MaxValue;
        var maiorNivel = 0;
        foreach (var tarefa in _tarefas)
        {
            if (tarefa.Dono is not null || tarefa.Estado != EstadoTarefa.Livre) continue;
            var nivel = Nivel(tarefa);
            if (nivel < maiorNivel || ConferirPausa(tarefa) || !Pronta(tarefa)) continue;
            var distancia = Navegacao.Distancia(musgo.Celula, tarefa.Local);
            if (nivel > maiorNivel || distancia < menor) (melhor, menor, maiorNivel) = (tarefa, distancia, nivel);
        }
        return melhor;
    }

    private bool Aceitar(Musgo musgo, Tarefa tarefa)
    {
        var motivo = Impedimento(musgo, tarefa);
        if (motivo != Motivo.Nenhum)
        {
            Bloquear(tarefa, motivo);
            return false;
        }

        if (tarefa.Tipo == TipoTarefa.Construir) tarefa.Item = AcharBloco(musgo);
        tarefa.Estado = EstadoTarefa.Reservada;
        tarefa.Executor = musgo;
        tarefa.UltimoTeste = Agora;
        if (tarefa.Item is not null) _reservas.ReservarItem(tarefa.Item, tarefa);
        if (tarefa.Tipo is TipoTarefa.Largar or TipoTarefa.Levar && !_lugares.ContainsKey(tarefa.Destino))
            _reservas.ReservarDestino(tarefa.Destino, tarefa);
        musgo.JaTentouEscada = false;

        musgo.Tarefa = tarefa;
        musgo.Motivo = Motivo.Nenhum;
        musgo.PosicoesRecusadas.Clear();
        RegistrarProgresso(musgo);
        BuscarCaminho(musgo);
        return musgo.Tarefa == tarefa;
    }

    private Motivo Impedimento(Musgo musgo, Tarefa tarefa)
    {
        if (tarefa.Tipo >= TipoTarefa.Cavar) return ImpedimentoDeObra(musgo, tarefa);
        if (tarefa.Tipo is TipoTarefa.Pegar or TipoTarefa.Levar)
        {
            if (musgo.Item is not null) return Motivo.MaosCheias;
            if (tarefa.Item!.Carregador is not null || tarefa.Item.Quantidade == 0 || _reservas.DonoDoItem(tarefa.Item) is not null) return Motivo.ItemIndisponivel;
        }
        if (tarefa.Tipo == TipoTarefa.Largar && musgo.Item is null) return Motivo.MaosVazias;
        if (tarefa.Tipo is TipoTarefa.Largar or TipoTarefa.Levar)
        {
            if (!_navegacao.PodeFicar(tarefa.Destino)) return Motivo.DestinoInvalido;
            if (_reservas.DonoDoDestino(tarefa.Destino) is not null) return Motivo.DestinoOcupado;
            if (ItemEm(tarefa.Destino) != tarefa.Item && !Cabe(tarefa.Destino, (musgo.Item ?? tarefa.Item)!.Tipo)) return Lotado(tarefa.Destino);
        }
        return Motivo.Nenhum;
    }

    // ---- Caminho ----

    private void BuscarCaminho(Musgo musgo)
    {
        var tarefa = musgo.Tarefa!;
        _reservas.Soltar(tarefa, TipoReserva.Posicao);
        musgo.ConferindoEntrega = false;
        LimparCaminho(musgo);
        Procurar(musgo, tarefa, musgo.Celula, AlvoAtual(musgo, tarefa));
    }

    private void Procurar(Musgo musgo, Tarefa tarefa, Celula origem, Celula alvo, bool podeMontar = true)
    {
        var livres = new List<Celula>();
        var haviaLugar = false;
        var obra = alvo == tarefa.Destino && tarefa.Tipo is TipoTarefa.Cavar or TipoTarefa.Construir && !BuscandoItem(musgo, tarefa);
        var raio = tarefa.Tipo == TipoTarefa.Ir ? 0 : 1;
        var alturas = obra ? AlcanceVertical : raio;
        musgo.Candidatas.Clear();
        for (var dy = -alturas; dy <= alturas; dy++)
        for (var dz = -raio; dz <= raio; dz++)
        for (var dx = -raio; dx <= raio; dx++)
        {
            // Ninguém constrói onde está, e cavar o próprio chão fica para o último caso.
            if (obra && dx == 0 && dz == 0) continue;
            var c = new Celula(alvo.X + dx, alvo.Y + dy, alvo.Z + dz);
            if (!_navegacao.PodeFicar(c)) continue;
            haviaLugar = true;
            if (musgo.PosicoesRecusadas.Contains(c)) continue;
            if (_reservas.DonoDaPosicao(c) is { } dono && dono != tarefa) continue;
            livres.Add(c);
        }
        // Pilar isolado: o único jeito é subir nele e cavar para baixo.
        var emCima = alvo with { Y = alvo.Y + 1 };
        if (obra && !haviaLugar && tarefa.Tipo == TipoTarefa.Cavar && _navegacao.PodeFicar(emCima)) livres.Add(emCima);
        if (obra && !haviaLugar && livres.Count == 0 && podeMontar && MontarAndaime(alvo))
        {
            Procurar(musgo, tarefa, origem, alvo, false);
            return;
        }
        musgo.Candidatas.AddRange(livres);

        if (livres.Count == 0) Bloquear(tarefa, haviaLugar ? Motivo.SemEspaco : Motivo.SemCaminho);
        else _buscador.Pedir(musgo, origem, livres, tarefa.Dono is not null);
    }

    private static Celula AlvoAtual(Musgo musgo, Tarefa tarefa) =>
        BuscandoItem(musgo, tarefa) ? tarefa.Item!.Celula : tarefa.Destino;

    /// <summary>Durante a conferência da entrega, vale como se o item já estivesse nas mãos.</summary>
    private static bool BuscandoItem(Musgo musgo, Tarefa tarefa) =>
        tarefa.Item is not null && tarefa.Item != musgo.Item && !musgo.ConferindoEntrega;

    private void AdotarCaminho(Musgo musgo, Tarefa tarefa)
    {
        musgo.Busca = EstadoBusca.Nenhuma;
        if (!musgo.ConferindoEntrega)
        {
            musgo.Caminho.Clear();
            musgo.Caminho.AddRange(musgo.Rota);
            musgo.Passo = 0;
            var fim = musgo.Caminho.Count > 0 ? musgo.Caminho[^1] : musgo.Celula;
            if (!_reservas.TentarPosicao(fim, tarefa))
            {
                BuscarCaminho(musgo);
                return;
            }

            // Antes de sair, confere se também dá para chegar do item até a entrega.
            if (tarefa.Tipo is TipoTarefa.Levar or TipoTarefa.Construir && musgo.Item is null && tarefa.Estado == EstadoTarefa.Reservada)
            {
                musgo.ConferindoEntrega = true;
                Procurar(musgo, tarefa, fim, tarefa.Destino);
                return;
            }
        }

        musgo.ConferindoEntrega = false;
        tarefa.Estado = EstadoTarefa.EmExecucao;
        tarefa.Motivo = Motivo.Nenhum;
    }

    private void Andar(Musgo musgo)
    {
        var resta = (musgo.Item is null ? Velocidade : VelocidadeComCarga) * DuracaoDoTick;
        while (resta > 0f && musgo.Passo < musgo.Caminho.Count)
        {
            var proxima = musgo.Caminho[musgo.Passo];
            if (!_navegacao.PodePassar(musgo.Celula, proxima))
            {
                BuscarCaminho(musgo);
                return;
            }

            var falta = proxima.Centro - musgo.Posicao;
            var distancia = falta.Length();
            if (distancia > resta)
            {
                musgo.Posicao += falta * (resta / distancia);
                return;
            }

            resta -= distancia;
            musgo.Posicao = proxima.Centro;
            musgo.Celula = proxima;
            musgo.Passo++;
            RegistrarProgresso(musgo);
        }
    }

    // ---- Trabalho ----

    private void Trabalhar(Musgo musgo, Tarefa tarefa)
    {
        if (tarefa.Tipo == TipoTarefa.Ir)
        {
            Concluir(tarefa);
            return;
        }

        var pegando = BuscandoItem(musgo, tarefa);
        if (!pegando && tarefa.Tipo == TipoTarefa.Construir && !PodeErguer(musgo, tarefa)) return;

        musgo.Trabalho += DuracaoDoTick;
        RegistrarProgresso(musgo);
        if (musgo.Trabalho < (pegando ? DuracaoDoManuseio : Duracao(tarefa))) return;
        musgo.Trabalho = 0f;

        if (pegando)
        {
            // O posto pode ter gasto o monte enquanto alguém vinha buscá-lo.
            if (tarefa.Item!.Quantidade == 0)
            {
                Bloquear(tarefa, Motivo.ItemIndisponivel);
                return;
            }
            Pegar(musgo, tarefa);
            ReverTarefasDeItens();
            if (tarefa.Tipo == TipoTarefa.Pegar) Concluir(tarefa);
            else BuscarCaminho(musgo);
            return;
        }

        if (tarefa.Tipo >= TipoTarefa.Cavar)
        {
            TerminarObra(musgo, tarefa);
            return;
        }

        if (!_navegacao.PodeFicar(tarefa.Destino) || !Cabe(tarefa.Destino, musgo.Item!.Tipo))
        {
            Bloquear(tarefa, _navegacao.PodeFicar(tarefa.Destino) ? Lotado(tarefa.Destino) : Motivo.DestinoInvalido);
            return;
        }

        var carga = musgo.Item!;
        musgo.Item = null;
        Concluir(tarefa);
        PorNoChao(carga, tarefa.Destino);
    }

    // ---- Fim, bloqueio e socorro ----

    private void Concluir(Tarefa tarefa)
    {
        _haConcluidas = true;
        Soltar(tarefa, EstadoTarefa.Concluida);
    }

    private void Bloquear(Tarefa tarefa, Motivo motivo)
    {
        // Pedido interno para abrir espaço: se não deu, desfaz-se, e quem precisar pede de novo.
        if (tarefa is { Automatica: true, Dono: not null })
        {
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
        if (tarefa.Executor is not { } musgo) return;

        tarefa.Executor = null;
        musgo.Tarefa = null;
        musgo.Motivo = tarefa.Dono == musgo ? tarefa.Motivo : Motivo.Nenhum;
        LimparCaminho(musgo);
        if (tarefa.Tipo is TipoTarefa.Levar or TipoTarefa.Construir && musgo.Item is { } carga && carga == tarefa.Item)
        {
            musgo.Item = null;
            PorNoChao(carga, musgo.Celula, true);
        }
        if (tarefa.Tipo == TipoTarefa.Construir) tarefa.Item = null;
    }

    private void LimparCaminho(Musgo musgo)
    {
        _buscador.Desistir(musgo);
        musgo.Busca = EstadoBusca.Nenhuma;
        musgo.Caminho.Clear();
        musgo.Passo = 0;
        musgo.Trabalho = 0f;
    }

    private void RegistrarProgresso(Musgo musgo)
    {
        musgo.UltimoProgresso = Agora;
        musgo.EtapaDeSocorro = 0;
        musgo.Tarefa!.ValidadeDasReservas = Agora + ValidadeDaReserva;
    }

    /// <summary>Sem progresso: 3 s, novo caminho; 6 s, outra posição. Aos 10 s a reserva vence e a tarefa é devolvida.</summary>
    private void Socorrer(Musgo musgo)
    {
        if (musgo.Busca == EstadoBusca.Pendente) return;
        var parado = Agora - musgo.UltimoProgresso;
        if (parado >= EsperaOutraPosicao && musgo.EtapaDeSocorro < 2)
        {
            musgo.EtapaDeSocorro = 2;
            if (musgo.Caminho.Count > 0) musgo.PosicoesRecusadas.Add(musgo.Caminho[^1]);
            BuscarCaminho(musgo);
        }
        else if (parado >= EsperaNovoCaminho && musgo.EtapaDeSocorro < 1)
        {
            musgo.EtapaDeSocorro = 1;
            BuscarCaminho(musgo);
        }
    }

    // ---- Mudanças no terreno e nos itens ----

    private void AoMudarBloco(int x, int y, int z)
    {
        _buscador.AoMudarBloco(x, y, z);
        DesfazerPostoSobre(x, y, z);
        if (_pontes.Count > 0) ConferirPontes(x, y, z);

        foreach (var musgo in _musgos)
            if (musgo.Tarefa is not null && musgo.Busca != EstadoBusca.Pendente && CaminhoPassaPor(musgo, x, y, z))
                BuscarCaminho(musgo);

        foreach (var c in (ReadOnlySpan<Celula>)[new(x, y, z), new(x, y - 1, z), new(x, y + 1, z)])
        {
            if (_navegacao.PodeFicar(c) || !_itensNoChao.Remove(c, out var item)) continue;
            PorNoChao(item, c);
            // O item mudou de lugar: quem ia buscá-lo precisa de outra rota.
            if (_reservas.DonoDoItem(item)?.Executor is { } musgo) BuscarCaminho(musgo);
        }

        TestarDeNovo(m => m is Motivo.SemCaminho or Motivo.SemEspaco or Motivo.SemProgresso or Motivo.DestinoInvalido or Motivo.PlantaEmCima or Motivo.SemApoio);
    }

    private static bool CaminhoPassaPor(Musgo musgo, int x, int y, int z)
    {
        for (var i = musgo.Passo; i < musgo.Caminho.Count; i++)
        {
            var c = musgo.Caminho[i];
            if (Math.Abs(c.X - x) <= 1 && Math.Abs(c.Z - z) <= 1 && y >= c.Y - 1 && y <= c.Y + 2) return true;
        }
        return false;
    }

    private void ReverTarefasDeItens() =>
        TestarDeNovo(m => m is Motivo.ItemIndisponivel or Motivo.MaosCheias or Motivo.MaosVazias or Motivo.DestinoOcupado or Motivo.EstradoCheio or Motivo.FaltaBloco);

    private void TestarDeNovo(Func<Motivo, bool> afeta)
    {
        foreach (var tarefa in _tarefas)
            if (tarefa.Estado == EstadoTarefa.Bloqueada && afeta(tarefa.Motivo))
                tarefa.ProximoTeste = Math.Min(tarefa.ProximoTeste, tarefa.UltimoTeste + IntervaloMinimoDeTeste);
    }

    private void Reposicionar(Musgo musgo)
    {
        var altura = musgo.Posicao.Y;
        musgo.Celula = _navegacao.Assentar(musgo.Celula);
        if (!musgo.Caindo) (musgo.VelocidadeDeQueda, musgo.InicioDaQueda) = (0f, altura);
        musgo.Caindo = altura > musgo.Celula.Y;
        musgo.Posicao = musgo.Celula.Centro with { Y = Math.Max(altura, musgo.Celula.Y) };
        if (musgo.Tarefa is not null) BuscarCaminho(musgo);
    }
}
