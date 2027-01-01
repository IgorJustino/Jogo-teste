using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>Buracos e túneis já confirmados: a caixa limpa do desenho, com os degraus que vão ficar. Sem grade por bloco.</summary>
public partial class MoldesMarcados : Node3D
{
    private static readonly Color Beira = new("c4820f"), Ambar = new("f2b50f"), Apagada = new(1f, 1f, 1f, 0.6f);

    private readonly MeshInstance3D _volumes = Tracado.Peca(), _linhas = Tracado.Peca();
    private readonly MultiMeshInstance3D _escada = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private readonly List<(Setor Setor, bool Foco)> _moldes = [];
    private readonly List<Peca> _degraus = [];
    private int _nova, _assinatura;

    public void Iniciar(Mesh degrau)
    {
        (_volumes.MaterialOverride, _linhas.MaterialOverride) = (Tracado.Tinta(1f, 1), Tracado.Tinta(1f, 2));
        var tinta = Tracado.Tinta(1f, 1);
        (tinta.AlbedoColor, tinta.CullMode) = (new Color(1f, 0.78f, 0.25f, 0.28f), BaseMaterial3D.CullModeEnum.Back);
        _escada.MaterialOverride = tinta;
        _escada.Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = degrau };
        foreach (var peca in (Node3D[])[_volumes, _linhas, _escada]) AddChild(peca);
    }

    public void Comecar()
    {
        _moldes.Clear();
        _degraus.Clear();
        _nova = Corte.Altura.GetHashCode();
    }

    /// <summary>Uma ordem de cavar de um setor com desenho. Basta uma para o desenho aparecer.</summary>
    public void Marcar(Setor setor, Peca? degrau, bool foco)
    {
        if (degrau is not null)
        {
            _degraus.Add(degrau);
            _nova = System.HashCode.Combine(_nova, degrau.Ancora);
        }
        var i = _moldes.FindIndex(m => m.Setor == setor);
        if (i >= 0)
        {
            _moldes[i] = (setor, _moldes[i].Foco || foco);
            return;
        }
        _moldes.Add((setor, foco));
    }

    public void Terminar()
    {
        foreach (var (setor, foco) in _moldes) _nova = System.HashCode.Combine(_nova, setor.Molde, foco);
        if (_nova == _assinatura) return;
        _assinatura = _nova;

        _escada.Multimesh.InstanceCount = _degraus.Count;
        for (var i = 0; i < _degraus.Count; i++) _escada.Multimesh.SetInstanceTransform(i, VisualPecas.Lugar(_degraus[i]));

        _volumes.Visible = _linhas.Visible = _moldes.Count > 0;
        if (_moldes.Count == 0) return;
        Tracado volumes = new(), linhas = new();
        foreach (var (setor, foco) in _moldes)
        {
            var (beira, cor, cheio) = foco ? (Beira, Ambar, 0.16f) : (Apagada, Apagada, 0.06f);
            if (setor.Molde is Buraco b)
            {
                float x0 = b.Menor.X, x1 = b.Maior.X + 1, z0 = b.Menor.Z, z1 = b.Maior.Z + 1, y = b.Maior.Y + 0.04f, fundo = b.Menor.Y + 0.03f;
                Caixa(volumes, linhas, [new(x0, y, z0), new(x1, y, z0), new(x1, y, z1), new(x0, y, z1)], [new(x0, fundo, z0), new(x1, fundo, z0), new(x1, fundo, z1), new(x0, fundo, z1)], beira, cor, cheio);
            }
            else if (setor.Molde is Tunel tunel)
                foreach (var t in tunel.Trechos)
                {
                    Vector3[] a = FerramentaTunel.Quina(tunel, t, 0), z = FerramentaTunel.Quina(tunel, t, t.Comprimento);
                    Caixa(volumes, linhas, [a[3], a[2], z[2], z[3]], [a[0], a[1], z[1], z[0]], beira, cor, cheio);
                }
        }
        (_volumes.Mesh, _linhas.Mesh) = (volumes.Fechar(), linhas.Fechar());
    }

    private static void Caixa(Tracado volumes, Tracado linhas, Vector3[] cima, Vector3[] baixo, Color beira, Color cor, float cheio)
    {
        volumes.Quadro(cima[0], cima[1], cima[2], cima[3], cor with { A = cheio });
        for (var i = 0; i < 4; i++)
        {
            var j = (i + 1) % 4;
            volumes.Quadro(cima[i], cima[j], baixo[j], baixo[i], cor with { A = cheio * 0.35f });
            linhas.Barra(cima[i], cima[j], 0.18f, beira with { A = beira.A * 0.95f });
            linhas.Barra(baixo[i], baixo[j], 0.06f, cor with { A = cor.A * 0.8f });
            linhas.Barra(cima[i], baixo[i], 0.03f, Colors.White with { A = 0.3f });
        }
    }
}
