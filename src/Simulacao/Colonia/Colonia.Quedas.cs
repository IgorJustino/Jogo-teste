using System.Numerics;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>Bloco que perdeu o apoio e está no ar.</summary>
public sealed class Queda
{
    public required int Id { get; init; }
    public required byte Bloco { get; init; }
    public required int X { get; init; }
    public required int Z { get; init; }

    /// <summary>Altura da base do bloco.</summary>
    public float Altura { get; internal set; }
    public float AlturaAnterior { get; internal set; }
    internal float Velocidade { get; set; }

    /// <summary>Quanto já caiu, em blocos.</summary>
    public float Tombo { get; internal set; }
}

// Desabamento: o que perde o apoio cai e vira material no chão.
public sealed partial class Colonia
{
    private const float Gravidade = 14f;

    // Um desabamento enorme se espalha por alguns ticks em vez de travar um quadro.
    private const int BlocosQueSeSoltamPorTick = 48;

    private readonly Estabilidade _estabilidade;
    private readonly List<Queda> _quedas = [];
    private readonly List<(int X, int Y, int Z)> _aSoltar = [];

    public IReadOnlyList<Queda> Quedas => _quedas;

    /// <summary>Um bloco em queda bateu no chão neste ponto.</summary>
    public event Action<Vector3>? BlocoCaiu;

    private void Desabar()
    {
        for (var i = _quedas.Count - 1; i >= 0; i--)
        {
            var queda = _quedas[i];
            if (!Cair(queda)) continue;
            _quedas.RemoveAt(i);
            var lugar = new Celula(queda.X, (int)queda.Altura, queda.Z);
            BlocoCaiu?.Invoke(lugar.Centro);
            SoltarMaterial(queda.Bloco, lugar);
        }

        if (_estabilidade.Soltos.Count == 0) return;
        _aSoltar.Clear();
        _aSoltar.AddRange(_estabilidade.Soltos);
        // De baixo para cima, para uma torre não atravessar a si mesma.
        _aSoltar.Sort((a, b) => (a.Y, a.Z, a.X).CompareTo((b.Y, b.Z, b.X)));
        for (var i = 0; i < Math.Min(_aSoltar.Count, BlocosQueSeSoltamPorTick); i++) SoltarBloco(_aSoltar[i]);
    }

    private void SoltarBloco((int X, int Y, int Z) p)
    {
        var c = new Celula(p.X, p.Y, p.Z);
        var bloco = _navegacao.Mundo.Obter(c.X, c.Y, c.Z);

        // O bloco marcado para cavar já saiu do lugar: a ordem está cumprida.
        if (_obras.GetValueOrDefault(c) is { Tipo: TipoTarefa.Cavar } cavar) Encerrar(cavar);
        var acima = c with { Y = c.Y + 1 };
        if (_obras.GetValueOrDefault(acima) is { Tipo: TipoTarefa.Minerar } minerar) Encerrar(minerar);
        var rocha = _plantas.TryGetValue(acima, out var planta) && planta.Tipo == "base:rocha" ? planta : (Planta?)null;
        TirarPlanta(acima);

        _navegacao.Mundo.Definir(c.X, c.Y, c.Z, Conteudo.CatalogoBlocos.Ar);
        _quedas.Add(new Queda { Id = _proximoId++, Bloco = bloco, X = c.X, Z = c.Z, Altura = c.Y, AlturaAnterior = c.Y });
        if (rocha is { } r) CriarItem(Cascalho, c, CascalhosDaRocha(r), true);
    }

    /// <summary>Avança a queda um tick. Devolve true quando bate no chão.</summary>
    private bool Cair(Queda queda)
    {
        queda.AlturaAnterior = queda.Altura;
        queda.Velocidade += Gravidade * DuracaoDoTick;
        var destino = queda.Altura - queda.Velocidade * DuracaoDoTick;
        for (var y = (int)MathF.Ceiling(queda.Altura) - 1; y >= MathF.Floor(destino); y--)
        {
            if (y >= 0 && !_navegacao.Cheio(queda.X, y, queda.Z)) continue;
            queda.Altura = y + 1;
            return true;
        }
        queda.Tombo += queda.Altura - destino;
        queda.Altura = destino;
        return false;
    }

    private void SoltarMaterial(byte bloco, Celula lugar)
    {
        if (_blocos?[bloco] is not { Solta: { } solto } tipo) return;
        var total = _sobraDaQueda.GetValueOrDefault(tipo.Id) + tipo.Quantidade;
        _sobraDaQueda[tipo.Id] = total - MathF.Floor(total);
        if (total >= 1f) CriarItem(solto, lugar, (int)total, true);
    }

    /// <summary>Leva quem perdeu o chão até o novo lugar. Devolve true enquanto estiver no ar.</summary>
    private bool CairMusgo(Musgo musgo)
    {
        if (!musgo.Caindo) return false;
        musgo.VelocidadeDeQueda += Gravidade * DuracaoDoTick;
        var altura = musgo.Posicao.Y - musgo.VelocidadeDeQueda * DuracaoDoTick;
        musgo.Caindo = altura > musgo.Celula.Y;
        musgo.Posicao = musgo.Celula.Centro with { Y = Math.Max(altura, musgo.Celula.Y) };
        if (musgo.Tarefa is not null) RegistrarProgresso(musgo);
        return true;
    }

    /// <summary>O estrado que perde o chão se desfaz; o que estava nele fica solto por perto.</summary>
    private void DesfazerEstradoSobre(int x, int y, int z)
    {
        var lugar = new Celula(x, y + 1, z);
        if (!_lugares.ContainsKey(lugar) || _navegacao.Cheio(x, y, z)) return;
        var estrado = _estrados.Find(e => e.LugaresDeCascalho.Contains(lugar) || e.LugaresDeBloco.Contains(lugar))!;
        _estrados.Remove(estrado);
        foreach (var c in (Celula[])[.. estrado.LugaresDeCascalho, .. estrado.LugaresDeBloco])
        {
            _lugares.Remove(c);
            for (var i = _tarefas.Count - 1; i >= 0; i--)
                if (_tarefas[i] is { Automatica: true, Estado: not EstadoTarefa.Concluida } t && t.Destino == c) Cancelar(t);
        }
    }

    /// <summary>A obra ainda sem apoio passará a ter quando os blocos marcados em volta ficarem prontos?</summary>
    private bool TeraApoio(Celula obra)
    {
        var melhores = new Dictionary<Celula, int> { [obra] = 0 };
        var pilha = new Stack<Celula>([obra]);
        while (pilha.TryPop(out var c))
        {
            var gasto = melhores[c];
            if (_estabilidade.Distancia(c.X, c.Y, c.Z) + gasto <= Estabilidade.Alcance || c.Y == 0) return true;
            Visitar(c with { Y = c.Y - 1 }, gasto);
            if (gasto == Estabilidade.Alcance) continue;
            Visitar(c with { X = c.X + 1 }, gasto + 1);
            Visitar(c with { X = c.X - 1 }, gasto + 1);
            Visitar(c with { Z = c.Z + 1 }, gasto + 1);
            Visitar(c with { Z = c.Z - 1 }, gasto + 1);
        }
        return false;

        void Visitar(Celula c, int gasto)
        {
            if (melhores.TryGetValue(c, out var antes) && antes <= gasto) return;
            if (!_navegacao.Cheio(c.X, c.Y, c.Z) && _obras.GetValueOrDefault(c)?.Tipo != TipoTarefa.Construir) return;
            melhores[c] = gasto;
            pilha.Push(c);
        }
    }
}
