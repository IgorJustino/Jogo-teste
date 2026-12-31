"""Árvore-mãe, o núcleo dos Gelmos. No jogo está a Barriguda; o casulo, a infectada e as outras duas são só fotos.

Jogo:  blender --background --factory-startup --python ferramentas/arvore.py -- godot/modelos/arvore.glb
Fotos: blender --background --factory-startup --python ferramentas/arvore.py -- pasta (ancia|barriguda|trancada) [doente] [rascunho]
Casulo: o mesmo comando, com casulo no lugar do nome da árvore; estagios mostra os quatro leves, e comparar, o leve e o cheio.
Uma unidade é um bloco do terreno, e a frente da árvore olha para +Y. A ideia está em docs/faccoes-e-nucleo.md.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector, noise
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import armazem as z
import equipamentos as e
import gelmo as g

CASCA, FUNDA = ("7a5a3c", "452f20"), ("5d5260", "2c2433")
FOLHAS, MORTAS = ("5f8040", "739a48", "4d6d36", "8a9a3c"), ("7d6a3e", "6a5338", "8a6f45", "5b4f4a")
MUSGO, AMBAR, ROXO, CLARO = "8a9a3c", "ff9a2e", "7a5fa8", "c3b2dc"
FLORES = ("f08db4", "d9443f", "5a8fe6")


# ---- Formas ----

def soldar(pedacos, voxel=.06, alisar=6):
    """Une os pedaços numa casca só, com as emendas macias."""
    junta = bmesh.new()
    for bm in pedacos:
        m = bpy.data.meshes.new("t")
        bm.to_mesh(m)
        bm.free()
        junta.from_mesh(m)
        bpy.data.meshes.remove(m)
    m = bpy.data.meshes.new("solda")
    junta.to_mesh(m)
    junta.free()
    o = bpy.data.objects.new("solda", m)
    bpy.context.collection.objects.link(o)
    une = o.modifiers.new("une", "REMESH")
    une.mode, une.voxel_size = "VOXEL", voxel
    macio = o.modifiers.new("macio", "SMOOTH")
    macio.factor, macio.iterations = .5, alisar
    bm = bmesh.new()
    pronta = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bm.from_mesh(pronta)
    bpy.data.objects.remove(o)
    return bm


def galho(pontos, grosso, fino, n=14, torto=.08, semente=0):
    """Tubo que afina, por uma curva macia que passa pelos pontos."""
    ps = [Vector(p) for p in pontos]
    ps = [2 * ps[0] - ps[1], *ps, 2 * ps[-1] - ps[-2]]
    saida = []
    for i in range(n + 1):
        t = i / n * (len(ps) - 3)
        k = min(int(t), len(ps) - 4)
        f, (a, b, c, d) = t - k, ps[k:k + 4]
        p = .5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f ** 3)
        saida.append(p + noise.noise_vector(p * .9 + Vector((semente * 7.1, 0, 0))) * torto)
    return g.tubo(saida, [grosso + (fino - grosso) * (i / n) ** .8 for i in range(n + 1)], 14)


def pintar(p, bm, cores, cava=None, musgo=0, dobras=()):
    """Casca com sulcos ao comprido, funda e escura; cava: (centro, raios, fundo) do oco onde fica a semente."""
    bm.normal_update()
    base, fundo = (g.linear(c) for c in cores)
    verde = g.linear("74853a")
    tons, novas = [], []
    for v in bm.verts:
        q, n = v.co, v.normal
        volta = math.atan2(q.y, q.x) * max(.6, math.hypot(q.x, q.y))
        sulco = noise.noise(Vector((q.x * 3.1, q.y * 3.1, q.z * .55)) + Vector((0, 0, volta * .05))) + .5 * noise.noise(Vector((q.x * 6.5, q.y * 6.5, q.z * .9)))
        em_pe = 1 - abs(n.z) ** 2
        quanto = min(1, max(0, .5 + sulco * 1.15))
        co, tom = q + n * (quanto - .6) * .11 * em_pe, fundo + (base - fundo) * (.25 + .75 * quanto)
        tom = tom * (.82 + .3 * max(0, n.z * .5 + .5))
        for alto in dobras:
            # Dobras de gordura, como as da barriga do Gelmo.
            d = math.exp(-((q.z - alto - .07 * math.sin(volta * 1.3 + alto)) / .075) ** 2) * em_pe
            co, tom = co - n * .1 * d, tom * (1 - .45 * d)
        if musgo:
            m = noise.noise(q * .85 + Vector((9, 3, 1))) + .55 * n.z - .18 * q.z / 2 + musgo
            m = min(1, max(0, m * 5))
            tom, co = tom + (verde * (.75 + .4 * quanto) - tom) * m, co + n * .035 * m
        if cava:
            c, r, funda = cava
            d = math.hypot((q.x - c[0]) / r[0], (q.z - c[2]) / r[1])
            if d < 1.45 and n.y > -.2 and q.y > 0:
                dentro = min(1, max(0, (1.12 - d) / .3))
                dentro = dentro * dentro * (3 - 2 * dentro)
                beira = math.exp(-((d - 1.18) / .16) ** 2)
                co = co + Vector((0, -funda * dentro + .1 * beira, 0))
                tom = tom * (1 - .8 * dentro) + g.linear("ff8a2a") * .10 * dentro
        novas.append(co)
        tons.append(tom)
    for v, co in zip(bm.verts, novas):
        v.co = co
    bm.verts.index_update()
    base_ = len(p.pontos)
    p.pontos += [v.co.copy() for v in bm.verts]
    for f in bm.faces:
        p.faces.append([base_ + v.index for v in f.verts])
        p.suaves.append(True)
        p.cores += [tons[v.index] for v in f.verts]
    bm.free()


MODELO = None
NO_JOGO = False  # Sem a raiz da frente, onde fica a lasca que o posto gera.
LEVE = False  # Folhas e flores com poucas faces, para o jogo.


def folha_leve(cheia):
    """Oito triângulos: cabo, duas linhas de três pontos e a ponta da folha cheia."""
    cheia.verts.ensure_lookup_table()
    lugares = [cheia.verts[i].co.copy() for i in (1, 6, 7, 8, 12, 13, 14, 19)]
    bm = bmesh.new()
    a, b, c, d, f, h, i, j = (bm.verts.new(q) for q in lugares)
    for face in ((a, b, c), (a, c, d), (b, f, h, c), (c, h, i, d), (f, j, h), (h, j, i)):
        bm.faces.new(face)
    cheia.free()
    return bm


def por_folha(p, lugar, giro, tamanho, cor, luz):
    """Uma folha larga e curva, com a base no lugar."""
    global MODELO
    if MODELO is None:
        MODELO = []
        for k in range(4):
            bm = z.folha(k)
            if LEVE:
                bm = folha_leve(bm)
            bm.verts.index_update()
            MODELO.append(([(v.co.x + .5, v.co.y * 1.25, v.co.z) for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces]))
    pontos, faces = MODELO[int(luz * 977) % 4]
    base = len(p.pontos)
    p.pontos += [lugar + giro @ (Vector(q) * tamanho) for q in pontos]
    tom = g.linear(cor) * luz
    for f in faces:
        p.faces.append([base + i for i in f])
        p.suaves.append(True)
        p.cores += [tom * (.86 if (i in (2, 5) if LEVE else i % 3 == 1) else 1) for i in f]


def copa(p, tufos, cores, sorte, cheia=1.0, tamanho=.42, denso=30, flores=0):
    """Folhas por cima de cada tufo, caindo para fora como telhas; o miolo escuro tapa as frestas."""
    for c, r in tufos:
        c, r = Vector(c), Vector(r)
        if cheia > .6:
            bm = g.bola(c, r * .86, 2 if LEVE else 3)
            for v in bm.verts:
                v.co += (v.co - c) * .16 * noise.noise(v.co * 1.1)
            p.por(bm, "3a5424", contraste=0, vinco=180)
        area = 4 * math.pi * ((r.x * r.y) ** 1.6 / 3 + 2 * (r.x * r.z) ** 1.6 / 3) ** (1 / 1.6)
        for _ in range(int(area * (20 if LEVE else denso) * cheia)):
            d = Vector((sorte.gauss(0, 1), sorte.gauss(0, 1), sorte.gauss(.25, 1))).normalized()
            lugar = c + Vector((d.x * r.x, d.y * r.y, d.z * r.z)) * sorte.uniform(.84, 1.02) * (1 + .16 * noise.noise((c + d) * 1.1))
            if any((lugar - Vector(o)).length < min(q) * .78 for o, q in tufos if o != tuple(c)):
                continue
            n = Vector((d.x / r.x, d.y / r.y, d.z / r.z)).normalized()
            cai = (Vector((0, 0, -1)) + n * n.z + n * .55 + Vector((sorte.gauss(0, .35), sorte.gauss(0, .35), 0))).normalized()
            lado = n.cross(cai).normalized()
            giro = Matrix((cai, lado, cai.cross(lado))).transposed()
            luz = (.68 + .42 * (d.z * .5 + .5)) * sorte.uniform(.85, 1.15)
            por_folha(p, lugar, giro, tamanho * sorte.uniform(.75, 1.25), sorte.choice(cores), luz)
            if flores and sorte.random() < flores:
                florir(p, lugar + n * .06, n, sorte.choice(FLORES), .13)


def florir(p, lugar, rumo, cor, raio):
    giro = Vector((0, 0, 1)).rotation_difference(rumo).to_matrix().to_4x4()
    if LEVE:
        bm = g.flor(raio)
        bm.transform(Matrix.Translation(lugar) @ giro)
        p.por(bm, cor, contraste=.15, vinco=180)
        return
    for k in range(5):
        a = k * math.tau / 5
        bm = g.bola((0, 0, 0), (raio * .55, raio * .4, raio * .16), 1)
        bm.transform(Matrix.Translation(lugar) @ giro @ Matrix.Rotation(a, 4, "Z") @ Matrix.Translation((raio * .62, 0, 0)))
        p.por(bm, cor, contraste=.15, vinco=180)
    bm = g.bola((0, 0, 0), (raio * .3, raio * .3, raio * .24), 1)
    bm.transform(Matrix.Translation(lugar) @ giro)
    p.por(bm, "ffd36a", vinco=180)


def cipo(p, topo, comprido, sorte, cores):
    """Ramo fino que pende da copa, com folhas pequenas."""
    topo = Vector(topo)
    pontos = [topo + Vector((.05 * math.sin(i * 1.3 + topo.x), .05 * math.cos(i * 1.1), -comprido * i / 6)) for i in range(7)]
    p.por(g.tubo(pontos, [.022] * 6 + [.01], 5), cores[2], vinco=180)
    for i in range(int(comprido * 9)):
        q = pontos[0].lerp(pontos[-1], i / (comprido * 9))
        a = i * 2.4
        x = Vector((math.cos(a) * .8, math.sin(a) * .8, -.6)).normalized()
        y = Vector((0, 0, 1)).cross(x).normalized()
        por_folha(p, q, Matrix((x, y, x.cross(y))).transposed(), .19, sorte.choice(cores), sorte.uniform(.8, 1.1))


def semente(p, centro, tamanho, cor=AMBAR):
    """A mesma semente do peito do Gelmo."""
    bm, no_sulco = g.amendoa(centro, tamanho, 5, 24, 10)
    funda = "8f7a9c" if cor != AMBAR else g.SULCO
    p.por(bm, lambda f: funda if no_sulco(f.calc_center_median()) else cor, contraste=.1, vinco=180)


# ---- O fungo ----

def orelha(p, lugar, fora, raio):
    """Cogumelo de prateleira, com a borda clara."""
    fora = Vector((fora.x, fora.y, 0)).normalized()
    lado = Vector((-fora.y, fora.x, 0))
    for escala, sobe, cor in ((1, 0, CLARO), (.86, .045 * raio / .3, ROXO), (.5, .085 * raio / .3, "5b4384")):
        bm = g.bola((0, 0, 0), 1, 3)
        for v in bm.verts:
            x, y, h = v.co
            v.co = Vector(lugar) + (lado * x + fora * (y * .8 + .15)) * raio * escala + Vector((0, 0, h * raio * .2 * (1 - .25 * y) + sobe))
        p.por(bm, cor, contraste=.3, vinco=180)


def cogumelo(p, lugar, alto, raio, tomba):
    topo = Vector(lugar) + Vector((tomba[0], tomba[1], alto))
    p.por(g.tubo([Vector(lugar) - Vector((0, 0, .05)), Vector(lugar).lerp(topo, .5) + Vector((tomba[0] * -.2, 0, 0)), topo], [raio * .36, raio * .24, raio * .26], 10), CLARO, vinco=180)
    bm = g.bola((0, 0, 0), 1, 3)
    for v in bm.verts:
        if v.co.z < 0:
            v.co.z *= .18
        v.co = Vector((v.co.x * raio, v.co.y * raio, v.co.z * raio * .8)) + topo
    p.por(bm, ROXO, contraste=.4, vinco=180)
    for k in range(5):
        a, h = k * 2.4, .35 + .12 * k
        r = math.sqrt(1 - h * h)
        p.por(g.bola(topo + Vector((math.cos(a) * r * raio, math.sin(a) * r * raio, h * raio * .8)), raio * .13, 1), CLARO, vinco=180)


def infectar(p, luz, arvore, sorte, alto, livre=None):
    """Fios que sobem pela casca, orelhas no tronco e cogumelos nas raízes."""
    casca = BVHTree.FromPolygons(arvore.pontos, arvore.faces)

    def tapa(q, folga):
        """Nada cresce na frente da semente."""
        return livre and q.y > 0 and math.hypot((q.x - livre[0][0]) / livre[1][0], (q.z - livre[0][2]) / livre[1][1]) < folga

    def tocar(a, h):
        fora = Vector((math.sin(a), math.cos(a), 0))
        return casca.ray_cast(fora * 6 + Vector((0, 0, h)), -fora)
    for k in range(17):
        a, h, fio = k * math.tau / 17 + sorte.uniform(-.2, .2), .12, []
        sobe = alto * sorte.uniform(.45, 1)
        while h < sobe:
            onde, n, *_ = tocar(a, h)
            if onde is not None and tapa(onde, 1.65):
                break
            if onde is not None and (not fio or (onde - fio[-1]).length < .6):
                fio.append(onde + n * .015)
            h += .13
            a += sorte.gauss(0, .07)
        if len(fio) > 5:
            luz.por(e.tubo(fio[::3], [.045 * (1 - i / len(fio)) + .01 for i in range(0, len(fio), 3)], 10), "a58cc8" if k % 3 else ROXO, vinco=180)
    for _ in range(26):
        a, h = sorte.uniform(-1.9, 1.9), alto * sorte.uniform(.12, .95)
        onde, n, *_ = tocar(a, h)
        if onde is not None and abs(n.z) < .6 and not tapa(onde, 2.0) and not (abs(a) < .42 and .3 < h / alto < .72):
            orelha(p, onde, Vector((math.sin(a), math.cos(a), 0)), sorte.uniform(.16, .4))
    for _ in range(26):
        a, d = sorte.uniform(0, math.tau), sorte.uniform(1.7, 3.3)
        raio = sorte.uniform(.09, .25)
        cogumelo(p, (math.sin(a) * d, math.cos(a) * d, 0), raio * sorte.uniform(1.6, 2.8), raio, (sorte.uniform(-.1, .1), sorte.uniform(-.1, .1)))


def enfeitar(p, casca, doente):
    """Barriguda: pedras deitadas na borda do oco, como no peito do Gelmo, musgo fofo, flores e capim no pé."""
    sorte = random.Random(12)
    verde = "6d6470" if doente else "74853a"

    def tocar(x, h):
        return casca.ray_cast(Vector((x, 6, h)), Vector((0, -1, 0)))
    for k in range(12):
        a, tam = (k + sorte.uniform(-.12, .12)) * math.tau / 12, sorte.uniform(.9, 1.15)
        x, h = math.sin(a) * .8, 1.85 + math.cos(a) * .84
        onde, n, *_ = tocar(x, h)
        bm = g.seixo((0, 0, 0), (.235 * tam, .16, .15 * tam), 80 + k, 3, 5)
        # Deitada ao longo da borda e meio enterrada, acompanhando a curva da barriga.
        bm.transform(Matrix.Translation(onde + n * .03) @ Vector((0, 1, 0)).rotation_difference(n).to_matrix().to_4x4() @ Matrix.Rotation(a, 4, "Y"))
        solta = BVHTree.FromBMesh(bm)
        p.por(bm, "96979b" if k % 3 else "7b7d83", contraste=.3, vinco=180)
        if k in (1, 2, 5, 7, 8, 11):
            p.por(g.musgo(solta, (x * 1.04, 5, h + .05), (0, -1, 0), .15, 50 + k, 260, .032), verde, contraste=.3, vinco=180)
    if doente:
        return
    for x, h, tam, k in ((-1.15, 2.35, .3, 3), (1.2, 1.15, .34, 8), (-.95, .85, .3, 15), (.5, 3.05, .24, 21)):
        p.por(g.musgo(casca, (x, 6, h), (0, -1, 0), tam, k, 700, .05), "74853a", contraste=.3, vinco=180)
        for _ in range(4):
            onde, n, *_ = tocar(x + sorte.uniform(-.6, .6) * tam, h + sorte.uniform(-.6, .6) * tam)
            if onde is not None:
                florir(p, onde + n * .06, n, sorte.choice(FLORES), sorte.uniform(.075, .1))
    for _ in range(46):
        # Tufos de capim entre as raízes, com uma flor de vez em quando.
        a, d = sorte.uniform(0, math.tau), sorte.uniform(1.45, 2.7)
        pe = Vector((math.sin(a) * d, math.cos(a) * d, 0))
        for k in range(4 if LEVE else 6):
            bm = g.folha_de_grama(sorte.uniform(.2, .42), .035)
            bm.transform(Matrix.Translation(pe + Vector((sorte.gauss(0, .06), sorte.gauss(0, .06), -.02))) @ Matrix.Rotation(sorte.uniform(0, math.tau), 4, "Z") @ Matrix.Rotation(math.pi + sorte.uniform(.05, .4), 4, "X"))
            p.por(bm, g.GRAMA[k % 2], contraste=.15, vinco=180)
        if sorte.random() < .4:
            alto = sorte.uniform(.22, .36)
            p.por(g.tubo([pe, pe + Vector((0, 0, alto))], [.014, .012], 5), g.GRAMA[0], vinco=180)
            florir(p, pe + Vector((0, 0, alto)), Vector((0, .5, 1)), sorte.choice(FLORES), .1)


# ---- As três árvores ---- cada uma devolve pedaços do tronco, tufos, cava, semente (centro, tamanho) e altura do tronco

def raizes(quantas, grosso, longe, alto, sorte, pula=()):
    saida = []
    for k in range(quantas):
        a = k * math.tau / quantas + sorte.uniform(-.12, .12)
        d = Vector((math.sin(a), math.cos(a), 0))
        lado = Vector((d.y, -d.x, 0)) * sorte.uniform(-.5, .5)
        fim = longe * sorte.uniform(.8, 1.12)
        # A pulada também sorteia, para as outras não mudarem de lugar.
        raiz = galho([d * .25 + Vector((0, 0, alto)), d * fim * .38 + Vector((0, 0, alto * .42)), d * fim * .68 + lado * .5 + Vector((0, 0, .12)), d * fim + lado + Vector((0, 0, -.16))], grosso * sorte.uniform(.85, 1.1), .07, 14, .1, k)
        if k not in pula:
            saida.append(raiz)
    return saida


def ancia(sorte):
    """Carvalho velho: tronco grosso, copa larga e muitas raízes."""
    tronco = [g.tubo([(0, 0, -.2), (0, 0, .5), (.05, 0, 1.4), (.02, -.05, 2.5), (-.06, 0, 3.5), (0, 0, 4.1)], [1.5, 1.22, 1.02, .95, .9, .6], 24)]
    tronco += raizes(9, .42, 3.0, 1.15, sorte)
    tufos = []
    for a, d, h, grosso, r in ((.2, 2.7, 5.5, .4, 1.45), (1.45, 3.1, 5.0, .45, 1.55), (2.7, 2.5, 5.5, .38, 1.4), (3.9, 2.6, 5.2, .4, 1.45), (5.05, 3.2, 4.9, .45, 1.55), (0, .3, 6.7, .5, 1.75)):
        fim = Vector((math.sin(a) * d, math.cos(a) * d, h))
        tronco.append(galho([(0, 0, 3.0), Vector((fim.x * .35, fim.y * .35, 3.0 + (h - 3) * .55)), fim], grosso, .12, 14, .15, a))
        tufos.append((tuple(fim + Vector((0, 0, .25))), (r * 1.12, r * 1.12, r * .72)))
    return tronco, tufos, ((0, 0, 1.95), (.5, .72), .75), ((0, .5, 1.92), .48), 3.8


def barriguda(sorte):
    """Barriga redonda, como a do Gelmo, com pescoço curto e copa de touca."""
    tronco = [g.tubo([(0, 0, -.2), (0, 0, .25), (0, 0, .8), (0, 0, 1.5), (0, 0, 2.3), (0, 0, 3.0), (0, 0, 3.6), (0, 0, 4.2), (0, 0, 4.6)], [1.25, 1.3, 1.62, 1.78, 1.6, 1.12, .74, .62, .5], 28)]
    tronco += raizes(7, .46, 2.75, .7, sorte, (0,) if NO_JOGO else ())
    tufos = [((0, 0, 6.35), (1.85, 1.85, 1.25))]
    for k in range(5):
        a = k * math.tau / 5 + .6
        fim = Vector((math.sin(a) * 1.85, math.cos(a) * 1.85, 5.35 + .22 * (k % 2)))
        tronco.append(galho([(0, 0, 3.7), Vector((fim.x * .5, fim.y * .5, 4.45)), fim], .34, .12, 12, .1, k))
        tufos.append((tuple(fim), (1.22, 1.22, .88)))
    return tronco, tufos, ((0, 0, 1.85), (.62, .66), .8), ((0, 1.02, 1.8), .47), 3.7


def trancada(sorte):
    """Quatro troncos que se torcem em volta da semente, como uma gaiola aberta."""
    tronco = [g.tubo([(0, 0, -.2), (0, 0, .3), (0, 0, .7), (0, 0, 1.0)], [1.35, 1.2, .95, .35], 24), g.tubo([(0, 0, 3.65), (0, 0, 4.1), (0, 0, 4.7)], [.3, .72, .55], 20)]
    tronco += raizes(8, .4, 2.9, .75, sorte)
    for k in range(4):
        pontos = []
        for i in range(9):
            t = i / 8
            a = k * math.tau / 4 + math.pi / 4 + t * 2.5 - 1.25
            r = .55 + .68 * math.sin(math.pi * t) ** .8
            pontos.append((math.sin(a) * r, math.cos(a) * r, .45 + t * 3.75))
        tronco.append(galho(pontos, .4, .33, 30, .05, k))
    tufos = [((0, 0, 6.05), (2.0, 2.0, 1.0))]
    for k in range(7):
        a = k * math.tau / 7
        d = 2.75 + .25 * (k % 2)
        fim = Vector((math.sin(a) * d, math.cos(a) * d, 5.35 - .15 * (k % 2)))
        tronco.append(galho([(0, 0, 4.1), Vector((fim.x * .45, fim.y * .45, 5.0)), fim], .28, .1, 12, .12, k))
        tufos.append((tuple(fim), (1.25, 1.25, .72)))
    return tronco, tufos, None, ((0, 0, 2.3), .62), 4.2


ARVORES = {"ancia": ancia, "barriguda": barriguda, "trancada": trancada}


# ---- O casulo ----

def contorno(t):
    """Meia largura do casulo, de 0 embaixo a 1 em cima: gota gorda, com bico."""
    return max(0, math.sin(math.pi * t ** .8)) ** .72 * (1 - .22 * t)


def casulo(p, vidro, base, alto, aberto=0.0, doente=False, fechado=False):
    """Gota âmbar presa numa raiz e abraçada por folhas. Aberto: as folhas viram uma flor e sobra só o fundo da gota.
    Fechado: o broto vazio, com todas as folhas até o bico e sem gota."""
    base, raio = Vector(base), alto * .43
    folha, clara = ("5f5548", "7a6a5a") if doente else ("5f8040", "86a24c")
    # Linhas e colunas de cada folha, e as linhas de onde sai uma nervura.
    (lados, linhas), (nu, nj), partem = ((20, 12), (11, 4), (3, 6)) if LEVE else ((32, 22), (14, 6), (2, 4, 6, 8, 10))
    bm = bmesh.new()
    aneis = []
    ate = .17 if aberto else .995
    for i in range(linhas):
        t = .015 + (ate - .015) * i / (linhas - 1)
        aneis.append([bm.verts.new(base + Vector((math.cos(a) * contorno(t) * raio, math.sin(a) * contorno(t) * raio, .1 + t * alto))) for a in (k * math.tau / lados for k in range(lados))])
    for a, b in zip(aneis, aneis[1:]):
        for k in range(lados):
            bm.faces.new((a[k], a[(k + 1) % lados], b[(k + 1) % lados], b[k]))
    bm.faces.new(aneis[0][::-1])
    if not aberto:
        bm.faces.new(aneis[-1])
    if not fechado:
        vidro.por(bm, ROXO if doente else "ffa63d", contraste=.2, vinco=180)
    # A frente, em +Y, fica sem folha: é por ali que se vê o Gelmo.
    for k in range(7):
        a0, camada = math.pi / 2 + (k + .5) * math.tau / 7, k % 2
        frente = abs((a0 - math.pi / 2 + math.pi) % math.tau - math.pi) < .6 and not fechado
        alcance = (.46 if frente else .98) if not aberto else 1
        bm, grade = bmesh.new(), []
        for i in range(nu + 1):
            u = i / nu
            t = .02 + u * alcance * .97
            meia = (.78 if fechado else .46 if frente and not aberto else .62) * math.sin(math.pi * min(1, .1 + .9 * u)) ** .7 * (1 - .15 * u) + .004
            fila = []
            for j in range(nj + 1):
                s = j * 2 / nj - 1
                a = a0 + s * meia
                if aberto:
                    # A pétala sobe um pouco, deita para fora e enrola a ponta.
                    fora = raio * (.35 + .95 * u + .12 * math.sin(math.pi * u))
                    h = .1 + alto * (.30 * math.sin(math.pi * min(1, u * .75)) - .10 * u * u)
                    q = Vector((math.cos(a0) * fora, math.sin(a0) * fora, h + .1 * s * s * raio)) + Vector((-math.sin(a0), math.cos(a0), 0)) * s * meia * raio * .85
                else:
                    r = contorno(t) * raio * (1.03 + .05 * camada) + .012 + .05 * (1 - abs(s)) ** 3
                    if frente:
                        r += .10 * u ** 3
                    q = Vector((math.cos(a) * r, math.sin(a) * r, .1 + t * alto))
                fila.append(bm.verts.new(base + q))
            grade.append(fila)
        def fora_da_folha(q, quanto):
            return q.lerp(base + Vector((0, 0, q.z - base.z)), -quanto)
        c = nj // 2
        meio = [fora_da_folha(f[c].co, .03 if LEVE else .012) for f in grade]
        ramos = [[fora_da_folha(grade[min(nu, i + k)][c + s * k].co, .022 if LEVE else .008) for k in range(c + 1)] for i in partem for s in (-1, 1)]
        if aberto:
            meio, ramos = [f[c].co + Vector((0, 0, .015)) for f in grade], []
        for a, b in zip(grade, grade[1:]):
            for j in range(nj):
                bm.faces.new((a[j], b[j], b[j + 1], a[j + 1]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if not LEVE:
            bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.03)
        p.por(bm, clara if camada else folha, contraste=.12, vinco=180)
        # Nervuras em relevo: a do meio e as que saem dela.
        nervura = "9a8c78" if doente else "b7cc78"
        p.por(g.tubo(meio, [.03 * (1 - i / (nu + 2)) + .006 for i in range(len(meio))], 4 if LEVE else 6), nervura, contraste=.1, vinco=180)
        for ramo in ramos:
            p.por(g.tubo(ramo, [.018, .013, .004] if LEVE else [.014, .012, .009, .004], 3 if LEVE else 5), nervura, contraste=.1, vinco=180)


def cordao(p, de, base, alto, cores, aberto=False, musgo=-.15):
    """A raiz que alimenta o casulo: deita no chão, abraça a base e, fechado, sobe por trás até o bico. Sem de: só o que abraça."""
    base, pedacos = Vector(base), []
    if de is not None:
        de = Vector(de)
        rumo = (base - de).normalized()
        lado = Vector((-rumo.y, rumo.x, 0))
        pedacos.append(galho([de + Vector((0, 0, -.35)), de.lerp(base, .5) + lado * .25 + Vector((0, 0, .1)), base + Vector((0, 0, .06))], .2, .24, 14, .04, 3))
    pedacos.append(g.bola(base + Vector((0, 0, .02)), (alto * .24, alto * .24, .17), 3))
    for k in range(5):
        a = k * math.tau / 5 + .4
        d = Vector((math.cos(a), math.sin(a), 0))
        pedacos.append(galho([base + Vector((0, 0, .08)), base + d * alto * .3 + Vector((0, 0, .08)), base + d * alto * .52 + Vector((0, 0, -.1))], .12, .04, 10, .05, k))
    if not aberto:
        tras = -Vector((0, 1, 0))
        pedacos.append(galho([base + tras * alto * .2, base + tras * alto * .56 + Vector((0, 0, alto * .35)), base + tras * alto * .46 + Vector((0, 0, alto * .85)), base + Vector((0, -.02, alto * 1.06))], .11, .06, 18, .02, 1))
    pintar(p, soldar(pedacos, .035, 5), cores, musgo=musgo)


def raiz_solta(p, base, cores):
    """Vem da árvore para a base do casulo: mergulha e volta à tona, para não depender do relevo. O jogo a gira para a árvore, que aqui fica em -Y."""
    base = Vector(base)
    pontos = [base + Vector(q) for q in ((0, 0, .04), (.08, -.6, .12), (-.06, -1.2, -.12), (-.1, -1.7, .1), (.08, -2.3, -.16))]
    pintar(p, soldar([galho(pontos, .22, .13, 24, .04, 3)], .04, 5), cores, musgo=-.2)


# Os quatro estágios do jogo: altura da gota, aberto, fechado.
ESTAGIOS = {"Broto": (.95, 0, True), "Pequeno": (1.35, 0, False), "Maduro": (2.25, 0, False), "Aberto": (2.0, 1, False)}
# O tamanho do Gelmo que dorme no Maduro.
DORMINDO = .74


def estagio(nome, onde, material, de_vidro):
    """Um estágio leve: a madeira reduzida e as folhas numa malha, e a gota, que é transparente, em outra."""
    alto, aberto, fechado = ESTAGIOS[nome]
    madeira, folhas, gota = e.Peca(nome + "Madeira"), e.Peca(nome + "Folhas"), e.Peca(nome + "Gota")
    cordao(madeira, None, onde, alto, CASCA, aberto, -.3)
    casulo(folhas, gota, onde, alto, aberto, False, fechado)
    cheia = e.objeto(madeira, material)
    prontos = [e.reduzir(cheia, 750, nome + "MadeiraLeve"), e.objeto(folhas, material)]
    bpy.data.objects.remove(cheia)
    if gota.pontos:
        prontos.append(e.objeto(gota, de_vidro))
    print("ESTAGIO", nome, [(o.name, sum(len(f.vertices) - 2 for f in o.data.polygons)) for o in prontos])
    return prontos


def dormir(q, olhos):
    """No casulo: olhos fechados e queixo no peito."""
    olhos.value = 1
    g.parado(q, .1)
    q.girar("cabeca", x=-20)
    g.balancar_barba(q, 14, 0)


def dorminhoco(corpo, matriz, alvo=1500):
    """O Gelmo na pose atual, numa malha só e leve, para dormir atrás da gota."""
    grafo, bm = bpy.context.evaluated_depsgraph_get(), bmesh.new()
    for o in corpo:
        pronto = o.evaluated_get(grafo)
        m = bpy.data.meshes.new_from_object(pronto)
        m.transform(pronto.matrix_world)
        bm.from_mesh(m)
        bpy.data.meshes.remove(m)
    for f in bm.faces:
        f.material_index = 0
    m = bpy.data.meshes.new("Dorminhoco")
    bm.to_mesh(m)
    bm.free()
    m.materials.append(g.criar_material("Dorminhoco"))
    inteiro = bpy.data.objects.new("inteiro", m)
    bpy.context.collection.objects.link(inteiro)
    leve = e.reduzir(inteiro, alvo, "Dorminhoco")
    bpy.data.objects.remove(inteiro)
    leve.matrix_world = matriz
    print("DORMINHOCO", len(leve.data.polygons))
    return leve


# ---- Jogo ----

# A barriga cabe nos 3x3 blocos do posto; a copa e as raízes passam. Lugar: do canto do posto ao meio do tronco.
NO_POSTO, LUGAR = .78, (1.5, 1.0)


def exportar(caminho):
    """Uma malha com três materiais (tronco pintado em imagem, enfeites e folhas), a semente à parte e o lugar dela."""
    global LEVE, NO_JOGO
    LEVE = NO_JOGO = True
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sorte = random.Random(5)
    p, folhas, caroco, tronco = e.Peca("Enfeites"), e.Peca("Folhas"), e.Peca("Semente"), e.Peca("tronco")
    pedacos, tufos, cava, (centro, tamanho), _ = barriguda(sorte)
    pintar(tronco, soldar(pedacos), CASCA, cava, -.1, (.72, 3.02, 3.42))
    copa(folhas, tufos, FOLHAS, sorte, flores=.02)
    for c, r in tufos:
        for _ in range(3):
            a = sorte.uniform(0, math.tau)
            cipo(folhas, (c[0] + math.sin(a) * r[0] * .75, c[1] + math.cos(a) * r[1] * .75, c[2] - r[2] * .55), sorte.uniform(.6, 1.5), sorte, FOLHAS)
    enfeitar(p, BVHTree.FromPolygons(tronco.pontos, tronco.faces), False)
    semente(caroco, (0, 0, 0), .85)

    inteiro = e.objeto(tronco, casca_em_pe())
    leve = e.reduzir(inteiro, 5000, "Tronco")
    bpy.context.view_layer.update()
    z.assar(leve, [inteiro], 1024, .08)
    leve.data.materials[0].use_backface_culling = True
    # A cor já está na imagem: por vértice, fica tudo branco.
    cor = leve.data.color_attributes["Cor"]
    cor.data.foreach_set("color", np.ones(len(cor.data) * 4, np.float32))
    bpy.data.objects.remove(inteiro)
    cheio = e.objeto(p, g.criar_material("Enfeites"))
    # Pedra e musgo não têm imagem que os escureça: a cor desce aqui, para combinar com a do Gelmo.
    cor = cheio.data.color_attributes["Cor"]
    tons = np.empty(len(cor.data) * 4, np.float32)
    cor.data.foreach_get("color", tons)
    tons.reshape(-1, 4)[:, :3] *= .55
    cor.data.foreach_set("color", tons)
    enfeites = e.reduzir(cheio, 11000, "EnfeitesLeve")
    bpy.data.objects.remove(cheio)
    copado = e.objeto(folhas, g.criar_material("Folhas"))
    for o in (leve, enfeites, copado):
        e.ativar(o)
        for m in list(o.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)
    e.ativar(leve)
    enfeites.select_set(True)
    copado.select_set(True)
    bpy.ops.object.join()
    leve.name = leve.data.name = "Arvore"
    # A frente da árvore é +Y aqui e +Z no jogo.
    posto = Matrix.Translation((LUGAR[0], -LUGAR[1], 0)) @ Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Scale(NO_POSTO, 4)
    leve.data.transform(posto)
    g.em_triangulos(leve.data)
    leve.data.validate()
    solta = e.reduzir(e.objeto(caroco, g.criar_material("Semente")), 500, "SementeLeve")
    bpy.data.objects.remove(bpy.data.objects["Semente"])
    solta.name = solta.data.name = "Semente"
    lugar = bpy.data.objects.new("LugarSemente", None)
    bpy.context.collection.objects.link(lugar)
    lugar.matrix_world = posto @ Matrix.Translation(centro) @ Matrix.Scale(tamanho / .85, 4)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in (leve, solta, lugar):
        o.hide_render = False
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_apply=True, export_animations=False,
                              export_tangents=True, export_vertex_color="MATERIAL", export_cameras=False, export_lights=False)
    print("ARVORE", [(o.name, sum(len(f.vertices) - 2 for f in o.data.polygons), [m.name for m in o.data.materials]) for o in (leve, solta)])


def exportar_casulo(caminho):
    """Os quatro estágios, com a origem na base e a frente em +Z no jogo; as gotas, a raiz e o Gelmo que dorme são malhas à parte."""
    global LEVE
    LEVE = True
    _, armadura, corpo, *_ = e.estudio(os.path.splitext(caminho)[0])
    armadura.scale = (g.ESCALA,) * 3
    g.ensinar_a_piscar(corpo[2])
    q = g.Pose(armadura)
    dormir(q, corpo[2].data.shape_keys.key_blocks["piscar"])
    q.gravar(1)
    bpy.context.view_layer.update()
    comum = g.criar_material("Casulo")
    prontos = [dorminhoco(corpo, Matrix.Translation((0, 0, .5)) @ Matrix.Scale(DORMINDO, 4))]

    def escurecer(o):
        """Como na árvore: a madeira sem imagem fica clara demais no jogo."""
        cor = o.data.color_attributes["Cor"]
        tons = np.empty(len(cor.data) * 4, np.float32)
        cor.data.foreach_get("color", tons)
        tons.reshape(-1, 4)[:, :3] *= .55
        cor.data.foreach_set("color", tons)

    for nome in ESTAGIOS:
        madeira, folhas, *gota = estagio(nome, (0, 0, 0), comum, comum)
        escurecer(madeira)
        e.ativar(madeira)
        folhas.select_set(True)
        bpy.ops.object.join()
        madeira.name = madeira.data.name = nome
        prontos += [madeira, *gota]
    raiz = e.Peca("raiz")
    raiz_solta(raiz, (0, 0, 0), CASCA)
    cheia = e.objeto(raiz, comum)
    leve = e.reduzir(cheia, 350, "Raiz")
    bpy.data.objects.remove(cheia)
    escurecer(leve)
    prontos.append(leve)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in prontos:
        o.data.transform(Matrix.Rotation(math.pi, 4, "Z") @ o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
        g.em_triangulos(o.data)
        o.data.validate()
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_apply=True, export_animations=False,
                              export_vertex_color="MATERIAL", export_cameras=False, export_lights=False)
    print("CASULO", [(o.name, len(o.data.polygons)) for o in prontos])


# ---- Fotos ----

def material(nome, tipo="liso", **ajuste):
    m = z.textura(nome, tipo)
    pele = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    for campo, valor in ajuste.items():
        pele.inputs[campo.replace("_", " ")].default_value = valor
    return m


def brilho(nome, cor, forca, alfa=1):
    m = material(nome, Emission_Color=(*g.linear(cor), 1), Emission_Strength=forca, Roughness=.25, Alpha=alfa)
    if alfa < 1:
        m.surface_render_method = "BLENDED"
        m.use_backface_culling = True
    return m


def casca_em_pe():
    m = z.textura("casca", "casca")
    for n in m.node_tree.nodes:
        if n.type == "MAPPING":
            n.inputs["Scale"].default_value = (1.5, 1.5, .22)
        elif n.type == "TEX_NOISE":
            n.inputs["Scale"].default_value = 5
        elif n.type == "MAP_RANGE" and n.inputs["To Min"].default_value > .5:
            n.inputs["To Min"].default_value = .74
    return m


def lampada(onde, cor, forca, raio=.4):
    l = bpy.data.objects.new("Lampada", bpy.data.lights.new("Lampada", "POINT"))
    l.data.energy, l.data.color, l.data.shadow_soft_size, l.location = forca, g.linear(cor), raio, onde
    bpy.context.collection.objects.link(l)


def juntar(pasta):
    """As três árvores lado a lado, sãs e infectadas."""
    for fim in ("", "-doente"):
        fotos = []
        for nome in ARVORES:
            i = bpy.data.images.load(os.path.join(pasta, f"arvore-{nome}{fim}.png"))
            fotos.append(np.array(i.pixels[:], dtype=np.float32).reshape(i.size[1], i.size[0], 4))
        e.salvar(np.hstack(fotos), os.path.join(pasta, f"arvore-mae{fim}.png"))


def principal():
    if sys.argv[-1] == "juntar":
        juntar(os.path.abspath(sys.argv[-2]))
        return
    global LEVE
    pasta, nome, *resto = sys.argv[sys.argv.index("--") + 1:]
    LEVE, g.PEITO = "leve" in resto, "cristal" if "cristal" in resto else "semente"
    doente = "doente" in resto
    if "rascunho" in resto:
        g.pintar_textura = g.assar_escultura = lambda *_: None
    prefixo = os.path.join(pasta, "arvore-" + nome + ("-doente" if doente else "") + "".join("-" + r for r in resto if r in ("leve", "cristal", "costas")))
    cena, armadura, corpo, _, camera, texto, foto = e.estudio(prefixo)
    armadura.scale = (g.ESCALA,) * 3
    texto.hide_render = True
    z.chao(cena)
    camera.data.type, camera.data.lens = "PERSP", 50
    casca, liso, folhagem = casca_em_pe(), material("liso2", Roughness=.75), material("folhagem", Roughness=.8)
    aceso = brilho("aceso", ROXO if doente else AMBAR, .3 if doente else .75)
    vidro = brilho("vidro", ROXO if doente else "ff8a1f", .25, .42)
    micelio = brilho("micelio", ROXO, .35)
    cores, tons = (FUNDA, MORTAS) if doente else (CASCA, FOLHAS)
    sorte = random.Random(5)
    p, folhas, luzes, ambar, tronco = e.Peca("pecas"), e.Peca("folhas"), e.Peca("semente"), e.Peca("vidro"), e.Peca("tronco")

    def gelmo(x, y, giro, pose, escala=1, sobe=0):
        q = g.Pose(armadura)
        pose(q)
        q.gravar(1)
        bpy.context.view_layer.update()
        z.congelar(corpo, Matrix.Translation((x, y, sobe)) @ Matrix.Rotation(math.radians(giro), 4, "Z") @ Matrix.Scale(escala, 4))

    g.ensinar_a_piscar(corpo[2])
    olhos = corpo[2].data.shape_keys.key_blocks["piscar"]
    if nome == "peito":
        # O Gelmo sozinho: de corpo inteiro e o peito de perto.
        cena.render.resolution_x, cena.render.resolution_y = 700, 800
        q = g.Pose(armadura)
        g.parado(q, .1)
        q.gravar(1)
        fotos = []
        for de, para in (((1.0, 3.35, 1.35), (0, 0, .84)), ((.35, 2.3, 1.2), (0, .3, 1.07))):
            e.olhar(camera, de, para)
            fotos.append(foto())
        e.salvar(np.hstack(fotos), prefixo + ".png")
        return
    # Os casulos são modelos à parte: o jogo os põe e tira conforme nascem os Gelmos.
    if nome in ("estagios", "comparar"):
        def moldura(x):
            """O 3x2 que o posto ocupa."""
            q = [(x - 1.5, -.62), (x + 1.5, -.62), (x + 1.5, 1.38), (x - 1.5, 1.38)]
            for a, b in zip(q, q[1:] + q[:1]):
                p.por(g.tubo([(*a, .012), (*b, .012)], [.022, .022], 6), "f2ead8", contraste=0, vinco=180)
        lugares = list(zip(ESTAGIOS, (5.1, 1.7, -1.7, -5.1))) if nome == "estagios" else [("Maduro", -1.7)]
        for qual, x in lugares:
            LEVE = True
            estagio(qual, (x, 0, 0), liso, vidro)
            raiz = e.Peca("raiz")
            raiz_solta(raiz, (x, 0, 0), CASCA)
            cheia = e.objeto(raiz, liso)
            e.reduzir(cheia, 350, "RaizLeve")
            bpy.data.objects.remove(cheia)
            moldura(x)
            alto = ESTAGIOS[qual][0]
            if qual != "Broto":
                lampada((x, .1, alto * (.25 if qual == "Aberto" else .5)), AMBAR, 5 if qual == "Pequeno" else 14)
            if qual == "Maduro":
                q = g.Pose(armadura)
                dormir(q, olhos)
                q.gravar(1)
                bpy.context.view_layer.update()
                dorminhoco(corpo, Matrix.Translation((x, 0, .5)) @ Matrix.Scale(DORMINDO, 4))
                olhos.value = 0
        LEVE = False
        if nome == "estagios":
            gelmo(-5.1, .05, 0, lambda q: g.parado(q, .3), 1, .16)
            cena.render.resolution_x, cena.render.resolution_y = 1900, 700
            vista = ((9, -17, 7.5) if "costas" in resto else (0, 19.5, 7.0)), (0, 0, .8)
        else:
            cordao(tronco, (1.4, -2.6, 0), (1.7, 0, 0), 2.25, cores)
            casulo(p, ambar, (1.7, 0, 0), 2.25)
            lampada((1.7, .1, 1.1), AMBAR, 14)
            gelmo(1.7, 0, 0, lambda q: dormir(q, olhos), DORMINDO, .5)
            moldura(1.7)
            cena.render.resolution_x, cena.render.resolution_y = 1400, 800
            vista = (0, 7.6, 3.0), (0, 0, 1.0)
        for o in corpo:
            o.hide_render = True
        for peca, m in ((tronco, casca), (p, liso), (ambar, vidro)):
            if peca.pontos:
                e.objeto(peca, m)
        e.olhar(camera, *vista)
        if nome == "estagios" and "costas" not in resto:
            for qual, x in lugares:
                nome_ = texto.copy()
                nome_.data = texto.data.copy()
                nome_.data.body, nome_.data.size, nome_.hide_render = {"Broto": "1. VAZIO", "Pequeno": "2. PEQUENO", "Maduro": "3. MADURO", "Aberto": "4. ABERTO"}[qual], .42, False
                nome_.matrix_world = Matrix.Translation((x, 2.1, .1)) @ camera.rotation_euler.to_matrix().to_4x4()
                bpy.context.collection.objects.link(nome_)
        e.salvar(foto(), prefixo + ".png")
        return
    pes, cascas = e.Peca("casulos_raiz"), e.Peca("casulos")
    if nome == "casulo":
        for x, alto, aberto in ((2.7, .95, 0), (0, 2.45, 0), (-3.3, 2.45, 1)):
            base = (x, 0, 0)
            cordao(tronco, (x - .3, -2.6, 0), base, alto, cores, aberto)
            casulo(p, ambar, base, alto, aberto)
            lampada((x, .1, alto * (.25 if aberto else .5)), AMBAR, 14 if alto > 1 else 5)
        gelmo(0, 0, 0, lambda q: dormir(q, olhos), .8, .55)
        olhos.value = 0
        gelmo(-3.3, .05, 0, lambda q: g.parado(q, .3), 1, .16)
        cena.render.resolution_x, cena.render.resolution_y = 1500, 720
        vista = (-.3, 11.4, 3.9), (-.55, 0, 1.12)
    else:
        pedacos, tufos, cava, (centro, tamanho), alto = ARVORES[nome](sorte)
        pintar(tronco, soldar(pedacos), cores, cava, 0 if doente else -.1 if nome == "barriguda" else .02, (.72, 3.02, 3.42) if nome == "barriguda" else ())
        copa(folhas, tufos, tons, sorte, .22 if doente else 1, flores=0 if doente else .02)
        if doente:
            # Sem folhas, aparecem os gravetos.
            for c, r in tufos:
                for k in range(16):
                    d = Vector((sorte.gauss(0, 1), sorte.gauss(0, 1), sorte.gauss(.3, .8))).normalized()
                    ponta = Vector(c) + Vector((d.x * r[0], d.y * r[1], d.z * r[2])) * .97
                    pintar(tronco, galho([c, Vector(c).lerp(ponta, .5) + Vector((0, 0, .12)), ponta], .075, .018, 8, .12, k), cores)
        else:
            for c, r in tufos:
                for _ in range(3):
                    a = sorte.uniform(0, math.tau)
                    cipo(folhas, (c[0] + math.sin(a) * r[0] * .75, c[1] + math.cos(a) * r[1] * .75, c[2] - r[2] * .55), sorte.uniform(.6, 1.5), sorte, tons)
        semente(luzes, centro, tamanho, "8f7a9c" if doente else AMBAR)
        lampada(Vector(centro) + Vector((0, tamanho * 1.1, 0)), ROXO if doente else AMBAR, 12 if doente else 28)
        if nome == "barriguda":
            enfeitar(p, BVHTree.FromPolygons(tronco.pontos, tronco.faces), doente)
        if nome == "trancada":
            for k in range(3):
                a = k * math.tau / 3
                tronco_fio = [(math.sin(a) * .5, math.cos(a) * .5, 3.9), (math.sin(a + .6) * .3, math.cos(a + .6) * .3, 3.35), (0, 0, centro[2] + tamanho * .95)]
                pintar(tronco, galho(tronco_fio, .08, .035, 12, .03, k), cores)
        # Dois casulos nas raízes da frente: um pequeno e um maduro.
        for x, y, tam in ((-2.35, 2.0, 1.0), (2.25, 1.9, 2.3)):
            cordao(pes, (x * .45, y * .45, 0), (x, y, 0), tam, cores, musgo=0 if doente else -.15)
            casulo(cascas, ambar, (x, y, 0), tam, 0, doente)
            lampada((x, y + .1, tam * .5), ROXO if doente else AMBAR, 2 if doente else 9)
        gelmo(2.25, 1.9, 0, dormir, .76, .5)
        olhos.value = 0
        gelmo(-.75, 3.75, -165, lambda q: g.parado(q, .1))
        if doente:
            so_tronco = e.Peca("t")
            so_tronco.pontos, so_tronco.faces = tronco.pontos, tronco.faces
            fios = e.Peca("fios")
            infectar(p, fios, so_tronco, sorte, alto, cava)
            e.objeto(fios, micelio)
        cena.render.resolution_x, cena.render.resolution_y = 900, 1000
        vista = ((-6, -13.6, 6.2) if "costas" in resto else (3.6, 14.6, 4.6)), (0, 0, 3.35)
    for o in corpo:
        o.hide_render = True
    for peca, m in ((tronco, casca), (p, liso), (pes, casca), (cascas, liso), (folhas, folhagem), (luzes, aceso), (ambar, vidro)):
        if peca.pontos:
            o, quantos = e.objeto(peca, m), peca.triangulos()
            alvo = {"tronco": 5000, "pecas": 4500, "semente": 500}.get(peca.nome) if LEVE else None
            if alvo and quantos > alvo:
                leve = e.reduzir(o, alvo, peca.nome + "Leve")
                o.hide_render, quantos = True, len(leve.data.polygons)
            print("PARTE", peca.nome, quantos)
    e.olhar(camera, *vista)
    if nome != "casulo":
        texto.data.body = {"ancia": "1. ANCIÃ", "barriguda": "2. BARRIGUDA", "trancada": "3. TRANÇADA"}[nome] + (" INFECTADA" if doente else "") + (" LEVE" if LEVE else "")
        texto.data.size, texto.hide_render = .034, False
        texto.matrix_world = camera.matrix_world @ Matrix.Translation((0, -.335, -1))
    e.salvar(foto(), prefixo + ".png")


if __name__ == "__main__":
    destino = sys.argv[sys.argv.index("--") + 1]
    if destino.endswith(".glb"):
        (exportar_casulo if "casulo" in os.path.basename(destino) else exportar)(os.path.abspath(destino))
    else:
        principal()
