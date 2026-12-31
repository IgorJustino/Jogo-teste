using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>O armeiro: cinco colunas, cada uma com lugar para um capacete, um escudo e uma espada, uma lança, um arco ou uma besta.</summary>
public partial class VisualArmeiro : Node3D
{
    // As medidas de ferramentas/oficina.py: o arquivo tem 2 unidades por bloco e a origem no meio do posto.
    private const int Colunas = 5;
    private static readonly Mesh Corpo = ModelosArmazem.Abrir("armeiro").Malhas["Corpo"];
    private static readonly Transform3D NoPosto = new(Basis.FromScale(Vector3.One * ModelosArmazem.Escala), new Vector3(1.5f, 0f, 0.5f));

    private readonly List<(Celula Celula, string Item, MultiMesh Lote)> _guardados = [];

    public VisualArmeiro(Posto posto)
    {
        AddChild(new MeshInstance3D { Mesh = Corpo, Transform = NoPosto });
        // Na frente do posto (+Z) fica o lado de fora de cada peça.
        foreach (var espada in (string[])["espada_cobre", "espada", "espada_liga"])
            Guardar(0, "base:" + espada, ModelosSoldado.Virada(espada, new Basis(Vector3.Forward, Mathf.Pi)), i => new Vector3(Coluna(i) + 0.57f, 0.62f, 0.7f));
        foreach (var lanca in (string[])["lanca", "lanca_liga"])
            Guardar(0, "base:" + lanca, ModelosSoldado.Virada(lanca, Basis.Identity), i => new Vector3(Coluna(i) + 0.57f, 0.1f, 0.7f));
        Guardar(0, "base:arco", ModelosArqueiro.EmPe, i => new Vector3(Coluna(i) + 0.5f, 1.72f, 0.72f));
        Guardar(0, "base:besta", ModelosArqueiro.BestaEmPe, i => new Vector3(Coluna(i), 1.2f + 0.5f * (i % 2), 0.62f - 0.2f * (i % 2)));
        foreach (var escudo in (string[])["escudo_cobre", "escudo", "escudo_liga", "escudo_grande"])
            Guardar(1, "base:" + escudo, ModelosSoldado.Virada(escudo, new Basis(Vector3.Up, Mathf.Pi / 2f)), i => new Vector3(Coluna(i), 0.52f, 0.36f + 0.06f * (i % 2)));
        foreach (var capacete in (string[])["capacete_cobre", "capacete", "capacete_liga", "capacete_chapeu", "capacete_lanca"])
            Guardar(2, "base:" + capacete, ModelosSoldado.Virada(capacete, new Basis(Vector3.Up, Mathf.Pi)), i => i % 2 == 1 ? new Vector3(Coluna(i), 3.12f, -0.2f) : new Vector3(Coluna(i), 2.42f, 0.45f));

        void Guardar(int celula, string item, Mesh malha, System.Func<int, Vector3> lugar)
        {
            var lote = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = malha, InstanceCount = Colunas, VisibleInstanceCount = 0 };
            for (var i = 0; i < Colunas; i++) lote.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * Tamanho), NoPosto * lugar(i)));
            _guardados.Add((posto.Canto with { X = posto.Canto.X + celula }, item, lote));
            AddChild(new MultiMeshInstance3D { Multimesh = lote });
        }
    }

    private const float Tamanho = 0.85f;

    private static float Coluna(int i) => -2.4f + 1.14f * i;

    public void Atualizar(Colonia colonia)
    {
        foreach (var (celula, tipo, lote) in _guardados)
        {
            var ha = colonia.ItemEm(celula) is { } item && item.Tipo == tipo ? Mathf.Min(Colunas, item.Quantidade) : 0;
            if (lote.VisibleInstanceCount != ha) lote.VisibleInstanceCount = ha;
        }
    }
}
