using System.Numerics;

namespace Simulacao.Colonia;

/// <summary>Armadura vazia que vem roubar o Coração.</summary>
public sealed class Oco
{
    /// <summary>Do Oco chamado fora das ondas. Nas ondas, a vida e o golpe vêm de invasoes.json.</summary>
    public const float VidaComum = 250f;
    public const float GolpeComum = 10f;

    public required int Id { get; init; }

    /// <summary>Ponto da borda do mapa por onde entrou e por onde foge.</summary>
    public required Celula Saida { get; init; }

    public Celula Celula { get; internal set; }
    public Vector3 Posicao { get; internal set; }
    public Vector3 PosicaoAnterior { get; internal set; }
    public float Vida { get; internal set; } = VidaComum;
    public float VidaCheia { get; init; } = VidaComum;

    /// <summary>Quanto tira de um Gelmo sem armadura. Muros e portas levam sempre o mesmo dano.</summary>
    public float Dano { get; init; } = GolpeComum;
    public bool ComCoracao { get; internal set; }
    public bool DaOnda { get; init; }
    public bool Escoltando { get; internal set; }

    /// <summary>Para onde está batendo, ou null se não está.</summary>
    public Vector3? Golpe { get; internal set; }

    /// <summary>Soltando o cristal da caldeira, ou pegando-o do chão.</summary>
    public bool Arrancando { get; internal set; }

    /// <summary>Não acha caminho: está cercado por água ou precipício.</summary>
    public bool SemCaminho { get; internal set; }

    internal BuscaDoOco? Busca { get; set; }
    internal BuscaDoOco Pesquisa { get; set; } = null!;
    internal List<Celula> Rota { get; } = [];
    internal int Passo { get; set; }
    internal Celula AlvoDaRota { get; set; }
    internal float Tempo { get; set; }
    internal float Perdido { get; set; }
    internal double ProximaBusca { get; set; }
    internal float EsperaPorPassagem { get; set; }
    internal Celula? Desvio { get; set; }
}
