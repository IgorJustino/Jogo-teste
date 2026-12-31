using System.Numerics;
using Simulacao.Conteudo;

namespace Simulacao.Colonia;

// A Matriz: arremessa Lascas enroladas, que se abrem onde caem, e solta esporos que enfraquecem quem chega perto.
public sealed partial class Colonia
{
    /// <summary>Segundos que a cria leva para se abrir depois de cair. Nesse tempo ela não anda nem bate.</summary>
    public const float TempoDeAbrir = 0.9f;

    private bool _haviaEsporos;

    /// <summary>Quantas crias dela estão vivas ou no ar.</summary>
    private int CriasDe(Oco mae)
    {
        var total = 0;
        foreach (var oco in _ocos) if (oco.Mae == mae.Id) total++;
        foreach (var pedra in _pedras) if (pedra.Cria is not null && pedra.DeQuem == mae.Id) total++;
        return total;
    }

    /// <summary>Sem Gelmo nem sentinela à vista, joga na porta ou no muro que a rota dela manda derrubar.</summary>
    private Vector3? BarreiraParaApedrejar(Oco oco, Pedrada pedrada)
    {
        if (oco.Cacando || oco.Previstas.Count == 0) return null;
        var antes = oco.Celula;
        for (var i = oco.Passo; i < oco.Rota.Count; antes = oco.Rota[i++])
        {
            if (NoPlano(oco.Rota[i].Centro, oco.Posicao) > pedrada.Alcance) return null;
            if (!oco.Previstas.Contains(oco.Rota[i])) continue;
            // Encostada, ela mesma bate.
            if (i == oco.Passo) return null;
            _barreiras.Clear();
            ListarBarreiras(antes, oco.Rota[i], _barreiras);
            if (_barreiras.Count == 0 || !LinhaLivre(MaoDe(oco, antes.Centro), antes.Centro + new Vector3(0f, 1f, 0f))) return null;
            var barreira = _barreiras[0];
            return barreira.Celula.Centro + new Vector3(0f, barreira.Posto is null ? 0.3f : 0.8f, 0f);
        }
        return null;
    }

    /// <summary>A porta ou o bloco construído desta célula. O terreno não se estraga com o arremesso.</summary>
    private Barreira? BarreiraEm(Celula c)
    {
        for (var abaixo = 0; abaixo < 4; abaixo++)
            if (_portas.TryGetValue(c with { Y = c.Y - abaixo }, out var porta) && abaixo < porta.Tipo.Porta!.Altura)
                return new Barreira(c with { Y = c.Y - abaixo }, porta, porta.Tipo.Porta.Resistencia - porta.Dano);
        if (!Mundo.Contem(c.X, c.Y, c.Z) || c.Y < 1 || !_navegacao.Cheio(c.X, c.Y, c.Z) || !Construido(c)) return null;
        var peca = Mundo.PecaEm(c);
        if (peca?.Celulas.Any(SobPostoFixo) ?? SobPostoFixo(c)) return null;
        c = peca?.Ancora ?? c;
        return new Barreira(c, null, (TipoEm(c)?.Dureza ?? 1f) * ResistenciaPorDureza - _danos.GetValueOrDefault(c));
    }

    private void AbrirCria(PedraNoAr pedra, Vector3 onde)
    {
        var chao = _navegacao.Assentar(new Celula(Math.Clamp((int)MathF.Floor(onde.X), 0, Mundo.Largura - 1), Math.Clamp((int)MathF.Floor(onde.Y), 1, Mundo.Altura - 2), Math.Clamp((int)MathF.Floor(onde.Z), 0, Mundo.Profundidade - 1)));
        for (var raio = 0; raio <= 1; raio++)
        for (var dz = -raio; dz <= raio; dz++)
        for (var dx = -raio; dx <= raio; dx++)
        {
            var c = new Celula(chao.X + dx, chao.Y, chao.Z + dz);
            if (raio > 0 && dx == 0 && dz == 0 || !_navegacao.PodeFicar(c) || _navegacao.FundoDemais(c) || OcoOcupa(c, null) || TemPortaEm(c)) continue;
            // Foge por onde a mãe entrou.
            var cria = CriarOco(c, pedra.DaOnda, TipoDoInimigo(pedra.Cria!), pedra.Saida);
            (cria.Mae, cria.AbreEm) = (pedra.DeQuem, Agora + TempoDeAbrir);
            return;
        }
        // Caiu na água funda ou onde não cabe ninguém: perdeu-se.
    }

    /// <summary>Quem está perto de uma Matriz anda mais devagar e bate mais fraco. Vale o pior, sem somar.</summary>
    private void SoltarEsporos()
    {
        if (_haviaEsporos)
            foreach (var gelmo in _gelmos) gelmo.Esporos = null;
        _haviaEsporos = false;
        foreach (var oco in _ocos)
        {
            if (oco.Tipo.Poros is not { } poros) continue;
            _haviaEsporos = true;
            foreach (var gelmo in _gelmos)
                if (Vector3.Distance(gelmo.Posicao, oco.Posicao) <= poros.Raio && (gelmo.Esporos is not { } outro || outro.Lentidao < poros.Lentidao)) gelmo.Esporos = poros;
        }
    }

    /// <summary>De 0 a 1, quanto da força sobra a quem respira esporos.</summary>
    private static float ForcaDe(Gelmo gelmo) => 1f - (gelmo.Esporos?.Fraqueza ?? 0f);
}
