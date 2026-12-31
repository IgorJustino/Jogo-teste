using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

// O corte de árvores: cada golpe tira vida, a árvore largada se recupera, e a derrubada deixa um toco.
public sealed partial class Colonia
{
    /// <summary>Quanto um golpe do machado de pedra tira.</summary>
    public const float PoderDeCorte = 60f;
    /// <summary>Segundos de um golpe inteiro e o instante em que a lâmina acerta. A animação "cortar" segue os mesmos tempos.</summary>
    public const float DuracaoDoGolpe = 1f, InstanteDoGolpe = 0.42f;

    private const double EsperaParaSarar = 20, EntreCuras = 2;
    private const float Cura = 60f;
    // Tempo para a árvore tombar e as toras pararem de rolar: antes disso ninguém as pega.
    private const double TempoDaQueda = 4;

    // Só as árvores feridas: quanto já perderam e quando começam a se recuperar.
    private readonly Dictionary<Celula, (float Dano, double Sara)> _cortes = [];

    /// <summary>O machado acertou, e a árvore continua em pé. O rumo é o lado oposto ao de quem bateu.</summary>
    public event Action<Planta, (int X, int Z)>? ArvoreGolpeada;

    /// <summary>
    /// Uma árvore foi derrubada e soltou os troncos deste monte. O rumo é o lado para onde ela cai, ou zero se ninguém a cortou.
    /// </summary>
    public event Action<Planta, Item, (int X, int Z)>? ArvoreDerrubada;

    /// <summary>Vida que resta a uma árvore, ou nulo se não há árvore de corte ali.</summary>
    public float? VidaDaArvore(Celula c) => ArvoreEm(c) is { } tipo ? tipo.Vida - _cortes.GetValueOrDefault(c).Dano : null;

    public string? TipoDaPlantaEm(Celula c) => _plantas.TryGetValue(c, out var planta) ? planta.Tipo : null;

    /// <summary>Há aqui o toco de uma árvore derrubada: ele impede cavar, construir e plantar até ser arrancado.</summary>
    public bool TocoEm(Celula c) => _plantas.TryGetValue(c, out var planta) && _catalogos!.Plantas.Values.Any(t => t.Toco == planta.Tipo);

    /// <summary>A árvore que esta coleta derruba, ou nulo se ela só tira o fruto ou se não é de árvore.</summary>
    private TipoPlanta? Corta(Tarefa tarefa) => ArvoreEm(tarefa.Destino) is { } tipo && (tipo.Coleta == "cortar" || tarefa.Especie is not null) ? tipo : null;

    private TipoPlanta? ArvoreEm(Celula c) => _plantas.TryGetValue(c, out var planta) && TipoDa(planta) is { Vida: > 0f } tipo ? tipo : null;

    private static (int X, int Z) RumoDe(Gelmo gelmo, Celula c) => (Math.Sign(c.X - gelmo.Celula.X), Math.Sign(c.Z - gelmo.Celula.Z));

    /// <summary>Conta o golpe se a lâmina acertou neste tick. Devolve true quando a árvore cai.</summary>
    private bool Golpear(Gelmo gelmo, Celula c, TipoPlanta arvore, float antes)
    {
        static int Golpes(float trabalho) => (int)MathF.Floor((trabalho - InstanteDoGolpe) / DuracaoDoGolpe + 1f);
        if (Golpes(gelmo.Trabalho) == Golpes(antes)) return false;
        var dano = _cortes.GetValueOrDefault(c).Dano + PoderDeCorte;
        if (dano >= arvore.Vida) return true;
        _cortes[c] = (dano, Agora + EsperaParaSarar);
        ArvoreGolpeada?.Invoke(_plantas[c], RumoDe(gelmo, c));
        return false;
    }

    private void SararArvores()
    {
        if (_cortes.Count == 0) return;
        // Trocar o valor de uma chave que já existe não atrapalha quem percorre, e remover também não.
        foreach (var (c, corte) in _cortes)
        {
            if (Agora < corte.Sara) continue;
            if (corte.Dano <= Cura) _cortes.Remove(c);
            else _cortes[c] = (corte.Dano - Cura, corte.Sara + EntreCuras);
        }
    }

    private void Derrubar(Celula c, Planta planta, TipoPlanta tipo, int toras, Gelmo? quem)
    {
        var rumo = quem is null ? (0, 0) : RumoDe(quem, c);
        var lugar = OndeCai(c, rumo, toras);
        var item = CriarItem(tipo.Solta, lugar, toras);
        // Juntou-se a um monte que já estava ali: é ele que fica.
        if (item.Quantidade == 0) item = ItemEm(lugar) ?? item;
        item.PousaEm = Agora + TempoDaQueda;
        // Quem arranca a árvore de outro jeito, como um desabamento ou um Oco, leva o toco junto.
        if (quem is not null && tipo.Toco is { } toco)
        {
            PorPlanta(c, planta with { Tipo = toco, Escala = 1f });
            _navegacao.PorObstaculo(c);
            _buscador.AoMudarBloco(c.X, c.Y, c.Z);
        }
        ArvoreDerrubada?.Invoke(planta, item, rumo);
    }

    /// <summary>Os troncos, de 2 blocos cada, param ao longo da queda: o monte fica no meio deles, se houver chão livre ali.</summary>
    private Celula OndeCai(Celula c, (int X, int Z) rumo, int toras)
    {
        if (rumo == (0, 0)) return c;
        for (var longe = Math.Clamp(toras, 1, 3); longe > 0; longe--)
        for (var dy = 0; dy >= -2; dy--)
        {
            var adiante = new Celula(c.X + rumo.X * longe, c.Y + dy, c.Z + rumo.Z * longe);
            if (_navegacao.PodeFicar(adiante) && !_lugares.ContainsKey(adiante) && !_obras.ContainsKey(adiante) && !_navegacao.TemPonte(adiante) && !NoTrilho(adiante)) return adiante;
        }
        return c;
    }
}
