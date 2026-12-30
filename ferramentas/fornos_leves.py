"""Versão do jogo dos fornos de fundicao.py: a mesma construção remontada com formas simples, e o detalhe assado em imagens.

blender --background --factory-startup --python ferramentas/fornos_leves.py -- modelo fundicao|pedra|pedra-dupla|barra saida.glb
blender --background --factory-startup --python ferramentas/fornos_leves.py -- foto completa|completa-abrigo|pedra|pedra-dupla pasta-dos-glb saida.png
Peças: Corpo (parado), Roda (gira), Metal (janelas do tanque), Estoque (minério, que sobe e desce) e Fogo.
Um bloco do jogo tem 2 unidades; as barras saem com 1 unidade por bloco, como em armazem.py.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import armazem as z
import equipamentos as e
import fundicao as fu
import gelmo as g
import oficina as f

CORPOS = {
    "fundicao": lambda o: fu.completa(o, "ferro", (0, 0, 0), 0, 1.0),
    "pedra": lambda o: fu.de_pedra(o, ("vazio",) * 4, "ferro"),
    "pedra-dupla": lambda o: fu.de_pedra(o, ("vazio",) * 8, "ferro", True),
}
# Malhas que não fazem parte do corpo parado. O resto do nome é o da função que monta cada uma.
FOGO, FORA = ("fogo", "chamas", "<lambda>"), ("nuvem", "contorno", "falta", "derretido", "ferro", "cobre", "carga", "estoque", "tanque")


# ---- Formas simples, no lugar das de equipamentos.py, gelmo.py e armazem.py ----

bola_cheia = g.bola


def tubo(pontos, raios, lados=8, fechada=False):
    r = max(raios)
    lados = 3 if r < .03 else 5 if r < .07 else 7 if r < .13 else 9 if r < .22 else 12
    if fechada and len(pontos) >= 20:
        pontos, raios = pontos[::2], raios[::2]
    if fechada or r < .1 or len(pontos) < 3:
        ps, ms = [Vector(p) for p in pontos], list(raios)
    else:
        ps, ms = e.curva(pontos, [e.np.array([q], float) for q in raios])
        ms = [float(m[0]) for m in ms]
    aneis, u = [], None
    for i, (p, r) in enumerate(zip(ps, ms)):
        eixo = e.rumo_em(ps, i, fechada)
        u = eixo.cross(Vector((0, 1, 0)) if abs(eixo.y) < .9 else Vector((1, 0, 0))) if u is None else u - eixo * u.dot(eixo)
        u.normalize()
        w = eixo.cross(u)
        # Um pouco mais gordo: o polígono fica no meio da curva, e não por dentro dela.
        r *= 1 + .5 * (1 / math.cos(math.pi / lados) - 1)
        aneis.append([p + (u * math.cos(a) + w * math.sin(a)) * r for a in (k * math.tau / lados for k in range(lados))])
    return e.costurar(aneis, fechada)


def barra(pontos, secoes, lado=(1, 0, 0), fechada=False):
    ps, ms = e.curva(pontos, [e.np.array(s, float) for s in secoes], fechada)
    a, aneis = Vector(lado).normalized(), []
    for i, (p, (la, gr)) in enumerate(zip(ps, ms)):
        rumo = e.rumo_em(ps, i, fechada)
        u = (a - rumo * a.dot(rumo)).normalized()
        w = rumo.cross(u)
        aneis.append([p + u * la * .97 * s + w * gr * .97 * t for s, t in ((1, 1), (-1, 1), (-1, -1), (1, -1))])
    return e.costurar(aneis, fechada)


def bola(centro, raio, divisoes=2, tremor=0.0, corte=None):
    r = max(raio) if hasattr(raio, "__len__") else raio
    if r < .07:
        return bmesh.new()  # Rebites e bolhas ficam na imagem.
    return bola_cheia(centro, raio, 1 if r < .16 else 2, 0, corte)


def gasto(tamanho, desgaste, semente, passo=.05):
    bm = g.caixa((0, 0, 0), tamanho)
    return bm, bm.verts.layers.float.new("beirada")


def caixa_gasta(nome, material, tamanho, *_):
    return z.malha(nome, material, lambda p: p.por(g.caixa((0, 0, 0), tamanho), "808080"))


malha_cheia = z.malha


def malha(nome, material, montar):
    """Peça que só tinha rebites fica vazia."""
    p = e.Peca(nome)
    montar(p)
    return malha_cheia(nome, material, montar) if p.pontos else bpy.data.meshes.new(nome)


class Leve(fu.Fornalha):
    leve = True

    def cantaria(self, modelos, tamanho, onde):
        # Sem a fresta entre as pedras: a junta aparece na imagem.
        super().cantaria(modelos, (tamanho[0] + .03, tamanho[1], tamanho[2] + .03), onde)

    def brasas(self, centro, rx, ry, quantas, semente):
        def fogo(p):
            sorte = random.Random(semente)
            for i in range(quantas // 4):
                a, d = i * 2.4, math.sqrt((i + .5) / (quantas // 4))
                r = sorte.uniform(.11, .15)
                p.por(bola_cheia(Vector(centro) + Vector((math.cos(a) * d * rx * .9, math.sin(a) * d * ry * .9, .1 * (1 - d))), (r, r, r * .7), 1), sorte.choice(("ff9a2e", "e2521a", "ffc246", "ffd257", "a8371a")), suave=False, contraste=.2)
        self.por("brasa", fogo)


def simplificar():
    e.tubo, e.barra, e.bloco, g.bola, z.gasto, z.caixa_gasta = tubo, barra, lambda c, t, q: g.caixa(c, t), bola, gasto, caixa_gasta
    f.tufo = lambda *_: None
    z.malha = malha


# ---- Montagem ----

def nome_de(o):
    return o.data.name.split(".")[0]


def grupo(o):
    n = nome_de(o)
    return "Fogo" if n in FOGO else "Roda" if n == "roda" else "Metal" if n == "tanque" else "Estoque" if n in ("estoque", "carga") else None if n.startswith(FORA) else "Corpo"


def separar(oficina):
    grupos = {}
    for o in oficina.a.feitos:
        if o.type == "MESH":
            grupos.setdefault(grupo(o), []).append(o)
    return grupos


def juntar(nome, objetos, marca=None):
    """Uma malha só, já no lugar, com as cores."""
    bm = bmesh.new()
    camada = bm.faces.layers.int.new("roda")
    for o in objetos:
        dado = o.data.copy()
        dado.transform(o.matrix_world)
        antes = len(bm.faces)
        bm.from_mesh(dado)
        bm.faces.ensure_lookup_table()
        for q in bm.faces[antes:]:
            q[camada] = int(marca is not None and o in marca)
        bpy.data.meshes.remove(dado)
    return bm


def tirar_escondidas(bm):
    """Apaga as faces que ninguém vê: as encostadas em outra peça ou no chão."""
    bmesh.ops.recalc_face_normals(bm, faces=[])
    bm.normal_update()
    chao = bm.copy()
    q = [chao.verts.new(v) for v in ((-20, -20, -.004), (20, -20, -.004), (20, 20, -.004), (-20, 20, -.004))]
    chao.faces.new(q)
    arvore = BVHTree.FromBMesh(chao)
    chao.free()
    sorte = random.Random(1)
    fora = []
    for q in bm.faces:
        n, meio = q.normal, q.calc_center_median()
        u = (q.verts[1].co - q.verts[0].co).normalized()
        w = n.cross(u)
        livre = 0
        pontos = [meio] + [meio.lerp(v.co, t) for v in q.verts for t in (.5, .93)]
        for p in pontos:
            for k in range(7):
                a, abre = k * math.tau / 6, 0 if k == 6 else sorte.uniform(.5, 1.1)
                rumo = (n + (u * math.cos(a) + w * math.sin(a)) * abre).normalized()
                livre += arvore.ray_cast(p + n * .006, rumo, .7)[0] is None
        if livre <= len(pontos) * 7 * .02:
            fora.append(q)
    bmesh.ops.delete(bm, geom=fora, context="FACES")
    return len(fora)


def objeto(nome, bm):
    dado = bpy.data.meshes.new(nome)
    bm.to_mesh(dado)
    bm.free()
    g.em_triangulos(dado)
    o = bpy.data.objects.new(nome, dado)
    bpy.context.collection.objects.link(o)
    return o


def sem_metal():
    """A imagem guarda a cor inteira; metal puro sairia escuro."""
    for m in bpy.data.materials:
        for n in m.node_tree.nodes if m.node_tree else []:
            if n.type == "BSDF_PRINCIPLED":
                n.inputs["Metallic"].default_value = 0


def dividir(o, nome):
    """Tira a Roda do Corpo: as duas usam a mesma imagem."""
    outro = bpy.data.objects.new(nome, o.data.copy())
    bpy.context.collection.objects.link(outro)
    for alvo, fica in ((o, 0), (outro, 1)):
        bm = bmesh.new()
        bm.from_mesh(alvo.data)
        camada = bm.faces.layers.int["roda"]
        bmesh.ops.delete(bm, geom=[q for q in bm.faces if q[camada] != fica], context="FACES")
        bm.to_mesh(alvo.data)
        bm.free()
    # A origem vai para o eixo, que é por onde ela gira.
    v = [q.co for q in outro.data.vertices]
    meio = Vector([(min(q[i] for q in v) + max(q[i] for q in v)) / 2 for i in range(3)])
    outro.data.transform(Matrix.Translation(-meio))
    outro.location = meio
    return outro


def exportar(qual, caminho):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    prontos = []
    if qual == "barra":
        cheias = fu.Metais().feitas
        sem_metal()
        simplificar()
        for i, m in enumerate(fu.METAIS):
            cheia = bpy.data.objects.new("cheia", cheias[m][1])
            bpy.context.collection.objects.link(cheia)
            leve = objeto("Barra" + m.capitalize(), fu.corpo_da_barra(8)[0])
            z.assar(leve, [cheia], 256, .03)
            prontos.append(leve)
    else:
        cheia = fu.Fornalha(None)
        CORPOS[qual](cheia)
        bpy.context.view_layer.update()
        detalhe = separar(cheia)
        simplificar()
        leve = Leve(None)
        CORPOS[qual](leve)
        bpy.context.view_layer.update()
        pecas = separar(leve)
        sem_metal()
        roda = pecas.get("Roda", [])
        bm = juntar("Corpo", pecas["Corpo"] + roda, roda)
        print("ESCONDIDAS", tirar_escondidas(bm))
        corpo = objeto("Corpo", bm)
        corpo.data.set_sharp_from_angle(angle=math.radians(42))
        z.assar(corpo, detalhe["Corpo"] + detalhe.get("Roda", []), 1024 if qual == "pedra" else 2048, .035, .0012)
        prontos.append(corpo)
        if roda:
            prontos.append(dividir(corpo, "Roda"))
        for nome, folga, tamanho in (("Metal", .04, 512), ("Estoque", .2, 512)):
            if nome in pecas:
                o = objeto(nome, juntar(nome, pecas[nome]))
                z.assar(o, detalhe[nome], tamanho, folga)
                prontos.append(o)
        fogo = objeto("Fogo", juntar("Fogo", pecas["Fogo"]))
        fogo.data.materials.append(bpy.data.materials["brasa"])
        prontos.append(fogo)
    for o in bpy.data.objects:
        o.hide_render = o not in prontos
        o.select_set(o in prontos)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_apply=True, export_animations=False, export_tangents=True,
                              export_vertex_color="MATERIAL", export_cameras=False, export_lights=False)
    contas = {o.name: sum(len(q.vertices) - 2 for q in o.data.polygons) for o in prontos}
    print("LEVE", qual, contas, sum(contas.values()), f"{os.path.getsize(caminho) / 1e6:.1f} MB")


# ---- Fotos ----

def fotografar(qual, pasta, saida):
    cena, armadura, corpo, metal, camera, texto, foto = e.estudio(saida[:-4])
    texto.hide_render = True
    for luz in sorted((q.data for q in cena.objects if q.type == "LIGHT"), key=lambda l: -l.energy)[1:]:
        luz.use_shadow = False
    z.chao(cena)
    camera.data.type = "PERSP"
    simplificar()
    o = Leve(metal)
    montar, de, para, lente, vizinho = fu.FORNALHAS[qual]
    montar(o)

    def importar(nome):
        bpy.ops.import_scene.gltf(filepath=os.path.join(pasta, nome + ".glb"))
        return {q.name.split(".")[0]: q for q in bpy.context.selected_objects if q.type == "MESH"}
    barras = importar("barra")
    for q in barras.values():
        q.hide_render = True
    triangulos = 0
    for q in list(o.a.feitos):
        if q.type != "MESH":
            continue
        n = nome_de(q)
        if grupo(q) is not None or not q.data.polygons:
            q.hide_render = True
        elif n.startswith(("ferro", "cobre")):
            q.data = barras["Barra" + n[:5].capitalize()].data
            triangulos += len(q.data.loop_triangles) or len(q.data.polygons)
    pecas = importar("fundicao" if qual.startswith("completa") else qual)
    for nome, q in pecas.items():
        triangulos += len(q.data.polygons)
        if nome == "Fogo":
            q.data.materials.clear()
            q.data.materials.append(bpy.data.materials["brasa"])
            if "Cor" not in q.data.color_attributes:
                q.data.color_attributes[0].name = "Cor"
        elif nome == "Metal":
            pele = next(k for k in q.active_material.node_tree.nodes if k.type == "BSDF_PRINCIPLED")
            q.active_material.node_tree.links.new(pele.inputs["Base Color"].links[0].from_socket, pele.inputs["Emission Color"])
            pele.inputs["Emission Strength"].default_value = .55
        elif nome == "Estoque":
            # O estoque a 70%, como na foto da detalhada.
            bm = bmesh.new()
            bm.from_mesh(q.data)
            alto = max((q.matrix_world @ v.co).z for v in bm.verts)
            inv = q.matrix_world.inverted()
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=inv @ Vector((0, 0, alto * .78)), plane_no=(inv.to_3x3() @ Vector((0, 0, 1))).normalized(), clear_outer=True)
            bm.to_mesh(q.data)
            bm.free()
    if vizinho:
        armadura.matrix_world = f.lugar(*vizinho[:2], 0, f.giro("Z", vizinho[2])) @ Matrix.Scale(f.S, 4)
        p = g.Pose(armadura)
        g.parado(p, .1)
        p.gravar(1)
        cena.frame_set(1)
    cena.render.resolution_x, cena.render.resolution_y, camera.data.lens = 1500 if qual.startswith("completa") else 1300, 1000, lente
    e.olhar(camera, de, para)
    e.salvar(foto(), saida)
    print("FOTO", qual, "com barras:", triangulos, "triângulos")


if __name__ == "__main__":
    modo, *resto = sys.argv[sys.argv.index("--") + 1:]
    exportar(*resto) if modo == "modelo" else fotografar(*resto)
