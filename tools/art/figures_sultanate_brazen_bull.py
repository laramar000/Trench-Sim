# The Sultanate's Brazen Bull (class E, 60 mm): a brute grown in the vats and cased in brass. Run by make_figures.py in its own names, with
# figures_court.py's shapes and paints at hand; bb_ marks what is this figure's own. On the owner's references, cues only. Ours: the device
# (a yoke-horned bull's head bearing a disc with an eight-pointed star), the caparison cloth over its back, the copper still between its
# shoulders that feeds its arm, the colours. No man's body is in it: its flesh is masses melted into one, bound to the bones by bb_flesh_bones.
from mathutils.bvhtree import BVHTree as _BVH
BB_HEX = dict(dusk="32281c", duskd="15100a", duskl="5c4830", mane="1c1514", maned="0a0707", manel="3c2f2b", skin="946478", skind="572a48", skinl="b896a4", raw="86304c", brass="7c5626", brassd="38240f", brassl="ab7f3e", gilt="8f6630", giltd="4a3116", giltl="c4965a", bronze="54401f", bronzed="26190c", bronzel="7c5c30", iron="3a3a3c", irond="1c1c1e", ironl="6c6c6e",
              hoof="2a2422", hoofd="120f0e", hoofl="5c5048", horn="b9a88a", hornd="6e5c44", hornl="e4d8bc", hide="4c3a38", hided="241a1a", hidel="7e685e", pale="a08e78", paled="5e5042", palel="cabca0",
              leather="3a261c", leatherd="1e130d", leatherl="604434", copper="7a4a30", copperd="3a2014", copperl="b87a54")


def bb_bind(o, fn):   # each point on the bone, or the mixture of bones ("a:0.7+b:0.3"), that fn(point) names
    at = o.data.attributes.get("bone") or o.data.attributes.new("bone", 'FLOAT', 'POINT')
    for v, d in zip(o.data.vertices, at.data):
        b = fn(v.co)
        if b not in RIG_BONES: RIG_BONES.append(b)
        d.value = RIG_BONES.index(b) + 1
    return o


def bb_mix(**w):   # in eighths, so that few mixtures are named
    w = {k.replace("_", "."): round(v * 8) / 8 for k, v in w.items()}; w = {k: v for k, v in w.items() if v > 0}; t = sum(w.values()) or 1
    return "+".join(w) if len(w) == 1 else "+".join(f"{k}:{v / t:.4f}" for k, v in sorted(w.items()))


def bb_flesh_bones(p):   # arms from the shoulder out, the elbow between, the neck to the head, the belly between the hips and the chest
    w = {}; left = 1.0; J = JOINTS
    for s in ("L", "R"):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; x = 1 if s == "L" else -1
        def far(a, b): d = b - a; t = max(0.0, min(1.0, (p - a).dot(d) / d.length_squared)); return (p - a - d * t).length
        near = min(far(sh, el), far(el, wr)); out = _V((0.8 * x, 0, -0.6))
        arm = sstep(((p - sh).dot(out) + 0.10) / 0.24) * sstep((0.33 - near) / 0.12)
        if arm > 0:
            fore = sstep(((p - el).dot((wr - el).normalized()) + 0.07) / 0.16); w[f"lowerarm_{s}"] = arm * fore; w[f"upperarm_{s}"] = arm * (1 - fore); left -= arm
    left = max(0.0, left); hd = sstep((-p.y - 0.22) / 0.18) * sstep((p.z - 1.44) / 0.10) * sstep((0.26 - abs(p.x)) / 0.08); w["head"] = left * hd; left *= 1 - hd
    c = sstep((p.z - 0.92) / 0.34); w["chest"] = left * c; w["pelvis"] = left * (1 - c)
    return bb_mix(**w)


def bb_melt(make, m, tris_, voxel=0.017, smooth=5):   # what make() builds, melted into one skin; its surface is what plates are laid on
    global CUR
    was = CUR; module("melt"); make(); parts = MODULES.pop("melt"); CUR = was; vs, fs = [], []
    for o in parts:
        k = len(vs); vs += [v.co.copy() for v in o.data.vertices]; fs += [tuple(i + k for i in p.vertices) for p in o.data.polygons]; bpy.data.objects.remove(o)
    me = bpy.data.meshes.new("melt"); me.from_pydata(vs, [], fs); o = bpy.data.objects.new("melt", me); scn.collection.objects.link(o)
    r = o.modifiers.new("r", "REMESH"); r.mode = 'VOXEL'; r.voxel_size = voxel
    s = o.modifiers.new("s", "SMOOTH"); s.factor = 0.5; s.iterations = smooth
    n = sum(len(p.vertices) - 2 for p in o.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.polygons)
    x = o.modifiers.new("d", "DECIMATE"); x.ratio = min(1.0, tris_ / max(1, n))
    out = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o)
    vs = [v.co.copy() for v in out.vertices]; fs = [tuple(p.vertices) for p in out.polygons]
    return ct_solid(vs, fs, m, None, 80, worn=False), _BVH.FromPolygons(vs, fs)


def bb_skin(bolts):   # vat-grown flesh: ashen lilac on the swells, bruised purple in the folds, raw round each bolt, blood run down from it
    def f(p, n, ao, e):
        C = CT_C; s = n.dot(PSX_LIGHT) + 0.16 * _nz.noise(p * 9); up = sstep((p.z - 0.95) / 0.75)
        for b in bolts:
            d = p - b
            if d.length < 0.034: return C["bloodd"]
            if d.length < 0.058 + 0.014 * _nz.noise(p * 50): return psx_lit(C["raw"], n, ao, p=p)
            if -0.26 < d.z < 0 and abs(d.x + 0.012 * math.sin(p.z * 38)) + abs(d.y) * 0.25 < 0.013 + 0.012 * _nz.noise(p * 26) and d.length < 0.15 + 0.12 * abs(_nz.noise(b * 9)): return psx_lit(C["blood"], n, 1, metal=True, p=p)
        c = C["skin"].lerp(C["skinl"], 0.45 * up) if s > -0.05 else C["skin"].lerp(C["skind"], 0.45)
        if s > 0.72: c = c.lerp(C["skinl"], 0.8)
        m = _nz.noise(p * 5.5 + _V((3, 1, 8))) + 0.45 * _nz.noise(p * 15)   # mottling
        if m > 0.12: c = c.lerp(C["raw"], min(0.55, (m - 0.12) * 1.5))
        elif m < -0.42: c = c.lerp(C["skinl"], 0.5)
        fold = abs(_nz.noise(_V((p.x * 4.5, p.y * 4.5, p.z * 13)) + _V((5, 5, 5))))   # creases across the muscle
        if fold < 0.036 and _nz.noise(p * 6 + _V((2, 9, 4))) > -0.05: c = c.lerp(C["skind"], 0.6)
        elif fold < 0.06 and s > 0: c = c.lerp(C["skinl"], 0.4)
        v = abs(_nz.noise(_V((p.x * 8, p.y * 8, p.z * 5)) + _V((1, 5, 9))))
        if v < 0.012 and _nz.noise(p * 5) > 0.12: c = c.lerp(C["skind"], 0.45)
        if ao < 0.74: c = c.lerp(C["skind"], min(0.9, (0.74 - ao) * 2.4))
        if _nz.noise(p * 13 + _V((9, 2, 2))) + 0.5 * _nz.noise(p * 40) > 0.78: c = c.lerp(C["blood"], 0.75)
        return psx_lit(c, n, max(ao, 0.6), p=p)
    return f


def bb_brass(tone="brass", hue=0.0, mark=None):   # cast brass: bright worn edges with a dark line inside them, green and black in the hollows, dents, dried blood
    def f(p, n, ao, e):
        C = CT_C; s = n.dot(PSX_LIGHT) + 0.14 * _nz.noise(p * 18); fine = _nz.noise(p * 80)
        if mark:
            r = mark(p, n)
            if r is not None: return r
        if e < 0.010: return psx_lit(C[tone + "l"] if tone == "dusk" else C["giltl"] if s > -0.1 else C["gilt"], n, 1, metal=True, p=p)
        if e < 0.017: return C[tone + "d"] * 0.6
        g = _nz.noise(_V((p.x * 24, p.y * 24, p.z * 5))) + 0.35 * fine
        if g > 0.66: return psx_lit(C["blood"] if _nz.noise(p * 3.1) > 0.05 else C[tone + "d"], n, ao, p=p)
        if ao < 0.5: return psx_lit(C[tone + "d"].lerp(_V((0.10, 0.16, 0.12)), 0.25), n, ao, p=p)
        c = C[tone + "l"] if s > 0.80 else (C[tone] if s > -0.15 else C[tone].lerp(C[tone + "d"], 0.65))
        w = _nz.noise(p * 7 + _V((4, 2, 7))) + 0.4 * _nz.noise(p * 24)
        if w > 0.15: c = c.lerp(C[tone + "d"], min(0.6, (w - 0.15) * 1.2))
        if abs(_nz.noise(_V((p.x * 9 + p.z * 30, p.y * 9, p.z * 7)))) < 0.010: c = C[tone + "l"]
        return psx_lit(c, n, max(ao, 0.6), metal=True, p=p)
    return f


def bb_hose(p, n, ao, e): return psx_lit(CT_C["ironl"] if n.dot(PSX_LIGHT) > 0.35 else CT_C["iron"], n, ao, metal=True, p=p) if e > 0.004 else CT_C["irond"]


def brazen_bull():
    global UV_ANGLE, TEX_MOST
    ct_begin(**BB_HEX); UV_ANGLE = 72; TEX_MOST = {"Body": 1536, "Chest": 1280, "Hip": 1280, "Pauldrons": 1024, "Helmet": 1024, "Back": 768, "Accent": 1024}; TEX_SIZES.update(Hip=1024)
    X, Y, Z = _V((1, 0, 0)), _V((0, 1, 0)), Z3
    ct_joints((0.50, 0.03, 1.47), (0.76, 0.08, 1.12), (0.72, -0.20, 0.93), (0.25, 0.05, 0.86), (0.37, -0.13, 0.53), (0.35, -0.02, 0.15), (0, -0.22, 1.56), (0, -0.50, 1.90),
              right=dict(lowerarm01=(-0.74, 0.12, 1.12), wrist=(-0.68, -0.22, 1.00), lowerleg01=(-0.38, -0.06, 0.53), foot=(-0.37, 0.12, 0.15)))
    J = JOINTS; bolts = []
    BR, GD, IR = ct_mat(bb_brass()), ct_mat(ct_metal("gilt")), ct_mat(ct_plate("iron", rust=0.2)); FUR, PALE, HOOF = ct_mat(ct_fur("hide")), ct_mat(ct_fur("pale")), ct_mat(ct_metal("hoof"))
    HOSE, DARK, STRAP, CU, BZ = ct_mat(bb_hose), ct_mat(ct_dark), ct_mat(ct_strap), ct_mat(bb_brass("copper")), ct_mat(bb_brass("bronze")); DU, MANE = ct_mat(bb_brass("dusk")), ct_mat(ct_fur("mane")); EMB = ct_mat(lambda p, n, ao, e: (*(CT_C["emberl"] if _nz.noise(p * 40) > 0 else CT_C["ember"]), 1.0)); FLESH = ct_mat(bb_skin(bolts))
    ball = lambda c, r: g_ball(c, 1.0, FLESH, None, r, 18, 12)

    # ---- the flesh ----
    def meat():
        ball((0, 0.05, 0.90), (0.36, 0.29, 0.21)); ball((0, -0.08, 1.07), (0.43, 0.38, 0.27)); ball((0, -0.13, 0.98), (0.35, 0.30, 0.18)); ball((0, 0.02, 1.32), (0.48, 0.35, 0.28))
        ball((0, 0.15, 1.52), (0.43, 0.31, 0.27)); ct_tube([(0, 0.05, 1.52), (0, -0.18, 1.60), (0, -0.42, 1.67)], [0.30, 0.22, 0.155], FLESH, None, 14, 3)
        for x in (1, -1):
            ball((0.20 * x, -0.235, 1.36), (0.235, 0.15, 0.165)); ball((0.36 * x, 0.13, 1.28), (0.17, 0.22, 0.29)); ball((0.27 * x, 0.04, 1.62), (0.26, 0.20, 0.16)); ball((0.13 * x, -0.32, 1.17), (0.13, 0.10, 0.09))
            s = "L" if x > 0 else "R"; sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; d, a, f = ct_frame(sh, el)
            ball(sh + _V((0.03 * x, 0, 0.02)), (0.245, 0.235, 0.225)); ct_tube([sh, sh.lerp(el, 0.5), el], [0.19, 0.185, 0.135], FLESH, None, 14, 3)
            ball(sh.lerp(el, 0.55) + f * 0.075, (0.13, 0.12, 0.17)); ball(sh.lerp(el, 0.45) - f * 0.085, (0.135, 0.12, 0.18)); ball(el, (0.135, 0.135, 0.135))
            ct_tube([el, el.lerp(wr, 0.35), el.lerp(wr, 0.75), wr], [0.14, 0.165, 0.13, 0.105], FLESH, None, 14, 3)
    body, tree = bb_melt(meat, FLESH, 9000); CT_BODY["tree"] = tree; bb_bind(body, bb_flesh_bones)

    def out(q, z, room=0.0, cy=-0.02):   # the point on the trunk at a height, q round from the front (+ to its left), and the way out
        u = _V((math.sin(q), -math.cos(q), 0)); r = min(tree.ray_cast(_V((0, cy, z)), u, 0.8)[3] or 0.4, 0.52); return _V((0, cy, z)) + u * (r + room), u
    def on(o, d, room=0.0):   # the skin met from outside
        h = tree.ray_cast(o, d.normalized(), 1.0); return (h[0] + h[1] * room, h[1]) if h[0] is not None else (o, -d)

    # the fists, about where the page lays what they hold
    for s in ("L", "R"):
        wr = J[f"wrist.{s}"].copy(); d = FISTS[s][1]; J[f"wrist.{s}"] = wr - d * 0.035; ct_fist(s, FLESH, f"lowerarm.{s}", 1.95, seg=8); J[f"wrist.{s}"] = wr

    # ---- the legs: shaggy, on cloven hoofs ----
    def furred(p, n, ao, e): return CT_FN[FUR if p.z > 0.30 + 0.06 * _nz.noise(p * 12) else PALE](p, n, ao, e)
    LEG = ct_mat(furred)
    for s, x in (("L", 1), ("R", -1)):
        hp, kn, ft = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; ul, ll = f"upperleg.{s}", f"lowerleg.{s}"; hock = kn.lerp(ft, 0.62) + _V((0, 0.07, 0))
        leg = ct_tube([hp + _V((-0.02 * x, 0, 0.08)), hp.lerp(kn, 0.4), kn, kn.lerp(hock, 0.5), hock, ft + _V((0, 0, -0.02))], [0.17, 0.170, 0.145, 0.130, 0.10, 0.105], LEG, None, 14, 3)
        bb_bind(MODULES["Body"][-1], lambda p, hp=hp, kn=kn, s=s: (lambda k: bb_mix(**{f"lowerleg_{s}": k, f"upperleg_{s}": 1 - k}))(sstep((kn.z + 0.08 - p.z) / 0.16)))
        locks = []
        for z, r_, k, in ((0.47, 0.135, 11), (0.38, 0.12, 11), (0.30, 0.105, 11)):   # locks down the shin
            c = kn.lerp(hock, (kn.z - z) / (kn.z - hock.z)) if z > hock.z else hock.lerp(ft, (hock.z - z) / (hock.z - ft.z + 1e-6))
            for i in range(k): q = 2 * math.pi * (i + 0.5 * (int(z * 100) % 2)) / k; u = _V((math.sin(q), -math.cos(q), 0)); locks.append((c + u * r_ * 0.93, u, (_V((0, 0, -1)) + u * 0.28).normalized()))
        ct_tufts(locks, 0.15, 0.085, FUR, ll, seed=2)
        ct_tufts([(ft + _V((0, -0.01, 0.075)) + u * 0.10, u, (_V((0, 0, -1)) + u * 0.62).normalized()) for u in (_V((math.sin(q), -math.cos(q), 0)) for q in (2 * math.pi * i / 13 for i in range(13)))], 0.17, 0.085, PALE, ll, seed=5)
        ct_tufts([(ft + _V((0, -0.01, 0.13)) + u * 0.095, u, (_V((0, 0, -1)) + u * 0.45).normalized()) for u in (_V((math.sin(q), -math.cos(q), 0)) for q in (2 * math.pi * (i + 0.5) / 12 for i in range(12)))], 0.15, 0.085, PALE, ll, seed=7)
        for o in (1, -1):
            hc = _V((ft.x + 0.066 * o, ft.y - 0.03, 0)); rs = [[hc + _V((math.sin(q) * w - 0.010 * o * (z > 0.1), (l1 + l0) / 2 - math.cos(q) * (l1 - l0) / 2, z)) for q in (2 * math.pi * k / 12 for k in range(12))] for z, w, l0, l1 in ((0.0, 0.072, -0.21, 0.11), (0.035, 0.071, -0.20, 0.11), (0.12, 0.062, -0.13, 0.10), (0.19, 0.05, -0.06, 0.09))]
            ct_loft(rs, HOOF, ll, sharp=45)

    # ---- the belt, its plate and the device ----
    module("Hip"); N = 40; belt = [[out(2 * math.pi * i / N, z, r)[0] for i in range(N)] for z, r in ((0.865, 0.012), (0.87, 0.040), (0.965, 0.040), (0.97, 0.012))]
    ct_loft(belt, STRAP, "pelvis", caps=(False, False), sharp=50)
    for z in (0.872, 0.962): ct_bead([out(2 * math.pi * i / N, z, 0.040)[0] for i in range(N)], 0.013, GD, "pelvis")
    ct_studs([(lambda a: (a[0], a[1]))(out(2 * math.pi * i / 26, 0.917, 0.043)) for i in range(26)], GD, "pelvis", 0.017)
    module("Chest"); BP = "chest:0.5000+pelvis:0.5000"
    def shield(u, v):   # broad above, its shoulders drawn up, coming to a point
        a = 2 * u - 1; w = 0.90 * (1 - 0.62 * max(0, v - 0.30) ** 1.4 / 0.70 ** 1.4); top = 1.135 + 0.075 * abs(a) ** 2.2 - 0.03 * (abs(a) > 0.97); bot = 0.745 + 0.12 * abs(a) ** 1.5
        return out(a * w, top + (bot - top) * v, 0.022 + 0.030 * (1 - a * a))[0]
    pl, rim, _ = ct_sheet(shield, 18, 10, BZ, BP, 0.020, inward=(0, 0, 1.05)); ct_bead(rim[::1], 0.017, GD, BP)
    ct_studs([(shield(u, v) + _V((0, -0.022, 0)), out(2 * u - 1, 1.05)[1]) for u, v in [(0.08, 0.10), (0.92, 0.10), (0.10, 0.34), (0.90, 0.34), (0.2, 0.62), (0.8, 0.62), (0.5, 0.93), (0.30, 0.06), (0.70, 0.06)]], GD, BP, 0.015)
    face = lambda a, z, r=0.0: out(a / 0.43, z, 0.070 + r)[0]   # a place on the plate, a metres across
    HD = [(1.025, 0.060), (1.000, 0.088), (0.960, 0.080), (0.905, 0.050), (0.850, 0.044), (0.825, 0.030)]   # the head: a wedge
    ct_loft([[face(-w, z, -0.03), face(-w * 0.9, z, 0.012), face(-w * 0.35, z, 0.034), face(w * 0.35, z, 0.034), face(w * 0.9, z, 0.012), face(w, z, -0.03)] for z, w in HD], GD, BP, sharp=30)
    for x in (1, -1):
        ct_tube([face(0.05 * x, 1.005, 0.01), face(0.15 * x, 0.995, 0.012), face(0.235 * x, 1.035, 0.004), face(0.245 * x, 1.10, -0.004), face(0.195 * x, 1.145, -0.004)], [0.026, 0.028, 0.024, 0.016, 0.004], GD, BP, 7, 4)   # the yoke of its horns
        ct_solid([face(0.036 * x, 0.965, 0.036), face(0.070 * x, 0.976, 0.022), face(0.050 * x, 0.948, 0.032)], [(0, 1, 2)], DARK, BP, worn=False)
    for r, m_, h in ((0.078, IR, 0.014), (0.060, GD, 0.022)):   # the disc between them, its star
        c = face(0, 1.098, h); ct_turned(c, c + _V((0, -1, 0.10)), [(-0.04, r), (0.0, r), (0.006, r * 0.9)], m_, BP, 18, Z)
    c = face(0, 1.098, 0.032); nn = _V((0, -1, 0.10)).normalized(); w_ = nn.cross(X).normalized()
    st = [c + (X * math.sin(math.pi * i / 8) + w_ * math.cos(math.pi * i / 8)) * (0.050 if i % 2 == 0 else 0.024) for i in range(16)]; ct_solid([*st, c + nn * 0.016], [(i, (i + 1) % 16, 16) for i in range(16)], EMB, BP, flat=True, worn=False)

    # ---- the tassets: brass scales in rows, a fringe of the seat colour ----
    module("Hip")
    def tasset(q0, half, z1, leg, most, rows, cols, flare=0.10, z0=0.925):   # (lower down it goes with the thigh behind it, `most` of the way)
        on_leg = lambda p: bb_mix(**{"pelvis": 1 - (k := most * sstep((z0 - p.z) / 0.26)), f"upperleg_{leg}": k})
        def P(u, v):
            a = q0 + half * (2 * u - 1) * (1 + 0.10 * v); b, w = out(a, 0.91, 0.028); return _V((b.x, b.y, z0 + (z1 - z0) * v)) + w * flare * v ** 0.8
        bb_bind(ct_sheet(P, max(4, cols), 5, STRAP, None, 0.012, inward=(0, 0, 0.7))[0], on_leg); vs, fs = [], []; H = 1 / rows
        for j in reversed(range(rows)):
            for i in range(cols + (j % 2)):
                u = (i + (0.5 if j % 2 == 0 else 0.0)) / cols; v = j * H + 0.01; W = 0.52 / cols
                ua, ub = max(0.0, u - W), min(1.0, u + W); at = lambda a, b, r: P(a, min(b, 1.02)) + out(q0 + half * (2 * a - 1), 0.91)[1] * r; k = len(vs); um = (ua + ub) / 2; h = H * 1.18
                vs += [at(ua, v, 0.014), at(ub, v, 0.014), at(ub, v + h * 0.66, 0.030), at(um + (ub - um) * 0.55, v + h * 0.93, 0.034), at(um - (um - ua) * 0.55, v + h * 0.93, 0.034), at(ua, v + h * 0.66, 0.030), at(um, v + h * 0.45, 0.044),
                       at(ub, v + h * 0.62, 0.010), at(um, v + h * 0.86, 0.010), at(ua, v + h * 0.62, 0.010)]
                fs += [(k + a, k + b, k + 6) for a, b in ((0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 0))] + [(k + 2, k + 7, k + 8, k + 3), (k + 3, k + 8, k + 4), (k + 4, k + 8, k + 9, k + 5)]
        bb_bind(ct_solid(vs, fs, BR, None, 32), on_leg)
        w = lambda u: out(q0 + half * (2 * u - 1), 0.91)[1]; hem = [P(i / 10, 1.0) + w(i / 10) * 0.016 for i in range(11)]; bb_bind(ct_bead(hem, 0.018, GD, None, closed=False), on_leg)
        n = max(6, round(half * 26)); vs, fs = [], []
        for i in range(n):   # its tassels
            u = (i + 0.5) / n; c, d = P(u, 1.0) + w(u) * 0.012, w(u); t = d.cross(Z).normalized(); g = half * 0.50 / n * 1.05; k = len(vs); L = 0.105 * (1 + 0.16 * math.sin(i * 2.7))
            vs += [c + t * g * 0.8 + d * 0.012, c - t * g * 0.8 + d * 0.012, c - t * g * 0.8 - d * 0.014, c + t * g * 0.8 - d * 0.014] + [c - Z * L + d * 0.016 + t * a * g + d * b for a, b in ((1.05, 0.014), (-1.05, 0.014), (-1.05, -0.016), (1.05, -0.016))]
            fs += [(k + a, k + (a + 1) % 4, k + 4 + (a + 1) % 4, k + 4 + a) for a in range(4)] + [(k + 4, k + 5, k + 6, k + 7)]
        bb_bind(ct_solid(vs, fs, "accentcloth", None, 60, worn=False), on_leg)
    tasset(0.0, 0.40, 0.46, "L", 0.0, 6, 5, 0.03); tasset(math.radians(66), 0.52, 0.50, "L", 0.9, 6, 6, 0.17); tasset(math.radians(-66), 0.52, 0.66, "R", 0.9, 4, 6, 0.10)
    tasset(math.radians(134), 0.42, 0.48, "L", 0.6, 6, 5, 0.10); tasset(math.radians(-134), 0.42, 0.48, "R", 0.6, 6, 5, 0.10); tasset(math.radians(180), 0.34, 0.42, "L", 0.0, 7, 4, 0.08, 0.90)
    for x in (1, -1):   # chains from the plate round to the hips
        ct_chain([out(0.86 * x, 1.10, 0.03)[0], out(1.15 * x, 1.05, 0.045)[0], out(1.45 * x, 1.00, 0.045)[0], out(1.8 * x, 0.965, 0.05)[0]], 0.012, GD, "pelvis")
    kn, hp = J["lowerleg01.R"], J["upperleg01.R"]   # a cop on the right knee
    fr = _V((-0.35, -1, 0)).normalized(); sd = fr.cross(Z); KB = "lowerleg.R:0.5000+upperleg.R:0.5000"
    for z0, z1, r, arc_, pk in ((-0.115, 0.010, 0.150, 1.05, -0.05), (-0.035, 0.115, 0.168, 1.20, 0.075)):   # (each domed; the lower comes to a point below, the upper above)
        def cop(u, v):
            a = 2 * u - 1; lo, hi = z0 + min(0, pk) * (1 - abs(a)), z1 + max(0, pk) * (1 - abs(a)); q = a * arc_
            return kn + (fr * math.cos(q) + sd * math.sin(q)) * (r + 0.030 * math.sin(math.pi * v) * math.cos(q)) + Z * (lo + (hi - lo) * v)
        _, rm, _ = ct_sheet(cop, 12, 4, BR, KB, 0.015, inward=kn); ct_bead(rm, 0.011, GD, KB)
    ct_horn([kn + fr * 0.185, kn + fr * 0.25 + Z * 0.01, kn + fr * 0.29 + Z * 0.045], 0.034, GD, KB, 8)

    # ---- the shoulders ----
    module("Pauldrons")
    def shell(s, R, v0, v1, u, bone, flare=0.03, wide=1.0, m=DU, bead=0.014, n=14):   # a curved lame over a shoulder: v degrees up from straight out, u degrees to front and back
        x = 1 if s == "L" else -1; c = J[f"upperarm01.{s}"] + _V((0.05 * x, 0.02, -0.01))
        def P(a, b):
            t = math.radians(v1 + (v0 - v1) * b); q = math.radians(u * (2 * a - 1)); r = R + flare * b ** 3
            return c + (_V((x * math.cos(t), 0, math.sin(t))) * math.cos(q) + _V((0, -1, 0)) * math.sin(q) * wide) * r
        _, rm, _ = ct_sheet(P, n, 5, m, bone, 0.018, inward=c); ct_bead(rm, bead, BZ, bone); return P, c
    b1, b2, b3 = "chest:0.5000+upperarm.L:0.5000", "chest:0.2500+upperarm.L:0.7500", "upperarm.L"
    shell("L", 0.272, -34, 2, 60, b3); shell("L", 0.290, -8, 30, 66, b2); P1, c1 = shell("L", 0.308, 20, 84, 66, b1, 0.045)
    ct_studs([(P1(a, 0.90) + (P1(a, 0.90) - c1).normalized() * 0.018, P1(a, 0.90) - c1) for a in [i / 11 for i in range(1, 11)]], GD, b1, 0.016)
    def wing(u, v):   # the haute-piece: it stands up beside the head
        b = P1(0.10 + 0.80 * u, 0.02); h = 0.060 * math.sin(math.pi * (0.12 + 0.76 * u)) ** 0.8; return b + _V((-0.02 + 0.05 * v, 0, -0.03)) + _V((0.30, 0, 1)).normalized() * (h + 0.03) * v
    _, rm, _ = ct_sheet(wing, 12, 4, DU, b1, 0.018, inward=(1.4, 0, 1.7)); ct_bead(rm, 0.014, BZ, b1)
    for i in range(5): p0 = wing(0.14 + 0.18 * i, 1.0); ct_horn([p0 - Z * 0.01, p0 + _V((0.018, 0, 0.030)), p0 + _V((0.045, 0, 0.058))], 0.020, GD, b1, 6)
    d1, d2 = "chest:0.5000+upperarm.R:0.5000", "chest:0.2500+upperarm.R:0.7500"
    shell("R", 0.285, 2, 34, 46, d2); P2, c2 = shell("R", 0.305, 26, 92, 52, d1, 0.03)
    ct_studs([(P2(a, 0.88) + (P2(a, 0.88) - c2).normalized() * 0.018, P2(a, 0.88) - c2) for a in [i / 8 for i in range(1, 8)]], GD, d1, 0.016)

    # ---- the arms: a spiked vambrace; a sleeve that the hoses run to ----
    module("Chest"); el, wr = J["lowerarm01.L"], J["wrist.L"]; d, a_, f_ = ct_frame(el, wr); fa = "lowerarm.L"
    for i, (t0, t1) in enumerate(((0.10, 0.40), (0.36, 0.66), (0.62, 0.95))):
        rg = ct_fitted(el, wr, [(t0, 0.004), (t0, 0.030), (t1 - 0.03, 0.022), (t1, 0.034), (t1, 0.004)], 0.0, 18); ct_loft(rg, BR, fa, caps=(False, False)); ct_bead(rg[3], 0.011, GD, fa)
        if i == 0: ct_bead(rg[1], 0.016, GD, fa)
        for q in (-60, -20, 20, 60, 100):   # spikes on the outside
            u = a_ * math.cos(math.radians(q)) + f_ * math.sin(math.radians(q)); u = u if a_.x > 0 else -a_ * math.cos(math.radians(q)) + f_ * math.sin(math.radians(q)); o = el.lerp(wr, (t0 + t1) / 2); p0 = o + u * ((ct_reach(o, u, 0.3) or 0.13) + 0.02); ct_horn([p0, p0 + u * 0.04, p0 + u * 0.085], 0.027, GD, fa, 6)
    el, wr = J["lowerarm01.R"], J["wrist.R"]; fa = "lowerarm.R"; slv = ct_fitted(el, wr, [(0.22, 0.004), (0.22, 0.030), (0.40, 0.022), (0.62, 0.022), (0.88, 0.032), (0.95, 0.032), (0.95, 0.004)], 0.0, 18)
    ct_loft(slv, BR, fa, caps=(False, False)); [ct_bead(slv[i], 0.016, GD, fa) for i in (1, 4)]; ct_studs([(p, p - el.lerp(wr, 0.52)) for p in slv[3][::2]], GD, fa, 0.015)

    # ---- the still on its back, and the hoses from it to the gun arm ----
    module("Back"); sb = _V((-0.17, 0.41, 1.02)); su = _V((-0.10, 0.10, 1)).normalized()
    ct_turned(sb, sb + su, [(0, 0.06), (0.03, 0.115), (0.09, 0.15), (0.26, 0.155), (0.33, 0.135), (0.38, 0.085), (0.42, 0.055), (0.47, 0.05)], CU, "chest", 18)
    for t, r in ((0.09, 0.155), (0.26, 0.160)): ct_turned(sb + su * (t - 0.018), sb + su * 2, [(0, r), (0.004, r + 0.012), (0.032, r + 0.012), (0.036, r)], GD, "chest", 18, caps=(False, False))
    ct_turned(sb + su * 0.45, sb + su * 2, [(0, 0.07), (0.02, 0.085), (0.05, 0.085), (0.06, 0.06), (0.065, 0.012)], GD, "chest", 12)
    s2 = _V((0.19, 0.41, 1.06)); ct_turned(s2, s2 + Z, [(0, 0.05), (0.025, 0.095), (0.20, 0.095), (0.24, 0.06), (0.29, 0.05), (0.30, 0.07), (0.33, 0.07)], CU, "chest", 14); [ct_turned(s2 + Z * t, s2 + Z * 2, [(0, 0.098), (0.004, 0.107), (0.026, 0.107), (0.03, 0.098)], GD, "chest", 14, caps=(False, False)) for t in (0.05, 0.15)]
    ct_tube([s2 + Z * 0.31, s2 + Z * 0.37 - X * 0.03, _V((0.04, 0.45, 1.45)), sb + su * 0.42 + X * 0.05], [0.022, 0.022, 0.022, 0.022], GD, "chest", 7)
    module("Chest"); sl = lambda t, q, r=0.03: (lambda o, u: o + u * ((ct_reach(o, u, 0.3) or 0.14) + r))(el.lerp(wr, t), _V((0.25 * math.cos(q), 0.9 * math.sin(q), -abs(math.cos(q)) - 0.1)).normalized())
    runs = [([_V((-0.26, 0.47, 1.22)), _V((-0.46, 0.44, 1.18)), _V((-0.66, 0.34, 1.08)), sl(0.30, 1.1)], 0.042), ([_V((-0.24, 0.48, 1.12)), _V((-0.44, 0.46, 1.04)), _V((-0.62, 0.32, 0.95)), sl(0.45, 0.5)], 0.042)]
    for pts, r in runs:
        line = ct_tube(pts, [r] * len(pts), HOSE, None, 8, 7, bumps=lambda j, q: 1.16 if j % 2 else 0.90); n = len(line)
        bb_bind(MODULES["Chest"][-1], lambda p, line=line, n=n: (lambda t: bb_mix(chest=max(0.0, 1 - 2 * t), upperarm_R=1 - abs(2 * t - 1), lowerarm_R=max(0.0, 2 * t - 1)))(sstep(min(range(n), key=lambda i: (line[i] - p).length) / (n - 1))))
        for e, d in ((line[0], line[0] - line[1]), (line[-1], line[-1] - line[-2])): ct_turned(e - d.normalized() * 0.03, e + d, [(0, r * 1.5), (0.055, r * 1.5)], GD, "chest" if e is line[0] else "lowerarm.R", 10)

    # ---- bronze over its flanks and its right breast, a mane between the mask and all of it ----
    def lame(q0, q1, zt, zb, room, bone="chest", dip=0.0, m=BZ):   # a band laid on the trunk from q0 to q1 round it
        def P(u, v): q = q0 + (q1 - q0) * u; z = zt + (zb - zt) * v - dip * math.sin(math.pi * u); return out(q, z, room + 0.022 * v)[0]
        _, rm, g = ct_sheet(P, 12, 3, m, bone, 0.016, inward=(0, -0.02, (zt + zb) / 2)); ct_bead(rm, 0.012, GD, bone); ct_studs([(P(u, 0.35), P(u, 0.35) - _V((0, -0.02, zt))) for u in (0.08, 0.92)], GD, bone, 0.018)
    for x in (1, -1):
        for i in (2, 1, 0): lame(0.80 * x, 2.15 * x, 1.345 - 0.085 * i, 1.235 - 0.085 * i, 0.016 + 0.004 * i, dip=0.02)
    lame(-0.92, -0.14, 1.490, 1.330, 0.012, dip=0.045, m=DU)
    for i, (t0, t1) in enumerate(((0.30, 0.58), (0.54, 0.84))):   # lames down the gun arm
        sh_, el_ = J["upperarm01.R"], J["lowerarm01.R"]; rg = ct_fitted(sh_, el_, [(t0, 0.010), (t0, 0.034), (t1, 0.040), (t1, 0.010)], 0.0, 18); ct_loft(rg, BZ, "upperarm.R", caps=(False, False)); ct_bead(rg[2], 0.013, GD, "upperarm.R")
    mane = []
    nk, nd = _V((0, -0.33, 1.645)), _V((0, -0.93, 0.30)).normalized()
    for row, (t, r_, m_) in enumerate(((-0.10, 0.215, 22), (0.0, 0.190, 20), (0.08, 0.170, 18))):
        for i in range(m_): q = 2 * math.pi * (i + 0.5 * (row % 2)) / m_; w_ = X * math.sin(q) + nd.cross(X) * math.cos(q); mane.append((nk + nd * t + w_ * r_ * 0.92, w_, (w_ * 0.75 - nd * 0.75 - Z * 0.55).normalized()))
    ct_tufts(mane, 0.17, 0.090, MANE, "chest:0.5000+head:0.5000", seed=11)

    # ---- bolts let into the flesh ----
    def bolt(o, d, r=0.036):
        p, n = on(o, d); bolts.append(p.copy()); bone = bb_flesh_bones(p)   # (as the flesh round it moves)
        ct_turned(p - n * 0.02, p + n, [(0, r), (0.030, r), (0.042, r * 0.72), (0.043, r * 0.5), (0.034, r * 0.45)], IR if r < 0.04 else BR, bone, 8, Z)
    F = _V((0, 1, 0))
    for o, d, r in ((_V((-0.24, -1, 1.27)), F, 0.030), (_V((0.27, -1, 1.27)), F, 0.030), (_V((0.40, -1, 1.38)), F, 0.034), 
                        (_V((1.4, 0.05, 1.20)), -X, 0.040), (_V((0.36, 1, 1.42)), -F, 0.038), (_V((0.42, 1, 1.24)), -F, 0.032), (_V((-0.44, 1, 1.45)), -F, 0.036), (_V((0.62, 1, 1.36)), -F, 0.034)): bolt(o, d, r)
    # great seals on its breast, on a cord of beads
    for px, pz, r in ((0.30, 1.47, 0.082), (0.155, 1.435, 0.052), (0.05, 1.42, 0.044)):
        p, n = on(_V((px, -1, pz)), F); n = (n + _V((0, -0.6, 0))).normalized(); ct_turned(p - n * 0.02, p + n, [(0, r), (0.030, r), (0.036, r * 0.86), (0.028, r * 0.80), (0.028, r * 0.45), (0.040, r * 0.36), (0.044, 0.004)], GD, "chest", 16, Z)
    ct_studs([on(_V((0.46 - 0.056 * i, -1, 1.50 - 0.13 * math.sin(math.pi * min(1, i / 9)))), F) for i in range(1, 12)], GD, "chest", 0.020)

    # ---- the mask: a bull's head in brass, sunk between the shoulders ----
    module("Helmet"); Fv = _V((0, -1, -0.60)).normalized(); U = _V((0, -0.60, 1)).normalized(); H0 = _V((0, -0.47, 1.70)); at = lambda a, u, f: H0 + X * a + U * u + Fv * f
    def sq(t, wt, wb, up, dn, n=18):   # wt, wb: half width above and below
        r = []
        for k in range(n):
            q = 2 * math.pi * k / n; c, s_ = math.cos(q), math.sin(q); h = up if c > 0 else dn; w = wt if c > 0 else wb + (wt - wb) * (1 + c) ** 2; r.append(at(w * math.copysign(abs(s_) ** 0.72, s_), h * math.copysign(abs(c) ** 0.8, c), t))
        return r
    star = lambda p, n: (lambda a, b: (CT_C["giltl"] if star8(a, b, 0.052) == 1 else None) if (p - H0).dot(U) > 0.05 else None)((p - H0).dot(X), (p - H0).dot(Fv) - 0.075)
    MASK = ct_mat(bb_brass("gilt", mark=star))
    ct_loft([sq(-0.13, 0.155, 0.13, 0.130, 0.13), sq(-0.05, 0.180, 0.15, 0.158, 0.15), sq(0.04, 0.184, 0.145, 0.160, 0.15), sq(0.11, 0.160, 0.125, 0.140, 0.14), sq(0.18, 0.122, 0.105, 0.112, 0.128), sq(0.26, 0.100, 0.094, 0.092, 0.118), sq(0.33, 0.106, 0.098, 0.084, 0.112), sq(0.385, 0.108, 0.094, 0.074, 0.098), sq(0.42, 0.084, 0.070, 0.050, 0.070), sq(0.425, 0.03, 0.03, 0.02, 0.03)], MASK, "head", sharp=34)
    ridge = [at(0, h, t) for t, h in ((-0.10, 0.150), (0.0, 0.172), (0.09, 0.158), (0.18, 0.116), (0.27, 0.094), (0.36, 0.080))]; ct_tube(ridge, [0.020] * 5 + [0.012], GD, "head", 6, 3)
    ct_bead([H0 + (p - H0) * 1.06 for p in sq(0.30, 0.100, 0.094, 0.087, 0.114, 20)], 0.012, GD, "head"); ct_studs([(p, p - at(0, 0, -0.115)) for p in sq(-0.115, 0.166, 0.14, 0.139, 0.137, 20)], GD, "head", 0.015)
    for x in (1, -1):
        ec = at(0.142 * x, 0.045, 0.125); en = (X * 0.86 * x + Fv * 0.45 + U * 0.18).normalized()
        ct_turned(ec - en * 0.02, ec + en, [(0, 0.052), (0.034, 0.050), (0.036, 0.036), (0.018, 0.034)], GD, "head", 12, U, caps=(False, False)); g_ball(ec + en * 0.004, 0.034, EMB, "head", (1, 1, 1), 9, 6)
        ct_tube([at(0.075 * x, 0.128, 0.175), at(0.135 * x, 0.108, 0.150), at(0.178 * x, 0.088, 0.08), at(0.196 * x, 0.052, 0.01)], [0.012, 0.024, 0.024, 0.010], GD, "head", 7, 3)   # the brow
        for k in range(5): ct_studs([(at((0.128 - 0.004 * k) * x, -0.006 - 0.012 * k, 0.185 + 0.032 * k), X * x)], GD, "head", 0.011)
        nc = at(0.050 * x, -0.012, 0.412); nn = (Fv + X * 0.5 * x).normalized(); ct_turned(nc - nn * 0.012, nc + nn, [(0, 0.034), (0.026, 0.030), (0.026, 0.019), (0.006, 0.017)], GD, "head", 9, U, caps=(False, False)); ct_turned(nc - nn * 0.01, nc + nn, [(0, 0.022), (0.016, 0.020)], DARK, "head", 8, U)
        root = [at(0.13 * x, 0.105, 0.0), at(0.245 * x, 0.135, -0.005), at(0.365 * x, 0.140, 0.05), at(0.425 * x, 0.185, 0.145), at(0.410 * x, 0.255, 0.225)]
        ct_horn(root, 0.066, None, "head", 10, 16, 5, flat=0.92); ct_turned(root[0], root[1], [(0.03, 0.078), (0.04, 0.086), (0.075, 0.083), (0.085, 0.07)], GD, "head", 12, U)
        ln = ct_line(root, 6); ct_turned(ln[-10], ln[-9], [(0, 0.043), (0.004, 0.049), (0.03, 0.046), (0.034, 0.038)], GD, "head", 10, U, caps=(False, False))
        e = at(0.165 * x, 0.040, -0.035); ct_sheet(lambda u, v, e=e, x=x: e + X * x * 0.20 * v + U * (-0.055 * v - 0.035 * v * v + (u - 0.5) * 0.115 * math.sin(math.pi * (0.16 + 0.80 * v))) - Fv * (0.03 * v - 0.028 * math.sin(math.pi * u)), 5, 6, BR, "head", 0.014, inward=e + Fv * 0.4)   # ears of plate
    ring = [at(0.052 * math.sin(q), -0.068 - 0.060 + 0.060 * math.cos(q), 0.418 + 0.012 * math.cos(q)) for q in (2 * math.pi * i / 16 for i in range(16))]; ct_bead(ring, 0.013, IR, "head")

    # ---- the crest of lames over its neck, the cloth under them ----
    module("Chest")
    def hump(a, y, room):   # over its back: a, metres across; y: from the nape (-0.22) over the hump and down behind
        t = (y + 0.22) / 1.0; q = t * 2.30; c = _V((0, 0.02, 1.36)); u0 = _V((0, -math.cos(0.92 + q), math.sin(0.92 + q))); r = 0.34; o = c + X * a * 0.72; u = (u0 * r + X * a * 0.42).normalized()
        h = tree.ray_cast(o + u * 0.9, -u, 0.9); p = h[0] if h[0] is not None else o + u * 0.36; return p + u * room, u
    lames = [(-0.13, 0.115), (-0.055, 0.125), (0.020, 0.130), (0.095, 0.130), (0.170, 0.120), (0.245, 0.105)]
    for i, (y, w) in enumerate(lames):
        bn = "chest:0.5000+head:0.5000" if i == 0 else "chest"
        _, rm, g = ct_sheet(lambda u, v, y=y, w=w: (lambda a: hump(a, y + 0.115 * v + 0.02 * abs(2 * u - 1), 0.030 + 0.026 * v)[0])(w * (2 * u - 1)), 10, 2, DU, bn, 0.016, inward=(0, 0.05, 1.3)); ct_bead(g[2], 0.012, BZ, bn, closed=False)
        p, u = hump(0, y + 0.075, 0.055); ct_studs([(p, u)], GD, bn, 0.030); ct_studs([hump(w * 0.80 * x, y + 0.085, 0.050) for x in (1, -1)], GD, bn, 0.015)
    def cloth(u, v):
        a = 2 * u - 1; y = -0.10 + 0.88 * v; w = 0.300 + 0.03 * v; p, n = hump(a * w, y, 0.016 + 0.010 * math.cos(a * 9)); return p
    _, rm, g = ct_sheet(cloth, 16, 18, "accentcloth", "chest", 0.012, inward=(0, 0.05, 1.25), worn=False)
    for x in (0, 16): ct_bead([r[x] + (r[x] - _V((0, 0.05, 1.3))).normalized() * 0.012 for r in g], 0.013, GD, "chest", closed=False)
    ct_bead(g[-1], 0.016, GD, "chest", closed=False); ct_tufts([(p, (p - _V((0, 0.05, p.z))).normalized(), _V((0, 0, -1))) for p in ct_line(g[-1], 1)], 0.10, 0.05, "accentcloth", "chest", seed=3)
    # what the still and its flask hang by: a band round each, straps up over the cloth and down to the belt
    for a, c, up, t, r in ((-0.17, sb, su, 0.175, 0.160), (0.19, s2, Z, 0.105, 0.100)):
        ct_turned(c + up * (t - 0.026), c + up * 2, [(0, r), (0.004, r + 0.012), (0.048, r + 0.012), (0.052, r)], STRAP, "chest", 18, caps=(False, False))
        ct_studs([(c + up * t + Y * (r + 0.016), Y)], GD, "chest", 0.030)
        for o in (-1, 1):
            q = a + o * r * 0.62
            ct_sheet(lambda u, v, q=q: hump(q + 0.030 * (2 * u - 1), -0.06 + 0.70 * v, 0.040 - 0.012 * abs(2 * u - 1))[0], 2, 16, STRAP, "chest", 0.012, inward=(0, 0.05, 1.25))
            ct_studs([hump(q, y, 0.044) for y in (0.10, 0.36)], GD, "chest", 0.017)
            top = c + up * t + X * o * r * 0.62 + Y * r * 0.78; low = out(math.pi - q / 0.42, 0.95, 0.045)[0]; hi = hump(q, 0.60, 0.040)[0]
            for p0, p1 in ((hi, top), (top, low)): ct_sheet(lambda u, v, p0=p0, p1=p1: p0.lerp(p1, v) + X * 0.030 * (2 * u - 1) + Y * 0.014, 2, 3, STRAP, "chest" if p0 is hi else "chest:0.5000+pelvis:0.5000", 0.012, inward=(0, 0, 1.1))
    module("Body")


FIG_SULTANATE["brazen-bull"] = brazen_bull
