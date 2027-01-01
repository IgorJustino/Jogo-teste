using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>
/// A escada de madeira. Na regra do jogo o Gelmo entra e sai dela em diagonal; aqui a saída pelo alto vira subir e depois
/// passar para cima, e a descida, o contrário. Também diz em que muro cada escada está encostada.
/// </summary>
public sealed class Escalada
{
    // Do meio da célula até a escada encostada no muro.
    public const float Encosto = 0.42f;

    private static readonly (int X, int Z)[] Lados = [(0, 1), (0, -1), (1, 0), (-1, 0)];

    private (Celula De, Celula Para)? _trecho;

    /// <summary>Velocidade vertical em blocos por segundo, negativa descendo; nulo se não está agarrado à escada.</summary>
    public float? Subida { get; private set; }
    /// <summary>Para que lado está o muro da escada em que ele está, ou nulo fora dela.</summary>
    public (int X, int Z)? Parede { get; private set; }

    /// <summary>O muro em que a escada desta célula se apoia: de preferência aquele em cujo alto se desce.</summary>
    public static (int X, int Z) Muro(Colonia colonia, Celula degrau)
    {
        var topo = degrau;
        while (colonia.Escadas.Contains(topo with { Y = topo.Y + 1 })) topo = topo with { Y = topo.Y + 1 };
        foreach (var (x, z) in Lados)
            if (Cheio(colonia, topo.X + x, topo.Y, topo.Z + z) && !Cheio(colonia, topo.X + x, topo.Y + 1, topo.Z + z)) return (x, z);
        for (var y = topo.Y; y >= 0 && colonia.Escadas.Contains(topo with { Y = y }); y--)
            foreach (var (x, z) in Lados)
                if (Cheio(colonia, topo.X + x, y, topo.Z + z)) return (x, z);
        return Lados[0];
    }

    private static bool Cheio(Colonia colonia, int x, int y, int z) => colonia.Mundo.Obter(x, y, z) != CatalogoBlocos.Ar;

    /// <summary>Pés: onde a regra do jogo o põe agora. Devolve onde desenhá-lo.</summary>
    public Vector3 Ajustar(Colonia colonia, Gelmo gelmo, Vector3 pes, float velocidade)
    {
        (Subida, Parede) = (null, null);
        if (gelmo.Caindo || gelmo.Voando || gelmo.Nadando || colonia.Escadas.Count == 0)
        {
            _trecho = null;
            return pes;
        }
        if (_trecho is null || Pulo.Avanco(_trecho.Value, pes) is not (>= 0f and < 0.995f)) _trecho = Procurar(colonia, gelmo, pes);
        if (_trecho is not { } trecho || Pulo.Avanco(trecho, pes) is not { } p)
        {
            // Parado no meio da escada, esperando caminho: continua agarrado.
            var c = gelmo.Celula;
            if (colonia.Escadas.Contains(c) && !Cheio(colonia, c.X, c.Y - 1, c.Z)) (Subida, Parede) = (0f, Muro(colonia, c));
            return pes;
        }

        var (de, para) = (VisualColonia.ParaGodot(trecho.De.Centro), VisualColonia.ParaGodot(trecho.Para.Centro));
        var sobe = para.Y > de.Y;
        Parede = Muro(colonia, sobe ? trecho.De : trecho.Para);
        var rapidez = sobe ? velocidade : -velocidade;
        if (trecho.De.X == trecho.Para.X && trecho.De.Z == trecho.Para.Z)
        {
            Subida = rapidez;
            return pes;
        }

        // Em diagonal: metade do trecho na vertical, junto da escada, e metade na horizontal, no alto.
        var (vertical, horizontal) = sobe ? (Mathf.Min(p * 2f, 1f), Mathf.Max(p * 2f - 1f, 0f)) : (Mathf.Max(p * 2f - 1f, 0f), Mathf.Min(p * 2f, 1f));
        if (sobe ? p < 0.5f : p >= 0.5f) Subida = rapidez * 1.4f;
        var lugar = de.Lerp(para, horizontal);
        lugar.Y = Mathf.Lerp(de.Y, para.Y, vertical);
        return lugar;
    }

    private static (Celula, Celula)? Procurar(Colonia colonia, Gelmo gelmo, Vector3 pes)
    {
        if (gelmo.Passo >= gelmo.Caminho.Count) return null;
        var (de, para) = (gelmo.Celula, gelmo.Caminho[gelmo.Passo]);
        if (de.Y == para.Y || !(colonia.Escadas.Contains(de) || colonia.Escadas.Contains(para))) return null;
        // Descendo, a escada é a de destino; subindo, a de partida.
        if (!colonia.Escadas.Contains(para.Y > de.Y ? de : para)) return null;
        return Pulo.Avanco((de, para), pes) is > 0f and < 0.995f ? (de, para) : null;
    }
}
