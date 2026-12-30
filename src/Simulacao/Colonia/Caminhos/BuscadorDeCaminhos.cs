namespace Simulacao.Colonia;

/// <summary>
/// Calcula rotas com A*: explora primeiro as células que parecem mais perto do destino.
/// O trabalho é repartido entre ticks, com um limite de células por vez, para não travar o jogo.
/// </summary>
internal sealed class BuscadorDeCaminhos
{
    private sealed record Pedido(Gelmo Gelmo, Celula Origem, List<Celula> Destinos, bool ComCarga);

    private const int LimiteDaExtensao = 1500;

    private readonly LinkedList<Pedido> _fila = [];
    private readonly Dictionary<Gelmo, Pedido> _pendentes = [];
    private readonly PriorityQueue<Celula, float> _abertos = new();
    private readonly Navegacao _navegacao;

    // Um valor por célula do mapa. A marca diz em qual busca o valor foi escrito,
    // o que evita limpar milhões de posições a cada nova busca.
    private readonly float[] _custo;
    private readonly int[] _anterior;
    private readonly int[] _marca;
    private int _buscaAtual;

    // Região alcançável vista na última busca que explorou tudo. Pode conter células a mais
    // (se o terreno a dividiu), nunca a menos: quem está fora dela com certeza não é alcançável.
    private readonly bool[] _alcance;
    private readonly List<int> _visitados = [];
    private readonly Stack<Celula> _expandir = [];
    private bool _temAlcance;
    private bool _terrenoMudouNaBusca;

    private Pedido? _atual;
    private float _folga;

    public BuscadorDeCaminhos(Navegacao navegacao)
    {
        _navegacao = navegacao;
        var mundo = navegacao.Mundo;
        var total = mundo.Largura * mundo.Altura * mundo.Profundidade;
        (_custo, _anterior, _marca) = (new float[total], new int[total], new int[total]);
        _alcance = new bool[total];
    }

    public void Pedir(Gelmo gelmo, Celula origem, List<Celula> destinos, bool urgente, bool comCarga = false)
    {
        Desistir(gelmo);
        var pedido = new Pedido(gelmo, origem, destinos, comCarga);
        _pendentes[gelmo] = pedido;
        gelmo.Busca = EstadoBusca.Pendente;
        if (urgente) _fila.AddFirst(pedido);
        else _fila.AddLast(pedido);
    }

    public void Desistir(Gelmo gelmo)
    {
        if (!_pendentes.Remove(gelmo, out var pedido)) return;
        gelmo.Busca = EstadoBusca.Nenhuma;
        if (_atual == pedido) _atual = null;
        else _fila.Remove(pedido);
    }

    public void Processar(int celulas)
    {
        Span<(Celula Celula, float Custo)> vizinhos = stackalloc (Celula, float)[Navegacao.MaximoDeVizinhos];
        while (celulas > 0)
        {
            if (_atual is null && !Comecar()) return;
            celulas--;

            if (!_abertos.TryDequeue(out var celula, out var prioridade))
            {
                GuardarAlcance();
                Terminar(EstadoBusca.Falhou);
                continue;
            }

            var indice = Indice(celula);
            // Entrada antiga: a célula já foi alcançada por um caminho mais curto.
            if (prioridade > _custo[indice] + Estimativa(celula) + 0.001f) continue;

            if (_atual!.Destinos.Contains(celula))
            {
                Refazer(celula);
                Terminar(EstadoBusca.Achou);
                continue;
            }

            foreach (var (vizinho, passo) in vizinhos[.._navegacao.Vizinhos(celula, vizinhos, _atual.ComCarga)])
            {
                var custo = _custo[indice] + passo + _navegacao.Desvio(vizinho);
                var i = Indice(vizinho);
                if (_marca[i] != _buscaAtual) _visitados.Add(i);
                else if (_custo[i] <= custo) continue;
                (_marca[i], _custo[i], _anterior[i]) = (_buscaAtual, custo, indice);
                _abertos.Enqueue(vizinho, custo + Estimativa(vizinho));
            }
        }
    }

    private bool Comecar()
    {
        while (true)
        {
            if (_fila.First is not { } primeiro) return false;
            _fila.RemoveFirst();
            _atual = primeiro.Value;
            if (!ForaDeAlcance(_atual)) break;
            Terminar(EstadoBusca.Falhou);
        }

        _terrenoMudouNaBusca = false;
        _abertos.Clear();
        _buscaAtual++;
        _folga = _atual.Destinos.Max(d => Navegacao.Distancia(d, _atual.Destinos[0]));
        var origem = Indice(_atual.Origem);
        (_marca[origem], _custo[origem]) = (_buscaAtual, 0f);
        _visitados.Clear();
        _visitados.Add(origem);
        _abertos.Enqueue(_atual.Origem, Estimativa(_atual.Origem));
        return true;
    }

    /// <summary>Se a mudança ligou células novas à região alcançável, estende a região até elas.</summary>
    public void AoMudarBloco(int x, int y, int z)
    {
        _terrenoMudouNaBusca = true;
        if (!_temAlcance) return;

        Span<(Celula Celula, float Custo)> vizinhos = stackalloc (Celula, float)[Navegacao.MaximoDeVizinhos];
        for (var dy = -2; dy <= 2; dy++)
        for (var dz = -1; dz <= 1; dz++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var c = new Celula(x + dx, y + dy, z + dz);
            if (!_navegacao.PodeFicar(c) || _alcance[Indice(c)]) continue;
            foreach (var (vizinho, _) in vizinhos[.._navegacao.Vizinhos(c, vizinhos)])
            {
                if (!_alcance[Indice(vizinho)]) continue;
                _alcance[Indice(c)] = true;
                _expandir.Push(c);
                break;
            }
        }

        var restantes = LimiteDaExtensao;
        while (_expandir.TryPop(out var celula))
        {
            if (--restantes < 0)
            {
                // Ligou-se a uma área grande: esquece a região em vez de travar o quadro percorrendo tudo.
                _expandir.Clear();
                _temAlcance = false;
                return;
            }
            foreach (var (vizinho, _) in vizinhos[.._navegacao.Vizinhos(celula, vizinhos)])
            {
                ref var alcancada = ref _alcance[Indice(vizinho)];
                if (alcancada) continue;
                alcancada = true;
                _expandir.Push(vizinho);
            }
        }
    }

    /// <summary>A última exploração completa partiu da mesma região desta célula e continua valendo.</summary>
    public bool ConheceRegiao(Celula origem) => _temAlcance && _alcance[Indice(origem)];

    public bool Alcancavel(Celula c) => _navegacao.Mundo.Contem(c.X, c.Y, c.Z) && _alcance[Indice(c)];

    private bool ForaDeAlcance(Pedido pedido)
    {
        if (!_temAlcance || !_alcance[Indice(pedido.Origem)]) return false;
        foreach (var destino in pedido.Destinos)
            if (_alcance[Indice(destino)]) return false;
        return true;
    }

    private void GuardarAlcance()
    {
        // Com o terreno mudando no meio, a exploração pode ter perdido células.
        if (_terrenoMudouNaBusca) return;
        Array.Clear(_alcance);
        foreach (var i in _visitados) _alcance[i] = true;
        _temAlcance = true;
    }

    private void Terminar(EstadoBusca resultado)
    {
        _atual!.Gelmo.Busca = resultado;
        _pendentes.Remove(_atual.Gelmo);
        _atual = null;
    }

    private void Refazer(Celula fim)
    {
        var caminho = _atual!.Gelmo.Rota;
        caminho.Clear();
        var origem = Indice(_atual.Origem);
        for (var i = Indice(fim); i != origem; i = _anterior[i]) caminho.Add(CelulaDe(i));
        caminho.Reverse();
    }

    private int Indice(Celula c) => c.X + _navegacao.Mundo.Largura * (c.Z + _navegacao.Mundo.Profundidade * c.Y);

    private Celula CelulaDe(int indice)
    {
        var (resto, x) = Math.DivRem(indice, _navegacao.Mundo.Largura);
        var (y, z) = Math.DivRem(resto, _navegacao.Mundo.Profundidade);
        return new Celula(x, y, z);
    }

    // Nunca maior que o custo real; por isso o caminho encontrado é o mais curto.
    private float Estimativa(Celula c) => Math.Max(0f, Navegacao.Distancia(c, _atual!.Destinos[0]) - _folga);
}
