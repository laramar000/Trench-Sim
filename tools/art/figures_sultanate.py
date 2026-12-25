# The Sultanate's figures, and the mercenaries and laboratory creatures drawn with them (docs/art-pipeline.md). Run by
# make_figures.py inside its own names (its helpers, palette and MODULES); not a module to import. Every figure here is an
# original design in the project's genre: trench kit worn with quilted coats, mail, lamellar, turbans and geometric inlay.
# All stand at ease with empty hands: the page puts the weapons they carry in them (docs/art-pipeline.md, "Weapons").
import random as _rnd
from mathutils import noise as _nzs

SG = {}   # materials of these figures: name -> its painter f(p, n, ao)
SGC = psx_palette(**{**WW1, **KIT, **dict(
    indigo="39435a", indigod="232a3c", indigol="586480", madder="5c3024", madderd="381c15", madderl="7e4836",
    linen="93866a", linend="655b46", linenl="b8ab8a", sand="75653f", sandd="4c4128", sandl="968458",
    olive="4a4b34", olived="2f3022", olivel="686a4c", black="26262b", blackd="17171b", blackl="40404a",
    plum="46303e", plumd="2b1d27", pluml="64485a", verd="3f5c52", verdd="293d37", verdl="5f8274",
    bronze="77552c", bronzed="4a331a", bronzel="8f6e3c", steel="565a5c", steeld="35383a", steell="74787a",
    dsteel="3a3d42", dsteeld="24262a", dsteell="62676e", mail="3e4143", maild="1e2022", maill="6c7174",
    hide="4a3222", hided="2e1e14", hidel="6a4a34", rubber="2a2a28", rubberd="191918", rubberl="474743", fur="4a3a2c", furd="2c2119", furl="6e5842",
    flesh="8c7a62", fleshd="5e4e40", fleshl="b09c80", glassg="7fd05a", glassgl="d6ff9a", glassgd="356a2c", gilt="826729", giltd="4e3c17", giltl="aa8c48", brass="705c2e", brassd="42341a", brassl="9c8449", ember="d8641c", emberl="ffc05a", emberd="7a2210",
    violet="8a5ad0", soot="1c1a17", cream="b8a988", creamd="857757", creaml="d2c6a6")})
for k_, v_ in SGC.items():   # worn and dusty: a little darker and greyer than the names say
    if not k_.startswith(("glass", "ember", "violet")): g_ = sum(v_) / 3; SGC[k_] = v_.lerp(Vector((g_, g_, g_ * 0.96)), 0.12) * 0.86
for k_ in list(SGC):   # every colour has a light and a dark of its own
    if k_ + "l" not in SGC: SGC[k_ + "l"] = SGC[k_].lerp(Vector((1, 0.95, 0.85)), 0.22)
    if k_ + "d" not in SGC: SGC[k_ + "d"] = SGC[k_] * 0.6
def sgm(fn, hexc="808080"):   # a material of its own, painted by fn
    k = f"sg{len(SG)}"; M[k] = mat(k, hexc, 0.1); SG[k] = fn; return k
def sg_paint(m, p, n, ao, tx, ty):
    k = m.split(".")[0]
    if k in SG: return SG[k](p, n, ao)
    r = psx_kit(SGC, k, p, n, ao)
    return r if r is not None else psx_lit(SGC.get(k, SGC["cloth"]), n, ao, p=p)
def sl(k, p, n, ao, metal=False, grime=0.0): return psx_lit(SGC[k] if isinstance(k, str) else k, n, ao, metal, grime, p, SGC["mud"])
def tone(k, n, hi=0.6, lo=-0.25):
    s = n.dot(PSX_LIGHT); return k + "l" if s > hi else (k if s > lo else k + "d")

# ---- surfaces: each returns a painter ----
def s_wool(k, folds=0.0, stripe=None, hem=None, mud=0.55):   # woven cloth: folds down it, stains, a stitched hem, mud low down
    def f(p, n, ao):
        s = n.dot(PSX_LIGHT); a = math.atan2(p.x, -p.y)
        w = _nzs.noise(Vector((p.x * 13, p.y * 13, p.z * (2.4 if folds else 8)))) + 0.25 * _nzs.noise(p * 44)
        c = SGC[k]
        if w > 0.3: c = c.lerp(SGC[k + "l"], 0.45 if s > -0.2 else 0.15)
        elif w < -0.42: c = c.lerp(SGC[k + "d"], 0.8)
        elif w < -0.26: c = c.lerp(SGC[k + "d"], 0.4)
        if stripe is not None:
            q = (a * 0.16 / stripe[1]) % 1.0
            if q < stripe[2]: c = c.lerp(SGC[stripe[0]], 0.8)
        if hem is not None:
            h = (hem["fn"](p) if "fn" in hem else 1.0) if isinstance(hem, dict) else p.z - hem
            if h < 0.006: return SGC["ink"]
            if h < 0.036:
                if 0.029 < h: return SGC[k + "d"]
                return sl(stripe[0] if stripe else k + "l", p, n, ao, grime=0.25)
        if _nzs.noise(p * 10 + Vector((3, 8, 2))) > 0.55: c = c.lerp(SGC[k + "d"], 0.35)
        lo = max(0.0, (mud - p.z) / max(mud, 1e-6))
        if lo > 0 and _nzs.noise(p * 12) + 0.4 * _nzs.noise(p * 45) > 0.62 - lo * 0.7: c = c.lerp(SGC["mud"], 0.65)
        k_ = 1.0 + 0.05 * (((p.z * 260) % 1.0 < 0.5) - 0.5)
        return sl(c * k_, p, n, ao)
    f.hem = hem if isinstance(hem, dict) else None; return f
def s_quilt(k, step=0.036, hem=None, edge="sand"):   # a padded coat: diamonds stitched into it, each swelling to the light
    def f(p, n, ao):
        if hem and "fn" in hem:
            h = hem["fn"](p)
            if h < 0.005 or 0.026 < h < 0.031: return SGC["ink"]
            if h < 0.026: return sl(edge, p, n, ao, grime=0.2)
        u = math.atan2(p.x, -p.y) * 0.17; v = p.z
        a, b = (u + v * 0.8) / step % 1.0, (u - v * 0.8) / step % 1.0
        e = min(a, 1 - a, b, 1 - b)
        if e < 0.055: return sl(SGC[k + "d"].lerp(SGC["ink"], 0.35), p, n, 1.0)
        c = SGC[k + "l"] if a > 0.5 and b < 0.5 and n.dot(PSX_LIGHT) > -0.1 else (SGC[k + "d"].lerp(SGC[k], 0.5) if a < 0.5 and b > 0.5 else SGC[k])
        if _nzs.noise(p * 9 + Vector((2, 8, 5))) > 0.45: c = c.lerp(SGC["mud"], 0.4)
        return sl(c, p, n, ao, grime=0.1)
    f.hem = hem; return f
def s_mail(p, n, ao):   # rows of rings, each lit on its top
    a = math.atan2(p.x, -p.y) * 0.17; k = p.z / 0.0125; row = math.floor(k); q = ((a / 0.0155) + 0.5 * (row % 2)) % 1.0 - 0.5; h = k - row - 0.5
    d = math.hypot(q, h)
    if d > 0.54 or d < 0.2: return SGC["maild"]
    if _nzs.noise(p * 12) + 0.5 * _nzs.noise(p * 50) > 0.7: return sl("rust", p, n, ao)
    return sl("maill" if h > 0.1 and n.dot(PSX_LIGHT) > -0.3 else "mail", p, n, ao, metal=True)
def s_mail_arm(p, n, ao):   # the same on a sleeve, its rows round the arm
    x = "L" if p.x > 0 else "R"; e, w, h = JOINTS[f"lowerarm01.{x}"], JOINTS[f"wrist.{x}"], JOINTS[f"upperarm01.{x}"]; best = None
    for a, b, o in ((h, e, 0.0), (e, w, (e - h).length)):
        d = (b - a).normalized(); t = min(max((p - a).dot(d), -0.1 if o == 0 else 0.0), (b - a).length); q = p - a - d * t
        if best is None or q.length < best[0]: best = (q.length, o + t, d, q)
    _, t, d, q = best; f = (Vector((0, -1, 0)) - d * -d.y).normalized(); s = f.cross(d); g = math.atan2(q.dot(s), q.dot(f)) * 0.075
    return s_mail(Vector((math.sin(g / 0.17), -math.cos(g / 0.17), t)), n, ao)
def s_scale(k, w=0.027, h=0.036, lace="madder"):   # lamellar: rows of laced plates, each lapping the row under it
    def f(p, n, ao):
        a = math.atan2(p.x, -p.y) * 0.17; j = p.z / h; r = math.floor(j); t = j - r; q = ((a / w) + 0.5 * (r % 2)) % 1.0
        if t < 0.1 or q < 0.08: return SGC["ink"]
        if t > 0.86: return sl(k + "d", p, n, ao)
        if abs(t - 0.72) < 0.07 and abs(q - 0.54) < 0.16: return sl(lace, p, n, ao)
        if _nzs.noise(p * 26) > 0.5: return sl("rust" if _nzs.noise(p * 70) > 0 else "rustd", p, n, ao)
        c = k + "l" if t < 0.24 and n.dot(PSX_LIGHT) > -0.2 else tone(k, n, 0.55)
        return sl(c, p, n, ao, metal=True)
    return f
def s_metal(k, edge=None, inlay=None, wear=0.5, lames=None):   # plate: worn bright at `edge` (metres to it), rust that runs, scratches; inlay(p): 0 none, 1 line, 2 field
    def f(p, n, ao):
        s = n.dot(PSX_LIGHT); fine = _nzs.noise(p * 95); e = edge(p) if edge else 1.0
        if e < 0.0035: return SGC["ink"]
        if e < 0.0095 + 0.004 * fine: return sl(k + "l", p, n, 1.0, metal=True)
        if lames is not None:
            z0, st = lames; t = ((p.z - z0) / st) % 1.0
            if t < 0.09: return SGC["ink"]
            if t < 0.22: return sl(k + "l", p, n, ao, metal=True)
            if t > 0.85: return sl(k + "d", p, n, ao)
        if inlay is not None:
            i = inlay(p)
            if i == 1: return sl("brassl" if s > 0.1 else "brass", p, n, ao, metal=True)
            if i == 2: return sl(k + "d", p, n, ao)
        run = _nzs.noise(Vector((p.x * 34, p.y * 34, p.z * 3.2))) + 0.3 * fine
        if run > 0.62 and _nzs.noise(p * 5.3) > 0.12 - 0.3 * (wear - 0.5): return sl(("verdl" if run > 0.8 else SGC["verd"].lerp(SGC[k], 0.3)) if k in ("bronze", "gilt", "brass") else ("rust" if run > 0.72 else SGC["rustd"].lerp(SGC[k], 0.35)), p, n, ao)   # (bronze weeps green)
        if _nzs.noise(p * 50 + Vector((8, 8, 1))) + 0.3 * fine > 0.7: return sl(k + "l", p, n, ao, metal=True)
        if abs(_nzs.noise(Vector((p.x * 9 + p.z * 30, p.y * 9, p.z * 7)))) < 0.008: return sl(k + "l", p, n, ao, metal=True)
        c = SGC[k + "l"] if s > 0.74 else (SGC[k] if s > -0.25 else SGC[k + "d"])
        soil = _nzs.noise(p * 6 + Vector((9, 2, 4))) + 0.4 * _nzs.noise(p * 21) + 0.2 * fine
        return sl(c.lerp(SGC[k + "d"], 0.7 * max(0.0, min(1.0, soil * 1.5))), p, n, ao if ao > 0.5 else 0.6, metal=True)
    return f
def s_hide(k="hide", seam=None):   # leather: creased, scuffed pale on the ridges
    def f(p, n, ao):
        w = _nzs.noise(p * 24) + 0.5 * _nzs.noise(p * 70)
        if seam and seam(p): return SGC["ink"]
        if w > 0.55: return sl(k + "l", p, n, ao)
        if abs(_nzs.noise(p * 17 + Vector((4, 4, 0)))) < 0.018: return sl(k + "d", p, n, ao)
        return sl(tone(k, n, 0.55), p, n, ao, grime=0.12)
    return f
def s_wrap(k, step=0.034, tilt=0.35):   # cloth wound round and round, in the limb's own turn
    def f(p, n, ao):
        a = math.atan2(p.x - (0.1 if p.x > 0 else -0.1), -p.y)
        t = ((p.z + 0.012 * math.sin(a + 1)) / step + a * tilt / 6.28) % 1.0
        if t < 0.13: return sl(SGC[k + "d"].lerp(SGC["ink"], 0.5), p, n, 1.0)
        c = SGC[k + "l"] if t > 0.72 and n.dot(PSX_LIGHT) > -0.1 else (SGC[k + "d"] if t < 0.28 else SGC[k])
        if _nzs.noise(p * 11) > 0.42 or (p.z < 0.3 and _nzs.noise(p * 15) > 0.1): c = c.lerp(SGC["mud"], 0.5)
        return sl(c, p, n, ao)
    return f
def s_fur(k="fur"):
    def f(p, n, ao):
        w = _nzs.noise(Vector((p.x * 90, p.y * 90, p.z * 26)))
        return sl(k + "l" if w > 0.2 and n.dot(PSX_LIGHT) > -0.2 else (k if w > -0.25 else k + "d"), p, n, ao)
    return f
def s_glow(k):   # it lights itself (four values)
    def f(p, n, ao):
        g = _nzs.noise(p * 42) + 0.4 * _nzs.noise(p * 110); c = SGC[k + "l"] if g > 0.12 else (SGC[k] if g > -0.35 else SGC[k + "d"]); return (c[0], c[1], c[2], 1.0)
    return f
def s_face(p, n, ao): return psx_lit(SGC["mannequin"] if n.dot(PSX_LIGHT) > 0.0 else SGC["mannequind"], n, ao, p=p)
def s_ink(p, n, ao): return SGC["soot"]
def star8(u, v, s):   # an eight-pointed star (two squares) of size s round (0, 0), as a line: 1 on it, 2 inside, 0 off
    a, b = abs(u), abs(v); d = min(max(a, b), (a + b) * 0.7071) / s
    if d > 1: return 0
    return 1 if d > 0.8 or 0.32 < d < 0.46 else 2

# ---- shapes ----
def g_mesh(vs, fs, m, bone=None, sharp=42, thick=0.0):
    me = bpy.data.meshes.new("part"); me.from_pydata([tuple(v) for v in vs], [], fs)
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    for f in me.polygons: f.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(sharp))
    o = bpy.data.objects.new("part", me); scn.collection.objects.link(o); add(o, m)
    if thick: so = o.modifiers.new("sol", "SOLIDIFY"); so.thickness = thick; so.offset = -1.0
    return ride(o, bone) if bone else o
def g_loft(rings, m, bone=None, caps=(True, True), closed=True, sharp=42, thick=0.0, skip=None):   # rings of points joined in order; skip(j, i): no face there
    n = len(rings[0]); vs = [p for r in rings for p in r]; w = n if closed else n - 1
    fs = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(len(rings) - 1) for i in range(w) if skip is None or not skip(j, i)]
    if closed and not thick:
        for on, k in zip(caps, (0, len(rings) - 1)):
            if on: vs.append(sum((Vector(p) for p in rings[k]), Vector()) / n); fs += [(k * n + i, k * n + (i + 1) % n, len(vs) - 1) for i in range(n)]
    return g_mesh(vs, fs, m, bone, sharp, thick)
def g_frame(a, b, front=Vector((0, -1, 0))):
    d = (b - a).normalized(); f = front - d * front.dot(d)
    if f.length < 1e-3: f = d.orthogonal()
    f.normalize(); return d, f.cross(d).normalized(), f
def g_turn(a, b, prof, m, bone=None, seg=14, front=Vector((0, -1, 0)), caps=(True, True), wide=1.0, sharp=42, lump=None, arc=None, thick=0.0):
    # a shape turned round the line from a towards b: prof = [(metres from a, radius)]; arc: (from, to) degrees round from the front, open
    d, s, f = g_frame(a, b, front); rings = []
    qs = [2 * math.pi * i / seg for i in range(seg)] if arc is None else [math.radians(arc[0] + (arc[1] - arc[0]) * i / seg) for i in range(seg + 1)]
    for j, (t, r) in enumerate(prof):
        rings.append([a + d * t + (s * math.sin(q) * wide + f * math.cos(q)) * (r * (1 + (lump(j, q) if lump else 0))) for q in qs])
    return g_loft(rings, m, bone, caps, arc is None, sharp, thick)
def g_bead(pts, r, m, bone=None, closed=False, sides=5):   # a rolled rim, a cord, a hose along points (r: one, or one a point)
    pts = [Vector(p) for p in pts]; n = len(pts); rings = []; u0 = None
    for i in range(n):
        q0, q1 = (pts[i - 1], pts[(i + 1) % n]) if closed else (pts[max(i - 1, 0)], pts[min(i + 1, n - 1)])
        d = (q1 - q0).normalized(); u_ = d.orthogonal() if u0 is None else u0 - d * u0.dot(d); u_.normalize(); u0 = u_; w_ = d.cross(u_); r_ = r[i] if isinstance(r, (list, tuple)) else r
        rings.append([pts[i] + (u_ * math.cos(2 * math.pi * k / sides) + w_ * math.sin(2 * math.pi * k / sides)) * r_ for k in range(sides)])
    if closed:   # joined where the frame has turned least
        a0 = rings[0]; k = min(range(sides), key=lambda s: (rings[-1][s] - a0[0]).length); vs = [p for r_ in rings for p in r_]
        fs = [(j * sides + i, j * sides + (i + 1) % sides, (j + 1) * sides + (i + 1) % sides, (j + 1) * sides + i) for j in range(n - 1) for i in range(sides)]
        fs += [((n - 1) * sides + (i + k) % sides, (n - 1) * sides + (i + 1 + k) % sides, (i + 1) % sides, i) for i in range(sides)]
        return g_mesh(vs, fs, m, bone, 80)
    return g_loft(rings, m, bone, sharp=80)
def g_curve(pts, k=4):   # smoothed through pts (Catmull-Rom)
    pts = [Vector(p) for p in pts]; out = []
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
        out += [0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3) for t in (j / k for j in range(k))]
    return out + [pts[-1]]
def g_studs(at, m, bone=None, r=0.0085):   # dome-headed rivets: at = [(point, outward)]
    vs, fs = [], []
    for p, n in at:
        n = n.normalized(); u_ = n.orthogonal().normalized(); w_ = n.cross(u_); k = len(vs)
        for h, q in ((-0.3, 1.0), (0.45, 0.8)): vs += [p + n * r * h + (u_ * math.cos(2 * math.pi * i / 5) + w_ * math.sin(2 * math.pi * i / 5)) * r * q for i in range(5)]
        vs.append(p + n * r * 0.8)
        fs += [(k + i, k + (i + 1) % 5, k + 5 + (i + 1) % 5, k + 5 + i) for i in range(5)] + [(k + 5 + i, k + 5 + (i + 1) % 5, k + 10) for i in range(5)]
    return g_mesh(vs, fs, m, bone, 80)
def g_box(c, size, m, bone=None, ax=None, bevel=0.006):   # a box with its corners cut, along the axes ax (across, deep, up)
    R = Matrix((ax[0], ax[1], ax[2])).transposed() if ax else Matrix.Identity(3); c = Vector(c); bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts: v.co = Vector([v.co[i] * size[i] for i in range(3)])
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(size) * 0.4), segments=1, affect='EDGES')
    for v in bm.verts: v.co = R @ v.co + c
    me = bpy.data.meshes.new("box"); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new("box", me); scn.collection.objects.link(o)
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); add(o, m)
    return ride(o, bone) if bone else o
def g_plate(pts, n, th, m, bone=None):   # a flat plate cut to an outline of points, th thick along n
    n = n.normalized() * th / 2; k = len(pts); vs = [Vector(p) - n for p in pts] + [Vector(p) + n for p in pts]
    return g_mesh(vs, [tuple(range(k)), tuple(range(k, 2 * k))] + [(i, (i + 1) % k, k + (i + 1) % k, k + i) for i in range(k)], m, bone, 30)
def g_ball(c, r, m, bone=None, scale=(1, 1, 1), seg=10, rings=6):
    c = Vector(c); vs = [c + Vector((0, 0, r * scale[2]))]; fs = []
    for j in range(1, rings):
        t = math.pi * j / rings; vs += [c + Vector((r * scale[0] * math.sin(t) * math.cos(2 * math.pi * i / seg), r * scale[1] * math.sin(t) * math.sin(2 * math.pi * i / seg), r * scale[2] * math.cos(t))) for i in range(seg)]
    vs.append(c - Vector((0, 0, r * scale[2]))); e = len(vs) - 1
    fs = [(0, 1 + i, 1 + (i + 1) % seg) for i in range(seg)] + [(1 + j * seg + i, 1 + (j + 1) * seg + i, 1 + (j + 1) * seg + (i + 1) % seg, 1 + j * seg + (i + 1) % seg) for j in range(rings - 2) for i in range(seg)]
    fs += [(e, 1 + (rings - 2) * seg + (i + 1) % seg, 1 + (rings - 2) * seg + i) for i in range(seg)]
    return g_mesh(vs, fs, m, bone, 80)

# ---- the man ----
def sg_man(shape="averagemuscle-averageweight", stance=0, tris=900, dress=None, head=None, hand=None, bulk=0.0, arms_out=0.0, lean=0.03):
    # at ease, the arms a little out and bent, empty hands. stance: 0 square, 1 the left foot ahead, 2 braced wide, 3 crouching a little
    def pose(r):
        human.aim(r, "spine03", P(0, -lean, 1.4))
        L, R_, dr = [((0.13, -0.06, 10), (-0.13, 0.03, 16), 0.0), ((0.12, -0.17, 6), (-0.13, 0.13, 26), 0.012), ((0.2, -0.1, 14), (-0.2, 0.08, 24), 0.012), ((0.15, -0.2, 8), (-0.16, 0.17, 30), 0.05)][stance]
        legs(r, L=L, R=R_, drop=dr)
        for s, x in (("L", 1), ("R", -1)): human.reach(r, s, P((0.33 + arms_out) * x, 0.0, 1.12), P((0.29 + arms_out) * x, -0.2, 0.98))
    d = dress or {}
    out = human_body(pose, dress=d, head=head, mitts=hand, shape="male-young-" + shape, tris=tris)
    hb = bpy.data.objects["human"]
    if bulk:
        for v in hb.data.vertices:
            if 0.95 < v.co.z < 1.5: v.co += v.normal * bulk
        hb.data.update()
    bpy.context.view_layer.update()
    return out
def sg_body(torso, sleeve=None, thigh=None, shin=None, hand=None, boot=None, collar=None):
    # paints the man's own skin of clothes by where each point is; each a painter
    sleeve = sleeve or torso; thigh = thigh or torso; shin = shin or thigh; hand = hand or s_hide(); boot = boot or s_boot; collar = collar or torso
    def f(p, n, ao):
        if p.z < 0.13: return boot(p, n, ao)
        if min((p - FISTS[s][0]).length for s in FISTS) < 0.075: return hand(p, n, ao)
        s_, al, ad = psx_arm(p)
        if p.z > 0.85 and ad < 0.085 and abs(p.x) > 0.16 and al > 0.05:
            if al > 1.86: return SGC["ink"] if al < 1.89 else hand(p, n, ao)
            return sleeve(p, n, ao)
        if p.z > NECK.z - 0.02 and abs(p.x) < 0.09: return collar(p, n, ao)
        if p.z < 0.42: return shin(p, n, ao)
        return thigh(p, n, ao) if p.z < 0.96 else torso(p, n, ao)
    return f
def s_boot(p, n, ao):
    if p.z < 0.02: return SGC["sole"]
    if p.z < 0.027 or p.z > 0.12: return SGC["ink"]
    if p.z < 0.06 and _nzs.noise(p * 30) > 0.05: return sl("mud", p, n, ao)
    return s_hide()(p, n, ao)
def sg_mid(z):   # the trunk's middle at a height
    hb = bpy.data.objects["human"]; f, b = hb.ray_cast(Vector((0, -1, z)), Vector((0, 1, 0))), hb.ray_cast(Vector((0, 1, z)), Vector((0, -1, 0)))
    return Vector((0, (f[1].y + b[1].y) / 2 if f[0] and b[0] else 0, z))
def sg_ring(z, n=24, out=0.01, arc=None, flat=1.0):   # a ring round the trunk (not the arms), `out` off it: arc in degrees from the front, + to its left
    hb = bpy.data.objects["human"]; c = sg_mid(z); rs = []; N = 48
    for i in range(N):
        a = 2 * math.pi * i / N; ok, at, *_ = hb.ray_cast(c, Vector((math.sin(a), -math.cos(a), 0))); rs.append((at - c).length if ok else 0.16)
    top = sorted(rs[k] for k in (0, 1, 2, 3, 23, 24, 25, 26))[4] * 1.62; rs = [min(r, top, 0.215) for r in rs]
    for _ in range(3): rs = [(rs[i - 1] + 2 * rs[i] + rs[(i + 1) % N]) / 4 for i in range(N)]
    qs = [2 * math.pi * i / n for i in range(n)] if arc is None else [math.radians(arc[0] + (arc[1] - arc[0]) * i / n) for i in range(n + 1)]
    res = []
    for a in qs:
        t = (a / (2 * math.pi) % 1.0) * N; i = int(t); r = rs[i % N] * (1 - t + i) + rs[(i + 1) % N] * (t - i)
        res.append(c + Vector((math.sin(a), -math.cos(a), 0)) * (r + (out(a) if callable(out) else out)))
    return res
def sg_shell(zs, m, bone="chest", n=24, arc=None, thick=0.0, rim=None, bead=0.007, rimsides=True):   # clothing or plate fitted round the trunk: zs = [(height, off the body)]
    rings = [sg_ring(z, n, o, arc) for z, o in zs]
    o_ = g_loft(rings, m, bone, caps=(False, False), closed=arc is None, thick=thick)
    if rim:
        for r in (rings[0], rings[-1]): g_bead(r, bead, rim, bone, closed=arc is None)
        if arc is not None and rimsides:
            for i in (0, -1): g_bead([r[i] for r in rings], bead, rim, bone)
    return o_, rings
def sg_sash(m="accentcloth", z0=0.93, z1=1.07, out=0.03, tails=1, skirts=(), bone="pelvis"):   # a broad sash wound round the waist, its ends hanging at the left hip
    k = 5; zs = [(z0 + (z1 - z0) * i / 8, out * (0.35 + 0.65 * math.sin(math.pi * i / 8) ** 0.5) + (0.004 if i % 2 else -0.003)) for i in range(9)]
    o, rings = sg_shell(zs, m, bone, 24)
    hb = bpy.data.objects["human"]
    for t in range(tails):   # each end lies down over the skirt
        a = math.radians(38 + 15 * t); d = Vector((math.sin(a), -math.cos(a), 0)); side = Vector((math.cos(a), math.sin(a), 0)); rows = []; low = [0.36, 0.27][t % 2]
        base = sg_ring(z0 + 0.03, 24, out + 0.008)[int(round(math.degrees(a) / 15))]
        for j in range(9):
            z = base.z - low * j / 8; q = Vector((base.x, base.y, z)); at = _cast([hb, *skirts], q + d * 0.5, -d, 0.012)
            far = (at - q).dot(d) if at is not None else 0.0
            if at is None or far < (-0.05 if j else 0) or far > 0.12: far = 0.0 if not rows else rows[-1][2]
            far = max(far, (rows[-1][2] - 0.004) if rows else 0.0); w = 0.03 + 0.012 * j / 8
            rows.append((q, w, far))
        vs = [q + d * (far + 0.006 * math.sin(2.2 * x + j * 0.7)) + side * (w * x) for j, (q, w, far) in enumerate(rows) for x in (-1, -0.33, 0.33, 1)]
        g_mesh(vs, [(j * 4 + i, j * 4 + i + 1, j * 4 + i + 5, j * 4 + i + 4) for j in range(8) for i in range(3)], m, None, 80, thick=0.008)
    g_ball(sg_ring((z0 + z1) / 2, 24, out + 0.012)[3], 0.034, m, bone, (1, 0.8, 1), 8, 5)
    return o
def sg_salvar(m, full=1.0, low=1.42, seed=0):   # baggy trousers gathered under the knee: a tube a leg, folded
    out = []
    for s, x in (("L", 1), ("R", -1)):
        h, k, a = JOINTS[f"upperleg01.{s}"], JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]
        h = h + Vector((0, 0, 0.03)); prof = [(0.0, 0.098), (0.15, 0.114), (0.32, 0.122), (0.5, 0.126), (0.68, 0.127), (0.84, 0.124), (0.98, 0.118), (1.1, 0.116), (1.22, 0.112), (1.32, 0.098), (low, 0.072), (low + 0.06, 0.06)]
        rings = []; n = 16
        for j, (t, r) in enumerate(prof):
            c = h.lerp(k, t) if t <= 1 else k.lerp(a, t - 1); d1, d2 = (k - h).normalized(), (a - k).normalized(); w = sstep((t - 0.8) / 0.4); d = d1.lerp(d2, w).normalized()
            f = (Vector((0, -1, 0)) - d * -d.y); f = Vector((0, -1, 0)) - d * Vector((0, -1, 0)).dot(d); f.normalize(); sd = f.cross(d)
            if t < 1.36: c = c + Vector((0, 0, -0.012 * full * math.sin(math.pi * min(1, t / 1.3))))
            r_ = r * (1 + (full - 1) * math.sin(math.pi * min(1.0, t / low)))
            rings.append([c + (sd * math.sin(q) + f * math.cos(q)) * r_ * (1 + 0.055 * math.sin(q * 5 + j * 0.9 + x + seed) * math.sin(math.pi * t / 1.5) + 0.03 * math.sin(q * 3 - j * 1.7)) for q in (2 * math.pi * i / n for i in range(n))])
        out.append(g_loft(rings, m, None, caps=(False, False), sharp=80))
    bpy.context.view_layer.update(); return out
def sg_coat(m, z_bot, r_bot, gap=20, z_top=1.0, extra=(), tris=150, ragged=0.02, seed=5, r_top=0.165, sy=0.82, name="Coat", rows=8, thick=0.01):   # a coat's skirt, hung by simulation
    prev = CUR; module(name); y = sg_mid(z_top).y
    o = cloth_cone(0, y, z_top, z_bot, r_top, r_bot, m, sy=sy, keep=FRONT(gap) if gap else None, ragged=ragged, rnd=_rnd.Random(seed), tris=tris, extra=extra, rows=rows, thick=thick)
    h = getattr(SG.get(m), "hem", None)
    if h is not None: h["fn"] = sg_hem(o)
    module(prev); return o
def sg_hem(o):   # how far a point is over the lowest edge of a cloth near it
    from mathutils.kdtree import KDTree
    bm = bmesh.new(); bm.from_mesh(o.data); zs = [v.co.z for v in bm.verts]; top = max(zs) - 0.08 * (max(zs) - min(zs)); lows = []
    for e in bm.edges:   # its open edges, a point every centimetre, but not where it hangs from
        if e.is_boundary and min(v.co.z for v in e.verts) < top: k = max(1, int(e.calc_length() / 0.01)); lows += [e.verts[0].co.lerp(e.verts[1].co, i / k) for i in range(k + 1)]
    bm.free()
    kd = KDTree(max(1, len(lows)))
    for i, v in enumerate(lows): kd.insert(v, i)
    kd.balance()
    def h(p): return min(q[2] for q in kd.find_n(p, 2)) if lows else 1.0
    return h
class SgHead:   # the head's own frame: H(across, up, forward) from the middle of the skull
    def __init__(s): fb = FACE_BOX; s.a, s.u, s.f = fb["ax"], fb["up"], fb["fwd"]; s.c = fb["mid"] - fb["fwd"] * 0.05 + fb["up"] * 0.012
    def __call__(s, a, u, f): return s.c + s.a * a + s.u * u + s.f * f
    def of(s, p): q = p - s.c; return q.dot(s.a), q.dot(s.u), q.dot(s.f)
    def turn(s, prof, m, n=20, deep=1.12, arc=None, thick=0.0, cap=True, bone="head", skip=None, sharp=42):   # round the head's upright: prof = [(up, radius[, forward])]
        qs = [2 * math.pi * i / n for i in range(n)] if arc is None else [math.radians(arc[0] + (arc[1] - arc[0]) * i / n) for i in range(n + 1)]
        return g_loft([[s(r[1] * math.sin(q), r[0], (r[2] if len(r) > 2 else 0) + r[1] * deep * math.cos(q)) for q in qs] for r in prof], m, bone, caps=(False, cap), closed=arc is None, thick=thick, skip=skip, sharp=sharp)
    def ring(s, u, r, n=20, deep=1.12, tilt=0.0, ph=0.0, fw=0.0, arc=None):
        qs = [2 * math.pi * i / n for i in range(n)] if arc is None else [math.radians(arc[0] + (arc[1] - arc[0]) * i / n) for i in range(n + 1)]
        return [s(r * math.sin(q), u + tilt * math.sin(q + ph), fw + r * deep * math.cos(q)) for q in qs]
def sg_turban(H, m="accentcloth", u=0.075, r=0.108, fat=0.034, turns=5, crown=None, spread=0.03, tail=True):   # wound cloth: turns laid across one another round the brow
    for i in range(turns):
        ph = i * 2.4; g_bead(H.ring(u + spread * (i / max(1, turns - 1) - 0.4) * 1.5, r - 0.006 * abs(i - turns / 2), 18, tilt=0.017 + 0.004 * i, ph=ph), fat * (1 - 0.05 * i), m, "head", closed=True, sides=6)
    if crown: H.turn([(u + spread * 0.6, r * 0.98), (u + 0.075, r * 0.8), (u + 0.1, r * 0.45)], crown, 14)
    if tail:   # its end hangs down behind the left shoulder
        a0 = [H(0.03, u - 0.02, -r * 1.2), H(0.045, u - 0.09, -r * 1.35), H(0.05, u - 0.16, -r * 1.45), H(0.055, u - 0.24, -r * 1.55), H(0.06, u - 0.31, -r * 1.6)]
        vs = [p + H.a * (w * x) + H.f * (0.008 * math.sin(3 * x + j)) for j, (p, w) in enumerate(zip(a0, (0.02, 0.026, 0.032, 0.036, 0.034))) for x in (-1, 0, 1)]
        g_mesh(vs, [(j * 3 + i, j * 3 + i + 1, j * 3 + i + 4, j * 3 + i + 3) for j in range(4) for i in range(2)], m, "head", 80, thick=0.008)
def sg_veil(H, m, lo=-0.24, wide=0.115, flare=0.05, n=20, gap=0, top=0.03, rows=5, deep=1.1):   # mail or cloth hung from a helmet round the neck; gap: degrees open at the front
    ar = None if not gap else (gap / 2, 360 - gap / 2)
    rs = [(top + (lo - top) * j / rows, wide * (0.95 + 0.05 * math.sin(j)) + flare * max(0.0, j / rows - 0.45) ** 1.4 * 1.6) for j in range(rows + 1)]
    return H.turn(rs, m, n, deep, arc=ar, thick=0.007, cap=False, bone="head")
def sg_plume(at, up, back, m, h=0.2, k=3, w=0.02, bone="head"):   # stiff feathers, curling back
    side = up.cross(back).normalized()
    for i in range(k):
        x = (i - (k - 1) / 2); ln = h * (1 - 0.14 * abs(x)); pts = [at + up * (ln * t) + back * (0.35 * ln * t * t) + side * (x * 0.03 * t) for t in (0, 0.25, 0.5, 0.75, 0.92, 1.0)]; ws = (0.35, 0.8, 1.0, 0.95, 0.6, 0.12)
        vs = [p + (side * math.cos(0.3 * x) + back * math.sin(0.3 * x)) * (w * q * e) for p, q in zip(pts, ws) for e in (-1, 0, 1)]
        for j in range(6): vs[j * 3 + 1] += (up.cross(side)) * 0.006
        g_mesh(vs, [(j * 3 + i_, j * 3 + i_ + 1, j * 3 + i_ + 4, j * 3 + i_ + 3) for j in range(5) for i_ in range(2)], m, bone, 80, thick=0.007)
def sg_pads(m, rim, plates=((0.012, 0.0, 0.1), (0.006, 0.05, 0.1), (0.0, 0.1, 0.1)), room=0.02, scale=1.0, studs=True, cloth=()):
    # shoulder plates down each upper arm (arm_plates), and their frames for painting
    return {s: arm_plates(s, [m] if not isinstance(m, list) else m, plates=plates, room=room, scale=scale, cloth=cloth) for s in ("L", "R")}
def sg_bracer(s, m, rim=None, a=0.22, b=0.93, r0=0.056, r1=0.046, seg=12, bone=None, wide=1.0):   # round a forearm
    e, w = JOINTS[f"lowerarm01.{s}"], JOINTS[f"wrist.{s}"]; L = (w - e).length; A, B_ = e.lerp(w, a), e.lerp(w, b); b_ = bone or f"lowerarm.{s}"
    o = g_turn(A, B_, [(0, r0), (L * (b - a) * 0.4, r0 * 1.03), (L * (b - a), r1)], m, b_, seg, caps=(False, False), thick=0.006)
    if rim:
        d, sd, f = g_frame(A, B_)
        for q, r in ((A, r0), (B_, r1)): g_bead([q + (sd * math.sin(t) + f * math.cos(t)) * r for t in (2 * math.pi * i / seg for i in range(seg))], 0.006, rim, b_, closed=True)
    return o
def sg_greave(s, m, rim=None, z0=0.1, z1=0.44, r=0.064, arc=150, knee=None):   # over a shin's front; knee: a plate on the knee
    k, a = JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; d = (k - a).normalized(); L = (k - a).length; A = a + d * 0.02; fr = Vector((0.25 if s == "L" else -0.25, -1, 0)).normalized()
    prof = [(0.0, r * 0.82), (L * 0.2, r * 0.86), (L * 0.5, r * 1.08), (L * 0.72, r * 1.1), (L * 0.84, r * 1.0)]
    g_turn(A, k, prof, m, f"lowerleg.{s}", 10, fr, arc=(-arc / 2, arc / 2), thick=0.008)
    if rim:
        _, sd, f = g_frame(A, k, fr)
        for t, rr in (prof[0], prof[-1]): g_bead([A + d * t + (sd * math.sin(q) + f * math.cos(q)) * rr for q in (math.radians(-arc / 2 + arc * i / 10) for i in range(11))], 0.006, rim, f"lowerleg.{s}")
    if knee:
        c = k + fr * 0.052; g_turn(c, c + fr, [(-0.02, 0.074), (0.012, 0.07), (0.03, 0.045), (0.04, 0.012)], knee, f"upperleg.{s}+lowerleg.{s}", 12, Vector((0, 0, 1)))
        if rim: _, k1, k2 = g_frame(c, c + fr, Vector((0, 0, 1))); g_bead([c - fr * 0.012 + (k1 * math.sin(q) + k2 * math.cos(q)) * 0.075 for q in (2 * math.pi * i / 12 for i in range(12))], 0.0065, rim, f"upperleg.{s}+lowerleg.{s}", closed=True)
def sg_belt_line(p0, p1, m, w=0.022, off=0.012, k=12, bone=None, objs=(), th=0.007, both=True):
    # a strap round the trunk over one shoulder: from (angle, height) at the front hip up over the shoulder and down the back, laid on what is there
    hb = bpy.data.objects["human"]; ob = [hb, *objs]; c0, c1 = sg_mid(p0[1]), sg_mid(p1[1]); pts = []
    N = Vector((0, 0, 1))
    return pts
def sg_baldric(m, hip=1, z=1.0, w=0.022, off=0.012, objs=(), th=0.008, k=26, bone="chest", span=(0, 360)):
    # a strap from the shoulder on one side across chest and back to the other hip (hip: +1 the left): the section of the trunk by a slanted plane, laid on it
    hb = bpy.data.objects["human"]; ob = [hb, *objs]; sh = JOINTS["upperarm01.R" if hip > 0 else "upperarm01.L"]
    top = Vector((sh.x * 0.55, sg_mid(1.4).y, sh.z + 0.06)); low = Vector((0.15 * hip, sg_mid(z).y, z)); c = (top + low) / 2; c.y = sg_mid(1.2).y
    ax = (top - low).normalized(); fw = Vector((0, -1, 0)); nrm = ax.cross(fw).normalized(); pts = []
    for i in range(k + 1):
        q = math.radians(span[0] + (span[1] - span[0]) * i / k); d = ax * math.cos(q) + fw * math.sin(q); at = _cast(ob, c + d * 0.8, -d, off)
        pts.append((at if at is not None else c + d * 0.2, d))
    full = abs(span[1] - span[0]) >= 359
    if full: pts = pts[:-1]
    P_ = [p for p, _ in pts]; m_ = len(P_)
    for _ in range(2): P_ = [(P_[i - 1] + 2 * P_[i] + P_[(i + 1) % m_]) / 4 if full or 0 < i < m_ - 1 else P_[i] for i in range(m_)]
    P_ = [p if (p - c).length > (q[0] - c).length - 0.004 else q[0] for p, q in zip(P_, pts)]
    rings = [[p - nrm * w - d * th * 0.5, p + nrm * w - d * th * 0.5, p + nrm * w + d * th * 0.5, p - nrm * w + d * th * 0.5] for p, (_, d) in zip(P_, pts)]
    if full: rings.append(rings[0])
    g_loft(rings, m, bone, caps=(not full, not full), sharp=30)
    return [(p, d, nrm) for p, (_, d) in zip(P_, pts)]
def sg_hipbag(a, z, size, m, flap=None, bone="pelvis", off=0.0, objs=(), up=0.0):   # a pouch on the belt, its back to the body
    a = math.radians(a); d = Vector((math.sin(a), -math.cos(a), 0)); hb = bpy.data.objects["human"]; c = sg_mid(z); at = _cast([hb, *objs], c + d * 0.7, -d, 0.0) or c + d * 0.17
    sd = Vector((math.cos(a), math.sin(a), 0)); q = at + d * (size[1] / 2 + off); q.z = z
    g_box(q, size, m, bone, (sd, d, Vector((0, 0, 1))), 0.008)
    if flap: g_box(q + d * 0.004 + Vector((0, 0, size[2] * 0.3)), (size[0] * 1.06, size[1] * 1.04, size[2] * 0.42), flap, bone, (sd, d, Vector((0, 0, 1))), 0.008); g_studs([(q + d * (size[1] / 2 + 0.006) + Vector((0, 0, size[2] * 0.16)), d)], "brass", bone, 0.007)
    return q, d
def s_pads(hold, k, inlay=False):   # shoulder plates: their rolled rims, rivets, and a star let into the top one
    def f(p, n, ao):
        PL = [q for v in hold["pads"].values() for q in v]; r = plate_rim(p, PL)
        if r == "ink": return SGC["ink"]
        if r == "edge": return sl(k + "l", p, n, 1.0, metal=True)
        if r == "rivet": return SGC["brassl"]
        if inlay:
            pl, t, a, _, _ = plate_at(p, PL)
            i = star8((t - 0.45) * pl[5], math.radians(a) * pl[4], 0.034)
            if i == 1: return sl("brassl", p, n, ao, metal=True)
            if i == 2: return sl(k + "d", p, n, ao)
        return base(p, n, ao)
    base = s_metal(k); return f
def sg_scarf(H, m, u=-0.105, r=0.088, turns=3, fat=0.026, fw=0.004):   # wound round neck and jaw
    for i in range(turns): g_bead(H.ring(u - 0.027 * i, r + 0.008 * i, 16, tilt=0.012, ph=1.9 * i, fw=fw), fat, m, "head" if i == 0 else "chest", closed=True, sides=6)

def sg_sleeve(s, m, a=0.0, b=0.9, r0=0.075, r1=0.075, fold=0.05, n=12, cuff=None, drop=0.0, bone=None):
    # a sleeve over the arm: along a..b, 0 the shoulder, 1 the elbow, 2 the wrist; drop lets a wide cuff hang under the wrist
    j = [JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"], JOINTS[f"wrist.{s}"]]; k = max(3, int((b - a) * 5) + 1); rings = []; d1, d2 = (j[1] - j[0]).normalized(), (j[2] - j[1]).normalized()
    for i in range(k + 1):
        t = a + (b - a) * i / k; c = j[0].lerp(j[1], t) if t <= 1 else j[1].lerp(j[2], t - 1); d = d1.lerp(d2, sstep((t - 0.75) / 0.5)).normalized()
        f_ = (Vector((0, 0, 1)) - d * d.z).normalized(); sd = f_.cross(d); r = r0 + (r1 - r0) * (i / k); dn = drop * max(0.0, i / k - 0.35) ** 1.5 * 1.9
        rings.append([c + (sd * math.sin(q) + f_ * math.cos(q)) * r * (1 + fold * math.sin(q * 3 + i * 1.8) * min(1, i)) - f_ * (dn * max(0.0, -math.cos(q)) ** 1.5) for q in (2 * math.pi * u / n for u in range(n))])
    o = g_loft(rings, m, bone, caps=(False, False), sharp=80, thick=0.006)
    if cuff: g_bead(rings[-1], 0.0085, cuff, bone, closed=True)
    return rings
def sg_helm(H, m, rim=None, tall=0.3, r=0.112, low=0.03, neck=None, cheeks=None, nasal=True, knob=None, seg=18, band=True):
    # a pointed helmet, wide enough for the head: drawn up to its spike; neck: lames down the nape in that metal
    k = r / 0.105
    H.turn([(low, r), (0.075, r * 1.0), (0.115, r * 0.9), (0.15, r * 0.69), (0.178, r * 0.42), (0.2, r * 0.2), (0.2 + (tall - 0.2) * 0.45, 0.011), (tall - 0.012, 0.008), (tall, 0.002)], m, seg)
    if knob: g_ball(H(0, 0.2 + (tall - 0.2) * 0.35, 0), 0.018, knob, "head", seg=8, rings=5)
    if band: H.turn([(low - 0.012, r + 0.008), (low + 0.024, r + 0.009)], rim or m, seg, thick=0.006, cap=False)
    if nasal: a, b = H(0, low + 0.05, r * 1.12 + 0.009), H(0, low - 0.085, r * 1.12 + 0.002); g_plate([a - H.a * 0.009, a + H.a * 0.009, b + H.a * 0.012 + H.u * 0.012, b - H.u * 0.008, b - H.a * 0.012 + H.u * 0.012], H.f, 0.008, rim or m, "head")
    if neck:
        for i in range(3): H.turn([(low - 0.012 - 0.034 * i, r + 0.004 + 0.012 * i), (low - 0.05 - 0.034 * i, r + 0.02 + 0.014 * i)], neck, 12, arc=(100, 260), thick=0.007, cap=False)
    if cheeks:
        for x in (1, -1): H.turn([(low, r + 0.002), (low - 0.06, r + 0.004), (low - 0.11, r * 0.98), (low - 0.135, r * 0.9)], cheeks, 4, arc=(x * 48, x * 104), thick=0.007, cap=False)
def sg_disc(c, d, r, m, rim=None, bone="chest", up=Vector((0, 0, 1)), boss=0.02, seg=16):   # a round mirror plate, its back at c, facing d
    d = d.normalized(); g_turn(c, c + d, [(-0.004, r), (0.007, r * 0.97), (0.007 + boss * 0.6, r * 0.5), (0.007 + boss, 0.004)], m, bone, seg, up)
    if rim: _, a, b = g_frame(c, c + d, up); g_bead([c + d * 0.006 + (a * math.sin(q) + b * math.cos(q)) * r for q in (2 * math.pi * i / seg for i in range(seg))], 0.0075, rim, bone, closed=True)
def s_disc(k, C, d, r, up=Vector((0, 0, 1))):   # painted with a star in a ring; C: a dict filled with the disc's middle
    base = s_metal(k); d = d.normalized(); a = up.cross(d).normalized(); b = d.cross(a)
    def f(p, n, ao):
        q = p - C["c"]; u, v = q.dot(a), q.dot(b); h = math.hypot(u, v) / r
        if 0.8 < h < 0.86: return SGC["ink"]
        i = star8(u, v, r * 0.72)
        if i == 1: return sl("brassl" if n.dot(PSX_LIGHT) > 0 else "brass", p, n, ao, metal=True)
        if i == 2: return sl(k + "d", p, n, ao)
        return base(p, n, ao)
    return f
def sg_front(z, a=0.0, out=0.0, objs=()):   # the point on the trunk (and objs) at height z, a degrees round from the front, and the way out
    d = Vector((math.sin(math.radians(a)), -math.cos(math.radians(a)), 0)); c = sg_mid(z); at = _cast([bpy.data.objects["human"], *objs], c + d * 0.8, -d, out)
    return at if at is not None else c + d * (0.15 + out), d
def sg_back(z): return sg_front(z, 180)[0].y

def azeb():
    # Azeb (class A, 25 mm): the Sultanate's light foot, on the owner's references as cues only. A turban of the seat colour wound
    # round a small brass cap, two barred feathers, a hide gas mask with round goggles and a slatted filter box, a scarf of the
    # seat colour; a pale coat under a short shoulder cape, mail sleeves, a riveted boss on the right shoulder, cartridge pouches over
    # a broad sash, powder tubes, brass tokens and flasks on cords, soft slouched boots, a canvas pack with a blanket roll.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 1000; PAINT = sg_paint; TEX_SIZES = {"Body": 512, "Chest": 1024, "Helmet": 512, "Coat": 1024, "Back": 512}
    lea = sgm(s_hide(), "4a3222"); dk = sgm(s_hide("rubber"), "2a2a28"); br = sgm(s_metal("brass", wear=0.5), "7a6533"); fc = sgm(s_face, "cfc4b0"); irn = sgm(s_metal("dsteel", wear=0.6), "3a3d42"); Z = Vector((0, 0, 1))
    sk = sgm(sg_body(s_wool("cream"), s_mail_arm, s_wool("sand"), s_hide(), s_hide(), s_hide(), s_wool("cream")), "b8a988")
    sg_man("averagemuscle-averageweight", 1, 1000, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, lea)
    toeless_feet(sk); pants = sg_salvar(sgm(s_wool("sand"), "75653f"), 1.0)
    module("Greave")
    for s in ("L", "R"):   # soft boots, slouched in folds
        k, a = JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; L = (k - a).length
        g_turn(a - Z * 0.03, k, [(0.0, 0.056), (0.05, 0.062), (0.085, 0.056), (0.13, 0.071), (0.165, 0.062), (0.21, 0.078), (0.25, 0.069), (0.295, 0.083), (0.3, 0.09), (0.33, 0.088)], lea, f"lowerleg.{s}", 14, caps=(False, False), thick=0.007, sharp=80, lump=lambda j_, q: 0.05 * math.sin(2 * q + 1.7 * j_))
        _, u1, u2 = g_frame(a - Z * 0.03, k); m0 = (a - Z * 0.03).lerp(k, 0.4); g_bead([m0 + (u1 * math.sin(q) + u2 * math.cos(q)) * 0.071 for q in (2 * math.pi * i / 12 for i in range(12))], 0.0085, dk, f"lowerleg.{s}", closed=True)
    H = SgHead(); module("Chest"); hm = {}; ct = sgm(s_wool("cream", folds=1), "b8a988"); mail = sgm(s_mail_arm, "3e4143")
    for s in ("L", "R"): sg_sleeve(s, mail, 0.1, 1.42, 0.074, 0.071, 0.05); sg_bracer(s, lea, dk, 0.5, 0.98, 0.054, 0.05)
    sg_shell([(0.99, 0.014), (1.08, 0.014), (1.18, 0.014), (1.28, 0.013), (1.37, 0.01)], ct)
    sk1 = sg_coat(sgm(s_wool("cream", folds=1, stripe=("madder", 1.0, 0.0), hem=hm), "b8a988"), 0.4, 0.25, 22, 1.0, pants, 190, 0.015, r_top=0.16)
    module("Chest"); cp = sg_mantle(sgm(s_wool("cream", folds=1), "b8a988"), 0.03, sgm(s_wool("sand"), "75653f"), back=0.62)
    module("Hip"); sg_shell([(1.0, 0.038), (1.012, 0.045), (1.048, 0.045), (1.06, 0.036)], lea, "pelvis", rim=dk, bead=0.004)
    for a in (-46, -23, 0, 23, 46):   # cartridge pouches along the belt
        p, d = sg_front(1.03, a, 0.066); sd = Z.cross(d).normalized(); g_box(p, (0.058, 0.038, 0.074), lea, "pelvis", (sd, d, Z), 0.008); g_box(p + d * 0.004 + Z * 0.022, (0.062, 0.042, 0.032), dk, "pelvis", (sd, d, Z), 0.007); g_studs([(p + d * 0.026 + Z * 0.01, d)], br, "pelvis", 0.007)
    module("Body"); sash = sg_sash(z0=0.915, z1=1.015, out=0.056, tails=2, skirts=[sk1, *pants]); module("Hip")
    def cord(a, z0, z1, out=0.02):   # hung from the sash over the coat
        p1, d = sg_front(z1, a, out, [sk1]); p0 = sg_front(z0, a, 0.062)[0]; g_bead([p0, p0.lerp(p1, 0.5) + d * 0.004, p1], 0.0045, dk, "pelvis", sides=4); return p1, d
    for a, z, r in ((-40, 0.83, 0.04), (-52, 0.8, 0.032), (-63, 0.845, 0.028)): p, d = cord(a, 0.95, z + r * 0.9); sg_disc(p - Z * r * 0.9 - d * 0.006, d, r, br, br, "pelvis", boss=0.012, seg=12)
    for a, z, k in ((68, 0.82, "verd"), (80, 0.845, "madder")):
        p, d = cord(a, 0.95, z + 0.045, 0.034); gl = sgm(s_metal(k, wear=0.2), "3f5c52"); g_turn(p - Z * 0.09, p, [(0, 0.016), (0.008, 0.024), (0.055, 0.024), (0.07, 0.012), (0.088, 0.012)], gl, "pelvis", 9, d); g_turn(p - Z * 0.012, p + Z, [(0, 0.015), (0.02, 0.015), (0.024, 0.004)], lea, "pelvis", 8, d)
    sg_hipbag(-82, 0.92, (0.09, 0.05, 0.11), lea, dk, off=0.05); q, d = sg_hipbag(128, 0.92, (0.02, 0.02, 0.02), lea, None, off=0.055)   # and a water flask
    g_ball(q, 0.064, sgm(s_hide("sand"), "75653f"), "pelvis", (0.95, 0.6, 1.1), 10, 7); g_turn(q + Z * 0.062, q + Z, [(0, 0.02), (0.025, 0.015), (0.045, 0.019), (0.05, 0.004)], lea, "pelvis", 8)
    module("Back"); cv = sgm(s_wool("sand", mud=0.1), "75653f"); yb = max(sg_front(z, 180, 0.055)[0].y for z in (1.1, 1.2, 1.3))
    c = Vector((0, yb + 0.05, 1.2)); g_box(c, (0.25, 0.1, 0.26), cv, "chest", bevel=0.028); g_box(c + Vector((0, 0.012, 0.075)), (0.262, 0.1, 0.125), lea, "chest", bevel=0.02)
    for x in (-0.07, 0.07): g_box(c + Vector((x, 0.064, 0.0)), (0.022, 0.008, 0.18), dk, "chest", bevel=0.002); g_box(c + Vector((x, 0.07, -0.02)), (0.032, 0.01, 0.026), br, "chest", bevel=0.003)
    rl = c + Vector((0, 0.005, 0.18)); wl = s_wool("olive"); X = Vector((1, 0, 0))   # the blanket roll, coiled at its ends
    def coil(p, n, ao): q_ = p - rl; return sl("olived", p, n, ao) if abs(n.x) > 0.7 and ((math.hypot(q_.y, q_.z) - 0.0025 * math.atan2(q_.z, q_.y)) / 0.0157) % 1.0 < 0.35 else wl(p, n, ao)
    g_turn(rl - X * 0.175, rl + X, [(0, 0.05), (0.006, 0.056), (0.1, 0.054), (0.175, 0.057), (0.25, 0.054), (0.344, 0.056), (0.35, 0.05)], sgm(coil, "4a4b34"), "chest", 12, lump=lambda j_, q: 0.03 * math.sin(3 * q + j_))
    for x in (-0.09, 0.09): g_bead([rl + Vector((x, 0.058 * math.sin(q), 0.058 * math.cos(q))) for q in (2 * math.pi * i / 12 for i in range(12))], 0.008, dk, "chest", closed=True)
    for x in (1, -1):   # its straps over the shoulders and down to the belt, three powder tubes on each
        sh = JOINTS["upperarm01." + ("L" if x > 0 else "R")]; pts = [sg_front(z, a * x, 0.013, [cp])[0] for z, a in ((1.07, 40), (1.16, 38), (1.25, 36), (1.33, 40))]
        for y_ in (-0.05, 0.02, 0.08, 0.12):
            at = _cast([bpy.data.objects["human"], cp], Vector((sh.x * 0.6, sg_mid(1.38).y + y_, 1.9)), Vector((0, 0, -1)), 0.012)
            if at is not None: pts.append(at)
        pts.append(Vector((0.1 * x, yb + 0.04, 1.4))); g_bead(g_curve(pts, 3), 0.0135, lea, "chest", sides=6)
        g_box(pts[2] + sg_front(1.25, 36 * x)[1] * 0.008, (0.036, 0.014, 0.03), br, "chest", (Z.cross(sg_front(1.25, 36 * x)[1]).normalized(), sg_front(1.25, 36 * x)[1], Z), 0.004)
    for a in (-13, 0, 13):   # turned wooden powder tubes on cords, from the scarf
        p, d = sg_front(1.215 - 0.012 * (a == 0), a, 0.024, [cp]); p0 = sg_front(1.36, a * 0.6, 0.02, [cp])[0]; g_bead([p0, p + Z * 0.05], 0.004, dk, "chest", sides=4)
        g_turn(p - Z * 0.05, p, [(0, 0.008), (0.008, 0.016), (0.02, 0.013), (0.07, 0.014), (0.08, 0.018), (0.09, 0.012), (0.108, 0.009)], sgm(s_hide("madder"), "5c3024"), "chest", 8, d)
    sh = JOINTS["upperarm01.R"]; d = Vector((-0.86, -0.36, 0.36)).normalized(); c = _cast([bpy.data.objects["human"], cp], sh + d * 0.6 - Z * 0.02, -d, 0.004) or sh + d * 0.09   # the boss on the shoulder
    C = {"c": c}; b_ = s_metal("brass", wear=0.6); u1 = Z.cross(d).normalized(); u2 = d.cross(u1)
    def boss(p, n, ao): h = math.hypot((p - c).dot(u1), (p - c).dot(u2)) / 0.098; return SGC["ink"] if 0.8 < h < 0.84 or 0.38 < h < 0.42 else b_(p, n, ao)
    module("Pauldrons"); g_turn(c, c + d, [(-0.02, 0.1), (-0.004, 0.098), (0.012, 0.082), (0.02, 0.05), (0.024, 0.04), (0.044, 0.03), (0.052, 0.004)], sgm(boss, "7a6533"), "upperarm.R", 18, Z); g_bead([c - d * 0.014 + (u1 * math.sin(q) + u2 * math.cos(q)) * 0.1 for q in (2 * math.pi * i / 18 for i in range(18))], 0.008, br, "upperarm.R", closed=True)
    g_studs([(c + d * 0.017 + (u1 * math.sin(q) + u2 * math.cos(q)) * 0.066, d) for q in (2 * math.pi * i / 8 for i in range(8))], br, "upperarm.R", 0.0095)
    module("Helmet")
    H.turn([(0.07, 0.092), (0.03, 0.097), (-0.02, 0.098), (-0.06, 0.092), (-0.1, 0.08), (-0.125, 0.066)], dk, 18, 1.1, cap=False)
    H.turn([(0.05, 0.104), (-0.03, 0.106), (-0.09, 0.1), (-0.14, 0.1), (-0.18, 0.106)], "accentcloth", 14, arc=(82, 278), thick=0.008, cap=False)
    def lens(p, n, ao): q_ = H.of(p); return SGC["giltl"] if 0.012 < q_[1] < 0.021 else (SGC["emberd"].lerp(SGC["ink"], 0.55) if q_[1] > -0.006 else SGC["emberd"].lerp(SGC["gilt"], 0.35))
    for x in (1, -1):
        cc = H(0.041 * x, 0.006, 0.09); d = (H.f + H.a * 0.3 * x).normalized(); g_turn(cc, cc + d, [(0, 0.036), (0.02, 0.035), (0.025, 0.029)], br, "head", 12, H.u); g_turn(cc + d * 0.015, cc + d, [(0, 0.028), (0.01, 0.023), (0.013, 0.003)], sgm(lens, "9a7a32"), "head", 10, H.u)
    a, b = H(0, -0.03, 0.095), H(0, -0.09, 0.15); g_turn(a, b, [(0, 0.036), (0.03, 0.034), (0.055, 0.026), (0.075, 0.024)], dk, "head", 10, H.a); g_bead(H.ring(-0.035, 0.1, 12, 1.12, arc=(-76, 76)), 0.0065, lea, "head")
    fw = (H.f * 0.96 - H.u * 0.28).normalized(); up = H.a.cross(fw).normalized(); up = up if up.z > 0 else -up; fb = b + fw * 0.022 - up * 0.038; bb = s_metal("brass", wear=0.7)
    def slats(p, n, ao): v = (p - fb).dot(up); return SGC["ink"] if n.dot(fw) > 0.7 and abs((p - fb).dot(H.a)) < 0.026 and abs(v) < 0.036 and (v / 0.0165) % 1.0 < 0.36 else bb(p, n, ao)
    g_box(fb, (0.074, 0.052, 0.104), sgm(slats, "7a6533"), "head", (H.a, fw, up), 0.007)
    for t in (-0.05, 0.05): g_box(fb + up * t, (0.082, 0.06, 0.012), irn, "head", (H.a, fw, up), 0.003)
    H.turn([(0.07, 0.092), (0.12, 0.084), (0.15, 0.062), (0.168, 0.032), (0.178, 0.013), (0.2, 0.011), (0.212, 0.004)], br, 16)
    sg_turban(H, u=0.082, r=0.104, fat=0.034, turns=5, spread=0.032, tail=False)
    q0 = [H(-0.05, 0.085, 0.142), H(0.0, 0.11, 0.15), H(0.05, 0.082, 0.14)]; g_disc = H(0.0, 0.092, 0.142); sg_disc(g_disc, H.f, 0.024, br, br, "head", H.u, 0.01, 10)
    fe = s_wool("cream", mud=0.0); Q = H(-0.1, 0.1, -0.03); fu = (H.u * 0.93 - H.a * 0.3 - H.f * 0.2).normalized(); fb_ = (-H.f * 0.9 - H.a * 0.35).normalized()
    def feather(p, n, ao): t = (p - Q).dot(fu); return SGC["ink"] if t > 0.215 or 0.13 < t < 0.143 or 0.17 < t < 0.183 else fe(p, n, ao)
    fm = sgm(feather, "b8a988"); sg_plume(Q, fu, fb_, fm, 0.27, 1, 0.029); sg_plume(Q + H.f * 0.02 - H.a * 0.006, (fu - H.f * 0.35).normalized(), fb_, fm, 0.22, 1, 0.026)
    module("Body")
    for i in range(3): g_bead(H.ring(-0.15 - 0.028 * i, 0.096 + 0.011 * i, 16, tilt=0.012, ph=1.9 * i, fw=-0.004), 0.027, "accentcloth", "head" if i == 0 else "chest", closed=True, sides=6)

def sapper():
    # Sapper (class A, 25 mm): a stocky siege worker. A brimmed iron siege hat with lames down the nape and cloth of the seat
    # colour wound on it, round goggles over a breathing mask, a hide apron over a padded coat, knee plates, thick gloves; on the back a frame of
    # three clay-and-iron mines under a coil of fuse.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 1000; PAINT = sg_paint; TEX_SIZES = {"Body": 1024, "Chest": 512, "Helmet": 512, "Back": 512}
    sk = sgm(sg_body(s_quilt("olive"), s_quilt("olive"), s_wool("sand", mud=0.8), s_wrap("linen"), s_hide(), None, s_wool("olive")), "4a4b34"); fc = sgm(s_face, "cfc4b0"); hide = sgm(s_hide(), "4a3222"); iron = sgm(s_metal("dsteel", wear=0.8), "3a3d42")
    sg_man("averagemuscle-averageweight", 2, 1000, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, sgm(s_hide(), "4a3222"), bulk=0.012, lean=0.06)
    toeless_feet(sk); pants = sg_salvar(sgm(s_wool("sand", mud=0.8), "75653f"), 0.92); H = SgHead(); hm = {}
    module("Chest"); br = sgm(s_metal("brass"), "7a6533")
    for s in ("L", "R"): sg_sleeve(s, sgm(s_quilt("olive"), "4a4b34"), 0.0, 0.5, 0.09, 0.084, 0.02, cuff=hide); sg_bracer(s, hide, iron, 0.25, 0.98, 0.058, 0.055)
    module("Body"); k1 = sg_coat(sgm(s_quilt("olive", hem=hm), "4a4b34"), 0.74, 0.23, 0, 1.0, pants, 90, 0.0, r_top=0.17)
    module("Chest"); hidef = sgm(s_hide("hide", lambda p: abs(abs(p.x) - 0.105) < 0.0025), "4a3222")
    o, r_ = sg_shell([(1.0, 0.022), (1.1, 0.02), (1.2, 0.018), (1.3, 0.016), (1.37, 0.014)], hidef, arc=(-52, 52), n=12, thick=0.008, rim=hide, bead=0.006)
    module("Coat"); ap = sg_panel(hidef, [1.0, 0.95, 0.88, 0.81, 0.74, 0.67, 0.6, 0.54], (0.13, 0.15), 0.022, [k1, *pants], cols=8)
    module("Body"); sg_sash("accentcloth", 0.95, 1.06, 0.045, 1, [k1, *pants, ap]); module("Hip")
    sg_hipbag(-75, 0.9, (0.1, 0.06, 0.11), hide, sgm(s_hide(), "4a3222"), off=0.05); sg_hipbag(78, 0.9, (0.075, 0.05, 0.12), hide, iron, off=0.05)
    module("Chest")
    for x in (1, -1):   # the frame's straps
        pts = [sg_front(z, a * x, 0.026)[0] for z, a in ((1.09, 38), (1.2, 34), (1.3, 32), (1.385, 40))]; sh = JOINTS["upperarm01." + ("L" if x > 0 else "R")]; pts += [Vector((sh.x * 0.6, sg_mid(1.38).y, sh.z + 0.075)), Vector((sh.x * 0.58, sg_back(1.36) + 0.02, 1.4))]
        c_ = g_curve(pts, 3); g_loft([[q + Vector((w * x, 0, 0)) + Vector((0, h, 0)) for w, h in ((-0.018, 0), (0.018, 0), (0.018, 0.009), (-0.018, 0.009))] for q in c_], hide, "chest", sharp=30)
    module("Back"); yb = sg_back(1.25) + 0.028; wood = sgm(s_hide("sand"), "6b5534"); clay = sgm(s_metal("bronze", wear=0.9), "77552c")
    for x in (-0.09, 0.09): g_box((x, yb, 1.2), (0.026, 0.022, 0.46), wood, "chest")
    for z in (1.0, 1.4): g_box((0, yb + 0.004, z), (0.25, 0.02, 0.03), wood, "chest")
    for i, z in enumerate((1.05, 1.17, 1.29)):   # mines, one over the other
        c = Vector((0.006 * (-1) ** i, yb + 0.105, z)); g_turn(c - Vector((0, 0, 0.052)), c + Vector((0, 0, 1)), [(0, 0.075), (0.018, 0.096), (0.06, 0.096), (0.082, 0.07), (0.092, 0.03), (0.108, 0.028)], iron if i != 1 else clay, "chest", 14)
        g_bead([c + Vector((0.099 * math.cos(q), 0.099 * math.sin(q), -0.012)) for q in (2 * math.pi * k / 14 for k in range(14))], 0.008, br, "chest", closed=True)
        g_studs([(c + Vector((0.095 * math.cos(q), 0.095 * math.sin(q), 0.018)), Vector((math.cos(q), math.sin(q), 0))) for q in (math.radians(d) for d in (15, 55, 90, 125, 165))], br, "chest", 0.009)
    for x in (-0.06, 0.06): g_bead([Vector((x, yb + 0.01, 1.0)), Vector((x, yb + 0.205, 1.0)), Vector((x, yb + 0.21, 1.2)), Vector((x, yb + 0.19, 1.38)), Vector((x, yb + 0.01, 1.4))], 0.009, hide, "chest")
    rp = sgm(s_wrap("linen", 0.014, 2.0), "7e6c48"); c = Vector((0, yb + 0.1, 1.43))
    for i in range(4): g_bead([c + Vector(((0.082 - 0.012 * (i % 2)) * math.cos(q), (0.082 - 0.012 * (i % 2)) * math.sin(q), 0.02 * i + 0.006 * math.sin(q + i))) for q in (2 * math.pi * k / 14 for k in range(14))], 0.0125, rp, "chest", closed=True)
    module("Greave")
    for s in ("L", "R"): sg_greave(s, iron, br, r=0.068, knee=iron)
    module("Helmet"); g = sgm(s_metal("dsteel", inlay=None, wear=0.8), "3a3d42")
    H.turn([(0.052, 0.17), (0.06, 0.176), (0.074, 0.118), (0.11, 0.112), (0.15, 0.088), (0.178, 0.045), (0.186, 0.005)], g, 20); H.turn([(0.06, 0.104), (0.052, 0.17)], g, 20, cap=False)
    g_bead(H.ring(0.056, 0.173, 20), 0.0085, br, "head", closed=True)
    for i in range(3): g_bead(H.ring(0.088 + 0.008 * i, 0.116 - 0.004 * i, 18, tilt=0.012, ph=2.2 * i), 0.02, "accentcloth", "head", closed=True)
    for i in range(4): H.turn([(0.05 - 0.04 * i, 0.112 + 0.014 * i), (0.006 - 0.04 * i, 0.13 + 0.016 * i)], g, 12, arc=(82, 278), thick=0.007, cap=False)
    msk = sgm(s_hide(seam=lambda p: abs(H.of(p)[0]) < 0.002), "4a3222"); H.turn([(0.06, 0.09), (0.0, 0.093), (-0.05, 0.09), (-0.1, 0.082), (-0.125, 0.082)], msk, 16, cap=False); H.turn([(-0.1, 0.09), (-0.14, 0.094), (-0.18, 0.1), (-0.215, 0.125)], sgm(s_wool("madder", folds=1), "5c3024"), 16, cap=False)
    gl = sgm(s_metal("verd", wear=0.2), "5f8274")
    for x in (1, -1):
        c = H(0.041 * x, 0.008, 0.088); d = (H.f + H.a * 0.22 * x).normalized(); g_turn(c, c + d, [(0, 0.034), (0.026, 0.035)], br, "head", 12, H.u); g_turn(c + d * 0.02, c + d, [(0, 0.03), (0.012, 0.026), (0.016, 0.003)], gl, "head", 12, H.u)
    c = H(0, -0.068, 0.082); d = (H.f - H.u * 0.35).normalized(); g_turn(c, c + d, [(0, 0.04), (0.03, 0.042), (0.034, 0.05), (0.07, 0.05), (0.078, 0.04), (0.079, 0.004)], iron, "head", 12, H.u)
    module("Body")

def janissary():
    # Janissary (class A, 32 mm): the Sultanate's heavy line. A tall folded cap of the seat colour with a steel brow plate, its
    # sleeve hanging down the back; mail to the eyes; a lamellar coat with a mirror plate on breast and back, plates on the
    # shoulders, a long wool coat with its corners turned back over the thighs, bracers and greaves. Broad and square.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 1000; PAINT = sg_paint; TEX_SIZES = {"Body": 1024, "Chest": 1024, "Helmet": 512, "Coat": 512}
    sk = sgm(sg_body(s_wool("indigo"), s_wool("indigo"), s_wool("linen"), s_wool("linen"), s_hide(), None, s_mail), "39435a"); fc = sgm(s_face, "cfc4b0"); hide = sgm(s_hide(), "4a3222")
    st = sgm(s_metal("steel"), "565a5c"); br = sgm(s_metal("brass"), "7a6533"); ml = sgm(s_mail, "3e4143")
    sg_man("maxmuscle-averageweight", 1, 1000, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, hide, bulk=0.014, arms_out=0.03)
    toeless_feet(sk); pants = sg_salvar(sgm(s_wool("linen"), "93866a"), 0.95); H = SgHead(); hold = {}; C1, C2 = {}, {}
    module("Chest"); sc = sgm(s_scale("steel"), "565a5c")
    o, rr = sg_shell([(0.98, 0.034), (1.06, 0.026), (1.16, 0.026), (1.25, 0.027), (1.34, 0.022), (1.4, 0.014)], sc, rim=br)
    for C, a in ((C1, 0), (C2, 180)):
        p, d = sg_front(1.235, a, -0.006, [o]); C["c"] = p; dd = (d + Vector((0, 0, 0.12))).normalized(); m = sgm(s_disc("steel", C, dd, 0.092), "565a5c"); sg_disc(p, dd, 0.092, m, br, boss=0.012)
        for x in (1, -1):   # its straps
            q = [sg_front(1.235 + 0.1 * t, a + x * (30 + 9 * t), 0.004, [o])[0] for t in (0.0, 0.5, 1.0, 1.35)]; g_bead(q, 0.0085, hide, "chest")
    hold["pads"] = sg_pads([sgm(s_pads(hold, "steel", True), "565a5c")], br, plates=((0.016, 0.0, 0.1), (0.008, 0.06, 0.1), (0.0, 0.12, 0.1)), room=0.016)
    for s in ("L", "R"): sg_sleeve(s, ml, 0.1, 0.85, 0.084, 0.078, 0.02); sg_bracer(s, st, br, 0.18, 0.95, 0.06, 0.05)
    hm = {}; coat = sgm(s_wool("indigo", folds=1, stripe=("madder", 1.0, 0.0), hem=hm), "39435a")
    c1 = sg_coat(coat, 0.38, 0.28, 34, 1.0, pants, 170, 0.0, r_top=0.18)
    module("Body"); sg_sash("accentcloth", 0.945, 1.05, 0.05, 2, [c1, *pants]); module("Hip"); sg_hipbag(-68, 0.92, (0.09, 0.05, 0.1), hide, hide, off=0.06); sg_hipbag(100, 0.93, (0.08, 0.05, 0.09), hide, hide, off=0.055)
    module("Greave")
    for s in ("L", "R"): sg_greave(s, st, br, r=0.068, z1=0.44, knee=st)
    module("Helmet"); sg_eyes(H); sg_veil(H, ml, -0.215, 0.103, 0.065, top=-0.012); m = sgm(s_metal("steel", inlay=lambda p: star8(H.of(p)[0], H.of(p)[1] - 0.115, 0.036)), "565a5c")
    H.turn([(0.028, 0.112), (0.07, 0.113)], br, 18, thick=0.008, cap=False); H.turn([(0.02, 0.119), (0.12, 0.118), (0.17, 0.105), (0.192, 0.095)], m, 8, arc=(-52, 52), thick=0.008, cap=False)
    # the cap: up from the band, over, and down the back
    path = [(0.04, 0.0, 0.104, 0.116), (0.1, 0.002, 0.103, 0.114), (0.17, 0.0, 0.099, 0.105), (0.235, -0.014, 0.094, 0.09), (0.285, -0.05, 0.092, 0.062)]
    rings = [[H(w * math.sin(q), u, f + dp * math.cos(q)) for q in (2 * math.pi * i / 16 for i in range(16))] for u, f, w, dp in path]
    for (u, f), (w, dp) in zip([(0.262, -0.118), (0.17, -0.158), (0.06, -0.178), (-0.05, -0.198), (-0.16, -0.225), (-0.22, -0.235)], [(0.092, 0.034), (0.09, 0.026), (0.09, 0.022), (0.094, 0.02), (0.1, 0.018), (0.102, 0.014)]):
        rings.append([H(w * math.sin(q), u + (0.03 if u > 0.2 else 0.0) * math.cos(q), f + dp * math.cos(q)) for q in (2 * math.pi * i / 16 for i in range(16))])
    g_loft(rings, "accentcloth", "head", caps=(False, True), sharp=80)
    g_turn(H(0, 0.1, 0.13), H(0, 0.4, 0.15), [(0, 0.012), (0.08, 0.013), (0.1, 0.018), (0.12, 0.008), (0.2, 0.004)], br, "head", 8)
    module("Body")

def yuzbasi():
    # Yuzbasi (class A, 32 mm): a captain of the line. A great wound turban of the seat colour on a gilt pointed helm with a
    # plume, mail to the eyes, a gilt cuirass of fluted plate, a long open kaftan with hanging sleeves and a fur collar, a
    # sash and a half cape. Upright, one foot ahead.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 1000; PAINT = sg_paint; TEX_SIZES = {"Body": 512, "Chest": 1024, "Helmet": 512, "Coat": 1024}
    sk = sgm(sg_body(s_wool("linen"), s_wool("linen", stripe=("plum", 0.05, 0.3)), s_wool("madder"), s_hide(), s_hide("flesh"), None, s_mail), "93866a"); fc = sgm(s_face, "cfc4b0"); hide = sgm(s_hide(), "4a3222")
    gd = sgm(s_metal("gilt", wear=0.25), "9a7a32"); ml = sgm(s_mail, "3e4143"); st = sgm(s_metal("steel"), "565a5c")
    sg_man("averagemuscle-averageweight", 1, 1000, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, sgm(s_hide("flesh"), "8c7a62"), bulk=0.008, arms_out=0.03, lean=-0.01)
    toeless_feet(sk); pants = sg_salvar(sgm(s_wool("madder"), "5c3024"), 1.05); H = SgHead(); hm = {}
    def flute(p):
        a = math.degrees(math.atan2(p.x, -(p.y - sg0.y))); b = abs(abs(a) - 26) < 2.0 or abs(abs(a) - 52) < 2.0 or abs(p.z - 1.13) < 0.005 or abs(p.z - 1.345) < 0.005
        i = star8(p.x, p.z - 1.24, 0.062) if p.y < sg0.y else 0
        return i if i else (1 if b else 0)
    module("Chest"); sg0 = sg_mid(1.2)
    o, _ = sg_shell([(1.02, 0.026), (1.09, 0.02), (1.17, 0.024), (1.26, 0.026), (1.34, 0.02), (1.4, 0.012)], sgm(s_metal("steel", inlay=flute, wear=0.3), "565a5c"), rim=gd)
    kf = sgm(s_wool("plum", folds=1, stripe=("gilt", 1.0, 0.0), hem=hm), "46303e"); kt = sgm(s_wool("plum", folds=1), "46303e"); fur = sgm(s_fur(), "4a3a2c")
    sg_shell([(1.0, 0.04), (1.12, 0.036), (1.24, 0.04), (1.34, 0.036), (1.415, 0.022)], kt, arc=(46, 314), n=20, thick=0.009, rim=gd, bead=0.0075)
    for s in ("L", "R"): sg_sleeve(s, kt, -0.05, 0.95, 0.098, 0.105, 0.05, cuff=gd, drop=0.1); sg_bracer(s, st, gd, 0.3, 0.98, 0.052, 0.046)
    c1 = sg_coat(kf, 0.2, 0.31, 32, 1.0, pants, 200, 0.0, r_top=0.185)
    nk = NECK; g_bead([Vector((0.145 * math.sin(q) * (1 - 0.1 * math.cos(q)), sg_mid(1.4).y - 0.115 * math.cos(q) - 0.0, 1.425 - 0.075 * max(0, math.cos(q)) ** 1.5 + 0.03 * max(0, -math.cos(q)))) for q in (math.radians(-158 + 316 * i / 18 + 180) for i in range(19))], [0.02] + [0.036] * 17 + [0.02], fur, "chest", sides=7)
    module("Body"); sg_sash("accentcloth", 0.945, 1.06, 0.055, 2, [c1, *pants]); g_disc = sg_front(1.0, 0, 0.055)[0]; module("Hip"); sg_disc(g_disc, Vector((0, -1, 0)), 0.04, gd, None, "pelvis", boss=0.014)
    sg_hipbag(-70, 0.94, (0.075, 0.045, 0.085), hide, hide, off=0.07)
    module("Greave")
    for s in ("L", "R"): sg_greave(s, st, gd, r=0.066, knee=st)
    module("Helmet"); sg_eyes(H, 0.095); sg_veil(H, ml, -0.21, 0.1, 0.075, top=-0.012); hg = sgm(s_metal("gilt", wear=0.25), "9a7a32")
    H.turn([(0.05, 0.1), (0.12, 0.1), (0.165, 0.082), (0.21, 0.048), (0.24, 0.02), (0.285, 0.01), (0.33, 0.003)], hg, 16); sg_turban(H, u=0.075, r=0.118, fat=0.041, turns=6, spread=0.042, tail=True)
    a = H(0, 0.03, 0.142 + 0.02); sg_disc(H(0, 0.085, 0.165), H.f, 0.03, hg, None, "head", up=H.u, boss=0.016); sg_plume(H(0, 0.1, 0.165), (H.u + H.f * 0.15).normalized(), -H.f, sgm(s_wool("cream"), "b8a988"), h=0.23, k=3, w=0.021)
    module("Body")

def alchemist():
    # Alchemist (class A, 32 mm): a master of the workshops afield. A closed brass breathing mask with round lenses under a wound
    # turban, a long robe with wide sleeves, a scorched hide apron with a rack of vials, and on the back a still: a copper
    # globe over a small furnace, its pipe led down into two glowing flasks, hoses to the mask.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 900; PAINT = sg_paint; TEX_SIZES = {"Body": 512, "Chest": 512, "Helmet": 512, "Coat": 1024, "Back": 512}
    hide = sgm(s_hide(), "4a3222"); br = sgm(s_metal("brass", wear=0.4), "7a6533"); cu = sgm(s_metal("bronze", wear=0.5), "77552c"); fc = sgm(s_face, "cfc4b0"); irn = sgm(s_metal("dsteel", wear=0.7), "3a3d42")
    sk = sgm(sg_body(s_wool("verd"), s_wool("linen"), s_wool("indigo"), s_hide(), s_hide(), None, s_wool("verd")), "3f5c52"); hm = {}
    sg_man("averagemuscle-minweight", 1, 900, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, hide, bulk=0.01, arms_out=0.03, lean=0.07)
    toeless_feet(sk); H = SgHead(); module("Chest"); vt = sgm(s_wool("verd", folds=1), "3f5c52")
    vo, _ = sg_shell([(1.0, 0.016), (1.12, 0.014), (1.24, 0.014), (1.34, 0.013), (1.41, 0.01)], vt)
    for s in ("L", "R"): sg_sleeve(s, vt, -0.05, 1.5, 0.082, 0.088, 0.05, cuff=br, drop=0.1)
    rb = sg_coat(sgm(s_wool("verd", folds=1, stripe=("brass", 1.0, 0.0), hem=hm), "3f5c52"), 0.13, 0.27, 0, 1.0, (), 190, 0.02, r_top=0.165)
    module("Chest"); hd = sgm(s_hide(seam=lambda p: abs(abs(p.x) - 0.1) < 0.0025), "4a3222"); sg_shell([(1.0, 0.03), (1.12, 0.026), (1.24, 0.026), (1.33, 0.022)], hd, arc=(-46, 46), n=10, rim=hide, thick=0.008, bead=0.006)
    module("Coat"); y0 = sg_front(1.0, 0, 0.034)[0].y; ap = sg_panel(hd, [1.0, 0.94, 0.86, 0.78, 0.7, 0.62, 0.54, 0.46, 0.4], (0.125, 0.14), 0.024, [rb], rag=0.03)
    module("Body"); sg_sash("accentcloth", 0.96, 1.05, 0.045, 1, [rb, ap]); module("Hip"); GL = [sgm(s_glow("glassg"), "7fd05a"), sgm(s_glow("ember"), "d8641c"), sgm(s_glow("violet"), "8a5ad0")]
    def vial(c, d, up, k, r=0.016, h=0.06, bone="chest"): g_turn(c, c + up, [(0, r * 0.7), (0.006, r), (h * 0.62, r), (h * 0.8, r * 0.5)], GL[k], bone, 8, d); g_turn(c + up * (h * 0.78), c + up, [(0, r * 0.62), (h * 0.22, r * 0.62)], hide, bone, 7, d)
    for i, a in enumerate((-30, -15, 0, 15, 30)):   # a rack of vials across the breast
        p, d = sg_front(1.235, a, 0.045); vial(p, d, Vector((0, 0, 1)), i % 3)
    g_bead([sg_front(1.255, a, 0.062)[0] for a in range(-44, 45, 11)], 0.0085, hide, "chest"); g_bead([sg_front(1.232, a, 0.045)[0] for a in range(-44, 45, 11)], 0.01, hide, "chest")
    for a, k in ((-62, 0), (-78, 1), (66, 2)): p, d = sg_front(0.9, a, 0.075); vial(p, d, Vector((0, 0, 1)), k, 0.027, 0.095, "pelvis")
    sg_hipbag(98, 0.92, (0.1, 0.05, 0.11), hide, hide, off=0.05)
    module("Back"); yb = sg_back(1.25) + 0.03
    for x in (1, -1): g_box((0.1 * x, yb, 1.2), (0.024, 0.024, 0.46), irn, "chest")
    for z in (0.99, 1.22, 1.42): g_box((0, yb, z), (0.24, 0.022, 0.026), irn, "chest")
    c = Vector((0.0, yb + 0.1, 1.0)); Z = Vector((0, 0, 1)); g_turn(c, c + Z, [(0, 0.082), (0.01, 0.09), (0.12, 0.09), (0.14, 0.07)], irn, "chest", 12)   # the furnace, its grate alight
    for x in (-0.034, 0, 0.034): g_box(c + Vector((x, 0.087, 0.06)), (0.014, 0.014, 0.06), GL[1], "chest")
    g_turn(c + Z * 0.13, c + Z, [(0, 0.05), (0.03, 0.085), (0.08, 0.108), (0.13, 0.108), (0.18, 0.085), (0.215, 0.045), (0.25, 0.034), (0.29, 0.04), (0.33, 0.052), (0.37, 0.046), (0.4, 0.02), (0.405, 0.003)], cu, "chest", 14)
    g_bead([c + Vector((0.11 * math.cos(q), 0.11 * math.sin(q), 0.235)) for q in (2 * math.pi * i / 14 for i in range(14))], 0.0085, br, "chest", closed=True)
    for x, k in ((1, 0), (-1, 2)):   # pipes over and down into the flasks
        f = c + Vector((0.155 * x, -0.01, 0.06)); g_bead(g_curve([c + Z * 0.47, c + Vector((0.08 * x, 0.005, 0.52)), c + Vector((0.145 * x, -0.005, 0.44)), f + Z * 0.13], 3), 0.0115, br, "chest", sides=6)
        g_turn(f, f + Z, [(0, 0.03), (0.02, 0.052), (0.06, 0.056), (0.1, 0.034), (0.12, 0.02), (0.15, 0.02)], GL[k], "chest", 10); g_bead([f + Vector((0.055 * math.cos(q), 0.055 * math.sin(q), 0.05)) for q in (2 * math.pi * i / 10 for i in range(10))], 0.007, br, "chest", closed=True)
        g_box((0.12 * x, yb + 0.07, 1.055), (0.09, 0.07, 0.018), irn, "chest")
        pts = [sg_front(z, a * x, 0.03)[0] for z, a in ((1.06, 50), (1.2, 40), (1.3, 38), (1.385, 46))]; sh = JOINTS["upperarm01." + ("L" if x > 0 else "R")]; pts += [Vector((sh.x * 0.62, sg_mid(1.38).y, sh.z + 0.08)), Vector((sh.x * 0.6, yb, 1.41))]; g_bead(g_curve(pts, 3), 0.014, hide, "chest", sides=6)
    module("Helmet"); ms = sgm(s_metal("brass", wear=0.4), "7a6533")
    H.turn([(0.06, 0.093), (0.02, 0.098), (-0.03, 0.097), (-0.08, 0.088), (-0.115, 0.075), (-0.125, 0.06)], ms, 18, cap=False); H.turn([(0.045, 0.1), (-0.02, 0.102), (-0.09, 0.093), (-0.14, 0.09), (-0.2, 0.105), (-0.215, 0.112)], sgm(s_wool("verd"), "3f5c52"), 14, arc=(76, 284), thick=0.007, cap=False)
    for x in (1, -1):
        cc = H(0.041 * x, 0.002, 0.094); d = (H.f + H.a * 0.28 * x).normalized(); g_turn(cc, cc + d, [(0, 0.036), (0.022, 0.036), (0.026, 0.03)], cu, "head", 12, H.u); g_turn(cc + d * 0.018, cc + d, [(0, 0.029), (0.012, 0.024), (0.016, 0.003)], GL[0], "head", 10, H.u)
        q = H(0.048 * x, -0.085, 0.07); d2 = (H.f * 0.8 + H.a * 0.75 * x - H.u * 0.35).normalized(); g_turn(q, q + d2, [(0, 0.026), (0.03, 0.027), (0.034, 0.033), (0.06, 0.033), (0.066, 0.004)], irn, "head", 10, H.u)
        e = q + d2 * 0.05; g_bead(g_curve([e, e + H.a * 0.06 * x - H.u * 0.05, H(0.15 * x, -0.17, -0.03), Vector((0.13 * x, yb - 0.01, 1.42)), Vector((0.07 * x, yb + 0.06, 1.36))], 4), 0.0125, sgm(s_wrap("rubber", 0.018, 0.0), "2a2a28"), None, sides=6)
    c3 = H(0, -0.05, 0.1); g_plate([c3 + H.u * 0.03 - H.a * 0.006, c3 + H.u * 0.03 + H.a * 0.006, c3 - H.u * 0.055 + H.a * 0.016, c3 - H.u * 0.055 - H.a * 0.016], H.f, 0.012, cu, "head")
    sg_turban(H, u=0.082, r=0.102, fat=0.036, turns=5, spread=0.034, crown=sgm(s_wool("verd"), "3f5c52"))
    module("Body")

def sg_panel(m, rows_z, wid, out=0.012, objs=(), y0=None, cols=8, wave=0.008, bone=None, sweep=0.02, rag=0.0, thick=0.01):
    # an apron or tabard down the front: each row clear of what is under it, never nearer than the one above. wid: half widths at its top and foot
    hb = bpy.data.objects["human"]; ob = [hb, *objs]; n = cols + 1; vs = []; last = [None] * n; R_ = len(rows_z)
    for j, z in enumerate(rows_z):
        t = j / (R_ - 1)
        for i in range(n):
            u = 2 * i / cols - 1; x = u * (wid[0] + (wid[1] - wid[0]) * t); zz = z + rag * t * t * (0.5 + 0.5 * math.sin(i * 2.7 + 1)); at = _cast(ob, Vector((x, -1.2, zz)), Vector((0, 1, 0))); y = at.y - out if at is not None and at.y < 0.05 else (last[i] if last[i] is not None else (y0 or -0.12))
            if last[i] is not None: y = min(y, last[i] + 0.012)
            last[i] = y; vs.append(Vector((x, y - wave * t * math.cos(u * 7 + j * 0.3) - sweep * t * t * (1 - u * u), zz)))
    for _ in range(2):
        ys = [v.y for v in vs]
        for j in range(1, R_):
            for i in range(n): a = [ys[k * n + l] for k, l in ((j - 1, i), (min(j + 1, R_ - 1), i), (j, max(0, i - 1)), (j, min(cols, i + 1)))]; vs[j * n + i].y = min(ys[j * n + i], 0.5 * ys[j * n + i] + 0.125 * sum(a))
    return g_mesh(vs, [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(R_ - 1) for i in range(cols)], m, bone, 80, thick=thick)
def sg_eyes(H, r=0.097): H.turn([(-0.03, r), (0.05, r)], sgm(s_ink, "1c1a17"), 16, 1.1, arc=(-80, 80), cap=False)   # darkness behind an eye slit
def sg_cape(m="accentcloth", top=1.4, bot=0.42, w0=0.165, w1=0.25, out=0.03, folds=4, objs=(), clasp=None, side=0.0, rag=0.0, seed=1, name="Back", cols=16, rows=9):
    # a cloak down the back, folded: each row lies clear of what is under it and never nearer than the row above; side shifts it over one shoulder
    prev = CUR; module(name); rd = _rnd.Random(seed); hb = bpy.data.objects["human"]; ob = [hb, *objs]; y0 = sg_mid(1.38).y; last = [0.0] * (cols + 1); vs = []; tp = []
    end = [rd.uniform(0, rag) for _ in range(cols + 1)]
    for j in range(rows + 1):
        t = j / rows
        for i in range(cols + 1):
            u = 2 * i / cols - 1; w = w0 + (w1 - w0) * t ** 0.7; x = side * (1 - t * 0.5) + u * w; z = top - (top - bot) * t - (0.05 * abs(u) ** 2) * (1 - t) + 0.02 * (1 - abs(u)) * (1 - t); z += end[i] * t ** 4
            at = _cast(ob, Vector((x, 1.2, z)), Vector((0, -1, 0))); y = at.y if at is not None and at.y > y0 - 0.02 else y0 - 0.02
            y = max(y - 0.05 * abs(u) ** 3 * t, last[i] - 0.012) ; last[i] = y
            vs.append(Vector((x, y + out + 0.012 * t + (0.006 + 0.026 * t) * math.cos(u * folds * math.pi + 0.5 * math.sin(j * 0.6 + seed)), z)))
    n = cols + 1
    for _ in range(2):   # the cloth evens out what it lies on
        ys = [v.y for v in vs]
        for j in range(1, rows + 1):
            for i in range(n):
                a = [ys[k * n + l] for k, l in ((j - 1, i), (min(j + 1, rows), i), (j, max(0, i - 1)), (j, min(cols, i + 1)))]; vs[j * n + i].y = max(ys[j * n + i], 0.5 * ys[j * n + i] + 0.125 * sum(a))
    o = g_mesh(vs, [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(rows) for i in range(cols)], m, "chest", 80, thick=0.009)
    g_bead([v + Vector((0, 0, 0.004)) for v in vs[:n]], 0.013, m, "chest")
    if clasp:   # cords over the shoulders to a clasp each side of the breast
        for x, v in ((-1, vs[0]), (1, vs[cols])):
            p, d = sg_front(1.345, 38 * x, 0.012, objs); sh = Vector((x * 0.13, sg_mid(1.38).y, 0)); at = _cast(ob, Vector((sh.x, sh.y, 1.9)), Vector((0, 0, -1)), 0.014) or Vector((sh.x, sh.y, 1.46))
            g_bead(g_curve([v, at, p], 4), 0.011, clasp, "chest"); sg_disc(p - d * 0.004, d, 0.026, clasp, None, boss=0.012, seg=10)
    module(prev); return o
def sg_knife(p, d, up, L=0.13, m=None, grip=None, bone="chest"):   # a sheathed throwing knife lying on p, its grip along up
    s_ = up.cross(d).normalized(); g_plate([p + s_ * 0.013, p - s_ * 0.013, p - s_ * 0.011 - up * L * 0.6, p - up * L * 0.72, p + s_ * 0.011 - up * L * 0.6], d, 0.012, grip, bone)
    g_bead([p + d * 0.002, p + up * L * 0.4 + d * 0.002], 0.0085, m, bone); g_ball(p + up * L * 0.42 + d * 0.002, 0.012, m, bone, seg=6, rings=4)

def sg_hood(H, hd, cowl=True):   # a hood drawn forward round the face, its folds gathered on the shoulders
    rs = [[H(w * math.sin(q), c + h * math.cos(q) + (0.012 if math.cos(q) > 0.9 else 0), f + tp * max(0.0, math.cos(q)) - ch * max(0.0, -math.cos(q))) for q in (2 * math.pi * i / 20 for i in range(20))]
          for w, h, c, f, tp, ch in ((0.082, 0.118, 0.012, 0.098, 0.036, 0.03), (0.1, 0.138, 0.012, 0.075, 0.03, 0.02), (0.114, 0.15, 0.008, 0.02, 0.01, 0.0), (0.116, 0.15, 0.0, -0.045, -0.005, 0.0), (0.1, 0.13, -0.01, -0.1, -0.018, 0.0), (0.06, 0.085, -0.02, -0.142, -0.012, 0.0), (0.015, 0.02, -0.03, -0.158, 0.0, 0.0))]
    g_loft(rs, hd, "head", caps=(False, True), sharp=80); g_bead(rs[0], 0.0135, hd, "head", closed=True, sides=6)
    if cowl:
        for i in range(3): g_bead(H.ring(-0.135 - 0.026 * i, 0.088 + 0.016 * i, 16, tilt=0.012, ph=1.9 * i, fw=0.0), 0.028, hd, "head", closed=True, sides=6)
def sg_mantle(mt="accentcloth", low=0.0, edge=None, back=1.0):   # a short mantle over both shoulders, longer behind
    y = sg_mid(1.4).y; rs = []   # the mantle: over both shoulders, longer behind
    hb = bpy.data.objects["human"]
    for j, (rx, ry, z, dz) in enumerate(((0.075, 0.075, 1.475, 0.0), (0.12, 0.1, 1.46, 0.01), (0.175, 0.125, 1.43, 0.02), (0.215, 0.145, 1.385, 0.04), (0.232, 0.158, 1.325, 0.06), (0.238, 0.165, 1.27 - low, 0.07))):
        r = []
        for i in range(26):
            q = 2 * math.pi * i / 26; d = Vector((math.sin(q) * rx, -math.cos(q) * ry * (back if math.cos(q) < 0 else 1.0), 0)); c = Vector((0, y + 0.012, z - dz * max(0, -math.cos(q)) + (0.03 * max(0, math.cos(q)) if j < 2 else 0.0) - (0.025 * j / 5) * (0.5 + 0.5 * math.sin(q * 6 + 1))))
            at = _cast([hb], c + d.normalized() * 0.6, -d.normalized(), 0.03 + 0.004 * j) if j > 1 else None; ln = d.length * (1 + 0.03 * j / 5 * math.sin(q * 6))
            if at is not None: ln = max(ln, min((at - c).length, 0.29))
            r.append(c + d.normalized() * ln)
        rs.append(r)
    o = g_loft(rs, mt, "chest", caps=(False, False), sharp=80, thick=0.008)
    if edge: g_bead(rs[-1], 0.007, edge, "chest", closed=True)
    bpy.context.view_layer.update(); return o

def assassin(master=False):
    # Assassin (class A, 32 mm): a lean shadow in a deep hood, dark cloth over the mouth, a mantle of the seat colour on the
    # shoulders, a split-tailed coat, forearms and shins bound; a harness of throwing knives. Low, one foot ahead. The Master
    # wears a smooth gilt mask, a longer cloak of the seat colour over the left shoulder and gilt bracers.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 1300; PAINT = sg_paint; TEX_SIZES = {"Body": 1024, "Chest": 512, "Helmet": 512}
    dk, tr = ("plum", "gilt") if master else ("black", "madder")
    hide = sgm(s_hide(), "4a3222"); br = sgm(s_metal("gilt" if master else "brass", wear=0.3), "7a6533"); st = sgm(s_metal("dsteel"), "3a3d42"); fc = sgm(s_face, "cfc4b0"); wr = s_wrap("linen" if master else "sand", 0.03)
    def fore(p, n, ao): return wr(p, n, ao) if psx_arm(p)[1] > 1.12 else s_wool(dk)(p, n, ao)
    sk = sgm(sg_body(s_wool(dk), fore, s_wool(dk), wr, s_hide(), None, s_wool(dk)), "26262b")
    sg_man("averagemuscle-minweight", 3, 1300, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, hide, lean=0.14)
    toeless_feet(sk); H = SgHead(); module("Chest"); hm = {}
    jk = sgm(s_wool(dk, folds=1), "26262b"); _, r_ = sg_shell([(1.0, 0.014), (1.1, 0.011), (1.22, 0.012), (1.33, 0.012), (1.4, 0.01)], jk)
    for s in ("L", "R"): sg_sleeve(s, jk, -0.02, 1.12, 0.074, 0.062, 0.05, cuff=hide)
    def tails(a, z): f = abs(math.remainder(a, 2 * math.pi)); return f > math.radians(34) and (z > 0.88 or f < math.radians(172))
    prev = CUR; module("Coat"); cm = sgm(s_wool(dk, folds=1, stripe=(tr, 1.0, 0.0), hem=hm), "26262b")
    c1 = cloth_cone(0, sg_mid(1.0).y, 1.0, 0.36, 0.16, 0.25, cm, sy=0.85, keep=tails, ragged=0.08, rnd=_rnd.Random(6), tris=170, rows=8); hm["fn"] = sg_hem(c1); module("Chest")
    pth = sg_baldric(hide, 1, 1.0, 0.02, 0.016)
    for i in (3, 5, 7, 9): p, d, nr = pth[i]; ax = nr.cross(d).normalized(); ax = ax if ax.z > 0 else -ax; sg_knife(p + d * 0.013, d, (ax * 0.35 + nr * (1 if nr.z > 0 else -1)).normalized(), 0.13, st, hide)
    module("Body"); sg_sash("accentcloth", 0.955, 1.05, 0.03, 2, [c1]); module("Hip")
    sg_hipbag(-80, 0.93, (0.075, 0.04, 0.09), hide, hide, off=0.04); sg_hipbag(150, 0.94, (0.09, 0.05, 0.07), hide, hide, off=0.045)
    module("Greave")
    for s in ("L", "R"): sg_bracer(s, br if master else hide, br, 0.32, 0.9, 0.05, 0.044, bone=f"lowerarm.{s}")
    module("Helmet"); hd = sgm(s_wool(dk, folds=1), "26262b"); sg_hood(H, hd)
    if master:
        def slit(p): a, u, f = H.of(p); return abs(u - 0.012 - 0.2 * abs(a)) < 0.009 and 0.014 < abs(a) < 0.062 and f > 0.03
        b_ = s_metal("gilt", wear=0.15); mk = sgm(lambda p, n, ao: SGC["ink"] if slit(p) or (abs(H.of(p)[0]) < 0.002 and H.of(p)[1] < -0.03) else b_(p, n, ao), "9a7a32")
        H.turn([(0.085, 0.09), (0.05, 0.097), (0.0, 0.099), (-0.04, 0.096), (-0.08, 0.082), (-0.115, 0.055)], mk, 12, 1.08, arc=(-78, 78), thick=0.007, cap=False)
    else: H.turn([(-0.008, 0.093), (-0.04, 0.1), (-0.08, 0.094), (-0.12, 0.086), (-0.16, 0.09)], sgm(s_wool("madder", folds=1), "5c3024"), 16, 1.12, cap=False)
    module("Chest")
    if master: sg_cape("accentcloth", 1.42, 0.5, 0.17, 0.22, 0.026, 4, [c1], br, side=0.0, rag=0.05)
    sg_mantle()
    module("Body")

def dervish():
    # Dervish (class A, 32 mm): a whirling zealot. A tall felt hat bound with the seat colour, a wide pleated skirt standing out,
    # a short open jacket and sash of the seat colour, prayer beads across the chest, bound shins and bare feet; cloth over the mouth.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 1100; PAINT = sg_paint; TEX_SIZES = {"Body": 512, "Chest": 512, "Helmet": 512, "Coat": 1024}
    hide = sgm(s_hide(), "4a3222"); br = sgm(s_metal("brass"), "7a6533"); fc = sgm(s_face, "cfc4b0"); feltw = s_wool("sand", mud=0.1)
    sk = sgm(sg_body(s_wool("cream"), s_wool("cream"), s_wool("linen"), s_wrap("linen"), s_hide("flesh"), s_hide("flesh"), s_wool("cream")), "b8a988"); hm = {}
    sg_man("averagemuscle-minweight", 1, 1100, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, sgm(s_hide("flesh"), "8c7a62"), arms_out=0.05, lean=0.0)
    toeless_feet(sk); H = SgHead(); module("Chest"); sh = sgm(s_wool("cream", folds=1), "b8a988"); jk = sgm(s_wool("madder", stripe=("gilt", 0.028, 0.12)), "5c3024")
    sg_shell([(1.0, 0.012), (1.12, 0.01), (1.24, 0.01), (1.33, 0.01)], sh)
    for s in ("L", "R"): sg_sleeve(s, sh, 0.05, 1.8, 0.078, 0.092, 0.08, cuff=br, drop=0.07); sg_sleeve(s, jk, -0.5, 0.34, 0.082, 0.094, 0.02, cuff=br)
    sg_shell([(1.05, 0.02), (1.14, 0.021), (1.24, 0.022), (1.33, 0.022), (1.38, 0.022), (1.42, 0.014)], jk, arc=(30, 330), n=20, thick=0.008, rim=br, bead=0.0065)
    prev = CUR; module("Coat"); n = 48; y = sg_mid(1.0).y; rs = []; base = sg_ring(1.0, n, 0.02)   # the skirt: pleats flaring out, caught in the turn
    for j in range(8):
        t = j / 7; rr = []
        for i in range(n):
            q = 2 * math.pi * i / n + 0.35 * t ** 1.4; b = base[i] - Vector((0, y, 1.0)); r0 = b.length; r = r0 + (0.43 - r0) * (t ** 0.85); r *= 1 + (0.055 * t + 0.015) * math.cos(12 * q - 1.8 * t); z = 1.0 - 0.62 * t ** 1.25 + 0.035 * t * math.sin(q * 3 + 0.8) + 0.02 * t * math.cos(12 * q - 1.8 * t)
            rr.append(Vector((math.sin(q) * r, y - math.cos(q) * r * 0.96, z)))
        rs.append(rr)
    pl = s_wool("cream", folds=1, stripe=("madder", 1.0, 0.0), hem=hm)
    def pleat(p, n_, ao):
        t = max(0.0, min(1.0, (1.0 - p.z) / 0.62)); a = math.atan2(p.x, -(p.y - y)) - 0.35 * t ** 1.4; c = math.cos(12 * (a + 0.35 * t ** 1.4) - 1.8 * t); v = pl(p, n_, ao)
        return v * (0.7 if c < -0.55 else (0.86 if c < 0.0 else 1.0))
    c1 = g_loft(rs, sgm(pleat, "b8a988"), None, caps=(False, False), sharp=80, thick=0.009); bpy.context.view_layer.update()
    low = rs[-1]; hm["fn"] = lambda p: min(p.z - v.z for v in sorted(low, key=lambda v: (v.x - p.x) ** 2 + (v.y - p.y) ** 2)[:2]) if (p - Vector((0, y, p.z))).length > 0.3 else 1.0
    module("Body"); sg_sash("accentcloth", 0.95, 1.08, 0.035, 2, [c1]); module("Chest")
    pth = sg_baldric(hide, -1, 1.02, 0.004, 0.03, k=30, th=0.004)
    for p, d, nr in pth: g_ball(p + d * 0.004, 0.0145, br if pth.index((p, d, nr)) % 5 == 0 else sgm_once("madder"), "chest", seg=6, rings=4)
    module("Helmet"); ft = sgm(lambda p, n_, ao: feltw(p, n_, ao), "75653f")
    H.turn([(0.03, 0.102), (0.1, 0.1), (0.2, 0.092), (0.29, 0.083), (0.335, 0.078), (0.35, 0.066), (0.353, 0.01)], ft, 18, 1.08)
    for i in range(3): g_bead(H.ring(0.052 + 0.018 * i, 0.104, 18, tilt=0.012, ph=2.1 * i), 0.024, "accentcloth", "head", closed=True, sides=6)
    vs = [H((0.02 + 0.012 * j / 5) * x + 0.03 + 0.004 * j, 0.05 - 0.062 * j, -0.128 - 0.012 * j) for j in range(6) for x in (-1, 0, 1)]; g_mesh(vs, [(j * 3 + i, j * 3 + i + 1, j * 3 + i + 4, j * 3 + i + 3) for j in range(5) for i in range(2)], "accentcloth", "head", 80, thick=0.008)
    H.turn([(-0.004, 0.09), (-0.04, 0.097), (-0.08, 0.093), (-0.12, 0.084), (-0.16, 0.086), (-0.2, 0.1)], sgm(s_wool("madder", folds=1), "5c3024"), 16, 1.12, cap=False)
    module("Body")
_once = {}
def sgm_once(k):
    if k not in _once: _once[k] = sgm(s_wool(k), "5c3024")
    return _once[k]

def mamluk_faris(lord=False):
    # Mamluk Faris (class A, 32 mm; one body for its three kits) and, lord=True, the Faris who fights as a warband's champion.
    # A slave-knight in full harness: a tall fluted helm with a nasal and a mail curtain to the eyes, a coat of laced lamellar to
    # the knee, round plates on the breast, shoulder plates, a cloak of the seat colour. The Faris adds a brass-faced helm with a
    # crest of the seat colour, a spotted pelt over one shoulder and gilt plates; he is the broader man.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 1000; PAINT = sg_paint; TEX_SIZES = {"Body": 512, "Chest": 1024, "Helmet": 512, "Coat": 512, "Back": 512}
    P1, P2, CL = ("bronze", "gilt", "black") if lord else ("verd", "brass", "madder")
    hide = sgm(s_hide(), "4a3222"); br = sgm(s_metal(P2, wear=0.3), "7a6533"); st = sgm(s_metal("steel"), "565a5c"); ml = sgm(s_mail, "3e4143"); fc = sgm(s_face, "cfc4b0")
    sk = sgm(sg_body(s_mail, s_mail, s_wool(CL), s_hide(), s_hide(), None, s_mail), "3e4143")
    sg_man("maxmuscle-averageweight" if lord else "averagemuscle-averageweight", 2 if lord else 1, 1000, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, hide, bulk=0.02 if lord else 0.012, arms_out=0.04, lean=0.02)
    toeless_feet(sk); pants = sg_salvar(sgm(s_wool(CL), "5c3024"), 0.95); H = SgHead(); hold = {}
    module("Chest"); lam = s_scale(P1, lace=("madder" if lord else "linen")); o, _ = sg_shell([(0.99, 0.03), (1.08, 0.024), (1.17, 0.026), (1.27, 0.027), (1.35, 0.021), (1.405, 0.012)], sgm(lam, "3f5c52"), rim=br)
    for x in ((0,) if lord else (-1, 1)):
        for a0 in (0, 180):
            C = {}; p, d = sg_front(1.255 if lord else 1.265, a0 + 24 * x, -0.004, [o]); C["c"] = p; dd = (d + Vector((0, 0, 0.1))).normalized(); r = 0.098 if lord else 0.062; sg_disc(p, dd, r, sgm(s_disc("steel", C, dd, r), "565a5c"), br, boss=0.014)
    for a in ((-34, 34)):
        for s_ in (0, 180): g_bead([sg_front(z, s_ + a * w, 0.006, [o])[0] for z, w in ((1.04, 0.6), (1.14, 0.7), (1.22, 1.0), (1.32, 1.05), (1.39, 1.2))], 0.0085, hide, "chest")
    hold["pads"] = sg_pads([sgm(s_pads(hold, P1 if not lord else "gilt", True), "3f5c52")], br, plates=((0.018, -0.02, 0.11), (0.009, 0.05, 0.11), (0.0, 0.12, 0.11)) if lord else ((0.012, 0.0, 0.1), (0.006, 0.06, 0.1), (0.0, 0.11, 0.1)), room=0.03, scale=1.1 if lord else 1.0)
    for s in ("L", "R"): sg_sleeve(s, ml, 0.1, 1.05, 0.084, 0.07, 0.02); sg_bracer(s, st, br, 0.18, 0.95, 0.06, 0.05)
    hm = {}
    def sksk(p, n, ao):
        h = hm["fn"](p) if "fn" in hm else 1.0
        return SGC["ink"] if h < 0.005 else (sl(P2 + ("l" if h > 0.018 else ""), p, n, ao, metal=True) if h < 0.024 else lam(p, n, ao))
    sksk.hem = hm; c1 = sg_coat(sgm(sksk, "3f5c52"), 0.52, 0.26, 16, 1.0, pants, 130, 0.0, r_top=0.178)
    module("Body"); sg_sash("accentcloth", 0.945, 1.04, 0.045, 2, [c1, *pants]); module("Hip"); sg_hipbag(-72, 0.91, (0.09, 0.05, 0.1), hide, hide, off=0.06)
    module("Greave")
    for s in ("L", "R"): sg_greave(s, st, br, r=0.068, knee=st)
    sg_cape("accentcloth", 1.41, 0.34 if lord else 0.4, 0.17, 0.27, 0.03, 4, [o, c1], br, rag=0.04)
    module("Helmet"); sg_eyes(H); sg_veil(H, ml, -0.22, 0.102, 0.08, top=-0.014)
    ang = lambda p: math.degrees(math.atan2(H.of(p)[0], H.of(p)[2]))
    fl = sgm(s_metal("gilt" if lord else "steel", wear=0.3, inlay=lambda p: 2 if (ang(p) / 22.5 + 0.09) % 1.0 < 0.13 and H.of(p)[1] < 0.19 else 0), "565a5c")
    sg_helm(H, fl, br, 0.31 if not lord else 0.26, neck=fl, cheeks=None, nasal=True, knob=br)
    if lord:   # a crest from brow to nape, in the seat colour
        pts = [(math.radians(a), 0.0) for a in range(-52, 97, 12)]; rs = []
        for i, (q, _) in enumerate(pts):
            h_ = 0.03 + 0.085 * math.sin(math.pi * min(1, (i + 0.6) / 13)) ** 0.6; b = H(0, 0.06 + 0.118 * math.cos(q), -0.118 * math.sin(q) * 1.08); d = (H.u * math.cos(q) - H.f * math.sin(q)); rs.append([b - H.a * 0.012, b + d * h_ - H.a * 0.007, b + d * h_ + H.a * 0.007, b + H.a * 0.012])
        g_loft(rs, "accentcloth", "head", sharp=50)
        module("Back"); pel = s_fur("sand"); spots = lambda p, n, ao: SGC["soot"] if 0.28 < _nzs.noise(p * 27) < 0.5 else pel(p, n, ao)   # the pelt, over the left shoulder
        pm = sgm(spots, "75653f"); hb = bpy.data.objects["human"]; vs = []; R_, K = 9, 6
        for j in range(R_ + 1):
            t = j / R_; q = math.radians(-62 + 160 * t)
            for i in range(K + 1):
                u = i / K - 0.5; w = 0.12 + 0.05 * math.sin(math.pi * t); x = 0.115 + u * w * 1.5 + 0.02 * math.sin(j * 2.0) * abs(u); d = Vector((0, math.sin(q), math.cos(q))); c = Vector((x, sg_mid(1.3).y, 1.27)); at = _cast([hb, *MODULES["Chest"], *MODULES["Back"][:1]], c + d * 0.7, -d, 0.012); vs.append(at if at is not None else c + d * 0.2)
        g_mesh(vs, [(j * (K + 1) + i, j * (K + 1) + i + 1, (j + 1) * (K + 1) + i + 1, (j + 1) * (K + 1) + i) for j in range(R_) for i in range(K)], pm, "chest", 80, thick=0.012)
    else: g_bead(H.ring(0.262, 0.012, 8), 0.012, "accentcloth", "head", closed=True); sg_plume(H(0, 0.27, 0), H.u, -H.f, "accentcloth", h=0.15, k=3, w=0.022)
    module("Body")

def silahdar():
    # Silahdar (class A, 32 mm): master of a siege garrison. A deep iron helm with a turban of the seat colour and a visor of bars, a
    # neck guard like a bell, broad square shoulder shields, a breastplate over a long padded coat, a ring of keys and
    # powder flasks, a small standard of the seat colour on the back. Braced and heavy.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 1000; PAINT = sg_paint; TEX_SIZES = {"Body": 512, "Chest": 1024, "Helmet": 512, "Coat": 1024}
    hide = sgm(s_hide(), "4a3222"); br = sgm(s_metal("brass", wear=0.4), "7a6533"); ir = sgm(s_metal("dsteel", wear=0.7), "3a3d42"); fc = sgm(s_face, "cfc4b0"); ml = sgm(s_mail, "3e4143")
    sk = sgm(sg_body(s_quilt("madder"), s_quilt("madder"), s_wool("sand"), s_hide(), s_hide(), None, s_mail), "5c3024")
    sg_man("maxmuscle-averageweight", 2, 1000, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, hide, bulk=0.022, arms_out=0.05, lean=0.04)
    toeless_feet(sk); pants = sg_salvar(sgm(s_wool("sand"), "75653f"), 0.95); H = SgHead(); hold = {}; hm = {}
    module("Chest"); y0 = sg_mid(1.2).y
    def bands(p): return 1 if abs(p.z - 1.36) < 0.006 or abs(p.z - 1.07) < 0.006 or (abs(p.x) < 0.007 and p.y < y0) or (p.y < y0 and star8(p.x, p.z - 1.225, 0.07) == 1) else 0
    o, _ = sg_shell([(1.0, 0.05), (1.03, 0.034), (1.12, 0.03), (1.22, 0.034), (1.32, 0.03), (1.4, 0.014)], sgm(s_metal("dsteel", inlay=bands, wear=0.6), "3a3d42"), rim=br, bead=0.009)
    g_studs([(p, (p - sg_mid(z)).normalized()) for z in (1.045, 1.385) for p in sg_ring(z, 22, 0.034 if z < 1.2 else 0.021)], br, "chest", 0.009)
    qm = sgm(s_quilt("madder"), "5c3024"); hold["pads"] = sg_pads([sgm(s_pads(hold, "dsteel", True), "3a3d42")], br, plates=((0.02, -0.05, 0.15), (0.01, 0.07, 0.12), (0.0, 0.15, 0.12)), room=0.035, scale=1.15)
    for s in ("L", "R"): sg_sleeve(s, qm, 0.1, 1.1, 0.092, 0.084, 0.02, cuff=hide); sg_bracer(s, ir, br, 0.15, 0.96, 0.066, 0.056)
    c1 = sg_coat(sgm(s_quilt("madder", 0.042, hem=hm), "5c3024"), 0.3, 0.3, 22, 1.0, pants, 170, 0.0, r_top=0.19)
    module("Body"); sg_sash("accentcloth", 0.94, 1.045, 0.055, 2, [c1, *pants]); module("Hip")
    c, d = sg_front(0.9, -58, 0.085); sd = Vector((0, 0, 1)).cross(d)
    g_bead([c + sd * (0.038 * math.cos(q)) + Vector((0, 0, 0.038 * math.sin(q))) for q in (2 * math.pi * i / 10 for i in range(10))], 0.006, br, "pelvis", closed=True)
    for x, L in ((-0.022, 0.1), (0.0, 0.12), (0.022, 0.09)): q = c + sd * x + Vector((0, 0, -0.034)) + d * 0.006; g_box(q - Vector((0, 0, L / 2)), (0.011, 0.009, L), ir if x else br, "pelvis", (sd, d, Vector((0, 0, 1))), 0.002); g_box(q + sd * 0.01 - Vector((0, 0, L - 0.012)), (0.024, 0.009, 0.02), ir if x else br, "pelvis", (sd, d, Vector((0, 0, 1))), 0.002)
    for a in (78, 100): c, d = sg_front(0.92, a, 0.085); g_turn(c + Vector((0, 0, -0.07)), c + Vector((0, 0, 1)), [(0, 0.02), (0.02, 0.042), (0.07, 0.04), (0.11, 0.018), (0.14, 0.014), (0.15, 0.019)], br if a < 90 else hide, "pelvis", 10)
    module("Greave")
    for s in ("L", "R"): sg_greave(s, ir, br, r=0.074, knee=ir)
    module("Back"); yb = sg_back(1.2) + 0.045; x0 = -0.0; g_box((x0, yb, 1.2), (0.1, 0.03, 0.18), ir, "chest"); g_bead([Vector((x0, yb + 0.022, 1.02)), Vector((x0, yb + 0.03, 1.5)), Vector((x0, yb + 0.04, 2.06))], 0.0125, sgm(s_hide("sand"), "6b5534"), "chest", sides=7); g_ball((x0, yb + 0.041, 2.08), 0.024, br, "chest"); g_bead([Vector((x0 - 0.02, yb + 0.04, 2.03)), Vector((x0 + 0.24, yb + 0.04, 2.03))], 0.008, br, "chest")
    vs = []; nx, nz = 6, 9
    for j in range(nz + 1):
        for i in range(nx + 1): u, t = i / nx, j / nz; w = 0.215 * (1 - (0.0 if t < 0.72 else (t - 0.72) * 1.9 * abs(u - 0.0) )); vs.append(Vector((x0 + 0.012 + w * u, yb + 0.04 + 0.016 * t * math.sin(u * 5 + j * 0.7) + 0.02 * t, 2.03 - 0.44 * t + (0.0 if t < 0.75 else 0.0))))
    g_mesh(vs, [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i) for j in range(nz) for i in range(nx)], "accentcloth", "chest", 80, thick=0.007)
    module("Helmet"); hl = sgm(s_metal("dsteel", wear=0.6), "3a3d42")
    sg_veil(H, ml, -0.16, 0.103, 0.04, top=0.035, rows=4)
    H.turn([(0.02, 0.114), (0.08, 0.116), (0.13, 0.1), (0.165, 0.072), (0.19, 0.04), (0.205, 0.02), (0.235, 0.011), (0.26, 0.003)], hl, 18)
    for i in range(3): H.turn([(0.03 - 0.038 * i, 0.122 + 0.018 * i), (-0.018 - 0.038 * i, 0.145 + 0.022 * i)], hl, 14, arc=(76, 284), thick=0.008, cap=False); g_bead(H.ring(-0.018 - 0.038 * i, 0.146 + 0.022 * i, 14, arc=(76, 284)), 0.006, br, "head")
    for a in (-42, -21, 0, 21, 42): g_bead([H(0.119 * math.sin(math.radians(a)), u, 0.119 * 1.12 * math.cos(math.radians(a)) + f) for u, f in ((0.04, 0.0), (-0.02, 0.012), (-0.08, 0.004), (-0.125, -0.012))], 0.008, hl, "head")
    for u, f in ((-0.03, 0.012), (-0.128, -0.012)): g_bead([H(0.119 * math.sin(q), u, 0.119 * 1.12 * math.cos(q) + f) for q in (math.radians(x) for x in range(-66, 67, 22))], 0.0095, br, "head")
    sg_turban(H, u=0.082, r=0.121, fat=0.038, turns=5, spread=0.034, tail=False)
    module("Body")

def homunculus():
    # Homunculus (class A, 25 mm, drawn small): a thing grown in the workshops. A thin, stooping, stitched body of pale flesh, long
    # arms, bound wrists and loins; its head is lost in a riveted glass bell of cloudy fluid on a brass collar, fed by hoses
    # from a tank on its back. A rag of the seat colour on the shoulders and round the loins.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 1700; PAINT = sg_paint; TEX_SIZES = {"Body": 1024, "Helmet": 512, "Back": 512}
    br = sgm(s_metal("brass", wear=0.7), "7a6533"); ir = sgm(s_metal("dsteel", wear=0.8), "3a3d42"); hide = sgm(s_hide(), "4a3222"); fc = sgm(s_face, "cfc4b0"); wr = s_wrap("linen", 0.026)
    def skin_(p, n, ao):
        w = _nzs.noise(p * 14) + 0.4 * _nzs.noise(p * 40); q = _nzs.noise(Vector((p.x * 7 + 3, p.y * 7, p.z * 7)))
        if abs(q) < 0.014 and _nzs.noise(p * 3 + Vector((7, 1, 1))) > -0.1: return SGC["fleshd"] if ((p.x + p.y + p.z) * 60) % 1.0 < 0.55 else SGC["ink"]   # stitched seams
        if abs(_nzs.noise(p * 11 + Vector((1, 9, 4)))) < 0.012: return sl(SGC["flesh"].lerp(SGC["verd"], 0.6), p, n, ao)   # veins
        c = SGC["fleshl"] if w > 0.35 else (SGC["fleshd"].lerp(SGC["madder"], 0.3) if w < -0.45 else SGC["flesh"]); return sl(c.lerp(SGC["verdl"], 0.14), p, n, ao)
    def fore(p, n, ao): return wr(p, n, ao) if 1.35 < psx_arm(p)[1] < 1.86 else skin_(p, n, ao)
    sk = sgm(sg_body(skin_, fore, lambda p, n, ao: wr(p, n, ao) if p.z > 0.76 else skin_(p, n, ao), lambda p, n, ao: wr(p, n, ao) if p.z < 0.26 else skin_(p, n, ao), skin_, skin_, skin_), "8c7a62")
    sg_man("minmuscle-minweight", 3, 1700, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, None, sgm(skin_, "8c7a62"), arms_out=0.04, lean=0.3)
    toeless_feet(sk); module("Helmet"); c = NECK + HEAD_AXIS * 0.0; U = (HEAD_AXIS * 0.5 + Vector((0, -0.12, 1))).normalized(); X = Vector((1, 0, 0)); F = X.cross(U) * -1
    F = F if F.y < 0 else -F
    def gls(p, n, ao):   # the bell: cloudy fluid lit from inside, something pale hanging in it, light sliding down the glass
        q = p - c; a, u, f = q.dot(X), q.dot(U), q.dot(F); s_ = n.dot(PSX_LIGHT); th = math.degrees(math.atan2(a, f))
        if abs(th - 38) < 5 and 0.1 < u < 0.27: return Vector((0.86, 0.9, 0.8, 1.0))
        d = math.hypot(a * 1.05, (u - 0.185) * 0.8) if f > 0 else 1.0
        g = SGC["verd"].lerp(SGC["glassgd"], 0.5) * (0.75 + 0.35 * _nzs.noise(p * 16))
        if d < 0.078: g = g.lerp(SGC["mannequin"], 0.62 if d < 0.062 else 0.35)
        if _nzs.noise(p * 60) > 0.55: g = g.lerp(SGC["glassgl"], 0.5)
        g = g * (0.75 + 0.3 * max(0.0, s_)); return (g[0], g[1], g[2], 1.0) if d < 0.078 or u < 0.09 else g
    gl = sgm(gls, "5f8274"); g_turn(c, c + U, [(0.045, 0.125), (0.09, 0.136), (0.17, 0.142), (0.235, 0.136), (0.285, 0.112), (0.318, 0.075), (0.335, 0.03)], gl, "head", 18, F, caps=(False, True))
    g_turn(c, c + U, [(-0.05, 0.085), (-0.02, 0.125), (0.01, 0.148), (0.05, 0.148), (0.062, 0.138)], br, "head", 18, F, caps=(False, False)); g_turn(c, c + U, [(0.318, 0.066), (0.34, 0.07), (0.355, 0.045), (0.37, 0.022), (0.4, 0.02), (0.41, 0.004)], br, "head", 12, F, caps=(False, False))
    for q in (60, 120, 240, 300): q = math.radians(q); d = X * math.sin(q) + F * math.cos(q); g_bead([c + d * r + U * t for t, r in ((0.05, 0.145), (0.17, 0.149), (0.24, 0.143), (0.29, 0.117), (0.325, 0.072))], 0.0085, br, "head")
    g_studs([(c + (X * math.sin(q) + F * math.cos(q)) * 0.15 + U * 0.03, X * math.sin(q) + F * math.cos(q)) for q in (2 * math.pi * i / 12 for i in range(12))], ir, "head", 0.011)
    module("Back"); hb = bpy.data.objects["human"]; at = _cast([hb], Vector((0, 1.0, 1.3)), Vector((0, -1, -0.25)), 0.0) or Vector((0, 0.1, 1.2)); ax = Vector((0, 0.32, -1)).normalized() * -1; bk = Vector((0, 1, 0.3)).normalized(); o = at + bk * 0.075 - ax * 0.17
    g_turn(o, o + ax, [(0, 0.05), (0.015, 0.078), (0.25, 0.078), (0.28, 0.05), (0.3, 0.02)], ir, "chest", 12, bk); g_turn(o, o + ax, [(0.075, 0.081), (0.19, 0.081)], sgm(s_glow("glassg"), "7fd05a"), "chest", 12, bk, caps=(False, False))
    for t in (0.07, 0.195): g_bead([o + ax * t + (Vector((1, 0, 0)) * math.sin(q) + bk * math.cos(q)) * 0.083 for q in (2 * math.pi * i / 12 for i in range(12))], 0.009, br, "chest", closed=True)
    for q in (0, 60, 120, 180, 240, 300): d = Vector((1, 0, 0)) * math.sin(math.radians(q)) + bk * math.cos(math.radians(q)); g_bead([o + ax * 0.07 + d * 0.085, o + ax * 0.195 + d * 0.085], 0.007, br, "chest")
    for x in (1, -1): e = o + ax * 0.27 + Vector((0.03 * x, 0, 0)); g_bead(g_curve([e, e + ax * 0.08 + Vector((0.07 * x, 0.04, 0)), c - F * 0.1 + X * 0.13 * x + U * 0.03, c - F * 0.1 + X * 0.1 * x + U * 0.03], 4), 0.014, sgm(s_wrap("rubber", 0.018, 0.0), "2a2a28"), "chest", sides=6)
    module("Hip"); sg_shell([(0.84, 0.014), (0.9, 0.016), (0.97, 0.014), (1.03, 0.012)], sgm(s_wrap("linen", 0.03, 0.8), "93866a"), "pelvis"); sg_sash("accentcloth", 0.95, 1.03, 0.026, 2)
    module("Chest"); pth = sg_baldric(hide, 1, 1.02, 0.018, 0.008); sg_baldric(hide, -1, 1.02, 0.018, 0.014)
    y = sg_mid(1.38).y   # a rag of the seat colour over the shoulders
    vs = []; R_, K = 7, 14
    for j in range(R_ + 1):
        t = j / R_; q = math.radians(-50 + 165 * t)
        for i in range(K + 1):
            u = 2 * i / K - 1; d = Vector((0, math.sin(q), math.cos(q))); x = u * (0.15 + 0.05 * t + 0.02 * math.sin(i * 2.3) * t); cc = Vector((x, y + 0.02, 1.26 - 0.05 * abs(u))); aa = _cast([hb], cc + d * 0.7, -d, 0.012 + 0.008 * math.sin(i * 1.3)); aa = aa if aa is not None else cc + d * 0.14
            if t > 0.95: aa.z += 0.05 * (0.5 + 0.5 * math.sin(i * 2.9))
            vs.append(aa)
    g_mesh(vs, [(j * (K + 1) + i, j * (K + 1) + i + 1, (j + 1) * (K + 1) + i + 1, (j + 1) * (K + 1) + i) for j in range(R_) for i in range(K)], "accentcloth", "chest", 80, thick=0.009)
    module("Body")

def combat_biologist():
    # Combat Biologist (class A, 32 mm): a field anatomist in a long rubber coat. A hooded gas mask with great round lenses and a
    # filter, a stained canvas apron, gauntlets to the elbow, a mantle of the seat colour; instruments on the belt, and on the back a rack of specimen jars, lit from within, with an air bottle.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 1250; PAINT = sg_paint; TEX_SIZES = {"Body": 512, "Chest": 512, "Helmet": 512, "Coat": 1024, "Back": 512}
    rb = s_hide("rubber"); rbm = sgm(rb, "2a2a28"); hide = sgm(s_hide(), "4a3222"); br = sgm(s_metal("brass", wear=0.5), "7a6533"); ir = sgm(s_metal("steel", wear=0.6), "565a5c"); fc = sgm(s_face, "cfc4b0"); ol = s_wool("olive", folds=1)
    sk = sgm(sg_body(ol, ol, ol, rb, rb, rb, rb), "4a4b34"); hm = {}
    sg_man("averagemuscle-averageweight", 1, 900, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, rbm, bulk=0.01, arms_out=0.02, lean=0.08)
    toeless_feet(sk); H = SgHead(); module("Chest"); oc = sgm(s_wool("olive", folds=1), "4a4b34"); gl = [sgm(s_glow("glassg"), "7fd05a"), sgm(s_glow("ember"), "d8641c")]
    sg_shell([(1.0, 0.018), (1.12, 0.016), (1.24, 0.016), (1.34, 0.015), (1.41, 0.012)], oc)
    for s in ("L", "R"): sg_sleeve(s, oc, -0.03, 1.12, 0.086, 0.076, 0.05); sg_bracer(s, rbm, hide, 0.02, 0.98, 0.072, 0.052)
    ct = sg_coat(sgm(s_wool("olive", folds=1, stripe=("rubber", 1.0, 0.0), hem=hm), "4a4b34"), 0.3, 0.27, 0, 1.0, (), 170, 0.0, r_top=0.17)
    def apron(p, n, ao):   # canvas, its old stains
        w = _nzs.noise(p * 8 + Vector((4, 2, 8))) + 0.35 * _nzs.noise(p * 34)
        if abs(abs(p.x) - 0.115) < 0.003: return SGC["ink"]
        if w > 0.3 and p.z < 1.25: return psx_blood(p, n, ao, w - 0.3) if False else sl(SGC["emberd"] * (0.6 if w > 0.42 else 0.8), p, n, ao)
        return ap_(p, n, ao)
    ap_ = s_wool("cream", mud=0.8); am = sgm(apron, "b8a988")
    module("Chest"); sg_shell([(1.0, 0.032), (1.12, 0.028), (1.24, 0.027), (1.32, 0.024)], am, arc=(-46, 46), n=10, rim=hide, thick=0.008, bead=0.006)
    module("Coat"); y0 = sg_front(1.0, 0, 0.036)[0].y; ap = sg_panel(am, [1.0, 0.94, 0.86, 0.78, 0.7, 0.62, 0.54, 0.46], (0.135, 0.15), 0.024, [ct], rag=0.02)
    module("Hip"); o, _ = sg_shell([(0.96, 0.042), (1.0, 0.048), (1.03, 0.042)], hide, "pelvis"); sg_disc(sg_front(1.0, 0, 0.044)[0], Vector((0, -1, 0)), 0.03, br, None, "pelvis", boss=0.01, seg=10)
    for i, a in enumerate((-40, -52, -64)):   # instruments in loops
        p, d = sg_front(0.95, a, 0.06); g_bead([p + Vector((0, 0, 0.055)), p - Vector((0, 0, 0.1))], 0.0075, ir, "pelvis", sides=6); g_box(p - Vector((0, 0, 0.125)), (0.018, 0.006, 0.06), ir, "pelvis", (Vector((0, 0, 1)).cross(d), d, Vector((0, 0, 1))), 0.002) if i % 2 == 0 else g_ball(p - Vector((0, 0, 0.11)), 0.014, ir, "pelvis", seg=6, rings=4)
    for a in (48, 66): p, d = sg_front(0.93, a, 0.075); g_turn(p - Vector((0, 0, 0.06)), p + Vector((0, 0, 1)), [(0, 0.024), (0.01, 0.031), (0.075, 0.031), (0.09, 0.02), (0.12, 0.02)], gl[0 if a == 48 else 1], "pelvis", 9); g_turn(p + Vector((0, 0, 0.045)), p + Vector((0, 0, 1)), [(0, 0.024), (0.025, 0.024)], br, "pelvis", 8)
    sg_hipbag(100, 0.93, (0.11, 0.055, 0.12), hide, hide, off=0.05)
    sg_mantle("accentcloth", -0.02)
    module("Back"); yb = sg_back(1.25) + 0.05; Z = Vector((0, 0, 1))
    for x in (-0.125, 0.125): g_box((x, yb, 1.18), (0.022, 0.024, 0.46), ir, "chest")
    for z in (0.965, 1.18, 1.4): g_box((0, yb, z), (0.29, 0.022, 0.024), ir, "chest")
    for z in (0.965, 1.18): g_box((0, yb + 0.085, z), (0.29, 0.16, 0.016), ir, "chest"); g_bead([Vector((-0.14, yb, z + 0.09)), Vector((-0.14, yb + 0.165, z + 0.09)), Vector((0.14, yb + 0.165, z + 0.09)), Vector((0.14, yb, z + 0.09))], 0.006, br, "chest")
    def jar(c, k):
        b_ = SG[gl[k]]
        def f(p, n, ao):   # something curled in the fluid
            q = p - c; a, u = q.x * (1 if q.y > 0 else -1), q.z - 0.085; h = math.hypot(a - 0.012 * math.sin(u * 60), u * 0.62)
            if h < 0.026 and q.y > -0.03: r = SGC["flesh"] * (0.8 if h > 0.018 else 1.0); return (r[0], r[1], r[2], 1.0)
            v = b_(p, n, ao); return (v[0] * 0.6, v[1] * 0.6, v[2] * 0.6, 1.0)
        g_turn(c, c + Z, [(0.004, 0.05), (0.016, 0.06), (0.13, 0.06), (0.145, 0.05)], sgm(f, "7fd05a"), "chest", 12, Vector((0, 1, 0))); g_turn(c + Z * 0.14, c + Z, [(0, 0.055), (0.022, 0.055), (0.03, 0.03), (0.036, 0.01)], br, "chest", 12)
    for z in (0.973, 1.188):
        for x in (-0.068, 0.068): jar(Vector((x, yb + 0.085, z)), 0)
    g_turn(Vector((-0.12, yb + 0.055, 1.44)), Vector((1, yb + 0.055, 1.44)), [(0, 0.02), (0.02, 0.046), (0.2, 0.046), (0.225, 0.02), (0.25, 0.015)], sgm(s_metal("verd", wear=0.7), "3f5c52"), "chest", 10)
    module("Helmet"); hd = sgm(s_wool("olive", folds=1), "4a4b34"); sg_hood(H, hd)
    H.turn([(0.085, 0.088), (0.05, 0.096), (0.0, 0.098), (-0.05, 0.095), (-0.09, 0.09), (-0.13, 0.085)], rbm, 16, 1.1, cap=False)
    for x in (1, -1): cc = H(0.045 * x, 0.006, 0.09); d = (H.f + H.a * 0.25 * x).normalized(); g_turn(cc, cc + d, [(0, 0.038), (0.026, 0.038), (0.03, 0.031)], br, "head", 12, H.u); g_turn(cc + d * 0.022, cc + d, [(0, 0.031), (0.01, 0.025), (0.013, 0.003)], ir, "head", 10, H.u)
    c = H(0, -0.065, 0.085); d = (H.f - H.u * 0.5).normalized(); g_turn(c, c + d, [(0, 0.036), (0.04, 0.034), (0.044, 0.05), (0.1, 0.05), (0.108, 0.04), (0.109, 0.004)], ir, "head", 12, H.u)
    e = c + d * 0.02 + H.a * 0.03; g_bead(g_curve([e, e + H.a * 0.08 - H.u * 0.05, Vector((0.2, sg_mid(1.38).y - 0.02, 1.47)), Vector((0.17, yb + 0.03, 1.47)), Vector((0.12, yb + 0.055, 1.44))], 4), 0.014, sgm(s_wrap("rubber", 0.018, 0.0), "2a2a28"), None, sides=6)
    module("Body")

def sg_joints(J, neck, axis, top):   # a creature with no man's body in it: its joints set by hand (left side given)
    global JOINTS, NECK, HIPS, HEAD_AXIS
    full = {}
    for k, v in J.items(): full[k + ".L"] = Vector(v); full[k + ".R"] = Vector((-v[0], v[1], v[2]))
    JOINTS = full; NECK = Vector(neck); HIPS = (full["upperleg01.L"] + full["upperleg01.R"]) / 2; HEAD_AXIS = Vector(axis).normalized()
    RIG_PTS.update({k: v.copy() for k, v in full.items()}); RIG_PTS.update(neck=NECK.copy(), headtop=Vector(top), hips=HIPS.copy())
def g_limb(pts, m, bone=None, seg=12, wide=1.0, lump=None, front=Vector((0, -1, 0))):   # a limb lofted through (point, half width, half depth), cut square to its run
    P_ = [Vector(p[0]) for p in pts]; rings = []
    for i, (c, w, dp) in enumerate(pts):
        d = (P_[min(i + 1, len(P_) - 1)] - P_[max(i - 1, 0)]).normalized(); f = front - d * front.dot(d); f = (f if f.length > 0.2 else Vector((0, 0, 1)) - d * d.z).normalized(); s_ = f.cross(d)
        rings.append([P_[i] + (s_ * math.sin(q) * w + f * math.cos(q) * dp) * (1 + (lump(i, q) if lump else 0)) for q in (2 * math.pi * k / seg for k in range(seg))])
    g_loft(rings, m, bone, sharp=50); return rings

def alchemical_lion():
    # Alchemical Lion (class D, 50 mm): a great cat made in the workshops, raw sinew under riveted brass. A brass lion's face with lit
    # eyes and an open jaw of iron teeth, a mane of blades and cloth of the seat colour, lames down the back, round plates on
    # shoulder and haunch, flasks let into the flanks, a jointed tail with a blade. Prowling: the near fore paw ahead.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 3400; PAINT = sg_paint; TEX_SIZES = {"Body": 1024, "Chest": 1024, "Helmet": 512, "Hip": 512}
    br = sgm(s_metal("bronze", wear=0.6), "77552c"); gd = sgm(s_metal("gilt", wear=0.4), "9a7a32"); ir = sgm(s_metal("steel", wear=0.6), "565a5c"); G = sgm(s_glow("glassg"), "7fd05a"); E_ = sgm(s_glow("ember"), "d8641c")
    def sinew(p, n, ao):   # flayed muscle: strands along the limb, dark between, pale tendon
        w = _nzs.noise(Vector((p.x * 26, p.y * 9, p.z * 13))); f = _nzs.noise(Vector((p.x * 85, p.y * 20, p.z * 30)))
        if w < -0.38: return sl(SGC["emberd"] * 0.42, p, n, ao)
        if w > 0.42 and f > 0: return sl("flesh", p, n, ao)
        if p.z < 0.2 and _nzs.noise(p * 13) > 0.0: return sl("mud", p, n, ao)
        c = SGC["emberd"].lerp(SGC["hide"], 0.62); return sl(c * (1.15 if f > 0.2 else 0.85 if f < -0.25 else 1.0), p, n, ao)
    fl = sgm(sinew, "5c3024"); X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
    sg_joints({"upperarm01": (0.2, -0.36, 0.86), "lowerarm01": (0.235, -0.3, 0.5), "wrist": (0.22, -0.4, 0.12), "upperleg01": (0.17, 0.48, 0.84), "lowerleg01": (0.225, 0.36, 0.48), "foot": (0.2, 0.62, 0.2)}, (0, -0.52, 1.0), (0, -0.75, 0.45), (0, -0.86, 1.24))
    J = JOINTS; J["wrist.L"].y -= 0.16; J["lowerarm01.L"].y -= 0.05; J["wrist.R"].y += 0.1; J["foot.L"].y += 0.08; J["foot.R"].y -= 0.12; J["lowerleg01.R"].y -= 0.05
    RIG_PTS.update({k: v.copy() for k, v in J.items()})
    for s in ("L", "R"): d_ = Vector((0, -0.5, -0.8)).normalized(); FISTS[s] = (J[f"wrist.{s}"] + d_ * 0.075, d_)
    module("Body")   # the trunk, rump to breast
    TR = [(0.7, 0.86, 0.05, 0.05), (0.64, 0.85, 0.13, 0.15), (0.5, 0.83, 0.18, 0.2), (0.34, 0.82, 0.165, 0.185), (0.16, 0.82, 0.155, 0.18), (-0.02, 0.83, 0.18, 0.215), (-0.2, 0.85, 0.215, 0.25), (-0.36, 0.88, 0.215, 0.26), (-0.48, 0.92, 0.175, 0.22), (-0.58, 0.99, 0.13, 0.16), (-0.66, 1.05, 0.11, 0.13)]
    def trunk(y, q, out=0.0):   # the trunk's side at y, q radians round from the top
        for a, b in zip(TR, TR[1:]):
            if b[0] <= y <= a[0]: t = (a[0] - y) / (a[0] - b[0]); z, w, h = (a[k] + (b[k] - a[k]) * t for k in (1, 2, 3)); break
        return Vector((math.sin(q) * (w + out), y, z + math.cos(q) * (h + out)))
    g_loft([[Vector((math.sin(q) * w * (1 + 0.03 * math.cos(6 * q)), y, z + math.cos(q) * h)) for q in (2 * math.pi * i / 16 for i in range(16))] for y, z, w, h in TR], fl, None, sharp=80)
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; hp, kn, ft = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]
        g_limb([(sh + Vector((-0.03 * x, 0, 0.1)), 0.06, 0.09), (sh + Vector((0, 0, 0.02)), 0.095, 0.145), (sh.lerp(el, 0.5), 0.09, 0.125), (el, 0.074, 0.092), (el.lerp(wr, 0.35), 0.07, 0.078), (el.lerp(wr, 0.75), 0.05, 0.052), (wr, 0.056, 0.058), (wr - Vector((0, 0.01, 0.06)), 0.066, 0.075)], fl)
        g_limb([(hp + Vector((-0.04 * x, 0, 0.08)), 0.06, 0.1), (hp, 0.11, 0.185), (hp.lerp(kn, 0.55), 0.105, 0.155), (kn, 0.078, 0.095), (kn.lerp(ft, 0.5), 0.055, 0.066), (ft, 0.046, 0.052), (ft.lerp(Vector((ft.x, ft.y - 0.05, 0.06)), 0.6), 0.046, 0.05), (Vector((ft.x, ft.y - 0.06, 0.05)), 0.06, 0.06)], fl)
        for c, bn in ((Vector((wr.x, wr.y - 0.06, 0.045)), f"lowerarm.{s}"), (Vector((ft.x, ft.y - 0.12, 0.045)), f"lowerleg.{s}")):   # paws: a pad and four hooked claws
            g_ball(c, 0.092, fl, bn, (0.92, 1.12, 0.5), 10, 6)
            for i in range(4):
                b = c + Vector((-0.066 + 0.044 * i, -0.07 - 0.014 * (1 if i in (1, 2) else 0), 0.004)); g_ball(b, 0.03, fl, bn, (0.85, 1.2, 0.95), 6, 4); g_bead([b + Vector((0, -0.024, 0.01)), b + Vector((0, -0.058, 0.004)), b + Vector((0, -0.08, -0.034))], [0.012, 0.01, 0.002], ir, bn)
    # the jointed tail
    module("Hip"); tl = g_curve([(0, 0.66, 0.92), (0, 0.8, 0.94), (0.03, 0.96, 0.82), (0.09, 1.08, 0.68), (0.16, 1.18, 0.72), (0.2, 1.22, 0.86)], 3)
    g_bead(tl, [0.034 - 0.0012 * i for i in range(len(tl))], fl, "pelvis", sides=7)
    for i in range(1, len(tl) - 1, 2): d = (tl[i + 1] - tl[i - 1]).normalized(); g_turn(tl[i] - d * 0.02, tl[i] + d, [(0, 0.046 - 0.0012 * i), (0.02, 0.05 - 0.0012 * i), (0.045, 0.036 - 0.0012 * i)], br, "pelvis", 8)
    e = tl[-1]; d = (tl[-1] - tl[-2]).normalized(); s_ = d.cross(X).normalized(); g_plate([e - d * 0.02 + s_ * 0.02, e + d * 0.06 + s_ * 0.05, e + d * 0.2 + s_ * 0.01, e + d * 0.09 - s_ * 0.03, e - d * 0.02 - s_ * 0.02], X, 0.014, ir, "pelvis")
    # the lames down its back, each lapping the one behind
    module("Chest"); lame = sgm(s_metal("bronze", wear=0.6), "77552c")
    ys = [0.6, 0.47, 0.34, 0.21, 0.08, -0.05, -0.18, -0.31]
    for i, y in enumerate(ys):
        arc = [math.radians(-66 + 132 * k / 12) for k in range(13)]; a, b = [trunk(y, q, 0.012) for q in arc], [trunk(y - 0.155, q, 0.03) for q in arc]; mid = [trunk(y - 0.08, q, 0.03) for q in arc]
        bn = "pelvis" if y > 0.3 else ("pelvis+chest" if y > 0.05 else "chest"); g_loft([a, mid, b], lame if i % 2 else br, bn, closed=False, thick=0.01); g_bead(b, 0.0095, gd, bn)
        g_studs([(b[k] + Vector((0, 0.03, 0)), (b[k] - Vector((0, y, 0.84))).normalized()) for k in (1, 4, 8, 11)], gd, bn, 0.012)
        t = trunk(y - 0.12, 0, 0.03); g_plate([t + Vector((0, 0.05, 0)), t + Vector((0, -0.03, 0)), t + Vector((0, 0.045, 0.075))], X, 0.016, ir, bn)
    for s, x in (("L", 1), ("R", -1)):
        sh, hp, el, kn = J[f"upperarm01.{s}"], J[f"upperleg01.{s}"], J[f"lowerarm01.{s}"], J[f"lowerleg01.{s}"]
        for c, r, bn in ((sh + Vector((0.07 * x, 0, 0.0)), 0.15, f"upperarm.{s}"), (hp + Vector((0.08 * x, 0.0, -0.02)), 0.165, f"upperleg.{s}")):
            C = {"c": c}; dd = Vector((x, 0, 0.12)).normalized(); sg_disc(c, dd, r, sgm(s_disc("bronze", C, dd, r), "77552c"), gd, bn, Z, 0.045, 16); g_studs([(c + dd * 0.01 + (Y * math.cos(q) + Z * math.sin(q)) * r * 0.9, dd) for q in (2 * math.pi * k / 8 for k in range(8))], gd, bn, 0.012)
        wr, ft = J[f"wrist.{s}"], J[f"foot.{s}"]
        for a, b, r0, r1, bn in ((el.lerp(wr, 0.15), el.lerp(wr, 0.92), 0.085, 0.064, f"lowerarm.{s}"), (kn.lerp(ft, 0.05), kn.lerp(ft, 0.75), 0.092, 0.066, f"lowerleg.{s}")):
            L_ = (b - a).length; fr = Vector((0.35 * x, -1, 0)).normalized(); g_turn(a, b, [(0, r0 * 1.12), (L_ * 0.12, r0), (L_ * 0.6, r1 * 1.12), (L_, r1)], br, bn, 10, fr, arc=(-95, 95), thick=0.009); _, sd, f = g_frame(a, b, fr); g_bead([a + (sd * math.sin(q) + f * math.cos(q)) * r0 * 1.12 for q in (math.radians(-95 + 19 * k) for k in range(11))], 0.009, gd, bn)
        # flasks let into the flank, piped to the breast
        for i, y in enumerate((0.2, 0.09)):
            c = trunk(y, 1.75 * x, 0.012); u = Vector((0.12 * x, 0, 1)).normalized(); g_turn(c - u * 0.075, c + u, [(0, 0.03), (0.015, 0.044), (0.11, 0.044), (0.13, 0.03), (0.16, 0.02)], G if i == 0 else E_, "chest", 9, Vector((x, 0, 0)))
            for t in (-0.06, 0.035): g_turn(c + u * t, c + u, [(0, 0.048), (0.02, 0.048)], gd, "chest", 9, Vector((x, 0, 0)))
            g_bead(g_curve([c + u * 0.08, c + u * 0.14 + Y * -0.04, trunk(y - 0.16, 1.3 * x, 0.035), trunk(-0.2, 1.45 * x, 0.02)], 3), 0.012, br, "chest", sides=6)
    # the head: a brass lion's face
    module("Helmet"); F = Vector((0, -1, -0.12)).normalized(); U = X.cross(F) * -1; U = U if U.z > 0 else -U; H0 = NECK + Vector((0, -0.12, 0.13)); at = lambda a, u, f: H0 + X * a + U * u + F * f
    def sq(t, hw, hh, dz, n=14, e=0.62): return [at(hw * math.copysign(abs(math.sin(q)) ** e, math.sin(q)), dz + hh * math.copysign(abs(math.cos(q)) ** e, math.cos(q)), t) for q in (2 * math.pi * k / n for k in range(n))]
    face = sgm(s_metal("gilt", wear=0.5, inlay=lambda p: 2 if abs(abs((p - H0).dot(X)) - 0.03 - 0.25 * max(0, (p - H0).dot(F) - 0.2)) < 0.004 and (p - H0).dot(U) > -0.02 else 0), "9a7a32")
    g_loft([sq(-0.12, 0.09, 0.1, 0.0), sq(-0.04, 0.135, 0.14, 0.0), sq(0.06, 0.142, 0.14, 0.0), sq(0.13, 0.128, 0.118, 0.0), sq(0.165, 0.092, 0.09, -0.012), sq(0.24, 0.08, 0.07, -0.02), sq(0.31, 0.076, 0.06, -0.026), sq(0.345, 0.058, 0.044, -0.024), sq(0.355, 0.03, 0.022, -0.02)], face, "head", sharp=35)
    jaw = [[at(w * a, u - h * b, f) for a, b in ((-1, 0), (-0.85, 1), (0.85, 1), (1, 0), (0.7, 0.05), (-0.7, 0.05))] for f, w, u, h in ((0.02, 0.105, -0.1, 0.05), (0.14, 0.085, -0.14, 0.05), (0.25, 0.066, -0.175, 0.042), (0.3, 0.045, -0.185, 0.03))]
    g_loft(jaw, br, "head", sharp=35); mouth = sgm(lambda p, n, ao: SGC["emberd"] * 0.4, "381c15"); g_loft([sq(0.05, 0.08, 0.035, -0.085, 8), sq(0.2, 0.06, 0.03, -0.095, 8), sq(0.28, 0.045, 0.022, -0.1, 8)], mouth, "head")
    for x in (1, -1):
        for f, L_ in ((0.31, 0.075), (0.27, 0.035), (0.235, 0.032), (0.2, 0.03)): b = at(0.058 * x, -0.072, f); g_bead([b, b - U * L_ * 0.6 + F * 0.004, b - U * L_], [0.013, 0.009, 0.001], ir, "head")
        for f, L_ in ((0.275, 0.06), (0.24, 0.03), (0.205, 0.028)): b = at(0.052 * x, -0.17 + (0.275 - f) * 0.3, f); g_bead([b, b + U * L_ * 0.6, b + U * L_], [0.012, 0.008, 0.001], ir, "head")
        ec = at(0.076 * x, 0.04, 0.168); g_ball(ec, 0.029, E_, "head", (1, 0.7, 0.75), 8, 5)
        g_loft([[at((0.03 + 0.09 * t) * x, 0.08 + 0.028 * math.sin(math.pi * t * 0.8) + dz, 0.178 - 0.062 * t + df) for dz, df in ((0, 0.012), (0.024, 0.0), (0.014, -0.03), (-0.008, -0.02))] for t in (0, 0.35, 0.7, 1.0)], gd, "head", sharp=30)
        c = at(0.105 * x, 0.125, 0.03); g_turn(c, c + U * 0.8 + X * 0.55 * x, [(-0.02, 0.048), (0.02, 0.05), (0.055, 0.034), (0.08, 0.004)], br, "head", 8, F)
        for k in range(3): b = at(0.066 * x, -0.035 - 0.014 * k, 0.29); g_bead([b, b + X * 0.075 * x + U * (0.012 - 0.014 * k) - F * 0.02, b + X * 0.13 * x + U * (0.004 - 0.024 * k) - F * 0.05], [0.0055, 0.0045, 0.0015], ir, "head", sides=4)
    g_ball(at(0, 0.018, 0.345), 0.028, ir, "head", (1.2, 0.7, 0.8), 8, 5)
    def lock(c, out, back, ln, w, m, curl, th):   # one lock of the mane: a tapering blade sweeping back
        sd = out.cross(back).normalized(); pts = [c + out * (ln * t * (1 - 0.35 * t)) + back * (ln * (0.25 * t + curl * t * t)) for t in (0, 0.3, 0.6, 0.85, 1.0)]; vs = []
        for p, q in zip(pts, (0.8, 1.0, 0.85, 0.5, 0.05)): vs += [p - sd * w * q, p + (out * 0.3 + F * 0.7) * w * 0.35 * q, p + sd * w * q]
        g_mesh(vs, [(j * 3 + i, j * 3 + i + 1, j * 3 + i + 4, j * 3 + i + 3) for j in range(4) for i in range(2)], m, "head", 80, thick=th)
    for ring, (f, r, ln, w, m, n, curl) in enumerate(((0.05, 0.13, 0.17, 0.036, gd, 14, 0.5), (-0.02, 0.125, 0.25, 0.05, "accentcloth", 13, 0.75), (-0.09, 0.11, 0.32, 0.058, "accentcloth", 13, 1.0), (-0.05, 0.12, 0.28, 0.03, br, 12, 0.9))):
        for k in range(n):
            q = 2 * math.pi * (k + 0.5 * (ring % 2)) / n; o_ = X * math.sin(q) + U * math.cos(q); lock(at(0, 0, f) + o_ * r, o_, -F, ln * (0.92 + 0.14 * math.sin(k * 2.7)), w, m, curl, 0.01)
    module("Body")

def brazen_bull():
    # Brazen Bull (class C, 60 mm): a bronze engine in a bull's shape, walking upright. A barrel of riveted plate with a furnace
    # behind bars in its belly, a low bull's head between great domed shoulders, long horns, a ring in its nose, fists like
    # anvils, hooves; two stacks smoke at its back, and a cloth of the seat colour hangs down back and loins.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 6000; PAINT = sg_paint; TEX_SIZES = {"Body": 1024, "Chest": 1024, "Helmet": 512, "Back": 512, "Pauldrons": 512}
    X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)); Fv = Vector((0, -1, 0))
    bz = sgm(s_metal("bronze", wear=0.7), "77552c"); gd = sgm(s_metal("gilt", wear=0.5), "9a7a32"); ir = sgm(s_metal("dsteel", wear=0.8), "3a3d42"); E_ = sgm(s_glow("ember"), "d8641c"); sm = sgm(s_ink, "1c1a17"); jt = sgm(s_metal("dsteel", wear=0.9), "3a3d42"); hn = sgm(lambda p, n, ao: sl("steell" if abs(p.x) > 0.36 else "creamd", p, n, ao), "857757")
    sg_joints({"upperarm01": (0.43, 0.02, 1.6), "lowerarm01": (0.58, 0.02, 1.16), "wrist": (0.5, -0.24, 0.9), "upperleg01": (0.2, 0.04, 0.92), "lowerleg01": (0.27, -0.1, 0.54), "foot": (0.27, 0.06, 0.14)}, (0, -0.2, 1.72), (0, -0.7, 0.45), (0, -0.52, 1.98))
    J = JOINTS; J["foot.L"].y -= 0.1; J["lowerleg01.L"].y -= 0.07; J["foot.R"].y += 0.08; RIG_PTS.update({k: v.copy() for k, v in J.items()})
    for s in ("L", "R"): d = (J[f"wrist.{s}"] - J[f"lowerarm01.{s}"]).normalized(); FISTS[s] = (J[f"wrist.{s}"] + d * 0.075, d)
    def oval(z, rx, ry, y, out=0.0, n=24, arc=None, e=0.86):
        qs = [2 * math.pi * k / n for k in range(n)] if arc is None else [math.radians(arc[0] + (arc[1] - arc[0]) * k / n) for k in range(n + 1)]
        return [Vector((math.copysign(abs(math.sin(q)) ** e, math.sin(q)) * (rx + out), y - math.copysign(abs(math.cos(q)) ** e, math.cos(q)) * (ry + out), z)) for q in qs]
    module("Chest"); y1 = 0.0
    def plate(p):   # seams between the plates of the barrel
        return min(abs(p.x) if p.y > 0 and p.z > 1.35 else 1, abs(p.z - 1.36), abs(p.z - 1.13), abs(abs(p.x) - 0.2) if p.z > 1.36 else 1)
    brl = sgm(s_metal("bronze", edge=plate, wear=0.7), "77552c")
    g_loft([oval(z, *r) for z, *r in ((0.84, 0.2, 0.17, 0.03), (0.92, 0.27, 0.23, 0.02), (1.02, 0.29, 0.27, 0.0), (1.13, 0.31, 0.3, -0.02), (1.24, 0.345, 0.32, -0.02), (1.36, 0.4, 0.335, -0.01), (1.5, 0.44, 0.34, 0.0), (1.64, 0.42, 0.33, 0.01), (1.74, 0.33, 0.27, 0.02), (1.8, 0.2, 0.17, 0.02))], brl, "chest", sharp=50)
    for z, rx, ry, y in ((0.95, 0.29, 0.245, 0.01), (1.36, 0.405, 0.34, -0.01)): g_bead(oval(z, rx, ry, y), 0.017, gd, "chest", closed=True, sides=6)
    g_studs([(p, (p - Vector((0, 0, p.z))).normalized()) for z, rx, ry, y in ((1.3, 0.378, 0.332, -0.012), (1.42, 0.42, 0.34, -0.005)) for p in oval(z, rx, ry, y, n=22)], gd, "chest", 0.0155)
    g_studs([(p, (p - Vector((0, 0, 1.55))).normalized()) for p in oval(1.66, 0.41, 0.325, 0.01, 0.0, 18)], gd, "chest", 0.0155)
    c = Vector((0, -0.292, 1.13)); d = Fv   # the furnace in its belly
    g_turn(c - d * 0.04, c + d, [(0, 0.16), (0.05, 0.16), (0.075, 0.148), (0.075, 0.125), (0.05, 0.12)], ir, "chest", 18, Z, caps=(False, False)); g_turn(c, c + d, [(0.012, 0.124), (0.018, 0.06), (0.02, 0.002)], E_, "chest", 16, Z, caps=(False, False))
    for x in (-0.075, -0.025, 0.025, 0.075): h = math.sqrt(0.125 ** 2 - x * x); g_bead([c + d * 0.045 + X * x + Z * h, c + d * 0.058 + X * x, c + d * 0.045 + X * x - Z * h], 0.0125, ir, "chest", sides=5)
    g_studs([(c + d * 0.037 + (X * math.sin(q) + Z * math.cos(q)) * 0.144, d) for q in (2 * math.pi * k / 10 for k in range(10))], gd, "chest", 0.013)
    for x in (1, -1):   # pipes from the furnace round the flanks to the stacks
        g_bead(g_curve([c + X * 0.14 * x + d * 0.01, Vector((0.3 * x, -0.24, 1.06)), Vector((0.36 * x, 0.02, 1.1)), Vector((0.29 * x, 0.27, 1.22)), Vector((0.19 * x, 0.37, 1.36))], 4), 0.026, jt, "chest", sides=8)
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; hp, kn, ft = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; fst, fd = FISTS[s]
        ua, fa, ul, ll = (f"{b}.{s}" for b in ("upperarm", "lowerarm", "upperleg", "lowerleg"))
        g_turn(sh, el, [(-0.02, 0.12), (0.12, 0.125), (0.2, 0.135), (0.32, 0.13), (0.4, 0.105)], bz, ua, 14); g_ball(el, 0.115, jt, f"{ua}+{fa}", seg=12, rings=8)
        g_turn(el - X * 0.1 * x + X * 0.0, el + X * x, [(0.19, 0.075), (0.225, 0.07), (0.235, 0.03)], gd, f"{ua}+{fa}", 12, Z)
        L_ = (wr - el).length; g_turn(el, wr, [(0.06, 0.115), (0.09, 0.15), (0.17, 0.165), (0.27, 0.15), (L_ - 0.01, 0.118), (L_ + 0.005, 0.1)], bz, fa, 16); dd, a1, a2 = g_frame(el, wr)
        for t, r in ((0.09, 0.155), (L_ - 0.012, 0.122)): g_bead([el + dd * t + (a1 * math.sin(q) + a2 * math.cos(q)) * r for q in (2 * math.pi * k / 16 for k in range(16))], 0.014, gd, fa, closed=True)
        g_studs([(el + dd * 0.21 + (a1 * math.sin(q) + a2 * math.cos(q)) * 0.158, a1 * math.sin(q) + a2 * math.cos(q)) for q in (2 * math.pi * k / 9 for k in range(9))], gd, fa, 0.014)
        # the fist: a palm, four iron fingers curled round, a thumb
        ax = Fv - fd * Fv.dot(fd); ax.normalize(); sd = fd.cross(ax).normalized(); sd = sd if sd.x * x > 0 else -sd
        g_box(fst + sd * 0.02, (0.085, 0.17, 0.17), ir, fa, (sd, ax, fd), 0.02)
        for k in range(4): b = fst + ax * (0.064 - 0.043 * k); g_bead([b + sd * 0.055 + fd * 0.05, b + sd * 0.01 + fd * 0.105, b - sd * 0.055 + fd * 0.085, b - sd * 0.07 + fd * 0.02], [0.024, 0.025, 0.024, 0.02], ir, fa, sides=6)
        g_bead([fst + ax * 0.07 - fd * 0.05, fst + ax * 0.105 - sd * 0.03, fst + ax * 0.075 - sd * 0.075 + fd * 0.03], [0.024, 0.025, 0.02], ir, fa, sides=6)
        g_turn(hp + Vector((-0.02 * x, 0, 0.06)), kn, [(0, 0.13), (0.08, 0.165), (0.2, 0.16), (0.32, 0.13), (0.42, 0.105)], bz, ul, 16); g_ball(kn, 0.112, jt, f"{ul}+{ll}", seg=12, rings=8)
        kd = Vector((0.15 * x, -1, 0.1)).normalized(); g_turn(kn + kd * 0.05, kn + kd, [(0, 0.11), (0.04, 0.105), (0.075, 0.06), (0.085, 0.01)], gd, f"{ul}+{ll}", 12, Z)
        L_ = (ft - kn).length; g_turn(kn, ft, [(0.05, 0.1), (0.09, 0.135), (0.18, 0.145), (0.3, 0.115), (L_ - 0.02, 0.09), (L_ + 0.02, 0.1)], bz, ll, 16); dd, a1, a2 = g_frame(kn, ft); g_bead([kn + dd * 0.09 + (a1 * math.sin(q) + a2 * math.cos(q)) * 0.138 for q in (2 * math.pi * k / 16 for k in range(16))], 0.013, gd, ll, closed=True)
        for o in (1, -1):   # the cloven hoof
            hc = Vector((ft.x + 0.052 * o, ft.y - 0.03, 0)); rs = []
            for z, w, l0, l1 in ((0.0, 0.058, -0.15, 0.09), (0.03, 0.057, -0.145, 0.09), (0.1, 0.05, -0.095, 0.085), (0.165, 0.04, -0.05, 0.08)): rs.append([hc + Vector((math.sin(q) * w, ((l1 + l0) / 2) - math.cos(q) * (l1 - l0) / 2, z)) for q in (2 * math.pi * k / 10 for k in range(10))])
            g_loft(rs, ir, ll, sharp=40)
        g_turn(Vector((ft.x, ft.y, 0.13)), Vector((ft.x, ft.y, 1)), [(0, 0.115), (0.02, 0.122), (0.05, 0.112)], gd, ll, 14)
    g_loft([oval(z, *r, n=16) for z, *r in ((0.76, 0.12, 0.13, 0.03), (0.84, 0.23, 0.19, 0.03), (0.93, 0.25, 0.21, 0.02))], jt, "pelvis")
    module("Pauldrons")   # domes on the shoulders, in lames
    for s, x in (("L", 1), ("R", -1)):
        sh = J[f"upperarm01.{s}"]; o = Vector((0.55 * x, 0, 1)).normalized(); c = sh + Vector((0.01 * x, 0, -0.03))
        C = {"c": c + o * 0.2}; dm = sgm(s_metal("bronze", wear=0.7, inlay=lambda p, c=c, o=o: star8((p - c).dot(Y), (p - c).dot(o.cross(Y)), 0.095) if (p - c).dot(o) > 0.12 else 0), "77552c")
        g_turn(c, c + o, [(-0.015, 0.232), (0.03, 0.235), (0.09, 0.218), (0.15, 0.17), (0.19, 0.1), (0.205, 0.01)], dm, ua if False else f"chest+upperarm.{s}", 20, Fv, caps=(False, False)); _, a1, a2 = g_frame(c, c + o)
        g_bead([c - o * 0.012 + (a1 * math.sin(q) + a2 * math.cos(q)) * 0.236 for q in (2 * math.pi * k / 20 for k in range(20))], 0.017, gd, f"chest+upperarm.{s}", closed=True, sides=6); g_studs([(c + o * 0.05 + (a1 * math.sin(q) + a2 * math.cos(q)) * 0.23, a1 * math.sin(q) + a2 * math.cos(q)) for q in (2 * math.pi * k / 12 for k in range(12))], gd, f"chest+upperarm.{s}", 0.015)
        el = J[f"lowerarm01.{s}"]; g_turn(sh, el, [(0.08, 0.175), (0.13, 0.19), (0.2, 0.182)], bz, f"upperarm.{s}", 16, caps=(False, False)); g_turn(sh, el, [(0.17, 0.165), (0.22, 0.172), (0.28, 0.165)], bz, f"upperarm.{s}", 16, caps=(False, False))
    # the head: low and forward, a bull's
    module("Helmet"); F = Vector((0, -1, -0.42)).normalized(); U = Vector((0, -0.42, 1)).normalized(); U = (U - F * U.dot(F)).normalized(); H0 = NECK + Vector((0, -0.14, 0.1)); at = lambda a, u, f: H0 + X * a + U * u + F * f
    def sq(t, hw, hh, dz, n=14, e=0.66): return [at(hw * math.copysign(abs(math.sin(q)) ** e, math.sin(q)), dz + hh * math.copysign(abs(math.cos(q)) ** e, math.cos(q)), t) for q in (2 * math.pi * k / n for k in range(n))]
    g_turn(NECK + Vector((0, 0.1, -0.08)), H0, [(0, 0.24), (0.1, 0.225), (0.2, 0.19), (0.29, 0.15)], jt, "chest", 16, caps=(False, False))
    for i in range(3): a_ = NECK + Vector((0, 0.08 - 0.075 * i, 0.0 + 0.03 * i)); g_turn(a_, H0, [(0, 0.242 - 0.022 * i), (0.05, 0.236 - 0.022 * i), (0.1, 0.215 - 0.022 * i)], bz, "chest" if i < 2 else "chest+head", 18, U, arc=(-105, 105), thick=0.012)
    fc = sgm(s_metal("bronze", wear=0.5, inlay=lambda p: star8((p - H0).dot(X), (p - H0).dot(F) - 0.14, 0.055) if (p - H0).dot(U) > 0.06 else 0), "77552c")
    g_loft([sq(-0.07, 0.12, 0.11, 0.0), sq(0.0, 0.165, 0.145, 0.0), sq(0.09, 0.165, 0.14, 0.0), sq(0.18, 0.13, 0.115, -0.012), sq(0.28, 0.095, 0.092, -0.03), sq(0.37, 0.095, 0.09, -0.04), sq(0.41, 0.1, 0.088, -0.04), sq(0.44, 0.08, 0.066, -0.04), sq(0.445, 0.04, 0.03, -0.04)], fc, "head", sharp=32)
    g_bead(sq(0.375, 0.101, 0.096, -0.04), 0.011, gd, "head", closed=True); g_box(at(0, -0.125, 0.29), (0.13, 0.2, 0.05), jt, "head", (X, -F, U), 0.015)
    for x in (1, -1):
        g_ball(at(0.128 * x, 0.045, 0.158), 0.03, E_, "head", (1, 1, 0.8), 8, 5); g_loft([[at((0.06 + 0.1 * t) * x, 0.088 - 0.012 * t + dz, 0.2 - 0.07 * t + df) for dz, df in ((-0.006, 0.02), (0.03, 0.0), (0.02, -0.05), (-0.01, -0.03))] for t in (0, 0.4, 0.8, 1.05)], gd, "head", sharp=30)
        g_bead(g_curve([at(0.13 * x, 0.075, 0.02), at(0.26 * x, 0.1, 0.0), at(0.385 * x, 0.15, 0.04), at(0.45 * x, 0.26, 0.11), at(0.44 * x, 0.36, 0.17)], 3), [0.058, 0.056, 0.054, 0.052, 0.049, 0.046, 0.042, 0.037, 0.032, 0.026, 0.019, 0.011, 0.002], hn, "head", sides=9); g_turn(at(0.13 * x, 0.075, 0.02), at(0.26 * x, 0.1, 0.0), [(0.02, 0.07), (0.055, 0.068), (0.06, 0.055)], gd, "head", 10, U)
        e = at(0.15 * x, 0.02, -0.02); g_plate([e, e + X * 0.07 * x + U * 0.03, e + X * 0.17 * x - U * 0.02, e + X * 0.08 * x - U * 0.05], F, 0.022, bz, "head"); g_turn(at(0.045 * x, -0.03, 0.43), at(0.045 * x, -0.03, 0.43) + F + X * 0.4 * x, [(0, 0.026), (0.018, 0.024), (0.018, 0.014)], gd, "head", 8, U, caps=(False, False)); g_ball(at(0.047 * x, -0.03, 0.438), 0.014, E_, "head", seg=6, rings=4)
    g_bead([at(0.045 * math.sin(q), -0.112 + 0.05 * math.cos(q), 0.45) for q in (2 * math.pi * k / 12 for k in range(12))], 0.0095, ir, "head", closed=True)
    module("Back")
    for x in (1, -1):   # the stacks
        b = Vector((0.17 * x, 0.36, 1.26)); u = Vector((0.12 * x, 0.12, 1)).normalized(); g_turn(b, b + u, [(0, 0.06), (0.02, 0.085), (0.24, 0.085), (0.27, 0.068), (0.72, 0.064), (0.74, 0.086), (0.8, 0.09), (0.81, 0.066), (0.74, 0.056)], ir, "chest", 12, caps=(True, False)); g_turn(b + u * 0.74, b + u, [(0, 0.058), (0.004, 0.002)], E_, "chest", 10)
        for t in (0.24, 0.5): g_turn(b + u * t, b + u, [(0, 0.078), (0.035, 0.078)], gd, "chest", 12)
    g_box((0, 0.37, 1.46), (0.24, 0.09, 0.3), bz, "chest", bevel=0.02); g_studs([(Vector((x, 0.418, z)), Y) for x in (-0.09, 0.09) for z in (1.35, 1.57)], gd, "chest", 0.015); g_turn(Vector((0, 0.4, 1.46)), Vector((0, 1, 1.46)), [(0, 0.07), (0.03, 0.07), (0.035, 0.05)], gd, "chest", 12, Z); g_turn(Vector((0, 0.42, 1.46)), Vector((0, 1, 1.46)), [(0, 0.05), (0.018, 0.048), (0.02, 0.002)], sgm(s_metal("linen", wear=0.2), "b8a988"), "chest", 12, Z)
    # cloth of the seat colour: loins before and behind, and a bridle cloth over the neck
    for sg_, y_, h_ in ((-1, -0.262, 0.46), (1, 0.262, 0.5)):
        vs = []; nx, nz = 8, 7
        for j in range(nz + 1):
            for i in range(nx + 1): u, t = 2 * i / nx - 1, j / nz; vs.append(Vector((u * (0.17 + 0.03 * t), y_ + 0.02 * sg_ + sg_ * (0.06 * math.sin(math.pi * t * 0.5) + 0.018 * t * math.cos(u * 7)) - sg_ * 0.05 * u * u * (1 - 0.5 * t), 0.95 - h_ * t + (0.05 * abs(u) if j == nz else 0))))
        g_mesh(vs, [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i) for j in range(nz) for i in range(nx)], "accentcloth", "pelvis", 80, thick=0.012)
    module("Chest"); vs = []; nx, nz = 14, 6   # over the hump of the shoulders, down behind
    for j in range(nz + 1):
        for i in range(nx + 1): u, t = 2 * i / nx - 1, j / nz; q = u * 0.95; y = 0.0 + 0.3 * t; r = 0.0; vs.append(Vector((math.sin(q) * (0.27 + 0.05 * t), y, 1.67 + 0.165 * math.cos(q) * (1 - 0.12 * t * t) - 0.02 * t + 0.006 * math.cos(u * 18))))
    g_mesh(vs, [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i) for j in range(nz) for i in range(nx)], "accentcloth", "chest", 80, thick=0.012)
    module("Body")

FIG_SULTANATE = {"azeb": azeb, "sapper": sapper, "janissary": janissary, "yuzbasi": yuzbasi, "alchemist": alchemist, "assassin": assassin, "master-assassin": lambda: assassin(True), "dervish": dervish,
                 "mamluk-faris": mamluk_faris, "faris": lambda: mamluk_faris(True), "silahdar": silahdar,
                 "homunculus": homunculus, "combat-biologist": combat_biologist, "alchemical-lion": alchemical_lion, "brazen-bull": brazen_bull}
RAGDOLL |= set(FIG_SULTANATE)
