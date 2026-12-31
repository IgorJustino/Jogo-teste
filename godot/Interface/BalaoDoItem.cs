using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Em cima de cada Gelmo selecionado: o nome e, se carrega algo, o item e a quantidade.</summary>
public partial class BalaoDoItem : Control
{
    private const float AlturaDaCabeca = 1.95f, Lado = 28f, AlturaDoBalao = 36f, AlturaDoNome = 24f;

    private Camera3D _camera = null!;
    private CatalogoItens _itens = null!;
    private IReadOnlyCollection<Gelmo> _selecionados = [];

    public void Iniciar(Camera3D camera, CatalogoItens itens, IReadOnlyCollection<Gelmo> selecionados)
    {
        (_camera, _itens, _selecionados) = (camera, itens, selecionados);
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        var letra = Estilo.Tema.DefaultFont ?? ThemeDB.FallbackFont;
        foreach (var gelmo in _selecionados)
        {
            var cabeca = VisualColonia.ParaGodot(gelmo.Posicao) + Vector3.Up * AlturaDaCabeca;
            if (_camera.IsPositionBehind(cabeca) || Corte.Esconde(gelmo.Celula.Y)) continue;
            var pe = _camera.UnprojectPosition(cabeca).Round();

            var larguraDoNome = letra.GetStringSize(gelmo.Nome, HorizontalAlignment.Left, -1, 15).X + 18f;
            var nome = new Rect2(pe.X - larguraDoNome / 2f, pe.Y - AlturaDoNome, larguraDoNome, AlturaDoNome);
            Pilula(nome);
            DrawString(letra, nome.Position + new Vector2(9f, 17f), gelmo.Nome, HorizontalAlignment.Left, -1, 15, Estilo.Tinta);

            var (tipo, quantos) = gelmo.Item is { } item ? (item.Tipo, item.Quantidade) : (gelmo.TipoDeFlecha, gelmo.Flechas);
            if (tipo is null || quantos <= 0) continue;
            var numero = quantos.ToString();
            var largura = Lado + letra.GetStringSize(numero, HorizontalAlignment.Left, -1, 18).X + 22f;
            var caixa = new Rect2(pe.X - largura / 2f, nome.Position.Y - AlturaDoBalao - 4f, largura, AlturaDoBalao);
            Pilula(caixa);
            if (Estilo.Icone(tipo) is { } icone) DrawTextureRect(icone, new Rect2(caixa.Position + new Vector2(8f, (AlturaDoBalao - Lado) / 2f), Vector2.One * Lado), false);
            DrawString(letra, caixa.Position + new Vector2(Lado + 13f, 24f), numero, HorizontalAlignment.Left, -1, 18, Estilo.Tinta);
        }

        void Pilula(Rect2 onde)
        {
            var caixa = Estilo.Moldura(Estilo.Fundo, Estilo.Traco with { A = 0.75f }, 1);
            caixa.SetCornerRadiusAll((int)(onde.Size.Y / 2f));
            DrawStyleBox(caixa, onde);
        }
    }
}
