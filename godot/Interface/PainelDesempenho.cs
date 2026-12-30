using Godot;

namespace Jogo;

/// <summary>Mostra FPS e custo de desenho, atualizados duas vezes por segundo.</summary>
public partial class PainelDesempenho : Label
{
    private double _espera;

    public override void _Ready()
    {
        // Canto de baixo, longe do que o jogador lê o tempo todo.
        Position = new Vector2(10, 1052);
        AddThemeFontSizeOverride("font_size", 13);
    }

    public override void _Process(double delta)
    {
        _espera -= Relogio.Real;
        if (_espera > 0) return;
        _espera = 0.5;

        var triangulos = Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
        var chamadas = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        Text = $"{Engine.GetFramesPerSecond():0} FPS   {triangulos / 1000:0} mil triângulos, {chamadas:0} chamadas de desenho";
    }
}
