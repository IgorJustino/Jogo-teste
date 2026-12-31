"""A escultura do Gelmo de pedra, com milhares de folhas. O gelmo.py a usa como molde: assa a cor e o relevo dela no corpo leve do jogo.

Sozinha, só faz fotos: blender --background --factory-startup --python ferramentas/gelmo_bloco.py -- pasta [previa]
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector, noise

sys.dont_write_bytecode = True
AQUI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, AQUI)

# Uma unidade daqui em unidades do esqueleto do jogo (gelmo.py).
MEDIDA = 1.47 / 1.54
FLORES = ("f08db4", "d9443f", "5a8fe6")
VOXEL, TUFOS, FIOS = .008, 1100, 11000
# Pedaço do corpo que está sendo feito; cada um vira uma parte leve no jogo.
GRUPO = "tronco"
MAT = {}
PEDRA, PEDRA_CLARA, FENDA = "cf7340", "f0b07c", "4a2413"
MUSGO, MUSGO_ESCURO = "8aa534", "5c7d2a"
FOLHAS = ("4f6f28", "5a7b2d", "476524", "668733")
COURO, COURO_CLARO, BRONZE, LATAO = "4c3022", "694530", "9a6a35", "d9a648"


def linear(h):
    return (*[(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4) for v in (int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))], 1)


def objeto(nome, bm, material, suave=True):
    malha = bpy.data.meshes.new(nome)
    bm.to_mesh(malha)
    bm.free()
    if suave:
        malha.shade_smooth()
    o = bpy.data.objects.new(nome, malha)
    o.data.materials.append(material)
    o["grupo"] = GRUPO
    PERSONAGEM.objects.link(o)
    return o


def agora(grupo):
    global GRUPO
    GRUPO = grupo


# ---- Materiais ----

def material(nome, cor=None, aspero=.8, metal=0.0, emissao=0.0, grao=40, relevo=.15, atributo=None, varia=.12):
    m = bpy.data.materials.new(nome)
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    b = n["Principled BSDF"]
    b.inputs["Roughness"].default_value, b.inputs["Metallic"].default_value = aspero, metal
    coord = n.new("ShaderNodeTexCoord")
    ruido = n.new("ShaderNodeTexNoise")
    ruido.inputs["Scale"].default_value, ruido.inputs["Detail"].default_value = grao, 5
    l.new(coord.outputs["Object"], ruido.inputs["Vector"])
    if atributo:
        base = n.new("ShaderNodeVertexColor")
        base.layer_name = atributo
    else:
        base = n.new("ShaderNodeRGB")
        base.outputs[0].default_value = linear(cor)
    manchas = n.new("ShaderNodeTexNoise")
    manchas.inputs["Scale"].default_value = 6
    l.new(coord.outputs["Object"], manchas.inputs["Vector"])
    faixa = n.new("ShaderNodeMapRange")
    faixa.inputs["From Min"].default_value, faixa.inputs["From Max"].default_value = .3, .7
    faixa.inputs["To Min"].default_value, faixa.inputs["To Max"].default_value = 1 - varia * 1.6, 1 + varia * 1.6
    l.new(manchas.outputs[0], faixa.inputs["Value"])
    vezes = n.new("ShaderNodeVectorMath")
    vezes.operation = "SCALE"
    l.new(base.outputs[0], vezes.inputs[0])
    l.new(faixa.outputs[0], vezes.inputs["Scale"])
    l.new(vezes.outputs[0], b.inputs["Base Color"])
    if emissao:
        b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = linear(cor), emissao
    rel = n.new("ShaderNodeBump")
    rel.inputs["Strength"].default_value, rel.inputs["Distance"].default_value = relevo, .02
    l.new(ruido.outputs[0], rel.inputs["Height"])
    l.new(rel.outputs[0], b.inputs["Normal"])
    return m


# ---- Formas ----

def bloco(centro, meio, raio, giro=None, afina=0.0, redondo=False):
    """Caixa de quinas redondas; afina: quanto o topo é mais estreito que a base."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=9, use_grid_fill=True)
    meio, giro = Vector(meio), giro or Matrix.Identity(3)
    for v in bm.verts:
        p = Vector(v.co[i] * meio[i] for i in range(3))
        miolo = Vector(max(-(meio[i] - raio), min(meio[i] - raio, p[i])) for i in range(3))
        d = p - miolo
        p = miolo + (d.normalized() * raio if d.length > 1e-6 else d)
        if redondo:
            c = v.co.normalized()
            p = Vector(c[i] * meio[i] for i in range(3))
        k = 1 - afina * (p.z / meio.z)
        v.co = giro @ Vector((p.x * k, p.y * k, p.z)) + Vector(centro)
    return bm


def unir(*partes):
    bm = bmesh.new()
    for p in partes:
        m = bpy.data.meshes.new("t")
        p.to_mesh(m)
        p.free()
        bm.from_mesh(m)
        bpy.data.meshes.remove(m)
    return bm


def refazer(o, voxel, alisar=6):
    """Junta tudo numa casca só, de pontos iguais, para esculpir em cima."""
    bpy.context.view_layer.objects.active = o
    r = o.modifiers.new("r", "REMESH")
    r.mode, r.voxel_size, r.use_smooth_shade = "VOXEL", voxel, True
    s = o.modifiers.new("s", "SMOOTH")
    s.iterations, s.factor = alisar, .5
    malha = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    o.modifiers.clear()
    o.data = malha
    malha.shade_smooth()


def esculpir_pedra(o, semente, placas, musgo=0.0, fundo=.015, limite=None, achata=.45, inteiro=None):
    """Placas grandes separadas por poucas fendas largas, e musgo onde a chuva para."""
    m = o.data
    n = len(m.vertices)
    p, nor = np.empty(n * 3), np.empty(n * 3)
    m.vertices.foreach_get("co", p)
    m.vertices.foreach_get("normal", nor)
    p, nor = p.reshape(-1, 3), nor.reshape(-1, 3)
    rnd = np.random.default_rng(semente)
    # Os centros das placas saem da própria casca, bem espalhados.
    centros = [p[rnd.integers(n)]]
    sorteio = p[rnd.choice(n, min(n, 3000), False)]
    while len(centros) < placas:
        d = np.min([np.linalg.norm(sorteio - c, axis=1) for c in centros], axis=0) * rnd.uniform(.75, 1, len(sorteio))
        centros.append(sorteio[d.argmax()])
    torto = p + .010 * np.array([noise.noise_vector(Vector(q) * 7 + Vector((semente, 0, 0))) for q in p])
    d = np.stack([np.linalg.norm(torto - c, axis=1) for c in centros], 1)
    ordem = np.argsort(d, 1)
    a, b = np.take_along_axis(d, ordem[:, :1], 1)[:, 0], np.take_along_axis(d, ordem[:, 1:2], 1)[:, 0]
    borda = b - a
    so_lisa = np.array([inteiro(q) for q in p]) if inteiro else np.zeros(n)
    # Nem toda divisa vira fenda: um terço some, para sobrar pedra lisa.
    abre = rnd.random((placas, placas))
    abre = np.maximum(abre, abre.T)[ordem[:, 0], ordem[:, 1]] > .3
    fenda = np.exp(-(borda / .011) ** 4) * abre
    if inteiro:
        abre = abre * (1 - so_lisa)
        fenda = np.exp(-(borda / .011) ** 4) * abre
    # Cada placa puxa para o próprio plano: pedra talhada, e não pele.
    puxa = np.zeros(n)
    for k in range(placas):
        meu = ordem[:, 0] == k
        if meu.sum() < 8:
            continue
        eixo = nor[meu].mean(0)
        eixo /= np.linalg.norm(eixo) + 1e-9
        fora = (p[meu] - p[meu].mean(0)) @ eixo
        puxa[meu] = np.clip(-fora * achata, -.022, .016) * np.clip(nor[meu] @ eixo, 0, 1) + rnd.uniform(-.004, .006)
    # Some junto da divisa, senão ela sai serrilhada, e no rosto.
    s = np.clip(borda / .045, 0, 1)
    puxa *= s * s * (3 - 2 * s) * (1 - so_lisa)
    beira = np.exp(-((borda - .022) / .009) ** 2) * abre
    onda = np.array([noise.noise(Vector(q) * 5) for q in p])
    fino = np.array([noise.noise(Vector(q) * 16) for q in p])
    mancha = np.array([noise.noise(Vector(q) * 5.5 + Vector((9, semente, 2))) for q in p])
    verde = np.clip((nor[:, 2] * .75 + mancha * 1.1 - (1 - musgo)) * 7, 0, 1) if musgo else np.zeros(n)
    if limite:
        verde *= np.array([limite(q) for q in p])
    alto = -fundo * fenda * (1 - verde * .7) + puxa + .003 * onda + .0025 * fino + verde * (.010 + .006 * fino)
    p2 = p + nor * alto[:, None]
    m.vertices.foreach_set("co", p2.ravel())
    m.update()
    base, clara, escura, vm, ve = (np.array(linear(c)[:3]) for c in (PEDRA, PEDRA_CLARA, FENDA, MUSGO, MUSGO_ESCURO))
    tom = rnd.uniform(.88, 1.1, placas)[ordem[:, 0]] * (1 + .22 * onda + .18 * fino)
    cor = base * tom[:, None]
    cor = cor + (clara - cor) * (beira * .8)[:, None]
    cor = cor + (escura - cor) * (fenda * .97)[:, None]
    # Base mais escura, topo mais claro: dá peso sem depender da luz.
    cor *= (.88 + .2 * np.clip((p[:, 2] - p[:, 2].min()) / np.ptp(p[:, 2]), 0, 1))[:, None]
    vd = ve + (vm - ve) * np.clip(.55 + fino * 1.4, 0, 1)[:, None]
    cor = cor + (vd - cor) * verde[:, None]
    camada = m.color_attributes.new("cor", "FLOAT_COLOR", "POINT")
    camada.data.foreach_set("color", np.concatenate([cor, np.ones((n, 1))], 1).astype("f").ravel())
    return [(Vector(p2[i]), Vector(nor[i])) for i in rnd.choice(n, n, False) if verde[i] > .8]


def folhas(pontos, tamanho, cores, semente, cai=.7, abre=.35, nome="Folhas"):
    """Folhinhas grossas em cada ponto (lugar, normal), caídas para baixo."""
    rnd = random.Random(semente)
    porcor = [bmesh.new() for _ in cores]
    for lugar, normal in pontos:
        bm = porcor[rnd.randrange(len(cores))]
        t = tamanho * rnd.uniform(.7, 1.25)
        rumo = (normal * abre + Vector((rnd.uniform(-.35, .35), rnd.uniform(-.2, .2), -cai)) + Vector((0, 0, .001))).normalized()
        lado = rumo.cross(normal)
        if lado.length < .05:
            lado = Vector((1, 0, 0))
        lado.normalize()
        cima = lado.cross(rumo)
        linha = [(0, .16, 0), (.35, .38, .10), (.7, .27, .10), (1, 0, 0)]
        esq = [bm.verts.new(lugar + (rumo * a - lado * l * 1.0 + cima * (h - .10 * (l > 0))) * t) for a, l, h in linha[:3]]
        mei = [bm.verts.new(lugar + (rumo * a + cima * (h + .07)) * t) for a, l, h in linha[:3]]
        dir_ = [bm.verts.new(lugar + (rumo * a + lado * l * 1.0 + cima * (h - .10 * (l > 0))) * t) for a, l, h in linha[:3]]
        fim = bm.verts.new(lugar + rumo * t)
        for i in range(2):
            bm.faces.new((esq[i], esq[i + 1], mei[i + 1], mei[i]))
            bm.faces.new((mei[i], mei[i + 1], dir_[i + 1], dir_[i]))
        bm.faces.new((esq[2], fim, mei[2]))
        bm.faces.new((mei[2], fim, dir_[2]))
    # A frente da folha é o lado de fora.
    for bm in porcor:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    return [objeto(nome, bm, MAT["folha" + c], True) for bm, c in zip(porcor, cores)]


def espalhar(o, quantos, semente, filtro=None):
    """Pontos na casca do objeto, na proporção da área das faces."""
    rnd = random.Random(semente)
    fs = list(o.data.polygons)
    areas = [f.area for f in fs]
    saida = []
    for f in rnd.choices(fs, areas, k=quantos * 3):
        ps = [o.data.vertices[i].co for i in f.vertices]
        q = sum((x * rnd.random() for x in ps), Vector()) if False else f.center + (ps[0] - f.center) * rnd.uniform(-.8, .8)
        if filtro is None or filtro(q, f.normal):
            saida.append((q.copy(), f.normal.copy()))
        if len(saida) == quantos:
            break
    return saida


def tubo(nome, pontos, raio, mat, lados=10, achata=1.0):
    bm = bmesh.new()
    aneis = []
    for i, p in enumerate(pontos):
        p = Vector(p)
        t = (Vector(pontos[min(i + 1, len(pontos) - 1)]) - Vector(pontos[max(i - 1, 0)])).normalized()
        u = t.cross(Vector((0, 0, 1)) if abs(t.z) < .9 else Vector((0, 1, 0))).normalized()
        w = t.cross(u)
        aneis.append([bm.verts.new(p + (u * math.cos(a) + w * math.sin(a) * achata) * raio) for a in (2 * math.pi * k / lados for k in range(lados))])
    for a, b in zip(aneis, aneis[1:]):
        for k in range(lados):
            bm.faces.new((a[k], a[(k + 1) % lados], b[(k + 1) % lados], b[k]))
    for x in (aneis[0], aneis[-1]):
        bm.faces.new(x)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return objeto(nome, bm, mat)


def torneado(nome, perfil, mat, centro=(0, 0, 0), fundo=1.0, lados=48, quadrado=0.0):
    """Perfil (raio, altura) girado em volta de Z; quadrado: 0 é círculo, perto de 1 é quase quadrado."""
    bm = bmesh.new()
    aneis = []
    for r, z in perfil:
        anel = []
        for k in range(lados):
            a = 2 * math.pi * k / lados
            c, s = math.cos(a), math.sin(a)
            e = 2 + 4 * quadrado
            q = (abs(c) ** e + abs(s) ** e) ** (-1 / e)
            anel.append(bm.verts.new((centro[0] + c * r * q, centro[1] + s * r * q * fundo, centro[2] + z)))
        aneis.append(anel)
    for a, b in zip(aneis, aneis[1:]):
        for k in range(lados):
            bm.faces.new((a[k], a[(k + 1) % lados], b[(k + 1) % lados], b[k]))
    bm.faces.new(aneis[-1])
    bm.faces.new(aneis[0])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return objeto(nome, bm, mat)


# ---- O tronco: a roupa segue a mesma conta ----

#        altura, meia largura, meio fundo, avanço da barriga
TRONCO = [(.25, .25, .2, .02), (.31, .325, .275, .045), (.39, .38, .33, .075), (.49, .405, .355, .095), (.59, .39, .335, .08), (.70, .34, .275, .045), (.82, .285, .225, .015), (.93, .24, .19, .0)]


def medida(z):
    z = max(TRONCO[0][0], min(TRONCO[-1][0], z))
    for a, b in zip(TRONCO, TRONCO[1:]):
        if z <= b[0]:
            t = (z - a[0]) / (b[0] - a[0])
            return [a[i] + (b[i] - a[i]) * t for i in (1, 2, 3)]
    return TRONCO[-1][1:]


def no_tronco(graus, z, folga=0.0):
    """Ponto da casca do tronco; 0 grau é a frente (+Y), positivo é o lado direito dele (+X)."""
    l, f, y = medida(z)
    a = math.radians(graus)
    s, c = math.sin(a), math.cos(a)
    q = (abs(s) ** 2.5 + abs(c) ** 2.5) ** (-1 / 2.5)
    return Vector((s * q * (l + folga), y + c * q * (f + folga), z))


def pano(nome, conta, colunas, linhas, grossura, mat):
    bm = bmesh.new()
    v = [[bm.verts.new(conta(i / colunas, j / linhas)) for i in range(colunas + 1)] for j in range(linhas + 1)]
    for j in range(linhas):
        for i in range(colunas):
            bm.faces.new((v[j][i], v[j][i + 1], v[j + 1][i + 1], v[j + 1][i]))
    o = objeto(nome, bm, mat)
    s = o.modifiers.new("s", "SOLIDIFY")
    s.thickness, s.offset = grossura, 0
    b = o.modifiers.new("b", "BEVEL")
    b.width, b.segments, b.limit_method, b.angle_limit = grossura * .42, 3, "ANGLE", math.radians(50)
    return o


# ---- O Gelmo ----

def membro(pontos, raios, quadrado=.45):
    """Pilha de blocos arredondados ao longo do braço."""
    partes = []
    for (a, b), (r, s) in zip(zip(pontos, pontos[1:]), zip(raios, raios[1:])):
        a, b = Vector(a), Vector(b)
        giro = (b - a).to_track_quat("Z", "Y").to_matrix()
        m = (r + s) / 2
        partes.append(bloco((a + b) / 2, (m, m, (b - a).length / 2 + m * .35), m * (1 - quadrado * .5), giro, (r - s) / (r + s)))
    return unir(*partes)


def modelar(capacete=True, repouso=False):
    """Repouso: braços e mãos onde o esqueleto do jogo os quer, com os dedos para baixo."""
    tufos = []
    agora("tronco")
    # Tronco
    bm = bmesh.new()
    aneis = [[bm.verts.new(no_tronco(k * 360 / 56, .25 + .68 * j / 24)) for k in range(56)] for j in range(25)]
    for a, b in zip(aneis, aneis[1:]):
        for k in range(56):
            bm.faces.new((a[k], a[(k + 1) % 56], b[(k + 1) % 56], b[k]))
    bm.faces.new(aneis[0])
    bm.faces.new(aneis[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    corpo = objeto("Tronco", unir(bm, bloco((0, 0, .9), (.2, .17, .08), .07)), MAT["pedra"])
    refazer(corpo, VOXEL, 10)
    tufos += [(*t, GRUPO) for t in esculpir_pedra(corpo, 3, 13, .36)]
    # Pernas curtas, com pé de pedra
    for l in (1, -1):
        agora("perna_d" if l > 0 else "perna_e")
        perna = objeto("Perna", unir(bloco((l * .165, 0, .22), (.125, .135, .16), .07), bloco((l * .175, .035, .085), (.145, .185, .085), .07)), MAT["pedra"])
        refazer(perna, VOXEL, 8)
        tufos += [(*t, GRUPO) for t in esculpir_pedra(perna, 11 + l, 6, .42)]
    # Cabeça em bloco
    agora("cabeca")
    cabeca = objeto("Cabeca", unir(bloco((0, .01, 1.13), (.262, .235, .245), .135, afina=.03)), MAT["pedra"])
    refazer(cabeca, VOXEL, 6)
    livre = (lambda q: float(q[2] < 1.2 or q[2] > 1.27)) if capacete else (lambda q: 1.0)
    # O rosto fica limpo: musgo só em cima e nos lados.
    tufos += [(*t, GRUPO) for t in esculpir_pedra(cabeca, 7, 9, .62 if not capacete else .3, limite=lambda q: float(q[1] < .16 or q[2] > 1.31), inteiro=lambda q: float(np.clip((q[1] - .12) / .06, 0, 1) * np.clip((.19 - abs(q[0])) / .04, 0, 1) * np.clip((1.31 - q[2]) / .03, 0, 1)))]
    agora("nariz")
    nariz = objeto("Nariz", bloco((0, .275, 1.075), (.05, .055, .045), .04), MAT["pedra"])
    refazer(nariz, .008, 3)
    esculpir_pedra(nariz, 5, 2, 0, .0, inteiro=lambda q: 1.0)
    agora("olhos")
    for l in (1, -1):
        y = na_casca(cabeca, l * .1, 1.14)
        objeto("Olho", bloco((l * .1, y + .003, 1.14), (.031, .016, .054), .0155), MAT["olho"])
        brilho = bmesh.new()
        bmesh.ops.create_uvsphere(brilho, u_segments=12, v_segments=8, radius=.011)
        bmesh.ops.translate(brilho, verts=brilho.verts, vec=(l * .1 + .009, y + .016, 1.165))
        objeto("Brilho", brilho, MAT["brilho"])
    # Braços grandes e luvas de couro com polegar
    for l in (1, -1) if repouso else ():
        s = "_d" if l > 0 else "_e"
        k = 1 / MEDIDA

        def em(x, y, z):
            return (l * x * k, y * k, z * k)
        agora("braco" + s)
        braco = objeto("Braco", unir(bloco(em(.345, 0, .79), (.125, .12, .108), .088, Matrix.Rotation(l * .5, 3, "Y")), membro([em(.36, 0, .79), em(.45, 0, .61), em(.46, .02, .435)], [.09, .092, .098])), MAT["pedra"])
        refazer(braco, VOXEL, 7)
        tufos += [(*t, GRUPO) for t in esculpir_pedra(braco, 21 + l, 7, .46)]
        agora("luva" + s)
        luva = objeto("Luva", unir(
            bloco(em(.46, .028, .372), (.078, .108, .086), .062),
            bloco(em(.458, .036, .268), (.058, .098, .072), .05),
            membro([em(.452, .10, .40), em(.44, .158, .318)], [.044, .038], .2)), MAT["couro"])
        refazer(luva, .011, 7)
        agora("punho" + s)
        punho = torneado("Punho", [(.098, -.045), (.112, -.045), (.118, -.035), (.118, .03), (.112, .042), (.098, .042)], MAT["punho"], quadrado=.3, lados=36)
        punho.matrix_world = Matrix.Translation(em(.459, .016, .452))
    for l in (1, -1) if not repouso else ():
        ombro, cotovelo, pulso = (l * .315, 0, .80), (l * .465, .0, .63), (l * .52, .05, .465)
        braco = objeto("Braco", unir(bloco((l * .34, 0, .795), (.115, .118, .105), .085, Matrix.Rotation(l * .5, 3, "Y")), membro([ombro, cotovelo, pulso], [.088, .092, .105])), MAT["pedra"])
        refazer(braco, VOXEL, 7)
        tufos += [(*t, GRUPO) for t in esculpir_pedra(braco, 21 + l, 7, .46)]
        eixo = (Vector(pulso) - Vector(cotovelo)).normalized()
        giro = (-eixo).to_track_quat("Z", "Y").to_matrix()
        luva = objeto("Luva", unir(
            bloco(Vector(pulso) + eixo * .10, (.092, .118, .105), .072, giro),
            bloco(Vector(pulso) + eixo * .185 + Vector((-l * .012, .012, 0)), (.08, .105, .06), .055, giro),
            membro([Vector(pulso) + eixo * .07 + Vector((-l * .02, .085, 0)), Vector(pulso) + eixo * .165 + Vector((-l * .055, .155, 0))], [.044, .038], .2)), MAT["couro"])
        refazer(luva, .011, 7)
        punho = torneado("Punho", [(.108, -.045), (.124, -.045), (.13, -.035), (.13, .03), (.124, .042), (.108, .042)], MAT["couroclaro"], quadrado=.3, lados=36)
        punho.matrix_world = Matrix.Translation(Vector(pulso) + eixo * .015) @ giro.to_4x4()
    agora("avental")
    # Avental: abre embaixo e deixa a semente à mostra
    def avental(u, v):
        graus, z = (u - .5) * 2 * (50 - 4 * (1 - v)), .205 + (.50 - .205) * v
        p = no_tronco(graus, max(z, .40), .024 + .016 * (1 - v) ** 2)
        return Vector((p.x, p.y, z + (.035 - .06 * v) * (graus / 50) ** 2 + .03 * v))
    pano("Avental", avental, 40, 18, .024, MAT["couro"])
    pano("Barra", lambda u, v: avental(u, .925 + .075 * v) + (avental(u, 1) - Vector((0, .02, .5))).normalized() * .012, 40, 3, .018, MAT["couroclaro"])
    pano("BolsoFrente", lambda u, v: no_tronco((u - .5) * 36, .335 + .10 * v, .042), 14, 6, .018, MAT["couroclaro"])
    # Cinto atrás e alças por cima dos ombros
    agora("cinto")
    pano("Cinto", lambda u, v: no_tronco(47 + u * 266, .455 + .055 * v, .02), 60, 3, .022, MAT["couroclaro"])
    for l in (1, -1):
        agora("alca_d" if l > 0 else "alca_e")

        def alca(u, v, l=l):
            t = v * 2
            larga = (u - .5) * .075
            if t < .86:
                z = .49 + (.905 - .49) * t / .86
                p = no_tronco(l * (32 - 2 * t), z, .034)
                return p + Vector((larga, 0, 0))
            if t > 1.14:
                z = .905 - (.905 - .48) * (t - 1.14) / .86
                p = no_tronco(180 - l * (32 - 14 * (t - 1.14)), z, .02)
                return p + Vector((larga, 0, 0))
            k = (t - .86) / .28 * math.pi
            y0, y1 = no_tronco(l * 30, .905, .034), no_tronco(180 - l * 32, .905, .034)
            m, r = (y0 + y1) / 2, (y0.y - y1.y) / 2
            return Vector((m.x + larga, m.y + r * math.cos(k), .905 + .055 * math.sin(k)))
        pano("Alca", alca, 4, 46, .02, MAT["couroclaro"])
        q = no_tronco(l * 32, .485, .046)
        botao = torneado("Botao", [(.0, -.012), (.03, -.012), (.034, -.004), (.032, .008), (.02, .015), (.0, .017)][1:], MAT["latao"], lados=24)
        fora = (q - Vector((0, .08, .5))).normalized()
        botao.matrix_world = Matrix.Translation(q) @ fora.to_track_quat("Z", "Y").to_matrix().to_4x4()
    # A semente da árvore-mãe, num ninho de musgo
    agora("semente")
    z = .635
    baixo, alto = (Vector((0, na_casca(corpo, 0, h), h)) for h in (z - .08, z + .08))
    subida = (alto - baixo).normalized()
    lugar, tras = (baixo + alto) / 2, subida.cross(Vector((1, 0, 0)))
    semente = objeto("Semente", gomos(.058, .092, 6), MAT["semente"])
    semente.matrix_world = Matrix.Translation(lugar + tras * .016) @ Matrix((Vector((1, 0, 0)), tras, subida)).transposed().to_4x4()
    agora("ninho")
    anel = [(no_ninho(corpo, lugar + Vector((math.cos(a) * .075, 0, 0)) + subida * math.sin(a) * .108), (tras + (Vector((math.cos(a), 0, 0)) + subida * math.sin(a)) * .7).normalized()) for a in (2 * math.pi * k / 70 for k in range(70))]
    folhas(anel, .036, FOLHAS[1:], 5, cai=.15, abre=.8)
    # Barba, bigode e sobrancelhas de folhas
    agora("barba")
    pontas = [(-.215, .19, .945, .062), (-.12, .24, .905, .068), (0, .265, .87, .078), (.12, .24, .905, .068), (.215, .19, .945, .062), (-.13, .235, .985, .07), (.13, .235, .985, .07), (0, .25, .97, .085), (-.245, .12, 1.0, .05), (.245, .12, 1.0, .05)]
    bola = []
    for x, y, zc, r in pontas:
        b = bmesh.new()
        bmesh.ops.create_uvsphere(b, u_segments=20, v_segments=14, radius=1)
        for v in b.verts:
            # Cada mecha termina em ponta.
            if v.co.z < 0:
                v.co.x *= 1 - .55 * v.co.z ** 2
                v.co.z *= 1.75
            v.co = Vector((x + v.co.x * r, y + v.co.y * r * .72, zc + v.co.z * r * (.85 if v.co.z > 0 else 1.0)))
        bola.append(b)
    barba = objeto("Barba", unir(*bola), MAT["folha" + FOLHAS[2]])
    refazer(barba, .009, 4)
    encrespar(barba, 3)
    folhas(sorted(espalhar(barba, FIOS, 2, lambda q, n: n.y > -.35), key=lambda t: t[0].z), .017, FOLHAS, 3, cai=.55, abre=.75)
    for l in (1, -1):
        for nome, centro, meio, inclina in (("Bigode", (l * .072, .292, 1.012), (.085, .034, .034), l * .28), ("Sobrancelha", (l * .108, .252, 1.225), (.082, .034, .03), -l * .16 if capacete else -l * .2)):
            agora("bigode" if nome == "Bigode" else "sobrancelha" + ("_d" if l > 0 else "_e"))
            f = objeto(nome, bloco(centro, meio, .029, Matrix.Rotation(inclina, 3, "Y")), MAT["folha" + FOLHAS[2]])
            refazer(f, .007, 3)
            encrespar(f, 5, .006)
            folhas(espalhar(f, FIOS // 9, 8 + l, lambda q, n: n.y > -.2), .015, FOLHAS, 9 + l, cai=.4, abre=.75)
    # Flores na barba, uma ou outra
    rnd = random.Random(4)
    agora("flores")
    for x, zc, cor in ((-.15, .92, "d9443f"), (.085, .895, "5a8fe6"), (.185, .955, "f08db4"), (-.035, .845, "f08db4")):
        flor(Vector((x, na_casca(barba, x, zc) + .034, zc)), .034, cor, rnd.random())
    # Tufos do musgo na pedra
    vale = [t for t in random.Random(1).sample(tufos, min(len(tufos), int(2 * TUFOS * (1 if capacete else 1.4)))) if not (capacete and t[0].z > 1.2)]
    for grupo in dict.fromkeys(t[2] for t in vale):
        agora(grupo)
        folhas([t[:2] for t in vale if t[2] == grupo], .018, ("6f8f2c", "8aa534"), 6, cai=.1, abre=.6)
    if capacete:
        agora("capacete")
        capacete_de_bronze()


def capacete_de_bronze():
    """Equipamento, e não parte do corpo: ferramentas/cavaleiro.py o leva para o jogo."""
    torneado("Capacete", DOMO, MAT["bronze"], (0, .005, 1.262), .93, quadrado=.3)
    torneado("Aba", [(.262, -.034), (.286, -.034), (.296, -.026), (.296, .026), (.286, .034), (.262, .034)], MAT["bronze"], (0, .005, 1.262), .93, quadrado=.3)
    # Crista de reforço da frente até atrás, e um tufo de musgo que cresceu nela.
    pano("Crista", lambda u, v: crista((u - .5) * .07, v), 3, 40, .022, MAT["bronze"])
    for k in range(10):
        a = 2 * math.pi * (k + .5) / 10
        e = 2 + 4 * .3
        c, s = math.cos(a), math.sin(a)
        q = (abs(c) ** e + abs(s) ** e) ** (-1 / e)
        r = objeto("Rebite", bloco((c * .296 * q, .005 + s * .296 * q * .93, 1.264), (.013, .013, .013), .0125), MAT["latao"])


def encrespar(o, semente, quanto=.009):
    """Almofadinhas de musgo: gomos pequenos e redondos por toda a casca."""
    for v in [(v, v.co.copy(), v.normal.copy()) for v in o.data.vertices]:
        d = noise.voronoi(v[1] * 24 + Vector((semente, 0, 0)))[0][0]
        v[0].co = v[1] + v[2] * (quanto * (1 - 2.2 * d) + quanto * .5 * noise.noise(v[1] * 60))
    o.data.update()


def no_ninho(o, p):
    return Vector((p.x, na_casca(o, p.x, p.z), p.z))


def na_casca(o, x, z):
    """Onde a casca do objeto fica, vista de frente."""
    bpy.context.view_layer.update()
    achou, lugar, _, _ = o.ray_cast(Vector((x, 2, z)), Vector((0, -1, 0)))
    return lugar.y if achou else 0.0


def gomos(raio, alto, quantos, por_gomo=8, aneis_=22):
    """Semente em pé, de gomos, com a ponta em cima."""
    bm = bmesh.new()
    n, m = quantos * por_gomo, aneis_
    aneis = []
    for j in range(1, m):
        t = j / m
        r = raio * math.sin(math.pi * t ** .8) ** .8 * 1.0
        aneis.append([bm.verts.new((math.cos(a) * r * k, math.sin(a) * r * k * .75, alto * (2 * t - 1))) for a, k in ((2 * math.pi * i / n, .86 + .14 * abs(math.sin(math.pi * i / por_gomo)) ** .6) for i in range(n))])
    for a, b in zip(aneis, aneis[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(aneis[0])
    bm.faces.new(aneis[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


DOMO = [(.275, .0), (.274, .04), (.264, .09), (.243, .135), (.21, .178), (.165, .212), (.11, .235), (.05, .247), (.012, .249)]


def crista(x, v):
    """Ponto na curva do capacete, da frente (0) até atrás (1)."""
    t = abs(1 - 2 * v)
    k = (1 - t) * (len(DOMO) - 1)
    i = min(int(k), len(DOMO) - 2)
    (r0, z0), (r1, z1) = DOMO[i], DOMO[i + 1]
    r, z = r0 + (r1 - r0) * (k - i), z0 + (z1 - z0) * (k - i)
    if v in (0, 1) or t < .03:
        r = r * t / .03 if t < .03 else r
    return Vector((x, .005 + math.copysign(r * .93 + .004, 1 - 2 * v), 1.264 + z + .004))


def flor(lugar, raio, cor, gira):
    partes = []
    for k in range(5):
        a = 2 * math.pi * (k + gira) / 5
        partes.append(bloco(lugar + Vector((math.cos(a) * raio * .68, .004, math.sin(a) * raio * .68)), (raio * .46, .008, raio * .46), .0079, redondo=True))
    objeto("Petalas", unir(*partes), MAT["flor" + cor])
    objeto("Miolo", bloco(lugar + Vector((0, .012, 0)), (raio * .34, .012, raio * .34), .0119, redondo=True), MAT["latao"])


# ---- Fotos ----

def materiais():
    m = {"pedra": material("Pedra", atributo="cor", aspero=.86, grao=55, relevo=.28),
         "couro": material("Couro", COURO, .72, grao=90, relevo=.25), "couroclaro": material("CouroClaro", COURO_CLARO, .7, grao=90, relevo=.25),
         # Quase branco: a cor do ofício vem do jogo.
         "punho": material("CouroDoPunho", "d8d4ce", .7, grao=90, relevo=.3),
         "bronze": material("Bronze", BRONZE, .38, .85, grao=14, relevo=.12, varia=.2), "latao": material("Latao", LATAO, .35, .7, relevo=.05),
         "olho": material("Olho", "14100d", .25, relevo=0), "brilho": material("Brilho", "ffffff", .3, emissao=.8, relevo=0),
         "semente": material("Semente", "f08a10", .4, emissao=.25, relevo=.05)}
    for c in (*FOLHAS, "6f8f2c", "8aa534"):
        m["folha" + c] = material("Folha" + c, c, .75, relevo=.05)
    for c in FLORES:
        m["flor" + c] = material("Flor" + c, c, .7, relevo=0)
    return m


def cenario():
    cena = bpy.context.scene
    cena.render.engine = "BLENDER_EEVEE"
    cena.eevee.taa_render_samples = 24 if PREVIA else 64
    cena.view_settings.view_transform = "AgX"
    cena.view_settings.look = "AgX - Medium High Contrast"
    mundo = bpy.data.worlds.new("m")
    cena.world = mundo
    mundo.use_nodes = True
    mundo.node_tree.nodes["Background"].inputs[0].default_value = linear("9fb9d6")
    mundo.node_tree.nodes["Background"].inputs[1].default_value = .75
    for energia, giro, cor, macio in ((3.6, (48, 0, 150), "fff0d8", .12), (.9, (62, 0, 235), "cfe0ff", .6), (1.2, (60, 0, -20), "ffe2b8", .4)):
        luz = bpy.data.objects.new("sol", bpy.data.lights.new("sol", "SUN"))
        luz.data.energy, luz.data.color, luz.data.angle = energia, linear(cor)[:3], macio
        luz.rotation_euler = [math.radians(a) for a in giro]
        cena.collection.objects.link(luz)
    chao = bpy.data.objects.new("chao", bpy.data.meshes.new("chao"))
    chao.data.from_pydata([(-99, -99, 0), (99, -99, 0), (99, 99, 0), (-99, 99, 0)], [], [(0, 1, 2, 3)])
    chao.data.materials.append(material("Chao", "87993f", .95, grao=9, relevo=.1))
    cena.collection.objects.link(chao)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cena.collection.objects.link(cam)
    cena.camera = cam
    return cam


def tirar(cam, nome, alvo, graus, dist, alto, lente=60, tela=(1400, 1000)):
    cena = bpy.context.scene
    a, alvo = math.radians(graus), Vector(alvo)
    cam.location = alvo + Vector((math.sin(a) * dist, math.cos(a) * dist, alto))
    cam.rotation_euler = (alvo - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lente
    k = .5 if PREVIA else 1
    cena.render.resolution_x, cena.render.resolution_y = int(tela[0] * k), int(tela[1] * k)
    cena.render.filepath = os.path.join(PASTA, nome + ".png")
    bpy.ops.render.render(write_still=True)


def copia(colecao, lugar, giro=0.0, escala=1.0):
    """Uma instância do personagem pronto noutro lugar da cena."""
    o = bpy.data.objects.new("copia", None)
    o.instance_type, o.instance_collection = "COLLECTION", colecao
    o.location, o.rotation_euler.z, o.scale = lugar, math.radians(giro), [escala] * 3
    bpy.context.scene.collection.objects.link(o)
    return o


def nova_colecao(nome):
    global PERSONAGEM
    PERSONAGEM = bpy.data.collections.new(nome)
    bpy.context.scene.collection.children.link(PERSONAGEM)
    return PERSONAGEM


def esconder(colecao):
    # Só o original some; as cópias continuam a aparecer.
    bpy.context.view_layer.layer_collection.children[colecao.name].exclude = True


def atual():
    c = nova_colecao("Atual")
    antes = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(AQUI, "..", "godot", "modelos", "gelmo.glb"))
    for o in set(bpy.data.objects) - antes:
        for x in list(o.users_collection):
            x.objects.unlink(o)
        if o.type == "MESH" and (o.name.startswith("Martelo") or "Longe" in o.name or "Miudo" in o.name or not o.data.materials):
            bpy.data.objects.remove(o)
            continue
        c.objects.link(o)
        if o.type == "ARMATURE":
            acao = next((a for a in bpy.data.actions if a.name.split("_Arm")[0] == "parado"), None)
            if acao:
                o.animation_data_create()
                for t in o.animation_data.nla_tracks:
                    t.mute = True
                o.animation_data.action = acao
                if acao.slots:
                    o.animation_data.action_slot = acao.slots[0]
    bpy.context.scene.frame_set(10)
    return c


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    PASTA, PREVIA = os.path.abspath(args[0]), "previa" in args
    VOXEL, TUFOS, FIOS = (.012, 500, 5000) if PREVIA else (.008, 1100, 11000)
    os.makedirs(PASTA, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MAT = materiais()
    cam = cenario()
    com = nova_colecao("Com")
    modelar(True)
    bpy.context.view_layer.update()
    esconder(com)
    sem = nova_colecao("Sem")
    modelar(False)
    esconder(sem)
    velho = atual()
    esconder(velho)
    # Altura do atual, 1,7: o novo mede 1,54 de desenho.
    E = 1.7 / 1.54
    for col, x, esc in ((velho, 1.5, 1), (com, 0, E), (sem, -1.5, E)):
        copia(col, (x, 0, 0), 0, esc)
    tirar(cam, "lado-a-lado", (0, 0, .82), 0, 7.9, .7, 62, (1700, 900))
    tirar(cam, "perto", (0, 0, .92), 24, 4.0, .45, 62, (1100, 1200))
    if not PREVIA or "tudo" in args:
        copia(com, (30, 40, 0), 0, E)
        tirar(cam, "costas", (30, 40, .88), 155, 4.4, .8, 62, (1100, 1200))
        tirar(cam, "lado", (30, 40, .88), 85, 4.4, .5, 62, (1100, 1200))
        for i, (x, y, giro) in enumerate(((-2.2, .6, 20), (-1.1, -.7, -30), (.2, .5, 160), (1.3, -.5, 60), (2.4, .5, -10))):
            copia(com if i % 2 == 0 else sem, (60 + x, y, 0), giro, E)
            copia(velho, (60 + x, y - 4.2, 0), giro, 1)
        tirar(cam, "de-longe", (60, -1.8, .5), 0, 12, 10, 62, (1500, 1000))
