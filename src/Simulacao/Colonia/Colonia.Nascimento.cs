namespace Simulacao.Colonia;

// O Coração, as camas e o nascimento na forja.
public sealed partial class Colonia
{
    private const float SaciedadeAoNascer = 70f;
    private const int RaioParaAssentar = 40;

    private static readonly string[] NomesDeNascidos =
    [
        "Ágata", "Basalto", "Calcita", "Feno", "Granito", "Hera", "Jaspe", "Lodo", "Malaquita", "Níquel", "Ônix", "Pirita", "Quartzo",
        "Resina", "Seixo", "Topázio", "Urtiga", "Xisto", "Zinco", "Argila", "Berilo", "Cedro", "Dolomita", "Enxofre", "Funcho",
    ];

    private readonly List<Celula> _nascimentos = [];
    private readonly List<Posto> _semChao = [];

    /// <summary>Um Gelmo acabou de sair da forja.</summary>
    public event Action<Gelmo>? GelmoNasceu;

    /// <summary>Camas prontas. Só nasce alguém se houver uma sobrando.</summary>
    public int Camas
    {
        get
        {
            var total = 0;
            foreach (var posto in _postos)
                if (posto is { Pronto: true, Tipo.Cama: true }) total++;
            return total;
        }
    }

    /// <summary>Põe o posto no lugar plano e livre mais próximo. Null se não houver nenhum por perto.</summary>
    public Posto? CriarPostoPerto(string tipo, Celula canto) => ColocarPerto(() => new Posto(_proximoId++, _catalogos!.Postos[tipo], canto), canto);

    private Posto? ColocarPerto(Func<Posto> criar, Celula canto)
    {
        var modelo = criar();
        for (var raio = 0; raio <= RaioParaAssentar; raio++)
        for (var dz = -raio; dz <= raio; dz++)
        for (var dx = -raio; dx <= raio; dx++)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != raio) continue;
            int x = canto.X + dx, z = canto.Z + dz;
            if (x < 0 || z < 0 || x >= _navegacao.Mundo.Largura || z >= _navegacao.Mundo.Profundidade) continue;
            var lugar = new Celula(x, _navegacao.Mundo.AlturaDoChao(x, z), z);
            if (Colocar(new Posto(modelo.Id, modelo.Tipo, lugar) { Gerado = modelo.Gerado, SemCristal = modelo.SemCristal }) is { } posto) return posto;
        }
        return null;
    }

    private void Gerar()
    {
        foreach (var posto in _postos)
        {
            if (posto.Tipo.Gera is not { } gera || posto.SemCristal || !posto.Saidas.Any(c => Cabe(c, gera.Item))) continue;
            posto.Gerado += DuracaoDoTick;
            if (posto.Gerado < gera.Segundos) continue;
            posto.Gerado = 0f;
            CriarItem(gera.Item, posto.Saidas.First(c => Cabe(c, gera.Item)));
        }

        // O chão do Coração cedeu: ele se assenta no lugar firme mais próximo.
        if (_semChao.Count == 0 || _tick % TicksPorSegundo != 0) return;
        for (var i = _semChao.Count - 1; i >= 0; i--)
        {
            var perdido = _semChao[i];
            if (ColocarPerto(() => perdido, perdido.Canto) is not null) _semChao.RemoveAt(i);
        }
    }

    /// <summary>Precisa de cama livre, contando quem já está sendo moldado, e de comida que sobre para todos.</summary>
    private Motivo ImpedimentoDoNascimento(Posto posto)
    {
        var chegando = _nascimentos.Count;
        foreach (var t in _tarefas)
            if (t is { Ativa: true, Posto: { Pronto: true, Tipo.Receita.Nasce: true } outro } && outro != posto) chegando++;
        if (_gelmos.Count + chegando >= Camas) return Motivo.FaltaCama;

        var gasto = 0;
        foreach (var (tipo, quantos) in posto.Receita.Entra)
            if (_tiposDeItem![tipo].Alimento > 0f) gasto += quantos;
        // Pelo menos uma porção para cada um, já com o novo.
        return Comida < gasto + _gelmos.Count + chegando + 1 ? Motivo.PoucaComida : Motivo.Nenhum;
    }

    /// <summary>Forja que não vai trabalhar agora não prende a batata: ela pode ser comida ou levada.</summary>
    private bool EmForjaParada(Celula c) =>
        _lugares.TryGetValue(c, out var lugar) && lugar is { Entrada: true, Posto.Impedimento: not Motivo.Nenhum };

    private bool SobPostoFixo(Celula c) =>
        _lugares.ContainsKey(c with { Y = c.Y + 1 }) && _postos.Exists(p => p.Tipo.Fixo && p.Celulas().Any(l => l.Celula == c with { Y = c.Y + 1 }));

    // Fora do laço dos Gelmos, que não pode ganhar gente no meio.
    private void Nascer()
    {
        foreach (var lugar in _nascimentos)
        {
            var gelmo = CriarGelmo(NomeNovo(), lugar);
            gelmo.Saciedade = SaciedadeAoNascer;
            GelmoNasceu?.Invoke(gelmo);
        }
        _nascimentos.Clear();
    }

    private string NomeNovo()
    {
        for (var volta = 1; ; volta++)
            foreach (var nome in NomesDeNascidos)
            {
                var completo = volta == 1 ? nome : $"{nome} {volta}";
                if (!_gelmos.Exists(g => g.Nome == completo)) return completo;
            }
    }
}
