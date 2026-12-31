using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Jogo;

/// <summary>
/// As árvores do mapa, em três níveis de detalhe, e o toco. O arquivo arvores.glb é gerado por ferramentas/arvores.py: tronco
/// redondo da grossura de uma tora, com a casca pixelada, e a copa folhuda, de ramos recortados pela imagem.
/// </summary>
public static class ModelosArvores
{
    private static readonly Dictionary<string, Mesh> Malhas = ModelosArmazem.Abrir("arvores").Malhas;
    private static readonly HashSet<Mesh> Cheias = [.. Malhas.Where(m => m.Key == "Toco" || m.Key.EndsWith('2')).Select(m => m.Value)];
    private static readonly StandardMaterial3D Vazado = Pintar(true), Cheio = Pintar(false);

    /// <summary>Altura do meio da copa e a cor das folhas que voam na queda.</summary>
    public static (float Copa, Color Folhas) Medidas(string tipo) => tipo == "base:pinheiro" ? (3.2f, new Color("42785a")) : (3.6f, new Color("79ab46"));

    // "base:macieira_carregada" é MacieiraCarregada: em cada fase a árvore tem um modelo. De longe, os dois são iguais.
    private static string Nome(string tipo) => tipo switch
    {
        "base:toco" => "Toco",
        "base:carvalho" => "Media",
        _ when tipo.EndsWith("_carregada") => Maiuscula(tipo[5..^10]) + "Carregada",
        _ => tipo.Length > 5 ? Maiuscula(tipo[5..]) : tipo,
    };

    private static string Maiuscula(string texto) => char.ToUpperInvariant(texto[0]) + texto[1..];

    /// <summary>É árvore em pé, com copa: o toco não conta.</summary>
    public static bool EmPe(string tipo) => tipo != "base:toco" && DoArquivo(tipo);

    public static bool DoArquivo(string tipo) => tipo == "base:toco" || Malhas.ContainsKey(Nome(tipo) + "0");

    public static Mesh Malha(string tipo, int detalhe)
    {
        var nome = Nome(tipo);
        if (nome == "Toco") return Malhas[nome];
        return Malhas.TryGetValue(nome + detalhe, out var malha) ? malha : Malhas[nome + "Carregada" + detalhe];
    }

    /// <summary>De longe a copa é cheia: recortar folha por folha custaria caro para uns poucos pixels.</summary>
    public static StandardMaterial3D Material(Mesh malha) => Cheias.Contains(malha) ? Cheio : Vazado;

    private static StandardMaterial3D Pintar(bool vazado) => new()
    {
        VertexColorUseAsAlbedo = true,
        AlbedoTexture = ((BaseMaterial3D)Malhas["Toco"].SurfaceGetMaterial(0)).AlbedoTexture,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
        Transparency = vazado ? BaseMaterial3D.TransparencyEnum.AlphaScissor : BaseMaterial3D.TransparencyEnum.Disabled,
        AlphaScissorThreshold = 0.4f,
        // O ramo é uma placa só: dá para vê-lo pelos dois lados.
        CullMode = vazado ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back,
        Roughness = 1f,
        MetallicSpecular = 0.1f,
    };
}
