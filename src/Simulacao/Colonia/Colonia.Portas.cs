namespace Simulacao.Colonia;

// Portas: passagem livre para os Gelmos, ou trancada pelo jogador.
public sealed partial class Colonia
{
    /// <summary>Tranca ou destranca. Numa porta ainda em obra, vale assim que ela ficar pronta.</summary>
    public void Trancar(Posto posto, bool trancada)
    {
        if (posto.Tipo.Porta is null || posto.Trancada == trancada || !_postos.Contains(posto)) return;
        posto.Trancada = trancada;
        if (!posto.Pronto) return;
        if (trancada)
        {
            FecharVao(posto);
            return;
        }

        foreach (var c in posto.Vao()) _navegacao.TirarObstaculo(c);
        foreach (var c in posto.Vao()) _buscador.AoMudarBloco(c.X, c.Y, c.Z);
        TestarDeNovo(m => m is Motivo.SemCaminho or Motivo.PortaTrancada or Motivo.SemEspaco or Motivo.DestinoInvalido);
    }

    // Quem está no vão dá um passo para o lado, e quem ia passar procura outro caminho.
    private void FecharVao(Posto posto)
    {
        foreach (var c in posto.Vao()) _navegacao.PorObstaculo(c);
        foreach (var c in posto.Vao())
        {
            _buscador.AoMudarBloco(c.X, c.Y, c.Z);
            foreach (var gelmo in _gelmos)
                if (gelmo.Tarefa is not null && gelmo.Busca != EstadoBusca.Pendente && gelmo.Caminho.IndexOf(c) >= gelmo.Passo) BuscarCaminho(gelmo);
        }
    }

    private static readonly (int X, int Z)[] AoLado = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private bool TocaPortaTrancada(HashSet<Celula> regiao) =>
        _postos.Exists(p => p is { Trancada: true, Pronto: true } &&
            p.Vao().Any(c => AoLado.Any(l => regiao.Contains(c with { X = c.X + l.X, Z = c.Z + l.Z }))));

    /// <summary>Há uma porta trancada com um lado ao alcance do Gelmo e o outro não.</summary>
    private bool PortaTrancadaSepara(Gelmo gelmo)
    {
        if (!_buscador.ConheceRegiao(gelmo.Celula)) return false;
        foreach (var posto in _postos)
        {
            if (posto is not { Trancada: true, Pronto: true }) continue;
            bool alcanca = false, separa = false;
            foreach (var c in posto.Vao())
            foreach (var (dx, dz) in AoLado)
            {
                var lado = c with { X = c.X + dx, Z = c.Z + dz };
                if (!_navegacao.PodeFicar(lado)) continue;
                if (_buscador.Alcancavel(lado)) alcanca = true;
                else separa = true;
            }
            if (alcanca && separa) return true;
        }
        return false;
    }
}
