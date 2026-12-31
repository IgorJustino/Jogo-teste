using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>
/// Um contaminado: pedra ou madeira tomada pelo fungo, que anda apoiado nos punhos. Cada tipo tem o seu arquivo (vulto.glb,
/// lasca.glb, colosso.glb, fundeiro.glb, matriz.glb), gerado por ferramentas/inimigos.py com os mesmos ossos e animações; aqui se escolhe a de cada momento.
/// </summary>
public partial class VisualOco : Node3D
{
    // As mesmas medidas de inimigos.py: blocos por segundo de "andar" e a parte de "bater" em que o punho chega.
    private const float PassoDoModelo = 2f;
    private const float Acerta = 0.56f;
    // O mesmo para "arremessar".
    private const float Arremessa = 0.5f;
    private const float Transicao = 0.18f;
    private const float TrocaPeloLeve = 30f, FolgaDaTroca = 2f, PassoDeLonge = 0.05f;
    private const float LutoAntesDeSumir = 3.2f;

    // Altura do osso do peito no Vulto: o cristal e o aviso acompanham o tamanho de cada tipo.
    private const float PeitoDoVulto = 1.149f;
    private const string Padrao = "vulto";

    private static readonly Dictionary<string, PackedScene> Modelos = [];
    private static readonly Dictionary<string, Mesh> Pedras = [];
    // O sol do jogo é mais forte que o das fotos aprovadas: a cor escurece a imagem para a pedra não ficar clara.
    private static readonly (string Nome, Color Cor)[] Familias = [("pedra", new Color(0.6f, 0.6f, 0.63f)), ("madeira", new Color(0.85f, 0.85f, 0.85f))];

    private readonly Node3D _corpo = new();
    private readonly AnimationPlayer _animacao;
    private readonly MeshInstance3D[] _malhas;
    private readonly MeshInstance3D _cristal;
    private readonly Label3D _texto;
    private readonly float _tamanho;
    // Parte do golpe em andamento, o que ele vai dar e o que acabou de dar.
    private string _proximo = "bater";
    private string? _dado;
    private bool _batendo;
    private float _golpe, _atrasado, _tranco, _semAndar = 1f, _fim = -1f;
    private float _abrindo;
    private float _vidaMostrada = -1f;
    private int _textoMostrado = -1;
    private StandardMaterial3D? _apagando;

    /// <summary>O arquivo tem o nome do id, sem o mod. Tipo sem modelo aparece como Vulto.</summary>
    private static (string Nome, Color Cor) FamiliaDe(int id) => Familias[(int)((uint)id * 2654435769u >> 31)];

    /// <summary>A pedra que este inimigo atira, da mesma matéria que ele.</summary>
    public static Mesh Pedra(int id, string tipo)
    {
        var (familia, cor) = FamiliaDe(id);
        if (Pedras.TryGetValue(tipo + familia, out var malha)) return malha;
        var modelo = Abrir(tipo).Cena.Instantiate<Node3D>();
        if (modelo.FindChild($"Pedrada_{familia}", true, false) is not MeshInstance3D solta)
        {
            modelo.Free();
            // Tipo de um mod, sem pedra própria.
            return Pedra(id, "base:fundeiro");
        }
        malha = solta.Mesh;
        ((StandardMaterial3D)malha.SurfaceGetMaterial(0)).AlbedoColor = cor;
        modelo.Free();
        Pedras.Add(tipo + familia, malha);
        return malha;
    }

    private static (string Nome, PackedScene Cena) Abrir(string tipo)
    {
        var nome = tipo[(tipo.IndexOf(':') + 1)..];
        if (!ResourceLoader.Exists($"res://modelos/{nome}.glb")) nome = Padrao;
        if (!Modelos.TryGetValue(nome, out var cena)) Modelos.Add(nome, cena = GD.Load<PackedScene>($"res://modelos/{nome}.glb"));
        return (nome, cena);
    }

    public VisualOco(Oco oco, Material materialDoCristal, Label3D texto)
    {
        AddChild(_corpo);
        var (arquivo, cena) = Abrir(oco.Tipo.Id);
        var modelo = cena.Instantiate<Node3D>();
        _corpo.AddChild(modelo);
        // Embaralha o número dele: a mistura parece sorteada, e o mesmo inimigo volta igual ao carregar a partida.
        var (familia, cor) = FamiliaDe(oco.Mae ?? oco.Id);
        foreach (var (outra, _) in Familias.Where(f => f.Nome != familia))
            foreach (var nome in (string[])[$"{arquivo}_{outra}", $"{arquivo}_{outra}Longe"]) modelo.FindChild(nome, true, false).Free();
        // As pedras de atirar vêm no mesmo arquivo, soltas.
        foreach (var solta in modelo.FindChildren("Pedrada_*", "", true, false)) solta.Free();
        var perto = (MeshInstance3D)modelo.FindChild($"{arquivo}_{familia}", true, false);
        var longe = (MeshInstance3D)modelo.FindChild($"{arquivo}_{familia}Longe", true, false);
        _malhas = [perto, longe];
        // Um material só para todos os da família.
        foreach (var malha in _malhas) ((StandardMaterial3D)malha.Mesh.SurfaceGetMaterial(0)).AlbedoColor = cor;
        // De perto, a sombra é a da malha leve, como nos Gelmos.
        perto.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        var sombra = new MeshInstance3D { Mesh = longe.Mesh, Skin = longe.Skin, Skeleton = longe.Skeleton, Transform = longe.Transform, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly };
        longe.GetParent().AddChild(sombra);
        foreach (var malha in (MeshInstance3D[])[perto, sombra]) (malha.VisibilityRangeEnd, malha.VisibilityRangeEndMargin) = (TrocaPeloLeve, FolgaDaTroca);
        (longe.VisibilityRangeBegin, longe.VisibilityRangeBeginMargin) = (TrocaPeloLeve, FolgaDaTroca);

        _animacao = (AnimationPlayer)modelo.FindChild("AnimationPlayer", true, false);
        foreach (var nome in (string[])["parado", "andar"]) _animacao.GetAnimation(nome).LoopMode = Animation.LoopModeEnum.Linear;
        _animacao.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual;
        _animacao.Play("parado");
        _animacao.Seek(GD.Randf() * _animacao.CurrentAnimationLength, true);

        // O cristal roubado vai encaixado nas costas, porque os punhos estão ocupados andando.
        var esqueleto = (Skeleton3D)modelo.FindChild("Skeleton3D", true, false);
        var presilha = new BoneAttachment3D { BoneName = "peito" };
        esqueleto.AddChild(presilha);
        _tamanho = esqueleto.GetBoneGlobalRest(esqueleto.FindBone("peito")).Origin.Y / PeitoDoVulto;
        _cristal = new MeshInstance3D { Mesh = ArvoreMae.Semente, MaterialOverride = materialDoCristal, Visible = false };
        _cristal.Transform = esqueleto.GetBoneGlobalRest(esqueleto.FindBone("peito")).AffineInverse() * new Transform3D(Basis.FromScale(Vector3.One * 0.6f * Mathf.Sqrt(_tamanho)), new Vector3(0, 1.82f, 0.2f) * _tamanho);
        presilha.AddChild(_cristal);
        _texto = texto;
        AddChild(texto);
        if (oco.Tipo.Poros is { } poros) _corpo.AddChild(CriarEsporos(poros.Raio));
    }

    /// <summary>A nuvem cinza que sai dos poros e mostra até onde ela enfraquece os Gelmos.</summary>
    private static CpuParticles3D CriarEsporos(float raio) => new()
    {
        Name = "Esporos",
        Amount = 36,
        Lifetime = 4f,
        Preprocess = 4f,
        LocalCoords = false,
        EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
        EmissionSphereRadius = 0.45f * raio,
        Position = new Vector3(0f, 1.1f, 0f),
        Direction = Vector3.Up,
        Spread = 180f,
        InitialVelocityMin = 0.1f,
        InitialVelocityMax = 0.17f * raio,
        Gravity = new Vector3(0f, -0.06f, 0f),
        ScaleAmountMin = 0.5f,
        ScaleAmountMax = 1.3f,
        Mesh = new QuadMesh { Size = Vector2.One * 0.075f },
        MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = new Color("cfcac0"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
        },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        VisibilityRangeEnd = 45f,
    };

    /// <summary>Desaba, os olhos se apagam e o chão o engole. O nó se apaga sozinho.</summary>
    public void Cair()
    {
        _fim = 0f;
        _texto.Visible = _cristal.Visible = false;
        if (_corpo.GetNodeOrNull<CpuParticles3D>("Esporos") is { } esporos) esporos.Emitting = false;
        _corpo.Rotation = _corpo.Rotation with { X = 0f };
        _animacao.Play("cair", Transicao);
        // Os outros dividem o material: só este se apaga.
        _apagando = (StandardMaterial3D)_malhas[0].Mesh.SurfaceGetMaterial(0).Duplicate();
        foreach (var malha in _malhas) malha.MaterialOverride = _apagando;
    }

    public void Atualizar(Colonia colonia, Oco oco, float mistura, float delta, Vector3 camera)
    {
        var (antes, agora) = (VisualColonia.ParaGodot(oco.PosicaoAnterior), VisualColonia.ParaGodot(oco.Posicao));
        Position = antes.Lerp(agora, mistura);
        Position = Position with { Y = colonia.AlturaDosPes(oco, new(Position.X, Position.Y, Position.Z)) };
        var avanco = agora - antes;
        var olhar = (oco.Golpe ?? oco.Mira) is { } alvo ? VisualColonia.ParaGodot(alvo) - Position : avanco;
        if (new Vector2(olhar.X, olhar.Z).LengthSquared() > 1e-6f)
            _corpo.Rotation = _corpo.Rotation with { Y = Mathf.LerpAngle(_corpo.Rotation.Y, Mathf.Atan2(-olhar.X, -olhar.Z), 1f - Mathf.Exp(-9f * delta)) };

        if (_vidaMostrada < 0f) _abrindo = (float)System.Math.Max(0, oco.AbreEm - colonia.Agora);
        if (_vidaMostrada > 0f && oco.Vida < _vidaMostrada) _tranco = 1f;
        Animar(oco, avanco.Length() * Colonia.TicksPorSegundo, delta);
        _tranco = Mathf.MoveToward(_tranco, 0f, delta / 0.45f);
        // Batendo, ele não para o golpe por ter sido ferido: só o corpo todo recua um pouco.
        _corpo.Rotation = _corpo.Rotation with { X = _animacao.CurrentAnimation == "levar" ? 0f : 0.12f * _tranco * _tranco };
        Avancar(camera.DistanceTo(GlobalPosition), delta);

        _cristal.Visible = oco.ComCoracao;
        // O cristal nas costas passa da altura do aviso.
        _texto.Position = new Vector3(0, (oco.ComCoracao ? 3.35f : 2.35f) * Mathf.Lerp(1f, _tamanho, 0.8f), 0);
        Mostrar(oco);
    }

    private void Animar(Oco oco, float velocidade, float delta)
    {
        if (_abrindo > 0f)
        {
            // Caiu enrolada: a queda ao contrário a põe de pé.
            _abrindo -= delta;
            if (_animacao.CurrentAnimation != "cair") _animacao.Play("cair");
            _animacao.SpeedScale = 0f;
            _animacao.Seek(0.75f * Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, _abrindo) / Colonia.TempoDeAbrir) * _animacao.CurrentAnimationLength, true);
            return;
        }
        if (oco.Golpe is not null || oco.Arrancando)
        {
            Bater(oco, delta);
            return;
        }
        _batendo = false;
        if (oco.Tiro is { } tiro && oco.Tipo.Pedrada is { } pedrada)
        {
            // Segue o relógio da simulação: a pedra some da mão quando a do ar aparece.
            if (_animacao.CurrentAnimation != "atirar") _animacao.Play("atirar", Transicao);
            var dura = _animacao.CurrentAnimationLength;
            var atraso = tiro / pedrada.Duracao * dura - _animacao.CurrentAnimationPosition;
            if (System.Math.Abs(atraso) > 0.15) _animacao.Seek(tiro / pedrada.Duracao * dura);
            _animacao.SpeedScale = (float)(dura / pedrada.Duracao);
            return;
        }
        // Entre uma busca de caminho e outra há ticks parado: não vale trocar de pose por isso.
        _semAndar = velocidade > 0.05f ? 0f : _semAndar + delta;
        var (nome, ritmo) = _semAndar < 0.12f ? ("andar", velocidade > 0.05f ? velocidade / PassoDoModelo : 1f)
            : _tranco > 0f ? ("levar", 1f) : ("parado", 1f);
        if (_animacao.CurrentAnimation != nome) _animacao.Play(nome, Transicao);
        _animacao.SpeedScale = ritmo;
    }

    /// <summary>
    /// O punho chega no alvo no instante em que a simulação fere. Entre dois golpes, primeiro termina o que foi dado e depois
    /// começa o seguinte, que no Colosso pode ser outro movimento. No primeiro, ele espera um pouco para erguer o braço.
    /// </summary>
    private void Bater(Oco oco, float delta)
    {
        if (!_batendo) (_batendo, _golpe, _dado) = (true, oco.Arrancando ? 0f : oco.Preparo, null);
        _golpe += delta / oco.Tipo.Intervalo;
        // Arrancando o Coração não há instante certo: ele só bate sem parar.
        if (oco.Arrancando ? _golpe >= 1f : oco.Preparo < _golpe - 0.5f)
        {
            _golpe = oco.Arrancando ? _golpe - 1f : oco.Preparo;
            _dado = _proximo;
        }
        // Na pausa depois do arremesso, a simulação ainda mostra o golpe dado.
        if (_golpe > 0.1f || _dado is null) _proximo = oco.Arremessando && _dado != "arremessar" ? "arremessar" : "bater";
        var (nome, parte) = (_proximo, Mathf.Min(_golpe, 1f) - 1f + Momento(_proximo));
        if (parte < 0f) (nome, parte) = _dado is null ? (_proximo, 0f) : (_dado, Mathf.Min(_golpe + Momento(_dado), 1f));
        if (_animacao.CurrentAnimation != nome) _animacao.Play(nome, Transicao);
        _animacao.SpeedScale = 1f;
        _animacao.Seek(parte * _animacao.CurrentAnimationLength);

        static float Momento(string golpe) => golpe == "arremessar" ? Arremessa : Acerta;
    }

    /// <summary>De longe a pose muda umas 20 vezes por segundo.</summary>
    private void Avancar(float distancia, float delta)
    {
        _atrasado += delta;
        if (distancia > TrocaPeloLeve && _atrasado < PassoDeLonge) return;
        _animacao.Advance(_atrasado);
        _atrasado = 0f;
    }

    public override void _Process(double delta)
    {
        if (_fim < 0f) return;
        _fim += (float)delta;
        _animacao.SpeedScale = 1f;
        _animacao.Advance(delta);
        if (_apagando is not null) _apagando.EmissionEnergyMultiplier = Mathf.Max(0f, 1f - _fim / 1.8f);
        if (_fim > LutoAntesDeSumir) _corpo.Position += Vector3.Down * 0.55f * (float)delta;
        if (_fim > LutoAntesDeSumir + 2.2f) QueueFree();
    }

    private void Mostrar(Oco oco)
    {
        var estado = oco.SemCaminho ? 1 : oco.ComCoracao ? 2 : oco.Arrancando ? 3 : oco.Escoltando ? 4 : 0;
        if (Mathf.IsEqualApprox(oco.Vida, _vidaMostrada) && estado == _textoMostrado) return;
        (_vidaMostrada, _textoMostrado) = (oco.Vida, estado);
        var cheios = Mathf.CeilToInt(10f * oco.Vida / oco.VidaCheia);
        var barra = oco.Vida < oco.VidaCheia ? new string('■', cheios) + new string('□', 10 - cheios) : "";
        _texto.Text = (estado switch { 1 => "não acha caminho\n", 2 => "fugindo com o Coração!\n", 3 => "arrancando o Coração!\n", 4 => "escoltando o Coração\n", _ => "" } + barra).TrimEnd();
        _texto.Modulate = new Color(estado >= 2 ? "ff8f7a" : "d8d2c8");
    }
}
