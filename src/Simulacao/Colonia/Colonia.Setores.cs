using Simulacao.Terreno;

namespace Simulacao.Colonia;

// Setores de trabalho: juntam obras, escavações, árvores, plantas e canteiros para dar uma ordem só ao conjunto.
public sealed partial class Colonia
{
    private const string Cubo = "forma:base:inteiro";
    private static readonly string[] NomesDeSetor = ["Obra", "Escavação", "Derrubada", "Colheita", "Plantação", "Mineração"];

    private readonly List<Setor> _setores = [];
    private readonly Setor?[] _ativos = new Setor?[NomesDeSetor.Length];
    private readonly List<Tarefa> _chamados = [];
    // O molde que está sendo marcado: o que se cava agora é dele.
    private Setor? _marcandoEm;

    public IReadOnlyList<Setor> Setores => _setores;

    /// <summary>O nome que o jogador deu ao mundo.</summary>
    public string NomeDoMundo { get; private set; } = "Pedravento";

    public void BatizarMundo(string nome)
    {
        if (Aparar(nome) is { } certo) NomeDoMundo = certo;
    }

    /// <summary>O setor que recebe o que o jogador marcar agora, ou null se ainda não há nenhum desse tipo.</summary>
    public Setor? Ativo(TipoSetor tipo) => _ativos[(int)tipo];

    public void Ativar(Setor setor)
    {
        if (_setores.Contains(setor)) _ativos[(int)setor.Tipo] = setor;
    }

    /// <summary>Cria um setor vazio e já o deixa ativo.</summary>
    public Setor CriarSetor(TipoSetor tipo)
    {
        var setor = NovoSetor(tipo, NomesDeSetor[(int)tipo]);
        _ativos[(int)tipo] = setor;
        return setor;
    }

    private Setor NovoSetor(TipoSetor tipo, string nome)
    {
        var numero = 1;
        while (_setores.Exists(s => s.Nome == $"{nome} {numero}")) numero++;
        var setor = new Setor { Id = _setores.Count == 0 ? 1 : _setores.Max(s => s.Id) + 1, Tipo = tipo, Nome = $"{nome} {numero}" };
        _setores.Add(setor);
        return setor;
    }

    public void Renomear(Setor setor, string nome)
    {
        if (Aparar(nome) is { } certo) setor.Nome = certo;
    }

    private static string? Aparar(string nome)
    {
        nome = nome.Trim();
        return nome.Length == 0 ? null : nome.Length > 24 ? nome[..24].TrimEnd() : nome;
    }

    /// <summary>Desmarca tudo que ainda falta no setor e o apaga. O que já foi construído fica.</summary>
    public void DesfazerSetor(Setor setor)
    {
        foreach (var tarefa in _tarefas.Where(t => t.Setor == setor && !t.Automatica).ToArray()) Cancelar(tarefa);
        foreach (var posto in _postos.Where(p => p.Setor == setor && !p.Pronto).ToArray()) RemoverPosto(posto);
        foreach (var tarefa in _tarefas)
            if (tarefa.Setor == setor) tarefa.Setor = null;
        foreach (var gelmo in _gelmos)
            if (gelmo.Setor == setor) gelmo.Setor = null;
        _setores.Remove(setor);
        if (_ativos[(int)setor.Tipo] == setor) _ativos[(int)setor.Tipo] = _setores.FindLast(s => s.Tipo == setor.Tipo);
    }

    // ---- O que entra em cada setor ----

    private static TipoSetor? SetorDoServico(Tarefa tarefa) => tarefa.Automatica || tarefa.Dono is not null ? null : tarefa.Tipo switch
    {
        TipoTarefa.Construir or TipoTarefa.Reparar => TipoSetor.Obras,
        TipoTarefa.Cavar => TipoSetor.Mineracao,
        TipoTarefa.Plantar => TipoSetor.Plantacao,
        TipoTarefa.Coletar => tarefa.Categoria switch { Categoria.Cortar => TipoSetor.Derrubada, Categoria.Cavar => TipoSetor.Mineracao, _ => TipoSetor.Colheita },
        _ => null,
    };

    /// <summary>O setor ativo do tipo, criado agora se preciso. Fora das obras, um setor já terminado recomeça a conta.</summary>
    private Setor ParaMarcar(TipoSetor tipo)
    {
        // O molde é só do que ele desenhou: ordem avulsa vai para um setor comum.
        var setor = _ativos[(int)tipo] is { Molde: null } ativo ? ativo : _setores.FindLast(s => s.Tipo == tipo && s.Molde is null) ?? CriarSetor(tipo);
        if (tipo != TipoSetor.Obras && setor._feitos.Count > 0 && !_tarefas.Exists(t => t.Setor == setor && t.Estado != EstadoTarefa.Concluida)) setor._feitos.Clear();
        return setor;
    }

    private void PorNoSetor(Tarefa tarefa)
    {
        if (SetorDoServico(tarefa) is not { } tipo) return;
        tarefa.Setor = tarefa.Tipo == TipoTarefa.Cavar && _marcandoEm is { } molde ? molde : ParaMarcar(tipo);
        tarefa.Servico = ServicoDe(tarefa);
    }

    private Posto? PorNoSetor(Posto? posto)
    {
        if (posto is { Pronto: false }) posto.Setor = ParaMarcar(TipoSetor.Obras);
        return posto;
    }

    private string ServicoDe(Tarefa tarefa) => tarefa.Tipo switch
    {
        TipoTarefa.Construir => tarefa.Peca is { } peca ? "forma:" + (peca.Forma.Viga is { } viga ? viga + "_2" : peca.Forma.Id) : Cubo,
        TipoTarefa.Coletar => _plantas.TryGetValue(tarefa.Destino, out var planta) ? "planta:" + planta.Tipo : "cavar",
        TipoTarefa.Plantar => "plantar:" + tarefa.Especie,
        TipoTarefa.Reparar => "reparar",
        _ => "cavar",
    };

    private static (string Servico, int Quantos) ServicoDe(Posto posto) => posto.Ponte is not null ? ("ponte", 1) : ("posto:" + posto.Tipo.Id, posto.Trecho?.Count ?? 1);

    /// <summary>Muda a obra de setor. Só entre setores do mesmo tipo.</summary>
    public bool Mudar(Tarefa tarefa, Setor setor)
    {
        // Cavar serve à escavação e à mineração.
        if ((SetorDoServico(tarefa) != setor.Tipo && !(tarefa.Tipo == TipoTarefa.Cavar && setor.Tipo == TipoSetor.Escavacao)) || !_setores.Contains(setor)) return false;
        tarefa.Setor = setor;
        tarefa.Servico = ServicoDe(tarefa);
        if (tarefa.Estado == EstadoTarefa.Livre) ConferirPausa(tarefa);
        return true;
    }

    public bool Mudar(Posto posto, Setor setor)
    {
        if (posto.Pronto || setor.Tipo != TipoSetor.Obras || !_setores.Contains(setor)) return false;
        posto.Setor = setor;
        RepassarPrioridade(posto);
        return true;
    }

    // ---- Andamento ----

    private static void Somar(Dictionary<string, int> conta, string chave, int quantos) => conta[chave] = conta.GetValueOrDefault(chave) + quantos;

    /// <summary>Uma obra, um corte ou um plantio terminou.</summary>
    private void ContarFeito(Tarefa tarefa)
    {
        if (tarefa.Tipo == TipoTarefa.Construir) Contar("construir");
        if (tarefa.Setor is not { } setor || tarefa.Servico is not { } servico) return;
        Somar(setor._feitos, servico, 1);
        if (tarefa.Tipo == TipoTarefa.Construir) Somar(setor._gastos, MaterialDaObra(tarefa.Peca), tarefa.Peca?.Forma.Custo ?? 1);
    }

    private void ContarFeito(Posto posto)
    {
        if (posto.Setor is not { } setor) return;
        var (servico, quantos) = ServicoDe(posto);
        Somar(setor._feitos, servico, quantos);
        foreach (var (item, custo) in posto.Tipo.Custo ?? []) Somar(setor._gastos, item, custo);
        posto.Setor = null;
    }

    /// <summary>O andamento de todos os setores, com uma passada só pelas tarefas.</summary>
    public Dictionary<Setor, ResumoDoSetor> ResumirSetores()
    {
        var resumos = new Dictionary<Setor, ResumoDoSetor>();
        foreach (var setor in _setores)
        {
            var r = resumos[setor] = new ResumoDoSetor();
            foreach (var (servico, quantos) in setor._feitos) (r._servicos[servico], r.Feitos, r.Total) = ((quantos, quantos), r.Feitos + quantos, r.Total + quantos);
            foreach (var (item, quantos) in setor._gastos) r._materiais[item] = (quantos, quantos);
        }
        foreach (var gelmo in _gelmos)
            if (gelmo.Setor is { } dele) resumos[dele].Gelmos++;
        foreach (var t in _tarefas)
        {
            if (t.Setor is not { } setor || t.Estado == EstadoTarefa.Concluida) continue;
            var r = resumos[setor];
            r.Andando |= t.Ativa;
            if (t.Motivo is not (Motivo.Nenhum or Motivo.AguardaCamada)) r._motivos[t.Motivo] = r._motivos.GetValueOrDefault(t.Motivo) + 1;
            // As tarefas automáticas levam material a um posto: quem conta é o posto.
            if (t.Servico is null) continue;
            Faltar(r, t.Servico, 1, t.Destino);
            if (t.Tipo == TipoTarefa.Construir) Precisar(r, MaterialDaObra(t.Peca), t.Entregues, t.Peca?.Forma.Custo ?? 1);
        }
        foreach (var posto in _postos)
        {
            if (posto is not { Setor: { } setor, Pronto: false }) continue;
            var (servico, quantos) = ServicoDe(posto);
            var r = resumos[setor];
            Faltar(r, servico, quantos, posto.Canto);
            foreach (var (item, custo) in posto.Tipo.Custo ?? []) Precisar(r, item, Math.Min(custo, Estoque(posto, item)), custo);
        }
        foreach (var (setor, r) in resumos)
            r.Parado = r.Feitos == r.Total ? Motivo.Nenhum : setor.Prioridade == Prioridade.Parada ? Motivo.Pausada
                : r.Andando || r._motivos.Count == 0 ? Motivo.Nenhum : r._motivos.MaxBy(m => m.Value).Key;
        return resumos;

        static void Faltar(ResumoDoSetor r, string servico, int quantos, Celula lugar)
        {
            var (feitos, total) = r._servicos.GetValueOrDefault(servico);
            r._servicos[servico] = (feitos, total + quantos);
            r.Total += quantos;
            r.Lugar ??= lugar;
        }
        static void Precisar(ResumoDoSetor r, string item, int entregues, int total)
        {
            var (ha, precisa) = r._materiais.GetValueOrDefault(item);
            r._materiais[item] = (ha + entregues, precisa + total);
        }
    }

    /// <summary>Quanto já chegou deste item, sem passar do que a obra pede.</summary>
    public int Entregue(Posto posto, string item) => Math.Min(posto.Tipo.Custo?.GetValueOrDefault(item) ?? 0, Estoque(posto, item));

    /// <summary>Se alguém trabalha nesta obra agora e, se não, o que a segura.</summary>
    public (bool Andando, Motivo Motivo) EstadoDaObra(Posto posto)
    {
        var motivo = Motivo.Nenhum;
        foreach (var tarefa in _tarefas)
        {
            if (tarefa.Estado == EstadoTarefa.Concluida || PostoDe(tarefa) != posto) continue;
            if (tarefa.Ativa) return (true, Motivo.Nenhum);
            if (motivo == Motivo.Nenhum) motivo = tarefa.Motivo;
        }
        return (false, motivo != Motivo.Nenhum ? motivo : posto.Impedimento);
    }

    // ---- Gelmos designados ----

    private bool PodeSerDesignado(Gelmo gelmo) => gelmo.Setor is null && !SoLuta(gelmo);

    /// <summary>Quantos Gelmos trabalham sem setor fixo. Quem está equipado para lutar não conta.</summary>
    public int SemSetor => _gelmos.Count(PodeSerDesignado);

    /// <summary>Põe mais um Gelmo no setor, de preferência um à toa. Ele termina antes o que já começou.</summary>
    public bool Designar(Setor setor)
    {
        if (!_setores.Contains(setor) || _gelmos.Where(PodeSerDesignado).OrderBy(g => g.Tarefa is null ? 0 : 1).ThenBy(g => g.Id).FirstOrDefault() is not { } gelmo) return false;
        gelmo.Setor = setor;
        return true;
    }

    /// <summary>Os escolhidos passam a ser do setor e vão logo para ele. O que carregam continua com eles.</summary>
    public int Designar(IEnumerable<Gelmo> grupo, Setor setor)
    {
        if (!_setores.Contains(setor)) return 0;
        var quantos = 0;
        foreach (var gelmo in grupo.ToArray())
        {
            if (gelmo.Desmaiado || SoLuta(gelmo)) continue;
            CancelarOrdens(gelmo);
            PararDeLutar(gelmo);
            LargarOServico(gelmo);
            (gelmo.Parado, gelmo.Segurando, gelmo.EsperaAte) = (false, false, 0);
            gelmo.Setor = setor;
            Escolher(gelmo);
            quantos++;
        }
        return quantos;
    }

    public bool Dispensar(Setor setor)
    {
        if (_gelmos.FindLast(g => g.Setor == setor) is not { } gelmo) return false;
        gelmo.Setor = null;
        return true;
    }

    /// <summary>Na derrubada e na colheita, o número posto no setor é quem faz: com alguém designado, os outros não entram.</summary>
    public bool SoDosDesignados(Setor setor) => setor.Tipo is TipoSetor.Derrubada or TipoSetor.Colheita && _gelmos.Exists(g => g.Setor == setor && !SoLuta(g));

    private bool TemServico(Setor setor)
    {
        foreach (var t in _tarefas)
            if (t.Setor == setor && t.Estado != EstadoTarefa.Concluida) return true;
        return _postos.Exists(p => p.Setor == setor && !p.Pronto);
    }

    /// <summary>
    /// "Muito alta" não espera ninguém terminar outra coisa: quem está mais perto larga o que ia fazer. Não vale para quem já
    /// está com a mão na massa, carrega algo, cumpre uma ordem direta ou é de outro setor; esses vêm na próxima escolha.
    /// </summary>
    private void ChamarParaMuitoAlta()
    {
        _chamados.Clear();
        foreach (var t in _tarefas)
            if (t.Dono is null && t.Estado == EstadoTarefa.Livre && Nivel(t) == NivelMuitoAlto && Pronta(t) && t.Motivo == Motivo.Nenhum) _chamados.Add(t);
        if (_chamados.Count == 0) return;
        var atoa = 0;
        foreach (var g in _gelmos)
            if (g.Tarefa is null && !g.Desmaiado && !g.Ferido && g.Inimigo is null && g.Item is null && g.Setor is null && !SoLuta(g) && Agora >= g.EsperaAte) atoa++;
        foreach (var t in _chamados)
        {
            // Quem está à toa já vem sozinho.
            if (atoa-- > 0) continue;
            Gelmo? perto = null;
            var menor = float.MaxValue;
            foreach (var g in _gelmos)
            {
                if (g.Tarefa is not { Dono: null } atual || g.Trabalhando || g.Item is not null || g.Desmaiado || g.Ferido || g.Inimigo is not null) continue;
                if (Nivel(atual) == NivelMuitoAlto || (g.Setor is { } dele && dele != t.Setor)) continue;
                if (t.Setor is { } chamado && chamado != g.Setor && SoDosDesignados(chamado)) continue;
                var distancia = Navegacao.Distancia(g.Celula, t.Local);
                if (distancia < menor) (perto, menor) = (g, distancia);
            }
            if (perto is null) return;
            Soltar(perto.Tarefa!, EstadoTarefa.Livre);
            Escolher(perto);
        }
    }
}
