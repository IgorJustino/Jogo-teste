using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// O corpo animado de um Gelmo. O arquivo gelmo.glb é gerado por ferramentas/gelmo.py; aqui se escolhem
/// os materiais e a animação de cada momento, e se fazem os olhos piscarem.
/// </summary>
public partial class BonecoGelmo : Node3D
{
    // Velocidades para as quais as passadas foram desenhadas, em blocos por segundo (PASSOS, em gelmo.py).
    private const float PassoNormal = 2.5f;
    private const float PassoComCarga = 1.8f;
    private const float Transicao = 0.15f;
    // Entre uma tarefa e outra há um ou dois ticks parado: não vale trocar de pose por isso.
    private const float EsperaParaParar = 0.12f;

    private static readonly Color CorDoCristal = new("ff9a2e");
    private static readonly PackedScene Modelo = GD.Load<PackedScene>("res://modelos/gelmo.glb");

    private static readonly StandardMaterial3D Solido = new() { VertexColorUseAsAlbedo = true, Roughness = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    // As cores do equipamento vêm do código em sRGB; as do modelo do Blender já vêm lineares.
    private static readonly StandardMaterial3D Metal = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.6f, Metallic = 0.2f };
    // Gelatina firme: opaca, com brilho macio na borda.
    private static readonly StandardMaterial3D Pele = new()
    {
        VertexColorUseAsAlbedo = true,
        Roughness = 0.5f,
        RimEnabled = true,
        Rim = 0.35f,
        RimTint = 0.7f,
    };

    // A cor dos punhos mostra a função (docs/visao.md, item 9).
    private static readonly StandardMaterial3D SemOficio = Punho("787a81");
    private static readonly StandardMaterial3D Lenhador = Punho("4f7a4a");
    private static readonly StandardMaterial3D Pedreiro = Punho("4a6c8c");
    private static readonly StandardMaterial3D Construtor = Punho("c98a2e");
    private static readonly StandardMaterial3D Guarda = Punho("8c3b3b");

    private static StandardMaterial3D Punho(string cor) => new() { AlbedoColor = new Color(cor), Roughness = 0.9f };

    private readonly StandardMaterial3D _cristal = new()
    {
        AlbedoColor = CorDoCristal,
        VertexColorUseAsAlbedo = true,
        EmissionEnabled = true,
        Emission = CorDoCristal,
        Roughness = 0.2f,
    };

    private AnimationPlayer _animacao = null!;
    private MeshInstance3D _martelo = null!;
    private MeshInstance3D _punhos = null!;
    private StandardMaterial3D _oficio = SemOficio;
    private BoneAttachment3D _carga = null!;
    private Skeleton3D _esqueleto = null!;
    private CatalogoItens _catalogo = null!;
    private sealed record Peca(Item Item, BoneAttachment3D Presilha, MeshInstance3D Modelo, BoneAttachment3D? Guarda, MeshInstance3D? Guardado);
    private readonly Dictionary<string, Peca> _pecas = [];
    private readonly List<string> _tiradas = [];
    private readonly PesFirmes _pes = new() { Name = "PesFirmes" };
    private float _tontura;
    private float _deitado;
    private float _naCama;
    private float _ferida;
    private float _idade = 1f;
    private MeshInstance3D _olhos = null!;
    private int _piscar;
    private float _ateOPisco = 1f;
    private float _pisco = 1f;
    private float _semAndar = 1f;

    /// <summary>Onde fica o que o Gelmo leva nas mãos.</summary>
    public Vector3 LugarDaCarga => _carga.GlobalPosition;

    public void Iniciar(CatalogoItens catalogo) => _catalogo = catalogo;

    public override void _Ready()
    {
        var modelo = Modelo.Instantiate<Node3D>();
        AddChild(modelo);
        _animacao = (AnimationPlayer)modelo.FindChild("AnimationPlayer", true, false);
        foreach (var nome in _animacao.GetAnimationList()) _animacao.GetAnimation(nome).LoopMode = Animation.LoopModeEnum.Linear;
        // Cada um começa num ponto diferente, para a colônia não respirar em coro.
        _animacao.Play("parado");
        _animacao.Seek(GD.Randf() * _animacao.CurrentAnimationLength, true);

        foreach (var (nome, material) in ((string, Material)[])[("Corpo", Pele), ("Solido", Solido), ("Olhos", Solido), ("Cristal", _cristal), ("Martelo", Solido)])
            ((MeshInstance3D)modelo.FindChild(nome, true, false)).MaterialOverride = material;
        _martelo = (MeshInstance3D)modelo.FindChild("Martelo", true, false);
        _martelo.Visible = false;
        _punhos = (MeshInstance3D)modelo.FindChild("Faixa", true, false);
        _punhos.MaterialOverride = _oficio;

        _olhos = (MeshInstance3D)modelo.FindChild("Olhos", true, false);
        _piscar = _olhos.FindBlendShapeByName("piscar");
        _ateOPisco = (float)GD.RandRange(0.5, 6.0);

        _carga = new BoneAttachment3D { BoneName = "carga" };
        var esqueleto = (Skeleton3D)modelo.FindChild("Skeleton3D", true, false);
        _esqueleto = esqueleto;
        // Antes da carga na árvore, para ela já seguir a pose corrigida.
        esqueleto.AddChild(_pes);
        _pes.Iniciar(esqueleto);
        esqueleto.AddChild(_carga);
    }

    /// <summary>Recém-saído do molde: cresce num salto, como gelatina.</summary>
    public void Nascer() => _idade = 0f;

    public static bool NaCama(Gelmo gelmo) => gelmo.Deitado && gelmo.Tarefa?.Tipo == TipoTarefa.Descansar;

    public void Atualizar(Gelmo gelmo, float delta)
    {
        MostrarEquipamento(gelmo);
        MostrarFuncao(gelmo);
        Animar(gelmo, delta);
        Piscar(delta);

        // Deita de costas e se levanta devagar.
        _deitado = Mathf.MoveToward(_deitado, gelmo.Deitado ? 1f : 0f, delta / 0.5f);
        var tombo = Mathf.SmoothStep(0f, 1f, _deitado);
        // Na cama, sobe para o forro e avança, para a cabeça cair no travesseiro; desmaiado, fica no chão.
        _naCama = Mathf.MoveToward(_naCama, NaCama(gelmo) ? 1f : 0f, delta / 0.5f);
        (Rotation, Position) = (Rotation with { X = tombo * Mathf.Pi / 2f }, new Vector3(0, tombo * (0.3f + 0.18f * _naCama), 1.2f * tombo * _naCama));

        // O cristal enfraquece com a fome e pisca na tontura e quando ferido.
        var brilho = Mathf.Clamp(gelmo.Saciedade / 45f, 0.12f, 1f);
        _ferida += delta;
        if (gelmo.Ferido && Mathf.Sin(_ferida * 5f) < 0f) brilho = 0f;
        if (gelmo.Tonto)
        {
            // Tombo é só um susto: achata, volta e cambaleia.
            _tontura += delta;
            var altura = 1f - 0.4f * Mathf.Exp(-3f * _tontura) * Mathf.Cos(_tontura * 14f);
            var largura = 1f / Mathf.Sqrt(altura);
            Scale = new Vector3(largura, altura, largura);
            Rotation = Rotation with { Z = Mathf.Sin(_tontura * 6f) * 0.22f };
            if (Mathf.Sin(_tontura * 16f) < 0f) brilho = 0f;
        }
        else if (_tontura > 0f)
        {
            _tontura = 0f;
            Scale = Vector3.One;
            Rotation = Rotation with { Z = 0f };
        }
        else if (_idade < 1f)
        {
            _idade = Mathf.Min(1f, _idade + delta / 1.4f);
            var altura = 1f - 0.85f * Mathf.Exp(-5f * _idade) * Mathf.Cos(_idade * 15f) * (1f - _idade);
            var largura = Mathf.Min(1f / Mathf.Sqrt(altura), 1.3f) * Mathf.Min(1f, 0.4f + _idade * 3f);
            Scale = new Vector3(largura, altura, largura);
        }
        _cristal.EmissionEnergyMultiplier = 0.9f * brilho;
        _cristal.AlbedoColor = CorDoCristal.Darkened(0.65f * (1f - brilho));
    }

    private void MostrarEquipamento(Gelmo gelmo)
    {
        _tiradas.Clear();
        foreach (var (lugar, peca) in _pecas)
            if (!gelmo.Equipamentos.TryGetValue(lugar, out var item) || item != peca.Item) _tiradas.Add(lugar);
        foreach (var lugar in _tiradas)
        {
            _pecas[lugar].Presilha.QueueFree();
            _pecas[lugar].Guarda?.QueueFree();
            _pecas.Remove(lugar);
        }
        foreach (var (lugar, item) in gelmo.Equipamentos)
        {
            if (_pecas.ContainsKey(lugar)) continue;
            var osso = _esqueleto.FindBone(lugar);
            if (osso < 0) continue;
            var tipo = _catalogo[item.Tipo];
            var arma = tipo.Equipamento!.Golpe > 0f;
            var presilha = new BoneAttachment3D { BoneName = lugar };
            _esqueleto.AddChild(presilha);
            var malha = ModelosColonia.Equipamento(tipo);
            var repouso = _esqueleto.GetBoneGlobalRest(osso);
            // Corrige os eixos uma vez. Cabeça e peito usam centros no espaço de repouso do modelo, como em gelmo.py.
            var posicao = tipo.Forma switch
            {
                "capacete" => new Vector3(0, 1.24f, -0.01f),
                "armadura" => new Vector3(0, 0.7f, 0),
                _ => repouso.Origin + (arma ? new Vector3(0, -0.075f, -0.025f) : new Vector3(-0.13f, -0.06f, -0.07f)),
            };
            var giro = arma ? new Basis(Vector3.Right, -Mathf.Pi / 2f) : Basis.Identity;
            var modelo = new MeshInstance3D { Mesh = malha, MaterialOverride = Metal, Transform = repouso.AffineInverse() * new Transform3D(giro, posicao) };
            presilha.AddChild(modelo);
            BoneAttachment3D? guarda = null;
            MeshInstance3D? guardado = null;
            if (arma)
            {
                guarda = new BoneAttachment3D { BoneName = "quadril" };
                _esqueleto.AddChild(guarda);
                var quadril = _esqueleto.GetBoneGlobalRest(_esqueleto.FindBone("quadril"));
                // No trabalho e ao carregar, a lâmina fica voltada para baixo ao lado da caldeira.
                guardado = new MeshInstance3D
                {
                    Mesh = malha, MaterialOverride = Metal,
                    Transform = quadril.AffineInverse() * new Transform3D(new Basis(Vector3.Forward, Mathf.Pi - 0.18f), quadril.Origin + new Vector3(0.33f, 0.3f, 0.2f)),
                };
                guarda.AddChild(guardado);
            }
            _pecas.Add(lugar, new Peca(item, presilha, modelo, guarda, guardado));
        }
        foreach (var peca in _pecas.Values)
        {
            if (peca.Guardado is null) continue;
            peca.Modelo.Visible = gelmo.Inimigo is not null;
            peca.Guardado.Visible = gelmo.Inimigo is null;
        }
    }

    /// <summary>O equipamento manda na cor; sem ele, vale o último ofício. Carregar, comer e descansar não mudam nada.</summary>
    private void MostrarFuncao(Gelmo gelmo)
    {
        if (gelmo.Tarefa is { Tipo: TipoTarefa.Cavar or TipoTarefa.Coletar or TipoTarefa.Construir or TipoTarefa.Produzir or TipoTarefa.Plantar } tarefa)
            _oficio = tarefa.Categoria switch
            {
                Categoria.Cortar => Lenhador,
                Categoria.Cavar => Pedreiro,
                Categoria.Construir => Construtor,
                _ => SemOficio,
            };
        var cor = _oficio;
        foreach (var item in gelmo.Equipamentos.Values)
        {
            var forma = _catalogo[item.Tipo].Forma;
            if (forma is "espada" or "escudo")
            {
                cor = Guarda;
                break;
            }
            if (forma == "martelo") cor = Construtor;
        }
        if (_punhos.MaterialOverride != cor) _punhos.MaterialOverride = cor;
    }

    /// <summary>Pisca a cada 3 a 6 segundos, em tempo aleatório.</summary>
    private void Piscar(float delta)
    {
        const float duracao = 0.16f;
        _ateOPisco -= delta;
        if (_ateOPisco <= 0f)
        {
            _pisco = 0f;
            _ateOPisco = (float)GD.RandRange(3.0, 6.0);
        }
        if (_pisco >= 1f) return;
        _pisco = Mathf.Min(_pisco + delta / duracao, 1f);
        // Fecha mais rápido do que abre.
        _olhos.SetBlendShapeValue(_piscar, _pisco < 0.35f ? _pisco / 0.35f : (1f - _pisco) / 0.65f);
    }

    private void Animar(Gelmo gelmo, float delta)
    {
        // Inclui a lentidão do equipamento sem mudar o ritmo de trabalho ou de golpe.
        var deslocamento = gelmo.Posicao - gelmo.PosicaoAnterior;
        var velocidade = new Vector2(deslocamento.X, deslocamento.Z).Length() * Colonia.TicksPorSegundo;
        // Numa escada quase não há avanço na horizontal: vale a subida.
        if (velocidade < 0.5f) velocidade = deslocamento.Length() * Colonia.TicksPorSegundo;
        _semAndar = velocidade > 0.1f ? 0f : _semAndar + delta;
        var anda = _semAndar < EsperaParaParar;
        var luta = gelmo.Inimigo is not null && gelmo.Trabalhando;
        var trabalha = luta || (gelmo.Trabalhando && gelmo.Tarefa?.Tipo >= TipoTarefa.Cavar);

        var (nome, ritmo) = (anda, gelmo.Item is not null, trabalha) switch
        {
            // O pé recua na mesma velocidade em que o corpo avança, para não escorregar.
            (true, true, _) => ("carregar", velocidade / PassoComCarga),
            (true, false, _) => ("andar", velocidade / PassoNormal),
            (false, false, true) => ("talhar", gelmo.ComFome ? 0.7f : 1f),
            (false, true, _) => ("parado_carga", 1f),
            _ => ("parado", 1f),
        };
        if (gelmo.Tonto) (nome, ritmo) = ("parado", 1.5f);

        _pes.Andando = nome is "andar" or "carregar";
        if (_animacao.CurrentAnimation != nome)
        {
            _animacao.Play(nome, Transicao);
            // Cada um começa num ponto do ciclo, para a colônia não marchar em coro. O golpe começa do início.
            if (nome != "talhar") _animacao.Seek(GD.Randf() * _animacao.CurrentAnimationLength);
        }
        _animacao.SpeedScale = ritmo;
        // Colher e plantar são com as mãos.
        var armado = false;
        foreach (var peca in _pecas.Values) armado |= peca.Guardado is not null;
        _martelo.Visible = (gelmo.Inimigo is not null && !armado) || nome == "talhar" && gelmo.Inimigo is null && gelmo.Tarefa is { Tipo: TipoTarefa.Cavar or TipoTarefa.Produzir or TipoTarefa.Construir or TipoTarefa.Coletar } tarefa &&
            tarefa.Categoria is not (Categoria.Colher or Categoria.Alimento);
    }
}
