"""Conjuntos das classes de guarda e as posturas com arma. Por enquanto só fotografa, para validar antes de entrar no jogo.

blender --background --factory-startup --python ferramentas/classes.py -- pasta pecas|posturas
"""
import json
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
import equipamentos as e
import gelmo as g

PALHA, PALHA_ESCURA, MALHA, MALHA_ESCURA, COURO_CLARO, FOLHA = "c9a95e", "a98a48", "959ca4", "6a7179", "7a5236", "5f8040"


# ---- Roupas sobre o tronco ----

topo_da_veste, no_corpo, medalhao = e.topo_da_veste, e.no_corpo, e.medalhao


def faces(p, listas, contraste=.2):
    """Uma malha só, costurada, com um tom por face: listas é {cor: faces}."""
    bm, tons = bmesh.new(), list(listas)
    qual = bm.faces.layers.int.new("tom")
    for cor, lista in listas.items():
        for pontos in lista:
            limpos = [q for i, q in enumerate(pontos) if (q - pontos[i - 1]).length > .0015]
            if len(limpos) > 2:
                bm.faces.new([bm.verts.new(q) for q in limpos])[qual] = tons.index(cor)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.001)
    qual = bm.faces.layers.int["tom"]
    p.por(bm, lambda f: tons[f[qual]], True, contraste)


def gomos(p, listas, contraste=.2):
    """Gomos soltos e estufados: cada um é (beira, miolo), e a luz corre macia da beira para o miolo."""
    for cor, lista in listas.items():
        bm = bmesh.new()
        for beira, miolo in lista:
            b, m, n = [bm.verts.new(q) for q in beira], [bm.verts.new(q) for q in miolo], len(beira)
            if len(m) == 1:
                for k in range(n):
                    bm.faces.new((b[k], b[(k + 1) % n], m[0]))
            else:
                bm.faces.new(m)
                for k in range(n):
                    bm.faces.new((b[k], b[(k + 1) % n], m[(k + 1) % n], m[k]))
        p.por(bm, cor, True, contraste, 180)


def escamas(p, ponto, angulos, zs, cores, fora=.014, dente=.02, pular=None, eixo=((0, 0, 0), (0, 0, 1))):
    """Malha de anéis vista de longe: fileiras de escamas redondas sobrepostas, trocadas de meia em meia."""
    passo = angulos[1] - angulos[0]
    por_cor = {c: [] for c in cores}
    for i, (alto, baixo) in enumerate(zip(zs, zs[1:])):
        for k, a in enumerate(angulos[:-1]):
            a += passo * .5 * (i % 2)
            b = a + passo
            if pular and all(pular(x, z) for x in (a, b) for z in (alto, baixo)):
                continue
            beira = [ponto(b, alto + dente * .9, .002), ponto(a, alto + dente * .9, .002), ponto(a, baixo + dente * .5, fora * .6), ponto(a + passo * .22, baixo - dente * .55, fora * .8),
                     ponto(a + passo * .5, baixo - dente, fora * .9), ponto(a + passo * .78, baixo - dente * .55, fora * .8), ponto(b, baixo + dente * .5, fora * .6)]
            meio = ponto((a + b) / 2, baixo + (alto - baixo) * .22, fora + .009)
            certa = lista_certa([beira], *eixo)[0]
            por_cor[cores[(k + i) % len(cores)]].append((certa, [meio]))
    gomos(p, por_cor)


def cinta(p, z, folga, meia, cor, partes=32):
    p.por(e.barra([no_corpo(k * math.tau / partes, z, folga) for k in range(partes)], [(meia, .011)] * partes, (0, 0, 1), True), cor)


def gola(p, folga, grossura, cor, z=None, partes=36):
    """Cordão em volta da veste: na beira de cima ou numa altura fixa."""
    angulos = [k * math.tau / partes for k in range(partes)]
    p.por(e.tubo([no_corpo(a, z or topo_da_veste(a), folga) for a in angulos], [grossura] * partes, 8, True), cor)


VOLTA = [k * math.tau / 26 for k in range(27)]


def cota_de_malha(p):
    zs = [.9, .84, .78, .72, .66, .6, .54, .48, .42, .36, .3]

    def ponto(a, z, fora):
        return no_corpo(a, min(z, topo_da_veste(a)), .014 + fora)
    escamas(p, ponto, VOLTA, [z for z in zs], (MALHA, MALHA_ESCURA), pular=lambda a, z: z > topo_da_veste(a) + .02)
    medalhao(p, e.FERRO, "5c636b", .03)
    gola(p, .018, .017, e.COURO)
    cinta(p, .395, .036, .02, e.COURO)
    p.por(e.bloco(no_corpo(0, .395, .05), (.075, .024, .06), .008), e.COBRE)


def manga_de_malha(p, lado):
    """Duas fileiras em volta do ombro; vai presa ao osso do braço."""
    eixo = (Vector((.45, 0, .62)) - Vector((.35, 0, .83))).normalized()
    u, w = eixo.cross(Vector((0, 1, 0))).normalized(), Vector((0, 1, 0))

    def ponto(a, z, fora):
        r = .122 + fora + .012 * (1 - z)
        q = Vector((.33, -.003, .835)) + eixo * (1 - z) * .2 + (u * math.sin(a) + w * math.cos(a)) * r
        return Vector((q.x * lado, q.y, q.z))
    volta = [k * math.tau / 12 for k in range(13)]
    escamas(p, ponto, volta[::lado], [1, .55, .1], (MALHA, MALHA_ESCURA), .01, .12, None, ((.33 * lado, -.003, .835), (eixo.x * lado, eixo.y, eixo.z)))


def colete_de_fibra(p):
    """Fibra trançada como cesto, em quadros que passam por cima e por baixo."""
    lados, zs = 22, [.36 + k * .0555 for k in range(11)]
    cores = {PALHA: [], PALHA_ESCURA: []}
    for i, (z0, z1) in enumerate(zip(zs, zs[1:])):
        for k in range(lados):
            a, b = k * math.tau / lados, (k + 1) * math.tau / lados
            alto, base = ([e.na_altura(x, z, .36, zs[-1]) for x in (a, b)] for z in (z1, z0))
            por_cima = (i + k) % 2
            folga, m, ha, hb = (.04 if por_cima else .026), (b - a) * .2, (alto[0] - base[0]) * .2, (alto[1] - base[1]) * .2
            beira = [no_corpo(b, base[1], .012), no_corpo(a, base[0], .012), no_corpo(a, alto[0], .012), no_corpo(b, alto[1], .012)]
            miolo = [no_corpo(b - m, base[1] + hb, folga), no_corpo(a + m, base[0] + ha, folga), no_corpo(a + m, alto[0] - ha, folga), no_corpo(b - m, alto[1] - hb, folga)]
            if (beira[2] - beira[0]).cross(beira[3] - beira[1]).dot(Vector((beira[0].x, beira[0].y, 0))) < 0:
                beira.reverse()
                miolo.reverse()
            cores[PALHA if por_cima else PALHA_ESCURA].append((beira, miolo))
    gomos(p, cores, .24)
    corda = "8a6d3a"
    gola(p, .026, .021, corda, .36)
    gola(p, .022, .016, corda)
    # Peitoral de couro costurado por cima da trama, com a pedra no meio.
    medalhao(p, corda, e.COURO, .036, .07)
    cinta(p, .43, .04, .02, e.VINHO)
    e.alcas(p, e.COURO)


def gibao_de_couro(p):
    """Couro grosso com rebites e, de um lado, a bolsa dos virotes."""
    lados, zs = 32, [.36, .42, .48, .54, .6, .66, .7, .75, .8, .84, .88]
    lisa = []
    for z0, z1 in zip(zs, zs[1:]):
        for k in range(lados):
            a, b = k * math.tau / lados, (k + 1) * math.tau / lados
            lisa.append([no_corpo(x, e.na_altura(x, z, .36), .02) for x, z in ((b, z0), (a, z0), (a, z1), (b, z1))])
    faces(p, {COURO_CLARO: lista_certa(lisa)}, .16)
    for z in (.45, .57, .7):
        for k in range(12):
            a = (k + .5) * math.tau / 12
            if z < topo_da_veste(a) - .02:
                p.por(g.bola(no_corpo(a, z, .022), .013, 1), e.FIO)
    for z, meia in ((.375, .024), (.79, 0)):
        if meia:
            cinta(p, z, .028, meia, e.COURO)
    gola(p, .02, .015, e.COURO)
    # Fecho no meio do peito, com três fivelas, e a pedra embaixo.
    p.por(e.barra([no_corpo(0, z, .024) for z in (.38, .45, .52, .6, .68, .76, .84)], [(.034, .008)] * 7), e.COURO)
    for z in (.45, .7, .77):
        p.por(e.bloco(no_corpo(0, z, .034), (.11, .016, .03), .006), e.COBRE)
    medalhao(p, e.COBRE, e.COURO, .028)
    e.alcas(p, e.COURO)
    # Bolsa dos virotes, nas costas.
    p.por(e.bloco((-.1, -.405, .5), (.16, .085, .2), .018), e.COURO)
    p.por(e.bloco((-.1, -.407, .585), (.172, .097, .035), .01), e.COBRE)
    for k, x in enumerate((-.15, -.1, -.05)):
        z = .68 + .015 * (k % 2)
        p.por(e.tubo([(x, -.405, .55), (x, -.405, z)], [.009, .009], 5), e.MADEIRA_CLARA)
        for s in (0, 1):
            pena = e.lamina([(-.028, .0), (-.028, .07), (.0, .09), (.028, .07), (.028, .0), (0, .015)], .008, .002)
            pena.transform(Matrix.Translation((x, -.405, z - .075)) @ Matrix.Rotation(s * math.pi / 2, 4, "Z"))
            p.por(pena, e.VINHO)


def lista_certa(listas, de=(0, 0, 0), rumo=(0, 0, 1)):
    """Vira as faces que nasceram olhando para dentro, para o eixo do corpo ou do braço."""
    de, rumo = Vector(de), Vector(rumo)
    certas = []
    for q in listas:
        n = (q[1] - q[0]).cross(q[2] - q[0])
        fora = sum(q, Vector()) / len(q) - de
        fora -= rumo * fora.dot(rumo)
        certas.append(q if n.dot(fora) > 0 else q[::-1])
    return certas


# ---- Cabeça ----

def aba(a, raio, centro=1.2, inclina=.28):
    """Borda inclinada, alta na testa e baixa na nuca, que deixa o rosto livre."""
    return Vector((math.sin(a) * raio, math.cos(a) * raio, centro + inclina * math.cos(a) * raio))


def elmo_do_cavaleiro(p):
    e.capacete(p)
    # Abas de ferro nas faces e penacho vinho em escova.
    for s in (1, -1):
        face = e.lamina([(-.09, 1.17), (.1, 1.23), (.165, 1.2), (.15, 1.08), (.085, .99), (.0, .985), (-.07, 1.06)], .026, .014)
        face.transform(Matrix.Translation((s * .292, 0, 0)) @ Matrix.Rotation(s * .1, 4, "Z"))
        p.por(face, e.FERRO)
        p.por(g.bola((s * .31, .02, 1.155), .019, 1), e.COBRE)
    linha, secoes = [], []
    for k in range(11):
        a = math.radians(-78 + k * 128 / 10)
        linha.append(Vector((0, math.sin(a) * .365, 1.2 + math.cos(a) * .37)))
        secoes.append((.024, .03 + .034 * math.sin(math.pi * (k + .6) / 11.2)))
    p.por(e.barra(linha, secoes), e.VINHO)


def elmo_do_lanceiro(p):
    """Cone de ferro com nervuras, guarda do nariz e malha na nuca."""
    n = 24
    perfil, _ = e.curva([(1, 0, 0), (.95, .11, 0), (.74, .22, 0), (.42, .32, 0), (.05, .43, 0)], [np.zeros(1)] * 5)
    aneis = [[aba(k * math.tau / n, .315 * r, 1.2 + sobe, .28 * (1 - sobe / .43)) for k in range(n)] for r, sobe, _ in perfil]
    lisas = {e.FERRO: [], "8b939c": []}
    for baixo, cima in zip(aneis, aneis[1:]):
        for k in range(n):
            j = (k + 1) % n
            lisas[e.FERRO if k // 6 % 2 else "8b939c"].append([baixo[k], baixo[j], cima[j], cima[k]])
    faces(p, {cor: lista_certa(lista) for cor, lista in lisas.items()})
    for k in range(0, n, 6):
        a, m = k * math.tau / n, len(aneis) - 1
        p.por(e.barra([v[k] + Vector((v[k].x, v[k].y, 0)) * .02 for v in aneis], [(.02 - .012 * i / m, .012 - .004 * i / m) for i in range(m + 1)], (math.cos(a), -math.sin(a), 0)), "5c636b")
    p.por(g.bola((0, 0, 1.64), .032, 2), e.COBRE)
    p.por(e.barra([aba(k * math.tau / 32, .323) for k in range(32)], [(.028, .017)] * 32, (0, 0, 1), True), "5c636b")
    p.por(e.barra([(0, .335, 1.305), (0, .338, 1.24), (0, .347, 1.16)], [(.024, .012), (.021, .012), (.03, .012)]), "5c636b")

    def ponto(a, z, fora):
        v = aba(a, .3 + fora + .025 * (1 - z))
        return v + Vector((0, 0, -.02 - .17 * (1 - z)))
    escamas(p, ponto, [math.radians(82 + k * 196 / 16) for k in range(17)], [1, .66, .33, 0], (MALHA, MALHA_ESCURA), .014, .09)


def chapeu_do_arqueiro(p):
    """Chapéu de palha trançada, de aba larga, com faixa vinho e folhas de batata-geodo."""
    n = 28
    perfil, _ = e.curva([(r, s, 0) for r, s in ((.49, -.04), (.45, -.005), (.38, .02), (.32, .05), (.305, .13), (.265, .225), (.17, .3), (.02, .325))], [np.zeros(1)] * 8)

    def volta(r, sobe):
        return [aba(k * math.tau / n, r, 1.2 + sobe, .24 * (1 - max(0, sobe) / .4)) for k in range(n)]
    aneis = [volta(r, s) for r, s, _ in perfil]
    cores, baixo_da_aba = {PALHA: [], "bb9b52": []}, []
    for i, (baixo, cima) in enumerate(zip(aneis, aneis[1:])):
        for k in range(n):
            j = (k + 1) % n
            q = [baixo[k], baixo[j], cima[j], cima[k]]
            q = q if (q[1] - q[0]).cross(q[2] - q[0]).z >= 0 else q[::-1]
            cores[PALHA if (i // 2 + k // 2) % 2 else "bb9b52"].append(q)
            if perfil[i][0] > .31:
                baixo_da_aba.append([v - Vector((0, 0, .02)) for v in q[::-1]])
    faces(p, cores, .24)
    faces(p, {PALHA_ESCURA: baixo_da_aba})
    p.por(e.tubo([v - Vector((0, 0, .01)) for v in aneis[0]], [.013] * n, 8, True), PALHA_ESCURA)
    p.por(e.barra(volta(.32, .078), [(.029, .012)] * n, (0, 0, 1), True), e.VINHO)
    for giro, tam in ((-.45, 1), (.05, .85), (.5, .7)):
        folha = e.lamina([(0, 0), (.045, .06), (.05, .13), (0, .23), (-.05, .13), (-.045, .06)], .016, .02)
        folha.transform(Matrix.Translation((-.32, .02, 1.28)) @ Matrix.Rotation(-.35, 4, "Y") @ Matrix.Rotation(giro, 4, "X") @ Matrix.Scale(tam, 4))
        p.por(folha, FOLHA)


def touca_do_besteiro(p):
    """Touca de couro com orelheiras e uma lente de mira de cobre erguida na testa."""
    centro = Vector((0, 0, 1.2))
    p.por(g.aparar(g.bola(centro, (.303, .298, .29), 3), centro, (0, -.28, 1)), COURO_CLARO, True, .14)
    for giro in (0, math.pi / 2):
        linha = []
        for k in range(9):
            a = math.radians(-80 + k * 20)
            v = Vector((math.sin(a) * .305, 0, math.cos(a) * .292))
            linha.append(centro + Matrix.Rotation(giro, 3, "Z") @ v)
        if giro:
            linha = [v + Vector((0, 0, .0)) for v in linha]
        p.por(e.barra(linha, [(.017, .007)] * 9, (math.sin(giro), math.cos(giro), 0)), e.COURO)
    p.por(e.barra([aba(k * math.tau / 32, .31) for k in range(32)], [(.029, .016)] * 32, (0, 0, 1), True), e.COURO)
    for s in (1, -1):
        orelha = e.lamina([(-.08, 1.17), (.055, 1.21), (.05, 1.08), (.0, 1.0), (-.06, 1.05)], .028, .012)
        orelha.transform(Matrix.Translation((s * .283, 0, 0)))
        p.por(orelha, COURO_CLARO)
    # Duas lentes na testa, na linha da faixa.
    for s in (1, -1):
        onde = Matrix.Translation((s * .087, .305, 1.345)) @ Matrix.Rotation(-s * .27, 4, "Z") @ Matrix.Rotation(math.radians(-72), 4, "X")
        tubo = e.tubo([(0, 0, -.03), (0, 0, .03)], [.066, .062], 16)
        lente = e.tubo([(0, 0, .02), (0, 0, .036)], [.047, .045], 16)
        for bm, cor in ((tubo, e.COBRE), (lente, "ffc46b")):
            bm.transform(onde)
            p.por(bm, cor)
    p.por(e.bloco((0, .335, 1.34), (.05, .025, .025), .006), e.FERRO)


# ---- Arco puxado ----

def arco_puxado(p, puxada=.40):
    """O arco de equipamentos.py com a corda puxada, a flecha no lugar e as pontas mais fechadas."""
    pronto = e.Peca("tmp")
    e.arco(pronto)
    corda = e.tubo([(0, 0, 0), (0, 0, 1)], [.0045, .0045], 4)
    fim = len(pronto.faces) - len(corda.faces)
    corda.free()
    base = len(p.pontos)
    curvado = []
    for v in pronto.pontos:
        k = max(0, abs(v.z) - .1) / .46
        curvado.append(Vector((v.x, v.y - .07 * k * k, v.z * (1 - .07 * k))))
    p.pontos += curvado
    p.vincos |= {frozenset(base + i for i in a) for a in pronto.vincos}
    p.faces += [[base + i for i in f] for f in pronto.faces[:fim]]
    p.suaves += pronto.suaves[:fim]
    p.cores += pronto.cores[:sum(len(f) for f in pronto.faces[:fim])]
    for s in (1, -1):
        p.por(e.tubo([(0, -.18, s * .462), (0, -puxada, 0)], [.0045, .0045], 4), "e8e2d2")
    e.uma_flecha(p, Matrix.Translation((.0, -puxada, .0)) @ Matrix.Rotation(-math.pi / 2, 4, "X"))


# ---- Braços que alcançam a arma ----

class Alcance:
    achados = {}

    """Procura os giros do braço que levam a mão a um ponto da arma. O braço é de gelatina: pode esticar um pouco."""

    def __init__(self, armadura, p, lado):
        self.p, self.lado, self.s = p, lado, "_d" if lado > 0 else "_e"
        ossos = armadura.data.bones
        self.ossos = {o: ossos[o + self.s] for o in ("ombro", "braco", "antebraco", "mao")}
        base = Matrix.Identity(4)
        for nome in ("raiz", "quadril", "barriga", "peito"):
            cabeca = ossos[nome].head_local
            lugar = Vector(p.mudancas.get(nome, [0, [0, 0, 0]])[1])
            base = base @ Matrix.Translation(cabeca + lugar) @ p.matriz(nome).to_4x4() @ Matrix.Translation(-cabeca)
        self.base, self.pega = base, e.na_mao(lado)

    def mao(self, x):
        """x: ombro y, z; braço x, y, z; antebraço x, y, z; mão x, y, z; quanto estica."""
        m, juntas = self.base, []
        giros = {"ombro": (0, x[0], x[1]), "braco": x[2:5], "antebraco": x[5:8], "mao": x[8:11]}
        for nome, osso in self.ossos.items():
            cabeca = osso.head_local
            solto = (cabeca - osso.parent.head_local) * x[11] if nome in ("antebraco", "mao") else Vector()
            a, b, c = (math.radians(v) for v in giros[nome])
            giro = Matrix.Rotation(c, 4, "Z") @ Matrix.Rotation(b, 4, "Y") @ Matrix.Rotation(a, 4, "X")
            m = m @ Matrix.Translation(cabeca + solto) @ giro @ Matrix.Translation(-cabeca)
            juntas.append(m @ cabeca)
        return m, juntas

    def custo(self, x, ponto, eixo, frente):
        m, (_, _, cotovelo, punho) = self.mao(x)
        q = m @ self.pega
        c = 900 * (q.translation - ponto).length_squared
        c += 1.6 * (1 - abs((q.to_3x3() @ Vector((0, 0, 1))).dot(eixo)))
        if frente:
            c += .8 * (1 - (q.to_3x3() @ Vector((0, 1, 0))).dot(frente))
        # O cotovelo e o antebraço ficam fora da barriga.
        for v, espaco in ((cotovelo, .5), (cotovelo.lerp(punho, .5), .5), (punho, .47)):
            c += 60 * max(0, espaco - math.hypot(v.x, v.y - .05)) ** 2 * 4
        c += .00001 * sum(v * v for v in x[2:8]) + .00012 * sum(v * v for v in x[8:11]) + .0004 * (x[0] ** 2 + x[1] ** 2) + 1.2 * x[11] ** 2
        return c

    def buscar(self, ponto, eixo, frente=None):
        limites = [(-14, 14), (-24, 24), (-60, 150), (-70, 70), (-80, 80), (-10, 140), (-70, 70), (-80, 80), (-50, 50), (-45, 45), (-45, 45), (0, .34)]
        sorte, melhor = random.Random(5), None
        chave = str((self.lado, ponto, eixo, frente, self.base))
        for _ in range(0 if chave in self.achados else 5):
            x = [0, 0, sorte.uniform(20, 80), 0, 0, sorte.uniform(20, 90), 0, self.lado * sorte.uniform(0, 40), 0, 0, 0, .05]
            c, passo = self.custo(x, ponto, eixo, frente), .28
            for volta in range(1300):
                y = [min(b, max(a, v + sorte.gauss(0, 1) * passo * (b - a) * (sorte.random() < .4))) for v, (a, b) in zip(x, limites)]
                d = self.custo(y, ponto, eixo, frente)
                if d < c:
                    x, c = y, d
                    passo = min(.3, passo * 1.25)
                else:
                    passo = max(.0015, passo * .985)
            if melhor is None or c < melhor[0]:
                melhor = (c, x)
        c, x = self.achados.setdefault(chave, melhor)
        erro = ((self.mao(x)[0] @ self.pega).translation - ponto).length
        print(f"ALCANCE {self.s} erro {erro:.3f} custo {c:.2f} estica {x[11]:.2f}")
        p, s = self.p, self.s
        p.girar("ombro" + s, y=x[0], z=x[1])
        for nome, i in (("braco", 2), ("antebraco", 5), ("mao", 8)):
            p.girar(nome + s, *x[i:i + 3])
        for nome in ("antebraco", "mao"):
            osso = self.ossos[nome]
            p.mover(nome + s, *((osso.head_local - osso.parent.head_local) * x[11]))


def arma_em(origem, frente, cima):
    """Lugar de uma arma: a frente dela (+Y) e o cabo (+Z)."""
    y = Vector(frente).normalized()
    z = Vector(cima)
    z = (z - y * z.dot(y)).normalized()
    m = Matrix((y.cross(z), y, z)).transposed().to_4x4()
    m.translation = Vector(origem)
    return m


# ---- Classes ----

def bolsa_de_virotes(p):
    """Bolsa de couro no quadril de trás, do lado da mão livre, com os virotes deitados."""
    rumo = Vector((-.8, -.3, .4)).normalized()
    centro, _ = g.na_pele(-150, .5, .16)
    onde = Matrix.Translation(centro) @ rumo.to_track_quat("Z", "Y").to_matrix().to_4x4()
    for bm, cor in ((e.tubo([(0, 0, -.13), (0, 0, -.1), (0, 0, .1)], [.055, .078, .086], 18), e.COURO), (e.tubo([(0, 0, .085), (0, 0, .115)], [.093, .094], 18), e.COBRE), (e.tubo([(0, 0, -.07), (0, 0, -.045)], [.084, .085], 18), e.COBRE)):
        bm.transform(onde)
        p.por(bm, cor, contraste=.3)
    for i in range(7):
        a, r = i * math.tau / 6, .05 if i < 6 else 0
        m = onde @ Matrix.Translation((math.cos(a) * r, math.sin(a) * r, .2 + .018 * (i % 3))) @ Matrix.Rotation(math.pi, 4, "X") @ Matrix.Rotation(i, 4, "Z") @ Matrix.Scale(.62, 4)
        e.uma_flecha(p, m, "cobre")


CLASSES = {
    "cavaleiro": ("CAVALEIRO", elmo_do_cavaleiro, e.couraca, e.ombreira),
    "lanceiro": ("LANCEIRO", elmo_do_lanceiro, cota_de_malha, manga_de_malha),
    "arqueiro": ("ARQUEIRO", chapeu_do_arqueiro, colete_de_fibra, None),
    "besteiro": ("BESTEIRO", touca_do_besteiro, gibao_de_couro, None),
}


def folgado(montar):
    """O que vai na cabeça, um pouco maior, para cobrir o musgo da touca."""
    def maior(p):
        montar(p)
        p.pontos = [Vector((v.x * 1.09, v.y * 1.09, 1.2 + (v.z - 1.2) * 1.05)) for v in p.pontos]
    maior.__name__ = montar.__name__
    return maior


def vestir(classe, armadura, metal):
    _, cabeca, peito, ombro = CLASSES[classe]
    feitas = []

    def por(montar, osso, *extra):
        o = e.fazer(montar.__name__, montar, metal, *extra)
        e.prender(o, armadura, osso, Matrix.Identity(4))
        feitas.append(o)
    por(folgado(cabeca), "cabeca")
    por(peito, "barriga")
    if ombro:
        for lado, s in ((1, "_d"), (-1, "_e")):
            por(ombro, "ombro" + s, lado)
    if classe == "arqueiro":
        por(e.aljava, "peito")
    if classe == "besteiro":
        por(bolsa_de_virotes, "quadril")
    return feitas


def postura(classe, acao, armadura, metal):
    """Pose e armas. Parado: arma pronta. Ação: mira ou guarda, com as duas mãos onde a classe usa as duas."""
    p, armas = g.Pose(armadura), []
    p.mover("quadril", z=-.02 - .015 * acao)
    p.girar("cabeca", z=-6)
    vira = {"arqueiro": 42, "besteiro": 42, "lanceiro": 34}.get(classe, 0) * acao
    p.girar("cabeca", z=vira + 6 * acao, x=(3 if classe != "cavaleiro" else 0) * acao)
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado * 11)
    g.em_pe(p, .16 + .02 * acao, .03 + .05 * acao)

    def solta(lado):
        s = "_d" if lado > 0 else "_e"
        p.girar("braco" + s, x=8, y=-lado * 8)
        p.girar("antebraco" + s, x=18)
        g.fechar_mao(p, lado, .35)

    def segura(lado, w, ponto, eixo, frente=None):
        giro = w.to_3x3()
        g.fechar_mao(p, lado, 1)
        Alcance(armadura, p, lado).buscar(w @ Vector(ponto), (giro @ Vector(eixo)).normalized(), Vector(frente).normalized() if frente else None)
    if classe == "cavaleiro":
        w = arma_em((.47, .33, .78), (-.1, 1, -.25), (.1, .3, 1)) if acao else arma_em((.49, .27, .55), (0, 1, -.1), (-.15, .25, 1))
        segura(1, w, (0, 0, 0), (0, 0, 1))
        armas.append((e.espada, w))
        p.girar("braco_e", x=44 if acao else 26, y=10)
        p.girar("antebraco_e", x=48 if acao else 40, z=-72 if acao else -62)
        g.fechar_mao(p, -1, 1)
        armas.append((e.escudo, None))
    elif classe == "lanceiro":
        if acao:
            w = arma_em((.3, .45, .64), (0, 0, -1), (-1, .1, .14))
            segura(1, w, (0, 0, 0), (0, 0, 1))
            segura(-1, w, (0, 0, .43), (0, 0, 1))
        else:
            w = arma_em((.53, .25, .66), (0, 1, 0), (.05, .02, 1))
            segura(1, w, (0, 0, 0), (0, 0, 1))
            solta(-1)
        armas.append((e.lanca, w))
    elif classe == "arqueiro":
        if acao:
            w = arma_em((-.4, .52, .7), (-.98, .15, 0), (0, 0, 1))
            segura(-1, w, (0, 0, 0), (0, 0, 1), (-.4, 1, 0))
            segura(1, w, (0, -.42, 0), (0, 0, 1))
            armas.append((arco_puxado, w))
        else:
            # Arco baixo, atravessado na frente, com a outra mão na corda.
            w = arma_em((-.52, .24, .46), (-.55, .75, -.3), (-.55, -.1, .9))
            segura(-1, w, (0, 0, 0), (0, 0, 1))
            solta(1)
            armas.append((e.arco, w))
    else:
        if acao:
            # Atravessada na barriga, com uma mão atrás e a outra por baixo.
            w = arma_em((.19, .5, .63), (-.8, .6, .02), (0, .12, 1))
            segura(1, w, (0, -.08, 0), (0, 1, 0))
            segura(-1, w, (0, .25, -.03), (0, 1, 0))
        else:
            # Baixa, ao lado do corpo, numa mão só: a frente pende para o chão.
            w = arma_em((.55, .3, .5), (-.04, 1, -.42), (0, .42, 1))
            segura(1, w, (0, -.08, 0), (0, 1, 0))
            solta(-1)
        armas.append((e.besta, w))
    p.gravar(1)
    bpy.context.view_layer.update()
    feitas = []
    for montar, w in armas:
        o = e.fazer(montar.__name__, montar, metal)
        if w is None:
            e.prender(o, armadura, "antebraco_e", e.NO_BRACO)
        else:
            o.matrix_world = w
        feitas.append(o)
    return feitas


# ---- Fotos ----

def principal():
    pasta, folha = sys.argv[sys.argv.index("--") + 1:][:2]
    cena, armadura, corpo, metal, camera, texto, foto = e.estudio(os.path.join(pasta, folha))
    # Guarda as poses já achadas: procurar de novo é o que mais demora.
    memoria = os.path.join(pasta, "alcance.json")
    if os.path.exists(memoria):
        with open(memoria, encoding="utf8") as arquivo:
            Alcance.achados.update(json.load(arquivo))
    linhas = []

    def rotular(palavras, alto):
        texto.data.body, texto.data.size = palavras, alto * .045
        texto.matrix_world = camera.matrix_world @ Matrix.Translation((0, -alto * .465, -1))
        texto.hide_render = False

    if folha == "pecas":
        for parte in (1, 2):
            fotos = []
            for classe, dados in CLASSES.items():
                for o in corpo:
                    o.hide_render = True
                pecas = [e.fazer(dados[parte].__name__, folgado(dados[parte]) if parte == 1 else dados[parte], metal)]
                if parte == 2 and dados[3]:
                    pecas += [e.fazer("ombro", dados[3], metal, s) for s in (1, -1)]
                bpy.context.view_layer.update()
                alto = e.enquadrar(camera, pecas, (.9, 2.4, .6))
                rotular(dados[0], alto)
                fotos.append(foto())
                for o in pecas:
                    bpy.data.objects.remove(o)
            linhas.append(fotos)
    else:
        # A veste fechada cobre o cristal.
        corpo[4].hide_render = True
        for acao, vista in ((0, "frente"), (1, "frente"), (0, "costas")):
            fotos = []
            for classe, dados in CLASSES.items():
                armas = postura(classe, acao, armadura, metal)
                roupas = vestir(classe, armadura, metal)
                camera.data.type, camera.data.lens = "PERSP", 58
                de = (-1.6, -3.0, 1.6) if vista == "costas" else (.35, 3.45, 1.35) if acao else (1.5, 3.05, 1.45)
                e.olhar(camera, Vector(de) * (1.22 if acao else 1.12), (0, .05, .8))
                texto.hide_render = True
                if acao == 0 and vista == "frente":
                    d = 1.0
                    texto.data.body, texto.data.size = dados[0], .027
                    texto.matrix_world = camera.matrix_world @ Matrix.Translation((0, -.285, -d))
                    texto.hide_render = False
                fotos.append(foto())
                for o in armas + roupas:
                    bpy.data.objects.remove(o)
            linhas.append(fotos)
    if folha == "posturas":
        with open(memoria, "w", encoding="utf8") as arquivo:
            json.dump(Alcance.achados, arquivo)
    e.salvar(np.vstack([np.hstack(f) for f in linhas[::-1]]), os.path.join(pasta, f"classes-{folha}.png"))


if __name__ == "__main__":
    principal()
