namespace Simulacao.Colonia;

/// <summary>
/// A* que também atravessa o que dá para derrubar, com o tempo de quebrar somado ao custo.
/// Por isso o Oco contorna um muro quando compensa e derruba uma porta quando não.
/// </summary>
internal sealed class BuscaDoOco
{
    private const int LimiteDeCelulas = 200_000;

    private readonly PriorityQueue<Celula, float> _abertos = new();
    private readonly Dictionary<Celula, (float Custo, Celula Anterior)> _vistas = new();
    private readonly HashSet<Celula> _fechadas = [];
    private readonly List<(Celula Celula, float Custo)> _passos = [];
    private Func<Celula, List<(Celula Celula, float Custo)>, Passagem, int> _vizinhos = null!;
    private Celula _origem, _alvo;
    private int _raio;

    public Passagem Modo { get; private set; }

    /// <summary>Reaproveita os buffers da busca anterior, inclusive quando a escolta muda de alvo.</summary>
    public void Reiniciar(Celula origem, Celula alvo, int raio, Passagem modo, Func<Celula, List<(Celula Celula, float Custo)>, Passagem, int> vizinhos)
    {
        (Modo, _vizinhos) = (modo, vizinhos);
        (_origem, _alvo, _raio) = (origem, alvo, raio);
        _abertos.Clear();
        _vistas.Clear();
        _fechadas.Clear();
        _abertos.Enqueue(origem, 0f);
        _vistas[origem] = (0f, origem);
    }

    public static bool Chegou(Celula c, Celula alvo, int raio) =>
        Math.Max(Math.Abs(c.X - alvo.X), Math.Abs(c.Z - alvo.Z)) <= raio && Math.Abs(c.Y - alvo.Y) <= 1;

    /// <summary>Avança um pouco. Null enquanto procura; depois, se achou. A rota vai para <paramref name="rota"/>.</summary>
    public bool? Processar(int celulas, List<Celula> rota)
    {
        while (celulas-- > 0)
        {
            if (_vistas.Count > LimiteDeCelulas || !_abertos.TryDequeue(out var c, out _)) return false;
            if (!_fechadas.Add(c)) continue;
            if (Chegou(c, _alvo, _raio))
            {
                rota.Clear();
                for (; c != _origem; c = _vistas[c].Anterior) rota.Add(c);
                rota.Reverse();
                return true;
            }

            var custo = _vistas[c].Custo;
            _passos.Clear();
            _vizinhos(c, _passos, Modo);
            foreach (var (v, passo) in _passos)
            {
                var novo = custo + passo;
                if (_vistas.TryGetValue(v, out var antes) && antes.Custo <= novo) continue;
                _vistas[v] = (novo, c);
                _abertos.Enqueue(v, novo + Math.Max(0f, Navegacao.Distancia(v, _alvo) - 1.5f * _raio));
            }
        }
        return null;
    }
}
