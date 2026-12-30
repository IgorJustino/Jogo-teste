using System;
using System.Collections.Generic;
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

/// <summary>A bancada avançada: armas do lado esquerdo e flechas do direito, cada lado com o seu Gelmo e a sua peça na mesa.</summary>
public partial class VisualBancadaAvancada : Node3D
{
    private static readonly Mesh Corpo = ModelosArmazem.Abrir("bancada_avancada").Malhas["Corpo"];
    private static readonly Transform3D NoPosto = new(Basis.FromScale(Vector3.One * ModelosArmazem.Escala), new Vector3(2.5f, 0f, 1.5f));
    private const float Lado = 2.45f;

    private readonly Func<string, int, Mesh> _modelo;
    private readonly PecaEmFeitura[] _pecas = new PecaEmFeitura[2];
    private readonly Gelmo?[] _quem = new Gelmo?[2];
    private readonly List<(Celula Celula, MeshInstance3D Modelo)> _prateleira = [];
    private readonly (string Tipo, int Quantidade)[] _mostrado;
    private readonly OmniLight3D _fogo = new() { Position = NoPosto * new Vector3(0f, 2f, -1.5f), LightColor = new Color("ff9a45"), OmniRange = 4f, LightEnergy = 1.2f, Visible = false };

    /// <summary>O meio do tampo na frente de quem trabalha, a partir do canto do posto.</summary>
    public static Vector3 Mesa(bool ala) => NoPosto * new Vector3(ala ? Lado : -Lado, 1.21f, -1.5f);

    public VisualBancadaAvancada(Posto posto, Func<string, int, Mesh> modelo)
    {
        _modelo = modelo;
        AddChild(new MeshInstance3D { Mesh = Corpo, Transform = NoPosto });
        AddChild(_fogo);
        for (var i = 0; i < 2; i++)
        {
            var parte = i == 0 ? posto : posto.Ala!;
            AddChild(_pecas[i] = new PecaEmFeitura(id => _modelo(id, parte.Receita.Quantidade), 0f) { Position = Mesa(i == 1) });
        }
        // O que entra pelo corpo fica na prateleira de baixo.
        foreach (var (x, onde) in ((int, float)[])[(0, -3.5f), (2, -1.8f), (4, 2.9f)])
        {
            var pilha = new MeshInstance3D { Transform = new Transform3D(Basis.FromScale(Vector3.One * 0.5f), NoPosto * new Vector3(onde, 0.5f, -1.9f)) };
            AddChild(pilha);
            _prateleira.Add((posto.Canto with { X = posto.Canto.X + x }, pilha));
        }
        _mostrado = new (string, int)[_prateleira.Count];
    }

    public void Trabalha(Gelmo gelmo, Posto parte) => _quem[parte.Principal is null ? 0 : 1] = gelmo;

    public void Atualizar(Colonia colonia, Posto posto)
    {
        for (var i = 0; i < 2; i++)
        {
            if ((i == 0 ? posto : posto.Ala) is not { } parte) return;
            _pecas[i].Mostrar(_quem[i] is null ? null : parte.Receita.Sai, _quem[i] is { } gelmo ? gelmo.Trabalho / parte.Receita.Segundos : 0f);
            _quem[i] = null;
        }
        _fogo.Visible = posto.Ala!.EmUso;
        for (var i = 0; i < _prateleira.Count; i++)
        {
            var (celula, pilha) = _prateleira[i];
            var ha = colonia.ItemEm(celula) is { } item ? (item.Tipo, item.Quantidade) : default;
            if (ha == _mostrado[i]) continue;
            _mostrado[i] = ha;
            pilha.Mesh = ha.Tipo is null ? null : _modelo(ha.Tipo, ha.Quantidade);
        }
    }
}

/// <summary>A caixa de flechas: em pé, de ponta para baixo, uma no desenho para cada cinco guardadas.</summary>
public partial class VisualCaixaDeFlechas : Node3D
{
    private const int Cabem = 20;
    private readonly Celula _celula;
    private string? _tipo;
    private readonly MultiMesh _flechas = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = ModelosArqueiro.Flecha(null), InstanceCount = Cabem, VisibleInstanceCount = 0 };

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
        var guardado = colonia.ItemEm(_celula);
        if (guardado is not null && guardado.Tipo != _tipo) _flechas.Mesh = ModelosArqueiro.Flecha(_tipo = guardado.Tipo);
        var ha = Mathf.Min(Cabem, ((guardado?.Quantidade ?? 0) + 4) / 5);
        if (_flechas.VisibleInstanceCount != ha) _flechas.VisibleInstanceCount = ha;
    }
}
