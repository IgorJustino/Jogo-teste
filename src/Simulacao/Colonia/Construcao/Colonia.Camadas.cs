using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>
/// Num túnel, em vez de camadas, são fatias: a frente avança inteira.
/// Cava-se uma camada de cada vez. As ordens de cavar que se encostam formam um grupo, e o que está mais embaixo espera acabar a camada de cima.
/// Só segura o grupo quem pode ser cavado agora: um bloco sem caminho, parado ou debaixo de uma árvore não trava o resto.
/// </summary>
public sealed partial class Colonia
{
    // De cima para baixo; o grupo de cada ordem fica em Tarefa.Grupo.
    private readonly List<Tarefa> _aCavar = [];
    private readonly Stack<Tarefa> _aVisitar = [];
    private int[] _camadas = [], _restam = [];
    private int _grupos, _gruposVivos;
    private bool _mudouOQueCavar = true;
    private long _camadasEm = -1;

    private bool AguardaCamadaDeCima(Tarefa tarefa, Peca? peca)
    {
        if (_mudouOQueCavar) Agrupar();
        if (_camadasEm != _tick) AcharCamadas();
        return tarefa.Grupo >= 0 && Topo(tarefa, peca) < _camadas[tarefa.Grupo];
    }

    /// <summary>A camada da ordem; num túnel, a fatia: quanto mais perto da entrada, mais cedo.</summary>
    private static int Topo(Tarefa tarefa, Peca? peca)
    {
        if (tarefa.Ramo > 0) return -tarefa.Fatia;
        var topo = tarefa.Destino.Y;
        if (peca is not null)
            foreach (var c in peca.Celulas) topo = Math.Max(topo, c.Y);
        return topo;
    }

    private void Agrupar()
    {
        (_mudouOQueCavar, _camadasEm, _grupos) = (false, -1, 0);
        _aCavar.Clear();
        foreach (var tarefa in _obras.Values)
        {
            if (tarefa.Tipo != TipoTarefa.Cavar) continue;
            tarefa.Grupo = -1;
            _aCavar.Add(tarefa);
        }
        foreach (var tarefa in _aCavar)
        {
            if (tarefa.Grupo >= 0) continue;
            tarefa.Grupo = _grupos;
            _aVisitar.Push(tarefa);
            while (_aVisitar.TryPop(out var atual))
            {
                if (Mundo.PecaEm(atual.Destino) is not { } peca) VisitarVizinhas(atual, atual.Destino);
                else foreach (var c in peca.Celulas) VisitarVizinhas(atual, c);
            }
            _grupos++;
        }
        _aCavar.Sort((a, b) => Topo(b, Mundo.PecaEm(b.Destino)).CompareTo(Topo(a, Mundo.PecaEm(a.Destino))));
        if (_camadas.Length < _grupos) (_camadas, _restam) = (new int[_grupos * 2], new int[_grupos * 2]);
        Array.Clear(_restam);
        foreach (var tarefa in _aCavar) _restam[tarefa.Grupo]++;
        _gruposVivos = _grupos;
    }

    /// <summary>Um bloco a menos não refaz os grupos: num buraco grande, isso custaria caro a cada bloco cavado.</summary>
    private void TirarDoGrupo(Tarefa tarefa)
    {
        if (_mudouOQueCavar || tarefa.Grupo < 0 || !_aCavar.Remove(tarefa)) return;
        if (--_restam[tarefa.Grupo] == 0) _gruposVivos--;
        tarefa.Grupo = -1;
    }

    private void VisitarVizinhas(Tarefa de, Celula c)
    {
        foreach (var (dx, dy, dz) in (ReadOnlySpan<(int, int, int)>)[(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)])
        {
            if (CavarEm(new(c.X + dx, c.Y + dy, c.Z + dz)) is not { Grupo: < 0 } outra || outra.Ramo != de.Ramo || (de.Ramo > 0 && outra.Setor != de.Setor)) continue;
            outra.Grupo = _grupos;
            _aVisitar.Push(outra);
        }
    }

    /// <summary>A camada em que cada grupo está agora. Uma vez por tick, porque uma ordem pode travar ou ser parada a qualquer hora.</summary>
    private void AcharCamadas()
    {
        _camadasEm = _tick;
        Array.Fill(_camadas, int.MinValue, 0, _grupos);
        var faltam = _gruposVivos;
        foreach (var tarefa in _aCavar)
        {
            // A lista vem de cima para baixo: a primeira ordem que serve já é a camada do grupo.
            if (faltam == 0) break;
            if (_camadas[tarefa.Grupo] != int.MinValue) continue;
            var peca = Mundo.PecaEm(tarefa.Destino);
            if (!SeguraACamada(tarefa, peca)) continue;
            _camadas[tarefa.Grupo] = Topo(tarefa, peca);
            faltam--;
        }
    }

    private bool SeguraACamada(Tarefa tarefa, Peca? peca)
    {
        if (tarefa.Ativa) return true;
        if (!Anda(tarefa)) return false;
        if (peca is null) return Livre(tarefa.Destino) && Exposto(tarefa);
        var exposta = false;
        foreach (var c in peca.Celulas)
        {
            if (!Livre(c)) return false;
            exposta |= Exposto(c);
        }
        return exposta;

        bool Anda(Tarefa t) => t.Estado != EstadoTarefa.Bloqueada && t.Motivo is Motivo.Nenhum or Motivo.AguardaCamada && (t.Dono is not null || Nivel(t) != (int)Prioridade.Parada);

        // A planta marcada para sair ainda conta como parte da camada, enquanto alguém puder tirá-la.
        bool Livre(Celula c)
        {
            var acima = c with { Y = c.Y + 1 };
            return _obras.GetValueOrDefault(acima) is { Tipo: TipoTarefa.Coletar } coleta ? coleta.Ativa || Anda(coleta) : tarefa.Ramo > 0 || !MarcadoAcima(c);
        }
    }
}
