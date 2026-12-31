"""Propostas de inimigos contaminados por fungo, em duas famílias: de pedra e de madeira. São só fotos: nada disto está no jogo.

Fotos: blender --background --factory-startup --python ferramentas/contaminados.py -- pasta (lasca|vulto|colosso|fundeiro|matriz) [previa]
Os cinco juntos: o mesmo comando, com pedra ou madeira no lugar do nome.
Cada corpo é uma pilha de pedaços (rochas ou toras) colados pelo micélio cinza, de onde brotam os cogumelos.
As medidas são as do desenho do Gelmo; ESCALA as leva para blocos do terreno. A frente de cada um olha para +Y.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import gelmo_bloco as b

V = Vector
ROCHA, GASTA = "45464b", "7f7f84"
CASCA, SULCO, CRISTA, CERNE = "5f4a38", "241812", "8d755b", "b08e63"
MICELIO, OLHO = "a29e95", "ff0f96"
FUNGO = ("3f3935", "655d57", "8b837a", "cdc5b6")  # Da raiz até a borda.
ESCALA = 1.7 / 1.54
FINO = 1.0  # A prévia usa casca mais grossa.
MADEIRA = False
LEVE = False  # Cogumelos com poucas faces, para o modelo do jogo.


def lin(h):
    return np.array(b.linear(h)[:3])


# ---- Contas em lote e malhas com cor em cada ponto ----

def sorte(i, s=0):
    """Três números de 0 a 1 para cada célula inteira."""
    i = i.astype(np.int64)
    h = (i[..., 0] * 73856093) ^ (i[..., 1] * 19349663) ^ (i[..., 2] * 83492791) ^ (s * 2654435)
    r = np.sin(np.stack([h % 100003 + 1.7, h % 99991 + 9.2, h % 99989 + 4.4], -1) * 12.9898) * 43758.5453
    return r - np.floor(r)


def ruido(p, s=0):
    base = np.floor(p)
    f = p - base
    u = f * f * f * (f * (f * 6 - 15) + 10)
    soma = 0
    for c in np.ndindex(2, 2, 2):
        c = np.array(c)
        g = sorte(base + c, s) * 2 - 1
        soma = soma + ((f - c) * g).sum(-1) * np.where(c, u, 1 - u).prod(-1)
    return soma * 1.6


def celulas(p, s=0):
    """Distância ao centro mais perto e ao segundo, e um sorteio da célula."""
    base = np.floor(p)
    d1, d2, cor = np.full(len(p), 9.), np.full(len(p), 9.), np.zeros(len(p))
    for c in np.ndindex(3, 3, 3):
        q = base + np.array(c) - 1
        r = sorte(q, s)
        d = np.linalg.norm(q + r - p, axis=1)
        perto = d < d1
        d2 = np.where(perto, d1, np.minimum(d2, d))
        cor = np.where(perto, r[:, 0], cor)
        d1 = np.where(perto, d, d1)
    return d1, d2, cor


def suave(x, de, ate):
    t = np.clip((x - de) / (ate - de), 0, 1)
    return t * t * (3 - 2 * t)


def mist(a, c, t):
    return a + (c - a) * np.asarray(t)[..., None]


class Massa:
    """Junta malhas pequenas com cor em cada ponto."""
    def __init__(self):
        self.p, self.f, self.c, self.n = [], [], [], 0
        self.ossos = []  # De que osso é cada ponto; só o fungo usa.

    def por(self, pontos, faces, cores):
        self.p.append(np.asarray(pontos, float))
        self.f += [[i + self.n for i in f] for f in faces]
        self.c.append(np.broadcast_to(cores, (len(pontos), 3)))
        self.n += len(pontos)

    def objeto(self, nome, mat, suave_=True):
        if not self.n:
            return None
        m = bpy.data.meshes.new(nome)
        m.from_pydata(np.concatenate(self.p).tolist(), [], self.f)
        colorir(m, np.concatenate(self.c))
        if suave_:
            m.shade_smooth()
        o = bpy.data.objects.new(nome, m)
        o.data.materials.append(b.MAT[mat])
        b.PERSONAGEM.objects.link(o)
        return o


def colorir(m, cor):
    cam = m.color_attributes.get("cor") or m.color_attributes.new("cor", "FLOAT_COLOR", "POINT")
    cam.data.foreach_set("color", np.concatenate([np.clip(cor, 0, 1), np.ones((len(cor), 1))], 1).astype("f").ravel())


def poros_na(p, n, lugares):
    """Crateras: devolve o relevo, o fundo e a borda de cada ponto."""
    alto, fundo, borda = np.zeros(len(p)), np.zeros(len(p)), np.zeros(len(p))
    for c, r in lugares:
        d = np.linalg.norm(p - np.array(c), axis=1) / r
        d = d * (1 + .12 * ruido(p * 9 / max(r * 6, .3), 5))
        k = 1 - suave(d, .5, .95)
        a = np.exp(-((d - 1.05) / .24) ** 2)
        alto += r * (.4 * a - .75 * k)
        fundo, borda = np.maximum(fundo, k), np.maximum(borda, a)
    return alto, fundo, borda


def bola(massa, onde, raio, cor):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=raio)
    massa.por([v.co + V(onde) for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces], lin(cor))
    bm.free()


def tubo(massa, pontos, raios, cor, cor_fim=None, lados=8):
    ps, aneis = [V(p) for p in pontos], []
    for i, p in enumerate(ps):
        t = (ps[min(i + 1, len(ps) - 1)] - ps[max(i - 1, 0)]).normalized()
        u = t.cross(V((0, 0, 1)) if abs(t.z) < .9 else V((0, 1, 0))).normalized()
        w = t.cross(u)
        aneis += [p + (u * math.cos(a) + w * math.sin(a)) * raios[i] for a in (math.tau * k / lados for k in range(lados))]
    n = len(ps)
    faces = [(i * lados + k, i * lados + (k + 1) % lados, (i + 1) * lados + (k + 1) % lados, (i + 1) * lados + k) for i in range(n - 1) for k in range(lados)]
    faces += [tuple(range(lados))[::-1], tuple(range((n - 1) * lados, n * lados))]
    t = np.repeat(np.linspace(0, 1, n), lados)
    massa.por(aneis, faces, mist(lin(cor), lin(cor_fim or cor), t))


# ---- Os pedaços ----

class Rochas:
    """A pilha de pedaços de um corpo: lugar, meia medida e giro de cada um."""
    def __init__(self, s):
        self.lista, self.rnd = [], random.Random(s)
        self.osso, self.ossos = "peito", []  # O osso que move cada pedaço.

    def por(self, centro, meio, giro=None, ponta=0.0):
        # Um pouco maiores que o desenho, para uma pedra morder a outra. ponta: quanto afina para cima.
        self.lista.append((V(centro), V(meio) * (1.1 if not ponta else 1), giro or Matrix.Identity(3), ponta))
        self.ossos.append(self.osso)

    def par(self, centro, meio, graus=(0, 0, 0)):
        """Um de cada lado. Um osso terminado em _ é de membro: vira _d e _e."""
        osso = self.osso
        for l in (1, -1):
            self.osso = osso + ("d" if l > 0 else "e") if osso.endswith("_") else osso
            g = [math.radians(a) for a in graus]
            self.por((l * centro[0], *centro[1:]), meio, (Matrix.Rotation(l * g[2], 3, "Z") @ Matrix.Rotation(l * g[1], 3, "Y") @ Matrix.Rotation(g[0], 3, "X")))
        self.osso = osso

    def entre(self, a, c, largo, fundo=None):
        """Rocha comprida de um ponto a outro, como um osso."""
        a, c = V(a), V(c)
        self.por((a + c) / 2, (largo, fundo or largo, (c - a).length / 2 + largo * .32), (c - a).to_track_quat("Z", "Y").to_matrix())

    def mao(self, onde, rumo, lado, raio, quantos=3, longo=1.0):
        """Palma e dedos, cada um uma pedra; o último dedo é o polegar."""
        onde, rumo, lado = V(onde), V(rumo).normalized(), V(lado).normalized()
        self.entre(onde - rumo * raio * .5, onde + rumo * raio * .5, raio * 1.05, raio * .85)
        for k in range(quantos):
            t = (k / (quantos - 1) - .5) * 2
            de = onde + rumo * raio * .75 + lado * t * raio * .72
            meio = de + (rumo + lado * t * .3).normalized() * raio * .8 * longo
            self.entre(de, meio, raio * .37)
            self.entre(meio, meio + (rumo + lado * t * .1 + V((0, .35, 0))).normalized() * raio * .55 * longo, raio * .31)

    def punho(self, onde, raio, l):
        """Mão fechada apoiada nos nós dos dedos."""
        onde = V(onde)
        self.por(onde, (raio * .92, raio * .85, raio * .8))
        for k in (-1, 0, 1):
            self.por(onde + V((k * .6, .72, -.38)) * raio, (raio * .31, raio * .42, raio * .4), Matrix.Rotation(-.5, 3, "X"))
        self.por(onde + V((-l * .85, .45, .1)) * raio, (raio * .26, raio * .42, raio * .28))

    def lascas(self, *pontas):
        """Pontas em pé nas costas: (base, ponta, grossura). Na madeira viram galhos quebrados."""
        if MADEIRA:
            for a, c, g in pontas:
                a, c = V(a), V(c)
                self.entre(a, a.lerp(c, .8), g * .62)
                lado = V((self.rnd.uniform(-1, 1), self.rnd.uniform(-1, .2), .5)).normalized()
                self.entre(a.lerp(c, .55), a.lerp(c, .6) + lado * (c - a).length * .5, g * .4)
            return
        for a, c, g in pontas:
            a, c = V(a), V(c)
            self.por(a.lerp(c, .42), (g * .8, g * .62, (c - a).length * .62), (c - a).to_track_quat("Z", "Y").to_matrix(), .82)

    def malhas(self):
        saida = []
        for centro, meio, giro, ponta in self.lista:
            bm = b.bloco((0, 0, 0), meio, min(meio) * (.78 if MADEIRA else .6), afina=ponta)
            # Alguns cortes retos tiram a cara de caixa: rocha lascada, com quina macia.
            for _ in range(2 if MADEIRA else 9):
                d = V((self.rnd.gauss(0, 1), self.rnd.gauss(0, 1), self.rnd.gauss(0, 1))).normalized()
                ate = max(v.co.dot(d) for v in bm.verts) * self.rnd.uniform(.72, .9)
                for v in bm.verts:
                    v.co -= d * max(0, v.co.dot(d) - ate) * .95
            bm.transform(Matrix.Translation(centro) @ giro.to_4x4())
            saida.append(bm)
        return saida

    def longe(self, p):
        """Distância de cada ponto a cada rocha."""
        saida = []
        for centro, meio, giro, ponta in self.lista:
            q = np.abs((p - np.array(centro)) @ np.array(giro))
            r = min(meio) * (.78 if MADEIRA else .6)
            if ponta:
                alto = (p - np.array(centro)) @ np.array(giro)[:, 2] / meio.z
                q[:, :2] /= np.clip(1 - ponta * alto, .15, 2)[:, None]
            d = q - (np.array(meio) - r)
            saida.append(np.linalg.norm(np.maximum(d, 0), axis=1) + np.minimum(d.max(1), 0) - r)
        return np.stack(saida, 1)


def corpo(nome, r, s, olhos=(), poros=(), voxel=.009, alisar=5, fio=.02):
    """Solda os pedaços numa casca só, esculpe pedra ou madeira e cola as juntas com micélio.
    olhos: (x, z, raio), postos na frente do corpo."""
    o = b.objeto(nome, b.unir(*r.malhas()), b.MAT["corpo"])
    b.refazer(o, voxel * FINO, alisar)
    m = o.data
    q = len(m.vertices)
    p, n = np.empty(q * 3), np.empty(q * 3)
    m.vertices.foreach_get("co", p)
    m.vertices.foreach_get("normal", n)
    p, n = p.reshape(-1, 3), n.reshape(-1, 3)
    d = r.longe(p + .012 * np.stack([ruido(p * 8, s + i) for i in (1, 2, 3)], 1))
    dono = d.argmin(1)
    d.partition(1, 1)
    junta = d[:, 1] - d[:, 0]
    onda, fino, falha = ruido(p * 5, s + 4), ruido(p * 19, s + 5), ruido(p * 2.6, s + 6)
    sorteio = np.random.default_rng(s).uniform(.82, 1.18, len(r.lista))[dono]
    if MADEIRA:
        # A fibra corre no comprimento de cada tora.
        local, ao_longo, ponta = np.empty((q, 3)), np.empty(q), np.empty(q)
        for k, (centro, meio, giro, _) in enumerate(r.lista):
            meu = dono == k
            g, eixo = np.array(giro), max(range(3), key=lambda i: meio[i])
            x = (p[meu] - np.array(centro)) @ g
            ponta[meu] = np.abs((n[meu] @ g)[:, eixo]) * (np.abs(x[:, eixo]) > meio[eixo] * .72)
            raio = np.linalg.norm(np.delete(x, eixo, 1), axis=1)
            x[:, eixo] *= .17
            local[meu], ao_longo[meu] = x + k * 1.7, raio
        torce = local + .012 * np.stack([onda, falha, fino], 1)
        c1, c2, tom = celulas(torce * 21, s + 8)
        sulco = np.exp(-((c2 - c1) / .17) ** 2)
        fibra = ruido(torce * 62, s + 9)
        corte = suave(ponta, .8, .93)
        alto = (-.016 * sulco + .010 * (1 - np.clip(c1, 0, 1) ** 2) + .003 * fibra) * (1 - corte) + .004 * onda
        c = mist(np.tile(lin(CASCA), (q, 1)), lin(CRISTA), np.clip(.15 + .45 * tom + .5 * fibra, 0, 1))
        c = mist(c, lin(SULCO), sulco * .88)
        aneis = .5 + .5 * np.sin(ao_longo * 210 + 5 * onda)
        c = mist(c, mist(np.tile(lin(CERNE), (q, 1)), lin("7d5c3c"), aneis * .7), corte)
    else:
        f1, f2, tom = celulas(p * 6.5, s + 12)
        quina = np.exp(-((f2 - f1) / .09) ** 2)
        alto = .004 * onda + .0026 * fino - .006 * quina
        c = mist(np.tile(lin(ROCHA), (q, 1)), lin(GASTA), np.clip(.05 + .22 * tom + .4 * suave(n[:, 2], .2, 1) * suave(fino, -.3, .4), 0, 1))
        c = mist(c, lin("232327"), quina * .45)
    c = c * (sorteio * (1 + .28 * onda + .22 * fino))[:, None]
    # Micélio: enche as juntas e escorre em fios pela superfície.
    cabe = np.array([min(x[1]) for x in r.lista])[dono]
    larga = fio * np.clip(1 + 1.3 * falha, .5, 2) * np.clip(cabe / (fio * 5), .35, 1)
    torto = p + .02 * np.stack([ruido(p * 11, s + i) for i in (20, 21, 22)], 1)
    fundo_junta = np.exp(-(junta / (larga * .55)) ** 2)
    teia = np.maximum(np.exp(-(ruido(torto * 9, s + 23) / .07) ** 2), .8 * np.exp(-(ruido(torto * 19, s + 24) / .09) ** 2))
    alcance = np.exp(-junta / (larga * 2.2)) + .22 * suave(falha, .15, .5)
    cola = suave(1.1 * np.exp(-(junta / (larga * .75)) ** 2) + .3 * fino + .35 * falha, .4, .8)
    fios = teia * suave(alcance, .2, .65)
    tomado = np.maximum(cola * .92, fios * .8)
    pelo = ruido(torto * 48, s + 25)
    alto = alto * (1 - cola * .7) - .017 * fundo_junta + tomado * (.006 + .005 * pelo)
    c = mist(c, lin(MICELIO) * (.82 + .5 * pelo)[:, None], tomado)
    luz = np.zeros((q, 3))
    if len(poros):
        x, fundo, volta = poros_na(p, n, poros)
        alto = alto * (1 - fundo) + x
        c = mist(mist(c, lin(MICELIO) * (.85 + .5 * pelo)[:, None], volta * .75), lin("17130f"), fundo * .93)
    # Sombra de fresta junto da cola, para os pedaços não se fundirem.
    c *= (1 - .4 * np.exp(-(junta / (larga * 2.6)) ** 2) * (1 - tomado))[:, None]
    c *= (.72 + .4 * suave(p[:, 2], 0, p[:, 2].max() * .7))[:, None]
    novo = p + n * alto[:, None]
    m.vertices.foreach_set("co", novo.ravel())
    m.update()
    bm = bmesh.new()
    bm.from_mesh(m)
    casca = {"rochas": r, "dono": dono, "obj": o, "p": novo, "n": n, "junta": junta / larga, "bvh": BVHTree.FromBMesh(bm), "livre": np.ones(q, bool)}
    bm.free()
    brasa = Massa()
    for x, z, raio in olhos:
        onde, nn = tocar(casca, (x, 6, z), (x, 0, z))
        # Órbita escura, com o clarão na pedra em volta.
        e = np.linalg.norm(novo - np.array(onde), axis=1) / raio
        c = mist(c, lin("120c10"), 1 - suave(e, 1.1, 2.1))
        luz += lin(OLHO) * (.6 * np.exp(-(e / 1.45) ** 2))[:, None]
        casca["livre"] &= e > 4
        bola(brasa, onde - nn * raio * .25, raio, OLHO)
    casca["olhos"] = brasa.objeto("Olhos", "olhoaceso") if olhos else None
    colorir(m, c)
    cam = m.color_attributes.new("acesa", "FLOAT_COLOR", "POINT")
    cam.data.foreach_set("color", np.concatenate([luz, np.ones((q, 1))], 1).astype("f").ravel())
    m.color_attributes.active_color = m.color_attributes["cor"]
    return casca


def tocar(casca, de, para):
    de, para = V(de), V(para)
    onde, n, *_ = casca["bvh"].ray_cast(de, (para - de).normalized())
    return onde, n


# ---- O fungo ----

def leque(massa, lugar, fora, cima, raio, s, abre=1.7, taca=.2):
    """Orelha-de-pau: leque grosso e macio, em faixas, com a borda clara."""
    rnd = random.Random(s)
    fora = V(fora).normalized()
    lado = V(cima).cross(fora)
    lado = (lado if lado.length > .05 else V((1, 0, 0)).cross(fora)).normalized()
    cima = fora.cross(lado)
    na, nr = (6, 3) if LEVE else (36, 12)
    f1, f2, voltas = rnd.uniform(0, 6), rnd.uniform(0, 6), rnd.choice((2, 3, 4))
    pts, t_ = [], []
    for face in (1, -1):
        for j in range(nr):
            r = j / (nr - 1)
            for i in range(na):
                a = (i / (na - 1) * 2 - 1) * abre
                rr = r * (1 + .09 * math.sin(a * voltas + f1) + .03 * math.sin(a * 7 + f2)) * (.74 + .26 * math.cos(a * .8))
                alto = taca * r * r + .10 * r ** 2 * math.sin(a * voltas * 1.2 + f2)
                grosso = .115 * math.sqrt(max(0, 1 - r ** 5)) * (1 - .35 * r)
                pts.append(V(lugar) + (fora * (math.cos(a) * rr + .02) + lado * math.sin(a) * rr + cima * (alto + face * grosso)) * raio)
                t_.append(r + .03 * math.sin(a * 5 + f1))
    faces = []
    for k in (0, 1):
        o = k * na * nr
        for j in range(nr - 1):
            for i in range(na - 1):
                q = (o + j * na + i, o + j * na + i + 1, o + (j + 1) * na + i + 1, o + (j + 1) * na + i)
                faces.append(q if k else q[::-1])
    m, u = na * nr, (nr - 1) * na
    faces += [(u + i, u + i + 1, m + u + i + 1, m + u + i) for i in range(na - 1)]
    t = np.array(t_)
    raiz, meio, claro, beira = (lin(x) for x in FUNGO)
    c = mist(np.tile(raiz, (len(t), 1)), meio, suave(t, .1, .35))
    c = mist(c, claro, suave(t, .4, .52))
    c = mist(c, raiz, suave(t, .55, .6) * (1 - suave(t, .64, .7)) * .7)
    c = mist(c, beira, suave(t, .76, .93))
    c = c * rnd.uniform(.82, 1.1)
    c[m:] = mist(c[m:], beira, .5) * .72
    massa.por(pts, faces, c)


def cogumelo(massa, lugar, fora, alto, raio, s):
    """Chapéu redondo com pintas claras, num talo torto."""
    rnd = random.Random(s)
    fora = V(fora).normalized()
    torto = V((rnd.uniform(-1, 1), rnd.uniform(-1, 1), .4)) * .25
    linha = [V(lugar) + (fora * t + torto * t * t) * alto for t in (0, .25, .5, .75, 1)]
    tubo(massa, linha, [raio * k for k in (.42, .33, .28, .27, .3)], "8d857b", FUNGO[3], 4 if LEVE else 12)
    eixo = (linha[-1] - linha[-2]).normalized()
    giro = eixo.to_track_quat("Z", "Y").to_matrix()
    perfil = [(.25, -.10), (.6, -.12), (.93, -.10), (1.0, .0), (.95, .16), (.8, .36), (.55, .53), (.28, .62), (.02, .65)]
    n = 7 if LEVE else 28
    cores = ("6f665f", "8f867d", FUNGO[3], FUNGO[2], FUNGO[1], FUNGO[1], FUNGO[0], FUNGO[0], FUNGO[0])
    if LEVE:
        perfil, cores = [perfil[k] for k in (0, 2, 4, 6, 8)], [cores[k] for k in (0, 2, 4, 6, 8)]
    pts = [linha[-1] + giro @ V((math.cos(a) * r, math.sin(a) * r, z)) * raio for r, z in perfil for a in (math.tau * k / n for k in range(n))]
    faces = [(j * n + k, j * n + (k + 1) % n, (j + 1) * n + (k + 1) % n, (j + 1) * n + k) for j in range(len(perfil) - 1) for k in range(n)] + [tuple(range(n))[::-1]]
    massa.por(pts, faces, np.repeat(np.array([lin(c) for c in cores]), n, 0))
    for k in range(0 if LEVE else 5):
        a, r, z = k * 1.257 + s, *((.86, .30) if k % 2 else (.5, .55))
        bola(massa, linha[-1] + giro @ V((math.cos(a) * r, math.sin(a) * r, z)) * raio, raio * .1, FUNGO[3])


def brotar(casca, s, moitas, raio, chapeus=2, onde=None):
    """Moitas de orelha-de-pau e de cogumelos, sempre saindo do micélio das juntas."""
    casca["moitas"] = (s, moitas, raio, chapeus, onde)
    massa, rnd = Massa(), random.Random(s)
    p, n = casca["p"], casca["n"]
    pode = casca["livre"] & (casca["junta"] < 1.3) & (p[:, 2] > .12)
    if onde is not None:
        pode &= onde(p)
    centros = []
    for k in range(moitas + chapeus):
        chapeu = k < chapeus
        quais = np.flatnonzero(pode & (n[:, 2] > .45) if chapeu else pode & (n[:, 2] > -.35) & (n[:, 2] < .8))
        if not len(quais):
            continue
        # Longe das outras moitas.
        i = max((quais[rnd.randrange(len(quais))] for _ in range(12)), key=lambda i: min([np.linalg.norm(p[i] - c) for c in centros] or [0]))
        centros.append(p[i])
        r = rnd.uniform(*raio)
        perto = np.flatnonzero(casca["livre"] & (np.linalg.norm(p - p[i], axis=1) < r * 2.1) & (casca["junta"] < 6))
        postos = []
        for _ in range(60):
            if len(postos) >= (6 if chapeu else 7):
                break
            j = perto[rnd.randrange(len(perto))] if postos else i
            t = r * (rnd.uniform(.4, .85) if postos else 1)
            if any(np.linalg.norm(p[j] - c) < (t + u) * (.42 if chapeu else .4) for c, u in postos):
                continue
            if chapeu and n[j][2] < .1:
                continue
            postos.append((p[j], t))
            lugar, fora = V(p[j]), V(n[j])
            if chapeu:
                cogumelo(massa, lugar - fora * .015, fora + V((0, 0, .8)), t * rnd.uniform(.9, 1.6), t * .5, rnd.randrange(99))
            else:
                leque(massa, lugar - fora * t * .14, fora + V((0, 0, rnd.uniform(-.05, .3))), V((rnd.uniform(-.25, .25), rnd.uniform(-.25, .25), 1)), t, rnd.randrange(9999), taca=rnd.uniform(.02, .2))
            massa.ossos += [casca["rochas"].ossos[casca["dono"][j]]] * (massa.n - len(massa.ossos))
    casca["fungo"] = (massa.objeto("Fungo", "fungo"), massa.ossos)


# ---- O corpo curvado: pernas curtas, braços compridos, punhos no chão ----

def curvado(r, e, cab=1.0, largo=1.0, direito=1.0, esquerdo=1.0, ergue=False):
    """e: tamanho; cab: cabeça; direito e esquerdo: grossura de cada braço; ergue: deixa o direito por fazer."""
    def em(x, y, z):
        return V((x * largo, y, z)) * e

    def med(*m):
        return V(m) * e
    frente = V((0, .42, 1.03))
    for r.osso, centro, meio, gira in (("cabeca", (0, 0, 0), (.165, .16, .125), 0), ("cabeca", (0, .06, .115), (.18, .135, .05), -.2), ("queixo", (0, .08, -.115), (.125, .11, .045), .1)):
        r.por((frente + V(centro) * cab) * e, V(meio) * e * cab, Matrix.Rotation(gira, 3, "X"))
    r.osso = "pescoco"
    r.por(em(0, .2, .98), med(.13, .16, .12), Matrix.Rotation(-.4, 3, "X"))
    r.osso = "peito"
    r.par(em(.15, .07, .97), med(.18 * largo, .21, .17), (-25, 8, 0))
    r.por(em(0, -.1, 1.18), med(.26 * largo, .24, .15), Matrix.Rotation(-.3, 3, "X"))
    r.osso = "barriga"
    r.por(em(0, -.21, .83), med(.21 * largo, .2, .16), Matrix.Rotation(-.5, 3, "X"))
    r.osso = "quadril"
    r.por(em(0, -.33, .6), med(.2 * largo, .16, .12), Matrix.Rotation(-.3, 3, "X"))
    for l, g in ((1, direito), (-1, esquerdo)):
        t = l * (1 + .16 * (g - 1))
        s = "_d" if l > 0 else "_e"
        k = g ** .6
        if not (ergue and l > 0):
            punho = .115 * g
            r.osso = "ombro" + s
            r.por(em(t * .4, .08, 1.05), med(.14 * k, .155 * k, .14 * k), Matrix.Rotation(l * .5, 3, "Y"))
            r.osso = "braco" + s
            r.entre(em(t * .47, .1, .97), em(t * .57, .15, .68), .092 * k * e)
            r.osso = "antebraco" + s
            r.entre(em(t * .575, .18, .66), em(t * .55, .35, .13 + punho), .115 * g * e)
            r.osso = "punho" + s
            r.punho(em(t * .55, .39, punho * .82), punho * e, l)
        r.osso = "coxa" + s
        r.entre(em(l * .16, -.33, .55), em(l * .25, -.08, .36), .115 * e)
        r.osso = "canela" + s
        r.entre(em(l * .25, -.09, .35), em(l * .22, -.3, .12), .092 * e)
        r.osso = "pe" + s
        r.por(em(l * .23, -.21, .06), med(.11, .175, .06))
    r.osso = "peito"
    return e


# ---- 1. Lasca: um caco que anda, quase só cabeça ----

def lasca(s=3):
    r = Rochas(s)
    e = curvado(r, .6, 1.5, 1.05, 1.15, 1.15)
    r.lascas(((.06, -.1, .76), (.1, -.2, .93), .05), ((-.09, -.16, .7), (-.17, -.27, .84), .042))
    c = corpo("Lasca", r, s, ((-.078, 1.035 * e, .031), (.078, 1.035 * e, .031)), voxel=.006, fio=.013)
    c["livre"] &= c["p"][:, 2] > .19
    brotar(c, s, 2, (.07, .11), 2)
    return c


def enrolado(centro, raio, s, vira=0.0, olhos=True, osso="peito"):
    """A Lasca encolhida em bola, como a Matriz a arremessa."""
    r, rnd, centro = Rochas(s), random.Random(s), V(centro)
    r.osso = osso
    for k in range(9):
        z = 1 - 2 * (k + .5) / 9
        a = k * 2.4 + vira
        d = V((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z))
        r.por(centro + d * raio * .5, (raio * rnd.uniform(.4, .5), raio * rnd.uniform(.4, .5), raio * .54), d.to_track_quat("Z", "Y").to_matrix())
    c = corpo("Bola", r, s, [(centro.x + l * raio * .32, centro.z + raio * .1, raio * .15) for l in (1, -1)] if olhos else (), voxel=.009, alisar=4, fio=raio * .08)
    if olhos:
        brotar(c, s, 2, (raio * .3, raio * .4), 1)
    return c


# ---- 2. Vulto: do tamanho do Gelmo ----

def vulto(s=7):
    r = Rochas(s)
    e = curvado(r, 1.12)
    r.lascas(((.36, -.04, 1.28), (.46, -.16, 1.56), .065), ((.16, -.22, 1.38), (.2, -.42, 1.62), .06), ((-.34, -.08, 1.26), (-.44, -.22, 1.46), .055))
    c = corpo("Vulto", r, s, ((-.082, 1.05 * e, .034), (.082, 1.05 * e, .034)), voxel=.008, fio=.018)
    # Nada nos punhos nem nos pés: eles pisam o chão a cada passo.
    c["livre"] &= c["p"][:, 2] > .36
    brotar(c, s, 4, (.11, .18), 2)
    return c


# ---- 3. Colosso: um braço de aríete, que arremessa ----

def colosso(s=11):
    r = Rochas(s)
    e = curvado(r, 1.62, .82, 1.16, 1.75, 1.2)
    r.lascas(((.66, -.1, 1.9), (.84, -.32, 2.34), .12), ((.28, -.36, 1.98), (.34, -.68, 2.36), .11), ((.92, .02, 1.84), (1.16, -.1, 2.14), .09),
             ((-.52, -.16, 1.86), (-.68, -.4, 2.16), .1), ((-.14, -.44, 1.9), (-.2, -.74, 2.14), .09))
    c = corpo("Colosso", r, s, ((-.1, 1.045 * e, .042), (.1, 1.045 * e, .042)), voxel=.011, alisar=6, fio=.03)
    # Nada nos punhos nem nos pés: eles pisam o chão a cada passo.
    c["livre"] &= c["p"][:, 2] > .62
    brotar(c, s, 6, (.17, .3), 3)
    return c


# ---- 4. Fundeiro: apoiado num braço, atira com o outro ----

def pedrada(onde, raio, s, osso="peito", moitas=0):
    """O que ele joga: pedra ou nó de madeira, já com fungo."""
    r, rnd, onde = Rochas(s), random.Random(s), V(onde)
    r.osso = osso
    for k in range(5):
        d = V((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized()
        r.por(onde + d * raio * .42, [raio * rnd.uniform(.5, .72) for _ in range(3)], d.to_track_quat("Z", "Y").to_matrix())
    c = corpo("Pedrada", r, s, voxel=.009, alisar=4, fio=raio * .16)
    brotar(c, s, moitas, (raio * .4, raio * .55), 1)
    return c


def fundeiro(s=17):
    r = Rochas(s)
    e = curvado(r, 1.2, 1, .95, 1, 1.12, True)
    # O pulso do braço de apoio, para o punho não parecer solto.
    r.osso = "punho_e"
    r.entre((-.639, .42, .37), (-.639, .46, .19), .1)
    r.osso = "ombro_d"
    r.por((.46, .08, 1.3), (.2, .2, .175))
    r.osso = "braco_d"
    r.entre((.54, .06, 1.36), (.82, -.08, 1.56), .125)
    r.osso = "antebraco_d"
    r.entre((.84, -.08, 1.6), (.86, .04, 1.98), .155)
    r.osso = "punho_d"
    r.entre((.86, .04, 2.0), (.86, .05, 2.1), .17)
    for x, y in ((-.15, .09), (.15, .09), (-.1, -.14), (.12, -.13)):
        r.entre((.86 + x, .05 + y, 2.11), (.86 + x * 1.5, .05 + y * 1.5, 2.25), .055)
        r.entre((.86 + x * 1.5, .05 + y * 1.5, 2.26), (.86 + x * 1.3, .05 + y * 1.3, 2.38), .046)
    c = corpo("Fundeiro", r, s, ((-.075, 1.05 * e, .044), (.08, 1.045 * e, .028)), voxel=.009, fio=.02)
    # Nada no punho nem nos pés, que pisam o chão, nem na mão que segura a pedra.
    c["livre"] &= c["p"][:, 2] > .42
    brotar(c, s, 4, (.12, .19), 2, lambda p: p[:, 2] < 1.95)
    # A munição cresce nas costas.
    c["soltas"] = [pedrada((.86, .05, 2.4), .2, 21, "pedra", 1), pedrada((-.12, -.3, 1.5), .16, 22), pedrada((.14, -.42, 1.3), .15, 23)]
    return c


# ---- 5. Matriz: o corpo oco onde as Lascas crescem ----

def matriz(s=23):
    r = Rochas(s)
    r.osso = "cabeca"
    r.por((0, .86, .9), (.33, .22, .17))
    r.por((0, .92, 1.08), (.36, .2, .075), Matrix.Rotation(-.15, 3, "X"))
    r.osso = "queixo"
    r.por((0, .94, .68), (.31, .19, .07))
    for k in range(5):
        x = (k - 2) * .125
        r.por((x, 1.13, .775), (.034, .034, .06))
    r.osso = "peito"
    r.par((.38, .42, 1.0), (.38, .36, .37), (0, 12, 8))
    r.osso = "quadril"
    r.par((.42, -.35, 1.05), (.42, .45, .45), (0, 14, -6))
    r.osso = "peito"
    r.por((0, -.1, 1.5), (.42, .46, .24))
    r.osso = "quadril"
    r.por((0, -.72, .95), (.36, .26, .33))
    # Na frente, punhos como os dos outros; atrás, pés.
    for l in (1, -1):
        s_ = "_d" if l > 0 else "_e"
        r.osso = "frente" + s_
        r.por((l * .78, .46, .92), (.25, .27, .25), Matrix.Rotation(l * .3, 3, "Y"))
        r.osso = "munheca" + s_
        r.entre((l * .88, .48, .8), (l * .95, .62, .36), .2)
        r.osso = "pata" + s_
        r.punho((l * .95, .68, .175), .21, l)
    r.osso = "coxa_"
    r.par((.76, -.55, .74), (.25, .27, .25), (0, 18, 0))
    r.osso = "canela_"
    r.par((.86, -.51, .38), (.19, .21, .2))
    r.osso = "pe_"
    r.par((.88, -.45, .1), (.24, .29, .1))
    # O braço que atira sai das costas.
    r.osso = "ombro_d"
    r.por((.62, -.02, 1.52), (.24, .25, .2))
    r.osso = "braco_d"
    r.entre((.74, -.05, 1.58), (1.08, -.14, 1.8), .165)
    r.osso = "antebraco_d"
    r.entre((1.1, -.14, 1.84), (1.13, -.02, 2.2), .18)
    r.osso = "punho_d"
    r.entre((1.13, -.02, 2.22), (1.13, -.01, 2.32), .2)
    for x, y in ((-.19, .11), (.19, .11), (-.14, -.17), (.15, -.16)):
        r.entre((1.13 + x, -.01 + y, 2.34), (1.13 + x * 1.5, -.01 + y * 1.5, 2.52), .062)
        r.entre((1.13 + x * 1.5, -.01 + y * 1.5, 2.53), (1.13 + x * 1.3, -.01 + y * 1.3, 2.68), .052)
    r.osso = "peito"
    r.lascas(((-.55, .1, 1.4), (-.72, .1, 1.78), .1))
    r.osso = "quadril"
    r.lascas(((-.68, -.35, 1.36), (-.92, -.42, 1.68), .09), ((.6, -.6, 1.36), (.76, -.78, 1.7), .09))
    # Ninhos grandes no dorso e poros miúdos no resto, todos na casca.
    estado = r.rnd.getstate()
    bruto = b.objeto("Bruto", b.unir(*r.malhas()), b.MAT["corpo"])
    r.rnd.setstate(estado)
    b.refazer(bruto, .03, 5)
    bm = bmesh.new()
    bm.from_mesh(bruto.data)
    bvh = BVHTree.FromBMesh(bm)
    bm.free()
    bpy.data.objects.remove(bruto)
    poros, ninhos, rnd = [], [], random.Random(s)
    for d, raio in (((-.3, .25, 1), .2), ((-.15, -.75, .8), .2), ((-1, -.25, .35), .19), ((.5, -1, .25), .19), ((-.55, -1, .2), .18), ((-.62, .72, .5), .16)):
        d = V(d).normalized()
        onde, n, *_ = bvh.ray_cast(V((0, -.05, 1.0)) + d * 5, -d)
        poros.append((onde, raio))
        ninhos.append((onde, n, raio))
    for _ in range(4000):
        d = V((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(.1, .7))).normalized()
        onde, n, *_ = bvh.ray_cast(V((0, -.05, .95)) + d * 5, -d)
        if onde is None or onde.z < .3 or (onde.x > .5 and onde.z > 1.4) or (onde.y > .7 and abs(onde.x) < .42):
            continue
        raio = rnd.uniform(.035, .07)
        if len(poros) < 48 and all((onde - q).length > (raio + t) * 1.5 for q, t in poros):
            poros.append((onde, raio))
    c = corpo("Matriz", r, s, ((-.21, .92, .034), (-.075, .945, .044), (.075, .945, .044), (.21, .92, .034)), poros, .012, 6, .03)
    for q, _ in poros[:6]:
        c["livre"] &= np.linalg.norm(c["p"] - np.array(q), axis=1) > .2
    # Nada no que pisa o chão.
    c["livre"] &= c["p"][:, 2] > .42
    # Nem no rosto: uma orelha ali tapa os olhos.
    c["livre"] &= ~((c["p"][:, 1] > .66) & (np.abs(c["p"][:, 0]) < .56) & (c["p"][:, 2] < 1.2))
    brotar(c, s, 6, (.17, .28), 3, lambda p: p[:, 2] < 2.1)
    c["soltas"] = [enrolado((1.13, -.01, 2.66), .24, 5, .3, True, "pedra")]
    for i, (q, n, raio) in enumerate(ninhos):
        # Cada ninho anda com a pedra em que está.
        dono = r.ossos[int(r.longe(np.array([q]))[0].argmin())]
        c["soltas"].append(enrolado(q - n * raio * .35, raio * .68, 40 + i, i * 1.7, False, dono))
    return c


# ---- Fotos ----

FEITOS = {"lasca": lasca, "vulto": vulto, "fundeiro": fundeiro, "colosso": colosso, "matriz": matriz}
# Distância entre um e outro, altura do alvo e distância da câmera.
FOTO = {"lasca": (1.35, .78, 7), "vulto": (1.85, .85, 9), "fundeiro": (2.2, 1.35, 11.8), "colosso": (2.9, 1.15, 13.6), "matriz": (3.1, 1.45, 15.5)}


def materiais():
    b.MAT = b.materiais()
    m = b.material
    b.MAT.update(corpo=m("Corpo", OLHO, .86, grao=60, relevo=.35, atributo="cor", emissao=1), olhoaceso=m("OlhoAceso", OLHO, .4, emissao=1, relevo=0), fungo=m("Fungo", atributo="cor", aspero=.72, grao=45, relevo=.2))
    arvore = b.MAT["corpo"].node_tree
    le = arvore.nodes.new("ShaderNodeVertexColor")
    le.layer_name = "acesa"
    p = next(n for n in arvore.nodes if n.type == "BSDF_PRINCIPLED")
    arvore.links.new(le.outputs["Color"], p.inputs["Emission Color"])


def noite():
    for l in bpy.data.lights:
        l.energy *= .4
        l.color = b.linear("9fb4ff")[:3]
    f = bpy.context.scene.world.node_tree.nodes["Background"].inputs
    f[0].default_value, f[1].default_value = b.linear("2b3350"), .8
    next(n for n in b.MAT["olhoaceso"].node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Emission Strength"].default_value = 3


def principal():
    global FINO, MADEIRA
    pasta, nome, *resto = sys.argv[sys.argv.index("--") + 1:]
    b.PASTA, b.PREVIA = os.path.abspath(pasta), "previa" in resto
    b.VOXEL, b.TUFOS, b.FIOS = (.012, 500, 5000) if b.PREVIA else (.008, 1100, 11000)
    FINO = 1.4 if b.PREVIA else 1.0
    os.makedirs(b.PASTA, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    materiais()
    cam = b.cenario()
    gelmo = b.nova_colecao("Gelmo")
    b.modelar(False)
    b.esconder(gelmo)

    def fazer(q, madeira):
        global MADEIRA
        MADEIRA = madeira
        c = b.nova_colecao(q + str(madeira))
        FEITOS[q]()
        bpy.context.view_layer.update()
        b.esconder(c)
        return c
    if nome in ("pedra", "madeira"):
        x = 5.5
        for q, passo in ((None, 1.4), ("lasca", 1.55), ("vulto", 2.0), ("fundeiro", 2.55), ("colosso", 3.2), ("matriz", 0)):
            b.copia(fazer(q, nome == "madeira") if q else gelmo, (x, 0, 0), 28 if q else 0, ESCALA)
            x -= passo
        for foto in ("dia", "noite"):
            if foto == "noite":
                noite()
            b.tirar(cam, nome + "-" + foto, (-.35, 0, 1.35), 0, 20.5, 2.6, 52, (2400, 900))
        return
    passo, alto, longe = FOTO[nome]
    for i, c in enumerate((gelmo, fazer(nome, False), fazer(nome, True))):
        x = passo * (1 - i) * (.85 if not i else 1)
        b.copia(c, (x, 0, 0), 0 if not i else 18, ESCALA)
        b.copia(c, (60 + x, 0, 0), 0 if not i else 78, ESCALA)
    b.tirar(cam, nome + "-frente", (-passo * .2, 0, alto), 0, longe, longe * .16, 60, (1800, 1000))
    if not b.PREVIA or "tudo" in resto:
        b.tirar(cam, nome + "-lado", (60 - passo * .2, 0, alto), 0, longe, longe * .16, 60, (1800, 1000))


if __name__ == "__main__":
    principal()
