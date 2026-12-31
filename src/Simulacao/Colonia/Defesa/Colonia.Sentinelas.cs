using System.Numerics;

namespace Simulacao.Colonia;

// Sentinelas: atiram sozinhas no que enxergam e gastam as lascas de cristal que os Gelmos trazem.
public sealed partial class Colonia
{
    private const float VelocidadeDaFaisca = 32f;

    /// <summary>Quantos postos deste tipo a árvore-mãe sustenta agora. Null: quantos quiser.</summary>
    public int? LimiteDe(string tipo) => _catalogos!.Postos[tipo].Sentinela?.PorEstagio is { } limites ? limites[Math.Min(EstagioDaArvore, limites.Length - 1)] : null;

    /// <summary>A árvore-mãe não sustenta mais um posto deste tipo. As obras também contam.</summary>
    public bool NoLimite(string tipo) => LimiteDe(tipo) is { } limite && _postos.Count(p => p.Tipo.Id == tipo) >= limite;

    private void CuidarDasSentinelas()
    {
        foreach (var posto in _postos)
        {
            if (posto is not { Pronto: true, Tipo.Sentinela: { } tipo }) continue;
            GuardarLascas(posto, tipo);
            var acabou = posto.Gerado < tipo.Intervalo;
            posto.Gerado = Math.Min(tipo.Intervalo, posto.Gerado + DuracaoDoTick);
            // A folga cobre o erro de somar vinte frações por segundo.
            if (posto.Gerado < tipo.Intervalo - DuracaoDoTick / 2f || posto.Lascas.Count == 0 || _ocos.Count == 0) continue;
            // Sem ninguém à vista, olha em volta 5 vezes por segundo.
            if (!acabou && (_tick + posto.Id) % 4 != 0) continue;
            var de = posto.Canto.Centro + new Vector3(0f, tipo.Altura, 0f);
            if (AlvoDaSentinela(posto, tipo, de) is not { } alvo) continue;
            var voo = Math.Max(DuracaoDoTick, (PeitoDe(alvo) - de).Length() / VelocidadeDaFaisca);
            _flechas.Add(new FlechaNoAr { Tipo = posto.Tipo.Id, De = de, Alvo = alvo, Dano = tipo.Dano, Voo = voo, Falta = voo, Faisca = true });
            (posto.Gerado, posto.UltimoTiro) = (0f, Agora);
            if (++posto.Tiros >= tipo.TirosPorLasca)
            {
                posto.Tiros = 0;
                posto.Lascas.RemoveAt(posto.Lascas.Count - 1);
                AbrirEspaco(posto, tipo);
            }
            Atirou?.Invoke(de);
        }
    }

    /// <summary>Primeiro quem mexe no Coração, depois o mais perto. Quem já vai cair não gasta cristal.</summary>
    private Oco? AlvoDaSentinela(Posto posto, Conteudo.TipoSentinela tipo, Vector3 de)
    {
        Oco? melhor = null;
        var menor = float.MaxValue;
        foreach (var oco in _ocos)
        {
            var distancia = NoPlano(de, oco.Posicao);
            var ordem = distancia + (oco.ComCoracao || oco.Arrancando ? 0f : 1000f);
            if (distancia <= tipo.Alcance && ordem < menor && !JaVaiCair(oco) && LinhaLivre(de, PeitoDe(oco), posto.Canto)) (melhor, menor) = (oco, ordem);
        }
        return melhor;
    }

    /// <summary>O que o Gelmo pôs no pé dela se junta ao tronco. Assim cores diferentes convivem na mesma carga.</summary>
    private void GuardarLascas(Posto posto, Conteudo.TipoSentinela tipo)
    {
        if (posto.Lascas.Count >= tipo.Carga || ItemEm(posto.Canto) is not { } monte || !tipo.Municao.Contains(monte.Tipo) || !Disponivel(monte)) return;
        for (; monte.Quantidade > 0 && posto.Lascas.Count < tipo.Carga; monte.Quantidade--) posto.Lascas.Add(monte.Tipo);
        if (monte.Quantidade == 0) Remover(monte);
        AbrirEspaco(posto, tipo);
    }

    private void AbrirEspaco(Posto posto, Conteudo.TipoSentinela tipo) => _lugares[posto.Canto] = _lugares[posto.Canto] with { Meta = tipo.Carga - posto.Lascas.Count };
}
