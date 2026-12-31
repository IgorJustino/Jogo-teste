using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>Monta a colônia do começo da partida: a árvore-mãe, 3 Gelmos e alguns itens na área inicial.</summary>
public static class InicioDeJogo
{
    private static readonly string[] Nomes = ["Brejo", "Avenca", "Liquen"];

    public static Colonia Criar(Mapa mapa, Catalogos catalogos)
    {
        var mundo = mapa.Mundo;
        var colonia = new Colonia(new Navegacao(mundo, mapa.NivelAgua, mapa.Plantas), catalogos, mapa.Plantas);
        int centroX = mundo.Largura / 2, centroZ = mundo.Profundidade / 2;
        Celula NoChao(int x, int z) => new(x, mundo.AlturaDoChao(x, z), z);

        for (var i = 0; i < Nomes.Length; i++)
            // Saciedades diferentes, para não pararem todos para comer ao mesmo tempo.
            colonia.CriarGelmo(Nomes[i], NoChao(centroX - 2 + i * 2, centroZ + i % 2)).Saciedade = 100f - i * 8f;
        for (var i = 0; i < 6; i++)
        {
            colonia.CriarItem(Colonia.Cascalho, NoChao(centroX - 9 + i % 3 * 2, centroZ - 7 + i / 3 * 2), 25);
            colonia.CriarItem("base:lenha", NoChao(centroX + 5 + i % 3 * 2, centroZ - 7 + i / 3 * 2));
        }
        for (var i = 0; i < 2; i++) colonia.CriarItem("base:batata_geodo", NoChao(centroX - 1 + i * 2, centroZ - 7), 4);
        // Uma semente já solta, para o primeiro nascimento não esperar.
        if (colonia.CriarPostoPerto("base:coracao", NoChao(centroX - 1, centroZ + 4)) is { } coracao)
            colonia.CriarItem("base:lasca_coracao", coracao.Saidas[0]);
        colonia.EspalharColmeias();
        colonia.IniciarCalendario();
        return colonia;
    }
}
