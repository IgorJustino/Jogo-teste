using System.Numerics;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>Bloco atingido por um raio: a posição, a face (normal) e a distância.</summary>
public readonly record struct Impacto(int X, int Y, int Z, int NormalX, int NormalY, int NormalZ, float Distancia);

public static class Raio
{
    /// <summary>Percorre a grade célula a célula até o primeiro bloco. Serve para saber onde o jogador clicou.</summary>
    /// <remarks>De <paramref name="teto"/> para cima, os blocos são atravessados: é a visão por camadas. <paramref name="tambem"/> faz o raio parar em células vazias, como as das obras marcadas.</remarks>
    public static Impacto? Lancar(Mundo mundo, Vector3 origem, Vector3 direcao, float alcance, int teto = int.MaxValue, Func<Celula, bool>? tambem = null)
    {
        direcao = Vector3.Normalize(direcao);
        Span<int> celula = [(int)MathF.Floor(origem.X), (int)MathF.Floor(origem.Y), (int)MathF.Floor(origem.Z)];
        Span<int> passo = stackalloc int[3];
        Span<float> proximo = stackalloc float[3];
        Span<float> intervalo = stackalloc float[3];
        for (var i = 0; i < 3; i++)
        {
            passo[i] = Math.Sign(direcao[i]);
            intervalo[i] = passo[i] == 0 ? float.PositiveInfinity : MathF.Abs(1f / direcao[i]);
            var ateABorda = passo[i] > 0 ? celula[i] + 1 - origem[i] : origem[i] - celula[i];
            proximo[i] = passo[i] == 0 ? float.PositiveInfinity : ateABorda * intervalo[i];
        }

        while (true)
        {
            var eixo = proximo[0] < proximo[1] ? (proximo[0] < proximo[2] ? 0 : 2) : (proximo[1] < proximo[2] ? 1 : 2);
            var distancia = proximo[eixo];
            if (distancia > alcance) return null;

            celula[eixo] += passo[eixo];
            proximo[eixo] += intervalo[eixo];
            if (celula[1] >= teto || mundo.Obter(celula[0], celula[1], celula[2]) == CatalogoBlocos.Ar && tambem?.Invoke(new Celula(celula[0], celula[1], celula[2])) != true) continue;

            return new Impacto(celula[0], celula[1], celula[2],
                eixo == 0 ? -passo[0] : 0, eixo == 1 ? -passo[1] : 0, eixo == 2 ? -passo[2] : 0, distancia);
        }
    }
}
