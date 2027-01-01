using Simulacao.Terreno;

namespace Simulacao.Colonia;

// Os Ocos: entram pela borda, derrubam o que fecha o caminho, arrancam o Coração e fogem com ele.
public sealed partial class Colonia
{
    public const string Coracao = "base:coracao";
    public const string CristalDoCoracao = "base:cristal_coracao";

    private const float ResistenciaPorDureza = 120f;
    private const float ResistenciaDePosto = 150f;
    private const float ResistenciaDePlanta = 80f;
    // Quanto vale, em blocos andados, passar por cada coisa. A ordem decide o ataque:
    // porta comum < porta reforçada < muro de uma camada < duas portas reforçadas < muro de duas camadas.
    private const float CustoDaPorta = 40f;
    private const float CustoDaPortaReforcada = 100f;
    private const float CustoDoMuro = 150f;
    private const float PortaReforcada = 250f;
    private const float SegundosParaArrancar = 4f;
    private const float SegundosParaPegar = 1f;
    private const float DesisteEm = 60f;
    private const int QuedaMaximaDoOco = 4;
    private const int PassosDaBuscaPorTick = 800;

    private readonly record struct Barreira(Celula Celula, Posto? Posto, float Resta, Borda? Parede = null);

    private readonly List<Oco> _ocos = [];
    private readonly Dictionary<Celula, float> _danos = [];
    private readonly List<Barreira> _barreiras = [];
    private readonly Dictionary<Celula, Posto> _portas = [];
    private int _ocosQueVieram;

    public IReadOnlyList<Oco> Ocos => _ocos;

    /// <summary>Um Oco saiu do mapa com o Coração: a partida acabou, e o tempo para.</summary>
    public bool Acabou { get; private set; }

    public event Action<Oco>? OcoCaiu;

    /// <summary>Um golpe acertou alguém ou alguma coisa neste ponto.</summary>
    public event Action<System.Numerics.Vector3>? Golpeou;

    /// <summary>Faz um Oco entrar por uma das bordas. Null se não houver lugar para ele.</summary>
    public Oco? ChamarOco(string id = "base:vulto")
    {
        var tipo = TipoDoInimigo(id);
        for (var tentativa = 0; tentativa < 2; tentativa++)
        {
            var borda = (_ocosQueVieram + tentativa) % 2 == 0 ? BordaDoMapa.Norte : BordaDoMapa.Sul;
            if (AcharEntrada(borda) is not { } c) continue;
            _ocosQueVieram++;
            return CriarOco(c, false, tipo);
        }
        return null;
    }

    private void AtualizarOcos()
    {
        if (_ocos.Count == 0) return;
        _portas.Clear();
        foreach (var posto in _postos)
            if (posto is { Pronto: true, Tipo.Porta: not null })
                for (var z = 0; z < posto.Profundidade; z++)
                for (var x = 0; x < posto.Largura; x++)
                    if ((posto.Girado ? posto.Tipo.Lugares[x][z] : posto.Tipo.Lugares[z][x]) == Conteudo.TipoPosto.Vao)
                        _portas[posto.Canto with { X = posto.Canto.X + x, Z = posto.Canto.Z + z }] = posto;
        for (var i = _ocos.Count - 1; i >= 0 && !Acabou; i--) Atualizar(_ocos[i]);
    }

    private void Atualizar(Oco oco)
    {
        oco.PosicaoAnterior = oco.Posicao;
        (oco.Golpe, oco.Arrancando) = (null, false);
        if (!Pisa(oco.Celula) || _navegacao.Cheio(oco.Celula.X, oco.Celula.Y, oco.Celula.Z))
        {
            // O chão sumiu, ou algo tomou o lugar dele.
            oco.Celula = _navegacao.Assentar(oco.Celula);
            EsquecerRota(oco);
            oco.Desvio = null;
            if (oco.Posicao.Y > oco.Celula.Y + 0.5f)
            {
                oco.InicioDaQueda ??= oco.Posicao.Y;
                (oco.Tiro, oco.Mira) = (null, null);
            }
        }
        if (CairOco(oco)) return;

        if (Agora < oco.AbreEm) return;
        if (oco.Desvio is { } desvio)
        {
            Avancar(oco, desvio);
            if (oco.Celula == desvio) { oco.Desvio = null; EsquecerRota(oco); }
            return;
        }
        if (oco.Pausa > 0f)
        {
            oco.Pausa -= DuracaoDoTick;
            // Conta para o golpe seguinte, se ainda houver em quem bater.
            oco.Tempo += DuracaoDoTick;
            oco.Golpe = oco.UltimoGolpe;
            return;
        }
        oco.Arremessando = false;
        var portador = Portador();
        oco.Escoltando = !oco.ComCoracao && portador is not null;
        Gelmo? inimigo = null;
        Posto? visado = null;
        if (oco.ComCoracao || portador is not null) LargarCaca(oco);
        if (oco.Escoltando) inimigo = QuemEnfrenta(oco, portador!);
        else if (!oco.ComCoracao) (inimigo, visado) = Cacar(oco);
        var colado = inimigo is not null && AoAlcance(inimigo.Celula, oco);
        if (Apedrejar(oco, colado)) return;
        if (inimigo is not null && colado)
        {
            oco.Perdido = 0f;
            var arremesso = oco.Tipo.Arremesso;
            oco.Arremessando = arremesso is not null && oco.Golpes % arremesso.ACada == arremesso.ACada - 1;
            if (!Golpear(oco, inimigo.Posicao)) return;
            oco.Golpes++;
            Ferir(inimigo, oco.Dano);
            if (oco.Arremessando) Arremessar(oco, inimigo, arremesso!);
            return;
        }

        if (visado is not null && MaisPertoDe(visado, oco.Celula) is var canto && Junto(canto, oco.Celula))
        {
            oco.Perdido = 0f;
            if (Golpear(oco, canto.Centro + new System.Numerics.Vector3(0, 0.5f, 0))) Danificar(new Barreira(canto, visado, ResistenciaDePosto - visado.Dano), oco.Tipo.Obra);
            return;
        }
        if (!oco.Escoltando && (inimigo is not null || visado is not null))
        {
            Perseguir(oco, inimigo is not null ? inimigo : visado!, inimigo?.Celula ?? MaisPertoDe(visado!, oco.Celula));
            return;
        }

        if ((inimigo is not null ? (inimigo.Celula, 1) : AlvoDoOco(oco, portador)) is not var (alvo, raio))
        {
            Perder(oco);
            return;
        }
        if (BuscaDoOco.Chegou(oco.Celula, alvo, raio))
        {
            if (!Encostou(oco))
            {
                // Uma briga o parou no meio do passo: volta ao centro do bloco antes de continuar.
                Avancar(oco, oco.Celula);
                return;
            }
            if (oco.Celula == oco.Saida && oco.ComCoracao) Acabou = true;
            else if (!oco.Escoltando && inimigo is null) Arrancar(oco, alvo);
            else oco.Perdido = 0f;
            return;
        }

        if (oco.Busca is { } busca)
        {
            if (busca.Processar(PassosDaBuscaPorTick, oco.Rota) is not { } achou) return;
            if (!achou && busca.Modo == Passagem.Derrubar)
            {
                // Preso, ou a árvore-mãe está cercada por barranco: procura de novo, agora podendo cavar terra e rocha.
                busca.Reiniciar(oco.Celula, alvo, raio, Passagem.Cavar, PassosDe(oco.Tipo));
                return;
            }
            (oco.Busca, oco.Passo, oco.SemCaminho) = (null, 0, !achou);
            if (achou) PreverBarreiras(oco);
            if (!achou) (oco.ProximaBusca, _) = (Agora + 5, oco.Rota);
        }
        if (oco.Passo >= oco.Rota.Count || Navegacao.Distancia(alvo, oco.AlvoDaRota) > 1.5f)
        {
            if (oco.SemCaminho) Perder(oco);
            if (Agora < oco.ProximaBusca) return;
            EsquecerRota(oco);
            oco.AlvoDaRota = alvo;
            oco.Pesquisa.Reiniciar(oco.Celula, alvo, raio, Passagem.Derrubar, PassosDe(oco.Tipo));
            oco.Busca = oco.Pesquisa;
            return;
        }
        oco.Perdido = 0f;
        Avancar(oco, oco.Rota[oco.Passo]);
    }

    private static bool Encostou(Oco oco) => (oco.Celula.Centro - oco.Posicao).LengthSquared() < 0.01f;

    private static void EsquecerRota(Oco oco)
    {
        oco.Rota.Clear();
        oco.Previstas.Clear();
        (oco.Passo, oco.Busca, oco.Cacando) = (0, null, false);
    }

    private void PreverBarreiras(Oco oco)
    {
        var de = oco.Celula;
        foreach (var para in oco.Rota)
        {
            _barreiras.Clear();
            ListarBarreiras(de, para, _barreiras);
            if (_barreiras.Count > 0) oco.Previstas.Add(para);
            de = para;
        }
    }

    /// <summary>Alguém abriu uma passagem aqui: quem ia derrubar outra coisa vê se compensa entrar por ela.</summary>
    private void AvisarDaPassagem(Oco quem, Celula aberta)
    {
        foreach (var outro in _ocos)
            if (outro != quem && outro.Previstas.Count > 0 && !outro.Rota.Contains(aberta)) EsquecerRota(outro);
    }

    private (Celula Celula, int Raio)? AlvoDoOco(Oco oco, Oco? portador)
    {
        if (oco.ComCoracao) return (oco.Saida, 0);
        if (portador is not null) return (LugarDaEscolta(oco, portador), 0);
        foreach (var item in _itens)
            if (item is { Tipo: CristalDoCoracao, Quantidade: > 0 }) return (item.Carregador?.Celula ?? item.Celula, 1);
        foreach (var posto in _postos)
            if (posto is { Tipo.Id: Coracao, SemCristal: false })
                return (new Celula(posto.Canto.X + posto.Largura / 2, posto.Canto.Y, posto.Canto.Z + posto.Profundidade / 2), 1 + posto.Largura / 2);
        return null;
    }

    private Oco? Portador()
    {
        foreach (var outro in _ocos) if (outro.ComCoracao) return outro;
        return null;
    }

    private Celula LugarDaEscolta(Oco oco, Oco portador)
    {
        // Posições diferentes ao redor do portador. A reserva considera também quem ainda está andando.
        for (var i = 0; i < 8; i++)
        {
            var lado = (oco.Id + i) % 8;
            var dx = lado switch { 0 or 1 or 7 => -2, 3 or 4 or 5 => 2, _ => 0 };
            var dz = lado switch { 1 or 2 or 3 => -2, 5 or 6 or 7 => 2, _ => 0 };
            var c = portador.Celula with { X = portador.Celula.X + dx, Z = portador.Celula.Z + dz };
            if (!_navegacao.Mundo.Contem(c.X, c.Y, c.Z) || !_navegacao.PodeFicar(c) || OcoOcupa(c, oco)) continue;
            var reservado = false;
            foreach (var outro in _ocos)
                if (outro != oco && outro.Escoltando && outro.Rota.Count > 0 && outro.AlvoDaRota == c) { reservado = true; break; }
            if (!reservado) return c;
        }
        // Porta ou corredor: espera a vez, sem perder o alvo por sessenta segundos.
        return oco.Celula;
    }

    /// <summary>Na escolta, só interessa quem ameaça o portador ou o próprio Oco.</summary>
    private Gelmo? QuemEnfrenta(Oco oco, Oco portador)
    {
        Gelmo? perto = null;
        var menor = float.MaxValue;
        foreach (var gelmo in _gelmos)
        {
            if (gelmo.Desmaiado || gelmo.Voando || !(gelmo.Inimigo == oco || gelmo.Item is { Tipo: CristalDoCoracao } ||
                Navegacao.Distancia(gelmo.Celula, portador.Celula) <= 4f)) continue;
            var distancia = Navegacao.Distancia(gelmo.Celula, oco.Celula);
            if (distancia < menor) (perto, menor) = (gelmo, distancia);
        }
        return perto;
    }

    private bool OcoOcupa(Celula c, Oco? exceto)
    {
        foreach (var outro in _ocos)
            if (outro != exceto && (outro.Celula == c || outro.Desvio == c ||
                outro.Passo < outro.Rota.Count && outro.Rota[outro.Passo] == c)) return true;
        return false;
    }

    private static bool Junto(Celula a, Celula b) => Math.Abs(a.X - b.X) <= 1 && Math.Abs(a.Z - b.Z) <= 1 && Math.Abs(a.Y - b.Y) <= 1;

    /// <summary>Sem alvo ou sem caminho por tempo demais, a névoa se desfaz. O cristal, se estiver com ele, fica no chão.</summary>
    private void Perder(Oco oco)
    {
        oco.Perdido += DuracaoDoTick;
        if (oco.Perdido >= DesisteEm) Derrubar(oco);
    }

    /// <summary>Vale só enquanto <see cref="Golpeou"/> avisa: foi um inimigo que bateu ou jogou a pedra.</summary>
    public bool GolpeDeInimigo { get; private set; }

    private void AvisarGolpeDeInimigo(System.Numerics.Vector3 onde)
    {
        GolpeDeInimigo = true;
        Golpeou?.Invoke(onde);
        GolpeDeInimigo = false;
    }

    /// <summary>Devolve true no instante em que o golpe acerta.</summary>
    private bool Golpear(Oco oco, System.Numerics.Vector3 onde)
    {
        oco.Golpe = onde;
        oco.Tempo += DuracaoDoTick;
        if (oco.Tempo < oco.Tipo.Intervalo) return false;
        oco.Tempo = 0f;
        AvisarGolpeDeInimigo(onde);
        return true;
    }

    private void Arrancar(Oco oco, Celula alvo)
    {
        if (Portador() is not null) return;
        oco.Arrancando = true;
        oco.Tempo += DuracaoDoTick;
        Item? solto = null;
        foreach (var item in _itens)
            if (item is { Tipo: CristalDoCoracao, Quantidade: > 0, Carregador: null }) { solto = item; break; }
        if (oco.Tempo < (solto is null ? SegundosParaArrancar : SegundosParaPegar)) return;
        oco.Tempo = 0f;

        if (solto is not null)
        {
            TomarCristalSolto(solto);
        }
        else if (_postos.Find(p => p is { Tipo.Id: Coracao, SemCristal: false }) is { } caldeira) caldeira.SemCristal = true;
        else return;
        oco.ComCoracao = true;
        EsquecerRota(oco);
    }

    private void TomarCristalSolto(Item cristal)
    {
        CancelarAutomaticas(t => t.Item == cristal);
        if (_reservas.DonoDoItem(cristal) is { } dono) Bloquear(dono, Motivo.ItemIndisponivel);
        cristal.Quantidade = 0;
        Remover(cristal);
    }

    private void Avancar(Oco oco, Celula proxima)
    {
        if (!Pisa(proxima))
        {
            EsquecerRota(oco);
            return;
        }
        if (OcoOcupa(proxima, oco))
        {
            oco.EsperaPorPassagem += DuracaoDoTick;
            if (oco.EsperaPorPassagem >= 0.5f && Encostou(oco))
            {
                Span<(Celula Celula, float Custo)> vizinhos = stackalloc (Celula, float)[Navegacao.MaximoDeVizinhos];
                var total = _navegacao.Vizinhos(oco.Celula, vizinhos);
                for (var i = 0; i < total; i++)
                {
                    var c = vizinhos[(i + oco.Id % total) % total].Celula;
                    if (c == proxima || OcoOcupa(c, oco) || _portas.ContainsKey(c)) continue;
                    oco.Desvio = c;
                    EsquecerRota(oco);
                    break;
                }
            }
            return;
        }
        oco.EsperaPorPassagem = 0f;
        _barreiras.Clear();
        ListarBarreiras(oco.Celula, proxima, _barreiras);
        if (_barreiras.Count > 0)
        {
            // Isto não estava aqui quando ele escolheu o caminho.
            if (!oco.Previstas.Contains(proxima))
            {
                EsquecerRota(oco);
                oco.Desvio = null;
                return;
            }
            var barreira = _barreiras[0];
            if (float.IsPositiveInfinity(barreira.Resta)) EsquecerRota(oco);
            else if (Golpear(oco, barreira.Celula.Centro + new System.Numerics.Vector3(0, 0.5f, 0))) Danificar(barreira, oco.Tipo.Obra);
            return;
        }

        var naAgua = _navegacao.Agua.Cobre(proxima.X, proxima.Y, proxima.Z);
        var resta = (oco.ComCoracao ? oco.Tipo.VelocidadeComCoracao : oco.Tipo.Velocidade) * (naAgua || Agora < oco.GrudadoAte ? 0.5f : 1f) * DuracaoDoTick;
        var falta = proxima.Centro - oco.Posicao;
        var distancia = falta.Length();
        oco.Tempo = 0f;
        if (distancia > resta)
        {
            oco.Posicao += falta * (resta / distancia);
            return;
        }
        (oco.Posicao, oco.Celula) = (proxima.Centro, proxima);
        oco.Passo++;
        if (oco.Previstas.Remove(proxima)) AvisarDaPassagem(oco, proxima);
    }

    private bool Pisa(Celula c) =>
        (_navegacao.Cheio(c.X, c.Y - 1, c.Z) || _navegacao.TemPonte(c) || _navegacao.TemEscada(c) || Mundo.TemPiso(c)) && !_navegacao.FundoDemais(c);

    /// <summary>O que precisa cair para ir de uma célula à vizinha, na ordem em que ele bate.</summary>
    private void ListarBarreiras(Celula de, Celula para, List<Barreira> lista)
    {
        // A parede fina está na borda: é o primeiro que se bate.
        if (Mundo.TemParedes && (de.X != para.X) != (de.Z != para.Z))
        {
            var borda = Borda.Entre(de, para);
            for (var y = Math.Min(de.Y, para.Y) - (Mundo.AlturaDaParede - 1); y <= Math.Max(de.Y, para.Y) + 1; y++)
            {
                var aqui = borda with { Celula = borda.Celula with { Y = y } };
                if (Mundo.FinaEm(aqui) is not { } parede) continue;
                var resta = _catalogos!.Blocos[parede.Material].Dureza * ResistenciaPorDureza - _danosDeParede.GetValueOrDefault(aqui);
                lista.Add(new Barreira(para, null, resta, aqui));
            }
        }
        if (para.Y > de.Y) Bloco(de with { Y = de.Y + 2 });
        for (var y = Math.Max(para.Y + 1, de.Y + 1); y >= para.Y; y--) Bloco(para with { Y = y });

        var fechada = _portas.GetValueOrDefault(para);
        if (fechada is not null) lista.Add(new Barreira(para, fechada, fechada.Tipo.Porta!.Resistencia - fechada.Dano));
        else if (_navegacao.TemObstaculo(para))
        {
            Posto? posto = null;
            if (_lugares.ContainsKey(para))
                foreach (var candidato in _postos)
                    if (para.Y == candidato.Canto.Y && para.X >= candidato.Canto.X && para.X < candidato.Canto.X + candidato.Largura &&
                        para.Z >= candidato.Canto.Z && para.Z < candidato.Canto.Z + candidato.Profundidade)
                    { posto = candidato; break; }
            lista.Add(posto is { Tipo.Fixo: true } ? new Barreira(para, posto, float.PositiveInfinity)
                : posto is not null ? new Barreira(para, posto, ResistenciaDePosto - posto.Dano)
                : new Barreira(para, null, ResistenciaDePlanta - _danos.GetValueOrDefault(para)));
        }

        void Bloco(Celula c)
        {
            if (!_navegacao.Cheio(c.X, c.Y, c.Z)) return;
            // O dano se junta num lugar só, não importa em que parte da peça ele bate.
            c = Mundo.PecaEm(c)?.Ancora ?? c;
            var resta = c.Y < 1 || (Mundo.PecaEm(c)?.Celulas.Any(SobPostoFixo) ?? SobPostoFixo(c)) ? float.PositiveInfinity : (TipoEm(c)?.Dureza ?? 1f) * ResistenciaPorDureza - _danos.GetValueOrDefault(c);
            lista.Add(new Barreira(c, null, resta));
        }
    }

    private void Danificar(Barreira b, float golpe)
    {
        var caiu = b.Resta <= golpe;
        if (b.Parede is { } borda)
        {
            if (caiu) DerrubarFina(borda, 0.5f);
            else _danosDeParede[borda] = _danosDeParede.GetValueOrDefault(borda) + golpe;
            return;
        }
        if (b.Posto is { } posto)
        {
            posto.Dano += golpe;
            // Do que foi derrubado, só metade se aproveita.
            if (caiu) Retirar(posto, 0.5f);
            if (caiu) _portas.Remove(b.Celula);
            return;
        }
        if (!caiu)
        {
            _danos[b.Celula] = _danos.GetValueOrDefault(b.Celula) + golpe;
            return;
        }

        _danos.Remove(b.Celula);
        var c = b.Celula;
        if (!_navegacao.Cheio(c.X, c.Y, c.Z))
        {
            if (_obras.GetValueOrDefault(c) is { Tipo: TipoTarefa.Coletar } coletar) Encerrar(coletar);
            ColherPlanta(c);
            return;
        }
        Desmanchar(c);
    }

    /// <summary>Bloco posto pelos Gelmos, e não do terreno.</summary>
    private bool Construido(Celula c) => Mundo.PecaEm(c) is not null || TipoEm(c)?.BordaDaPeca == true;

    // Uma função por tipo, guardada: criar outra a cada busca encheria a memória no meio da luta.
    private readonly Dictionary<Conteudo.TipoInimigo, Func<Celula, List<(Celula Celula, float Custo)>, Passagem, int>> _passosPorTipo = [];

    private Func<Celula, List<(Celula Celula, float Custo)>, Passagem, int> PassosDe(Conteudo.TipoInimigo tipo) =>
        _passosPorTipo.TryGetValue(tipo, out var passosDele) ? passosDele : _passosPorTipo[tipo] = CriarPassos(tipo);

    private Func<Celula, List<(Celula Celula, float Custo)>, Passagem, int> CriarPassos(Conteudo.TipoInimigo tipo) => (c, passos, modo) => PassosDoOco(tipo, c, passos, modo);

    private int PassosDoOco(Conteudo.TipoInimigo tipo, Celula c, List<(Celula Celula, float Custo)> passos, Passagem modo)
    {
        Span<bool> livres = stackalloc bool[4];
        for (var i = 0; i < AoLado.Length; i++)
        {
            var lado = c with { X = c.X + AoLado[i].X, Z = c.Z + AoLado[i].Z };
            if (!_navegacao.Mundo.Contem(lado.X, lado.Y, lado.Z)) continue;
            livres[i] = _navegacao.PodeFicar(lado) && !_portas.ContainsKey(lado);
            if (Pisa(lado)) Tentar(lado);
            else if (!_navegacao.Cheio(lado.X, lado.Y, lado.Z))
                for (var y = lado.Y - 1; y >= Math.Max(1, lado.Y - QuedaMaximaDoOco); y--)
                {
                    if (!_navegacao.Cheio(lado.X, y - 1, lado.Z) && !Mundo.TemPiso(lado with { Y = y })) continue;
                    if (Pisa(lado with { Y = y })) Tentar(lado with { Y = y });
                    break;
                }
            // Um degrau: sobe no bloco que está na frente.
            if (_navegacao.Cheio(lado.X, lado.Y, lado.Z)) Tentar(lado with { Y = c.Y + 1 });
        }

        for (var x = 0; x < 2; x++)
        for (var z = 2; z < 4; z++)
        {
            var quina = c with { X = c.X + AoLado[x].X, Z = c.Z + AoLado[z].Z };
            if (livres[x] && livres[z] && _navegacao.PodeFicar(quina) && !_portas.ContainsKey(quina) && !Mundo.ParedeNaQuina(c, quina)) passos.Add((quina, 1.4142f));
        }
        // O corpo largo passa raspando no aperto, mas dá a volta se houver caminho com folga.
        if (tipo.Corpo > 1)
            for (var i = 0; i < passos.Count; i++) passos[i] = passos[i] with { Custo = passos[i].Custo + Aperto(passos[i].Celula) };
        return passos.Count;

        float Aperto(Celula onde)
        {
            var total = 0f;
            for (var dz = -1; dz <= 1; dz++)
            for (var dx = -1; dx <= 1; dx++)
                if ((dx != 0 || dz != 0) && _navegacao.Cheio(onde.X + dx, onde.Y + 1, onde.Z + dz)) total += 0.75f;
            return total;
        }

        void Tentar(Celula para)
        {
            _barreiras.Clear();
            ListarBarreiras(c, para, _barreiras);
            var custo = para.Y == c.Y ? 1f : 1.4f;
            if (_barreiras.Count > 0 && modo == Passagem.Andar) return;
            var (resta, inteiro) = (0f, 0f);
            foreach (var b in _barreiras)
            {
                if (float.IsPositiveInfinity(b.Resta)) return;
                if (b.Parede is not null) custo += MathF.Ceiling(b.Resta / tipo.Obra) * tipo.Intervalo * tipo.Velocidade;
                else if (b.Posto?.Tipo.Porta is { } porta)
                    custo += (porta.Resistencia >= PortaReforcada ? CustoDaPortaReforcada : CustoDaPorta) * b.Resta / porta.Resistencia;
                else if (b.Posto is null && _navegacao.Cheio(b.Celula.X, b.Celula.Y, b.Celula.Z) && Construido(b.Celula))
                {
                    // Um passo é uma camada, tenha ele um ou três blocos a tirar. O que já apanhou custa menos.
                    resta += b.Resta;
                    inteiro += (TipoEm(b.Celula)?.Dureza ?? 1f) * ResistenciaPorDureza;
                }
                else if (b.Posto is null && modo != Passagem.Cavar && _navegacao.Cheio(b.Celula.X, b.Celula.Y, b.Celula.Z)) return;
                else custo += MathF.Ceiling(b.Resta / tipo.Obra) * tipo.Intervalo * tipo.Velocidade;
            }
            if (inteiro > 0f) custo += CustoDoMuro * resta / inteiro;
            passos.Add((para, custo));
        }
    }

    /// <summary>Vale só enquanto <see cref="Golpeou"/> avisa: o golpe é a espada de um Gelmo acertando.</summary>
    public bool GolpeDeEspada { get; private set; }

    private void Ferir(Oco oco, float dano, bool espada = false)
    {
        oco.Vida -= dano;
        GolpeDeEspada = espada;
        Golpeou?.Invoke(oco.Posicao + new System.Numerics.Vector3(0, 0.5f * oco.Tipo.Altura, 0));
        GolpeDeEspada = false;
        if (oco.Vida <= 0f) Derrubar(oco);
    }

    internal void Derrubar(Oco oco)
    {
        if (!_ocos.Remove(oco)) return;
        if (oco.ComCoracao) CriarItem(CristalDoCoracao, oco.Celula);
        OcoCaiu?.Invoke(oco);
    }

    // ---- A volta do Coração ----

    /// <summary>A caldeira vazia só aceita o cristal; o resto segue a regra comum.</summary>
    private bool Recebe(Celula c, Item item) =>
        (item.Tipo == CristalDoCoracao && CaldeiraVazia(c) is not null || Cabe(c, item.Tipo)) && RecebeEncomenda(c, item);

    private Posto? CaldeiraVazia(Celula c) => _postos.Find(p => p.SemCristal && p.Saidas.Contains(c));

    private void DevolverCoracao()
    {
        foreach (var item in _itens)
        {
            if (item.Tipo != CristalDoCoracao || !Disponivel(item) || _tarefas.Exists(t => t.Item == item && t.Estado != EstadoTarefa.Concluida)) continue;
            if (_postos.Find(p => p.SemCristal) is not { } caldeira) return;
            Registrar(TipoTarefa.Levar, caldeira.Saidas[0], item, null, true).Propria = Prioridade.MuitoAlta;
            return;
        }
    }

    private bool Reacender(Item carga, Celula destino)
    {
        if (carga.Tipo != CristalDoCoracao || CaldeiraVazia(destino) is not { } caldeira) return false;
        caldeira.SemCristal = false;
        carga.Quantidade = 0;
        _itens.Remove(carga);
        return true;
    }
}
