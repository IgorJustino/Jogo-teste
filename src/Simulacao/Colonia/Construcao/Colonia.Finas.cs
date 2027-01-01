using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

// Paredes e pisos finos: ficam na borda ou no chão da célula, então têm o próprio registro de obras.
// A parede sobe em dois estágios: a primeira tábua monta a estrutura, as outras a fecham.
public sealed partial class Colonia
{
    /// <summary>Até quantos pisos seguidos ficam de pé a partir do que os segura.</summary>
    private const int BalancoDoPiso = 3;

    private readonly Dictionary<Borda, Tarefa> _obrasFinas = [];
    private readonly Dictionary<Borda, float> _danosDeParede = [];
    private bool _conferindoFinas;

    private static bool EhFina(Peca? peca) => peca?.Forma.Fina is not null;

    /// <summary>A parede ou o piso marcado para construir nesta borda; null se não há obra ali.</summary>
    public Peca? FinaMarcada(Borda borda) => _obrasFinas.GetValueOrDefault(borda)?.Peca;

    private TipoForma? _estrutura;
    private TipoForma Estrutura => _estrutura ??= _catalogos!.Formas.Todas.Values.First(f => f.Desenho == "estrutura");

    /// <summary>
    /// O que nasce de um arrasto com parede ou piso na mão: a parede segue a linha da própria borda,
    /// e o piso enche o retângulo.
    /// </summary>
    private PlanoDePecas PlanejarFinas(TipoForma tipo, Celula inicio, Celula fim, int rot)
    {
        var material = _catalogos!.Blocos.IndiceDe(tipo.Material ?? PedraTalhada);
        var piso = tipo.Fina == TipoForma.Piso;
        var (passosX, passosZ) = (Math.Clamp(fim.X - inicio.X, 1 - LadoMaximoDoPlano, LadoMaximoDoPlano - 1),
            Math.Clamp(fim.Z - inicio.Z, 1 - LadoMaximoDoPlano, LadoMaximoDoPlano - 1));
        // Parede ao norte ou ao sul corre no sentido leste-oeste.
        if (!piso && rot % 2 == 0) passosZ = 0;
        if (!piso && rot % 2 == 1) passosX = 0;
        var (pecas, recusadas, motivo) = (new List<Peca>(), new List<Peca>(), Motivo.Nenhum);
        for (var z = 0; z <= Math.Abs(passosZ); z++)
        for (var x = 0; x <= Math.Abs(passosX); x++)
        {
            var peca = new Peca(0, tipo, material, new Celula(inicio.X + x * Math.Sign(passosX), inicio.Y, inicio.Z + z * Math.Sign(passosZ)), rot);
            var por = ConferirFina(peca);
            if (por == Motivo.Nenhum) pecas.Add(peca);
            else
            {
                recusadas.Add(peca);
                if (motivo == Motivo.Nenhum) motivo = por;
            }
        }
        // O que já tem parede ou piso é pulado, para o arrasto poder começar no que está pronto.
        return pecas.Count > 0 ? new PlanoDePecas(pecas, [], Motivo.Nenhum) : new PlanoDePecas(recusadas, [], motivo);
    }

    private Motivo ConferirFina(Peca peca)
    {
        if (!Mundo.CabeFina(peca)) return Motivo.NaoCabe;
        var borda = Borda.De(peca);
        if (peca.Forma.Fina == TipoForma.Piso) return _obrasFinas.ContainsKey(borda) ? Motivo.DestinoOcupado : Motivo.Nenhum;
        for (var dy = 1 - Mundo.AlturaDaParede; dy < Mundo.AlturaDaParede; dy++)
            if (_obrasFinas.ContainsKey(borda.Subir(dy))) return Motivo.DestinoOcupado;
        // Um objeto grande não se parte ao meio.
        var (a, b) = borda.Lados;
        for (var dy = 0; dy < Mundo.AlturaDaParede; dy++)
        {
            Celula antes = a with { Y = a.Y + dy }, depois = b with { Y = b.Y + dy };
            if (_postos.Exists(p => p.Celulas().Any(c => c.Celula == antes) && p.Celulas().Any(c => c.Celula == depois))) return Motivo.DestinoOcupado;
        }
        return Motivo.Nenhum;
    }

    /// <summary>Um posto posto aqui seria atravessado por uma parede?</summary>
    public bool ParedeNoMeio(string tipo, Celula canto, bool girado = false, int giro = 0)
    {
        if (_obrasFinas.Count == 0 && !Mundo.TemParedes) return false;
        var modelo = _catalogos!.Postos[tipo];
        return ParedeNoMeio(new Posto(0, modelo, canto) { Girado = girado && SoVira(modelo), Giro = SoVira(modelo) ? 0 : giro & 3 });
    }

    /// <summary>Há parede, pronta ou marcada, atravessando o chão deste posto?</summary>
    private bool ParedeNoMeio(Posto posto)
    {
        var celulas = posto.Celulas().Select(c => c.Celula).ToHashSet();
        foreach (var c in celulas)
        foreach (var lado in (ReadOnlySpan<Celula>)[c with { X = c.X + 1 }, c with { Z = c.Z + 1 }])
        {
            if (!celulas.Contains(lado)) continue;
            if (Mundo.ParedeEntre(c, lado)) return true;
            var borda = Borda.Entre(c, lado);
            if (_obrasFinas.ContainsKey(borda) || _obrasFinas.ContainsKey(borda.Subir(-1))) return true;
        }
        return false;
    }

    /// <summary>
    /// A parede fica de pé sobre um bloco, um piso ou outra parede. O piso, sobre um bloco, encostado num,
    /// em cima de uma parede, ou a poucos pisos de um que esteja assim. Prevendo, o que está marcado conta.
    /// </summary>
    private bool Apoiada(Borda borda, bool prevendo = false)
    {
        bool Cheio(Celula c) => c.Y < 0 || _navegacao.Cheio(c.X, c.Y, c.Z) || (prevendo && ConstruirEm(c) is not null);
        bool Ha(Borda b) => Mundo.FinaEm(b) is not null || (prevendo && _obrasFinas.ContainsKey(b));
        static Celula Abaixo(Celula c) => c with { Y = c.Y - 1 };

        if (borda.Eixo != Borda.Chao)
        {
            var (a, b) = borda.Lados;
            return Cheio(Abaixo(a)) || Cheio(Abaixo(b)) || Ha(new(a, Borda.Chao)) || Ha(new(b, Borda.Chao)) || Ha(borda.Subir(-Mundo.AlturaDaParede));
        }

        bool Direto(Celula c)
        {
            if (Cheio(Abaixo(c))) return true;
            var topo = c with { Y = c.Y - Mundo.AlturaDaParede };
            if (Ha(new(topo, Borda.Norte)) || Ha(new(topo, Borda.Oeste)) ||
                Ha(new(topo with { X = c.X + 1 }, Borda.Oeste)) || Ha(new(topo with { Z = c.Z + 1 }, Borda.Norte))) return true;
            foreach (var lado in (ReadOnlySpan<Celula>)[c with { X = c.X + 1 }, c with { X = c.X - 1 }, c with { Z = c.Z + 1 }, c with { Z = c.Z - 1 }])
                if (Cheio(lado) || Cheio(Abaixo(lado))) return true;
            return false;
        }

        var vistas = new HashSet<Celula> { borda.Celula };
        var fila = new Queue<(Celula Celula, int Passos)>([(borda.Celula, 0)]);
        while (fila.TryDequeue(out var aqui))
        {
            if (Direto(aqui.Celula)) return true;
            if (aqui.Passos == BalancoDoPiso) continue;
            var c = aqui.Celula;
            foreach (var lado in (ReadOnlySpan<Celula>)[c with { X = c.X + 1 }, c with { X = c.X - 1 }, c with { Z = c.Z + 1 }, c with { Z = c.Z - 1 }])
                if (Ha(new(lado, Borda.Chao)) && vistas.Add(lado)) fila.Enqueue((lado, aqui.Passos + 1));
        }
        return false;
    }

    /// <summary>A parede nova fecharia quem a está montando num canto sem saída?</summary>
    private bool FicariaMurado(Gelmo gelmo, Peca peca)
    {
        var borda = Borda.De(peca);
        if (borda.Eixo == Borda.Chao || Mundo.FinaEm(borda) is not null || RegiaoPequena(gelmo.Celula, null) is not null) return false;
        Mundo.Guardar(borda, peca);
        var preso = RegiaoPequena(gelmo.Celula, null) is not null;
        Mundo.Apagar(borda);
        return preso;
    }

    /// <summary>Chegou o material de uma parede ou de um piso.</summary>
    private void TerminarFina(Gelmo gelmo, Tarefa tarefa, Peca peca)
    {
        var borda = Borda.De(peca);
        if (!Apoiada(borda))
        {
            Bloquear(tarefa, Motivo.SemApoio);
            return;
        }
        var ultimo = tarefa.Entregues + 1 >= peca.Forma.Custo;
        GastarUm(gelmo, tarefa);
        if (!ultimo)
        {
            tarefa.Entregues++;
            Soltar(tarefa, EstadoTarefa.Livre);
            if (borda.Eixo != Borda.Chao && Mundo.FinaEm(borda) is null)
                Mundo.PorFina(new Peca(_proximoId++, Estrutura, peca.Material, peca.Ancora, peca.Rot));
            return;
        }
        tarefa.Entregues = 0;
        // A parede entra antes de a obra sair: a estrutura não pode sumir um instante e soltar o que está nela.
        Mundo.PorFina(peca);
        Encerrar(tarefa);
    }

    /// <summary>Desmonta uma parede ou um piso pronto e deixa o material no chão. Obra se cancela, como as outras.</summary>
    public bool RemoverFina(Borda borda)
    {
        if (_obrasFinas.TryGetValue(borda, out var obra))
        {
            Cancelar(obra);
            return true;
        }
        if (Mundo.FinaEm(borda) is not { } peca) return false;
        var onde = peca.Ancora;
        Mundo.TirarFina(borda);
        CriarItem(MaterialDaObra(peca), onde, peca.Forma.Custo, true);
        return true;
    }

    /// <summary>Caiu ou foi derrubada. Se ainda era obra, a obra fica, e o que já tinha chegado volta para o chão.</summary>
    private void DerrubarFina(Borda borda, float devolve = 1f)
    {
        if (Mundo.FinaEm(borda) is not { } peca) return;
        var material = MaterialDaObra(peca);
        var onde = peca.Ancora;
        var quantos = peca.Forma.Custo;
        if (_obrasFinas.TryGetValue(borda, out var obra))
        {
            (quantos, obra.Entregues) = (obra.Entregues, 0);
        }
        Mundo.TirarFina(borda);
        quantos = (int)MathF.Ceiling(quantos * devolve);
        if (quantos > 0) CriarItem(material, onde, quantos, true);
    }

    /// <summary>Em volta de uma mudança, o que ficou sem apoio ou soterrado cai. Uma queda pode puxar outra.</summary>
    private void ConferirFinas(int x, int y, int z)
    {
        if (Mundo.Finas.Count == 0 || _conferindoFinas) return;
        _conferindoFinas = true;
        const int perto = BalancoDoPiso + 2;
        for (var caiu = true; caiu;)
        {
            caiu = false;
            List<Borda>? soltas = null;
            foreach (var (borda, _) in Mundo.Finas)
            {
                var c = borda.Celula;
                // Depois da primeira queda, o efeito pode chegar longe: confere tudo.
                if (soltas is null && (Math.Abs(c.X - x) > perto || Math.Abs(c.Z - z) > perto || Math.Abs(c.Y - y) > perto)) continue;
                bool soterrada;
                if (borda.Eixo == Borda.Chao) soterrada = _navegacao.Cheio(c.X, c.Y, c.Z);
                else
                {
                    var (a, b) = borda.Lados;
                    soterrada = _navegacao.Cheio(a.X, a.Y, a.Z) && _navegacao.Cheio(b.X, b.Y, b.Z);
                }
                if (soterrada || !Apoiada(borda)) (soltas ??= []).Add(borda);
            }
            foreach (var borda in soltas ?? [])
            {
                DerrubarFina(borda);
                (x, y, z, caiu) = (borda.Celula.X, borda.Celula.Y, borda.Celula.Z, true);
            }
        }
        _conferindoFinas = false;
    }

    private void AoMudarFina(Borda borda)
    {
        _danosDeParede.Remove(borda);
        var c = borda.Celula;
        var outro = borda.Eixo == Borda.Chao ? c with { Y = c.Y - 1 } : borda.Lados.Antes;
        var altura = borda.Eixo == Borda.Chao ? 1 : Mundo.AlturaDaParede;
        for (var dy = 0; dy < altura; dy++)
        foreach (var lado in (ReadOnlySpan<Celula>)[c, outro])
        {
            var aqui = lado with { Y = lado.Y + dy };
            _buscador.AoMudarBloco(aqui.X, aqui.Y, aqui.Z);
            foreach (var gelmo in _gelmos)
                if (gelmo.Tarefa is not null && gelmo.Busca != EstadoBusca.Pendente && CaminhoPassaPor(gelmo, aqui.X, aqui.Y, aqui.Z))
                    BuscarCaminho(gelmo);
        }
        TestarDeNovo(m => m is Motivo.SemCaminho or Motivo.SemEspaco or Motivo.SemApoio or Motivo.AguardaCamada or Motivo.DestinoOcupado);
        ConferirFinas(c.X, c.Y, c.Z);
    }
}
