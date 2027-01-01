using System.Linq;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>
/// O degrau de um bloco vira um pulo. Na regra do jogo o Gelmo anda em linha reta do meio de uma célula ao meio da outra; aqui
/// esse mesmo trecho é redesenhado: agacha, sai do chão, passa por cima da quina e pousa. As animações pular_cima e pular_baixo
/// têm as mesmas partes (SAIU e POUSOU, em ferramentas/gelmo.py).
/// </summary>
public sealed class Pulo
{
    private const float Saiu = 0.2f, Pousou = 0.76f;
    // Quanto ele passa acima do ponto mais alto do pulo, em blocos.
    private const float Folga = 0.2f;

    private (Celula De, Celula Para)? _trecho;

    /// <summary>De 0 a 1 durante um pulo, ou nulo.</summary>
    public float? Parte { get; private set; }
    public bool ParaCima { get; private set; }

    /// <summary>Pés: onde a regra do jogo o põe agora. Devolve onde desenhá-lo.</summary>
    public Vector3 Ajustar(Colonia colonia, Gelmo gelmo, Vector3 pes)
    {
        if (_trecho is null || Avanco(_trecho.Value, pes) is not (>= 0f and < 0.995f)) _trecho = Procurar(colonia, gelmo, pes);
        Parte = _trecho is { } t ? Avanco(t, pes) : null;
        if (_trecho is not { } trecho || Parte is not { } p) return pes;

        var (de, para) = (VisualColonia.ParaGodot(trecho.De.Centro), VisualColonia.ParaGodot(trecho.Para.Centro));
        ParaCima = para.Y > de.Y;
        var noAr = Mathf.Clamp((p - Saiu) / (Pousou - Saiu), 0f, 1f);
        // Para cima, primeiro sobe e depois avança; para baixo, o contrário: assim não atravessa a quina.
        var frente = ParaCima ? Mathf.Pow(noAr, 1.5f) : Mathf.Pow(noAr, 0.75f);
        var lugar = de.Lerp(para, frente);
        lugar.Y = de.Y + Altura(noAr, ParaCima ? 1f : -1f);
        return lugar;
    }

    /// <summary>Parábola que sai de 0, passa pela folga acima do ponto mais alto e termina em sobe.</summary>
    private static float Altura(float t, float sobe)
    {
        var topo = Mathf.Max(sobe, 0f) + Folga;
        // Subir até o topo e descer dele levam tempos na razão das raízes das alturas.
        var ida = Mathf.Sqrt(topo) / (Mathf.Sqrt(topo) + Mathf.Sqrt(topo - sobe));
        return topo - topo * (t / ida - 1f) * (t / ida - 1f);
    }

    private static (Celula, Celula)? Procurar(Colonia colonia, Gelmo gelmo, Vector3 pes)
    {
        if (gelmo.Caindo || gelmo.Voando || gelmo.Nadando || gelmo.Passo >= gelmo.Caminho.Count) return null;
        var (de, para) = (gelmo.Celula, gelmo.Caminho[gelmo.Passo]);
        if (Mathf.Abs(para.Y - de.Y) != 1 || (para.X == de.X && para.Z == de.Z)) return null;
        // Escada, rampa e trilho se sobem sem pular.
        if (colonia.Escadas.Contains(de) || colonia.Escadas.Contains(para)) return null;
        if (colonia.Trilhos.ContainsKey(de) && colonia.Trilhos.ContainsKey(para)) return null;
        if (colonia.Mundo.SubidaSob(de) is not null || colonia.Mundo.SubidaSob(para) is not null) return null;
        return Avanco((de, para), pes) is > 0f and < 0.995f ? (de, para) : null;
    }

    /// <summary>Quanto do trecho já foi andado, ou nulo se ele não está nesse trecho.</summary>
    internal static float? Avanco((Celula De, Celula Para) trecho, Vector3 pes)
    {
        var de = VisualColonia.ParaGodot(trecho.De.Centro);
        var linha = VisualColonia.ParaGodot(trecho.Para.Centro) - de;
        var parte = (pes - de).Dot(linha) / linha.LengthSquared();
        return (pes - de - linha * parte).LengthSquared() > 0.02f || parte is < -0.02f or > 1.02f ? null : Mathf.Clamp(parte, 0f, 1f);
    }
}
