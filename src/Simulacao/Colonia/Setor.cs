namespace Simulacao.Colonia;

public enum TipoSetor { Obras, Escavacao, Derrubada, Colheita, Plantacao, Mineracao }

/// <summary>Um serviço grande com nome, como "Muro norte": tudo que está nele tem uma prioridade só e Gelmos próprios.</summary>
public sealed class Setor
{
    internal readonly Dictionary<string, int> _feitos = [];
    internal readonly Dictionary<string, int> _gastos = [];

    public required int Id { get; init; }
    public required TipoSetor Tipo { get; init; }
    public string Nome { get; internal set; } = "";
    public Prioridade Prioridade { get; internal set; } = Prioridade.Normal;

    /// <summary>Os Gelmos daqui pegam outros serviços quando não há o que fazer no setor.</summary>
    public bool Ajudam { get; set; } = true;

    /// <summary>O buraco ou o túnel deste setor. Null se ele só junta ordens avulsas.</summary>
    public Molde? Molde { get; internal set; }
}

/// <summary>O andamento de um setor, contado na hora. Servico é "forma:id", "posto:id", "planta:id", "plantar:id", "cavar" ou "ponte".</summary>
public sealed class ResumoDoSetor
{
    internal readonly Dictionary<string, (int Feitos, int Total)> _servicos = [];
    internal readonly Dictionary<string, (int Entregues, int Total)> _materiais = [];
    internal readonly Dictionary<Motivo, int> _motivos = [];

    public IReadOnlyDictionary<string, (int Feitos, int Total)> Servicos => _servicos;
    public IReadOnlyDictionary<string, (int Entregues, int Total)> Materiais => _materiais;
    public int Feitos { get; internal set; }
    public int Total { get; internal set; }
    public int Gelmos { get; internal set; }
    public bool Andando { get; internal set; }

    /// <summary>Um lugar do setor em que ainda há serviço, para a câmera.</summary>
    public Celula? Lugar { get; internal set; }

    /// <summary>Por que nada anda, ou Nenhum se alguém trabalha nele ou se não há problema.</summary>
    public Motivo Parado { get; internal set; }

    public float Andamento => Total == 0 ? 0f : Feitos / (float)Total;
}
