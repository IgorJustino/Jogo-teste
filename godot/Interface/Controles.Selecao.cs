using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Jogo;

// Sem ferramenta na mão, os dois botões escolhem Gelmos, no clique ou no retângulo, e o direito seguinte manda. O esquerdo
// no vazio solta a seleção; ele também abre o que está pronto e, num retângulo sem Gelmos, pega obras e construções.
public partial class Controles
{
    private const float ArrastoMinimo = 6f;

    private readonly Panel _retangulo = new() { Name = "Retangulo", Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
    private Panel _escolha = null!;
    private InputEventMouseButton? _esquerdo;
    private bool _arrastando, _arrastandoDireito;

    private readonly HashSet<Tarefa> _tarefasEscolhidas = [];
    private readonly HashSet<Posto> _postosEscolhidos = [];
    private readonly HashSet<Celula> _trilhosEscolhidos = [];
    private readonly HashSet<Ponte> _pontesEscolhidas = [];
    private string _escolhaMostrada = "";

    private void IniciarSelecao(CanvasLayer interfaceDoJogo)
    {
        _retangulo.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0.62f, 0.82f, 1f, 0.14f), BorderColor = new Color(0.8f, 0.92f, 1f, 0.95f), BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1 });
        interfaceDoJogo.AddChild(_retangulo);
        interfaceDoJogo.MoveChild(_retangulo, 0);
        _escolha = Estilo.Painel(interfaceDoJogo.GetNode<Control>("Ordens"), 660, 890, 600, 44);
        _escolha.Visible = false;
        _visual.ObrasEscolhidas = _tarefasEscolhidas;
    }

    /// <summary>Antes da interface: o botão pode ser solto em cima de um painel.</summary>
    private void Arrastar(Colonia colonia, InputEvent evento)
    {
        if (_esquerdo is not { } inicio) return;
        if (evento is InputEventMouseMotion movimento)
        {
            _arrastando |= movimento.Position.DistanceTo(inicio.Position) > ArrastoMinimo;
            if (!_arrastando) return;
            var area = Area(inicio.Position, movimento.Position);
            (_retangulo.Visible, _retangulo.Position, _retangulo.Size) = (true, area.Position, area.Size);
        }
        else if (evento is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } fim)
        {
            var arrastou = _arrastando;
            (_esquerdo, _arrastando, _retangulo.Visible) = (null, false, false);
            GetViewport().SetInputAsHandled();
            if (arrastou)
            {
                // Havendo Gelmos no retângulo, são eles; senão, as obras e construções.
                var area = Area(inicio.Position, fim.Position);
                if (GelmosNa(colonia, area).Any()) EscolherGelmos(colonia, area, inicio.ShiftPressed);
                else EscolherArea(colonia, area, inicio.ShiftPressed);
            }
            else if (GelmoSobOCursor(colonia, inicio.Position, PostoSobOCursor(colonia, inicio.Position)) is { } gelmo) EscolherGelmo(gelmo, inicio.ShiftPressed);
            else
            {
                // No vazio, ou noutra coisa, os Gelmos são soltos.
                if (!inicio.ShiftPressed) _visual.Selecionados.Clear();
                Selecionar(colonia, inicio);
                EscolherParaDesmontar(colonia, inicio.Position);
            }
        }

    }

    private static Rect2 Area(Vector2 a, Vector2 b) => new Rect2(a, b - a).Abs();

    /// <summary>O Gelmo em que o clique pegou, se não era a porta ou a bancada o que se queria.</summary>
    private Gelmo? GelmoSobOCursor(Colonia colonia, Vector2 tela, Posto? posto)
    {
        if (Apontar(colonia, tela).Gelmo is not { } gelmo) return null;
        // Quem está atrás de uma porta não rouba o clique dela; quem trabalha fica colado na bancada.
        var portaNaFrente = posto?.Tipo.Porta is not null &&
            Ocupa(posto).GetCenter().DistanceTo(_camera.GlobalPosition) < VisualColonia.ParaGodot(gelmo.Posicao).DistanceTo(_camera.GlobalPosition);
        var naBancada = posto is not null && JanelaBancada.Serve(posto) && !EmCima(gelmo, tela);
        return portaNaFrente || naBancada ? null : gelmo;
    }

    private void EscolherGelmo(Gelmo gelmo, bool somar)
    {
        LargarEscolha();
        _ficha.Fechar();
        _placa.Fechar();
        _janela.Fechar();
        Escolher(gelmo, somar);
    }

    private IEnumerable<Gelmo> GelmosNa(Colonia colonia, Rect2 area) =>
        colonia.Gelmos.Where(g => NaArea(area, VisualColonia.ParaGodot(g.Posicao) + Vector3.Up * 0.75f));

    /// <summary>O retângulo dos Gelmos.</summary>
    private void EscolherGelmos(Colonia colonia, Rect2 area, bool somar)
    {
        LargarEscolha();
        (_visual.ItemSelecionado, _colmeia) = (null, null);
        _ficha.Fechar();
        _placa.Fechar();
        _janela.Fechar();
        if (!somar) _visual.Selecionados.Clear();
        _visual.Selecionados.UnionWith(GelmosNa(colonia, area));
    }

    private void EscolherArea(Colonia colonia, Rect2 area, bool somar)
    {
        if (!somar) LargarEscolha();
        (_visual.ItemSelecionado, _colmeia) = (null, null);
        _ficha.Fechar();
        _placa.Fechar();
        _janela.Fechar();
        if (!somar) _visual.Selecionados.Clear();
        _tarefasEscolhidas.UnionWith(TarefasNa(colonia, area));
        _postosEscolhidos.UnionWith(PostosNa(colonia, area));
        _trilhosEscolhidos.UnionWith(colonia.Trilhos.Keys.Where(c => !Corte.Esconde(c.Y) && Dentro(VisualColonia.ParaGodot(c.Centro))));
        _pontesEscolhidas.UnionWith(colonia.Pontes.Where(p => Dentro((VisualColonia.ParaGodot(p.A.Centro) + VisualColonia.ParaGodot(p.B.Centro)) / 2f)));
        MostrarEscolha(colonia);

        bool Dentro(Vector3 ponto) => NaArea(area, ponto);
    }

    private bool NaArea(Rect2 area, Vector3 ponto) => !_camera.IsPositionBehind(ponto) && area.HasPoint(_camera.UnprojectPosition(ponto));

    private IEnumerable<Tarefa> TarefasNa(Colonia colonia, Rect2 area) =>
        colonia.Tarefas.Where(t => Desmarcavel(t) && !Corte.Esconde(t.Destino.Y) && NaArea(area, VisualColonia.ParaGodot(t.Destino.Centro) + Vector3.Up * 0.5f));

    private IEnumerable<Posto> PostosNa(Colonia colonia, Rect2 area) =>
        colonia.Postos.Where(p => Desmontavel(p) && !Corte.Esconde(p.Canto.Y) && ((p.Trecho ?? (IReadOnlyList<Celula>?)p.Ponte?.Celulas) is { } linha
            ? linha.Any(c => NaArea(area, VisualColonia.ParaGodot(c.Centro))) : NaArea(area, Ocupa(p).GetCenter())));

    // ---- Ctrl + botão direito: apagar o que ainda é projeto ----

    /// <summary>A obra ou marca debaixo do cursor. Falso se ali não há projeto.</summary>
    private bool ApagarProjeto(Colonia colonia, Vector2 tela)
    {
        var posto = PostoSobOCursor(colonia, tela) is { } achado ? achado.Principal ?? achado : null;
        if (posto is { Pronto: false } && Desmontavel(posto)) Apagar(colonia, [], [posto]);
        else if (ObraSobOCursor(colonia, tela) is { } obra && Desmarcavel(obra)) Apagar(colonia, [obra], []);
        else if (Apontar(colonia, tela).Item2 is { Recolher: true } monte) Desmarcar(colonia, [monte]);
        else return false;
        return true;
    }

    /// <summary>Todos os projetos da área. O que já está construído fica.</summary>
    private void ApagarProjetos(Colonia colonia, Rect2 area)
    {
        var montes = colonia.ParaRecolher().Where(i => !Corte.Esconde(i.Celula.Y) && NaArea(area, VisualColonia.ParaGodot(i.Celula.Centro))).ToList();
        Apagar(colonia, [.. TarefasNa(colonia, area)], [.. PostosNa(colonia, area).Where(p => !p.Pronto)]);
        if (montes.Count > 0) Desmarcar(colonia, montes);
    }

    private void Desmarcar(Colonia colonia, List<Item> montes)
    {
        foreach (var monte in montes) colonia.CancelarLimpeza(monte.Celula, monte.Celula);
        _aviso.Text = montes.Count == 1 ? "1 monte desmarcado" : $"Montes desmarcados: {montes.Count}";
        _sons.Confirmar();
    }

    private void Apagar(Colonia colonia, List<Tarefa> tarefas, List<Posto> postos)
    {
        LargarEscolha();
        foreach (var t in tarefas) if (colonia.Tarefas.Contains(t)) colonia.Cancelar(t);
        foreach (var p in postos) colonia.RemoverPosto(p);
        var total = tarefas.Count + postos.Count;
        _aviso.Text = total == 0 ? "Nenhum projeto na área" : total == 1 ? "1 projeto apagado" : $"{total} projetos apagados";
        if (total == 0) return;
        _ficha.Fechar();
        _sons.Confirmar();
        _setores.Atualizar();
    }

    private static bool Desmarcavel(Tarefa t) => t is { Dono: null, Automatica: false, Estado: not EstadoTarefa.Concluida, Setor: not null };
    private static bool Desmontavel(Posto p) => !p.Tipo.Fixo && p.Principal is null && p.Enxame is not { Abelhas: > 0 };

    /// <summary>Depois de um clique: o que está pronto debaixo dele ganha o botão de desmontar.</summary>
    private void EscolherParaDesmontar(Colonia colonia, Vector2 tela)
    {
        LargarEscolha();
        if (_visual.Selecionados.Count > 0 || _visual.ItemSelecionado is not null || _ficha.Visible) return;
        if (PostoSobOCursor(colonia, tela) is { } posto)
        {
            posto = posto.Principal ?? posto;
            if (posto.Pronto && Desmontavel(posto)) _postosEscolhidos.Add(posto);
        }
        else if (Apontar(colonia, tela).Celula is { } c && colonia.Trilhos.ContainsKey(c)) _trilhosEscolhidos.Add(c);
        else if (VisualPontes.NaTela(colonia, _camera, tela) is { } ponte) _pontesEscolhidas.Add(ponte);
        MostrarEscolha(colonia);
    }

    private void LargarEscolha()
    {
        _tarefasEscolhidas.Clear();
        _postosEscolhidos.Clear();
        _trilhosEscolhidos.Clear();
        _pontesEscolhidas.Clear();
        (_escolha.Visible, _escolhaMostrada) = (false, "");
    }

    /// <summary>Tira o que já foi feito enquanto a escolha estava na tela e refaz os botões se algo mudou.</summary>
    private void MostrarEscolha(Colonia colonia)
    {
        if (_tarefasEscolhidas.Count + _postosEscolhidos.Count + _trilhosEscolhidos.Count + _pontesEscolhidas.Count == 0)
        {
            (_escolha.Visible, _escolhaMostrada) = (false, "");
            return;
        }
        if (_tarefasEscolhidas.Count > 0) _tarefasEscolhidas.IntersectWith(colonia.Tarefas.Where(Desmarcavel));
        _postosEscolhidos.IntersectWith(colonia.Postos);
        _trilhosEscolhidos.IntersectWith(colonia.Trilhos.Keys);
        _pontesEscolhidas.IntersectWith(colonia.Pontes);

        var emObra = _tarefasEscolhidas.Count + _postosEscolhidos.Count(p => !p.Pronto);
        var prontos = _postosEscolhidos.Where(p => p.Pronto).ToList();
        var construcoes = prontos.Count + _trilhosEscolhidos.Count + _pontesEscolhidas.Count;
        var nome = construcoes == 1 && prontos.Count == 1 ? prontos[0].Tipo.Nome : construcoes == 1 && _pontesEscolhidas.Count == 1 ? "ponte" : construcoes == 1 ? "trilho" : $"{construcoes} construções";
        var chave = $"{emObra} {construcoes} {nome}";
        if (chave == _escolhaMostrada) return;
        _escolhaMostrada = chave;
        _escolha.Visible = emObra + construcoes > 0;
        Estilo.Esvaziar(_escolha);
        var x = 8f;
        var mudaveis = ObrasParaMudar;
        if (mudaveis.Count > 0)
        {
            x = Pecas.Botao(_escolha, "Mover", null, x, 8, () => PegarProjeto(colonia, Jeito.Mover, colonia.CopiarProjeto(ObrasParaMudar)), "Leva o que está marcado para outro lugar") + 6;
            x = Pecas.Botao(_escolha, "Copiar", null, x, 8, () => { CopiarEscolha(colonia); PegarProjeto(colonia, Jeito.Copiar, _copiado); }, "Põe cópias onde você clicar (Ctrl+C e Ctrl+V)") + 6;
            x = Pecas.Botao(_escolha, "Repetir", null, x, 8, () => PegarProjeto(colonia, Jeito.Repetir, colonia.CopiarProjeto(ObrasParaMudar)), "Amplia o projeto, repetindo o trecho até o cursor ou para cima") + 8;
        }
        if (emObra > 0) x = Pecas.Botao(_escolha, emObra == 1 ? "Desmarcar 1 obra" : $"Desmarcar {emObra} obras", "x", x, 8, () => Desmarcar(colonia), "Os Gelmos deixam de fazer isso (Delete)") + 8;
        if (construcoes > 0) x = Pecas.Botao(_escolha, "Desmontar " + nome, "lixo", x, 8, () => Desmontar(colonia), emObra > 0 ? "O material volta para o chão" : "O material volta para o chão (Delete)") + 8;
        (_escolha.Size, _escolha.Position) = (new Vector2(x, 44), new Vector2((1920 - x) / 2f, 890).Round());
    }

    private bool TemEscolha => _escolha.Visible;

    /// <summary>Delete: primeiro as obras marcadas; as construções prontas só vão quando não há obra na escolha.</summary>
    private void ApagarEscolha(Colonia colonia)
    {
        if (_tarefasEscolhidas.Count > 0 || _postosEscolhidos.Any(p => !p.Pronto)) Desmarcar(colonia);
        else Desmontar(colonia);
    }

    private void Desmarcar(Colonia colonia)
    {
        foreach (var t in _tarefasEscolhidas.ToList()) if (colonia.Tarefas.Contains(t)) colonia.Cancelar(t);
        foreach (var p in _postosEscolhidos.Where(p => !p.Pronto).ToList()) colonia.RemoverPosto(p);
        _tarefasEscolhidas.Clear();
        _postosEscolhidos.RemoveWhere(p => !p.Pronto);
        _sons.Confirmar();
        _setores.Atualizar();
        MostrarEscolha(colonia);
    }

    private void Desmontar(Colonia colonia)
    {
        foreach (var p in _postosEscolhidos.Where(p => p.Pronto).ToList()) colonia.RemoverPosto(p);
        foreach (var c in _trilhosEscolhidos.ToList()) colonia.RemoverTrilho(c);
        foreach (var p in _pontesEscolhidas.ToList()) colonia.RemoverPonte(p);
        _janela.Fechar();
        _sons.Confirmar();
        _postosEscolhidos.RemoveWhere(p => p.Pronto);
        _trilhosEscolhidos.Clear();
        _pontesEscolhidas.Clear();
        MostrarEscolha(colonia);
    }
}
