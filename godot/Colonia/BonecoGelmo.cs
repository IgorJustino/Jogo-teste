using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// O corpo animado de um Gelmo. O arquivo gelmo.glb é gerado por ferramentas/gelmo_aparencias.py; aqui se escolhem
/// os materiais e a animação de cada momento, e se fazem os olhos piscarem.
/// </summary>
public partial class BonecoGelmo : Node3D
{
    // Velocidades para as quais as passadas foram desenhadas, em blocos por segundo (PASSOS, em gelmo.py).
    private const float PassoNormal = 2.5f;
    private const float PassoComCarga = 1.8f;
    // Repete VELOCIDADE, de ferramentas/trilho.py.
    private const float PassoDeEmpurrar = 1.4f;
    private const float PassoDePasseio = 1.3f;
    private const float PassoCorrendo = 3.5f;
    private const float LarguraNasMaos = 0.8f;
    // Girando mais depressa que isto, em radianos por segundo, ele troca os pés; e continua por um instante.
    private const float GiroQueViraOsPes = 2f;
    private const float TempoVirando = 0.35f;
    private const float Transicao = 0.15f;
    // Distância da câmera, em blocos, em que o corpo troca pela versão leve; a folga evita que ele fique trocando na divisa.
    private const float TrocaPeloLeve = 30f;
    private const float FolgaDaTroca = 2f;
    // Daqui em diante o Gelmo tem menos de 25 pontos de altura numa tela de 1080.
    private const float TrocaPeloMiudo = 80f;
    // De longe a pose muda umas 20 vezes por segundo.
    private const float PassoDeLonge = 0.05f;
    // Entre uma tarefa e outra há um ou dois ticks parado: não vale trocar de pose por isso.
    private const float EsperaParaParar = 0.12f;
    // Momento da batida em todo golpe: parte 17 de 27, em gelmo.py.
    private const double Batida = 17.0 / 27.0;
    // O machado entra e sai do balanço com calma, como no golpe da simulação.
    private const float TransicaoDoCorte = 0.4f;
    // Em que parte de "golpear" e "estocar" a arma acerta (ACERTA), e quanto a mão direita recua na haste da lança (RECUO, em soldados.py).
    private const float Acerta = 0.5f;
    private const float Recuo = 0.35f;
    // Idas da serra em cada volta de "serrar" (SERRADAS, em gelmo.py).
    private const double Serradas = 3.0;
    // Velocidade de subida, em blocos por segundo, para a qual "escalar" toca no ritmo dele.
    private const float PassoNaEscada = 1.6f;

    private static readonly Color CorDoCristal = new("ff9a2e");
    private static readonly PackedScene Modelo = GD.Load<PackedScene>("res://modelos/gelmo.glb");

    private static readonly StandardMaterial3D Solido = new() { VertexColorUseAsAlbedo = true, Roughness = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    private static readonly StandardMaterial3D Miudo = new() { VertexColorUseAsAlbedo = true, Roughness = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    // Peça sem modelo do Blender: as cores vêm do código em sRGB; as do Blender já vêm lineares.
    private static readonly StandardMaterial3D Metal = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.6f, Metallic = 0.2f };
    // Pedra opaca e fosca, com um brilho macio só na borda.
    private static readonly StandardMaterial3D Pele = new()
    {
        VertexColorUseAsAlbedo = true,
        Roughness = 0.85f,
        RimEnabled = true,
        Rim = 0.12f,
        RimTint = 0.7f,
    };

    // A cor dos punhos mostra a função (docs/visao.md, item 9).
    private static readonly StandardMaterial3D SemOficio = Punho("7a5236");
    private static readonly StandardMaterial3D Lenhador = Punho("4f7a4a");
    private static readonly StandardMaterial3D Pedreiro = Punho("4a6c8c");
    private static readonly StandardMaterial3D Construtor = Punho("c98a2e");
    private static readonly StandardMaterial3D Guarda = Punho("8c3b3b");

    private static StandardMaterial3D Punho(string cor) => new() { AlbedoColor = new Color(cor), Roughness = 0.9f };

    private readonly StandardMaterial3D _cristal = new()
    {
        VertexColorUseAsAlbedo = true,
        EmissionEnabled = true,
        Emission = CorDoCristal,
        Roughness = 0.2f,
    };

    private AnimationPlayer _animacao = null!;
    private MeshInstance3D _martelo = null!, _machado = null!, _picareta = null!;
    // Criada na primeira vez que o Gelmo serra.
    private MeshInstance3D? _serra;
    private MeshInstance3D _cristalDoPeito = null!;
    private MeshInstance3D _punhos = null!;
    private StandardMaterial3D _oficio = SemOficio;
    private BoneAttachment3D _carga = null!;
    // Shoiko ou cesto, no espaço do Gelmo em repouso.
    private Node3D _naMochila = null!;
    private readonly MeshInstance3D _cargaDePerto = new(), _cargaDeLonge = new(), _cargaMiuda = new() { Visible = false };
    private (string? Tipo, int Quantidade) _levando;
    private Node3D _modelo = null!;
    private MeshInstance3D _miudo = null!;
    private float _atrasado;
    private Skeleton3D _esqueleto = null!;
    private CatalogoItens _catalogo = null!;
    // Só arma tem Guardado: a cópia que fica na cintura enquanto o Gelmo trabalha.
    private sealed record Peca(Item Item, Node3D[] Partes, MeshInstance3D Modelo, MeshInstance3D? Guardado);
    private readonly Dictionary<string, Peca> _pecas = [];
    private IArmaDeTiro? _arco;
    private readonly List<string> _tiradas = [];
    private readonly PesFirmes _pes = new() { Name = "PesFirmes" };
    private Vector3 _naCintura;
    private int _ossoDoEscudo;
    // A lança na mão: onde ela fica e, de 0 a 1, quanto a mão já recuou na haste.
    private Transform3D _naPalma;
    private float _recuada;
    // Parte do movimento da estocada na tela, que segue a da simulação sem dar saltos; -1 fora dela.
    private float _estocada = -1f;
    private float _tontura;
    private float _deitado;
    // De 0, deitado, a 1, em pé, como em Gelmo.Levantada, mas sem saltos entre os ticks.
    private float _levantada = 1f;
    private float _naCama;
    private float _ferida;
    private float _idade = 1f;
    private MeshInstance3D _olhos = null!;
    private int _piscar;
    private float _ateOPisco = 1f;
    private float _pisco = 1f;
    private float _semAndar = 1f;
    private double _momento;
    // O que ele leva nas mãos, no lugar da carga nas costas.
    private readonly MeshInstance3D _naMaos = new() { Visible = false }, _segundaNaMao = new();
    private (int Direita, int Esquerda) _maos;
    private static readonly Dictionary<string, ArrayMesh> ModelosNasMaos = [];
    // Colher: 0 fora, 1 abaixando, 2 colhendo, 3 levantando; e quanto falta do começo ou do fim.
    private int _colhendo;
    private float _faltaColher;
    private float _giroAntes, _virando;

    /// <summary>O martelo, ou a mão, chegou embaixo; ou a serra começou a ir.</summary>
    public event System.Action? Bateu;

    /// <summary>A boca do cesto, onde pousa o item que aparece com o próprio modelo.</summary>
    public Transform3D BocaDoCesto => (_miudo.Visible ? _cargaMiuda.GlobalTransform : _naMochila.GlobalTransform) * ModelosCarga.BocaDoCesto;

    public void Iniciar(CatalogoItens catalogo) => _catalogo = catalogo;

    public override void _Ready()
    {
        var modelo = Modelo.Instantiate<Node3D>();
        AddChild(_modelo = modelo);
        _animacao = (AnimationPlayer)modelo.FindChild("AnimationPlayer", true, false);
        _ossoDoEscudo = ModelosSoldado.Ensinar(_animacao, (Skeleton3D)modelo.FindChild("Skeleton3D", true, false));
        foreach (var nome in _animacao.GetAnimationList()) _animacao.GetAnimation(nome).LoopMode = Animation.LoopModeEnum.Linear;
        // Quem avança a animação é Detalhar, conforme a distância da câmera.
        _animacao.CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Manual;
        // Cada um começa num ponto diferente, para a colônia não respirar em coro.
        _animacao.Play("parado");
        _animacao.Seek(GD.Randf() * _animacao.CurrentAnimationLength, true);

        foreach (var (nome, material) in ((string, Material)[])[("Corpo", Pele), ("CorpoLonge", Pele), ("Olhos", Solido), ("Cristal", _cristal), ("Martelo", Solido), ("Machado", Solido), ("Picareta", Solido)])
        {
            var malha = (MeshInstance3D)modelo.FindChild(nome, true, false);
            if (nome == "Corpo") Texturizar(malha, (StandardMaterial3D)material);
            malha.MaterialOverride = material;
            if (nome.StartsWith("Corpo")) Alternar(malha, nome.EndsWith("Longe"));
            // Olhos e semente não mudam a sombra.
            if (nome is "Olhos" or "Cristal") malha.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        _martelo = (MeshInstance3D)modelo.FindChild("Martelo", true, false);
        _machado = (MeshInstance3D)modelo.FindChild("Machado", true, false);
        _picareta = (MeshInstance3D)modelo.FindChild("Picareta", true, false);
        _martelo.Visible = _machado.Visible = _picareta.Visible = false;
        // De perto, a sombra é a da malha leve: ela é desenhada de novo em cada faixa de sombra do sol, e ninguém nota a diferença.
        var perto = (MeshInstance3D)modelo.FindChild("Corpo", true, false);
        var longe = (MeshInstance3D)modelo.FindChild("CorpoLonge", true, false);
        perto.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        var sombra = new MeshInstance3D { Mesh = longe.Mesh, Skin = longe.Skin, Skeleton = longe.Skeleton, Transform = longe.Transform, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly };
        longe.GetParent().AddChild(sombra);
        Alternar(sombra, false);
        _cristalDoPeito = (MeshInstance3D)modelo.FindChild("Cristal", true, false);
        _punhos = (MeshInstance3D)modelo.FindChild("Faixa", true, false);
        foreach (var punho in (StandardMaterial3D[])[SemOficio, Lenhador, Pedreiro, Construtor, Guarda]) Texturizar(_punhos, punho);
        _punhos.MaterialOverride = _oficio;
        _punhos.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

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
        _naMochila = new Node3D { Transform = esqueleto.GetBoneGlobalRest(esqueleto.FindBone("carga")).AffineInverse(), Visible = false };
        _carga.AddChild(_naMochila);
        _naMochila.AddChild(_cargaDePerto);
        _naMochila.AddChild(_cargaDeLonge);
        _maos = (esqueleto.FindBone("mao_d"), esqueleto.FindBone("mao_e"));
        AddChild(_naMaos);
        _naMaos.AddChild(_segundaNaMao);
        Alternar(_cargaDePerto, false);
        Alternar(_cargaDeLonge, true);

        _miudo = (MeshInstance3D)modelo.FindChild("GelmoMiudo", true, false);
        // No arquivo a escala do Gelmo fica no nó; aqui ela fica na malha de dentro, e o nó de fora só balança.
        var tamanho = _miudo.Transform.Basis;
        var corpo = new MeshInstance3D { Mesh = _miudo.Mesh, MaterialOverride = Miudo, Transform = new Transform3D(tamanho, Vector3.Zero) };
        _cargaMiuda.Transform = new Transform3D(tamanho, Vector3.Zero);
        _miudo.QueueFree();
        _miudo = new MeshInstance3D { Visible = false };
        _miudo.AddChild(corpo);
        _miudo.AddChild(_cargaMiuda);
        AddChild(_miudo);
        MontarAparencia(tamanho);
    }

    /// <summary>Leva a imagem de cor e a de relevo, que vêm dentro do modelo, para o material do jogo.</summary>
    private static void Texturizar(MeshInstance3D malha, StandardMaterial3D material)
    {
        if (material.AlbedoTexture is not null) return;
        var importado = (BaseMaterial3D)malha.Mesh.SurfaceGetMaterial(0);
        (material.AlbedoTexture, material.NormalEnabled, material.NormalTexture) = (importado.AlbedoTexture, true, importado.NormalTexture);
    }

    /// <summary>Quanto ele vira o corpo para a arma apontar para o alvo.</summary>
    public float Mira => _arco?.Mira ?? 0f;

    /// <summary>Recém-saído do molde: cresce num salto, como gelatina.</summary>
    public void Nascer() => _idade = 0f;

    /// <summary>Trabalha no lugar marcado do posto: serrando ou girando a manivela.</summary>
    public static bool NoPosto(Gelmo gelmo) =>
        gelmo.Trabalhando && gelmo.Tarefa is { Tipo: TipoTarefa.Produzir, Posto.LugarDoTrabalhador: not null };

    /// <summary>Em que ponto da volta está a mão que gira a manivela, de 0 a 1, ou nulo se ele não gira nada.</summary>
    public float? Volta => _animacao.CurrentAnimation == "manivela" ? (float)(_animacao.CurrentAnimationPosition / _animacao.CurrentAnimationLength) : null;

    /// <summary>Onde a manivela parou: a mão a pega ali quando o trabalho começa.</summary>
    public float VoltaInicial { get; set; }

    /// <summary>Em que parte do pulo de um degrau ele está, de 0 a 1, e se é para cima; nulo se anda no plano.</summary>
    public (float Parte, bool ParaCima)? Pulo { get; set; }

    public static bool NaCama(Gelmo gelmo) => gelmo.Deitado && gelmo.Tarefa?.Tipo == TipoTarefa.Descansar;

    /// <summary>Distância: da câmera até o Gelmo, em blocos.</summary>
    public void Atualizar(Gelmo gelmo, float delta, float distancia)
    {
        MostrarEquipamento(gelmo);
        MostrarFuncao(gelmo);
        MostrarCarga(gelmo);
        // No chão, começou a se levantar: a animação parte da pose deitada, e o corpo deixa de estar tombado inteiro.
        if (_deitado > 0f && gelmo.Levantada is > 0f and < 1f) (_deitado, _naCama, _levantada) = (0f, 0f, 0f);
        _levantada = gelmo.Levantada == 0f || _deitado > 0f ? 1f : Mathf.MoveToward(_levantada, gelmo.Levantada, delta / Colonia.DuracaoDeLevantar * 1.15f);
        Animar(gelmo, delta);
        Detalhar(distancia, delta);
        PorNasMaos();
        if (_modelo.Visible) _arco?.Atualizar(_animacao.CurrentAnimation == _arco.Animacao ? (float)(_animacao.CurrentAnimationPosition / _animacao.CurrentAnimationLength) : null, Mathf.Max(gelmo.Flechas, 1), gelmo.TipoDeFlecha); // a aljava nunca se vê vazia: a flecha de pedra não acaba
        Piscar(delta);

        // Deita de costas e se levanta devagar.
        _deitado = Mathf.MoveToward(_deitado, gelmo.Deitado || gelmo.Voando || gelmo.Levantada == 0f ? 1f : 0f, delta / 0.5f);
        var tombo = Mathf.SmoothStep(0f, 1f, _deitado);
        // Na cama, sobe para o forro e avança, para a cabeça cair no travesseiro; desmaiado, fica no chão.
        _naCama = Mathf.MoveToward(_naCama, NaCama(gelmo) ? 1f : 0f, delta / 0.5f);
        (Rotation, Position) = (Rotation with { X = tombo * Mathf.Pi / 2f }, new Vector3(0, tombo * (0.35f + 0.18f * _naCama), 1.33f * tombo * _naCama));

        // A semente enfraquece com a fome e pisca na tontura e quando ferido.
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
            // No chão ele não cambaleia.
            Rotation = Rotation with { Z = gelmo.Levantada < 1f ? 0f : Mathf.Sin(_tontura * 6f) * 0.22f };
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
        _cristal.EmissionEnergyMultiplier = 0.45f * brilho;
        _cristal.AlbedoColor = Colors.White.Darkened(0.65f * (1f - brilho));
    }

    private void MostrarEquipamento(Gelmo gelmo)
    {
        _tiradas.Clear();
        foreach (var (lugar, peca) in _pecas)
            if (!gelmo.Equipamentos.TryGetValue(lugar, out var item) || item != peca.Item) _tiradas.Add(lugar);
        foreach (var lugar in _tiradas)
        {
            foreach (var parte in _pecas[lugar].Partes) parte.QueueFree();
            _pecas.Remove(lugar);
            if (lugar == "mao_e") _arco = null;
        }
        foreach (var (lugar, item) in gelmo.Equipamentos)
        {
            if (_pecas.ContainsKey(lugar)) continue;
            if (_esqueleto.FindBone(lugar) < 0) continue;
            _pecas.Add(lugar, Vestir(item, lugar, _catalogo[item.Tipo]));
        }
        // A armadura fecha o peito: quem mostra o estado do Gelmo passa a ser a pedra do medalhão.
        _cristalDoPeito.Visible = !_pecas.ContainsKey("peito");
        foreach (var cabelo in _cabelos) cabelo.Visible = !_pecas.ContainsKey("cabeca");
        foreach (var peca in _pecas.Values)
        {
            // Quem decide sobre a lança é Animar: ela só vai para as costas quando as mãos não a seguram.
            if (peca.Guardado is null || ModelosSoldado.Lanca(_catalogo[peca.Item.Tipo].Forma)) continue;
            peca.Modelo.Visible = gelmo.Inimigo is not null;
            peca.Guardado.Visible = gelmo.Inimigo is null;
            // O saiote da armadura empurra a lâmina para fora.
            peca.Guardado.Position = _naCintura + (_cristalDoPeito.Visible ? Vector3.Zero : new Vector3(0.12f, 0, 0));
        }
    }

    private Peca Vestir(Item item, string lugar, TipoItem tipo)
    {
        // O martelo já vem na mão do modelo: Animar decide quando ele aparece.
        if (tipo.Forma == "martelo") return new Peca(item, [], _martelo, null);
        if (tipo.Forma is "arco" or "besta")
        {
            MeshInstance3D Por(string osso, Mesh malha, Transform3D onde) => Prender(osso, malha, null, onde);
            _arco = tipo.Forma == "arco" ? new ArcoNaMao(_esqueleto, Por) : new BestaNaMao(_esqueleto, Por);
            return new Peca(item, _arco.Partes, _arco.Arma, null);
        }
        var nome = tipo.Forma;
        if (!ModelosSoldado.Tem(nome))
        {
            // Sem modelo próprio, a peça aparece na mão como aparece no chão.
            var presa = Prender(lugar, ModelosColonia.Item(tipo), Metal, _esqueleto.GetBoneGlobalRest(_esqueleto.FindBone(lugar)));
            return new Peca(item, [presa.GetParent<Node3D>()], presa, null);
        }
        if (ModelosSoldado.Lanca(nome))
        {
            var (malha, naMao) = ModelosSoldado.Arma(nome);
            var arma = Prender(lugar, malha, null, naMao);
            (_naPalma, _recuada) = (arma.Transform, 0f);
            var costas = Prender("peito", malha, null, new Transform3D(new Basis(Vector3.Forward, 0.45f), new Vector3(-0.05f, 0.7f, 0.5f)));
            return new Peca(item, [arma.GetParent<Node3D>(), costas.GetParent<Node3D>()], arma, costas);
        }
        if (ModelosSoldado.Espada(nome))
        {
            var (malha, naMao) = ModelosSoldado.Arma(nome);
            var arma = Prender(lugar, malha, null, naMao);
            // No trabalho e ao carregar, a lâmina fica voltada para baixo ao lado da barriga.
            var quadril = _esqueleto.GetBoneGlobalRest(_esqueleto.FindBone("quadril"));
            var guardada = Prender("quadril", malha, null, new Transform3D(new Basis(Vector3.Forward, Mathf.Pi - 0.18f), quadril.Origin + new Vector3(0.42f, 0.2f, 0.24f)));
            _naCintura = guardada.Position;
            return new Peca(item, [arma.GetParent<Node3D>(), guardada.GetParent<Node3D>()], arma, guardada);
        }
        var partes = new List<Node3D>();
        foreach (var parte in (string[])[nome, nome + "_longe"])
        {
            var malha = ModelosSoldado.Vestida(parte, lugar == "peito" ? _cristal : null);
            Alternar(malha, parte != nome);
            // A sombra do corpo já tem quase o mesmo contorno da couraça.
            if (lugar == "peito" && parte == nome) malha.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            _esqueleto.AddChild(malha);
            partes.Add(malha);
        }
        return new Peca(item, [.. partes], (MeshInstance3D)partes[0], null);
    }

    private void MostrarCarga(Gelmo gelmo)
    {
        var agora = gelmo.Item is { } item ? (item.Tipo, item.Quantidade) : default;
        if (agora == _levando) return;
        _levando = agora;
        _naMochila.Visible = agora.Tipo is not null;
        if (agora.Tipo is not null) (_cargaDePerto.Mesh, _cargaDeLonge.Mesh) = ModelosCarga.Montar(_catalogo[agora.Tipo], agora.Quantidade);
        // Só o que pode ir nas mãos, e um modelo por tipo para todos os Gelmos.
        if (agora.Tipo is not null && CabeNasMaos(agora.Tipo, agora.Quantidade))
        {
            if (!ModelosNasMaos.TryGetValue(agora.Tipo!, out var peca)) ModelosNasMaos.Add(agora.Tipo!, peca = ModelosColonia.Item(_catalogo[agora.Tipo!]));
            _naMaos.Mesh = peca;
            // A peça do chão pode ser maior do que o abraço: nas mãos ela encolhe até caber.
            _naMaos.Scale = Vector3.One * Mathf.Min(1f, LarguraNasMaos / peca.GetAabb().GetLongestAxisSize());
            // A segunda vai deitada em cima da primeira.
            (_segundaNaMao.Mesh, _segundaNaMao.Position) = (peca, new Vector3(0f, peca.GetAabb().Size.Y, 0f));
            _segundaNaMao.Visible = agora.Quantidade == 2;
        }
        _cargaMiuda.Visible = _naMochila.Visible;
        _cargaMiuda.Mesh = _cargaDeLonge.Mesh;
    }

    /// <summary>Até duas barras vão nas mãos. Pedra, tábua e tronco vão sempre na mochila.</summary>
    private bool CabeNasMaos(string tipo, int quantidade) => quantidade is 1 or 2 && _catalogo[tipo].Forma == "barra";

    /// <summary>Vai nas mãos o que cabe nelas, se não estão ocupadas com arma ou ferramenta de guerra.</summary>
    private bool LevaNasMaos(Gelmo gelmo)
    {
        if (gelmo.Item is not { } item || !CabeNasMaos(item.Tipo, item.Quantidade)) return false;
        if (gelmo.Tarefa?.Tipo is TipoTarefa.Cavar or TipoTarefa.Coletar || _arco is not null || _pecas.ContainsKey("antebraco_e")) return false;
        foreach (var peca in _pecas.Values)
            if (peca.Guardado is not null) return false;
        return true;
    }

    /// <summary>A peça fica entre as duas mãos, onde quer que a animação as ponha.</summary>
    private void PorNasMaos()
    {
        if (!_naMaos.Visible) return;
        var meio = (_esqueleto.GetBoneGlobalPose(_maos.Direita).Origin + _esqueleto.GetBoneGlobalPose(_maos.Esquerda).Origin) / 2f;
        var aqui = ToLocal(_esqueleto.ToGlobal(meio));
        _naMaos.Position = aqui + new Vector3(0f, 0.04f, -0.16f) - _naMaos.Mesh.GetAabb().GetCenter() * _naMaos.Scale;
    }

    /// <summary>
    /// Perto da câmera tudo se move em todo quadro. De longe a animação anda aos saltos, e de muito longe o esqueleto para:
    /// uma malha só, de poucos triângulos, balança no lugar dele.
    /// </summary>
    private void Detalhar(float distancia, float delta)
    {
        var miudo = distancia > (_miudo.Visible ? TrocaPeloMiudo - FolgaDaTroca : TrocaPeloMiudo);
        if (miudo != _miudo.Visible) (_miudo.Visible, _modelo.Visible, _pes.Active) = (miudo, !miudo, !miudo);
        _atrasado += delta;
        if (distancia > TrocaPeloLeve && _atrasado < PassoDeLonge) return;
        // Mesmo com o esqueleto escondido, o relógio da animação continua: o som do trabalho depende dele.
        _animacao.Advance(_atrasado);
        _atrasado = 0f;
        if (!miudo) return;
        var fase = (float)(_animacao.CurrentAnimationPosition / _animacao.CurrentAnimationLength) * Mathf.Tau;
        var mexe = !((string)_animacao.CurrentAnimation).StartsWith("parado");
        _miudo.Position = new Vector3(0f, mexe ? 0.05f * Mathf.Abs(Mathf.Sin(fase)) : 0f, 0f);
        _miudo.Rotation = new Vector3(0f, 0f, mexe ? 0.07f * Mathf.Sin(fase) : 0f);
    }

    /// <summary>Prende uma peça rígida a um osso, no lugar dado em relação ao Gelmo em repouso.</summary>
    private MeshInstance3D Prender(string osso, Mesh malha, Material? material, Transform3D lugar)
    {
        var presilha = new BoneAttachment3D { BoneName = osso };
        _esqueleto.AddChild(presilha);
        var modelo = new MeshInstance3D { Mesh = malha, MaterialOverride = material, Transform = _esqueleto.GetBoneGlobalRest(_esqueleto.FindBone(osso)).AffineInverse() * lugar };
        presilha.AddChild(modelo);
        return modelo;
    }

    /// <summary>De perto aparece a malha completa; de longe, a leve.</summary>
    private static void Alternar(MeshInstance3D malha, bool leve)
    {
        if (leve) (malha.VisibilityRangeBegin, malha.VisibilityRangeBeginMargin) = (TrocaPeloLeve, FolgaDaTroca);
        else (malha.VisibilityRangeEnd, malha.VisibilityRangeEndMargin) = (TrocaPeloLeve, FolgaDaTroca);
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
            if (forma is "arco" or "besta" || ModelosSoldado.Espada(forma) || ModelosSoldado.Lanca(forma) || ModelosSoldado.Escudo(forma))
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

    /// <summary>Numa escada: a velocidade da subida, negativa descendo. Nulo fora dela.</summary>
    public float? Subida { get; set; }

    /// <summary>O movimento de cada trabalho. Obra, oficina e luta usam o martelo.</summary>
    private static string Golpe(Gelmo gelmo, Tarefa tarefa) => tarefa.Tipo switch
    {
        // A martelada acompanha a altura da peça em relação aos pés.
        TipoTarefa.Construir or TipoTarefa.Reparar => (tarefa.Destino.Y - gelmo.Celula.Y) switch { <= 0 => "martelar_baixo", 1 => "martelar", _ => "martelar_alto" },
        TipoTarefa.Cavar => "minerar",
        TipoTarefa.Plantar => "plantar",
        TipoTarefa.ColherMel => "colher",
        TipoTarefa.Coletar => tarefa.Categoria switch { Categoria.Cortar => "cortar", Categoria.Colher or Categoria.Alimento => "colher", _ => "minerar" },
        _ => "talhar",
    };

    /// <summary>A versão do movimento para quem leva lança, espada ou escudo. Os outros movimentos ficam como estão.</summary>
    private string ComArmas(string nome, bool golpeia, bool emLuta)
    {
        var arma = _pecas.TryGetValue("mao_d", out var peca) ? _catalogo[peca.Item.Tipo].Forma : "";
        var (lanca, espada, escudo) = (ModelosSoldado.Lanca(arma), ModelosSoldado.Espada(arma), _pecas.ContainsKey("antebraco_e"));
        if (golpeia && nome == "talhar") return lanca ? "estocar" : espada ? "golpear" : nome;
        if (nome is not ("parado" or "andar" or "correr" or "passear" or "pular_cima" or "pular_baixo")) return nome;
        if (espada && emLuta && nome is "andar" or "correr") return nome + "_espada";
        return (lanca, escudo) switch { (true, true) => nome + "_lanca_escudo", (true, false) => nome + "_lanca", (false, true) => nome + "_escudo", _ => nome };
    }

    private float Duracao(string nome) => (float)_animacao.GetAnimation(nome).Length;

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

        // Indo buscar um item e parado sobre ele: está pegando.
        var pega = gelmo.Trabalhando && !luta && gelmo.Tarefa?.Item is { } alvo && alvo != gelmo.Item;
        if (pega) anda = false;

        var nasMaos = LevaNasMaos(gelmo);
        var (nome, ritmo) = (anda, gelmo.Item is not null, trabalha) switch
        {
            (true, true, _) when nasMaos => ("andar_maos", velocidade / PassoComCarga),
            // O pé recua na mesma velocidade em que o corpo avança, para não escorregar.
            (true, true, _) => ("andar_mochila", velocidade / PassoComCarga),
            (true, false, true) when gelmo.Tarefa?.Tipo == TipoTarefa.Empurrar => ("empurrar", velocidade / PassoDeEmpurrar),
            (true, false, _) when gelmo.Passeando => ("passear", velocidade / PassoDePasseio),
            (true, false, _) when gelmo.Inimigo is not null => ("correr", velocidade / PassoCorrendo),
            (true, false, _) => ("andar", velocidade / PassoNormal),
            // A manivela tem sempre a mesma velocidade: a máquina inteira anda com ela.
            (false, false, true) when !luta && NoPosto(gelmo) && gelmo.Tarefa!.Posto!.Tipo.Maquina => ("manivela", 1f),
            // Juntando na bolsa, ele minera e colhe com a carga nas costas.
            (false, var cheio, true) when !cheio || gelmo.Tarefa?.Tipo is TipoTarefa.Cavar or TipoTarefa.Coletar or TipoTarefa.Construir or TipoTarefa.Reparar => (!luta && NoPosto(gelmo) && !gelmo.Tarefa!.Posto!.Tipo.SobEncomenda ? "serrar" : luta ? "talhar" : Golpe(gelmo, gelmo.Tarefa!), gelmo.ComFome ? 0.7f : 1f),
            (false, true, _) => (nasMaos ? "parado_maos" : "parado_mochila", 1f),
            _ => ("parado", 1f),
        };
        // O tiro segue o relógio da simulação: a mão solta a corda quando a flecha parte.
        var preparo = 0f;
        if (gelmo.Atirando && !anda && _arco is not null && _catalogo[_pecas["mao_e"].Item.Tipo].Equipamento?.Tiro is { } tiro)
        {
            preparo = Mathf.Min(gelmo.Preparo / tiro.Intervalo, 1f);
            var (dura, agora) = ((float)_animacao.GetAnimation(_arco.Animacao).Length, _animacao.CurrentAnimation == _arco.Animacao ? (float)(_animacao.CurrentAnimationPosition / _animacao.CurrentAnimationLength) : preparo);
            var atraso = Mathf.PosMod(preparo - agora + 0.5f, 1f) - 0.5f;
            if (Mathf.Abs(atraso) > 0.25f && preparo < 1f) _animacao.Seek(preparo * dura);
            // Com o tiro pronto e sem precisar soltar, segura a corda.
            (nome, ritmo) = (_arco.Animacao, preparo >= 1f && agora > 0.95f ? 0f : Mathf.Max(0f, dura / tiro.Intervalo + atraso * dura * 3f));
        }
        if (pega) (nome, ritmo) = ("pegar", 1f);
        if (Subida is { } sobe && !gelmo.Tonto) (nome, ritmo) = ("escalar", sobe / PassoNaEscada);
        if (gelmo.Tonto) (nome, ritmo) = (gelmo.Item is null ? "parado" : "parado_mochila", 1.5f);
        // Quem marca o tempo do pulo é o avanço do Gelmo, e não o relógio da animação.
        else if (Pulo is { } pulo) (nome, ritmo) = ((pulo.ParaCima ? "pular_cima" : "pular_baixo") + (gelmo.Item is null ? "" : "_mochila"), 0f);

        var giro = Rotation.Y;
        if (delta > 0f && Mathf.Abs(Mathf.AngleDifference(_giroAntes, giro)) / delta > GiroQueViraOsPes) _virando = TempoVirando;
        else _virando -= delta;
        _giroAntes = giro;
        if (_virando > 0f && !anda && nome == "parado" && !gelmo.Tonto) ritmo = 1f;
        if (_virando > 0f && !anda && nome == "parado" && !gelmo.Tonto) nome = "virar";

        // Colher começa abaixando e, parando ali mesmo, termina levantando.
        _faltaColher -= delta;
        if (nome == "colher")
        {
            if (_colhendo is 0 or 3) (_colhendo, _faltaColher) = (1, Duracao("colher_comeco"));
            if (_colhendo == 1 && _faltaColher > 0f) nome = "colher_comeco";
            else _colhendo = 2;
        }
        else if (_colhendo != 0 && !anda && nome is "parado" or "parado_mochila" or "virar")
        {
            if (_colhendo != 3) (_colhendo, _faltaColher) = (3, Duracao("colher_fim"));
            if (_faltaColher > 0f) (nome, ritmo) = ("colher_fim", 1f);
            else _colhendo = 0;
        }
        else _colhendo = 0;

        nome = ComArmas(nome, luta && !anda && !gelmo.Tonto, gelmo.Inimigo is not null);

        if (_levantada < 1f) (nome, ritmo) = gelmo.Sentado && _levantada <= 0.5f ? ("sentado", 1f) : ("levantar", 0f);

        _pes.Andando = nome == "empurrar" || nome.StartsWith("andar") || nome.StartsWith("correr") || nome.StartsWith("passear");
        if (_animacao.CurrentAnimation != nome)
        {
            // Vindo do corpo tombado inteiro, a pose já é a mesma: misturar as duas o poria em pé por um instante.
            _animacao.Play(nome, nome == "levantar" && _levantada < 0.3f ? 0f : Pulo is not null || nome == "pegar" ? 0.08f : nome == "cortar" || _animacao.CurrentAnimation == "cortar" ? TransicaoDoCorte : Transicao);
            // A serra já soa na primeira ida.
            _momento = nome == "serrar" ? 1.0 : nome == "manivela" ? VoltaInicial : 0.0;
            if (nome == "manivela") _animacao.Seek(VoltaInicial * _animacao.CurrentAnimationLength);
            else if (nome is "atirar" or "besta") _animacao.Seek(preparo * _animacao.CurrentAnimationLength);
            // Cada um começa num ponto do ciclo, para a colônia não marchar em coro. O golpe começa do início.
            else if (Pulo is null && nome is not ("talhar" or "martelar" or "martelar_baixo" or "martelar_alto" or "pegar" or "serrar" or "cortar" or "minerar" or "plantar" or "colher" or "colher_comeco" or "colher_fim" or "virar" or "levantar" or "sentado" or "golpear" or "estocar")) _animacao.Seek(GD.Randf() * _animacao.CurrentAnimationLength);
        }
        // O machado acerta no instante em que a simulação conta o golpe.
        if (nome == "cortar")
        {
            var atraso = Mathf.PosMod(gelmo.Trabalho / Colonia.DuracaoDoGolpe - (float)(_animacao.CurrentAnimationPosition / _animacao.CurrentAnimationLength) + 0.5f, 1f) - 0.5f;
            if (Mathf.Abs(atraso) > 0.15f) _animacao.Seek(gelmo.Trabalho % Colonia.DuracaoDoGolpe / Colonia.DuracaoDoGolpe * _animacao.CurrentAnimationLength);
            else ritmo = Mathf.Max(0f, ritmo + atraso * 3f);
        }
        // A lança espera recuada e avança na hora em que o inimigo entra ou sai: quem diz o momento é a simulação.
        if (nome == "estocar")
        {
            if (_estocada < 0f) _estocada = gelmo.Movimento;
            _estocada = Mathf.PosMod(_estocada + (Mathf.PosMod(gelmo.Movimento - _estocada + 0.5f, 1f) - 0.5f) * (1f - Mathf.Exp(-30f * delta)), 1f);
            // Com ritmo zero a passagem do andar para a estocada também pararia, com a lança ainda em pé.
            _animacao.Seek(_estocada * _animacao.CurrentAnimationLength);
            ritmo = 1f;
        }
        else _estocada = -1f;
        // O mesmo com a espada: a simulação conta o golpe e zera o preparo.
        if (nome == "golpear")
        {
            var parte = (gelmo.Preparo / Colonia.IntervaloDoGolpe + Acerta) % 1f;
            var atraso = Mathf.PosMod(parte - (float)(_animacao.CurrentAnimationPosition / _animacao.CurrentAnimationLength) + 0.5f, 1f) - 0.5f;
            if (Mathf.Abs(atraso) > 0.2f) _animacao.Seek(parte * _animacao.CurrentAnimationLength);
            else ritmo = Mathf.Max(0f, ritmo + atraso * 3f);
        }
        // Pegar não se repete: acompanha o relógio da simulação. O ritmo fica em 1, porque com zero a passagem para ele pararia.
        if (nome == "pegar") _animacao.Seek(Mathf.Min(gelmo.Trabalho / Colonia.DuracaoDoManuseio, 0.999f) * _animacao.CurrentAnimationLength);
        _animacao.SpeedScale = nome == "pegar" ? 1f : ritmo;
        if (nome is "colher_comeco" or "colher_fim") _animacao.Seek(Mathf.Clamp(1f - _faltaColher / Duracao(nome), 0f, 0.999f) * _animacao.CurrentAnimationLength);
        if (nome == "levantar") _animacao.Seek(Mathf.Min(_levantada, 0.999f) * _animacao.CurrentAnimationLength);
        if (Pulo is { } agora_ && nome.StartsWith("pular")) _animacao.Seek(agora_.Parte * _animacao.CurrentAnimationLength);
        var momento = nome is "talhar" or "martelar" or "martelar_baixo" or "martelar_alto" or "serrar" or "manivela" or "cortar" or "minerar" or "plantar" or "colher" or "golpear" or "estocar" ? _animacao.CurrentAnimationPosition / _animacao.CurrentAnimationLength : 0.0;
        if (nome == "serrar") momento = momento * Serradas % 1.0;
        var batida = nome == "cortar" ? Colonia.InstanteDoGolpe / Colonia.DuracaoDoGolpe : nome is "golpear" or "estocar" ? Acerta : Batida;
        if (nome == "serrar" ? momento < _momento : _momento < batida && momento >= batida) Bateu?.Invoke();
        _momento = momento;
        if (nome == "serrar" && _serra is null)
        {
            var (malha, naMao) = ModelosArmazem.Serra;
            _serra = Prender("mao_d", malha, null, naMao);
        }
        if (_serra is not null) _serra.Visible = nome == "serrar";
        // O martelo equipado sai da mão enquanto ela segura a serra ou a manivela.
        var comMartelo = false;
        var naFrente = nasMaos && (nome is "andar_maos" or "parado_maos" || nome.StartsWith("pular") && nome.EndsWith("_mochila"));
        _naMaos.Visible = naFrente && !_miudo.Visible;
        _naMochila.Visible = gelmo.Item is not null && !naFrente;
        var maosLivres = !naFrente && nome is not ("escalar" or "pegar" or "empurrar" or "serrar" or "manivela" or "cortar" or "minerar" or "plantar" or "colher" or "colher_comeco" or "colher_fim");
        (_machado.Visible, _picareta.Visible) = (nome == "cortar", nome == "minerar");
        if (_pecas.TryGetValue("mao_d", out var naMaoDireita) && naMaoDireita.Guardado is null)
        {
            comMartelo = naMaoDireita.Modelo == _martelo && maosLivres && gelmo.Item is null;
            naMaoDireita.Modelo.Visible = maosLivres;
        }
        if (naMaoDireita is { Guardado: { } nasCostas } && ModelosSoldado.Lanca(_catalogo[naMaoDireita.Item.Tipo].Forma))
        {
            (naMaoDireita.Modelo.Visible, nasCostas.Visible) = nome == "estocar" || nome.Contains("_lanca") ? (true, false) : (false, true);
            _recuada = Mathf.MoveToward(_recuada, nome == "estocar" ? 1f : 0f, delta / Transicao);
            naMaoDireita.Modelo.Transform = _naPalma * new Transform3D(Basis.Identity, new Vector3(0f, Recuo * _recuada, 0f));
        }
        // Nos movimentos que não cuidam do escudo, ele volta ao lado do braço.
        if (_pecas.ContainsKey("antebraco_e") && !(nome.EndsWith("_escudo") || nome is "golpear" or "estocar" or "andar_espada" or "correr_espada")) _esqueleto.ResetBonePose(_ossoDoEscudo);
        var armado = false;
        foreach (var peca in _pecas.Values) armado |= peca.Guardado is not null;
        _martelo.Visible = comMartelo || (gelmo.Inimigo is not null && !armado && (_arco is null || (gelmo.Trabalhando && !gelmo.Atirando))) || (nome == "talhar" || nome.StartsWith("martelar")) && gelmo.Inimigo is null && gelmo.Tarefa is { Tipo: TipoTarefa.Cavar or TipoTarefa.Produzir or TipoTarefa.Construir or TipoTarefa.Coletar or TipoTarefa.Reparar } tarefa &&
            tarefa.Categoria is not (Categoria.Colher or Categoria.Alimento) && tarefa.Posto is not { Pronto: true, Receita.Nasce: true };
    }
}
