using Simulacao.Terreno;

namespace Simulacao.Colonia;

// Plantar árvores e fazê-las crescer.
public sealed partial class Colonia
{
    private const float DuracaoDoPlantio = 3f;
    private const int EtapasDoCrescimento = 5;
    private const int AlturaLivreParaCrescer = 6;

    // Árvores novas e plantas que rebrotam. Enquanto crescem, não barram o caminho nem rendem o total.
    private readonly Dictionary<Celula, (double Plantada, int Etapa, float EscalaFinal)> _mudas = [];
    private readonly List<Celula> _aCrescer = [];

    public event Action<Planta>? PlantaCriada;

    public int Mudas => _mudas.Count;

    /// <summary>Marca um lugar para plantar. Devolve null se não for terra livre ou se ficar perto demais de outra árvore.</summary>
    public Tarefa? PedirPlantio(Celula lugar, string especie)
    {
        if (_catalogos?.Plantas.GetValueOrDefault(especie) is not { Crescimento: > 0 } tipo) return null;
        if (!PodePlantar(lugar) || ArvorePerto(lugar, tipo.Espaco)) return null;
        return RegistrarObra(TipoTarefa.Plantar, lugar, "plantando " + tipo.Nome, especie);
    }

    private bool PodePlantar(Celula c)
    {
        if (!_navegacao.PodeFicar(c) || _navegacao.TemEscada(c) || _lugares.ContainsKey(c) || _mudas.ContainsKey(c)) return false;
        // Uma árvore não toma o lugar de um pé de batata.
        if (_plantas.TryGetValue(c, out var atual) && TipoDa(atual) is { Rebrota: > 0 }) return false;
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
                if (_obras.GetValueOrDefault(outra)?.Tipo == TipoTarefa.Plantar) return true;
                if (_plantas.TryGetValue(outra, out var planta) && TipoDa(planta) is { Crescimento: > 0 }) return true;
            }
        }
        return false;
    }

    private void TerminarPlantio(Tarefa tarefa)
    {
        var c = tarefa.Destino;
        TirarPlanta(c);
        // Giro e tamanho variam com o lugar, sem sorteio: a mesma partida dá sempre o mesmo resultado.
        var variacao = (uint)(c.X * 73856093 ^ c.Z * 19349663) % 1000 / 1000f;
        _mudas[c] = (Agora, 1, 0.9f + 0.2f * variacao);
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
        PlantaCriada?.Invoke(planta);
    }

    /// <summary>Cresce em etapas. Embaixo de um teto, a árvore espera.</summary>
    private void Crescer()
    {
        _aCrescer.Clear();
        foreach (var (c, muda) in _mudas)
            if (Agora - muda.Plantada >= TempoDeCrescer(_plantas[c]) / (EtapasDoCrescimento - 1) * muda.Etapa) _aCrescer.Add(c);

        foreach (var c in _aCrescer)
        {
            var livre = true;
            var arvore = TipoDa(_plantas[c])!.Crescimento > 0;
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
