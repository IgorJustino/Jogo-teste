using System.Globalization;
using Simulacao.Conteudo;
using Simulacao.Salvamento;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

public sealed partial class Colonia
{
    private bool _retomarAposCarga;
    public Mundo Mundo => _navegacao.Mundo;
    public IReadOnlyCollection<Planta> Plantas => _plantas.Values;
    private static string Identidade(int id) => "e" + id.ToString(CultureInfo.InvariantCulture);
    private static string? Referencia(int? id) => id is { } n ? Identidade(n) : null;
    // Receitas não têm id próprio no catálogo atual: resultado ou ação é a chave estável dentro do posto.
    private static string NomeDaReceita(Receita receita) => receita.Sai ?? receita.Acao;
    private static EnxameSalvo? Retrato(Enxame? e) => e is null ? null : new(e.Abelhas, e.Favos, e.Voo, e.Visitas, e.Mel, e.Cria);
    private static PonteSalva RetratoDaPonte(Ponte p) => new(Identidade(p.Id), p.A, p.B,
        p.Celulas.Select(c => (LugarSalvo)c).ToArray(), p.Cordas);

    private PecaSalva RetratoDaPeca(Peca p) => new(Identidade(p.Id), p.Forma.Id, _catalogos!.Blocos[p.Material].Id, p.Ancora, p.Rot, p.Espelho);

    internal RetratoPartida Capturar(DateTimeOffset data, string[] mods, string nome, CameraSalva? camera)
    {
        if (_catalogos is null) throw new InvalidOperationException("Salvar exige os catálogos da partida.");
        if (_nascimentos.Count != 0) throw new InvalidOperationException("Tire o retrato entre ticks completos.");
        var itens = _itens.Concat(_gelmos.SelectMany(g => g.Equipamentos.Values))
            .Concat(_tarefas.Where(t => t.Item is not null).Select(t => t.Item!)).Distinct().ToArray();
        var soltos = _itens.ToHashSet();
        var dados = new DadosPartida(new(Partidas.Versao, nome, data, (string[])mods.Clone(), Calendario?.Dia ?? 1),
            new(Mundo.Largura, Mundo.Altura, Mundo.Profundidade, _catalogos.Blocos.Nomes, []), Agua.TirarRetrato(),
            _tick, _proximoId, Calendario?.DeslocamentoTicks, _ultimoDiaDoCalendario, _ocosQueVieram, Acabou,
            _plantas.Select(p => _mudas.TryGetValue(p.Key, out var m)
                ? new PlantaSalva(p.Value, m.Plantada, m.Etapa, m.EscalaFinal) : new PlantaSalva(p.Value, null, 0, 0, _cortes.GetValueOrDefault(p.Key).Dano, _cortes.GetValueOrDefault(p.Key).Sara,
                    _fases.TryGetValue(p.Key, out var fase) ? fase.Desde : null, fase.Visitas)).ToArray(),
            itens.Select(i => new ItemSalvo(Identidade(i.Id), i.Tipo, i.Quantidade, i.Celula,
                Referencia(i.Carregador?.Id), Referencia(i.VestidoPor?.Id), soltos.Contains(i), Retrato(i.Enxame), i.Recolher, i.Fica)).ToArray(),
            _gelmos.Select(g => new GelmoSalvo(Identidade(g.Id), g.Nome, g.Celula, g.Posicao, g.Motivo.ToString(),
                g.Nadando, g.Caindo || g.Voando, g.Vida, Referencia(g.Inimigo is { } inimigo && _ocos.Contains(inimigo) ? inimigo.Id : null), g.Desmaiado, g.Ferido, g.LutaOrdenada, g.Golpe,
                g.DesmaiadoAte, g.SemLutarAte, g.ProximoDescanso, g.VelocidadeDeQueda, g.Voando ? Math.Clamp(g.Posicao.Y, 0f, Mundo.Altura) : g.InicioDaQueda, g.Tonto,
                g.TontoAte, g.Saciedade, g.MotivoDaFome.ToString(), g.ProximaRefeicao, g.Trabalho,
                g.Flechas, g.TipoDeFlecha, g.Guarda is { } guarda ? (LugarSalvo)guarda : null, g.Levantada, g.Setor?.Id, g.Parado, g.Segurando, g.Recolhendo, Math.Max(0, g.EsperaAte - Agora),
                g.Postura.ToString(), Avancando(g), g.Voltar is { } volta ? (LugarSalvo)volta : null)).ToArray(),
            _postos.Concat(_semChao).Select(p => new PostoSalvo(Identidade(p.Id), p.Tipo.Id, p.Canto, p.Pronto,
                p.Girado, p.Trancada, p.Dano, p.SemCristal, p.Tipo.Opcoes.Count > 0 ? NomeDaReceita(p.Tipo.Opcoes[p.Escolhida]) : null,
                p.Gerado, p.Urgente, p.Encomendas.Select(e => new PedidoSalvo(Identidade(e.Id), NomeDaReceita(p.Tipo.Opcoes[e.Receita]), e.Restante, e.Conjunto, e.Lote)).ToArray(),
                p.Ponte is { } ponte ? RetratoDaPonte(ponte) : null, _semChao.Contains(p), p.Crescido, Retrato(p.Enxame), p.Planta, p.Lascas.Count == 0 ? null : p.Lascas.ToArray(), p.Tiros, p.Trecho?.Select(c => (LugarSalvo)c).ToArray(),
                p.Carrinho is { } carro ? new CarrinhoSalvo(carro.Etapa.ToString(), carro.Andado, carro._linha.Select(c => (LugarSalvo)c).ToArray(), new(carro._carga)) : null, p.Propria?.ToString(), p.Setor?.Id, p.SoAceita, p.Giro, p.SoFila, p.Repetir)).ToArray(),
            _pontes.Select(RetratoDaPonte).ToArray(),
            // Empurrar se refaz sozinho, no lugar em que o carrinho estiver.
            _tarefas.Where(t => t.Tipo != TipoTarefa.Empurrar).Select(t => new TarefaSalva(Identidade(t.Id), t.Tipo.ToString(), t.Destino,
                t.Assento is { } a ? (LugarSalvo)a : null, Referencia(t.Item?.Id), t.LugarDoCorpo, Referencia(t.Dono?.Id), t.Automatica,
                t.Estado.ToString(), t.Motivo.ToString(), Referencia(t.Executor?.Id), Referencia(t.Posto?.Id), t.Descricao,
                t.Categoria.ToString(), t.Urgente, t.Especie, double.IsNegativeInfinity(t.UltimoTeste) ? null : t.UltimoTeste, t.ProximoTeste,
                // Depois de pronta, a peça já está no mapa.
                t.Peca is { } peca && t.Estado != EstadoTarefa.Concluida ? RetratoDaPeca(peca) : null, t.Entregues, t.Propria?.ToString(), t.Setor?.Id, t.Servico, t.Degrau, t.Demolir, t.Deixar)).ToArray(),
            _ocos.Select(o => new OcoSalvo(Identidade(o.Id), o.Saida, o.Celula, o.Posicao, o.Vida, o.ComCoracao, o.DaOnda, o.Tempo, o.Perdido, o.ProximaBusca, o.VidaCheia, o.Dano, o.GrudadoAte, o.Tipo.Id, o.ProximaPedrada, o.Mae, o.AbreEm, o.InicioDaQueda, o.VelocidadeDeQueda)).ToArray(),
            _quedas.Select(q => new QuedaSalva(Identidade(q.Id), _catalogos.Blocos[q.Bloco].Id, q.X, q.Z, q.Altura, q.Velocidade, q.Tombo, q.Material)).ToArray(),
            _danos.Select(d => new DanoSalvo(d.Key, d.Value)).ToArray(),
            _usoDaEscada.Select(e => new EscadaSalva(e.Key, e.Value)).ToArray(),
            Enum.GetValues<Categoria>().Select(c => new PrioridadeSalva(c.ToString(), PrioridadeDe(c).ToString())).ToArray(),
            _sobraDaQueda.Select(s => new SobraSalva(s.Key, s.Value)).ToArray(),
            OndaAtual is { } o ? new(o.Noite, o.Quantidade, o.Entradas.Select(e => new EntradaSalva(e.Borda.ToString(), e.Celula)).ToArray(),
                o.Entraram, o.ProximaEntradaTick, o.Cancelada, o.Motivo) : null, camera,
            Mundo.Pecas.Select(RetratoDaPeca).ToArray(), Calendario is null ? null : OndasVencidas,
            _flechas.Count == 0 ? null : _flechas.Where(f => _ocos.Contains(f.Alvo)).Select(f => new FlechaSalva(f.Tipo, f.De, Identidade(f.Alvo.Id), f.Dano, f.Voo, f.Falta, f.Atravessa)).ToArray(),
            _pedras.Count == 0 ? null : _pedras.Select(p => new PedraSalva(p.De, p.Para, p.Dano, p.Voo, p.Tempo, Identidade(p.DeQuem), p.DeTipo, p.Cria, p.Obra, p.DaOnda, p.Cria is null ? null : p.Saida)).ToArray(),
            _trilhos.Count == 0 ? null : _trilhos.Select(t => new TrilhoSalvo(t.Value, t.Key)).ToArray(),
            _setores.Select(s => new SetorSalvo(s.Id, s.Tipo.ToString(), s.Nome, s.Prioridade.ToString(), s.Ajudam, Ativo(s.Tipo) == s, new(s._feitos), new(s._gastos),
                s.Molde is Buraco b ? new(b.Menor, b.Maior, b.Lado, b.EscadaMenor, b.EscadaMaior, [.. b.Chao]) : null,
                s.Molde is Tunel u ? new(u.Largura, u.Trechos.Select(t => new TrechoSalvo(t.Entrada, t.Dx, t.Dz, t.Passo, t.Comprimento)).ToArray()) : null)).ToArray(),
            NomeDoMundo, new(new(_contadores), _cumpridos.ToArray()),
            Mundo.Finas.Count == 0 ? null : Mundo.Finas.Values.Select(RetratoDaPeca).ToArray());
        return new RetratoPartida(dados, Mundo.CopiarBlocos());
    }

    internal static Colonia Restaurar(DadosPartida d, Catalogos catalogos, bool antiga = false)
    {
        static void Exigir(bool certo, string erro)
        {
            if (!certo) throw new FormatException("Salvamento inválido: " + erro + ".");
        }
        static T Nome<T>(string nome) where T : struct, Enum =>
            Enum.TryParse<T>(nome, out var valor) && Enum.IsDefined(valor) && valor.ToString() == nome
                ? valor : throw new FormatException($"Nome desconhecido no salvamento: '{nome}'.");
        static void Numero(double n, string campo, double minimo = 0, double maximo = 1e12) =>
            Exigir(double.IsFinite(n) && n >= minimo && n <= maximo, campo + " fora dos limites");

        var m = d.Mundo;
        Exigir(m.Largura is >= 16 and <= 256 && m.Profundidade is >= 16 and <= 256 && m.Altura is >= 16 and <= 128 &&
            m.Largura % 16 == 0 && m.Profundidade % 16 == 0 && m.Altura % 16 == 0, "dimensões fora dos limites");
        var mundo = new Mundo(m.Largura, m.Altura, m.Profundidade);
        void CelulaValida(LugarSalvo c) => Exigir(mundo.Contem(c.X, c.Y, c.Z), "posição fora do mapa");
        void PontoValido(PontoSalvo p)
        {
            Numero(p.X, "posição X", 0, m.Largura); Numero(p.Y, "posição Y", 0, m.Altura);
            Numero(p.Z, "posição Z", 0, m.Profundidade);
        }
        Exigir(m.Nomes.Length is > 0 and <= 256 && m.Nomes.Distinct().Count() == m.Nomes.Length, "tabela de blocos inválida");
        var tabela = m.Nomes.Select(n => n == "ar" ? CatalogoBlocos.Ar : catalogos.Blocos.IndiceDe(n)).ToArray();
        var blocos = new byte[m.Largura * m.Altura * m.Profundidade];
        Exigir(m.Sequencias.Length % 2 == 0, "sequência de blocos incompleta");
        var posicao = 0;
        for (var i = 0; i < m.Sequencias.Length; i += 2)
        {
            int indice = m.Sequencias[i], quantidade = m.Sequencias[i + 1];
            Exigir(indice >= 0 && indice < tabela.Length && quantidade > 0 && quantidade <= blocos.Length - posicao, "sequência de blocos inválida");
            blocos.AsSpan(posicao, quantidade).Fill(tabela[indice]); posicao += quantidade;
        }
        Exigir(posicao == blocos.Length, "faltam blocos do mapa");
        mundo.RestaurarBlocos(blocos);
        Numero(d.Agua.Nivel, "nível da água", 0, m.Altura);
        Exigir(d.Tick is >= 0 and <= 1_000_000_000_000 && d.ProximoId > 0 && d.OcosQueVieram >= 0, "relógio ou próximo id inválido");
        Exigir(d.Gelmos.Length <= 10000 && d.Itens.Length <= 200000 && d.Tarefas.Length <= 200000 && d.Postos.Length <= 65536 && d.Ocos.Length <= 10000,
            "quantidade de entidades fora dos limites");
        var nav = new Navegacao(mundo, d.Agua.Nivel);
        nav.Agua.Restaurar(d.Agua);
        var ids = new HashSet<int>();
        int Id(string texto)
        {
            Exigir(texto.Length > 1 && texto[0] == 'e' && int.TryParse(texto.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out _), "identidade inválida");
            var id = int.Parse(texto.AsSpan(1), CultureInfo.InvariantCulture);
            Exigir(id > 0 && id < d.ProximoId && Identidade(id) == texto && ids.Add(id), "identidade repetida ou próximo id inválido");
            return id;
        }
        static T? Ref<T>(Dictionary<string, T> lista, string? id) where T : class => id is null ? null :
            lista.TryGetValue(id, out var valor) ? valor : throw new FormatException($"Referência inexistente: '{id}'.");

        Peca Peca(PecaSalva p)
        {
            CelulaValida(p.Ancora);
            Exigir(catalogos.Formas.Todas.ContainsKey(p.Forma), $"forma desconhecida '{p.Forma}'");
            return new Peca(Id(p.Id), catalogos.Formas[p.Forma], catalogos.Blocos.IndiceDe(p.Material), p.Ancora, p.Rot, p.Espelho);
        }
        foreach (var p in d.Pecas ?? [])
            Exigir(mundo.Religar(Peca(p)), $"a peça '{p.Forma}' não corresponde aos blocos do mapa");
        foreach (var p in d.Finas ?? [])
        {
            var fina = Peca(p);
            // Um bloco pode ter entrado de um dos lados depois: só a borda precisa estar livre.
            Exigir(fina.Forma.Fina is not null && mundo.Contem(p.Ancora.X, p.Ancora.Y, p.Ancora.Z) && mundo.FinaEm(Borda.De(fina)) is null, "parede ou piso inválido ou sobreposto");
            mundo.Guardar(Borda.De(fina), fina);
        }
        // A colônia calcula o apoio ao nascer: as peças já precisam estar ligadas, com as faces delas.
        var colonia = new Colonia(nav, catalogos) { _tick = d.Tick, _proximoId = d.ProximoId,
            _ultimoDiaDoCalendario = d.UltimoDia, _ocosQueVieram = d.OcosQueVieram, Acabou = d.Acabou };

        foreach (var p in d.Plantas)
        {
            var planta = p.Planta;
            var c = CelulaDa(planta); CelulaValida(c);
            Exigir(catalogos.Plantas.TryGetValue(planta.Tipo, out var doTipo), $"planta desconhecida '{planta.Tipo}'");
            Numero(planta.X, "planta X", 0, m.Largura - float.Epsilon); Numero(planta.Z, "planta Z", 0, m.Profundidade - float.Epsilon);
            Numero(planta.Giro, "giro da planta", -1000, 1000); Numero(planta.Escala, "escala da planta", 0.001, 100);
            Exigir(colonia._plantas.TryAdd(c, planta), "plantas sobrepostas");
            colonia.Acompanhar(c, planta);
            if (p.Fase is { } fase)
            {
                Numero(fase, "fase da planta", 0, colonia.Agora);
                Exigir(doTipo!.Vira is not null && p.Visitas >= 0, "fase de uma planta que não muda");
                colonia._fases[c] = (fase, p.Visitas);
            }
            if (p.Dano != 0f)
            {
                Numero(p.Dano, "dano na árvore", 0, colonia.TipoDa(planta)?.Vida ?? 0f); Numero(p.Sara, "cura da árvore");
                colonia._cortes.Add(c, (p.Dano, p.Sara));
            }
            if (p.Plantada is { } plantada)
            {
                Numero(plantada, "tempo de plantio", 0, colonia.Agora);
                Exigir(p.Etapa is >= 1 and < EtapasDoCrescimento, "etapa da muda inválida");
                Numero(p.EscalaFinal, "escala final", 0.001, 100);
                colonia._mudas.Add(c, (plantada, p.Etapa, p.EscalaFinal));
            }
            else if (doTipo!.Barra || colonia.TocoEm(c)) nav.PorObstaculo(c);
        }
        Ponte Ponte(PonteSalva p)
        {
            CelulaValida(p.A); CelulaValida(p.B);
            Exigir(p.Celulas.Length is > 0 and <= 64 && Comprimento(p.A, p.B) <= ComprimentoMaximoDaPonte && p.Cordas == CordasPara(p.A, p.B), "ponte inválida");
            foreach (var c in p.Celulas) CelulaValida(c);
            return new Ponte { Id = Id(p.Id), A = p.A, B = p.B, Celulas = p.Celulas.Select(c => (Celula)c).ToArray(), Cordas = p.Cordas };
        }
        foreach (var p in d.Pontes)
        {
            var ponte = Ponte(p); colonia._pontes.Add(ponte);
            foreach (var c in ponte.Celulas) nav.PorPonte(c);
        }
        foreach (var t in d.Trilhos ?? [])
        {
            CelulaValida(t.Celula);
            Exigir(catalogos.Postos.TryGetValue(t.Tipo, out var feito) && feito.Trilho && colonia._trilhos.TryAdd(t.Celula, t.Tipo), "trilho inválido ou repetido");
        }
        static Enxame Enxame(EnxameSalvo e)
        {
            Numero(e.Voo, "voo das abelhas", 0, 1000); Numero(e.Mel, "mel", 0, 1000);
            Exigir(e.Abelhas is >= 0 and <= Colonia.LimiteDeAbelhas && e.Favos is >= 0 and <= FavosPorColmeia && e.Visitas >= 0 && e.Cria is >= 0 and <= 1000, "colmeia inválida");
            return new Enxame { Abelhas = e.Abelhas, Favos = e.Favos, Voo = e.Voo, Visitas = e.Visitas, Mel = e.Mel, Cria = e.Cria };
        }
        var setores = new Dictionary<int, Setor>();
        foreach (var s in d.Setores ?? [])
        {
            Exigir(s.Id > 0 && !string.IsNullOrWhiteSpace(s.Nome) && s.Nome.Length <= 160 && s.Feitos.Concat(s.Gastos).All(f => f.Value > 0), "setor inválido");
            var setor = new Setor { Id = s.Id, Tipo = Nome<TipoSetor>(s.Tipo), Nome = s.Nome, Prioridade = Nome<Prioridade>(s.Prioridade), Ajudam = s.Ajudam };
            Exigir(setores.TryAdd(s.Id, setor), "setor repetido");
            foreach (var (servico, quantos) in s.Feitos) setor._feitos.Add(servico, quantos);
            foreach (var (item, quantos) in s.Gastos) setor._gastos.Add(item, quantos);
            if (s.Buraco is { } b)
            {
                foreach (var c in (LugarSalvo[])[b.Menor, b.Maior with { Y = 0 }, b.EscadaMenor, b.EscadaMaior with { Y = 0 }]) CelulaValida(c);
                Exigir(b.Maior.Y >= 0 && b.Maior.Y <= m.Altura && b.Menor.X <= b.Maior.X && b.Menor.Z <= b.Maior.Z && b.EscadaMenor.X <= b.EscadaMaior.X && b.EscadaMenor.Z <= b.EscadaMaior.Z && b.Lado is >= -1 and < LadosDaEscada &&
                    b.Chao.Length == (b.EscadaMaior.X - b.EscadaMenor.X + 1) * (b.EscadaMaior.Z - b.EscadaMenor.Z + 1), "buraco inválido");
                setor.Molde = new Buraco(b.Menor, b.Maior, b.Lado, b.EscadaMenor, b.EscadaMaior, b.Chao);
            }
            if (s.Tunel is { } u)
            {
                Exigir(Tunel.Larguras.Contains(u.Largura) && u.Trechos.Length is > 0 and <= 1000, "túnel inválido");
                foreach (var t in u.Trechos)
                {
                    CelulaValida(t.Entrada);
                    Exigir(Math.Abs(t.Dx) + Math.Abs(t.Dz) == 1 && t.Passo is >= -1 and <= 1 && t.Comprimento is > 0 and <= Tunel.ComprimentoMaximo, "trecho de túnel inválido");
                }
                setor.Molde = new Tunel(u.Largura, u.Trechos.Select(t => new Trecho(t.Entrada, t.Dx, t.Dz, t.Passo, t.Comprimento)).ToArray());
            }
            colonia._setores.Add(setor);
            if (s.Ativo) colonia._ativos[(int)setor.Tipo] = setor;
        }
        Setor? SetorSalvo(int? id) => id is not { } qual ? null : setores.TryGetValue(qual, out var setor) ? setor : throw new FormatException($"Setor inexistente: {qual}.");
        // Até 30/12/2026 só havia urgente ou não.
        static Prioridade? Propria(string? nome, bool urgente) => nome is not null ? Nome<Prioridade>(nome) : urgente ? Prioridade.MuitoAlta : null;
        if (d.NomeDoMundo is { } mundoSalvo) colonia.BatizarMundo(mundoSalvo);
        foreach (var (chave, quantos) in d.Marcos?.Contadores ?? []) { Numero(quantos, "contador", 0, int.MaxValue); colonia._contadores.Add(chave, quantos); }
        colonia._cumpridos.UnionWith(d.Marcos?.Cumpridos ?? []);
        var postos = new Dictionary<string, Posto>();
        foreach (var p in d.Postos)
        {
            CelulaValida(p.Canto);
            var ponte = p.Ponte is { } plano ? Ponte(plano) : null;
            Exigir(ponte is null || p.Tipo == "base:ponte", "tipo do plano de ponte inválido");
            var tipo = ponte is null ? antiga ? NaVersao3(catalogos.Postos[p.Tipo]) : catalogos.Postos[p.Tipo] : new TipoPosto("base:ponte", "ponte", [[Corda]], new Receita([], null, 0f, ""),
                new Dictionary<string, int> { [Corda] = ponte.Cordas }, Comprimento(ponte.A, ponte.B) * MontagemPorBloco);
            var trecho = p.Trecho?.Select(c => (Celula)c).ToArray();
            Exigir(tipo.Trilho == trecho is not null, "trecho de trilho inválido");
            if (trecho is not null)
            {
                foreach (var c in trecho) { CelulaValida(c); Exigir(!colonia.NoTrilho(c) && colonia._trilhosMarcados.Add(c), "trilhos sobrepostos"); }
                Exigir(trecho.Length is > 0 and <= TrilhosPorObra && trecho[0] == (Celula)p.Canto && !p.Pronto, "trecho de trilho inválido");
                tipo = DoTrecho(tipo, trecho.Length);
            }
            int Receita(string? nome)
            {
                if (tipo.Opcoes.Count == 0 && nome is null) return 0;
                var correspondencias = tipo.Opcoes.Select((r, i) => (r, i)).Where(r => NomeDaReceita(r.r) == nome).ToArray();
                Exigir(correspondencias.Length == 1, $"receita desconhecida ou ambígua '{nome}' em '{p.Tipo}'");
                return correspondencias[0].i;
            }
            Numero(p.Dano, "dano do posto", 0, 1e6); Numero(p.Gerado, "geração do posto");
            Exigir(p.Giro is >= 0 and <= 3, "giro de posto inválido");
            var posto = new Posto(Id(p.Id), tipo, p.Canto) { Girado = p.Girado, Giro = p.Giro, SoFila = p.SoFila, Repetir = p.Repetir, Pronto = p.Pronto, Trancada = p.Trancada,
                Dano = p.Dano, SemCristal = p.SemCristal, SoAceita = p.SoAceita, Escolhida = Receita(p.Receita), Gerado = p.Gerado, Propria = Propria(p.Propria, p.Urgente), Setor = p.Pronto ? null : SetorSalvo(p.Setor), Ponte = ponte, Trecho = trecho };
            Exigir(posto.Setor is null || posto.Setor.Tipo == TipoSetor.Obras, "posto em setor inválido");
            if (p.Crescido is { } crescido)
            {
                Numero(crescido, "crescimento do casulo");
                Exigir(posto.Pronto && posto.Receita.Cresce > 0f, "posto que não é casulo com um Gelmo crescendo");
                posto.Crescido = Math.Min(crescido, posto.Receita.Cresce);
            }
            if (p.Enxame is { } abelhas)
            {
                Exigir(tipo.Colmeia is not null, "abelhas fora de uma colmeia");
                posto.Enxame = Enxame(abelhas);
            }
            if (p.Carrinho is { } carro)
            {
                Exigir(posto.Pronto && tipo.Carrinho > 0 && carro.Linha.Length is 0 or >= 4, "carrinho inválido");
                Numero(carro.Andado, "lugar do carrinho", 0, Math.Max(0, carro.Linha.Length - 3));
                Exigir(carro.Carga.All(c => c.Value > 0 && catalogos.Itens[c.Key] is not null) && carro.Carga.Values.Sum() <= tipo.Carrinho, "carga do carrinho inválida");
                posto.Carrinho = new Carrinho { Etapa = Nome<EtapaDoCarrinho>(carro.Etapa), Andado = carro.Andado, AndadoAntes = carro.Andado, Total = carro.Carga.Values.Sum() };
                foreach (var c in carro.Linha) { CelulaValida(c); posto.Carrinho._linha.Add(c); }
                foreach (var (item, quantos) in carro.Carga) posto.Carrinho._carga.Add(item, quantos);
            }
            if (p.Lascas is { } lascas)
            {
                Exigir(p.Pronto && tipo.Sentinela is { } s && lascas.Length <= s.Carga && lascas.All(s.Municao.Contains) && p.Tiros >= 0 && p.Tiros < s.TirosPorLasca, "carga de sentinela inválida");
                posto.Lascas.AddRange(lascas);
                posto.Tiros = p.Tiros;
            }
            if (p.Planta is { } noVaso)
            {
                Exigir(tipo.Enfeite?.Vaso is not null && catalogos.Plantas.ContainsKey(noVaso), "planta de vaso inválida");
                posto.Planta = noVaso;
            }
            foreach (var pedido in p.Encomendas)
            {
                Exigir((tipo.SobEncomenda || (p.SoFila && AceitaFila(tipo))) && pedido.Restante > 0, "encomenda inválida");
                posto._encomendas.Add(new Encomenda { Id = Id(pedido.Id), Receita = Receita(pedido.Receita), Restante = pedido.Restante, Conjunto = pedido.Conjunto, Lote = pedido.Lote });
            }
            Exigir(posto.Encomendas.Count == 0 || posto.Escolhida == posto.Encomendas[0].Receita, "fila e receita não correspondem");
            foreach (var (c, _) in posto.Celulas()) CelulaValida(c);
            postos.Add(p.Id, posto);
            if (p.SemChao) { Exigir(tipo.Fixo, "posto móvel sem chão"); colonia._semChao.Add(posto); }
            else
            {
                Exigir(!posto.Celulas().Any(c => colonia._lugares.ContainsKey(c.Celula)), "postos sobrepostos");
                colonia._postos.Add(posto); colonia.DefinirLugares(posto);
                if (posto.Pronto && posto.Trancada) foreach (var c in posto.Vao()) nav.PorObstaculo(c);
            }
        }
        foreach (var posto in colonia._postos.Where(p => p.Tipo.Ala is not null))
        {
            var ala = colonia._postos.SingleOrDefault(p => p.Tipo.Id == posto.Tipo.Ala && p.Canto == posto.Canto);
            Exigir(ala is not null && ala.Pronto == posto.Pronto, "bancada sem a outra metade");
            posto.Juntar(ala!);
        }
        Exigir(!colonia._postos.Any(p => p.Principal is null && catalogos.Postos.Values.Any(t => t.Ala == p.Tipo.Id)), "metade de uma bancada sozinha");
        var gelmos = new Dictionary<string, Gelmo>();
        foreach (var g in d.Gelmos)
        {
            CelulaValida(g.Celula); PontoValido(g.Posicao);
            Exigir(!string.IsNullOrWhiteSpace(g.Nome) && g.Nome.Length <= 160, "nome do Gelmo inválido");
            Numero(g.Vida, "vida do Gelmo", 0, 100); Numero(g.Saciedade, "saciedade", 0, 100);
            Numero(g.Trabalho, "trabalho"); Numero(g.Golpe, "golpe"); Numero(g.DesmaiadoAte, "desmaio");
            Numero(g.SemLutarAte, "intervalo de luta"); Numero(g.ProximoDescanso, "descanso"); Numero(g.VelocidadeDeQueda, "velocidade de queda");
            Numero(g.InicioDaQueda, "início da queda", 0, m.Altura); Numero(g.TontoAte, "tontura"); Numero(g.ProximaRefeicao, "refeição");
            Numero(g.Levantada, "postura", 0, 1);
            if (g.Guarda is { } vigia) CelulaValida(vigia);
            Exigir(g.Flechas is >= 0 and <= 1000 && (g.Flechas > 0) == (g.TipoDeFlecha is not null) && (g.TipoDeFlecha is null || catalogos.Itens[g.TipoDeFlecha].Flecha > 0f), "aljava inválida");
            var gelmo = new Gelmo { Id = Id(g.Id), Nome = g.Nome, Celula = g.Celula, Posicao = g.Posicao, PosicaoAnterior = g.Posicao,
                Motivo = Nome<Motivo>(g.Motivo), Nadando = g.Nadando, Caindo = g.Caindo, Vida = g.Vida, Desmaiado = g.Desmaiado, Ferido = g.Ferido,
                LutaOrdenada = g.LutaOrdenada, Golpe = g.Golpe, DesmaiadoAte = g.DesmaiadoAte, SemLutarAte = g.SemLutarAte,
                ProximoDescanso = g.ProximoDescanso, VelocidadeDeQueda = g.VelocidadeDeQueda, InicioDaQueda = g.InicioDaQueda,
                Tonto = g.Tonto, TontoAte = g.TontoAte, Saciedade = g.Saciedade, MotivoDaFome = Nome<Motivo>(g.MotivoDaFome),
                ProximaRefeicao = g.ProximaRefeicao, Trabalho = g.Trabalho, Flechas = g.Flechas, TipoDeFlecha = g.TipoDeFlecha,
                Guarda = g.Guarda is { } guarda ? (Celula)guarda : null, Levantada = g.Levantada, Setor = SetorSalvo(g.Setor), Parado = g.Parado, Segurando = g.Segurando, Recolhendo = g.Recolhendo, EsperaAte = colonia.Agora + g.Espera, UltimoProgresso = colonia.Agora,
                Postura = g.Postura is null ? Postura.Agressiva : Nome<Postura>(g.Postura), Voltar = g.Voltar is { } volta ? (Celula)volta : null };
            gelmos.Add(g.Id, gelmo); colonia._gelmos.Add(gelmo);
        }
        var itens = new Dictionary<string, Item>();
        foreach (var i in d.Itens)
        {
            CelulaValida(i.Celula); var tipo = catalogos.Itens[i.Tipo];
            Exigir(i.Quantidade >= 0 && i.Quantidade <= catalogos.MaiorMonte(i.Tipo), "quantidade de item inválida");
            var item = new Item { Id = Id(i.Id), Tipo = i.Tipo, Quantidade = i.Quantidade, Celula = i.Celula,
                Carregador = Ref(gelmos, i.Carregador), VestidoPor = Ref(gelmos, i.VestidoPor), Recolher = i.Recolher, Fica = i.Fica };
            if (i.Enxame is { } levadas)
            {
                Exigir(catalogos.Postos.GetValueOrDefault(i.Tipo)?.Colmeia is not null, "abelhas num item que não é colmeia");
                item.Enxame = Enxame(levadas);
            }
            Exigir(item.Carregador is null || item.VestidoPor is null, "item nas mãos e vestido ao mesmo tempo");
            if (i.Solto) colonia._itens.Add(item);
            if (item.VestidoPor is { } vestido)
            {
                Exigir(!i.Solto && tipo.Equipamento is not null && i.Quantidade == 1, "equipamento inválido");
                Exigir(vestido._equipamentos.TryAdd(tipo.Equipamento!.Lugar, item), "dois equipamentos no mesmo lugar");
            }
            else if (item.Carregador is { } carregador && item.Quantidade > 0)
            {
                Exigir(i.Solto && carregador.Item is null, "carga duplicada"); carregador.Item = item;
            }
            else if (i.Solto && item.Quantidade > 0) colonia._itensNoChao.TryAdd(item.Celula, item);
            itens.Add(i.Id, item);
        }
        var ocos = new Dictionary<string, Oco>();
        foreach (var o in d.Ocos)
        {
            CelulaValida(o.Celula); CelulaValida(o.Saida); PontoValido(o.Posicao);
            Exigir(o.Saida.X == 0 || o.Saida.Z == 0 || o.Saida.X == m.Largura - 1 || o.Saida.Z == m.Profundidade - 1, "saída do Oco fora da borda");
            Numero(o.VidaCheia, "vida cheia do Oco", 0.001, 1_000_000); Numero(o.Vida, "vida do Oco", 0.001, o.VidaCheia); Numero(o.Dano, "golpe do Oco", 0, 1_000_000);
            Numero(o.Tempo, "tempo do Oco");
            Numero(o.Perdido, "tempo perdido"); Numero(o.GrudadoAte, "lentidão do Oco"); Numero(o.ProximaBusca, "próxima busca"); Numero(o.ProximaPedrada, "próxima pedrada"); Numero(o.AbreEm, "abertura do Oco");
            Numero(o.InicioDaQueda ?? 0f, "início da queda do Oco", 0, m.Altura); Numero(o.VelocidadeDeQueda, "velocidade de queda do Oco");
            var oco = new Oco { Tipo = colonia.TipoDoInimigo(o.Tipo), Id = Id(o.Id), Saida = o.Saida, Celula = o.Celula, Posicao = o.Posicao, PosicaoAnterior = o.Posicao,
                Vida = o.Vida, VidaCheia = o.VidaCheia, Dano = o.Dano, GrudadoAte = o.GrudadoAte, ComCoracao = o.ComCoracao, DaOnda = o.DaOnda, Tempo = o.Tempo, Perdido = o.Perdido,
                ProximaBusca = o.ProximaBusca, ProximaPedrada = o.ProximaPedrada, Mae = o.Mae, AbreEm = o.AbreEm,
                InicioDaQueda = o.InicioDaQueda, VelocidadeDeQueda = o.VelocidadeDeQueda };
            ocos.Add(o.Id, oco); colonia._ocos.Add(oco);
        }
        Exigir(colonia._ocos.Count(o => o.ComCoracao) <= 1, "mais de um Oco carrega o cristal");
        foreach (var g in d.Gelmos) gelmos[g.Id].Inimigo = Ref(ocos, g.Inimigo);
        foreach (var f in d.Flechas ?? [])
        {
            PontoValido(f.De); Numero(f.Dano, "dano da flecha", 0, 1_000_000); Numero(f.Voo, "voo da flecha", 0.001, 60); Numero(f.Falta, "voo da flecha", 0, f.Voo); Numero(f.Atravessa, "flecha que atravessa", 0, 16);
            var faisca = catalogos.Postos.TryGetValue(f.Tipo, out var atirador) && atirador.Sentinela is not null;
            Exigir(faisca || catalogos.Itens[f.Tipo].Flecha > 0f, "flecha inválida");
            colonia._flechas.Add(new FlechaNoAr { Tipo = f.Tipo, De = f.De, Alvo = Ref(ocos, f.Alvo)!, Dano = f.Dano, Voo = f.Voo, Falta = f.Falta, Atravessa = f.Atravessa, Faisca = faisca });
        }
        foreach (var p in d.Pedras ?? [])
        {
            PontoValido(p.De); PontoValido(p.Para); Numero(p.Dano, "dano da pedra", 0, 1_000_000); Numero(p.Voo, "voo da pedra", 0.001, 60); Numero(p.Tempo, "voo da pedra", 0, p.Voo);
            Numero(p.Obra, "obra da pedra", 0, 1_000_000); colonia.TipoDoInimigo(p.DeTipo);
            if (p.Cria is not null) { colonia.TipoDoInimigo(p.Cria); Exigir(p.Saida is not null, "cria sem saída"); CelulaValida(p.Saida!.Value); }
            // Quem atirou pode já ter caído: o id só escolhe a aparência dela.
            var quem = 0;
            Exigir(p.DeQuem.Length > 1 && p.DeQuem[0] == 'e' && int.TryParse(p.DeQuem.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out quem), "identidade inválida");
            colonia._pedras.Add(new PedraNoAr { De = p.De, Para = p.Para, Dano = p.Dano, Voo = p.Voo, Tempo = p.Tempo, DeQuem = quem, DeTipo = p.DeTipo, Cria = p.Cria, Obra = p.Obra, DaOnda = p.DaOnda, Saida = p.Saida is { } saida ? saida : default });
        }
        foreach (var t in d.Tarefas)
        {
            CelulaValida(t.Destino); if (t.Assento is { } assento) CelulaValida(assento);
            if (t.Especie is { } especie) Exigir(catalogos.Plantas.ContainsKey(especie) || (t.Tipo == nameof(TipoTarefa.ColherMel) && especie == Pote), $"espécie desconhecida '{especie}'");
            if (t.UltimoTeste is { } ultimo) Numero(ultimo, "último teste"); Numero(t.ProximoTeste, "próximo teste");
            var tarefa = new Tarefa { Id = Id(t.Id), Tipo = Nome<TipoTarefa>(t.Tipo), Destino = t.Destino,
                Assento = t.Assento is { } a ? (Celula)a : null, Item = Ref(itens, t.Item), LugarDoCorpo = t.LugarDoCorpo, Dono = Ref(gelmos, t.Dono),
                Automatica = t.Automatica, Estado = Nome<EstadoTarefa>(t.Estado), Motivo = Nome<Motivo>(t.Motivo), Executor = Ref(gelmos, t.Executor),
                Posto = Ref(postos, t.Posto), Descricao = t.Descricao, Categoria = Nome<Categoria>(t.Categoria), Propria = Propria(t.Propria, t.Urgente), Setor = SetorSalvo(t.Setor), Servico = t.Servico,
                Especie = t.Especie, UltimoTeste = t.UltimoTeste ?? double.NegativeInfinity, ProximoTeste = t.ProximoTeste,
                ValidadeDasReservas = colonia.Agora + ValidadeDaReserva,
                Peca = t.Peca is { } peca ? Peca(peca) : null, Entregues = t.Entregues, Degrau = t.Degrau, Demolir = t.Demolir, Deixar = t.Deixar };
            Exigir(tarefa.Degrau is null || (tarefa.Tipo == TipoTarefa.Cavar && tarefa.Degrau is >= 0 and <= 3), "degrau inválido");
            Exigir(tarefa.Peca is null || (tarefa.Tipo == TipoTarefa.Construir && tarefa.Peca.Ancora == tarefa.Destino), "peça fora de uma obra");
            Exigir(tarefa.Entregues >= 0 && tarefa.Entregues < (tarefa.Peca is { } comPeca ? Math.Max(comPeca.Forma.Custo, antiga ? 2 : 1) : int.MaxValue), "blocos entregues inválidos");
            Exigir(tarefa.Tipo is not (TipoTarefa.Levar or TipoTarefa.Pegar or TipoTarefa.Comer or TipoTarefa.Vestir or TipoTarefa.Encher) || tarefa.Item is not null, "falta item na tarefa");
            Exigir(tarefa.Tipo != TipoTarefa.Produzir || tarefa.Posto is not null, "falta posto na produção");
            Exigir(tarefa.Tipo != TipoTarefa.Plantar || tarefa.Especie is not null, "falta espécie no plantio");
            Exigir(tarefa.Ativa == (tarefa.Executor is not null), "executor e estado da tarefa não correspondem");
            if (tarefa.Executor is { } executor)
            {
                Exigir(executor.Tarefa is null, "Gelmo executa duas tarefas"); executor.Tarefa = tarefa;
                Exigir(tarefa.Dono is null || tarefa.Dono == executor, "ordem direta executada por outro Gelmo");
                Exigir(tarefa.Item?.Carregador is null || tarefa.Item.Carregador == executor || tarefa.Item.Quantidade == 0, "tarefa usa carga de outro Gelmo");
                Exigir(tarefa.Item?.VestidoPor is null, "tarefa reserva equipamento já vestido");
                if (tarefa.Item is { } item && tarefa.Tipo != TipoTarefa.Encher) colonia._reservas.ReservarItem(item, tarefa);
                if (tarefa.Tipo is TipoTarefa.Largar or TipoTarefa.Levar && !colonia._lugares.ContainsKey(tarefa.Destino)) colonia._reservas.ReservarDestino(tarefa.Destino, tarefa);
                if (tarefa.Assento is { } a0) colonia._reservas.ReservarDestino(a0, tarefa);
            }
            colonia._tarefas.Add(tarefa);
            if (tarefa.Peca is { Forma.Fina: not null } daBorda)
            {
                CelulaValida(tarefa.Destino);
                if (tarefa.Estado != EstadoTarefa.Concluida) Exigir(colonia._obrasFinas.TryAdd(Borda.De(daBorda), tarefa), "obras sobrepostas");
            }
            else if (tarefa.Estado != EstadoTarefa.Concluida && tarefa.Tipo is TipoTarefa.Cavar or TipoTarefa.Coletar or TipoTarefa.Plantar or TipoTarefa.Construir or TipoTarefa.Reparar)
                foreach (var c in tarefa.Peca?.Celulas ?? [tarefa.Destino])
                {
                    CelulaValida(c);
                    Exigir(colonia._obras.TryAdd(c, tarefa), "obras sobrepostas");
                }
            colonia._haConcluidas |= tarefa.Estado == EstadoTarefa.Concluida;
        }
        foreach (var setor in colonia._setores) colonia.SituarNoTunel(setor);
        // Onde cabe um item ou outro, vale o que já está lá ou a caminho.
        foreach (var (c, lugar) in colonia._lugares.ToArray())
            if (lugar.Aceita is { } aceita && (colonia.ItemEm(c)?.Tipo ?? colonia._tarefas.Find(t => t.Tipo == TipoTarefa.Levar && t.Destino == c && t.Estado != EstadoTarefa.Concluida)?.Item?.Tipo) is { } tem && aceita.Contains(tem))
                colonia._lugares[c] = lugar with { Tipo = tem };
        foreach (var q in d.Quedas)
        {
            CelulaValida(new(q.X, (int)q.Altura, q.Z)); Numero(q.Altura, "altura da queda", 0, m.Altura);
            Exigir(q.Material is >= 0 and <= 64, "material da queda inválido");
            Numero(q.Velocidade, "velocidade da queda"); Numero(q.Tombo, "tombo");
            colonia._quedas.Add(new Queda { Id = Id(q.Id), Bloco = catalogos.Blocos.IndiceDe(q.Bloco), X = q.X, Z = q.Z,
                Altura = q.Altura, AlturaAnterior = q.Altura, Velocidade = q.Velocidade, Tombo = q.Tombo, Material = q.Material });
        }
        foreach (var dano in d.Danos) { CelulaValida(dano.Celula); Numero(dano.Dano, "dano"); colonia._danos.Add(dano.Celula, dano.Dano); }
        foreach (var e in d.Escadas) { CelulaValida(e.Celula); Numero(e.Uso, "uso da escada", 0, colonia.Agora); nav.PorEscada(e.Celula); colonia._usoDaEscada.Add(e.Celula, e.Uso); }
        Exigir(d.Prioridades.Length == Enum.GetValues<Categoria>().Length && d.Prioridades.Select(p => p.Categoria).Distinct().Count() == d.Prioridades.Length, "prioridades incompletas");
        foreach (var p in d.Prioridades) colonia._prioridades[(int)Nome<Categoria>(p.Categoria)] = Nome<Prioridade>(p.Prioridade);
        foreach (var s in d.Sobras) { _ = catalogos.Blocos.IndiceDe(s.Bloco); Numero(s.Quantidade, "sobra", 0, 1); colonia._sobraDaQueda.Add(s.Bloco, s.Quantidade); }
        if (d.DeslocamentoCalendario is { } deslocamento)
        {
            // O calendário pode andar atrás do tick: partidas antigas ganham um dia novo ao abrir.
            Exigir(d.Tick + deslocamento >= 0 && deslocamento <= 1_000_000_000_000, "deslocamento do calendário inválido");
            colonia.IniciarCalendario(); colonia.Calendario!.Restaurar(d.Tick, deslocamento);
            Exigir(colonia.Calendario.Dia == d.Cabecalho.Dia && d.UltimoDia == colonia.Calendario.Dia, "dia do calendário não corresponde");
            colonia.OndasVencidas = d.OndasVencidas ?? colonia.Calendario.OndasAteOntem;
            Exigir(colonia.OndasVencidas >= 0 && colonia.OndasVencidas <= colonia.Calendario.OndasAteOntem + 1, "ondas vencidas fora dos limites");
        }
        if (d.Onda is { } onda)
        {
            Exigir(colonia.Calendario is not null && onda.Noite >= 1 && onda.Quantidade > 0 && onda.Quantidade <= colonia.Calendario.Regras.QuantidadeMaxima && onda.Entraram >= 0 && onda.Entraram <= onda.Quantidade &&
                onda.ProximaEntradaTick >= 0 && onda.Entradas.Length <= 2, "onda inválida");
            var entradas = onda.Entradas.Select(e => { CelulaValida(e.Celula); return new EntradaDaOnda(Nome<BordaDoMapa>(e.Borda), e.Celula); }).ToArray();
            colonia.OndaAtual = new Onda(onda.Noite, onda.Quantidade, entradas, onda.ProximaEntradaTick) { Entraram = onda.Entraram, Cancelada = onda.Cancelada, Motivo = onda.Motivo };
        }
        if (d.Camera is { } camera)
        {
            PontoValido(new(camera.X, camera.Y, camera.Z)); Numero(camera.Giro, "giro da câmera", -1e9, 1e9);
            Numero(camera.Inclinacao, "inclinação da câmera", 0.25, 1.5); Numero(camera.Distancia, "distância da câmera", 8, 220);
            Numero(camera.DistanciaDesejada, "distância desejada", 8, 220);
        }
        // Partida de antes dos setores: o que estava marcado entra nos primeiros.
        if (d.Setores is null)
        {
            foreach (var tarefa in colonia._tarefas)
                if (tarefa.Estado != EstadoTarefa.Concluida) colonia.PorNoSetor(tarefa);
            foreach (var posto in colonia._postos)
            {
                if (posto.Pronto || posto.Principal is not null) continue;
                colonia.PorNoSetor(posto);
                colonia.RepassarPrioridade(posto);
            }
        }
        // A ordem de mover atacando volta a ser a ida que ele tinha.
        foreach (var g in d.Gelmos.Where(g => g.Avancando))
            gelmos[g.Id].Avanco = colonia._tarefas.LastOrDefault(t => t.Dono == gelmos[g.Id] && t.Tipo == TipoTarefa.Ir && t.Estado != EstadoTarefa.Concluida);
        colonia._retomarAposCarga = true;
        return colonia;
    }

    /// <summary>Até a versão 3, cada lugar do estrado e do armazém era uma célula só.</summary>
    private static TipoPosto NaVersao3(TipoPosto tipo) => tipo.Lado == 1 ? tipo :
        tipo with { Lado = 1, Lugares = tipo.Lugares.Select(l => l.Where(c => c != TipoPosto.Extensao).ToArray()).Where(l => l.Length > 0).ToArray() };

    /// <summary>
    /// Desde a versão 4, uma pedra faz uma peça inteira, e os lugares de quem guarda têm o tamanho dela.
    /// Os estrados e armazéns antigos crescem em volta de onde estavam. Se não couberem, o que guardavam fica
    /// no chão, junto com o que custaram.
    /// </summary>
    internal void AtualizarDaVersao3()
    {
        foreach (var tarefa in _tarefas.Where(t => t.Peca is { } peca && t.Entregues >= peca.Forma.Custo).ToArray())
        {
            CriarItem(MaterialDaObra(tarefa.Peca), tarefa.Destino, tarefa.Entregues, true);
            tarefa.Entregues = 0;
        }
        var antigos = _postos.Where(p => _catalogos!.Postos.GetValueOrDefault(p.Tipo.Id)?.Lado > p.Tipo.Lado).ToArray();
        foreach (var antigo in antigos) Retirar(antigo, 0f);
        foreach (var antigo in antigos)
        {
            var tipo = _catalogos!.Postos[antigo.Tipo.Id];
            var novo = (from recuo in Enumerable.Range(0, (tipo.Largura - antigo.Largura + 1) * (tipo.Profundidade - antigo.Profundidade + 1))
                let x = recuo % (tipo.Largura - antigo.Largura + 1)
                let z = recuo / (tipo.Largura - antigo.Largura + 1)
                select Colocar(new Posto(_proximoId++, tipo, antigo.Canto with { X = antigo.Canto.X - x, Z = antigo.Canto.Z - z }) { Pronto = antigo.Pronto, Propria = antigo.Propria, Setor = antigo.Setor }))
                .FirstOrDefault(p => p is not null);
            if (novo is not null || !antigo.Pronto) continue;
            foreach (var (item, quantos) in tipo.Custo ?? []) CriarItem(item, antigo.Canto, quantos);
        }
    }

    /// <summary>
    /// Desde a versão 5, o Gelmo nasce num casulo. As forjas já foram abertas como casulos, no mesmo lugar e com o
    /// material em cima. As prontas devolvem o que custaram; nas obras, o que já foi entregue vai para o chão ao lado.
    /// </summary>
    internal void AtualizarDaVersao4()
    {
        foreach (var posto in _postos.Where(p => p.Tipo.Id == Partidas.Casulo).ToArray())
        {
            if (!posto.Pronto)
            {
                DefinirLugares(posto);
                continue;
            }
            CriarItem(BlocoDePedra, posto.Canto, 2);
            CriarItem("base:barra_cobre", posto.Canto, 2);
        }
    }

    /// <summary>A bancada mudou por dentro sem mudar de tamanho: o que estava num lugar que não serve mais vai para o chão ao lado.</summary>
    internal void AtualizarDaVersao6()
    {
        foreach (var posto in _postos.Where(p => p.Tipo.Id == Partidas.Bancada).ToArray()) DefinirLugares(posto);
    }

    /// <summary>Partida de antes do jardim: a horta selvagem, as frutíferas, os cristais e as colmeias aparecem onde houver lugar, longe do que já foi construído.</summary>
    internal void AtualizarDaVersao8()
    {
        var livre = (int x, int z) =>
        {
            var c = new Celula(x, Mundo.AlturaDoChao(x, z), z);
            return PodePlantar(c) && !_plantas.ContainsKey(c) && !_obras.ContainsKey(c) && ItemEm(c) is null && !_navegacao.TemPonte(c) && TipoEm(c with { Y = c.Y - 1 })?.Id == "base:grama" &&
                !_postos.Exists(p => Math.Max(Math.Abs(p.Canto.X - x), Math.Abs(p.Canto.Z - z)) < 16);
        };
        foreach (var planta in GeradorPlantas.Povoar(Mundo.Largura, Mundo.AlturaDoChao, livre, _plantas.Values, Agua.Nivel, 1))
        {
            PorPlanta(CelulaDa(planta), planta);
            if (TipoDa(planta)!.Barra) _navegacao.PorObstaculo(CelulaDa(planta));
        }
        EspalharColmeias();
    }

    /// <summary>A fornalha passou a guardar minério, lenha e barras dentro dela: o que estava em volta vai para o chão ao lado.</summary>
    internal void AtualizarDaVersao7()
    {
        foreach (var posto in _postos.Where(p => p.Tipo.Id is Partidas.Fornalha or Partidas.Forja).ToArray()) DefinirLugares(posto);
    }

    /// <summary>A forja e a fundição ganharam um terceiro lugar de material, e a obra da forja pede cobre em vez de ferro.</summary>
    internal void AtualizarDaVersao9()
    {
        foreach (var posto in _postos.Where(p => p.Tipo.Id is Partidas.Forja or Partidas.Fundicao).ToArray()) DefinirLugares(posto);
    }

    private void RetomarAposCarga()
    {
        if (!_retomarAposCarga) return;
        _retomarAposCarga = false;
        PararTrabalhoDeQuemSoLuta();
        foreach (var gelmo in _gelmos)
        {
            if (gelmo.Tarefa is not { } tarefa) continue;
            RegistrarProgresso(gelmo);
            // Já trabalhava neste lugar: mantém o progresso e a carga, inclusive refeição e cama.
            if (gelmo.Trabalho > 0f && _reservas.TentarPosicao(gelmo.Celula, tarefa)) continue;
            BuscarCaminho(gelmo);
        }
    }
}
