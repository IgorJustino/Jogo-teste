namespace Simulacao.Colonia;

// Quem não tem o que fazer passeia em volta da árvore-mãe, para, senta e se levanta. E quem está no chão leva um tempo para ficar em pé.
public sealed partial class Colonia
{
    /// <summary>Segundos para sair de deitado até ficar em pé; de sentado, a metade.</summary>
    public const float DuracaoDeLevantar = 1.5f;

    private const float VelocidadeDoPasseio = 1.3f;
    private const int PasseioMinimo = 3, PasseioMaximo = 8, DesnivelDoPasseio = 3;
    // Quanto espera antes de sair a passeio: entre uma tarefa e outra não vale a pena, e quem foi mandado a um lugar fica um pouco nele.
    private const double EsperaDoPasseio = 2.5, EsperaDepoisDaOrdem = 20;

    /// <summary>Leva o corpo de deitado (0) a sentado (0,5) e em pé (1). Devolve true enquanto isso o impede de fazer outra coisa.</summary>
    private bool Erguer(Gelmo gelmo)
    {
        if (gelmo.Tarefa is not null || gelmo.Inimigo is not null)
        {
            gelmo.Sentado = gelmo.Passeando = false;
            gelmo.ProximoPasseio = Agora + EsperaDoPasseio;
        }
        else if (_ocos.Count > 0) gelmo.Sentado = false;

        if (gelmo.Deitado)
        {
            // Da cama ele sai direto em pé.
            gelmo.Levantada = gelmo.Tarefa?.Tipo == TipoTarefa.Descansar ? 1f : 0f;
            return false;
        }
        const float passo = DuracaoDoTick / DuracaoDeLevantar;
        if (gelmo.Sentado && gelmo.Levantada >= 0.5f)
        {
            gelmo.Levantada = Math.Max(0.5f, gelmo.Levantada - passo);
            return false;
        }
        if (gelmo.Levantada >= 1f || (gelmo.Tonto && gelmo.TontoAte - Agora > DuracaoDeLevantar * (1f - gelmo.Levantada))) return false;
        gelmo.Levantada = Math.Min(1f, gelmo.Levantada + passo);
        if (gelmo.Tarefa is not null) RegistrarProgresso(gelmo);
        return gelmo.Levantada < 1f;
    }

    private void Passear(Gelmo gelmo)
    {
        if (gelmo.Item is not null || gelmo.Ferido || _ocos.Count > 0 || SoLuta(gelmo) || _postos.Find(p => p.Tipo.Id == Coracao) is not { } arvore)
        {
            if (gelmo.Passeando) LimparCaminho(gelmo);
            gelmo.Passeando = gelmo.Sentado = false;
            return;
        }

        switch (gelmo.Busca)
        {
            case EstadoBusca.Pendente:
                return;
            case EstadoBusca.Falhou:
                LimparCaminho(gelmo);
                gelmo.ProximoPasseio = Agora + 5;
                return;
            case EstadoBusca.Achou:
                gelmo.Caminho.Clear();
                gelmo.Caminho.AddRange(gelmo.Rota);
                (gelmo.Passo, gelmo.Busca, gelmo.Passeando) = (0, EstadoBusca.Nenhuma, true);
                return;
        }
        if (gelmo.Passo < gelmo.Caminho.Count)
        {
            Andar(gelmo);
            return;
        }

        var sorte = Sortear(gelmo);
        if (gelmo.Passeando)
        {
            // Chegou: metade das vezes senta um pouco.
            LimparCaminho(gelmo);
            (gelmo.Passeando, gelmo.Sentado) = (false, sorte % 2 == 0);
            gelmo.ProximoPasseio = Agora + (gelmo.Sentado ? 9 + sorte / 2 % 12 : 2 + sorte / 2 % 5);
            return;
        }
        if (Agora < gelmo.ProximoPasseio) return;
        if (gelmo.Sentado)
        {
            (gelmo.Sentado, gelmo.ProximoPasseio) = (false, Agora + DuracaoDeLevantar + sorte % 3);
            return;
        }

        gelmo.ProximoPasseio = Agora + 1;
        var (seno, cosseno) = MathF.SinCos(sorte % 360 * MathF.PI / 180f);
        var raio = PasseioMinimo + sorte / 360 % (PasseioMaximo - PasseioMinimo + 1);
        var meio = new Celula(arvore.Canto.X + arvore.Largura / 2, arvore.Canto.Y, arvore.Canto.Z + arvore.Profundidade / 2);
        int x = meio.X + (int)MathF.Round(cosseno * raio), z = meio.Z + (int)MathF.Round(seno * raio);
        if (!Mundo.Contem(x, meio.Y, z)) return;
        var lugar = _navegacao.Assentar(new Celula(x, meio.Y, z));
        if (!_navegacao.PodeFicar(lugar) || Math.Abs(lugar.Y - meio.Y) > DesnivelDoPasseio || Math.Max(Math.Abs(lugar.X - x), Math.Abs(lugar.Z - z)) > 1 ||
            lugar == gelmo.Celula || _reservas.DonoDaPosicao(lugar) is not null ||
            _gelmos.Exists(g => g != gelmo && (g.Celula == lugar || (g.Passeando && g.Caminho.Count > 0 && g.Caminho[^1] == lugar)))) return;
        _buscador.Pedir(gelmo, gelmo.Celula, [lugar], false);
    }

    /// <summary>Número que parece solto, mas sai igual se a mesma partida for repetida.</summary>
    private int Sortear(Gelmo gelmo)
    {
        var n = unchecked((uint)_tick * 2654435761u ^ (uint)gelmo.Id * 40503u);
        n = unchecked((n ^ n >> 15) * 2246822519u);
        return (int)((n ^ n >> 13) & 0x7fffffff);
    }
}
