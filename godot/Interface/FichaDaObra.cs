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

    private bool _escolhendo;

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
        (Tarefa, Posto, Visible, _escolhendo) = (tarefa, posto, true, false);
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
        if (Armazem is { } armazem && _colonia.Postos.Contains(armazem)) return $"{armazem.Id} {armazem.SoAceita ?? "*"} {_colonia.EsperandoSair(armazem)} {_colonia.Guardado(armazem)} {_escolhendo}";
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

    /// <summary>O armazém pronto: o que está nele. A lista de itens só abre em "Escolher item".</summary>
    private void MontarArmazem(Posto armazem)
    {
        if (_escolhendo)
        {
            MontarEscolha(armazem);
            return;
        }
        const float largura = 420;
        var y = Pecas.Titulo(_corpo, largura, Estilo.Icone("armazem", "posto_"), "Armazém", Fechar, "") + 14;
        var guardado = _colonia.Guardado(armazem);
        var item = guardado is { } g ? _catalogos.Itens[g.Tipo] : null;
        Quadro.Criar(_corpo, item is null ? null : Estilo.Icone(item.Id), 20, y, 120, null).Ligado = item is not null;
        var nome = Estilo.Texto(_corpo, item is null ? "Vazio" : Pecas.Maiuscula(item.Nome), 158, y + 6, largura - 174, 34, 26);
        nome.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        if (guardado is { } ha)
        {
            Estilo.Texto(_corpo, ha.Quantidade.ToString(), 158, y + 44, 110, 46, 36);
            Estilo.Texto(_corpo, $"de {ha.Cabem}", 158 + Pecas.Medir(ha.Quantidade.ToString(), 36) + 12, y + 56, 120, 30, 20, Estilo.Fraca);
            Pecas.Barra(_corpo, 160, y + 100, largura - 190, 12, ha.Quantidade / (float)Mathf.Max(1, ha.Cabem));
        }
        y += 132;
        var so = armazem.SoAceita;
        var aceita = so switch { null => "Aceita qualquer item, um tipo por vez", Colonia.Nada => "Não recebe nada e vai sendo esvaziado", _ => "Aceita só " + _catalogos.Itens[so].Nome };
        Estilo.Texto(_corpo, aceita, 20, y, largura - 40, 28, 17, Estilo.Fraca).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        y += 34;
        if (_colonia.EsperandoSair(armazem) is > 0 and var esperando)
        {
            Estilo.Texto(_corpo, $"Montes esperando outro armazém: {esperando}", 20, y, largura - 40, 26, 16, Estilo.Alerta);
            y += 30;
        }
        Estilo.Botao(_corpo, "Escolher item", 20, y, largura - 40, 54, () => Escolher(true), "Dizer o que este armazém aceita", new Color("8a5118"), Estilo.Laranja, 2)
            .AddThemeFontSizeOverride("font_size", 21);
        _corpo.Size = new Vector2(largura, y + 70);
    }

    private void MontarEscolha(Posto armazem)
    {
        const float largura = 660, lado = 62, passo = 69;
        const int porLinha = 9;
        var y = Pecas.Titulo(_corpo, largura, Estilo.Icone("armazem", "posto_"), "Escolher item", Fechar, "") + 10;
        var so = armazem.SoAceita;
        Estilo.Botao(_corpo, "‹ Voltar", 20, y, 110, 44, () => Escolher(false)).AddThemeFontSizeOverride("font_size", 18);
        Marcavel("Qualquer um", 142, 150, null);
        Marcavel("Nada", 300, 110, Colonia.Nada);
        y += 54;

        var grupos = _catalogos.Itens.Todos.Where(i => !i.ForaDoArmazem)
            .GroupBy(i => i.Equipamento is not null || i.Flecha > 0f ? 2 : i.Alimento > 0f ? 1 : 0).OrderBy(g => g.Key);
        foreach (var grupo in grupos)
        {
            Estilo.Texto(_corpo, (string[])["Materiais", "Comida", "Armas e armaduras"] is var nomes ? nomes[grupo.Key] : "", 20, y, 300, 26, 18, Estilo.Fraca);
            y += 28;
            var i = 0;
            foreach (var item in grupo)
            {
                var (x, alto) = (20 + i % porLinha * passo, y + i / porLinha * passo);
                var quadro = Quadro.Criar(_corpo, Estilo.Icone(item.Id), x, alto, lado, () => Aceitar(item.Id), "Só " + item.Nome, reserva: item.Nome);
                quadro.Ligado = so == item.Id;
                i++;
            }
            y += (i + porLinha - 1) / porLinha * passo + 4;
        }
        _corpo.Size = new Vector2(largura, y + 8);

        void Marcavel(string texto, float x, float larga, string? valor)
        {
            var ligado = so == valor;
            Estilo.Botao(_corpo, texto, x, y, larga, 44, () => Aceitar(valor), "", ligado ? new Color("8a5118") : null, ligado ? Estilo.Laranja : null, ligado ? 2 : 1)
                .AddThemeFontSizeOverride("font_size", 18);
        }
    }

    private void Escolher(bool abrir)
    {
        _escolhendo = abrir;
        Renovar();
    }

    private void Aceitar(string? item)
    {
        if (Armazem is { } armazem) _colonia.DefinirAceite(armazem, item);
        // Escolhido, volta para o cartão.
        Escolher(false);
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
