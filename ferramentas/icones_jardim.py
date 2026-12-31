"""Ícones do jardim: os modelos de jardim.glb e arvores.glb refeitos em cubinhos, na mesma luz dos outros ícones.

blender --background --factory-startup --python ferramentas/icones_jardim.py -- mods/base/interface/icones [parte/total | nome,nome]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np

import icones as i

MODELOS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../godot/modelos/")
COLHIDOS = "cenoura beterraba repolho tomate trigo item_cogumelo_vermelho item_cogumelo_bege item_cogumelo_azul maca manga laranja pessego limao goiaba favo pote pote_mel".split()
CORES = "ciano verde amarela vermelha branca preta cinza".split()
# nome do ícone: (modelos, cubinhos no lado maior, quanto brilha a parte que acende)
LISTA = {n: ((n,), 22, 0) for n in COLHIDOS}
LISTA |= {"lasca_" + c: (("lasca_" + c,), 20, .25) for c in CORES}
LISTA |= {"planta_" + f: (("vaso_" + f,), 26, 0) for f in "margarida papoula lavanda girassol tulipa hortensia lirio rosa sininho orquidea".split()}
LISTA |= {"planta_cristaleira_" + c: ((f"cristaleira_{c}_madura0", f"cristaleira_{c}_maduraLuz"), 28, .3) for c in CORES}
LISTA |= {"planta_" + e: ((e.capitalize() + "Carregada0",), 34, 0) for e in "macieira mangueira laranjeira pessegueiro limoeiro goiabeira".split()}
LISTA |= {"planta_carvalho": (("Media0",), 34, 0), "planta_pinheiro": (("Pinheiro0",), 36, 0)}
LISTA |= {"posto_colmeia": (("colmeia",), 26, 0), "colmeia": (("colmeia",), 26, 0), "posto_colmeia_natural": (("colmeia_natural",), 26, 0), "colmeia_natural": (("colmeia_natural",), 26, 0)}
LISTA |= {"posto_lanterna_" + t: ((f"lanterna_{t}", f"lanterna_{t}Luz"), 24, .5) for t in ("ferro", "cobre")}
LISTA |= {"posto_vaso_" + t: ((f"vaso_{t}", p), 26, 0) for t, p in (("pequeno", "vaso_tulipa"), ("medio", "vaso_cogumelo_vermelho"), ("grande", "vaso_macieira"))}
LISTA |= {"posto_sentinela": (("Corpo", "Folhas", "Cristal", *(f"Lasca{k}" for k in range(4))), 36, .3)}
LISTA |= {"planta_tufo_plantado": (("tufo0",), 26, 0), "planta_arbusto_plantado": (("arbusto_a0",), 24, 0)}
LISTA |= {n: ((f"reto_{t}0",), 32, 0) for t in ("ferro", "cobre") for n in ("trilho_" + t, "posto_trilho_" + t)}
LISTA |= {"posto_estacao_carga": (("caixa0", "carga_ferro0"), 30, 0), "posto_estacao_descarga": (("esteira0", "poste0"), 32, 0)}
TERRA = {"vaso_tulipa": .328, "vaso_cogumelo_vermelho": .328, "vaso_macieira": .359}


def imagem_de(material):
    # mato.glb vem sem imagens: a casca e as folhas são as de jardim.glb, e o capim só tem a cor dos vértices.
    if material.name.startswith("Folha"):
        return np.ones((1, 1, 4), "f")
    material = bpy.data.materials.get(material.name.split(".")[0], material)
    no = next((n for n in material.node_tree.nodes if n.type == "TEX_IMAGE"), None)
    if no is None:
        return np.ones((1, 1, 4), "f")
    largura, altura = no.image.size
    return np.array(no.image.pixels[:], "f").reshape(altura, largura, 4)


def pontos(o, passo, sorte):
    """Pontos espalhados pela malha, com a cor da imagem vezes a do vértice, como no jogo."""
    m = o.data
    m.calc_loop_triangles()
    cor = m.color_attributes[0]
    uv = m.uv_layers[0] if m.uv_layers else m.uv_layers.new()
    cores = np.empty(len(cor.data) * 4, "f"); cor.data.foreach_get("color", cores); cores = cores.reshape(-1, 4)[:, :3]
    uvs = np.empty(len(uv.data) * 2, "f"); uv.data.foreach_get("uv", uvs); uvs = uvs.reshape(-1, 2)
    cos = np.empty(len(m.vertices) * 3, "f"); m.vertices.foreach_get("co", cos); cos = cos.reshape(-1, 3)
    imagens = [imagem_de(x) for x in m.materials]
    saida, tintas = [], []
    for t in m.loop_triangles:
        p = cos[list(t.vertices)]
        area = np.linalg.norm(np.cross(p[1] - p[0], p[2] - p[0])) / 2
        n = max(1, int(area / passo ** 2 * 5))
        a, b = sorte.random(n), sorte.random(n)
        fora = a + b > 1
        a[fora], b[fora] = 1 - a[fora], 1 - b[fora]
        peso = np.stack((1 - a - b, a, b), 1)
        l = list(t.loops)
        w = peso @ uvs[l]
        im = imagens[t.material_index]
        tinta = im[(w[:, 1] % 1 * im.shape[0]).astype(int) % im.shape[0], (w[:, 0] % 1 * im.shape[1]).astype(int) % im.shape[1]]
        c = peso @ (cores[l] if cor.domain == "CORNER" else cores[list(t.vertices)])
        vale = tinta[:, 3] > .4
        if m.materials[t.material_index].name in ("Enfeites", "Folhas") or m.materials[t.material_index].name.startswith("Arvore") and np.ptp(c, axis=1).max() > .01:
            c = np.clip(c, 0, None) ** (1 / 2.2)  # nas árvores e na sentinela, estas cores foram gravadas como luz
        saida.append((peso @ p)[vale])
        tintas.append((tinta[:, :3] * c)[vale])
    return np.concatenate(saida), np.concatenate(tintas)


def em_cubinhos(modelos, lado, brilho, objetos):
    sorte, tudo = np.random.default_rng(3), []
    alcance = np.concatenate([np.array([v.co for v in objetos[n].data.vertices]) + (0, 0, TERRA.get(n, 0)) for n in modelos])
    menor, passo = alcance.min(0), (alcance.max(0) - alcance.min(0)).max() / lado
    parte = i.P()
    for n in modelos:
        p, c = pontos(objetos[n], passo, sorte)
        celulas = np.floor((p + (0, 0, TERRA.get(n, 0)) - menor) / passo + 1e-4).astype(int)
        soma = {}
        for k, t in zip(map(tuple, celulas.tolist()), c):
            s = soma.setdefault(k, [np.zeros(3), 0])
            s[0] += t; s[1] += 1
        for k, (s, q) in soma.items():
            # Um cubinho mal tocado por uma beirada engrossaria o desenho.
            if q < 2:
                continue
            r = np.clip(s / q, 0, 1)
            # Junta tons vizinhos: parece pintado cubinho a cubinho.
            r = np.round(r * 14) / 14
            parte.d[k] = ("%02x%02x%02x" % tuple(int(x * 255) for x in r), brilho if n.endswith("Luz") or n.startswith(("lasca", "Lasca", "Cristal")) else 0)
    return [parte]


@i.icone()
def flecha_mel():
    def uma(x):
        p = i.flecha_em_pe(26, x)
        mel = i.P(x, 0, 0).forma((-2, -2, 17), (4, 4, 23), lambda a, b, c: abs(a - .5) + abs(b - .5) < 2.6, i.mancha("b8620c eb9a1c ffc648 ffe08a".split(), x))
        return [*(p if isinstance(p, list) else [p]), mel]
    return [q for x in (-7, 0, 7) for q in uma(x)]


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    nomes = [*LISTA, "flecha_mel"]
    if len(args) > 1:
        if "/" in args[1]:
            a, n = map(int, args[1].split("/"))
            nomes = nomes[a::n]
        else:
            nomes = args[1].split(",")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for arquivo in ("jardim", "arvores", "mato", "sentinela", "trilho", "carrinho"):
        bpy.ops.import_scene.gltf(filepath=MODELOS + arquivo + ".glb")
    objetos = {o.name: o for o in bpy.data.objects if o.type == "MESH"}
    feitos = {n: em_cubinhos(*LISTA[n], objetos) for n in nomes if n in LISTA}
    for n, partes in feitos.items():
        i.ICONES[n] = (lambda p=partes: p, 25 if n.startswith("lasca") else 0)
    i.fotografar(os.path.abspath(args[0]), nomes)
