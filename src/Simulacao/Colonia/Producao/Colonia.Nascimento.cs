using Simulacao.Conteudo;

namespace Simulacao.Colonia;

// O Coração, as camas e o nascimento no casulo.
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

    /// <summary>Um Gelmo acabou de sair do casulo.</summary>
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

    /// <summary>O que foi plantado cresce sozinho. O casulo só abre com cama livre: sem ela, espera fechado.</summary>
    private void CrescerCasulos()
    {
        var parada = ArvoreSemSemente();
        foreach (var posto in _postos)
        {
            if (posto.Crescido is not { } segundos || parada) continue;
            posto.Crescido = segundos = Math.Min(segundos + DuracaoDoTick, posto.Receita.Cresce);
            if (segundos < posto.Receita.Cresce || _gelmos.Count + _nascimentos.Count >= Camas) continue;
            posto.Crescido = null;
            posto.Impedimento = Motivo.Nenhum;
            _nascimentos.Add(LugarDeNascer(posto));
        }
    }

    private bool ArvoreSemSemente()
    {
        foreach (var posto in _postos)
            if (posto.SemCristal) return true;
        return false;
    }

    private static Celula LugarDeNascer(Posto posto) => posto.Entradas[posto.Entradas.Count / 2];

    /// <summary>O tipo de posto que falta por perto para marcar este aqui, e a distância, ou null se o lugar serve.</summary>
    public Proximidade? LongeDe(string tipo, Celula canto)
    {
        if (_catalogos!.Postos[tipo] is not { Perto: { } perto } novo) return null;
        // Blocos livres entre os dois, sem contar os que eles ocupam.
        static int Vao(int a, int ladoA, int b, int ladoB) => Math.Max(0, Math.Max(b - a - ladoA, a - b - ladoB));
        foreach (var p in _postos)
            if (p.Tipo.Id == perto.Posto && Math.Max(Vao(canto.X, novo.Largura, p.Canto.X, p.Largura), Vao(canto.Z, novo.Profundidade, p.Canto.Z, p.Profundidade)) <= perto.Distancia) return null;
        return perto;
    }

    /// <summary>Precisa caber no limite da árvore-mãe e de cama livre, contando quem já está crescendo ou sendo plantado, e de comida que sobre para todos.</summary>
    private Motivo ImpedimentoDoNascimento(Posto posto)
    {
        if (posto.Crescido is not null)
            return ArvoreSemSemente() ? Motivo.ArvoreSemSemente : posto.Crescimento < 1f ? Motivo.Crescendo : Motivo.FaltaCama;

        var chegando = _nascimentos.Count;
        foreach (var t in _tarefas)
            if (t is { Ativa: true, Posto: { Pronto: true, Tipo.Receita.Nasce: true } outro } && outro != posto) chegando++;
        foreach (var outro in _postos)
            if (outro.Crescido is not null) chegando++;
        if (_gelmos.Count + chegando >= LimiteDeGelmos) return Motivo.ArvorePequena;
        if (_gelmos.Count + chegando >= Camas) return Motivo.FaltaCama;

        var gasto = 0;
        foreach (var (tipo, quantos) in posto.Receita.Entra)
            if (_tiposDeItem![tipo].Alimento > 0f) gasto += quantos;
        // Pelo menos uma porção para cada um, já com o novo.
        return Comida < gasto + _gelmos.Count + chegando + 1 ? Motivo.PoucaComida : Motivo.Nenhum;
    }

    /// <summary>Casulo que não vai receber semente agora não prende a batata: ela pode ser comida ou levada.</summary>
    private bool EmCasuloParado(Celula c) =>
        _lugares.TryGetValue(c, out var lugar) && lugar is { Entrada: true, Posto: { Impedimento: not Motivo.Nenhum, Tipo.Cabe: null } };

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
