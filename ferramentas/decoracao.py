"""Lanternas de ferro e de cobre, e vasos de barro com flores, cogumelos e mudas. Modelos originais; só fotos, por enquanto.

blender --background --factory-startup --python ferramentas/decoracao.py -- foto saida.png lanternas|vasos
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
import horta as h

PIXEL = 1 / 32
FERRO = ("38373a", "4b494c", "636164", "8d8a8c")
COBRE = ("7c3a1e", "a9522a", "cb6f3c", "eb9a62")
BARRO = ("7a3624", "95452d", "ab563a", "c06a49")
PEDRA = ("37303c", "4a4150", "5d5363", "746a7a")
MADEIRA = ("5a3a20", "6f4a2a", "845a35", "9a6c42")
TERRA = ("2e1b10", "3d2516", "4d301d", "5f3d26")


def blocos(m, meio, medida, cores, semente=1, giro=0.0, desenho=None):
    """Caixa reta de pixels. medida: quantos pixels em cada direção. desenho(lado, i, k, largo, alto): a cor de um pixel, ou nada."""
    sorte, r = random.Random(semente), Matrix.Rotation(giro, 3, "Z")
    for lado, (eixo, u) in enumerate(h.LADOS):
        v = eixo.cross(u)
        # Nos quatro lados em pé, k sempre conta de baixo para cima.
        if lado < 4 and abs(v.z) < .5:
            u, v = v, -u
        tam = lambda e: medida[max(range(3), key=lambda x: abs(e[x]))]
        nu, nv, longe = tam(u), tam(v), tam(eixo) / 2
        partes = lambda n: [min(n, x) for x in range(math.ceil(n) + 1)]
        for i, (i0, i1) in enumerate(zip(partes(nu), partes(nu)[1:])):
            for k, (k0, k1) in enumerate(zip(partes(nv), partes(nv)[1:])):
                ps = [V(meio) + r @ ((eixo * longe + u * (x - nu / 2) + v * (y - nv / 2)) * PIXEL) for x, y in ((i0, k0), (i1, k0), (i1, k1), (i0, k1))]
                tinta = desenho(lado, i, k, math.ceil(nu), math.ceil(nv)) if desenho else None
                if tinta is None and cores is MADEIRA:  # O veio corre no comprimento da peça e muda de tom em trechos.
                    fio, longo = (k, i) if nu >= nv else (i, k)
                    q = random.Random(semente * 991 + lado * 97 + fio * 13 + (longo + fio * 5) // 11 * 7).random()
                    tinta = cores[0 if q < .15 else 1 if q < .5 else 2 if q < .86 else 3]
                if tinta is None:
                    claro = lado < 4 and k == math.ceil(nv) - 1 or lado == 4 and (i == 0 or k == math.ceil(nv) - 1)
                    tinta = cores[max(0, min(3, 1 + claro + (sorte.random() > .6) - (sorte.random() > .8) - (lado < 4 and k == 0 and nv > 2)))]
                c.liso(m, ps, [r @ eixo] * 4, c.cor(tinta) if isinstance(tinta, str) else tinta)


# ---- Lanternas ----

LUZES = {"ferro": (FERRO, ("e0701a", "f59a2c", "ffc85a", "fff2c0"), (1, .55, .2)), "cobre": (COBRE, ("1f8f8a", "3cc4b0", "86ecd2", "eafff4"), (.25, 1, .78))}


def elo(m, x, y, z, giro, cores):
    """Um elo de corrente: 3 pixels de largura por 5 de altura, vazado."""
    d = V((math.cos(giro), math.sin(giro), 0)) * PIXEL
    for s in (-1, 1):
        blocos(m, V((x, y, z)) + d * s, (1, 1, 5), cores, 3, giro)
        blocos(m, (x, y, z + s * 2 * PIXEL), (1, 1, 1), cores, 4, giro)


def lanterna(tipo, onde, mat, brilho, elos=0, giro=0.0, energia=22.0):
    """onde: o pé da lanterna. Com elos, a corrente sobe da argola. Devolve a altura em que a corrente termina."""
    cores, chama, luz = LUZES[tipo]
    m, vidro, p = h.nova(), h.nova(), PIXEL
    blocos(m, (0, 0, 1 * p), (12, 12, 2), cores, 1)
    for x in (-1, 1):
        for y in (-1, 1):
            blocos(m, (x * 4.5 * p, y * 4.5 * p, 7 * p), (2, 2, 10), cores, 2 + x + y)
            blocos(m, (x * 5 * p, y * 5 * p, -.5 * p), (2, 2, 1), cores, 3)
    # As travessas finas, em cima e embaixo de cada vidro.
    for z in (2.5, 11.5):
        for s in (-1, 1):
            blocos(m, (0, s * 4.5 * p, z * p), (7, 1, 1), cores, 5)
            blocos(m, (s * 4.5 * p, 0, z * p), (1, 7, 1), cores, 6)
    def fogo(lado, i, k, largo, alto):
        """Mais claro no meio e embaixo, como a luz de um cristal aceso."""
        d = math.hypot((i + .5 - largo / 2) / (largo / 2), (k + .5 - alto * .45) / (alto * .55))
        return chama[3 if d < .42 else 2 if d < .78 else 1 if d < 1.1 else 0]
    blocos(vidro, (0, 0, 7 * p), (8, 8, 10), cores, 1, 0, fogo)
    for z, largo, alto in ((12.75, 12, 1.5), (14.25, 9, 1.5), (15.5, 6, 1), (16.75, 3, 1.5)):
        blocos(m, (0, 0, z * p), (largo, largo, alto), cores, int(z))
    topo = 17.5 * p
    elo(m, 0, 0, topo + 2 * p, 0, cores)
    for k in range(elos):
        elo(m, 0, 0, topo + (5.4 + 3.4 * k) * p, math.pi / 2 * ((k + 1) % 2), cores)
    for malha, material in ((m, mat), (vidro, brilho)):
        o = malha.pronta("Lanterna", material)
        o.location, o.rotation_euler.z = onde, giro
        o.visible_shadow = material is mat
    if energia:
        dado = bpy.data.lights.new("Chama", "POINT")
        dado.energy, dado.color, dado.shadow_soft_size = energia, luz, .1
        o = bpy.data.objects.new("Chama", dado)
        o.location = V(onde) + V((0, 0, 7 * p))
        bpy.context.scene.collection.objects.link(o)
    return onde[2] + topo + (5.4 + 3.4 * (elos - 1) + 2.5) * p


# ---- Vasos ----

def vaso(m, onde, tipo="pequeno", cores=BARRO, semente=1):
    """Devolve a altura da terra. O grande leva uma faixa de losangos claros."""
    x, y, z = onde
    p, sorte = PIXEL, random.Random(semente)
    largo, alto, pescoco, faixa = {"pequeno": (9, 7, 7, False), "medio": (11, 7, 9, False), "grande": (15, 8, 13, True)}[tipo]
    claro = "d99a6c" if cores is BARRO else "9a8fa2"
    def losangos(lado, i, k, n, altura):
        if lado > 3 or not faixa:
            return None
        d = abs((i - n // 2) % 6 - 3) + abs(k - 3.5)
        return claro if 2 < d < 3.2 else "e8c08e" if d < 1 else None
    blocos(m, (x, y, z + .5 * p), (largo - 2, largo - 2, 1), cores, semente)
    blocos(m, (x, y, z + (1 + alto / 2) * p), (largo, largo, alto), cores, semente + 1, 0, losangos)
    blocos(m, (x, y, z + (1.5 + alto) * p), (pescoco, pescoco, 1), cores[:1] * 2 + cores[1:3], semente + 2)
    beira = z + (3 + alto) * p
    for s in (-1, 1):
        blocos(m, (x, y + s * (largo / 2 - .5) * p, beira), (largo + 1, 2, 2), cores, semente + 3)
        blocos(m, (x + s * (largo / 2 - .5) * p, y, beira), (2, largo - 3, 2), cores, semente + 4)
    blocos(m, (x, y, beira - .5 * p), (largo - 2, largo - 2, 2), TERRA, semente + 5)
    for k in range(3):  # Um pouco de musgo na beira.
        i = sorte.randrange(largo) - largo / 2 + .5
        blocos(m, (x + i * p, y - (largo / 2 + .25) * p, beira + sorte.choice((0, .5)) * p), (sorte.choice((1, 2)), 1.2, 1.2), ("3f6a22", "5b8a2e", "5b8a2e", "7dab42"), k)
    return beira + .5 * p


def muda_folhuda(m, x, y, z, tons, s=1.0, fruta=None, comprida=False):
    """Tronquinho torto com folhas grandes: a árvore média, ou uma frutífera."""
    sorte = random.Random(6)
    pontos = [V((x, y, z)), V((x + .012, y, z + .13 * s)), V((x - .008, y, z + .25 * s)), V((x + .004, y, z + .36 * s))]
    for p, q in zip(pontos, pontos[1:]):
        h.m_tubo(m, p, q, .019 * s, c.cor("6f4a2a"), 6)
    for k in range(26):
        q = k / 25
        t, altura = k * 2.4, (.15 + .25 * q) * s
        pe = V((x, y, z + altura))
        petala_tom = tons if k % 3 else (tons[0], tons[2])
        c.petala(m, pe, Matrix.Identity(3), t, (.2 - .07 * q) * s * sorte.uniform(.85, 1.1), (.05 if comprida else .085) * s, .15 + 1.0 * q, -.75 + .9 * q, petala_tom[:2], .5)
    if fruta:
        for t, altura in ((-1.1, .24), (-2.3, .19), (.4, .29)):
            h.macio(m, (x + math.cos(t) * .125 * s, y + math.sin(t) * .125 * s, z + altura * s), (.032 * s,) * 3, fruta, 3, 4)


def muda_de_pinheiro(m, x, y, z, s=1.0):
    h.m_tubo(m, (x, y, z), (x, y, z + .46 * s), .018 * s, c.cor("5a3a20"), 6)
    for k in range(6):
        altura, raio = (.13 + .062 * k) * s, (.165 - .024 * k) * s
        for j in range(9):
            t = j * math.tau / 9 + k * .35
            c.petala(m, (x, y, z + altura), Matrix.Identity(3), t, raio, .062 * s, .05, -.75, (("1f4a30", "35704a"), ("275a3a", "4a8a5c"))[(j + k) % 2], .55)
    for j in range(5):
        c.petala(m, (x, y, z + .46 * s), Matrix.Identity(3), j * math.tau / 5, .08 * s, .035 * s, 1.35, 1.0, ("35704a", "6fae7c"), .45)


# ---- Fotos ----

def de_brilho(forca=1.15):
    """O que acende: a cor do vértice também é a da luz."""
    brilho = a.como_no_jogo(a.material("Brilho", h.pintar(), True))
    base = next(n for n in brilho.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    brilho.node_tree.links.new(base.inputs["Base Color"].links[0].from_socket, base.inputs["Emission Color"])
    base.inputs["Emission Strength"].default_value = forca
    return brilho


def enquadrar(de, alvo, lente):
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    bpy.context.scene.collection.objects.link(camera)
    bpy.context.scene.camera, camera.data.lens, camera.location = camera, lente, V(de)
    camera.rotation_euler = (V(alvo) - V(de)).to_track_quat("-Z", "Y").to_euler()




def fotografar(saida, qual):
    mat = a.como_no_jogo(a.material("Horta", h.pintar(), True), True)
    if qual == "lanternas":
        brilho = de_brilho()
        m = h.nova()
        # Uma mesa de tábuas e um pórtico para pendurar.
        for k in range(5):
            blocos(m, (-.25, -.36 + k * .19, .46), (62, 5.9, 2), MADEIRA, 20 + k)
        for x in (-1.1, .6):
            for y in (-.3, .34):
                blocos(m, (x, y, .215), (3, 3, 13.6), MADEIRA, 7)
        for x in (-1.75, 1.35):
            blocos(m, (x, .75, .95), (5, 5, 61), MADEIRA, 8)
        blocos(m, (-.2, .75, 1.95), (112, 5, 4), MADEIRA, 9)
        m.pronta("Mesa", mat)
        z = .46 + 2 * PIXEL
        lanterna("ferro", (-.62, -.12, z), mat, brilho, 0, .35)
        lanterna("cobre", (.12, -.12, z), mat, brilho, 0, -.3)
        for tipo, x, elos in (("ferro", -1.25, 2), ("cobre", .85, 3)):
            altura = (17.5 + 5.4 + 3.4 * (elos - 1) + 2.5) * PIXEL
            lanterna(tipo, (x, .75, 1.95 - 2 * PIXEL - altura), mat, brilho, elos, .2)
        c.gelmo((2.45, .3, 0), math.pi - .35)
        relva = a.como_no_jogo(a.material("Relva", c.pintar_relva(), True))
        c.jardim(relva, mat, (("lavanda", -2.35, -.1), ("margarida", 1.25, -.75)))
        a.estudio()
        for o in bpy.data.objects:
            if o.type == "LIGHT" and o.data.type == "SUN":
                o.data.energy *= .2
                o.data.color = (.8, .87, 1)
        ceu = next(n for n in bpy.context.scene.world.node_tree.nodes if n.type == "BACKGROUND")
        ceu.inputs[0].default_value, ceu.inputs[1].default_value = (.13, .17, .26, 1), .6
        enquadrar((.15, -6.9, 2.1), (.15, 0, .95), 43)
        a.revelar(saida, 1700, 900)
        return
    m = h.nova()
    for k in range(3):
        blocos(m, (0, .82 + k * .19, .72), (150, 5.9, 2), MADEIRA, 30 + k)
    for x in (-2.2, 0, 2.2):
        blocos(m, (x, 1.0, .345), (5, 14, 22), MADEIRA, 5)
    # Na frente, as mudas e os cogumelos; na prateleira, as flores e um vaso vazio.
    for k, nome in enumerate(list(c.FLORES)[:5]):
        x = -1.95 + k * .78
        terra = vaso(m, (x, 1.0, .72 + PIXEL), "pequeno", BARRO, k * 7 + 1)
        base = len(m.pontos)
        c.FLORES[nome](m, 0, 0, .62 if nome != "girassol" else .58, .4)
        c.girar(m, base, Matrix.Identity(3), (x, 1.0, terra))
    vaso(m, (-1.95 + 5 * .78, 1.0, .72 + PIXEL), "pequeno", BARRO, 50)
    verdes = ("356b24", "6fae3e", "9ccb5a")
    for k in range(6):
        x = (-2.0, -1.15, -.3, .55, 1.25, 1.95)[k]
        if k < 3:
            terra = vaso(m, (x, -.25, 0), "grande", BARRO, 60 + k)
            if k == 1:
                muda_de_pinheiro(m, x, -.25, terra, 1.15)
            else:
                muda_folhuda(m, x, -.25, terra, verdes if k == 0 else ("1f5a2c", "4a9440", "78b452"), 1.12, ("cf6a10", "f08c1e", "ffb347") if k else None)
        else:
            terra = vaso(m, (x, -.25, 0), "medio", PEDRA, 70 + k)
            tipo = list(h.COGUMELOS)[k - 3]
            h.cacho(m, tipo, x, -.25, terra - .02, h.NO_VASO[tipo][1], 0, h.NO_VASO[tipo][0])
    m.pronta("Vasos", mat)
    c.gelmo((3.2, .3, 0), math.pi - .35)
    a.estudio()
    enquadrar((.6, -7.6, 2.6), (.6, 0, .72), 44)
    a.revelar(saida, 1700, 860)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fotografar(os.path.abspath(args[1]), args[2])
