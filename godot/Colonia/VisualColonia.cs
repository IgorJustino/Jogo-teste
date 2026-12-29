using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Mostra Gelmos e itens, com um texto sobre cada Gelmo dizendo o que faz ou por que parou.</summary>
public partial class VisualColonia : Node3D
{
    private static readonly Color CorDaAtividade = new("f4ead6");
    private static readonly Color CorDoProblema = new("ffb347");

    private sealed class Boneco
    {
        public required Node3D Raiz { get; init; }
        public required BonecoGelmo Corpo { get; init; }
        public required Label3D Texto { get; init; }
        public required MeshInstance3D Anel { get; init; }
        public required Node3D Estrelas { get; init; }
        public (TipoTarefa? Tarefa, string? Descricao, Item? Item, Motivo Motivo, bool Tonto, bool ComFome, bool Comendo, int Saude) Mostrado { get; set; } = (null, null, null, (Motivo)(-1), false, false, false, 0);
    }

    private readonly Dictionary<Gelmo, Boneco> _bonecos = [];
    private readonly Dictionary<Oco, VisualOco> _ocos = [];
    private readonly Dictionary<Item, MeshInstance3D> _itens = [];
    private readonly Dictionary<string, ArrayMesh> _modelosDeItens = [];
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
        VertexColorIsSrgb = true,
        EmissionEnabled = true,
        Emission = new Color("38b6e0"),
        Roughness = 0.15f,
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
        public bool Pronto { get; set; }
    }

    private readonly Dictionary<Posto, VisualDePosto> _postos = [];
    private readonly Dictionary<TipoTarefa, MultiMesh> _obras = [];
    // Marca amarela sobre cada tarefa urgente.
    private readonly MultiMesh _urgentes = new()
    {
        TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
        Mesh = new PrismMesh { Size = new Vector3(0.4f, 0.4f, 0.4f) },
    };
    // Um lote por forma marcada para construção, e outro para as rachaduras das que não são caixas.
    private readonly Dictionary<(TipoForma Forma, bool Espelho), MultiMesh> _pecas = [];
    private readonly Dictionary<TipoForma, MultiMesh> _rachadurasDeEscada = [];
    private readonly StandardMaterial3D _corDaPeca = VisualPecas.Material(new Color(0.55f, 0.8f, 1f, 0.5f));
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
    private double _esperaDasObras;
    private float _tempo;

    public HashSet<Gelmo> Selecionados { get; } = [];
    public Item? ItemSelecionado { get; set; }

    public void Iniciar(Colonia colonia, Catalogos catalogos, Texture2D rachaduras)
    {
        (_colonia, _catalogo, _blocos) = (colonia, catalogos.Itens, catalogos.Blocos);
        _anelDoItem = CriarAnel(0.5f, new Color("ffe08a"));
        AddChild(_anelDoItem);
        CriarFantasmas(TipoTarefa.Cavar, new Color(0.95f, 0.55f, 0.25f, 0.35f), 1.03f);
        CriarFantasmas(TipoTarefa.Coletar, new Color(0.95f, 0.55f, 0.25f, 0.35f), 1.3f);
        CriarFantasmas(TipoTarefa.Plantar, new Color(0.5f, 0.9f, 0.4f, 0.4f), 0.5f);
        CriarFantasmas(TipoTarefa.Construir, new Color(0.55f, 0.8f, 1f, 0.3f), 0.96f);
        _escadas.Mesh = ModelosColonia.Escada();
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
        var corpo = new BonecoGelmo();
        corpo.Iniciar(_catalogo);
        var anel = CriarAnel(0.55f, new Color("fff3c4"));
        var texto = CriarTexto(new Vector3(0, 1.95f, 0));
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

    private void AtualizarOcos(float mistura, float delta)
    {
        foreach (var oco in _colonia.Ocos)
        {
            if (!_ocos.TryGetValue(oco, out var visual))
            {
                _ocos.Add(oco, visual = new VisualOco(_brilhoDoCoracao, CriarTexto(new Vector3(0, 2.35f, 0))));
                AddChild(visual);
            }
            visual.Atualizar(_colonia, oco, mistura, delta);
        }
    }

    /// <summary>Mistura vai de 0 (tick anterior) a 1 (tick atual).</summary>
    public void Atualizar(float mistura, float delta)
    {
        foreach (var (gelmo, boneco) in _bonecos)
        {
            var pes = System.Numerics.Vector3.Lerp(gelmo.PosicaoAnterior, gelmo.Posicao, mistura);
            pes.Y = _colonia.AlturaDosPes(gelmo, pes);
            boneco.Raiz.Position = VisualPontes.Ajustar(_colonia, ParaGodot(pes));
            boneco.Anel.Visible = Selecionados.Contains(gelmo);

            var direcao = gelmo.Posicao - gelmo.PosicaoAnterior;
            // A cabeceira da cama fica em -Z: de costas para ela, ele cai com a cabeça no travesseiro.
            if (BonecoGelmo.NaCama(gelmo))
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, Mathf.Pi, 1f - Mathf.Exp(-12f * delta)), 0);
            else if (new Vector2(direcao.X, direcao.Z).LengthSquared() > 1e-6f)
            {
                var giro = Mathf.Atan2(-direcao.X, -direcao.Z);
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, giro, 1f - Mathf.Exp(-12f * delta)), 0);
            }

            else if (gelmo.Inimigo is { } inimigo)
            {
                var ate = inimigo.Posicao - gelmo.Posicao;
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, Mathf.Atan2(-ate.X, -ate.Z), 1f - Mathf.Exp(-12f * delta)), 0);
            }

            // À mesa, come virado para ela.
            else if (gelmo.Tarefa is { Assento: not null, Posto: { } mesa } && Comendo(gelmo))
            {
                var giro = gelmo.Posicao.X < mesa.Canto.X + mesa.Largura / 2f ? -Mathf.Pi / 2f : Mathf.Pi / 2f;
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, giro, 1f - Mathf.Exp(-12f * delta)), 0);
            }

            boneco.Corpo.Atualizar(gelmo, delta);
            boneco.Estrelas.Visible = gelmo.Tonto;
            if (gelmo.Tonto) boneco.Estrelas.RotateY(delta * 5f);
            AtualizarTexto(gelmo, boneco);
        }

        AtualizarOcos(mistura, delta);
        _tempo += delta;
        foreach (var (posto, visual) in _postos)
        {
            visual.Porta?.Atualizar(_colonia, delta);
            if (visual.Cristal is { } cristal)
            {
                // Bate devagar, como um coração.
                var batida = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(_tempo * 2.2f), 3f);
                cristal.Position = cristal.Position with { Y = 1.75f + 0.04f * Mathf.Sin(_tempo * 1.1f) };
                cristal.Scale = Vector3.One * (1f + 0.03f * batida);
                _brilhoDoCoracao.EmissionEnergyMultiplier = 0.12f + 0.4f * batida;
                visual.Luz!.LightEnergy = posto.SemCristal ? 0f : 1.4f + 1.2f * batida;
                cristal.Visible = !posto.SemCristal;
            }
            if (visual.Chama is not { } chama) continue;
            var tremor = 0.9f + 0.1f * Mathf.Sin(_tempo * 11f + posto.Id) + 0.06f * Mathf.Sin(_tempo * 23f);
            chama.Scale = new Vector3(1f, tremor, 1f);
            visual.Luz!.LightEnergy = 1.8f * tremor;
        }

        _esperaDasObras -= delta;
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
        }
        if (ItemSelecionado is { Quantidade: 0 } or { VestidoPor: not null }) ItemSelecionado = null;

        foreach (var item in _colonia.Itens)
        {
            if (!_itens.TryGetValue(item, out var visual)) visual = CriarItem(item);
            if (item.Carregador is { } gelmo)
            {
                var boneco = _bonecos[gelmo];
                visual.GlobalTransform = new Transform3D(new Basis(Vector3.Up, boneco.Corpo.Rotation.Y), boneco.Corpo.LugarDaCarga);
            }
            else
            {
                visual.GlobalTransform = new Transform3D(new Basis(Vector3.Up, item.Id * 1.7f), ParaGodot(item.Celula.Centro));
            }
            // O monte cresce com a quantidade.
            visual.Scale = Vector3.One * (0.75f + 0.09f * Mathf.Min(item.Quantidade, 8));
            // O cristal tem a origem no meio, e não no pé.
            if (item.Tipo == Colonia.CristalDoCoracao) (visual.Scale, visual.Position) = (Vector3.One * 0.55f, visual.Position + Vector3.Up * (item.Carregador is null ? 0.42f : 0.25f));
        }

        _anelDoItem.Visible = ItemSelecionado is { Carregador: null };
        if (ItemSelecionado is not null) _anelDoItem.Position = ParaGodot(ItemSelecionado.Celula.Centro) + Vector3.Up * 0.05f;
    }

    public static Vector3 ParaGodot(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    private static Node3D CriarEstrelas()
    {
        var volta = new Node3D { Position = new Vector3(0, 1.62f, 0), Visible = false };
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

    private void CriarFantasmas(TipoTarefa tipo, Color cor, float tamanho)
    {
        var lote = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new BoxMesh { Size = Vector3.One * tamanho },
        };
        _obras.Add(tipo, lote);
        AddChild(new MultiMeshInstance3D { Multimesh = lote, MaterialOverride = MaterialFantasma(cor), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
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
        foreach (var (tipo, lote) in _obras)
        {
            var total = 0;
            foreach (var t in _colonia.Tarefas)
                if (t.Tipo == tipo && t.Peca is null) total += _colonia.PecaCavada(t)?.Celulas.Count ?? 1;
            // Aumentar a capacidade apaga o conteúdo, mas tudo é reescrito logo abaixo.
            if (lote.InstanceCount < total) lote.InstanceCount = Mathf.Max(total, lote.InstanceCount * 2);
            var i = 0;
            foreach (var t in _colonia.Tarefas)
            {
                if (t.Tipo != tipo || t.Peca is not null) continue;
                if (_colonia.PecaCavada(t) is not { } peca) Marcar(t.Destino);
                else foreach (var c in peca.Celulas) Marcar(c);
            }
            lote.VisibleInstanceCount = total;

            void Marcar(Celula c) => lote.SetInstanceTransform(i++, new Transform3D(Basis.Identity, ParaGodot(c.Centro) + Vector3.Up * 0.5f));
        }
        AtualizarPecas();

        var urgentes = 0;
        foreach (var t in _colonia.Tarefas)
            if (t.Urgente && !t.Automatica) urgentes++;
        foreach (var p in _colonia.Postos)
            if (p.Urgente) urgentes++;
        if (_urgentes.InstanceCount < urgentes) _urgentes.InstanceCount = urgentes * 2;
        _urgentes.VisibleInstanceCount = urgentes;
        // De ponta para baixo, apontando para o trabalho.
        var ponta = Basis.FromEuler(new Vector3(Mathf.Pi, 0, 0));
        foreach (var t in _colonia.Tarefas)
            if (t.Urgente && !t.Automatica) _urgentes.SetInstanceTransform(--urgentes, new Transform3D(ponta, ParaGodot(t.Destino.Centro) + Vector3.Up * 1.5f));
        foreach (var p in _colonia.Postos)
            if (p.Urgente) _urgentes.SetInstanceTransform(--urgentes, new Transform3D(ponta, new Vector3(p.Canto.X + p.Largura / 2f, p.Canto.Y + 1.9f, p.Canto.Z + p.Profundidade / 2f)));

        if (_escadas.InstanceCount < _colonia.Escadas.Count) _escadas.InstanceCount = _colonia.Escadas.Count * 2;
        var degrau = 0;
        foreach (var c in _colonia.Escadas) _escadas.SetInstanceTransform(degrau++, new Transform3D(Basis.Identity, ParaGodot(c.Centro)));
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

    /// <summary>Peças a construir, no formato delas. Quando já chegou parte dos blocos, ficam mais opacas.</summary>
    private void AtualizarPecas()
    {
        foreach (var lote in _pecas.Values) lote.VisibleInstanceCount = 0;
        foreach (var t in _colonia.Tarefas)
        {
            if (t.Peca is not { } peca) continue;
            if (!_pecas.TryGetValue((peca.Forma, peca.Espelho), out var lote))
                _pecas.Add((peca.Forma, peca.Espelho), lote = CriarLote(VisualPecas.Modelo(_blocos, peca.Forma, peca.Espelho), _corDaPeca, false));
            var i = Reservar(lote);
            lote.SetInstanceTransform(i, VisualPecas.Lugar(peca, 0.98f));
            lote.SetInstanceColor(i, new Color(1f, 1f, 1f, 1f + t.Entregues / (float)peca.Forma.Custo));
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

        // Aumentar a capacidade apaga o conteúdo: o que já estava escrito é copiado de volta.
        static int Reservar(MultiMesh lote)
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
    }

    private static Label3D CriarTexto(Vector3 posicao) => new()
    {
        Position = posicao,
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        FixedSize = true,
        PixelSize = 0.0007f,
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
                    Mesh = posto.Ponte is null && posto.Tipo.Porta is null ? ModelosColonia.Estrado() : null,
                    MaterialOverride = _material,
                    Position = new Vector3(posto.Canto.X, posto.Canto.Y, posto.Canto.Z),
                };
                var texto = CriarTexto(new Vector3(posto.Largura / 2f, posto.Tipo.Porta is { } vao ? vao.Altura + 0.5f : 2.3f, posto.Profundidade / 2f));
                modelo.AddChild(texto);
                AddChild(modelo);
                _postos.Add(posto, visual = new VisualDePosto { Modelo = modelo, Texto = texto });
                if (posto.Tipo.Porta is not null)
                {
                    visual.Porta = new VisualPorta(posto);
                    modelo.AddChild(visual.Porta);
                }
            }

            if (posto.Pronto && !visual.Pronto)
            {
                visual.Pronto = true;
                if (visual.Porta is null) visual.Modelo.Mesh = ModelosColonia.Posto(posto.Tipo);
                if (posto.Tipo.Id == "base:forja")
                {
                    visual.Luz = new OmniLight3D { Position = new Vector3(0.6f, 0.9f, 1.4f), LightColor = new Color("7fe3ff"), OmniRange = 5f, LightEnergy = 2f };
                    visual.Modelo.AddChild(visual.Luz);
                }
                if (posto.Tipo.Id == "base:coracao")
                {
                    visual.Luz = new OmniLight3D { Position = new Vector3(1.5f, 2.6f, 1.4f), LightColor = new Color("7fe3ff"), OmniRange = 9f };
                    visual.Cristal = new MeshInstance3D { Mesh = ModelosColonia.Cristal(), MaterialOverride = _brilhoDoCoracao, Position = new Vector3(1.5f, 1.75f, 1.2f) };
                    visual.Modelo.AddChild(visual.Luz);
                    visual.Modelo.AddChild(visual.Cristal);
                }
                if (posto.Tipo.Id == "base:fornalha")
                {
                    visual.Luz = new OmniLight3D { Position = new Vector3(0.5f, 0.6f, 1.4f), LightColor = new Color("ff9a45"), OmniRange = 4f, LightEnergy = 1.5f };
                    visual.Modelo.AddChild(visual.Luz);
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
            if (visual.Luz is not null) visual.Luz.Visible = posto.EmUso || posto.Mesa || visual.Cristal is not null;

            var aviso = posto.SemCristal ? "caldeira vazia: falta o Coração"
                : posto.Dano > 0f ? $"{posto.Tipo.Nome}: aguenta mais {Mathf.CeilToInt(100f * (1f - posto.Dano / (posto.Tipo.Porta?.Resistencia ?? 150f)))}%"
                : posto.Pronto && posto.Impedimento != Motivo.Nenhum ? $"{posto.Tipo.Nome}: {posto.Impedimento.Texto()}"
                : posto.Falta is not { } falta || posto.EmUso ? ""
                : (posto.Pronto ? "falta " : $"{posto.Tipo.Nome}: falta ") + $"{_catalogo[falta.Tipo].Nome} ({falta.Quantidade})";
            if (visual.Texto.Text == aviso) continue;
            visual.Texto.Text = aviso;
            visual.Texto.Modulate = CorDoProblema;
        }
    }

    private void AtualizarTexto(Gelmo gelmo, Boneco boneco)
    {
        var estado = (gelmo.Tarefa?.Tipo, gelmo.Tarefa?.Descricao, gelmo.Item, gelmo.Tarefa?.Motivo ?? gelmo.Motivo, gelmo.Tonto, gelmo.ComFome, Comendo(gelmo),
            gelmo.Desmaiado ? 1 : gelmo.Inimigo is not null ? 2 + (int)(gelmo.Vida / 10f) : gelmo.Ferido ? 20 + (int)(gelmo.Vida / 5f) : 0);
        if (estado == boneco.Mostrado) return;
        boneco.Mostrado = estado;

        var problema = estado.Item4 != Motivo.Nenhum;
        boneco.Texto.Text = gelmo.Desmaiado ? "desmaiado" : gelmo.Tonto ? "ai, minha cabeça!" : gelmo.Inimigo is not null ? $"lutando ({Mathf.CeilToInt(gelmo.Vida)}%)" :
            gelmo.Deitado ? $"descansando ({Mathf.CeilToInt(gelmo.Vida)}%)" : problema ? $"! {estado.Item4.Texto()}" : Atividade(gelmo);
        if (gelmo.ComFome && gelmo.Tarefa?.Tipo != TipoTarefa.Comer) boneco.Texto.Text = $"com fome\n{boneco.Texto.Text}".TrimEnd();
        boneco.Texto.Modulate = problema || gelmo.ComFome || gelmo.Ferido || gelmo.Inimigo is not null ? CorDoProblema : CorDaAtividade;
    }

    private static bool Comendo(Gelmo gelmo) => gelmo is { Tarefa.Tipo: TipoTarefa.Comer, Item: not null, Trabalhando: true };

    private string Atividade(Gelmo gelmo)
    {
        if (gelmo.Nadando) return "saindo da água";
        if (gelmo.Tarefa is not { } tarefa) return "";
        var nome = (gelmo.Item ?? tarefa.Item) is { } item ? _catalogo[item.Tipo].Nome : "";
        return tarefa.Tipo switch
        {
            TipoTarefa.Ir => "indo",
            TipoTarefa.Descansar => "indo para a cama",
            TipoTarefa.Comer => Comendo(gelmo) ? "comendo" : gelmo.Item is null ? "indo comer" : "indo para a mesa",
            TipoTarefa.Pegar => $"buscando {nome}",
            TipoTarefa.Vestir => $"buscando para vestir: {nome}",
            TipoTarefa.Tirar => "tirando equipamento",
            TipoTarefa.Largar => $"largando {nome}",
            TipoTarefa.Cavar => "cavando",
            TipoTarefa.Plantar when tarefa.Item is not null && gelmo.Item is null => $"buscando {nome}",
            TipoTarefa.Coletar or TipoTarefa.Produzir or TipoTarefa.Plantar => tarefa.Descricao ?? "",
            TipoTarefa.Construir => gelmo.Item is null ? "buscando bloco" : "construindo",
            _ => gelmo.Item is null ? $"buscando {nome}" : $"levando {nome}",
        };
    }

    private MeshInstance3D CriarItem(Item item)
    {
        if (!_modelosDeItens.TryGetValue(item.Tipo, out var modelo))
            _modelosDeItens.Add(item.Tipo, modelo = ModelosColonia.Item(_catalogo[item.Tipo]));
        var visual = new MeshInstance3D { Mesh = modelo, MaterialOverride = item.Tipo == Colonia.CristalDoCoracao ? _brilhoDoCoracao : _material };
        if (item.Tipo == Colonia.CristalDoCoracao)
            visual.AddChild(new OmniLight3D { LightColor = new Color("7fe3ff"), OmniRange = 6f, LightEnergy = 1.8f });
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
