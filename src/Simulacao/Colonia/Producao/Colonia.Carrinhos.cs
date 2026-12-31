using System.Numerics;
using Simulacao.Conteudo;

namespace Simulacao.Colonia;

public enum EtapaDoCarrinho { Carregando, Indo, Descarregando, Voltando }

/// <summary>O carrinho de uma estação de carga. Anda numa linha de trilhos, empurrado por um Gelmo.</summary>
public sealed class Carrinho
{
    /// <summary>Do meio do carrinho até o Gelmo que o empurra, em blocos. Vale o mesmo em ferramentas/trilho.py (NO_CARRO).</summary>
    public const float DistanciaDoGelmo = 1.1375f;

    // O trajeto, com uma célula a mais em cada ponta: onde fica quem empurra.
    internal readonly List<Celula> _linha = [];
    internal readonly Dictionary<string, int> _carga = [];

    public EtapaDoCarrinho Etapa { get; internal set; }

    /// <summary>Quantos blocos já andou desde a parada da carga.</summary>
    public float Andado { get; internal set; }
    public float AndadoAntes { get; internal set; }

    /// <summary>Por que está parado, ou Nenhum.</summary>
    public Motivo Motivo { get; internal set; }

    /// <summary>Falta trilho, estação ou espaço: ninguém o empurra.</summary>
    internal bool SemRota { get; set; } = true;
    internal float Esperando { get; set; }

    public IReadOnlyDictionary<string, int> Carga => _carga;
    public int Total { get; internal set; }

    /// <summary>Já tem onde ficar. Sem trilho ao lado da estação, ele não aparece.</summary>
    public bool NoTrilho => _linha.Count > 0;
    public float Comprimento => _linha.Count - 3;
    public bool Movendo => Etapa is EtapaDoCarrinho.Indo or EtapaDoCarrinho.Voltando;
    internal int Rumo => Etapa == EtapaDoCarrinho.Voltando ? -1 : 1;

    public Celula Celula => CelulaEm(Andado);
    internal Celula AtrasDele => CelulaEm(Andado - Rumo * DistanciaDoGelmo);
    internal Celula CelulaEm(float andado) => _linha[Math.Clamp((int)MathF.Round(andado) + 1, 0, _linha.Count - 1)];

    /// <summary>O ponto do trilho a esta distância da parada da carga. Na curva faz o arco, e na subida acompanha a rampa.</summary>
    public Vector3 Ponto(float andado)
    {
        var u = andado + 1f;
        var i = Math.Clamp((int)MathF.Round(u), 0, _linha.Count - 1);
        var meio = _linha[i].Centro;
        var saida = i + 1 < _linha.Count ? Beira(_linha[i], _linha[i + 1]) : 2f * meio - Beira(_linha[i - 1], _linha[i]);
        var entrada = i > 0 ? Beira(_linha[i - 1], _linha[i]) : 2f * meio - saida;
        var t = u - i + 0.5f;
        var altura = float.Lerp(entrada.Y, saida.Y, t);
        var reto = new Vector2(entrada.X + saida.X - 2f * meio.X, entrada.Z + saida.Z - 2f * meio.Z).LengthSquared() < 0.01f;
        if (reto) return Vector3.Lerp(entrada, saida, t);
        var canto = entrada + saida - meio;
        var ponto = canto + (entrada - canto) * MathF.Cos(t * MathF.PI / 2f) + (saida - canto) * MathF.Sin(t * MathF.PI / 2f);
        return ponto with { Y = altura };

        // Entre dois blocos de alturas diferentes, o encontro fica no alto da rampa.
        static Vector3 Beira(Celula a, Celula b) => ((a.Centro + b.Centro) / 2f) with { Y = Math.Max(a.Y, b.Y) };
    }
}

// Carrinhos: a estação de carga enche, um Gelmo empurra pelo trilho e a de descarga esvazia nos armazéns em volta.
public sealed partial class Colonia
{
    private const float VelocidadeDoCarrinho = 1.8f;
    private const int TicksPorPunhado = 5, Punhado = 10;
    /// <summary>Com alguma carga e ninguém trazendo mais, parte depois deste tempo.</summary>
    private const float EsperaPorCarga = 15f;
    private const int AlcanceDaDescarga = 3;

    private readonly List<Celula> _rota = [];
    private readonly HashSet<Celula> _trilhosEmUso = [];

    // ---- Trajeto ----

    /// <summary>As duas células a que o trilho desta se liga, conforme a forma dela. Só valem ligações dos dois lados.</summary>
    private IEnumerable<Celula> LigadasA(Celula c)
    {
        foreach (var v in Aponta(c))
            if (Aponta(v).Contains(c)) yield return v;
    }

    private IEnumerable<Celula> Aponta(Celula c)
    {
        var (forma, giro) = FormaEm(c, NoTrilho);
        for (var ponta = 0; ponta < 2; ponta++)
        {
            var (x, z) = LadosDoTrilho[(giro + (ponta == 0 ? 0 : forma == FormaDoTrilho.Curva ? 1 : 2)) % 4];
            var lado = c with { X = c.X + x, Z = c.Z + z };
            var sobe = forma == FormaDoTrilho.Subida && ponta == 0;
            if (sobe && _trilhos.ContainsKey(lado with { Y = c.Y + 1 })) yield return lado with { Y = c.Y + 1 };
            else if (!sobe && _trilhos.ContainsKey(lado)) yield return lado;
            else if (!sobe && _trilhos.ContainsKey(lado with { Y = c.Y - 1 })) yield return lado with { Y = c.Y - 1 };
        }
    }

    /// <summary>A linha inteira de trilhos que passa por aqui, de uma ponta à outra.</summary>
    private List<Celula> LinhaDe(Celula c)
    {
        var linha = new List<Celula> { c };
        var vistos = new HashSet<Celula> { c };
        foreach (var lado in LigadasA(c).ToArray())
        {
            for (Celula? atual = lado; atual is { } a && vistos.Add(a);)
            {
                linha.Add(a);
                atual = null;
                foreach (var v in LigadasA(a))
                    if (!vistos.Contains(v)) atual = v;
            }
            linha.Reverse();
        }
        return linha;
    }

    private static bool Encosta(Posto posto, Celula c)
    {
        if (Math.Abs(c.Y - posto.Canto.Y) > 1) return false;
        var (x, z) = Longe(posto, c.X, c.Z);
        return x + z == 1;
    }

    /// <summary>Do bloco até a linha do meio da estação, no lado em que ele encosta.</summary>
    private static float DoMeio(Posto posto, Celula c)
    {
        var (x, z) = (Math.Abs(c.X + 0.5f - posto.Canto.X - posto.Largura / 2f), Math.Abs(c.Z + 0.5f - posto.Canto.Z - posto.Profundidade / 2f));
        return Longe(posto, c.X, c.Z).X > 0 ? z : x;
    }

    private static (int X, int Z) Longe(Posto posto, int x, int z) =>
        (Math.Max(0, Math.Max(posto.Canto.X - x, x - posto.Canto.X - posto.Largura + 1)), Math.Max(0, Math.Max(posto.Canto.Z - z, z - posto.Canto.Z - posto.Profundidade + 1)));

    /// <summary>Preenche _rota com a ligação mais curta até uma estação de descarga, parando perto do meio de cada uma, já com o lugar de quem empurra em cada ponta.</summary>
    private Motivo Tracar(Posto posto)
    {
        _rota.Clear();
        var motivo = Motivo.SemTrilho;
        var melhor = float.MaxValue;
        var vistos = new HashSet<Celula>();
        foreach (var inicio in _trilhos.Keys)
        {
            if (!Encosta(posto, inicio) || vistos.Contains(inicio)) continue;
            if (motivo == Motivo.SemTrilho) motivo = Motivo.SemDescarga;
            var linha = LinhaDe(inicio);
            vistos.UnionWith(linha);
            for (var a = 0; a < linha.Count; a++)
            {
                if (!Encosta(posto, linha[a]) || !PodeParar(linha[a])) continue;
                for (var b = 0; b < linha.Count; b++)
                {
                    if (a == b || !PodeParar(linha[b]) || _postos.Find(p => p is { Pronto: true, Tipo.Descarga: true } && Encosta(p, linha[b])) is not { } descarga) continue;
                    var passo = Math.Sign(b - a);
                    if (AlemDe(linha, a, -passo) is not { } antes || AlemDe(linha, b, passo) is not { } depois)
                    {
                        if (motivo == Motivo.SemDescarga) motivo = Motivo.SemEspacoAtras;
                        continue;
                    }
                    var custo = Math.Abs(b - a) + 4f * (DoMeio(posto, linha[a]) + DoMeio(descarga, linha[b]));
                    if (custo >= melhor) continue;
                    melhor = custo;
                    _rota.Clear();
                    _rota.Add(antes);
                    for (var i = a; i != b + passo; i += passo) _rota.Add(linha[i]);
                    _rota.Add(depois);
                }
            }
        }
        return _rota.Count > 0 ? Motivo.Nenhum : motivo;

        bool PodeParar(Celula c) => FormaEm(c, NoTrilho).Forma != FormaDoTrilho.Subida;
    }

    /// <summary>A célula seguinte da linha; na ponta dela, o chão em frente, se der para ficar ali.</summary>
    private Celula? AlemDe(List<Celula> linha, int i, int passo)
    {
        if (i + passo >= 0 && i + passo < linha.Count) return linha[i + passo];
        var (c, vizinha) = (linha[i], linha[i - passo]);
        var frente = c with { X = 2 * c.X - vizinha.X, Z = 2 * c.Z - vizinha.Z };
        return _navegacao.PodeFicar(frente) && _navegacao.PodePassar(frente, c) ? frente : null;
    }

    // ---- Organização ----

    /// <summary>Confere os trajetos e chama alguém para empurrar.</summary>
    private void CuidarDosCarrinhos()
    {
        _trilhosEmUso.Clear();
        foreach (var posto in _postos)
        {
            if (posto is not { Pronto: true, Tipo.Carrinho: > 0 }) continue;
            var carrinho = posto.Carrinho ??= new Carrinho();
            ConferirRota(posto, carrinho);
            var chama = carrinho.Movendo && !carrinho.SemRota;
            CancelarAutomaticas(t => t.Tipo == TipoTarefa.Empurrar && t.Posto == posto && (!chama || (!t.Ativa && t.Destino != carrinho.AtrasDele)));
            if (chama && !_tarefas.Exists(t => t.Tipo == TipoTarefa.Empurrar && t.Posto == posto && t.Estado != EstadoTarefa.Concluida))
                Registrar(TipoTarefa.Empurrar, carrinho.AtrasDele, null, null, true, "empurrando o carrinho", posto);
        }
    }

    private void ConferirRota(Posto posto, Carrinho carrinho)
    {
        // Tiraram o trilho de baixo dele: a carga cai ali, e ele volta para a estação.
        if (carrinho.NoTrilho && !_trilhos.ContainsKey(carrinho.Celula)) Tombar(posto, carrinho);
        var motivo = Tracar(posto);
        if (motivo == Motivo.Nenhum && _rota.Exists(_trilhosEmUso.Contains)) motivo = Motivo.TrilhoOcupado;
        carrinho.SemRota = motivo != Motivo.Nenhum;
        if (carrinho.SemRota)
        {
            carrinho.Motivo = motivo;
            return;
        }
        if (carrinho.Motivo != Motivo.ArmazemCheio) carrinho.Motivo = Motivo.Nenhum;
        for (var i = 1; i < _rota.Count - 1; i++) _trilhosEmUso.Add(_rota[i]);
        if (_rota.SequenceEqual(carrinho._linha)) return;

        if (carrinho.NoTrilho && carrinho.Etapa != EtapaDoCarrinho.Carregando)
        {
            var onde = _rota.IndexOf(carrinho.Celula, 1, _rota.Count - 2);
            if (onde < 0) Tombar(posto, carrinho);
            else
            {
                // O trajeto mudou longe dele: continua do bloco em que está.
                carrinho.Andado = Math.Clamp(onde - 1, 0, _rota.Count - 3);
                if (carrinho.Etapa == EtapaDoCarrinho.Descarregando) carrinho.Etapa = EtapaDoCarrinho.Indo;
            }
        }
        else carrinho.Andado = 0f;
        carrinho.AndadoAntes = carrinho.Andado;
        carrinho._linha.Clear();
        carrinho._linha.AddRange(_rota);
    }

    private void Tombar(Posto posto, Carrinho carrinho)
    {
        var onde = carrinho.NoTrilho ? carrinho.Celula : posto.Canto;
        foreach (var (tipo, quantos) in carrinho._carga) CriarItem(tipo, onde, quantos, true);
        carrinho._carga.Clear();
        carrinho._linha.Clear();
        (carrinho.Total, carrinho.Andado, carrinho.AndadoAntes, carrinho.Etapa, carrinho.SemRota) = (0, 0f, 0f, EtapaDoCarrinho.Carregando, true);
    }

    /// <summary>Por que o carrinho está parado. comVazio: conta também que ele só espera carga, o que é normal.</summary>
    public string AvisoDoCarrinho(Posto posto, bool comVazio = true)
    {
        if (posto.Carrinho is not { } carrinho) return "";
        if (carrinho.Motivo != Motivo.Nenhum) return carrinho.Motivo.Texto();
        if (!carrinho.Movendo) return comVazio && carrinho.Etapa == EtapaDoCarrinho.Carregando && carrinho.Total == 0 ? "vazio, espera carga" : "";
        var tarefa = _tarefas.Find(t => t.Tipo == TipoTarefa.Empurrar && t.Posto == posto);
        return tarefa is null or { Ativa: true } or { Estado: EstadoTarefa.Concluida } ? "" : tarefa.Motivo != Motivo.Nenhum ? $"carrinho parado: {tarefa.Motivo.Texto()}" : "espera alguém para empurrar";
    }

    /// <summary>Onde o carrinho para nesta estação, de carga ou de descarga.</summary>
    public Celula? ParadaDe(Posto posto)
    {
        if (posto.Carrinho is { } daqui) return daqui.NoTrilho ? daqui.CelulaEm(0f) : null;
        foreach (var p in _postos)
            if (p.Carrinho is { NoTrilho: true } c && Encosta(posto, c.CelulaEm(c.Comprimento))) return c.CelulaEm(c.Comprimento);
        return null;
    }

    // ---- A cada tick ----

    private void MoverCarrinhos()
    {
        foreach (var posto in _postos)
        {
            if (posto.Carrinho is not { } carrinho) continue;
            carrinho.AndadoAntes = carrinho.Andado;
            if (carrinho.SemRota || carrinho.Movendo || _tick % TicksPorPunhado != 0) continue;
            if (carrinho.Etapa == EtapaDoCarrinho.Carregando) Carregar(posto, carrinho);
            else Descarregar(carrinho);
        }
    }

    private void Carregar(Posto posto, Carrinho carrinho)
    {
        var cabe = Math.Min(Punhado, posto.Tipo.Carrinho - carrinho.Total);
        carrinho.Esperando += TicksPorPunhado * DuracaoDoTick;
        foreach (var c in posto.Saidas)
        {
            if (cabe == 0) break;
            if (ItemEm(c) is not { } monte || monte.Tipo != _lugares[c].Tipo || !Disponivel(monte)) continue;
            var passa = Math.Min(cabe, monte.Quantidade);
            monte.Quantidade -= passa;
            if (monte.Quantidade == 0) Remover(monte);
            carrinho._carga[monte.Tipo] = carrinho._carga.GetValueOrDefault(monte.Tipo) + passa;
            carrinho.Total += passa;
            carrinho.Esperando = 0f;
            cabe -= passa;
            ReverTarefasDeItens();
        }
        if (carrinho.Total > 0 && carrinho.Esperando > 0f && _tarefas.Exists(t => t is { Tipo: TipoTarefa.Levar, Ativa: true } && posto.Saidas.Contains(t.Destino))) carrinho.Esperando = 0f;
        if (carrinho.Total < posto.Tipo.Carrinho && (carrinho.Total == 0 || carrinho.Esperando < EsperaPorCarga)) return;
        (carrinho.Etapa, carrinho.Esperando) = (EtapaDoCarrinho.Indo, 0f);
    }

    private void Descarregar(Carrinho carrinho)
    {
        var resta = Punhado;
        foreach (var tipo in carrinho._carga.Keys.ToArray())
        {
            while (resta > 0 && carrinho._carga.TryGetValue(tipo, out var ha) && OndeDescarregar(carrinho.Celula, tipo) is var (lugar, livre))
            {
                var passa = Math.Min(resta, Math.Min(ha, livre));
                if (_lugares[lugar].Tipo != tipo) _lugares[lugar] = _lugares[lugar] with { Tipo = tipo };
                CriarItem(tipo, lugar, passa);
                resta -= passa;
                carrinho.Total -= passa;
                if (ha == passa) carrinho._carga.Remove(tipo);
                else carrinho._carga[tipo] = ha - passa;
            }
        }
        carrinho.Motivo = carrinho.Total > 0 && resta == Punhado ? Motivo.ArmazemCheio : Motivo.Nenhum;
        if (carrinho.Total == 0) carrinho.Etapa = EtapaDoCarrinho.Voltando;
    }

    /// <summary>Primeiro os armazéns a até 3 blocos da estação; quando enchem, a própria estação.</summary>
    private (Celula Lugar, int Livre)? OndeDescarregar(Celula parada, string tipo)
    {
        (Celula, int)? naEstacao = null;
        foreach (var estacao in _postos)
        {
            if (estacao is not { Pronto: true, Tipo.Descarga: true } || !Encosta(estacao, parada)) continue;
            naEstacao ??= Vaga(estacao);
            foreach (var posto in _postos)
            {
                if (posto is not { Pronto: true, Tipo: { Guarda: true, Descarga: false, Carrinho: 0 } } || Math.Abs(posto.Canto.Y - estacao.Canto.Y) > 1) continue;
                var x = Math.Max(posto.Canto.X - estacao.Canto.X - estacao.Largura, estacao.Canto.X - posto.Canto.X - posto.Largura);
                var z = Math.Max(posto.Canto.Z - estacao.Canto.Z - estacao.Profundidade, estacao.Canto.Z - posto.Canto.Z - posto.Profundidade);
                if (Math.Max(x, z) <= AlcanceDaDescarga && Vaga(posto) is { } vaga) return vaga;
            }
        }
        return naEstacao;

        (Celula, int)? Vaga(Posto posto)
        {
            foreach (var c in posto.Saidas)
            {
                var lugar = _lugares[c];
                if ((lugar.Tipo != tipo && !PodeTrocar(c, lugar, tipo)) || (ItemEm(c) is { } outro && outro.Tipo != tipo)) continue;
                var livre = Capacidade(c, tipo) - (ItemEm(c)?.Quantidade ?? 0);
                if (livre > 0) return (c, livre);
            }
            return null;
        }
    }

    private void Empurrar(Gelmo gelmo, Tarefa tarefa)
    {
        if (tarefa.Posto?.Carrinho is not { Movendo: true, SemRota: false } carrinho)
        {
            Concluir(tarefa);
            return;
        }
        // O carrinho saiu de onde estava quando a tarefa foi marcada: ela é refeita no lugar certo.
        if (gelmo.Celula != carrinho.AtrasDele)
        {
            Cancelar(tarefa);
            return;
        }
        RegistrarProgresso(gelmo);
        var passo = VelocidadeDoCarrinho * Ritmo(gelmo) * DuracaoDoTick;
        var atras = carrinho.Ponto(carrinho.Andado - carrinho.Rumo * Carrinho.DistanciaDoGelmo);
        // Encosta na barra antes de empurrar.
        if (Vector3.Distance(gelmo.Posicao, atras) is var falta && falta > passo * 1.5f)
        {
            gelmo.Posicao += (atras - gelmo.Posicao) * (passo / falta);
            return;
        }
        gelmo.Trabalho += DuracaoDoTick;
        carrinho.Andado = Math.Clamp(carrinho.Andado + carrinho.Rumo * passo, 0f, carrinho.Comprimento);
        gelmo.Posicao = carrinho.Ponto(carrinho.Andado - carrinho.Rumo * Carrinho.DistanciaDoGelmo);
        gelmo.Celula = carrinho.AtrasDele;
        if (carrinho.Rumo > 0 ? carrinho.Andado < carrinho.Comprimento : carrinho.Andado > 0f) return;
        if (carrinho.Rumo > 0) Contar("viagens");
        carrinho.Etapa = carrinho.Rumo > 0 ? EtapaDoCarrinho.Descarregando : EtapaDoCarrinho.Carregando;
        carrinho.Esperando = 0f;
        Concluir(tarefa);
    }
}
