"""Terceira rodada de propostas de Gelmo; o jogo não usa. blender -b --factory-startup --python ferramentas/gelmo_propostas_2.py -- pasta 123|maos amostras a|b|c
Cores: a = manchada, b = misturada, c = laranja com detalhes cinza."""
import bpy, bmesh, math, random, sys, os
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
A = sys.argv[sys.argv.index("--")+1:]
PAL = A[3] if len(A) > 3 else "a"; SAIDA = A[0]; IDS = [int(c) for c in A[1] if c.isdigit()]; AMOSTRAS = int(A[2]) if len(A) > 2 else 48
V = Vector
GEL, ESC, AMB, PED, PED2, COURO, BRONZE, OLHO = "8f8b86", "5f8040", "ffb63c", "96979b", "85868c", "5a3a26", "b57a3c", "17130f"
LARANJA, MISTURA = "d0702f", "a18a7c"

def lin(h):
    return tuple((c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4) for c in (int(h[i:i+2], 16)/255 for i in (0, 2, 4)))

def material(nome, cor, rug=.8, metal=0, emi=0, sub=0, alfa=1, coat=0):
    m = bpy.data.materials.new(nome); m.use_nodes = True
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); i = p.inputs
    i["Base Color"].default_value = (*lin(cor), 1); i["Roughness"].default_value = rug; i["Metallic"].default_value = metal
    i["Alpha"].default_value = alfa; i["Coat Weight"].default_value = coat
    if emi: i["Emission Color"].default_value = (*lin(cor), 1); i["Emission Strength"].default_value = emi
    if sub:
        i["Subsurface Weight"].default_value = sub; i["Subsurface Radius"].default_value = (1, .45, .2); i["Subsurface Scale"].default_value = .09
    if nome in ("g", "e", "p", "p2", "p3"):
        # Mais escuro perto do chão, como a pintura por vértice do jogo.
        N = m.node_tree.nodes; L = m.node_tree.links.new; g = N.new("ShaderNodeNewGeometry"); x = N.new("ShaderNodeSeparateXYZ"); r = N.new("ShaderNodeMapRange"); k = N.new("ShaderNodeMix"); k.data_type = "RGBA"
        r.inputs["From Min"].default_value = .0; r.inputs["From Max"].default_value = 1.1; L(g.outputs["Position"], x.inputs[0]); L(x.outputs["Z"], r.inputs["Value"]); L(r.outputs["Result"], k.inputs["Factor"])
        c = lin(cor); base = k.inputs[6]; k.inputs[7].default_value = (*c, 1); L(k.outputs[2], i["Base Color"]); base.default_value = (c[0]*.5, c[1]*.55, c[2]*.55, 1)
        if nome == "g" and PAL == "a":
            # Cinza no tronco e na cabeça, esquentando até o laranja nas mãos e nos pés, com manchas.
            u = N.new("ShaderNodeTexNoise"); u.inputs["Scale"].default_value = 3.6; u.inputs["Detail"].default_value = 3; L(g.outputs["Position"], u.inputs["Vector"])
            q = N.new("ShaderNodeMath"); q.operation = "MULTIPLY_ADD"; q.inputs[1].default_value = 2.1; L(u.outputs[0], q.inputs[0]); L(x.outputs["Z"], q.inputs[2]); L(q.outputs[0], r.inputs["Value"])
            r.inputs["From Min"].default_value = 1.12; r.inputs["From Max"].default_value = 1.95; r.interpolation_type = "SMOOTHSTEP"; base.default_value = (*lin(LARANJA), 1)
        elif nome == "g" and PAL == "c": k.inputs[7].default_value = (*lin("e07c36"), 1); base.default_value = (*lin("b8562a"), 1)
        elif nome == "g": k.inputs[7].default_value = (*lin(MISTURA), 1); base.default_value = (*lin("a8623c"), 1)
    return m

def bola(c, r, sub=3):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
    r = r if hasattr(r, "__len__") else (r,)*3
    for v in bm.verts: v.co = V((v.co.x*r[0]+c[0], v.co.y*r[1]+c[1], v.co.z*r[2]+c[2]))
    return bm

def tubo(ps, rs, lados=14):
    """Tubo suavizado por vários pontos, com pontas redondas."""
    ps = [V(p) for p in ps]; P, R = [], []
    n = len(ps)
    for i in range(n-1):
        a, b, c, d = ps[max(i-1, 0)], ps[i], ps[i+1], ps[min(i+2, n-1)]
        for k in range(6):
            t = k/6
            P.append(.5*((2*b)+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t**3)); R.append(rs[i]+(rs[i+1]-rs[i])*t)
    P.append(ps[-1]); R.append(rs[-1])
    bm = bmesh.new(); aneis = []; u = None
    def anel(p, eixo, r):
        nonlocal u
        u = (eixo.orthogonal() if u is None else u-eixo*u.dot(eixo)).normalized(); w = eixo.cross(u)
        aneis.append([bm.verts.new(p+(u*math.cos(k*math.tau/lados)+w*math.sin(k*math.tau/lados))*r) for k in range(lados)])
    e0 = (P[1]-P[0]).normalized(); e1 = (P[-1]-P[-2]).normalized()
    for g in (75, 45, 20): anel(P[0]-e0*R[0]*math.sin(math.radians(g)), e0, R[0]*math.cos(math.radians(g)))
    for i in range(len(P)): anel(P[i], (P[min(i+1, len(P)-1)]-P[max(i-1, 0)]).normalized(), R[i])
    for g in (20, 45, 75): anel(P[-1]+e1*R[-1]*math.sin(math.radians(g)), e1, R[-1]*math.cos(math.radians(g)))
    for a, b in zip(aneis, aneis[1:]):
        for k in range(lados): bm.faces.new((a[k], a[(k+1) % lados], b[(k+1) % lados], b[k]))
    bm.faces.new(aneis[0][::-1]); bm.faces.new(aneis[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm

def lascar(bm, c, r, sem, cortes=26, fundo=(.80, .95)):
    """Talha facetas grandes e irregulares, como pedra trabalhada."""
    rnd = random.Random(sem); c = V(c); r = r if hasattr(r, "__len__") else (r,)*3
    for _ in range(cortes):
        n = V((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized(); d = rnd.uniform(*fundo)
        for v in bm.verts:
            q = V(((v.co.x-c.x)/r[0], (v.co.y-c.y)/r[1], (v.co.z-c.z)/r[2])); s = q.dot(n)-d
            if s > 0: q -= n*s; v.co = V((q.x*r[0], q.y*r[1], q.z*r[2]))+c
    return bm

def pedra(c, r, sem, cortes=22, fundo=(.78, .94)): return lascar(bola(c, r, 4), c, r, sem, cortes, fundo)

def cristal(base, rumo, h, r, sem=0):
    rumo = V(rumo).normalized(); base = V(base); rnd = random.Random(sem); bm = bmesh.new()
    u = rumo.orthogonal().normalized(); w = rumo.cross(u); g = rnd.random()*6
    def an(z, k): return [bm.verts.new(base+rumo*z+(u*math.cos(a+g)+w*math.sin(a+g))*r*k) for a in (i*math.tau/6 for i in range(6))]
    a, b = an(0, .8), an(h*.62, 1); topo = bm.verts.new(base+rumo*h+u*r*.2)
    for i in range(6): bm.faces.new((a[i], a[(i+1) % 6], b[(i+1) % 6], b[i])); bm.faces.new((b[i], b[(i+1) % 6], topo))
    bm.faces.new(a[::-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); return bm

def aro(z, rx, ry, r, y0=0, arco=(0, 360), n=40):
    ps = [V((math.sin(a)*rx, math.cos(a)*ry+y0, z)) for a in (math.radians(arco[0]+(arco[1]-arco[0])*k/n) for k in range(n+1))]
    bm = bmesh.new(); an = []
    for i, p in enumerate(ps):
        t = (ps[min(i+1, n)]-ps[max(i-1, 0)]).normalized(); fora = t.cross(V((0, 0, 1)))
        an.append([bm.verts.new(p+fora*x*r*.45+V((0, 0, 1))*z_*r) for x, z_ in ((-1, -1), (1, -.8), (1, .8), (-1, 1))])
    for a, b in zip(an, an[1:]):
        for k in range(4): bm.faces.new((a[k], a[(k+1) % 4], b[(k+1) % 4], b[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); return bm

def objeto(nome, bm, mat, M=Matrix(), suave=True, chanfro=0):
    bm.transform(M); me = bpy.data.meshes.new(nome); bm.to_mesh(me); bm.free()
    me.polygons.foreach_set("use_smooth", [suave]*len(me.polygons)); me.materials.append(mat)
    o = bpy.data.objects.new(nome, me); bpy.context.collection.objects.link(o)
    if not suave:
        d = o.modifiers.new("d", "DECIMATE"); d.decimate_type = "DISSOLVE"; d.angle_limit = math.radians(6)
    if chanfro:
        b = o.modifiers.new("b", "BEVEL"); b.width = chanfro; b.segments = 2; b.limit_method = "ANGLE"; b.angle_limit = math.radians(18)
    return o

def cortar(o, bm, M=Matrix(), op="DIFFERENCE"):
    f = objeto("corte", bm, o.data.materials[0], M); f.hide_render = True
    m = o.modifiers.new("c", "BOOLEAN"); m.object = f; m.operation = op; m.solver = "EXACT"
    while o.modifiers[0] != m: bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_move_up(modifier="c")
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="c"); bpy.data.objects.remove(f)

def fundir(bms, mat, voxel=.013, alisa=9):
    j = bmesh.new()
    for bm in bms:
        t = bpy.data.meshes.new("t"); bm.to_mesh(t); bm.free(); j.from_mesh(t); bpy.data.meshes.remove(t)
    o = objeto("gel", j, mat)
    r = o.modifiers.new("r", "REMESH"); r.mode = "VOXEL"; r.voxel_size = voxel; r.use_smooth_shade = True
    s = o.modifiers.new("s", "SMOOTH"); s.factor = .6; s.iterations = alisa
    bpy.context.view_layer.objects.active = o
    for m in ("r", "s"): bpy.ops.object.modifier_apply(modifier=m)
    o["bvh"] = 1; return o


def loft(an, lados=28):
    """Corpo por anéis horizontais (y, z, largura, fundo), alisados entre si: dá a curva das costas."""
    P = [np.array(a, float) for a in an]; n = len(P); L = []
    for i in range(n-1):
        a, b, c, d = P[max(i-1, 0)], P[i], P[i+1], P[min(i+2, n-1)]
        for k in range(5):
            u = k/5; L.append(.5*(2*b+(c-a)*u+(2*a-5*b+4*c-d)*u*u+(3*b-a-3*c+d)*u**3))
    L.append(P[-1]); bm = bmesh.new()
    R = [[bm.verts.new((math.sin(f)*max(q[2], .01), q[0]+math.cos(f)*max(q[3], .01), q[1])) for f in (k*math.tau/lados for k in range(lados))] for q in L]
    for a, b in zip(R, R[1:]):
        for k in range(lados): bm.faces.new((a[k], a[(k+1) % lados], b[(k+1) % lados], b[k]))
    bm.faces.new(R[0]); bm.faces.new(R[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); return bm

def em(an, z):
    """(y, largura, fundo) do corpo na altura z."""
    zs = [a[1] for a in an]; return tuple(float(np.interp(z, zs, [a[k] for a in an])) for k in (0, 2, 3))

def luva(m, d, n, p, r, fecha, mat, pulso=None):
    """d: para onde apontam os dedos; n: para onde olha a palma; p: lado do polegar; fecha: 0 aberta, 1 punho."""
    def mistura(a, b): return [tuple(x+(y-x)*fecha for x, y in zip(i, j)) for i, j in zip(a, b)]
    M = Matrix((n, p, -d)).transposed().to_4x4(); g = []
    dedos = tubo(mistura([(0, 0, -.2), (0, 0, -.75), (.03, 0, -1.2), (.1, 0, -1.55)], [(0, 0, -.2), (.1, 0, -.8), (.62, 0, -.95), (.82, 0, -.4)]), [.44, .45, .43, .36])
    for v in dedos.verts: v.co.y *= 1.75
    polegar = tubo(mistura([(.08, .5, .1), (.2, 1.02, -.2), (.25, 1.3, -.62)], [(.08, .5, .05), (.55, .85, -.35), (1.12, .3, -.62)]), [.36, .34, .29])
    for b in (bola((0, 0, 0), (.62, .86, .82)), dedos, polegar):
        b.transform(Matrix.Translation(m) @ M @ Matrix.Diagonal((r, r, r, 1))); bmesh.ops.recalc_face_normals(b, faces=b.faces); g.append(b)
    if pulso: g.append(tubo([pulso, m], [r*.76, r*.74]))
    return fundir(g, mat, .01, 5)

class Boneco:
    """T leva do espaço do tronco (quadril na origem) ao mundo; H, do espaço da cabeça (centro na origem)."""
    def __init__(s, sentado, corpo, cab, q=.33, ombro=(.25, -.05, .43), abre=.37, mao=.125, braco=(.105, .085, .095), perna=.12, pe=(.118, .165, .085), passo=.15, luva=None, sobe=-13):
        s.sen, s.gel, s.T, s.corpo, s.maos = sentado, [], Matrix.Translation((0, 0, q)), corpo, []
        fundo = corpo[0][1]
        if sentado: s.T = Matrix.Translation((0, -.08, -fundo+.01)) @ Matrix.Rotation(math.radians(-7), 4, "X")
        s.H = s.T @ Matrix.Translation(cab) @ Matrix.Rotation(math.radians(sobe if sentado else -4), 4, "X")
        s.add(loft(corpo), s.T)
        for l in (1, -1):
            om = s.T @ V((ombro[0]*l, ombro[1], ombro[2]))
            if sentado:
                a, j, p = V((.13*l, .0, .15)), V((.2*l, .25, .2)), V((.2*l, .38, .1))
                co, mo = V((l*(abre+.05), om.y+.1, om.z-.2)), V((l*.235, .27, .345))
            else:
                a, j, p = V((passo*.85*l, -.01, q)), V((passo*l, .01, .19)), V((passo*1.05*l, 0, .09))
                co, mo = V((l*(abre+.035), om.y-.01, om.z-.21)), V((l*(abre+.02), .1, om.z-.375))
            s.add(tubo([a, j, p], [perna*1.1, perna, perna*.95])); s.add(bola((p.x, p.y+.055, pe[2]+.002), pe))
            if PAL == "c": objeto("biqueira", pedra((p.x, p.y+.145, .078), (pe[0]*.98, .1, .078), 70+l, 16, (.82, .95)), M_PUNHO, Matrix(), False, .006)
            s.add(tubo([om, co, mo], braco)); s.maos.append((l, mo, co)); s.mao(l, mo, co, mao, luva)
    def add(s, bm, M=None):
        if M: bm.transform(M)
        s.gel.append(bm)
    def mao(s, l, m, co, r, mat):
        """Mão de luva: os dedos são uma peça só, e o polegar abre e fecha contra ela."""
        if s.sen: d, n, p = V((0, .86, -.5)), V((0, -.5, -.86)), V((-l, 0, 0))
        else: d, n, p = V((0, .1, -1)).normalized(), V((-l, 0, 0)), V((0, 1, .1)).normalized()
        luva(m, d, n, p, r, .1 if s.sen else .45, mat or M_GEL, co.lerp(m, .55))
        objeto("punho", tubo([co.lerp(m, .56), co.lerp(m, .74)], [r*1.0, r*1.06], 32), M_PUNHO)
    def pele(s, mat, **k):
        s.obj = fundir(s.gel, mat, **k); bm = bmesh.new(); bm.from_mesh(s.obj.data); s.bvh = BVHTree.FromBMesh(bm); bm.free(); return s.obj
    def sup(s, M, x, z, rumo=(0, -1, 0), longe=1.2):
        r = V(rumo); o = M @ (V((x, 0, z))-r*longe); d = (M.to_3x3() @ r).normalized()
        p, n, _, _ = s.bvh.ray_cast(o, d); inv = M.inverted(); return inv @ p, (inv.to_3x3() @ n).normalized()
    def olhos(s, x, z, r=(.042, .056), palpebra=None, giro=0):
        """palpebra: 0 fecha a metade de cima; valores maiores abrem. giro: inclina para dar teimosia."""
        for l in (1, -1):
            p, n = s.sup(s.H, x*l, z); e = r[0]*.6
            G = s.H @ Matrix.Translation(p-n*e*.35) @ n.to_track_quat("Y", "Z").to_matrix().to_4x4()
            objeto("olho", bola((0, 0, 0), (r[0], e, r[1])), M_OLHO, G)
            objeto("luz", bola((.3*r[0], e*.84, (.05 if palpebra is not None else .4)*r[1]), (r[0]*.25, e*.3, r[0]*.27), 2), M_BRILHO, G)
            if palpebra is not None:
                c = bola((0, 0, 0), (r[0]*1.2, e*1.3, r[1]*1.16), 4); g = math.radians(giro*l)
                bmesh.ops.bisect_plane(c, geom=c.verts[:]+c.edges[:]+c.faces[:], plane_co=(0, 0, r[1]*palpebra), plane_no=(math.sin(g), 0, math.cos(g)), clear_inner=True)
                bmesh.ops.holes_fill(c, edges=[a for a in c.edges if a.is_boundary]); objeto("palpebra", c, M_ESC, G)
    def boca(s, z, larg, curva, r=.008):
        ps = []
        for k in range(7):
            u = k/3-1; p, n = s.sup(s.H, u*larg, z+curva*(1-u*u)); ps.append(p+n*r*.1)
        objeto("boca", tubo(ps, [r*.5, r, r, r, r, r, r*.5], 8), M_OLHO, s.H)
    def cristal_peito(s, z, h=.17, r=.05):
        y, _, f = em(s.corpo, z); objeto("peito", cristal((0, y+f-.02, z-h*.45), (0, .12, 1), h, r), M_AMB, s.T, False)
    def cinto(s, z, mat, r=.026, folga=.012):
        y, x, f = em(s.corpo, z); objeto("cinto", aro(z, x+folga, f+folga, r, y), mat, s.T)
    def avental(s, z, desce, larg=.62):
        """Aba de couro presa no cinto, acompanhando a barriga."""
        bm = bmesh.new(); G = []
        for j in range(7):
            zz = z-desce*j/6; y, x, f = em(s.corpo, max(zz, s.corpo[1][1])); G.append([bm.verts.new((math.sin(a)*(x+.02), y+math.cos(a)*(f+.02), zz)) for a in ((k/5-1)*larg*(1-.12*(j/6)**2) for k in range(11))])
        for a, b in zip(G, G[1:]):
            for k in range(10): bm.faces.new((a[k], b[k], b[k+1], a[k+1]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces); o = objeto("avental", bm, M_COURO, s.T); m = o.modifiers.new("s", "SOLIDIFY"); m.thickness = .018; m.offset = 0

def cubo(M):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); bm.transform(M); return bm

# ---------- Propostas ----------
def rosto_barbudo(b, sen, comp=1., y0=0.):
    """Barba, bigode, sobrancelhas e gorro. A barba para acima do cristal."""
    fios = []
    for x, c, y in ((0, .36, .2), (-.09, .325, .18), (.09, .33, .18), (-.175, .26, .13), (.175, .255, .13), (-.045, .35, .18), (.045, .345, .18)):
        c *= comp; y += y0
        fios.append(tubo([(x*.85, y-.07, -.08), (x*1.25, y+.025, -.08-c*.35), (x*1.2, y+.03, -.08-c*.7), (x*.9, y+.05, -.08-c)], [.09, .1, .078, .026]))
    for l in (1, -1): fios.append(tubo([(.02*l, .25, -.1), (.1*l, .25, -.12), (.19*l, .195, -.125), (.265*l, .15, -.075)], [.048, .057, .044, .015]))
    for f in fios: f.transform(b.H)
    fundir(fios, M_ESC, .011, 4)
    for l in (1, -1): objeto("sob", tubo([(.03*l, .225, .08), (.1*l, .228, .105), (.18*l, .175, .09), (.24*l, .12, .04)], [.034, .043, .036, .013]), M_ESC, b.H)
    g = objeto("gorro", pedra((0, -.03, .055), (.295, .285, .275), 41, 30, (.78, .93)), M_PED, b.H, False, .007)
    cortar(g, cubo(Matrix.Translation((0, .0, -.4)) @ Matrix.Rotation(math.radians(20), 4, "X") @ Matrix.Diagonal((1.2, 1.2, .9, 1))), b.H)
    objeto("crista", pedra((0, -.05, .3), (.075, .21, .06), 44), M_PED2, b.H, False, .006)
    b.olhos(.1, .02, (.036, .046), .5, 14)

def cabeca_nariz(b, r=(.24, .225, .235)):
    b.add(bola((0, 0, 0), r), b.H); b.add(bola((0, .235, -.045), (.08, .075, .066)), b.H)

def barbudo(sen):
    """1. O velho mestre: barba verde, nariz grande, gorro de pedra e cristal no peito."""
    c = [(0, -.13, .12, .11), (0, -.08, .22, .19), (.0, .06, .275, .235), (-.015, .24, .305, .25), (-.06, .42, .315, .235), (-.03, .57, .19, .165), (.02, .64, .1, .1)]
    b = Boneco(sen, c, (0, .09, .76), ombro=(.29, -.06, .42), abre=.39, mao=.125, braco=(.115, .095, .1))
    cabeca_nariz(b); b.add(tubo([(0, -.06, -.25), (0, -.02, -.05)], [.17, .18]), b.H); b.pele(M_GEL)
    rosto_barbudo(b, sen)
    for l in (1, -1): objeto("ombro", pedra((.31*l, -.07, .46), (.135, .15, .105), 47+l), M_PED2, b.T, False, .007)
    y, _, f = em(c, .172); J = b.T @ Matrix.Translation((0, y+f, .172)) @ Matrix.Rotation(math.radians(-90), 4, "X")
    objeto("engaste", aro(0, .062, .088, .02), M_BRO, J); b.cristal_peito(.172, .19, .054)
    b.cinto(.05, M_COURO, .032); return b

def barril(sen, cab, **k):
    c = [(0, -.13, .2, .18), (0, -.08, .28, .25), (.01, .06, .345, .315), (.01, .2, .355, .325), (0, .34, .325, .295), (0, .45, .27, .25), (.01, .52, .2, .19)]
    b = Boneco(sen, c, cab, ombro=(.3, -.03, .35), abre=.42, mao=.118, braco=(.09, .078, .088), perna=.115, q=.28, **k); return b, c

def ferragens(b, c, zj=.17):
    for z, r in ((-.02, .034), (.4, .036)):
        b.cinto(z, M_BRO, r); y, x, f = em(c, z)
        for k in range(12): a = k*math.tau/12+.26; objeto("rebite", bola((math.sin(a)*(x+.03), y+math.cos(a)*(f+.03), z), .014, 2), M_BRO2, b.T)
    y, _, f = em(c, zj); J = b.T @ Matrix.Translation((0, y+f, zj)) @ Matrix.Rotation(math.radians(-90), 4, "X")
    objeto("moldura", aro(0, .13, .13, .045), M_BRO, J); objeto("fundo", bola((0, 0, -.0), (.125, .125, .022)), M_OLHO, J)
    for i, (x, h, r) in enumerate(((0, .19, .046), (-.055, .125, .03), (.058, .14, .032))): objeto("c", cristal((x, .1, .025), (x*2, -1, .1), h, r, i), M_AMB, J, False)
    for k in range(8): a = k*math.tau/8; objeto("rebite", bola((math.sin(a)*.135, math.cos(a)*.135, .045), .013, 2), M_BRO2, J)
    objeto("cano", tubo([(.14, -.24, .28), (.15, -.35, .38), (.15, -.36, .62)], [.05, .05, .05]), M_BRO, b.T); objeto("bocal", aro(.655, .066, .066, .028), M_BRO2, b.T @ Matrix.Translation((.15, -.36, 0)))

def caldeira(sen):
    """2. Barril vivo: aros de bronze seguram o corpo e o cristal arde numa janela."""
    b, c = barril(sen, (0, .05, .66)); b.add(bola((0, 0, -.02), (.225, .21, .2)), b.H); b.pele(M_GEL); ferragens(b, c)
    cap = objeto("tampa", pedra((0, -.015, .06), (.26, .25, .21), 61, 26, (.8, .94)), M_PED, b.H, False, .007)
    cortar(cap, cubo(Matrix.Translation((0, 0, -.32)) @ Matrix.Diagonal((1, 1, .8, 1))), b.H); objeto("borda", aro(.085, .245, .235, .026, -.01), M_BRO, b.H)
    b.olhos(.09, -.01, (.042, .055)); b.boca(-.095, .06, -.016); return b

def fusao(sen):
    """3. O velho mestre com o corpo de caldeira."""
    b, c = barril(sen, (0, .09, .71)); cabeca_nariz(b); b.add(tubo([(0, -.05, -.25), (0, -.02, -.05)], [.17, .18]), b.H); b.pele(M_GEL)
    ferragens(b, c, .145); rosto_barbudo(b, sen, .92, .03); return b

MODELOS = [barbudo, caldeira, fusao]

def cena():
    global M_PUNHO, M_COURO, M_GEL, M_GELT, M_ESC, M_AMB, M_NUC, M_PED, M_PED2, M_PED3, M_BRO, M_BRO2, M_OLHO, M_BRILHO, cam
    bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene
    M_COURO = material("c", COURO, .75); M_GEL = material("g", GEL, .42, sub=.3); M_GELT = material("gt", "5fd6c2", .25, alfa=.5); M_ESC = material("e", ESC, .45, sub=.15)
    M_AMB = material("a", "ff9d1e", .3, emi=.35); M_NUC = material("n", "ff8c0a", .3, emi=1.9); M_PED = material("p", PED, .9); M_PED2 = material("p2", PED2, .9); M_PED3 = material("p3", "8c8d92", .9)
    cinza = PAL == "c"; M_BRO = material("b", "85888f" if cinza else BRONZE, .45, .6 if cinza else .85); M_BRO2 = material("b2", "b9bcc2" if cinza else "d9a45c", .4, .6 if cinza else .85); M_PUNHO = material("pu", "787a81" if cinza else COURO, .8); M_OLHO = material("o", OLHO, .15, coat=.5); M_BRILHO = material("br", "ffffff", .3, emi=1.2)
    s.render.film_transparent = True; s.render.engine = "CYCLES"; s.cycles.samples = AMOSTRAS; s.cycles.use_denoising = True; s.cycles.transparent_max_bounces = 12
    s.render.resolution_x, s.render.resolution_y = 560, 660; s.view_settings.view_transform = "Khronos PBR Neutral"
    w = bpy.data.worlds.new("w"); s.world = w; w.use_nodes = True; f = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND"); f.inputs[0].default_value = (*lin("d8d3c8"), 1); f.inputs[1].default_value = .55
    me = bpy.data.meshes.new("chao"); R = 40; pts = []; fs = []
    perfil = [(-R, 0), (R, 0)]
    for y, z in perfil: pts += [(-R, -y, z), (R, -y, z)]
    fs = [(2*i, 2*i+1, 2*i+3, 2*i+2) for i in range(len(perfil)-1)]; me.from_pydata(pts, [], fs); me.materials.append(material("chao", "b9b2a4", .95)); o = bpy.data.objects.new("chao", me); o.is_shadow_catcher = True; s.collection.objects.link(o)
    for n, e, cor, tam, pos in (("chave", 150, "fff0d8", 1.6, (2.6, 3, 3.6)), ("enche", 45, "cfe2ff", 3, (-3.4, 2.4, 1.8)), ("contra", 140, "bfe8ff", 1.4, (-1.8, -2.8, 3))):
        l = bpy.data.objects.new(n, bpy.data.lights.new(n, "AREA")); l.data.energy, l.data.color, l.data.size = e, lin(cor), tam; l.location = pos
        l.rotation_euler = (V((0, 0, .7))-l.location).to_track_quat("-Z", "Y").to_euler(); s.collection.objects.link(l)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); cam.data.lens = 70; s.collection.objects.link(cam); s.camera = cam

def foto(nome, pos, alvo):
    cam.location = pos; cam.rotation_euler = (V(alvo)-cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.render.filepath = f"{SAIDA}/{nome}.png"; bpy.ops.render.render(write_still=True)


NOMES = ["Geodo", "Gota", "Tatu", "Laje", "Barbudo", "Caldeira"]
def texto(s, pos, tam, rot):
    c = bpy.data.curves.new("t", "FONT"); c.body = s; c.size = tam; c.align_x = "CENTER"; o = bpy.data.objects.new("txt", c); bpy.context.collection.objects.link(o)
    o.location = pos; o.rotation_euler = rot; m = material("txt", "2b2f33", 1); c.materials.append(m); o.visible_shadow = False


if A[1] == "maos":
    cena(); s = bpy.context.scene; s.render.resolution_x, s.render.resolution_y = 1680, 520; M_PELE = material("mao", "c9793f", .5, sub=.2)
    for i, (f, n) in enumerate(((0, "aberta"), (.5, "meio fechada"), (1, "fechada"))):
        x = (1-i)*.95; m = V((x, 0, .62)); luva(m, V((0, 0, -1)), V((-.35, .94, 0)).normalized(), V((-.94, -.35, 0)).normalized(), .24, f, M_PELE, m+V((0, 0, .34))); objeto("punho", tubo([m+V((0, 0, .2)), m+V((0, 0, .36))], [.22, .235], 40), M_COURO)
        texto(n, (x, .75, .005), .12, (0, 0, math.pi))
    cam.data.lens = 50; foto("maos", (0, 4.6, 1.5), (0, .1, .44))
else:
  for i in IDS:
    for sen in ((False, True) if PAL != "b" else (False,)):
        cena(); MODELOS[i-1](sen)
        if sen: foto(f"n{i}_sentado_{PAL}", (-2.5, 3.0, 1.35), (0, .1, .6))
        else:
            foto(f"n{i}_frente_{PAL}", (1.75, 3.7, 1.35), (0, 0, .78))
            if PAL != "b": foto(f"n{i}_lado_{PAL}", (-4.05, .55, .95), (0, .0, .78))
    print("MODELO", i)
