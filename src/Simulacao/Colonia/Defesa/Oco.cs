using System.Numerics;

namespace Simulacao.Colonia;

/// <summary>Um contaminado que vem roubar o Coração. O nome da classe é o do primeiro inimigo do jogo; o de agora está em Tipo.</summary>
public sealed class Oco
{
    /// <summary>Do Vulto, quando não há catálogo.</summary>
    public const float VidaComum = 160f;
    public const float GolpeComum = 8f;

    public required int Id { get; init; }
    public Conteudo.TipoInimigo Tipo { get; init; } = Conteudo.TipoInimigo.Vulto;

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

    /// <summary>O próximo golpe joga o Gelmo longe.</summary>
    public bool Arremessando { get; internal set; }

    /// <summary>Segundos desde que começou a atirar a pedra, ou null se não está atirando.</summary>
    public float? Tiro { get; internal set; }
    /// <summary>Para onde aponta, atirando ou à espera da próxima pedra.</summary>
    public Vector3? Mira { get; internal set; }

    /// <summary>A Matriz que o arremessou, ou null se veio andando. É da mesma matéria que ela.</summary>
    public int? Mae { get; internal set; }
    /// <summary>Quando termina de se abrir, depois de cair enrolado.</summary>
    public double AbreEm { get; internal set; }

    internal Gelmo? AlvoDaPedra { get; set; }
    internal double ProximaPedrada { get; set; }

    /// <summary>De que altura começou a cair, ou null com os pés no chão.</summary>
    public float? InicioDaQueda { get; internal set; }
    internal float VelocidadeDeQueda { get; set; }

    /// <summary>De 0 a 1, quanto falta para o golpe: em 1 ele acerta.</summary>
    public float Preparo => Math.Min(1f, Tempo / Tipo.Intervalo);
    /// <summary>Golpes já dados em Gelmos, para saber a vez do arremesso.</summary>
    internal int Golpes { get; set; }
    /// <summary>Depois do arremesso, termina o movimento antes de seguir.</summary>
    internal float Pausa { get; set; }
    internal Vector3 UltimoGolpe { get; set; }

    /// <summary>Soltando o cristal da caldeira, ou pegando-o do chão.</summary>
    public bool Arrancando { get; internal set; }

    /// <summary>Não acha caminho: está cercado por água ou precipício.</summary>
    public bool SemCaminho { get; internal set; }

    internal BuscaDoOco? Busca { get; set; }
    internal BuscaDoOco Pesquisa { get; } = new();
    internal List<Celula> Rota { get; } = [];
    /// <summary>Onde a rota conta com derrubar alguma coisa. Barreira fora daqui é nova: ele refaz o caminho antes de bater.</summary>
    internal HashSet<Celula> Previstas { get; } = [];

    /// <summary>O Gelmo que ele persegue.</summary>
    public Gelmo? Presa { get; internal set; }
    /// <summary>A sentinela ou a estrutura de valor que ele foi destruir.</summary>
    public Posto? PostoVisado { get; internal set; }
    /// <summary>A rota de agora leva até a presa, e não até a árvore-mãe.</summary>
    internal bool Cacando { get; set; }
    internal double VistoEm { get; set; }
    /// <summary>Gelmos e postos que ele viu e não alcança, e até quando os ignora.</summary>
    internal Dictionary<object, double> Inalcancaveis { get; } = [];
    internal int Passo { get; set; }
    internal Celula AlvoDaRota { get; set; }
    internal float Tempo { get; set; }
    /// <summary>Uma flecha de mel o acertou: até este instante ele anda na metade da velocidade.</summary>
    internal double GrudadoAte { get; set; }
    internal float Perdido { get; set; }
    internal double ProximaBusca { get; set; }
    internal float EsperaPorPassagem { get; set; }
    internal Celula? Desvio { get; set; }
}
