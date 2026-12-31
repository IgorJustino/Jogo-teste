using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Painel do modo debug: escolhe o que o clique no mapa cria, liga a construção na hora e adianta o dia.</summary>
public partial class PainelDebug : Control
{
    private const float Largura = 204, Passo = 32;

    private readonly List<(string Ordem, Button Botao)> _criar = [];
    private Colonia _colonia = null!;
    private Controles _controles = null!;
    private string? _mostrada;

    public void Iniciar(Colonia colonia, Catalogos catalogos, Controles controles)
    {
        (_colonia, _controles, Visible, MouseFilter) = (colonia, controles, false, MouseFilterEnum.Ignore);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        // Um botão por inimigo do catálogo: os que vierem depois, inclusive de mods, aparecem sozinhos.
        var caixa = Estilo.Painel(this, 8, 380, Largura, 78 + Passo * (catalogos.Inimigos.Count + 3 + Colonia.Soldados.Count));
        Estilo.Texto(caixa, "Modo debug", 0, 4, Largura, 26, 16, Estilo.Laranja, HorizontalAlignment.Center);
        Estilo.Texto(caixa, "clique no mapa para criar", 0, 28, Largura, 20, 13, Estilo.Fraca, HorizontalAlignment.Center);
        var y = 52f;
        foreach (var tipo in catalogos.Inimigos.Values) Criador(tipo.Id, tipo.Nome);
        Criador(Controles.CriarGelmo, "Gelmo");
        foreach (var soldado in Colonia.Soldados.Keys) Criador(soldado, soldado);
        y += 10;
        Button obras = null!;
        void Escrever()
        {
            obras.Text = _colonia.ConstrucaoInstantanea ? "Construir na hora: sim" : "Construir na hora: não";
            Destacar(obras, _colonia.ConstrucaoInstantanea);
        }
        obras = Estilo.Botao(caixa, "", 8, y, Largura - 16, 28, () => { _colonia.ConstrucaoInstantanea = !_colonia.ConstrucaoInstantanea; Escrever(); },
            "Blocos, peças, postos e pontes marcados ficam prontos sem material");
        Escrever();
        y += Passo;
        Estilo.Botao(caixa, "Ir para o entardecer", 8, y, Largura - 16, 28, _colonia.PularParaProximoEntardecer, "Adianta o dia até a próxima invasão (F10)");
        VisibilityChanged += () => { if (IsInsideTree()) Escrever(); };

        void Criador(string id, string nome)
        {
            var ordem = "criar:" + id;
            _criar.Add((ordem, Estilo.Botao(caixa, char.ToUpper(nome[0]) + nome[1..], 8, y, Largura - 16, 28, () => _controles.Ordenar(ordem), "Escolha e clique no chão. De novo guarda")));
            y += Passo;
        }
    }

    private static void Destacar(Button botao, bool ligado) =>
        Estilo.Pintar(botao, ligado ? new Color("8a5118") : new Color("4a3628"), ligado ? Estilo.Laranja : Estilo.Traco);

    public override void _Process(double delta)
    {
        if (!Visible || _mostrada == _controles.Ordem) return;
        _mostrada = _controles.Ordem;
        foreach (var (ordem, botao) in _criar) Destacar(botao, ordem == _mostrada);
    }
}
