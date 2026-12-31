"""Ícones das armas, escudos, capacetes e armaduras: os modelos de soldados.glb refeitos em cubinhos, na mesma luz dos outros ícones.

blender --background --factory-startup --python ferramentas/icones_soldados.py -- mods/base/interface/icones [nome,nome]
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
from mathutils import Matrix

import icones as i
import icones_jardim as j

NIVEIS = ("_cobre", "", "_liga")
# nome da peça: (cubinhos no lado maior, giro na foto)
LISTA = {"espada" + n: (34, 34) for n in NIVEIS} | {"escudo" + n: (28, 30) for n in NIVEIS} | {"capacete" + n: (24, 26) for n in NIVEIS} | {"armadura" + n: (30, 24) for n in NIVEIS}
LISTA |= {"lanca": (44, 34), "lanca_liga": (44, 34), "capacete_chapeu": (24, 26), "capacete_lanca": (26, 26), "armadura_gibao": (30, 24), "escudo_grande": (36, 30)}


def imagem_de(material):
    """A imagem da cor, e não a do relevo. O âmbar é liso."""
    if material.name.startswith("Ambar"):
        return np.array([[[1, .54, .1, 1]]], "f")
    cor = material.node_tree.nodes["Principled BSDF"].inputs["Base Color"]
    im = next(l.from_node for l in cor.links).image
    return np.array(im.pixels[:], "f").reshape(im.size[1], im.size[0], 4)


def virar(o):
    """A arma e o escudo de frente para a câmera; a arma, também na diagonal."""
    m = o.data
    if not m.color_attributes:
        cor = m.color_attributes.new("Cor", "FLOAT_COLOR", "CORNER")
        cor.data.foreach_set("color", np.ones(len(cor.data) * 4, "f"))
    if o.name.startswith("escudo"):
        m.transform(Matrix.Rotation(math.pi / 2, 4, "Z"))
    elif o.name.startswith(("espada", "lanca")):
        m.transform(Matrix.Rotation(math.radians(42), 4, "Y") @ Matrix.Rotation(math.pi / 2, 4, "Z"))
    else:
        m.transform(Matrix.Rotation(math.pi, 4, "Z"))


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    nomes = args[1].split(",") if len(args) > 1 else list(LISTA)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=j.MODELOS + "soldados.glb")
    objetos = {o.name: o for o in bpy.data.objects if o.type == "MESH" and o.name in nomes}
    j.imagem_de = imagem_de
    pontos = j.pontos
    # Mais pontos que no jardim: a chapa lisa não pode ficar com furos.
    j.pontos = lambda o, passo, sorte: pontos(o, passo * .5, sorte)
    for o in objetos.values():
        virar(o)
    for n in nomes:
        partes = j.em_cubinhos((n,), LISTA[n][0], 0, objetos)
        i.ICONES[n] = (lambda p=partes: p, LISTA[n][1])
    i.fotografar(os.path.abspath(args[0]), nomes)
