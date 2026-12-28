using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>Mostra Musgos e itens, com um texto sobre cada Musgo dizendo o que faz ou por que parou.</summary>
public partial class VisualColonia : Node3D
{
    private static readonly Color CorDaAtividade = new("f4ead6");
    private static readonly Color CorDoProblema = new("ffb347");

    private sealed class Boneco
    {
        public required Node3D Raiz { get; init; }
        public required Node3D Corpo { get; init; }
        public required Label3D Texto { get; init; }
        public required MeshInstance3D Anel { get; init; }
        public (TipoTarefa? Tarefa, Item? Item, Motivo Motivo) Mostrado { get; set; } = (null, null, (Motivo)(-1));
        public float Passada { get; set; }
    }

    private readonly Dictionary<Musgo, Boneco> _bonecos = [];
    private readonly Dictionary<Item, MeshInstance3D> _itens = [];
    private readonly Dictionary<string, ArrayMesh> _modelosDeItens = [];
    private readonly StandardMaterial3D _material = new()
    {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = 0.9f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    private Colonia _colonia = null!;
    private CatalogoItens _catalogo = null!;
    private MeshInstance3D _anelDoItem = null!;

    public HashSet<Musgo> Selecionados { get; } = [];
    public Item? ItemSelecionado { get; set; }

    public void Iniciar(Colonia colonia, CatalogoItens catalogo)
    {
        (_colonia, _catalogo) = (colonia, catalogo);
        _anelDoItem = CriarAnel(0.5f, new Color("ffe08a"));
        AddChild(_anelDoItem);

        var modelo = ModelosColonia.Musgo();
        foreach (var musgo in colonia.Musgos)
        {
            var raiz = new Node3D { Name = musgo.Nome };
            var corpo = new MeshInstance3D { Mesh = modelo, MaterialOverride = _material };
            var anel = CriarAnel(0.55f, new Color("fff3c4"));
            var texto = new Label3D
            {
                Position = new Vector3(0, 1.95f, 0),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FixedSize = true,
                PixelSize = 0.0007f,
                FontSize = 36,
                OutlineSize = 12,
                NoDepthTest = true,
            };
            raiz.AddChild(corpo);
            raiz.AddChild(anel);
            raiz.AddChild(texto);
            AddChild(raiz);
            _bonecos.Add(musgo, new Boneco { Raiz = raiz, Corpo = corpo, Texto = texto, Anel = anel });
        }
    }

    /// <summary>Mistura vai de 0 (tick anterior) a 1 (tick atual).</summary>
    public void Atualizar(float mistura, float delta)
    {
        foreach (var (musgo, boneco) in _bonecos)
        {
            boneco.Raiz.Position = ParaGodot(musgo.PosicaoAnterior).Lerp(ParaGodot(musgo.Posicao), mistura);
            boneco.Anel.Visible = Selecionados.Contains(musgo);

            var direcao = musgo.Posicao - musgo.PosicaoAnterior;
            if (new Vector2(direcao.X, direcao.Z).LengthSquared() > 1e-6f)
            {
                var giro = Mathf.Atan2(-direcao.X, -direcao.Z);
                boneco.Corpo.Rotation = new Vector3(0, Mathf.LerpAngle(boneco.Corpo.Rotation.Y, giro, 1f - Mathf.Exp(-12f * delta)), 0);
            }

            // Balanço provisório no lugar da animação de andar.
            boneco.Passada = musgo.Andando ? boneco.Passada + delta * 9f : 0f;
            boneco.Corpo.Position = new Vector3(0, Mathf.Abs(Mathf.Sin(boneco.Passada)) * 0.07f, 0);
            boneco.Corpo.Rotation = boneco.Corpo.Rotation with { Z = Mathf.Sin(boneco.Passada) * 0.07f };
            AtualizarTexto(musgo, boneco);
        }

        foreach (var item in _colonia.Itens)
        {
            if (!_itens.TryGetValue(item, out var visual)) visual = CriarItem(item);
            if (item.Carregador is { } musgo)
            {
                var boneco = _bonecos[musgo];
                visual.GlobalTransform = boneco.Corpo.GlobalTransform.TranslatedLocal(new Vector3(0, 0.55f, -0.42f));
            }
            else
            {
                visual.GlobalTransform = new Transform3D(new Basis(Vector3.Up, item.Id * 1.7f), ParaGodot(item.Celula.Centro));
            }
        }

        _anelDoItem.Visible = ItemSelecionado is { Carregador: null };
        if (ItemSelecionado is not null) _anelDoItem.Position = ParaGodot(ItemSelecionado.Celula.Centro) + Vector3.Up * 0.05f;
    }

    public static Vector3 ParaGodot(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    private void AtualizarTexto(Musgo musgo, Boneco boneco)
    {
        var estado = (musgo.Tarefa?.Tipo, musgo.Item, musgo.Tarefa?.Motivo ?? musgo.Motivo);
        if (estado == boneco.Mostrado) return;
        boneco.Mostrado = estado;

        var problema = estado.Item3 != Motivo.Nenhum;
        boneco.Texto.Text = problema ? $"! {estado.Item3.Texto()}" : Atividade(musgo);
        boneco.Texto.Modulate = problema ? CorDoProblema : CorDaAtividade;
    }

    private string Atividade(Musgo musgo)
    {
        if (musgo.Tarefa is not { } tarefa) return "";
        var nome = (musgo.Item ?? tarefa.Item) is { } item ? _catalogo[item.Tipo].Nome : "";
        return tarefa.Tipo switch
        {
            TipoTarefa.Ir => "indo",
            TipoTarefa.Pegar => $"buscando {nome}",
            TipoTarefa.Largar => $"largando {nome}",
            _ => musgo.Item is null ? $"buscando {nome}" : $"levando {nome}",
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
