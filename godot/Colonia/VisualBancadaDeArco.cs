using System;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>A bancada do arqueiro, com o arco ou as flechas tomando forma em cima da mesa.</summary>
public partial class VisualBancadaDeArco : Node3D
{
    // As medidas de ferramentas/oficina.py: o arquivo tem 2 unidades por bloco e a mesa fica a 1,2 do chão.
    private static readonly Mesh Corpo = ModelosArmazem.Abrir("bancada_de_arco").Malhas["Corpo"];
    private static readonly Transform3D NoPosto = new(Basis.FromScale(Vector3.One * ModelosArmazem.Escala), new Vector3(1.5f, 0f, 1.5f));
    /// <summary>O meio do tampo, a partir do canto do posto.</summary>
    public static readonly Vector3 Mesa = NoPosto * new Vector3(0f, 1.21f, -1.55f);

    private readonly PecaEmFeitura _peca;

    /// <summary>Quem está trabalhando agora; o visual da colônia preenche a cada quadro.</summary>
    public Gelmo? Quem { get; set; }

    public VisualBancadaDeArco(Func<string, Mesh> modelo)
    {
        AddChild(new MeshInstance3D { Mesh = Corpo, Transform = NoPosto });
        AddChild(_peca = new PecaEmFeitura(modelo, 0f) { Position = Mesa });
    }

    public void Atualizar(Posto posto)
    {
        _peca.Mostrar(Quem is null ? null : posto.Receita.Sai, Quem is null ? 0f : Quem.Trabalho / posto.Receita.Segundos);
        Quem = null;
    }
}

/// <summary>A caixa de flechas: em pé, de ponta para baixo, uma no desenho para cada cinco guardadas.</summary>
public partial class VisualCaixaDeFlechas : Node3D
{
    private const int Cabem = 20;
    private readonly Celula _celula;
    private readonly MultiMesh _flechas = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = ModelosArqueiro.Flecha, InstanceCount = Cabem, VisibleInstanceCount = 0 };

    public VisualCaixaDeFlechas(Posto posto)
    {
        _celula = posto.Canto;
        AddChild(new MeshInstance3D { Mesh = ModelosArmazem.Caixote, Transform = new Transform3D(Basis.FromScale(Vector3.One * 0.5f), new Vector3(0.5f, 0f, 0.5f)) });
        for (var i = 0; i < Cabem; i++)
        {
            // Enche espalhado, e não uma fila de cada vez.
            var vaga = i * 7 % Cabem;
            var (x, z) = (vaga % 5 - 2, vaga / 5 - 1.5f);
            var giro = Basis.FromEuler(new Vector3(-Mathf.Pi / 2f + 0.07f * z, vaga * 1.3f, 0.05f * x)).Scaled(Vector3.One * ModelosArqueiro.Escala);
            _flechas.SetInstanceTransform(i, new Transform3D(giro, new Vector3(0.5f + x * 0.13f, 0.96f + 0.05f * (vaga * 3 % 4), 0.5f + z * 0.16f)));
        }
        AddChild(new MultiMeshInstance3D { Multimesh = _flechas });
    }

    public void Atualizar(Colonia colonia)
    {
        var ha = Mathf.Min(Cabem, ((colonia.ItemEm(_celula)?.Quantidade ?? 0) + 4) / 5);
        if (_flechas.VisibleInstanceCount != ha) _flechas.VisibleInstanceCount = ha;
    }
}
