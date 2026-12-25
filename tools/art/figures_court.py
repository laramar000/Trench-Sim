# The Court's figures (docs/art-pipeline.md), run inside make_figures.py: its names (M, add, module, human_body, psx_lit ...) are at
# hand, and what a figure sets (PAINT, TEX_SIZES ...) is make_figures.py's own. Original designs. Built with empty hands: the page
# gives each what it carries (web/src/anim/loadout.ts). ct_ marks what the figures share.
from mathutils import noise as _nz
_V = Vector
Z3 = _V((0, 0, 1))
CT_FN = {}      # a painter for each material: fn(p, n, ao, e) -> colour; e: how far the nearest hard edge is, in metres
CT_EDGES = []   # the parts whose hard edges are worn
CT_C = {}       # the figure's palette
CT_HEX = dict(iron="26262a", irond="121215", ironl="4a4a50", bare="8a8a8c", bared="4c4b4c", rust="4a2a1c", rustd="2c1a14", gold="835628", goldd="432a14", goldl="c89458",
              ember="ff6a1c", emberl="ffd070", emberd="8a1c08", bone="b8aa88", boned="6e6148", bonel="e2d6b4", skin="8a7f80", skind="4a4048", skinl="b0a49e", hide="4a3a2e", hided="261c17", hidel="6e5844",
              cloth="2c2228", clothd="151014", clothl="463840", horn="2a2422", hornd="100e0d", hornl="6a5c4c", soot="0e0c0c", ink="0a0808", mud="2e261e", blood="5a100c", bloodd="300806",
              web="4e2a26", webd="24110f", webl="7c4a3a", leather="34241a", leatherd="1c130e", leatherl="543c2a", marble="b4aca0", marbled="6c645e", marblel="e0d8c8", steel="5a5b5e", ghost="8fd0e4", ghostl="e6f8ff", ghostd="3a6c80")


def ct_begin(tex=1024, body=60000, **colours):
    global BODY_BUDGET, TEX_SIZES, PAINT
    BODY_BUDGET = body
    TEX_SIZES = {n: tex for n in ("Body", "Chest", "Pauldrons", "Back", "Helmet", "Robe", "Hip", "Limbs", "Tail")}
    CT_C.update(psx_palette(**{**CT_HEX, **colours}))
    tree = []

    def paint(m, p, n, ao, tx, ty):
        fn = CT_FN.get(m.split(".")[0])
        if fn is None: return psx_lit(CT_C["iron"], n, ao, p=p)
        if not tree: tree.append(ct_edge_tree())
        return fn(p, n, ao, tree[0].find(p)[2] if tree[0] else 1.0)
    PAINT = paint


def ct_edge_tree():
    from mathutils.kdtree import KDTree
    pts = []
    for vs, es in CT_EDGES:
        for a, b in es:
            k = max(1, int((vs[b] - vs[a]).length / 0.004)); pts += [vs[a].lerp(vs[b], i / k) for i in range(k + 1)]
    if not pts: return None
    t = KDTree(len(pts))
    for i, p in enumerate(pts): t.insert(p, i)
    t.balance(); return t


def ct_mat(fn, name=None):
    k = name or f"ct{len(CT_FN)}"; M[k] = mat(k, "404040"); CT_FN[k] = fn; return k


# ---- shapes ----
def ct_solid(vs, fs, m, bone=None, sharp=38, worn=True, flat=False):
    me = bpy.data.meshes.new("ct"); me.from_pydata([tuple(v) for v in vs], [], fs)
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if worn and m not in ("accent", "accentcloth"):
        c = math.cos(math.radians(max(sharp, 34)))
        es = [(e.verts[0].index, e.verts[1].index) for e in bm.edges if len(e.link_faces) != 2 or e.link_faces[0].normal.dot(e.link_faces[1].normal) < c]
        CT_EDGES.append(([_V(v) for v in vs], es))
    bm.to_mesh(me); bm.free()
    for f in me.polygons: f.use_smooth = not flat
    me.set_sharp_from_angle(angle=math.radians(sharp))
    o = bpy.data.objects.new("ct", me); scn.collection.objects.link(o); add(o, m)
    return ride(o, bone) if bone else o


def ct_loft(rings, m, bone=None, caps=(True, True), sharp=38, worn=True):
    n = len(rings[0]); vs = [_V(p) for r in rings for p in r]
    fs = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(len(rings) - 1) for i in range(n)]
    for on, k in zip(caps, (0, len(rings) - 1)):
        if on: vs.append(sum((_V(p) for p in rings[k]), _V()) / n); fs += [(k * n + i, k * n + (i + 1) % n, len(vs) - 1) for i in range(n)]
    return ct_solid(vs, fs, m, bone, sharp, worn)


def ct_frame(a, b, front=_V((0, -1, 0))):   # along a limb: (axis, across, the way its front faces)
    d = (b - a).normalized(); f = front - d * front.dot(d)
    if f.length < 1e-3: f = d.orthogonal()
    f.normalize(); return d, f.cross(d).normalized(), f


def ct_turned(a, b, prof, m, bone=None, seg=18, front=_V((0, -1, 0)), caps=(True, True), wide=1.0, sharp=38, beak=0.0):
    # turned round a limb: prof = [(metres from a, radius)]; wide: broader across than deep; beak: drawn out to an edge at the front
    d, s, f = ct_frame(a, b, front)
    def ring(t, r): return [a + d * t + (s * math.sin(q) * wide + f * math.cos(q) * (1 + beak * max(0.0, math.cos(q)) ** 5)) * r for q in (2 * math.pi * i / seg for i in range(seg))]
    return ct_loft([ring(t, r) for t, r in prof], m, bone, caps, sharp)


def ct_line(pts, sub=4, closed=False):   # Catmull-Rom through points (or tuples of numbers)
    pts = [_V(p) for p in pts]; out = []; n = len(pts)
    for i in range(n if closed else n - 1):
        g = (lambda k: pts[k % n]) if closed else (lambda k: pts[max(0, min(n - 1, k))])
        p0, p1, p2, p3 = g(i - 1), g(i), g(i + 1), g(i + 2)
        out += [0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3) for t in (k / sub for k in range(sub))]
    return out if closed else out + [pts[-1]]


def ct_tube(pts, radii, m, bone=None, sides=8, sub=4, up=None, flat=1.0, worn=False, sharp=60, bumps=None):
    # a smooth tapering body through pts; flat: how much of its width its height is; bumps(j, angle) -> factor
    line = ct_line(pts, sub); rs = ct_line([(r, 0, 0) for r in radii], sub); side = None; rings = []
    for i, p in enumerate(line):
        d = (line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized()
        if side is None: side = d.cross(up or (Z3 if abs(d.z) < 0.9 else _V((0, -1, 0))))
        side = (side - d * side.dot(d)).normalized(); w = side.cross(d)
        rings.append([p + (side * math.cos(q) + w * math.sin(q) * flat) * max(0.0008, rs[i].x) * (bumps(i, q) if bumps else 1) for q in (2 * math.pi * k / sides for k in range(sides))])
    ct_loft(rings, m, bone, sharp=sharp, worn=worn); return line


def ct_bead(pts, r, m, bone=None, closed=True, sides=5):   # a rolled rim along points
    n = len(pts); rings = []
    for i in range(n):
        q0, q1 = (pts[i - 1], pts[(i + 1) % n]) if closed else (pts[max(i - 1, 0)], pts[min(i + 1, n - 1)])
        d = (q1 - q0).normalized(); u = d.orthogonal() if abs(d.z) > 0.95 else d.cross(Z3); u.normalize(); w = d.cross(u)
        rings.append([pts[i] + (u * math.cos(2 * math.pi * k / sides) + w * math.sin(2 * math.pi * k / sides)) * r for k in range(sides)])
    if closed: rings.append(rings[0])
    return ct_loft(rings, m, bone, caps=(not closed, not closed), sharp=80, worn=False)


def ct_studs(at, m, bone=None, r=0.0105):   # dome-headed rivets: at = [(point, outward)]
    vs, fs = [], []
    for p, n in at:
        n = n.normalized(); u = n.orthogonal().normalized(); w = n.cross(u); k = len(vs)
        for h, q in ((-0.3, 1.0), (0.45, 0.8)): vs += [p + n * r * h + (u * math.cos(2 * math.pi * i / 5) + w * math.sin(2 * math.pi * i / 5)) * r * q for i in range(5)]
        vs.append(p + n * r * 0.8)
        fs += [(k + i, k + (i + 1) % 5, k + 5 + (i + 1) % 5, k + 5 + i) for i in range(5)] + [(k + 5 + i, k + 5 + (i + 1) % 5, k + 10) for i in range(5)]
    return ct_solid(vs, fs, m, bone, 80, worn=False) if at else None


def ct_block(c, size, m, bone=None, ax=None, bevel=0.012):
    bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object
    R = Matrix((ax[0], ax[1], ax[2])).transposed() if ax else Matrix.Identity(3)
    for v in o.data.vertices: v.co = R @ _V([v.co[i] * size[i] for i in range(3)]) + c
    o.data.update(); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect='EDGES')
    vs = [v.co.copy() for v in bm.verts]; fs = [tuple(v.index for v in f.verts) for f in bm.faces]; bm.free(); bpy.data.objects.remove(o)
    return ct_solid(vs, fs, m, bone, 30)


def ct_sheet(P, nu, nv, m, bone=None, thick=0.012, sharp=50, worn=True, inward=None):
    # a plate or a cloth: P(u, v), u and v 0..1, given thickness to the side away from `inward` (a point within) and closed at its rim
    g = [[_V(P(i / nu, j / nv)) for i in range(nu + 1)] for j in range(nv + 1)]; N = nu + 1
    ns = [[None] * N for _ in g]
    for j in range(nv + 1):
        for i in range(N):
            a = g[j][min(i + 1, nu)] - g[j][max(i - 1, 0)]; b = g[min(j + 1, nv)][i] - g[max(j - 1, 0)][i]; k = a.cross(b)
            ns[j][i] = k.normalized() if k.length > 1e-12 else _V((0, 0, 0))
    mid = ns[nv // 2][nu // 2]
    if inward is not None and mid.dot(g[nv // 2][nu // 2] - _V(inward)) < 0: ns = [[-n for n in r] for r in ns]
    vs = [g[j][i] + ns[j][i] * thick for j in range(nv + 1) for i in range(N)] + [g[j][i] for j in range(nv + 1) for i in range(N)]; k = N * (nv + 1)
    fs = [(j * N + i, j * N + i + 1, (j + 1) * N + i + 1, (j + 1) * N + i) for j in range(nv) for i in range(nu)]
    fs += [tuple(x + k for x in reversed(f)) for f in fs]
    rim = [(0, i) for i in range(nu)] + [(j, nu) for j in range(nv)] + [(nv, i) for i in range(nu, 0, -1)] + [(j, 0) for j in range(nv, 0, -1)]
    e = [j * N + i for j, i in rim]; fs += [(a, b, b + k, a + k) for a, b in zip(e, e[1:] + e[:1])]
    o = ct_solid(vs, fs, m, bone, sharp, worn)
    return o, [vs[x] for x in e], g


def ct_horn(pts, r0, m=None, bone=None, sides=8, ribs=26, sub=5, tip=0.001, flat=1.0, colour="horn", power=0.8):
    # a horn or a claw: ringed near its root, polished at the point
    from mathutils.kdtree import KDTree
    n = len(pts); line = ct_line(pts, 24); long = [0.0]; near = KDTree(len(line))
    for a, b in zip(line, line[1:]): long.append(long[-1] + (b - a).length)
    for i, q in enumerate(line): near.insert(q, i)
    near.balance()

    def paint(p, nn, ao, e):
        s = long[near.find(p)[1]] / long[-1]; C = CT_C
        w = math.sin(s * ribs * 2 * math.pi + 1.5 * _nz.noise(p * 40))
        if s < 0.75 and w < -0.6: return psx_lit(C[colour + "d"], nn, ao, p=p)
        c = C[colour].lerp(C[colour + "l"], sstep(s * 1.3 - 0.3)) if nn.dot(PSX_LIGHT) > -0.1 else C[colour + "d"].lerp(C[colour], s)
        return psx_lit(c, nn, ao, metal=s > 0.5, p=p)
    radii = [r0 * (1 - i / (n - 1)) ** power + tip for i in range(n)]
    return ct_tube(pts, radii, m or ct_mat(paint), bone, sides, sub, flat=flat)


def ct_fist(s, m, bone, k=1.0, grip=_V((0, -1, 0)), claws=None, seg=6, colour="horn"):
    # a closed hand round what the page will put in it: the back of the hand outward, four curled fingers, a thumb across them
    wr = JOINTS[f"wrist.{s}"]; d = FISTS[s][1]; x = 1 if s == "L" else -1
    g = (grip - d * grip.dot(d)).normalized(); n = g.cross(d) * 1.0
    if n.x * x < 0: n = -n
    at = lambda dd, nn, gg=0.0: wr + (d * dd + n * nn + g * gg) * k
    rings = []
    for dd, off, th, w in ((-0.03, 0.0, 0.030, 0.034), (0.0, 0.010, 0.026, 0.037), (0.04, 0.020, 0.019, 0.044), (0.078, 0.020, 0.016, 0.046), (0.092, 0.012, 0.010, 0.040)):
        rings.append([at(dd, off + th * math.sin(q), w * math.copysign(abs(math.cos(q)) ** 0.7, math.cos(q))) for q in (2 * math.pi * i / 10 for i in range(10))])
    ct_loft(rings, m, bone, sharp=50, worn=False)
    for i in range(4):
        y = (i - 1.5) * 0.0225; r = 0.0125 if i in (1, 2) else 0.0115
        path = [at(0.074, 0.020, y), at(0.098, 0.004, y * 0.98), at(0.092, -0.026, y * 0.95), at(0.058, -0.040, y * 0.92), at(0.034, -0.030, y * 0.9)]
        ct_tube(path, [r * k, r * 1.08 * k, r * k, r * 0.95 * k, r * 0.7 * k], m, bone, seg, 2)
        if claws: ct_horn([at(0.044, -0.040, y * 0.9), at(0.018, -0.044, y * 0.88), at(-0.002, -0.034, y * 0.86)], 0.0085 * k, claws, bone, 5, 3, 2, colour=colour)
    ct_tube([at(0.004, 0.006, 0.036), at(0.036, -0.012, 0.054), at(0.070, -0.040, 0.046), at(0.078, -0.050, 0.022)], [0.015 * k, 0.015 * k, 0.013 * k, 0.008 * k], m, bone, seg, 2)
    if claws: ct_horn([at(0.074, -0.049, 0.026), at(0.076, -0.056, 0.004), at(0.070, -0.054, -0.014)], 0.0085 * k, claws, bone, 5, 3, 2, colour=colour)


def ct_chain(pts, r, m, bone=None, step=None, n=7):   # links of round iron, every other turned
    line = ct_line(pts, 6); step = step or r * 5.2; at = [line[0]]
    for q in line[1:]:
        while (q - at[-1]).length >= step: at.append(at[-1] + (q - at[-1]).normalized() * step)
    vs, fs = [], []
    for i, (a, b) in enumerate(zip(at, at[1:])):
        d = (b - a).normalized(); u = (d.cross(Z3) if abs(d.z) < 0.9 else d.cross(_V((1, 0, 0)))).normalized(); w = d.cross(u); side = u if i % 2 else w; other = d.cross(side); c = (a + b) / 2; L = step * 0.72; k = len(vs)
        for j in range(n):
            q = 2 * math.pi * j / n; o = d * math.cos(q) * L + side * math.sin(q) * r * 1.75; out = (d * math.cos(q) + side * math.sin(q)).normalized()
            vs += [c + o + (out * math.cos(h) + other * math.sin(h)) * r * 0.70 for h in (0.5, 2.594, 4.689)]
        fs += [(k + j * 3 + h, k + j * 3 + (h + 1) % 3, k + ((j + 1) % n) * 3 + (h + 1) % 3, k + ((j + 1) % n) * 3 + h) for j in range(n) for h in range(3)]
    return ct_solid(vs, fs, m, bone, 80, worn=False)


def ct_wing(sx, S, E, W, tips, B, bones, web, bone="chest", r=0.03, sag=0.16, ragged=0.05, billow=0.05, claw=None, seed=1, rows=10, cols=7):
    # a bat's wing: shoulder S, elbow E, wrist W, the tips of its fingers (the leading one first), B where the web joins the back;
    # each web sags between two fingers, its free edge scalloped and torn
    ct_tube([S, S.lerp(E, 0.45) + _V((0, 0.012, 0.02)), E], [r * 1.35, r * 1.2, r * 0.95], bones, bone, 8, 4); sphere(tuple(E), r * 1.02, bones, seg=8, rings=6); ride(bpy.context.object, bone)
    ct_tube([E, E.lerp(W, 0.5) + _V((0.015 * sx, 0.01, 0)), W], [r * 0.95, r * 0.72, r * 0.66], bones, bone, 8, 4); sphere(tuple(W), r * 0.82, bones, seg=8, rings=6); ride(bpy.context.object, bone)
    out = (W - E).normalized()
    ct_horn([W, W + out * 0.07 + _V((0, -0.02, 0.05)), W + out * 0.09 + _V((0, -0.08, 0.07))], r * 0.62, claw, bone, 6, 4, 3)
    curves = []
    for t in tips:
        bow = (t - W).cross(_V((0, 1, 0))).normalized() * (0.09 * (t - W).length) * (1 if sx > 0 else -1)
        c = [W, W.lerp(t, 0.35) + bow, W.lerp(t, 0.7) + bow * 0.8, t]; curves.append(ct_line(c, 8)); ct_tube(c, [r * 0.52, r * 0.42, r * 0.3, r * 0.08], bones, bone, 6, 4)
    curves.append(ct_line([E.lerp(S, 0.05), E.lerp(B, 0.35) + _V((0.02 * sx, 0.02, 0)), E.lerp(B, 0.75), B], 8))   # the last web runs down to the back
    n = len(curves[0]) - 1; back = _V((0, 1, 0))
    for k in range(len(curves) - 1):
        a, b = curves[k], curves[k + 1]; last = k == len(curves) - 2
        def P(u, v, a=a, b=b, last=last, k=k):
            f = (1 - sag * math.sin(math.pi * u) ** 0.8) * v
            if v > 0.999: f -= ragged * abs(_nz.noise(_V((u * 6.5 + k * 3.1, seed * 2.7, 0.3)))) * 1.8 * math.sin(math.pi * u) ** 0.5
            i = f * n; j = min(n - 1, int(i)); t = i - j; pa = a[j].lerp(a[j + 1], t)
            if last: pb = (W.lerp(E, min(1, f * 3))) if f < 1 / 3 else b[min(n, int((f - 1 / 3) * 1.5 * n))].lerp(b[min(n, int((f - 1 / 3) * 1.5 * n) + 1)], (f - 1 / 3) * 1.5 * n % 1)
            else: pb = b[j].lerp(b[j + 1], t)
            return pa.lerp(pb, u) + back * (billow * math.sin(math.pi * u) * math.sin(math.pi * min(1.0, f * 0.85 + 0.1)))
        ct_sheet(P, cols, rows, web, bone, thick=0.005, sharp=70)
    return curves


# ---- the paints ----
def ct_glow(k=1.0):   # coals: a black crust split by fire (the fire's texels light themselves: four values)
    def f(p, n, ao, e):
        v = abs(_nz.noise(p * 17) + 0.35 * _nz.noise(p * 46)); C = CT_C
        if v < 0.075 * k: return (*C["emberl"], 1.0)
        if v < 0.17 * k: return (*C["ember"], 1.0)
        if v < 0.27 * k: return (*C["emberd"], 1.0)
        return C["emberd"].lerp(C["soot"], 0.65 if v < 0.4 else 0.9)
    return f


def ct_plate(tone="iron", trim_=None, mud=0.45, rust=0.10, wear=1.0, cracks=0.0, etch=0.0):
    # forged plate: soot-black, worn bright along its edges, streaked, dented; trim_: a border of another metal along the edges;
    # cracks: veins of fire; etch: a pattern bitten into it
    def f(p, n, ao, e):
        C = CT_C; s = n.dot(PSX_LIGHT) + 0.1 * _nz.noise(p * 24); w = _nz.noise(p * 26); fine = _nz.noise(p * 95)
        if cracks:
            v = abs(_nz.noise(p * 5.2 + _V((3, 9, 2))) + 0.35 * _nz.noise(p * 15))
            if v < 0.022 * cracks and _nz.noise(p * 2.6 + _V((7, 1, 4))) > -0.05: return (*(C["emberl"] if v < 0.009 * cracks else C["ember"]), 1.0)
            if v < 0.05 * cracks and _nz.noise(p * 2.6 + _V((7, 1, 4))) > -0.05: return C["emberd"].lerp(C["soot"], 0.55)
        if e < (0.003 + 0.0045 * w) * wear: return psx_lit(C["bare"] if s > 0.05 else C["bared"], n, ao, metal=True, p=p)
        if trim_ and e < 0.017:
            if e > 0.0145: return C["ink"]
            return psx_lit(C[trim_ + "l"] if s > 0.45 else (C[trim_] if s > -0.25 and w > -0.45 else C[trim_ + "d"]), n, ao, metal=True, p=p)
        if e < 0.03 and _nz.noise(p * 60 + _V((3, 1, 7))) > 0.44 + e * 8: return psx_lit(C["bared"], n, ao, metal=True, p=p)
        if etch and abs(_nz.noise(p * 17 + _V((2, 2, 8)))) < 0.03 * etch: return psx_lit(C[tone + "l"], n, ao, metal=True, p=p)
        run = _nz.noise(_V((p.x * 34, p.y * 34, p.z * 2.6))) + 0.3 * fine
        if run > 0.62 - rust and _nz.noise(p * 4.3) > 0.06: return psx_lit(C["rust"] if run > 0.72 - rust else C["rustd"], n, ao, p=p)
        if abs(_nz.noise(_V((p.x * 9 + p.z * 30, p.y * 9, p.z * 7)))) < 0.009 and _nz.noise(p * 6) > 0.12: return psx_lit(C[tone + "l"], n, ao, metal=True, p=p)
        c = C[tone + "l"] if s > 0.72 else (C[tone] if s > -0.25 else C[tone + "d"])
        c = c.lerp(C[tone + "d"], 0.7 * max(0.0, min(1.0, 1.5 * (_nz.noise(p * 5.5) + 0.4 * _nz.noise(p * 21)) + 0.05)))
        if ao < 0.42: c = c.lerp(C["soot"], 0.45)
        low = max(0.0, (0.42 - (p.z - GROUND)) / 0.42) * mud
        if low > 0 and _nz.noise(p * 11) + 0.4 * _nz.noise(p * 40) > 0.62 - low: c = c.lerp(C["mud"], 0.7)
        return psx_lit(c, n, 1.0 if ao > 0.5 else 0.7, metal=True, p=p)
    return f


def ct_metal(tone="gold"):   # trim, rims, rivets
    def f(p, n, ao, e):
        C = CT_C; s = n.dot(PSX_LIGHT); g = _nz.noise(p * 34) + 0.3 * _nz.noise(p * 90)
        if g > 0.42: return psx_lit(C[tone + "d"], n, ao, metal=True, p=p)
        return psx_lit(C[tone + "l"] if s > 0.35 else (C[tone] if s > -0.3 else C[tone + "d"]), n, ao, metal=True, p=p)
    return f


def ct_flesh(tone="skin", blood=0.0, veins=1.0, marks=None):   # dead skin over hard muscle: dark in the creases, veins, scars
    def f(p, n, ao, e):
        C = CT_C
        if marks:
            r = marks(p, n)
            if r is not None: return r
        s = n.dot(PSX_LIGHT) + 0.12 * _nz.noise(p * 18)
        if blood:
            b = _nz.noise(_V((p.x * 20, p.y * 20, p.z * 4.5)) + _V((6, 2, 8)))
            if b > 0.58 - blood: return psx_lit(C["blood"] if _nz.noise(p * 70) > 0 else C["bloodd"], n, ao, p=p)
        v = abs(_nz.noise(_V((p.x * 11, p.y * 11, p.z * 6)) + _V((1, 5, 9))))
        c = C[tone + "l"] if s > 0.62 else (C[tone] if s > -0.05 else C[tone].lerp(C[tone + "d"], 0.75))
        if ao < 0.6: c = c.lerp(C[tone + "d"], min(0.85, (0.6 - ao) * 2.2))
        if veins and v < 0.014 * veins and _nz.noise(p * 4) > 0.0: c = c.lerp(C[tone + "d"], 0.55)
        if _nz.noise(p * 8 + _V((4, 4, 1))) > 0.35: c = c.lerp(C[tone + "d"], 0.3)
        return psx_lit(c, n, max(ao, 0.55), p=p)
    return f


def ct_cloth(tone="cloth", border=None, hem=None, fold=30.0, dirt=0.4, cx=0.0, cy=0.0, low=0.0, pattern=None):
    # heavy cloth: long folds down it, weave, a border along its edges, mud and burns low down (low: the height of its hem)
    def f(p, n, ao, e):
        C = CT_C; a = math.atan2(p.x - cx, -(p.y - cy)); s = n.dot(PSX_LIGHT)
        if e < 0.0035: return C["ink"] if s < 0.3 else C[tone + "d"]
        if border and e < 0.022:
            if e > 0.0185: return C["ink"]
            return psx_lit(C[border + "l"] if s > 0.4 and _nz.noise(p * 90) > -0.2 else C[border], n, ao, metal=True, p=p) if _nz.noise(p * 30) < 0.4 else psx_lit(C[border + "d"], n, ao, p=p)
        if pattern:
            r = pattern(p, n, ao, e)
            if r is not None: return r
        w = math.sin(a * fold / 2 + 2.4 * _nz.noise(_V((p.x * 4, p.y * 4, p.z * 1.6))))
        c = C[tone + "d"] if w < -0.62 or ao < 0.5 else (C[tone + "l"] if w > 0.66 and s > -0.2 else C[tone])
        h = max(0.0, 1 - (p.z - low) / 0.4)
        if h > 0 and _nz.noise(p * 13) + 0.4 * _nz.noise(p * 44) > 0.75 - h * dirt * 1.6: c = c.lerp(C["mud"], 0.65)
        k = 0.95 + 0.07 * ((int(p.z * 260) + int((p.x + p.y) * 260)) % 2)
        return psx_lit(c * k, n, max(ao, 0.6), p=p)
    return f


def ct_bone(tone="bone"):
    def f(p, n, ao, e):
        C = CT_C; s = n.dot(PSX_LIGHT); g = _nz.noise(_V((p.x * 38, p.y * 38, p.z * 12)))
        if abs(_nz.noise(p * 21 + _V((3, 3, 3)))) < 0.012: return psx_lit(C[tone + "d"], n, ao, p=p)
        return psx_lit(C[tone + "d"] if g > 0.4 or ao < 0.45 else (C[tone + "l"] if s > 0.5 else C[tone]), n, ao, p=p)
    return f


def ct_web(p, n, ao, e):   # a wing's skin: veined, paler toward its torn edge
    C = CT_C; s = n.dot(PSX_LIGHT); v = abs(_nz.noise(p * 7) + 0.4 * _nz.noise(p * 19))
    if e < 0.004: return C["webd"]
    if v < 0.012: return psx_lit(C["webd"], n, 1, p=p)
    c = C["web"].lerp(C["webl"], 0.55 * max(0.0, 1 - e / 0.10)) if s > -0.3 else C["webd"].lerp(C["web"], 0.6)
    if _nz.noise(p * 5 + _V((2, 7, 7))) > 0.2: c = c.lerp(C["webd"], 0.45)
    return psx_lit(c, n, max(ao, 0.6), p=p)


def ct_strap(p, n, ao, e):
    C = CT_C; return psx_lit(C["leatherl"] if n.dot(PSX_LIGHT) > 0.5 or e < 0.003 else (C["leather"] if _nz.noise(p * 30) < 0.4 else C["leatherd"]), n, ao, p=p)


def ct_dark(p, n, ao, e): return CT_C["soot"]


# ---- the skeleton of a figure that is all plates ----
def ct_joints(shoulder, elbow, wrist, hip, knee, foot, neck, top, right=None):
    # left side given, the right its mirror unless `right` names a joint's own place
    global JOINTS, NECK, HIPS, HEAD_AXIS
    J = {}
    for k, v in (("upperarm01", shoulder), ("lowerarm01", elbow), ("wrist", wrist), ("upperleg01", hip), ("lowerleg01", knee), ("foot", foot)):
        J[f"{k}.L"] = _V(v); J[f"{k}.R"] = _V((right or {}).get(k, (-v[0], v[1], v[2])))
    JOINTS = J; NECK = _V(neck); HIPS = (J["upperleg01.L"] + J["upperleg01.R"]) / 2; HEAD_AXIS = (_V(top) - NECK).normalized()
    for s in ("L", "R"):
        d = (J[f"wrist.{s}"] - J[f"lowerarm01.{s}"]).normalized(); FISTS[s] = (J[f"wrist.{s}"] + d * 0.045, d)
    RIG_PTS.update({k: v.copy() for k, v in J.items()}); RIG_PTS.update(neck=NECK.copy(), headtop=_V(top), hips=HIPS.copy())
    return J


def ct_hoop(z, rx, yf, yb, n=32, sq=0.84, dip=0.0, ridge=0.0, cx=0.0, cy=0.0):   # a squarish oval round the trunk; ridge: a keel down the front
    pts = []
    for i in range(n):
        q = 2 * math.pi * i / n; sn, cs = math.sin(q), math.cos(q)
        pts.append(_V((cx + rx * math.copysign(abs(sn) ** sq, sn), cy - (yf if cs > 0 else yb) * math.copysign(abs(cs) ** sq, cs) - ridge * max(0.0, cs) ** 14, z - dip * cs)))
    return pts


def ct_sabaton(an, toe, m, bone, claw=None, w=0.062, long=0.23, high=0.13, m2=None, lift=0.0):
    # an iron shoe of lames, drawn to a point, three talons before it
    o = _V((an.x, an.y, lift)); toe = toe.normalized(); tr = toe.cross(Z3).normalized()
    def sole(y, ww, h, z0=0.0, n=12): return [o + toe * y + tr * (ww * math.copysign(abs(math.cos(q)) ** 0.7, math.cos(q))) + Z3 * (z0 + (h - z0) * max(0.0, math.sin(q)) ** 0.75) for q in (math.pi * i / (n - 1) for i in range(n))]
    rows = [(-0.095, w * 0.6, high * 0.5), (-0.08, w * 0.9, high * 0.9), (0.02, w, high * 1.08), (0.055, w * 1.06, high * 0.92), (0.057, w, high * 0.8), (0.105, w * 1.05, high * 0.72), (0.107, w, high * 0.62),
            (0.155, w * 0.98, high * 0.53), (0.157, w * 0.92, high * 0.44), (long - 0.02, w * 0.7, high * 0.32), (long, w * 0.42, high * 0.18)]
    ct_loft([sole(*r) for r in rows], m, bone)
    if claw is not False:
        for i in (-1, 0, 1):
            b = o + toe * (long - 0.045 - 0.018 * abs(i)) + tr * (i * w * 0.62) + Z3 * 0.022; d = (toe + tr * i * 0.28).normalized()
            ct_horn([b, b + d * 0.05 + Z3 * 0.014, b + d * 0.095 - Z3 * 0.018], 0.018, claw, bone, 6, 4, 3)


# ---- figures with a body under their clothes ----
CT_BODY = {}


def ct_man(pose, shape, tris, dress, reshape=None, feet=False, neck=None):
    # MakeHuman's body in a pose, without its head and hands (ct_fist makes those; feet=False: no feet either); reshape(p, n, part) -> a
    # new place for a vertex, part being "arm", "leg" or "trunk"
    from mathutils.bvhtree import BVHTree
    M.setdefault("ct_gone", mat("ct_gone", "ff00ff"))
    _, hp, top = human_body(pose, coat=False, head=None, mitts="ct_gone", shape=shape, tris=tris, dress=dress)
    for o in [o for o in MODULES["Body"] if o.data.materials and o.data.materials[0].name.startswith("ct_gone")]: MODULES["Body"].remove(o); bpy.data.objects.remove(o)
    b = bpy.data.objects["human"]
    if reshape:
        new = []
        for v in b.data.vertices:
            part = "arm" if psx_arm(v.co)[2] < 0.10 and psx_arm(v.co)[1] > 0.12 else ("leg" if v.co.z < HIPS.z - 0.03 else "trunk"); new.append(reshape(v.co.copy(), v.normal.copy(), part))
        for v, q in zip(b.data.vertices, new): v.co = q
        b.data.update()
    if not feet:
        bm = bmesh.new(); bm.from_mesh(b.data)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z < GROUND + 0.075], context='FACES'); bm.to_mesh(b.data); bm.free()
    bpy.context.view_layer.update(); CT_BODY["tree"] = BVHTree.FromObject(b, bpy.context.evaluated_depsgraph_get())
    return b, hp, top


def ct_reach(o, d, most=0.4):   # how far the skin is from o (inside the body) along d
    hit = CT_BODY["tree"].ray_cast(o, d.normalized(), most); return hit[3] if hit[0] is not None else None


def ct_fitted(a, b, ts, off, n=22, front=_V((0, -1, 0)), most=0.25, arc=None, smooth=2):
    # rings round a limb or the trunk from a to b that lie on the skin: ts = [(0..1 along, metres off the skin)]
    d, s, f = ct_frame(a, b, front); L = (b - a).length; rings = []
    for t, up in ts:
        o = a + d * (L * t); dirs = [s * math.sin(q) + f * math.cos(q) for q in (2 * math.pi * i / n for i in range(n))]
        r = [ct_reach(o, u, most) for u in dirs]; ok = sorted(x for x in r if x is not None); mid = ok[len(ok) // 2] if ok else 0.06
        r = [min(x, mid * 1.9) if x is not None else mid for x in r]
        for _ in range(smooth): r = [max(r[i] * 0.85, (r[i - 1] + 2 * r[i] + r[(i + 1) % n]) / 4) for i in range(n)]
        rings.append([o + u * (x + up + off) for u, x in zip(dirs, r)])
    return rings


def ct_outer(q, z, c, room=0.0, turn_=0.5):   # how far out the body is at a height, about c, looking q round from the front (a little either way too: cloth bridges)
    best = 0.0
    for dq in (-0.30, -0.15, 0, 0.15, 0.30):
        u = _V((math.sin(q + dq), -math.cos(q + dq), 0)); hit = CT_BODY["tree"].ray_cast(_V((c[0], c[1], z)) + u * 0.6, -u, 0.6)
        if hit[0] is not None: best = max(best, (0.6 - hit[3]) * math.cos(dq))
    return best + room


def ct_cowl(c, ax, rolls, m, bone="chest", seed=0.0, n=20):   # cloth wound round a neck: rolls = (along ax, radius across, front to back, thickness, tilt)
    d, sd, f = ct_frame(c, c + ax)
    for i_, (z, rx, ry, r_, tilt) in enumerate(rolls):
        loop = [c + d * (z + tilt * math.sin(q) - 0.030 * math.cos(q)) + sd * (rx * math.sin(q)) + f * (ry * math.cos(q)) for q in (2 * math.pi * i / n for i in range(n))]
        ct_tube(loop + loop[:1], [r_ * (1 + 0.16 * math.sin(i * 2.3 + seed + i_)) for i in range(n)] + [r_ * (1 + 0.16 * math.sin(seed + i_))], m, bone, 10, 3, flat=1.25, bumps=lambda j, q: 1 + 0.13 * math.sin(q * 3 + j * 0.22))


def ct_neck(m, r=0.055, to=0.06):   # the neck, from inside the collar to inside the head
    fb = FACE_BOX; ct_tube([NECK - _V((0, 0, 0.07)), NECK + (fb["mid"] - NECK) * 0.5, fb["mid"] - fb["up"] * to], [r * 1.45, r * 1.05, r], m, "chest+head", 12, 3)


def ct_head():   # (middle, right, up, forward) of the head
    fb = FACE_BOX; f = fb["fwd"].normalized(); u = fb["up"].normalized(); x = u.cross(f).normalized(); return fb["mid"], (x if x.x > 0 else -x), u, f


def ct_skull(hc, X, U, F, rows, m, bone="head", n=22, sharp=60):   # a head turned about its own axis: rows = (up, half width, front, back, how far forward)
    rings = []
    for z, w, fr, bk, y in rows: rings.append([hc + U * z + X * (w * math.sin(q)) + F * (y + (fr if math.cos(q) > 0 else bk) * math.copysign(abs(math.cos(q)) ** 0.9, math.cos(q))) for q in (2 * math.pi * i / n for i in range(n))])
    return ct_loft(rings, m, bone, sharp=sharp)


def ct_tufts(at, long, w, m, bone, droop=0.6, seed=1):   # fur: flat locks lying over one another; at = [(point, outward, the way it falls)]
    vs, fs = [], []
    for i, (p, o, d) in enumerate(at):
        o = o.normalized(); L = long * (1 + 0.45 * _nz.noise(p * 31 + _V((seed, 0, 0)))); t = o.cross(d).normalized(); k = len(vs); j = 0.35 * _nz.noise(p * 57)
        root = p - o * 0.006; mid = p + o * 0.020 + d * L * 0.5 + t * j * L * 0.3; tip = p + o * 0.012 * (1 - droop) + d * L + t * j * L
        vs += [root + t * w * 0.5, root - t * w * 0.5, root + o * w * 0.5, mid + t * w * 0.55, mid - t * w * 0.55, mid + o * w * 0.45, tip]
        fs += [(k, k + 1, k + 4, k + 3), (k + 1, k + 2, k + 5, k + 4), (k + 2, k, k + 3, k + 5), (k + 3, k + 4, k + 6), (k + 4, k + 5, k + 6), (k + 5, k + 3, k + 6)]
    return ct_solid(vs, fs, m, bone, 80, worn=False)


def ct_fur(tone="hide"):
    def f(p, n, ao, e):
        C = CT_C; g = _nz.noise(_V((p.x * 90, p.y * 90, p.z * 14))); s = n.dot(PSX_LIGHT)
        return psx_lit(C[tone + "d"] if g < -0.15 or ao < 0.45 else (C[tone + "l"] if g > 0.3 and s > -0.1 else C[tone]), n, max(ao, 0.5), p=p)
    return f


def ct_ghost(p, n, ao, e): return (*(CT_C["ghostl"] if _nz.noise(p * 40) > 0 else CT_C["ghost"]), 1.0)


def ct_wound(a, b, turns, out, n=16, phase=0.0, sway=0.0):   # points of a spiral round the trunk or a limb, lying on the skin
    d, s, f = ct_frame(a, b); pts = []; N = int(turns * n)
    for i in range(N + 1):
        q = phase + 2 * math.pi * i / n; o = a.lerp(b, i / N); u = s * math.sin(q) + f * math.cos(q); r = min(ct_reach(o, u, 0.3) or 0.1, 0.19)
        pts.append(o + u * (r + out) + d * sway * math.sin(q))
    return pts


exec(compile(open(os.path.join(HERE, "figures_court_chain_fiend.py")).read(), os.path.join(HERE, "figures_court_chain_fiend.py"), "exec"), globals())
exec(compile(open(os.path.join(HERE, "figures_court_units.py")).read(), os.path.join(HERE, "figures_court_units.py"), "exec"), globals())
exec(compile(open(os.path.join(HERE, "figures_court_shadow_hunter.py")).read(), os.path.join(HERE, "figures_court_shadow_hunter.py"), "exec"), globals())
