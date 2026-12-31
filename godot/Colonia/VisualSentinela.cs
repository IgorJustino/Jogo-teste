using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>
/// A sentinela de cristal, de sentinela.glb (ferramentas/sentinela.py). As lascas do tronco mostram a carga; sem nenhuma, o cristal apaga
/// e as folhas secam. No tiro, o cristal clareia e a faísca sai dele: o tronco não se mexe.
/// </summary>
public partial class VisualSentinela : Node3D
{
    private const float Repouso = 0.45f, Clarao = 2.6f, Dura = 0.35f;
    private static readonly Dictionary<string, Mesh> Malhas = ModelosArmazem.Abrir("sentinela").Malhas;
    private static readonly Shader Brilho = GD.Load<Shader>("res://Shaders/brilho.gdshader");
    private static readonly ShaderMaterial Aceso = Material(Repouso), Apagado = Material(0f);

    /// <summary>O tiro: um cristal fino e claro, com a ponta para -Z.</summary>
    public static Mesh Faisca { get; } = CriarFaisca();

    // Só o cristal de cada uma tem material próprio, porque cada uma clareia na sua vez.
    private readonly ShaderMaterial _brilho = Material(Repouso);
    private readonly MeshInstance3D _folhas, _cristal;
    private readonly MeshInstance3D[] _lascas;
    private int _carga = -1;

    public VisualSentinela()
    {
        Position = new Vector3(0.5f, 0f, 0.5f);
        Por("Corpo");
        (_folhas, _cristal) = (Por("Folhas"), Por("Cristal"));
        _lascas = new MeshInstance3D[4];
        for (var i = 0; i < _lascas.Length; i++)
        {
            _lascas[i] = Por($"Lasca{i}");
            _lascas[i].CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    /// <param name="desdeOTiro">Segundos de jogo desde o último tiro.</param>
    public void Atualizar(Posto posto, float desdeOTiro, float tempo)
    {
        // Um mod pode mudar quantas lascas cabem: o tronco mostra a proporção.
        var carga = Mathf.CeilToInt(_lascas.Length * posto.Lascas.Count / (float)posto.Tipo.Sentinela!.Carga);
        if (carga != _carga) Mostrar(_carga = carga);
        if (carga == 0) return;
        var clarao = Mathf.Clamp(1f - desdeOTiro / Dura, 0f, 1f);
        _brilho.SetShaderParameter("forca", Repouso + 0.12f * Mathf.Sin(tempo * 1.6f + posto.Id) + Clarao * clarao * clarao);
    }

    private void Mostrar(int carga)
    {
        _folhas.Mesh = Malhas[carga > 0 ? "Folhas" : "FolhasSecas"];
        (_cristal.Mesh, _cristal.MaterialOverride) = carga > 0 ? (Malhas["Cristal"], _brilho) : (Malhas["CristalApagado"], Apagado);
        for (var i = 0; i < _lascas.Length; i++)
            (_lascas[i].Mesh, _lascas[i].MaterialOverride) = i < carga ? (Malhas[$"Lasca{i}"], Aceso) : (Malhas[$"Lasca{i}Apagada"], Apagado);
    }

    private MeshInstance3D Por(string malha)
    {
        var parte = new MeshInstance3D { Mesh = Malhas[malha] };
        AddChild(parte);
        return parte;
    }

    private static ShaderMaterial Material(float forca)
    {
        var m = new ShaderMaterial { Shader = Brilho };
        m.SetShaderParameter("forca", forca);
        return m;
    }

    private static ArrayMesh CriarFaisca()
    {
        const float grossa = 0.09f, frente = 0.2f, atras = 0.65f;
        var (ferramenta, ponta, cauda) = (new SurfaceTool(), new Vector3(0, 0, -frente), new Vector3(0, 0, atras));
        ferramenta.Begin(Mesh.PrimitiveType.Triangles);
        for (var i = 0; i < 4; i++)
        {
            Vector3 Volta(int k) => new(Mathf.Cos(k * Mathf.Pi / 2f) * grossa, Mathf.Sin(k * Mathf.Pi / 2f) * grossa, 0f);
            foreach (var (fim, cor) in new[] { (ponta, new Color("cdf5ff")), (cauda, new Color("1c93d8")) })
            {
                ferramenta.SetColor(new Color("58d2ff"));
                ferramenta.AddVertex(Volta(i));
                ferramenta.SetColor(new Color("58d2ff"));
                ferramenta.AddVertex(Volta(i + 1));
                ferramenta.SetColor(cor);
                ferramenta.AddVertex(fim);
            }
        }
        ferramenta.GenerateNormals();
        ferramenta.SetMaterial(Material(1f));
        return ferramenta.Commit();
    }
}
