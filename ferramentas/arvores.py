"""As árvores do mapa, as frutíferas e as toras. Modelos e imagem originais.

Jogo:  blender --background --factory-startup --python ferramentas/arvores.py -- godot/modelos/arvores.glb godot/modelos/toras.glb
Fotos: blender --background --factory-startup --python ferramentas/arvores.py -- foto saida.png media,pinheiro[,...] [perto]

Tronco redondo da grossura de uma tora, com a casca em pixels grandes, e copa folhuda: um miolo escuro coberto de ramos, que são
placas recortadas pela imagem. arvores.glb traz Media0 a Media2, Pinheiro0 a Pinheiro2 (três níveis de detalhe) e Toco, em blocos,
com o pé na origem. toras.glb traz Tora0 e Tora1, deitadas ao longo de X, no tamanho real: 2 blocos, como a pedra.
"""
import math
import os
import random
import sys

import bpy
import bmesh
import numpy as np
from mathutils import Matrix, Vector as V

RAIO, COMPRIDA = .32, 2.0
LADO, COLUNAS, LINHAS = 256, 8, 4  # Pixels de um ladrilho, e quantos cabem na imagem.
RAMO, CHEIA, CASCA, OUTROS = 3, 2, 1, 0  # Uma linha para cada coisa, uma coluna para cada espécie.
MIOLOS = ("d0a868", "b88c50")

# folha: (comprimento, meia largura, quantas por ramo, ponta). copa: bolas (centro, raio). tronco: altura e raio no topo.
ESPECIES = {
    "media": dict(verdes=("4a7a2c", "5f9336", "79ab46", "97c25a"), folha=(.31, .074, 15, 1.1), ramo=.9, casca=("463220", "5a4129", "6f5234", "836241", "967350"),
                  tronco=(3.6, .24), galhos=(((0, 0, 1.75), (1.1, -.2, 2.9), .16), ((0, 0, 1.9), (-1.1, .1, 2.9), .16)),
                  copa=(((0, 0, 3.85), 1.35), ((-1.1, -.2, 3.2), .95), ((1.15, -.1, 3.25), .95), ((.1, -1.0, 3.15), .9), ((0, 1.0, 3.3), .95), ((.3, 0, 4.75), .9))),
    "pinheiro": dict(verdes=("24493b", "326350", "42785a", "5d9468"), folha=(.4, .024, 34, 1.6), ramo=.9, casca=("3a2a20", "4b372a", "5d4535", "6e5341", "7d614d"),
                     tronco=(6.2, .1), galhos=(), copa=()),
    "mangueira": dict(verdes=("274f24", "35652c", "467a35", "6a9440"), brota="a8663c", folha=(.46, .046, 15, 1.5), ramo=1.05, casca=("3a332c", "4a4138", "5a5045", "6a5f52", "786d5f"),
                      tronco=(3.4, .27), galhos=(((0, 0, 1.5), (1.4, -.2, 2.9), .2), ((0, 0, 1.6), (-1.4, .1, 2.9), .2)),
                      copa=(((0, 0, 3.9), 1.7), ((-1.45, -.2, 3.2), 1.1), ((1.5, -.1, 3.25), 1.1), ((.1, -1.35, 3.1), 1.05), ((0, 1.35, 3.2), 1.1), ((-.5, 0, 4.9), 1.05), ((.7, .1, 4.8), .95)),
                      fruta="manga", quantas=15),
    "laranjeira": dict(verdes=("24582c", "2f6e35", "3f8540", "5fa04e"), folha=(.28, .068, 16, 1.2), ramo=.8, casca=("55503f", "676150", "797260", "8a836f", "989180"),
                       tronco=(2.6, .22), galhos=(((0, 0, 1.2), (.7, -.2, 2.0), .13), ((0, 0, 1.3), (-.7, .1, 2.0), .13)),
                       copa=(((0, 0, 2.75), 1.38), ((-.55, -.3, 2.4), 1.0), ((.55, -.3, 2.45), 1.0), ((0, .5, 2.5), 1.05), ((0, 0, 3.35), .95)),
                       fruta="laranja", quantas=20),
    "pessegueiro": dict(verdes=("5b8a34", "72a03e", "8db64c", "a9ca62"), folha=(.4, .038, 17, 1.7), ramo=.85, casca=("5a3328", "6d4032", "7f4d3c", "915b47", "a87058"), listras=True,
                        tronco=(1.75, .26), galhos=(((0, 0, 1.45), (1.15, -.15, 2.9), .19), ((0, 0, 1.4), (-1.15, -.1, 2.85), .19), ((0, 0, 1.5), (.1, .9, 3.0), .17), ((0, 0, 1.5), (0, -.5, 3.1), .16)),
                        copa=(((1.25, -.2, 3.15), .85), ((-1.25, -.1, 3.1), .85), ((.1, .95, 3.2), .85), ((0, -.6, 3.4), .85), ((.55, .1, 3.85), .7), ((-.5, .1, 3.85), .72)),
                        fruta="pessego", quantas=16),
    "limoeiro": dict(verdes=("4c8a2e", "62a038", "7db848", "9ccc62"), folha=(.26, .066, 16, 1.4), ramo=.74, casca=("6a5f4c", "7d715c", "90846d", "a2967e", "b0a48c"),
                     tronco=(2.5, .2), galhos=(((0, 0, 1.0), (.8, -.2, 1.9), .13), ((0, 0, 1.2), (-.75, .1, 2.3), .13)),
                     copa=(((0, 0, 2.7), 1.0), ((.85, -.2, 2.1), .75), ((-.8, .1, 2.5), .8), ((.05, -.7, 2.2), .7), ((.1, .75, 2.4), .75), ((.25, 0, 3.4), .65)),
                     fruta="limao", quantas=18),
    "goiabeira": dict(verdes=("4f7547", "628a52", "7a9f62", "97b57c"), nervuras=True, folha=(.33, .092, 12, .9), ramo=.85, casca=("a5764f", "b98a60", "c9a077", "8f9a72", "d8b48c"), manchas=True,
                      tronco=(1.5, .27), galhos=(((0, 0, 1.2), (1.2, -.1, 2.7), .2), ((0, 0, 1.1), (-1.0, .2, 2.9), .2), ((0, 0, 1.25), (.1, -.7, 3.0), .15)),
                      copa=(((1.3, -.1, 2.9), .85), ((-1.05, .2, 3.1), .95), ((.1, -.7, 3.0), .8), ((.15, .6, 3.2), .85), ((.3, 0, 3.6), .8)),
                      fruta="goiaba", quantas=15),
}
ESPECIES["macieira"] = {**ESPECIES["media"], "fruta": "maca", "quantas": 17}
IMAGENS = [e for e in ESPECIES if e != "macieira"]
# Cor de baixo, do meio e de cima; raio; quanto estica na altura; comprimento do cabo.
FRUTAS = {
    "maca": (("8f1016", "c51c1f", "dc2c28"), .14, .95, .09), "manga": (("d93a28", "f09a28", "5f9a3a"), .125, 1.45, .3), "laranja": (("d9700f", "f08a1a", "f79c2c"), .14, 1, .05),
    "pessego": (("f9cf6c", "f6ac58", "d8483f"), .135, .98, .05), "limao": (("dcb91f", "f0d62f", "f3e04a"), .115, 1.28, .06), "goiaba": (("d3dc6a", "b4cb50", "8cb142"), .135, 1.18, .06),
}


def coluna(especie):
    return IMAGENS.index("media" if especie == "macieira" else especie)


def rgb(cor):
    return np.array([int(cor[i:i + 2], 16) / 255 for i in (0, 2, 4)], "f")


# ---- Imagem ----

def desenhar_folha(tela, pe, rumo, comprido, meia, ponta, cor, nervuras):
    """Uma folha pontuda, com a nervura clara, metade na sombra e a ponta mais clara."""
    n = tela.shape[0]
    y, x = np.mgrid[0:n, 0:n] / n
    dx, dy = x - pe[0], y - pe[1]
    t = (dx * math.cos(rumo) + dy * math.sin(rumo)) / comprido
    s = (-dx * math.sin(rumo) + dy * math.cos(rumo)) / meia
    s = s + .35 * (t - .5) ** 2  # Um pouco curva.
    dentro = (t > 0) & (t < 1)
    borda = np.where(dentro, np.sin(np.pi * np.clip(t, 0, 1) ** (.75 if ponta < 1.4 else .6)) ** (.7 * ponta ** .5), 0)
    dentro &= np.abs(s) < borda
    luz = .72 + .38 * t + np.where(s > 0, .07, -.06)
    luz = np.where(np.abs(s) * meia < .006, luz + .16, luz)
    if nervuras:
        luz = np.where((np.mod(t * 7 - np.abs(s) * .9, 1) < .16), luz + .1, luz)
    luz = np.where(np.abs(s) > borda * .86, luz - .08, luz)
    tela[dentro] = np.concatenate([np.clip(cor * luz[dentro][:, None], 0, 1), np.ones((dentro.sum(), 1), "f")], 1)


def pintar():
    imagem = np.zeros((LINHAS * LADO, COLUNAS * LADO, 4), "f")

    def ladrilho(coluna_, linha, pixels):
        vezes = LADO // pixels.shape[0]
        imagem[linha * LADO:(linha + 1) * LADO, coluna_ * LADO:(coluna_ + 1) * LADO] = np.kron(pixels, np.ones((vezes, vezes, 1), "f"))
    for especie in IMAGENS:
        e, sorte, c = ESPECIES[especie], random.Random(7), coluna(especie)
        comprido, meia, quantas, ponta = e["folha"]
        tons = [rgb(v) for v in e["verdes"]]
        ramo = np.zeros((LADO, LADO, 4), "f")
        ramo[..., :3] = tons[1]  # O vazio também é verde: de longe a imagem encolhe e as beiras não escurecem.
        # As folhas nascem ao longo do cabo, em cima, e se abrem para baixo. As de trás são mais escuras.
        for k in range(quantas):
            q = k / (quantas - 1)
            lado = (-1) ** k
            pe = (.5 + lado * .02 + .05 * math.sin(q * 5), comprido + .02 + (.93 - comprido) * q)
            abre = lado * math.radians(sorte.uniform(38, 74)) if k else 0
            cor = tons[min(3, int(1 + 2.6 * q * sorte.uniform(.75, 1.2)))] if k > quantas * .3 else tons[1]
            if e.get("brota") and k in (quantas - 1, quantas - 4):
                cor = rgb(e["brota"])
            tamanho = comprido * sorte.uniform(.86, 1.02) * (1 - .1 * q)
            desenhar_folha(ramo, pe, -math.pi / 2 + abre, tamanho, meia, ponta, cor, e.get("nervuras"))
        ladrilho(c, RAMO, ramo)
        cheia = np.ones((LADO, LADO, 4), "f")
        cheia[..., :3] = tons[0] * .8
        for k in range(70):
            desenhar_folha(cheia, (sorte.uniform(-.1, 1.1), sorte.uniform(.1, 1.3)), -math.pi / 2 + sorte.uniform(-.9, .9), comprido * .75, meia * .8, ponta, tons[0] * sorte.uniform(.8, 1.1) if k < 50 else tons[1], False)
        ladrilho(c, CHEIA, cheia)
        ladrilho(c, CASCA, casca(e, sorte))
    ladrilho(0, OUTROS, miolo(rgb(ESPECIES["media"]["casca"][2])))
    ladrilho(1, OUTROS, np.ones((1, 1, 4), "f"))
    return guardar("arvores", imagem)


def guardar(nome, pixels):
    pronta = bpy.data.images.new(nome, pixels.shape[1], pixels.shape[0], alpha=True)
    pronta.pixels.foreach_set(pixels.astype("f").ravel())
    pronta.pack()
    return pronta


def casca(e, sorte, n=32):
    """Pixels grandes, em riscos de pé. O pessegueiro tem listras deitadas, e a goiabeira descasca em manchas."""
    pronta, tons = np.ones((n, n, 4), "f"), [rgb(c) for c in e["casca"]]
    for x in range(n):
        fundo, y = sorte.random() < .24, 0
        while y < n:
            alto = sorte.randint(3, 9)
            pronta[y:y + alto, x, :3] = tons[sorte.choice((0, 0, 1) if fundo else (1, 2, 2, 3, 3, 4))]
            y += alto
    if e.get("listras"):
        for _ in range(26):
            x, y, comprido = sorte.randrange(n), sorte.randrange(n), sorte.randint(3, 8)
            for k in range(comprido):
                pronta[y, (x + k) % n, :3] = tons[4] if sorte.random() < .8 else tons[3]
    if e.get("manchas"):
        pronta[..., :3] = tons[1]
        for k in range(30):
            cx, cy, rx, ry, cor = sorte.randrange(n), sorte.randrange(n), sorte.uniform(1.5, 4), sorte.uniform(2.5, 7), tons[sorte.choice((0, 2, 2, 3, 4))]
            for y in range(n):
                for x in range(n):
                    dx = min(abs(x - cx), n - abs(x - cx))
                    if (dx / rx) ** 2 + ((y - cy) / ry) ** 2 < 1:
                        pronta[y, x, :3] = cor
    return pronta


def miolo(borda, n=16):
    """A ponta da tora: anéis quadrados."""
    sorte, pronta = random.Random(4), np.ones((n, n, 4), "f")
    for y in range(n):
        for x in range(n):
            anel = int(max(abs(x - 7.5), abs(y - 7.5)))
            pronta[y, x, :3] = borda if math.hypot(x - 7.5, y - 7.5) > 7.2 else rgb(MIOLOS[(anel + (sorte.random() < .08)) % 2])
    return pronta


def material(nome, imagem, perto=False):
    m = bpy.data.materials.new(nome)
    m.use_nodes = True
    nos, liga = m.node_tree.nodes, m.node_tree.links.new
    base = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
    base.inputs["Roughness"].default_value = 1
    foto = nos.new("ShaderNodeTexImage")
    foto.image, foto.interpolation = imagem, "Closest" if perto else "Linear"
    liga(foto.outputs["Color"], base.inputs["Base Color"])
    return m


# ---- Malha ----

class Malha:
    def __init__(self, colunas=COLUNAS, linhas=LINHAS):
        self.pontos, self.faces, self.uvs, self.normais, self.tons, self.grade = [], [], [], [], [], (colunas, linhas)

    def face(self, pontos, uvs, onde, normais, tom=1.0, folga=.006):
        base = len(self.pontos)
        self.pontos += [V(p) for p in pontos]
        self.faces.append(range(base, base + len(pontos)))
        self.uvs += [((onde[0] + folga + u * (1 - 2 * folga)) / self.grade[0], (onde[1] + folga + v * (1 - 2 * folga)) / self.grade[1]) for u, v in uvs]
        self.normais += [V(n).normalized() for n in normais]
        self.tons += list(tom) if isinstance(tom, list) else [tom] * len(pontos)

    def tubo(self, de, ate, raio, fim, lados, onde, cortes=1, pe=0.0, tom=1.0, tampa=None):
        """Tronco, galho ou tora. A imagem da casca dá uma volta inteira e se repete para cima."""
        de, ate = V(de), V(ate)
        giro = (ate - de).to_track_quat("Z", "Y").to_matrix() if (ate - de).xy.length > 1e-4 else Matrix.Identity(3)
        alto, volta = (ate - de).length, math.tau * raio
        zs = {alto * k / cortes for k in range(cortes + 1)} | {volta * k for k in range(int(alto / volta) + 1)} | ({.12, .3} if pe else set())
        zs = [z for i, z in enumerate(sorted(zs)) if not i or z - sorted(zs)[i - 1] > .01]
        largo = lambda z: raio + (fim - raio) * (z / alto) ** 1.4 + pe * math.exp(-z * 6)
        voltas = [V((math.cos(k * math.tau / lados), math.sin(k * math.tau / lados), 0)) for k in range(lados + 1)]
        ponto = lambda p, z: de + giro @ (p * largo(z) + V((0, 0, z)))
        for a, b in zip(zs, zs[1:]):
            v0 = (a / volta + .002) % 1
            v1 = min(1, v0 + (b - a) / volta)
            for k in range(lados):
                p, q = voltas[k], voltas[k + 1]
                sombra = [tom(ponto(p, z).z) if callable(tom) else tom for z in (a, a, b, b)]
                self.face([ponto(p, a), ponto(q, a), ponto(q, b), ponto(p, b)], [(k / lados, v0), ((k + 1) / lados, v0), ((k + 1) / lados, v1), (k / lados, v1)], onde, [giro @ p, giro @ q, giro @ q, giro @ p], sombra, 0)
        for z, lado in ((alto, 1), (0, -1)) if tampa == "dos dois lados" else ((alto, 1),) if tampa else ():
            volta_ = voltas[:-1][::lado]
            self.face([ponto(p, z) for p in volta_], [(.5 + p.x * .5, .5 + p.y * .5) for p in volta_], (0, OUTROS), [giro @ V((0, 0, lado))] * lados)

    def pronta(self, nome, mat):
        malha = bpy.data.meshes.new(nome)
        malha.from_pydata(self.pontos, [], [list(f) for f in self.faces])
        malha.uv_layers.new(name="UV").data.foreach_set("uv", np.array(self.uvs, "f").ravel())
        cor = malha.color_attributes.new("Cor", "FLOAT_COLOR", "CORNER")
        cor.data.foreach_set("color", np.array([(*(t if isinstance(t, tuple) else (t, t, t)), 1) for t in self.tons], "f").ravel())
        malha.materials.append(mat)
        malha.shade_smooth()
        malha.normals_split_custom_set(self.normais)
        o = bpy.data.objects.new(nome, malha)
        bpy.context.scene.collection.objects.link(o)
        return o


def na_bola(quantos, sorte):
    """Rumos espalhados por igual numa esfera."""
    for i in range(quantos):
        z = 1 - 2 * (i + .5) / quantos
        t, k = i * 2.39996 + sorte.uniform(-.3, .3), math.sqrt(1 - z * z)
        yield V((math.cos(t) * k, math.sin(t) * k, z))


def ramo(m, onde, p, n, tamanho, centro, luz, sorte, cai=.3, dobras=1):
    """Uma placa com o desenho de um ramo: nasce em p, encostada na copa, e a ponta se solta para fora e para baixo."""
    rumo = V((n.x, n.y, n.z * .35 - cai * 1.1)) + V([sorte.uniform(-.4, .4) for _ in range(3)])
    rumo = (rumo - n * rumo.dot(n) * .45).normalized()
    lado = rumo.cross(n)
    lado = (lado if lado.length > .05 else rumo.cross(V((1, 0, 0)))).normalized()
    cima = lado.cross(rumo).normalized()
    cima = cima if cima.dot(n) > 0 else -cima
    t = tamanho * sorte.uniform(.88, 1.14)
    pontos = [[p + rumo * t * (k / dobras - .35) + lado * s * t * .5 + cima * (.16 * math.sin(math.pi * k / dobras) if dobras > 1 else .05) * t for s in (-1, 1)] for k in range(dobras + 1)]
    normal = lambda q: (q - centro).normalized() * .85 + n * .3 + V((0, 0, .15))
    tom = sorte.uniform(.88, 1.08)
    for k in range(dobras):
        (a, b), (c, d) = pontos[k], pontos[k + 1]
        v0, v1 = 1 - k / dobras, 1 - (k + 1) / dobras
        m.face([a, b, d, c], [(0, v0), (1, v0), (1, v1), (0, v1)], onde, [normal(q) for q in (a, b, d, c)], [min(1.15, luz(q) * tom) for q in (a, b, d, c)])


def copa_redonda(m, e, c, nivel, sorte):
    bolas = [(V(p), r) for p, r in e["copa"]]
    baixo, alto = min(p.z - r for p, r in bolas), max(p.z + r for p, r in bolas)
    centro = sum((p * r for p, r in bolas), V()) / sum(r for _, r in bolas)
    centro.z = baixo + (alto - baixo) * .35
    luz = lambda q: .6 + .46 * min(1, max(0, (q.z - baixo) / (alto - baixo))) ** .8
    fora = lambda q, quem, k: all(i == quem or (q - p).length > r * k for i, (p, r) in enumerate(bolas))
    for i, (p, r) in enumerate(bolas):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=2 if nivel == 0 else 1, radius=r * (.84 if nivel < 2 else 1.04))
        for f in bm.faces:
            cantos = [p + v.co for v in f.verts]
            if all(any((q - o).length < s * .8 for j, (o, s) in enumerate(bolas) if j != i) for q in cantos):
                continue
            giro = sorte.randrange(3)
            uv = [((.05, .05), (.95, .05), (.5, .95))[(k + giro) % 3] for k in range(3)]
            m.face(cantos, uv, (c, CHEIA), [(q - centro).normalized() * .6 + (q - p).normalized() * .6 for q in cantos], [luz(q) * (.8 if nivel < 2 else 1.25) for q in cantos], .01)
        bm.free()
        if nivel == 2:
            continue
        tamanho = e["ramo"] * (1 if nivel == 0 else 1.45)
        for n in na_bola(int((40 if nivel == 0 else 15) * (r / tamanho) ** 2), sorte):
            q = p + n * r * .9
            if fora(q, i, .86):
                ramo(m, (c, RAMO), q, n, tamanho, centro, luz, sorte, dobras=2 if nivel == 0 else 1)


def copa_de_pinheiro(m, e, c, nivel, sorte):
    baixo, alto, voltas = 1.55, 6.9, (13, 7, 5)[nivel]
    luz = lambda q: .62 + .42 * min(1, max(0, (q.z - baixo) / (alto - baixo)))
    largo = lambda z: 1.62 * (1 - (z - baixo) / (alto - baixo)) ** .9
    centro = V((0, 0, 2.6))
    # O miolo: saias de cone, uma dentro da outra.
    saias, lados = (5, 4, 4)[nivel], (9, 7, 6)[nivel]
    for s in range(saias):
        z0 = baixo + (alto - baixo) * s / saias * .93
        z1, r = min(alto, z0 + (alto - baixo) / saias * 1.7), largo(z0) * (.66 if nivel < 2 else 1.05)
        for k in range(lados):
            a, b = ((k + d + .5 * s) * math.tau / lados for d in (0, 1))
            p, q, topo = V((math.cos(a) * r, math.sin(a) * r, z0)), V((math.cos(b) * r, math.sin(b) * r, z0)), V((0, 0, z1))
            if s == 0:
                p, q = p * .8 + V((0, 0, .42)), q * .8 + V((0, 0, .42))
            meio = V((0, 0, p.z + .15))
            m.face([p, q, topo], [(.05, .95), (.95, .95), (.5, .05)], (c, CHEIA), [p.normalized() + V((0, 0, .1)), q.normalized() + V((0, 0, .1)), (p + q).normalized() + V((0, 0, .5))], [luz(p) * .8, luz(q) * .8, luz(topo) * .95], .01)
            m.face([q, p, meio], [(.05, .95), (.95, .95), (.5, .05)], (c, CHEIA), [(0, 0, -1)] * 3, .42, .01)
    if nivel == 2:
        return
    for i in range(voltas):
        z = baixo + .02 + (alto - .45 - baixo) * i / (voltas - .4)
        r, tamanho = largo(z), e["ramo"] * (1 if nivel == 0 else 1.45) * (1 - .3 * i / voltas)
        n_ramos = max(4, round(math.tau * r / (tamanho * (.62 if nivel == 0 else .62))))
        for k in range(n_ramos):
            t = (k + .5 * (i % 2)) * math.tau / n_ramos + sorte.uniform(-.1, .1)
            d = V((math.cos(t), math.sin(t), 0))
            ramo(m, (c, RAMO), d * r * .66 + V((0, 0, z + .28 * r)), (d + V((0, 0, .75))).normalized(), tamanho, centro, luz, sorte, cai=.35, dobras=2 if nivel == 0 else 1)
    for k in range(3):
        d = V((math.cos(k * 2.1), math.sin(k * 2.1), 0))
        ramo(m, (c, RAMO), V((0, 0, alto - .15)) + d * .06, (d + V((0, 0, .2))).normalized(), .55, centro, luz, sorte, cai=.5)


def cubo_macio(m, meio, medidas, cores, semente, partes=4, macio=2.8, forma=None, fatia=None):
    """Um cubo bem arredondado, com manchas grandes de cor em cada lado: lembra um bloco, mas é liso. cores: de baixo, do meio e de cima."""
    sorte = random.Random(semente)
    cores = [rgb(c) for c in cores]
    # Uma mancha por casa de cada lado do cubo. A beira de uma se mistura com a da outra: lembra o pixel, sem o quadriculado.
    casas = 4
    manchas = {(lado, u, v): sorte.choice((-.17, -.09, 0, 0, 0, .07)) for lado in range(6) for u in range(casas) for v in range(casas)}
    for lado in (0, 3, 4):  # Brilho: algumas casas claras no alto dos lados que o sol pega.
        manchas[lado, 1, 2], manchas[lado, 1, 3], manchas[lado, 2, 3] = .4, .28, .2
    eixos = ((V((1, 0, 0)), V((0, 1, 0))), (V((-1, 0, 0)), V((0, -1, 0))), (V((0, 1, 0)), V((-1, 0, 0))), (V((0, -1, 0)), V((1, 0, 0))), (V((0, 0, 1)), V((1, 0, 0))), (V((0, 0, -1)), V((-1, 0, 0))))

    def ponto(n, u, a, b):
        v = n.cross(u)
        d = n + u * math.tan(a * math.pi / 4) + v * math.tan(b * math.pi / 4)
        p = d / sum(abs(x) ** macio for x in d) ** (1 / macio)
        g = V([math.copysign(abs(x) ** (macio - 1), x) for x in p])
        p = V((p.x * medidas[0], p.y * medidas[1], p.z * medidas[2]))
        return (forma(p) if forma else p), V((g.x / medidas[0], g.y / medidas[1], g.z / medidas[2]))
    def mancha(lado, a, b):
        def casa(x):
            x = min(casas - 1.001, max(0, (x + 1) / 2 * casas - .5))
            i = int(x)
            return i, min(1, max(0, (x - i - .5) * 1.9 + .5))
        (i, p), (k, q) = casa(a), casa(b)
        v = lambda x, y: manchas[lado, x, y]
        # Perto da quina, todas chegam ao mesmo tom: um lado emenda no outro.
        quina = 1 - max(0, max(abs(a), abs(b)) - .7) / .3
        return ((v(i, k) * (1 - p) + v(i + 1, k) * p) * (1 - q) + (v(i, k + 1) * (1 - p) + v(i + 1, k + 1) * p) * q) * quina

    def cor(p, f):
        q = min(1, max(0, .5 + p.z / 2 / medidas[2]))
        c = cores[0] * (1 - q * 2) + cores[1] * q * 2 if q < .5 else cores[1] * (2 - q * 2) + cores[2] * (q * 2 - 1)
        return tuple(float(x) for x in (c * (1 + f) if f < 0 else c + (np.array((1, .93, .88), "f") - c) * f))
    for lado, (n, u) in enumerate(eixos):
        for i in range(partes):
            for k in range(partes):
                cantos = [(-1 + 2 * x / partes, -1 + 2 * y / partes) for x, y in ((i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1))]
                ps, ns = zip(*(ponto(n, u, a, b) for a, b in cantos))
                if fatia and sum(p.y for p in ps) < 0:
                    continue
                m.face([V(meio) + p for p in ps], [(.5, .5)] * 4, (1, OUTROS), ns, [cor(p, mancha(lado, a, b)) for p, (a, b) in zip(ps, cantos)], .2)


def fruta(m, nome, pe, tamanho=1.0, lados=8, cortada=False, cabo_curto=False):
    """Pendurada: o cabo começa em pe."""
    cores, raio, estica, cabo = FRUTAS[nome]
    raio, cabo = raio * tamanho, cabo * tamanho
    cabo = max(raio * .55, min(cabo, raio * .55) if cabo_curto else cabo)
    alto = raio * estica
    meio = V(pe) - V((0, 0, cabo + alto * .85))

    def forma(p):
        q = p.z / alto
        largo = {"maca": 1 + .1 * q, "goiaba": 1 - .16 * q, "manga": 1 - .12 * q, "limao": 1 - .3 * abs(q) ** 3}.get(nome, 1)
        z = p.z
        perto = max(0, 1 - p.xy.length / (raio * .62)) ** 1.5
        if nome == "maca" and q > .5:
            z -= raio * .3 * perto  # A covinha do cabo.
        if nome == "limao" and abs(q) > .5:
            z += math.copysign(raio * .42 * perto, q)
        return V((p.x * largo + (.2 * raio * (1 - q * q) if nome == "manga" else 0), p.y * largo * (.88 if nome == "manga" else 1), z))
    partes = 2 if lados <= 5 else 4 if lados <= 8 else 12
    cubo_macio(m, meio, (raio, raio, alto), cores, 5 + len(nome), partes, 2.5 if nome in ("laranja", "pessego", "limao") else 2.9, forma, cortada)
    marrom, liso = (.36, .21, .1), [(.5, .5)] * 4
    if cortada:
        # Metade aberta: a casca, a polpa e o miolo com sementes, virados para -Y.
        volta = []
        for k in range(28):
            t = k * math.tau / 28
            d = V((math.cos(t), 0, math.sin(t)))
            p = d / (abs(d.x) ** 2.9 + abs(d.z) ** 2.9) ** (1 / 2.9)
            volta.append(forma(V((p.x * raio, 0, p.z * alto))))
        for escala, tom, afasta in ((1, "e9e3a8", 0), (.9, "e8606a", .004), (.52, "f29a94", .008)):
            m.face([meio + V((p.x * escala, -afasta, p.z * escala)) for p in volta], [(.5, .5)] * len(volta), (1, OUTROS), [(0, -1, 0)] * len(volta), tuple(float(x) for x in rgb(tom)), .2)
        for k in range(9):
            c = meio + V((math.cos(k * 2.4) * raio * .34 * math.sqrt(k / 9), -.012, math.sin(k * 2.4) * raio * .42 * math.sqrt(k / 9)))
            m.face([c + V(q) * raio * .06 for q in ((-1, 0, -1), (1, 0, -1), (1, 0, 1), (-1, 0, 1))], liso, (1, OUTROS), [(0, -1, 0)] * 4, (.95, .87, .62), .2)
    # O cabo é grosso e quadrado, e tem uma ou duas folhas lisas.
    grosso, baixo = raio * (.13 if cabo < raio else .09), meio + V((0, 0, alto * .7))
    for k in range(4):
        a, b = (V((math.cos(t), math.sin(t), 0)) * grosso * 1.41 for t in ((k + .5) * math.pi / 2, (k + 1.5) * math.pi / 2))
        m.face([baixo + a, baixo + b, V((*V(pe).xy, pe[2])) + b, V((*V(pe).xy, pe[2])) + a], liso, (1, OUTROS), [a + b] * 4, tuple(x * (1 if k % 2 else .8) for x in marrom), .2)
    m.face([V(pe) + V((x, y, 0)) * grosso for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))], liso, (1, OUTROS), [(0, 0, 1)] * 4, (.5, .31, .16), .2)
    for k in range(0 if nome == "goiaba" else 2 if nome != "manga" else 1):
        t = -.45 + k * 1.2
        d, de = V((math.cos(t), math.sin(t), 0)), V((*V(pe).xy, meio.z + alto + raio * .22))
        l = V((-d.y, d.x, 0))
        pontos = [de, de + d * raio * .5 + l * raio * .24 + V((0, 0, raio * .22)), de + d * raio * 1.1 + V((0, 0, raio * .12)), de + d * raio * .5 - l * raio * .24 + V((0, 0, raio * .22))]
        for ordem, sinal in ((1, 1), (-1, -1)):
            m.face(pontos[::ordem][::-1], liso, (1, OUTROS), [(0, 0, sinal)] * 4, (.3, .56, .17) if k else (.38, .66, .22), .2)


def frutas(m, e, nivel):
    """Na beira da copa, da metade para baixo, longe umas das outras."""
    sorte, bolas, postas = random.Random(9), [(V(p), r) for p, r in e["copa"]], []
    for _ in range(4000):
        if len(postas) == e["quantas"]:
            break
        p, r = sorte.choice(bolas)
        n = V((sorte.gauss(0, 1), sorte.gauss(0, 1), sorte.gauss(-.1, .6))).normalized()
        q = p + n * r * 1.2
        if n.z > .55 or any((q - o).length < s * 1.08 for o, s in bolas) or any((q - o).length < .55 for o in postas):
            continue
        postas.append(q)
        fruta(m, e["fruta"], q + V((0, 0, .12)), 1.15, 8 if nivel == 0 else 5)


def arvore(especie, nivel, mat, carregada=True):
    e, c, sorte, m = ESPECIES[especie], coluna(especie), random.Random(5), Malha()
    alto, fim = e["tronco"]
    claro = min((V(p).z - r for p, r in e["copa"]), default=1.6) + .3
    sombra = lambda z: 1 - .4 * min(1, max(0, (z - claro + .7) / .9))
    m.tubo((0, 0, 0), (0, 0, alto), RAIO, fim, (14, 9, 6)[nivel], (c, CASCA), pe=.09 if nivel < 2 else 0, tom=sombra)
    if nivel < 2:
        for de, ate, raio in e["galhos"]:
            m.tubo(de, ate, raio, raio * .55, (8, 5)[nivel], (c, CASCA), tom=sombra)
    (copa_redonda if e["copa"] else copa_de_pinheiro)(m, e, c, nivel, sorte)
    if carregada and e.get("fruta") and nivel < 2:
        frutas(m, e, nivel)
    return m.pronta(especie.capitalize() + ("Carregada" if carregada and e.get("fruta") else "") + str(nivel), mat)


def toco(mat):
    m = Malha()
    m.tubo((0, 0, 0), (0, 0, .36), RAIO, RAIO, 14, (0, CASCA), pe=.09, tampa=True)
    return m.pronta("Toco", mat)


def imagem_da_tora():
    """Casca e ponta lado a lado, em pixels: as toras não precisam carregar a imagem das folhas."""
    junto = np.ones((32, 64, 4), "f")
    junto[:, :32] = casca(ESPECIES["media"], random.Random(7))
    junto[:, 32:] = np.kron(miolo(rgb(ESPECIES["media"]["casca"][2])), np.ones((2, 2, 1), "f"))
    return guardar("tora", junto)


def tora(k, mat):
    m = Malha(2, 1)
    m.tubo((0, 0, 0), (0, 0, COMPRIDA), RAIO, RAIO, 14, (0, 0), tampa="dos dois lados")
    pontas = 2 * 14
    m.uvs[-pontas:] = [(u + .5, v) for u, v in m.uvs[-pontas:]]
    gira = Matrix.Rotation(math.pi / 2, 3, "Y") @ Matrix.Rotation(k * 2.1, 3, "Z")
    m.pontos = [gira @ (p - V((0, 0, COMPRIDA / 2))) for p in m.pontos]
    m.normais = [gira @ n for n in m.normais]
    return m.pronta(f"Tora{k}", mat)


def salvar(caminho, objetos):
    for o in bpy.data.objects:
        o.select_set(o in objetos)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_animations=False,
                              export_vertex_color="ACTIVE", export_cameras=False, export_lights=False)
    print("ARVORES", os.path.basename(caminho), {o.name: triangulos(o) for o in objetos})


def frutas_em_luz(o):
    """Passa a cor das frutas da cor da tela para a luz que a Godot espera nos vértices. As sombras das folhas, em cinza, já são quantidade de luz."""
    dados = o.data.color_attributes[0].data
    cores = np.empty(len(dados) * 4, "f")
    dados.foreach_get("color", cores)
    cores = cores.reshape(-1, 4)
    pinta = np.ptp(cores[:, :3], axis=1) > .01
    c = cores[pinta, :3]
    cores[pinta, :3] = np.where(c <= .04045, c / 12.92, ((np.maximum(c, 0) + .055) / 1.055) ** 2.4)
    dados.foreach_set("color", cores.ravel())
    return o


def triangulos(o):
    return sum(len(f.vertices) - 2 for f in o.data.polygons)


# ---- Fotos ----

def linear(cor):
    return [c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4 for c in (float(x) for x in rgb(cor))]


def como_no_jogo(m, vazado=False):
    """Na foto, a cor dos vértices escurece a imagem, como no jogo."""
    nos, liga = m.node_tree.nodes, m.node_tree.links.new
    base, foto = next(n for n in nos if n.type == "BSDF_PRINCIPLED"), next(n for n in nos if n.type == "TEX_IMAGE")
    cor, vezes = nos.new("ShaderNodeVertexColor"), nos.new("ShaderNodeMix")
    cor.layer_name, vezes.data_type, vezes.blend_type = "Cor", "RGBA", "MULTIPLY"
    gama = nos.new("ShaderNodeGamma")
    gama.inputs[1].default_value = 2.2
    vezes.inputs[0].default_value = 1
    liga(cor.outputs[0], gama.inputs[0]); liga(gama.outputs[0], vezes.inputs[7]); liga(foto.outputs[0], vezes.inputs[6]); liga(vezes.outputs[2], base.inputs["Base Color"])
    if vazado:
        corte = nos.new("ShaderNodeMath")
        corte.operation, corte.inputs[1].default_value = "GREATER_THAN", .4
        liga(foto.outputs[1], corte.inputs[0]); liga(corte.outputs[0], base.inputs["Alpha"])
    return m


def fotografar(saida, especies, perto):
    cena = bpy.context.scene
    mat, da_tora = como_no_jogo(material("Arvore", pintar()), True), como_no_jogo(material("Tora", imagem_da_tora(), True))
    largo = 4.7
    for i, especie in enumerate(especies):
        x = (i - (len(especies) - 1) / 2) * largo
        o = arvore(especie, 0, mat)
        o.location.x = x
        print("FOTO", especie, triangulos(o))
        nome = ESPECIES[especie].get("fruta")
        if nome:
            m = Malha()
            for k in range(3):
                fruta(m, nome, (0, 0, 0), 2.7, 24, cortada=nome == "goiaba" and k == 2, cabo_curto=True)
                if k == 0:
                    um = len(m.pontos)
                dx = (k - 1) * .95
                for j in range(k * um if k < 2 else 2 * um, len(m.pontos)):
                    m.pontos[j] = m.pontos[j] + V((dx, 0, 0))
            f = m.pronta("Frutas", mat)
            f.location = (x, -2.9, .02 - min(p.z for p in m.pontos))
        else:
            for k in range(3 if especie == "pinheiro" else 2):
                t = tora(k % 2, da_tora)
                t.location, t.rotation_euler.z = (x + (-.35, .1, -.1)[k], -2.0 - .75 * (k % 2), RAIO + (k == 2) * RAIO * 1.7), (.08, -.05, .02)[k]
    if not perto:
        bpy.ops.import_scene.gltf(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), "../godot/modelos/gelmo.glb"))
        for o in list(bpy.context.selected_objects):
            if o.type == "MESH" and (o.parent is None or o.parent.type != "ARMATURE" or o.name.split(".")[0] in ("CorpoLonge", "Machado", "Picareta", "Martelo")):
                print("ESCONDE", o.name, o.parent)
                o.hide_render = True
            if o.type == "ARMATURE":
                o.location, o.rotation_mode, o.rotation_euler = (-largo / 2 if len(especies) % 2 == 0 and len(especies) > 2 else largo / 2 if len(especies) > 2 else 0, -1.6, 0), "XYZ", (0, 0, math.pi)
    estudio()
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    cena.collection.objects.link(camera)
    cena.camera, camera.data.lens = camera, 50
    longe = max(18.5, 6.9 * len(especies) + .5)
    camera.location = (0, -longe, 4.4)
    camera.rotation_euler = (V((0, 0, 2.5 if "pinheiro" not in especies else 3)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    revelar(saida, 1700, 800 if len(especies) > 2 else 1000)


def estudio():
    cena = bpy.context.scene

    def cor_lisa(nome, cor):
        m = bpy.data.materials.new(nome)
        m.use_nodes = True
        next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (*linear(cor), 1)
        next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Roughness"].default_value = 1
        return m
    bpy.ops.mesh.primitive_plane_add(size=120)
    bpy.context.object.data.materials.append(cor_lisa("Chao", "6f8f3a"))
    cena.world = bpy.data.worlds.new("Ceu")
    cena.world.use_nodes = True
    ceu = next(n for n in cena.world.node_tree.nodes if n.type == "BACKGROUND")
    ceu.inputs[0].default_value, ceu.inputs[1].default_value = (*linear("bcd3e6"), 1), .8
    for energia, giro, tom in ((3.4, (48, 8, -38), "ffe6c4"), (.6, (60, 0, 120), "bcd2ff")):
        luz = bpy.data.objects.new("Luz", bpy.data.lights.new("Luz", "SUN"))
        luz.data.energy, luz.data.color, luz.data.angle, luz.rotation_euler = energia, linear(tom), .03, [math.radians(a) for a in giro]
        cena.collection.objects.link(luz)


def revelar(saida, largura, altura):
    cena = bpy.context.scene
    motores = [m.identifier for m in cena.render.bl_rna.properties["engine"].enum_items]
    cena.render.engine = next(m for m in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "CYCLES") if m in motores)
    cena.eevee.taa_render_samples, cena.view_settings.view_transform = 48, "Standard"
    cena.render.resolution_x, cena.render.resolution_y, cena.render.filepath = largura, altura, saida
    bpy.ops.render.render(write_still=True)



if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if args[0] == "foto":
        fotografar(os.path.abspath(args[1]), args[2].split(","), "perto" in args)
    else:
        mat = material("Arvore", pintar())
        salvar(os.path.abspath(args[0]), [frutas_em_luz(arvore(especie, nivel, mat)) for especie in ESPECIES for nivel in range(3)] +
               [arvore(especie, nivel, mat, False) for especie, e in ESPECIES.items() if e.get("fruta") for nivel in range(2)] + [toco(mat)])
        if len(args) > 1:
            da_tora = material("Tora", imagem_da_tora(), True)
            salvar(os.path.abspath(args[1]), [tora(k, da_tora) for k in range(2)])
