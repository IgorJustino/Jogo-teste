using System;
using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>
/// A árvore que tomba e as toras soltas no chão. A regra do jogo já sabe em que célula está cada monte; aqui se decide como ele
/// chega lá. A árvore tomba numa animação simples, para longe do machado, e a certa altura vira toras do mesmo tamanho. Daí em
/// diante a física da Godot cuida delas, e também da tora largada numa emergência. Quem para sai da física e fica só o desenho.
/// </summary>
public partial class TorasSoltas : Node3D
{
    private const float Raio = ModelosArmazem.RaioDaTora, Comprimento = ModelosArmazem.ComprimentoDaTora;
    // Daqui para longe do monte, a tora é puxada de volta: é na célula dele que o Gelmo vem buscá-la.
    private const float Solta = 0.9f, LongeDemais = 2.4f;
    private const float TempoMaximo = 4f;
    // Parada: mais lenta que isto por alguns passos seguidos da física.
    private const float QuaseParada = 0.5f;
    private const int PassosParada = 5;
    // A queda: até que ângulo ou por quanto tempo é a árvore inteira, a velocidade máxima do giro e o sorteio da direção.
    private const float Tombo = 25f * Mathf.Pi / 180f, TempoDaQueda = 5f, GiroMaximo = 1f, Desvio = 40f * Mathf.Pi / 180f;
    // O tronco gira na altura do corte, em cima do toco.
    private const float Corte = 0.3f;
    // Acima disto, as toras novas já nascem arrumadas.
    private const int MaximoDeCorpos = 24;
    private const uint CamadaDoChao = 1, CamadaDasToras = 2;

    private sealed class Tora
    {
        public required MeshInstance3D Desenho { get; init; }
        public RigidBody3D? Corpo { get; set; }
        public Apoio? Chao { get; set; }
        public float Tempo { get; set; }
        public int Quieta { get; set; }
        /// <summary>Velocidade no passo anterior: a da batida, antes de o choque a mudar.</summary>
        public float Rapidez { get; set; }
        // Os dois últimos passos da física: o desenho corre entre eles, para não tremer quando o FPS é outro.
        public Transform3D Antes { get; set; }
        public Transform3D Agora { get; set; }
        public Vector3 Centro => Corpo?.Position ?? Desenho.Position;
    }

    private sealed class Monte
    {
        public List<Tora> Toras { get; } = [];
        public Transform3D? NasCostas { get; set; }
        /// <summary>Toras da árvore que ainda está caindo.</summary>
        public int AEspera { get; set; }
    }

    /// <summary>Um pedaço de terreno com corpo, dividido por quem caiu junto.</summary>
    private sealed class Apoio
    {
        public required StaticBody3D Corpo { get; init; }
        public int Usos { get; set; }
    }

    private sealed class Arvore
    {
        public required Node3D Pivo { get; init; }
        public required Apoio Chao { get; init; }
        public required Item Item { get; init; }
        public required int Toras { get; init; }
        public required string Tipo { get; init; }
        public required float Escala { get; init; }
        public required Vector3 Lado { get; init; }
        public float Angulo { get; set; }
        public float Giro { get; set; }
        public float Tempo { get; set; }
        public Vector3 Eixo => Vector3.Up.Cross(Lado);
    }

    private readonly Dictionary<Item, Monte> _montes = [];
    private readonly List<Arvore> _arvores = [];
    private readonly List<Item> _sumiram = [];
    private Colonia _colonia = null!;
    private int _corpos;
    private readonly Dictionary<int, BoxShape3D> _caixas = [];
    private static readonly CylinderShape3D FormaDaTora = new() { Radius = Raio, Height = Comprimento };
    private static readonly PhysicsMaterial MateriaDaTora = new() { Friction = 0.9f, Bounce = 0.12f }, MateriaDoChao = new() { Friction = 0.9f };
    // O que já estava no chão quando a partida abriu aparece arrumado.
    private bool _abriu;

    /// <summary>Uma tora bateu em algo, com esta velocidade, em blocos por segundo.</summary>
    public event Action<Vector3, float>? Bateu;

    public void Iniciar(Colonia colonia)
    {
        _colonia = colonia;
        colonia.ArvoreDerrubada += Derrubar;
        Aquecer(new Vector3(colonia.Mundo.Largura / 2f, 0.5f, colonia.Mundo.Profundidade / 2f));
    }

    /// <summary>
    /// Faz uma vez, embaixo da terra, tudo o que uma queda usa. A placa de vídeo e a física preparam cada coisa no primeiro uso,
    /// e essa demora travaria a primeira árvore derrubada; na abertura da partida, ninguém a nota.
    /// </summary>
    private void Aquecer(Vector3 lugar)
    {
        Folhas(lugar, Colors.White, 0.1f);
        var tudo = new Node3D { Position = lugar };
        foreach (var tipo in (string[])["base:carvalho", "base:pinheiro", "base:macieira_carregada", "base:toco"])
        {
            var malha = ModelosArvores.Malha(tipo, 0);
            // O toco nasce num lote, que a placa de vídeo desenha de outro jeito.
            var lote = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = malha, InstanceCount = 1 };
            lote.SetInstanceTransform(0, Transform3D.Identity.Scaled(Vector3.One * 0.05f));
            tudo.AddChild(new MultiMeshInstance3D { Multimesh = lote, MaterialOverride = ModelosArvores.Material(malha) });
            tudo.AddChild(new MeshInstance3D { Mesh = malha, MaterialOverride = ModelosArvores.Material(malha), Scale = Vector3.One * 0.05f });
        }
        AddChild(tudo);
        var tora = Parada(new Transform3D(Basis.Identity, lugar));
        Acordar(tora, tora.Desenho.Transform, Vector3.Zero, Vector3.Zero, Chao(lugar, 7));
        GetTree().CreateTimer(0.5).Timeout += () =>
        {
            if (!IsInstanceValid(this)) return;
            Assentar(tora);
            tora.Desenho.QueueFree();
            tudo.QueueFree();
        };
    }

    public override void _ExitTree()
    {
        if (_colonia is not null) _colonia.ArvoreDerrubada -= Derrubar;
    }

    // ---- Montes ----

    /// <summary>Acompanha um monte de toras. Devolve verdadeiro se é daqui que sai o desenho dele. Costas: onde está a carga de quem o leva.</summary>
    public bool Cuidar(Item item, bool noPosto, Transform3D? costas)
    {
        var novo = !_montes.TryGetValue(item, out var monte);
        if (novo) _montes.Add(item, monte = new Monte());
        if (costas is not null || noPosto)
        {
            Esvaziar(monte!);
            monte!.NasCostas = costas;
            return false;
        }

        while (monte!.Toras.Count > item.Quantidade) Tirar(monte, MaisAlta(monte));
        var faltam = item.Quantidade - monte.Toras.Count - monte.AEspera;
        for (var i = 0; i < faltam; i++)
        {
            var onde = monte.Toras.Count;
            if (!_abriu || _corpos >= MaximoDeCorpos) monte.Toras.Add(Parada(Arrumada(item, onde)));
            else if (monte.NasCostas is { } de) Soltar(item, monte, new Transform3D(de.Basis.Orthonormalized(), de.Origin + Vector3.Up * (0.1f + 0.7f * i)), de.Basis.Z.Normalized() * 0.9f + Vector3.Up * 0.8f);
            else Soltar(item, monte, new Transform3D(new Basis(Vector3.Up, item.Id * 1.7f + onde), Meio(item) + Vector3.Up * (0.7f + 0.7f * onde)), Vector3.Zero);
        }
        monte.NasCostas = null;
        return true;
    }

    /// <summary>As toras de um monte, onde estão desenhadas.</summary>
    public IEnumerable<MeshInstance3D> Desenhos(Item item)
    {
        if (!_montes.TryGetValue(item, out var monte)) yield break;
        foreach (var tora in monte.Toras) yield return tora.Desenho;
    }

    /// <summary>Depois de passar por todos os itens do quadro.</summary>
    public void Terminar()
    {
        _abriu = true;
        _sumiram.Clear();
        foreach (var item in _montes.Keys)
            if (item.Quantidade == 0) _sumiram.Add(item);
        foreach (var item in _sumiram)
        {
            Esvaziar(_montes[item]);
            _montes.Remove(item);
        }
    }

    private static Vector3 Meio(Item item) => VisualColonia.ParaGodot(item.Celula.Centro);

    /// <summary>Duas a duas, cada camada cruzada sobre a de baixo, como na pilha dos estrados.</summary>
    private static Transform3D Arrumada(Item item, int indice)
    {
        var camada = indice / 2;
        var giro = new Basis(Vector3.Up, item.Id % 4 * Mathf.Pi / 2f + camada % 2 * Mathf.Pi / 2f);
        return new Transform3D(giro, Meio(item) + giro * new Vector3(0, 0, indice % 2 == 0 ? -Raio - 0.01f : Raio + 0.01f) + Vector3.Up * (Raio + camada * Raio * 1.94f));
    }

    private Tora Parada(Transform3D onde)
    {
        var desenho = new MeshInstance3D { Mesh = ModelosArmazem.Tora, Transform = NoTamanho(onde) };
        AddChild(desenho);
        return new Tora { Desenho = desenho };
    }

    private static Transform3D NoTamanho(Transform3D t) => new(t.Basis.Orthonormalized(), t.Origin);

    private static Tora MaisAlta(Monte monte)
    {
        var alta = monte.Toras[0];
        foreach (var tora in monte.Toras)
            if (tora.Centro.Y >= alta.Centro.Y) alta = tora;
        return alta;
    }

    private void Tirar(Monte monte, Tora tora)
    {
        Assentar(tora);
        tora.Desenho.QueueFree();
        monte.Toras.Remove(tora);
        // Quem estava apoiado nela desce.
        foreach (var outra in monte.Toras)
            if (outra.Corpo is null && outra.Desenho.Position.Y > tora.Desenho.Position.Y + 0.1f) Acordar(outra, outra.Desenho.Transform, Vector3.Zero, Vector3.Zero);
    }

    private void Esvaziar(Monte monte)
    {
        foreach (var tora in monte.Toras)
        {
            Assentar(tora);
            tora.Desenho.QueueFree();
        }
        monte.Toras.Clear();
    }

    private void Soltar(Item item, Monte monte, Transform3D onde, Vector3 velocidade)
    {
        var tora = Parada(onde);
        monte.Toras.Add(tora);
        // Um giro diferente para cada uma, sem sorteio.
        var s = item.Id * 2.39f + monte.Toras.Count * 1.3f;
        Acordar(tora, onde, velocidade, new Vector3(Mathf.Sin(s), 0.6f * Mathf.Cos(s * 1.7f), Mathf.Cos(s)) * 1.6f);
    }

    // ---- Física ----

    private void Acordar(Tora tora, Transform3D onde, Vector3 velocidade, Vector3 giro, Apoio? chao = null)
    {
        chao ??= Chao(onde.Origin, 3);
        chao.Usos++;
        // As que já pararam servem de apoio.
        foreach (var monte in _montes.Values)
            foreach (var outra in monte.Toras)
                if (outra != tora && outra.Corpo is null && outra.Desenho.Position.DistanceSquaredTo(onde.Origin) < 12f) Por(chao.Corpo, FormaDaTora, EmPe(outra.Desenho.Transform.Orthonormalized()));
        var corpo = new RigidBody3D
        {
            Mass = 12f,
            Transform = onde.Orthonormalized(),
            LinearVelocity = velocidade,
            AngularVelocity = giro,
            LinearDamp = 0.25f,
            AngularDamp = 1.2f,
            CollisionLayer = CamadaDasToras,
            CollisionMask = CamadaDoChao | CamadaDasToras,
            ContactMonitor = true,
            MaxContactsReported = 3,
            PhysicsMaterialOverride = MateriaDaTora,
        };
        Por(corpo, FormaDaTora, EmPe(Transform3D.Identity));
        corpo.BodyEntered += _ => Bateu?.Invoke(corpo.Position, tora.Rapidez);
        AddChild(corpo);
        (tora.Corpo, tora.Chao, tora.Tempo, tora.Quieta) = (corpo, chao, 0f, 0);
        tora.Antes = tora.Agora = corpo.Transform;
        _corpos++;
    }

    private static void Por(CollisionObject3D corpo, Shape3D forma, Transform3D onde)
    {
        var dono = corpo.CreateShapeOwner(corpo);
        corpo.ShapeOwnerAddShape(dono, forma);
        corpo.ShapeOwnerSetTransform(dono, onde);
    }

    // O cilindro da Godot fica em pé, e a tora, deitada ao longo de X.
    private static Transform3D EmPe(Transform3D onde) => onde * new Transform3D(new Basis(Vector3.Back, Mathf.Pi / 2f), Vector3.Zero);

    /// <summary>Tira a tora da física e a deixa onde está.</summary>
    private void Assentar(Tora tora)
    {
        if (tora.Corpo is null) return;
        tora.Corpo.QueueFree();
        if (--tora.Chao!.Usos == 0) tora.Chao.Corpo.QueueFree();
        (tora.Corpo, tora.Chao) = (null, null);
        _corpos--;
    }

    /// <summary>O terreno em volta de um ponto, uma caixa por coluna. O mapa inteiro não tem corpo: só existe onde algo cai.</summary>
    private Apoio Chao(Vector3 centro, int raio)
    {
        var mundo = _colonia.Mundo;
        var corpo = new StaticBody3D { CollisionLayer = CamadaDoChao, CollisionMask = 0, PhysicsMaterialOverride = MateriaDoChao };
        var (cx, cy, cz) = (Mathf.FloorToInt(centro.X), Mathf.FloorToInt(centro.Y), Mathf.FloorToInt(centro.Z));
        bool Cheio(int x, int y, int z) => mundo.Obter(x, y, z) != Simulacao.Conteudo.CatalogoBlocos.Ar;
        for (var z = cz - raio; z <= cz + raio; z++)
        for (var x = cx - raio; x <= cx + raio; x++)
        {
            if (x < 0 || z < 0 || x >= mundo.Largura || z >= mundo.Profundidade) continue;
            // Dois trechos bastam: o chão e o que houver logo acima dele.
            var trechos = 0;
            for (var y = Math.Min(cy + 3, mundo.Altura - 1); y >= Math.Max(0, cy - 8) && trechos < 2; y--)
            {
                if (!Cheio(x, y, z)) continue;
                var topo = y;
                while (y > 0 && topo - y < 3 && Cheio(x, y - 1, z)) y--;
                if (!_caixas.TryGetValue(topo - y + 1, out var caixa)) _caixas.Add(topo - y + 1, caixa = new BoxShape3D { Size = new Vector3(1, topo - y + 1, 1) });
                Por(corpo, caixa, new Transform3D(Basis.Identity, new Vector3(x + 0.5f, (topo + y + 1) / 2f, z + 0.5f)));
                trechos++;
            }
        }
        AddChild(corpo);
        return new Apoio { Corpo = corpo };
    }

    public override void _PhysicsProcess(double delta)
    {
        foreach (var (item, monte) in _montes)
            foreach (var tora in monte.Toras)
            {
                if (tora.Corpo is not { } corpo) continue;
                tora.Tempo += (float)delta;
                (tora.Antes, tora.Agora) = (tora.Agora, corpo.Transform);
                var falta = (Meio(item) - corpo.Position) with { Y = 0 };
                var rapidez = tora.Rapidez = corpo.LinearVelocity.Length();
                // Um tronco não fica em pé: quem parou assim leva um empurrão para o lado.
                var emPe = Mathf.Abs(corpo.Basis.X.Y) > 0.8f;
                if (emPe && rapidez < QuaseParada)
                    corpo.ApplyForce(new Vector3(Mathf.Cos(item.Id), 0, Mathf.Sin(item.Id)) * corpo.Mass * 9f, corpo.Basis.X * Mathf.Sign(corpo.Basis.X.Y) * 0.5f);
                if (falta.Length() > Solta) corpo.ApplyCentralForce(falta * corpo.Mass * 7f);
                tora.Quieta = rapidez < QuaseParada && !emPe && corpo.GetContactCount() > 0 ? tora.Quieta + 1 : 0;
                if (tora.Quieta < PassosParada && tora.Tempo < TempoMaximo) continue;
                tora.Desenho.Transform = NoTamanho(corpo.Transform);
                Assentar(tora);
                // Rolou para longe ou ficou presa em algum canto: volta para o monte.
                if (falta.Length() > LongeDemais || Mathf.Abs(tora.Desenho.Position.Y - item.Celula.Y) > 2.5f)
                    CreateTween().TweenProperty(tora.Desenho, "transform", NoTamanho(Arrumada(item, monte.Toras.IndexOf(tora))), 0.35f);
            }
    }

    public override void _Process(double delta)
    {
        var parte = (float)Engine.GetPhysicsInterpolationFraction();
        foreach (var monte in _montes.Values)
            foreach (var tora in monte.Toras)
            {
                if (tora.Corpo is not null) tora.Desenho.Transform = NoTamanho(tora.Antes.InterpolateWith(tora.Agora, parte));
                tora.Desenho.Visible = !Jogo.Corte.Esconde(tora.Desenho.Position.Y - Raio);
            }

        for (var i = _arvores.Count - 1; i >= 0; i--)
        {
            var arvore = _arvores[i];
            arvore.Tempo += (float)delta;
            // Começa quase parada, e quanto mais inclina, mais depressa vai.
            arvore.Giro = Mathf.Min(GiroMaximo, arvore.Giro + (0.12f + 2.6f * Mathf.Sin(arvore.Angulo)) * (float)delta);
            arvore.Angulo += arvore.Giro * (float)delta;
            arvore.Pivo.Basis = new Basis(arvore.Eixo, arvore.Angulo);
            if (arvore.Angulo < Tombo && arvore.Tempo < TempoDaQueda) continue;
            _arvores.RemoveAt(i);
            Quebrar(arvore);
        }
    }

    // ---- Árvore ----

    private void Derrubar(Planta planta, Item item, (int X, int Z) rumo)
    {
        if (!_montes.TryGetValue(item, out var monte)) _montes.Add(item, monte = new Monte());
        var toras = Math.Max(1, item.Quantidade - monte.Toras.Count - monte.AEspera);
        monte.AEspera += toras;
        var lado = rumo == (0, 0) ? new Vector3(Mathf.Cos(planta.Giro), 0, Mathf.Sin(planta.Giro)) : new Vector3(rumo.X, 0, rumo.Z).Normalized();
        lado = lado.Rotated(Vector3.Up, (float)GD.RandRange(-Desvio, Desvio));

        var pe = new Vector3(planta.X, planta.Y, planta.Z);
        var malha = ModelosArvores.Malha(planta.Tipo, 0);
        var pivo = new Node3D { Position = pe + Vector3.Up * Corte };
        pivo.AddChild(new MeshInstance3D
        {
            Mesh = malha,
            MaterialOverride = ModelosArvores.Material(malha),
            Transform = new Transform3D(new Basis(Vector3.Up, planta.Giro).Scaled(Vector3.One * planta.Escala), Vector3.Down * Corte),
        });
        AddChild(pivo);
        // O chão é montado agora, com a árvore ainda quase parada, e não no instante em que as toras surgem.
        var chao = Chao(pe + lado * toras, 4 + toras);
        if (rumo != (0, 0)) Por(chao.Corpo, new CylinderShape3D { Radius = Raio, Height = 0.34f }, new Transform3D(Basis.Identity, pe + Vector3.Up * 0.17f));
        chao.Usos++;
        _arvores.Add(new Arvore { Pivo = pivo, Chao = chao, Item = item, Toras = toras, Tipo = planta.Tipo, Escala = planta.Escala, Lado = lado });
    }

    private void Quebrar(Arvore arvore)
    {
        var onde = arvore.Pivo.Transform;
        var (copa, cor) = ModelosArvores.Medidas(arvore.Tipo);
        var giro = arvore.Eixo * arvore.Giro;
        if (_montes.TryGetValue(arvore.Item, out var monte))
        {
            monte.AEspera -= arvore.Toras;
            // Alguém pode ter levado o tronco antes de a árvore terminar de cair.
            var toras = arvore.Item.Carregador is null ? Math.Min(arvore.Toras, arvore.Item.Quantidade - monte.Toras.Count) : 0;
            var aoLongo = onde.Basis.Y;
            var deitada = new Basis(aoLongo, arvore.Eixo.Cross(aoLongo), arvore.Eixo).Orthonormalized();
            for (var i = 0; i < toras; i++)
            {
                var ao = aoLongo * (Comprimento / 2f + 0.05f + i * (Comprimento + 0.03f));
                var tora = Parada(new Transform3D(deitada, onde.Origin + ao));
                monte.Toras.Add(tora);
                // Cada tora sai com a velocidade que aquele ponto do tronco tinha.
                Acordar(tora, new Transform3D(deitada, onde.Origin + ao), giro.Cross(ao), giro, arvore.Chao);
            }
        }
        if (--arvore.Chao.Usos == 0) arvore.Chao.Corpo.QueueFree();
        var meio = onde * new Vector3(0, copa * arvore.Escala, 0);
        Folhas(meio, cor, arvore.Escala);
        Folhas(meio + onde.Basis.Y * 1.3f, cor, arvore.Escala * 0.7f);
        arvore.Pivo.QueueFree();
    }

    private static readonly BoxMesh Folha = new()
    {
        Size = new Vector3(0.1f, 0.015f, 0.2f),
        Material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1f },
    };

    /// <summary>A copa se desfaz numa nuvem de folhas.</summary>
    private void Folhas(Vector3 lugar, Color cor, float escala)
    {
        var somem = new Curve();
        somem.AddPoint(new Vector2(0, 1));
        somem.AddPoint(new Vector2(0.6f, 0.9f));
        somem.AddPoint(new Vector2(1, 0));
        var tons = new Gradient();
        tons.SetColor(0, cor.Darkened(0.25f));
        tons.SetColor(1, cor.Lightened(0.15f));
        var nuvem = new CpuParticles3D
        {
            Mesh = Folha,
            Position = lugar,
            OneShot = true,
            Explosiveness = 0.97f,
            Amount = 90,
            Lifetime = 1.5,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 1.0f * escala,
            Direction = Vector3.Up,
            Spread = 85f,
            InitialVelocityMin = 0.8f,
            InitialVelocityMax = 3f,
            Gravity = new Vector3(0, -5f, 0),
            DampingMin = 1.5f,
            DampingMax = 3f,
            ScaleAmountMin = 0.7f,
            ScaleAmountMax = 1.5f,
            ScaleAmountCurve = somem,
            ColorInitialRamp = tons,
            ParticleFlagRotateY = true,
            AngleMax = 360f,
            AngularVelocityMin = -300f,
            AngularVelocityMax = 300f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        nuvem.Finished += nuvem.QueueFree;
        AddChild(nuvem);
        nuvem.Emitting = true;
    }
}
