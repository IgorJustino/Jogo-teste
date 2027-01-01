"""Leva os cinco soldados de guerreiro.py para o jogo: as peças leves e as animações de quem usa espada, escudo ou lança.

blender --background --factory-startup --python ferramentas/soldados.py -- poses pasta [animação ...]
blender --background --factory-startup --python ferramentas/soldados.py -- animacoes godot/modelos/soldados_animacoes.glb
blender --background --factory-startup --python ferramentas/soldados.py -- pecas godot/modelos/soldados.glb [previa]

O escudo tem um osso próprio, filho do antebraço: assim ele fica em pé e virado para o inimigo, dobre o braço como dobrar.
O jogo cria esse osso no esqueleto do Gelmo. Na estocada, o jogo recua a mão direita RECUO na haste.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import classes as c
import equipamentos as e
import gelmo as g
import gelmo_bloco as b
import guerreiro as w

V = Vector
# Lugar do escudo com o braço em repouso: no lado de fora do antebraço, com a frente para fora.
# Não pode ser "escudo": a Godot trocaria o nome, que já é o de uma peça. ModelosSoldado.cs repete.
OSSO_DO_ESCUDO = "osso_escudo"
ESCUDO = Matrix.Translation((-.60, .03, .56)) @ Matrix.Rotation(math.pi / 2, 4, "Z")
# Em que parte da animação o golpe acerta, e quanto a mão direita recua na haste. Repetidos em BonecoGelmo.cs.
ACERTA = .5
RECUO = .35


def esqueleto():
    armadura = g.criar_esqueleto()
    e.ativar(armadura)
    bpy.ops.object.mode_set(mode="EDIT")
    osso = armadura.data.edit_bones.new(OSSO_DO_ESCUDO)
    osso.head, osso.tail = ESCUDO.translation, ESCUDO.translation + V((0, 0, .1))
    osso.parent = armadura.data.edit_bones["antebraco_e"]
    bpy.ops.object.mode_set(mode="OBJECT")
    armadura.pose.bones[OSSO_DO_ESCUDO].rotation_mode = "QUATERNION"
    return armadura


# ---- Mãos nas armas ----

_torcao, _medidas = {}, None
FALTOU = {}


def giro_da_arma(cima, ref, torcao):
    """Arma com o cabo ao longo de cima, girada em volta dele. Em repouso, a mão segura o cabo voltado para a frente."""
    z = V(cima).normalized()
    y = (V(ref) - z * z.dot(V(ref))).normalized()
    return Matrix((y.cross(z), y, z)).transposed() @ Matrix.Rotation(torcao, 3, "Z") @ Matrix.Rotation(-math.pi / 2, 3, "X").inverted()


def segurar(p, chave, lado, ponto, cima, cotovelo, ref=(0, 1, 0)):
    """Leva a mão ao ponto do cabo. A torção em volta dele é uma só na animação inteira: a que menos dobra o pulso."""
    s = "_d" if lado > 0 else "_e"
    for osso in ("braco", "antebraco", "mao", "dedos", "pontas", "polegar"):
        p.mudancas.pop(osso + s, None)
        p.giros.pop(osso + s, None)
    if _medidas is not None:
        for graus in range(0, 360, 10):
            falta = p.alcancar(lado, V(ponto), giro_da_arma(cima, ref, math.radians(graus)), V(cotovelo))
            custo = p.giros["mao" + s].to_quaternion().angle
            pior = _medidas.setdefault((chave, lado), {})
            pior[graus] = max(pior.get(graus, 0), min(custo, math.tau - custo) + 5 * falta)
    falta = p.alcancar(lado, V(ponto), giro_da_arma(cima, ref, math.radians(_torcao.get((chave, lado), 0))), V(cotovelo))
    if _medidas is None and falta > .004:
        FALTOU[chave, lado] = max(falta, FALTOU.get((chave, lado), 0))
    g.fechar_mao(p, lado, 1)


def firmar(p, onde):
    """Põe o escudo neste lugar do modelo, com o antebraço onde estiver."""
    centro = ESCUDO.translation
    m = p.ate("antebraco_e").inverted() @ onde @ ESCUDO.inverted()
    p.giros[OSSO_DO_ESCUDO] = m.to_3x3()
    p.mover(OSSO_DO_ESCUDO, *(m @ centro - centro))


def escudo_no_braco(p, sobe=0.0, vira=-.42):
    """Antebraço dobrado na frente do corpo, com o escudo em pé."""
    for osso in ("braco_e", "antebraco_e", "mao_e", "dedos_e", "pontas_e", "polegar_e"):
        p.mudancas.pop(osso, None)
        p.giros.pop(osso, None)
    p.girar("braco_e", x=22 + 10 * sobe, y=16)
    p.girar("antebraco_e", x=58 + 12 * sobe)
    g.fechar_mao(p, -1, 1)
    punho = p.ate("antebraco_e") @ p.armadura.data.bones["antebraco_e"].tail_local
    firmar(p, c.arma_em(punho + V((-.07, .14, .04)), (vira, 1, .04), (.03, 0, 1)))


def do_corpo(p):
    return V(p.mudancas.get("quadril", [0, [0, 0, 0]])[1])


def lanca_em_pe(p, chave, alto=0.0, inclina=0.02):
    segurar(p, chave, 1, V((.64, .24, .66 + alto)) + do_corpo(p), (.07, inclina, 1), (1, -.7, -.4))


# ---- Animações ----

def com(base, nome, lanca=False, escudo=False, alto=0.0, inclina=.02):
    """Um movimento que o Gelmo já tem, com o braço da lança e o do escudo no lugar deles."""
    def anima(p, t):
        base(p, t)
        if lanca:
            lanca_em_pe(p, nome, alto, inclina)
        if escudo:
            escudo_no_braco(p)
    return anima


def pontos(t, *chaves):
    """Como g.trilho, para lugares e direções."""
    for (ta, a), (tb, z) in zip(chaves, chaves[1:]):
        if t <= tb:
            f = (t - ta) / (tb - ta)
            return V(a).lerp(V(z), f * f * (3 - 2 * f))
    return V(chaves[-1][1])


def andar_espada(p, t, passada=g.andar):
    """Anda ou corre em guarda: escudo à frente e lâmina pronta."""
    passada(p, t)
    balanco = math.cos(t * math.tau)
    segurar(p, "andar_espada", 1, V((.62, .20 + .03 * balanco, .72)) + do_corpo(p), (.22, .45 + .06 * balanco, 1), (1, -.7, -.3))
    escudo_no_braco(p, .5, -.25)


def golpear(p, t):
    """Espada: arma por cima do ombro direito e corta para a frente e para baixo. Acerta em ACERTA."""
    arma = g.trilho(t, (0, 0), (.30, 1), (.36, 1), (ACERTA, 0), (1, 0))
    bate = g.trilho(t, (0, 0), (.36, 0), (ACERTA, 1), (.62, 1), (1, 0))
    tranco = g.trilho(t, (0, 0), (ACERTA, 0), (ACERTA + .06, 1), (.75, 0), (1, 0))
    p.mover("quadril", y=-.02 * arma + .07 * bate, z=-.03 + .015 * arma - .035 * bate)
    p.girar("quadril", x=-3 + 3 * arma - 7 * bate, z=-8 * arma + 10 * bate)
    p.girar("barriga", z=-6 * arma + 7 * bate)
    p.girar("peito", x=-3 + 6 * arma - 9 * bate, y=3 * arma, z=-16 * arma + 17 * bate)
    p.girar("cabeca", x=2 + 5 * bate + 4 * tranco, z=26 * arma - 28 * bate)
    g.balancar_barba(p, 9 * tranco - 5 * arma, 7 * arma - 6 * bate)
    p.girar("ombro_d", y=-12 * arma, z=8 * bate)
    p.apoiar([(1, .18, -.09, 0, 0, True), (-1, .18, .13, 0, 0, True)])
    mao = pontos(t, (0, (.60, .22, .70)), (.30, (.60, .00, 1.00)), (.36, (.60, .00, 1.00)), (ACERTA, (.40, .44, .71)), (.62, (.24, .45, .62)), (1, (.60, .22, .70)))
    rumo = pontos(t, (0, (.22, .45, 1)), (.30, (.35, -.55, .85)), (.36, (.35, -.55, .85)), (.44, (.15, .7, .75)), (ACERTA, (-.15, 1, .02)), (.62, (-.75, .75, -.25)), (.8, (-.2, .8, .6)), (1, (.22, .45, 1)))
    segurar(p, "golpear", 1, mao, rumo, (1, -.5, -.3), (1, 0, 0))
    escudo_no_braco(p, .5 + .4 * arma, -.25 - .5 * bate)
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado * (9 + 7 * bate))


def estocar(p, t):
    """Lança nas duas mãos: de lado para o inimigo, recua e empurra a ponta para a frente. A mão esquerda guia, e a direita dá a força."""
    vai = g.trilho(t, (0, 0), (.32, -.3), (ACERTA, 1), (.60, .95), (1, 0))
    tranco = g.trilho(t, (0, 0), (ACERTA, 0), (ACERTA + .06, 1), (.75, 0), (1, 0))
    p.mover("quadril", x=-.05, y=.02 + .11 * vai, z=-.05 - .02 * vai)
    p.girar("quadril", y=-5 * vai, z=-36 + 5 * vai)
    p.girar("barriga", z=-10)
    p.girar("peito", y=-4 * vai, z=-28 + 4 * vai)
    p.girar("cabeca", x=2 + 3 * tranco, y=5 * vai, z=66 - 8 * vai)
    g.balancar_barba(p, 6 * tranco, 5 * vai - 6 * tranco)
    p.girar("ombro_e", z=-10)
    p.apoiar([(1, .16, -.15, 0, 0, True), (-1, .17, .20, 0, 0, True)])
    rumo = V((0, 1, -.02)).normalized()
    direita = V((.35, -.30 + .36 * vai, .75))
    segurar(p, "estocar", 1, direita, rumo, (.5, -1, -.4), (0, 0, 1))
    esquerda = .38 + .10 * vai
    segurar(p, "estocar", -1, direita + rumo * (esquerda - direita.y), rumo, (.1, .2, -1), (0, 0, 1))
    firmar(p, c.arma_em((-.13, .66 + .10 * vai, .60), (-.14, 1, .03), (0, 0, 1)))
    for lado, s in ((1, "_d"), (-1, "_e")):
        p.girar("sobrancelha" + s, y=lado * (9 + 6 * max(0, vai)))


def lista():
    passos = {nome: g.ANIMACOES[nome][1] for nome in ("parado", "andar", "correr", "passear", "pular_cima", "pular_baixo")}
    feitas = {}
    for base, dura in passos.items():
        # No chão, o pé da haste encosta; andando, ela sai do chão e inclina.
        alto, inclina = (0, .02) if base == "parado" else (.10, .16)
        for lanca, escudo in ((False, True), (True, False), (True, True)):
            nome = base + "_lanca" * lanca + "_escudo" * escudo
            feitas[nome] = (com(g.ANIMACOES[base][0], nome, lanca, escudo, alto, inclina), dura)
    return feitas | {"andar_espada": (andar_espada, passos["andar"]), "correr_espada": (lambda p, t: andar_espada(p, t, g.correr), passos["correr"]), "golpear": (golpear, .9), "estocar": (estocar, .9)}


def acertar_pulsos(armadura, animacoes):
    global _medidas
    _medidas = {}
    for funcao, _ in animacoes.values():
        for k in range(12):
            funcao(g.Pose(armadura), k / 12)
    for chave, custos in _medidas.items():
        melhor = min(custos, key=custos.get)
        _torcao[chave] = melhor
        print("PULSO", chave, melhor, "dobra", round(math.degrees(custos[melhor])))
    _medidas = None


# ---- Peças no esqueleto ----

def pesos(o, ossos, armadura):
    """Prende a peça: um osso só, ou o tronco repartido pela distância, como no corpo do Gelmo."""
    malha = o.data
    malha.transform(o.matrix_world)
    o.matrix_world = Matrix.Identity(4)
    grupos = {n: o.vertex_groups.new(name=n) for n in ossos}
    for v in malha.vertices:
        if len(ossos) == 1:
            partes = {ossos[0]: 1}
        elif ossos == ("canela_d", "pe_d") or ossos == ("canela_e", "pe_e"):
            q = g.suave(v.co.z, .10, .17)
            partes = {ossos[0]: q, ossos[1]: 1 - q}
        else:
            partes = {n: 1 / (g.distancia_ao_osso(v.co, armadura.data.bones[n]) + .02) ** 4 for n in ossos}
        soma = sum(partes.values())
        for n, peso in partes.items():
            if peso / soma > .01:
                grupos[n].add([v.index], peso / soma, "REPLACE")


def em_repouso(nivel, armadura):
    """As quatro peças do soldado no esqueleto em repouso: nome do lugar e objetos."""
    colecao = b.nova_colecao("Repouso_" + nivel)
    corpo, ombro, elmo, arma, escudo = w.CONJUNTO[nivel]
    partes = {"peito": [], "cabeca": [], "mao_d": [], "antebraco_e": []}

    def por(lugar, ossos, encaixe, fazer, *extra):
        antes = set(colecao.objects)
        fazer(*extra)
        bpy.context.view_layer.update()
        for o in [o for o in colecao.objects if o not in antes]:
            o.matrix_world = encaixe @ o.matrix_world
            bpy.context.view_layer.update()
            pesos(o, ossos, armadura)
            partes[lugar].append(o)
    por("peito", tuple(g.TRONCO), w.DO_CORPO, corpo)
    for l, s in ((1, "_d"), (-1, "_e")):
        por("peito", ("ombro" + s,), w.DO_CORPO, ombro, l)
        if nivel in w.PESADOS:
            por("peito", ("antebraco" + s,), w.DO_CORPO, w.bracadeira, l)
            por("peito", ("canela" + s, "pe" + s), w.DO_CORPO, w.bota, l)
        if nivel == "lanceiro":
            por("peito", ("braco" + s,), w.DO_CORPO, w.manga, l)
    por("cabeca", ("cabeca",), w.DO_CORPO, elmo)
    por("mao_d", ("mao_d",), e.na_mao(1), arma)
    if escudo:
        por("antebraco_e", (OSSO_DO_ESCUDO,), ESCUDO @ (Matrix.Translation((0, .03, .06)) if escudo is w.paves_de_bronze else Matrix.Identity(4)), escudo)
    return colecao, partes


def vestido(nivel, armadura, corpo):
    colecao, partes = em_repouso(nivel, armadura)
    for o in [o for lista_ in partes.values() for o in lista_]:
        o.modifiers.new("Esqueleto", "ARMATURE").object = armadura
    for p in corpo:
        colecao.objects.link(p)
    return partes


# ---- Versão do jogo ----

# Nome de cada peça no arquivo, que é a forma do item em mods/base/itens.json.
FORMAS = {"cobre": {"mao_d": "espada_cobre", "antebraco_e": "escudo_cobre", "cabeca": "capacete_cobre", "peito": "armadura_cobre"},
          "ferro": {"mao_d": "espada", "antebraco_e": "escudo", "cabeca": "capacete", "peito": "armadura"},
          "bronze": {"mao_d": "espada_liga", "antebraco_e": "escudo_liga", "cabeca": "capacete_liga", "peito": "armadura_liga"},
          "lanceiro": {"mao_d": "lanca", "cabeca": "capacete_chapeu", "peito": "armadura_gibao"},
          "lanceiro-bronze": {"mao_d": "lanca_liga", "antebraco_e": "escudo_grande", "cabeca": "capacete_lanca"}}
# Triângulos de perto e de longe, e o lado da imagem.
TETO = {"mao_d": (700, 0, 512), "antebraco_e": (1200, 260, 512), "cabeca": (1500, 320, 512), "peito": (3800, 800, 1024)}


def triangulos(o):
    return sum(len(q.vertices) - 2 for q in o.data.polygons)


def fundir(nome, objetos):
    """Uma malha só, com os modificadores aplicados e os grupos de ossos."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in objetos:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objetos[0]
    bpy.ops.object.convert(target="MESH")
    if len(objetos) > 1:
        bpy.ops.object.join()
    objetos[0].name = objetos[0].data.name = nome
    return objetos[0]


def para_fora(o):
    """Toda face olhando para fora: uma virada leria a cor do lado de dentro da chapa."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()


def reduzir(o, teto):
    if triangulos(o) > teto:
        e.ativar(o)
        m = o.modifiers.new("menos", "DECIMATE")
        m.ratio = teto / triangulos(o)
        bpy.ops.object.modifier_apply(modifier="menos")


def assar(o, alta, tamanho):
    """Passa a cor, a sombra das dobras e o relevo da peça detalhada para duas imagens."""
    cena = bpy.context.scene
    cena.render.engine, cena.cycles.device = "CYCLES", "CPU"
    cena.world.light_settings.distance = .07
    # Só as duas peças: qualquer outra na cena faria sombra nelas.
    for outro in cena.objects:
        outro.hide_render = outro not in (o, alta)
    e.ativar(o)
    o.data.uv_layers.new(name="UV")
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.004)
    bpy.ops.object.mode_set(mode="OBJECT")
    mat = bpy.data.materials.new(o.name)
    mat.use_nodes = True
    o.data.materials.clear()
    o.data.materials.append(mat)
    o.data.polygons.foreach_set("material_index", [0] * len(o.data.polygons))
    nos, liga = mat.node_tree.nodes, mat.node_tree.links.new
    base = nos["Principled BSDF"]
    alvo = nos.new("ShaderNodeTexImage")
    nos.active = alvo
    alta.select_set(True)
    imagens = {}
    for nome, tipo, amostras in (("cor", "DIFFUSE", 2), ("sombra", "AO", 16), ("relevo", "NORMAL", 2)):
        img = imagens[nome] = alvo.image = bpy.data.images.new(f"{o.name}-{nome}", tamanho, tamanho)
        if nome != "cor":
            img.colorspace_settings.name = "Non-Color"
        cena.cycles.samples = amostras
        bpy.ops.object.bake(type=tipo, pass_filter={"COLOR"} if tipo == "DIFFUSE" else set(), use_selected_to_active=True, cage_extrusion=.045, max_ray_distance=.1, margin=5)
    cor, sombra = (np.array(imagens[n].pixels[:], np.float32).reshape(-1, 4) for n in ("cor", "sombra"))
    cor[:, :3] *= np.clip(.42 + .64 * sombra[:, :1], 0, 1)
    imagens["cor"].pixels.foreach_set(cor.ravel())
    bpy.data.images.remove(imagens.pop("sombra"))
    for img in imagens.values():
        img.pack()
    alvo.image = imagens["cor"]
    relevo, normal = nos.new("ShaderNodeTexImage"), nos.new("ShaderNodeNormalMap")
    relevo.image = imagens["relevo"]
    liga(alvo.outputs["Color"], base.inputs["Base Color"])
    liga(relevo.outputs["Color"], normal.inputs["Color"])
    liga(normal.outputs["Normal"], base.inputs["Normal"])
    base.inputs["Roughness"].default_value = .6
    alta.select_set(False)


def pecas(caminho, previa):
    import time
    inicio = time.time()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cena = bpy.context.scene
    cena.world = bpy.data.worlds.new("mundo")
    # Metade do processador, para o computador continuar usável.
    cena.render.threads_mode, cena.render.threads = "FIXED", max(2, (os.cpu_count() or 4) // 2)
    w.materiais()
    for m in w.M.values():
        # A imagem guarda a cor inteira; metal puro sairia escuro.
        m.node_tree.nodes["Principled BSDF"].inputs["Metallic"].default_value = 0
    ambar = w.M["ambar"]
    ambar.name = "Ambar"
    armadura = esqueleto()
    bola, prontos = g.bola, []
    for nivel, nomes in FORMAS.items():
        altas = em_repouso(nivel, armadura)[1]
        w.LEVE, g.bola = True, lambda centro, raio, divisoes=2, *r: bola(centro, raio, 1, *r)
        leves = em_repouso(nivel, armadura)[1]
        w.LEVE, g.bola = False, bola
        for lugar, nome in nomes.items():
            perto, longe, tamanho = TETO[lugar]
            brilho = [o for o in leves[lugar] if o.data.materials[0] == ambar]
            leve = fundir(nome, [o for o in leves[lugar] if o not in brilho])
            antes = triangulos(leve)
            para_fora(leve)
            reduzir(leve, perto)
            para_fora(leve)
            leve.data.set_sharp_from_angle(angle=math.radians(48))
            g.em_triangulos(leve.data)
            alta = fundir("alta", [o for o in altas[lugar] if o.data.materials[0] != ambar])
            para_fora(alta)
            assar(leve, alta, tamanho // (2 if previa else 1))
            if brilho:
                acesa = fundir("brilho", brilho)
                reduzir(acesa, 200)
                acesa.data.uv_layers.new(name="UV")
                leve = fundir(nome, [leve, acesa])
            feitos = [leve]
            if longe:
                de_longe = leve.copy()
                de_longe.data = leve.data.copy()
                bpy.context.scene.collection.objects.link(de_longe)
                de_longe.name = de_longe.data.name = nome + "_longe"
                reduzir(de_longe, longe)
                feitos.append(de_longe)
            for o in feitos:
                g.em_triangulos(o.data)
                o.data.validate()
                if lugar == "mao_d":
                    # A arma não tem osso: a origem dela é a empunhadura.
                    o.data.transform(e.na_mao(1).inverted())
                    o.vertex_groups.clear()
                    o.matrix_world = e.na_mao(1)
                else:
                    o.parent = armadura
                    o.modifiers.new("Esqueleto", "ARMATURE").object = armadura
            prontos += feitos
            print("PECA", nome, antes, [triangulos(o) for o in feitos], round(time.time() - inicio), "s", flush=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in [armadura] + prontos:
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=caminho, export_format="GLB", use_selection=True, export_yup=True, export_animations=False, export_skins=True,
                              export_def_bones=False, export_tangents=True, export_cameras=False, export_lights=False)
    print("SOLDADOS", sum(triangulos(o) for o in prontos), f"{os.path.getsize(caminho) / 1e6:.1f} MB")


# ---- Conferência ----

def quem_faz(nome):
    return "ferro" if nome in ("golpear", "andar_espada", "correr_espada") or "lanca" not in nome and nome != "estocar" else "lanceiro-bronze" if "escudo" in nome or nome == "estocar" else "lanceiro"


VISTAS = (("quina", 48),)


def folha(pasta, nome, tiras, largo=300, alto=330):
    """Junta as fotos numa imagem só, uma tira por linha."""
    tudo = np.ones((alto * len(tiras), largo * 6, 4), np.float32)
    for i, tira in enumerate(tiras):
        for k in range(6):
            caminho = os.path.join(pasta, f"{tira}-{k}.png")
            img = bpy.data.images.load(caminho)
            y = alto * (len(tiras) - 1 - i)
            tudo[y:y + alto, k * largo:(k + 1) * largo] = np.array(img.pixels[:], np.float32).reshape(alto, largo, 4)
            bpy.data.images.remove(img)
            os.remove(caminho)
    img = bpy.data.images.new(nome, largo * 6, alto * len(tiras))
    img.pixels.foreach_set(tudo.ravel())
    img.filepath_raw, img.file_format = os.path.join(pasta, nome + ".png"), "PNG"
    img.save()


def poses(pasta, *so):
    """Uma tira por animação, com seis momentos dela."""
    os.makedirs(pasta, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    w.materiais()
    b.PASTA, b.PREVIA = pasta, False
    cam = b.cenario()
    armadura = esqueleto()
    armadura.hide_render = True
    armadura.animation_data_create()
    animacoes = lista()
    if so:
        animacoes = {n: a for n, a in animacoes.items() if n in so}
    acertar_pulsos(armadura, animacoes)
    corpo = w.gelmo(armadura)
    prontos = {n: vestido(n, armadura, [p.copy() for p in corpo]) for n in {quem_faz(a) for a in animacoes} | ({"lanceiro"} if "estocar" in animacoes else set())}
    tiras = []
    for nome, (funcao, _) in animacoes.items():
        for nivel in (quem_faz(nome),) + (("lanceiro",) if nome == "estocar" else ()):
            for n in prontos:
                bpy.data.collections["Repouso_" + n].hide_render = n != nivel
            for o in prontos[nivel]["mao_d"]:
                o.location.y = RECUO if nome == "estocar" else 0
            armadura.animation_data.action = bpy.data.actions.new(nome)
            for k in range(6):
                t = (0, .18, .34, ACERTA, .62, .82)[k]
                pose = g.Pose(armadura)
                funcao(pose, t)
                pose.gravar(k)
            tiras += [f"{nome}-{nivel}-{vista}" for vista, _ in VISTAS]
            for k in range(6):
                bpy.context.scene.frame_set(k)
                for vista, graus in VISTAS:
                    b.tirar(cam, f"{nome}-{nivel}-{vista}-{k}", (0, .15, .72), graus, 4.6, 1.0, 62, (300, 330))
    for i in range(0, len(tiras), 4):
        folha(pasta, f"folha-{i // 4}", tiras[i:i + 4])
    print("FALTOU", {k: round(v, 3) for k, v in FALTOU.items()})


def animacoes(caminho):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = g.QUADROS_POR_SEGUNDO
    armadura = esqueleto()
    armadura.scale = (g.ESCALA,) * 3
    feitas = lista()
    acertar_pulsos(armadura, feitas)
    g.ANIMACOES = feitas
    acoes = g.animar(armadura)
    print("ANIMOU", len(acoes), "FALTOU", {k: round(v, 3) for k, v in FALTOU.items()})
    # Sem uma malha presa, o jogo não reconhece o esqueleto.
    malha = bpy.data.meshes.new("Ponto")
    malha.from_pydata([(0, 0, 0), (.001, 0, 0), (0, .001, 0)], [], [(0, 1, 2)])
    ponto = bpy.data.objects.new("Ponto", malha)
    bpy.context.collection.objects.link(ponto)
    ponto.vertex_groups.new(name="raiz").add([0, 1, 2], 1, "REPLACE")
    ponto.parent = armadura
    ponto.modifiers.new("Esqueleto", "ARMATURE").object = armadura
    g.exportar(caminho, [armadura, ponto])


if __name__ == "__main__":
    qual, *resto = sys.argv[sys.argv.index("--") + 1:]
    if qual == "poses":
        poses(os.path.abspath(resto[0]), *resto[1:])
    elif qual == "animacoes":
        animacoes(os.path.abspath(resto[0]))
    elif qual == "pecas":
        pecas(os.path.abspath(resto[0]), "previa" in resto)
