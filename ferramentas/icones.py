"""Ícones da interface em cubinhos 3D, com textura própria pintada cubinho a cubinho.

blender --background --factory-startup --python ferramentas/icones.py -- mods/base/interface/icones [parte/total | nome,nome]

Itens, formas e postos saem com o nome do id do mod: "base:tora" procura tora.png, a forma "base:duplo" procura forma_duplo.png
e o posto "base:serraria" procura posto_serraria.png.
"""
import math
import os
import random
import sys
import zlib

import bpy
from mathutils import Matrix, Vector

PED = "8b7f6d a09380 b3a690 c3b7a0 d4c9b4".split()
PEDRINHA = "77736c 8d8981 a19d94 b6b2a8 cac6bb".split()
MAD = "7a4c2a 915d35 a66e41 b98050 cb9665".split()
CLARA = "a37840 b98d50 cda263 deb878 ecca8f".split()
ESC = "35211a 452c20 573a29 694833".split()
CASCA = "432c1f 553a28 684932 7b583c".split()
FER = "4f565e 69717a 848d96 a3acb4 c9d1d7".split()
COB = "8c4324 ab5730 c86f42 e08c5c f3b28b".split()
EST = "565c6e 7a8296 9ca5b8 bcc4d2 e4e9f2".split()
BRO = "7a4a14 a86a1e d0912f eab550 ffe19a".split()
VERDEGRIS = "2c6d5b 3b8c74 55ab90 82cdb3".split()
FERRUGEM = "7c3820 9a4a2a b86038 d27f51".split()
FOLHA = "2f5c22 3f762b 529035 6cab42 8cc658".split()
MUSGO = "56682a 6b7f33 82983f 9cb250".split()
PELE = "b5561f cc6728 e07c36 ee9450".split()
TERRA = "3e271a 50331f 64422a 785236".split()
SEM = "e0741a f28c22 ffa836 ffc75a".split()
ROXO = "3f2a66 5a3d8c 7453b0 9474cf".split()
VERM = "7d1f1f a02c28 c23c33 dd5a49".split()
TELHA = "3f4c59 505f6d 637382 7a8b99".split()
CIANO = "3fa9cc 63c8e6 92e2f7 c9f5ff".split()


def acaso(*k):
    return zlib.crc32(repr(k).encode()) / 4294967295


def tom(cores, v):
    return cores[max(0, min(len(cores) - 1, int(v * len(cores))))]


def mancha(cores, semente=0, claro=0.0):
    """Manchas de 3 por 2, com alguns cubinhos soltos: parece pintado à mão, não chiado."""
    return lambda x, y, z: tom(cores, .6 * acaso(semente, x // 3, y // 3, z // 2) + .4 * acaso(semente, x, y, z) + claro)


def veio(cores, eixo, semente=0, claro=0.0):
    """Riscos compridos ao longo de um eixo, como na madeira."""
    def cor(*q):
        outros = tuple(v for i, v in enumerate(q) if i != eixo)
        fase = int(acaso(semente, outros) * 7)
        return tom(cores, .45 * acaso(semente, outros, 1) + .55 * acaso(semente, outros, (q[eixo] + fase) // 5) + claro)
    return cor


def salpico(base, veia, quanto, semente=0):
    a, b = mancha(base, semente), mancha(veia, semente + 1, .15)
    return lambda x, y, z: b(x, y, z) if acaso(semente, 9, x // 2, y // 2, z // 2) < quanto else a(x, y, z)


class Parte:
    def __init__(self, m=None):
        self.d, self.m = {}, m or Matrix()

    def caixa(self, a, b, cor, brilho=0):
        for x in range(a[0], b[0]):
            for y in range(a[1], b[1]):
                for z in range(a[2], b[2]):
                    c = cor(x, y, z) if callable(cor) else cor
                    self.d[x, y, z] = (c, brilho)
        return self

    def bloco(self, a, b, cores, semente=0):
        """Pedra lavrada: miolo manchado, quina de cima clara e de baixo escura."""
        base = mancha(cores[1:4], semente)

        def cor(x, y, z):
            quinas = (z == b[2] - 1) + (y == a[1]) + (x == b[0] - 1)
            if quinas >= 2 and z == b[2] - 1:
                return cores[4]
            if z == a[2] or (quinas == 1 and (x == a[0] or y == b[1] - 1)) or (z < b[2] - 1 and (x == a[0] or y == b[1] - 1)):
                return cores[0]
            if quinas == 2:
                return cores[4]
            return base(x, y, z)
        return self.caixa(a, b, cor)

    def forma(self, a, b, dentro, cor, brilho=0):
        for x in range(a[0], b[0]):
            for y in range(a[1], b[1]):
                for z in range(a[2], b[2]):
                    if dentro(x + .5, y + .5, z + .5):
                        self.d[x, y, z] = (cor(x, y, z) if callable(cor) else cor, brilho)
        return self

    def tirar(self, dentro):
        self.d = {k: v for k, v in self.d.items() if not dentro(k[0] + .5, k[1] + .5, k[2] + .5)}
        return self

    def desenho(self, linhas, cores, fundo=(0, 2), brilho=()):
        """Desenho de letras, de cima para baixo, com espessura. cores: letra -> cor ou (cor, y0, y1)."""
        for j, linha in enumerate(linhas):
            for x, letra in enumerate(linha):
                if letra in " .":
                    continue
                c = cores[letra]
                cor, y0, y1 = c if isinstance(c, tuple) else (c, *fundo)
                for y in range(y0, y1):
                    z = len(linhas) - 1 - j
                    self.d[x, y, z] = (cor(x, y, z) if callable(cor) else cor, 1 if letra in brilho else 0)
        return self


def mov(x=0, y=0, z=0, rx=0, ry=0, rz=0, s=1.0):
    r = Matrix.Rotation(math.radians(rz), 4, "Z") @ Matrix.Rotation(math.radians(ry), 4, "Y") @ Matrix.Rotation(math.radians(rx), 4, "X")
    return Matrix.Translation((x, y, z)) @ r @ Matrix.Scale(s, 4)


def P(*a, **k):
    return Parte(mov(*a, **k))


ICONES = {}


def icone(giro=0):
    def guardar(f):
        ICONES[f.__name__] = (f, giro)
        return f
    return guardar


# ---- Materiais ----

def monte(texturas):
    dados, partes = random.Random(4), []
    lugares = [(-8, -8, 0, 8), (0, -9, 0, 7), (8, -8, 0, 8), (-9, 0, 0, 7), (0, 0, 0, 8), (9, 0, 0, 7), (-8, 8, 0, 8), (0, 9, 0, 7), (8, 8, 0, 8), (-4, -5, 5.5, 8), (5, -4, 5.5, 7), (-4, 4, 5.5, 7), (4, 4, 5.5, 8), (0, -1, 11, 8)]
    for i, (x, y, z, t) in enumerate(lugares):
        a = t + dados.choice((0, 1)), t + dados.choice((0, 1)), t - 1
        m = mov(x, y, z, dados.uniform(-9, 9), dados.uniform(-9, 9), dados.uniform(0, 90)) @ Matrix.Translation((-a[0] / 2, -a[1] / 2, 0))
        # Sem os cantos e as arestas, a pedrinha não parece um dado.
        partes.append(Parte(m).caixa((0, 0, 0), a, texturas[i % len(texturas)](i)).tirar(lambda u, v, w, a=a: (u in (.5, a[0] - .5)) + (v in (.5, a[1] - .5)) + (w in (.5, a[2] - .5)) >= 2))
    return partes


@icone()
def cascalho():
    return monte([lambda i: mancha(PEDRINHA, i, .05), lambda i: mancha(PEDRINHA, i, -.12)])


@icone()
def minerio_ferro():
    cinza = "4d4a4a 5e5b5a 726e6c 878380".split()
    return monte([lambda i: salpico(cinza, FERRUGEM, .25, i), lambda i: mancha(FER, i, .05), lambda i: salpico(cinza, FER[2:], .4, i)])


@icone()
def minerio_cobre():
    cinza = "555553 676765 7b7b78 90908c".split()
    return monte([lambda i: salpico(cinza, VERDEGRIS, .35, i), lambda i: mancha(COB, i), lambda i: salpico(cinza, COB, .2, i), lambda i: mancha(VERDEGRIS, i, .08)])


@icone()
def bloco():
    return p_duplo()


def tora_em(x, y, z, comprido=17, semente=0):
    casca, miolo = veio(CASCA, 0, semente), "8a5a2f b98548 d8aa66 e9c484".split()

    def cor(i, j, k):
        r = max(abs(j - 4), abs(k - 4), (abs(j - 4) + abs(k - 4)) * .72)
        if i in (0, comprido - 1) and r < 3.6:
            return miolo[1] if int(r) == 2 else miolo[3] if int(r) == 1 else miolo[2] if r > .5 else miolo[0]
        return casca(i, j, k)
    return P(x, y, z).forma((0, 0, 0), (comprido, 9, 9), lambda u, v, w: abs(v - 4.5) + abs(w - 4.5) < 6.3, cor)


@icone()
def lenha():
    return [tora_em(0, 0, 0, 18, 1), tora_em(0, 9, 0, 18, 2), tora_em(-1, 4.5, 8, 18, 3)]


def tabua_em(x, y, z, a, b, c, semente, eixo=0, cores=MAD):
    base = veio(cores[1:], eixo, semente, .02)
    dim = (a, b, c)

    def cor(i, j, k):
        q = (i, j, k)
        if q[eixo] in (0, dim[eixo] - 1):
            return cores[4] if (j + k + i) % 3 else cores[3]
        if k == 0 and c > 1:
            return cores[0]
        return base(i, j, k)
    return P(x, y, z).caixa((0, 0, 0), dim, cor)


@icone()
def tabua():
    return [tabua_em(0, 6 * i, 0, 20, 5, 2, i) for i in range(3)] + [tabua_em(1 + 7 * i, -1, 2, 5, 19, 2, 5 + i, 1, CLARA) for i in range(3)] + [tabua_em(0, 1 + 6 * i, 4, 20, 5, 2, 9 + i) for i in range(3)] + [tabua_em(1, 5, 6, 19, 5, 2, 14, 0, CLARA)]


def folha_grande(m, claro=0.0, s=1):
    p = Parte(m)
    larg = [.6, .6, 2, 3.2, 4.2, 4.9, 5.4, 5.6, 5.6, 5.3, 4.8, 4.2, 3.4, 2.5, 1.6, .7]
    for z, l in enumerate(larg):
        for x in range(-6, 7):
            if abs(x) > l:
                continue
            meio, veia = x == 0, abs(x) > 0 and (z - abs(x)) % 4 == 0 and abs(x) < l - 1
            cor = FOLHA[4] if meio else FOLHA[3] if veia else tom(FOLHA[1:3] if x < 0 else FOLHA[2:4], .3 + claro + .4 * acaso(s, x // 2, z // 3))
            fundo = abs(x) // 3
            for y in range(fundo - meio, fundo + 1):
                p.d[x, y, z] = (cor, 0)
    return p


@icone(40)
def fibra():
    laco = P().forma((-4, -3, 3), (4, 4, 6), lambda x, y, z: math.hypot(x, y - .5) < 3.6, lambda x, y, z: "c49a59" if (x + y + z) % 3 else "8a6532")
    f = [folha_grande(mov(x, y, 0, rx, 0, 0, s=t) @ Matrix.Rotation(math.radians(a), 4, "Y"), c, i) for i, (x, y, rx, a, t, c) in enumerate([(-1, 3, 6, -26, 1.2, -.2), (1, 3, 6, 26, 1.2, -.2), (0, 1, 0, 0, 1.35, 0), (-2, -2, -8, -40, .95, .1), (2, -2, -8, 40, .95, .1)])]
    return f + [laco]


@icone()
def corda():
    cores = "8a6532 a98044 c49a59 dbb473 ecca90".split()
    p = P()
    for k, (z, r) in enumerate([(0, 8.6), (3, 8.6), (6, 8.6), (9, 7.6)]):
        def cor(x, y, w, z=z, r=r):
            a = math.atan2(y - 9, x - 9)
            t = (int((a + 4) * 4.2) + w) % 3
            return cores[0] if w == z else cores[[2, 4, 3][t]]
        p.forma((0, 0, z), (18, 18, z + 3), lambda u, v, w, r=r, z=z: r - 4.2 < math.hypot(u - 9, v - 9) < r - (.9 if w < z + 1 or w > z + 2 else 0), cor)
    p.caixa((12, -2, 0), (15, 1, 2), lambda x, y, z: cores[2 + (x + y) % 3]).caixa((15, -3, 0), (20, -1, 2), lambda x, y, z: cores[2 + (x + y) % 3])
    return [p]


@icone()
def minerio_estanho():
    cinza = "4a4c56 5f616c 777a86 8f929d".split()
    return monte([lambda i: salpico(cinza, EST[2:], .4, i), lambda i: mancha(EST, i, .05), lambda i: salpico(cinza, EST[1:], .25, i)])


def barra(cores):
    def uma(x, y, z, s):
        base = mancha(cores[2:4], s)

        def cor(i, j, k):
            e = min(3, k) // 2
            if k == 5:
                return cores[4] if j == 2 or i == 2 or (4 <= i <= 8 and j == 4) else cores[3]
            return cores[4] if (i == e and k) else cores[1] if k == 0 else base(i // 2, j, k // 2)
        p = P(x, y, z)
        for k in range(6):
            e = k // 2
            p.caixa((e, e, k), (18 - e, 8 - e, k + 1), cor)
        return p
    return [uma(0, 0, 0, 1), uma(0, 9, 0, 2), uma(0, 4.5, 6, 3)]


@icone()
def barra_ferro():
    return barra(FER)


@icone()
def barra_cobre():
    return barra(COB)


@icone()
def barra_estanho():
    return barra(EST)


@icone()
def barra_bronze():
    return barra(BRO)


@icone(20)
def batata():
    pele = "6d5540 836850 997c60 ad9173".split()
    p = P().forma((0, 0, 0), (20, 14, 15), lambda x, y, z: ((x - 10) / 10) ** 2 + ((y - 7) / 7) ** 2 + ((z - 7.2) / 7.4) ** 2 < 1.02, mancha(pele, 3))
    dentro = lambda x, y, z: ((x - 10.5) / 6) ** 2 + ((z - 7.5) / 4.8) ** 2
    p.tirar(lambda x, y, z: y < 4 and dentro(x, y, z) < 1)
    for (x, y, z) in list(p.d):
        if y < 6 and dentro(x + .5, 0, z + .5) < 1:
            p.d[x, y, z] = (tom(ROXO, acaso(x, z)), 0)
    q = P()
    for x, z, a in [(6, 6, 3), (8, 5, 4), (8, 8, 5), (10, 6, 6), (11, 9, 4), (12, 5, 4), (13, 8, 5), (14, 6, 3)]:
        q.caixa((x, 5 - a + 1, z), (x + 2, 5, z + 2), lambda i, j, k, x=x: CIANO[(i + k + x) % 3 + (j < 3)], .55)
    return [p, q]


@icone(20)
def semente():
    def cor(x, y, z):
        a = (math.atan2(y - 6.5, x - 6.5) + math.pi) / math.tau * 8
        return "c75b12" if a % 1 < .2 else tom(SEM, .15 + .7 * (z / 21) + .25 * acaso(x, y, z // 2) - .1)
    larg = [2, 3.3, 4.4, 5.3, 6, 6.4, 6.6, 6.6, 6.5, 6.2, 5.8, 5.3, 4.8, 4.2, 3.6, 3, 2.4, 1.8, 1.2, .8, .8]
    return [P().forma((0, 0, 0), (13, 13, 21), lambda x, y, z: math.hypot(x - 6.5, y - 6.5) < larg[int(z)], cor, .38)]


# ---- Peças de pedra ----

@icone()
def p_duplo():
    return [P().bloco((0, 0, 0), (24, 12, 12), PED)]


@icone()
def p_inteiro():
    return [P().bloco((0, 0, 0), (14, 14, 14), PED, 2)]


@icone()
def p_escada():
    return [P().bloco((0, 0, 4 * i), (16 - 4 * i, 16, 4 * i + 4), PED, i) for i in range(4)]


@icone()
def p_coluna():
    fuste = P().forma((2, 2, 4), (14, 14, 18), lambda x, y, z: math.hypot(x - 8, y - 8) < 6, lambda x, y, z: PED[0] if int((math.atan2(y - 7.5, x - 7.5) + 4) * 3.3) % 3 == 0 else tom(PED[2:], acaso(x // 2, y // 2, z // 4)))
    return [P().bloco((0, 0, 0), (16, 16, 2), PED), P().bloco((1, 1, 2), (15, 15, 4), PED, 1), fuste, P().bloco((1, 1, 18), (15, 15, 20), PED, 2), P().bloco((0, 0, 20), (16, 16, 23), PED, 3)]


@icone()
def p_meio_arco():
    p = P().bloco((0, 0, 0), (24, 12, 13), PED, 5)
    return [p.tirar(lambda x, y, z: (x / 17) ** 2 + (z / 9.5) ** 2 < 1)]


@icone()
def p_ameia():
    return [P().bloco((0, 0, 0), (14, 14, 7), PED), P().bloco((0, 0, 7), (6, 14, 15), PED, 2), P().bloco((-1, -1, 15), (7, 15, 17), PED, 3)]


@icone()
def p_ameia_dupla():
    return [P().bloco((0, 0, 0), (26, 12, 6), PED), *[q for x in (0, 18) for q in (P().bloco((x, 0, 6), (x + 8, 12, 14), PED, x), P().bloco((x - 1, -1, 14), (x + 9, 13, 16), PED, x + 1))]]


@icone()
def p_ameia_canto():
    return [P().bloco((0, 0, 0), (15, 15, 6), PED), P().bloco((0, 9, 6), (15, 15, 14), PED, 1), P().bloco((0, 0, 6), (6, 9, 14), PED, 2)]


@icone()
def p_parapeito():
    return [P().bloco((0, 2, 0), (24, 8, 11), PED), P().bloco((-1, 1, 11), (25, 9, 14), PED, 4)]


@icone()
def p_mao_francesa():
    return [P().bloco((0, 0, 0), (16, 9, 17), PED).tirar(lambda x, y, z: z < 13 and x > z + 3)]


@icone()
def p_escada_canto():
    return [P().bloco((0, 0, 4 * i), (16 - 4 * i, 16 - 4 * i, 4 * i + 4), PED, i) for i in range(4)]


@icone()
def p_escada_canto_dentro():
    return [P().bloco((0, 0, 4 * i), (16 - 4 * i, 16, 4 * i + 4), PED, i).bloco((0, 0, 4 * i), (16, 16 - 4 * i, 4 * i + 4), PED, i) for i in range(4)]


@icone()
def p_escada_caracol():
    def fatia(i):
        return lambda x, y, z: math.hypot(x, y - 16) < 16.4 and i * 22.5 <= math.degrees(math.atan2(16 - y, x)) < (i + 1) * 22.5
    return [P().forma((0, 0, 0), (16, 16, 4 * i + 4), fatia(3 - i), mancha(PED[2 if i % 2 else 1:], i)) for i in range(4)]


def _redonda(largura, fundo, dentro):
    return [P().bloco((0, 0, 0), (largura, fundo, 12), PED).tirar(lambda x, y, z: not dentro(x, y))]


@icone()
def p_ponta_redonda():
    return _redonda(24, 14, lambda x, y: x < 17 or math.hypot(x - 17, y - 7) < 7.2)


@icone()
def p_quina_redonda():
    return _redonda(24, 16, lambda x, y: x < 8 or math.hypot(x - 8, y - 16) < 16.4)


@icone()
def p_quarto_redondo():
    return _redonda(16, 16, lambda x, y: math.hypot(x, y - 16) < 16.4)


@icone()
def p_piso_pedra():
    return [P().bloco((x, y, 0), (x + 10, y + 10, 3), PED, x + y) for x in (0, 10) for y in (0, 10)]


# ---- Peças de madeira ----

@icone()
def p_parede():
    return [tabua_em(5 * i, 0, 0, 5, 3, 20, i, 2, MAD if i % 2 else CLARA) for i in range(4)] + [tabua_em(-1, -2, z, 22, 2, 3, z, 0, ESC + ["7d5a40"]) for z in (3, 14)]


@icone()
def p_piso():
    return [tabua_em(0, 5 * i, 0, 20, 5, 3, i, 0, MAD if i % 2 else CLARA) for i in range(4)]


@icone()
def p_toras():
    return [tora_em(0, y, z, 22, y + z) for y in (0, 9) for z in (0, 9)]


@icone()
def p_toras_em_pe():
    partes = [tora_em(0, 0, 0, 22, x + y) for x in (0, 1) for y in (0, 1)]
    for i, p in enumerate(partes):
        x, y = i // 2 * 9, i % 2 * 9
        p.d = {(x + v, y + w, u): c for (u, v, w), c in p.d.items()}
    return partes


@icone()
def p_parede_fina():
    e = ESC + ["7d5a40"]
    return [tabua_em(4 * i, 0, 0, 4, 2, 26, i, 2, MAD if i % 2 else CLARA) for i in range(4)] + [tabua_em(-2, -1, 0, 2, 4, 26, 5, 2, e), tabua_em(16, -1, 0, 2, 4, 26, 6, 2, e), tabua_em(0, -1, 12, 16, 1, 3, 7, 0, e)]


@icone()
def p_piso_madeira():
    return [tabua_em(0, 5 * i, 2, 20, 5, 2, i, 0, MAD if i % 2 else CLARA) for i in range(4)] + [tabua_em(x, 0, 0, 3, 20, 2, x, 1, ESC + ["7d5a40"]) for x in (2, 15)]


@icone()
def g_toras():
    return [tora_em(0, 0, 0, 20, 1), tora_em(0, 9, 0, 20, 2), tora_em(0, 4, 8, 20, 3)]


@icone()
def p_viga():
    e = ESC + ["7d5a40"]
    return [tabua_em(8, 0, 0, 6, 6, 17, 1, 2, MAD), tabua_em(0, 0, 17, 22, 6, 5, 2, 0, CLARA), P().forma((14, 1, 10), (21, 5, 17), lambda x, y, z: 0 <= (z - 10) - (x - 14) + 2 < 4, veio(e, 1)), P().forma((1, 1, 10), (8, 5, 17), lambda x, y, z: 0 <= (z - 10) - (8 - x) + 2 < 4, veio(e, 1))]


def _vigamento(cores, viga):
    pes = [P().bloco((x, 0, 0), (x + 7, 8, 14), PED, x) for x in (0, 25)]
    return pes + [viga]


@icone()
def p_viga_2():
    return _vigamento(PED, P().bloco((0, 0, 14), (32, 8, 22), PED, 3))


@icone()
def p_viga_madeira_2():
    return _vigamento(MAD, tabua_em(0, 0, 14, 32, 8, 8, 4, 0, MAD))


@icone()
def p_cerca():
    ps = [tabua_em(x, 0, 0, 4, 4, 18, x, 2, MAD) for x in (0, 18)]
    pregos = P().caixa((1, -2, 6), (2, -1, 7), FER[3]).caixa((19, -2, 6), (20, -1, 7), FER[3]).caixa((1, -2, 13), (2, -1, 14), FER[3]).caixa((19, -2, 13), (20, -1, 14), FER[3])
    return ps + [tabua_em(-2, -1, z, 26, 2, 4, z, 0, CLARA) for z in (4, 11)] + [pregos]


@icone()
def p_telhado():
    partes = []
    for i in range(6):
        base = mancha(TELHA, i)
        partes.append(P().caixa((0, 0, 3 * i), (20 - 3 * i, 18, 3 * i + 2), lambda x, y, z, b=base, i=i: TELHA[0] if (y + 3 * (i % 2)) % 6 == 0 else b(x // 2, y // 3, 0)).caixa((0, 0, 3 * i + 2), (18 - 3 * i, 18, 3 * i + 3), TELHA[0]))
    return partes


@icone()
def p_ponte():
    partes, alt = [], lambda x: int(round(5 * ((x - 13) / 13) ** 2))
    for i in range(9):
        partes.append(tabua_em(3 * i, 0, alt(3 * i + 1), 2, 14, 2, i, 1, MAD if i % 2 else CLARA))
    corda_ = "a98044 c49a59 dbb473".split()
    for y in (0, 13):
        p = P()
        for x in range(26):
            p.d[x, y, alt(x) + 8] = p.d[x, y, alt(x) + 9] = (corda_[x % 3], 0)
        for x in (5, 13, 20):
            p.caixa((x, y, alt(x) + 1), (x + 1, y + 1, alt(x) + 8), corda_[1])
        partes += [p, tabua_em(-2, y - 1, 0, 3, 3, 17, y, 2, ESC + ["7d5a40"]), tabua_em(25, y - 1, 0, 3, 3, 17, y + 1, 2, ESC + ["7d5a40"])]
    return partes


def folha_de_porta(larg, alt, meio=False):
    topo = lambda x: alt - max(0, int((abs(x + .5 - larg / 2) / (larg / 2)) ** 3 * 5))
    p, q = P(), P()
    for x in range(larg):
        base = veio(MAD, 2, x // 4)
        for z in range(topo(x)):
            escuro = x % 4 == 0 or (meio and x == larg // 2)
            for y in (0, 1, 2):
                p.d[x, y, z] = (MAD[0] if escuro else base(x, 0, z), 0)
        for z in range(topo(x), topo(x) + 3):
            for y in range(-1, 4):
                q.d[x, y, z] = (tom(PED[1:], acaso(x // 3, z, y)), 0)
    for x in (-3, larg):
        q.caixa((x, -1, 0), (x + 3, 4, topo(0) + 2), lambda i, j, k: PED[0] if k % 5 == 0 else tom(PED[1:], acaso(i, k // 5)))
    f = P()
    for z in (4, alt - 9):
        f.caixa((0, -1, z), (larg if meio else larg - 4, 0, z + 2), lambda i, j, k: FER[4] if i % 5 == 2 and k % 2 == 0 else FER[1])
    return [p, q, f]


def p_porta():
    return folha_de_porta(13, 22) + [P().caixa((10, -2, 10), (12, 0, 12), SEM[2])]


def p_portao():
    return folha_de_porta(22, 21, True) + [P().caixa((9, -2, 10), (10, 0, 13), FER[3]).caixa((12, -2, 10), (13, 0, 13), FER[3])]


# ---- Equipamentos e ferramentas ----

def deitado(p, graus=45):
    """Gira o desenho no próprio plano, para a ferramenta ficar em diagonal."""
    p.m = mov(0, 0, 0, 0, graus) @ p.m
    return p


def cabo(alt, cores=MAD, x=0, z0=0):
    return P().caixa((x, 0, z0), (x + 2, 2, z0 + alt), veio(cores, 2, 1))


@icone(34)
def espada():
    lam = P().forma((-2, 0, 9), (4, 2, 29), lambda x, y, z: abs(x - 1) < min(3, (29 - z) * .8 + .3), lambda x, y, z: FER[4] if x < 0 else "eef3f6" if x == 0 else FER[3] if x == 1 else FER[2] if x == 2 else FER[1])
    g = P().caixa((-5, -1, 7), (7, 3, 9), mancha(COB[1:], 2)).caixa((-6, -1, 8), (-4, 3, 10), COB[3]).caixa((6, -1, 8), (8, 3, 10), COB[2])
    c = P().caixa((0, 0, 1), (2, 2, 7), lambda x, y, z: ESC[3] if z % 2 else ESC[1])
    j = P().caixa((-1, -1, -3), (3, 3, 1), COB[2]).caixa((0, -2, -2), (2, -1, 0), SEM[2], .5)
    return [deitado(p, 42) for p in (lam, g, c, j)]


def arco_em_pe(alt=26):
    """Arco de galho, com a corda do lado direito."""
    curva = lambda z: round(6 * (1 - ((z - alt / 2) / (alt / 2)) ** 2))
    p = P()
    for z in range(alt):
        x, meio = -curva(z), abs(z - alt / 2 + .5) < 3
        fim = -curva(min(alt - 1, z + 1)) if z < alt / 2 else -curva(z - 1)
        for i in range(min(x, fim), max(x, fim) + 2):
            for y in range(2):
                p.d[i, y, z] = ((ESC[1 + z % 2] if meio else MAD[2 + int(acaso(i, z) * 1.9)]), 0)
    return [p, P().caixa((1, 0, 0), (2, 1, alt), "f0e6cc")]


def flecha_em_pe(alt=26, x=0, y=0, pena=("8b6a47", "e8dcb8", "cbb98f"), ponta=("b9b8b2", "8c8a84")):
    clara, escura = ponta
    haste = P(x, y, 0).caixa((0, 0, 0), (1, 1, alt - 4), veio(ESC, 2, x)).caixa((-1, 0, 1), (2, 1, 6), lambda i, j, k: pena[0] if i == 0 else pena[1] if k % 2 else pena[2])
    ponta = P(x, y, alt - 5).forma((-2, 0, 0), (3, 1, 7), lambda i, j, k: abs(i) < 2.6 - max(0, k - 1) * .45, lambda i, j, k: clara if i < 0 else escura)
    return [haste, ponta]


@icone(34)
def arco():
    return [deitado(p, 30) for p in arco_em_pe()]


@icone(34)
def flecha_pedra():
    return [deitado(p, 42) for x in (-6, 0, 6) for p in flecha_em_pe(26, x, x // 6)]


def tres_flechas(pena, ponta):
    return [deitado(p, 42) for x in (-6, 0, 6) for p in flecha_em_pe(26, x, x // 6, pena, ponta)]


@icone(34)
def flecha_cobre():
    return tres_flechas(("5e2a2a", "9a4444", "7c3434"), ("e8a077", "b8653c"))


@icone(34)
def flecha_ferro():
    return tres_flechas(("2f3338", "6a727c", "4a5058"), ("3f434a", "1f2125"))


@icone(34)
def flecha_liga():
    return tres_flechas(("2f5524", "6fae58", "4f8a3c"), ("ffd27a", "c98a2e"))


def besta_em_pe():
    """Tora curta, arco grosso de ferro e a corda armada."""
    corpo = P().caixa((-2, 0, 0), (2, 4, 25), veio(MAD, 0, 3)).caixa((-2, 0, 5), (2, 4, 7), COB[3]).caixa((-2, 0, 17), (2, 4, 19), COB[3]).caixa((-3, -1, 21), (3, 5, 25), FER[1])
    braco = P()
    for x in range(-14, 15):
        z, g = 24 - round(x * x / 17), 3 if abs(x) < 7 else 2
        for i in range(g + 1):
            for y in range(1, 1 + g):
                braco.d[x, y, z - i] = (FER[4 if i == 0 else 2 + (x + y) % 2], 0)
    corda = P()
    for x in range(-13, 14):
        corda.d[x, -1, 9 + round(abs(x) * .3)] = ("f0e6cc", 0)
    return [corpo, braco, corda]


@icone(34)
def besta():
    return [deitado(p, 35) for p in besta_em_pe()]


@icone(28)
def martelo():
    cab = P().bloco((-6, -3, 15), (8, 5, 23), FER).caixa((-7, -2, 16), (-6, 4, 22), FER[3]).caixa((8, -2, 16), (9, 4, 22), FER[1])
    return [deitado(p, 32) for p in (cabo(24), cab, P().caixa((-1, -4, 14), (3, 6, 15), COB[2]))]


@icone(34)
def cinzel():
    return [deitado(p, -40) for p in (P().caixa((-1, -1, 0), (3, 3, 9), veio(MAD, 2)), P().caixa((-2, -2, 9), (4, 4, 11), COB[2]), P().forma((-2, 0, -14), (4, 2, 0), lambda x, y, z: abs(x - 1) < 3 - max(0, -12 - z), lambda x, y, z: FER[4] if x < 1 else FER[2]))]


@icone(30)
def escudo():
    larg = [1, 3, 4, 5, 6, 7, 7, 8, 8, 8, 9, 9, 9, 9, 9, 9, 9, 9, 8, 5]
    cheio = {(x, z) for z, l in enumerate(larg) for x in range(-l, l)}
    borda = {q for q in cheio if any((q[0] + a, q[1] + b) not in cheio for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)))}
    p, base = P(), veio(MAD, 2, 4)
    for x, z in cheio:
        fundo = abs(x + .5) // 4
        for y in range(int(fundo) - (1 if (x, z) in borda else 0), int(fundo) + 2):
            p.d[x, y, z] = ((tom(FER[1:], .3 + .5 * (z / 20) + .3 * acaso(x, z)) if (x, z) in borda else MAD[0] if x % 4 == 0 else base(x // 2, 0, z)), 0)
    c = P().forma((-3, -3, 8), (3, 1, 15), lambda x, y, z: abs(x) + abs(z - 11.5) < 3.6 + (y > -1) * 1.2, lambda x, y, z: SEM[3] if x < 0 and z > 11 else SEM[1], .4)
    f = P().caixa((-9, -1, 11), (9, 1, 13), lambda x, y, z: FER[1] if abs(x) > 3 else FER[2])
    return [p, f, c]


@icone(26)
def capacete():
    dentro = lambda x, y, z: ((x - 8) / 8) ** 2 + ((y - 8) / 8) ** 2 + (max(0, z - 4) / 7.4) ** 2 < 1
    p = P().forma((0, 0, 2), (16, 16, 12), dentro, lambda x, y, z: COB[2 + (z % 3 == 0)] if x in (7, 8) else tom(FER[1:], .3 + z / 22 + .25 * acaso(x // 3, y // 3, z // 2)))
    aba = P().forma((-1, -1, 1), (17, 17, 4), lambda x, y, z: math.hypot(x - 8, y - 8) < 9, lambda x, y, z: "e6ebee" if z == 2 and (x + y) % 4 == 0 else FER[1])
    baixo = P().forma((0, 0, -6), (16, 16, 1), lambda x, y, z: 6.6 < math.hypot(x - 8, y - 8) < 8 and not (y < 6 and abs(x - 8) < 5), mancha(FER[1:3], 5))
    return [p, aba, baixo, P().caixa((6, -2, -5), (10, 1, 4), lambda x, y, z: FER[3] if x < 8 else FER[2])]


@icone(24)
def armadura():
    m = lambda s: (lambda x, y, z: tom(FER[1:], .22 + z / 30 + .3 * acaso(s, x // 3, y // 3, z // 2)))
    p = P().forma((0, 0, 3), (18, 10, 19), lambda x, y, z: not (((x - 9) / 4.2) ** 2 + ((z - 19.5) / 4.2) ** 2 < 1) and abs(x - 9) < (7 if z < 8 else 9) and not (z > 16 and abs(x - 9) > 8), m(1))
    r = P().forma((2, -2, 7), (16, 0, 17), lambda x, y, z: not (abs(x - 9) < 3.6 and z > 14.5) and not (y < -1 and (abs(x - 9) > 5.5 or z < 9)), lambda x, y, z: FER[4] if z > 14 or x == 3 else tom(FER[2:4], acaso(x // 3, z // 2)))
    c = P().caixa((1, -1, 0), (17, 11, 3), veio(ESC, 0)).caixa((7, -2, 0), (11, -1, 3), COB[3])
    j = P().forma((6, -4, 8), (12, -2, 14), lambda x, y, z: abs(x - 9) + abs(z - 11) < 3.2, lambda x, y, z: SEM[3] if x < 9 else SEM[1], .4)
    o = [P().forma((x, -1, 10), (x + 6, 11, 18), lambda u, y, z, cx=cx: ((u - cx) / 5.6) ** 2 + ((y - 5) / 6.4) ** 2 + ((z - 11) / 6.6) ** 2 < 1, lambda u, y, z: COB[2] if z == 10 else m(3)(u, y, z + 4)) for x, cx in ((-4, 1), (16, 17))]
    return [p, r, c, j, *o]


# ---- Ordens ----

@icone(34)
def selecionar():
    linhas = ["aa.........", "aba........", "abba.......", "abbba......", "abbbba.....", "abbbbba....", "abbbbbba...", "abbbbbbba..", "abbbbbbbba.", "abbbbbaaaaa", "abbabba....", "aba.abba...", "aa..abba...", ".....abba..", ".....aaaa.."]
    return [P().desenho(linhas, {"a": "8a7a5c", "b": (lambda x, y, z: "fff6e0" if x < 3 else "e9dcbc", -1, 2)})]


@icone(30)
def tunel():
    """A boca de um túnel escorada com madeira, aberta na rocha."""
    rocha = ["5d6166", "71767c", "858b91", "9aa0a5"]
    pedra = lambda x, y, z: rocha[min(3, int(acaso((x + 40) // 4, (y + 40) // 4, (z + 40) // 3) * 2.6) + (z % 3 == 2))]
    alto = lambda x: 21 - max(0, abs(x + .5) - 7) * .9
    morro = P().forma((-13, 0, 0), (13, 12, 22), lambda x, y, z: z < alto(x) and not (abs(x + .5) < 7 and z < 13 and y < 10), pedra)
    # O fundo, cada vez mais escuro.
    vao = P().caixa((-7, 9, 0), (7, 10, 13), "120f0e").caixa((-7, 0, 0), (7, 9, 1), lambda x, y, z: ("4a3a2c", "33281f", "1f1813")[min(2, y // 3)])
    pe = lambda x: P().caixa((x, -2, 0), (x + 3, 1, 13), veio(MAD, 2, 3))
    trave = P().caixa((-10, -3, 13), (10, 1, 16), veio(MAD, 0, 5))
    return [morro, vao, pe(-9), pe(6), trave]


@icone(34)
def buraco():
    pa = P().forma((-4, 0, -12), (6, 2, 0), lambda x, y, z: abs(x - 1) < 5 - max(0, (-9 - z) * 1.4), lambda x, y, z: FER[4] if x < -1 or z == -1 else FER[3] if x < 2 else FER[2])
    return [deitado(p, 38) for p in (cabo(17), P().caixa((-2, 0, 17), (4, 2, 19), MAD[1]), pa, P().caixa((-1, -1, -3), (3, 3, 1), FER[1]))] + [P(-13, -2, -17).forma((0, 0, 0), (15, 9, 5), lambda x, y, z: ((x - 7.5) / 7.5) ** 2 + ((y - 4.5) / 4.5) ** 2 + (z / 5) ** 2 < 1, mancha(TERRA, 3))]


@icone(34)
def cavar():
    # Picareta: um arco de ferro com duas pontas atravessado no cabo.
    def arco(x, z):
        return z - (25 - (x - 1) ** 2 * .045)
    ferro = P().forma((-13, 0, 14), (16, 3, 30), lambda x, y, z: abs(arco(x, z)) < 2.6 - abs(x - 1) * .13 and (y == 1 or abs(x - 1) < 10), lambda x, y, z: "eef3f6" if abs(x - 1) > 11 else FER[4] if arco(x, z) > .8 else FER[3] if arco(x, z) > -.8 else FER[2])
    return [deitado(p, 34) for p in (cabo(27), ferro, P().bloco((-2, -1, 21), (4, 4, 27), FER))]


@icone(34)
def cortar():
    lam = P().forma((2, -1, 13), (12, 3, 25), lambda x, y, z: abs(z - 19) < 2.6 + (x - 2) * .42 and (abs(y - 1) < 2 - (x > 8)), lambda x, y, z: "eef3f6" if x > 9 else FER[3] if x > 7 else tom(FER[1:3], acaso(x, z // 2)))
    return [deitado(p, 36) for p in (cabo(26), lam, P().bloco((-3, -1, 16), (3, 3, 22), FER))]


@icone(34)
def colher():
    f = P()
    for i in range(60):
        a = math.radians(200 - i * 3.6)
        for r in (0, 1, 2) if i < 45 else (0, 1) if i < 54 else (0,):
            f.d[round(9 + math.cos(a) * (9 - r)), 0, round(19 + math.sin(a) * (9 - r))] = ("eef3f6" if r == 2 else FER[3] if r else FER[1], 0)
    f.d.update({(x, 1, z): (FER[2], 0) for x, _, z in list(f.d)})
    c = P().caixa((-1, -1, 6), (2, 2, 17), veio(MAD, 2)).caixa((-2, -2, 14), (3, 3, 16), COB[2])
    return [deitado(p, 14) for p in (f, c)] + [folha_grande(mov(13, 3, -1, 0, 28, s=.95), 0, 2), folha_grande(mov(9, 1, -2, 0, -10, s=.85), .1, 3)]


def torrao(l=15, h=6, molhado=0):
    return P().caixa((0, 0, 0), (l, l, h), lambda x, y, z: TERRA[0] if z == h - 1 and y % 4 == 0 else mancha(TERRA, 5)(x, y, z))


@icone()
def plantar():
    lado = Matrix.Translation((7.5, 7.5, 9)) @ Matrix.Rotation(math.radians(45), 4, "Z")
    f = [folha_grande(lado @ Matrix.Rotation(math.radians(a), 4, "Y") @ Matrix.Scale(.72, 4), .15, 3) for a in (-52, 52)]
    return [torrao(), P().caixa((7, 7, 6), (8, 8, 12), FOLHA[3]), *f, folha_grande(lado @ Matrix.Scale(.42, 4), .3, 4)]


@icone(38)
def urgente():
    linhas = [".....aaaaaa", "....abbbba.", "....abbba..", "...abbba...", "...abbba...", "..abbbaaaaa", "..abbbbbbba", "..aaaabbba.", ".....abbba.", ".....abba..", "....abba...", "....aba....", "...aba.....", "...aa......", "...a......."]
    return [P().desenho(linhas, {"a": "d9700f", "b": (lambda x, y, z: "ffe27a" if x + z / 2 < 9 else "ffbe33", -1, 3)})]


@icone(38)
def descanso():
    z = lambda x, y, t: P(x, 0, y, s=t).desenho(["bbbbbb", "bbbbbb", "...bb.", "..bb..", ".bb...", "bbbbbb", "bbbbbb"], {"b": (lambda a, b, c: "bfe0f2" if a < 3 else "8fc0de", 0, 2)})
    return [z(0, 0, 1.5), z(9, 9, 1.1), z(15, 17, .75)]


@icone(12)
def desmontar():
    m = [Parte(mov(5, -4, 12, 0, 40, s=.8) @ p.m) for p in martelo()]
    for a, b in zip(m, martelo()):
        a.d = b.d
        a.m = mov(8, 0, 7, s=.72) @ b.m
    return m + [P().bloco((-8, 0, 0), (2, 8, 5), PED), P().bloco((3, 0, 0), (13, 8, 5), PED, 1), P().bloco((-8, 0, 5), (-2, 8, 10), PED, 2), P(9, -7, 0, rz=25).bloco((0, 0, 0), (5, 4, 3), PED, 3), P(-3, -6, 0, rz=-20).bloco((0, 0, 0), (4, 4, 3), PED, 4)]


# ---- Grupos ----

@icone()
def g_guardar():
    e = CLARA
    ps = [tabua_em(0, 0, 5 * i, 18, 2, 5, i, 0, MAD) for i in range(3)] + [tabua_em(16, 2, 5 * i, 2, 16, 5, 5 + i, 1, MAD) for i in range(3)]
    ps += [tabua_em(0, 16, 0, 16, 2, 15, 9, 0, MAD), tabua_em(0, 2, 0, 2, 14, 15, 10, 1, MAD), *[tabua_em(x, y, 0, 3, 3, 16, x + y, 2, e) for x, y in ((-1, -1), (16, -1), (16, 16))]]
    pedras = monte([lambda i: mancha(PEDRINHA, i), lambda i: mancha(FERRUGEM, i), lambda i: mancha(VERDEGRIS, i)])
    for p in pedras:
        p.m = mov(9, 9, 8.5, s=.6) @ p.m
    return ps + pedras


@icone()
def g_oficina():
    m = lambda x, y, z: tom(FER, .15 + z / 26 + .3 * acaso(x // 2, y // 2, z // 2))
    p = P().caixa((3, 0, 0), (17, 10, 3), m).caixa((5, 1, 3), (15, 9, 5), m).caixa((7, 2, 5), (13, 8, 9), m).caixa((3, 1, 9), (17, 9, 11), m)
    p.caixa((1, 0, 11), (19, 10, 15), lambda x, y, z: FER[4] if z == 14 and (y == 0 or x == 18) else FER[3] if z == 14 else m(x, y, z))
    for i in range(6):
        p.caixa((19 + i, 1 + i // 2, 11 + i // 2), (20 + i, 9 - i // 2, 15), lambda x, y, z: FER[4] if z == 14 else FER[2])
    return [p, *[tora_em(1, 0, -9, 19, i) for i in ()], P().forma((3, -2, -8), (17, 12, 0), lambda x, y, z: math.hypot(x - 10, y - 5) < 7, lambda x, y, z: veio(CASCA, 2)(x, y, z) if math.hypot(x - 9.5, y - 4.5) > 5.8 else CLARA[2])]


@icone()
def g_casa():
    p = P().bloco((0, 0, 0), (18, 16, 12), PED).tirar(lambda x, y, z: False)
    porta = P().caixa((6, -1, 0), (12, 0, 9), veio(ESC, 2)).caixa((10, -2, 4), (11, -1, 5), SEM[2])
    jan = P().caixa((18, 5, 4), (19, 11, 9), lambda x, y, z: "ffd873" if y != 8 and z != 6 else ESC[1], .5)
    t = [P().caixa((-2, -2 + 2 * i, 12 + 2 * i), (20, 18 - 2 * i, 14 + 2 * i), lambda x, y, z, i=i: TELHA[0] if (x + 2 * (i % 2)) % 5 == 0 else tom(TELHA[1:], acaso(x // 5, i, y > 8))) for i in range(5)]
    return [p, porta, jan, *t, P().bloco((13, 9, 16), (17, 13, 26), PED, 3)]


@icone()
def g_defesa():
    return p_portao()


# ---- Colônia e tempo ----

@icone(33)
def gelmo():
    rosto = P().caixa((0, 0, 0), (16, 13, 14), mancha(PELE, 1, .1))
    olho = P()
    for x in (1, 10):
        olho.caixa((x, -1, 5), (x + 5, 0, 9), "fff8ea").caixa((x + (2 if x == 1 else 1), -2, 5), (x + (4 if x == 1 else 3), -1, 8), "231a16").caixa((x + (2 if x == 1 else 1), -3, 7), (x + (3 if x == 1 else 2), -2, 8), "ffffff")
        olho.caixa((x, -2, 9), (x + 5, 0, 11), mancha(FOLHA[:3], x))
    nariz = P().forma((5, -5, 1), (11, 0, 6), lambda x, y, z: abs(x - 8) < 2.6 - (z > 5) and (y > -4 or z < 5), mancha(PELE[2:], 4))
    elmo = P().forma((-2, -2, 12), (18, 15, 21), lambda x, y, z: ((x - 8) / 9.6) ** 2 + ((y - 6.5) / 8) ** 2 + ((z - 12) / 8.4) ** 2 < 1.05, lambda x, y, z: tom(MUSGO, acaso(x, y, z)) if acaso(7, x // 5, y // 5, z // 4) < .34 else tom(PEDRINHA[1:], .7 * acaso(x // 3, y // 3, z // 2) + .3 * acaso(x, y, z)))
    barba = P().forma((-2, -3, -10), (18, 12, 4), lambda x, y, z: abs(x - 8) < 10 - max(0, (-4 - z) * 1.1) and not (5 < x < 11 and z > 2) and z > -9 + 2 * acaso(int(x) // 2), mancha(FOLHA[:4], 6))
    flores = P()
    for x, z, c in ((0, -2, "f08db4"), (6, -5, "e5483f"), (13, -1, "6fa2f2"), (11, -6, "f7d35a")):
        flores.caixa((x, -4, z), (x + 3, -3, z + 1), c).caixa((x + 1, -4, z - 1), (x + 2, -3, z + 2), c).caixa((x + 1, -5, z), (x + 2, -4, z + 1), "ffe48a")
    return [rosto, olho, nariz, elmo, barba, flores]


@icone()
def cama():
    e = MAD
    pes = [tabua_em(x, y, 0, 3, 3, h, x + y, 2, e) for x, y, h in ((0, 0, 11), (0, 13, 11), (23, 0, 7), (23, 13, 7))]
    return pes + [tabua_em(0, 3, 3, 2, 10, 7, 1, 1, CLARA), tabua_em(2, 1, 2, 22, 14, 2, 3, 0, e), P().caixa((2, 1, 4), (24, 15, 7), lambda x, y, z: "f3ead6" if x < 9 else "e8dcc0" if x < 11 else mancha(FOLHA[1:4], 2)(x, y, z)), P().caixa((3, 3, 7), (8, 13, 9), mancha("e2d7bd f3ead6 fffaf0".split(), 2))]


@icone(34)
def ferido():
    linhas = ["..aaa...aaa..", ".abbba.abbba.", "abccbbabbbbba", "abcbbbbbbbbba", "abbbbbbbbbbba", "abbbbbbbbbbba", ".abbbbbbbbba.", "..abbbbbbba..", "...abbbbba...", "....abbba....", ".....aba.....", "......a......"]
    return [P().desenho(linhas, {"a": VERM[0], "b": (mancha(VERM[2:], 1), -1, 3), "c": ("ffc2b0", -1, 3)}, (0, 2))]


@icone(20)
def sol():
    p = P().forma((0, 0, 0), (14, 5, 14), lambda x, y, z: math.hypot(x - 7, z - 7) < 6.6 - (y < 1), lambda x, y, z: "ffe88f" if x + 14 - z < 13 else "ffc83a", .12)
    r = P()
    for a in range(8):
        x, z = 7 + math.cos(a * math.pi / 4) * 9.6, 7 + math.sin(a * math.pi / 4) * 9.6
        r.caixa((round(x - 1.2), 1, round(z - 1.2)), (round(x + 1.2), 4, round(z + 1.2)), "ff9f2e", .15)
    return [p, r]


@icone(20)
def lua():
    return [P().forma((0, 0, 0), (17, 5, 17), lambda x, y, z: math.hypot(x - 8.5, z - 8.5) < 8.3 - (y < 1) and math.hypot(x - 12.5, z - 10.5) > 6.8, lambda x, y, z: "e4daf6" if acaso(x // 2, z // 2) > .3 else "b9a8de")]


@icone(24)
def oco():
    m = "23252d 30333d 3f434f 525765".split()
    p = P().forma((0, 0, 0), (16, 14, 18), lambda x, y, z: ((x - 8) / 8.2) ** 2 + ((y - 7) / 7.3) ** 2 + (max(0, z - 9) / 9) ** 2 < 1.03, mancha(m, 2, .08))
    v = P().caixa((2, -1, 8), (14, 2, 11), "100d18").caixa((4, -2, 8), (6, 0, 10), "b266ff", .9).caixa((10, -2, 8), (12, 0, 10), "b266ff", .9).caixa((7, -1, 0), (9, 1, 9), m[3])
    f = P().caixa((3, 4, 17), (6, 7, 19), "d8c9d8").forma((0, 1, 19), (9, 10, 23), lambda x, y, z: math.hypot(x - 4.5, y - 5.5) < 4.6 - max(0, z - 20.5) * 1.3, lambda x, y, z: "e6d3ff" if acaso(x // 2, y // 2, z) > .82 else tom(ROXO[1:], acaso(x // 2, y, z)))
    g = P().caixa((11, 3, 15), (13, 5, 18), "d8c9d8").forma((9, 1, 18), (15, 7, 21), lambda x, y, z: math.hypot(x - 12, y - 4) < 3.3 - (z > 20), mancha(ROXO[1:], 4))
    return [p, v, f, g]


@icone()
def ampulheta():
    v = P()
    for z in range(16):
        r = 5.6 - max(0, 4.4 - abs(z - 7.5)) * 1.05
        areia = z < 5 or 8 <= z < 12
        v.forma((0, 0, z), (12, 12, z + 1), lambda x, y, w, r=r: math.hypot(x - 6, y - 6) < r, (lambda x, y, w: SEM[1 + int(acaso(x, y, w) * 3)]) if areia else (lambda x, y, w: "cfe6ea" if acaso(x, y, w) > .35 else "eefafa"), .25 if areia else .1)
    v.m = mov(2, 2, 3)
    return [v, *[tabua_em(0, 0, z, 16, 16, 3, z, 0, MAD) for z in (0, 19)], *[tabua_em(x, y, 3, 2, 2, 16, x + y, 2, ESC + ["7d5a40"]) for x, y in ((0, 0), (14, 0), (14, 14))]]


@icone(34)
def olho():
    linhas = [".....aaaaa.....", "...aabbbbbaa...", "..abbbcccbbba..", ".abbbcddeccbba.", "abbbbcdddcbbbba", ".abbbcddcccbba.", "..abbbcccbbba..", "...aabbbbbaa...", ".....aaaaa....."]
    return [P().desenho(linhas, {"a": "6b5334", "b": ("fff6e0", 0, 2), "c": (FOLHA[3], -1, 2), "d": ("231a16", -1, 2), "e": ("ffffff", -2, 2)})]


@icone(24)
def casulo():
    larg = [3, 5, 6.3, 7.2, 7.8, 8, 8, 8, 7.8, 7.5, 7, 6.5, 6, 5.3, 4.6, 4, 3.3, 2.6, 2, 1.5, 1]
    p = P().forma((0, 0, 0), (16, 16, 21), lambda x, y, z: math.hypot(x - 8, y - 8) < larg[int(z)] and not (y < 6 and abs(x - 8) < 4.2 - abs(z - 8.5) * .45), lambda x, y, z: FOLHA[4] if int((math.atan2(y - 7.5, x - 7.5) + 4) * 3) % 4 == 0 else mancha(FOLHA[:4], 3)(x, y, z // 2))
    return [p, P().forma((4, 4, 1), (12, 8, 17), lambda x, y, z: abs(x - 8) < 4.4 - abs(z - 8.5) * .4, lambda x, y, z: SEM[int(acaso(x, z // 2) * 4)], .7), P(0, 0, -3).caixa((1, 1, 0), (15, 15, 3), mancha(TERRA, 1))]


@icone(16)
def arvore():
    larg = [8.5, 8, 7.6, 7.4, 7.2, 7, 6.7, 6.3, 5.7, 5, 4.4, 4, 3.8, 3.8]
    t = P().forma((0, 0, 0), (18, 18, 14), lambda x, y, z: math.hypot(x - 9, y - 9) < larg[int(z)] and not (y < 5 and math.hypot(x - 9, z - 5) < 3.4), veio(CASCA, 2, 3))
    s = P().forma((5, 4, 1), (13, 6, 10), lambda x, y, z: math.hypot(x - 9, z - 5) < 3.6, lambda x, y, z: SEM[2 + (acaso(x, z) > .5)], .9)
    a = P()
    for i in range(14):
        k = i / 14 * math.tau
        x, z = round(8 + math.cos(k) * 4.4), round(4 + math.sin(k) * 4.2)
        a.caixa((x, 0, z), (x + 2, 3, z + 2), PEDRINHA[1 + i % 4])
    c = P(-4, -4, 12).forma((0, 0, 0), (26, 26, 15), lambda x, y, z: ((x - 13) / 12.6) ** 2 + ((y - 13) / 12.6) ** 2 + ((z - 6) / 8.6) ** 2 < .85 + .35 * acaso(int(x) // 3, int(y) // 3, int(z) // 3), lambda x, y, z: "f08db4" if acaso(5, x // 2, y // 2, z // 2) > .985 else tom(FOLHA, .15 + z / 26 + .4 * acaso(x // 2, y // 2, z // 2)))
    return [t, s, a, c]


# ---- Enfeites: ideias das referências ----

@icone()
def lanterna():
    f = lambda a, b: P().caixa(a, b, mancha("2b2624 3a3431 4b4440".split(), a[2]))
    return [f((0, 0, 0), (12, 12, 2)), P().caixa((2, 2, 2), (10, 10, 11), lambda x, y, z: "fff3c0" if 3 < x < 8 or 3 < y < 8 else "ffb545", .3), *[f((x, y, 2), (x + 2, y + 2, 11)) for x in (1, 9) for y in (1, 9)], f((0, 0, 11), (12, 12, 13)), f((2, 2, 13), (10, 10, 15)), f((4, 4, 15), (8, 8, 17)), P().caixa((4, 5, 17), (5, 6, 20), FER[1]).caixa((7, 5, 17), (8, 6, 20), FER[1]).caixa((4, 5, 20), (8, 6, 21), FER[2])]


@icone()
def vaso():
    b = "8a3f28 a34e33 b9603f cc7650".split()
    v = P().caixa((1, 1, 0), (11, 11, 7), lambda x, y, z: b[0] if z % 3 == 0 or (x + y + 3 * (z // 3)) % 6 == 0 else tom(b[1:], acaso((x + y) // 6, z // 3))).caixa((0, 0, 7), (12, 12, 10), mancha(b[1:], 3)).caixa((2, 2, 9), (10, 10, 10), mancha(TERRA, 2))
    fl = P()
    for x, y, h, c in ((3, 3, 8, "f08db4"), (7, 5, 11, "ffd35a"), (5, 8, 6, "6fa2f2"), (8, 2, 5, "e5483f")):
        fl.caixa((x, y, 10), (x + 1, y + 1, 10 + h), FOLHA[3]).caixa((x - 1, y, 12), (x, y + 1, 14), FOLHA[4]).caixa((x + 1, y, 11), (x + 2, y + 1, 13), FOLHA[2])
        fl.caixa((x - 1, y, 10 + h), (x + 2, y + 1, 11 + h), c).caixa((x, y - 1, 10 + h), (x + 1, y + 2, 11 + h), c).caixa((x, y, 10 + h), (x + 1, y + 1, 12 + h), "fff0b0")
    return [v, fl]


@icone()
def barril():
    r = [6.6, 7, 7.5, 7.9, 8, 8, 8, 8, 8, 8, 7.9, 7.5, 7, 6.6]

    def cor(x, y, z):
        if z in (2, 3, 10, 11):
            return tom(FER[:3], acaso(x, y, z // 2) + .1)
        a = int((math.atan2(y - 7.5, x - 7.5) + 4) * 4)
        return MAD[0] if a % 3 == 0 else tom(MAD[1:], acaso(a, z // 4))
    p = P().forma((0, 0, 0), (16, 16, 14), lambda x, y, z: math.hypot(x - 8, y - 8) < r[int(z)] and not (z > 11 and math.hypot(x - 8, y - 8) < 5.4), cor)
    return [p, P().forma((0, 0, 11), (16, 16, 12), lambda x, y, z: math.hypot(x - 8, y - 8) < 5.6, veio(CLARA, 0, 3))]


@icone()
def estante():
    q = [tabua_em(0, 0, z, 18, 8, 2, z, 0, MAD) for z in (0, 9, 18)] + [tabua_em(x, 0, z, 2, 8, 7, x + z, 2, MAD) for x in (0, 16) for z in (2, 11)] + [P().caixa((2, 6, z), (16, 8, z + 7), ESC[0]) for z in (2, 11)]
    l, x = P(), 2
    for base in (2, 11):
        x, i = 2, base
        while x < 15:
            i += 1
            w = 2 if acaso(i) > .25 else 1
            h = 5 + int(acaso(i, 2) * 2.9)
            c = (VERM, FOLHA, TELHA, SEM, ROXO)[i % 5]
            l.caixa((x, 1, base), (min(16, x + w), 6, min(base + h, base + 7)), lambda a, b, z, c=c, base=base: "f0dfae" if z == base + 2 else c[2 if a % 2 else 1])
            x += w
    return q + [l]


@icone()
def trilho():
    return [tabua_em(0, 5 * i, 0, 16, 3, 2, i, 0, MAD) for i in range(4)] + [P().caixa((x, -1, 2), (x + 2, 19, 4), lambda a, y, z: FER[4] if z == 3 and y % 5 else tom(FER[1:4], acaso(y // 2, a))) for x in (2, 12)]


@icone()
def cogumelo():
    ps = []
    for x, y, r, h, c in ((7, 8, 6.4, 8, VERM), (17, 5, 4.6, 5, SEM), (14, 15, 3.6, 9, ROXO)):
        ps.append(P(x, y, 0).caixa((-1, -1, 0), (2, 2, h), mancha("cdbfae ded2c2 eee5d8".split(), x)))
        ps.append(P(x, y, h).forma((-8, -8, 0), (9, 9, 7), lambda u, v, w, r=r: math.hypot(u - .5, v - .5) < r - (0 if w < 2 else (w - 1.5) * (1.15 if r > 5 else 1)) and w < r * .85, lambda a, b, z, c=c: "fff3e0" if acaso(a // 2, b // 2, z // 2) > .8 else tom(c[1:], acaso(a, b // 2, z))))
    return ps + [P(-1, -1, -3).caixa((0, 0, 0), (22, 21, 3), lambda x, y, z: tom(FOLHA[1:4], acaso(x // 2, y // 2)) if z == 2 else mancha(TERRA, 1)(x, y, z))]


@icone()
def horta():
    t = P().caixa((0, 0, 0), (22, 16, 4), lambda x, y, z: TERRA[0] if z == 3 and y % 5 < 2 else mancha(TERRA[1:], 5)(x, y, z))
    p = P()
    for i, x in enumerate((3, 10, 17)):
        for j, y in enumerate((3, 8, 13)):
            c = CIANO if (i + j) % 3 else ("8a6f55 a58868".split() * 2)
            p.caixa((x - 1, y - 1, 4), (x + 2, y + 1, 6), lambda a, b, z, c=c: c[(a + z) % 3], .1)
            for k in range(5):
                a = k * 1.257 + i
                for q in range(1, 4):
                    p.d[round(x + math.cos(a) * q * .75), round(y + math.sin(a) * q * .75), 5 + q + (k % 2)] = (FOLHA[2 + k % 3], 0)
    return [t, p, tabua_em(0, -2, 0, 22, 2, 5, 1, 0, MAD), tabua_em(22, -2, 0, 2, 18, 5, 2, 1, MAD)]


# ---- Bancadas ----

def mesa(cores=MAD, l=24, f=16):
    return [tabua_em(x, y, 0, 3, 3, 10, x + y, 2, cores) for x, y in ((1, 1), (l - 4, 1), (l - 4, f - 4))] + [tabua_em(0, y, 10, l, 4, 3, y, 0, cores) for y in range(0, f, 4)] + [tabua_em(4, 2, 3, l - 8, 1, 2, 7, 0, cores)]


def por(partes, *a, **k):
    m = mov(*a, **k)
    for p in partes:
        p.m = m @ p.m
    return partes


@icone()
def b_pedra():
    return [P().bloco((x, y, 0), (x + 7, y + 6, 9), PED, x) for x, y in ((0, 0), (17, 0), (17, 10), (0, 10))] + [P().bloco((-1, -1, 9), (25, 17, 13), PED, 9), P().bloco((3, 6, 13), (15, 13, 19), PED, 4)] + por(martelo(), 19, 5, 13.5, rz=20, s=.5) + por(monte([lambda i: mancha(PEDRINHA, i, .1)]), 5, 1.5, 13, s=.18)


@icone()
def b_serra():
    lam = P().forma((0, 0, 0), (17, 1, 17), lambda x, y, z: math.hypot(x - 8.5, z - 8.5) < 7.4 + (int((math.atan2(z - 8.5, x - 8.5) + 4) * 3.2) % 2), lambda x, y, z: COB[2] if math.hypot(x - 8, z - 8) < 2 else FER[4] if math.hypot(x - 8, z - 8) > 6.4 else FER[3])
    lam.m = mov(4, 8, 7)
    return mesa(MAD, 28, 16) + [lam] + por([tora_em(0, 0, 0, 13, 4)], 0, .5, 13, s=.8) + [tabua_em(17, 1, 13, 11, 5, 1, 3, 0, CLARA), tabua_em(18, 2, 14, 10, 5, 1, 4, 0, CLARA)]


@icone()
def b_forno():
    c = "56524d 6b6660 7d7871 8f8a82 a7a198".split()
    corpo = P().caixa((0, 0, 0), (20, 18, 18), lambda x, y, z: c[0] if z % 4 == 0 or (x + y + 4 * (z // 4 % 2)) % 8 == 0 else tom(c[1:], acaso((x + y + 4 * (z // 4 % 2)) // 8, z // 4) * .7 + .3 * acaso(x, y, z)))
    boca = lambda x, y, z: y < 6 and ((abs(x - 10) < 5 and 2 < z < 8) or (z >= 8 and math.hypot(x - 10, z - 8) < 5))
    corpo.tirar(boca)
    fogo = P().forma((5, 3, 2), (15, 6, 13), lambda x, y, z: boca(x, 0, z) and z < 6 + 6 * acaso(int(x), 5), lambda x, y, z: "fff0a0" if z < 4 else "ffc23c" if z < 7 else "ff8420", 1.2)
    brasa = P().caixa((5, 1, 2), (15, 3, 3), lambda x, y, z: "ff7a1e" if acaso(x, y) > .5 else "8a2a10", .8)
    return [corpo, fogo, brasa, P().bloco((-1, -1, 18), (21, 19, 21), c, 2), P().bloco((5, 5, 21), (15, 15, 30), c, 3), P().bloco((4, 4, 30), (16, 16, 33), c, 4), P(0, -5, 0).caixa((3, 0, 0), (17, 5, 2), mancha(c[1:4], 5))]


@icone()
def b_arco():
    """Mesa de madeira com um arco em pé e as flechas ao lado."""
    return mesa(MAD, 28, 16) + por(arco_em_pe(20), 11, 8, 12) + por(flecha_em_pe(15), 19, 6, 12) + por(flecha_em_pe(15), 24, 8, 12)


@icone()
def b_avancada():
    """Mesa comprida com a besta de um lado, o cadinho no meio e as flechas do outro."""
    cadinho = P(16, 6, 12).forma((0, 0, 0), (8, 8, 8), lambda x, y, z: math.hypot(x - 4, y - 4) < 3 + z * .2, lambda x, y, z: "ffb040" if z > 6.5 and math.hypot(x - 4, y - 4) < 3.2 else COB[2 + int(z) % 2])
    return mesa(MAD, 38, 16) + [cadinho] + por(besta_em_pe(), 8, 8, 12) + por(flecha_em_pe(15), 29, 6, 12) + por(flecha_em_pe(15, 0, 0, ("5e2a2a", "9a4444", "7c3434"), ("e8a077", "b8653c")), 34, 8, 12)


@icone()
def caixa_flechas():
    lados = [P().caixa(a, b, veio(MAD, 0, i)) for i, (a, b) in enumerate((((0, 0, 0), (18, 2, 12)), ((0, 16, 0), (18, 18, 12)), ((0, 2, 0), (2, 16, 12)), ((16, 2, 0), (18, 16, 12)), ((2, 2, 0), (16, 16, 3))))]
    cintas = [P().caixa((-1, -1, z), (19, 0, z + 2), ESC[2]) for z in (2, 8)]
    # De ponta para baixo, com as penas para fora.
    return lados + cintas + [P(x, y, 4).caixa((0, 0, 0), (1, 1, 17 + (x + y) % 3), ESC[2]).caixa((-1, 0, 11), (2, 1, 16), "cbb98f" if x % 2 else "e8dcb8") for x in (4, 7, 10, 13) for y in (4, 8, 12)]


@icone()
def b_forja():
    """Fogo de pedra com coifa de cobre e, na frente, a bigorna no toco."""
    c = "6f685c 857d6f 958d7e a59d8d b5ad9c".split()
    base = P(0, 5, 0).caixa((0, 0, 0), (18, 14, 10), lambda x, y, z: c[0] if z % 5 == 0 or (x + y + 4 * (z // 5 % 2)) % 9 == 0 else tom(c[1:], acaso((x + y) // 9, z // 5) * .7 + .3 * acaso(x, y, z)))
    fogo = P(0, 5, 0).caixa((3, 3, 10), (15, 11, 12), lambda x, y, z: ("e8601e", "ff9a3c", "ffd27a", "b83a18")[int(acaso(x, y, 5) * 3.9)])
    pes = [P(0, 5, 0).caixa((x, 11, 10), (x + 3, 14, 18), c[2]) for x in (0, 15)]
    coifa = P(0, 5, 0).forma((-1, -1, 17), (19, 15, 28), lambda x, y, z: abs(x - 9) < 10 - (z - 17) * .62 and abs(y - 7) < 8 - (z - 17) * .45, lambda x, y, z: COB[1] if z < 18.6 else "5f9a86" if z > 25 else COB[2 + int(acaso(int(x), int(z)) * 1.9)])
    toco = P(20, 1, 0).caixa((0, 0, 0), (7, 7, 7), lambda x, y, z: ESC[1 + int(acaso(x, y) * 1.9)])
    bigorna = P(17, 1, 7).caixa((4, 2, 0), (9, 5, 3), FER[1]).caixa((2, 0, 3), (12, 7, 6), FER[3]).caixa((-2, 2, 4), (2, 5, 6), FER[2])
    return [base, fogo, coifa, toco, bigorna] + pes


@icone()
def suporte_armas():
    paus = [P(x, 4, 0).caixa((0, 0, 0), (3, 3, 25), lambda i, j, k: ESC[1 + int(acaso(i, k // 3, x) * 1.9)]) for x in (0, 27)]
    armacao = paus + [P(-1, 4, 24).caixa((0, 0, 0), (32, 3, 3), ESC[2]), tabua_em(0, 0, 3, 30, 5, 2, 3, 0, MAD), tabua_em(1, 5, 14, 28, 2, 3, 4, 0, MAD)]
    espada_ = lambda x: P(x, 1, 5).caixa((0, 0, 0), (2, 1, 13), lambda i, j, k: FER[4] if i == 0 else FER[3]).caixa((-1, -1, 13), (3, 2, 14), COB[2]).caixa((0, 0, 14), (2, 1, 18), ESC[2])
    return armacao + por(escudo(), 3, 0, 6, s=.42) + por(escudo(), 16, 0, 6, s=.42) + [espada_(13), espada_(26)]


@icone()
def b_fundicao():
    """Tijolo preto, duas janelas de metal derretido, a torneira de cobre no meio e o estoque de chapa ao lado."""
    c = "2c2a31 3a383f 47444c 55515a 65616a".split()
    corpo = P(0, 4, 0).caixa((0, 0, 0), (22, 13, 20), lambda x, y, z: c[0] if z % 4 == 0 or (x + y + 4 * (z // 4 % 2)) % 8 == 0 else tom(c[1:], acaso((x + y + 4 * (z // 4 % 2)) // 8, z // 4) * .7 + .3 * acaso(x, y, z)))
    janela = lambda x, y, z: y < 1 and 11 <= z < 16 and (2 <= x < 8 or 14 <= x < 20)
    corpo.tirar(janela)
    metal = P(0, 4, 0).forma((2, 1, 11), (20, 2, 16), lambda x, y, z: x < 8 or x > 14, lambda x, y, z: "ffd27a" if acaso(int(x), int(z)) > .7 else "ff9a3c" if z > 13 else "e8601e", 1.1)
    torneira = P(0, 0, 0).caixa((10, 1, 9), (12, 5, 11), COB[3]).caixa((6, 1, 8), (16, 3, 10), COB[2]).caixa((6, 1, 6), (8, 3, 8), COB[3]).caixa((14, 1, 6), (16, 3, 8), COB[3])
    barras = [P(1 + 7 * i, -2, 0).caixa((0, 0, 0), (6, 5, 3), lambda i, j, k: FER[4] if k == 2 else FER[2]) for i in range(3)]
    cofre = P(23, 3, 0).caixa((0, 0, 1), (7, 14, 22), lambda i, j, k: FER[3] if k % 7 == 1 or i in (0, 6) else FER[1]).caixa((2, -1, 5), (5, 0, 17), lambda i, j, k: FERRUGEM[int(acaso(i, k) * 3.9)] if i != 3 else FER[0])
    return [corpo, metal, torneira, cofre, P(0, 4, 0).bloco((-1, -1, 20), (23, 14, 22), ESC + ["7d5a40"], 2), P(0, 4, 0).bloco((3, 3, 22), (10, 10, 29), c, 3)] + barras


@icone()
def estrado_barras():
    ripas = [tabua_em(0, 5 * i, 3, 22, 4, 2, i, 0, MAD) for i in range(4)] + [tabua_em(x, 0, 0, 3, 19, 3, x, 1, ESC + ["7d5a40"]) for x in (1, 10, 18)]
    uma = lambda x, y, z, cores: P(x, y, z).caixa((0, 0, 0), (10, 4, 3), lambda i, j, k: cores[4] if k == 2 and (j == 0 or i == 0) else cores[3] if k == 2 else cores[1 + (i + j) % 2])
    ferro = [uma(0, 5 * i, 5, FER) for i in range(4)] + [uma(0, 2.5 + 5 * i, 8.4, FER) for i in range(3)] + [uma(0, 5 + 5 * i, 11.8, FER) for i in range(2)]
    return ripas + ferro + [uma(12, 5 * i, 5, COB) for i in range(4)] + [uma(12, 2.5 + 5 * i, 8.4, COB) for i in range(2)]


@icone()
def b_corda():
    """A máquina: postes e viga de tronco, roda grande, corda enrolada, rolo de pano e a calha de folhas."""
    casca = "4a3220 6b4a30 80604a 99775a".split()

    def pau(a, b, s):
        return P().caixa(a, b, lambda x, y, z: casca[int(acaso(x // 2, y + z // 3, s) * 3.9)])
    centro = lambda x, z: math.hypot(x - 21, z - 13)
    roda = P().forma((13, 9, 5), (29, 11, 21), lambda x, y, z: 5.6 < centro(x, z) < 7.8 or centro(x, z) < 1.8 or (centro(x, z) < 6 and (abs(x - 21) < 1 or abs(z - 13) < 1)), lambda x, y, z: MAD[3] if centro(x + .5, z + .5) > 5.6 else MAD[2])
    armacao = [pau((2, 11, 0), (5, 14, 26), 1), pau((27, 11, 0), (30, 14, 26), 2), pau((-1, 11, 25), (33, 14, 28), 3), tabua_em(1, 13, 17, 30, 2, 2, 5, 0, MAD), tabua_em(0, 2, 6, 31, 4, 2, 6, 0, MAD), tabua_em(0, 6, 6, 31, 4, 2, 7, 0, MAD)]
    return armacao + [roda] + por(corda(), 2, 10, 15, rx=90, s=.62) + por(tecido(), 1, 4, 8, s=.62) + por(fibra(), 7, -6, 0, rz=30, s=.6)


@icone()
def tecido():
    """Pano enrolado, com as duas faixas da bancada."""
    pano, faixa = "38321a 4a4222 5a5029 6d6236 847744".split(), "8a4520 ab5a28 c87238".split()

    def cor(x, y, z):
        y, z = y - 6.5, z - 6.5
        r, a = math.hypot(y, z), math.atan2(z, y)
        if x in (0, 25):
            return pano[0] if int(r + a / math.tau * 2) % 2 else pano[4]
        tons = faixa if x in (4, 5, 20, 21) else pano[1:4]
        return tons[(x + int((a + 4) * 3)) % 2 + (1 if z > 3 else 0)]
    rolo = P().forma((0, 0, 0), (26, 14, 14), lambda x, y, z: math.hypot(y - 7, z - 7) < 6.7, cor)
    # A ponta solta do pano.
    ponta = P().caixa((1, -4, 0), (25, 5, 1), lambda x, y, z: (faixa if x in (4, 5, 20, 21) else pano[1:4])[1 + (x + y) % 2])
    return [rolo, ponta]


@icone()
def estrado():
    ripas = [tabua_em(0, 5 * i, 3, 22, 4, 2, i, 0, MAD) for i in range(4)] + [tabua_em(x, 0, 0, 3, 19, 3, x, 1, ESC + ["7d5a40"]) for x in (1, 10, 18)]
    return ripas + [P().bloco((1, 1, 5), (11, 7, 11), PED), P().bloco((1, 8, 5), (11, 14, 11), PED, 1), P().bloco((3, 3, 11), (9, 13, 17), PED, 2)] + por(monte([lambda i: mancha(PEDRINHA, i, .1)]), 16, 10, 5, s=.3)


@icone()
def deposito():
    e = ESC + ["7d5a40"]
    return [tabua_em(0, y, 0, 24, 3, 2, y, 0, e) for y in (2, 15)] + [tabua_em(x, y, 0, 2, 2, 17, x + y, 2, CLARA) for x in (0, 22) for y in (0, 18)] + [tora_em(3, 0.5 + 9 * i, 2, 18, i) for i in range(2)] + [tabua_em(3, 2 + 5 * i, 11, 18, 4, 2, i, 0, MAD) for i in range(3)] + [tabua_em(4, 4 + 5 * i, 13, 16, 4, 2, 5 + i, 0, CLARA) for i in range(2)]


@icone()
def fogueira():
    pedras = [P(9 + math.cos(k * math.tau / 9) * 8, 9 + math.sin(k * math.tau / 9) * 8, 0, rz=k * 40).caixa((-2, -2, 0), (3, 2, 4), mancha(PEDRINHA, k)) for k in range(9)]
    toras = [P(9, 9, 1, rz=a, ry=-18).caixa((-7, -1, 0), (7, 2, 3), veio(CASCA, 0, a)) for a in (20, 80, 140)]
    fogo = P().forma((3, 3, 3), (15, 15, 20), lambda x, y, z: math.hypot(x - 9, y - 9) < 5.4 * (1 - (z - 3) / 17) + 1.6 * acaso(int(x), int(y)) - .4, lambda x, y, z: "fff0a0" if z < 7 else "ffc23c" if z < 12 else "ff8420", .35)
    return pedras + toras + [fogo]


def porta_ferragens():
    p, q, f = folha_de_porta(13, 22)
    f.caixa((0, -1, 10), (13, 0, 12), lambda i, j, k: FER[4] if i % 5 == 2 and k % 2 == 0 else FER[1]).caixa((6, -1, 2), (7, 0, 20), FER[2])
    return [p, q, f, P().caixa((9, -2, 8), (12, 0, 14), COB[3]).caixa((10, -3, 10), (11, -2, 12), COB[1])]


# Nome do arquivo no mod, quando não é o da função.
NOMES = {"bloco": "bloco_pedra", "batata": "batata_geodo", "semente": "lasca_coracao", "cama": "posto_cama", "arvore": "posto_coracao", "casulo": "posto_casulo",
         "g_guardar": "posto_armazem", "estrado": "posto_estrado", "deposito": "posto_deposito_madeira", "fogueira": "posto_fogueira", "b_serra": "posto_serraria", "b_forno": "posto_fornalha",
         "b_fundicao": "posto_fundicao", "estrado_barras": "posto_estrado_barras", "b_forja": "posto_armeiro", "suporte_armas": "posto_suporte_armas", "b_corda": "posto_bancada", "b_arco": "posto_bancada_arco", "b_avancada": "posto_bancada_avancada", "caixa_flechas": "posto_caixa_flechas", "p_porta": "posto_porta_madeira", "porta_ferragens": "posto_porta_ferragens", "p_portao": "posto_portao_reforcado", "p_ponte": "ponte",
         "p_parede": "grupo_madeira", "g_toras": "grupo_construcao_madeira", "p_parede_fina": "forma_parede_madeira", "g_casa": "grupo_moradia", "g_oficina": "grupo_oficina", "g_defesa": "grupo_defesa"}
# Peças de construir que são de pedra: a forma leva o nome do id.
NOMES |= {"p_" + n: "forma_" + n for n in "duplo inteiro escada coluna meio_arco ameia ameia_dupla ameia_canto parapeito mao_francesa escada_canto escada_canto_dentro escada_caracol ponta_redonda quina_redonda quarto_redondo piso_pedra piso_madeira toras toras_em_pe".split()}


NOMES |= {"p_viga_2": "forma_viga_2", "p_viga_madeira_2": "forma_viga_madeira_2"}


# ---- Fotografia ----

def linear(h):
    return tuple((v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4) for v in (int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)))


LADOS = [((1, 0, 0), ((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1))), ((-1, 0, 0), ((0, 1, 0), (0, 0, 0), (0, 0, 1), (0, 1, 1))), ((0, 1, 0), ((1, 1, 0), (0, 1, 0), (0, 1, 1), (1, 1, 1))),
         ((0, -1, 0), ((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1))), ((0, 0, 1), ((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1))), ((0, 0, -1), ((0, 1, 0), (1, 1, 0), (1, 0, 0), (0, 0, 0)))]


def malha(partes, giro):
    pts, faces, cores, brilho = [], [], [], []
    g = Matrix.Rotation(math.radians(giro), 4, "Z")
    for p in partes:
        m = g @ p.m
        for (x, y, z), (c, b) in p.d.items():
            cor = linear(c)
            for (dx, dy, dz), cantos in LADOS:
                if (x + dx, y + dy, z + dz) in p.d:
                    continue
                n = len(pts)
                pts += [m @ Vector((x + i, y + j, z + k)) for i, j, k in cantos]
                faces.append((n, n + 1, n + 2, n + 3))
                cores += [(*cor, 1)] * 4
                brilho += [(b, b, b, 1)] * 4
    me = bpy.data.meshes.new("icone")
    me.from_pydata(pts, [], faces)
    for nome, dados in (("Cor", cores), ("Brilho", brilho)):
        me.color_attributes.new(nome, "FLOAT_COLOR", "CORNER").data.foreach_set("color", [v for c in dados for v in c])
    return me


def material():
    m = bpy.data.materials.new("cubinho")
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    b = n["Principled BSDF"]
    b.inputs["Roughness"].default_value = .72
    b.inputs["Specular IOR Level"].default_value = .25
    c, e = n.new("ShaderNodeVertexColor"), n.new("ShaderNodeVertexColor")
    c.layer_name, e.layer_name = "Cor", "Brilho"
    l.new(c.outputs["Color"], b.inputs["Base Color"])
    l.new(c.outputs["Color"], b.inputs["Emission Color"])
    l.new(e.outputs["Color"], b.inputs["Emission Strength"])
    return m


def fotografar(pasta, nomes):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cena = bpy.context.scene
    cena.render.engine = "CYCLES"
    cena.cycles.samples, cena.cycles.use_denoising, cena.cycles.max_bounces = 48, True, 4
    cena.render.threads_mode, cena.render.threads = "FIXED", 4
    cena.render.film_transparent, cena.view_settings.view_transform = True, "Standard"
    cena.render.resolution_x = cena.render.resolution_y = 256
    cena.render.image_settings.color_mode = "RGBA"
    cena.world = bpy.data.worlds.new("w")
    cena.world.use_nodes = True
    cena.world.node_tree.nodes["Background"].inputs[0].default_value = (.78, .84, 1, 1)
    cena.world.node_tree.nodes["Background"].inputs[1].default_value = .62
    for nome, forca, cor, giros in (("chave", 3.6, (1, .93, .8), (48, 0, -22)), ("lado", .9, (1, .8, .6), (62, 0, 78))):
        d = bpy.data.lights.new(nome, "SUN")
        d.energy, d.color, d.angle = forca, cor, .12
        o = bpy.data.objects.new(nome, d)
        o.rotation_euler = [math.radians(v) for v in giros]
        cena.collection.objects.link(o)
    cam = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    cam.data.type = "ORTHO"
    cena.collection.objects.link(cam)
    cena.camera = cam
    olhar = Vector((-1, 1, -.82)).normalized()
    cam.rotation_euler = olhar.to_track_quat("-Z", "Y").to_euler()
    base = cam.rotation_euler.to_matrix()
    mat = material()
    for nome in nomes:
        f, giro = ICONES[nome]
        me = malha(f(), giro)
        me.materials.append(mat)
        o = bpy.data.objects.new(nome, me)
        cena.collection.objects.link(o)
        q = [base.inverted() @ v.co for v in me.vertices]
        a, b = [min(v[i] for v in q) for i in (0, 1)], [max(v[i] for v in q) for i in (0, 1)]
        cam.location = base @ Vector(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, max(v[2] for v in q) + 50))
        cam.data.ortho_scale = max(b[0] - a[0], b[1] - a[1]) * 1.05
        cena.render.filepath = f"{pasta}/{NOMES.get(nome, nome)}.png"
        bpy.ops.render.render(write_still=True)
        bpy.data.objects.remove(o)
    print("ICONES", len(nomes))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    nomes = list(ICONES)
    if len(args) > 1:
        if "/" in args[1]:
            i, n = map(int, args[1].split("/"))
            nomes = nomes[i::n]
        else:
            nomes = args[1].split(",")
    fotografar(os.path.abspath(args[0]), nomes)
