namespace Simulacao.Colonia;

/// <summary>O que uma colmeia tem dentro. Vai junto quando ela é levada para outro lugar.</summary>
public sealed class Enxame
{
    public int Abelhas { get; internal set; }
    public int Favos { get; internal set; }
    /// <summary>Todas as visitas já feitas: diz também qual é a próxima flor.</summary>
    public int Visitas { get; internal set; }
    /// <summary>Fração da próxima visita.</summary>
    internal float Voo { get; set; }
    /// <summary>Visitas que já contaram para o próximo favo.</summary>
    public float Mel { get; internal set; }
    /// <summary>Visitas que já contaram para a próxima abelha.</summary>
    internal int Cria { get; set; }
}

// As abelhas visitam as flores por perto. Das visitas saem os favos, mais abelhas e os frutos de cristal.
public sealed partial class Colonia
{
    public const int LimiteDeAbelhas = 10, FavosPorColmeia = 6, AlcanceDasAbelhas = 8;
    public const string Favo = "base:favo", Pote = "base:pote", PoteDeMel = "base:pote_mel";

    private const float SegundosPorVisita = 20f, DuracaoDeColherMel = 3f;
    private const int VisitasPorFavo = 120, VisitasPorAbelha = 60, AbelhasQueSeMudam = 4, FavosPorColheita = 3, ColmeiasNoMapa = 5;
    // Cada tipo de flor além do primeiro rende um pouco mais.
    private const float GanhoPorTipo = 0.05f, GanhoMaximo = 0.35f;
    private const string ColmeiaNatural = "base:colmeia_natural";

    private sealed class Pasto
    {
        public List<(Celula Celula, bool NoVaso)> Flores { get; } = [];
        public HashSet<string> Tipos { get; } = [];
    }

    // As flores de cada colmeia. Refeito a cada tantos segundos: procurar flores é a parte cara.
    private readonly Dictionary<Posto, Pasto> _pastos = [];
    private double _proximoPasto;

    /// <summary>Quantas flores a colmeia alcança.</summary>
    public int FloresDe(Posto colmeia) => _pastos.GetValueOrDefault(colmeia)?.Flores.Count ?? 0;

    /// <summary>As abelhas estão voando: é dia ou entardecer, e a colmeia tem flores.</summary>
    public bool Voando(Posto colmeia) => colmeia is { Pronto: true, Enxame.Abelhas: > 0 } && Calendario?.Fase != FaseDoDia.Noite && FloresDe(colmeia) > 0;

    /// <summary>A flor que a abelha de número dado visita agora, para o desenho.</summary>
    public Celula? FlorDaAbelha(Posto colmeia, int qual) =>
        _pastos.GetValueOrDefault(colmeia)?.Flores is { Count: > 0 } flores ? flores[(int)((uint)(colmeia.Enxame!.Visitas + qual) % flores.Count)].Celula : null;

    private void CuidarDasColmeias()
    {
        var ha = false;
        foreach (var posto in _postos) ha |= posto.Enxame is not null;
        if (!ha)
        {
            if (_pastos.Count > 0) _pastos.Clear();
            return;
        }
        if (Agora >= _proximoPasto) ProcurarFlores();
        var noite = Calendario?.Fase == FaseDoDia.Noite;
        foreach (var posto in _postos)
        {
            if (posto is not { Pronto: true, Enxame: { } enxame }) continue;
            var pasto = _pastos.GetValueOrDefault(posto);
            posto.Impedimento = enxame.Abelhas == 0 ? Motivo.EsperandoAbelhas : enxame.Favos >= FavosPorColmeia ? Motivo.ColmeiaCheia : pasto is not { Flores.Count: > 0 } ? Motivo.SemFlores : Motivo.Nenhum;
            if (noite || enxame.Abelhas == 0 || pasto is not { Flores.Count: > 0 }) continue;
            enxame.Voo += Math.Min(enxame.Abelhas, pasto.Flores.Count) / SegundosPorVisita;
            for (; enxame.Voo >= 1f; enxame.Voo--) Visitar(posto, enxame, pasto);
        }
    }

    private void Visitar(Posto posto, Enxame enxame, Pasto pasto)
    {
        var (c, noVaso) = pasto.Flores[enxame.Visitas % pasto.Flores.Count];
        enxame.Visitas = enxame.Visitas == int.MaxValue ? 0 : enxame.Visitas + 1;
        if (!noVaso && _fases.TryGetValue(c, out var fase)) _fases[c] = fase with { Visitas = fase.Visitas + 1 };

        if (enxame.Abelhas < LimiteDeAbelhas)
        {
            if (++enxame.Cria >= VisitasPorAbelha) (enxame.Abelhas, enxame.Cria) = (enxame.Abelhas + 1, 0);
        }
        else if (ColmeiaVaziaPerto(posto) is { } nova)
        {
            enxame.Abelhas -= AbelhasQueSeMudam;
            nova.Enxame!.Abelhas = AbelhasQueSeMudam;
        }

        // Cheia, ela continua polinizando, mas não junta mais mel.
        if (enxame.Favos >= FavosPorColmeia) return;
        enxame.Mel += 1f + Math.Min(GanhoMaximo, (pasto.Tipos.Count - 1) * GanhoPorTipo);
        if (enxame.Mel < VisitasPorFavo) return;
        enxame.Mel -= VisitasPorFavo;
        enxame.Favos++;
    }

    private static int Afastamento(Celula a, Celula b) => Math.Max(Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z)), Math.Abs(a.Y - b.Y));

    private Posto? ColmeiaVaziaPerto(Posto cheia) =>
        _postos.Find(p => p is { Pronto: true, Enxame.Abelhas: 0 } && Afastamento(p.Canto, cheia.Canto) <= AlcanceDasAbelhas);

    /// <summary>Cada flor crescida fica com a colmeia habitada mais próxima, se houver uma ao alcance.</summary>
    private void ProcurarFlores()
    {
        _proximoPasto = Agora + 5;
        _pastos.Clear();
        foreach (var posto in _postos)
            if (posto is { Pronto: true, Enxame.Abelhas: > 0 }) _pastos.Add(posto, new Pasto());
        if (_pastos.Count == 0) return;
        foreach (var (c, planta) in _plantas)
            if (TipoDa(planta)?.Flor == true && !_mudas.ContainsKey(c)) Juntar(c, planta.Tipo, false);
        foreach (var vaso in _postos)
            if (vaso.Planta is { } tipo && _catalogos!.Plantas[tipo].Flor) Juntar(vaso.Canto, tipo, true);

        void Juntar(Celula c, string tipo, bool noVaso)
        {
            Pasto? melhor = null;
            var menor = float.MaxValue;
            foreach (var (posto, pasto) in _pastos)
                if (Afastamento(posto.Canto, c) <= AlcanceDasAbelhas && Navegacao.Distancia(posto.Canto, c) is var distancia && distancia < menor) (melhor, menor) = (pasto, distancia);
            if (melhor is null) return;
            melhor.Flores.Add((c, noVaso));
            melhor.Tipos.Add(tipo);
        }
    }

    // ---- Colher ----

    /// <summary>
    /// Com 3 favos, alguém vai buscar o mel. Se há pote vazio, ele o leva e volta com o pote cheio;
    /// com pouca comida, ou sem pote e com alguma falta, traz os favos, que são para comer.
    /// </summary>
    private void CuidarDoMel()
    {
        CancelarAutomaticas(t => t is { Tipo: TipoTarefa.ColherMel, Ativa: false } && (!TemMel(t) || t.Especie != ComoColher(t.Posto!)));
        foreach (var posto in _postos)
        {
            if (posto is not { Pronto: true, Enxame.Favos: >= FavosPorColheita } || !PertoDaColonia(posto.Canto)) continue;
            if (_tarefas.Exists(t => t.Tipo == TipoTarefa.ColherMel && t.Posto == posto && t.Estado != EstadoTarefa.Concluida)) continue;
            var pote = ComoColher(posto);
            if (pote == "") continue;
            Registrar(TipoTarefa.ColherMel, posto.Canto, null, null, true, "colhendo mel", posto, pote);
        }
    }

    /// <summary>O pote a levar, nulo para trazer os favos, ou vazio para esperar.</summary>
    private string? ComoColher(Posto posto)
    {
        if (Comida < 3 * _gelmos.Count) return null;
        foreach (var item in _itens)
            if (item.Tipo == Pote && Disponivel(item)) return Pote;
        return posto.Enxame!.Favos >= FavosPorColmeia || Comida < ComidaDeSobra * _gelmos.Count ? null : "";
    }

    private static bool TemMel(Tarefa tarefa) => tarefa.Posto is { Pronto: true, Enxame.Favos: >= FavosPorColheita };

    private void TerminarDeColherMel(Gelmo gelmo, Tarefa tarefa)
    {
        if (!TemMel(tarefa) || !_postos.Contains(tarefa.Posto!))
        {
            Bloquear(tarefa, Motivo.DestinoInvalido);
            return;
        }
        tarefa.Posto!.Enxame!.Favos -= FavosPorColheita;
        var pote = tarefa.Especie is null ? null : gelmo.Item;
        if (pote is not null)
        {
            gelmo.Item = null;
            pote.Quantidade = 0;
            _itens.Remove(pote);
        }
        Concluir(tarefa);
        CriarItem(pote is null ? Favo : PoteDeMel, gelmo.Celula, pote is null ? FavosPorColheita : 1, true);
    }

    // ---- Levar para outro lugar ----

    /// <summary>Manda levar a colmeia, com tudo o que tem dentro. Devolve null se ela não couber lá.</summary>
    public Tarefa? MudarColmeia(Posto colmeia, Celula destino)
    {
        if (colmeia is not { Pronto: true, Enxame: { } enxame } || !_postos.Contains(colmeia) || !CabeColmeia(destino)) return null;
        // Mesmo vazia ela vai inteira, em vez de virar o material de que foi feita.
        var abelhas = enxame.Abelhas;
        enxame.Abelhas = Math.Max(1, abelhas);
        Retirar(colmeia);
        enxame.Abelhas = abelhas;
        return PedirTransporte(_itens.Find(i => i.Enxame == enxame)!, destino);
    }

    private bool CabeColmeia(Celula c) =>
        _navegacao.PodeFicar(c) && _navegacao.Cheio(c.X, c.Y - 1, c.Z) && !_lugares.ContainsKey(c) && !_obras.ContainsKey(c) && !_navegacao.TemEscada(c) && !NoTrilho(c) && Mundo.SubidaSob(c) is null;

    /// <summary>Colmeia no chão que ninguém está levando volta a funcionar onde parou.</summary>
    private void AssentarColmeias()
    {
        Item? solta = null;
        foreach (var item in _itens)
            if (item.Enxame is not null && Disponivel(item) && !_tarefas.Exists(t => t.Item == item && t.Estado != EstadoTarefa.Concluida)) solta = item;
        if (solta is null) return;
        Remover(solta);
        var lugar = _navegacao.Assentar(solta.Celula, CabeColmeia);
        if (Colocar(new Posto(_proximoId++, _catalogos!.Postos[solta.Tipo], lugar) { Pronto = true, Enxame = solta.Enxame }) is not null) return;
        // Sem lugar nenhum por perto: continua no chão e tenta de novo depois.
        _itens.Add(solta);
        _itensNoChao.TryAdd(solta.Celula, solta);
    }

    /// <summary>Põe as colmeias naturais no mapa: longe da árvore-mãe, com flores ao alcance, e algumas ao lado de uma árvore, onde ficam penduradas.</summary>
    internal void EspalharColmeias()
    {
        if (_catalogos?.Postos.ContainsKey(ColmeiaNatural) != true) return;
        var centro = _postos.Find(p => p.Tipo.Id == Coracao)?.Canto ?? new Celula(Mundo.Largura / 2, 0, Mundo.Profundidade / 2);
        var flores = _plantas.Where(p => TipoDa(p.Value)?.Flor == true).Select(p => p.Key).OrderBy(c => (uint)(c.X * 73856093 ^ c.Z * 19349663)).ToArray();
        var postas = new List<Celula>();
        foreach (var flor in flores)
        {
            if (postas.Count == ColmeiasNoMapa) return;
            bool Longe(Celula c, Celula de, int quanto) => Math.Max(Math.Abs(c.X - de.X), Math.Abs(c.Z - de.Z)) >= quanto;
            if (!Longe(flor, centro, 26) || postas.Exists(p => !Longe(flor, p, 24)) || flores.Count(f => Afastamento(f, flor) <= 4) < 4) continue;
            var arvore = postas.Count % 2 == 0 ? _plantas.Where(p => p.Value.Tipo == "base:carvalho" && Afastamento(p.Key, flor) <= AlcanceDasAbelhas - 2).Select(p => p.Key).OrderBy(c => Navegacao.Distancia(c, flor)).ToArray() : [];
            var lugar = arvore.SelectMany(a => AoLado.Select(l => a with { X = a.X + l.X, Z = a.Z + l.Z })).Append(_navegacao.Assentar(flor, c => c != flor && CabeColmeia(c) && !_plantas.ContainsKey(c)))
                .FirstOrDefault(c => CabeColmeia(c) && ItemEm(c) is null);
            if (lugar != default && Colocar(new Posto(_proximoId++, _catalogos.Postos[ColmeiaNatural], lugar)) is not null) postas.Add(lugar);
        }
    }

    /// <summary>A colmeia natural pende da árvore média ao lado. Sem ela, fica no chão.</summary>
    public Celula? ArvoreDaColmeia(Posto colmeia)
    {
        if (colmeia.Tipo.Colmeia?.Natural != true) return null;
        foreach (var (dx, dz) in AoLado)
            if (colmeia.Canto with { X = colmeia.Canto.X + dx, Z = colmeia.Canto.Z + dz } is var c && _plantas.TryGetValue(c, out var planta) && planta.Tipo == "base:carvalho" && !_mudas.ContainsKey(c)) return c;
        return null;
    }
}
