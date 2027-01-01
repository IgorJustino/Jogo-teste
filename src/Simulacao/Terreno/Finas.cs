using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>Onde fica uma parede ou um piso finos: a borda oeste (0) ou norte (1) de uma célula, ou o chão dela (2).</summary>
public readonly record struct Borda(Celula Celula, int Eixo)
{
    public const int Oeste = 0, Norte = 1, Chao = 2;

    /// <summary>O lugar de uma peça fina. Na parede, a rotação diz a borda: norte, leste, sul ou oeste da célula.</summary>
    public static Borda De(Peca peca)
    {
        var c = peca.Ancora;
        if (peca.Forma.Fina == TipoForma.Piso) return new(c, Chao);
        return peca.Rot switch
        {
            0 => new(c, Norte),
            1 => new(c with { X = c.X + 1 }, Oeste),
            2 => new(c with { Z = c.Z + 1 }, Norte),
            _ => new(c, Oeste),
        };
    }

    /// <summary>A borda entre duas colunas vizinhas de lado, na altura da primeira.</summary>
    public static Borda Entre(Celula a, Celula b) => a.X != b.X
        ? new(new(Math.Max(a.X, b.X), a.Y, a.Z), Oeste)
        : new(new(a.X, a.Y, Math.Max(a.Z, b.Z)), Norte);

    /// <summary>Numa parede, as células dos dois lados dela.</summary>
    public (Celula Antes, Celula Depois) Lados => (Eixo == Oeste ? Celula with { X = Celula.X - 1 } : Celula with { Z = Celula.Z - 1 }, Celula);

    public Borda Subir(int quanto) => new(Celula with { Y = Celula.Y + quanto }, Eixo);
}

// Paredes e pisos finos: não ocupam a célula, e por isso ficam fora da grade de blocos.
public sealed partial class Mundo
{
    /// <summary>Quantos blocos de altura uma parede fina tem.</summary>
    public const int AlturaDaParede = 2;

    private readonly Dictionary<Borda, Peca> _finas = [];
    private int _paredes;

    /// <summary>Muda a cada parede ou piso fino posto ou tirado: o desenho é refeito quando ela muda.</summary>
    public int VersaoDasFinas { get; private set; }

    /// <summary>Avisa a borda de cada parede ou piso posto ou tirado durante o jogo.</summary>
    public event Action<Borda>? FinaMudou;

    public IReadOnlyDictionary<Borda, Peca> Finas => _finas;

    public bool TemParedes => _paredes > 0;

    public Peca? FinaEm(Borda borda) => _finas.GetValueOrDefault(borda);

    /// <summary>Há um piso fino no chão desta célula?</summary>
    public bool TemPiso(Celula c) => _finas.Count > 0 && _finas.ContainsKey(new Borda(c, Borda.Chao));

    /// <summary>Há parede no caminho entre duas colunas vizinhas de lado, em qualquer altura do corpo de quem passa?</summary>
    public bool ParedeEntre(Celula a, Celula b)
    {
        if (_paredes == 0) return false;
        var borda = Borda.Entre(a, b);
        var baixo = Math.Min(a.Y, b.Y) - (AlturaDaParede - 1);
        var alto = Math.Max(a.Y, b.Y) + 1;
        for (var y = baixo; y <= alto; y++)
            if (_finas.ContainsKey(borda with { Celula = borda.Celula with { Y = y } })) return true;
        return false;
    }

    /// <summary>Num passo na diagonal: há parede em alguma das quatro bordas em volta da quina?</summary>
    public bool ParedeNaQuina(Celula de, Celula para)
    {
        if (_paredes == 0) return false;
        Celula emX = de with { X = para.X }, emZ = de with { Z = para.Z };
        return ParedeEntre(de, emX) || ParedeEntre(de, emZ) || ParedeEntre(emX, para) || ParedeEntre(emZ, para);
    }

    /// <summary>A parede ou o piso cabem aqui? Uma parede não divide a borda com outra nas mesmas alturas.</summary>
    public bool CabeFina(Peca peca)
    {
        var c = peca.Ancora;
        var piso = peca.Forma.Fina == TipoForma.Piso;
        if (!Contem(c.X, c.Y, c.Z) || c.Y < 1 || Obter(c.X, c.Y, c.Z) != CatalogoBlocos.Ar) return false;
        var borda = Borda.De(peca);
        if (piso) return !_finas.ContainsKey(borda);
        if (!Contem(c.X, c.Y + AlturaDaParede - 1, c.Z)) return false;
        for (var dy = 1 - AlturaDaParede; dy < AlturaDaParede; dy++)
            if (_finas.ContainsKey(borda.Subir(dy))) return false;
        return true;
    }

    /// <summary>Põe a parede ou o piso, trocando o que estava na borda (a estrutura vira parede).</summary>
    public void PorFina(Peca peca)
    {
        var borda = Borda.De(peca);
        Guardar(borda, peca);
        VersaoDasFinas++;
        FinaMudou?.Invoke(borda);
    }

    public bool TirarFina(Borda borda)
    {
        if (!Apagar(borda)) return false;
        VersaoDasFinas++;
        FinaMudou?.Invoke(borda);
        return true;
    }

    /// <summary>Sem aviso: para carregar uma partida e para perguntar "e se houvesse uma parede aqui?".</summary>
    internal void Guardar(Borda borda, Peca peca)
    {
        if (_finas.TryAdd(borda, peca)) { if (borda.Eixo != Borda.Chao) _paredes++; }
        else _finas[borda] = peca;
    }

    internal bool Apagar(Borda borda)
    {
        if (!_finas.Remove(borda)) return false;
        if (borda.Eixo != Borda.Chao) _paredes--;
        return true;
    }
}
