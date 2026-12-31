namespace Simulacao.Conteudo;

/// <summary>
/// Um contaminado. Vida e Golpe são fixos: as ondas mudam a quantidade, não a força. Velocidade em blocos por segundo;
/// com o Coração nas costas vale a outra. Altura, em blocos, diz onde as flechas acertam. Feminino é para o texto da tela.
/// Intervalo são os segundos entre dois golpes; Obra, quanto cada um tira de muros, portas e postos. Corpo é a que distância, em blocos,
/// ele luta: o mais largo que um bloco também prefere caminhos com folga dos lados.
/// </summary>
public sealed record TipoInimigo(string Id, string Nome, string Plural, float Vida, float Golpe, float Velocidade = 2f, float VelocidadeComCoracao = 1.3f, float Altura = 2f, bool Feminino = false,
    float Intervalo = 1.2f, float Obra = 12f, int Corpo = 1, Arremesso? Arremesso = null, Pedrada? Pedrada = null, Poros? Poros = null)
{
    /// <summary>O inimigo comum: enche as ondas, e é o que vale quando não há catálogo.</summary>
    public static readonly TipoInimigo Vulto = new("base:vulto", "Vulto", "Vultos", Colonia.Oco.VidaComum, Colonia.Oco.GolpeComum);
}

/// <summary>O golpe que joga o Gelmo longe: a que altura e a quantos blocos, e a cada quantos golpes acontece.</summary>
public sealed record Arremesso(float Altura, int Distancia, int ACada = 2);

/// <summary>
/// Atira pedras em quem vê até Alcance blocos, uma a cada Intervalo segundos. Duracao é o movimento inteiro, e Solta, em que
/// segundo dele a pedra sai da mão: os dois seguem a animação "atirar" do modelo.
/// Com Cria, o que voa é um inimigo daquele tipo, enrolado, que se abre onde cai: no máximo Vivas ao mesmo tempo por mãe.
/// Quem cria não fica parado esperando a próxima, e também atira em portas e muros. Obra é quanto isso tira deles.
/// </summary>
public sealed record Pedrada(float Dano, float Alcance, float Intervalo, float Duracao = 2.4f, float Solta = 1.1f, string? Cria = null, int Vivas = 0, float Obra = 0f);

/// <summary>Os esporos em volta dele: até Raio blocos, o Gelmo perde estas partes, de 0 a 1, da velocidade e da força.</summary>
public sealed record Poros(float Raio, float Lentidao, float Fraqueza);
