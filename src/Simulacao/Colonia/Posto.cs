using Simulacao.Conteudo;

namespace Simulacao.Colonia;

/// <summary>Um posto no mapa. Enquanto não fica pronto, a "receita" dele é a própria montagem.</summary>
public sealed class Posto
{
    private static readonly Receita SemReceita = new([], null, 0f, "");

    private readonly Receita _montagem;

    public int Id { get; }
    public TipoPosto Tipo { get; }

    /// <summary>Canto de menor X e Z.</summary>
    public Celula Canto { get; }
    public bool Pronto { get; internal set; }

    /// <summary>Virado um quarto de volta: as portas, para caber em muros nas duas direções. Na lanterna, quer dizer pendurada.</summary>
    public bool Girado { get; init; }
    public int Largura => Girado ? Tipo.Profundidade : Tipo.Largura;
    public int Profundidade => Girado ? Tipo.Largura : Tipo.Profundidade;

    /// <summary>Porta que nem os Gelmos atravessam.</summary>
    public bool Trancada { get; internal set; }

    /// <summary>O que este armazém aceita: null é tudo, "" é nada, ou um item só.</summary>
    public string? SoAceita { get; internal set; }

    public bool Aceita(string item) => SoAceita is null || SoAceita == item;

    /// <summary>Quanto já apanhou dos Ocos.</summary>
    public float Dano { get; internal set; }

    /// <summary>Caldeira sem o cristal: um Oco o arrancou.</summary>
    public bool SemCristal { get; internal set; }
    public Receita Receita => !Pronto ? _montagem : Tipo.SobEncomenda && _encomendas.Count == 0 ? SemReceita : Tipo.Opcoes.Count > 0 ? Tipo.Opcoes[Escolhida] : SemReceita;

    internal readonly List<Encomenda> _encomendas = [];
    /// <summary>Pedidos ainda pendentes, na ordem em que o jogador os acrescentou.</summary>
    public IReadOnlyList<Encomenda> Encomendas => _encomendas;

    /// <summary>Qual das opções do tipo o jogador escolheu. Pode ser decidida antes de o posto ficar pronto.</summary>
    public int Escolhida { get; internal set; }

    /// <summary>Mesa: não produz, mas quem come sentado aproveita melhor a comida.</summary>
    public bool Mesa => Tipo.Refeicao > 0f;

    /// <summary>A ponte que esta obra vai abrir; null nos postos comuns.</summary>
    public Ponte? Ponte { get; init; }

    /// <summary>Os blocos de trilho que esta obra vai montar; null nos postos comuns.</summary>
    public IReadOnlyList<Celula>? Trecho { get; init; }

    /// <summary>O primeiro item que falta para trabalhar e quantos, ou null se há material.</summary>
    public (string Tipo, int Quantidade)? Falta { get; internal set; }

    /// <summary>Por que o casulo não recebe outra semente agora, mesmo com material. Enquanto vale, ele não é abastecido.</summary>
    public Motivo Impedimento { get; internal set; }

    /// <summary>Segundos acumulados para o próximo item, nos postos que geram sozinhos, ou para o próximo tiro, na sentinela.</summary>
    public float Gerado { get; internal set; }
    /// <summary>Há quantos segundos o Gelmo deste casulo cresce, ou null se nada foi plantado.</summary>
    public float? Crescido { get; internal set; }

    /// <summary>Quanto já cresceu, de 0 a 1. Com 1, falta só poder abrir.</summary>
    public float Crescimento => Crescido is { } segundos && Receita.Cresce > 0f ? Math.Min(1f, segundos / Receita.Cresce) : 0f;
    /// <summary>A outra metade da bancada, com fila e trabalhador próprios.</summary>
    public Posto? Ala { get; internal set; }

    /// <summary>De quem este posto é a ala. É o principal que se monta, se desmonta e se danifica.</summary>
    public Posto? Principal { get; internal set; }

    /// <summary>Prioridade só deste posto; null segue a do setor.</summary>
    public Prioridade? Propria { get; internal set; }
    public bool Urgente => Propria == Prioridade.MuitoAlta;

    /// <summary>O setor da obra. Depois de pronto, o posto sai dele.</summary>
    public Setor? Setor { get; internal set; }

    /// <summary>As abelhas e os favos, se for uma colmeia.</summary>
    public Enxame? Enxame { get; internal set; }

    /// <summary>As lascas que a sentinela ainda tem. A última é a que está sendo gasta.</summary>
    public List<string> Lascas { get; } = [];

    /// <summary>Quantos tiros a última lasca já deu.</summary>
    public int Tiros { get; internal set; }

    /// <summary>Quando a sentinela atirou pela última vez, para o brilho dela.</summary>
    public double UltimoTiro { get; internal set; } = double.NegativeInfinity;

    /// <summary>O carrinho desta estação de carga.</summary>
    public Carrinho? Carrinho { get; internal set; }

    /// <summary>A planta que está no vaso.</summary>
    public string? Planta { get; internal set; }

    /// <summary>Lanterna presa embaixo de um bloco: passa-se por baixo dela.</summary>
    public bool Pendurada => Girado && Tipo.Enfeite?.Luz is not null;
    public bool EmUso { get; internal set; }

    /// <summary>Lugares onde entra material, na etapa atual.</summary>
    public IReadOnlyList<Celula> Entradas { get; internal set; } = [];
    public IReadOnlyList<Celula> Saidas { get; internal set; } = [];
    public IReadOnlyList<Celula> Assentos { get; internal set; } = [];

    /// <summary>Onde fica quem trabalha no posto pronto, ou null se basta estar ao lado.</summary>
    public Celula? LugarDoTrabalhador { get; internal set; }

    /// <summary>Um posto que não está na colônia: serve só para desenhar a prévia sob o cursor.</summary>
    public static Posto Amostra(TipoPosto tipo, Celula canto, bool girado) => new(0, tipo, canto) { Girado = girado };

    internal Posto(int id, TipoPosto tipo, Celula canto)
    {
        (Id, Tipo, Canto) = (id, tipo, canto);
        _montagem = new Receita(tipo.Custo ?? [], null, tipo.Montagem, "montando " + tipo.Nome);
        Pronto = _montagem.Entra.Count == 0;
        if (tipo.Colmeia is { } colmeia) Enxame = new Enxame { Abelhas = colmeia.Abelhas };
    }

    internal IEnumerable<(Celula Celula, string Lugar)> Celulas()
    {
        for (var z = 0; z < Profundidade; z++)
        for (var x = 0; x < Largura; x++)
        {
            var lugar = Girado ? Tipo.Lugares[x][z] : Tipo.Lugares[z][x];
            if (lugar != TipoPosto.DaOutraMetade && (!Pronto || lugar != TipoPosto.Canteiro)) yield return (new Celula(Canto.X + x, Canto.Y, Canto.Z + z), lugar);
        }
    }

    /// <summary>A célula é deste posto, e não da outra metade da bancada.</summary>
    public bool Ocupa(Celula c) => Celulas().Any(p => p.Celula == c);

    /// <summary>O meio do lugar a que a célula pertence, em blocos.</summary>
    public (float X, float Z) MeioDoLugar(Celula c)
    {
        var lado = Tipo.Lado;
        return (Canto.X + ((c.X - Canto.X) / lado + 0.5f) * lado, Canto.Z + ((c.Z - Canto.Z) / lado + 0.5f) * lado);
    }

    internal void Juntar(Posto ala)
    {
        (Ala, ala.Principal, ala.Pronto) = (ala, this, Pronto);
    }

    internal IEnumerable<Celula> Vao() => Celulas().Where(c => c.Lugar == TipoPosto.Vao).Select(c => c.Celula);

    /// <summary>O bloco fica dentro do vão da porta, em qualquer altura dele.</summary>
    internal bool NoVao(Celula c) => Tipo.Porta is { } porta && c.Y >= Canto.Y && c.Y < Canto.Y + porta.Altura && Vao().Contains(c with { Y = Canto.Y });
}
