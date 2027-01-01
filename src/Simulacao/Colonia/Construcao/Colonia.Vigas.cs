using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

// Vigas: atravessam o vão em linha reta, de um apoio ao outro. A regra de apoio fica em Estabilidade.cs.
public sealed partial class Colonia
{
    private static readonly (int X, int Z)[] Rumos = [(0, 1), (-1, 0), (0, -1), (1, 0)];

    /// <summary>
    /// Uma viga para cada célula do arrasto ao longo da parede, cada uma com o comprimento do seu vão. O sentido é o da
    /// face apontada; sem ele (apontando por cima), vale o do menor vão que tenha apoio atrás e na frente.
    /// As que não dão ficam em Recusadas; o plano só tem motivo se nenhuma der.
    /// </summary>
    public PlanoDePecas PlanejarVigas(string familia, Celula inicio, Celula fim, (int X, int Z)? sentido)
    {
        var maximo = _catalogos!.Formas.Todas.Values.Count(f => f.Viga == familia);
        int Vao((int X, int Z) r) => UmaViga(familia, inicio, r, maximo) is { Motivo: Motivo.Nenhum, Viga: { } v } ? v.Celulas.Count : int.MaxValue;
        var (dx, dz) = sentido ?? Rumos.MinBy(Vao);
        // Apontando por cima e sem vão que sirva, não há o que desenhar.
        if (sentido is null && Vao((dx, dz)) == int.MaxValue) return new PlanoDePecas([], [], Motivo.VigaSemApoio, []);
        var (ax, az) = (Math.Abs(dz), Math.Abs(dx));
        var quantas = (fim.X - inicio.X) * ax + (fim.Z - inicio.Z) * az;
        var passo = Math.Sign(quantas);

        var (boas, recusadas, motivo) = (new List<Peca>(), new List<Peca>(), Motivo.Nenhum);
        for (var i = 0; i <= Math.Min(Math.Abs(quantas), LadoMaximoDoPlano - 1); i++)
        {
            var c = new Celula(inicio.X + ax * passo * i, inicio.Y, inicio.Z + az * passo * i);
            var (viga, por) = UmaViga(familia, c, (dx, dz), maximo);
            if (por == Motivo.Nenhum) boas.Add(viga!);
            else
            {
                if (viga is not null) recusadas.Add(viga);
                if (motivo == Motivo.Nenhum) motivo = por;
            }
        }
        return new PlanoDePecas(boas, [], boas.Count > 0 ? Motivo.Nenhum : motivo, recusadas);
    }

    /// <summary>Anda do começo até o primeiro bloco, feito ou marcado. A viga recusada serve para o desenho vermelho.</summary>
    private (Peca? Viga, Motivo Motivo) UmaViga(string familia, Celula c, (int X, int Z) rumo, int maximo)
    {
        bool Livre(Celula onde) => Mundo.Contem(onde.X, onde.Y, onde.Z) && !_navegacao.Cheio(onde.X, onde.Y, onde.Z) && ConstruirEm(onde) is null;

        var vao = 0;
        while (vao <= maximo && Livre(new Celula(c.X + rumo.X * vao, c.Y, c.Z + rumo.Z * vao))) vao++;
        if (vao == 0) return (null, Motivo.DestinoOcupado);
        var tipo = _catalogos!.Formas[$"{familia}_{Math.Min(vao, maximo)}"];
        var material = _catalogos.Blocos.IndiceDe(tipo.Material ?? PedraTalhada);
        var viga = new Peca(0, tipo, material, c, Array.IndexOf(Rumos, rumo));
        if (vao > maximo) return (viga, Motivo.VaoGrande);
        return (viga, ApoioPrevisto(viga) ? Conferir(viga) : Motivo.VigaSemApoio);
    }

    /// <summary>As duas pontas têm, ou vão ter quando o marcado ficar pronto, onde se apoiar?</summary>
    private bool ApoioPrevisto(Peca viga)
    {
        var (x, z) = viga.Eixo!.Value;
        return Ponta(viga.Celulas[0], -x, -z) && Ponta(viga.Celulas[^1], x, z);

        bool Ponta(Celula c, int dx, int dz) => c.Y == 0 || Apoia(c, 0, -1, 0) || Apoia(c, dx, 0, dz);

        bool Apoia(Celula c, int dx, int dy, int dz)
        {
            var v = new Celula(c.X + dx, c.Y + dy, c.Z + dz);
            if (!Mundo.Contem(v.X, v.Y, v.Z)) return false;
            var obra = ConstruirEm(v);
            if (obra is null && (!_navegacao.Cheio(v.X, v.Y, v.Z) || _estabilidade.Distancia(v.X, v.Y, v.Z) != 0)) return false;
            if ((obra?.Peca ?? Mundo.PecaEm(v))?.Eixo is not null) return false;
            return _estabilidade.Passagem(c.X, c.Y, c.Z, dx, dy, dz, viga, obra?.Peca) >= 0;
        }
    }
}
