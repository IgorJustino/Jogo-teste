using Simulacao.Conteudo;

namespace Simulacao.Terreno;

/// <summary>
/// Água que corre. Cada coluna do mapa guarda o leito, a profundidade e quanto passa para as vizinhas
/// (modelo de "canos virtuais"): o desnível acelera a passagem e o atrito a freia.
/// O rio entra pela borda z = 0 e sai pela oposta. Represado, ele sobe até <see cref="SubidaMaxima"/> acima do normal.
/// </summary>
public sealed partial class Agua
{
    public const int PassosPorSegundo = 10;
    public const float SubidaMaxima = 1f;

    /// <summary>Dá para atravessar com água até aqui, pouco acima da cintura.</summary>
    public const float FundoPassavel = 1.1f;

    private const float Passo = 1f / PassosPorSegundo;
    private const float Gravidade = 5f;
    private const float Atrito = 0.1f;
    private const float VelocidadeMaxima = 4f;
    private const float Entrada = 0.25f;
    private const float Saida = 0.133f;
    private const float QuedaNaFoz = 1.7f;
    private const float Pelicula = 0.05f;
    private const float Evaporacao = 0.01f;
    private const float Folga = 0.05f;

    private readonly Mundo _mundo;
    private readonly int _largura, _fundo;
    private readonly float _nivel;
    internal float Nivel => _nivel;

    // Espaço aberto por onde a água da coluna corre: do leito até o teto. O teto é a altura do mapa, a céu aberto.
    private readonly byte[] _leito, _teto;
    private readonly float[] _prof;

    // Vazão para a coluna seguinte em X e em Z; negativa quando corre no outro sentido.
    private readonly float[] _paraX, _paraZ;
    private readonly float[] _parte;

    // Altura mínima para ficar de pé em cada coluna; zero onde não há água funda.
    private readonly byte[] _pisoMinimo;
    private readonly List<int> _nascente = [], _foz = [];
    private bool _ha;
    private int _x0, _x1;

    internal List<(int X, int Z, int DeY, int AteY)> Mudancas { get; } = [];

    /// <summary>Muda a cada passo; o visual só se refaz quando ela muda.</summary>
    public int Versao { get; private set; }

    public Agua(Mundo mundo, float nivel)
    {
        (_mundo, _largura, _fundo, _nivel) = (mundo, mundo.Largura, mundo.Profundidade, nivel);
        var total = _largura * _fundo;
        (_leito, _teto, _pisoMinimo) = (new byte[total], new byte[total], new byte[total]);
        (_prof, _paraX, _paraZ, _parte) = (new float[total], new float[total], new float[total], new float[total]);
        (_x0, _x1) = (_largura, -1);
        for (var z = 0; z < _fundo; z++)
        for (var x = 0; x < _largura; x++)
        {
            var i = x + _largura * z;
            var chao = mundo.AlturaDoChao(x, z);
            (_leito[i], _teto[i]) = ((byte)chao, (byte)mundo.Altura);
            if (chao >= nivel) continue;
            _prof[i] = nivel - chao;
            _pisoMinimo[i] = Piso(i);
            (_x0, _x1) = (Math.Min(_x0, x), Math.Max(_x1, x));
            if (z == 0) _nascente.Add(i);
            if (z == _fundo - 1) _foz.Add(i);
        }
        _ha = _x1 >= 0;
        if (_ha) mundo.BlocoMudou += AoMudarBloco;
    }

    public float Profundidade(int x, int z) => _prof[x + _largura * z];

    /// <summary>Altura da superfície; sem água, a do leito.</summary>
    public float Superficie(int x, int z)
    {
        var i = x + _largura * z;
        return Math.Min(_leito[i] + _prof[i], _teto[i]);
    }

    /// <summary>Quem estiver de pé nesta altura fica com água acima da cintura.</summary>
    internal bool FundaEm(int x, int y, int z)
    {
        var i = x + _largura * z;
        return y < _pisoMinimo[i] && y >= _leito[i];
    }

    internal bool Cobre(int x, int y, int z)
    {
        var i = x + _largura * z;
        return _prof[i] > 0f && y >= _leito[i] && y < _leito[i] + _prof[i];
    }

    internal void Avancar()
    {
        if (!_ha) return;
        Versao++;
        int de = Math.Max(_x0 - 1, 0), ate = Math.Min(_x1 + 1, _largura - 1);

        for (var z = 0; z < _fundo; z++)
        for (var x = de; x <= ate; x++)
        {
            var i = x + _largura * z;
            _parte[i] = 0f;
            if (x + 1 < _largura) Acelerar(ref _paraX[i], i, i + 1);
            if (z + 1 < _fundo) Acelerar(ref _paraZ[i], i, i + _largura);
        }

        // Ninguém dá mais água do que tem: soma o que sai de cada coluna e reduz tudo na mesma proporção.
        for (var z = 0; z < _fundo; z++)
        for (var x = de; x <= ate; x++)
        {
            var i = x + _largura * z;
            if (_paraX[i] > 0f) _parte[i] += _paraX[i];
            else if (_paraX[i] < 0f) _parte[i + 1] -= _paraX[i];
            if (_paraZ[i] > 0f) _parte[i] += _paraZ[i];
            else if (_paraZ[i] < 0f) _parte[i + _largura] -= _paraZ[i];
        }
        for (var z = 0; z < _fundo; z++)
        for (var x = de; x <= ate; x++)
        {
            var i = x + _largura * z;
            _parte[i] = _parte[i] * Passo > _prof[i] ? _prof[i] / (_parte[i] * Passo) : 1f;
        }
        for (var z = 0; z < _fundo; z++)
        for (var x = de; x <= ate; x++)
        {
            var i = x + _largura * z;
            if (_paraX[i] != 0f) Passar(ref _paraX[i], i, i + 1);
            if (_paraZ[i] != 0f) Passar(ref _paraZ[i], i, i + _largura);
        }

        foreach (var i in _nascente) _prof[i] += Passo * Entrada * Math.Max(0f, _nivel + SubidaMaxima - _leito[i] - _prof[i]);
        foreach (var i in _foz) _prof[i] -= Math.Min(_prof[i], Passo * Saida * Math.Max(0f, _leito[i] + _prof[i] - (_nivel - QuedaNaFoz)));

        for (var z = 0; z < _fundo; z++)
        for (var x = de; x <= ate; x++)
        {
            var i = x + _largura * z;
            if (_prof[i] <= 0f && _pisoMinimo[i] == 0) continue;
            // Uma película fina seca, para um vazamento não molhar o mapa inteiro.
            if (_prof[i] < Pelicula) _prof[i] = Math.Max(0f, _prof[i] - Evaporacao * Passo);
            if (_prof[i] > 0f) (_x0, _x1) = (Math.Min(_x0, x), Math.Max(_x1, x));

            var piso = Piso(i);
            if (piso == _pisoMinimo[i]) continue;
            int antes = Math.Max(_pisoMinimo[i], _leito[i]), depois = Math.Max(piso, _leito[i]);
            _pisoMinimo[i] = piso;
            if (antes != depois) Mudancas.Add((x, z, Math.Min(antes, depois), Math.Max(antes, depois) - 1));
        }
    }

    // A folga evita que uma ondinha abra e feche a passagem o tempo todo.
    private byte Piso(int i)
    {
        if (_prof[i] <= FundoPassavel - Folga) return 0;
        var altura = _leito[i] + _prof[i] - FundoPassavel;
        var sobe = (int)MathF.Ceiling(altura - Folga);
        var desce = (int)MathF.Ceiling(altura + Folga);
        int atual = _pisoMinimo[i];
        return (byte)(atual == 0 || desce < atual ? desce : Math.Max(atual, sobe));
    }

    private void Acelerar(ref float vazao, int i, int j)
    {
        if (_prof[i] <= 0f && _prof[j] <= 0f)
        {
            vazao = 0f;
            return;
        }
        if (_prof[j] <= 0f) Abrir(j, i);
        else if (_prof[i] <= 0f) Abrir(i, j);

        float hi = _leito[i] + _prof[i], hj = _leito[j] + _prof[j];
        var soleira = Math.Max(_leito[i], _leito[j]);
        var secao = Math.Min(Math.Max(hi, hj), Math.Min(_teto[i], _teto[j])) - soleira;
        if (secao < 0.02f)
        {
            vazao = 0f;
            return;
        }
        vazao = (vazao + Passo * Gravidade * secao * (hi - hj)) * (1f - Atrito * Passo);
        if ((vazao > 0f ? hi : hj) <= soleira) vazao = 0f;
        vazao = Math.Clamp(vazao, -secao * VelocidadeMaxima, secao * VelocidadeMaxima);
    }

    /// <summary>Coluna seca ao lado de uma molhada: acha nela o vão que encosta na água, como a boca de um túnel.</summary>
    private void Abrir(int seca, int molhada)
    {
        var superficie = Math.Min(_leito[molhada] + _prof[molhada], _teto[molhada]);
        if (_leito[seca] < superficie && _teto[seca] > _leito[molhada]) return;
        var (z, x) = Math.DivRem(seca, _largura);
        for (var y = (int)MathF.Ceiling(superficie) - 1; y >= _leito[molhada]; y--)
        {
            if (Cheio(x, y, z)) continue;
            _leito[seca] = (byte)y;
            Medir(seca, x, z);
            return;
        }
    }

    private void Passar(ref float vazao, int i, int j)
    {
        vazao *= _parte[vazao > 0f ? i : j];
        _prof[i] = Math.Max(0f, _prof[i] - vazao * Passo);
        _prof[j] = Math.Max(0f, _prof[j] + vazao * Passo);
    }

    private void AoMudarBloco(int x, int y, int z) => Medir(x + _largura * z, x, z);

    /// <summary>Um bloco no leito empurra a água para cima dele ou a desaloja; cavar o leito faz a superfície baixar.</summary>
    private void Medir(int i, int x, int z)
    {
        int leito = _leito[i];
        while (leito < _mundo.Altura - 1 && Cheio(x, leito, z))
        {
            leito++;
            _prof[i] = Math.Max(0f, _prof[i] - 1f);
        }
        while (leito > 0 && !Cheio(x, leito - 1, z)) leito--;
        var teto = leito;
        while (teto < _mundo.Altura && !Cheio(x, teto, z)) teto++;
        (_leito[i], _teto[i]) = ((byte)leito, (byte)teto);
    }

    private bool Cheio(int x, int y, int z) => _mundo.Obter(x, y, z) != CatalogoBlocos.Ar;
}
