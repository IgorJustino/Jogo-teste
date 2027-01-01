using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>
/// Desenha túneis: um clique na parede põe o molde da entrada, e as bolinhas nas pontas e nas laterais do corredor o esticam de quatro em
/// quatro blocos, reto, descendo ou subindo. O molde já marcado abre de novo com um clique, para crescer. Nada é cavado até confirmar.
/// </summary>
public partial class FerramentaTunel : Node3D
{
    private const float Pega = 30f, PegaDaParede = 26f, Largura = 372f, Altura = 110f;
    private const int QuedaMaxima = 6;

    /// <summary>Por onde se puxa: a ponta de um trecho (Lado 0) ou a lateral dele, na fatia dada.</summary>
    private readonly record struct Alca(int Trecho, int Lado, int Fatia);

    /// <summary>Uma puxada ainda não confirmada, com o desenho de antes dela. Sem Antes, é a entrada.</summary>
    private readonly record struct Puxada(Tunel? Antes, Alca Alca, int Quanto);

    private Colonia _colonia = null!;
    private Mundo _mundo = null!;
    private CameraEstrategia _camera = null!;
    private Action _confirmar = null!, _desistir = null!;

    private int _larguraDoMolde = Tunel.Larguras[0], _passo;
    private Tunel? _tunel, _antigo;
    private Setor? _setor;
    private PlanoDeTunel? _plano;
    private readonly List<Puxada> _puxadas = [];
    private Alca? _sob, _puxando;
    private Vector2 _apertouEm;
    private Vector3 _apoioDaPuxada;
    private float _escala = 1f;
    // Blocos já marcados e ainda não cavados quando o molde abriu: não contam como novos.
    private int _faltavam;
    private bool _refazer;
    private string _outrosVistos = "";
    private double _espera;
    private readonly Dictionary<Tunel, HashSet<Celula>> _celulas = [];

    private readonly MeshInstance3D _volumes = Tracado.Peca(), _linhas = Tracado.Peca(), _outros = Tracado.Peca();
    private readonly MultiMeshInstance3D _alcas = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private readonly MultiMeshInstance3D _escada = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private Panel _painel = null!;
    private readonly Cracha _cracha = new();
    private Label _medidas = null!, _aviso = null!;
    private Control _botoes = null!;

    private static readonly Color Novo = new("f2b50f"), Aceso = new("ffd75a"), Borda = new("c4820f"), Puxador = new("ee9418"), Vermelho = new("e5533d"), Branco = new("ffffff"), Cinza = new("cfd6da"), Rocha = new("9a8f86");

    /// <summary>O túnel que está na mão, novo ou crescendo.</summary>
    public bool TemMolde => _tunel is not null;
    public bool Mudou => _puxadas.Count > 0;
    public PlanoDeTunel? Plano => _plano;
    public Setor? Setor => _setor;
    public int LarguraDoMolde => _larguraDoMolde;

    public void Iniciar(Colonia colonia, CameraEstrategia camera, Catalogos catalogos, Control tela, Action confirmar, Action desistir)
    {
        (_colonia, _mundo, _camera, _confirmar, _desistir) = (colonia, colonia.Mundo, camera, confirmar, desistir);
        (_outros.MaterialOverride, _volumes.MaterialOverride, _linhas.MaterialOverride) = (Tracado.Tinta(1f, 0), Tracado.Tinta(1f, 1), Tracado.Tinta(1f, 3));
        _alcas.MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/alca.gdshader"), RenderPriority = 4 };
        _alcas.Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One * 2f }, InstanceCount = 64 };
        var degrau = Tracado.Tinta(1f, 2);
        (degrau.AlbedoColor, degrau.CullMode) = (new Color(1f, 0.76f, 0.15f, 0.42f), BaseMaterial3D.CullModeEnum.Back);
        _escada.MaterialOverride = degrau;
        _escada.Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = VisualPecas.Modelo(catalogos.Blocos, catalogos.Formas["base:escada"]) };
        foreach (var peca in (Node3D[])[_outros, _volumes, _linhas, _alcas, _escada]) AddChild(peca);
        Visible = false;

        tela.AddChild(_cracha);
        _painel = Estilo.Painel(tela, 0, 0, Largura, Altura);
        _painel.Visible = false;
        Estilo.Figura(_painel, Estilo.Icone("tunel"), 7, 3, 30);
        _medidas = Estilo.Texto(_painel, "", 43, 3, Largura - 50, 30, 16);
        _botoes = _painel.Em(new Control { MouseFilter = Control.MouseFilterEnum.Ignore }, 0, 38, Largura, 66);
        _aviso = Estilo.Texto(tela, "", 0, 0, 560, 24, 15, Estilo.Alerta, HorizontalAlignment.Center);
        _aviso.AddThemeColorOverride("font_outline_color", Colors.Black);
        _aviso.AddThemeConstantOverride("outline_size", 6);
        _aviso.Visible = false;
    }

    /// <summary>Põe a ferramenta na mão, com o molde de 3 ou de 5.</summary>
    public void Empunhar(int largura)
    {
        Fechar();
        (_larguraDoMolde, _passo, Visible, _outrosVistos) = (largura, 0, true, "");
    }

    /// <summary>Larga o desenho; a ferramenta continua na mão.</summary>
    public void Soltar()
    {
        (_tunel, _antigo, _setor, _plano, _sob, _puxando) = (null, null, null, null, null, null);
        _puxadas.Clear();
        _cracha.Ligado = false;
        (_painel.Visible, _aviso.Visible, _refazer) = (false, false, true);
        _outrosVistos = "";
    }

    public void Fechar()
    {
        Soltar();
        Visible = false;
    }

    /// <summary>Traz as alças de um túnel já marcado, para ele crescer.</summary>
    public void Abrir(Setor setor)
    {
        if (setor.Molde is not Tunel tunel) return;
        Soltar();
        (_setor, _antigo, _tunel, _larguraDoMolde, _passo, Visible) = (setor, tunel, tunel, tunel.Largura, 0, true);
        _faltavam = _colonia.PlanejarTunel(tunel, tunel).Blocos;
        Planejar();
    }

    // ---- Mouse e teclas ----

    public void Apertar(Vector2 tela)
    {
        if (_tunel is not null)
        {
            Apontar(tela);
            if (_sob is { } alca)
            {
                (_puxando, _apertouEm) = (alca, tela);
                _apoioDaPuxada = Lugar(_tunel, alca);
                _puxadas.Add(new(_tunel, alca, Tunel.PassoDePuxar));
                Refazer(_puxadas[^1]);
                return;
            }
            // Um clique fora não joga fora o que ainda não foi confirmado.
            if (Mudou) return;
        }
        if (NoMolde(tela) is { } setor)
        {
            _colonia.Ativar(setor);
            Abrir(setor);
        }
        else if (NaParede(tela) is { } entrada)
        {
            Soltar();
            _puxadas.Add(new(null, default, Tunel.ComprimentoInicial));
            _tunel = Tunel.Novo(_larguraDoMolde, entrada.Entrada, entrada.Dx, entrada.Dz, _passo, Tunel.ComprimentoInicial);
            Planejar();
        }
    }

    public void Mover(Vector2 tela)
    {
        if (_puxando is { } alca)
        {
            // Um clique sem arrastar já puxa quatro blocos.
            var antes = _puxadas[^1].Antes!;
            var quanto = Tunel.PassoDePuxar;
            if (tela.DistanceTo(_apertouEm) > 9f && NoEixo(tela, _apoioDaPuxada, Rumo(antes, alca)) is { } longe)
                quanto = Math.Clamp(Mathf.RoundToInt(longe / Tunel.PassoDePuxar), 0, 10) * Tunel.PassoDePuxar;
            if (quanto == _puxadas[^1].Quanto) return;
            _puxadas[^1] = _puxadas[^1] with { Quanto = quanto };
            Refazer(_puxadas[^1]);
        }
        else if (_tunel is not null) Apontar(tela);
        else
        {
            // Antes do clique, o molde acompanha o cursor pela parede.
            var antes = _plano?.Molde.Trechos[0];
            var entrada = NoMolde(tela) is null ? NaParede(tela) : null;
            if (entrada == antes) return;
            _plano = entrada is { } e ? _colonia.PlanejarTunel(new(_larguraDoMolde, [e])) : null;
            _refazer = true;
        }
    }

    public void SoltarBotao()
    {
        if (_puxando is null) return;
        _puxando = null;
        if (_puxadas[^1].Quanto == 0) _puxadas.RemoveAt(_puxadas.Count - 1);
        Planejar();
    }

    /// <summary>Descer, reto ou subir. Vale para a última puxada, se ainda não foi confirmada, e para as próximas.</summary>
    public void Inclinar(int passo)
    {
        _passo = Math.Clamp(passo, -1, 1);
        if (Mudou) Refazer(_puxadas[^1]);
        else if (_tunel is not null) Planejar();
    }

    public void Inclinar() => Inclinar(_passo == 1 ? -1 : _passo + 1);

    private void MudarLargura(int largura)
    {
        if (_antigo is not null || _tunel is null || !SemRamais) return;
        _larguraDoMolde = largura;
        for (var i = 0; i < _puxadas.Count; i++)
            if (_puxadas[i].Antes is { } antes) _puxadas[i] = _puxadas[i] with { Antes = antes with { Largura = largura } };
        _tunel = _tunel with { Largura = largura };
        Planejar();
    }

    private bool SemRamais => _tunel!.Trechos.All(t => (t.Dx, t.Dz) == (_tunel.Trechos[0].Dx, _tunel.Trechos[0].Dz));

    /// <summary>Desfaz a última puxada.</summary>
    public void Voltar()
    {
        if (!Mudou) return;
        var antes = _puxadas[^1].Antes;
        _puxadas.RemoveAt(_puxadas.Count - 1);
        if (antes is null) Soltar();
        else
        {
            _tunel = antes;
            Planejar();
        }
    }

    private void Refazer(Puxada p)
    {
        if (p.Antes is null)
        {
            var t = _tunel!.Trechos[0];
            _tunel = _tunel with { Trechos = [t with { Passo = _passo }] };
        }
        else if (p.Quanto == 0) _tunel = p.Antes;
        else _tunel = p.Alca.Lado == 0 ? p.Antes.Puxar(p.Alca.Trecho, _passo, p.Quanto)
            : p.Antes with { Trechos = [.. p.Antes.Trechos, p.Antes.Ramal(p.Alca.Trecho, p.Alca.Lado, p.Alca.Fatia, _passo, p.Quanto)] };
        Planejar();
    }

    // ---- Onde o cursor está ----

    private (System.Numerics.Vector3 De, System.Numerics.Vector3 Rumo) RaioDe(Vector2 tela)
    {
        Vector3 o = _camera.ProjectRayOrigin(tela), d = _camera.ProjectRayNormal(tela);
        return (new(o.X, o.Y, o.Z), new(d.X, d.Y, d.Z));
    }

    private Impacto? Bater(Vector2 tela)
    {
        var (de, rumo) = RaioDe(tela);
        return Raio.Lancar(_mundo, de, rumo, 500f, Corte.Altura);
    }

    /// <summary>A entrada de um túnel na parede apontada, com o piso na altura do chão da frente. No chão, ele segue para longe da câmera.</summary>
    private Trecho? NaParede(Vector2 tela)
    {
        if (Bater(tela) is not { } b) return null;
        if (b.NormalY != 0)
        {
            if (b.NormalY < 0) return null;
            var frente = -_camera.GlobalBasis.Z;
            var (dx, dz) = Mathf.Abs(frente.X) > Mathf.Abs(frente.Z) ? (Math.Sign(frente.X), 0) : (0, Math.Sign(frente.Z));
            return new(new(b.X, b.Y + 1, b.Z), dx, dz, _passo, Tunel.ComprimentoInicial);
        }
        var piso = b.Y;
        for (var i = 0; i < QuedaMaxima && piso > 1 && _mundo.Obter(b.X + b.NormalX, piso - 1, b.Z + b.NormalZ) == CatalogoBlocos.Ar; i++) piso--;
        // Um penhasco alto: a entrada fica onde se clicou.
        if (_mundo.Obter(b.X + b.NormalX, piso - 1, b.Z + b.NormalZ) == CatalogoBlocos.Ar) piso = b.Y;
        return new(new(b.X, piso, b.Z), -b.NormalX, -b.NormalZ, _passo, Tunel.ComprimentoInicial);
    }

    /// <summary>O setor do túnel em que o cursor toca: um bloco ainda por cavar ou o ar de um corredor já aberto.</summary>
    private Setor? NoMolde(Vector2 tela)
    {
        if (Bater(tela) is not { } b) return null;
        Celula bloco = new(b.X, b.Y, b.Z), ar = new(b.X + b.NormalX, b.Y + b.NormalY, b.Z + b.NormalZ);
        foreach (var setor in _colonia.Setores)
        {
            if (setor == _setor || setor.Molde is not Tunel tunel) continue;
            if (!_celulas.TryGetValue(tunel, out var celulas)) _celulas[tunel] = celulas = [.. tunel.Celulas().Keys];
            if (celulas.Contains(bloco) || celulas.Contains(ar)) return setor;
        }
        return null;
    }

    /// <summary>Quanto se andou no eixo, medido no ponto dele mais perto do raio do cursor.</summary>
    private float? NoEixo(Vector2 tela, Vector3 de, Vector3 rumo)
    {
        Vector3 o = _camera.ProjectRayOrigin(tela), d = _camera.ProjectRayNormal(tela), entre = de - o;
        float a = rumo.Dot(rumo), b = rumo.Dot(d), c = d.Dot(d), e = rumo.Dot(entre), f = d.Dot(entre), base_ = a * c - b * b;
        return base_ < 0.02f ? null : (b * f - c * e) / base_;
    }

    private void Apontar(Vector2 tela)
    {
        var antes = _sob;
        _sob = null;
        var menor = Pega;
        foreach (var alca in Alcas(_tunel!))
            if (NaTela(Lugar(_tunel!, alca)) is { } p && p.DistanceTo(tela) < menor) (_sob, menor) = (alca, p.DistanceTo(tela));
        if (_sob is null)
        {
            // Pela lateral, a bolinha corre junto com o cursor.
            menor = PegaDaParede;
            for (var i = 0; i < _tunel!.Trechos.Count; i++)
                foreach (var lado in (int[])[-1, 1])
                {
                    if (!_tunel.AceitaRamal(i)) continue;
                    var t = _tunel.Trechos[i];
                    Vector3 de = Base(t) + Vector3.Up * 1.5f + ParaOLado(t) * lado * (_tunel.Raio + 0.5f), ate = de + new Vector3(t.Dx, 0, t.Dz) * t.Comprimento;
                    if (NaTela(de) is not { } p || NaTela(ate) is not { } q) continue;
                    var perto = Geometry2D.GetClosestPointToSegment(tela, p, q);
                    if (perto.DistanceTo(tela) >= menor || NoEixo(tela, de, (ate - de).Normalized()) is not { } onde) continue;
                    var alca = new Alca(i, lado, Mathf.FloorToInt(onde));
                    if (!Cabe(_tunel, alca)) continue;
                    (_sob, menor) = (alca, perto.DistanceTo(tela));
                }
        }
        if (antes != _sob) _refazer = true;
    }

    private IEnumerable<Alca> Alcas(Tunel tunel)
    {
        for (var i = 0; i < tunel.Trechos.Count; i++)
        {
            if (tunel.Ponta(i)) yield return new(i, 0, 0);
            if (!tunel.AceitaRamal(i)) continue;
            foreach (var lado in (int[])[-1, 1])
                if (new Alca(i, lado, tunel.Trechos[i].Comprimento / 2) is var alca && Cabe(tunel, alca)) yield return alca;
        }
    }

    private static bool Cabe(Tunel tunel, Alca alca)
    {
        var ramal = tunel.Ramal(alca.Trecho, alca.Lado, alca.Fatia, 0, 1);
        return !tunel.Trechos.Any(t => t.Dx == ramal.Dx && t.Dz == ramal.Dz && (ramal.Dx != 0 ? t.Entrada.X == ramal.Entrada.X && Math.Abs(t.Entrada.Z - ramal.Entrada.Z) < tunel.Largura
            : t.Entrada.Z == ramal.Entrada.Z && Math.Abs(t.Entrada.X - ramal.Entrada.X) < tunel.Largura) && t.Entrada.Y == ramal.Entrada.Y);
    }

    private Vector2? NaTela(Vector3 ponto) => _camera.IsPositionBehind(ponto) ? null : _camera.UnprojectPosition(ponto);

    // ---- Medidas ----

    /// <summary>O meio do piso, na face por onde se entra no trecho.</summary>
    private static Vector3 Base(Trecho t) => new(t.Entrada.X + 0.5f - t.Dx * 0.5f, t.Entrada.Y, t.Entrada.Z + 0.5f - t.Dz * 0.5f);
    private static Vector3 ParaOLado(Trecho t) => new(-t.Dz, 0, t.Dx);
    private static Vector3 Ate(Trecho t, float comprimento) => Base(t) + new Vector3(t.Dx, t.Passo, t.Dz) * comprimento;

    private Vector3 Rumo(Tunel tunel, Alca alca)
    {
        var t = alca.Lado == 0 ? tunel.Trechos[alca.Trecho] : tunel.Ramal(alca.Trecho, alca.Lado, alca.Fatia, _passo, 1);
        return new(t.Dx, _passo, t.Dz);
    }

    private static Vector3 Lugar(Tunel tunel, Alca alca)
    {
        var t = tunel.Trechos[alca.Trecho];
        return (alca.Lado == 0 ? Ate(t, t.Comprimento) : Base(tunel.Ramal(alca.Trecho, alca.Lado, alca.Fatia, 0, 1))) + Vector3.Up * 1.5f;
    }

    private void Planejar()
    {
        if (_tunel is null) return;
        _plano = _colonia.PlanejarTunel(_tunel, _antigo);
        _refazer = true;
        Medir();
        _aviso.Text = _plano.Motivo switch
        {
            Motivo.Nenhum when _plano.Pilares.Count > 0 => "Colunas de rocha ficam no cruzamento para o teto não cair",
            Motivo.Nenhum when _antigo is null && _plano.Blocos == 0 => "Ainda não entrou na terra: puxe até um morro ou escolha Descer",
            Motivo.Nenhum => "",
            Motivo.DestinoInvalido => "Passa do limite do mapa",
            Motivo.DestinoOcupado => "Há uma construção no caminho: desmonte antes ou mude o lugar",
            _ => "O teto cairia aqui: afaste os corredores",
        };
        _aviso.AddThemeColorOverride("font_color", _plano.Motivo == Motivo.Nenhum ? Colors.White : Estilo.Alerta);
        MontarBotoes();
    }

    private int Novos => _plano!.Blocos - (_antigo is null ? 0 : _faltavam);

    private void Medir()
    {
        var nome = _setor?.Nome ?? $"Túnel de {_tunel!.Largura}";
        var novos = Novos;
        _medidas.Text = $"{nome}: {_tunel!.Comprimento} de fundo, " + (_antigo is null ? $"{novos} blocos" : Mudou ? $"mais {novos} blocos" : _faltavam > 0 ? $"{_faltavam} por cavar" : "tudo cavado");
    }

    private void MontarBotoes()
    {
        Estilo.Esvaziar(_botoes);
        var x = 8f;
        if (_antigo is null && SemRamais)
            foreach (var largura in Tunel.Larguras) x = Pecas.Botao(_botoes, largura.ToString(), null, x, 2, () => MudarLargura(largura), $"Molde de {largura} blocos de largura", largura == _larguraDoMolde, 32) + 4;
        x = Largura - 8 - 3 * 78 - 8;
        foreach (var (passo, nome) in ((int, string)[])[(-1, "Descer"), (0, "Reto"), (1, "Subir")])
            x = Pecas.Botao(_botoes, nome, null, x, 2, () => Inclinar(passo), passo == 0 ? "Corredor plano (T alterna)" : "Rampa com escada de terra (T alterna)", passo == _passo, 78) + 4;
        x = 8;
        if (Mudou) x = Pecas.Botao(_botoes, "Cavar", "ok", x, 36, () => _confirmar(), "Marca o túnel para os Gelmos (Enter)", _plano is { Motivo: Motivo.Nenhum, Blocos: > 0 }) + 6;
        else Estilo.Texto(_botoes, "Puxe uma bolinha para aumentar", 10, 36, 300, 28, 15, Estilo.Fraca);
        if (Mudou) Pecas.Botao(_botoes, "Voltar um", null, x, 36, Voltar, "Desfaz a última puxada (F)");
        Pecas.Botao(_botoes, "", "x", Largura - 40, 36, () => _desistir(), "Fechar sem marcar (Esc). O que já foi marcado fica", largura: 32);
    }

    // ---- Desenho ----

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (_setor is not null && !_colonia.Setores.Contains(_setor)) Soltar();
        if ((_espera -= Relogio.Real) <= 0)
        {
            _espera = 0.3;
            DesenharOutros();
            // Os Gelmos continuam cavando com o molde aberto. Os botões ficam como estão, para não perder um clique.
            if (_antigo is not null && _puxando is null && _colonia.PlanejarTunel(_antigo, _antigo).Blocos is var faltam && faltam != _faltavam)
            {
                (_faltavam, _plano, _refazer) = (faltam, _colonia.PlanejarTunel(_tunel!, _antigo), true);
                Medir();
            }
        }
        var centro = _plano is null ? Vector3.Zero : Ate(_plano.Molde.Trechos[^1], _plano.Molde.Trechos[^1].Comprimento);
        var escala = _plano is null ? _escala : Mathf.Clamp(_camera.GlobalPosition.DistanceTo(centro) / 26f, 0.45f, 5f);
        if (Mathf.Abs(escala - _escala) > _escala * 0.04f) (_escala, _refazer) = (escala, true);
        if (_refazer) Desenhar();
        if (_tunel is null) return;

        var (alto, meio, algum) = (float.MaxValue, 0f, 0);
        foreach (var t in _tunel.Trechos)
            foreach (var ponto in (Vector3[])[Base(t), Ate(t, t.Comprimento)])
                if (NaTela(ponto + Vector3.Up * Tunel.Altura) is { } p) (alto, meio, algum) = (Mathf.Min(alto, p.Y), meio + p.X, algum + 1);
        _painel.Visible = algum > 0 && _puxando is null;
        var ultimo = _tunel.Trechos[^1];
        _cracha.Mostrar(Ate(ultimo, ultimo.Comprimento / 2f) + Vector3.Up * Tunel.Altura, "cavar",
            _setor is null ? 0 : _colonia.Gelmos.Count(g => g.Tarefa is { Tipo: TipoTarefa.Cavar } t && t.Setor == _setor), _colonia.Gelmos.Count, Novo);
        _aviso.Visible = algum > 0 && _aviso.Text != "";
        if (algum == 0) return;
        _painel.Position = new Vector2(Mathf.Clamp(meio / algum - Largura / 2f, 8, 1912 - Largura), Mathf.Clamp(alto - Altura - 100, 130, 820)).Round();
        _aviso.Position = _painel.Position + new Vector2((Largura - _aviso.Size.X) / 2f, -28);
    }

    /// <summary>Os outros túneis marcados aparecem fraquinhos, para clicar e continuar.</summary>
    private void DesenharOutros()
    {
        var outros = _colonia.Setores.Where(s => s != _setor && s.Molde is Tunel).ToList();
        var chave = string.Join(" ", outros.Select(s => $"{s.Id}:{((Tunel)s.Molde!).Comprimento}")) + "/" + _setor?.Id;
        if (chave == _outrosVistos) return;
        _outrosVistos = chave;
        _celulas.Clear();
        _outros.Visible = outros.Count > 0;
        if (outros.Count == 0) return;
        var malha = new Tracado();
        foreach (var setor in outros)
            foreach (var t in ((Tunel)setor.Molde!).Trechos) Caixa(malha, malha, (Tunel)setor.Molde, t, 0, t.Comprimento, Borda, 0.04f, 0.4f, 0.06f);
        _outros.Mesh = malha.Fechar();
    }

    private void Desenhar()
    {
        _refazer = false;
        var ha = _plano is not null;
        (_volumes.Visible, _linhas.Visible, _alcas.Visible, _escada.Visible) = (ha, ha, ha && _tunel is not null, ha);
        if (_plano is null) return;
        var tunel = _plano.Molde;
        var ruim = _plano.Motivo != Motivo.Nenhum;
        // O que entra mesmo na terra é mais cheio que o que passa pelo ar.
        var naTerra = new HashSet<(int, int)>();
        var celulas = tunel.Celulas();
        foreach (var c in _plano.Cavar.Concat(_plano.Escada.Select(e => e.Lugar))) if (celulas.TryGetValue(c, out var fatia)) naTerra.Add((fatia.Trecho, fatia.Fatia));
        Tracado volumes = new(), linhas = new();
        for (var i = 0; i < tunel.Trechos.Count; i++)
        {
            var t = tunel.Trechos[i];
            var velho = _antigo is not null && i < _antigo.Trechos.Count ? _antigo.Trechos[i].Comprimento : 0;
            if (velho > 0) Caixa(volumes, linhas, tunel, t, 0, velho, Borda, 0.06f, 0.9f, 0.04f * _escala);
            for (int de = velho, ate; de < t.Comprimento; de = ate)
            {
                var dentro = naTerra.Contains((i, de));
                for (ate = de + 1; ate < t.Comprimento && naTerra.Contains((i, ate)) == dentro; ate++) { }
                Caixa(volumes, linhas, tunel, t, de, ate, ruim ? Vermelho : Novo, dentro || ruim ? 0.16f : 0.07f, 0.95f, 0.045f * _escala);
            }
        }
        // A boca e o fundo de cada ponta ganham a beira larga e escura.
        var beira = ruim ? Vermelho : Borda;
        Moldura(linhas, Quina(tunel, tunel.Trechos[0], 0), 0.2f * _escala, beira);
        for (var i = 0; i < tunel.Trechos.Count; i++)
            if (tunel.Ponta(i)) Moldura(linhas, Quina(tunel, tunel.Trechos[i], tunel.Trechos[i].Comprimento), 0.2f * _escala, beira);
        foreach (var coluna in _plano.Pilares.GroupBy(p => (p.X, p.Z)))
        {
            float baixo = coluna.Min(p => p.Y), alto = coluna.Max(p => p.Y) + 1;
            linhas.Barra(new(coluna.Key.X + 0.5f, baixo, coluna.Key.Z + 0.5f), new(coluna.Key.X + 0.5f, alto, coluna.Key.Z + 0.5f), 0.8f, Rocha with { A = 0.85f });
        }
        (_volumes.Mesh, _linhas.Mesh) = (volumes.Fechar(), linhas.Fechar());

        _escada.Multimesh.InstanceCount = _plano.Escada.Count;
        for (var i = 0; i < _plano.Escada.Count; i++) _escada.Multimesh.SetInstanceTransform(i, VisualPecas.Lugar(_colonia.NovoDegrau(_plano.Escada[i].Lugar, _plano.Escada[i].Rot)));
        if (_tunel is null) return;

        var alcas = _alcas.Multimesh;
        var mostradas = Alcas(_tunel).ToList();
        if (_sob is { } apontada && !mostradas.Contains(apontada) && _puxando is null) mostradas.Add(apontada);
        if (alcas.InstanceCount < mostradas.Count) alcas.InstanceCount = mostradas.Count * 2;
        for (var i = 0; i < mostradas.Count; i++)
        {
            var (alca, acesa) = (mostradas[i], mostradas[i] == _sob);
            // As da lateral são menores, para as pontas chamarem primeiro.
            var tamanho = (alca.Lado == 0 ? 0.55f : 0.34f) * (acesa ? 1.2f : 1f) * _escala;
            var rumo = Rumo(_tunel, alca).Normalized();
            alcas.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * tamanho), Lugar(_tunel, alca)));
            alcas.SetInstanceColor(i, (acesa ? Aceso : Puxador).SrgbToLinear());
            alcas.SetInstanceCustomData(i, new Color(rumo.X, rumo.Y, rumo.Z));
        }
        alcas.VisibleInstanceCount = mostradas.Count;
    }

    private static void Moldura(Tracado linhas, Vector3[] quinas, float grossura, Color cor)
    {
        for (var i = 0; i < 4; i++) linhas.Barra(quinas[i], quinas[(i + 1) % 4], grossura, cor);
    }

    /// <summary>As quatro quinas do corredor nesta distância da entrada: piso, piso, teto, teto.</summary>
    internal static Vector3[] Quina(Tunel tunel, Trecho t, float comprimento)
    {
        var (meio, lado) = (Ate(t, comprimento) + Vector3.Up * 0.03f, ParaOLado(t) * (tunel.Raio + 0.5f));
        return [meio - lado, meio + lado, meio + lado + Vector3.Up * Tunel.Altura, meio - lado + Vector3.Up * Tunel.Altura];
    }

    private static void Caixa(Tracado volume, Tracado linhas, Tunel tunel, Trecho t, float de, float ate, Color cor, float cheio, float traco, float grossura)
    {
        var (a, b) = (Quina(tunel, t, de), Quina(tunel, t, ate));
        for (var i = 0; i < 4; i++)
        {
            volume.Quadro(a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i], cor with { A = i == 2 ? cheio * 1.4f : cheio });
            linhas.Barra(b[i], b[(i + 1) % 4], grossura, cor with { A = traco * 0.7f });
            // O piso tem o contorno amarelo e firme; as arestas de cima são claras e finas.
            linhas.Barra(a[i], b[i], i < 2 ? grossura * 1.5f : grossura * 0.7f, i < 2 ? cor with { A = traco } : Colors.White with { A = traco * 0.35f });
        }
    }
}
