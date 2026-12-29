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
    public const int Versao = 1;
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
            var disponiveis = modsDisponiveis.ToHashSet(StringComparer.Ordinal);
            foreach (var mod in dados.Cabecalho.Mods)
                if (!disponiveis.Contains(mod)) throw new FormatException($"Falta o mod '{mod}' usado nesta partida.");
            return new(Colonia.Colonia.Restaurar(dados, catalogos), dados.Cabecalho, dados.Camera);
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
            if (numeroDaVersao != Versao)
                throw new FormatException($"Versão de salvamento {numeroDaVersao} não suportada; este jogo lê a versão {Versao}.");
            var dados = JsonSerializer.Deserialize(conteudo, JsonPartida.Default.DadosPartida)
                ?? throw new FormatException("Salvamento vazio.");
            if (string.IsNullOrWhiteSpace(dados.Cabecalho.Nome) || dados.Cabecalho.Nome.Length > 160 || dados.Cabecalho.Mods.Length == 0 ||
                dados.Cabecalho.Mods.Any(string.IsNullOrWhiteSpace) || dados.Cabecalho.Mods.Distinct().Count() != dados.Cabecalho.Mods.Length)
                throw new FormatException("Nome ou lista de mods inválida no salvamento.");
            return dados;
        }
        catch (Exception erro) when (erro is IOException or InvalidDataException or JsonException or NullReferenceException or InvalidOperationException)
        {
            throw new FormatException("Salvamento truncado, corrompido ou com JSON inválido.", erro);
        }
    }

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
