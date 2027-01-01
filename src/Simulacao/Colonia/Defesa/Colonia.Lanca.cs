using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>
/// A luta de quem usa lança. A dois blocos o golpe é crítico e vem em dupla: um quando o inimigo entra ali, outro quando sai.
/// Depois da dupla ele descansa, senão um inimigo parado a dois blocos levaria crítico sem parar. Encostado, a lança é fraca.
/// </summary>
public sealed partial class Colonia
{
    // Em segundos. A dupla cabe no tempo que o inimigo comum leva para atravessar um bloco: 0,5.
    private const float MenorPausaDaDupla = 0.39f, DescansoDaLanca = 1.8f;
    private const float MovimentoRapido = 0.45f;
    // A quantos blocos do alcance ele para e espera quem vem na direção dele.
    private const float EsperaEmGuarda = 2f;
    // Quem chega andando ainda precisa baixar a lança.
    private const float TempoDeBaixar = 0.25f;
    private const int PassosAFrente = 10;
    // Parte do movimento em que a ponta acerta, e a em que a lança está toda recuada, à espera.
    private const float PontaAcerta = 0.5f, LancaRecuada = 0.25f;

    /// <summary>Devolve false quando ainda é preciso andar até o inimigo.</summary>
    private bool LutarDeLanca(Gelmo gelmo, Oco oco, int alcance)
    {
        var ritmo = Ritmo(gelmo);
        gelmo.Golpe = Math.Min(gelmo.Golpe + DuracaoDoTick * ritmo, DescansoDaLanca);
        var distancia = Longe(gelmo.Celula, oco.Posicao);
        var chegando = (Longe(gelmo.Celula, oco.PosicaoAnterior) - distancia) / DuracaoDoTick;
        var (perto, limite) = (oco.Tipo.Corpo + 0.5f, oco.Tipo.Corpo + alcance - 0.5f);
        var carga = gelmo.Estocadas == 2 ? DescansoDaLanca : IntervaloDoGolpe;

        if (!AoAlcance(gelmo.Celula, oco, alcance))
        {
            if (chegando < 0.5f || distancia > limite + EsperaEmGuarda || !VemAteAqui(oco, gelmo.Celula, limite) || !AoAlcance(gelmo.Celula, oco, alcance + (int)EsperaEmGuarda))
            {
                gelmo.Movimento = -1f;
                return false;
            }
            EmGuarda(gelmo, carga);
            Mover(gelmo, Math.Max((distancia - limite) / chegando, (carga - gelmo.Golpe) / ritmo));
            return true;
        }

        EmGuarda(gelmo, carga);
        // Encostado é quando ele já consegue bater de volta.
        var critico = distancia > perto && !AoAlcance(gelmo.Celula, oco);
        float falta;
        if (!critico) falta = (IntervaloDoGolpe - gelmo.Golpe) / ritmo;
        else if (gelmo.Estocadas == 1)
        {
            // O segundo golpe espera o inimigo estar saindo, para um lado ou para o outro. Se ele não sai, vem no ritmo comum.
            var saida = chegando > 0.01f ? (distancia - perto - 0.1f) / chegando : chegando < -0.01f ? (limite - 0.1f - distancia) / -chegando : float.MaxValue;
            // O corpo largo, na diagonal, já encosta ao fim do passo.
            if (chegando > 0.01f && oco.Passo < oco.Rota.Count && oco.Rota[oco.Passo] is var proxima && Math.Max(Math.Abs(proxima.X - gelmo.Celula.X), Math.Abs(proxima.Z - gelmo.Celula.Z)) <= oco.Tipo.Corpo)
                saida = Math.Min(saida, (proxima.Centro - oco.Posicao).Length() / oco.Tipo.Velocidade - DuracaoDoTick);
            falta = Math.Max((MenorPausaDaDupla - gelmo.Golpe) / ritmo, Math.Min((IntervaloDoGolpe - gelmo.Golpe) / ritmo, saida));
        }
        else falta = (carga - gelmo.Golpe) / ritmo;

        if (falta > DuracaoDoTick / 2f)
        {
            Mover(gelmo, falta);
            return true;
        }
        gelmo.Golpe = 0f;
        gelmo.Movimento = PontaAcerta;
        // Quem já chegou perto encerra a dupla.
        gelmo.Estocadas = critico && gelmo.Estocadas != 1 ? 1 : gelmo.Estocadas == 0 ? 0 : 2;
        Ferir(oco, GolpeDe(gelmo) * ForcaDe(gelmo) * (critico ? CriticoDe(gelmo) : 1f));
        return true;
    }

    /// <summary>O primeiro ponto do caminho dele em que o Gelmo chega antes, com a lança ao alcance. Se ele não anda, onde ele está.</summary>
    private Celula OndeVaiPassar(Gelmo gelmo, Oco oco, int alcance)
    {
        if (oco.Posicao == oco.PosicaoAnterior || oco.Passo >= oco.Rota.Count) return oco.Celula;
        var velocidade = (gelmo.Item is null ? VelocidadeCorrendo : VelocidadeComCarga) * Math.Max(0.1f, (1f - LentidaoDe(gelmo)) * (1f - (gelmo.Esporos?.Lentidao ?? 0f))) * Ritmo(gelmo);
        var ultimo = Math.Min(oco.Rota.Count, oco.Passo + PassosAFrente) - 1;
        for (var i = oco.Passo; i < ultimo; i++)
        {
            var dele = (i - oco.Passo + 1) / oco.Tipo.Velocidade;
            // Ele anda em oito direções, e achar o caminho leva um instante.
            int dx = Math.Abs(oco.Rota[i].X - gelmo.Celula.X), dz = Math.Abs(oco.Rota[i].Z - gelmo.Celula.Z);
            var andar = Math.Max(dx, dz) + 0.42f * Math.Min(dx, dz) - oco.Tipo.Corpo - alcance + 1f;
            if (andar / velocidade + 0.2f <= dele) return oco.Rota[i];
        }
        return oco.Rota[ultimo];
    }

    private static bool VemAteAqui(Oco oco, Celula c, float limite)
    {
        for (var i = oco.Passo; i < Math.Min(oco.Rota.Count, oco.Passo + PassosAFrente); i++)
            if (Longe(c, oco.Rota[i].Centro) <= limite) return true;
        return false;
    }

    private static bool AindaVaiPassar(Oco oco, Celula c)
    {
        for (var i = oco.Passo; i < Math.Min(oco.Rota.Count, oco.Passo + PassosAFrente); i++)
            if (oco.Rota[i] == c) return true;
        return false;
    }

    private void EmGuarda(Gelmo gelmo, float carga)
    {
        if (gelmo.Movimento < 0f) (gelmo.Movimento, gelmo.Golpe) = (0f, Math.Min(gelmo.Golpe, carga - TempoDeBaixar));
        if (gelmo.Caminho.Count > 0 || gelmo.Busca != EstadoBusca.Nenhuma) LimparCaminho(gelmo);
        gelmo.Trabalho = DuracaoDoTick;
    }

    /// <summary>Recua a lança depois de um golpe, espera recuada e avança a tempo de acertar no fim de Falta segundos.</summary>
    private static void Mover(Gelmo gelmo, float falta)
    {
        var duracao = gelmo.Estocadas == 1 ? MovimentoRapido : IntervaloDoGolpe;
        var volta = Math.Min(PontaAcerta + gelmo.Golpe / duracao, 1f + LancaRecuada);
        gelmo.Movimento = Math.Max(volta, 1f + PontaAcerta - falta / duracao) % 1f;
    }

    private static float Longe(Celula gelmo, System.Numerics.Vector3 onde)
    {
        var centro = gelmo.Centro;
        return MathF.Sqrt((centro.X - onde.X) * (centro.X - onde.X) + (centro.Z - onde.Z) * (centro.Z - onde.Z));
    }
}
