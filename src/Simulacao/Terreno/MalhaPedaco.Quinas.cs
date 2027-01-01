using System.Numerics;
using System.Runtime.InteropServices;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Simulacao.Terreno;

// As peças que não são caixas (arco, escada, coluna, ameia, parapeito e mão-francesa) têm faces de todo formato.
// Aqui a malha descobre quais arestas delas são quinas vivas, para o visual desenhar nelas o chanfro e a lasca.
public sealed partial class MalhaPedaco
{
    /// <summary>Quantas quinas cada face consegue levar. As mais próximas dela têm preferência.</summary>
    public const int MaximoDeQuinas = 6;

    /// <summary>Até onde, em blocos, uma quina aparece na face: a maior lasca, com folga.</summary>
    private const float Alcance = 0.14f;
    private const float Folga = 0.001f;

    /// <summary>A tangente da metade do ângulo entre as duas faces: 1 é a quina reta; 0,414, a do fuste da coluna.</summary>
    private static readonly float[] Inclinacoes = [1f, 0.414f, 0.577f, 1.6f];

    /// <summary>
    /// Três por vértice, com duas quinas em cada: os números são as pontas da quina no plano da face (o mesmo de X e Y em
    /// NaPeca), empacotadas por <see cref="Empacotar"/>. Zero é nenhuma. Fica vazia se o pedaço não tem essas peças.
    /// </summary>
    public List<Vector4>[] Quinas { get; } = [[], [], []];

    private readonly record struct FaceDaPeca(int De, int Quantos, Vector3 Normal);
    /// <summary>Um pedaço desenhado de uma face: os vértices que ele ocupa na malha.</summary>
    private readonly record struct Recorte(int Face, int Vertice, int Quantos);
    private readonly record struct Quina(int Face, Vector3 A, Vector3 B, Vector3 Fora, int Inclinacao);

    private readonly List<Vector3> _pontos = [];
    private readonly List<FaceDaPeca> _faces = [];
    private readonly List<Recorte> _recortes = [];
    private readonly List<Quina> _quinas = [];
    private readonly List<float> _cortes = [];
    private readonly List<(float Distancia, int Quina)> _perto = [];
    private bool _recolhendo;
    private Vector3 _origem;
    private int _primeiroVertice;

    /// <summary>O que já foi achado para uma peça igual, com as mesmas faces à mostra: achar de novo custa meio milissegundo.</summary>
    private sealed record Pronta(Vector3[] Pontos, Vector4[] NaPeca, Vector4[][] Quinas);
    private readonly Dictionary<(TipoForma Forma, int Rot, bool Espelho, Celula Parte, int Faces), Pronta> _prontas = [];
    private const int MaximoDeProntas = 1024;

    private static bool TemQuinasProprias(Peca peca) => peca.Forma is { } f &&
        (f.Desenho is "canto_fora" or "canto_dentro" or "caracol" or "prisma" || f.Escada is not null || f.Coluna is not null || f.Ameia is not null || f.Parapeito is not null || f.MaoFrancesa is not null || f.Arco is not null);

    /// <summary>Nas peças de partes finas, como o degrau de 1/4 de bloco, o chanfro do bloco inteiro comeria a forma.</summary>
    private static float ChanfroDe(Peca peca) => peca.Forma.Escada is not null ? 0.55f
        : peca.Forma.Coluna is not null || peca.Forma.MaoFrancesa is not null ? 0.75f : 1f;

    private void ComecarQuinas(Vector3 origem)
    {
        _origem = origem;
        _primeiroVertice = Vertices.Count;
        _pontos.Clear();
        _faces.Clear();
        _recortes.Clear();
        _quinas.Clear();
        _recolhendo = true;
    }

    /// <summary>Os pontos ficam na medida da célula, para a mesma peça dar a mesma conta em qualquer lugar.</summary>
    private int GuardarFace(Vector3 normal, ReadOnlySpan<Vector3> pontos)
    {
        _faces.Add(new FaceDaPeca(_pontos.Count, pontos.Length, normal));
        foreach (var p in pontos) _pontos.Add(p);
        return _faces.Count - 1;
    }

    private ReadOnlySpan<Vector3> PontosDe(in FaceDaPeca face) => CollectionsMarshal.AsSpan(_pontos).Slice(face.De, face.Quantos);

    /// <summary>Os dois eixos da face. O terreno.gdshader repete esta conta.</summary>
    private static (Vector3 U, Vector3 V) EixosDaFace(Vector3 normal)
    {
        var u = Vector3.Normalize(MathF.Abs(normal.Y) > 0.9f ? Vector3.Cross(normal, Vector3.UnitZ) : Vector3.Cross(Vector3.UnitY, normal));
        return (u, Vector3.Cross(normal, u));
    }

    /// <summary>Com todas as faces da peça guardadas, acha as quinas e as entrega aos vértices. c é a célula desenhada.</summary>
    private void TerminarQuinas(Mundo mundo, Peca peca, Celula c)
    {
        _recolhendo = false;
        var faces = new HashCode();
        foreach (var p in _pontos) faces.Add(p);
        // Um vizinho só muda o resultado por esconder faces; as emendas com o resto da peça dependem só da forma e da parte.
        var chave = (peca.Forma, peca.Rot, peca.Espelho, new Celula(c.X - peca.Ancora.X, c.Y - peca.Ancora.Y, c.Z - peca.Ancora.Z), faces.ToHashCode());
        foreach (var lista in Quinas)
            while (lista.Count < _primeiroVertice) lista.Add(default);
        if (_prontas.TryGetValue(chave, out var pronta) && CollectionsMarshal.AsSpan(_pontos).SequenceEqual(pronta.Pontos))
        {
            for (var i = 0; i < pronta.NaPeca.Length; i++) NaPeca[_primeiroVertice + i] = pronta.NaPeca[i] with { W = _semente };
            for (var i = 0; i < Quinas.Length; i++) Quinas[i].AddRange(pronta.Quinas[i]);
            return;
        }

        foreach (var lista in Quinas)
            while (lista.Count < Vertices.Count) lista.Add(default);
        for (var i = 0; i < _faces.Count; i++) AcharQuinas(mundo, peca, new Vector3(c.X, c.Y, c.Z), i);
        JuntarSeguidas();
        foreach (var recorte in _recortes) Entregar(recorte, ChanfroDe(peca));

        if (_prontas.Count >= MaximoDeProntas) _prontas.Clear();
        var quantos = Vertices.Count - _primeiroVertice;
        _prontas[chave] = new Pronta([.. _pontos], [.. NaPeca.GetRange(_primeiroVertice, quantos)],
            [.. Quinas.Select(q => q.GetRange(_primeiroVertice, quantos).ToArray())]);
    }

    private void AcharQuinas(Mundo mundo, Peca peca, Vector3 noMundo, int indice)
    {
        var face = _faces[indice];
        var pontos = PontosDe(face);
        // A área com sinal diz para que lado os pontos giram, e daí qual lado da aresta é o de fora.
        var area = Vector3.Zero;
        for (var i = 1; i < pontos.Length - 1; i++) area += Vector3.Cross(pontos[i] - pontos[0], pontos[i + 1] - pontos[0]);
        var giro = Vector3.Dot(area, face.Normal) > 0f ? 1f : -1f;

        for (var i = 0; i < pontos.Length; i++)
        {
            Vector3 a = pontos[i], ab = pontos[(i + 1) % pontos.Length] - a;
            var comprido = ab.Length();
            if (comprido < Folga) continue;
            var fora = Vector3.Cross(ab, face.Normal) * (giro / comprido);

            // Onde outra face começa ou acaba no meio da aresta, ela pode mudar de quina para emenda.
            _cortes.Clear();
            _cortes.Add(0f);
            _cortes.Add(1f);
            foreach (var p in _pontos)
            {
                var t = Vector3.Dot(p - a, ab) / (comprido * comprido);
                if (t * comprido > Folga && (1f - t) * comprido > Folga && Vector3.Distance(p, a + ab * t) < Folga) _cortes.Add(t);
            }
            _cortes.Sort();
            for (var k = 1; k < _cortes.Count; k++)
            {
                if ((_cortes[k] - _cortes[k - 1]) * comprido < Folga) continue;
                var meio = a + ab * ((_cortes[k] + _cortes[k - 1]) / 2f);
                var inclinacao = InclinacaoDaQuina(mundo, peca, noMundo, indice, meio, fora);
                if (inclinacao >= 0) _quinas.Add(new Quina(indice, a + ab * _cortes[k - 1], a + ab * _cortes[k], fora, inclinacao));
            }
        }
    }

    /// <summary>Em que inclinação a quina se gasta, ou -1 se ali não há quina: emenda, canto para dentro ou faixa de uma curva.</summary>
    private int InclinacaoDaQuina(Mundo mundo, Peca peca, Vector3 noMundo, int indice, Vector3 meio, Vector3 fora)
    {
        var normal = _faces[indice].Normal;
        var achada = -1;
        var encontrou = false;
        for (var i = 0; i < _faces.Count; i++)
        {
            if (i == indice || !Contem(_faces[i], meio)) continue;
            var outra = _faces[i].Normal;
            var cosseno = Vector3.Dot(normal, outra);
            if (cosseno > 0.999f) return -1;
            encontrou = true;
            // Até 30 graus, as duas faces são faixas da mesma curva.
            if (Vector3.Dot(outra, fora) <= 0.01f || cosseno > 0.866f) continue;
            var tangente = MathF.Sqrt((1f - cosseno) / MathF.Max(1f + cosseno, 0.01f));
            achada = 0;
            for (var k = 1; k < Inclinacoes.Length; k++)
                if (MathF.Abs(Inclinacoes[k] - tangente) < MathF.Abs(Inclinacoes[achada] - tangente)) achada = k;
        }
        if (encontrou) return achada;
        // Ninguém do outro lado: a face vizinha está coberta. Se ali continua a mesma pedra, é emenda; senão, é junta com outra.
        var alem = meio + (fora - normal) * 0.05f + noMundo;
        return mundo.PecaEm(new Celula((int)MathF.Floor(alem.X), (int)MathF.Floor(alem.Y), (int)MathF.Floor(alem.Z))) == peca ? -1 : 0;
    }

    /// <summary>O ponto está nesta face, contando a beirada?</summary>
    private bool Contem(in FaceDaPeca face, Vector3 p)
    {
        var pontos = PontosDe(face);
        if (MathF.Abs(Vector3.Dot(p - pontos[0], face.Normal)) > Folga) return false;
        var (u, v) = EixosDaFace(face.Normal);
        var dentro = false;
        for (int i = 0, j = pontos.Length - 1; i < pontos.Length; j = i++)
        {
            if (Ate(p, pontos[j], pontos[i]) < Folga) return true;
            float ay = Vector3.Dot(pontos[i] - p, v), by = Vector3.Dot(pontos[j] - p, v);
            if (ay > 0f == by > 0f) continue;
            float ax = Vector3.Dot(pontos[i] - p, u), bx = Vector3.Dot(pontos[j] - p, u);
            if (ax - ay * (bx - ax) / (by - ay) > 0f) dentro = !dentro;
        }
        return dentro;
    }

    private static float Ate(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var t = Math.Clamp(Vector3.Dot(p - a, ab) / MathF.Max(ab.LengthSquared(), 1e-9f), 0f, 1f);
        return Vector3.Distance(p, a + ab * t);
    }

    /// <summary>Trechos da mesma quina viram um só: sobra lugar, e o chanfro não para no meio.</summary>
    private void JuntarSeguidas()
    {
        for (var i = 0; i < _quinas.Count; i++)
            for (var j = i + 1; j < _quinas.Count; j++)
            {
                Quina q = _quinas[i], r = _quinas[j];
                if (q.Inclinacao != r.Inclinacao || Vector3.Dot(q.Fora, r.Fora) < 0.999f || !NoMesmoPlano(q.Face, r.Face)) continue;
                Vector3 a, b;
                if (Vector3.Distance(q.B, r.A) < Folga) (a, b) = (q.A, r.B);
                else if (Vector3.Distance(q.A, r.B) < Folga) (a, b) = (r.A, q.B);
                else if (Vector3.Distance(q.A, r.A) < Folga) (a, b) = (q.B, r.B);
                else if (Vector3.Distance(q.B, r.B) < Folga) (a, b) = (q.A, r.A);
                else continue;
                _quinas[i] = q with { A = a, B = b };
                _quinas.RemoveAt(j);
                j = i;
            }
    }

    private bool NoMesmoPlano(int a, int b) => a == b || (Vector3.Dot(_faces[a].Normal, _faces[b].Normal) > 0.999f &&
        MathF.Abs(Vector3.Dot(_pontos[_faces[a].De] - _pontos[_faces[b].De], _faces[a].Normal)) < Folga);

    private void Entregar(in Recorte recorte, float chanfro)
    {
        Span<Vector3> vertices = stackalloc Vector3[recorte.Quantos];
        for (var i = 0; i < vertices.Length; i++) vertices[i] = Vertices[recorte.Vertice + i] - _origem;
        _perto.Clear();
        for (var i = 0; i < _quinas.Count; i++)
        {
            var q = _quinas[i];
            if (!NoMesmoPlano(q.Face, recorte.Face)) continue;
            var distancia = float.MaxValue;
            for (int k = 0, antes = vertices.Length - 1; k < vertices.Length; antes = k++)
                distancia = MathF.Min(distancia, MathF.Min(Ate(vertices[k], q.A, q.B), MathF.Min(Ate(q.A, vertices[antes], vertices[k]), Ate(q.B, vertices[antes], vertices[k]))));
            if (distancia < Alcance) _perto.Add((distancia, i));
        }
        _perto.Sort();
        var quantas = Math.Min(_perto.Count, MaximoDeQuinas);

        // O zero do plano fica no canto de tudo que será empacotado, que assim nunca é negativo.
        var (u, v) = EixosDaFace(_faces[recorte.Face].Normal);
        var canto = new Vector2(float.MaxValue);
        Vector2 NoPlano(Vector3 p) => new(Vector3.Dot(p, u), Vector3.Dot(p, v));
        foreach (var p in vertices) canto = Vector2.Min(canto, NoPlano(p));
        for (var i = 0; i < quantas; i++) canto = Vector2.Min(canto, Vector2.Min(NoPlano(_quinas[_perto[i].Quina].A), NoPlano(_quinas[_perto[i].Quina].B)));

        Span<float> numeros = stackalloc float[MaximoDeQuinas * 2];
        numeros.Clear();
        for (var i = 0; i < quantas; i++)
        {
            var q = _quinas[_perto[i].Quina];
            Vector2 a = NoPlano(q.A) - canto, b = NoPlano(q.B) - canto, ab = b - a;
            // De a para b, a pedra fica à esquerda: o visual tira daí o lado de fora.
            if (ab.Y * Vector3.Dot(q.Fora, u) - ab.X * Vector3.Dot(q.Fora, v) < 0f) (a, b) = (b, a);
            numeros[i * 2] = Empacotar(a, (q.Inclinacao & 1) != 0);
            numeros[i * 2 + 1] = Empacotar(b, (q.Inclinacao & 2) != 0);
        }

        for (var k = 0; k < vertices.Length; k++)
        {
            var p = NoPlano(vertices[k]) - canto;
            NaPeca[recorte.Vertice + k] = new Vector4(p.X, p.Y, -chanfro, _semente);
            for (var i = 0; i < Quinas.Length; i++) Quinas[i][recorte.Vertice + k] = new Vector4(numeros.Slice(i * 4, 4));
        }
    }

    /// <summary>Um ponto de 0 a 4 blocos, com 1/1024 de precisão, num número só que o float guarda exato. O sinal leva mais um dado.</summary>
    private static float Empacotar(Vector2 p, bool negativo)
    {
        var n = Math.Clamp((int)MathF.Round(p.X * 1024f), 0, 4095) * 4096 + Math.Clamp((int)MathF.Round(p.Y * 1024f), 0, 4095) + 1;
        return negativo ? -n : n;
    }

    /// <summary>O contrário de <see cref="Empacotar"/>: a conta que o shader faz.</summary>
    public static Vector2 Desempacotar(float numero)
    {
        var n = (int)MathF.Abs(numero) - 1;
        return new Vector2(n / 4096, n % 4096) / 1024f;
    }
}
