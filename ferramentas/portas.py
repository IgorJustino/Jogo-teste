"""As três portas: só de madeira, com ferro e reforçada. Uma folha só, 2 blocos de largura por 3 de altura.

Modelo do jogo: blender --background --factory-startup --python ferramentas/portas.py -- godot/modelos/portas.glb
Ícones: o mesmo comando, com -- mods/base/interface/icones
Fotos: o mesmo comando, com -- pasta/nome.png
Um bloco mede 1. A folha tem a origem na dobradiça (vai para +X); o batente, no meio do vão. As duas faces têm o mesmo desenho.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import equipamentos as e
import gelmo as g

# Vão, batente e folha.
LARGURA, ALTURA, LADO, VERGA = 2.0, 3.0, .15, .17
FOLHA_L, FOLHA_A, GROSSO = LARGURA - 2 * LADO - .02, ALTURA - VERGA - .03, .12
TABUAS = ("9a6436", "8a572e", "a56d3c", "925e32")
CLARA, ESCURA, BATENTE = "b98548", "5c3a20", "6f4626"
FERRO, FERRO_CLARO, FERRO_ESCURO = "4a515c", "8e97a4", "2b3038"


def peca(p, bm, cor, grao=.16, semente=0):
    """Põe a forma com veios macios ao longo da altura, sem pixel nem serrilhado."""
    antes = len(p.cores)
    faces = [[v.co.copy() for v in f.verts] for f in bm.faces]
    p.por(bm, cor, contraste=.1, vinco=38)
    i = antes
    for cantos in faces:
        for q in cantos:
            veio = noise.noise(Vector((q.x * 11 + semente, q.y * 6, q.z * 1.1)))
            p.cores[i] = p.cores[i] * (1 + grao * 2 * veio)
            i += 1


def tabua(p, centro, tamanho, cor, chanfro=.018, grao=.16, semente=0):
    bm = e.bloco(centro, tamanho, chanfro)
    # Cortes ao comprido dão onde pintar o veio.
    longas = [a for a in bm.edges if a.calc_length() > .3]
    if longas:
        bmesh.ops.subdivide_edges(bm, edges=longas, cuts=9, use_grid_fill=True)
    peca(p, bm, cor, grao, semente)


def ferro(p, centro, tamanho, cor=FERRO, chanfro=.012):
    peca(p, e.bloco(centro, tamanho, chanfro), cor, 0)


def cravo(p, x, z, raio=.033, cor=FERRO_CLARO, y=GROSSO / 2 + .025):
    for s in (-1, 1):
        peca(p, g.bola((x, s * y, z), raio, 2), cor, 0)


def tubo(p, pontos, raio, cor):
    peca(p, e.tubo(pontos, [raio] * len(pontos), 10), cor, 0)


def tabuas(p, quantas, x0, x1, z0, z1, fresta, semente=0):
    passo = (x1 - x0) / quantas
    for k in range(quantas):
        tabua(p, (x0 + passo * (k + .5), 0, (z0 + z1) / 2), (passo - fresta, GROSSO, z1 - z0), TABUAS[(k + semente) % 4], .024, .18, k * 7 + semente)


def folha_madeira(p):
    tabuas(p, 5, 0, FOLHA_L, .02, FOLHA_A, .022)
    baixo, alto = .55, FOLHA_A - .55
    for s in (-1, 1):
        y = s * (GROSSO / 2 + .022)
        for z in (baixo, alto):
            bm = e.bloco((0, 0, 0), (FOLHA_L - .06, .055, .24), .018)
            bm.transform(Matrix.Translation((FOLHA_L / 2, y, z)))
            longas = [a for a in bm.edges if a.calc_length() > .3]
            bmesh.ops.subdivide_edges(bm, edges=longas, cuts=9, use_grid_fill=True)
            peca(p, bm, CLARA, .1, 3)
        # A escora sobe do lado da dobradiça.
        de, ate = Vector((.2, y * .96, baixo + .17)), Vector((FOLHA_L - .2, y * .96, alto - .17))
        peca(p, e.barra([de, (de + ate) / 2, ate], [(.085, .024)] * 3, (0, 0, 1)), CLARA, .08, 5)
    for z in (baixo, alto):
        for k in range(5):
            cravo(p, FOLHA_L * (k + .5) / 5, z, .034, ESCURA, GROSSO / 2 + .05)
    # Puxador de madeira.
    for s in (-1, 1):
        x, y = FOLHA_L - .17, s * (GROSSO / 2 + .09)
        tubo(p, [(x, s * GROSSO / 2, 1.22), (x, y, 1.25), (x, y, 1.6), (x, s * GROSSO / 2, 1.63)], .032, ESCURA)


def cinta(p, z, comprimento, grossa=.15):
    """Dobradiça comprida de ferro, com a ponta em lança e os cravos."""
    for s in (-1, 1):
        y = s * (GROSSO / 2 + .016)
        ferro(p, (comprimento / 2, y, z), (comprimento, .036, grossa))
        bm = e.bloco((0, 0, 0), (grossa * .92, .036, grossa * .92), .014)
        bm.transform(Matrix.Translation((comprimento, y, z)) @ Matrix.Rotation(math.pi / 4, 4, "Y"))
        peca(p, bm, FERRO, 0)
    for x in (.14, comprimento * .42, comprimento * .7, comprimento):
        cravo(p, x, z, .032, FERRO_CLARO, GROSSO / 2 + .038)
    tubo(p, [(0, 0, z - grossa * .75), (0, 0, z), (0, 0, z + grossa * .75)], .052, FERRO_ESCURO)


def argola(p, x, z):
    for s in (-1, 1):
        y = s * (GROSSO / 2 + .03)
        ferro(p, (x, y, z), (.17, .04, .34), FERRO_ESCURO, .03)
        volta = [(x + math.cos(a) * .085, s * (GROSSO / 2 + .075), z - .07 + math.sin(a) * .085) for a in (k * math.tau / 14 for k in range(14))]
        peca(p, e.tubo(volta, [.022] * 14, 10, True), FERRO_CLARO, 0)
        peca(p, g.bola((x, s * (GROSSO / 2 + .055), z + .03), .034, 2), FERRO_CLARO, 0)


def folha_ferro(p):
    tabuas(p, 6, 0, FOLHA_L, .02, FOLHA_A, .014, 1)
    for z in (.5, FOLHA_A - .5):
        cinta(p, z, FOLHA_L - .3)
    argola(p, FOLHA_L - .2, 1.42)
    # Chapa no pé, contra batidas.
    ferro(p, (FOLHA_L / 2, 0, .12), (FOLHA_L + .01, GROSSO + .045, .2))
    for k in range(6):
        cravo(p, FOLHA_L * (k + .5) / 6, .12, .028, FERRO_CLARO, GROSSO / 2 + .03)


def folha_reforcada(p):
    meio = FOLHA_L / 2
    # A janela com grade: as tábuas do meio param embaixo dela e recomeçam em cima.
    jl, z0, z1 = .34, 1.86, 2.36
    passo = FOLHA_L / 6
    for k in range(6):
        cor, x = TABUAS[(k + 2) % 4], passo * (k + .5)
        trechos = [(.02, z0), (z1, FOLHA_A)] if abs(x - meio) < jl else [(.02, FOLHA_A)]
        for a, b in trechos:
            tabua(p, (x, 0, (a + b) / 2), (passo - .012, GROSSO, b - a), cor, .016, .16, k * 5)
    esq, dire = passo * 2, passo * 4
    for x in (esq, dire):
        ferro(p, (x, 0, (z0 + z1) / 2), (.1, GROSSO + .07, z1 - z0 + .1), FERRO, .022)
    for z in (z0, z1):
        ferro(p, (meio, 0, z), (dire - esq + .1, GROSSO + .07, .1), FERRO, .022)
    for k in range(1, 4):
        x = esq + (dire - esq) * k / 4
        tubo(p, [(x, 0, z0), (x, 0, (z0 + z1) / 2), (x, 0, z1)], .028, FERRO_CLARO)
    # Moldura de ferro em toda a volta, com o arco no alto.
    for x in (.075, FOLHA_L - .075):
        ferro(p, (x, 0, FOLHA_A / 2 + .01), (.15, GROSSO + .05, FOLHA_A - .02), FERRO_ESCURO, .022)
    for z in (.11, FOLHA_A - .075):
        ferro(p, (meio, 0, z), (FOLHA_L - .02, GROSSO + .056, .17 if z < 1 else .13), FERRO_ESCURO, .022)
    raio = meio - .15
    arco = [(meio - raio * math.cos(a), FOLHA_A - .42 + .28 * math.sin(a)) for a in (k * math.pi / 14 for k in range(15))]
    for s in (-1, 1):
        peca(p, e.barra([(x, s * (GROSSO / 2 + .014), z) for x, z in arco], [(.05, .022)] * len(arco), (0, 0, 1)), FERRO, 0)
    for z in (.62, 1.62):
        cinta(p, z, FOLHA_L - .34, .17)
    argola(p, FOLHA_L - .27, 1.2)
    for z in (.3, .95, 2.05, 2.6):
        for x in (.075, FOLHA_L - .075):
            cravo(p, x, z, .034, FERRO_CLARO, GROSSO / 2 + .032)
    for x in (.3, meio, FOLHA_L - .3):
        cravo(p, x, .11, .034, FERRO_CLARO, GROSSO / 2 + .035)


def batente(p, tom, cantoneiras):
    fundo = .32
    for s in (-1, 1):
        x = s * (LARGURA / 2 - LADO / 2)
        if tom == "madeira":
            tabua(p, (x, 0, (ALTURA - VERGA) / 2), (LADO, fundo, ALTURA - VERGA), BATENTE, .026, .16, s + 9)
        else:
            ferro(p, (x, 0, (ALTURA - VERGA) / 2), (LADO, fundo, ALTURA - VERGA), FERRO, .026)
            for z in (.25, 1.0, 1.75, 2.5):
                cravo(p, x, z, .036, FERRO_CLARO, fundo / 2 + .006)
    if tom == "madeira":
        bm = e.bloco((0, 0, ALTURA - VERGA / 2), (LARGURA, fundo + .04, VERGA), .03)
        longas = [a for a in bm.edges if a.calc_length() > .5]
        bmesh.ops.subdivide_edges(bm, edges=longas, cuts=9, use_grid_fill=True)
        peca(p, bm, BATENTE, .1, 4)
        for s in (-1, 1):
            cravo(p, s * (LARGURA / 2 - LADO / 2), ALTURA - VERGA / 2, .042, ESCURA, fundo / 2 + .022)
    else:
        ferro(p, (0, 0, ALTURA - VERGA / 2), (LARGURA, fundo + .04, VERGA), FERRO, .03)
        for k in range(5):
            cravo(p, -.8 + k * .4, ALTURA - VERGA / 2, .038, FERRO_CLARO, fundo / 2 + .024)
    if cantoneiras:
        for s in (-1, 1):
            ferro(p, (s * (LARGURA / 2 - .18), 0, ALTURA - VERGA / 2), (.34, fundo + .07, VERGA + .025))
            ferro(p, (s * (LARGURA / 2 - LADO / 2), 0, ALTURA - VERGA - .09), (LADO + .02, fundo + .03, .2))
            cravo(p, s * (LARGURA / 2 - .13), ALTURA - VERGA / 2, .034, FERRO_CLARO, fundo / 2 + .042)


PORTAS = {
    "madeira": (folha_madeira, lambda p: batente(p, "madeira", False)),
    "ferro": (folha_ferro, lambda p: batente(p, "madeira", True)),
    "reforcada": (folha_reforcada, lambda p: batente(p, "ferro", False)),
}


def material():
    m = bpy.data.materials.new("porta")
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    b = n["Principled BSDF"]
    b.inputs["Roughness"].default_value = .7
    b.inputs["Specular IOR Level"].default_value = .3
    c = n.new("ShaderNodeVertexColor")
    c.layer_name = "Cor"
    l.new(c.outputs["Color"], b.inputs["Base Color"])
    return m


def objetos(qual, mat):
    feitos = []
    for nome, montar in zip(("Folha", "Batente"), PORTAS[qual]):
        p = e.Peca(f"{nome}_{qual}")
        montar(p)
        o = e.objeto(p, mat)
        o.name = o.data.name = f"{nome}_{qual}"
        e.ativar(o)
        for m in list(o.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)
        print("PARTE", o.name, p.triangulos())
        feitos.append(o)
    return feitos


def exportar(caminho):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mat = material()
    todos = [o for q in PORTAS for o in objetos(q, mat)]
    for o in todos:
        g.em_triangulos(o.data)
        o.data.validate()
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_apply=True, export_animations=False,
                              export_vertex_color="MATERIAL", export_cameras=False, export_lights=False)


def fotografar(saida):
    """saida: uma pasta (um ícone por porta, fechada) ou um .png (as três lado a lado)."""
    icones = not saida.endswith(".png")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cena = bpy.context.scene
    cena.render.engine = "CYCLES"
    cena.cycles.samples, cena.cycles.use_denoising = 48, True
    cena.render.threads_mode, cena.render.threads = "FIXED", 4
    cena.render.film_transparent, cena.view_settings.view_transform = icones, "Standard"
    cena.render.resolution_x, cena.render.resolution_y = (256, 256) if icones else (1400, 800)
    cena.render.image_settings.color_mode = "RGBA"
    cena.world = bpy.data.worlds.new("w")
    cena.world.use_nodes = True
    fundo = cena.world.node_tree.nodes["Background"]
    fundo.inputs[0].default_value, fundo.inputs[1].default_value = (.78, .84, 1, 1), .62
    for nome, forca, cor, giros in (("chave", 3.6, (1, .93, .8), (48, 0, -22)), ("lado", .9, (1, .8, .6), (62, 0, 78))):
        d = bpy.data.lights.new(nome, "SUN")
        d.energy, d.color, d.angle = forca, cor, .12
        o = bpy.data.objects.new(nome, d)
        o.rotation_euler = [math.radians(v) for v in giros]
        cena.collection.objects.link(o)
    cam = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    cam.data.type = "ORTHO"
    cena.collection.objects.link(cam)
    cena.camera = cam
    olhar = Vector((-.55, 1, -.35)).normalized()
    cam.rotation_euler = olhar.to_track_quat("-Z", "Y").to_euler()
    mat = material()

    def por(qual, x):
        folha, moldura = objetos(qual, mat)
        folha.location, moldura.location = (x - LARGURA / 2 + LADO + .01, 0, 0), (x, 0, 0)
        return folha, moldura

    def clicar(caminho, alvo, tamanho):
        cam.location = alvo - olhar * 20
        cam.data.ortho_scale = tamanho
        cena.render.filepath = caminho
        bpy.ops.render.render(write_still=True)

    if icones:
        for qual, nome in zip(PORTAS, ("posto_porta_madeira", "posto_porta_ferragens", "posto_portao_reforcado")):
            feitos = por(qual, 0)
            clicar(f"{saida}/{nome}.png", Vector((0, 0, ALTURA / 2)), 3.45)
            for o in feitos:
                bpy.data.objects.remove(o)
    else:
        for k, qual in enumerate(PORTAS):
            por(qual, (k - 1) * 2.5)
        clicar(saida, Vector((0, 0, ALTURA / 2)), 7.9)


if __name__ == "__main__":
    alvo = os.path.abspath(sys.argv[-1])
    (exportar if alvo.endswith(".glb") else fotografar)(alvo)
