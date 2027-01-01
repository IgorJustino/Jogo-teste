using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Simulacao.Colonia;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// Os seis botões da direita e a aba que eles abrem, com os setores daquele serviço. O setor aberto na lista é o ativo:
/// o que o jogador marcar no mapa entra nele.
/// </summary>
public partial class PainelSetores : JanelaViva
{
    private const float Largura = 376, Topo = 108, Fundo = 998;

    private sealed record Servico(TipoSetor Tipo, string Nome, string Icone, string Tecla, string Novo, string Feito, (string Texto, string Ordem)[] Ordens);

    private static readonly Servico[] Servicos =
    [
        new(TipoSetor.Obras, "Obras", "obras", "", "Novo setor de obra", "Já erguido", []),
        // Aqui cada setor é um molde: o buraco ou o túnel fica na lista depois de cavado, para crescer quando o jogador quiser.
        new(TipoSetor.Escavacao, "Escavação", "buraco", "C", "", "Já cavado", [("Novo buraco", "buraco")]),
        new(TipoSetor.Mineracao, "Túneis", "tunel", "", "", "Já cavado", [("Túnel de 3", "tunel:3"), ("Túnel de 5", "tunel:5")]),
        // A picareta: minérios e pedras da superfície, e os blocos marcados um a um.
        new(TipoSetor.Mineracao, "Mineração", "cavar", "", "Nova mineração", "Já minerado", [("Marcar minérios e pedras", "cavar")]),
        new(TipoSetor.Derrubada, "Derrubada", "cortar", "V", "Nova derrubada", "Marcadas, já cortadas", [("Marcar árvores", "cortar")]),
        new(TipoSetor.Colheita, "Colheita", "colher", "G", "Nova colheita", "Marcadas, já colhidas", [("Fibra", "colher"), ("Comida", "batata"), ("Cristais", "cristal")]),
        new(TipoSetor.Plantacao, "Plantação", "plantar", "H", "Nova plantação", "Canteiro, já plantado", [("Escolher o que plantar", "plantar")]),
    ];

    private Colonia _colonia = null!;
    private Catalogos _catalogos = null!;
    private Controles _controles = null!;
    private Estoque _estoque = null!;
    private Action<Vector3> _focar = null!;
    private readonly List<(Quadro Quadro, Panel Conta, Label Numero)> _botoes = [];
    private Panel _aba = null!;
    private ScrollContainer _rolagem = null!;
    private Control _lista = null!;
    private Button _destino = null!;
    private Servico? _aberta;
    private bool _recolhido;
    private Setor? _renomeando, _desfazendo;
    private Dictionary<Setor, ResumoDoSetor> _resumos = [];
    private double _espera;

    public bool TemAba => _aberta is not null;
    /// <summary>O setor ativo do serviço cuja aba está aberta.</summary>
    public Setor? EmFoco => _aberta is { } servico ? _colonia.Ativo(servico.Tipo) : null;
    protected override bool Aberta => _aberta is not null;

    public ResumoDoSetor Resumo(Setor setor)
    {
        if (!_resumos.ContainsKey(setor)) _resumos = _colonia.ResumirSetores();
        return _resumos.GetValueOrDefault(setor) ?? new ResumoDoSetor();
    }

    public void Iniciar(Colonia colonia, Catalogos catalogos, Controles controles, Estoque estoque, Action<Vector3> focar)
    {
        (_colonia, _catalogos, _controles, _estoque, _focar) = (colonia, catalogos, controles, estoque, focar);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        var barra = Estilo.Painel(this, 1912 - 8 - Servicos.Length * 58, 1010, 8 + Servicos.Length * 58, 64);
        for (var i = 0; i < Servicos.Length; i++)
        {
            var servico = Servicos[i];
            var quadro = Quadro.Criar(barra, Estilo.Icone(servico.Icone), 6 + i * 58, 5, 54, () => Apertar(servico),
                servico.Nome + (servico.Icone == "tunel" ? ": corredores de 3 ou 5 de largura. C de novo, com a pá na mão, pega o túnel" : servico.Icone == "cavar" ? ": arraste sobre minérios e pedras da superfície. Ctrl + clique direito marca um bloco só" : servico.Tecla == "" ? ": seus setores de construção" : $": setores e prioridades. {servico.Tecla} pega a ferramenta"), servico.Tecla, servico.Nome, true);
            var conta = Estilo.Painel(quadro, 41, -6, 18, 18);
            conta.MouseFilter = MouseFilterEnum.Ignore;
            var bolinha = Estilo.Moldura(new Color("d9822b"), new Color("1a1410"), 1);
            bolinha.SetCornerRadiusAll(9);
            conta.AddThemeStyleboxOverride("panel", bolinha);
            _botoes.Add((quadro, conta, Estilo.Texto(conta, "", 0, 0, 18, 18, 13, lado: HorizontalAlignment.Center)));
        }

        _destino = Estilo.Botao(this, "", 785, 980, 350, 28, Trocar, "O que você posicionar entra neste setor. Clique para trocar", Estilo.Leve, Estilo.Traco with { A = 0.35f }, 2);

        _aba = Estilo.Painel(this, 1912 - Largura, Topo, Largura, 200);
        _aba.Visible = false;
    }

    // ---- Abrir e escolher ----

    public void Fechar() => Abrir((Servico?)null);

    public void Abrir(Setor setor)
    {
        _colonia.Ativar(setor);
        _recolhido = false;
        Abrir(Array.Find(Servicos, s => Cabe(s, setor)));
    }

    private void Abrir(Servico? servico)
    {
        (_aberta, _renomeando, _desfazendo) = (servico, null, null);
        _aba.Visible = servico is not null;
        Estilo.Esvaziar(_aba);
        Acender();
        if (servico is null) return;
        var y = Pecas.Titulo(_aba, Largura, Estilo.Icone(servico.Icone), servico.Nome, Fechar) + 9;
        if (DeMoldes(servico))
        {
            var x = 12f;
            foreach (var (texto, ordem) in servico.Ordens) x = Pecas.Botao(_aba, "+ " + texto, null, x, y, () => _controles.Ordenar(ordem), "Marcar no mapa", true, servico.Ordens.Length == 1 ? Largura - 24 : 0) + 6;
        }
        else Pecas.Botao(_aba, "+ " + servico.Novo, null, 12, y, () => Criar(servico), "O setor novo passa a receber o que você marcar", true, Largura - 24);
        y += 37;
        _rolagem = _aba.Em(new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }, 2, y, Largura - 4, 40);
        _lista = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _rolagem.AddChild(_lista);
        Renovar();
    }

    private static bool DeMoldes(Servico servico) => servico.Icone is "buraco" or "tunel";

    /// <summary>Túneis e mineração são o mesmo tipo de setor: o que os separa é ter molde.</summary>
    private static bool Cabe(Servico servico, Setor setor) => servico.Tipo == setor.Tipo && (setor.Tipo != TipoSetor.Mineracao || DeMoldes(servico) == (setor.Molde is not null));

    /// <summary>Quem marca no mapa já vem com a ferramenta na mão, além de abrir a aba.</summary>
    private void Apertar(Servico servico)
    {
        var abrir = _aberta != servico;
        Abrir(abrir ? servico : null);
        // Obra se marca pela barra de baixo, e o plantio pede antes o que plantar.
        if (servico.Tipo is TipoSetor.Obras or TipoSetor.Plantacao) return;
        var naMao = Array.Exists(servico.Ordens, o => o.Ordem == _controles.Ordem);
        if (abrir != naMao) _controles.Ordenar(abrir ? servico.Ordens[0].Ordem : "");
    }

    /// <summary>Fica aceso o botão da aba aberta e o da ferramenta que está na mão.</summary>
    private void Acender()
    {
        var ordem = _controles.Ordem.StartsWith("plantar:") ? "plantar" : _controles.Ordem;
        for (var i = 0; i < _botoes.Count; i++) _botoes[i].Quadro.Ligado = Servicos[i] == _aberta || Array.Exists(Servicos[i].Ordens, o => o.Ordem == ordem);
    }

    private void Criar(Servico servico)
    {
        _renomeando = _colonia.CriarSetor(servico.Tipo);
        (_recolhido, _desfazendo) = (false, null);
        Renovar();
    }

    /// <summary>Passa as próximas obras para o setor seguinte.</summary>
    private void Trocar()
    {
        var obras = _colonia.Setores.Where(s => s.Tipo == TipoSetor.Obras).ToList();
        if (obras.Count < 2)
        {
            Abrir(Servicos[0]);
            return;
        }
        _colonia.Ativar(obras[(obras.IndexOf(_colonia.Ativo(TipoSetor.Obras)!) + 1) % obras.Count]);
        MostrarDestino();
        Renovar();
    }

    // ---- O que fica sempre na tela ----

    public override void _Process(double delta)
    {
        if (_colonia is null) return;
        Acender();
        // A fileira de opções da barra abre no lugar do aviso, que vai para o lado.
        _destino.Position = _controles.BarraAberta ? new Vector2(320, 1030) : new Vector2(785, 980);
        if ((_espera -= Relogio.Real) <= 0)
        {
            _espera = 0.5;
            _resumos = _colonia.ResumirSetores();
            foreach (var (servico, (_, conta, numero)) in Servicos.Zip(_botoes))
            {
                var quantos = _colonia.Setores.Count(s => Cabe(servico, s));
                conta.Visible = quantos > 0;
                numero.Text = quantos.ToString();
            }
            MostrarDestino();
        }
        base._Process(delta);
    }

    private string _destinoMostrado = "";

    private void MostrarDestino()
    {
        var setor = _colonia.Ativo(TipoSetor.Obras);
        var chave = setor is null ? "novo" : $"{setor.Id} {setor.Nome}";
        if (_destinoMostrado == chave) return;
        _destinoMostrado = chave;
        Estilo.Esvaziar(_destino);
        Estilo.Texto(_destino, "Novas obras vão para", 10, 0, 160, 28, 15, Estilo.Fraca);
        Pecas.Marca(_destino, setor, 176, 8);
        Estilo.Texto(_destino, setor?.Nome ?? "Obra 1", 195, 0, 130, 28, 15).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        _destino.Em(new Simbolo("abre"), 330, 8, 12, 12);
    }

    // ---- A lista de setores ----

    protected override string Resumir()
    {
        var texto = new StringBuilder().Append(_colonia.SemSetor).Append(_recolhido).Append(_renomeando?.Id).Append(_desfazendo?.Id);
        foreach (var s in _colonia.Setores)
        {
            if (!Cabe(_aberta!, s)) continue;
            var r = Resumo(s);
            texto.Append($"|{s.Id} {s.Nome} {s.Prioridade} {s.Ajudam} {r.Gelmos} {r.Feitos}/{r.Total} {r.Parado} {_colonia.Ativo(s.Tipo) == s}");
            foreach (var (item, (ha, total)) in r.Materiais) texto.Append($" {item} {ha}/{total}/{_estoque.De(item)}");
        }
        return texto.ToString();
    }

    protected override void Montar()
    {
        Estilo.Esvaziar(_lista);
        const float l = Largura - 4;
        var y = 0f;
        var ativo = _colonia.Ativo(_aberta!.Tipo);
        var setores = _colonia.Setores.Where(s => Cabe(_aberta, s)).ToList();
        foreach (var setor in setores)
        {
            var aberto = setor == ativo && !_recolhido;
            var r = Resumo(setor);
            var linha = Estilo.Botao(_lista, "", 0, y, l, 58, () => Escolher(setor), "", aberto ? new Color("4a3628a0") : Colors.Transparent, Colors.Transparent);
            Pecas.Risco(linha, 0, l);
            Pecas.Marca(linha, setor, 12, 14);
            if (_renomeando == setor) Pecas.Nomear(linha, setor.Nome, 30, 5, 196, 28, nome =>
            {
                _colonia.Renomear(setor, nome);
                _renomeando = null;
                Renovar();
            });
            else
            {
                Estilo.Texto(linha, setor.Nome, 32, 5, aberto ? 180 : 206, 30, 17).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                if (aberto) Estilo.Botao(linha, "", 214, 8, 24, 24, () => { _renomeando = setor; Renovar(); }, "Mudar o nome", Colors.Transparent, Colors.Transparent).Em(new Simbolo("lapis") { Cor = Estilo.Fraca }, 4, 4, 16, 16);
            }
            Estilo.Figura(linha, Estilo.Icone("gelmo"), 246, 10, 20);
            Estilo.Texto(linha, r.Gelmos.ToString(), 270, 5, 26, 30);
            Pecas.Nivel(linha, setor.Prioridade, 302, 10, 20);
            var seta = linha.Em(new Simbolo("abre"), 344, 13, 14, 14);
            if (aberto) (seta.PivotOffset, seta.RotationDegrees) = (new Vector2(7, 7), 180);
            Pecas.Barra(linha, 12, 42, 306, 7, r.Andamento, setor.Prioridade == Prioridade.Parada);
            Estilo.Texto(linha, $"{(int)(r.Andamento * 100)}%", 320, 34, 40, 22, 14, Estilo.Fraca, HorizontalAlignment.Right);
            y += 58;
            if (aberto) y = MontarCorpo(setor, r, y, l);
        }
        if (setores.Count == 0)
        {
            var texto = Estilo.Texto(_lista, DeMoldes(_aberta) ? "Nada marcado ainda. Cada buraco ou túnel vira um item aqui, e fica mesmo depois de cavado." : "Nenhum setor ainda. O primeiro nasce sozinho quando você marcar algo no mapa.", 12, 4, l - 24, 44, 15, Estilo.Fraca);
            texto.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            texto.Size = new Vector2(l - 24, 44);
            y = MontarOrdens(null, 54, l);
        }
        _lista.CustomMinimumSize = new Vector2(l - 2, y);
        _rolagem.Size = new Vector2(l, Mathf.Min(y, Fundo - Topo - _rolagem.Position.Y - 4));
        _aba.Size = new Vector2(Largura, _rolagem.Position.Y + _rolagem.Size.Y + 4);
    }

    private void Escolher(Setor setor)
    {
        _recolhido = _colonia.Ativo(setor.Tipo) == setor && !_recolhido;
        _colonia.Ativar(setor);
        (_renomeando, _desfazendo) = (null, null);
        MostrarDestino();
        Renovar();
    }

    private float MontarCorpo(Setor setor, ResumoDoSetor r, float y, float l)
    {
        var inicio = y;
        var fundo = _lista.Em(new ColorRect { Color = new Color(0.1f, 0.078f, 0.063f, 0.4f), MouseFilter = MouseFilterEnum.Ignore }, 0, y, l, 0);
        void Secao(string? titulo)
        {
            Pecas.Risco(_lista, y, l);
            y += 6;
            if (titulo is null) return;
            Estilo.Texto(_lista, titulo, 12, y, 220, 20, 14, Estilo.Fraca);
            y += 22;
        }

        var parado = r.Total > 0 && r.Feitos < r.Total && r.Parado != Motivo.Nenhum && setor.Prioridade != Prioridade.Parada;
        if (r.Total == 0 || r.Feitos == r.Total || parado)
        {
            var aviso = r.Total == 0 ? "Vazio: o que você marcar no mapa entra aqui" : parado ? Pecas.Maiuscula(r.Parado.Texto()) : setor.Molde is null ? "Terminado" : "Tudo cavado. Expandir puxa mais a partir daqui";
            Estilo.Texto(_lista, aviso, 12, y + 2, l - 24, 24, 15, parado ? Estilo.Alerta : r.Total == 0 ? Estilo.Fraca : Estilo.Verde).TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            y += 28;
        }

        Secao("Prioridade");
        var (nome, cor) = Pecas.Niveis[(int)setor.Prioridade];
        Estilo.Texto(_lista, nome, 200, y - 22, l - 212, 20, 15, cor, HorizontalAlignment.Right);
        Pecas.Prioridades(_lista, 12, y, l - 24, 34, setor.Prioridade, p => { _colonia.DefinirPrioridade(setor, p); Renovar(); });
        y += 43;

        Secao(null);
        var livres = _colonia.SemSetor;
        Estilo.Figura(_lista, Estilo.Icone("gelmo"), 12, y + 2, 26);
        Pecas.Dupla(_lista, "Gelmos aqui", $"{livres} sem setor", 44, y, 30);
        Pecas.MaisOuMenos(_lista, l - 102, y + 1, r.Gelmos, r.Gelmos > 0 ? () => { _colonia.Dispensar(setor); Atualizar(); } : null, livres > 0 ? () => { _colonia.Designar(setor); Atualizar(); } : null, "Gelmos deste setor");
        y += 34;
        var caixa = Estilo.Botao(_lista, "", 12, y, l - 24, 24, () => { setor.Ajudam = !setor.Ajudam; Renovar(); }, "Desligado, eles esperam até haver serviço aqui", Colors.Transparent, Colors.Transparent);
        Estilo.Painel(caixa, 0, 3, 18, 18, true).MouseFilter = MouseFilterEnum.Ignore;
        if (setor.Ajudam) caixa.Em(new Simbolo("ok") { Cor = Estilo.Verde }, 2, 5, 14, 14);
        Estilo.Texto(caixa, "Ajudam outros setores quando falta serviço", 27, 0, l - 56, 24, 15);
        y += 30;

        if (r.Materiais.Count > 0)
        {
            Secao("Material entregue");
            foreach (var (item, (ha, total)) in r.Materiais)
            {
                var guardado = _estoque.De(item);
                // O que já está na obra também entra na conta do estoque.
                Pecas.Linha(_lista, y, l, Estilo.Icone(item), Pecas.Maiuscula(_catalogos.Itens[item].Nome), ha, total, ha >= total ? "" : $"{guardado} na colônia", guardado < total - ha);
                y += 30;
            }
            y += 4;
        }
        if (r.Servicos.Count > 0)
        {
            Secao(_aberta!.Feito);
            foreach (var (servico, (feitos, total)) in r.Servicos.OrderByDescending(s => s.Value.Total))
            {
                var (texto, icone) = Pecas.Servico(_catalogos, servico);
                Pecas.Linha(_lista, y, l, icone, texto, feitos, total);
                y += 30;
            }
            y += 4;
        }

        y = MontarOrdens(setor, y, l);
        Pecas.Risco(_lista, y, l);
        var x = setor.Molde is not null ? Pecas.Botao(_lista, "Expandir", "mira", 12, y + 8, () =>
        {
            _controles.AbrirMolde(setor);
            _focar(VisualColonia.ParaGodot((setor.Molde is Tunel t ? t.Trechos[^1].Fim : Meio((Buraco)setor.Molde)).Centro));
        }, "Mostra o molde no mapa com as alças de puxar", true) + 6 : Pecas.Botao(_lista, "Pôr do mapa", "laco", 12, y + 8, () => _controles.PorNoSetor(setor), "Arraste sobre o que já está marcado para trazer para este setor") + 6;
        if (r.Lugar is { } lugar) Pecas.Botao(_lista, "Ver", "mira", x, y + 8, () => _focar(VisualColonia.ParaGodot(lugar.Centro)), "Levar a câmera até lá");
        var acabou = r.Feitos == r.Total;
        var certeza = _desfazendo == setor;
        var largura = acabou ? 92f : 108f;
        Pecas.Botao(_lista, acabou ? setor.Molde is null ? "Fechar" : certeza ? "Certeza?" : "Tirar" : certeza ? "Certeza?" : "Desfazer", acabou && setor.Molde is null ? "ok" : "lixo", l - 12 - largura, y + 8, () => Desfazer(setor, (acabou && setor.Molde is null) || certeza),
            acabou ? "Tira da lista. O que foi feito continua no mapa" : "Desmarca tudo o que falta neste setor. O que já foi feito fica", certeza, largura);
        y += 46;
        fundo.Size = new Vector2(l, y - inicio);
        _lista.Em(new ColorRect { Color = Pecas.CorDe(setor), MouseFilter = MouseFilterEnum.Ignore }, 0, inicio, 3, y - inicio);
        return y;
    }

    private static Celula Meio(Buraco b) => new((b.Menor.X + b.Maior.X) / 2, b.Maior.Y, (b.Menor.Z + b.Maior.Z) / 2);

    /// <summary>Ferramentas do serviço, para marcar mais no mapa.</summary>
    private float MontarOrdens(Setor? setor, float y, float l)
    {
        // Nas abas de moldes as ferramentas já estão no alto.
        if (_aberta!.Ordens.Length == 0 || DeMoldes(_aberta)) return y;
        Pecas.Risco(_lista, y, l);
        var x = 12f;
        foreach (var (texto, ordem) in _aberta.Ordens)
            x = Pecas.Botao(_lista, texto, null, x, y + 8, () => { if (setor is not null) _colonia.Ativar(setor); _controles.Ordenar(ordem); }, "Marcar no mapa") + 6;
        return y + 44;
    }

    /// <summary>Conta tudo de novo já, porque o jogador mudou algo.</summary>
    public void Atualizar()
    {
        _resumos = _colonia.ResumirSetores();
        Renovar();
    }

    private void Desfazer(Setor setor, bool certeza)
    {
        if (!certeza) _desfazendo = setor;
        else
        {
            _colonia.DesfazerSetor(setor);
            _desfazendo = null;
            MostrarDestino();
        }
        Atualizar();
    }
}
