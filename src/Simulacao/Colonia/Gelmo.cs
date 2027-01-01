using System.Numerics;

namespace Simulacao.Colonia;

internal enum EstadoBusca { Nenhuma, Pendente, Achou, Falhou }

/// <summary>Um trabalhador da colônia.</summary>
public sealed class Gelmo
{
    /// <summary>Como ele reage aos inimigos quando o jogador não manda atacar.</summary>
    public Postura Postura { get; internal set; }
    /// <summary>A ordem de ir lutando com quem aparecer no caminho.</summary>
    internal Tarefa? Avanco { get; set; }
    /// <summary>Na postura defensiva, de onde ele saiu para lutar: volta para lá.</summary>
    internal Celula? Voltar { get; set; }

    public required int Id { get; init; }
    public required string Nome { get; init; }

    public Celula Celula { get; internal set; }
    public Vector3 Posicao { get; internal set; }

    /// <summary>Posição no tick anterior: o visual mistura as duas para o movimento parecer contínuo.</summary>
    public Vector3 PosicaoAnterior { get; internal set; }

    public Item? Item { get; internal set; }
    internal readonly Dictionary<string, Item> _equipamentos = [];
    /// <summary>Uma peça por lugar do corpo. Não ocupa as mãos de carga nem entra nos itens soltos da colônia.</summary>
    public IReadOnlyDictionary<string, Item> Equipamentos => _equipamentos;
    public Tarefa? Tarefa { get; internal set; }
    /// <summary>O setor em que o jogador o designou para trabalhar, ou null se faz o que houver.</summary>
    public Setor? Setor { get; internal set; }

    /// <summary>Por que está parado, mesmo sem tarefa atual.</summary>
    public Motivo Motivo { get; internal set; }

    /// <summary>Vai a algum lugar por um motivo: trabalho, ordem ou luta. Passear não conta.</summary>
    public bool TemObjetivo => !Desmaiado && !Voando && (Tarefa is not null || Inimigo is not null) && Busca == EstadoBusca.Nenhuma && Passo < Caminho.Count;

    public bool Andando => Tarefa is not null && Busca == EstadoBusca.Nenhuma && Passo < Caminho.Count;

    public bool Trabalhando => Trabalho > 0f;

    /// <summary>Saindo de água funda, em linha reta até a margem.</summary>
    public bool Nadando { get; internal set; }

    public bool Caindo { get; internal set; }

    /// <summary>Arremessado por um inimigo. A célula já é a da queda; a posição faz a curva até lá.</summary>
    public bool Voando => Voo is not null;
    internal (Vector3 De, float Altura, float Tempo)? Voo { get; set; }

    /// <summary>De 0 a 100. Em zero desmaia; ninguém morre.</summary>
    public float Vida { get; internal set; } = 100f;
    public Oco? Inimigo { get; internal set; }
    public bool Desmaiado { get; internal set; }

    /// <summary>Desmaiou e ainda não se recuperou: não trabalha nem luta, mas obedece a ordens diretas.</summary>
    public bool Ferido { get; internal set; }
    public bool Deitado => Desmaiado || (Ferido && (Tarefa is null || (Tarefa.Tipo == TipoTarefa.Descansar && Trabalhando)));

    /// <summary>Flechas na aljava, todas do mesmo tipo.</summary>
    public int Flechas { get; internal set; }
    public string? TipoDeFlecha { get; internal set; }
    /// <summary>O lugar que o jogador mandou guardar: quem atira fica nele e volta para ele.</summary>
    public Celula? Guarda { get; internal set; }
    /// <summary>Com um alvo à vista, puxando o arco.</summary>
    public bool Atirando { get; internal set; }
    /// <summary>Por que não está atirando.</summary>
    public Motivo AvisoDoTiro { get; internal set; }
    /// <summary>Segundos desde o último golpe ou tiro, enquanto prepara o seguinte.</summary>
    public float Preparo => Golpe;
    internal double ProximaFlecha { get; set; }
    internal double ProximaVolta { get; set; }

    internal bool LutaOrdenada { get; set; }
    internal float Golpe { get; set; }

    /// <summary>Em que parte do movimento da lança ele está, de 0 a 1; a ponta acerta na metade. Só serve para desenhar.</summary>
    public float Movimento { get; internal set; }
    // Golpes já dados da dupla a dois blocos: 2 é o descanso.
    internal int Estocadas { get; set; }
    internal Celula AlvoDaLuta { get; set; }
    internal double DesmaiadoAte { get; set; }
    internal double SemLutarAte { get; set; }
    internal double ProximoDescanso { get; set; }
    internal float VelocidadeDeQueda { get; set; }
    internal float InicioDaQueda { get; set; }

    /// <summary>Levou um tombo ou um bloco na cabeça. É só um susto: passa em segundos e não custa nada.</summary>
    public bool Tonto { get; internal set; }

    /// <summary>Os esporos que ele respira agora, perto de uma Matriz.</summary>
    public Conteudo.Poros? Esporos { get; internal set; }
    internal double TontoAte { get; set; }

    /// <summary>De 0, deitado de costas, a 1, em pé. Sentado é 0,5.</summary>
    public float Levantada { get; internal set; } = 1f;
    /// <summary>Sem nada para fazer, sentou no chão.</summary>
    public bool Sentado { get; internal set; }
    /// <summary>Sem nada para fazer, anda em volta da árvore-mãe.</summary>
    public bool Passeando { get; internal set; }
    internal double ProximoPasseio { get; set; }
    /// <summary>Depois de ir aonde foi mandado, até quando espera outra ordem antes de voltar ao serviço.</summary>
    internal double EsperaAte { get; set; }

    /// <summary>O jogador mandou esperar: não pega serviço nem passeia.</summary>
    public bool Parado { get; internal set; }
    /// <summary>Pegou o item por ordem do jogador: fica com ele até a próxima ordem.</summary>
    public bool Segurando { get; internal set; }
    /// <summary>O que está na mão veio da própria coleta: ele continua juntando até encher, e só então leva.</summary>
    internal bool Recolhendo { get; set; }

    /// <summary>O item que ficou na mão sem serviço, e desde quando ele procura o que fazer com isso.</summary>
    internal Item? PensandoNo { get; set; }
    internal double PensandoDesde { get; set; }

    /// <summary>De 0 a 100. Cai com o tempo e sobe ao comer. Chegar a zero não mata.</summary>
    public float Saciedade { get; internal set; } = 100f;
    public bool ComFome => Saciedade < Colonia.LimiteDaFome;

    /// <summary>Por que não conseguiu comer na última tentativa.</summary>
    public Motivo MotivoDaFome { get; internal set; }
    internal double ProximaRefeicao { get; set; }
    internal HashSet<Item> ComidasRecusadas { get; } = [];

    public List<Celula> Caminho { get; } = [];
    /// <summary>Resultado da última busca, antes de ser adotado como caminho.</summary>
    internal List<Celula> Rota { get; } = [];

    public int Passo { get; internal set; }
    internal EstadoBusca Busca { get; set; }

    /// <summary>A busca atual confere o segundo trecho (item até destino) antes de aceitar a tarefa.</summary>
    internal bool ConferindoEntrega { get; set; }

    /// <summary>Posições de trabalho da última busca, usadas para decidir onde pôr uma escada.</summary>
    internal List<Celula> Candidatas { get; } = [];
    internal bool JaTentouEscada { get; set; }

    internal HashSet<Celula> PosicoesRecusadas { get; } = [];
    internal double UltimoProgresso { get; set; }
    internal int EtapaDeSocorro { get; set; }
    /// <summary>Segundos já trabalhados na tarefa atual.</summary>
    public float Trabalho { get; internal set; }
}
