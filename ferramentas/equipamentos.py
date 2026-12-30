"""Ferramentas, armas e proteções dos Gelmos. Por enquanto só fotografa, para validar o desenho antes de entrar no jogo.

blender --background --factory-startup --python ferramentas/equipamentos.py -- pasta basicas|ferramentas|armas|protecoes

Cada peça tem a origem no meio da empunhadura, o cabo em +Z e o lado que bate em +Y. Capacete e couraça usam o lugar no corpo.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import gelmo as g

FERRO, FIO, COBRE, MADEIRA, MADEIRA_CLARA, COURO, FIBRA, VINHO = "7d858e", "c2cbd4", "c9764a", "76563e", "a07a52", "5a3a26", "b39a62", "8c3b3b"


class Peca(g.Parte):
    def __init__(self, nome):
        super().__init__(nome)
        self.vincos = set()
        # No jogo, a pedra do medalhão é outra malha, porque brilha.
        self.sem_pedra = False

    def por(self, bm, cor, suave=True, contraste=0.2, vinco=50):
        """Como Parte.juntar, sem o escuro perto do chão, que só vale para o corpo.
        A luz passa macia de uma face para outra; só dobra mais fechada que vinco (graus) fica marcada.
        cor: um tom, ou uma função que dá o tom de cada face."""
        bm.normal_update()
        bm.verts.index_update()
        base = len(self.pontos)
        self.pontos += [v.co.copy() for v in bm.verts]
        for a in bm.edges:
            if len(a.link_faces) == 2 and a.calc_face_angle(0) > math.radians(vinco):
                self.vincos.add(frozenset(base + v.index for v in a.verts))
        for f in bm.faces:
            self.faces.append([base + v.index for v in f.verts])
            self.suaves.append(suave)
            tinta = cor(f) if callable(cor) else cor
            for v in f.verts:
                n = v.normal if suave else f.normal
                self.cores.append(g.tom(tinta, (n.z * 0.7 + n.y * 0.3) * contraste))
        bm.free()


# ---- Formas macias ----

def curva(pontos, medidas, fechada=False):
    """Passa uma curva pelos pontos. Só cria pontos novos onde há dobra ou mudança de grossura."""
    pontos, n = [Vector(p) for p in pontos], len(pontos)
    if n < 3:
        return pontos, list(medidas)
    trechos = n if fechada else n - 1
    comp = [max(1e-6, (pontos[(i + 1) % n] - pontos[i]).length) for i in range(trechos)]
    rumo = [(pontos[(i + 1) % n] - pontos[i]) / comp[i] for i in range(trechos)]
    queda = [(medidas[(i + 1) % n] - medidas[i]) / comp[i] for i in range(trechos)]
    tang, inclina, dobra = [], [], []
    for i in range(n):
        a, b = (i - 1) % trechos if fechada else max(0, i - 1), i if fechada else min(i, trechos - 1)
        tang.append((rumo[a] * comp[b] + rumo[b] * comp[a]) / (comp[a] + comp[b]))
        # A grossura nunca passa da medida pedida.
        inclina.append(np.where(queda[a] * queda[b] > 0, np.sign(queda[a]) * np.minimum(abs(queda[a]), abs(queda[b])), 0))
        dobra.append(rumo[a].angle(rumo[b], 0))
    ps, ms = [], []
    for i in range(trechos):
        j, h = (i + 1) % n, comp[i]
        muda = np.max(abs(medidas[j] - medidas[i]) / np.maximum(1e-6, np.maximum(medidas[i], medidas[j])))
        k = min(4, max(1, math.ceil(math.degrees(max(dobra[i], dobra[j])) / 14), 3 if muda > .3 else 1))
        for q in range(k):
            u = q / k
            a, b, c, d = 2 * u ** 3 - 3 * u * u + 1, u ** 3 - 2 * u * u + u, 3 * u * u - 2 * u ** 3, u ** 3 - u * u
            ps.append(pontos[i] * a + tang[i] * (b * h) + pontos[j] * c + tang[j] * (d * h))
            ms.append(medidas[i] * a + inclina[i] * b * h + medidas[j] * c + inclina[j] * d * h)
    if not fechada:
        ps.append(pontos[-1])
        ms.append(medidas[-1])
    return ps, ms


def boleado(ps, ms):
    """Arredonda as duas pontas, para nada terminar em quina."""
    for _ in range(2):
        r, passo = float(np.min(ms[0])), (ps[1] - ps[0]).length
        c = min(r * .45, passo * .4)
        if r > .009 and c > .002:
            rumo = (ps[1] - ps[0]).normalized()
            ps[0:1] = [ps[0], ps[0] + rumo * c * .3, ps[0] + rumo * c]
            ms[0:1] = [ms[0] - c, ms[0] - c * .3, ms[0]]
        ps.reverse()
        ms.reverse()
    return ps, ms


def costurar(aneis, fechada):
    bm = bmesh.new()
    aneis = [[bm.verts.new(v) for v in anel_] for anel_ in aneis]
    n = len(aneis[0])
    for r, s in zip(aneis, aneis[1:] + (aneis[:1] if fechada else [])):
        for k in range(n):
            bm.faces.new((r[k], r[(k + 1) % n], s[(k + 1) % n], s[k]))
    if not fechada:
        bm.faces.new(aneis[0][::-1])
        bm.faces.new(aneis[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def rumo_em(ps, i, fechada):
    n = len(ps)
    return ((ps[(i + 1) % n] - ps[i - 1]) if fechada else (ps[min(i + 1, n - 1)] - ps[max(i - 1, 0)])).normalized()


def tubo(pontos, raios, lados=8, fechada=False):
    """Tubo redondo por uma curva. Fechada: vira um aro."""
    lados = max(5, lados) if max(raios) < .013 else max(10, lados)
    ps, ms = curva(pontos, [np.array([r], float) for r in raios], fechada)
    if not fechada:
        ps, ms = boleado(ps, ms)
    aneis, u = [], None
    for i, (p, r) in enumerate(zip(ps, ms)):
        eixo = rumo_em(ps, i, fechada)
        # Leva o lado do anel anterior, para o tubo não torcer.
        u = eixo.cross(Vector((0, 1, 0)) if abs(eixo.y) < .9 else Vector((1, 0, 0))) if u is None else u - eixo * u.dot(eixo)
        u.normalize()
        w = eixo.cross(u)
        aneis.append([p + (u * math.cos(a) + w * math.sin(a)) * float(r[0]) for a in (k * math.tau / lados for k in range(lados))])
    return costurar(aneis, fechada)


def barra(pontos, secoes, lado=(1, 0, 0), fechada=False):
    """Barra de cantos redondos por uma curva. Cada seção: (metade da largura no eixo lado, metade da grossura)."""
    ps, ms = curva(pontos, [np.array(s, float) for s in secoes], fechada)
    if not fechada:
        ps, ms = boleado(ps, ms)
    a, aneis, lados = Vector(lado).normalized(), [], 12
    for i, (p, (la, gr)) in enumerate(zip(ps, ms)):
        rumo = rumo_em(ps, i, fechada)
        u = (a - rumo * a.dot(rumo)).normalized()
        w = rumo.cross(u)
        volta = []
        for k in range(lados):
            c, s = math.cos((k + .5) * math.tau / lados), math.sin((k + .5) * math.tau / lados)
            volta.append(p + u * (la * math.copysign(abs(c) ** .62, c)) + w * (gr * math.copysign(abs(s) ** .62, s)))
        aneis.append(volta)
    return costurar(aneis, fechada)


def contorno_macio(pontos, voltas):
    """Corta os cantos do contorno até virar curva. Pontas e cantos fechados ficam."""
    for _ in range(voltas):
        novos = []
        for i, p in enumerate(pontos):
            a, b = pontos[i - 1] - p, pontos[(i + 1) % len(pontos)] - p
            virada = math.degrees((-a).angle(b, 0))
            if virada > 72 or virada < 4:
                novos.append(p)
            else:
                novos += [p + a * .25, p + b * .25]
        pontos = novos
    return pontos


def lamina(contorno, grossura, chanfro):
    """Chapa no plano YZ, mais grossa no meio e com fio em toda a volta. A grossura pode variar com o ponto: grossura(y, z)."""
    grossa = grossura if callable(grossura) else lambda y, z: grossura
    pontos = [Vector(p) for p in contorno]
    if sum(a.x * b.y - b.x * a.y for a, b in zip(pontos, pontos[1:] + pontos[:1])) < 0:
        pontos.reverse()
    tamanho = max((a - b).length for a in pontos for b in pontos)
    pontos = contorno_macio(pontos, 1 if tamanho < .17 or len(pontos) > 9 else 2)
    dentro, n = [], len(pontos)
    for i, p in enumerate(pontos):
        a, b = (p - pontos[i - 1]).normalized(), (pontos[(i + 1) % n] - p).normalized()
        na, nb = Vector((-a.y, a.x)), Vector((-b.y, b.x))
        dentro.append((na + nb) * chanfro / max(0.55, 1 + na.dot(nb)))
    bm = bmesh.new()
    fio = [bm.verts.new((0, p.x, p.y)) for p in pontos]
    for s in (1, -1):
        aneis = [fio]
        for quanto, alto in ((.42, .68), (1, 1)) if tamanho > .17 else ((1, 1),):
            q = [p + d * quanto for p, d in zip(pontos, dentro)]
            aneis.append([bm.verts.new((s * alto * grossa(v.x, v.y) / 2, v.x, v.y)) for v in q])
        bm.faces.new(aneis[-1])
        for r, t in zip(aneis, aneis[1:]):
            for k in range(n):
                bm.faces.new((r[k], r[(k + 1) % n], t[(k + 1) % n], t[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def bloco(centro, tamanho, chanfro):
    bm = g.caixa(centro, tamanho)
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=min(chanfro * 1.7, min(tamanho) * .46), segments=3 if min(tamanho) > .05 else 2, profile=.5, affect="EDGES")
    return bm


def anel(p, z, raio, altura, cor=COBRE, y=0.0):
    p.por(tubo([(0, y, z - altura / 2), (0, y, z + altura / 2)], [raio, raio], 12), cor)


def enrolado(p, de, ate, raio, cor=FIBRA):
    """Fibra enrolada na empunhadura: um tubo só, em ondas."""
    voltas = max(3, round((ate - de) / 0.03))
    aneis = []
    for k in range(voltas * 2 + 1):
        r = raio * (1.24 if k % 2 else 1.06)
        aneis.append([Vector((math.cos(a) * r, math.sin(a) * r, de + (ate - de) * k / (voltas * 2))) for a in (q * math.tau / 10 for q in range(10))])
    p.por(costurar(aneis, False), cor, vinco=80)


def rebite(p, lugar, raio=0.013, cor=FIO):
    p.por(g.bola(lugar, raio, 1), cor)


# ---- Ferramentas básicas: pedra lascada, galho e fibra, sem metal ----

PEDRA, PEDRA_CLARA, GALHO = "8d8e92", "b4b3ae", "80603f"


def lascar(bm, semente, quanto=.006):
    """Entorta de leve a peça, para cada pedra sair diferente, sem criar quina."""
    sorte = random.Random(semente)
    fase = [sorte.uniform(0, math.tau) for _ in range(3)]
    for v in bm.verts:
        v.co += Vector([math.sin(v.co.y * 23 + v.co.z * 17 + f) * quanto for f in fase])
    return bm


def galho(p, de, ate, raio=.029):
    """Cabo de galho, meio torto, com um nó."""
    n = 5
    pontos = [(.006 * math.sin(k * 2.1), .009 * math.sin(k * 1.7 + 1), de + (ate - de) * k / n) for k in range(n + 1)]
    p.por(tubo(pontos, [raio * 1.12, raio, raio * 1.03, raio * .95, raio * 1.02, raio * 1.06], 7), GALHO)
    p.por(g.bola((raio * .75, .008, de + (ate - de) * .3), .013, 1), "6b4e33")


def amarra(p, z, alto, raio=.042):
    """Fibra cruzada que prende a pedra ao cabo."""
    for s in (1, -1):
        for f in (1, -1):
            p.por(tubo([(s * raio, -f * raio, z - alto), (s * (raio + .016), 0, z), (s * raio, f * raio, z + alto)], [.011] * 3, 5), FIBRA)
    for k in (-1, 1):
        enrolar = [(0, 0, z + k * alto + d) for d in (-.02, 0, .02)]
        p.por(tubo(enrolar, [raio * .95, raio * 1.08, raio * .95], 8), FIBRA)


def picareta_de_pedra(p):
    galho(p, -.24, .5)
    p.por(lascar(barra([(0, -.27, .345), (0, -.19, .4), (0, -.06, .428), (0, .08, .43), (0, .2, .4), (0, .255, .372)], [(.01, .012), (.03, .034), (.045, .047), (.045, .048), (.034, .036), (.022, .024)]), 3), PEDRA)
    p.por(lascar(barra([(0, .225, .388), (0, .325, .312)], [(.024, .026), (.004, .005)]), 4, .002), PEDRA_CLARA)
    amarra(p, .425, .062, .05)


def machado_de_pedra(p):
    galho(p, -.25, .48)
    p.por(lascar(lamina([(-.075, .35), (.04, .335), (.13, .3), (.185, .27), (.2, .37), (.18, .47), (.12, .445), (.04, .42), (-.075, .41)], lambda y, z: max(.022, .098 - max(0, y) * .42), .02), 8, .005), PEDRA)
    p.por(lamina([(.16, .28), (.19, .262), (.212, .37), (.186, .478), (.158, .462), (.178, .37)], .038, .013), PEDRA_CLARA)
    amarra(p, .378, .056, .047)


def martelo_de_pedra(p):
    galho(p, -.22, .46)
    p.por(g.pedra((0, .005, .37), (.08, .15, .084), 12, 3, 7, (.8, .95)), PEDRA)
    amarra(p, .37, .085, .04)
    for y in (-.035, .035):
        p.por(tubo([(math.sin(a) * .078, y, .37 + math.cos(a) * .082) for a in (k * math.tau / 12 for k in range(12))], [.011] * 12, 6, True), FIBRA)


def enxada_de_pedra(p):
    galho(p, -.34, .52, .027)
    p.por(lascar(barra([(0, -.05, .47), (0, .05, .475), (0, .125, .42), (0, .165, .33)], [(.04, .024), (.055, .024), (.088, .021), (.095, .017)]), 5, .005), PEDRA)
    p.por(barra([(0, .164, .332), (0, .18, .275)], [(.095, .017), (.08, .004)]), PEDRA_CLARA)
    amarra(p, .465, .05, .042)


def vara_simples(p):
    """Galho comprido, linha amarrada na ponta, boia de casca e anzol de osso."""
    galho(p, -.26, .2, .027)
    p.por(tubo([(0, 0, .18), (.01, .02, .42), (-.006, .07, .72), (0, .19, 1.0)], [.025, .019, .014, .008], 6), GALHO)
    p.por(tubo([(0, .165, .945), (0, .178, .968), (0, .19, .995)], [.013, .017, .013], 6), FIBRA)
    linha = [(0, .185, .99), (0, .215, .78), (0, .22, .32)]
    p.por(tubo(linha, [.0035] * 3, 4), FIBRA)
    p.por(tubo([(0, .22, .47), (0, .22, .5), (0, .22, .55)], [.022, .034, .02], 6), MADEIRA_CLARA)
    p.por(tubo([(0, .22, .32), (0, .22, .275), (0, .237, .257), (0, .255, .275), (0, .252, .295)], [.007, .008, .008, .006, .002], 5), "e8e2d2")


# ---- Ferramentas ----

def picareta(p):
    p.por(tubo([(0, 0, -.24), (0, 0, -.2), (0, .005, .1), (0, 0, .5)], [.036, .028, .027, .033], 8), MADEIRA)
    enrolado(p, -.12, .1, .03)
    p.por(bloco((0, 0, .425), (.1, .12, .105), .02), FERRO)
    p.por(barra([(0, .04, .43), (0, .15, .425), (0, .25, .39)], [(.038, .042), (.032, .036), (.023, .026)]), FERRO)
    p.por(barra([(0, .25, .39), (0, .345, .315)], [(.023, .026), (.003, .004)]), FIO)
    p.por(barra([(0, -.04, .43), (0, -.14, .425), (0, -.22, .4)], [(.038, .042), (.04, .032), (.05, .021)]), FERRO)
    p.por(barra([(0, -.22, .4), (0, -.295, .355)], [(.05, .021), (.06, .003)]), FIO)
    anel(p, .355, .042, .03)
    for x in (.052, -.052):
        rebite(p, (x, 0, .425), .016, COBRE)


def machado(p):
    p.por(tubo([(0, -.03, -.26), (0, -.012, -.2), (0, .008, -.08), (0, 0, .1), (0, -.014, .28), (0, 0, .5)], [.038, .029, .027, .027, .028, .034], 8), MADEIRA)
    enrolado(p, -.085, .1, .035)

    def cunha(y, z):
        return max(.012, .085 - max(0, y) * .3)
    p.por(lamina([(-.07, .33), (.05, .335), (.12, .29), (.19, .205), (.24, .28), (.258, .375), (.24, .47), (.19, .545), (.12, .455), (.05, .42), (-.07, .425)], cunha, .016), FERRO)
    p.por(lamina([(.168, .232), (.19, .2), (.246, .28), (.268, .375), (.246, .47), (.19, .55), (.168, .518), (.206, .45), (.218, .375), (.206, .3)], lambda y, z: cunha(y, z) + .009, .012), FIO)
    anel(p, .3, .043, .028)
    anel(p, .452, .045, .026)
    for x in (.044, -.044):
        rebite(p, (x, 0, .378), .017, COBRE)


def martelo(p):
    p.por(tubo([(0, 0, -.22), (0, 0, -.18), (0, 0, .1), (0, 0, .46)], [.037, .029, .028, .034], 8), MADEIRA)
    enrolado(p, -.11, .1, .031)
    p.por(bloco((0, 0, .375), (.125, .2, .125), .018), FERRO)
    for s in (1, -1):
        p.por(bloco((0, s * .1, .375), (.142, .034, .142), .012), COBRE)
        p.por(bloco((0, s * .13, .375), (.12, .034, .12), .016), FIO)
    anel(p, .295, .043, .026)


def enxada(p):
    p.por(tubo([(0, 0, -.36), (0, 0, -.32), (0, .004, .1), (0, 0, .54)], [.034, .027, .026, .031], 8), MADEIRA)
    enrolado(p, -.11, .1, .029)
    p.por(tubo([(0, 0, .44), (0, 0, .53)], [.042, .042], 8), FERRO)
    p.por(barra([(0, .02, .49), (0, .075, .5), (0, .12, .465)], [(.024, .02), (.028, .018), (.05, .014)]), FERRO)
    p.por(barra([(0, .12, .465), (0, .16, .4), (0, .182, .31)], [(.05, .014), (.1, .013), (.11, .011)]), FERRO)
    p.por(barra([(0, .182, .31), (0, .188, .265)], [(.11, .011), (.116, .002)]), FIO)
    anel(p, .43, .046, .024)
    anel(p, .54, .038, .022)


def vara_de_pesca(p):
    p.por(tubo([(0, 0, -.26), (0, 0, -.22), (0, 0, .16)], [.036, .029, .027], 8), MADEIRA)
    enrolado(p, -.12, .1, .03)
    ponta = [(0, 0, .15), (0, .015, .42), (0, .07, .74), (0, .2, 1.03)]
    p.por(tubo(ponta, [.021, .017, .012, .007], 7), MADEIRA_CLARA)
    anel(p, .16, .033, .03)
    for (x, y, z), r in zip(ponta[1:], (.026, .021, .015)):
        anel(p, z, r, .016, COBRE, y)
    # Carretel, com manivela.
    p.por(tubo([(-.03, .06, .2), (.03, .06, .2)], [.036, .036], 10), FIBRA)
    for x in (-.034, .034):
        p.por(tubo([(x - .007, .06, .2), (x + .007, .06, .2)], [.055, .055], 10), COBRE)
    p.por(tubo([(.04, .06, .2), (.06, .06, .2)], [.012, .012], 6), FERRO)
    p.por(barra([(.06, .06, .2), (.06, .1, .225)], [(.007, .01), (.007, .01)]), FERRO)
    p.por(g.bola((.072, .1, .225), .017, 1), MADEIRA)
    # Linha, boia e anzol.
    p.por(tubo([(0, .2, 1.03), (0, .235, .8), (0, .24, .3)], [.0035] * 3, 4), "e8e2d2")
    p.por(g.bola((0, .24, .5), (.036, .036, .04), 3, 0, .5), VINHO)
    p.por(g.aparar(g.bola((0, .24, .5), (.036, .036, .04), 3), (0, 0, .5), (0, 0, -1)), "e8e2d2")
    p.por(tubo([(0, .24, .3), (0, .24, .265), (0, .255, .248), (0, .272, .262), (0, .27, .28)], [.006, .006, .006, .006, .002], 5), FIO)


# ---- Armas ----

def espada(p):
    p.por(tubo([(0, 0, -.1), (0, 0, .1)], [.026, .028], 8), COURO)
    enrolado(p, -.09, .085, .028, COURO)
    p.por(tubo([(0, 0, -.155), (0, 0, -.14), (0, 0, -.11), (0, 0, -.095)], [.026, .046, .046, .026], 8), COBRE)
    p.por(barra([(0, -.165, .15), (0, -.1, .118), (0, 0, .108), (0, .1, .118), (0, .165, .15)], [(.022, .02), (.026, .02), (.036, .026), (.026, .02), (.022, .02)]), COBRE)
    p.por(lamina([(-.066, .12), (-.06, .3), (-.074, .52), (0, .7), (.074, .52), (.06, .3), (.066, .12)], .05, .045), FIO)
    p.por(lamina([(-.02, .12), (-.02, .4), (0, .47), (.02, .4), (.02, .12)], .064, .008), FERRO)
    for x in (.036, -.036):
        rebite(p, (x, 0, .108), .016, FIO)


def lanca(p):
    p.por(tubo([(0, 0, -.62), (0, 0, .1), (0, 0, .66)], [.024, .026, .023], 8), MADEIRA)
    enrolado(p, -.13, .13, .029)
    p.por(tubo([(0, 0, -.7), (0, 0, -.6)], [.006, .032], 8), FERRO)
    p.por(tubo([(0, 0, .6), (0, 0, .72)], [.036, .026], 8), COBRE)
    p.por(lamina([(-.024, .7), (-.1, .8), (-.066, .94), (0, 1.09), (.066, .94), (.1, .8), (.024, .7)], .06, .052), FIO)
    # Franja de fibra tingida, na cor da guarda.
    anel(p, .595, .036, .022, FIBRA)
    for k in range(9):
        a = k * math.tau / 9
        d = Vector((math.sin(a), math.cos(a), 0))
        p.por(tubo([d * .024 + Vector((0, 0, .59)), d * .062 + Vector((0, 0, .53)), d * .06 + Vector((0, 0, .43 + .015 * (k % 3)))], [.014, .02, .005], 5), VINHO)


def arco(p):
    curva = [(.0, 0), (.004, .1), (-.02, .25), (-.085, .4), (-.125, .49), (-.105, .56)]
    grossuras = [(.03, .024), (.029, .023), (.027, .018), (.022, .014), (.016, .012), (.012, .008)]
    for s in (1, -1):
        p.por(barra([(0, y, s * z) for y, z in curva], grossuras), MADEIRA_CLARA)
        p.por(barra([(0, curva[1][0], s * .1), (0, curva[1][0] - .003, s * .13)], [(.034, .028), (.033, .027)]), COBRE)
        p.por(barra([(0, -.121, s * .478), (0, -.121, s * .505)], [(.021, .017), (.019, .016)]), COBRE)
    enrolado(p, -.09, .09, .031, COURO)
    p.por(tubo([(0, -.125, -.495), (0, -.125, .495)], [.0045, .0045], 4), "e8e2d2")


PRETO, LIGA = "25272b", "e0a640"
# Cada flecha tem ponta, haste e pena próprias, para se distinguir de longe.
FLECHAS = {"pedra": ("8b6a47", "cbb98f"), "cobre": (MADEIRA_CLARA, VINHO), "ferro": ("6b4c33", "4a5058"), "liga": ("5a3a26", "4f8a3c")}


def uma_flecha(p, onde, tipo="pedra"):
    """Flecha em pé, com a ponta para cima e a origem na pena. Tipos: pedra, cobre, ferro (ponta preta) e liga dos dois metais."""
    haste, cor_da_pena = FLECHAS[tipo]

    def por(bm, cor, **k):
        bm.transform(onde)
        p.por(bm, cor, **k)
    por(tubo([(0, 0, 0), (0, 0, .56)], [.0115, .0115], 6), haste)
    if tipo == "pedra":
        # Lasca presa num corte da haste, com fibra em volta.
        por(lascar(lamina([(-.014, .535), (-.044, .565), (-.03, .62), (0, .675), (.034, .612), (.042, .568), (.014, .535)], .032, .013), 5, .004), PEDRA, contraste=.4, vinco=25)
        for z in (.512, .53, .548):
            por(tubo([(math.cos(a) * .017, math.sin(a) * .017, z) for a in (k * math.tau / 10 for k in range(10))], [.008] * 10, 6, True), FIBRA)
    elif tipo == "cobre":
        # Folha larga, com nervura.
        por(tubo([(0, 0, .505), (0, 0, .575)], [.019, .015], 10), "a55c38")
        por(lamina([(-.012, .56), (-.043, .59), (-.03, .64), (0, .69), (.03, .64), (.043, .59), (.012, .56)], .022, .013), COBRE, contraste=.35)
        por(tubo([(0, 0, .56), (0, 0, .665)], [.012, .004], 8), "e39a6c")
    elif tipo == "ferro":
        # Ponta preta, comprida e estreita, de furar armadura.
        por(tubo([(0, 0, .5), (0, 0, .58)], [.02, .017], 10), PRETO, contraste=.5)
        por(barra([(0, 0, .57), (0, 0, .605), (0, 0, .66), (0, 0, .73)], [(.014, .014), (.031, .024), (.02, .017), (.002, .002)]), PRETO, contraste=.6)
        por(anel_solto(.507, .024), "8f969e")
    else:
        # Farpada: miolo de ferro preto e asas douradas da liga.
        por(tubo([(0, 0, .5), (0, 0, .58)], [.02, .016], 10), PRETO, contraste=.5)
        for z in (.515, .55):
            por(anel_solto(z, .023), LIGA)
        por(lamina([(-.013, .59), (-.06, .54), (-.05, .61), (0, .71), (.05, .61), (.06, .54), (.013, .59)], .02, .012), LIGA, contraste=.4)
        por(barra([(0, 0, .56), (0, 0, .63), (0, 0, .69)], [(.013, .016), (.011, .014), (.003, .004)]), PRETO, contraste=.5)
    for k in range(3):
        pena = lamina([(.008, .02), (.045, .0), (.045, .09), (.008, .14)], .007, .002)
        pena.transform(Matrix.Rotation(k * math.tau / 3, 4, "Z"))
        por(pena, cor_da_pena)


def anel_solto(z, raio):
    return tubo([(math.cos(a) * raio * .8, math.sin(a) * raio * .8, z) for a in (k * math.tau / 12 for k in range(12))], [.007] * 12, 6, True)


def flecha(p):
    uma_flecha(p, Matrix.Translation((0, 0, -.3)))


def aljava(p):
    """Aljava nas costas, do lado sem o cano. Aqui o lugar é o do corpo."""
    onde = Matrix.Translation((-.12, -.45, .52)) @ Matrix.Rotation(math.radians(-14), 4, "Y")
    pecas = [(tubo([(0, 0, 0), (0, 0, .03), (0, 0, .36)], [.05, .066, .078], 16), COURO), (tubo([(0, 0, .345), (0, 0, .38)], [.086, .088], 16), COBRE),
             (tubo([(0, 0, .07), (0, 0, .1)], [.076, .078], 16), COBRE), (bloco((0, -.078, .22), (.05, .02, .12), .006), FIBRA)]
    for bm, cor in pecas:
        bm.transform(onde)
        p.por(bm, cor)
    for x, y, z, giro in ((-.03, .02, .0, 0), (.032, .02, .03, 1), (0, -.034, .015, 2), (.004, .042, .045, 3)):
        # De cabeça para baixo: a pena fica para fora.
        uma_flecha(p, onde @ Matrix.Translation((x, y, .56 + z)) @ Matrix.Rotation(math.pi, 4, "X") @ Matrix.Rotation(giro, 4, "Z") @ Matrix.Scale(.8, 4))


def flecha(p):
    uma_flecha(p, Matrix.Translation((0, 0, -.3)))


def besta(p):
    """Besta pesada: uma tora entalhada, sem punho nem coronha de fuzil, e um arco grosso de ferro batido.
    A origem é o meio da pega. A mão de trás segura em (0, -.08, 0) e a da frente, por baixo, em (0, .2, 0)."""
    madeira, batido = "8f5f38", "565c64"
    # Corpo de madeira, curto e roliço, mais grosso na frente.
    p.por(barra([(0, -.27, -.012), (0, -.2, -.004), (0, -.08, 0), (0, .06, 0), (0, .24, 0), (0, .4, .002)],
                [(.05, .066), (.047, .058), (.041, .047), (.05, .055), (.054, .056), (.056, .054)]), madeira, contraste=.35)
    # Veios entalhados dos dois lados.
    for s in (1, -1):
        for y0, y1, h in ((.1, .29, .016), (.12, .25, -.014), (-.25, -.15, .012)):
            x = .053 if y0 > 0 else .0475
            p.por(barra([(s * x, y0, h), (s * (x + .001), (y0 + y1) / 2, h + .004), (s * (x + .001), y1, h)], [(.002, .0045), (.003, .0065), (.002, .0045)], (1, 0, 0)), "5f3b22")
    # Topo de trás e cintas em cobre.
    p.por(barra([(0, -.29, -.013), (0, -.262, -.011)], [(.054, .071), (.055, .071)]), COBRE, contraste=.35)
    for y, x, h in ((.075, .054, .059), (.315, .0585, .0595)):
        p.por(barra([(0, y - .017, 0), (0, y + .017, 0)], [(x, h), (x, h)]), COBRE, contraste=.35)
        for s in (1, -1):
            p.por(g.bola((s * (x + .002), y, 0), .011, 2), FIO)
    # Pega forrada de couro.
    for k in range(6):
        y = -.145 + k * .028
        p.por(barra([(0, y - .013, 0), (0, y + .013, 0)], [(.046, .052), (.046, .052)]), COURO if k % 2 else "6b4630", contraste=.25)
    # Sulco do virote e a noz.
    p.por(bloco((0, .22, .0555), (.036, .36, .008), .003), "4b2f1c")
    p.por(tubo([(-.036, .035, .062), (.036, .035, .062)], [.03, .03], 16), batido, contraste=.4)
    # Alavanca comprida por baixo, no lugar do gatilho.
    p.por(barra([(0, .05, -.05), (0, .035, -.082), (0, -.04, -.092), (0, -.15, -.078)], [(.012, .012), (.012, .01), (.012, .008), (.015, .008)]), batido, contraste=.35)
    # Arco: grosso no meio, afina e vira nas pontas.
    linha = [(0, .425), (.09, .42), (.18, .385), (.27, .32), (.35, .24), (.4, .205), (.43, .212)]
    grossura = [(.058, .036), (.055, .034), (.048, .029), (.04, .024), (.031, .02), (.024, .017), (.018, .014)]
    for s in (1, -1):
        bm = barra([(s * x, y, .022) for x, y in linha], grossura, (0, 0, 1))
        p.por(bm, "666d75", contraste=.45, vinco=40)
        # Laço de corda na ponta e corda grossa até a noz.
        for d in (0, .017):
            c = Vector((s * (.392 - d), .207 + d * .4, .022))
            p.por(tubo([c + Vector((0, math.cos(a) * .026, math.sin(a) * .034)) for a in (k * math.tau / 14 for k in range(14))], [.0095] * 14, 6, True), "d8c9a0")
        p.por(tubo([(s * .385, .187, .03), (s * .2, .108, .052), (s * .02, .028, .078)], [.0105, .0105, .0105], 8), "d8c9a0", contraste=.25)
    # Cabeça que abraça o arco, amarrada em X.
    p.por(bloco((0, .425, .004), (.1, .095, .13), .022), batido, contraste=.45)
    for s in (1, -1):
        for d in (-.012, .012):
            p.por(tubo([(s * .062, .36 + d, -.045), (s * .066, .375 + d, .03), (s * .03, .41 + d, .083), (-s * .03, .45 + d, .083), (-s * .066, .475 + d, .03)], [.0095] * 5, 6), VINHO, contraste=.25)
    # Estribo, para armar com o pé.
    p.por(tubo([(-.03, .47, 0), (-.066, .505, 0), (-.07, .56, 0), (-.038, .598, 0), (.038, .598, 0), (.07, .56, 0), (.066, .505, 0), (.03, .47, 0)], [.0165] * 8, 12), "7b828a", contraste=.45)
    # Virote curto e grosso, de ponta preta.
    p.por(tubo([(0, .05, .073), (0, .43, .073)], [.0125, .0125], 10), MADEIRA_CLARA)
    p.por(barra([(0, .42, .073), (0, .455, .073), (0, .54, .073)], [(.013, .013), (.027, .02), (.002, .002)]), PRETO, contraste=.5)
    for k in range(3):
        pena = lamina([(.01, .0), (.036, -.01), (.036, .06), (.01, .09)], .008, .002)
        pena.transform(Matrix.Translation((0, .07, .073)) @ Matrix.Rotation(-math.pi / 2, 4, "X") @ Matrix.Rotation(k * math.tau / 3 + math.pi / 2, 4, "Z"))
        p.por(pena, VINHO)


def escudo(p):
    """Tampa de caldeira: tábuas, aro de ferro e uma escotilha no meio. Frente em +Y."""
    raio, partes = .275, []
    largura = raio * 2 / 5
    for k in range(5):
        a, b = -raio + k * largura + .003, -raio + (k + 1) * largura - .003
        passos = [a + (b - a) * i / 3 for i in range(4)]
        alto = [math.sqrt(max(0, (raio * .97) ** 2 - u * u)) for u in passos]
        contorno = [(u, z) for u, z in zip(passos, alto)] + [(u, -z) for u, z in list(zip(passos, alto))[::-1]]
        if k in (0, 4):
            contorno = [c for c in contorno if abs(c[1]) > .01]
        partes.append((lamina(contorno, .036, .006), MADEIRA if k % 2 else "856248"))
    partes.append((tubo([(-.02, 0, 0), (.008, 0, 0)], [raio * .97, raio * .97], 32), "3f2c1f"))
    def roda(r, x, secao, n):
        return barra([(x, math.sin(a) * r, math.cos(a) * r) for a in (k * math.tau / n for k in range(n))], [secao] * n, (1, 0, 0), True)
    borda = roda(raio, 0, (.036, .02), 32)
    partes.append((borda, FERRO))
    miolo = roda(.095, .018, (.03, .017), 24)
    partes.append((miolo, FERRO))
    partes.append((g.aparar(g.bola((.012, 0, 0), (.075, .092, .092), 3), (.014, 0, 0), (1, 0, 0)), COBRE))
    for s in (1, -1):
        partes.append((barra([(.022, 0, s * .1), (.022, 0, s * .262)], [(.03, .008), (.03, .008)], (0, 1, 0)), FERRO))
        partes.append((barra([(.022, s * .1, 0), (.022, s * .262, 0)], [(.03, .008), (.03, .008)], (0, 0, 1)), FERRO))
        partes.append((tubo([(-.02, s * .07, 0), (-.05, s * .05, 0), (-.05, 0, 0)], [.014, .014, .014], 6), COURO))
    for k in range(8):
        a = (k + .5) * math.tau / 8
        partes.append((g.bola((.034, math.sin(a) * raio, math.cos(a) * raio), .015, 1), FIO))
    for bm, cor in partes:
        # O disco nasce olhando para +X; vira para +Y.
        bm.transform(Matrix.Rotation(math.pi / 2, 4, "Z"))
        p.por(bm, cor)


def capacete(p):
    centro, raio, inclina = Vector((0, .0, 1.2)), Vector((.31, .305, .305)), .28
    p.por(g.aparar(g.bola(centro, raio, 3), centro, (0, -inclina, 1)), FERRO)

    def aba(a, fora=1.0):
        """Borda da calota, no plano inclinado que deixa o rosto livre."""
        s, c = math.sin(a), math.cos(a)
        k = 1 / math.sqrt((s / raio.x) ** 2 + (c / raio.y) ** 2 + (inclina * c / raio.z) ** 2)
        return centro + Vector((s * k * fora, c * k * fora, inclina * c * k * fora))
    n = 32
    p.por(barra([aba(k * math.tau / n, 1.02) for k in range(n)], [(.032, .02)] * n, (0, 0, 1), True), COBRE)
    for k in range(8):
        rebite(p, aba((k + .5) * math.tau / 8, 1.08), .016)
    # Crista de cobre, da testa à nuca, que cobre a crista de pedra.
    linha = []
    for k in range(9):
        a = math.radians(-62 + k * 124 / 8)
        linha.append(centro + Vector((0, math.sin(a) * raio.y * .985, math.cos(a) * raio.z * .985)))
    p.por(barra(linha, [(.026, .02 + .022 * math.sin(k * math.pi / 8)) for k in range(9)]), COBRE)


def topo_da_veste(a, frente=.88, lado=.655):
    """Altura da beira de cima: fecha o peito e as costas, e desce nos lados, sob os braços."""
    u = min(1, max(0, (abs(math.cos(a)) - .28) / .42))
    return lado + (frente - lado) * u * u * (3 - 2 * u)


def no_corpo(a, z, folga):
    """Ponto em volta do tronco. A folga básica cobre o musgo e as pedras do cristal, e some na frente, sob a barba."""
    y, w, f = g.na_barriga(z)
    folga += .034 - .022 * g.suave(z, .7, .82) * g.suave(math.cos(a), 0, .6)
    return Vector((math.sin(a) * (w + folga), y + math.cos(a) * (f + folga), z))


def na_altura(a, z, baixo, cima=.88):
    """Encolhe as fileiras nos lados, para todas terminarem certas na beira da veste."""
    return baixo + (z - baixo) * (topo_da_veste(a) - baixo) / (cima - baixo)


def alcas(p, cor, meia=.034, folga=.02):
    """Tiras que passam por cima dos ombros e ligam a frente às costas, rentes ao corpo."""
    for s in (1, -1):
        linha = []
        for k in range(11):
            y = .24 - .46 * k / 10
            z = .97
            while z > .7:
                c, w, f = g.na_barriga(z)
                if (.185 / (w + folga)) ** 2 + ((y - c) / (f + folga)) ** 2 < 1:
                    break
                z -= .004
            linha.append((s * .185, y, z + .004))
        p.por(barra(linha, [(meia, .011)] * 11), cor)


def medalhao(p, borda, fundo, folga, raio=.066):
    """Disco no lugar do cristal, com uma pedra âmbar. A veste fica fechada."""
    z = .6
    frente, acima = no_corpo(0, z, folga), no_corpo(0, z + .05, folga)
    onde = Matrix.Translation(frente) @ Matrix.Rotation(-math.pi / 2 - math.atan2(acima.y - frente.y, .05), 4, "X")
    volta = [(math.cos(k * math.tau / 24) * raio, math.sin(k * math.tau / 24) * raio, .012) for k in range(24)]
    pedra = [] if p.sem_pedra else [(g.bola((0, 0, .014), (raio * .5, raio * .5, .022), 3), "ffae3d")]
    disco = [(tubo([(0, 0, -.02), (0, 0, .014)], [raio, raio], 24), fundo), (tubo(volta, [.013] * 24, 8, True), borda)]
    for bm, cor in (disco if fundo else []) + pedra:
        bm.transform(onde)
        p.por(bm, cor)


def couraca(p):
    """Placa de ferro que fecha o peito e as costas, com quilha na frente, faixas na barriga e saiote de lâminas."""
    lados, folga, zs = 40, .016, [.375, .43, .48, .53, .58, .63, .68, .73, .78, .83, .88]
    angulos = [k * math.tau / lados for k in range(lados)]

    def ponto(a, z, mais=0.0):
        # Quilha macia no meio do peito.
        return no_corpo(a, z, folga + mais + .014 * g.monte(math.sin(a), .1) * (math.cos(a) > 0))
    bm = bmesh.new()
    malha = [[bm.verts.new(ponto(a, na_altura(a, z, .53) if z > .53 else z)) for a in angulos] for z in zs]
    for r, s in zip(malha, malha[1:]):
        for k in range(lados):
            q = (r[k], r[(k + 1) % lados], s[(k + 1) % lados], s[k])
            if len({tuple(round(c, 4) for c in v.co) for v in q}) >= 3:
                bm.faces.new(q)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.0005)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    p.por(bm, FERRO, True, .16)
    # Duas faixas sobrepostas, onde a barriga dobra.
    for z in (.455, .53):
        p.por(barra([ponto(a, z, .006) for a in angulos], [(.024, .009)] * lados, (0, 0, 1), True), "6c747d")
    p.por(tubo([ponto(a, .375) for a in angulos], [.018] * lados, 8, True), COBRE)
    p.por(tubo([ponto(a, topo_da_veste(a)) for a in angulos], [.015] * lados, 8, True), COBRE)
    # Saiote: lâminas que abrem para as pernas andarem.
    for k in range(12):
        a = (k + .5) * math.tau / 12
        meio, baixo = ponto(a, .375, -.006), ponto(a, .375, .03) - Vector((0, 0, .1))
        rumo = Vector((math.cos(a), -math.sin(a), 0))
        p.por(barra([meio, meio.lerp(baixo, .6), baixo], [(.098, .01), (.104, .01), (.092, .01)], rumo), FERRO if k % 2 else "6c747d")
        rebite(p, meio.lerp(baixo, .45) + Vector((math.sin(a), math.cos(a), .2)) * .012, .013)
    medalhao(p, COBRE, "6c747d", folga + .014)
    alcas(p, COURO)
    for a in (40, 66, 114, 146, 214, 246, 294, 320):
        rebite(p, ponto(math.radians(a), .64, .001), .015)


def ombreira(p, lado):
    """Duas lâminas de ferro sobre o ombro, sem cobre, que se confunde com a pele; vai presa ao osso do ombro."""
    for k, (z, r) in enumerate(((.765, .142), (.825, .145))):
        centro = Vector((lado * (.385 - .03 * k), -.004, z))
        casca = g.aparar(g.bola(centro, (r, r * 1.02, r * .8), 3), centro + Vector((0, 0, .012)), (lado * .5, 0, 1))
        if k:
            rebite(p, centro + Vector((lado * .045, 0, r * .79)), .02, FIO)
        p.por(casca, FERRO if k else "5c636b")


# ---- Fotos ----

# nome: (rótulo, câmera solta, montador). A mão que segura e a pose vêm de segurar().
LOTES = {
    "basicas": [("picareta_p", "PICARETA DE PEDRA", picareta_de_pedra), ("machado_p", "MACHADO DE PEDRA", machado_de_pedra), ("martelo_p", "MARTELO DE PEDRA", martelo_de_pedra), ("enxada_p", "ENXADA DE PEDRA", enxada_de_pedra), ("vara_p", "VARA SIMPLES", vara_simples)],
    "ferramentas": [("picareta", "PICARETA", picareta), ("machado", "MACHADO", machado), ("martelo", "MARTELO", martelo), ("enxada", "ENXADA", enxada), ("vara", "VARA DE PESCA", vara_de_pesca)],
    "armas": [("espada", "ESPADA", espada), ("lanca", "LANÇA", lanca), ("arco", "ARCO", arco), ("flecha", "FLECHAS E ALJAVA", aljava), ("besta", "BESTA", besta)],
    "protecoes": [("escudo", "ESCUDO", escudo), ("capacete", "CAPACETE", capacete), ("couraca", "COURAÇA E OMBREIRAS", couraca), ("completo", "CAVALEIRO COMPLETO", None)],
}


def objeto(peca, material):
    malha = bpy.data.meshes.new(peca.nome)
    malha.from_pydata(peca.pontos, [], peca.faces)
    malha.polygons.foreach_set("use_smooth", peca.suaves)
    marcas = malha.attributes.new("sharp_edge", "BOOLEAN", "EDGE")
    marcas.data.foreach_set("value", [frozenset(a.vertices) in peca.vincos for a in malha.edges])
    cores = malha.color_attributes.new("Cor", "FLOAT_COLOR", "CORNER")
    cores.data.foreach_set("color", np.hstack([np.clip(np.array(peca.cores), 0, 1), np.ones((len(peca.cores), 1))]).ravel())
    malha.materials.append(material)
    o = bpy.data.objects.new(peca.nome, malha)
    bpy.context.collection.objects.link(o)
    # Faces grandes mandam na luz das vizinhas: o chanfro parece redondo e a chapa continua lisa.
    peso = o.modifiers.new("luz", "WEIGHTED_NORMAL")
    peso.keep_sharp = True
    return o


def fazer(nome, montar, material, *extra):
    p = Peca(nome)
    montar(p, *extra)
    print(f"PECA {nome} {p.triangulos()} triângulos")
    return objeto(p, material)


def pose(armadura, nome):
    p = g.Pose(armadura)
    p.mover("quadril", z=-.02)
    p.girar("cabeca", z=-6)
    luta = nome in ("espada", "lanca", "besta", "completo", "escudo")
    # Mão direita com o cabo em pé, um pouco aberto para o lado.
    erguer, dobrar, punho = {"espada": (30, 62, -8), "completo": (30, 62, -8), "lanca": (22, 66, 2), "besta": (30, 62, -2), "vara": (24, 60, -22), "vara_p": (24, 60, -22)}.get(nome, (26, 62, -4))
    vazia = nome in ("escudo", "capacete", "couraca", "arco", "flecha")
    p.girar("braco_d", x=8 if vazia else erguer, y=-8 if vazia else -16)
    p.girar("antebraco_d", x=18 if vazia else dobrar)
    p.girar("mao_d", x=0 if vazia else punho)
    g.fechar_mao(p, 1, .35 if vazia else 1)
    if nome in ("arco", "flecha"):
        p.girar("braco_e", x=30, y=18)
        p.girar("antebraco_e", x=62)
        p.girar("mao_e", x=-4)
        g.fechar_mao(p, -1, 1)
    elif nome in ("escudo", "completo"):
        p.girar("braco_e", x=34, y=10)
        p.girar("antebraco_e", x=52, z=-78)
        g.fechar_mao(p, -1, 1)
    else:
        p.girar("braco_e", x=8, y=8)
        p.girar("antebraco_e", x=18)
        g.fechar_mao(p, -1, .35)
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado * (10 if luta else 0))
    g.em_pe(p, .16, .03)
    p.gravar(1)


def prender(o, armadura, osso, encaixe):
    """Prende uma peça a um osso. O encaixe é o lugar dela com o esqueleto em repouso."""
    bpy.context.view_layer.update()
    o.matrix_world = armadura.pose.bones[osso].matrix @ armadura.data.bones[osso].matrix_local.inverted() @ encaixe


def na_mao(lado):
    return Matrix.Translation((lado * (.33 + g.AFASTAR_BRACOS), .03, g.alongar(.452))) @ Matrix.Rotation(-math.pi / 2, 4, "X")


NO_BRACO = Matrix.Translation((-.575, .03, .515)) @ Matrix(((0, -1, 0, 0), (0, 0, 1, 0), (-1, 0, 0, 0), (0, 0, 0, 1)))


def segurar(nome, armadura, metal):
    pose(armadura, nome)
    corpo = Matrix.Identity(4)
    feitas = []

    def por(chave, montar, osso, encaixe, *extra):
        o = fazer(chave, montar, metal, *extra)
        prender(o, armadura, osso, encaixe)
        feitas.append(o)
    if nome in ("arco", "flecha"):
        por("arco", arco, "mao_e", na_mao(-1))
        por("aljava", aljava, "peito", corpo)
    elif nome in ("escudo", "capacete", "couraca", "completo"):
        if nome in ("escudo", "completo"):
            por("escudo", escudo, "antebraco_e", NO_BRACO)
        if nome in ("capacete", "completo"):
            por("capacete", capacete, "cabeca", corpo)
        if nome in ("couraca", "completo"):
            por("couraca", couraca, "barriga", corpo)
            for lado, s in ((1, "_d"), (-1, "_e")):
                por("ombreira" + s, ombreira, "ombro" + s, corpo, lado)
        if nome == "completo":
            por("espada", espada, "mao_d", na_mao(1))
    else:
        montar = next(m for lote in LOTES.values() for n, _, m in lote if n == nome)
        por(nome, montar, "mao_d", na_mao(1))
    return feitas


def olhar(camera, de, para):
    camera.location = de
    camera.rotation_euler = (Vector(para) - Vector(de)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.view_layer.update()


def enquadrar(camera, objetos, rumo, altura_util=.8):
    """Câmera sem perspectiva que ajusta as peças ao quadro, com espaço para o rótulo embaixo."""
    pontos = [o.matrix_world @ v.co for o in objetos for v in o.data.vertices]
    olhar(camera, Vector(rumo).normalized() * 6, (0, 0, 0))
    giro = camera.matrix_world.to_3x3()
    planos = np.array([giro.inverted() @ p for p in pontos])
    menor, maior = planos.min(axis=0), planos.max(axis=0)
    r = bpy.context.scene.render
    proporcao = r.resolution_x / r.resolution_y
    alto = max((maior[1] - menor[1]) / altura_util, (maior[0] - menor[0]) / (.84 * proporcao))
    camera.data.type, camera.data.ortho_scale = "ORTHO", alto * max(1, proporcao)
    meio = (menor + maior) / 2
    camera.location = giro @ Vector((meio[0], meio[1] - alto * .05, maior[2] + 3))
    bpy.context.view_layer.update()
    return alto


def gastar(material, base):
    """Manchas e amassados leves, para a peça não parecer de plástico. No jogo isso vira imagem, como na pele."""
    nos, liga = material.node_tree.nodes, material.node_tree.links.new
    lugar, mancha, grao = nos.new("ShaderNodeTexCoord"), nos.new("ShaderNodeTexNoise"), nos.new("ShaderNodeTexNoise")
    mancha.inputs["Scale"].default_value, mancha.inputs["Detail"].default_value = 11, 5
    grao.inputs["Scale"].default_value, grao.inputs["Detail"].default_value = 26, 5
    tom, vezes, relevo = nos.new("ShaderNodeMapRange"), nos.new("ShaderNodeMix"), nos.new("ShaderNodeBump")
    for no in (mancha, grao):
        liga(lugar.outputs["Object"], no.inputs["Vector"])
    for nome, v in (("From Min", .32), ("From Max", .66), ("To Min", .66), ("To Max", 1.06)):
        tom.inputs[nome].default_value = v
    liga(mancha.outputs[0], tom.inputs["Value"])
    vezes.data_type, vezes.blend_type = "RGBA", "MULTIPLY"
    vezes.inputs["Factor"].default_value = 1
    liga(next(n for n in nos if n.type == "VERTEX_COLOR").outputs["Color"], vezes.inputs[6])
    liga(tom.outputs["Result"], vezes.inputs[7])
    liga(vezes.outputs[2], base.inputs["Base Color"])
    relevo.inputs["Strength"].default_value, relevo.inputs["Distance"].default_value = .55, .01
    liga(grao.outputs[0], relevo.inputs["Height"])
    liga(relevo.outputs["Normal"], base.inputs["Normal"])


def estudio(prefixo):
    """Gelmo, luzes, câmera e rótulo. Devolve também a função que tira a foto."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cena = bpy.context.scene
    armadura = g.criar_esqueleto()
    armadura.animation_data_create()
    armadura.animation_data.action = bpy.data.actions.new("pose")
    partes = g.modelar()
    materiais = [g.criar_material(n) for n in ("Corpo", "Solido", "Olhos", "Faixa")] + [g.criar_material("Cristal", 1, g.CRISTAL)]
    corpo = [g.criar_objeto(p, armadura, m) for p, m in zip(partes[:5], materiais)]
    metal = g.criar_material("Metal")
    pele = next(n for n in metal.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    pele.inputs["Roughness"].default_value, pele.inputs["Metallic"].default_value = .55, .15
    gastar(metal, pele)
    for o, tamanho in ((corpo[0], 1024), (corpo[1], 512), (corpo[3], 256)):
        g.pintar_textura(o, tamanho, armadura)

    motores = [m.identifier for m in cena.render.bl_rna.properties["engine"].enum_items]
    cena.render.engine = next(m for m in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "CYCLES") if m in motores or m == "CYCLES")
    if hasattr(cena, "eevee"):
        cena.eevee.taa_render_samples = 24
    cena.render.resolution_x, cena.render.resolution_y = 460, 560
    cena.view_settings.view_transform = "Standard"
    mundo = bpy.data.worlds.new("Fundo")
    cena.world = mundo
    mundo.use_nodes = True
    fundo = next(n for n in mundo.node_tree.nodes if n.type == "BACKGROUND")
    fundo.inputs[0].default_value, fundo.inputs[1].default_value = (*g.linear("cfcac0"), 1), .85
    for energia, giro, cor in ((2.6, (-50, 34, 0), "ffe0bd"), (.9, (-35, -60, 0), "bcd2ff")):
        luz = bpy.data.objects.new("Luz", bpy.data.lights.new("Luz", "SUN"))
        luz.data.energy, luz.data.color = energia, g.linear(cor)
        luz.rotation_euler = [math.radians(a) for a in giro]
        cena.collection.objects.link(luz)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    cena.collection.objects.link(camera)
    cena.camera = camera
    tinta = bpy.data.materials.new("Tinta")
    tinta.use_nodes = True
    pele = next(n for n in tinta.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    pele.inputs["Base Color"].default_value = pele.inputs["Emission Color"].default_value = (*g.linear("3b332c"), 1)
    pele.inputs["Emission Strength"].default_value = .6
    texto = bpy.data.objects.new("Rotulo", bpy.data.curves.new("Rotulo", "FONT"))
    texto.data.align_x = "CENTER"
    texto.data.materials.append(tinta)
    cena.collection.objects.link(texto)

    def foto():
        cena.render.filepath = prefixo + ".tmp.png"
        bpy.ops.render.render(write_still=True)
        imagem = bpy.data.images.load(cena.render.filepath)
        pixels = np.array(imagem.pixels[:], dtype=np.float32).reshape(imagem.size[1], imagem.size[0], 4)
        bpy.data.images.remove(imagem)
        os.remove(cena.render.filepath)
        return pixels
    return cena, armadura, corpo, metal, camera, texto, foto


def reduzir(o, alvo, nome):
    """Cópia com cerca de tantos triângulos."""
    leve = o.copy()
    leve.data = o.data.copy()
    leve.name = leve.data.name = nome
    bpy.context.collection.objects.link(leve)
    g.em_triangulos(leve.data)
    leve.modifiers.clear()
    reduz = leve.modifiers.new("reduz", "DECIMATE")
    reduz.ratio = min(1, alvo / len(leve.data.polygons))
    ativar(leve)
    bpy.ops.object.modifier_apply(modifier="reduz")
    g.em_triangulos(leve.data)
    return leve


def ativar(o):
    for outro in bpy.context.selected_objects:
        outro.select_set(False)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


def salvar(folha, caminho):
    saida = bpy.data.images.new("folha", folha.shape[1], folha.shape[0])
    saida.pixels.foreach_set(folha.ravel())
    saida.filepath_raw, saida.file_format = caminho, "PNG"
    saida.save()


def principal():
    pasta, lote = sys.argv[sys.argv.index("--") + 1:][:2]
    cena, armadura, corpo, metal, camera, texto, foto = estudio(os.path.join(pasta, lote))
    soltas, vestidas = [], []
    for nome, rotulo, montar in LOTES[lote]:
        for o in corpo:
            o.hide_render = True
        texto.hide_render = False
        if montar:
            pecas = [fazer(nome, montar, metal)]
            if nome == "flecha":
                f = fazer("flecha", flecha, metal)
                f.matrix_world = Matrix.Translation((.2, -.375, .78))
                pecas.append(f)
            if nome == "couraca":
                pecas += [fazer("ombreira", ombreira, metal, s) for s in (1, -1)]
        else:
            pecas = segurar(nome, armadura, metal)
            for o in corpo:
                o.hide_render = False
        bpy.context.view_layer.update()
        rumo = (.5, -2.4, .5) if nome == "flecha" else (.9, 2.4, .7) if lote == "protecoes" else (1.6, 2, 1.5) if nome == "besta" else (2.4, .9, .55) if montar else (1, 2.4, .7)
        alto = enquadrar(camera, pecas + ([] if montar else corpo), rumo)
        texto.data.body, texto.data.size = rotulo, alto * .045
        texto.matrix_world = camera.matrix_world @ Matrix.Translation((0, -alto * .465, -1))
        soltas.append(foto())
        for o in pecas:
            bpy.data.objects.remove(o)
        # A mesma peça com o Gelmo, para ver tamanho e encaixe.
        texto.hide_render = True
        for o in corpo:
            o.hide_render = False
        feitas = segurar(nome, armadura, metal)
        camera.data.type, camera.data.lens = "PERSP", 62
        costas = nome in ("flecha", "completo")
        longe = 1.16 if nome in ("lanca", "vara", "vara_p") else 1
        olhar(camera, Vector((-1.5 if costas else 1.75, -2.9 if costas else 2.75, 1.5)) * longe, (0, .05, .82 if longe > 1 else .74))
        vestidas.append(foto())
        for o in feitas:
            bpy.data.objects.remove(o)
    salvar(np.vstack([np.hstack(vestidas), np.hstack(soltas)]), os.path.join(pasta, f"equipamentos-{lote}.png"))


if __name__ == "__main__":
    principal()
