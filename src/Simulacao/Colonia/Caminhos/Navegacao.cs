using System.Numerics;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>Espaço de 1 m³ onde ficam os pés de alguém ou um item.</summary>
public readonly record struct Celula(int X, int Y, int Z)
{
    public Vector3 Centro => new(X + 0.5f, Y, Z + 0.5f);
}

/// <summary>Diz onde um Gelmo pode ficar e para onde pode dar o próximo passo.</summary>
public sealed class Navegacao
{
    public const int MaximoDeVizinhos = 10;

    private const float CustoDoDegrau = 0.4f;
    private const float CustoDaPilha = 8f;

    /// <summary>Com carga, um bloco comum se sobe na metade da velocidade. A escada de pedra não atrasa.</summary>
    internal const float RitmoSubindoComCarga = 0.5f;
    private const float AguaQueRega = 0.1f;
    private const float Diagonal = 1.41421356f;

    private static readonly (int X, int Z)[] Lados = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    // Quase nenhuma célula tem obstáculo: consultar a altura da coluna é mais rápido que um conjunto.
    private readonly byte[] _alturaDoObstaculo;
    // Onde os postos guardam material: dá para passar, mas quem pode dá a volta.
    private readonly byte[] _alturaDaPilha;
    private readonly HashSet<Celula> _escadas = [];
    private readonly HashSet<Celula> _pontes = [];

    public Mundo Mundo { get; }
    public Agua Agua { get; }

    public Navegacao(Mundo mundo, float nivelAgua = 0f, IEnumerable<Planta>? plantas = null)
    {
        (Mundo, Agua) = (mundo, new Agua(mundo, nivelAgua));
        _alturaDoObstaculo = new byte[mundo.Largura * mundo.Profundidade];
        _alturaDaPilha = new byte[mundo.Largura * mundo.Profundidade];

        // Sem catálogo, só estas são conhecidas. A colônia marca as outras, pelo que o catálogo diz de cada uma.
        foreach (var p in plantas ?? [])
            if (p.Tipo is "base:pinheiro" or "base:carvalho" or "base:rocha")
                _alturaDoObstaculo[(int)p.X + mundo.Largura * (int)p.Z] = (byte)p.Y;
    }

    public bool TemEscada(Celula c) => _escadas.Contains(c);

    internal IReadOnlyCollection<Celula> Escadas => _escadas;
    internal void PorEscada(Celula c) => _escadas.Add(c);
    internal void TirarEscada(Celula c) => _escadas.Remove(c);

    public bool TemPonte(Celula c) => _pontes.Contains(c);
    internal void PorPonte(Celula c) => _pontes.Add(c);
    internal void TirarPonte(Celula c) => _pontes.Remove(c);

    /// <summary>Há água, do rio ou de um canal, a até tantos blocos, em qualquer direção.</summary>
    public bool PertoDaAgua(Celula c, int raio)
    {
        for (var z = Math.Max(c.Z - raio, 0); z <= Math.Min(c.Z + raio, Mundo.Profundidade - 1); z++)
        for (var x = Math.Max(c.X - raio, 0); x <= Math.Min(c.X + raio, Mundo.Largura - 1); x++)
            if (Agua.Profundidade(x, z) >= AguaQueRega) return true;
        return false;
    }

    /// <summary>Espaço para alguém passar em pé, acima da água e sem árvore atravessando.</summary>
    internal bool LivreParaPonte(Celula c, int alturaDaArvore)
    {
        var coluna = c.X + Mundo.Largura * c.Z;
        var arvore = _alturaDoObstaculo[coluna];
        return !Cheio(c.X, c.Y, c.Z) && !Cheio(c.X, c.Y + 1, c.Z) && !Cheio(c.X, c.Y + 2, c.Z) &&
            !Agua.Cobre(c.X, c.Y, c.Z) && (arvore == 0 || c.Y < arvore || c.Y >= arvore + alturaDaArvore);
    }

    internal bool FundoDemais(Celula c) => Agua.FundaEm(c.X, c.Y, c.Z);

    internal bool TemObstaculo(Celula c) => _alturaDoObstaculo[c.X + Mundo.Largura * c.Z] == c.Y && c.Y > 0;
    internal void PorObstaculo(Celula c) => _alturaDoObstaculo[c.X + Mundo.Largura * c.Z] = (byte)c.Y;
    internal void TirarObstaculo(Celula c) => _alturaDoObstaculo[c.X + Mundo.Largura * c.Z] = 0;

    internal void MarcarPilha(Celula c, bool ha) => _alturaDaPilha[c.X + Mundo.Largura * c.Z] = ha ? (byte)c.Y : (byte)0;

    /// <summary>Quanto custa a mais pisar nesta célula: vale um desvio, mas nunca fecha a passagem.</summary>
    internal float Desvio(Celula c) => c.Y > 0 && _alturaDaPilha[c.X + Mundo.Largura * c.Z] == c.Y ? CustoDaPilha : 0f;

    /// <summary>Precisa de chão (ou escada, ou ponte), dois blocos livres de altura e água no máximo pela cintura.</summary>
    public bool PodeFicar(Celula c) =>
        ((Cheio(c.X, c.Y - 1, c.Z) && Mundo.Pisavel(c with { Y = c.Y - 1 })) || (_escadas.Count > 0 && _escadas.Contains(c)) || (_pontes.Count > 0 && _pontes.Contains(c)) || Mundo.TemPiso(c)) && !Cheio(c.X, c.Y, c.Z) && !Cheio(c.X, c.Y + 1, c.Z) && !Mundo.TemPiso(c with { Y = c.Y + 1 }) &&
        !Agua.FundaEm(c.X, c.Y, c.Z) && _alturaDoObstaculo[c.X + Mundo.Largura * c.Z] != c.Y;

    /// <summary>
    /// As colunas do mesmo lado da água que o ponto dado, em x + largura * z. Pontes e vaus ligam as margens.
    /// Não olha degraus nem muros: percorre o mapa todo, e por isso só serve para perguntas raras.
    /// </summary>
    internal bool[] ColunasLigadas(Celula de)
    {
        int largura = Mundo.Largura, fundo = Mundo.Profundidade;
        var passa = new bool[largura * fundo];
        for (var z = 0; z < fundo; z++)
        for (var x = 0; x < largura; x++)
            passa[x + largura * z] = Agua.Profundidade(x, z) <= Agua.FundoPassavel || Mundo.AlturaDoChao(x, z) >= Agua.Superficie(x, z);
        foreach (var ponte in _pontes) passa[ponte.X + largura * ponte.Z] = true;

        var ligadas = new bool[passa.Length];
        var fila = new Queue<int>();
        void Entrar(int i)
        {
            if (!passa[i] || ligadas[i]) return;
            ligadas[i] = true;
            fila.Enqueue(i);
        }
        Entrar(de.X + largura * de.Z);
        while (fila.TryDequeue(out var i))
        {
            if (i % largura > 0) Entrar(i - 1);
            if (i % largura < largura - 1) Entrar(i + 1);
            if (i >= largura) Entrar(i - largura);
            if (i + largura < passa.Length) Entrar(i + largura);
        }
        return ligadas;
    }

    /// <summary>Preenche os passos possíveis, com o custo de cada um, e devolve quantos são.</summary>
    public int Vizinhos(Celula c, Span<(Celula Celula, float Custo)> saida, bool comCarga = false)
    {
        var total = 0;
        foreach (var (dx, dz) in Lados)
        {
            var plano = new Celula(c.X + dx, c.Y, c.Z + dz);
            Celula para;
            if (PodeFicar(plano)) para = plano;
            else if (PodeFicar(plano with { Y = c.Y + 1 }) && !Cheio(c.X, c.Y + 2, c.Z) && !Mundo.TemPiso(c with { Y = c.Y + 2 })) para = plano with { Y = c.Y + 1 };
            else if (PodeFicar(plano with { Y = c.Y - 1 }) && !Cheio(plano.X, c.Y + 1, plano.Z) && !Mundo.TemPiso(plano with { Y = c.Y + 1 })) para = plano with { Y = c.Y - 1 };
            else continue;
            if (Mundo.ParedeEntre(c, para)) continue;
            if (EscadaDeixa(c, para)) saida[total++] = (para, para.Y == c.Y ? 1f : (1f + CustoDoDegrau) / (comCarga ? Ritmo(c, para) : 1f));
        }

        // Na diagonal, só no plano, sem raspar em quinas e fora das escadas de pedra.
        var naEscada = Mundo.SubidaSob(c) is not null;
        for (var dx = -1; dx <= 1 && !naEscada; dx += 2)
        for (var dz = -1; dz <= 1; dz += 2)
            if (PodeFicar(new Celula(c.X + dx, c.Y, c.Z + dz)) && PodeFicar(c with { X = c.X + dx }) && PodeFicar(c with { Z = c.Z + dz }) &&
                !Mundo.ParedeNaQuina(c, new Celula(c.X + dx, c.Y, c.Z + dz)) &&
                Mundo.SubidaSob(new Celula(c.X + dx, c.Y, c.Z + dz)) is null && Mundo.SubidaSob(c with { X = c.X + dx }) is null && Mundo.SubidaSob(c with { Z = c.Z + dz }) is null)
                saida[total++] = (new Celula(c.X + dx, c.Y, c.Z + dz), Diagonal);

        if (_escadas.Count > 0 && _escadas.Contains(c))
        {
            var acima = c with { Y = c.Y + 1 };
            var abaixo = c with { Y = c.Y - 1 };
            if (_escadas.Contains(acima) && PodeFicar(acima)) saida[total++] = (acima, Diagonal);
            if (_escadas.Contains(abaixo) && PodeFicar(abaixo)) saida[total++] = (abaixo, Diagonal);
        }

        return total;
    }

    /// <summary>
    /// Na escada de pedra entra-se pela frente, vindo de baixo, ou por trás, onde ela tem a altura do bloco.
    /// De lado, só de uma escada para outra igual: duas juntas formam uma escada larga.
    /// </summary>
    private bool EscadaDeixa(Celula de, Celula para)
    {
        var (sobeDe, sobePara) = (Mundo.EscadaSob(de), Mundo.EscadaSob(para));
        if (sobeDe is null && sobePara is null) return true;
        if (sobeDe is { Forma.EscadaReta: true } && sobePara is { Forma.EscadaReta: true } && sobeDe.Subida == sobePara.Subida && de.Y == para.Y && EhLado(sobeDe.Subida!.Value, de, para)) return true;
        return Aceita(sobePara, de, para) && Aceita(sobeDe, para, de);

        static bool EhLado((int X, int Z) sobe, Celula a, Celula b) => (b.X - a.X) * sobe.X + (b.Z - a.Z) * sobe.Z == 0;

        // O caminho vale nos dois sentidos, então basta saber entrar: de baixo por uma entrada, ou pelo alto por uma saída.
        static bool Aceita(Peca? peca, Celula fora, Celula escada)
        {
            if (peca is null) return true;
            foreach (var s in peca.Saidas)
                if ((escada.X - fora.X) * s.X + (escada.Z - fora.Z) * s.Z < 0) return true;
            foreach (var s in peca.Entradas)
                if ((escada.X - fora.X) * s.X + (escada.Z - fora.Z) * s.Z > 0 && escada.Y == fora.Y + 1) return true;
            return false;
        }
    }

    /// <summary>Quanto da velocidade sobra a quem dá este passo carregado.</summary>
    internal float Ritmo(Celula de, Celula para) =>
        para.Y > de.Y && (para.X != de.X || para.Z != de.Z) && Mundo.SubidaSob(de) is null && Mundo.SubidaSob(para) is null ? RitmoSubindoComCarga : 1f;

    public bool PodePassar(Celula de, Celula para)
    {
        Span<(Celula Celula, float Custo)> vizinhos = stackalloc (Celula, float)[MaximoDeVizinhos];
        foreach (var (celula, _) in vizinhos[..Vizinhos(de, vizinhos)])
            if (celula == para) return true;
        return false;
    }

    /// <summary>Menor custo possível entre duas células em terreno plano.</summary>
    public static float Distancia(Celula a, Celula b)
    {
        int dx = Math.Abs(a.X - b.X), dz = Math.Abs(a.Z - b.Z);
        return Math.Max(dx, dz) + (Diagonal - 1f) * Math.Min(dx, dz);
    }

    /// <summary>
    /// Lugar válido mais próximo de quem ficou sem chão ou foi soterrado: primeiro cai ou sobe
    /// na própria coluna, depois procura em volta.
    /// </summary>
    public Celula Assentar(Celula c, Func<Celula, bool>? aceita = null)
    {
        while (c.Y > 0 && !Cheio(c.X, c.Y, c.Z) && !Cheio(c.X, c.Y - 1, c.Z) && !Mundo.TemPiso(c)) c = c with { Y = c.Y - 1 };
        while (c.Y < Mundo.Altura && (Cheio(c.X, c.Y, c.Z) || Cheio(c.X, c.Y + 1, c.Z))) c = c with { Y = c.Y + 1 };

        for (var raio = 0; raio <= 8; raio++)
        for (var dz = -raio; dz <= raio; dz++)
        for (var dx = -raio; dx <= raio; dx++)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != raio) continue;
            for (var i = 0; i <= 2 * raio; i++)
            {
                var dy = i % 2 == 0 ? -i / 2 : (i + 1) / 2;
                var tentativa = new Celula(c.X + dx, c.Y + dy, c.Z + dz);
                if (PodeFicar(tentativa) && aceita?.Invoke(tentativa) != false) return tentativa;
            }
        }
        return c;
    }

    internal bool Cheio(int x, int y, int z) => Mundo.Obter(x, y, z) != CatalogoBlocos.Ar;
}
