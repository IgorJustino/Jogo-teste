using System;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>
/// Um Oco: peças de armadura soltas no ar, seguras por névoa roxa. No peito, o buraco onde falta um cristal.
/// Modelo original feito por código e animado aqui mesmo, peça por peça.
/// </summary>
public partial class VisualOco : Node3D
{
    private static readonly Color Ferro = new("3b3f4a");
    private static readonly Color Nevoa = new("7a5fa8");

    private static readonly StandardMaterial3D Metal = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.55f, Metallic = 0.35f };
    private static readonly StandardMaterial3D Brilho = new() { AlbedoColor = new Color("c9a6ff"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
    private static readonly StandardMaterial3D Fumaca = new()
    {
        AlbedoColor = Nevoa with { A = 0.38f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, EmissionEnabled = true, Emission = Nevoa,
        EmissionEnergyMultiplier = 0.5f, Roughness = 1f, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private readonly Node3D _corpo = new();
    private readonly Node3D _tronco = new() { Position = new Vector3(0, 1.05f, 0) };
    private readonly Node3D _elmo = new() { Position = new Vector3(0, 1.62f, 0) };
    private readonly Node3D[] _bracos = [new() { Position = new Vector3(-0.43f, 1.32f, 0) }, new() { Position = new Vector3(0.43f, 1.32f, 0) }];
    private readonly Node3D[] _botas = [new() { Position = new Vector3(-0.17f, 0, 0) }, new() { Position = new Vector3(0.17f, 0, 0) }];
    private readonly MeshInstance3D[] _nuvens = new MeshInstance3D[5];
    private readonly MeshInstance3D _cristal;
    private readonly Label3D _texto;
    private readonly StandardMaterial3D _fumaca = (StandardMaterial3D)Fumaca.Duplicate();
    private float _tempo, _passada, _golpe, _fim = -1f;
    private float _vidaMostrada = -1f;
    private int _textoMostrado = -1;

    public VisualOco(Material materialDoCristal, Label3D texto)
    {
        AddChild(_corpo);
        foreach (var parte in (Node3D[])[_tronco, _elmo, .. _bracos, .. _botas]) _corpo.AddChild(parte);
        Peca(_tronco, Peitoral(), Metal);
        Peca(_elmo, Elmo(), Metal);
        Peca(_elmo, Fenda(), Brilho);
        for (var i = 0; i < 2; i++)
        {
            Peca(_bracos[i], Braco(i == 1), Metal);
            Peca(_botas[i], Bota(), Metal);
        }
        for (var i = 0; i < _nuvens.Length; i++)
        {
            _nuvens[i] = Peca(_corpo, Nuvem(i), _fumaca);
            _nuvens[i].CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        _corpo.AddChild(new OmniLight3D { Position = new Vector3(0, 1.1f, -0.3f), LightColor = new Color("9a74e0"), LightEnergy = 1.1f, OmniRange = 3.5f });
        _cristal = Peca(_corpo, ModelosColonia.Cristal(), materialDoCristal);
        (_cristal.Position, _cristal.Scale, _cristal.Visible) = (new Vector3(0, 1.2f, -0.62f), Vector3.One * 0.55f, false);
        _texto = texto;
        AddChild(texto);
    }

    /// <summary>Começa a se desfazer. O nó se apaga sozinho.</summary>
    public void Cair()
    {
        _fim = 0f;
        _texto.Visible = _cristal.Visible = false;
    }

    public void Atualizar(Colonia colonia, Oco oco, float mistura, float delta)
    {
        var (antes, agora) = (VisualColonia.ParaGodot(oco.PosicaoAnterior), VisualColonia.ParaGodot(oco.Posicao));
        Position = antes.Lerp(agora, mistura);
        Position = Position with { Y = colonia.AlturaDosPes(oco, new(Position.X, Position.Y, Position.Z)) };
        var avanco = agora - antes;
        var olhar = oco.Golpe is { } alvo ? VisualColonia.ParaGodot(alvo) - Position : avanco;
        if (new Vector2(olhar.X, olhar.Z).LengthSquared() > 1e-6f)
            _corpo.Rotation = new Vector3(0, Mathf.LerpAngle(_corpo.Rotation.Y, Mathf.Atan2(-olhar.X, -olhar.Z), 1f - Mathf.Exp(-9f * delta)), 0);

        _tempo += delta;
        var anda = avanco.Length() > 0.001f;
        // Um passo a cada 0,9 bloco: a bota de apoio recua junto com o chão.
        _passada += avanco.Length() * Colonia.TicksPorSegundo * delta / 1.8f;
        for (var i = 0; i < 2; i++)
        {
            var fase = Mathf.PosMod(_passada + 0.5f * i, 1f);
            var (z, y) = !anda ? (0f, 0f) : fase < 0.5f ? (Mathf.Lerp(-0.45f, 0.45f, fase * 2f), 0f) : (Mathf.Lerp(0.45f, -0.45f, fase * 2f - 1f), 0.24f * Mathf.Sin((fase * 2f - 1f) * Mathf.Pi));
            _botas[i].Position = _botas[i].Position.Lerp(new Vector3(i == 0 ? -0.17f : 0.17f, y, z), 1f - Mathf.Exp(-25f * delta));
        }

        // As peças flutuam cada uma no seu tempo, como se mal se segurassem juntas.
        var peso = anda ? 0.05f * Mathf.Abs(Mathf.Sin(_passada * Mathf.Tau)) : 0f;
        _tronco.Position = new Vector3(0, 1.05f + peso + 0.02f * Mathf.Sin(_tempo * 1.7f), 0);
        _elmo.Position = new Vector3(0, 1.62f + peso + 0.035f * Mathf.Sin(_tempo * 1.7f - 0.8f), oco.ComCoracao ? -0.05f : 0f);
        _elmo.Rotation = new Vector3(oco.Arrancando ? -0.35f : 0f, 0.12f * Mathf.Sin(_tempo * 0.9f), 0.05f * Mathf.Sin(_tempo * 1.3f));

        _golpe = oco.Golpe is null ? 0f : _golpe + delta / 1.2f;
        var bate = _golpe % 1f;
        // Ergue devagar e desce de uma vez no fim do ciclo.
        var ergue = oco.Golpe is null ? 0f : bate < 0.75f ? Mathf.SmoothStep(0f, 1f, bate / 0.75f) * 2.4f : Mathf.Lerp(2.4f, -0.3f, (bate - 0.75f) * 4f);
        var abraca = oco.ComCoracao || oco.Arrancando ? 1.25f + (oco.Arrancando ? 0.15f * Mathf.Sin(_tempo * 18f) : 0f) : 0f;
        for (var i = 0; i < 2; i++)
        {
            var balanco = anda ? 0.45f * Mathf.Sin((_passada + 0.5f * i) * Mathf.Tau) : 0.06f * Mathf.Sin(_tempo * 1.5f + i);
            var giro = abraca > 0f ? abraca : i == 1 && oco.Golpe is not null ? ergue : balanco;
            _bracos[i].Rotation = new Vector3(Mathf.Lerp(_bracos[i].Rotation.X, giro, 1f - Mathf.Exp(-22f * delta)), 0, abraca > 0f ? (i == 0 ? 0.35f : -0.35f) : 0f);
        }

        for (var i = 0; i < _nuvens.Length; i++)
        {
            var volta = _tempo * (0.7f + 0.13f * i) + i * 1.3f;
            _nuvens[i].Position = new Vector3(0.09f * Mathf.Sin(volta), 0.45f + 0.28f * i + 0.05f * Mathf.Sin(volta * 1.7f), 0.08f * Mathf.Cos(volta));
            _nuvens[i].Scale = Vector3.One * (1f + 0.14f * Mathf.Sin(volta * 2.1f));
        }

        _cristal.Visible = oco.ComCoracao;
        _cristal.Rotation = new Vector3(0, _tempo * 0.5f, 0);
        Mostrar(oco);
    }

    public override void _Process(double delta)
    {
        if (_fim < 0f) return;
        // As peças perdem a névoa e caem.
        _fim += (float)delta;
        foreach (var parte in (Node3D[])[_tronco, _elmo, .. _bracos])
        {
            var lado = parte == _bracos[0] ? -1f : parte == _bracos[1] ? 1f : parte == _elmo ? 0.4f : 0f;
            parte.Position = new Vector3(parte.Position.X + lado * 0.5f * (float)delta, Mathf.Max(0.16f, parte.Position.Y - 4.5f * _fim * (float)delta * 2f), parte.Position.Z);
            if (parte.Position.Y > 0.17f) parte.Rotation += new Vector3(1.6f, 0, 1.1f * lado) * (float)delta;
        }
        _fumaca.AlbedoColor = Nevoa with { A = Mathf.Max(0f, 0.38f - 0.35f * _fim) };
        foreach (var nuvem in _nuvens) nuvem.Position += Vector3.Up * 0.9f * (float)delta;
        if (_fim > 2.5f) _corpo.Position += Vector3.Down * 0.4f * (float)delta;
        if (_fim > 4f) QueueFree();
    }

    private void Mostrar(Oco oco)
    {
        var estado = oco.SemCaminho ? 1 : oco.ComCoracao ? 2 : oco.Arrancando ? 3 : oco.Escoltando ? 4 : 0;
        if (Mathf.IsEqualApprox(oco.Vida, _vidaMostrada) && estado == _textoMostrado) return;
        (_vidaMostrada, _textoMostrado) = (oco.Vida, estado);
        var cheios = Mathf.CeilToInt(10f * oco.Vida / Oco.VidaCheia);
        var barra = oco.Vida < Oco.VidaCheia ? new string('■', cheios) + new string('□', 10 - cheios) : "";
        _texto.Text = (estado switch { 1 => "não acha caminho\n", 2 => "fugindo com o Coração!\n", 3 => "arrancando o Coração!\n", 4 => "escoltando o Coração\n", _ => "" } + barra).TrimEnd();
        _texto.Modulate = new Color(estado >= 2 ? "ff8f7a" : "cdb4ff");
    }

    private static MeshInstance3D Peca(Node3D pai, Mesh malha, Material material)
    {
        var peca = new MeshInstance3D { Mesh = malha, MaterialOverride = material };
        pai.AddChild(peca);
        return peca;
    }

    // Aro de placas com o meio vazio: o buraco do cristal atravessa o peito.
    private static ArrayMesh Peitoral()
    {
        var m = new ConstrutorMalha();
        for (var i = 0; i < 8; i++)
        {
            var ang = (i + 0.5f) * Mathf.Tau / 8f;
            var fora = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0);
            m.Bola(new Vector3(fora.X * 0.27f, fora.Y * 0.29f + 0.02f, -0.03f), new Vector3(0.15f, 0.15f, 0.24f), 1, 0.05f, i, Ferro.Darkened(0.35f), Ferro.Lightened(0.18f), true);
        }
        m.Caixa(new Vector3(0, -0.36f, 0), new Vector3(0.5f, 0.1f, 0.38f), Ferro.Darkened(0.3f), Ferro);
        m.Caixa(new Vector3(0, -0.36f, -0.2f), new Vector3(0.14f, 0.13f, 0.04f), new Color("6e5a3c"), new Color("8a7048"));
        // Avental de ferreiro, em tiras de metal gasto.
        for (var i = -1; i <= 1; i++)
            m.Caixa(new Vector3(i * 0.16f, -0.54f, -0.14f), new Vector3(0.14f, 0.28f - 0.05f * Math.Abs(i), 0.04f), Ferro.Darkened(0.2f), Ferro.Lightened(0.1f));
        return m.Terminar();
    }

    private static ArrayMesh Elmo()
    {
        var m = new ConstrutorMalha();
        m.Bola(new Vector3(0, 0.08f, 0), new Vector3(0.25f, 0.24f, 0.27f), 1, 0.03f, 3, Ferro.Darkened(0.2f), Ferro.Lightened(0.22f), true);
        m.Caixa(new Vector3(0, -0.1f, -0.1f), new Vector3(0.34f, 0.17f, 0.24f), Ferro.Darkened(0.25f), Ferro);
        m.Caixa(new Vector3(0, 0.1f, -0.25f), new Vector3(0.4f, 0.06f, 0.08f), Ferro.Darkened(0.1f), Ferro.Lightened(0.15f));
        // Crista quebrada.
        m.Tronco(new Vector3(0, 0.27f, -0.12f), new Vector3(0, 0.44f, 0.02f), 0.05f, 0.012f, 4, Ferro.Lightened(0.15f), Ferro);
        m.Tronco(new Vector3(0, 0.28f, 0.06f), new Vector3(0, 0.38f, 0.18f), 0.05f, 0.015f, 4, Ferro.Lightened(0.1f), Ferro.Darkened(0.1f));
        return m.Terminar();
    }

    private static BoxMesh Fenda() => new() { Size = new Vector3(0.27f, 0.045f, 0.52f) };

    private static ArrayMesh Braco(bool comMalho)
    {
        var m = new ConstrutorMalha();
        m.Bola(Vector3.Zero, new Vector3(0.19f, 0.16f, 0.2f), 1, 0.06f, 5, Ferro.Darkened(0.25f), Ferro.Lightened(0.2f), true);
        m.Tronco(new Vector3(0, -0.36f, -0.02f), new Vector3(0, -0.56f, -0.05f), 0.12f, 0.09f, 6, Ferro, Ferro.Darkened(0.25f));
        m.Bola(new Vector3(0, -0.64f, -0.06f), new Vector3(0.11f, 0.11f, 0.12f), 1, 0.05f, 8, Ferro.Darkened(0.3f), Ferro.Lightened(0.1f), true);
        if (!comMalho) return m.Terminar();
        // Malho de forja: a arma é a ferramenta do antigo ofício.
        Color cabo = new("4b3424"), ferrugem = new("6b4a3c");
        m.Tronco(new Vector3(0, -0.6f, 0.14f), new Vector3(0, -0.7f, -0.72f), 0.035f, 0.035f, 5, cabo, cabo.Darkened(0.2f));
        m.Caixa(new Vector3(0, -0.7f, -0.74f), new Vector3(0.2f, 0.4f, 0.2f), ferrugem.Darkened(0.2f), ferrugem);
        return m.Terminar();
    }

    private static ArrayMesh Bota()
    {
        var m = new ConstrutorMalha();
        m.Caixa(new Vector3(0, 0.07f, -0.05f), new Vector3(0.2f, 0.14f, 0.34f), Ferro.Darkened(0.3f), Ferro);
        m.Tronco(new Vector3(0, 0.12f, 0.02f), new Vector3(0, 0.4f, 0.02f), 0.1f, 0.13f, 6, Ferro, Ferro.Darkened(0.2f));
        return m.Terminar();
    }

    private static ArrayMesh Nuvem(int i)
    {
        var m = new ConstrutorMalha();
        m.Bola(Vector3.Zero, new Vector3(0.2f, 0.19f, 0.17f) * (1f - 0.09f * Math.Abs(i - 2)), 2, 0.12f, i, Nevoa, Nevoa);
        return m.Terminar();
    }
}
