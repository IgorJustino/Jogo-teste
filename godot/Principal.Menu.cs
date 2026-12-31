using Godot;

namespace Jogo;

// Menu inicial, menu do Esc e saída da partida.
public partial class Principal
{
    // Verdadeiro ao abrir o jogo e ao voltar para o menu; carregar ou recomeçar entra direto no mapa.
    private static bool _comecarNoMenu = true;
    private readonly MenuDoJogo _menu = new() { Name = "Menu" };
    private readonly PainelDebug _painelDebug = new() { Name = "Debug" };
    private bool _salvarAntes;

    private void PrepararMenuInicial()
    {
        GetNode<CanvasLayer>("Interface").Visible = false;
        _camera.ProcessMode = ProcessModeEnum.Disabled;
    }

    public void AbrirMenu()
    {
        if (_salvamentos.Aberto || _invasao.Comemorando) return;
        _camera.ProcessMode = ProcessModeEnum.Disabled;
        _menu.Abrir();
    }

    public void AoFecharMenu()
    {
        GetNode<CanvasLayer>("Interface").Visible = true;
        _camera.ProcessMode = ProcessModeEnum.Inherit;
    }

    public void ContinuarUltimo()
    {
        if (_ultimoSalvamento is { } caminho) CarregarSalvamento(caminho);
    }

    /// <summary>Sai da partida, para o menu inicial ou para fora do jogo. Uma gravação em andamento termina antes.</summary>
    public void Deixar(bool paraOMenu)
    {
        if (_disco is null)
        {
            _comecarNoMenu = paraOMenu;
            if (paraOMenu) GetTree().ReloadCurrentScene();
            else GetTree().Quit();
            return;
        }
        (_comecarNoMenu, _recomecarDepois, _fecharDepois) = (paraOMenu, paraOMenu, !paraOMenu);
        _salvamentos.Avisar("Concluindo a gravação antes de sair…");
    }

    public void SalvarEDeixar(bool paraOMenu)
    {
        if (Ocupado()) return;
        SolicitarSalvar(false);
        _salvarAntes = _disco is not null;
        Deixar(paraOMenu);
    }
}
