"""Propostas da oficina de equipamentos: bancada do arqueiro (3x2), bancada avançada de arco, besta e flechas (5x2, dois Gelmos), forja com bigorna (3x2) e armeiro para 5 conjuntos (3x1).

blender --background --factory-startup --python ferramentas/oficina.py -- pasta foto [foto...]
Fotos: arco, arco-perto, arco-produtos, avancada, avancada-perto, avancada-produtos, forja, forja-perto, forja-produtos, armeiro, armeiro-estados, armeiro-classes, medidas
Mesmas medidas de armazem.py: um bloco do jogo tem 2 unidades. Nas bancadas, a origem é o lugar do Gelmo, virado para +Y.
Os equipamentos são os de equipamentos.py e classes.py, no tamanho em que o Gelmo os usa.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import armazem as z
import classes as c
import corda as k
import equipamentos as e
import gelmo as g

S = k.GELMO * g.ESCALA  # Do tamanho das peças do Gelmo para o da cena.
FERRO, FERRO_ESCURO, FERRO_GASTO, COBRE, PATINA = "6f7780", "4d545b", "a9b2ba", "b9683f", "6f9a84"
TIJOLO, JUNTA = ("8b857a", "7d776d", "989184", "857b6c"), "4a443c"
COURO, COURO_ESCURO = "7a4a2c", "4f2f1e"
FANTASMA = "8fe6ea"


def giro(eixo, graus):
    return Matrix.Rotation(math.radians(graus), 4, eixo)


def lugar(x, y, h, *giros):
    m = Matrix.Translation((x, y, h))
    for q in giros:
        m = m @ q
    return m


class Oficina:
    """Junta as peças soltas de uma bancada, com atalhos para cada material."""
    no_jogo = False

    def __init__(self, metal):
        self.a = z.Armazem()
        self.a.em()
        self.metal = metal
        self.mat = {n: bpy.data.materials[n] for n in ("madeira", "casca", "liso", "pedrinha")}
        self.mat["brasa"] = self.aceso("brasa", 1.1)
        self.mat["quente"] = self.aceso("quente", .9)
        self.mat["fantasma"] = self.vulto()
        self.semente = 700
        self.modelos = {}

    @staticmethod
    def aceso(nome, forca):
        """Brilha com a cor pintada em cada ponto."""
        m = g.criar_material(nome)
        nos = m.node_tree.nodes
        pele = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
        m.node_tree.links.new(next(n for n in nos if n.type == "VERTEX_COLOR").outputs["Color"], pele.inputs["Emission Color"])
        pele.inputs["Emission Strength"].default_value = forca
        return m

    @staticmethod
    def vulto():
        """A silhueta do que será feito: quase vazia no meio e acesa no contorno."""
        m = g.criar_material("fantasma", .4)
        m.use_backface_culling = True
        m.surface_render_method = "BLENDED"
        nos, liga = m.node_tree.nodes, m.node_tree.links.new
        pele = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
        for q in list(pele.inputs["Base Color"].links):
            m.node_tree.links.remove(q)
        for entrada in ("Base Color", "Emission Color"):
            pele.inputs[entrada].default_value = (*g.linear(FANTASMA), 1)
        pele.inputs["Emission Strength"].default_value = .35
        beira, faixa = nos.new("ShaderNodeLayerWeight"), nos.new("ShaderNodeMapRange")
        beira.inputs["Blend"].default_value = .35
        for nome, v in (("From Min", 0), ("From Max", .75), ("To Min", .26), ("To Max", .85)):
            faixa.inputs[nome].default_value = v
        liga(beira.outputs["Facing"], faixa.inputs["Value"])
        liga(faixa.outputs["Result"], pele.inputs["Alpha"])
        return m

    # ---- Peças ----

    def por(self, material, montar, onde=None):
        self.a.por(z.malha(montar.__name__, self.mat[material], montar), (0, 0, 0), 0, onde)

    def tabua(self, tamanho, onde, cor=k.MADEIRA, clara=k.CLARA, gasto=.016):
        self.semente += 1
        self.a.por(z.caixa_gasta(f"tabua_{self.semente}", self.mat["madeira"], tamanho, gasto, self.semente, cor, clara, .06), (0, 0, 0), 0, onde)

    def pedra(self, tamanho, onde, cor):
        self.semente += 1
        self.a.por(z.caixa_gasta(f"pedra_{self.semente}", self.mat["pedrinha"], tamanho, .05, self.semente, cor, "aaa496", .06), (0, 0, 0), 0, onde)

    def pau(self, de, ate, r0, r1, galhos=(), curva=None):
        """Tronco com casca, de um ponto a outro."""
        self.semente += 1
        de, ate = Vector(de), Vector(ate)
        eixo = (ate - de).to_track_quat("X", "Z" if abs((ate - de).normalized().z) < .8 else "Y").to_matrix().to_4x4()
        self.a.por(k.tronco(f"tronco_{self.semente}", self.mat["casca"], (ate - de).length / 2, r0, r1, self.semente, curva, galhos), (de + ate) / 2, 0, eixo)

    def modelo(self, montar, material=None):
        chave = (montar.__name__, material)
        if chave not in self.modelos:
            self.modelos[chave] = z.malha(montar.__name__, self.mat[material] if material else self.metal, montar)
        return self.modelos[chave]

    def equipamento(self, montar, onde, material=None):
        self.a.por(self.modelo(montar, material), (0, 0, 0), 0, onde @ Matrix.Scale(S, 4))

    def fazendo(self, montar, onde, feito, eixo, quente=False):
        """Silhueta inteira e, dentro dela, a parte já feita, que cresce ao longo do eixo (0 a 2)."""
        def pedaco(material, sobra):
            dado = self.modelo(montar, material).copy()
            if 0 < feito < 1:
                bm = bmesh.new()
                bm.from_mesh(dado)
                valores = [v.co[eixo] for v in bm.verts]
                corte = min(valores) + (max(valores) - min(valores)) * feito
                rumo = Vector([1 if i == eixo else 0 for i in range(3)])
                bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=rumo * corte, plane_no=rumo, clear_outer=not sobra, clear_inner=sobra)
                bm.to_mesh(dado)
                bm.free()
            return dado
        if feito < 1:
            self.a.por(pedaco("fantasma", True), (0, 0, 0), 0, onde @ Matrix.Scale(S, 4))
        if feito <= 0:
            return
        dado = pedaco(None, False)
        if quente:
            # Só a lâmina fica em brasa, mais clara longe do cabo.
            dado.materials.append(self.mat["quente"])
            cores = dado.color_attributes["Cor"].data
            for f in dado.polygons:
                if f.center[eixo] < quente:
                    continue
                f.material_index = 1
                for q in f.loop_indices:
                    h = min(1, max(0, (dado.vertices[dado.loops[q].vertex_index].co[eixo] - quente) / .3))
                    cores[q].color = (*(g.linear("d8431a") * (1 - h) + g.linear("ffa53a") * h), 1)
        self.a.por(dado, (0, 0, 0), 0, onde @ Matrix.Scale(S, 4))

def volta_de_corda(p, centro, raio, eixo="Z", voltas=3, grossa=.026):
    centro = Vector(centro)
    for d in range(voltas):
        h = (d - (voltas - 1) / 2) * grossa * 1.85
        pontos = [Vector((math.cos(a) * raio, math.sin(a) * raio, h)) for a in (i * math.tau / 20 for i in range(20))]
        if eixo == "Y":
            pontos = [Vector((q.x, q.z, q.y)) for q in pontos]
        elif eixo == "X":
            pontos = [Vector((q.z, q.x, q.y)) for q in pontos]
        p.por(e.tubo([centro + q for q in pontos], [grossa] * 20, 8, True), k.CORDA, contraste=.25)


def pregos(p, lugares, raio=.032, cor="8c8a84"):
    for q in lugares:
        p.por(g.bola(q, raio, 2), cor)


def tufo(p, centro, largo, fundo, semente, quantos=60, sobe=lambda x: 0):
    """Musgo baixo, em folhinhas."""
    sorte = random.Random(semente)
    for _ in range(quantos):
        x, y = sorte.gauss(0, .4), sorte.gauss(0, .4)
        if x * x + y * y > 1:
            continue
        r = sorte.uniform(.035, .06)
        bm = g.bola((0, 0, 0), 1, 2)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(centro) + Vector((x * largo, y * fundo, .03 * (1 - x * x - y * y) - .05 * y * y + sobe(x * largo)))) @ Matrix.Diagonal((r * 1.3, r * 1.2, r * .7, 1)), verts=bm.verts)
        p.por(bm, sorte.choice(("7c9440", "8ea34c", "6d873a", "9bb058")), contraste=.3)


# ---- Bancada do arqueiro ----

MESA = 1.2


def bancada_de_arco(o):
    """3x2 lugares, só de madeira, corda e pedra: arcos à esquerda, flechas de pedra à direita e o produto entre os dois."""
    fundo, frente, px = 2.7, 1.25, 2.5

    def pes(p):
        for i, (x, y) in enumerate(((-px, fundo), (px, fundo), (-px + .1, frente), (px - .1, frente))):
            k.pe_de_pedra(p, x, y, 60 + i, (.42, .34, .42) if y > 2 else (.36, .33, .34))
    o.por("pedrinha", pes)
    for x in (-px, px):
        o.pau((x, fundo, .2), (x * .97, fundo, 3.35), .17, .14, ((.3, 2.5),) if x < 0 else ((-.4, .8),))
        o.pau((x * .96, frente, .2), (x * .96, frente, MESA - .1), .14, .13)

    # A viga é um arco deitado, com a corda esticada por baixo: diz de longe o que se faz ali.
    def curvatura(x):
        s = abs(x) / 3.05
        return .62 * (1 - s * s) + .5 * max(0, s - .8) ** 1.2 * 2
    o.pau((-3.05, fundo, 3.0), (3.05, fundo, 3.0), .16, .16, ((-1.1, 1.3), (1.5, 2.2)), curvatura)

    def cordame(p):
        alto = 3.0 + curvatura(2.92)
        p.por(e.tubo([(-2.92, fundo - .19, alto - .1), (0, fundo - .2, alto - .16), (2.92, fundo - .19, alto - .1)], [.036] * 3, 10), "e2cf9f", contraste=.2)
        for x in (-2.92, 2.92):
            volta_de_corda(p, (x, fundo, alto), .185, "X", 4)
        volta_de_corda(p, (0, fundo, 3.0 + curvatura(0)), .185, "X", 9)
        for x in (-px * .975, px * .975):
            for sinal in (1, -1):
                rumo, largo = Vector((1, 0, sinal)).normalized(), Vector((-sinal, 0, 1)).normalized()
                for d in (-1, 0, 1):
                    meio = Vector((x, fundo, 3.0 + curvatura(x) - .02))
                    p.por(e.tubo([meio + largo * d * .046 + rumo * math.cos(q) * .22 + Vector((0, math.sin(q) * .18, 0)) for q in (i * math.tau / 16 for i in range(16))], [.026] * 16, 8, True), k.CORDA, contraste=.25)
            volta_de_corda(p, (x * 1.02, fundo, .78), .185, "Z", 4)
    o.por("liso", cordame)

    # Fundo de tábuas, prateleira e mesa.
    for i, h in enumerate((1.52, 1.86, 2.2)):
        o.tabua((4.98 - .1 * (i % 2), .33, .08), lugar(.02 * i, fundo - .2, h, giro("X", 90), giro("Z", (.4, -.3, .3)[i])), k.ESTRUTURA if i % 2 else "7a5029")
    o.tabua((4.7, .5, .09), lugar(0, fundo - .44, 2.46), k.MADEIRA)
    for x in (-1.9, 0, 1.9):
        o.tabua((.34, .09, .09), lugar(x, fundo - .37, 2.28, giro("Y", 90)), k.ESCURA, k.MADEIRA)
    for i, y in enumerate((1.12, 1.47, 1.82, 2.17)):
        o.tabua((5.5 - .08 * (i % 2), .34, .13), lugar(.02 * i, y, MESA - .065), k.MADEIRA if i % 2 else "a5723f")
    for x in (-2.4, 2.4):
        o.tabua((1.5, .17, .15), lugar(x, 1.7, MESA - .2, giro("Z", 90)), k.ESCURA, k.MADEIRA)
    o.tabua((4.9, .12, .2), lugar(0, 1.02, MESA - .22, giro("X", 0)), k.ESTRUTURA)

    def miudezas(p):
        # Cavilhas de madeira no lugar de pregos: aqui ainda não há metal.
        pregos(p, [(x, y, MESA + .004) for x in (-2.4, 2.4) for y in (1.12, 1.47, 1.82, 2.17)] + [(x, fundo - .245, h + d) for x in (-2.3, 2.3) for h in (1.52, 1.86, 2.2) for d in (-.06, .06)], .036, "d3a56a")
        # Novelos de corda de arco na prateleira.
        for x, cor in ((-.25, "e2cf9f"), (.12, "b98d4c")):
            for h in range(5):
                raio = .13 - .02 * abs(h - 2) / 2
                p.por(e.tubo([(x + math.cos(q) * raio, 2.24 + math.sin(q) * raio, 2.53 + h * .05) for q in (i * math.tau / 18 for i in range(18))], [.03] * 18, 8, True), cor, contraste=.25)
            p.por(e.tubo([(x, 2.24, 2.5), (x, 2.24, 2.82)], [.07, .05], 12), k.ESCURA)
        # Pote de penas.
        p.por(e.tubo([(-.72, 2.24, 2.51), (-.72, 2.24, 2.62), (-.72, 2.24, 2.76), (-.72, 2.24, 2.8)], [.11, .15, .12, .13], 18), "a4684a", contraste=.25)
        for i in range(6):
            a = i * math.tau / 6
            pena = e.lamina([(0, 0), (.05, .1), (.045, .26), (0, .36), (-.045, .26), (-.05, .1)], .012, .012)
            pena.transform(lugar(-.72 + math.cos(a) * .05, 2.24 + math.sin(a) * .05, 2.76, giro("Z", math.degrees(a)), giro("Y", 16)))
            p.por(pena, ("8c3b3b", "e8e2d2", "5f8040")[i % 3])
        # Raspas de madeira na mesa e no chão.
        sorte = random.Random(5)
        for _ in range(26):
            x, y = sorte.uniform(-2.3, -.6), sorte.choice((sorte.uniform(1.1, 1.5), sorte.uniform(.2, .9)))
            h = MESA + .02 if y > 1 else .02
            a, r = sorte.uniform(0, 6.3), sorte.uniform(.03, .055)
            espira = [Vector((x, y, h + r)) + Vector((math.cos(a) * t * .035, math.sin(a) * t * .035, 0)) + Vector((-math.sin(a) * math.cos(t) * r, math.cos(a) * math.cos(t) * r, math.sin(t) * r)) for t in (q * .7 for q in range(8))]
            p.por(e.barra(espira, [(.022, .004)] * 8, (math.cos(a), math.sin(a), 0)), "dcb67a", contraste=.2)
    o.por("liso", miudezas)

    # Lado do arco: forma de vergar presa à mesa, com uma vara já curvada entre os pinos.
    def forma(p):
        base = [(-2.42 + 1.5 * t, 1.94 - .3 * math.sin(math.pi * t), MESA + .07) for t in (i / 8 for i in range(9))]
        p.por(e.barra(base, [(.12, .07)] * 9, (0, 1, 0)), k.ESCURA, contraste=.25)
        p.por(e.barra([Vector(q) + Vector((0, -.17, .03)) for q in base], [(.034, .05)] * 9, (0, 1, 0)), "d9a868", contraste=.25)
        for i in (1, 4, 7):
            q = Vector(base[i]) + Vector((0, -.26, 0))
            p.por(e.tubo([q + Vector((0, 0, -.05)), q + Vector((0, 0, .2))], [.045, .05], 14), k.CLARA, contraste=.2)
    o.por("madeira", forma)

    # Lado das flechas: pedra de lascar, com pontas prontas e lascas em volta.
    o.pedra((.72, .5, .17), lugar(1.95, 1.72, MESA + .08, giro("Z", 8)), "8f887b")

    def lascas(p):
        sorte = random.Random(17)
        for i in range(5):
            bm = e.lascar(e.lamina([(-.03, -.12), (-.1, -.04), (0, .16), (.1, -.05), (.03, -.12)], .06, .03), i)
            bm.transform(lugar(1.5 + i * .19, 1.25 + .07 * (i % 2), MESA + .035, giro("Z", 40 * i), giro("Y", 90)))
            p.por(bm, e.PEDRA if i % 2 else e.PEDRA_CLARA, contraste=.4, vinco=25)
        for i in range(24):
            r = sorte.uniform(.02, .045)
            p.por(g.pedra((sorte.uniform(1.45, 2.45), sorte.uniform(1.4, 2.0), MESA + .015), (r, r, r * .5), i, 1, 7, (.7, .92)), sorte.choice((e.PEDRA, e.PEDRA_CLARA)), contraste=.3, vinco=25)
        # Seixo de bater, sobre a pedra.
        p.por(g.pedra((2.05, 1.7, MESA + .27), (.17, .13, .12), 4, 3, 10, (.8, .95)), "6f6d6a", contraste=.35)
    o.por("pedrinha", lascas)

    # Painel: varas de arco, flechas e um arco de aço da besta, pendurados em pinos.
    def penduricalhos(p):
        for x in (-2.0, -1.72):
            p.por(e.barra([(x, 2.36, 1.42), (x - .07, 2.36, 1.8), (x, 2.36, 2.2)], [(.04, .03), (.05, .034), (.036, .03)]), "d9a868" if x < -1.9 else "c08a50", contraste=.25)
        # Feixe de fibra pendurado: é o que vira corda, chapéu e colete.
        sorte = random.Random(23)
        for x0 in (1.35, 1.95):
            for i in range(26):
                a = sorte.uniform(-1, 1)
                p.por(e.barra([(x0 + a * .05, 2.4, 2.2), (x0 + a * .07, 2.36, 2.0), (x0 + a * .19, 2.38 - sorte.uniform(0, .07), 1.5 + sorte.uniform(0, .12))], [(.014, .01), (.016, .01), (.005, .004)]), sorte.choice(("9aa552", "b0a65a", "c2b06a")), contraste=.25)
            for h in (2.0, 2.04):
                p.por(e.tubo([(x0 + math.cos(q) * .085, 2.37 + math.sin(q) * .05, h) for q in (k_ * math.tau / 16 for k_ in range(16))], [.02] * 16, 8, True), k.CORDA)
            p.por(e.tubo([(x0, 2.48, 2.2), (x0, 2.32, 2.24)], [.035, .04], 10), k.CLARA)
    o.por("liso", penduricalhos)
    for i in range(5):
        o.equipamento(e.flecha, lugar(-1.2 + i * .19, 2.36, 1.86, giro("Z", 20 * i)) @ Matrix.Scale(.5, 4))
    o.equipamento(e.martelo_de_pedra, lugar(1.12, 1.95, MESA + .15, giro("Z", 60), giro("X", 90), giro("Y", 90)) @ Matrix.Scale(.8, 4))

    # Chapéu pronto num canto da prateleira e rolos de corda no outro.
    o.equipamento(c.chapeu_do_arqueiro, lugar(-1.65, 2.24, 2.62, giro("Z", 192)) @ Matrix.Scale(.6, 4) @ Matrix.Translation((0, 0, -1.12 * S)))

    def rolos(p):
        for x in (1.25, 1.85):
            for h in range(4):
                p.por(e.tubo([(x + math.cos(q) * .19, 2.24 + math.sin(q) * .17, 2.545 + h * .07) for q in (i * math.tau / 24 for i in range(24))], [.04] * 24, 10, True), k.CORDA if h % 2 else "c79f5b", contraste=.25)
    o.por("liso", rolos)

    # Balde de flechas, no pé esquerdo.
    def balde(p):
        for i in range(12):
            a = i * math.tau / 12
            d = Vector((math.cos(a), math.sin(a), 0))
            p.por(e.barra([Vector((-2.62, .62, .04)) + d * .27, Vector((-2.62, .62, .72)) + d * .33], [(.082, .026)] * 2, (-math.sin(a), math.cos(a), 0)), k.CLARA if i % 2 else k.MADEIRA, contraste=.25)
        for h, r in ((.2, .315), (.56, .35)):
            volta_de_corda(p, (-2.62, .62, h), r, "Z", 3)
        p.por(e.tubo([(-2.62, .62, .1), (-2.62, .62, .5)], [.24, .28], 18), k.ESCURA)
    o.por("madeira", balde)
    for i, (x, y) in enumerate(((-.1, .05), (.08, .1), (.02, -.1), (-.12, -.12), (.14, -.04))):
        o.equipamento(e.flecha, lugar(-2.62 + x, .62 + y, .95 + .05 * (i % 3), giro("Y", x * 60), giro("X", 180 - y * 60), giro("Z", 30 * i)) @ Matrix.Scale(.85, 4))

    def verde(p):
        for x, largo, semente in ((-2.0, .42, 3), (1.35, .32, 4)):
            tufo(p, (x, fundo, 3.13), largo, .12, semente, 60, lambda d, x=x: curvatura(x + d))
    o.por("liso", verde)


def arco_comum(p):
    """Arco de galho, só com corda e couro: o avançado é o que leva cobre."""
    linha = [(.0, 0), (.004, .1), (-.02, .25), (-.085, .4), (-.125, .49), (-.105, .56)]
    for s in (1, -1):
        p.por(e.barra([(0, y, s * q) for y, q in linha], [(.031, .026), (.03, .025), (.027, .019), (.022, .015), (.017, .013), (.013, .009)]), e.GALHO, contraste=.3)
        for q in (.115, .135, .155):
            p.por(e.tubo([(math.cos(a) * .034, .002 + math.sin(a) * .029, s * q) for a in (i * math.tau / 12 for i in range(12))], [.009] * 12, 6, True), e.FIBRA)
        p.por(e.tubo([(0, -.119, s * .47), (0, -.122, s * .5)], [.022, .021], 10), e.FIBRA)
    e.enrolado(p, -.09, .09, .031, e.COURO)
    p.por(e.tubo([(0, -.125, -.495), (0, -.125, .495)], [.0045, .0045], 4), "e8e2d2")


def aljava_solta(p):
    """A aljava do arqueiro, trazida do lugar das costas para a origem."""
    class Aqui:
        def por(self, bm, cor, **q):
            bm.transform(Matrix.Rotation(math.radians(14), 4, "Y") @ Matrix.Translation((.12, .45, -.52)))
            p.por(bm, cor, **q)
    e.aljava(Aqui())


def quatro_de_pedra(p):
    for i in range(4):
        e.uma_flecha(p, Matrix.Translation(((i - 1.5) * .105, 0, -.34 + .012 * (i % 2))), "pedra")


# O que a bancada faz: peça, onde fica na mesa e o eixo em que ela cresce.
FEITOS_NO_ARCO = {
    "arco": (arco_comum, lambda: lugar(0, 1.36, MESA + .08, giro("Y", 90)), 2),
    "chapeu": (c.chapeu_do_arqueiro, lambda: lugar(0, 1.45, MESA + .2, giro("Z", 180)) @ Matrix.Translation((0, 0, -1.08 * S)), 2),
    "colete": (c.colete_de_fibra, lambda: lugar(0, 1.5, MESA + .02, giro("Z", 180)) @ Matrix.Translation((0, 0, -.35 * S)), 2),
    "aljava": (aljava_solta, lambda: lugar(0, 1.45, MESA + .01, giro("Z", 180)), 2),
    "flechas": (quatro_de_pedra, lambda: lugar(0, 1.4, MESA + .07, giro("Y", 90), giro("Z", 90)), 2),
}


# ---- Bancada avançada ----

POSTOS = (-2.45, 2.45)  # Onde cada Gelmo fica: armas à esquerda, flechas à direita.


def lote(tipo):
    """Quatro flechas do mesmo tipo, lado a lado."""
    def montar(p):
        for i in range(4):
            e.uma_flecha(p, Matrix.Translation(((i - 1.5) * .105, 0, -.34 + .012 * (i % 2))), tipo)
    montar.__name__ = "lote_" + tipo
    return montar


LOTES = {t: lote(t) for t in e.FLECHAS}


def bancada_avancada(o):
    """5x2 lugares, para dois Gelmos: armas à esquerda, cadinho no meio e flechas à direita. Ferro na estrutura, cobre no acabamento."""
    fundo, frente, px = 2.7, 1.25, 4.62
    viga = 3.3

    def pes(p):
        for i, x in enumerate((-px, -1.3, 1.3, px)):
            k.pe_de_pedra(p, x, fundo, 90 + i, (.42, .33, .42))
        for i, x in enumerate((-px, 0, px)):
            k.pe_de_pedra(p, x, frente, 95 + i, (.36, .32, .34))
    o.por("pedrinha", pes)
    for i, x in enumerate((-px, -1.3, 1.3, px)):
        o.pau((x, fundo, .2), (x, fundo, viga + .05), .17, .145, ((.4, 2.5),) if i == 1 else ())
    for x in (-px, 0, px):
        o.pau((x, frente, .2), (x, frente, MESA - .1), .15, .14)
    o.pau((-5.0, fundo, viga), (5.0, fundo, viga), .17, .155, ((-3.1, 1.4), (3.3, 2.0)), lambda x: .04 * math.sin(x * .9))

    # Mesa, painéis e prateleiras.
    for i, y in enumerate((1.12, 1.47, 1.82, 2.17)):
        o.tabua((9.86 - .06 * (i % 2), .34, .15), lugar(.02 * i, y, MESA - .075), k.MADEIRA if i % 2 else "a5723f")
    o.tabua((9.3, .13, .22), lugar(0, 1.04, MESA - .25), k.ESTRUTURA)
    for s in (-1, 1):
        for i, h in enumerate((1.52, 1.86, 2.2)):
            o.tabua((3.5, .33, .08), lugar(s * 2.96 + .015 * i, fundo - .2, h, giro("X", 90), giro("Z", (.4, -.3, .3)[i])), k.ESTRUTURA if i % 2 else "7a5029")
        o.tabua((3.4, .5, .09), lugar(s * 2.96, fundo - .44, 2.46), k.MADEIRA)
        # Prateleira de baixo, para as barras de metal.
        for i, y in enumerate((1.75, 2.15)):
            o.tabua((3.9, .38, .09), lugar(s * 2.7, y, .44), k.MADEIRA if i else "a5723f")
        for x in (.95, 4.5):
            o.tabua((1.5, .14, .12), lugar(s * x, 1.95, .34, giro("Z", 90)), k.ESCURA, k.MADEIRA)
        o.tabua((.74, .62, .34), lugar(s * .74, 1.24, MESA - .37), "8d5f35")
        o.tabua((.68, .05, .28), lugar(s * .74, .92, MESA - .37), k.CLARA)

    def ferragens(p):
        # Cintas nos postes e esquadros na viga.
        for x in (-px, -1.3, 1.3, px):
            for h, r in ((.72, .185), (viga - .42, .168)):
                p.por(e.barra([(x + math.cos(a) * r, fundo + math.sin(a) * r, h) for a in (i * math.tau / 28 for i in range(28))], [(.055, .02)] * 28, (0, 0, 1), True), FERRO_ESCURO, contraste=.35)
            p.por(e.bloco((x, fundo - .172, viga - .02), (.46, .035, .15), .012), FERRO_ESCURO, contraste=.35)
            p.por(e.bloco((x, fundo - .172, viga - .24), (.15, .035, .42), .012), FERRO_ESCURO, contraste=.35)
            pregos(p, [(x + d, fundo - .195, viga - .02) for d in (-.17, .17)] + [(x, fundo - .195, viga - .36)], .03, FERRO_GASTO)
        # Pontas da viga em cobre.
        for s in (-1, 1):
            p.por(e.tubo([(s * 4.72, fundo, viga - .03), (s * 5.06, fundo, viga - .03)], [.19, .182], 28), COBRE, contraste=.35)
            pregos(p, [(s * 4.88, fundo + math.sin(a) * .19, viga - .03 + math.cos(a) * .19) for a in (-.6, -1.6, -2.5)], .025, "e0a07a")
        # Chapas de ferro abraçando a mesa e friso de cobre na frente.
        for x in (-4.62, -1.05, 1.05, 4.62):
            p.por(e.bloco((x, 1.64, MESA + .006), (.2, 1.44, .022), .008), FERRO, contraste=.3)
            p.por(e.bloco((x, .935, MESA - .09), (.2, .03, .2), .008), FERRO, contraste=.3)
            pregos(p, [(x, y, MESA + .02) for y in (1.05, 1.47, 1.82, 2.2)] + [(x, .915, MESA - .09)], .03, FERRO_GASTO)
        for a, b in ((-4.5, -1.17), (-.93, .93), (1.17, 4.5)):
            p.por(e.bloco(((a + b) / 2, .942, MESA - .075), (b - a, .022, .085), .007), COBRE, contraste=.35)
            n = max(3, round((b - a) / .42))
            pregos(p, [(a + (b - a) * (i + .5) / n, .928, MESA - .075) for i in range(n)], .02, "e0a07a")
        for s in (-1, 1):
            p.por(e.tubo([(s * .74 - .15, .9, MESA - .33), (s * .74 - .12, .83, MESA - .4), (s * .74 + .12, .83, MESA - .4), (s * .74 + .15, .9, MESA - .33)], [.022] * 4, 10), COBRE, contraste=.3)
            for x in (1.35, 4.55):
                pregos(p, [(s * x, fundo - .245, h + d) for h in (1.52, 1.86, 2.2) for d in (-.07, .07)], .03, FERRO_GASTO)
            # Mãos-francesas de ferro das prateleiras.
            for x in (1.75, 4.2):
                p.por(e.barra([(s * x, fundo - .25, 2.16), (s * x, fundo - .42, 2.24), (s * x, fundo - .6, 2.41)], [(.035, .016)] * 3), FERRO_ESCURO, contraste=.3)
        # Lampiões de cobre pendurados na viga.
        for x in (-4.42, 4.42):
            y, h = fundo - .33, 2.86
            p.por(e.tubo([(x, fundo - .05, viga + .17), (x, y, viga + .1), (x, y, h + .2)], [.018] * 3, 8), FERRO_ESCURO)
            p.por(e.tubo([(x, y, h + .13), (x, y, h + .17), (x, y, h + .22)], [.15, .11, .03], 20), COBRE, contraste=.35)
            p.por(e.tubo([(x, y, h - .19), (x, y, h - .14)], [.13, .14], 20), COBRE, contraste=.35)
            for i in range(6):
                a = i * math.tau / 6
                d = Vector((math.cos(a) * .12, math.sin(a) * .12, 0))
                p.por(e.tubo([Vector((x, y, h - .15)) + d, Vector((x, y, h + .14)) + d], [.0135, .0135], 8), FERRO_ESCURO)
    o.por("liso", ferragens)

    def chamas(p):
        for x in (-4.42, 4.42):
            p.por(e.tubo([(x, fundo - .33, 2.72), (x, fundo - .33, 2.8), (x, fundo - .33, 2.94)], [.04, .07, .012], 16), "ffb84a")
    o.por("brasa", chamas)

    # Emblema: um arco de besta em ferro, com pontas de cobre, no meio da viga.
    def emblema(p):
        y, h = fundo - .23, viga + .2
        linha = [(0, .5), (.4, .48), (.8, .33), (1.12, .06), (1.34, -.1), (1.52, -.1)]
        for s in (1, -1):
            p.por(e.barra([(s * x, y, h + z_) for x, z_ in linha], [(.13, .085), (.12, .08), (.1, .065), (.075, .05), (.055, .04), (.03, .025)], (0, 1, 0)), FERRO, contraste=.4)
            p.por(e.barra([(s * x, y, h + z_ - .1) for x, z_ in ((0, .49), (.35, .47), (.68, .37), (.8, .31))], [(.085, .05), (.08, .045), (.06, .035), (.03, .02)], (0, 1, 0)), COBRE, contraste=.35)
            p.por(e.barra([(s * 1.3, y, h - .075), (s * 1.4, y, h - .11)], [(.075, .06), (.07, .055)], (0, 1, 0)), COBRE, contraste=.35)
        p.por(e.tubo([(-1.35, y, h - .1), (1.35, y, h - .1)], [.024, .024], 8), "e2cf9f")
        p.por(e.bloco((0, y - .02, h + .23), (.3, .34, .85), .05), "6b4a32", contraste=.3)
        p.por(e.bloco((0, y - .2, h + .5), (.38, .06, .2), .02), COBRE, contraste=.35)
        p.por(e.bloco((0, y - .2, h - .08), (.38, .06, .14), .02), FERRO_ESCURO, contraste=.35)
        pregos(p, [(d, y - .235, h + q) for d in (-.13, .13) for q in (.5, -.08)], .03, FERRO_GASTO)
    o.por("liso", emblema)

    # ---- Meio: cadinho onde se derrete o metal das pontas, com o molde na frente. ----
    o.pedra((1.55, .98, .14), lugar(0, 1.86, MESA + .06), "948c7e")
    for i in range(8):
        a = i * math.tau / 8 + .39
        o.pedra((.36, .2, .24), lugar(math.cos(a) * .47, 1.92 + math.sin(a) * .36, MESA + .24, giro("Z", math.degrees(a) + 90)), TIJOLO[i % 4])

    def fogo(p):
        sorte = random.Random(31)
        for _ in range(60):
            a, d = sorte.uniform(0, math.tau), math.sqrt(sorte.random())
            r = sorte.uniform(.05, .08)
            p.por(g.pedra((math.cos(a) * d * .36, 1.92 + math.sin(a) * d * .27, MESA + .27 + .05 * (1 - d)), (r, r, r * .8), sorte.randrange(999), 2, 9, (.7, .92)), sorte.choice(("ff9a2e", "e2521a", "ffc246", "7a2413")), contraste=.2, vinco=30)
        p.por(e.tubo([(0, 1.92, MESA + .7), (0, 1.92, MESA + .745)], [.225, .225], 26), "ffa63a")
        # Metal já vazado no molde.
        for i in range(4):
            bm = e.lamina([(-.02, -.12), (-.065, -.03), (0, .13), (.065, -.03), (.02, -.12)], .03, .012)
            bm.transform(lugar(-.33 + i * .22, 1.17, MESA + .105, giro("Y", 90)) @ giro("X", 90))
            p.por(bm, "ff8a2a" if i < 2 else "ffb040")
    o.por("brasa", fogo)
    o.pedra((1.02, .4, .1), lugar(0, 1.17, MESA + .05), "7d776d")

    def cadinho(p):
        n = 28
        perfil = [(.13, .36), (.22, .43), (.275, .55), (.27, .7), (.3, .78), (.25, .78), (.235, .72)]
        aneis = [[Vector((math.cos(a) * r, 1.92 + math.sin(a) * r, MESA + h)) for a in (i * math.tau / n for i in range(n))] for r, h in perfil]
        p.por(e.costurar(aneis, False), COBRE, contraste=.4)
        for a in (90, 210, 330):
            d = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)) * .8, 0))
            p.por(e.barra([Vector((0, 1.92, MESA + .38)) + d * .53, Vector((0, 1.92, MESA + .6)) + d * .4, Vector((0, 1.92, MESA + .6)) + d * .28], [(.03, .02)] * 3, (-d.y, d.x, 0)), FERRO_ESCURO)
        p.por(e.barra([(math.cos(a) * .295, 1.92 + math.sin(a) * .295, MESA + .6) for a in (i * math.tau / 28 for i in range(28))], [(.028, .02)] * 28, (0, 0, 1), True), FERRO_ESCURO)
        # Concha de ferro apoiada na pedra.
        p.por(e.tubo([(.62, 1.42, MESA + .15), (.7, 1.75, MESA + .2), (.8, 2.12, MESA + .34)], [.022, .02, .026], 10), FERRO, contraste=.3)
        p.por(e.tubo([(.6, 1.36, MESA + .13), (.6, 1.36, MESA + .2)], [.06, .095], 16), FERRO, contraste=.3)
    o.por("liso", cadinho)

    # ---- Posto das armas ----
    o.tabua((.62, .16, .5), lugar(-4.05, 2.02, MESA + .25), k.ESCURA, k.MADEIRA)

    def morsa(p):
        x = -4.05
        p.por(e.bloco((x, 1.62, MESA + .24), (.5, .13, .44), .03), FERRO, contraste=.35)
        p.por(e.bloco((x, 1.9, MESA + .24), (.5, .09, .44), .03), FERRO_ESCURO, contraste=.35)
        p.por(e.tubo([(x, 1.18, MESA + .2), (x, 1.9, MESA + .2)], [.05, .05], 14), FERRO_GASTO, contraste=.25)
        for i in range(5):
            p.por(e.tubo([(x + math.cos(q) * .055, 1.28 + i * .05, MESA + .2 + math.sin(q) * .055) for q in (j * math.tau / 14 for j in range(14))], [.014] * 14, 6, True), FERRO_ESCURO)
        p.por(e.tubo([(x - .23, 1.18, MESA + .1), (x + .23, 1.18, MESA + .3)], [.028, .028], 12), FERRO, contraste=.25)
        for s in (-1, 1):
            p.por(g.bola((x + s * .23, 1.18, MESA + .2 + s * .1), .05, 2), COBRE)
        # Coronha crua presa.
        p.por(e.barra([(-4.75, 1.76, MESA + .5), (-4.4, 1.76, MESA + .5), (-4.05, 1.76, MESA + .5), (-3.3, 1.76, MESA + .5)], [(.075, .14), (.07, .11), (.075, .12), (.08, .125)], (0, 1, 0)), "d9a868", contraste=.25)
        # Arcos de ferro da besta no painel, um já com as pontas de cobre.
        for j, h in enumerate((2.13, 1.8)):
            linha = [(-3.05 + 1.6 * (t - .5), fundo - .32, h - .27 * math.sin(math.pi * t) + .05 * (abs(t - .5) > .45)) for t in (i / 10 for i in range(11))]
            p.por(e.barra(linha, [(.045, .02 + .035 * math.sin(math.pi * i / 10)) for i in range(11)], (0, 1, 0)), FERRO if j else FERRO_GASTO, contraste=.35)
            for q in (linha[0], linha[-1]):
                if j == 0:
                    p.por(g.bola(q, (.06, .06, .05), 2), COBRE, contraste=.3)
            for d in (-.5, .5):
                p.por(e.tubo([(-3.05 + d, fundo - .23, h - .22), (-3.05 + d, fundo - .4, h - .2)], [.022, .026], 10), COBRE)
        # Catraca de armar o arco: roda dentada de cobre com manivela, na ponta da mesa.
        cx, cy, ch = -1.62, 2.02, MESA + .36
        for d in (-.15, .15):
            p.por(e.barra([(cx + d, cy, MESA), (cx + d, cy, MESA + .42)], [(.03, .09), (.03, .05)]), FERRO_ESCURO, contraste=.35)
        p.por(e.tubo([(cx - .06, cy, ch), (cx + .06, cy, ch)], [.21, .21], 26), COBRE, contraste=.35)
        for i in range(12):
            a = i * math.tau / 12
            bm = e.bloco((0, 0, .23), (.1, .06, .07), .012)
            bm.transform(lugar(cx, cy, ch, giro("X", math.degrees(a))))
            p.por(bm, COBRE, contraste=.35)
        p.por(e.tubo([(cx - .22, cy, ch), (cx + .26, cy, ch)], [.04, .04], 14), FERRO_GASTO)
        p.por(e.barra([(cx + .25, cy, ch), (cx + .25, cy - .14, ch + .22)], [(.018, .032)] * 2), FERRO, contraste=.3)
        p.por(e.tubo([(cx + .25, cy - .14, ch + .22), (cx + .42, cy - .14, ch + .22)], [.035, .04], 12), k.CLARA)
    o.por("liso", morsa)
    o.equipamento(e.martelo, lugar(-2.75, 2.12, MESA + .14, giro("Z", 172), giro("X", 90), giro("Y", 90)) @ Matrix.Scale(.8, 4))
    o.equipamento(c.touca_do_besteiro, lugar(-3.68, fundo - .46, 2.62, giro("Z", 186)) @ Matrix.Scale(.6, 4) @ Matrix.Translation((0, 0, -1.12 * S)))
    o.equipamento(e.besta, lugar(-2.2, fundo - .5, 2.62, giro("Z", 90)) @ Matrix.Scale(.72, 4))

    # ---- Posto das flechas ----
    def rebolo(p):
        cx, cy, ch = 4.2, 1.72, MESA + .46
        p.por(e.tubo([(cx - .1, cy, ch), (cx + .1, cy, ch)], [.4, .4], 36), "a9a294", contraste=.3)
        p.por(e.tubo([(cx - .115, cy, ch), (cx + .115, cy, ch)], [.13, .13], 24), COBRE, contraste=.35)
        p.por(e.tubo([(cx - .3, cy, ch), (cx + .34, cy, ch)], [.04, .04], 14), FERRO_GASTO)
        for s in (-1, 1):
            p.por(e.barra([(cx + s * .22, cy - .3, MESA), (cx + s * .22, cy, ch + .02)], [(.035, .06), (.035, .05)]), "6b4a32", contraste=.3)
            p.por(e.barra([(cx + s * .22, cy + .3, MESA), (cx + s * .22, cy, ch + .02)], [(.035, .06), (.035, .05)]), "6b4a32", contraste=.3)
            p.por(e.tubo([(cx + s * .2, cy, ch), (cx + s * .265, cy, ch)], [.075, .075], 18), FERRO_ESCURO)
        p.por(e.barra([(cx + .33, cy, ch), (cx + .33, cy - .2, ch - .16)], [(.018, .032)] * 2), FERRO)
        p.por(e.tubo([(cx + .33, cy - .2, ch - .16), (cx + .52, cy - .2, ch - .16)], [.036, .042], 12), k.CLARA)
    o.por("liso", rebolo)

    # Um copo por tipo de ponta, na prateleira, e as flechas prontas no painel, na mesma ordem.
    tipos = list(e.FLECHAS)

    def copos(p):
        for i, tipo in enumerate(tipos):
            x, y, h = 1.68 + i * .6, fundo - .46, 2.5
            n = 22
            aneis = [[Vector((x + math.cos(a) * r, y + math.sin(a) * r, h + d)) for a in (q * math.tau / n for q in range(n))] for r, d in ((.13, 0), (.15, .02), (.17, .22), (.19, .24), (.165, .24), (.15, .15))]
            p.por(e.costurar(aneis, False), (FERRO, COBRE)[i % 2], contraste=.4)
            for q in range(6):
                a = q * math.tau / 6
                # Só a ponta: a haste fica escondida dentro do copo.
                m = lugar(x + math.cos(a) * .085, y + math.sin(a) * .085, h + .2 + .03 * (q % 2), giro("Z", 60 * q), giro("Y", 14)) @ Matrix.Scale(1.9, 4) @ Matrix.Translation((0, 0, -.56))
                inteira = Ponteira(p, m)
                e.uma_flecha(inteira, Matrix.Identity(4), tipo)
        # Feixe de hastes sem ponta, amarrado.
        sorte = random.Random(12)
        for i in range(16):
            y, h = 2.05 + sorte.uniform(-.1, .1), MESA + .05 + sorte.uniform(0, .13)
            p.por(e.tubo([(3.05, y, h), (3.78, y + sorte.uniform(-.03, .03), h)], [.022, .022], 8), sorte.choice(("d9a868", "c08a50", "b27b45")))
        for x in (3.2, 3.62):
            p.por(e.tubo([(x, 2.05 + math.cos(a) * .15, MESA + .115 + math.sin(a) * .115) for a in (q * math.tau / 18 for q in range(18))], [.022] * 18, 8, True), k.CORDA)
    o.por("liso", copos)
    for i, tipo in enumerate(tipos):
        for d in (-.11, .11):
            o.equipamento(UMA[tipo], lugar(1.68 + i * .6 + d, fundo - .33, 1.8, giro("Z", 15)) @ Matrix.Scale(.56, 4))

    # Aljava no chão, cheia, e barras de metal embaixo da mesa.
    def estoque(p):
        for s, tons in ((-1, (FERRO, "7c858d", "878f97")), (1, (COBRE, "c9764a", "ae5f3a"))):
            for andar, quantas in enumerate((5, 4, 3)):
                for i in range(quantas):
                    bm = e.bloco((0, 0, 0), (.29, .8, .14), .02)
                    for v in bm.verts:
                        v.co.x *= .86 - v.co.z * 1.6
                        v.co.y *= .96 - v.co.z * .5
                    bm.transform(lugar(s * 2.9 + (i - (quantas - 1) / 2) * .34, 1.95, .57 + andar * .15, giro("Z", (i * 7 + andar * 5) % 5 - 2)))
                    p.por(bm, tons[(i + andar) % 3], contraste=.4)
    o.por("liso", estoque)

    def balde(p):
        cx, cy = 4.95, .75
        for i in range(12):
            a = i * math.tau / 12
            d = Vector((math.cos(a), math.sin(a), 0))
            p.por(e.barra([Vector((cx, cy, .04)) + d * .28, Vector((cx, cy, .74)) + d * .34], [(.085, .026)] * 2, (-math.sin(a), math.cos(a), 0)), k.CLARA if i % 2 else k.MADEIRA, contraste=.25)
        p.por(e.tubo([(cx, cy, .1), (cx, cy, .5)], [.25, .29], 18), k.ESCURA)
        for h, r, cor in ((.18, .325, FERRO_ESCURO), (.58, .36, COBRE)):
            p.por(e.barra([(cx + math.cos(a) * r, cy + math.sin(a) * r, h) for a in (q * math.tau / 28 for q in range(28))], [(.045, .016)] * 28, (0, 0, 1), True), cor, contraste=.35)
    o.por("liso", balde)
    for i, (x, y) in enumerate(((-.12, .06), (.1, .1), (.02, -.1), (-.12, -.12), (.15, -.04), (0, .02), (.05, .17), (-.03, -.18))):
        o.equipamento(UMA[tipos[i % 4]], lugar(4.95 + x, .75 + y, .97 + .05 * (i % 3), giro("Y", x * 60), giro("X", 180 - y * 60), giro("Z", 30 * i)) @ Matrix.Scale(.85, 4))

    def verde(p):
        for x, largo, semente in ((-2.4, .4, 41), (4.1, .3, 42)):
            tufo(p, (x, fundo, viga + .13), largo, .12, semente, 44, lambda d, x=x: .04 * math.sin((x + d) * .9))
    o.por("liso", verde)

    for x, y, h, forca in ((0, 1.3, MESA + 1.0, 55), (-4.42, fundo - .8, 2.8, 14), (4.42, fundo - .8, 2.8, 14)):
        luz = bpy.data.objects.new("Fogo", bpy.data.lights.new("Fogo", "POINT"))
        luz.data.energy, luz.data.color, luz.data.shadow_soft_size, luz.data.use_shadow = forca, g.linear("ff9a45"), .4, False
        luz.location = (x, y, h)
        bpy.context.collection.objects.link(luz)
        o.a.feitos.append(luz)


class Ponteira:
    """Recebe as partes de uma flecha e guarda só as da ponta."""

    def __init__(self, p, onde):
        self.p, self.onde = p, onde

    def por(self, bm, cor, **q):
        if min(v.co.z for v in bm.verts) < .45:
            bm.free()
            return
        bm.transform(self.onde)
        self.p.por(bm, cor, **q)


def uma_so(tipo):
    def montar(p):
        e.uma_flecha(p, Matrix.Translation((0, 0, -.3)), tipo)
    montar.__name__ = "uma_" + tipo
    return montar


UMA = {t: uma_so(t) for t in e.FLECHAS}


def deitadas():
    return lugar(POSTOS[1], 1.4, MESA + .07, giro("Z", 0), giro("Y", 90), giro("Z", 90))


ESQ = POSTOS[0]
FEITOS_NA_AVANCADA = {
    "besta": (e.besta, lambda: lugar(ESQ, 1.42, MESA + .3, giro("Z", -90)), 1),
    "arco": (e.arco, lambda: lugar(ESQ, 1.36, MESA + .08, giro("Y", 90)), 2),
    "touca": (c.touca_do_besteiro, lambda: lugar(ESQ, 1.45, MESA + .02, giro("Z", 180)) @ Matrix.Translation((0, 0, -.99 * S)), 2),
    "gibao": (c.gibao_de_couro, lambda: lugar(ESQ, 1.5, MESA + .02, giro("Z", 180)) @ Matrix.Translation((0, 0, -.35 * S)), 2),
    **{"flecha_" + t: (LOTES[t], deitadas, 2) for t in LOTES},
}


# ---- Forja ----

BIGORNA = Vector((.32, 1.38, 1.5))  # Meio do tampo.
GOLPE = (2.6, -.3, 22.8, 110.5, -61.6)  # Achado pela foto "golpe".


def parede(o, x0, x1, y, alto, z0, fileiras, fundo, semente):
    """Fileiras de pedra desencontradas, com a face em y."""
    sorte = random.Random(semente)
    for f in range(fileiras):
        h = alto / fileiras
        x = x0
        primeira = True
        while x < x1 - .02:
            largo = sorte.uniform(.5, .82) * (.6 if primeira and f % 2 else 1)
            if x1 - (x + largo) < .34:
                largo = x1 - x
            primeira = False
            meio = (x + largo / 2, z0 + (f + .5) * h)
            o.pedra((largo - .025, fundo * sorte.uniform(.96, 1.06), h - .025), lugar(meio[0], y + fundo / 2 + sorte.uniform(-.015, .015), meio[1]), sorte.choice(TIJOLO))
            x += largo


def forja(o):
    """3x2 lugares, com o Gelmo no canto direito da frente: fole, fogo com coifa de cobre, bigorna, tina e ferramentas."""
    x0, x1, y0, y1, alto = -3.75, -.95, 1.0, 2.95, 1.3
    meio = (x0 + x1) / 2

    for f in range(3):
        # As duas fileiras de baixo param nos lados da boca.
        for a, b in ((x0, meio - .52), (meio + .52, x1)) if f < 2 else ((x0, x1),):
            parede(o, a, b, y0, alto / 3, f * alto / 3, 1, .4, 1 + f * 2 + int(a * 10))
    o.pedra((x1 - x0 - .3, y1 - y0 - .45, alto - .1), lugar(meio, (y0 + y1) / 2 + .15, alto / 2 - .03), JUNTA)
    for x, s in ((x0, 1), (x1, -1)):
        for f in range(3):
            for q in range(2):
                o.pedra((.42, .76, alto / 3 - .025), lugar(x + s * .2, 1.8 + q * .78 - .1 * (f % 2), (f + .5) * alto / 3), TIJOLO[(f + q * 2) % 4])
    # Verga e ombreiras da boca.
    for i in range(5):
        a = math.radians(-72 + i * 36)
        o.pedra((.37, .46, .27), lugar(meio + math.sin(a) * .56, y0 + .14, .4 + math.cos(a) * .47, giro("Y", math.degrees(a))), "a79a86" if i % 2 else "b3a68f")
    for s in (-1, 1):
        o.pedra((.27, .46, .42), lugar(meio + s * .57, y0 + .14, .2), "a79a86")

    # Beirada do fogo: lajes por cima, em volta das brasas.
    fogo = Vector((meio, 1.86, alto))
    for i, (x, y, largo, fundo) in enumerate(((meio - .72, 1.08, 1.46, .5), (meio + .72, 1.08, 1.46, .5), (x0 + .22, 1.9, .54, 1.2), (x1 - .22, 1.9, .54, 1.2))):
        o.pedra((largo - .02, fundo, .2), lugar(x, y, alto + .08), "a09888" if i % 2 else "948c7e")

    def grelha(p):
        for i in range(5):
            x = meio - .36 + i * .18
            p.por(e.tubo([(x, y0 + .1, .06), (x, y0 + .1, .82)], [.036, .036], 12), FERRO_ESCURO, contraste=.3)
        p.por(e.barra([(meio - .5, y0 + .05, .4), (meio + .5, y0 + .05, .4)], [(.03, .03)] * 2, (0, 1, 0)), FERRO, contraste=.3)
    o.por("liso", grelha)

    def brasas(p):
        sorte = random.Random(9)
        # O leito é mais claro no meio.
        for camada, (quantas, largo) in enumerate(((95, 1), (60, .72), (24, .42))):
            for _ in range(quantas):
                a, d = sorte.uniform(0, math.tau), math.sqrt(sorte.random()) * largo
                x, y = math.cos(a) * d * .86, math.sin(a) * d * .58
                quente = 1 - d * .75 + sorte.uniform(-.2, .2)
                cor = "ffd257" if quente > .8 else "ff8f24" if quente > .5 else "e2521a" if quente > .28 else "7a2413"
                r = sorte.uniform(.075, .125)
                p.por(g.pedra((fogo.x + x, fogo.y + y, alto + .04 + camada * .085 + .05 * (1 - d)), (r, r * .9, r * .75), sorte.randrange(999), 2, 9, (.7, .92)), cor, contraste=.2, vinco=30)
        for _ in range(26):
            x = sorte.uniform(-.42, .42)
            r = sorte.uniform(.06, .1)
            p.por(g.pedra((meio + x, y0 + .34 + sorte.uniform(0, .2), .1 + sorte.uniform(0, .12)), (r, r, r * .8), sorte.randrange(999), 2, 9, (.7, .92)), sorte.choice(("ff9a2e", "e2521a", "ffc246")), contraste=.2, vinco=30)
    o.por("brasa", brasas)

    def carvao(p):
        sorte = random.Random(4)
        for i in range(54):
            a = i * math.tau / 54 + sorte.uniform(-.05, .05)
            r = sorte.uniform(.07, .12)
            d = sorte.uniform(.96, 1.1)
            p.por(g.pedra((fogo.x + math.cos(a) * .88 * d, fogo.y + math.sin(a) * .6 * d, alto + .09), (r, r, r * .8), i, 2, 9, (.7, .92)), sorte.choice(("35302d", "443c37", "2c2826")), contraste=.3, vinco=30)
    o.por("liso", carvao)

    # Colunas de trás, que seguram a coifa.
    for x in (x0 + .27, x1 - .27):
        for f in range(3):
            o.pedra((.5, .56, .39), lugar(x, 2.66, alto + .2 + f * .4, giro("Z", (-3, 2, -1)[f])), TIJOLO[(f + (x > meio)) % 4])

    # Coifa de cobre: quatro águas arredondadas, com cinta, rebites e pátina perto da chaminé.
    def coifa(p):
        perfil = [(1.42, .93, 2.42), (1.44, .95, 2.52), (1.36, .9, 2.62), (1.0, .7, 2.98), (.62, .5, 3.4), (.46, .42, 3.72), (.45, .41, 3.86)]
        n, cy = 48, 2.05

        def ponto(rx, ry, h, a):
            q, w = math.cos(a), math.sin(a)
            y = cy + ry * math.copysign(abs(w) ** .55, w) + (h - 2.42) * .28
            return Vector((meio + rx * math.copysign(abs(q) ** .55, q), y, h))
        fino, _ = e.curva([Vector(q) for q in perfil], [e.np.zeros(1)] * len(perfil))
        aneis = [[ponto(*q, (i + .5) * math.tau / n) for i in range(n)] for q in fino]
        fora = bmesh.new()
        vs = [[fora.verts.new(q) for q in anel] for anel in aneis]
        for r, t in zip(vs, vs[1:]):
            for i in range(n):
                fora.faces.new((r[i], r[(i + 1) % n], t[(i + 1) % n], t[i]))
        bmesh.ops.recalc_face_normals(fora, faces=fora.faces)
        pontos = [v.co.copy() for f in fora.faces for v in f.verts]
        comeco = len(p.cores)
        p.por(fora, COBRE, contraste=.3, vinco=70)
        for i, q in enumerate(pontos):
            # Cobre com manchas do calor embaixo e pátina que escorre da chaminé.
            calor = max(0, min(1, .5 + 1.3 * k.noise.noise(q * 1.7)))
            escorre = k.noise.noise(Vector((q.x * 3.4, q.y * 3.4, q.z * .7)))
            verde = g.suave(q.z + escorre * .55, 3.0, 3.6)
            brilho = p.cores[comeco + i] / g.linear(COBRE)
            tinta = g.linear(COBRE) * calor + g.linear("94482c") * (1 - calor)
            p.cores[comeco + i] = (tinta * (1 - verde) + g.linear(PATINA) * verde) * brilho
        for q, cor, secao in (((1.45, .96, 2.47), "8f4d2e", (.075, .035)), ((.47, .43, 3.74), "4f7a68", (.06, .03))):
            anel = [ponto(*q, i * math.tau / 40) for i in range(40)]
            p.por(e.barra(anel, [secao] * 40, (0, 0, 1), True), cor, contraste=.3)
            for i in range(0, 40, 2 if q[0] > 1 else 4):
                centro = Vector((meio, cy, q[2]))
                p.por(g.bola(anel[i] + (anel[i] - centro).normalized() * .035, .03, 2), "e0a07a" if q[0] > 1 else "8fb3a2")
        # Nervuras das quatro quinas.
        for a in (45, 135, 225, 315):
            p.por(e.barra([ponto(*q, math.radians(a)) for q in perfil[2:6]], [(.045, .02)] * 4, (-math.sin(math.radians(a)), math.cos(math.radians(a)), 0)), "8f4d2e", contraste=.3)
    o.por("liso", coifa)
    # Chaminé de pedra.
    for f in range(2):
        for i in range(4):
            a = i * 90 + 45 * 0
            d = giro("Z", a) @ Vector((.2, .24, 0))
            o.pedra((.58, .36, .3), lugar(meio + d.x, 2.45 + d.y, 3.98 + f * .31, giro("Z", a + f * 6)), TIJOLO[(i + f) % 4])

    # Fole, no canto esquerdo, com o bico entrando no fogo.
    cama = Vector((-4.35, 1.95, 1.18))
    for y in (1.5, 2.4):
        o.pau((-4.45, y, 0), (-4.45, y, 1.05), .13, .12)
    o.tabua((1.25, .22, .12), lugar(-4.42, 1.95, 1.05, giro("Z", 90)), k.ESCURA, k.MADEIRA)

    def pera(q, raio=1.0):
        """Contorno do fole visto de cima, com o bico em +X."""
        a = q * math.tau
        d = .5 + .5 * math.cos(a)
        return Vector((-.02 + math.cos(a) * .62 * raio, math.sin(a) * (.58 - .4 * d ** 1.6) * raio, 0))
    aberto = 24

    def fole(p):
        n, dobras = 40, 4
        aneis = []
        for j in range(dobras * 2 + 1):
            t = j / (dobras * 2)
            cheio = 1.03 if j % 2 else .88
            linha = []
            for i in range(n):
                q = pera(i / n, cheio)
                # As duas tábuas se abrem longe do bico, como uma boca.
                m = Matrix.Translation((.62, 0, 0)) @ giro("Y", aberto * t) @ Matrix.Translation((-.62, 0, .1 * t))
                linha.append(cama + m @ q)
            aneis.append(linha)
        p.por(e.costurar(aneis, False), COURO, contraste=.35, vinco=60)
        for t in (0, 1):
            m = Matrix.Translation(cama) @ Matrix.Translation((.62, 0, 0)) @ giro("Y", aberto * t) @ Matrix.Translation((-.62, 0, .1 * t + (.045 if t else -.045)))
            bm = bmesh.new()
            contorno = [pera(i / n, 1.08) for i in range(n)]
            cima, baixo = ([bm.verts.new(m @ (q + Vector((0, 0, d)))) for q in contorno] for d in (.05, -.05))
            bm.faces.new(cima)
            bm.faces.new(baixo[::-1])
            for i in range(n):
                bm.faces.new((cima[i], baixo[i], baixo[(i + 1) % n], cima[(i + 1) % n]))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            p.por(bm, k.CLARA if t else k.MADEIRA, contraste=.25, vinco=40)
            for i in range(0, n, 3):
                p.por(g.bola(m @ (contorno[i] * .94 + Vector((0, 0, .055 if t else -.055))), .028, 2), "e0a07a")
            if t:
                # Puxador e travessas.
                p.por(e.barra([m @ Vector((-.05, d, .07)) for d in (-.45, .45)], [(.06, .03)] * 2, m.to_3x3() @ Vector((1, 0, 0))), k.ESCURA)
                p.por(e.barra([m @ Vector((-.4, 0, .06)), m @ Vector((-.66, 0, .08)), m @ Vector((-.92, 0, .1))], [(.07, .035), (.05, .035), (.06, .04)], (0, 1, 0)), k.ESCURA)
        p.por(e.tubo([cama + Vector((.5, 0, .02)), cama + Vector((.72, 0, .05)), cama + Vector((1.0, 0, .1))], [.14, .1, .075], 18), COBRE, contraste=.3)
    o.por("liso", fole)

    # Toco e bigorna.
    o.pau((BIGORNA.x, BIGORNA.y, 0), (BIGORNA.x, BIGORNA.y, .82), .52, .47)

    def ferragens(p):
        for h in (.2, .64):
            r = .53 - .06 * h
            p.por(e.barra([(BIGORNA.x + math.cos(a) * r, BIGORNA.y + math.sin(a) * r, h) for a in (i * math.tau / 32 for i in range(32))], [(.05, .022)] * 32, (0, 0, 1), True), FERRO_ESCURO, contraste=.3)
            for i in range(8):
                a = i * math.tau / 8
                p.por(g.bola((BIGORNA.x + math.cos(a) * (r + .025), BIGORNA.y + math.sin(a) * (r + .025), h), .03, 2), FERRO_GASTO)
    o.por("liso", ferragens)

    def bigorna(p):
        def em(x, y, h):
            return Vector((BIGORNA.x + x, BIGORNA.y + y, h))
        topo = BIGORNA.z
        # Pé aberto em arco, cintura fina e corpo largo.
        p.por(e.barra([em(-.42, 0, .87), em(0, 0, .9), em(.42, 0, .87)], [(.3, .055), (.24, .075), (.3, .055)], (0, 1, 0)), FERRO_ESCURO, contraste=.35)
        p.por(e.barra([em(0, 0, .88), em(0, 0, 1.0), em(0, 0, 1.12), em(0, 0, 1.27)], [(.34, .22), (.22, .16), (.21, .16), (.38, .22)]), FERRO_ESCURO, contraste=.35)
        p.por(e.bloco(em(.04, 0, topo - .15), (.98, .5, .26), .05), FERRO, contraste=.35)
        p.por(e.bloco(em(.06, 0, topo - .015), (.92, .46, .045), .018), FERRO_GASTO, contraste=.25)
        # Chifre de um lado e calcanhar do outro.
        p.por(e.tubo([em(-.4, 0, topo - .16), em(-.58, 0, topo - .13), em(-.78, 0, topo - .08), em(-.98, 0, topo - .02)], [.17, .145, .095, .022], 24), FERRO_GASTO, contraste=.35)
        p.por(e.bloco(em(.6, 0, topo - .1), (.24, .4, .14), .035), FERRO, contraste=.35)
        p.por(e.bloco(em(.58, .06, topo - .005), (.075, .075, .06), .008), "2c2f33")
    o.por("liso", bigorna)

    # Tina de têmpera, atrás da bigorna.
    tina = Vector((.62, 2.5, 0))

    def tina_(p):
        n = 14
        for i in range(n):
            a = i * math.tau / n
            d = Vector((math.cos(a), math.sin(a), 0))
            p.por(e.barra([tina + d * .4 + Vector((0, 0, .03)), tina + d * .47 + Vector((0, 0, .5)), tina + d * .43 + Vector((0, 0, 1.0))], [(.1, .032)] * 3, (-math.sin(a), math.cos(a), 0)), k.CLARA if i % 3 == 0 else k.MADEIRA, contraste=.25)
    o.por("madeira", tina_)

    def aros(p):
        for h, r in ((.2, .465), (.78, .485)):
            p.por(e.barra([tina + Vector((math.cos(a) * r, math.sin(a) * r, h)) for a in (i * math.tau / 32 for i in range(32))], [(.045, .018)] * 32, (0, 0, 1), True), COBRE, contraste=.3)
        p.por(e.tubo([tina + Vector((0, 0, .6)), tina + Vector((0, 0, .88))], [.4, .4], 28), "4f7f8c", contraste=.15)
    o.por("liso", aros)

    # Varal das ferramentas, atrás.
    o.pau((.82, 2.86, 0), (.84, 2.86, 3.2), .13, .11, ((.5, 2.2),))
    o.pau((-.95, 2.86, 2.86), (1.12, 2.86, 2.98), .1, .09)

    def varal(p):
        volta_de_corda(p, (.84, 2.86, 2.95), .17, "Z", 4)
        volta_de_corda(p, (-.6, 2.86, 2.88), .13, "X", 4)
        # Tenaz de cabo longo.
        x, y = -.32, 2.7
        for s in (-1, 1):
            p.por(e.barra([(x + s * .13, y, 1.72), (x + s * .05, y, 2.1), (x, y, 2.4), (x - s * .1, y, 2.55), (x - s * .02, y, 2.72)], [(.026, .02)] * 5, (1, 0, 0)), FERRO if s > 0 else FERRO_ESCURO, contraste=.3)
        p.por(g.bola((x, y - .03, 2.4), .045, 2), FERRO_GASTO)
        for x in (-.32, .06, .46):
            p.por(e.tubo([(x, 2.82, 2.9), (x, 2.68, 2.88), (x, 2.64, 2.8)], [.02] * 3, 8), FERRO_ESCURO)
        # Ferradura do lado de fora da coifa.
    o.por("liso", varal)
    o.equipamento(e.martelo, lugar(.06, 2.68, 2.42, giro("Y", 180), giro("Z", 90)) @ Matrix.Scale(.85, 4))
    o.equipamento(e.machado, lugar(.46, 2.68, 2.36, giro("Y", 180), giro("Z", 90)) @ Matrix.Scale(.72, 4))

    # No jogo, o material é o que os Gelmos trazem.
    if not o.no_jogo:
        # Material, na frente do fogo: barras de ferro e carvão de lenha.
        for i in range(3):
            o.tabua((1.35, .16, .12), lugar(-3.95 + i * .5, -.05, .06, giro("Z", 90)), k.ESCURA, k.MADEIRA)
        o.tabua((1.5, .4, .07), lugar(-3.45, -.35, .15), k.MADEIRA)
        o.tabua((1.5, .4, .07), lugar(-3.45, .2, .15), k.CLARA)
    
        def barras(p):
            for andar, (quantas, desloca) in enumerate(((4, 0), (3, .17), (2, .34))):
                for i in range(quantas):
                    x, y, h = -3.95 + desloca + i * .34, -.07, .26 + andar * .155
                    bm = e.bloco((0, 0, 0), (.29, .86, .14), .02)
                    for v in bm.verts:
                        v.co.x *= .86 - v.co.z * 1.6
                        v.co.y *= .96 - v.co.z * .5
                    bm.transform(lugar(x, y, h, giro("Z", (i * 7 + andar * 5) % 5 - 2)))
                    p.por(bm, (FERRO, "7c858d", "878f97")[(i + andar) % 3], contraste=.4)
        o.por("liso", barras)
    
    def verde(p):
        tufo(p, (x0 + .5, 1.06, alto + .19), .32, .12, 8, 50)
        tufo(p, (.6, 2.86, 3.06), .25, .1, 9, 26)
    o.por("liso", verde)

    luz = bpy.data.objects.new("Fogo", bpy.data.lights.new("Fogo", "POINT"))
    luz.data.energy, luz.data.color, luz.data.shadow_soft_size = 95, g.linear("ff8a35"), .5
    luz.location = (fogo.x, fogo.y - .35, alto + .62)
    bpy.context.collection.objects.link(luz)
    o.a.feitos.append(luz)


def no_tampo(x=0, y=0, h=0):
    return BIGORNA + Vector((x, y, h))


FEITOS_NA_FORJA = {
    "espada": (e.espada, lambda: Matrix.Translation(no_tampo(-.75, -.02, .06)) @ giro("Y", 90) @ giro("Z", 0), 2),
    "capacete": (c.elmo_do_cavaleiro, lambda: Matrix.Translation(no_tampo(.0, 0, -.42)) @ giro("Z", 105) @ Matrix.Translation((0, 0, -.985 * S)), 2),
    "escudo": (e.escudo, lambda: Matrix.Translation(no_tampo(.05, 0, .1)) @ giro("X", 90), 0),
    "armadura": (e.couraca, lambda: Matrix.Translation(no_tampo(.05, .05, .0)) @ giro("Z", 180) @ Matrix.Translation((0, 0, -.28 * S)), 2),
}


# ---- Armeiro ----

COLUNAS = [-2.4 + 1.14 * i for i in range(5)]
ALTO_DO_RACK = 2.95


def armeiro(o):
    """3x1 lugares, com a origem no meio. Cada coluna guarda um conjunto."""
    px = 2.72

    def pes(p):
        for i, (x, y) in enumerate(((-px, .5), (px, .5), (-px, -.46), (px, -.46))):
            k.pe_de_pedra(p, x, y, 80 + i, (.38, .3, .32))
    o.por("pedrinha", pes)
    for x in (-px, px):
        o.pau((x, .55, .15), (x * .985, .2, ALTO_DO_RACK + .12), .16, .13, ((.5, 2.4),) if x < 0 else ((-.3, .9),))
        o.pau((x, -.46, .15), (x * .985, .1, 1.95), .12, .1)
    # Viga de cima, um tronco pouco torto.
    o.pau((-3.1, .2, ALTO_DO_RACK), (3.1, .2, ALTO_DO_RACK), .15, .14, ((-1.4, 1.5), (1.9, 2.0)), lambda x: .05 * math.sin(x * 1.3))
    o.tabua((5.5, .3, .1), lugar(0, .08, 2.3, giro("X", 82)), k.MADEIRA)
    o.tabua((5.5, .26, .09), lugar(0, .22, 1.5, giro("X", 80)), k.ESTRUTURA)

    # Berço de baixo: duas tábuas e a frente com um dente para cada escudo.
    for y in (-.38, 0):
        o.tabua((5.62, .36, .1), lugar(0, y - .1, .4), k.MADEIRA if y else "a5723f")
    o.tabua((5.72, .24, .1), lugar(0, -.8, .5, giro("X", 78)), k.CLARA, "ddb27c")
    for x in (-px, px):
        o.tabua((1.25, .14, .13), lugar(x * .985, -.1, .32, giro("Z", 90)), k.ESCURA, k.MADEIRA)

    def pinos(p):
        for i, x in enumerate(COLUNAS):
            if i % 2:
                # Atrás: um toco em pé sobre a viga.
                p.por(e.tubo([(x, .2, ALTO_DO_RACK + .1), (x, .2, ALTO_DO_RACK + .42)], [.1, .1], 16), k.CLARA, contraste=.25)
                p.por(g.bola((x, .2, ALTO_DO_RACK + .44), (.3, .3, .16), 3), k.MADEIRA, contraste=.25)
            else:
                # Na frente: um braço que sai da tábua.
                p.por(e.tubo([(x, .1, 2.3), (x, -.3, 2.42), (x, -.45, 2.62)], [.075, .07, .085], 16), k.CLARA, contraste=.25)
                p.por(g.bola((x, -.45, 2.68), (.3, .3, .16), 3), k.MADEIRA, contraste=.25)
            # Encosto do escudo e gancho da arma.
            p.por(e.tubo([(x, .16, 1.5), (x, -.12, 1.52)], [.06, .07], 14), k.CLARA, contraste=.25)
    o.por("madeira", pinos)

    def amarras(p):
        for x in (-px * .985, px * .985):
            for sinal in (1, -1):
                rumo, largo = Vector((1, 0, sinal)).normalized(), Vector((-sinal, 0, 1)).normalized()
                for d in (-1, 0, 1):
                    meio = Vector((x, .2, ALTO_DO_RACK))
                    p.por(e.tubo([meio + largo * d * .046 + rumo * math.cos(q) * .215 + Vector((0, math.sin(q) * .175, 0)) for q in (i * math.tau / 16 for i in range(16))], [.026] * 16, 8, True), k.CORDA, contraste=.25)
            volta_de_corda(p, (x, .1, 1.86), .19, "Z", 4)
        for x in (-2.55, 2.55):
            pregos(p, [(x, -.86, .5 + d) for d in (-.05, .05)] + [(x, .02, 2.3 + d) for d in (-.07, .07)] + [(x, y, .455) for y in (-.5, -.1)])
        tufo(p, (-1.7, .2, ALTO_DO_RACK + .13), .3, .12, 21, 40)
        tufo(p, (2.45, .2, ALTO_DO_RACK + .12), .25, .11, 22, 34)
    o.por("liso", amarras)


def na_cabeca(i):
    """Onde o capacete de cada coluna descansa."""
    x = COLUNAS[i]
    return lugar(x, .2, ALTO_DO_RACK + .5, giro("Z", 180)) if i % 2 else lugar(x, -.45, 2.74, giro("Z", 180))


def guardar(o, classe, quantos):
    for i in range(quantos):
        x, fora = COLUNAS[i], .06 * (i % 2)
        if classe == "cavaleiro":
            o.equipamento(c.elmo_do_cavaleiro, na_cabeca(i) @ giro("X", 4) @ Matrix.Translation((0, 0, -1.36 * S)))
            o.equipamento(e.escudo, lugar(x, -.46 + fora, 1.06, giro("X", -10), giro("Z", 180)))
            o.equipamento(e.espada, lugar(x + .57, -.66, 1.98, giro("X", -7), giro("Y", 180)))
        elif classe == "arqueiro":
            o.equipamento(c.chapeu_do_arqueiro, na_cabeca(i) @ giro("X", 14) @ Matrix.Translation((0, 0, -1.42 * S)))
            o.equipamento(e.arco, lugar(x + .5, -.5, 1.72, giro("X", -7), giro("Z", 60)))
            o.equipamento(e.aljava, lugar(x, -.32, .98, giro("Z", 180)) @ Matrix.Translation((.12 * S, .45 * S, -.7 * S)) @ Matrix.Translation((0, 0, 0)))
        else:
            o.equipamento(c.touca_do_besteiro, na_cabeca(i) @ giro("X", 4) @ Matrix.Translation((0, 0, -1.36 * S)))
            o.equipamento(e.besta, lugar(x, -.5 + .3 * (i % 2), 1.18 + .5 * (i % 2), giro("X", -8), giro("X", 90), giro("Z", 0)))


# ---- Fotos ----

def principal():
    pasta, *pedidas = sys.argv[sys.argv.index("--") + 1:]
    prefixo = os.path.join(pasta, "oficina-" + pedidas[0])
    if not any(q in ("arco", "avancada", "forja", "armeiro") for q in pedidas):
        # Só essas mostram o Gelmo: nas outras, não vale o tempo de pintar a pele.
        g.pintar_textura = g.assar_escultura = lambda *_: None
    cena, armadura, corpo, metal, camera, texto, foto = e.estudio(prefixo)
    texto.hide_render = True
    luzes = sorted((q.data for q in cena.objects if q.type == "LIGHT"), key=lambda l: -l.energy)
    for luz in luzes[1:]:
        luz.use_shadow = False
    z.chao(cena)
    o = Oficina(metal)
    camera.data.type = "PERSP"
    armadura.scale = (S,) * 3
    martelo = e.fazer("martelo", e.martelo, metal)

    def gelmo(onde=None, t=.7, mostra=True, golpe=None, maos=False):
        for q in [*corpo, martelo]:
            q.hide_render = not mostra
        if mostra:
            armadura.matrix_world = (onde or Matrix.Identity(4)) @ Matrix.Scale(S, 4)
            p = g.Pose(armadura)
            if golpe is not None:
                golpear(p, GOLPE, golpe)
            elif onde and not maos:
                g.parado(p, .1)
            else:
                # As duas mãos na peça, em cima da mesa.
                g.em_pe(p, .16, .04)
                p.girar("peito", x=-6)
                p.girar("cabeca", x=-10, z=-5)
                for lado, s_ in ((1, "_d"), (-1, "_e")):
                    p.girar("braco" + s_, x=38, y=-lado * 4, z=lado * 10)
                    p.girar("antebraco" + s_, x=44)
                    p.girar("mao" + s_, x=-14)
                    g.fechar_mao(p, lado, .7)
                    p.girar("sobrancelha" + s_, y=lado * 10)
            p.gravar(1)
            cena.frame_set(1)
            martelo.hide_render = golpe is None
            bpy.context.view_layer.update()
            martelo.matrix_world = armadura.matrix_world @ armadura.pose.bones["mao_d"].matrix @ armadura.data.bones["mao_d"].matrix_local.inverted() @ e.na_mao(1)
            bpy.context.view_layer.update()

    def golpear(p, giros, ergue=0):
        """Martelada na altura da bigorna. giros: braço (x, y, z), antebraço e punho, no instante da batida; ergue vai de 0 a 1."""
        g.em_pe(p, .165, .05)
        p.girar("quadril", x=-6 + 4 * ergue, z=-5 * ergue)
        p.girar("peito", x=-10 + 12 * ergue, z=8 - 14 * ergue)
        p.girar("cabeca", x=-8 + 2 * ergue, z=-4 + 8 * ergue)
        p.girar("braco_d", x=giros[0] + 62 * ergue, y=giros[1], z=giros[2])
        p.girar("antebraco_d", x=giros[3] + 26 * ergue)
        p.girar("mao_d", x=giros[4] + 24 * ergue)
        g.fechar_mao(p, 1, 1)
        p.girar("braco_e", x=34, y=2, z=-12)
        p.girar("antebraco_e", x=46)
        p.girar("mao_e", x=-10)
        g.fechar_mao(p, -1, 1)
        for lado, s in ((1, "_d"), (-1, "_e")):
            p.girar("sobrancelha" + s, y=lado * 12)

    def na_bigorna(giros, ergue=0):
        armadura.matrix_world = Matrix.Scale(S, 4)
        p = g.Pose(armadura)
        golpear(p, giros, ergue)
        p.gravar(1)
        cena.frame_set(1)
        bpy.context.view_layer.update()
        return armadura.matrix_world @ armadura.pose.bones["mao_d"].matrix @ armadura.data.bones["mao_d"].matrix_local.inverted() @ e.na_mao(1)

    def procurar():
        """Acha os giros que põem a cabeça do martelo no tampo, de face para baixo."""
        for q in corpo:
            q.hide_viewport = True
        alvo, sorte = no_tampo(-.02, -.05, .12), random.Random(1)

        def erro(v):
            m = na_bigorna(v)
            face = max((m @ Vector((0, s * .15, .375)) for s in (-1, 1)), key=lambda q: -q.z)
            queda = (m @ Vector((0, 0, .375)) - face).normalized()
            return (face - alvo).length + .5 * (1 - queda.z) + .002 * abs(v[2]) + .002 * abs(v[1])
        melhor = [60, -10, 0, 40, -30]
        nota, passo = erro(melhor), 30
        for i in range(900):
            v = [a + sorte.gauss(0, passo) for a in melhor]
            if not (0 < v[0] < 130 and -40 < v[1] < 25 and -45 < v[2] < 45 and 0 < v[3] < 115 and -80 < v[4] < 50):
                continue
            n = erro(v)
            if n < nota:
                melhor, nota = v, n
            passo = max(2, passo * .996)
        print("MEDIDA golpe", [round(q, 1) for q in melhor], "erro", round(nota, 3))

    def limpo():
        o.a.limpar()
        o.a.em()

    def mirar(de, para, lente, largo, alto):
        cena.render.resolution_x, cena.render.resolution_y = largo, alto
        camera.data.lens = lente
        e.olhar(camera, de, para)

    def fazer(quais, nome, feito, quente=False):
        montar, onde, eixo = quais[nome]
        o.fazendo(montar, onde(), feito, eixo, quente)

    def contar(nome):
        total = 0
        for q in o.a.feitos:
            if q.type == "MESH":
                total += sum(len(f.vertices) - 2 for f in q.data.polygons)
        v = [q.matrix_world @ w.co for q in o.a.feitos if q.type == "MESH" for w in q.data.vertices]
        print("MEDIDA", nome, total, "triângulos;", [(round(min(w[i] for w in v) / 2, 2), round(max(w[i] for w in v) / 2, 2)) for i in range(3)], "blocos")

    for pedida in pedidas:
        limpo()
        caminho = os.path.join(pasta, f"oficina-{pedida}.png")
        if pedida == "golpe":
            procurar()
            continue
        if pedida == "medidas":
            gelmo(golpe=0)
            m = martelo.matrix_world
            print("MEDIDA martelo na batida: cabeça", [round(q, 2) for q in m @ Vector((0, 0, .375))], "ponta", [round(q, 2) for q in m @ Vector((0, .15, .375))], [round(q, 2) for q in m @ Vector((0, -.15, .375))])
            for nome, montar in (("arco", bancada_de_arco), ("avancada", bancada_avancada), ("forja", forja), ("armeiro", armeiro)):
                limpo()
                montar(o)
                contar(nome)
            continue
        if pedida.startswith("arco"):
            bancada_de_arco(o)
            if pedida == "arco":
                fazer(FEITOS_NO_ARCO, "arco", .55)
                gelmo(t=.35)
                mirar((-7.6, -3.7, 5.4), (-.2, 1.1, 1.6), 42, 1300, 940)
                folha = foto()
            elif pedida == "arco-perto":
                gelmo(mostra=False)
                fazer(FEITOS_NO_ARCO, "flechas", .55)
                mirar((2.4, -6.6, 4.6), (0, 1.7, 1.75), 42, 1300, 900)
                folha = foto()
            else:
                gelmo(mostra=False)
                parados = len(o.a.feitos)
                mirar((-1.0, -4.6, 4.6), (0, 1.6, 1.62), 44, 480, 440)
                fotos = []
                for nome in FEITOS_NO_ARCO:
                    fazer(FEITOS_NO_ARCO, nome, .45)
                    fotos.append(foto())
                    for q in o.a.feitos[parados:]:
                        bpy.data.objects.remove(q)
                    del o.a.feitos[parados:]
                folha = e.np.hstack(fotos)
        elif pedida.startswith("avancada"):
            bancada_avancada(o)
            parados = len(o.a.feitos)
            if pedida == "avancada-produtos":
                gelmo(mostra=False)
                fotos = []
                for nome in FEITOS_NA_AVANCADA:
                    x = POSTOS["flecha" in nome]
                    mirar((x - .5, -4.4, 4.4), (x, 1.6, 1.62), 48, 480, 420)
                    fazer(FEITOS_NA_AVANCADA, nome, .5)
                    fotos.append(foto())
                    for q in o.a.feitos[parados:]:
                        bpy.data.objects.remove(q)
                    del o.a.feitos[parados:]
                folha = e.np.vstack([e.np.hstack(fotos[4:]), e.np.hstack(fotos[:4])])
            else:
                fazer(FEITOS_NA_AVANCADA, "besta", .55)
                fazer(FEITOS_NA_AVANCADA, "flecha_ferro", .55)
                if pedida == "avancada":
                    gelmo(lugar(POSTOS[0], 0, 0), maos=True)
                    z.congelar(corpo, Matrix.Translation((POSTOS[1] - POSTOS[0], 0, 0)))
                    mirar((-6.4, -10.6, 7.6), (.05, 1.2, 1.5), 42, 1500, 900)
                else:
                    gelmo(mostra=False)
                    mirar((.6, -11.6, 6.0), (0, 1.6, 1.75), 42, 1600, 860)
                folha = foto()
        elif pedida.startswith("forja"):
            forja(o)
            if pedida == "forja":
                fazer(FEITOS_NA_FORJA, "espada", .72, .19)
                gelmo(golpe=.55)
                mirar((6.2, -5.6, 5.6), (-1.3, 1.15, 1.85), 42, 1300, 940)
                folha = foto()
            elif pedida == "forja-perto":
                gelmo(mostra=False)
                fazer(FEITOS_NA_FORJA, "espada", .72, .19)
                mirar((.6, -7.6, 4.6), (-1.8, 1.6, 1.95), 42, 1300, 940)
                folha = foto()
            else:
                gelmo(mostra=False)
                parados = len(o.a.feitos)
                mirar((-1.7, -3.2, 3.9), (.25, 1.5, 1.7), 44, 560, 480)
                fotos = []
                for nome in FEITOS_NA_FORJA:
                    fazer(FEITOS_NA_FORJA, nome, .62 if nome == "espada" else .45, .19 if nome == "espada" else 0)
                    fotos.append(foto())
                    for q in o.a.feitos[parados:]:
                        bpy.data.objects.remove(q)
                    del o.a.feitos[parados:]
                folha = e.np.vstack([e.np.hstack(fotos[2:]), e.np.hstack(fotos[:2])])
        else:
            armeiro(o)
            parados = len(o.a.feitos)
            if pedida == "armeiro":
                guardar(o, "cavaleiro", 5)
                gelmo(lugar(4.3, -1.0, 0, giro("Z", 75)), t=.35)
                mirar((-3.4, -10.6, 5.4), (.75, -.3, 1.7), 44, 1300, 860)
                folha = foto()
            else:
                gelmo(mostra=False)
                mirar((-2.6, -8.6, 4.4), (0, -.1, 1.85), 44, 760, 560)
                fotos = []
                for classe, quantos in ((("cavaleiro", 0), ("cavaleiro", 1), ("cavaleiro", 3), ("cavaleiro", 5)) if pedida == "armeiro-estados" else (("arqueiro", 5), ("besteiro", 5))):
                    guardar(o, classe, quantos)
                    fotos.append(foto())
                    for q in o.a.feitos[parados:]:
                        bpy.data.objects.remove(q)
                    del o.a.feitos[parados:]
                folha = e.np.hstack(fotos) if len(fotos) == 2 else e.np.vstack([e.np.hstack(fotos[2:]), e.np.hstack(fotos[:2])])
        e.salvar(folha, caminho)


if __name__ == "__main__":
    principal()
