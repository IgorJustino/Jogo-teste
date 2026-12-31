"""Favos, potes de mel, flecha de mel e a planta que dá cristal depois de polinizada. Modelos originais; só fotos, por enquanto.

blender --background --factory-startup --python ferramentas/mel.py -- foto saida.png mel|cristal|cores|frutos
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Matrix, Vector as V

import arvores as a
import colmeia as c
import decoracao as d
import horta as h

P = d.PIXEL
MEL = ("a8540a", "d97f12", "f3a526", "ffd063")
PANO = ("a8926a", "c9b387", "ddc99e", "efe0bd")
CORDA = ("7b6236", "a88a50", "cbb074", "dcc690")
# Cada cristal: quatro tons, quantos lados e quanto é gordo. A forma também muda, para quem não distingue as cores.
CRISTAIS = {
    "ciano": (("1b8fa3", "35c2cf", "7be9ea", "d8ffff"), 6, 1.0), "verde": (("146b34", "2aa84f", "6fdd7c", "dcffd8"), 8, 1.35),
    "amarelo": (("9c9410", "dcd61c", "f8f75c", "ffffdc"), 4, 1.2), "vermelho": (("7a0f1c", "c4202e", "f25a58", "ffd0c4"), 5, .95),
    "branco": (("8f9aa8", "c4ced8", "edf3f7", "ffffff"), 6, .72), "preto": (("08070c", "1c1826", "3d3452", "a493cc"), 5, 1.15),
    "cinza": (("3a3f46", "626a73", "8b949d", "cdd4d9"), 4, 1.6),
}


def favo(m, onde, lado, celulas, fundo, cheias, giro):
    """Um pedaço de favo com células de verdade. celulas: (coluna, linha). cheias: quantas têm mel; as outras mostram o fundo."""
    inicio, cera = len(m.pontos), [c.cor(x) for x in ("a86a1c", "d99a35", "efbf5e", "f8d88c")]
    todas = set(celulas)
    centro = lambda i, k: V((lado * math.sqrt(3) * (i + (k % 2) / 2), lado * 1.5 * k, 0))
    canto = lambda r, j: V((r * math.cos(math.pi / 6 + j * math.pi / 3), r * math.sin(math.pi / 6 + j * math.pi / 3), 0))
    for n, (i, k) in enumerate(celulas):
        o, dentro, mel = centro(i, k), lado * .74, n < cheias
        nivel = fundo * (.86 if mel else .3)
        for j in range(6):
            p, q, r, s = o + canto(lado, j), o + canto(lado, j + 1), o + canto(dentro, j), o + canto(dentro, j + 1)
            z = lambda v, alto: v + V((0, 0, alto))
            fora = (canto(1, j) + canto(1, j + 1)).normalized()
            c.liso(m, [z(p, fundo), z(q, fundo), z(s, fundo * 1.04), z(r, fundo * 1.04)], [fora * .4 + V((0, 0, 1))] * 4, cera[2 + (n + j) % 2])
            c.liso(m, [z(r, fundo * 1.04), z(s, fundo * 1.04), z(s, nivel), z(r, nivel)], [-fora] * 4, cera[1])
            c.liso(m, [p, q, z(q, fundo), z(p, fundo)], [fora] * 4, cera[(n + j) % 2])
        if mel:  # O mel fica um pouco estufado, com um brilho no canto.
            for j in range(6):
                c.liso(m, [o + V((0, 0, nivel + lado * .12)), o + canto(dentro, j) + V((0, 0, nivel)), o + canto(dentro, j + 1) + V((0, 0, nivel))], [(0, 0, 1), canto(.5, j) + V((0, 0, 1)), canto(.5, j + 1) + V((0, 0, 1))],
                       [c.cor(MEL[3]), c.cor(MEL[1 + (j in (1, 2))]), c.cor(MEL[1 + (j in (0, 1))])])
        else:
            c.liso(m, [o + canto(dentro, j) + V((0, 0, nivel)) for j in range(6)], [(0, 0, 1)] * 6, c.cor("7a4712"))
        c.liso(m, [o + canto(lado, 5 - j) for j in range(6)], [(0, 0, -1)] * 6, cera[0])
    c.girar(m, inicio, giro, onde)


INTEIRO = [(0, 0), (1, 0), (-1, 0), (0, 1), (-1, 1), (0, -1), (-1, -1), (1, 1), (0, 2), (1, 2), (1, -1), (-1, 2)]


def pote(m, onde, estado, giro=0.0):
    """estado: vazio, mel (aberto e cheio) ou tampado. Cerca de um terço de bloco."""
    inicio = len(m.pontos)
    def selo(lado, i, k, n, alto):
        """Um hexágono claro na barriga."""
        if lado > 3:
            return None
        x, y = abs(i - (n - 1) / 2), abs(k - (alto - 1) / 2)
        largo = 3 if y < 2 else 2 if y < 3 else 1 if y < 4 else -1
        return None if x > largo else ("d99a6c" if largo - x < 1 else MEL[2] if estado != "vazio" else "e8c08e")
    for largo, alto, z in ((7, 1, .5), (9, 1, 1.5), (11, 7, 5.5), (9, 1, 9.5), (7, 1, 10.5)):
        d.blocos(m, (0, 0, z * P), (largo, largo, alto), d.BARRO, int(z * 2) + 3, 0, selo if alto == 7 else None)
        if alto > 1:  # As quinas quebradas: a barriga parece redonda.
            for s in (-1, 1):
                d.blocos(m, (0, s * 5.75 * P, z * P), (8, .5, alto - 2), d.BARRO, 7, 0, None if s > 0 else lambda l, i, k, n, t: selo(3, i, k, n, t) if l == 3 else None)
                d.blocos(m, (s * 5.75 * P, 0, z * P), (.5, 8, alto - 2), d.BARRO, 8)
    for s in (-1, 1):
        d.blocos(m, (0, s * 4 * P, 12 * P), (9, 1.6, 2), d.BARRO, 4)
        d.blocos(m, (s * 4 * P, 0, 12 * P), (1.6, 7, 2), d.BARRO, 5)
    if estado == "vazio":
        d.blocos(m, (0, 0, 11.1 * P), (7, 7, .3), ("2a140c", "2a140c", "331a10", "3d2114"), 2)
    else:
        def topo(lado, i, k, n, alto):
            return MEL[3] if (i, k) in ((1, 5), (2, 5), (1, 4)) else MEL[2 if (i * 3 + k * 5) % 7 else 1]
        d.blocos(m, (0, 0, 12.1 * P), (7, 7, 1.4), MEL, 2, 0, topo)
    if estado == "mel":
        # O mel passa da beira num lençol só, que termina em pontas de alturas diferentes.
        d.blocos(m, (-1 * P, -4.3 * P, 13.2 * P), (6, 2.6, .8), MEL[1:] + MEL[3:], 3)
        for x, desce in ((-3.5, 3), (-2.5, 6), (-1.5, 7), (-.5, 4), (.5, 2), (1.5, 4)):
            baixo = min(desce, 3)
            d.blocos(m, (x * P, -5.2 * P, (13.6 - baixo / 2) * P), (1, .9, baixo), MEL, 2)
            if desce > 3:  # Passa pelo pescoço e encosta na barriga.
                d.blocos(m, (x * P, -5.8 * P, (13.6 - desce / 2 - 1.2) * P), (1, 1.1, desce - 2.2), MEL, 3)
        d.blocos(m, (-1.5 * P, -5.9 * P, 6.2 * P), (1, 1.4, 1.4), MEL[1:] + MEL[3:], 4)
    if estado == "tampado":
        d.blocos(m, (0, 0, 14 * P), (10.4, 10.4, 1.4), PANO, 3)
        d.blocos(m, (0, 0, 15 * P), (7, 7, .8), PANO, 4)
        d.blocos(m, (0, 0, 11.2 * P), (9.6, 9.6, 1.1), CORDA, 5)
        for x, y, largo, fundo in ((-3.6, -5, 3, 1), (2.2, -5, 4, 1), (5, -1, 1, 4), (-5, 2, 1, 4)):
            d.blocos(m, (x * P, y * P, 12.6 * P), (largo, fundo, 2.2), PANO, int(x + 9))
        d.blocos(m, (1 * P, -5.3 * P, 9.6 * P), (1, 1, 3), CORDA, 6)
        d.blocos(m, (2.6 * P, -5.3 * P, 10 * P), (1, 1, 2), CORDA, 6)
    c.girar(m, inicio, c.em_volta(giro), onde)


def flecha_de_mel(mat, onde, giro, s=1.0):
    """A flecha de pedra do jogo com um torrão de mel atrás da ponta."""
    partes = [o for o in c.abrir("arqueiro") if o.type == "MESH"]
    for o in partes:
        o.hide_render = o.name.split(".")[0] != "Flecha"
    flecha = next(o for o in partes if not o.hide_render)
    m = h.nova()
    h.macio(m, (0, .56, 0), (.027, .055, .027), MEL[:3], 3, 6, macio=2.3)
    h.macio(m, (.004, .515, 0), (.02, .06, .02), MEL[1:], 4, 5, macio=2.2)
    h.macio(m, (0, .55, -.03), (.011, .013, .022), MEL[1:], 5, 4, macio=2.2)
    bola = m.pronta("MelDaFlecha", mat)
    for o in (flecha, bola):
        o.matrix_world = Matrix.Translation(onde) @ giro.to_4x4() @ Matrix.Scale(s, 4)


# ---- A planta de cristal ----

def cristal(m, onde, alto, raio, eixo=(0, 0, 1), tipo="ciano"):
    """Um cristal de pontas: base estreita, corpo facetado e ponta fora do centro."""
    tons, lados, gordo = CRISTAIS[tipo]
    raio *= gordo
    giro = V(eixo).normalized().to_track_quat("Z", "Y").to_matrix()
    anel = lambda r, z: [V(onde) + giro @ V((math.cos(t) * r, math.sin(t) * r, z)) for t in (j * math.tau / lados for j in range(lados))]
    a0, a1, ponta, pe = anel(raio * .75, 0), anel(raio, alto * .62), V(onde) + giro @ V((raio * .2, 0, alto)), V(onde) - giro @ V((0, 0, alto * .12))
    for j in range(lados):
        k = (j + 1) % lados
        n = giro @ V((math.cos((j + .5) * math.tau / lados), math.sin((j + .5) * math.tau / lados), .1))
        claro = c.cor(tons[(1, 2, 1, 0, 1, 3)[j % 6]])
        c.liso(m, [a0[j], a0[k], a1[k], a1[j]], [n] * 4, [c.cor(tons[0])] * 2 + [claro] * 2)
        c.liso(m, [a1[j], a1[k], ponta], [n + giro @ V((0, 0, .8))] * 3, [claro, claro, c.cor(tons[3])])
        c.liso(m, [pe, a0[k], a0[j]], [n - giro @ V((0, 0, 1))] * 3, c.cor(tons[0]))


RETO = Matrix.Identity(3)


def para(eixo):
    return V(eixo).normalized().to_track_quat("Z", "Y").to_matrix()


def miolo(m, topo, g, r=.02, cores=("d18a12", "f4b81f", "ffd95a")):
    base = len(m.pontos)
    for j in range(5):
        h.macio(m, (math.cos(j * 1.26) * r, math.sin(j * 1.26) * r, r * 2.2), (r * .45, r * .45, r * .8), cores, j, 2)
    c.girar(m, base, g, topo)


def corola(m, topo, g, quantas, comprido, largo, sobe, abre, tons, forma=.6, volta=0.0):
    for j in range(quantas):
        c.petala(m, topo, g, volta + j * math.tau / quantas, comprido, largo, sobe, abre, tons, forma, .012)


def drusa(luz, topo, g, tipo, tam, em_volta=3):
    """Um cristal grande com outros menores inclinados em volta."""
    cristal(luz, V(topo) + g @ V((0, 0, .015)), tam, tam * .2, g @ V((0, 0, 1)), tipo)
    for j in range(em_volta):
        t = j * math.tau / em_volta + .5
        d = V((math.cos(t), math.sin(t), 0))
        cristal(luz, V(topo) + g @ (d * tam * .13 + V((0, 0, .015))), tam * (.62 + .08 * (j % 2)), tam * .13, g @ (d * .45 + V((0, 0, 1))), tipo)


def botao(m, topo, g, r, cores=("4a7040", "6f9a5c", "a4c48a")):
    """O fruto ainda fechado, depois da visita das abelhas."""
    base = len(m.pontos)
    h.macio(m, (0, 0, r), (r, r, r * 1.25), cores, 3, 5)
    c.girar(m, base, g, topo)


def de_lotus(m, luz, fase, tipo):
    """Ciano: três hastes, cada uma com uma taça de pétalas."""
    c.folhas(m, (0, 0, 0), 7, .3, .1, .4, .75)
    for k, (dx, dy, alto) in enumerate(((0, .04, .62), (-.17, -.06, .43), (.18, -.04, .48))):
        topo = V((dx, dy, alto))
        c.haste(m, (dx * .25, 0, 0), topo, .015)
        for z in (.45, .7):
            c.petala(m, V((0, 0, 0)).lerp(topo, z), RETO, k * 2 + z * 9, .13, .06, .7, -.4, ("2f6a22", "69ad3e"), .45)
        if fase == 0:
            g = c.olhando(.5, dx * 1.5)
            corola(m, topo, g, 6, .15, .085, .55, .1, ("5fb7c4", "eefcff"))
            corola(m, topo + g @ V((0, 0, .012)), g, 6, .085, .05, .9, .5, ("8fa6e0", "dfe6ff"), .6, .5)
            miolo(m, topo, g)
        else:
            corola(m, topo, RETO, 5, .16, .1, .15, 1.55, ("3f5a48", "8fb08c"), .5)
            if fase == 1:
                botao(m, topo, RETO, .055)
            else:
                drusa(luz, topo, RETO, tipo, .19)


def de_suculenta(m, luz, fase, tipo):
    """Verde: uma roseta gorda rente ao chão, que abre no meio e mostra uma drusa grande."""
    for volta, (n, comprido, largo, sobe, abre) in enumerate(((9, .4, .17, .15, .5), (8, .32, .16, .5, .85), (6, .23, .13, .9, 1.25 if fase < 2 else .95))):
        for j in range(n):
            t = j * math.tau / n + volta * .37
            c.petala(m, (0, 0, .02 + .025 * volta), RETO, t, comprido, largo, sobe, abre, (("2c6b4a", "8fcf9a"), ("357a54", "a4dda4"), ("45906a", "bceab0"))[volta], .62, .02, .4)
            d = V((math.cos(t), math.sin(t), 0))
            if volta < 2:  # O espinho na ponta de cada folha.
                r = comprido * (.93 if volta == 0 else .8)
                h.macio(m, d * r + V((0, 0, .02 + .025 * volta + comprido * (.3 if volta == 0 else .58))), (.009, .009, .016), ("a05a7a", "c878a0", "e8a8c4"), j, 2)
    if fase == 0:
        c.haste(m, (0, 0, .05), (.01, 0, .34), .02)
        g = c.olhando(.45, 0)
        corola(m, V((.01, 0, .34)), g, 12, .19, .055, .35, .05, ("8fce5a", "f2ffd0"), .65)
        corola(m, V((.01, 0, .345)), g, 9, .11, .045, .85, .5, ("b4e07a", "ffffe4"), .6, .2)
        miolo(m, V((.01, 0, .34)), g, .026)
    elif fase == 1:
        botao(m, V((0, 0, .1)), RETO, .11)
    else:
        drusa(luz, V((0, 0, .1)), RETO, tipo, .4, 6)


def de_espiga(m, luz, fase, tipo):
    """Amarela: uma espiga alta, com flores em volta da haste do meio até a ponta."""
    for j in range(8):
        c.petala(m, (0, 0, .01), RETO, j * 2.4, .4 - .015 * j, .06, 1.25, .55, ("4c7a24", "9cc24a"), .4, .02, .3)
    c.haste(m, (0, 0, 0), (.02, 0, .95), .02)
    n = 17
    for j in range(n):
        q = j / (n - 1)
        t, z = j * 2.39996, .36 + .56 * q
        d = V((math.cos(t), math.sin(t), .35 + .9 * q ** 2))
        onde, g, s = V((.02 * z, 0, z)) + V((d.x, d.y, 0)) * .02, para(d), 1 - .55 * q
        if fase == 0:
            corola(m, onde, g, 5, .1 * s, .065 * s, 1.0, .3, ("d8c020", "fffbb0"), .62)
            h.macio(m, onde + g @ V((0, 0, .03 * s)), (.013 * s,) * 3, ("a86a12", "d8931e", "f0b840"), j, 2)
        else:
            corola(m, onde, g, 3, .06 * s, .045 * s, .4, .9, ("5a7a2c", "a8c456"), .5)
            if fase == 1:
                botao(m, onde, g, .028 * s)
            else:
                cristal(luz, onde + g @ V((0, 0, .01)), .15 * s + .03, .028 * s + .006, d, tipo)
    if fase == 2:
        cristal(luz, (.02, 0, .93), .16, .026, (0, 0, 1), tipo)


def de_brinco(m, luz, fase, tipo):
    """Vermelha: ramos arqueados e espinhentos, com tudo pendurado para baixo."""
    for k, (volta, alto, longe) in enumerate(((.15, .78, .36), (2.35, .68, .36), (4.1, .62, .33), (5.2, .84, .2))):
        d, p = V((math.cos(volta), math.sin(volta) * .8, 0)), V((0, 0, 0))
        curva = [V((0, 0, 0)) * (1 - q) ** 2 + (V((0, 0, alto * 1.25)) + d * longe * .25) * 2 * q * (1 - q) + (d * longe + V((0, 0, alto * .66))) * q * q for q in (j / 10 for j in range(11))]
        for j, (p, q) in enumerate(zip(curva, curva[1:])):
            h.m_tubo(m, p, q, .015 - .0008 * j, c.cor("6b3a32"), 6)
            if j % 2:  # Espinhos e folhas avermelhadas.
                h.m_tubo(m, p, p + V((d.y, -d.x, .4)) * .035, .005, c.cor("9a5a48"), 4)
                for lado in (-1, 1):
                    c.petala(m, p, RETO, volta + lado * 1.2, .13, .07, .4, -.5, ("5a2a30", ("a04a48", "7a8a3e")[j % 4 == 1]), .5)
        for j in (7, 10):
            pe = curva[j] - V((0, 0, .06))
            h.m_tubo(m, pe, curva[j], .005, c.cor("6b3a32"), 4)
            g = para((d.x * .1, d.y * .1, -1))
            if fase == 0:
                corola(m, pe, g, 5, .11, .05, .35, -.5, ("a01828", "f04850"), .5)
                corola(m, pe, g, 5, .1, .07, 1.35, 1.1, ("f08a9a", "ffe4e8"), .6, .6)
                for x in (-.012, 0, .012):
                    h.m_tubo(m, pe, pe + V((x, 0, -.15)), .003, c.cor("f4c0c8"), 4)
            else:
                corola(m, pe, g, 4, .075, .055, .5, 1.1, ("5a2a30", "a85a50"), .5)
                if fase == 1:
                    botao(m, pe, g, .038, ("6a4a3a", "8f7a4e", "b4a870"))
                else:
                    cristal(luz, pe + V((0, 0, -.01)), .22 if j == 7 else .17, .038 if j == 7 else .031, (d.x * .1, d.y * .1, -1), tipo)


def de_globo(m, luz, fase, tipo):
    """Branca: uma haste só, com um globo que vira uma estrela de agulhas."""
    for j in range(5):
        c.petala(m, (0, 0, .01), RETO, j * math.tau / 5 + .5, .4, .11, .95, -.35, ("4a7a68", "a8cdb8"), .5, .02, .3)
    centro = V((.02, 0, .72))
    c.haste(m, (0, 0, 0), centro, .017)
    n = 46 if fase == 0 else 30
    for j in range(n):
        z = 1 - 1.9 * (j + .5) / n
        t, chato = j * 2.39996, math.sqrt(max(0, 1 - z * z))
        d = V((math.cos(t) * chato, math.sin(t) * chato, z))
        if fase == 0:
            h.m_tubo(m, centro, centro + d * .145, .003, c.cor("a8c4a0"), 4)
            corola(m, centro + d * .14, para(d), 5, .042, .026, .5, .1, ("d4d8ea", "ffffff"), .6)
        elif fase == 2:
            cristal(luz, centro + d * .035, .2 if j % 3 else .26, .021, d, tipo)
    if fase == 0:
        h.macio(m, centro, (.05,) * 3, ("9ab48c", "c0d4b0", "e4eeda"), 2, 4)
    elif fase == 1:
        botao(m, centro - V((0, 0, .11)), RETO, .11, ("7a9a88", "a4c0ac", "d4e4d4"))


def de_garra(m, luz, fase, tipo):
    """Preta: um caule torto e escuro, com pétalas em garra em volta de um cristal só."""
    pontos = [V(p) for p in ((0, 0, 0), (.06, .01, .1), (.0, .02, .2), (-.07, .01, .3), (-.02, 0, .4), (0, 0, .47))]
    for k, (p, q) in enumerate(zip(pontos, pontos[1:])):
        h.m_tubo(m, p, q + (q - p) * .08, .034 - .003 * k, c.cor("2e2430"), 7)
        for lado in (-1, 1):
            h.m_tubo(m, q, q + V((lado * .06, -.02, .035)), .007, c.cor("574560"), 4)
    for j in range(5):  # Raízes à mostra e folhas roxas, caídas.
        t = j * math.tau / 5 + .3
        d = V((math.cos(t), math.sin(t), 0))
        h.m_tubo(m, V((0, 0, .05)), d * .2 + V((0, 0, .0)), .018, c.cor("2e2430"), 6)
        c.petala(m, pontos[1 + j % 3], RETO, t + .4, .25, .1, .7, -.9, ("1e1a26", "5e4478"), .45)
    topo = pontos[-1]
    if fase == 0:
        g = c.olhando(.55, 0)
        corola(m, topo, g, 6, .25, .085, .7, -.75, ("1a1420", "5a3a7a"), .4)
        corola(m, topo, g, 5, .13, .06, 1.0, .5, ("4a2a6a", "b48ae0"), .5, .4)
        miolo(m, topo, g, .024, ("8a3cc0", "c47af0", "f0c8ff"))
    else:
        if fase == 1:
            botao(m, topo, RETO, .085, ("241c2c", "3e3050", "6a5488"))
        corola(m, topo, RETO, 6, .34, .085, -.1, 2.1, ("1a1420", "6a4a8e"), .4)
        if fase == 2:
            drusa(luz, topo, RETO, tipo, .36, 2)


def de_pedra(m, luz, fase, tipo):
    """Cinza: parece um punhado de seixos partidos ao meio; a flor e o cristal saem da fenda."""
    marca = 0
    for k, (x, y, r, giro) in enumerate(((0, .05, .17, .2), (-.26, -.07, .125, -.5), (.25, -.05, .135, .8), (.03, -.24, .1, -.2), (-.15, .24, .09, 1.0), (.24, .23, .085, .3))):
        base = len(m.pontos)
        for lado in (-1, 1):
            h.macio(m, (lado * r * .56, 0, r * .62), (r * .5, r * .95, r * .66), (("5f625c", "85887e", "aeb0a2"), ("6b6660", "918a80", "b8b0a2"))[k % 2], k * 2 + lado, 6, macio=2.6)
            for j in range(5 if k < 3 else 0):  # As pintas do topo, que imitam pedra.
                t = j * 2.4 + k
                h.macio(m, (lado * r * (.56 + .22 * math.cos(t)), r * .45 * math.sin(t), r * 1.24), (r * .075, r * .075, r * .05), ("4a5a4e", "5e7060", "76886e"), j, 2)
        topo = V((0, 0, r * .75))
        if fase == 0 and k < 3:
            corola(m, topo + V((0, 0, r * .5)), c.olhando(.3, 0), 16, r * 1.0, r * .2, .5, -.1, ("c8ccd4", "f4f2ea"), .7)
            miolo(m, topo + V((0, 0, r * .5)), c.olhando(.3, 0), r * .15)
        elif fase == 1 and k < 3:
            botao(m, topo, RETO, r * .32)
        elif fase == 2:
            for j, y_ in enumerate((-.45, 0, .45) if k < 3 else (0,)):
                cristal(luz, topo + V((0, y_ * r, -r * .1)), r * (1.75 if y_ == 0 else 1.25), r * .17, ((j - 1) * .12 * (k < 3), y_ * .5, 1), tipo)
        volta = c.em_volta(giro)
        c.girar(m, base, volta, (x, y, 0))
        if fase == 2:
            for p in range(marca, len(luz.pontos)):
                luz.pontos[p] = V((x, y, 0)) + volta @ luz.pontos[p]
                luz.normais[p] = volta @ luz.normais[p]
        marca = len(luz.pontos)


PLANTAS = {"ciano": de_lotus, "verde": de_suculenta, "amarelo": de_espiga, "vermelho": de_brinco, "branco": de_globo, "preto": de_garra, "cinza": de_pedra}


def cristaleira(m, luz, x, y, fase, tipo="ciano"):
    """fase 0: em flor. 1: polinizada, com o fruto fechado. 2: madura, com o cristal à vista."""
    planta, brilho = h.nova(), h.nova()
    PLANTAS[tipo](planta, brilho, fase, tipo)
    for de, ate in ((planta, m), (brilho, luz)):
        n = len(ate.pontos)
        ate.pontos += [p + V((x, y, 0)) for p in de.pontos]
        ate.faces += [range(f.start + n, f.stop + n) for f in de.faces]
        ate.uvs += de.uvs
        ate.normais += de.normais
        ate.tons += de.tons


# ---- Fotos ----

def fotografar(saida, qual):
    mat = a.como_no_jogo(a.material("Horta", h.pintar(), True), True)
    m = h.nova()
    if qual == "mel":
        for k in range(5):
            d.blocos(m, (0, -.3 + k * .19, .47), (92, 5.9, 2), d.MADEIRA, 20 + k)
        for x in (-1.25, 1.25):
            for y in (-.25, .4):
                d.blocos(m, (x, y, .22), (3, 3, 14), d.MADEIRA, 7)
        z = .47 + P
        favo(m, (-1.05, .06, z + .15), .062, INTEIRO, .075, 12, c.em_volta(.2) @ Matrix.Rotation(1.05, 3, "X"))
        favo(m, (-.63, -.2, z), .062, [(0, 0), (1, 0), (0, 1), (-1, 1), (1, 1)], .075, 3, c.em_volta(.5))
        for estado, x in (("vazio", -.15), ("mel", .37), ("tampado", .89)):
            pote(m, (x, .12, z), estado, -.12)
        m.pronta("Mesa", mat)
        flecha_de_mel(mat, (.62, -.36, z + .052), Matrix.Rotation(1.5, 3, "Z"), 1)
        c.gelmo((2.3, .45, 0), math.pi - .4)
        for onde in ((-1.35, -.2, 1.0), (.15, -.2, 1.12), (-.45, .1, .95)):
            c.abelha(mat, onde, .72, onde[0] * 5)
        de, alvo, lente, tela = (.5, -5.2, 2.75), (.5, 0, .68), 43, (1700, 900)
    elif qual in ("cores", "frutos"):
        relva, brilho, luz = a.como_no_jogo(a.material("Relva", c.pintar_relva(), True)), d.de_brilho(.4), h.nova()
        for k, tipo in enumerate(CRISTAIS):
            x = (k - 3) * 1.22
            for fase, y in (((0, 1.55), (2, -.2)) if qual == "cores" else ((1, -.2),)):
                c.bloco_vivo(relva, mat, x, y, k * 5 + fase)
                cristaleira(m, luz, x, y, fase, tipo)
            if qual == "frutos":
                continue
            cristal(luz, (x - .16, -1.0, .07), .36, .07, (.85, .3, .25), tipo)
            cristal(luz, (x + .12, -1.25, .05), .2, .045, (-.8, .5, .3), tipo)
        m.pronta("Plantas", mat); luz.pronta("Cristais", brilho)
        for onde, giro, polen in (((-4.2, 1.2, .85), .4, False), ((-.72, 1.2, 1.0), 2.6, True), ((1.8, 1.2, 1.05), 1.0, True)):
            c.abelha(mat, onde, .72, giro, .55, polen)
        de, alvo, lente, tela = (0, -9.3, 6.3), (0, .3, .2), 43, (2000, 900 if qual == "cores" else 620)
    else:
        relva, brilho, luz = a.como_no_jogo(a.material("Relva", c.pintar_relva(), True)), d.de_brilho(.5), h.nova()
        for fase in range(3):
            x = (fase - 1.75) * 1.15
            c.bloco_vivo(relva, mat, x, 0, fase * 5 + 2)
            cristaleira(m, luz, x, 0, fase)
        # O fruto aberto e a lasca, ampliados.
        base = len(m.pontos), len(luz.pontos)
        for k in range(5):
            c.petala(m, (0, 0, .03), Matrix.Identity(3), k * math.tau / 5 + .3, .3, .2, -.1, 1.0, ("3f5a48", "9dbb94"), .55, .04, .3)
        for ex, ey, tam in ((0, 0, .36), (.35, .1, .25), (-.35, .2, .23), (.05, -.4, .24), (-.15, .5, .2)):
            cristal(luz, V((ex * .16, ey * .16, .04)), tam, tam * .19, (ex, ey, 1))
        c.girar(m, base[0], Matrix.Identity(3), (1.35, 0, 0)); c.girar(luz, base[1], Matrix.Identity(3), (1.35, 0, 0))
        cristal(luz, (2.0, -.12, .07), .36, .07, (.85, .3, .25))
        cristal(luz, (2.2, -.38, .05), .2, .045, (-.8, .5, .3))
        m.pronta("Plantas", mat); luz.pronta("Cristais", brilho)
        for onde, giro, polen in (((-2.3, -.3, .82), .4, False), ((-1.55, -.35, .72), 2.6, True), ((-1.2, -.2, 1.0), 1.0, True)):
            c.abelha(mat, onde, .72, giro, .55, polen)
        de, alvo, lente, tela = (0, -5.6, 2.8), (0, 0, .4), 42, (1700, 760)
    a.estudio()
    d.enquadrar(de, alvo, lente)
    a.revelar(saida, *tela)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fotografar(os.path.abspath(args[1]), args[2])
