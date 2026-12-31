"""Gera o corpo animado sem pelos fixos e o catálogo das peças de aparência."""
import math
import os
import random
from pathlib import Path
import sys
import bmesh
import bpy
from mathutils import Vector

dest=Path(sys.argv[sys.argv.index("--")+1])
extras=sys.argv[sys.argv.index("--")+2:]
sculpts=Path(extras[0]) if extras else Path(__file__).parent/"aparencias"
sys.path.insert(0,str(Path(__file__).parent))
import gelmo
import gelmo_bloco as sculpt

def base():
    stone=sculpt.esculpir_pedra
    def clean(obj,seed,plates,moss=0,*args,**kwargs):
        return stone(obj,seed,plates,0 if obj.name=="Cabeca" else moss,*args,**kwargs)
    sculpt.esculpir_pedra=clean
    # A escultura continua gerando as amostras, mas o corpo leve exclui essas peças.
    for key in ("barba","flores","bigode"):
        gelmo.PEDACOS.pop(key)
    sys.argv=sys.argv[:sys.argv.index("--")+1]+[str(dest/"gelmo.glb")]
    gelmo.principal()

# A cor vai nos vértices: o jogo usa um material só, e cada peça é uma superfície.
def cor_de(nome):
    hexa=next((h for h in (*sculpt.FOLHAS,*sculpt.FLORES,"6f8f2c","8aa534","f2c84b") if h in nome),"f2c84b" if "Latao" in nome else "597632")
    return sculpt.linear(hexa)

def ilhas(malha):
    """Grupos de vértices ligados: cada folha da escultura é uma ilha."""
    pai=list(range(len(malha.vertices)))
    def raiz(a):
        while pai[a]!=a:
            pai[a]=pai[pai[a]]
            a=pai[a]
        return a
    for aresta in malha.edges:
        a,b=(raiz(v) for v in aresta.vertices)
        pai[a]=b
    grupos={}
    for v in range(len(pai)):
        grupos.setdefault(raiz(v),[]).append(v)
    return list(grupos.values())

def triangulo(bm,cores,pontos,cor,fora):
    a,b,c=pontos
    if (b-a).cross(c-a).dot(fora)<0:
        b,c=c,b
    face=bm.faces.new([bm.verts.new(a),bm.verts.new(b),bm.verts.new(c)])
    face.smooth=True
    cores.append(cor)

def folhinhas(bm,cores,objetos,quantas,semente):
    """Uma parte das folhas do desenho, maiores e com 4 triângulos cada: a textura fica sem o peso."""
    todas=[]
    for o in objetos:
        cor=cor_de(o.data.materials[0].name)
        giro=o.matrix_world.to_3x3()
        for ilha in ilhas(o.data):
            pontos=[o.matrix_world@o.data.vertices[v].co for v in ilha]
            normal=sum((giro@o.data.vertices[v].normal for v in ilha),Vector()).normalized()
            todas.append((pontos,normal,cor))
    sorteio=random.Random(semente)
    for pontos,normal,cor in sorteio.sample(todas,min(quantas,len(todas))):
        # Saltadas e de tons diferentes, para a folhagem se ler de longe.
        meio=sum(pontos,Vector())/len(pontos)+normal*.012
        tom=sorteio.uniform(.85,1.7)
        cor=(cor[0]*tom,cor[1]*tom,cor[2]*tom*.9,1)
        ponta=max(pontos,key=lambda p:(p-meio).length)
        pe=max(pontos,key=lambda p:(p-ponta).length)
        rumo=(ponta-pe)*2.3
        lado=rumo.cross(normal).normalized()*rumo.length*.32
        a,b=meio-rumo/2,meio+rumo/2
        alto=meio+normal*rumo.length*.2
        for p,q in ((a,meio+lado),(meio+lado,b),(b,meio-lado),(meio-lado,a)):
            triangulo(bm,cores,(p,q,alto),cor,normal)

def flor(bm,cores,petalas):
    """Cinco pétalas e um miolo no lugar de uma flor da escultura, viradas para a frente."""
    pontos=[petalas.matrix_world@v.co for v in petalas.data.vertices]
    menor,maior=(Vector([f(p[k] for p in pontos) for k in range(3)]) for f in (min,max))
    meio,raio=(menor+maior)/2,(maior.x-menor.x)/2
    frente=Vector((0,1 if meio.y>0 else -1,0))
    meio+=frente*.012
    cor=cor_de(petalas.data.materials[0].name)
    def em(angulo,r,salto=0):
        return meio+Vector((math.cos(angulo)*r,0,math.sin(angulo)*r))+frente*salto
    for k in range(5):
        g=math.tau*k/5+math.pi/2
        borda=[em(g-.55,raio*.75),em(g,raio*1.1),em(g+.55,raio*.75)]
        for p,q in zip(borda,borda[1:]):
            triangulo(bm,cores,(em(0,0,.004),p,q),cor,frente)
    miolo=[em(math.tau*k/6,raio*.34,.008) for k in range(6)]
    for p,q in zip(miolo,miolo[1:]+miolo[:1]):
        triangulo(bm,cores,(em(0,0,.018),p,q),sculpt.linear("f2c84b"),frente)

def peca(nome,objetos,casca,folhas_por_peca):
    folhas=[o for o in objetos if o.name.startswith(("Folhas","Folhinhas"))]
    flores=[o for o in objetos if o.name.startswith("Petalas")]
    cheios=[o for o in objetos if o not in folhas and o.get("grupo")!="flores"]
    bm,cores=bmesh.new(),[]
    for o in cheios:
        parte=gelmo.reduzida([o],max(60,casca//len(cheios)))
        malha=bpy.data.meshes.new("Temporaria")
        parte.to_mesh(malha)
        parte.free()
        antes=len(bm.faces)
        bm.from_mesh(malha)
        bpy.data.meshes.remove(malha)
        base=cor_de(o.data.materials[0].name)
        cores.extend([(base[0]*.7,base[1]*.7,base[2]*.7,1)]*(len(bm.faces)-antes))
    for face in bm.faces:
        face.smooth=True
    folhinhas(bm,cores,folhas,folhas_por_peca,nome)
    # As flores do alto da cabeça eram de um penteado só: soltas sobre os outros, flutuavam.
    for o in flores:
        if max((o.matrix_world@v.co).z for v in o.data.vertices)<1.2:
            flor(bm,cores,o)
    for v in bm.verts:
        v.co*=sculpt.MEDIDA
    malha=bpy.data.meshes.new(nome)
    bm.to_mesh(malha)
    bm.free()
    camada=malha.color_attributes.new("Cor","FLOAT_COLOR","CORNER")
    for face,cor in zip(malha.polygons,cores):
        for canto in face.loop_indices:
            camada.data[canto].color=cor
    malha.color_attributes.active_color=camada
    obj=bpy.data.objects.new(nome,malha)
    bpy.context.scene.collection.objects.link(obj)
    return obj

def catalog():
    items=[]
    groups=[
        ("Cabelo","Gelmo - 8 penteados.blend",8,{"cabelo"},340,150),
        ("Barba","Gelmos - cabelos e barbas.blend",3,{"barba","flores"},420,170),
        ("Bigode","Gelmo - 10 bigodes.blend",10,{"bigode"},160,48),
    ]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for prefix,filename,n,grupos,casca,folhas in groups:
        path=sculpts/filename
        with bpy.data.libraries.load(str(path)) as (src,target):
            target.collections=[name for name in src.collections if name[:2].rstrip(" 0123456789")=="" and name[0].isdigit()]
        collections=sorted(target.collections,key=lambda c:int(c.name.split()[0]))
        assert len(collections)==n,(prefix,[c.name for c in collections])
        for i,collection in enumerate(collections):
            meshes=[o for o in collection.objects if o.type=="MESH" and o.get("grupo") in grupos]
            if not meshes:
                assert prefix=="Cabelo" and i==3
                continue
            for o in meshes:
                if not o.users_scene:
                    bpy.context.scene.collection.objects.link(o)
            bpy.context.view_layer.update()
            items.append(peca(f"{prefix}_{i}",meshes,casca,folhas))
    bpy.ops.object.select_all(action="DESELECT")
    for obj in items:
        obj.select_set(True)
        print(obj.name,sum(len(p.vertices)-2 for p in obj.data.polygons),"triângulos")
    bpy.ops.export_scene.gltf(filepath=str(dest/"gelmo_aparencias.glb"),use_selection=True,export_animations=False,
        export_materials="NONE",export_vertex_color="ACTIVE")

if os.environ.get("PEDRAVENTO_GELMO_ETAPA")=="base":
    base()
else:
    catalog()
