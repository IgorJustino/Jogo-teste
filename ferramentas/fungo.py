"""Propostas de inimigo do fungo. São só fotos para escolher: nada disto está no jogo.

Fotos:  blender --background --factory-startup --python ferramentas/fungo.py -- pasta (tomado|chapelao|fera) [rascunho]
Juntar: o mesmo comando, com juntar no lugar do nome.
Uma unidade é um bloco do terreno, e a frente de cada um olha para +Y. A ideia está em docs/faccoes-e-nucleo.md.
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
import arvore as a
import equipamentos as e
import gelmo as g

CARNE, FUNDA = "6b5c74", "2a2133"
ROXO, CLARO, ESCURO = a.ROXO, a.CLARO, "5b4384"
FERRO, FERRUGEM, OSSO = "5a5560", "7a4a35", "cfc4ae"
ACESO = "c583ff"
NOMES = {"tomado": "1. TOMADO", "chapelao": "2. CHAPELÃO", "fera": "3. FERA"}


# ---- Formas ----

def suave(x, de, ate):
    t = min(1, max(0, (x - de) / (ate - de)))
    return t * t * (3 - 2 * t)


def tingir(p, bm, cor, vinco=180, contraste=.12):
    """Como Peca.por, mas a cor vem de cada ponto, para as manchas saírem macias. cor(ponto) devolve um tom linear;
    também pode ser a lista com o tom de cada ponto."""
    inicio = len(p.pontos)
    p.por(bm.copy(), "ffffff", contraste=0, vinco=vinco)
    bm.normal_update()
    tons = [(cor(v.co) if callable(cor) else cor[i]) * (1 + contraste * (v.normal.z * .7 + v.normal.y * .3) * 2) for i, v in enumerate(bm.verts)]
    bm.verts.index_update()
    cores = [tons[v.index] for f in bm.faces for v in f.verts]
    p.cores[len(p.cores) - len(cores):] = cores
    bm.free()


def misturar(c, d, quanto):
    return c + (d - c) * quanto


def carne(p, pedacos, cores=(CARNE, FUNDA), voxel=.028, fibra=.022, rumo=(1, 1, .3), buracos=(), pe=1.0):
    """Corpo de micélio: pedaços soldados, com fibras ao longo do rumo. buracos: (centro, raio, fundo) de olhos e bocas."""
    bm = a.soldar(pedacos, voxel, 5)
    bm.normal_update()
    base, fundo = (g.linear(c) for c in cores)
    novas, tons = [], []
    for v in bm.verts:
        q, n = v.co, v.normal
        f = noise.noise(Vector((q.x * 7 * rumo[0], q.y * 7 * rumo[1], q.z * 7 * rumo[2])))
        f += .5 * noise.noise(Vector((q.x * 17 * rumo[0], q.y * 17 * rumo[1], q.z * 17 * rumo[2])))
        quanto = min(1, max(0, .55 + f * .95))
        co = q + n * (quanto - .5) * fibra
        tom = (fundo + (base - fundo) * (.18 + .82 * quanto)) * (.72 + .4 * (n.z * .5 + .5))
        # Manchas claras de mofo, mais em cima.
        mofo = suave(noise.noise(q * 2.6 + Vector((4, 1, 7))) + .35 * n.z, .28, .5)
        tom = tom + (g.linear("a99bb5") * (.7 + .4 * quanto) - tom) * .6 * mofo
        # Mais escuro perto do chão, de tanto se arrastar na terra.
        tom = tom * (pe + (1 - pe) * suave(q.z, .05, .75))
        for c, r, funda in buracos:
            d = (q - Vector(c)).length / r
            if d < 1.3:
                dentro = 1 - suave(d, .55, 1.2)
                co, tom = co - n * funda * dentro, tom * (1 - .88 * dentro)
        novas.append(co)
        tons.append(tom)
    for v, co in zip(bm.verts, novas):
        v.co = co
    bm.verts.index_update()
    inicio = len(p.pontos)
    p.pontos += [v.co.copy() for v in bm.verts]
    for f in bm.faces:
        p.faces.append([inicio + v.index for v in f.verts])
        p.suaves.append(True)
        p.cores += [tons[v.index] for v in f.verts]
    casca = BVHTree.FromBMesh(bm)
    bm.free()
    return casca


def chapeu(p, luz, topo, raio, alto, tomba=(0, 0, 0), laminas=30, pintas=9, sorte=None, cor="7450ad", franja=.0):
    """Chapéu de cogumelo com a borda virada para dentro, lâminas embaixo e pintas."""
    giro = Matrix.Translation(topo) @ (Matrix.Rotation(tomba[0], 4, "X") @ Matrix.Rotation(tomba[1], 4, "Y"))
    perfil = [(0, 1), (.3, .96), (.58, .8), (.8, .55), (.95, .24), (1, .02), (.97, -.12), (.88, -.14), (.7, -.02), (.3, .1), (.12, .12)]
    # Mais anéis entre os do perfil; do sétimo em diante é a parte de baixo.
    fino = [((1 - t) * r0 + t * r1, (1 - t) * h0 + t * h1, i + t) for i, ((r0, h0), (r1, h1)) in enumerate(zip(perfil, perfil[1:])) for t in (0, 1 / 3, 2 / 3)]
    lados, aneis = 72, []
    fase = topo[0] * 3 + topo[2]
    for r, h, _ in fino:
        volta = []
        for k in range(lados):
            t = k * math.tau / lados
            onda = 1 + (.045 * math.sin(3 * t + fase) + .03 * math.sin(5 * t + 1 + fase)) * r
            cai = franja * r ** 3 * (.5 + .5 * math.sin(4 * t + fase))
            volta.append(giro @ Vector((math.cos(t) * r * raio * onda, math.sin(t) * r * raio * onda, h * alto - cai)))
        aneis.append(volta)
    bm = e.costurar(aneis, False)
    inv = giro.inverted()
    base, escuro, borda, sombra = (g.linear(c) for c in (cor, "3f2a66", "b79be0", "33244a"))

    def tinta(co, anel):
        q = inv @ co
        r, volta = math.hypot(q.x, q.y) / raio, math.atan2(q.y, q.x)
        if anel > 6.7:
            return sombra
        risco = noise.noise(Vector((math.cos(volta) * 5, math.sin(volta) * 5, r * 1.2 + fase))) + .4 * noise.noise(Vector((math.cos(volta) * 14, math.sin(volta) * 14, r)))
        tom = misturar(escuro, base, suave(r + risco * .18, .1, .7))
        return misturar(tom, borda, suave(r + risco * .06, .86, 1.0) * .8) * (.92 + .22 * risco)
    bm.verts.ensure_lookup_table()
    tingir(p, bm, [tinta(v.co, fino[i // lados][2]) for i, v in enumerate(bm.verts)], contraste=.2)
    for k in range(laminas):
        t = k * math.tau / laminas
        d, l = Vector((math.cos(t), math.sin(t), 0)), Vector((-math.sin(t), math.cos(t), 0))
        volta = [(.16, .10), (.55, .02), (.9, -.1), (.9, -.02), (.55, .14), (.16, .2)]
        lado = []
        for s in (-1, 1):
            lado.append([giro @ (d * r * raio + l * s * .006 * (1 + r) * raio + Vector((0, 0, (h - .05) * alto))) for r, h in volta])
        p.por(e.costurar(lado, False), "a48fbd", contraste=.2, vinco=30)
    dados = random.Random(int(raio * 1000) + laminas)
    postas = []
    for _ in range(pintas * 12):
        if len(postas) >= pintas:
            break
        t, r = dados.uniform(0, math.tau), math.sqrt(dados.uniform(.02, .74))
        onde, tam = Vector((math.cos(t) * r, math.sin(t) * r)), dados.uniform(.045, .11)
        if any((onde - o).length < tam + q + .06 for o, q in postas):
            continue
        postas.append((onde, tam))
        h = float(np.interp(r, [q[0] for q in perfil[:6]], [q[1] for q in perfil[:6]]))
        inclina = float(np.interp(r, [0, .3, .58, .8, .95], [0, .4, .95, 1.8, 3.2])) * alto / raio
        n = Vector((math.cos(t) * inclina, math.sin(t) * inclina, 1)).normalized()
        bola = g.bola((0, 0, 0), (tam * raio, tam * raio, tam * raio * .38), 3)
        bola.transform(giro @ Matrix.Translation((onde.x * raio, onde.y * raio, h * alto - .004)) @ Vector((0, 0, 1)).rotation_difference(n).to_matrix().to_4x4())
        brilha = luz and len(postas) % 4 == 0
        (luz if brilha else p).por(bola, ACESO if brilha else CLARO, contraste=.15, vinco=180)
    return giro


def prateleiras(p, casca, lugares):
    """Orelhas de pau onde o raio encosta. Cada lugar: (de onde, para onde, raio)."""
    for de, para, raio in lugares:
        de, para = Vector(de), Vector(para)
        onde, n, *_ = casca.ray_cast(de, (para - de).normalized())
        if onde is not None:
            a.orelha(p, onde - n * raio * .15, Vector((n.x, n.y, 0)) if abs(n.z) < .9 else (de - para), raio)


def brotar(p, casca, de, para, alto, raio, tomba=(0, 0)):
    """Um cogumelo pequeno em pé onde o raio encosta."""
    de, para = Vector(de), Vector(para)
    onde, n, *_ = casca.ray_cast(de, (para - de).normalized())
    if onde is not None:
        a.cogumelo(p, onde, alto, raio, tomba)


def veias(luz, casca, linhas, grosso=.014):
    """Fios de micélio acesos rente à pele, por raios do lado de fora até o eixo do membro."""
    for pontos in linhas:
        fio = []
        for de, para in pontos:
            de, para = Vector(de), Vector(para)
            onde, n, *_ = casca.ray_cast(de, (para - de).normalized())
            if onde is not None:
                fio.append(onde + n * .004)
        # Onde o raio pulou para outra parte do corpo, o fio acaba.
        for i in range(1, len(fio)):
            if (fio[i] - fio[i - 1]).length > .19:
                fio = fio[:i]
                break
        if len(fio) > 2:
            luz.por(e.tubo(fio, [grosso * (1 - .6 * i / len(fio)) for i in range(len(fio))], 8), "b98be8", vinco=180)


def olho(luz, onde, raio, estica=1):
    luz.por(g.bola(onde, (raio * estica, raio * .6, raio), 3), ACESO, contraste=0, vinco=180)


def garra(p, de, ate, grosso, cor=OSSO):
    de, ate = Vector(de), Vector(ate)
    meio = de.lerp(ate, .5) + Vector((0, .25, .1)) * (ate - de).length * .5
    p.por(e.tubo([de, meio, ate], [grosso, grosso * .72, grosso * .12], 10), cor, contraste=.25, vinco=180)


def esporos(luz, sorte, centro, longe, quantos):
    for _ in range(quantos):
        d = Vector((sorte.gauss(0, 1), sorte.gauss(0, 1), sorte.gauss(.3, .8)))
        q = Vector(centro) + Vector((d.x * longe[0], d.y * longe[1], d.z * longe[2]))
        if q.z > .15:
            luz.por(g.bola(q, sorte.uniform(.008, .02), 1), ACESO, contraste=0, vinco=180)


# ---- 1. Tomado: a armadura velha que o fungo veste e arrebenta ----

def tomado(p, corpo, ferro, luz, sorte):
    b, t = g.bola, a.galho
    pedacos = [
        b((0, -.02, .98), (.24, .19, .2), 3), b((0, -.06, 1.3), (.3, .23, .3), 3), b((0, -.02, 1.5), (.3, .2, .16), 3),
        t([(0, 0, 1.5), (0, .1, 1.68), (0, .17, 1.78)], .12, .11, 8, 0), b((0, .19, 1.84), (.15, .16, .17), 3),
        # Pernas: a da frente firme, a de trás arrastada.
        t([(.15, 0, .95), (.22, .16, .55), (.2, .12, .1)], .13, .085, 10, .01), t([(-.15, -.02, .95), (-.24, -.04, .52), (-.25, -.24, .1)], .13, .085, 10, .01),
        b((.2, .2, .07), (.12, .2, .075), 3), b((-.25, -.16, .07), (.12, .2, .075), 3),
        # Braço da arma, magro.
        t([(-.32, 0, 1.5), (-.52, .03, 1.2), (-.5, .3, .98)], .1, .062, 10, .01), b((-.5, .34, .96), (.085, .085, .08), 3),
        # Braço tomado, enorme e quase no chão.
        b((.42, -.02, 1.52), (.24, .22, .22), 3), t([(.42, 0, 1.5), (.66, .02, 1.12), (.64, .22, .72)], .15, .2, 12, .02), b((.64, .26, .64), (.21, .2, .22), 3),
    ]
    dedos = []
    for x, y, abre in ((.48, .4, -.06), (.62, .47, 0), (.77, .4, .07), (.8, .2, .1)):
        dedos.append(((x, y, .55), (x + abre * .6, y + .07, .38), (x + abre, y + .03, .24)))
        pedacos.append(t(dedos[-1], .075, .05, 6, 0))
    casca = carne(corpo, pedacos, pe=.65)
    for d in dedos:
        garra(p, d[2], Vector(d[2]) + Vector((0, -.02, -.17)), .045)

    def ferrugem(q):
        m = noise.noise(q * 5.2) + .45 * noise.noise(q * 13) + .2 * noise.noise(q * 34)
        tom = misturar(g.linear("45414c"), g.linear("6d6873"), suave(m, -.6, .05))
        tom = misturar(tom, g.linear("8a4f35"), suave(m, .04, .2))
        return misturar(tom, g.linear("5c3226"), suave(m, .32, .55))

    # Peitoral em casca, aberto no lado do coração, por onde o fungo sai.
    aneis = [(-.03, .98, .3, .245), (-.03, 1.1, .325, .27), (-.05, 1.28, .385, .315), (-.05, 1.44, .385, .3), (-.03, 1.56, .3, .235), (-.01, 1.62, .2, .17)]
    bm = g.loft(aneis, 48)
    furo = Vector((.12, .27, 1.34))
    beira = lambda q: (Vector(((q.x - furo.x) / .17, (q.z - furo.z) / .19)).length + .14 * math.sin(7 * math.atan2(q.z - furo.z, q.x - furo.x)))
    fora = [f for f in bm.faces if f.calc_center_median().y > 0 and beira(f.calc_center_median()) < 1 or abs(f.normal.z) > .97]
    bmesh.ops.delete(bm, geom=fora, context="FACES")
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.028)
    tingir(ferro, bm, ferrugem, 40)
    for h, larg, fundo in ((.985, .315, .26), (1.13, .345, .29)):
        ferro.por(e.tubo([(math.sin(k * math.tau / 28) * larg, -.03 + math.cos(k * math.tau / 28) * fundo, h) for k in range(28)], [.02] * 28, 8, True), "46424c", vinco=180)
    tingir(ferro, e.barra([(0, .24, 1.0), (-.02, .285, 1.2), (-.03, .29, 1.42), (-.02, .23, 1.56)], [(.012, .012), (.02, .02), (.02, .02), (.01, .01)]), ferrugem, 180)
    # Saia de placas.
    for k in range(7):
        v = (k - 3) * .72
        d = Vector((math.sin(v), math.cos(v), 0))
        if k == 4:
            continue
        c0, c1 = Vector((d.x * .3, d.y * .25 - .03, .98)), Vector((d.x * .4, d.y * .33 - .03, .72 + .04 * (k % 2)))
        tingir(ferro, e.barra([c0, c0.lerp(c1, .5) + d * .02, c1], [(.115, .013), (.12, .015), (.085, .012)], (d.y, -d.x, 0)), ferrugem, 60)
    # Ombreira do lado da arma, em três placas.
    for k in range(3):
        bola = g.bola((0, 0, 0), (.2 - .012 * k, .2 - .012 * k, .15), 4)
        g.aparar(bola, (0, 0, .0), (0, 0, 1))
        bola.transform(Matrix.Translation((-.37 - .045 * k, 0, 1.53 - .075 * k)) @ Matrix.Rotation(math.radians(-24 - 13 * k), 4, "Y"))
        tingir(ferro, bola, ferrugem, 50)
    # Braçadeira, joelheiras e botas.
    tingir(ferro, e.tubo([(-.53, .1, 1.13), (-.505, .26, 1.01)], [.105, .088], 18), ferrugem, 60)
    for x, y, h, giro in ((.225, .2, .56, 0), (-.245, .02, .54, 0)):
        tingir(ferro, g.bola((x, y + .03, h), (.105, .09, .115), 3), ferrugem, 180)
    for x, y, de in ((.2, .13, .4), (-.25, -.2, .4)):
        topo = Vector((x * 1.04, y + .02 if x > 0 else y + .1, de))
        tingir(ferro, e.tubo([(x, y, .1), topo], [.115, .13], 20), ferrugem, 60)
        tingir(ferro, g.bola((x, y + .1, .075), (.128, .215, .09), 3), ferrugem, 180)
    # Elmo partido: cúpula, viseira com fenda e o lado que o chapéu levantou.
    elmo = Matrix.Translation((0, .19, 1.83)) @ Matrix.Rotation(math.radians(-8), 4, "X")
    bm = g.bola((0, 0, 0), (.225, .24, .27), 5)
    fenda = lambda q: q.y > .08 and (abs(q.z - .0) < .036 - .03 * abs(q.x) and abs(q.x) < .185 or abs(q.x) < .017 and -.16 < q.z < .0)
    quebra = lambda q: q.x > .03 + .05 * math.sin(q.y * 22) and q.z > .1 + .03 * math.sin(q.y * 30 + 1)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if fenda(f.calc_center_median()) or quebra(f.calc_center_median()) or f.calc_center_median().z < -.2], context="FACES")
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.02)
    bm.transform(elmo)
    tingir(ferro, bm, ferrugem, 50)
    corpo_escuro = g.bola((0, 0, 0), (.19, .205, .23), 3)
    corpo_escuro.transform(elmo)
    p.por(corpo_escuro, "1c1524", contraste=.1, vinco=180)
    for s in (-1, 1):
        olho(luz, elmo @ Vector((s * .085, .2, .0)), .03, 1.5)
    # O chapéu que arrebenta o elmo, e os filhotes dele.
    corpo_t = e.tubo([elmo @ Vector((.08, -.02, .1)), (.12, .13, 2.08), (.15, .11, 2.17)], [.09, .07, .075], 14)
    p.por(corpo_t, CLARO, vinco=180)
    chapeu(p, luz, (.15, .11, 2.15), .33, .23, (.1, .18, 0), 26, 9)
    for onde, alto, raio, tomba in (((.2, .2, 1.98), .16, .085, (.07, .04)), ((.16, .02, 1.98), .12, .07, (.06, -.06)), ((.03, .16, 2.03), .1, .05, (-.03, .03))):
        a.cogumelo(p, onde, alto, raio, tomba)
    # O fungo pelo furo do peito.
    miolo = a.soldar([g.bola((furo.x + dx, y - .03, furo.z + dz), r, 3) for dx, dz, r, y in ((0, 0, .1, .27), (-.09, .07, .07, .25), (.09, .07, .07, .23), (.03, -.11, .075, .26), (-.08, -.07, .06, .26), (.11, -.05, .06, .23), (0, .11, .06, .25))], .014, 3)
    tingir(luz, miolo, lambda q: misturar(g.linear("5a2f94"), g.linear("c79af5"), suave(noise.noise(q * 13) + (q.y - .25) * 3, -.3, .5)))
    for dx, dz, alto, raio, tx in ((-.1, .02, .1, .05, -.05), (.06, .1, .12, .06, .04), (.1, -.08, .07, .04, .05)):
        a.cogumelo(p, (furo.x + dx, .29, furo.z + dz), alto, raio, (tx, .09))
    # Prateleiras no ombro e no braço tomado.
    prateleiras(p, casca, [((.7, .5, 1.72), (.42, 0, 1.6), .16), ((1.1, .1, 1.62), (.42, 0, 1.55), .2), ((.95, -.4, 1.5), (.42, 0, 1.5), .17), ((1.2, .3, 1.32), (.6, 0, 1.3), .15),
        ((1.2, -.1, 1.12), (.62, 0, 1.12), .17), ((1.2, .3, .92), (.64, .1, .92), .14), ((.8, -.6, 1.25), (.5, 0, 1.25), .13), ((.35, -.8, 1.45), (.2, 0, 1.45), .12)])
    for x, y, alto, raio in ((.42, -.02, .2, .1), (.52, .07, .13, .07), (.33, -.1, .12, .06)):
        brotar(p, casca, (x, y, 2.2), (x, y, 1), alto, raio, (.02, -.02))
    veias(luz, casca, [[((1.2, .5 + .3 * math.sin(k), 1.35 - k * .09), (.64, .08, 1.3 - k * .09)) for k in range(9)], [((.5 + .05 * k, .9, 1.25 - k * .08), (.62, .1, 1.22 - k * .08)) for k in range(8)]])
    # Espada velha, quebrada na ponta.
    # A chapa fica de lado para quem olha de frente, senão some.
    m = Matrix.Rotation(math.radians(-14), 4, "Y") @ Matrix.Rotation(math.radians(-128), 4, "X") @ Matrix.Rotation(math.radians(70), 4, "Z")
    lam = e.lamina([(-.075, .1), (.075, .1), (.085, .5), (.06, .56), (.08, .62), (.075, .98), (.03, 1.04), (.01, .97), (-.03, 1.12), (-.075, .92)], .03, .026)
    m = Matrix.Translation((-.5, .36, .95)) @ m
    lam.transform(m)
    tingir(ferro, lam, ferrugem, 30)
    ferro.por(e.tubo([m @ Vector((0, -.14, .09)), m @ Vector((0, .14, .09))], [.028, .028], 12), "46424c", vinco=180)
    ferro.por(e.tubo([m @ Vector((0, 0, -.16)), m @ Vector((0, 0, .1))], [.026, .026], 12), "4a3428", vinco=180)
    esporos(luz, sorte, (.2, .1, 1.7), (.45, .35, .4), 34)
    return 2.4, [((.12, .55, 1.36), 2.2)]


# ---- 2. Chapelão: o cogumelo que anda ----

def chapelao(p, corpo, ferro, luz, sorte):
    b, t = g.bola, a.galho
    pedacos = [b((0, 0, .5), (.36, .33, .32), 3), b((0, .02, .8), (.29, .27, .32), 3), b((0, .03, 1.1), (.24, .22, .25), 3), t([(0, .02, 1.0), (0, -.04, 1.5)], .22, .15, 6, 0)]
    # Pernas de raiz, grossas em cima, com dedos que se espalham no chão.
    for x, y, px, py in ((.2, .1, .34, .3), (-.2, .1, -.38, .16), (.18, -.14, .34, -.34), (-.18, -.14, -.3, -.4)):
        pedacos.append(t([(x, y, .42), (px * 1.05, py * .95, .24), (px, py, .05)], .16, .11, 9, .01))
        for d in (-.5, .1, .7):
            r = math.atan2(px, py) + d
            pedacos.append(t([(px, py, .07), (px + math.sin(r) * .13, py + math.cos(r) * .13, .055), (px + math.sin(r) * .25, py + math.cos(r) * .25, .015)], .065, .02, 6, .01))
    # Braços compridos, um erguido para bater.
    maos = []
    for pontos, vira in ((((.22, .02, .98), (.52, .0, .82), (.6, .24, .52), (.55, .42, .36)), 1), (((-.22, .02, .98), (-.56, .04, 1.0), (-.74, .3, 1.02), (-.66, .56, 1.12)), -1)):
        pedacos.append(t(pontos, .105, .085, 14, .015))
        fim = Vector(pontos[-1])
        pedacos.append(b(fim, (.115, .11, .1), 3))
        rumo = (fim - Vector(pontos[-2])).normalized()
        for d in (-.75, 0, .75):
            lado = Vector((math.sin(d), math.cos(d), 0)) if vira > 0 else Vector((math.sin(d), math.cos(d) * .8, .35))
            q = fim + (rumo * .5 + lado).normalized() * .15
            r = q + (lado + Vector((0, 0, -.7))).normalized() * .12
            pedacos.append(t([fim, q, r], .055, .036, 6, 0))
            maos.append((r, r + (lado * .5 + Vector((0, 0, -1))).normalized() * .12))
    # Sobrancelhas de raiz, caídas para o meio: cara de bravo.
    pedacos += [t([(s * .24, .19, 1.1), (s * .13, .27, 1.075), (s * .03, .29, 1.0)], .05, .042, 7, 0) for s in (-1, 1)]
    olhos = [(-.115, .27, .99), (.115, .27, .99)]
    casca = carne(corpo, pedacos, ("c2b3b4", "57465e"), rumo=(1, 1, .22), fibra=.026, pe=.42,
        buracos=[(o, .085, .05) for o in olhos] + [((x, .28, .73 + .28 * abs(x)), .062, .06) for x in (-.13, -.065, 0, .065, .13)])
    for de, ate in maos:
        garra(p, de, ate, .032, "4a3a55")
    for o, s in zip(olhos, (-1, 1)):
        onde, n, *_ = casca.ray_cast(Vector((o[0], 1, o[2])), Vector((0, -1, 0)))
        olho(luz, onde + Vector((0, .012, 0)), .046, 1.2)
    # Dentes tortos.
    for k, x in enumerate((-.15, -.09, -.03, .035, .095, .15)):
        onde, n, *_ = casca.ray_cast(Vector((x, 1, .73)), Vector((0, -1, 0)))
        if onde is not None:
            cima = k % 2 == 0
            h = .73 + .28 * abs(x) + (.05 if cima else -.05)
            garra(p, (x, onde.y + .02, h), (x + .01, onde.y + .045, h + (-.09 if cima else .09)), .02)
    # Anel rasgado em volta do pescoço, como o de um cogumelo de verdade.
    aneis = []
    for r, h in ((.2, 1.26), (.3, 1.235), (.37, 1.17), (.38, 1.15), (.3, 1.21), (.2, 1.23)):
        aneis.append([(math.cos(v) * r * (1 + .05 * math.sin(5 * v)), .02 + math.sin(v) * r, h - (.05 * math.sin(7 * v) + .03 * math.sin(4 * v)) * (r - .2) / .18) for v in (k * math.tau / 48 for k in range(48))])
    p.por(e.costurar([[Vector(q) for q in anel] for anel in aneis], False), "cdbfd6", contraste=.3, vinco=180)
    chapeu(p, luz, (0, -.07, 1.46), .74, .52, (.2, .07, 0), 46, 24, franja=.07)
    # Filhotes nas costas e prateleiras na barriga.
    for x, y, h, alto, raio in ((.16, -.6, .72, .2, .1), (-.12, -.6, .82, .16, .085), (.02, -.6, .6, .15, .075), (-.24, -.6, .6, .13, .065), (.3, -.55, .5, .12, .06)):
        onde, n, *_ = casca.ray_cast(Vector((x, -1, h)), Vector((0, 1, 0)))
        if onde is not None:
            a.cogumelo(p, onde + Vector((0, .02, 0)), alto, raio, (x * .3, -.09))
    prateleiras(p, casca, [((.9, .3, .62), (0, 0, .62), .13), ((.8, .7, .47), (0, 0, .47), .11), ((-.9, .5, .55), (0, 0, .55), .14), ((-.9, .1, .72), (0, 0, .72), .1)])
    veias(luz, casca, [[((math.sin(v + .12 * k) * 1.2, math.cos(v + .12 * k) * 1.2, .3 + .055 * k), (0, 0, .3 + .055 * k)) for k in range(8)] for v in (-.6, .25, .9, 2.6, 3.6)], .012)
    esporos(luz, sorte, (0, .1, 1.0), (.75, .6, .4), 60)
    return 2.05, [((0, .5, 1.1), 1.6)]


# ---- 3. Fera: o javali que o fungo comeu ----

def fera(p, corpo, ferro, luz, sorte):
    b, t = g.bola, a.galho
    pedacos = [
        b((0, .32, .92), (.4, .46, .43), 3), b((0, .22, 1.16), (.27, .42, .27), 3), b((0, -.2, .84), (.33, .45, .33), 3), b((0, -.62, .82), (.31, .34, .33), 3),
        # Pescoço, cabeça baixa e focinho.
        b((0, .72, .94), (.31, .32, .32), 3), b((0, .98, .84), (.235, .28, .24), 3), t([(0, 1.0, .82), (0, 1.28, .7), (0, 1.42, .66)], .19, .135, 8, 0), b((0, 1.44, .655), (.135, .06, .115), 3),
        # Queixo caído, para a boca abrir.
        t([(0, .92, .66), (0, 1.14, .54), (0, 1.32, .5)], .13, .075, 8, 0),
        t([(0, -.86, .98), (.04, -1.08, .92), (.08, -1.15, .68)], .05, .022, 8, .01),
    ]
    for s in (-1, 1):
        avanca = .16 if s > 0 else -.1
        pedacos += [b((s * .27, .42, .74), (.17, .22, .28), 3), t([(s * .28, .42, .66), (s * .32, .46 + avanca * .6, .36), (s * .3, .44 + avanca, .1)], .15, .09, 9, .01), b((s * .3, .49 + avanca, .07), (.115, .15, .08), 3),
            b((s * .23, -.6, .72), (.17, .25, .26), 3), t([(s * .25, -.58, .62), (s * .3, -.5 - avanca * .5, .4), (s * .28, -.68 - avanca, .1)], .15, .075, 9, .01), b((s * .28, -.63 - avanca, .07), (.1, .14, .075), 3),
            t([(s * .17, .88, 1.02), (s * .29, .82, 1.16), (s * .36, .74, 1.2)], .075, .03, 6, 0)]
    pedacos += [t([(s * .2, 1.0, 1.03), (s * .19, 1.1, .985), (s * .12, 1.2, .9)], .05, .035, 7, 0) for s in (-1, 1)]
    olhos = [(-.165, 1.1, .9), (.165, 1.1, .9)]
    casca = carne(corpo, pedacos, ("5f5063", "231b2b"), rumo=(1, .35, .8), fibra=.03, pe=.6,
        buracos=[(o, .075, .035) for o in olhos] + [((s * .055, 1.5, .67), .035, .04) for s in (-1, 1)] + [((s * x, y, h), .075, .06) for s in (1,) for x, y, h in ((.33, -.02, .92), (.34, -.14, .86), (.34, -.26, .9), (.34, -.08, .78), (.33, -.2, .76))])
    for s, o in zip((-1, 1), olhos):
        onde, n, *_ = casca.ray_cast(Vector((s * .45, 1.38, 1.02)), (Vector((s * .1, 1.04, .88)) - Vector((s * .45, 1.38, 1.02))).normalized())
        if onde is not None:
            luz.por(g.bola(onde + n * .005, .042, 3), ACESO, contraste=0, vinco=180)
    # Presas: duas grandes para cima e duas curtas.
    for s in (-1, 1):
        p.por(e.tubo([(s * .1, 1.2, .55), (s * .22, 1.32, .56), (s * .27, 1.42, .7), (s * .23, 1.46, .86)], [.05, .048, .034, .006], 14), OSSO, contraste=.3, vinco=180)
        p.por(e.tubo([(s * .12, 1.06, .56), (s * .2, 1.13, .6), (s * .23, 1.18, .72)], [.034, .03, .005], 12), OSSO, contraste=.3, vinco=180)
        for k in range(4):
            garra(p, (s * (.075 - .008 * k), 1.12 + .06 * k, .545 - .01 * k), (s * (.08 - .008 * k), 1.125 + .06 * k, .63 - .01 * k), .015)
            garra(p, (s * (.115 - .008 * k), 1.14 + .07 * k, .66 - .008 * k), (s * (.11 - .008 * k), 1.15 + .07 * k, .585), .015)
        # Cascos.
        avanca = .16 if s > 0 else -.1
        for x, y in ((s * .3, .53 + avanca), (s * .28, -.59 - avanca)):
            for d in (-.045, .045):
                p.por(g.bola((x + d, y + .07, .045), (.05, .09, .055), 3), "2b2430", contraste=.3, vinco=180)
    # Costelas à mostra, com brilho dentro, do lado direito dele.
    for k in range(4):
        y = .02 - .115 * k
        fio = []
        for h in (1.06, .96, .86, .76, .66):
            onde, n, *_ = casca.ray_cast(Vector((1, y - (1.06 - h) * .15, h)), Vector((-1, 0, 0)))
            if onde is not None:
                fio.append(Vector((max(onde.x, .3 - abs(h - .86) * .25) + .015, onde.y, h)))
        if len(fio) > 2:
            p.por(e.tubo(fio, [.02, .027, .028, .026, .014][:len(fio)], 12), OSSO, contraste=.35, vinco=180)
    for y, h, r in ((-.03, .88, .07), (-.15, .82, .08), (-.26, .88, .06)):
        luz.por(g.bola((.265, y, h), (r * .6, r, r), 3), "a86fe0", contraste=.3, vinco=180)
    # Jardim de cogumelos no lombo, maior na corcunda.
    for x, y, raio, alto, tx, ty in ((0, .3, .34, .2, .05, .02), (.19, -.02, .22, .13, .1, .2), (-.2, .08, .25, .15, .08, -.22), (.03, -.32, .25, .15, -.15, .05), (-.14, -.58, .16, .1, -.1, -.15), (.15, -.62, .14, .09, -.1, .15), (.16, .5, .16, .1, .2, .15)):
        onde, n, *_ = casca.ray_cast(Vector((x, y, 3)), Vector((0, 0, -1)))
        topo = onde + Vector((x * .35, 0, raio * .75))
        p.por(e.tubo([onde - Vector((0, 0, .06)), onde.lerp(topo, .5), topo + Vector((0, 0, .03))], [raio * .3, raio * .22, raio * .24], 14), CLARO, vinco=180)
        chapeu(p, luz, topo, raio, alto, (-tx, ty, 0), 24, 8)
    for x, y, alto, raio in ((.08, .02, .12, .055), (-.05, -.15, .14, .06), (.2, .22, .1, .05), (-.18, -.32, .11, .05), (.02, .66, .12, .06), (-.12, .6, .09, .045), (.0, -.8, .1, .05), (.02, .95, .09, .04)):
        brotar(p, casca, (x, y, 3), (x, y, 0), alto, raio, (x * .2, 0))
    prateleiras(p, casca, [((1, .5, 1.05), (0, .3, .98), .16), ((1, .25, .92), (0, .25, .88), .13), ((1, -.65, .95), (0, -.6, .85), .15), ((-1, .45, 1.05), (0, .3, 1), .17), ((-1, .1, .95), (0, .1, .9), .14), ((-1, -.3, .95), (0, -.3, .9), .16), ((-1, -.65, .85), (0, -.6, .8), .14), ((-1, .7, .85), (0, .7, .85), .1), ((1, .75, .82), (0, .7, .82), .1)])
    veias(luz, casca, [[((s * 1.2, .55 - .02 * k, .9 - k * .085), (s * .28, .5, .88 - k * .085)) for k in range(9)] for s in (-1, 1)] + [[((s * 1.2, -.6 + .05 * math.sin(k), .92 - k * .085), (s * .25, -.58, .9 - k * .085)) for k in range(7)] for s in (-1, 1)], .013)
    esporos(luz, sorte, (0, .1, 1.35), (.45, .75, .3), 44)
    return 1.95, [((.5, -.15, .85), 1.2), ((0, 1.7, .8), .5)]


# ---- Fotos ----

def juntar(pasta):
    linhas = []
    for vista in ("frente", "costas", "noite"):
        fotos = []
        for nome in NOMES:
            i = bpy.data.images.load(os.path.join(pasta, f"fungo-{nome}-{vista}.png"))
            fotos.append(np.array(i.pixels[:], dtype=np.float32).reshape(i.size[1], i.size[0], 4))
        e.salvar(np.hstack(fotos), os.path.join(pasta, f"fungo-{vista}.png"))


def principal():
    pasta, nome, *resto = sys.argv[sys.argv.index("--") + 1:]
    pasta = os.path.abspath(pasta)
    if nome == "juntar":
        juntar(pasta)
        return
    g.PEITO = "semente"
    if "rascunho" in resto:
        g.pintar_textura = g.assar_escultura = lambda *_: None
    prefixo = os.path.join(pasta, "fungo-" + nome)
    cena, armadura, gelmo, _, camera, texto, foto = e.estudio(prefixo)
    armadura.scale = (g.ESCALA,) * 3
    z.chao(cena)
    camera.data.type, camera.data.lens = "PERSP", 60
    cena.render.resolution_x, cena.render.resolution_y = 860, 940
    p, corpo, ferro, luz = e.Peca("pecas"), e.Peca("corpo"), e.Peca("ferro"), e.Peca("luz")
    alto, lampadas = {"tomado": tomado, "chapelao": chapelao, "fera": fera}[nome](p, corpo, ferro, luz, random.Random(4))
    total = 0
    for peca, m in ((corpo, a.material("carne", Roughness=.85)), (p, a.material("chapeu", Roughness=.5)), (ferro, a.material("ferro", Roughness=.5, Metallic=.35)), (luz, a.brilho("aceso", "b070ff", .8))):
        if peca.pontos:
            e.objeto(peca, m)
            total += peca.triangulos()
    print("TRIANGULOS", nome, total)
    for onde, forca in lampadas:
        a.lampada(onde, "a86fe0", forca, .1)
    q = g.Pose(armadura)
    g.parado(q, .1)
    q.gravar(1)
    bpy.context.view_layer.update()
    # O Gelmo ao lado, para a escala.
    onde = (1.35, -.95, 0) if nome == "fera" else (1.72, -.1, 0)
    z.congelar(gelmo, Matrix.Translation(onde) @ Matrix.Rotation(math.radians(8), 4, "Z"))
    for o in gelmo:
        o.hide_render = True
    texto.data.body, texto.data.size = NOMES[nome], .034

    def vista(qual, de, para):
        e.olhar(camera, de, para)
        texto.matrix_world = camera.matrix_world @ Matrix.Translation((0, -.268, -1))
        e.salvar(foto(), f"{prefixo}-{qual}.png")
    meio = .5 if nome != "fera" else .55
    alvo = (meio, 0, .98)
    frente = (-1.9, 6.6, 2.5) if nome != "fera" else (4.6, 6.0, 2.7)
    vista("frente", Vector(frente) + Vector((meio, 0, 0)), alvo)
    vista("costas", Vector((-3.4, -6.4, 2.9)) + Vector((meio, 0, 0)), alvo)
    for l in bpy.data.lights:
        if l.type == "SUN":
            l.energy *= .3
            l.color = g.linear("9fb4ff")
        elif l.type == "POINT":
            l.energy *= 5
    fundo = next(n for n in cena.world.node_tree.nodes if n.type == "BACKGROUND")
    fundo.inputs[0].default_value, fundo.inputs[1].default_value = (*g.linear("2b3350"), 1), .55
    for m in bpy.data.materials:
        if m.name.startswith("aceso"):
            next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Emission Strength"].default_value = 1.6
    texto.data.materials[0].node_tree.nodes  # o rótulo continua legível no escuro
    pele = next(n for n in texto.data.materials[0].node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    pele.inputs["Emission Color"].default_value = (*g.linear("efe6d6"), 1)
    vista("noite", Vector(frente) + Vector((meio, 0, 0)), alvo)


if __name__ == "__main__":
    principal()
