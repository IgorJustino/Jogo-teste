using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>Posição de um pedaço (chunk) na grade de pedaços.</summary>
public readonly record struct PosicaoPedaco(int X, int Y, int Z);

/// <summary>
/// Grade limitada de blocos de 1 m, com Y para cima. É dividida em pedaços de 16³ para
/// que uma mudança só obrigue a refazer o desenho de uma parte pequena do mapa.
/// </summary>
public sealed partial class Mundo
{
    public const int LadoPedaco = 16;

    private readonly byte[] _blocos;
    private readonly HashSet<PosicaoPedaco> _alterados = [];
    private readonly Dictionary<Celula, Peca> _pecas = [];
    private int _escadas;
    private int _naoPisaveis;
    private int _maosFrancesas;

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
        // Trocar uma célula deixaria meia peça no mapa.
        if (_pecas.ContainsKey(new Celula(x, y, z)))
            throw new InvalidOperationException($"({x}, {y}, {z}) faz parte de uma peça: use {nameof(Tirar)}.");
        Gravar(x, y, z, bloco);
    }

    private void Gravar(int x, int y, int z, byte bloco)
    {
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

    /// <summary>A peça que ocupa a célula; null no terreno, nos cubos simples e no ar.</summary>
    public Peca? PecaEm(Celula c) => _pecas.Count == 0 ? null : _pecas.GetValueOrDefault(c);

    /// <summary>
    /// A escada de pedra embaixo dos pés de quem está nesta célula, e para que lado ela sobe.
    /// A busca de caminhos pergunta isto o tempo todo: sem escadas no mapa, a resposta sai na hora.
    /// </summary>
    public (int X, int Z)? SubidaSob(Celula c) => _escadas == 0 ? null : PecaEm(c with { Y = c.Y - 1 })?.Subida;

    /// <summary>A escada inteira, para saber por quais lados se entra nela.</summary>
    internal Peca? EscadaSob(Celula c) => _escadas == 0 ? null : PecaEm(c with { Y = c.Y - 1 }) is { Subida: not null } escada ? escada : null;

    /// <summary>Dá para ficar em pé em cima da célula, se ela for cheia? Não nas ameias, nos parapeitos e nas mãos-francesas.</summary>
    public bool Pisavel(Celula c) => _naoPisaveis == 0 || PecaEm(c) is not { } peca || !NaoPisavel(peca.Forma);

    /// <summary>Há alguma mão-francesa no mapa? O apoio dela pede um passo a mais no cálculo.</summary>
    public bool TemMaoFrancesa => _maosFrancesas > 0;

    /// <summary>Há alguma viga no mapa? O apoio dela vem de longe, das duas pontas.</summary>
    public bool TemViga => _vigas > 0;
    private int _vigas;

    // A escada tem navegação própria: por ela se sobe, e o que vale em cima dela é decidido lá.
    private static bool NaoPisavel(TipoForma forma) => !forma.AndavelEmCima && forma.Escada is null;

    /// <summary>Todas as peças do mapa, cada uma uma vez.</summary>
    public IEnumerable<Peca> Pecas => _pecas.Where(p => p.Key == p.Value.Ancora).Select(p => p.Value);

    /// <summary>Todas as células dela estão dentro do mapa e livres?</summary>
    public bool Cabe(Peca peca) => peca.Celulas.All(c => Contem(c.X, c.Y, c.Z) && Obter(c.X, c.Y, c.Z) == CatalogoBlocos.Ar);

    /// <summary>Põe a peça inteira. Quem chama confere antes com <see cref="Cabe"/>.</summary>
    public void Colocar(Peca peca)
    {
        if (!Cabe(peca)) throw new InvalidOperationException($"A peça '{peca.Forma.Id}' não cabe em {peca.Ancora}.");
        // Toda registrada antes do primeiro aviso, para ninguém ver meia peça.
        if (!peca.Forma.Cubo) Registrar(peca);
        foreach (var c in peca.Celulas) Gravar(c.X, c.Y, c.Z, peca.Material);
    }

    /// <summary>A peça que está saindo do mapa, durante os avisos de <see cref="Tirar"/>.</summary>
    internal Peca? Saindo { get; private set; }

    /// <summary>Tira a peça inteira do mapa.</summary>
    public void Tirar(Peca peca)
    {
        if (PecaEm(peca.Ancora) != peca) throw new InvalidOperationException($"A peça '{peca.Forma.Id}' não está em {peca.Ancora}.");
        foreach (var c in peca.Celulas) _pecas.Remove(c);
        if (peca.Subida is not null) _escadas--;
        if (NaoPisavel(peca.Forma)) _naoPisaveis--;
        if (peca.Presa is not null) _maosFrancesas--;
        if (peca.Eixo is not null) _vigas--;
        Saindo = peca;
        foreach (var c in peca.Celulas) Gravar(c.X, c.Y, c.Z, CatalogoBlocos.Ar);
        Saindo = null;
    }

    /// <summary>Ao carregar: liga a peça às células já preenchidas. Devolve false se o mapa não combina com ela.</summary>
    internal bool Religar(Peca peca)
    {
        if (peca.Forma.Cubo || peca.Celulas.Any(c => !Contem(c.X, c.Y, c.Z) || Obter(c.X, c.Y, c.Z) != peca.Material || _pecas.ContainsKey(c))) return false;
        Registrar(peca);
        return true;
    }

    private void Registrar(Peca peca)
    {
        foreach (var c in peca.Celulas) _pecas.Add(c, peca);
        if (peca.Subida is not null) _escadas++;
        if (NaoPisavel(peca.Forma)) _naoPisaveis++;
        if (peca.Presa is not null) _maosFrancesas++;
        if (peca.Eixo is not null) _vigas++;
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
