"""As armaduras dos guerreiros (cobre, ferro e ferro com bronze) e dos lanceiros (chapéu de ferro e ferro com bronze). Por enquanto só fotografa, para validar o desenho antes de entrar no jogo.

blender --background --factory-startup --python ferramentas/guerreiro.py -- pasta [previa] [espadas|lancas] [fila|costas|perto|todos|longe|noite ...]

As peças do corpo usam as medidas de gelmo_bloco.py. A espada tem a origem no meio da empunhadura, com o cabo em +Z;
o escudo, no meio dele, com a frente em +Y. Cada peça fica presa a um osso só, para virar equipamento separado no jogo.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import classes as c
import equipamentos as e
import gelmo as g
import gelmo_bloco as b

M = {}
# A versão do jogo: a mesma forma com poucos lados. Rebites e argolas somem, porque já estão na imagem assada (soldados.py).
LEVE = False
NIVEIS = ("cobre", "ferro", "bronze", "lanceiro", "lanceiro-bronze")
PESADOS = ("bronze", "lanceiro-bronze")
# O corpo é desenhado em gelmo_bloco e o esqueleto usa outra medida.
DO_CORPO = Matrix.Scale(b.MEDIDA, 4)


def materiais():
    mat = b.material
    M.update(
        cobre=mat("Cobre", "e08a58", .3, .8, grao=16, relevo=.12, varia=.16), cobre_escuro=mat("CobreEscuro", "9c4f30", .42, .75, grao=16, relevo=.12, varia=.2),
        ferro=mat("Ferro", "aeb1b3", .34, .75, grao=14, relevo=.12, varia=.14), ferro_medio=mat("FerroMedio", "6d757e", .42, .8, grao=14, relevo=.14, varia=.16),
        fio=mat("Fio", "d5dbe0", .24, .85, relevo=.04, varia=.06),
        negro=mat("FerroEscuro", "34363b", .38, .62, grao=14, relevo=.14, varia=.18), negro_fundo=mat("FerroFundo", "1f2228", .5, .6, grao=14, relevo=.14),
        ouro=mat("Bronze", "e0a23c", .28, .8, grao=16, relevo=.08, varia=.1),
        ambar=mat("Ambar", "ff8a00", .3, emissao=.35, relevo=0, varia=0), vazio=mat("Vazio", "08080a", .9, relevo=0),
        couro=mat("CouroDaRoupa", "43291c", .75, grao=80, relevo=.25), couro_claro=mat("CouroDaCinta", "70492e", .7, grao=80, relevo=.25),
        madeira=mat("Madeira", "8a5f3b", .75, grao=30, relevo=.2, varia=.2), madeira_escura=mat("MadeiraEscura", "6d4729", .75, grao=30, relevo=.2, varia=.2),
        linho=mat("Linho", "cdb688", .85, grao=90, relevo=.2, varia=.12),
        verde=mat("Tinta", "2f5a3c", .7, grao=60, relevo=.12), olho=mat("OlhoNoElmo", "f3ead2", .4, emissao=.5, relevo=0, varia=0))


def por(bm, material, nome="Peca", quina=42):
    """Luz macia, com quina só onde a dobra é forte."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for a in bm.edges:
        a.smooth = len(a.link_faces) != 2 or a.calc_face_angle(0) < math.radians(quina)
    o = b.objeto(nome, bm, M[material])
    o.modifiers.new("luz", "WEIGHTED_NORMAL").keep_sharp = True
    return o


def folha(conta, material, grossura=.02, colunas=30, linhas=10):
    if LEVE:
        o = b.pano("Chapa", conta, max(4, round(colunas / 2.2)), max(1, round(linhas / 3)), grossura, M[material])
        o.modifiers.remove(o.modifiers["b"])
        return o
    return b.pano("Chapa", conta, colunas, linhas, grossura, M[material])


def friso(pontos, raio, material, fechada=False):
    if LEVE:
        ps = [Vector(p) for p in pontos]
        if len(ps) > 9:
            ps = ps[::2] + ([] if fechada or len(ps) % 2 else ps[-1:])
        aneis, u = [], None
        for i, p in enumerate(ps):
            eixo = e.rumo_em(ps, i, fechada)
            u = eixo.cross(Vector((0, 1, 0)) if abs(eixo.y) < .9 else Vector((1, 0, 0))) if u is None else u - eixo * u.dot(eixo)
            u.normalize()
            aneis.append([p + (u * math.cos(a) + eixo.cross(u) * math.sin(a)) * raio * 1.12 for a in (k * math.tau / 5 for k in range(5))])
        return por(e.costurar(aneis, fechada), material, quina=80)
    return por(e.tubo(pontos, [raio] * len(pontos), 10, fechada), material)


def cravo(lugar, material, raio=.016):
    if LEVE and raio < .025:
        return None
    return por(g.bola(lugar, raio, 2), material)


# ---- Tronco ----

def topo(graus):
    """Beira de cima da veste: baixa na frente, por causa da barba, funda sob os braços e alta nas costas."""
    x = math.cos(math.radians(graus))
    return .75 + (.05 * x ** 2 if x > 0 else .17 * x ** 2)


def folga(z):
    """Cobre a semente e as alças, e encosta no corpo junto da barba."""
    return .082 - .036 * g.suave(z, .66, .80)


def no_peito(graus, z, mais=0.0):
    quilha = .012 * g.monte(math.sin(math.radians(graus)), .16) * (math.cos(math.radians(graus)) > 0)
    return b.no_tronco(graus, z, folga(z) + mais + quilha)


def veste(material, baixo=.50, mais=0.0, grossura=.02):
    return folha(lambda u, v: no_peito(u * 360, baixo + (topo(u * 360) - baixo) * v, mais), material, grossura, 72, 16)


def beira(material, raio=.015, mais=.006):
    friso([no_peito(k * 5, topo(k * 5), mais) for k in range(72)], raio, material, True)


def cinta(z, alto, material, mais=.02, grossura=.022):
    return folha(lambda u, v: no_peito(u * 360, z + (v - .5) * alto, mais), material, grossura, 72, 2)


def medalhao(raio, borda, fundo, z=.655):
    """A pedra âmbar mostra fome e ferimento, como a semente do peito."""
    frente, acima = no_peito(0, z, .012), no_peito(0, z + .04, .012)
    rumo = (acima - frente).cross(Vector((1, 0, 0))).normalized()
    onde = Matrix.Translation(frente) @ rumo.to_track_quat("Z", "Y").to_matrix().to_4x4()
    volta = [(math.cos(a) * raio, math.sin(a) * raio, .012) for a in (k * math.tau / 28 for k in range(28))]
    for bm, m in ((e.tubo([(0, 0, -.03), (0, 0, .012)], [raio, raio], 28), fundo), (e.tubo(volta, [raio * .17] * 28, 10, True), borda),
                  (g.bola((0, 0, .014), (raio * .56, raio * .74, raio * .38), 3), "ambar")):
        bm.transform(onde)
        por(bm, m)


def gola(material, borda, raio=.013, mais=0.0):
    """Protege o pescoço, por trás da barba e por baixo do capacete."""
    def ponto(u, v):
        a = 24 + 312 * u
        return b.no_tronco(a, .73 + .205 * v, .050 + mais - .012 * v)
    folha(ponto, material, .02, 60, 8)
    friso([ponto(k / 40, 1) for k in range(41)], raio, borda)


def argolas(lugar, colunas, linhas, raio, fio, material="cobre"):
    """Malha: argolas em fileiras desencontradas. lugar(u, v) dá um ponto da superfície."""
    if LEVE:
        return None
    bm = bmesh.new()
    for j in range(linhas):
        for i in range(colunas):
            u, v = (i + .5 * (j % 2) + .25) / colunas, (j + .5) / linhas
            p = lugar(u, v)
            du, dv = (lugar(u + .004, v) - lugar(u - .004, v)).normalized(), (lugar(u, min(1, v + .02)) - lugar(u, max(0, v - .02))).normalized()
            n = du.cross(dv).normalized()
            aneis = []
            for k in range(10):
                a = k * math.tau / 10
                r = du * math.cos(a) + dv * math.sin(a)
                # Um lado da argola passa por cima da vizinha.
                meio = p + r * raio + n * (fio * 1.1 * math.sin(a) + fio)
                aneis.append([bm.verts.new(meio + (r * math.cos(t) + n * math.sin(t)) * fio) for t in (q * math.tau / 5 for q in range(5))])
            for r, s in zip(aneis, aneis[1:] + aneis[:1]):
                for q in range(5):
                    bm.faces.new((r[q], r[(q + 1) % 5], s[(q + 1) % 5], s[q]))
    return por(bm, material, "Malha", 180)


# ---- Ombros, braços e pernas (l: 1 é a direita dele) ----

OMBRO, COTOVELO = Vector((.377, 0, .832)), Vector((.471, 0, .64))


def do_lado(p, l):
    return Vector((p[0] * l, p[1], p[2]))


def casquete(l, desce, raio, abre, material, borda=None, grossura=.02, fio=.013, estica=1.0):
    """Lâmina redonda em cima do ombro, com friso na beira."""
    eixo = Vector((.55, 0, .84)).normalized()
    lado = eixo.cross(Vector((0, 1, 0)))
    centro = OMBRO + (COTOVELO - OMBRO) * desce

    def ponto(u, v):
        a, t = u * math.tau, math.radians(abre) * max(v, .02)
        q = centro + (eixo * math.cos(t) + (lado * math.cos(a) * estica + Vector((0, 1, 0)) * math.sin(a)) * math.sin(t)) * raio
        return do_lado(q, l)
    folha(ponto, material, grossura, 40, 10)
    if borda:
        friso([ponto(k / 40, 1) for k in range(40)], fio, borda, True)
    return ponto


def tubo_do_braco(l, de, ate, raios, material, grossura=.02):
    eixo = (ate - de).normalized()
    u_, w = eixo.cross(Vector((0, 1, 0))).normalized(), Vector((0, 1, 0))

    def ponto(u, v, mais=0.0):
        a = u * math.tau * l
        r = raios[0] + (raios[1] - raios[0]) * v + mais
        return do_lado(de + (ate - de) * v + (u_ * math.cos(a) + w * math.sin(a)) * r, l)
    folha(ponto, material, grossura, 32, 6)
    return ponto


# ---- Capacetes ----

class Casco:
    """Superfície de um capacete: perfil (raio, altura), quase quadrado como a cabeça."""

    def __init__(self, perfil, fundo, centro, quadrado=.3, quilha=0.0):
        self.perfil, self.fundo, self.centro, self.e, self.quilha = perfil, fundo, centro, 2 + 4 * quadrado, quilha

    def ponto(self, graus, z, mais=0.0):
        """0 grau é a frente; positivo, a direita dele."""
        for (r0, z0), (r1, z1) in zip(self.perfil, self.perfil[1:]):
            if z <= z1:
                break
        r = r0 + (r1 - r0) * min(1, max(0, (z - z0) / (z1 - z0))) + mais
        s, k = math.sin(math.radians(graus)), math.cos(math.radians(graus))
        q = (abs(s) ** self.e + abs(k) ** self.e) ** (-1 / self.e)
        bico = self.quilha * g.monte(s, .3) * (k > 0) * g.suave(z, 1.42, 1.2)
        return Vector((s * q * r, self.centro + k * q * r * self.fundo + bico, z))

    def casca(self, material):
        bm = bmesh.new()
        aneis = [[bm.verts.new(self.ponto(k * 360 / 64, z)) for k in range(64)] for _, z in self.perfil]
        for r, s in zip(aneis, aneis[1:]):
            for k in range(64):
                bm.faces.new((r[k], r[(k + 1) % 64], s[(k + 1) % 64], s[k]))
        bm.faces.new(aneis[0])
        bm.faces.new(aneis[-1])
        return por(bm, material, "Casco", 60)

    def remendo(self, conta, material, mais=.012, grossura=.018, colunas=30, linhas=5):
        """Chapa por cima do casco. conta(u, v) dá (graus, altura)."""
        return folha(lambda u, v: self.ponto(*conta(u, v), mais), material, grossura, colunas, linhas)

    def aro(self, z, raio, material, mais=.006):
        friso([self.ponto(k * 7.5, z, mais) for k in range(48)], raio, material, True)

    def linha(self, pontos, raio, material, mais=.012, fechada=False):
        friso([self.ponto(a, z, mais) for a, z in pontos], raio, material, fechada)


def arco_de_perfil(perfil):
    """Perfil arredondado por mais pontos, para o alto do casco não ficar em degraus."""
    saida, n = [], len(perfil)
    for i in range(n - 1):
        p0, p1, p2, p3 = perfil[max(0, i - 1)], perfil[i], perfil[i + 1], perfil[min(n - 1, i + 2)]
        for k in range(4):
            t = k / 4
            saida.append(tuple(.5 * (2 * p1[j] + (p2[j] - p0[j]) * t + (2 * p0[j] - 5 * p1[j] + 4 * p2[j] - p3[j]) * t * t + (3 * p1[j] - p0[j] - 3 * p2[j] + p3[j]) * t ** 3) for j in (0, 1)))
    return saida + [perfil[-1]]


def capacete_de_cobre():
    """Casquete simples, de quatro gomos e ponta curta; o rosto fica todo à mostra."""
    k = Casco(arco_de_perfil([(.300, 1.262), (.303, 1.31), (.285, 1.38), (.232, 1.455), (.150, 1.51), (.062, 1.545), (.012, 1.555)]), .95, .005)
    k.casca("cobre")
    k.remendo(lambda u, v: (u * 360, 1.250 + .055 * v), "cobre_escuro", .010, .022, 64, 2)
    k.aro(1.250, .012, "cobre", .014)
    k.aro(1.306, .010, "cobre", .012)
    for lado in (0, 90, 180, 270):
        k.linha([(lado, z) for z in (1.31, 1.35, 1.40, 1.45, 1.49, 1.52, 1.545)], .015, "cobre_escuro", .004)
    por(g.bola((0, .005, 1.565), (.030, .030, .034), 3), "cobre")
    for n in range(12):
        cravo(k.ponto(15 + n * 30, 1.278, .024), "cobre", .012)
    # Protetor de nuca, de couro.
    k.remendo(lambda u, v: (112 + 136 * u, 1.10 + .15 * v), "couro_claro", .004, .02, 30, 5)


def elmo_de_ferro():
    """Elmo fechado de torneio: topo quase chato, cruz de reforço e a barba saindo por baixo."""
    k = Casco(arco_de_perfil([(.296, .985), (.306, 1.06), (.312, 1.14), (.308, 1.24), (.292, 1.35), (.262, 1.425), (.19, 1.462), (.08, 1.478), (.015, 1.48)]), 1.09, .018, .34, .02)
    k.casca("ferro")
    k.remendo(lambda u, v: (-64 + 128 * u, 1.118 + .052 * v), "vazio", .004, .006, 40, 2)
    for l in (1, -1):
        por(g.bola(k.ponto(l * 19, 1.143, .004), (.030, .008, .017), 2), "olho")
    # Cruz: a haste desce pelo rosto e o braço contorna a fenda.
    k.remendo(lambda u, v: ((u - .5) * 15, .995 + .43 * v), "ferro_medio", .014, .02, 6, 20)
    for z in (1.092, 1.196):
        k.remendo(lambda u, v, z=z: (-70 + 140 * u, z + .036 * (v - .5)), "ferro_medio", .014, .02, 40, 2)
    for l in (1, -1):
        k.remendo(lambda u, v, l=l: (l * (64 + 11 * u), 1.076 + .136 * v), "ferro_medio", .014, .02, 4, 6)
        for n in range(3):
            for m in range(2):
                p = k.ponto(l * (17 + n * 10 + m * 5), 1.052 - m * .032, .002)
                por(g.bola(p, (.0095, .006, .0095), 2), "vazio")
        for a, z in ((69, 1.196), (69, 1.092), (30, 1.196), (30, 1.092)):
            cravo(k.ponto(l * a, z, .026), "fio", .011)
    k.aro(.992, .017, "ferro_medio", .004)
    k.aro(1.405, .012, "ferro_medio", .004)
    for z in (1.03, 1.27, 1.36):
        cravo(k.ponto(0, z, .026), "fio", .011)


def elmo_de_bronze():
    """Ferro escuro com quilha no rosto, fenda âmbar e uma crista alta de bronze, que se vê de longe."""
    k = Casco(arco_de_perfil([(.300, .975), (.312, 1.05), (.318, 1.14), (.313, 1.24), (.292, 1.35), (.248, 1.44), (.165, 1.50), (.07, 1.525), (.012, 1.53)]), 1.08, .018, .28, .045)
    k.casca("negro")

    def fenda(a):
        # Sobrancelha brava: baixa no meio, alta nos lados.
        t = min(1, abs(a) / 52)
        return 1.108 + .030 * t, 1.150 + .062 * t - .020 * t ** 3
    k.remendo(lambda u, v: ((a := -52 + 104 * u), fenda(a)[0] + (fenda(a)[1] - fenda(a)[0]) * v), "ambar", .004, .006, 40, 2)
    contorno = [(a, fenda(a)[1] + .012) for a in range(-56, 57, 8)] + [(a, fenda(a)[0] - .010) for a in range(56, -57, -8)]
    k.linha(contorno, .015, "ouro", .010, True)
    k.linha([(0, z) for z in (.985, 1.03, 1.07, 1.095)], .015, "ouro", .008)
    for l in (1, -1):
        for n in range(3):
            k.linha([(l * (16 + n * 11), 1.012 + n * .008), (l * (19 + n * 11), 1.062 + n * .012)], .0085, "negro_fundo", .002)
        # Placa da face, em folha, com o cravo onde a viseira gira.
        k.linha([(l * 58, 1.07), (l * 78, 1.03), (l * 98, 1.075), (l * 104, 1.16), (l * 88, 1.235), (l * 66, 1.245)], .012, "ouro", .010)
        cravo(k.ponto(l * 84, 1.145, .012), "ouro", .032)
        cravo(k.ponto(l * 84, 1.145, .036), "ambar", .016)
    k.aro(.982, .019, "ouro", .004)
    # Semente na testa, onde a crista começa.
    por(g.bola(k.ponto(0, 1.235, .016), (.032, .020, .044), 3), "ouro")
    por(g.bola(k.ponto(0, 1.235, .028), (.021, .018, .031), 3), "ambar")
    # Crista em folha: miolo escuro e beira grossa de bronze.
    base, cume = [], []
    for n in range(17):
        t = n / 16
        a = math.radians(70 - 168 * t)
        base.append(Vector((0, .018 + math.sin(a) * .30, 1.215 + math.cos(a) * .295)))
        alto = .030 + .185 * math.sin(math.pi * t ** .8) ** .8 if 0 < t < 1 else .012
        cume.append(base[-1] + Vector((0, math.sin(a) * .8 - .25, math.cos(a))).normalized() * alto)
    folha(lambda u, v: base[round(u * 16)].lerp(cume[round(u * 16)], v), "ouro", .046, 16, 4)
    friso(cume, .032, "ouro")
    for n in range(3, 15, 2):
        for l in (1, -1):
            friso([base[n].lerp(cume[n], t) + Vector((l * .025, 0, 0)) for t in (.08, .5, .84)], .0075, "negro")


def aba(k, material, borda, z, largo, cai, fio):
    """Aba em volta do casco, mais curta e erguida na frente, para os olhos aparecerem."""
    def ponto(u, v):
        a = u * 360
        frente = max(0, math.cos(math.radians(a))) ** 2
        p = k.ponto(a, z)
        fora = (p - Vector((0, k.centro, z))).normalized()
        return p + fora * largo * (1 - .30 * frente) * v - Vector((0, 0, cai * (1 - .85 * frente) * v ** 1.4))
    folha(ponto, material, .022, 72, 6)
    friso([ponto(n / 60, 1) for n in range(60)], fio, borda, True)
    return ponto


def chapeu_de_ferro():
    """Chapéu de guerra: copa redonda, aba larga e o rosto à mostra."""
    k = Casco(arco_de_perfil([(.288, 1.270), (.292, 1.31), (.284, 1.38), (.246, 1.445), (.168, 1.495), (.07, 1.518), (.012, 1.522)]), .95, .005)
    k.casca("ferro")
    aba(k, "ferro", "ferro_medio", 1.290, .150, .085, .014)
    k.remendo(lambda u, v: (u * 360, 1.296 + .044 * v), "ferro_medio", .008, .018, 64, 2)
    for n in range(10):
        cravo(k.ponto(18 + n * 36, 1.318, .020), "fio", .012)
    # Quilha de reforço, da frente à nuca.
    for lado in (0, 180):
        k.linha([(lado, z) for z in (1.34, 1.38, 1.42, 1.46, 1.49, 1.515)], .016, "ferro_medio", .002)
    por(g.bola((0, .005, 1.522), (.030, .030, .020), 3), "ferro_medio")
    # Correia que desce pelas faces e some na barba.
    for l in (1, -1):
        friso([Vector((l * x, y, z)) for x, y, z in ((.272, .03, 1.285), (.282, .05, 1.17), (.274, .10, 1.06), (.250, .15, 1.0))], .013, "couro")


def elmo_do_lanceiro():
    """O chapéu de guerra em ferro escuro: aba de bronze, viseira fechada com fenda âmbar e uma ponta em cima."""
    k = Casco(arco_de_perfil([(.300, .975), (.312, 1.05), (.316, 1.14), (.308, 1.24), (.294, 1.32), (.258, 1.41), (.18, 1.48), (.08, 1.525), (.015, 1.54)]), 1.08, .018, .28, .03)
    k.casca("negro")
    k.remendo(lambda u, v: (-50 + 100 * u, 1.118 + .054 * v), "ambar", .004, .006, 40, 2)
    k.linha([(a, 1.184) for a in range(-54, 55, 9)] + [(a, 1.106) for a in range(54, -55, -9)], .014, "ouro", .010, True)
    # Nasal e duas grades que cruzam a fenda.
    for a, raio in ((0, .018), (24, .010), (-24, .010)):
        k.linha([(a, z) for z in (.990, 1.05, 1.11, 1.18, 1.24)], raio, "ouro", .012)
    k.aro(.982, .019, "ouro", .004)
    p = aba(k, "negro", "ouro", 1.275, .165, .075, .021)
    k.aro(1.292, .016, "ouro", .006)
    for n in range(8):
        cravo(p((n + .5) / 8, .55) + Vector((0, 0, .016)), "ouro", .014)
    for lado in range(0, 360, 60):
        k.linha([(lado, z) for z in (1.30, 1.36, 1.42, 1.47, 1.51)], .010, "ouro", .002)
    por(e.tubo([(0, .018, 1.52), (0, .018, 1.56), (0, .018, 1.60), (0, .018, 1.70)], [.062, .042, .034, .006], 16), "ouro")
    por(g.bola((0, .018, 1.585), (.046, .046, .036), 3), "ambar")
    por(g.bola(k.ponto(0, 1.335, .014), (.030, .020, .036), 3), "ouro")


# ---- Conjuntos do corpo ----

def corpo_de_cobre():
    """Malha de argolas de cobre sobre um gibão de couro escuro."""
    veste("couro")
    gola("couro", "couro_claro")
    argolas(lambda u, v: no_peito(u * 360, .515 + (topo(u * 360) - .53) * v, .012), 58, 11, .0195, .0056)
    beira("couro_claro", .017, .012)
    cinta(.505, .062, "couro_claro", .024, .026)
    fivela = no_peito(0, .505, .042)
    por(e.barra([fivela + Vector((x, 0, z)) for x, z in ((-.045, -.04), (.045, -.04), (.045, .04), (-.045, .04))], [(.011, .011)] * 4, (0, 1, 0), True), "cobre")
    medalhao(.050, "cobre", "cobre_escuro")


def ombro_de_malha(l, base, borda, metal):
    casquete(l, .05, .158, 74, base, borda, .02, .012)
    eixo = Vector((.55, 0, .84)).normalized()
    lado, centro = eixo.cross(Vector((0, 1, 0))), OMBRO + (COTOVELO - OMBRO) * .05

    def ponto(u, v):
        a, t = u * math.tau * -l, math.radians(16 + 54 * v)
        return do_lado(centro + (eixo * math.cos(t) + (lado * math.cos(a) + Vector((0, 1, 0)) * math.sin(a)) * math.sin(t)) * .168, l)
    argolas(ponto, 22, 5, .0185, .0056, metal)
    por(g.bola(do_lado(centro + eixo * .166, l), (.05, .05, .03), 3), metal)


def ombro_de_cobre(l):
    ombro_de_malha(l, "couro", "couro_claro", "cobre")


def saiote(material, borda, baixo, solto, pecas, cravos):
    """Lâminas penduradas do cinto, por cima do avental."""
    for meio, largo in pecas:
        def ponto(u, v, meio=meio, largo=largo):
            a = meio + (u - .5) * largo * (1 - .12 * (1 - v))
            z = baixo + (.47 - baixo) * v - .025 * math.sin(math.pi * u) * (1 - v)
            return b.no_tronco(a, max(z, .40), .086 + solto * (1 - v)) + Vector((0, 0, z - max(z, .40)))
        folha(ponto, material, .02, 12, 6)
        volta = [ponto(0, v / 4) for v in range(4, -1, -1)] + [ponto(u / 8, 0) for u in range(1, 8)] + [ponto(1, v / 4) for v in range(5)]
        friso(volta, .011, borda)
        cravo(ponto(.5, .72) + Vector((math.sin(math.radians(meio)), math.cos(math.radians(meio)), 0)) * .014, cravos, .015)


def corpo_de_ferro():
    veste("ferro")
    gola("ferro_medio", "ferro")
    beira("ferro_medio", .017)
    # Nervuras em leque, do cinto ao peito.
    for l in (1, -1):
        for a0, a1 in ((13, 26), (30, 48)):
            friso([no_peito(l * (a0 + (a1 - a0) * t), .55 + .17 * t, .010) for t in (0, .25, .5, .75, 1)], .009, "ferro_medio")
        for a, z in ((62, .60), (118, .60), (62, .70), (118, .70)):
            cravo(no_peito(l * a, z, .014), "fio", .013)
        folha(lambda u, v, l=l: no_peito(l * (68 + 44 * u), .62 + .06 * v, .018), "couro_claro", .016, 10, 2)
    cinta(.545, .05, "ferro_medio", .010)
    cinta(.495, .058, "couro_claro", .024, .026)
    saiote("ferro", "ferro_medio", .30, .025, [(0, 44), (48, 44), (-48, 44), (96, 44), (-96, 44), (144, 44), (-144, 44), (180, 26)], "fio")
    medalhao(.055, "ferro_medio", "ferro_medio")


def ombro_de_ferro(l):
    casquete(l, .42, .152, 84, "ferro_medio", "ferro_medio", .018, .010)
    casquete(l, .20, .168, 80, "ferro", "ferro_medio", .02, .012)
    p = casquete(l, .0, .172, 66, "ferro", "ferro_medio", .02, .013)
    for u in (.05, .3, .45, .55, .7, .95):
        cravo(p(u, .8), "fio", .014)


def corpo_de_bronze():
    veste("negro")
    gola("negro", "ouro", .015)
    beira("ouro", .021)
    for l in (1, -1):
        # Folhas de bronze que abraçam a pedra do peito.
        friso([no_peito(l * a, z, .012) for a, z in ((4, .565), (17, .585), (27, .64), (30, .70), (24, .755))], .013, "ouro")
        friso([no_peito(l * a, z, .012) for a, z in ((30, .56), (46, .60), (54, .67), (54, .735))], .011, "ouro")
        friso([no_peito(l * a, z, .012) for a, z in ((164, .56), (150, .66), (152, .78), (166, .86))], .012, "ouro")
    cinta(.545, .05, "negro_fundo", .012)
    cinta(.497, .062, "couro", .026, .026)
    friso([no_peito(k * 5, .53, .034) for k in range(72)], .009, "ouro", True)
    friso([no_peito(k * 5, .464, .034) for k in range(72)], .009, "ouro", True)
    saiote("negro", "ouro", .245, .035, [(0, 50), (52, 46), (-52, 46), (100, 44), (-100, 44), (146, 42), (-146, 42), (180, 24)], "ouro")
    medalhao(.080, "ouro", "negro_fundo", .66)


def ombro_de_bronze(l):
    casquete(l, .55, .160, 86, "negro_fundo", "ouro", .018, .010)
    casquete(l, .30, .182, 82, "negro", "ouro", .02, .013)
    p = casquete(l, .0, .205, 66, "negro", "ouro", .022, .017, 1.05)
    # Aba erguida, que protege o pescoço e alarga o contorno.
    cravo(p(0, 0), "ouro", .034)
    for a in range(5):
        friso([p(a / 5 + .1, v) for v in (.18, .5, .86)], .008, "ouro")


def corpo_do_lanceiro():
    """Gibão acolchoado de linho, comprido, com um manto de malha de ferro nos ombros."""
    baixo, gomos = .285, 30

    def ponto(u, v, mais=0.0):
        a = u * 360
        z = baixo + (topo(a) - baixo) * v
        # Gomos costurados de cima a baixo.
        mais += .016 * abs(math.sin(math.pi * u * gomos)) ** .55
        if z >= .5:
            return no_peito(a, z, mais)
        q = b.no_tronco(a, max(z, .40), .082 + .10 * (.5 - z) + mais)
        return Vector((q.x, q.y, z))
    folha(ponto, "linho", .018, gomos * 8, 18)
    friso([ponto(k / 72, 0, .002) for k in range(72)], .015, "couro_claro", True)
    gola("couro_claro", "couro")

    def manto(u, v):
        a = u * 360
        return no_peito(a, .655 + .02 * math.cos(math.radians(a * 8)) * (1 - v) + (topo(a) - .650) * v, .026)
    folha(manto, "couro", .014, 72, 6)
    argolas(lambda u, v: manto(u, v) * 1.012, 54, 5, .0195, .0056, "ferro")
    beira("ferro_medio", .014, .030)
    cinta(.505, .062, "couro", .034, .026)
    fivela = no_peito(0, .505, .054)
    por(e.barra([fivela + Vector((x, 0, z)) for x, z in ((-.045, -.04), (.045, -.04), (.045, .04), (-.045, .04))], [(.011, .011)] * 4, (0, 1, 0), True), "ferro")
    medalhao(.046, "ferro", "ferro_medio", .622)


def ombro_do_lanceiro(l):
    ombro_de_malha(l, "couro", "ferro_medio", "ferro")


def manga(l):
    """Manga acolchoada até o cotovelo."""
    for n in range(3):
        de, ate = OMBRO.lerp(COTOVELO, .35 + n * .27), OMBRO.lerp(COTOVELO, .35 + (n + 1) * .27)
        r = .142 - n * .010
        por(e.tubo([do_lado(p, l) for p in (de, de.lerp(ate, .5), ate)], [r - .010, r, r - .010], 24), "linho")


def bracadeira(l):
    de, ate = Vector((.476, .006, .60)), Vector((.480, .016, .515))
    p = tubo_do_braco(l, de, ate, (.122, .128), "negro", .02)
    for v in (0, 1):
        friso([p(k / 32, v, .004) for k in range(32)], .012, "ouro", True)


def bota(l):
    """Caneleira e biqueira, por cima da pedra."""
    folha(lambda u, v: Vector((l * .172 + math.sin(math.radians(360 * u)) * (.168 + .008 * v), .008 + math.cos(math.radians(360 * u)) * (.176 + .008 * v), .165 + .115 * v)), "negro", .02, 24, 6)
    friso([Vector((l * .172 + math.sin(math.radians(a)) * .177, .008 + math.cos(math.radians(a)) * .185, .280)) for a in range(0, 360, 12)], .013, "ouro", True)
    folha(lambda u, v: Vector((l * .175 + math.sin(math.radians(-80 + 160 * u)) * .182 * math.cos(math.radians(40 * v)), .06 + math.cos(math.radians(-80 + 160 * u)) * .206 * math.cos(math.radians(40 * v)), .025 + .175 * math.sin(math.radians(40 * v)) / .643)), "negro", .02, 24, 8)
    friso([Vector((l * .175 + math.sin(math.radians(a)) * .186, .06 + math.cos(math.radians(a)) * .210, .028)) for a in range(-80, 81, 10)], .012, "ouro")


# ---- Espadas ----

def espada_de_cobre():
    por(e.tubo([(0, 0, -.105), (0, 0, -.03), (0, 0, .04), (0, 0, .1)], [.030, .025, .029, .026], 12), "madeira")
    for z in (-.06, -.02, .02, .06):
        por(e.tubo([(0, 0, z - .004), (0, 0, z + .004)], [.0305, .0305], 12), "madeira_escura")
    por(g.bola((0, 0, -.128), (.036, .036, .032), 3), "cobre")
    por(e.barra([(0, -.105, .112), (0, 0, .108), (0, .105, .112)], [(.022, .020), (.032, .022), (.022, .020)]), "cobre_escuro")
    # Folha larga e curta, com nervura.
    por(e.lamina([(-.045, .12), (-.042, .24), (-.066, .42), (0, .62), (.066, .42), (.042, .24), (.045, .12)], .036, .030), "cobre", quina=30)
    por(e.barra([(0, 0, .12), (0, 0, .34), (0, 0, .55)], [(.021, .012), (.020, .012), (.006, .004)]), "cobre_escuro")


def espada_de_ferro():
    por(e.tubo([(0, 0, -.11), (0, 0, .1)], [.026, .027], 12), "couro")
    for k in range(7):
        por(e.tubo([(0, 0, -.09 + k * .027 - .006), (0, 0, -.09 + k * .027 + .006)], [.030, .030], 12), "couro_claro")
    por(e.tubo([(-.024, 0, -.145), (.024, 0, -.145)], [.044, .044], 20), "ferro_medio")
    por(e.barra([(0, -.165, .118), (0, -.08, .112), (0, 0, .110), (0, .08, .112), (0, .165, .118)], [(.026, .024), (.020, .018), (.030, .022), (.020, .018), (.026, .024)]), "ferro_medio")
    por(e.lamina([(-.054, .12), (-.050, .45), (-.042, .66), (0, .80), (.042, .66), (.050, .45), (.054, .12)], .036, .034), "fio", quina=30)
    por(e.lamina([(-.013, .12), (-.012, .52), (0, .58), (.012, .52), (.013, .12)], .043, .006), "ferro_medio")


def espada_de_bronze():
    por(e.tubo([(0, 0, -.12), (0, 0, .1)], [.027, .028], 12), "couro")
    for k in range(5):
        por(e.tubo([(0, 0, -.09 + k * .042 - .005), (0, 0, -.09 + k * .042 + .005)], [.0315, .0315], 12), "ouro")
    por(g.bola((0, 0, -.160), (.046, .046, .046), 3), "ouro")
    for s in (1, -1):
        por(g.bola((s * .034, 0, -.160), (.022, .026, .026), 3), "ambar")
    # Guarda em duas folhas que sobem para a lâmina.
    por(e.barra([(0, -.205, .185), (0, -.15, .135), (0, -.06, .112), (0, 0, .110), (0, .06, .112), (0, .15, .135), (0, .205, .185)], [(.010, .008), (.022, .026), (.028, .024), (.036, .030), (.028, .024), (.022, .026), (.010, .008)]), "ouro")
    contorno = [(-.064, .12), (-.058, .30), (-.074, .60), (0, .87), (.074, .60), (.058, .30), (.064, .12)]
    por(e.lamina(contorno, .034, .032), "ouro", quina=30)
    por(e.lamina([(y * .66, .12 + (z - .12) * .93) for y, z in contorno], .046, .014), "negro", quina=30)
    por(e.lamina([(-.010, .15), (-.011, .52), (0, .62), (.011, .52), (.010, .15)], .056, .005), "ambar")


def lanca_de_ferro():
    """Haste de madeira, ponta larga de ferro e couro na pega."""
    por(e.tubo([(0, 0, -.62), (0, 0, 0), (0, 0, .92)], [.024, .026, .023], 12), "madeira")
    for z in (-.08, -.04, 0, .04, .08):
        por(e.tubo([(0, 0, z - .017), (0, 0, z + .017)], [.031, .031], 12), "couro_claro" if round(z * 25) % 2 else "couro")
    por(e.tubo([(0, 0, -.72), (0, 0, -.66), (0, 0, -.58)], [.008, .028, .031], 12), "ferro_medio")
    por(e.tubo([(0, 0, .80), (0, 0, .86), (0, 0, .98)], [.034, .032, .022], 12), "ferro_medio")
    for z in (.815, .845):
        por(e.tubo([(0, 0, z - .007), (0, 0, z + .007)], [.037, .037], 12), "fio")
    por(e.lamina([(-.022, .94), (-.080, 1.03), (-.062, 1.14), (0, 1.31), (.062, 1.14), (.080, 1.03), (.022, .94)], .040, .036), "fio", quina=30)
    por(e.barra([(0, 0, .95), (0, 0, 1.10), (0, 0, 1.24)], [(.024, .014), (.020, .013), (.005, .004)]), "ferro_medio")


def lanca_de_bronze():
    """Haste escura com anéis, ponta comprida de fio dourado, asas e miolo âmbar."""
    por(e.tubo([(0, 0, -.62), (0, 0, 0), (0, 0, .92)], [.027, .029, .026], 12), "negro")
    for z in (-.50, -.34, .26, .44, .62):
        por(e.tubo([(0, 0, z - .011), (0, 0, z + .011)], [.034, .034], 12), "ouro")
    for k in range(6):
        por(e.tubo([(0, 0, -.10 + k * .036), (0, 0, -.075 + k * .036)], [.034, .034], 12), "couro")
    por(e.tubo([(0, 0, -.76), (0, 0, -.68), (0, 0, -.58)], [.008, .034, .036], 12), "ouro")
    por(e.tubo([(0, 0, .78), (0, 0, .86), (0, 0, .97)], [.041, .038, .026], 12), "ouro")
    por(g.bola((0, 0, .885), (.044, .044, .032), 3), "ambar")
    for s in (1, -1):
        por(e.barra([(0, s * .02, .90), (0, s * .085, .905), (0, s * .135, .955), (0, s * .140, 1.02)], [(.018, .020), (.017, .020), (.012, .014), (.004, .004)]), "ouro")
    contorno = [(-.026, .95), (-.092, 1.07), (-.070, 1.22), (0, 1.44), (.070, 1.22), (.092, 1.07), (.026, .95)]
    por(e.lamina(contorno, .036, .032), "ouro", quina=30)
    por(e.lamina([(y * .66, .98 + (z - .95) * .87) for y, z in contorno], .048, .014), "negro", quina=30)
    por(e.lamina([(-.009, 1.02), (-.011, 1.16), (0, 1.28), (.011, 1.16), (.009, 1.02)], .058, .005), "ambar")


# ---- Escudos ----

def escudo_de_madeira():
    """Redondo, de tábuas, com aro, umbigo e quatro garras de cobre."""
    raio = .29
    for k in range(5):
        a, z = -raio + k * raio * .4 + .003, -raio + (k + 1) * raio * .4 - .003
        passos = [a + (z - a) * i / 4 for i in range(5)]
        alto = [math.sqrt(max(.0004, (raio * .98) ** 2 - u * u)) for u in passos]
        bm = e.lamina([(u, v) for u, v in zip(passos, alto)] + [(u, -v) for u, v in list(zip(passos, alto))[::-1]], .036, .006)
        bm.transform(Matrix.Rotation(math.pi / 2, 4, "Z"))
        por(bm, "madeira" if k % 2 else "madeira_escura")

    def roda(r, y, n=40):
        return [(math.sin(a) * r, y, math.cos(a) * r) for a in (k * math.tau / n for k in range(n))]
    por(e.barra(roda(raio, 0), [(.034, .022)] * 40, (0, 1, 0), True), "cobre")
    por(e.barra(roda(.092, .020), [(.012, .018)] * 40, (0, 1, 0), True), "cobre_escuro")
    por(g.aparar(g.bola((0, .012, 0), (.086, .074, .086), 3), (0, .014, 0), (0, 1, 0)), "cobre")
    for k in range(4):
        d = Vector((math.sin(k * math.pi / 2 + math.pi / 4), 0, math.cos(k * math.pi / 2 + math.pi / 4)))
        lado = d.cross(Vector((0, 1, 0)))
        por(e.barra([d * .275 + Vector((0, .022, 0)), d * .21 + Vector((0, .026, 0)), d * .15 + Vector((0, .024, 0))], [(.040, .010), (.030, .010), (.006, .006)], lado), "cobre")
        cravo(d * .235 + Vector((0, .034, 0)), "cobre_escuro", .013)
    for k in range(12):
        a = (k + .5) * math.tau / 12
        cravo((math.sin(a) * raio, .034, math.cos(a) * raio), "cobre_escuro", .012)


class Brasao:
    """Escudo de guerra: reto em cima, em ponta embaixo e curvado para trás nos lados."""

    def __init__(self, largo, alto, curva=.55, pico=.03):
        self.largo, self.alto, self.curva, self.pico = largo, alto, curva, pico

    def meia(self, v):
        """Meia largura; v: 0 é a ponta e 1 é o alto."""
        return self.largo * (1 if v > .62 else math.sin(math.pi / 2 * (v / .62)) ** .78 if v > 0 else 0)

    def ponto(self, u, v, mais=0.0):
        x = u * self.meia(v)
        z = -self.alto * .56 + self.alto * v + self.pico * (1 - abs(u)) * v ** 6
        return Vector((x, mais - self.curva * x * x, z))

    def beira(self, encolhe=1.0, mais=0.0, n=14):
        lados = [i / n for i in range(n + 1)]
        volta = [self.ponto(-1, v) for v in lados[1:]] + [self.ponto(-1 + 2 * i / 10, 1) for i in range(1, 10)] + [self.ponto(1, v) for v in lados[:0:-1]] + [self.ponto(0, 0)]
        meio = Vector((0, 0, self.alto * .04))
        return [Vector((q.x, mais - self.curva * q.x ** 2, q.z)) for q in (meio + (p - meio) * encolhe for p in volta)]

    def chapa(self, material, encolhe=1.0, mais=0.0, grossura=.03):
        meio = self.alto * .04

        def conta(u, v):
            p = self.ponto(-1 + 2 * u, max(v, .004))
            x, z = p.x * encolhe, meio + (p.z - meio) * encolhe
            return Vector((x, mais - self.curva * x * x, z))
        return folha(conta, material, grossura, 24, 26)


def semente_e_folhas(escala, y, folhas_, semente, z=.03):
    """O brasão do povo: a semente da árvore-mãe entre duas folhas."""
    bm = b.gomos(.050 * escala, .082 * escala, 6)
    bm.transform(Matrix.Translation((0, y, z + .02 * escala)) @ Matrix.Diagonal((1, .62, 1, 1)))
    por(bm, semente)
    for l in (1, -1):
        for giro, tam in ((58, 1.0), (108, .8)):
            bm = e.lamina([(-.004, .0), (.036, .06), (.034, .12), (0, .19), (-.034, .12), (-.036, .06)], .022, .012)
            bm.transform(Matrix.Translation((0, y - .004, z - .075 * escala)) @ Matrix.Rotation(math.radians(l * giro), 4, "Y") @ Matrix.Scale(escala * tam, 4) @ Matrix.Rotation(math.pi / 2, 4, "Z") @ Matrix.Translation((0, 0, .03)))
            por(bm, folhas_)


def escudo_de_ferro():
    s = Brasao(.255, .66)
    s.chapa("madeira_escura", .985, -.016, .02)
    s.chapa("verde", .97, .004, .02)
    friso(s.beira(1, .004), .024, "ferro", True)
    # Cruz de ferro por trás do brasão.
    for conta in (lambda u, v: s.ponto(0, .05 + .93 * v, .022) + Vector(((u - .5) * .058, 0, 0)), lambda u, v: Vector((x := (u - .5) * .49, .022 - s.curva * x * x, .045 + (v - .5) * .058))):
        folha(conta, "ferro_medio", .014, 16, 16)
    semente_e_folhas(.95, .040, "ferro", "fio", .045)
    for p in s.beira(1, .026)[::3]:
        cravo(p, "fio", .012)


def escudo_de_bronze():
    s = Brasao(.285, .78, .6, .06)
    s.chapa("negro_fundo", .985, -.018, .02)
    s.chapa("negro", .98, .004, .022)
    friso(s.beira(1, .006), .029, "ouro", True)
    friso(s.beira(.80, .018), .010, "ouro", True)
    semente_e_folhas(1.35, .034, "ouro", "ambar", .05)
    friso([s.ponto(0, v, .020) for v in (.03, .12, .24)], .013, "ouro")
    for u, v in ((-.86, .92), (.86, .92), (-.92, .66), (.92, .66)):
        cravo(s.ponto(u, v, .022), "ouro", .017)


class Paves(Brasao):
    """Escudo alto, quase do tamanho do Gelmo, de cantos redondos e curvado em volta do corpo."""

    def meia(self, v):
        canto = min(1, min(v, 1 - v) / .13)
        return self.largo * (.62 + .38 * math.sqrt(max(0, 1 - (1 - canto) ** 2))) * (.93 + .07 * v)

    def ponto(self, u, v, mais=0.0):
        x = u * self.meia(v)
        z = self.alto * (v - .5) + self.pico * (1 - u * u) * (2 * v - 1)
        return Vector((x, mais - self.curva * x * x, z))

    def beira(self, encolhe=1.0, mais=0.0, n=22):
        cima = [i / 8 for i in range(1, 8)]
        volta = [self.ponto(-1, i / n) for i in range(n + 1)] + [self.ponto(-1 + 2 * t, 1) for t in cima] + [self.ponto(1, 1 - i / n) for i in range(n + 1)] + [self.ponto(1 - 2 * t, 0) for t in cima]
        meio = Vector((0, 0, self.alto * .04))
        return [Vector((q.x, mais - self.curva * q.x ** 2, q.z)) for q in (meio + (p - meio) * encolhe for p in volta)]


def paves_de_bronze():
    s = Paves(.350, 1.22, .75, .045)
    s.chapa("negro_fundo", .985, -.018, .02)
    s.chapa("negro", .98, .004, .024)
    friso(s.beira(1, .006), .030, "ouro", True)
    friso(s.beira(.83, .018), .010, "ouro", True)
    # Espinha no meio, interrompida pela semente.
    for de, ate in ((.06, .30), (.80, .95)):
        friso([s.ponto(0, de + (ate - de) * t, .022) for t in (0, .5, 1)], .015, "ouro")
    semente_e_folhas(1.75, .036, "ouro", "ambar", .06)
    for v in (.17, .84):
        for l in (1, -1):
            friso([s.ponto(l * t, v + .035 * t * t, .022) for t in (.20, .45, .70)], .010, "ouro")
            cravo(s.ponto(l * .90, v, .024), "ouro", .019)
    for l in (1, -1):
        cravo(s.ponto(l * .92, .5, .024), "ouro", .019)


# ---- Vestir ----

CONJUNTO = {"cobre": (corpo_de_cobre, ombro_de_cobre, capacete_de_cobre, espada_de_cobre, escudo_de_madeira),
            "ferro": (corpo_de_ferro, ombro_de_ferro, elmo_de_ferro, espada_de_ferro, escudo_de_ferro),
            "bronze": (corpo_de_bronze, ombro_de_bronze, elmo_de_bronze, espada_de_bronze, escudo_de_bronze),
            "lanceiro": (corpo_do_lanceiro, ombro_do_lanceiro, chapeu_de_ferro, lanca_de_ferro, None),
            "lanceiro-bronze": (corpo_de_bronze, ombro_de_bronze, elmo_do_lanceiro, lanca_de_bronze, paves_de_bronze)}


def gelmo(armadura):
    """O corpo do jogo, na medida e no esqueleto do desenho."""
    antes = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(b.AQUI, "..", "godot", "modelos", "gelmo.glb"))
    novos, partes = [o for o in bpy.data.objects if o not in antes], []
    for o in novos:
        if o.type != "MESH" or o.name.split(".")[0] not in ("Corpo", "Olhos", "Cristal", "Faixa"):
            continue
        malha = o.data
        print("GELMO", o.name, [round(max(v.co[i] for v in malha.vertices), 3) for i in range(3)])
        p = bpy.data.objects.new("G" + o.name, malha)
        # Os nomes dos grupos de ossos já vêm com a malha.
        p.modifiers.new("Esqueleto", "ARMATURE").object = armadura
        if o.name.startswith("Faixa"):
            malha.materials.clear()
            malha.materials.append(M["couro_claro"])
        partes.append(p)
    for o in novos:
        bpy.data.objects.remove(o)
    return partes


def vestir(nivel, armadura, partes):
    colecao = b.nova_colecao("Guerreiro_" + nivel)
    for p in partes:
        copia = p.copy()
        copia.modifiers["Esqueleto"].object = armadura
        colecao.objects.link(copia)

    def preso(osso, encaixe, fazer, *extra):
        antes = set(colecao.objects)
        fazer(*extra)
        bpy.context.view_layer.update()
        lugar = armadura.pose.bones[osso].matrix @ armadura.data.bones[osso].matrix_local.inverted() @ encaixe if osso else encaixe
        for o in set(colecao.objects) - antes:
            o.matrix_world = lugar @ o.matrix_world
    corpo, ombro, elmo, espada, escudo = CONJUNTO[nivel]
    preso("barriga", DO_CORPO, corpo)
    preso("cabeca", DO_CORPO, elmo)
    for l, s in ((1, "_d"), (-1, "_e")):
        preso("ombro" + s, DO_CORPO, ombro, l)
        if nivel in PESADOS:
            preso("antebraco" + s, DO_CORPO, bracadeira, l)
            preso("canela" + s, DO_CORPO, bota, l)
        if nivel == "lanceiro":
            preso("braco" + s, DO_CORPO, manga, l)
    preso("mao_d", e.na_mao(1), espada)
    punho = armadura.pose.bones["antebraco_e"].tail
    if escudo is paves_de_bronze:
        preso(None, c.arma_em(punho + Vector((-.10, .17, .10)), (-.42, 1, .03), (.02, 0, 1)), escudo)
    elif escudo:
        preso(None, c.arma_em(punho + Vector((-.06, .13, .03)), (-.42, 1, .06), (.03, 0, 1)), escudo)
    b.esconder(colecao)
    return colecao


def posar(armadura, lanca=False, escudo=True):
    armadura.animation_data_create()
    armadura.animation_data.action = bpy.data.actions.new("pose")
    p = g.Pose(armadura)
    p.girar("barba", x=10)
    g.fechar_mao(p, 1, 1)
    p.girar("braco_e", x=22 if escudo else 6, y=16 if escudo else 12)
    p.girar("antebraco_e", x=58 if escudo else 20)
    g.fechar_mao(p, -1, 1 if escudo else .35)
    g.em_pe(p, .165, .03)
    # A lâmina abre para fora, sem passar na frente do rosto; a lança fica em pé.
    punho = c.arma_em((.64, .30, .66), (0, 1, 0), (.07, .02, 1)) if lanca else c.arma_em((.64, .27, .57), (0, 1, -.2), (.34, .22, 1))
    c.Alcance(armadura, p, 1).buscar(punho.translation, punho.to_3x3() @ Vector((0, 0, 1)), None)
    p.gravar(1)
    bpy.context.scene.frame_set(1)
    bpy.context.view_layer.update()


def anoitecer():
    mundo = bpy.context.scene.world.node_tree.nodes["Background"]
    mundo.inputs[0].default_value, mundo.inputs[1].default_value = b.linear("2a3d66"), .4
    for o in bpy.data.objects:
        if o.type == "LIGHT":
            o.data.energy *= .2
            o.data.color = b.linear("8fb0ff")[:3]
    bsdf = M["ambar"].node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Emission Strength"].default_value = 1.6


def fotografar(cam, nome, alvo, *resto):
    """Só o grupo da foto aparece; os outros ficariam pequenos no fundo."""
    for o in bpy.context.scene.collection.all_objects:
        if o.instance_type == "COLLECTION":
            o.hide_render = (o.location.xy - Vector(alvo).xy).length > 9
    b.tirar(cam, nome, alvo, *resto)


def principal():
    args = sys.argv[sys.argv.index("--") + 1:]
    b.PASTA, b.PREVIA = os.path.abspath(args[0]), "previa" in args
    fotos = [a for a in args[1:] if a not in ("previa", "espadas", "lancas")] or ["fila", "costas", "perto", "todos", "longe", "noite"]
    grupos = [a for a in ("espadas", "lancas") if a in args] or ["espadas", "lancas"]
    os.makedirs(b.PASTA, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    materiais()
    cam = b.cenario()
    poses = {}
    for modo in ((False, True), (True, False), (True, True)):
        poses[modo] = g.criar_esqueleto()
        poses[modo].hide_render = True
        posar(poses[modo], *modo)
    partes = gelmo(poses[False, True])
    colecoes = {n: vestir(n, poses[n.startswith("lanceiro"), n != "lanceiro"], partes) for n in NIVEIS}
    E = g.ESCALA
    quais = {"espadas": ("guerreiros", NIVEIS[:3]), "lancas": ("lanceiros", NIVEIS[3:])}
    for k, grupo in enumerate(grupos):
        nome, tipos = quais[grupo]
        meio = (len(tipos) - 1) / 2
        for i, n in enumerate(tipos):
            b.copia(colecoes[n], ((meio - i) * 2 + 25 * k, 0, 0), 0, E)
            b.copia(colecoes[n], ((meio - i) * 2 + 25 * k, -30, 0), 180, E)
        if "fila" in fotos:
            fotografar(cam, nome, (25 * k + .06, 0, .98), 0, 11.2, .9, 62, (1800, 900))
        if "costas" in fotos:
            fotografar(cam, nome + "-costas", (25 * k + .06, -30, .98), 0, 11.2, 1.4, 62, (1800, 900))
        if "perto" in fotos:
            for i, n in enumerate(tipos):
                b.copia(colecoes[n], (-60 + i * 20, 30 * k, 0), 0, E)
                fotografar(cam, ("" if "lanceiro" in n else "guerreiro-") + n, (-60 + i * 20, 30 * k, 1.12), 20, 5.9, .45, 62, (1100, 1200))
    if "todos" in fotos:
        for i, n in enumerate(("cobre", "lanceiro", "ferro", "bronze", "lanceiro-bronze")):
            b.copia(colecoes[n], ((2 - i) * 1.95, 30, 0), 0, E)
        fotografar(cam, "soldados", (-.15, 30, .98), 0, 19, 1.6, 62, (2000, 760))
    if "longe" in fotos or "noite" in fotos:
        for k in range(15):
            b.copia(colecoes[NIVEIS[(k * 2 + k // 5) % 5]], ((k % 5 - 2) * 2.0 + .5 * (k // 5 % 2), (k // 5 - 1) * 2.3 + 60, 0), (-25, 10, 40, -10, 25)[(k * 3) % 5], E)
    if "longe" in fotos:
        fotografar(cam, "soldados-longe", (0, 60, .4), 12, 12, 11, 50, (1600, 1000))
    if "noite" in fotos:
        anoitecer()
        for k, grupo in enumerate(grupos):
            fotografar(cam, quais[grupo][0] + "-noite", (25 * k + .06, 0, .98), 0, 11.2, .9, 62, (1800, 900))
        fotografar(cam, "soldados-noite-longe", (0, 60, .4), 12, 12, 11, 50, (1600, 1000))


if __name__ == "__main__":
    principal()
