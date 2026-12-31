using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Jogo;

/// <summary>
/// Forno de pedra, forno duplo e fundição, de ferramentas/fornos_leves.py. A origem do arquivo é o meio da beirada da frente,
/// com 2 unidades por bloco. As barras vêm no tamanho do jogo e são iguais no chão, no estrado, nas costas e no forno.
/// </summary>
public static class ModelosForno
{
    /// <summary>Uma barra, em blocos.</summary>
    public const float Larga = 0.475f, Alta = 0.25f;

    private static readonly Dictionary<string, Mesh> Barras = ModelosArmazem.Abrir("barra").Malhas;

    public sealed class Modelo
    {
        private readonly Dictionary<string, Transform3D> _lugares;

        public Dictionary<string, Mesh> Pecas { get; }
        /// <summary>A boca de cada chaminé, nas medidas do arquivo.</summary>
        public Vector3 Chamine { get; }
        /// <summary>Do espaço do arquivo para o do posto, que começa no canto de trás à esquerda.</summary>
        public Transform3D NoPosto { get; }

        internal Modelo(string arquivo, float largura, float profundidade)
        {
            (Pecas, _lugares) = ModelosArmazem.Abrir(arquivo);
            NoPosto = new Transform3D(Basis.FromScale(Vector3.One * ModelosArmazem.Escala), new Vector3(largura / 2f, 0f, profundidade));
            var pontos = Pecas["Corpo"].GetFaces();
            var topo = pontos.Max(p => p.Y);
            var boca = pontos.Where(p => p.Y > topo - 0.12f).ToArray();
            Chamine = new Vector3((boca.Min(p => p.X) + boca.Max(p => p.X)) / 2f, topo, (boca.Min(p => p.Z) + boca.Max(p => p.Z)) / 2f);
        }

        public Vector3 Lugar(string peca) => _lugares[peca].Origin;
    }

    public static Modelo Simples { get; } = new("forno", 2f, 2f);
    public static Modelo Duplo { get; } = new("forno_duplo", 4f, 2f);
    public static Modelo Fundicao { get; } = new("fundicao", 5f, 3f);

    /// <summary>O estanho e o bronze são a barra de ferro com outra tinta.</summary>
    public static Mesh Barra(string item) => item.Contains("cobre") ? Barras["BarraCobre"]
        : item.Contains("estanho") ? Estanho : item.Contains("bronze") ? Bronze : Barras["BarraFerro"];

    private static readonly Mesh Estanho = Pintada(new Color(1.75f, 1.8f, 1.95f)), Bronze = Pintada(new Color(1.95f, 1.35f, 0.55f));

    private static Mesh Pintada(Color cor)
    {
        var malha = (Mesh)Barras["BarraFerro"].Duplicate();
        for (var i = 0; i < malha.GetSurfaceCount(); i++)
        {
            var tinta = (BaseMaterial3D)malha.SurfaceGetMaterial(i).Duplicate();
            tinta.AlbedoColor *= cor;
            malha.SurfaceSetMaterial(i, tinta);
        }
        return malha;
    }

    /// <summary>O meio de cada barra de uma pilha de 1x1: duas por camada, e cada camada cruza a de baixo.</summary>
    public static Transform3D NaPilha(int i, Vector3 chao)
    {
        var (camada, lado) = (i / 2, i % 2 == 0 ? 0.24f : -0.24f);
        var giro = new Basis(Vector3.Up, camada % 2 * Mathf.Pi / 2f);
        return new Transform3D(giro, chao + giro * new Vector3(0f, 0f, lado) + Vector3.Up * Alta * (camada + 0.5f));
    }

    /// <summary>No estrado de 2x2, oito por camada, em duas colunas.</summary>
    public static Transform3D NoEstrado(int i)
    {
        var (camada, n) = (i / 8, i % 8);
        var giro = new Basis(Vector3.Up, camada % 2 * Mathf.Pi / 2f);
        return new Transform3D(giro, giro * new Vector3(n % 2 == 0 ? -0.49f : 0.49f, 0f, 0.735f - n / 2 * 0.49f) + Vector3.Up * Alta * (camada + 0.5f));
    }
}
