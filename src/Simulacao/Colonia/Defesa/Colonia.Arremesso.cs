using System.Numerics;

namespace Simulacao.Colonia;

// O inimigo grande: luta a dois blocos de distância e joga o Gelmo longe.
public sealed partial class Colonia
{
    private const float DuracaoDoVoo = 1f;
    private const float PausaDoArremesso = 0.75f;

    /// <summary>Um alcança o outro? O corpo largo bate de mais longe, mas nunca através de um muro ou de uma porta.</summary>
    /// <remarks>Alcance: o da arma do Gelmo, contado da beirada do corpo do inimigo. O golpe do Oco sempre vale 1.</remarks>
    private bool AoAlcance(Celula gelmo, Oco oco, int alcance = 1)
    {
        // A casa dele só muda no fim do passo. A lança olha onde o corpo está, para acertar assim que ele entra no bloco.
        var o = alcance > 1 ? new Celula((int)MathF.Floor(oco.Posicao.X), oco.Celula.Y, (int)MathF.Floor(oco.Posicao.Z)) : oco.Celula;
        if (Junto(gelmo, o)) return true;
        int dx = gelmo.X - o.X, dz = gelmo.Z - o.Z, dy = gelmo.Y - o.Y;
        var longe = Math.Max(Math.Abs(dx), Math.Abs(dz));
        if (longe > oco.Tipo.Corpo + alcance - 1 || Math.Abs(dy) > 1) return false;
        if (alcance > 1)
        {
            // Na diagonal a casa está perto e o corpo não: a ponta da lança pararia no ar.
            if (Longe(gelmo, oco.Posicao) > oco.Tipo.Corpo + alcance - 0.5f) return false;
        }
        for (var i = 1; i < longe; i++)
        {
            var meio = new Celula(o.X + dx * i / longe, Math.Max(o.Y, gelmo.Y), o.Z + dz * i / longe);
            if (_navegacao.Cheio(meio.X, meio.Y, meio.Z) || _navegacao.Cheio(meio.X, meio.Y + 1, meio.Z) || _postos.Exists(p => p is { Pronto: true, Tipo.Porta: not null } && p.NoVao(meio))) return false;
        }
        return true;
    }

    private void Arremessar(Oco oco, Gelmo gelmo, Conteudo.Arremesso arremesso)
    {
        (oco.Pausa, oco.UltimoGolpe) = (PausaDoArremesso, gelmo.Posicao);
        LimparCaminho(gelmo);
        (gelmo.Trabalho, gelmo.Golpe) = (0f, 0f);
        (gelmo.Levantada, gelmo.Sentado) = (0f, false);
        gelmo.Voo = (gelmo.Posicao, arremesso.Altura, 0f);
        gelmo.Celula = OndeCai(oco.Celula, gelmo.Celula, arremesso);
    }

    /// <summary>Segue a curva bloco a bloco: um muro no caminho o para, e um baixo ele passa por cima.</summary>
    private Celula OndeCai(Celula de, Celula gelmo, Conteudo.Arremesso arremesso)
    {
        var rumo = new Vector2(gelmo.X - de.X, gelmo.Z - de.Z);
        rumo = rumo == Vector2.Zero ? Vector2.UnitY : Vector2.Normalize(rumo);
        var cai = gelmo;
        for (var i = 1; i <= arremesso.Distancia; i++)
        {
            var parte = (float)i / arremesso.Distancia;
            var alto = gelmo.Y + (int)MathF.Round(4f * arremesso.Altura * parte * (1f - parte));
            int x = gelmo.X + (int)MathF.Round(rumo.X * i), z = gelmo.Z + (int)MathF.Round(rumo.Y * i);
            if (!Mundo.Contem(x, alto, z) || _navegacao.Cheio(x, alto, z) || _navegacao.Cheio(x, alto + 1, z)) break;
            var chao = new Celula(x, alto, z);
            while (chao.Y > 1 && !_navegacao.Cheio(x, chao.Y - 1, z) && !_navegacao.TemPonte(chao)) chao = chao with { Y = chao.Y - 1 };
            if (_navegacao.PodeFicar(chao) && !_navegacao.FundoDemais(chao)) cai = chao;
        }
        return cai;
    }

    /// <summary>Devolve true enquanto ele estiver no ar. Ao cair, fica tonto como em qualquer tombo.</summary>
    private bool Voar(Gelmo gelmo)
    {
        if (gelmo.Voo is not { } voo) return false;
        var t = Math.Min(1f, (voo.Tempo + DuracaoDoTick) / DuracaoDoVoo);
        var reta = Vector3.Lerp(voo.De, gelmo.Celula.Centro, t);
        gelmo.Posicao = reta with { Y = reta.Y + 4f * voo.Altura * t * (1f - t) };
        gelmo.Voo = voo with { Tempo = voo.Tempo + DuracaoDoTick };
        if (t < 1f) return true;
        (gelmo.Voo, gelmo.Posicao) = (null, gelmo.Celula.Centro);
        if (!gelmo.Desmaiado) Atordoar(gelmo);
        return true;
    }
}
