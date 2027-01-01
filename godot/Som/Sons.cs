using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Jogo;

/// <summary>
/// Toca os sons do jogo, lidos de "sons" nas pastas dos mods. Escuta o que já acontece na colônia; a simulação não sabe
/// que ele existe. Sons do mundo têm lugar: enfraquecem com a distância até a câmera.
/// </summary>
public partial class Sons : Node3D
{
    private const int Vozes = 24;
    private const int MaximoDeVersoes = 9;
    // Um desabamento de 50 blocos não pode virar 50 sons iguais no mesmo instante.
    private const ulong EntreIguaisMs = 55;
    private const float AlcanceDoAmbiente = 60f;
    private const string Preferencias = "user://preferencias.cfg";
    private static readonly float[] Volumes = [1f, 0.5f, 0.2f, 0f];

    private readonly Dictionary<string, AudioStreamWav[]> _sons = [];
    private readonly Dictionary<string, ulong> _ultimos = [];
    private readonly AudioStreamPlayer3D[] _vozes = new AudioStreamPlayer3D[Vozes];
    private readonly AudioStreamPlayer _tela = new() { MaxPolyphony = 4 };
    private readonly AudioStreamPlayer _aviso = new() { MaxPolyphony = 3 };
    // O da chegada tem voz própria, para não calar o alerta.
    private readonly AudioStreamPlayer _grito = new();
    private readonly AudioStreamPlayer _dia = new(), _noite = new();
    private readonly AudioStreamPlayer3D _agua = new() { UnitSize = 9f, MaxDistance = 110f };
    private readonly AudioStreamPlayer3D _fogo = new() { UnitSize = 6f, MaxDistance = 80f };
    private readonly HashSet<Posto> _prontos = [];
    private readonly Dictionary<(float X, float Z), Planta> _tiradas = [];

    private Colonia _colonia = null!;
    private VisualColonia _visual = null!;
    private CameraEstrategia _camera = null!;
    private string _pasta = "";
    private int _volume;
    private float _escuridao;
    private double _espera;
    private FaseDoDia? _fase;
    private int _ondaAvisada;
    private int _ocos;
    private bool _arrancando, _acabou;
    private (int Arvore, int? Meta) _progresso;

    /// <summary>De 0 a 100.</summary>
    public int Volume => (int)(Volumes[_volume] * 100f);

    public void Iniciar(Colonia colonia, VisualColonia visual, CameraEstrategia camera, string pastaDeMods)
    {
        (_colonia, _visual, _camera, _pasta) = (colonia, visual, camera, pastaDeMods);
        for (var i = 0; i < Vozes; i++) AddChild(_vozes[i] = new AudioStreamPlayer3D { UnitSize = 14f, MaxDistance = 130f });
        AddChild(_tela);
        AddChild(_aviso);
        AddChild(_grito);

        // A partida carregada já começa neste estado: nada disto é novidade para avisar.
        _prontos.UnionWith(colonia.Postos.Where(p => p.Pronto));
        _fase = colonia.Calendario?.Fase;
        _ondaAvisada = colonia.OndaAtual?.Noite ?? 0;
        (_ocos, _arrancando, _acabou) = (colonia.Ocos.Count, colonia.Ocos.Any(o => o.Arrancando), colonia.Acabou);
        _progresso = (colonia.EstagioDaArvore, colonia.ProximaMeta);
        _escuridao = _fase == FaseDoDia.Noite ? 1f : 0f;

        Ambiente(_dia, "ambiente_dia");
        Ambiente(_noite, "ambiente_noite");
        foreach (var (voz, nome) in ((AudioStreamPlayer3D, string)[])[(_agua, "ambiente_agua"), (_fogo, "ambiente_fogo")])
        {
            voz.Stream = Continuo(nome);
            AddChild(voz);
        }

        var gravadas = new ConfigFile();
        if (gravadas.Load(Preferencias) == Error.Ok) _volume = Mathf.Clamp((int)gravadas.GetValue("som", "volume", 0), 0, Volumes.Length - 1);
        AplicarVolume();

        colonia.Golpeou += AoGolpear;
        colonia.OcoCaiu += AoCairOco;
        colonia.GelmoNasceu += AoNascer;
        colonia.GelmoVestiu += AoVestir;
        colonia.ArvoreGolpeada += AoMachadar;
        colonia.ArvoreDerrubada += AoDerrubar;
        colonia.BlocoCaiu += AoCairBloco;
        colonia.PlantaRemovida += AoTirarPlanta;
        colonia.PlantaCriada += AoCriarPlanta;
        colonia.Mundo.BlocoMudou += AoMudarBloco;
        visual.GelmoBateu += AoBater;
        visual.ToraBateu += AoBaterTora;
    }

    public override void _ExitTree()
    {
        if (_colonia is null) return;
        _colonia.Golpeou -= AoGolpear;
        _colonia.OcoCaiu -= AoCairOco;
        _colonia.GelmoNasceu -= AoNascer;
        _colonia.GelmoVestiu -= AoVestir;
        _colonia.ArvoreGolpeada -= AoMachadar;
        _colonia.ArvoreDerrubada -= AoDerrubar;
        _colonia.BlocoCaiu -= AoCairBloco;
        _colonia.PlantaRemovida -= AoTirarPlanta;
        _colonia.PlantaCriada -= AoCriarPlanta;
        _colonia.Mundo.BlocoMudou -= AoMudarBloco;
        _visual.GelmoBateu -= AoBater;
        _visual.ToraBateu -= AoBaterTora;
    }

    /// <summary>Passa para o próximo volume e o guarda para as próximas partidas.</summary>
    public void TrocarVolume()
    {
        _volume = (_volume + 1) % Volumes.Length;
        AplicarVolume();
        var gravadas = new ConfigFile();
        gravadas.Load(Preferencias);
        gravadas.SetValue("som", "volume", _volume);
        gravadas.Save(Preferencias);
        Confirmar();
    }

    /// <summary>A resposta de quem marca árvores para cortar.</summary>
    public void MarcarCorte() => NaTela(_tela, "marcar_arvore", -7f);

    private void AplicarVolume()
    {
        AudioServer.SetBusVolumeLinear(0, Volumes[_volume]);
        AudioServer.SetBusMute(0, Volumes[_volume] == 0f);
    }

    /// <summary>Resposta imediata a uma ordem do jogador.</summary>
    public void Confirmar() => NaTela(_tela, "confirmar", -9f);

    public override void _Process(double delta)
    {
        if (_colonia is null) return;

        // Uma planta que cresce sai e volta no mesmo tick, maior: só o que não voltou foi colhido.
        foreach (var planta in _tiradas.Values)
        {
            var arvore = ModelosArvores.EmPe(planta.Tipo);
            Tocar(arvore ? "arvore_cai" : planta.Tipo is "base:toco" || planta.Tipo.StartsWith("base:rocha") ? "desmoronar" : SomDeColher(planta.Tipo), new Vector3(planta.X, planta.Y, planta.Z), arvore ? 0f : -5f);
        }
        _tiradas.Clear();

        _escuridao = Mathf.MoveToward(_escuridao, _colonia.Calendario?.Fase == FaseDoDia.Noite ? 1f : 0f, (float)delta / 6f);
        // De longe se ouve mais o vento do que a colônia.
        _dia.VolumeLinear = 0.30f * (1f - _escuridao);
        _noite.VolumeLinear = 0.28f * _escuridao;

        _espera -= delta;
        if (_espera > 0) return;
        _espera = 0.25;
        AvisarNovidades();
        LevarAmbientes();
    }

    private void AvisarNovidades()
    {
        if (_colonia.Calendario?.Fase is { } fase && fase != _fase)
        {
            if (fase == FaseDoDia.Entardecer) NaTela(_aviso, "entardecer", -10f);
            else if (fase == FaseDoDia.Dia) NaTela(_aviso, "amanhecer", -9f);
            _fase = fase;
        }

        var onda = _colonia.OndaAtual is { Cancelada: false } atual ? atual.Noite : 0;
        var arrancando = _colonia.Ocos.Any(o => o.Arrancando);
        // O anúncio da onda, um Oco fora de onda (F9) e as mãos no Coração.
        if (onda > _ondaAvisada || (_ocos == 0 && _colonia.Ocos.Count > 0 && onda == 0) || (arrancando && !_arrancando)) NaTela(_aviso, "alerta", -7f);
        _ondaAvisada = Math.Max(_ondaAvisada, onda);
        // Os inimigos chegaram: o grito vem da tela, porque eles entram longe, pela borda do mapa.
        if (_ocos == 0 && _colonia.Ocos.Count > 0) NaTela(_grito, "grito", -6f);
        (_ocos, _arrancando) = (_colonia.Ocos.Count, arrancando);

        if (_colonia.Acabou && !_acabou) NaTela(_aviso, "derrota", -5f);
        _acabou = _colonia.Acabou;

        // A árvore cresceu ou uma meta foi cumprida.
        var progresso = (_colonia.EstagioDaArvore, _colonia.ProximaMeta);
        if (progresso != _progresso) NaTela(_aviso, "nascer", -4f);
        _progresso = progresso;

        _prontos.RemoveWhere(p => !_colonia.Postos.Contains(p));
        foreach (var posto in _colonia.Postos)
            if (posto is { Pronto: true, Principal: null } && _prontos.Add(posto)) Tocar("posto_pronto", Centro(posto), 0f);
    }

    /// <summary>A água e o fogo soam do ponto mais perto de onde se olha.</summary>
    private void LevarAmbientes()
    {
        var olhar = _camera.TirarRetrato();
        var foco = new Vector3(olhar.X, olhar.Y, olhar.Z);

        Vector3? agua = null;
        var perto = AlcanceDoAmbiente * AlcanceDoAmbiente;
        for (var dz = -AlcanceDoAmbiente; dz <= AlcanceDoAmbiente; dz += 3f)
        for (var dx = -AlcanceDoAmbiente; dx <= AlcanceDoAmbiente; dx += 3f)
        {
            var distancia = dx * dx + dz * dz;
            int x = (int)(foco.X + dx), z = (int)(foco.Z + dz);
            if (distancia >= perto || !_colonia.Mundo.Contem(x, 0, z) || _colonia.Agua.Profundidade(x, z) < 0.1f) continue;
            (perto, agua) = (distancia, new Vector3(x + 0.5f, _colonia.Agua.Superficie(x, z), z + 0.5f));
        }
        Levar(_agua, agua);

        Vector3? fogo = null;
        perto = AlcanceDoAmbiente * AlcanceDoAmbiente;
        foreach (var posto in _colonia.Postos)
        {
            if (!posto.Pronto || !(posto.Mesa || (posto.EmUso && posto.Tipo.Id is "base:fornalha" or "base:fundicao"))) continue;
            var centro = Centro(posto);
            if (centro.DistanceSquaredTo(foco) is var distancia && distancia < perto) (perto, fogo) = (distancia, centro);
        }
        Levar(_fogo, fogo);
    }

    private static void Levar(AudioStreamPlayer3D voz, Vector3? lugar)
    {
        if (lugar is { } ponto)
        {
            voz.Position = ponto;
            if (!voz.Playing && voz.Stream is not null) voz.Play();
        }
        else if (voz.Playing) voz.Stop();
    }

    private static Vector3 Centro(Posto posto) => new(posto.Canto.X + posto.Largura / 2f, posto.Canto.Y + 0.5f, posto.Canto.Z + posto.Profundidade / 2f);

    private void AoGolpear(System.Numerics.Vector3 onde)
    {
        var (nome, volume) = _colonia.GolpeDeInimigo ? ("golpe_pedra", -1f) : _colonia.GolpeDeEspada ? ("espada", -2f) : ("golpe", 0f);
        Tocar(nome, VisualColonia.ParaGodot(onde), volume);
    }

    // A simulação avisa no instante em que a lâmina entra, junto com o balanço da árvore.
    private void AoMachadar(Planta arvore, (int X, int Z) rumo) => Tocar("machado", new Vector3(arvore.X, arvore.Y + 1f, arvore.Z), -2f);
    private void AoDerrubar(Planta arvore, Item tora, (int X, int Z) rumo) => AoMachadar(arvore, rumo);
    /// <summary>Quanto mais depressa a tora vinha, mais alto ela soa; encostar devagar não faz barulho.</summary>
    private void AoBaterTora(Vector3 onde, float rapidez)
    {
        if (rapidez > 0.8f) Tocar("bater_madeira", onde, Mathf.LinearToDb(Mathf.Clamp(rapidez / 7f, 0.08f, 1.1f)));
    }

    private void AoCairOco(Oco oco)
    {
        var onde = VisualColonia.ParaGodot(oco.Posicao);
        Tocar("oco_cai", onde, 3f);
        Tocar(oco.Tipo.Altura <= 1 ? "grito_pequeno" : "grito", onde, 0f);
    }
    private void AoNascer(Gelmo gelmo) => Tocar("nascer", VisualColonia.ParaGodot(gelmo.Posicao), 3f);
    private void AoVestir(Gelmo gelmo) => Tocar("equipar", VisualColonia.ParaGodot(gelmo.Posicao), -2f);
    private void AoCairBloco(System.Numerics.Vector3 onde) => Tocar("desmoronar", VisualColonia.ParaGodot(onde), 2f);
    private void AoTirarPlanta(Planta planta)
    {
        // A de cristal colhida volta no mesmo tick como outra planta, então toca já aqui.
        if (planta.Tipo.StartsWith("base:cristaleira_") && planta.Tipo.EndsWith("_madura")) Tocar("colher_cristal", new Vector3(planta.X, planta.Y, planta.Z), -3f);
        _tiradas[(planta.X, planta.Z)] = planta;
    }
    private void AoCriarPlanta(Planta planta) => _tiradas.Remove((planta.X, planta.Z));

    private void AoMudarBloco(int x, int y, int z)
    {
        var posto = _colonia.Mundo.Obter(x, y, z) != Simulacao.Conteudo.CatalogoBlocos.Ar;
        Tocar(posto ? "colocar_bloco" : "desmoronar", new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), posto ? 0f : -9f);
    }

    /// <summary>O martelo chegou embaixo: o som depende do que ele acertou.</summary>
    private void AoBater(Gelmo gelmo)
    {
        // Na luta, quem avisa do golpe é a simulação.
        if (gelmo.Inimigo is not null || gelmo.Tarefa is not { } tarefa) return;
        // O machado na árvore soa pelo aviso da simulação.
        if (tarefa.Tipo == TipoTarefa.Coletar && tarefa.Categoria == Categoria.Cortar && _colonia.TipoDaPlantaEm(tarefa.Destino) is { } alvo && ModelosArvores.EmPe(alvo)) return;
        var nome = tarefa.Tipo switch
        {
            TipoTarefa.Cavar => Macio(tarefa.Destino) ? "cavar_terra" : "bater_pedra",
            TipoTarefa.Plantar => "cavar_terra",
            TipoTarefa.ColherMel => "colher",
            TipoTarefa.Coletar => tarefa.Categoria switch { Categoria.Cortar => "bater_madeira", Categoria.Cavar => "bater_pedra", _ => SomDeColher(_colonia.TipoDaPlantaEm(tarefa.Destino)) },
            TipoTarefa.Produzir when tarefa.Posto is { Pronto: true } posto => posto.Tipo.Id switch
            {
                "base:serraria" or "base:serraria_v10" => "serrar",
                "base:fornalha" or "base:fundicao" or "base:armeiro" => "bater_metal",
                "base:casulo" => "cavar_terra",
                _ => "bater_madeira",
            },
            TipoTarefa.Produzir => "bater_madeira",
            _ => "bater_pedra",
        };
        Tocar(nome, VisualColonia.ParaGodot(gelmo.Posicao), -4f);
    }

    private static string SomDeColher(string? planta) => planta switch
    {
        null => "colher",
        _ when planta.StartsWith("base:arbusto") || planta.StartsWith("base:tufo") => "colher_arbusto",
        _ when planta.StartsWith("base:batateira") || planta.StartsWith("base:pe_") => "colher_plantacao",
        _ => "colher",
    };

    private bool Macio(Celula c) => _visual.TipoDoBloco(c) is "base:terra" or "base:grama" or "base:neve";

    private void Tocar(string nome, Vector3 onde, float volume)
    {
        if (!Pode(nome) || Sortear(nome) is not { } som) return;
        foreach (var voz in _vozes)
        {
            if (voz.Playing) continue;
            (voz.Stream, voz.Position, voz.VolumeDb, voz.PitchScale) = (som, onde, volume, (float)GD.RandRange(0.93, 1.07));
            voz.Play();
            return;
        }
        // Todas ocupadas: mais um som não faria diferença.
    }

    private void NaTela(AudioStreamPlayer voz, string nome, float volume)
    {
        if (Sortear(nome) is not { } som) return;
        (voz.Stream, voz.VolumeDb) = (som, volume);
        voz.Play();
    }

    private bool Pode(string nome)
    {
        var agora = Time.GetTicksMsec();
        if (_ultimos.TryGetValue(nome, out var antes) && agora - antes < EntreIguaisMs) return false;
        _ultimos[nome] = agora;
        return true;
    }

    private void Ambiente(AudioStreamPlayer voz, string nome)
    {
        voz.Stream = Continuo(nome);
        voz.VolumeLinear = 0f;
        AddChild(voz);
        if (voz.Stream is not null) voz.Play();
    }

    private AudioStreamWav? Continuo(string nome)
    {
        if (Sortear(nome) is not { } som) return null;
        som.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        som.LoopEnd = som.Data.Length / 2;
        return som;
    }

    /// <summary>Uma das versões do som, ou null se o arquivo não existe: sem som o jogo continua.</summary>
    private AudioStreamWav? Sortear(string nome)
    {
        if (!_sons.TryGetValue(nome, out var versoes)) _sons.Add(nome, versoes = Carregar(nome));
        return versoes.Length == 0 ? null : versoes[GD.RandRange(0, versoes.Length - 1)];
    }

    private AudioStreamWav[] Carregar(string nome)
    {
        var lista = new List<AudioStreamWav>();
        for (var versao = 1; versao <= MaximoDeVersoes; versao++)
        {
            var caminho = Path.Combine(_pasta, "base", "sons", versao == 1 ? nome + ".wav" : $"{nome}_{versao}.wav");
            if (!File.Exists(caminho)) break;
            if (AudioStreamWav.LoadFromFile(caminho) is { } som) lista.Add(som);
        }
        if (lista.Count == 0) GD.PushWarning($"Som não encontrado: base:{nome}");
        return lista.ToArray();
    }
}
