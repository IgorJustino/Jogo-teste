"""Cria o Gelmo no Blender: malha, esqueleto e animações. Modelo original, feito só por este script.

Uso, na raiz do projeto:
  blender --background --factory-startup --python ferramentas/gelmo.py -- godot/modelos/gelmo.glb [imagens.png] [gelmo.blend]

Segue docs/visao.md e docs/identidade-forja-de-cristal.md: 1,5 bloco de altura, 0,9 de largura com os braços,
até 6.000 triângulos. A forma, a cor e o relevo vêm da escultura de gelmo_bloco.py. No Blender, Z é para cima e o Gelmo olha para +Y; no jogo, vira -Z.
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
PELE, PALPEBRA, BARBA, CRISTAL = "cf7340", "b8562a", "5f8040", "ff9a2e"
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
    "avental": ("quadril", (0, 0.41, 0.46), (0, 0.44, 0.2)),
    "coxa_d": ("quadril", (0.15, 0, 0.36), (0.153, 0, 0.22)),
    "canela_d": ("coxa_d", (0.153, 0, 0.22), (0.157, 0, 0.09)),
    "pe_d": ("canela_d", (0.157, 0, 0.09), (0.157, 0.15, 0.05)),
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

    def juntar(self, bm, hexa, ossos, suave=True, contraste=0.22, vinco=180, pintura=None, no_lugar=False):
        """Vinco: dobra, em graus, a partir da qual a aresta fica marcada numa parte suave. Pintura: função que troca a cor num ponto, ou devolve None."""
        if AFASTAR_BRACOS and not no_lugar and all(o[:-2] in OSSOS_DO_BRACO for o in ossos):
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
TRONCO = ["quadril", "barriga", "peito"]


def na_barriga(z):
    """(y, largura, fundo) do corpo numa altura."""
    return tuple(float(np.interp(z, [a[1] for a in CORPO], [a[k] for a in CORPO])) for k in (0, 2, 3))


def monte(d, largura):
    """1 no centro, caindo macio até 0."""
    return math.exp(-(d / largura) ** 2)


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


# ---- O corpo leve ----

# Pedaço da escultura: triângulos no jogo e ossos que o movem. O ninho e os tufos entram na imagem do pedaço em que nasceram.
PEDACOS = {
    "tronco": (900, TRONCO), "cabeca": (420, ["cabeca"]), "nariz": (50, ["cabeca"]),
    "perna_d": (240, ["coxa_d", "canela_d", "pe_d"]), "braco_d": (300, ["ombro_d", "braco_d", "antebraco_d"]),
    "luva_d": (300, ["mao_d", "dedos_d", "pontas_d", "polegar_d"]), "alca_d": (240, TRONCO), "sobrancelha_d": (90, ["sobrancelha_d"]),
    "avental": (190, ["quadril", "avental"]), "cinto": (200, TRONCO), "bigode": (130, ["cabeca"]),
    "barba": (620, ["barba", "barba_ponta", "cabeca", "barba_d", "barba_e"]), "flores": (190, ["barba", "barba_ponta", "cabeca", "barba_d", "barba_e"]),
}
PEDACOS |= {nome[:-2] + "_e": (alvo, [o[:-2] + "_e" if o.endswith("_d") else o for o in ossos]) for nome, (alvo, ossos) in PEDACOS.items() if nome.endswith("_d")}
PUNHOS = {f"punho{s}": (90, ["antebraco" + s]) for s in ("_d", "_e")}


def esculpir():
    """A escultura inteira, no tamanho do esqueleto, separada por pedaço."""
    import gelmo_bloco as escultura
    escultura.MAT = escultura.materiais()
    escultura.nova_colecao("Escultura")
    escultura.modelar(False, True)
    bpy.context.view_layer.update()
    pedacos = {}
    for o in list(escultura.PERSONAGEM.objects):
        o.matrix_world = Matrix.Scale(escultura.MEDIDA, 4) @ o.matrix_world
        pedacos.setdefault({"ninho": "tronco"}.get(o["grupo"], o["grupo"]), []).append(o)
    bpy.context.view_layer.update()
    return escultura, pedacos


def reduzida(objetos, alvo):
    """Uma malha só com a forma dos objetos e poucos triângulos. As folhas ficam de fora: vão para a imagem."""
    bm, grade = bmesh.new(), bpy.context.evaluated_depsgraph_get()
    for o in objetos:
        if o.name.startswith("Folhas"):
            continue
        malha = bpy.data.meshes.new_from_object(o.evaluated_get(grade))
        malha.transform(o.matrix_world)
        bm.from_mesh(malha)
        bpy.data.meshes.remove(malha)
    malha = bpy.data.meshes.new("cheia")
    bm.to_mesh(malha)
    bm.free()
    o = bpy.data.objects.new("cheia", malha)
    bpy.context.collection.objects.link(o)
    reduz = o.modifiers.new("reduz", "DECIMATE")
    reduz.ratio = min(1, alvo / sum(len(p.vertices) - 2 for p in malha.polygons))
    pronta = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bm = bmesh.new()
    bm.from_mesh(pronta)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    for a in bm.edges:
        a.smooth = True
    bpy.data.objects.remove(o)
    return bm


def assar_escultura(objeto, pedacos, donos, tamanho, folga=.03):
    """Leva a cor, a sombra das dobras e o relevo da escultura para a imagem do corpo leve.
    Cada pedaço é assado longe dos outros, para o braço não sair pintado na barriga."""
    cena, malha = bpy.context.scene, objeto.data
    for o in bpy.context.selected_objects:
        o.select_set(False)
    objeto.select_set(True)
    bpy.context.view_layer.objects.active = objeto
    malha.uv_layers.new(name="UV")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=.004)
    bpy.ops.object.mode_set(mode="OBJECT")

    longe = {nome: Vector((k * 9.0, 0, 0)) for k, nome in enumerate(dict.fromkeys(donos))}
    lugares = [v.co.copy() for v in malha.vertices]
    for v, dono in zip(malha.vertices, donos):
        v.co += longe[dono]
    altos = [(o, longe[nome]) for nome in longe for o in pedacos[nome]]
    for o, d in altos:
        o.matrix_world = Matrix.Translation(d) @ o.matrix_world
        o.select_set(True)
    esqueleto, escala = objeto.modifiers.get("Esqueleto"), objeto.parent.scale.copy() if objeto.parent else None
    if esqueleto:
        esqueleto.show_viewport = esqueleto.show_render = False
        objeto.parent.scale = (1, 1, 1)
    bpy.context.view_layer.update()

    motor = cena.render.engine
    cena.render.engine = "CYCLES"
    cena.cycles.device = "CPU"
    cena.world = cena.world or bpy.data.worlds.new("Mundo")
    cena.world.light_settings.distance = folga * 3.3
    material = malha.materials[0]
    nos = material.node_tree.nodes
    alvo = nos.new("ShaderNodeTexImage")
    nos.active = alvo
    imagens = {}
    for nome, tipo, amostras in (("cor", "DIFFUSE", 4), ("sombra", "AO", 40), ("relevo", "NORMAL", 4)):
        imagens[nome] = alvo.image = bpy.data.images.new(f"{objeto.name.lower()}-{nome}", tamanho, tamanho)
        if nome != "cor":
            alvo.image.colorspace_settings.name = "Non-Color"
        cena.cycles.samples = amostras
        bpy.ops.object.bake(type=tipo, pass_filter={"COLOR"} if tipo == "DIFFUSE" else set(), use_selected_to_active=True, cage_extrusion=folga, max_ray_distance=folga * 3, margin=8)
    nos.remove(alvo)
    cena.render.engine = motor

    cor, sombra = (np.array(imagens[n].pixels[:], dtype=np.float32).reshape(-1, 4) for n in ("cor", "sombra"))
    # A sombra puxa para o quente: na pedra ela vira barro escuro, e não cinza.
    fecha = np.clip(.42 + .68 * sombra[:, :1], 0, 1)
    cor[:, :3] *= np.concatenate([fecha ** .8, fecha, fecha ** 1.2], 1)
    imagens["cor"].pixels.foreach_set(cor.ravel())
    imagens["cor"].update()
    bpy.data.images.remove(imagens["sombra"])
    for v, lugar in zip(malha.vertices, lugares):
        v.co = lugar
    for o, d in altos:
        o.matrix_world = Matrix.Translation(-d) @ o.matrix_world
        o.select_set(False)
    if esqueleto:
        esqueleto.show_viewport = esqueleto.show_render = True
        objeto.parent.scale = escala
    malha.update()
    usar_imagens(material, imagens["cor"], imagens["relevo"])


def sombrear(parte):
    """Escurece os vértices que ficam perto de outros pedaços: embaixo da barba, atrás do braço, sob o avental."""
    arvore, sorte = BVHTree.FromPolygons(parte.pontos, parte.faces), random.Random(1)
    rumos = [Vector((sorte.gauss(0, 1), sorte.gauss(0, 1), sorte.gauss(0, 1))).normalized() for _ in range(28)]
    normais = [Vector() for _ in parte.pontos]
    for f in parte.faces:
        a, b, c = (parte.pontos[i] for i in f[:3])
        n = (b - a).cross(c - a)
        for i in f:
            normais[i] += n
    luz = []
    for p, n in zip(parte.pontos, normais):
        n = n.normalized() if n.length else Vector((0, 0, 1))
        livres = [r if r.dot(n) > 0 else -r for r in rumos]
        luz.append(1 - .5 * sum(arvore.ray_cast(p + n * .012, r, .22)[0] is not None for r in livres) / len(livres))
    parte.cores = [np.array([luz[i]] * 3) * (.8 + .2 * min(1, parte.pontos[i].z / .8)) for f in parte.faces for i in f]


def modelar():
    """O corpo leve, ainda sem imagem, e a escultura de onde ela sai."""
    escultura, pedacos = esculpir()
    corpo, faixa, olhos, cristal = (Parte(n) for n in ("Corpo", "Faixa", "Olhos", "Cristal"))
    donos = {}
    for parte, lista in ((corpo, PEDACOS), (faixa, PUNHOS)):
        donos[parte.nome] = []
        for nome, (alvo, ossos) in lista.items():
            bm = reduzida(pedacos[nome], alvo)
            donos[parte.nome] += [nome] * len(bm.verts)
            parte.juntar(bm, "ffffff", ossos, contraste=0, no_lugar=True)
        sombrear(parte)
    for o in pedacos["olhos"]:
        brilho = o.name.startswith("Brilho")
        bm = reduzida([o], 40 if brilho else 110)
        meio = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
        (LUZES if brilho else PALPEBRAS).append((len(olhos.pontos), len(olhos.pontos) + len(bm.verts), meio))
        olhos.juntar(bm, "ffffff" if brilho else OLHO, ["cabeca"], contraste=0)
    semente = pedacos["semente"][0]
    bm = escultura.gomos(.058, .092, 6, 4, 11)
    dentro = {v.index: math.hypot(v.co.x, v.co.y / .75) for v in bm.verts}
    fundo = [abs(math.sin(math.atan2(v.co.y / .75, v.co.x) * 3)) < .3 for v in bm.verts]
    bm.transform(semente.matrix_world)
    onde = [v.co.copy() for v in bm.verts]
    cristal.juntar(bm, CRISTAL, TRONCO, contraste=0, pintura=lambda p: SULCO if fundo[min(range(len(onde)), key=lambda i: (onde[i] - p).length_squared)] else CRISTAL)
    return (corpo, faixa, olhos, cristal), pedacos, donos


def montar(armadura):
    """O Gelmo pronto, com esqueleto e imagens: Corpo, Faixa (os punhos), Olhos e Cristal (a semente)."""
    partes, pedacos, donos = modelar()
    objetos = [criar_objeto(p, armadura, criar_material(p.nome, 1, CRISTAL if p.nome == "Cristal" else None)) for p in partes]
    for objeto, tamanho in ((objetos[0], TAMANHO_DA_IMAGEM), (objetos[1], 256)):
        assar_escultura(objeto, pedacos, donos[objeto.name], tamanho)
    for lista in pedacos.values():
        for o in lista:
            bpy.data.objects.remove(o)
    ensinar_a_piscar(objetos[2])
    return objetos


def ferramentas():
    """Machado, picareta e martelo de pedra, na mão direita. O jogo mostra o que serve ao trabalho."""
    import equipamentos as e
    prontas = []
    for nome, fazer in (("Machado", e.machado_de_pedra), ("Picareta", e.picareta_de_pedra), ("Martelo", e.martelo_de_pedra)):
        p = e.Peca(nome)
        fazer(p)
        p.pontos = [e.na_mao(1) @ v for v in p.pontos]
        p.ossos, p.tipos = [["mao_d"]] * len(p.pontos), [5] * len(p.pontos)
        prontas.append(p)
    return prontas


TAMANHO_DA_IMAGEM = 1024
# Pontos de cada olho, e do ponto de luz dele, na malha dos olhos: (primeiro, último, centro).
PALPEBRAS = []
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

    usar_imagens(material, *imagens)
    return imagens


def usar_imagens(material, imagem_da_cor, imagem_do_relevo):
    """A cor por vértice continua valendo; a imagem a multiplica."""
    nos, liga = material.node_tree.nodes, material.node_tree.links.new
    base = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
    vertices = next(n for n in nos if n.type == "VERTEX_COLOR")
    cor, relevo = nos.new("ShaderNodeTexImage"), nos.new("ShaderNodeTexImage")
    cor.image, relevo.image = imagem_da_cor, imagem_do_relevo
    vezes, normal = nos.new("ShaderNodeMix"), nos.new("ShaderNodeNormalMap")
    vezes.data_type, vezes.blend_type = "RGBA", "MULTIPLY"
    vezes.inputs["Factor"].default_value = 1
    liga(vertices.outputs["Color"], vezes.inputs[6])
    liga(cor.outputs["Color"], vezes.inputs[7])
    liga(vezes.outputs[2], base.inputs["Base Color"])
    liga(relevo.outputs["Color"], normal.inputs["Color"])
    liga(normal.outputs["Normal"], base.inputs["Normal"])


def ensinar_a_piscar(olhos):
    """Forma "piscar": o olho se fecha num risco. O jogo mistura de 0 a 1, em qualquer animação."""
    olhos.shape_key_add(name="Base")
    fechado = olhos.shape_key_add(name="piscar")
    for primeiro, ultimo, centro in PALPEBRAS:
        for i in range(primeiro, ultimo):
            co = fechado.data[i].co
            fechado.data[i].co = Vector((centro.x + (co.x - centro.x) * 1.12, co.y, centro.z - .012 + (co.z - centro.z) * .14))
    # O ponto de luz recua para dentro do olho.
    for primeiro, ultimo, centro in LUZES:
        for i in range(primeiro, ultimo):
            fechado.data[i].co = centro - Vector((0, .03, 0))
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
                if lugar[2] < -0.6:
                    raise ValueError("o pé de apoio ficou longe demais do quadril: encurte o passo")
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
    # A luva é grossa: fecha menos do que a mão que há dentro dela.
    p.girar("dedos" + s, y=lado * 58 * quanto)
    p.girar("pontas" + s, y=lado * 62 * quanto)
    p.girar("polegar" + s, z=lado * 50 * quanto, x=-14 * quanto)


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
PASSOS = {"andar": (2.5, 0.5, 0.35, 0.18, 0.12), "andar_mochila": (1.8, 0.56, 0.5, 0.17, 0.055), "correr": (3.5, 0.44, 0.24, 0.2, 0.17), "passear": (1.3, 0.84, 0.6, 0.2, 0.05), "empurrar": (1.4, 0.68, 0.55, 0.1, 0.055)}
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


def em_pe(p, abertura=0.157, recuo=0.0):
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
    passada(p, t, passo, 0.145)


def correr(p, t):
    """Atrás do inimigo: corpo jogado para a frente, cotovelos dobrados, braços largos e um salto a cada passo."""
    passo = PASSOS["correr"]
    corpo, cabeca, barba = (baque(t, passo, a) for a in (0, ATRASO_CABECA, ATRASO_BARBA))
    lateral = math.cos((t - 0.17) * math.tau)
    giro = math.cos(t * math.tau)
    p.mover("quadril", x=0.014 * lateral, y=0.04, z=-0.012 - 0.048 * corpo)
    p.girar("quadril", x=-13 - 3 * corpo, y=-4 * lateral, z=12 * giro)
    p.esticar("barriga", 0.975 - 0.09 * corpo)
    p.girar("peito", x=-12 - 4 * corpo, y=4 * lateral, z=-26 * giro)
    p.girar("cabeca", x=21 - 5 * cabeca, y=-2 * lateral, z=14 * giro)
    balancar_barba(p, 8 + 14 * barba, 6 * giro)
    for lado, s, fase in ((1, "_d", 0.5), (-1, "_e", 0.0)):
        vai = ciclo(t + fase, (0.03, 1), (0.28, 0.1), (0.53, -1), (0.78, -0.1))
        p.girar("ombro" + s, y=-lado * 6 * cabeca)
        p.girar("braco" + s, x=8 + 60 * vai, y=-lado * 16)
        p.girar("antebraco" + s, x=86 + 14 * vai, z=lado * 12)
        fechar_mao(p, lado, 1)
        p.girar("sobrancelha" + s, y=lado * 8)
    passada(p, t, passo, 0.14)


def virar(p, t):
    """Muda de lado sem sair do lugar: um pé de cada vez sai do chão."""
    sobe = onda(t)
    p.mover("quadril", x=-0.012 * sobe, z=-0.02 - 0.008 * abs(sobe))
    p.girar("quadril", y=2 * sobe)
    p.girar("peito", y=-2 * sobe)
    balancar_barba(p, 3 * abs(sobe), 4 * sobe)
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("braco" + s, x=8 + 8 * lado * sobe, y=-lado * 8)
        p.girar("antebraco" + s, x=24)
        fechar_mao(p, lado, 0.35)
    p.apoiar([(lado, 0.16, 0, 0.09 * max(0, lado * sobe), -18 * max(0, lado * sobe), lado * sobe <= 0) for lado in (1, -1)])


def segurar_na_frente(p, balanco=0.0):
    """As duas mãos por baixo e pelos lados de uma peça, à frente da barriga."""
    for lado, s in ((1, "_d"), (-1, "_e")):
        FALTOU.append(p.alcancar(lado, Vector((lado * .34, .39, .61 + balanco)), Matrix.Rotation(math.radians(62), 3, "X"), Vector((lado * .9, -.4, -.3))))
        fechar_mao(p, lado, 0.35)


def parado_maos(p, t):
    respira = onda(t, 0, 2)
    p.mover("quadril", y=-0.015, z=-0.018 + 0.003 * respira)
    p.girar("quadril", x=3)
    p.esticar("barriga", 1 + 0.018 * respira)
    p.girar("peito", x=3 + respira)
    p.girar("cabeca", x=-4, z=14 * onda(t, 0.1))
    balancar_barba(p, 2 * respira, 0)
    segurar_na_frente(p, 0.006 * respira)
    em_pe(p, 0.165)


def andar_maos(p, t):
    """Passo de quem leva uma peça nas mãos: curto, com o corpo para trás para contrabalançar."""
    passo = PASSOS["andar_mochila"]
    corpo, cabeca, barba = (baque(t, passo, a) for a in (0, ATRASO_CABECA, ATRASO_BARBA))
    lateral, giro = math.cos((t - 0.22) * math.tau), math.cos(t * math.tau)
    p.mover("quadril", x=0.024 * lateral, y=-0.01, z=-0.035 - 0.022 * corpo)
    p.girar("quadril", x=2 - corpo, y=-4.5 * lateral, z=5 * giro)
    p.esticar("barriga", 0.975 - 0.05 * corpo)
    p.girar("peito", x=4 - 2 * corpo, y=3.5 * lateral, z=-6 * giro)
    p.girar("cabeca", x=-3 - 3 * cabeca, y=-2 * lateral)
    balancar_barba(p, 3 + 6 * barba, 3 * giro)
    segurar_na_frente(p, -0.025 * corpo)
    passada(p, t, passo, 0.145)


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
    passada(p, t, passo, 0.145)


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


def golpe_e_volta(q):
    """Os mesmos tempos em todo golpe, em 27 partes: arma até a 11, segura no alto até a 14, bate na 17 e volta a partir da 20.
    O jogo solta o som e as lascas na 17. Devolve quanto está armado e quanto está batido."""
    return trilho(q, (0, .12), (11, 1), (14, 1), (17, 0), (20, 0), (27, .12)), trilho(q, (0, 0), (15, 0), (17, 1), (20, .9), (27, 0))


def cortar(p, t):
    """Machado de lado: o corpo inteiro torce para a direita e volta, e a lâmina entra na horizontal no tronco à frente."""
    # O golpe dura 1 s e acerta aos 0,42 s: a simulação conta o dano nesse instante (InstanteDoGolpe, em Colonia.Corte.cs).
    q = t / .42 * 17 if t < .42 else 17 + (t - .42) / .58 * 10
    arma, bate = golpe_e_volta(q)
    tranco = trilho(q, (0, 0), (17, 0), (18.5, 1), (21, -.3), (27, 0))
    p.mover("quadril", x=.03 * arma - .03 * bate, y=-.01 + .035 * bate, z=-.03 - .02 * bate)
    p.girar("quadril", x=-4 - 4 * bate, y=-3 * arma, z=4 - 22 * arma + 8 * bate)
    p.girar("barriga", z=2 - 10 * arma + 5 * bate)
    p.girar("peito", x=-6 - 3 * bate, y=-4 * arma + 3 * bate, z=4 - 22 * arma + 12 * bate)
    p.girar("cabeca", x=-2 + 3 * tranco, z=-6 + 46 * arma - 18 * bate)
    balancar_barba(p, 7 * tranco, 9 * arma - 7 * bate)
    p.girar("ombro_d", z=6 * bate - 8 * arma, y=-6 * arma)
    volta = math.radians(30 + 74 * arma)
    raio = .50 + .13 * arma
    palma = Vector((math.sin(volta) * raio, math.cos(volta) * raio, .60 + .20 * arma - .012 * tranco))
    giro = Matrix.Rotation(math.radians(8 - 138 * arma), 3, "Z") @ Matrix.Rotation(math.radians(90 - 12 * arma), 3, "Y")
    FALTOU.append(p.alcancar(1, palma, giro, Vector((.5, -.6, -.6))))
    fechar_mao(p, 1, 1)
    # O outro braço abre para o lado contrário, para equilibrar.
    p.girar("braco_e", x=14 + 26 * arma - 34 * bate, y=22 + 12 * arma)
    p.girar("antebraco_e", x=46 + 14 * arma)
    fechar_mao(p, -1, .7)
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado * (9 + 8 * bate))
    p.apoiar([(1, .185, -.07, 0, 0, True), (-1, .185, .09, 0, 0, True)])


def minerar(p, t):
    """Picareta por cima da cabeça: sobe com o corpo esticado e desce com o peso da barriga."""
    arma, bate = golpe_e_volta(t * 27)
    tranco = trilho(t * 27, (0, 0), (17, 0), (18.5, 1), (21, -.35), (27, 0))
    p.mover("quadril", y=-.025 * arma + .045 * bate, z=-.03 + .02 * arma - .055 * bate)
    p.girar("quadril", x=-5 + 10 * arma - 11 * bate, z=-5 * arma)
    p.esticar("barriga", 1 + .06 * arma - .09 * bate)
    p.girar("peito", x=-7 + 16 * arma - 13 * bate, z=5 - 14 * arma + 4 * bate)
    p.girar("cabeca", x=3 - 12 * arma + 6 * bate + 4 * tranco, z=-3 + 10 * arma)
    balancar_barba(p, 7 * arma + 13 * tranco, 0)
    p.girar("ombro_d", y=-12 * arma)
    volta = math.radians(-24 + 146 * arma)
    # A mão anda num arco em volta do ombro.
    palma = Vector((.36 + .05 * arma, .02 + .42 * math.cos(volta * .82), .66 + .42 * math.sin(volta * .82)))
    FALTOU.append(p.alcancar(1, palma, Matrix.Rotation(volta, 3, "X"), Vector((.75, -.6, -.2))))
    fechar_mao(p, 1, 1)
    p.girar("braco_e", x=20 + 40 * arma - 40 * bate, y=16)
    p.girar("antebraco_e", x=50 + 10 * arma)
    fechar_mao(p, -1, .7)
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado * (9 + 8 * bate))
    p.apoiar([(1, .175, -.06, 0, 0, True), (-1, .175, .09, 0, 0, True)])


def plantar(p, t):
    """Agachado: cava com as duas mãos, põe a semente no buraco e bate a terra."""
    cava = trilho(t, (0, 1), (.4, 1), (.48, 0), (.94, 0), (1, 1))
    semeia = trilho(t, (0, 0), (.4, 0), (.5, 1), (.56, 1), (.64, 0), (1, 0))
    assenta = trilho(t, (0, 0), (.64, 0), (.7, 1), (.94, 1), (1, 0))
    enxada = math.sin(t / .4 * 2 * math.tau) * cava
    palmada = max(0, math.sin((t - .7) / .24 * 2.5 * math.tau)) * assenta if .7 < t < .94 else 0
    p.mover("quadril", y=-.07, z=-.155 + .008 * enxada - .008 * palmada)
    p.girar("quadril", x=-34 - 1.5 * enxada, z=2 * enxada)
    p.girar("avental", x=62)
    p.girar("barriga", x=-9)
    p.girar("peito", x=-31 + 12 * semeia - 2 * palmada, z=5 * enxada)
    p.girar("cabeca", x=30 - 3 * palmada, z=-3 * enxada + 5 * semeia)
    balancar_barba(p, 10 + 3 * palmada, 3 * enxada)
    for lado, s in ((1, "_d"), (-1, "_e")):
        puxa = lado * enxada
        cavando = Vector((lado * .20, .58 + .05 * puxa, .16 + .035 * max(0, -puxa)))
        # Na hora da semente, a mão direita vem do bolso do avental; a outra segura a beira do buraco.
        busca = Vector((.27, .56 - .05 * semeia, .17 + .16 * semeia)) if lado > 0 else Vector((-.24, .57, .16))
        batendo = Vector((lado * .17, .59, .15 + .07 * palmada))
        alvo = cavando * cava + busca * (1 - cava) * (1 - assenta) + batendo * assenta * (1 - cava)
        inclina = 14 * cava + 25 * (1 - cava) * (1 - assenta) + 66 * assenta * (1 - cava)
        FALTOU.append(p.alcancar(lado, alvo, Matrix.Rotation(math.radians(lado * 8), 3, "Z") @ Matrix.Rotation(math.radians(inclina), 3, "X"), Vector((lado * .7, -.6, .2))))
        fechar_mao(p, lado, .35 * cava + (.85 if lado > 0 else .3) * semeia + .05)
        p.girar("sobrancelha" + s, y=lado * (3 + 5 * cava))
    p.apoiar([(1, .19, -.09, 0, -14, True), (-1, .19, .05, 0, 0, True)])


def colher(p, t, quanto=1.0):
    """Uma mão puxa enquanto a outra volta ao pé da planta. quanto vai de 0, em pé, a 1, abaixado colhendo."""
    lado_, sobe = math.sin(t * math.tau), abs(math.sin(t * math.tau))
    p.mover("quadril", x=.02 * lado_ * quanto, y=-.05 * quanto, z=(-.11 + .025 * sobe) * quanto)
    p.girar("avental", x=34 * quanto)
    p.girar("quadril", x=(-25 + 5 * sobe) * quanto, y=2 * lado_ * quanto, z=5 * lado_ * quanto)
    p.girar("peito", x=(-26 + 9 * sobe) * quanto, z=9 * lado_ * quanto)
    p.girar("cabeca", x=(25 - 6 * sobe) * quanto, z=-9 * lado_ * quanto)
    balancar_barba(p, (8 * math.cos(t * 2 * math.tau) + 4) * quanto, 4 * lado_ * quanto)
    for lado, s, fase in ((1, "_d", 0.0), (-1, "_e", .5)):
        u = t + fase
        x = ciclo(u, (0, .20), (.14, .20), (.4, .33), (.62, .38), (.82, .27))
        y = ciclo(u, (0, .575), (.14, .585), (.4, .40), (.62, .33), (.82, .47))
        z = ciclo(u, (0, .30), (.14, .27), (.4, .56), (.62, .50), (.82, .39))
        solta = Vector((lado * PALMA.x, PALMA.y, PALMA.z))
        alvo = solta.lerp(Vector((lado * x, y, z)), quanto)
        giro = ciclo(u, (0, 34), (.14, 28), (.4, 84), (.62, 62), (.82, 48)) * quanto
        FALTOU.append(p.alcancar(lado, alvo, Matrix.Rotation(math.radians(giro), 3, "X"), Vector((lado * .7, -.7, -.3))))
        fechar_mao(p, lado, ciclo(u, (0, .1), (.14, .75), (.4, 1), (.62, .4), (.82, .05)) * quanto + .25 * (1 - quanto))
        p.girar("sobrancelha" + s, y=lado * 4 * quanto)
    p.apoiar([(1, .157 + .023 * quanto, -.06 * quanto, 0, 0, True), (-1, .157 + .023 * quanto, .07 * quanto, 0, 0, True)])


def colher_comeco(p, t):
    """Abaixa até a planta e acaba na pose em que "colher" começa."""
    colher(p, 0, trilho(t, (0, 0), (1, 1)))


def colher_fim(p, t):
    colher(p, 0, trilho(t, (0, 1), (1, 0)))


def passear(p, t):
    """Passo de quem não tem pressa: corpo em pé, braços soltos e a cabeça olhando a paisagem."""
    passo = PASSOS["passear"]
    corpo, barba = baque(t, passo), baque(t, passo, ATRASO_BARBA)
    lateral, giro = math.cos((t - 0.2) * math.tau), math.cos(t * math.tau)
    p.mover("quadril", x=0.018 * lateral, z=-0.012 - 0.014 * corpo)
    p.girar("quadril", x=-1 - corpo, y=-3.5 * lateral, z=6 * giro)
    p.esticar("barriga", 0.995 - 0.03 * corpo)
    p.girar("peito", x=1 - 1.5 * corpo, y=4.5 * lateral, z=-12 * giro)
    p.girar("cabeca", x=1 - 2 * corpo, y=-2 * lateral, z=6 * giro)
    balancar_barba(p, 4 * barba, 3 * giro)
    for lado, s, fase in ((1, "_d", 0.5), (-1, "_e", 0.0)):
        vai = ciclo(t + fase, (0.03, 1), (0.28, 0.1), (0.53, -1), (0.78, -0.1))
        p.girar("braco" + s, x=4 + 22 * vai, y=-lado * 8)
        p.girar("antebraco" + s, x=20 + 12 * vai)
        fechar_mao(p, lado, 0.35)
    passada(p, t, passo, 0.15)


def corpo_no_chao(p, t, respira=0.0, olhar=0.0, balanca=0.0):
    """De 0, deitado de costas, a 0,5, sentado, e a 1, em pé. O jogo escolhe o ponto; de trás para a frente, ele senta."""
    p.mover("quadril", y=trilho(t, (0, -.36), (.3, -.34), (.5, -.29), (.62, -.24), (.78, -.07), (1, 0)),
            z=trilho(t, (0, -.06), (.2, -.09), (.42, -.185), (.5, -.19), (.62, -.17), (.78, -.15), (1, -.014)))
    p.girar("quadril", x=trilho(t, (0, 90), (.08, 90), (.2, 74), (.42, 6), (.5, 8), (.64, -30), (.8, -28), (1, 0)))
    p.girar("barriga", x=trilho(t, (0, 0), (.16, -9), (.36, -6), (.5, -4), (.7, -8), (1, 0)))
    p.girar("peito", x=trilho(t, (0, 0), (.16, -20), (.36, -12), (.5, -5), (.68, -14), (.82, -10), (1, 0)) + 1.5 * respira)
    p.girar("cabeca", x=trilho(t, (0, 0), (.14, -24), (.34, -10), (.5, 0), (.66, 24), (.82, 18), (1, 0)) - 1.5 * respira, y=3 * balanca, z=22 * olhar)
    p.esticar("barriga", 1 + .022 * respira)
    p.girar("avental", x=trilho(t, (0, 0), (.3, 34), (.5, 60), (.7, 58), (1, 0)))
    balancar_barba(p, trilho(t, (0, 0), (.2, 14), (.5, 3), (.7, 14), (1, 0)) + 2 * respira, 3 * balanca - 4 * olhar)
    for lado, s in ((1, "_d"), (-1, "_e")):
        # Deitado, joga os braços para a frente para se sentar; sentado, descansa as mãos nas pernas; para ficar em pé, empurra os joelhos.
        p.girar("braco" + s, x=trilho(t, (0, 5), (.18, 62), (.36, 40), (.5, 30), (.66, 44), (.8, 34), (1, 5)), y=-lado * trilho(t, (0, 6), (.3, 12), (.5, 9), (.7, 14), (1, 6)))
        p.girar("antebraco" + s, x=trilho(t, (0, 16), (.2, 30), (.5, 30), (.66, 62), (.8, 58), (1, 16)))
        fechar_mao(p, lado, trilho(t, (0, .3), (.2, .8), (.5, .2), (.7, .5), (1, .3)))
        p.girar("sobrancelha" + s, y=lado * trilho(t, (0, 0), (.2, 7), (.42, 0), (.5, 0), (.7, 6), (1, 0)))
        p.girar("barba" + s, x=0)
    frente = trilho(t, (0, .07), (.24, .04), (.44, .02), (.5, .02), (.62, -.02), (.8, 0), (1, 0))
    alto, ponta = trilho(t, (0, .22), (.2, .2), (.42, 0), (1, 0)), trilho(t, (0, 88), (.2, 70), (.42, 30), (.5, 30), (.62, 0), (1, 0))
    p.apoiar([(lado, trilho(t, (0, .157), (.45, .2), (.7, .19), (1, .157)), frente, alto, ponta + 7 * balanca * lado * (abs(t - .5) < .01), t > .9) for lado in (1, -1)])


def sentado(p, t):
    olhar = ciclo(t, (0, 0), (0.12, 0), (0.22, 1), (0.4, 0.8), (0.52, -0.1), (0.7, -0.9), (0.86, -0.7))
    corpo_no_chao(p, .5, onda(t, 0, 3), olhar, onda(t, .1, 2))


# A barra do carrinho, em blocos, vista de quem empurra: à frente e do chão. ferramentas/trilho.py usa as mesmas medidas.
BARRA_Y, BARRA_Z, BARRA_X = 0.6, 0.66, 0.27


def empurrar(p, t):
    """Inclinado sobre a barra do carrinho: as mãos não saem dela, e o peso do corpo entra a cada passada."""
    passo = PASSOS["empurrar"]
    corpo, barba = baque(t, passo), baque(t, passo, ATRASO_BARBA)
    lateral, giro = math.cos((t - 0.2) * math.tau), math.cos(t * math.tau)
    p.mover("quadril", x=0.014 * lateral, y=-0.05, z=-0.035 - 0.014 * corpo)
    p.girar("quadril", x=-19 - 1.5 * corpo, y=-3 * lateral, z=5 * giro)
    p.esticar("barriga", 0.985 - 0.03 * corpo)
    p.girar("peito", x=-13 - 2 * corpo, y=3.5 * lateral, z=-8 * giro)
    p.girar("cabeca", x=22 - 1.5 * corpo, y=-2 * lateral, z=3 * giro)
    p.girar("avental", x=20)
    balancar_barba(p, 7 + 5 * barba, 3 * giro)
    passada(p, t, passo, 0.16)  # Antes dos braços: ela pode descer o corpo.
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("ombro" + s, z=lado * 8)
        # Punho em volta da barra: dedos para a frente e palma para baixo.
        mao = Matrix.Rotation(math.radians(-lado * 80), 3, "Y") @ Matrix.Rotation(math.radians(72), 3, "X")
        FALTOU.append(p.alcancar(lado, Vector((lado * BARRA_X, BARRA_Y, BARRA_Z)) / ESCALA, mao, Vector((lado * 0.8, -0.5, -0.5))))
        fechar_mao(p, lado, 0.9)
        p.girar("sobrancelha" + s, y=lado * (7 + 2 * corpo))


# Partes do pulo: agacha, sai do chão e pousa. O jogo levanta e avança o Gelmo nos mesmos momentos (Pulo, em VisualColonia.cs).
SAIU, POUSOU = .2, .76


def pular(sobe, carga):
    def anima(p, t):
        fundo = .45 if carga else 1
        agacha = trilho(t, (0, 0), (.13, 1 if sobe else .55), (SAIU + .05, -.25), (POUSOU - .06, 0), (POUSOU + .08, .75 if sobe else 1), (1, 0))
        encolhe = trilho(t, (0, 0), (SAIU, 0), (.42, 1), (POUSOU - .04, 0), (1, 0)) * (1 if sobe else .55)
        abre = trilho(t, (0, 0), (SAIU, .3), (.45, 1), (POUSOU, .7), (1, 0))
        no_ar = SAIU < t < POUSOU
        p.mover("quadril", y=-.02 * agacha, z=-.012 - .085 * max(0, agacha) + .01 * max(0, -agacha))
        p.girar("quadril", x=(-7 if carga else -4) - 13 * max(0, agacha) - (9 if sobe else -5) * encolhe)
        p.esticar("barriga", 1 - .09 * agacha)
        p.girar("peito", x=(-6 if carga else -3) - 8 * max(0, agacha) + (4 if sobe else 0) * abre)
        p.girar("avental", x=16 * max(0, agacha) + 24 * encolhe)
        p.girar("cabeca", x=6 + 8 * max(0, agacha) + (5 if sobe else -9) * abre)
        balancar_barba(p, 4 + 12 * agacha - (14 if sobe else -18) * trilho(t, (0, 0), (SAIU, 0), (.4, 1), (POUSOU, .2), (1, 0)), 0)
        if carga:
            segurar_alcas(p, -1.2 * agacha, 0)
        else:
            for lado, s in ((1, "_d"), (-1, "_e")):
                p.girar("braco" + s, x=6 - 34 * max(0, agacha) + (58 if sobe else 22) * abre, y=-lado * (8 + (16 if sobe else 46) * abre))
                p.girar("antebraco" + s, x=30 + 26 * abre)
                fechar_mao(p, lado, .8 if sobe else .35)
        for lado, s in ((1, "_d"), (-1, "_e")):
            p.girar("sobrancelha" + s, y=lado * (5 * agacha if sobe else -6 * abre))
        ponta = -34 * trilho(t, (0, 0), (SAIU - .05, 0), (SAIU + .04, 1), (.45, .3), (POUSOU, 0), (1, 0))
        p.apoiar([(lado, .165, (.05 if sobe else .02) * encolhe - .02 * lado * abre, .15 * encolhe * (1 if lado > 0 or not sobe else .8), ponta, not no_ar) for lado in (1, -1)])
    return anima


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


def curvar(p, quanto):
    """O corpo desce e se dobra para a frente, como em plantar: 0 em pé, 1 agachado."""
    p.mover("quadril", y=-.07 * quanto, z=-.015 - .14 * quanto)
    p.girar("quadril", x=-32 * quanto)
    p.girar("avental", x=60 * quanto)
    p.girar("barriga", x=-9 * quanto)
    p.girar("peito", x=-27 * quanto)
    p.girar("cabeca", x=27 * quanto)


def pegar(p, t):
    """Agacha, fecha as duas mãos no item e começa a levantar. Dura o tempo de pegar no jogo (DuracaoDoManuseio)."""
    desce = trilho(t, (0, 0), (.55, 1), (.72, 1), (1, .3))
    curvar(p, desce)
    balancar_barba(p, 9 * desce, 0)
    for lado, s in ((1, "_d"), (-1, "_e")):
        solta = Vector((lado * PALMA.x, PALMA.y, PALMA.z))
        alvo = solta.lerp(Vector((lado * .18, .51, .18)), desce)
        FALTOU.append(p.alcancar(lado, alvo, Matrix.Rotation(math.radians(40 * desce), 3, "X"), Vector((lado * .8, -.6, -.1))))
        fechar_mao(p, lado, trilho(t, (0, .2), (.45, 0), (.68, 1), (1, 1)))
        p.girar("sobrancelha" + s, y=lado * 5 * desce)
    p.apoiar([(1, .19, -.08, 0, 0, True), (-1, .19, .07, 0, 0, True)])


# Por altura do que se constrói: onde o martelo bate, onde a mão sobe, o giro dele na batida e armado, quanto se curva e onde a outra mão apoia.
MARTELADAS = {"baixo": ((.17, .52, .35), (.38, .34, .84), -38, 48, .75, (-.24, .47, .30)),
              "meio": ((.17, .48, .70), (.42, .22, 1.08), -8, 82, .08, (-.26, .45, .66)),
              "alto": ((.24, .38, 1.02), (.48, .12, 1.22), 24, 104, -.12, (-.28, .36, .94))}


def martelar(altura):
    bate_em, arma_em, giro_na_batida, giro_armado, curva, apoio = MARTELADAS[altura]

    def anima(p, t):
        """Martelo na peça à frente, com a outra mão escorando. Os tempos são os de todo golpe."""
        arma, bate = golpe_e_volta(t * 27)
        tranco = trilho(t * 27, (0, 0), (17, 0), (18.5, 1), (21, -.35), (27, 0))
        curvar(p, curva + .05 * bate)
        p.girar("quadril", z=-4 * arma)
        p.girar("peito", x=9 * arma - 4 * bate, z=4 - 16 * arma + 5 * bate)
        p.girar("cabeca", x=-6 * arma + 3 * tranco, z=-3 + 12 * arma)
        balancar_barba(p, 5 * arma + 10 * tranco, 0)
        p.girar("ombro_d", y=-12 * arma)
        palma = Vector(bate_em).lerp(Vector(arma_em), arma) + Vector((0, 0, .035 * tranco * (1 - arma)))
        volta = math.radians(giro_na_batida + (giro_armado - giro_na_batida) * arma)
        FALTOU.append(p.alcancar(1, palma, Matrix.Rotation(volta, 3, "X"), Vector((.8, -.5, -.3))))
        fechar_mao(p, 1, 1)
        FALTOU.append(p.alcancar(-1, Vector(apoio) + Vector((0, .012 * tranco, 0)), Matrix.Rotation(math.radians(38), 3, "X"), Vector((-.8, -.5, -.2))))
        fechar_mao(p, -1, .15)
        for lado, s in ((1, "_d"), (-1, "_e")):
            p.girar("sobrancelha" + s, y=lado * (9 + 7 * bate))
        p.apoiar([(1, .18, -.07, 0, 0, True), (-1, .18, .09, 0, 0, True)])
    return anima


def escalar(p, t):
    """Subida de escada: a mão de um lado sobe junto com o pé do outro. Para descer, o jogo toca de trás para a frente."""
    lado_ = math.sin(t * math.tau)
    p.mover("quadril", x=.028 * lado_, y=.03, z=.01 + .018 * math.cos(t * 2 * math.tau))
    p.girar("quadril", x=-6, y=-4 * lado_, z=6 * lado_)
    p.girar("peito", x=-5, y=5 * lado_, z=-9 * lado_)
    p.girar("cabeca", x=13, z=3 * lado_)
    balancar_barba(p, 4 * math.cos(t * 2 * math.tau), 4 * lado_)

    def degrau(u):
        """De 0, no ponto mais baixo, a 1: metade do ciclo agarrado, descendo em passo igual, e metade no ar, subindo."""
        u %= 1
        if u <= .5:
            return 1 - u * 2, 0.0
        f = (u - .5) * 2
        return f * f * (3 - 2 * f), math.sin(math.pi * f)

    for lado, s, fase in ((1, "_d", 0.0), (-1, "_e", .5)):
        sobe, solto = degrau(t + fase)
        alvo = Vector((lado * (.30 + .03 * solto), .42 - .09 * solto, .66 + .40 * sobe))
        FALTOU.append(p.alcancar(lado, alvo, Matrix.Rotation(math.radians(58 + 30 * sobe), 3, "X"), Vector((lado * .9, -.4, -.35))))
        fechar_mao(p, lado, 1 - .7 * solto)
        p.girar("sobrancelha" + s, y=lado * 5)
    pes = []
    for lado, fase in ((1, .5), (-1, 0.0)):
        sobe, solto = degrau(t + fase)
        pes.append((lado, .18, .24 - .07 * solto, .02 + .25 * sobe, -8 * solto, False))
    p.apoiar(pes)


ANIMACOES = {"parado": (parado, 5.0), "andar": (andar, PASSOS["andar"][1]), "parado_mochila": (parado_mochila, 3.6),
             "andar_mochila": (andar_mochila, PASSOS["andar_mochila"][1]), "talhar": (talhar, 0.9), "serrar": (serrar, 3.0), "manivela": (girar_manivela, 2.0), "atirar": (atirar, 2.0), "besta": (besta, 4.0),
             "passear": (passear, PASSOS["passear"][1]), "empurrar": (empurrar, PASSOS["empurrar"][1]), "levantar": (corpo_no_chao, 1.5), "sentado": (sentado, 7.0),
             "cortar": (cortar, 1.0), "minerar": (minerar, .95), "pegar": (pegar, .4), "escalar": (escalar, .7),
             "martelar": (martelar("meio"), .9), "martelar_baixo": (martelar("baixo"), .9), "martelar_alto": (martelar("alto"), .9), "plantar": (plantar, 2.6), "colher": (colher, 1.5), "colher_comeco": (colher_comeco, .4), "colher_fim": (colher_fim, .45),
             "correr": (correr, PASSOS["correr"][1]), "virar": (virar, .5), "parado_maos": (parado_maos, 3.6), "andar_maos": (andar_maos, PASSOS["andar_mochila"][1]),
             "pular_cima": (pular(True, False), .56), "pular_baixo": (pular(False, False), .56), "pular_cima_mochila": (pular(True, True), .8), "pular_baixo_mochila": (pular(False, True), .8)}


def conferir(armadura, acoes):
    """O primeiro e o último quadro têm de ser iguais. E quanto o ponto de apoio escorrega no chão durante a pisada, em blocos, já descontado o avanço do corpo."""
    def pose(quadro):
        bpy.context.scene.frame_set(quadro)
        return [osso.matrix.copy() for osso in armadura.pose.bones]

    for nome, (acao, encaixe, total) in acoes.items():
        armadura.animation_data.action, armadura.animation_data.action_slot = acao, encaixe
        # Levantar não se repete: começa deitado e acaba em pé.
        if nome in ("levantar", "pegar", "colher_comeco", "colher_fim"):
            continue
        diferenca = max(abs(a[i][k] - b[i][k]) for a, b in zip(pose(0), pose(total)) for i in range(4) for k in range(4))
        print(f"CICLO {nome}: {total} quadros, diferença entre o primeiro e o último {diferenca:.6f}")
    for nome, (velocidade, duracao, apoio, _, _) in PASSOS.items():
        if nome not in acoes:
            continue
        acao, encaixe, total = acoes[nome]
        armadura.animation_data.action, armadura.animation_data.action_slot = acao, encaixe
        contato = {}
        for quadro in range(int(apoio * total) + 1):
            bpy.context.scene.frame_set(quadro)
            pe = armadura.pose.bones["pe_d"]
            sola = pe.matrix @ pe.bone.matrix_local.inverted()
            for ponta, y in (("calcanhar", -0.07), ("ponta", 0.15)):
                p = sola @ Vector((0.157, y, 0))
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
        FALTOU.clear()
        for quadro in range(total + 1):
            pose = Pose(armadura)
            funcao(pose, quadro / total)
            pose.gravar(quadro)
        if max(FALTOU, default=0) > .002:
            print(f"FALTOU {nome}: a mão fica a {max(FALTOU):.3f} do alvo, no quadro {FALTOU.index(max(FALTOU)) * (total + 1) // len(FALTOU)} de {total}")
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


def fotografar(caminho, armadura, acoes, ferramentas_):
    """Uma folha com seis momentos por linha, uma linha por animação."""
    cena = bpy.context.scene
    cena.render.engine = "BLENDER_EEVEE"
    cena.eevee.taa_render_samples = 16
    cena.render.resolution_x, cena.render.resolution_y = 300, 330
    cena.view_settings.view_transform = "AgX"
    mundo = cena.world = bpy.data.worlds.new("Ceu")
    mundo.use_nodes = True
    fundo = next(n for n in mundo.node_tree.nodes if n.type == "BACKGROUND")
    fundo.inputs[0].default_value, fundo.inputs[1].default_value = (*linear("9fb9d6"), 1), .8
    chao_malha = bpy.data.meshes.new("Chao")
    chao_malha.from_pydata([(-9, -9, 0), (9, -9, 0), (9, 9, 0), (-9, 9, 0)], [], [(0, 1, 2, 3)])
    chao = bpy.data.objects.new("Chao", chao_malha)
    grama = bpy.data.materials.new("Grama")
    grama.use_nodes = True
    next(n for n in grama.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (*linear("7a8b3c"), 1)
    chao_malha.materials.append(grama)
    sol = bpy.data.objects.new("Sol", bpy.data.lights.new("Sol", "SUN"))
    sol.data.energy, sol.data.color, sol.data.angle = 3.6, linear("ffe8c8"), .05
    sol.rotation_euler = (math.radians(-48), math.radians(28), 0)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.lens = 58
    for o in (chao, sol, camera):
        bpy.context.collection.objects.link(o)
    cena.camera = camera
    linhas, vistas = [], {"frente": (1.9, 3.3, 1.35), "lado": (3.9, .3, .75), "face": (.3, 2.6, 1.15)}
    usa = {"cortar": "Machado", "minerar": "Picareta", "talhar": "Martelo", "martelar": "Martelo", "martelar_baixo": "Martelo", "martelar_alto": "Martelo"}
    for nome, vista in FOLHA:
        acao, encaixe, total = acoes[nome]
        camera.location = vistas[vista]
        camera.rotation_euler = (Vector((0, .12, .80)) - camera.location).to_track_quat("-Z", "Y").to_euler()
        armadura.animation_data.action, armadura.animation_data.action_slot = acao, encaixe
        for o in ferramentas_:
            o.hide_render = usa.get(nome) != o.name
        golpe = (0, .25, .45, .56, .63, .82)
        momentos = golpe if nome in usa else (0, .12, .3, .5, .72, .85) if nome.startswith("pular") else (0, .1, .3, .53, .75, .85) if nome == "plantar" else (.02, .18, .32, .5, .68, .84) if nome == "levantar" else (0, .16, .32, .5, .66, .82)
        fotos = []
        for parte in momentos:
            cena.frame_set(round(parte * total))
            # No jogo é o nó do Gelmo que sobe e desce no pulo.
            armadura.location.z = .35 * math.sin(math.pi * (parte - SAIU) / (POUSOU - SAIU)) if nome.startswith("pular") and SAIU < parte < POUSOU else 0
            cena.render.filepath = caminho + ".tmp.png"
            bpy.ops.render.render(write_still=True)
            imagem = bpy.data.images.load(cena.render.filepath)
            fotos.append(np.array(imagem.pixels[:], dtype=np.float32).reshape(imagem.size[1], imagem.size[0], 4))
            bpy.data.images.remove(imagem)
        linhas.append(np.hstack(fotos))
    armadura.location.z = 0
    os.remove(caminho + ".tmp.png")
    folha = np.vstack(linhas[::-1])
    saida = bpy.data.images.new("folha", folha.shape[1], folha.shape[0])
    saida.pixels.foreach_set(folha.ravel())
    saida.filepath_raw, saida.file_format = caminho, "PNG"
    saida.save()


FOLHA = (("levantar", "lado"), ("levantar", "frente"), ("sentado", "frente"), ("passear", "lado"), ("parado", "face"), ("cortar", "frente"), ("minerar", "lado"), ("plantar", "frente"), ("colher", "frente"), ("pular_cima", "lado"), ("pular_baixo", "lado"))


def cor_da_imagem(objeto):
    """Leva a imagem para a cor dos vértices: o Gelmo miúdo não usa textura."""
    material, malha = objeto.data.materials[0], objeto.data
    imagem = next(n.image for n in material.node_tree.nodes if n.type == "TEX_IMAGE" and n.image.name.endswith("-cor"))
    lado = imagem.size[0]
    pontos = np.array(imagem.pixels[:], dtype=np.float32).reshape(lado, lado, 4)[:, :, :3]
    onde = np.empty(len(malha.loops) * 2, np.float32)
    malha.uv_layers[0].data.foreach_get("uv", onde)
    onde = np.clip((onde.reshape(-1, 2) * lado).astype(int), 0, lado - 1)
    cor = pontos[onde[:, 1], onde[:, 0]]
    cor = np.where(cor <= .04045, cor / 12.92, ((cor + .055) / 1.055) ** 2.4)
    camada = malha.color_attributes["Cor"].data
    antes = np.empty(len(malha.loops) * 4, np.float32)
    camada.foreach_get("color", antes)
    antes = antes.reshape(-1, 4)
    antes[:, :3] *= cor
    camada.foreach_set("color", antes.ravel())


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
        if any(n.type == "TEX_IMAGE" for n in copia.data.materials[0].node_tree.nodes):
            cor_da_imagem(copia)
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
    armadura.scale = (ESCALA,) * 3
    objetos = montar(armadura)
    objetos += [criar_objeto(p, armadura, criar_material(p.nome)) for p in ferramentas()]
    pontos = np.array([v.co for o in objetos[:4] for v in o.data.vertices]) * ESCALA
    tamanho, faces = pontos.max(axis=0) - pontos.min(axis=0), {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objetos}
    print(f"GELMO {faces} triângulos; {len(armadura.data.bones)} ossos; "
          f"largura {tamanho[0]:.2f}, fundo {tamanho[1]:.2f}, altura {pontos.max(axis=0)[2]:.2f}, pé em {pontos.min(axis=0)[2]:.3f}")
    acoes = animar(armadura)
    conferir(armadura, acoes)
    longe = [versao_leve(objetos[0], 1500), versao_miuda(objetos[:3], 600)]
    exportar(argumentos[0], [armadura] + objetos + longe)
    for o in longe:
        o.hide_render = True
    if len(argumentos) > 2:
        bpy.ops.wm.save_as_mainfile(filepath=argumentos[2])
    if len(argumentos) > 1:
        fotografar(argumentos[1], armadura, acoes, objetos[4:])


if __name__ == "__main__":
    # equipamentos.py importa gelmo: sem isto, haveria duas cópias do módulo.
    sys.modules["gelmo"] = sys.modules["__main__"]
    sys.dont_write_bytecode = True
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    principal()
