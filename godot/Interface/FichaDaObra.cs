using System;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>O que aparece ao clicar numa silhueta: o que é, o material, o setor, a prioridade e quem trabalha nela.</summary>
public partial class FichaDaObra : JanelaViva
{
    private const float Largura = 372;

    private Colonia _colonia = null!;
    private Catalogos _catalogos = null!;
    private Estoque _estoque = null!;
    private PainelSetores _setores = null!;
    private Panel _corpo = null!;

    public Tarefa? Tarefa { get; private set; }
    public Posto? Posto { get; private set; }

    public void Iniciar(Colonia colonia, Catalogos catalogos, Estoque estoque, PainelSetores setores)
    {
        (_colonia, _catalogos, _estoque, _setores, Visible) = (colonia, catalogos, estoque, setores, false);
        MouseFilter = MouseFilterEnum.Ignore;
        Position = new Vector2(1090, 176);
        _corpo = Estilo.Painel(this, 0, 0, Largura, 300);
    }

    public void Fechar() => (Visible, Tarefa, Posto) = (false, null, null);

    public void Mostrar(Tarefa tarefa) => Abrir(tarefa, null);
    public void Mostrar(Posto posto) => Abrir(null, posto.Principal ?? posto);

    private void Abrir(Tarefa? tarefa, Posto? posto)
    {
        (Tarefa, Posto, Visible) = (tarefa, posto, true);
        Renovar();
    }

    private Setor? Setor => Tarefa?.Setor ?? Posto?.Setor;
    private Prioridade? Propria => Tarefa is { } t ? t.Propria : Posto!.Propria;

    private void Definir(Prioridade? prioridade)
    {
        if (Tarefa is { } tarefa) _colonia.DefinirPrioridade(tarefa, prioridade);
        else if (Posto is { } posto) _colonia.DefinirPrioridade(posto, prioridade);
        Renovar();
    }

    private (string Texto, bool Problema) Estado()
    {
        var (andando, motivo) = Tarefa is { } t ? (t.Ativa, t.Motivo) : _colonia.EstadoDaObra(Posto!);
        var parada = (Propria ?? Setor?.Prioridade) == Prioridade.Parada;
        return andando ? ("Um Gelmo está nela", false) : parada ? ("Interrompida", true) : motivo == Motivo.Nenhum ? ("Na fila", false) : (Pecas.Maiuscula(motivo.Texto()), true);
    }

    private (string Item, int Ha, int Total)[] Materiais() =>
        Tarefa is { } t ? t.Tipo == TipoTarefa.Construir ? [(_colonia.MaterialDaObra(t.Peca), t.Entregues, t.Peca?.Forma.Custo ?? 1)] : []
            : [.. (Posto!.Tipo.Custo ?? []).Select(c => (c.Key, _colonia.Entregue(Posto, c.Key), c.Value))];

    protected override string Resumir()
    {
        if (Armazem is { } armazem && _colonia.Postos.Contains(armazem)) return $"{armazem.Id} {armazem.SoAceita ?? "*"} {_colonia.EsperandoSair(armazem)}";
        if (Tarefa is { } t ? t.Estado == EstadoTarefa.Concluida || !_colonia.Tarefas.Contains(t) : Posto is not { Pronto: false } p || !_colonia.Postos.Contains(p))
        {
            Fechar();
            return "";
        }
        var setor = Setor;
        return $"{Tarefa?.Id} {Posto?.Id} {Estado()} {Propria} {setor?.Id} {setor?.Nome} {setor?.Prioridade} {(setor is null ? 0 : _setores.Resumo(setor).Gelmos)} {_colonia.SemSetor} {_colonia.Setores.Count} "
            + string.Join(" ", Materiais().Select(m => $"{m} {_estoque.De(m.Item)}"));
    }

    protected override void Montar()
    {
        Estilo.Esvaziar(_corpo);
        if (Armazem is { } armazem)
        {
            MontarArmazem(armazem);
            return;
        }
        var servico = Tarefa?.Servico ?? (Posto is { Ponte: not null } ? "ponte" : Posto is { } p ? "posto:" + p.Tipo.Id : "cavar");
        var (nome, icone) = Pecas.Servico(_catalogos, servico);
        var tipo = Tarefa?.Tipo;
        if (servico == "cavar") nome = "Cavar aqui";
        var y = Pecas.Titulo(_corpo, Largura, icone, nome, Fechar, tipo switch
        {
            null or TipoTarefa.Construir => "em obra", TipoTarefa.Reparar => "a consertar", TipoTarefa.Plantar => "a plantar",
            TipoTarefa.Coletar when Tarefa!.Categoria == Categoria.Cortar => "a cortar", TipoTarefa.Coletar => "a colher", _ => "",
        }) + 6;

        var descricao = BarraDeOrdens.Descricao(servico == "ponte" ? "ponte" : servico);
        if (descricao != "")
        {
            var texto = Estilo.Texto(_corpo, descricao, 12, y, Largura - 24, 40, 15);
            texto.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            // O rótulo se alarga para caber o texto antes de quebrar linhas; agora volta à largura certa.
            texto.Size = new Vector2(Largura - 24, 40);
            y += 46;
        }

        var materiais = Materiais();
        var total = materiais.Sum(m => m.Total);
        var (estado, problema) = Estado();
        Pecas.Risco(_corpo, y, Largura);
        if (total > 0) Pecas.Barra(_corpo, 12, y + 15, 120, 10, materiais.Sum(m => m.Ha) / (float)total);
        var x = total > 0 ? 142 : 12;
        Estilo.Texto(_corpo, estado, x, y + 6, Largura - 12 - x, 28, 15, problema ? Estilo.Alerta : Estilo.Fraca).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        y += 38;
        foreach (var (item, ha, precisa) in materiais)
        {
            var guardado = _estoque.De(item);
            Pecas.Linha(_corpo, y, Largura, Estilo.Icone(item), Pecas.Maiuscula(_catalogos.Itens[item].Nome), ha, precisa, ha >= precisa ? "" : $"{guardado} na colônia", guardado < precisa - ha);
            y += 30;
        }
        y += 6;

        if (Setor is { } setor)
        {
            Pecas.Risco(_corpo, y, Largura);
            y += 8;
            Pecas.Marca(_corpo, setor, 12, y + 8);
            Estilo.Texto(_corpo, "Setor: " + setor.Nome, 32, y, 190, 28).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            var iguais = _colonia.Setores.Where(s => s.Tipo == setor.Tipo).ToList();
            if (iguais.Count > 1) Pecas.Botao(_corpo, "Trocar", null, 228, y, () => Mudar(iguais[(iguais.IndexOf(setor) + 1) % iguais.Count]), "Passar esta obra para o setor seguinte", largura: 64);
            Pecas.Botao(_corpo, "Abrir", null, 298, y, () => _setores.Abrir(setor), "Ver o setor inteiro", largura: 62);
            y += 36;
        }

        Pecas.Risco(_corpo, y, Largura);
        y += 8;
        var vale = Propria ?? Setor?.Prioridade ?? Prioridade.Normal;
        x = 12;
        var fim = Pecas.Botao(_corpo, "Igual ao setor", null, x, y, () => Definir(null), "Segue a prioridade do setor", Propria is null) + 6;
        Pecas.Botao(_corpo, "Só para esta obra", null, fim, y, () => Definir(vale), "Prioridade própria, que vale mais que a do setor", Propria is not null);
        y += 36;
        Estilo.Texto(_corpo, "Prioridade", 12, y, 100, 20, 14, Estilo.Fraca);
        Estilo.Texto(_corpo, Pecas.Niveis[(int)vale].Nome, 200, y, Largura - 212, 20, 15, Pecas.Niveis[(int)vale].Cor, HorizontalAlignment.Right);
        y += 23;
        Pecas.Prioridades(_corpo, 12, y, Largura - 24, 34, vale, p => Definir(p));
        y += 44;

        if (Setor is { } dela)
        {
            Pecas.Risco(_corpo, y, Largura);
            y += 7;
            var gelmos = _setores.Resumo(dela).Gelmos;
            Estilo.Figura(_corpo, Estilo.Icone("gelmo"), 12, y + 2, 26);
            Pecas.Dupla(_corpo, "Gelmos no setor", $"{_colonia.SemSetor} sem setor", 44, y, 30);
            Pecas.MaisOuMenos(_corpo, Largura - 102, y + 1, gelmos, gelmos > 0 ? () => { _colonia.Dispensar(dela); Contar(); } : null, _colonia.SemSetor > 0 ? () => { _colonia.Designar(dela); Contar(); } : null, "Gelmos do setor desta obra");
            y += 38;
        }

        Pecas.Risco(_corpo, y, Largura);
        Pecas.Botao(_corpo, "Desfazer", "lixo", Largura - 120, y + 8, Desfazer, "Desmarca só esta obra. O material volta para o chão", largura: 108);
        y += 45;
        _corpo.Size = new Vector2(Largura, y);
    }

    private Posto? Armazem => Posto is { Pronto: true, Tipo.Universal: true } p ? p : null;

    /// <summary>O armazém pronto: o que ele aceita.</summary>
    private void MontarArmazem(Posto armazem)
    {
        var y = Pecas.Titulo(_corpo, Largura, Estilo.Icone("armazem", "posto_"), "Armazém", Fechar, "") + 8;
        var so = armazem.SoAceita;
        var aceita = so switch { null => "Aceita tudo, um tipo por vez", Colonia.Nada => "Não recebe nada e vai sendo esvaziado", _ => "Aceita só " + _catalogos.Itens[so].Nome };
        Estilo.Texto(_corpo, aceita, 12, y, Largura - 24, 24, 15, Estilo.Fraca).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        y += 30;
        var fim = Pecas.Botao(_corpo, "Tudo", null, 12, y, () => Aceitar(null), "Qualquer item", so is null) + 6;
        Pecas.Botao(_corpo, "Nada", null, fim, y, () => Aceitar(Colonia.Nada), "Manter vazio: o que está nele vai para outro", so == Colonia.Nada);
        y += 38;

        const int porLinha = 8;
        const float lado = 40, passo = 44;
        var itens = _catalogos.Itens.Todos.Where(i => !i.ForaDoArmazem).ToList();
        for (var i = 0; i < itens.Count; i++)
        {
            var item = itens[i];
            var (x, alto) = (12 + i % porLinha * passo, y + i / porLinha * passo);
            if (so == item.Id) _corpo.AddChild(new ColorRect { Color = Estilo.Laranja, Position = new Vector2(x - 3, alto - 3), Size = new Vector2(lado + 6, lado + 6), MouseFilter = MouseFilterEnum.Ignore });
            Quadro.Criar(_corpo, Estilo.Icone(item.Id), x, alto, lado, () => Aceitar(item.Id), "Só " + item.Nome, reserva: item.Nome);
        }
        y += (itens.Count + porLinha - 1) / porLinha * passo + 4;

        if (_colonia.EsperandoSair(armazem) is > 0 and var esperando)
        {
            Estilo.Texto(_corpo, $"Montes esperando outro armazém: {esperando}", 12, y, Largura - 24, 24, 15, Estilo.Alerta);
            y += 28;
        }
        _corpo.Size = new Vector2(Largura, y);
    }

    private void Aceitar(string? item)
    {
        if (Armazem is { } armazem) _colonia.DefinirAceite(armazem, item);
        Renovar();
    }

    private void Contar()
    {
        _setores.Atualizar();
        Renovar();
    }

    private void Mudar(Setor setor)
    {
        if (Tarefa is { } tarefa) _colonia.Mudar(tarefa, setor);
        else if (Posto is { } posto) _colonia.Mudar(posto, setor);
        Contar();
    }

    private void Desfazer()
    {
        if (Tarefa is { } tarefa) _colonia.Cancelar(tarefa);
        else if (Posto is { } posto) _colonia.RemoverPosto(posto);
        Fechar();
        _setores.Atualizar();
    }
}
