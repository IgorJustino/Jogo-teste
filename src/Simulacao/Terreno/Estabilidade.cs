using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>
/// Diz quais blocos se sustentam. Cada bloco guarda a distância até um apoio firme: sobre outro
/// bloco, herda a distância dele; em balanço, é a do vizinho mais 1. Acima do alcance, ele cai.
/// O apoio só passa entre duas células se as duas faces que se tocam forem cheias: a de uma peça vem
/// da forma dela, e cubos e terreno fecham todas. Células da mesma peça sempre se ligam. A mão-francesa passa o
/// apoio do muro em que se prende sem somar balanço: o que fica em cima dela conta como apoiado no muro.
/// </summary>
public sealed class Estabilidade
{
    /// <summary>Quantos blocos uma construção avança na horizontal além do apoio.</summary>
    public const int Alcance = 3;

    public const byte SemApoio = byte.MaxValue;

    private readonly Mundo _mundo;
    private readonly byte[] _distancias;
    private readonly HashSet<(int X, int Y, int Z)> _soltos = [];

    // Reaproveitados a cada mudança para não alocar durante o jogo.
    private HashSet<(int X, int Z)> _mudaram = [];
    private HashSet<(int X, int Z)> _mudaramAcima = [];
    private readonly Dictionary<(int X, int Z), byte> _regiao = [];

    /// <summary>Blocos sem apoio que ainda estão no lugar.</summary>
    public IReadOnlyCollection<(int X, int Y, int Z)> Soltos => _soltos;

    public Estabilidade(Mundo mundo)
    {
        _mundo = mundo;
        _distancias = new byte[mundo.Largura * mundo.Altura * mundo.Profundidade];
        for (var y = 0; y < mundo.Altura; y++) CalcularCamada(y);
        mundo.BlocoMudou += AoMudarBloco;
    }

    public byte Distancia(int x, int y, int z) => _mundo.Contem(x, y, z) ? _distancias[Indice(x, y, z)] : SemApoio;

    /// <summary>
    /// Distância que um bloco teria se fosse posto aqui agora. Com <paramref name="nova"/>, a célula é parte
    /// dessa peça, ainda fora do mapa, e o apoio segue as faces dela.
    /// </summary>
    public byte DistanciaSe(int x, int y, int z, Peca? nova = null) => (byte)Math.Min(DeBaixo(x, y, z, nova), DosLados(x, y, z, nova));

    private byte DeBaixo(int x, int y, int z, Peca? nova = null) =>
        y == 0 ? (byte)0 : Passagem(x, y, z, 0, -1, 0, nova, null) == 0 ? Distancia(x, y - 1, z) : SemApoio;

    private byte DosLados(int x, int y, int z, Peca? nova = null)
    {
        var menor = Math.Min(Math.Min(Vizinho(x, y, z, 1, 0, nova), Vizinho(x, y, z, -1, 0, nova)),
            Math.Min(Vizinho(x, y, z, 0, 1, nova), Vizinho(x, y, z, 0, -1, nova)));
        return menor <= Alcance ? (byte)menor : SemApoio;
    }

    private int Vizinho(int x, int y, int z, int dx, int dz, Peca? nova)
    {
        var custo = Passagem(x, y, z, dx, 0, dz, nova, null);
        return custo < 0 ? SemApoio : Distancia(x + dx, y, z + dz) + custo;
    }

    /// <summary>Passar pela ponta de um meio-arco custa isto em balanço, em vez de 1.</summary>
    public const int CustoDaPonta = 2;

    /// <summary>
    /// Quanto custa o apoio passar da célula para a vizinha no sentido (dx, dy, dz): 0 de cima para baixo e entre a
    /// mão-francesa e o muro, 1 de lado, <see cref="CustoDaPonta"/> pela ponta de um meio-arco, e -1 se não passa. Sem peças, sempre passa. As peças
    /// dadas valem no lugar das do mapa, para prever obras que ainda não foram feitas.
    /// </summary>
    public int Passagem(int x, int y, int z, int dx, int dy, int dz, Peca? daqui, Peca? dali)
    {
        var lateral = dy == 0 ? 1 : 0;
        var a = daqui ?? _mundo.PecaEm(new Celula(x, y, z));
        var b = dali ?? _mundo.PecaEm(new Celula(x + dx, y + dy, z + dz));
        if (a == b) return lateral;
        Celula ca = new(x, y, z), cb = new(x + dx, y + dy, z + dz);
        if (!(a?.FechaPara(ca, dx, dy, dz) ?? true) || !(b?.FechaPara(cb, -dx, -dy, -dz) ?? true)) return -1;
        if (lateral == 1 && (a?.PresaPara(dx, dz) == true || b?.PresaPara(-dx, -dz) == true)) return 0;
        return a?.PontaPara(ca, dx, dz) == true || b?.PontaPara(cb, -dx, -dz) == true ? CustoDaPonta : lateral;
    }

    private void CalcularCamada(int y)
    {
        var haBalanco = false;
        for (var z = 0; z < _mundo.Profundidade; z++)
        for (var x = 0; x < _mundo.Largura; x++)
        {
            var cheio = _mundo.Obter(x, y, z) != CatalogoBlocos.Ar;
            var distancia = cheio ? DeBaixo(x, y, z) : SemApoio;
            _distancias[Indice(x, y, z)] = distancia;
            haBalanco |= cheio && distancia > 0;
        }
        if (!haBalanco) return;

        for (var passo = 0; passo <= Alcance; passo++)
        for (var z = 0; z < _mundo.Profundidade; z++)
        for (var x = 0; x < _mundo.Largura; x++)
        {
            if (_mundo.Obter(x, y, z) == CatalogoBlocos.Ar) continue;
            ref var distancia = ref _distancias[Indice(x, y, z)];
            distancia = Math.Min(distancia, DosLados(x, y, z));
            if (passo < Alcance) continue;
            if (distancia == SemApoio) _soltos.Add((x, y, z));
        }
    }

    /// <summary>
    /// Refaz a camada da mudança e sobe enquanto alguma distância mudar. Em cada camada basta olhar
    /// até o alcance em volta: mais longe que isso, o bloco não dependia do que mudou.
    /// </summary>
    private void AoMudarBloco(int x, int yInicial, int z)
    {
        // A mão-francesa fica um passo além do bloco em que se prende, sem somar balanço: olha-se um bloco mais longe.
        var raio = Alcance + (_mundo.TemMaoFrancesa ? 1 : 0);
        _mudaram.Clear();
        _mudaram.Add((x, z));
        for (var y = yInicial; y < _mundo.Altura && _mudaram.Count > 0; y++)
        {
            _regiao.Clear();
            foreach (var (mx, mz) in _mudaram)
                for (var dz = -raio; dz <= raio; dz++)
                for (var dx = -(raio - Math.Abs(dz)); dx <= raio - Math.Abs(dz); dx++)
                    if (_mundo.Contem(mx + dx, y, mz + dz))
                        _regiao.TryAdd((mx + dx, mz + dz), Distancia(mx + dx, y, mz + dz));

            foreach (var (rx, rz) in _regiao.Keys)
                _distancias[Indice(rx, y, rz)] = Cheio(rx, y, rz) ? DeBaixo(rx, y, rz) : SemApoio;

            for (var passo = 0; passo < raio; passo++)
                foreach (var (rx, rz) in _regiao.Keys)
                {
                    if (!Cheio(rx, y, rz)) continue;
                    ref var distancia = ref _distancias[Indice(rx, y, rz)];
                    distancia = Math.Min(distancia, DosLados(rx, y, rz));
                }

            _mudaramAcima.Clear();
            foreach (var ((rx, rz), antes) in _regiao)
            {
                var agora = _distancias[Indice(rx, y, rz)];
                if (agora == SemApoio && Cheio(rx, y, rz)) _soltos.Add((rx, y, rz));
                else _soltos.Remove((rx, y, rz));
                if (agora != antes) _mudaramAcima.Add((rx, rz));
            }
            (_mudaram, _mudaramAcima) = (_mudaramAcima, _mudaram);
        }
    }

    private bool Cheio(int x, int y, int z) => _mundo.Obter(x, y, z) != CatalogoBlocos.Ar;

    private int Indice(int x, int y, int z) => x + _mundo.Largura * (z + _mundo.Profundidade * y);
}
