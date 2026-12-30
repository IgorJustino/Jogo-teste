"""Moldes do que aparece dentro de uma vasilha: o caixote do armazém e o cesto que o Gelmo leva.

Para o jogo: blender --background --factory-startup --python ferramentas/recheios.py -- godot/modelos/recheios.glb

Cada peça (pedra, folha, cristal, redondo) tem uma malha por vasilha, com a origem na altura da superfície. O jogo
sobe a malha conforme a quantidade e pinta com as cores do material, que vêm de mods/<mod>/itens.json, em "recheio".
Material novo com uma peça que já existe não precisa de modelo. Peça nova é uma função em PECAS.

A cor de cada vértice guarda duas coisas: a luz, em G, e qual das cores do material usar, em R dividido por G.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import armazem as z
import equipamentos as e
import gelmo as g

TONS = 5       # Quantas cores diferentes um material pode misturar.
LUZ = .4       # A luz de uma peça virada para o lado; sobra espaço para clarear.


def codigo(k):
    """O tom que carrega o número da cor, em vez de uma cor."""
    def volta(v):
        return round(255 * (v * 12.92 if v <= .0031308 else 1.055 * v ** (1 / 2.4) - .055))
    return "%02x%02x00" % (volta(LUZ * (k % TONS + .5) / TONS), volta(LUZ))


# ---- Peças ---- cada função devolve a malha de uma peça de raio 1 e o vinco dela, em graus

def pedra(k):
    return g.pedra((0, 0, 0), (1, .86, .8), k + 5, 1, 8, (.66, .9)), 14


def redondo(k):
    """Batata, fruta, legume: lisa e um pouco torta."""
    sorte = random.Random(k)
    bm = g.bola((0, 0, 0), (1, sorte.uniform(.8, .92), sorte.uniform(.76, .9)), 2)
    for v in bm.verts:
        v.co *= 1 + .07 * math.sin(v.co.x * 2.3 + k) * math.cos(v.co.y * 2 + k * 1.7)
    return bm, 180


def cristal(k):
    bm = z.cristal(k)
    bm.transform(Matrix.Rotation(-math.radians(20 + 47 * k % 55), 4, "Y"))
    return bm, 5


def folha(k):
    bm = z.folha(k)
    bm.transform(Matrix.Scale(3.3, 4))
    return bm, 60


# peça: (função, giro livre?, aperto entre vizinhas)
PECAS = {"Pedra": (pedra, True, .62), "Redondo": (redondo, True, .7), "Cristal": (cristal, False, .75), "Folha": (folha, False, .72)}


# ---- Vasilhas ---- raio das peças, forro, contorno (para cada ponto, quanto falta para a borda, de 1 no meio a 0) e altura do monte

def no_caixote(x, y):
    return min(1 - abs(x) / .87, 1 - abs(y) / .87)


def no_cesto(x, y):
    # A boca do cesto, com cantos redondos; as medidas são as de parede(), em mochilas.py.
    return 1 - (abs(x / .335) ** 3.2 + abs(y / .245) ** 3.2) ** (1 / 3.2)


VASILHAS = {"Caixote": (.16, (.9, .9), no_caixote, .26), "Cesto": (.058, (.335, .245), no_cesto, .12)}


def recheio(p, peca, vasilha):
    fazer, solta, aperto = PECAS[peca]
    raio, meio, borda, monte = VASILHAS[vasilha]
    sorte = random.Random(11)
    # O fundo escuro tapa as frestas entre as peças.
    fundo = g.bola((0, 0, 0), (1, 1, 1), 2) if vasilha == "Cesto" else g.caixa((0, 0, -raio * .8), (meio[0] * 2, meio[1] * 2, .02))
    if vasilha == "Cesto":
        fundo.transform(Matrix.Translation((0, 0, -raio * 1.1)) @ Matrix.Diagonal((meio[0] * 1.04, meio[1] * 1.04, monte, 1)))
    comeco = len(p.cores)
    p.por(fundo, codigo(0), contraste=0)
    p.cores[comeco:] = [c * .35 for c in p.cores[comeco:]]
    postas = []
    for _ in range(5000):
        r = raio * sorte.uniform(.82, 1.18)
        x, y = sorte.uniform(-1, 1) * meio[0], sorte.uniform(-1, 1) * meio[1]
        if borda(x, y) < r / max(meio) * (.55 if peca == "Folha" else .95) or any(math.hypot(x - a, y - b) < (r + q) * aperto for a, b, q in postas):
            continue
        k = len(postas)
        postas.append((x, y, r))
        dentro = 1 - (1 - borda(x, y)) ** 2
        alto = monte * dentro + sorte.uniform(-.2, .2) * raio - raio * .35
        bm, vinco = fazer(k)
        giro = Matrix.Rotation(sorte.uniform(0, 6.3), 4, "Z") @ Matrix.Rotation(sorte.uniform(0, 6.3) if solta else sorte.uniform(-.35, .35), 4, "X")
        bm.transform(Matrix.Translation((x, y, alto + (raio * .2 if peca == "Folha" else 0))) @ giro @ Matrix.Scale(r, 4))
        p.por(bm, codigo(sorte.randrange(TONS)), contraste=.1 if peca == "Folha" else .15, vinco=vinco)


def monte_de_pedra(p, quantas):
    """Pedrinhas soltas que cabem num bloco. As primeiras são sempre as mesmas: o monte cresce sem se rearrumar."""
    sorte = random.Random(4)
    for k in range(quantas):
        andar = 0 if k < 9 else 1 if k < 15 else 2
        largo, a = (.31, .19, .05)[andar], k * 2.4
        d = largo * math.sqrt((k + .6) / 9 if andar == 0 else (k - 8.4) / 6 if andar == 1 else .5)
        raio = sorte.uniform(.105, .14)
        bm, vinco = pedra(k)
        bm.transform(Matrix.Translation((math.cos(a) * d, math.sin(a) * d, .075 + andar * .125)) @ Matrix.Scale(raio, 4))
        p.por(bm, codigo(k), contraste=.15, vinco=vinco)


def exportar(caminho):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    tinta = g.criar_material("Recheio")
    prontos = [e.fazer(vasilha + peca, recheio, tinta, peca, vasilha) for vasilha in VASILHAS for peca in PECAS]
    prontos += [e.fazer(f"MontePedra{nivel}", monte_de_pedra, tinta, quantas) for nivel, quantas in enumerate((4, 8, 13, 18), 1)]
    for o in prontos:
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_apply=True, export_animations=False,
                              export_vertex_color="MATERIAL", export_cameras=False, export_lights=False)


if __name__ == "__main__":
    exportar(sys.argv[sys.argv.index("--") + 1])
