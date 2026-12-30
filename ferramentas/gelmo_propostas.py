"""Seis propostas de Gelmo, só para escolher o visual; o jogo não usa. blender -b --factory-startup --python ferramentas/gelmo_propostas.py -- pasta 123456|grupo [amostras]"""
import bpy, bmesh, math, random, sys, os
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
A = sys.argv[sys.argv.index("--")+1:]
SAIDA = A[0]; IDS = [int(c) for c in A[1] if c.isdigit()]; AMOSTRAS = int(A[2]) if len(A) > 2 else 48
V = Vector
GEL, ESC, AMB, PED, PED2, COURO, BRONZE, OLHO = "4fc4b0", "2f9484", "ffb63c", "a9a59b", "85827c", "6e4a30", "b57a3c", "10211f"

def lin(h):
    return tuple((c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4) for c in (int(h[i:i+2], 16)/255 for i in (0, 2, 4)))

def material(nome, cor, rug=.8, metal=0, emi=0, sub=0, alfa=1, coat=0):
    m = bpy.data.materials.new(nome); m.use_nodes = True
    p = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); i = p.inputs
    i["Base Color"].default_value = (*lin(cor), 1); i["Roughness"].default_value = rug; i["Metallic"].default_value = metal
    i["Alpha"].default_value = alfa; i["Coat Weight"].default_value = coat
    if emi: i["Emission Color"].default_value = (*lin(cor), 1); i["Emission Strength"].default_value = emi
    if sub:
        i["Subsurface Weight"].default_value = sub; i["Subsurface Radius"].default_value = (.25, 1, .85); i["Subsurface Scale"].default_value = .09
    if nome in ("g", "e", "p", "p2", "p3"):
        # Mais escuro perto do chão, como a pintura por vértice do jogo.
        N = m.node_tree.nodes; L = m.node_tree.links.new; g = N.new("ShaderNodeNewGeometry"); x = N.new("ShaderNodeSeparateXYZ"); r = N.new("ShaderNodeMapRange"); k = N.new("ShaderNodeMix"); k.data_type = "RGBA"
        r.inputs["From Min"].default_value = .0; r.inputs["From Max"].default_value = 1.1; L(g.outputs["Position"], x.inputs[0]); L(x.outputs["Z"], r.inputs["Value"]); L(r.outputs["Result"], k.inputs["Factor"])
        c = lin(cor); k.inputs[6].default_value = (c[0]*.5, c[1]*.62, c[2]*.72, 1); k.inputs[7].default_value = (*c, 1); L(k.outputs[2], i["Base Color"])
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
            s.add(tubo([om, co, mo], braco)); s.maos.append((l, mo, co)); s.mao(l, mo, co, mao, luva)
    def add(s, bm, M=None):
        if M: bm.transform(M)
        s.gel.append(bm)
    def mao(s, l, m, co, r, mat):
        """Mão grande, de três dedos, meio fechada. Peça separada para não grudar no joelho."""
        g = [bola(m, (r*.72, r*.95, r*.9)), tubo([co.lerp(m, .62), m], [r*.78, r*.8])]
        baixo = (V((0, .8, -.45)) if s.sen else V((0, .1, -1))).normalized(); lado = V((1, 0, 0)) if s.sen else V((0, 1, 0))
        for k in (-1, 0, 1):
            a = m+lado*k*r*.6+baixo*r*.45
            g.append(tubo([a, a+baixo*r*.5, a+baixo*r*.85+(V((0, 0, -r*.3)) if s.sen else V((-l*r*.3, 0, 0)))], [r*.37, r*.36, r*.31], 10))
        d = V((-l*r*.75, 0, r*.1)) if s.sen else V((-l*r*.55, r*.55, r*.05))
        g.append(tubo([m+d*.6, m+d*1.3+V((0, 0, -r*.3))], [r*.35, r*.3], 10)); fundir(g, mat or M_GEL, .011, 5)
        if mat == M_COURO: objeto("punho", tubo([co.lerp(m, .56), co.lerp(m, .68)], [r*.86, r*.9]), mat)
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

# ---------- As seis propostas ----------
def geodo(sen):
    """1. A cabeça é um geodo aberto; o rosto de gelatina mora dentro."""
    c = [(0, -.13, .12, .11), (.0, -.08, .23, .2), (.015, .06, .275, .245), (-.01, .24, .265, .225), (-.05, .42, .235, .195), (-.02, .56, .15, .14), (0, .62, .06, .06)]
    b = Boneco(sen, c, (0, .10, .78), luva=M_COURO)
    b.add(bola((0, .02, -.02), (.24, .22, .235)), b.H); b.pele(M_GEL)
    ce, r = (0, -.03, .03), (.345, .335, .355)
    casca = objeto("casca", pedra(ce, r, 11, 34, (.76, .93)), M_PED, b.H, False, .007)
    cortar(casca, bola((0, .02, -.02), (.25, .25, .25)), b.H); cortar(casca, lascar(bola((0, .3, -.06), (.235, .29, .205), 4), (0, .3, -.06), (.235, .29, .205), 3, 16, (.72, .92)), b.H)
    rnd = random.Random(8)
    for k in range(17):
        a = math.radians(rnd.uniform(-10, 10)-128+k*16); q = V((math.sin(a)*.228, .19-.13*math.sin(a)**2, -.05+math.cos(a)*.205))
        g = rnd.random(); objeto("c", cristal(q, V((math.sin(a)*.35+rnd.uniform(-.2, .2), 1, math.cos(a)*.45+rnd.uniform(-.2, .2))), .05+.075*g, .018+.018*g, k), M_AMB, b.H, False)
    objeto("dorso", pedra((0, -.19, .36), (.24, .12, .2), 5), M_PED2, b.T, False, .007)
    for l in (1, -1): objeto("ombro", pedra((.27*l, -.06, .47), (.13, .145, .1), 7+l), M_PED2, b.T, False, .007)
    b.cinto(.1, M_COURO); b.avental(.1, .2); b.cristal_peito(.3)
    b.olhos(.092, -.045, (.041, .057)); b.boca(-.13, .04, -.008); return b

def gota(sen):
    """2. Gelatina pura: uma gota só, da ponta aos pés, com o cristal flutuando dentro."""
    c = [(0, -.14, .15, .14), (0, -.08, .285, .26), (.015, .07, .345, .315), (0, .25, .315, .285), (-.005, .43, .275, .25), (.03, .6, .262, .245), (.045, .75, .235, .225), (.02, .88, .16, .155), (-.03, .99, .085, .085), (-.1, 1.08, .045, .045), (-.17, 1.115, .02, .02)]
    b = Boneco(sen, c, (0, .04, .66), ombro=(.26, -.02, .33), abre=.385, mao=.115, braco=(.085, .075, .08), perna=.13, q=.3, luva=M_GELT)
    b.pele(M_GELT, alisa=14)
    for i, (p, d, h, r) in enumerate([((0, .05, .1), (0, .1, 1), .3, .09)]+[((x, .06, .13), (x*5, .2, 1), .17, .046) for x in (-.09, .09)]): objeto("nucleo", cristal(p, d, h, r, i), M_NUC, b.T, False)
    for i, (p, r) in enumerate([((.2, .08, .04), .042), ((-.19, .1, .1), .034), ((-.06, .16, -.02), .036), ((.15, .02, .42), .03), ((-.12, .05, .47), .022)]): objeto("seixo", pedra(p, r, i), M_PED2, b.T, False)
    b.olhos(.115, .0, (.043, .064)); b.boca(-.095, .055, -.022); return b

def tatu(sen):
    """3. Placas de pedra das costas à testa, como telhado; cabeça baixa e punhos de pedra."""
    c = [(0, -.13, .12, .11), (0, -.08, .215, .19), (.0, .06, .26, .225), (-.02, .24, .305, .25), (-.05, .42, .325, .25), (-.04, .55, .25, .2), (-.02, .62, .1, .09)]
    b = Boneco(sen, c, (0, .2, .6), ombro=(.3, -.03, .4), abre=.415, mao=.14, braco=(.12, .1, .115), perna=.115, sobe=2)
    b.add(bola((0, 0, 0), (.21, .2, .185)), b.H); b.pele(M_GEL)
    for i, (z0, z1, ab) in enumerate(((-.1, .12, 80), (.05, .28, 88), (.21, .45, 92), (.38, .66, 92))):
        rnd = random.Random(i+3); bm = bmesh.new(); G = []
        for j in range(5):
            u = j/4; z = z1+(z0-z1)*u; y, x, f = em(c, z); linha = []
            fora = .035+.055*u
            if i == 3 and j < 2: x, f, y = max(x, .2 if j else .1), max(f, .19 if j else .1), y+.01
            for k in range(9):
                a = math.radians(180-ab+2*ab*k/8); bico = (.045*(1-abs(k-4)/4) if j == 4 else 0)
                linha.append(bm.verts.new((math.sin(a)*(x+fora)*rnd.uniform(.985, 1.02), y+math.cos(a)*(f+fora+.03*u)*rnd.uniform(.985, 1.02), z-bico)))
            G.append(linha)
        for a, d in zip(G, G[1:]):
            for k in range(8): bm.faces.new((a[k], a[k+1], d[k+1], d[k]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        o = objeto("placa", bm, (M_PED, M_PED3)[i % 2], b.T, False); o.modifiers.remove(o.modifiers["d"])
        s = o.modifiers.new("s", "SOLIDIFY"); s.thickness = .04; s.offset = 0; q = o.modifiers.new("b", "BEVEL"); q.width = .009; q.segments = 2; q.angle_limit = math.radians(35)
    testa = objeto("testa", pedra((0, -.015, .06), (.245, .235, .175), 21, 26, (.78, .93)), M_PED, b.H, False, .007)
    cortar(testa, cubo(Matrix.Translation((0, .02, -.2)) @ Matrix.Rotation(math.radians(12), 4, "X") @ Matrix.Diagonal((1, 1, .52, 1))), b.H)
    for l, m, co in b.maos:
        d = (m-co).normalized(); objeto("punho", pedra(m-d*.075, (.135, .135, .1), 30+l), M_PED2, Matrix(), False, .007)
        objeto("no", pedra(m+V((l*.06, .02 if not b.sen else .05, .0 if not b.sen else .06)), (.075, .1, .075), 33+l), M_PED, Matrix(), False, .006)
    b.cristal_peito(.2, .18, .055); b.olhos(.085, .0, (.036, .046), .35, 12); b.boca(-.085, .05, .014); return b

def laje(sen):
    """4. Chapéu natural de lajes empilhadas; gelatina escorre pela aba."""
    c = [(0, -.14, .15, .13), (.0, -.08, .245, .215), (.02, .05, .29, .27), (.01, .2, .265, .24), (-.03, .36, .24, .215), (-.01, .5, .205, .19), (.02, .58, .12, .12)]
    b = Boneco(sen, c, (0, .08, .62), ombro=(.22, -.04, .37), abre=.355, mao=.12, braco=(.085, .075, .085), q=.31)
    b.add(bola((0, 0, 0), (.24, .225, .21)), b.H); b.add(tubo([(0, -.05, -.22), (0, 0, 0)], [.2, .2]), b.H)
    for i in range(9):
        a = math.radians(-160+i*40); q = V((math.sin(a)*.262, math.cos(a)*.245-.01, .15)); h = (.07, .15, .1)[i % 3]
        if abs(a) < .5: h = .03
        b.add(tubo([q*.75+V((0, 0, .05)), q, q+V((0, 0, -h))], [.055, .046, .03], 10), b.H)
    b.pele(M_GEL, alisa=6)
    for z, rx, ry, h, x, y, s in ((.2, .43, .4, .07, 0, -.02, 1), (.305, .32, .31, .06, .04, -.05, 2), (.395, .2, .19, .055, -.03, -.04, 3)):
        rnd = random.Random(s); n = 9; bm = bmesh.new(); A_ = []; rr = [rnd.uniform(.84, 1.04) for _ in range(n)]
        for dz, k in ((-h, .9), (-h*.3, 1), (h*.6, .98), (h, .88)):
            A_.append([bm.verts.new((x+math.sin(i*math.tau/n+s)*rx*rr[i]*k, y+math.cos(i*math.tau/n+s)*ry*rr[i]*k, z+dz*.8+.014*math.sin(i*2.1+s))) for i in range(n)])
        for a, d in zip(A_, A_[1:]):
            for i in range(n): bm.faces.new((a[i], a[(i+1) % n], d[(i+1) % n], d[i]))
        bm.faces.new(A_[0]); bm.faces.new(A_[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); objeto("laje", bm, (M_PED, M_PED3, M_PED)[s-1], b.H, False, .008)
    for i, (x, y, d, h) in enumerate(((.02, -.03, (.1, .1, 1), .17), (-.055, -.01, (-.5, .1, 1), .11), (.01, -.1, (.3, -.5, 1), .1))): objeto("c", cristal((x-.02, y-.03, .42), d, h, .034, i), M_AMB, b.H, False)
    b.cinto(.03, M_COURO, .03)
    b.cristal_peito(.21, .15, .045); b.olhos(.095, .0, (.042, .056), .45, -6); b.boca(-.1, .045, .003); return b

def barbudo(sen):
    """5. O velho mestre: barba enorme, nariz grande e gorro de pedra."""
    c = [(0, -.13, .12, .11), (0, -.08, .22, .19), (.0, .06, .265, .225), (-.02, .24, .3, .24), (-.06, .42, .315, .235), (-.03, .57, .19, .165), (.02, .64, .1, .1)]
    b = Boneco(sen, c, (0, .09, .74), ombro=(.29, -.06, .42), abre=.4, mao=.135, braco=(.115, .095, .105), luva=M_COURO)
    b.add(bola((0, 0, 0), (.24, .225, .235)), b.H); b.add(tubo([(0, -.06, -.25), (0, -.02, -.05)], [.17, .18]), b.H); b.add(bola((0, .235, -.045), (.08, .075, .066)), b.H); b.pele(M_GEL)
    fios = []
    for x, comp, y in ((0, .58, .2), (-.09, .51, .18), (.09, .52, .18), (-.175, .4, .13), (.175, .39, .13), (-.045, .55, .17), (.045, .54, .17)):
        fios.append(tubo([(x*.85, y-.07, -.08), (x*1.2, y+.02, -.08-comp*.35), (x*1.1, y+.015, -.08-comp*.7), (x*.7, y+.03, -.08-comp)], [.09, .1, .076, .024]))
    for l in (1, -1): fios.append(tubo([(.02*l, .25, -.1), (.1*l, .245, -.12), (.19*l, .19, -.115), (.255*l, .15, -.06)], [.047, .055, .042, .014]))
    if sen:
        for f in fios:
            for v in f.verts:
                w = b.H @ v.co
                if w.z < .4: v.co = b.H.inverted() @ V((w.x*.8, w.y+(.4-w.z)*.35, w.z))
    for f in fios: f.transform(b.H)
    fundir(fios, M_ESC, .011, 4)
    for l in (1, -1): objeto("sob", tubo([(.03*l, .225, .08), (.1*l, .228, .105), (.18*l, .175, .09), (.24*l, .12, .04)], [.034, .043, .036, .013]), M_ESC, b.H)
    g = objeto("gorro", pedra((0, -.03, .055), (.295, .285, .275), 41, 30, (.78, .93)), M_PED, b.H, False, .007)
    cortar(g, cubo(Matrix.Translation((0, .0, -.4)) @ Matrix.Rotation(math.radians(20), 4, "X") @ Matrix.Diagonal((1.2, 1.2, .9, 1))), b.H)
    objeto("crista", pedra((0, -.05, .3), (.075, .21, .06), 44), M_PED2, b.H, False, .006)
    for l in (1, -1): objeto("ombro", pedra((.31*l, -.07, .46), (.135, .15, .105), 47+l), M_PED2, b.T, False, .007)
    objeto("broche", cristal((0, .285 if not sen else .3, -.40 if not sen else -.36), (0, .1, 1), .19, .06), M_AMB, b.H, False)
    b.cinto(.06, M_COURO, .032); b.olhos(.1, .02, (.036, .046), .5, 14); return b

def caldeira(sen):
    """6. Barril vivo: aros de bronze seguram a gelatina e o cristal arde numa janela na barriga."""
    c = [(0, -.13, .2, .18), (0, -.08, .28, .25), (.01, .06, .345, .315), (.01, .2, .355, .325), (0, .34, .325, .295), (0, .45, .27, .25), (.01, .52, .2, .19)]
    b = Boneco(sen, c, (0, .05, .66), ombro=(.3, -.03, .35), abre=.43, mao=.125, braco=(.09, .078, .088), perna=.115, q=.27, luva=M_COURO)
    b.add(bola((0, 0, -.02), (.225, .21, .2)), b.H); b.pele(M_GEL)
    for z, r in ((-.02, .034), (.4, .036)):
        b.cinto(z, M_BRO, r); y, x, f = em(c, z)
        for k in range(12): a = k*math.tau/12+.26; objeto("rebite", bola((math.sin(a)*(x+.03), y+math.cos(a)*(f+.03), z), .014, 2), M_BRO2, b.T)
    y, _, f = em(c, .17); J = b.T @ Matrix.Translation((0, y+f, .17)) @ Matrix.Rotation(math.radians(-90), 4, "X")
    objeto("moldura", aro(0, .135, .135, .045), M_BRO, J); objeto("fundo", bola((0, 0, -.0), (.13, .13, .022)), M_OLHO, J)
    for i, (x, h, r) in enumerate(((0, .19, .046), (-.055, .125, .03), (.058, .14, .032))): objeto("c", cristal((x, .1, .025), (x*2, -1, .1), h, r, i), M_AMB, J, False)
    for k in range(8): a = k*math.tau/8; objeto("rebite", bola((math.sin(a)*.14, math.cos(a)*.14, .045), .013, 2), M_BRO2, J)
    cap = objeto("tampa", pedra((0, -.015, .06), (.26, .25, .21), 61, 26, (.8, .94)), M_PED, b.H, False, .007)
    cortar(cap, cubo(Matrix.Translation((0, 0, -.32)) @ Matrix.Diagonal((1, 1, .8, 1))), b.H)
    objeto("borda", aro(.085, .245, .235, .026, -.01), M_BRO, b.H)
    objeto("cano", tubo([(.14, -.24, .28), (.15, -.35, .38), (.15, -.36, .62)], [.05, .05, .05]), M_BRO, b.T); objeto("bocal", aro(.655, .066, .066, .028), M_BRO2, b.T @ Matrix.Translation((.15, -.36, 0)))
    b.olhos(.09, -.01, (.042, .055)); b.boca(-.095, .06, -.016); return b

MODELOS = [geodo, gota, tatu, laje, barbudo, caldeira]

def cena():
    global M_COURO, M_GEL, M_GELT, M_ESC, M_AMB, M_NUC, M_PED, M_PED2, M_PED3, M_BRO, M_BRO2, M_OLHO, M_BRILHO, cam
    bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene
    M_COURO = material("c", COURO, .75); M_GEL = material("g", GEL, .42, sub=.6); M_GELT = material("gt", "5fd6c2", .25, alfa=.5); M_ESC = material("e", ESC, .45, sub=.4)
    M_AMB = material("a", "ff9d1e", .3, emi=.35); M_NUC = material("n", "ff8c0a", .3, emi=1.9); M_PED = material("p", PED, .9); M_PED2 = material("p2", PED2, .9); M_PED3 = material("p3", "98938a", .9)
    M_BRO = material("b", BRONZE, .38, .85); M_BRO2 = material("b2", "d9a45c", .35, .85); M_OLHO = material("o", OLHO, .15, coat=.5); M_BRILHO = material("br", "ffffff", .3, emi=1.2)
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

if A[1] == "grupo":
    cena(); s = bpy.context.scene; s.render.resolution_x, s.render.resolution_y = 1800, 560
    for i, f in enumerate(MODELOS):
        antes = set(s.objects); f(False); x = (2.5-i)*1.32; giro = Matrix.Translation((x, 0, 0)) @ Matrix.Rotation(math.radians(-22), 4, "Z")
        for o in set(s.objects)-antes: o.matrix_world = giro @ o.matrix_world
        texto(f"{i+1}  {NOMES[i]}", (x, .62, .005), .2, (0, 0, math.pi))
    for o in s.objects:
        if o.type == "LIGHT": o.data.energy *= 3.4; o.location *= 1.7; o.data.size *= 2.5
    cam.data.lens = 62; foto("grupo", (0, 13.2, 4.6), (0, .1, .62))
else:
  for i in IDS:
    for sen in (False, True):
        cena(); MODELOS[i-1](sen)
        if sen: foto(f"{i}_sentado", (-2.5, 3.0, 1.35), (0, .1, .6))
        else: foto(f"{i}_frente", (1.75, 3.7, 1.35), (0, 0, .78)); foto(f"{i}_lado", (-4.05, .55, .95), (0, .0, .78))
    print("MODELO", i)
