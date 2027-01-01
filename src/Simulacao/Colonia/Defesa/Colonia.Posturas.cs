namespace Simulacao.Colonia;

/// <summary>Agressiva persegue quem vê; defensiva revida e volta; sem atirar, só se defende de quem encosta.</summary>
public enum Postura { Agressiva, Defensiva, SemAtirar }

// Posturas e o "mover atacando". O ataque mandado à mão passa por cima de tudo isto.
public sealed partial class Colonia
{
    /// <summary>Até que distância quem defende vai atrás de um inimigo, e quanto pode se afastar do lugar dele.</summary>
    private const float AlcanceDaDefesa = 4f;
    private const float FolegoDaDefesa = 7f;

    public void OrdenarPostura(IReadOnlyList<Gelmo> grupo, Postura postura)
    {
        foreach (var gelmo in grupo)
        {
            gelmo.Postura = postura;
            gelmo.Voltar = null;
            if (!gelmo.LutaOrdenada) PararDeLutar(gelmo);
        }
    }

    /// <summary>Como ir até um lugar, mas parando para lutar com quem aparecer; depois segue.</summary>
    public void OrdenarAvancar(IReadOnlyList<Gelmo> grupo, Celula destino)
    {
        OrdenarIr(grupo, destino);
        foreach (var gelmo in grupo) gelmo.Avanco = _tarefas.LastOrDefault(t => t.Dono == gelmo && t.Tipo == TipoTarefa.Ir);
    }

    private bool Avancando(Gelmo gelmo) => gelmo.Avanco is { Estado: not EstadoTarefa.Concluida } ordem && _tarefas.Contains(ordem);

    private Postura PosturaAgora(Gelmo gelmo) => Avancando(gelmo) ? Postura.Agressiva : gelmo.Postura;

    /// <summary>O inimigo com que ele vai se meter por conta própria, conforme a postura.</summary>
    private Oco? OcoQueProvoca(Gelmo gelmo)
    {
        var postura = PosturaAgora(gelmo);
        if (postura == Postura.SemAtirar) return _ocos.Find(o => AoAlcance(gelmo.Celula, o));
        var perto = OcoPerto(gelmo);
        return perto is not null && postura == Postura.Defensiva && Navegacao.Distancia(gelmo.Celula, perto.Celula) > AlcanceDaDefesa ? null : perto;
    }

    /// <summary>A luta passou do que a postura permite?</summary>
    private bool LargaALuta(Gelmo gelmo, Oco oco) => !gelmo.LutaOrdenada && PosturaAgora(gelmo) switch
    {
        Postura.SemAtirar => !AoAlcance(gelmo.Celula, oco),
        Postura.Defensiva => gelmo.Voltar is { } lugar && Navegacao.Distancia(gelmo.Celula, lugar) > FolegoDaDefesa,
        _ => false,
    };

    private void VoltarAoLugar(Gelmo gelmo)
    {
        if (gelmo.Voltar is not { } lugar) return;
        gelmo.Voltar = null;
        if (lugar == gelmo.Celula || !_navegacao.PodeFicar(lugar) || gelmo.Tarefa is { Dono: not null }) return;
        if (gelmo.Tarefa is { } servico) Soltar(servico, EstadoTarefa.Livre);
        Aceitar(gelmo, Registrar(TipoTarefa.Ir, lugar, null, gelmo, true, "voltando ao lugar"));
    }
}
