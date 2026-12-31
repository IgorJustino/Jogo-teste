using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>A colmeia e as abelhas dela, que vão e voltam das flores enquanto é dia. Fica no canto do posto.</summary>
public partial class VisualColmeia : Node3D
{
    // Uma visita, como na simulação: ida, um tempo em volta da flor, volta e descanso dentro da colmeia.
    private const float Volta = 12f, Chegou = 0.22f, Saiu = 0.68f, Entrou = 0.9f, AteOnde = 70f;

    private readonly MeshInstance3D _corpo = new() { Position = new Vector3(0.5f, 0f, 0.5f) };
    private readonly MultiMesh _abelhas = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = ModelosJardim.Abelha, InstanceCount = Colonia.LimiteDeAbelhas, VisibleInstanceCount = 0 };
    private readonly Vector3?[] _flores = new Vector3?[Colonia.LimiteDeAbelhas];
    private readonly float[] _momentos = new float[Colonia.LimiteDeAbelhas];
    private Celula? _arvore;
    private bool _desenhada;
    private float _espera, _tempo;

    public VisualColmeia()
    {
        AddChild(_corpo);
        // As abelhas saem do bloco da colmeia: a caixa fixa evita que sumam quando ele não está na tela.
        AddChild(new MultiMeshInstance3D { Multimesh = _abelhas, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-10, -10, -10), new Vector3(21, 21, 21)) });
        for (var i = 0; i < _momentos.Length; i++) _momentos[i] = i * 0.37f % 1f;
    }

    private Vector3 Porta => new(0.5f, _arvore is null ? 0.35f : 1.15f, 0.95f);

    public void Atualizar(Colonia colonia, Posto posto, float delta)
    {
        _espera -= delta;
        if (_espera <= 0f || !_desenhada)
        {
            _espera = 1f;
            var arvore = colonia.ArvoreDaColmeia(posto);
            if (!_desenhada || arvore != _arvore)
            {
                (_desenhada, _arvore) = (true, arvore);
                _corpo.Mesh = ModelosJardim.Colmeia(posto.Tipo, arvore is not null);
                _corpo.Rotation = Vector3.Up * (arvore is { } a ? Mathf.Atan2(a.Z - posto.Canto.Z, posto.Canto.X - a.X) : posto.Tipo.Colmeia!.Natural ? posto.Id * 1.7f % Mathf.Tau : 0f);
            }
        }

        var perto = GetViewport().GetCamera3D() is { } camera && camera.GlobalPosition.DistanceSquaredTo(GlobalPosition) < AteOnde * AteOnde;
        if (!perto)
        {
            _abelhas.VisibleInstanceCount = 0;
            return;
        }
        _tempo += delta;
        var voando = colonia.Voando(posto);
        var quantas = posto.Enxame?.Abelhas ?? 0;
        var vistas = 0;
        for (var i = 0; i < quantas; i++)
        {
            var antes = _momentos[i];
            // De noite ou sem flores, quem está fora volta e ninguém mais sai.
            if (!voando && _flores[i] is null) continue;
            var agora = antes + delta / Volta;
            if (agora >= 1f) (agora, _flores[i]) = (agora - 1f, null);
            _momentos[i] = agora;
            if (_flores[i] is null)
            {
                if (!voando || agora > Chegou || colonia.FlorDaAbelha(posto, i) is not { } flor) continue;
                var noVaso = colonia.VasoEm(flor) is not null;
                _flores[i] = VisualColonia.ParaGodot(flor.Centro) - GlobalPosition + Vector3.Up * (noVaso ? 0.85f : 0.6f);
            }
            if (agora > Entrou) continue;

            var alvo = _flores[i]!.Value;
            var caminho = agora < Chegou ? Mathf.SmoothStep(0f, 1f, agora / Chegou) : agora < Saiu ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (agora - Saiu) / (Entrou - Saiu));
            var onde = Lugar(caminho, _tempo);
            var rumo = Lugar(caminho + (agora < Chegou ? 0.02f : agora < Saiu ? 0f : -0.02f), _tempo + 0.05f) - onde;
            var giro = Mathf.Atan2(-rumo.Z, rumo.X);
            _abelhas.SetInstanceTransform(vistas++, new Transform3D(new Basis(Vector3.Up, giro), onde));

            Vector3 Lugar(float q, float t)
            {
                // No alto do arco no meio do caminho, e tremendo sempre um pouco.
                var solta = 0.06f + 0.16f * q;
                return Porta.Lerp(alvo, q) + new Vector3(Mathf.Sin(t * 2.3f + i * 2.1f) * solta, Mathf.Sin(q * Mathf.Pi) * 0.7f + Mathf.Sin(t * 5.1f + i) * 0.05f, Mathf.Cos(t * 1.9f + i * 1.3f) * solta);
            }
        }
        _abelhas.VisibleInstanceCount = vistas;
    }
}
