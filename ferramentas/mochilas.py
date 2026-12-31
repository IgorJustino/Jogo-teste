"""O que o Gelmo leva nas costas: o shoiko (armação de madeira, para pedra, toras e tábuas) e o cesto de bambu (o que é solto).

Para o jogo: blender --background --factory-startup --python ferramentas/mochilas.py -- godot/modelos/shoiko.glb   (e outra vez com cesto.glb)
Fotos: blender --background --factory-startup --python ferramentas/mochilas.py -- pasta [shoiko|cesto|pecas|andando carga vista] [rascunho]
Tudo é medido no espaço do Gelmo em repouso, e BLOCO converte.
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
import armazem as z
import equipamentos as e
import gelmo as g

BLOCO = 1 / g.ESCALA  # Um bloco do terreno, no espaço do Gelmo.
K = BLOCO / 2  # As texturas de madeira foram feitas para peças de 2.
PALHA, CORDA = "c9a963", "b8935a"
BAMBU, BAMBU_CLARO, BAMBU_ESCURO = "b59a55", "cdb572", "8a7038"
PISO, FUNDO = .43, -.4  # Onde a carga pousa no shoiko: altura e face da frente.
LARGURA_DO_FEIXE = .92
# Comprimento de cada carga, em blocos. A pedra tem o mesmo tamanho em todo lugar; toras e tábuas ficam em feixes curtos.
TAMANHO = {"pedra": 2, "toras": 1.2, "tabuas": 1.2}


# ---- Formas ----

def spline(pontos, t):
    """Curva suave que passa por todos os pontos; t vai de 0 a 1."""
    q = t * (len(pontos) - 1)
    i = min(int(q), len(pontos) - 2)
    f = q - i
    a, b, c, d = (pontos[max(0, min(len(pontos) - 1, i + k))] for k in (-1, 0, 1, 2))
    return .5 * ((2 * b) + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f ** 3)


def fita(p, centros, normais, meia, grossa, cor, fechada=False, contraste=.18):
    """Tira chata que segue uma linha, deitada sobre a superfície de normal dada. meia e grossa podem variar por ponto."""
    bm, aneis, n = bmesh.new(), [], len(centros)
    for i, (co, normal) in enumerate(zip(centros, normais)):
        antes, depois = (centros[(i + d) % n] if fechada else centros[max(0, min(n - 1, i + d))] for d in (-1, 1))
        rumo = (depois - antes).normalized()
        fora = (normal - rumo * normal.dot(rumo)).normalized()
        lado = rumo.cross(fora)
        m, h = (v(i) if callable(v) else v for v in (meia, grossa))
        aneis.append([bm.verts.new(co + lado * m * a + fora * h * b) for a, b in ((-1, -.4), (-.8, 1), (.8, 1), (1, -.4), (.8, -1), (-.8, -1))])
    for i in range(n if fechada else n - 1):
        a, b = aneis[i], aneis[(i + 1) % n]
        for k in range(6):
            bm.faces.new((a[k], a[(k + 1) % 6], b[(k + 1) % 6], b[k]))
    if not fechada:
        bm.faces.new(aneis[0])
        bm.faces.new(aneis[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    p.por(bm, cor, contraste=contraste, vinco=60)


def alcas(p, topo, baixo, leve=False):
    """Duas alças de palha trançada: saem de trás, passam sobre o ombro, descem pelo peito e voltam por baixo do braço."""
    for lado in (1, -1):
        pontos, normais = [], []
        for graus, altura, folga in ((138, .95, .035), (100, .985, .04), (62, .93, .035), (47, .82, .03), (50, .7, .03), (68, .59, .03), (98, .52, .03), (128, .48, .03)):
            co, fora = g.na_pele(graus * lado, altura, folga)
            if graus in (100, 138):
                fora = (fora * .5 + Vector((0, 0, 1))).normalized()
            pontos.append(co)
            normais.append(fora)
        de, ate = Vector((topo[0] * lado, *topo[1:])), Vector((baixo[0] * lado, *baixo[1:]))
        pontos, normais = [de, *pontos, ate], [Vector((0, .3, 1)), *normais, Vector((lado, 0, -.5))]
        n = 26 if leve else 110
        linha = [spline(pontos, i / n) for i in range(n + 1)]
        fora = [spline(normais, i / n).normalized() for i in range(n + 1)]
        # Larga no ombro e fina nas pontas; os gomos fazem a trança.
        larga = lambda i: .018 + .024 * math.sin(math.pi * min(1, i / n * 1.35)) ** .8 if i / n < .74 else .018
        gomo = lambda i: 0 if leve else math.sin(i * 1.7)
        fita(p, linha, fora, lambda i: larga(i) * (1 + .07 * gomo(i)), lambda i: .012 * (1 + .35 * gomo(i)), PALHA, contraste=.25)


def esteira(p, meia):
    """Almofada de palha que acompanha a curva das costas e preenche o vão até a carga."""
    linhas = []
    for k in range(13):
        h = .47 + k * .037
        y = g.na_pele(180, h, .012)[0].y - .018
        linhas.append(Vector((0, y, h)))
        p.por(e.tubo([(-meia, y - .012, h), (0, y, h + .003 * (-1) ** k), (meia, y - .012, h)], [.02, .022, .02], 8), PALHA if k % 2 else "b99650", contraste=.25)
    for x in (-.09, .09):
        fita(p, [v + Vector((x, .019, 0)) for v in linhas], [Vector((0, 1, 0))] * 13, .008, .006, CORDA)
    # Presa em cima e embaixo por cordinhas.
    for lado in (1, -1):
        for v in (linhas[0], linhas[-1]):
            p.por(e.tubo([v + Vector((lado * meia, -.01, 0)), Vector((lado * (meia + .01), -.375, v.z + .01))], [.009, .009], 6), CORDA)


ALTURAS_DA_CORDA = {"pedra": (.7, 1.2), "toras": (.68, 1.12), "tabuas": (.68, 1.12)}


# ---- O shoiko ----

class Montagem:
    """Junta malhas com lugar próprio, todas presas ao peito."""

    def __init__(self):
        self.objetos = []
        self.vigas = []

    def por(self, malha, m=None):
        o = bpy.data.objects.new(malha.name, malha)
        bpy.context.collection.objects.link(o)
        self.objetos.append((o, m or Matrix.Identity(4)))

    def pintar(self, armadura, lugar):
        for o, m in self.objetos:
            o.matrix_world = armadura.matrix_world @ lugar @ m


def viga(monte, a, b, larga, alta, semente, cor="8f6136", clara="b98550"):
    """Peça de madeira gasta de a até b. larga fica na horizontal."""
    a, b = Vector(a), Vector(b)
    rumo = (b - a).normalized()
    lado = (Vector((0, 0, 1)) if abs(rumo.z) < .8 else Vector((0, 1, 0))).cross(rumo).normalized()
    cima = rumo.cross(lado)
    giro = Matrix((rumo, lado, cima)).transposed().to_4x4()
    malha = z.caixa_gasta(f"viga{semente}", bpy.data.materials["madeira"], ((b - a).length / K, larga / K, alta / K), .014, semente, cor, clara, .08)
    lugar = Matrix.Translation((a + b) / 2) @ giro
    monte.vigas.append(lugar @ Matrix.Diagonal(((b - a).length, larga, alta, 1)))
    monte.por(malha, lugar @ Matrix.Scale(K, 4))


def shoiko(monte):
    def poste(h):
        return .205 - .05 * (h - .28) / 1.0
    for lado in (1, -1):
        viga(monte, (lado * poste(.26), -.375, .26), (lado * poste(1.3), -.375, 1.3), .05, .045, 200 + lado)
        viga(monte, (lado * .165, -.345, PISO - .045), (lado * .165, -.95, PISO - .02), .045, .05, 210 + lado)
        # A mão-francesa que aguenta o peso da prateleira.
        viga(monte, (lado * .172, -.385, .275), (lado * .165, -.62, PISO - .06), .034, .034, 220 + lado, "7a4f2b")
    for k, h in enumerate((.36, .62, .9, 1.18)):
        viga(monte, (-poste(h) - .035, -.375, h), (poste(h) + .035, -.375, h), .03, .05, 230 + k, "7a4f2b")
    for k, y in enumerate((-.47, -.68, -.89)):
        viga(monte, (-.235, y, PISO - .012), (.235, y, PISO - .012), .1, .024, 240 + k)

    def palha(p):
        esteira(p, .165)
        # Amarras nos encontros das madeiras.
        for lado in (1, -1):
            for h in (.36, .62, .9, 1.18):
                for d in (-.017, 0, .017):
                    x = lado * poste(h)
                    volta = [Vector((x + math.cos(a) * .042 + d * .6, -.375 + math.sin(a) * .04, h + d + math.cos(a) * .012 * lado)) for a in (i * math.tau / 12 for i in range(12))]
                    p.por(e.tubo(volta, [.0095] * 12, 6, True), CORDA)
        alcas(p, (.15, -.36, .93), (.2, -.36, .4))
    monte.por(z.malha("palha", bpy.data.materials["liso"], palha))


class Costas:
    """Uma carga em pé atrás do Gelmo: as malhas, a meia largura e o fundo, já no tamanho dele."""

    def __init__(self, armazem, tipo, vezes):
        k = vezes * BLOCO / 2  # As peças do armazém medem 2, e no estrado 1 bloco.
        # O feixe cresce no comprimento e quase nada na largura, para caber na porta de 1 bloco.
        grosso = 1 if tipo == "pedra" else LARGURA_DO_FEIXE / vezes
        em_pe = Matrix.Rotation(-math.pi / 2, 4, "Y")
        partes = []
        if tipo == "pedra":
            self.meia, fundo = .5 * k, 1.0 * k
            partes.append((armazem.blocos[0], Matrix.Identity(4)))
        elif tipo == "toras":
            self.meia, fundo = .93 * k, .92 * k
            for i, x in enumerate((-.465, .465)):
                partes.append((armazem.toras[i], Matrix.Translation((x, 0, 0)) @ Matrix.Rotation(i * 2.1, 4, "Z")))
        else:
            # Oito tábuas: duas de largura e quatro de fundo.
            self.meia, fundo = 1.0 * k, .89 * k
            for i in range(8):
                x, y = (-.5, .5)[i % 2], (i // 2 - 1.5) * .222
                partes.append((armazem.tabuas[i % len(armazem.tabuas)], Matrix.Translation((x, y, random.Random(i).uniform(-.03, .03))) @ Matrix.Rotation(math.pi / 2, 4, "Z")))
        self.meia, fundo = self.meia * grosso, fundo * grosso
        aperta = Matrix.Diagonal((grosso, grosso, 1, 1))
        self.fundo = fundo
        self.objetos = []
        for malhas, m in partes:
            for malha in malhas if isinstance(malhas, list) else [malhas]:
                o = bpy.data.objects.new(malha.name, malha)
                bpy.context.collection.objects.link(o)
                self.objetos.append((o, Matrix.Translation((0, 0, k)) @ Matrix.Scale(k, 4) @ aperta @ m @ em_pe))

    @staticmethod
    def volta(meia, funda, canto, h):
        """Contorno de cantos redondos, por onde a corda passa."""
        pontos = []
        for q, (sx, sy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
            for i in range(7):
                a = (q + i / 6) * math.pi / 2
                pontos.append(Vector((sx * (meia - canto) + math.cos(a) * canto, sy * (funda - canto) + math.sin(a) * canto, h)))
        return pontos


def amarrar(monte, meia, fundo, alturas):
    """Corda em volta da carga e dos postes, com um nó de lado."""
    frente, tras = -.345, FUNDO - fundo - .012
    larga, funda = max(meia, .19) + .014, (frente - tras) / 2

    def corda(p):
        for h in alturas:
            for d in (-.017, .017):
                volta = [Vector((v.x, v.y + (frente + tras) / 2, v.z)) for v in Costas.volta(larga, funda, .04, h + d)]
                p.por(e.tubo(volta, [.0135] * len(volta), 8, True), CORDA)
            no = Vector((larga, (frente + tras) / 2, h))
            p.por(g.bola(no, .032, 2), CORDA)
            for s in (-1, 1):
                p.por(e.tubo([no, no + Vector((.022, .03 * s, -.03)), no + Vector((.014, .045 * s, -.11))], [.011, .011, .008], 6), CORDA)
    monte.por(z.malha("amarra", bpy.data.materials["liso"], corda))


def barras_no_shoiko(marcar, prontos, tinta):
    """Os lugares das quatro barras e a corda de cada quantidade. As medidas são as de fundicao.py."""
    import fundicao as fu

    class Lugares:
        def __init__(self):
            self.feitos = []

        def por(self, malha, matriz=None):
            self.feitos.append((malha, matriz))
    vazias = type("Vazias", (), {"feitas": {"ferro": [None] * fu.CARGA}})
    bpy.data.materials.get("liso") or g.criar_material("liso")
    cheio, e.tubo = e.tubo, lambda pontos, raios, *_: g.tubo(pontos, raios, 5)
    for n in range(1, fu.CARGA + 1):
        feito = Lugares()
        fu.carga_nas_costas(feito, vazias, "ferro", n)
        corda = bpy.data.objects.new(f"CordaBarra{n}", feito.feitos[-1][0])
        bpy.context.collection.objects.link(corda)
        corda.data.materials.clear()
        corda.data.materials.append(tinta)
        prontos.append(corda)
    e.tubo = cheio
    for i, (_, m) in enumerate(feito.feitos[:-1]):
        marcar(f"LugarBarra{i}", m)


def corda_leve(p, meia, fundo, alturas):
    frente, tras = -.345, FUNDO - fundo - .012
    larga, funda = max(meia, .19) + .014, (frente - tras) / 2
    for h in alturas:
        for d in (-.017, .017):
            volta = [Vector((v.x, v.y + (frente + tras) / 2, v.z)) for v in Costas.volta(larga, funda, .04, h + d)][::3]
            p.por(g.tubo([*volta, volta[0]], [.0135] * (len(volta) + 1), 5), CORDA)
        p.por(g.bola((larga, (frente + tras) / 2, h), .032, 1), CORDA)


def carregado(armazem, tipo):
    monte = Montagem()
    shoiko(monte)
    if tipo != "vazio":
        carga = Costas(armazem, tipo, TAMANHO[tipo])
        for o, m in carga.objetos:
            if o.name.startswith("corda"):
                bpy.data.objects.remove(o)
            else:
                monte.objetos.append((o, Matrix.Translation((0, FUNDO - carga.fundo / 2, PISO)) @ m))
        amarrar(monte, carga.meia, carga.fundo, ALTURAS_DA_CORDA[tipo])
    return monte


# ---- O cesto ----

CESTO_BAIXO, CESTO_ALTO = .36, 1.06


def parede(a, h, folga=0.0):
    """Seção de cantos redondos, que abre para cima. As costas do Gelmo encostam no lado reto."""
    f = (h - CESTO_BAIXO) / (CESTO_ALTO - CESTO_BAIXO)
    abre = .72 + .28 * f ** .8
    rx, ry = .36 * abre + folga, .27 * abre + folga
    co, se = math.cos(a), math.sin(a)
    quina = (abs(co) ** 3.2 + abs(se) ** 3.2) ** (-1 / 3.2)
    return Vector((co * quina * rx, -.355 - .27 * abre + se * quina * ry, h))


def cesto(monte, armazem, tipo):
    varas, linhas = 28, 17

    def trama(p):
        """Tiras deitadas que passam por fora e por dentro das varas em pé."""
        passo = (CESTO_ALTO - CESTO_BAIXO) / linhas
        def normal(a, h):
            q = parede(a + .02, h) - parede(a - .02, h)
            return Vector((q.y, -q.x, 0)).normalized()
        voltas = varas * 4
        for k in range(linhas):
            h = CESTO_BAIXO + (k + .5) * passo
            angulos = [i * math.tau / voltas for i in range(voltas)]
            centros = [parede(a, h, .009 * math.cos(a * varas / 2 + k * math.pi)) for a in angulos]
            cor = (BAMBU, BAMBU_CLARO, BAMBU, "a98c49")[k % 4] if k not in (5, 11) else BAMBU_ESCURO
            fita(p, centros, [normal(a, h) for a in angulos], passo * .46, .0045, cor, True)
        for i in range(varas):
            a = i * math.tau / varas
            hs = [CESTO_BAIXO + (CESTO_ALTO - CESTO_BAIXO) * q / (linhas * 2) for q in range(linhas * 2 + 1)]
            linha = [parede(a, h, -.009 * math.cos(i * math.pi + ((h - CESTO_BAIXO) / passo - .5) * math.pi)) for h in hs]
            fita(p, linha, [normal(a, h) for h in hs], .0135, .0045, BAMBU_CLARO if i % 2 else BAMBU)
        # Boca e pé: duas voltas de bambu grosso, amarradas.
        for h, r in ((CESTO_ALTO, .021), (CESTO_ALTO - .036, .015), (CESTO_BAIXO + .005, .02)):
            p.por(e.tubo([parede(i * math.tau / 48, h, .006) for i in range(48)], [r] * 48, 10, True), BAMBU_CLARO if r > .02 else BAMBU_ESCURO)
        for i in range(24):
            a = i * math.tau / 24
            b = a + .06
            meio = [parede(a, CESTO_ALTO + .02, .012), parede(a, CESTO_ALTO, .034), parede(b, CESTO_ALTO - .036, .028), parede(b, CESTO_ALTO - .056, .008)]
            p.por(e.tubo(meio, [.0065] * 4, 5), CORDA)
        # Varas de canto, que descem abaixo do fundo e servem de pé.
        for a in (.76, 2.38, 3.9, 5.52):
            p.por(e.tubo([parede(a, CESTO_BAIXO, .016) - Vector((0, 0, .07)), parede(a, .7, .018), parede(a, CESTO_ALTO - .02, .018)], [.0165] * 3, 8), BAMBU_ESCURO)
        esteira(p, .165)
        alcas(p, (.17, -.37, .97), (.2, -.37, .42))
    monte.por(z.malha("trama", bpy.data.materials["liso"], trama))

    def forro(p):
        # O escuro de dentro, para não se ver através da trama.
        bm = bmesh.new()
        aneis = [[bm.verts.new(parede(i * math.tau / 32, h, -.02)) for i in range(32)] for h in (CESTO_BAIXO, .6, .85, CESTO_ALTO - .06)]
        for a, b in zip(aneis, aneis[1:]):
            for i in range(32):
                bm.faces.new((a[i], a[(i + 1) % 32], b[(i + 1) % 32], b[i]))
        bm.faces.new(aneis[0][::-1])
        bm.faces.new(aneis[-1])
        p.por(bm, "4a3a20")
    monte.por(z.malha("forro", bpy.data.materials["liso"], forro))
    if tipo == "vazio":
        return
    # O material em monte na boca, maior no meio.
    sorte = random.Random(5)
    malhas, tam, quantos = {"pedra": (armazem.pedrinhas, .062, 85), "ferro": (armazem.ferros, .062, 85),
                            "cristal": (armazem.cristais, .078, 60), "folha": (armazem.folhas, .23, 170)}[tipo]
    centro = parede(0, CESTO_ALTO).lerp(parede(math.pi, CESTO_ALTO), .5)
    for k in range(quantos):
        r, a = math.sqrt((k + .5) / quantos), k * 2.39996
        borda = parede(a, CESTO_ALTO, -.055 if tipo != "folha" else -.02) - centro
        alto = .13 * (1 - r * r) + (.012 if tipo != "folha" else .035)
        lugar = centro + borda * r + Vector((0, 0, alto - .02 + sorte.uniform(-.012, .012)))
        if tipo == "cristal":
            giro = Matrix.Rotation(a, 4, "Z") @ Matrix.Rotation(-math.radians(sorte.uniform(15, 80)), 4, "Y")
        elif tipo == "folha":
            giro = Matrix.Rotation(a + sorte.uniform(-.8, .8), 4, "Z") @ Matrix.Rotation(sorte.uniform(-.5, .35), 4, "Y") @ Matrix.Rotation(sorte.uniform(-.5, .5), 4, "X")
        else:
            giro = Matrix.Rotation(sorte.uniform(0, 6), 4, "Z") @ Matrix.Rotation(sorte.uniform(0, 6), 4, "X")
        monte.por(malhas[k % len(malhas)], Matrix.Translation(lugar) @ giro @ Matrix.Scale(tam * sorte.uniform(.8, 1.2), 4))


# ---- Pose ----

def pose(p, t, andando=True):
    """A pose do jogo. Devolve onde fica a carga, que pende do osso dela."""
    (g.andar_mochila if andando else g.parado_mochila)(p, t)
    return p.ate("carga")


# ---- Versões leves, para o jogo ----

def almofada(p, meia):
    """A esteira de palha, em poucas faces."""
    bm, frente, tras = bmesh.new(), [], []
    alturas, lados = (.45, .56, .67, .78, .89, .935), (-1, -.5, 0, .5, 1)
    for h in alturas:
        y = g.na_pele(180, h, .012)[0].y - .018
        frente.append([bm.verts.new((x * meia, y + .02 - .012 * x * x, h)) for x in lados])
        tras.append([bm.verts.new((x * meia, y - .024 - .012 * x * x, h)) for x in lados])
    for lado in (frente, tras):
        for a, b in zip(lado, lado[1:]):
            for i in range(4):
                bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
    contorno = lambda l: [*l[0], *(f[-1] for f in l[1:-1]), *l[-1][::-1], *(f[0] for f in l[-2:0:-1])]
    a, b = contorno(frente), contorno(tras)
    for i in range(len(a)):
        k = (i + 1) % len(a)
        bm.faces.new((a[i], a[k], b[k], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    p.por(bm, PALHA)


def shoiko_leve(p, monte):
    for m in monte.vigas:
        p.por(caixa_em(m), "8f6136")
    almofada(p, .175)
    alcas(p, (.15, -.36, .93), (.2, -.36, .4), True)


def caixa_em(m):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1, matrix=m)
    return bm


def cesto_leve(p):
    lados = 24
    volta = lambda h, folga: [parede(i * math.tau / lados, h, folga) for i in range(lados)]
    bm = bmesh.new()
    # Por fora de baixo para cima, dobra na boca e desce por dentro.
    aneis = [[bm.verts.new(v) for v in volta(h, folga)] for h, folga in ((CESTO_BAIXO, .008), (.55, .008), (.8, .008), (CESTO_ALTO, .008), (CESTO_ALTO, -.018), (.8, -.022), (CESTO_BAIXO + .04, -.022))]
    for a, b in zip(aneis, aneis[1:]):
        for i in range(lados):
            bm.faces.new((a[i], a[(i + 1) % lados], b[(i + 1) % lados], b[i]))
    bm.faces.new(aneis[0][::-1])
    bm.faces.new(aneis[-1])
    p.por(bm, BAMBU)
    boca = volta(CESTO_ALTO - .012, .008)
    p.por(g.tubo([*boca, boca[0]], [.03] * (lados + 1), 6), BAMBU_CLARO)
    for a in (.76, 2.38, 3.9, 5.52):
        p.por(g.tubo([parede(a, CESTO_BAIXO, .016) - Vector((0, 0, .07)), parede(a, .7, .02), parede(a, CESTO_ALTO - .04, .02)], [.018] * 3, 5), BAMBU_ESCURO)
    almofada(p, .175)
    alcas(p, (.17, -.37, .97), (.2, -.37, .42), True)


def exportar(caminho):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    nome = os.path.basename(caminho).split(".")[0].capitalize()
    armazem, monte, prontos = z.Armazem(), Montagem(), []

    def marcar(nome, matriz):
        o = bpy.data.objects.new(nome, None)
        bpy.context.collection.objects.link(o)
        o.matrix_world = matriz
        prontos.append(o)

    tinta = g.criar_material("Corda")
    if nome == "Shoiko":
        shoiko(monte)
        montar = lambda p: shoiko_leve(p, monte)
        # Quantas peças por camada: a corda aperta o que há, da camada encostada nas costas para trás.
        for tipo, peca, por_camada in (("pedra", "Pedra", 1), ("toras", "Tora", 2), ("tabuas", "Tabua", 2)):
            carga = Costas(armazem, tipo, TAMANHO[tipo])
            vistos, camadas = {}, 0
            for o, m in carga.objetos:
                vistos.setdefault(tuple(round(v, 5) for linha in m for v in linha), m)
                bpy.data.objects.remove(o)
            lugares = list(vistos.values())
            camadas = len(lugares) // por_camada
            for k, m in enumerate(lugares):
                # Em Costas, a última camada é a da frente: conta ao contrário.
                camada, coluna = divmod(k, por_camada)
                marcar(f"Lugar{peca}{(camadas - 1 - camada) * por_camada + coluna}", Matrix.Translation((0, FUNDO - carga.fundo / 2, PISO)) @ m)
            for n in range(1, camadas + 1):
                prontos.append(e.fazer(f"Corda{peca}{n}", corda_leve, tinta, carga.meia, carga.fundo * n / camadas, ALTURAS_DA_CORDA[tipo]))
        barras_no_shoiko(marcar, prontos, tinta)
    else:
        cesto(monte, armazem, "vazio")
        montar = cesto_leve
        # Pouco, médio e cheio: altura da superfície, e quanto o monte achata.
        for k, (h, alto) in enumerate(((.86, .5), (.965, .75), (CESTO_ALTO - .01, 1.35)), 1):
            abre = .72 + .28 * ((h - CESTO_BAIXO) / (CESTO_ALTO - CESTO_BAIXO)) ** .8
            marcar(f"Nivel{k}", Matrix.Translation((0, -.355 - .27 * abre, h)) @ Matrix.Diagonal((abre, abre, alto, 1)))
    for o, m in monte.objetos:
        o.matrix_world = m
    leve = e.fazer(nome, montar, tinta)
    bpy.context.view_layer.update()
    z.assar(leve, [o for o, _ in monte.objetos], 1024, .03)
    prontos += [leve, e.reduzir(leve, 320, nome + "Longe")]
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in prontos:
        o.hide_render = False
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_apply=True, export_animations=False,
                              export_tangents=True, export_vertex_color="MATERIAL", export_cameras=False, export_lights=False)
    print("MOCHILA", {o.name: sum(len(f.vertices) - 2 for f in o.data.polygons) if o.data else 0 for o in prontos})


# ---- Fotos ----

def principal():
    pasta, pedida, *resto = sys.argv[sys.argv.index("--") + 1:]
    prefixo = os.path.join(pasta, "-".join(["mochilas", pedida, *(resto[:2] if pedida == "andando" else [])]))
    if "rascunho" in resto:
        g.pintar_textura = g.assar_escultura = lambda *_: None
    cena, armadura, corpo, metal, camera, texto, foto = e.estudio(prefixo)
    for luz in sorted((o.data for o in cena.objects if o.type == "LIGHT"), key=lambda l: -l.energy)[1:]:
        luz.use_shadow = False
    z.chao(cena)
    camera.data.type, camera.data.lens = "PERSP", 58
    armazem = z.Armazem()
    todos = []

    def fazer(tipo):
        if tipo in ("pedra", "toras", "tabuas", "shoiko"):
            monte = carregado(armazem, "vazio" if tipo == "shoiko" else tipo)
        else:
            monte = Montagem()
            cesto(monte, armazem, tipo.replace("cesto-", ""))
        todos.append(monte)
        return monte

    def mostrar(monte):
        for m in todos:
            for o, _ in m.objetos:
                o.hide_render = m is not monte

    def posar(monte, t, andando):
        p = g.Pose(armadura)
        lugar = pose(p, t, andando)
        p.gravar(1)
        bpy.context.view_layer.update()
        monte.pintar(armadura, lugar)
        bpy.context.view_layer.update()

    def olhar(rumo, alvo=(0, -.22, .86), longe=4.1):
        e.olhar(camera, Vector(alvo) + Vector(rumo).normalized() * longe, alvo)

    def rotulo(frase):
        texto.data.body, texto.data.size = frase, .05
        texto.matrix_world = camera.matrix_world @ Matrix.Translation((0, -.285, -1)) @ Matrix.Scale(.42, 4)
        texto.hide_render = False

    def medir(nome, monte):
        alto = largo = 0
        for f in range(8):
            p = g.Pose(armadura)
            lugar = pose(p, f / 8)
            for o, m in monte.objetos:
                for v in o.bound_box:
                    w = lugar @ m @ Vector(v)
                    alto, largo = max(alto, w.z), max(largo, abs(w.x))
        print("MEDIDA", nome, "topo", round(alto / BLOCO, 2), "largura", round(2 * largo / BLOCO, 2), "blocos")

    VISTAS = {"direita": (3, .5, 1.0), "frente": (.7, 3, .8), "esquerda": (-3, .3, 1.0), "tras": (1.7, -2.6, 1.3)}
    linhas = []
    if pedida in ("shoiko", "cesto"):
        nomes = (("pedra", "PEDRA: 1"), ("toras", "TORAS: 2"), ("tabuas", "TÁBUAS: 8")) if pedida == "shoiko" else \
            (("cesto-pedra", "CASCALHO"), ("cesto-ferro", "MINÉRIO"), ("cesto-cristal", "CRISTAIS"), ("cesto-folha", "FOLHAS E FIBRA"))
        for tipo, nome in nomes:
            monte = fazer(tipo)
            medir(tipo, monte)
            mostrar(monte)
            linha = []
            for t, andando, vista in ((0, False, "direita"), (0, False, "frente"), (.1, True, "tras")):
                posar(monte, t, andando)
                olhar(VISTAS[vista])
                rotulo(nome)
                linha.append(foto())
            linhas.append(np.hstack(linha))
        if pedida == "cesto":
            linhas = [np.hstack(linhas[:2]), np.hstack(linhas[2:])]
    elif pedida == "pecas":
        for o in corpo:
            o.hide_render = True
        linha = []
        for tipo, nome, rumo in (("shoiko", "SHOIKO: FRENTE", (1.4, 3, 1)), ("shoiko", "SHOIKO: ATRÁS", (1.7, -2.6, 1.4)),
                                 ("cesto-vazio", "CESTO: FRENTE", (1.4, 3, 1)), ("cesto-folha", "CESTO: ATRÁS", (1.7, -2.6, 1.4))):
            monte = fazer(tipo)
            mostrar(monte)
            monte.pintar(armadura, Matrix.Translation((0, .45, -.26)))
            olhar(rumo, (0, 0, .48), 3.1)
            rotulo(nome)
            linha.append(foto())
        linhas.append(np.hstack(linha))
    else:
        tipo, vista = resto[:2]
        monte = fazer(tipo)
        cena.render.resolution_x, cena.render.resolution_y = 420, 520
        texto.hide_render = True
        olhar(VISTAS[vista])
        fotos = []
        for f in range(17):
            posar(monte, f / 17, True)
            fotos.append(foto())
            e.salvar(fotos[-1], os.path.join(pasta, "quadros", f"{tipo}-{vista}-{f:02}.png"))
        linhas = [np.hstack(fotos[0:8:2]), np.hstack(fotos[8:16:2])]
    e.salvar(np.vstack(linhas[::-1]), prefixo + ".png")
    print("FALTOU", max(g.FALTOU, default=0))


if __name__ == "__main__":
    destino = sys.argv[sys.argv.index("--") + 1]
    exportar(os.path.abspath(destino)) if destino.endswith(".glb") else principal()
