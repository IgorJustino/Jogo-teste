"""Modelos do jogo para o jardim: flores, horta, cogumelos, plantas de cristal, colmeias, abelha, mel, lanternas e vasos. Modelos originais.

blender --background --factory-startup --python ferramentas/jardim.py -- godot/modelos/jardim.glb

O desenho de cada coisa está em horta.py, colmeia.py, decoracao.py e mel.py; aqui elas são só juntadas no tamanho do jogo.
Nome terminado em 0 é o modelo de perto e em 1 o de longe. Nome terminado em Luz é a parte que acende.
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
import decoracao as d
import horta as h
import mel

LUGARES = {"repolho": ((0, 0),), "tomate": ((0, 0),), "trigo": ((-.25, -.25), (.25, -.25), (-.25, .25), (.25, .25))}
prontos = []


def reduzir(o, ate):
    """Tira faces até o limite. As beiradas soldadas mantêm as cores, que são de cada canto."""
    if (antes := a.triangulos(o)) <= ate:
        return
    bpy.context.view_layer.objects.active = o
    o.modifiers.new("Solda", "WELD").merge_threshold = .0005
    bpy.ops.object.modifier_apply(modifier="Solda")
    o.modifiers.new("Menos", "DECIMATE").ratio = ate / antes
    bpy.ops.object.modifier_apply(modifier="Menos")


def por(nome, malha, mat, ate=900):
    o = malha.pronta(nome, mat)
    reduzir(o, ate)
    prontos.append(o)
    return o


def dois(nome, malha, mat, perto=1800, longe=300):
    """O modelo de perto e o de longe, com até tantos triângulos em cada um."""
    o = por(nome + "0", malha, mat, perto)
    outro = o.copy()
    outro.data = o.data.copy()
    outro.name = outro.data.name = nome + "1"
    bpy.context.scene.collection.objects.link(outro)
    reduzir(outro, longe)
    prontos.append(outro)


def juntar(nome, objetos, ate=3500):
    """Uma peça só, com um material por parte."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in objetos:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objetos[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    objetos[0].name = objetos[0].data.name = nome
    reduzir(objetos[0], ate)
    prontos.append(objetos[0])


def novos(fazer):
    antes = set(bpy.data.objects)
    fazer()
    return [o for o in bpy.data.objects if o not in antes]


def miudezas(m, semente):
    sorte = random.Random(semente)
    for k, feitio in enumerate((c.tufo, c.tufo, c.trevo, sorte.choice((c.florzinha, c.pedrinha, c.folha_caida)))):
        t = sorte.uniform(0, .6) + k * math.tau / 4 + .5
        feitio(m, math.cos(t) * .34, math.sin(t) * .34, .62, sorte)


def fazer():
    mat, luz, casca = a.material("Horta", h.pintar()), a.material("Luz", h.pintar()), a.material("Arvore", a.pintar())
    relva = a.Malha(1, 1)
    sorte = random.Random(2)
    for i in range(16):
        for k in range(16):
            if min(i, k, 15 - i, 15 - k) == 0 and sorte.random() < .45:
                continue
            u, v, px = i / 16, k / 16, 1 / 16
            relva.face([(u - .5, v - .5, 0), (u + px - .5, v - .5, 0), (u + px - .5, v + px - .5, 0), (u - .5, v + px - .5, 0)], [(u, v), (u + px, v), (u + px, v + px), (u, v + px)], (0, 0), [(0, 0, 1)] * 4, 1.0, 0)
    por("Relva", relva, a.material("Relva", c.pintar_relva(), True), 9999)

    for k, (nome, flor) in enumerate(c.FLORES.items()):
        m = h.nova()
        flor(m, 0, 0, 1.0, k * 1.3)
        miudezas(m, k * 5 + 2)
        dois(nome, m, mat)
        m = h.nova()
        flor(m, 0, 0, .62 if nome != "girassol" else .58, .4)
        por("vaso_" + nome, m, mat)

    for nome in ("cenoura", "beterraba", "repolho", "tomate", "trigo"):
        m = h.nova()
        for i, (x, y) in enumerate(LUGARES.get(nome, ((-.24, -.125), (.24, -.125), (.02, .3)))):
            getattr(h, nome)(m, x, y, (1.0, .9, 1.08, .95)[i], i * 1.3)
        dois("pe_" + nome, m, mat, 2200, 400)

    for tipo in h.COGUMELOS:
        # ModelosJardim.cs sorteia entre os três desenhos do vermelho.
        for forma, nome in enumerate(("_magro", "_trio", "") if tipo == "vermelho" else ("",)):
            m = h.nova()
            h.cacho(m, tipo, 0, 0, 0, 1.3, .4, forma)
            dois("cogumelo_" + tipo + nome, m, mat)
        m = h.nova()
        h.cacho(m, tipo, 0, 0, -.02, h.NO_VASO[tipo][1], 0, h.NO_VASO[tipo][0])
        por("vaso_cogumelo_" + tipo, m, mat)
        m = h.nova()
        h.cogumelo_colhido(m, tipo)
        por("item_cogumelo_" + tipo, m, mat)

    # No jogo a cor concorda com "cristaleira" e "lasca".
    for tipo, cor in (("ciano", "ciano"), ("verde", "verde"), ("amarelo", "amarela"), ("vermelho", "vermelha"), ("branco", "branca"), ("preto", "preta"), ("cinza", "cinza")):
        for fase, sufixo in enumerate(("", "_fechada", "_madura")):
            m, brilho = h.nova(), h.nova()
            mel.cristaleira(m, brilho, 0, 0, fase, tipo)
            nome = "cristaleira_" + cor + sufixo
            if brilho.pontos:
                por(nome + "Luz", brilho, luz)
            else:
                miudezas(m, len(prontos))
            dois(nome, m, mat, 2600, 400)
        m = h.nova()
        mel.cristal(m, (-.17, 0, .06), .36, .07, (1, .15, .12), tipo)
        por("lasca_" + cor, m, luz)

    # O que se colhe, no tamanho em que aparece no chão e na mão.
    m = h.nova(); h.cenoura_inteira(m, 0, 0, .17, .5, 0); por("cenoura", m, mat)
    m = h.nova(); h.beterraba_inteira(m, 0, 0, .15, .5, 0); por("beterraba", m, mat)
    m = h.nova(); h.repolho(m, 0, 0, .5); por("repolho", m, mat)
    m = h.nova()
    for k, (x, y) in enumerate(((-.09, 0), (.09, .03), (0, -.12))):
        h.macio(m, (x, y, .075), (.085, .085, .075), ("a81414", "d62a20", "ea4a30"), k, 5)
        for j in range(5):
            c.petala(m, (x, y, .145), mel.RETO, j * math.tau / 5, .055, .022, .15, -.3, ("2f6a22", "69ad3e"), .4)
    por("tomate", m, mat)
    m = h.nova()
    for k in range(7):
        t, r = k * 2.4, .018 * math.sqrt(k)
        x, y = math.cos(t) * r, math.sin(t) * r
        h.m_tubo(m, (x * .8, y * .8, 0), (x * 2.2, y * 2.2, .36), .008, c.cor("b98a35"), 5)
        for j in range(5):
            h.macio(m, (x * (2.2 + j * .15) + .013 * (-1) ** j, y * (2.2 + j * .15), .34 + j * .032), (.016, .016, .024), ("b98a35", "dcb552", "f1d680"), j, 2)
    d.blocos(m, (0, 0, .17), (3, 3, 1.4), mel.CORDA, 2)
    por("trigo", m, mat)
    for nome in a.FRUTAS:
        m = a.Malha()
        a.fruta(m, nome, (0, 0, 0), .75, 10, cabo_curto=True)
        fundo = min(p.z for p in m.pontos)
        m.pontos = [p - V((0, 0, fundo)) for p in m.pontos]
        por(nome, m, casca)
    m = h.nova(); mel.favo(m, (0, 0, .02), .05, mel.INTEIRO[:7], .07, 7, mel.RETO); por("favo", m, mat)
    for nome, estado in (("pote", "vazio"), ("pote_mel", "tampado")):
        m = h.nova(); mel.pote(m, (0, 0, 0), estado); por(nome, m, mat, 9999)
    m = h.nova()
    h.macio(m, (0, .56, 0), (.027, .055, .027), mel.MEL[:3], 3, 6, macio=2.3)
    h.macio(m, (.004, .515, 0), (.02, .06, .02), mel.MEL[1:], 4, 5, macio=2.2)
    por("MelDaFlecha", m, mat)

    juntar("colmeia", novos(lambda: c.colmeia_de_tronco((0, 0, 0), casca, mat)), 5900)
    m = h.nova(); c.colmeia_natural(m, (0, 0, 0), 0, 1, no_chao=True); por("colmeia_natural", m, mat, 9000)
    m = h.nova(); c.colmeia_natural(m, (0, 0, 0), 0, 1, cordas=(.2, .6)); por("colmeia_amarrada", m, mat, 5000)
    # A árvore fica um bloco para -X: o galho sai do tronco dela e passa por cima da colmeia.
    def pendurada():
        g = a.Malha()
        g.tubo((-1, 0, 1.45), (.12, 0, 1.9), .1, .055, 9, (a.coluna("media"), a.CASCA), tampa=True)
        g.pronta("Galho", casca)
        n = h.nova(); c.colmeia_natural(n, (0, 0, .82), .5, 1, True); n.pronta("Ninho", mat)
    juntar("colmeia_pendurada", novos(pendurada), 9000)
    c.abelha(mat, (0, 0, 0), .72, 0, .55, True)
    reduzir(bpy.data.objects["Abelha"], 260)
    prontos.append(bpy.data.objects["Abelha"])

    for tipo in ("ferro", "cobre"):
        partes = novos(lambda: d.lanterna(tipo, (0, 0, 0), mat, luz, 0, 0, 0))
        metal, chama = sorted(partes, key=a.triangulos, reverse=True)
        for o, nome in ((metal, "lanterna_" + tipo), (chama, "lanterna_" + tipo + "Luz")):
            o.name = o.data.name = nome
            prontos.append(o)
        m = h.nova()
        for k in range(2):
            d.elo(m, 0, 0, (1.7 + 3.4 * k) * d.PIXEL, math.pi / 2 * k, d.LUZES[tipo][0])
        por("corrente_" + tipo, m, mat)
    for tipo, cores in (("pequeno", d.BARRO), ("medio", d.PEDRA), ("grande", d.BARRO)):
        m = h.nova()
        altura = d.vaso(m, (0, 0, 0), tipo, cores, 7)
        print("TERRA", tipo, round(altura, 3))
        por("vaso_" + tipo, m, mat, 9999)
    verdes, escuras = ("356b24", "6fae3e", "9ccb5a"), ("1f5a2c", "4a9440", "78b452")
    m = h.nova(); d.muda_de_pinheiro(m, 0, 0, 0, 1.15); por("vaso_pinheiro", m, mat)
    m = h.nova(); d.muda_folhuda(m, 0, 0, 0, verdes, 1.12); por("vaso_carvalho", m, mat)
    for k, (nome, fruta) in enumerate((("macieira", ("8f1016", "c51c1f", "dc4a3c")), ("mangueira", ("d93a28", "f09a28", "ffc05a")), ("laranjeira", ("cf6a10", "f08c1e", "ffb347")),
                                       ("pessegueiro", ("d8483f", "f6ac58", "f9cf6c")), ("limoeiro", ("dcb91f", "f0d62f", "f8ea7c")), ("goiabeira", ("8cb142", "b4cb50", "d3dc6a")))):
        m = h.nova(); d.muda_folhuda(m, 0, 0, 0, escuras if k % 2 else verdes, 1.12, fruta, nome == "mangueira"); por("vaso_" + nome, m, mat)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fazer()
    a.salvar(os.path.abspath(args[0]), prontos)
    print("TOTAL", len(prontos), sum(map(a.triangulos, prontos)))
