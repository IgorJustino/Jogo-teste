"""O mato que os Gelmos colhem para tirar fibra: touceiras de capim e arbustos. Modelos originais.

blender --background --factory-startup --python ferramentas/mato.py -- godot/modelos/mato.glb

O arbusto tem três desenhos (arbusto_a, _b e _c), e o jogo escolhe pelo lugar da planta. O capim é um só: folha.gdshader esconde as espigas de parte das moitas. O número no fim é o detalhe: 0 de perto, 1 de longe.
As imagens não vão no arquivo: são as mesmas de jardim.glb, e ModelosJardim.cs põe os materiais.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector as V

import arvores as a
import colmeia as c
import horta as h

CIMA = V((0, 0, 1))
ESCURO, MEIO, CLARO, PALHA = "173f1f", "22562a", "a6d957", "e0c878"


def tinta(de, ate, q):
    de, ate = a.rgb(de), a.rgb(ate)
    return tuple(float(x) for x in de + (ate - de) * q)


def espiga(m, pontos, tintas):
    """Na outra metade da imagem, que é como folha.gdshader a reconhece."""
    m.face(pontos, [(.5, .5)] * 4, (0, 1), [CIMA] * 4, tintas, .2)


def lamina(m, pe, volta, alto, tomba, largo, tons, partes=2):
    """Uma folha de capim: larga no pé, curva para fora e termina em ponta. tomba: quanto a ponta se afasta."""
    d, lado = V((math.cos(volta), math.sin(volta), 0)), V((-math.sin(volta), math.cos(volta), 0))
    curva = [V(pe) + d * tomba * q ** 2 + CIMA * alto * (q - .18 * q ** 3 * min(1, tomba / alto)) for q in (k / partes for k in range(partes + 1))]
    n = (CIMA + d * .35).normalized()
    for k in range(partes):
        q0, q1 = k / partes, (k + 1) / partes
        w0, w1 = largo / 2 * (1 - q0 ** 2), largo / 2 * (1 - q1 ** 2)
        t0, t1 = tinta(*tons, q0 ** 1.7), tinta(*tons, q1 ** 1.7)  # O pé escuro separa a moita do gramado.
        if k == partes - 1:
            c.liso(m, [curva[k] - lado * w0, curva[k] + lado * w0, curva[k + 1]], [n] * 3, [t0, t0, t1])
        else:
            c.liso(m, [curva[k] - lado * w0, curva[k] + lado * w0, curva[k + 1] + lado * w1, curva[k + 1] - lado * w1], [n] * 4, [t0, t0, t1, t1])


def touceira(semente, detalhe, espigas):
    """Quatro ou cinco maços encostados, com as folhas do meio em pé e as de fora caídas."""
    sorte, m = random.Random(semente), h.nova()
    macos = [(0, 0, 1.0)] + [(math.cos(t) * r, math.sin(t) * r, s) for t, r, s in ((.4, .27, .82), (2.3, .25, .88), (3.9, .28, .74), (5.2, .24, .8))]
    for x, y, s in macos:
        quantas = 9 if detalhe == 0 else 4
        for k in range(quantas):
            t = k * 2.4 + sorte.uniform(-.4, .4)
            fora = (k + .5) / quantas
            lamina(m, (x + math.cos(t) * .05, y + math.sin(t) * .05, 0), t, (.78 - .3 * fora) * s * sorte.uniform(.85, 1.12), (.08 + .3 * fora) * s,
                   (.11 if detalhe == 0 else .19) * sorte.uniform(.85, 1.2), (ESCURO if k % 3 else MEIO, sorte.choice((CLARO, "7fbf45", "cfe57c"))), 2 if detalhe == 0 else 1)
    for k in range(espigas):
        t = k * 2.1 + .6
        p, d = V((math.cos(t) * .13, math.sin(t) * .13, 0)), V((math.cos(t), math.sin(t), 0))
        ponta = p + d * .16 + CIMA * sorte.uniform(.8, 1.0)
        # O caule vai até dentro da espiga, com a mesma grossura.
        l = V((-d.y, d.x, 0)) * .011
        espiga(m, [p - l, p + l, ponta + l - CIMA * .12, ponta - l - CIMA * .12], [cor_(x) for x in (MEIO, MEIO, PALHA, PALHA)])
        for giro in (0, math.pi / 2) if detalhe == 0 else (0,):
            lado = V((-math.sin(t + giro), math.cos(t + giro), 0)) * .055
            espiga(m, [ponta - CIMA * .2, ponta + lado - CIMA * .06, ponta + CIMA * .08, ponta - lado - CIMA * .06], [cor_(x) for x in ("b99a4e", "e3cf86", "f0e2a6", "e3cf86")])
    return m


def cor_(hexa):
    return tuple(float(x) for x in a.rgb(hexa))


def samambaia(semente, detalhe):
    """Ramos em arco que saem do mesmo pé, com folíolos dos dois lados."""
    sorte, m = random.Random(semente), h.nova()
    ramos, pares = ((11, 8), (8, 4), (6, 2))[detalhe]
    for k in range(ramos):
        t = k * math.tau / ramos + sorte.uniform(-.2, .2)
        d, lado = V((math.cos(t), math.sin(t), 0)), V((-math.sin(t), math.cos(t), 0))
        longe, alto = sorte.uniform(.5, .66), sorte.uniform(.5, .7) if k % 2 else sorte.uniform(.78, .95)
        em = lambda q: d * longe * q + CIMA * alto * math.sin(q * 2.25) * (1 - .18 * q)
        for i in range(pares):
            q = .16 + .84 * i / pares
            p, seguinte = em(q), em(min(1, q + .9 / pares))
            comprido = .24 * math.sin(math.pi * (.22 + .74 * q)) * (1 if detalhe < 2 else 1.3)
            tom0, tom1 = tinta("1d4a22", "2f6b2c", q), tinta("4f8a34", "a9d262", q)
            for s in (-1, 1):
                fim = p + lado * s * comprido + d * comprido * .45 - CIMA * comprido * .3
                c.liso(m, [p, seguinte, fim], [CIMA + d * .3 + lado * s * .25] * 3, [tom0, tom0, tom1])
    return m


# Bolas da copa (centro, raio) e a espécie de árvore que empresta as folhas.
ARBUSTOS = {
    "a": ("limoeiro", .36, (((0, 0, .5), .42), ((.28, .14, .34), .31), ((-.27, .1, .32), .3), ((.02, -.24, .3), .28))),
    "b": ("laranjeira", .36, (((-.14, 0, .44), .38), ((.24, -.1, .56), .35), ((.05, .26, .3), .29))),
}


def arbusto(tipo, detalhe):
    folha, ramo, copa = ARBUSTOS[tipo]
    m = a.Malha()
    a.copa_redonda(m, dict(copa=copa, ramo=ramo), a.coluna(folha), detalhe, random.Random(7))
    # No jogo este material lê a cor como a da tela, e a sombra das copas é quantidade de luz.
    m.tons = [t if isinstance(t, tuple) else min(1, t * .78) ** (1 / 2.2) for t in m.tons]
    return m


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    liso, folhudo = bpy.data.materials.new("Folha"), bpy.data.materials.new("Arvore")
    prontos = [touceira(3, d, 4).pronta(f"tufo{d}", liso) for d in range(2)]
    prontos += [arbusto(t, d).pronta(f"arbusto_{t}{d}", folhudo) for t in ARBUSTOS for d in range(2)] + [samambaia(4, d).pronta(f"arbusto_c{d}", liso) for d in range(2)]
    a.salvar(os.path.abspath(args[0]), prontos)
