namespace Simulacao.Colonia;

// Os Gelmos na luta: quem está perto larga o trabalho e enfrenta o Oco; quem perde desmaia e vai para a cama.
public sealed partial class Colonia
{
    /// <summary>Segundos entre dois golpes de perto, com qualquer arma.</summary>
    public const float IntervaloDoGolpe = 0.9f;
    private const float AlcanceDoAlarme = 12f;
    private const float AlcanceDaPerseguicao = 40f;
    private const double DuracaoDoDesmaio = 15;
    private const double EsperaSemCama = 10;
    private const float CuraNaCama = 2.5f;
    private const float CuraNoChao = 1f;
    private const float CuraDePe = 0.5f;
    private const float VidaParaLevantarDoChao = 60f;

    /// <summary>Manda o grupo atacar, de qualquer distância.</summary>
    public void OrdenarAtacar(IReadOnlyList<Gelmo> grupo, Oco oco)
    {
        foreach (var gelmo in grupo)
        {
            if (gelmo.Desmaiado || !_ocos.Contains(oco)) continue;
            CancelarOrdens(gelmo);
            gelmo.Parado = false;
            Enfrentar(gelmo, oco);
            gelmo.LutaOrdenada = true;
        }
    }

    /// <summary>Devolve true enquanto o Gelmo estiver ocupado com a luta ou caído.</summary>
    private bool Lutar(Gelmo gelmo)
    {
        if (gelmo.Desmaiado)
        {
            gelmo.Desmaiado = Agora < gelmo.DesmaiadoAte;
            return gelmo.Desmaiado;
        }
        if (TiroDe(gelmo) is { } tiro && Atirar(gelmo, tiro) is { } atirando) return atirando;
        if (gelmo.Inimigo is null)
        {
            Curar(gelmo);
            if (_ocos.Count == 0 || gelmo.Ferido || Agora < gelmo.SemLutarAte || gelmo.Item is { Tipo: CristalDoCoracao } ||
                (gelmo.Tarefa is { Dono: not null, Automatica: false } && !Avancando(gelmo)) || OcoQueProvoca(gelmo) is not { } perto)
            {
                if (gelmo.Voltar is not null && !gelmo.Ferido) VoltarAoLugar(gelmo);
                return false;
            }
            var daqui = gelmo.Celula;
            Enfrentar(gelmo, perto);
            if (gelmo.Postura == Postura.Defensiva) gelmo.Voltar ??= daqui;
        }

        var oco = gelmo.Inimigo!;
        if (!_ocos.Contains(oco) || (!gelmo.LutaOrdenada && Navegacao.Distancia(gelmo.Celula, oco.Celula) > AlcanceDaPerseguicao))
        {
            PararDeLutar(gelmo);
            return false;
        }

        if (LargaALuta(gelmo, oco))
        {
            PararDeLutar(gelmo);
            gelmo.SemLutarAte = Agora + 2;
            return false;
        }

        var alcance = AlcanceDe(gelmo);
        if (alcance > 1)
        {
            if (LutarDeLanca(gelmo, oco, alcance)) return true;
        }
        // Arma o golpe já na corrida: senão, quem foge andando nunca seria acertado.
        else if (Navegacao.Distancia(gelmo.Celula, oco.Celula) < 3f) gelmo.Golpe += DuracaoDoTick * Ritmo(gelmo);
        if (alcance == 1 && AoAlcance(gelmo.Celula, oco))
        {
            if (gelmo.Caminho.Count > 0 || gelmo.Busca != EstadoBusca.Nenhuma) LimparCaminho(gelmo);
            gelmo.Trabalho = DuracaoDoTick;
            if (gelmo.Golpe < IntervaloDoGolpe) return true;
            gelmo.Golpe = 0f;
            Ferir(oco, GolpeDe(gelmo) * ForcaDe(gelmo), ComEspada(gelmo));
            return true;
        }

        switch (gelmo.Busca)
        {
            case EstadoBusca.Falhou:
                // Do outro lado de um muro ou de uma porta trancada: volta ao trabalho e olha de novo depois.
                PararDeLutar(gelmo);
                gelmo.SemLutarAte = Agora + 5;
                return false;
            case EstadoBusca.Achou:
                gelmo.Caminho.Clear();
                gelmo.Caminho.AddRange(gelmo.Rota);
                (gelmo.Passo, gelmo.Busca) = (0, EstadoBusca.Nenhuma);
                break;
            case EstadoBusca.Nenhuma when gelmo.Passo < gelmo.Caminho.Count && (Junto(oco.Celula, gelmo.AlvoDaLuta) || alcance > 1 && AindaVaiPassar(oco, gelmo.AlvoDaLuta)):
                Andar(gelmo);
                break;
            case EstadoBusca.Nenhuma:
                IrAte(gelmo, oco);
                break;
        }
        return true;
    }

    private Oco? OcoPerto(Gelmo gelmo)
    {
        Oco? melhor = null;
        var menor = float.MaxValue;
        foreach (var oco in _ocos)
        {
            var distancia = Navegacao.Distancia(gelmo.Celula, oco.Celula);
            if (distancia < menor && distancia <= (oco.ComCoracao || oco.Arrancando ? AlcanceDaPerseguicao : AlcanceDoAlarme)) (melhor, menor) = (oco, distancia);
        }
        return melhor;
    }

    private void IrAte(Gelmo gelmo, Oco oco)
    {
        LimparCaminho(gelmo);
        var alcance = AlcanceDe(gelmo);
        // De lança, ele espera onde o inimigo vai passar: indo para onde ele está, chegaria sempre atrasado.
        var alvo = alcance > 1 ? OndeVaiPassar(gelmo, oco, alcance) : oco.Celula;
        gelmo.AlvoDaLuta = alvo;
        var volta = new List<Celula>();
        var vagas = new List<Celula>();
        // Em volta do corpo dele, na distância da arma; sem espaço, mais perto.
        for (var raio = oco.Tipo.Corpo + alcance - 1; raio >= 1 && volta.Count == 0; raio--)
        for (var dy = -1; dy <= 1; dy++)
        for (var dz = -raio; dz <= raio; dz++)
        for (var dx = -raio; dx <= raio; dx++)
        {
            if (raio > 1 && Math.Max(Math.Abs(dx), Math.Abs(dz)) < raio) continue;
            var c = new Celula(alvo.X + dx, alvo.Y + dy, alvo.Z + dz);
            if (!_navegacao.PodeFicar(c) || alvo == oco.Celula && !AoAlcance(c, oco, alcance) || alvo != oco.Celula && raio == oco.Tipo.Corpo + alcance - 1 && Longe(c, alvo.Centro) > raio + 0.5f) continue;
            volta.Add(c);
            // Cada um no seu lugar em volta dele.
            if (c != alvo && !_gelmos.Exists(g => g != gelmo && g.Inimigo == oco && (g.Caminho.Count > 0 ? g.Caminho[^1] : g.Celula) == c)) vagas.Add(c);
        }
        if (volta.Count == 0) gelmo.Busca = EstadoBusca.Falhou;
        else _buscador.Pedir(gelmo, gelmo.Celula, vagas.Count > 0 ? vagas : volta, true);
    }

    private void Enfrentar(Gelmo gelmo, Oco oco)
    {
        LargarTudo(gelmo);
        LimparCaminho(gelmo);
        (gelmo.Inimigo, gelmo.LutaOrdenada, gelmo.Motivo) = (oco, false, Motivo.Nenhum);
    }

    private void PararDeLutar(Gelmo gelmo)
    {
        if (gelmo.Inimigo is null) return;
        (gelmo.Inimigo, gelmo.LutaOrdenada) = (null, false);
        LimparCaminho(gelmo);
    }

    /// <summary>A tarefa volta para o quadro, e o que estava nas mãos fica no chão.</summary>
    private void LargarTudo(Gelmo gelmo)
    {
        if (gelmo.Tarefa is { } tarefa)
        {
            if (tarefa is { Automatica: true, Dono: not null }) Concluir(tarefa);
            else Soltar(tarefa, EstadoTarefa.Livre);
        }
        if (gelmo.Item is { } carga)
        {
            gelmo.Item = null;
            PorNoChao(carga, gelmo.Celula, true);
        }
        LimparCaminho(gelmo);
    }

    private bool ComEspada(Gelmo gelmo) =>
        gelmo.Equipamentos.TryGetValue("mao_d", out var arma) && _tiposDeItem![arma.Tipo].Forma.StartsWith("espada");

    private void Ferir(Gelmo gelmo, float dano)
    {
        gelmo.Vida -= dano * (1f - DefesaDe(gelmo));
        if (gelmo.Vida > 0f) return;
        PararDeLutar(gelmo);
        LargarTudo(gelmo);
        (gelmo.Vida, gelmo.Desmaiado, gelmo.Ferido, gelmo.DesmaiadoAte) = (1f, true, true, Agora + DuracaoDoDesmaio);
    }

    private void Curar(Gelmo gelmo)
    {
        if (gelmo.Vida >= 100f && !gelmo.Ferido) return;
        // Na cama, quem cura é a tarefa de descansar.
        var cura = !gelmo.Ferido ? CuraDePe : gelmo.Tarefa is null ? CuraNoChao : 0f;
        gelmo.Vida = Math.Min(100f, gelmo.Vida + cura * DuracaoDoTick);
        if (gelmo.Ferido && gelmo.Tarefa is null && gelmo.Vida >= VidaParaLevantarDoChao) gelmo.Ferido = false;
    }

    /// <summary>Vai para a cama livre mais próxima. Sem cama, descansa onde está, mais devagar.</summary>
    private void IrDescansar(Gelmo gelmo)
    {
        if (Agora < gelmo.ProximoDescanso) return;
        gelmo.ProximoDescanso = Agora + EsperaSemCama;
        Celula? cama = null;
        var menor = float.MaxValue;
        foreach (var posto in _postos)
        {
            if (posto is not { Pronto: true, Tipo.Cama: true }) continue;
            var leito = posto.Canto;
            var distancia = Navegacao.Distancia(gelmo.Celula, leito);
            if (distancia >= menor || !_navegacao.PodeFicar(leito) || _tarefas.Exists(t => t.Tipo == TipoTarefa.Descansar && t.Ativa && t.Destino == leito)) continue;
            (cama, menor) = (leito, distancia);
        }
        if (cama is { } destino) Aceitar(gelmo, Registrar(TipoTarefa.Descansar, destino, null, gelmo, true, "indo para a cama"));
    }

    private void Descansar(Gelmo gelmo, Tarefa tarefa)
    {
        gelmo.Trabalho = DuracaoDoTick;
        RegistrarProgresso(gelmo);
        gelmo.Vida = Math.Min(100f, gelmo.Vida + CuraNaCama * DuracaoDoTick);
        if (gelmo.Vida < 100f) return;
        gelmo.Ferido = false;
        Concluir(tarefa);
    }
}
