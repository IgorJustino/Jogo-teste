using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

public enum ProblemaDeTrilho { Nenhum, Obstruido, DegrauAlto, CurvaNaSubida }

/// <summary>O caminho de um trilho, na ordem do arrasto. Com problema, vai até onde deu, e Onde diz o que o parou.</summary>
public sealed record PlanoDeTrilho(IReadOnlyList<Celula> Celulas, ProblemaDeTrilho Problema, Celula Onde);

public enum FormaDoTrilho { Reto, Curva, Subida }

// Trilhos: traçar, montar, escolher a forma de cada peça e desfazer.
public sealed partial class Colonia
{
    /// <summary>Uma fornada da forja. Cada obra pede esta quantia de uma vez, e um Gelmo a leva numa viagem.</summary>
    public const int TrilhosPorObra = 4;

    // Os lados, em ordem: a volta de um quarto leva cada um ao seguinte.
    private static readonly (int X, int Z)[] LadosDoTrilho = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    private readonly Dictionary<Celula, string> _trilhos = [];
    // Onde há trilho por fazer. Ninguém mais usa o lugar.
    private readonly HashSet<Celula> _trilhosMarcados = [];

    // Onde chegaria o material dos trechos que ainda não recebem nada.
    private readonly HashSet<Celula> _trechosEmEspera = [];
    private readonly HashSet<string> _tiposComTrecho = [];
    private readonly Dictionary<string, int> _trilhosSoltos = [];

    /// <summary>Onde há trilho e o tipo de cada um.</summary>
    public IReadOnlyDictionary<Celula, string> Trilhos => _trilhos;

    /// <summary>Muda sempre que um trilho é marcado, montado ou desfeito.</summary>
    public int VersaoDosTrilhos { get; private set; }

    /// <summary>Há trilho nesta célula, pronto ou marcado.</summary>
    public bool NoTrilho(Celula c) => _trilhos.ContainsKey(c) || _trilhosMarcados.Contains(c);

    /// <summary>Traça de um ponto ao outro, acompanhando o chão. Com os dois fora de linha, faz uma curva só, do lado em que der certo.</summary>
    public PlanoDeTrilho PlanejarTrilho(Celula a, Celula b)
    {
        var primeiroX = Math.Abs(b.X - a.X) >= Math.Abs(b.Z - a.Z);
        var plano = Tracar(a, b, primeiroX);
        if (plano.Problema == ProblemaDeTrilho.Nenhum || a.X == b.X || a.Z == b.Z) return plano;
        var outro = Tracar(a, b, !primeiroX);
        return outro.Problema == ProblemaDeTrilho.Nenhum || outro.Celulas.Count > plano.Celulas.Count ? outro : plano;
    }

    private PlanoDeTrilho Tracar(Celula a, Celula b, bool primeiroX)
    {
        var celulas = new List<Celula>();
        if (!AceitaTrilho(a)) return new(celulas, ProblemaDeTrilho.Obstruido, a);
        celulas.Add(a);
        for (var atual = a; atual.X != b.X || atual.Z != b.Z;)
        {
            var emX = atual.X != b.X && (primeiroX || atual.Z == b.Z);
            var adiante = emX ? atual with { X = atual.X + Math.Sign(b.X - atual.X) } : atual with { Z = atual.Z + Math.Sign(b.Z - atual.Z) };
            if (Seguinte(atual, adiante) is not { } proxima)
            {
                var ocupado = Enumerable.Range(-1, 3).Any(dy => _navegacao.TemObstaculo(adiante with { Y = adiante.Y + dy }) || _navegacao.PodeFicar(adiante with { Y = adiante.Y + dy }));
                return new(celulas, ocupado ? ProblemaDeTrilho.Obstruido : ProblemaDeTrilho.DegrauAlto, adiante);
            }
            celulas.Add(proxima);
            // A peça inclinada é reta: quem entra e quem sai estão na mesma linha.
            if (celulas.Count > 2 && Torta(celulas[^3], atual, proxima)) return new(celulas[..^1], ProblemaDeTrilho.CurvaNaSubida, atual);
            atual = proxima;
        }
        return new(celulas, ProblemaDeTrilho.Nenhum, b);

        static bool Torta(Celula antes, Celula meio, Celula depois)
        {
            if (antes.Y <= meio.Y && depois.Y <= meio.Y) return false;
            // Sobe para um dos lados: o outro precisa ficar em frente, e não subir também.
            return meio.X - antes.X != depois.X - meio.X || meio.Z - antes.Z != depois.Z - meio.Z || (antes.Y > meio.Y && depois.Y > meio.Y);
        }
    }

    /// <summary>A célula na coluna ao lado em que o trilho continua: no plano, um bloco acima ou um abaixo.</summary>
    private Celula? Seguinte(Celula de, Celula coluna)
    {
        if (AceitaTrilho(coluna)) return coluna;
        var (acima, abaixo) = (coluna with { Y = de.Y + 1 }, coluna with { Y = de.Y - 1 });
        if (AceitaTrilho(acima) && !_navegacao.Cheio(de.X, de.Y + 2, de.Z)) return acima;
        return AceitaTrilho(abaixo) && !_navegacao.Cheio(coluna.X, de.Y + 1, coluna.Z) ? abaixo : null;
    }

    /// <summary>Chão firme e livre, ou um trilho que já está ali.</summary>
    private bool AceitaTrilho(Celula c) => TemChaoDeTrilho(c) &&
        (NoTrilho(c) || (!_lugares.ContainsKey(c) && !_postos.Exists(p => p.NoVao(c)) && _obras.GetValueOrDefault(c) is null or { Automatica: true }));

    private bool TemChaoDeTrilho(Celula c) =>
        _navegacao.PodeFicar(c) && _navegacao.Cheio(c.X, c.Y - 1, c.Z) && Mundo.SubidaSob(c) is null && !_navegacao.TemEscada(c) && !_navegacao.TemPonte(c);

    /// <summary>Marca as obras do trilho e devolve quantos blocos novos são. Onde já há trilho, não faz nada.</summary>
    public int PedirTrilho(string tipo, PlanoDeTrilho plano)
    {
        var modelo = _catalogos!.Postos[tipo];
        if (!modelo.Trilho || plano.Problema != ProblemaDeTrilho.Nenhum) return 0;
        var novas = plano.Celulas.Where(c => !NoTrilho(c) && AceitaTrilho(c)).ToList();
        for (var i = 0; i < novas.Count; i += TrilhosPorObra)
        {
            var trecho = novas.GetRange(i, Math.Min(TrilhosPorObra, novas.Count - i));
            // O pedido do jogador vale mais que a colheita que a colônia marcou sozinha.
            foreach (var c in trecho)
                if (_obras.TryGetValue(c, out var colheita)) Cancelar(colheita);
            Marcar(new Posto(_proximoId++, DoTrecho(modelo, trecho.Count), trecho[0]) { Trecho = trecho });
        }
        return novas.Count;
    }

    private void Marcar(Posto posto)
    {
        if (PorNoSetor(Colocar(posto)) is null) return;
        foreach (var c in posto.Trecho!)
        {
            TirarPlanta(c);
            _trilhosMarcados.Add(c);
        }
        VersaoDosTrilhos++;
    }

    /// <summary>O posto do catálogo com o custo e o tempo de um trecho.</summary>
    private static TipoPosto DoTrecho(TipoPosto tipo, int blocos) =>
        tipo with { Custo = tipo.Custo!.ToDictionary(c => c.Key, c => c.Value * blocos), Montagem = tipo.Montagem * blocos };

    /// <summary>Desfaz o trilho da célula e devolve o item dele.</summary>
    public bool RemoverTrilho(Celula c)
    {
        if (!_trilhos.Remove(c, out var tipo)) return false;
        VersaoDosTrilhos++;
        foreach (var (item, quantos) in _catalogos!.Postos[tipo].Custo!) CriarItem(item, c, quantos, true);
        return true;
    }

    /// <summary>Com poucos trilhos, completa um trecho antes de começar outro: espalhados, nenhum ficaria pronto. O primeiro de cada tipo sempre recebe.</summary>
    private void EscolherTrechos()
    {
        _trechosEmEspera.Clear();
        if (_trilhosMarcados.Count == 0) return;
        _trilhosSoltos.Clear();
        _tiposComTrecho.Clear();
        foreach (var item in _itens)
            if (item.VestidoPor is null && !(item.Carregador is null && EmEntrada(item.Celula))) _trilhosSoltos[item.Tipo] = _trilhosSoltos.GetValueOrDefault(item.Tipo) + item.Quantidade;
        for (var nivel = Prioridade.MuitoAlta; nivel > Prioridade.Parada; nivel--)
        foreach (var posto in _postos)
        {
            if (posto.Trecho is null || PrioridadeDaObra(posto) != nivel) continue;
            var lugar = _lugares[posto.Canto];
            var falta = lugar.Meta - (ItemEm(posto.Canto) is { } ha && ha.Tipo == lugar.Tipo ? ha.Quantidade : 0);
            if (falta <= 0) continue;
            var sobra = _trilhosSoltos.GetValueOrDefault(lugar.Tipo) - falta;
            if (_tiposComTrecho.Add(lugar.Tipo) || sobra >= 0) _trilhosSoltos[lugar.Tipo] = sobra;
            else _trechosEmEspera.Add(posto.Canto);
        }
    }

    private void AbrirTrilhos(Posto posto)
    {
        foreach (var c in posto.Trecho!)
        {
            // Perdeu o lugar durante a obra: o que era dele volta na hora.
            if (!TemChaoDeTrilho(c) || _lugares.ContainsKey(c))
            {
                foreach (var (item, quantos) in _catalogos!.Postos[posto.Tipo.Id].Custo!) CriarItem(item, posto.Canto, quantos, true);
                continue;
            }
            _trilhos[c] = posto.Tipo.Id;
            if (!_itensNoChao.Remove(c, out var solto)) continue;
            PorNoChao(solto, c);
            if (_reservas.DonoDoItem(solto)?.Executor is { } gelmo) BuscarCaminho(gelmo);
        }
        VersaoDosTrilhos++;
    }

    /// <summary>O trilho se solta se perder o chão ou se um bloco tomar o lugar dele.</summary>
    private void ConferirTrilhos(int x, int y, int z)
    {
        var c = new Celula(x, y, z);
        if (_navegacao.Cheio(x, y, z)) RemoverTrilho(c);
        else RemoverTrilho(c with { Y = y + 1 });
    }

    /// <summary>
    /// A forma da peça, conforme os vizinhos, e quantos quartos de volta ela dá. Sem giro, a reta corre em X, a subida sobe para +X
    /// e a curva liga +X a +Z. Cada quarto leva +X a +Z. tem: quais células contam como trilho.
    /// </summary>
    public static (FormaDoTrilho Forma, int Giro) FormaEm(Celula c, Func<Celula, bool> tem)
    {
        Span<bool> liga = stackalloc bool[4];
        var sobe = -1;
        for (var i = 0; i < 4; i++)
        {
            var lado = c with { X = c.X + LadosDoTrilho[i].X, Z = c.Z + LadosDoTrilho[i].Z };
            liga[i] = tem(lado) || tem(lado with { Y = c.Y - 1 });
            if (tem(lado with { Y = c.Y + 1 }) && (sobe < 0 || Oposto(c, i) && !Oposto(c, sobe))) sobe = i;
        }
        if (sobe >= 0) return (FormaDoTrilho.Subida, sobe);
        if (liga[0] && liga[2]) return (FormaDoTrilho.Reto, 0);
        if (liga[1] && liga[3]) return (FormaDoTrilho.Reto, 1);
        for (var i = 0; i < 4; i++)
            if (liga[i] && liga[(i + 1) % 4]) return (FormaDoTrilho.Curva, i);
        return (FormaDoTrilho.Reto, liga[1] || liga[3] ? 1 : 0);

        bool Oposto(Celula de, int lado)
        {
            var (x, z) = LadosDoTrilho[(lado + 2) % 4];
            var atras = de with { X = de.X + x, Z = de.Z + z };
            return tem(atras) || tem(atras with { Y = de.Y - 1 });
        }
    }
}
