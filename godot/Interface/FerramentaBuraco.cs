using System;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>
/// Escolhe onde abrir um buraco: arraste para marcar a área, puxe as bordas grossas para mudar o tamanho e a bolinha do meio para a
/// profundidade. A escada de terra aparece na borda, e um botão a muda de lugar. Nada é cavado até confirmar.
/// </summary>
public partial class FerramentaBuraco : Node3D
{
    private const int LadoMaximo = 40, FundoMaximo = 32, LadoDoClique = 5, FundoInicial = 4;
    private const float Pega = 20f, PegaDaBolinha = 26f, LarguraDoPainel = 330f, AlturaDoPainel = 76f;

    private enum Puxando { Nada, Desenho, Borda, Fundo, Tudo }

    private Colonia _colonia = null!;
    private Mundo _mundo = null!;
    private CameraEstrategia _camera = null!;
    private Catalogos _catalogos = null!;
    private Action _confirmar = null!, _desistir = null!;

    private Celula _a, _b;
    private int _chao, _fundura = FundoInicial, _lado;
    private PlanoDeBuraco? _plano;
    private Puxando _puxando;
    // A borda sob o cursor, ou a que está sendo puxada: -1 é o lado menor do eixo; 1, o maior. Duas ao mesmo tempo são uma quina.
    private Vector2I _borda;
    private bool _naBolinha;
    private Celula _de, _aAntes, _bAntes;
    private float _yDoCursor;
    // Até o cursor andar isto, é um clique, não um arrasto: nada muda de lugar.
    private const float Folga = 8f;
    private Vector2 _apertouEm;
    private bool _arrastou;
    private int _funduraAntes;
    private float _escala;
    private bool _refazer;
    // O buraco que já existe e está crescendo. Null num buraco novo.
    private Setor? _setor;
    private Buraco? _antigo;
    // O que já estava marcado e ainda não foi cavado: não conta como novo.
    private int _faltavam;

    private readonly MeshInstance3D _paredes = Tracado.Peca(), _moldura = Tracado.Peca(), _alca = Tracado.Peca();
    private readonly MultiMeshInstance3D _escada = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private readonly MultiMeshInstance3D _puxadores = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private readonly Cracha _cracha = new();
    private Panel _painel = null!;
    private Label _medidas = null!, _aviso = null!;
    private Control _botoes = null!;

    private static readonly Color Ambar = new("f2b50f"), Aceso = new("ffd75a"), Borda = new("c4820f"), Puxador = new("ee9418"), Vermelho = new("e5533d");

    public bool TemArea => _plano is not null && _puxando != Puxando.Desenho;
    public PlanoDeBuraco? Plano => _plano;
    public Setor? Setor => _setor;

    public void Iniciar(Colonia colonia, CameraEstrategia camera, Catalogos catalogos, Control tela, Action confirmar, Action desistir)
    {
        (_colonia, _mundo, _camera, _catalogos, _confirmar, _desistir) = (colonia, colonia.Mundo, camera, catalogos, confirmar, desistir);
        (_paredes.MaterialOverride, _moldura.MaterialOverride, _alca.MaterialOverride) = (Tracado.Tinta(1f, 1), Tracado.Tinta(1f, 3), Tracado.Tinta(1f, 4));
        var degrau = Tracado.Tinta(1f, 2);
        (degrau.AlbedoColor, degrau.CullMode) = (new Color(1f, 0.76f, 0.15f, 0.42f), BaseMaterial3D.CullModeEnum.Back);
        _escada.MaterialOverride = degrau;
        _escada.Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = VisualPecas.Modelo(catalogos.Blocos, catalogos.Formas["base:escada"]) };
        _puxadores.MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/alca.gdshader"), RenderPriority = 5 };
        _puxadores.Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One * 2f }, InstanceCount = 4 };
        foreach (var peca in (Node3D[])[_paredes, _moldura, _alca, _escada, _puxadores]) AddChild(peca);
        tela.AddChild(_cracha);
        Visible = false;

        _painel = Estilo.Painel(tela, 0, 0, LarguraDoPainel, AlturaDoPainel);
        _painel.Visible = false;
        Estilo.Figura(_painel, Estilo.Icone("buraco"), 7, 3, 30);
        _medidas = Estilo.Texto(_painel, "", 43, 3, LarguraDoPainel - 50, 30, 16);
        _botoes = _painel.Em(new Control { MouseFilter = Control.MouseFilterEnum.Ignore }, 0, 38, LarguraDoPainel, 32);
        var x = Pecas.Botao(_botoes, "Mudar escada", null, 8, 2, MudarEscada, "Leva a escada para o próximo lado em que ela cabe (T)") + 6;
        x = Pecas.Botao(_botoes, "−", null, x, 2, () => Aprofundar(-1), "Menos fundo (F)", largura: 30) + 4;
        x = Pecas.Botao(_botoes, "+", null, x, 2, () => Aprofundar(1), "Mais fundo (R)", largura: 30) + 6;
        Pecas.Botao(_botoes, "Cavar", "ok", x, 2, () => _confirmar(), "Marca o buraco para os Gelmos (Enter)", true);
        Pecas.Botao(_botoes, "", "x", LarguraDoPainel - 40, 2, () => _desistir(), "Desistir desta área (Esc)", largura: 32);
        _aviso = Estilo.Texto(tela, "", 0, 0, 460, 24, 15, Estilo.Alerta, HorizontalAlignment.Center);
        _aviso.AddThemeColorOverride("font_outline_color", Colors.Black);
        _aviso.AddThemeConstantOverride("outline_size", 6);
        _aviso.Visible = false;
    }

    public void Fechar()
    {
        (_plano, _puxando, _borda, _naBolinha, Visible, _painel.Visible, _aviso.Visible) = (null, Puxando.Nada, Vector2I.Zero, false, false, false, false);
        (_setor, _antigo) = (null, null);
        _cracha.Ligado = false;
    }

    /// <summary>Traz de volta a moldura de um buraco já marcado, para puxar as bordas ou ir mais fundo.</summary>
    public void Abrir(Setor setor)
    {
        if (setor.Molde is not Buraco buraco) return;
        Fechar();
        (_setor, _antigo, _a, _b, _chao) = (setor, buraco, buraco.Menor with { Y = buraco.Maior.Y }, buraco.Maior, buraco.Maior.Y);
        (_fundura, _lado) = (Math.Max(1, _chao - buraco.Menor.Y), Math.Max(0, buraco.Lado));
        _plano = _colonia.PlanejarBuraco(_a, _b, _chao - _fundura, _lado, _antigo);
        _faltavam = _plano.Blocos;
        Planejar();
    }

    // ---- Mouse e teclas ----

    public void Apertar(Vector2 tela)
    {
        (_apertouEm, _arrastou) = (tela, false);
        if (_plano is null)
        {
            if (NoChao(tela) is not { } c) return;
            if (_colonia.Setores.FirstOrDefault(s => s.Molde is Buraco b && b.Contem(c.X, c.Z)) is { } aberto)
            {
                _colonia.Ativar(aberto);
                Abrir(aberto);
                return;
            }
            (_a, _b, _chao, _puxando) = (c, c, c.Y, Puxando.Desenho);
            _fundura = Mathf.Min(_fundura, Mathf.Max(1, _chao - 1));
            Planejar();
            return;
        }
        Apontar(tela);
        if (_naBolinha) (_puxando, _yDoCursor, _funduraAntes) = (Puxando.Fundo, tela.Y, _fundura);
        else if (_borda != Vector2I.Zero) _puxando = Puxando.Borda;
        else if (NoPlano(tela) is { } p && Dentro(p))
        {
            // Um buraco já marcado só cresce, não anda.
            if (_antigo is null) (_puxando, _de, _aAntes, _bAntes) = (Puxando.Tudo, Bloco(p), _a, _b);
        }
        else if (_antigo is not null && _plano.Blocos <= _faltavam)
        {
            // Um clique fora não joga fora o que ainda não foi confirmado; um molde só aberto, sem mudança, dá lugar a outro.
            Fechar();
            Apertar(tela);
        }
    }

    public void Mover(Vector2 tela)
    {
        if (_puxando != Puxando.Nada && !(_arrastou |= tela.DistanceTo(_apertouEm) > Folga)) return;
        switch (_puxando)
        {
            case Puxando.Nada:
                Apontar(tela);
                break;
            case Puxando.Desenho when NoPlano(tela) is { } p:
                _b = Limitar(Bloco(p), _a);
                Planejar();
                break;
            case Puxando.Borda when NoPlano(tela) is { } p:
                var (menorX, menorZ) = (_antigo?.Menor.X ?? _b.X, _antigo?.Menor.Z ?? _b.Z);
                var (maiorX, maiorZ) = (_antigo?.Maior.X ?? _a.X, _antigo?.Maior.Z ?? _a.Z);
                // A borda para na linha entre blocos mais perto do cursor.
                if (_borda.X < 0) _a = _a with { X = Math.Clamp(Mathf.RoundToInt(p.X), Math.Min(menorX, Math.Max(1, _b.X - LadoMaximo + 1)), menorX) };
                if (_borda.X > 0) _b = _b with { X = Math.Clamp(Mathf.RoundToInt(p.X) - 1, maiorX, Math.Max(maiorX, Math.Min(_mundo.Largura - 2, _a.X + LadoMaximo - 1))) };
                if (_borda.Y < 0) _a = _a with { Z = Math.Clamp(Mathf.RoundToInt(p.Z), Math.Min(menorZ, Math.Max(1, _b.Z - LadoMaximo + 1)), menorZ) };
                if (_borda.Y > 0) _b = _b with { Z = Math.Clamp(Mathf.RoundToInt(p.Z) - 1, maiorZ, Math.Max(maiorZ, Math.Min(_mundo.Profundidade - 2, _a.Z + LadoMaximo - 1))) };
                Planejar();
                break;
            case Puxando.Fundo:
                var (centro, bloco) = (Meio, 14f);
                if (!_camera.IsPositionBehind(centro)) bloco = Mathf.Max(14f, _camera.UnprojectPosition(centro).DistanceTo(_camera.UnprojectPosition(centro + Vector3.Down)));
                PorFundura(_funduraAntes + Mathf.RoundToInt((tela.Y - _yDoCursor) / bloco));
                break;
            case Puxando.Tudo when NoPlano(tela) is { } p:
                var agora = Bloco(p);
                int dx = Math.Clamp(agora.X - _de.X, 1 - _aAntes.X, _mundo.Largura - 2 - _bAntes.X), dz = Math.Clamp(agora.Z - _de.Z, 1 - _aAntes.Z, _mundo.Profundidade - 2 - _bAntes.Z);
                (_a, _b) = (_aAntes with { X = _aAntes.X + dx, Z = _aAntes.Z + dz }, _bAntes with { X = _bAntes.X + dx, Z = _bAntes.Z + dz });
                Planejar();
                break;
        }
    }

    public void Soltar(Vector2 tela)
    {
        if (_puxando == Puxando.Desenho)
        {
            // Só um clique: uma área pronta em volta, para depois puxar.
            if (_a == _b with { Y = _a.Y })
            {
                const int meio = LadoDoClique / 2;
                var c = _a;
                (_a, _b) = (new(Math.Max(1, c.X - meio), c.Y, Math.Max(1, c.Z - meio)), new(Math.Min(_mundo.Largura - 2, c.X + meio), c.Y, Math.Min(_mundo.Profundidade - 2, c.Z + meio)));
            }
            else (_a, _b) = (new(Math.Min(_a.X, _b.X), _a.Y, Math.Min(_a.Z, _b.Z)), new(Math.Max(_a.X, _b.X), _a.Y, Math.Max(_a.Z, _b.Z)));
        }
        _puxando = Puxando.Nada;
        Planejar();
        Apontar(tela);
    }

    public void Aprofundar(int passo) => PorFundura(_fundura + passo);

    private void PorFundura(int fundura)
    {
        var minima = _antigo is null ? 1 : Math.Max(1, _chao - _antigo.Menor.Y);
        fundura = Math.Clamp(fundura, minima, Math.Max(minima, Math.Min(FundoMaximo, _chao - 1)));
        if (fundura == _fundura || _plano is null) return;
        _fundura = fundura;
        Planejar();
    }

    public void MudarEscada()
    {
        // A escada de um buraco já marcado continua de onde está.
        if (_plano is null) return;
        if (_antigo is not null)
        {
            _aviso.Text = "Neste buraco a escada continua a mesma, só fica mais comprida";
            return;
        }
        _lado = _colonia.ProximoLado(_plano);
        Planejar();
    }

    /// <summary>A bolinha vem antes das bordas, e as bordas antes do meio, que carrega a área inteira.</summary>
    private void Apontar(Vector2 tela)
    {
        if (_plano is null) return;
        var antes = (_borda, _naBolinha);
        (_borda, _naBolinha) = (Vector2I.Zero, NaTela(Bolinha) is { } b && b.DistanceTo(tela) < PegaDaBolinha);
        if (!_naBolinha)
        {
            var (x0, x1, z0, z1, y) = Caixa();
            if (Perto(new(x0, y, z0), new(x0, y, z1))) _borda.X = -1;
            else if (Perto(new(x1, y, z0), new(x1, y, z1))) _borda.X = 1;
            if (Perto(new(x0, y, z0), new(x1, y, z0))) _borda.Y = -1;
            else if (Perto(new(x0, y, z1), new(x1, y, z1))) _borda.Y = 1;
        }
        if (antes != (_borda, _naBolinha)) _refazer = true;

        bool Perto(Vector3 de, Vector3 ate) => NaTela(de) is { } p && NaTela(ate) is { } q && Geometry2D.GetClosestPointToSegment(tela, p, q).DistanceTo(tela) < Pega;
    }

    private Vector2? NaTela(Vector3 ponto) => _camera.IsPositionBehind(ponto) ? null : _camera.UnprojectPosition(ponto);

    private Celula? NoChao(Vector2 tela)
    {
        Vector3 o = _camera.ProjectRayOrigin(tela), d = _camera.ProjectRayNormal(tela);
        if (Raio.Lancar(_mundo, new(o.X, o.Y, o.Z), new(d.X, d.Y, d.Z), 500f) is not { } bloco) return null;
        var (x, z) = (Math.Clamp(bloco.X, 1, _mundo.Largura - 2), Math.Clamp(bloco.Z, 1, _mundo.Profundidade - 2));
        return new Celula(x, _mundo.AlturaDoChao(x, z), z);
    }

    /// <summary>Onde o cursor cruza a altura do chão em que a área começou.</summary>
    private Vector3? NoPlano(Vector2 tela)
    {
        Vector3 o = _camera.ProjectRayOrigin(tela), d = _camera.ProjectRayNormal(tela);
        var quanto = d.Y > -0.01f ? -1f : (_chao - o.Y) / d.Y;
        return quanto <= 0f ? null : o + d * quanto;
    }

    private static Celula Bloco(Vector3 p) => new(Mathf.FloorToInt(p.X), 0, Mathf.FloorToInt(p.Z));

    private Celula Limitar(Celula c, Celula de) => new(
        Math.Clamp(c.X, Math.Max(1, de.X - LadoMaximo + 1), Math.Min(_mundo.Largura - 2, de.X + LadoMaximo - 1)), de.Y,
        Math.Clamp(c.Z, Math.Max(1, de.Z - LadoMaximo + 1), Math.Min(_mundo.Profundidade - 2, de.Z + LadoMaximo - 1)));

    private bool Dentro(Vector3 p) => p.X >= _a.X && p.X <= _b.X + 1 && p.Z >= _a.Z && p.Z <= _b.Z + 1;

    // ---- Desenho ----

    private Vector3 Meio => new((_a.X + _b.X + 1) / 2f, _chao, (_a.Z + _b.Z + 1) / 2f);
    private Vector3 Bolinha => Meio + Vector3.Down * _fundura;

    private (float X0, float X1, float Z0, float Z1, float Y) Caixa() =>
        (Math.Min(_a.X, _b.X), Math.Max(_a.X, _b.X) + 1, Math.Min(_a.Z, _b.Z), Math.Max(_a.Z, _b.Z) + 1, _chao + 0.04f);

    private void Planejar()
    {
        if (_puxando == Puxando.Desenho || _plano is not null)
            _plano = _colonia.PlanejarBuraco(_a, _b, _chao - _fundura, _lado, _antigo);
        if (_plano is null) return;
        _refazer = true;
        var (largura, profundidade) = (_plano.Maior.X - _plano.Menor.X + 1, _plano.Maior.Z - _plano.Menor.Z + 1);
        _medidas.Text = $"{largura} × {profundidade}, {_fundura} de fundo: " + (_antigo is null ? $"{_plano.Blocos} blocos" : _plano.Blocos <= _faltavam ? "puxe para aumentar" : $"mais {_plano.Blocos - _faltavam} blocos");
        _aviso.Text = _plano.Motivo != Motivo.Nenhum ? "Há uma construção na área: desmonte antes ou mude o lugar"
            : _plano.Lado < 0 ? "Aqui não cabe escada: aumente a área ou deixe mais raso" : "";
        _escada.Multimesh.InstanceCount = _plano.Escada.Count;
        for (var i = 0; i < _plano.Escada.Count; i++)
            _escada.Multimesh.SetInstanceTransform(i, VisualPecas.Lugar(_colonia.NovoDegrau(_plano.Escada[i].Lugar, _plano.Escada[i].Rot)));
        Visible = true;
    }

    public override void _Process(double delta)
    {
        if (_plano is null) return;
        if (_setor is not null && !_colonia.Setores.Contains(_setor))
        {
            Fechar();
            return;
        }
        // As bordas têm sempre a mesma grossura na tela, de perto ou de longe.
        var escala = Mathf.Clamp(_camera.GlobalPosition.DistanceTo(Meio) / 26f, 0.45f, 5f);
        if (Mathf.Abs(escala - _escala) > _escala * 0.04f) (_escala, _refazer) = (escala, true);
        if (_refazer) Refazer();

        var (x0, x1, z0, z1, y) = Caixa();
        var (alto, meio, algum) = (float.MaxValue, 0f, 0);
        foreach (var quina in (Vector3[])[new(x0, y, z0), new(x1, y, z0), new(x0, y, z1), new(x1, y, z1)])
            if (NaTela(quina) is { } p) (alto, meio, algum) = (Mathf.Min(alto, p.Y), meio + p.X, algum + 1);
        _cracha.Mostrar(Meio, "buraco", _setor is null ? 0 : _colonia.Gelmos.Count(g => g.Tarefa is { Tipo: TipoTarefa.Cavar } t && t.Setor == _setor), _colonia.Gelmos.Count, Ambar);
        _painel.Visible = TemArea && algum > 0;
        _aviso.Visible = algum > 0 && _aviso.Text != "";
        if (algum == 0) return;
        _painel.Position = new Vector2(Mathf.Clamp(meio / algum - LarguraDoPainel / 2f, 8, 1912 - LarguraDoPainel), Mathf.Clamp(alto - AlturaDoPainel - 100, 100, 820)).Round();
        _aviso.Position = _painel.Position + new Vector2((LarguraDoPainel - _aviso.Size.X) / 2f, -28);
    }

    private void Refazer()
    {
        _refazer = false;
        var (x0, x1, z0, z1, y) = Caixa();
        var fundo = _chao - _fundura + 0.03f;
        var cor = _plano!.Motivo != Motivo.Nenhum ? Vermelho : Ambar;

        float grossa = 0.2f * _escala, fina = 0.04f * _escala;
        Vector3[] cima = [new(x0, y, z0), new(x1, y, z0), new(x1, y, z1), new(x0, y, z1)];
        Vector3 Baixo(int i) => cima[i % 4] with { Y = fundo };

        // O tampo tingido e as paredes quase invisíveis: o volume se lê pelas arestas.
        var malha = new Tracado();
        malha.Quadro(cima[0], cima[1], cima[2], cima[3], cor with { A = 0.22f });
        for (var i = 0; i < 4; i++) malha.Quadro(cima[i], cima[(i + 1) % 4], Baixo(i + 1), Baixo(i), cor with { A = 0.07f });
        _paredes.Mesh = malha.Fechar();

        malha = new Tracado();
        for (var i = 0; i < 4; i++)
        {
            malha.Barra(cima[i], Baixo(i), fina * 0.6f, Colors.White with { A = 0.3f });
            malha.Barra(Baixo(i), Baixo(i + 1), fina * 1.7f, cor with { A = 0.95f });
        }
        // A beira de cima é larga e chapada; a que está sob o cursor acende.
        Vector2I[] lados = [new(0, -1), new(1, 0), new(0, 1), new(-1, 0)];
        bool Acesa(int i) => lados[i].X != 0 && lados[i].X == _borda.X || lados[i].Y != 0 && lados[i].Y == _borda.Y;
        Vector3[] fora = [cima[0] + new Vector3(-1, 0, -1) * grossa / 2, cima[1] + new Vector3(1, 0, -1) * grossa / 2, cima[2] + new Vector3(1, 0, 1) * grossa / 2, cima[3] + new Vector3(-1, 0, 1) * grossa / 2];
        Vector3[] dentro = [cima[0] + new Vector3(1, 0, 1) * grossa / 2, cima[1] + new Vector3(-1, 0, 1) * grossa / 2, cima[2] + new Vector3(-1, 0, -1) * grossa / 2, cima[3] + new Vector3(1, 0, -1) * grossa / 2];
        for (var i = 0; i < 4; i++)
            malha.Quadro(fora[i], fora[(i + 1) % 4], dentro[(i + 1) % 4], dentro[i], Acesa(i) ? Aceso : _plano.Motivo != Motivo.Nenhum ? cor : Borda with { A = 0.95f });
        _moldura.Mesh = malha.Fechar();

        // Uma bolinha no meio de cada beira; sob o cursor ela cresce, com a seta para fora.
        for (var i = 0; i < 4; i++)
        {
            var rumo = new Vector3(lados[i].X, 0, lados[i].Y);
            var tamanho = (Acesa(i) ? 0.6f : 0.24f) * _escala;
            _puxadores.Multimesh.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * tamanho), (cima[i] + cima[(i + 1) % 4]) / 2f));
            _puxadores.Multimesh.SetInstanceColor(i, (Acesa(i) ? Puxador : Aceso).SrgbToLinear());
            _puxadores.Multimesh.SetInstanceCustomData(i, new Color(rumo.X, rumo.Y, rumo.Z));
        }

        malha = new Tracado();
        // A haste da profundidade, do chão ao fundo, com setas para cima e para baixo na mão.
        var pega = _naBolinha || _puxando == Puxando.Fundo;
        malha.Barra(Meio, Bolinha, 0.05f * _escala, new Color(1f, 1f, 1f, 0.8f));
        malha.Bola(Bolinha, (pega ? 0.44f : 0.32f) * _escala, pega ? Aceso : Colors.White);
        malha.Bola(Bolinha, (pega ? 0.30f : 0.20f) * _escala, cor);
        if (pega)
        {
            var direita = _camera.GlobalBasis.X;
            foreach (var rumo in (Vector3[])[Vector3.Up, Vector3.Down]) malha.Seta(Bolinha + rumo * 0.6f * _escala, rumo, 0.7f * _escala, Aceso, direita);
        }
        _alca.Mesh = malha.Fechar();
    }
}
