using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

// Peças de construção: o que vale para uma célula delas vale para a peça inteira.
public sealed partial class Colonia
{
    /// <summary>Põe uma peça pronta no mapa. Se não couber, nada muda e o motivo diz por quê.</summary>
    internal Motivo ColocarPeca(string forma, string material, Celula ancora, int rot = 0, bool espelho = false)
    {
        var peca = new Peca(_proximoId, _catalogos!.Formas[forma], _catalogos.Blocos.IndiceDe(material), ancora, rot, espelho);
        if (!Mundo.Cabe(peca)) return Motivo.NaoCabe;
        _proximoId++;
        Mundo.Colocar(peca);
        return Motivo.Nenhum;
    }

    /// <summary>Quanto cada bloco danificado já perdeu, de 0 a 1. Na peça, todas as células mostram o mesmo.</summary>
    public IEnumerable<(Celula Celula, float Dano)> Rachaduras()
    {
        foreach (var (c, dano) in _danos)
        {
            // Plantas também levam golpes, mas não racham.
            if (TipoEm(c) is not { } tipo) continue;
            var fracao = dano / (tipo.Dureza * ResistenciaPorDureza);
            if (Mundo.PecaEm(c) is not { } peca) yield return (c, fracao);
            else foreach (var parte in peca.Celulas) yield return (parte, fracao);
        }
    }

    /// <summary>As células que saem junto com esta: a peça toda, ou só ela.</summary>
    private IReadOnlyList<Celula> Conjunto(Celula c) => Mundo.PecaEm(c)?.Celulas ?? [c];

    /// <summary>A ordem de cavar marcada em qualquer parte do bloco ou da peça.</summary>
    private Tarefa? CavarEm(Celula c)
    {
        if (Mundo.PecaEm(c) is not { } peca) return _obras.GetValueOrDefault(c) is { Tipo: TipoTarefa.Cavar } cavar ? cavar : null;
        foreach (var parte in peca.Celulas)
            if (_obras.GetValueOrDefault(parte) is { Tipo: TipoTarefa.Cavar } daPeca) return daPeca;
        return null;
    }

    /// <summary>Tira do mapa o bloco, ou a peça inteira, e deixa o material no chão.</summary>
    private void Desmanchar(Celula c)
    {
        var bloco = Mundo.Obter(c.X, c.Y, c.Z);
        if (CavarEm(c) is { } cavar) Encerrar(cavar);
        foreach (var parte in Conjunto(c)) TirarPlanta(parte with { Y = parte.Y + 1 });
        var peca = Mundo.PecaEm(c);
        if (peca is null) Mundo.Definir(c.X, c.Y, c.Z, CatalogoBlocos.Ar);
        else Mundo.Tirar(peca);
        SoltarMaterial(bloco, c, peca?.Forma.Custo ?? 1);
    }
}
