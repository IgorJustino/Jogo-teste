using System.Numerics;

namespace Simulacao.Colonia;

/// <summary>O que uma busca de caminho do inimigo aceita: só andar, derrubar o que foi construído, ou também cavar terra e rocha.</summary>
internal enum Passagem { Andar, Derrubar, Cavar }

// O que tira o inimigo do caminho da árvore-mãe: primeiro Gelmos e sentinelas à vista, depois o que tem valor e está por perto.
public sealed partial class Colonia
{
    /// <summary>Até onde ele enxerga um Gelmo ou uma sentinela. É o alcance da sentinela: ela não atira em quem não a vê.</summary>
    private const float VisaoDoInimigo = 14f;
    private const float LargaAPresaEm = 18f;
    private const double MemoriaDaPresa = 4;
    private const double EsperaDoInalcancavel = 10;
    /// <summary>Uma estrutura a esta distância conta como no caminho.</summary>
    private const float PertoDoCaminho = 3.5f;
    private const int PassosDaCaca = 1500;
    private const int PassosAteAEstrutura = 300;

    private BuscaDoOco? _buscaDaCaca;
    private readonly List<Celula> _rotaDaCaca = [];

    /// <summary>Em quem ou no que ele vai bater agora, ou nada se deve seguir para a árvore-mãe.</summary>
    private (Gelmo? Gelmo, Posto? Posto) Cacar(Oco oco)
    {
        if (GelmoColado(oco) is { } colado)
        {
            (oco.Presa, oco.PostoVisado, oco.VistoEm) = (colado, null, Agora);
            return (colado, null);
        }
        var olhar = (_tick + oco.Id) % 5 == 0;
        if (oco.Presa is { } presa)
        {
            if (olhar && Enxerga(oco, presa.Posicao + new Vector3(0f, 1.2f, 0f))) oco.VistoEm = Agora;
            if (ServeDePresa(presa) && Agora - oco.VistoEm < MemoriaDaPresa && Navegacao.Distancia(presa.Celula, oco.Celula) <= LargaAPresaEm) return (presa, null);
            LargarCaca(oco);
        }
        if (oco.PostoVisado is { } posto && !_postos.Contains(posto)) LargarCaca(oco);
        if (olhar && oco.PostoVisado?.Tipo.Sentinela is null) Procurar(oco);
        return (oco.Presa, oco.PostoVisado);
    }

    private void Procurar(Oco oco)
    {
        Gelmo? gelmo = null;
        Posto? posto = null;
        var menor = VisaoDoInimigo;
        foreach (var g in _gelmos)
            if (Navegacao.Distancia(g.Celula, oco.Celula) is var d && d <= menor && ServeDePresa(g) && !Desistiu(oco, g) && Enxerga(oco, g.Posicao + new Vector3(0f, 1.2f, 0f)))
                (gelmo, menor) = (g, d);
        foreach (var p in _postos)
            if (p is { Pronto: true, Tipo.Sentinela: { } sentinela } && Navegacao.Distancia(p.Canto, oco.Celula) is var d && d <= menor && !Desistiu(oco, p) &&
                Enxerga(oco, p.Canto.Centro + new Vector3(0f, 0.8f * sentinela.Altura, 0f)))
                (gelmo, posto, menor) = (null, p, d);
        var passos = PassosDaCaca;
        if (gelmo is null && posto is null)
        {
            if (oco.PostoVisado is not null) return;
            passos = PassosAteAEstrutura;
            menor = PertoDoCaminho;
            foreach (var p in _postos)
                if (MaisPertoDe(p, oco.Celula) is var c && Navegacao.Distancia(c, oco.Celula) is var d && d <= menor && TemValor(p) && !Desistiu(oco, p) && Enxerga(oco, c.Centro + new Vector3(0f, 0.7f, 0f)))
                    (posto, menor) = (p, d);
            if (posto is null) return;
        }

        object alvo = gelmo is not null ? gelmo : posto!;
        if (!TracarCaca(oco, gelmo?.Celula ?? MaisPertoDe(posto!, oco.Celula), passos))
        {
            // Em cima do muro, do outro lado da água: por um tempo, faz de conta que não o viu.
            oco.Inalcancaveis[alvo] = Agora + EsperaDoInalcancavel;
            return;
        }
        (oco.Presa, oco.PostoVisado, oco.VistoEm) = (gelmo, posto, Agora);
    }

    /// <summary>Anda até a presa, refazendo o caminho quando ela muda de lugar. Só por onde se passa sem quebrar nada.</summary>
    private void Perseguir(Oco oco, object presa, Celula alvo)
    {
        oco.Perdido = 0f;
        if (!oco.Cacando || oco.Passo >= oco.Rota.Count || Navegacao.Distancia(alvo, oco.AlvoDaRota) > 1.5f)
        {
            if (!TracarCaca(oco, alvo, PassosDaCaca))
            {
                oco.Inalcancaveis[presa] = Agora + EsperaDoInalcancavel;
                LargarCaca(oco);
                return;
            }
            // Já está ao lado, e a presa ainda não caiu do arremesso.
            if (oco.Rota.Count == 0) return;
        }
        Avancar(oco, oco.Rota[oco.Passo]);
    }

    private bool TracarCaca(Oco oco, Celula alvo, int passos)
    {
        _buscaDaCaca ??= new BuscaDoOco();
        _buscaDaCaca.Reiniciar(oco.Celula, alvo, 1, Passagem.Andar, PassosDe(oco.Tipo));
        if (_buscaDaCaca.Processar(passos, _rotaDaCaca) != true) return false;
        EsquecerRota(oco);
        oco.Rota.AddRange(_rotaDaCaca);
        (oco.AlvoDaRota, oco.Cacando, oco.SemCaminho) = (alvo, true, false);
        return true;
    }

    private static void LargarCaca(Oco oco)
    {
        (oco.Presa, oco.PostoVisado) = (null, null);
        // A rota levava até a presa; se ele só bateu em quem encostou, a da árvore-mãe continua valendo.
        if (oco.Cacando) EsquecerRota(oco);
    }

    private Gelmo? GelmoColado(Oco oco)
    {
        Gelmo? perto = null;
        var menor = float.MaxValue;
        foreach (var g in _gelmos)
            if (Navegacao.Distancia(g.Celula, oco.Celula) is var d && d < menor && ServeDePresa(g) && !g.Voando && AoAlcance(g.Celula, oco)) (perto, menor) = (g, d);
        return perto;
    }

    /// <summary>Quem caiu ou está se recuperando é deixado em paz; senão ele ficaria ao lado da cama para sempre.</summary>
    private static bool ServeDePresa(Gelmo gelmo) => !gelmo.Desmaiado && !gelmo.Ferido;

    private bool Desistiu(Oco oco, object alvo) => oco.Inalcancaveis.TryGetValue(alvo, out var ate) && Agora < ate;

    private bool Enxerga(Oco oco, Vector3 ponto) => LinhaLivre(oco.Posicao + new Vector3(0f, 0.85f * oco.Tipo.Altura, 0f), ponto);

    private static Celula MaisPertoDe(Posto posto, Celula c) =>
        new(Math.Clamp(c.X, posto.Canto.X, posto.Canto.X + posto.Largura - 1), posto.Canto.Y, Math.Clamp(c.Z, posto.Canto.Z, posto.Canto.Z + posto.Profundidade - 1));

    /// <summary>O que vale a pena destruir no caminho: onde se produz, se dorme ou se come, e o que guarda alguma coisa. Enfeite, trilho e estrado vazio, não.</summary>
    private bool TemValor(Posto posto)
    {
        if (posto is not { Pronto: true, Principal: null, Ponte: null, Trecho: null, Tipo: { Fixo: false, Trilho: false, Porta: null, Enfeite: null, Sentinela: null } tipo } || tipo.Colmeia?.Natural == true) return false;
        if (!tipo.Guarda) return true;
        for (var z = 0; z < posto.Profundidade; z++)
        for (var x = 0; x < posto.Largura; x++)
            if (ItemEm(new Celula(posto.Canto.X + x, posto.Canto.Y, posto.Canto.Z + z)) is { Quantidade: > 0 }) return true;
        return false;
    }

    private Posto? SentinelaEm(Vector3 onde)
    {
        foreach (var p in _postos)
            if (p is { Pronto: true, Tipo.Sentinela: { } s } && NoPlano(p.Canto.Centro, onde) <= RaioDaPedra && onde.Y >= p.Canto.Y - 0.2f && onde.Y <= p.Canto.Y + s.Altura) return p;
        return null;
    }
}
