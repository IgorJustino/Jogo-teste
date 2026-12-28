using Simulacao.Conteudo;
using Simulacao.Terreno;

namespace Simulacao.Colonia;

/// <summary>Monta a colônia do começo da partida: 5 Musgos e alguns itens na área inicial.</summary>
public static class InicioDeJogo
{
    private static readonly string[] Nomes = ["Brejo", "Avenca", "Liquen", "Turfa", "Samambaia"];

    public static Colonia Criar(Mapa mapa, CatalogoBlocos blocos, CatalogoItens itens)
    {
        var mundo = mapa.Mundo;
        var colonia = new Colonia(new Navegacao(mundo, mapa.NivelAgua, mapa.Plantas), blocos, itens, mapa.Plantas);
        int centroX = mundo.Largura / 2, centroZ = mundo.Profundidade / 2;
        Celula NoChao(int x, int z) => new(x, mundo.AlturaDoChao(x, z), z);

        for (var i = 0; i < Nomes.Length; i++)
            colonia.CriarMusgo(Nomes[i], NoChao(centroX - 4 + i * 2, centroZ + i % 2));
        for (var i = 0; i < 6; i++)
        {
            colonia.CriarItem(Colonia.Cascalho, NoChao(centroX - 9 + i % 3 * 2, centroZ - 7 + i / 3 * 2), 4);
            colonia.CriarItem("base:lenha", NoChao(centroX + 5 + i % 3 * 2, centroZ - 7 + i / 3 * 2));
        }
        return colonia;
    }
}
