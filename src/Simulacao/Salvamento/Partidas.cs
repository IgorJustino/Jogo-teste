using System.IO.Compression;
using System.Buffers.Binary;
using System.Text.Json;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Salvamento;

/// <summary>Cópia independente da partida, capturada entre ticks; pode ser gravada em outra thread.</summary>
public sealed class RetratoPartida
{
    private readonly DadosPartida _dados;
    private readonly byte[] _blocos;
    internal RetratoPartida(DadosPartida dados, byte[] blocos) => (_dados, _blocos) = (dados, blocos);
    public CabecalhoSalvo Cabecalho => _dados.Cabecalho with { Mods = (string[])_dados.Cabecalho.Mods.Clone() };

    /// <summary>Escreve JSON com tabela de nomes, sequências de blocos e gzip. Não fecha o fluxo.</summary>
    public void Gravar(Stream destino)
    {
        var nomes = _dados.Mundo.Nomes.Order(StringComparer.Ordinal).ToArray();
        var indices = _dados.Mundo.Nomes.Select(n => Array.IndexOf(nomes, n)).ToArray();
        var sequencias = new List<int>();
        for (var i = 0; i < _blocos.Length;)
        {
            var inicio = i;
            var bloco = _blocos[i++];
            while (i < _blocos.Length && _blocos[i] == bloco) i++;
            sequencias.Add(indices[bloco]);
            sequencias.Add(i - inicio);
        }
        var dados = _dados with { Mundo = _dados.Mundo with { Nomes = nomes, Sequencias = sequencias.ToArray() } };
        using var gzip = new GZipStream(destino, CompressionLevel.Optimal, leaveOpen: true);
        JsonSerializer.Serialize(gzip, dados, JsonPartida.Default.DadosPartida);
    }

    public byte[] Gravar()
    {
        using var fluxo = new MemoryStream();
        Gravar(fluxo);
        return fluxo.ToArray();
    }
}

/// <summary>Uma colônia nova, validada, sem vínculos com a cena anterior.</summary>
public sealed record PartidaCarregada(Colonia.Colonia Colonia, CabecalhoSalvo Cabecalho, CameraSalva? Camera);

public static class Partidas
{
    public const int Versao = 11;
    internal const string Casulo = "base:casulo", Bancada = "base:bancada", Fornalha = "base:fornalha", Forja = "base:armeiro", Fundicao = "base:fundicao";
    public const int LimiteDescomprimido = 64 * 1024 * 1024;
    private static readonly uint[] TabelaCrc = CriarTabelaCrc();

    public static RetratoPartida Capturar(Colonia.Colonia colonia, DateTimeOffset data, IEnumerable<string> mods,
        string nome = "Partida", CameraSalva? camera = null) => colonia.Capturar(data, mods.ToArray(), nome, camera);

    public static PartidaCarregada Carregar(byte[] bytes, Catalogos catalogos, IEnumerable<string> modsDisponiveis)
    {
        using var fluxo = new MemoryStream(bytes, writable: false);
        return Carregar(fluxo, catalogos, modsDisponiveis);
    }

    /// <summary>Monta tudo à parte. Só o chamador decide quando trocar a partida atual.</summary>
    public static PartidaCarregada Carregar(Stream origem, Catalogos catalogos, IEnumerable<string> modsDisponiveis)
    {
        try
        {
            var dados = Ler(origem);
            if (dados.Cabecalho.Versao < 11) dados = ComPostosAntigos(dados);
            if (dados.Cabecalho.Versao < 3) dados = DaVersao2(dados, catalogos);
            var disponiveis = modsDisponiveis.ToHashSet(StringComparer.Ordinal);
            foreach (var mod in dados.Cabecalho.Mods)
                if (!disponiveis.Contains(mod)) throw new FormatException($"Falta o mod '{mod}' usado nesta partida.");
            var antiga = dados.Cabecalho.Versao < 4;
            var comForja = dados.Cabecalho.Versao < 5;
            if (comForja) dados = DaVersao4(dados, catalogos);
            if (dados.Cabecalho.Versao < 6) dados = DaVersao5(dados, catalogos);
            var bancadaAntiga = dados.Cabecalho.Versao < 7;
            if (bancadaAntiga) dados = SemProducaoEm(dados, Bancada);
            var fornalhaAntiga = dados.Cabecalho.Versao < 8;
            if (fornalhaAntiga) dados = SemProducaoEm(SemProducaoEm(dados, Fornalha), Forja);
            var semBronze = dados.Cabecalho.Versao < 10;
            if (semBronze) dados = SemProducaoEm(SemProducaoEm(dados, Forja), Fundicao);
            var semJardim = dados.Cabecalho.Versao < 9;
            if (semJardim) dados = dados with { Plantas = dados.Plantas.Select(ComFlorNova).ToArray() };
            var colonia = Colonia.Colonia.Restaurar(dados, catalogos, antiga);
            if (antiga) colonia.AtualizarDaVersao3();
            if (comForja) colonia.AtualizarDaVersao4();
            if (bancadaAntiga) colonia.AtualizarDaVersao6();
            if (fornalhaAntiga) colonia.AtualizarDaVersao7();
            if (semJardim) colonia.AtualizarDaVersao8();
            if (semBronze) colonia.AtualizarDaVersao9();
            return new(colonia, dados.Cabecalho with { Versao = Versao }, dados.Camera);
        }
        catch (Exception erro) when (erro is JsonException or IOException or ArgumentException or KeyNotFoundException or
            InvalidOperationException or OverflowException or NullReferenceException or IndexOutOfRangeException)
        {
            throw new FormatException("Não foi possível carregar: salvamento inválido ou incompleto. " + erro.Message, erro);
        }
    }

    public static CabecalhoSalvo LerCabecalho(Stream origem) => Ler(origem).Cabecalho;

    private static DadosPartida Ler(Stream origem)
    {
        try
        {
            // GZipStream aceita certos arquivos sem o rodapé. Conferimos também tamanho e CRC,
            // para recusar inclusive o corte dos últimos bytes de um JSON já completo.
            using var comprimido = new MemoryStream();
            var entrada = new byte[16384];
            int recebidos;
            while ((recebidos = origem.Read(entrada)) != 0)
            {
                if (comprimido.Length + recebidos > LimiteDescomprimido) throw new FormatException("Arquivo de salvamento grande demais.");
                comprimido.Write(entrada, 0, recebidos);
            }
            if (comprimido.Length < 18) throw new FormatException("Salvamento truncado: falta o cabeçalho ou rodapé gzip.");
            comprimido.Position = 0;
            using var gzip = new GZipStream(comprimido, CompressionMode.Decompress, leaveOpen: true);
            using var json = new MemoryStream();
            var buffer = new byte[16384];
            int lidos;
            while ((lidos = gzip.Read(buffer)) != 0)
            {
                if (json.Length + lidos > LimiteDescomprimido) throw new FormatException("Salvamento excede o limite descomprimido de 64 MiB.");
                json.Write(buffer, 0, lidos);
            }
            var conteudo = json.GetBuffer().AsSpan(0, (int)json.Length);
            var rodape = comprimido.GetBuffer().AsSpan((int)comprimido.Length - 8, 8);
            uint crc = uint.MaxValue;
            foreach (var b in conteudo) crc = TabelaCrc[(crc ^ b) & 255] ^ (crc >> 8);
            if (BinaryPrimitives.ReadUInt32LittleEndian(rodape) != ~crc || BinaryPrimitives.ReadUInt32LittleEndian(rodape[4..]) != json.Length)
                throw new FormatException("Salvamento truncado ou corrompido: rodapé gzip inválido.");
            // A versão vem antes do contrato tipado: uma versão futura pode ter campos diferentes.
            using var documento = JsonDocument.Parse(json.GetBuffer().AsMemory(0, (int)json.Length));
            if (!documento.RootElement.TryGetProperty("cabecalho", out var cabecalho) ||
                !cabecalho.TryGetProperty("versao", out var versao) || !versao.TryGetInt32(out var numeroDaVersao))
                throw new FormatException("Salvamento sem número de versão válido.");
            if (numeroDaVersao is < 1 or > Versao)
                throw new FormatException($"Versão de salvamento {numeroDaVersao} não suportada; este jogo lê até a versão {Versao}.");
            var dados = JsonSerializer.Deserialize(conteudo, JsonPartida.Default.DadosPartida)
                ?? throw new FormatException("Salvamento vazio.");
            if (string.IsNullOrWhiteSpace(dados.Cabecalho.Nome) || dados.Cabecalho.Nome.Length > 160 || dados.Cabecalho.Mods.Length == 0 ||
                dados.Cabecalho.Mods.Any(string.IsNullOrWhiteSpace) || dados.Cabecalho.Mods.Distinct().Count() != dados.Cabecalho.Mods.Length)
                throw new FormatException("Nome ou lista de mods inválida no salvamento.");
            return numeroDaVersao == 1 ? DaVersao1(dados) : dados;
        }
        catch (Exception erro) when (erro is IOException or InvalidDataException or JsonException or NullReferenceException or InvalidOperationException)
        {
            throw new FormatException("Salvamento truncado, corrompido ou com JSON inválido.", erro);
        }
    }

    /// <summary>
    /// Na versão 1 cabiam 8 num lugar, e o estrado talhava 4 cascalhos por vez. As quantidades sobem na mesma
    /// proporção das receitas, e o trabalho de talhar deixa de existir.
    /// </summary>
    private static DadosPartida DaVersao1(DadosPartida d)
    {
        const string estrado = "base:estrado";
        var estrados = d.Postos.Where(p => p.Tipo == estrado).Select(p => p.Id).ToHashSet();
        return d with
        {
            Cabecalho = d.Cabecalho with { Versao = 2 },
            Itens = d.Itens.Select(i => i with
            {
                Quantidade = i.Tipo switch
                {
                    "base:cascalho" => (int)Math.Min(100L, (i.Quantidade * 25L + 3) / 4),
                    "base:fibra" or "base:minerio_ferro" or "base:minerio_cobre" => (int)Math.Min(100L, i.Quantidade * 5L),
                    _ => i.Quantidade,
                },
            }).ToArray(),
            Postos = d.Postos.Select(p => p.Tipo == estrado ? p with { Receita = null } : p).ToArray(),
            Tarefas = d.Tarefas.Where(t => t.Posto is null || !estrados.Contains(t.Posto)).ToArray(),
        };
    }

    /// <summary>
    /// Até a versão 10, a porta tinha outro tamanho e a serraria era mais apertada. O que já estava no mapa continua como era:
    /// mudar o tamanho abriria um buraco no muro.
    /// </summary>
    private static DadosPartida ComPostosAntigos(DadosPartida d) => d with
    {
        Postos = d.Postos.Select(p => p.Tipo is "base:porta_madeira" or "base:porta_ferragens" or "base:portao_reforcado" or "base:serraria" ? p with { Tipo = p.Tipo + "_v10" } : p).ToArray(),
    };

    /// <summary>
    /// Até a versão 2, portas, cama e escudo pediam toras. Cada tora já entregue a eles, ou a caminho nas mãos de
    /// um Gelmo, vale as 4 tábuas que sairiam dela. As viagens que ainda não tinham pegado a tora são desmarcadas.
    /// </summary>
    private static DadosPartida DaVersao2(DadosPartida d, Catalogos catalogos)
    {
        const string tora = "base:lenha";
        var lugares = new HashSet<Celula>();
        foreach (var p in d.Postos)
        {
            var obra = !p.Pronto && p.Tipo is "base:porta_madeira_v10" or "base:porta_ferragens_v10" or "base:portao_reforcado_v10" or "base:cama";
            var escudo = p is { Pronto: true, Tipo: "base:armeiro", Receita: "base:escudo", Encomendas.Length: > 0 };
            if (!obra && !escudo) continue;
            var posto = new Posto(0, catalogos.Postos[p.Tipo], p.Canto) { Girado = p.Girado, Giro = p.Giro, Pronto = p.Pronto };
            foreach (var (c, _) in posto.Celulas()) lugares.Add(c);
        }
        var toras = d.Itens.Where(i => i.Tipo == tora).ToDictionary(i => i.Id);
        var trocadas = toras.Values.Where(i => i is { Solto: true, Carregador: null } && lugares.Contains(i.Celula)).Select(i => i.Id).ToHashSet();
        var desmarcadas = new HashSet<string>();
        var parados = new HashSet<string>();
        foreach (var t in d.Tarefas)
        {
            if (t.Tipo != nameof(TipoTarefa.Levar) || t.Estado == nameof(EstadoTarefa.Concluida) || !lugares.Contains(t.Destino) ||
                t.Item is not { } id || !toras.TryGetValue(id, out var item)) continue;
            if (item.Carregador is not null) trocadas.Add(id);
            else if (t.Automatica)
            {
                desmarcadas.Add(t.Id);
                if (t.Executor is { } gelmo) parados.Add(gelmo);
            }
        }
        return d with
        {
            Cabecalho = d.Cabecalho with { Versao = 3 },
            Itens = d.Itens.Select(i => trocadas.Contains(i.Id) ? i with { Tipo = "base:tabua", Quantidade = i.Quantidade * 4 } : i).ToArray(),
            Tarefas = d.Tarefas.Where(t => !desmarcadas.Contains(t.Id)).ToArray(),
            Gelmos = d.Gelmos.Select(g => parados.Contains(g.Id) ? g with { Trabalho = 0f } : g).ToArray(),
        };
    }

    /// <summary>
    /// Até a versão 4, o Gelmo era moldado numa forja, do mesmo tamanho do casulo e com o mesmo material.
    /// Montar e moldar são desmarcados, porque nada tinha sido gasto ainda. O custo muda em AtualizarDaVersao4.
    /// </summary>
    private static DadosPartida DaVersao4(DadosPartida d, Catalogos catalogos)
    {
        const string forja = "base:forja";
        var forjas = d.Postos.Where(p => p.Tipo == forja).Select(p => p.Id).ToHashSet();
        if (forjas.Count == 0) return d;
        var acao = catalogos.Postos[Casulo].Receita!.Acao;
        var desmarcadas = d.Tarefas.Where(t => t.Tipo == nameof(TipoTarefa.Produzir) && t.Posto is { } id && forjas.Contains(id)).ToArray();
        var parados = desmarcadas.Select(t => t.Executor).ToHashSet();
        return d with
        {
            Postos = d.Postos.Select(p => p.Tipo == forja ? p with { Tipo = Casulo, Receita = acao } : p).ToArray(),
            Tarefas = d.Tarefas.Except(desmarcadas).ToArray(),
            Gelmos = d.Gelmos.Select(g => parados.Contains(g.Id) ? g with { Trabalho = 0f } : g).ToArray(),
        };
    }

    /// <summary>
    /// Até a versão 5, o dia tinha 13 minutos de luz, 2 de entardecer e 5 de noite, com ataques nas noites 3, 5, 7...
    /// Quem já enfrentou n ondas acorda no começo do dia da onda seguinte. Se um ataque está em andamento, ele
    /// continua, com os mesmos Ocos, e passa a contar como o daquela noite.
    /// </summary>
    private static DadosPartida DaVersao5(DadosPartida d, Catalogos catalogos)
    {
        const long ticks = Colonia.Colonia.TicksPorSegundo, ciclo = 1200 * ticks, noite = 900 * ticks;
        if (d.DeslocamentoCalendario is not { } deslocamento || catalogos.Invasoes is not { } regras) return d;
        var antes = d.Tick + deslocamento;
        if (antes is < 0 or > 1_000_000_000_000) throw new FormatException("Salvamento inválido: deslocamento do calendário inválido.");
        var (dia, noDia) = ((int)(antes / ciclo) + 1, antes % ciclo);
        // O primeiro dia é igual nos dois calendários.
        if (dia == 1 && noDia < noite) return d;
        var atacando = noDia >= noite && dia >= 3 && dia % 2 == 1;
        var novo = Math.Max(0, (dia - 2) / 2) + 1;
        var calendario = new Calendario(regras);
        var depois = atacando ? calendario.InicioDaNoite(novo) * ticks + Math.Min(noDia - noite, regras.NoiteSegundos * ticks - 1) : calendario.InicioDoDia(novo) * ticks;
        return d with
        {
            Cabecalho = d.Cabecalho with { Dia = novo },
            DeslocamentoCalendario = depois - d.Tick,
            UltimoDia = novo,
            Onda = atacando && d.Onda is { } onda ? onda with { Noite = novo, ProximaEntradaTick = Math.Max(0, onda.ProximaEntradaTick + depois - antes) } : null,
        };
    }

    /// <summary>
    /// Até a versão 6, a bancada tinha a máquina no fundo, as folhas na frente à esquerda e um monte de corda à direita,
    /// onde agora fica quem gira a manivela. Até a versão 7, a fornalha tinha o minério, a lenha e as barras em volta, e agora
    /// ficam dentro dela. Quem trabalhava recomeça no lugar novo; nada tinha sido gasto ainda.
    /// </summary>
    private static DadosPartida SemProducaoEm(DadosPartida d, string tipo)
    {
        var bancadas = d.Postos.Where(p => p.Tipo == tipo).Select(p => p.Id).ToHashSet();
        if (bancadas.Count == 0) return d;
        var desmarcadas = d.Tarefas.Where(t => t.Tipo == nameof(TipoTarefa.Produzir) && t.Posto is { } id && bancadas.Contains(id)).ToArray();
        var parados = desmarcadas.Select(t => t.Executor).ToHashSet();
        return d with
        {
            Tarefas = d.Tarefas.Except(desmarcadas).ToArray(),
            Gelmos = d.Gelmos.Select(g => parados.Contains(g.Id) ? g with { Trabalho = 0f } : g).ToArray(),
        };
    }

    /// <summary>Até a versão 8 havia duas flores simples. Cada uma vira um dos dez tipos, sempre o mesmo para o mesmo lugar.</summary>
    private static PlantaSalva ComFlorNova(PlantaSalva p) =>
        p.Planta.Tipo is "base:flor_amarela" or "base:flor_rosa" ? p with { Planta = p.Planta with { Tipo = Terreno.GeradorPlantas.FlorDe((int)p.Planta.X, (int)p.Planta.Z) } } : p;

    private static uint[] CriarTabelaCrc()
    {
        var tabela = new uint[256];
        for (uint i = 0; i < tabela.Length; i++)
        {
            var valor = i;
            for (var bit = 0; bit < 8; bit++) valor = (valor & 1) != 0 ? 0xedb88320U ^ (valor >> 1) : valor >> 1;
            tabela[i] = valor;
        }
        return tabela;
    }
}
