"""Terra arada, hortaliças e cogumelos, no mesmo estilo das frutas de arvores.py. Modelos e imagem originais.

Jogo:  blender --background --factory-startup --python ferramentas/horta.py -- godot/modelos/horta.glb
Fotos: blender --background --factory-startup --python ferramentas/horta.py -- foto saida.png [frutas|raizes|cogumelos]

horta.glb traz só o Canteiro: 1 bloco de terra arada, com o pé na origem, que se emenda com o vizinho. O resto espera a regra do jogo.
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

SULCOS, ALTO = 4, .09
TERRA, LADO_DA_TERRA, LISO = (0, 0), (1, 0), (2, 0)
FOLHAS = {  # (comprimento, meia largura, quantas, ponta, abertura, tons) de cada desenho
    "repolho": (.95, .42, 1, .7, 0, ("7fa84a", "9cc25e", "bcd97e")), "tomate": (.36, .09, 9, 1.1, 62, ("2a5f24", "3d7d2e", "579a3c")),
}


def pintar():
    n = a.LADO
    imagem = np.zeros((2 * n, 4 * n, 4), "f")
    sorte = random.Random(3)

    def por(onde, pixels):
        v = n // pixels.shape[0]
        imagem[onde[1] * n:(onde[1] + 1) * n, onde[0] * n:(onde[0] + 1) * n] = np.kron(pixels, np.ones((v, v, 1), "f"))
    # A terra arada: faixas claras no alto da leira e escuras no fundo do sulco, com pixels e umas pedrinhas.
    g, tons = 32, [a.rgb(c) for c in ("3a2114", "4a2a18", "5f3620", "774527", "8c5630")]
    for onde, faixas in ((TERRA, True), (LADO_DA_TERRA, False)):
        t = np.ones((g, g, 4), "f")
        for y in range(g):
            for x in range(g):
                fase = .5 - .5 * math.cos((y + .5) / g * SULCOS * math.tau)  # 0 no sulco, 1 na leira.
                q = (.6 + 2.9 * fase if faixas else 1.4) + sorte.uniform(-.75, .75)
                t[y, x, :3] = tons[min(4, max(0, int(round(q))))]
                if sorte.random() < .018:
                    t[y, x, :3] = a.rgb("7a746c")
        por(onde, t)
    por(LISO, np.ones((1, 1, 4), "f"))
    for k, (nome, (comprido, meia, quantas, ponta, abertura, verdes)) in enumerate(FOLHAS.items()):
        # Metade da resolução das árvores: a beira da folha mostra um pouco o pixel.
        t = np.zeros((64, 64, 4), "f")
        tons = [a.rgb(c) for c in verdes]
        t[..., :3] = tons[1]
        # Aqui o desenho nasce embaixo e sobe.
        for i in range(quantas):
            q = i / max(1, quantas - 1)
            if nome == "tomate":
                pe, rumo = (.5, .04 + .6 * q), math.pi / 2 + (-1) ** i * math.radians(abertura * (1 - .5 * q)) * (i < quantas - 1)
            else:
                pe, rumo = (.5, .03), math.pi / 2 + math.radians(abertura) * (2 * q - 1) * (quantas > 1)
            if nome == "tomate":
                a.desenhar_folha(t, (.5, .0), math.atan2(pe[1] + .03, pe[0] - .5 + .3 * math.cos(rumo)), pe[1] + .1, .03, .5, tons[0], False)
            a.desenhar_folha(t, pe, rumo, comprido, meia, ponta, tons[(i * 2) % 3] if quantas > 1 else tons[1], nome == "repolho")
        por((k, 1), t)
    return a.guardar("horta", imagem)


def nova():
    return a.Malha(4, 2)


def macio(m, *args, **resto):
    """O cubo arredondado das frutas, com o ladrilho liso desta imagem."""
    antes = len(m.uvs)
    a.cubo_macio(m, *args, **resto)
    m.uvs[antes:] = [((LISO[0] + .5) / 4, .25)] * (len(m.uvs) - antes)


def canteiro(m, x=0, y=0, lados=False):
    """Leiras ao longo de X. A beira termina no fundo de um sulco, para emendar com o canteiro vizinho."""
    passos = SULCOS * 4
    alto = lambda t: ALTO * (.35 + .65 * (.5 - .5 * math.cos(t * SULCOS * math.tau)))
    for k in range(passos):
        t0, t1 = k / passos, (k + 1) / passos
        n = [V((0, -(alto(t + .01) - alto(t - .01)) / .02, 1)) for t in (t0, t1)]
        m.face([(x - .5, y - .5 + t0, alto(t0)), (x + .5, y - .5 + t0, alto(t0)), (x + .5, y - .5 + t1, alto(t1)), (x - .5, y - .5 + t1, alto(t1))],
               [(0, t0), (1, t0), (1, t1), (0, t1)], TERRA, [n[0], n[0], n[1], n[1]], folga=.002)
        for s in (-1, 1):
            pontos = [(x + s * .5, y - .5 + t0, 0), (x + s * .5, y - .5 + t1, 0), (x + s * .5, y - .5 + t1, alto(t1)), (x + s * .5, y - .5 + t0, alto(t0))]
            m.face(pontos[::s], [(t0, 0), (t1, 0), (t1, alto(t1)), (t0, alto(t0))][::s], LADO_DA_TERRA, [(s, 0, 0)] * 4, .85)
    for s in (-1, 1):
        pontos = [(x - .5, y + s * .5, 0), (x + .5, y + s * .5, 0), (x + .5, y + s * .5, alto(0)), (x - .5, y + s * .5, alto(0))]
        m.face(pontos[::-s], [(0, 0), (1, 0), (1, .05), (0, .05)][::-s], LADO_DA_TERRA, [(0, s, 0)] * 4, .85)


def pe_de_folha(m, nome, onde, tamanho, quantas=3, abre=.35, giro=0.0, tom=1.0):
    """Placas em volta de um pé, curvadas para fora, vistas dos dois lados."""
    ladrilho = (list(FOLHAS).index(nome), 1)
    for k in range(quantas):
        t = giro + k * math.tau / quantas
        d = V((math.cos(t), math.sin(t), 0))
        l = V((-d.y, d.x, 0)) * tamanho / 2
        meio, topo = V(onde) + d * tamanho * abre * .35 + V((0, 0, tamanho * .52)), V(onde) + d * tamanho * abre + V((0, 0, tamanho * (1 - abre * .35)))
        for (p, q), (v0, v1) in (((V(onde), meio), (0, .5)), ((meio, topo), (.5, 1))):
            pontos, uv = [p - l, p + l, q + l, q - l], [(0, v0), (1, v0), (1, v1), (0, v1)]
            luz = [(.72 + .33 * v) * tom for _, v in uv]
            for o in (1, -1):
                m.face(pontos[::o], uv[::o], ladrilho, [d * .5 * o + V((0, 0, 1))] * 4, luz[::o])


# Raízes de pixels: cubo estufado, com um ladrilho de cor lisa por pixel. As cores vão do escuro ao brilho.
BETERRABAS = ("5c0a1c", "861328", "a81c36", "c93a50", "ee9aa6")
LARANJAS = ("a8480c", "cf650f", "ee8419", "f9a02c", "ffd08a")
VERDES = {"a": "2c6a1c", "b": "469428", "c": "6cc03c", "r": "a01c30"}
RAMA_DA_CENOURA = ("....b....", "...bcb.b.", ".b.bab.cb", "bcb.a.bab", "bab.a.ba.", ".abbab.a.", "b.abab.ab", "cb.aabab.", "bab.a.ab.", ".aababa..", "..aaaa...", "...aa....")
RAMA_DA_BETERRABA = ("...bcb...", "..bbcbb..", ".bbacabb.", ".bcbrbcb.", ".babrbab.", "..barab..", "..aarbb..", "...ara...", "....r....", "....r....")
LADOS = (V((1, 0, 0)), V((0, 1, 0))), (V((-1, 0, 0)), V((0, -1, 0))), (V((0, 1, 0)), V((-1, 0, 0))), (V((0, -1, 0)), V((1, 0, 0))), (V((0, 0, 1)), V((1, 0, 0))), (V((0, 0, -1)), V((-1, 0, 0)))


def quadro(m, pontos, normais, tinta):
    m.face(pontos, [(.5, .5)] * len(pontos), LISO, normais, tuple(min(1.0, float(x)) for x in tinta), .2)


def raiz(m, onde, medidas, n, cores, semente, perfil, brilho):
    """Caixa estufada, com n pixels em cada direção. perfil: largura conforme a altura, de 0 a 1. brilho: a altura do canto claro."""
    sorte, quina = random.Random(semente), .7 * min(medidas)

    def ponto(eixo, u, x, y):
        c = eixo + u * x + eixo.cross(u) * y
        c = V([k * s for k, s in zip(c, medidas)])
        dentro = V([max(quina - s, min(s - quina, k)) for k, s in zip(c, medidas)])
        normal = (c - dentro).normalized()
        c = dentro + normal * quina
        largo = perfil(max(0.0, (c.z / medidas[2] + 1) / 2))
        return V((c.x * largo, c.y * largo, c.z)), normal
    for lado, (eixo, u) in enumerate(LADOS):
        v = eixo.cross(u)
        nu, nv = (n[max(range(3), key=lambda i: abs(e[i]))] for e in (u, v))
        for i in range(nu):
            for k in range(nv):
                ps, normais = zip(*(ponto(eixo, u, -1 + 2 * x / nu, -1 + 2 * y / nv) for x, y in ((i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1))))
                alto, x, y = (sum(p.z for p in ps) / 4 / medidas[2] + 1) / 2, (i + .5) / nu, (k + .5) / nv
                # O brilho é um L no canto de cima de cada lado.
                claro = .1 < x < .3 and .55 < y < .9 if lado > 3 else .12 < x < .42 and brilho < y < .9 and not (x > .26 and y < brilho + .1)
                q = 4 if claro else 2 + (sorte.random() > .8) - (sorte.random() > .74) - (alto < .16)
                quadro(m, [V(onde) + p for p in ps], normais, a.rgb(cores[max(0, q)]))


def rama(m, linhas, onde, pixel, giro=.4, placas=3, tomba=.1):
    """Desenho em pixels repetido em placas que se cruzam no pé, vistas dos dois lados."""
    for placa in range(placas):
        t = giro + placa * math.pi / placas
        direita, fora = V((math.cos(t), math.sin(t), 0)), V((-math.sin(t), math.cos(t), 0)) * tomba * (-1) ** placa
        for k, linha in enumerate(reversed(linhas)):
            for i, letra in enumerate(linha):
                if letra == ".":
                    continue
                ps = [V(onde) + (direita * (x - len(linha) / 2) + V((0, 0, y))) * pixel + fora * (y / len(linhas)) ** 2 for x, y in ((i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1))]
                for passo in (1, -1):
                    quadro(m, ps[::passo], [(0, -.3, 1)] * 4, [c * (.8 + .25 * k / len(linhas)) for c in a.rgb(VERDES[letra])])


def beterraba_inteira(m, x, y, topo, s, giro):
    """topo: a altura do alto da raiz. A ponta fina desce até 1,3 * s abaixo dele."""
    raiz(m, (x, y, topo - .3 * s), (.3 * s, .3 * s, .3 * s), (8, 8, 8), BETERRABAS, 5, lambda q: .55 + .47 * min(1, q * 1.7) ** .8, .62)
    raiz(m, (x, y, topo - .68 * s), (.05 * s, .05 * s, .14 * s), (2, 2, 4), BETERRABAS[:3] + BETERRABAS[1:3], 7, lambda q: .45 + .55 * q, .9)
    rama(m, RAMA_DA_BETERRABA, (x, y, topo - .03 * s), .085 * s, giro, 3, .34 * s)


def cenoura_inteira(m, x, y, topo, s, giro):
    raiz(m, (x, y, topo - .525 * s), (.24 * s, .24 * s, .525 * s), (6, 6, 14), LARANJAS, 6, lambda q: .36 + .66 * min(1, q * 1.35) ** .75, .78)
    rama(m, RAMA_DA_CENOURA, (x, y, topo - .03 * s), .062 * s, giro)


def beterraba(m, x, y, s=1.0, giro=0):
    beterraba_inteira(m, x, y, ALTO + .115 * s, .41 * s, giro)


def cenoura(m, x, y, s=1.0, giro=0):
    cenoura_inteira(m, x, y, ALTO + .1 * s, .46 * s, giro)


def trigo(m, x, y, s=1.0, giro=0):
    """Hastes finas e uma espiga de cubinhos macios em cada uma."""
    sorte = random.Random(int(x * 97 + y * 31))
    for k in range(7):
        t, r = giro + k * 2.4, .05 * math.sqrt(k) * 1.6
        pe = V((x + math.cos(t) * r, y + math.sin(t) * r, ALTO * .5))
        alto = sorte.uniform(.5, .68) * s
        topo = pe + V((sorte.uniform(-.06, .06), sorte.uniform(-.06, .06), alto))
        for i in range(3):
            p, q = (V((math.cos(u), math.sin(u), 0)) * .013 for u in (i * 2.094, (i + 1) * 2.094))
            m.face([pe + p, pe + q, topo + q, topo + p], [(.5, .5)] * 4, LISO, [p, q, q, p], [(.5, .56, .22), (.5, .56, .22), (.82, .68, .3), (.82, .68, .3)], .2)
        # A espiga: um corpo comprido, com os grãos em degraus dos dois lados.
        macio(m, topo + V((0, 0, .08)), (.03, .028, .115), ("b98a35", "dcb552", "f1d680"), k, 4)
        for i in range(6):
            macio(m, topo + V(((-1) ** i * .026, 0, .0 + i * .029)), (.022, .024, .03), ("c4953c", "e0bb5a", "f6e08e"), k * 7 + i, 1, macio=2.2)


def repolho(m, x, y, s=1.0, giro=0):
    pe_de_folha(m, "repolho", (x, y, ALTO * .6), .5 * s, 5, .95, giro, .9)
    pe_de_folha(m, "repolho", (x, y, ALTO * .6), .46 * s, 4, .6, giro + .5)
    macio(m, (x, y, ALTO + .17 * s), (.19 * s, .19 * s, .18 * s), ("7fa14a", "a3c266", "c9dd92"), 8, 6, macio=3.4)


def tomate(m, x, y, s=1.0, giro=0):
    """Preso numa estaca."""
    m_tubo(m, (x, y, 0), (x, y, 1.12 * s), .025, (.55, .38, .2))
    for k in range(5):
        z = .1 + k * .2 * s
        pe_de_folha(m, "tomate", (x, y, z), (.5 - .035 * k) * s, 3, .95, giro + k * 1.1)
    for k in range(6):
        t, z = giro + k * 2.4, (.3 + .115 * k) * s
        p = V((x + math.cos(t) * .2 * s, y + math.sin(t) * .2 * s, z))
        verde = k == 5
        macio(m, p, (.075 * s, .075 * s, .068 * s), ("5f8f2a", "86b03a", "a9c94e") if verde else ("a81414", "d62a20", "ea4a30"), k, 4)
        for j in range(4):
            u = j * math.pi / 2 + .4
            d = V((math.cos(u), math.sin(u), 0))
            topo = p + V((0, 0, .07 * s))
            m.face([topo + d.cross(V((0, 0, 1))) * .012, topo + d * .06 * s - V((0, 0, .008)), topo - d.cross(V((0, 0, 1))) * .012], [(.5, .5)] * 3, LISO, [(0, 0, 1)] * 3, (.25, .48, .15), .2)


def m_tubo(m, de, ate, raio, cor, lados=8):
    de, ate = V(de), V(ate)
    for k in range(lados):
        p, q = (V((math.cos(u), math.sin(u), 0)) * raio for u in (k * math.tau / lados, (k + 1) * math.tau / lados))
        m.face([de + p, de + q, ate + q * .9, ate + p * .9], [(.5, .5)] * 4, LISO, [p, q, q, p], cor, .2)
    m.face([ate + V((math.cos(k * math.tau / lados), math.sin(k * math.tau / lados), 0)) * raio * .9 for k in range(lados)], [(.5, .5)] * lados, LISO, [(0, 0, 1)] * lados, tuple(x * 1.2 for x in cor), .2)


# Chapéu liso e cabos curvos que nascem do mesmo pé. Tons do chapéu: beira, corpo e alto; debaixo; cabo: pé e alto; quanto o chapéu é alto; pintas.
COGUMELOS = {
    "bege": (("b79a80", "dcc8b2", "f3e8da"), "a58a72", ("bfae9a", "efe6da"), .86, None),
    "vermelho": (("7d1a16", "b8332a", "d65a48"), "d9c3a4", ("c4b49a", "efe4d0"), .78, "f3e6d2"),
    "azul": (("1c5560", "2f828a", "72b5ae"), "8d8494", ("8f8794", "cfc6cf"), .7, "f0962c"),
}
# Cada pé tem um ou mais cogumelos: (rumo e distância do chapéu ao pé, altura, largura do chapéu, grossura do cabo).
CACHO = ((2.5, .13, .50, .20, 1), (.35, .17, .39, .145, 1), (-1.2, .20, .22, .10, 1), (.0, .36, .31, .095, 1))
TRIO = ((1.9, .10, .52, .175, .9), (-.35, .19, .36, .13, .9), (-2.3, .17, .23, .095, .9))
# O vermelho tem três desenhos, e o lugar da planta escolhe; o bege é sempre um cacho; o azul-esverdeado é um só, gordinho.
FORMAS = {"vermelho": (((.6, .07, .62, .15, .72),), TRIO, CACHO), "bege": (CACHO,), "azul": (((.9, .03, .34, .27, 1.65),),)}


def torneado(m, de, eixo, perfil, tons, lados, semente=0):
    """Gira um perfil (raio, altura) em volta do eixo, um pouco irregular. tons: uma cor por ponto."""
    gira = V(eixo).normalized().to_track_quat("Z", "Y").to_matrix()

    def ponto(i, k):
        t = k * math.tau / lados
        raio, alto = perfil[i]
        folga = 1 + .035 * math.sin(2 * t + semente) + .02 * math.sin(3 * t + semente * 2.3)
        antes, depois = perfil[max(0, i - 1)], perfil[min(len(perfil) - 1, i + 1)]
        dr, dz = depois[0] - antes[0], depois[1] - antes[1]
        d = V((math.cos(t), math.sin(t), 0))
        return V(de) + gira @ (d * raio * folga + V((0, 0, alto))), gira @ (d * -dz + V((0, 0, dr)))
    for i in range(len(perfil) - 1):
        for k in range(lados):
            cantos = [(i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1)]
            if perfil[i][0] < 1e-5:
                cantos.pop(3)
            elif perfil[i + 1][0] < 1e-5:
                cantos.pop(2)
            ps, ns = zip(*(ponto(*c) for c in cantos))
            cores = [tuple(float(x) for x in tons[c[0]]) for c in cantos]
            m.face(ps, [(.5, .5)] * len(ps), LISO, ns, cores, .2)


def cogumelo_liso(m, tipo, pe, topo, largo, semente, lados=16, cabo_=1):
    """O cabo sai do pé e se curva até ficar em pé debaixo do chapéu."""
    chapeu, debaixo, cabo, gordo, pinta = COGUMELOS[tipo]
    pe, topo = V(pe), V(topo)
    fora = V((topo.x - pe.x, topo.y - pe.y, 0))
    meio = pe + fora * .75 + V((0, 0, (topo.z - pe.z) * .42))
    curva = lambda u: pe * (1 - u) ** 2 + meio * 2 * u * (1 - u) + topo * u * u
    de_cor, ate_cor, n = a.rgb(cabo[0]), a.rgb(cabo[1]), 6
    for i in range(n):
        u, w = i / n, (i + 1) / n
        p, q = curva(u), curva(w)
        for k in range(10):
            cs, ps, ns = [], [], []
            for (c, x, j) in ((p, u, k), (p, u, k + 1), (q, w, k + 1), (q, w, k)):
                d = V((math.cos(j * math.tau / 10), math.sin(j * math.tau / 10), 0))
                ps.append(c + d * largo * cabo_ * (.44 - .15 * math.sin(math.pi * min(1, x * .9 + .1)) if x < .55 else .30 + .04 * x))
                ns.append(d)
                cs.append(tuple(float(z) for z in de_cor + (ate_cor - de_cor) * min(1, x * 1.6)))
            m.face(ps, [(.5, .5)] * 4, LISO, ns, cs, .2)
    eixo = V((0, 0, 1)) + fora.normalized() * .22 if fora.length > .01 else V((0, 0, 1))
    alto, beira, corpo, cima, baixo = largo * gordo, *(a.rgb(c) for c in chapeu), a.rgb(debaixo)
    perfil, tons = [], []
    for i in range(8):
        g = i / 7 * math.pi / 2
        perfil.append((largo * math.sin(g) ** .94, alto * (math.cos(g) ** .9 if i < 7 else 0)))
        h = i / 7
        tons.append(cima + (corpo - cima) * min(1, h * 1.7) if h < .6 else corpo + (beira - corpo) * (h - .6) / .4)
    # A beira se enrola para dentro, e embaixo ficam as lâminas, na sombra.
    perfil += [(largo * .97, -alto * .16), (largo * .82, -alto * .2), (largo * .3, -alto * .03)]
    tons += [beira * .92, baixo * .95, baixo * .7]
    onde = topo - V(eixo).normalized() * alto * .1
    torneado(m, onde, eixo, perfil, tons, lados, semente)
    if pinta:
        gira = V(eixo).normalized().to_track_quat("Z", "Y").to_matrix()
        sorte = random.Random(semente)
        # No azul são bolinhas saltadas; no vermelho, pintas quase rentes.
        saltada = tipo == "azul"
        quantas = 11 if saltada else 7
        for k in range(quantas):
            t, g = k * 2.4 + semente, .3 + .95 * (k / quantas) ** .8
            d = V((math.cos(t) * math.sin(g) * largo, math.sin(t) * math.sin(g) * largo, math.cos(g) ** .9 * alto))
            raio = largo * (sorte.uniform(.1, .17) if saltada else sorte.uniform(.09, .15))
            n_ = gira @ V((d.x / largo, d.y / largo, d.z / alto)).normalized()
            torneado(m, onde + gira @ d - n_ * raio * .15, n_, [(0, raio * .95), (raio * .62, raio * .78), (raio, raio * .3), (raio * .95, 0)] if saltada else [(0, raio * .45), (raio * .7, raio * .3), (raio, 0)], [a.rgb(pinta)] * 4, 8 if saltada else 7)


def cacho(m, tipo, x, y, z=0.0, s=1.0, giro=0.0, forma=0):
    for k, (rumo, longe, alto, largo, cabo) in enumerate(FORMAS[tipo][forma]):
        t = rumo + giro
        d = V((math.cos(t), math.sin(t), 0))
        cogumelo_liso(m, tipo, V((x, y, z - .02)) + d * .05 * s, V((x, y, z + alto * s)) + d * longe * s, largo * s, k * 1.7 + giro, 16 if largo > .12 else 12, cabo)


def cogumelo_colhido(m, tipo):
    """Um só, no tamanho em que aparece no chão e na mão."""
    gordo = tipo == "azul"
    cogumelo_liso(m, tipo, (-.02, 0, 0), (.015, 0, .16 if gordo else .21), .14 if gordo else .12, 1, 14, 1.5 if gordo else 1)


# No vaso: qual das formas e o tamanho.
NO_VASO = {"vermelho": (1, .72), "bege": (0, .68), "azul": (0, .7)}


def fotografar(saida, qual):
    mat = a.como_no_jogo(a.material("Horta", pintar()), True)
    cena = bpy.context.scene
    if qual == "frutas":
        da_arvore = a.como_no_jogo(a.material("Arvore", a.pintar()), True)
        for k, nome in enumerate([*a.FRUTAS, "aberta"]):
            m = a.Malha()
            a.fruta(m, "goiaba" if nome == "aberta" else nome, (0, 0, 0), 3, 24, nome == "aberta", True)
            o = m.pronta(nome, da_arvore)
            o.location, o.rotation_euler.z = ((k - 3) * 1.1, 0, -min(p.z for p in m.pontos)), .5 if nome != "aberta" else .25
        alvo, de = V((0, 0, .45)), V((0, -9, 3.6))
    elif qual == "cogumelos":
        m = nova()
        for k, (tipo, forma) in enumerate((t, f) for t in ("vermelho", "bege", "azul") for f in range(len(FORMAS[t]))):
            cacho(m, tipo, (k - 2) * .98, 0, 0, 1.15, 0, forma)
        m.pronta("Cogumelos", mat)
        print("TRIANGULOS", sum(len(f) - 2 for f in m.faces))
        alvo, de = V((0, 0, .3)), V((0, -5.2, 2.1))
    elif qual == "raizes":
        for k, (planta, alto) in enumerate(((beterraba_inteira, .82), (cenoura_inteira, 1.05))):
            cx = (k - .5) * 4.2
            m = nova()
            planta(m, 0, 0, 0, 1, .4)
            o = m.pronta("Fora", mat)
            o.location, o.rotation_euler = (cx - 1.1, 0, alto), (0, 0, .5)
            m = nova()
            for x in range(2):
                canteiro(m, x - .5, 0)
            for x, y, s in ((-.55, -.12, 1), (.06, .13, .9), (.6, -.12, 1.06)):
                (beterraba, cenoura)[k](m, x, y, s * 1.35, x)
            m.pronta("Enterrada", mat).location = (cx + .75, 0, 0)
        alvo, de = V((0, 0, .5)), V((0, -9, 4.2))
    else:
        m = nova()
        plantas = (beterraba, cenoura, repolho, tomate, trigo)
        for k, planta in enumerate(plantas):
            for x in range(2):
                for y in range(2):
                    cx, cy = (k - 2) * 2.0 + x - .5, y
                    canteiro(m, cx, cy)
                    lugares = ((0, 0),) if planta in (repolho, tomate) else ((-.25, -.25), (.25, -.25), (-.25, .25), (.25, .25)) if planta is trigo else ((-.24, -.125), (.24, -.125), (.02, .375))
                    for i, (dx, dy) in enumerate(lugares):
                        planta(m, cx + dx, cy + dy, (1.0, .9, 1.08, .95)[(i + x + 2 * y) % 4], (i * 1.3 + x + y * 2))
        for k, tipo in enumerate(COGUMELOS):
            for dx, dy, s in ((0, 0, 1.5), (.45, -.2, .95), (-.36, .3, .75)):
                cogumelo(m, tipo, (k - 1) * 2.1 - 1.2 + dx, -1.7 + dy, 0, s)
        m.pronta("Horta", mat)
        bpy.ops.import_scene.gltf(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), "../godot/modelos/gelmo.glb"))
        for o in list(bpy.context.selected_objects):
            if o.type == "MESH" and (o.parent is None or o.name in ("CorpoLonge", "Machado", "Picareta", "Martelo")):
                o.hide_render = True
            if o.type == "ARMATURE":
                o.location, o.rotation_mode, o.rotation_euler = (3.6, -1.6, 0), "XYZ", (0, 0, math.pi - .2)
        alvo, de = V((0, -.4, .35)), V((0, -11.5, 6.6))
    a.estudio()
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    cena.collection.objects.link(camera)
    cena.camera, camera.data.lens, camera.location = camera, 42, de
    camera.rotation_euler = (alvo - de).to_track_quat("-Z", "Y").to_euler()
    a.revelar(saida, 1700, 640 if qual else 860)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if args[0] == "foto":
        fotografar(os.path.abspath(args[1]), args[2] if len(args) > 2 else "")
    else:
        m = nova()
        canteiro(m)
        a.salvar(os.path.abspath(args[0]), [m.pronta("Canteiro", a.material("Horta", pintar()))])
