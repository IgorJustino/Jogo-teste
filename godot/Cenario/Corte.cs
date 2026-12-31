using System;

namespace Jogo;

/// <summary>
/// Visão por camadas: o mapa aparece cortado na altura escolhida, e o que está acima some só da tela. Túneis, cavernas e
/// o interior das casas ficam abertos por cima. É só visual: a simulação não sabe do corte.
/// </summary>
public static class Corte
{
    private const int Tudo = int.MaxValue;

    /// <summary>Os blocos desta altura para cima não aparecem.</summary>
    public static int Altura { get; private set; } = Tudo;
    public static bool Ligado => Altura != Tudo;

    /// <summary>Cada mudança muda o número: quem desenha compara com o último que viu.</summary>
    public static int Versao { get; private set; }

    /// <summary>De onde o corte partiu: subir além daí volta a mostrar tudo.</summary>
    private static int _topo;

    /// <summary>O que está em pé nesta altura fica escondido? O chão bem na altura do corte continua à vista.</summary>
    public static bool Esconde(float y) => y > Altura + 0.01f;

    /// <summary>Desce ou sobe uma camada. A primeira descida tira a camada do bloco apontado.</summary>
    public static void Mudar(int passo, int apontado)
    {
        if (!Ligado)
        {
            if (passo > 0) return;
            _topo = apontado;
            Por(apontado);
        }
        else if (Altura + passo > _topo) MostrarTudo();
        else Por(Altura + passo);
    }

    public static void MostrarTudo() => Por(Tudo);

    private static void Por(int altura)
    {
        altura = Math.Max(altura, 1);
        if (altura == Altura) return;
        Altura = altura;
        Versao++;
    }
}
