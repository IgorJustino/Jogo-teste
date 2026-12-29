namespace Simulacao.Colonia;

// O que muda na colônia quando a água sobe, desce ou chega.
public sealed partial class Colonia
{
    private const int TicksPorPassoDaAgua = TicksPorSegundo / Terreno.Agua.PassosPorSegundo;
    private const float VelocidadeNaAgua = 1.2f;

    public Terreno.Agua Agua => _navegacao.Agua;

    private void CorrerAgua()
    {
        var agua = _navegacao.Agua;
        agua.Avancar();
        if (agua.Mudancas.Count == 0) return;

        foreach (var (x, z, de, ate) in agua.Mudancas)
            for (var y = de; y <= ate; y++)
            {
                var c = new Celula(x, y, z);
                _buscador.AoMudarBloco(x, y, z);
                if (_navegacao.PodeFicar(c)) continue;

                foreach (var gelmo in _gelmos)
                    if (gelmo.Tarefa is not null && gelmo.Busca != EstadoBusca.Pendente && gelmo.Caminho.IndexOf(c) >= gelmo.Passo) BuscarCaminho(gelmo);
                // O que estava no chão boia até a margem.
                if (!_itensNoChao.Remove(c, out var item)) continue;
                PorNoChao(item, c);
                if (_reservas.DonoDoItem(item)?.Executor is { } dono) BuscarCaminho(dono);
            }
        agua.Mudancas.Clear();
        TestarDeNovo(m => m is Motivo.SemCaminho or Motivo.SemEspaco or Motivo.DestinoInvalido);
    }

    /// <summary>Pego por água funda, vai direto para a margem mais próxima. Devagar, mas sem se afogar.</summary>
    private bool SairDaAgua(Gelmo gelmo)
    {
        if (_navegacao.FundoDemais(gelmo.Celula))
        {
            var margem = _navegacao.Assentar(gelmo.Celula);
            if (_navegacao.PodeFicar(margem))
            {
                (gelmo.Celula, gelmo.Nadando) = (margem, true);
                if (gelmo.Tarefa is not null) BuscarCaminho(gelmo);
            }
        }
        if (!gelmo.Nadando) return false;

        if (gelmo.Tarefa is not null) RegistrarProgresso(gelmo);
        var falta = gelmo.Celula.Centro - gelmo.Posicao;
        var passo = VelocidadeNaAgua * DuracaoDoTick;
        gelmo.Nadando = falta.Length() > passo;
        gelmo.Posicao = gelmo.Nadando ? gelmo.Posicao + falta * (passo / falta.Length()) : gelmo.Celula.Centro;
        return gelmo.Nadando;
    }
}
