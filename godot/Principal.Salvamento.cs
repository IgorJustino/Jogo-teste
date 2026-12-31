using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Simulacao.Conteudo;
using Simulacao.Salvamento;

namespace Jogo;

public partial class Principal
{
    private sealed record ResultadoDisco(string? Aviso = null, EntradaSalvamento[]? Lista = null, PartidaCarregada? Partida = null);
    private static PartidaCarregada? _partidaEscolhida;
    private Catalogos _catalogos = null!;
    private CameraEstrategia _camera = null!;
    private PainelSalvamentos _salvamentos = null!;
    private PainelInvasao _invasao = null!;
    private string _pastaDeSalvamentos = "";
    private string? _ultimoSalvamento;
    public EntradaSalvamento? UltimoSalvamento { get; private set; }
    private Task<ResultadoDisco>? _disco;
    private int _diaDoUltimoRetrato;
    private readonly System.Collections.Generic.Queue<RetratoPartida> _automaticosPendentes = new();
    private bool _fecharDepois, _recomecarDepois;

    private void IniciarSalvamentos()
    {
        GetTree().AutoAcceptQuit = false;
        _pastaDeSalvamentos = ProjectSettings.GlobalizePath("user://salvamentos");
        _salvamentos = new PainelSalvamentos();
        AddChild(_salvamentos);
        _salvamentos.Iniciar(CarregarSalvamento, ApagarSalvamento);
        _diaDoUltimoRetrato = _colonia!.Calendario?.Dia ?? 1;
        ListarSalvamentos();
    }

    public override void _Input(InputEvent evento)
    {
        if (evento is not InputEventKey { Pressed: true, Echo: false } tecla) return;
        // Com o menu aberto, nenhuma tecla chega ao mapa.
        if (_menu.Aberto && !_salvamentos.Aberto)
        {
            if (tecla.PhysicalKeycode == Key.Escape || tecla.Keycode == Key.Escape) _menu.Voltar();
            GetViewport().SetInputAsHandled();
            return;
        }
        var codigo = tecla.PhysicalKeycode == Key.None ? tecla.Keycode : tecla.PhysicalKeycode;
        if (codigo == Key.F5) SolicitarSalvar(false);
        else if (codigo == Key.F6)
        {
            if (_salvamentos.Aberto) _salvamentos.Fechar();
            else MostrarSalvamentos();
        }
        else return;
        GetViewport().SetInputAsHandled();
    }

    public void SalvarAgora() => SolicitarSalvar(false);

    public void MostrarSalvamentos()
    {
        _salvamentos.Abrir();
        ListarSalvamentos();
    }

    private void ConferirAmanhecer()
    {
        var dia = _colonia!.Calendario?.Dia ?? 1;
        if (dia == _diaDoUltimoRetrato) return;
        _diaDoUltimoRetrato = dia;
        SolicitarSalvar(true);
    }

    private void SolicitarSalvar(bool automatico)
    {
        if (_disco is not null && !automatico)
        {
            _salvamentos.Avisar("Aguarde a operação em andamento.");
            return;
        }
        if (_colonia is null || _colonia.Acabou) return;
        // Só a cópia do estado acontece neste quadro; JSON, compactação e disco ficam no trabalho abaixo.
        var data = DateTimeOffset.Now;
        var retrato = Partidas.Capturar(_colonia, data, ["base"], automatico ? "Amanhecer" : "Salvamento manual", _camera.TirarRetrato());
        if (_disco is not null)
        {
            // Mesmo com o disco ocupado, o retrato corresponde ao tick do amanhecer.
            _automaticosPendentes.Enqueue(retrato);
            while (_automaticosPendentes.Count > 3) _automaticosPendentes.Dequeue();
            return;
        }
        GravarRetrato(retrato, automatico);
    }

    private void GravarRetrato(RetratoPartida retrato, bool automatico)
    {
        var caminho = Path.Combine(_pastaDeSalvamentos, automatico ? $"auto-{Guid.NewGuid():N}.json.gz"
            // Um arquivo por vez que o jogador salva: apertar F5 numa partida nova não apaga a antiga.
            : $"manual-{retrato.Cabecalho.Data:yyyyMMdd-HHmmss}.json.gz");
        _disco = Task.Run(() =>
        {
            Directory.CreateDirectory(_pastaDeSalvamentos);
            var temporario = caminho + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var fluxo = new FileStream(temporario, FileMode.CreateNew, System.IO.FileAccess.Write, FileShare.None))
                {
                    retrato.Gravar(fluxo);
                    fluxo.Flush(flushToDisk: true);
                }
                if (File.Exists(caminho)) File.Replace(temporario, caminho, null);
                else File.Move(temporario, caminho);
            }
            finally { if (File.Exists(temporario)) File.Delete(temporario); }
            var lista = LerLista();
            if (automatico)
            {
                foreach (var antigo in lista.Where(a => Path.GetFileName(a.Caminho).StartsWith("auto-", StringComparison.Ordinal)).Skip(3)) File.Delete(antigo.Caminho);
                lista = LerLista();
            }
            return new ResultadoDisco("Partida salva", lista);
        });
    }

    private EntradaSalvamento[] LerLista()
    {
        if (!Directory.Exists(_pastaDeSalvamentos)) return [];
        var lista = new System.Collections.Generic.List<EntradaSalvamento>();
        foreach (var caminho in Directory.EnumerateFiles(_pastaDeSalvamentos, "*.json.gz"))
        {
            try
            {
                using var fluxo = File.OpenRead(caminho);
                lista.Add(new(caminho, Partidas.LerCabecalho(fluxo)));
            }
            catch (Exception erro) when (erro is IOException or FormatException or UnauthorizedAccessException)
            {
                // Continua visível e pode ser apagado; carregar mostrará o erro completo sem trocar a partida.
                lista.Add(new(caminho, new CabecalhoSalvo(0, Path.GetFileName(caminho) + " (inválido)", DateTimeOffset.MinValue, [], 0)));
            }
        }
        return lista.OrderByDescending(a => a.Cabecalho.Data).ThenBy(a => a.Caminho, StringComparer.Ordinal).ToArray();
    }

    private void ListarSalvamentos()
    {
        if (_disco is null) _disco = Task.Run(() => new ResultadoDisco(Lista: LerLista()));
    }

    private bool Ocupado()
    {
        if (_disco is null) return false;
        _salvamentos.Avisar("Aguarde a operação em andamento.");
        return true;
    }

    private void CarregarSalvamento(string caminho)
    {
        if (Ocupado()) return;
        _salvamentos.Avisar("Abrindo a partida…");
        _disco = Task.Run(() =>
        {
            using var fluxo = File.OpenRead(caminho);
            return new ResultadoDisco(Partida: Partidas.Carregar(fluxo, _catalogos, ["base"]));
        });
    }

    private void ApagarSalvamento(string caminho)
    {
        if (Ocupado()) return;
        _disco = Task.Run(() => { File.Delete(caminho); return new ResultadoDisco(Lista: LerLista()); });
    }

    private void AtualizarSalvamentos()
    {
        if (_disco is not { IsCompleted: true }) return;
        var trabalho = _disco;
        _disco = null;
        try
        {
            var resultado = trabalho.GetAwaiter().GetResult();
            if (resultado.Aviso is { } aviso) _salvamentos.Avisar(aviso);
            if (resultado.Lista is { } lista)
            {
                _salvamentos.MostrarLista(lista);
                UltimoSalvamento = lista.FirstOrDefault(a => a.Cabecalho.Versao is > 0 and <= Partidas.Versao);
                _ultimoSalvamento = UltimoSalvamento?.Caminho;
                _menu.Atualizar();
                _invasao.OferecerCarregamento(_ultimoSalvamento is not null);
            }
            if (resultado.Partida is { } partida && !_fecharDepois && !_recomecarDepois)
            {
                _partidaEscolhida = partida;
                GetTree().ReloadCurrentScene();
                return;
            }
        }
        catch (Exception erro) when (erro is IOException or FormatException or UnauthorizedAccessException)
        {
            _salvamentos.Avisar("Não foi possível concluir: " + erro.Message);
            // Pediu para salvar antes de sair e não deu: fica, para não perder a partida.
            if (_salvarAntes) _salvarAntes = _fecharDepois = _recomecarDepois = _comecarNoMenu = false;
        }
        if (_automaticosPendentes.TryDequeue(out var retrato)) { GravarRetrato(retrato, true); return; }
        if (_fecharDepois) { GetTree().Quit(); return; }
        if (_recomecarDepois) { GetTree().ReloadCurrentScene(); return; }
    }

    private void Recomecar()
    {
        if (_disco is not null) { _recomecarDepois = true; _salvamentos.Avisar("Concluindo a gravação antes de recomeçar…"); }
        else GetTree().ReloadCurrentScene();
    }

    public override void _Notification(int what)
    {
        if (what != NotificationWMCloseRequest) return;
        if (_disco is null) GetTree().Quit();
        else { _fecharDepois = true; _salvamentos.Avisar("Concluindo a gravação antes de sair…"); }
    }

    public override void _ExitTree()
    {
        if (_colonia is null) return;
        _colonia.ArvoreGolpeada -= GetNode<VisualPlantas>("Plantas").Balancar;
        _colonia.PlantaCriada -= GetNode<VisualPlantas>("Plantas").Criar;
        _colonia.PlantaRemovida -= GetNode<VisualPlantas>("Plantas").Remover;
    }
}
