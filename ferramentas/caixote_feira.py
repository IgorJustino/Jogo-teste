"""O caixote de feira, de ripas com frestas, onde o armazém guarda o que se colhe.

blender --background --factory-startup --python ferramentas/caixote_feira.py -- godot/modelos/caixote_feira.glb
"""
import os
import sys

import bpy

LADO, ALTO = .88, .42  # ModelosJardim.Caixotes repete estas medidas
CORES = {"Ripa": "b98552", "RipaEscura": "a87645", "RipaClara": "c29260", "Canto": "6b4a2e"}


def material(nome):
    m = bpy.data.materials.get(nome)
    if m:
        return m
    m = bpy.data.materials.new(nome)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = [(int(CORES[nome][i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)] + [1]
    b.inputs["Roughness"].default_value = .9
    return m


def caixa(x, y, z, lx, ly, lz, nome):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, z))
    o = bpy.context.object
    o.scale = (lx, ly, lz)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.data.materials.append(material(nome))
    bisel = o.modifiers.new("bisel", "BEVEL")
    bisel.width, bisel.segments = .012, 1
    bpy.ops.object.modifier_apply(modifier="bisel")
    return o


bpy.ops.wm.read_factory_settings(use_empty=True)
e = LADO / 2
partes = [caixa(0, 0, .03, LADO - .04, LADO - .04, .04, "Canto")]
for sx in (-1, 1):
    for sy in (-1, 1):
        partes.append(caixa(sx * (e - .035), sy * (e - .035), ALTO / 2, .065, .065, ALTO, "Canto"))
for k, nome in enumerate(("RipaEscura", "Ripa", "RipaClara")):
    z = (k + .5) * ALTO / 3
    for s in (-1, 1):
        partes.append(caixa(0, s * (e - .008), z, LADO, .03, ALTO / 3 - .028, nome))
        partes.append(caixa(s * (e - .008), 0, z, .03, LADO, ALTO / 3 - .028, nome))

for o in partes:
    o.select_set(True)
bpy.context.view_layer.objects.active = partes[0]
bpy.ops.object.join()
partes[0].name = partes[0].data.name = "CaixoteFeira"
saida = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
bpy.ops.export_scene.gltf(filepath=saida, export_format="GLB")
print("TRIANGULOS", sum(len(p.vertices) - 2 for p in partes[0].data.polygons))
