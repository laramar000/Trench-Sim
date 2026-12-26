# The Observer, a mercenary of the Pilgrims and the Principality (32 mm, 2026-12-25). Run by make_figures.py in its own names, after
# figures_pilgrims_anti_tank_hunter.py (whose ath_mesh, ath_loft and ath_turned it uses).
#
# On the owner's references, cues only: a tall figure in rusted, riveted plate whose head is a wide iron instrument, one great lens in the middle of it;
# lamed hip plates over a long mail skirt, a long tattered cloak, a small oblong shield strapped on one upper arm, a thin rod up behind the shoulder.
# This project's own: the instrument is a rangefinder (a barrel tapering to an eyepiece at either end, a turret cap, breathing hoses to its collar), the rod
# stands on a listening set strapped to its back, and the shield's device is an open eye over three falling rays. Its medical kit hangs at the left hip.
# The seat colour is the cloak and the shield's field. Empty hands: the page gives it its barbed spear (weapons_observer.py, web/src/anim/loadout.ts).
# No man's body is in it: every part is laid over joints set here and names the bone it rides (web/src/anim/plated.ts).


def observer():
    global BODY_BUDGET, TEX_SIZES, PAINT, NECK, HIPS, HEAD_AXIS, JOINTS
    BODY_BUDGET = 9000; TEX_SIZES = {**{n_: 512 for n_ in ("Body", "Accent", "Helmet", "Chest", "Back", "Robe", "Hip")}, "density": 420}
    from mathutils import noise as _nz
    from mathutils.kdtree import KDTree
    V_ = Vector; Z = V_((0, 0, 1)); cs, sn, rad = math.cos, math.sin, math.radians
    for k_, c_ in dict(oplate="6b4330", omail="4a4d52", ohem="2c2620", obrass="8a6a30", oglass="a8d8e0", odark="26241f", oleather="4a301e", oboot="35261b", ocanvas="a08e64", olinen="cfc4a4", obone="b8ab88", osleeve="2c2a2a", orod="3a3632").items(): M[k_] = mat(k_, c_, 0.3, 18)
    M.setdefault("accent", mat("accent", "808080"))
    JOINTS = {}   # ---- the joints ----
    for s, x in (("L", 1), ("R", -1)):
        JOINTS.update({f"upperarm01.{s}": V_((0.235 * x, 0.0, 1.50)), f"lowerarm01.{s}": V_((0.345 * x, 0.025, 1.215)), f"wrist.{s}": V_((0.360 * x, -0.115, 0.985)),
                       f"upperleg01.{s}": V_((0.105 * x, 0.0, 0.97)), f"lowerleg01.{s}": V_((0.120 * x, -0.02 - 0.03 * x, 0.53)), f"foot.{s}": V_((0.130 * x, 0.02 - 0.05 * x, 0.09))})
    J = JOINTS; NECK = V_((0, 0.0, 1.585)); HIPS = V_((0, 0, 0.97)); HEAD_AXIS = Z.copy()
    RIG_PTS.update({k: v.copy() for k, v in J.items()}); RIG_PTS.update(neck=NECK.copy(), headtop=V_((0, -0.02, 1.90)), hips=HIPS.copy())
    RIV = []   # where rivets are painted
    # ---- shapes ----
    def bones(o, f):   # each point's own bone
        for b in {f(v.co) for v in o.data.vertices}:
            if b not in RIG_BONES: RIG_BONES.append(b)
        at = o.data.attributes.new("bone", 'FLOAT', 'POINT')
        for v, d in zip(o.data.vertices, at.data): d.value = RIG_BONES.index(f(v.co)) + 1
        return o
    def leg(p):
        s = "L" if p.x > 0 else "R"; k = "upperleg" if p.z > 0.53 else "lowerleg"
        return f"{k}.L+{k}.R" if abs(p.x) < 0.045 else f"{k}.{s}"
    def hung(p): return "chest" if p.z > 1.20 else ("chest+pelvis" if p.z > 1.08 else ("pelvis" if p.z > 0.94 else leg(p)))
    def fold(o, f):   # -1 the bottom of a fold, 1 its ridge: the paint darkens and lights it
        at = o.data.attributes.new("fold", 'FLOAT', 'POINT')
        for d, v in zip(at.data, f): d.value = v
        return o
    def sheet(grid, folds, m, thick, inner=None):   # rows of points, its thickness inward, one closed piece; inner: the lining's stuff
        R_, C_ = len(grid), len(grid[0]); P_ = [p for r in grid for p in r]; N_ = []
        for j in range(R_):
            for i in range(C_):
                n = (grid[j][min(i + 1, C_ - 1)] - grid[j][max(i - 1, 0)]).cross(grid[min(j + 1, R_ - 1)][i] - grid[max(j - 1, 0)][i]); N_.append(n.normalized() if n.length > 1e-9 else Z)
        if sum(n.dot(V_((p.x, p.y, 0))) for n, p in zip(N_, P_)) < 0: N_ = [-n for n in N_]
        k = len(P_); vs = P_ + [p - n * thick for p, n in zip(P_, N_)]; g = lambda j, i: j * C_ + i
        out = [(g(j, i), g(j, i + 1), g(j + 1, i + 1), g(j + 1, i)) for j in range(R_ - 1) for i in range(C_ - 1)]; inn = [tuple(q + k for q in reversed(f)) for f in out]
        rim = [g(0, i) for i in range(C_)] + [g(j, C_ - 1) for j in range(1, R_)] + [g(R_ - 1, i) for i in range(C_ - 2, -1, -1)] + [g(j, 0) for j in range(R_ - 2, 0, -1)]
        o = ath_mesh(vs, out + [(a, b, b + k, a + k) for a, b in zip(rim, rim[1:] + rim[:1])] + inn, m)
        if inner:
            o.data.materials.append(M[inner])
            for f in o.data.polygons:
                if min(f.vertices) >= k: f.material_index = 1
        return fold(o, list(folds) + [-0.35] * k)
    def tube(pts, r, m, sides=6, sm=3):   # one smooth pipe through points
        P_ = []
        for i in range(len(pts) - 1):
            p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
            for q in range(sm): t = q / sm; P_.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
        P_.append(pts[-1]); rings = []; u = None
        for i, p in enumerate(P_):
            d = (P_[min(i + 1, len(P_) - 1)] - P_[max(i - 1, 0)]).normalized(); u = d.orthogonal() if u is None else u - d * u.dot(d); u.normalize(); w = d.cross(u)
            rings.append([p + (u * cs(2 * math.pi * q / sides) + w * sn(2 * math.pi * q / sides)) * r for q in range(sides)])
        return ath_loft(rings, m)
    def ribbon(pts, across, wide, thick, m):   # a strap
        vs = []
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); a = (across - d * across.dot(d)).normalized(); n = a.cross(d)
            vs.append([p + a * (sx * wide / 2) + n * (sy * thick / 2) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        o = ath_loft(vs, m)
        for f in o.data.polygons: f.use_smooth = False
        return o
    def slab(c, size, ax, m, bev=0.008, taper=1.0):   # a block with chamfered edges along the axes ax
        import bmesh as _bm
        bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object
        for v in o.data.vertices:
            q = V_([v.co[i] * size[i] for i in range(3)])
            if q.z < 0: q.x *= taper; q.y *= taper
            v.co = c + ax[0] * q.x + ax[1] * q.y + ax[2] * q.z
        o.data.update(); bm = _bm.new(); bm.from_mesh(o.data); _bm.ops.recalc_face_normals(bm, faces=bm.faces)
        _bm.ops.bevel(bm, geom=list(bm.edges), offset=bev, segments=1, affect='EDGES'); bm.to_mesh(o.data); bm.free(); return add(o, m)
    def between(rows, z):   # a table of heights (falling), read at z
        z = max(rows[-1][0], min(rows[0][0], z))
        for a, b in zip(rows, rows[1:]):
            if b[0] <= z <= a[0]: t = (a[0] - z) / (a[0] - b[0]); return [u + (v - u) * t for u, v in zip(a, b)]

    # ================ the trunk: breast and back plate ================
    TR = [(1.575, 0.105, 0.105, 0.105, 0.0), (1.535, 0.165, 0.135, 0.130, 0.2), (1.46, 0.205, 0.172, 0.155, 0.6), (1.36, 0.214, 0.188, 0.165, 1.0), (1.24, 0.204, 0.180, 0.158, 1.0), (1.12, 0.178, 0.156, 0.140, 0.8), (1.06, 0.166, 0.142, 0.132, 0.4), (0.96, 0.182, 0.158, 0.150, 0.0)]
    def trunk(q, z, out=0.0):   # q: round from the front to its left
        _, rx, rf, rb, kl = between(TR, z); c = cs(q); return V_((sn(q) * (rx + out), -c * ((rf if c > 0 else rb) + out + 0.020 * kl * max(0.0, c) ** 6), z))
    module("Chest"); N = 20
    ride(ath_loft([[trunk(2 * math.pi * i / N, r[0]) for i in range(N)] for r in TR], "oplate"), "chest")
    # the gorget over it: a V before, a band round behind
    def vee(q): a = abs(math.degrees(q)); return 1.475 - 0.105 * max(0.0, 1 - a / 62)
    grid = []; qs = [rad(a) for a in range(-105, 106, 15)]
    for t, o_ in ((0.0, 0.014), (0.35, 0.020), (0.9, 0.020), (1.0, 0.026)): grid.append([trunk(q, 1.585 + (vee(q) - 1.585) * t, o_) for q in qs])
    ride(sheet(grid, [0.0] * len(qs) * 3 + [0.8] * len(qs), "oplate", 0.012), "chest")
    for q in qs[1:-1:2]: RIV.append(trunk(q, vee(q) + 0.030, 0.021))
    ride(ath_turned(V_((0, 0, 1.56)), V_((0, 0, 1.66)), [(0.0, 0.118), (0.0, 0.142), (0.040, 0.136), (0.050, 0.140), (0.060, 0.136), (0.060, 0.112)], "oplate", V_((0, -1, 0)), 16, caps=(False, False)), "chest")   # its standing collar
    # the plackart's upper edge, and the waist band
    grid = []
    for t, o_ in ((0.0, 0.016), (0.12, 0.012), (1.0, 0.010)): grid.append([trunk(q, (1.215 + 0.045 * max(0.0, cs(q)) ** 5) * (1 - t) + 1.045 * t, o_) for q in [rad(a) for a in range(-100, 101, 20)]])
    ride(sheet(grid, [0.9] * 11 + [0.0] * 22, "oplate", 0.010), "chest")
    for a in range(-80, 81, 32): RIV.append(trunk(rad(a), 1.185 + 0.045 * max(0.0, cs(rad(a))) ** 5, 0.013))
    module("Hip")
    ride(ath_loft([[trunk(2 * math.pi * i / N, z, o_) for i in range(N)] for z, o_ in ((1.065, -0.004), (1.062, 0.024), (1.010, 0.028), (1.006, 0.004))], "oleather", (False, False)), "pelvis")
    c = trunk(0.10, 1.036, 0.034); ride(slab(c, (0.070, 0.022, 0.066), (V_((1, 0, 0)), V_((0, 1, 0)), Z), "obrass", 0.008), "pelvis")

    # ================ the mail skirt, a ragged quilted one under it ================
    SK = [(1.02, 0.168, 0.146, 0.0), (0.90, 0.200, 0.180, 0.003), (0.72, 0.226, 0.208, 0.008), (0.52, 0.252, 0.236, 0.013), (0.36, 0.272, 0.258, 0.018), (0.265, 0.284, 0.270, 0.021)]
    def skirt(q, z, out=0.0, dp=1.0): _, rx, ry, d = between(SK, z); w = sn(q * 9 + 1.2 * (1 - z)) * d * dp; return V_((sn(q) * (rx + w + out), -cs(q) * (ry + w + out), z)), w / max(d, 1e-6)
    module("Robe"); NR = 54; rings, fo = [], []
    for j, (z, *_r) in enumerate(SK):
        r_ = []
        for i in range(NR): q = 2 * math.pi * i / NR; p, w = skirt(q, z); r_.append(p + Z * ((0.030 * _nz.noise(V_((sn(q) * 5, cs(q) * 5, 3)))) if j == len(SK) - 1 else 0)); fo.append(w * 0.9 if j else 0)
        rings.append(r_)
    rings.append([V_((p.x * 0.93, p.y * 0.93, p.z + 0.012)) for p in rings[-1]]); fo += [-1.0] * NR
    bones(fold(ath_loft(rings, "omail", (True, False)), fo), leg)
    rings, fo = [], []
    for j, (z, k) in enumerate(((0.42, 0.90), (0.29, 0.925), (0.165, 0.95))):
        r_ = []
        for i in range(NR):
            q = 2 * math.pi * i / NR; p, w = skirt(q, max(z, 0.265)); tooth = 0.0 if j < 2 else 0.075 * abs(_nz.noise(V_((i * 0.9, 4, 1)))) + (0.028 if i % 2 else 0)
            r_.append(V_((p.x * k, p.y * k, z + tooth))); fo.append(w * 0.8 if i % 2 else w * 0.8 - 0.2)
        rings.append(r_)
    rings.append([V_((p.x * 0.95, p.y * 0.95, p.z + 0.006)) for p in rings[-1]]); fo += [-1.0] * NR
    rings.append([V_((p.x * 0.86, p.y * 0.86, 0.44)) for p in rings[0]]); fo += [-1.0] * NR
    bones(fold(ath_loft(rings, "ohem", (False, True)), fo), leg)
    # ================ the hip plates: lames, each over the one below ================
    module("Hip")
    def lames(mid, half, n, z0, tall, side, out=0.018):
        for j in range(n):
            zt, zb = z0 - tall * j, z0 - tall * (j + 1) - 0.022; o_ = out + 0.018 + 0.004 * (n - j); K = 7; h = half * (1 + 0.05 * j); grid = []
            for t, e in ((0.0, -0.008), (0.55, 0.004), (0.88, 0.009), (1.0, 0.016)):
                row = []
                for i in range(K):
                    u = i / (K - 1) * 2 - 1; z = zt + (zb - zt) * t - 0.014 * (1 - u * u) * t; p, _ = skirt(rad(mid + half * 0 + h * u), z, o_ + e, 0.0); row.append(p)
                grid.append(row)
            o = sheet(grid, [-0.7] * K + [0.0] * K + [0.2] * K + [1.0] * K, "oplate", 0.011); ride(o, "pelvis" if j < 2 else f"pelvis+upperleg.{side}" if j < 3 else f"upperleg.{side}")
            for u in (-0.80, 0.80): z = zt + (zb - zt) * 0.62; RIV.append(skirt(rad(mid + h * u), z, o_ + 0.006, 0.0)[0])
    lames(-50, 33, 5, 1.000, 0.083, "R"); lames(56, 30, 3, 1.000, 0.083, "L")
    # ================ the medical kit, at the left hip over its plates ================
    q = rad(47); p, _ = skirt(q, 0.815, 0.088, 0.0); nrm = V_((sn(q), -cs(q), 0)); acr = Z.cross(nrm).normalized(); AX = (acr, nrm, Z)
    KC = p; ride(slab(KC, (0.185, 0.085, 0.165), AX, "ocanvas", 0.014), "pelvis+upperleg.L"); ride(slab(KC + nrm * 0.008 + Z * 0.048, (0.200, 0.092, 0.086), AX, "ocanvas", 0.012), "pelvis+upperleg.L")   # the bag and its flap
    ride(slab(KC + nrm * 0.056 - Z * 0.004, (0.036, 0.014, 0.050), AX, "obrass", 0.005), "pelvis+upperleg.L")
    a, b = KC + Z * 0.122 - acr * 0.082, KC + Z * 0.122 + acr * 0.082; ride(ath_turned(a, b, [(0.0, 0.020), (0.0, 0.037), (0.164, 0.037), (0.164, 0.020)], "olinen", Z, 9), "pelvis+upperleg.L")   # a roll of bandage on it
    for x in (-0.052, 0.052): ride(ribbon([KC + acr * x + nrm * 0.050 + Z * 0.080, KC + acr * x + nrm * 0.038 + Z * 0.140, KC + acr * x + Z * 0.164, KC + acr * x - nrm * 0.040 + Z * 0.190, trunk(q + x * 3.5, 1.035, 0.028)], acr, 0.022, 0.008, "oleather"), "pelvis")

    # ================ the arms ================
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"; U, F = (el - sh).length, (wr - el).length; d = (wr - el).normalized(); du = (el - sh).normalized(); O = V_((x, 0, 0.15)).normalized()
        FISTS[s] = (wr + d * 0.045, d)
        o = ath_turned(sh, wr if False else el, [(-0.02, 0.055), (0.05, 0.066), (0.12, 0.062), (0.20, 0.058), (U + 0.03, 0.050)], "osleeve", O, 10); ride(o, ua)
        ax = V_((x * 0.80, 0, 0.60)).normalized(); c = sh - ax * 0.010 + Z * 0.004   # the shoulder: a deep cop, two lames under it
        ride(ath_turned(c, c + ax, [(-0.050, 0.090), (-0.052, 0.112), (-0.036, 0.114), (-0.030, 0.108), (0.020, 0.100), (0.060, 0.072), (0.082, 0.036), (0.088, 0.008)], "oplate", V_((0, -1, 0)), 14, caps=(False, True)), ua)
        for t0, r in ((0.050, 0.094), (0.100, 0.086)): ride(ath_turned(sh, el, [(t0, r - 0.016), (t0, r - 0.006), (t0 + 0.062, r), (t0 + 0.070, r + 0.004), (t0 + 0.070, r - 0.016)], "oplate", O, 12, caps=(False, False)), ua)
        for a in (-60, 0, 60): k = V_((0, -1, 0)) * cs(rad(a)) + ax.cross(V_((0, -1, 0))) * sn(rad(a)); RIV.append(c + ax * -0.006 + k * 0.105)
        eo = (O * 0.75 - V_((0, -1, 0)) * 0.55).normalized(); c = el + eo * 0.018   # the elbow
        ride(ath_turned(c, c + eo, [(-0.045, 0.060), (-0.045, 0.074), (0.0, 0.074), (0.028, 0.050), (0.048, 0.008)], "oplate", d, 10, caps=(False, True)), f"{ua}+{la}"); RIV.append(c + eo * 0.03 + d * 0.045)
        ride(ath_turned(el, wr, [(0.02, 0.048), (0.035, 0.066), (0.050, 0.070), (0.070, 0.067), (F - 0.065, 0.050), (F - 0.060, 0.056), (F - 0.030, 0.066), (F - 0.022, 0.068), (F - 0.020, 0.045)], "oplate", O, 12, keel=0.10), la)
        for t in (0.085, F - 0.09): RIV.append(el + d * t + O * 0.066)
        # the fist: mitten plates over closed fingers
        back = (V_((x, 0.15, 0)) - d * V_((x, 0.15, 0)).dot(d)).normalized(); side = d.cross(back).normalized(); w = wr
        def ring(t, wide, deep, off=0.0): return [w + d * t + back * (off + deep * math.copysign(abs(cs(q)) ** 0.6, cs(q))) + side * (wide * math.copysign(abs(sn(q)) ** 0.6, sn(q))) for q in (2 * math.pi * i / 8 for i in range(8))]
        ride(ath_loft([ring(-0.03, 0.032, 0.028), ring(0.012, 0.042, 0.031), ring(0.058, 0.055, 0.037, 0.004), ring(0.090, 0.052, 0.031, 0.002)], "osleeve"), la)
        for i in range(4):
            c = w + side * ((i - 1.5) * 0.0275); kn = c + d * (0.096 - 0.004 * abs(i - 1.5)) + back * 0.018
            ride(tube([kn - d * 0.012, kn + d * 0.014 - back * 0.008, kn + d * 0.010 - back * 0.044, kn - d * 0.024 - back * 0.056], 0.0185, "oplate", 5, 1), la)
        fw = 1 if side.y < 0 else -1; th = w + d * 0.036 + side * (0.050 * fw); ride(tube([th - d * 0.01, th + d * 0.030 - back * 0.018, th + d * 0.052 - back * 0.046 - side * (0.012 * fw)], 0.0158, "oplate", 5, 1), la)
        ride(ath_loft([ring(-0.030, 0.044, 0.014, 0.030), ring(0.010, 0.054, 0.015, 0.034), ring(0.050, 0.062, 0.016, 0.040), ring(0.100, 0.062, 0.018, 0.030), ring(0.112, 0.052, 0.013, 0.022)], "oplate"), la)
        # ---- the legs and boots ----
        hp, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; ul, ll = f"upperleg.{s}", f"lowerleg.{s}"; S = (an - kn).length; T = (kn - hp).length; toe = V_((0.26 * x, -1, 0)).normalized()
        ride(ath_turned(hp, kn, [(0.0, 0.075), (0.10, 0.085), (T, 0.066), (T + 0.04, 0.050)], "osleeve", toe, 8), ul)
        ride(ath_turned(kn, an, [(-0.05, 0.040), (0.0, 0.066), (0.14, 0.078), (0.145, 0.086), (0.18, 0.086), (0.185, 0.077), (S * 0.75, 0.062), (S - 0.02, 0.056), (S + 0.03, 0.058)], "oboot", toe, 10), ll)
        g = V_((an.x, an.y, 0)); tr = toe.cross(Z)
        def sole(y, wd, h): return [g + toe * y + tr * (wd * math.copysign(abs(cs(q)) ** 0.7, cs(q))) + Z * (h * max(0.0, sn(q)) ** 0.8) for q in (math.pi * i / 6 for i in range(7))]
        ride(ath_loft([sole(*r) for r in ((-0.092, 0.036, 0.060), (-0.080, 0.052, 0.110), (0.0, 0.056, 0.140), (0.055, 0.058, 0.118), (0.110, 0.062, 0.088))], "oboot"), ll)
        ride(ath_loft([sole(*r) for r in ((0.095, 0.062, 0.090), (0.096, 0.069, 0.100), (0.165, 0.068, 0.082), (0.215, 0.050, 0.060), (0.238, 0.022, 0.030))], "oplate"), ll)   # an iron toe

    # ================ the shield on the right upper arm ================
    module("Accent")
    sh, el = J["upperarm01.R"], J["lowerarm01.R"]; du = (el - sh).normalized(); SN = V_((-0.86, -0.50, 0.12)).normalized(); SU = (-du - SN * (-du).dot(SN)).normalized(); SA = SU.cross(SN).normalized()
    SC = sh.lerp(el, 0.42) + SN * 0.132; SX = (SA, SN, SU); SW, SH = 0.275, 0.400
    ride(slab(SC, (SW, 0.022, SH), SX, "accent", 0.006), "upperarm.R")
    module("Body")
    c4 = [SC + SA * (a * SW / 2) + SU * (b * SH / 2) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    for a, b in zip(c4, c4[1:] + c4[:1]): e = (b - a).normalized(); m_ = (a + b) / 2; sd = e.cross(SN); ride(slab(m_, ((b - a).length + 0.026, 0.036, 0.026), (e, SN, sd), "oplate", 0.006), "upperarm.R")
    for a in c4: ride(ath_turned(a, a + SN, [(0.0, 0.020), (0.020, 0.020), (0.030, 0.010)], "obrass", SU, 7), "upperarm.R")
    ec = SC + SU * 0.070 + SN * 0.010   # its device: an open eye, three rays falling from it
    lid = [ec + SA * (0.092 * cs(q)) + SU * (0.050 * sn(q) * abs(sn(q)) ** 0.3) + SN * 0.006 for q in (2 * math.pi * i / 14 for i in range(15))]; ride(tube(lid, 0.0100, "obone", 5, 1), "upperarm.R")
    ride(ath_turned(ec, ec + SN, [(0.0, 0.028), (0.010, 0.028), (0.020, 0.014), (0.022, 0.004)], "obone", SU, 9), "upperarm.R")
    for u, l_ in ((-0.052, 0.115), (0.0, 0.165), (0.052, 0.115)):
        a = ec - SU * 0.072 + SA * u; b = a - SU * l_ + SA * (u * 0.25); ride(ath_turned(a, b, [(0.0, 0.004), (0.012, 0.0125), (l_ - 0.03, 0.0095), (l_, 0.002)], "obone", SN, 5), "upperarm.R")
    for t in (0.26, 0.60):   # strapped to the arm
        c = sh.lerp(el, t); ride(ath_turned(c - du * 0.016, c + du * 0.016, [(0.0, 0.088), (0.0, 0.103), (0.032, 0.103), (0.032, 0.088)], "oleather", V_((0, -1, 0)), 12, caps=(False, False)), "upperarm.R")
        ride(slab(c + SN * 0.104, (0.060, 0.044, 0.036), SX, "oleather", 0.006), "upperarm.R")

    # ================ the head: a rangefinder ================
    LENS = []; module("Helmet"); HC = V_((0, -0.035, 1.755)); NH = 14
    def hr(x, ry, rz, dz=0.0): return [HC + V_((x, -ry * math.copysign(abs(cs(q)) ** 0.86, cs(q)), dz + rz * math.copysign(abs(sn(q)) ** 0.86, sn(q)))) for q in (2 * math.pi * i / NH for i in range(NH))]
    half = [(0.000, 0.158, 0.118), (0.108, 0.152, 0.114), (0.108, 0.162, 0.123), (0.134, 0.157, 0.119), (0.134, 0.144, 0.108), (0.240, 0.082, 0.076), (0.240, 0.090, 0.084), (0.262, 0.088, 0.082), (0.262, 0.064, 0.062), (0.300, 0.060, 0.058), (0.300, 0.046, 0.044)]
    ath_loft([hr(-a, b, c) for a, b, c in half[:0:-1]] + [hr(a, b, c) for a, b, c in half], "oplate", (False, False))
    for x in (1, -1):   # the eyepieces at its ends
        c = HC + V_((0.286 * x, 0, 0)); ath_turned(c, c + V_((x, 0, 0)), [(-0.01, 0.050), (0.006, 0.046), (0.012, 0.022), (0.013, 0.004)], "oglass", Z, 12); LENS.append((c + V_((0.01 * x, 0, 0)), V_((x, 0, 0)), 0.047))
        for k in range(5): q = rad(-80 + 40 * k); RIV.append(HC + V_((0.121 * x, -0.160 * cs(q), 0.121 * sn(q))))
        for k in range(4): q = rad(-60 + 40 * k); RIV.append(HC + V_((0.251 * x, -0.088 * cs(q), 0.084 * sn(q))))
    ath_turned(HC + Z * 0.095, HC + Z * 0.20, [(0.0, 0.098), (0.018, 0.098), (0.024, 0.090), (0.036, 0.086), (0.040, 0.066), (0.052, 0.062), (0.062, 0.040), (0.064, 0.008)], "oplate", V_((0, -1, 0)), 14)   # the turret cap
    def eye(c, d, r, deep, n=12):
        LENS.append((c + d * deep * 0.8, d, r)); ath_turned(c - d * 0.03, c + d * deep, [(0.0, r * 1.45), (0.03, r * 1.45), (0.036, r * 1.32), (0.03 + deep * 0.75, r * 1.22), (0.03 + deep, r * 1.28), (0.03 + deep, r * 1.02), (0.03 + deep * 0.55, r * 0.98)], "obrass", Z, n, caps=(True, False))
        ath_turned(c, c + d, [(deep * 0.45, r * 1.03), (deep * 0.62, r * 0.90), (deep * 0.80, r * 0.52), (deep * 0.86, r * 0.06)], "oglass", Z, n)
    eye(HC + V_((0, -0.150, -0.004)), V_((0, -1, -0.10)).normalized(), 0.066, 0.058, 14)
    eye(HC + V_((0.172, -0.108, 0.030)), V_((0.34, -1, 0.12)).normalized(), 0.0235, 0.030, 9)
    eye(HC + V_((0.170, -0.112, -0.040)), V_((0.34, -1, -0.16)).normalized(), 0.0185, 0.026, 8)
    eye(HC + V_((-0.178, -0.106, 0.000)), V_((-0.34, -1, 0.0)).normalized(), 0.0270, 0.034, 10)
    ath_turned(V_((0, 0.0, 1.56)), V_((0, -0.01, 1.70)), [(0.0, 0.092), (0.02, 0.092), (0.03, 0.080), (0.045, 0.092), (0.06, 0.080), (0.075, 0.092), (0.09, 0.080), (0.14, 0.088)], "odark", V_((0, -1, 0)), 12)   # the bellows of its neck
    for x in (1, -1): tube([HC + V_((0.076 * x, -0.105, -0.085)), HC + V_((0.088 * x, -0.150, -0.130)), V_((0.082 * x, -0.150, 1.555)), V_((0.070 * x, -0.112, 1.525))], 0.0190, "odark", 7, 3)

    # ================ the cloak: the seat colour ================
    module("Accent")
    CR = [(1.615, 0.150, 0.150, 128, 128), (1.565, 0.195, 0.182, 126, 126), (1.48, 0.245, 0.208, 122, 122), (1.34, 0.300, 0.232, 114, 116), (1.18, 0.345, 0.256, 106, 110), (1.00, 0.385, 0.285, 96, 104), (0.78, 0.415, 0.318, 84, 97), (0.54, 0.440, 0.350, 75, 91), (0.32, 0.460, 0.378, 69, 87), (0.13, 0.475, 0.400, 65, 84)]; NC = 41; grid, fo = [], []
    for j, (z, rx, ry, gl, gr) in enumerate(CR):
        row = []; amp = 0.030 * min(1.0, j / 7)
        for i in range(NC):
            t = i / (NC - 1); q = rad(gl + (360 - gl - gr) * t); w = sn(t * math.pi * 2 * 6.0 + 0.9 * sn(t * 8) + 0.25 * j / 9) * amp; rag = 0.0
            if j == len(CR) - 1: rag = 0.20 * abs(_nz.noise(V_((i * 0.63, 9, 2)))) + (0.045 if i % 2 else 0.0)
            elif j == len(CR) - 2: rag = 0.05 * abs(_nz.noise(V_((i * 0.63, 9, 2))))
            row.append(V_((sn(q) * (rx + w), -cs(q) * (ry + w), z + rag))); fo.append(w / max(amp, 1e-6) if amp else 0.0)
        grid.append(row)
    CLOAK = bones(sheet(grid, fo, "accentcloth", 0.011, None), hung)
    # ================ the listening set on its back, its rod, its straps ================
    module("Back"); PX = (V_((1, 0, 0)), V_((0, 1, 0)), Z); PC = V_((0.055, 0.262, 1.385))
    slab(PC, (0.225, 0.090, 0.215), PX, "oplate", 0.012); slab(PC + Z * 0.112, (0.205, 0.075, 0.022), PX, "odark", 0.006)
    for x in (-0.062, 0.062): c = PC + V_((x, 0.042, 0.045)); ath_turned(c, c + V_((0, 1, 0)), [(0.0, 0.034), (0.012, 0.034), (0.018, 0.027), (0.018, 0.022)], "obrass", Z, 10); ath_turned(c, c + V_((0, 1, 0)), [(0.004, 0.028), (0.014, 0.020), (0.016, 0.003)], "oglass", Z, 9)
    for k in range(3): slab(PC + V_((0, 0.046, -0.028 - 0.026 * k)), (0.150, 0.014, 0.013), PX, "odark", 0.003)
    AT = PC + V_((0.075, 0.0, 0.115)); ath_turned(AT, V_((AT.x, AT.y + 0.02, 2.235)), [(0.0, 0.030), (0.030, 0.030), (0.034, 0.020), (0.050, 0.028), (0.066, 0.020), (0.082, 0.028), (0.098, 0.018), (0.130, 0.0135), (0.42, 0.0115), (0.425, 0.022), (0.445, 0.022), (0.450, 0.0100), (0.700, 0.0075), (0.705, 0.016), (0.722, 0.016), (0.730, 0.004)], "orod", V_((0, -1, 0)), 7)
    for x in (1, -1):   # two straps from it over the shoulders, inside the plates, buckled to the gorget
        pts = [V_((PC.x * 0.5 + 0.075 * x, 0.232, 1.480)), V_((0.095 * x, 0.196, 1.575)), V_((0.118 * x, 0.120, 1.624)), V_((0.142 * x, 0.030, 1.580)), V_((0.146 * x, -0.060, 1.562))] + [trunk(rad(a) * x, z, 0.032) for a, z in ((50, 1.530), (44, 1.480), (40, 1.430))]
        ribbon(pts, V_((1, 0, 0)), 0.040, 0.012, "oleather"); c = pts[-1]; n = V_((c.x, c.y, 0)).normalized(); a_ = Z.cross(n); slab(c + n * 0.004, (0.056, 0.022, 0.050), (a_, n, Z), "obrass", 0.006)

    # ================ the paint ================
    C = psx_palette(ink="0e0b09", plate="4a3426", plated="291c14", platel="664a33", rust="683818", rustd="3a2212", bare="958c80", mail="454a51", maild="1c1e22", maill="737a83", hem="383027", hemd="1c1713", heml="51463a",
                    brass="8c6a2e", brassd="4e3916", brassl="cfae62", glass="4f8c98", glassl="cfeef2", glassd="16323a", dark="26241f", darkd="131210", darkl="45423a", leather="4a301e", leatherd="28180e", leatherl="6e4b30",
                    boot="35261b", bootd="1b130d", bootl="50392a", canvas="98865c", canvasd="655738", canvasl="b8a678", linen="cbbf9e", linend="93876a", linenl="e6dcc0", bone="b8ab88", boned="7a6e52", bonel="ded2ae", sleeve="2e2c2d", sleeved="191819", sleevel="474446", mud="41321f")
    KD = KDTree(len(RIV))
    for i, q in enumerate(RIV): KD.insert(q, i)
    KD.balance()
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def tone(k, n, ao, p, metal=False, grime=0.0, hi=0.5, lo=-0.25): s_ = n.dot(PSX_LIGHT); return lit(C[k + "l"] if s_ > hi else (C[k] if s_ > lo else C[k + "d"]), n, ao, metal, grime, p)
    def muddy(p, top): return p.z < top and _nz.noise(p * V_((13, 13, 9)) + V_((2, 7, 1))) > 0.85 * p.z / top - 0.35
    def f_plate(p, n, ao):
        q, _, d = KD.find(p)
        if d < 0.0135: return C["bare"]   # a rivet, its shadow under it
        if d < 0.0230 and (p - q).z < -0.004: return C["ink"]
        if p.z < 0.2 and muddy(p, 0.16): return lit(C["mud"], n, ao, p=p)
        f = _nz.noise(V_((p.x * 17, p.y * 17, p.z * 8)))   # broad rust, run downward; bright where it is rubbed
        if f > 0.36: return lit(C["rust"], n, ao, p=p)
        if f < -0.46: return lit(C["rustd"], n, ao, p=p)
        if _nz.noise(p * 42) > 0.64: return lit(C["bare"].lerp(C["platel"], 0.4), n, ao, True, p=p)
        return tone("plate", n, ao, p, True, hi=0.55)
    def f_mail(p, n, ao):   # rows of rings, big enough to be seen from the table: each lit above, dark under
        q = math.atan2(p.x, -p.y); r = p.z / 0.050; j = math.floor(r); v = r - j; u = (q * 6.2 + 0.5 * (j % 2)) % 1.0 - 0.5; e = math.hypot(u * 0.95, (v - 0.55) * 0.85)
        if e > 0.44: return C["maild"]
        if e < 0.15: return lit(C["maild"], n, ao, p=p)
        if p.z < 0.60 and muddy(p, 0.60): return lit(C["mud"].lerp(C["mail"], 0.35), n, ao, p=p)
        return lit(C["maill"] if v > 0.62 else C["mail"], n, ao, True, p=p)
    def f_hem(p, n, ao): return lit(C["mud"], n, ao, p=p) if muddy(p, 0.45) else tone("hem", n, ao, p)
    def f_glass(p, n, ao):
        best = min(LENS, key=lambda l: (p - l[0]).length)
        if (p - best[0]).length > best[2] * 1.6: return (*(C["glassl"] if n.z > 0.25 else C["glass"]), 1)
        c, d, r = best; e = p - c; e = e - d * e.dot(d); u = e.x / r; v = e.z / r
        if abs(d.x) > 0.9: u = -e.y / r * (1 if d.x > 0 else -1)
        if math.hypot(u + 0.30, v - 0.34) < 0.25: return (*C["glassl"], 1)   # the sky in it, high on one side; a paler crescent low on the other
        l = math.hypot(u, v); return (*(C["glass"] if 0.50 < l < 0.80 and v - u < -0.15 else C["glassd"].lerp(C["glass"], 0.45 if l < 0.5 else 0.12)), 1)
    def f_canvas(p, n, ao):
        e = p - KC; u, z = e.dot(acr), e.z
        if n.dot(nrm) > 0.5 and (abs(z - 0.012) < 0.005 or abs(abs(u) - 0.088) < 0.004 and z > 0.01): return lit(C["canvasd"], n, ao, p=p)
        return tone("canvas", n, ao, p, grime=0.15)
    def f_linen(p, n, ao): u = (p - KC).dot(acr); return lit(C["linend"], n, ao, p=p) if (u * 34) % 1.0 < 0.22 else tone("linen", n, ao, p)
    def f_boot(p, n, ao): return lit(C["mud"], n, ao, p=p) if muddy(p, 0.30) else tone("boot", n, ao, p)
    def f_dark(p, n, ao): return lit(C["darkl"], n, ao, p=p) if (p.z * 34) % 1.0 < 0.30 else tone("dark", n, ao, p)
    def f_rod(p, n, ao): return tone("bone", n, ao, p) if p.z < 1.605 or abs(p.z - 1.934) < 0.012 else tone("dark", n, ao, p, True, hi=0.3)
    FN = dict(orod=f_rod, oplate=f_plate, omail=f_mail, ohem=f_hem, oglass=f_glass, ocanvas=f_canvas, olinen=f_linen, oboot=f_boot, odark=f_dark, obrass=lambda p, n, ao: lit(C["brassd"], n, ao, p=p) if _nz.noise(p * 46) > 0.5 else tone("brass", n, ao, p, True, hi=0.4),
              oleather=lambda p, n, ao: tone("leather", n, ao, p, grime=0.1), obone=lambda p, n, ao: tone("bone", n, ao, p), osleeve=lambda p, n, ao: tone("sleeve", n, ao, p))
    def paint(m, p, n, ao, tx, ty): return FN.get(m.split(".")[0], f_plate)(p, n, ao)
    PAINT = paint


RAGDOLL.add("observer")
