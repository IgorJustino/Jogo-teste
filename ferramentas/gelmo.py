"""Cria o Gelmo no Blender: malha, esqueleto e animações. Modelo original, feito só por este script.

Uso, na raiz do projeto:
  blender --background --factory-startup --python ferramentas/gelmo.py -- godot/modelos/gelmo.glb [imagens.png] [gelmo.blend]

Segue docs/visao.md e docs/identidade-forja-de-cristal.md: 1,5 bloco de altura, 0,9 de largura com os braços,
até 4.000 triângulos. No Blender, Z é para cima e o Gelmo olha para +Y; no jogo, vira -Z.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

QUADROS_POR_SEGUNDO = 60
PELE, PALPEBRA, BARBA, CRISTAL = "e07c36", "b8562a", "5f8040", "ff9a2e"
PEDRA, PEDRA_ESCURA, PUNHO = "96979b", "85868c", "787a81"
METAL, REBITE = "4f535b", "b9bcc2"
CHAPA = "7b7f87"
OLHO, MADEIRA = "17130f", "7a5638"

# nome: (pai, cabeça, ponta). Os que terminam em _d são espelhados para _e.
OSSOS = {
    "raiz": (None, (0, 0, 0), (0, 0, 0.12)),
    "quadril": ("raiz", (0, 0, 0.36), (0, 0, 0.5)),
    "barriga": ("quadril", (0, 0, 0.5), (0, 0, 0.7)),
    "peito": ("barriga", (0, 0, 0.7), (0, 0, 0.9)),
    "pescoco": ("peito", (0, 0, 0.9), (0, 0, 0.97)),
    "cabeca": ("pescoco", (0, 0, 0.97), (0, 0, 1.42)),
    "barba": ("cabeca", (0, 0.23, 1.02), (0, 0.29, 0.92)),
    "barba_ponta": ("barba", (0, 0.29, 0.92), (0, 0.3, 0.78)),
    "carga": ("peito", (0, 0.53, 0.6), (0, 0.53, 0.7)),
    "sobrancelha_d": ("cabeca", (0.04, 0.27, 1.23), (0.2, 0.2, 1.22)),
    "barba_d": ("cabeca", (0.13, 0.2, 1.02), (0.17, 0.24, 0.86)),
    "ombro_d": ("peito", (0.12, 0, 0.82), (0.285, -0.005, 0.795)),
    "braco_d": ("ombro_d", (0.285, -0.005, 0.795), (0.365, 0, 0.66)),
    "antebraco_d": ("braco_d", (0.365, 0, 0.66), (0.375, 0.02, 0.52)),
    "mao_d": ("antebraco_d", (0.375, 0.02, 0.52), (0.375, 0.03, 0.44)),
    "dedos_d": ("mao_d", (0.375, 0.03, 0.44), (0.375, 0.035, 0.38)),
    "pontas_d": ("dedos_d", (0.375, 0.035, 0.38), (0.375, 0.04, 0.32)),
    "polegar_d": ("mao_d", (0.365, 0.09, 0.485), (0.355, 0.16, 0.425)),
    "coxa_d": ("quadril", (0.13, 0, 0.36), (0.135, 0, 0.22)),
    "canela_d": ("coxa_d", (0.135, 0, 0.22), (0.14, 0, 0.09)),
    "pe_d": ("canela_d", (0.14, 0, 0.09), (0.14, 0.15, 0.05)),
}


def linear(hexa):
    cor = [int(hexa[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return np.array([c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in cor])


def tom(hexa, claro):
    """Mais claro (até 1) ou mais escuro (até -1) que a cor base."""
    cor = linear(hexa)
    return cor * (1 + claro) if claro < 0 else cor + (1 - cor) * claro


# ---- Malha ----

class Parte:
    """Junta pedaços de malha com cor por vértice e os ossos que podem mover cada pedaço."""

    def __init__(self, nome):
        self.nome, self.pontos, self.faces, self.suaves, self.cores, self.ossos = nome, [], [], [], [], []

    def juntar(self, bm, hexa, ossos, suave=True, contraste=0.22):
        bm.normal_update()
        base = len(self.pontos)
        bm.verts.ensure_lookup_table()
        for v in bm.verts:
            self.pontos.append(v.co.copy())
            self.ossos.append(ossos)
        for f in bm.faces:
            self.faces.append([base + v.index for v in f.verts])
            self.suaves.append(suave)
            for v in f.verts:
                # Luz pintada: claro em cima, escuro embaixo, em quatro tons nas partes facetadas.
                altura = (v.normal if suave else f.normal).z
                if not suave:
                    altura = round(altura * 1.5) / 1.5
                perto_do_chao = 0.72 + 0.28 * min(1, max(0, v.co.z / 0.9))
                self.cores.append(tom(hexa, altura * contraste - contraste * 0.35) * (perto_do_chao if contraste else 1))
        bm.free()

    def triangulos(self):
        return sum(len(f) - 2 for f in self.faces)


def bola(centro, raio, divisoes=2, tremor=0.0, corte=None):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=divisoes, radius=1)
    raio = Vector(raio if hasattr(raio, "__len__") else (raio,) * 3)
    for v in bm.verts:
        fator = 1 + random.uniform(-tremor, tremor)
        v.co = Vector((v.co.x * raio.x, v.co.y * raio.y, v.co.z * raio.z)) * fator + Vector(centro)
    if corte is not None:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, corte), plane_no=(0, 0, 1), clear_inner=True)
    return bm


def tubo(pontos, raios, lados=8):
    """Tubo por vários pontos, fechado nas pontas. Os anéis deixam a dobra do cotovelo macia."""
    bm = bmesh.new()
    pontos = [Vector(p) for p in pontos]
    aneis = []
    for i, (p, r) in enumerate(zip(pontos, raios)):
        eixo = (pontos[min(i + 1, len(pontos) - 1)] - pontos[max(i - 1, 0)]).normalized()
        u = eixo.cross(Vector((0, 1, 0)) if abs(eixo.y) < 0.9 else Vector((1, 0, 0))).normalized()
        w = eixo.cross(u)
        aneis.append([bm.verts.new(p + (u * math.cos(a) + w * math.sin(a)) * r) for a in (k * math.tau / lados for k in range(lados))])
    for a, b in zip(aneis, aneis[1:]):
        for k in range(lados):
            bm.faces.new((a[k], a[(k + 1) % lados], b[(k + 1) % lados], b[k]))
    bm.faces.new(aneis[0][::-1])
    bm.faces.new(aneis[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def caixa(centro, tamanho):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        v.co = Vector(a * b for a, b in zip(v.co, tamanho)) + Vector(centro)
    return bm


def loft(aneis, lados=24):
    """Corpo por anéis horizontais (y, z, largura, fundo), alisados entre si."""
    aneis = [np.array(a, float) for a in aneis]
    linhas, n = [], len(aneis)
    for i in range(n - 1):
        a, b, c, d = aneis[max(i - 1, 0)], aneis[i], aneis[i + 1], aneis[min(i + 2, n - 1)]
        for k in range(4):
            u = k / 4
            linhas.append(0.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3))
    linhas.append(aneis[-1])
    bm = bmesh.new()
    voltas = [[bm.verts.new((math.sin(f) * w, y + math.cos(f) * p, z)) for f in (k * math.tau / lados for k in range(lados))] for y, z, w, p in linhas]
    for a, b in zip(voltas, voltas[1:]):
        for k in range(lados):
            bm.faces.new((a[k], a[(k + 1) % lados], b[(k + 1) % lados], b[k]))
    bm.faces.new(voltas[0])
    bm.faces.new(voltas[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def aro(largura, fundo, espessura, partes):
    """Cinta de metal deitada em volta da origem, com quatro lados."""
    bm = bmesh.new()
    voltas = []
    for f in (k * math.tau / partes for k in range(partes)):
        fora = Vector((math.sin(f) * fundo, math.cos(f) * largura, 0)).normalized()
        voltas.append([bm.verts.new(Vector((math.sin(f) * largura, math.cos(f) * fundo, z * espessura)) + fora * x * espessura * 0.45) for x, z in ((-1, -1), (1, -0.8), (1, 0.8), (-1, 1))])
    for a, b in zip(voltas, voltas[1:] + voltas[:1]):
        for k in range(4):
            bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def pedra(centro, raio, semente, divisoes=2, cortes=22, fundo=(0.78, 0.94)):
    """Pedra talhada: uma bola achatada por planos sorteados, que viram facetas grandes."""
    sorte = random.Random(semente)
    bm = bola((0, 0, 0), 1, divisoes)
    for _ in range(cortes):
        n = Vector((sorte.gauss(0, 1), sorte.gauss(0, 1), sorte.gauss(0, 1))).normalized()
        d = sorte.uniform(*fundo)
        for v in bm.verts:
            v.co -= n * max(0, v.co.dot(n) - d)
    bm.transform(Matrix.Translation(centro) @ Matrix.Diagonal((*raio, 1)))
    return bm


def aparar(bm, ponto, normal):
    """Corta o que está atrás do plano e tampa o buraco."""
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=ponto, plane_no=normal, clear_inner=True)
    bmesh.ops.holes_fill(bm, edges=[a for a in bm.edges if a.is_boundary])
    return bm


def lasca(base, altura, raio):
    """Cristal de cinco lados, em pé, com ponta."""
    bm = bmesh.new()
    voltas = [[bm.verts.new(Vector(base) + Vector((math.sin(a) * raio * r, math.cos(a) * raio * r, z))) for a in (k * math.tau / 5 for k in range(5))] for r, z in ((0.8, 0), (1, altura * 0.62))]
    topo = bm.verts.new(Vector(base) + Vector((raio * 0.2, 0, altura)))
    for k in range(5):
        bm.faces.new((voltas[0][k], voltas[0][(k + 1) % 5], voltas[1][(k + 1) % 5], voltas[1][k]))
        bm.faces.new((voltas[1][k], voltas[1][(k + 1) % 5], topo))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def fundir(pedacos, alvo, voxel=0.022, alisar=10):
    """Une os volumes numa pele só, como gelatina, e reduz até perto do total de triângulos."""
    malha = bpy.data.meshes.new("fusao")
    junto = bmesh.new()
    for bm in pedacos:
        tmp = bpy.data.meshes.new("tmp")
        bm.to_mesh(tmp)
        bm.free()
        junto.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    junto.to_mesh(malha)
    junto.free()
    obj = bpy.data.objects.new("fusao", malha)
    bpy.context.collection.objects.link(obj)
    refaz = obj.modifiers.new("refaz", "REMESH")
    refaz.mode, refaz.voxel_size = "VOXEL", voxel
    alisa = obj.modifiers.new("alisa", "SMOOTH")
    alisa.factor, alisa.iterations = 0.6, alisar
    total = sum(len(p.vertices) - 2 for p in obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.polygons)
    reduz = obj.modifiers.new("reduz", "DECIMATE")
    reduz.ratio = min(1, alvo / total)
    reduz.use_symmetry, reduz.symmetry_axis = True, "X"
    pronto = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bm = bmesh.new()
    bm.from_mesh(pronto)
    bpy.data.objects.remove(obj)
    return bm


def espelhar(p, lado):
    return (p[0] * lado, p[1], p[2])


# Anéis (y, z, largura, fundo), de baixo para cima: o corpo de gelatina e a caldeira que ele veste.
BARRIL = [(0, 0.25, 0.15, 0.14), (0, 0.29, 0.22, 0.2), (0.005, 0.42, 0.265, 0.245), (0.005, 0.55, 0.275, 0.255), (0, 0.68, 0.255, 0.235), (0, 0.79, 0.215, 0.2), (0.01, 0.88, 0.17, 0.165), (0.02, 0.96, 0.14, 0.14)]
CALDEIRA = [(0, 0.3, 0.25, 0.235), (0.005, 0.38, 0.287, 0.272), (0.005, 0.47, 0.304, 0.289), (0.005, 0.56, 0.308, 0.293), (0.005, 0.65, 0.302, 0.287), (0.005, 0.73, 0.29, 0.273), (0.005, 0.81, 0.267, 0.252), (0.008, 0.88, 0.228, 0.222), (0.01, 0.925, 0.19, 0.19)]
# Furo do braço, visto de lado: centro (y, z) e raio.
FURO, RAIO_FURO = (-0.005, 0.785), 0.1
CABECA, RAIO_CABECA = Vector((0, 0.045, 1.13)), Vector((0.232, 0.22, 0.225))
OLHO_LUGAR, OLHO_RAIO, JANELA = (0.097, 1.155), Vector((0.037, 0.024, 0.048)), 0.55
TRONCO = ["quadril", "barriga", "peito"]


def na_caldeira(z):
    """(y, largura, fundo) da caldeira numa altura."""
    return tuple(float(np.interp(z, [a[1] for a in CALDEIRA], [a[k] for a in CALDEIRA])) for k in (0, 2, 3))


def lado_da_caldeira(y, z, folga=0.0):
    """Ponto da chapa no lado direito, visto em (y, z)."""
    meio, largura, fundo = na_caldeira(z)
    return Vector((largura * math.sqrt(max(0, 1 - ((y - meio) / fundo) ** 2)) + folga, y, z))


def chapa(lados=20):
    """Chapa da caldeira, aberta em cima e embaixo, com um furo redondo para cada braço."""
    bm = bmesh.new()
    voltas = [[bm.verts.new((math.sin(f) * w, y + math.cos(f) * p, z)) for f in (k * math.tau / lados for k in range(lados))] for y, z, w, p in CALDEIRA]
    for a, b in zip(voltas, voltas[1:]):
        for k in range(lados):
            bm.faces.new((a[k], a[(k + 1) % lados], b[(k + 1) % lados], b[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    def ao_furo(p):
        return Vector((p.y - FURO[0], p.z - FURO[1]))

    dentro = [f for f in bm.faces if abs(f.calc_center_median().x) > 0.1 and ao_furo(f.calc_center_median()).length < RAIO_FURO]
    borda = {v for f in dentro for v in f.verts if any(g not in dentro for g in v.link_faces)}
    bmesh.ops.delete(bm, geom=dentro, context="FACES")
    # A borda recortada vira um círculo, que o anel do furo cobre.
    for v in borda:
        d = ao_furo(v.co).normalized() * RAIO_FURO
        p = lado_da_caldeira(FURO[0] + d.x, FURO[1] + d.y)
        v.co = Vector((math.copysign(p.x, v.co.x), p.y, p.z))
    return bm


def anel_do_furo(lado, partes=12):
    """Moldura do furo, que acompanha a curva da chapa."""
    bm = bmesh.new()
    voltas = []
    for f in (k * math.tau / partes for k in range(partes)):
        voltas.append([bm.verts.new(espelhar(lado_da_caldeira(FURO[0] + math.cos(f) * RAIO_FURO * r, FURO[1] + math.sin(f) * RAIO_FURO * r, folga), lado)) for r, folga in ((0.9, -0.02), (0.92, 0.018), (1.13, 0.016), (1.18, -0.012))])
    for a, b in zip(voltas, voltas[1:] + voltas[:1]):
        for k in range(3):
            bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if sum(f.normal.x * lado for f in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    return bm


def no_rosto(x, z, folga=0.0):
    """Ponto da frente da cabeça visto em (x, z)."""
    d = Vector(((x - CABECA.x) / RAIO_CABECA.x, 0, (z - CABECA.z) / RAIO_CABECA.z))
    return Vector((x, CABECA.y + RAIO_CABECA.y * math.sqrt(max(0, 1 - d.length_squared)) + folga, z))


def modelar():
    random.seed(7)
    corpo, solido, olhos, faixa, cristal, martelo = (Parte(n) for n in ("Corpo", "Solido", "Olhos", "Faixa", "Cristal", "Martelo"))
    lados = ((1, "_d"), (-1, "_e"))

    # Tronco, cabeça, nariz e pernas numa pele só.
    volumes = [loft(BARRIL), bola(CABECA, RAIO_CABECA, 3), bola((0, 0.255, 1.095), (0.072, 0.068, 0.06), 3)]
    for lado, _ in lados:
        volumes += [tubo([(0.125 * lado, 0, 0.4), (0.135 * lado, 0, 0.22), (0.14 * lado, 0, 0.07)], [0.12, 0.112, 0.105], 12),
                    bola((0.14 * lado, 0.045, 0.075), (0.105, 0.155, 0.075), 3)]
    pele = fundir(volumes, 975)
    # O que a caldeira esconde não precisa existir.
    escondido = [f for f in pele.faces if all(0.38 < v.co.z < 0.67 for v in f.verts)]
    bmesh.ops.delete(pele, geom=escondido, context="FACES")
    corpo.juntar(pele, PELE, TRONCO + ["pescoco", "cabeca"] + [o + s for o in ("coxa", "canela", "pe") for _, s in lados])

    # Barba, bigode e sobrancelhas. A barba para acima da janela, para o cristal aparecer.
    fios = []
    for x, comprimento, y in ((0, 0.31, 0.2), (-0.09, 0.285, 0.18), (0.09, 0.285, 0.18), (-0.17, 0.23, 0.13), (0.17, 0.23, 0.13)):
        y, z = y + CABECA.y, CABECA.z - 0.08
        fios.append(tubo([(x * 0.85, y - 0.07, z), (x * 1.2, y + 0.02, z - comprimento * 0.35), (x * 1.15, y + 0.03, z - comprimento * 0.7), (x * 0.9, y + 0.045, z - comprimento)], [0.088, 0.098, 0.076, 0.026], 10))
    for lado, _ in lados:
        fios.append(tubo([espelhar(p, lado) for p in ((0.015, 0.29, 1.035), (0.1, 0.29, 1.015), (0.185, 0.235, 1.01), (0.25, 0.19, 1.055))], [0.045, 0.054, 0.042, 0.014], 10))
    corpo.juntar(fundir(fios, 430, 0.016, 4), BARBA, ["barba", "barba_ponta", "cabeca", "barba_d", "barba_e"])
    for lado, s in lados:
        corpo.juntar(tubo([espelhar(p, lado) for p in ((0.025, 0.268, 1.2), (0.09, 0.272, 1.225), (0.165, 0.222, 1.215), (0.222, 0.165, 1.17))], [0.03, 0.04, 0.034, 0.012], 7), BARBA, ["sobrancelha" + s])
        # Braço, e mão de luva: os dedos são uma peça só e o polegar fecha contra ela.
        corpo.juntar(tubo([espelhar(p, lado) for p in ((0.15, 0, 0.8), (0.25, -0.005, 0.8), (0.325, -0.004, 0.755), (0.363, 0, 0.66), (0.371, 0.01, 0.59), (0.375, 0.02, 0.52))],
                          [0.07, 0.08, 0.08, 0.074, 0.07, 0.066]), PELE, ["ombro" + s, "braco" + s, "antebraco" + s, "mao" + s])
        dedos = tubo([(0, 0.03, 0.5), (0, 0.032, 0.44), (0, 0.035, 0.38), (0, 0.04, 0.335)], [0.043, 0.045, 0.043, 0.034], 10)
        for v in dedos.verts:
            v.co.y = 0.032 + (v.co.y - 0.032) * 1.75
        polegar = tubo([(0, 0.075, 0.5), (-0.012, 0.13, 0.465), (-0.018, 0.158, 0.42)], [0.036, 0.034, 0.028], 8)
        mao = fundir([bola((0, 0.028, 0.485), (0.058, 0.082, 0.072), 3), dedos, polegar], 210, 0.012, 3)
        for v in mao.verts:
            v.co.x = (v.co.x + 0.375) * lado
        if lado < 0:
            bmesh.ops.reverse_faces(mao, faces=mao.faces)
        corpo.juntar(mao, PELE, ["mao" + s, "dedos" + s, "pontas" + s, "polegar" + s])
        # Punhos: malha separada, para o jogo poder trocar a cor conforme a função.
        faixa.juntar(tubo([espelhar(p, lado) for p in ((0.368, 0.004, 0.63), (0.373, 0.014, 0.58), (0.375, 0.02, 0.535))], [0.082, 0.09, 0.086], 10), PUNHO, ["antebraco" + s])
        solido.juntar(pedra((0.14 * lado, 0.125, 0.071), (0.108, 0.1, 0.074), 70 + lado, 1, 0), PEDRA_ESCURA, ["pe" + s], False)

    # Gorro de pedra, mais baixo na nuca, e a crista.
    gorro = aparar(pedra((0, 0.012, 1.19), (0.283, 0.275, 0.262), 41, 2, 26, (0.8, 0.94)), (0, 0.012, 1.2), (0, -0.28, 1))
    solido.juntar(gorro, PEDRA, ["cabeca"], False)
    solido.juntar(pedra((0, 0.0, 1.415), (0.075, 0.19, 0.062), 44, 1, 8, (0.88, 0.98)), PEDRA_ESCURA, ["cabeca"], False)

    # Caldeira de metal, com um anel em cada furo, e os aros com rebites.
    solido.juntar(chapa(), CHAPA, TRONCO, True, 0.16)
    for lado, _ in lados:
        solido.juntar(anel_do_furo(lado), METAL, TRONCO, False)

    def rebite(ponto, ossos):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.013)
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(50), verts=bm.verts, edges=bm.edges)
        bm.transform(Matrix.Translation(ponto))
        solido.juntar(bm, REBITE, ossos, False, 0.12)

    for z in (0.33, 0.915):
        y, largura, fundo = na_caldeira(z)
        cinta = aro(largura + 0.012, fundo + 0.012, 0.03, 20)
        cinta.transform(Matrix.Translation((0, y, z)))
        solido.juntar(cinta, METAL, TRONCO, False)
        for k in range(8):
            a = (k + 0.5) * math.tau / 8
            rebite((math.sin(a) * (largura + 0.027), y + math.cos(a) * (fundo + 0.027), z), TRONCO)

    # Janela com o cristal, de pé na frente da caldeira.
    y, _, fundo = na_caldeira(JANELA)
    frente = Matrix.Translation((0, y + fundo, JANELA)) @ Matrix.Rotation(math.radians(-90), 4, "X")
    moldura = aro(0.107, 0.107, 0.036, 16)
    moldura.transform(frente)
    solido.juntar(moldura, METAL, TRONCO, False)
    fundo_escuro = bmesh.new()
    bmesh.ops.create_circle(fundo_escuro, cap_ends=True, segments=12, radius=0.104)
    fundo_escuro.transform(frente @ Matrix.Translation((0, 0, 0.014)))
    if sum(f.normal.y for f in fundo_escuro.faces) < 0:
        bmesh.ops.reverse_faces(fundo_escuro, faces=fundo_escuro.faces)
    solido.juntar(fundo_escuro, "241a14", TRONCO, False, 0)
    for x, altura, raio in ((0, 0.165, 0.038), (-0.047, 0.108, 0.026), (0.049, 0.122, 0.027)):
        cristal.juntar(lasca((x, y + fundo + 0.022, JANELA - 0.085), altura, raio), "ffffff", TRONCO, False)

    # Cano da caldeira, nas costas.
    solido.juntar(tubo([(0.12, -0.2, 0.62), (0.13, -0.285, 0.68), (0.13, -0.3, 0.76), (0.13, -0.3, 0.98)], [0.04] * 4, 7), METAL, ["barriga", "peito"], False)
    bocal = aro(0.045, 0.045, 0.026, 8)
    bocal.transform(Matrix.Translation((0.13, -0.3, 0.975)))
    solido.juntar(bocal, REBITE, ["peito"], False)

    # Olhos com ponto de luz e pálpebra pesada. Malha separada, porque piscam.
    for lado, _ in lados:
        x, z = OLHO_LUGAR
        lugar = no_rosto(x * lado, z, -0.006)
        olhos.juntar(aparar(bola(lugar, OLHO_RAIO, 2), lugar - Vector((0, 0.004, 0)), (0, 1, 0)), OLHO, ["cabeca"], contraste=0)
        luz = bola(lugar + Vector((0.012, OLHO_RAIO.y * 0.86, 0.004)), (0.01, 0.005, 0.011), 1)
        LUZES.append((len(olhos.pontos), len(olhos.pontos) + len(luz.verts), lugar))
        olhos.juntar(luz, "ffffff", ["cabeca"], contraste=0)
        capa = aparar(bola(lugar, OLHO_RAIO * 1.17, 2), lugar - Vector((0, 0.004, 0)), (0, 1, 0))
        bmesh.ops.bisect_plane(capa, geom=capa.verts[:] + capa.edges[:] + capa.faces[:], plane_co=lugar + Vector((0, 0, OLHO_RAIO.z * 0.45)), plane_no=(0.22 * lado, 0, 1), clear_inner=True)
        PALPEBRAS.append((len(olhos.pontos), len(olhos.pontos) + len(capa.verts), lugar))
        olhos.juntar(capa, PALPEBRA, ["cabeca"], contraste=0.12)

    # Martelo na mão direita; o jogo só o mostra em trabalhos de bater.
    martelo.juntar(tubo([(0.335, -0.1, 0.415), (0.335, 0.38, 0.415)], [0.02, 0.024], 6), MADEIRA, ["mao_d"])
    martelo.juntar(caixa((0.335, 0.38, 0.415), (0.105, 0.12, 0.24)), "8f969e", ["mao_d"], False)
    return corpo, solido, olhos, faixa, cristal, martelo


# Pontos de cada pálpebra na malha dos olhos: (primeiro, último, centro do olho).
PALPEBRAS = []
# O mesmo para o ponto de luz de cada olho.
LUZES = []


def suave(valor, de, ate):
    """De 0 a 1 conforme o valor vai de um limite ao outro."""
    f = min(1, max(0, (valor - de) / (ate - de)))
    return f * f * (3 - 2 * f)


def distancia_ao_osso(p, osso):
    a, b = osso.head_local, osso.tail_local
    t = max(0, min(1, (p - a).dot(b - a) / (b - a).length_squared))
    return (p - (a + (b - a) * t)).length


def criar_objeto(parte, armadura, material):
    malha = bpy.data.meshes.new(parte.nome)
    malha.from_pydata(parte.pontos, [], parte.faces)
    malha.polygons.foreach_set("use_smooth", parte.suaves)
    cores = malha.color_attributes.new("Cor", "FLOAT_COLOR", "CORNER")
    cores.data.foreach_set("color", np.hstack([np.clip(np.array(parte.cores), 0, 1), np.ones((len(parte.cores), 1))]).ravel())
    malha.materials.append(material)
    obj = bpy.data.objects.new(parte.nome, malha)
    bpy.context.collection.objects.link(obj)
    obj.parent = armadura
    obj.modifiers.new("Esqueleto", "ARMATURE").object = armadura
    grupos = {}
    for i, (p, permitidos) in enumerate(zip(parte.pontos, parte.ossos)):
        pesos = {n: 1 / (distancia_ao_osso(p, armadura.data.bones[n]) + 0.02) ** 4 for n in permitidos}
        # As pernas não puxam o lado oposto do corpo.
        for n in pesos:
            if n[-2:] in ("_d", "_e") and len(permitidos) > 4 and p.x * (1 if n.endswith("_d") else -1) < 0:
                pesos[n] = 0
        if "quadril" in permitidos and len(permitidos) > 4:
            # O barril fica firme: as pernas só puxam embaixo, e a cabeça só em cima.
            for n in pesos:
                if n[:-2] in ("coxa", "canela", "pe"):
                    pesos[n] *= suave(p.z, 0.36, 0.24)
                elif n in ("pescoco", "cabeca"):
                    pesos[n] *= suave(p.z, 0.8, 0.95)
                else:
                    pesos[n] *= suave(p.z, 1.08, 0.95)
        maiores = sorted(pesos.items(), key=lambda x: -x[1])[:4]
        soma = sum(w for _, w in maiores)
        for n, w in maiores:
            if w / soma > 0.01:
                grupos.setdefault(n, obj.vertex_groups.new(name=n) if n not in grupos else grupos[n]).add([i], w / soma, "REPLACE")
    return obj


def criar_material(nome, alfa=1.0, emissao=None):
    material = bpy.data.materials.new(nome)
    material.use_nodes = True
    nos, liga = material.node_tree.nodes, material.node_tree.links.new
    pele = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
    cor = nos.new("ShaderNodeVertexColor")
    cor.layer_name = "Cor"
    liga(cor.outputs["Color"], pele.inputs["Base Color"])
    pele.inputs["Roughness"].default_value = 0.3 if alfa < 1 else 0.7
    pele.inputs["Alpha"].default_value = alfa
    if emissao:
        pele.inputs["Emission Color"].default_value = (*linear(emissao), 1)
        pele.inputs["Emission Strength"].default_value = 0.45
    return material


def ensinar_a_piscar(olhos):
    """Forma "piscar": a pálpebra desce sobre o olho. O jogo mistura de 0 a 1, em qualquer animação."""
    olhos.shape_key_add(name="Base")
    fechado = olhos.shape_key_add(name="piscar")
    raio = OLHO_RAIO * 1.17
    for primeiro, ultimo, centro in PALPEBRAS:
        pontos = [fechado.data[i] for i in range(primeiro, ultimo)]
        for ponto in pontos:
            x, _, z = ponto.co - centro
            limite = raio.z * math.sqrt(max(0, 1 - (x / raio.x) ** 2))
            borda = min(OLHO_RAIO.z * 0.45 - 0.22 * x * math.copysign(1, centro.x), limite)
            parte = 1 if limite - borda < 1e-5 else max(0, min(1, (z - borda) / (limite - borda)))
            z = -0.92 * limite + parte * 1.92 * limite
            ponto.co = centro + Vector((x, raio.y * math.sqrt(max(0, 1 - (x / raio.x) ** 2 - (z / raio.z) ** 2)) + 0.002, z))
    # O ponto de luz recua para dentro do olho, para não atravessar a pálpebra.
    for primeiro, ultimo, centro in LUZES:
        for i in range(primeiro, ultimo):
            fechado.data[i].co = centro
    fechado.value = 0


# ---- Esqueleto e animação ----

def criar_esqueleto():
    armadura = bpy.data.objects.new("Esqueleto", bpy.data.armatures.new("Esqueleto"))
    bpy.context.collection.objects.link(armadura)
    bpy.context.view_layer.objects.active = armadura
    bpy.ops.object.mode_set(mode="EDIT")
    ossos = dict(OSSOS)
    for nome, (pai, a, b) in OSSOS.items():
        if nome.endswith("_d"):
            ossos[nome[:-2] + "_e"] = (pai[:-2] + "_e" if pai.endswith("_d") else pai, espelhar(a, -1), espelhar(b, -1))
    for nome, (pai, a, b) in ossos.items():
        osso = armadura.data.edit_bones.new(nome)
        osso.head, osso.tail = a, b
        if pai:
            osso.parent = armadura.data.edit_bones[pai]
    bpy.ops.object.mode_set(mode="OBJECT")
    for osso in armadura.pose.bones:
        osso.rotation_mode = "QUATERNION"
    return armadura


class Pose:
    """Giros em graus nos eixos do modelo: X positivo leva para a frente o que pende e para trás o que está em pé."""

    def __init__(self, armadura):
        self.armadura, self.mudancas, self.giros = armadura, {}, {}

    def girar(self, osso, x=0, y=0, z=0):
        atual = self.mudancas.setdefault(osso, [[0, 0, 0], [0, 0, 0], [1, 1, 1]])
        atual[0] = [a + b for a, b in zip(atual[0], (x, y, z))]

    def mover(self, osso, x=0, y=0, z=0):
        self.mudancas.setdefault(osso, [[0, 0, 0], [0, 0, 0], [1, 1, 1]])[1] = [x, y, z]

    def esticar(self, osso, altura):
        """Muda a altura sem mudar o volume, como gelatina."""
        largura = 1 / math.sqrt(altura)
        self.mudancas.setdefault(osso, [[0, 0, 0], [0, 0, 0], [1, 1, 1]])[2] = [largura, altura, largura]

    def matriz(self, osso):
        if osso in self.giros:
            return self.giros[osso]
        x, y, z = (math.radians(g) for g in self.mudancas.get(osso, [[0, 0, 0]])[0])
        return Matrix.Rotation(z, 3, "Z") @ Matrix.Rotation(y, 3, "Y") @ Matrix.Rotation(x, 3, "X")

    def apoiar(self, pes):
        """Dobra as pernas para cada pé chegar ao seu lugar. Se um pé de apoio não alcança o chão, o corpo desce.
        Cada pé: (lado, abertura, frente, altura, inclinação, no chão). Inclinação positiva levanta a ponta."""
        ossos = self.armadura.data.bones
        quadril = self.matriz("quadril")
        centro = ossos["quadril"].head_local
        self.mover("quadril", *self.mudancas.get("quadril", [0, [0, 0, 0]])[1])
        lugar = self.mudancas["quadril"][1]
        alvos = []
        for lado, abertura, frente, altura, inclina, no_chao in pes:
            s = "_d" if lado > 0 else "_e"
            coxa, canela = ossos["coxa" + s], ossos["canela" + s]
            # Com a ponta para baixo gira sobre a ponta; com ela para cima, sobre o calcanhar.
            eixo = Vector((0, 0.15 if inclina < 0 else -0.07, 0))
            giro_pe = Matrix.Rotation(math.radians(inclina), 3, "X")
            tornozelo = Vector((lado * abertura, frente, altura)) + eixo + giro_pe @ (Vector((0, 0, canela.tail_local.z)) - eixo)
            alvos.append((s, coxa, canela, tornozelo, giro_pe, no_chao))
        alcance = 0.996

        def articulacao(coxa):
            return centro + Vector(lugar) + quadril @ (coxa.head_local - centro)

        for _, coxa, canela, tornozelo, _, no_chao in alvos:
            while no_chao and (articulacao(coxa) - tornozelo).length > (coxa.length + canela.length) * alcance:
                lugar[2] -= 0.0005
        for s, coxa, canela, tornozelo, giro_pe, _ in alvos:
            h = articulacao(coxa)
            linha = tornozelo - h
            d = min(linha.length, (coxa.length + canela.length) * alcance)
            rumo = linha.normalized()
            frente = (Vector((0, 1, 0)) - rumo * rumo.y).normalized()
            a = (coxa.length ** 2 - canela.length ** 2 + d * d) / (2 * d)
            joelho = h + rumo * a + frente * math.sqrt(max(0, coxa.length ** 2 - a * a))
            giro_coxa = (coxa.tail_local - coxa.head_local).rotation_difference(joelho - h).to_matrix()
            giro_canela = (canela.tail_local - canela.head_local).rotation_difference(h + rumo * d - joelho).to_matrix()
            self.giros["coxa" + s] = quadril.inverted() @ giro_coxa
            self.giros["canela" + s] = giro_coxa.inverted() @ giro_canela
            self.giros["pe" + s] = giro_canela.inverted() @ giro_pe

    def gravar(self, quadro):
        for osso in self.armadura.pose.bones:
            _, lugar, escala = self.mudancas.get(osso.name, ([0, 0, 0], [0, 0, 0], [1, 1, 1]))
            repouso = osso.bone.matrix_local.to_3x3()
            osso.rotation_quaternion = (repouso.inverted() @ self.matriz(osso.name) @ repouso).to_quaternion()
            osso.location = repouso.inverted() @ Vector(lugar)
            osso.scale = escala
            for canal in ("rotation_quaternion", "location", "scale"):
                osso.keyframe_insert(canal, frame=quadro)


def onda(t, fase=0.0, voltas=1):
    return math.sin((t * voltas + fase) * math.tau)


def trilho(t, *pontos):
    """Interpola suavemente entre (tempo, valor)."""
    for (ta, a), (tb, b) in zip(pontos, pontos[1:]):
        if ta <= t <= tb:
            f = (t - ta) / (tb - ta)
            return a + (b - a) * (f * f * (3 - 2 * f))
    return pontos[-1][1]


def fechar_mao(p, lado, quanto):
    """0 é a mão aberta, 1 é o punho. Os dedos dobram em duas juntas e o polegar vem por cima."""
    s = "_d" if lado > 0 else "_e"
    p.girar("dedos" + s, y=lado * 72 * quanto)
    p.girar("pontas" + s, y=lado * 88 * quanto)
    p.girar("polegar" + s, z=lado * 62 * quanto, x=-18 * quanto)


def balancar_barba(p, frente, lado):
    p.girar("barba", x=frente, y=lado)
    p.girar("barba_ponta", x=frente * 1.4, y=lado * 1.4)
    for s in ("_d", "_e"):
        p.girar("barba" + s, x=frente * 1.2, y=lado * 1.2)


def ciclo(t, *pontos):
    """Curva suave que passa pelos pontos (tempo, valor) e se repete a cada 1. Não para em cada ponto, como o trilho."""
    t %= 1
    n = len(pontos)

    def ponto(i):
        return pontos[i % n][0] + i // n, pontos[i % n][1]

    i = max((k for k in range(-1, n) if ponto(k)[0] <= t))
    (t0, a), (t1, b), (t2, c), (t3, d) = (ponto(i + k) for k in (-1, 0, 1, 2))
    largura = t2 - t1
    f = (t - t1) / largura
    mb, mc = (c - a) / (t2 - t0) * largura, (d - b) / (t3 - t1) * largura
    return (2 * f ** 3 - 3 * f * f + 1) * b + (f ** 3 - 2 * f * f + f) * mb + (3 * f * f - 2 * f ** 3) * c + (f ** 3 - f * f) * mc


# Passo: velocidade no jogo (blocos/s), duração do ciclo, parte do ciclo com o pé no chão, onde o pé toca e quanto sobe.
PASSOS = {"andar": (2.5, 0.5, 0.35, 0.18, 0.12), "carregar": (1.8, 0.5, 0.5, 0.19, 0.06)}


def pe_no_passo(t, passo):
    """Posição do pé à frente do quadril, altura e inclinação. No apoio, recua na velocidade exata do jogo."""
    velocidade, duracao, apoio, toque, altura = passo
    fim = toque - velocidade * duracao * apoio
    t %= 1
    if t <= apoio:
        # Toca de calcanhar, assenta, e empurra com a ponta.
        s = t / apoio
        return toque + (fim - toque) * s, 0, trilho(s, (0, 14), (0.22, 0), (0.5, 0), (1, -46)), True
    s = (t - apoio) / (1 - apoio)
    m = -velocidade * duracao * (1 - apoio)
    y = (2 * s ** 3 - 3 * s * s + 1) * fim + (s ** 3 - 2 * s * s + s) * m + (3 * s * s - 2 * s ** 3) * toque + (s ** 3 - s * s) * m
    return y, altura * math.sin(math.pi * s) ** 1.3, trilho(s, (0, -46), (0.25, -58), (0.85, 18), (1, 14)), False


def passada(p, t, passo, abertura):
    pes = [(lado, abertura, *pe_no_passo(t + fase, passo)) for lado, fase in ((1, 0.0), (-1, 0.5))]
    p.apoiar(pes)


def em_pe(p, abertura=0.14, recuo=0.0):
    """Os dois pés firmes no chão; o corpo pode balançar à vontade por cima deles."""
    p.apoiar([(1, abertura, -recuo, 0, 0, True), (-1, abertura, recuo, 0, 0, True)])


def parado(p, t):
    respira = onda(t, 0, 2)
    # Passa o peso de uma perna para a outra e olha em volta sem pressa.
    peso = ciclo(t, (0, -0.4), (0.12, 1), (0.42, 0.9), (0.58, -1), (0.88, -0.9))
    olhar = ciclo(t, (0, 0), (0.18, 0), (0.26, 1), (0.42, 0.9), (0.5, -0.1), (0.68, -0.15), (0.76, -0.9), (0.9, -0.8))
    p.mover("quadril", x=0.02 * peso, z=-0.014 + 0.003 * respira)
    p.girar("quadril", y=-2.5 * peso, z=2 * peso)
    p.esticar("barriga", 1 + 0.022 * respira)
    p.girar("peito", x=1.5 * respira, y=3 * peso)
    p.girar("cabeca", x=-1.5 * onda(t, -0.05, 2) - 2 * abs(olhar), y=-2 * peso, z=20 * olhar)
    balancar_barba(p, 2.5 * onda(t, -0.1, 2), 2 * peso - 4 * olhar)
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("braco" + s, x=5 + 2 * onda(t, -0.08, 2), y=-lado * 6 + 2 * peso)
        p.girar("antebraco" + s, x=16 + 3 * onda(t, -0.12, 2))
        fechar_mao(p, lado, 0.3 + 0.08 * respira)
        p.girar("sobrancelha" + s, y=lado * 4 * abs(olhar))
    em_pe(p)


# Atrasos em relação ao corpo, em segundos: 2 e 4 quadros de 30 por segundo.
ATRASO_CABECA, ATRASO_BARBA = 2 / 30, 4 / 30


def baque(t, passo, atraso=0.0):
    """Peso do corpo a cada pisada: 1 no ponto mais baixo, -1 no mais alto. Desce rápido e sobe devagar."""
    u = (t - atraso / passo[1]) * 2 % 1
    return ciclo(u, (0, 0.1), (0.18, 1), (0.5, 0.1), (0.84, -1))


def andar(p, t):
    passo = PASSOS["andar"]
    corpo, cabeca, barba = (baque(t, passo, a) for a in (0, ATRASO_CABECA, ATRASO_BARBA))
    lateral = math.cos((t - 0.17) * math.tau)
    giro = math.cos(t * math.tau)
    giro_cabeca, giro_barba = (math.cos((t - a / passo[1]) * math.tau) for a in (ATRASO_CABECA, ATRASO_BARBA))
    p.mover("quadril", x=0.016 * lateral, y=0.012, z=0.002 - 0.038 * corpo)
    p.girar("quadril", x=-6 - 3 * corpo, y=-4 * lateral, z=9 * giro)
    p.esticar("barriga", 0.98 - 0.085 * corpo)
    p.girar("peito", x=-5 - 4 * corpo, y=5 * lateral, z=-20 * giro)
    p.girar("cabeca", x=9 - 5 * cabeca, y=-3 * lateral, z=11 * giro_cabeca)
    balancar_barba(p, -2 + 11 * barba, 5 * giro_barba)
    for lado, s, fase in ((1, "_d", 0.5), (-1, "_e", 0.0)):
        vai = ciclo(t + fase, (0.03, 1), (0.28, 0.1), (0.53, -1), (0.78, -0.1))
        atrasado = ciclo(t + fase - ATRASO_CABECA / passo[1], (0.03, 1), (0.28, 0.1), (0.53, -1), (0.78, -0.1))
        p.girar("ombro" + s, y=-lado * 5 * cabeca)
        p.girar("braco" + s, x=6 + 44 * vai, y=-lado * 13)
        p.girar("antebraco" + s, x=48 + 26 * atrasado, z=lado * 10)
        p.girar("mao" + s, x=-10 * atrasado)
        fechar_mao(p, lado, 0.75)
    passada(p, t, passo, 0.115)


def bracos_com_carga(p, pesa):
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("braco" + s, x=26 - 5 * pesa, y=-lado * 10)
        p.girar("antebraco" + s, x=62 + 2 * pesa, z=lado * 12)
        p.girar("mao" + s, x=-8)
        fechar_mao(p, lado, 0.12)


def parado_carga(p, t):
    """Parado com algo nas mãos: pés no chão, joelhos soltos e uma ajeitada na carga."""
    respira = onda(t, 0, 2)
    ajeita = ciclo(t, (0, 0), (0.5, 0), (0.56, -0.8), (0.62, 1), (0.7, -0.25), (0.78, 0))
    p.mover("quadril", y=-0.012, z=-0.026 + 0.003 * respira + 0.012 * ajeita)
    p.girar("quadril", x=4)
    p.esticar("barriga", 0.985 + 0.018 * respira + 0.03 * ajeita)
    p.girar("peito", x=6 + 1.2 * respira + 3 * ajeita)
    p.girar("cabeca", x=-6 - 1.2 * onda(t, -0.05, 2), z=7 * onda(t, 0.1))
    balancar_barba(p, 2 * onda(t, -0.1, 2) + 5 * ajeita, 2 * onda(t, 0.05))
    bracos_com_carga(p, -0.8 * ajeita - 0.2 * respira)
    em_pe(p, 0.155, 0.02)


def carregar(p, t):
    passo = PASSOS["carregar"]
    corpo, cabeca, barba = (baque(t, passo, a) for a in (0, ATRASO_CABECA, ATRASO_BARBA))
    lateral = math.cos((t - 0.22) * math.tau)
    giro = math.cos(t * math.tau)
    p.mover("quadril", x=0.026 * lateral, y=-0.012, z=-0.045 - 0.02 * corpo)
    # Inclina para trás, para equilibrar o peso na frente, e ginga largo.
    p.girar("quadril", x=2 - 2 * corpo, y=-6 * lateral, z=5 * giro)
    p.esticar("barriga", 0.965 - 0.055 * corpo)
    p.girar("peito", x=5 - 4 * corpo, y=6 * lateral, z=-6 * giro)
    p.girar("cabeca", x=-3 - 5 * cabeca, y=-2 * lateral)
    balancar_barba(p, 8 * barba, 5 * math.cos((t - ATRASO_BARBA / passo[1]) * math.tau))
    bracos_com_carga(p, cabeca)
    passada(p, t, passo, 0.13)


def talhar(p, t):
    # Em quadros de 30 por segundo, num total de 27: arma até o 11, segura 3 no alto, desce em 3, para 2 na batida e volta.
    q = t * 27
    golpe = trilho(q, (0, 0), (11, 1), (14, 1), (17, -0.06), (19, -0.06), (24, 0), (27, 0))
    batida = trilho(q, (0, 0), (15, 0), (17, 1), (19, 1), (24, 0), (27, 0))
    p.mover("quadril", y=0.03 * batida - 0.02 * golpe, z=-0.022 + 0.014 * golpe - 0.04 * batida)
    p.esticar("barriga", 1 + 0.06 * golpe - 0.1 * batida)
    p.girar("quadril", x=-5 + 5 * golpe - 6 * batida, z=-6 * golpe)
    p.girar("peito", x=-8 + 13 * golpe - 9 * batida, z=6 - 18 * golpe)
    p.girar("cabeca", x=2 - 8 * golpe + 3 * batida, z=-4 + 16 * golpe)
    balancar_barba(p, 6 * golpe + 14 * trilho(q, (0, 0), (17, 0), (20, 1), (23, -0.4), (27, 0)), 0)
    p.girar("ombro_d", y=-10 * golpe)
    p.girar("braco_d", x=48 + 82 * golpe, y=-14)
    p.girar("antebraco_d", x=38 + 34 * golpe)
    p.girar("mao_d", x=-58 + 32 * golpe)
    fechar_mao(p, 1, 1)
    # A outra mão segura a peça.
    p.girar("braco_e", x=42 - 6 * batida, y=6, z=-14)
    p.girar("antebraco_e", x=42)
    p.girar("mao_e", x=-22)
    fechar_mao(p, -1, 0.25)
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado * (10 + 6 * batida))
    em_pe(p, 0.165, 0.05)


ANIMACOES = {"parado": (parado, 5.0), "andar": (andar, PASSOS["andar"][1]), "parado_carga": (parado_carga, 3.6), "carregar": (carregar, PASSOS["carregar"][1]), "talhar": (talhar, 0.9)}


def conferir(armadura, acoes):
    """O primeiro e o último quadro têm de ser iguais. E quanto o ponto de apoio escorrega no chão durante a pisada, em blocos, já descontado o avanço do corpo."""
    def pose(quadro):
        bpy.context.scene.frame_set(quadro)
        return [osso.matrix.copy() for osso in armadura.pose.bones]

    for nome, (acao, encaixe, total) in acoes.items():
        armadura.animation_data.action, armadura.animation_data.action_slot = acao, encaixe
        diferenca = max(abs(a[i][k] - b[i][k]) for a, b in zip(pose(0), pose(total)) for i in range(4) for k in range(4))
        print(f"CICLO {nome}: {total} quadros, diferença entre o primeiro e o último {diferenca:.6f}")
    for nome, (velocidade, duracao, apoio, _, _) in PASSOS.items():
        acao, encaixe, total = acoes[nome]
        armadura.animation_data.action, armadura.animation_data.action_slot = acao, encaixe
        contato = {}
        for quadro in range(int(apoio * total) + 1):
            bpy.context.scene.frame_set(quadro)
            pe = armadura.pose.bones["pe_d"]
            sola = pe.matrix @ pe.bone.matrix_local.inverted()
            for ponta, y in (("calcanhar", -0.07), ("ponta", 0.15)):
                p = sola @ Vector((0.14, y, 0))
                if p.z < 0.004:
                    contato.setdefault(ponta, []).append(p.y + velocidade * quadro / QUADROS_POR_SEGUNDO)
        print(f"DESLIZE {nome}: " + ", ".join(f"{k} {max(v) - min(v):.4f} em {len(v)} quadros" for k, v in contato.items()))
    armadura.animation_data.action = None


def animar(armadura):
    acoes = {}
    armadura.animation_data_create()
    for nome, (funcao, segundos) in ANIMACOES.items():
        acao = bpy.data.actions.new(nome)
        armadura.animation_data.action = acao
        total = round(segundos * QUADROS_POR_SEGUNDO)
        for quadro in range(total + 1):
            pose = Pose(armadura)
            funcao(pose, quadro / total)
            pose.gravar(quadro)
        acoes[nome] = (acao, armadura.animation_data.action_slot, total)
    armadura.animation_data.action = None
    for nome, (acao, encaixe, _) in acoes.items():
        trilha = armadura.animation_data.nla_tracks.new()
        trilha.name = nome
        tira = trilha.strips.new(nome, 0, acao)
        tira.action_slot = encaixe
        trilha.mute = True
    return acoes


# ---- Saída ----

def exportar(caminho, objetos):
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in objetos:
        o.select_set(True)
    for trilha in objetos[0].animation_data.nla_tracks:
        trilha.mute = False
    os.makedirs(os.path.dirname(caminho), exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_animations=True,
                              export_animation_mode="NLA_TRACKS", export_skins=True, export_def_bones=False, export_cameras=False, export_lights=False)
    for trilha in objetos[0].animation_data.nla_tracks:
        trilha.mute = True


def fotografar(caminho, armadura, acoes, martelo):
    """Uma folha com seis momentos por linha. O andar aparece também de lado, para conferir os pés."""
    cena = bpy.context.scene
    motores = [m.identifier for m in cena.render.bl_rna.properties["engine"].enum_items]
    cena.render.engine = next(m for m in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "CYCLES") if m in motores or m == "CYCLES")
    cena.render.resolution_x, cena.render.resolution_y = 300, 340
    cena.view_settings.view_transform = "Standard"
    mundo = bpy.data.worlds.new("Ceu")
    cena.world = mundo
    mundo.use_nodes = True
    fundo = next(n for n in mundo.node_tree.nodes if n.type == "BACKGROUND")
    fundo.inputs[0].default_value = (*linear("8fa3b8"), 1)
    fundo.inputs[1].default_value = 0.75
    chao_malha = bpy.data.meshes.new("Chao")
    chao_malha.from_pydata([(-9, -9, 0), (9, -9, 0), (9, 9, 0), (-9, 9, 0)], [], [(0, 1, 2, 3)])
    chao = bpy.data.objects.new("Chao", chao_malha)
    grama = bpy.data.materials.new("Grama")
    grama.use_nodes = True
    next(n for n in grama.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (*linear("7a8b3c"), 1)
    chao_malha.materials.append(grama)
    sol = bpy.data.objects.new("Sol", bpy.data.lights.new("Sol", "SUN"))
    sol.data.energy, sol.data.color, sol.data.angle = 3.2, linear("ffd2a1"), 0.05
    sol.rotation_euler = (math.radians(-48), math.radians(28), 0)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.lens = 58
    for o in (chao, sol, camera):
        bpy.context.collection.objects.link(o)
    cena.camera = camera
    linhas = []
    vistas = {"frente": (1.75, 2.75, 1.45), "lado": (3.4, 0.05, 0.75)}
    linhas_da_folha = (("parado", "frente"), ("andar", "frente"), ("andar", "lado"), ("parado_carga", "frente"), ("carregar", "lado"), ("talhar", "frente"))
    for nome, vista in linhas_da_folha:
        acao, encaixe, total = acoes[nome]
        camera.location = vistas[vista]
        camera.rotation_euler = (Vector((0, 0.05, 0.74)) - camera.location).to_track_quat("-Z", "Y").to_euler()
        armadura.animation_data.action = acao
        armadura.animation_data.action_slot = encaixe
        martelo.hide_render = nome != "talhar"
        momentos = (0, 0.25, 0.45, 0.54, 0.61, 0.8) if nome == "talhar" else (0, 0.09, 0.19, 0.3, 0.38, 0.45) if nome in PASSOS else (0, 0.16, 0.32, 0.5, 0.66, 0.82)
        fotos = []
        for parte in momentos:
            cena.frame_set(round(parte * total))
            cena.render.filepath = caminho + ".tmp.png"
            bpy.ops.render.render(write_still=True)
            imagem = bpy.data.images.load(cena.render.filepath)
            fotos.append(np.array(imagem.pixels[:], dtype=np.float32).reshape(imagem.size[1], imagem.size[0], 4))
            bpy.data.images.remove(imagem)
        linhas.append(np.hstack(fotos))
    os.remove(caminho + ".tmp.png")
    folha = np.vstack(linhas[::-1])
    saida = bpy.data.images.new("folha", folha.shape[1], folha.shape[0])
    saida.pixels.foreach_set(folha.ravel())
    saida.filepath_raw, saida.file_format = caminho, "PNG"
    saida.save()


def principal():
    argumentos = [os.path.abspath(a) for a in sys.argv[sys.argv.index("--") + 1:]]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = QUADROS_POR_SEGUNDO
    armadura = criar_esqueleto()
    partes = modelar()
    materiais = [criar_material("Corpo"), criar_material("Solido"), criar_material("Olhos"), criar_material("Faixa"), criar_material("Cristal", 1, CRISTAL), criar_material("Martelo")]
    objetos = [criar_objeto(p, armadura, m) for p, m in zip(partes, materiais)]
    pontos = np.array([p for parte in partes[:5] for p in parte.pontos])
    tamanho = pontos.max(axis=0) - pontos.min(axis=0)
    print(f"GELMO {sum(p.triangulos() for p in partes)} triângulos {[(p.nome, p.triangulos()) for p in partes]}; {len(armadura.data.bones)} ossos; "
          f"largura {tamanho[0]:.2f}, fundo {tamanho[1]:.2f}, altura {pontos.max(axis=0)[2]:.2f}, pé em {pontos.min(axis=0)[2]:.3f}")
    ensinar_a_piscar(objetos[2])
    acoes = animar(armadura)
    conferir(armadura, acoes)
    exportar(argumentos[0], [armadura] + objetos)
    if len(argumentos) > 2:
        bpy.ops.wm.save_as_mainfile(filepath=argumentos[2])
    if len(argumentos) > 1:
        fotografar(argumentos[1], armadura, acoes, objetos[5])


principal()
