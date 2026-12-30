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
from mathutils.bvhtree import BVHTree

QUADROS_POR_SEGUNDO = 60
# O modelo é desenhado com 1,47 de altura e sai com 1,7 bloco: tudo cresce por igual.
ESCALA = 1.7 / 1.47
# Os braços foram desenhados para um corpo magro; a barriga os empurra para fora.
AFASTAR_BRACOS = 0.085
ALONGAR_BRACOS = 0.1
OSSOS_DO_BRACO = ("ombro", "braco", "antebraco", "mao", "dedos", "pontas", "polegar")
PELE, PALPEBRA, BARBA, CRISTAL = "e07c36", "b8562a", "5f8040", "ff9a2e"
SULCO = "c9500f"  # Entre os gomos da semente.
PEDRA, PEDRA_ESCURA, PUNHO = "96979b", "85868c", "787a81"
METAL, REBITE = "4f535b", "b9bcc2"
OLHO, MADEIRA = "17130f", "7a5638"
MUSGO, MIOLO = "8a9a3c", "f2c84b"
GRAMA = ("6d9a3f", "5a8a3a")
FLORES = ("f08db4", "d9443f", "5a8fe6")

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
    "carga": ("peito", (0, -0.3, 0.95), (0, -0.3, 1.05)),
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


def alongar(z):
    """Estica o braço e o antebraço para baixo, sem mudar o ombro nem o tamanho da mão."""
    return z - ALONGAR_BRACOS / 2 * (min(1, max(0, (0.795 - z) / 0.135)) + min(1, max(0, (0.66 - z) / 0.14)))


OSSOS = {nome: (pai, *[(x + AFASTAR_BRACOS, y, alongar(z)) for x, y, z in (a, b)]) if nome[:-2] in OSSOS_DO_BRACO else (pai, a, b)
         for nome, (pai, a, b) in OSSOS.items()}


def linear(hexa):
    cor = [int(hexa[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return np.array([c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in cor])


def tom(hexa, claro):
    """Mais claro (até 1) ou mais escuro (até -1) que a cor base."""
    cor = linear(hexa)
    return cor * (1 + claro) if claro < 0 else cor + (1 - cor) * claro


# ---- Malha ----

TIPOS = {PELE: 0, PALPEBRA: 0, BARBA: 1, MUSGO: 3, MIOLO: 4, **{cor: 4 for cor in FLORES}, **{cor: 4.3 for cor in GRAMA}}


class Parte:
    """Junta pedaços de malha com cor por vértice e os ossos que podem mover cada pedaço."""

    def __init__(self, nome):
        self.nome, self.pontos, self.faces, self.suaves, self.cores, self.ossos = nome, [], [], [], [], []
        self.vincos, self.tipos = set(), []

    def juntar(self, bm, hexa, ossos, suave=True, contraste=0.22, vinco=180, pintura=None):
        """Vinco: dobra, em graus, a partir da qual a aresta fica marcada numa parte suave. Pintura: função que troca a cor num ponto, ou devolve None."""
        if AFASTAR_BRACOS and all(o[:-2] in OSSOS_DO_BRACO for o in ossos):
            for v in bm.verts:
                v.co.x += math.copysign(AFASTAR_BRACOS, v.co.x)
                v.co.z = alongar(v.co.z)
        bm.normal_update()
        base = len(self.pontos)
        bm.verts.index_update()
        for v in bm.verts:
            self.pontos.append(v.co.copy())
            self.ossos.append(ossos)
            # Que textura vai ali: 0 pele, 1 pelo, 2 pedra, 3 musgo, 4 liso (4.3 na grama solta), 5 peça gasta.
            self.tipos.append(TIPOS.get(hexa, 2))
        for a in bm.edges:
            if vinco < 180 and len(a.link_faces) == 2 and a.calc_face_angle(0) > math.radians(vinco):
                self.vincos.add(frozenset(base + v.index for v in a.verts))
        for f in bm.faces:
            self.faces.append([base + v.index for v in f.verts])
            self.suaves.append(suave)
            for v in f.verts:
                # Luz pintada: claro em cima, escuro embaixo, em quatro tons nas partes facetadas.
                altura = (v.normal if suave else f.normal).z
                if not suave:
                    altura = round(altura * 1.5) / 1.5
                perto_do_chao = 0.72 + 0.28 * min(1, max(0, v.co.z / 0.9))
                self.cores.append(tom(pintura and pintura(v.co) or hexa, altura * contraste - contraste * 0.35) * (perto_do_chao if contraste else 1))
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


def seixo(centro, raio, semente, divisoes=3, cortes=9, fundo=(0.84, 0.96)):
    """Pedra rolada: a mesma pedra talhada, com poucos cortes e as quinas gastas."""
    bm = pedra((0, 0, 0), (1, 1, 1), semente, divisoes, cortes, fundo)
    for _ in range(3):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    maior = max(v.co.length for v in bm.verts)
    bm.transform(Matrix.Translation(centro) @ Matrix.Diagonal((*(r / maior for r in raio), 1)))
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


def amendoa(centro, tamanho, gomos=5, aneis=11, por_gomo=4):
    """Semente em pé, larga embaixo, com gomos que torcem de leve. Devolve a malha e a função que diz se um ponto está no sulco."""
    centro = Vector(centro)

    def fresta(a, h):
        """De 0, no meio do gomo, a 1, no fundo do sulco."""
        d = ((a - 0.45 * h) * gomos / math.tau) % 1
        return max(0, 1 - min(d, 1 - d) / 0.22)

    bm, voltas = bmesh.new(), []
    for i in range(1, aneis):
        h = math.cos(math.pi * i / aneis)
        volta = []
        for k in range(gomos * por_gomo):
            a = k * math.tau / (gomos * por_gomo) + 0.45 * h
            r = math.sqrt(1 - h * h) * (1 - 0.32 * h) * 0.64 * (1 - 0.13 * fresta(a, h) ** 2)
            volta.append(bm.verts.new(centro + Vector((math.cos(a) * r, math.sin(a) * r, h + 0.14 * h ** 3)) * tamanho))
        voltas.append(volta)
    cima, baixo = (bm.verts.new(centro + Vector((0, 0, h)) * tamanho) for h in (1.16, -1.1))
    for a, b in zip(voltas, voltas[1:]):
        for k in range(len(a)):
            bm.faces.new((a[k], b[k], b[(k + 1) % len(a)], a[(k + 1) % len(a)]))
    for k in range(gomos * por_gomo):
        n = (k + 1) % (gomos * por_gomo)
        bm.faces.new((cima, voltas[0][k], voltas[0][n]))
        bm.faces.new((baixo, voltas[-1][n], voltas[-1][k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    def no_sulco(p):
        q = (Vector(p) - centro) / tamanho
        return fresta(math.atan2(q.y, q.x), max(-1, min(1, q.z / 1.08))) > 0.5
    return bm, no_sulco


def fundir(pedacos, alvo, voxel=0.022, alisar=10, esculpir=None, simetrico=True):
    """Une os volumes numa pele só, como gelatina, e reduz até perto do total de triângulos.
    Esculpir: função (ponto, normal) que devolve o ponto novo, aplicada na malha fina, antes de reduzir."""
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
    if esculpir:
        fina = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        novos = [esculpir(v.co.copy(), v.normal.copy()) for v in fina.vertices]
        for v, co in zip(fina.vertices, novos):
            v.co = co
        obj.modifiers.clear()
        obj.data = fina
    total = sum(len(p.vertices) - 2 for p in obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.polygons)
    reduz = obj.modifiers.new("reduz", "DECIMATE")
    reduz.ratio = min(1, alvo / total)
    reduz.use_symmetry, reduz.symmetry_axis = simetrico, "X"
    pronto = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bm = bmesh.new()
    bm.from_mesh(pronto)
    bpy.data.objects.remove(obj)
    return bm


def espelhar(p, lado):
    return (p[0] * lado, p[1], p[2])


# Anéis (y, z, largura, fundo) do corpo, de baixo para cima: barriga grande, que cai para a frente, e ombros redondos que emendam no pescoço.
CORPO = [(0, 0.2, 0.17, 0.15), (0.01, 0.25, 0.265, 0.245), (0.035, 0.33, 0.345, 0.33), (0.06, 0.44, 0.383, 0.375), (0.06, 0.55, 0.38, 0.372), (0.042, 0.66, 0.35, 0.335), (0.02, 0.77, 0.307, 0.283), (0.008, 0.87, 0.255, 0.23), (0.02, 0.97, 0.2, 0.185)]
CABECA, RAIO_CABECA = Vector((0, 0.045, 1.13)), Vector((0.232, 0.22, 0.225))
OLHO_LUGAR, OLHO_RAIO, CINTO = (0.097, 1.155), Vector((0.037, 0.024, 0.048)), 0.4
# Cavidade do cristal, no peito, logo abaixo da barba.
CAVA, RAIO_CAVA = 0.628, 0.088
TRONCO = ["quadril", "barriga", "peito"]


def na_barriga(z):
    """(y, largura, fundo) do corpo numa altura."""
    return tuple(float(np.interp(z, [a[1] for a in CORPO], [a[k] for a in CORPO])) for k in (0, 2, 3))


def monte(d, largura):
    """1 no centro, caindo macio até 0."""
    return math.exp(-(d / largura) ** 2)


def esculpir_corpo(co, normal):
    """Volume e dobras: peitoral, cavidade do cristal, pneus, costas e joelhos."""
    x, y, z = co
    lado, frente = abs(x), suave(y, 0.0, 0.18)
    sobe = 0.02 * monte(math.hypot(lado - 0.165, (z - 0.69) * 1.25), 0.1) * frente
    # Dobra sob o peito, funda nos lados e apagada perto do cristal.
    dobra = 0.605 - 0.35 * max(0, lado - 0.12) ** 1.5 + 0.02 * math.cos(lado * 9)
    sobe -= 0.017 * monte(z - dobra, 0.013) * frente * suave(lado, 0.09, 0.27)
    # O cinto aperta e a carne sobra em volta.
    if z < 0.7:
        sobe -= 0.016 * monte(z - CINTO, 0.03)
        sobe += 0.012 * monte(z - CINTO - 0.075, 0.035)
    if y < 0.05:
        atras = suave(-y, -0.05, 0.12)
        sobe -= 0.02 * monte(x, 0.022) * suave(z, 0.48, 0.58) * suave(z, 0.9, 0.8) * atras
        for altura, forca in ((0.665, 0.014), (0.555, 0.016)):
            sobe -= forca * monte(z - altura + 0.12 * lado, 0.012) * suave(lado, 0.05, 0.13) * atras
    if z < 0.3:
        sobe -= 0.01 * monte(z - 0.215, 0.011)
    co = co + normal * sobe
    if y > 0.15 and z < 0.9:
        d = math.hypot(x, z - CAVA) / RAIO_CAVA
        co += normal * 0.02 * monte(d - 1.22, 0.24)
        co.y -= 0.088 * suave(d, 1.02, 0.6)
    return co


def esculpir_barba(co, normal):
    """Mechas grossas, que se abrem do meio para os lados."""
    leque = co.x / (0.55 + 1.1 * max(0, 1.05 - co.z))
    return co + normal * (0.0085 * math.sin(leque * 115 + 4 * math.sin(co.z * 13)) + 0.003 * math.sin(leque * 240 + co.z * 20))


def cor_da_cava(co):
    d = math.hypot(co.x, co.z - CAVA) / RAIO_CAVA
    return "4a1d10" if co.y > 0.15 and d < 0.9 else "8f4420" if co.y > 0.15 and d < 1.06 else None


def no_rosto(x, z, folga=0.0):
    """Ponto da frente da cabeça visto em (x, z)."""
    d = Vector(((x - CABECA.x) / RAIO_CABECA.x, 0, (z - CABECA.z) / RAIO_CABECA.z))
    return Vector((x, CABECA.y + RAIO_CABECA.y * math.sqrt(max(0, 1 - d.length_squared)) + folga, z))


def gorro(lados=26):
    """Gorro de pedra rolada: uma cúpula meio irregular, com a beira boleada e virada para dentro."""
    perfil = [(0.86, 0.012), (0.95, -0.012), (1.0, 0.004)] + [(math.cos(math.radians(a)), 0.245 * math.sin(math.radians(a))) for a in (12, 26, 41, 56, 71, 83)]
    bm = bmesh.new()
    voltas = []
    for r, sobe in perfil:
        volta = []
        for f in (k * math.tau / lados for k in range(lados)):
            torto = 1 + 0.016 * math.sin(2 * f + 0.8) + 0.013 * math.sin(3 * f + sobe * 14)
            x, y = math.sin(f) * 0.277 * r * torto, math.cos(f) * 0.268 * r * torto
            volta.append(bm.verts.new((x, 0.012 + y, 1.2 + sobe + 0.28 * y * max(0, 1 - 1.35 * max(0, sobe) / 0.245))))
        voltas.append(volta)
    for a, b in zip(voltas, voltas[1:]):
        for k in range(lados):
            bm.faces.new((a[(k + 1) % lados], a[k], b[k], b[(k + 1) % lados]))
    bm.faces.new(voltas[-1][::-1])
    bm.normal_update()
    if sum(f.normal.z for f in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    return bm


def musgo(chao, origem, rumo, tamanho, semente, alvo=170, altura=0.026):
    """Placa fofa de musgo sobre uma superfície: gomos sorteados que seguem a curva dela e se fundem.
    Chao: a árvore de faces da superfície. A placa nasce onde o raio que sai da origem, no rumo dado, a encontra."""
    sorte, rumo = random.Random(semente), Vector(rumo).normalized()
    u = rumo.orthogonal().normalized()
    w, gomos = rumo.cross(u), []
    giro = sorte.uniform(0, math.tau)
    for k in range(9):
        # Um gomo no meio e os outros em volta, uns mais longe, para a beira sair recortada.
        a = giro + k * math.tau / 8
        longe = 0 if k == 8 else tamanho * sorte.uniform(0.5, 0.82)
        onde, normal, _, _ = chao.ray_cast(Vector(origem) + (u * math.cos(a) + w * math.sin(a)) * longe, rumo)
        if onde is None:
            continue
        if normal.dot(rumo) > 0:
            normal = -normal
        r = tamanho * (0.72 if k == 8 else sorte.uniform(0.36, 0.5))
        gomo = bola((0, 0, 0), (r, r, altura * sorte.uniform(0.85, 1.25)), 3)
        gomo.transform(Matrix.Translation(onde) @ normal.to_track_quat("Z", "Y").to_matrix().to_4x4())
        gomos.append(gomo)
    return fundir(gomos, alvo, min(0.011, tamanho * 0.14), 5, simetrico=False)


def flor(raio, petalas=5):
    """Flor aberta para +Z: pétalas redondas em volta do meio, fechada por trás."""
    bm = bmesh.new()
    meio, tras, volta = bm.verts.new((0, 0, 0.1 * raio)), bm.verts.new((0, 0, -0.12 * raio)), []
    for k in range(petalas):
        for passo, r in ((0, 0.5), (0.14, 0.86), (0.34, 1.04), (0.66, 1.04), (0.86, 0.86)):
            a = (k + passo) * math.tau / petalas
            volta.append(bm.verts.new((math.cos(a) * r * raio, math.sin(a) * r * raio, 0.28 * r * raio)))
    for a, b in zip(volta, volta[1:] + volta[:1]):
        bm.faces.new((meio, a, b))
        bm.faces.new((tras, b, a))
    return bm


def folha_de_grama(comprimento, largura):
    """Lâmina gordinha que cai para -Z, com a ponta virada para fora, em +Y."""
    bm = bmesh.new()
    aneis = [[bm.verts.new((x * largura * l, y + f * largura * l, -z * comprimento)) for x, f in ((-1, 0), (0, 0.7), (1, 0))]
             for y, z, l in ((0, 0, 0.7), (0.008, 0.45, 1), (0.012, 0.8, 0.6))]
    ponta = bm.verts.new((0, 0.022, -comprimento))
    bm.faces.new(aneis[0])
    for a, b in zip(aneis, aneis[1:]):
        for k in range(3):
            bm.faces.new((a[k], b[k], b[(k + 1) % 3], a[(k + 1) % 3]))
    for k in range(3):
        bm.faces.new((aneis[-1][k], ponta, aneis[-1][(k + 1) % 3]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def modelar():
    random.seed(7)
    corpo, solido, olhos, faixa, cristal, martelo = (Parte(n) for n in ("Corpo", "Solido", "Olhos", "Faixa", "Cristal", "Martelo"))
    lados = ((1, "_d"), (-1, "_e"))

    # Tronco, cabeça, nariz e pernas numa pele só.
    volumes = [loft(CORPO), bola(CABECA, RAIO_CABECA, 3), bola((0, 0.255, 1.095), (0.072, 0.068, 0.06), 3)]
    for lado, _ in lados:
        volumes += [tubo([(0.125 * lado, 0, 0.4), (0.135 * lado, 0, 0.22), (0.14 * lado, 0, 0.07)], [0.138, 0.13, 0.118], 12),
                    bola((0.14 * lado, 0.045, 0.075), (0.105, 0.155, 0.075), 3)]
    pele = fundir(volumes, 2300, 0.0125, 24, esculpir_corpo)
    costas = BVHTree.FromBMesh(pele)
    corpo.juntar(pele, PELE, TRONCO + ["pescoco", "cabeca"] + [o + s for o in ("coxa", "canela", "pe") for _, s in lados], pintura=cor_da_cava)

    # Barba, bigode e sobrancelhas. A barba para no alto da barriga, para o cristal aparecer.
    fios = []
    for x, comprimento, y in ((0, 0.31, 0.2), (-0.09, 0.285, 0.18), (0.09, 0.285, 0.18), (-0.17, 0.23, 0.13), (0.17, 0.23, 0.13)):
        y, z = y + CABECA.y, CABECA.z - 0.08
        fios.append(tubo([(x * 0.85, y - 0.07, z), (x * 1.2, y + 0.02, z - comprimento * 0.35), (x * 1.15, y + 0.03, z - comprimento * 0.7), (x * 0.9, y + 0.045, z - comprimento)], [0.088, 0.098, 0.076, 0.026], 10))
    for lado, _ in lados:
        fios.append(tubo([espelhar(p, lado) for p in ((0.015, 0.29, 1.035), (0.1, 0.29, 1.015), (0.185, 0.235, 1.01), (0.25, 0.19, 1.055))], [0.045, 0.054, 0.042, 0.014], 10))
    barba, ossos_da_barba = fundir(fios, 1200, 0.011, 16, esculpir_barba), ["barba", "barba_ponta", "cabeca", "barba_d", "barba_e"]
    gramado, sorte = BVHTree.FromBMesh(barba), random.Random(5)
    corpo.juntar(barba, BARBA, ossos_da_barba)

    def na_barba(graus, z):
        """Ponto e direção de quem olha a barba de fora, num ângulo a partir da frente."""
        a = math.radians(graus)
        fora = Vector((math.sin(a), math.cos(a), 0))
        onde, normal, _, _ = gramado.ray_cast(Vector((0, 0.1, z)) + fora * 0.6, -fora)
        return (None, None) if onde is None else (onde, (normal if normal.dot(fora) > 0 else -normal).lerp(fora, 0.45).normalized())

    # A barba é um gramado: lâminas soltas por cima das mechas e flores miúdas.
    for k in range(44):
        onde, fora = na_barba(sorte.uniform(-82, 82), sorte.uniform(0.8, 1.05))
        if onde is None:
            continue
        lamina = folha_de_grama(sorte.uniform(0.06, 0.085), sorte.uniform(0.011, 0.015))
        lamina.transform(Matrix.Translation(onde - fora * 0.004) @ Matrix.Rotation(math.atan2(-fora.x, fora.y) + sorte.uniform(-0.2, 0.2), 4, "Z") @ Matrix.Rotation(sorte.uniform(-0.3, 0.3), 4, "Y") @ Matrix.Rotation(sorte.uniform(-0.05, 0.15), 4, "X"))
        corpo.juntar(lamina, GRAMA[k % 2], ossos_da_barba, contraste=0.12)
    for k, (graus, z, raio) in enumerate(((-7, 0.835, 0.03), (13, 0.915, 0.027), (-25, 0.93, 0.031), (31, 0.85, 0.029), (-43, 0.86, 0.026), (43, 0.965, 0.03), (-1, 0.985, 0.023), (-56, 0.975, 0.029), (63, 0.89, 0.026), (-74, 0.9, 0.025), (78, 0.985, 0.024), (-17, 0.775, 0.022), (20, 0.785, 0.024))):
        onde, fora = na_barba(graus, z)
        if onde is None:
            continue
        lugar = Matrix.Translation(onde + fora * 0.012) @ fora.to_track_quat("Z", "Y").to_matrix().to_4x4() @ Matrix.Rotation(k * 0.7, 4, "Z")
        raio *= 1.22
        petalas, miolo = flor(raio), bola((0, 0, raio * 0.2), (raio * 0.36, raio * 0.36, raio * 0.26), 1)
        for bm, cor in ((petalas, FLORES[k % 3]), (miolo, MIOLO)):
            bm.transform(lugar)
            corpo.juntar(bm, cor, ossos_da_barba, contraste=0.1)
    # Musgo nas costas, do lado de um ombro e embaixo do outro.
    for origem, tamanho, semente in (((-0.13, -0.9, 0.76), 0.125, 3), ((0.17, -0.9, 0.56), 0.115, 8), ((0.05, -0.9, 0.83), 0.055, 15)):
        corpo.juntar(musgo(costas, origem, (0, 1, 0), tamanho, semente), MUSGO, TRONCO)
    for lado, s in lados:
        corpo.juntar(tubo([espelhar(p, lado) for p in ((0.025, 0.268, 1.2), (0.09, 0.272, 1.225), (0.165, 0.222, 1.215), (0.222, 0.165, 1.17))], [0.03, 0.04, 0.034, 0.012], 10), BARBA, ["sobrancelha" + s])
        # Braço, e mão de luva: os dedos são uma peça só e o polegar fecha contra ela.
        corpo.juntar(tubo([espelhar(p, lado) for p in ((0.15, 0, 0.8), (0.25, -0.005, 0.8), (0.325, -0.004, 0.755), (0.348, -0.003, 0.712), (0.359, -0.001, 0.682), (0.363, 0, 0.66), (0.366, 0.003, 0.638), (0.368, 0.007, 0.612), (0.371, 0.01, 0.585), (0.375, 0.02, 0.52))],
                          [0.1, 0.108, 0.101, 0.096, 0.092, 0.09, 0.0875, 0.084, 0.079, 0.07], 14), PELE, ["ombro" + s, "braco" + s, "antebraco" + s, "mao" + s])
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
        faixa.juntar(tubo([espelhar(p, lado) for p in ((0.369, 0.005, 0.615), (0.37, 0.007, 0.608), (0.373, 0.013, 0.578), (0.375, 0.017, 0.549), (0.375, 0.018, 0.542))], [0.082, 0.094, 0.099, 0.093, 0.08], 14), PUNHO, ["antebraco" + s], vinco=50)
        biqueira = aparar(bola((0.14 * lado, 0.118, 0.034), (0.113, 0.112, 0.086), 3), (0, 0, 0), (0, 0, 1))
        solido.juntar(biqueira, PEDRA_ESCURA, ["pe" + s], vinco=50)

    # Gorro de pedra rolada, mais baixo na nuca, com a beira boleada, e a crista.
    touca = gorro()
    topo = BVHTree.FromBMesh(touca)
    solido.juntar(touca, PEDRA, ["cabeca"])
    for de, tamanho, semente in (((0.62, 0.5, 0.62), 0.105, 4), ((-0.55, -0.25, 0.75), 0.125, 9), ((0.35, -0.75, 0.42), 0.095, 21), ((-0.72, 0.42, 0.36), 0.06, 30)):
        solido.juntar(musgo(topo, Vector((0, 0, 1.2)) + Vector(de), -Vector(de), tamanho, semente, 150), MUSGO, ["cabeca"])
    solido.juntar(seixo((0, 0.0, 1.412), (0.07, 0.18, 0.058), 44, 2, 4), PEDRA_ESCURA, ["cabeca"])

    # Cinto com fivela de pedra.
    y, largura, fundo = na_barriga(CINTO)
    cinta = aro(largura - 0.004, fundo - 0.004, 0.04, 32)
    cinta.transform(Matrix.Translation((0, y, CINTO)))
    solido.juntar(cinta, METAL, TRONCO)
    solido.juntar(seixo((0, y + fundo + 0.004, CINTO), (0.075, 0.03, 0.052), 23, 3, 6), PEDRA, TRONCO)

    # Cristais que nascem no fundo da cavidade do peito, com pedras em volta.
    y, _, fundo = na_barriga(CAVA)
    raiz = Matrix.Translation((0, y + fundo - 0.072, CAVA - 0.05)) @ Matrix.Rotation(math.radians(-33), 4, "X")
    if PEITO == "semente":
        # A mesma semente da árvore-mãe, aninhada na cavidade.
        bm, no_sulco = amendoa((0, y + fundo - 0.022, CAVA - 0.006), 0.073)
        cristal.juntar(bm, SULCO, TRONCO, contraste=0, pintura=lambda p: SULCO if no_sulco(p) else CRISTAL)
    for x, z, vira, altura, raio in () if PEITO == "semente" else ((0, 0.01, 0, 0.155, 0.034), (-0.034, 0, -20, 0.108, 0.025), (0.036, 0, 22, 0.12, 0.026), (-0.014, 0.036, -8, 0.085, 0.022), (0.02, 0.036, 12, 0.075, 0.021)):
        ponta = lasca((0, 0, 0), altura, raio)
        ponta.transform(raiz @ Matrix.Translation((x, z, 0)) @ Matrix.Rotation(math.radians(vira), 4, "Y"))
        cristal.juntar(ponta, "ffffff", TRONCO, False)
    sorte = random.Random(12)
    for k in range(10):
        a = (k + sorte.uniform(-0.12, 0.12)) * math.tau / 10
        r, tam = RAIO_CAVA * 1.1, sorte.uniform(0.9, 1.15)
        x, z = math.sin(a) * r, CAVA + math.cos(a) * r
        yy, w, f = na_barriga(z)
        pedrinha = seixo((0, 0, 0), (0.036 * tam, 0.03, 0.025 * tam), 80 + k, 2, 4)
        # Deitada ao longo da borda, meio enterrada na pele.
        pedrinha.transform(Matrix.Translation((x, yy + f * math.sqrt(1 - (x / w) ** 2) - 0.002, z)) @ Matrix.Rotation(a, 4, "Y"))
        if k in (1, 2, 5, 7, 8):
            # O musgo escorre pela pedra e pega um pouco da pele em volta.
            solta = BVHTree.FromBMesh(pedrinha)
            solido.juntar(musgo(solta, (x * 1.06, 0.9, z + 0.008), (0, -1, 0), 0.03, 50 + k, 100, 0.013), MUSGO, TRONCO)
        solido.juntar(pedrinha, PEDRA if k % 3 else PEDRA_ESCURA, TRONCO)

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


# O que brilha no peito: "semente", como a da árvore-mãe (docs/faccoes-e-nucleo.md), ou "cristal", o antigo.
PEITO = "semente"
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
    malha.attributes.new("tipo", "FLOAT", "POINT").data.foreach_set("value", [float(x) for x in parte.tipos])
    marcas = malha.attributes.new("sharp_edge", "BOOLEAN", "EDGE")
    marcas.data.foreach_set("value", [frozenset(a.vertices) in parte.vincos for a in malha.edges])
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
                    pesos[n] *= suave(p.z, 0.4, 0.2)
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


def pintar_textura(objeto, tamanho, armadura):
    """Abre a malha num plano e assa nela duas imagens: a cor (manchas, sardas, fios, grãos e sombra das dobras)
    e o relevo fino. A cor por vértice continua valendo; a imagem só a multiplica."""
    cena, malha = bpy.context.scene, objeto.data
    em_triangulos(malha)
    motor = cena.render.engine
    # Braços abertos, para a sombra deles não ficar pintada no corpo.
    anima = armadura.animation_data
    guardada = (anima.action, anima.action_slot) if anima and anima.action else None
    if guardada:
        anima.action = None
    for osso in armadura.pose.bones:
        osso.matrix_basis = Matrix.Identity(4)
    for lado, s in ((1, "_d"), (-1, "_e")):
        osso = armadura.pose.bones["braco" + s]
        repouso = osso.bone.matrix_local.to_3x3()
        osso.matrix_basis = (repouso.inverted() @ Matrix.Rotation(math.radians(-75 * lado), 3, "Y") @ repouso).to_4x4()
    bpy.context.view_layer.update()
    for o in bpy.context.selected_objects:
        o.select_set(False)
    objeto.select_set(True)
    bpy.context.view_layer.objects.active = objeto
    malha.uv_layers.new(name="UV")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.006)
    bpy.ops.object.mode_set(mode="OBJECT")

    molde = bpy.data.materials.new("molde")
    molde.use_nodes = True
    nos, liga = molde.node_tree.nodes, molde.node_tree.links.new
    nos.clear()
    lugar = nos.new("ShaderNodeTexCoord").outputs["Object"]

    def conta(operacao, a, b, limita=False):
        no = nos.new("ShaderNodeMath")
        no.operation, no.use_clamp = operacao, limita
        for entrada, valor in zip(no.inputs, (a, b)):
            if isinstance(valor, (int, float)):
                entrada.default_value = valor
            else:
                liga(valor, entrada)
        return no.outputs[0]

    def faixa(valor, de, ate, sai_de=0.0, sai_ate=1.0):
        no = nos.new("ShaderNodeMapRange")
        no.interpolation_type = "SMOOTHSTEP"
        liga(valor, no.inputs["Value"])
        for nome, v in (("From Min", de), ("From Max", ate), ("To Min", sai_de), ("To Max", sai_ate)):
            no.inputs[nome].default_value = v
        return no.outputs["Result"]

    def esticado(x, y, z):
        no = nos.new("ShaderNodeMapping")
        no.inputs["Scale"].default_value = (x, y, z)
        liga(lugar, no.inputs["Vector"])
        return no.outputs["Vector"]

    def ruido(escala, detalhe=2.0, onde=None):
        no = nos.new("ShaderNodeTexNoise")
        no.inputs["Scale"].default_value, no.inputs["Detail"].default_value = escala, detalhe
        liga(onde or lugar, no.inputs["Vector"])
        return no.outputs["Factor"] if "Factor" in no.outputs else no.outputs[0]

    def celulas(escala):
        no = nos.new("ShaderNodeTexVoronoi")
        no.inputs["Scale"].default_value = escala
        liga(lugar, no.inputs["Vector"])
        return no.outputs["Distance"]

    def misturar(fator, a, b):
        return conta("ADD", conta("MULTIPLY", a, conta("SUBTRACT", 1.0, fator)), conta("MULTIPLY", b, fator))

    tipo = nos.new("ShaderNodeAttribute")
    tipo.attribute_name = "tipo"
    pelo, pedra_, verde, liso, gasto = (conta("COMPARE", tipo.outputs["Fac"], k) for k in (1.0, 2.0, 3.0, 4.0, 5.0))
    for no in nos:
        if no.type == "MATH" and no.operation == "COMPARE":
            no.inputs[2].default_value = 0.4
    # Pele: manchas largas, sardas em grupos e couro com poros.
    sardas = conta("MULTIPLY", faixa(celulas(21), 0.3, 0.2), faixa(ruido(4.5), 0.5, 0.6))
    cor_pele = conta("SUBTRACT", faixa(ruido(6, 3), 0.32, 0.68, 0.74, 1.0), conta("MULTIPLY", sardas, 0.2))
    alto_pele = conta("ADD", conta("MULTIPLY", faixa(celulas(52), 0.05, 0.5), 0.2), conta("MULTIPLY", ruido(11, 5), 1.05))
    alto_pele = conta("ADD", alto_pele, conta("MULTIPLY", sardas, 0.25))
    # Pelo: fios compridos, de cima para baixo.
    fios = conta("ADD", conta("MULTIPLY", ruido(1, 3, esticado(75, 75, 6)), 0.65), conta("MULTIPLY", ruido(1, 2, esticado(24, 24, 3)), 0.35))
    cor_pelo, alto_pelo = faixa(fios, 0.34, 0.66, 0.5, 1.0), conta("MULTIPLY", fios, 4.0)
    # Pedra: grão, lascas claras e furinhos.
    furos = faixa(celulas(30), 0.26, 0.12)
    cor_pedra = conta("SUBTRACT", faixa(ruido(13, 5), 0.3, 0.7, 0.66, 1.0), conta("MULTIPLY", furos, 0.22))
    alto_pedra = conta("SUBTRACT", conta("MULTIPLY", ruido(16, 6), 2.6), conta("MULTIPLY", furos, 0.8))

    # Musgo: tufos miúdos, claros na ponta.
    tufos = conta("ADD", conta("MULTIPLY", faixa(celulas(44), 0.65, 0.0), 0.3), conta("MULTIPLY", ruido(24, 5), 0.8))
    cor_musgo, alto_musgo = faixa(tufos, 0.3, 0.85, 0.66, 1.0), conta("MULTIPLY", tufos, 2.4)
    cor = misturar(verde, misturar(pedra_, misturar(pelo, cor_pele, cor_pelo), cor_pedra), cor_musgo)
    cor = misturar(liso, cor, 1.0)
    alto = misturar(verde, misturar(pedra_, misturar(pelo, alto_pele, alto_pelo), alto_pedra), alto_musgo)
    alto = misturar(liso, alto, 0.0)
    # Equipamento: manchas de uso e amassados leves.
    cor = misturar(gasto, cor, faixa(ruido(11, 5), 0.32, 0.66, 0.7, 1.0))
    alto = misturar(gasto, alto, conta("MULTIPLY", ruido(26, 5), 1.0))
    sombra = nos.new("ShaderNodeAmbientOcclusion")
    sombra.inputs["Distance"].default_value, sombra.samples = 0.075, 16
    cor = conta("MULTIPLY", cor, faixa(sombra.outputs["AO"], 0.15, 0.95, 0.42, 1.0))
    # O escuro puxa para o quente: na pele, sombra vira laranja queimado, e não cinza.
    quente = nos.new("ShaderNodeCombineColor")
    liga(conta("POWER", cor, 0.75), quente.inputs[0])
    liga(cor, quente.inputs[1])
    liga(conta("POWER", cor, 1.25), quente.inputs[2])
    emite, saida = nos.new("ShaderNodeEmission"), nos.new("ShaderNodeOutputMaterial")
    liga(quente.outputs[0], emite.inputs["Color"])
    relevo, fosco = nos.new("ShaderNodeBump"), nos.new("ShaderNodeBsdfDiffuse")
    relevo.inputs["Strength"].default_value, relevo.inputs["Distance"].default_value = 1.0, 0.0065
    liga(alto, relevo.inputs["Height"])
    liga(relevo.outputs["Normal"], fosco.inputs["Normal"])

    material, imagens = malha.materials[0], []
    malha.materials[0] = molde
    cena.render.engine = "CYCLES"
    cena.cycles.samples, cena.cycles.device = 6, "CPU"
    alvo = nos.new("ShaderNodeTexImage")
    nos.active = alvo
    for nome, tipo_, saindo in (("cor", "EMIT", emite), ("relevo", "NORMAL", fosco)):
        imagem = bpy.data.images.new(f"{objeto.name.lower()}-{nome}", tamanho, tamanho)
        if nome == "relevo":
            imagem.colorspace_settings.name = "Non-Color"
        alvo.image = imagem
        liga(saindo.outputs[0], saida.inputs["Surface"])
        bpy.ops.object.bake(type=tipo_, margin=8)
        imagens.append(imagem)
    malha.materials[0] = material
    bpy.data.materials.remove(molde)
    cena.render.engine = motor
    for s in ("_d", "_e"):
        armadura.pose.bones["braco" + s].matrix_basis = Matrix.Identity(4)
    if guardada:
        anima.action = guardada[0]
        if guardada[1]:
            anima.action_slot = guardada[1]

    nos, liga = material.node_tree.nodes, material.node_tree.links.new
    base = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
    vertices = next(n for n in nos if n.type == "VERTEX_COLOR")
    cor, relevo = nos.new("ShaderNodeTexImage"), nos.new("ShaderNodeTexImage")
    cor.image, relevo.image = imagens
    vezes, normal = nos.new("ShaderNodeMix"), nos.new("ShaderNodeNormalMap")
    vezes.data_type, vezes.blend_type = "RGBA", "MULTIPLY"
    vezes.inputs["Factor"].default_value = 1
    liga(vertices.outputs["Color"], vezes.inputs[6])
    liga(cor.outputs["Color"], vezes.inputs[7])
    liga(vezes.outputs[2], base.inputs["Base Color"])
    liga(relevo.outputs["Color"], normal.inputs["Color"])
    liga(normal.outputs["Normal"], base.inputs["Normal"])
    return imagens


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

    def ate(self, osso):
        """Lugar de um osso na pose atual, em relação ao repouso. Não conta o que foi esticado."""
        fila, atual = [], self.armadura.data.bones[osso]
        while atual:
            fila.insert(0, atual)
            atual = atual.parent
        m = Matrix.Identity(4)
        for b in fila:
            lugar = Vector(self.mudancas.get(b.name, [0, [0, 0, 0]])[1])
            m = m @ Matrix.Translation(b.head_local + lugar) @ self.matriz(b.name).to_4x4() @ Matrix.Translation(-b.head_local)
        return m

    def alcancar(self, lado, ponto, giro, cotovelo):
        """Dobra o braço para a palma chegar ao ponto com o giro dado, como apoiar faz com a perna.
        cotovelo: para que lado ele aponta. O tronco e o ombro já precisam estar no lugar. Devolve quanto faltou."""
        s = "_d" if lado > 0 else "_e"
        braco, antebraco, mao = (self.armadura.data.bones[n + s] for n in ("braco", "antebraco", "mao"))
        base = self.ate("ombro" + s)
        pega = Vector((lado * PALMA.x, PALMA.y, PALMA.z))
        punho = ponto - giro @ (pega - mao.head_local)
        ombro = base @ braco.head_local
        a, b = (antebraco.head_local - braco.head_local).length, (mao.head_local - antebraco.head_local).length
        linha = punho - ombro
        d = min(linha.length, (a + b) * 0.995)
        rumo = linha.normalized()
        polo = (cotovelo - rumo * cotovelo.dot(rumo)).normalized()
        x = (a * a - b * b + d * d) / (2 * d)
        dobra = ombro + rumo * x + polo * math.sqrt(max(0, a * a - x * x))
        pai = base.to_3x3()
        # Cada osso gira o mínimo para apontar para o seguinte; assim o braço não torce.
        r_braco = pai @ (antebraco.head_local - braco.head_local).rotation_difference(pai.inverted() @ (dobra - ombro)).to_matrix()
        r_ante = r_braco @ (mao.head_local - antebraco.head_local).rotation_difference(r_braco.inverted() @ (ombro + rumo * d - dobra)).to_matrix()
        self.giros["braco" + s] = pai.inverted() @ r_braco
        self.giros["antebraco" + s] = r_braco.inverted() @ r_ante
        self.giros["mao" + s] = r_ante.inverted() @ giro
        return linha.length - d

    def gravar(self, quadro):
        for osso in self.armadura.pose.bones:
            _, lugar, escala = self.mudancas.get(osso.name, ([0, 0, 0], [0, 0, 0], [1, 1, 1]))
            repouso = osso.bone.matrix_local.to_3x3()
            osso.rotation_quaternion = (repouso.inverted() @ self.matriz(osso.name) @ repouso).to_quaternion()
            osso.location = repouso.inverted() @ Vector(lugar)
            osso.scale = escala
            for canal in ("rotation_quaternion", "location", "scale"):
                osso.keyframe_insert(canal, frame=quadro)


# O meio da mão fechada, com o braço direito em repouso.
PALMA = Vector((0.33 + AFASTAR_BRACOS, 0.03, alongar(0.452)))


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
PASSOS = {"andar": (2.5, 0.5, 0.35, 0.18, 0.12), "andar_mochila": (1.8, 0.56, 0.5, 0.17, 0.055)}
# A velocidade é a do jogo, em blocos; num Gelmo maior, o mesmo avanço é um passo menor no modelo.
PASSOS = {nome: (passo[0] / ESCALA, *passo[1:]) for nome, passo in PASSOS.items()}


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


def na_pele(graus, altura, folga=0.03):
    """Ponto sobre o tronco: 0 grau é a frente, 180 as costas. Devolve o lugar e a normal."""
    a = math.radians(graus)
    meio, lado, fundo = (np.interp(altura, [l[1] for l in CORPO], [l[k] for l in CORPO]) for k in (0, 2, 3))
    fora = Vector((math.sin(a) * fundo, math.cos(a) * lado, 0.12 if altura > 0.7 else 0)).normalized()
    return Vector((math.sin(a) * lado, meio + math.cos(a) * fundo, altura)) + fora * folga, fora


def segurar_alcas(p, cai, lateral):
    """As duas mãos nas alças, no peito. O shoiko ou o cesto pende do osso da carga, no alto das costas, e balança atrasado."""
    p.girar("carga", x=cai, y=lateral)
    base = p.ate("peito")
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("ombro" + s, y=-lado * 3)
        # A mão sobe para dentro, com a palma virada para o peito e os dedos em volta da alça.
        sobe = Vector((-lado * 0.45, 0.75, 0.3)).normalized()
        eixo = Vector((lado * 0.62, 0.12, 0.75))
        eixo = (eixo - sobe * eixo.dot(sobe)).normalized()
        giro = Matrix((eixo.cross(-sobe), eixo, -sobe)).transposed()
        FALTOU.append(p.alcancar(lado, base @ na_pele(56 * lado, 0.655, 0.045)[0], base.to_3x3() @ giro, Vector((lado * 0.42, -0.45, -1))))
        fechar_mao(p, lado, 0.9)


def parado_mochila(p, t):
    """Parado com o peso nas costas: curvado, e de vez em quando dá um tranco para ajeitar a carga."""
    respira = onda(t, 0, 2)
    ajeita = ciclo(t, (0, 0), (0.5, 0), (0.56, -0.8), (0.62, 1), (0.7, -0.25), (0.78, 0))
    p.mover("quadril", y=0.035, z=-0.04 + 0.003 * respira + 0.02 * ajeita)
    p.girar("quadril", x=-7 + ajeita)
    p.esticar("barriga", 0.975 + 0.016 * respira + 0.03 * ajeita)
    p.girar("peito", x=-6 + respira + 3 * ajeita)
    p.girar("cabeca", x=10 - respira, z=8 * onda(t, 0.1))
    balancar_barba(p, 5 + 2 * onda(t, -0.1, 2) + 5 * ajeita, 2 * onda(t, 0.05))
    segurar_alcas(p, -0.3 * respira - ajeita, 0.3 * onda(t, 0.1))
    em_pe(p, 0.165, 0.03)


def andar_mochila(p, t):
    passo = PASSOS["andar_mochila"]
    corpo, cabeca, barba, peso = (baque(t, passo, a) for a in (0, ATRASO_CABECA, ATRASO_BARBA, 0.05))
    lateral, giro = math.cos((t - 0.22) * math.tau), math.cos(t * math.tau)
    p.mover("quadril", x=0.028 * lateral, y=0.04, z=-0.045 - 0.022 * corpo)
    # Curva para a frente, para equilibrar o peso nas costas, e ginga largo.
    p.girar("quadril", x=-8 - 1.5 * corpo, y=-5 * lateral, z=6 * giro)
    p.esticar("barriga", 0.96 - 0.05 * corpo)
    p.girar("peito", x=-7 - 2 * corpo, y=4 * lateral, z=-8 * giro)
    p.girar("cabeca", x=12 - 4 * cabeca, y=-2 * lateral, z=3 * giro)
    balancar_barba(p, 5 + 8 * barba, 4 * giro)
    segurar_alcas(p, 0.9 * peso, 0.9 * math.cos((t - 0.32) * math.tau))
    passada(p, t, passo, 0.135)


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


# A serra corre numa reta ao lado da barriga: quanto ela fica à direita do meio da célula, a altura do punho e o vai e vem.
# Em blocos, porque o cavalete não cresce com o Gelmo.
SERRA_X, SERRA_Z, SERRA_PUXADA, SERRA_EMPURRADA = 0.22, 0.67, 0.28, 0.5
SERRADAS = 3
FALTOU = []


def serrada(t):
    """0 com a serra puxada, 1 com ela empurrada. Empurra com força e volta mais solta."""
    t %= 1
    f = t / 0.46 if t < 0.46 else 1 - (t - 0.46) / 0.54
    return f * f * (3 - 2 * f)


def serrar(p, t):
    """Três serradas por volta. O peso do corpo passa de um pé para o outro e o braço só acompanha."""
    u = t * SERRADAS
    mao, corpo, cabeca, barba = (serrada(u + atraso) for atraso in (0, 0.05, -0.07, -0.13))
    # Uma serrada é um pouco mais curta que as outras, para não parecer máquina.
    curta = 0.5 - 0.5 * math.cos(t * math.tau)
    vai, forca = 2 * corpo - 1, math.sin(math.pi * min(1, (u % 1) / 0.46))
    p.mover("quadril", x=-0.12 + 0.012 * vai, y=-0.02 + 0.055 * vai, z=-0.05 - 0.014 * forca)
    p.girar("quadril", x=-3 - 3 * vai, z=9 + 5 * vai)
    p.girar("barriga", x=-2 - 2 * vai, z=3 + 3 * vai)
    p.girar("peito", x=-7 - 6 * vai, y=2 * vai, z=5 + 9 * vai)
    p.girar("cabeca", x=2 + 5 * (2 * cabeca - 1), y=3, z=-24 - 12 * (2 * cabeca - 1))
    balancar_barba(p, 5 * (1 - 2 * barba), 2 - 4 * barba)
    p.girar("ombro_d", y=-4, z=4 + 8 * vai)
    y = SERRA_PUXADA + (SERRA_EMPURRADA - SERRA_PUXADA) * (mao * (1 - 0.12 * curta) + 0.06 * curta)
    giro = Matrix.Rotation(math.radians(90 - 7 + 3 * mao), 3, "X")
    FALTOU.append(p.alcancar(1, Vector((SERRA_X, y, SERRA_Z)) / ESCALA, giro, Vector((0.55, -0.8, -0.35))))
    fechar_mao(p, 1, 1)
    # O outro braço fica junto do corpo, com a mão na barriga: ao lado dele está a pilha de toras.
    p.girar("ombro_e", z=-3 * vai)
    barriga = p.ate("barriga")
    FALTOU.append(p.alcancar(-1, barriga @ Vector((-0.36, 0.3, 0.6)), barriga.to_3x3() @ Matrix.Rotation(math.radians(-35), 3, "Z") @ Matrix.Rotation(math.radians(60), 3, "X"), Vector((-0.45, -1, -0.3))))
    fechar_mao(p, -1, 0.45)
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado * (7 + 7 * forca))
    p.apoiar([(1, -0.02, -0.12, 0, 0, True), (-1, 0.28, 0.1, 0, 0, True)])


# Centro e raio do círculo da manivela, em blocos, vistos do lugar do Gelmo. A bancada de corda usa as mesmas medidas.
MANIVELA_X, MANIVELA_Y, MANIVELA_Z, MANIVELA_R = 0.175, 0.58, 0.77, 0.17


def girar_manivela(p, t):
    """Uma volta da manivela, no sentido do relógio para quem gira. O ângulo é o da manivela: a mão nunca se solta dela.
    O corpo empurra para baixo com o peso e sobe com as pernas, um pouco atrasado em relação à mão."""
    a = t * math.tau
    lado, alto = math.sin(a - 0.35), math.cos(a - 0.35)
    p.mover("quadril", x=-0.03 + 0.03 * lado, y=0.02 + 0.012 * alto, z=-0.045 + 0.022 * alto)
    p.girar("quadril", x=-3 + 1.5 * alto, y=2.5 * lado, z=5 + 3 * lado)
    p.girar("barriga", x=-2 + 2 * alto, y=2 * lado)
    p.girar("peito", x=-9 + 4 * alto, y=4 * lado, z=11 + 4 * lado)
    p.girar("cabeca", x=3 - 4 * math.cos(a - 0.8), y=-3 * math.sin(a - 0.8), z=-14 - 5 * lado)
    balancar_barba(p, 5 * math.sin(a - 1.1), 4 * math.cos(a - 1.1))
    p.girar("ombro_d", y=-5 * alto, z=16 + 4 * lado)
    punho = Vector((MANIVELA_X + MANIVELA_R * math.sin(a), MANIVELA_Y, MANIVELA_Z + MANIVELA_R * math.cos(a))) / ESCALA
    # Os dedos fecham em volta do punho, que aponta para a frente; o pulso balança pouco.
    giro = Matrix.Rotation(math.radians(48 - 10 * math.cos(a)), 3, "Y") @ Matrix.Rotation(math.radians(22), 3, "X")
    FALTOU.append(p.alcancar(1, punho, giro, Vector((1, -0.35, -0.45))))
    fechar_mao(p, 1, 1)
    # A outra mão segura a barriga: ela não deixa o braço chegar à mesa.
    p.girar("ombro_e", z=-3 * lado)
    barriga = p.ate("barriga")
    FALTOU.append(p.alcancar(-1, barriga @ Vector((-0.375, 0.275, 0.605)), barriga.to_3x3() @ Matrix.Rotation(math.radians(-35), 3, "Z") @ Matrix.Rotation(math.radians(60), 3, "X"), Vector((-0.45, -1, -0.3))))
    fechar_mao(p, -1, 0.45)
    for lado_, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado_ * (6 - 4 * alto))
    p.apoiar([(1, 0.17, -0.06, 0, 0, True), (-1, 0.19, 0.1, 0, 0, True)])


# O arco aponta para a esquerda do Gelmo, que atira de lado. Lugar da empunhadura, e onde a corda fica solta e puxada, atrás dela.
ARCO, MIRA = Vector((-0.27, 0.42, 0.74)), Vector((-0.985, 0.17, 0)).normalized()
CORDA_SOLTA, CORDA_PUXADA = 0.125, 0.42
# Momentos do tiro: a mão chega às costas, encaixa a flecha e termina de puxar. No fim da volta ela solta.
PEGA, ENCAIXA, PUXOU = 0.26, 0.5, 0.82
# Para encaixar a flecha, o arco vem para a frente do peito: os braços são curtos e a barriga é larga.
PERTO = Vector((0.16, 0, 0.07))
_torcao = {}


def no_arco(torcao=0.0):
    """Os eixos do arco no espaço do Gelmo: Y para onde ele aponta, Z ao longo dele. A torção gira em volta da empunhadura."""
    return Matrix((MIRA.cross(Vector((0, 0, 1))), MIRA, Vector((0, 0, 1)))).transposed() @ Matrix.Rotation(torcao, 3, "Z")


def torcao_da_mao(armadura, lado):
    """Quanto a mão gira em volta do cabo para o pulso ficar menos dobrado, com o arco todo puxado."""
    if lado not in _torcao:
        def dobra(graus):
            p = Pose(armadura)
            corpo_do_arqueiro(p, 0, 0)
            falta = p.alcancar(lado, ARCO - MIRA * (CORDA_PUXADA if lado > 0 else 0), giro_na_arma(math.radians(graus)), COTOVELO[lado])
            return p.giros["mao_d" if lado > 0 else "mao_e"].to_quaternion().angle + 20 * falta
        _torcao[lado] = math.radians(min(range(0, 360, 5), key=dobra))
        print("TORCAO", lado, round(math.degrees(_torcao[lado])), "pulso", round(math.degrees(dobra(math.degrees(_torcao[lado])))))
    return _torcao[lado]


COTOVELO = {1: Vector((1, -0.35, 0.1)), -1: Vector((-0.5, -0.3, -1))}


def giro_na_arma(torcao):
    # Em repouso, a mão segura o cabo com o Z dele para a frente e o Y para baixo.
    return no_arco(torcao) @ Matrix.Rotation(-math.pi / 2, 3, "X").inverted()


def corpo_do_arqueiro(p, forca, coice):
    p.mover("quadril", y=-0.01 * forca, z=-0.03 - 0.012 * forca)
    p.girar("quadril", x=-2, y=1.5 * forca - 2 * coice)
    p.esticar("barriga", 1 + 0.03 * forca - 0.03 * coice)
    p.girar("peito", x=-3 + 3 * forca, y=2 * forca - 3 * coice, z=4 - 8 * forca)


def atirar(p, t):
    """Um tiro por volta: solta no começo, busca a flecha nas costas, encaixa, puxa e mira."""
    puxa = trilho(t, (0, 1), (0.02, 0), (ENCAIXA, 0), (PUXOU, 1), (1, 1))
    coice = trilho(t, (0, 0), (0.05, 1), (0.2, 0), (1, 0))
    busca = trilho(t, (0, 0), (0.06, 0), (PEGA, 1), (PEGA + 0.05, 1), (ENCAIXA, 0), (1, 0))
    corpo_do_arqueiro(p, trilho(t, (0, 1), (0.08, 0), (ENCAIXA, 0), (PUXOU, 1), (1, 1)), coice)
    p.girar("cabeca", x=3, y=2 * coice, z=52 - 10 * busca)
    balancar_barba(p, 4 * coice, 3 - 5 * coice + 2 * busca)
    torcoes = {lado: torcao_da_mao(p.armadura, lado) for lado in (1, -1)}
    perto = trilho(t, (0, 0), (0.2, 0), (ENCAIXA - 0.06, 1), (ENCAIXA + 0.04, 1), (PUXOU, 0), (1, 0))
    arco = ARCO + PERTO * perto + MIRA * 0.015 * coice
    p.girar("ombro_d", y=-10 * busca, z=12 * perto)
    p.girar("ombro_e", z=-12 * perto)
    FALTOU.append(p.alcancar(-1, arco, giro_na_arma(torcoes[-1]), COTOVELO[-1]))
    fechar_mao(p, -1, 1)
    # Depois de soltar, a mão segue um pouco para trás antes de subir para a aljava.
    na_corda = arco - MIRA * (CORDA_SOLTA + (CORDA_PUXADA - CORDA_SOLTA) * trilho(t, (0, 1), (0.05, 1.12), (0.16, 1), (ENCAIXA - 0.08, 0.1), (ENCAIXA, 0), (PUXOU, 1), (1, 1)))
    no_ombro = Vector((0.38, -0.12, 1.04))
    p_mao = na_corda.lerp(no_ombro, busca) + Vector((0.1, 0.02, 0.05)) * math.sin(math.pi * busca)
    # Longe da corda, a mão só acompanha o antebraço.
    na_flecha, giro = giro_na_arma(torcoes[1]).to_quaternion(), giro_na_arma(torcoes[1])
    solta = trilho(t, (0, 0), (0.05, 0), (0.16, 1), (ENCAIXA - 0.14, 1), (ENCAIXA - 0.02, 0), (1, 0))
    for _ in range(4):
        falta = p.alcancar(1, p_mao, giro, COTOVELO[1])
        reta = (p.ate("ombro_d").to_3x3() @ p.giros["braco_d"] @ p.giros["antebraco_d"]).to_quaternion()
        giro = na_flecha.slerp(reta, solta).to_matrix()
    FALTOU.append(falta)
    fechar_mao(p, 1, trilho(t, (0, 0.95), (0.03, 0.35), (PEGA - 0.04, 0.35), (PEGA + 0.02, 0.95), (1, 0.95)))
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado * 10)
    p.apoiar([(1, 0.21, -0.03, 0, 0, True), (-1, 0.21, 0.05, 0, 0, True)])


# A besta, atravessada na barriga: lugar da pega, para onde aponta e o lado de cima. É a pose aprovada em classes.py.
BESTA, MIRA_DA_BESTA = Vector((0.19, 0.5, 0.63)), Vector((-0.8, 0.6, 0.02)).normalized()
# Onde cada mão segura, no espaço da besta, e o eixo que ela envolve: a pega, atrás, e o braço de ferro do lado do corpo.
NA_BESTA = {1: (Vector((0, -0.08, 0)), Vector((0, 1, 0))), -1: (Vector((-0.3, 0.285, 0.022)), Vector((-0.68, -0.73, 0)))}
# Momentos: a mão desce à alavanca, arma a corda em dois puxões, chega às costas, põe a flecha e volta à pega. Repetidos em BestaNaMao.
NA_ALAVANCA, ARMADA, NAS_COSTAS, NO_TRILHO, DE_VOLTA = 0.12, 0.42, 0.56, 0.72, 0.82


def na_besta():
    cima = Vector((0, 0.12, 1))
    cima = (cima - MIRA_DA_BESTA * cima.dot(MIRA_DA_BESTA)).normalized()
    return Matrix((MIRA_DA_BESTA.cross(cima), MIRA_DA_BESTA, cima)).transposed()


def mao_na_besta(lado, torcao):
    """O giro da mão no espaço da besta: o cabo passa ao longo do Y da mão em repouso."""
    return Matrix.Rotation(torcao, 3, NA_BESTA[lado][1]) @ Vector((0, 1, 0)).rotation_difference(NA_BESTA[lado][1]).to_matrix()


def corpo_do_besteiro(p, coice=0.0, arma=0.0):
    p.mover("quadril", y=-0.012 * coice, z=-0.035 - 0.015 * arma)
    p.girar("quadril", x=-2 - 3 * coice)
    p.esticar("barriga", 1 - 0.03 * coice)
    p.girar("peito", x=-2 + 5 * arma - 4 * coice, z=5 * arma)


def torcao_na_besta(armadura, lado):
    """Como em torcao_da_mao: a mão fecha em volta do corpo da besta com o pulso o menos dobrado possível."""
    chave = ("besta", lado)
    if chave not in _torcao:
        def dobra(graus):
            p = Pose(armadura)
            corpo_do_besteiro(p)
            falta = p.alcancar(lado, BESTA + na_besta() @ NA_BESTA[lado][0], na_besta() @ mao_na_besta(lado, math.radians(graus)), COTOVELO_NA_BESTA[lado])
            return p.giros["mao_d" if lado > 0 else "mao_e"].to_quaternion().angle + 20 * falta
        _torcao[chave] = math.radians(min(range(0, 360, 5), key=dobra))
        print("TORCAO besta", lado, round(math.degrees(_torcao[chave])), "pulso", round(math.degrees(dobra(math.degrees(_torcao[chave])))))
    return _torcao[chave]


COTOVELO_NA_BESTA = {1: Vector((1, -0.6, -0.2)), -1: Vector((-0.8, 0.1, -0.7))}


def besta(p, t):
    """Um tiro por volta: solta no começo, arma a corda na alavanca, busca a flecha nas costas, põe no trilho e mira."""
    coice = trilho(t, (0, 0), (0.02, 1), (0.09, 0), (1, 0))
    # Dois puxões para baixo: 1 é o fim de cada um.
    meio = (NA_ALAVANCA + ARMADA) / 2
    puxa = trilho(t, (0, 0), (NA_ALAVANCA, 0), (meio - 0.04, 1), (meio, 0), (ARMADA - 0.04, 1), (ARMADA, 0.3), (ARMADA + 0.03, 0), (1, 0))
    olha = trilho(t, (0, 0), (0.05, 0), (NA_ALAVANCA, 1), (NO_TRILHO, 1), (DE_VOLTA + 0.04, 0), (1, 0))
    busca = trilho(t, (0, 0), (ARMADA, 0), (NAS_COSTAS - 0.02, 1), (NAS_COSTAS + 0.02, 1), (NO_TRILHO, 0), (1, 0))
    corpo_do_besteiro(p, coice, 0.4 * olha + 0.8 * puxa)
    p.girar("cabeca", x=3 - 10 * olha + 3 * coice, z=44 - 24 * olha - 8 * busca)
    balancar_barba(p, 5 * coice - 3 * puxa, 2 + 2 * puxa)
    eixos = na_besta()
    lugar = BESTA + MIRA_DA_BESTA * (-0.03 * coice) + Vector((0, 0, 0.02)) * puxa
    p.girar("ombro_d", y=-10 * busca, z=8 * olha)
    FALTOU.append(p.alcancar(-1, lugar + eixos @ NA_BESTA[-1][0], eixos @ mao_na_besta(-1, torcao_na_besta(p.armadura, -1)), COTOVELO_NA_BESTA[-1]))
    fechar_mao(p, -1, 0.9)
    # A mão de trás: pega, alavanca, costas, trilho e pega outra vez.
    pega, alavanca = NA_BESTA[1][0], Vector((0.02, -0.13, -0.085))
    na_arma = pega.lerp(alavanca, trilho(t, (0, 0), (0.05, 0), (NA_ALAVANCA, 1), (ARMADA, 1), (1, 1))) + Vector((0.01, -0.03, -0.09)) * puxa
    na_arma = na_arma.lerp(Vector((0.02, 0.05, 0.1)), trilho(t, (0, 0), (ARMADA, 0), (NAS_COSTAS, 1), (1, 1))).lerp(pega, trilho(t, (0, 0), (NO_TRILHO + 0.02, 0), (DE_VOLTA, 1), (1, 1)))
    p_mao = (lugar + eixos @ na_arma).lerp(Vector((0.38, -0.12, 1.04)), busca) + Vector((0.12, 0.04, 0.05)) * math.sin(math.pi * busca)
    firme = eixos @ mao_na_besta(1, torcao_na_besta(p.armadura, 1))
    solta = trilho(t, (0, 0), (0.05, 0), (NA_ALAVANCA, 0.5), (ARMADA, 0.5), (ARMADA + 0.06, 1), (NO_TRILHO + 0.02, 1), (DE_VOLTA, 0), (1, 0))
    giro = firme
    for _ in range(4):
        falta = p.alcancar(1, p_mao, giro, COTOVELO_NA_BESTA[1])
        reta = (p.ate("ombro_d").to_3x3() @ p.giros["braco_d"] @ p.giros["antebraco_d"]).to_quaternion()
        giro = firme.to_quaternion().slerp(reta, solta).to_matrix()
    FALTOU.append(falta)
    fechar_mao(p, 1, trilho(t, (0, 1), (0.05, 0.6), (NA_ALAVANCA, 1), (ARMADA, 1), (ARMADA + 0.05, 0.4), (NAS_COSTAS, 0.95), (NO_TRILHO, 0.95), (NO_TRILHO + 0.03, 0.4), (DE_VOLTA, 1), (1, 1)))
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado * (10 - 4 * olha))
    p.apoiar([(1, 0.2, -0.04, 0, 0, True), (-1, 0.2, 0.07, 0, 0, True)])


ANIMACOES = {"parado": (parado, 5.0), "andar": (andar, PASSOS["andar"][1]), "parado_mochila": (parado_mochila, 3.6),
             "andar_mochila": (andar_mochila, PASSOS["andar_mochila"][1]), "talhar": (talhar, 0.9), "serrar": (serrar, 3.0), "manivela": (girar_manivela, 2.0), "atirar": (atirar, 2.0), "besta": (besta, 4.0)}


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

def em_triangulos(malha):
    """O relevo assado só vale para a mesma divisão em triângulos que o jogo vai usar."""
    bm = bmesh.new()
    bm.from_mesh(malha)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(malha)
    bm.free()


def versao_leve(objeto, alvo):
    """Cópia com menos triângulos, para a câmera longe. Usa as mesmas texturas, e deixa de fora a grama solta."""
    leve = objeto.copy()
    leve.name = objeto.name + "Longe"
    leve.data = objeto.data.copy()
    leve.data.name = leve.name
    bpy.context.collection.objects.link(leve)
    bm = bmesh.new()
    bm.from_mesh(leve.data)
    tipo = bm.verts.layers.float["tipo"]
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if 4.2 < v[tipo] < 4.5], context="VERTS")
    bm.to_mesh(leve.data)
    bm.free()
    reduz = leve.modifiers.new("reduz", "DECIMATE")
    reduz.ratio = alvo / sum(len(p.vertices) - 2 for p in leve.data.polygons)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    leve.select_set(True)
    bpy.context.view_layer.objects.active = leve
    bpy.ops.object.modifier_move_to_index(modifier="reduz", index=0)
    bpy.ops.object.modifier_apply(modifier="reduz")
    em_triangulos(leve.data)
    print(f"LEVE {leve.name}: {sum(len(p.vertices) - 2 for p in leve.data.polygons)} triângulos")
    return leve


def exportar(caminho, objetos):
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in objetos:
        o.select_set(True)
    for trilha in objetos[0].animation_data.nla_tracks:
        trilha.mute = False
    os.makedirs(os.path.dirname(caminho), exist_ok=True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_animations=True,
                              export_animation_mode="NLA_TRACKS", export_skins=True, export_def_bones=False, export_tangents=True, export_vertex_color="ACTIVE", export_cameras=False, export_lights=False)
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
    linhas_da_folha = (("parado", "frente"), ("andar", "frente"), ("andar", "lado"), ("parado_mochila", "frente"), ("andar_mochila", "lado"), ("talhar", "frente"))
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


def versao_miuda(objetos, alvo):
    """O Gelmo inteiro numa malha só, sem esqueleto e sem textura, para quando ele tem poucos pontos de altura na tela."""
    copias = []
    for objeto in objetos:
        copia = objeto.copy()
        copia.data = objeto.data.copy()
        copia.modifiers.clear()
        copia.parent = None
        copia.matrix_world = Matrix.Identity(4)
        bpy.context.collection.objects.link(copia)
        copias.append(copia)
    with bpy.context.temp_override(active_object=copias[0], object=copias[0], selected_objects=copias, selected_editable_objects=copias):
        bpy.ops.object.join()
    miudo = copias[0]
    miudo.name = miudo.data.name = "GelmoMiudo"
    miudo.vertex_groups.clear()
    while len(miudo.data.materials) > 1:
        miudo.data.materials.pop()
    miudo.data.polygons.foreach_set("material_index", [0] * len(miudo.data.polygons))
    reduz = miudo.modifiers.new("Reduz", "DECIMATE")
    reduz.ratio = alvo / sum(len(f.vertices) - 2 for f in miudo.data.polygons)
    miudo.data = bpy.data.meshes.new_from_object(miudo.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    miudo.modifiers.clear()
    miudo.data.materials.clear()
    miudo.data.materials.append(criar_material("Miudo"))
    miudo.scale = (ESCALA,) * 3
    print("MIUDO", sum(len(f.vertices) - 2 for f in miudo.data.polygons), "triângulos")
    return miudo


def principal():
    argumentos = [os.path.abspath(a) for a in sys.argv[sys.argv.index("--") + 1:]]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = QUADROS_POR_SEGUNDO
    armadura = criar_esqueleto()
    partes = modelar()
    materiais = [criar_material("Corpo"), criar_material("Solido"), criar_material("Olhos"), criar_material("Faixa"), criar_material("Cristal", 1, CRISTAL), criar_material("Martelo")]
    objetos = [criar_objeto(p, armadura, m) for p, m in zip(partes, materiais)]
    armadura.scale = (ESCALA,) * 3
    pontos = np.array([p for parte in partes[:5] for p in parte.pontos]) * ESCALA
    tamanho = pontos.max(axis=0) - pontos.min(axis=0)
    print(f"GELMO {sum(p.triangulos() for p in partes)} triângulos {[(p.nome, p.triangulos()) for p in partes]}; {len(armadura.data.bones)} ossos; "
          f"largura {tamanho[0]:.2f}, fundo {tamanho[1]:.2f}, altura {pontos.max(axis=0)[2]:.2f}, pé em {pontos.min(axis=0)[2]:.3f}")
    ensinar_a_piscar(objetos[2])
    acoes = animar(armadura)
    conferir(armadura, acoes)
    print(f"FALTOU {max(FALTOU, default=0):.4f}")
    for objeto, tamanho_da_imagem in ((objetos[0], 1024), (objetos[1], 512), (objetos[3], 256)):
        pintar_textura(objeto, tamanho_da_imagem, armadura)
    exportar(argumentos[0], [armadura] + objetos + [versao_leve(objetos[0], 1500), versao_leve(objetos[1], 700), versao_miuda(objetos[:2] + [objetos[3]], 600)])
    if len(argumentos) > 2:
        bpy.ops.wm.save_as_mainfile(filepath=argumentos[2])
    if len(argumentos) > 1:
        fotografar(argumentos[1], armadura, acoes, objetos[5])


if __name__ == "__main__":
    principal()
