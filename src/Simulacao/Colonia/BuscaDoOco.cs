namespace Simulacao.Colonia;

/// <summary>
/// A* que também atravessa o que dá para derrubar, com o tempo de quebrar somado ao custo.
/// Por isso o Oco contorna um muro quando compensa e derruba uma porta quando não.
/// </summary>
internal sealed class BuscaDoOco(Celula origem, Celula alvo, int raio, Func<Celula, List<(Celula Celula, float Custo)>, int> vizinhos)
{
    private const int LimiteDeCelulas = 200_000;

    private readonly PriorityQueue<Celula, float> _abertos = new([(origem, 0f)]);
    private readonly Dictionary<Celula, (float Custo, Celula Anterior)> _vistas = new() { [origem] = (0f, origem) };
    private readonly HashSet<Celula> _fechadas = [];
    private readonly List<(Celula Celula, float Custo)> _passos = [];

    public static bool Chegou(Celula c, Celula alvo, int raio) =>
        Math.Max(Math.Abs(c.X - alvo.X), Math.Abs(c.Z - alvo.Z)) <= raio && Math.Abs(c.Y - alvo.Y) <= 1;

    /// <summary>Avança um pouco. Null enquanto procura; depois, se achou. A rota vai para <paramref name="rota"/>.</summary>
    public bool? Processar(int celulas, List<Celula> rota)
    {
        while (celulas-- > 0)
        {
            if (_vistas.Count > LimiteDeCelulas || !_abertos.TryDequeue(out var c, out _)) return false;
            if (!_fechadas.Add(c)) continue;
            if (Chegou(c, alvo, raio))
            {
                rota.Clear();
                for (; c != origem; c = _vistas[c].Anterior) rota.Add(c);
                rota.Reverse();
                return true;
            }

            var custo = _vistas[c].Custo;
            _passos.Clear();
            vizinhos(c, _passos);
            foreach (var (v, passo) in _passos)
            {
                var novo = custo + passo;
                if (_vistas.TryGetValue(v, out var antes) && antes.Custo <= novo) continue;
                _vistas[v] = (novo, c);
                _abertos.Enqueue(v, novo + Math.Max(0f, Navegacao.Distancia(v, alvo) - 1.5f * raio));
            }
        }
        return null;
    }
}
