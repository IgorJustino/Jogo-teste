using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>
/// O casulo em cima do posto: broto vazio, pequeno, maduro com o Gelmo dormindo e, por uns segundos, a flor aberta.
/// O arquivo casulo.glb é gerado por ferramentas/arvore.py, com a origem na base e a frente em +Z.
/// </summary>
public partial class VisualCasulo : Node3D
{
    /// <summary>Do canto do posto à base: no fundo, para sobrar a frente aos ingredientes.</summary>
    private static readonly Vector3 Base = new(1.5f, 0f, 0.62f);
    private const float SegundosAberto = 10f;
    // De mais longe que isto, o âmbar esconde o Gelmo de qualquer jeito.
    private const float AlcanceDoGelmo = 45f;

    private static readonly Dictionary<string, Mesh> Malhas = ModelosArmazem.Abrir("casulo").Malhas;
    private static readonly StandardMaterial3D Ambar = new()
    {
        AlbedoColor = new Color(1f, 0.52f, 0.12f, 0.45f),
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        EmissionEnabled = true,
        Emission = new Color("ff8a1f"),
        EmissionEnergyMultiplier = 0.25f,
        Roughness = 0.2f,
    };

    private readonly Colonia _colonia;
    private readonly Posto _posto;
    private readonly MeshInstance3D _casca = new();
    private readonly MeshInstance3D _gota = new() { MaterialOverride = Ambar, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private readonly MeshInstance3D _gelmo = new() { Mesh = Malhas["Dorminhoco"], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = AlcanceDoGelmo };
    private readonly MeshInstance3D _raiz = new() { Mesh = Malhas["Raiz"] };
    private readonly OmniLight3D _luz = new() { LightColor = new Color("ff9a45"), OmniRange = 5f };
    private string _estagio = "";
    private bool _crescia;
    private float _aberto;

    public VisualCasulo(Colonia colonia, Posto posto)
    {
        (_colonia, _posto, Position) = (colonia, posto, Base);
        foreach (var parte in (Node3D[])[_casca, _gota, _gelmo, _raiz, _luz]) AddChild(parte);
    }

    public void Atualizar(float tempo, float delta)
    {
        var cresce = _posto.Crescido is not null;
        // O posto continua aqui e não há mais ninguém crescendo: acabou de abrir.
        if (_crescia && !cresce) _aberto = SegundosAberto;
        _crescia = cresce;
        _aberto = cresce ? 0f : Mathf.Max(0f, _aberto - delta);

        var quanto = _posto.Crescimento;
        Mostrar(cresce ? quanto < 0.5f ? "Pequeno" : "Maduro" : _aberto > 0f ? "Aberto" : "Broto");
        // Cresce aos poucos dentro de cada estágio, para a troca de malha não dar um salto.
        var tamanho = _estagio switch { "Pequeno" => Mathf.Lerp(0.75f, 1.25f, quanto * 2f), "Maduro" => Mathf.Lerp(0.78f, 1f, quanto * 2f - 1f), _ => 1f };
        _casca.Scale = _gota.Scale = _gelmo.Scale = Vector3.One * tamanho;

        // Parado por falta do Coração, ele se apaga.
        _luz.Visible = cresce && _posto.Impedimento != Motivo.ArvoreSemSemente || _estagio == "Aberto";
        if (!_luz.Visible) return;
        _luz.Position = new Vector3(0f, _estagio == "Pequeno" ? 0.8f : 1.2f, 0.9f);
        _luz.LightEnergy = (_estagio == "Aberto" ? _aberto / SegundosAberto : 0.6f + 0.6f * quanto) * (1f + 0.25f * Mathf.Sin(tempo * 2.2f));
    }

    private void Mostrar(string estagio)
    {
        if (_estagio == estagio) return;
        _estagio = estagio;
        _casca.Mesh = Malhas[estagio];
        _gota.Mesh = Malhas.GetValueOrDefault(estagio + "Gota");
        _gelmo.Visible = estagio == "Maduro";
        // A raiz sai para o lado da árvore, que pode ter mudado de lugar. No modelo, ela sai para trás.
        var arvore = _colonia.Postos.FirstOrDefault(p => p.Tipo.Id == _posto.Tipo.Perto?.Posto);
        _raiz.Visible = arvore is not null;
        if (arvore is null) return;
        var (x, z) = _posto.NoMapa(Base.X, Base.Z);
        var rumo = new Vector2(arvore.Canto.X + arvore.Largura / 2f, arvore.Canto.Z + arvore.Profundidade / 2f) - new Vector2(x, z);
        // O casulo já chega girado pelo posto.
        _raiz.Rotation = new Vector3(0f, Mathf.Atan2(-rumo.X, -rumo.Y) - _posto.Giro * Mathf.Pi / 2f, 0f);
    }
}
