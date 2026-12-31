"""Exporta o conjunto do cavaleiro para o jogo, preso aos mesmos ossos do Gelmo.

blender --background --factory-startup --python ferramentas/cavaleiro.py -- godot/modelos/cavaleiro.glb

Cada peça tem uma versão de perto e outra "Longe". A Pedra do medalhão é separada, porque brilha como o cristal.
A espada não tem osso: a origem dela é a empunhadura, e o jogo a põe na mão ou na cintura.
"""
import os
import sys

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import equipamentos as e
import gelmo as g
import gelmo_bloco as b


def montar(nome, *passos):
    """Junta numa malha só: cada passo é (montador, ossos que a movem, extras)."""
    p = e.Peca(nome)
    p.sem_pedra = nome != "Pedra"
    for fazer, ossos, *extra in passos:
        fazer(p, *extra)
        p.ossos += [ossos] * (len(p.pontos) - len(p.ossos))
    if nome in ("Couraca", "Pedra"):
        # Folga extra: com menos triângulos, as pedrinhas do peito furariam a chapa.
        p.pontos = [Vector((v.x * 1.02, (v.y - .05) * 1.035 + .05, v.z)) for v in p.pontos]
    p.tipos = [5] * len(p.pontos)
    return p


def no_escudo(p):
    e.escudo(p)
    p.pontos = [e.NO_BRACO @ v for v in p.pontos]


def elmo(p):
    """O capacete de bronze do escultor do Gelmo, na medida da cabeça dele e com folga para o musgo."""
    b.MAT.update(bronze=bpy.data.materials.new("bronze"), latao=bpy.data.materials.new("latao"))
    b.PERSONAGEM, b.GRUPO = bpy.context.scene.collection, "capacete"
    antes = set(bpy.data.objects)
    b.capacete_de_bronze()
    bpy.context.view_layer.update()
    for o in [o for o in bpy.data.objects if o not in antes]:
        malha = bmesh.new()
        malha.from_object(o, bpy.context.evaluated_depsgraph_get())
        for v in malha.verts:
            v.co = o.matrix_world @ v.co
            v.co = Vector((v.co.x * 1.05, v.co.y * 1.05, 1.264 + (v.co.z - 1.264) * 1.1 + .012)) * b.MEDIDA
        p.por(malha, "d9a648" if o.name.startswith("Rebite") else "a87440")
        malha.free()
        bpy.data.objects.remove(o)


def principal():
    caminho = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    armadura = g.criar_esqueleto()
    # nome: peça, triângulos de perto e de longe, tamanho da imagem.
    lista = [
        (montar("Couraca", (e.couraca, g.TRONCO), (e.ombreira, ["ombro_d"], 1), (e.ombreira, ["ombro_e"], -1)), 2600, 700, 512),
        (montar("Elmo", (elmo, ["cabeca"])), 1100, 300, 256),
        (montar("Escudo", (no_escudo, ["antebraco_e"])), 1700, 300, 256),
        (montar("Espada", (e.espada, ["mao_d"])), 600, 0, 256),
    ]
    objetos = [armadura]
    for peca, perto, longe, imagem in lista:
        inteiro = g.criar_objeto(peca, armadura, g.criar_material(peca.nome))
        objeto = g.versao_leve(inteiro, perto)
        bpy.data.objects.remove(inteiro)
        objeto.name = objeto.data.name = peca.nome
        g.pintar_textura(objeto, imagem, armadura)
        objetos.append(objeto)
        if longe:
            objetos.append(g.versao_leve(objeto, longe))
        else:
            objeto.modifiers.clear()
            objeto.parent = None
            objeto.vertex_groups.clear()
            objeto.matrix_world = e.na_mao(1)
    pedra = montar("Pedra", (lambda p: e.medalhao(p, None, None, .03), g.TRONCO))
    # A cor vem do material do cristal, no jogo.
    pedra.cores = [(1, 1, 1)] * len(pedra.cores)
    objetos.append(g.criar_objeto(pedra, armadura, g.criar_material("Pedra")))
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in objetos:
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_animations=False, export_skins=True,
                              export_def_bones=False, export_tangents=True, export_vertex_color="ACTIVE", export_cameras=False, export_lights=False)
    print("CAVALEIRO", [(o.name, len(o.data.polygons)) for o in objetos[1:]])


if __name__ == "__main__":
    principal()
