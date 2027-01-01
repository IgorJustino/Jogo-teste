using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// Flores, horta, cogumelos, plantas de cristal, colmeias, mel, lanternas e vasos. O arquivo jardim.glb é gerado por ferramentas/jardim.py.
/// O capim e os arbustos vêm de mato.glb, de ferramentas/mato.py, e usam os mesmos materiais.
/// A planta "base:rosa" procura rosa0 (perto) e rosa1 (longe); a parte que acende, se houver, tem o nome terminado em Luz.
/// </summary>
public static class ModelosJardim
{
    /// <summary>O chão com folhas embaixo do que nasce no mato. Como a terra arada, só aparece junto com uma planta.</summary>
    public const string Relva = "relva";
    /// <summary>Altura da terra dos vasos.</summary>
    private const float TerraDoVaso = 0.328f, TerraDoGrande = 0.359f;
    private const float AltoDaLanterna = 22f / 32f, ElosDaCorrente = 6.8f / 32f;

    private static readonly StandardMaterial3D DaRelva = Pintar("Relva", "Relva", BaseMaterial3D.TextureFilterEnum.NearestWithMipmaps);
    private static readonly StandardMaterial3D Folhagem = Pintar("margarida0", "Horta", BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps);
    private static readonly StandardMaterial3D Casca = Pintar("colmeia", "Arvore", BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps);
    private static readonly ShaderMaterial Aceso = new() { Shader = GD.Load<Shader>("res://Shaders/brilho.gdshader") };
    private static readonly ShaderMaterial DuasFaces = new() { Shader = GD.Load<Shader>("res://Shaders/folha.gdshader") };
    private static readonly Dictionary<string, Mesh> Malhas = Vestir();
    private static readonly Dictionary<string, Mesh> Plantas = [];
    private static readonly Dictionary<(string Item, int Quantos), ArrayMesh> Montes = [];

    private static Dictionary<string, Mesh>? _abertas;
    private static Dictionary<string, Mesh> Abertas => _abertas ??= new(ModelosArmazem.Abrir("jardim").Malhas.Concat(ModelosArmazem.Abrir("mato").Malhas));

    /// <summary>Um material nosso com a imagem do que veio no arquivo.</summary>
    private static StandardMaterial3D Pintar(string malha, string material, BaseMaterial3D.TextureFilterEnum filtro)
    {
        Texture2D? imagem = null;
        for (var i = 0; i < Abertas[malha].GetSurfaceCount(); i++)
            if (Abertas[malha].SurfaceGetMaterial(i) is BaseMaterial3D m && m.ResourceName == material) imagem = m.AlbedoTexture;
        return new StandardMaterial3D
        {
            // A relva embaixo das flores acompanha o tom do gramado.
            AlbedoColor = malha == "Relva" ? new Color(0.84f, 0.84f, 0.84f) : Colors.White,
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            AlbedoTexture = imagem,
            TextureFilter = filtro,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.4f,
            // Pétalas e folhas são placas: aparecem dos dois lados.
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Roughness = 1f,
            MetallicSpecular = 0.1f,
        };
    }

    private static Dictionary<string, Mesh> Vestir()
    {
        foreach (var malha in Abertas.Values)
            for (var i = 0; i < malha.GetSurfaceCount(); i++)
                malha.SurfaceSetMaterial(i, malha.SurfaceGetMaterial(i).ResourceName switch { "Relva" => DaRelva, "Luz" => Aceso, "Folha" => DuasFaces, "Arvore" => Casca, _ => Folhagem });
        return Abertas;
    }

    // "base:pe_trigo_plantada" e "base:pe_trigo" têm o mesmo desenho.
    private static string Nome(string id)
    {
        id = id[(id.IndexOf(':') + 1)..];
        return id.EndsWith("_plantada") || id.EndsWith("_plantado") ? id[..^9] : id;
    }

    public static bool TemPlanta(string tipo) => tipo == Relva || Malhas.ContainsKey(Nome(tipo) + "0");

    public static Mesh Planta(string tipo, int detalhe)
    {
        if (tipo == Relva) return Malhas["Relva"];
        var nome = Nome(tipo);
        while (detalhe > 0 && !Malhas.ContainsKey(nome + detalhe)) detalhe--;
        var este = nome + detalhe;
        if (!Malhas.TryGetValue(nome + "Luz", out var luz)) return Malhas[este];
        return Plantas.TryGetValue(este, out var pronta) ? pronta : Plantas[este] = ModelosArmazem.Juntar([(Malhas[este], Transform3D.Identity), (luz, Transform3D.Identity)]);
    }

    /// <summary>O arbusto e o cogumelo vermelho têm três desenhos. O lugar da planta escolhe, sempre do mesmo jeito.</summary>
    public static string Desenho(string tipo, float x, float z)
    {
        var arbusto = tipo is "base:arbusto" or "base:arbusto_plantado";
        if (!arbusto && tipo is not ("base:cogumelo_vermelho" or "base:cogumelo_vermelho_plantado")) return tipo;
        var qual = (((uint)(int)x * 73856093 ^ (uint)(int)z * 19349663) >> 5) % 3;
        return arbusto ? qual switch { 0 => "base:arbusto_a", 1 => "base:arbusto_b", _ => "base:arbusto_c" }
            : qual switch { 0 => "base:cogumelo_vermelho_magro", 1 => "base:cogumelo_vermelho_trio", _ => "base:cogumelo_vermelho" };
    }

    public static bool Capim(string tipo) => tipo.StartsWith("base:tufo");
    public static bool Arbusto(string tipo) => tipo.StartsWith("base:arbusto");

    /// <summary>O chão que acompanha a planta: terra arada, relva ou nenhum.</summary>
    public static string? Chao(string tipo) =>
        tipo.EndsWith("_plantada") ? ModelosPlantas.Canteiro : TemPlanta(tipo) && tipo != Relva && !tipo.Contains("cogumelo") && !Capim(tipo) && !Arbusto(tipo) ? Relva : null;

    private const float BocaDoCaixote = 0.8f; // o vão do caixote, de ferramentas/caixote_feira.py
    private static readonly Dictionary<(string Item, int Quantidade), ArrayMesh> Feiras = [];
    private static Mesh? _caixoteDeFeira;

    /// <summary>
    /// A comida guardada num armazém de 2x2: quatro caixotes, que enchem um depois do outro, cada um com uma pilha do item.
    /// Nulo se o item não se colhe ou não tem modelo.
    /// </summary>
    public static ArrayMesh? Caixotes(TipoItem tipo, int quantidade)
    {
        if (tipo.Forma != "colhido" || !Malhas.TryGetValue(Nome(tipo.Id), out var fruta)) return null;
        if (Feiras.TryGetValue((tipo.Id, quantidade), out var pronto)) return pronto;
        _caixoteDeFeira ??= ModelosArmazem.Abrir("caixote_feira").Malhas["CaixoteFeira"];

        var nome = Nome(tipo.Id);
        var raiz = nome is "cenoura" or "beterraba";
        var passo = nome switch { "tomate" => 0.25f, "repolho" => 0.24f, "cenoura" => 0.2f, "beterraba" => 0.19f, _ => 0.17f };
        var escala = raiz ? 0.8f : nome == "repolho" ? 0.72f : 1f;
        // O que fica por baixo não se vê: é um miolo liso da cor do item, que sobe junto com as peças.
        var miolo = new BoxMesh { Size = Vector3.One, Material = new StandardMaterial3D { AlbedoColor = new Color(tipo.Cor).Darkened(0.45f), Roughness = 1f } };
        var partes = new List<(Mesh, Transform3D)>();
        for (var caixa = 0; caixa < 4; caixa++)
        {
            var meio = new Vector3(caixa % 2 - 0.5f, 0f, caixa / 2 - 0.5f) * 0.94f;
            partes.Add((_caixoteDeFeira, new Transform3D(Basis.Identity, meio)));
            var cheio = Math.Clamp((float)(quantidade - caixa * tipo.Pilha) / tipo.Pilha, 0f, 1f);
            if (cheio <= 0f) continue;

            // Até a metade, a camada de cima se completa; depois ela sobe e ganha o cocuruto.
            // Mesmo com pouca coisa, o fundo fica alto o bastante para se ver por cima das ripas.
            var altura = 0.18f + 0.1f * Math.Max(0f, cheio - 0.5f) * 2f;
            partes.Add((miolo, new Transform3D(Basis.FromScale(new Vector3(BocaDoCaixote, altura - 0.05f, BocaDoCaixote)), meio + Vector3.Up * (0.05f + (altura - 0.05f) / 2f))));
            var lado = Math.Max(2, (int)(BocaDoCaixote / passo));
            var quantas = cheio <= 0.5f
                ? Mathf.CeilToInt(lado * lado * cheio * 2f)
                : lado * lado + Mathf.CeilToInt((lado - 1) * (lado - 1) * (cheio - 0.5f) * 2f);
            var sorte = new Random(caixa * 31 + 5);
            for (var i = 0; i < quantas; i++)
            {
                var emCima = i >= lado * lado;
                var (n, k) = emCima ? (lado - 1, i - lado * lado) : (lado, i);
                // Salta de um canto para outro: poucas peças já se espalham pelo fundo.
                k = k * (n % 2 == 0 ? 2 * n - 3 : n + 2) % (n * n);
                var vao = BocaDoCaixote - passo * (emCima ? 1.2f : 0.35f);
                var lugar = meio + new Vector3(((k % n + 0.5f) / n - 0.5f) * vao, altura + (emCima ? passo * 0.42f : 0f), ((k / n + 0.5f) / n - 0.5f) * vao);
                lugar += new Vector3(sorte.NextSingle() - 0.5f, 0f, sorte.NextSingle() - 0.5f) * 0.04f;
                var giro = raiz
                    ? new Basis(Vector3.Up, -Mathf.Pi / 2f + sorte.NextSingle() - 0.5f) * new Basis(Vector3.Right, 1.15f + sorte.NextSingle() * 0.2f)
                    : new Basis(Vector3.Up, sorte.NextSingle() * Mathf.Tau) * new Basis(Vector3.Right, (sorte.NextSingle() - 0.5f) * 0.7f);
                if (raiz) lugar.Y += 0.07f;
                partes.Add((fruta, new Transform3D(giro.Scaled(Vector3.One * escala), lugar)));
            }
        }
        return Feiras[(tipo.Id, quantidade)] = ModelosArmazem.Juntar(partes);
    }

    /// <summary>Até cinco peças do que foi colhido, do mel ou dos cristais, juntas no chão. Nulo se o item não é daqui.</summary>
    public static ArrayMesh? Monte(TipoItem tipo, int quantidade)
    {
        if (tipo.Forma is not ("colhido" or "pote" or "lasca_cristal" or "colmeia") || !Malhas.TryGetValue(Nome(tipo.Id), out var malha)) return null;
        var quantos = tipo.Forma == "colmeia" ? 1 : Math.Clamp(quantidade, 1, 5);
        if (Montes.TryGetValue((tipo.Id, quantos), out var pronto)) return pronto;
        var partes = new List<(Mesh, Transform3D)>();
        var longe = tipo.Forma == "pote" ? 0.27f : tipo.Forma == "lasca_cristal" ? 0.16f : 0.21f;
        for (var i = 0; i < quantos; i++)
        {
            var angulo = i * Mathf.Tau / quantos + 0.4f;
            var lugar = quantos == 1 ? Vector3.Zero : new Vector3(Mathf.Cos(angulo), 0f, Mathf.Sin(angulo)) * longe;
            partes.Add((malha, new Transform3D(new Basis(Vector3.Up, i * 1.9f), lugar)));
        }
        return Montes[(tipo.Id, quantos)] = ModelosArmazem.Juntar(partes);
    }

    /// <summary>A colmeia amarrada nas costas, no espaço do Gelmo em repouso.</summary>
    public static (Mesh Malha, Transform3D Lugar) NasCostas(TipoItem tipo) =>
        (Malhas[tipo.Id == "base:colmeia" ? "colmeia" : "colmeia_amarrada"], new Transform3D(new Basis(Vector3.Up, 0.1f).Scaled(Vector3.One * 0.8f), new Vector3(0f, 0.47f, 0.74f)));

    public static Mesh MelDaFlecha => Malhas["MelDaFlecha"];
    public static Mesh Abelha => Malhas["Abelha"];

    /// <summary>A colmeia no meio do bloco dela. Pendurada, a árvore fica para -X.</summary>
    public static Mesh Colmeia(TipoPosto tipo, bool pendurada) => Malhas[pendurada ? "colmeia_pendurada" : tipo.Colmeia!.Natural ? "colmeia_natural" : "colmeia"];

    /// <summary>A lanterna em pé ou presa no teto, que fica tantos blocos acima do chão, e onde a chama fica.</summary>
    public static (ArrayMesh Malha, Vector3 Chama) Lanterna(TipoPosto tipo, float? teto)
    {
        var nome = Nome(tipo.Id);
        if (!Malhas.ContainsKey(nome)) nome = "lanterna_ferro";
        var pe = teto is { } alto ? alto - AltoDaLanterna - ElosDaCorrente : 0f;
        var partes = new List<(Mesh, Transform3D)> { (Malhas[nome], new Transform3D(Basis.Identity, Vector3.Up * pe)), (Malhas[nome + "Luz"], new Transform3D(Basis.Identity, Vector3.Up * pe)) };
        if (teto is not null) partes.Add((Malhas[nome.Replace("lanterna", "corrente")], new Transform3D(Basis.Identity, Vector3.Up * (pe + AltoDaLanterna - 1.5f / 32f))));
        return (ModelosArmazem.Juntar(partes), Vector3.Up * (pe + 7f / 32f));
    }

    /// <summary>O vaso, com a planta que estiver nele.</summary>
    public static ArrayMesh Vaso(TipoPosto tipo, string? planta)
    {
        var grande = tipo.Enfeite!.Vaso == "arvore";
        var partes = new List<(Mesh, Transform3D)> { (Malhas[grande ? "vaso_grande" : tipo.Enfeite.Vaso == "cogumelo" ? "vaso_medio" : "vaso_pequeno"], Transform3D.Identity) };
        if (planta is not null && Malhas.TryGetValue("vaso_" + Nome(planta), out var muda)) partes.Add((muda, new Transform3D(Basis.Identity, Vector3.Up * (grande ? TerraDoGrande : TerraDoVaso))));
        return ModelosArmazem.Juntar(partes);
    }
}
