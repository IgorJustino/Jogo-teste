using System.Numerics;
using Simulacao.Conteudo;

namespace Simulacao.Colonia;

/// <summary>Uma pedra no ar. Vai para onde o Gelmo estava, e não para o Gelmo: quem anda escapa, e o que estiver no caminho a segura.</summary>
public sealed class PedraNoAr
{
    public required Vector3 De { get; init; }
    public required Vector3 Para { get; init; }
    public required float Dano { get; init; }
    /// <summary>Segundos de voo, da mão ao chão.</summary>
    public required float Voo { get; init; }
    public float Tempo { get; internal set; }
    /// <summary>O id de quem atirou: diz se ela é de pedra ou de madeira.</summary>
    public required int DeQuem { get; init; }
    /// <summary>O tipo de quem atirou, que dá a forma do que voa.</summary>
    public string DeTipo { get; init; } = "base:fundeiro";
    /// <summary>O inimigo enrolado que é esta pedra, ou null se é só pedra.</summary>
    public string? Cria { get; init; }
    public float Obra { get; init; }
    internal bool DaOnda { get; init; }
    internal Celula Saida { get; init; }

    /// <summary>Onde ela está daqui a <paramref name="depois"/> segundos.</summary>
    public Vector3 Em(float depois)
    {
        var t = Math.Clamp((Tempo + depois) / Voo, 0f, 1f);
        return Vector3.Lerp(De, Para, t) + new Vector3(0f, 4f * (0.3f + 0.08f * (Para - De).Length()) * t * (1f - t), 0f);
    }
}

// Quem atira pedras: para onde vê um Gelmo ou uma sentinela, arremessa em arco e só briga de perto se alguém encostar.
public sealed partial class Colonia
{
    private const float VelocidadeDaPedra = 9f;
    private const float RaioDaPedra = 0.7f;

    private readonly List<PedraNoAr> _pedras = [];
    public IReadOnlyList<PedraNoAr> Pedras => _pedras;

    /// <summary>Devolve true enquanto ele estiver parado para atirar.</summary>
    private bool Apedrejar(Oco oco, bool colado)
    {
        if (oco.Tipo.Pedrada is not { } pedrada) return false;
        if (oco.Tiro is { } tempo)
        {
            // Mira até soltar; se o alvo sumir, vale o último lugar em que o viu.
            if (tempo < pedrada.Solta && oco.AlvoDaPedra is { } alvo && ServeDeAlvo(oco, pedrada, alvo)) oco.Mira = alvo.Posicao;
            var agora = tempo + DuracaoDoTick;
            if (tempo < pedrada.Solta && agora >= pedrada.Solta) Lancar(oco, pedrada);
            var acabou = agora >= pedrada.Duracao || colado && agora >= pedrada.Solta;
            (oco.Tiro, oco.Perdido) = (acabou ? null : agora, 0f);
            return true;
        }
        oco.Mira = null;
        if (colado || oco.ComCoracao || oco.Escoltando) return false;
        // Quem cria segue andando ou batendo até ter outra para jogar.
        if (pedrada.Cria is not null && (Agora < oco.ProximaPedrada || CriasDe(oco) >= pedrada.Vivas)) return false;
        if (oco.AlvoDaPedra is not { } gelmo || !ServeDeAlvo(oco, pedrada, gelmo)) gelmo = AcharAlvoDaPedra(oco, pedrada)!;
        oco.AlvoDaPedra = gelmo;
        if ((gelmo?.Posicao ?? SentinelaParaApedrejar(oco, pedrada)?.Canto.Centro ?? (pedrada.Cria is null ? null : BarreiraParaApedrejar(oco, pedrada))) is not { } onde) return false;
        (oco.Mira, oco.Perdido) = (onde, 0f);
        if (Agora >= oco.ProximaPedrada) (oco.Tiro, oco.ProximaPedrada) = (0f, Agora + pedrada.Intervalo);
        return true;
    }

    private Gelmo? AcharAlvoDaPedra(Oco oco, Pedrada pedrada)
    {
        Gelmo? melhor = null;
        var menor = float.MaxValue;
        foreach (var gelmo in _gelmos)
            if (NoPlano(gelmo.Posicao, oco.Posicao) is var distancia && distancia < menor && ServeDeAlvo(oco, pedrada, gelmo)) (melhor, menor) = (gelmo, distancia);
        return melhor;
    }

    private Posto? SentinelaParaApedrejar(Oco oco, Pedrada pedrada)
    {
        // Encostado nela, bate com a mão.
        if (oco.PostoVisado is not { Tipo.Sentinela: not null } posto || Junto(posto.Canto, oco.Celula)) return null;
        var onde = posto.Canto.Centro;
        return NoPlano(onde, oco.Posicao) <= pedrada.Alcance && LinhaLivre(MaoDe(oco, onde), onde + new Vector3(0f, 1f, 0f)) ? posto : null;
    }

    private bool ServeDeAlvo(Oco oco, Pedrada pedrada, Gelmo gelmo) =>
        ServeDePresa(gelmo) && !gelmo.Voando && NoPlano(gelmo.Posicao, oco.Posicao) <= pedrada.Alcance && LinhaLivre(MaoDe(oco, gelmo.Posicao), gelmo.Posicao + new Vector3(0f, 1f, 0f));

    /// <summary>De onde a pedra sai: acima da cabeça, um pouco à frente e à direita. Debaixo de um teto baixo, sai do peito.</summary>
    private Vector3 MaoDe(Oco oco, Vector3 alvo)
    {
        var rumo = new Vector2(alvo.X - oco.Posicao.X, alvo.Z - oco.Posicao.Z);
        rumo = rumo.LengthSquared() < 1e-4f ? Vector2.UnitY : Vector2.Normalize(rumo);
        var mao = oco.Posicao + new Vector3(rumo.X * 0.7f - rumo.Y * 0.4f, 2.4f, rumo.Y * 0.7f + rumo.X * 0.4f);
        mao = Vector3.Clamp(mao, Vector3.Zero, new Vector3(Mundo.Largura - 0.01f, Mundo.Altura - 0.01f, Mundo.Profundidade - 0.01f));
        return _navegacao.Cheio((int)MathF.Floor(mao.X), (int)MathF.Floor(mao.Y), (int)MathF.Floor(mao.Z)) ? PeitoDe(oco) : mao;
    }

    private void Lancar(Oco oco, Pedrada pedrada)
    {
        var onde = oco.Mira!.Value;
        var de = MaoDe(oco, onde);
        // Mira nos pés: no caminho ela passa pelo corpo, e quem saiu dali vê a pedra bater no chão.
        var para = onde + new Vector3(0f, 0.2f, 0f);
        _pedras.Add(new PedraNoAr { De = de, Para = para, Dano = pedrada.Dano, Voo = Math.Max(0.4f, (para - de).Length() / VelocidadeDaPedra), DeQuem = oco.Id,
            DeTipo = oco.Tipo.Id, Cria = pedrada.Cria, Obra = pedrada.Obra, DaOnda = oco.DaOnda, Saida = oco.Saida });
        Atirou?.Invoke(de);
    }

    private void VoarPedras()
    {
        for (var i = _pedras.Count - 1; i >= 0; i--)
        {
            var pedra = _pedras[i];
            var antes = pedra.Em(0f);
            pedra.Tempo += DuracaoDoTick;
            var agora = pedra.Em(0f);
            var bateu = !LinhaLivre(antes, agora);
            var acertado = bateu ? null : QuemAPedraAcerta(agora);
            if (!bateu && acertado is null && pedra.Tempo < pedra.Voo) continue;
            _pedras.RemoveAt(i);
            AvisarGolpeDeInimigo(bateu ? antes : agora);
            if (acertado is not null) Ferir(acertado, pedra.Dano);
            else if (!bateu && SentinelaEm(agora) is { } posto) Danificar(new Barreira(posto.Canto, posto, ResistenciaDePosto - posto.Dano), pedra.Dano);
            else if (bateu && pedra.Obra > 0f && BarreiraEm(new Celula((int)MathF.Floor(agora.X), (int)MathF.Floor(agora.Y), (int)MathF.Floor(agora.Z))) is { } barreira) Danificar(barreira, pedra.Obra);
            if (pedra.Cria is not null) AbrirCria(pedra, bateu ? antes : agora);
        }
    }

    private Gelmo? QuemAPedraAcerta(Vector3 onde)
    {
        foreach (var gelmo in _gelmos)
            if (!gelmo.Desmaiado && NoPlano(gelmo.Posicao, onde) <= RaioDaPedra && onde.Y >= gelmo.Posicao.Y - 0.2f && onde.Y <= gelmo.Posicao.Y + 1.9f) return gelmo;
        return null;
    }
}
