namespace Simulacao.Terreno;

/// <summary>Ruído de valor: números aleatórios em pontos espaçados, suavizados entre si. Resultado de 0 a 1.</summary>
internal static class Ruido
{
    public static float Em(float x, float z, int semente)
    {
        var x0 = (int)MathF.Floor(x);
        var z0 = (int)MathF.Floor(z);
        var fx = Suavizar(x - x0);
        var fz = Suavizar(z - z0);
        var perto = float.Lerp(Ponto(x0, z0, semente), Ponto(x0 + 1, z0, semente), fx);
        var longe = float.Lerp(Ponto(x0, z0 + 1, semente), Ponto(x0 + 1, z0 + 1, semente), fx);
        return float.Lerp(perto, longe, fz);
    }

    /// <summary>Transição suave de 0 a 1, com a entrada limitada a esse intervalo.</summary>
    public static float Suavizar(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static float Ponto(int x, int z, int semente)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + z * 668265263 + semente * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }
}
