using System;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>Lista de tipos de trabalho. Clicar troca a prioridade; o botão direito volta uma.</summary>
public partial class PainelPrioridades : VBoxContainer
{
    private static readonly string[] Nomes = ["Construir", "Produzir", "Transportar", "Cavar e minerar", "Cortar árvores", "Colher fibra", "Plantar", "Colher batata"];

    private Colonia _colonia = null!;
    private Label _comida = null!;
    private double _espera;

    public void Iniciar(Colonia colonia)
    {
        _colonia = colonia;
        MouseFilter = MouseFilterEnum.Ignore;
        _comida = CriarRotulo("");
        CriarRotulo("Prioridades (clique para mudar)");

        foreach (var categoria in Enum.GetValues<Categoria>())
        {
            var botao = new Button
            {
                Name = categoria.ToString(),
                FocusMode = FocusModeEnum.None,
                Alignment = HorizontalAlignment.Left,
                CustomMinimumSize = new Vector2(230, 0),
                ButtonMask = MouseButtonMask.Left | MouseButtonMask.Right,
            };
            AddChild(botao);
            Mostrar(botao, categoria);
            botao.GuiInput += evento =>
            {
                if (evento is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } clique) return;
                var passo = clique.ButtonIndex == MouseButton.Left ? 1 : 3;
                _colonia.DefinirPrioridade(categoria, (Prioridade)(((int)_colonia.PrioridadeDe(categoria) + passo) % 4));
                Mostrar(botao, categoria);
            };
        }
    }

    public override void _Process(double delta)
    {
        _espera -= delta;
        if (_espera > 0) return;
        _espera = 0.5;
        var comida = _colonia.Comida;
        _comida.Text = $"Gelmos: {_colonia.Gelmos.Count}   Camas: {_colonia.Camas}   Batatas-geodo: {comida}";
        _comida.AddThemeColorOverride("font_color", new Color(comida < _colonia.Gelmos.Count ? "ffb347" : "f4ead6"));
    }

    private Label CriarRotulo(string texto)
    {
        var rotulo = new Label { Text = texto, MouseFilter = MouseFilterEnum.Ignore };
        rotulo.AddThemeFontSizeOverride("font_size", 16);
        rotulo.AddThemeColorOverride("font_outline_color", Colors.Black);
        rotulo.AddThemeConstantOverride("outline_size", 5);
        AddChild(rotulo);
        return rotulo;
    }

    private void Mostrar(Button botao, Categoria categoria)
    {
        var (texto, cor) = _colonia.PrioridadeDe(categoria) switch
        {
            Prioridade.Alta => ("alta", new Color("ffcf5a")),
            Prioridade.Normal => ("normal", new Color("f4ead6")),
            Prioridade.Baixa => ("baixa", new Color("a9b7c4")),
            _ => ("parado", new Color("f07a6a")),
        };
        botao.Text = $"{Nomes[(int)categoria]}: {texto}";
        foreach (var estado in (string[])["font_color", "font_hover_color", "font_pressed_color"]) botao.AddThemeColorOverride(estado, cor);
    }
}
