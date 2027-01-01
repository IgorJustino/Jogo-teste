using System;
using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>Tudo o que está marcado para cavar, numa malha só: sem faces entre vizinhos e com contorno na borda da área.</summary>
public partial class AreaDeCavar : MeshInstance3D
{
    // Um fio para fora do bloco, para não brigar com a face do terreno.
    private const float Folga = 0.012f;

    private static readonly (Vector3I Normal, Vector3I U, Vector3I V)[] Faces =
    [
        (new(1, 0, 0), new(0, 1, 0), new(0, 0, 1)), (new(-1, 0, 0), new(0, 0, 1), new(0, 1, 0)),
        (new(0, 1, 0), new(0, 0, 1), new(1, 0, 0)), (new(0, -1, 0), new(1, 0, 0), new(0, 0, 1)),
        (new(0, 0, 1), new(1, 0, 0), new(0, 1, 0)), (new(0, 0, -1), new(0, 1, 0), new(1, 0, 0)),
    ];

    private readonly Dictionary<Vector3I, Color> _marcadas = [];
    private readonly List<Vector3> _pontos = [];
    private readonly List<Color> _cores = [];
    private readonly List<Vector2> _uvs = [];
    private readonly List<float> _bordas = [];
    private readonly ArrayMesh _malha = new();
    private int _assinatura, _nova;

    public AreaDeCavar()
    {
        Mesh = _malha;
        CastShadow = ShadowCastingSetting.Off;
        var casca = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/cavar.gdshader") };
        MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/cavar_raiox.gdshader"), RenderPriority = -2, NextPass = casca };
    }

    public void Comecar()
    {
        _marcadas.Clear();
        _nova = Corte.Altura.GetHashCode();
    }

    public void Marcar(Celula c, Color cor)
    {
        // Acima do corte da visão por camadas, a marca some junto com o bloco.
        if (c.Y >= Corte.Altura) return;
        var lugar = new Vector3I(c.X, c.Y, c.Z);
        _marcadas[lugar] = cor;
        _nova = System.HashCode.Combine(_nova, lugar, cor);
    }

    /// <summary>A malha só é refeita quando as marcas mudam.</summary>
    public void Terminar()
    {
        if (_nova == _assinatura) return;
        _assinatura = _nova;
        _malha.ClearSurfaces();
        _pontos.Clear();
        _cores.Clear();
        _uvs.Clear();
        _bordas.Clear();
        foreach (var (c, cor) in _marcadas)
        foreach (var (n, u, v) in Faces)
        {
            if (_marcadas.ContainsKey(c + n)) continue;
            var origem = (Vector3)c + Vector3.One * 0.5f + (Vector3)n * (0.5f + Folga) - (Vector3)(u + v) * 0.5f;
            Span<float> lados = [Borda(c, -u, n), Borda(c, u, n), Borda(c, -v, n), Borda(c, v, n)];
            // Na ordem em que a Godot vê a face de frente.
            foreach (var (a, b) in (ReadOnlySpan<(float, float)>)[(0, 0), (0, 1), (1, 1), (0, 0), (1, 1), (1, 0)])
            {
                _pontos.Add(origem + (Vector3)u * a + (Vector3)v * b);
                _cores.Add(cor);
                _uvs.Add(new Vector2(a, b));
                foreach (var lado in lados) _bordas.Add(lado);
            }
        }
        if (_pontos.Count == 0) return;
        var dados = new Godot.Collections.Array();
        dados.Resize((int)Mesh.ArrayType.Max);
        dados[(int)Mesh.ArrayType.Vertex] = _pontos.ToArray();
        dados[(int)Mesh.ArrayType.Color] = _cores.ToArray();
        dados[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
        dados[(int)Mesh.ArrayType.Custom0] = _bordas.ToArray();
        var formato = (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
        _malha.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, dados, flags: formato);
    }

    // É borda quando a área acaba deste lado, ou quando a superfície vira um degrau para fora.
    private float Borda(Vector3I c, Vector3I lado, Vector3I normal) => !_marcadas.ContainsKey(c + lado) || _marcadas.ContainsKey(c + lado + normal) ? 1f : 0f;
}
