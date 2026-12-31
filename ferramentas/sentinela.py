"""Sentinela de cristal, a torre viva que atira nos inimigos.

Modelo do jogo: blender --background --factory-startup --python ferramentas/sentinela.py -- godot/modelos/sentinela.glb
Fotos: blender --background --factory-startup --python ferramentas/sentinela.py -- pasta (estados|perto) [previa]
Cinco raízes da árvore-mãe saem do chão, se torcem num tronco e se abrem em garra em volta do cristal.
As lascas espetadas no tronco mostram a carga: apagam uma a uma, e sem nenhuma o cristal do alto apaga também.
O desenho é feito no dobro do tamanho (os sulcos da casca saem na medida da árvore-mãe) e encolhe para caber em 1x1 bloco.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, noise
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import armazem as z
import arvore as a
import equipamentos as e
import gelmo as g

ESCALA = .5
RAIZES, CARGA = 5, 4
MEIO = 4.55  # Altura do meio do cristal grande.
# Do pé à ponta: escuro, dois tons do corpo e o brilho das quinas.
ACESO, APAGADO = ("06466f", "0b86ad", "27bccf", "b4f6ff"), ("2b3238", "454f57", "5d6972", "87949c")


def cristal(p, onde, alto, raio, eixo, tons, lados=6, embaixo=.3, semente=0):
    """Prisma facetado de duas pontas, com as quinas gastas. onde: o meio dele. embaixo: a parte que fica na ponta de baixo."""
    sorte, bm = random.Random(semente), bmesh.new()
    giro = Vector((0, 0, 1)).rotation_difference(Vector(eixo).normalized()).to_matrix().to_4x4()
    torto = [sorte.uniform(.86, 1.1) for _ in range(lados)]

    def anel(h, r):
        return [bm.verts.new((math.cos(k * math.tau / lados) * r * torto[k], math.sin(k * math.tau / lados) * r * torto[k], h * alto + sorte.uniform(-.035, .035) * alto)) for k in range(lados)]
    aneis = [anel(embaixo - .5, raio * .86), anel(.17, raio)]
    pe, ponta = bm.verts.new((0, 0, -.5 * alto)), bm.verts.new((raio * .12, raio * .08, .5 * alto))
    for k in range(lados):
        j = (k + 1) % lados
        bm.faces.new((aneis[0][k], aneis[0][j], aneis[1][j], aneis[1][k]))
        bm.faces.new((aneis[1][k], aneis[1][j], ponta))
        bm.faces.new((aneis[0][j], aneis[0][k], pe))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    grandes = {f: i for i, f in enumerate(bm.faces)}
    fio = bmesh.ops.bevel(bm, geom=bm.edges[:], offset=raio * .035, segments=1, affect="EDGES")["faces"]
    claras = set(fio)
    tom = {f: tons[(1, 2, 1, 2, 0, 1)[i // 3 % 6] if i % 3 == 0 else (2, 1, 2, 3, 1, 2)[i // 3 % 6] if i % 3 == 1 else (0, 1)[i // 3 % 2]] for f, i in grandes.items() if f.is_valid}
    bm.transform(Matrix.Translation(onde) @ giro)
    antes, eixo = len(p.cores), giro.to_3x3() @ Vector((0, 0, 1))
    inicio = len(p.faces)
    p.por(bm, lambda f: tons[2 if f.index % 3 else 3] if f in claras else tom.get(f, tons[1]), contraste=.12, vinco=12)
    # Fundo no pé e claro na ponta, com uma faixa de luz por dentro.
    k, escuro, claro = antes, g.linear(tons[0]), g.linear(tons[3])
    for face in p.faces[inicio:]:
        for i in face:
            q = p.pontos[i] - Vector(onde)
            h = q.dot(eixo) / alto + .5
            nevoa = .5 + .5 * noise.noise(q * (1.5 / raio * .35) + Vector((semente, 0, 0)))
            tinta = p.cores[k] + (escuro - p.cores[k]) * max(0, .9 - 1.5 * h)
            p.cores[k] = tinta + (claro - tinta) * min(1, max(0, (h - .6) * .6) + .12 * nevoa)
            k += 1


def raiz(k):
    """Uma raiz inteira: do chão, pelo tronco torcido, até a ponta da garra."""
    pontos = []
    a0 = k * math.tau / RAIZES + .3
    # (altura, distância do meio, quanto já torceu)
    for h, r, volta in ((-.25, 1.08, -.25), (.1, .8, -.12), (.55, .46, .1), (1.2, .38, .7), (2.0, .36, 1.4), (2.75, .4, 1.9), (3.3, .74, 2.05), (3.95, .96, 2.35), (4.6, .86, 2.65), (5.1, .62, 2.9), (5.4, .74, 3.05)):
        t = a0 + volta
        pontos.append((math.cos(t) * r, math.sin(t) * r, h))
    return pontos


def partes():
    """As peças do desenho, por nome. O que muda com a carga vem aceso e apagado: cristal, lascas e folhas."""
    p = {n: e.Peca(n) for n in ["tronco", "pecas", "folhas", "folhas_secas", "cristal", "cristal_apagado"] + [f"lasca{k}{fim}" for k in range(CARGA) for fim in ("", "_apagada")]}
    tronco, enfeites = p["tronco"], p["pecas"]
    sorte = random.Random(4)
    linhas = [raiz(k) for k in range(RAIZES)]
    pedacos = [a.galho(l, .3, .075, 40, .05, k) for k, l in enumerate(linhas)]
    pedacos.append(g.tubo([(0, 0, -.2), (0, 0, .5), (0, 0, 1.5), (0, 0, 2.6), (0, 0, 3.1)], [.5, .3, .16, .16, .26], 18))
    # Raízes finas que se espalham entre as grossas.
    for k in range(RAIZES):
        t = (k + .5) * math.tau / RAIZES + .1
        d = Vector((math.cos(t), math.sin(t), 0))
        pedacos.append(a.galho([d * .3 + Vector((0, 0, .5)), d * .7 + Vector((0, 0, .16)), d * 1.04 + Vector((0, 0, -.2))], .15, .06, 10, .06, 20 + k))
    a.pintar(tronco, a.soldar(pedacos, .045, 3), a.CASCA, musgo=-.12)
    pele = BVHTree.FromPolygons(tronco.pontos, tronco.faces)

    def tocar(t, h):
        fora = Vector((math.cos(t), math.sin(t), 0))
        return pele.ray_cast(fora * 5 + Vector((0, 0, h)), -fora)[:2]

    for fim, tons in (("", ACESO), ("_apagado", APAGADO)):
        # O cristal grande, com três menores nascendo do fundo da garra.
        grande = p["cristal" + fim]
        cristal(grande, (0, 0, MEIO), 3.1, .56, (.05, .03, 1), tons, semente=3)
        for k, (alto, inclina) in enumerate(((1.15, .55), (.9, .7), (1.0, .5))):
            t = k * math.tau / 3 + 1.0
            d = Vector((math.cos(t) * inclina, math.sin(t) * inclina, 1)).normalized()
            cristal(grande, Vector((0, 0, 3.0)) + d * alto * .55, alto, .17, d, tons, 5, .2, 10 + k)
    # As lascas da carga sobem em volta do tronco, à vista de quem olha de frente.
    for k in range(CARGA):
        t, h = math.pi / 2 + (-.75, .5, -.4, .7)[k], (.85, 1.35, 1.95, 2.5)[k]
        q, n = tocar(t, h)
        d = (n * .7 + Vector((0, 0, .9))).normalized()
        for fim, tons in (("", ACESO), ("_apagada", APAGADO)):
            cristal(p[f"lasca{k}{fim}"], q + d * .2, .95, .19, d, tons, 5, .2, 30 + k)

    # Pedras do rio em volta do pé, algumas com musgo.
    for k in range(9):
        t, tam = k * math.tau / 9 + sorte.uniform(-.12, .12), sorte.uniform(.8, 1.2)
        d = .98 + sorte.uniform(-.05, .06)
        bm = g.seixo((0, 0, 0), (.27 * tam, .19 * tam, .19 * tam), 60 + k, 3, 5)
        bm.transform(Matrix.Translation((math.cos(t) * d, math.sin(t) * d, .1)) @ Matrix.Rotation(t + math.pi / 2, 4, "Z"))
        solta = BVHTree.FromBMesh(bm)
        enfeites.por(bm, "96979b" if k % 3 else "7b7d83", contraste=.3, vinco=180)
        if k % 2 == 0:
            enfeites.por(g.musgo(solta, (math.cos(t) * d, math.sin(t) * d, 2), (0, 0, -1), .16, 50 + k, 260, .035), "74853a", contraste=.3, vinco=180)
    for t, h, tam, k in ((1.95, 1.7, .22, 3), (.9, .75, .24, 8), (3.6, 1.2, .24, 15), (5.2, 2.2, .22, 21)):
        q, n = tocar(t, h)
        fora = Vector((math.cos(t), math.sin(t), 0))
        enfeites.por(g.musgo(pele, fora * 5 + Vector((0, 0, h)), -fora, tam, k, 500, .05), "74853a", contraste=.3, vinco=180)
        a.florir(enfeites, q + n * .07, n, a.FLORES[k % 3], .085)
    # Três folhas em cada ponta da garra: a madeira está viva. Sem carga, elas secam.
    antes = sorte.getstate()
    for folhas, verdes in ((p["folhas"], a.FOLHAS), (p["folhas_secas"], a.MORTAS)):
        sorte.setstate(antes)
        for k, l in enumerate(linhas):
            for i, tam in ((10, .5), (9, .42), (7, .4)):
                q = Vector(l[i])
                fora = Vector((q.x, q.y, 0)).normalized()
                lado = Vector((-fora.y, fora.x, 0)) * (1 if (i + k) % 2 else -1)
                x = (fora * .8 + lado * .55 + Vector((0, 0, .45 if i == 10 else -.1))).normalized()
                y = Vector((0, 0, 1)).cross(x).normalized()
                a.por_folha(folhas, q + fora * .06, Matrix((x, y, x.cross(y))).transposed(), tam, sorte.choice(verdes), sorte.uniform(.85, 1.1))
    return p


def sentinela(onde, materiais, carga=CARGA, giro=0.0):
    """carga: quantas lascas ainda estão acesas."""
    casca, liso, folhagem, luz, fosco = materiais
    p, viva = partes(), carga > 0
    usa = [("tronco", casca), ("pecas", liso), ("folhas" if viva else "folhas_secas", folhagem), ("cristal", luz) if viva else ("cristal_apagado", fosco)]
    usa += [(f"lasca{k}", luz) if k < carga else (f"lasca{k}_apagada", fosco) for k in range(CARGA)]
    feitos, lugar = [], Matrix.Translation(onde) @ Matrix.Rotation(giro, 4, "Z") @ Matrix.Scale(ESCALA, 4)
    for nome, m in usa:
        o = e.objeto(p[nome], m)
        o.matrix_world = lugar
        feitos.append(o)
        print("PARTE", nome, p[nome].triangulos())
    if viva:
        a.lampada(lugar @ Vector((0, 1.3, MEIO)), ACESO[2], 7, .3)
        a.lampada(lugar @ Vector((0, 0, 3.4)), ACESO[1], 5, .2)
    return feitos


def exportar(caminho):
    """O modelo do jogo: corpo (tronco pintado em imagem e enfeites), folhas, cristal e lascas soltos, com a origem no meio do pé."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    p = partes()
    inteiro = e.objeto(p.pop("tronco"), a.casca_em_pe())
    corpo = e.reduzir(inteiro, 1800, "Tronco")
    bpy.context.view_layer.update()
    z.assar(corpo, [inteiro], 512, .08)
    corpo.data.materials[0].use_backface_culling = True
    cor = corpo.data.color_attributes["Cor"]
    cor.data.foreach_set("color", [1.0] * len(cor.data) * 4)
    bpy.data.objects.remove(inteiro)
    liso, folhagem, luz = (g.criar_material(n) for n in ("Enfeites", "Folhas", "Cristal"))
    cheio = e.objeto(p.pop("pecas"), liso)
    enfeites = e.reduzir(cheio, 1500, "EnfeitesLeve")
    bpy.data.objects.remove(cheio)
    # Como na árvore-mãe: sem imagem que as escureça, a cor das pedras e do musgo desce aqui.
    cor = enfeites.data.color_attributes["Cor"]
    for c in cor.data:
        c.color = (*(v * .55 for v in c.color[:3]), 1)
    prontos = []
    for nome, peca in p.items():
        o = e.objeto(peca, folhagem if nome.startswith("folhas") else luz)
        o.name = o.data.name = "".join(t.capitalize() for t in nome.split("_"))
        if not nome.startswith("folhas"):
            # brilho.gdshader espera a cor como se vê na tela.
            for c in o.data.color_attributes["Cor"].data:
                c.color = (*(max(0, v) ** (1 / 2.2) for v in c.color[:3]), 1)
        prontos.append(o)
    for o in (corpo, enfeites, *prontos):
        e.ativar(o)
        for m in list(o.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)
    e.ativar(corpo)
    enfeites.select_set(True)
    bpy.ops.object.join()
    corpo.name = corpo.data.name = "Corpo"
    prontos.insert(0, corpo)
    for o in prontos:
        # A frente é +Y aqui e +Z no jogo.
        o.data.transform(Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Scale(ESCALA, 4) @ o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
        g.em_triangulos(o.data)
        o.data.validate()
    for o in prontos:
        o.hide_render = False
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_apply=True, export_animations=False,
                              export_tangents=True, export_vertex_color="MATERIAL", export_cameras=False, export_lights=False)
    print("PARTES", [(o.name, len(o.data.polygons)) for o in prontos])


def principal():
    if sys.argv[-1].endswith(".glb"):
        exportar(os.path.abspath(sys.argv[-1]))
        return
    pasta, qual, *resto = sys.argv[sys.argv.index("--") + 1:]
    previa = "previa" in resto
    if previa:
        g.pintar_textura = g.assar_escultura = lambda *_: None
    prefixo = os.path.join(os.path.abspath(pasta), "sentinela-" + qual)
    cena, armadura, corpo, _, camera, texto, foto = e.estudio(prefixo)
    armadura.scale = (g.ESCALA,) * 3
    texto.hide_render = True
    z.chao(cena)
    camera.data.type, camera.data.lens = "PERSP", 50
    luz = a.brilho("luz", ACESO[1], .38)
    # A cor acesa acompanha a de cada face, para as facetas aparecerem.
    pele = next(n for n in luz.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    if pele.inputs["Base Color"].is_linked:
        luz.node_tree.links.new(pele.inputs["Base Color"].links[0].from_socket, pele.inputs["Emission Color"])
    materiais = a.casca_em_pe(), a.material("liso2", Roughness=.75), a.material("folhagem", Roughness=.8), luz, a.material("fosco", Roughness=.4)

    def gelmo(x, y, giro, sobe=0):
        q = g.Pose(armadura)
        g.parado(q, .1)
        q.gravar(1)
        bpy.context.view_layer.update()
        z.congelar(corpo, Matrix.Translation((x, y, sobe)) @ Matrix.Rotation(math.radians(giro), 4, "Z"))

    def nome(qual_, x, y):
        t = texto.copy()
        t.data = texto.data.copy()
        t.data.body, t.data.size, t.hide_render = qual_, .3, False
        t.matrix_world = Matrix.Translation((x, y, .12)) @ camera.rotation_euler.to_matrix().to_4x4()
        bpy.context.collection.objects.link(t)
    if qual == "estados":
        for x, carga in ((2.3, 4), (0, 2), (-2.3, 0)):
            sentinela((x, 0, 0), materiais, carga)
        gelmo(4.1, .3, -12)
        cena.render.resolution_x, cena.render.resolution_y, vista = 1500, 800, ((.65, 12.6, 4.0), (.65, 0, 1.4))
    elif qual == "perto":
        sentinela((0, 0, 0), materiais)
        cena.render.resolution_x, cena.render.resolution_y, vista = 900, 1100, ((1.5, 5.1, 2.7), (0, 0, 1.5))
    else:
        raise SystemExit("falta dizer a foto: estados ou perto")
    for o in corpo:
        o.hide_render = True
    e.olhar(camera, *vista)
    if qual == "estados":
        claro = a.brilho("rotulo", "fff6e0", .8)
        texto.data.materials.clear()
        texto.data.materials.append(claro)
        for rotulo, x in (("CARREGADA", 2.3), ("METADE", 0), ("SEM CARGA", -2.3)):
            nome(rotulo, x, 1.5)
    if previa:
        cena.render.resolution_percentage = 60
    e.salvar(foto(), prefixo + ".png")


if __name__ == "__main__":
    principal()
