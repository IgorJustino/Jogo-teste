using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>Desenha as pontes de corda: transparentes enquanto são obra, completas depois.</summary>
public partial class VisualPontes : Node3D
{
    private const float MeiaLargura = 0.65f;

    private readonly Dictionary<Ponte, MeshInstance3D> _obras = [];
    private readonly Dictionary<Ponte, MeshInstance3D> _prontas = [];
    private readonly List<Ponte> _sumiram = [];
    private readonly StandardMaterial3D _material = new()
    {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = 0.95f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private readonly StandardMaterial3D _fantasma = VisualColonia.MaterialFantasma(new Color(0.55f, 0.8f, 1f, 0.35f));
    private Colonia _colonia = null!;
    private double _espera;

    public void Iniciar(Colonia colonia) => _colonia = colonia;

    public override void _Process(double delta)
    {
        _espera -= delta;
        if (_espera > 0) return;
        _espera = 0.2;
        Sincronizar(_obras, _colonia.Postos.Where(p => p.Ponte is not null).Select(p => p.Ponte!).ToList(), _fantasma);
        Sincronizar(_prontas, _colonia.Pontes, _material);
    }

    private void Sincronizar(Dictionary<Ponte, MeshInstance3D> visuais, IReadOnlyList<Ponte> atuais, Material material)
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

    private static float Barriga(float comprimento) => Mathf.Min(comprimento * 0.02f, 0.5f);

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
        var madeira = new Color("7a5638");
        var corda = new Color("c2a26a");
        var m = new ConstrutorMalha();
        Vector3 Em(float x, float y, float z) => new(x, Piso(comprimento, subida, x / comprimento) + y, z);

        var tabuas = Mathf.RoundToInt((comprimento - 0.6f) / 0.42f);
        for (var i = 0; i <= tabuas; i++)
        {
            var x = 0.3f + (comprimento - 0.6f) * i / tabuas;
            m.Caixa(Em(x, 0.03f, 0.03f * (i % 3 - 1)), new Vector3(0.33f, 0.06f, MeiaLargura * 2f), madeira.Darkened(0.3f), madeira.Lightened(0.06f * (i * 7 % 3)));
        }

        var trechos = Mathf.Max(4, Mathf.RoundToInt(comprimento));
        foreach (var lado in (float[])[-MeiaLargura, MeiaLargura])
        {
            foreach (var x in (float[])[0.1f, comprimento - 0.1f])
                m.Tronco(Em(x, -0.3f, lado), Em(x, 1.05f, lado), 0.09f, 0.07f, 6, madeira, madeira.Darkened(0.3f));
            for (var i = 0; i < trechos; i++)
            {
                float x0 = 0.1f + (comprimento - 0.2f) * i / trechos, x1 = 0.1f + (comprimento - 0.2f) * (i + 1) / trechos;
                m.Tronco(Em(x0, 0.9f, lado), Em(x1, 0.9f, lado), 0.035f, 0.035f, 4, corda, corda.Darkened(0.2f));
                m.Tronco(Em(x0, 0f, lado), Em(x1, 0f, lado), 0.035f, 0.035f, 4, corda.Darkened(0.1f), corda.Darkened(0.3f));
                if (i > 0) m.Tronco(Em(x0, 0f, lado), Em(x0, 0.9f, lado), 0.022f, 0.022f, 4, corda, corda.Darkened(0.2f));
            }
        }
        return m.Terminar();
    }
}
