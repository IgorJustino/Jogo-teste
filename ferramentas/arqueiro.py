"""Exporta o arco comum, a besta, a aljava e as quatro flechas para o jogo.

blender --background --factory-startup --python ferramentas/arqueiro.py -- godot/modelos/arqueiro.glb

O arco vem na mão esquerda, no espaço do Gelmo em repouso, e sem a corda: quem a estica é o jogo, conforme a mão puxa.
A besta também vem na mão esquerda, sem a corda nem a flecha. A aljava vem no lugar das costas; as flechas dela são outra peça. A flecha solta aponta para -Z na Godot, com a pena na origem.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import equipamentos as e
import gelmo as g
import oficina as o


class Parte:
    """Repassa à peça só as partes escolhidas, na ordem em que são feitas."""

    def __init__(self, p, quais):
        self.p, self.quais, self.i = p, quais, -1

    def por(self, bm, cor, *a, **k):
        self.i += 1
        if self.quais(self.i):
            self.p.por(bm, cor, *a, **k)


def contar(montar):
    p = Parte(None, lambda i: False)
    montar(p)
    return p.i + 1


def principal():
    caminho = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    armadura = g.criar_esqueleto()
    corda = contar(o.arco_comum) - 1
    # O jeito como a mão pega o cabo é o mesmo da animação de atirar.
    na_mao = Matrix.Translation(e.na_mao(-1).translation) @ Matrix.Rotation(-math.pi / 2, 4, "X") @ Matrix.Rotation(-g.torcao_da_mao(armadura, -1), 4, "Z")
    segura = Matrix.Translation(e.na_mao(-1).translation) @ g.mao_na_besta(-1, g.torcao_na_besta(armadura, -1)).inverted().to_4x4() @ Matrix.Translation(-g.NA_BESTA[-1][0])
    # As duas metades da corda e, no fim, a flecha: haste, ponta e três penas.
    soltas = {26, 30} | set(range(contar(e.besta) - 5, contar(e.besta)))
    deitada = Matrix.Rotation(-math.pi / 2, 4, "X")
    # A aljava foi desenhada para o outro lado, por cima do colete: aqui ela encosta no corpo, do lado da mão que busca a flecha.
    nas_costas = Matrix.Translation((.13, -.35, .55)) @ Matrix.Rotation(math.radians(14), 4, "Y") @ (Matrix.Translation((-.12, -.45, .52)) @ Matrix.Rotation(math.radians(-14), 4, "Y")).inverted()
    lista = [
        ("Arco", lambda p: o.arco_comum(Parte(p, lambda i: i != corda)), na_mao, 700, 256),
        ("Besta", lambda p: e.besta(Parte(p, lambda i: i not in soltas)), segura, 1300, 512),
        ("Aljava", lambda p: e.aljava(Parte(p, lambda i: i < 4)), nas_costas, 420, 256),
        ("AljavaFlechas", lambda p: e.aljava(Parte(p, lambda i: i >= 4)), nas_costas, 420, 128),
        ("Flecha", lambda p: e.uma_flecha(p, deitada, "pedra"), Matrix.Identity(4), 150, 128),
        ("FlechaCobre", lambda p: e.uma_flecha(p, deitada, "cobre"), Matrix.Identity(4), 150, 128),
        ("FlechaFerro", lambda p: e.uma_flecha(p, deitada, "ferro"), Matrix.Identity(4), 150, 128),
        ("FlechaLiga", lambda p: e.uma_flecha(p, deitada, "liga"), Matrix.Identity(4), 150, 128),
    ]
    objetos = []
    for nome, montar, lugar, alvo, imagem in lista:
        p = e.Peca(nome)
        montar(p)
        p.ossos += [["mao_e"]] * len(p.pontos)
        p.tipos = [5] * len(p.pontos)
        inteiro = g.criar_objeto(p, armadura, g.criar_material(nome))
        objeto = g.versao_leve(inteiro, min(alvo, p.triangulos()))
        bpy.data.objects.remove(inteiro)
        objeto.name = objeto.data.name = nome
        g.pintar_textura(objeto, imagem, armadura)
        objeto.modifiers.clear()
        objeto.parent = None
        objeto.vertex_groups.clear()
        objeto.matrix_world = lugar
        objetos.append(objeto)
    for x in bpy.context.selected_objects:
        x.select_set(False)
    for x in objetos:
        x.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_animations=False,
                              export_tangents=True, export_vertex_color="ACTIVE", export_cameras=False, export_lights=False)
    print("ARQUEIRO", [(x.name, len(x.data.polygons)) for x in objetos])


if __name__ == "__main__":
    principal()
