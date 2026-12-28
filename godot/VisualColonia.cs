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
    private static readonly Color CorDoCristal = new("ffc65c");

    private sealed class Boneco
    {
        public required Node3D Raiz { get; init; }
        public required Node3D Corpo { get; init; }
        public required Label3D Texto { get; init; }
        public required MeshInstance3D Anel { get; init; }
        public required Node3D Estrelas { get; init; }
        public required StandardMaterial3D Cristal { get; init; }
        public (TipoTarefa? Tarefa, string? Descricao, Item? Item, Motivo Motivo, bool Tonto, bool ComFome, bool Comendo) Mostrado { get; set; } = (null, null, null, (Motivo)(-1), false, false, false);
        public float Passada { get; set; }
        public float Tontura { get; set; }
    }

    private readonly Dictionary<Gelmo, Boneco> _bonecos = [];
    private readonly Dictionary<Item, MeshInstance3D> _itens = [];
    private readonly Dictionary<string, ArrayMesh> _modelosDeItens = [];
    private readonly StandardMaterial3D _material = new()
    {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = 0.9f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private readonly StandardMaterial3D _gelatina = new()
    {
        AlbedoColor = new Color(1f, 1f, 1f, 0.8f),
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        // Grava a profundidade antes, para um braço não aparecer através do outro.
        Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass,
        Roughness = 0.25f,
        RimEnabled = true,
        Rim = 0.6f,
        RimTint = 0.6f,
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
    private readonly MultiMesh _escadas = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
    private readonly List<Item> _sumiram = [];
    private double _esperaDasObras;
    private float _tempo;

    public HashSet<Gelmo> Selecionados { get; } = [];
    public Item? ItemSelecionado { get; set; }

    public void Iniciar(Colonia colonia, CatalogoItens catalogo)
    {
        (_colonia, _catalogo) = (colonia, catalogo);
        _anelDoItem = CriarAnel(0.5f, new Color("ffe08a"));
        AddChild(_anelDoItem);
        CriarFantasmas(TipoTarefa.Cavar, new Color(0.95f, 0.55f, 0.25f, 0.35f), 1.03f);
        CriarFantasmas(TipoTarefa.Coletar, new Color(0.95f, 0.55f, 0.25f, 0.35f), 1.3f);
        CriarFantasmas(TipoTarefa.Plantar, new Color(0.5f, 0.9f, 0.4f, 0.4f), 0.5f);
        CriarFantasmas(TipoTarefa.Construir, new Color(0.55f, 0.8f, 1f, 0.3f), 0.96f);
        _escadas.Mesh = ModelosColonia.Escada();
        AddChild(new MultiMeshInstance3D { Multimesh = _urgentes, MaterialOverride = MaterialFantasma(new Color(1f, 0.8f, 0.2f, 0.9f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddChild(new MultiMeshInstance3D { Multimesh = _escadas, MaterialOverride = _material });

        var (gelatina, solido, cristal) = (ModelosColonia.GelmoGelatina(), ModelosColonia.GelmoSolido(), ModelosColonia.GelmoCristal());
        foreach (var gelmo in colonia.Gelmos)
        {
            var raiz = new Node3D { Name = gelmo.Nome };
            var corpo = new MeshInstance3D { Mesh = gelatina, MaterialOverride = _gelatina };
            corpo.AddChild(new MeshInstance3D { Mesh = solido, MaterialOverride = _material });
            var brilho = new StandardMaterial3D
            {
                AlbedoColor = CorDoCristal,
                VertexColorUseAsAlbedo = true,
                EmissionEnabled = true,
                Emission = CorDoCristal,
                Roughness = 0.2f,
            };
            corpo.AddChild(new MeshInstance3D { Mesh = cristal, MaterialOverride = brilho });
            var anel = CriarAnel(0.55f, new Color("fff3c4"));
            var texto = CriarTexto(new Vector3(0, 1.95f, 0));
            raiz.AddChild(corpo);
            raiz.AddChild(anel);
            raiz.AddChild(texto);
            var estrelas = CriarEstrelas();
            raiz.AddChild(estrelas);
            AddChild(raiz);
            _bonecos.Add(gelmo, new Boneco { Raiz = raiz, Corpo = corpo, Texto = texto, Anel = anel, Estrelas = estrelas, Cristal = brilho });
        }
    }

    /// <summary>Mistura vai de 0 (tick anterior) a 1 (tick atual).</summary>
    public void Atualizar(float mistura, float delta)
    {
        foreach (var (gelmo, boneco) in _bonecos)
        {
            boneco.Raiz.Position = VisualPontes.Ajustar(_colonia, ParaGodot(gelmo.PosicaoAnterior).Lerp(ParaGodot(gelmo.Posicao), mistura));
            boneco.Anel.Visible = Selecionados.Contains(gelmo);

            var direcao = gelmo.Posicao - gelmo.PosicaoAnterior;
            if (new Vector2(direcao.X, direcao.Z).LengthSquared() > 1e-6f)
            {
                var giro = Mathf.Atan2(-direcao.X, -direcao.Z);
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, giro, 1f - Mathf.Exp(-12f * delta)), 0);
            }

            // À mesa, come virado para ela.
            else if (gelmo.Tarefa is { Assento: not null, Posto: { } mesa } && Comendo(gelmo))
            {
                var giro = gelmo.Posicao.X < mesa.Canto.X + mesa.Tipo.Largura / 2f ? -Mathf.Pi / 2f : Mathf.Pi / 2f;
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, giro, 1f - Mathf.Exp(-12f * delta)), 0);
            }

            // Balanço provisório no lugar da animação de andar.
            boneco.Passada = gelmo.Andando || gelmo.Trabalhando ? boneco.Passada + delta * 9f : 0f;
            boneco.Corpo.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(boneco.Passada)) * 0.07f, 0);
            boneco.Corpo.Rotation = boneco.Corpo.Rotation with { Z = Mathf.Sin(boneco.Passada) * 0.07f };
            // Corpo de gelatina: estica no alto do passo e achata na pisada, sem mudar de volume.
            var altura = 0.96f + Mathf.Abs(Mathf.Sin(boneco.Passada)) * 0.08f;
            // Tombo é só um susto: achata, cambaleia com estrelas em volta da cabeça, e o cristal pisca.
            boneco.Estrelas.Visible = gelmo.Tonto;
            if (!gelmo.Tonto) boneco.Tontura = 0f;
            else altura = 1f - 0.4f * Mathf.Exp(-3f * boneco.Tontura) * Mathf.Cos(boneco.Tontura * 14f);
            var largura = 1f / Mathf.Sqrt(altura);
            boneco.Corpo.Scale = new Vector3(largura, altura, largura);
            // O cristal enfraquece com a fome e pisca na tontura.
            var brilho = Mathf.Clamp(gelmo.Saciedade / 45f, 0.12f, 1f);
            if (gelmo.Tonto && Mathf.Sin(boneco.Tontura * 16f) < 0f) brilho = 0f;
            boneco.Cristal.EmissionEnergyMultiplier = 0.9f * brilho;
            boneco.Cristal.AlbedoColor = CorDoCristal.Darkened(0.65f * (1f - brilho));
            if (gelmo.Tonto)
            {
                boneco.Tontura += delta;
                boneco.Estrelas.Rotation = new Vector3(0, boneco.Tontura * 5f, 0);
                boneco.Corpo.Rotation = boneco.Corpo.Rotation with { Z = Mathf.Sin(boneco.Tontura * 6f) * 0.22f };
            }
            AtualizarTexto(gelmo, boneco);
        }

        _tempo += delta;
        foreach (var (posto, visual) in _postos)
        {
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
            if (item.Quantidade == 0) _sumiram.Add(item);
        foreach (var item in _sumiram)
        {
            _itens[item].QueueFree();
            _itens.Remove(item);
        }
        if (ItemSelecionado is { Quantidade: 0 }) ItemSelecionado = null;

        foreach (var item in _colonia.Itens)
        {
            if (!_itens.TryGetValue(item, out var visual)) visual = CriarItem(item);
            if (item.Carregador is { } gelmo)
            {
                var boneco = _bonecos[gelmo];
                visual.GlobalTransform = boneco.Corpo.GlobalTransform.TranslatedLocal(new Vector3(0, 0.55f, -0.42f));
            }
            else
            {
                visual.GlobalTransform = new Transform3D(new Basis(Vector3.Up, item.Id * 1.7f), ParaGodot(item.Celula.Centro));
            }
            // O monte cresce com a quantidade.
            visual.Scale = Vector3.One * (0.75f + 0.09f * Mathf.Min(item.Quantidade, 8));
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
                if (t.Tipo == tipo) total++;
            // Aumentar a capacidade apaga o conteúdo, mas tudo é reescrito logo abaixo.
            if (lote.InstanceCount < total) lote.InstanceCount = Mathf.Max(total, lote.InstanceCount * 2);
            var i = 0;
            foreach (var t in _colonia.Tarefas)
                if (t.Tipo == tipo) lote.SetInstanceTransform(i++, new Transform3D(Basis.Identity, ParaGodot(t.Destino.Centro) + Vector3.Up * 0.5f));
            lote.VisibleInstanceCount = total;
        }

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
            if (p.Urgente) _urgentes.SetInstanceTransform(--urgentes, new Transform3D(ponta, new Vector3(p.Canto.X + p.Tipo.Largura / 2f, p.Canto.Y + 1.9f, p.Canto.Z + p.Tipo.Profundidade / 2f)));

        if (_escadas.InstanceCount < _colonia.Escadas.Count) _escadas.InstanceCount = _colonia.Escadas.Count * 2;
        var degrau = 0;
        foreach (var c in _colonia.Escadas) _escadas.SetInstanceTransform(degrau++, new Transform3D(Basis.Identity, ParaGodot(c.Centro)));
        _escadas.VisibleInstanceCount = degrau;

        AtualizarPostos();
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
                    Mesh = posto.Ponte is null ? ModelosColonia.Estrado() : null,
                    MaterialOverride = _material,
                    Position = new Vector3(posto.Canto.X, posto.Canto.Y, posto.Canto.Z),
                };
                var texto = CriarTexto(new Vector3(posto.Tipo.Largura / 2f, 2.3f, posto.Tipo.Profundidade / 2f));
                modelo.AddChild(texto);
                AddChild(modelo);
                _postos.Add(posto, visual = new VisualDePosto { Modelo = modelo, Texto = texto });
            }

            if (posto.Pronto && !visual.Pronto)
            {
                visual.Pronto = true;
                visual.Modelo.Mesh = ModelosColonia.Posto(posto.Tipo);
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
            if (visual.Luz is not null) visual.Luz.Visible = posto.EmUso || posto.Mesa;

            var aviso = posto.Falta is not { } falta || posto.EmUso ? ""
                : (posto.Pronto ? "falta " : $"{posto.Tipo.Nome}: falta ") + $"{_catalogo[falta.Tipo].Nome} ({falta.Quantidade})";
            if (visual.Texto.Text == aviso) continue;
            visual.Texto.Text = aviso;
            visual.Texto.Modulate = CorDoProblema;
        }
    }

    private void AtualizarTexto(Gelmo gelmo, Boneco boneco)
    {
        var estado = (gelmo.Tarefa?.Tipo, gelmo.Tarefa?.Descricao, gelmo.Item, gelmo.Tarefa?.Motivo ?? gelmo.Motivo, gelmo.Tonto, gelmo.ComFome, Comendo(gelmo));
        if (estado == boneco.Mostrado) return;
        boneco.Mostrado = estado;

        var problema = estado.Item4 != Motivo.Nenhum;
        boneco.Texto.Text = gelmo.Tonto ? "ai, minha cabeça!" : problema ? $"! {estado.Item4.Texto()}" : Atividade(gelmo);
        if (gelmo.ComFome && gelmo.Tarefa?.Tipo != TipoTarefa.Comer) boneco.Texto.Text = $"com fome\n{boneco.Texto.Text}".TrimEnd();
        boneco.Texto.Modulate = problema || gelmo.ComFome ? CorDoProblema : CorDaAtividade;
    }

    private static bool Comendo(Gelmo gelmo) => gelmo is { Tarefa.Tipo: TipoTarefa.Comer, Item: not null, Trabalhando: true };

    private string Atividade(Gelmo gelmo)
    {
        if (gelmo.Tarefa is not { } tarefa) return "";
        var nome = (gelmo.Item ?? tarefa.Item) is { } item ? _catalogo[item.Tipo].Nome : "";
        return tarefa.Tipo switch
        {
            TipoTarefa.Ir => "indo",
            TipoTarefa.Comer => Comendo(gelmo) ? "comendo" : gelmo.Item is null ? "indo comer" : "indo para a mesa",
            TipoTarefa.Pegar => $"buscando {nome}",
            TipoTarefa.Largar => $"largando {nome}",
            TipoTarefa.Cavar => "cavando",
            TipoTarefa.Coletar or TipoTarefa.Produzir or TipoTarefa.Plantar => tarefa.Descricao ?? "",
            TipoTarefa.Construir => gelmo.Item is null ? "buscando bloco" : "construindo",
            _ => gelmo.Item is null ? $"buscando {nome}" : $"levando {nome}",
        };
    }

    private MeshInstance3D CriarItem(Item item)
    {
        if (!_modelosDeItens.TryGetValue(item.Tipo, out var modelo))
            _modelosDeItens.Add(item.Tipo, modelo = ModelosColonia.Item(_catalogo[item.Tipo]));
        var visual = new MeshInstance3D { Mesh = modelo, MaterialOverride = _material };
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
