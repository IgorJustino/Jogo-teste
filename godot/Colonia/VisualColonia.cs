using System;
using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Mostra Gelmos e itens, com um texto sobre cada Gelmo dizendo o que faz ou por que parou.</summary>
public partial class VisualColonia : Node3D
{
    private static readonly Color CorDaAtividade = new("f4ead6");
    private const float PisoDosPostos = 0.06f;
    internal static readonly Color CorDoProblema = new("ffb347");

    private sealed class Boneco
    {
        public required Node3D Raiz { get; init; }
        public required BonecoGelmo Corpo { get; init; }
        public required Label3D Texto { get; init; }
        public required MeshInstance3D Anel { get; init; }
        public required Node3D Estrelas { get; init; }
        public Pulo Pulo { get; } = new();
        public Escalada Escalada { get; } = new();
        /// <summary>De 0 a 1: quanto o corpo já se ajeitou na escada.</summary>
        public float NaEscada { get; set; }
        public (int X, int Z) Muro { get; set; }
        public (TipoTarefa? Tarefa, string? Descricao, Item? Item, Motivo Motivo, bool Tonto, bool ComFome, bool Comendo, int Saude, (bool DeGuarda, bool Atirando, int Flechas, Motivo Aviso) Armas) Mostrado { get; set; } = (null, null, null, (Motivo)(-1), false, false, false, 0, default);
    }

    private readonly Dictionary<Gelmo, Boneco> _bonecos = [];
    private readonly Dictionary<Oco, VisualOco> _ocos = [];
    private readonly PedrasNoAr _pedrasNoAr = new();
    private readonly Dictionary<Item, MeshInstance3D> _itens = [];
    // O que a malha de cada monte mostra: ela só é trocada quando isso muda.
    private readonly Dictionary<Item, (int Quantidade, bool NaCaixa, int Lado)> _mostrados = [];
    private readonly Dictionary<string, ArrayMesh> _modelosDeItens = [];
    // Onde fica o que se guarda em cada célula de posto: o meio do lugar, que pode ter 2x2, na altura do piso.
    private readonly Dictionary<Celula, (Vector3 Meio, int Lado)> _lugares = [];
    private readonly Dictionary<Celula, float> _giroDoLugar = [];
    // Lugares com caixote.
    private readonly HashSet<Celula> _caixas = [];
    // As células das obras por terminar.
    private readonly HashSet<Celula> _emObra = [];
    // Lugares das bancadas: ali quem desenha as folhas e a peça pronta é a própria máquina.
    private readonly HashSet<Celula> _naBancada = [], _noForno = [], _naBigorna = [];
    // As flechas no ar.
    private readonly Dictionary<string, MultiMesh> _flechas = [];
    private readonly MultiMesh _caixotes = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
    private readonly StandardMaterial3D _material = new()
    {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = 0.9f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private readonly StandardMaterial3D _brilhoDoCoracao = new()
    {
        VertexColorUseAsAlbedo = true,
        EmissionEnabled = true,
        Emission = new Color("ff9a2e"),
        Roughness = 0.25f,
        RimEnabled = true,
    };

    private Colonia _colonia = null!;
    private CatalogoItens _catalogo = null!;
    private MeshInstance3D _anelDoItem = null!;
    private sealed class VisualDePosto
    {
        public required MeshInstance3D Modelo { get; init; }
        public required Label3D Texto { get; init; }
        public OmniLight3D? Luz { get; set; }
        public MeshInstance3D? Chama { get; set; }
        public MeshInstance3D? Cristal { get; set; }
        public VisualPorta? Porta { get; set; }
        public VisualSerraria? Serraria { get; set; }
        public VisualBancada? Bancada { get; set; }
        public VisualCasulo? Casulo { get; set; }
        public VisualForno? Forno { get; set; }
        public VisualForja? Forja { get; set; }
        public VisualArmeiro? Armeiro { get; set; }
        public VisualBancadaDeArco? BancadaDeArco { get; set; }
        /// <summary>A mesma nas duas metades da bancada; quem a desenha é a principal.</summary>
        public VisualBancadaAvancada? Avancada { get; set; }
        public VisualCaixaDeFlechas? CaixaDeFlechas { get; set; }
        public VisualColmeia? Colmeia { get; set; }
        public VisualSentinela? Sentinela { get; set; }
        public MeshInstance3D? Vaso { get; set; }
        public string? NoVaso { get; set; }
        /// <summary>A luz da lanterna. Só as mais perto da câmera ficam acesas de verdade; o vidro de todas brilha.</summary>
        public OmniLight3D? Lanterna { get; set; }
        /// <summary>Segundos que o texto do casulo mostra, ou -1.</summary>
        public int Resta { get; set; } = -1;
        /// <summary>Da árvore-mãe, que cresce. Zero até ser mostrada pela primeira vez.</summary>
        public float Tamanho { get; set; }
        public bool Pronto { get; set; }
        /// <summary>Da obra: a caixa translúcida na cor do setor.</summary>
        public MeshInstance3D? Caixa { get; set; }
        public Material? Obra { get; set; }
    }

    private readonly Dictionary<Posto, VisualDePosto> _postos = [];
    private readonly Dictionary<TipoTarefa, MultiMesh> _obras = [];
    private readonly AreaDeCavar _cavar = new() { Name = "AreaDeCavar" };
    private readonly MoldesMarcados _moldesMarcados = new() { Name = "MoldesMarcados" };
    // Marca amarela sobre cada tarefa urgente.
    private readonly MultiMesh _urgentes = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        Mesh = new PrismMesh { Size = new Vector3(0.4f, 0.4f, 0.4f) },
    };
    // Um lote por forma marcada para construção, e outro para as rachaduras das que não são caixas.
    private readonly Dictionary<(TipoForma Forma, bool Espelho), MultiMesh> _pecas = [];
    private readonly Dictionary<TipoForma, MultiMesh> _rachadurasDeEscada = [];
    private readonly ShaderMaterial _corDaPeca = new();
    private ShaderMaterial _obraDePedra = null!;
    /// <summary>As obras dentro do retângulo de seleção, em destaque.</summary>
    public IReadOnlySet<Tarefa> ObrasEscolhidas { private get; set; } = new HashSet<Tarefa>();
    private ShaderMaterial _racha = null!;
    private CatalogoBlocos _blocos = null!;
    private readonly MultiMesh _escadas = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
    // Uma casca fina por cima do bloco: rachar não obriga a refazer a malha do terreno.
    private readonly MultiMesh _rachaduras = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        UseCustomData = true,
        Mesh = new BoxMesh { Size = Vector3.One * 1.008f },
    };
    private readonly List<Item> _sumiram = [];
    private readonly TorasSoltas _toras = new() { Name = "TorasSoltas" };
    /// <summary>Uma tora caindo bateu em algo: onde e com que velocidade.</summary>
    public event System.Action<Vector3, float>? ToraBateu { add => _toras.Bateu += value; remove => _toras.Bateu -= value; }
    private double _esperaDasObras;
    private float _tempo;

    public HashSet<Gelmo> Selecionados { get; } = [];
    public Item? ItemSelecionado { get; set; }
    /// <summary>A obra aberta na ficha: a silhueta dela fica laranja.</summary>
    public Tarefa? ObraEscolhida { get; set; }
    public Posto? PostoEscolhido { get; set; }
    /// <summary>O setor que o jogador está olhando: só as obras em foco ficam coloridas.</summary>
    public Setor? SetorEmFoco { get; set; }

    private bool EmFoco(Tarefa t) => t == ObraEscolhida || ObrasEscolhidas.Contains(t) || (t.Setor is { } s && (s == SetorEmFoco || s == ObraEscolhida?.Setor));
    private bool EmFoco(Posto p) => p == PostoEscolhido || (p.Setor is { } s && s == SetorEmFoco);
    // Cavar e minerar: a marcação só aparece na tarefa escolhida; nas outras fica só o crachá.
    // Sem setor não há como escolher depois, então continua à vista.
    private bool Escondida(Tarefa t) => t.Setor is not null && !EmFoco(t);
    /// <summary>O clique no crachá de um setor. Só vale sem ferramenta na mão, para não roubar o clique dela.</summary>
    public Action<Setor>? AoEscolherSetor { get; set; }
    /// <summary>Clique no crachá de um serviço com Gelmos escolhidos.</summary>
    public Action<Setor>? AoDesignar { get; set; }
    public bool CrachasClicaveis { get; set; }

    /// <summary>Um Gelmo acabou de bater no que está trabalhando.</summary>
    public event System.Action<Gelmo>? GelmoBateu;

    /// <summary>O id do bloco nesta célula, ou null se há só ar.</summary>
    public string? TipoDoBloco(Celula c) => _colonia.Mundo.Obter(c.X, c.Y, c.Z) is var bloco && bloco != CatalogoBlocos.Ar ? _blocos[bloco].Id : null;

    public void Iniciar(Colonia colonia, Catalogos catalogos, Texture2D rachaduras)
    {
        (_colonia, _catalogo, _blocos) = (colonia, catalogos.Itens, catalogos.Blocos);
        _anelDoItem = CriarAnel(0.5f, new Color("ffe08a"));
        AddChild(_anelDoItem);
        AddChild(_toras);
        _toras.Iniciar(colonia);
        AddChild(_cavar);
        AddChild(_moldesMarcados);
        _moldesMarcados.Iniciar(VisualPecas.Modelo(_blocos, catalogos.Formas["base:escada"]));
        CriarFantasmas(TipoTarefa.Coletar, new Color(1f, 0.6f, 0.25f, 0.85f), 0.94f);
        // Uma caixa cobriria a planta: a marca de colher é só uma moldura no chão, em volta dela.
        _obras[TipoTarefa.Coletar].Mesh = Moldura(0.98f, 0.09f);
        CriarFantasmas(TipoTarefa.Plantar, new Color(0.5f, 0.9f, 0.4f, 0.4f), 0.5f);
        VisualPecas.Pintar(_corDaPeca, new Color(1f, 1f, 1f, 0.72f), 0.94f);
        _obraDePedra = Silhueta.Envolver(_corDaPeca);
        // O bloco a construir já aparece como a pedra que vai ser.
        _obras.Add(TipoTarefa.Construir, new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = VisualPecas.Modelo(_blocos, catalogos.Formas["base:inteiro"]) });
        AddChild(new MultiMeshInstance3D { Multimesh = _obras[TipoTarefa.Construir], MaterialOverride = _obraDePedra, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _escadas.Mesh = ModelosColonia.Escada();
        _caixotes.Mesh = ModelosArmazem.Caixote;
        foreach (var tipo in _catalogo.Todos)
        {
            if (tipo.Flecha <= 0f) continue;
            _flechas[tipo.Id] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = ModelosArqueiro.Flecha(tipo.Id), InstanceCount = 32, VisibleInstanceCount = 0 };
            AddChild(new MultiMeshInstance3D { Multimesh = _flechas[tipo.Id], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        foreach (var tipo in catalogos.Postos.Values)
        {
            if (tipo.Sentinela is null) continue;
            _flechas[tipo.Id] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = VisualSentinela.Faisca, InstanceCount = 8, VisibleInstanceCount = 0 };
            AddChild(new MultiMeshInstance3D { Multimesh = _flechas[tipo.Id], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        AddChild(_pedrasNoAr);
        AddChild(new MultiMeshInstance3D { Multimesh = _caixotes });
        AddChild(new MultiMeshInstance3D { Multimesh = _urgentes, MaterialOverride = MaterialFantasma(new Color(1f, 0.8f, 0.2f, 0.9f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddChild(new MultiMeshInstance3D { Multimesh = _escadas, MaterialOverride = _material });

        _racha = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/rachadura.gdshader") };
        _racha.SetShaderParameter("desenho", rachaduras);
        AddChild(new MultiMeshInstance3D { Multimesh = _rachaduras, MaterialOverride = _racha, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        foreach (var gelmo in colonia.Gelmos) CriarBoneco(gelmo);
        colonia.GelmoNasceu += AoNascer;
        colonia.OcoCaiu += AoCairOco;
        colonia.Golpeou += AoGolpear;
    }

    private void AoNascer(Gelmo gelmo)
    {
        CriarBoneco(gelmo);
        // Sai do casulo de costas para ele.
        _bonecos[gelmo].Corpo.Rotation = new Vector3(0, Mathf.Pi, 0);
        _bonecos[gelmo].Corpo.Nascer();
    }

    private void AoCairOco(Oco oco)
    {
        if (_ocos.Remove(oco, out var visual)) visual.Cair();
    }

    private void AoGolpear(System.Numerics.Vector3 onde) => Faiscar(ParaGodot(onde));

    public override void _ExitTree()
    {
        if (_colonia is null) return;
        _colonia.GelmoNasceu -= AoNascer;
        _colonia.OcoCaiu -= AoCairOco;
        _colonia.Golpeou -= AoGolpear;
    }

    private void CriarBoneco(Gelmo gelmo)
    {
        var raiz = new Node3D { Name = gelmo.Nome };
        var corpo = new BonecoGelmo { IdDoGelmo = gelmo.Id };
        corpo.Iniciar(_catalogo);
        corpo.Bateu += () => GelmoBateu?.Invoke(gelmo);
        var anel = CriarAnel(0.55f, new Color("fff3c4"));
        var texto = CriarTexto(new Vector3(0, 2.2f, 0));
        raiz.AddChild(corpo);
        raiz.AddChild(anel);
        raiz.AddChild(texto);
        var estrelas = CriarEstrelas();
        raiz.AddChild(estrelas);
        AddChild(raiz);
        _bonecos.Add(gelmo, new Boneco { Raiz = raiz, Corpo = corpo, Texto = texto, Anel = anel, Estrelas = estrelas });
    }

    /// <summary>Lascas curtas no ponto em que um golpe acertou.</summary>
    private void Faiscar(Vector3 onde)
    {
        var faiscas = new CpuParticles3D
        {
            Position = onde, OneShot = true, Emitting = true, Amount = 9, Lifetime = 0.35, Explosiveness = 1f, Spread = 180f,
            InitialVelocityMin = 1.5f, InitialVelocityMax = 3.5f, Gravity = new Vector3(0, -9f, 0), Mesh = new BoxMesh { Size = Vector3.One * 0.05f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("ffd98a"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(faiscas);
        faiscas.Finished += faiscas.QueueFree;
    }

    /// <summary>A árvore-mãe cresce para trás e para cima: a boca do oco e a saída das sementes ficam no lugar.</summary>
    private void CrescerArvore(Posto posto, VisualDePosto visual, float delta)
    {
        var alvo = 1f + 0.12f * _colonia.EstagioDaArvore;
        if (visual.Tamanho == alvo) return;
        // Ao abrir a partida, já aparece no tamanho certo.
        visual.Tamanho = visual.Tamanho == 0f ? alvo : Mathf.MoveToward(visual.Tamanho, alvo, 0.03f * delta);
        var fixo = new Vector3(1.5f, 0f, 2f);
        visual.Modelo.Scale = Vector3.One * visual.Tamanho;
        visual.Modelo.Position = NoMapa(posto).Origin + NoMapa(posto).Basis * (fixo * (1f - visual.Tamanho));
    }

    private void AtualizarFlechas(float mistura)
    {
        foreach (var (tipo, lote) in _flechas)
        {
            var total = 0;
            foreach (var flecha in _colonia.Flechas) if (flecha.Tipo == tipo) total++;
            // Mudar o tamanho apaga o que havia: por isso vem antes de preencher.
            if (lote.InstanceCount < total) lote.InstanceCount = total * 2;
            if (lote.VisibleInstanceCount != total) lote.VisibleInstanceCount = total;
            var vaga = 0;
            for (var i = 0; total > 0 && i < _colonia.Flechas.Count; i++)
            {
                if (_colonia.Flechas[i].Tipo != tipo) continue;
                var depois = (mistura - 1f) * Colonia.DuracaoDoTick;
                var (onde, adiante) = (ParaGodot(_colonia.Flechas[i].Em(depois)), ParaGodot(_colonia.Flechas[i].Em(depois + 0.02f)));
                // No último instante ela já não anda: vale o rumo desde o arco.
                var rumo = onde.DistanceSquaredTo(adiante) > 1e-5f ? adiante - onde : onde - ParaGodot(_colonia.Flechas[i].De);
                var giro = rumo.LengthSquared() < 1e-6f ? Basis.Identity : Basis.LookingAt(rumo, Mathf.Abs(rumo.Normalized().Y) > 0.98f ? Vector3.Right : Vector3.Up);
                lote.SetInstanceTransform(vaga++, new Transform3D(giro.Scaled(Vector3.One * ModelosArqueiro.Escala), onde));
            }
        }
    }

    private void AtualizarOcos(float mistura, float delta, Vector3 camera)
    {
        foreach (var oco in _colonia.Ocos)
        {
            if (!_ocos.TryGetValue(oco, out var visual))
            {
                _ocos.Add(oco, visual = new VisualOco(oco, _brilhoDoCoracao, CriarTexto(new Vector3(0, 2.35f, 0))));
                AddChild(visual);
            }
            visual.Atualizar(_colonia, oco, mistura, delta, camera);
            visual.Visible = !Corte.Esconde(oco.Posicao.Y);
        }
    }

    /// <summary>Onde o Gelmo está desenhado agora.</summary>
    public Vector3 LugarDe(Gelmo gelmo) => _bonecos.TryGetValue(gelmo, out var boneco) ? boneco.Raiz.Position : ParaGodot(gelmo.Posicao);

    /// <summary>Mistura vai de 0 (tick anterior) a 1 (tick atual).</summary>
    public void Atualizar(float mistura, float delta)
    {
        var camera = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero;
        foreach (var (gelmo, boneco) in _bonecos)
        {
            var pes = System.Numerics.Vector3.Lerp(gelmo.PosicaoAnterior, gelmo.Posicao, mistura);
            pes.Y = _colonia.AlturaDosPes(gelmo, pes);
            var velocidade = (gelmo.Posicao - gelmo.PosicaoAnterior).Length() * Colonia.TicksPorSegundo;
            var naPonte = VisualPontes.Ajustar(_colonia, ParaGodot(pes));
            var lugar = boneco.Pulo.Ajustar(_colonia, gelmo, boneco.Escalada.Ajustar(_colonia, gelmo, naPonte, velocidade));
            boneco.Raiz.Position = boneco.Pulo.Parte is null && !gelmo.Caindo && !gelmo.Voando ? VisualTrilhos.Ajustar(_colonia, lugar) : lugar;
            boneco.Raiz.Visible = !Corte.Esconde(lugar.Y);
            boneco.Corpo.Pulo = boneco.Pulo.Parte is { } parte ? (parte, boneco.Pulo.ParaCima) : null;
            boneco.Anel.Visible = Selecionados.Contains(gelmo);

            var direcao = gelmo.Posicao - gelmo.PosicaoAnterior;
            var escalada = boneco.Escalada;
            boneco.Corpo.Subida = escalada.Subida;
            if (escalada.Parede is { } muro) boneco.Muro = muro;
            boneco.NaEscada = Mathf.MoveToward(boneco.NaEscada, escalada.Subida is null ? 0f : 1f, delta / 0.15f);
            // A barriga dele quase encosta na escada.
            boneco.Raiz.Position -= new Vector3(boneco.Muro.X, 0f, boneco.Muro.Z) * (0.06f * boneco.NaEscada);
            // A cabeceira da cama fica em -Z: de costas para ela, ele cai com a cabeça no travesseiro.
            if (BonecoGelmo.NaCama(gelmo))
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, Mathf.Pi, 1f - Mathf.Exp(-12f * delta)), 0);
            // Na escada, sempre de frente para o muro.
            else if (escalada.Parede is { } de)
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, Mathf.Atan2(-de.X, -de.Z), 1f - Mathf.Exp(-12f * delta)), 0);
            else if (new Vector2(direcao.X, direcao.Z).LengthSquared() > 1e-6f)
            {
                // Arremessado, voa de costas.
                var giro = Mathf.Atan2(-direcao.X, -direcao.Z) + (gelmo.Voando ? Mathf.Pi : 0f);
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, giro, 1f - Mathf.Exp(-12f * delta)), 0);
            }

            else if (gelmo.Inimigo is { } inimigo)
            {
                var ate = inimigo.Posicao - gelmo.Posicao;
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, Mathf.Atan2(-ate.X, -ate.Z) - (gelmo.Atirando ? boneco.Corpo.Mira : 0f), 1f - Mathf.Exp(-12f * delta)), 0);
            }

            // À mesa, come virado para ela.
            else if (gelmo.Tarefa is { Assento: not null, Posto: { } mesa } && Comendo(gelmo))
            {
                var noDesenho = NoMapa(mesa).AffineInverse() * ParaGodot(gelmo.Posicao);
                var giro = (noDesenho.X < mesa.Tipo.Largura / 2f ? -Mathf.Pi / 2f : Mathf.Pi / 2f) + Angulo(mesa);
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, giro, 1f - Mathf.Exp(-12f * delta)), 0);
            }

            // Quem tem lugar marcado no posto trabalha virado para o fundo dele.
            else if (BonecoGelmo.NoPosto(gelmo))
            {
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, Angulo(gelmo.Tarefa!.Posto!), 1f - Mathf.Exp(-12f * delta)), 0);
                if (_postos.TryGetValue(gelmo.Tarefa!.Posto!, out var oficina))
                {
                    if (oficina.Serraria is { } cavalete) cavalete.Quem = gelmo;
                    if (oficina.Forja is { } forja) forja.Quem = gelmo;
                    if (oficina.BancadaDeArco is { } mesaDeArco) mesaDeArco.Quem = gelmo;
                    oficina.Avancada?.Trabalha(gelmo, gelmo.Tarefa.Posto!);
                    if (oficina.Bancada is { } maquina) (maquina.Quem, boneco.Corpo.VoltaInicial) = (gelmo, maquina.Fracao);
                }
            }

            // Quem corta, minera, planta ou constrói olha para o que está fazendo.
            else if (gelmo is { Trabalhando: true, Tarefa: { Tipo: TipoTarefa.Cavar or TipoTarefa.Coletar or TipoTarefa.Plantar or TipoTarefa.Construir or TipoTarefa.Reparar } servico })
            {
                var ate = servico.Destino.Centro - gelmo.Posicao;
                if (new Vector2(ate.X, ate.Z).LengthSquared() > 0.1f)
                    boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, Mathf.Atan2(-ate.X, -ate.Z), 1f - Mathf.Exp(-12f * delta)), 0);
            }

            if (gelmo is { Trabalhando: true, Tarefa: { Tipo: TipoTarefa.Produzir, Posto: { } fundindo } } && _postos.TryGetValue(fundindo, out var noForno) && noForno.Forno is { } forno)
            {
                forno.Quem = gelmo;
                // Trabalha virado para a boca do forno.
                var boca = NoMapa(fundindo, new Vector3(fundindo.Tipo.Largura / 2f, 0f, 0.5f));
                var ate = new Vector2(boca.X - gelmo.Posicao.X, boca.Z - gelmo.Posicao.Z);
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, Mathf.Atan2(-ate.X, -ate.Y), 1f - Mathf.Exp(-12f * delta)), 0);
            }

            boneco.Corpo.Atualizar(gelmo, delta, camera.DistanceTo(boneco.Raiz.Position));
            // A máquina segue a mão, inclusive aos saltos quando a câmera está longe.
            if (boneco.Corpo.Volta is { } volta && gelmo.Tarefa?.Posto is { } girado && BonecoGelmo.NoPosto(gelmo) && _postos.TryGetValue(girado, out var bancada))
                bancada.Bancada?.Girar(volta, girado.Receita.Sai == "base:tecido");
            boneco.Estrelas.Visible = gelmo.Tonto;
            if (gelmo.Tonto) boneco.Estrelas.RotateY(delta * 5f);
            AtualizarTexto(gelmo, boneco);
        }

        AtualizarOcos(mistura, delta, camera);
        AtualizarFlechas(mistura);
        _pedrasNoAr.Atualizar(_colonia, mistura);
        _tempo += delta;
        foreach (var (posto, visual) in _postos)
        {
            visual.Modelo.Visible = !Corte.Esconde(posto.Canto.Y);
            visual.Porta?.Atualizar(_colonia, delta);
            visual.Serraria?.Atualizar(posto);
            visual.Bancada?.Atualizar(_colonia, posto, delta);
            visual.Casulo?.Atualizar(_tempo, delta);
            visual.Forno?.Atualizar(_colonia, delta);
            visual.Forja?.Atualizar(delta);
            visual.Armeiro?.Atualizar(_colonia);
            visual.BancadaDeArco?.Atualizar(posto);
            if (posto.Principal is null) visual.Avancada?.Atualizar(_colonia, posto);
            visual.CaixaDeFlechas?.Atualizar(_colonia);
            visual.Colmeia?.Atualizar(_colonia, posto, delta);
            visual.Sentinela?.Atualizar(posto, (float)(_colonia.Agora - posto.UltimoTiro), _tempo);
            if (visual.Cristal is { } cristal)
            {
                // Bate devagar, como um coração.
                var batida = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(_tempo * 2.2f), 3f);
                cristal.Scale = Vector3.One * ArvoreMae.TamanhoNoOco * (1f + 0.04f * batida);
                _brilhoDoCoracao.EmissionEnergyMultiplier = 0.12f + 0.4f * batida;
                visual.Luz!.LightEnergy = posto.SemCristal ? 0f : 1.4f + 1.2f * batida;
                cristal.Visible = !posto.SemCristal;
                CrescerArvore(posto, visual, delta);
            }
            if (visual.Chama is not { } chama) continue;
            var tremor = 0.9f + 0.1f * Mathf.Sin(_tempo * 11f + posto.Id) + 0.06f * Mathf.Sin(_tempo * 23f);
            chama.Scale = new Vector3(1f, tremor, 1f);
            visual.Luz!.LightEnergy = 1.8f * tremor;
        }

        AcenderLanternas(delta);
        // Também com o jogo pausado: é quando mais se planeja.
        _esperaDasObras -= Relogio.Real;
        if (_esperaDasObras <= 0)
        {
            _esperaDasObras = 0.2;
            AtualizarObras();
        }

        _sumiram.Clear();
        foreach (var item in _itens.Keys)
            if (item.Quantidade == 0 || item.VestidoPor is not null) _sumiram.Add(item);
        foreach (var item in _sumiram)
        {
            _itens[item].QueueFree();
            _itens.Remove(item);
            _mostrados.Remove(item);
        }
        if (ItemSelecionado is { Quantidade: 0 } or { VestidoPor: not null }) ItemSelecionado = null;

        foreach (var item in _colonia.Itens)
        {
            if (!_itens.TryGetValue(item, out var visual)) visual = CriarItem(item);
            var tipo = _catalogo[item.Tipo];
            var soltas = tipo.Forma == "tora" && _toras.Cuidar(item, item.Carregador is null && _lugares.ContainsKey(item.Celula), item.Carregador is { } dono ? _bonecos[dono].Corpo.BocaDoCesto : null);
            var naCaixa = item.Carregador is null && ModelosArmazem.EmCaixa(tipo) && _caixas.Contains(item.Celula);
            var (meio, lado) = Lugar(item);
            if (item.Tipo != Colonia.CristalDoCoracao && _mostrados.GetValueOrDefault(item) != (item.Quantidade, naCaixa, lado))
            {
                _mostrados[item] = (item.Quantidade, naCaixa, lado);
                Vestir(visual, naCaixa ? ModelosRecheio.Caixote(tipo) : ModelosArmazem.Pilha(tipo, item.Quantidade, lado) ?? ModeloDe(tipo));
            }
            if (item.Carregador is { } gelmo)
            {
                var boneco = _bonecos[gelmo];
                visual.GlobalTransform = boneco.Corpo.BocaDoCesto;
            }
            else if (naCaixa)
            {
                // Cada caixa vira para um lado, para as vizinhas não ficarem iguais.
                var lugar = meio + Vector3.Up * (ModelosArmazem.AlturaDoRecheio(tipo, item.Quantidade) * lado / 2f);
                visual.GlobalTransform = new Transform3D(new Basis(Vector3.Up, item.Id % 4 * Mathf.Pi / 2f + _giroDoLugar.GetValueOrDefault(item.Celula)), lugar);
            }
            else
            {
                var giro = _naBigorna.Contains(item.Celula) || lado is ModelosArmazem.EmColuna or ModelosArmazem.EmFileira ? 0f : ModelosArmazem.EmCamadas(tipo.Forma) ? item.Id % 4 * Mathf.Pi / 2f : lado == 2 ? 0f : item.Id * 1.7f;
                visual.GlobalTransform = new Transform3D(new Basis(Vector3.Up, giro + _giroDoLugar.GetValueOrDefault(item.Celula)), meio);
            }
            // Nas costas de um Gelmo, quem aparece é a mochila, que já vem com a carga.
            visual.Visible = item.Carregador is null ? !soltas && !_emObra.Contains(item.Celula) && !(_naBancada.Contains(item.Celula) && VisualBancada.Mostra(item.Tipo)) && !_noForno.Contains(item.Celula) : ModelosCarga.PorCima(tipo);
            if (Corte.Esconde(item.Carregador?.Celula.Y ?? item.Celula.Y)) visual.Visible = false;
            // O monte sem modelo por quantidade cresce inteiro.
            if (naCaixa) visual.Scale = Vector3.One * (lado / 2f);
            else if (lado == 2 || ModelosArmazem.Pilha(tipo, item.Quantidade) is not null) visual.Scale = Vector3.One * (item.Carregador is null ? 1f : 0.7f);
            else visual.Scale = Vector3.One * (0.75f + 0.09f * (tipo.Pilha > 8 ? item.Quantidade * 8f / tipo.Pilha : item.Quantidade));
            if (item.Carregador is null && _naBigorna.Contains(item.Celula)) visual.Scale = Vector3.One;
            // A semente tem a origem no meio, e não no pé.
            if (item.Tipo == Colonia.CristalDoCoracao) (visual.Scale, visual.Position) = (Vector3.One * 0.55f, visual.Position + Vector3.Up * (item.Carregador is null ? 0.42f : 0.25f));
        }

        _toras.Terminar();
        _anelDoItem.Visible = ItemSelecionado is { Carregador: null };
        if (ItemSelecionado is not null) _anelDoItem.Position = Lugar(ItemSelecionado).Meio + Vector3.Up * 0.05f;
    }

    private (Vector3 Meio, int Lado) Lugar(Item item) => _lugares.TryGetValue(item.Celula, out var lugar) ? lugar : (ParaGodot(item.Celula.Centro), 1);

    public static Vector3 ParaGodot(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    private static Node3D CriarEstrelas()
    {
        var volta = new Node3D { Position = new Vector3(0, 1.88f, 0), Visible = false };
        var malha = new PrismMesh { Size = new Vector3(0.13f, 0.13f, 0.05f) };
        var cor = new StandardMaterial3D { AlbedoColor = new Color("ffd94a"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        for (var i = 0; i < 4; i++)
        {
            var angulo = i * Mathf.Tau / 4f;
            volta.AddChild(new MeshInstance3D
            {
                Mesh = malha,
                MaterialOverride = cor,
                Position = new Vector3(Mathf.Cos(angulo) * 0.38f, 0.05f * (i % 2), Mathf.Sin(angulo) * 0.38f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
        return volta;
    }

    private void CriarFantasmas(TipoTarefa tipo, Color cor, float tamanho, bool deBloco = false)
    {
        var lote = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new BoxMesh { Size = Vector3.One * tamanho },
        };
        _obras.Add(tipo, lote);
        Material material;
        if (deBloco) ((ShaderMaterial)(material = MaterialDeObra(cor))).SetShaderParameter("por_copia", 1f);
        else
        {
            var fantasma = MaterialFantasma(new Color(1f, 1f, 1f, cor.A));
            (fantasma.VertexColorUseAsAlbedo, fantasma.VertexColorIsSrgb) = (true, true);
            material = fantasma;
        }
        AddChild(new MultiMeshInstance3D { Multimesh = lote, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    internal static ArrayMesh Moldura(float lado, float largura)
    {
        var comprido = lado * 0.3f;
        var barra = new BoxMesh { Size = new Vector3(comprido, 0.07f, largura) };
        var partes = new List<(Mesh, Transform3D)>();
        for (var i = 0; i < 4; i++)
        {
            var giro = new Basis(Vector3.Up, i * Mathf.Pi / 2f);
            var fora = (lado - largura) / 2f;
            // Um L em cada canto: uma perna ao longo de cada lado.
            foreach (var x in (float[])[-1f, 1f])
                partes.Add((barra, new Transform3D(giro, giro * new Vector3(x * (lado - comprido) / 2f, -0.45f, fora))));
        }
        return ModelosArmazem.Juntar(partes);
    }

    private static readonly Shader ShaderFantasma = GD.Load<Shader>("res://Shaders/fantasma.gdshader");

    /// <summary>Fantasma de bloco: listras e contorno nas arestas da grade, para ler bem o tamanho do bloco.</summary>
    public static ShaderMaterial MaterialDeObra(Color cor)
    {
        var material = new ShaderMaterial { Shader = ShaderFantasma };
        material.SetShaderParameter("cor", cor);
        return material;
    }

    public static StandardMaterial3D MaterialFantasma(Color cor) => new()
    {
        AlbedoColor = cor,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    /// <summary>Redesenha as marcas de obra, as escadas e os estrados novos.</summary>
    private void AtualizarObras()
    {
        _buracosGuardados.Clear();
        foreach (var t in _colonia.Tarefas)
            if (t is { Tipo: TipoTarefa.Cavar, Setor: { Molde: Buraco } buraco } && buraco != SetorEmFoco) _buracosGuardados.Add(buraco);
        foreach (var (tipo, lote) in _obras)
        {
            var total = 0;
            foreach (var t in _colonia.Tarefas)
                if (t.Tipo == tipo && t.Peca is null && !ColetaEscondida(t)) total += _colonia.PecaCavada(t)?.Celulas.Count ?? 1;
            // Aumentar a capacidade apaga o conteúdo, mas tudo é reescrito logo abaixo.
            if (lote.InstanceCount < total) lote.InstanceCount = Mathf.Max(total, lote.InstanceCount * 2);
            var i = 0;
            foreach (var t in _colonia.Tarefas)
            {
                if (t.Tipo != tipo || t.Peca is not null || ColetaEscondida(t)) continue;
                // O que vai virar degrau tem outra cor.
                var cor = t.Degrau is not null && t != ObraEscolhida ? CorDoDegrau : CorDa(t);
                // Obra é sempre azul; só a escolhida muda de cor.
                if (tipo == TipoTarefa.Construir) cor = CorDaObra(t);
                // O shader de bloco recebe a cor já em valores de luz; o material comum converte sozinho.
                if (tipo is TipoTarefa.Construir or TipoTarefa.Cavar) cor = cor.SrgbToLinear();
                if (_colonia.PecaCavada(t) is not { } peca) Marcar(t.Destino, cor);
                else foreach (var c in peca.Celulas) Marcar(c, cor);
            }
            lote.VisibleInstanceCount = total;

            void Marcar(Celula c, Color cor)
            {
                // Acima do corte da visão por camadas, a marca some junto com o bloco.
                lote.SetInstanceTransform(i, new Transform3D(c.Y >= Corte.Altura ? Basis.Identity.Scaled(Vector3.One * 0.0001f) : Basis.Identity, ParaGodot(c.Centro) + Vector3.Up * 0.5f));
                lote.SetInstanceColor(i++, cor);
            }
        }
        AtualizarCavar();
        AtualizarPecas();
        AtualizarMarcas();
        AtualizarIconesDeObra();

        var urgentes = 0;
        foreach (var t in _colonia.Tarefas)
            if (t.Urgente && !t.Automatica && !Corte.Esconde(t.Destino.Y)) urgentes++;
        foreach (var p in _colonia.Postos)
            if (p.Urgente && !Corte.Esconde(p.Canto.Y)) urgentes++;
        if (_urgentes.InstanceCount < urgentes) _urgentes.InstanceCount = urgentes * 2;
        _urgentes.VisibleInstanceCount = urgentes;
        // De ponta para baixo, apontando para o trabalho.
        var ponta = Basis.FromEuler(new Vector3(Mathf.Pi, 0, 0));
        foreach (var t in _colonia.Tarefas)
            if (t.Urgente && !t.Automatica && !Corte.Esconde(t.Destino.Y)) _urgentes.SetInstanceTransform(--urgentes, new Transform3D(ponta, ParaGodot(t.Destino.Centro) + Vector3.Up * 1.5f));
        foreach (var p in _colonia.Postos)
            if (p.Urgente && !Corte.Esconde(p.Canto.Y)) _urgentes.SetInstanceTransform(--urgentes, new Transform3D(ponta, new Vector3(p.Canto.X + p.Largura / 2f, p.Canto.Y + 1.9f, p.Canto.Z + p.Profundidade / 2f)));

        if (_escadas.InstanceCount < _colonia.Escadas.Count) _escadas.InstanceCount = _colonia.Escadas.Count * 2;
        var degrau = 0;
        foreach (var c in _colonia.Escadas)
        {
            if (c.Y >= Corte.Altura) continue;
            var (x, z) = Escalada.Muro(_colonia, c);
            _escadas.SetInstanceTransform(degrau++, new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(x, z)), ParaGodot(c.Centro) + new Vector3(x, 0, z) * Escalada.Encosto));
        }
        _escadas.VisibleInstanceCount = degrau;

        var rachados = 0;
        foreach (var (c, _) in _colonia.Rachaduras())
            if (_colonia.Mundo.SubidaSob(c with { Y = c.Y + 1 }) is null) rachados++;
        if (_rachaduras.InstanceCount < rachados) _rachaduras.InstanceCount = rachados * 2;
        _rachaduras.VisibleInstanceCount = rachados;
        if (rachados > 0)
            foreach (var (c, dano) in _colonia.Rachaduras())
            {
                if (_colonia.Mundo.SubidaSob(c with { Y = c.Y + 1 }) is not null) continue;
                _rachaduras.SetInstanceTransform(--rachados, new Transform3D(Basis.Identity, ParaGodot(c.Centro) + Vector3.Up * 0.5f));
                // Um dos 16 desenhos, sempre o mesmo para o mesmo lugar.
                _rachaduras.SetInstanceCustomData(rachados, new Color(dano, (c.X + c.Y * 3) % 4, (c.Z + c.Y) % 4));
            }

        AtualizarPostos();
    }

    // Pedra marcada para minerar, ou mato que um buraco por cavar manda limpar (este fica num setor de colheita).
    private bool ColetaEscondida(Tarefa t)
    {
        if (t.Tipo != TipoTarefa.Coletar) return false;
        if (t.Categoria == Categoria.Cavar) return Escondida(t);
        foreach (var setor in _buracosGuardados)
            if (((Buraco)setor.Molde!).Contem(t.Destino.X, t.Destino.Z)) return true;
        return false;
    }

    // Os buracos ainda por cavar que não são o escolhido.
    private readonly HashSet<Setor> _buracosGuardados = [];

    private static readonly Color CorDoDegrau = new("fff0a0"), CorDeCavar = new("ffb52e");

    private void AtualizarCavar()
    {
        _cavar.Comecar();
        _moldesMarcados.Comecar();
        foreach (var t in _colonia.Tarefas)
        {
            if (t.Tipo != TipoTarefa.Cavar || Escondida(t)) continue;
            // Buraco e túnel aparecem como a caixa do desenho; a casca por bloco é para o que foi marcado um a um.
            if (t.Setor is { Molde: not null } desenhado)
            {
                if (t.Destino.Y < Corte.Altura) _moldesMarcados.Marcar(desenhado, _colonia.DegrauDe(t), true);
                continue;
            }
            // Sem setor é âmbar, para não se confundir com o azul do que vai ser construído.
            var cor = !EmFoco(t) ? new Color(1f, 1f, 1f, 0.5f)
                : t.Degrau is not null && t != ObraEscolhida ? CorDoDegrau : t.Setor is null && t != ObraEscolhida && !ObrasEscolhidas.Contains(t) ? CorDeCavar : CorDa(t);
            cor = cor.SrgbToLinear();
            if (_colonia.PecaCavada(t) is not { } peca) _cavar.Marcar(t.Destino, cor);
            else foreach (var c in peca.Celulas) _cavar.Marcar(c, cor);
        }
        _cavar.Terminar();
        _moldesMarcados.Terminar();
    }
    private Color CorDaObra(Tarefa t) => t == ObraEscolhida || ObrasEscolhidas.Contains(t) ? Estilo.Laranja : Silhueta.Azul with { A = EmFoco(t) ? 1f : 0.72f };

    private Color CorDa(Tarefa tarefa) => tarefa == ObraEscolhida || ObrasEscolhidas.Contains(tarefa) ? Estilo.Laranja : Pecas.CorDe(tarefa.Setor);

    // Um lote de marcas por ferramenta: machado nas árvores, foice nas plantas, picareta nas rochas.
    private readonly Dictionary<Categoria, MultiMesh> _marcas = [];

    private void AtualizarMarcas()
    {
        foreach (var lote in _marcas.Values) lote.VisibleInstanceCount = 0;
        foreach (var t in _colonia.Tarefas)
        {
            if (t.Tipo != TipoTarefa.Coletar || t.Automatica || t.Setor is null || t.Categoria == Categoria.Cavar || Corte.Esconde(t.Destino.Y) || ColetaEscondida(t)) continue;
            var ferramenta = t.Categoria switch { Categoria.Cortar => Categoria.Cortar, Categoria.Cavar => Categoria.Cavar, _ => Categoria.Colher };
            if (!_marcas.TryGetValue(ferramenta, out var lote))
            {
                var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/marca.gdshader"), RenderPriority = 5 };
                material.SetShaderParameter("icone", Estilo.Icone(ferramenta.ToString().ToLowerInvariant())!);
                _marcas.Add(ferramenta, lote = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new QuadMesh(), InstanceCount = 32, VisibleInstanceCount = 0 });
                AddChild(new MultiMeshInstance3D { Multimesh = lote, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            }
            var i = Reservar(lote);
            // Na árvore, no meio da copa; na planta, logo acima dela.
            var (altura, lado) = ferramenta == Categoria.Cortar ? (3f, 0.95f) : (1.25f, 0.55f);
            lote.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * lado), ParaGodot(t.Destino.Centro) + Vector3.Up * altura));
            lote.SetInstanceColor(i, CorDa(t).SrgbToLinear());
        }
    }

    // Um ícone por tarefa, em cima dela: construir, cavar, minerar, cortar, colher ou plantar.
    private static readonly string[] IconesDeObra = ["martelo", "buraco", "cavar", "cortar", "colher", "plantar", "destruir"];
    private readonly List<Cracha> _crachas = [];
    // Por baixo da interface, que é a camada 1.
    private readonly CanvasLayer _camadaDosCrachas = new() { Layer = 0 };
    private readonly HashSet<Tarefa> _emMaos = [];
    private readonly Dictionary<(Setor? Setor, int Tipo, int X, int Z), (Vector3 Soma, int Quantos, float Alto, int Gelmos)> _grupos = [];

    private static readonly Color Vermelho = new("e8402c");
    private readonly MultiMesh _caixasVermelhas = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
    // Os montes que o jogador mandou recolher.
    private readonly MultiMesh _caixasDeLimpeza = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
    private readonly MultiMesh _caixasDeTora = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
    private readonly MultiMesh _caixasDeReparo = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };

    /// <summary>Só as arestas de um cubo de um bloco, para a caixa vermelha do que vai ser destruído.</summary>
    private void PrepararCaixas(MultiMesh caixas, Color cor, Vector3? medida = null)
    {
        var arestas = new SurfaceTool();
        var barra = new BoxMesh();
        const float grossura = 0.05f;
        var lados = medida ?? Vector3.One * 1.06f;
        for (var eixo = 0; eixo < 3; eixo++)
            for (var canto = 0; canto < 4; canto++)
            {
                Vector3 tamanho = Vector3.One * grossura, centro = Vector3.Zero;
                tamanho[eixo] = lados[eixo] + grossura;
                centro[(eixo + 1) % 3] = lados[(eixo + 1) % 3] * ((canto & 1) == 0 ? -0.5f : 0.5f);
                centro[(eixo + 2) % 3] = lados[(eixo + 2) % 3] * ((canto & 2) == 0 ? -0.5f : 0.5f);
                arestas.AppendFrom(barra, 0, new Transform3D(Basis.FromScale(tamanho), centro));
            }
        caixas.Mesh = arestas.Commit();
        caixas.InstanceCount = 32;
        caixas.VisibleInstanceCount = 0;
        AddChild(new MultiMeshInstance3D { Multimesh = caixas, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = cor } });
    }

    private void CaixaDeDestruir(Tarefa tarefa)
    {
        var i = Reservar(_caixasVermelhas);
        _caixasVermelhas.SetInstanceTransform(i, new Transform3D(Basis.Identity, ParaGodot(tarefa.Destino.Centro) + Vector3.Up * 0.5f));
    }

    private void AtualizarIconesDeObra()
    {
        _grupos.Clear();
        _emMaos.Clear();
        if (_caixasVermelhas.Mesh is null)
        {
            PrepararCaixas(_caixasVermelhas, Vermelho);
            PrepararCaixas(_caixasDeLimpeza, new Color("ffd34d"));
            PrepararCaixas(_caixasDeTora, new Color("ffd34d"), ModelosArmazem.Tora.GetAabb().Size * 1.06f);
            PrepararCaixas(_caixasDeReparo, new Color("6fe05f"));
        }
        _caixasVermelhas.VisibleInstanceCount = 0;
        _caixasDeLimpeza.VisibleInstanceCount = 0;
        _caixasDeTora.VisibleInstanceCount = 0;
        _caixasDeReparo.VisibleInstanceCount = 0;
        foreach (var item in _colonia.ParaRecolher())
        {
            if (item.Celula.Y >= Corte.Altura) continue;
            // As toras caem deitadas fora do meio da célula: a marca abraça cada uma onde ela está.
            var marcadas = 0;
            foreach (var tora in _toras.Desenhos(item))
            {
                var i = Reservar(_caixasDeTora);
                _caixasDeTora.SetInstanceTransform(i, tora.Transform.TranslatedLocal(ModelosArmazem.Tora.GetAabb().GetCenter()));
                marcadas++;
            }
            if (marcadas > 0) continue;
            var k = Reservar(_caixasDeLimpeza);
            _caixasDeLimpeza.SetInstanceTransform(k, new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.8f), ParaGodot(item.Celula.Centro) + Vector3.Up * 0.4f));
        }
        foreach (var g in _colonia.Gelmos)
            if (g.Tarefa is { } atual) _emMaos.Add(atual);
        foreach (var t in _colonia.Tarefas)
        {
            var tipo = t.Demolir ? 6 : t.Tipo switch
            {
                TipoTarefa.Construir or TipoTarefa.Reparar => 0, TipoTarefa.Cavar => 1, TipoTarefa.Plantar => 5,
                TipoTarefa.Coletar => t.Categoria switch { Categoria.Cavar => 2, Categoria.Cortar => 3, _ => t.Setor is null ? -1 : 4 },
                _ => -1,
            };
            if (tipo < 0 || t.Automatica || Corte.Esconde(t.Destino.Y)) continue;
            if (t.Demolir) CaixaDeDestruir(t);
            if (t.Tipo == TipoTarefa.Reparar)
                foreach (var c in _colonia.CelulasDoReparo(t))
                {
                    var i = Reservar(_caixasDeReparo);
                    _caixasDeReparo.SetInstanceTransform(i, new Transform3D(Basis.Identity, ParaGodot(c.Centro) + Vector3.Up * 0.5f));
                }
            // Na árvore, o crachá fica acima da copa.
            Juntar(t.Setor, tipo, ParaGodot(t.Destino.Centro) + Vector3.Up * (tipo == 3 ? 3.6f : tipo == 4 ? 1.6f : 1f), _emMaos.Contains(t) ? 1 : 0);
        }
        foreach (var p in _colonia.Postos)
            if (p is { Pronto: false, Principal: null, Ponte: null, Trecho: null } && !Corte.Esconde(p.Canto.Y))
                Juntar(p.Setor, 0, new Vector3(p.Canto.X + p.Largura / 2f, p.Canto.Y + (p.Tipo.Porta?.Altura ?? 2f), p.Canto.Z + p.Profundidade / 2f), 0);

        if (_camadaDosCrachas.GetParent() is null) AddChild(_camadaDosCrachas);
        var usados = 0;
        foreach (var ((setor, tipo, _, _), (soma, quantos, alto, gelmos)) in _grupos)
        {
            if (usados == _crachas.Count)
            {
                _crachas.Add(new Cracha());
                _camadaDosCrachas.AddChild(_crachas[^1]);
            }
            var meio = soma / quantos;
            var icone = tipo == 1 && setor?.Tipo == TipoSetor.Mineracao ? (setor.Molde is null ? "cavar" : "tunel") : IconesDeObra[tipo];
            _crachas[usados].AoClicar = CrachasClicaveis && setor is not null ? () => AoEscolherSetor?.Invoke(setor) : null;
            _crachas[usados].AoDesignar = CrachasClicaveis && setor is not null && Selecionados.Count > 0 ? () => AoDesignar?.Invoke(setor) : null;
            // Na derrubada e na colheita, o número é o de designados, e o próprio crachá muda.
            var total = _colonia.Gelmos.Count;
            if (tipo is >= 3 and < 6 && setor is not null)
            {
                var designados = System.Linq.Enumerable.Count(_colonia.Gelmos, g => g.Setor == setor);
                if (designados > 0) total = designados;
                _crachas[usados].Ajustes(!CrachasClicaveis ? null : () => _colonia.Dispensar(setor), !CrachasClicaveis ? null : () => _colonia.Designar(setor));
            }
            else _crachas[usados].Ajustes(null, null);
            _crachas[usados++].Mostrar(new Vector3(meio.X, alto, meio.Z), icone, gelmos, total, tipo == 6 ? Vermelho : setor is not null ? Pecas.CorDe(setor) : tipo == 0 ? Silhueta.Azul : CorDeCavar);
        }
        for (var i = usados; i < _crachas.Count; i++) _crachas[i].Ligado = false;

        void Juntar(Setor? setor, int tipo, Vector3 topo, int gelmo)
        {
            // Sem setor, e nas pedras soltas, cada pedaço do mapa tem o próprio ícone, para ele não cair no meio do nada.
            var chave = setor is null || tipo == 2 ? (setor, tipo, (int)topo.X / 12, (int)topo.Z / 12) : (setor, tipo, 0, 0);
            var antes = _grupos.GetValueOrDefault(chave);
            _grupos[chave] = (antes.Soma + topo, antes.Quantos + 1, Mathf.Max(antes.Alto, topo.Y), antes.Gelmos + gelmo);
        }
    }

    /// <summary>Peças a construir, no formato delas. Quando já chegou parte dos blocos, ficam mais opacas.</summary>
    private void AtualizarPecas()
    {
        foreach (var lote in _pecas.Values) lote.VisibleInstanceCount = 0;
        foreach (var t in _colonia.Tarefas)
        {
            if (t.Peca is not { } peca || t.Destino.Y >= Corte.Altura) continue;
            if (!_pecas.TryGetValue((peca.Forma, peca.Espelho), out var lote))
                _pecas.Add((peca.Forma, peca.Espelho), lote = CriarLote(VisualPecas.Modelo(_blocos, peca.Forma, peca.Espelho), _obraDePedra, false));
            var i = Reservar(lote);
            lote.SetInstanceTransform(i, VisualPecas.Lugar(peca, 0.995f));
            var chegou = 1f + 0.2f * t.Entregues / peca.Forma.Custo;
            var azul = CorDaObra(t);
            lote.SetInstanceColor(i, (azul with { A = azul.A * chegou }).SrgbToLinear());
        }

        foreach (var lote in _rachadurasDeEscada.Values) lote.VisibleInstanceCount = 0;
        foreach (var (c, dano) in _colonia.Rachaduras())
        {
            if (_colonia.Mundo.PecaEm(c) is not { Subida: not null } peca) continue;
            if (!_rachadurasDeEscada.TryGetValue(peca.Forma, out var lote))
                _rachadurasDeEscada.Add(peca.Forma, lote = CriarLote(VisualPecas.Modelo(_blocos, peca.Forma), _racha, true));
            var i = Reservar(lote);
            lote.SetInstanceTransform(i, VisualPecas.Lugar(peca, 1.008f));
            lote.SetInstanceCustomData(i, new Color(dano, (c.X + c.Y * 3) % 4, (c.Z + c.Y) % 4));
        }

        MultiMesh CriarLote(Mesh malha, Material material, bool dados)
        {
            var lote = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = !dados, UseCustomData = dados, Mesh = malha, InstanceCount = 16, VisibleInstanceCount = 0 };
            AddChild(new MultiMeshInstance3D { Multimesh = lote, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            return lote;
        }

    }

    // Aumentar a capacidade apaga o conteúdo: o que já estava escrito é copiado de volta.
    private static int Reservar(MultiMesh lote)
    {
        var i = lote.VisibleInstanceCount;
        if (i == lote.InstanceCount)
        {
            var antes = lote.Buffer;
            lote.InstanceCount *= 2;
            var depois = lote.Buffer;
            antes.CopyTo(depois, 0);
            lote.Buffer = depois;
        }
        lote.VisibleInstanceCount = i + 1;
        return i;
    }

    /// <summary>Troca a malha. As que vêm do Blender trazem o próprio material; as feitas por código usam o comum.</summary>
    private void Vestir(MeshInstance3D visual, ArrayMesh malha)
    {
        visual.Mesh = malha;
        visual.MaterialOverride = malha.SurfaceGetMaterial(0) is null ? _material : null;
    }

    internal static Label3D CriarTexto(Vector3 posicao) => new()
    {
        Position = posicao,
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        FixedSize = true,
        PixelSize = 0.00045f,
        FontSize = 36,
        OutlineSize = 12,
        NoDepthTest = true,
    };

    private void AtualizarPostos()
    {
        foreach (var (posto, visual) in _postos)
        {
            if (System.Linq.Enumerable.Contains(_colonia.Postos, posto)) continue;
            visual.Modelo.QueueFree();
            _postos.Remove(posto);
        }

        foreach (var posto in _colonia.Postos)
        {
            if (!_postos.TryGetValue(posto, out var visual))
            {
                // Até ficar pronto, o posto é só uma plataforma recebendo material.
                var modelo = new MeshInstance3D
                {
                    // Em obra, o estrado faz parte da silhueta: o de madeira por baixo dela piscava.
                    Mesh = posto.Pronto && posto.Ponte is null && posto.Trecho is null && posto.Tipo.Porta is null && posto.Principal is null ? ModelosArmazem.Estrado(posto.Tipo.Largura, posto.Tipo.Profundidade) : null,
                    Transform = NoMapa(posto),
                };
                var texto = CriarTexto(new Vector3(posto.Ala is not null ? 1.5f : posto.Principal is not null ? 3.5f : posto.Tipo.Largura / 2f, posto.Tipo.Porta is { } vao ? vao.Altura + 0.5f : posto.Tipo.Sentinela is not null ? 3.4f : 2.3f, posto.Tipo.Profundidade / 2f));
                modelo.AddChild(texto);
                AddChild(modelo);
                _postos.Add(posto, visual = new VisualDePosto { Modelo = modelo, Texto = texto });
                if (posto is { Pronto: false, Ponte: null, Trecho: null, Tipo.Porta: null, Principal: null })
                {
                    modelo.AddChild(visual.Caixa = SilhuetaDoPosto(posto, Silhueta.Discreta));
                }
                if (posto.Tipo.Porta is not null)
                {
                    visual.Porta = new VisualPorta(posto);
                    modelo.AddChild(visual.Porta);
                }
            }

            if (!posto.Pronto)
            {
                var obra = Silhueta.Com(EmFoco(posto) ? Silhueta.Azul : Silhueta.Discreta);
                if (visual.Porta is { } porta) porta.Obra = obra;
                if (visual.Caixa is { } caixa && visual.Obra != obra) Silhueta.Vestir(caixa, visual.Obra = obra);
            }
            if (posto.Pronto && !visual.Pronto)
            {
                visual.Caixa?.QueueFree();
                visual.Caixa = null;
                visual.Pronto = true;
                if (visual.Porta is null) Vestir(visual.Modelo, ModelosColonia.Posto(posto.Tipo));
                var (peca, noLugarDoEstrado) = MontarPeca(posto, obra: false);
                if (noLugarDoEstrado) visual.Modelo.Mesh = null;
                if (peca is not null) visual.Modelo.AddChild(peca);
                // O que mexe depois de pronto é guardado aqui, para ser atualizado a cada quadro.
                switch (peca)
                {
                    case VisualColmeia colmeia: visual.Colmeia = colmeia; break;
                    case VisualSentinela sentinela: visual.Sentinela = sentinela; break;
                    case VisualSerraria serraria: visual.Serraria = serraria; break;
                    case VisualBancada bancada: visual.Bancada = bancada; break;
                    case VisualCasulo casulo: visual.Casulo = casulo; break;
                    case VisualForja forja: visual.Forja = forja; break;
                    case VisualBancadaDeArco mesa: visual.BancadaDeArco = mesa; break;
                    case VisualBancadaAvancada avancada: visual.Avancada = avancada; break;
                    case VisualCaixaDeFlechas caixa: visual.CaixaDeFlechas = caixa; break;
                    case VisualArmeiro armeiro: visual.Armeiro = armeiro; break;
                    case VisualForno forno: visual.Forno = forno; break;
                    case MeshInstance3D pote when posto.Tipo.Enfeite is not null:
                        visual.Vaso = pote;
                        visual.Lanterna = pote.GetChildOrNull<OmniLight3D>(0);
                        if (visual.Lanterna is null) pote.Mesh = ModelosJardim.Vaso(posto.Tipo, visual.NoVaso = posto.Planta);
                        break;
                }
                if (posto.Principal is { } principal) visual.Avancada = _postos.GetValueOrDefault(principal)?.Avancada;
                if (posto.Tipo.Id == "base:coracao")
                {
                    visual.Luz = new OmniLight3D { Position = ArvoreMae.NoOco + new Vector3(0, 0.1f, 0.75f), LightColor = new Color("ff9a45"), OmniRange = 9f };
                    visual.Cristal = new MeshInstance3D { Mesh = ArvoreMae.Semente, MaterialOverride = _brilhoDoCoracao, Position = ArvoreMae.NoOco };
                    visual.Modelo.AddChild(visual.Luz);
                    visual.Modelo.AddChild(visual.Cristal);
                }
            }
            if (posto.Pronto && posto.Mesa && visual.Luz is null)
            {
                visual.Luz = new OmniLight3D { Position = new Vector3(1.5f, 0.9f, 0.5f), LightColor = new Color("ffa14d"), OmniRange = 8f };
                visual.Chama = new MeshInstance3D
                {
                    Mesh = ModelosColonia.Chama(),
                    Position = new Vector3(1.5f, 0.12f, 0.5f),
                    MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                visual.Modelo.AddChild(visual.Luz);
                visual.Modelo.AddChild(visual.Chama);
            }
            if (posto is { Pronto: true, Tipo.Universal: true })
            {
                // O armazém se arruma para o que tem dentro: com toras, ganha as estacas que as seguram.
                var arrumado = _colonia.ItemEm(posto.Canto)?.Tipo == "base:lenha" ? ModelosArmazem.DepositoDeMadeira : ModelosArmazem.Estrado(2, 2);
                if (visual.Modelo.Mesh != arrumado) Vestir(visual.Modelo, arrumado);
            }
            if (visual.Vaso is { } vaso && posto.Planta != visual.NoVaso) vaso.Mesh = ModelosJardim.Vaso(posto.Tipo, visual.NoVaso = posto.Planta);
            if (visual.Luz is not null) visual.Luz.Visible = posto.EmUso || posto.Mesa || visual.Cristal is not null;

            if (posto is { Impedimento: Motivo.Crescendo, Dano: 0f })
            {
                var resta = Mathf.CeilToInt(posto.Receita.Cresce * (1f - posto.Crescimento));
                if (visual.Resta == resta) continue;
                visual.Resta = resta;
                visual.Texto.Text = $"crescendo: {resta / 60}:{resta % 60:00}";
                visual.Texto.Modulate = CorDaAtividade;
                continue;
            }
            visual.Resta = -1;
            // Um trilho comprido tem muitas obras: só a primeira que espera diz o que falta.
            var repetido = posto.Trecho is not null && System.Linq.Enumerable.FirstOrDefault(_colonia.Postos, p => p.Trecho is not null && p.Falta is not null) != posto;
            var aviso = repetido ? "" : posto.SemCristal ? "árvore-mãe: falta o Coração"
                : posto.Dano > 0f ? $"{posto.Tipo.Nome}: aguenta mais {Mathf.CeilToInt(100f * (1f - posto.Dano / (posto.Tipo.Porta?.Resistencia ?? 150f)))}%"
                : posto is { Pronto: true, Impedimento: Motivo.ArvorePequena } ? $"a árvore-mãe já sustenta {_colonia.LimiteDeGelmos} Gelmos"
                    + (_colonia.OndaDoProximoLimite is { } onda ? $": ela cresce depois da invasão {onda}" : ", o máximo")
                : posto.Pronto && posto.Impedimento is not (Motivo.Nenhum or Motivo.ColmeiaCheia) && posto.Tipo.Colmeia?.Natural != true ? $"{posto.Tipo.Nome}: {posto.Impedimento.Texto()}"
                : posto is { Pronto: true, Tipo.Sentinela: not null, Falta: not null } ? $"{posto.Tipo.Nome}: sem lascas de cristal"
                : posto.Falta is not { } falta || posto.EmUso ? ""
                : (posto.Pronto ? "falta " : $"{posto.Tipo.Nome}: falta ") + $"{_catalogo[falta.Tipo].Nome} ({falta.Quantidade})";
            if (visual.Texto.Text == aviso) continue;
            visual.Texto.Text = aviso;
            visual.Texto.Modulate = CorDoProblema;
        }

        UnirFornos();
        AtualizarLugares();
    }

    // Cada luz dinâmica pesa na placa de vídeo: só as mais próximas da câmera acendem.
    private const int LanternasAcesas = 8;
    private readonly List<(float Distancia, OmniLight3D Luz)> _lanternas = [];
    private float _esperaDasLanternas, _escuro;

    private void AcenderLanternas(float delta)
    {
        _escuro = Mathf.MoveToward(_escuro, _colonia.Calendario?.Fase is FaseDoDia.Entardecer or FaseDoDia.Noite ? 1f : 0f, delta / 5f);
        _esperaDasLanternas -= delta;
        if (_esperaDasLanternas <= 0f)
        {
            _esperaDasLanternas = 0.5f;
            _lanternas.Clear();
            var olho = GetViewport().GetCamera3D()?.GlobalPosition ?? Vector3.Zero;
            foreach (var visual in _postos.Values)
                if (visual.Lanterna is { } luz) _lanternas.Add((olho.DistanceSquaredTo(luz.GlobalPosition), luz));
            _lanternas.Sort(static (a, b) => a.Distancia.CompareTo(b.Distancia));
            for (var i = 0; i < _lanternas.Count; i++) _lanternas[i].Luz.Visible = i < LanternasAcesas && _escuro > 0f;
        }
        for (var i = 0; i < _lanternas.Count && i < LanternasAcesas; i++)
            if (IsInstanceValid(_lanternas[i].Luz)) _lanternas[i].Luz.LightEnergy = _escuro * (1.9f + 0.12f * Mathf.Sin(_tempo * 6f + i * 2f));
    }

    /// <summary>Dois fornos de pedra prontos, encostados e alinhados aparecem como um só. De três em fila, o último fica sozinho.</summary>
    private void UnirFornos()
    {
        foreach (var (posto, visual) in _postos)
        {
            if (visual.Forno is not { } forno || posto.Tipo.Id != "base:fornalha") continue;
            // Conta quantos há em fila à esquerda: os pares são formados a partir da ponta.
            var antes = 0;
            while (FornoEm(posto, -antes - 1) is not null) antes++;
            var aDireita = antes % 2 == 1;
            forno.Unir(FornoEm(posto, aDireita ? -1 : 1), aDireita);
        }
    }

    private VisualForno? FornoEm(Posto vizinho, int casas)
    {
        var canto = vizinho.Canto;
        var passo = casas * vizinho.Tipo.Largura;
        canto = vizinho.Giro switch
        {
            1 => canto with { Z = canto.Z - passo },
            2 => canto with { X = canto.X - passo },
            3 => canto with { Z = canto.Z + passo },
            _ => canto with { X = canto.X + passo },
        };
        foreach (var (posto, visual) in _postos)
            if (visual.Forno is not null && posto.Tipo == vizinho.Tipo && posto.Giro == vizinho.Giro && posto.Canto == canto) return visual.Forno;
        return null;
    }

    /// <summary>Anota onde pousa o que está nos postos. Todo lugar que guarda material solto tem um caixote, mesmo vazio.</summary>
    private void AtualizarLugares()
    {
        _caixas.Clear();
        _emObra.Clear();
        _naBancada.Clear();
        _noForno.Clear();
        _naBigorna.Clear();
        _lugares.Clear();
        _giroDoLugar.Clear();
        foreach (var (posto, visual) in _postos)
            for (var z = 0; z < posto.Profundidade; z++)
                for (var x = 0; x < posto.Largura; x++)
                {
                    var c = new Celula(posto.Canto.X + x, posto.Canto.Y, posto.Canto.Z + z);
                    // Na bancada de duas metades, cada uma cuida só das células dela.
                    var (dx, dz) = posto.NoDesenho(c);
                    if (posto.Tipo.Lugares[dz][dx] is var lugar && lugar == TipoPosto.DaOutraMetade) continue;
                    if (posto.Giro != 0) _giroDoLugar[c] = Angulo(posto);
                    var (mx, mz) = posto.MeioDoLugar(c);
                    var piso = ModelosArmazem.TemEstrado(visual.Modelo.Mesh) ? ModelosArmazem.Piso : posto.Tipo.Porta is null ? PisoDosPostos : 0f;
                    // O que já chegou a uma obra conta, mas não aparece: a silhueta fica limpa.
                    if (!posto.Pronto) _emObra.Add(c);
                    // Na montagem, o material ocupa uma célula por lugar.
                    if (!posto.Pronto) (mx, mz) = (c.X + 0.5f, c.Z + 0.5f);
                    _lugares[c] = (new Vector3(mx, posto.Canto.Y + piso, mz), posto.Pronto ? posto.Tipo.Lado : 1);
                    // Um estrado de 1 bloco por 2 de fundo: a tora ocupa os dois, e cada célula empilha de um lado.
                    if (posto.Pronto && !posto.Tipo.Universal && _colonia.ItemGuardadoEm(c) == "base:lenha" && (visual.Modelo.Mesh == ModelosArmazem.Serraria || visual.Modelo.Mesh == ModelosArmazem.SerrariaEstreita || visual.Modelo.Mesh == ModelosArmazem.DepositoDeMadeira))
                    {
                        var meio = NoMapa(posto).AffineInverse() * new Vector3(mx, posto.Canto.Y, mz);
                        _lugares[c] = (NoMapa(posto, new Vector3(meio.X + (dz == 0 ? -1f : 1f) * (ModelosArmazem.RaioDaTora + 0.01f), piso, 1f)), ModelosArmazem.EmColuna);
                        continue;
                    }
                    if (posto is { Pronto: true, Tipo.Universal: true })
                    {
                        var dentro = _colonia.ItemEm(c)?.Tipo;
                        if (dentro == "base:lenha") _lugares[c] = (_lugares[c].Meio, ModelosArmazem.EmFileira);
                        if (dentro is null) continue;
                    }
                    // Na frente do casulo não há caixote: ele o esconderia, e é por ali que o Gelmo sai.
                    if (visual.Casulo is not null || visual.Sentinela is not null) continue;
                    if (visual.Armeiro is not null || visual.CaixaDeFlechas is not null)
                    {
                        _noForno.Add(c);
                        continue;
                    }
                    // A peça pronta fica em cima da bigorna ou da mesa, virada como foi feita.
                    if ((visual.Forja is not null || visual.BancadaDeArco is not null) && posto.Saidas.Count > 0 && c == posto.Saidas[0])
                    {
                        _lugares[c] = (NoMapa(posto, visual.Forja is not null ? VisualForja.Bigorna : VisualBancadaDeArco.Mesa), 1);
                        _naBigorna.Add(c);
                        continue;
                    }
                    // O terceiro material fica atrás do fogo, dentro da pedra.
                    if (visual.Forja is not null && lugar == "#3")
                    {
                        _noForno.Add(c);
                        continue;
                    }
                    if (visual.Avancada is not null && lugar.StartsWith('#'))
                    {
                        if (lugar == "#>")
                        {
                            _lugares[c] = (NoMapa(posto, VisualBancadaAvancada.Mesa(posto.Principal is not null)), 1);
                            _naBigorna.Add(c);
                        }
                        else _noForno.Add(c);
                        continue;
                    }
                    // O forno desenha as barras dele; a lenha de trás da fundição fica à vista.
                    if (visual.Forno is not null)
                    {
                        if (_colonia.ItemGuardadoEm(c) != "base:lenha" || posto.Tipo.Id == "base:fornalha") _noForno.Add(c);
                        continue;
                    }
                    if (visual.Bancada is not null)
                    {
                        _naBancada.Add(c);
                        continue;
                    }
                    if (_colonia.ItemGuardadoEm(c) is not { Length: > 0 } tipo || tipo == TipoPosto.Extensao || !ModelosArmazem.EmCaixa(_catalogo[tipo])) continue;
                    // As pedras que o cascalho virou ficam no lugar da caixa até alguém levar.
                    if (_colonia.ItemEm(c) is { } outro && outro.Tipo != tipo) continue;
                    _caixas.Add(c);
                }
        if (_caixotes.InstanceCount < _caixas.Count) _caixotes.InstanceCount = _caixas.Count * 2;
        var i = 0;
        foreach (var c in _caixas)
            if (!Corte.Esconde(c.Y)) _caixotes.SetInstanceTransform(i++, new Transform3D(new Basis(Vector3.Up, _giroDoLugar.GetValueOrDefault(c)).Scaled(Vector3.One * (_lugares[c].Lado / 2f)), _lugares[c].Meio));
        _caixotes.VisibleInstanceCount = i;
    }

    private void AtualizarTexto(Gelmo gelmo, Boneco boneco)
    {
        var estado = (gelmo.Tarefa?.Tipo, gelmo.Tarefa?.Descricao, gelmo.Item, gelmo.Tarefa?.Motivo ?? gelmo.Motivo, gelmo.Tonto, gelmo.ComFome, Comendo(gelmo),
            gelmo.Desmaiado ? 1 : gelmo.Inimigo is not null ? 2 + (int)(gelmo.Vida / 10f) : gelmo.Ferido ? 20 + (int)(gelmo.Vida / 5f) : 0, (_colonia.SoLuta(gelmo), gelmo.Atirando, gelmo.Flechas, gelmo.AvisoDoTiro));
        if (estado == boneco.Mostrado) return;
        boneco.Mostrado = estado;

        // Sem flechas ou sem ver o alvo: o aviso vale mais que "de guarda" ou "indo".
        var motivo = estado.Item4 != Motivo.Nenhum ? estado.Item4 : gelmo.Inimigo is null || !gelmo.Trabalhando ? gelmo.AvisoDoTiro : Motivo.Nenhum;
        var problema = motivo != Motivo.Nenhum;
        boneco.Texto.Text = gelmo.Desmaiado ? "desmaiado" : gelmo.Tonto ? "ai, minha cabeça!" : gelmo.Inimigo is not null ? $"{(gelmo.Atirando ? "atirando" : problema ? motivo.Texto() + "\nlutando" : "lutando")} ({Mathf.CeilToInt(gelmo.Vida)}%)" :
            gelmo.Deitado ? $"descansando ({Mathf.CeilToInt(gelmo.Vida)}%)" : problema ? $"! {motivo.Texto()}" : Atividade(gelmo);
        if (gelmo.ComFome && gelmo.Tarefa?.Tipo != TipoTarefa.Comer) boneco.Texto.Text = $"com fome\n{boneco.Texto.Text}".TrimEnd();
        boneco.Texto.Modulate = problema || gelmo.ComFome || gelmo.Ferido || gelmo.Inimigo is not null ? CorDoProblema : CorDaAtividade;
    }

    private static bool Comendo(Gelmo gelmo) => gelmo is { Tarefa.Tipo: TipoTarefa.Comer, Item: not null, Trabalhando: true };

    private string Atividade(Gelmo gelmo)
    {
        if (gelmo.Nadando) return "saindo da água";
        if (gelmo.Tarefa is not { } tarefa) return !_colonia.SoLuta(gelmo) ? "" : gelmo.Flechas switch { 0 => "de guarda", 1 => "de guarda, 1 flecha especial", var n => $"de guarda, {n} flechas especiais" };
        var nome = (gelmo.Item ?? tarefa.Item) is { } item ? _catalogo[item.Tipo].Nome : "";
        return tarefa.Tipo switch
        {
            TipoTarefa.Ir => "indo",
            TipoTarefa.Descansar => "indo para a cama",
            TipoTarefa.Comer => Comendo(gelmo) ? "comendo" : gelmo.Item is null ? "indo comer" : "indo para a mesa",
            TipoTarefa.Pegar => $"buscando {nome}",
            TipoTarefa.Vestir => $"buscando para vestir: {nome}",
            TipoTarefa.Encher => "buscando flechas",
            TipoTarefa.Tirar => "tirando equipamento",
            TipoTarefa.Largar => $"largando {nome}",
            TipoTarefa.Cavar => "cavando",
            TipoTarefa.Plantar or TipoTarefa.ColherMel when tarefa.Item is not null && gelmo.Item is null => $"buscando {nome}",
            TipoTarefa.Coletar or TipoTarefa.Produzir or TipoTarefa.Plantar or TipoTarefa.ColherMel or TipoTarefa.Empurrar or TipoTarefa.Reparar => tarefa.Descricao ?? "",
            TipoTarefa.Construir => gelmo.Item is not null ? "construindo" : tarefa.Peca?.Forma.Material is null ? "buscando bloco" : "buscando tábua",
            _ => gelmo.Item is null ? $"buscando {nome}" : $"levando {nome}",
        };
    }

    private ArrayMesh ModeloDe(TipoItem tipo)
    {
        if (!_modelosDeItens.TryGetValue(tipo.Id, out var modelo)) _modelosDeItens.Add(tipo.Id, modelo = ModelosColonia.Item(tipo));
        return modelo;
    }

    private MeshInstance3D CriarItem(Item item)
    {
        var modelo = ModeloDe(_catalogo[item.Tipo]);
        var visual = new MeshInstance3D { Mesh = modelo, MaterialOverride = item.Tipo == Colonia.CristalDoCoracao ? _brilhoDoCoracao : modelo.SurfaceGetMaterial(0) is null ? _material : null };
        if (item.Tipo == Colonia.CristalDoCoracao)
            visual.AddChild(new OmniLight3D { LightColor = new Color("ff9a45"), OmniRange = 6f, LightEnergy = 1.8f });
        AddChild(visual);
        _itens.Add(item, visual);
        return visual;
    }

    public static MeshInstance3D CriarAnel(float raio, Color cor) => new()
    {
        Mesh = new TorusMesh { InnerRadius = raio - 0.06f, OuterRadius = raio, Rings = 24, RingSegments = 6 },
        MaterialOverride = new StandardMaterial3D { AlbedoColor = cor, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        Position = new Vector3(0, 0.05f, 0),
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        Visible = false,
    };
}
