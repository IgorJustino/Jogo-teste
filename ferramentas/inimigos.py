"""Os contaminados prontos para o jogo: corpo leve, texturas, esqueleto e animações. O desenho vem de contaminados.py.

Um Blender por vez, sempre: blender --background --factory-startup --python ferramentas/inimigos.py -- PEDIDO
  modelo vulto arquivo.blend [previa]     esculpe, assa as texturas no corpo leve e põe o esqueleto (pedra e madeira)
  poses arquivo.blend pasta               uma folha com quadros de cada animação, para conferir
  foto arquivo.blend saida.png            as duas famílias ao lado do Gelmo
  video arquivo.blend saida.mp4           as animações, uma depois da outra
  jogo arquivo.blend saida.glb            o que a Godot abre
Pedra e madeira usam o mesmo esqueleto e as mesmas animações. Medidas em blocos; a frente é +Y.
"""
import ctypes
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import contaminados as k
import gelmo_bloco as b

V = Vector
QPS = 30
# Tamanho de cada corpo em relação ao desenho de k.curvado, já em blocos.
TAMANHO = {"vulto": 1.12 * k.ESCALA, "lasca": .6 * k.ESCALA, "colosso": 1.62 * k.ESCALA, "fundeiro": 1.2 * k.ESCALA, "matriz": 1.62 * k.ESCALA}
# Largura do corpo e grossura dos braços direito e esquerdo pedidas a k.curvado: mudam o lugar dos ossos.
FEITIO = {"vulto": (1, 1, 1), "lasca": (1.05, 1.15, 1.15), "colosso": (1.16, 1.75, 1.2), "fundeiro": (.95, 1, 1.12), "matriz": None}
# O braço que atira já nasce erguido. Estes ossos ficam no lugar dos comuns, nas medidas do desenho de k.fundeiro.
PROPRIOS = {"fundeiro": {"ombro_d": ("peito", (.24, .06, 1.26), (.5, .07, 1.32)), "braco_d": ("ombro_d", (.54, .06, 1.34), (.83, -.08, 1.58)),
                         "antebraco_d": ("braco_d", (.83, -.08, 1.58), (.86, .04, 1.99)), "punho_d": ("antebraco_d", (.86, .04, 1.99), (.86, .05, 2.2)),
                         "pedra": ("punho_d", (.86, .05, 2.4), (.86, .05, 2.6))}}
# A Matriz não tem nada do esqueleto comum: quatro patas, e o braço que atira sai das costas.
PROPRIOS["matriz"] = {"raiz": (None, (0, 0, 0), (0, 0, .2)), "quadril": ("raiz", (0, -.5, .85), (0, -.2, .95)), "peito": ("quadril", (0, .1, .95), (0, .45, 1.0)),
                      "pescoco": ("peito", (0, .55, .92), (0, .68, .92)), "cabeca": ("pescoco", (0, .7, .92), (0, 1.0, .95)), "queixo": ("cabeca", (0, .78, .76), (0, 1.05, .7)),
                      "ombro_d": ("peito", (.45, -.02, 1.45), (.66, -.03, 1.55)), "braco_d": ("ombro_d", (.72, -.05, 1.58), (1.1, -.14, 1.82)),
                      "antebraco_d": ("braco_d", (1.1, -.14, 1.82), (1.13, -.02, 2.2)), "punho_d": ("antebraco_d", (1.13, -.02, 2.2), (1.13, -.01, 2.4)),
                      "pedra": ("punho_d", (1.13, -.01, 2.66), (1.13, -.01, 2.86))}
for _l, _s in ((1, "_d"), (-1, "_e")):
    PROPRIOS["matriz"] |= {"frente" + _s: ("peito", (_l * .6, .42, 1.05), (_l * .86, .46, .78)), "munheca" + _s: ("frente" + _s, (_l * .86, .46, .78), (_l * .95, .62, .34)),
                           "pata" + _s: ("munheca" + _s, (_l * .95, .62, .34), (_l * .95, .72, .12)), "coxa" + _s: ("quadril", (_l * .62, -.55, .98), (_l * .86, -.5, .55)),
                           "canela" + _s: ("coxa" + _s, (_l * .86, -.5, .55), (_l * .87, -.5, .16)), "pe" + _s: ("canela" + _s, (_l * .87, -.5, .16), (_l * .88, -.3, .05))}
FACES_DO_CORPO = {"vulto": 4600, "lasca": 2600, "colosso": 6000, "fundeiro": 4800, "matriz": 6400}
FACES_DA_SOLTA = 260
# Lado da imagem de cada corpo: o grande aparece grande na tela.
IMAGEM = {"vulto": 1024, "lasca": 1024, "colosso": 2048, "fundeiro": 1024, "matriz": 2048}
FACES_DE_LONGE = 1500


def com_calma():
    """O computador é de quem joga: prioridade baixa e metade dos núcleos."""
    if os.name == "nt":
        nucleo = ctypes.windll.kernel32
        nucleo.GetCurrentProcess.restype = ctypes.c_void_p
        nucleo.SetPriorityClass(ctypes.c_void_p(nucleo.GetCurrentProcess()), 0x4000)
    r = bpy.context.scene.render
    r.threads_mode, r.threads = "FIXED", max(2, (os.cpu_count() or 4) // 2)


# ---- Esqueleto ----

def esqueleto(e, largo=1, direito=1, esquerdo=1):
    ossos = {"raiz": (None, (0, 0, 0), (0, 0, .2)), "quadril": ("raiz", (0, -.33, .6), (0, -.26, .74)), "barriga": ("quadril", (0, -.26, .72), (0, -.15, .92)),
             "peito": ("barriga", (0, -.12, .93), (0, .1, 1.1)), "pescoco": ("peito", (0, .1, 1.0), (0, .27, 1.0)), "cabeca": ("pescoco", (0, .28, 1.02), (0, .5, 1.05)),
             "queixo": ("cabeca", (0, .36, .95), (0, .55, .9))}
    for l, s in ((1, "_d"), (-1, "_e")):
        ossos |= {"ombro" + s: ("peito", (l * .2, .05, 1.05), (l * .42, .09, 1.03)), "braco" + s: ("ombro" + s, (l * .44, .09, 1.0), (l * .575, .165, .67)),
                  "antebraco" + s: ("braco" + s, (l * .575, .165, .67), (l * .55, .35, .245)), "punho" + s: ("antebraco" + s, (l * .55, .35, .245), (l * .55, .45, .09)),
                  "coxa" + s: ("quadril", (l * .16, -.33, .55), (l * .25, -.085, .355)), "canela" + s: ("coxa" + s, (l * .25, -.085, .355), (l * .22, -.29, .12)),
                  "pe" + s: ("canela" + s, (l * .22, -.29, .12), (l * .23, -.1, .03))}
    def no_corpo(n, p):
        if not n.startswith(("ombro", "braco", "antebraco", "punho")):
            return V((p[0] * largo, p[1], p[2])) * e
        # O braço grosso abre mais, e o punho grande põe o pulso mais alto.
        grosso = direito if n.endswith("_d") else esquerdo
        return V((p[0] * largo * (1 + .16 * (grosso - 1)), p[1], p[2] + (.115 * (grosso - 1) if p[2] < .3 else 0))) * e
    return {n: (pai, no_corpo(n, a), no_corpo(n, c)) for n, (pai, a, c) in ossos.items()}


def criar_esqueleto(nome):
    e = TAMANHO[nome]
    dados = bpy.data.armatures.new(nome)
    arm = bpy.data.objects.new(nome, dados)
    arm["e"] = e
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    proprios = {n: (pai, V(a) * k.ESCALA, V(c) * k.ESCALA) for n, (pai, a, c) in PROPRIOS.get(nome, {}).items()}
    for n, (pai, a, c) in ((esqueleto(e, *FEITIO[nome]) if FEITIO[nome] else {}) | proprios).items():
        o = dados.edit_bones.new(n)
        o.head, o.tail = a, c
        o.parent = dados.edit_bones[pai] if pai else None
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


# ---- Do desenho ao corpo leve ----

def malha_de(o):
    m = o.data
    p = np.empty(len(m.vertices) * 3)
    m.vertices.foreach_get("co", p)
    return p.reshape(-1, 3)


def pesos(p, rochas, macio):
    """Cada pedaço é duro; só a cola entre dois ossos estica."""
    nomes = list(dict.fromkeys(rochas.ossos))
    d = rochas.longe(p)
    por_osso = np.stack([d[:, [i for i, o in enumerate(rochas.ossos) if o == n]].min(1) for n in nomes], 1)
    w = np.exp(-np.clip((por_osso - por_osso.min(1)[:, None]) / macio, 0, 30))
    w[w < .06] = 0
    # A Godot aceita quatro ossos por ponto.
    corta = np.sort(w, 1)[:, -min(4, len(nomes))][:, None]
    w[w < corta] = 0
    return nomes, w / w.sum(1)[:, None]


def grupos(o, lista):
    for nome, indices, quanto in lista:
        g = o.vertex_groups.get(nome) or o.vertex_groups.new(name=nome)
        for i, w in zip(indices, quanto):
            g.add([int(i)], float(w), "REPLACE")


def soltar(o):
    for x in bpy.context.selected_objects:
        x.select_set(False)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


def leve(tipo, madeira, arm, imagem):
    """Esculpe, faz o corpo leve ao lado e leva cor, sombra, relevo e brilho para uma imagem só."""
    k.MADEIRA, k.LEVE = madeira, False
    familia = "madeira" if madeira else "pedra"
    alta = b.nova_colecao("alta-" + familia)
    casca = k.FEITOS[tipo]()

    baixa = b.nova_colecao("baixa-" + familia)
    # O corpo e o que ele carrega: cada um com a sua casca e os seus cogumelos.
    partes = []
    for c in [casca, *casca.get("soltas", [])]:
        corpo_alto = c["obj"]
        o = bpy.data.objects.new("Corpo", corpo_alto.data.copy())
        baixa.objects.link(o)
        soltar(o)
        for camada in list(o.data.color_attributes):
            o.data.color_attributes.remove(camada)
        reduz = o.modifiers.new("r", "DECIMATE")
        reduz.ratio = (FACES_DO_CORPO[tipo] if c is casca else FACES_DA_SOLTA) / sum(len(f.vertices) - 2 for f in o.data.polygons)
        bpy.ops.object.modifier_apply(modifier="r")
        nomes, w = pesos(malha_de(o), c["rochas"], .009 * TAMANHO[tipo])
        grupos(o, [(n, np.flatnonzero(w[:, i]), w[w[:, i] > 0, i]) for i, n in enumerate(nomes)])
        partes.append((o, corpo_alto))
        if "moitas" in c:
            fungo_alto = c["fungo"][0]
            k.LEVE = True
            k.brotar(c, *c["moitas"])
            k.LEVE = False
            fungo, ossos = c["fungo"]
            ossos = np.array(ossos)
            grupos(fungo, [(n, np.flatnonzero(ossos == n), np.ones((ossos == n).sum())) for n in dict.fromkeys(ossos)])
            fungo.data.color_attributes.remove(fungo.data.color_attributes["cor"])
            partes.append((fungo, fungo_alto))
        if c["olhos"]:
            olhos = bpy.data.objects.new("OlhosLeves", c["olhos"].data.copy())
            baixa.objects.link(olhos)
            olhos.data.color_attributes.remove(olhos.data.color_attributes["cor"])
            soltar(olhos)
            menos = olhos.modifiers.new("r", "DECIMATE")
            menos.ratio = min(1, (160 if c is casca else 80) / sum(len(f.vertices) - 2 for f in olhos.data.polygons))
            bpy.ops.object.modifier_apply(modifier="r")
            grupos(olhos, [("cabeca" if c is casca else c["rochas"].ossos[0], range(len(olhos.data.vertices)), [1] * len(olhos.data.vertices))])
            partes.append((olhos, c["olhos"]))
    corpo = partes[0][0]
    print("PARTES", *(sum(len(f.vertices) - 2 for f in o.data.polygons) for o, _ in partes))

    # Longe um do outro na hora de assar, para o cogumelo não sair pintado na pedra.
    partes = [(o, alto, 9 * i) for i, (o, alto) in enumerate(partes)]
    faixas, n0 = [], 0
    for o, alto, x in partes:
        for v in o.data.vertices:
            v.co.x += x
        alto.location.x += x
        faixas.append((n0, n0 + len(o.data.vertices), x))
        n0 += len(o.data.vertices)
    soltar(corpo)
    for o, *_ in partes:
        o.select_set(True)
    bpy.ops.object.join()
    corpo.name = corpo.data.name = f"{tipo}_{familia}"
    malha = corpo.data
    malha.shade_smooth()
    bm = bmesh.new()
    bm.from_mesh(malha)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(malha)
    bm.free()
    malha.materials.clear()
    mat = bpy.data.materials.new(corpo.name)
    mat.use_nodes = True
    malha.materials.append(mat)
    for f in malha.polygons:
        f.material_index = 0
    malha.uv_layers.new(name="UV") if not malha.uv_layers else None
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.003)
    bpy.ops.object.mode_set(mode="OBJECT")
    assar(corpo, [p[1] for p in partes], mat, imagem, .034 if tipo in ("colosso", "matriz") else .022)
    for a, c, x in faixas:
        for v in malha.vertices[a:c]:
            v.co.x -= x
    malha.transform(Matrix.Scale(k.ESCALA, 4))
    malha.update()
    print(f"LEVE {corpo.name}: {len(malha.polygons)} triângulos")
    for o in list(alta.objects):
        bpy.data.objects.remove(o)
    corpo.parent = arm
    corpo.modifiers.new("Esqueleto", "ARMATURE").object = arm


def assar(o, altos, mat, tamanho, folga):
    cena = bpy.context.scene
    cena.render.engine, cena.cycles.device = "CYCLES", "CPU"
    cena.world.light_settings.distance = .12
    nos, liga = mat.node_tree.nodes, mat.node_tree.links.new
    base = next(n for n in nos if n.type == "BSDF_PRINCIPLED")
    alvo = nos.new("ShaderNodeTexImage")
    nos.active = alvo
    for x in altos:
        x.select_set(True)
    imagens = {}
    for nome, tipo, amostras in (("cor", "DIFFUSE", 4), ("sombra", "AO", 24), ("relevo", "NORMAL", 4), ("brilho", "EMIT", 4)):
        img = imagens[nome] = alvo.image = bpy.data.images.new(f"{o.name}-{nome}", tamanho, tamanho)
        if nome in ("sombra", "relevo"):
            img.colorspace_settings.name = "Non-Color"
        cena.cycles.samples = amostras
        bpy.ops.object.bake(type=tipo, pass_filter={"COLOR"} if tipo == "DIFFUSE" else set(), use_selected_to_active=True, cage_extrusion=folga, max_ray_distance=folga * 3.2, margin=6)
    nos.remove(alvo)
    cor, sombra = (np.array(imagens[n].pixels[:], dtype=np.float32).reshape(-1, 4) for n in ("cor", "sombra"))
    cor[:, :3] *= np.clip(.45 + .62 * sombra[:, :1], 0, 1)
    imagens["cor"].pixels.foreach_set(cor.ravel())
    bpy.data.images.remove(imagens.pop("sombra"))
    for img in imagens.values():
        img.pack()
    base.inputs["Roughness"].default_value = .86
    fotos = {}
    for nome, img in imagens.items():
        fotos[nome] = nos.new("ShaderNodeTexImage")
        fotos[nome].image = img
    normal = nos.new("ShaderNodeNormalMap")
    liga(fotos["cor"].outputs["Color"], base.inputs["Base Color"])
    liga(fotos["relevo"].outputs["Color"], normal.inputs["Color"])
    liga(normal.outputs["Normal"], base.inputs["Normal"])
    liga(fotos["brilho"].outputs["Color"], base.inputs["Emission Color"])
    base.inputs["Emission Strength"].default_value = 1
    for x in altos:
        x.select_set(False)


# ---- Poses ----

def suave(t):
    t = min(1, max(0, t))
    return t * t * (3 - 2 * t)


def trilho(t, *pontos):
    """Valor no instante t, com saída e chegada macias entre os pontos (instante, valor)."""
    if t <= pontos[0][0]:
        return pontos[0][1]
    for (a, x), (c, y) in zip(pontos, pontos[1:]):
        if t <= c:
            f = suave((t - a) / (c - a))
            return x.lerp(y, f) if isinstance(x, V) else x + (y - x) * f
    return pontos[-1][1]


def roda(x=0, y=0, z=0):
    """Graus: x inclina para a frente (negativo) ou para trás, y tomba para o lado, z vira."""
    return (Matrix.Rotation(math.radians(z), 4, "Z") @ Matrix.Rotation(math.radians(y), 4, "Y") @ Matrix.Rotation(math.radians(x), 4, "X"))


class Pose:
    """Cada osso guarda quanto o pedaço dele andou desde o repouso. Os membros vão por alvo: o punho e o pé dizem onde ficam."""
    def __init__(self, arm):
        self.arm, self.e = arm, arm["e"]
        self.x = {}
        self.faltou = 0
        # Só no Fundeiro: o braço que atira e o tamanho da pedra na mão (0 depois que ela parte).
        self.funda, self.pedra = None, 1
        self.no_chao = (.95, .72, .2), (-96, 0, -20)

    def cabeca_de(self, nome):
        return self.arm.data.bones[nome].head_local.copy()

    def girar(self, nome, giro=None, anda=(0, 0, 0)):
        o = self.arm.data.bones[nome]
        h = o.head_local
        pai = self.x[o.parent.name] if o.parent else Matrix.Identity(4)
        self.x[nome] = pai @ Matrix.Translation(h + V(anda) * self.e) @ (giro or Matrix.Identity(4)) @ Matrix.Translation(-h)

    def membro(self, de_cima, de_baixo, ponta, alvo, joelho, giro=None):
        """Leva a ponta (punho ou pé) ao alvo, dobrando para o lado de `joelho`."""
        ossos = self.arm.data.bones
        h1, h2, h3 = (ossos[n].head_local for n in (de_cima, de_baixo, ponta))
        a = self.x[ossos[de_cima].parent.name] @ h1
        l1, l2 = (h2 - h1).length, (h3 - h2).length
        vai = V(alvo) - a
        d = vai.length
        cabe = min(max(d, abs(l1 - l2) + .01), (l1 + l2) * .998)
        self.faltou = max(self.faltou, d - cabe)
        rumo = vai.normalized()
        fim = a + rumo * cabe
        x = (l1 * l1 - l2 * l2 + cabe * cabe) / (2 * cabe)
        lado = V(joelho) - rumo * V(joelho).dot(rumo)
        meio = a + rumo * x + lado.normalized() * math.sqrt(max(0, l1 * l1 - x * x))

        def base(p, q, dobra):
            y = (q - p).normalized()
            z = (dobra - y * dobra.dot(y)).normalized()
            return Matrix((y.cross(z), y, z)).transposed()
        dobra0 = h2 - (h1 + h3) / 2
        dobra1 = meio - (a + fim) / 2
        for nome, p0, q0, p1, q1 in ((de_cima, h1, h2, a, meio), (de_baixo, h2, h3, meio, fim)):
            m = base(p1, q1, dobra1) @ base(p0, q0, dobra0).transposed()
            self.x[nome] = Matrix.Translation(p1) @ m.to_4x4() @ Matrix.Translation(-p0)
        self.x[ponta] = Matrix.Translation(fim) @ (giro or Matrix.Identity(4)) @ Matrix.Translation(-h3)

    def braco(self, s, anda=(0, 0, 0), giro=None, abre=.5, cotovelo=.1):
        """anda: do repouso, em medidas do desenho; o cotovelo aponta para fora e para trás."""
        if self.funda and s == "_d":
            return self.erguido(*self.funda)
        l = 1 if s == "_d" else -1
        self.membro("braco" + s, "antebraco" + s, "punho" + s, self.cabeca_de("punho" + s) + V(anda) * self.e, (l * abre, -.75, cotovelo), giro)

    def erguido(self, onde, graus, solto=0):
        """onde: do ombro ao pulso, nas medidas do desenho, acompanhando o peito. solto: quanto o braço já é do chão, e não do corpo."""
        peito = self.x["peito"]
        alvo = peito @ (self.cabeca_de("braco_d") + V(onde) * k.ESCALA)
        giro = peito.to_quaternion() @ roda(*graus).to_quaternion()
        if solto:
            alvo = alvo.lerp(V(self.no_chao[0]) * k.ESCALA, solto)
            giro = giro.slerp(roda(*self.no_chao[1]).to_quaternion(), solto)
        self.membro("braco_d", "antebraco_d", "punho_d", alvo, peito.to_3x3() @ V((1, -1, -.6)), giro.to_matrix().to_4x4())

    def perna(self, s, anda=(0, 0, 0), giro=None):
        l = 1 if s == "_d" else -1
        self.membro("coxa" + s, "canela" + s, "pe" + s, self.cabeca_de("pe" + s) + V(anda) * self.e, (l * .4, 1, .1), giro)

    def pata(self, ossos, s, anda=(0, 0, 0), giro=None, joelho=(1, -.4, .5)):
        """Das patas da Matriz, nas medidas do desenho; o joelho abre para fora."""
        l = 1 if s == "_d" else -1
        ossos = [o + s for o in ossos]
        self.membro(*ossos, self.cabeca_de(ossos[2]) + V((l * anda[0], anda[1], anda[2])) * k.ESCALA, (l * joelho[0], joelho[1], joelho[2]), giro)

    def gravar(self, quadro):
        for o in self.arm.data.bones:
            x = self.x.get(o.name)
            pai = self.x[o.parent.name] if o.parent else Matrix.Identity(4)
            if x is None:
                x = self.x[o.name] = pai
            r = o.matrix_local
            pb = self.arm.pose.bones[o.name]
            pb.rotation_mode = "QUATERNION"
            lugar, giro, _ = (r.inverted() @ pai.inverted() @ x @ r).decompose()
            if quadro is not None and pb.rotation_quaternion.dot(giro) < 0:
                giro.negate()
            pb.location, pb.rotation_quaternion = lugar, giro
            if o.name == "pedra":
                pb.scale = [max(self.pedra, .001)] * 3
                if quadro is not None:
                    pb.keyframe_insert("scale", frame=quadro, group=o.name)
            if quadro is not None:
                pb.keyframe_insert("location", frame=quadro, group=o.name)
                pb.keyframe_insert("rotation_quaternion", frame=quadro, group=o.name)


def onda(t, fase=0.0, voltas=1):
    return math.sin(math.tau * (t * voltas + fase))


def tronco(p, sobe=0, frente=0, lado=0, quadril=(0, 0, 0), barriga=(0, 0, 0), peito=(0, 0, 0), pescoco=(0, 0, 0), cabeca=(0, 0, 0), boca=0, ombros=(0, 0)):
    p.girar("raiz")
    p.girar("quadril", roda(*quadril), (lado, frente, sobe))
    p.girar("barriga", roda(*barriga))
    p.girar("peito", roda(*peito))
    p.girar("pescoco", roda(*pescoco))
    p.girar("cabeca", roda(*cabeca))
    p.girar("queixo", roda(-boca))
    p.girar("ombro_d", roda(0, -ombros[0], 0))
    p.girar("ombro_e", roda(0, ombros[1], 0))


# ---- Animações: cada uma recebe t de 0 a 1 ----

def parado(p, t):
    """Respira pesado, muda o peso de lado e fareja em volta."""
    ar = onda(t, voltas=2)
    olha = trilho(t, (0, 0), (.12, 0), (.24, 24), (.42, 20), (.56, -18), (.74, -22), (.9, 0), (1, 0))
    peso = onda(t, .05)
    tronco(p, sobe=.008 * ar - .01, lado=.022 * peso, quadril=(0, 1.5 * peso, 0), barriga=(1.5 * ar, 0, 0), peito=(2.2 * ar, -1.5 * peso, olha * .12),
           pescoco=(0, 0, olha * .35), cabeca=(-2 * ar + 3, 0, olha * .55), boca=5 + 5 * max(0, -ar), ombros=(2 * ar, 2 * ar))
    for s in ("_d", "_e"):
        p.braco(s), p.perna(s)


# Blocos por segundo, duração do ciclo no Vulto e fração com o membro no chão.
# O corpo menor dá passos mais curtos e mais rápidos, na mesma velocidade.
ANDAR = (2.0, .8, .56)


def apoio(t, metade, alto, chao=ANDAR[2]):
    """Um membro no passo: no chão recua junto com ele; no ar volta por cima. Devolve avanço, altura e quanto está no ar."""
    t %= 1
    if t < chao:
        return metade * (1 - 2 * t / chao), 0, 0
    q = (t - chao) / (1 - chao)
    # Sai e chega na velocidade do chão, para não escorregar.
    v = -2 * metade / chao * (1 - chao)
    h = (2 * q ** 3 - 3 * q ** 2 + 1) * -metade + (q ** 3 - 2 * q ** 2 + q) * v + (-2 * q ** 3 + 3 * q ** 2) * metade + (q ** 3 - q ** 2) * v
    return h, alto * math.sin(math.pi * q) ** .8, math.sin(math.pi * q)


def andar(p, t):
    """Nos nós dos dedos: punho de um lado quase junto com o pé do outro, e os ombros rolando por cima."""
    metade = ANDAR[0] * ANDAR[1] * ANDAR[2] / 2 / TAMANHO["vulto"]
    passos = {"punho_d": 0, "punho_e": .5, "pe_e": .07, "pe_d": .57}
    rola = math.cos(math.tau * (t - .28))
    baque = math.cos(math.tau * 2 * (t - .1))
    tronco(p, sobe=-.035 - .022 * baque, frente=.012 * onda(t, .1, 2), lado=.03 * rola, quadril=(-2 + 2 * baque, 3 * rola, 6 * onda(t, .07)), barriga=(0, -2 * rola, -5 * onda(t)),
           peito=(-2 - 2.5 * baque, 5 * rola, -7 * onda(t, .22)), pescoco=(2 * baque, -3 * rola, 4 * onda(t, .22)), cabeca=(4 + 2 * baque, -4 * rola, 5 * onda(t, .22)), boca=6 + 4 * baque,
           ombros=(7 * onda(t, .5), -7 * onda(t, .5)))
    for s in ("_d", "_e"):
        y, z, ar = apoio(t - passos["punho" + s], metade, .16)
        l = 1 if s == "_d" else -1
        p.braco(s, (l * .04 * ar, y - .17, z), roda(-38 * ar + 10 * y / metade, 0, 0))
        y, z, ar = apoio(t - passos["pe" + s], metade, .11)
        p.perna(s, (0, y + .07, z), roda(26 * ar - 12 * ar * (y > 0), 0, 0))


# Fração do ciclo em que o punho chega no alvo.
ACERTA = .56


def bater(p, t):
    """Ergue o corpo num braço só, leva o outro punho ao alto e desaba com o peso todo."""
    ergue = trilho(t, (0, 0), (.36, 1), (.45, 1.06), (ACERTA, -.32), (.64, -.26), (1, 0))
    vira = trilho(t, (0, 0), (.38, 1), (.45, 1.05), (ACERTA, -.7), (.66, -.6), (1, 0))
    treme = math.exp(-((t - ACERTA) / .05)) * onda(t, 0, 14) if t > ACERTA else 0
    tronco(p, sobe=.05 * ergue + .008 * treme, frente=-.07 * ergue, lado=-.05 * vira, quadril=(13 * ergue, 0, -6 * vira), barriga=(13 * ergue, 0, -8 * vira), peito=(15 * ergue, 7 * vira, -13 * vira),
           pescoco=(-14 * ergue, 0, 10 * vira), cabeca=(-16 * ergue + 3 * treme, 0, 12 * vira), boca=trilho(t, (0, 4), (.36, 14), (.5, 32), (.62, 24), (1, 4)), ombros=(16 * max(0, ergue), 0))
    vai = trilho(t, (0, V((0, 0, 0))), (.2, V((.12, -.14, .55))), (.37, V((.1, -.22, 1.32))), (.45, V((.06, -.28, 1.36))), (.51, V((-.12, .38, 1.0))), (ACERTA, V((-.3, .5, .12))),
                 (.64, V((-.3, .49, .13))), (.82, V((-.1, .25, .16))), (1, V((0, 0, 0))))
    p.braco("_d", vai, roda(trilho(t, (0, 0), (.37, 105), (.45, 112), (ACERTA, -8), (.66, -6), (.82, -20), (1, 0)), 0, 0), abre=.9)
    # O outro braço sai do chão junto com o corpo e volta a apoiar no golpe.
    p.braco("_e", V((-.05, -.1, .42)) * max(0, ergue), roda(-30 * max(0, ergue), 0, 0))
    p.perna("_d"), p.perna("_e", (0, 0, 0))


def levar(p, t):
    """Leva o golpe: o tronco recua num tranco e volta."""
    tranco = trilho(t, (0, 0), (.16, 1), (.34, .75), (1, 0))
    tronco(p, sobe=-.03 * tranco, frente=-.09 * tranco, lado=-.02 * tranco, quadril=(5 * tranco, 0, 4 * tranco), barriga=(7 * tranco, 0, 5 * tranco), peito=(9 * tranco, -5 * tranco, 9 * tranco),
           pescoco=(8 * tranco, 0, 8 * tranco), cabeca=(12 * tranco, 8 * tranco, 14 * tranco), boca=4 + 22 * tranco, ombros=(8 * tranco, 5 * tranco))
    alto = math.sin(math.pi * min(1, t / .6)) if t < .6 else 0
    p.braco("_d", (.05 * tranco, -.12 * tranco, .13 * alto), roda(-24 * alto, 0, 0))
    p.braco("_e", (0, -.13 * tranco, 0), roda(14 * tranco, 0, 0)), p.perna("_d"), p.perna("_e")


def cair(p, t):
    """Cambaleia, os braços cedem e ele desaba de peito no chão. Termina deitado."""
    tonto = trilho(t, (0, 0), (.14, 1), (.3, -.6), (.42, 0))
    cai = trilho(t, (0, 0), (.3, .12), (.42, .22), (.62, 1.05), (.7, .97), (.78, 1), (1, 1))
    abre = trilho(t, (.34, 0), (.62, 1), (1, 1))
    tronco(p, sobe=-.43 * cai, frente=.02 * tonto - .05 * cai, lado=.05 * tonto, quadril=(-20 * cai, 6 * tonto, 5 * tonto), barriga=(-12 * cai + 5 * tonto, 5 * tonto, 0),
           peito=(-5 * cai + 6 * tonto, 7 * tonto, 0), pescoco=(14 * cai + 8 * tonto, 0, 8 * tonto), cabeca=(16 * cai + 10 * tonto, 12 * abre, 16 * abre), boca=trilho(t, (0, 4), (.14, 26), (.45, 12), (.62, 30), (1, 18)),
           ombros=(10 * abre, 10 * abre))
    for s, l in (("_d", 1), ("_e", -1)):
        p.braco(s, (l * .3 * abre, .2 * abre, -.02 * abre), roda(20 * abre, 0, -l * 25 * abre), abre=.5 + 1.6 * abre, cotovelo=.1 - .5 * abre)
        p.perna(s, (l * .1 * abre, -.16 * abre, 0), roda(-10 * abre, 0, -l * 25 * abre))


# Fração em que o aríete pega o Gelmo por baixo.
ARREMESSA = .5


def arremessar(p, t):
    """Torce o corpo para trás com o aríete rente ao chão e o traz de baixo para cima, erguendo o Gelmo no ar."""
    ergue = trilho(t, (0, 0), (.2, -.35), (.4, -.45), (ARREMESSA, .1), (.62, 1.05), (.72, .95), (1, 0))
    vira = trilho(t, (0, 0), (.22, .9), (.4, 1.15), (ARREMESSA, .1), (.62, -1), (.72, -.95), (1, 0))
    alto = max(0, ergue)
    tronco(p, sobe=.05 * ergue, frente=-.05 * ergue, lado=-.04 * vira, quadril=(10 * ergue, 0, -8 * vira), barriga=(12 * ergue, 0, -10 * vira), peito=(14 * ergue, 6 * vira, -14 * vira),
           pescoco=(-8 * ergue, 0, 11 * vira), cabeca=(-9 * ergue, 0, 13 * vira), boca=trilho(t, (0, 4), (.38, 10), (.52, 34), (.7, 26), (1, 4)), ombros=(14 * alto, 0))
    vai = trilho(t, (0, V((0, 0, 0))), (.12, V((.1, -.12, .16))), (.27, V((.2, -.5, .2))), (.4, V((.18, -.62, .22))), (ARREMESSA, V((-.12, .34, .12))),
                 (.56, V((-.2, .62, .62))), (.62, V((-.2, .42, 1.22))), (.72, V((-.16, .34, 1.2))), (.88, V((.02, .16, .4))), (1, V((0, 0, 0))))
    p.braco("_d", vai, roda(trilho(t, (0, 0), (.27, -28), (.4, -32), (ARREMESSA, 15), (.62, 110), (.72, 105), (.88, 20), (1, 0)), 0, 0), abre=.9)
    p.braco("_e", V((-.05, -.1, .4)) * alto, roda(-28 * alto, 0, 0))
    p.perna("_d"), p.perna("_e")


# ---- Fundeiro: um braço no chão, o outro com a pedra ----

# Do ombro ao pulso, com a pedra acima da cabeça. Fração de "atirar" em que ela sai da mão.
CARREGA = V((.3, -.08, .56))
SOLTA = .46


def com_pedra(conta):
    """A mesma animação dos outros, com a pedra erguida, balançando um pouco atrás do corpo."""
    def nova(p, t):
        p.funda = (CARREGA + V((0, .02, .025)) * onda(t, .3, 2), (3 * onda(t, .4, 2), 0, 0))
        conta(p, t)
    return nova


def atirar(p, t):
    """Recua o corpo com a pedra atrás, atira por cima da cabeça e busca outra nas costas."""
    recua = trilho(t, (0, 0), (.3, 1), (.37, 1.08), (SOLTA, -.7), (.55, -1), (.7, .1), (.8, .25), (1, 0))
    vira = trilho(t, (0, 0), (.3, -1), (.37, -1.1), (SOLTA, .6), (.55, 1), (.72, -.2), (1, 0))
    p.funda = (trilho(t, (0, CARREGA), (.28, V((.3, -.5, .42))), (.37, V((.28, -.56, .34))), (.42, V((.22, -.02, .74))), (SOLTA, V((.14, .4, .62))), (.55, V((-.08, .68, -.08))),
                      (.66, V((.2, .1, .72))), (.74, V((-.24, -.48, .46))), (.8, V((-.24, -.48, .44))), (.9, V((.16, -.3, .68))), (1, CARREGA)),
               (trilho(t, (0, 0), (.3, 48), (.37, 58), (SOLTA, -30), (.55, -105), (.66, 0), (.74, 150), (.8, 150), (1, 0)), 0, trilho(t, (.66, 0), (.74, -42), (.8, -42), (1, 0))))
    p.pedra = 1 if t < SOLTA else trilho(t, (.73, 0), (.79, 1))
    tronco(p, sobe=.03 * recua, frente=-.05 * recua, quadril=(7 * recua, 0, 5 * vira), barriga=(9 * recua, 0, 7 * vira), peito=(11 * recua, 0, 13 * vira),
           pescoco=(-10 * recua, 0, -10 * vira), cabeca=(-12 * recua, 0, -11 * vira), boca=trilho(t, (0, 4), (.37, 12), (.48, 32), (.66, 10), (1, 4)))
    p.braco("_d"), p.braco("_e"), p.perna("_d"), p.perna("_e")


def martelar(p, t):
    """De perto não atira: desce a pedra em cima de quem encostou."""
    ergue = trilho(t, (0, 0), (.36, .8), (.45, .9), (ACERTA, -.9), (.66, -.8), (1, 0))
    p.funda = (trilho(t, (0, CARREGA), (.36, V((.26, -.3, .66))), (.45, V((.24, -.34, .64))), (.51, V((.1, .42, .5))), (ACERTA, V((-.12, .7, -.16))), (.66, V((-.12, .68, -.14))), (.84, V((.2, .3, .55))), (1, CARREGA)),
               (trilho(t, (0, 0), (.36, 28), (.45, 32), (ACERTA, -98), (.66, -92), (1, 0)), 0, 0))
    tronco(p, sobe=.03 * ergue, frente=-.05 * ergue, quadril=(8 * ergue, 0, -3 * ergue), barriga=(11 * ergue, 0, -5 * ergue), peito=(14 * ergue, 0, -9 * ergue),
           pescoco=(-12 * ergue, 0, 6 * ergue), cabeca=(-14 * ergue, 0, 8 * ergue), boca=trilho(t, (0, 4), (.36, 14), (.5, 32), (.62, 24), (1, 4)))
    p.braco("_d"), p.braco("_e"), p.perna("_d"), p.perna("_e")


def cair_com_pedra(p, t):
    solto = trilho(t, (.34, 0), (.66, 1), (1, 1))
    p.funda = (CARREGA + V((0, .12, 0)) * onda(min(t, .34) / .34, 0, 1), (0, 0, 0), solto)
    cair(p, t)


# ---- Matriz: quatro patas no chão e um braço nas costas ----

FRENTE, TRAS = ("frente", "munheca", "pata"), ("coxa", "canela", "pe")
DO_NINHO = V((.41, .03, .62))
CHAO_DA_MATRIZ, CICLO_DA_MATRIZ = .62, .5


def corpao(p, sobe=0, frente=0, lado=0, quadril=(0, 0, 0), peito=(0, 0, 0), pescoco=(0, 0, 0), cabeca=(0, 0, 0), boca=0, ombro=(0, 0, 0)):
    p.girar("raiz")
    p.girar("quadril", roda(*quadril), V((lado, frente, sobe)) * k.ESCALA / p.e)
    for nome, graus in (("peito", peito), ("pescoco", pescoco), ("cabeca", cabeca), ("queixo", (-boca, 0, 0)), ("ombro_d", ombro)):
        p.girar(nome, roda(*graus))


def patas(p):
    for s in ("_d", "_e"):
        p.pata(FRENTE, s), p.pata(TRAS, s, joelho=(1, .3, 0))


def matriz_parada(p, t):
    """O corpo todo enche e esvazia, como um pulmão; a cabeça fareja."""
    ar = onda(t, voltas=2)
    olha = trilho(t, (0, 0), (.15, 0), (.3, 16), (.45, 13), (.6, -14), (.78, -16), (.92, 0), (1, 0))
    corpao(p, sobe=-.03 + .018 * ar, lado=.015 * onda(t), quadril=(1.2 * ar, 1.2 * onda(t), 0), peito=(-1.5 * ar, -1.5 * onda(t), olha * .15), pescoco=(0, 0, olha * .4), cabeca=(2 * ar, 0, olha * .5), boca=6 + 6 * max(0, ar))
    p.funda = (DO_NINHO + V((.02 * onda(t, .2), .02 * onda(t, .1, 2), .02 * ar)), (4 * onda(t, .3, 2), 0, 0))
    p.braco("_d"), patas(p)


def matriz_andar(p, t):
    """Passo pesado: pata da frente quase junto com a de trás do outro lado, e o corpo balança de um lado para o outro."""
    metade = ANDAR[0] * CICLO_DA_MATRIZ * p.e / TAMANHO["vulto"] * CHAO_DA_MATRIZ / 2 / k.ESCALA
    rola, baque = math.cos(math.tau * (t - .3)), math.cos(math.tau * 2 * (t - .1))
    corpao(p, sobe=-.1 - .015 * baque, lado=.035 * rola, quadril=(baque, 3 * rola, 4 * onda(t, .1)), peito=(-1.5 * baque, 1.5 * rola, -7 * onda(t, .15)), pescoco=(1.5 * baque, -2 * rola, 2 * onda(t, .2)),
           cabeca=(3 + 2 * baque, -2 * rola, 3 * onda(t, .2)), boca=6 + 4 * baque)
    p.funda = (DO_NINHO + V((-.03 * rola, .03 * onda(t, .3, 2), .02 * baque)), (5 * onda(t, .4, 2), 4 * rola, 0))
    p.braco("_d")
    for ossos, fases, centro, joelho in ((FRENTE, (0, .5), -.18, (1, -.4, .5)), (TRAS, (.58, .08), 0, (1, .3, 0))):
        for s, fase in zip(("_d", "_e"), fases):
            y, z, ar = apoio(t - fase, metade, .15, CHAO_DA_MATRIZ)
            p.pata(ossos, s, (-.04, y + centro, z), roda(-22 * ar if ossos is FRENTE else 14 * ar, 0, 0), joelho)


def matriz_bater(p, t):
    """Levanta a frente do corpo e cai com as duas patas."""
    ergue = trilho(t, (0, 0), (.34, 1), (.45, 1.08), (ACERTA, -.28), (.66, -.22), (1, 0))
    treme = math.exp(-((t - ACERTA) / .05)) * onda(t, 0, 14) if t > ACERTA else 0
    corpao(p, sobe=-.03 - .03 * ergue + .01 * treme, frente=-.06 * ergue, quadril=(15 * ergue, 0, 0), peito=(8 * ergue, 0, 0), pescoco=(-5 * ergue, 0, 0), cabeca=(-7 * ergue + 3 * treme, 0, 0),
           boca=trilho(t, (0, 5), (.36, 14), (.5, 34), (.64, 24), (1, 5)))
    p.funda = (DO_NINHO + V((0, -.12, -.02)) * ergue, (14 * ergue, 0, 0))
    p.braco("_d")
    for s, atraso in (("_d", 0), ("_e", .02)):
        vai = trilho(t - atraso, (0, V((0, 0, 0))), (.34, V((-.04, .12, .5))), (.45, V((-.04, .16, .54))), (ACERTA - atraso, V((-.02, .12, 0))), (.7, V((-.02, .12, 0))), (.84, V((0, .05, .08))), (.98, V((0, 0, 0))))
        p.pata(FRENTE, s, vai, roda(trilho(t, (0, 0), (.36, 28), (.45, 30), (ACERTA, 0), (1, 0)), 0, 0)), p.pata(TRAS, s, joelho=(1, .3, 0))


def matriz_atirar(p, t):
    """Atira a Lasca enrolada e arranca outra de um ninho das costas."""
    recua = trilho(t, (0, 0), (.3, 1), (.37, 1.08), (SOLTA, -.7), (.55, -1), (.7, 0), (.8, .3), (1, 0))
    vira = trilho(t, (0, 0), (.3, -1), (.37, -1.1), (SOLTA, .6), (.55, 1), (.72, 0), (1, 0))
    p.funda = (trilho(t, (0, DO_NINHO), (.28, V((.42, -.45, .45))), (.37, V((.4, -.52, .36))), (.42, V((.32, 0, .76))), (SOLTA, V((.24, .4, .66))), (.55, V((.1, .72, .1))),
                      (.66, V((.2, .1, .78))), (.74, V((-.42, -.35, .5))), (.81, V((-.42, -.35, .44))), (.9, V((.1, -.2, .76))), (1, DO_NINHO)),
               (trilho(t, (0, 0), (.3, 48), (.37, 58), (SOLTA, -30), (.55, -105), (.66, 0), (.74, 130), (.81, 130), (1, 0)), 0, trilho(t, (.66, 0), (.74, -50), (.81, -50), (1, 0))))
    p.pedra = 1 if t < SOLTA else trilho(t, (.75, 0), (.83, 1))
    puxa = math.exp(-((t - .82) / .04) ** 2)
    corpao(p, sobe=-.05 - .02 * puxa, frente=-.05 * recua, quadril=(3 * recua, 0, 2 * vira), peito=(4 * recua + 2 * puxa, 0, 5 * vira), pescoco=(-3 * recua, 0, -3 * vira), cabeca=(-4 * recua, 0, -4 * vira),
           boca=trilho(t, (0, 5), (.37, 12), (.48, 34), (.66, 10), (.82, 20), (1, 5)))
    p.braco("_d"), patas(p)


def matriz_levar(p, t):
    tranco = trilho(t, (0, 0), (.16, 1), (.34, .75), (1, 0))
    corpao(p, sobe=-.04 * tranco, frente=-.07 * tranco, quadril=(3 * tranco, -2 * tranco, 2 * tranco), peito=(4 * tranco, -2 * tranco, 5 * tranco), pescoco=(5 * tranco, 0, 5 * tranco), cabeca=(9 * tranco, 5 * tranco, 8 * tranco), boca=5 + 22 * tranco)
    p.funda = (DO_NINHO + V((.02, -.16, -.06)) * tranco, (18 * tranco, 0, 0))
    p.braco("_d"), patas(p)


def matriz_cair(p, t):
    """As patas abrem e a barriga bate no chão; o braço tomba para o lado."""
    tonto = trilho(t, (0, 0), (.14, 1), (.3, -.7), (.42, 0))
    cai = trilho(t, (0, 0), (.3, .1), (.42, .2), (.62, 1.03), (.7, .96), (.78, 1), (1, 1))
    abre = trilho(t, (.32, 0), (.62, 1), (1, 1))
    corpao(p, sobe=-.53 * cai, lado=.05 * tonto, quadril=(3 * tonto, 5 * tonto - 3 * abre, 3 * tonto), peito=(-3 * cai, 0, 4 * tonto), pescoco=(3 * cai, 0, 5 * tonto), cabeca=(4 * cai + 6 * tonto, 9 * abre, 10 * abre),
           boca=trilho(t, (0, 5), (.14, 26), (.45, 12), (.62, 30), (1, 16)))
    p.no_chao = (1.42, .15, .5), (0, 130, 0)
    p.funda = (DO_NINHO + V((.05, .1, 0)) * tonto, (10 * tonto, 0, 0), trilho(t, (.4, 0), (.7, 1), (1, 1)))
    p.braco("_d")
    for s in ("_d", "_e"):
        p.pata(FRENTE, s, (.24 * abre, .16 * abre, -.04 * abre), roda(-12 * abre, 0, 0), (1, -.4, .5 + .8 * abre))
        p.pata(TRAS, s, (.24 * abre, -.14 * abre, 0), None, (1, .3, .9 * abre))


ANIMACOES = {"parado": (parado, 4.0), "andar": (andar, ANDAR[1]), "bater": (bater, 1.2), "levar": (levar, .5), "cair": (cair, 1.9)}
# O que cada tipo tem de próprio, inclusive o tempo: o Colosso é mais pesado.
PROPRIAS = {"colosso": {"parado": (parado, 5.0), "bater": (bater, 1.6), "arremessar": (arremessar, 1.7), "levar": (levar, .6), "cair": (cair, 2.4)},
            "fundeiro": {"parado": (com_pedra(parado), 4.4), "andar": (com_pedra(andar), ANDAR[1]), "bater": (martelar, 1.4), "atirar": (atirar, 2.4),
                         "levar": (com_pedra(levar), .5), "cair": (cair_com_pedra, 2.0)},
            "matriz": {"parado": (matriz_parada, 5.0), "andar": (matriz_andar, CICLO_DA_MATRIZ), "bater": (matriz_bater, 1.6), "atirar": (matriz_atirar, 2.8),
                       "levar": (matriz_levar, .6), "cair": (matriz_cair, 2.4)}}


def animacoes(arm):
    return ANIMACOES | PROPRIAS.get(arm.name, {})


def animar(arm):
    arm.animation_data_clear()
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    arm.animation_data_create()
    feitas = {}
    for nome, (conta, segundos) in animacoes(arm).items():
        if nome == "andar":
            segundos *= arm["e"] / TAMANHO["vulto"]
        acao = arm.animation_data.action = bpy.data.actions.new(nome)
        total, falta = round(segundos * QPS), 0
        for q in range(total + 1):
            p = Pose(arm)
            conta(p, q / total)
            p.gravar(q)
            falta = max(falta, p.faltou)
        print(f"ANIMACAO {nome}: {total} quadros, o membro que mais faltou ficou a {falta:.3f} do alvo")
        feitas[nome] = (acao, arm.animation_data.action_slot, total)
    arm.animation_data.action = None
    return feitas


# ---- Cena das fotos ----

def abrir(arquivo):
    bpy.ops.wm.open_mainfile(filepath=os.path.abspath(arquivo))
    com_calma()
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    return arm, animar(arm)


def luzes(tela, amostras):
    b.PREVIA, b.MAT = False, {}
    cam = b.cenario()
    cena = bpy.context.scene
    com_calma()
    cena.eevee.taa_render_samples = amostras
    cena.render.resolution_x, cena.render.resolution_y = tela
    return cam


def mirar(cam, alvo, graus, longe, alto, lente=60):
    a, alvo = math.radians(graus), V(alvo)
    cam.location = alvo + V((math.sin(a) * longe, math.cos(a) * longe, alto))
    cam.rotation_euler = (alvo - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lente


def dupla(arm, afasta):
    """Pedra e madeira lado a lado, cada uma no seu esqueleto, com a mesma animação."""
    pedra, madeira = (next(o for o in bpy.data.objects if o.type == "MESH" and o.name.endswith(f)) for f in ("_pedra", "_madeira"))
    outro = arm.copy()
    outro.name = "outro"
    bpy.context.scene.collection.objects.link(outro)
    madeira.parent = outro
    madeira.modifiers["Esqueleto"].object = outro
    arm.location, outro.location = afasta, -V(afasta)
    return arm, outro


def tocar(armas, feita):
    for a in armas:
        a.animation_data_create()
        a.animation_data.action, a.animation_data.action_slot = feita[0], feita[1]


def poses(arquivo, pasta, *so):
    arm, feitas = abrir(arquivo)
    cam = luzes((420, 330), 8)
    armas = dupla(arm, (0, 0, 0))
    armas[1].location.x = 50
    os.makedirs(pasta, exist_ok=True)
    cena = bpy.context.scene
    corpo = next(o for o in bpy.data.objects if o.name.endswith("_pedra"))
    for nome, feita in feitas.items():
        if so and nome not in so:
            continue
        tocar(armas, feita)
        fila = []
        for vista in (80, 25):
            mirar(cam, V((0, .12, .65)) * arm["e"], vista, (6.6 if arm.name in PROPRIOS else 5.2) * arm["e"], .73 * arm["e"], 62)
            linha = []
            for i in range(6):
                t = i / 6 if nome in ("parado", "andar") else (i + .6) / 6 if nome != "cair" else (i + 1) / 6
                cena.frame_set(round(t * feita[2]))
                cena.render.filepath = os.path.join(pasta, "quadro.png")
                bpy.ops.render.render(write_still=True)
                img = bpy.data.images.load(cena.render.filepath)
                linha.append(np.array(img.pixels[:], "f").reshape(330, 420, 4))
                bpy.data.images.remove(img)
            fila.insert(0, np.hstack(linha))
        folha = np.vstack(fila)
        img = bpy.data.images.new("folha", folha.shape[1], folha.shape[0])
        img.pixels.foreach_set(folha.ravel())
        img.filepath_raw, img.file_format = os.path.join(pasta, nome + ".png"), "PNG"
        img.save()
        # O ponto mais baixo do corpo em cada quadro diz se ele fura o chão ou flutua.
        baixo = []
        for q in range(0, feita[2] + 1, 2):
            cena.frame_set(q)
            o = corpo.evaluated_get(bpy.context.evaluated_depsgraph_get())
            baixo.append(malha_de(o)[:, 2].min())
        print(f"CHAO {nome}: de {min(baixo):.3f} a {max(baixo):.3f}")
    os.remove(os.path.join(pasta, "quadro.png"))


def foto(arquivo, saida):
    """As duas famílias e o Gelmo do jogo, para comparar o tamanho: de frente, e batendo e andando de lado."""
    arm, feitas = abrir(arquivo)
    cam = luzes((1500, 620), 32)
    cena = bpy.context.scene
    armas = dupla(arm, (0, 0, 0))
    antes = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "godot", "modelos", "gelmo.glb"))
    novos = [o for o in bpy.data.objects if o not in antes]
    for o in novos:
        # Sem a versão de longe nem as ferramentas.
        o.hide_render = o.type == "MESH" and (o.name.endswith("Longe") or o.name.startswith(("GelmoMiudo", "Martelo", "Machado", "Picareta", "Icosphere")))
    raiz = next(o for o in novos if o.parent is None)
    linhas, conta = [], animacoes(arm)
    # O corpo grande pede mais espaço entre um e outro, e a câmera mais longe.
    g = max(1, arm["e"] / TAMANHO["vulto"])
    quadros = [(("parado", 0), ("parado", .3), ((.55, 0), (-.75, 0)), 14), (("andar", .3), ("bater", .4), ((.2, .55), (.1, -.75)), 68)]
    if "arremessar" in conta:
        quadros.append((("arremessar", .38), ("arremessar", .6), ((.2, .55), (.1, -.75)), 68))
    if "atirar" in conta:
        quadros += [(("atirar", .5), ("atirar", .35), 0, 68), (("bater", .57), ("atirar", .76), 0, 68)]
    if g > 1:
        # De braço erguido ele dobra de altura.
        quadros = [(a, c, ((1.0, 0), (-1.15, 0)) if graus < 40 else ((0, .75), (0, -1.3)), graus if graus < 40 else 78) for a, c, _, graus in quadros]
    for (a, i), (c, j), lugares, graus in quadros:
        for o, nome, t, (x, y) in ((armas[0], a, i, lugares[0]), (armas[1], c, j, lugares[1])):
            tocar([o], feitas[nome])
            o.location = (x * g, y * g, 0)
            o.animation_data.action = None
            p = Pose(o)
            conta[nome][0](p, t)
            p.gravar(None)
        raiz.location = (1.95 * g, 0, 0) if graus < 40 else (.2, 1.95 * g, 0)
        if g > 1:
            raiz.location = (2.5 * g, 0, 0) if graus < 40 else (0, 2.3 * g, 0)
            mirar(cam, (.55 * g, 0, .85 * g) if graus < 40 else (0, .5 * g, 1.15 * g), graus, 11.5 * g, 1.6 * g, 58)
            if "atirar" in conta:
                # A pedra erguida passa muito da cabeça, e o braço vai longe para trás e para a frente.
                raiz.location = (2.5 * g, 0, 0) if graus < 40 else (0, 3.1 if g < 1.2 else 4.2, 0)
                armas[1].location.y -= .5 if graus > 40 else 0
                mirar(cam, (.55, 0, 1.4) if graus < 40 else (0, .1 if g < 1.2 else .6, 1.35), graus, 14 if g < 1.2 else 18.5, 1.6 if g < 1.2 else 2.2, 58)
        else:
            mirar(cam, (.62, 0, .8) if graus < 40 else (0, .62, .8), graus, 8.6, 1.6, 58)
        cena.render.filepath = os.path.splitext(os.path.abspath(saida))[0] + "-q.png"
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(cena.render.filepath)
        linhas.insert(0, np.array(img.pixels[:], "f").reshape(620, 1500, 4))
    os.remove(cena.render.filepath)
    img = bpy.data.images.new("folha", 1500, 620 * len(linhas))
    img.pixels.foreach_set(np.vstack(linhas).ravel())
    img.filepath_raw, img.file_format = os.path.abspath(saida), "PNG"
    img.save()


def video(arquivo, saida):
    arm, feitas = abrir(arquivo)
    cam = luzes((1280, 640), 12)
    cena = bpy.context.scene
    armas = dupla(arm, (1.15, 0, 0))
    # Cada cena: animação, quantas vezes, legenda, lado da câmera e se atravessa a tela.
    cenas = [("parado", 1, "parado", 24, False), ("andar", 5, "andar nos punhos", 90, True), ("andar", 4, "andar, de frente", 28, False),
             ("bater", 3, "bater", 38, False), ("levar", 3, "levar golpe", 24, False), ("cair", 1, "cair", 38, False)]
    pasta = os.path.splitext(os.path.abspath(saida))[0] + "-quadros"
    os.makedirs(pasta, exist_ok=True)
    n, legendas = 0, []
    for nome, vezes, legenda, vista, anda in cenas:
        tocar(armas, feitas[nome])
        legendas.append((n, legenda))
        total = feitas[nome][2]
        fim = total * vezes + (15 if nome == "cair" else 6 if nome == "levar" else 0)
        for q in range(fim):
            quadro = os.path.join(pasta, f"{n:04}.png")
            n += 1
            if os.path.exists(quadro):
                continue  # Já feito: dá para refazer só um trecho, apagando os quadros dele.
            if anda:
                # De lado e andando de verdade, para se ver que nada escorrega.
                y = (q / QPS - total * vezes / QPS / 2) * ANDAR[0]
                armas[0].location, armas[1].location = (-1.2, y + 1.3, 0), (.9, y - 1.3, 0)
                mirar(cam, (0, 0, .95), vista, 9.5, 1.5, 48)
            else:
                armas[0].location, armas[1].location = (1.15, 0, 0), (-1.15, 0, 0)
                # No golpe o punho sobe acima da cabeça; na queda o corpo se espalha pelo chão.
                z, longe = {"bater": (1.3, 9.2), "cair": (.75, 9.6)}.get(nome, (.95, 7.6))
                mirar(cam, (0, .1, z), vista, longe, 1.3, 52)
            cena.frame_set(min(q, total * vezes) % total if q < total * vezes else total)
            cena.render.image_settings.file_format = "PNG"
            cena.render.filepath = quadro
            bpy.ops.render.render(write_still=True)
    juntar(pasta, n, legendas, saida)


def juntar(pasta, n, legendas, saida):
    """Os quadros viram um MP4 pelo próprio Blender."""
    cena = bpy.data.scenes.new("filme")
    bpy.context.window.scene = cena
    # Antes das tiras: elas nascem com o tamanho da cena.
    cena.render.resolution_x, cena.render.resolution_y = 1280, 640
    seq = cena.sequence_editor_create()
    lista = seq.strips if hasattr(seq, "strips") else seq.sequences
    tira = lista.new_image("q", os.path.join(pasta, "0000.png"), 1, 1)
    for i in range(1, n):
        tira.elements.append(f"{i:04}.png")
    faixa = lista.new_effect("faixa", "COLOR", 2, 1, length=n)
    faixa.color, faixa.blend_type, faixa.crop.max_y = (.04, .035, .03), "ALPHA_OVER", 640 - 48
    for (de, texto), (ate, _) in zip(legendas, legendas[1:] + [(n, "")]):
        x = lista.new_effect(texto, "TEXT", 3, de + 1, length=ate - de)
        x.text, x.font_size, x.location, x.blend_type = texto, 30, (.5, .036), "ALPHA_OVER"
        x.anchor_x, x.anchor_y = "CENTER", "CENTER"
    r = cena.render
    r.fps = QPS
    cena.frame_start, cena.frame_end = 1, n
    cena.view_settings.view_transform = "Standard"
    if hasattr(r.image_settings, "media_type"):
        r.image_settings.media_type = "VIDEO"
    r.image_settings.file_format = "FFMPEG"
    r.ffmpeg.format, r.ffmpeg.codec, r.ffmpeg.constant_rate_factor = "MPEG4", "H264", "HIGH"
    r.filepath = os.path.abspath(saida)
    bpy.ops.render.render(animation=True)


def modelo(tipo, arquivo, previa):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    com_calma()
    bpy.context.scene.world = bpy.data.worlds.new("m")
    k.FINO = 1.5 if previa else 1.0
    b.PREVIA = previa
    k.materiais()
    arm = criar_esqueleto(tipo)
    for madeira in (False, True):
        leve(tipo, madeira, arm, 512 if previa else IMAGEM[tipo])
    for c in list(bpy.data.collections):
        if c.name.startswith("alta"):
            bpy.data.collections.remove(c)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(arquivo))


def jogo(arquivo, saida):
    arm, feitas = abrir(arquivo)
    for nome, (acao, encaixe, _) in feitas.items():
        trilha = arm.animation_data.nla_tracks.new()
        trilha.name = nome
        trilha.strips.new(nome, 0, acao).action_slot = encaixe
    for o in [o for o in bpy.data.objects if o.type == "MESH"]:
        longe = o.copy()
        longe.name, longe.data = o.name + "Longe", o.data.copy()
        bpy.context.scene.collection.objects.link(longe)
        soltar(longe)
        reduz = longe.modifiers.new("r", "DECIMATE")
        reduz.ratio = FACES_DE_LONGE / len(o.data.polygons)
        bpy.ops.object.modifier_move_to_index(modifier="r", index=0)
        bpy.ops.object.modifier_apply(modifier="r")
        print("LEVE", longe.name, sum(len(f.vertices) - 2 for f in longe.data.polygons))
        if "pedra" in arm.data.bones:
            # A que voa: a mesma da mão, sem esqueleto e com o centro no meio dela.
            solta = o.copy()
            solta.name, solta.data = "Pedrada_" + o.name.split("_")[1], o.data.copy()
            bpy.context.scene.collection.objects.link(solta)
            solta.modifiers.clear()
            solta.parent = None
            grupo = solta.vertex_groups["pedra"].index
            bm = bmesh.new()
            bm.from_mesh(solta.data)
            peso = bm.verts.layers.deform.active
            bmesh.ops.delete(bm, geom=[v for v in bm.verts if v[peso].get(grupo, 0) < .5], context="VERTS")
            bmesh.ops.translate(bm, verts=bm.verts, vec=-arm.data.bones["pedra"].head_local)
            bm.to_mesh(solta.data)
            bm.free()
            solta.vertex_groups.clear()
            print("PEDRADA", len(solta.data.polygons), [round(x, 2) for x in solta.dimensions])
    for img in bpy.data.images:
        # Só os olhos acendem: a imagem deles não precisa ser grande.
        if img.name.endswith("-brilho"):
            img.scale(512, 512)
            img.pack()
    for o in bpy.data.objects:
        o.select_set(o.type in ("ARMATURE", "MESH"))
    bpy.ops.export_scene.gltf(filepath=os.path.abspath(saida), export_format="GLB", use_selection=True, export_yup=True, export_animations=True, export_animation_mode="NLA_TRACKS",
                              export_skins=True, export_def_bones=False, export_tangents=True, export_cameras=False, export_lights=False)


if __name__ == "__main__":
    pedido, *resto = sys.argv[sys.argv.index("--") + 1:]
    if pedido == "modelo":
        modelo(resto[0], resto[1], "previa" in resto)
    else:
        {"poses": poses, "foto": foto, "video": video, "jogo": jogo}[pedido](*resto)
