using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Paredes e pisos finos de pé. Eles ficam fora da grade de blocos, então não entram na malha do terreno.</summary>
public partial class VisualFinas : Node3D
{
    private Colonia _colonia = null!;
    private CatalogoBlocos _blocos = null!;
    private int _versao = -1, _corte = -1;
    private readonly Dictionary<TipoForma, MultiMeshInstance3D> _lotes = [];

    public void Iniciar(Colonia colonia, CatalogoBlocos blocos) => (_colonia, _blocos) = (colonia, blocos);

    public override void _Process(double delta)
    {
        if (_colonia is null || VisualPecas.DoTerreno is not { } material) return;
        var mundo = _colonia.Mundo;
        if (_versao == mundo.VersaoDasFinas && _corte == Corte.Versao) return;
        (_versao, _corte) = (mundo.VersaoDasFinas, Corte.Versao);
        foreach (var lote in _lotes.Values) lote.Multimesh.InstanceCount = 0;
        foreach (var grupo in mundo.Finas.Values.Where(p => !Corte.Esconde(p.Ancora.Y)).GroupBy(p => p.Forma))
        {
            if (!_lotes.TryGetValue(grupo.Key, out var lote))
            {
                lote = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = VisualPecas.Modelo(_blocos, grupo.Key) } };
                AddChild(_lotes[grupo.Key] = lote);
            }
            lote.MaterialOverride = material;
            var pecas = grupo.ToArray();
            lote.Multimesh.InstanceCount = pecas.Length;
            for (var i = 0; i < pecas.Length; i++) lote.Multimesh.SetInstanceTransform(i, VisualPecas.Lugar(pecas[i]));
        }
    }
}
