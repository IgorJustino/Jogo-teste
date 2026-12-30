using System;
using Godot;
using Simulacao.Salvamento;

namespace Jogo;

public sealed record EntradaSalvamento(string Caminho, CabecalhoSalvo Cabecalho);

/// <summary>Lista criada por código; leitura de arquivos acontece fora da interface.</summary>
public partial class PainelSalvamentos : CanvasLayer
{
    private readonly AcceptDialog _janela = new() { Title = "Salvamentos", MinSize = new Vector2I(740, 360) };
    private readonly VBoxContainer _lista = new();
    private readonly ConfirmationDialog _confirmacao = new() { Title = "Apagar salvamento" };
    private readonly Label _aviso = new() { CustomMinimumSize = new Vector2(480, 36), AutowrapMode = TextServer.AutowrapMode.WordSmart,
        HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
    private string? _apagar;
    private double _tempoDoAviso;
    public bool Aberto => _janela.Visible;

    public void Iniciar(Action<string> carregar, Action<string> apagar)
    {
        Layer = 20;
        AddChild(_janela);
        var rolagem = new ScrollContainer { CustomMinimumSize = new Vector2(720, 300) };
        _janela.AddChild(rolagem);
        _lista.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        rolagem.AddChild(_lista);
        _janela.GetOkButton().Text = "Fechar";
        // Dentro da lista: ela é exclusiva, e uma janela irmã não abriria por cima.
        _janela.AddChild(_confirmacao);
        _confirmacao.OkButtonText = "Apagar";
        _confirmacao.CancelButtonText = "Cancelar";
        _confirmacao.Confirmed += () => { if (_apagar is { } caminho) apagar(caminho); _apagar = null; };
        AddChild(_aviso);
        _aviso.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.Minsize, 280);
        _aviso.AddThemeColorOverride("font_outline_color", Colors.Black);
        _aviso.AddThemeConstantOverride("outline_size", 6);
        Carregar = carregar;
    }

    private Action<string> Carregar { get; set; } = null!;
    public void Abrir() { _janela.PopupCentered(); MostrarLista([]); }
    public void Fechar() => _janela.Hide();

    public void MostrarLista(EntradaSalvamento[] arquivos)
    {
        foreach (var filho in _lista.GetChildren()) { _lista.RemoveChild(filho); filho.QueueFree(); }
        if (arquivos.Length == 0) _lista.AddChild(new Label { Text = "Nenhum salvamento disponível.", CustomMinimumSize = new Vector2(440, 32) });
        foreach (var arquivo in arquivos)
        {
            var linha = new HBoxContainer();
            _lista.AddChild(linha);
            linha.AddChild(new Label { Text = arquivo.Cabecalho.Nome + "\n" + (arquivo.Cabecalho.Versao == 0 ? "Arquivo estragado ou de outra versão"
                    : $"Dia {arquivo.Cabecalho.Dia} · {arquivo.Cabecalho.Data.ToLocalTime():dd/MM/yyyy HH:mm:ss}"),
                CustomMinimumSize = new Vector2(470, 54), AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
            var carregar = new Button { Text = "Carregar" };
            carregar.Pressed += () => Carregar(arquivo.Caminho);
            linha.AddChild(carregar);
            var apagar = new Button { Text = "Apagar" };
            apagar.Pressed += () =>
            {
                _apagar = arquivo.Caminho;
                _confirmacao.DialogText = $"Apagar “{arquivo.Cabecalho.Nome}”, do dia {arquivo.Cabecalho.Dia}?";
                _confirmacao.PopupCentered();
            };
            linha.AddChild(apagar);
        }
    }

    public void Avisar(string texto)
    {
        _aviso.Text = texto;
        _aviso.Visible = true;
        _tempoDoAviso = 5;
    }

    public override void _Process(double delta)
    {
        if (_tempoDoAviso <= 0) return;
        _tempoDoAviso -= Relogio.Real;
        if (_tempoDoAviso <= 0) _aviso.Visible = false;
    }
}
