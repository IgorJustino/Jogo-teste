using System.Collections.Generic;
using Godot;

namespace Jogo;

public partial class BonecoGelmo
{
    private static Dictionary<string, Mesh>? _aparencias;

    public int IdDoGelmo { get; init; }

    // Com capacete o cabelo some, para não atravessar o metal.
    private readonly List<MeshInstance3D> _cabelos = [];

    private static Dictionary<string, Mesh> CarregarAparencias()
    {
        var cena = GD.Load<PackedScene>("res://modelos/gelmo_aparencias.glb").Instantiate<Node3D>();
        var malhas = new Dictionary<string, Mesh>();
        foreach (var filho in cena.FindChildren("*", "MeshInstance3D", true, false))
            if (filho is MeshInstance3D malha)
                malhas.Add(malha.Name.ToString(), malha.Mesh);
        cena.Free();
        return malhas;
    }

    private void MontarAparencia(Basis escala)
    {
        _aparencias ??= CarregarAparencias();
        // O ID já sobrevive ao salvamento. O multiplicador é coprimo com 240,
        // então cada combinação aparece uma vez a cada 240 IDs consecutivos.
        var combinacao = (int)((uint)IdDoGelmo * 73UL % 240);
        var cabelo = combinacao % 8;
        var barba = combinacao / 8 % 3;
        var bigode = combinacao / 24;
        foreach (var (nome, osso) in ((string, string)[])[
            ($"Cabelo_{cabelo}", "cabeca"), ($"Barba_{barba}", "barba"), ($"Bigode_{bigode}", "cabeca")])
        {
            // O cabelo careca é a única peça ausente no catálogo. A barba continua equipada.
            if (!_aparencias.TryGetValue(nome, out var malha)) continue;
            var perto = Prender(osso, malha, Solido, Transform3D.Identity);
            perto.Name = nome;
            var longe = new MeshInstance3D { Mesh = malha, MaterialOverride = Solido, Transform = new Transform3D(escala, Vector3.Zero) };
            _miudo.AddChild(longe);
            if (nome.StartsWith("Cabelo")) _cabelos.AddRange([perto, longe]);
        }
    }
}
