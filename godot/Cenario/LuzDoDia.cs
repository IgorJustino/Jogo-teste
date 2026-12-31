using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>Conserva o dia da cena e mistura a luz até a noite. O recurso original fica intacto.</summary>
public sealed class LuzDoDia
{
    private const string Preferencias = "user://preferencias.cfg";
    private readonly DirectionalLight3D _sol;
    private readonly VisualTerreno _terreno;
    private readonly Godot.Environment _ambiente;
    private readonly Color _corDoSol, _luzAmbiente, _corNevoa;
    private readonly float _energiaDoSol, _parteDoCeu;
    private readonly Vector3 _rotacaoDoSol;
    private const float EntreAjustes = 0.2f;
    private const float HaloDaNoite = 0.6f;

    private float _escuridao, _laranja;
    private float _escuridaoAplicada, _laranjaAplicada, _espera;
    private readonly ProceduralSkyMaterial? _ceu;
    private readonly Color _topo, _horizonte, _chao, _horizonteDoChao;

    public LuzDoDia(DirectionalLight3D sol, WorldEnvironment mundo, VisualTerreno terreno)
    {
        // Cada faixa desenha de novo tudo o que faz sombra: com quatro, elas eram três quartos do que a placa de vídeo recebia.
        // Duas bastam, a primeira curta para a sombra de perto continuar nítida; o alcance segue a altura da câmera.
        sol.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits;
        sol.DirectionalShadowSplit1 = 0.22f;
        (_sol, _terreno) = (sol, terreno);
        var gravadas = new ConfigFile();
        if (gravadas.Load(Preferencias) == Error.Ok) sol.ShadowEnabled = (bool)gravadas.GetValue("imagem", "sombras", true);
        _rotacaoDoSol = sol.Rotation;
        _ambiente = (Godot.Environment)mundo.Environment.Duplicate(true);
        mundo.Environment = _ambiente;
        // Halo em volta do que emite mais luz do que a tela mostra, como o cristal nas juntas. Só à noite:
        // de dia, o céu e a neve também passariam do limiar.
        _ambiente.GlowHdrThreshold = 1f;
        _ambiente.GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive;
        _ambiente.GlowStrength = 1.5f;
        _ambiente.GlowHdrScale = 1f;
        float[] niveis = [0.3f, 0.8f, 0.8f, 0.5f, 0.2f, 0f, 0f];
        for (var i = 0; i < niveis.Length; i++) _ambiente.SetGlowLevel(i, niveis[i]);
        _ambiente.TonemapMode = Godot.Environment.ToneMapper.Filmic;
        // Com o ponto branco padrão, 1, o dia fica lavado e a noite, clara demais.
        _ambiente.TonemapWhite = 8f;
        (_corDoSol, _energiaDoSol) = (sol.LightColor, sol.LightEnergy);
        (_luzAmbiente, _corNevoa) = (_ambiente.AmbientLightColor.SrgbToLinear() * _ambiente.AmbientLightEnergy, _ambiente.FogLightColor);
        _parteDoCeu = _ambiente.AmbientLightSkyContribution;
        _ceu = _ambiente.Sky?.SkyMaterial as ProceduralSkyMaterial;
        if (_ceu is not null)
            (_topo, _horizonte, _chao, _horizonteDoChao) = (_ceu.SkyTopColor, _ceu.SkyHorizonColor, _ceu.GroundBottomColor, _ceu.GroundHorizonColor);
        // Só um grau no ciclo inteiro, mantendo o sol longe do horizonte e as sombras curtas.
    }

    /// <summary>Todas as sombras vêm do sol: sem elas, a placa de vídeo desenha a cena uma vez só.</summary>
    public bool Sombras => _sol.ShadowEnabled;

    /// <summary>Liga ou desliga as sombras e guarda a escolha para as próximas partidas.</summary>
    public void TrocarSombras()
    {
        _sol.ShadowEnabled = !_sol.ShadowEnabled;
        var gravadas = new ConfigFile();
        gravadas.Load(Preferencias);
        gravadas.SetValue("imagem", "sombras", _sol.ShadowEnabled);
        gravadas.Save(Preferencias);
    }

    public void Atualizar(Calendario calendario, float delta)
    {
        // De perto, sombra só até onde a vista alcança; com a câmera no alto, ela precisa chegar ao chão.
        if (_sol.GetViewport()?.GetCamera3D() is { } camera) _sol.DirectionalShadowMaxDistance = Mathf.Clamp(95f + 1.5f * (camera.GlobalPosition.Y - 10f), 120f, 300f);
        var fracao = (float)calendario.FracaoDaFase;
        var noite = calendario.Fase switch
        {
            FaseDoDia.Entardecer => Mathf.SmoothStep(0f, 1f, fracao),
            FaseDoDia.Noite => 1f,
            _ => 1f - Mathf.SmoothStep(0f, 0.04f, fracao),
        };
        // No primeiro dia a cena já nasce com a iluminação conhecida.
        if (calendario.Dia == 1 && calendario.Fase == FaseDoDia.Dia) noite = 0f;
        var laranja = calendario.Fase == FaseDoDia.Entardecer ? Mathf.Sin(fracao * Mathf.Pi) : 0f;
        var mistura = 1f - Mathf.Exp(-delta * 2f);
        _escuridao = Mathf.Lerp(_escuridao, noite, mistura);
        _laranja = Mathf.Lerp(_laranja, laranja, mistura);

        // Mudar o céu faz a Godot refazer a luz que vem dele: só quando algo mudou, e poucas vezes por segundo.
        _espera -= delta;
        if (_espera > 0f || (Mathf.Abs(_escuridao - _escuridaoAplicada) < 0.002f && Mathf.Abs(_laranja - _laranjaAplicada) < 0.002f)) return;
        (_espera, _escuridaoAplicada, _laranjaAplicada) = (EntreAjustes, _escuridao, _laranja);
        _terreno.Escuridao = _escuridao;
        _ambiente.GlowIntensity = HaloDaNoite * _escuridao * _escuridao;
        _ambiente.GlowEnabled = _escuridao > 0.05f;
        _sol.LightColor = _corDoSol.Lerp(new Color("ff984e"), _laranja).Lerp(new Color("809bdb"), _escuridao);
        _sol.LightEnergy = Mathf.Lerp(_energiaDoSol, 0.38f, _escuridao);
        _sol.Rotation = _rotacaoDoSol + new Vector3(Mathf.DegToRad(_escuridao), 0f, 0f);
        // Cor e força misturadas juntas: a do dia é escura e forte, a da noite, clara e fraca, e em separado o entardecer clarearia.
        var luz = _luzAmbiente.Lerp(new Color("839ac6").SrgbToLinear() * 0.65f, _escuridao);
        _ambiente.AmbientLightColor = new Color(luz, 1f).LinearToSrgb();
        _ambiente.AmbientLightEnergy = 1f;
        // De noite a luz ambiente é só a cor acima: a do céu escuro apagaria tudo.
        _ambiente.AmbientLightSkyContribution = Mathf.Lerp(_parteDoCeu, 0f, _escuridao);
        _ambiente.FogLightColor = _corNevoa.Lerp(new Color("ffb77e"), _laranja).Lerp(new Color("344565"), _escuridao);
        if (_ceu is null) return;
        _ceu.SkyTopColor = _topo.Lerp(new Color("111e38"), _escuridao);
        _ceu.SkyHorizonColor = _horizonte.Lerp(new Color("ff985e"), _laranja).Lerp(new Color("354865"), _escuridao);
        _ceu.GroundBottomColor = _chao.Lerp(new Color("1a2740"), _escuridao);
        _ceu.GroundHorizonColor = _horizonteDoChao.Lerp(new Color("354865"), _escuridao);
    }
}
