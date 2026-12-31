using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>As pedras dos Fundeiros e as Lascas enroladas das Matrizes: seguem a curva da simulação, girando.</summary>
public partial class PedrasNoAr : Node3D
{
    private readonly Dictionary<PedraNoAr, MeshInstance3D> _pedras = [];
    private readonly List<PedraNoAr> _caidas = [];

    public void Atualizar(Colonia colonia, float mistura)
    {
        if (_pedras.Count == 0 && colonia.Pedras.Count == 0) return;
        foreach (var pedra in colonia.Pedras)
        {
            if (!_pedras.TryGetValue(pedra, out var visual))
            {
                _pedras.Add(pedra, visual = new MeshInstance3D { Mesh = VisualOco.Pedra(pedra.DeQuem, pedra.DeTipo) });
                AddChild(visual);
            }
            var depois = (mistura - 1f) * Colonia.DuracaoDoTick;
            var rumo = VisualColonia.ParaGodot(pedra.Para - pedra.De);
            var eixo = new Vector3(rumo.Z, 0, -rumo.X);
            visual.Transform = new Transform3D(new Basis(eixo.LengthSquared() < 1e-6f ? Vector3.Right : eixo.Normalized(), (pedra.Tempo + depois) * 7f), VisualColonia.ParaGodot(pedra.Em(depois)));
        }
        foreach (var pedra in _pedras.Keys) if (!Contem(colonia.Pedras, pedra)) _caidas.Add(pedra);
        foreach (var pedra in _caidas) if (_pedras.Remove(pedra, out var visual)) visual.QueueFree();
        _caidas.Clear();
    }

    private static bool Contem(IReadOnlyList<PedraNoAr> pedras, PedraNoAr procurada)
    {
        foreach (var pedra in pedras) if (pedra == procurada) return true;
        return false;
    }
}
