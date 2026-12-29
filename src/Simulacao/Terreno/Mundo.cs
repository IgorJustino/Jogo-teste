using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>Posição de um pedaço (chunk) na grade de pedaços.</summary>
public readonly record struct PosicaoPedaco(int X, int Y, int Z);

/// <summary>
/// Grade limitada de blocos de 1 m, com Y para cima. É dividida em pedaços de 16³ para
/// que uma mudança só obrigue a refazer o desenho de uma parte pequena do mapa.
/// </summary>
public sealed class Mundo
{
    public const int LadoPedaco = 16;

    private readonly byte[] _blocos;
    private readonly HashSet<PosicaoPedaco> _alterados = [];

    /// <summary>Avisa a posição de cada bloco trocado durante o jogo.</summary>
    public event Action<int, int, int>? BlocoMudou;

    public int Largura { get; }
    public int Altura { get; }
    public int Profundidade { get; }

    public Mundo(int largura, int altura, int profundidade)
    {
        foreach (var medida in (ReadOnlySpan<int>)[largura, altura, profundidade])
            if (medida <= 0 || medida % LadoPedaco != 0)
                throw new ArgumentException($"As medidas do mundo devem ser múltiplos positivos de {LadoPedaco}.");

        (Largura, Altura, Profundidade) = (largura, altura, profundidade);
        _blocos = new byte[largura * altura * profundidade];
    }

    public bool Contem(int x, int y, int z) =>
        (uint)x < (uint)Largura && (uint)y < (uint)Altura && (uint)z < (uint)Profundidade;

    /// <summary>Fora do mapa tudo é ar.</summary>
    public byte Obter(int x, int y, int z) => Contem(x, y, z) ? _blocos[Indice(x, y, z)] : CatalogoBlocos.Ar;

    public void Definir(int x, int y, int z, byte bloco)
    {
        if (!Contem(x, y, z))
            throw new ArgumentOutOfRangeException(nameof(x), $"({x}, {y}, {z}) está fora do mapa.");

        ref var atual = ref _blocos[Indice(x, y, z)];
        if (atual == bloco) return;
        atual = bloco;

        // Um bloco na borda também muda as faces e o sombreamento dos pedaços vizinhos.
        const int lado = LadoPedaco;
        for (var py = Math.Max(y - 1, 0) / lado; py <= Math.Min(y + 1, Altura - 1) / lado; py++)
        for (var pz = Math.Max(z - 1, 0) / lado; pz <= Math.Min(z + 1, Profundidade - 1) / lado; pz++)
        for (var px = Math.Max(x - 1, 0) / lado; px <= Math.Min(x + 1, Largura - 1) / lado; px++)
            _alterados.Add(new PosicaoPedaco(px, py, pz));

        BlocoMudou?.Invoke(x, y, z);
    }

    /// <summary>Preenche um trecho de coluna sem avisar mudanças. Só para gerar o mapa; termine com <see cref="MarcarTudo"/>.</summary>
    internal void PreencherColuna(int x, int z, int deY, int ateY, byte bloco)
    {
        for (var y = Math.Max(deY, 0); y < ateY; y++) _blocos[Indice(x, y, z)] = bloco;
    }

    internal void MarcarTudo()
    {
        for (var y = 0; y < Altura / LadoPedaco; y++)
        for (var z = 0; z < Profundidade / LadoPedaco; z++)
        for (var x = 0; x < Largura / LadoPedaco; x++)
            _alterados.Add(new PosicaoPedaco(x, y, z));
    }

    /// <summary>Altura do primeiro espaço livre acima do bloco mais alto da coluna.</summary>
    public int AlturaDoChao(int x, int z)
    {
        for (var y = Altura - 1; y >= 0; y--)
            if (Obter(x, y, z) != CatalogoBlocos.Ar)
                return y + 1;
        return 0;
    }

    /// <summary>Move para <paramref name="destino"/> os pedaços alterados desde a última chamada.</summary>
    public void RetirarAlterados(List<PosicaoPedaco> destino)
    {
        destino.AddRange(_alterados);
        _alterados.Clear();
    }

    private int Indice(int x, int y, int z) => x + Largura * (z + Profundidade * y);

    internal byte[] CopiarBlocos() => (byte[])_blocos.Clone();

    internal void RestaurarBlocos(byte[] blocos)
    {
        blocos.CopyTo(_blocos, 0);
        MarcarTudo();
    }
}
