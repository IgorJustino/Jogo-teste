"""Colmeia feita pelos Gelmos, colmeia natural, abelhas, as dez flores que elas visitam e o chão vivo onde elas nascem. Modelos originais; só fotos, por enquanto.

blender --background --factory-startup --python ferramentas/colmeia.py -- foto saida.png natural|transporte|flores
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
from mathutils import Matrix, Vector as V

import arvores as a
import horta as h

MEL = ("b8620c", "eb9a1c", "ffc648")
ESCURO = tuple(a.rgb("1c110a"))


def cor(hexa, vezes=1.0):
    return tuple(min(1.0, float(x) * vezes) for x in a.rgb(hexa))


def liso(m, pontos, normais, tinta):
    m.face(pontos, [(.5, .5)] * len(pontos), h.LISO, normais, tinta, .2)


def rosca(m, meio, raio, grosso, cores, gira=None, voltas=28, lados=8, achata=1.0, trancado=0):
    """Um anel deitado; com gira, em outra posição. trancado: quantos feixes de palha aparecem na volta."""
    gira, cores = gira or Matrix.Identity(3), [cor(c) for c in cores]
    def ponto(i, k):
        t, u = i * math.tau / voltas, k * math.tau / lados
        d = V((math.cos(t), math.sin(t), 0))
        n = d * math.cos(u) + V((0, 0, math.sin(u)))
        return V(meio) + gira @ (d * (raio + grosso * math.cos(u)) + V((0, 0, grosso * achata * math.sin(u)))), gira @ n
    for i in range(voltas):
        for k in range(lados):
            ps, ns = zip(*(ponto(x, y) for x, y in ((i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1))))
            q = 1 + (math.sin((k + .5) * math.tau / lados) > .5) - (math.sin((k + .5) * math.tau / lados) < -.3)
            if trancado and (i * trancado // voltas) % 2:
                q = max(0, q - 1)
            liso(m, ps, ns, cores[q])


def disco(m, meio, raio, gira, tinta, lados=20):
    liso(m, [V(meio) + gira @ V((math.cos(t) * raio, math.sin(t) * raio, 0)) for t in (k * math.tau / lados for k in range(lados))], [gira @ V((0, 0, 1))] * lados, tinta)


def caixa(m, meio, medidas, cores, semente=1, giro=0.0, tomba=0.0):
    """Tábua de quinas levemente gastas."""
    base = len(m.pontos)
    h.macio(m, (0, 0, 0), medidas, cores, semente, 4, macio=9)
    r = Matrix.Rotation(giro, 3, "Z") @ Matrix.Rotation(tomba, 3, "Y")
    m.pontos[base:] = [V(meio) + r @ p for p in m.pontos[base:]]
    m.normais[base:] = [r @ n for n in m.normais[base:]]


PARA_FRENTE = Matrix.Rotation(math.pi / 2, 3, "X")  # O que olha para cima passa a olhar para -Y, a frente da colmeia.


def escorrido(m, x, y, z, larguras):
    """Mel que desce em gotas de comprimentos diferentes."""
    for k, (dx, comprido, r) in enumerate(larguras):
        h.macio(m, (x + dx, y, z - comprido / 2), (r, r * .8, comprido / 2 + r), MEL, k, 4, macio=2.6)


def favo(m, meio, raio, celulas, lado):
    """Hexágonos de cera cheios de mel, dentro de um círculo virado para a frente."""
    for i in range(-celulas, celulas + 1):
        for k in range(-celulas, celulas + 1):
            x, z = lado * math.sqrt(3) * (i + (k % 2) / 2), lado * 1.5 * k
            if math.hypot(x, z) > raio - lado * .8:
                continue
            for r, fora, tinta in ((lado * .98, 0, cor("e0a638")), (lado * .72, .004, cor(("b8620c", "d97f12", "f0a324")[(i * 2 + k * 5) % 3]))):
                liso(m, [V(meio) + V((x + r * math.cos(t), -fora, z + r * math.sin(t))) for t in (math.pi / 6 + j * math.pi / 3 for j in range(6))], [(0, -1, .3)] * 6, tinta)


def colmeia_de_tronco(onde, casca, liso_):
    """Um tronco oco, com a janela do favo na frente e um telhado de tábuas."""
    m = a.Malha()
    m.tubo((0, 0, .17), (0, 0, .73), .34, .33, 18, (a.coluna("media"), a.CASCA), tampa=True)
    m.pronta("Tronco", casca).location = onde
    m = h.nova()
    madeira, escura = ("6b4526", "9a6a3c", "b98650"), ("4a2e18", "6e4726", "8a5d34")
    caixa(m, (0, 0, .14), (.4, .4, .035), madeira, 3)
    for x in (-.3, .3):
        for y in (-.3, .3):
            caixa(m, (x, y, .055), (.055, .055, .06), escura, 4)
    for z in (.24, .67):
        rosca(m, (0, 0, z), .343, .022, ("7b6236", "a88a50", "cbb074"), trancado=28)
    # A janela, a porta das abelhas e a tabuinha de pouso.
    disco(m, (0, -.352, .5), .165, PARA_FRENTE, ESCURO)
    favo(m, (0, -.356, .5), .165, 5, .036)
    rosca(m, (0, -.35, .5), .165, .028, escura, PARA_FRENTE)
    disco(m, (0, -.352, .26), .05, PARA_FRENTE, ESCURO)
    rosca(m, (0, -.35, .26), .052, .014, escura, PARA_FRENTE, 18, 6)
    caixa(m, (0, -.41, .195), (.12, .07, .014), madeira, 6)
    escorrido(m, 0, -.372, .35, ((-.09, .1, .02), (-.045, .04, .016), (.07, .14, .023)))
    # Duas águas, com três tábuas em cada uma, e musgo em cima.
    for lado in (-1, 1):
        for k in range(3):
            caixa(m, (lado * (.09 + .155 * k), 0, .905 - .072 * k), (.1, .47, .02), madeira, 10 + k + lado, 0, lado * .43)
    caixa(m, (0, 0, .955), (.04, .49, .03), escura, 9)
    for y in (-.37, .37):
        liso(m, [(-.35, y * .92, .73), (.35, y * .92, .73), (0, y * .92, .91)][::1 if y < 0 else -1], [(0, y, 0)] * 3, cor("6e4726"))
    sorte = random.Random(2)
    for k in range(9):
        x, y = sorte.uniform(.05, .42) * (1 if k % 3 else -1), sorte.uniform(-.4, .4)
        h.macio(m, (x, y, .965 - .46 * abs(x)), (sorte.uniform(.04, .09), sorte.uniform(.04, .1), .022), ("3f6a22", "5b8a2e", "7dab42"), k, 3)
    m.pronta("ColmeiaDeTronco", liso_).location = onde


def girar(m, base, giro, onde=(0, 0, 0)):
    """Gira e muda de lugar o que entrou na malha depois de base."""
    m.pontos[base:] = [V(onde) + giro @ p for p in m.pontos[base:]]
    m.normais[base:] = [giro @ n for n in m.normais[base:]]


def em_volta(angulo):
    return Matrix.Rotation(angulo, 3, "Z")


ALTO_DA_NATURAL = .86


def colmeia_natural(m, onde=(0, 0, 0), giro=0.0, s=1.0, pendurada=False, cordas=(), no_chao=False):
    """Um ninho de cera e fibra em camadas, torto, com musgo em cima e um pedaço quebrado que mostra o favo."""
    inicio, sorte = len(m.pontos), random.Random(12)
    tons = [a.rgb(c) for c in ("7d5220", "a87430", "c8943f", "ddb05a", "edca7e")]
    camadas, passos, voltas = 9, 4, 36
    fase = [sorte.uniform(0, 6.28) for _ in range(camadas + 1)]

    def raio(q, t):
        """q: a altura, de 0 a 1. Cada camada cobre um pouco a de baixo, como telha."""
        gordo = (math.sin(math.pi * (.2 + .8 * q) ** 1.25) ** .55) if q < 1 else 0
        k = min(camadas - 1, int(q * camadas))
        dentro = q * camadas - k
        torto = .02 * math.sin(t * 2 + fase[k]) + .014 * math.sin(t * 5 + fase[k] * 2)
        return max(.0, .385 * gordo * (1 + torto + .075 * (1 - dentro) ** 1.6))
    def ponto(q, i):
        t = i * math.tau / voltas
        z = ALTO_DA_NATURAL * (q + .014 * math.sin(t * 3 + 1) * math.sin(math.pi * q))
        r = raio(q, t)
        return V((r * math.cos(t) + .02 * math.sin(q * 4), r * math.sin(t), z))
    qs = [(k + min(.985, p / (passos - 1))) / camadas for k in range(camadas) for p in range(passos)]
    qs[-1] = .9999
    manchas = [[sorte.random() for _ in range(voltas)] for _ in qs]
    for n, (q0, q1) in enumerate(zip(qs, qs[1:])):
        for i in range(voltas):
            ps = [ponto(q0, i), ponto(q0, i + 1), ponto(q1, i + 1), ponto(q1, i)]
            t = [(i + d) * math.tau / voltas for d in (0, 1, 1, 0)]
            normais = [V((math.cos(x), math.sin(x), (q - .4) * 1.5)) for x, q in zip(t, (q0, q0, q1, q1))]
            beira = n % passos
            tom_ = (2.6 if beira == 0 else 2.0 if beira == 1 else 1.3 if beira == 2 else .2) + q0 * .9 + (manchas[n][i // 2] - .5) * 1.1
            liso(m, ps, normais, tuple(float(x) for x in tons[max(0, min(4, int(round(tom_))))]))
    # O fundo, para a que fica pendurada.
    liso(m, [ponto(0, i) for i in range(voltas)][::-1], [(0, 0, -1)] * voltas, cor("7d5220"))
    cera = ("9a6a2a", "c8943f", "ebc677")
    # A entrada: um buraco torto, com a beira de cera.
    entrada = V((0, -.402, .27))
    contorno = [V((math.cos(t) * (.075 + .012 * math.sin(3 * t)), 0, math.sin(t) * (.06 + .01 * math.cos(2 * t)))) for t in (k * math.tau / 16 for k in range(16))]
    liso(m, [entrada + p for p in contorno], [(0, -1, 0)] * 16, ESCURO)
    for k, p in enumerate(contorno):
        for f in (0, .33, .66):
            h.macio(m, entrada + p.lerp(contorno[(k + 1) % 16], f) * 1.12, (.022, .03, .02), cera, 1, 3)
    # O pedaço quebrado, de lado, com o favo à mostra e o mel que escapa.
    base, centro = len(m.pontos), V((0, -.408, .54))
    quebrado = [V((math.cos(t) * r, 0, math.sin(t) * r)) for t, r in ((k * math.tau / 11, sorte.uniform(.115, .165)) for k in range(11))]
    liso(m, [centro + p for p in quebrado], [(0, -1, 0)] * 11, cor("5e3510"))
    favo(m, centro + V((0, -.004, 0)), .135, 5, .031)
    for k, p in enumerate(quebrado):
        prox = quebrado[(k + 1) % 11]
        for f in range(7):  # Bem juntas, viram uma beirada só, torta.
            h.macio(m, centro + p.lerp(prox, f / 7) * 1.04, (.024, .034, .024), cera, 1, 3)
    escorrido(m, 0, -.425, .43, ((-.06, .1, .02), (-.015, .17, .025), (.045, .07, .018)))
    girar(m, base, em_volta(.72))
    # Vida por cima: musgo, folhinhas e, na pendurada, o pé que a prende no galho.
    for k in range(16):
        t, r = k * 2.4, .055 * math.sqrt(k)
        h.macio(m, (.02 + math.cos(t) * r, math.sin(t) * r, ALTO_DA_NATURAL * .985 - r * r * 1.9), (sorte.uniform(.045, .08), sorte.uniform(.045, .08), .028), ("3f6a22", "5b8a2e", "86b548"), k, 3)
    for k in range(9):
        t = k * 2.4 + .4
        petala(m, (.02 + math.cos(t) * .1, math.sin(t) * .1, ALTO_DA_NATURAL * .97), Matrix.Identity(3), t, sorte.uniform(.12, .19), .075, .5, -1.2, ("2f6a22", "79b84a"), .5)
    if no_chao:
        for k in range(26):  # O musgo e as folhas do chão sobem pela base.
            t = k * math.tau / 26 + sorte.uniform(-.1, .1)
            if abs(math.sin(t) + 1) < .1:
                continue  # A frente da entrada fica limpa.
            r, alto = sorte.uniform(.29, .36), sorte.uniform(.03, .13)
            h.macio(m, (math.cos(t) * r, math.sin(t) * r, alto * .5), (sorte.uniform(.05, .08), sorte.uniform(.05, .08), alto), ("35591d", "5b8a2e", "86b548"), k, 3)
            if k % 2:
                petala(m, (math.cos(t) * .36, math.sin(t) * .36, .02), Matrix.Identity(3), t, sorte.uniform(.15, .24), .08, 1.0, -.5, ("2f6a22", "79b84a"), .5)
    if pendurada:
        h.m_tubo(m, (0, 0, ALTO_DA_NATURAL * .9), (0, 0, ALTO_DA_NATURAL + .16), .075, cor("a87430"), 10)
    for z in cordas:
        q = z / ALTO_DA_NATURAL
        rosca(m, (.02 * math.sin(q * 4), 0, z), raio(q, 0) + .022, .017, ("8d7440", "b89a5e", "d9bf86"), trancado=30)
    m.pontos[inicio:] = [p * s for p in m.pontos[inicio:]]
    girar(m, inicio, em_volta(giro), onde)


# ---- Chão vivo ----

def pintar_relva():
    """Um bloco de chão coberto de folhas, que se emenda com o vizinho. Pixels grandes, como o resto do terreno."""
    n, sorte = 64, random.Random(21)
    tela = np.ones((n, n, 4), "f")
    tela[..., :3] = a.rgb("5f7f30")
    for k in range(150):
        onde, rumo = (sorte.random(), sorte.random()), sorte.uniform(0, math.tau)
        q = k / 150
        tons = ("56772c", "5f8230", "678c34") if q < .5 else ("648a33", "6f9739", "7ba540")
        comprido, meia, cor_ = sorte.uniform(.13, .24), sorte.uniform(.035, .06), a.rgb(sorte.choice(tons))
        for dx in (-1, 0, 1):  # O que sai de um lado entra pelo outro.
            for dy in (-1, 0, 1):
                a.desenhar_folha(tela, (onde[0] + dx, onde[1] + dy), rumo, comprido, meia, 1.0, cor_, False)
    for k in range(9):
        x, y, tom = sorte.randrange(n), sorte.randrange(n), a.rgb(sorte.choice(("f4efe0", "f2c53d", "e88fb4", "8a5a2c", "a8743a")))
        for dx, dy in ((0, 0), (1, 0), (0, 1))[:sorte.choice((1, 2, 3))]:
            tela[(y + dy) % n, (x + dx) % n, :3] = tom
    return a.guardar("relva", tela)


def tufo(m, x, y, s, sorte):
    for k in range(7):
        petala(m, (x + sorte.uniform(-.03, .03), y + sorte.uniform(-.03, .03), 0), Matrix.Identity(3), k * 2.4 + sorte.random(), sorte.uniform(.13, .24) * s, .024, 1.4, sorte.uniform(.3, .9), ("3d6b22", sorte.choice(("7fb648", "9ccb5a", "69a03a"))), .4)


def trevo(m, x, y, s, sorte):
    for k in range(4):
        px, py, alto = x + sorte.uniform(-.08, .08), y + sorte.uniform(-.08, .08), sorte.uniform(.05, .11) * s
        h.m_tubo(m, (px, py, 0), (px, py, alto), .005, cor("6da23c"), 5)
        for j in range(3):
            petala(m, (px, py, alto), Matrix.Identity(3), j * math.tau / 3 + k, .06 * s, .058 * s, .3, -.1, ("6fa846", "3f7d2c"), .66)


def florzinha(m, x, y, s, sorte):
    tom_ = sorte.choice((("dfe4e6", "ffffff"), ("eda015", "ffd23c"), ("7d5cc4", "bfa6ef")))
    alto = sorte.uniform(.05, .1)
    h.m_tubo(m, (x, y, 0), (x, y, alto), .005, cor("6da23c"), 5)
    for j in range(5):
        petala(m, (x, y, alto), Matrix.Identity(3), j * math.tau / 5, .032 * s, .03 * s, .35, .1, tom_, .7)
    h.macio(m, (x, y, alto + .006), (.009, .009, .006), MEL, 1, 2)


def pedrinha(m, x, y, s, sorte):
    r = sorte.uniform(.035, .07) * s
    h.macio(m, (x, y, r * .4), (r * 1.2, r, r * .8), ("6f6a5e", "938d7e", "b5af9f"), int(x * 50), 4)
    h.macio(m, (x + r * .2, y, r * 1.02), (r * .7, r * .6, r * .28), ("3f6a22", "5b8a2e", "86b548"), 2, 3)


def folha_caida(m, x, y, s, sorte):
    petala(m, (x, y, .02), Matrix.Identity(3), sorte.random() * 6, .1 * s, .05 * s, .15, -.1, sorte.choice((("8a5a2c", "c08a3e"), ("a8743a", "d9a94f"), ("4b7729", "8cc152"))), .5)


def bloco_vivo(relva, mat, x, y, semente):
    """O bloco de uma planta: a textura de folhas e umas poucas miudezas nos cantos. Não passa do próprio bloco."""
    sorte, m = random.Random(semente), a.Malha(1, 1)
    for i in range(16):
        for k in range(16):
            # A beira perde uns pixels, para se misturar à grama em volta.
            if min(i, k, 15 - i, 15 - k) == 0 and sorte.random() < .45:
                continue
            u, v, px = i / 16, k / 16, 1 / 16
            m.face([(u - .5, v - .5, 0), (u + px - .5, v - .5, 0), (u + px - .5, v + px - .5, 0), (u - .5, v + px - .5, 0)], [(u, v), (u + px, v), (u + px, v + px), (u, v + px)], (0, 0), [(0, 0, 1)] * 4, 1.0, 0)
    m.pronta("Relva", relva).location = (x, y, .012)
    m = h.nova()
    miudezas = [tufo, tufo, trevo, sorte.choice((florzinha, pedrinha, folha_caida))]
    for k, feitio in enumerate(miudezas):
        t = sorte.uniform(0, .6) + k * math.tau / 4 + .5
        feitio(m, math.cos(t) * .34, math.sin(t) * .34, .62, sorte)
    m.pronta("Miudezas", mat).location = (x, y, .01)


def petala(m, meio, gira, volta, comprido, largo, sobe, abre, tons, forma=.7, pe=0.0, dobra=.12):
    """Uma pétala macia, vista dos dois lados. sobe e abre: a inclinação no pé e na ponta. forma: onde fica a parte mais larga."""
    d, l = V((math.cos(volta), math.sin(volta), 0)), V((-math.sin(volta), math.cos(volta), 0))
    p, partes, fila = d * pe, 5, []
    for k in range(partes + 1):
        q = k / partes
        w = largo / 2 * (math.sin(math.pi * min(1, .08 + .86 * q ** (math.log(.5) / math.log(forma)))) ** .7)
        sobe_ = sobe + (abre - sobe) * q
        cima = V((0, 0, 1)) * math.cos(sobe_) - d * math.sin(sobe_)
        fila.append(([p - l * w + cima * dobra * w, p.copy(), p + l * w + cima * dobra * w], cima, q))
        p += (d * math.cos(sobe_) + V((0, 0, 1)) * math.sin(sobe_)) * comprido / partes
    de, ate = a.rgb(tons[0]), a.rgb(tons[1])
    for (a0, n0, q0), (a1, n1, q1) in zip(fila, fila[1:]):
        for i in range(2):
            ps = [a0[i + 1], a0[i], a1[i], a1[i + 1]]
            tintas = [tuple(float(x) for x in de + (ate - de) * q) for q in (q0, q0, q1, q1)]
            for lado in (1, -1):
                # O avesso usa quase a mesma luz, como uma pétala fina ao sol.
                normais = [gira @ (n * lado * .5 + V((0, 0, .7))) for n in (n0, n0, n1, n1)]
                recuo = (n0 + n1) * (.0008 if lado > 0 else -.0008)  # Frente e avesso no mesmo lugar piscariam.
                liso(m, [V(meio) + gira @ (q + recuo) for q in ps][::lado], normais[::lado], tintas[::lado])


def olhando(tomba, volta):
    return Matrix.Rotation(volta, 3, "Z") @ Matrix.Rotation(tomba, 3, "X")


def haste(m, de, ate, raio=.014):
    """Caule com uma curva suave."""
    de, ate = V(de), V(ate)
    meio = (de + ate) / 2 + V(((ate.x - de.x) * -.35, (ate.y - de.y) * -.35, 0))
    curva = [de * (1 - t) ** 2 + meio * 2 * t * (1 - t) + ate * t * t for t in (k / 4 for k in range(5))]
    for p, q in zip(curva, curva[1:]):
        h.m_tubo(m, p, q + (q - p) * .05, raio, cor("4d8a30"), 6)


def folhas(m, pe, quantas, comprido, largo, giro=0.0, sobe=1.0):
    for k in range(quantas):
        petala(m, pe, Matrix.Identity(3), giro + k * math.tau / quantas, comprido, largo, sobe, sobe - .9, ("2f6a22", "69ad3e"), .45)


def margarida(m, x, y, s=1.0, giro=0.0):
    folhas(m, (x, y, 0), 5, .2 * s, .07 * s, giro, .9)
    for k, (dx, dy, alto) in enumerate(((0, .02, .5), (-.15, -.06, .36), (.14, -.08, .4))):
        topo = V((x + dx * s, y + dy * s, alto * s))
        haste(m, (x + dx * .2, y, 0), topo, .011 * s)
        g = olhando(.62, dx * 1.6)
        for j in range(12):
            petala(m, topo, g, giro + j * math.tau / 12, .105 * s, .05 * s, .25, -.15, ("dfe4e6", "ffffff"), .7, .025 * s)
        base = len(m.pontos)
        h.macio(m, (0, 0, .012 * s), (.042 * s, .042 * s, .026 * s), ("d18a12", "f4b81f", "ffd95a"), k, 4)
        m.pontos[base:], m.normais[base:] = [topo + g @ p for p in m.pontos[base:]], [g @ n for n in m.normais[base:]]


def papoula(m, x, y, s=1.0, giro=0.0):
    folhas(m, (x, y, 0), 5, .24 * s, .06 * s, giro + .3, 1.1)
    for k, (dx, dy, alto) in enumerate(((.03, .03, .58), (-.15, -.05, .42))):
        topo = V((x + dx * s, y + dy * s, alto * s))
        haste(m, (x + dx * .2, y, 0), topo, .011 * s)
        g = olhando(.55, dx * 1.5)
        for j in range(6):
            petala(m, topo - g @ V((0, 0, .004 * (j % 2))), g, giro + j * math.tau / 6, (.15 if j % 2 else .165) * s, .17 * s, .75, .15, ("7a0f10", "ef3a24"), .72, .008, .2)
        base = len(m.pontos)
        h.macio(m, (0, 0, .045 * s), (.028 * s, .028 * s, .034 * s), ("28301a", "4d5a2c", "7c8a45"), k, 3)
        for j in range(10):
            t = j * math.tau / 10
            h.macio(m, (math.cos(t) * .045 * s, math.sin(t) * .045 * s, .05 * s), (.009 * s,) * 3, ("1c1218", "2e1e28", "46303c"), j, 2)
        m.pontos[base:], m.normais[base:] = [topo + g @ p for p in m.pontos[base:]], [g @ n for n in m.normais[base:]]


def lavanda(m, x, y, s=1.0, giro=0.0):
    sorte = random.Random(int(x * 91 + y * 57) + 5)
    folhas(m, (x, y, 0), 8, .24 * s, .035 * s, giro, 1.25)
    for k in range(7):
        t, r = giro + k * 2.4, .055 * math.sqrt(k) * s
        pe = V((x + math.cos(t) * r * .5, y + math.sin(t) * r * .5, 0))
        topo = V((x + math.cos(t) * r * 1.25, y + math.sin(t) * r * 1.25, sorte.uniform(.32, .42) * s))
        haste(m, pe, topo, .008 * s)
        for i in range(6):
            grosso = (.034, .037, .034, .03, .024, .016)[i] * s
            h.macio(m, topo + V((0, 0, (i * .034 - .02) * s)), (grosso, grosso, .021 * s), (("5b3c9c", "7d5cc4", "a78be3"), ("6d49b2", "9371d6", "bfa6ef"))[i % 2], i + k, 2)


def girassol(m, x, y, s=1.0, giro=0.0):
    topo = V((x, y - .05 * s, .92 * s))
    haste(m, (x, y + .02, 0), topo, .024 * s)
    for z, t in ((.2, .3), (.36, 3.3), (.54, .1), (.66, 3.0)):
        petala(m, (x, y, z * s), Matrix.Identity(3), t + giro, .27 * s, .17 * s, .6, -.5, ("2f6a22", "69ad3e"), .42)
    g = olhando(1.12, .12)
    for j in range(16):
        petala(m, topo - g @ V((0, 0, .012)), g, j * math.tau / 16 + .2, .185 * s, .085 * s, .12, -.1, ("d98a10", "f3ad1c"), .55, .09 * s)
        petala(m, topo, g, j * math.tau / 16, .155 * s, .08 * s, .35, .1, ("eda015", "ffd23c"), .55, .085 * s)
    base = len(m.pontos)
    h.macio(m, (0, 0, .012 * s), (.118 * s, .118 * s, .035 * s), ("3a2210", "5a361a", "7a4c26"), 3, 6, macio=2.2)
    for j in range(26):  # Os grãos, na espiral de um girassol de verdade.
        r, t = .104 * math.sqrt((j + .5) / 26) * s, j * 2.39996
        h.macio(m, (math.cos(t) * r, math.sin(t) * r, (.05 - .02 * j / 26) * s), (.011 * s, .011 * s, .009 * s), ("3a2210", "4a2c14", "6b4220") if j < 14 else ("7a4a16", "a86c22", "cf9434"), j, 1)
    m.pontos[base:], m.normais[base:] = [topo + g @ p for p in m.pontos[base:]], [g @ n for n in m.normais[base:]]


def tulipa(m, x, y, s=1.0, giro=0.0):
    for k, (dx, dy, alto) in enumerate(((0, .04, .46), (-.16, -.05, .34), (.15, -.06, .38))):
        pe, topo = (x + dx * .7 * s, y + dy * .7, 0), V((x + dx * s, y + dy * s, alto * s))
        haste(m, pe, topo, .013 * s)
        for j in range(2):
            petala(m, pe, Matrix.Identity(3), giro + k * 1.3 + j * math.pi, .33 * s, .075 * s, 1.45, .85, ("2f6a22", "79b84a"), .45, .01, .5)
        g = olhando(.12, dx * 3)
        for j in range(6):
            petala(m, topo, g, giro + j * math.tau / 6, (.185 if j % 2 else .175) * s, .135 * s, .55, 1.95, (("c23c7c", "ff9fc6"), ("a92f6b", "f27fb0"))[j % 2], .5, .012 * s, .3)


def hortensia(m, x, y, s=1.0, giro=0.0):
    """Uma bola de florzinhas azuis, de quatro pétalas cada."""
    folhas(m, (x, y, .05 * s), 6, .3 * s, .17 * s, giro, .7)
    for k, (dx, dy, alto, r) in enumerate(((.02, .03, .46, .15), (-.19, -.07, .3, .115), (.19, -.06, .33, .12))):
        topo = V((x + dx * s, y + dy * s, alto * s))
        haste(m, (x + dx * .3, y, 0), topo, .015 * s)
        h.macio(m, topo, (r * .82 * s,) * 2 + (r * .7 * s,), ("3d55a0", "5674c4", "7795dc"), k, 4, macio=2.2)
        n = 34
        for j in range(n):
            z = 1 - 1.55 * (j + .5) / n
            t, chato = j * 2.39996, math.sqrt(1 - z * z)
            d = V((math.cos(t) * chato, math.sin(t) * chato, z))
            g = d.to_track_quat("Z", "Y").to_matrix()
            onde = topo + V((d.x * r, d.y * r, d.z * r * .85)) * s
            for i in range(4):
                petala(m, onde, g, i * math.pi / 2 + j, .042 * s, .042 * s, .25, .0, (("5b7ad0", "a9c2fa"), ("7a6fd0", "c3bcf6"))[j % 5 == 0], .6)
            h.macio(m, onde + d * .006, (.006 * s,) * 3, ("e6d9a0", "f7efc8", "ffffff"), 1, 1)


def lirio(m, x, y, s=1.0, giro=0.0):
    """Seis pétalas compridas que se curvam para trás, com pintas e os estames à mostra."""
    for z in range(9):
        petala(m, (x, y, (.08 + .045 * z) * s), Matrix.Identity(3), giro + z * 2.4, (.2 - .008 * z) * s, .045 * s, .7, -.3, ("2f6a22", "69ad3e"), .45)
    for k, (dx, dy, alto) in enumerate(((.02, .02, .68), (-.16, -.08, .52), (.17, -.07, .56))):
        topo = V((x + dx * s, y + dy * s, alto * s))
        haste(m, (x + dx * .2, y, 0), topo, .013 * s)
        g = olhando(.75, dx * 2.2)
        for j in range(6):
            petala(m, topo - g @ V((0, 0, .004 * (j % 2))), g, giro + j * math.tau / 6, .185 * s, (.075 if j % 2 else .058) * s, 1.05, -.75, ("f7c24a", "f0701c"), .55, .01 * s)
        base = len(m.pontos)
        for j in range(6):
            t = j * math.tau / 6 + .4
            fim = V((math.cos(t) * .04, math.sin(t) * .04, .135)) * s
            h.m_tubo(m, (0, 0, .02), fim, .004 * s, cor("e8d08a"), 4)
            h.macio(m, fim, (.012 * s, .007 * s, .008 * s), ("6a2a12", "8a3c1a", "a8542a"), j, 2)
            for q in (.05, .075):
                h.macio(m, V((math.cos(t - .4) * q, math.sin(t - .4) * q, .075 + q * .25)) * s, (.0055 * s,) * 3, ("7a2410",) * 3, j, 1)
        girar(m, base, g, topo)


def rosa(m, x, y, s=1.0, giro=0.0):
    """Um botão enrolado, com as pétalas de fora abertas."""
    vinho = (("6e0f24", "b8203f"), ("7e1430", "d23a58"))
    for k, (dx, dy, alto) in enumerate(((.01, .03, .56), (-.17, -.06, .4), (.17, -.05, .44))):
        topo = V((x + dx * s, y + dy * s, alto * s))
        haste(m, (x + dx * .25, y, 0), topo, .014 * s)
        for z in (.35, .62):
            pe = V((x, y, 0)).lerp(topo, z)
            for lado in (-1, 0, 1):
                petala(m, pe, Matrix.Identity(3), k * 2.3 + z * 7 + lado * .75, .13 * s, .07 * s, .5, -.4, ("245c24", "4f9440"), .5)
        g = olhando(.5, dx * 2)
        for j in range(5):
            petala(m, topo, g, j * math.tau / 5, .07 * s, .025 * s, -.3, -.7, ("2f6a22", "69ad3e"), .4)
        for volta, (quantas, comprido, largo, sobe, abre) in enumerate(((5, .125, .125, .45, -.25), (5, .115, .115, .85, .35), (4, .105, .1, 1.2, .95), (3, .1, .075, 1.45, 1.7))):
            for j in range(quantas):
                petala(m, topo + g @ V((0, 0, .008 * volta * s)), g, j * math.tau / quantas + volta * .6, comprido * s, largo * s, sobe, abre, vinho[(j + volta) % 2], .68, .006 * s, .28)


def sininho(m, x, y, s=1.0, giro=0.0):
    """Hastes arqueadas com sinos brancos pendurados."""
    for k in range(4):
        petala(m, (x, y, 0), Matrix.Identity(3), giro + k * math.pi / 2 + .3, .42 * s, .14 * s, 1.35, .45, ("2a6428", "6aae48"), .5, .02, .25)
    for k, (lado, alto) in enumerate(((1, .7), (-1, .6), (.55, .48))):
        p, dir_ = V((x + lado * .03, y - .03 * k, 0)), V((lado, -.25, 0)).normalized()
        for j in range(12):
            q = j / 11
            sobe = 1.54 - 1.75 * q ** 3
            novo = p + (dir_ * math.cos(sobe) + V((0, 0, 1)) * math.sin(sobe)) * alto * s / 9.5
            h.m_tubo(m, p, novo, .008 * s, cor("5c9a3c"), 5)
            p = novo
            if j >= 5:
                pende = p + V((0, (-1) ** j * .016, -.028)) * s
                h.m_tubo(m, pende, p, .003 * s, cor("7ab254"), 4)
                r = (.034 - .0022 * (j - 5)) * s
                h.macio(m, pende - V((0, 0, r * .7)), (r, r, r * .95), ("cfd8d4", "f4f8f4", "ffffff"), j, 4, macio=2.3)
                for i in range(6):  # A barra do sino, virada para fora.
                    petala(m, pende - V((0, 0, r * 1.45)), Matrix.Identity(3), i * math.tau / 6, r * .85, r * .8, -.5, .5, ("e6ece8", "ffffff"), .5, r * .55)


def orquidea(m, x, y, s=1.0, giro=0.0):
    """Uma haste curva, com flores magenta em fila e o miolo amarelo."""
    folhas(m, (x, y, 0), 5, .27 * s, .12 * s, giro + .4, .55)
    for lado, alto in ((1, .74), (-1, .56)):
        p, pontos = V((x, y, 0)), []
        for j in range(11):
            q = j / 10
            sobe = 1.56 - .95 * q ** 3
            novo = p + V((math.cos(sobe) * lado, 0, math.sin(sobe))) * alto * s / 9.3
            h.m_tubo(m, p, novo, .01 * s, cor("4f7f35"), 5)
            p = novo
            pontos.append(p)
        for n, j in enumerate((4, 6, 8, 10)):
            r = (.105 - .011 * n) * s
            onde = pontos[j] + V(((-1) ** n * .03 * s, -.035 * s, 0))
            g = olhando(1.35, lado * .25 + (-1) ** n * .2)
            for t, comprido, largo in ((math.pi / 2, 1, .75), (math.pi * 7 / 6, .95, .65), (math.pi * 11 / 6, .95, .65)):
                petala(m, onde, g, t, r * comprido, r * largo, .15, -.1, ("c04a9c", "f2a2d6"), .55)
            for t in (.18, math.pi - .18):
                petala(m, onde + g @ V((0, 0, .006)), g, t, r * 1.05, r * 1.15, .2, -.05, ("a82c86", "ee7fc4"), .62)
            petala(m, onde + g @ V((0, 0, .012)), g, -math.pi / 2, r * .62, r * .6, .7, .1, ("ffd23c", "8a1a5e"), .6)
            h.macio(m, onde + g @ V((0, 0, .02 * s)), (.013 * s,) * 3, ("d18a12", "f4b81f", "ffe27a"), n, 3)


FLORES = {"margarida": margarida, "papoula": papoula, "lavanda": lavanda, "girassol": girassol, "tulipa": tulipa,
          "hortensia": hortensia, "lirio": lirio, "rosa": rosa, "sininho": sininho, "orquidea": orquidea}


def abelha(mat, onde, s=.72, giro=0.0, bate=.5, polen=False):
    """Um décimo de bloco de comprimento. A cabeça olha para +X."""
    m = h.nova()
    amarelo, preto = ("c97a0e", "f5ae1e", "ffd257"), ("1a120e", "2c1f18", "463429")
    h.macio(m, (0, 0, 0), (.05, .036, .036), amarelo, 3, 6, macio=2.7)
    for x, r in ((-.028, .034), (.004, .0385)):  # As listras: anéis que acompanham o corpo.
        h.macio(m, (x, 0, 0), (.0085, r, r), preto, 4, 5, macio=3.2)
    h.macio(m, (.05, 0, .003), (.021, .027, .026), preto, 5, 5, macio=2.8)
    h.macio(m, (.026, 0, .008), (.014, .038, .036), ("d9a24a", "f0cd86", "fff0c4"), 6, 4)
    for lado in (-1, 1):
        h.macio(m, (.063, lado * .015, .008), (.0085, .0085, .0115), ("dfe8ee", "ffffff", "ffffff"), 1, 3)
        h.macio(m, (.0695, lado * .0165, .007), (.0035, .0045, .007), ("0c0808",) * 3, 1, 2)
        h.m_tubo(m, (.06, lado * .009, .024), (.082, lado * .016, .045), .0025, cor("2c1f18"), 5)
        for t, comprido in ((1.75, .075), (2.35, .052)):
            petala(m, (.012, lado * .012, .034), Matrix.Rotation(-lado * 0, 3, "X"), lado * t, comprido, .04, bate + .25, bate, ("bcd6e4", "f2fbff"), .68)
        if polen:
            h.macio(m, (-.005, lado * .03, -.03), (.012, .01, .012), MEL, 2, 3)
    h.m_tubo(m, (-.047, 0, -.002), (-.063, 0, -.005), .004, cor("1a120e"), 5)
    o = m.pronta("Abelha", mat)
    o.location, o.rotation_euler, o.scale = onde, (0, -.12, giro), (s, s, s)
    return o


BLOCO = .865  # Quanto mede um bloco nas medidas do Gelmo.


def abrir(nome):
    antes = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), f"../godot/modelos/{nome}.glb"))
    return [o for o in bpy.data.objects if o not in antes]


def gelmo(onde, giro, acao="parado", quadro_=1, carga=None):
    """No tamanho do jogo. carga: a malha que vai no shoiko, já no lugar dela nas costas."""
    osso = None
    for o in abrir("gelmo"):
        if o.type == "MESH" and (o.parent is None or o.name.split(".")[0] in ("CorpoLonge", "Machado", "Picareta", "Martelo")):
            o.hide_render = True
        if o.type == "ARMATURE":
            osso = o
            o.location, o.rotation_mode, o.rotation_euler, o.scale = onde, "XYZ", (0, 0, giro), (1 / BLOCO,) * 3
            o.animation_data_create()
            for faixa in o.animation_data.nla_tracks:
                faixa.mute = True
            o.animation_data.action = bpy.data.actions[acao]
            if o.animation_data.action.slots:
                o.animation_data.action_slot = o.animation_data.action.slots[0]
    bpy.context.scene.frame_set(quadro_)
    bpy.context.view_layer.update()
    if carga:
        b = osso.pose.bones["carga"]
        lugar = osso.matrix_world @ b.matrix @ b.bone.matrix_local.inverted()
        carga.matrix_world = lugar
        for o in abrir("shoiko"):
            if o.type == "MESH":
                o.matrix_world = lugar
                o.hide_render = o.name.split(".")[0] != "Shoiko"


def jardim(relva, mat, lugares, s=.9):
    """Uma planta por bloco."""
    m = h.nova()
    for k, (nome, x, y) in enumerate(lugares):
        bloco_vivo(relva, mat, x, y, k * 5 + 2)
        base = len(m.pontos)
        FLORES[nome](m, 0, 0, s, k * 1.3)
        girar(m, base, Matrix.Identity(3), (x, y, 0))
    m.pronta("Flores", mat)


def enxame(mat, lugares):
    sorte = random.Random(8)
    for k, onde in enumerate(lugares):
        abelha(mat, onde, .72, sorte.uniform(0, 6.28), sorte.choice((.2, .6, .9)), k % 3 == 0)


def fotografar(saida, qual):
    mat = a.como_no_jogo(a.material("Horta", h.pintar(), True), True)
    relva = a.como_no_jogo(a.material("Relva", pintar_relva(), True))
    casca = a.como_no_jogo(a.material("Arvore", a.pintar(), True), True)
    if qual == "natural":
        a.arvore("media", 0, casca).location = (-2.9, .9, 0)
        m = a.Malha()
        m.tubo((-2.75, .75, 1.5), (-1.95, -.05, 1.86), .1, .055, 9, (a.coluna("media"), a.CASCA), tampa=True)
        m.pronta("Galho", casca)
        m = h.nova()
        colmeia_natural(m, (-2.06, .06, .78), .15, 1, True)
        colmeia_natural(m, (.75, .1, 0), -.12, no_chao=True)
        m.pronta("Naturais", mat)
        jardim(relva, mat, (("margarida", -.25, -1), ("lavanda", -.25, 1), ("girassol", 1.75, 1), ("papoula", 2.75, 0), ("tulipa", 1.75, -1), ("margarida", 2.75, 1), ("tulipa", -.25, 0)))
        enxame(mat, ((-1.75, -.5, 1.2), (-2.5, -.4, 1.0), (-1.5, -.2, 1.65), (.4, -.5, .75), (1.2, -.5, .5), (.95, -.4, 1.1), (-.3, -.5, .62), (1.8, -.3, .75), (.0, .1, 1.0), (2.0, .1, 1.05)))
        gelmo((3.65, .1, 0), math.pi - .3)
        de, alvo, lente, tela = V((.3, -9.2, 3.7)), V((.3, 0, 1.0)), 43, (1700, 980)
    elif qual == "transporte":
        m = h.nova()
        colmeia_natural(m, (0, 0, 0), math.pi + .1, BLOCO, cordas=(.2, .6))
        girar(m, 0, Matrix.Identity(3), (0, -.74, .47))
        gelmo((-1.55, 0, 0), -1.15, "andar_mochila", 8, m.pronta("NasCostas", mat))
        colmeia_de_tronco((1.75, .15, 0), casca, mat)
        jardim(relva, mat, (("girassol", .75, .15), ("margarida", .75, -.85), ("tulipa", 2.75, -.85), ("papoula", 2.75, .15), ("lavanda", 1.75, 1.15)))
        enxame(mat, ((-1.9, -.6, 1.75), (-2.3, -.3, 1.3), (-1.0, -.6, 1.6), (1.4, -.5, .7), (2.15, -.5, .45), (1.7, -.5, 1.15), (2.7, -.3, .75), (.85, -.4, .65)))
        de, alvo, lente, tela = V((.35, -8.2, 3.3)), V((.35, 0, .72)), 45, (1700, 860)
    else:
        jardim(relva, mat, [(nome, (k % 5 - 2) * 1.2, -.75 if k > 4 else .85) for k, nome in enumerate(FLORES)], 1.0)
        de, alvo, lente, tela = V((0, -7.4, 4.7)), V((0, 0, .32)), 47, (1700, 900)
    a.estudio()
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    bpy.context.scene.collection.objects.link(camera)
    bpy.context.scene.camera, camera.data.lens, camera.location = camera, lente, de
    camera.rotation_euler = (alvo - de).to_track_quat("-Z", "Y").to_euler()
    a.revelar(saida, *tela)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fotografar(os.path.abspath(args[1]), args[2])
