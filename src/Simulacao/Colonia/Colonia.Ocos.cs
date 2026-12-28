namespace Simulacao.Colonia;

// Os Ocos: entram pela borda, derrubam o que fecha o caminho, arrancam o Coração e fogem com ele.
public sealed partial class Colonia
{
    public const string Coracao = "base:coracao";
    public const string CristalDoCoracao = "base:cristal_coracao";

    private const float VelocidadeDoOco = 2f;
    private const float VelocidadeComOCristal = 1.3f;
    private const float IntervaloDoGolpe = 1.2f;
    private const float GolpeEmGelmo = 10f;
    private const float GolpeEmObra = 12f;
    private const float ResistenciaPorDureza = 120f;
    private const float ResistenciaDePosto = 150f;
    private const float ResistenciaDePlanta = 80f;
    private const float SegundosParaArrancar = 4f;
    private const float SegundosParaPegar = 1f;
    private const float DesisteEm = 60f;
    private const int QuedaMaximaDoOco = 4;
    private const int PassosDaBuscaPorTick = 800;

    private readonly record struct Barreira(Celula Celula, Posto? Posto, float Resta);

    private readonly List<Oco> _ocos = [];
    private readonly Dictionary<Celula, float> _danos = [];
    private readonly List<Barreira> _barreiras = [];
    private readonly Dictionary<Celula, Posto> _portas = [];
    private int _ocosQueVieram;

    public IReadOnlyList<Oco> Ocos => _ocos;

    /// <summary>Um Oco saiu do mapa com o Coração: a partida acabou, e o tempo para.</summary>
    public bool Acabou { get; private set; }

    public event Action<Oco>? OcoCaiu;

    /// <summary>Um golpe acertou alguém ou alguma coisa neste ponto.</summary>
    public event Action<System.Numerics.Vector3>? Golpeou;

    /// <summary>Faz um Oco entrar por uma das bordas. Null se não houver lugar para ele.</summary>
    public Oco? ChamarOco()
    {
        var mundo = _navegacao.Mundo;
        var meio = _postos.Find(p => p.Tipo.Id == Coracao)?.Canto ?? new Celula(mundo.Largura / 2, 0, mundo.Profundidade / 2);
        for (var tentativa = 0; tentativa < 2; tentativa++)
        {
            var z = (_ocosQueVieram + tentativa) % 2 == 0 ? 0 : mundo.Profundidade - 1;
            for (var i = 0; i < 2 * mundo.Largura; i++)
            {
                var x = meio.X + (i % 2 == 0 ? i / 2 : -(i + 1) / 2);
                if (x < 0 || x >= mundo.Largura) continue;
                var c = new Celula(x, mundo.AlturaDoChao(x, z), z);
                if (!_navegacao.PodeFicar(c) || c.Y > meio.Y + 8) continue;
                var oco = new Oco { Id = _proximoId++, Saida = c, Celula = c, Posicao = c.Centro, PosicaoAnterior = c.Centro };
                _ocos.Add(oco);
                _ocosQueVieram++;
                return oco;
            }
        }
        return null;
    }

    private void AtualizarOcos()
    {
        if (_ocos.Count == 0) return;
        _portas.Clear();
        foreach (var posto in _postos)
            if (posto is { Pronto: true, Tipo.Porta: not null })
                foreach (var c in posto.Vao()) _portas[c] = posto;
        for (var i = _ocos.Count - 1; i >= 0 && !Acabou; i--) Atualizar(_ocos[i]);
    }

    private void Atualizar(Oco oco)
    {
        oco.PosicaoAnterior = oco.Posicao;
        (oco.Golpe, oco.Arrancando) = (null, false);
        if (!Pisa(oco.Celula) || _navegacao.Cheio(oco.Celula.X, oco.Celula.Y, oco.Celula.Z))
        {
            // O chão sumiu, ou algo tomou o lugar dele.
            oco.Celula = _navegacao.Assentar(oco.Celula);
            EsquecerRota(oco);
        }

        // Quem o ataca leva troco, menos quando ele foge com o cristal nos braços.
        if (!oco.ComCoracao && QuemEnfrenta(oco) is { } gelmo)
        {
            if (Golpear(oco, gelmo.Posicao)) Ferir(gelmo, GolpeEmGelmo);
            return;
        }

        if (AlvoDoOco(oco) is not var (alvo, raio))
        {
            Perder(oco);
            return;
        }
        if (BuscaDoOco.Chegou(oco.Celula, alvo, raio) && Encostou(oco))
        {
            if (oco.Celula == oco.Saida && oco.ComCoracao) Acabou = true;
            else Arrancar(oco, alvo);
            return;
        }

        if (oco.Busca is { } busca)
        {
            if (busca.Processar(PassosDaBuscaPorTick, oco.Rota) is not { } achou) return;
            (oco.Busca, oco.Passo, oco.SemCaminho) = (null, 0, !achou);
            if (!achou) (oco.ProximaBusca, _) = (Agora + 5, oco.Rota);
        }
        if (oco.Passo >= oco.Rota.Count || Navegacao.Distancia(alvo, oco.AlvoDaRota) > 1.5f)
        {
            if (oco.SemCaminho) Perder(oco);
            if (Agora < oco.ProximaBusca) return;
            EsquecerRota(oco);
            oco.AlvoDaRota = alvo;
            oco.Busca = new BuscaDoOco(oco.Celula, alvo, raio, PassosDoOco);
            return;
        }
        oco.Perdido = 0f;
        Avancar(oco, oco.Rota[oco.Passo]);
    }

    private static bool Encostou(Oco oco) => (oco.Celula.Centro - oco.Posicao).LengthSquared() < 0.01f;

    private static void EsquecerRota(Oco oco)
    {
        oco.Rota.Clear();
        (oco.Passo, oco.Busca) = (0, null);
    }

    private (Celula Celula, int Raio)? AlvoDoOco(Oco oco)
    {
        if (oco.ComCoracao) return (oco.Saida, 0);
        foreach (var item in _itens)
            if (item is { Tipo: CristalDoCoracao, Quantidade: > 0 }) return (item.Carregador?.Celula ?? item.Celula, 1);
        foreach (var posto in _postos)
            if (posto is { Tipo.Id: Coracao, SemCristal: false })
                return (new Celula(posto.Canto.X + posto.Largura / 2, posto.Canto.Y, posto.Canto.Z + posto.Profundidade / 2), 1 + posto.Largura / 2);
        return null;
    }

    private Gelmo? QuemEnfrenta(Oco oco)
    {
        foreach (var gelmo in _gelmos)
            if (!gelmo.Desmaiado && (gelmo.Inimigo == oco || gelmo.Item is { Tipo: CristalDoCoracao }) && Junto(gelmo.Celula, oco.Celula)) return gelmo;
        return null;
    }

    private static bool Junto(Celula a, Celula b) => Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Z - b.Z) <= 1 && Math.Abs(a.Y - b.Y) <= 1;

    /// <summary>Sem alvo ou sem caminho por tempo demais, a névoa se desfaz. O cristal, se estiver com ele, fica no chão.</summary>
    private void Perder(Oco oco)
    {
        oco.Perdido += DuracaoDoTick;
        if (oco.Perdido >= DesisteEm) Derrubar(oco);
    }

    /// <summary>Devolve true no instante em que o golpe acerta.</summary>
    private bool Golpear(Oco oco, System.Numerics.Vector3 onde)
    {
        oco.Golpe = onde;
        oco.Tempo += DuracaoDoTick;
        if (oco.Tempo < IntervaloDoGolpe) return false;
        oco.Tempo = 0f;
        Golpeou?.Invoke(onde);
        return true;
    }

    private void Arrancar(Oco oco, Celula alvo)
    {
        oco.Arrancando = true;
        oco.Tempo += DuracaoDoTick;
        var solto = _itens.Find(i => i is { Tipo: CristalDoCoracao, Quantidade: > 0, Carregador: null });
        if (oco.Tempo < (solto is null ? SegundosParaArrancar : SegundosParaPegar)) return;
        oco.Tempo = 0f;

        if (solto is not null)
        {
            CancelarAutomaticas(t => t.Item == solto);
            if (_reservas.DonoDoItem(solto) is { } dono) Bloquear(dono, Motivo.ItemIndisponivel);
            solto.Quantidade = 0;
            Remover(solto);
        }
        else if (_postos.Find(p => p is { Tipo.Id: Coracao, SemCristal: false }) is { } caldeira) caldeira.SemCristal = true;
        else return;
        oco.ComCoracao = true;
        EsquecerRota(oco);
    }

    private void Avancar(Oco oco, Celula proxima)
    {
        if (!Pisa(proxima))
        {
            EsquecerRota(oco);
            return;
        }
        _barreiras.Clear();
        ListarBarreiras(oco.Celula, proxima, _barreiras);
        if (_barreiras.Count > 0)
        {
            var barreira = _barreiras[0];
            if (float.IsPositiveInfinity(barreira.Resta)) EsquecerRota(oco);
            else if (Golpear(oco, barreira.Celula.Centro + new System.Numerics.Vector3(0, 0.5f, 0))) Danificar(barreira);
            return;
        }

        var naAgua = _navegacao.Agua.Cobre(proxima.X, proxima.Y, proxima.Z);
        var resta = (oco.ComCoracao ? VelocidadeComOCristal : VelocidadeDoOco) * (naAgua ? 0.5f : 1f) * DuracaoDoTick;
        var falta = proxima.Centro - oco.Posicao;
        var distancia = falta.Length();
        oco.Tempo = 0f;
        if (distancia > resta)
        {
            oco.Posicao += falta * (resta / distancia);
            return;
        }
        (oco.Posicao, oco.Celula) = (proxima.Centro, proxima);
        oco.Passo++;
    }

    private bool Pisa(Celula c) =>
        (_navegacao.Cheio(c.X, c.Y - 1, c.Z) || _navegacao.TemPonte(c) || _navegacao.TemEscada(c)) && !_navegacao.FundoDemais(c);

    /// <summary>O que precisa cair para ir de uma célula à vizinha, na ordem em que ele bate.</summary>
    private void ListarBarreiras(Celula de, Celula para, List<Barreira> lista)
    {
        if (para.Y > de.Y) Bloco(de with { Y = de.Y + 2 });
        for (var y = Math.Max(para.Y + 1, de.Y + 1); y >= para.Y; y--) Bloco(para with { Y = y });

        var fechada = _portas.GetValueOrDefault(para);
        if (fechada is not null) lista.Add(new Barreira(para, fechada, fechada.Tipo.Porta!.Resistencia - fechada.Dano));
        else if (_navegacao.TemObstaculo(para))
        {
            var posto = _lugares.ContainsKey(para) ? _postos.Find(p => p.Celulas().Any(l => l.Celula == para)) : null;
            lista.Add(posto is { Tipo.Fixo: true } ? new Barreira(para, posto, float.PositiveInfinity)
                : posto is not null ? new Barreira(para, posto, ResistenciaDePosto - posto.Dano)
                : new Barreira(para, null, ResistenciaDePlanta - _danos.GetValueOrDefault(para)));
        }

        void Bloco(Celula c)
        {
            if (!_navegacao.Cheio(c.X, c.Y, c.Z)) return;
            var resta = c.Y < 1 || SobPostoFixo(c) ? float.PositiveInfinity : (TipoEm(c)?.Dureza ?? 1f) * ResistenciaPorDureza - _danos.GetValueOrDefault(c);
            lista.Add(new Barreira(c, null, resta));
        }
    }

    private void Danificar(Barreira b)
    {
        var caiu = b.Resta <= GolpeEmObra;
        if (b.Posto is { } posto)
        {
            posto.Dano += GolpeEmObra;
            // Do que foi derrubado, só metade se aproveita.
            if (caiu) Retirar(posto, 0.5f);
            if (caiu) _portas.Remove(b.Celula);
            return;
        }
        if (!caiu)
        {
            _danos[b.Celula] = _danos.GetValueOrDefault(b.Celula) + GolpeEmObra;
            return;
        }

        _danos.Remove(b.Celula);
        var c = b.Celula;
        if (!_navegacao.Cheio(c.X, c.Y, c.Z))
        {
            if (_obras.GetValueOrDefault(c) is { Tipo: TipoTarefa.Coletar } coletar) Encerrar(coletar);
            ColherPlanta(c);
            return;
        }
        var bloco = _navegacao.Mundo.Obter(c.X, c.Y, c.Z);
        if (_obras.GetValueOrDefault(c) is { Tipo: TipoTarefa.Cavar } cavar) Encerrar(cavar);
        TirarPlanta(c with { Y = c.Y + 1 });
        _navegacao.Mundo.Definir(c.X, c.Y, c.Z, Conteudo.CatalogoBlocos.Ar);
        SoltarMaterial(bloco, c);
    }

    private int PassosDoOco(Celula c, List<(Celula Celula, float Custo)> passos)
    {
        Span<bool> livres = stackalloc bool[4];
        for (var i = 0; i < AoLado.Length; i++)
        {
            var lado = c with { X = c.X + AoLado[i].X, Z = c.Z + AoLado[i].Z };
            if (!_navegacao.Mundo.Contem(lado.X, lado.Y, lado.Z)) continue;
            livres[i] = _navegacao.PodeFicar(lado) && !_portas.ContainsKey(lado);
            if (Pisa(lado)) Tentar(lado);
            else if (!_navegacao.Cheio(lado.X, lado.Y, lado.Z))
                for (var y = lado.Y - 1; y >= Math.Max(1, lado.Y - QuedaMaximaDoOco); y--)
                {
                    if (!_navegacao.Cheio(lado.X, y - 1, lado.Z)) continue;
                    if (Pisa(lado with { Y = y })) Tentar(lado with { Y = y });
                    break;
                }
            // Um degrau: sobe no bloco que está na frente.
            if (_navegacao.Cheio(lado.X, lado.Y, lado.Z)) Tentar(lado with { Y = c.Y + 1 });
        }

        for (var x = 0; x < 2; x++)
        for (var z = 2; z < 4; z++)
        {
            var quina = c with { X = c.X + AoLado[x].X, Z = c.Z + AoLado[z].Z };
            if (livres[x] && livres[z] && _navegacao.PodeFicar(quina) && !_portas.ContainsKey(quina)) passos.Add((quina, 1.4142f));
        }
        return passos.Count;

        void Tentar(Celula para)
        {
            _barreiras.Clear();
            ListarBarreiras(c, para, _barreiras);
            var custo = para.Y == c.Y ? 1f : 1.4f;
            foreach (var b in _barreiras) custo += MathF.Ceiling(b.Resta / GolpeEmObra) * IntervaloDoGolpe * VelocidadeDoOco;
            if (!float.IsPositiveInfinity(custo)) passos.Add((para, custo));
        }
    }

    private void Ferir(Oco oco, float dano)
    {
        oco.Vida -= dano;
        Golpeou?.Invoke(oco.Posicao + new System.Numerics.Vector3(0, 1f, 0));
        if (oco.Vida <= 0f) Derrubar(oco);
    }

    private void Derrubar(Oco oco)
    {
        if (!_ocos.Remove(oco)) return;
        if (oco.ComCoracao) CriarItem(CristalDoCoracao, oco.Celula);
        OcoCaiu?.Invoke(oco);
    }

    // ---- A volta do Coração ----

    /// <summary>A caldeira vazia só aceita o cristal; o resto segue a regra comum.</summary>
    private bool Recebe(Celula c, Item item) =>
        (item.Tipo == CristalDoCoracao && CaldeiraVazia(c) is not null || Cabe(c, item.Tipo)) && RecebeEncomenda(c, item);

    private Posto? CaldeiraVazia(Celula c) => _postos.Find(p => p.SemCristal && p.Saidas.Contains(c));

    private void DevolverCoracao()
    {
        foreach (var item in _itens)
        {
            if (item.Tipo != CristalDoCoracao || !Disponivel(item) || _tarefas.Exists(t => t.Item == item && t.Estado != EstadoTarefa.Concluida)) continue;
            if (_postos.Find(p => p.SemCristal) is not { } caldeira) return;
            Registrar(TipoTarefa.Levar, caldeira.Saidas[0], item, null, true).Urgente = true;
            return;
        }
    }

    private bool Reacender(Item carga, Celula destino)
    {
        if (carga.Tipo != CristalDoCoracao || CaldeiraVazia(destino) is not { } caldeira) return false;
        caldeira.SemCristal = false;
        carga.Quantidade = 0;
        _itens.Remove(carga);
        return true;
    }
}
