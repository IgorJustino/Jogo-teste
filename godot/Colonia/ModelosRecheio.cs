using System.Collections.Generic;
using Godot;
using Simulacao.Conteudo;

namespace Jogo;

/// <summary>
/// O molde do que aparece solto no caixote, no cesto e no chão. O arquivo recheios.glb, gerado por ferramentas/recheios.py,
/// tem uma malha por peça e vasilha, sem cor; as cores vêm do item. Material novo só precisa de "recheio" no itens.json.
/// </summary>
public static class ModelosRecheio
{
    // Os mesmos números de codigo(), em recheios.py.
    private const int Tons = 5;
    private const float Luz = 0.4f;

    private static readonly Dictionary<string, Mesh> Moldes = ModelosArmazem.Abrir("recheios").Malhas;
    private static readonly Dictionary<(string Item, string Vasilha), ArrayMesh> Prontos = [];
    private static readonly StandardMaterial3D Fosco = new() { VertexColorUseAsAlbedo = true, Roughness = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    /// <summary>A camada de cima do caixote, no tamanho de um lugar de 2x2, com a origem na altura do material.</summary>
    public static ArrayMesh Caixote(TipoItem tipo) => Pintar(tipo, "Caixote" + Peca(tipo));

    /// <summary>A camada de cima do cesto, no espaço do Gelmo em repouso.</summary>
    public static ArrayMesh Cesto(TipoItem tipo) => Pintar(tipo, "Cesto" + Peca(tipo));

    /// <summary>O monte solto no chão, em quatro tamanhos, ou nulo se a peça não tem monte.</summary>
    public static ArrayMesh? Monte(TipoItem tipo, int quantidade)
    {
        if (tipo.Recheio is null || !Moldes.ContainsKey($"Monte{tipo.Recheio.Peca}1")) return null;
        var parte = 100 * quantidade / tipo.Pilha;
        return Pintar(tipo, $"Monte{tipo.Recheio.Peca}{(parte <= 10 ? 1 : parte <= 25 ? 2 : parte <= 50 ? 3 : 4)}");
    }

    // Peça que nenhum molde conhece, de um mod, aparece como pedra em vez de quebrar o jogo.
    private static string Peca(TipoItem tipo) => Moldes.ContainsKey("Cesto" + tipo.Recheio!.Peca) ? tipo.Recheio.Peca : "Pedra";

    private static ArrayMesh Pintar(TipoItem tipo, string molde)
    {
        if (Prontos.TryGetValue((tipo.Id, molde), out var pronto)) return pronto;
        var recheio = tipo.Recheio!;
        var partes = Moldes[molde].SurfaceGetArrays(0);
        var cores = partes[(int)Mesh.ArrayType.Color].AsColorArray();
        for (var i = 0; i < cores.Length; i++)
        {
            // B guarda o quanto a luz clareia; sem isso, sobram a luz em G e o número da cor em R.
            var claro = cores[i].B;
            var luz = (cores[i].G - claro) / (1f - claro);
            var tom = Mathf.Clamp((int)((cores[i].R - claro) / (1f - claro) / Mathf.Max(luz, 0.001f) * Tons), 0, Tons - 1);
            var cor = new Color(recheio.Cores[tom % recheio.Cores.Length]).SrgbToLinear() * (luz / Luz);
            cores[i] = cor.Lerp(Colors.White, claro) with { A = 1f };
        }
        partes[(int)Mesh.ArrayType.Color] = cores;
        pronto = new ArrayMesh();
        pronto.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, partes);
        pronto.SurfaceSetMaterial(0, recheio.Brilho ? Aceso(new Color(recheio.Cores[0])) : Fosco);
        return Prontos[(tipo.Id, molde)] = pronto;
    }

    private static StandardMaterial3D Aceso(Color cor) => new() { VertexColorUseAsAlbedo = true, EmissionEnabled = true, Emission = cor, EmissionEnergyMultiplier = 0.55f, Roughness = 0.2f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
}
