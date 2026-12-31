"""Barras de metal batido (no estrado e nas costas do Gelmo) e as fornalhas: a de pedra, que se junta à vizinha, e a fundição de tijolo queimado.

blender --background --factory-startup --python ferramentas/fundicao.py -- pasta foto [foto...]
Fotos: barras, pilhas, costas-ferro, costas-cobre, pedra, pedra-dupla, caixa, cofre, cofre-lado, completa, completa-abrigo, elevador, elevador-atras, dupla
Em armazem.py e mochilas.py, 1 unidade é um bloco do jogo; nas fornalhas, como em oficina.py, um bloco tem 2.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import armazem as z
import corda as k
import equipamentos as e
import gelmo as g
import mochilas as mo
import oficina as f
from oficina import giro, lugar

# Uma barra, em blocos. Oito cobrem o estrado de 2x2; quatro são uma carga.
COMPRIDA, LARGA, ALTA = .95, .475, .25
POR_CAMADA, CAMADAS, CARGA = 8, 4, 4
# Fundo, manchas e fio da quina.
METAIS = {"ferro": ("656b72", "474c53", "a9b0b7"), "cobre": ("b8653c", "7d3f25", "eda679")}
FULIGEM = ("45424a", "3a383f", "4f4b53", "403c42")


# ---- Metal ----

def metal_batido(nome="batido", tamanho=9.5, fundo=.66, relevo_=.9):
    """Marcas redondas de martelo: cada uma é um prato raso, com a borda acesa."""
    m = g.criar_material(nome)
    nos, liga = m.node_tree.nodes, m.node_tree.links.new
    pele = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
    cor = next(n for n in nos if n.type == "VERTEX_COLOR")
    lugar_, cada = nos.new("ShaderNodeTexCoord"), nos.new("ShaderNodeObjectInfo")

    def no(tipo, **entradas):
        n = nos.new(tipo)
        for nome, v in entradas.items():
            n.inputs[nome.replace("_", " ")].default_value = v
        return n
    vezes = no("ShaderNodeMath")
    vezes.operation = "MULTIPLY"
    liga(cada.outputs["Random"], vezes.inputs[0])
    vezes.inputs[1].default_value = 30
    marcas = no("ShaderNodeTexVoronoi", Scale=tamanho, Randomness=.85)
    marcas.voronoi_dimensions, marcas.feature = "4D", "SMOOTH_F1"
    marcas.inputs["Smoothness"].default_value = .18
    grao = no("ShaderNodeTexNoise", Scale=26, Detail=3)
    for n in (marcas, grao):
        liga(lugar_.outputs["Object"], n.inputs["Vector"])
    liga(vezes.outputs[0], marcas.inputs["W"])

    def faixa(v, a, b, x, y):
        n = nos.new("ShaderNodeMapRange")
        for nome, valor in (("From Min", a), ("From Max", b), ("To Min", x), ("To Max", y)):
            n.inputs[nome].default_value = valor
        liga(v, n.inputs["Value"])
        return n.outputs["Result"]
    claro = no("ShaderNodeMath")
    claro.operation = "MULTIPLY"
    liga(faixa(marcas.outputs["Distance"], .1, .55, fundo, 1.25 if fundo < .8 else 1.08), claro.inputs[0])
    liga(faixa(grao.outputs[0], .3, .7, .9, 1.08), claro.inputs[1])
    mistura = nos.new("ShaderNodeMix")
    mistura.data_type, mistura.blend_type = "RGBA", "MULTIPLY"
    mistura.inputs["Factor"].default_value = 1
    liga(cor.outputs["Color"], mistura.inputs[6])
    liga(claro.outputs[0], mistura.inputs[7])
    liga(mistura.outputs[2], pele.inputs["Base Color"])
    pele.inputs["Metallic"].default_value = .2
    liga(faixa(marcas.outputs["Distance"], .05, .6, .62, .46), pele.inputs["Roughness"])
    relevo = no("ShaderNodeBump", Strength=relevo_, Distance=.035)
    liga(marcas.outputs["Distance"], relevo.inputs["Height"])
    liga(relevo.outputs["Normal"], pele.inputs["Normal"])
    return m


def corpo_da_barra(semente, passo=.05):
    """Lingote: mais estreito em cima e nunca bem reto, porque foi batido à mão."""
    bm, beirada = z.gasto((COMPRIDA, LARGA, ALTA), .022, semente, passo)
    for v in bm.verts:
        q = v.co
        sobe = q.z / ALTA + .5
        torto = noise.noise(Vector((q.x * 4, q.y * 4 + semente * 7, q.z * 3))) * .008
        v.co = Vector((q.x * (1 - .11 * sobe), q.y * (1 - .26 * sobe), q.z + torto))
    return bm, beirada


def barra(metal, semente, material):
    fundo, escura, fio = (g.linear(c) for c in METAIS[metal])

    def montar(p):
        bm, beirada = corpo_da_barra(semente)
        dados = [(v.co.copy(), v[beirada]) for q in bm.faces for v in q.verts]
        p.por(bm, METAIS[metal][0], contraste=.1, vinco=28)
        cores = []
        for tinta, (q, beira) in zip(p.cores, dados):
            mancha = max(0, min(1, .5 + 1.5 * noise.noise(Vector((q.x * 2.6 + semente * 3, q.y * 3, q.z * 4)))))
            c = tinta * (mancha + (1 - mancha) * (escura / fundo))
            cores.append(c + (fio - c) * beira * .8 if beira > 0 else c * (1 + .35 * beira))
        p.cores = cores
    return z.malha(f"{metal}{semente}", material, montar)


class Metais:
    def __init__(self):
        self.material = metal_batido()
        self.feitas = {m: [barra(m, s, self.material) for s in (3, 8, 14, 21)] for m in METAIS}
        self.sorte = random.Random(3)

    def uma(self, metal):
        return self.sorte.choice(self.feitas[metal])

    def pilha(self, a, metal, quantas):
        """Oito por camada, em duas colunas; cada camada cruza a de baixo."""
        for n in range(quantas):
            camada, i = divmod(n, POR_CAMADA)
            x, y = (-.49, .49)[i % 2], -.735 + (i // 2) * .49
            if camada % 2:
                x, y = y, x
            torto = self.sorte.uniform(-1.2, 1.2) + self.sorte.choice((0, 180))
            a.por(self.uma(metal), (x, y, z.ALTO_DO_ESTRADO + ALTA * (camada + .5)), 90 * (camada % 2) + torto)


def carga_nas_costas(monte, metais, metal, quantas=CARGA):
    """As barras deitadas, uma sobre a outra, no tamanho de verdade."""
    fundo = LARGA * mo.BLOCO
    y = mo.FUNDO - fundo / 2
    for i in range(quantas):
        torto = (1.5, -2, 1, -1)[i]
        monte.por(metais.feitas[metal][i], lugar((.006, -.01, .008, 0)[i], y, mo.PISO + (i + .5) * ALTA * mo.BLOCO, giro("Z", torto)) @ Matrix.Scale(mo.BLOCO, 4))
    topo = mo.PISO + quantas * ALTA * mo.BLOCO

    def cordas(p):
        for x in (-.17, .17):
            for d in (-.017, .017):
                pontos = [(x + d, -.35, mo.PISO - .02), (x + d, -.35, topo - .1), (x + d, mo.FUNDO - .03, topo + .012), (x + d, mo.FUNDO - fundo + .06, topo + .012)]
                for i in range(quantas - 1, -1, -1):
                    # Acompanha o degrau de cada barra.
                    h = mo.PISO + i * ALTA * mo.BLOCO
                    pontos += [(x + d, mo.FUNDO - fundo + .055 - .012, h + ALTA * mo.BLOCO - .01), (x + d, mo.FUNDO - fundo - .012, h + .03)]
                pontos.append((x + d, mo.FUNDO - fundo + .02, mo.PISO - .04))
                p.por(e.tubo(pontos, [.0135] * len(pontos), 8), mo.CORDA, contraste=.25)
    monte.por(z.malha("cordas", bpy.data.materials["liso"], cordas))


# ---- Fornalhas ----

class Fornalha(f.Oficina):
    leve = False  # A montagem de fornos_leves.py, que troca o minério solto por planos.

    def __init__(self, metal):
        super().__init__(metal)
        self.metais = Metais()
        self.mat["batido"] = self.metais.material
        self.mat["chapa"] = metal_batido("chapa", 3.4, .88, .3)
        self.mat["derretido"] = self.aceso("derretido", .5)
        self.inteira = z.malha("contorno", self.mat["fantasma"], lambda p: p.por(corpo_da_barra(3, .12)[0], f.FANTASMA))
        self.tijolos = [z.caixa_gasta(f"tijolo{i}", self.mat["pedrinha"], (.97, .5, .455), .03, 300 + i, FULIGEM[i % 4], "77727c", .11) for i in range(6)]
        self.pedras = [z.caixa_gasta(f"cantaria{i}", self.mat["pedrinha"], (.97, .5, .455), .05, 320 + i, f.TIJOLO[i % 4], "aaa496", .1) for i in range(6)]
        self.claras = [z.caixa_gasta(f"clara{i}", self.mat["pedrinha"], (.97, .5, .455), .055, 340 + i, c, "c2bcae", .1) for i, c in enumerate(("a09889", "a8a091", "978f80", "a39c8f"))]
        self.telhas = [z.caixa_gasta(f"telha{i}", self.mat["madeira"], (.74, 1, .07), .014, 360 + i, c, "b98a5c", .1) for i, c in enumerate(("7a5030", "8a5d38", "6d4629", "94683f", "80583a"))]
        self.mat["tanque"] = self.aceso("tanque", .55)
        self.sorte = random.Random(6)

    def vaga(self, onde, metal, estado):
        """Um lugar de barra: 'contorno', 'pronta' ou um número, que é quanto o metal derretido já encheu."""
        if estado == "vazio":
            return
        m = onde @ Matrix.Scale(2, 4) @ Matrix.Translation((0, 0, ALTA / 2))
        if estado == "pronta":
            self.a.por(self.metais.uma(metal), (0, 0, 0), 0, m)
            return
        if estado == "contorno":
            self.a.por(self.inteira, (0, 0, 0), 0, m)
            return

        def falta(p):
            bm, _ = corpo_da_barra(3, .12)
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, ALTA * (estado - .5)), plane_no=(0, 0, 1), clear_inner=True)
            p.por(bm, f.FANTASMA)
        self.a.por(z.malha("falta", self.mat["fantasma"], falta), (0, 0, 0), 0, m)

        def derretido(p):
            bm, _ = corpo_da_barra(3, .1)
            teto = ALTA * (estado - .5)
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, teto), plane_no=(0, 0, 1), clear_outer=True)
            bmesh.ops.contextual_create(bm, geom=[q for q in bm.edges if q.is_boundary])
            p.por(bm, MINERIO[metal][2 if metal == "ferro" else 1], contraste=.1)
        self.a.por(z.malha("derretido", self.mat["derretido"], derretido), (0, 0, 0), 0, m @ Matrix.Scale(.97, 4))

    def cantaria(self, modelos, tamanho, onde):
        """Uma pedra das prontas, esticada para o tamanho pedido."""
        self.a.por(self.sorte.choice(modelos), (0, 0, 0), 0, onde @ Matrix.Diagonal((tamanho[0] / .97, tamanho[1] / .5, tamanho[2] / .455, 1)))

    def fileira(self, modelos, x0, x1, y, h, fundo, alto, comeco):
        """Pedras lado a lado de x0 a x1, com a primeira cortada para desencontrar as juntas."""
        x = x0
        largo = comeco
        while x < x1 - .05:
            ate = min(x1, x + largo)
            if x1 - ate < .3:
                ate = x1
            self.cantaria(modelos, (ate - x - .03, fundo, alto - .03), lugar((x + ate) / 2, y + self.sorte.uniform(-.015, .015), h))
            x, largo = ate, self.sorte.uniform(.92, 1.06)

    def fumaca(self, x, y, h, semente):
        """Bolas de fumaça que crescem e se afastam."""
        sorte = random.Random(semente)

        def nuvem(p):
            for i in range(6):
                centro = Vector((x + .1 * i + .07 * i * i, y + .05 * i, h + .25 + i * .52))
                r = (.2, .3, .38, .42, .34, .2)[i]
                for _ in range(7 if i < 5 else 4):
                    d = Vector([sorte.gauss(0, .55) for _ in range(3)]) * r
                    p.por(g.bola(centro + d, r * sorte.uniform(.55, .95), 3), ("c9c1b6", "b9b0a5", "d6cfc5")[i % 3], contraste=.35)
        self.por("liso", nuvem)

    def luz(self, onde, forca, cor="ff8f3c"):
        q = bpy.data.objects.new("Fogo", bpy.data.lights.new("Fogo", "POINT"))
        q.data.energy, q.data.color, q.data.shadow_soft_size, q.data.use_shadow = forca, g.linear(cor), .4, False
        q.location = onde
        bpy.context.collection.objects.link(q)
        self.a.feitos.append(q)

    def brasas(self, centro, rx, ry, quantas, semente):
        def fogo(p):
            sorte = random.Random(semente)
            for _ in range(quantas):
                a, d = sorte.uniform(0, math.tau), math.sqrt(sorte.random())
                r = sorte.uniform(.07, .12)
                p.por(g.pedra(Vector(centro) + Vector((math.cos(a) * d * rx, math.sin(a) * d * ry, .14 * (1 - d))), (r, r, r * .8), sorte.randrange(999), 2, 9, (.7, .92)),
                      sorte.choice(("ff9a2e", "e2521a", "ffc246", "ffd257", "a8371a")), contraste=.2, vinco=30)
        self.por("brasa", fogo)


def mesa_de_barras(o, largura, h, modelos, fundo=2.0, x=0):
    """Mesa com duas fileiras de barras. Cabe certinho nos blocos: cada barra tem quase 1 bloco. Devolve os lugares."""
    quantas = round(largura / 2)
    for q, comeco in ((0, .7), (1, 1.0)):
        o.fileira(modelos, x - largura / 2, x + largura / 2, .27, h * (.25 + .5 * q), .5, h * .5, comeco)
        for s in (-1, 1):
            for i in range(2):
                o.cantaria(modelos, (.74, .5, h * .5 - .03), lugar(x + s * (largura / 2 - .25), .9 + i * .75, h * (.25 + .5 * q), giro("Z", 90)))
    o.cantaria(modelos, (largura - .5, fundo - .5, h - .1), lugar(x, fundo / 2 + .2, h / 2 - .03))
    o.cantaria(modelos, (largura - .1, fundo - .08, .1), lugar(x, fundo / 2 + .02, h - .02))
    for lado, tamanho in (((x, .06, h + .07), (largura, .13, .2)), ((x - largura / 2 + .05, fundo / 2, h + .07), (.11, fundo - .06, .2)), ((x + largura / 2 - .05, fundo / 2, h + .07), (.11, fundo - .06, .2))):
        o.cantaria(modelos, tamanho, lugar(*lado))
    return [lugar(x - largura / 2 + .1 + (i + .5) * (largura - .2) / quantas, .6 + q * .95, h + .03) for q in range(2) for i in range(quantas)]


# ---- 1. Forno de pedra ----

def arco(rx, alto, n):
    """Meia elipse, da esquerda para a direita, com o ângulo de cada ponto."""
    return [(Vector((-math.cos(a) * rx, 0, math.sin(a) * alto)), a) for a in (i * math.pi / n for i in range(n + 1))]


def de_pedra(o, estados, metal, juntos=False):
    """Um forno ocupa 2x2 blocos. Dois lado a lado viram um só, de 4x2: uma boca larga, um telhado de pedra e uma chaminé."""
    W = 8.0 if juntos else 4.0
    face, base, alto = 2.12, .62, .5
    rx, boca_alta = (2.35, 1.75) if juntos else (1.0, 1.5)
    fileiras = 5
    corpo = base + boca_alta
    claras = o.claras
    vagas = mesa_de_barras(o, W, .5, o.pedras)

    def vao(h):
        """Meia largura da boca na altura h. As aduelas cobrem o corte das pedras."""
        t = (h - base) / boca_alta
        return 0 if t >= 1 else (rx + .05) * math.sqrt(1 - max(0, t) ** 2)
    for q in range(fileiras + 1):
        h = (q + .5) * alto
        v = vao(h - alto / 2)
        comeco = .55 if q % 2 else .95
        if v > .1:
            o.fileira(o.pedras, -W / 2 + .5, -v, face + .25, h, .5, alto, comeco)
            o.fileira(o.pedras, v, W / 2 - .5, face + .25, h, .5, alto, 1.4 - comeco)
        else:
            o.fileira(o.pedras, -W / 2 + .5, W / 2 - .5, face + .25, h, .5, alto, comeco)
        o.fileira(o.pedras, -W / 2 + .1, W / 2 - .1, 3.72, h, .5, alto, 1.5 - comeco)
        for s in (-1, 1):
            # Cunhais: pedras grandes e claras, uma para cada lado, que saem um pouco da parede.
            if q % 2:
                o.cantaria(claras, (.62, .74, alto - .02), lugar(s * (W / 2 - .3), face + .32, h))
            else:
                o.cantaria(claras, (.76, .6, alto - .02), lugar(s * (W / 2 - .37), face + .26, h))
            o.cantaria(o.pedras, (.95, .5, alto - .03), lugar(s * (W / 2 - .28), 3.15 + .1 * (q % 2), h, giro("Z", 90)))
    topo = (fileiras + 1) * alto

    def miolo(p):
        for s in (-1, 1):
            largo = W / 2 - rx - .35
            p.por(g.caixa((s * (rx + .12 + largo / 2), 3.05, topo / 2), (largo, 1.5, topo - .1)), "3b352f")
        p.por(g.caixa((0, 3.05, (corpo + .15 + topo) / 2), (2 * rx + .5, 1.5, topo - corpo - .15)), "3b352f")
        for s in (-1, 1):
            p.por(g.caixa((s * .36, face + .2, corpo + .3), (.44, .26, .5)), "857b6c")
        p.por(g.caixa((0, 2.9, base / 2), (2 * rx + .4, 1.4, base)), "3b352f")
        # Fundo da boca, com fuligem e o clarão das brasas embaixo.
        n = 28
        a = [q + Vector((0, face + .1, base)) for q, _ in arco(rx + .06, boca_alta + .06, n)]
        b = [q + Vector((0, 3.5, base)) for q, _ in arco(rx * .92, boca_alta * .9, n)]
        bm = bmesh.new()
        va, vb = [bm.verts.new(q) for q in a], [bm.verts.new(q) for q in b]
        for i in range(n):
            bm.faces.new((va[i], va[i + 1], vb[i + 1], vb[i]))
        bm.faces.new((va[-1], va[0], vb[0], vb[-1]))
        bm.faces.new(vb)
        p.por(bm, "33201a", contraste=.1)
    o.por("liso", miolo)
    # Aduelas em volta da boca e a pedra-chave.
    n = 15 if juntos else 9
    pontos = arco(rx + .16, boca_alta + .17, n * 8)
    trecho = [0]
    for (a, _), (b, _) in zip(pontos, pontos[1:]):
        trecho.append(trecho[-1] + (b - a).length)
    for i in range(n):
        d = trecho[-1] * (i + .5) / n
        j = min(range(len(trecho)), key=lambda q: abs(trecho[q] - d))
        q, _ = pontos[j]
        # O lado da pedra segue a normal da elipse, para as juntas apontarem para fora.
        fora = math.atan2(q.x / (rx + .16) ** 2, q.z / (boca_alta + .17) ** 2)
        meio = i == n // 2
        tamanho = (trecho[-1] / n - .025, .62 + .14 * meio, .42 + .26 * meio)
        o.cantaria(claras, tamanho, lugar(q.x, face + .2 - .05 * meio, base + q.z + .1 * meio, giro("Y", math.degrees(fora))))
    # Soleira e grelha de ferro com o fogo.
    o.cantaria(claras, (2 * rx + .7, .6, .2), lugar(0, face + .2, base - .06))
    for i in range(3 if juntos else 1):
        x = (i - 1) * 1.45 if juntos else 0
        o.brasas((x, 2.85, base + .12), .85, .45, 60, 11 + i)

    def chamas(p):
        sorte = random.Random(5)
        for i in range(11 if juntos else 5):
            x = (i / ((11 if juntos else 5) - 1) - .5) * 2 * (rx - .3)
            a = boca_alta * (.8 - .35 * abs(x) / rx) * sorte.uniform(.6, 1)
            y = 3.0 + sorte.uniform(-.1, .2)
            p.por(e.tubo([(x, y, base + .08), (x + .05, y, base + .1 + a * .4), (x - .03, y, base + .1 + a * .75), (x + .05, y, base + .1 + a)], [.15, .19, .1, .01], 14), ("ff9a2e", "ffc246", "ff7d1f")[i % 3])
    o.por("brasa", chamas)

    # Telhado de pedra em degraus, que fecha na chaminé.
    cy, passo = 3.0, .36
    cw, cd = (1.25, 1.0) if not juntos else (2.1, 1.15)
    degraus = 3 if not juntos else 5
    o.fileira(claras, -W / 2 - .02, W / 2 + .02, face + .24, topo + .1, .66, .22, .8)
    o.fileira(claras, -W / 2 - .02, W / 2 + .02, 3.72, topo + .1, .56, .22, 1.0)
    for s in (-1, 1):
        o.cantaria(claras, (.9, .6, .2), lugar(s * (W / 2 - .3), cy, topo + .1, giro("Z", 90)))
    h = topo + .2
    for d in range(degraus):
        t = (d + .6) / degraus
        w = W - .3 - (W - .3 - cw) * t ** .8
        f_ = 1.8 - (1.8 - cd) * t ** .8
        o.fileira(o.pedras, -w / 2, w / 2, cy - f_ / 2 + .22, h + passo / 2, .46, passo, .6 if d % 2 else .95)
        o.fileira(o.pedras, -w / 2, w / 2, cy + f_ / 2 - .22, h + passo / 2, .46, passo, .95 if d % 2 else .6)
        o.cantaria(o.pedras, (w - .1, max(.3, f_ - .5), passo - .02), lugar(0, cy, h + passo / 2 + .01))
        h += passo
    for d in range(3 if juntos else 2):
        # Chaminé: quatro pedras por fileira, em volta do vão.
        vira = d % 2
        for s in (-1, 1):
            o.fileira(o.pedras, -cw / 2, cw / 2, cy + s * (cd / 2 - .16), h + .21, .32, .42, cw if not juntos and vira else cw / 2 + .2 * vira)
            o.cantaria(o.pedras, (cd - .5, .3, .4), lugar(s * (cw / 2 - .15), cy, h + .21, giro("Z", 90)))
        h += .42
    o.por("liso", lambda p: p.por(g.caixa((0, cy, h - .5), (cw - .4, cd - .4, .5)), "241d1a"))
    for s in (-1, 1):
        o.fileira(claras, -cw / 2 - .1, cw / 2 + .1, cy + s * (cd / 2 - .08), h + .09, .4, .18, .75)
        o.cantaria(claras, (cd - .4, .4, .17), lugar(s * (cw / 2 - .08), cy, h + .09, giro("Z", 90)))

    def enfeites(p):
        # A semente da árvore-mãe, entalhada na pedra-chave.
        z0 = base + boca_alta + .32
        contorno = [(0, .2), (.085, .06), (.09, -.05), (0, -.15), (-.09, -.05), (-.085, .06)]
        bm = e.lamina(contorno, .07, .02)
        bm.transform(lugar(0, face - .24, z0, giro("Z", 90)) @ Matrix.Scale(1.15 if juntos else .95, 4))
        p.por(bm, "ff9a2e", contraste=.2)
        for s, y, hh, l, sem in ((-1, face + .1, topo + .22, .4, 71), (1, 3.3, topo + .24, .3, 72)):
            f.tufo(p, (s * (W / 2 - .55), y, hh), l, .17, sem, 46)
        f.tufo(p, (W / 2 - .5, face - .12, .06), .35, .1, 73, 40)
        f.tufo(p, (-cw / 2 + .1, cy - cd / 2 - .02, h + .19), .22, .1, 74, 20)
    o.por("liso", enfeites)
    o.fumaca(0, cy, h + .1, 1)
    if juntos:
        o.fumaca(.55, cy + .1, h + .1, 4)
    for x in ((-1.5, 1.5) if juntos else (0,)):
        o.luz((x, 1.7, 1.55), 34)
    for onde, estado in zip(vagas, estados):
        o.vaga(onde, metal, estado)


# ---- 2. Fundição de tijolo queimado ----

# Cores do minério solto, como em itens.json.
PEDRINHAS = {"ferro": ("a8623c", "5f5c5c", "6b6664", "a8623c"), "cobre": ("4c9a78", "7a7a78", "6c6d6c", "c8743a", "4c9a78")}


def minerio(p, x0, x1, y0, y1, h, monte, metal, semente):
    """O monte de minério solto dentro de uma caixa, com as pedrinhas do tamanho das do armazém."""
    sorte = random.Random(semente)
    cx, cy, mx, my = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2
    p.por(g.caixa((cx, cy, h - .14), (mx * 2, my * 2, .1)), "4a3f3a", contraste=0)
    postas = []
    for _ in range(4000):
        r = .27 * sorte.uniform(.75, 1.15)
        x, y = sorte.uniform(-1, 1) * (mx - r * .8), sorte.uniform(-1, 1) * (my - r * .8)
        if any(math.hypot(x - a, y - b) < (r + q) * .55 for a, b, q in postas):
            continue
        postas.append((x, y, r))
        dentro = min(1 - abs(x) / mx, 1 - abs(y) / my)
        alto = h + monte * (1 - (1 - dentro) ** 2) + sorte.uniform(-.05, .05)
        p.por(g.pedra((cx + x, cy + y, alto), (r, r * .86, r * .8), len(postas) + semente * 50, 1, 8, (.66, .9)), sorte.choice(PEDRINHAS[metal]), contraste=.15, vinco=14)


def caixa_de_minerio(o, x0, x1, y0, y1, alto, metal, semente, cheio=1.0):
    """A caixa acoplada: tábuas grossas entre esteios, com cintas de cobre e pés de pedra."""
    escura, media, clara = "6b4527", "8a5d38", "b98a5c"
    cx, cy, w, d = (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0
    tabuas = 4
    passo = (alto - .35) / tabuas
    for i in range(tabuas):
        h = .32 + (i + .5) * passo
        cor = (media, "7d5230", "94683f", "80583a")[(i + semente) % 4]
        for y in (y0 + .17, y1 - .17):
            o.tabua((w - .3, .15, passo - .025), lugar(cx, y, h), cor, clara, .025)
        for x in (x0 + .17, x1 - .17):
            o.tabua((d - .3, .15, passo - .025), lugar(x, cy, h, giro("Z", 90)), cor, clara, .025)
    # A beirada de cima, larga, onde o Gelmo apoia o cesto.
    for y in (y0 + .16, y1 - .16):
        o.tabua((w, .34, .13), lugar(cx, y, alto + .03), escura, clara, .03)
    for x in (x0 + .16, x1 - .16):
        o.tabua((d - .66, .34, .13), lugar(x, cy, alto + .03, giro("Z", 90)), escura, clara, .03)
    meios = [cx] if w > 4.5 else []
    for x in [x0 + .17, x1 - .17] + meios:
        for y in ((y0 + .17, y1 - .17) if x not in meios else (y0 + .06, y1 - .06)):
            o.tabua((alto - .1, .3, .3), lugar(x, y, .1 + alto / 2, giro("Y", 90)), escura, clara, .03)
            o.cantaria(o.pedras, (.46, .46, .26), lugar(x, y, .13))

    def ferragens(p):
        for x in (x0 + .17, x1 - .17):
            for y in (y0 + .17, y1 - .17):
                for h in (.72, alto - .38):
                    p.por(e.bloco((x, y, h), (.37, .37, .15), .03), f.COBRE, contraste=.4)
                    for dy in (-.19, .19):
                        p.por(g.bola((x, y + dy, h), .035, 2), "e0a07a")
        for y in (y0 + .16, y1 - .16):
            for s in (-1, 1):
                p.por(e.bloco((cx + s * (w / 2 - .2), y, alto + .04), (.42, .38, .16), .03), f.COBRE, contraste=.4)
        # Régua de cobre na frente: mostra quanto cabe.
        for i in range(1, 6):
            p.por(e.bloco((x1 - .62, y0 + .08, .3 + (alto - .4) * i / 6), (.3 if i % 2 else .18, .04, .04), .01), "e0a07a", contraste=.3)
    o.por("liso", ferragens)
    o.por("liso", lambda p: minerio(p, x0 + .27, x1 - .27, y0 + .27, y1 - .27, .4 + (alto - .5) * cheio, .5 * cheio, metal, semente))


def calha(o, de, ate, metal, semente):
    """Bica inclinada de cobre, por onde o minério escorrega da caixa para o tanque."""
    de, ate = Vector(de), Vector(ate)

    def montar(p):
        n = 9
        rumo = (ate - de).normalized()
        lado = rumo.cross(Vector((0, 0, 1))).normalized()
        cima = lado.cross(rumo)
        for raio, cor in ((.42, f.COBRE), (.37, "8f4d2e")):
            aneis = [[q + lado * math.cos(a) * raio + cima * (math.sin(a) * raio * .75 + (.42 - raio)) for a in (math.pi + i * math.pi / n for i in range(n + 1))] for q in (de, ate)]
            bm = bmesh.new()
            a, b = [[bm.verts.new(q) for q in anel] for anel in aneis]
            for i in range(n):
                bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
            bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.04)
            p.por(bm, cor, contraste=.35)
        sorte = random.Random(semente)
        for i in range(9):
            q = de.lerp(ate, (i + .5) / 9) + lado * sorte.uniform(-.14, .14) - cima * .1
            r = sorte.uniform(.13, .19)
            p.por(g.pedra(q, (r, r * .9, r * .8), 60 + i + semente, 1, 8, (.66, .9)), PEDRINHAS[metal][i % len(PEDRINHAS[metal])], contraste=.15, vinco=14)
    o.por("liso", montar)


def lugares_da_pilha(x, y, h, camadas=3):
    """Barras num bloco: camadas de duas, cada uma cruzada com a de baixo, como no estrado."""
    aperto = Matrix.Diagonal((.96, .92, 1, 1))
    feitos = []
    for c in range(camadas):
        for d in (.44, -.44):
            if c % 2:
                feitos.append(lugar(x + d, y, h + c * ALTA * 2, giro("Z", 90)) @ aperto)
            else:
                feitos.append(lugar(x, y + d, h + c * ALTA * 2) @ aperto)
    return feitos


def fundicao(o, metais, prontas, W=6.0, chamines=(1.55,)):
    """A evolução: tanque no meio com a cor do minério e torneiras de cobre para as pilhas de barras.
    'metais' tem um metal, ou dois para o tanque dividido. 'prontas' diz quantas barras cada pilha já tem; 2.5 é a terceira pela metade."""
    face, alto, fileiras = 2.2, .46, 8
    largo = W > 7
    jx, j0, j1 = (1.6 if largo else 1.12), 4, 7
    lado = W / 2 - .38
    xs = [-W / 2 + 1.01, -W / 2 + 2.99, W / 2 - 2.99, W / 2 - 1.01] if largo else [-1.99, 1.99]
    dono = lambda x: metais[0] if x < 0 else metais[-1]
    tijolos = o.tijolos
    for q in range(fileiras):
        h = (q + .5) * alto
        comeco = .5 if q % 2 else .95
        if j0 <= q < j1:
            trechos = ((-lado, -jx), (jx, lado))
        elif q < 2:
            trechos = ((-lado, -.62), (.62, lado))
        else:
            trechos = ((-lado, lado),)
        for a, b in trechos:
            o.fileira(tijolos, a, b, face + .25, h, .5, alto, comeco)
        o.fileira(tijolos, -lado, lado, 3.72, h, .5, alto, 1.45 - comeco)
        for s in (-1, 1):
            o.cantaria(tijolos, (.94, .5, alto - .03), lugar(s * (lado - .25), 3.05 + .12 * (q % 2), h, giro("Z", 90)))
    teto = fileiras * alto
    h0, h1 = j0 * alto, j1 * alto
    nivel = h0 + (h1 - h0) * .74
    lateral = lado - jx - .1

    def fundo(p):
        caixas = [((0, 3.1, teto - .15), (2 * lado - .4, 1.3, .3)), ((0, 3.4, (h0 + h1) / 2), (2 * jx + .3, .5, h1 - h0 + .4)), ((0, 3.0, (.95 + h0) / 2), (2 * jx + .2, 1.2, h0 - .95)), ((0, 3.0, .5), (1.6, .9, .9)), ((0, face + .3, .03), (1.4, .7, .06))]
        caixas += [((s * (jx + .1 + lateral / 2 - .1), 3.1, teto / 2), (lateral - .1, 1.2, teto - .1)) for s in (-1, 1)]
        for centro, tamanho in caixas:
            p.por(g.caixa(centro, tamanho), "242227")
    o.por("liso", fundo)

    def tanque(p):
        partes = len(metais)
        for k_, metal in enumerate(metais):
            escuro, meio_tom, claro, veio = MINERIO[metal]
            w = 2 * jx / partes
            cx = -jx + w * (k_ + .5)
            bm, _ = z.gasto((w + .06, .5, nivel - h0 + .06), .012, 5 + k_, .05)
            bm.transform(lugar(cx, face + .46, (nivel + h0) / 2 - .03))
            onde = [v.co.copy() for q in bm.faces for v in q.verts]
            comeco = len(p.cores)
            p.por(bm, meio_tom, contraste=0)
            a, b, c, d = (g.linear(q) for q in (escuro, meio_tom, claro, veio))
            for i, q in enumerate(onde):
                # Metal que gira devagar, com veios da cor da rocha de onde ele saiu.
                torce = Vector((q.x * 1.5 + .5 * noise.noise(q * 1.7), q.y, q.z * 2.6 + .6 * noise.noise(q * 1.3 + Vector((7, 0, 0)))))
                t = max(0, min(1, .5 + 1.2 * noise.noise(torce)))
                cor = a + (b - a) * min(1, t * 2) + (c - b) * max(0, t * 2 - 1)
                linha = max(0, 1 - abs(noise.noise(torce * 1.4 + Vector((3, 5, 1)))) * 9)
                cor = cor + (d - cor) * linha * .75
                p.cores[comeco + i] = cor + (c - cor) * g.suave(q.z, nivel - .1, nivel)
            sorte = random.Random(8 + k_)
            for i in range(8):
                r = sorte.uniform(.04, .09)
                p.por(g.bola((cx + sorte.uniform(-.42, .42) * w, face + .21, sorte.uniform(h0 + .15, nivel - .08)), (r, .03, r), 2), claro)
    o.por("tanque", tanque)
    o.brasas((0, face + .45, .16), .5, .25, 46, 12)

    def fogo(p):
        for i, (x, a) in enumerate(((-.36, .45), (-.12, .66), (.14, .54), (.36, .4))):
            p.por(e.tubo([(x, face + .5, .14), (x, face + .48, .14 + a * .45), (x + .03, face + .48, .14 + a)], [.1, .12, .01], 12), ("ff9a2e", "ffc246", "ff7d1f", "ffb03a")[i])
    o.por("brasa", fogo)
    cano = h0 + .62

    def cobres(p):
        cobre, velho, brilho = f.COBRE, "8f4d2e", "e0a07a"
        # Moldura do tanque: cobre grosso, cantoneiras e rebites.
        for centro, tamanho in (((0, face - .03, h0 - .05), (2 * jx + .36, .2, .19)), ((0, face - .03, h1 + .05), (2 * jx + .36, .2, .19)), ((-jx - .06, face - .03, (h0 + h1) / 2), (.19, .2, h1 - h0)), ((jx + .06, face - .03, (h0 + h1) / 2), (.19, .2, h1 - h0))):
            p.por(e.bloco(centro, tamanho, .035), cobre, contraste=.4)
        if len(metais) > 1:
            p.por(e.bloco((0, face + .06, (h0 + h1) / 2), (.2, .34, h1 - h0 + .1), .035), cobre, contraste=.4)
            f.pregos(p, [(0, face - .12, h0 + (h1 - h0) * t) for t in (.2, .5, .8)], .038, brilho)
        for sx in (-1, 1):
            for h in (h0 - .05, h1 + .05):
                p.por(e.bloco((sx * (jx + .06), face - .06, h), (.34, .24, .34), .05), velho, contraste=.4)
                p.por(g.bola((sx * (jx + .06), face - .19, h), .06, 3), brilho)
        f.pregos(p, [(x * jx, face - .14, h) for x in (-.6, -.25, .25, .6) for h in (h0 - .05, h1 + .05)], .038, brilho)
        for i in range(1, 6):
            p.por(e.bloco((jx - .1, face - .02, h0 + (h1 - h0) * i / 6), (.22 if i % 2 else .14, .05, .035), .01), brilho, contraste=.3)
        # Boca do fogo: arco de cobre e grade.
        linha = [Vector((-.56, face - .02, .03))] + [Vector((-math.cos(a) * .56, face - .02, .46 + math.sin(a) * .4)) for a in (i * math.pi / 14 for i in range(15))] + [Vector((.56, face - .02, .03))]
        p.por(e.barra(linha, [(.1, .085)] * len(linha), (0, 1, 0)), cobre, contraste=.4)
        for i in range(4):
            x = -.33 + i * .22
            p.por(e.tubo([(x, face + .02, .05), (x, face + .02, .46 + math.sqrt(max(0, .31 - x * x)) * .7)], [.034, .034], 10), f.FERRO_ESCURO)
        for s in (-1, 1):
            # O cano que sai do tanque passa por todas as torneiras do lado.
            fim = max(abs(x) for x in xs)
            p.por(e.tubo([(s * (jx + .1), face - .1, cano), (s * fim, face - .1, cano)], [.115, .115], 18), cobre, contraste=.4)
            luvas = [jx + .24, fim - .33] + ([fim - 1.0] if largo else [])
            for q in luvas:
                p.por(e.tubo([(s * (q - .035), face - .1, cano), (s * (q + .035), face - .1, cano)], [.155, .155], 20), velho, contraste=.35)
        for x, n in zip(xs, prontas):
            h = cano
            p.por(g.bola((x, face - .1, h), .2, 3), cobre, contraste=.4)
            p.por(e.tubo([(x, face - .12, h), (x, face - .55, h), (x, face - .85, h - .05), (x, face - .93, h - .2)], [.13, .13, .14, .15], 20), cobre, contraste=.4)
            p.por(e.tubo([(x, face - .93, h - .16), (x, face - .93, h - .27)], [.19, .19], 20), velho, contraste=.35)
            p.por(e.tubo([(x, face - .5, h), (x, face - .5, h + .3)], [.05, .045], 12), f.FERRO)
            roda = Matrix.Translation((x, face - .5, h + .32)) @ giro("Z", 45 * (n % 1 > 0))
            p.por(e.tubo([roda @ Vector((math.cos(a) * .2, math.sin(a) * .2, 0)) for a in (i * math.tau / 24 for i in range(24))], [.035] * 24, 10, True), "a8432f", contraste=.3)
            for a in (0, 90):
                d = giro("Z", a) @ Vector((.19, 0, 0))
                p.por(e.tubo([roda @ -d, roda @ d], [.024, .024], 8), f.FERRO_GASTO)
    o.por("liso", cobres)

    # Leitos de vazar, baixos, para caber a pilha de seis barras debaixo da torneira.
    for x, n in zip(xs, prontas):
        o.cantaria(tijolos, (1.98, 1.94, .28), lugar(x, 1.02, .14))
        for d, tamanho in (((0, -.93), (1.98, .11, .2)), ((0, .93), (1.98, .11, .2)), ((-.955, 0), (.1, 1.9, .2)), ((.955, 0), (.1, 1.9, .2))):
            o.cantaria(tijolos, tamanho, lugar(x + d[0], 1.02 + d[1], .36))
        metal = dono(x)
        for i, onde in enumerate(lugares_da_pilha(x, 1.02, .3)):
            falta = n - i
            o.vaga(onde, metal, "pronta" if falta >= 1 else falta if falta > 0 else "contorno")
            if 0 < falta < 1:
                q, claro = onde.translation, MINERIO[metal][2]
                chega = Vector((x + (q.x - x) * .45, face - .95 if q.y >= 1.0 else 1.0, q.z + .5 * falta))
                o.por("tanque", lambda p: p.por(e.tubo([(x, face - .93, cano - .24), (x, face - .94, (cano + chega.z) / 2), chega], [.1, .065, .08], 14), claro))

    def cantoneiras(p):
        for x in xs:
            for dx in (-1, 1):
                for dy in (-1, 1):
                    c = Vector((x + dx * .91, 1.02 + dy * .9, .28))
                    p.por(e.bloco(c, (.2, .2, .42), .03), f.COBRE, contraste=.4)
                    p.por(g.bola(c + Vector((0, dy * .1, 0)), .035, 2), "e0a07a")
    o.por("liso", cantoneiras)
    madeirame(o, face, teto, W, chamines)
    for i, m in enumerate(metais):
        o.luz(((i - .5) * 1.6 if len(metais) > 1 else 0, face - .8, h0 + .7), 26 / len(metais), MINERIO[m][2])
    o.luz((0, 1.2, .7), 16)


def planos_do_estoque(x0, x1, y0, jy0, jy1, jh0, jh1, fh0, fh1):
    """O minério do cofre no jogo: um plano atrás de cada grade, a rampa e o monte da boca. As pedras ficam na imagem."""
    cx = (x0 + x1) / 2

    def estoque(p):
        def plano(cantos):
            bm = bmesh.new()
            bm.faces.new([bm.verts.new(q) for q in cantos])
            p.por(bm, "6b6664", vinco=30)
        plano([(x0 + .12, q, h) for q, h in ((jy1, jh0), (jy0, jh0), (jy0, jh1), (jy1, jh1))])
        plano([(x1 - .12, q, h) for q, h in ((jy0, jh0), (jy1, jh0), (jy1, jh1), (jy0, jh1))])
        plano([(q, y0 + .12, h) for q, h in ((cx - .3, fh0), (cx + .3, fh0), (cx + .3, fh1), (cx - .3, fh1))])
        plano([(cx - .68, y0 - .02, 1.75), (cx + .68, y0 - .02, 1.75), (cx + .68, y0 + .26, 2.72), (cx - .68, y0 + .26, 2.72)])
        bm = bmesh.new()
        xs, ys = [-.64, -.3, .3, .64], [-.56, -.3, 0]
        v = [[bm.verts.new((cx + x, y0 + y, 1.88 + (.1 if abs(x) < .5 and y > -.5 else 0))) for x in xs] for y in ys]
        for a, b in zip(v, v[1:]):
            for i in range(3):
                bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
        p.por(bm, "6b6664", vinco=60)
    return estoque


def cofre_de_metal(o, x0, x1, y0, y1, alto, metal, cheio=.7):
    """Estoque fino de chapa batida, de 1x3 blocos e 3 de altura. Enche pela boca baixa da frente; por dentro, uma correia sobe o minério."""
    cx, cy, w, d = (x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0
    pe, chapa, escura, clara, rebite = .42, "5b626a", "3c4249", "79828b", "e0a07a"
    nivel = pe + .3 + (alto - pe - 1.0) * cheio
    jy0, jy1, jh0, jh1 = cy - .62, cy + .62, 1.25, alto - .95
    fh0, fh1 = 2.75, alto - .95
    for x in (x0 + .22, x1 - .22):
        for y in (y0 + .25, cy, y1 - .25):
            o.cantaria(o.tijolos, (.46, .52, pe), lugar(x, y, pe / 2))

    def chapas(p):
        def placa(a, b, face_y=None, face_x=None):
            """Uma chapa entre dois cantos (ao longo, altura), numa face do cofre."""
            (u0, h0), (u1, h1) = a, b
            c, t = ((u0 + u1) / 2, (h0 + h1) / 2), (u1 - u0 - .03, h1 - h0 - .03)
            if face_y is not None:
                p.por(e.bloco((c[0], face_y, c[1]), (t[0], .1, t[1]), .025), chapa, contraste=.35)
            else:
                p.por(e.bloco((face_x, c[0], c[1]), (.1, t[0], t[1]), .025), chapa, contraste=.35)
        hs = [pe + .05, 1.25, 2.75, 4.0, alto - .95, alto - .3]
        for x in (x0 + .05, x1 - .05):
            for h0, h1 in zip(hs, hs[1:]):
                if h0 >= jh0 and h1 <= jh1 + .01:
                    trechos = ((y0 + .1, jy0), (jy1, y1 - .1))
                else:
                    trechos = ((y0 + .1, cy - .95), (cy - .95, cy + .95), (cy + .95, y1 - .1))
                for a, b in trechos:
                    placa((a, h0), (b, h1), face_x=x)
        for h0, h1 in zip(hs, hs[1:]):
            placa((x0 + .1, h0), (x1 - .1, h1), face_y=y1 - .05)
            if h0 >= fh0 and h1 <= fh1 + .01:
                placa((x0 + .1, h0), (cx - .3, h1), face_y=y0 + .05)
                placa((cx + .3, h0), (x1 - .1, h1), face_y=y0 + .05)
            elif h0 != 1.25:
                placa((x0 + .1, h0), (x1 - .1, h1), face_y=y0 + .05)
        p.por(e.bloco((cx, cy, pe + .03), (w, d, .12), .03), escura, contraste=.35)
        # Tampa de duas águas, com cumeeira.
        aneis = [[Vector((cx + s * a, y, h)) for s, a, h in ((-1, w / 2 + .1, alto - .3), (1, w / 2 + .1, alto - .3), (1, .12, alto), (-1, .12, alto))] for y in (y0 - .08, y1 + .08)]
        p.por(e.costurar(aneis, False), chapa, contraste=.4, vinco=20)
    o.por("chapa", chapas)

    def dentro(p):
        p.por(g.caixa((cx, cy, (pe + alto - .3) / 2), (w - .5, d - .5, alto - pe - .5)), "1f1c1d", contraste=0)
    o.por("liso", dentro)

    def estoque(p):
        # O minério atrás das grades, até a altura do estoque.
        sorte = random.Random(12)
        def parede(u0, u1, h0, onde):
            h = h0
            while h < nivel:
                u = u0
                while u < u1:
                    r = .24 * sorte.uniform(.8, 1.15)
                    p.por(g.pedra(onde(u + sorte.uniform(-.05, .05), h + sorte.uniform(-.05, .05)), (r, r * .9, r * .85), sorte.randrange(999), 1, 8, (.66, .9)), sorte.choice(PEDRINHAS[metal]), contraste=.15, vinco=14)
                    u += .24
                h += .22
        terra = "4a3f3a"
        p.por(g.caixa((cx, cy, (jh0 + nivel) / 2), (w - .42, 1.3, nivel - jh0)), terra, contraste=0)
        p.por(g.caixa((cx, y0 + .5, (1.3 + nivel) / 2), (w - .5, .5, nivel - 1.3)), terra, contraste=0)
        # Atrás da boca o minério desce em rampa.
        for i in range(6):
            parede(cx - .55, cx + .58, 1.78 + i * .17, lambda u, h, i=i: (u, y0 + .1 + i * .05, min(h, 1.8 + i * .17)))
        for x in (x0 + .27, x1 - .27):
            parede(jy0 + .05, jy1, jh0 + .05, lambda u, h: (x, u, h))
        parede(cx - .25, cx + .3, fh0 + .05, lambda u, h: (u, y0 + .27, h))
    o.por("liso", planos_do_estoque(x0, x1, y0, jy0, jy1, jh0, jh1, fh0, fh1) if o.leve else estoque)

    def ferragens(p):
        cobre, velho = f.COBRE, "8f4d2e"
        # Cantoneiras de cobre de cima a baixo e cintas em volta.
        for x in (x0 + .06, x1 - .06):
            for y in (y0 + .06, y1 - .06):
                p.por(e.bloco((x, y, (pe + alto - .3) / 2 + .02), (.24, .24, alto - pe - .32), .04), cobre, contraste=.4)
                f.pregos(p, [(x, y0 - .07, h) for h in (.8, 1.7, 2.6, 3.5, 4.4, 5.3)] if y < cy else [], .035, rebite)
                for h in (.8, 1.7, 2.6, 3.5, 4.4, 5.3):
                    p.por(g.bola((x + (.13 if x > cx else -.13), y, h), .035, 2), rebite)
        for h in (1.25, alto - .95, alto - .34):
            for x in (x0, x1):
                p.por(e.bloco((x, cy, h), (.12, d, .16), .03), velho, contraste=.4)
                for i in range(9):
                    y = y0 + .4 + i * (d - .8) / 8
                    p.por(g.bola((x + (.06 if x > cx else -.06), y, h), .04, 2), rebite)
            if h != 1.25:
                p.por(e.bloco((cx, y0, h), (w, .12, .16), .03), velho, contraste=.4)
            p.por(e.bloco((cx, y1, h), (w, .12, .16), .03), velho, contraste=.4)
        # Janelas com grade: mostram o estoque descendo.
        for x, fora in ((x0 + .02, -1), (x1 - .02, 1)):
            for y in (jy0, jy1):
                p.por(e.bloco((x, y, (jh0 + jh1) / 2), (.18, .15, jh1 - jh0), .03), cobre, contraste=.4)
            for i in range(3):
                y = jy0 + (i + 1) * (jy1 - jy0) / 4
                p.por(e.tubo([(x + fora * .02, y, jh0), (x + fora * .02, y, jh1)], [.04, .04], 10), f.FERRO_ESCURO)
            for i in range(1, 6):
                p.por(e.bloco((x + fora * .09, jy1, jh0 + (jh1 - jh0) * i / 6), (.05, .2 if i % 2 else .12, .045), .01), rebite, contraste=.3)
        for x in (cx - .3, cx + .3):
            p.por(e.bloco((x, y0 + .02, (fh0 + fh1) / 2), (.13, .18, fh1 - fh0), .03), cobre, contraste=.4)
        p.por(e.bloco((cx, y0 + .02, fh0), (.73, .18, .13), .03), cobre, contraste=.4)
        p.por(e.tubo([(cx, y0, fh0), (cx, y0, fh1)], [.04, .04], 10), f.FERRO_ESCURO)
        # Boca de carga: um funil de cobre na altura da barriga do Gelmo.
        bico = [[Vector((cx + sx * q, y, h)) for sx, y, h in ((-1, y0 + .1, b), (1, y0 + .1, b), (1, y0 - fr, a), (-1, y0 - fr, a))] for q, fr, b, a in ((.5, .02, 1.2, 1.2), (.72, .62, 1.95, 1.95), (.66, .55, 1.95, 1.95), (.44, .02, 1.4, 1.4))]
        p.por(e.costurar(bico, False), cobre, contraste=.45, vinco=30)
        p.por(e.barra([(cx - .74, y0 - .63, 1.95), (cx + .74, y0 - .63, 1.95)], [(.07, .07)] * 2, (0, 0, 1)), velho, contraste=.35)
        for s in (-1, 1):
            p.por(e.barra([(cx + s * .74, y0 - .63, 1.95), (cx + s * .74, y0, 1.95)], [(.07, .07)] * 2, (0, 0, 1)), velho, contraste=.35)
            p.por(g.bola((cx + s * .74, y0 - .63, 1.95), .1, 3), rebite)
        # Tampa da boca, levantada e presa por duas correntes.
        tampa = [[Vector((cx + s * .64, y, h)) for s in (-1, 1)] for y, h in ((y0 + .02, 2.72), (y0 - .62, 3.0))]
        n = [[tampa[0][0], tampa[0][1], tampa[1][1], tampa[1][0]], [q + Vector((0, .03, .09)) for q in (tampa[0][0], tampa[0][1], tampa[1][1], tampa[1][0])]]
        p.por(e.costurar(n, False), "79828b", contraste=.35, vinco=30)
        p.por(e.barra([(cx - .68, y0 - .62, 3.04), (cx + .68, y0 - .62, 3.04)], [(.06, .06)] * 2, (0, 0, 1)), cobre, contraste=.35)
        for s in (-1, 1):
            p.por(e.tubo([(cx + s * .56, y0 - .55, 3.04), (cx + s * .56, y0 - .05, 3.75)], [.022, .022], 8), f.FERRO_ESCURO)
        # Cumeeira.
        p.por(e.barra([(cx, y0 - .12, alto + .01), (cx, y1 + .12, alto + .01)], [(.13, .08)] * 2, (0, 0, 1)), cobre, contraste=.4)
        for y in (y0 - .14, y1 + .14):
            p.por(g.bola((cx, y, alto + .02), .12, 3), rebite)
        # Duto que leva o minério até o tanque.
        dy, dh = y0 + 2.75, 3.2
        p.por(e.tubo([(x0 + .1, dy, dh + .1), (x0 - .4, dy, dh), (x0 - .75, dy, dh - .12)], [.36, .36, .36], 22), cobre, contraste=.4)
        for x in (x0 - .06, x0 - .5):
            p.por(e.tubo([(x - .05, dy, dh + .02), (x + .05, dy, dh + .03)], [.44, .44], 24), velho, contraste=.35)
    o.por("liso", ferragens)

    def carga(p):
        sorte = random.Random(4)
        for i in range(26):
            r = sorte.uniform(.13, .2)
            p.por(g.pedra((cx + sorte.uniform(-.5, .5), y0 - sorte.uniform(.05, .45), 1.78 + sorte.uniform(0, .16)), (r, r * .9, r * .8), 30 + i, 1, 8, (.66, .9)), sorte.choice(PEDRINHAS[metal]), contraste=.15, vinco=14)
    if not o.leve:
        o.por("liso", carga)
    # Manivela da correia de dentro: a única peça que gira.
    def roda(p):
        y, h, x = y0 + 1.0, 2.2, x1 + .02
        p.por(e.tubo([(x, y, h), (x + .22, y, h)], [.07, .07], 12), f.FERRO)
        p.por(e.tubo([(x + .2, y + math.cos(a) * .42, h + math.sin(a) * .42) for a in (i * math.tau / 28 for i in range(28))], [.055] * 28, 10, True), f.COBRE, contraste=.4)
        for i in range(3):
            a = i * math.tau / 3 + .3
            p.por(e.tubo([(x + .2, y, h), (x + .2, y + math.cos(a) * .42, h + math.sin(a) * .42)], [.04, .035], 8), "8f4d2e")
        p.por(g.bola((x + .24, y, h), .11, 3), rebite)
    o.por("liso", roda)


def com_cofre(o, metal):
    """Versão lateral, 4x3 blocos na parte mais funda: o cofre fino fica encostado à direita."""
    fundicao(o, (metal,), (6, 2.5))
    cofre_de_metal(o, 3.2, 4.98, .62, 5.98, 6.0, metal)


def com_caixa_ao_lado(o, metal):
    """Versão 1, 5x2 blocos: a caixa de 2x2 fica encostada à direita."""
    fundicao(o, (metal,), (6, 2.5))
    caixa_de_minerio(o, 3.12, 6.98, .05, 3.95, 3.1, metal, 4)
    calha(o, (4.0, 3.25, 3.62), (2.5, 3.25, 2.95), metal, 2)


def lampiao(o, x, y, h):
    """Lampião de cobre pendurado num gancho; h é a altura de onde ele pende."""
    m = h - .45

    def armacao(p):
        p.por(e.tubo([(x, y, h), (x, y, m + .2)], [.022] * 2, 8), f.FERRO_ESCURO)
        for d, r0, r1 in ((.17, .17, .035), (-.2, .14, .16)):
            p.por(e.tubo([(x, y, m + d - .025), (x, y, m + d + .04)], [r0, r1], 20), f.COBRE, contraste=.35)
        for i in range(6):
            a = i * math.tau / 6
            p.por(e.tubo([(x + math.cos(a) * .125, y + math.sin(a) * .125, m - .18), (x + math.cos(a) * .125, y + math.sin(a) * .125, m + .17)], [.014] * 2, 8), f.FERRO_ESCURO)
    o.por("liso", armacao)
    o.por("brasa", lambda p: p.por(e.tubo([(x, y, m - .15), (x, y, m - .06), (x, y, m + .12)], [.04, .075, .012], 14), "ffb84a"))


def fundicao_bifurcada(o, metal, prontas):
    """Três blocos de frente, todos para barras. A torneira do meio se divide em duas, e cada bico cai entre duas pilhas."""
    face, alto, fileiras = 2.2, .46, 8
    j0, j1, jc, jw = 5, 7, 1.6, .74
    lado, xs = 2.62, (-1.99, 0, 1.99)
    tijolos = o.tijolos
    escuro, meio_tom, claro, veio = MINERIO[metal]
    for q in range(fileiras):
        h, comeco = (q + .5) * alto, .5 if q % 2 else .95
        if j0 <= q < j1:
            trechos = ((-lado, -jc - jw), (-jc + jw, jc - jw), (jc + jw, lado))
        elif q < 2:
            trechos = ((-lado, -.62), (.62, lado))
        else:
            trechos = ((-lado, lado),)
        for a, b in trechos:
            o.fileira(tijolos, a, b, face + .25, h, .5, alto, comeco)
        o.fileira(tijolos, -lado, lado, 3.72, h, .5, alto, 1.45 - comeco)
        for s in (-1, 1):
            o.cantaria(tijolos, (.94, .5, alto - .03), lugar(s * (lado - .25), 3.05 + .12 * (q % 2), h, giro("Z", 90)))
    teto, h0, h1 = fileiras * alto, j0 * alto, j1 * alto
    nivel = h0 + (h1 - h0) * .76

    def fundo(p):
        for centro, tamanho in (((0, 3.1, teto - .15), (4.8, 1.3, .3)), ((0, 3.45, 2.7), (4.8, .5, 1.6)), ((0, 3.0, 1.6), (4.8, 1.2, 1.25)), ((0, 3.0, .5), (1.6, .9, .9)), ((0, face + .3, .03), (1.4, .7, .06))):
            p.por(g.caixa(centro, tamanho), "242227")
    o.por("liso", fundo)

    def tanque(p):
        a, b, c, d = (g.linear(q) for q in (escuro, meio_tom, claro, veio))
        for s in (-1, 1):
            bm, _ = z.gasto((2 * jw + .1, .5, nivel - h0 + .06), .012, 6 + s, .05)
            bm.transform(lugar(s * jc, face + .46, (nivel + h0) / 2 - .03))
            onde = [v.co.copy() for q in bm.faces for v in q.verts]
            comeco = len(p.cores)
            p.por(bm, meio_tom, contraste=0)
            for i, q in enumerate(onde):
                torce = Vector((q.x * 1.5 + .5 * noise.noise(q * 1.7), q.y, q.z * 2.6 + .6 * noise.noise(q * 1.3 + Vector((7, 0, 0)))))
                t = max(0, min(1, .5 + 1.2 * noise.noise(torce)))
                cor = a + (b - a) * min(1, t * 2) + (c - b) * max(0, t * 2 - 1)
                linha = max(0, 1 - abs(noise.noise(torce * 1.4 + Vector((3, 5, 1)))) * 9)
                cor = cor + (d - cor) * linha * .75
                p.cores[comeco + i] = cor + (c - cor) * g.suave(q.z, nivel - .1, nivel)
            sorte = random.Random(8 + s)
            for i in range(7):
                r = sorte.uniform(.04, .08)
                p.por(g.bola((s * jc + sorte.uniform(-.6, .6), face + .21, sorte.uniform(h0 + .12, nivel - .08)), (r, .03, r), 2), claro)
    o.por("tanque", tanque)
    o.brasas((0, face + .45, .16), .5, .25, 46, 12)

    def fogo(p):
        for i, (x, a) in enumerate(((-.36, .45), (-.12, .66), (.14, .54), (.36, .4))):
            p.por(e.tubo([(x, face + .5, .14), (x, face + .48, .14 + a * .45), (x + .03, face + .48, .14 + a)], [.1, .12, .01], 12), ("ff9a2e", "ffc246", "ff7d1f", "ffb03a")[i])
    o.por("brasa", fogo)
    saida, bico, by = 2.86, 2.2, 1.2     # Alturas da torneira e dos bicos, e a distância deles da parede.

    def cobres(p):
        cobre, velho, brilho = f.COBRE, "8f4d2e", "e0a07a"
        for s in (-1, 1):
            c = s * jc
            for centro, tamanho in (((c, face - .03, h0 - .05), (2 * jw + .3, .2, .17)), ((c, face - .03, h1 + .05), (2 * jw + .3, .2, .17)), ((c - jw - .05, face - .03, (h0 + h1) / 2), (.17, .2, h1 - h0)), ((c + jw + .05, face - .03, (h0 + h1) / 2), (.17, .2, h1 - h0))):
                p.por(e.bloco(centro, tamanho, .035), cobre, contraste=.4)
            for sx in (-1, 1):
                for h in (h0 - .05, h1 + .05):
                    p.por(e.bloco((c + sx * (jw + .05), face - .06, h), (.29, .24, .29), .05), velho, contraste=.4)
                    p.por(g.bola((c + sx * (jw + .05), face - .19, h), .055, 3), brilho)
            f.pregos(p, [(c + d, face - .14, h) for d in (-.38, 0, .38) for h in (h0 - .05, h1 + .05)], .036, brilho)
            for i in range(1, 5):
                p.por(e.bloco((c + s * (jw - .08), face - .02, h0 + (h1 - h0) * i / 5), (.2 if i % 2 else .12, .05, .035), .01), brilho, contraste=.3)
        # Boca do fogo: aparece quando a pilha do meio está baixa.
        linha = [Vector((-.56, face - .02, .03))] + [Vector((-math.cos(a) * .56, face - .02, .46 + math.sin(a) * .4)) for a in (i * math.pi / 14 for i in range(15))] + [Vector((.56, face - .02, .03))]
        p.por(e.barra(linha, [(.1, .085)] * len(linha), (0, 1, 0)), cobre, contraste=.4)
        for i in range(4):
            x = -.33 + i * .22
            p.por(e.tubo([(x, face + .02, .05), (x, face + .02, .46 + math.sqrt(max(0, .31 - x * x)) * .7)], [.034, .034], 10), f.FERRO_ESCURO)
        # A torneira: flange na parede, registro em roda e a forquilha.
        p.por(e.tubo([(0, face + .02, saida), (0, face - .1, saida)], [.36, .36], 28), velho, contraste=.4)
        for i in range(8):
            a = i * math.tau / 8 + .2
            p.por(g.bola((math.cos(a) * .28, face - .11, saida + math.sin(a) * .28), .035, 2), brilho)
        no = Vector((0, by + .12, saida - .12))
        p.por(e.tubo([(0, face - .08, saida), (0, by + .5, saida), no], [.2, .2, .2], 22), cobre, contraste=.4)
        p.por(e.tubo([(0, by + .72, saida), (0, by + .62, saida)], [.255, .255], 24), velho, contraste=.35)
        p.por(g.bola(no, .27, 3), cobre, contraste=.4)
        for s in (-1, 1):
            p.por(e.tubo([no, (s * .42, by + .06, saida - .2), (s * .82, by, saida - .3), (s * 1.0, by, bico + .22), (s * 1.0, by, bico)], [.17, .155, .15, .15, .16], 22), cobre, contraste=.4)
            p.por(e.tubo([(s * .4, by + .065, saida - .195), (s * .5, by + .05, saida - .22)], [.2, .2], 22), velho, contraste=.35)
            p.por(e.tubo([(s * 1.0, by, bico + .05), (s * 1.0, by, bico - .07)], [.205, .205], 22), velho, contraste=.35)
        p.por(e.tubo([no, no + Vector((0, 0, .5))], [.06, .05], 12), f.FERRO)
        roda = no + Vector((0, 0, .5))
        p.por(e.tubo([roda + Vector((math.cos(a) * .27, math.sin(a) * .27, 0)) for a in (i * math.tau / 28 for i in range(28))], [.045] * 28, 10, True), "a8432f", contraste=.3)
        for a in (20, 80, 140):
            d = giro("Z", a) @ Vector((.26, 0, 0))
            p.por(e.tubo([roda - d, roda + d], [.028, .028], 8), f.FERRO_GASTO)
        p.por(g.bola(roda, .07, 3), brilho)
    o.por("liso", cobres)

    # O leito ocupa a frente inteira: três lugares de seis barras.
    o.cantaria(tijolos, (5.96, 1.94, .28), lugar(0, 1.02, .14))
    for y in (.09, 1.95):
        o.fileira(tijolos, -2.98, 2.98, y, .36, .11, .23, 1.0)
    for x in (-2.94, -.995, .995, 2.94):
        o.cantaria(tijolos, (.09, 1.8, .2 if abs(x) > 2 else .12), lugar(x, 1.02, .36 if abs(x) > 2 else .32))
    for x, n in zip(xs, prontas):
        for i, onde in enumerate(lugares_da_pilha(x, 1.02, .3)):
            falta = n - i
            o.vaga(onde, metal, "pronta" if falta >= 1 else falta if falta > 0 else "contorno")
            if 0 < falta < 1:
                q, de = onde.translation, min((-1.0, 1.0), key=lambda b: abs(b - onde.translation.x - .01))
                chega = Vector((de + (q.x - de) * .4, by - .05, q.z + .5 * falta))
                o.por("tanque", lambda p: p.por(e.tubo([(de, by, bico), (de + (chega.x - de) * .3, by, (bico + chega.z) / 2 + .1), chega], [.1, .07, .08], 14), claro))

    def cantoneiras(p):
        for x in (-2.9, -.995, .995, 2.9):
            for y in (.12, 1.92):
                c = Vector((x, y, .28))
                p.por(e.bloco(c, (.2, .2, .42), .03), f.COBRE, contraste=.4)
                p.por(g.bola(c - Vector((0, .1, 0)), .035, 2), "e0a07a")
    o.por("liso", cantoneiras)
    madeirame(o, face, teto, 6.0, (1.55,), False)
    for s in (-1, 1):
        o.luz((s * jc, face - .8, h0 + .5), 13, claro)
    o.luz((0, 1.5, .8), 16)


def abrigo_de_barras(o, x0, x1, y0, y1, metal, quantas):
    """Estoque extra de 1x3 blocos: duas paredes baixas de tijolo em L, abertas para a frente e para fora, e um telhado sobre pilares."""
    escura, media, clara = "6b4527", "7d5230", "a8764a"
    cx, cy, d = (x0 + x1) / 2, (y0 + y1) / 2, y1 - y0
    dentro, fora = 4.12, 3.62     # Alturas do telhado: junto da fundição e na beirada.
    # O L: a parede do fundo dobra para dentro até encontrar a da fundição, que fecha o resto do lado.
    fim = 4.05
    for q in range(3):
        h = (q + .5) * .46
        for i in range(2):
            o.cantaria(o.tijolos, ((y1 - fim) / 2 - .03, .26, .43), lugar(x1 + .16, fim + (y1 - fim) * (i + .5) / 2, h, giro("Z", 90)))
        o.fileira(o.tijolos, x0 + .14, x1 + .28, y1 - .12, h, .28, .46, .6 if q % 2 else .95)
    o.fileira(o.pedras, x0 + .14, x1 + .3, y1 - .12, 1.45, .36, .14, .8)
    for i in range(2):
        o.cantaria(o.pedras, ((y1 - fim - .3) / 2 - .03, .34, .14), lugar(x1 + .16, fim + (y1 - fim - .3) * (i + .5) / 2, 1.45, giro("Z", 90)))
    # Piso de tábuas sobre travessas.
    for y in (y0 + .5, cy, y1 - .7):
        o.tabua((x1 - x0 - .1, .3, .14), lugar(cx + .05, y, .08), escura, clara, .02)
    for i in range(5):
        o.tabua((d - .4, .3, .1), lugar(x0 + .3 + i * .36, cy - .08, .2, giro("Z", 90)), ("8a5d38", media, "94683f")[i % 3], "b98a5c", .02)
    # Pilares na beirada de fora e um na frente, junto da fundição.
    px = x0 - .02
    ys = (y0 - .04, cy, y1 - .12)
    for x, y, h in [(px, y, fora) for y in ys] + [(x1 + .08, y0 - .04, dentro)]:
        o.cantaria(o.pedras, (.34, .34, .28), lugar(x, y, .14))
        o.tabua((h - .3, .2, .2), lugar(x, y, .2 + (h - .3) / 2, giro("Y", 90)), escura, clara, .025)
    o.tabua((d + .1, .26, .24), lugar(px, cy, fora - .02, giro("Z", 90)), escura, clara, .025)
    o.tabua((d + .1, .22, .22), lugar(x1 - .16, cy, dentro - .02, giro("Z", 90)), escura, clara, .025)

    def curvas(p):
        for y in ys:
            for s in (-1, 1):
                if y0 + .5 < y + s * .7 < y1 - .5 or y == cy:
                    q = [(px, y + s * .06, fora - 1.0), (px, y + s * .2, fora - .55), (px, y + s * .5, fora - .25), (px, y + s * .85, fora - .14)]
                    p.por(e.barra(q, [(.1, .09)] * 4, (1, 0, 0)), media, contraste=.3)
    o.por("madeira", curvas)
    # Telhado que cai para fora, com as mesmas tabuinhas.
    de, ate = Vector((x0 - .3, 0, fora + .1)), Vector((x1 + .1, 0, dentro + .2))
    rumo = (ate - de).normalized()
    cai = -math.degrees(math.atan2(rumo.z, rumo.x))
    comprido, normal = (ate - de).length, Vector((-rumo.z, 0, rumo.x))
    for i in range(5):
        c = de.lerp(ate, .5) - normal * .02
        o.tabua((comprido, .16, .16), lugar(c.x, y0 + .18 + i * (d - .36) / 4, c.z, giro("Y", cai)), escura, clara, .02)
    c = de.lerp(ate, .5) + normal * .1
    o.tabua((comprido, d + .2, .05), lugar(c.x, cy, c.z, giro("Y", cai)), "4a3020", "6b4527", .01)
    sorte = random.Random(23)
    for q in range(4):
        y = y0 - .14
        c = de + rumo * comprido * (q + .5) / 4 + normal * (.14 + .012 * q)
        while y < y1 + .1:
            largo = min(sorte.uniform(.36, .56), y1 + .14 - y)
            if y1 + .14 - y - largo < .2:
                largo = y1 + .14 - y
            m = lugar(c.x, y + largo / 2, c.z, giro("Y", cai + 5 + sorte.uniform(-1.2, 1.2)), giro("Z", sorte.uniform(-1.5, 1.5)))
            o.a.por(sorte.choice(o.telhas), (0, 0, 0), 0, m @ Matrix.Diagonal((sorte.uniform(.86, .94), largo - .025, 1, 1)))
            y += largo

    def cobres(p):
        c = de + normal * .06
        p.por(e.barra([(c.x, y0 - .2, c.z), (c.x, y1 + .2, c.z)], [(.08, .08)] * 2, (0, 0, 1)), f.COBRE, contraste=.4)
        c = ate + normal * .16
        p.por(e.barra([(c.x, y0 - .18, c.z), (c.x, y1 + .18, c.z)], [(.1, .06)] * 2, (0, 0, 1)), f.COBRE, contraste=.4)
        for y in ys:
            for h in (.6, fora - 1.12):
                p.por(e.bloco((px, y, h), (.26, .26, .12), .03), f.COBRE, contraste=.4)
                p.por(g.bola((px - .14, y, h), .03, 2), "e0a07a")
            p.por(e.bloco((px - .14, y, fora - .02), (.04, .34, .3), .012), f.COBRE, contraste=.4)
            for dy in (-.1, .1):
                p.por(g.bola((px - .17, y + dy, fora - .02), .03, 2), "e0a07a")
        c = de + rumo * comprido * .45 + normal * .24
        f.tufo(p, (c.x, y1 - 1.2, c.z), .36, .3, 95, 46, lambda q: 0)
    o.por("liso", cobres)
    lampiao(o, cx, y0 + .18, 3.86)
    # As barras, em três pilhas de até oito.
    for i in range(3):
        for onde in lugares_da_pilha(cx + .09, y0 + .97 + i * 1.83, .26, 4)[:max(0, quantas - 8 * i)]:
            o.vaga(onde, metal, "pronta")


def completa(o, metal, prontas=(6, 2.5, 0), no_abrigo=21, cheio=.7):
    """Fundição, estoque de minério à direita e abrigo de barras à esquerda: 5 blocos de frente por 3 de fundo."""
    fundicao_bifurcada(o, metal, prontas)
    cofre_de_metal(o, 3.2, 4.98, .62, 5.98, 6.0, metal, cheio)
    abrigo_de_barras(o, -5.0, -3.12, .06, 5.96, metal, no_abrigo)


def com_elevador(o, metal):
    """Versão 2, 3x3 blocos: a caixa fica atrás, e uma correia de baldes sobe o minério até o funil no telhado."""
    fundicao(o, (metal,), (6, 2.5))
    caixa_de_minerio(o, -2.95, 2.95, 4.12, 5.98, 3.1, metal, 5)
    x, y, baixo, cima, r = -1.75, 4.62, 3.0, 6.75, .34
    escura, clara = "6b4527", "a8764a"
    for s in (-1, 1):
        o.tabua((cima + .3 - .2, .24, .26), lugar(x + s * .62, y, .2 + (cima + .1) / 2, giro("Y", 90)), escura, clara, .025)
        o.tabua((1.75, .16, .2), lugar(x + s * .62, 3.95, 5.72, giro("X", 0), giro("Z", 90)), escura, clara, .025)
    # Funil: caixa de madeira que afina em cobre e entra no telhado.
    fx, fy, fh = x, 3.32, 6.25

    def funil(p):
        for (a, ha), (b, hb), cor in (((.42, fh - 1.05), (.78, fh - .32), f.COBRE),):
            n = [[Vector((fx + sx * q * 1.02, fy + sy * q * .92, h)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for q, h in ((a, ha), (b, hb))]
            p.por(e.costurar(n, False), cor, contraste=.45, vinco=30)
        p.por(e.bloco((fx, fy, fh - .34), (1.7, 1.54, .12), .03), "8f4d2e", contraste=.4)
    o.por("liso", funil)
    for s in (-1, 1):
        o.tabua((1.66, .12, .62), lugar(fx, fy + s * .7, fh), "8a5d38", "b98a5c", .025)
        o.tabua((1.3, .12, .62), lugar(fx + s * .77, fy, fh, giro("Z", 90)), "8a5d38", "b98a5c", .025)
    o.por("liso", lambda p: minerio(p, fx - .7, fx + .7, fy - .63, fy + .63, fh + .1, .3, metal, 9))

    def maquina(p):
        for h in (baixo, cima):
            p.por(e.tubo([(x - .8, y, h), (x + .8, y, h)], [.07, .07], 14), f.FERRO)
            for s in (-1, 1):
                p.por(e.tubo([(x + s * .3 - .05, y, h), (x + s * .3 + .05, y, h)], [r, r], 24), f.COBRE, contraste=.4)
                p.por(g.bola((x + s * .8, y, h), .11, 3), "e0a07a")
        for s in (-1, 1):
            volta = [Vector((x + s * .3, y + math.cos(a) * r, cima + math.sin(a) * r)) for a in (i * math.pi / 10 for i in range(11))]
            volta += [Vector((x + s * .3, y - math.cos(a) * r, baixo - math.sin(a) * r)) for a in (i * math.pi / 10 for i in range(11))]
            p.por(e.tubo(volta, [.035] * len(volta), 8, True), "c9b077", contraste=.25)
        sorte = random.Random(3)
        for subindo in (True, False):
            for i in range(5):
                h = baixo + .25 + (i + (0 if subindo else .5)) * .78
                if h > cima - .1:
                    continue
                c, d = y + (r + .2) * (1 if subindo else -1), 1 if subindo else -1
                # Balde de cobre: sobe cheio atrás e desce emborcado na frente.
                n = [[Vector((x + sx * w, c + sy * q, h + d * dz)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for w, q, dz in ((.3, .1, -.2), (.4, .19, .14), (.36, .155, .12), (.27, .08, -.12))]
                p.por(e.costurar(n, False), f.COBRE, contraste=.4, vinco=30)
                if subindo:
                    for j in range(5):
                        p.por(g.pedra((x - .24 + j * .12, c + sorte.uniform(-.05, .05), h + .14), (.12, .11, .1), 80 + i * 5 + j, 1, 8, (.66, .9)), PEDRINHAS[metal][j % 3], contraste=.15, vinco=14)
        # Bica do balde para o funil.
    o.por("liso", maquina)
    calha(o, (x, y - .45, cima - .02), (x, 3.75, cima - .28), metal, 7)


def com_duas_caixas(o, _):
    """Versão 3, 9x2 blocos: tanque dividido, ferro de um lado e cobre do outro, com quatro pilhas."""
    fundicao(o, ("ferro", "cobre"), (6, 3.5, 6, 1.5), 10.0, (-2.9, 2.9))
    for s, metal in ((-1, "ferro"), (1, "cobre")):
        a, b = sorted((s * 5.12, s * 8.98))
        caixa_de_minerio(o, a, b, .05, 3.95, 3.1, metal, 4 + s)
        calha(o, (s * 6.0, 3.25, 3.62), (s * 4.5, 3.25, 2.95), metal, 4 + s)


def madeirame(o, face, teto, W, chamines, com_lampiao=True):
    """Armação de vigas esquadradas, com mãos-francesas curvas, e um telhado de tabuinhas."""
    px, py = W / 2 - .22, face - .1
    escura, clara, media = "6b4527", "a8764a", "7d5230"
    viga = teto + .36
    em_pe = giro("Y", 90)
    for s in (-1, 1):
        # Esteios sobre sapatas de pedra, na frente e atrás.
        for y in (py, 3.78):
            o.cantaria(o.pedras, (.56, .56, .3), lugar(s * px, y, .15))
            o.tabua((viga - .1, .36, .36), lugar(s * px, y, .25 + (viga - .1) / 2, em_pe), escura, clara, .03)
        o.tabua((2.5, .34, .34), lugar(s * px, 2.92, viga + .32, giro("Z", 90)), media, clara, .03)
    # Frechal da frente em duas peças: a de baixo é mais curta, como um degrau.
    o.tabua((W - .05, .42, .4), lugar(0, py, viga + .08), escura, clara, .035)
    o.tabua((W - 1.7, .34, .22), lugar(0, py - .02, viga - .22), media, clara, .03)
    o.tabua((W - .05, .36, .36), lugar(0, 3.78, viga + .08), escura, clara, .03)

    def curvas(p):
        for s in (-1, 1):
            # Mão-francesa cortada de um galho torto.
            q = [(s * (px - .12), py, viga - 1.25), (s * (px - .24), py, viga - .75), (s * (px - .55), py, viga - .36), (s * (px - 1.05), py, viga - .2)]
            p.por(e.barra(q, [(.13, .11), (.13, .13), (.13, .13), (.13, .1)], (0, 1, 0)), media, contraste=.3)
        # Cachorros: as pontas das vigas do telhado, arredondadas.
    o.por("madeira", curvas)

    def ferragens(p):
        for s in (-1, 1):
            # Cintas e chapas de cobre nos encontros.
            for h in (.62, viga - 1.42):
                p.por(e.bloco((s * px, py, h), (.42, .42, .13), .03), f.COBRE, contraste=.4)
                f.pregos(p, [(s * px + d, py - .215, h) for d in (-.12, .12)], .03, "e0a07a")
            p.por(e.bloco((s * px, py - .22, viga + .08), (.44, .04, .44), .012), f.COBRE, contraste=.4)
            f.pregos(p, [(s * px + d, py - .25, viga + .08 + q) for d in (-.14, .14) for q in (-.14, .14)], .032, "e0a07a")
            p.por(e.bloco((s * (W / 2 - .01), py, viga + .08), (.07, .47, .45), .02), f.COBRE, contraste=.4)
    o.por("liso", ferragens)
    if com_lampiao:
        lampiao(o, 0, face - .42, viga - .27)

    # Telhado de uma água: caibros, tabuinhas sobrepostas e rufos de cobre.
    de, ate = Vector((0, 1.62, viga + .42)), Vector((0, 4.02, viga + 1.3))
    rumo = (ate - de).normalized()
    cai = math.degrees(math.atan2(rumo.z, rumo.y))
    comprido = (ate - de).length
    normal = Vector((0, -rumo.z, rumo.y))
    vigas = round(W / 1.45)
    for x in ((i / vigas - .5) * (W - .6) for i in range(vigas + 1)):
        c = de.lerp(ate, .5) - normal * .1
        o.tabua((comprido + .1, .2, .22), lugar(x, c.y, c.z, giro("X", cai), giro("Z", 90)), escura, clara, .025)
    forro = de.lerp(ate, .5) + normal * .035
    o.tabua((comprido, W + .05, .05), lugar(0, forro.y, forro.z, giro("X", cai), giro("Z", 90)), "4a3020", "6b4527", .01)
    sorte = random.Random(17)
    linhas = 5
    for q in range(linhas):
        x = -W / 2 - .08
        c = de + rumo * comprido * (q + .5) / linhas + normal * (.07 + .012 * q)
        while x < W / 2 + .06:
            largo = min(sorte.uniform(.36, .56), W / 2 + .1 - x)
            if W / 2 + .1 - x - largo < .2:
                largo = W / 2 + .1 - x
            m = lugar(x + largo / 2, c.y, c.z, giro("X", cai - 5 + sorte.uniform(-1.2, 1.2)), giro("Z", 90 + sorte.uniform(-1.5, 1.5)))
            o.a.por(sorte.choice(o.telhas), (0, 0, 0), 0, m @ Matrix.Diagonal((sorte.uniform(.95, 1.06), largo - .025, 1, 1)))
            x += largo

    def rufos(p):
        for t, r in ((0, .06), (1, .1)):
            c = de.lerp(ate, t) + normal * (.1 if t else .02) - rumo * (.08 if not t else 0)
            p.por(e.barra([(-W / 2 - .14, c.y, c.z), (W / 2 + .14, c.y, c.z)], [(r + .03, r)] * 2, (0, 1, 0)), f.COBRE, contraste=.4)
        c = de + rumo * comprido * .3 + normal * .2
        f.tufo(p, (-W / 2 + .9, c.y, c.z), .5, .22, 91, 60, lambda d: 0)
        c = de + rumo * comprido * .62 + normal * .22
        f.tufo(p, (W / 2 - .7, c.y, c.z), .36, .16, 92, 40, lambda d: 0)
    o.por("liso", rufos)
    for i, x in enumerate(chamines):
        chamine(o, x, 3.3, viga + 2.32, viga + .55, 3 + i)


def chamine(o, x, y, h, baixo, semente):
    """Chaminé de tijolo que sai do telhado, com chapéu de cobre."""
    def chapeu(p):
        for sx in (-1, 1):
            for sy in (-1, 1):
                p.por(e.tubo([(x + sx * .34, y + sy * .34, h - .05), (x + sx * .34, y + sy * .34, h + .36)], [.04, .04], 10), f.FERRO_ESCURO)
        perfil = [(.78, .3), (.76, .38), (.4, .62), (.1, .8), (.02, .86)]
        aneis = [[Vector((x + math.cos(a) * r * 1.2, y + math.sin(a) * r * 1.2, h + q)) for a in (math.pi / 4 + i * math.tau / 4 for i in range(4))] for r, q in perfil]
        p.por(e.costurar(aneis, False), f.COBRE, contraste=.45, vinco=30)
        p.por(g.bola((x, y, h + .9), .085, 3), "e0a07a")
        p.por(e.bloco((x, y, h - .1), (1.18, 1.18, .12), .03), f.COBRE, contraste=.4)
        p.por(g.caixa((x, y, (baixo + h - .14) / 2), (.86, .86, h - .2 - baixo)), "242227")
    o.por("liso", chapeu)
    for q in range(4):
        alto = (h - .14 - baixo) / 4
        for i in range(4):
            d = giro("Z", i * 90) @ Vector((.13, .36, 0))
            o.cantaria(o.tijolos, (.76, .32, alto - .025), lugar(x + d.x, y + d.y, baixo + (q + .5) * alto, giro("Z", i * 90)))
    o.fumaca(x + .5, y, h + .5, semente)


# Do metal derretido: fundo, meio, luz e o veio da cor do minério.
MINERIO = {"ferro": ("20262d", "47525d", "93a2b0", "c25a2a"), "cobre": ("a8431c", "ee7b3e", "ffc08e", "3fa884")}
MEIO = ("pronta", "pronta", .55, "contorno")
OITO = ("pronta", "pronta", "pronta", "pronta", .55, "contorno", "contorno", "contorno")
FORNALHAS = {
    "pedra": (lambda o: de_pedra(o, MEIO, "ferro"), (-3.9, -8.4, 5.9), (.35, 1.9, 2.6), 38, (3.0, .9, 80)),
    "pedra-dupla": (lambda o: de_pedra(o, OITO, "cobre", True), (-4.7, -11.0, 7.2), (.35, 1.9, 2.7), 38, (5.1, .9, 80)),
    "caixa": (lambda o: com_caixa_ao_lado(o, "ferro"), (-3.6, -13.2, 7.6), (1.9, 1.9, 2.75), 40, (5.3, -1.1, 165)),
    "cofre": (lambda o: com_cofre(o, "ferro"), (-3.4, -14.2, 7.9), (1.45, 2.0, 2.9), 40, (6.5, .3, 130)),
    "cofre-lado": (lambda o: com_cofre(o, "ferro"), (13.4, -10.2, 7.2), (1.7, 2.2, 2.75), 40, (2.6, -3.0, 150)),
    "completa": (lambda o: completa(o, "ferro"), (-5.2, -16.4, 8.9), (.6, 2.2, 2.8), 40, (6.3, .4, 110)),
    "completa-abrigo": (lambda o: completa(o, "ferro"), (-15.0, -10.0, 7.6), (-.6, 2.0, 2.5), 40, (4.0, -3.0, -130)),
    "elevador": (lambda o: com_elevador(o, "ferro"), (-6.2, -10.8, 7.4), (.2, 2.7, 3.2), 40, (4.0, .8, 75)),
    "elevador-atras": (lambda o: com_elevador(o, "ferro"), (-6.6, 17.0, 8.2), (-.3, 3.6, 3.0), 40, (-.2, 7.0, 0)),
    "dupla": (lambda o: com_duas_caixas(o, None), (-5.5, -19.0, 9.6), (0, 1.9, 2.5), 40, (7.4, -1.1, 165)),
}


# ---- Fotos ----

def principal():
    pasta, *pedidas = sys.argv[sys.argv.index("--") + 1:]
    pedida = pedidas[0]
    if pedida in ("barras",):
        g.pintar_textura = g.assar_escultura = lambda *_: None
    cena, armadura, corpo, metal, camera, texto, foto = e.estudio(os.path.join(pasta, "fundicao-" + pedida))
    texto.hide_render = True
    for luz in sorted((q.data for q in cena.objects if q.type == "LIGHT"), key=lambda l: -l.energy)[1:]:
        luz.use_shadow = False
    z.chao(cena)
    camera.data.type = "PERSP"

    def mirar(de, para, lente, largo, alto):
        cena.render.resolution_x, cena.render.resolution_y, camera.data.lens = largo, alto, lente
        e.olhar(camera, de, para)

    def parar(onde, escala):
        armadura.matrix_world = onde @ Matrix.Scale(escala, 4)
        p = g.Pose(armadura)
        g.parado(p, .1)
        p.gravar(1)
        cena.frame_set(1)
        bpy.context.view_layer.update()

    if pedida.startswith("costas"):
        a, metais = z.Armazem(), Metais()
        monte = mo.Montagem()
        mo.shoiko(monte)
        carga_nas_costas(monte, metais, pedida.split("-")[1])
        fotos = []
        cena.render.resolution_x, cena.render.resolution_y = 560, 660
        camera.data.lens = 58
        for t, andando, rumo in ((0, False, (.25, -3, .9)), (.1, True, (2.6, -1.9, 1.1)), (.35, True, (2.2, 2.4, .9))):
            p = g.Pose(armadura)
            onde = mo.pose(p, t, andando)
            p.gravar(1)
            bpy.context.view_layer.update()
            monte.pintar(armadura, onde)
            alvo = Vector((0, -.2, .84))
            e.olhar(camera, alvo + Vector(rumo).normalized() * 4.0, alvo)
            fotos.append(foto())
        folha = np.hstack(fotos)
    elif pedida in ("barras", "pilhas"):
        a, metais = z.Armazem(), Metais()
        if pedida == "barras":
            for q in corpo:
                q.hide_render = True
            for i, m in enumerate(METAIS):
                a.em(i * 1.25 - .62, 0, .001, 14)
                a.por(metais.feitas[m][1], (0, 0, ALTA / 2))
                a.por(metais.feitas[m][2], (.05, .62, ALTA / 2), 8)
            mirar((-.35, -2.7, 1.75), (0, .22, .12), 58, 1300, 720)
        else:
            for i, (m, quantas) in enumerate((("ferro", 8), ("ferro", 32), ("cobre", 13), ("cobre", 32))):
                a.em(i * 2.5 - 3.75, 0, 0)
                a.estrado()
                metais.pilha(a, m, quantas)
            parar(lugar(-2.5, -1.2, 0, giro("Z", -160)), g.ESCALA)
            mirar((-2.6, -10.2, 5.6), (0, -.2, .5), 40, 1700, 760)
        folha = foto()
    else:
        o = Fornalha(metal)
        montar, de, para, lente, vizinho = FORNALHAS[pedida]
        montar(o)
        if vizinho:
            parar(lugar(*vizinho[:2], 0, giro("Z", vizinho[2])), f.S)
        else:
            for q in corpo:
                q.hide_render = True
        mirar(de, para, lente, *((1700, 900) if pedida == "dupla" else (1500, 1000) if pedida.startswith("completa") else (1300, 1000)))
        folha = foto()
        v = [q.matrix_world @ Vector(w) for q in o.a.feitos if q.type == "MESH" for w in q.bound_box]
        print("MEDIDA", pedida, [(round(min(w[i] for w in v) / 2, 2), round(max(w[i] for w in v) / 2, 2)) for i in range(3)], "blocos",
              sum(sum(len(w.vertices) - 2 for w in q.data.polygons) for q in o.a.feitos if q.type == "MESH"), "triângulos")
    e.salvar(folha, os.path.join(pasta, f"fundicao-{pedida}.png"))


if __name__ == "__main__":
    principal()
