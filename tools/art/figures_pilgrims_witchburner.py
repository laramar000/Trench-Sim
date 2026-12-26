# The Witchburner, a judge and executioner for hire to the Pilgrims and the Principality (32 mm, 2026-12-25). Run by make_figures.py in its own
# names, after figures_pilgrims_anti_tank_hunter.py (whose ath_mesh, ath_loft and ath_turned it uses).
#
# On the owner's references, cues only: grand and broad; a tall sharp helm that covers the face, with a narrow slit; pale pleated bands at the
# throat; layered pauldrons, each with a small plaque; a long buttoned coat with a sash; a great cloak to the ground with a device on its back; one
# armoured leg put forward with a skull at the knee; a pale gauntlet resting on what he leans on. This project's own: the helm, a faceted spire of
# riveted iron lames edged in brass, plainly metal; the clipped plaques; his device, three tongues of fire in a broken ring over a bar (his gavel);
# the singed hems; the long gavel he leans on. The seat colour is the shoulder cape, the cloak's lining and the sash. No body is in him: every part
# is laid over joints set here and names the bone it rides. His hands are empty: the gavel is the weapon system's (weapons_pilgrims_gavel.py), its
# head on the ground as he stands, raised to strike (`leans` in web/src/anim/loadout.ts).


def witchburner():
    global BODY_BUDGET, TEX_SIZES, PAINT, NECK, HIPS, HEAD_AXIS, JOINTS
    BODY_BUDGET = 9000; TEX_SIZES = {n_: 768 for n_ in ("Body", "Accent", "Helmet", "Chest", "Hip", "Robe", "Coat", "Back")}
    from mathutils import noise as _nz
    V_ = Vector; Z = V_((0, 0, 1)); X = V_((1, 0, 0)); Y = V_((0, 1, 0)); cs, sn_, rad_ = math.cos, math.sin, math.radians
    for k_, c_ in dict(wcoat="5a4030", wcoatin="2a1d16", wcloak="2a282b", wiron="3c3e42", wbrass="9a7630", wband="c4bca8", wdark="0c0a0a", wleather="3a2618", wglove="b8ae98", wplaque="b8ae98",
                       wbone="c8bca0", wboot="2a221c", wgrey="3c3e42", wwrit="c8bca0", wseal="6a1814").items(): M[k_] = mat(k_, c_, 0.3, 18)
    # ---- the joints ----
    JOINTS = {}
    ARM = {"R": (V_((-0.262, 0.010, 1.440)), V_((-0.412, -0.060, 1.190)), V_((-0.408, -0.330, 1.070))), "L": (V_((0.262, 0.010, 1.440)), V_((0.408, -0.050, 1.195)), V_((0.170, -0.278, 1.080)))}   # shoulder, elbow, fist
    LEG = {"L": (V_((0.105, -0.010, 0.94)), V_((0.150, -0.185, 0.530)), V_((0.165, -0.190, 0.085))), "R": (V_((-0.105, 0.0, 0.94)), V_((-0.120, 0.000, 0.500)), V_((-0.135, 0.060, 0.085)))}   # hip, knee, ankle
    for s, x in (("L", 1), ("R", -1)):
        sh, el, fi = ARM[s]; d = (fi - el).normalized(); hp, kn, an = LEG[s]
        JOINTS.update({f"upperarm01.{s}": sh, f"lowerarm01.{s}": el, f"wrist.{s}": el + (fi + d * 0.043 - el) / 1.35, f"upperleg01.{s}": hp, f"lowerleg01.{s}": kn, f"foot.{s}": an})
        FISTS[s] = (fi, d)   # (the page finds a fist 0.043 short of the hand bone, which is a third of the forearm past the wrist)
    NECK = V_((0, 0.0, 1.50)); HIPS = V_((0, 0, 0.94)); HEAD_AXIS = Z.copy()
    RIG_PTS.update({k: v.copy() for k, v in JOINTS.items()}); RIG_PTS.update(neck=NECK.copy(), headtop=V_((0, -0.02, 1.80)), hips=HIPS.copy())
    # ---- shapes ----
    def bones(o, f):   # each point's own bone
        for b in {f(v.co) for v in o.data.vertices}:
            if b not in RIG_BONES: RIG_BONES.append(b)
        at = o.data.attributes.new("bone", 'FLOAT', 'POINT')
        for v, d in zip(o.data.vertices, at.data): d.value = RIG_BONES.index(f(v.co)) + 1
        return o
    def leg(p): s = "L" if p.x > 0 else "R"; return "pelvis" if p.z > 0.96 else (f"upperleg.{s}" if p.z > 0.50 else f"lowerleg.{s}")
    def fold(o, f):   # how deep in a fold each point lies (-1 the bottom, 1 the ridge): the paint darkens and lights it
        at = o.data.attributes.new("fold", 'FLOAT', 'POINT')
        for d, v in zip(at.data, f): d.value = v
        return o
    def sheet(grid, folds, m, thick, inner=None):   # cloth or plate: rows of points, its thickness inward, one closed piece; inner: its lining's stuff
        R_, C_ = len(grid), len(grid[0]); P_ = [p for r in grid for p in r]; N_ = []
        for j in range(R_):
            for i in range(C_):
                a = grid[j][min(i + 1, C_ - 1)] - grid[j][max(i - 1, 0)]; b = grid[min(j + 1, R_ - 1)][i] - grid[max(j - 1, 0)][i]; n = a.cross(b); N_.append(n.normalized() if n.length > 1e-9 else Z)
        if sum(n.dot(V_((p.x, p.y, 0))) for n, p in zip(N_, P_)) < 0: N_ = [-n for n in N_]
        k = len(P_); g = lambda j, i: j * C_ + i
        out = [(g(j, i), g(j, i + 1), g(j + 1, i + 1), g(j + 1, i)) for j in range(R_ - 1) for i in range(C_ - 1)]; inn = [tuple(q + k for q in reversed(f)) for f in out]
        rim = [g(0, i) for i in range(C_)] + [g(j, C_ - 1) for j in range(1, R_)] + [g(R_ - 1, i) for i in range(C_ - 2, -1, -1)] + [g(j, 0) for j in range(R_ - 2, 0, -1)]
        o = ath_mesh(P_ + [p - n * thick for p, n in zip(P_, N_)], out + [(a, b, b + k, a + k) for a, b in zip(rim, rim[1:] + rim[:1])] + inn, m)
        if inner:
            o.data.materials.append(M[inner])
            for f in o.data.polygons:
                if min(f.vertices) >= k: f.material_index = 1
        return fold(o, list(folds) + [-0.35] * k)
    def tube(pts, r, m, sides=6, sm=3):   # one smooth pipe through points; r a number or one for each point
        rs = r if isinstance(r, (list, tuple)) else [r] * len(pts); P_, R_ = [], []
        for i in range(len(pts) - 1):
            p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
            for q in range(sm): t = q / sm; P_.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)); R_.append(rs[i] * (1 - t) + rs[i + 1] * t)
        P_.append(pts[-1]); R_.append(rs[-1]); rings = []; u = None
        for i, p in enumerate(P_):
            d = (P_[min(i + 1, len(P_) - 1)] - P_[max(i - 1, 0)]).normalized(); u = d.orthogonal() if u is None else u - d * u.dot(d); u.normalize(); w = d.cross(u)
            rings.append([p + (u * cs(2 * math.pi * q / sides) + w * sn_(2 * math.pi * q / sides)) * R_[i] for q in range(sides)])
        return ath_loft(rings, m)
    def ribbon(pts, across, wide, thick, m):   # a strap: along points, `across` its breadth
        vs = []
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); a = (across - d * across.dot(d)).normalized(); n = a.cross(d)
            vs.append([p + a * (sx * wide / 2) + n * (sy * thick / 2) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        o = ath_loft(vs, m)
        for f in o.data.polygons: f.use_smooth = False
        return o
    def slab(c, size, ax, m, bev=0.008):   # a block with chamfered edges along the axes ax
        import bmesh as _bm
        bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object
        for v in o.data.vertices: v.co = c + ax[0] * (v.co.x * size[0]) + ax[1] * (v.co.y * size[1]) + ax[2] * (v.co.z * size[2])
        o.data.update(); bm = _bm.new(); bm.from_mesh(o.data); _bm.ops.recalc_face_normals(bm, faces=bm.faces)
        _bm.ops.bevel(bm, geom=list(bm.edges), offset=bev, segments=1, affect='EDGES'); bm.to_mesh(o.data); bm.free(); return add(o, m)
    def at_ring(rows, z):   # a body of rows (z, half width, half depth, middle's y) at a height
        rows = sorted(rows, reverse=True); z = min(rows[0][0], max(rows[-1][0], z))
        for a, b in zip(rows, rows[1:]):
            if z >= b[0]: t = (a[0] - z) / (a[0] - b[0]); return [a[k] + (b[k] - a[k]) * t for k in range(1, len(a))]
    def round_(rows, q, z, out=0.0): rx, ry, cy = at_ring(rows, z)[:3]; return V_((sn_(q) * (rx + out), cy - cs(q) * (ry + out), z))

    def open_(grid, m, folds=None, back=False):   # one side of a cloth: rows of points, facing out from the upright axis (back: facing in)
        R_, C_ = len(grid), len(grid[0]); fs = [(j * C_ + i, j * C_ + i + 1, (j + 1) * C_ + i + 1, (j + 1) * C_ + i) for j in range(R_ - 1) for i in range(C_ - 1)]
        me = bpy.data.meshes.new("cl"); me.from_pydata([tuple(p) for r in grid for p in r], [], fs); me.update()
        if (sum(f.normal.dot(V_((f.center.x, f.center.y, 0))) for f in me.polygons) < 0) != back: me.flip_normals()
        for f in me.polygons: f.use_smooth = True
        o = bpy.data.objects.new("cl", me); scn.collection.objects.link(o); return fold(add(o, m), folds or [0.0] * (R_ * C_))
    def by_ring(o, n, names):   # a loft's rings, a bone each
        at = o.data.attributes.new("bone", 'FLOAT', 'POINT')
        for i, b in enumerate(names):
            if b not in RIG_BONES: RIG_BONES.append(b)
            for k in range(n): at.data[i * n + k].value = RIG_BONES.index(b) + 1
        return o
    def smooth_(t): t = max(0.0, min(1.0, t)); return t * t * (3 - 2 * t)

    # ================ the legs (in Body: the page hangs small loose pieces elsewhere with the cloth) ================
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        hp, kn, an = LEG[s]; f = V_((0.22 * x if s == "L" else -0.42, -1, 0)).normalized(); tr = f.cross(Z).normalized(); T, S = (kn - hp).length, (an - kn).length
        ride(ath_turned(hp - Z * 0.02, kn, [(0.0, 0.085), (0.10, 0.098), (0.24, 0.088), (T - 0.02, 0.066)], "wdark", f, 10), f"upperleg.{s}")
        if s == "L":   # in armour: a thigh plate, a keeled greave of three lames, the skull at the knee
            ride(ath_turned(hp, kn, [(0.150, 0.088), (0.155, 0.108), (0.21, 0.106), (0.31, 0.092), (0.33, 0.098), (0.345, 0.080)], "wgrey", f, 12, keel=0.14), "upperleg.L")
            ride(ath_turned(kn, an, [(0.0, 0.055), (0.015, 0.078), (0.10, 0.090), (0.22, 0.080), (0.225, 0.086), (0.34, 0.064), (0.345, 0.070), (S - 0.045, 0.060), (S - 0.01, 0.074), (S + 0.005, 0.055)], "wgrey", f, 12, keel=0.24), "lowerleg.L")
            for q in (45, -45): ride(tube([an + (kn - an) * t + (f * cs(rad_(q)) - tr * sn_(rad_(q))) * r for t, r in ((0.10, 0.066), (0.35, 0.076), (0.6, 0.090), (0.88, 0.094))], 0.0085, "wbrass", 5, 1), "lowerleg.L")
        else: ride(ath_turned(kn, an, [(0.0, 0.070), (0.10, 0.074), (0.24, 0.066), (S - 0.04, 0.056), (S, 0.062)], "wboot", f, 10), "lowerleg.R")
        g = V_((an.x, an.y, 0.0)); m = "wgrey" if s == "L" else "wboot"
        rows = [[g + f * y + tr * (w * math.copysign(abs(cs(q)) ** 0.7, cs(q))) + Z * (h * max(0.0, sn_(q)) ** 0.8) for q in (math.pi * i / 8 for i in range(9))] for y, w, h in
                ((-0.082, 0.034, 0.060), (-0.070, 0.050, 0.110), (0.0, 0.056, 0.128), (0.050, 0.058, 0.112), (0.052, 0.063, 0.118), (0.110, 0.064, 0.088), (0.112, 0.058, 0.080), (0.165, 0.057, 0.062), (0.167, 0.051, 0.055), (0.215, 0.034, 0.040), (0.250, 0.010, 0.018))]
        ride(ath_loft(rows, m), f"lowerleg.{s}")
        if s == "L":   # the knee: a shield-shaped cop, a brass rim, a skull on it
            KF = (f + Z * 0.10).normalized(); KU = (Z - KF * KF.z).normalized(); KC = kn + KF * 0.072 + Z * 0.010
            out = [(-0.066, 0.075), (0.0, 0.100), (0.066, 0.075), (0.080, 0.010), (0.052, -0.070), (0.0, -0.118), (-0.052, -0.070), (-0.080, 0.010)]
            def cop(k, d): return [KC + tr * (u * k) + KU * (v * k) + KF * (d - 0.055 * (u / 0.08) ** 2 * (1 if k > 0.3 else 0)) for u, v in out]
            ride(ath_loft([cop(0.8, -0.050), cop(1.0, -0.012), cop(1.0, 0.004), cop(0.80, 0.016), cop(0.25, 0.024)], "wgrey"), "upperleg.L+lowerleg.L")
            r_ = cop(1.0, 0.004); ride(tube(r_ + r_[:1], 0.0085, "wbrass", 5, 1), "upperleg.L+lowerleg.L")
            def sk(u, v, d): return KC + tr * u + KU * v + KF * d
            SK = sk(0, 0.022, 0.030)
            ride(ath_loft([[sk(a * cs(q) * w, 0.012 + 0.0, 0.0) + KU * (v_ + b * 0) + KF * (d_ * max(0.0, sn_(q)) + 0.012 - 0.0) for q in (math.pi * i / 6 for i in range(7))] for v_, a, w, d_, b in
                           ((0.064, 0.016, 1, 0.022, 0), (0.054, 0.036, 1, 0.044, 0), (0.026, 0.047, 1, 0.056, 0), (-0.004, 0.046, 1, 0.054, 0), (-0.022, 0.037, 1, 0.048, 0), (-0.036, 0.027, 1, 0.046, 0), (-0.062, 0.022, 1, 0.038, 0))], "wbone"), "upperleg.L+lowerleg.L")

    # ================ the coat: a skirt parted over the armoured leg, a buttoned breast ================
    module("Coat")
    CT = [(1.085, 0.176, 0.146, -0.004, 0), (1.020, 0.194, 0.164, -0.004, 1), (0.930, 0.216, 0.190, 0.000, 13), (0.780, 0.232, 0.214, 0.006, 25), (0.600, 0.258, 0.246, 0.014, 31), (0.400, 0.286, 0.278, 0.024, 33), (0.220, 0.314, 0.304, 0.034, 37), (0.105, 0.330, 0.322, 0.040, 39)]
    MID = 17; NT = 33   # (where the parting is: over the left leg)
    def coat(q, z, out=0.0, amp=1.0):
        rx, ry, cy, _ = at_ring(CT, z); d = max(0.0, (1.0 - z) / 0.9); w = sn_(q * 8 + 0.9 * sn_(q * 3)) * 0.028 * d * amp; return V_((sn_(q) * (rx + w + out), cy - cs(q) * (ry + w + out), z)), w / max(0.028 * d, 1e-6) * (0.9 if d > 0.08 else 0.0)
    grid, fo = [], []
    for j, (z, rx, ry, cy, gap) in enumerate(CT):
        row = []
        for i in range(NT):
            t = i / (NT - 1); q = rad_(MID + gap + (360 - 2 * gap) * t); e = math.exp(-(t / 0.06) ** 2) + math.exp(-((1 - t) / 0.06) ** 2); p, w = coat(q, z, 0.020 * e * (j / 7))
            if j == 7: p.z += 0.020 * _nz.noise(V_((i * 0.8, 3, 1)))
            row.append(p); fo.append(w * (1 - min(1, e)))
        grid.append(row)
    COAT = grid; bones(sheet(grid, fo, "wcoat", 0.014, "wcoatin"), lambda p: "pelvis" if p.z > 0.80 else (f"upperleg.{'L' if p.x > 0 else 'R'}" if p.z > 0.50 else f"lowerleg.{'L' if p.x > 0 else 'R'}"))
    module("Body")
    TR = [(1.040, 0.178, 0.150, -0.004), (1.110, 0.178, 0.148, -0.004), (1.200, 0.204, 0.164, -0.006), (1.310, 0.234, 0.176, -0.004), (1.400, 0.238, 0.158, 0.0), (1.455, 0.170, 0.115, 0.004), (1.500, 0.092, 0.086, 0.004), (1.540, 0.074, 0.076, 0.0)]
    ride(fold(ath_loft([[round_(TR, 2 * math.pi * i / 22, r[0]) for i in range(22)] for r in TR], "wcoat"), [0.0] * (22 * len(TR))), "chest")
    module("Chest")
    grid = [[round_(TR, rad_(-26 + 40 * i / 5), z, 0.010 + (0.006 if i in (0, 5) else 0)) for i in range(6)] for z in (1.40, 1.33, 1.25, 1.17, 1.09)]; ride(sheet(grid, [0.0] * 30, "wcoat", 0.012), "chest")   # the breast, buttoned over
    BUT = [round_(TR, rad_(q), z, 0.018) for z in (1.345, 1.285, 1.225, 1.165) for q in (-20, 8)] + [coat(rad_(MID - g_), z, 0.018)[0] for z, g_ in ((0.90, 17), (0.80, 25), (0.70, 30), (0.60, 34))]
    for i, p in enumerate(BUT):
        if i == 8: module("Coat")
        o = ath_turned(p, p + V_((p.x, p.y, 0)).normalized(), [(-0.012, 0.015), (0.004, 0.017), (0.010, 0.010), (0.012, 0.002)], "wbrass", Z, 5); ride(o, "chest" if i < 8 else f"upperleg.{'L' if p.x > 0 else 'R'}")

    # ================ the sash: the seat colour; a knot, two tails; a writ of judgement ================
    module("Hip"); rows, fo = [], []
    for k, (z, out) in enumerate(((1.128, 0.004), (1.122, 0.022), (1.098, 0.034), (1.078, 0.024), (1.054, 0.036), (1.034, 0.026), (1.010, 0.036), (0.990, 0.024), (0.984, 0.004))):
        rows.append([round_(CT if z < 1.05 else TR, 2 * math.pi * i / 24, z, out) + Z * (0.016 * sn_(2 * math.pi * i / 24)) for i in range(24)]); fo += [(-0.9 if k in (3, 5) else 0.7)] * 24
    ride(fold(ath_loft(rows, "accentcloth"), fo), "pelvis")
    qk = rad_(-24); kn_ = round_(CT, qk, 1.030, 0.052); kd = V_((sn_(qk), -cs(qk), 0)); ks = Z.cross(kd)
    ride(ath_turned(kn_ - Z * 0.040, kn_ + Z * 0.044, [(0.0, 0.020), (0.012, 0.040), (0.042, 0.046), (0.072, 0.038), (0.084, 0.018)], "accentcloth", kd, 9), "pelvis")
    TAILS = []
    module("Coat")
    for a0, a1, z1, w0, w1, lay in ((-26, -30, 0.36, 0.036, 0.070, 0.026), (-15, -10, 0.56, 0.032, 0.060, 0.042)):
        grid, fo = [], []
        for j in range(9):
            t = j / 8; z = 1.02 + (z1 - 1.02) * t; q0 = rad_(a0 + (a1 - a0) * t); row = []; far = max(coat(q0 + dq, z, 0.0)[0].xy.length - coat(q0 + dq, z, 0.0, 0.0)[0].xy.length for dq in (-0.12, 0, 0.12))
            for i in range(5):
                u = -1 + i / 2; r_ = 0.010 * sn_(u * 5.2 + j * 0.4) * min(1, t * 3); p = coat(q0, z, lay + max(far, 0) + r_, 0.0)[0]; p += V_((cs(q0), sn_(q0), 0)) * (u * (w0 + (w1 - w0) * t)); p.z -= (0.030 * (1 - abs(u)) if j == 8 else 0); row.append(p); fo.append(0.9 * sn_(u * 5.2 + j * 0.4))
            grid.append(row)
        TAILS.append(grid); bones(sheet(grid, fo, "accentcloth", 0.011), leg)
    WR = []   # the writ, at his left, behind the parting
    for j in range(7):
        z = 1.000 - 0.40 * j / 6; q0 = rad_(74 + 3 * j / 6); base = max(coat(q0 + dq, z, 0.022)[0].xy.length for dq in (-0.2, -0.1, 0, 0.1, 0.2)); c = V_((sn_(q0) * base, 0, 0)); c = coat(q0, z, 0.022)[0]; c = V_((c.x, c.y, 0)).normalized() * base + Z * z
        WR.append([c + V_((cs(q0), sn_(q0), 0)) * (0.050 * u) + V_((sn_(q0), -cs(q0), 0)) * (0.010 * sn_(j * 1.1) - 0.010 * u * u + (0.030 if j == 6 else 0)) for u in (-1, -0.33, 0.33, 1)])
    bones(sheet(WR, [0.0] * 28, "wwrit", 0.008), leg)
    c = (WR[4][1] + WR[4][2]) / 2; nw = V_((sn_(rad_(76)), -cs(rad_(76)), 0)); SEAL = c + nw * 0.004; bones(ath_turned(SEAL, SEAL + nw, [(-0.004, 0.030), (0.008, 0.031), (0.012, 0.020), (0.010, 0.004)], "wseal", Z, 9), leg)

    # ================ the arms ================
    HANDS = {}
    for s, x in (("L", 1), ("R", -1)):
        module("Body"); sh, el, fi = ARM[s]; d1, d2 = (el - sh).normalized(), (fi - el).normalized(); L1, L2 = (el - sh).length, (fi - el).length; P_, R_, B2 = [], [], []
        for t, r in ((-0.10, 0.050), (0.05, 0.080), (0.25, 0.088), (0.50, 0.082), (0.78, 0.076)): P_.append(sh + d1 * (L1 * t)); R_.append(r); B2.append(f"upperarm.{s}")
        P_.append(el - (d2 - d1) * 0.014); R_.append(0.074); B2.append(f"upperarm.{s}+lowerarm.{s}")
        for t, r in ((0.22, 0.070), (0.40, 0.068), (0.55, 0.070)): P_.append(el + d2 * (L2 * t)); R_.append(r); B2.append(f"lowerarm.{s}")
        rings, fo, n = [], [], 11
        for i, p in enumerate(P_):
            d = (P_[min(i + 1, len(P_) - 1)] - P_[max(i - 1, 0)]).normalized(); u = (V_((x, 0, 0.3)) - d * V_((x, 0, 0.3)).dot(d)).normalized(); w_ = d.cross(u)
            rings.append([p + (u * cs(2 * math.pi * k / n) + w_ * sn_(2 * math.pi * k / n)) * (R_[i] + 0.004 * (-1) ** k) for k in range(n)]); fo += [0.6 * (-1) ** i for k in range(n)]
        by_ring(fold(ath_loft(rings, "wcoat"), fo), n, B2)
        ride(ath_turned(el, fi, [(L2 * 0.36, 0.068), (L2 * 0.35, 0.092), (L2 * 0.42, 0.095), (L2 * 0.61, 0.086), (L2 * 0.62, 0.066)], "wcoat", Z, 12), f"lowerarm.{s}")   # the turned-back cuff, a brass cord round it
        module("Chest")   # (not in Body, where the page takes a loose piece by a fist for a thing held)
        ride(ath_turned(el, fi, [(L2 * 0.60, 0.050), (L2 * 0.60, 0.076), (L2 * 0.68, 0.070), (L2 * 0.82, 0.047), (L2 * 0.90, 0.040)], "wglove", Z, 11), f"lowerarm.{s}")
        # the fists: the right round an upright haft, the left on the sash
        g = V_((0, 0, 1.0)) if s == "R" else V_((0.55, 0.30, 0.78)).normalized(); f = (d2 - g * d2.dot(g)).normalized(); b = g.cross(f)
        if b.y > 0 or (s == "L" and b.x > 0): b = -b
        k_ = 1.18
        ride(slab(fi - f * 0.024, (0.052 * k_, 0.060 * k_, 0.092 * k_), (f, b, g), "wglove", 0.014), f"lowerarm.{s}")
        for i in range(4):
            c = fi + g * (0.036 - 0.0245 * i) * k_ * 0.95; ride(tube([c + (f * cs(a) + b * sn_(a)) * 0.034 for a in (rad_(q) for q in (140, 80, 20, -40, -95))], [0.0155, 0.0165, 0.0165, 0.0150, 0.012], "wglove", 5, 1), f"lowerarm.{s}")
        ride(tube([fi - f * 0.022 + g * 0.036 - b * 0.022, fi + g * 0.058 - b * 0.028 + f * 0.004, fi + g * 0.060 + f * 0.028 - b * 0.004], [0.019, 0.018, 0.013], "wglove", 5, 2), f"lowerarm.{s}")
        HANDS[s] = fi

    # ================ the great cloak and its lining ================
    module("Coat")
    CL = [(1.485, 0.160, 0.112, 0.020, 86), (1.430, 0.285, 0.156, 0.022, 90), (1.320, 0.358, 0.194, 0.026, 94), (1.170, 0.416, 0.232, 0.036, 97), (0.980, 0.462, 0.276, 0.042, 86), (0.720, 0.510, 0.334, 0.046, 71), (0.440, 0.556, 0.388, 0.046, 63), (0.210, 0.590, 0.430, 0.044, 60), (0.060, 0.612, 0.454, 0.042, 58)]; NC = 39
    grid, fo = [], []
    for j, (z, rx, ry, cy, gap) in enumerate(CL):
        row = []
        for i in range(NC):
            t = i / (NC - 1); q = rad_(gap + (360 - 2 * gap) * t); mid = 1 - 0.72 * math.exp(-((t - 0.5) / 0.13) ** 2); amp = 0.044 * (j / 8) ** 0.9 * mid; w = sn_(t * math.pi * 2 * 7.5 + 0.7 * sn_(t * 11)) * amp; e = math.exp(-(t / 0.045) ** 2) + math.exp(-((1 - t) / 0.045) ** 2)
            p = V_((sn_(q) * (rx + w + 0.030 * e * j / 8), cy - cs(q) * (ry + w), z)); p.z += (0.026 * _nz.noise(V_((i * 0.7, 9, 2))) if j == 8 else 0); row.append(p); fo.append(w / max(amp, 1e-6) * 0.9 * mid * min(1, j / 3))
        grid.append(row)
    CLOAK = grid
    def inner(g, th):
        R_, C_ = len(g), len(g[0]); r = []
        for j in range(R_):
            row = []
            for i in range(C_):
                n = (g[j][min(i + 1, C_ - 1)] - g[j][max(i - 1, 0)]).cross(g[min(j + 1, R_ - 1)][i] - g[max(j - 1, 0)][i]).normalized(); p = g[j][i]
                row.append(p - n * (th if n.dot(V_((p.x, p.y - 0.03, 0))) > 0 else -th))
            r.append(row)
        return r
    LIN = inner(grid, 0.013)
    def hung(p): return "chest" if p.z > 1.02 else ("pelvis" if p.z > 0.86 else leg(p))
    bones(open_(grid, "wcloak", fo), hung)
    for a, b_ in (([r[0] for r in grid], [r[0] for r in LIN]), ([r[-1] for r in grid], [r[-1] for r in LIN])):   # a corded edge down each side; the hem closed
        bones(tube([(p + q) / 2 for p, q in zip(a, b_)], 0.0125, "wbrass", 4, 1), hung)
    bones(open_([grid[-1], LIN[-1]], "wcloak"), hung)
    bones(open_(LIN, "accentcloth", [-0.6 * v for v in fo], back=True), hung)

    # ================ the shoulder cape: the seat colour ================
    MR = [(1.512, 0.122, 0.106, 0.012), (1.485, 0.215, 0.146, 0.018), (1.425, 0.320, 0.184, 0.024), (1.300, 0.392, 0.228, 0.034), (1.180, 0.428, 0.262, 0.042)]; GP = (62, 66, 76, 90, 98); NM = 37; grid, fo = [], []
    for j, (z, rx, ry, cy) in enumerate(MR):
        row = []
        for i in range(NM):
            t = i / (NM - 1); q = rad_(GP[j] + (360 - 2 * GP[j]) * t); amp = (0, 0.002, 0.007, 0.016, 0.022)[j]; w = sn_(t * math.pi * 2 * 8.5 + 0.6) * amp; back = max(0.0, -cs(q))
            row.append(V_((sn_(q) * (rx + w + 0.014), cy - cs(q) * (ry + w + 0.016), z - 0.050 * back * (j / 4) ** 2))); fo.append(w / max(amp, 1e-6) * 0.9 if amp else 0)
        grid.append(row)
    CAPE = grid; ride(sheet(grid, fo, "accentcloth", 0.012), "chest")
    module("Back"); ride(tube([p + V_((p.x, p.y, 0)).normalized() * 0.002 for p in grid[-1]], 0.0100, "wbrass", 3, 1), "chest")

    # ================ the pleated bands at his throat ================
    module("Chest")
    ride(ath_loft([[V_((sn_(q) * r, 0.0 - cs(q) * r * 1.02, z + 0.016 * -cs(q))) for q in (2 * math.pi * i / 18 for i in range(18))] for z, r in ((1.470, 0.090), (1.482, 0.128), (1.496, 0.108), (1.510, 0.130), (1.524, 0.108), (1.538, 0.126), (1.550, 0.092))], "wband"), "chest")
    for x in (1, -1):
        path = [V_((0.120 * x, 0.02, 1.494)), V_((0.128 * x, -0.070, 1.484)), V_((0.118 * x, -0.146, 1.430)), V_((0.098 * x, -0.194, 1.350)), V_((0.078 * x, -0.206, 1.265)), V_((0.064 * x, -0.200, 1.190))]; grid = []; N_ = 23
        for i in range(N_):
            t = i / (N_ - 1) * 5; k = min(4, int(t)); p = path[k].lerp(path[k + 1], t - k); d = (path[k + 1] - path[k]).normalized(); n = V_((p.x * 0.9, p.y - 0.02, 0.10 if t < 2 else 0)); n = (n - d * n.dot(d)).normalized() if t > 1.2 else (Z - d * d.z + V_((0, 0, 0.2))).normalized(); a = d.cross(n).normalized(); w = 0.037 + 0.004 * t
            z_ = 0.016 if i % 2 else -0.004; grid.append([p + a * (w * u) + n * (0.012 + z_ - 0.012 * u * u) for u in (-1, 0, 1)])
        ride(sheet(grid, [0.9 if (i // 3) % 2 else -0.9 for i in range(3 * N_)], "wband", 0.012), "chest")

    # ================ the pauldrons, in lames, each with a plaque ================
    module("Back"); PLQ = []
    for s, x in (("L", 1), ("R", -1)):
        c0 = V_((0.262 * x, 0.012, 1.428)); bone = f"chest+upperarm.{s}"
        def shell(a, th, k, lip=0.0): h = rad_(th); a_ = rad_(a); return c0 + V_((x * sn_(a_) * cs(h * 0.80) * (0.176 * k) + x * lip * cs(h) ** 2, sn_(h) * 0.178 * k ** 0.6, cs(a_) * cs(h * 0.62) * 0.122 * k - 0.35 * lip * cs(h) ** 2))
        for j, (a0, a1, k0, k1, th) in enumerate(((92, 128, 1.02, 1.20, 60), (68, 104, 1.06, 1.24, 66), (42, 80, 1.08, 1.27, 70), (-22, 56, 1.06, 1.30, 72))):   # the lowest first; each flares out over the one under it, to a point
            nr, nc = (5 if j == 3 else 3), 7; grid = []
            for r in range(nr):
                t = r / (nr - 1); grid.append([shell(a0 + (a1 - a0) * t, -th + 2 * th * i / (nc - 1), k0 + (k1 - k0) * t ** 2.2, 0.050 * t ** 3 * max(0.0, 1 - abs(i - 3) / 2.0)) for i in range(nc)])
            ride(sheet(grid, [0.0] * (nr * nc), "wiron", 0.013), bone if j < 3 else "chest+upperarm." + s); ride(tube(grid[-1], 0.0115, "wbrass", 4, 1), bone)
        grid = []   # the guard standing up beside the helm
        for t in (0, 0.5, 1.0): grid.append([c0 + V_((x * (-0.050 + 0.018 * t + 0.040 * (1 - cs(rad_(th)))), sn_(rad_(th)) * 0.150, 0.112 - 0.028 * (1 - cs(rad_(th))) * 2 + 0.105 * t * (cs(rad_(th)) ** 1.5))) for th in range(-68, 69, 17)])
        ride(sheet(grid, [0.0] * 27, "wiron", 0.014), "chest"); ride(tube(grid[-1], 0.0105, "wbrass", 5, 1), "chest")
        # the plaque, hung from the top plate's front edge
        n = V_((0.30 * x, -0.95, 0.10)).normalized(); up = (Z - n * n.z).normalized(); sd = up.cross(n); c = V_((0.258 * x, -0.214, 1.368)); PLQ.append((c, sd, up, n))
        out = [(-0.062, 0.098), (0.062, 0.098), (0.080, 0.076), (0.074, -0.040), (0.030, -0.098), (-0.030, -0.098), (-0.074, -0.040), (-0.080, 0.076)]
        def pq(k, d): return [c + sd * (u * k) + up * (v * k) + n * d for u, v in out]
        o = ath_loft([pq(0.98, -0.012), pq(1.0, 0.006), pq(0.86, 0.012)], "wplaque")
        for f_ in o.data.polygons: f_.use_smooth = False
        ride(o, "chest"); r_ = pq(1.0, 0.006); ride(tube(r_ + r_[:1], 0.0095, "wbrass", 4, 1), "chest")
        for u in (-0.042, 0.042): ride(ribbon([c + sd * u + up * 0.080 + n * 0.012, c + sd * u + up * 0.115 + n * 0.008, c + sd * u + up * 0.150 - n * 0.040], sd, 0.024, 0.008, "wleather"), "chest")

    # ================ the helm: a faceted iron spire, its face a keeled plate ================
    module("Helmet"); N8 = 8; tilt = rad_(9)   # (the crown raked back)
    def hp_(q, u, rx, rf, rb):   # on the helm: round it, up it; corners at the front, so a keel runs down it
        r = rx * abs(sn_(q)) + (rf if cs(q) > 0 else rb) * abs(cs(q)); x_, y_ = sn_(q), -cs(q); k = 1 / math.hypot(x_ / rx, y_ / (rf if cs(q) > 0 else rb)); up_ = max(0.0, u - 0.17); return V_((x_ * k, -0.012 + y_ * k + sn_(tilt) * up_, 1.545 + u - (1 - cs(tilt)) * up_))
    def tier(rows, m, n=N8, flat=True):
        o = ath_loft([[hp_(2 * math.pi * i / n, *r) for i in range(n)] for r in rows], m)
        if flat:
            for f_ in o.data.polygons: f_.use_smooth = False
        ride(o, "head"); return o
    HT = [(-0.020, 0.098, 0.122, 0.108), (0.050, 0.108, 0.140, 0.116), (0.130, 0.112, 0.142, 0.118), (0.190, 0.108, 0.132, 0.114)]
    tier([(-0.022, 0.080, 0.100, 0.090)] + HT + [(0.200, 0.080, 0.100, 0.090)], "wiron")
    tier([(0.178, 0.100, 0.122, 0.106), (0.176, 0.122, 0.148, 0.128), (0.212, 0.120, 0.146, 0.126), (0.214, 0.100, 0.120, 0.104)], "wbrass")   # the brow band
    A = (0.110, 0.134, 0.116)
    for k, (u0, u1, r0, r1) in enumerate(((0.200, 0.370, 1.00, 0.76), (0.345, 0.520, 0.90, 0.48), (0.495, 0.680, 0.62, 0.10))):   # three lames, each flared at its foot over the one below, its corners drawn down to points, a brass edge to it
        o = tier([(u0 + 0.012, *(a * r0 * 0.80 for a in A)), (u0, *(a * r0 for a in A)), (u0 + 0.022, *(a * r0 * 0.95 for a in A)), (u1, *(a * r1 for a in A))], "wiron")
        if k:
            ring = [hp_(2 * math.pi * i / 16, u0 + (-0.022 if i % 4 == 0 else 0.006), *(a * r0 * (1.05 if i % 4 == 0 else 1.03) for a in A)) for i in range(17)]; ride(tube(ring, 0.0095, "wbrass", 4, 1), "head")
    TP = hp_(0, 0.672, 0.002, 0.002, 0.002)   # three brass tongues of fire at its point
    for q, h, w in ((0, 0.165, 0.030), (90, 0.105, 0.024), (270, 0.105, 0.024)):
        o_ = V_((sn_(rad_(q)), -cs(rad_(q)), 0)) * (0.019 if q else 0.0); ride(ath_loft([[TP + Y * (sn_(tilt) * t * h) + Z * (t * h) + o_ * (1 + k_) + V_((cs(a_) * w * r_, sn_(a_) * w * r_, 0)) for a_ in (math.pi * 2 * i / 5 for i in range(5))] for t, r_, k_ in ((-0.10, 0.5, 0), (0.12, 1.0, 0.3), (0.35, 0.85, 1.0), (0.65, 0.45, 1.2), (1.0, 0.04, 0.4))], "wbrass"), "head")
    # the face: a plate over the front, cut by the slit, drawn to a point under the chin
    def face(q, u, out=0.0):
        rows = [(-r[0], *r[1:]) for r in HT]; rows = sorted(rows); v = -u
        a, b_ = next(((a, b_) for a, b_ in zip(rows, rows[1:]) if v <= b_[0]), (rows[-2], rows[-1])); t = max(-0.9, min(1.4, (v - a[0]) / (b_[0] - a[0]))); rx, rf, rb = (a[k] + (b_[k] - a[k]) * t for k in (1, 2, 3))
        n8 = math.pi / 4; q0 = math.floor(q / n8) * n8; t = (q - q0) / n8; p = hp_(q0, u, rx, rf, rb).lerp(hp_(q0 + n8, u, rx, rf, rb), t); d = V_((sn_(q), -cs(q), 0)); return p + d * out
    QS = (-74, -45, -22, 0, 22, 45, 74)
    ride(sheet([[face(rad_(q), 0.183 - 0.0002 * abs(q), 0.020 if u_ else 0.012) for q in QS] if u_ == 1 else [face(rad_(q), 0.134 + 0.0003 * abs(q), 0.018) for q in QS] for u_ in (1, 0)], [0.0] * 14, "wiron", 0.012), "head")   # the brow plate
    lows = [[face(rad_(q), u + 0.0003 * abs(q) * (k == 0), 0.018 + 0.012 * (k == 1) - 0.006 * (k == 3)) - Z * ((0.070 if k == 3 else 0.020 if k == 2 else 0) * max(0, 1 - abs(q) / 74) ** 1.2) - Y * (0.018 * (q == 0) * (k in (1, 2))) for q in QS] for k, u in enumerate((0.102, 0.072, 0.020, -0.022))]
    o = sheet(lows, [0.0] * 28, "wiron", 0.013); ride(o, "head")
    for f_ in o.data.polygons: f_.use_smooth = False
    ride(tube(lows[-1], 0.0085, "wbrass", 5, 1), "head")
    for u, k in ((0.133, 0.0003), (0.103, 0.0003)): ride(tube([face(rad_(q), u + k * abs(q), 0.020) for q in QS], 0.0052, "wbrass", 4, 1), "head")
    ride(sheet([[face(rad_(q), u, 0.004) for q in QS] for u in (0.146, 0.092)], [0.0] * 14, "wdark", 0.006), "head")   # the dark behind the slit
    ride(tube([hp_(0, u, a * 0.106, a * 0.130 + 0.006, 0.1) for u, a in ((0.214, 1.03), (0.27, 0.965), (0.335, 0.88))], [0.013, 0.012, 0.010], "wbrass", 5, 1), "head")   # the keel up its front
    HOLES = []

    # ================ the paint ================
    C = psx_palette(ink="0c0a0a", coat="35241b", coatd="1e140f", coatl="4a3326", coatin="1e1512", cloak="2b2a2e", cloakd="18171a", cloakl="37353c", ash="6e665e", iron="2c2e33", irond="17181b", ironl="43464d", bronze="38281a", bronzed="20160e", bronzel="4c3622", bare="8c9096", rust="5e3a22", brass="9a7630", brassd="5a4218", brassl="d6b45e",
                    band="8e846c", bandd="4c4434", bandl="b0a68c", glove="8f8670", gloved="554c3c", glovel="b2a890", bone="a2967a", boned="5e5440", bonel="c2b696", hide="4a301e", hided="2a1a10", hidel="6a4a30", boot="2a221c", bootd="181310", bootl="443830", mud="4a3626", red="4c1210", redd="2c0908", redl="641a16", writ="b0a37e", writd="6c5f42", writl="ccc09a", fire="b4561a", seal="6a1814", seald="3c0e0c", seall="8c2a20", dark="121013", darkd="0c0a0a", darkl="1e1b1e")
    def lit(c, n, ao, metal=False, p=None): return psx_lit(c, n, ao, metal, 0.0, p, C["mud"])
    def tone(k, n, ao, p, metal=False, hi=0.5, lo=-0.25): s_ = n.dot(PSX_LIGHT); return lit(C[k + "l"] if s_ > hi else (C[k] if s_ > lo else C[k + "d"]), n, ao, metal, p)
    def tongue(u, v, u0, v0, h, w, lean):   # a tongue of fire: round low down, drawn up in a curl to its tip
        t = (v - v0) / h
        return 0 <= t <= 1 and abs(u - u0 - lean * t * t - 0.055 * sn_(t * 6.2) * (1 if u0 >= 0 else -1)) < w * sn_(math.pi * t ** 0.50) * (1 - 0.30 * t)
    def device(u, v, ring=True):   # his device, in a square of -1 to 1: None, or its part
        r = math.hypot(u, v)
        if ring and 0.80 < r < 0.98 and not (v > 0.3 and abs(u) < 0.34): return "ring"
        if -0.70 < v < -0.54 and abs(u) < 0.40: return "bar"
        if tongue(u, v, 0, -0.46, 1.36, 0.21, 0.04) or tongue(u, v, -0.29, -0.40, 0.92, 0.155, -0.20) or tongue(u, v, 0.29, -0.40, 0.78, 0.155, 0.20): return "fire"
        return None
    def f_coat(p, n, ao):
        g = _nz.noise(p * V_((9, 9, 5)) + V_((2, 7, 1))) * 0.10
        for i, (el, fi) in enumerate((ARM["L"][1:], ARM["R"][1:])):
            d, t = segd(p, el, fi)
            if d < 0.11 and p.y < -0.10 and 0.37 < t < 0.43: return tone("brass", n, ao, p, True)
        if p.z < 0.150 + g: return lit(C["mud"].lerp(C["coatd"], 0.35), n, ao, p=p)
        if p.z < 0.95:
            e = min(min(segd(p, a[k], b_[k])[0] for a, b_ in zip(COAT, COAT[1:])) for k in (0, -1))
            if e < 0.024: return tone("brass", n, ao, p, True) if e > 0.010 else lit(C["coatd"], n, ao, p=p)
        if 1.09 < p.z < 1.46 and (abs(abs(p.x) - 0.150) < 0.005 or (p.y > 0 and abs(p.x) < 0.005)) and math.hypot(p.x, p.y) < 0.25: return C["ink"]   # its seams
        k = (0.42 + g - p.z) / 0.5; c = C["coatl"] if n.dot(PSX_LIGHT) > 0.45 else (C["coat"] if n.dot(PSX_LIGHT) > -0.2 else C["coatd"]); return lit(c.lerp(C["mud"], max(0.0, min(0.5, k))), n, ao, p=p)
    def f_cloak(p, n, ao):
        g = 0.030 * _nz.noise(p * V_((14, 14, 6))) + 0.018 * _nz.noise(p * 45)
        if p.z < 0.105 + g: return lit(C["ash"] if p.z > 0.080 + g else C["cloakd"], n, ao, p=p)   # singed: black, an edge of ash
        if p.y > 0.05:
            u, v = p.x / 0.250, (p.z - 0.715) / 0.250; k = device(u, v)
            if k: return lit(C["bonel"] if k != "fire" and n.dot(PSX_LIGHT) > 0.2 else (C["bone"] if k != "fire" else (C["brassl"] if v + 0.9 * abs(u) < -0.02 else C["fire"].lerp(C["brass"], 0.30))), n, max(ao, 0.8), p=p)
        if abs(p.z - 0.185) < 0.011: return tone("brass", n, ao, p)
        return tone("cloak", n, ao, p, hi=0.30)
    def iron(p, n, ao, k="iron"):
        if _nz.noise(p * V_((20, 20, 12))) > 0.46: return lit(C["rust"].lerp(C["iron"], 0.4), n, ao, p=p)
        if n.dot(PSX_LIGHT) > 0.80: return lit(C[k + "l"].lerp(C["bare"], 0.25), n, ao, p=p)
        return tone(k, n, ao, p, False, hi=0.45)
    def f_helm(p, n, ao):
        q = p - V_((0, 0, 1.545))
        if p.y < -0.10 and -0.03 < q.z < 0.085:   # rows of breathing holes beside the keel
            for r_, zz in enumerate((0.062, 0.038, 0.014)):
                for k in range(3 - (r_ == 2)):
                    if math.hypot(abs(p.x) - 0.026 - 0.021 * k, q.z - zz - 0.10 * abs(p.x) + 0.006) < 0.0068: return C["ink"]
        if q.z > 0.225:   # the spire's lames: rivets over each foot, its corners worn bright
            zz = next((q.z - u0 for u0 in (0.495, 0.345, 0.200) if q.z > u0 + 0.02), 0); w = 0.062 * (1 - (q.z - 0.2) / 0.62)
            if abs(zz - 0.045) < 0.0065 and n.y < 0.3 and min(abs(abs(p.x) - w * k) for k in (0.45, 1.25)) < 0.0065: return C["brassl"]
            if abs(zz - 0.045) < 0.0095 and n.y < 0.3 and min(abs(abs(p.x) - w * k) for k in (0.45, 1.25)) < 0.0095: return C["ink"]
        return iron(p, n, ao, "bronze" if q.z > 0.19 else "iron")
    def f_iron(p, n, ao): return f_helm(p, n, ao) if abs(p.x) < 0.17 and p.z > 1.44 and math.hypot(p.x, p.y) < 0.19 and (p.z > 1.56 or p.y < -0.05) else iron(p, n, ao)
    def f_plaque(p, n, ao):
        c, sd_, up, n_ = min(PLQ, key=lambda t: (t[0] - p).length); q = p - c; u, v = q.dot(sd_), q.dot(up)
        if n.dot(n_) > 0.5 and device(u / 0.068, (v + 0.004) / 0.082, False): return lit(C["bonel"], n, 1.0, p=p)
        return tone("red", n, max(ao, 0.75), p, hi=0.75)
    def f_bone(p, n, ao):
        q = p - KC; u, v = q.dot(KTR), q.dot(KU) - 0.012
        if math.hypot((abs(u) - 0.020) / 0.0135, (v - 0.004) / 0.0145) < 1: return C["ink"]
        if abs(u) < 0.007 - 0.3 * (v + 0.018) and -0.028 < v < -0.012: return C["ink"]
        if -0.060 < v < -0.034 and (abs(v + 0.046) < 0.0030 or abs((u * 95) % 1.0 - 0.5) > 0.40) and abs(u) < 0.022: return C["ink"]
        return tone("bone", n, max(ao, 0.7), p, hi=0.2)
    KTR = V_((0.22, -1, 0)).normalized().cross(Z).normalized()
    def f_writ(p, n, ao):
        z = p.z; row = (z * 42) % 1.0
        if 0.62 < z < 0.97 and row < 0.34 and _nz.noise(V_((p.y * 60, int(z * 42), 1))) > -0.25: return lit(C["writd"], n, ao, p=p)
        return tone("writ", n, ao, p, hi=0.3)
    def f_glove(p, n, ao): return lit(C["gloved"], n, ao, p=p) if _nz.noise(p * 34) > 0.52 else tone("glove", n, max(ao, 0.6), p, hi=0.3)
    FN = dict(wcoat=f_coat, wcoatin=(lambda p, n, ao: lit(C["coatin"], n, ao, p=p)), wcloak=f_cloak, wiron=f_iron, wgrey=iron, wbrass=(lambda p, n, ao: tone("brass", n, ao, p, True)), wband=(lambda p, n, ao: tone("band", n, max(ao, 0.55), p, hi=0.25)), wdark=(lambda p, n, ao: tone("dark", n, ao, p)),
              wleather=(lambda p, n, ao: tone("hide", n, ao, p)), wglove=f_glove, wplaque=f_plaque, wbone=f_bone, wboot=(lambda p, n, ao: tone("boot", n, ao, p)), wwrit=f_writ, wseal=(lambda p, n, ao: tone("seal", n, ao, p)))
    def paint(m, p, n, ao, tx, ty): return FN[m.split(".")[0]](p, n, ao)
    PAINT = paint


RAGDOLL.add("witchburner")
