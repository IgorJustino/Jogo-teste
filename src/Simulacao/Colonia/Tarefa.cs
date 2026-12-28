namespace Simulacao.Colonia;

public enum TipoTarefa { Ir, Pegar, Largar, Levar, Cavar, Minerar, Talhar, Construir }

public enum EstadoTarefa { Livre, Reservada, EmExecucao, Bloqueada, Concluida, Cancelada }

/// <summary>Por que uma tarefa ou um Musgo está parado.</summary>
public enum Motivo { Nenhum, SemCaminho, SemEspaco, ItemIndisponivel, MaosCheias, MaosVazias, DestinoOcupado, DestinoInvalido, SemProgresso,
    AguardaCamada, FaltaBloco, EstradoCheio, PlantaEmCima, SemApoio }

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
        Motivo.EstradoCheio => "estrado cheio",
        Motivo.PlantaEmCima => "há uma planta grande em cima",
        Motivo.SemApoio => "sem apoio: longe demais de uma coluna firme",
        _ => "",
    };
}

/// <summary>Algo que se pode carregar. Está no chão (Celula) ou nas mãos de alguém (Carregador).</summary>
public sealed class Item
{
    public required int Id { get; init; }
    public required string Tipo { get; init; }

    /// <summary>Quantos há neste monte. Zero: o monte acabou ou se juntou a outro.</summary>
    public int Quantidade { get; internal set; } = 1;

    public Celula Celula { get; internal set; }
    public Musgo? Carregador { get; internal set; }
}

/// <summary>Uma ordem no quadro. Com Dono é ordem direta; sem Dono, qualquer Musgo pode assumir.</summary>
public sealed class Tarefa
{
    public required int Id { get; init; }
    public required TipoTarefa Tipo { get; init; }
    public required Celula Destino { get; init; }
    public Item? Item { get; internal set; }
    public Musgo? Dono { get; init; }

    /// <summary>Criada pela própria colônia, como abastecer um estrado. É refeita sozinha se deixar de valer.</summary>
    public bool Automatica { get; init; }

    public EstadoTarefa Estado { get; internal set; }

    /// <summary>Continua visível durante um novo teste e só some quando a tarefa volta a andar.</summary>
    public Motivo Motivo { get; internal set; }

    public Musgo? Executor { get; internal set; }

    public bool Ativa => Estado is EstadoTarefa.Reservada or EstadoTarefa.EmExecucao;

    /// <summary>Onde está o problema ou o trabalho, para a câmera.</summary>
    public Celula Local => Item is { Carregador: null } ? Item.Celula : Destino;

    internal double UltimoTeste { get; set; } = double.NegativeInfinity;
    internal double ProximoTeste { get; set; }
    internal double ValidadeDasReservas { get; set; }
}
