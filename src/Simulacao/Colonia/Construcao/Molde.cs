namespace Simulacao.Colonia;

/// <summary>O desenho de uma escavação. Fica no setor dela mesmo depois de tudo cavado, para o jogador aumentar quando quiser.</summary>
public abstract record Molde;

/// <summary>
/// Um buraco aberto do chão até Menor.Y; Maior.Y é o chão mais alto que ele tinha. A escada desce pela borda de EscadaMenor a EscadaMaior,
/// a área do primeiro pedido, e Chao guarda como o terreno era ali: aprofundar continua a mesma escada.
/// </summary>
public sealed record Buraco(Celula Menor, Celula Maior, int Lado, Celula EscadaMenor, Celula EscadaMaior, IReadOnlyList<int> Chao) : Molde
{
    public bool Contem(int x, int z) => x >= Menor.X && x <= Maior.X && z >= Menor.Z && z <= Maior.Z;
}

/// <summary>
/// Um pedaço reto de túnel. Entrada é o meio do piso do primeiro bloco; Passo diz se ele desce (-1), segue reto (0) ou sobe (1).
/// Nas rampas, cada bloco de comprimento é um degrau.
/// </summary>
public readonly record struct Trecho(Celula Entrada, int Dx, int Dz, int Passo, int Comprimento)
{
    /// <summary>Onde começaria a continuação dele.</summary>
    public Celula Fim => Meio(Comprimento);
    public Celula Meio(int fatia) => new(Entrada.X + Dx * fatia, Entrada.Y + Passo * fatia, Entrada.Z + Dz * fatia);
}

public sealed record Tunel(int Largura, IReadOnlyList<Trecho> Trechos) : Molde
{
    /// <summary>Até onde um Gelmo alcança do chão: mais alto que isso pediria escada para cavar.</summary>
    public const int Altura = 3;
    public const int ComprimentoInicial = 2, PassoDePuxar = 4, ComprimentoMaximo = 60;
    public static readonly int[] Larguras = [3, 5];

    public int Raio => Largura / 2;
    public int Comprimento => Trechos.Sum(t => t.Comprimento);

    public static Tunel Novo(int largura, Celula entrada, int dx, int dz, int passo, int comprimento) => new(largura, [new(entrada, dx, dz, passo, comprimento)]);

    /// <summary>Nada continua este trecho: dá para puxar a ponta dele.</summary>
    public bool Ponta(int trecho)
    {
        var t = Trechos[trecho];
        return !Trechos.Any(o => o.Entrada == t.Fim && (o.Dx, o.Dz) == (t.Dx, t.Dz));
    }

    /// <summary>Estica a ponta. Se a inclinação muda, começa outro trecho dali.</summary>
    public Tunel Puxar(int trecho, int passo, int quanto)
    {
        if (quanto <= 0) return this;
        var t = Trechos[trecho];
        if (passo != t.Passo) return this with { Trechos = [.. Trechos, new(t.Fim, t.Dx, t.Dz, passo, Math.Min(quanto, ComprimentoMaximo))] };
        var novos = Trechos.ToArray();
        novos[trecho] = t with { Comprimento = Math.Min(t.Comprimento + quanto, ComprimentoMaximo) };
        return this with { Trechos = novos };
    }

    /// <summary>Os corredores retos em que cabe a boca de um ramal.</summary>
    public bool AceitaRamal(int trecho) => Trechos[trecho] is { Passo: 0 } t && t.Comprimento >= Largura;

    /// <summary>Por onde sai um ramal para o lado -1 ou 1, com o meio na fatia dada.</summary>
    public Trecho Ramal(int trecho, int lado, int fatia, int passo, int comprimento)
    {
        var t = Trechos[trecho];
        var (dx, dz) = (-t.Dz * lado, t.Dx * lado);
        var meio = t.Meio(Math.Clamp(fatia, Raio, t.Comprimento - 1 - Raio));
        return new(new(meio.X + dx * (Raio + 1), meio.Y, meio.Z + dz * (Raio + 1)), dx, dz, passo, comprimento);
    }

    /// <summary>
    /// Cada célula do túnel, com o trecho e a fatia de que faz parte. Com Rot, é um degrau que desce para esse lado; sem, é vão.
    /// </summary>
    public Dictionary<Celula, (int Trecho, int Fatia, int? Rot)> Celulas()
    {
        var celulas = new Dictionary<Celula, (int, int, int?)>();
        for (var n = 0; n < Trechos.Count; n++)
        {
            var t = Trechos[n];
            // O degrau olha para onde se desce.
            int? rot = t.Passo == 0 ? null : (t.Dx * -t.Passo, t.Dz * -t.Passo) switch { (0, -1) => 0, (1, 0) => 1, (0, 1) => 2, _ => 3 };
            for (var i = 0; i < t.Comprimento; i++)
            for (var s = -Raio; s <= Raio; s++)
            {
                var c = t.Meio(i);
                var piso = new Celula(c.X - t.Dz * s, c.Y + Math.Min(t.Passo, 0), c.Z + t.Dx * s);
                for (var y = 0; y < Altura + Math.Abs(t.Passo); y++) celulas.TryAdd(piso with { Y = piso.Y + y }, (n, i, y == 0 ? rot : null));
            }
        }
        return celulas;
    }
}
