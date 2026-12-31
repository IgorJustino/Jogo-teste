"""Propostas do armazém: bloco de pedra de 2 de comprimento, pedrinhas, estrado, caixote, toras e tábuas.

Fotos: blender --background --factory-startup --python ferramentas/armazem.py -- pasta [pecas|caixote|cena|blocos|quina]
Para o jogo (estrado, caixote, pedra e tora; os recheios saem de recheios.py): o mesmo comando, com godot/modelos/armazem.glb no lugar da pasta.
Uma unidade é um bloco do terreno. Cada peça nasce centrada, com o comprimento em X e o fundo em z = 0.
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
import equipamentos as e
import gelmo as g

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PEDRA = "857f74"  # A mesma cor de base da pedra_talhada, em GerarTexturas.cs.
TABUA, TABUA_GASTA = "b27b45", "cb9759"
ESTRADO, ESTRADO_GASTO = "8f6136", "a97a48"
CAIXOTE, CAIXOTE_GASTO = "7d5430", "98693d"
CASCA, MIOLO, ANEL = "6b4a32", "cfa062", "bb8a50"
FERRO = "8f969e"
ALTO_DO_ESTRADO = .2
ALTO_DO_CAIXOTE = 1.5  # Abaixo da cabeça do Gelmo, que tem 1,7.
TABUAS_DO_CAIXOTE = 5


# ---- Malhas ----

def cortes(meio, passo):
    """Divisões de um eixo, mais finas perto das pontas, onde a quina se gasta."""
    beira = [d for d in (0, .012, .026, .042, .062, .09) if d < meio * .8]
    dentro = max(2, round(2 * (meio - beira[-1]) / passo))
    de = -meio + beira[-1]
    return [-meio + d for d in beira[:-1]] + [de + (-de * 2) * i / dentro for i in range(dentro + 1)] + [meio - d for d in beira[-2::-1]]


def gasto(tamanho, desgaste, semente, passo=.05):
    """Caixa de faces retas com só um fio de beirada lascado. O canto fica no lugar: a silhueta continua quadrada."""
    meio = Vector(tamanho) / 2
    eixos = [cortes(m, passo) for m in meio]
    bm = bmesh.new()
    beirada = bm.verts.layers.float.new("beirada")
    pontos = {}

    def vertice(i, j, k):
        if (i, j, k) not in pontos:
            pontos[i, j, k] = bm.verts.new((eixos[0][i], eixos[1][j], eixos[2][k]))
        return pontos[i, j, k]
    for eixo in range(3):
        a, b = [q for q in range(3) if q != eixo]
        for lado in (0, len(eixos[eixo]) - 1):
            for u in range(len(eixos[a]) - 1):
                for v in range(len(eixos[b]) - 1):
                    quad = []
                    for du, dv in ((0, 0), (1, 0), (1, 1), (0, 1)):
                        lugar = [0, 0, 0]
                        lugar[eixo], lugar[a], lugar[b] = lado, u + du, v + dv
                        quad.append(vertice(*lugar))
                    bm.faces.new(quad)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    def largura(i, j, sinais, ao_longo):
        # Trechos com lascas de tamanhos diferentes, como quem gastou a quina a pancadas.
        chave = semente * 13.7 + i * 31 + j * 57 + sinais[0] * 5.3 + sinais[1] * 9.1
        torto = ao_longo * 3.4 + noise.noise(Vector((ao_longo * 5, chave, 0))) * .7
        trecho = random.Random(int(math.floor(torto)) * 1009 + int(chave * 10)).random()
        return desgaste * (.55 + .75 * trecho ** 2 + .5 * noise.noise(Vector((ao_longo * 9, chave, 4))))
    for v in bm.verts:
        p = v.co.copy()
        falta = [meio[q] - abs(p[q]) for q in range(3)]
        sinal = [1 if p[q] > 0 else -1 for q in range(3)]
        tira = [0, 0, 0]
        perto = 0
        for i, j, k in ((0, 1, 2), (0, 2, 1), (1, 2, 0)):
            w = largura(i, j, (sinal[i], sinal[j]), p[k])
            sobra = w - falta[i] - falta[j]
            perto = max(perto, sobra / desgaste + .12)
            if sobra > 0:
                tira[i], tira[j] = max(tira[i], sobra / 2), max(tira[j], sobra / 2)
        canto = random.Random(semente * 97 + sinal[0] * 3 + sinal[1] * 11 + sinal[2] * 29).uniform(1.1, 2.3) * desgaste - sum(falta)
        if canto > 0:
            tira = [max(t, canto / 3) for t in tira]
            perto = max(perto, canto / desgaste)
        v.co = [p[q] - sinal[q] * tira[q] for q in range(3)]
        # A luz bate na beirada de cima; a de baixo escurece e separa um bloco do outro.
        v[beirada] = min(1, max(0, perto * 4)) * (1 if falta[2] > desgaste or p.z > 0 else -1)
    return bm, beirada


def malha(nome, material, montar):
    """Monta uma peça e devolve só a malha, para repetir na cena sem pesar."""
    p = e.Peca(nome)
    montar(p)
    o = e.objeto(p, material)
    # A luz já fica gravada na malha: assim as cópias da cena não a recalculam.
    modelo = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    modelo.name = nome
    modelo["triangulos"] = p.triangulos()
    bpy.data.objects.remove(o)
    return modelo


def caixa_gasta(nome, material, tamanho, desgaste, semente, cor, clara, passo=.05):
    def montar(p):
        bm, beirada = gasto(tamanho, desgaste, semente, passo)
        claros = [v[beirada] for f in bm.faces for v in f.verts]
        p.por(bm, cor, contraste=.06, vinco=24)
        # A cor muda por vértice, e não por face: o fio claro da beirada não fica serrilhado.
        alvo = g.linear(clara) - g.linear(cor)
        p.cores = [tinta + alvo * quanto if quanto > 0 else tinta * (1 + .5 * quanto) for tinta, quanto in zip(p.cores, claros)]
    return malha(nome, material, montar)


def tora(semente, casca, miolo):
    """Casca sulcada, com a ponta quebrada, e o miolo claro com os anéis de crescimento."""
    raio, meio, n = .45, 1, 72
    sorte = random.Random(semente)
    fase = sorte.uniform(0, 40)

    def bojo(a, x):
        grande = noise.noise(Vector((math.cos(a) * 1.1, math.sin(a) * 1.1, x * .5 + fase)))
        sulco = abs(noise.noise(Vector((math.cos(a) * 4.6, math.sin(a) * 4.6, x * .55 + fase))))
        return raio * (1 + .05 * grande) - .05 * (1 - min(1, sulco * 4.5))

    def por_casca(p):
        bm, passos = bmesh.new(), 34
        aneis = []
        pontas = {}
        for lado in (-1, 1):
            pontas[lado] = [.02 + .085 * max(0, noise.noise(Vector((math.cos(q * math.tau / n) * 3.4, math.sin(q * math.tau / n) * 3.4, lado * 7 + fase)))) * 2 for q in range(n)]
        for k in range(passos + 1):
            anel = []
            for q in range(n):
                a = q * math.tau / n
                x = -meio + pontas[-1][q] + (2 * meio - pontas[-1][q] - pontas[1][q]) * k / passos
                r = bojo(a, x)
                anel.append(bm.verts.new((x, math.cos(a) * r, math.sin(a) * r)))
            aneis.append(anel)
        # A borda da casca tem espessura: volta para dentro nas duas pontas.
        for lado, borda in ((-1, aneis[0]), (1, aneis[-1])):
            dentro = [bm.verts.new((v.co.x + lado * -.01, v.co.y * .87, v.co.z * .87)) for v in borda]
            if lado < 0:
                aneis.insert(0, dentro)
            else:
                aneis.append(dentro)
        for a, b in zip(aneis, aneis[1:]):
            for q in range(n):
                bm.faces.new((a[q], a[(q + 1) % n], b[(q + 1) % n], b[q]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        p.por(bm, lambda f: "8a6040" if abs(f.normal.x) > .7 else CASCA, contraste=.1, vinco=50)

    def por_miolo(p):
        for lado in (-1, 1):
            bm = bmesh.new()
            voltas, aneis = 44, []
            for k in range(voltas + 1):
                q = 1 - k / (voltas + .6)
                x = lado * (meio - .012 + .008 * (1 - q))
                aneis.append([bm.verts.new((x, math.cos(a) * r * q, math.sin(a) * r * q)) for a, r in ((i * math.tau / n, bojo(i * math.tau / n, lado * meio) * .9) for i in range(n))])
            fora = [bm.verts.new((v.co.x - lado * .2, v.co.y, v.co.z)) for v in aneis[0]]
            for a, b in zip([fora] + aneis, aneis):
                for i in range(n):
                    bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
            bm.faces.new(aneis[-1])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            if sum(f.normal.x * lado for f in bm.faces) < 0:
                bmesh.ops.reverse_faces(bm, faces=bm.faces)

            def cor(m):
                a = math.atan2(m.z, m.y)
                r = math.hypot(m.y, m.z) / raio + .035 * noise.noise(Vector((math.cos(a) * 1.4, math.sin(a) * 1.4, fase)))
                anel = max(0, math.cos(r * 7 * math.tau)) ** 2
                return g.linear(MIOLO) + (g.linear(ANEL) - g.linear(MIOLO)) * anel
            tintas = [cor(v.co) for f in bm.faces for v in f.verts]
            comeco = len(p.cores)
            p.por(bm, MIOLO, contraste=.04)
            p.cores[comeco:] = tintas
    return [malha(f"casca{semente}", casca, por_casca), malha(f"miolo{semente}", miolo, por_miolo)]


def cristal(semente):
    """Prisma de seis lados com ponta, deitado em X. Mede cerca de 2 de comprimento."""
    sorte, bm = random.Random(semente), bmesh.new()
    aneis = []
    for x, q in ((-1, .3), (-.8, .42), (.45, .46)):
        aneis.append([bm.verts.new((x + sorte.uniform(-.06, .06), math.cos(i * math.tau / 6) * q, math.sin(i * math.tau / 6) * q)) for i in range(6)])
    ponta = bm.verts.new((1.1, sorte.uniform(-.12, .12), sorte.uniform(-.12, .12)))
    bm.faces.new(aneis[0])
    for a, b in zip(aneis, aneis[1:]):
        for i in range(6):
            bm.faces.new((a[i], a[(i + 1) % 6], b[(i + 1) % 6], b[i]))
    for i in range(6):
        bm.faces.new((aneis[-1][i], aneis[-1][(i + 1) % 6], ponta))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def folha(semente):
    """Folha larga e curva, com a nervura do meio funda. Mede 1 de comprimento."""
    sorte, bm = random.Random(semente), bmesh.new()
    curva, largo = sorte.uniform(.25, .55), sorte.uniform(.17, .24)
    linhas = []
    for i in range(7):
        t = i / 6
        meia = largo * math.sin(math.pi * min(1, t * .93 + .07)) ** .8 + .004
        z = curva * (t - t * t) * 1.6 - .12 * t
        linhas.append([bm.verts.new((t - .5, lado * meia, z + (.35 * meia if lado else 0))) for lado in (-1, 0, 1)])
    for a, b in zip(linhas, linhas[1:]):
        for i in range(2):
            bm.faces.new((a[i], b[i], b[i + 1], a[i + 1]))
    return bm


# ---- Texturas ----

def textura(nome, tipo):
    m = g.criar_material(nome)
    nos, liga = m.node_tree.nodes, m.node_tree.links.new
    base = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
    base.inputs["Roughness"].default_value, base.inputs["Metallic"].default_value = .9, 0
    cor = next(n for n in nos if n.type == "VERTEX_COLOR")
    lugar, de_cada = nos.new("ShaderNodeTexCoord"), nos.new("ShaderNodeObjectInfo")

    def conta(op, a, b):
        n = nos.new("ShaderNodeMath")
        n.operation = op
        for i, v in enumerate((a, b)):
            if hasattr(v, "links"):
                liga(v, n.inputs[i])
            else:
                n.inputs[i].default_value = v
        return n.outputs[0]

    def faixa(v, a, b, x, y):
        n = nos.new("ShaderNodeMapRange")
        for nome_, valor in (("From Min", a), ("From Max", b), ("To Min", x), ("To Max", y)):
            n.inputs[nome_].default_value = valor
        liga(v, n.inputs["Value"])
        return n.outputs["Result"]

    def ruido(escala, detalhe=3, estica=(1, 1, 1), torce=0):
        mapa = nos.new("ShaderNodeMapping")
        mapa.inputs["Scale"].default_value = estica
        liga(lugar.outputs["Object"], mapa.inputs["Vector"])
        n = nos.new("ShaderNodeTexNoise")
        # A quarta dimensão muda o desenho de uma peça para outra.
        n.noise_dimensions = "4D"
        liga(conta("MULTIPLY", de_cada.outputs["Random"], 40), n.inputs["W"])
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value, n.inputs["Distortion"].default_value = escala, detalhe, torce
        liga(mapa.outputs[0], n.inputs["Vector"])
        return n.outputs[0]
    if tipo == "liso":
        base.inputs["Roughness"].default_value = .6
        return m
    if tipo == "pedrinha":
        claro = conta("MULTIPLY", faixa(ruido(1.2, 3), .3, .7, .86, 1.08), faixa(de_cada.outputs["Random"], 0, 1, .82, 1.1))
        alto, forca, funda = ruido(3, 4), .25, .012
    elif tipo == "madeira":
        veio = ruido(2.6, 3, (.28, 2.6, 2.6), .5)
        fio = ruido(9, 4, (.12, 3.2, 3.2), .3)
        # Poucas linhas de veio, desenhadas em curva de nível.
        linha = conta("PINGPONG", conta("MULTIPLY", veio, 9), .5)
        claro = conta("MULTIPLY", conta("MULTIPLY", faixa(linha, 0, .14, .74, 1.03), faixa(fio, .3, .7, .84, 1.1)), faixa(de_cada.outputs["Random"], 0, 1, .86, 1.1))
        alto, forca, funda = conta("ADD", faixa(linha, 0, .14, 0, 1), conta("MULTIPLY", fio, .8)), .5, .012
    elif tipo == "casca":
        sulco = ruido(9, 5, (.2, 1.5, 1.5), .4)
        claro, alto = faixa(sulco, .34, .64, .55, 1.18), faixa(sulco, .34, .62, 0, 1)
        forca, funda = .85, .03
    vezes = nos.new("ShaderNodeMix")
    vezes.data_type, vezes.blend_type = "RGBA", "MULTIPLY"
    vezes.inputs["Factor"].default_value = 1
    liga(cor.outputs["Color"], vezes.inputs[6])
    liga(claro, vezes.inputs[7])
    liga(vezes.outputs[2], base.inputs["Base Color"])
    relevo = nos.new("ShaderNodeBump")
    relevo.inputs["Strength"].default_value, relevo.inputs["Distance"].default_value = forca, funda
    liga(alto, relevo.inputs["Height"])
    liga(relevo.outputs["Normal"], base.inputs["Normal"])
    return m


# ---- Bloco de pedra: caixa reta, com a junta e o fio da quina só na pintura e no relevo ----

POR_BLOCO = 256  # Pixels por bloco.


def macio(v):
    v = np.clip(v, 0, 1)
    return v * v * (3 - 2 * v)


def mancha(sorte, alto, largo, malha, oitavas=3):
    """Ruído suave entre 0 e 1. malha: tamanho da mancha maior, em pixels."""
    soma, peso = np.zeros((alto, largo)), 0
    for k in range(oitavas):
        passo = malha / 2 ** k
        y, x = np.arange(alto)[:, None] / passo, np.arange(largo)[None] / passo
        pontos = sorte.random((int(alto / passo) + 2, int(largo / passo) + 2))
        i, j = y.astype(int), x.astype(int)
        fy, fx = macio(y - i), macio(x - j)
        soma += ((pontos[i, j] * (1 - fx) + pontos[i, j + 1] * fx) * (1 - fy) + (pontos[i + 1, j] * (1 - fx) + pontos[i + 1, j + 1] * fx) * fy) / 2 ** k
        peso += 1 / 2 ** k
    return soma / peso


def desgaste(sorte, alto, largo, malha):
    """Camada fina gasta, de -1 a 0: contorno nítido de um lado, sombra que some do outro. Como Desgaste, em GerarTexturas.cs."""
    d = mancha(sorte, alto, largo, malha, 2) - .52
    firme = macio((mancha(sorte, alto, largo, malha * 2, 1) - .3) / .35)
    return np.where(d > 0, -macio(d / .012) * np.exp(-np.maximum(d, 0) / .09) * firme, 0)


def face_de_pedra(sorte, onde, direita, cima, largo, alto, semente):
    """Cor (sRGB) e normal de uma face. onde: a posição de cada pixel na pedra, em blocos, com o zero no meio dela.
    É a conta do terreno.gdshader: sai da posição, então as faces que dividem uma quina ou um canto combinam."""
    y, x = (np.mgrid[0:alto, 0:largo] + .5) / POR_BLOCO
    comprido, altura = largo / POR_BLOCO, alto / POR_BLOCO
    ate_x, ate_y = np.minimum(x, comprido - x), np.minimum(y, altura - y)
    fora_x, fora_y = np.sign(x - comprido / 2), np.sign(y - altura / 2)
    borda = np.minimum(ate_x, ate_y)
    onda = .6 * np.sin(onde @ (5.3, 6.7, 5.9) + semente * 2.3) + .4 * np.sin(onde @ (13.1, -11.3, 12.7) + semente * 4.1)
    largura = .07 + .018 * onda
    chanfro = 1 - macio((borda - largura + .006) / .012)
    # Um tamanho de lasca para cada um dos 8 cantos.
    lascas = np.random.default_rng(semente + 100).random(8)
    lascas = np.where(lascas < .6, .1, .13 + (lascas - .6) * .3)
    canto = onde + (fora_x * ate_x)[..., None] * direita + (fora_y * ate_y)[..., None] * cima
    corte = lascas[(canto > 0) @ (1, 2, 4)] + .018 * onda
    lasca = 1 - macio((ate_x + ate_y - corte + .006) / .012)
    sombra = 1 - macio((borda - .012) / .018)
    fio = np.maximum(0, 1 - np.abs(borda - largura) / .013) * (1 - lasca)
    nuvem = mancha(sorte, alto, largo, POR_BLOCO * .6, 2)
    nuvem = (nuvem - nuvem.min()) / (nuvem.max() - nuvem.min()) * 2 - 1
    gasto = .1 * desgaste(sorte, alto, largo, POR_BLOCO * .57) + .07 * desgaste(sorte, alto, largo, POR_BLOCO * .36)
    tom = (1 - .08 * sombra + .05 * fio) * (1 - .14 * lasca) * (1 + .04 * nuvem) * (1 + gasto - gasto.mean())
    pedra = np.array([int(PEDRA[i:i + 2], 16) / 255 for i in (0, 2, 4)])

    # Chanfro só no relevo, a 45 graus; na lasca, o plano pende igual para as três faces do canto.
    de_lado = ate_x < ate_y
    normal = np.dstack((np.where(de_lado, fora_x, 0) * chanfro * (1 - lasca) + fora_x * lasca,
                        np.where(de_lado, 0, fora_y) * chanfro * (1 - lasca) + fora_y * lasca, np.ones_like(x)))
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    return np.clip(pedra * tom[..., None], 0, 1), normal * .5 + .5


def bloco_de_pedra(semente):
    """Caixa de 12 triângulos com a própria folha de textura: quatro faces longas e, em cima delas, as duas pontas."""
    n, sorte = POR_BLOCO, np.random.default_rng(semente)
    folhas = np.ones((5 * n, 2 * n, 4), np.float32), np.ones((5 * n, 2 * n, 4), np.float32)
    lugares = [(0, 0, 2), (0, 1, 2), (0, 2, 2), (0, 3, 2), (0, 4, 1), (1, 4, 1)]
    meio = Vector((2, 1, 1)) / 2
    X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
    pontos, faces, uvs = [], [], []
    for (ao_longo, acima), (u, v, comprido) in zip(((X, Z), (-X, Z), (X, Y), (X, -Y), (Y, Z), (-Y, Z)), lugares):
        fora = ao_longo.cross(acima)
        y, x = (np.mgrid[0:n, 0:comprido * n] + .5) / n
        direita, cima = np.array(ao_longo), np.array(acima)
        onde = (x - comprido / 2)[..., None] * direita + (y - .5)[..., None] * cima + np.array(fora) * abs(fora.dot(meio))
        for folha, imagem in zip(folhas, face_de_pedra(sorte, onde, direita, cima, comprido * n, n, semente)):
            folha[v * n:(v + 1) * n, u * n:(u + comprido) * n, :3] = imagem
        faces.append([len(pontos) + i for i in range(4)])
        for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            ponto = ao_longo * a + acima * b + fora
            pontos.append([ponto[i] * meio[i] for i in range(3)])
            uvs.append(((u + comprido * (a + 1) / 2) / 2, (v + (b + 1) / 2) / 5))
    dado = bpy.data.meshes.new(f"bloco{semente}")
    dado.from_pydata(pontos, [], faces)
    camada = dado.uv_layers.new(name="UV")
    for i, uv in enumerate(uvs):
        camada.data[i].uv = uv
    dado["triangulos"] = 12

    m = bpy.data.materials.new(f"Pedra{semente}")
    m.use_nodes = True
    nos, liga = m.node_tree.nodes, m.node_tree.links.new
    pele = next(q for q in nos if q.type == "BSDF_PRINCIPLED")
    pele.inputs["Roughness"].default_value, pele.inputs["Specular IOR Level"].default_value = .9, .1
    for folha, nome in zip(folhas, ("cor", "relevo")):
        imagem = bpy.data.images.new(f"bloco{semente}-{nome}", 2 * n, 5 * n)
        if nome == "relevo":
            imagem.colorspace_settings.name = "Non-Color"
        imagem.pixels.foreach_set(folha.ravel())
        imagem.update()
        no = nos.new("ShaderNodeTexImage")
        no.image, no.extension = imagem, "EXTEND"
        if nome == "cor":
            liga(no.outputs["Color"], pele.inputs["Base Color"])
        else:
            relevo = nos.new("ShaderNodeNormalMap")
            relevo.uv_map = "UV"
            liga(no.outputs["Color"], relevo.inputs["Color"])
            liga(relevo.outputs["Normal"], pele.inputs["Normal"])
    dado.materials.append(m)
    return dado


# ---- Conjuntos ----

class Armazem:
    def __init__(self):
        pedrinha, madeira, casca, liso = (textura(t, t) for t in ("pedrinha", "madeira", "casca", "liso"))
        self.sorte = random.Random(8)
        # Um fio de folga entre vizinhos deixa a junta aparecer.
        self.blocos = [bloco_de_pedra(k + 3) for k in range(4)]
        self.tabuas = [caixa_gasta(f"tabua{k}", madeira, (1.98, .97, .215), .018, k + 20, TABUA, TABUA_GASTA) for k in range(4)]
        self.ripas = [caixa_gasta(f"ripa{k}", madeira, (1.985, .322, .1), .014, k + 40, ESTRADO, ESTRADO_GASTO, .07) for k in range(4)]
        self.vigas = [caixa_gasta("viga", madeira, (1.93, .2, .1), .018, 60, "6a4527", "8a6038", .09)]
        self.laterais = [caixa_gasta(f"lateral{k}", madeira, (1.9, .07, .3), .012, k + 70, CAIXOTE, CAIXOTE_GASTO, .07) for k in range(3)]
        self.postes = [caixa_gasta(f"poste{k}", madeira, (ALTO_DO_CAIXOTE - .07, .15, .15), .014, k + 80, "6a4527", CAIXOTE_GASTO, .07) for k in range(2)]
        self.bordas = [caixa_gasta(f"borda{k}", madeira, (1.99, .17, .07), .013, k + 90, ESTRADO, ESTRADO_GASTO, .07) for k in range(2)]
        self.pedrinhas = [malha(f"pedrinha{k}", pedrinha, lambda p, k=k: p.por(g.pedra((0, 0, 0), (1, .84, .76), k + 5, 3, 13, (.62, .86)), PEDRA, contraste=.12, vinco=14)) for k in range(7)]
        self.prego = malha("prego", liso, lambda p: p.por(g.bola((0, 0, 0), .027, 2), FERRO))
        self.ferros = [malha(f"ferro{k}", pedrinha, lambda p, k=k: p.por(g.pedra((0, 0, 0), (1, .84, .76), k + 25, 3, 13, (.62, .86)), "a8623c" if k % 3 == 0 else "5f5c5c", contraste=.12, vinco=14)) for k in range(6)]
        aceso = textura("aceso", "liso")
        pele = next(n for n in aceso.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        pele.inputs["Emission Color"].default_value, pele.inputs["Emission Strength"].default_value = (*g.linear("ff8a1f"), 1), .35
        pele.inputs["Roughness"].default_value = .3
        self.cristais = [malha(f"cristal{k}", aceso, lambda p, k=k: p.por(cristal(k), ("ff9a2e", "ffb84f", "f57f1a")[k % 3], contraste=.12, vinco=5)) for k in range(6)]
        self.folhas = [malha(f"folha{k}", liso, lambda p, k=k: p.por(folha(k), ("4f8a2f", "5f9c38", "437a2b", "6fa842")[k % 4], contraste=.1, vinco=60)) for k in range(8)]
        self.fundo = {"folha": malha("fundo_folha", liso, lambda p: p.por(g.caixa((0, 0, 0), (1.84, 1.84, .02)), "2f5a20"))}
        self.breu = malha("breu", liso, lambda p: p.por(g.caixa((0, 0, 0), (1.84, 1.84, .02)), "57534c"))
        self.toras = [tora(k, casca, liso) for k in (2, 5, 9)]
        self.feitos = []

    def por(self, modelo, onde, giro=0, tomba=None):
        """Coloca uma cópia. giro em graus em volta do eixo vertical."""
        m = self.base @ Matrix.Translation(onde) @ Matrix.Rotation(math.radians(giro), 4, "Z") @ (tomba or Matrix.Identity(4))
        for dado in modelo if isinstance(modelo, list) else [modelo]:
            o = bpy.data.objects.new(dado.name, dado)
            o.matrix_world = m
            bpy.context.collection.objects.link(o)
            self.feitos.append(o)

    def em(self, x=0, y=0, z=0, giro=0):
        self.base = Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(giro), 4, "Z")
        return self

    def limpar(self):
        for o in self.feitos:
            bpy.data.objects.remove(o)
        self.feitos = []

    def bloco(self, x=0, y=0, z=0, giro=0):
        # Virar 180 graus também muda a cara do bloco.
        self.por(self.sorte.choice(self.blocos), (x, y, z + .5), giro + self.sorte.choice((0, 180)))

    def quatro_blocos(self, z=0):
        """Cada camada cruza a de baixo."""
        for d in (-.5, .5):
            self.bloco(0, d, z)
            self.bloco(d, 0, z + 1, 90)

    def estrado(self):
        for x in (-.8, 0, .8):
            self.por(self.vigas[0], (x, 0, .05), 90)
        for k in range(6):
            y = -5 / 6 + k / 3
            self.por(self.sorte.choice(self.ripas), (self.sorte.uniform(-.006, .006), y, .15), self.sorte.choice((0, 180)))
            for x in (-.8, .8):
                for d in (-.08, .08):
                    self.por(self.prego, (x, y + d, .2), 0, Matrix.Diagonal((1, 1, .55, 1)))

    def solto(self, material, x, y, z, raio):
        """Um pedaço do que o caixote guarda, largado de qualquer jeito."""
        sorte = self.sorte
        if material == "folha":
            # Folhas deitadas, caindo do meio do monte para fora.
            fora = math.degrees(math.atan2(y, x)) + sorte.uniform(-70, 70)
            tomba = Matrix.Rotation(sorte.uniform(-.1, .5), 4, "Y") @ Matrix.Rotation(sorte.uniform(-.5, .5), 4, "X")
            self.por(sorte.choice(self.folhas), (x * .8, y * .8, z + sorte.uniform(.02, .12)), fora, tomba @ Matrix.Scale(raio * 4.6, 4))
        elif material == "cristal":
            tomba = Matrix.Rotation(-sorte.uniform(.2, 1.4), 4, "Y") @ Matrix.Rotation(sorte.uniform(0, 6.3), 4, "X")
            self.por(sorte.choice(self.cristais), (x, y, z), sorte.uniform(0, 360), tomba @ Matrix.Scale(raio * 1.25, 4))
        else:
            self.pedrinha(x, y, z, raio, self.ferros if material == "ferro" else None)

    def pedrinha(self, x, y, z, raio, quais=None):
        gira = Matrix.Rotation(self.sorte.uniform(0, 6.3), 4, "X") @ Matrix.Rotation(self.sorte.uniform(0, 6.3), 4, "Y")
        self.por(self.sorte.choice(quais or self.pedrinhas), (x, y, z), self.sorte.uniform(0, 360), gira @ Matrix.Scale(raio, 4))

    def caixote(self, cheio, material="pedra"):
        """cheio: de 0 a 1."""
        z, passo = ALTO_DO_ESTRADO, (ALTO_DO_CAIXOTE - .08) / TABUAS_DO_CAIXOTE
        em_pe = Matrix.Rotation(math.pi / 2, 4, "Y")
        for x in (-.9, .9):
            for y in (-.9, .9):
                self.por(self.sorte.choice(self.postes), (x, y, z + (ALTO_DO_CAIXOTE - .07) / 2), 0, em_pe)
        for lado in range(4):
            a = lado * 90
            fora = Matrix.Rotation(math.radians(a), 3, "Z")
            for k in range(TABUAS_DO_CAIXOTE):
                self.por(self.sorte.choice(self.laterais), fora @ Vector((0, -.935, z + (k + .5) * passo)), a, Matrix.Scale(passo / .31, 4, (0, 0, 1)))
                for x in (-.86, .86):
                    self.por(self.prego, fora @ Vector((x, -.972, z + (k + .5) * passo)), a, Matrix.Diagonal((1, .55, 1, 1)))
            self.por(self.bordas[lado % 2], fora @ Vector((0, -.91, z + ALTO_DO_CAIXOTE - .037 + (.004 if lado % 2 else 0))), a)
        for k in range(6):
            self.por(self.sorte.choice(self.ripas), (0, -.8 + k * .32, z + .03), 0, Matrix.Scale(.93, 4))
        if not cheio:
            return
        nivel = z + .1 + cheio * (ALTO_DO_CAIXOTE - .2)
        self.por(self.fundo.get(material, self.breu), (0, 0, nivel - .2))
        for baixo, aperto in ((.12, .62), (0, .72)):
            postas = []
            for tentativa in range(6000):
                raio = self.sorte.uniform(.095, .15)
                x, y = self.sorte.uniform(-.9 + raio, .9 - raio), self.sorte.uniform(-.9 + raio, .9 - raio)
                if all(math.hypot(x - a, y - b) > (raio + r) * aperto for a, b, r in postas):
                    postas.append((x, y, raio))
                    # Monte: mais alto no meio.
                    self.solto(material, x, y, nivel - .07 - baixo + .2 * cheio * (1 - x * x) * (1 - y * y) + self.sorte.uniform(-.03, .03), raio)

    def monte(self):
        """Pedrinhas soltas no chão."""
        for andar, (quantas, largo) in enumerate(((34, .74), (18, .5), (7, .25))):
            postas = []
            for tentativa in range(3000):
                if len(postas) == quantas:
                    break
                raio = self.sorte.uniform(.12, .18)
                a, d = self.sorte.uniform(0, math.tau), largo * math.sqrt(self.sorte.random())
                x, y = math.cos(a) * d, math.sin(a) * d
                if all(math.hypot(x - i, y - j) > (raio + r) * .7 for i, j, r in postas):
                    postas.append((x, y, raio))
                    self.pedrinha(x, y, .1 + andar * .17, raio)

    def tora(self, x=0, y=0, z=0, giro=0, em_pe=False):
        rola = Matrix.Rotation(self.sorte.uniform(0, 6.3), 4, "X")
        if em_pe:
            self.por(self.sorte.choice(self.toras), (x, y, z + 1), giro, Matrix.Rotation(-math.pi / 2, 4, "Y") @ rola)
        else:
            self.por(self.sorte.choice(self.toras), (x, y, z + .44), giro, rola)

    def pilha_de_toras(self, z=0):
        for d in (-.47, .47):
            self.tora(0, d, z)
            self.tora(d, 0, z + .86, 90)

    def pilha_de_tabuas(self, z=0, camadas=6):
        for k in range(camadas):
            for d in (-.5, .5):
                torto = self.sorte.uniform(-.025, .025)
                deita = k % 2
                self.por(self.sorte.choice(self.tabuas), (d if deita else torto, torto if deita else d, z + .11 + k * .222), 90 * deita + self.sorte.uniform(-.7, .7) + self.sorte.choice((0, 180)))


# ---- Versões leves, para o jogo ----

def assar(leve, cheios, tamanho, folga, margem=.006):
    """Passa cor, sombra das frestas e relevo das peças cheias para as imagens da leve."""
    cena = bpy.context.scene
    e.ativar(leve)
    while leve.data.uv_layers:
        leve.data.uv_layers.remove(leve.data.uv_layers[0])
    leve.data.uv_layers.new(name="UV")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=margem)
    bpy.ops.object.mode_set(mode="OBJECT")
    m = bpy.data.materials.new(leve.name)
    m.use_nodes = True
    nos, liga = m.node_tree.nodes, m.node_tree.links.new
    alvo = nos.new("ShaderNodeTexImage")
    nos.active = alvo
    leve.data.materials.clear()
    leve.data.materials.append(m)
    for f in leve.data.polygons:
        f.material_index = 0
    for o in bpy.data.objects:
        o.hide_render = o != leve and o not in cheios
        o.select_set(o == leve or o in cheios)
    cena.render.engine = "CYCLES"
    cena.cycles.samples, cena.cycles.device = 8, "CPU"
    imagens = {}
    for nome, tipo in (("cor", "DIFFUSE"), ("sombra", "AO"), ("relevo", "NORMAL")):
        imagem = imagens[nome] = bpy.data.images.new(f"{leve.name.lower()}-{nome}", tamanho, tamanho)
        if nome != "cor":
            imagem.colorspace_settings.name = "Non-Color"
        alvo.image = imagem
        extra = {"pass_filter": {"COLOR"}} if tipo == "DIFFUSE" else {}
        bpy.ops.object.bake(type=tipo, margin=8, use_selected_to_active=True, cage_extrusion=folga, max_ray_distance=folga * 3, **extra)
    cor, sombra = (np.array(imagens[n].pixels[:], np.float32).reshape(-1, 4) for n in ("cor", "sombra"))
    cor[:, :3] *= .45 + .55 * sombra[:, :3]
    cor[:, 3] = 1
    imagens["cor"].pixels.foreach_set(cor.ravel())
    imagens["cor"].update()
    nos.remove(alvo)
    pele = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
    pele.inputs["Roughness"].default_value = .9
    normal = nos.new("ShaderNodeNormalMap")
    liga(normal.outputs["Normal"], pele.inputs["Normal"])
    for nome, entrada in (("cor", pele.inputs["Base Color"]), ("relevo", normal.inputs["Color"])):
        no = nos.new("ShaderNodeTexImage")
        no.image = imagens[nome]
        liga(no.outputs["Color"], entrada)


def exportar(caminho):
    global POR_BLOCO
    bpy.ops.wm.read_factory_settings(use_empty=True)
    POR_BLOCO = 128
    a = Armazem()
    prontos = []
    for k in (0, 1):
        o = bpy.data.objects.new(f"Pedra{k}", a.blocos[k])
        bpy.context.collection.objects.link(o)
        prontos.append(o)

    # Estrado: cada tábua e cada viga vira uma caixa simples; o desgaste e os pregos ficam nas imagens.
    a.em().estrado()
    bm = bmesh.new()
    for o in a.feitos:
        if o.data.name.startswith(("ripa", "viga")):
            caixa = bmesh.ops.create_cube(bm, size=1)["verts"]
            bmesh.ops.transform(bm, matrix=o.matrix_world @ Matrix.Diagonal((*(d * .995 for d in o.dimensions), 1)), verts=caixa)
    dado = bpy.data.meshes.new("Estrado")
    bm.to_mesh(dado)
    leve = bpy.data.objects.new("Estrado", dado)
    bpy.context.collection.objects.link(leve)
    bpy.context.view_layer.update()
    assar(leve, list(a.feitos), 1024, .03)
    prontos.append(leve)
    a.limpar()

    for k in (0, 1):
        a.em().por(a.toras[k], (0, 0, 0))
        bpy.context.view_layer.update()
        junta = bmesh.new()
        for o in a.feitos:
            junta.from_mesh(o.data)
        dado = bpy.data.meshes.new("inteira")
        junta.to_mesh(dado)
        dado.shade_smooth()
        inteira = bpy.data.objects.new("inteira", dado)
        bpy.context.collection.objects.link(inteira)
        leve = e.reduzir(inteira, 420, f"Tora{k}")
        bpy.data.objects.remove(inteira)
        leve.data.set_sharp_from_angle(angle=math.radians(50))
        assar(leve, list(a.feitos), 512, .03)
        prontos.append(leve)
        a.limpar()

    # Caixote: cada parede é uma tábua só; as frestas e os pregos ficam nas imagens.
    a.em(z=-ALTO_DO_ESTRADO).caixote(0)
    bpy.context.view_layer.update()
    bm = bmesh.new()

    def peca_reta(onde, tamanho, giro=0):
        cantos = bmesh.ops.create_cube(bm, size=1)["verts"]
        bmesh.ops.transform(bm, matrix=Matrix.Rotation(math.radians(giro), 4, "Z") @ Matrix.Translation(onde) @ Matrix.Diagonal((*tamanho, 1)), verts=cantos)
    peca_reta((0, 0, .03), (1.84, 1.8, .09))
    for lado in range(4):
        peca_reta((0, -.935, ALTO_DO_CAIXOTE / 2 - .035), (1.72, .068, ALTO_DO_CAIXOTE - .08), lado * 90)
        peca_reta((-.9, -.9, ALTO_DO_CAIXOTE / 2 - .035), (.149, .149, ALTO_DO_CAIXOTE - .07), lado * 90)
        peca_reta((0, -.91, ALTO_DO_CAIXOTE - .037 + (.004 if lado % 2 else 0)), (1.985, .168, .069), lado * 90)
    dado = bpy.data.meshes.new("Caixote")
    bm.to_mesh(dado)
    leve = bpy.data.objects.new("Caixote", dado)
    bpy.context.collection.objects.link(leve)
    bpy.context.view_layer.update()
    assar(leve, list(a.feitos), 1024, .03)
    prontos.append(leve)
    a.limpar()

    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in prontos:
        o.hide_render = False
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_apply=True, export_animations=False,
                              export_tangents=True, export_vertex_color="NONE", export_cameras=False, export_lights=False)
    print("ARMAZEM", {o.name: sum(len(f.vertices) - 2 for f in o.data.polygons) for o in prontos})


# ---- Fotos ----

def chao(cena):
    """Grama e terra do próprio jogo, uma imagem por bloco."""
    def plano(nome, arquivo, x0, y0, x1, y1, z):
        m = bpy.data.materials.new(nome)
        m.use_nodes = True
        nos, liga = m.node_tree.nodes, m.node_tree.links.new
        imagem = nos.new("ShaderNodeTexImage")
        imagem.image = bpy.data.images.load(os.path.join(RAIZ, "mods", "base", "texturas", arquivo))
        lugar = nos.new("ShaderNodeTexCoord")
        liga(lugar.outputs["Object"], imagem.inputs["Vector"])
        pele = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
        liga(imagem.outputs["Color"], pele.inputs["Base Color"])
        pele.inputs["Roughness"].default_value = 1
        dado = bpy.data.meshes.new(nome)
        dado.from_pydata([(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)], [], [(0, 1, 2, 3)])
        dado.materials.append(m)
        cena.collection.objects.link(bpy.data.objects.new(nome, dado))
    plano("Grama", "grama_topo.png", -30, -30, 30, 30, 0)
    return plano


def congelar(objetos, matriz):
    """Cópia parada do Gelmo na pose atual, para ter mais de um na mesma foto."""
    grafo = bpy.context.evaluated_depsgraph_get()
    for o in objetos:
        pronto = o.evaluated_get(grafo)
        copia = bpy.data.objects.new(o.name + "parado", bpy.data.meshes.new_from_object(pronto))
        copia.matrix_world = matriz @ pronto.matrix_world
        bpy.context.collection.objects.link(copia)


def principal():
    pasta = sys.argv[sys.argv.index("--") + 1]
    if pasta.endswith(".glb"):
        exportar(os.path.abspath(pasta))
        return
    pasta, foto_pedida = sys.argv[sys.argv.index("--") + 1:][:2]
    prefixo = os.path.join(pasta, "armazem-" + foto_pedida)
    if foto_pedida != "cena":
        # Só a cena mostra os Gelmos: nas outras fotos, não vale o tempo de pintar a pele.
        g.pintar_textura = g.assar_escultura = lambda *_: None
    cena, armadura, corpo, metal, camera, texto, foto = e.estudio(prefixo)
    # Um sol só faz sombra: com os dois, elas se cruzavam numa diagonal em cima do bloco.
    luzes = sorted((o.data for o in cena.objects if o.type == "LIGHT"), key=lambda l: -l.energy)
    for luz in luzes[1:]:
        luz.use_shadow = False
    a = Armazem()
    print("ARMAZEM", {m.name: m["triangulos"] for m in bpy.data.meshes if "triangulos" in m})
    for o in corpo:
        o.hide_render = True

    def quadro(rotulo, montar, rumo, tamanho=None):
        a.limpar()
        a.em()
        montar()
        bpy.context.view_layer.update()
        alto = e.enquadrar(camera, a.feitos, rumo)
        texto.data.body, texto.data.size = rotulo, alto * .042
        texto.matrix_world = camera.matrix_world @ Matrix.Translation((0, -alto * .465, -1))
        return foto()
    if foto_pedida == "pecas":
        cena.render.resolution_x, cena.render.resolution_y = 620, 560
        rumo = (-1.5, -2.2, 1.6)
        listas = [[("BLOCO DE PEDRA (2 x 1 x 1)", a.bloco), ("PEDRINHAS", a.monte), ("ESTRADO (2 x 2)", a.estrado)],
                  [("TORA", a.tora), ("PILHA DE TORAS", lambda: (a.estrado(), a.pilha_de_toras(ALTO_DO_ESTRADO))), ("PILHA DE TÁBUAS", lambda: (a.estrado(), a.pilha_de_tabuas(ALTO_DO_ESTRADO)))]]
        linhas = [[quadro(r, m, rumo) for r, m in lista] for lista in listas]
    elif foto_pedida == "caixote":
        cena.render.resolution_x, cena.render.resolution_y = 620, 640
        rumo = (-1.3, -2, 1.9)
        def cheio(quanto, material="pedra"):
            return lambda: (a.estrado(), a.caixote(quanto, material))
        linhas = [[quadro("1. VAZIO", cheio(0), rumo), quadro("2. ENCHENDO", cheio(.55), rumo), quadro("3. CHEIO", cheio(1), rumo),
                   quadro("4. VIRA 4 BLOCOS DE 2", lambda: (a.estrado(), a.quatro_blocos(ALTO_DO_ESTRADO)), rumo)],
                  [quadro("FERRO", cheio(1, "ferro"), rumo), quadro("CRISTAIS", cheio(1, "cristal"), rumo), quadro("FOLHAS", cheio(1, "folha"), rumo),
                   quadro("TORAS, 2 + 2 CRUZADAS", lambda: (a.estrado(), a.pilha_de_toras(ALTO_DO_ESTRADO)), rumo)]]
    else:
        texto.hide_render = True
        plano = chao(cena)
        camera.data.type = "PERSP"
        cena.render.resolution_x, cena.render.resolution_y = 1700, 1000
        if foto_pedida in ("blocos", "quina"):
            plano("Terra", "terra.png", -5, -2, 5, 2, .004)
            a.em(-3, 0, 0, 90).bloco()
            a.em(-.2, 0).bloco(0, -.5, 0)
            a.bloco(0, .5, 0)
            a.bloco(0, .5, 1)
            a.em(3, 0).bloco(0, -.5, 0)
            a.bloco(0, -.5, 1)
            a.bloco(-1, .5, 0)
            a.bloco(1, .5, 0)
            a.bloco(0, .5, 1)
            camera.data.lens = 50
            e.olhar(camera, (-5.4, -9.2, 6.4), (.1, 0, .7))
            if foto_pedida == "quina":
                e.olhar(camera, (-3.3, -4.2, 3.1), (-.35, -.35, .8))
        else:
            plano("Terra", "terra.png", -6, -3, 5, 3, .004)
            for x in range(-4, 5, 2):
                for y in (-1, 1):
                    a.em(x, y).estrado()
            z = ALTO_DO_ESTRADO
            a.em(-4, -1).quatro_blocos(z)
            a.em(-2, -1).caixote(1)
            a.em(0, -1).pilha_de_tabuas(z)
            a.em(2, -1).pilha_de_toras(z)
            a.em(-4, 1).quatro_blocos(z)
            a.em(-2, 1).quatro_blocos(z)
            a.em(0, 1).caixote(1, "folha")
            a.em(2, 1).caixote(.8, "cristal")
            a.em(4, 1).bloco(0, .5, z)
            a.em(6.3, 1.9, 0, 30).tora()
            a.em(6.6, -.6).tora(em_pe=True)
            a.em(-6.7, -.4).monte()
            for x, y, z, giro in ((-1.6, -3.1, 0, -60), (4.0, -1.2, ALTO_DO_ESTRADO, -200)):
                p = g.Pose(armadura)
                g.parado(p, .1)
                p.gravar(1)
                bpy.context.view_layer.update()
                congelar(corpo, Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(giro), 4, "Z"))
            camera.data.lens = 48
            e.olhar(camera, (-5.6, -12.4, 9.2), (.2, -.3, .4))
        linhas = [[foto()]]
    e.salvar(e.np.vstack([e.np.hstack(f) for f in linhas[::-1]]), prefixo + ".png")


if __name__ == "__main__":
    principal()
