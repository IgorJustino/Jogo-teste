using System;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>A forja: as brasas, que avivam com o trabalho, a fumaça e a peça que toma forma em cima da bigorna.</summary>
public partial class VisualForja : Node3D
{
    // As medidas de ferramentas/oficina.py. O arquivo tem 2 unidades por bloco e a frente do posto fica em Y = -1.
    private static readonly System.Collections.Generic.Dictionary<string, Mesh> Pecas = ModelosArmazem.Abrir("forja").Malhas;
    private static readonly Transform3D NoPosto = new(Basis.FromScale(Vector3.One * ModelosArmazem.Escala), new Vector3(2.45f, 0f, 1.5f));
    /// <summary>O meio do tampo da bigorna, a partir do canto do posto.</summary>
    public static readonly Vector3 Bigorna = NoPosto * new Vector3(0.36f, 1.51f, -1.38f);
    private static readonly Vector3 Fogo = NoPosto * new Vector3(-2.35f, 1.6f, -1.86f), Chamine = NoPosto * new Vector3(-2.35f, 4.6f, -2.45f);

    private readonly Posto _posto;
    private readonly StandardMaterial3D _brasa = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
    private readonly OmniLight3D _luz = new() { LightColor = new Color("ff8a35"), OmniRange = 4.5f, Position = Fogo + new Vector3(0f, 0.25f, 0.3f) };
    private readonly CpuParticles3D _fumaca = VisualForno.CriarFumaca();
    private readonly PecaEmFeitura _peca;
    private float _calor = 0.4f, _tempo;

    /// <summary>Quem está forjando agora; o visual da colônia preenche a cada quadro.</summary>
    public Gelmo? Quem { get; set; }

    public VisualForja(Posto posto, Func<string, Mesh> modelo)
    {
        _posto = posto;
        AddChild(new MeshInstance3D { Mesh = Pecas["Corpo"], Transform = NoPosto });
        AddChild(new MeshInstance3D { Mesh = Pecas["Fogo"], Transform = NoPosto, MaterialOverride = _brasa, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _fumaca.Position = Chamine;
        _peca = new PecaEmFeitura(modelo, 1f) { Position = Bigorna };
        foreach (var no in (Node3D[])[_luz, _fumaca, _peca]) AddChild(no);
    }

    public void Atualizar(float delta)
    {
        _tempo += delta;
        // Sem trabalho as brasas ficam quase apagadas; o fogo aviva aos poucos.
        _calor = Mathf.MoveToward(_calor, Quem is null ? 0.4f : 1f, delta * 0.6f);
        var tremor = 0.95f + 0.05f * Mathf.Sin(_tempo * 7f + _posto.Id);
        _brasa.AlbedoColor = new Color(_calor * tremor, _calor * tremor, _calor * tremor);
        _luz.Visible = _calor > 0.45f;
        _luz.LightEnergy = 2f * (_calor - 0.4f) * tremor;
        _fumaca.Emitting = Quem is not null;

        _peca.Mostrar(Quem is null ? null : _posto.Receita.Sai, Quem is null ? 0f : Quem.Trabalho / _posto.Receita.Segundos);
        Quem = null;
    }
}
