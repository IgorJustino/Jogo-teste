"""Cria o Gelmo no Blender: malha, esqueleto e animações. Modelo original, feito só por este script.

Uso, na raiz do projeto:
  blender --background --factory-startup --python ferramentas/gelmo.py -- godot/modelos/gelmo.glb [imagens.png] [gelmo.blend]

Segue docs/visao.md e docs/identidade-forja-de-cristal.md: 1,5 bloco de altura, 0,8 de largura,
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

QUADROS_POR_SEGUNDO = 30
GELATINA, CRISTAL, CASCA = "5fc9b8", "ffc65c", "a9a59b"
COURO, OLHO, MADEIRA = "6e4a30", "16302e", "7a5638"

# nome: (pai, cabeça, ponta). Os que terminam em _d são espelhados para _e.
OSSOS = {
    "raiz": (None, (0, 0, 0), (0, 0, 0.12)),
    "quadril": ("raiz", (0, 0, 0.36), (0, 0, 0.5)),
    "barriga": ("quadril", (0, 0, 0.5), (0, 0, 0.7)),
    "peito": ("barriga", (0, 0, 0.7), (0, 0, 0.9)),
    "pescoco": ("peito", (0, 0, 0.9), (0, 0, 0.97)),
    "cabeca": ("pescoco", (0, 0, 0.97), (0, 0, 1.42)),
    "barba": ("cabeca", (0, 0.2, 1.02), (0, 0.26, 0.92)),
    "barba_ponta": ("barba", (0, 0.26, 0.92), (0, 0.28, 0.8)),
    "avental": ("quadril", (0, 0.22, 0.52), (0, 0.25, 0.3)),
    "carga": ("peito", (0, 0.45, 0.6), (0, 0.45, 0.7)),
    "sobrancelha_d": ("cabeca", (0.04, 0.24, 1.2), (0.16, 0.22, 1.21)),
    "barba_d": ("cabeca", (0.12, 0.2, 1.0), (0.15, 0.25, 0.84)),
    "ombro_d": ("peito", (0.1, 0, 0.85), (0.25, 0, 0.84)),
    "braco_d": ("ombro_d", (0.25, 0, 0.84), (0.3, 0, 0.67)),
    "antebraco_d": ("braco_d", (0.3, 0, 0.67), (0.31, 0.02, 0.52)),
    "mao_d": ("antebraco_d", (0.31, 0.02, 0.52), (0.31, 0.03, 0.44)),
    "dedos_d": ("mao_d", (0.31, 0.03, 0.44), (0.31, 0.04, 0.37)),
    "polegar_d": ("mao_d", (0.29, 0.08, 0.49), (0.27, 0.13, 0.45)),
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
                self.cores.append(tom(hexa, altura * contraste - contraste * 0.35))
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


def fundir(pedacos, alvo):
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
    refaz.mode, refaz.voxel_size = "VOXEL", 0.022
    alisa = obj.modifiers.new("alisa", "SMOOTH")
    alisa.factor, alisa.iterations = 0.6, 10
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


def modelar():
    random.seed(7)
    corpo, solido, faixa, cristal, martelo = (Parte(n) for n in ("Gelatina", "Solido", "Faixa", "Cristal", "Martelo"))
    lados = ((1, "_d"), (-1, "_e"))

    # Gelatina: tronco em forma de gota, cabeça e pernas numa pele só.
    volumes = [
        bola((0, 0, 0.52), (0.275, 0.245, 0.25), 3), bola((0, 0, 0.76), (0.245, 0.2, 0.18), 3),
        bola((0, 0.005, 1.13), (0.245, 0.235, 0.235), 3), bola((0, 0, 0.93), (0.16, 0.15, 0.1), 3),
        bola((0, 0.245, 1.085), (0.07, 0.05, 0.055), 3),
    ]
    for lado, _ in lados:
        volumes += [tubo([(0.13 * lado, 0, 0.4), (0.135 * lado, 0, 0.22), (0.14 * lado, 0, 0.07)], [0.125, 0.115, 0.105], 12),
                    bola((0.14 * lado, 0.045, 0.075), (0.105, 0.155, 0.075), 3)]
    tronco = ["quadril", "barriga", "peito", "pescoco", "cabeca"] + [o + s for o in ("coxa", "canela", "pe") for _, s in lados]
    corpo.juntar(fundir(volumes, 1500), GELATINA, tronco)
    for lado, s in lados:
        corpo.juntar(tubo([espelhar(p, lado) for p in ((0.2, 0, 0.86), (0.25, 0, 0.82), (0.285, 0, 0.74), (0.3, 0.002, 0.67), (0.305, 0.01, 0.6), (0.31, 0.02, 0.5))],
                          [0.07, 0.088, 0.082, 0.076, 0.074, 0.068]), GELATINA, ["ombro" + s, "braco" + s, "antebraco" + s, "mao" + s])
        corpo.juntar(bola((0.1 * lado, 0.225, 1.215), (0.075, 0.035, 0.026)), "3c8f84", ["sobrancelha" + s])
        corpo.juntar(tubo([espelhar(p, lado) for p in ((0.13, 0.19, 1.03), (0.15, 0.235, 0.93), (0.155, 0.25, 0.83))], [0.055, 0.045, 0.012], 7), "46a294", ["barba" + s])
    corpo.juntar(bola((0, 0.205, 1.0), (0.17, 0.075, 0.07)), "46a294", ["barba", "cabeca"])
    for x, fim in ((-0.07, 0.86), (0.0, 0.81), (0.07, 0.87)):
        corpo.juntar(tubo([(x, 0.22, 1.0), (x * 1.05, 0.262, 0.93), (x * 1.1, 0.275, fim)], [0.05, 0.042, 0.012], 7), "46a294", ["barba", "barba_ponta"])

    # Casca de pedra: calota, placas sobrepostas e ombreiras.
    solido.juntar(bola((0, -0.02, 1.25), (0.272, 0.265, 0.235), 2, 0.025, 1.235), CASCA, ["cabeca"], False)
    solido.juntar(bola((0, -0.13, 1.16), (0.225, 0.16, 0.17), 2, 0.03), CASCA, ["cabeca"], False)
    solido.juntar(bola((0, -0.03, 1.44), (0.13, 0.2, 0.06), 1, 0.06), CASCA, ["cabeca"], False)
    for lado, s in lados:
        solido.juntar(bola((0.16 * lado, -0.04, 1.37), (0.1, 0.17, 0.07), 1, 0.06), CASCA, ["cabeca"], False)
        solido.juntar(bola((0.265 * lado, 0, 0.875), (0.125, 0.15, 0.085), 2, 0.05), CASCA, ["ombro" + s, "braco" + s], False)
        solido.juntar(bola((0.29 * lado, 0, 0.815), (0.1, 0.12, 0.05), 1, 0.05), CASCA, ["braco" + s], False)
        # Olhos, com um ponto de luz.
        solido.juntar(bola((0.1 * lado, 0.222, 1.14), (0.038, 0.026, 0.05)), OLHO, ["cabeca"], contraste=0)
        solido.juntar(bola((0.1 * lado + 0.012, 0.244, 1.16), 0.011, 1), "ffffff", ["cabeca"], contraste=0)
        # Luvas grandes: punho, palma, três dedos e polegar.
        solido.juntar(tubo([espelhar(p, lado) for p in ((0.31, 0.012, 0.565), (0.31, 0.02, 0.51))], [0.086, 0.074]), COURO, ["mao" + s])
        solido.juntar(bola((0.312 * lado, 0.028, 0.465), (0.072, 0.09, 0.075)), COURO, ["mao" + s])
        for y in (-0.03, 0.028, 0.086):
            solido.juntar(tubo([espelhar(p, lado) for p in ((0.312, y, 0.43), (0.308, y + 0.004, 0.39), (0.296, y + 0.004, 0.36))], [0.034, 0.033, 0.024], 6), COURO, ["dedos" + s])
        solido.juntar(tubo([espelhar(p, lado) for p in ((0.29, 0.09, 0.49), (0.272, 0.12, 0.46), (0.262, 0.125, 0.43))], [0.034, 0.032, 0.022], 6), COURO, ["polegar" + s])
        # Alças do avental.
        solido.juntar(tubo([espelhar(p, lado) for p in ((0.13, 0.225, 0.6), (0.165, 0.2, 0.74), (0.18, 0.12, 0.88), (0.17, -0.02, 0.92), (0.15, -0.17, 0.82), (0.1, -0.225, 0.6))], [0.02] * 6, 5),
                      COURO, ["barriga", "peito"])

    # Avental: uma folha curva que acompanha a barriga.
    bm = bmesh.new()
    colunas, linhas = 8, 6
    grade = []
    for j in range(linhas + 1):
        z = 0.63 - 0.37 * j / linhas
        abre = 0.62 + 0.28 * min(1, j / 2)
        frente = 0.262 - 0.05 * max(0, (0.5 - z)) if z < 0.5 else 0.262 - 0.9 * (z - 0.5) ** 2
        grade.append([bm.verts.new((math.sin(a) * (frente + 0.028), math.cos(a) * frente, z - 0.03 * (1 - math.cos(a)))) for a in ((k / colunas * 2 - 1) * abre * 1.25 for k in range(colunas + 1))])
    for a, b in zip(grade, grade[1:]):
        for k in range(colunas):
            bm.faces.new((a[k], b[k], b[k + 1], a[k + 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if sum(f.normal.y for f in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    solido.juntar(bm, COURO, ["avental", "barriga", "quadril"])
    solido.juntar(tubo([(math.sin(a) * 0.283, math.cos(a) * 0.255, 0.56) for a in (k * math.tau / 12 for k in range(13))], [0.019] * 13, 5), COURO, ["barriga"])

    # Faixa da função: malha separada, para o jogo trocar a cor.
    faixa.juntar(tubo([(math.sin(a) * 0.268, math.cos(a) * 0.258 - 0.012, 1.25) for a in (k * math.tau / 18 for k in range(19))], [0.024] * 19, 5), COURO, ["cabeca"])

    # Cristal do peito, em duas pirâmides de seis lados.
    cristal.juntar(tubo([(0, 0.225, 0.61), (0, 0.23, 0.68), (0, 0.225, 0.755), (0, 0.215, 0.81)], [0.004, 0.06, 0.052, 0.004], 6), "ffffff", ["peito"], False)

    # Martelo na mão direita; o jogo só o mostra em trabalhos de bater.
    martelo.juntar(tubo([(0.31, -0.1, 0.41), (0.31, 0.36, 0.41)], [0.02, 0.024], 6), MADEIRA, ["mao_d"])
    martelo.juntar(caixa((0.31, 0.36, 0.41), (0.105, 0.12, 0.24)), "8f969e", ["mao_d"], False)
    return corpo, solido, faixa, cristal, martelo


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
    pele.inputs["Roughness"].default_value = 0.3 if alfa < 1 else 0.85
    pele.inputs["Alpha"].default_value = alfa
    if emissao:
        pele.inputs["Emission Color"].default_value = (*linear(emissao), 1)
        pele.inputs["Emission Strength"].default_value = 0.45
    return material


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
        self.armadura, self.mudancas = armadura, {}

    def girar(self, osso, x=0, y=0, z=0):
        atual = self.mudancas.setdefault(osso, [[0, 0, 0], [0, 0, 0], [1, 1, 1]])
        atual[0] = [a + b for a, b in zip(atual[0], (x, y, z))]

    def mover(self, osso, x=0, y=0, z=0):
        self.mudancas.setdefault(osso, [[0, 0, 0], [0, 0, 0], [1, 1, 1]])[1] = [x, y, z]

    def esticar(self, osso, altura):
        """Muda a altura sem mudar o volume, como gelatina."""
        largura = 1 / math.sqrt(altura)
        self.mudancas.setdefault(osso, [[0, 0, 0], [0, 0, 0], [1, 1, 1]])[2] = [largura, altura, largura]

    def gravar(self, quadro):
        for osso in self.armadura.pose.bones:
            giro, lugar, escala = self.mudancas.get(osso.name, ([0, 0, 0], [0, 0, 0], [1, 1, 1]))
            repouso = osso.bone.matrix_local.to_3x3()
            x, y, z = (math.radians(g) for g in giro)
            mundo = Matrix.Rotation(z, 3, "Z") @ Matrix.Rotation(y, 3, "Y") @ Matrix.Rotation(x, 3, "X")
            osso.rotation_quaternion = (repouso.inverted() @ mundo @ repouso).to_quaternion()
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


def balancar_barba(p, frente, lado):
    p.girar("barba", x=frente, y=lado)
    p.girar("barba_ponta", x=frente * 1.4, y=lado * 1.4)
    for s in ("_d", "_e"):
        p.girar("barba" + s, x=frente * 1.2, y=lado * 1.2)


def parado(p, t):
    respira = onda(t)
    p.esticar("barriga", 1 + 0.025 * respira)
    p.girar("peito", x=1.5 * respira)
    p.girar("cabeca", x=-1.5 * onda(t, -0.1), y=2 * onda(t, 0.2), z=5 * onda(t, 0.35))
    balancar_barba(p, 3 * onda(t, -0.2), 3 * onda(t, 0.05))
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("braco" + s, x=4 + 2 * onda(t, -0.15), y=-lado * (5 + 2 * respira))
        p.girar("antebraco" + s, x=14 + 2 * respira)
        p.girar("dedos" + s, y=lado * 12)
        p.girar("sobrancelha" + s, y=lado * 3 * onda(t, 0.4))


def pernas(p, t, passo, dobra):
    for lado, s, fase in ((1, "_d", 0.0), (-1, "_e", 0.5)):
        vai = onda(t, fase)
        levanta = max(0, onda(t, fase + 0.25))
        p.girar("coxa" + s, x=passo * vai + 8 * levanta)
        p.girar("canela" + s, x=-dobra * levanta)
        p.girar("pe" + s, x=-passo * 0.35 * vai + dobra * 0.45 * levanta)


def andar(p, t):
    pernas(p, t, 38, 55)
    # Dois passos por ciclo: o corpo desce na pisada e balança para o pé de apoio.
    p.mover("quadril", x=0.018 * onda(t, 0.25), z=0.022 * math.cos(t * 2 * math.tau + math.pi))
    p.esticar("barriga", 1 + 0.045 * math.cos(t * 2 * math.tau + math.pi))
    p.girar("quadril", x=-4, y=4 * onda(t, 0.25), z=7 * onda(t))
    p.girar("peito", x=-3, z=-13 * onda(t))
    p.girar("cabeca", x=4 + 2 * onda(t, 0.1, 2), y=-3 * onda(t, 0.25), z=5 * onda(t))
    p.girar("avental", x=7 + 7 * onda(t, 0, 2))
    balancar_barba(p, -5 + 7 * onda(t, -0.15, 2), 5 * onda(t, 0.1))
    for lado, s, fase in ((1, "_d", 0.5), (-1, "_e", 0.0)):
        p.girar("braco" + s, x=34 * onda(t, fase), y=-lado * 8)
        p.girar("antebraco" + s, x=28 + 14 * onda(t, fase))
        p.girar("dedos" + s, y=lado * 25)


def carregar(p, t):
    pernas(p, t, 27, 42)
    p.mover("quadril", x=0.026 * onda(t, 0.25), z=-0.012 + 0.014 * math.cos(t * 2 * math.tau + math.pi))
    p.esticar("barriga", 0.97 + 0.03 * math.cos(t * 2 * math.tau + math.pi))
    # Inclina para trás, para equilibrar o peso na frente.
    p.girar("quadril", x=3, y=5 * onda(t, 0.25), z=4 * onda(t))
    p.girar("peito", x=5, z=-4 * onda(t))
    p.girar("cabeca", x=-4 + 2 * onda(t, 0.1, 2), y=-4 * onda(t, 0.25))
    p.girar("avental", x=3 + 5 * onda(t, 0, 2))
    balancar_barba(p, 4 * onda(t, -0.15, 2), 4 * onda(t, 0.1))
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("braco" + s, x=26 + 2 * onda(t, 0.05, 2), y=-lado * 10)
        p.girar("antebraco" + s, x=62, z=lado * 12)
        p.girar("mao" + s, x=-8)
        p.girar("dedos" + s, y=lado * 10, x=12)


def talhar(p, t):
    # Arma o golpe, desce rápido, treme na batida e volta.
    golpe = trilho(t, (0, 0), (0.45, 1), (0.58, -0.08), (0.68, 0.0), (1, 0))
    batida = trilho(t, (0, 0), (0.54, 0), (0.6, 1), (0.8, 0), (1, 0))
    p.mover("quadril", y=0.02 * batida, z=0.012 * golpe - 0.03 * batida)
    p.esticar("barriga", 1 + 0.05 * golpe - 0.09 * batida)
    p.girar("quadril", x=-5 + 5 * golpe - 6 * batida)
    p.girar("peito", x=-8 + 13 * golpe - 9 * batida, z=6 - 18 * golpe)
    p.girar("cabeca", x=2 - 8 * golpe + 3 * batida, z=-4 + 12 * golpe)
    p.girar("avental", x=5 + 8 * batida)
    balancar_barba(p, 6 * golpe + 12 * batida, 0)
    p.girar("ombro_d", y=-10 * golpe)
    p.girar("braco_d", x=48 + 82 * golpe, y=-8)
    p.girar("antebraco_d", x=38 + 34 * golpe)
    p.girar("mao_d", x=-58 + 32 * golpe)
    p.girar("dedos_d", y=55)
    p.girar("polegar_d", y=25)
    # A outra mão segura a peça.
    p.girar("braco_e", x=42 - 6 * batida, y=6, z=-14)
    p.girar("antebraco_e", x=42)
    p.girar("mao_e", x=-22)
    p.girar("dedos_e", y=-20)
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado * (10 + 6 * batida))
        p.girar("coxa" + s, x=10 + 10 * batida, y=-lado * 7)
        p.girar("canela" + s, x=-14 - 12 * batida)
        p.girar("pe" + s, x=9 + 8 * batida, y=lado * 7)


ANIMACOES = {"parado": (parado, 2.4), "andar": (andar, 0.6), "carregar": (carregar, 0.7), "talhar": (talhar, 0.9)}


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
    """Uma folha com uma linha por animação e quatro momentos em cada linha."""
    cena = bpy.context.scene
    motores = [m.identifier for m in cena.render.bl_rna.properties["engine"].enum_items]
    cena.render.engine = next(m for m in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "CYCLES") if m in motores or m == "CYCLES")
    cena.render.resolution_x, cena.render.resolution_y = 440, 480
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
    camera.location = (1.75, 2.75, 1.45)
    camera.rotation_euler = (Vector((0, 0.05, 0.74)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.lens = 58
    for o in (chao, sol, camera):
        bpy.context.collection.objects.link(o)
    cena.camera = camera
    linhas = []
    for nome, (acao, encaixe, total) in acoes.items():
        armadura.animation_data.action = acao
        armadura.animation_data.action_slot = encaixe
        martelo.hide_render = nome != "talhar"
        momentos = (0, 0.45, 0.59, 0.8) if nome == "talhar" else (0, 0.25, 0.5, 0.75)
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
    materiais = [criar_material("Gelatina", 0.82), criar_material("Solido"), criar_material("Faixa"), criar_material("Cristal", 1, CRISTAL), criar_material("Martelo")]
    objetos = [criar_objeto(p, armadura, m) for p, m in zip(partes, materiais)]
    pontos = np.array([p for parte in partes[:4] for p in parte.pontos])
    tamanho = pontos.max(axis=0) - pontos.min(axis=0)
    print(f"GELMO {sum(p.triangulos() for p in partes)} triângulos {[(p.nome, p.triangulos()) for p in partes]}; {len(armadura.data.bones)} ossos; "
          f"largura {tamanho[0]:.2f}, fundo {tamanho[1]:.2f}, altura {pontos.max(axis=0)[2]:.2f}, pé em {pontos.min(axis=0)[2]:.3f}")
    acoes = animar(armadura)
    exportar(argumentos[0], [armadura] + objetos)
    if len(argumentos) > 2:
        bpy.ops.wm.save_as_mainfile(filepath=argumentos[2])
    if len(argumentos) > 1:
        fotografar(argumentos[1], armadura, acoes, objetos[4])


principal()
