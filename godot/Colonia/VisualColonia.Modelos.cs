using Godot;
using Simulacao.Conteudo;
using Simulacao.Colonia;

namespace Jogo;

// PADRÃO DE TODA CONSTRUÇÃO: a prévia sob o cursor, a obra e o posto pronto saem deste arquivo.
// Um modelo de malha única entra em ModelosColonia.Posto; um com peças à parte, em MontarPeca.
// Não monte peças em outro lugar: o que ficar de fora daqui não aparece na silhueta.
public partial class VisualColonia
{
    /// <summary>O que o posto tem além da malha de <see cref="ModelosColonia.Posto"/>, e se isso toma o lugar dela.</summary>
    /// <param name="obra">Em silhueta: peça que só existe com o posto funcionando fica de fora ou vira uma versão parada.</param>
    private (Node3D? Peca, bool NoLugarDoEstrado) MontarPeca(Posto posto, bool obra)
    {
        // A segunda metade da bancada avançada: o desenho é o da principal.
        if (posto.Principal is not null) return (null, true);
        if (posto.Tipo.Sentinela is not null) return (new VisualSentinela(), true);
        if (posto.Tipo.Colmeia is not null) return (obra ? NoMeio(ModelosJardim.Colmeia(posto.Tipo, false)) : new VisualColmeia(), true);
        if (posto.Tipo.Enfeite is { } enfeite)
        {
            if (enfeite.Luz is not { } corDaLuz) return (NoMeio(ModelosJardim.Vaso(posto.Tipo, null)), true);
            var (malha, chama) = ModelosJardim.Lanterna(posto.Tipo, posto.Pendurada && _colonia.TetoDe(posto.Canto) is { } teto ? teto - posto.Canto.Y : null);
            var lanterna = NoMeio(malha);
            // Nasce apagada: quem a acende é o anoitecer.
            lanterna.AddChild(new OmniLight3D { Position = chama, LightColor = new Color(corDaLuz), OmniRange = 7f, LightEnergy = 0f, Visible = false });
            return (lanterna, true);
        }
        return posto.Tipo.Id switch
        {
            "base:bancada" => (new VisualBancada(), false),
            "base:serraria" or "base:serraria_v10" => (obra ? null : new VisualSerraria(posto), false),
            "base:casulo" => (obra ? null : new VisualCasulo(_colonia, posto), false),
            "base:armeiro" => (new VisualForja(posto, id => ModeloDe(_catalogo[id])), true),
            "base:bancada_arco" => (new VisualBancadaDeArco(id => _catalogo[id].Flecha > 0f ? ModelosColonia.Item(_catalogo[id], posto.Receita.Quantidade) : ModeloDe(_catalogo[id])), true),
            "base:bancada_avancada" => (new VisualBancadaAvancada(posto, (id, quantos) => ModelosArmazem.Pilha(_catalogo[id], quantos) ?? ModeloDe(_catalogo[id])), true),
            "base:caixa_flechas" => (new VisualCaixaDeFlechas(posto), true),
            "base:suporte_armas" => (new VisualArmeiro(posto), true),
            // O forno pronto precisa das células do posto no mapa, que a prévia ainda não tem.
            "base:fornalha" => (obra ? Corpo(ModelosForno.Simples) : new VisualForno(posto), true),
            "base:fundicao" => (obra ? Corpo(ModelosForno.Fundicao) : new VisualForno(posto), true),
            _ => (null, false),
        };
    }

    private static MeshInstance3D Corpo(ModelosForno.Modelo forno) => new() { Mesh = forno.Pecas["Corpo"], Transform = forno.NoPosto };

    private static MeshInstance3D NoMeio(Mesh malha) => new() { Mesh = malha, Position = new Vector3(0.5f, 0f, 0.5f) };

    /// <summary>O posto que ainda vai ser posto no mapa, para acompanhar o cursor.</summary>
    public Node3D PreviaDoPosto(TipoPosto tipo, Celula canto, bool girado, int giro)
    {
        var amostra = Posto.Amostra(tipo, canto, girado, giro);
        var previa = SilhuetaDoPosto(amostra, Silhueta.Azul);
        previa.Transform = NoMapa(amostra);
        return previa;
    }

    /// <summary>
    /// Leva o desenho do posto, montado sempre sem giro, para o lugar dele no mapa: tudo o que é filho da raiz gira junto.
    /// </summary>
    private static Transform3D NoMapa(Posto posto)
    {
        var (x, z) = posto.NoMapa(0f, 0f);
        return new Transform3D(new Basis(Vector3.Up, Angulo(posto)), new Vector3(x, posto.Canto.Y, z));
    }

    private static float Angulo(Posto posto) => posto.Giro * Mathf.Pi / 2f;

    /// <summary>Um ponto do desenho do posto, medido do canto dele, em coordenadas do mapa.</summary>
    private static Vector3 NoMapa(Posto posto, Vector3 ponto)
    {
        var (x, z) = posto.NoMapa(ponto.X, ponto.Z);
        return new Vector3(x, posto.Canto.Y + ponto.Y, z);
    }

    /// <summary>O posto como vai ficar, em silhueta.</summary>
    private MeshInstance3D SilhuetaDoPosto(Posto posto, Color cor)
    {
        var raiz = new MeshInstance3D();
        Vestir(raiz, ModelosColonia.Posto(posto.Tipo));
        var (peca, noLugarDoEstrado) = MontarPeca(posto, obra: true);
        if (noLugarDoEstrado) raiz.Mesh = null;
        if (peca is not null) raiz.AddChild(peca);
        // A estação mantém o estrado e ganha o poste com o braço ou a esteira.
        if (posto.Tipo.Carrinho > 0 || posto.Tipo.Descarga)
        {
            var estacao = VisualCarrinhos.EmObra(posto.Tipo.Descarga);
            estacao.Position = new Vector3(posto.Tipo.Largura / 2f, 0f, posto.Tipo.Profundidade / 2f);
            raiz.AddChild(estacao);
        }
        // Rede de segurança: nenhuma construção fica invisível, mesmo com o modelo incompleto.
        if (!TemDesenho(raiz))
        {
            Vestir(raiz, ModelosArmazem.Estrado(posto.Tipo.Largura, posto.Tipo.Profundidade));
            GD.PushWarning($"{posto.Tipo.Id}: sem desenho para a silhueta; ver MontarPeca.");
        }
        Silhueta.Vestir(raiz, Silhueta.Com(cor));
        return raiz;
    }

    private static bool TemDesenho(Node no)
    {
        if (no is MeshInstance3D { Mesh: not null }) return true;
        foreach (var filho in no.GetChildren())
            if (TemDesenho(filho)) return true;
        return false;
    }
}
