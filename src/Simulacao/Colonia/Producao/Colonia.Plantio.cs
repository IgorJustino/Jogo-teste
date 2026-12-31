using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

// Plantar árvores e batatas, fazê-las crescer e colher a plantação.
public sealed partial class Colonia
{
    private const float DuracaoDoPlantio = 3f;
    private const int EtapasDoCrescimento = 5;
    private const int AlturaLivreParaCrescer = 6;

    // Árvores novas e plantas que rebrotam. Enquanto crescem, não barram o caminho nem rendem o total.
    private readonly Dictionary<Celula, (double Plantada, int Etapa, float EscalaFinal)> _mudas = [];
    private readonly List<Celula> _aCrescer = [];

    // Com esta sobra por Gelmo, a colheita automática espera, e as batatas ficam guardadas no pé.
    private const int ComidaDeSobra = 10;

    private readonly HashSet<Celula> _cultivos = [];
    private readonly Dictionary<string, Motivo> _sementes = [];

    public event Action<Planta>? PlantaCriada;

    public int Mudas => _mudas.Count;

    /// <summary>Marca um lugar para plantar. Devolve null se não for terra livre ou se ficar perto demais de outra árvore.</summary>
    public Tarefa? PedirPlantio(Celula lugar, string especie)
    {
        if (_catalogos?.Plantas.GetValueOrDefault(especie) is not { Plantavel: true } tipo) return null;
        if (VasoEm(lugar) is { } vaso) return vaso.Tipo.Enfeite!.Vaso == tipo.Grupo && vaso.Planta != especie ? RegistrarObra(TipoTarefa.Plantar, lugar, "plantando " + tipo.Nome, especie) : null;
        if (tipo.Crescimento <= 0f) return PodeCultivar(lugar, especie) ? RegistrarObra(TipoTarefa.Plantar, lugar, "plantando " + tipo.Nome, especie) : null;
        if (!PodePlantar(lugar) || ArvorePerto(lugar, tipo.Espaco)) return null;
        return RegistrarObra(TipoTarefa.Plantar, lugar, "plantando " + tipo.Nome, especie);
    }

    /// <summary>Terra livre, à distância da água e com a sombra que a espécie pede. As árvores têm regra própria.</summary>
    public bool PodeCultivar(Celula lugar, string especie) =>
        _catalogos?.Plantas.GetValueOrDefault(especie) is { Plantavel: true, Crescimento: <= 0f } tipo && PodePlantar(lugar) &&
        (tipo.Agua == 0 || _navegacao.PertoDaAgua(lugar, tipo.Agua)) && (!tipo.Sombra || NaSombra(lugar));

    /// <summary>O vaso pronto desta célula, se houver.</summary>
    public Posto? VasoEm(Celula c) => _lugares.ContainsKey(c) ? _postos.Find(p => p.Canto == c && p is { Pronto: true, Tipo.Enfeite.Vaso: not null }) : null;

    /// <summary>Embaixo de um teto, ou a até 3 blocos de uma árvore.</summary>
    private bool NaSombra(Celula c)
    {
        for (var y = c.Y + 2; y <= c.Y + AlturaLivreParaCrescer; y++)
            if (_navegacao.Cheio(c.X, y, c.Z)) return true;
        for (var dz = -3; dz <= 3; dz++)
        for (var dx = -3; dx <= 3; dx++)
        for (var dy = -2; dy <= 2; dy++)
            if (ArvoreEm(new Celula(c.X + dx, c.Y + dy, c.Z + dz)) is not null) return true;
        return false;
    }

    /// <summary>O item que se leva até lá para fazer a tarefa: a semente ou o pote vazio.</summary>
    private string? LevaPara(Tarefa tarefa) => tarefa.Tipo == TipoTarefa.ColherMel ? tarefa.Especie : SementeDe(tarefa);

    private string? SementeDe(Tarefa tarefa) => tarefa.Tipo == TipoTarefa.Plantar ? _catalogos?.Plantas[tarefa.Especie!].Semente : null;

    /// <summary>Se a semente é comida, uma porção por Gelmo fica guardada: plantar não deixa ninguém com fome.</summary>
    private Motivo EsperaDaSemente(string semente)
    {
        if (_sementes.TryGetValue(semente, out var espera)) return espera;
        bool ha = false, livre = false;
        foreach (var item in _itens)
        {
            if (item.Tipo != semente || item.Quantidade == 0 || item.Carregador is not null || EmEntrada(item.Celula)) continue;
            ha = true;
            livre |= Disponivel(item);
        }
        var guardada = false;
        if (_tiposDeItem![semente].Alimento > 0f)
        {
            var jaSeparadas = 0;
            foreach (var t in _tarefas)
                if (t.Ativa && t.Item is not null && SementeDe(t) == semente) jaSeparadas++;
            guardada = Comida - jaSeparadas <= _gelmos.Count;
        }
        return _sementes[semente] = !ha || guardada ? Motivo.FaltaSemente : livre ? Motivo.Nenhum : Motivo.ItemIndisponivel;
    }

    /// <summary>
    /// Marca a colheita do que amadureceu: a plantação e as árvores de fruta, quando falta comida, e os cristais, sempre.
    /// Longe da colônia, e na batata e nas hortaliças selvagens, quem decide é o jogador.
    /// </summary>
    private void CuidarDaPlantacao()
    {
        CancelarAutomaticas(t => t is { Tipo: TipoTarefa.Coletar, Ativa: false } && !_cultivos.Contains(t.Destino));
        if (_cultivos.Count == 0) return;
        var falta = Comida < ComidaDeSobra * _gelmos.Count;
        foreach (var c in _cultivos)
        {
            if (_mudas.ContainsKey(c) || _obras.ContainsKey(c) || TipoDa(_plantas[c]) is not { } tipo) continue;
            var comida = tipo.Coleta == "alimento";
            if (!(comida && falta) && tipo.Coleta != "cristal") continue;
            if (comida && tipo.Semente is not null || PertoDaColonia(c)) RegistrarObra(TipoTarefa.Coletar, c, tipo.Acao, automatica: true);
        }
    }

    private const int AlcanceDaColonia = 24;

    private bool PertoDaColonia(Celula c)
    {
        foreach (var posto in _postos)
            if (posto.Tipo.Colmeia?.Natural != true && Math.Max(Math.Abs(posto.Canto.X - c.X), Math.Abs(posto.Canto.Z - c.Z)) <= AlcanceDaColonia) return true;
        return false;
    }

    private bool PodePlantar(Celula c)
    {
        if (!_navegacao.PodeFicar(c) || _navegacao.TemEscada(c) || NoTrilho(c) || _lugares.ContainsKey(c) || _mudas.ContainsKey(c)) return false;
        // Nada toma o lugar de um pé de batata, de uma hortaliça ou de um cristal. O de uma flor, sim.
        if (_plantas.TryGetValue(c, out var atual) && TipoDa(atual) is { } tipo && (tipo.Vira is not null || tipo.Depois is not null || (tipo.Rebrota > 0f && tipo.Coleta != TipoPlanta.Enfeite))) return false;
        return TipoEm(c with { Y = c.Y - 1 })?.Id is "base:grama" or "base:terra";
    }

    private bool ArvorePerto(Celula c, float espaco)
    {
        var raio = (int)MathF.Ceiling(espaco) - 1;
        for (var dz = -raio; dz <= raio; dz++)
        for (var dx = -raio; dx <= raio; dx++)
        {
            if (dx * dx + dz * dz >= espaco * espaco) continue;
            for (var dy = -3; dy <= 3; dy++)
            {
                var outra = new Celula(c.X + dx, c.Y + dy, c.Z + dz);
                if (_obras.GetValueOrDefault(outra) is { Tipo: TipoTarefa.Plantar } obra && _catalogos!.Plantas[obra.Especie!].Crescimento > 0f && !_lugares.ContainsKey(outra)) return true;
                if (_plantas.TryGetValue(outra, out var planta) && TipoDa(planta) is { Vida: > 0 }) return true;
            }
        }
        return false;
    }

    private void TerminarPlantio(Tarefa tarefa)
    {
        var c = tarefa.Destino;
        if (VasoEm(c) is { } vaso)
        {
            vaso.Planta = tarefa.Especie;
            return;
        }
        TirarPlanta(c);
        // Giro e tamanho variam com o lugar, sem sorteio: a mesma partida dá sempre o mesmo resultado.
        var variacao = (uint)(c.X * 73856093 ^ c.Z * 19349663) % 1000 / 1000f;
        _mudas[c] = (Agora, 1, SementeDe(tarefa) is null ? 0.9f + 0.2f * variacao : 1f);
        PorPlanta(c, new Planta(tarefa.Especie!, c.X + 0.5f, c.Y, c.Z + 0.5f, variacao * MathF.Tau, 1f / EtapasDoCrescimento));
    }

    private void Rebrotar(Celula c, Planta colhida)
    {
        if (TipoDa(colhida) is not { Rebrota: > 0 }) return;
        _mudas[c] = (Agora, 1, colhida.Escala);
        PorPlanta(c, colhida with { Escala = colhida.Escala / EtapasDoCrescimento });
    }

    private float TempoDeCrescer(Planta planta) => TipoDa(planta) is { Crescimento: > 0 } arvore ? arvore.Crescimento : TipoDa(planta)!.Rebrota;

    private void PorPlanta(Celula c, Planta planta)
    {
        _plantas[c] = planta;
        Acompanhar(c, planta);
        PlantaCriada?.Invoke(planta);
    }

    // ---- Fases: fruta que aparece, flor que espera as abelhas, fruto que amadurece ----

    // Só as plantas que viram outra: desde quando estão nesta fase, já crescidas, e quantas visitas receberam.
    private readonly Dictionary<Celula, (double Desde, int Visitas)> _fases = [];

    private void Acompanhar(Celula c, Planta planta)
    {
        if (TipoDa(planta) is not { } tipo) return;
        if (tipo.Semente is not null || (tipo.Depois is not null && tipo.Coleta != Minerar)) _cultivos.Add(c);
        else _cultivos.Remove(c);
        if (tipo.Vira is not null) _fases[c] = (Agora, 0);
        else _fases.Remove(c);
    }

    /// <summary>Quantas visitas de abelhas faltam para a planta mudar de fase; zero se não depende delas.</summary>
    public int VisitasQueFaltam(Celula c) => _fases.TryGetValue(c, out var fase) && _plantas.TryGetValue(c, out var planta) ? Math.Max(0, TipoDa(planta)!.Vira!.Visitas - fase.Visitas) : 0;

    private void MudarDeFase()
    {
        _aCrescer.Clear();
        foreach (var (c, fase) in _fases)
        {
            if (_mudas.ContainsKey(c)) _fases[c] = (Agora, 0);
            else if (TipoDa(_plantas[c])!.Vira! is var vira && Agora - fase.Desde >= vira.Segundos && fase.Visitas >= vira.Visitas && !_obras.ContainsKey(c)) _aCrescer.Add(c);
        }
        foreach (var c in _aCrescer) TrocarPlanta(c, TipoDa(_plantas[c])!.Vira!.Planta);
    }

    /// <summary>A mesma planta, no mesmo lugar e do mesmo tamanho, em outra fase.</summary>
    private void TrocarPlanta(Celula c, string tipo)
    {
        var planta = _plantas[c];
        PlantaRemovida?.Invoke(planta);
        PorPlanta(c, planta with { Tipo = tipo });
    }

    private void SoltarFruto(Celula c, Planta planta, TipoPlanta tipo)
    {
        if ((int)MathF.Round(tipo.Quantidade * planta.Escala) is > 0 and var total) CriarItem(tipo.Solta, c, total, true);
    }

    /// <summary>Tira só o fruto. A árvore fica em pé; a planta baixa volta a crescer até florir.</summary>
    private void ColherFruto(Celula c, Planta planta, string depois)
    {
        SoltarFruto(c, planta, TipoDa(planta)!);
        if (_catalogos!.Plantas[depois].Vida > 0f)
        {
            TrocarPlanta(c, depois);
            return;
        }
        TirarPlanta(c);
        Rebrotar(c, planta with { Tipo = depois });
    }

    /// <summary>Cresce em etapas. Embaixo de um teto, a árvore espera; sem água por perto, a plantação também.</summary>
    private void Crescer()
    {
        _aCrescer.Clear();
        foreach (var (c, muda) in _mudas)
            if (Agora - muda.Plantada >= TempoDeCrescer(_plantas[c]) / (EtapasDoCrescimento - 1) * muda.Etapa) _aCrescer.Add(c);

        foreach (var c in _aCrescer)
        {
            var livre = true;
            var tipo = TipoDa(_plantas[c])!;
            var arvore = tipo.Crescimento > 0;
            if (tipo.Agua > 0) livre = _navegacao.PertoDaAgua(c, tipo.Agua);
            for (var y = 1; arvore && y <= AlturaLivreParaCrescer; y++) livre &= !_navegacao.Cheio(c.X, c.Y + y, c.Z);
            if (!livre) continue;

            var muda = _mudas[c];
            var planta = _plantas[c];
            var etapa = muda.Etapa + 1;
            PlantaRemovida?.Invoke(planta);
            PorPlanta(c, planta with { Escala = muda.EscalaFinal * etapa / EtapasDoCrescimento });
            if (etapa < EtapasDoCrescimento) _mudas[c] = muda with { Etapa = etapa };
            else if (arvore) Amadurecer(c);
            else _mudas.Remove(c);
        }
    }

    private void Amadurecer(Celula c)
    {
        _mudas.Remove(c);
        _navegacao.PorObstaculo(c);
        _buscador.AoMudarBloco(c.X, c.Y, c.Z);
        if (!_itensNoChao.Remove(c, out var item)) return;
        PorNoChao(item, c);
        if (_reservas.DonoDoItem(item)?.Executor is { } gelmo) BuscarCaminho(gelmo);
    }
}
