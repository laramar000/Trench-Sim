# The Ammunition Monk, a mercenary of the Pilgrims and the Principality (25 mm, 2026-12-25). Run by make_figures.py in its own names, after
# figures_pilgrims_anti_tank_hunter.py (whose ath_mesh, ath_loft, ath_turned and ath_rounds it uses).
#
# On the owner's references, cues only: a small, hooded monk in a long cloak and a pleated robe with a knotted rope belt, a breathing mask with round
# lenses, a brass collar, a heavy casket of ammunition clasped to his chest. This project's own: the round-snouted mask, the strapped olive casket with
# a belt of rounds running out under its lid, the great shell in a harness on his back, the shells hung from his rope.
# The seat colour is his hood and shoulder cape. He has no weapon in the lists, so none here. No man's body is in him: every part is laid over joints set here
# and names the bone it rides. His arms and the casket ride the chest whole, so his hands never leave it, whatever he does (web/src/anim/plated.ts).


def ammunition_monk():
    global BODY_BUDGET, TEX_SIZES, PAINT, NECK, HIPS, HEAD_AXIS, JOINTS
    BODY_BUDGET = 9000; TEX_SIZES = {n_: 768 for n_ in ("Body", "Accent", "Helmet", "Chest", "Back", "Robe", "Coat")}
    from mathutils import noise as _nz
    V_ = Vector; Z = V_((0, 0, 1)); cs, sn_, rad_ = math.cos, math.sin, math.radians
    FN = {}
    for k_, c_ in dict(mrobe="7d5f38", mrope="b29a68", mshell="9a7630", mleather="54361f", msleeve="34302e", mglove="3a2618", mbox="4c5638", miron="3e4044", mbrass="9a7630", mround="9a7630",
                       mmask="33353a", mhose="1c1d21", mlens="d09a40", mhem="9a7630", mcloak="343a46", mlining="50201a", mboot="2a221c").items(): M[k_] = mat(k_, c_, 0.3, 18)
    JOINTS = {}   # ---- the joints ----
    for s, x in (("L", 1), ("R", -1)):
        JOINTS.update({f"upperarm01.{s}": V_((0.165 * x, 0.0, 1.04)), f"lowerarm01.{s}": V_((0.262 * x, 0.005, 0.83)), f"wrist.{s}": V_((0.205 * x, -0.20, 0.825)),
                       f"upperleg01.{s}": V_((0.075 * x, 0.0, 0.68)), f"lowerleg01.{s}": V_((0.080 * x, -0.02, 0.37)), f"foot.{s}": V_((0.085 * x, 0.0, 0.06))})
    J = JOINTS; NECK = V_((0, 0.0, 1.10)); HIPS = V_((0, 0, 0.68)); HEAD_AXIS = Z.copy()
    RIG_PTS.update({k: v.copy() for k, v in J.items()}); RIG_PTS.update(neck=NECK.copy(), headtop=V_((0, -0.02, 1.38)), hips=HIPS.copy())
    # ---- shapes ----
    def bones(o, f):   # each point's own bone
        for b in {f(v.co) for v in o.data.vertices}:
            if b not in RIG_BONES: RIG_BONES.append(b)
        at = o.data.attributes.new("bone", 'FLOAT', 'POINT')
        for v, d in zip(o.data.vertices, at.data): d.value = RIG_BONES.index(f(v.co)) + 1
        return o
    def leg(p): s = "L" if p.x > 0 else "R"; return f"upperleg.{s}" if p.z > 0.37 else f"lowerleg.{s}"
    def hung(p): return "chest" if p.z > 0.90 else ("chest+pelvis" if p.z > 0.80 else ("pelvis" if p.z > 0.70 else leg(p)))
    def fold(o, f):   # how deep in a fold each point lies (-1 the bottom, 1 the ridge): the paint darkens and lights it
        at = o.data.attributes.new("fold", 'FLOAT', 'POINT')
        for d, v in zip(at.data, f): d.value = v
        return o
    def sheet(grid, folds, m, thick, inner=None):   # cloth: rows of points, its thickness inward, all one closed piece; inner: the lining's stuff
        R_, C_ = len(grid), len(grid[0]); P_ = [p for r in grid for p in r]; N_ = []
        for j in range(R_):
            for i in range(C_):
                a = grid[j][min(i + 1, C_ - 1)] - grid[j][max(i - 1, 0)]; b = grid[min(j + 1, R_ - 1)][i] - grid[max(j - 1, 0)][i]; n = a.cross(b)
                N_.append(n.normalized() if n.length > 1e-9 else Z)
        c = sum(P_, V_()) / len(P_)
        if sum(n.dot(V_((p.x - c.x, p.y - c.y, 0))) for n, p in zip(N_, P_)) < 0: N_ = [-n for n in N_]
        k = len(P_); vs = P_ + [p - n * thick for p, n in zip(P_, N_)]; g = lambda j, i: j * C_ + i
        out = [(g(j, i), g(j, i + 1), g(j + 1, i + 1), g(j + 1, i)) for j in range(R_ - 1) for i in range(C_ - 1)]; inn = [tuple(q + k for q in reversed(f)) for f in out]
        rim = [g(0, i) for i in range(C_)] + [g(j, C_ - 1) for j in range(1, R_)] + [g(R_ - 1, i) for i in range(C_ - 2, -1, -1)] + [g(j, 0) for j in range(R_ - 2, 0, -1)]
        edge = [(a, b, b + k, a + k) for a, b in zip(rim, rim[1:] + rim[:1])]
        o = ath_mesh(vs, out + edge + inn, m)
        if inner:   # (its own stuff: the faces whose points are all the inner ones)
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
    def ribbon(pts, across, wide, thick, m):   # a strap: along points, `across` its breadth at each
        vs = []
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); a = across[i] if isinstance(across, list) else across; a = (a - d * a.dot(d)).normalized(); n = a.cross(d)
            vs.append([p + a * (sx * wide / 2) + n * (sy * thick / 2) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        o = ath_loft(vs, m)
        for f in o.data.polygons: f.use_smooth = False
        return o
    def slab(c, size, ax, m, bev=0.008, taper=1.0):   # a block with chamfered edges along the axes ax; taper: how wide its foot is
        import bmesh as _bm
        bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object
        for v in o.data.vertices:
            q = V_([v.co[i] * size[i] for i in range(3)])
            if q.z < 0: q.x *= taper; q.y *= taper
            v.co = c + ax[0] * q.x + ax[1] * q.y + ax[2] * q.z
        o.data.update(); bm = _bm.new(); bm.from_mesh(o.data); _bm.ops.recalc_face_normals(bm, faces=bm.faces)
        _bm.ops.bevel(bm, geom=list(bm.edges), offset=bev, segments=1, affect='EDGES'); bm.to_mesh(o.data); bm.free(); return add(o, m)
    def shell(a, b, r, m, n=10):   # a great shell from its base to its point: rim, case, driving band, ogive
        L = (b - a).length
        return ath_turned(a, b, [(0.0, r * 0.8), (0.0, r * 1.10), (L * 0.035, r * 1.10), (L * 0.045, r * 0.92), (L * 0.065, r * 0.98), (L * 0.52, r * 0.96), (L * 0.56, r * 0.86), (L * 0.66, r * 0.86), (L * 0.80, r * 0.70), (L * 0.91, r * 0.42), (L * 0.92, r * 0.30), (L, r * 0.12)], m, V_((0, -1, 0.1)), n)

    # ================ the robe ================
    PL_ = 17; NR = PL_ * 4
    def swirl(z): return 0.22 * (0.72 - z)   # the pleats trail a little to one side
    ROWS = [(0.725, 0.158, 0.140, 0.004), (0.66, 0.178, 0.158, 0.010), (0.54, 0.196, 0.176, 0.015), (0.36, 0.218, 0.200, 0.019), (0.17, 0.243, 0.227, 0.023), (0.045, 0.264, 0.250, 0.026), (0.014, 0.262, 0.248, 0.026)]
    module("Robe"); rings, fo = [], []
    for z, rx, ry, dp in ROWS:
        r_ = []
        for i in range(NR):
            q = 2 * math.pi * i / NR; w = (1.0, 0.25, -1.0, 0.1)[i % 4]; big = 0.5 + 0.5 * sn_(q * 3 + 1.0); k = dp * w * (0.7 + 0.5 * big); a = q + swirl(z)
            r_.append(V_((sn_(a) * (rx + k), -cs(a) * (ry + k) , z + (0.010 * sn_(q * 5 + 2) if z < 0.03 else 0)))); fo.append(w * 0.9)
        rings.append(r_)
    rings.append([V_((p.x * 0.88, p.y * 0.88, 0.105)) for p in rings[-1]]); fo += [-1.0] * NR   # (hollow above his boots, so they never come through its floor)
    robe = fold(ath_loft(rings, "mrobe", (True, True)), fo); bones(robe, leg)
    # ---- the rope: twice round, a knot, two ends hanging, one long ----
    module("Chest")
    for dz, out, ph in ((0.0, 0.012, 0.0), (-0.030, 0.016, 0.7)):
        pts = [V_((sn_(q) * (0.166 + out), -cs(q) * (0.148 + out), 0.722 + dz - 0.012 * max(0.0, cs(q - 0.5)))) for q in (2 * math.pi * i / 22 for i in range(23))]; ride(tube(pts, 0.0155, "mrope", 6, 1), "pelvis")
    K = V_((0.098, -0.158, 0.690)); 
    for a, b in ((V_((-0.026, -0.006, 0.020)), V_((0.024, -0.008, -0.022))), (V_((-0.024, -0.010, -0.020)), V_((0.026, -0.006, 0.020)))): ride(tube([K + a, K + V_((0, -0.020, 0)), K + b], [0.017, 0.022, 0.017], "mrope", 6, 2), "pelvis")
    module("Robe")
    def front(x, z):   # just before the robe at a place
        rs = [r for r in ROWS]
        for (z0, x0, y0, d0), (z1, x1, y1, d1) in zip(rs, rs[1:]):
            if z <= z0 and z >= z1: t = (z0 - z) / (z0 - z1); X, Y, D = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, d0 + (d1 - d0) * t; q = math.asin(max(-1, min(1, x / X))); return V_((sn_(q) * (X + D), -cs(q) * (Y + D), z))
        return V_((x, -0.27, z))
    KNOTS = []
    for x0, x1, low, ks in ((0.104, 0.118, 0.175, (0.46, 0.33, 0.20)), (0.084, 0.066, 0.36, (0.38,))):
        n = 9; pts = []
        for i in range(n): t = i / (n - 1); z = 0.680 + (low - 0.680) * t; p = front(x0 + (x1 - x0) * t + 0.006 * sn_(t * 6), z); pts.append(p + V_((0, -0.012, 0)))
        o = tube(pts, 0.0125, "mrope", 6, 1); bones(o, leg)
        for kz in ks:
            p = min(pts, key=lambda q: abs(q.z - kz)); o = ath_turned(p + Z * 0.026, p - Z * 0.026, [(0.0, 0.012), (0.012, 0.024), (0.026, 0.026), (0.040, 0.023), (0.052, 0.012)], "mrope", V_((0, -1, 0)), 7); bones(o, leg); KNOTS.append(p)
        e = pts[-1]; o = ath_turned(e, e - Z * 0.050, [(0.0, 0.013), (0.012, 0.018), (0.046, 0.023), (0.050, 0.010)], "mrope", V_((0, -1, 0)), 7); bones(o, leg)
    # ---- two shells hung from the rope at his right ----
    for x, z, l_ in ((-0.092, 0.600, 0.200), (-0.152, 0.588, 0.185)):
        p = front(x, z); nrm = V_((p.x, p.y, 0)).normalized(); c = p + nrm * 0.026
        o = shell(c - Z * (l_ / 2), c + Z * (l_ / 2), 0.030, "mshell", 8); bones(o, lambda q: "upperleg.R")
        o = ath_turned(c - Z * 0.034, c + Z * 0.002, [(0.0, 0.031), (0.0, 0.036), (0.036, 0.036), (0.036, 0.029)], "mleather", V_((0, -1, 0)), 8); bones(o, lambda q: "upperleg.R")
        sd = Z.cross(nrm); o = ribbon([c + nrm * 0.032 - Z * 0.03, c + nrm * 0.034 + Z * 0.05, c + nrm * 0.012 + Z * 0.118], sd, 0.022, 0.007, "mleather"); bones(o, lambda q: "upperleg.R")
    # ================ the trunk, the arms ================
    module("Body")
    n = 24; rows = [(0.700, 0.150, 0.134, 0.0), (0.735, 0.168, 0.152, -0.002), (0.800, 0.188, 0.166, -0.006), (0.930, 0.192, 0.158, -0.002), (1.030, 0.180, 0.140, 0.0), (1.090, 0.120, 0.105, 0.0), (1.135, 0.080, 0.080, 0.0)]
    rings, fo = [], []
    for j, (z, rx, ry, y0) in enumerate(rows):
        w = [(1 if i % 2 else -1) * (0.006 if j < 3 else 0.003) for i in range(n)]; rings.append([V_((sn_(2 * math.pi * i / n) * (rx + w[i]), y0 - cs(2 * math.pi * i / n) * (ry + w[i]), z)) for i in range(n)]); fo += [70 * q for q in w]
    ride(fold(ath_loft(rings, "mrobe"), fo), "chest+pelvis")
    # ---- the casket (its own axes: along, back, up) ----
    al = rad_(-7); pt = rad_(9); A1 = V_((cs(al), 0, sn_(al))); A3 = (V_((-sn_(al), 0, cs(al))) * cs(pt) + V_((0, 1, 0)) * -sn_(pt)).normalized(); A2 = A3.cross(A1).normalized()
    CC = V_((0.0, -0.272, 0.880)); W, D, H = 0.330, 0.180, 0.150; AX = (A1, A2, A3)
    def Q(x, y, z): return CC + A1 * x + A2 * y + A3 * z
    GL = {}
    for s, x, up in (("L", 1, -0.022), ("R", -1, -0.040)):
        sh, el = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"]; tw = 0.965   # (the box's sides lean in)
        wr = Q(x * (W / 2 + 0.030), 0.075, up); J[f"wrist.{s}"] = wr.copy(); RIG_PTS[f"wrist.{s}"] = wr.copy()
        FISTS[s] = (Q(x * (W / 2 + 0.02), 0.0, up), -A2)
        # the sleeve: full, gathered at the elbow, open at a wide turned cuff
        mid = el + (wr - el) * 0.62; pts = [sh, sh.lerp(el, 0.5), el + V_((0.004 * x, 0.012, -0.004)), el.lerp(mid, 0.55), mid]; prof = [0.070, 0.074, 0.070, 0.066, 0.074]
        P_, R_ = [], []
        for i in range(4):
            for q in range(3): t = q / 3; P_.append(pts[i].lerp(pts[i + 1], t)); R_.append(prof[i] * (1 - t) + prof[i + 1] * t)
        P_.append(mid); R_.append(0.074); d1 = (wr - el).normalized(); rings, fo = [], []; u = V_((0, 0, 1))
        for i, p in enumerate(P_):
            d = (P_[min(i + 2, len(P_) - 1)] - P_[max(i - 2, 0)]).normalized(); u = (V_((x * 1.0, 0, 0.9)) - d * V_((x * 1.0, 0, 0.9)).dot(d)).normalized(); w_ = d.cross(u); rr = R_[i] * (1 + 0.05 * (-1) ** i)
            rings.append([p + (u * cs(2 * math.pi * k / 12) + w_ * sn_(2 * math.pi * k / 12)) * rr for k in range(12)]); fo += [0.5 * (-1) ** i + 0.25 * (-1) ** k for k in range(12)]
        rings.append([mid + (p - mid) * 0.70 - d1 * 0.03 for p in rings[-1]]); fo += [-1.0] * 12
        ride(fold(ath_loft(rings, "msleeve"), fo), "chest")
        # the gauntlet and the hand: the palm along the box's end, four thick fingers round its front, the thumb on its rib
        ride(ath_turned(el, wr, [((wr - el).length * 0.50, 0.040), ((wr - el).length * 0.50, 0.054), ((wr - el).length * 0.80, 0.043), ((wr - el).length + 0.004, 0.036), ((wr - el).length + 0.02, 0.030)], "mglove", Z, 10), "chest")
        xo = x * (W / 2 * tw + 0.018)
        ride(slab(Q(xo, 0.012, up), (0.036, 0.120, 0.098), AX, "mglove", 0.014), "chest")
        for i in range(4):
            z = up + 0.038 - 0.0265 * i; y0 = -D / 2 * tw
            ride(tube([Q(xo + 0.003 * x, y0 + 0.045, z), Q(xo + 0.002 * x, y0 - 0.006, z), Q(xo - 0.024 * x, y0 - 0.022, z - 0.001), Q(xo - (0.070 - 0.006 * abs(i - 1.3)) * x, y0 - 0.016, z - 0.003)], [0.0150, 0.0165, 0.0155, 0.0125], "mglove", 6, 2), "chest")
        ride(tube([Q(xo + 0.004 * x, 0.030, up + 0.036), Q(xo + 0.006 * x, -0.010, up + 0.062), Q(xo + 0.002 * x, -0.052, up + 0.070)], [0.018, 0.017, 0.013], "mglove", 6, 2), "chest")
    module("Chest")
    ride(slab(Q(0, 0, 0), (W, D, H), AX, "mbox", 0.007, 0.93), "chest"); LID = Q(0, 0, H / 2 + 0.019)
    ride(slab(LID, (W + 0.030, D + 0.030, 0.038), AX, "mbox", 0.010), "chest"); ride(slab(Q(0, 0, H / 2 + 0.043), (W - 0.03, D - 0.03, 0.018), AX, "mbox", 0.007), "chest")
    ride(slab(Q(0, 0, -H / 2 - 0.004), (W * 0.95 + 0.016, D * 0.95 + 0.016, 0.022), AX, "miron", 0.006), "chest")
    for x in (-0.066, 0.118):   # two iron straps with hasps
        ride(ribbon([Q(x, D / 2, H / 2 + 0.055), Q(x, -D / 2 - 0.012, H / 2 + 0.055), Q(x, -D / 2 - 0.022, H / 2 + 0.030), Q(x, -D / 2 - 0.020, H / 2 - 0.020)], A1, 0.026, 0.008, "miron"), "chest")
        ride(slab(Q(x, -D / 2 - 0.010, H / 2 - 0.022), (0.036, 0.020, 0.040), AX, "mbrass", 0.005), "chest")
    # ---- the belt of rounds that runs out from under the lid ----
    line = [Q(0.030, -D / 2 - 0.026 - 0.006 * sn_(i * 0.7), H / 2 - 0.004 - 0.0262 * i) for i in range(3)]
    p = line[-1].copy()
    for i in range(6): p = p + V_((0.0045 * (i + 1) * 0.6, -0.001 + 0.004 * (i > 3), -0.0262)); line.append(p.copy())
    ride(ribbon([q + V_((0, 0.012, 0)) for q in line], A1, 0.040, 0.006, "mleather"), "chest")
    ride(ath_rounds([(q, V_((1, 0, 0.06 * sn_(i * 2.1) - 0.12)) ) for i, q in enumerate(line)], 0.092, 0.0138, "mround"), "chest")
    # ---- a belt of rounds slung round his hips, over the rope's low side ----
    at = []
    for i in range(25):
        q = rad_(-118 + 236 * i / 24); sag = 0.052 * cs(q * 0.72 + 0.25); at.append((V_((sn_(q) * 0.203, -cs(q) * 0.186, 0.662 - sag * 0.5)), Z + V_((0.10 * sn_(q), -0.10 * cs(q), 0)) * -1))
    at = [a for a in at if not (-0.185 < a[0].x < 0.135 and a[0].y < -0.02)]   # (not where the casket's belt, the rope's knot and the hung shells are)
    ride(ath_rounds(at, 0.080, 0.0135, "mround"), "pelvis")
    # ================ the brass collar and its breast plate ================
    N_ = 15; prof = [(1.040, 0.128, 0.176), (1.050, 0.136, 0.190), (1.120, 0.126, 0.196), (1.134, 0.124, 0.194), (1.130, 0.114, 0.182)]; grid = []
    for z, rx, ry in prof: grid.append([V_((sn_(q) * rx, -cs(q) * ry, z + 0.022 * (1 - cs(q)) )) for q in (rad_(-100 + 200 * i / (N_ - 1)) for i in range(N_))])
    ride(sheet(grid, [0.0] * (len(prof) * N_), "mbrass", 0.010), "chest")
    ST = []
    for sx in (1,):
        vs = [[V_((u * w, y - 0.010 * (1 - u * u), z)) for u in (-1, -0.5, 0, 0.5, 1)] for z, y, w in ((1.060, -0.186, 0.062), (1.000, -0.176, 0.070), (0.930, -0.170, 0.074))]; ride(sheet(vs, [0.0] * 15, "mbrass", 0.012), "chest")
    # ================ the mask ================
    module("Helmet"); FC = V_((0, -0.035, 1.238))
    ath_loft([[FC + V_((sn_(q) * rx, y, cs(q) * rz - 0.010 * (cs(q) < 0))) for q in (2 * math.pi * i / 14 for i in range(14))] for y, rx, rz in ((0.10, 0.060, 0.070), (0.05, 0.098, 0.112), (-0.03, 0.096, 0.110), (-0.075, 0.084, 0.098), (-0.102, 0.056, 0.070), (-0.110, 0.022, 0.030))], "mmask")
    LENS = []
    for x in (1, -1):
        d = V_((0.36 * x, -1, 0.06)).normalized(); c = FC + V_((0.046 * x, -0.082, 0.026)); LENS.append((c, d))
        ath_turned(c - d * 0.012, c + d * 0.030, [(0.0, 0.040), (0.026, 0.038), (0.034, 0.034), (0.034, 0.027), (0.026, 0.026)], "mbrass", Z, 12, caps=(True, False)); ath_turned(c + d * 0.008, c + d * 0.024, [(0.0, 0.027), (0.006, 0.027), (0.013, 0.013)], "mlens", Z, 10)
    sd = V_((0, -1, -0.42)).normalized(); s0 = FC + V_((0, -0.080, -0.030)); SN = s0 + sd * 0.082
    ath_turned(s0, SN, [(0.0, 0.046), (0.022, 0.043), (0.026, 0.036), (0.034, 0.036), (0.036, 0.044), (0.078, 0.044), (0.082, 0.036)], "mmask", Z, 12)
    for x in (1, -1): tube([FC + V_((0.075 * x, -0.055, -0.045)), FC + V_((0.070 * x, -0.100, -0.060)), s0 + sd * 0.052 + V_((0.036 * x, 0, 0.0))], 0.0125, "mhose", 6, 3)
    # ================ hood and shoulder cape: the seat colour ================
    module("Accent")
    HR = [(1.085, 0.168, 0.150, 0.150, 0.000, 50), (1.150, 0.160, 0.176, 0.150, 0.000, 46), (1.215, 0.157, 0.196, 0.153, 0.002, 42), (1.280, 0.147, 0.203, 0.150, 0.006, 36), (1.335, 0.128, 0.200, 0.140, 0.012, 27), (1.385, 0.103, 0.186, 0.124, 0.020, 14), (1.420, 0.083, 0.160, 0.106, 0.028, 1.0), (1.475, 0.050, 0.096, 0.076, 0.044, 0.5), (1.530, 0.022, 0.040, 0.040, 0.066, 0.3), (1.556, 0.004, 0.006, 0.006, 0.080, 0.2)]
    NH = 25; grid, fo = [], []
    for j, (z, rx, rf, rb, cy, gap) in enumerate(HR):
        row = []
        for i in range(NH):
            q = rad_(gap + (360 - 2 * gap) * i / (NH - 1)); w = sn_(q * 6 + j * 0.55) * (1.0 if i not in (0, NH - 1) else 0.0) * (0.007 if j < 5 else 0.004 if j < 7 else 0.0); r_ = 1 + 0.0 * w
            f = rf if cs(q) > 0 else rb; ridge = 0.010 * math.exp(-((math.degrees(q) - 180) / 14) ** 2) * (j > 1)
            row.append(V_((sn_(q) * (rx + w), cy - cs(q) * (f + w + ridge), z - (0.030 * max(0.0, cs(q)) if 2 < j < 6 else 0.0)))); fo.append(w * 120)
        grid.append(row)
    HOOD = grid; ride(sheet(grid, fo, "accentcloth", 0.012, None), "head")
    module("Helmet")
    rim = [grid[j][0] for j in range(0, 7)] + [grid[j][NH - 1] for j in range(6, -1, -1)]; ride(tube(rim[:7], 0.0085, "mhem", 5, 2), "head"); ride(tube(rim[7:], 0.0085, "mhem", 5, 2), "head")
    module("Accent")
    MR = [(1.150, 0.120, 0.112, 30), (1.115, 0.186, 0.150, 33), (1.060, 0.258, 0.186, 37), (0.985, 0.312, 0.232, 42), (0.905, 0.345, 0.268, 47), (0.868, 0.352, 0.277, 49)]; NM = 41; grid, fo = [], []
    for j, (z, rx, ry, gap) in enumerate(MR):
        row = []
        for i in range(NM):
            t = i / (NM - 1); q = rad_(gap + (360 - 2 * gap) * t); amp = (0.0, 0.004, 0.009, 0.014, 0.018, 0.019)[j]; w = sn_(t * math.pi * 2 * 9.0 + 0.6 * sn_(t * 14)) * amp
            row.append(V_((sn_(q) * (rx + w), -cs(q) * (ry + w) + 0.012, z - 0.030 * abs(sn_(q)) * (j / 5) - 0.012 * max(0.0, -cs(q)) * (j / 5) + (0.008 * sn_(t * 50) if j == 5 else 0)))); fo.append(w / max(amp, 1e-6) * 0.9 if amp else 0.0)
        grid.append(row)
    CAPE_O = ride(sheet(grid, fo, "accentcloth", 0.011), "chest")
    module("Chest"); ends = [row[0] for row in grid] , [row[-1] for row in grid]
    for e in ends: ride(tube(e, 0.0085, "mhem", 5, 1), "chest")
    # ================ the cloak ================
    module("Coat")
    CR = [(1.050, 0.232, 0.166, 52), (0.930, 0.296, 0.212, 60), (0.820, 0.326, 0.242, 62), (0.660, 0.344, 0.268, 57), (0.460, 0.362, 0.296, 52), (0.240, 0.386, 0.324, 47), (0.085, 0.410, 0.348, 44), (0.045, 0.414, 0.352, 44)]; NC = 45; grid, fo = [], []
    for j, (z, rx, ry, gap) in enumerate(CR):
        row = []
        for i in range(NC):
            t = i / (NC - 1); q = rad_(gap + (360 - 2 * gap) * t); amp = (0.0, 0.003, 0.008, 0.014, 0.020, 0.025, 0.029, 0.030)[j]; w = sn_(t * math.pi * 2 * 7.0 + 0.8 * sn_(t * 9)) * amp; flare = 0.022 * (j / 7) * (math.exp(-(t / 0.05) ** 2) + math.exp(-((1 - t) / 0.05) ** 2))
            row.append(V_((sn_(q) * (rx + w + flare), -cs(q) * (ry + w + flare) + 0.012 + 0.03 * (j / 7) * max(0.0, -cs(q)), z + (0.010 * sn_(t * 40) if j > 5 else 0)))); fo.append(w / max(amp, 1e-6) * 0.9 if amp else 0.0)
        grid.append(row)
    CLOAK = grid; bones(sheet(grid, fo, "mcloak", 0.012, "mlining"), hung)
    # ================ the great shell on his back, in its harness ================
    module("Back"); ga, gb = V_((-0.135, 0.352, 0.560)), V_((0.115, 0.305, 1.010)); gd = (gb - ga).normalized(); GL_ = (gb - ga).length
    shell(ga, gb, 0.062, "mshell", 12)
    for t in (0.17, 0.44):
        c = ga + gd * (GL_ * t); ath_turned(c - gd * 0.016, c + gd * 0.016, [(0.0, 0.058), (0.0, 0.070), (0.032, 0.070), (0.032, 0.058)], "mleather", V_((0, 1, 0)), 12)
        b_ = c + V_((0, 0.068, 0)); b_ = c + (V_((0, 1, 0)) - gd * gd.y).normalized() * 0.070; sdv = gd.cross(V_((0, 1, 0))).normalized(); slab(b_, (0.034, 0.014, 0.040), (sdv, gd.cross(sdv), gd), "mbrass", 0.004)
    bpy.context.view_layer.update()
    for x in (1, -1):   # two straps from the shell over his shoulders, laid on the cape
        c = ga + gd * (GL_ * 0.44); pts = [c + V_((0.052 * x, -0.004, 0.0))]
        for z, x_ in ((0.862, 0.075), (0.905, 0.092), (0.950, 0.108)):   # up his back from the shell's upper band
            ok, at_, nr, _ = CAPE_O.ray_cast(V_((x_ * x - 0.02 * (1 - (z - 0.862) / 0.088), 0.7, z)), V_((0, -1, 0)))
            if ok: pts.append(at_ + V_((0, 0.009, 0)))
        for i in range(9):
            a = rad_(18 + 15.0 * i); d = V_((0, cs(a), sn_(a))); o_ = V_((x * (0.120 + 0.075 * i / 8), 0.0, 0.985)); ok, at_, nr, _ = CAPE_O.ray_cast(o_ + d * 0.6, -d)
            if ok and (at_ - o_).length < 0.32 and at_.z > pts[-1].z - (0.3 if i > 4 else 0): pts.append(at_ + d * 0.008)
        ribbon(pts, V_((1, 0, 0)), 0.034, 0.012, "mleather"); d = (pts[-1] - pts[-2]).normalized(); sd_ = (V_((1, 0, 0)) - d * d.x).normalized(); slab(pts[-1], (0.046, 0.020, 0.036), (sd_, d.cross(sd_), d), "mbrass", 0.005)   # its end buckled to the cape
    module("Body")
    for s, x in (("L", 1), ("R", -1)):   # the toes of his boots, under the hem
        g = V_((0.085 * x, -0.02, 0)); f = V_((0.20 * x, -1, 0)).normalized(); tr = f.cross(Z)
        rows = [[g + f * y + tr * (w * math.copysign(abs(cs(q)) ** 0.7, cs(q))) + Z * (h * max(0.0, sn_(q)) ** 0.8) for q in (math.pi * i / 6 for i in range(7))] for y, w, h in ((-0.07, 0.030, 0.05), (-0.05, 0.042, 0.09), (0.05, 0.046, 0.09), (0.12, 0.048, 0.066), (0.162, 0.044, 0.052), (0.185, 0.030, 0.036), (0.195, 0.013, 0.018))]
        ride(ath_loft(rows, "mboot"), f"lowerleg.{s}")

    # ================ the paint ================
    C = psx_palette(ink="0c0a0a", robe="70583a", robed="4a3823", robel="886c48", cloak="343a46", cloakd="20242c", cloakl="4c5464", lining="50201a", liningd="30120e", rope="b29a68", roped="6a5632", ropel="d2be8c",
                    sleeve="34302e", sleeved="1f1c1c", sleevel="4a4542", glove="3a2618", gloved="22160e", glovel="5a3e28", box="4c5638", boxd="333a26", boxl="66724a", iron="3e4044", irond="26272b", ironl="6c6e74", brass="9a7630", brassd="5e4418", brassl="d6b45e",
                    steel="4a4c50", mask="33353a", maskd="1c1d21", maskl="565a62", lens="b87c2c", lensl="f0c878", lensd="7a4c18", hide="54361f", hided="2f1d10", hidel="7a5432", mud="3e3024", white="b8ae92", rust="6a3a1c", lead="56585a", leadd="36383a", leadl="7c7e80")
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def tone(k, n, ao, p, metal=False, grime=0.0, hi=0.5, lo=-0.25): s_ = n.dot(PSX_LIGHT); return lit(C[k + "l"] if s_ > hi else (C[k] if s_ > lo else C[k + "d"]), n, ao, metal, grime, p)
    def cloth(k, p, n, ao, low=0.30):
        if p.z < low and _nz.noise(p * V_((13, 13, 7)) + V_((2, 7, 1))) > 0.25 + p.z * 1.6: return lit(C["mud"], n, ao, p=p)
        f = _nz.noise(p * V_((9, 9, 3))); c = C[k].lerp(C[k + "l"] if f > 0 else C[k + "d"], min(1.0, abs(f) * 0.9)) if k + "l" in C else C[k]
        return lit(c, n, ao, p=p)
    def f_robe(p, n, ao):
        if p.z < 0.030: return lit(C["robed"], n, ao, p=p)
        if 0.062 < p.z < 0.074: return lit(C["robed"], n, ao, p=p)
        return cloth("robe", p, n, ao)
    def f_cloak(p, n, ao):
        h = p.z - 0.050; e = min(segd(p, r0[k], r1[k])[0] for r0, r1 in zip(CLOAK, CLOAK[1:]) for k in (0, -1))
        if h < 0.012 or e < 0.012: return tone("brass", n, ao, p)
        if h < 0.017 or e < 0.017: return C["ink"]
        if 0.075 < h < 0.108: return tone("brass", n, ao, p) if 0.082 < h < 0.101 else C["cloakd"]   # a broad band above the hem
        return cloth("cloak", p, n, ao, 0.12)
    def f_rope(p, n, ao):
        q = math.atan2(p.x, -p.y); k = (q * 9 + p.z * 34) % 1.0 if p.z > 0.66 else (p.z * 42 + p.x * 26) % 1.0
        return lit(C["roped"], n, ao, p=p) if k < 0.26 else tone("rope", n, ao, p)
    def cas(p): q = p - CC; return q.dot(A1), q.dot(A2), q.dot(A3)
    def f_box(p, n, ao):
        x, y, z = cas(p); fr = n.dot(-A2) > 0.6; top = n.dot(A3) > 0.6; W2, D2 = W / 2, D / 2
        if _nz.noise(p * 46) > 0.66: return lit(C["rust"], n, ao, p=p)
        rub = _nz.noise(p * 38 + V_((4, 1, 3)))
        ed = min(W2 - abs(x), abs(abs(z) - H / 2) if fr and z < H / 2 else 9, D2 - abs(y) if top else 9)
        if ed < 0.007 and rub > -0.15: return lit(C["ironl"], n, ao, metal=True, p=p)
        if fr and z < H / 2 - 0.004:
            u, v = x + 0.112, z + 0.010   # a worn stencil: a round
            if rub < 0.5 and 0 < u < 0.075 and abs(v) < (0.021 if u < 0.045 else 0.021 * math.sqrt(max(0.0, 1 - ((u - 0.045) / 0.030) ** 2))) and not 0.007 < u < 0.013: return lit(C["white"], n, ao, p=p)
        if top and z > H / 2 + 0.03:
            if min(abs(abs(x) - W2 + 0.035), abs(abs(y) - D2 + 0.035)) < 0.004: return lit(C["boxd"], n, ao, p=p)
        return tone("box", n, ao, p, hi=0.6)
    def f_iron(p, n, ao): return lit(C["rust"], n, ao, p=p) if _nz.noise(p * 40) > 0.5 else tone("iron", n, ao, p, True)
    def f_brass(p, n, ao):
        if p.z > 1.00 and p.y < -0.05 and p.z < 1.18 and abs(p.x) < 0.142 and (p - FC).length > 0.105 or (0.94 < p.z < 1.06 and abs(p.x) < 0.08 and p.y > -0.21):   # collar and plate: a sunk field, studs along it
            if p.z > 1.045:
                q = math.degrees(math.atan2(p.x / 0.13, -p.y / 0.19)); zz = p.z - 0.022 * (1 - cs(rad_(q)))
                if abs(zz - 1.062) < 0.0035 or abs(zz - 1.110) < 0.0035: return C["ink"]
                if 1.0655 < zz < 1.1065:
                    u = (q / 17.0) % 1.0 - 0.5; r_ = math.hypot(u * 0.042, zz - 1.086)
                    return C["brassl"] if r_ < 0.009 else (C["ink"] if r_ < 0.0125 else lit(C["brassd"], n, ao, p=p))
            else:
                if abs(p.x) > 0.052 and abs(p.x) < 0.056: return C["ink"]
                if abs(p.x) < 0.052: r_ = abs(p.x) + abs((p.z * 24) % 1.0 - 0.5) / 24 * 1.6; return C["brassl"] if r_ < 0.012 else (C["ink"] if r_ < 0.017 else lit(C["brassd"], n, ao, p=p))
        return lit(C["brassd"], n, ao, p=p) if _nz.noise(p * 50) > 0.55 else tone("brass", n, ao, p, True)
    def f_lens(p, n, ao):
        c, d = min(LENS, key=lambda l: (p - l[0]).length); q = p - c; q = q - d * q.dot(d)
        if q.z > 0.004 and abs(q.x + 0.007) < 0.007: return (*C["lensl"], 1)
        return (*(C["lensd"] if q.length > 0.022 else C["lens"]), 1)
    def f_mask(p, n, ao):
        t = (p - s0).dot(sd); r_ = ((p - s0) - sd * t).length
        if t > 0.076 and r_ < 0.040:   # the filter's face: a ring of holes
            if r_ < 0.007: return C["ink"]
            a = math.atan2(p.x, (p - SN).dot(sd.cross(V_((1, 0, 0))))); return C["ink"] if 0.014 < r_ < 0.027 and (a / (2 * math.pi) * 8) % 1.0 < 0.5 else lit(C["ironl"], n, ao, p=p)
        if 0.036 < t < 0.08 and r_ < 0.05: return lit(C["maskd"], n, ao, p=p) if (t * 90) % 1.0 < 0.3 else tone("iron", n, ao, p, True)
        if t < 0.03 and abs(p.x) < 0.0045 and p.z > FC.z: return C["ink"]
        return tone("mask", n, ao, p, hi=0.45)
    def f_shell(p, n, ao):
        best = None
        if p.y > 0.2: t = (p - ga).dot(gd) / GL_
        else: t = (p.z - (0.500 if p.x > -0.122 else 0.4955)) / (0.200 if p.x > -0.122 else 0.185)
        if abs(t - 0.055) < 0.012: return C["ink"]
        if abs(t - 0.55) < 0.014: return C["ink"]
        if t > 0.915: return tone("brass", n, ao, p, True)
        if 0.60 < t < 0.655: return lit(C["rust"].lerp(C["lining"], 0.5), n, ao, p=p)
        if t > 0.55: return tone("lead", n, ao, p, True)
        return lit(C["brassd"], n, ao, p=p) if _nz.noise(p * 30) > 0.45 else tone("brass", n, ao, p, True, hi=0.62)
    def f_round(p, n, ao):
        best = None
        if p.y < -0.30 or p.z > 0.72: ax = p.x - min(line, key=lambda q: abs(q.z - p.z)).x; t = ax / 0.092
        else: t = (p.z - min(at, key=lambda a: (a[0].xy - p.xy).length)[0].z) / 0.080
        if t > 0.17: return tone("lead", n, ao, p, True)
        if t < -0.36: return lit(C["brassd"], n, ao, p=p)
        return tone("brass", n, ao, p, True, hi=0.35)
    def f_leather(p, n, ao): return lit(C["hided"], n, ao, p=p) if _nz.noise(p * 44) > 0.5 else tone("hide", n, ao, p)
    FN["mrobe"] = f_robe; FN["mrope"] = f_rope; FN["mshell"] = f_shell; FN["mleather"] = f_leather; FN["msleeve"] = (lambda p, n, ao: tone("sleeve", n, ao, p, hi=0.62))
    FN["mglove"] = (lambda p, n, ao: tone("glove", n, ao, p, hi=0.45)); FN["mbox"] = f_box; FN["miron"] = f_iron; FN["mbrass"] = f_brass; FN["mround"] = f_round; FN["mmask"] = f_mask; FN["mhose"] = (lambda p, n, ao: tone("mask", n, ao, p))
    FN["mlens"] = f_lens; FN["mhem"] = (lambda p, n, ao: tone("brass", n, ao, p)); FN["mcloak"] = f_cloak; FN["mlining"] = (lambda p, n, ao: lit(C["lining"] if _nz.noise(p * V_((12, 12, 3))) > -0.1 else C["liningd"], n, ao, p=p)); FN["mboot"] = (lambda p, n, ao: tone("sleeve", n, ao, p))
    def paint(m, p, n, ao, tx, ty): return FN[m.split(".")[0]](p, n, ao)
    PAINT = paint


RAGDOLL.add("ammunition-monk")
