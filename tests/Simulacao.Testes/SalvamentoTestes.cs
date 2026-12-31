using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Simulacao.Colonia;
using Simulacao.Conteudo;
using Simulacao.Salvamento;
using Simulacao.Terreno;
using Xunit.Abstractions;

namespace Simulacao.Testes;

public class SalvamentoTestes(ITestOutputHelper saida)
{
    private static readonly DateTimeOffset Data = new(2026, 12, 28, 10, 20, 30, TimeSpan.FromHours(-3));
    private static Celula Em(int x, int z, int y = 8) => new(x, y, z);

    private static Colonia.Colonia Plano(int gelmos = 1, bool rio = false, params Planta[] plantas)
    {
        var mundo = new Mundo(48, 32, 48);
        for (var z = 0; z < 48; z++)
        for (var x = 0; x < 48; x++)
            mundo.PreencherColuna(x, z, 0, rio && x >= 30 ? 5 : 8, Base.Blocos.IndiceDe("base:terra"));
        var colonia = new Colonia.Colonia(new Navegacao(mundo, rio ? 7.7f : 0, plantas), Base.Tudo, plantas);
        for (var i = 0; i < gelmos; i++) colonia.CriarGelmo("Gelmo " + i, Em(10 + i, 10));
        return colonia;
    }

    private static void Passar(Colonia.Colonia colonia, double segundos)
    {
        for (var i = 0; i < segundos * 20; i++) colonia.Tick();
    }

    private static void Ate(Colonia.Colonia colonia, Func<bool> condicao, int segundos = 90)
    {
        for (var i = 0; i < segundos * 20 && !condicao() && !colonia.Acabou; i++) colonia.Tick();
        Assert.True(condicao(), $"Condição não atingida aos {colonia.Agora:0.00} s.");
    }

    private static RetratoPartida Retrato(Colonia.Colonia colonia, CameraSalva? camera = null) => Partidas.Capturar(colonia, Data, ["base"], "Teste", camera);
    private static byte[] Salvar(Colonia.Colonia colonia) => Retrato(colonia).Gravar();
    private static Colonia.Colonia Carregar(byte[] bytes, Catalogos? catalogos = null) => Partidas.Carregar(bytes, catalogos ?? Base.Tudo, ["base"]).Colonia;

    private static byte[] Descomprimir(byte[] arquivo)
    {
        using var origem = new MemoryStream(arquivo);
        using var gzip = new GZipStream(origem, CompressionMode.Decompress);
        using var destino = new MemoryStream();
        gzip.CopyTo(destino);
        return destino.ToArray();
    }

    private static byte[] Comprimir(byte[] json)
    {
        using var destino = new MemoryStream();
        using (var gzip = new GZipStream(destino, CompressionLevel.Fastest, leaveOpen: true)) gzip.Write(json);
        return destino.ToArray();
    }

    private static byte[] Alterar(byte[] arquivo, Func<DadosPartida, DadosPartida> alterar)
    {
        var dados = JsonSerializer.Deserialize(Descomprimir(arquivo), JsonPartida.Default.DadosPartida)!;
        return Comprimir(JsonSerializer.SerializeToUtf8Bytes(alterar(dados), JsonPartida.Default.DadosPartida));
    }

    private static DadosPartida Dados(Colonia.Colonia colonia) => JsonSerializer.Deserialize(Descomprimir(Salvar(colonia)), JsonPartida.Default.DadosPartida)!;

    private static Dictionary<string, int> Materiais(Colonia.Colonia colonia) => colonia.Itens.Concat(colonia.Gelmos.SelectMany(g => g.Equipamentos.Values))
        .GroupBy(i => i.Tipo).ToDictionary(g => g.Key, g => g.Sum(i => i.Quantidade));

    private static void Iguais(Dictionary<string, int> a, Dictionary<string, int> b) => Assert.Equal(a.OrderBy(p => p.Key), b.OrderBy(p => p.Key));

    private Colonia.Colonia IdaEVolta(Colonia.Colonia colonia)
    {
        var tempo = Stopwatch.StartNew();
        var retrato = Retrato(colonia);
        var captura = tempo.Elapsed.TotalMilliseconds;
        tempo.Restart();
        var bytes = retrato.Gravar();
        var escrita = tempo.Elapsed.TotalMilliseconds;
        tempo.Restart();
        var carregada = Carregar(bytes);
        var leitura = tempo.Elapsed.TotalMilliseconds;
        Assert.Equal(Descomprimir(bytes), Descomprimir(Salvar(carregada)));
        Iguais(Materiais(colonia), Materiais(carregada));
        saida.WriteLine($"Retrato {captura:0.00} ms; JSON/gzip {escrita:0.00} ms; carga {leitura:0.00} ms; arquivo {bytes.Length:N0} bytes.");
        Assert.True(bytes.Length < 2 * 1024 * 1024);
        return carregada;
    }

    [Fact]
    public void Mundo_alterado_tabela_de_nomes_camera_data_mods_e_retrato_independente()
    {
        var colonia = Plano();
        colonia.Mundo.Definir(15, 8, 15, Base.Blocos.IndiceDe("base:pedra_talhada"));
        var camera = new CameraSalva(14, 8, 14, 1, 0.5f, 40, 35);
        var retrato = Retrato(colonia, camera);
        var bytes = retrato.Gravar();
        colonia.Mundo.Definir(15, 8, 15, CatalogoBlocos.Ar);
        colonia.Gelmos[0].Vida = 50;
        var carregada = Partidas.Carregar(bytes, Base.Tudo, ["base"]);
        Assert.Equal(camera, carregada.Camera);
        Assert.Equal(Data, carregada.Cabecalho.Data);
        Assert.Equal(["base"], carregada.Cabecalho.Mods);
        Assert.Equal(100, carregada.Colonia.Gelmos[0].Vida);
        Assert.Equal("base:pedra_talhada", Base.Blocos[carregada.Colonia.Mundo.Obter(15, 8, 15)].Id);
        Assert.Equal(bytes, retrato.Gravar());
        using var fluxo = new MemoryStream(bytes);
        Assert.Equal("Teste", Partidas.LerCabecalho(fluxo).Nome);
        Assert.True(fluxo.CanRead);
        var json = Encoding.UTF8.GetString(Descomprimir(bytes));
        Assert.Contains("\"nomes\":[", json);
        Assert.Contains("base:pedra_talhada", json);
        Assert.DoesNotContain("$type", json);
        IdaEVolta(carregada.Colonia);
    }

    [Fact]
    public void Conteudo_e_receitas_sobrevivem_a_outra_ordem_dos_catalogos()
    {
        var colonia = Plano();
        var posto = colonia.CriarPosto("base:fornalha", Em(18, 18))!;
        colonia.EscolherReceita(posto, 1);
        var bytes = Salvar(colonia);
        var catalogos = new Catalogos();
        string Ler(string nome) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mods", "base", nome));
        var blocos = JsonSerializer.Deserialize<JsonElement[]>(Ler("blocos.json"))!;
        catalogos.Blocos.CarregarJson("base", JsonSerializer.Serialize(blocos.Reverse()));
        catalogos.Itens.CarregarJson("base", Ler("itens.json"));
        catalogos.CarregarPlantas("base", Ler("plantas.json"));
        var postos = System.Text.Json.Nodes.JsonNode.Parse(Ler("postos.json"))!.AsArray();
        foreach (var p in postos)
            if (p?["receitas"] is System.Text.Json.Nodes.JsonArray receitas)
            {
                var copias = receitas.Select(r => r!.DeepClone()).Reverse().ToArray();
                receitas.Clear(); foreach (var r in copias) receitas.Add(r);
            }
        catalogos.CarregarPostos("base", postos.ToJsonString());
        catalogos.CarregarInimigos("base", Ler("inimigos.json"));
        catalogos.CarregarInvasoes(Ler("invasoes.json"));
        var carregada = Carregar(bytes, catalogos);
        Assert.NotEqual(Base.Blocos.IndiceDe("base:terra"), catalogos.Blocos.IndiceDe("base:terra"));
        Assert.Equal(posto.Receita.Sai, carregada.Postos[0].Receita.Sai);
        Assert.Equal(Descomprimir(bytes), Descomprimir(Salvar(carregada)));
    }

    [Fact]
    public void Gelmo_carregando_conclui_entrega_sem_duplicar_nem_perder()
    {
        var colonia = Plano();
        var item = colonia.CriarItem("base:lenha", Em(12, 10), 4);
        var tarefa = colonia.PedirTransporte(item, Em(24, 10));
        Ate(colonia, () => colonia.Gelmos[0].Item is not null);
        Assert.NotNull(colonia.Gelmos[0].Tarefa);
        var carregada = IdaEVolta(colonia);
        Assert.Equal(colonia.Gelmos[0].Item!.Id, carregada.Gelmos[0].Item!.Id);
        Passar(colonia, 50); Passar(carregada, 50);
        Assert.Equal(EstadoTarefa.Concluida, tarefa.Estado);
        Assert.Empty(carregada.Tarefas);
        Assert.Empty(carregada.Reservas.Donos);
        Assert.Equal(4, carregada.Itens.Where(i => i.Tipo == "base:lenha").Sum(i => i.Quantidade));
        Iguais(Materiais(colonia), Materiais(carregada));
    }

    [Fact]
    public void Gelmo_comendo_com_assento_mantem_porcao_e_progresso()
    {
        var colonia = Plano();
        var mesa = colonia.CriarPosto("base:fogueira", Em(15, 15))!;
        // Montagem pronta por estado permitido aos testes; ingredientes não entram nesta refeição.
        mesa.Pronto = true;
        var ajustada = Carregar(Salvar(colonia));
        var gelmo = ajustada.Gelmos[0];
        gelmo.Saciedade = 20;
        ajustada.CriarItem("base:batata_geodo", Em(12, 10), 4);
        Ate(ajustada, () => gelmo.Item is not null && gelmo.Tarefa?.Tipo == TipoTarefa.Comer && gelmo.Trabalho > 0.5f);
        Assert.NotNull(gelmo.Tarefa!.Assento);
        var carregada = IdaEVolta(ajustada);
        var progresso = gelmo.Trabalho;
        carregada.Tick();
        Assert.True(carregada.Gelmos[0].Trabalho >= progresso);
        Passar(ajustada, 4); Passar(carregada, 3.95);
        Assert.Null(carregada.Gelmos[0].Item);
        Assert.Equal(3, carregada.Comida);
        Assert.Equal(gelmo.Saciedade, carregada.Gelmos[0].Saciedade, 3);
        Assert.True(carregada.Gelmos[0].Saciedade > 90);
    }

    [Theory]
    [InlineData("desmaiado")]
    [InlineData("cama")]
    [InlineData("lutando")]
    public void Gelmo_ferido_desmaiado_na_cama_ou_lutando(string estado)
    {
        var colonia = Plano();
        var gelmo = colonia.Gelmos[0];
        var espada = colonia.CriarItem("base:espada", Em(11, 10));
        colonia.OrdenarVestir(gelmo, espada);
        Ate(colonia, () => gelmo.Equipamentos.Count == 1);
        if (estado == "lutando")
        {
            var oco = colonia.ChamarOco()!;
            oco.Celula = Em(12, 10); oco.Posicao = oco.PosicaoAnterior = oco.Celula.Centro;
            colonia.OrdenarAtacar([gelmo], oco);
            Passar(colonia, 1);
            Assert.NotNull(gelmo.Inimigo);
        }
        else
        {
            gelmo.Ferido = true; gelmo.Vida = 12;
            if (estado == "desmaiado") { gelmo.Desmaiado = true; gelmo.DesmaiadoAte = colonia.Agora + 10; }
            else
            {
                var cama = colonia.CriarPosto("base:cama", Em(15, 15))!;
                cama.Pronto = true;
                colonia = Carregar(Salvar(colonia)); gelmo = colonia.Gelmos[0];
                Ate(colonia, () => gelmo.Tarefa?.Tipo == TipoTarefa.Descansar && gelmo.Trabalho > 0);
            }
        }
        var carregada = IdaEVolta(colonia);
        Assert.Single(carregada.Gelmos[0].Equipamentos);
        if (estado == "lutando") { Passar(colonia, 1); Passar(carregada, 1); Assert.True(carregada.Ocos[0].Vida < Oco.VidaComum); }
        else { Passar(carregada, 100); Assert.False(carregada.Gelmos[0].Ferido); Assert.False(carregada.Gelmos[0].Desmaiado); }
    }

    [Fact]
    public void Oco_fugindo_com_o_cristal_continua_ate_o_fim()
    {
        var colonia = Plano(0);
        var coracao = colonia.CriarPosto("base:coracao", Em(23, 23))!;
        var oco = colonia.ChamarOco()!;
        Ate(colonia, () => oco.ComCoracao);
        Passar(colonia, 2);
        Assert.True(coracao.SemCristal);
        var carregada = IdaEVolta(colonia);
        Assert.True(carregada.Ocos[0].ComCoracao);
        Passar(colonia, 60); Passar(carregada, 60);
        Assert.True(colonia.Acabou); Assert.True(carregada.Acabou);
        IdaEVolta(carregada);
    }

    [Fact]
    public void Arvore_ferida_e_toco_continuam()
    {
        var colonia = Plano(1, true, new Planta("base:carvalho", 28.5f, 8, 20.5f, 0.4f, 1), new Planta("base:pinheiro", 24.5f, 8, 20.5f, 0.4f, 1));
        colonia.PedirColeta(Em(24, 20));
        Ate(colonia, () => colonia.TocoEm(Em(24, 20)));
        var corte = colonia.PedirColeta(Em(28, 20))!;
        Ate(colonia, () => colonia.VidaDaArvore(Em(28, 20)) == 60f);
        colonia.Cancelar(corte);
        var carregada = IdaEVolta(colonia);
        Assert.True(carregada.TocoEm(Em(24, 20)));
        Assert.Equal(60f, carregada.VidaDaArvore(Em(28, 20)));
        Passar(carregada, 23);
        Assert.Equal(180f, carregada.VidaDaArvore(Em(28, 20)));
    }

    [Fact]
    public void Plantas_mudas_rebrota_e_agua_represada_com_vazoes_continuam()
    {
        var colonia = Plano(2, true, new Planta("base:batateira", 28.5f, 8, 20.5f, 0.4f, 1));
        colonia.CriarItem("base:batata_geodo", Em(24, 12), 8);
        var plantio = colonia.PedirPlantio(Em(26, 14), "base:batateira_plantada")!;
        var arvore = colonia.PedirPlantio(Em(20, 14), "base:carvalho")!;
        var colheita = colonia.PedirColeta(Em(28, 20))!;
        Ate(colonia, () => plantio.Estado == EstadoTarefa.Concluida && arvore.Estado == EstadoTarefa.Concluida && colheita.Estado == EstadoTarefa.Concluida);
        for (var x = 30; x < 48; x++) colonia.Mundo.Definir(x, 5, 24, Base.Blocos.IndiceDe("base:pedra_talhada"));
        Passar(colonia, 3);
        Assert.Equal(3, colonia.Mudas);
        var carregada = IdaEVolta(colonia);
        Passar(colonia, 3); Passar(carregada, 3);
        var antes = Dados(colonia).Agua; var depois = Dados(carregada).Agua;
        Assert.Equal(antes.Profundidades, depois.Profundidades);
        Assert.Equal(antes.ParaX, depois.ParaX); Assert.Equal(antes.ParaZ, depois.ParaZ);
        // Continua até a próxima etapa, ainda com água disponível.
        Passar(carregada, 160);
        Assert.Contains(carregada.Plantas, p => p.Tipo == "base:carvalho" && p.Escala > 0.2f);
    }

    [Fact]
    public void Postos_girados_montagem_receita_encomendas_urgencia_e_danos()
    {
        var colonia = Plano(2);
        var porta = colonia.CriarPosto("base:porta_madeira", Em(20, 20), true)!;
        Assert.NotNull(porta);
        colonia.Trancar(porta, true);
        porta.Dano = 24;
        var armeiro = colonia.CriarPosto("base:armeiro", Em(16, 16))!;
        Assert.NotNull(armeiro);
        colonia.Encomendar(armeiro, 0, 2); colonia.Encomendar(armeiro, 1, 3);
        colonia.DefinirUrgencia(armeiro, true);
        colonia.DefinirPrioridade(Categoria.Cavar, Prioridade.Parada);
        var obra = colonia.PedirCavar(Em(14, 14, 7))!;
        colonia.DefinirUrgencia(obra, true);
        colonia.OrdenarIr([colonia.Gelmos[0]], Em(35, 30));
        var carregada = IdaEVolta(colonia);
        var portaNova = carregada.Postos.Single(p => p.Id == porta.Id);
        Assert.True(portaNova.Girado); Assert.True(portaNova.Trancada); Assert.Equal(24, portaNova.Dano);
        Assert.Equal(2, carregada.Postos.Single(p => p.Id == armeiro.Id).Encomendas.Count);
        Assert.Equal(Prioridade.Parada, carregada.PrioridadeDe(Categoria.Cavar));
        Assert.Contains(carregada.Tarefas, t => t.Dono?.Id == colonia.Gelmos[0].Id);
        Assert.Contains(carregada.Tarefas, t => t.Id == obra.Id && t.Urgente);
    }

    [Fact]
    public void Producao_em_andamento_retem_progresso_fila_e_ingredientes()
    {
        var colonia = Plano();
        var armeiro = colonia.CriarPosto("base:armeiro", Em(15, 15))!;
        armeiro.Pronto = true;
        colonia = Carregar(Salvar(colonia)); armeiro = colonia.Postos[0];
        colonia.Encomendar(armeiro, 0, 1);
        foreach (var (tipo, quantidade) in armeiro.Receita.Entra)
            colonia.CriarItem(tipo, armeiro.Entradas.First(c => colonia.ItemEm(c) is null), quantidade);
        Ate(colonia, () => colonia.Gelmos[0].Tarefa?.Tipo == TipoTarefa.Produzir && colonia.Gelmos[0].Trabalho > 2);
        var progresso = colonia.Gelmos[0].Trabalho;
        var carregada = IdaEVolta(colonia);
        carregada.Tick(); Assert.True(carregada.Gelmos[0].Trabalho > progresso);
        Passar(colonia, 30); Passar(carregada, 29.95);
        Assert.Empty(carregada.Postos[0].Encomendas);
        Assert.Single(carregada.Itens, i => i.Tipo == "base:espada");
        Iguais(Materiais(colonia), Materiais(carregada));
    }

    [Fact]
    public void Equipamento_em_todos_os_lugares_e_necessidades_com_prazos()
    {
        var colonia = Plano();
        var gelmo = colonia.Gelmos[0];
        foreach (var tipo in (string[])["base:espada", "base:escudo", "base:capacete", "base:armadura"])
        {
            colonia.OrdenarVestir(gelmo, colonia.CriarItem(tipo, gelmo.Celula with { X = gelmo.Celula.X + 1 }));
            Ate(colonia, () => gelmo.Tarefa is null);
        }
        Assert.Equal(4, gelmo.Equipamentos.Count);
        gelmo.Tonto = true; gelmo.TontoAte = colonia.Agora + 2;
        gelmo.MotivoDaFome = Motivo.SemCaminho; gelmo.ProximaRefeicao = colonia.Agora + 9;
        gelmo.SemLutarAte = colonia.Agora + 4; gelmo.ProximoDescanso = colonia.Agora + 6;
        gelmo.Saciedade = 23; gelmo.Vida = 57;
        var carregada = IdaEVolta(colonia);
        Assert.Equal(colonia.DefesaDe(gelmo), carregada.DefesaDe(carregada.Gelmos[0]));
        Assert.Equal(colonia.LentidaoDe(gelmo), carregada.LentidaoDe(carregada.Gelmos[0]));
        Passar(carregada, 2.1); Assert.False(carregada.Gelmos[0].Tonto);
        carregada.OrdenarTirar(carregada.Gelmos[0], "peito"); Passar(carregada, 2);
        Assert.Equal(3, carregada.Gelmos[0].Equipamentos.Count);
        Assert.Single(carregada.Itens, i => i.Tipo == "base:armadura");
    }

    [Fact]
    public void Partida_antiga_com_equipado_carregando_larga_a_carga_e_devolve_a_tarefa()
    {
        var colonia = Plano();
        colonia.CriarItem("base:espada", Em(20, 20));
        var levar = colonia.PedirTransporte(colonia.CriarItem("base:lenha", Em(12, 10), 2), Em(40, 40));
        Ate(colonia, () => colonia.Gelmos[0].Item is not null);
        // Antes desta regra, dava para vestir a espada e continuar carregando.
        var antiga = Alterar(Salvar(colonia), d => d with
        {
            Itens = d.Itens.Select(i => i.Tipo == "base:espada" ? i with { VestidoPor = d.Gelmos[0].Id, Solto = false } : i).ToArray(),
        });
        var carregada = Carregar(antiga);
        var gelmo = carregada.Gelmos[0];
        Passar(carregada, 5);
        Assert.Null(gelmo.Item);
        Assert.Null(gelmo.Tarefa);
        Assert.Equal(EstadoTarefa.Livre, carregada.Tarefas.Single(t => t.Id == levar.Id).Estado);
        Assert.Equal(2, carregada.Itens.Single(i => i.Tipo == "base:lenha").Quantidade);
        carregada.OrdenarTirar(gelmo);
        Ate(carregada, () => carregada.ItemEm(Em(40, 40)) is { Tipo: "base:lenha", Quantidade: 2 });
    }

    [Fact]
    public void Dano_em_blocos_e_plano_de_ordens_em_camadas_sobrevivem()
    {
        var colonia = Plano(0);
        colonia.CriarPosto("base:coracao", Em(23, 23));
        for (var x = 0; x < 48; x++)
        for (var y = 8; y <= 10; y++) colonia.Mundo.Definir(x, y, 12, Base.Blocos.IndiceDe("base:pedra_talhada"));
        var oco = colonia.ChamarOco()!;
        Ate(colonia, () => oco.Golpe is not null && oco.Tempo == 0);
        Assert.NotEmpty(Dados(colonia).Danos);
        var baixo = colonia.PedirConstruir(Em(15, 20))!;
        var alto = colonia.PedirConstruir(Em(15, 20, 9))!;
        Assert.NotNull(baixo); Assert.NotNull(alto);
        var carregada = IdaEVolta(colonia);
        Assert.Equal(Dados(colonia).Danos, Dados(carregada).Danos);
        Assert.Equal(2, carregada.Tarefas.Count(t => t.Tipo == TipoTarefa.Construir));
    }

    [Fact]
    public void Escadas_temporarias_uso_e_gelmo_em_queda_ou_nadando()
    {
        var colonia = Plano();
        var bytes = Alterar(Salvar(colonia), d => d with
        {
            Escadas = [new EscadaSalva(new LugarSalvo(20, 8, 20), 0)],
            Gelmos = [d.Gelmos[0] with { Caindo = true, VelocidadeDeQueda = 1, InicioDaQueda = 14, Posicao = new PontoSalvo(10.5f, 13, 10.5f) }]
        });
        var caindo = Carregar(bytes);
        Assert.Single(caindo.Escadas);
        IdaEVolta(caindo);
        Passar(caindo, 5);
        Assert.False(caindo.Gelmos[0].Caindo);
        Assert.Equal(8, caindo.Gelmos[0].Posicao.Y);
        var nadando = Carregar(Alterar(Salvar(Plano()), d => d with
        {
            Gelmos = [d.Gelmos[0] with { Nadando = true, Posicao = new PontoSalvo(12.5f, 8, 10.5f) }]
        }));
        IdaEVolta(nadando); Passar(nadando, 4);
        Assert.False(nadando.Gelmos[0].Nadando);
        Assert.Equal(nadando.Gelmos[0].Celula.Centro, nadando.Gelmos[0].Posicao);
    }

    [Fact]
    public void Posto_fixo_sem_chao_nao_desaparece_e_reassenta_depois_da_carga()
    {
        var colonia = Plano(0);
        var coracao = colonia.CriarPosto("base:coracao", Em(20, 20))!;
        colonia.Mundo.Definir(20, 7, 20, CatalogoBlocos.Ar);
        Assert.Empty(colonia.Postos);
        Assert.Single(Dados(colonia).Postos, p => p.SemChao);
        var carregada = IdaEVolta(colonia);
        Passar(colonia, 2); Passar(carregada, 2);
        Assert.Single(carregada.Postos, p => p.Id == coracao.Id);
        IdaEVolta(carregada);
    }

    [Fact]
    public void Ponte_pronta_e_plano_ainda_em_montagem()
    {
        var colonia = Plano(2);
        for (var z = 0; z < 48; z++)
        for (var x = 20; x < 27; x++)
        for (var y = 2; y < 8; y++) colonia.Mundo.Definir(x, y, z, CatalogoBlocos.Ar);
        var ponte = colonia.PedirPonte(Em(19, 15), Em(27, 15))!;
        Assert.NotNull(ponte);
        colonia.CriarItem(Colonia.Colonia.Corda, Em(12, 12), 4);
        Passar(colonia, 2);
        var carregada = IdaEVolta(colonia);
        Passar(colonia, 80); Passar(carregada, 80);
        Assert.Single(colonia.Pontes); Assert.Single(carregada.Pontes);
        Iguais(Materiais(colonia), Materiais(carregada));
        var novamente = IdaEVolta(carregada);
        novamente.OrdenarIr([novamente.Gelmos[0]], Em(32, 15));
        Passar(novamente, 30);
        Assert.True(novamente.Gelmos[0].Celula.X >= 27);
    }

    [Fact]
    public void Bloco_no_ar_nao_some_nem_duplica_material_e_guarda_sobra_fracionaria()
    {
        var colonia = Plano(0);
        colonia.Mundo.Definir(20, 15, 20, Base.Blocos.IndiceDe("base:pedra"));
        colonia.Mundo.Definir(21, 15, 20, Base.Blocos.IndiceDe("base:terra"));
        colonia.Tick(); colonia.Tick();
        Assert.Equal(2, colonia.Quedas.Count);
        Assert.Equal(CatalogoBlocos.Ar, colonia.Mundo.Obter(20, 15, 20));
        var carregada = IdaEVolta(colonia);
        Passar(colonia, 4); Passar(carregada, 4);
        Assert.Empty(carregada.Quedas);
        Assert.Equal(12, carregada.Itens.Sum(i => i.Quantidade));
        Assert.NotEmpty(Dados(carregada).Sobras);
        Iguais(Materiais(colonia), Materiais(carregada));
        IdaEVolta(carregada);
    }

    [Fact]
    public void Calendario_onda_pendente_entradas_e_amanhecer_preservam_horario()
    {
        var colonia = Plano(0);
        colonia.IniciarCalendario();
        var inicio = (long)colonia.Calendario!.InicioDaNoite(4) * 20;
        colonia.Calendario.Restaurar(0, inicio);
        colonia.Tick();
        Assert.Equal(1, colonia.OndaAtual!.Entraram);
        var carregada = IdaEVolta(colonia);
        Assert.Equal((160f, 160f, 8f), (carregada.Ocos[0].Vida, carregada.Ocos[0].VidaCheia, carregada.Ocos[0].Dano));
        var pendente = carregada.OndaAtual!.ProximaEntradaTick;
        Passar(carregada, 14.95);
        Assert.Equal(1, carregada.OndaAtual.Entraram);
        carregada.Tick(); Assert.Equal(2, carregada.OndaAtual.Entraram);
        Assert.Equal(pendente + 300, carregada.OndaAtual.ProximaEntradaTick);
        // Pulo cruza o amanhecer sem envelhecer a colônia.
        carregada.PularParaProximoEntardecer();
        Assert.Empty(carregada.Ocos); Assert.True(carregada.OndaAtual.Cancelada);
        IdaEVolta(carregada);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    public void Partida_real_com_obras_producao_plantacao_represa_encomenda_e_onda(int semente)
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, semente);
        var colonia = InicioDeJogo.Criar(mapa, Base.Tudo);
        Celula Centro(int x, int z) => new(x, 16, z);
        var estrado = colonia.CriarPosto("base:estrado", Centro(116, 116))!;
        var bancada = colonia.CriarPosto("base:bancada", Centro(121, 116))!;
        var armeiro = colonia.CriarPosto("base:armeiro", Centro(127, 116))!;
        Assert.NotNull(estrado); Assert.NotNull(bancada); Assert.NotNull(armeiro);
        colonia.Encomendar(armeiro, 0);
        colonia.CriarItem("base:lenha", Centro(116, 123), 16);
        colonia.CriarItem("base:fibra", Centro(116, 125), 80);
        colonia.CriarItem("base:barra_ferro", Centro(116, 127), 4);
        colonia.CriarItem("base:barra_cobre", Centro(118, 127), 1);
        colonia.CriarItem("base:tabua", Centro(120, 127), 2);
        colonia.CriarItem(Colonia.Colonia.BlocoDePedra, Centro(116, 129), 12);
        var obras = new List<Tarefa>();
        for (var x = 134; x < 138; x++)
        for (var y = 16; y <= 17; y++) obras.Add(colonia.PedirConstruir(new Celula(x, y, 134))!);
        Assert.All(obras, o => Assert.NotNull(o));
        // Um agricultor junto à margem permite exercitar o terreno real sem uma viagem pelo mapa inteiro.
        var margem = (from z in Enumerable.Range(20, 216) from x in Enumerable.Range(20, 216)
            let c = new Celula(x, mapa.Mundo.AlturaDoChao(x, z), z)
            where colonia.PodeCultivar(c, "base:batateira_plantada")
            orderby Navegacao.Distancia(c, Centro(128, 128)) select c).First();
        colonia.CriarGelmo("Agricultor", margem with { X = margem.X - 1 });
        colonia.CriarItem("base:batata_geodo", margem with { Z = margem.Z + 1 }, 8);
        var plantio = colonia.PedirPlantio(margem, "base:batateira_plantada")!;
        Assert.NotNull(plantio); obras.Add(plantio);
        var barragem = (from z in Enumerable.Range(Math.Max(1, margem.Z - 7), 15)
            from x in Enumerable.Range(Math.Max(1, margem.X - 7), 15)
            let c = new Celula(x, mapa.Mundo.AlturaDoChao(x, z), z)
            where colonia.Agua.Profundidade(x, z) > 0.1f
            orderby Navegacao.Distancia(c, margem) select c).First();
        // A represa altera o rio antes da captura, que deve guardar o leito e a vazão resultantes.
        mapa.Mundo.Definir(barragem.X, barragem.Y, barragem.Z, Base.Blocos.IndiceDe("base:pedra_talhada"));
        var calendario = colonia.Calendario!;
        calendario.Restaurar(0, (long)calendario.InicioDaNoite(4) * 20);
        Passar(colonia, 3);
        Assert.NotNull(colonia.OndaAtual); Assert.NotEmpty(colonia.Ocos);
        Assert.Contains(obras, o => o.Estado != EstadoTarefa.Concluida);
        var carregada = IdaEVolta(colonia);
        // O amanhecer cancela os invasores nas duas partidas, preservando o plano e os horários salvos.
        colonia.PularParaProximoEntardecer(); carregada.PularParaProximoEntardecer();
        // Com pouca comida, eles também param para colher as frutas de perto.
        Passar(colonia, 150); Passar(carregada, 150);
        // Antes de a onda seguinte chegar: ela destrói a forja que achar no caminho.
        Assert.Empty(colonia.Postos.Single(p => p.Id == armeiro.Id).Encomendas);
        Assert.Empty(carregada.Postos.Single(p => p.Id == armeiro.Id).Encomendas);
        Passar(colonia, 110); Passar(carregada, 110);
        Assert.All(obras, o => Assert.True(o.Estado == EstadoTarefa.Concluida, $"{o.Tipo} em {o.Destino}: {o.Estado}, {o.Motivo}"));
        Assert.DoesNotContain(carregada.Tarefas, t => obras.Any(o => o.Id == t.Id));
        Assert.All(carregada.Postos.Where(p => p.Tipo.Id is "base:estrado" or "base:bancada" or "base:armeiro"), p => Assert.True(p.Pronto));
        Assert.Contains(carregada.Itens, i => i.Tipo == "base:espada");
        // No meio da onda, as lutas das duas partidas não andam iguais: o Coração pode estar na árvore, no chão ou nas costas de um deles.
        var (antes, depois) = (Materiais(colonia), Materiais(carregada));
        foreach (var (c, materiais) in new[] { (colonia, antes), (carregada, depois) })
        {
            materiais.Remove(Colonia.Colonia.CristalDoCoracao, out var noChao);
            Assert.Equal(1, noChao + c.Ocos.Count(o => o.ComCoracao) + c.Postos.Count(p => p.Tipo.Id == Colonia.Colonia.Coracao && !p.SemCristal));
        }
        Iguais(antes, depois);
        saida.WriteLine($"Semente {semente}: obras concluídas nas duas partidas, aos {carregada.Agora:0.00} s.");
    }

    [Fact]
    public async Task Gravacao_de_retrato_em_paralelo_nao_consulta_a_colonia_viva()
    {
        var colonia = Plano(3);
        colonia.PedirCavar(Em(15, 15, 7));
        var retrato = Retrato(colonia);
        var esperado = retrato.Gravar();
        var gravacao = Task.Run(retrato.Gravar);
        Passar(colonia, 20);
        Assert.Equal(esperado, await gravacao);
        Assert.Equal(0, Carregar(esperado).Agora);
    }

    [Theory]
    [InlineData("vazio")]
    [InlineData("metade")]
    [InlineData("rodape")]
    [InlineData("versao")]
    [InlineData("mod")]
    [InlineData("bloco")]
    [InlineData("item")]
    [InlineData("planta")]
    [InlineData("posto")]
    [InlineData("receita")]
    [InlineData("motivo")]
    [InlineData("posicao")]
    [InlineData("quantidade")]
    [InlineData("referencia")]
    [InlineData("duplicado")]
    [InlineData("dimensoes")]
    [InlineData("sequencias")]
    [InlineData("vazao")]
    public void Arquivo_ruim_da_erro_em_portugues_e_partida_atual_fica_intacta(string defeito)
    {
        var colonia = Plano(1, false, new Planta("base:tufo", 20.5f, 8, 20.5f, 0, 1));
        colonia.CriarItem("base:lenha", Em(12, 12));
        colonia.PedirCavar(Em(18, 18, 7));
        colonia.CriarPosto("base:fornalha", Em(24, 24));
        var bom = Salvar(colonia);
        var ruim = defeito switch
        {
            "vazio" => [], "metade" => bom[..(bom.Length / 2)], "rodape" => bom[..^1],
            _ => Alterar(bom, d => defeito switch
            {
                "versao" => d with { Cabecalho = d.Cabecalho with { Versao = 999 } },
                "mod" => d with { Cabecalho = d.Cabecalho with { Mods = ["ausente"] } },
                "bloco" => d with { Mundo = d.Mundo with { Nomes = d.Mundo.Nomes.Select(n => n == "base:terra" ? "base:sumiu" : n).ToArray() } },
                "item" => d with { Itens = [d.Itens[0] with { Tipo = "base:sumiu" }] },
                "planta" => d with { Plantas = [d.Plantas[0] with { Planta = d.Plantas[0].Planta with { Tipo = "base:sumiu" } }] },
                "posto" => d with { Postos = [d.Postos[0] with { Tipo = "base:sumiu" }] },
                "receita" => d with { Postos = [d.Postos[0] with { Receita = "base:sumiu" }] },
                "motivo" => d with { Tarefas = [d.Tarefas[0] with { Motivo = "Desconhecido" }] },
                "posicao" => d with { Gelmos = [d.Gelmos[0] with { Celula = new LugarSalvo(999, 8, 8) }] },
                "quantidade" => d with { Itens = [d.Itens[0] with { Quantidade = -3 }] },
                "referencia" => d with { Itens = [d.Itens[0] with { Carregador = "e99999" }] },
                "duplicado" => d with { Itens = [d.Itens[0], d.Itens[0]] },
                "dimensoes" => d with { Mundo = d.Mundo with { Largura = int.MaxValue } },
                "sequencias" => d with { Mundo = d.Mundo with { Sequencias = [0, int.MaxValue] } },
                "vazao" => d with { Agua = d.Agua with { ParaX = [-1e30f] } },
                _ => throw new InvalidOperationException()
            })
        };
        var erro = Assert.Throws<FormatException>(() => Carregar(ruim));
        Assert.False(string.IsNullOrWhiteSpace(erro.Message));
        Assert.True(erro.Message.Contains("Salvamento", StringComparison.OrdinalIgnoreCase) || erro.Message.Contains("salvar", StringComparison.OrdinalIgnoreCase) ||
            erro.Message.Contains("versão", StringComparison.OrdinalIgnoreCase) || erro.Message.Contains("mod", StringComparison.OrdinalIgnoreCase) ||
            erro.Message.Contains("receita", StringComparison.OrdinalIgnoreCase) || erro.Message.Contains("água", StringComparison.OrdinalIgnoreCase) ||
            erro.Message.Contains("referência", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(bom, Salvar(colonia));
    }

    [Fact]
    public void Versao_futura_com_outro_contrato_avisa_a_versao_antes_dos_campos()
    {
        var bytes = Comprimir(Encoding.UTF8.GetBytes("""{"cabecalho":{"versao":999},"campoDoFuturo":{}}"""));
        var erro = Assert.Throws<FormatException>(() => Carregar(bytes));
        Assert.Contains("Versão de salvamento 999 não suportada", erro.Message);
    }

    [Fact]
    public void Limite_descomprimido_recusa_arquivo_pequeno_que_expande_demais()
    {
        using var destino = new MemoryStream();
        using (var gzip = new GZipStream(destino, CompressionLevel.Fastest, leaveOpen: true))
        {
            var bloco = Enumerable.Repeat((byte)' ', 1024 * 1024).ToArray();
            for (var i = 0; i <= Partidas.LimiteDescomprimido / bloco.Length; i++) gzip.Write(bloco);
        }
        var erro = Assert.Throws<FormatException>(() => Carregar(destino.ToArray()));
        Assert.Contains("limite descomprimido", erro.Message);
    }

    [Fact]
    public void Byte_trocado_em_qualquer_ponto_do_arquivo_da_erro_claro()
    {
        var mapa = GeradorTerreno.Gerar(Base.Blocos, 1);
        var bytes = Partidas.Capturar(InicioDeJogo.Criar(mapa, Base.Tudo), DateTimeOffset.UnixEpoch, ["base"]).Gravar();
        for (var i = 10; i < bytes.Length; i += bytes.Length / 40)
        {
            var ruim = (byte[])bytes.Clone();
            ruim[i] ^= 0x5a;
            Assert.Throws<FormatException>(() => Partidas.LerCabecalho(new MemoryStream(ruim)));
        }
    }

    [Fact]
    public void Partida_da_versao_1_abre_com_as_quantidades_convertidas()
    {
        var colonia = Plano(1, false);
        var estrado = colonia.CriarPosto("base:estrado", Em(20, 20))!;
        colonia.CriarItem("base:cascalho", Em(12, 12), 7);
        colonia.CriarItem("base:fibra", Em(14, 12), 3);
        colonia.CriarItem("base:lenha", Em(16, 12), 2);
        var antigo = Alterar(Salvar(colonia), d => d with
        {
            Cabecalho = d.Cabecalho with { Versao = 1 },
            Postos = [d.Postos[0] with { Receita = "base:bloco_pedra" }],
            ProximoId = d.ProximoId + 1,
            Tarefas = [new TarefaSalva("e" + d.ProximoId, "Produzir", d.Postos[0].Canto, null, null, null, null, true, "Livre", "Nenhum", null, d.Postos[0].Id,
                "talhando bloco", "Produzir", false, null, null, 0, null, 0)],
        });
        var aberta = Carregar(antigo);
        Assert.Equal((44, 15, 2), (Quanto("base:cascalho"), Quanto("base:fibra"), Quanto("base:lenha")));
        Assert.Empty(aberta.Tarefas);
        Assert.Equal(estrado.Tipo, Assert.Single(aberta.Postos).Tipo);
        for (var i = 0; i < 60 * 20; i++) aberta.Tick();
        Assert.Equal(44, Quanto("base:cascalho"));

        int Quanto(string tipo) => aberta.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);
    }

    /// <summary>Volta a partida para a versão 2, em que porta, cama e escudo pediam 1 tora no lugar de 4 tábuas.</summary>
    private static byte[] NaVersao2(Colonia.Colonia colonia) => Alterar(Salvar(colonia), d => d with
    {
        Cabecalho = d.Cabecalho with { Versao = 2 },
        Itens = d.Itens.Select(i => i.Tipo == "base:tabua" ? i with { Tipo = "base:lenha", Quantidade = i.Quantidade / 4 } : i).ToArray(),
        Postos = d.Postos.Select(p => p with { Tipo = p.Tipo.Replace("_v10", "") }).ToArray(),
    });

    /// <summary>Porta e serraria da versão 10 continuam do tamanho que tinham; as novas têm o tamanho novo.</summary>
    [Fact]
    public void Portas_e_serraria_da_versao_10_ficam_como_eram()
    {
        var colonia = Plano(1, false);
        colonia.ConstrucaoInstantanea = true;
        var porta = colonia.CriarPosto("base:portao_reforcado_v10", Em(20, 20))!;
        colonia.Trancar(porta, true);
        colonia.CriarPosto("base:serraria_v10", Em(10, 10));
        Passar(colonia, 1);
        var aberta = Carregar(Alterar(Salvar(colonia), d => d with
        {
            Cabecalho = d.Cabecalho with { Versao = 10 }, Postos = d.Postos.Select(p => p with { Tipo = p.Tipo.Replace("_v10", "") }).ToArray(),
        }));
        Assert.Equal(["base:portao_reforcado_v10", "base:serraria_v10"], aberta.Postos.Select(p => p.Tipo.Id));
        Assert.Equal(["portão reforçado", "serraria"], aberta.Postos.Select(p => p.Tipo.Nome));
        Assert.True(aberta.Postos[0] is { Pronto: true, Trancada: true, Tipo.Porta.Altura: 3 });
        Passar(aberta, 5);
        Assert.Equal(2, Carregar(Salvar(aberta)).Postos.Count);
    }

    [Theory]
    [InlineData("base:porta_madeira_v10", true)]
    [InlineData("base:porta_ferragens_v10", false)]
    [InlineData("base:portao_reforcado_v10", true)]
    [InlineData("base:cama", false)]
    public void Obra_da_versao_2_continua_de_onde_parou_em_qualquer_momento(string tipo, bool girado)
    {
        var colonia = Plano(2, false);
        var obra = colonia.CriarPosto(tipo, Em(20, 20), girado)!;
        var x = 12;
        foreach (var (item, quantos) in obra.Tipo.Custo!) colonia.CriarItem(item, Em(x++, 12), quantos);
        // Toras de outra pilha não têm a ver com a obra e continuam toras.
        colonia.CriarItem("base:lenha", Em(30, 30), 3);
        var (nasMaos, antesDePegar, noLugar) = (false, false, false);
        for (var i = 0; i < 90 * 20 && !obra.Pronto; i++)
        {
            colonia.Tick();
            if (i % 10 != 0 || obra.Pronto) continue;
            var levando = colonia.Tarefas.Where(t => t.Tipo == TipoTarefa.Levar && t.Item!.Tipo == "base:tabua").ToArray();
            nasMaos |= levando.Any(t => t.Item!.Carregador is not null);
            antesDePegar |= levando.Any(t => t.Ativa && t.Item!.Carregador is null);
            noLugar |= obra.Entradas.Any(c => colonia.ItemEm(c)?.Tipo == "base:tabua");

            var aberta = Carregar(NaVersao2(colonia));
            // O que ainda estava no chão continua tora: aqui ela é serrada, para a obra poder terminar.
            foreach (var monte in aberta.Itens.Where(m => m.Tipo == "base:lenha" && m.Celula != Em(30, 30)).ToArray())
                aberta.CriarItem("base:tabua", Em(26, 26), monte.Quantidade * 4);
            for (var k = 0; k < 90 * 20 && !aberta.Postos[0].Pronto; k++) aberta.Tick();
            Assert.True(aberta.Postos[0].Pronto, $"parou com a partida salva no passo {i}");
            Assert.Equal(0, aberta.Itens.Where(m => m.Tipo == "base:tabua").Sum(m => m.Quantidade));
            Assert.Equal(3, aberta.ItemEm(Em(30, 30))!.Quantidade);
        }
        Assert.True(obra.Pronto);
        Assert.Equal((true, true, true), (nasMaos, antesDePegar, noLugar));
    }

    [Fact]
    public void Escudo_encomendado_na_versao_2_aproveita_as_toras_da_bancada()
    {
        var colonia = Plano(1, false);
        var armeiro = colonia.CriarPosto("base:armeiro", Em(20, 20))!;
        armeiro.Pronto = true;
        colonia = Carregar(Salvar(colonia));
        armeiro = colonia.Postos[0];
        colonia.Encomendar(armeiro, 1, 1);
        colonia.CriarItem("base:tabua", Em(14, 12), 8);
        Ate(colonia, () => armeiro.Entradas.Any(c => colonia.ItemEm(c) is { Tipo: "base:tabua", Quantidade: 8 }));
        var aberta = Carregar(NaVersao2(colonia));
        aberta.CriarItem("base:barra_ferro", Em(14, 12), 4);
        Ate(aberta, () => aberta.Itens.Any(i => i.Tipo == "base:escudo"));
        Assert.Equal("base:escudo", Assert.Single(aberta.Itens).Tipo);
    }

    /// <summary>Um estrado e um armazém da versão 3, de 2x2 células, com material em cima.</summary>
    private static byte[] NaVersao3(Colonia.Colonia colonia, params PostoSalvo[] postos) => Alterar(Salvar(colonia), d => d with
    {
        Cabecalho = d.Cabecalho with { Versao = 3 },
        Postos = postos.Select((p, i) => p with { Id = "e" + (d.ProximoId + i) }).ToArray(),
        ProximoId = d.ProximoId + postos.Length,
    });

    private static PostoSalvo Antigo(string tipo, Celula canto, bool pronto = true) => new("", tipo, canto, pronto, false, false, 0, false, null, 0, false, [], null, false);

    [Fact]
    public void Estrado_e_armazem_da_versao_3_crescem_para_onde_ha_espaco()
    {
        var colonia = Plano(2, false);
        var pedra = Base.Blocos.IndiceDe("base:pedra");
        // Encostado num muro à direita e atrás: só cabe para a esquerda e para a frente.
        for (var i = 0; i < 32; i++) colonia.Mundo.Definir(22, 8, i, pedra);
        colonia.CriarItem("base:cascalho", Em(20, 20), 90);
        colonia.CriarItem("base:cascalho", Em(12, 28), 10);
        colonia.CriarItem("base:bloco_pedra", Em(20, 21), 4);
        colonia.CriarItem("base:minerio_ferro", Em(11, 10), 30);
        var aberta = Carregar(NaVersao3(colonia, Antigo("base:estrado", Em(20, 20)), Antigo("base:armazem", Em(10, 10))));
        Assert.Equal(2, aberta.Postos.Count);
        Assert.All(aberta.Postos, p => Assert.Equal((4, 4, true), (p.Largura, p.Profundidade, p.Pronto)));
        Assert.Equal((Em(18, 20), Em(10, 10)), (aberta.Postos[0].Canto, aberta.Postos[1].Canto));
        for (var i = 0; i < 120 * 20; i++) aberta.Tick();
        Assert.Equal((0, 8, 30), (Quanto("base:cascalho"), Quanto("base:bloco_pedra"), Quanto("base:minerio_ferro")));
        Assert.All(aberta.Itens, i => Assert.Equal(i.Tipo, aberta.ItemGuardadoEm(i.Celula)));

        int Quanto(string tipo) => aberta.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);
    }

    [Fact]
    public void Armazem_da_versao_3_sem_espaco_devolve_as_toras_e_o_que_guardava()
    {
        var colonia = Plano(1, false);
        var pedra = Base.Blocos.IndiceDe("base:pedra");
        foreach (var (x, z) in ((int, int)[])[(9, 9), (12, 12), (9, 12), (12, 9)]) colonia.Mundo.Definir(x, 8, z, pedra);
        colonia.CriarItem("base:fibra", Em(11, 11), 30);
        var aberta = Carregar(NaVersao3(colonia, Antigo("base:armazem", Em(10, 10))));
        Assert.Empty(aberta.Postos);
        Assert.Equal(["base:fibra 30", "base:lenha 4"], aberta.Itens.Select(i => $"{i.Tipo} {i.Quantidade}").Order());
        aberta.Tick();
        IdaEVolta(aberta);
    }

    [Fact]
    public void Peca_pela_metade_da_versao_3_devolve_a_pedra_e_termina_com_uma()
    {
        var colonia = Plano(1, false);
        Assert.Equal(Motivo.Nenhum, colonia.Pedir(colonia.Planejar("base:duplo", Em(20, 20), Em(20, 20))));
        var aberta = Carregar(Alterar(Salvar(colonia), d => d with
        {
            Cabecalho = d.Cabecalho with { Versao = 3 },
            Tarefas = d.Tarefas.Select(t => t with { Entregues = 1 }).ToArray(),
        }));
        Assert.Equal((0, 1), (aberta.Tarefas[0].Entregues, Assert.Single(aberta.Itens).Quantidade));
        Ate(aberta, () => aberta.Tarefas.Count == 0);
        Assert.Single(aberta.Mundo.Pecas);
        Assert.Empty(aberta.Itens);
    }

    [Fact]
    public void Casulo_no_meio_do_crescimento_continua_do_mesmo_segundo()
    {
        var colonia = Colonia_com_casulo(out var casulo);
        Ate(colonia, () => casulo.Crescido > 40f, 180);
        var aberta = Carregar(Salvar(colonia));
        var outro = aberta.Postos.Single(p => p.Tipo.Id == "base:casulo");
        Assert.Equal(casulo.Crescido, outro.Crescido);
        Passar(aberta, 195);
        Assert.Equal(2, aberta.Gelmos.Count);
        Passar(aberta, 10);
        Assert.Equal(3, aberta.Gelmos.Count);
    }

    [Theory]
    [InlineData("base:cama", 5f)]
    [InlineData("base:casulo", -1f)]
    public void Crescimento_que_nao_faz_sentido_e_recusado(string tipo, float crescido)
    {
        var colonia = Colonia_com_casulo(out _);
        var ruim = Alterar(Salvar(colonia), d => d with { Postos = d.Postos.Select(p => p.Tipo == tipo ? p with { Crescido = crescido } : p).ToArray() });
        Assert.Throws<FormatException>(() => Carregar(ruim));
    }

    /// <summary>Dois Gelmos, três camas, uma árvore-mãe e um casulo prontos, com material para um nascimento.</summary>
    private static Colonia.Colonia Colonia_com_casulo(out Posto casulo)
    {
        var colonia = Plano(2, false);
        colonia.CriarPosto("base:coracao", Em(20, 14));
        casulo = colonia.CriarPosto("base:casulo", Em(20, 20))!;
        casulo.Pronto = true;
        for (var i = 0; i < 3; i++) colonia.CriarPosto("base:cama", Em(4 + i * 2, 4))!.Pronto = true;
        colonia = Carregar(Salvar(colonia));
        casulo = colonia.Postos.Single(p => p.Tipo.Id == "base:casulo");
        colonia.CriarItem("base:cascalho", Em(12, 20), 12);
        colonia.CriarItem("base:lasca_coracao", Em(14, 20));
        colonia.CriarItem("base:batata_geodo", Em(16, 24), 16);
        return colonia;
    }

    /// <summary>Volta a partida para a versão 4, em que o casulo era uma forja de 2 pedras e 2 barras de cobre.</summary>
    private static byte[] NaVersao4(Colonia.Colonia colonia) => Alterar(Salvar(colonia), d => d with
    {
        Cabecalho = d.Cabecalho with { Versao = 4 },
        Postos = d.Postos.Select(p => p.Tipo == "base:casulo" ? p with { Tipo = "base:forja", Receita = "moldando Gelmo" } : p).ToArray(),
        Itens = d.Itens.Select(i => i.Tipo switch
        {
            "base:lenha" => i with { Tipo = "base:bloco_pedra" },
            "base:fibra" => i with { Tipo = "base:barra_cobre", Quantidade = Math.Max(1, i.Quantidade / 10) },
            _ => i,
        }).ToArray(),
        Tarefas = d.Tarefas.Select(t => t.Descricao == "plantando semente" ? t with { Descricao = "moldando Gelmo" } : t).ToArray(),
    });

    [Fact]
    public void Forja_pronta_da_versao_4_vira_casulo_sem_perder_material_em_nenhum_momento()
    {
        var colonia = Colonia_com_casulo(out var casulo);
        var (abastecida, moldando) = (false, false);
        for (var i = 0; i < 90 * 20 && casulo.Crescido is null; i++)
        {
            colonia.Tick();
            if (i % 10 != 0 || casulo.Crescido is not null) continue;
            abastecida |= casulo.Entradas.Any(c => colonia.ItemEm(c) is not null);
            var molda = colonia.Tarefas.Any(t => t is { Tipo: TipoTarefa.Produzir, Ativa: true });
            moldando |= molda;
            var aberta = Carregar(NaVersao4(colonia));
            var novo = aberta.Postos.Single(p => p.Tipo.Id == "base:casulo");
            Assert.Equal((casulo.Canto, true), (novo.Canto, novo.Pronto));
            Iguais(new() { ["base:batata_geodo"] = 16, ["base:cascalho"] = 12, ["base:lasca_coracao"] = 1, ["base:bloco_pedra"] = 2, ["base:barra_cobre"] = 2 }, Materiais(aberta));
            Assert.DoesNotContain(aberta.Itens, m => m.Tipo is "base:bloco_pedra" or "base:barra_cobre" && aberta.ItemGuardadoEm(m.Celula) is not null);
            if (i % 200 != 0 && !molda) continue;
            Ate(aberta, () => novo.Crescido is not null);
            Assert.Equal(12, aberta.Comida);
        }
        Assert.Equal((true, true), (abastecida, moldando));
    }

    [Fact]
    public void Forja_em_obra_da_versao_4_vira_obra_de_casulo_e_solta_o_que_recebeu()
    {
        var colonia = Plano(2, false);
        colonia.CriarPosto("base:coracao", Em(20, 14));
        var obra = colonia.CriarPosto("base:casulo", Em(20, 20))!;
        colonia.CriarItem("base:lenha", Em(12, 12), 2);
        colonia.CriarItem("base:fibra", Em(14, 12), 20);
        var (entregue, montando) = (false, false);
        for (var i = 0; i < 90 * 20 && !obra.Pronto; i++)
        {
            colonia.Tick();
            if (i % 10 != 0 || obra.Pronto) continue;
            entregue |= obra.Entradas.Any(c => colonia.ItemEm(c) is not null);
            montando |= colonia.Tarefas.Any(t => t is { Tipo: TipoTarefa.Produzir, Ativa: true });
            var aberta = Carregar(NaVersao4(colonia));
            var nova = aberta.Postos.Single(p => p.Tipo.Id == "base:casulo");
            Assert.False(nova.Pronto);
            Iguais(new() { ["base:bloco_pedra"] = 2, ["base:barra_cobre"] = 2 }, Materiais(aberta));
            Assert.All(nova.Entradas, c => Assert.Null(aberta.ItemEm(c)));
            aberta.CriarItem("base:lenha", Em(12, 30), 2);
            aberta.CriarItem("base:fibra", Em(14, 30), 20);
            Ate(aberta, () => nova.Pronto);
            Iguais(new() { ["base:bloco_pedra"] = 2, ["base:barra_cobre"] = 2 }, Materiais(aberta));
        }
        Assert.Equal((true, true, true), (obra.Pronto, entregue, montando));
    }

    /// <summary>Volta o calendário para a versão 5: 13 minutos de dia, 2 de entardecer e 5 de noite.</summary>
    private static byte[] NaVersao5(Colonia.Colonia colonia, double minuto, OndaSalva? onda = null) => Alterar(Salvar(colonia), d => d with
    {
        Cabecalho = d.Cabecalho with { Versao = 5, Dia = (int)(minuto / 20) + 1 },
        UltimoDia = (int)(minuto / 20) + 1,
        DeslocamentoCalendario = (long)(minuto * 60 * 20) - d.Tick,
        Onda = onda,
    });

    [Fact]
    public void Ondas_vencidas_sao_salvas_e_sem_elas_valem_as_noites_que_passaram()
    {
        var colonia = Plano(0);
        colonia.IniciarCalendario();
        while (colonia.Calendario!.Dia < 9) colonia.PularParaProximoEntardecer();
        Assert.Equal((8, 15), (IdaEVolta(colonia).OndasVencidas, IdaEVolta(colonia).LimiteDeGelmos));
        Assert.Equal(8, Carregar(Alterar(Salvar(colonia), d => d with { OndasVencidas = null })).OndasVencidas);
        // A última onda ainda não terminou: um Oco foge com o Coração.
        Assert.Equal(7, Carregar(Alterar(Salvar(colonia), d => d with { OndasVencidas = 7 })).OndasVencidas);
        Assert.Throws<FormatException>(() => Carregar(Alterar(Salvar(colonia), d => d with { OndasVencidas = 10 })));
    }

    [Theory]
    [InlineData(5, 1, FaseDoDia.Dia, 10)]
    [InlineData(16, 1, FaseDoDia.Dia, 15)]
    [InlineData(30, 1, FaseDoDia.Dia, 15)]
    [InlineData(54.5, 1, FaseDoDia.Dia, 15)]
    [InlineData(56, 1, FaseDoDia.Noite, 12)]
    [InlineData(61, 2, FaseDoDia.Dia, 9)]
    [InlineData(76, 2, FaseDoDia.Dia, 9)]
    [InlineData(99.5, 2, FaseDoDia.Noite, 12.0 - 239.95 / 60)]
    [InlineData(101, 3, FaseDoDia.Dia, 8)]
    public void Calendario_da_versao_5_abre_no_dia_da_onda_seguinte(double minuto, int dia, FaseDoDia fase, double ateOAtaque)
    {
        var colonia = Plano(1);
        colonia.IniciarCalendario();
        Passar(colonia, 10);
        var aberta = Carregar(NaVersao5(colonia, minuto));
        Assert.Equal((dia, fase), (aberta.Calendario!.Dia, aberta.Calendario.Fase));
        if (fase == FaseDoDia.Dia) Assert.Equal(ateOAtaque * 60, aberta.Calendario.SegundosAteProximoAtaque, 3);
        else Assert.Equal(aberta.Calendario.Dia + 1, aberta.Calendario.ProximaNoiteDeAtaque);
        aberta.Tick();
        IdaEVolta(aberta);
    }

    [Fact]
    public void Ataque_em_andamento_na_versao_5_continua_com_os_mesmos_ocos()
    {
        var colonia = Plano(0);
        colonia.IniciarCalendario();
        // Noite 7 antiga, a terceira onda: 1 entrou, e o segundo chega 15 s depois do começo da noite.
        const long noite = (6 * 20 + 15) * 60 * 20;
        var borda = new EntradaSalva("Norte", Em(24, 0));
        var aberta = Carregar(NaVersao5(colonia, 6 * 20 + 15 + 5 / 60.0, new OndaSalva(7, 3, [borda, new EntradaSalva("Sul", Em(24, 47))], 1, noite + 300, false, null)));
        Assert.Equal((3, 3, 3, 1), (aberta.Calendario!.Dia, aberta.OndaAtual!.Noite, aberta.OndaAtual.Quantidade, aberta.OndaAtual.Entraram));
        Passar(aberta, 9.9);
        Assert.Empty(aberta.Ocos);
        Passar(aberta, 0.2);
        Assert.Equal(2, aberta.OndaAtual.Entraram);
        Assert.Single(aberta.Ocos);
        Passar(aberta, 16);
        Assert.Equal(3, aberta.OndaAtual.Entraram);
    }

    /// <summary>A bancada da versão 6 guardava até 8 cordas onde agora fica quem trabalha.</summary>
    private static byte[] NaVersao6(Colonia.Colonia colonia) => Alterar(Salvar(colonia), d => d with { Cabecalho = d.Cabecalho with { Versao = 6 } });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bancada_da_versao_6_solta_as_cordas_guardadas_e_continua(bool trabalhando)
    {
        var colonia = Plano(1, false);
        colonia.CriarPosto("base:bancada", Em(20, 20))!.Pronto = true;
        colonia = Carregar(Salvar(colonia));
        colonia.CriarItem("base:fibra", Em(18, 21), 60);
        if (trabalhando) Ate(colonia, () => colonia.Gelmos[0] is { Trabalho: > 2f, Tarefa.Tipo: TipoTarefa.Produzir });
        var aberta = Carregar(Alterar(NaVersao6(colonia), d => d with
        {
            ProximoId = d.ProximoId + 1,
            Itens = [.. d.Itens, new ItemSalvo("e" + d.ProximoId, "base:corda", 5, Em(21, 21), null, null, true)],
        }));
        var monte = Assert.Single(aberta.Itens, i => i.Tipo == "base:corda");
        Assert.Equal((5, false), (monte.Quantidade, aberta.ItemGuardadoEm(monte.Celula) == "base:corda"));
        Assert.NotEqual(Em(21, 21), monte.Celula);
        Assert.Equal(0f, aberta.Gelmos[0].Trabalho);
        Ate(aberta, () => aberta.Itens.Where(i => i.Tipo == "base:corda").Sum(i => i.Quantidade) == 9, 150);
        Assert.Equal(0, aberta.Itens.Where(i => i.Tipo == "base:fibra").Sum(i => i.Quantidade));
        IdaEVolta(aberta);
    }

    /// <summary>A fornalha da versão 7 tinha o minério e a lenha na frente e as barras ao lado, onde agora é o corpo.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fornalha_da_versao_7_solta_o_que_tinha_em_volta_e_continua(bool comGelmoNoLugar)
    {
        var colonia = Plano(2, false);
        colonia.CriarPosto("base:fornalha", Em(20, 20))!.Pronto = true;
        var aberta = Carregar(Alterar(Salvar(colonia), d => d with
        {
            Cabecalho = d.Cabecalho with { Versao = 7 },
            ProximoId = d.ProximoId + 3,
            Itens = [new ItemSalvo("e" + d.ProximoId, "base:minerio_cobre", 60, Em(20, 21), null, null, true),
                new ItemSalvo("e" + (d.ProximoId + 1), "base:lenha", 4, Em(21, 21), null, null, true), new ItemSalvo("e" + (d.ProximoId + 2), "base:barra_cobre", 3, Em(21, 20), null, null, true)],
            Gelmos = comGelmoNoLugar ? [d.Gelmos[0] with { Celula = Em(21, 20), Posicao = Em(21, 20).Centro }, d.Gelmos[1]] : d.Gelmos,
        }));
        Assert.Equal((60, 4, 3), (Quanto("base:minerio_cobre"), Quanto("base:lenha"), Quanto("base:barra_cobre")));
        Assert.All(aberta.Itens, i => Assert.Null(aberta.ItemGuardadoEm(i.Celula)));
        IdaEVolta(aberta);
        Passar(aberta, 150);
        Assert.Equal((20, 0, 7), (Quanto("base:minerio_cobre"), Quanto("base:lenha"), Quanto("base:barra_cobre")));
        Assert.All(aberta.Gelmos, g => Assert.False(g.Celula is { X: 20 or 21, Z: 20 or 21 }));

        int Quanto(string tipo) => aberta.Itens.Where(i => i.Tipo == tipo).Sum(i => i.Quantidade);
    }

    /// <summary>Na versão 9 a forja tinha dois lugares de material e pedia uma barra de ferro para ser montada.</summary>
    [Fact]
    public void Forja_e_fundicao_da_versao_9_continuam_depois_de_ganhar_lugares()
    {
        var colonia = Plano(2, false);
        colonia.CriarPosto("base:armeiro", Em(20, 20));
        colonia.CriarPosto("base:fundicao", Em(10, 20));
        var aberta = Carregar(Alterar(Salvar(colonia), d => d with
        {
            Cabecalho = d.Cabecalho with { Versao = 9 },
            ProximoId = d.ProximoId + 6,
            // A ordem antiga dos lugares das obras.
            Itens = ((string, int, Celula)[])[("base:lenha", 4, Em(22, 20)), ("base:bloco_pedra", 1, Em(20, 21)), ("base:barra_ferro", 1, Em(21, 21)),
                ("base:bloco_pedra", 4, Em(10, 20)), ("base:tabua", 16, Em(12, 20)), ("base:barra_cobre", 4, Em(10, 21))] is var antes
                ? [.. antes.Select((i, n) => new ItemSalvo("e" + (d.ProximoId + n), i.Item1, i.Item2, i.Item3, null, null, true))] : [],
        }));
        Assert.Equal(6, aberta.Itens.Count());
        aberta.CriarItem("base:barra_cobre", Em(16, 26), 1);
        aberta.CriarItem("base:barra_ferro", Em(17, 26), 4);
        Ate(aberta, () => aberta.Postos.All(p => p.Pronto));
        Assert.Equal(("base:barra_ferro", 1), (Assert.Single(aberta.Itens).Tipo, aberta.Itens.Sum(i => i.Quantidade)));
        IdaEVolta(aberta);
    }

    [Fact]
    public void Fundicao_cheia_e_estrado_de_barras_voltam_iguais()
    {
        var colonia = Plano(1, false);
        foreach (var (tipo, x) in ((string, int)[])[("base:fundicao", 20), ("base:estrado_barras", 10)]) colonia.CriarPosto(tipo, Em(x, 20))!.Pronto = true;
        colonia = Carregar(Salvar(colonia));
        colonia.CriarItem("base:barra_cobre", colonia.Postos[1].Saidas.First(c => colonia.ItemGuardadoEm(c) == "base:barra_cobre"), 32);
        colonia.CriarItem("base:minerio_cobre", Em(24, 22), 150);
        colonia.CriarItem("base:barra_cobre", Em(20, 20), 8);
        colonia.CriarItem("base:barra_cobre", Em(21, 22), 6);
        Assert.Equal([6, 8, 32, 150], colonia.Itens.Select(i => i.Quantidade).Order());
        IdaEVolta(colonia);
    }

    [Fact]
    public void Obra_de_bancada_da_versao_6_termina_com_a_madeira_ja_entregue()
    {
        var colonia = Plano(1, false);
        colonia.CriarPosto("base:bancada", Em(20, 20));
        // O primeiro lugar da obra era o da frente, à esquerda.
        colonia.CriarItem("base:lenha", Em(30, 30), 3);
        var aberta = Carregar(Alterar(NaVersao6(colonia), d => d with { Itens = d.Itens.Select(i => i with { Celula = Em(20, 21) }).ToArray() }));
        Ate(aberta, () => aberta.Postos[0].Pronto);
        Assert.Empty(aberta.Itens);
    }

    [Fact]
    public void Peca_na_maquina_continua_la_depois_de_salvar()
    {
        var colonia = Plano(1, false);
        colonia.CriarPosto("base:bancada", Em(20, 20))!.Pronto = true;
        colonia = Carregar(Salvar(colonia));
        colonia.CriarItem("base:fibra", Em(18, 21), 15);
        Ate(colonia, () => colonia.ItemEm(Em(20, 20)) is not null);
        var aberta = IdaEVolta(colonia);
        Assert.Equal("base:corda", aberta.ItemEm(Em(20, 20))!.Tipo);
        Ate(aberta, () => aberta.ItemEm(Em(20, 20)) is null);
        Assert.Single(aberta.Itens);
    }

    [Fact]
    public void Partida_salva_antes_dos_formatos_de_bloco_continua_abrindo()
    {
        var antigo = Alterar(Salvar(Plano()), d => d with { Pecas = null });
        var json = System.Text.Json.Nodes.JsonNode.Parse(Descomprimir(antigo))!.AsObject();
        Assert.True(json.Remove("pecas"));
        Assert.Empty(Carregar(Comprimir(Encoding.UTF8.GetBytes(json.ToJsonString()))).Mundo.Pecas);
    }

    [Theory]
    [InlineData("base:sumiu", "base:pedra_talhada", 20, 0)]
    [InlineData("base:duplo", "base:pedra", 20, 0)]
    [InlineData("base:duplo", "base:pedra_talhada", 25, 0)]
    [InlineData("base:duplo", "base:pedra_talhada", 20, 7)]
    public void Peca_que_nao_combina_com_o_mapa_e_recusada(string forma, string material, int x, int rot)
    {
        var colonia = Plano();
        colonia.ColocarPeca("base:duplo", "base:pedra_talhada", Em(20, 20));
        var ruim = Alterar(Salvar(colonia), d => d with { Pecas = [d.Pecas![0] with { Forma = forma, Material = material, Ancora = Em(x, 20), Rot = rot }] });
        Assert.Throws<FormatException>(() => Carregar(ruim));
    }
}
