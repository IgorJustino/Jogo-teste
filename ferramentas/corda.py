"""Bancada de corda e tecido (2x2 lugares), de troncos e tábuas: a máquina atrás, a calha de folhas na frente à esquerda e o Gelmo à direita.

blender --background --factory-startup --python ferramentas/corda.py -- pasta [corda|tecido|costas|lado|estados|giro|video-corda|video-tecido] [parte/total]
blender --background --factory-startup --python ferramentas/corda.py -- godot/modelos/bancada.glb
Mesmas medidas de armazem.py: um bloco do jogo tem 2 unidades. A origem é o lugar do Gelmo, virado para +Y.
Cada peça que gira é um objeto com a origem no próprio eixo: o jogo só precisa girar o nó.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import armazem as z
import equipamentos as e
import gelmo as g

GELMO = 2
VOLTA = 2.0  # Segundos por volta da manivela.
EIXO = Vector((g.MANIVELA_X * GELMO, 2.28, g.MANIVELA_Z * GELMO))  # Roda grande; a manivela fica no mesmo eixo, na frente.
PUNHO_Y, PUNHO_R = g.MANIVELA_Y * GELMO, g.MANIVELA_R * GELMO
GRANDE, PEQUENA = .72, .36
CARRETEL = Vector((-1.85, 2.28, 2.78))
ROLO = Vector((-1.78, 1.85, EIXO.z))
ROLO_MEIO = .86  # Metade do comprimento do rolo entre os mancais.
DENTE = .2  # Raio do círculo dos dentes de pau, igual nas duas rodas: uma volta por volta.
CONTATO = EIXO.x - DENTE
MESA = 1.0
FRENTE = 1.42  # Pernas da frente.
CALHA = Vector((-2, .05, 0))
BAMBU, BAMBU_NO, CORDA, CORDA_ESCURA = "cdb572", "9a8142", "d2ab66", "a97f42"
MADEIRA, CLARA, ESCURA, ESTRUTURA = "9a6a3c", "c49460", "6f4a2a", "85592f"
PANO, PANO_CLARO, FAIXA = "5a5029", "756a3a", "ab5a28"
TRONCO = "80604a"  # Mais clara que a casca do armazém: os troncos finos ficam quase pretos na sombra.


# ---- Formas ----

def redondo(raio, y=0, n=40):
    return [Vector((math.sin(k * math.tau / n) * raio, y, math.cos(k * math.tau / n) * raio)) for k in range(n)]


def bambu(p, a, b, r, gomo=.62):
    """Vara com nós salientes e cada gomo num tom."""
    a, b = Vector(a), Vector(b)
    n = max(1, round((b - a).length / gomo))
    for k in range(n):
        de, ate = a.lerp(b, k / n), a.lerp(b, (k + 1) / n)
        tinta = BAMBU if k % 2 else "c4aa66"
        p.por(e.tubo([de, de.lerp(ate, .08), de.lerp(ate, .5), de.lerp(ate, .92), ate], [r * 1.02, r * .97, r * .93, r * .97, r * 1.02], 14), tinta, contraste=.2)
        if k:
            rumo = (b - a).normalized() * r * .16
            p.por(e.tubo([de - rumo, de, de + rumo], [r * 1.02, r * 1.14, r * 1.02], 14), BAMBU_NO, contraste=.2)


def tronco(nome, casca, meio, r0, r1, semente, curva=None, galhos=()):
    """Tronco ao longo de X, de -meio a meio, com casca sulcada, pontas serradas à vista e tocos de galho.
    curva(x) sobe o miolo. galhos: (x, ângulo em volta). Devolve casca e cortes."""
    fase, n, passos = random.Random(semente).uniform(0, 40), 40, max(10, round(meio * 26))
    curva = curva or (lambda x: 0)

    def raio(a, x):
        r = r0 + (r1 - r0) * (x + meio) / (2 * meio)
        u, v = math.cos(a), math.sin(a)
        grande = noise.noise(Vector((u * 1.1, v * 1.1, x * .9 + fase)))
        sulco = abs(noise.noise(Vector((u * 3.4, v * 3.4, x * .8 + fase))))
        no = sum(max(0, 1 - math.hypot((x - gx) / .16, ((a - ga + math.pi) % math.tau - math.pi) / .8)) for gx, ga in galhos)
        return r * (1 + .1 * grande - .12 * (1 - min(1, sulco * 4.5)) + .22 * no)

    def ponto(x, a, r):
        return (x, math.cos(a) * r, math.sin(a) * r + curva(x))

    def por_casca(p):
        bm, aneis = bmesh.new(), []
        for k in range(passos + 1):
            x = -meio + 2 * meio * k / passos
            aneis.append([bm.verts.new(ponto(x, q * math.tau / n, raio(q * math.tau / n, x))) for q in range(n)])
        for lado, borda in ((-1, 0), (1, len(aneis))):
            aneis.insert(borda, [bm.verts.new(ponto(lado * (meio + .004), q * math.tau / n, raio(q * math.tau / n, lado * meio) * .87)) for q in range(n)])
        for a, b in zip(aneis, aneis[1:]):
            for q in range(n):
                bm.faces.new((a[q], a[(q + 1) % n], b[(q + 1) % n], b[q]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        p.por(bm, TRONCO, contraste=.14, vinco=55)
        for gx, ga in galhos:
            fora = Vector((.35, math.cos(ga), math.sin(ga))).normalized()
            de = Vector(ponto(gx, ga, raio(ga, gx) * .7))
            p.por(e.tubo([de, de + fora * .07, de + fora * .15], [.075, .062, .056], 14), TRONCO, contraste=.14)

    def disco(p, centro, fora, r):
        """Corte com os anéis de crescimento."""
        eixo = fora.orthogonal().normalized()
        outro = fora.cross(eixo)
        bm, voltas = bmesh.new(), 22
        aneis = [[bm.verts.new(centro + (eixo * math.cos(i * math.tau / 32) + outro * math.sin(i * math.tau / 32)) * r(k / voltas) + fora * .006 * k / voltas) for i in range(32)] for k in range(voltas, 0, -1)]
        for a, b in zip(aneis, aneis[1:]):
            for i in range(32):
                bm.faces.new((a[i], a[(i + 1) % 32], b[(i + 1) % 32], b[i]))
        bm.faces.new(aneis[-1])
        bm.normal_update()
        if sum((f.normal.dot(fora) for f in bm.faces)) < 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces)
        fim = r(1)
        p.por(bm, lambda f: z.ANEL if int((f.calc_center_median() - centro).length / fim * voltas) % 5 == 4 else z.MIOLO, contraste=.05)

    def cortes(p):
        for lado in (-1, 1):
            disco(p, Vector((lado * (meio + .004), 0, curva(lado * meio))), Vector((lado, 0, 0)), lambda q, l=lado: q * .88 * (r1 if l > 0 else r0))
        for gx, ga in galhos:
            fora = Vector((.35, math.cos(ga), math.sin(ga))).normalized()
            disco(p, Vector(ponto(gx, ga, raio(ga, gx) * .7)) + fora * .154, fora, lambda q: q * .05)
    return [z.malha(nome, casca, por_casca), z.malha(nome + "_corte", bpy.data.materials["liso"], cortes)]


def amarra(p, centro, a, b, ra, rb):
    """Corda em X no encontro de duas varas, de rumos a e b."""
    a, b, centro = Vector(a).normalized(), Vector(b).normalized(), Vector(centro)
    fora = a.cross(b).normalized()
    for sinal in (1, -1):
        rumo = (a + b * sinal).normalized()
        largo = fora.cross(rumo)
        for d in (-1, 0, 1):
            volta = [centro + largo * d * .045 + rumo * math.cos(t) * (ra + rb) * .82 + fora * math.sin(t) * (ra + rb + .015) for t in (i * math.tau / 14 for i in range(14))]
            p.por(e.tubo(volta, [.026] * 14, 8, True), CORDA, contraste=.25)


def pe_de_pedra(p, x, y, semente, tam=(.62, .56, .5)):
    bm = g.pedra((x, y, .14), tam, semente, 3, 9, (.7, .94))

    def cor(f):
        c = f.calc_center_median()
        quanto = f.normal.z + .7 * noise.noise(c * 2.6 + Vector((semente, 0, 0)))
        return "7f9440" if quanto > .92 else "93a552" if quanto > .84 else "98989a"
    p.por(bm, cor, contraste=.25, vinco=28)


def altura_da_viga(x):
    s = (x + .95) / 2.0
    return 3.42 + .34 * (1 - s * s) + .1 * max(0, abs(s) - .75) / .25


def musgo(p, meio, comprido, sorte):
    """Tufo baixo e macio, com folhinhas espetadas."""
    for _ in range(int(comprido * 150)):
        d = sorte.uniform(-comprido, comprido)
        y = sorte.uniform(-.13, .13)
        q = Vector((meio + d, 2.7 + y, altura_da_viga(meio + d) + .13 - 1.9 * y * y))
        r = sorte.uniform(.035, .065) * (1.1 - .6 * abs(d) / comprido)
        bm = g.bola((0, 0, 0), 1, 2)
        bmesh.ops.transform(bm, matrix=Matrix.Translation(q) @ Matrix.Diagonal((r * 1.3, r * 1.1, r * .7, 1)), verts=bm.verts)
        p.por(bm, sorte.choice(("7c9440", "8ea34c", "6d873a", "9bb058")), contraste=.3)


def roda(p, raio, raios, meia, grossa):
    """Aro em gomos, raios que afinam para fora e o encontro deles amarrado com corda."""
    dentro = raio - grossa
    p.por(e.barra(redondo(raio - grossa / 2, n=48), [(meia, grossa / 2)] * 48, (0, 1, 0), True), MADEIRA, contraste=.25)
    for lado in (-1, 1):
        p.por(e.tubo(redondo(raio - .015, lado * meia * .86, 48), [.022] * 48, 8, True), CLARA, contraste=.25)
    for k in range(raios):
        a = k * math.tau / raios
        rumo, lado = Vector((math.sin(a), 0, math.cos(a))), Vector((math.cos(a), 0, -math.sin(a)))
        larga = .075 * raio / .72 + .015
        p.por(e.barra([rumo * .08, rumo * dentro * .55, rumo * (raio - grossa * .5)], [(larga, .05), (larga * .8, .043), (larga * .66, .04)], lado), CLARA if k % 2 else "b98754", contraste=.25)
        # A emenda do aro cai entre dois raios.
        b = a + math.pi / raios
        meio = Vector((math.sin(b), 0, math.cos(b))) * (raio - grossa / 2)
        giro = Matrix.Rotation(b, 3, "Y")
        for d in (-.05, 0, .05):
            volta = [meio + giro @ Vector((d, math.sin(t) * (meia + .02), math.cos(t) * (grossa / 2 + .018))) for t in (i * math.tau / 12 for i in range(12))]
            p.por(e.tubo(volta, [.021] * 12, 8, True), CORDA, contraste=.25)
    p.por(e.tubo([(0, -meia * 1.5, 0), (0, 0, 0), (0, meia * 1.5, 0)], [.13 * (raio / .72) ** .5] * 3, 18), ESCURA, contraste=.25)


def eixo_de_pau(p, y0, y1, r):
    p.por(e.tubo([(0, y0, 0), (0, (y0 + y1) / 2, 0), (0, y1, 0)], [r] * 3, 16), CLARA, contraste=.2)


# ---- Peças que giram ----
# contraste=0 onde a peça é escura e lisa: a luz pintada giraria junto e o pano piscaria.

def manivela(p):
    """Origem no eixo, à altura da roda grande. O punho fica na frente, onde a mão do Gelmo passa."""
    frente = PUNHO_Y - EIXO.y
    braco = frente + .17
    eixo_de_pau(p, braco - .05, .42, .072)
    p.por(e.barra([(0, braco, -.1), (0, braco, PUNHO_R * .5), (0, braco, PUNHO_R + .06)], [(.09, .05), (.075, .042), (.085, .048)], (1, 0, 0)), CLARA, contraste=.25)
    p.por(e.tubo([(0, braco - .1, 0), (0, braco, 0)], [.06, .075], 14), "77736c", contraste=.25)
    p.por(e.tubo([(0, braco + .03, PUNHO_R), (0, frente, PUNHO_R), (0, frente - .16, PUNHO_R)], [.05, .062, .056], 14), "e0a65c", contraste=.2)
    # Coroa: disco com oito dentes de pau virados para a máquina.
    y = ROLO.y - DENTE - EIXO.y
    p.por(e.tubo([(0, y - .2, 0), (0, y - .15, 0), (0, y - .1, 0)], [.24, .26, .24], 32), ESCURA, contraste=.25)
    for k in range(8):
        a = k * math.tau / 8
        d = Vector((math.sin(a) * DENTE, 0, math.cos(a) * DENTE))
        p.por(e.tubo([d + Vector((0, y - .12, 0)), d + Vector((0, y, 0)), d + Vector((0, y + .1, 0))], [.042, .042, .03], 12), "dcb87c", contraste=.2)


def lanterna(p):
    """Roda de dentes do rolo, no eixo X: desliza e solta quando a máquina faz corda."""
    for x in (-.14, .14):
        p.por(e.tubo([(x - .03, 0, 0), (x + .03, 0, 0)], [.25, .25], 32), ESCURA, contraste=.25)
    for k in range(8):
        a = (k + .5) * math.tau / 8
        d = Vector((0, math.cos(a) * DENTE, math.sin(a) * DENTE))
        p.por(e.tubo([d + Vector((-.14, 0, 0)), d + Vector((.14, 0, 0))], [.036, .036], 12), "dcb87c", contraste=.2)


def rolo(p):
    p.por(e.tubo([(-ROLO_MEIO - .3, 0, 0), (0, 0, 0), (CONTATO - ROLO.x + .16, 0, 0)], [.07] * 3, 16), CLARA, contraste=0)
    p.por(e.tubo([(-ROLO_MEIO + .04, 0, 0), (0, 0, 0), (ROLO_MEIO - .04, 0, 0)], [.13, .135, .13], 20), "b98754", contraste=0)
    for k in range(4):
        a = k * math.tau / 4
        d = Vector((0, math.cos(a), math.sin(a))) * .128
        p.por(e.barra([d + Vector((-ROLO_MEIO + .1, 0, 0)), d + Vector((ROLO_MEIO - .1, 0, 0))], [(.018, .018)] * 2, (0, 0, 1)), ESCURA, contraste=0)


def roda_pequena(p):
    roda(p, PEQUENA, 5, .085, .11)
    eixo_de_pau(p, -.72, .42, .06)
    p.por(e.tubo([(0, -.76, 0), (0, -.7, 0)], [.05, .085], 14), ESCURA, contraste=.2)


# ---- Produto ----

def novelo(p, camadas=5):
    """Corda enrolada: anéis com a torção à vista, no eixo Y, na frente da roda pequena."""
    sorte = random.Random(4)
    for c in range(camadas):
        r = .125 + c * .092
        for v in range(4):
            y = -.6 + v * .1 + (.03 if c % 2 else 0)
            n = max(18, int(r * 110))
            fase = sorte.uniform(0, 6)
            for fio in (0, math.pi):
                pontos = []
                for i in range(n):
                    a = i * math.tau / n
                    t = fase + fio + a * round(r * 38)
                    q = r + math.cos(t) * .022
                    pontos.append(Vector((math.sin(a) * q, y + math.sin(t) * .022, math.cos(a) * q)))
                # A curva por dois fios dá a trança; só a camada de fora e as faces aparecem.
                if c == camadas - 1 or v in (0, 3):
                    p.por(e.tubo(pontos, [.034] * n, 6, True), CORDA if fio else "c39a54", contraste=.3)


def vulto_do_novelo(p):
    """Só o contorno da corda pronta: uma casca, para a transparência não empilhar."""
    perfil = [(.1, -.63)] + [(.125 + c * .092 + math.cos(a) * .05, -.6 - math.sin(a) * .05) for c in range(5) for a in (2.6, 1.57, .5)]
    perfil += [(.493 + math.cos(a) * .055, -.6 + v * .1 + math.sin(a) * .05) for v in range(4) for a in (-.6, 0, .6)] + [(.1, -.25)]
    bm, n = bmesh.new(), 56
    aneis = [[bm.verts.new((math.sin(k * math.tau / n) * r, y, math.cos(k * math.tau / n) * r)) for k in range(n)] for r, y in perfil]
    for a, b in zip(aneis, aneis[1:]):
        for k in range(n):
            bm.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    p.por(bm, CORDA, contraste=.3)


def pano(p):
    """Tecido enrolado no rolo, com duas faixas laranja, a trama em sulcos e a ponta solta."""
    meio, n, volta = ROLO_MEIO - .1, 96, 40

    def tinta(x):
        d = abs(abs(x) - meio * .66)
        return FAIXA if d < .07 else PANO_CLARO if d < .11 else PANO
    bm, aneis = bmesh.new(), []
    for i in range(n + 1):
        x = -meio + 2 * meio * i / n
        r = .355 + (.008 if i % 2 else 0) + .008 * noise.noise(Vector((x * 3, 0, 1))) - (.03 if i in (0, n) else 0)
        # A última volta do pano fica por cima da anterior: um degrau.
        aneis.append([bm.verts.new((x, math.cos(a) * q, math.sin(a) * q)) for a, q in ((k * math.tau / volta, r + .022 * k / volta) for k in range(volta))])
    for a, b in zip(aneis, aneis[1:]):
        for k in range(volta):
            bm.faces.new((a[k], a[(k + 1) % volta], b[(k + 1) % volta], b[k]))
    for borda in (aneis[0], aneis[-1]):
        bm.faces.new(borda)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    p.por(bm, lambda f: tinta(f.calc_center_median().x) if len(f.verts) == 4 else "453d20", contraste=0, vinco=40)
    for x in (-meio - .004, meio + .004):
        espiral = [Vector((x, math.cos(t) * (.13 + t * .0125), math.sin(t) * (.13 + t * .0125))) for t in (i * .35 for i in range(50))]
        p.por(e.tubo(espiral, [.012] * 50, 6), PANO_CLARO, contraste=0)


def folhagem(a):
    """Monte de folhas da calha; o jogo o levanta aos poucos."""
    sorte = random.Random(12)
    pontos = []
    for k in range(64):
        x, y = sorte.uniform(-.62, .62), sorte.uniform(-.46, .46)
        alto = .34 * max(0, 1 - (x / .78) ** 2) * max(0, 1 - (y / .62) ** 2) + sorte.uniform(-.03, .05)
        pontos.append((alto, x, y))
    for alto, x, y in sorted(pontos):
        a.por(sorte.choice(a.folhas), (x, y, alto), sorte.uniform(0, 360), Matrix.Rotation(sorte.uniform(-.45, .45), 4, "X") @ Matrix.Rotation(sorte.uniform(-.4, .4), 4, "Y") @ Matrix.Scale(.62, 4))
    a.por(a.fundo["folha"], (0, 0, -.02), 0, Matrix.Diagonal((.72, .54, 1, 1)))


# ---- Correia ----

def correia():
    """Pontos da correia cruzada, na ordem em que ela corre. Os dois lances passam um na frente do outro."""
    G, P = Vector((EIXO.x, 0, EIXO.z)), Vector((CARRETEL.x, 0, CARRETEL.z))
    R, r = GRANDE + .02, PEQUENA + .02
    linha = P - G
    d, b = linha.length, math.atan2(linha.z, linha.x)
    abre = math.acos((R + r) / d)

    def em(c, raio, a):
        return Vector((c.x + raio * math.cos(a), 0, c.z + raio * math.sin(a)))
    pontos = []
    # Em volta da grande, pelo lado de fora; depois o lance, a pequena no outro sentido e o lance de volta.
    n = 60
    for i in range(n):
        pontos.append(em(G, R, b + abre + (math.tau - 2 * abre) * i / (n - 1)))
    fim = b + math.tau - abre
    chega = fim + math.pi
    for i in range(1, 24):
        q = pontos[n - 1].lerp(em(P, r, chega), i / 24)
        q.y = -.05 * math.sin(math.pi * i / 24)
        pontos.append(q)
    arco = math.tau - 2 * abre
    for i in range(40):
        pontos.append(em(P, r, chega - arco * i / 39))
    de, ate = pontos[-1].copy(), pontos[0].copy()
    for i in range(1, 24):
        q = de.lerp(ate, i / 24)
        q.y = .05 * math.sin(math.pi * i / 24)
        pontos.append(q)
    return [q + Vector((0, EIXO.y, 0)) for q in pontos]


def fita_da_correia(p):
    pontos = correia()
    p.por(e.barra(pontos, [(.085, .024)] * len(pontos), (0, 1, 0), True), "7a3f22", contraste=.2)


def pontos_da_costura(quanto, passo=.17):
    """Onde ficam os pontos claros da costura depois de a correia andar 'quanto'. É o que mostra que ela corre."""
    ps = correia()
    ps.append(ps[0])
    somas = [0]
    for a, b in zip(ps, ps[1:]):
        somas.append(somas[-1] + (b - a).length)
    total, saida = somas[-1], []
    # Uma volta da roda anda um número inteiro de pontos: o laço fecha sem salto.
    volta = math.tau * (GRANDE + .02)
    n = min(range(round(total / passo) - 12, round(total / passo) + 13), key=lambda m: abs(volta * m / total - round(volta * m / total)))
    i = 0
    for d in sorted((k * total / n + quanto) % total for k in range(n)):
        while somas[i + 1] < d:
            i += 1
        rumo = (ps[i + 1] - ps[i]).normalized()
        lugar = ps[i].lerp(ps[i + 1], (d - somas[i]) / (somas[i + 1] - somas[i]))
        lado = Vector((0, 1, 0))
        lado = (lado - rumo * lado.dot(rumo)).normalized()
        saida.append(Matrix.Translation(lugar) @ Matrix((rumo, lado, rumo.cross(lado))).transposed().to_4x4())
    return saida


# ---- A parte parada ----

def armacao(a, madeira, liso, pedra):
    sorte = random.Random(3)
    fundo_y = 2.7
    pes = {-1: -2.53, 1: .6}
    topo = {-1: -2.42, 1: .48}

    def pedras(p):
        for k, (x, y) in enumerate(((pes[-1], fundo_y), (pes[1], fundo_y), (pes[-1], FRENTE), (pes[1], FRENTE))):
            pe_de_pedra(p, x, y, 11 + k, (.44, .34, .44) if y > 2 else (.38, .34, .36))

    a.por(z.malha("pedras", pedra, pedras), (0, 0, 0))
    casca = bpy.data.materials["casca"]
    grosso, fino, perna = .175, .14, .14

    def de_pe(nome, x0, x1, y, h0, h1, r0, r1, semente, galhos=()):
        de, ate = Vector((x0, y, h0)), Vector((x1, y, h1))
        a.por(tronco(nome, casca, (ate - de).length / 2, r0, r1, semente, galhos=galhos), (de + ate) / 2, 0, (ate - de).to_track_quat("X", "Y").to_matrix().to_4x4())

    # Postes de trás e pernas da frente: troncos com casca, mais grossos embaixo.
    de_pe("poste_e", pes[-1], topo[-1], fundo_y, .2, 3.5, grosso, fino, 31, ((.72, 2.6),))
    de_pe("poste_d", pes[1], topo[1], fundo_y, .2, 3.5, grosso, fino, 32, ((-.1, .7), (1.0, 3.6)))
    for lado in (-1, 1):
        de_pe(f"perna{lado}", pes[lado], pes[lado], FRENTE, .2, MESA - .12, perna, perna * .92, 35 + lado)

    # Tábuas pregadas na frente dos postes.
    frente = fundo_y - fino - .045
    for k, (h, alta) in enumerate(((CARRETEL.z, .24), (EIXO.z, .24), (.6, .2))):
        a.por(z.caixa_gasta(f"regua{k}", madeira, (3.56 - .12 * (k % 2), alta, .085), .016, 350 + k, MADEIRA if k % 2 else ESTRUTURA, CLARA, .06), (-.965 + .03 * k, frente, h), 180 * (k % 2),
              Matrix.Rotation(math.radians((.8, -.6, .5)[k]), 4, "Y") @ Matrix.Rotation(math.pi / 2, 4, "X"))

    def cordas(p):
        for lado in (-1, 1):
            # X justo no encontro com a viga, e voltas no poste, na altura da mesa.
            topo_ = Vector((topo[lado], fundo_y, 3.45))
            for sinal in (1, -1):
                rumo, largo = Vector((1, 0, sinal)).normalized(), Vector((-sinal, 0, 1)).normalized()
                for d in (-1, 0, 1):
                    p.por(e.tubo([topo_ + largo * d * .046 + rumo * math.cos(q) * .215 + Vector((0, math.sin(q) * (.176 - .006 * abs(d)), 0)) for q in (i * math.tau / 16 for i in range(16))], [.026] * 16, 8, True), CORDA, contraste=.25)
            for k in range(4):
                p.por(e.tubo([Vector((pes[lado] + math.cos(q) * .182, fundo_y + math.sin(q) * .182, .72 + k * .048)) for q in (i * math.tau / 18 for i in range(18))], [.026] * 18, 8, True), CORDA, contraste=.25)
    a.por(z.malha("cordas", liso, cordas), (0, 0, 0))

    # A viga é um tronco arqueado, com as pontas serradas.
    a.por(tronco("viga", casca, 2.0, .165, .14, 41, lambda x: altura_da_viga(x - .95), ((-1.15, 1.2), (1.3, 2.4))), (-.95, fundo_y, 0))

    def verde(p):
        musgo(p, -1.75, .5, sorte)
        musgo(p, .15, .36, sorte)
    a.por(z.malha("musgo", liso, verde), (0, 0, 0))

    # Mesa: três tábuas gastas sobre duas travessas.
    for k, y in enumerate((1.32, 1.63, 1.94)):
        a.por(z.caixa_gasta(f"mesa{k}", madeira, (3.72 - .06 * (k % 2), .3, .11), .016, 300 + k, MADEIRA, CLARA, .06), (-.95 + .02 * k, y, MESA - .055), 180 * (k % 2))
    for k, x in enumerate((-2.53, .6)):
        a.por(z.caixa_gasta(f"apoio{k}", madeira, (1.5, .15, .13), .014, 310 + k, ESCURA, MADEIRA, .07), (x, 1.95, MESA - .175), 90)

    def pregos(p):
        for x in (-2.5, .6):
            for y in (1.32, 1.63, 1.94):
                p.por(g.bola((x, y, MESA + .004), .032, 2), "8c8a84")
        for lado in (-1, 1):
            for h in (CARRETEL.z, EIXO.z, .6):
                x = pes[lado] + (topo[lado] - pes[lado]) * (h - .2) / 3.2
                for d in (-.055, .055):
                    p.por(g.bola((x + d * .6, frente - .045, h + d), .03, 2), "8c8a84")

    def mancais(p):
        # Forquilhas do rolo.
        for x in (ROLO.x - ROLO_MEIO - .12, ROLO.x + ROLO_MEIO + .1):
            p.por(e.barra([(x, ROLO.y, MESA - .02), (x, ROLO.y, MESA + .3), (x, ROLO.y, ROLO.z + .02)], [(.2, .065), (.145, .06), (.15, .062)], (0, 1, 0)), MADEIRA, contraste=.25)
            p.por(e.tubo(redondo_x(x, ROLO, .1), [.032] * 20, 8, True), CORDA, contraste=.25)
        # Poste do eixo da manivela.
        y = 1.88
        p.por(e.barra([(EIXO.x, y, MESA - .02), (EIXO.x, y, EIXO.z - .1), (EIXO.x, y, EIXO.z + .13)], [(.15, .07), (.1, .062), (.105, .062)], (1, 0, 0)), MADEIRA, contraste=.25)
        # Mancais de trás, presos nas tábuas.
        for c in (EIXO, CARRETEL):
            p.por(e.bloco((c.x, 2.46, c.z), (.32, .1, .3), .05), ESCURA, contraste=.25)
    a.por(z.malha("pregos", liso, pregos), (0, 0, 0))
    a.por(z.malha("mancais", madeira, mancais), (0, 0, 0))

    # Calha das folhas.
    for k, (x, y, comprida, giro, tomba) in enumerate(((0, -.54, 1.62, 0, .2), (0, .54, 1.62, 0, -.2), (-.76, 0, 1.12, 90, .16), (.76, 0, 1.12, 90, -.16))):
        for h in (.2, .47):
            alarga = 1 + (h - .2) * .22
            a.por(z.caixa_gasta(f"calha{k}{h}", madeira, (comprida * alarga, .075, .27), .013, 320 + k * 2 + int(h * 10), MADEIRA if h < .3 else CLARA, CLARA, .07),
                  CALHA + Vector((x * alarga, y * alarga, h)), giro, Matrix.Rotation(tomba, 4, "X"))
    a.por(z.caixa_gasta("calha_fundo", madeira, (1.5, 1.0, .07), .01, 340, ESCURA, MADEIRA, .08), CALHA + Vector((0, 0, .1)))

    def borda(p):
        for s in (-1, 1):
            bambu(p, CALHA + Vector((-.92, s * .61, .63)), CALHA + Vector((.92, s * .61, .63)), .05, .45)
            bambu(p, CALHA + Vector((s * .84, -.7, .66)), CALHA + Vector((s * .84, .7, .66)), .05, .45)
            for t in (-1, 1):
                amarra(p, CALHA + Vector((s * .84, t * .61, .645)), (1, 0, 0), (0, 1, 0), .05, .045)
    a.por(z.malha("borda", liso, borda), (0, 0, 0))


def redondo_x(x, centro, raio, n=20):
    return [Vector((x, centro.y + math.cos(k * math.tau / n) * raio, centro.z + math.sin(k * math.tau / n) * raio)) for k in range(n)]


def alavanca(p):
    """Origem no pino, na mesa. Para um lado engata as rodas; para o outro, o rolo."""
    p.por(e.barra([(0, 0, -.04), (0, 0, .2), (0, 0, .42)], [(.045, .03), (.036, .026), (.034, .026)], (1, 0, 0)), CLARA, contraste=.2)
    p.por(g.bola((0, 0, .46), .075, 3), "7f9a45", contraste=.3)


class Bancada:
    """Monta tudo e deixa cada peça móvel como um objeto com a origem no eixo."""

    def __init__(self):
        self.a = a = z.Armazem()
        madeira, liso, pedra = (bpy.data.materials[n] for n in ("madeira", "liso", "pedrinha"))
        pele = next(n for n in liso.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        pele.inputs["Roughness"].default_value = .72
        a.em()
        armacao(a, madeira, liso, pedra)
        self.nos = {}
        for nome, material, montar in (("Manivela", madeira, manivela), ("RodaGrande", madeira, lambda p: roda(p, GRANDE, 6, .1, .15)), ("RodaPequena", madeira, roda_pequena),
                                       ("Rolo", madeira, rolo), ("Lanterna", madeira, lanterna), ("Alavanca", liso, alavanca), ("Correia", liso, fita_da_correia),
                                       ("Corda", liso, novelo), ("Tecido", liso, pano)):
            self.nos[nome] = self.no(nome, z.malha(nome, material, montar))
        for nome, tinta in (("Corda", CORDA), ("Tecido", PANO)):
            fantasma = g.criar_material("fantasma_" + nome, .22)
            fantasma.use_backface_culling = True
            self.nos["Fantasma" + nome] = o = self.no("Fantasma" + nome, z.malha("vulto", liso, vulto_do_novelo) if nome == "Corda" else self.nos[nome].data.copy())
            o.data.materials.clear()
            o.data.materials.append(fantasma)
        ponto = z.malha("ponto", liso, lambda p: p.por(e.bloco((0, 0, 0), (.09, .05, .06), .012), "e9cf98"))
        self.costura = [self.no("ponto", ponto) for _ in pontos_da_costura(0)]
        antes = len(a.feitos)
        folhagem(a)
        self.folhas = [(o, o.matrix_world.copy()) for o in a.feitos[antes:]]

    @staticmethod
    def no(nome, dado):
        o = bpy.data.objects.new(nome, dado)
        bpy.context.collection.objects.link(o)
        return o

    def estado(self, modo="corda", manivela=0.0, roda=None, rolo=None, feito=None, corda="vazio", tecido="vazio", folhas=30):
        """manivela, roda e rolo em voltas. corda e tecido: vazio, fazendo ou pronto; feito vai de 0 a 1."""
        roda = manivela if roda is None else roda
        rolo = manivela if rolo is None else rolo
        n, giro = self.nos, lambda voltas, eixo: Matrix.Rotation(voltas * math.tau, 4, eixo)
        n["Manivela"].matrix_world = Matrix.Translation(EIXO) @ giro(manivela, "Y")
        n["RodaGrande"].matrix_world = Matrix.Translation(EIXO) @ giro(roda, "Y")
        n["RodaPequena"].matrix_world = Matrix.Translation(CARRETEL) @ giro(-2 * roda, "Y")
        n["Rolo"].matrix_world = Matrix.Translation(ROLO) @ giro(-rolo, "X")
        solta = 0 if modo == "tecido" else -.3
        n["Lanterna"].matrix_world = Matrix.Translation((CONTATO - .02 + solta, ROLO.y, ROLO.z)) @ giro(-rolo, "X")
        n["Alavanca"].matrix_world = Matrix.Translation((-.5, 1.3, MESA)) @ Matrix.Rotation(math.radians(24 if modo == "tecido" else -24), 4, "Y")
        # O sentido da costura é o do aro da roda grande.
        for o, m in zip(self.costura, pontos_da_costura(-roda * math.tau * (GRANDE + .02))):
            o.matrix_world = m
        for nome, como, lugar in (("Corda", corda, n["RodaPequena"].matrix_world), ("Tecido", tecido, n["Rolo"].matrix_world)):
            cheio, vulto = n[nome], n["Fantasma" + nome]
            cheio.hide_render, vulto.hide_render = como == "vazio", como != "fazendo"
            q = 1 if como == "pronto" else .4 + .57 * (feito or 0)
            eixo = (q, 1, q) if nome == "Corda" else (1, q, q)
            cheio.matrix_world = lugar @ Matrix.Diagonal((*eixo, 1))
            # O fantasma não gira: girando, a ordem da transparência muda e ele clareia no meio da volta.
            vulto.matrix_world = Matrix.Translation(lugar.translation)
        # Sobe sem degraus: até 45 folhas, o equivalente a três cordas.
        cheia = min(1, folhas / 45)
        for o, m in self.folhas:
            o.hide_render = folhas == 0
            o.matrix_world = Matrix.Translation(CALHA + Vector((0, 0, .17 + .43 * cheia))) @ Matrix.Diagonal((.86 + .14 * cheia, .86 + .14 * cheia, .35 + .65 * cheia, 1)) @ m


def triangulos(b):
    grafo = {}
    for o in [*b.nos.values(), *b.a.feitos]:
        o.data.calc_loop_triangles()
        nome = "Folhas" if o.data.name.startswith(("folha", "fundo")) else o.name if o in b.nos.values() else "Parado"
        grafo[nome] = grafo.get(nome, 0) + len(o.data.loop_triangles)
    return grafo


# Triângulos de cada peça na versão do jogo.
LEVES = {"Manivela": 420, "RodaGrande": 760, "RodaPequena": 460, "Rolo": 160, "Lanterna": 220, "Alavanca": 90, "Correia": 520, "Corda": 640, "Tecido": 560, "Folhas": 900}
PARADAS = {"pedras": 200, "cordas": 700, "musgo": 420, "mancais": 220, "borda": 420}


def exportar(caminho):
    """Versão do jogo: a parte parada numa malha, e cada peça móvel num objeto com a origem no eixo dela."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    b = Bancada()
    b.estado("corda", 0, corda="pronto", tecido="pronto", folhas=45)
    folhas = {o for o, _ in b.folhas}
    paradas = [o for o in b.a.feitos if o not in folhas]
    bpy.context.view_layer.update()

    def leve_de(o, alvo):
        """Malha simplificada, já no lugar em que a peça está."""
        copia = e.reduzir(o, alvo, "leve")
        dado = copia.data
        dado.transform(o.matrix_world)
        bpy.data.objects.remove(copia)
        return dado

    def assado(nome, bm, cheios):
        dado = bpy.data.meshes.new(nome)
        bm.to_mesh(dado)
        bm.free()
        g.em_triangulos(dado)
        leve = bpy.data.objects.new(nome, dado)
        bpy.context.collection.objects.link(leve)
        dado.set_sharp_from_angle(angle=math.radians(42))
        for o in cheios:
            o.hide_render = False
        bpy.context.view_layer.update()
        z.assar(leve, cheios, 1024, .035)
        return leve

    bm = bmesh.new()
    for o in paradas:
        nome = o.data.name.split(".")[0]
        if nome == "pregos":
            continue  # Ficam na imagem.
        if o.data.name.startswith(("regua", "mesa", "apoio", "calha")):
            pontos = [v.co for v in o.data.vertices]
            menor, maior = (Vector([f(v[i] for v in pontos) for i in range(3)]) for f in (min, max))
            cantos = bmesh.ops.create_cube(bm, size=1)["verts"]
            bmesh.ops.transform(bm, matrix=o.matrix_world @ Matrix.Translation((menor + maior) / 2) @ Matrix.Diagonal((*((maior - menor) * .995), 1)), verts=cantos)
        else:
            bm.from_mesh(leve_de(o, PARADAS.get(nome, 60 if nome.endswith("_corte") else 460 if nome == "viga" else 240)))
    parado = assado("Parado", bm, paradas)

    # As peças móveis dividem uma imagem: ficam lado a lado enquanto ela é assada.
    distante, bm, cheios, faixas = 12, bmesh.new(), [], []
    for k, (nome, alvo) in enumerate(LEVES.items()):
        longe = Matrix.Translation((0, 100 + k * distante, 0))
        if nome == "Folhas":
            uniao = bmesh.new()
            for o, m in b.folhas:
                parte = o.data.copy()
                parte.transform(m)
                uniao.from_mesh(parte)
                o.matrix_world = longe @ m
                cheios.append(o)
            dado = bpy.data.meshes.new("uniao")
            uniao.to_mesh(dado)
            junto = b.no("uniao", dado)
            bpy.context.view_layer.update()
            dado = leve_de(junto, alvo)
            bpy.data.objects.remove(junto)
        else:
            o = b.nos[nome]
            o.matrix_world = Matrix.Identity(4)
            bpy.context.view_layer.update()
            fonte = b.no("vulto", z.malha("vulto", bpy.data.materials["liso"], vulto_do_novelo)) if nome == "Corda" else o
            meio = Vector((0, EIXO.y, 0)) if nome == "Correia" else Vector()
            dado = leve_de(fonte, alvo)
            if fonte != o:
                bpy.data.objects.remove(fonte)
            o.matrix_world = longe @ Matrix.Translation(-meio)
            dado.transform(Matrix.Translation(-meio))
            cheios.append(o)
        dado.transform(longe)
        bm.from_mesh(dado)
        faixas.append((nome, 100 + k * distante))
    juntas = assado("Girando", bm, cheios)
    lugares = {"Manivela": EIXO, "RodaGrande": EIXO, "RodaPequena": CARRETEL, "Rolo": ROLO, "Lanterna": Vector((CONTATO - .02, ROLO.y, ROLO.z)), "Alavanca": Vector((-.5, 1.3, MESA)),
               "Correia": Vector((0, EIXO.y, 0)), "Corda": CARRETEL, "Tecido": ROLO, "Folhas": CALHA + Vector((0, 0, .17))}
    prontos = [parado]
    for nome, y in faixas:
        dado = juntas.data.copy()
        bm = bmesh.new()
        bm.from_mesh(dado)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if abs(v.co.y - y) > distante / 2], context="VERTS")
        bm.to_mesh(dado)
        bm.free()
        dado.transform(Matrix.Translation((0, -y, 0)))
        for o in [o for o in bpy.data.objects if o.name == nome]:
            o.name = "cheio" + nome
        o = b.no(nome, dado)
        dado.name = nome
        o.location = lugares[nome]
        prontos.append(o)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in prontos:
        o.hide_render = False
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_apply=True, export_animations=False,
                              export_tangents=True, export_vertex_color="NONE", export_cameras=False, export_lights=False)
    contas = {o.name: sum(len(f.vertices) - 2 for f in o.data.polygons) for o in prontos}
    print("BANCADA", contas, sum(contas.values()))


def principal():
    if sys.argv[-1].endswith(".glb"):
        exportar(os.path.abspath(sys.argv[-1]))
        return
    pasta, pedida, *resto = sys.argv[sys.argv.index("--") + 1:]
    prefixo = os.path.join(pasta, "corda-" + pedida)
    cena, armadura, corpo, metal, camera, texto, foto = e.estudio(prefixo)
    texto.hide_render = True
    luzes = sorted((o.data for o in cena.objects if o.type == "LIGHT"), key=lambda l: -l.energy)
    for luz in luzes[1:]:
        luz.use_shadow = False
    plano = z.chao(cena)
    b = Bancada()
    print("PECAS", triangulos(b))
    camera.data.type = "PERSP"
    armadura.scale = (GELMO * g.ESCALA,) * 3
    bpy.context.view_layer.update()

    def gelmo(voltas):
        p = g.Pose(armadura)
        g.girar_manivela(p, voltas % 1)
        p.gravar(1)
        cena.frame_set(1)
        bpy.context.view_layer.update()

    def sem_gelmo():
        for o in corpo:
            o.hide_render = True

    vistas = {"frente": ((-6.4, -7.2, 6.6), (-.95, 1.15, 1.45), 44), "lado": ((7.6, -4.4, 4.6), (-.3, 1.1, 1.4), 44), "costas": ((-2.6, -9.2, 6.8), (-.8, 1.1, 1.5), 44)}

    def mirar(de, para, lente):
        camera.data.lens = lente
        e.olhar(camera, de, para)

    if pedida in ("corda", "tecido", "lado", "costas"):
        cena.render.resolution_x, cena.render.resolution_y = 1200, 860
        modo = "tecido" if pedida == "tecido" else "corda"
        t = .12
        b.estado(modo, t, feito=.6, folhas=34, **{modo: "fazendo"}, **({"corda": "vazio", "roda": .03} if modo == "tecido" else {"rolo": 0.05}))
        gelmo(t)
        mirar(*vistas["frente" if pedida in ("corda", "tecido") else pedida])
        e.salvar(foto(), prefixo + ".png")
    elif pedida == "medidas":
        # Cada peça gira 90 graus e o meio dela não pode sair do lugar; e nada pode passar dos 2x2 lugares além do beiral.
        b.estado("corda", 0, corda="pronto", tecido="pronto", folhas=45)
        for nome in ("Manivela", "RodaGrande", "RodaPequena", "Rolo", "Lanterna"):
            v = [q.co for q in b.nos[nome].data.vertices]
            fora = [round((min(q[i] for q in v) + max(q[i] for q in v)) / 2, 3) for i in range(3)]
            print("PECAS", nome, "meio fora do pivô (x, y, z):", fora)
        for quais, objetos in (("parado", b.a.feitos), ("movel", b.nos.values())):
            v = [o.matrix_world @ q.co for o in objetos for q in o.data.vertices]
            print("PECAS", quais, "em blocos:", [(round(min(q[i] for q in v) / 2, 2), round(max(q[i] for q in v) / 2, 2)) for i in range(3)])
        for k in range(24):
            gelmo(k / 24)
        print("FALTOU direita", max(g.FALTOU[::2]) * g.ESCALA, "esquerda", max(g.FALTOU[1::2]) * g.ESCALA)
    elif pedida == "maquina":
        sem_gelmo()
        cena.render.resolution_x, cena.render.resolution_y = 1200, 900
        b.estado("corda", .1, corda="pronto", tecido="vazio", folhas=45)
        mirar((-3.6, -7.6, 5.2), (-.95, 1.5, 1.8), 46)
        e.salvar(foto(), prefixo + ".png")
    elif pedida == "estados":
        sem_gelmo()
        cena.render.resolution_x, cena.render.resolution_y = 560, 480
        mirar((-4.6, -6.6, 5), (-1.15, 1.35, 1.75), 44)
        linhas = []
        for modo in ("tecido", "corda"):
            fila = []
            for como, feito, folhas in (("vazio", 0, 0), ("fazendo", .3, 15), ("fazendo", .8, 30), ("pronto", 1, 45)):
                b.estado(modo, .1, roda=.1, rolo=.1, feito=feito, folhas=folhas, **{modo: como})
                fila.append(foto())
            linhas.append(e.np.hstack(fila))
        e.salvar(e.np.vstack(linhas), prefixo + ".png")
    elif pedida == "giro":
        cena.render.resolution_x, cena.render.resolution_y = 560, 480
        linhas = []
        for vista in ("lado", "costas"):
            fila = []
            for k in range(4):
                b.estado("corda", k / 4, rolo=0, feito=.6, corda="fazendo", folhas=30)
                gelmo(k / 4)
                mirar(*{"lado": ((6.2, -2.2, 3.2), (.1, .8, 1.35), 50), "costas": ((-4.2, -4.6, 5.4), (-.5, 1.1, 1.5), 40)}[vista])
                fila.append(foto())
            linhas.append(e.np.hstack(fila))
        e.salvar(e.np.vstack(linhas), prefixo + ".png")
        print("FALTOU", max(g.FALTOU))
    elif pedida.startswith("video"):
        modo = pedida.split("-")[1]
        parte, total = (int(v) for v in (resto[0] if resto else "1/1").split("/"))
        cena.render.resolution_x, cena.render.resolution_y = 720, 540
        cena.eevee.taa_render_samples = 12
        mirar(*(((6.8, -3.6, 4.6), (-.5, 1.1, 1.6), 44) if modo == "corda" else ((-6.2, -6.6, 6.2), (-.9, 1.1, 1.5), 44)))
        for k in range(parte - 1, 50, total):
            if os.path.exists(f"{prefixo}-{k:03}.png"):
                continue
            t = k / 50
            b.estado(modo, t, roda=t if modo == "corda" else 0, rolo=t if modo == "tecido" else 0, feito=.6, folhas=30, **{modo: "fazendo"})
            gelmo(t)
            cena.render.filepath = f"{prefixo}-{k:03}.png"
            bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    principal()
