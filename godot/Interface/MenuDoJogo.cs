using System;
using Godot;

namespace Jogo;

/// <summary>
/// O menu inicial, por cima do mundo ainda parado, e o menu do Esc, que pausa a partida.
/// As telas são montadas na hora; as ações ficam no Principal.
/// </summary>
public partial class MenuDoJogo : CanvasLayer
{
    private const float Largura = 340, Altura = 40, Passo = 46;

    private readonly ColorRect _fundo = new() { MouseFilter = Control.MouseFilterEnum.Stop };
    private Principal _jogo = null!;
    private Sons _sons = null!;
    private Action _ajuda = null!;
    private int _velocidadeAntes = 1;
    private bool _perguntando;

    /// <summary>O menu inicial, ainda sem partida em andamento.</summary>
    public bool Inicial { get; private set; }
    public bool Aberto => Visible;

    public void Iniciar(Principal jogo, Sons sons, Action ajuda, bool inicial)
    {
        (_jogo, _sons, _ajuda, Inicial) = (jogo, sons, ajuda, inicial);
        // Acima da interface e abaixo da lista de salvamentos.
        Layer = 10;
        AddChild(_fundo);
        _fundo.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Visible = inicial;
        if (inicial) MostrarInicial();
    }

    public void Abrir()
    {
        if (Visible) return;
        _velocidadeAntes = _jogo.Velocidade;
        _jogo.Velocidade = 0;
        Visible = true;
        MostrarPausa();
    }

    public void Fechar()
    {
        if (!Visible) return;
        Visible = false;
        if (Inicial) Inicial = false;
        else _jogo.Velocidade = _velocidadeAntes;
        _jogo.AoFecharMenu();
    }

    /// <summary>Esc com o menu aberto: volta da pergunta ou continua a partida. O menu inicial não fecha assim.</summary>
    public void Voltar()
    {
        if (Inicial) return;
        if (_perguntando) MostrarPausa();
        else Fechar();
    }

    /// <summary>A lista de salvamentos chegou do disco: "Continuar" pode ter passado a existir.</summary>
    public void Atualizar()
    {
        if (Visible && Inicial) MostrarInicial();
    }

    // ---- Telas ----

    private void MostrarInicial()
    {
        Limpar(new Color(0.09f, 0.07f, 0.055f, 0.35f));
        const float x = 150;
        var faixa = _fundo.Em(new ColorRect { Color = new Color(0.09f, 0.07f, 0.055f, 0.72f), MouseFilter = Control.MouseFilterEnum.Ignore }, x - 50, 0, Largura + 100, 1080);
        foreach (var lado in (float[])[0, Largura + 99]) faixa.Em(new ColorRect { Color = Estilo.Traco with { A = 0.5f }, MouseFilter = Control.MouseFilterEnum.Ignore }, lado, 0, 1, 1080);
        Estilo.Figura(_fundo, Estilo.Icone("posto_coracao"), x + Largura / 2 - 60, 190, 120);
        Estilo.Texto(_fundo, "Pedravento", x, 316, Largura, 76, 58, lado: HorizontalAlignment.Center);

        var y = 440f;
        var ultimo = _jogo.UltimoSalvamento;
        if (ultimo is not null)
        {
            Opcao(_fundo, "Continuar", x, ref y, _jogo.ContinuarUltimo, true);
            Estilo.Texto(_fundo, $"dia {ultimo.Cabecalho.Dia}, salvo em {ultimo.Cabecalho.Data.ToLocalTime():dd/MM} às {ultimo.Cabecalho.Data.ToLocalTime():HH:mm}", x, y - 8, Largura, 20, 14, Estilo.Fraca, HorizontalAlignment.Center);
            y += 24;
        }
        Opcao(_fundo, "Novo mundo", x, ref y, Fechar, ultimo is null);
        Opcao(_fundo, "Abrir partida salva", x, ref y, _jogo.MostrarSalvamentos);
        y += 16;
        Ajustes(_fundo, x, ref y);
        y += 16;
        Opcao(_fundo, "Sair", x, ref y, () => _jogo.Deixar(false));
    }

    private void MostrarPausa()
    {
        var caixa = Caixa(Passo * 10 + 32, "Jogo pausado");
        var y = 58f;
        Opcao(caixa, "Continuar", 30, ref y, Fechar, true);
        Opcao(caixa, "Salvar", 30, ref y, _jogo.SalvarAgora);
        Opcao(caixa, "Abrir partida salva", 30, ref y, _jogo.MostrarSalvamentos);
        Ajustes(caixa, 30, ref y);
        Opcao(caixa, "Ajuda e teclas", 30, ref y, () => { Fechar(); _ajuda(); });
        Alternavel(caixa, 30, ref y, () => _jogo.Debug ? "Modo debug: ligado" : "Modo debug: desligado", () => _jogo.Debug = !_jogo.Debug, () => _jogo.Debug,
            "Criar inimigos e Gelmos onde clicar e construir na hora");
        Opcao(caixa, "Voltar ao menu inicial", 30, ref y, () => Perguntar(true));
        Opcao(caixa, "Sair do jogo", 30, ref y, () => Perguntar(false));
    }

    private void Perguntar(bool paraOMenu)
    {
        var caixa = Caixa(Passo * 3 + 96, paraOMenu ? "Voltar ao menu inicial?" : "Sair do jogo?");
        _perguntando = true;
        Estilo.Texto(caixa, "O que não foi salvo se perde.", 30, 48, Largura, 28, 16, Estilo.Fraca, HorizontalAlignment.Center);
        var y = 90f;
        Opcao(caixa, "Salvar e sair", 30, ref y, () => _jogo.SalvarEDeixar(paraOMenu), true);
        Opcao(caixa, "Sair sem salvar", 30, ref y, () => _jogo.Deixar(paraOMenu));
        Opcao(caixa, "Cancelar", 30, ref y, MostrarPausa);
    }

    // ---- Peças ----

    private void Limpar(Color fundo)
    {
        Estilo.Esvaziar(_fundo);
        _fundo.Color = fundo;
        _perguntando = false;
    }

    private Panel Caixa(float altura, string titulo)
    {
        Limpar(new Color(0.05f, 0.04f, 0.03f, 0.5f));
        var caixa = Estilo.Painel(_fundo, (1920 - Largura - 60) / 2, (1080 - altura) / 2, Largura + 60, altura);
        Estilo.Texto(caixa, titulo, 0, 12, Largura + 60, 36, 24, lado: HorizontalAlignment.Center);
        return caixa;
    }

    private void Ajustes(Control pai, float x, ref float y)
    {
        Alternavel(pai, x, ref y, () => _sons.Volume == 0 ? "Som: desligado" : $"Som: {_sons.Volume}%", _sons.TrocarVolume);
        Alternavel(pai, x, ref y, () => _jogo.Sombras ? "Sombras: sim" : "Sombras: não", _jogo.TrocarSombras, dica: "Desligar deixa o jogo mais leve");
    }

    private static void Alternavel(Control pai, float x, ref float y, Func<string> texto, Action trocar, Func<bool>? ligado = null, string dica = "")
    {
        Button botao = null!;
        void Escrever()
        {
            botao.Text = texto();
            if (ligado is not null) Pintar(botao, ligado());
        }
        botao = Opcao(pai, "", x, ref y, () => { trocar(); Escrever(); }, dica: dica);
        Escrever();
    }

    private static Button Opcao(Control pai, string texto, float x, ref float y, Action acao, bool principal = false, string dica = "")
    {
        var botao = Estilo.Botao(pai, texto, x, y, Largura, Altura, acao, dica);
        botao.AddThemeFontSizeOverride("font_size", 18);
        Pintar(botao, principal);
        y += Passo;
        return botao;
    }

    private static void Pintar(Button botao, bool destaque) =>
        Estilo.Pintar(botao, destaque ? new Color("8a5118") : new Color("4a3628"), destaque ? Estilo.Laranja : Estilo.Traco with { A = 0.6f });
}
