using Godot;

namespace Jogo;

/// <summary>Mostra FPS e custo de desenho, atualizados duas vezes por segundo.</summary>
public partial class PainelDesempenho : Label
{
    private double _espera;

    public override void _Process(double delta)
    {
        _espera -= delta;
        if (_espera > 0) return;
        _espera = 0.5;

        var triangulos = Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
        var chamadas = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        Text = $"{Engine.GetFramesPerSecond():0} FPS\n{triangulos / 1000:0} mil triângulos, {chamadas:0} chamadas de desenho";
    }
}
