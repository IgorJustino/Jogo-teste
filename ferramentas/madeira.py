"""Serraria (3x2 lugares), depósito de madeira (2x2 lugares), tábuas e a serra.

blender --background --factory-startup --python ferramentas/madeira.py -- pasta [serraria|frente|lado|costas|barriga|deposito|cena]
Para o jogo: o mesmo comando, com godot/modelos/madeira.glb no lugar da pasta.
Mesmas medidas de armazem.py: um lugar do jogo tem 2 unidades de lado.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import armazem as z
import equipamentos as e
import gelmo as g

# Um bloco do terreno, no tamanho destas peças: no jogo elas são reduzidas à metade.
GELMO = 2
PISO = z.ALTO_DO_ESTRADO
EIXO = .56 * GELMO  # Altura do miolo da tora no cavalete.
# A serraria é pensada em volta do Gelmo, que fica no lugar da frente do meio, virado para +Y.
CORTE_X, CORTE_Y = g.SERRA_X * GELMO, -1 + .66 * GELMO  # Onde a serra entra na tora.
COMPRIDA = 1.8
RAIO, CASCA, FENDA = .45, .05, .05
PO = "dcb67a"


def prisma(contorno, x0, x1):
    """Contorno no plano YZ, esticado de x0 a x1."""
    bm = bmesh.new()
    a, b = ([bm.verts.new((x, *p)) for p in contorno] for x in (x0, x1))
    bm.faces.new(a)
    bm.faces.new(b)
    for i in range(len(a)):
        j = (i + 1) % len(a)
        bm.faces.new((a[i], a[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def arco(r, de, ate, n=14):
    return [(r * math.cos(de + (ate - de) * i / n), r * math.sin(de + (ate - de) * i / n)) for i in range(n + 1)]


def fatias(n=14):
    """As quatro tábuas ainda presas à tora: (miolo, casca) de cada uma, de fora para dentro."""
    passo, dentro = RAIO / 2, RAIO - CASCA
    for lado in (-1, 1):
        for k in (0, 1):
            y0 = k * passo + FENDA / 2
            y1 = min((k + 1) * passo - FENDA / 2, dentro) if k == 0 else RAIO
            def angulos(r):
                return math.acos(min(1, y1 / r)), math.acos(y0 / r)
            a, b = angulos(dentro)
            miolo = arco(dentro, a, b, n) + arco(dentro, -b, -a, n)
            if a == 0:
                miolo.pop()
            a, b = angulos(RAIO)
            cascas = [(-b, b)] if k else [(a, b), (-b, -a)]
            yield ([(lado * y, h) for y, h in miolo],
                   [[(lado * y, h) for y, h in arco(RAIO, i, j) + arco(dentro - .004, j, i)] for i, j in cascas])


def lamina_da_serra(p):
    """Ao longo de +Y, com os dentes para baixo. O cabo fica em y negativo."""
    dentes, contorno = 19, [(0, .2), (1.72, .1), (1.72, -.06)]
    for k in range(dentes):
        y = 1.68 - k * .087
        baixo = -.07 - .13 * (1.72 - y) / 1.72
        contorno += [(y, baixo), (y - .05, baixo - .055)]
    contorno.append((0, -.2))
    p.por(e.lamina(contorno, .03, .008), "b9c0c6", contraste=.25, vinco=20)
    for y, h in ((.07, .08), (.07, -.08)):
        for x in (-.03, .03):
            p.por(g.bola((x, y, h), .03, 2), "c98a4b")


def cabo_da_serra(p):
    """Punho fechado, com o vão para a mão."""
    p.por(e.barra([(0, .1, .17), (0, -.12, .2), (0, -.27, .1), (0, -.3, -.08), (0, -.2, -.22), (0, .1, -.17)], [(.05, .06)] * 6), "8a5a32", contraste=.2)
    p.por(e.bloco((0, .07, 0), (.075, .16, .4), .02), "7a4e2a", contraste=.2)


def monte_de_po(p, detalhe=5):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=detalhe, radius=1)
    for v in bm.verts:
        r = math.hypot(v.co.x, v.co.y)
        q = 1 + .22 * noise.noise(Vector((v.co.x * 1.6, v.co.y * 1.6, 3)))
        alto = max(0, v.co.z) * (1 - .55 * r) + .1 * noise.noise(v.co * 5) * max(0, v.co.z)
        v.co = (v.co.x * .78 * q, v.co.y * .62 * q, alto * .3 - .01)
    p.por(bm, PO, contraste=.12)


class Madeira(z.Armazem):
    def __init__(self):
        super().__init__()
        madeira, casca = (bpy.data.materials[n] for n in ("madeira", "casca"))
        liso = z.textura("liso2", "liso")
        areia = z.textura("areia", "pedrinha")
        aco = z.textura("aco", "liso")
        pele = next(n for n in aco.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        pele.inputs["Roughness"].default_value, pele.inputs["Metallic"].default_value = .4, .35
        self.serrada = []
        for k, (miolo, cascas) in enumerate(fatias()):
            self.serrada.append(z.malha(f"fatia{k}", madeira, lambda p, m=miolo: p.por(prisma(m, 0, .985), "d9a867", contraste=.08, vinco=25)))
            self.serrada.append(z.malha(f"casca_da_fatia{k}", casca, lambda p, cs=cascas: [p.por(prisma(q, 0, 1), z.CASCA, contraste=.1, vinco=25) for q in cs]))
        self.trave = [z.caixa_gasta(f"trave{k}", madeira, (1.75, .17, .17), .016, k + 110, "6a4527", z.CAIXOTE_GASTO, .07) for k in range(2)]
        self.travessa = z.caixa_gasta("travessa", madeira, (1.6, .15, .13), .014, 120, z.CAIXOTE, z.CAIXOTE_GASTO, .07)
        self.estaca = [z.caixa_gasta(f"estaca{k}", madeira, (2.0, .17, .17), .016, k + 130, "6a4527", z.CAIXOTE_GASTO, .07) for k in range(2)]
        self.corda = z.malha("corda", liso, lambda p: [p.por(e.tubo([(math.cos(a) * .15, math.sin(a) * .15, h) for a in (i * math.tau / 10 for i in range(10))], [.028] * 10, 8, True), "c7a765") for h in (-.055, 0, .055)])
        self.serra = [z.malha("lamina", aco, lamina_da_serra), z.malha("cabo", madeira, cabo_da_serra)]
        self.po = z.malha("po", areia, monte_de_po)
        self.lasca = z.malha("lasca", liso, lambda p: p.por(e.bloco((0, 0, 0), (.17, .07, .025), .008), "e3bd83"))

    def toras_guardadas(self, quantas):
        for x, y, h, giro in ((0, -.47, 0, 0), (0, .47, 0, 0), (-.47, 0, .86, 90), (.47, 0, .86, 90))[:quantas]:
            self.tora(x, y, PISO + h, giro)

    def tabuas_guardadas(self, quantas):
        for k in range(quantas):
            camada, d = k // 2, (-.5, .5)[k % 2]
            deita, torto = camada % 2, self.sorte.uniform(-.025, .025)
            self.por(self.sorte.choice(self.tabuas), (d if deita else torto, torto if deita else d, PISO + .11 + camada * .222),
                     90 * deita + self.sorte.uniform(-.7, .7) + self.sorte.choice((0, 180)))

    def no_lugar(self, x, y):
        """Muda a origem para um lugar do posto, sem perder onde o posto está."""
        self.base = self.posto @ Matrix.Translation((x, y, 0))
        return self

    def serraria(self, toras=(2, 4), tabuas=(5, 16), trabalhando=True):
        self.posto = self.base.copy()
        for x in (-2, 2):
            for y in (-1, 1):
                self.no_lugar(x, y).estrado()
        for y, n, m in zip((-1, 1), toras, tabuas):
            self.no_lugar(-2, y).toras_guardadas(n)
            self.no_lugar(2, y).tabuas_guardadas(m)
        self.no_lugar(0, 0)
        self.cavalete()
        if trabalhando:
            self.tora_no_cavalete(.55)

    def cavalete(self):
        """Dois X em cima de lajes de pedra, ligados por uma travessa."""
        cruza, inclina = EIXO - .54 * math.sqrt(2), math.radians(45)
        fundo = CORTE_Y + COMPRIDA
        for y in (CORTE_Y + .42, fundo - .3):
            self.por(self.blocos[0 if y < 1 else 2], (CORTE_X, y, .06), 0, Matrix.Diagonal((.72, .4, .12, 1)))
            for k, lado in enumerate((-1, 1)):
                # O braço de cima da trave é mais comprido que o de baixo.
                sobe = .055
                self.por(self.trave[k], (CORTE_X + lado * sobe * math.sin(inclina), y + lado * .07, cruza + sobe * math.cos(inclina)), 0,
                         Matrix.Rotation(-lado * inclina, 4, "Y") @ Matrix.Diagonal((.794, 1, 1, 1)))
            self.por(self.corda, (CORTE_X, y, cruza), 0, Matrix.Rotation(math.pi / 2, 4, "X") @ Matrix.Scale(1.05, 4))
        self.por(self.travessa, (CORTE_X, (CORTE_Y + .42 + fundo - .3) / 2, cruza - .17), 90, Matrix.Diagonal((.8, 1, 1, 1)))
        self.por(self.po, (CORTE_X - .05, CORTE_Y + .1, 0), 20, Matrix.Scale(.62, 4))
        self.por(self.po, (CORTE_X - .25, CORTE_Y + 1.1, 0), 130, Matrix.Scale(.5, 4))
        for _ in range(12):
            a, d = self.sorte.uniform(0, math.tau), self.sorte.uniform(.4, .7)
            self.por(self.lasca, (CORTE_X - .05 + math.cos(a) * d * .8, CORTE_Y + .1 + math.sin(a) * d, .03), self.sorte.uniform(0, 360), Matrix.Rotation(self.sorte.uniform(-.3, .3), 4, "X"))

    def tora_no_cavalete(self, aberta):
        """aberta: de 0 a 1, quanto a serra já andou. A parte aberta cresce enquanto a inteira encolhe."""
        corte = COMPRIDA * aberta
        self.por(self.serrada, (CORTE_X, CORTE_Y + corte, EIXO), -90, Matrix.Diagonal((corte, 1, 1, 1)))
        self.por(self.toras[0], (CORTE_X, CORTE_Y + (corte + COMPRIDA) / 2, EIXO), -90, Matrix.Diagonal(((COMPRIDA - corte) / 2, 1, 1, 1)))

    def deposito(self, toras=(4, 4), tabuas=(16, 16)):
        self.posto = self.base.copy()
        for x in (-1, 1):
            for y in (-1, 1):
                self.no_lugar(x, y).estrado()
        for y, n, m in zip((-1, 1), toras, tabuas):
            self.no_lugar(-1, y).toras_guardadas(n)
            self.no_lugar(1, y).tabuas_guardadas(m)
        self.no_lugar(0, 0)
        em_pe = Matrix.Rotation(math.pi / 2, 4, "Y")
        for k, (x, y) in enumerate(((-2.07, -1.9), (-2.07, 1.9), (2.07, -1.9), (2.07, 1.9), (-2.07, 0), (2.07, 0))):
            self.por(self.estaca[k % 2], (x, y, 1), 0, em_pe)
            self.por(self.corda, (x, y, 1.72))


NO_PUNHO = Matrix.Scale(1 / (GELMO * g.ESCALA), 4) @ Matrix.Translation((0, .28, 0))  # A serra, com a origem no meio da mão.


def filmar(a, armadura, corpo, metal, camera, cena, prefixo, vista):
    """Uma serrada inteira, em folha de quadros e em vídeo."""
    a.em().serraria((0, 0) if vista == "barriga" else (2, 3), (2, 6))
    armadura.scale = (GELMO * g.ESCALA,) * 3
    armadura.location = (0, -1, 0)
    a.por(a.serra, (0, 0, 0))
    serra = a.feitos[-len(a.serra):]
    for f in range(181):
        p = g.Pose(armadura)
        g.serrar(p, f / 180)
        p.gravar(f)
    print("FALTOU", max(g.FALTOU))
    cena.render.fps = 60
    de, para = {"frente": ((-4.8, 5.6, 4.6), (.1, -.5, 1.2)), "barriga": ((-3.4, 4.2, 2.6), (-.3, -.6, 1.25)), "lado": ((8.6, -2.6, 3.4), (.2, -.2, 1.1)), "costas": ((3.4, -7.4, 5.4), (.2, -.4, 1))}[vista]
    camera.data.lens = 46
    e.olhar(camera, de, para)

    def acompanhar(*_):
        # A serra segue a mão, como no jogo.
        mao = armadura.pose.bones["mao_d"]
        m = armadura.matrix_world @ mao.matrix @ mao.bone.matrix_local.inverted() @ e.na_mao(1) @ NO_PUNHO
        for o in serra:
            o.matrix_world = m
    cena.render.resolution_x, cena.render.resolution_y = 560, 460
    fotos = []
    for f in (0, 5, 10, 15, 20, 25, 28, 36, 44, 52):
        cena.frame_set(f)
        acompanhar()
        bpy.context.view_layer.update()
        fotos.append(foto_de(cena, prefixo))
    e.salvar(e.np.vstack([e.np.hstack(fotos[5:]), e.np.hstack(fotos[:5])]), prefixo + ".png")


def foto_de(cena, prefixo):
    cena.render.filepath = prefixo + ".tmp.png"
    bpy.ops.render.render(write_still=True)
    imagem = bpy.data.images.load(cena.render.filepath)
    pixels = e.np.array(imagem.pixels[:], dtype=e.np.float32).reshape(imagem.size[1], imagem.size[0], 4)
    bpy.data.images.remove(imagem)
    os.remove(cena.render.filepath)
    return pixels


def exportar(caminho):
    """Peças leves, com o desgaste, os pregos e a sombra guardados em imagens."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    z.POR_BLOCO = 128
    a, prontos = Madeira(), []

    def caixa(bm, o):
        pontos = [v.co for v in o.data.vertices]
        menor, maior = (Vector([f(v[i] for v in pontos) for i in range(3)]) for f in (min, max))
        cantos = bmesh.ops.create_cube(bm, size=1)["verts"]
        bmesh.ops.transform(bm, matrix=o.matrix_world @ Matrix.Translation((menor + maior) / 2) @ Matrix.Diagonal((*((maior - menor) * .995), 1)), verts=cantos)

    def rolo(bm, o):
        pontas = bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=.185, radius2=.185, depth=.16)["verts"]
        bmesh.ops.transform(bm, matrix=o.matrix_world, verts=pontas)

    def pronto(nome, bm, tamanho, folga=.03):
        bpy.context.view_layer.update()
        dado = bpy.data.meshes.new(nome)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(dado)
        bm.free()
        leve = bpy.data.objects.new(nome, dado)
        bpy.context.collection.objects.link(leve)
        g.em_triangulos(dado)
        z.assar(leve, list(a.feitos), tamanho, folga)
        prontos.append(leve)
        a.limpar()

    for k in (0, 1):
        a.em().por(a.tabuas[k], (0, 0, 0))
        bpy.context.view_layer.update()
        bm = bmesh.new()
        caixa(bm, a.feitos[0])
        pronto(f"Tabua{k}", bm, 256)

    # A origem é o lugar de quem trabalha.
    a.em(0, 1).cavalete()
    bpy.context.view_layer.update()
    bm = bmesh.new()
    for o in a.feitos:
        if o.data.name.startswith("corda"):
            rolo(bm, o)
        elif o.data.name.startswith("po.") or o.data.name == "po":
            p = e.Peca("po")
            monte_de_po(p, 2)
            novos = [bm.verts.new(o.matrix_world @ v) for v in p.pontos]
            for f in p.faces:
                bm.faces.new([novos[i] for i in f])
        else:
            caixa(bm, o)
    pronto("Cavalete", bm, 1024)

    a.em().por(a.estaca[0], (0, 0, 1), 0, Matrix.Rotation(math.pi / 2, 4, "Y"))
    a.por(a.corda, (0, 0, 1.72))
    bpy.context.view_layer.update()
    bm = bmesh.new()
    caixa(bm, a.feitos[0])
    rolo(bm, a.feitos[1])
    pronto("Estaca", bm, 256)

    # A parte já serrada mede 1 e estica no jogo conforme o trabalho anda.
    a.em().por(a.serrada, (0, 0, 0))
    bm, passo = bmesh.new(), RAIO / 2
    for lado in (-1, 1):
        for k in (0, 1):
            y0, y1 = k * passo + FENDA / 2, passo - FENDA / 2 if k == 0 else RAIO
            de, ate = math.acos(y1 / RAIO), math.acos(y0 / RAIO)
            volta = arco(RAIO, de, ate, 4) + arco(RAIO, -ate, -de, 4)
            if k:
                volta.pop()
            parte = prisma([(lado * y, h) for y, h in volta], 0, 1)
            dado = bpy.data.meshes.new("parte")
            parte.to_mesh(dado)
            parte.free()
            bm.from_mesh(dado)
    pronto("ToraSerrada", bm, 512, .012)

    # A serra vem no tamanho do jogo, com a origem no meio da mão.
    a.em()
    a.base = NO_PUNHO
    a.por(a.serra, (0, 0, 0))
    bpy.context.view_layer.update()
    junta = bmesh.new()
    for o in a.feitos:
        parte = o.data.copy()
        parte.transform(o.matrix_world)
        junta.from_mesh(parte)
    dado = bpy.data.meshes.new("inteira")
    junta.to_mesh(dado)
    junta.free()
    inteira = bpy.data.objects.new("inteira", dado)
    bpy.context.collection.objects.link(inteira)
    leve = e.reduzir(inteira, 620, "Serra")
    bpy.data.objects.remove(inteira)
    leve.data.set_sharp_from_angle(angle=math.radians(40))
    z.assar(leve, list(a.feitos), 256, .008)
    # O lugar dela na mão vai junto, em relação ao Gelmo em repouso.
    leve.matrix_world = e.na_mao(1)
    prontos.append(leve)
    a.limpar()

    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in prontos:
        o.hide_render = False
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_apply=True, export_animations=False,
                              export_tangents=True, export_cameras=False, export_lights=False)
    print("MADEIRA", {o.name: sum(len(f.vertices) - 2 for f in o.data.polygons) for o in prontos})


def principal():
    if sys.argv[-1].endswith(".glb"):
        exportar(os.path.abspath(sys.argv[-1]))
        return
    pasta, pedida = sys.argv[sys.argv.index("--") + 1:][:2]
    prefixo = os.path.join(pasta, "madeira-" + pedida)
    if pedida not in ("cena",):
        g.pintar_textura = g.assar_escultura = lambda *_: None
    cena, armadura, corpo, metal, camera, texto, foto = e.estudio(prefixo)
    for luz in sorted((o.data for o in cena.objects if o.type == "LIGHT"), key=lambda l: -l.energy)[1:]:
        luz.use_shadow = False
    a = Madeira()
    texto.hide_render = True
    plano = z.chao(cena)
    camera.data.type = "PERSP"

    def por_gelmo(x, y, giro, serraria=None):
        """serraria: o x do meio dela, quando o Gelmo está serrando."""
        m = Matrix.Translation((x, y, 0)) @ Matrix.Rotation(math.radians(giro), 4, "Z") @ Matrix.Scale(GELMO, 4)
        if serraria is None:
            e.pose(armadura, "capacete")
        else:
            p = g.Pose(armadura)
            g.serrar(p, .1)
            p.gravar(1)
        bpy.context.view_layer.update()
        z.congelar(corpo, m)

    if pedida == "serraria":
        cena.render.resolution_x, cena.render.resolution_y = 1500, 900
        a.em().serraria()
        quadros = [((4.6, -9.4, 7.2), (0, -.1, .8), 46)]
    elif pedida in ("frente", "lado", "costas", "barriga"):
        filmar(a, armadura, corpo, metal, camera, cena, prefixo, pedida)
        return
    elif pedida == "deposito":
        cena.render.resolution_x, cena.render.resolution_y = 1500, 700
        a.em(-5.4, 0).deposito((0, 0), (0, 0))
        a.em(0, 0).deposito((3, 1), (7, 2))
        a.em(5.4, 0).deposito()
        quadros = [((-2.4, -18.5, 10.8), (0, 0, .6), 42)]
    else:
        cena.render.resolution_x, cena.render.resolution_y = 1700, 900
        a.em(-4.2, 0).serraria()
        por_gelmo(-4.2, -1, 0, -4.2)
        a.em(3.2, 0).deposito((2, 4), (9, 16))
        por_gelmo(-.2, -2.6, 160)
        a.em(7.6, 1).estrado()
        a.quatro_blocos(PISO)
        a.em(7.6, -1).estrado()
        a.caixote(1)
        quadros = [((4.4, -17.5, 10.6), (.9, -.4, .5), 42)]
    for o in corpo:
        o.hide_render = True
    print("TRIANGULOS", {m.name: m["triangulos"] for m in bpy.data.meshes if "triangulos" in m and m.name.startswith(("fatia", "casca_", "lamina", "cabo", "po", "corda", "trave", "estaca"))})
    for i, (de, para, lente) in enumerate(quadros):
        camera.data.lens = lente
        e.olhar(camera, de, para)
        e.salvar(foto(), f"{prefixo}{i or ''}.png")


if __name__ == "__main__":
    principal()
