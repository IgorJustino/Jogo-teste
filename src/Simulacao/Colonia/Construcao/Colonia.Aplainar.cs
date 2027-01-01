using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>O que aplainar uma área vai mexer: blocos a cavar, vãos a preencher e plantas e rochas a tirar da frente.</summary>
public sealed record PlanoDeAplainar(IReadOnlyList<Celula> Cortar, IReadOnlyList<Celula> Encher, IReadOnlyList<Celula> Limpar)
{
    public bool Vazio => Cortar.Count == 0 && Encher.Count == 0 && Limpar.Count == 0;
}

// Aplainar: a altura é a do ponto em que o arrasto começou. O que passa dela é cavado; o que falta, preenchido com pedra.
public sealed partial class Colonia
{
    // Quanto a área pode subir ou descer em relação à altura escolhida, para um arrasto não virar uma pedreira.
    private const int MaiorCorte = 12, MaiorAterro = 8;

    /// <summary>
    /// <paramref name="a"/> dá a altura: o chão pronto fica com o topo logo abaixo dela. Construções de pé ficam como estão.
    /// </summary>
    public PlanoDeAplainar PlanejarAplainar(Celula a, Celula b)
    {
        var (cortar, encher, limpar) = (new List<Celula>(), new List<Celula>(), new List<Celula>());
        var altura = a.Y;
        for (var z = Math.Min(a.Z, b.Z); z <= Math.Max(a.Z, b.Z); z++)
        for (var x = Math.Min(a.X, b.X); x <= Math.Max(a.X, b.X); x++)
        {
            if (!Mundo.Contem(x, 0, z)) continue;
            var chao = Mundo.AlturaDoChao(x, z);
            if (chao - altura > MaiorCorte || altura - chao > MaiorAterro) continue;
            var planta = new Celula(x, chao, z);
            // O capim só sai de onde o chão muda; árvore e rocha saem de toda a área.
            if (_plantas.ContainsKey(planta) && (chao != altura || TocoEm(planta) || _navegacao.TemObstaculo(planta))) limpar.Add(planta);
            for (var y = chao - 1; y >= Math.Max(altura, 1); y--)
            {
                var c = new Celula(x, y, z);
                if (!_navegacao.Cheio(x, y, z)) continue;
                if (Construido(c) || OcupadoPorPosto(o => o == c)) break;
                cortar.Add(c);
            }
            for (var y = chao; y < altura; y++)
            {
                var c = new Celula(x, y, z);
                if (!OcupadoPorPosto(o => o == c) && ConstruirEm(c) is null) encher.Add(c);
            }
        }
        return new PlanoDeAplainar(cortar, encher, limpar);
    }

    /// <summary>Marca o plano. Devolve quantos blocos vão sair e quantos vão entrar.</summary>
    public (int Cavados, int Postos) PedirAplainar(PlanoDeAplainar plano)
    {
        foreach (var c in plano.Limpar) PedirColeta(c);
        var (cavados, postos) = (0, 0);
        foreach (var c in plano.Cortar)
            if (PedirCavar(c) is not null) cavados++;
        // De baixo para cima: cada pedra se apoia na anterior.
        foreach (var c in plano.Encher.OrderBy(c => c.Y))
            if (PedirConstruir(c) is not null) postos++;
        return (cavados, postos);
    }
}
