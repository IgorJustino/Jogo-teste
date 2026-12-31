"""Trilhos de ferro e de cobre, o carrinho de mina, cada um com 1 bloco, e o que há nas estações. Modelos originais.

blender --background --factory-startup --python ferramentas/trilho.py -- foto saida.png [subida] | video saida.mp4 [quadro] | modelo godot/modelos/trilho.glb | carrinho godot/modelos/carrinho.glb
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
from decoracao import FERRO, MADEIRA, PIXEL as P, enquadrar
from decoracao import blocos as pixels

BITOLA = 8.2 * P  # Do meio do trilho até cada barra.
TOPO = 5 * P  # Onde a roda pisa.
ACO = ("565c64", "656c75", "727a83", "959da6")
ESCURA = ("3a281b", "473222", "543c29", "624732")  # A caixa.
CLARA = ("6b482c", "7c5535", "8c623e", "9c7049")  # A beirada e a barra.
RAIO = 3.6 * P
# Da animação "empurrar" (BARRA_* e PASSOS, em gelmo.py): altura da barra e distância do Gelmo até o meio do carrinho.
BARRA_Z, NO_CARRO = .66, (14.6 + 2.6) * P + .6
VELOCIDADE, PASSADA = 1.4, .68
METAIS = {"ferro": ACO, "cobre": ("a34f29", "b65c33", "c4693c", "df8c5c")}
LEVE = False  # Peças de cinco faces, sem presilhas, para ver de longe.
CORDA = ("5d4c30", "75613f", "8a744c", "a08a5e")
CARGAS = {"pedra": ("4a484a", "615f5f", "7b7874", "98938b"), "ferro": ("3b3a3e", "4c4b4e", "9a5a38", "b9764a"), "cobre": ("414345", "545656", "438a6c", "b56a38")}


def mistura(a_, b, t):
    """Um tom entre duas cores, em hexadecimal."""
    return "".join("%02x" % round(int(a_[i:i + 2], 16) * (1 - t) + int(b[i:i + 2], 16) * t) for i in (0, 2, 4))


def blocos(m, meio, medida, cores, semente=1, giro=0.0):
    """Peça lisa, com as quinas compridas quebradas. A madeira tem veios suaves ao comprido; o metal, um tom só."""
    sorte, gira = random.Random(semente * 7 + round(medida[0] * 10)), Matrix.Rotation(giro, 3, "Z")
    ordem = sorted(range(3), key=lambda e: -medida[e])
    w, u = V((0, 0, 0)), V((0, 0, 0))
    w[ordem[0]] = u[ordem[1]] = 1
    v = w.cross(u)
    longo, a_, b = (medida[e] / 2 * P for e in ordem)
    if LEVE:
        tom, eixos = c.cor(mistura(cores[1], cores[2], .5)), (u * a_, v * b, w * longo)
        for k, s in ((0, 1), (0, -1), (1, 1), (1, -1), (2, 1), (2, -1)):
            n, x, y = eixos[k] * s, eixos[(k + 1) % 3] * s, eixos[(k + 2) % 3]
            if (gira @ n).normalized().z > -.9:
                c.liso(m, [V(meio) + gira @ (n + x * i + y * j) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [gira @ n] * 4, tom)
        return
    q = min(.45 * P, b * .35)
    volta = [(a_, -b + q), (a_, b - q), (a_ - q, b), (-a_ + q, b), (-a_, b - q), (-a_, -b + q), (-a_ + q, -b), (a_ - q, -b)]
    madeira = cores in (MADEIRA, ESCURA, CLARA)
    base = mistura(cores[1], cores[2], sorte.uniform(.1, .9))
    lugar = lambda p, fim: V(meio) + gira @ (u * p[0] + v * p[1] + w * fim)
    for k in range(8):
        p, r_ = V(volta[k]), V(volta[(k + 1) % 8])
        lado = r_ - p
        n = gira @ (u * lado.y - v * lado.x).normalized()
        cortes = [0, 1]
        if madeira and k % 2 == 0 and lado.length > 2 * P:
            quantos = max(2, round(lado.length / P / 1.3))
            cortes = [0] + [(i + sorte.uniform(-.3, .3)) / quantos for i in range(1, quantos)] + [1]
        for i, j in zip(cortes, cortes[1:]):
            tom = mistura(base, cores[sorte.choice((0, 2))], sorte.uniform(0, .38)) if madeira else base
            if k % 2:
                tom = mistura(base, cores[3], .45)
            x, y = p + lado * i, p + lado * j
            c.liso(m, [lugar(x, -longo), lugar(y, -longo), lugar(y, longo), lugar(x, longo)], [n] * 4, c.cor(tom))
    for s in (-1, 1):
        n, ponta = gira @ (w * s), mistura(base, cores[0], .3)
        for t in ((0, 1, 2, 3), (0, 3, 4, 7), (4, 5, 6, 7)):
            ps = [lugar(volta[i], s * longo) for i in t]
            if (ps[1] - ps[0]).cross(ps[2] - ps[0]).dot(n) < 0:
                ps.reverse()
            c.liso(m, ps, [n] * 4, c.cor(ponta))


def no_lugar(m, desde, onde, giro):
    c.girar(m, desde, Matrix.Rotation(giro, 3, "Z"), onde)


def dormente(m, meio, giro, semente):
    """Meia tora rachada: larga, baixa e um pouco torta."""
    sorte = random.Random(semente)
    x, y = meio
    blocos(m, (x, y, 1.25 * P), (6, 28 + sorte.choice((0, 1)), 2.5), MADEIRA, semente, giro + sorte.uniform(-.035, .035))


def presilha(m, meio, giro, cores, semente):
    """A chapa que prende a barra ao dormente, com um prego de cada lado."""
    if LEVE:
        return
    blocos(m, (*meio, 2.9 * P), (4, 6, .8), FERRO, semente, giro)
    for s in (-1, 1):
        d = Matrix.Rotation(giro, 3, "Z") @ V((0, s * 2.3 * P, 3.6 * P))
        blocos(m, (meio[0] + d.x, meio[1] + d.y, d.z), (1.2, 1.2, .8), FERRO[2:] * 2, semente + 1, giro)


def reto(m, metal, onde, giro=0.0, semente=1):
    """Corre no eixo X e preenche um bloco."""
    desde, cores = len(m.pontos), METAIS[metal]
    for k in range(3):
        x = (k - 1) / 3
        dormente(m, (x, 0), 0, semente * 10 + k)
        for s in (-1, 1):
            presilha(m, (x, s * BITOLA), 0, cores, semente + k)
    for s in (-1, 1):
        # Perfil de trilho de verdade: base larga, alma fina e a cabeça onde a roda pisa.
        blocos(m, (0, s * BITOLA, 3.1 * P), (32, 3, .9), cores[:1] * 2 + cores[1:3], semente + 5)
        blocos(m, (0, s * BITOLA, 4.3 * P), (32, 2, 1.6), cores, semente + 6 + s)
    no_lugar(m, desde, onde, giro)


def curva(m, metal, onde, giro=0.0, semente=1):
    """Entra pelo lado -X e sai pelo lado +Y."""
    desde, cores, canto = len(m.pontos), METAIS[metal], V((-.5, .5))
    for k in range(3):
        t = -math.pi / 2 + math.pi / 2 * (k + .5) / 3
        meio = canto + V((math.cos(t), math.sin(t))) * .5
        dormente(m, meio, t + math.pi / 2, semente * 10 + k)
        for s in (-1, 1):
            presilha(m, canto + V((math.cos(t), math.sin(t))) * (.5 + s * BITOLA), t + math.pi / 2, cores, semente + k)
    for s in (-1, 1):
        r, n = .5 + s * BITOLA, (8 if s > 0 else 4) // (2 if LEVE else 1)
        for k in range(n):
            t = -math.pi / 2 + math.pi / 2 * (k + .5) / n
            meio = canto + V((math.cos(t), math.sin(t))) * r
            largo = 2 * (r + 1.2 * P) * math.tan(math.pi / 4 / n) / P
            blocos(m, (*meio, 3.1 * P), (largo, 3, .9), cores[:1] * 2 + cores[1:3], semente + k, t + math.pi / 2)
            blocos(m, (*meio, 4.3 * P), (largo, 2, 1.6), cores, semente + 9 + k, t + math.pi / 2)
    no_lugar(m, desde, onde, giro)


def disco(m, meio, raio, y0, y1, cores, dentro=0.0, lados=16):
    """Roda deitada no eixo Y, vazada até o raio de dentro."""
    x, y, z = meio
    for k in range(lados):
        t0, t1 = (math.tau * (k + j) / lados for j in (0, 1))
        d0, d1 = (V((math.cos(t), 0, math.sin(t))) for t in (t0, t1))
        o = V((x, y, z))
        ya, yb = V((0, y0, 0)), V((0, y1, 0))
        n = (d0 + d1).normalized()
        c.liso(m, [o + d0 * raio + ya, o + d0 * raio + yb, o + d1 * raio + yb, o + d1 * raio + ya], [n] * 4, c.cor(cores[2 + k % 2]))
        if dentro:
            c.liso(m, [o + d1 * dentro + ya, o + d1 * dentro + yb, o + d0 * dentro + yb, o + d0 * dentro + ya], [-n] * 4, c.cor(cores[0]))
        for lado, dy in ((-1, ya), (1, yb)):
            ps = [o + d0 * dentro + dy, o + d0 * raio + dy, o + d1 * raio + dy, o + d1 * dentro + dy]
            c.liso(m, ps if lado < 0 else ps[::-1], [V((0, lado, 0))] * 4, c.cor(cores[1 + (k % 3 == 0)]))


def roda(m, s):
    """Em volta do próprio eixo, para girar. Ferro: aro que pisa no trilho, aba por dentro, quatro raios e o cubo."""
    r, x, y, z = RAIO, 0, s * BITOLA, 0
    disco(m, (x, y, z), r, -1.4 * P, 1.4 * P, ACO, r * .68)
    disco(m, (x, y - s * 1.9 * P, z), r * 1.2, -.5 * P, .5 * P, ACO, r * .68)
    disco(m, (x, y, z), 1.7 * P, -1.7 * P, 1.9 * P, ACO, 0, 8)
    for k in range(2):
        blocos(m, (x, y, z), (5, 1.2, 1.2) if k else (1.2, 1.2, 5), ACO, 3 + k)


def pedrada(m, onde, lado, cores, sorte):
    """Uma pedra de quinas gastas, virada para qualquer lado."""
    desde = len(m.pontos)
    meio = lado / 2 * P
    h.macio(m, (0, 0, 0), (meio, meio * sorte.uniform(.75, 1), meio * sorte.uniform(.65, .9)), cores, sorte.randrange(999), 1 if LEVE else 3, 4.5)
    gira = Matrix.Rotation(sorte.uniform(0, 3), 3, "Z") @ Matrix.Rotation(sorte.uniform(-.5, .5), 3, "X") @ Matrix.Rotation(sorte.uniform(-.5, .5), 3, "Y")
    c.girar(m, desde, gira, onde)


FUNDO, BORDA = 9.6, 24.2  # Alturas da caixa, em pixels.
CX, CY = 14.6, 11.2  # Metade do comprimento e da largura, por fora.
EIXOS = 7.6  # Do meio do carrinho até cada eixo.


def caixa(m, carga=None, semente=1, barra=True, engate=False):
    """Caixa reta e comprida de tábuas escuras, com uma beirada de madeira mais clara, sobre um quadro baixo que esconde as rodas."""
    sorte = random.Random(semente)
    for s in (-1, 1):
        blocos(m, (0, s * 5 * P, 8.4 * P), (2 * CX - 1, 2.6, 2.4), ESCURA, semente + 2 + s)
        for x in (-EIXOS, EIXOS):  # Mancal, onde o eixo entra.
            blocos(m, (x * P, s * 5 * P, 7.2 * P), (3.6, 1.8, 3.2), FERRO, 5)
    for x in (-EIXOS, EIXOS):
        blocos(m, (x * P, 0, TOPO + RAIO), (1.4, 15, 1.4), FERRO, 9)
    blocos(m, (0, 0, (FUNDO + .6) * P), (2 * CX - 2, 2 * CY - 2, 1.2), ESCURA, semente + 6)
    fiadas = 4
    alto = (BORDA - FUNDO) / fiadas
    for k in range(fiadas):
        z = (FUNDO + alto * (k + .5)) * P
        for s in (-1, 1):
            blocos(m, (0, s * (CY - .8) * P, z), (2 * CX, 1.6, alto - .22), ESCURA, semente * 7 + k * 3 + s)
            blocos(m, (s * (CX - .8) * P, 0, z), (1.6, 2 * CY - 3.2, alto - .22), ESCURA, semente * 5 + k * 3 + s)
    meio, tudo = (FUNDO + BORDA) / 2 * P, BORDA - FUNDO
    for s in (-1, 1):  # Forro liso, para a luz não passar nas frestas.
        blocos(m, (0, s * (CY - 1.5) * P, meio), (2 * CX - 3, .6, tudo), ESCURA[:1] * 4, 1)
        blocos(m, (s * (CX - 1.5) * P, 0, meio), (.6, 2 * CY - 3, tudo), ESCURA[:1] * 4, 1)
    for sx in (-1, 1):
        for sy in (-1, 1):  # Cantoneira fina.
            blocos(m, (sx * (CX - .7) * P, sy * (CY + .15) * P, meio), (2.2, .7, tudo), FERRO, 3 + sx)
            blocos(m, (sx * (CX + .15) * P, sy * (CY - .7) * P, meio), (.7, 2.2, tudo), FERRO, 4 + sy)
            for z in (FUNDO + 2, BORDA - 2.6):
                blocos(m, (sx * (CX - .7) * P, sy * (CY + .65) * P, z * P), (.9, .5, .9), FERRO[2:] * 2, 1)
    for s in (-1, 1):
        for x in (-4.6, 4.6):  # Travessas em pé, por fora.
            blocos(m, (x * P, s * (CY + .3) * P, meio), (2, .9, tudo), CLARA, semente + int(x))
        blocos(m, (0, s * (CY - .7) * P, (BORDA + .5) * P), (2 * CX + .8, 2.2, 1.2), CLARA, semente + 11 + s)
        blocos(m, (s * (CX - .7) * P, 0, (BORDA + .5) * P), (2.2, 2 * CY - 3.6, 1.2), CLARA, semente + 14 + s)
    if barra:  # Dois braços de ferro e o travessão que o Gelmo empurra.
        x = CX + 2.6
        for ponta in (-1, 1) if barra == "duas" else (-1,):
            for s in (-1, 1):
                blocos(m, (ponta * (CX + 1.3) * P, s * 7.4 * P, BARRA_Z), (3.4, 1.4, 1.6), FERRO, 8)
            blocos(m, (ponta * x * P, 0, BARRA_Z), (1.7, 22, 1.7), CLARA, 9)
    if engate:
        blocos(m, ((CX + 1.2) * P, 0, 8.4 * P), (3.4, 2.2, 1.4), FERRO, 7)
    if carga:
        monte(m, carga, sorte)


def monte(m, carga, sorte):
    if carga:
        cores = CARGAS[carga]
        blocos(m, (0, 0, (BORDA - 3) * P), (2 * CX - 3.2, 2 * CY - 3.2, 1), cores[:2] * 2, 3)
        colunas, linhas = 6, 5
        lugares = [((i + .5) / colunas * 2 - 1, (k + .5) / linhas * 2 - 1, 0) for i in range(colunas) for k in range(linhas)]
        lugares += [((i + 1) / colunas * 1.7 - .95, (k + 1) / linhas * 1.6 - .95, 2.3) for i in range(colunas - 1) for k in range(linhas - 1)]
        for x, y, camada in lugares:
            x, y = x * (CX - 2) + sorte.uniform(-.8, .8), y * (CY - 2) + sorte.uniform(-.8, .8)
            sobe = camada + 1.6 * (1 - max(abs(x) / CX, abs(y) / CY) ** 2)
            rara = carga != "pedra" and sorte.random() < .34
            i = sorte.choice((2, 3)) if rara else sorte.randrange(2 if carga != "pedra" else 4)
            tom, claro = cores[i], cores[min(i + 1, 3)] if carga == "pedra" else cores[i]
            pedrada(m, (x * P, y * P, (BORDA - 2.6 + sobe) * P), sorte.uniform(4.2, 6), (tom, tom, claro), sorte)


class Carro:
    """Um carrinho ou uma dupla, em peças que andam: a caixa e as rodas."""

    def __init__(self, mat, cargas, semente=1):
        self.partes = []
        for k, carga in enumerate(cargas):
            m = h.nova()
            caixa(m, carga, semente + k * 5, k == 0, k < len(cargas) - 1)
            self.partes.append((m.pronta("Caixa", mat), V((k, 0, 0)), None))
            for x in (-EIXOS * P, EIXOS * P):
                m = h.nova()
                for s in (-1, 1):
                    roda(m, s)
                self.partes.append((m.pronta("Rodas", mat), V((k + x, 0, TOPO + RAIO)), RAIO))

    def por(self, x, y=0.0, z=0.0, sobe=0.0):
        """x: meio do carrinho de trás. sobe: inclinação, em radianos."""
        inclina = Matrix.Rotation(-sobe, 4, "Y")
        for o, onde, raio in self.partes:
            rola = Matrix.Rotation(x / raio, 4, "Y") if raio else Matrix.Identity(4)
            o.matrix_world = Matrix.Translation((x, y, z)) @ inclina @ Matrix.Translation(onde) @ rola


def subida(m, metal, onde, giro=0.0, semente=1):
    """Sobe 1 bloco em 1 bloco, na direção +X. As pontas encostam nos trilhos planos de baixo e de cima."""
    desde, cores, largo = len(m.pontos), METAIS[metal], 32 * math.sqrt(2)
    for k in range(4):
        x = (k + .5) / 4 * math.sqrt(2) - math.sqrt(2) / 2
        dormente(m, (x, 0), 0, semente * 10 + k)
        for s in (-1, 1):
            presilha(m, (x, s * BITOLA), 0, cores, semente + k)
    for s in (-1, 1):
        # Por estar acima do chão, a barra inclinada se desloca para fora: avança um pouco para emendar nas duas pontas.
        for z, medida, tons in ((3.1, (largo, 3, .9), cores[:1] * 2 + cores[1:3]), (4.3, (largo, 2, 1.6), cores)):
            blocos(m, (z * math.tan(math.pi / 8) * P, s * BITOLA, z * P), medida, tons, semente + 5)
    c.girar(m, desde, Matrix.Rotation(-math.pi / 4, 3, "Y"), (0, 0, .5))
    for x, alto in ((.05, .5), (.36, .8)):  # Cavalete: a subida não fica no ar.
        for s in (-1, 1):
            blocos(m, (x, s * BITOLA, alto / 2), (3, 3, alto / P), CLARA, semente + 8 + s)
        blocos(m, (x, 0, alto - .08), (2.4, 24, 2.4), CLARA, semente + 10)
    no_lugar(m, desde, onde, giro)


def terreno(m, x, y, alto, semente):
    """Um bloco de terra com grama em cima, só para mostrar o degrau."""
    for k in range(alto):
        pixels(m, (x, y, k + .5), (32, 32, 32), ("4d301d", "5a3a24", "66432a", "704b30"), semente + k)
    pixels(m, (x, y, alto - .045), (32.3, 32.3, 3), ("4f7a2c", "5b8a32", "68983a", "76a644"), semente + 9)


def filmar(mat, saida, so_um=False):
    """Um Gelmo empurra a dupla, com a câmera ao lado. so_um: só uma foto do meio, para conferir antes de gravar."""
    voltas, quadros = 6, round(6 * PASSADA * 30)
    anda = VELOCIDADE * quadros / 30
    m = h.nova()
    for k in range(17):
        reto(m, "ferro", (k - 7, 0, 0), 0, k + 1)
    m.pronta("Trilhos", mat)
    carro = Carro(mat, ("pedra", "ferro"), 3)
    carro.por(0)
    c.gelmo((-NO_CARRO, 0, 0), -math.pi / 2, "empurrar", 0)
    osso = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    a.estudio()
    enquadrar((1.5, -5.6, 2.3), (.05, 0, .6), 46)
    cena, r = bpy.context.scene, bpy.context.scene.render
    r.fps = 30

    # Tudo o que anda vai preso a um guia; só as rodas giram à parte.
    guia = bpy.data.objects.new("Guia", None)
    cena.collection.objects.link(guia)
    bpy.context.view_layer.update()
    for o in [osso, cena.camera] + [p[0] for p in carro.partes]:
        o.parent = guia
    def em_linha(o, campo, eixo, ate):
        for quadro, valor in ((1, 0), (quadros + 1, ate)):
            getattr(o, campo)[eixo] = valor
            o.keyframe_insert(campo, index=eixo, frame=quadro)
        acao = o.animation_data.action
        for curva_ in acao.layers[0].strips[0].channelbag(o.animation_data.action_slot).fcurves:
            for ponto in curva_.keyframe_points:
                ponto.interpolation = "LINEAR"
    em_linha(guia, "location", 0, anda)
    for o, _, raio in carro.partes:
        if raio:
            o.rotation_mode = "XYZ"
            em_linha(o, "rotation_euler", 1, anda / raio)
    # A animação foi feita a 60 quadros por segundo.
    dados = osso.animation_data
    acao, encaixe, dados.action = dados.action, dados.action_slot, None
    tira = dados.nla_tracks.new().strips.new("empurrar", 1, acao)
    tira.action_slot = encaixe
    tira.scale, tira.repeat = quadros / voltas / (acao.frame_range[1] - acao.frame_range[0]), voltas

    cena.frame_start, cena.frame_end = 1, quadros
    if so_um:
        cena.frame_set(quadros // 2)
        a.revelar(saida, 960, 540)
        return
    motores = [x.identifier for x in r.bl_rna.properties["engine"].enum_items]
    r.engine = next(x for x in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT") if x in motores)
    cena.eevee.taa_render_samples, cena.view_settings.view_transform = 16, "Standard"
    r.resolution_x, r.resolution_y, r.filepath = 960, 540, saida
    if hasattr(r.image_settings, "media_type"):
        r.image_settings.media_type = "VIDEO"
    r.image_settings.file_format = "FFMPEG"
    r.ffmpeg.format, r.ffmpeg.codec, r.ffmpeg.constant_rate_factor = "MPEG4", "H264", "HIGH"
    bpy.ops.render.render(animation=True)


def fotografar(mat, saida, qual):
    m = h.nova()
    if qual == "subida":
        for k in range(3):
            reto(m, "ferro", (-3 + k, 0, 0), 0, k + 1)
        subida(m, "ferro", (0, 0, 0), 0, 4)
        for x in (1, 2):
            reto(m, "ferro", (x, 0, 1), 0, 4 + x)
            for y in (-1, 0, 1):
                terreno(m, x, y, 1, x * 5 + y + 7)
        subida(m, "cobre", (3, 0, 0), math.pi, 7)
        for k in range(2):
            reto(m, "cobre", (4 + k, 0, 0), 0, 8 + k)
        m.pronta("Trilhos", mat)
        Carro(mat, (None,), 3).por(0, 0, .5, math.pi / 4)
        Carro(mat, ("pedra",), 8).por(2.0, 0, 1)
        Carro(mat, ("cobre",), 5).por(4.1)
        c.gelmo((2.0 - NO_CARRO, 0, 1), -math.pi / 2, "empurrar", 10)
        a.estudio()
        enquadrar((2.6, -9.4, 3.6), (.9, 0, .95), 45)
        a.revelar(saida, 1700, 900)
        return
    for metal, y in (("ferro", 1.15), ("cobre", -.85)):
        for k in range(6):
            reto(m, metal, (-2.5 + k, y, 0), 0, k + 1)
        curva(m, metal, (3.5, y, 0), 0, 8)
    m.pronta("Trilhos", mat)
    Carro(mat, ("pedra", "ferro"), 3).por(-.7, 1.15)
    c.gelmo((-.7 - NO_CARRO, 1.15, 0), -math.pi / 2, "empurrar", 6)
    for x, carga, semente in ((-1.2, "cobre", 5), (.5, None, 6), (2.2, "pedra", 9)):
        Carro(mat, (carga,), semente).por(x, -.85)
    a.estudio()
    enquadrar((2.0, -7.4, 4.9), (.3, .15, .35), 48)
    a.revelar(saida, 1700, 950)


def viga(m, de, ate, largo, cores, semente=1):
    """Uma peça reta entre dois pontos do plano XZ, com a mesma largura no Y."""
    de, ate = V(de), V(ate)
    desde, d = len(m.pontos), ate - de
    blocos(m, (0, 0, 0), (d.length / P, *largo), cores, semente)
    c.girar(m, desde, Matrix.Rotation(-math.atan2(d.z, d.x), 3, "Y"), (de + ate) / 2)


def poste(m):
    """Fica entre os dois caixotes da estação."""
    blocos(m, (0, 0, 36 * P), (5, 5, 72), ESCURA, 3)
    for z in (14, 58):
        blocos(m, (0, 0, z * P), (6, 6, 2), FERRO, z)
    blocos(m, (0, 0, 73 * P), (7, 7, 2.4), CLARA, 5)


def braco(m):
    """Guindaste da carga, a partir do alto do poste. No jogo, estica até o trilho."""
    viga(m, (-.42, 0, 0), (1.56, 0, 0), (3.4, 3.4), CLARA, 2)
    viga(m, (.08, 0, -.62), (.8, 0, -.06), (2.4, 2.4), ESCURA, 3)
    blocos(m, (-.42 * 1, 0, -.02), (9, 9, 9), FERRO, 4)
    blocos(m, (1.5, 0, 0), (2.4, 4.6, 4.6), FERRO, 6)


def cacamba(m):
    """Pendurada na ponta do braço."""
    blocos(m, (0, 0, -.2), (.9, .9, 13), CORDA, 1)
    for s in (-1, 1):
        blocos(m, (0, s * 6.2 * P, -.55), (1.6, .8, 12), FERRO, 2)
    blocos(m, (0, 0, -.38), (1.8, 13.4, 1.4), FERRO, 3)
    for s in (-1, 1):
        blocos(m, (s * 6 * P, 0, -.72), (1.4, 12, 9), ESCURA, 5 + s)
        blocos(m, (0, s * 5.4 * P, -.72), (11, 1.4, 9), ESCURA, 8 + s)
    blocos(m, (0, 0, -.84), (12.6, 12.6, 1.2), FERRO, 9)


def esteira(m):
    """Leva a carga do carrinho, em +X, para cima dos caixotes."""
    baixo, alto = V((1.24, 0, .94)), V((-.1, 0, 2.02))
    for s in (-1, 1):
        lado = V((0, s * 8.6 * P, 0))
        viga(m, baixo + lado, alto + lado, (1.8, 5), CLARA, 3 + s)
        blocos(m, (1.04, s * 8.6 * P, .53), (2.4, 2.4, 34), ESCURA, 5 + s)
    blocos(m, (1.04, 0, .4), (1.8, 16, 1.8), ESCURA, 7)
    viga(m, baixo, alto, (15.4, 1.4), CORDA[:1] * 4, 8)
    n = 9
    d = (alto - baixo).normalized()
    for k in range(n):
        meio = baixo.lerp(alto, (k + .5) / n) + V((-d.z, 0, d.x)) * -1.3 * P
        viga(m, meio - d * .7 * P, meio + d * .7 * P, (15, 1.8), CLARA, 20 + k)
    for p in (baixo, alto):
        blocos(m, p, (2.8, 20, 2.8), FERRO, 9)


def exportar_carrinho(saida):
    """O carrinho com o meio no chão, um par de rodas em volta do próprio eixo, os montes de carga e as peças das estações."""
    global LEVE
    mat, prontos = bpy.data.materials.new("Trilho"), []
    def eixo(m):
        for s in (-1, 1):
            roda(m, s)
    for longe in (0, 1):
        LEVE = bool(longe)
        pecas = {"caixa": lambda m: caixa(m, None, 3, "duas"), "rodas": eixo, "poste": poste, "braco": braco, "cacamba": cacamba, "esteira": esteira}
        pecas |= {"carga_" + n: (lambda m, n=n: monte(m, n, random.Random(8))) for n in CARGAS}
        for nome, faz in pecas.items():
            m = h.nova()
            faz(m)
            prontos.append(m.pronta(f"{nome}{longe}", mat))
    a.salvar(saida, prontos)


def exportar(saida):
    """Cada forma em ferro e em cobre: a de perto termina em 0 e a de longe, em 1. O +Y daqui é o -Z da Godot, e a curva de lá liga +X a +Z."""
    global LEVE
    mat, prontos = bpy.data.materials.new("Trilho"), []
    for longe in (0, 1):
        LEVE = bool(longe)
        for metal in METAIS:
            for nome, forma, giro in (("reto", reto, 0), ("curva", curva, math.pi), ("subida", subida, 0)):
                m = h.nova()
                forma(m, metal, (0, 0, 0), giro, 3)
                prontos.append(m.pronta(f"{nome}_{metal}{longe}", mat))
    a.salvar(saida, prontos)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    saida = os.path.abspath(args[1])
    if args[0] == "modelo":
        exportar(saida)
        sys.exit()
    if args[0] == "carrinho":
        exportar_carrinho(saida)
        sys.exit()
    mat = a.como_no_jogo(a.material("Horta", h.pintar(), True), True)
    if args[0] == "video":
        filmar(mat, saida, "quadro" in args)
    else:
        fotografar(mat, saida, args[2] if len(args) > 2 else "")
