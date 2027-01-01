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

    /// <summary>Quantos blocos de material solta ao bater. Numa peça, uma célula solta tudo e as outras, nada.</summary>
    internal int Material { get; init; } = 1;

    /// <summary>Quanto já caiu, em blocos.</summary>
    public float Tombo { get; internal set; }
}

// Desabamento: o que perde o apoio cai e vira material no chão.
public sealed partial class Colonia
{
    private const float Gravidade = 14f;
    private const float TomboQueAtordoa = 3f;
    private const double DuracaoDaTontura = 2.5;

    // O inimigo se fere: por bloco de tombo, a partir deste tanto, e por cubo que cai em cima dele.
    private const float TomboQueFere = 2f;
    private const float DanoPorBlocoDeTombo = 10f;
    private const float DanoDoBlocoQueCai = 15f;

    // Um desabamento enorme se espalha por alguns ticks em vez de travar um quadro.
    private const int BlocosQueSeSoltamPorTick = 48;

    private readonly Estabilidade _estabilidade;
    private readonly List<Queda> _quedas = [];
    private readonly List<(int X, int Y, int Z)> _aSoltar = [];
    private readonly Queue<Celula> _semBase = [];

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
            if (queda.Material > 0) SoltarMaterial(queda.Bloco, lugar, queda.Material);
            foreach (var gelmo in _gelmos)
                if (gelmo.Celula.X == lugar.X && gelmo.Celula.Z == lugar.Z && Math.Abs(gelmo.Celula.Y - lugar.Y) <= 1) Atordoar(gelmo);
            for (var o = _ocos.Count - 1; o >= 0; o--)
                if (Embaixo(_ocos[o], lugar, queda)) Ferir(_ocos[o], DanoDoBlocoQueCai);
        }

        if (_estabilidade.Soltos.Count == 0) return;
        _aSoltar.Clear();
        _aSoltar.AddRange(_estabilidade.Soltos);
        // De baixo para cima, para uma torre não atravessar a si mesma.
        _aSoltar.Sort((a, b) => (a.Y, a.Z, a.X).CompareTo((b.Y, b.Z, b.X)));
        for (var i = 0; i < Math.Min(_aSoltar.Count, BlocosQueSeSoltamPorTick); i++) SoltarBloco(_aSoltar[i]);
    }

    private static bool Embaixo(Oco oco, Celula lugar, Queda queda)
    {
        // A pedra que estava debaixo dos pés dele cai antes, e não na cabeça.
        if (oco.InicioDaQueda is { } inicio && queda.Altura + queda.Tombo < inicio - 0.5f) return false;
        var (perto, folga) = (lugar.Centro - oco.Posicao, 0.5f * Math.Max(1, oco.Tipo.Corpo));
        return Math.Abs(perto.X) < folga && Math.Abs(perto.Z) < folga && lugar.Y >= oco.Celula.Y - 1 && lugar.Y < oco.Posicao.Y + oco.Tipo.Altura;
    }

    /// <summary>Guarda o que ficou sem o bloco de baixo. A conferência espera o fim do tick, quando o mapa já está completo.</summary>
    private void PerderBase(int x, int y, int z)
    {
        var (debaixo, acima) = (new Celula(x, y, z), new Celula(x, y + 1, z));
        if (_navegacao.Cheio(x, y, z) || !Construido(acima)) return;
        // Uma escada que sai não segurava nada em cima.
        if (Mundo.Saindo is { } saiu && !saiu.FechaPara(debaixo, 0, 1, 0)) return;
        if (Mundo.PecaEm(acima)?.FechaPara(acima, 0, -1, 0) != false) _semBase.Enqueue(acima);
    }

    /// <summary>
    /// A pedra construída que perde o último apoio de baixo cai, mesmo com vizinhos dos lados. Encaixada sobre duas, ela só
    /// cai quando as duas se vão. O que já nasceu em balanço, preso só de lado, segue a regra da Estabilidade.
    /// </summary>
    private void SoltarSemBase()
    {
        // Cada pedra que sai põe na fila a que estava em cima dela.
        while (_semBase.TryDequeue(out var c))
            // A viga não depende do que tem embaixo do meio dela: quem decide é a Estabilidade.
            if (Construido(c) && Mundo.PecaEm(c) is not { Presa: not null } and not { Eixo: not null } && !TemBase(c)) SoltarBloco((c.X, c.Y, c.Z));
    }

    private bool TemBase(Celula c)
    {
        var partes = Conjunto(c);
        foreach (var p in partes)
        {
            if (p.Y == 0) return true;
            var baixo = p with { Y = p.Y - 1 };
            if (!partes.Contains(baixo) && _navegacao.Cheio(baixo.X, baixo.Y, baixo.Z) && _estabilidade.Passagem(p.X, p.Y, p.Z, 0, -1, 0, null, null) == 0) return true;
        }
        return false;
    }

    private void SoltarBloco((int X, int Y, int Z) p)
    {
        var c = new Celula(p.X, p.Y, p.Z);
        var bloco = Mundo.Obter(c.X, c.Y, c.Z);
        // Já caiu neste tick, junto com o resto da peça.
        if (bloco == Conteudo.CatalogoBlocos.Ar) return;

        // O bloco marcado para cavar já saiu do lugar: a ordem está cumprida.
        if (CavarEm(c) is { } cavar) Encerrar(cavar);
        var partes = Conjunto(c);
        foreach (var parte in partes)
        {
            var acima = parte with { Y = parte.Y + 1 };
            if (_obras.GetValueOrDefault(acima) is { Tipo: TipoTarefa.Coletar } coletar) Encerrar(coletar);
            ColherPlanta(acima);
        }

        var material = 1;
        if (Mundo.PecaEm(c) is { } peca)
        {
            material = peca.Forma.Custo;
            Mundo.Tirar(peca);
        }
        else Mundo.Definir(c.X, c.Y, c.Z, Conteudo.CatalogoBlocos.Ar);
        foreach (var parte in partes)
        {
            _quedas.Add(new Queda { Id = _proximoId++, Bloco = bloco, X = parte.X, Z = parte.Z, Altura = parte.Y, AlturaAnterior = parte.Y, Material = material });
            material = 0;
        }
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

    private void SoltarMaterial(byte bloco, Celula lugar, int blocos = 1)
    {
        if (_blocos?[bloco] is not { Solta: { } solto } tipo) return;
        var total = _sobraDaQueda.GetValueOrDefault(tipo.Id) + tipo.Quantidade * blocos;
        _sobraDaQueda[tipo.Id] = total - MathF.Floor(total);
        if (total >= 1f) Render(solto, lugar, (int)total);
    }

    /// <summary>Leva quem perdeu o chão até o novo lugar. Devolve true enquanto estiver no ar.</summary>
    private bool CairGelmo(Gelmo gelmo)
    {
        if (!gelmo.Caindo) return false;
        gelmo.VelocidadeDeQueda += Gravidade * DuracaoDoTick;
        var altura = gelmo.Posicao.Y - gelmo.VelocidadeDeQueda * DuracaoDoTick;
        gelmo.Caindo = altura > gelmo.Celula.Y;
        gelmo.Posicao = gelmo.Celula.Centro with { Y = Math.Max(altura, gelmo.Celula.Y) };
        if (!gelmo.Caindo && gelmo.InicioDaQueda - gelmo.Celula.Y >= TomboQueAtordoa) Atordoar(gelmo);
        if (gelmo.Tarefa is not null) RegistrarProgresso(gelmo);
        return true;
    }

    /// <summary>O inimigo que perdeu o chão cai com o mesmo peso dos Gelmos, e se fere no fim. Devolve true enquanto estiver no ar.</summary>
    private bool CairOco(Oco oco)
    {
        if (oco.InicioDaQueda is not { } inicio) return false;
        oco.VelocidadeDeQueda += Gravidade * DuracaoDoTick;
        var altura = Math.Max(oco.Celula.Y, oco.Posicao.Y - oco.VelocidadeDeQueda * DuracaoDoTick);
        // Quem estava entre duas células escorrega para o meio da que ficou.
        oco.Posicao = Vector3.Lerp(oco.Posicao, oco.Celula.Centro, 0.2f) with { Y = altura };
        if (altura > oco.Celula.Y) return true;
        (oco.InicioDaQueda, oco.VelocidadeDeQueda) = (null, 0f);
        if (inicio - altura >= TomboQueFere) Ferir(oco, DanoPorBlocoDeTombo * (inicio - altura));
        return true;
    }

    private void Atordoar(Gelmo gelmo) => (gelmo.Tonto, gelmo.TontoAte) = (true, Agora + DuracaoDaTontura);

    /// <summary>Devolve true enquanto o Gelmo estiver tonto. A tarefa e a carga continuam com ele.</summary>
    private bool Recuperar(Gelmo gelmo)
    {
        if (!gelmo.Tonto) return false;
        gelmo.Tonto = Agora < gelmo.TontoAte;
        if (gelmo.Tarefa is not null) RegistrarProgresso(gelmo);
        return gelmo.Tonto;
    }

    /// <summary>A obra ainda sem apoio passará a ter quando os blocos marcados em volta ficarem prontos?</summary>
    private bool TeraApoio(Celula obra)
    {
        var melhores = new Dictionary<Celula, int> { [obra] = 0 };
        var pilha = new Stack<Celula>([obra]);
        while (pilha.TryPop(out var c))
        {
            var gasto = melhores[c];
            if (Planejada(c) is { Eixo: not null } viga && ApoioPrevisto(viga)) return true;
            if (_estabilidade.Distancia(c.X, c.Y, c.Z) + gasto <= Estabilidade.Alcance || c.Y == 0) return true;
            Visitar(c, 0, -1, 0, gasto);
            if (gasto == Estabilidade.Alcance) continue;
            Visitar(c, 1, 0, 0, gasto);
            Visitar(c, -1, 0, 0, gasto);
            Visitar(c, 0, 0, 1, gasto);
            Visitar(c, 0, 0, -1, gasto);
        }
        return false;

        // A peça marcada ainda não está no mapa, mas o apoio já segue as faces dela.
        Peca? Planejada(Celula c) => _obras.GetValueOrDefault(c) is { Tipo: TipoTarefa.Construir, Peca: { } peca } ? peca : null;

        void Visitar(Celula de, int dx, int dy, int dz, int gasto)
        {
            var c = new Celula(de.X + dx, de.Y + dy, de.Z + dz);
            var custo = _estabilidade.Passagem(de.X, de.Y, de.Z, dx, dy, dz, Planejada(de), Planejada(c));
            if (custo < 0) return;
            gasto += custo;
            if (gasto > Estabilidade.Alcance) return;
            if (melhores.TryGetValue(c, out var antes) && antes <= gasto) return;
            if (!_navegacao.Cheio(c.X, c.Y, c.Z) && _obras.GetValueOrDefault(c)?.Tipo != TipoTarefa.Construir) return;
            melhores[c] = gasto;
            pilha.Push(c);
        }
    }
}
