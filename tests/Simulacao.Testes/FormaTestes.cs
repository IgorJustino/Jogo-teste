using Simulacao.Conteudo;
using Simulacao.Colonia;

namespace Simulacao.Testes;

public class FormaTestes
{
    private const Faces TodasAsFaces = Faces.Cima | Faces.Baixo | Faces.Norte | Faces.Sul | Faces.Leste | Faces.Oeste;

    private static CatalogoFormas Ler(string json)
    {
        var formas = new CatalogoFormas();
        formas.CarregarJson("base", json);
        return formas;
    }

    [Fact]
    public void O_mod_base_traz_as_formas_de_pedra()
    {
        var formas = Base.Tudo.Formas;
        Assert.Equal(["base:ameia", "base:ameia_canto", "base:ameia_dupla", "base:coluna", "base:duplo", "base:escada", "base:escada_canto",
            "base:escada_canto_dentro", "base:escada_caracol", "base:inteiro", "base:mao_francesa", "base:meio_arco", "base:parapeito",
            "base:parede_estrutura", "base:parede_madeira", "base:piso_madeira", "base:piso_pedra", "base:ponta_redonda",
            "base:quarto_redondo", "base:quina_redonda", "base:toras", "base:toras_em_pe"], formas.Todas.Values.Where(f => f.Viga is null).Select(f => f.Id).Order(StringComparer.Ordinal));
        // Cada viga é uma forma por comprimento.
        Assert.Equal([("base:viga", 10), ("base:viga_madeira", 10)], formas.Todas.Values.Where(f => f.Viga is not null).GroupBy(f => f.Viga!).Select(g => (g.Key, g.Count())).Order());

        var inteiro = formas["base:inteiro"];
        Assert.Equal([new Celula(0, 0, 0)], inteiro.Celulas);
        Assert.Equal((1, TodasAsFaces, true, false), (inteiro.Custo, inteiro.Cheias, inteiro.AndavelEmCima, inteiro.Rotaciona));
        Assert.Null(inteiro.Escada);

        var duplo = formas["base:duplo"];
        Assert.Equal([new Celula(0, 0, 0), new Celula(0, 0, 1)], duplo.Celulas);
        Assert.Equal((1, TodasAsFaces, true, true), (duplo.Custo, duplo.Cheias, duplo.AndavelEmCima, duplo.Rotaciona));

        var escada = formas["base:escada"];
        Assert.Equal((1, Faces.Baixo | Faces.Sul, false, true), (escada.Custo, escada.Cheias, escada.AndavelEmCima, escada.Rotaciona));
        Assert.Equal(new PerfilDeEscada(4, 0.25f), escada.Escada);
    }

    [Fact]
    public void Meio_arco_e_coluna_tem_faces_cheias_por_celula()
    {
        var arco = Base.Tudo.Formas["base:meio_arco"];
        Assert.Equal((1, true, true), (arco.Custo, arco.AndavelEmCima, arco.Rotaciona));
        Assert.Equal(Faces.Cima | Faces.Norte, arco.CheiasDe(0));
        Assert.Equal(Faces.Cima | Faces.Baixo | Faces.Sul | Faces.Leste | Faces.Oeste, arco.CheiasDe(1));
        Assert.Equal(Faces.Cima, arco.Cheias);
        Assert.Equal((0f, 0.75f), arco.Arco!.Curva[0]);
        Assert.Equal((0.8f, 0f), arco.Arco.Curva[^1]);

        var coluna = Base.Tudo.Formas["base:coluna"];
        Assert.Equal((1, Faces.Cima | Faces.Baixo, true), (coluna.Custo, coluna.Cheias, coluna.AndavelEmCima));
        Assert.Equal(new PerfilDeColuna(0.73f, 0.2f), coluna.Coluna);
        // A lista simples vale para todas as células.
        Assert.Equal(TodasAsFaces, Base.Tudo.Formas["base:duplo"].CheiasDe(1));
    }

    [Theory]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,1]], "custo": 2, "cheias": [["cima"]] }""", "1 listas, mas a forma tem 2 células")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,1]], "custo": 2, "cheias": [["cima"], "baixo"] }""", "mistura")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,1]], "custo": 2, "cheias": [["cima"], ["topo"]] }""", "face desconhecida: 'topo'")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [], "arco": { "curva": [[0,0.75],[0.8,0]] } }""", "[0, 0, 1]")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,1]], "custo": 2, "cheias": [], "arco": { "curva": [[0,0.75]] } }""", "dois pontos")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,1]], "custo": 2, "cheias": [], "arco": { "curva": [[0.1,0.75],[0.8,0]] } }""", "começa em z 0")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,1]], "custo": 2, "cheias": [], "arco": { "curva": [[0,0.75],[0.8,0.1]] } }""", "termina com vão 0")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,1]], "custo": 2, "cheias": [], "arco": { "curva": [[0,0.5],[0.4,0.6],[0.8,0]] } }""", "nunca aumenta")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,1]], "custo": 2, "cheias": [], "espelha": true, "arco": { "curva": [[0,0.75],[0.8,0]] } }""", "espelha")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,1]], "custo": 2, "cheias": [], "coluna": { "fuste": 0.7, "placa": 0.2 } }""", "empilhe")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [], "coluna": { "fuste": 1.2, "placa": 0.2 } }""", "fuste")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [], "coluna": { "fuste": 0.7, "placa": 0.5 } }""", "placa")]
    public void Faces_por_celula_arco_e_coluna_invalidos_dizem_o_problema(string json, string trecho) =>
        Assert.Contains(trecho, Assert.Throws<FormatException>(() => Ler($"[{json}]")).Message);

    [Theory]
    [InlineData("""{ "id": "base:x", "celulas": [[0,0,0]], "custo": 1, "cheias": [] }""", "nome")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "cheias": [] }""", "custo")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 0, "cheias": [] }""", "custo")]
    [InlineData("""{ "id": "base:x", "nome": "X", "custo": 1, "cheias": [] }""", "célula")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [], "custo": 1, "cheias": [] }""", "célula")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [null], "custo": 1, "cheias": [] }""", "três números")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0]], "custo": 1, "cheias": [] }""", "três números")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,0]], "custo": 1, "cheias": [] }""", "repetida")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,1]], "custo": 1, "cheias": [] }""", "âncora")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,2]], "custo": 1, "cheias": [] }""", "se tocar")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[1,0,1]], "custo": 1, "cheias": [] }""", "se tocar")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1 }""", "cheias")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": ["frente"] }""", "face desconhecida: 'frente'")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [null] }""", "face desconhecida")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": ["sul","sul"] }""", "face repetida")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [], "navegacao": "rampa" }""", "navegacao desconhecida")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [], "navegacao": "escada" }""", "andam juntos")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [], "perfil": { "degraus": 4, "espelho": 0.25 } }""", "andam juntos")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [], "navegacao": "escada", "perfil": { "degraus": 4, "espelho": 0.3 } }""", "degraus vezes espelho")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [], "navegacao": "escada", "perfil": { "degraus": 0, "espelho": 0.25 } }""", "degraus vezes espelho")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0],[0,0,1]], "custo": 1, "cheias": [], "navegacao": "escada", "perfil": { "degraus": 4, "espelho": 0.25 } }""", "uma célula só")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [], "andavelEmCima": true, "navegacao": "escada", "perfil": { "degraus": 4, "espelho": 0.25 } }""", "andavelEmCima")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [], "rotacoina": true }""", "rotacoina")]
    [InlineData("""{ "id": "base:x", "nome": "X", "celulas": "tudo", "custo": 1, "cheias": [] }""", "celulas")]
    public void Forma_errada_e_recusada_com_o_id_e_o_motivo(string forma, string motivo)
    {
        var erro = Assert.Throws<FormatException>(() => Ler($"[{forma}]"));
        Assert.Contains("'base:x'", erro.Message);
        Assert.Contains(motivo, erro.Message);
    }

    [Theory]
    [InlineData("""[{ "nome": "X" }]""")]
    [InlineData("""[{ "id": "outro:x", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [] }]""")]
    [InlineData("""[{ "id": "base:", "nome": "X", "celulas": [[0,0,0]], "custo": 1, "cheias": [] }]""")]
    [InlineData("""[null]""")]
    [InlineData("""{ "id": "base:x" }""")]
    public void Id_ou_lista_invalidos_sao_recusados(string json) => Assert.Throws<FormatException>(() => Ler(json));

    [Fact]
    public void Se_uma_forma_e_recusada_nenhuma_do_arquivo_entra()
    {
        const string boa = """{ "id": "base:boa", "nome": "Boa", "celulas": [[0,0,0]], "custo": 1, "cheias": [] }""";
        var formas = new CatalogoFormas();
        var erro = Assert.Throws<FormatException>(() => formas.CarregarJson("base", $"[{boa},{boa}]"));
        Assert.Contains("repetida: 'base:boa'", erro.Message);
        Assert.Empty(formas.Todas);

        formas.CarregarJson("base", $"[{boa}]");
        Assert.Throws<FormatException>(() => formas.CarregarJson("base", $"[{boa}]"));
        Assert.Single(formas.Todas);
    }

    [Fact]
    public void Pedir_forma_que_nao_existe_diz_qual_foi() =>
        Assert.Contains("base:nada", Assert.Throws<KeyNotFoundException>(() => Base.Tudo.Formas["base:nada"]).Message);
}
