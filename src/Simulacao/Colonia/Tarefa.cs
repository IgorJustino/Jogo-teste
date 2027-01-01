namespace Simulacao.Colonia;

public enum TipoTarefa { Ir, Pegar, Largar, Levar, Comer, Descansar, Vestir, Tirar, Encher, Cavar, Coletar, Produzir, Plantar, Construir, ColherMel, Empurrar, Reparar }

public enum EstadoTarefa { Livre, Reservada, EmExecucao, Bloqueada, Concluida, Cancelada }

/// <summary>Por que uma tarefa ou um Gelmo está parado.</summary>
public enum Motivo { Nenhum, SemCaminho, SemEspaco, ItemIndisponivel, MaosCheias, MaosVazias, DestinoOcupado, DestinoInvalido, SemProgresso,
    AguardaCamada, FaltaBloco, EstradoCheio, PlantaEmCima, SemApoio, PonteObstruida, Pausada, FaltaComida, FaltaCama, PoucaComida, PortaTrancada, FaltaSemente, Desmaiado, NaoEVestivel, SemEquipamento, NaoCabe,
    NadaEmCima, SemMuroAtras, Equipado, Crescendo, ArvoreSemSemente, ArvorePequena, SemFlechas, FlechasForaDeAlcance, SemVisao, SemFlores, EsperandoAbelhas, ColmeiaCheia,
    SemTrilho, SemDescarga, SemEspacoAtras, TrilhoOcupado, ArmazemCheio, SemServicoNoSetor, Pensando, ParadoPorOrdem,
    FaltaTabua, VigaSemApoio, VaoGrande }

public static class Motivos
{
    public static string Texto(this Motivo motivo) => motivo switch
    {
        Motivo.SemCaminho => "sem caminho",
        Motivo.SemEspaco => "sem espaço para trabalhar",
        Motivo.ItemIndisponivel => "item já em uso",
        Motivo.MaosCheias => "mãos cheias",
        Motivo.MaosVazias => "nada para largar",
        Motivo.DestinoOcupado => "lugar ocupado",
        Motivo.DestinoInvalido => "lugar inválido",
        Motivo.SemProgresso => "não consegue avançar",
        Motivo.AguardaCamada => "aguardando outra camada",
        Motivo.FaltaBloco => "falta bloco de pedra",
        Motivo.FaltaTabua => "falta tábua",
        Motivo.VigaSemApoio => "a viga precisa de parede ou coluna nas duas pontas",
        Motivo.VaoGrande => "vão grande demais: ponha uma coluna no meio",
        Motivo.EstradoCheio => "saída cheia",
        Motivo.PlantaEmCima => "há uma árvore, rocha ou posto em cima",
        Motivo.FaltaComida => "falta comida",
        Motivo.PortaTrancada => "porta trancada no caminho",
        Motivo.FaltaSemente => "falta o que plantar (uma comida por Gelmo fica guardada)",
        Motivo.Desmaiado => "desmaiado",
        Motivo.NaoEVestivel => "esta peça não é equipamento",
        Motivo.SemEquipamento => "nenhuma peça neste lugar do corpo",
        Motivo.NaoCabe => "não cabe aqui",
        Motivo.NadaEmCima => "a ameia não aceita nada em cima",
        Motivo.SemMuroAtras => "a mão-francesa precisa de um muro atrás",
        Motivo.Equipado => "equipado só luta: tire o equipamento (F3)",
        Motivo.SemFlechas => "sem flechas",
        Motivo.FlechasForaDeAlcance => "flechas fora de alcance: há um inimigo perto delas",
        Motivo.SemFlores => "sem flores por perto",
        Motivo.EsperandoAbelhas => "vazia: espera abelhas de uma colmeia cheia por perto",
        Motivo.ColmeiaCheia => "cheia de favos",
        Motivo.SemTrilho => "sem trilho ao lado",
        Motivo.SemDescarga => "o trilho não chega a uma estação de descarga",
        Motivo.SemEspacoAtras => "falta 1 bloco livre atrás do carrinho, na ponta do trilho",
        Motivo.TrilhoOcupado => "outro carrinho já usa este trilho",
        Motivo.ArmazemCheio => "carrinho parado: armazém cheio",
        Motivo.Pensando => "pensando no que fazer com o que carrega",
        Motivo.ParadoPorOrdem => "parado, como você mandou",
        Motivo.SemServicoNoSetor => "esperando serviço no setor dele",
        Motivo.SemVisao => "sem visão do alvo",
        Motivo.Crescendo => "crescendo",
        Motivo.ArvoreSemSemente => "parou de crescer: a árvore-mãe está sem o Coração",
        Motivo.ArvorePequena => "a árvore-mãe não sustenta mais Gelmos por enquanto",
        Motivo.FaltaCama => "falta cama livre",
        Motivo.PoucaComida => "pouca comida para mais um",
        Motivo.Pausada => "parado pelo jogador",
        Motivo.PonteObstruida => "há algo no caminho da ponte",
        Motivo.SemApoio => "sem apoio: longe demais de uma coluna firme",
        _ => "",
    };
}

/// <summary>Algo que se pode carregar ou vestir. Está no chão (Celula), nas mãos (Carregador) ou no corpo (VestidoPor).</summary>
public sealed class Item
{
    public required int Id { get; init; }
    public required string Tipo { get; init; }

    /// <summary>Quantos há neste monte. Zero: o monte acabou ou se juntou a outro.</summary>
    public int Quantidade { get; internal set; } = 1;

    public Celula Celula { get; internal set; }
    public Gelmo? Carregador { get; internal set; }
    /// <summary>Vestido: fica fora da lista de itens soltos e do índice do chão; mantém a identidade ao trocar ou tirar.</summary>
    public Gelmo? VestidoPor { get; internal set; }
    /// <summary>Troncos de uma árvore que ainda está caindo: até este instante, a colônia não os recolhe.</summary>
    internal double PousaEm { get; set; }
    /// <summary>O jogador mandou recolher este monte: ele vai na frente para o armazém.</summary>
    public bool Recolher { get; internal set; }
    /// <summary>Saiu de uma escavação marcada para não guardar: fica onde caiu, até uma obra usar ou a limpeza recolher.</summary>
    public bool Fica { get; internal set; }
    /// <summary>As abelhas e os favos de uma colmeia que está sendo levada.</summary>
    public Enxame? Enxame { get; internal set; }
}

/// <summary>Uma ordem no quadro. Com Dono é ordem direta; sem Dono, qualquer Gelmo pode assumir.</summary>
public sealed class Tarefa
{
    public required int Id { get; init; }
    public required TipoTarefa Tipo { get; init; }
    public required Celula Destino { get; init; }

    /// <summary>Assento reservado numa mesa, para quem vai comer sentado.</summary>
    public Celula? Assento { get; internal set; }
    public Item? Item { get; internal set; }
    public string? LugarDoCorpo { get; internal set; }
    public Gelmo? Dono { get; init; }

    /// <summary>Criada pela própria colônia, como abastecer um estrado. É refeita sozinha se deixar de valer.</summary>
    public bool Automatica { get; init; }

    public EstadoTarefa Estado { get; internal set; }

    /// <summary>Continua visível durante um novo teste e só some quando a tarefa volta a andar.</summary>
    public Motivo Motivo { get; internal set; }

    public Gelmo? Executor { get; internal set; }

    public bool Ativa => Estado is EstadoTarefa.Reservada or EstadoTarefa.EmExecucao;

    /// <summary>Onde está o problema ou o trabalho, para a câmera.</summary>
    /// <summary>Posto em que se trabalha, nas tarefas de produzir, ou a mesa de quem vai comer.</summary>
    public Posto? Posto { get; internal set; }

    /// <summary>O que o Gelmo faz, nas tarefas em que isso vem do conteúdo: "cortando pinheiro".</summary>
    public string? Descricao { get; init; }
    /// <summary>O jogador apontou isto para destruir (Ctrl + botão direito): ganha caixa vermelha e ícone próprio.</summary>
    public bool Demolir { get; internal set; }
    /// <summary>Ao cavar ou minerar: o que sair fica no chão.</summary>
    public bool Deixar { get; internal set; }

    public Categoria Categoria { get; internal set; }
    /// <summary>Prioridade só desta tarefa; null segue a do setor.</summary>
    public Prioridade? Propria { get; internal set; }
    public bool Urgente => Propria == Prioridade.MuitoAlta;

    public Setor? Setor { get; internal set; }
    /// <summary>Como ela é contada no setor. Null nas tarefas automáticas.</summary>
    public string? Servico { get; internal set; }

    /// <summary>O que será plantado; na coleta, a árvore a cortar com fruta e tudo; ao colher mel, o pote a levar.</summary>
    public string? Especie { get; init; }

    /// <summary>A peça a construir. Null no bloco comum e nas outras tarefas.</summary>
    public Terreno.Peca? Peca { get; init; }

    /// <summary>Ao cavar: a rotação do degrau de terra que fica no lugar do bloco. Null se o bloco só sai.</summary>
    public int? Degrau { get; internal set; }

    /// <summary>Ao cavar: as ordens que se encostam têm o mesmo número, e descem juntas, camada por camada.</summary>
    internal int Grupo { get; set; } = -1;

    /// <summary>Num túnel, o trecho, contado de 1, e a distância até a entrada dele. Fora de um, 0.</summary>
    internal int Ramo { get; set; }
    internal int Fatia { get; set; }

    /// <summary>Blocos que já chegaram à obra de uma peça que gasta mais de um.</summary>
    public int Entregues { get; internal set; }

    public Celula Local => Item is { Carregador: null } ? Item.Celula : Destino;

    internal double UltimoTeste { get; set; } = double.NegativeInfinity;
    internal double ProximoTeste { get; set; }
    internal double ValidadeDasReservas { get; set; }
}
