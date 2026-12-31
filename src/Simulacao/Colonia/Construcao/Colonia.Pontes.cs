using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>Ponte de corda entre dois pontos firmes. As células são o caminho de quem atravessa, sem as pontas.</summary>
public sealed class Ponte
{
    public required int Id { get; init; }
    public required Celula A { get; init; }
    public required Celula B { get; init; }
    public required IReadOnlyList<Celula> Celulas { get; init; }
    public required int Cordas { get; init; }
}

public enum ProblemaDePonte { Nenhum, PontaSemChao, CurtaDemais, LongaDemais, IngremeDemais, Obstruida, LugarOcupado }

// Pontes: planejar, montar, usar e desfazer.
public sealed partial class Colonia
{
    public const string Corda = "base:corda";
    public const int ComprimentoMaximoDaPonte = 32;
    private const int BlocosPorCorda = 4;
    private const float MontagemPorBloco = 0.6f;
    private const int AlturaDeUmaArvore = 7;

    private readonly List<Ponte> _pontes = [];

    public IReadOnlyList<Ponte> Pontes => _pontes;

    public static float Comprimento(Celula a, Celula b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    public static int CordasPara(Celula a, Celula b) => Math.Max(1, (int)MathF.Ceiling(Comprimento(a, b) / BlocosPorCorda));

    /// <summary>Diz se dá para ligar os dois pontos.</summary>
    public ProblemaDePonte ConferirPonte(Celula a, Celula b)
    {
        foreach (var ponta in (ReadOnlySpan<Celula>)[a, b])
            if (_lugares.ContainsKey(ponta) || _obras.ContainsKey(ponta)) return ProblemaDePonte.LugarOcupado;
        return Tracar(a, b, []);
    }

    /// <summary>Marca a obra de uma ponte. Devolve null se não der; <see cref="ConferirPonte"/> diz o motivo.</summary>
    public Posto? PedirPonte(Celula a, Celula b)
    {
        if (ConferirPonte(a, b) != ProblemaDePonte.Nenhum) return null;
        // O material vai para a ponta que a colônia alcança, não importa de qual lado o jogador começou.
        if (_gelmos.Count > 0 && PrimeiraAlcancada(_gelmos[0].Celula, a, b) == b) (a, b) = (b, a);

        var celulas = new List<Celula>();
        Tracar(a, b, celulas);
        var ponte = new Ponte { Id = _proximoId++, A = a, B = b, Celulas = celulas, Cordas = CordasPara(a, b) };
        var tipo = new TipoPosto("base:ponte", "ponte", [[Corda]], new Receita([], null, 0f, ""),
            new Dictionary<string, int> { [Corda] = ponte.Cordas }, Comprimento(a, b) * MontagemPorBloco);
        return PorNoSetor(Colocar(new Posto(_proximoId++, tipo, a) { Ponte = ponte }));
    }

    /// <summary>Desfaz a ponte e devolve as cordas numa das pontas.</summary>
    public void RemoverPonte(Ponte ponte)
    {
        if (!_pontes.Remove(ponte)) return;
        // Duas pontes podem se cruzar: a célula em comum continua valendo.
        foreach (var c in ponte.Celulas)
            if (!_pontes.Exists(p => p.Celulas.Contains(c))) _navegacao.TirarPonte(c);
        CriarItem(Corda, _navegacao.PodeFicar(ponte.A) ? ponte.A : ponte.B, ponte.Cordas);
    }

    private void AbrirPonte(Ponte ponte)
    {
        _pontes.Add(ponte);
        foreach (var c in ponte.Celulas) _navegacao.PorPonte(c);
        foreach (var c in ponte.Celulas) _buscador.AoMudarBloco(c.X, c.Y, c.Z);
        TestarDeNovo(m => m is Motivo.SemCaminho or Motivo.SemEspaco or Motivo.DestinoInvalido);
    }

    /// <summary>A ponte cai se perder o chão de uma ponta ou se um bloco ocupar o caminho dela.</summary>
    private void ConferirPontes(int x, int y, int z)
    {
        for (var i = _pontes.Count - 1; i >= 0; i--)
        {
            var ponte = _pontes[i];
            var semPonta = !_navegacao.Cheio(x, y, z) && (Sobre(ponte.A) || Sobre(ponte.B));
            var cortada = _navegacao.Cheio(x, y, z) && ponte.Celulas.Any(c => c.X == x && c.Z == z && (c.Y == y || c.Y + 1 == y));
            if (semPonta || cortada) RemoverPonte(ponte);
        }

        bool Sobre(Celula c) => c.X == x && c.Z == z && c.Y - 1 == y;
    }

    /// <summary>
    /// Percorre a linha de A a B passando sempre por lados, nunca por quinas, para que cada passo
    /// da ponte seja um passo normal de quem anda.
    /// </summary>
    private ProblemaDePonte Tracar(Celula a, Celula b, List<Celula> celulas)
    {
        foreach (var ponta in (ReadOnlySpan<Celula>)[a, b])
            if (!_navegacao.PodeFicar(ponta) || !_navegacao.Cheio(ponta.X, ponta.Y - 1, ponta.Z)) return ProblemaDePonte.PontaSemChao;

        int dx = b.X - a.X, dz = b.Z - a.Z, passosX = Math.Abs(dx), passosZ = Math.Abs(dz);
        var comprimento = Comprimento(a, b);
        if (comprimento < 2f) return ProblemaDePonte.CurtaDemais;
        if (comprimento > ComprimentoMaximoDaPonte) return ProblemaDePonte.LongaDemais;
        if (Math.Abs(b.Y - a.Y) > comprimento / 3f) return ProblemaDePonte.IngremeDemais;

        var anterior = a;
        for (int ix = 0, iz = 0; ix + iz < passosX + passosZ - 1;)
        {
            if ((1 + 2 * ix) * passosZ < (1 + 2 * iz) * passosX) ix++;
            else iz++;
            int x = a.X + ix * Math.Sign(dx), z = a.Z + iz * Math.Sign(dz);
            var parte = ((x - a.X) * dx + (z - a.Z) * dz) / (comprimento * comprimento);
            var c = new Celula(x, (int)MathF.Round(a.Y + (b.Y - a.Y) * parte), z);
            // Raspou num degrau do terreno: passa por cima dele.
            if (_navegacao.Cheio(c.X, c.Y, c.Z)) c = c with { Y = c.Y + 1 };
            if (Math.Abs(c.Y - anterior.Y) > 1 || !_navegacao.LivreParaPonte(c, AlturaDeUmaArvore) || _lugares.ContainsKey(c)) return ProblemaDePonte.Obstruida;
            celulas.Add(c);
            anterior = c;
        }
        return Math.Abs(anterior.Y - b.Y) > 1 ? ProblemaDePonte.Obstruida : ProblemaDePonte.Nenhum;
    }

    /// <summary>Qual das células se alcança primeiro. Percorre o mapa uma vez, só quando o jogador marca a ponte.</summary>
    private Celula? PrimeiraAlcancada(Celula origem, Celula a, Celula b)
    {
        var vistas = new HashSet<Celula> { origem };
        var fila = new Queue<Celula>([origem]);
        Span<(Celula Celula, float Custo)> vizinhos = stackalloc (Celula, float)[Navegacao.MaximoDeVizinhos];
        while (fila.TryDequeue(out var c))
        {
            if (c == a || c == b) return c;
            foreach (var (v, _) in vizinhos[.._navegacao.Vizinhos(c, vizinhos)])
                if (vistas.Add(v)) fila.Enqueue(v);
        }
        return null;
    }
}
