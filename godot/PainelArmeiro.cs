using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Encomendas da bancada: cada mais entra no fim da fila; menos retira a última peça ainda pendente.</summary>
public partial class PainelArmeiro : PopupPanel
{
    private Colonia _colonia = null!;
    private CatalogoItens _itens = null!;
    private Posto? _posto;
    private readonly VBoxContainer _coluna = new();
    private Label[] _quantidades = [];
    private Label _fila = null!;
    private Label _motivo = null!;
    private double _espera;

    public void Iniciar(Colonia colonia, CatalogoItens itens)
    {
        (_colonia, _itens) = (colonia, itens);
        AddChild(_coluna);
    }

    public void Mostrar(Posto posto, Vector2 tela)
    {
        _posto = posto;
        // Retira imediatamente da organização; QueueFree sozinho ainda deixa os filhos no leiaute deste quadro.
        foreach (var filho in _coluna.GetChildren())
        {
            _coluna.RemoveChild(filho);
            filho.QueueFree();
        }
        var cabecalho = new HBoxContainer();
        _coluna.AddChild(cabecalho);
        cabecalho.AddChild(new Label { Text = "Bancada do armeiro", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var fechar = new Button { Text = "Fechar", FocusMode = Control.FocusModeEnum.None };
        fechar.Pressed += Hide;
        cabecalho.AddChild(fechar);
        _quantidades = new Label[posto.Tipo.Opcoes.Count];
        for (var i = 0; i < posto.Tipo.Opcoes.Count; i++)
        {
            var qual = i;
            var receita = posto.Tipo.Opcoes[i];
            var linha = new HBoxContainer();
            _coluna.AddChild(linha);
            var custo = string.Join(" + ", receita.Entra.Select(e => $"{e.Value} {_itens[e.Key].Nome}"));
            linha.AddChild(new Label { Text = $"{_itens[receita.Sai!].Nome}\n{custo}, {receita.Segundos:0} s", CustomMinimumSize = new Vector2(360, 0) });
            var menos = new Button { Text = "−", TooltipText = "Cancelar uma peça do último pedido deste tipo", FocusMode = Control.FocusModeEnum.None };
            menos.Pressed += () =>
            {
                if (posto.Encomendas.LastOrDefault(p => p.Receita == qual) is { } pedido) _colonia.CancelarEncomenda(posto, pedido, 1);
                Atualizar();
            };
            linha.AddChild(menos);
            var quantidade = new Label { CustomMinimumSize = new Vector2(45, 0), HorizontalAlignment = HorizontalAlignment.Center };
            linha.AddChild(quantidade);
            _quantidades[i] = quantidade;
            var mais = new Button { Text = "+", TooltipText = "Encomendar uma peça no fim da fila", FocusMode = Control.FocusModeEnum.None };
            mais.Pressed += () =>
            {
                if (_colonia.Postos.Contains(posto)) _colonia.Encomendar(posto, qual);
                Atualizar();
            };
            linha.AddChild(mais);
        }
        _motivo = new Label();
        _coluna.AddChild(_motivo);
        _coluna.AddChild(new Label { Text = "Fila (inclui a peça em produção):" });
        var rolagem = new ScrollContainer { CustomMinimumSize = new Vector2(530, 100), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _coluna.AddChild(rolagem);
        _fila = new Label { CustomMinimumSize = new Vector2(505, 0), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        rolagem.AddChild(_fila);
        Atualizar();
        ResetSize();
        Popup(new Rect2I((Vector2I)tela, Vector2I.Zero));
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _espera -= delta;
        if (_espera > 0) return;
        _espera = 0.25;
        Atualizar();
    }

    private void Atualizar()
    {
        if (_posto is not { } posto || !_colonia.Postos.Contains(posto))
        {
            Hide();
            return;
        }
        for (var i = 0; i < _quantidades.Length; i++) _quantidades[i].Text = posto.Encomendas.Where(p => p.Receita == i).Sum(p => p.Restante).ToString();
        _fila.Text = posto.Encomendas.Count == 0 ? "Sem encomendas" : string.Join(" → ", posto.Encomendas.Select(p => $"{p.Restante} {_itens[posto.Tipo.Opcoes[p.Receita].Sai!].Nome}"));
        _motivo.Text = !posto.Pronto ? "Montando a bancada" : posto.Impedimento != Motivo.Nenhum ? posto.Impedimento.Texto()
            : posto.Falta is { } falta ? $"Falta {_itens[falta.Tipo].Nome} ({falta.Quantidade})" : posto.EmUso ? "Produzindo" : posto.Encomendas.Count == 0 ? "Aguardando encomenda" : "Aguardando Gelmo";
    }
}
