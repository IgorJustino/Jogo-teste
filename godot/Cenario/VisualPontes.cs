using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>Desenha as pontes de corda: transparentes enquanto são obra, completas depois.</summary>
public partial class VisualPontes : Node3D
{
    private const float MeiaLargura = 0.65f, Afunda = 0.16f, AlcanceDoPeso = 3f;
    private const int MaximoPisando = 8;

    private readonly Dictionary<Ponte, MeshInstance3D> _obras = [];
    private readonly Dictionary<Ponte, MeshInstance3D> _prontas = [];
    private readonly List<Ponte> _sumiram = [];
    private static readonly Shader Balanco = GD.Load<Shader>("res://Shaders/ponte.gdshader");
    // Quem está em cima de cada ponte neste quadro, em blocos a partir da primeira ponta. Ajustar anota.
    private static readonly Dictionary<Ponte, List<float>> Pisando = [];

    private readonly ShaderMaterial _fantasma = Silhueta.Com(Silhueta.Azul);
    private Colonia _colonia = null!;
    private double _espera;

    public void Iniciar(Colonia colonia) => _colonia = colonia;

    public override void _Process(double delta)
    {
        Pesar();
        // Relógio real: com o jogo pausado o delta é zero, e a ponte marcada não aparecia.
        _espera -= Relogio.Real;
        if (_espera > 0) return;
        _espera = 0.2;
        Sincronizar(_obras, _colonia.Postos.Where(p => p.Ponte is not null).Select(p => p.Ponte!).ToList(), _fantasma);
        Sincronizar(_prontas, _colonia.Pontes, null);
    }

    private void Pesar()
    {
        var pesos = new float[MaximoPisando];
        foreach (var (ponte, visual) in _prontas)
        {
            var material = (ShaderMaterial)visual.MaterialOverride;
            var quantos = 0;
            if (Pisando.TryGetValue(ponte, out var lugares))
            {
                for (; quantos < lugares.Count && quantos < MaximoPisando; quantos++) pesos[quantos] = lugares[quantos];
                lugares.Clear();
            }
            material.SetShaderParameter("quantos", quantos);
            if (quantos > 0) material.SetShaderParameter("pisando", pesos);
        }
    }

    private void Sincronizar(Dictionary<Ponte, MeshInstance3D> visuais, IReadOnlyList<Ponte> atuais, Material? material)
    {
        _sumiram.Clear();
        _sumiram.AddRange(visuais.Keys.Where(p => !atuais.Contains(p)));
        foreach (var ponte in _sumiram)
        {
            visuais[ponte].QueueFree();
            visuais.Remove(ponte);
        }
        foreach (var ponte in atuais)
        {
            if (visuais.TryGetValue(ponte, out var pronta))
            {
                pronta.Visible = !Corte.Esconde(Mathf.Min(ponte.A.Y, ponte.B.Y));
                continue;
            }
            var visual = new MeshInstance3D { MaterialOverride = material };
            // A pronta tem material próprio: cada uma afunda onde pisam nela.
            if (material is null)
            {
                var balanco = new ShaderMaterial { Shader = Balanco };
                balanco.SetShaderParameter("comprimento", Colonia.Comprimento(ponte.A, ponte.B));
                balanco.SetShaderParameter("afunda", Afunda);
                visual.MaterialOverride = balanco;
            }
            Encaixar(visual, ponte.A, ponte.B);
            AddChild(visual);
            visuais.Add(ponte, visual);
        }
    }

    /// <summary>Cria a malha entre dois pontos. O eixo X do modelo vai de A para B.</summary>
    public static void Encaixar(MeshInstance3D visual, Celula a, Celula b)
    {
        visual.Mesh = Modelo(Colonia.Comprimento(a, b), b.Y - a.Y);
        visual.Position = VisualColonia.ParaGodot(a.Centro);
        visual.Rotation = new Vector3(0, Mathf.Atan2(a.Z - b.Z, b.X - a.X), 0);
    }

    private static float Barriga(float comprimento) => Mathf.Min(comprimento * 0.035f, 0.8f);

    /// <summary>Altura do piso, com a curva da corda, a uma fração do caminho.</summary>
    private static float Piso(float comprimento, float subida, float parte) => subida * parte - 4f * Barriga(comprimento) * parte * (1f - parte);

    /// <summary>
    /// A simulação anda de célula em célula, em ziguezague quando a ponte é inclinada. Aqui o Gelmo
    /// é trazido para perto do meio das tábuas e para a altura delas.
    /// </summary>
    public static Vector3 Ajustar(Colonia colonia, Vector3 posicao)
    {
        foreach (var ponte in colonia.Pontes)
        {
            var a = VisualColonia.ParaGodot(ponte.A.Centro);
            var b = VisualColonia.ParaGodot(ponte.B.Centro);
            var linha = new Vector2(b.X - a.X, b.Z - a.Z);
            var comprimento = linha.Length();
            var ate = new Vector2(posicao.X - a.X, posicao.Z - a.Z);
            var parte = ate.Dot(linha) / (comprimento * comprimento);
            if (parte is <= 0f or >= 1f) continue;
            var meio = new Vector2(a.X, a.Z) + linha * parte;
            var altura = a.Y + Piso(comprimento, b.Y - a.Y, parte) + 0.08f;
            if (meio.DistanceTo(new Vector2(posicao.X, posicao.Z)) > 1f || Mathf.Abs(altura - posicao.Y) > 1.3f) continue;
            if (!Pisando.TryGetValue(ponte, out var lugares)) Pisando[ponte] = lugares = [];
            var x = parte * comprimento;
            lugares.Add(x);
            // Afunda sob o próprio peso, como no shader.
            altura -= Afunda * Mathf.Max(0f, Mathf.Sin(Mathf.Pi * parte));
            // Perto das pontas o ajuste some aos poucos, para não dar um tranco.
            var forca = Mathf.Clamp(Mathf.Min(parte, 1f - parte) * comprimento, 0f, 1f);
            return posicao.Lerp(new Vector3(Mathf.Lerp(meio.X, posicao.X, 0.25f), altura, Mathf.Lerp(meio.Y, posicao.Z, 0.25f)), forca);
        }
        return posicao;
    }

    /// <summary>A ponte desenhada mais perto do ponto da tela, a até 40 pixels.</summary>
    public static Ponte? NaTela(Colonia colonia, Camera3D camera, Vector2 tela)
    {
        Ponte? melhor = null;
        var menor = 40f;
        foreach (var ponte in colonia.Pontes)
        {
            var a = VisualColonia.ParaGodot(ponte.A.Centro);
            var b = VisualColonia.ParaGodot(ponte.B.Centro);
            for (var i = 1; i < 32; i++)
            {
                var ponto = a.Lerp(b, i / 32f) + Vector3.Up * 0.3f;
                if (camera.IsPositionBehind(ponto)) continue;
                var distancia = camera.UnprojectPosition(ponto).DistanceTo(tela);
                if (distancia < menor) (melhor, menor) = (ponte, distancia);
            }
        }
        return melhor;
    }

    private static ArrayMesh Modelo(float comprimento, float subida)
    {
        var madeira = new Color("86592f");
        var casca = new Color("6a4526");
        var miolo = new Color("c39052");
        var corda = new Color("c9a66b");
        var prego = new Color("55555a");
        var m = new ConstrutorMalha();
        Vector3 Em(float x, float y, float z) => new(x, Piso(comprimento, subida, x / comprimento) + y, z);

        // Corda torcida: gomos curtos de dois tons. A folga é o quanto ela pende a mais que as tábuas.
        void Corda(float de, float ate, float altura, float folga, float z, float raio)
        {
            var gomos = Mathf.Max(3, Mathf.RoundToInt((ate - de) / 0.2f));
            Vector3 Ponto(int i)
            {
                var parte = (float)i / gomos;
                return Em(Mathf.Lerp(de, ate, parte), altura - 4f * folga * parte * (1f - parte), z);
            }
            for (var i = 0; i < gomos; i++)
            {
                var tom = i % 2 == 0 ? corda : corda.Darkened(0.22f);
                m.Tronco(Ponto(i), Ponto(i + 1), raio, raio, 5, tom, tom.Darkened(0.2f));
            }
        }

        // Tábuas grossas, cada uma um pouco diferente, com um prego em cada ponta.
        var vao = comprimento - 0.7f;
        var tabuas = Mathf.Max(3, Mathf.RoundToInt(vao / 0.46f));
        var passo = vao / tabuas;
        for (var i = 0; i < tabuas; i++)
        {
            var x = 0.35f + passo * (i + 0.5f);
            var torto = 0.035f * (i * 5 % 3 - 1);
            var tom = madeira.Lightened(0.05f * (i * 7 % 4)).Darkened(0.04f * (i % 3));
            m.Caixa(Em(x, 0.015f, torto), new Vector3(passo - 0.07f, 0.11f, MeiaLargura * 2f + 0.04f * (i % 2)), tom.Darkened(0.3f), tom);
            foreach (var lado in (float[])[-MeiaLargura + 0.16f, MeiaLargura - 0.16f])
                m.Caixa(Em(x, 0.075f, lado + torto), new Vector3(0.07f, 0.02f, 0.07f), prego.Darkened(0.2f), prego);
        }

        // Os trechos do corrimão entre os tirantes.
        var trechos = Mathf.Max(1, Mathf.RoundToInt(comprimento / 1.6f));
        foreach (var lado in (float[])[-MeiaLargura - 0.08f, MeiaLargura + 0.08f])
        {
            Corda(0.05f, comprimento - 0.05f, -0.07f, 0f, lado * 0.9f, 0.055f);
            for (var i = 0; i < trechos; i++)
            {
                float x0 = 0.05f + (comprimento - 0.1f) * i / trechos, x1 = 0.05f + (comprimento - 0.1f) * (i + 1) / trechos;
                Corda(x0, x1, 0.95f, 0.09f, lado, 0.05f);
                if (i == 0) continue;
                Corda(x0, x0 + 0.001f, 0.95f, 0f, lado, 0.07f);
                m.Tronco(Em(x0, -0.08f, lado * 0.9f), Em(x0, 0.95f, lado), 0.03f, 0.03f, 5, corda.Darkened(0.12f), corda.Darkened(0.3f));
                m.Bola(Em(x0, 0.95f, lado), Vector3.One * 0.085f, 1, 0.15f, i, corda.Darkened(0.25f), corda, true);
            }

            // Postes de tronco fincados nas pontas, com o topo claro e a corda enrolada.
            foreach (var x in (float[])[0.02f, comprimento - 0.02f])
            {
                var z = lado + Mathf.Sign(lado) * 0.07f;
                m.Tronco(Em(x, -0.6f, z), Em(x, 1.3f, z), 0.17f, 0.145f, 8, casca.Lightened(0.08f), casca.Darkened(0.2f));
                m.Tronco(Em(x, 1.3f, z), Em(x, 1.37f, z), 0.145f, 0.09f, 8, miolo, miolo.Darkened(0.15f));
                foreach (var altura in (float[])[0.86f, 0.93f, 1.0f])
                    m.Tronco(Em(x, altura, z), Em(x, altura + 0.06f, z), 0.18f, 0.18f, 8, altura == 0.93f ? corda.Darkened(0.2f) : corda, corda.Darkened(0.3f));
            }
        }
        return m.Terminar();
    }
}
