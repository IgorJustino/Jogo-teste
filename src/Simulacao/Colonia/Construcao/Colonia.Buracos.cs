using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>
/// Um buraco a cavar: do chão até a altura Fundo, com uma escada de terra encostada na borda. Cavar são os blocos que saem;
/// Escada, os que viram degrau, com a rotação; Apoio, os que ficam embaixo dela. Lado é por onde a escada começa, ou -1 sem ela.
/// </summary>
public sealed record PlanoDeBuraco(Celula Menor, Celula Maior, IReadOnlyList<Celula> Cavar, IReadOnlyList<(Celula Lugar, int Rot)> Escada,
    IReadOnlyList<Celula> Apoio, int Lado, Motivo Motivo, Buraco Molde)
{
    /// <summary>Altura do piso do buraco, onde pisam os pés.</summary>
    public int Fundo => Menor.Y;
    public int Blocos => Cavar.Count + Escada.Count;
}

// Buraco com escada: a área e a profundidade são do jogador, e a colônia deixa por onde descer e subir.
public sealed partial class Colonia
{
    /// <summary>De cada quina da área a escada pode descer para dois lados.</summary>
    public const int LadosDaEscada = 8;

    private const string FormaDaEscada = "base:escada", MaterialDaEscada = "base:terra";

    /// <summary>Blocos livres acima de um degrau: a altura de um Gelmo e mais um, para descer sem bater a cabeça.</summary>
    private const int VaoDaEscada = 3;

    /// <summary>
    /// Planeja o buraco sem marcar nada. Se a escada não cabe no lado pedido, vale o próximo em que ela cabe.
    /// Com o antigo, ele só cresce: a escada continua a mesma enquanto der, e o que o jogador construiu lá dentro fica.
    /// </summary>
    public PlanoDeBuraco PlanejarBuraco(Celula a, Celula b, int fundo, int lado, Buraco? antigo = null)
    {
        fundo = Math.Max(fundo, 1);
        int x0 = Math.Clamp(Math.Min(a.X, b.X), 0, Mundo.Largura - 1), x1 = Math.Clamp(Math.Max(a.X, b.X), 0, Mundo.Largura - 1);
        int z0 = Math.Clamp(Math.Min(a.Z, b.Z), 0, Mundo.Profundidade - 1), z1 = Math.Clamp(Math.Max(a.Z, b.Z), 0, Mundo.Profundidade - 1);
        HashSet<Celula> apoio = [], daAntiga = [];
        List<(Celula Lugar, int Rot)>? escada = null;
        var usado = -1;
        if (antigo is not null)
        {
            (x0, z0, x1, z1) = (Math.Min(x0, antigo.Menor.X), Math.Min(z0, antigo.Menor.Z), Math.Max(x1, antigo.Maior.X), Math.Max(z1, antigo.Maior.Z));
            fundo = Math.Min(fundo, antigo.Menor.Y);
            if (antigo.Lado >= 0)
            {
                // A que já existe, para saber o que era degrau e o que segurava os degraus.
                foreach (var (c, _) in Descer(antigo.Menor.Y) ?? []) daAntiga.Add(c);
                daAntiga.UnionWith(apoio);
                // Cavar a entrada dela, do lado de fora, a deixaria no ar.
                var (ex, ez) = EntradaDaEscada(antigo);
                if (ex < x0 || ex > x1 || ez < z0 || ez > z1) escada = Descer(fundo);
                if (escada?.TrueForAll(e => _navegacao.Cheio(e.Lugar.X, e.Lugar.Y, e.Lugar.Z)) == true) usado = antigo.Lado;
                else escada = null;
            }
        }
        var continua = escada is not null;
        for (var i = 0; i < LadosDaEscada && escada is null; i++)
        {
            usado = ((lado + i) % LadosDaEscada + LadosDaEscada) % LadosDaEscada;
            escada = DescerPelaBorda(x0, z0, x1, z1, fundo, usado, apoio);
            if (antigo is not null && escada?.Exists(e => Mundo.PecaEm(e.Lugar) is not null) == true) escada = null;
        }
        if (escada is null)
        {
            (usado, escada) = (-1, []);
            apoio.Clear();
        }

        var degraus = escada.Select(e => e.Lugar).ToHashSet();
        var cavar = new List<Celula>();
        var chaos = new List<int>();
        var topo = antigo?.Maior.Y ?? fundo;
        for (var z = z0; z <= z1; z++)
        for (var x = x0; x <= x1; x++)
        {
            var chao = Mundo.AlturaDoChao(x, z);
            chaos.Add(chao);
            var jaEra = antigo?.Contem(x, z) == true;
            if (!jaEra) topo = Math.Max(topo, chao);
            for (var y = chao - 1; y >= fundo; y--)
            {
                var c = new Celula(x, y, z);
                if (!_navegacao.Cheio(x, y, z) || degraus.Contains(c) || apoio.Contains(c)) continue;
                if (jaEra && y >= antigo!.Menor.Y && !daAntiga.Contains(c) && CavarEm(c) is null) continue;
                cavar.Add(c);
            }
        }
        var saem = cavar.Concat(degraus).ToHashSet();
        Celula menor = new(x0, fundo, z0), maior = new(x1, topo, z1);
        var molde = continua ? antigo! with { Menor = menor, Maior = maior } : new Buraco(menor, maior, usado, menor, maior, chaos);
        return new(menor, maior, cavar, escada, [.. apoio], usado, OcupadoPorPosto(saem.Contains) ? Motivo.DestinoOcupado : Motivo.Nenhum, molde);

        List<(Celula, int)>? Descer(int ate) => DescerPelaBorda(antigo!.EscadaMenor.X, antigo.EscadaMenor.Z, antigo.EscadaMaior.X, antigo.EscadaMaior.Z, ate, antigo.Lado, apoio, antigo);
    }

    private static (int X, int Z) EntradaDaEscada(Buraco b)
    {
        var (primeiroX, primeiroZ) = ((b.Lado / 2 & 1) == 0, (b.Lado / 2 & 2) == 0);
        int x = primeiroX ? b.EscadaMenor.X : b.EscadaMaior.X, z = primeiroZ ? b.EscadaMenor.Z : b.EscadaMaior.Z;
        return b.Lado % 2 == 0 ? (x + (primeiroX ? -1 : 1), z) : (x, z + (primeiroZ ? -1 : 1));
    }

    /// <summary>O próximo lado em que a escada cabe e fica diferente da atual.</summary>
    public int ProximoLado(PlanoDeBuraco plano)
    {
        for (var i = 1; i < LadosDaEscada; i++)
        {
            var lado = (plano.Lado + i) % LadosDaEscada;
            var outro = PlanejarBuraco(plano.Menor, plano.Maior, plano.Fundo, lado);
            if (outro.Lado == lado && !outro.Escada.SequenceEqual(plano.Escada)) return lado;
        }
        return plano.Lado;
    }

    /// <summary>
    /// Desce um bloco por degrau, encostada na borda e virando nas quinas, onde fica um patamar. Devolve null se não couber.
    /// Pares começam ao longo do x; ímpares, ao longo do z.
    /// </summary>
    private List<(Celula, int)>? DescerPelaBorda(int x0, int z0, int x1, int z1, int fundo, int lado, HashSet<Celula> apoio, Buraco? antigo = null)
    {
        apoio.Clear();
        var quina = lado / 2;
        int x = (quina & 1) == 0 ? x0 : x1, z = (quina & 2) == 0 ? z0 : z1;
        var (dx, dz) = lado % 2 == 0 ? (x == x0 ? 1 : -1, 0) : (0, z == z0 ? 1 : -1);
        // Num buraco já aberto, vale o terreno como era antes dele.
        int Chao(int a, int c) => antigo is null ? Mundo.AlturaDoChao(a, c) : antigo.Chao[a - x0 + (x1 - x0 + 1) * (c - z0)];
        bool Dentro(int a, int c) => a >= x0 && a <= x1 && c >= z0 && c <= z1;

        // Entra-se por fora da área, na altura do chão dali.
        if (!Mundo.Contem(x - dx, 0, z - dz)) return null;
        var nivel = Mundo.AlturaDoChao(x - dx, z - dz);
        if (nivel <= fundo || !_navegacao.PodeFicar(new(x - dx, nivel, z - dz))) return null;

        var degraus = new List<(Celula, int)>();
        // O bloco em que se pisa em cada coluna do caminho; uma escada funda dá mais de uma volta.
        var pisos = new Dictionary<(int X, int Z), List<int>>();
        var aposDegrau = false;
        while (nivel > fundo)
        {
            if (!Dentro(x, z)) return null;
            var chao = Chao(x, z);
            if (chao < nivel)
            {
                // Terreno em declive: um passo natural serve, mas não no pé de um degrau.
                if (aposDegrau || chao < nivel - 1 || chao <= fundo) return null;
                nivel = chao;
            }
            var piso = new Celula(x, nivel - 1, z);
            if (antigo is null && !_navegacao.Cheio(piso.X, piso.Y, piso.Z)) return null;
            if (!pisos.TryGetValue((x, z), out var daColuna)) pisos.Add((x, z), daColuna = []);
            // Área de 2 por 2 é só quina: daria voltas sem descer.
            if (daColuna.Contains(piso.Y)) return null;
            daColuna.Add(piso.Y);

            if (Dentro(x + dx, z + dz))
            {
                degraus.Add((piso, (dx, dz) switch { (0, -1) => 0, (1, 0) => 1, (0, 1) => 2, _ => 3 }));
                (nivel, aposDegrau) = (nivel - 1, true);
            }
            else
            {
                // Na quina, um patamar: a escada só se sobe de frente.
                apoio.Add(piso);
                aposDegrau = false;
                (dx, dz) = (dz, dx);
                if (!Dentro(x + dx, z + dz)) (dx, dz) = (-dx, -dz);
                if (!Dentro(x + dx, z + dz)) return null;
            }
            (x, z) = (x + dx, z + dz);
        }

        // Ao pé do último degrau, o piso do buraco; se for numa quina, ele segue pelo vizinho até o meio.
        foreach (var (px, pz) in ((int, int)[])[(x, z), (x + dz, z + dx), (x - dz, z - dx)])
            if (pisos.TryGetValue((px, pz), out var embaixo)) embaixo.Add(fundo - 1);
        foreach (var ((px, pz), daColuna) in pisos)
            for (var i = 0; i < daColuna.Count; i++)
            {
                if (daColuna[i] < fundo) continue;
                // O que há embaixo fica no lugar, segurando a escada, menos a passagem da volta de baixo.
                var ate = fundo;
                if (i + 1 < daColuna.Count)
                {
                    ate = daColuna[i + 1] + VaoDaEscada + 1;
                    if (ate >= daColuna[i]) return null;
                }
                for (var y = daColuna[i] - 1; y >= ate; y--) apoio.Add(new(px, y, pz));
            }
        return degraus;
    }

    /// <summary>
    /// Marca o buraco. O que cresce em cima dele é colhido antes, e o que segura a escada deixa de ser cavado.
    /// Sem setor, cria um para ele; com um, aumenta o que ele já tinha.
    /// </summary>
    public int PedirBuraco(PlanoDeBuraco plano, Setor? setor = null)
    {
        if (plano.Motivo != Motivo.Nenhum) return 0;
        return MarcarMolde(TipoSetor.Escavacao, "Buraco", plano.Molde, setor, () =>
        {
            foreach (var c in plano.Apoio)
                if (CavarEm(c) is { } antiga) Cancelar(antiga);
            foreach (var c in plano.Cavar)
            {
                PedirColeta(c with { Y = c.Y + 1 });
                if (PedirCavar(c) is null && CavarEm(c) is { } antiga) antiga.Degrau = null;
            }
            foreach (var (c, rot) in plano.Escada)
            {
                // O degrau que já está pronto fica.
                if (Mundo.PecaEm(c)?.Forma.Id == FormaDaEscada) continue;
                PedirColeta(c with { Y = c.Y + 1 });
                PedirCavar(c);
                if (CavarEm(c) is { } degrau) degrau.Degrau = rot;
            }
        });
    }

    /// <summary>O bloco do degrau, no lugar da ordem. Null se ela não deixa escada.</summary>
    public Peca? DegrauDe(Tarefa tarefa) => tarefa.Degrau is { } rot && _catalogos is not null ? NovoDegrau(tarefa.Destino, rot) : null;

    public Peca NovoDegrau(Celula lugar, int rot) => new(0, _catalogos!.Formas[FormaDaEscada], _blocos!.IndiceDe(MaterialDaEscada), lugar, rot);

    /// <summary>O bloco sai e, no lugar dele, fica um degrau de terra. O que ele soltou vai para cima do degrau ou para o lado.</summary>
    private void CavarDegrau(Tarefa tarefa, int rot)
    {
        var c = tarefa.Destino;
        var bloco = Mundo.Obter(c.X, c.Y, c.Z);
        var antiga = Mundo.PecaEm(c);
        Encerrar(tarefa);
        TirarPlanta(c with { Y = c.Y + 1 });
        if (antiga is null) Mundo.Definir(c.X, c.Y, c.Z, CatalogoBlocos.Ar);
        else Mundo.Tirar(antiga);
        Mundo.Colocar(new Peca(_proximoId++, _catalogos!.Formas[FormaDaEscada], _blocos!.IndiceDe(MaterialDaEscada), c, rot));
        SoltarMaterial(bloco, c with { Y = c.Y + 1 }, antiga?.Forma.Custo ?? 1);
    }
}
