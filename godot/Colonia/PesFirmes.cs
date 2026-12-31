using Godot;

namespace Jogo;

/// <summary>
/// Prende no chão o pé que está apoiado. A passada já acompanha a velocidade em linha reta; aqui se corrige
/// o que nenhuma animação prevê: curvas, partidas e chegadas. Roda depois da animação e redobra a perna
/// para o pé voltar ao ponto em que pisou.
/// </summary>
public partial class PesFirmes : SkeletonModifier3D
{
    // Altura, no modelo, até a qual a sola conta como apoiada.
    private const float Contato = 0.006f;
    // O quanto o pé pode ficar longe da animação antes de ceder, em blocos.
    private const float DesvioMaximo = 0.3f;

    private sealed class Perna
    {
        public int Coxa, Canela, Pe;
        // Calcanhar e ponta da sola, na pose de repouso.
        public Vector3[] Sola = [];
        public readonly Vector3[] Antes = new Vector3[2];
        public readonly bool[] Apoiava = new bool[2];
        public Vector3 Desvio;
    }

    private Perna[] _pernas = [];

    /// <summary>Só há o que prender enquanto o Gelmo anda; parado, o pé volta aos poucos para a pose.</summary>
    public bool Andando { get; set; }

    public void Iniciar(Skeleton3D esqueleto)
    {
        Perna Criar(string lado, float x) => new()
        {
            Coxa = esqueleto.FindBone("coxa" + lado),
            Canela = esqueleto.FindBone("canela" + lado),
            Pe = esqueleto.FindBone("pe" + lado),
            Sola = [new Vector3(x, 0, 0.07f), new Vector3(x, 0, -0.15f)],
        };
        _pernas = [Criar("_d", 0.157f), Criar("_e", -0.157f)];
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        var esqueleto = GetSkeleton();
        var mundo = esqueleto.GlobalTransform;
        foreach (var perna in _pernas)
        {
            var pe = esqueleto.GetBoneGlobalPose(perna.Pe);
            var sola = pe * esqueleto.GetBoneGlobalRest(perna.Pe).AffineInverse();
            var preso = false;
            for (var i = 0; i < 2; i++)
            {
                var ponto = sola * perna.Sola[i];
                var apoia = Andando && ponto.Y < Contato;
                var lugar = mundo * ponto;
                // O ponto que já estava no chão continua onde estava.
                if (apoia && perna.Apoiava[i] && !preso)
                {
                    perna.Desvio = ((perna.Antes[i] - lugar) with { Y = 0 }).LimitLength(DesvioMaximo);
                    preso = true;
                }
                perna.Apoiava[i] = apoia;
                perna.Antes[i] = lugar;
            }
            if (!preso) perna.Desvio *= Mathf.Exp(-(Andando ? 22f : 10f) * (float)delta);
            for (var i = 0; i < 2; i++) perna.Antes[i] += perna.Desvio;
            if (perna.Desvio.LengthSquared() > 1e-7f) Dobrar(esqueleto, perna, pe, mundo.Basis.Inverse() * perna.Desvio);
        }
    }

    // Cinemática inversa de dois ossos: dado o tornozelo, o joelho sai da lei dos cossenos.
    private static void Dobrar(Skeleton3D esqueleto, Perna perna, Transform3D pe, Vector3 desvio)
    {
        var coxa = esqueleto.GetBoneGlobalPose(perna.Coxa);
        var canela = esqueleto.GetBoneGlobalPose(perna.Canela);
        var (quadril, joelho, tornozelo) = (coxa.Origin, canela.Origin, pe.Origin);
        float a = quadril.DistanceTo(joelho), b = joelho.DistanceTo(tornozelo);

        var linha = tornozelo + desvio - quadril;
        var distancia = Mathf.Clamp(linha.Length(), 0.05f, (a + b) * 0.999f);
        var rumo = linha.Normalized();
        // O joelho dobra para o mesmo lado que na animação; com a perna esticada, para a frente.
        var lado = joelho - quadril;
        lado -= rumo * lado.Dot(rumo);
        if (lado.LengthSquared() < 1e-6f) lado = Vector3.Forward - rumo * Vector3.Forward.Dot(rumo);
        var aoLongo = (a * a - b * b + distancia * distancia) / (2f * distancia);
        var novoJoelho = quadril + rumo * aoLongo + lado.Normalized() * Mathf.Sqrt(Mathf.Max(0f, a * a - aoLongo * aoLongo));
        var novoTornozelo = quadril + rumo * distancia;

        var giroDaCoxa = new Basis(new Quaternion((joelho - quadril).Normalized(), (novoJoelho - quadril).Normalized()));
        var giroDaCanela = new Basis(new Quaternion((tornozelo - joelho).Normalized(), (novoTornozelo - novoJoelho).Normalized()));
        esqueleto.SetBoneGlobalPose(perna.Coxa, new Transform3D(giroDaCoxa * coxa.Basis, quadril));
        esqueleto.SetBoneGlobalPose(perna.Canela, new Transform3D(giroDaCanela * canela.Basis, novoJoelho));
        esqueleto.SetBoneGlobalPose(perna.Pe, new Transform3D(pe.Basis, novoTornozelo));
    }
}
