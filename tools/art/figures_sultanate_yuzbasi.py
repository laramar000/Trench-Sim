# The Yuzbasi, the Sultanate's leader (32 mm, 2026-12-25). Run by make_figures.py in its own names, after figures_pilgrims_anti_tank_hunter.py
# (whose ath_mesh, ath_loft and ath_turned it uses).
#
# On the owner's references, cues only: a broad commander in a coat of scales to the shins, a pointed helm with a long plume and a beaked mask, crescent
# plates before his shoulders, rope cords, a sash with a curved dagger, a heavy shaggy pelt with its paws on, a round shield with a bite out of it on
# his back, curled boots, a familiar on his raised fist. This project's own: the familiar is an owl, feathers all over, collared in brass; dark lamed
# steel over a brass coat; the shield's rays. The seat colour is the sash and its tails, the cloak's cloth below the pelt, the sleeves and the plume.
# His hands are empty: the page arms him (web/src/anim/loadout.ts). The owl is there twice: "Familiar" on his fist, and "Perched", wings folded, on his
# shoulder for when that hand is wanted; the shield on his back is "Slung", gone when it is on his arm. The page shows what goes with each hold (`shows`).
# No man's body is in him: every part is laid over joints set here and names the bone it rides (web/src/anim/plated.ts).


def yuzbasi():
    global BODY_BUDGET, TEX_SIZES, PAINT, ACCENT_PAINT, NECK, HIPS, HEAD_AXIS, JOINTS
    BODY_BUDGET = 9000; TEX_SIZES = {**{n_: 512 for n_ in ("Body", "Accent", "Helmet", "Chest", "Robe", "Coat", "Hip", "Slung", "Familiar", "Perched")}, "density": 420}
    from mathutils import noise as _nz
    V_ = Vector; Z = V_((0, 0, 1)); FR = V_((0, -1, 0)); cs, sn, rad = math.cos, math.sin, math.radians
    for k_, c_ in dict(ybrass="9a7430", yscale="9a7430", ysteel="3c4048", ymail="33363c", ytrim="4a1f1c", yleather="4a2e1c", yglove="33241a", yrope="c8b684", ypelt="8a8072", ypaw="8a8072", yclaw="2a2420", yfield="24443e", ypale="a8adb2", ymask="2e3036",
                       yfeather="4a3526", ywing="3c2b20", ydisc="d8c8a4", yeye="f0a020", ybeak="2a2420", yunder="1c1816").items(): M[k_] = mat(k_, c_, 0.3, 18)
    ACCENT_PAINT = lambda p: 1.6 if p.z < 1.16 else 1.32 if abs(p.x) > 0.3 else 1.15   # (sash, sleeves and cloak lie in others' shade)
    M.setdefault("accent", mat("accent", "808080"))
    JOINTS = {}   # ---- the joints: a wide stance, the left fist raised ----
    JOINTS.update({"upperarm01.L": V_((0.300, 0.0, 1.500)), "lowerarm01.L": V_((0.520, -0.010, 1.320)), "wrist.L": V_((0.565, -0.190, 1.530)),
                   "upperarm01.R": V_((-0.300, 0.0, 1.500)), "lowerarm01.R": V_((-0.440, 0.030, 1.250)), "wrist.R": V_((-0.480, -0.160, 1.045)),
                   "upperleg01.L": V_((0.115, 0.0, 0.97)), "lowerleg01.L": V_((0.150, -0.060, 0.53)), "foot.L": V_((0.165, -0.050, 0.09)),
                   "upperleg01.R": V_((-0.115, 0.0, 0.97)), "lowerleg01.R": V_((-0.150, 0.000, 0.53)), "foot.R": V_((-0.170, 0.030, 0.09))})
    J = JOINTS; NECK = V_((0, 0.0, 1.600)); HIPS = V_((0, 0, 0.97)); HEAD_AXIS = Z.copy()
    RIG_PTS.update({k: v.copy() for k, v in J.items()}); RIG_PTS.update(neck=NECK.copy(), headtop=V_((0, -0.02, 1.97)), hips=HIPS.copy())
    # ---- shapes ----
    def bones(o, f):   # each point's own bone
        for b in {f(v.co) for v in o.data.vertices}:
            if b not in RIG_BONES: RIG_BONES.append(b)
        at = o.data.attributes.new("bone", 'FLOAT', 'POINT')
        for v, d in zip(o.data.vertices, at.data): d.value = RIG_BONES.index(f(v.co)) + 1
        return o
    def leg(p):
        s = "L" if p.x > 0 else "R"; k = "upperleg" if p.z > 0.53 else "lowerleg"
        return f"{k}.L+{k}.R" if abs(p.x) < 0.06 else f"{k}.{s}"
    def hung(p): return "chest" if p.z > 1.16 else ("chest+pelvis" if p.z > 1.04 else ("pelvis" if p.z > 0.90 else leg(p)))
    def fold(o, f):   # -1 the bottom of a fold, 1 its ridge: the paint darkens and lights it
        at = o.data.attributes.new("fold", 'FLOAT', 'POINT')
        for d, v in zip(at.data, f): d.value = v
        return o
    def skin(grid, folds, m, close=False, both=False):   # rows of points, one side; both: its back too (Classic graphics draw no backs)
        R_, C_ = len(grid), len(grid[0]); w = C_ if close else C_ - 1
        o = fold(ath_mesh([p for r in grid for p in r], [(j * C_ + i, j * C_ + (i + 1) % C_, (j + 1) * C_ + (i + 1) % C_, (j + 1) * C_ + i) for j in range(R_ - 1) for i in range(w)], m), folds)
        if sum(f.normal.dot(V_((f.center.x, f.center.y, 0))) * f.area for f in o.data.polygons) < 0: o.data.flip_normals()   # (outward: its light is baked by them)
        if both:
            import bmesh as _bm
            bm = _bm.new(); bm.from_mesh(o.data); new = _bm.ops.duplicate(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces))["geom"]
            back = [f for f in new if isinstance(f, _bm.types.BMFace)]; bm.normal_update(); _bm.ops.reverse_faces(bm, faces=back)
            bm.normal_update()
            for v in {v for f in back for v in f.verts}: v.co += v.normal * 0.0015
            bm.to_mesh(o.data); bm.free()
        return o
    def sheet(grid, folds, m, thick, inner=None):   # the same with its thickness inward, one closed piece
        R_, C_ = len(grid), len(grid[0]); P_ = [p for r in grid for p in r]; N_ = []
        for j in range(R_):
            for i in range(C_):
                n = (grid[j][min(i + 1, C_ - 1)] - grid[j][max(i - 1, 0)]).cross(grid[min(j + 1, R_ - 1)][i] - grid[max(j - 1, 0)][i]); N_.append(n.normalized() if n.length > 1e-9 else Z)
        c = sum(P_, V_()) / len(P_)
        if sum(n.dot(V_((p.x, p.y, 0))) for n, p in zip(N_, P_)) < 0: N_ = [-n for n in N_]
        k = len(P_); vs = P_ + [p - n * thick for p, n in zip(P_, N_)]; g = lambda j, i: j * C_ + i
        out = [(g(j, i), g(j, i + 1), g(j + 1, i + 1), g(j + 1, i)) for j in range(R_ - 1) for i in range(C_ - 1)]; inn = [tuple(q + k for q in reversed(f)) for f in out]
        rim = [g(0, i) for i in range(C_)] + [g(j, C_ - 1) for j in range(1, R_)] + [g(R_ - 1, i) for i in range(C_ - 2, -1, -1)] + [g(j, 0) for j in range(R_ - 2, 0, -1)]
        o = ath_mesh(vs, out + [(a, b, b + k, a + k) for a, b in zip(rim, rim[1:] + rim[:1])] + inn, m)
        return fold(o, list(folds) + [-0.35] * k)
    def tube(pts, r, m, sides=6, sm=3, flat=None):   # one smooth pipe through points; r a number or one for each; flat: (which way it is thin, how thin)
        rs = r if isinstance(r, (list, tuple)) else [r] * len(pts); P_, R_ = [], []
        for i in range(len(pts) - 1):
            p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
            for q in range(sm): t = q / sm; P_.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)); R_.append(rs[i] * (1 - t) + rs[i + 1] * t)
        P_.append(pts[-1]); R_.append(rs[-1]); rings = []; u = None
        for i, p in enumerate(P_):
            d = (P_[min(i + 1, len(P_) - 1)] - P_[max(i - 1, 0)]).normalized(); b = flat[0] if flat else (d.orthogonal() if u is None else u); u = (b - d * b.dot(d)).normalized(); w = d.cross(u); k = flat[1] if flat else 1
            rings.append([p + (u * (cs(2 * math.pi * q / sides) * k) + w * sn(2 * math.pi * q / sides)) * R_[i] for q in range(sides)])
        return ath_loft(rings, m)
    def ribbon(pts, across, wide, thick, m):   # a strap
        vs = []
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); a = across[i] if isinstance(across, list) else across; a = (a - d * a.dot(d)).normalized(); n = a.cross(d)
            vs.append([p + a * (sx * wide / 2) + n * (sy * thick / 2) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        o = ath_loft(vs, m)
        for f in o.data.polygons: f.use_smooth = False
        return o
    def slab(c, size, ax, m, bev=0.008):   # a block with chamfered edges along the axes ax
        import bmesh as _bm
        bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object
        for v in o.data.vertices: q = V_([v.co[i] * size[i] for i in range(3)]); v.co = c + ax[0] * q.x + ax[1] * q.y + ax[2] * q.z
        o.data.update(); bm = _bm.new(); bm.from_mesh(o.data); _bm.ops.recalc_face_normals(bm, faces=bm.faces)
        _bm.ops.bevel(bm, geom=list(bm.edges), offset=bev, segments=1, affect='EDGES'); bm.to_mesh(o.data); bm.free(); return add(o, m)
    def between(rows, z):   # a table of heights (falling), read at z
        z = max(rows[-1][0], min(rows[0][0], z))
        for a, b in zip(rows, rows[1:]):
            if b[0] <= z <= a[0]: t = (a[0] - z) / (a[0] - b[0]); return [u + (v - u) * t for u, v in zip(a, b)]

    # ================ the trunk: a dark breastplate, lames over the belly ================
    TR = [(1.60, 0.115, 0.110, 0.115), (1.555, 0.205, 0.160, 0.150), (1.46, 0.258, 0.205, 0.178), (1.34, 0.264, 0.226, 0.190), (1.20, 0.250, 0.226, 0.186), (1.08, 0.232, 0.208, 0.178), (0.98, 0.232, 0.205, 0.182)]
    def trunk(q, z, out=0.0): _, rx, rf, rb = between(TR, z); c = cs(q); return V_((sn(q) * (rx + out), -c * ((rf if c > 0 else rb) + out + 0.012 * max(0.0, c) ** 8), z))
    module("Chest"); N = 16; LAMES = (1.295, 1.235, 1.175, 1.115); prof = [(1.60, 0.0), (1.555, 0.0), (1.46, 0.0), (1.38, 0.0)]
    for z in LAMES: prof += [(z + 0.004, 0.012), (z - 0.004, -0.004)]
    prof += [(1.00, -0.004)]
    ride(ath_loft([[trunk(2 * math.pi * i / N, z, o_) for i in range(N)] for z, o_ in prof], "ysteel"), "chest")
    ride(ath_turned(V_((0, 0.004, 1.545)), V_((0, -0.004, 1.665)), [(0.0, 0.150), (0.0, 0.172), (0.030, 0.160), (0.085, 0.146), (0.105, 0.152), (0.116, 0.146), (0.116, 0.120)], "ybrass", FR, 12, caps=(False, False)), "chest")   # the gorget
    # the strap of the shield, over his right shoulder and across, under the cords
    pts, ac = [], []
    for i in range(10): t = i / 9; q = rad(-62 + 118 * t); z = 1.545 - 0.40 * t; pts.append(trunk(q, z, 0.012)); ac.append(V_((0.6, 0, 1)) if abs(t - 0.5) < 9 else Z)
    ride(ribbon(pts, ac, 0.050, 0.014, "yleather"), "chest"); c = pts[6]; ride(slab(c + (pts[6] - V_((0, 0, c.z))).normalized() * 0.008, (0.062, 0.020, 0.058), (V_((0.72, 0.10, -0.62)).normalized(), V_((-0.05, -1, 0)).normalized(), V_((0.62, 0, 0.75)).normalized()), "ybrass", 0.006), "chest")
    # ---- the cords: two swags from shoulder to shoulder, a tassel ----
    for low, out, r in ((0.060, 0.030, 0.0185), (0.135, 0.030, 0.0185)):
        pts = [trunk(rad(-66 + 132 * i / 10), 1.500 - low * (1 - (i / 5 - 1) ** 2) ** 0.8 - 0.01, out) for i in range(11)]; ride(tube(pts, r, "yrope", 5, 1), "chest")
    c = trunk(rad(-46), 1.415, 0.040); ride(tube([c + Z * 0.05, c, c - Z * 0.03], [0.018, 0.026, 0.020], "yrope", 7, 1), "chest"); ride(ath_turned(c - Z * 0.03, c - Z * 0.17 + V_((0, -0.012, 0)), [(0.0, 0.017), (0.020, 0.030), (0.120, 0.036), (0.140, 0.026)], "yrope", FR, 7), "chest")

    # ================ the coat of scales ================
    SK = [(1.03, 0.236, 0.206), (0.90, 0.262, 0.234), (0.70, 0.302, 0.276), (0.50, 0.336, 0.312), (0.34, 0.360, 0.336), (0.20, 0.374, 0.350)]
    def skirt(q, z, out=0.0): _, rx, ry = between(SK, z); w = 0.012 * sn(q * 5 + 0.6) * max(0.0, min(1.0, (1.0 - z) / 0.5)); return V_((sn(q) * (rx + w + out), -cs(q) * (ry + w + out), z))
    module("Robe"); NS = 16; TH = 0.134; TIERS = [1.045 - 0.110 * k for k in range(7)]   # each tier's top
    for k, zt in enumerate(TIERS):
        ph = 0.5 * (k % 2); C_ = NS * 4; rows, fo = [], []
        for j in (0, 2):
            r_ = []
            for i in range(C_):
                u = (i / 4) % 1.0; e = abs(2 * u - 1); q = 2 * math.pi * (i / 4 + ph) / NS   # e: 1 in the notch between two scales, 0 at a tip
                if j == 0: r_.append(skirt(q, zt, -0.004)); fo.append(-0.6)
                else: r_.append(skirt(q, zt - TH + 0.054 * e ** 1.6, 0.022 + 0.006 * (1 - e) - 0.010 * (e > 0.9))); fo.append(0.8 - 1.7 * (e > 0.9))
            rows.append(r_)
        bones(skin(rows, fo, "yscale", True), lambda p: "pelvis" if p.z > 0.92 else leg(p))
    NR = 20; hem = [[skirt(2 * math.pi * i / NR, z, o_) for i in range(NR)] for z, o_ in ((0.33, -0.004), (0.275, 0.006), (0.270, 0.016), (0.222, 0.020), (0.215, 0.008), (0.225, -0.030), (0.45, -0.09), (0.215, -0.004), (0.60, -0.012), (1.00, -0.012))]   # its hem and the dark within
    bones(fold(ath_loft(hem[:5], "ytrim", (False, False)), [0.0] * NR * 5), leg); bones(ath_loft(hem[4:7], "yunder", (False, True)), leg); bones(skin(hem[7:], [0.0] * NR * 3, "yunder", True), lambda p: "pelvis" if p.z > 0.92 else leg(p))   # (and dark behind the scales, when they part)
    for x in (-1, 1):   # the two edges it opens at
        pts = [skirt(rad(5.2 * x), z, 0.034) for z in (1.02, 0.90, 0.78, 0.66, 0.54, 0.42, 0.30, 0.225)]; bones(ribbon(pts, V_((1, 0, 0)), 0.052, 0.016, "ytrim"), lambda p: "pelvis" if p.z > 0.92 else leg(p))

    # ================ the sash, its knot and tails: the seat colour ================
    module("Accent"); rows, fo = [], []; NQ = 24
    for z, o_ in ((1.128, 0.004), (1.118, 0.026), (1.055, 0.040), (1.010, 0.034), (0.985, 0.022), (0.975, 0.004)):
        rows.append([trunk(2 * math.pi * i / NQ, z + 0.012 * sn(2 * math.pi * i / NQ * 2 + 1), o_ + 0.004 * (-1) ** i) for i in range(NQ)]); fo += [0.3 * (-1) ** (i + len(rows)) for i in range(NQ)]
    ride(fold(ath_loft(rows, "accentcloth", (False, False)), fo), "pelvis")
    K = trunk(rad(-38), 1.045, 0.058); ride(tube([K + Z * 0.050, K + V_((-0.012, -0.016, 0.0)), K - Z * 0.055], [0.030, 0.050, 0.030], "accentcloth", 8, 2), "pelvis")
    for q0, q1, zl, wd in ((-34, -27, 0.42, 0.115), (-43, -47, 0.55, 0.105)):
        grid, fo = [], []
        for j in range(7):
            t = j / 6; z = 1.02 + (zl - 1.02) * t; w = wd * (0.42 + 0.58 * min(1.0, t * 2.2)); row = []
            for i in range(7): u = i / 6 - 0.5; q = rad(q0 + (q1 - q0) * t) + u * w / 0.30; f_ = (-1) ** i; row.append(skirt(q, z - (0.030 * (i % 2) if j == 6 else 0), 0.046 + (0.010 + 0.006 * t) * f_ + 0.010 * (q0 < -40))); fo.append(0.45 * f_)
            grid.append(row)
        bones(skin(grid, fo, "accentcloth"), lambda p: "pelvis" if p.z > 0.90 else "upperleg.R" if p.z > 0.53 else "upperleg.R+lowerleg.R")
    # ---- the curved dagger in it ----
    module("Hip"); S = lambda x, z, o_: trunk(math.asin(max(-1, min(1, x / 0.262))), z, o_)
    path = [S(-0.050, 1.120, 0.052), S(0.010, 1.055, 0.060), S(0.075, 1.015, 0.060), S(0.135, 1.015, 0.056), S(0.180, 1.060, 0.050)]
    ride(tube(path, [0.032, 0.033, 0.030, 0.026, 0.012], "yleather", 8, 2, (FR, 0.55)), "pelvis")
    for i, r in ((0, 0.040), (2, 0.036)): d = (path[i + 1] - path[i]).normalized(); ride(ath_turned(path[i] - d * 0.012, path[i] + d * 0.016, [(0.0, r * 0.7), (0.0, r), (0.028, r), (0.028, r * 0.7)], "ybrass", FR, 8, flat=1.0), "pelvis")
    d = (path[4] - path[3]).normalized(); ride(ath_turned(path[4] - d * 0.030, path[4] + d * 0.022, [(0.0, 0.024), (0.014, 0.022), (0.040, 0.016), (0.052, 0.006)], "ybrass", FR, 7), "pelvis")
    h0 = path[0]; hd = V_((-0.60, -0.10, 0.80)).normalized(); ride(ath_turned(h0, h0 + hd, [(0.0, 0.028), (0.010, 0.036), (0.020, 0.020), (0.060, 0.016), (0.085, 0.022), (0.098, 0.034), (0.116, 0.032), (0.124, 0.012)], "ydisc", FR, 8), "pelvis")

    # ================ the legs: greaves, boots that curl at the toe ================
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        kn, an, hp = J[f"lowerleg01.{s}"], J[f"foot.{s}"], J[f"upperleg01.{s}"]; ul, ll = f"upperleg.{s}", f"lowerleg.{s}"; F_ = (an - kn).length; toe = V_((0.34 * x, -1, 0)).normalized(); tr = toe.cross(Z)
        ride(ath_turned(kn, an, [(0.10, 0.088), (F_ - 0.13, 0.066), (F_ - 0.12, 0.078), (F_ - 0.08, 0.076), (F_ - 0.07, 0.064), (F_ + 0.02, 0.070)], "ybrass", toe, 9, keel=0.12), ll)
        g = V_((an.x, an.y, 0))
        def sole(y, w, h, up=0.0): return [g + toe * y + tr * (w * math.copysign(abs(cs(q)) ** 0.7, cs(q))) + Z * (up + h * max(0.0, sn(q)) ** 0.8) for q in (math.pi * i / 6 for i in range(7))]
        ride(ath_loft([sole(*r) for r in ((-0.105, 0.040, 0.060), (-0.090, 0.060, 0.115), (0.0, 0.066, 0.145), (0.060, 0.074, 0.128), (0.120, 0.074, 0.096), (0.121, 0.068, 0.088), (0.175, 0.058, 0.066), (0.215, 0.040, 0.056, 0.006))], "ybrass"), ll)
        ride(tube([g + toe * 0.190 + Z * 0.036, g + toe * 0.240 + Z * 0.044, g + toe * 0.285 + Z * 0.080, g + toe * 0.290 + Z * 0.128, g + toe * 0.255 + Z * 0.146, g + toe * 0.236 + Z * 0.122], [0.042, 0.036, 0.029, 0.023, 0.017, 0.009], "ybrass", 6, 1), ll)

    # ================ the arms ================
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"; U, F = (el - sh).length, (wr - el).length; d = (wr - el).normalized(); du = (el - sh).normalized(); O = V_((x, 0.1, 0.25)); O = (O - du * O.dot(du)).normalized()
        FISTS[s] = (wr + d * 0.045, d)
        module("Accent")   # the sleeve: full, gathered under the vambrace
        rg, fo = [], []; B_ = O.cross(du)
        for t, r in ((0.05, 0.080), (0.14, 0.096), (0.21, 0.108), (U - 0.02, 0.106), (U + 0.035, 0.070)):
            rg.append([sh + du * t + (O * cs(q) + B_ * sn(q)) * (r * (1 + 0.07 * (-1) ** i)) for i, q in enumerate(2 * math.pi * k / 12 for k in range(12))]); fo += [0.4 * (-1) ** i for i in range(12)]
        ride(fold(ath_loft(rg, "accentcloth"), fo), ua)
        module("Body")
        ax = V_((x * 0.78, 0, 0.63)).normalized(); c = sh - ax * 0.004   # the shoulder: a steel cop with a brass rim, two tiers of scales under it
        for t0, r in ((0.105, 0.112), (0.045, 0.118)):
            C_ = 24; rows, fo = [], []
            for j in range(2):
                r_ = []
                for i in range(C_):
                    u = (i / 4 + 0.5 * (t0 > 0.1)) % 1.0; e = abs(2 * u - 1); q = 2 * math.pi * i / C_; t = t0 if j == 0 else t0 + 0.088 - 0.034 * e ** 1.6; k = r - 0.016 if j == 0 else r + 0.006 * (1 - e)
                    r_.append(sh + du * t + (O * cs(q) + B_ * sn(q)) * k); fo.append(-0.4 if j == 0 else 0.8 - 1.6 * (e > 0.9))
                rows.append(r_)
            ride(skin(rows, fo, "yscale", True), ua)
        ride(ath_turned(c, c + ax, [(-0.066, 0.118), (-0.068, 0.140), (-0.050, 0.143), (-0.044, 0.134)], "ybrass", FR, 12, caps=(False, False)), ua)
        ride(ath_turned(c, c + ax, [(-0.048, 0.134), (0.0, 0.131), (0.045, 0.106), (0.080, 0.064), (0.094, 0.026)], "ysteel", FR, 12), ua)
        ride(ath_turned(c + ax * 0.086, c + ax * 0.15, [(0.0, 0.036), (0.010, 0.036), (0.018, 0.018), (0.046, 0.003)], "ybrass", FR, 6), ua)   # its spike
        # the vambrace: flared at the elbow, ridged at the wrist
        ride(ath_turned(el, wr, [(-0.040, 0.050), (-0.028, 0.078), (0.030, 0.092), (0.048, 0.092), (0.055, 0.080), (F - 0.080, 0.060), (F - 0.072, 0.072), (F - 0.022, 0.083), (F - 0.020, 0.050)], "ybrass", O, 10, keel=0.08), la)
        # the fist: a dark glove, brass over its back
        hint = V_((x, 0.15, 0)) if s == "R" else V_((x, 0.35, 0.15)); back = (hint - d * hint.dot(d)).normalized(); side = d.cross(back).normalized(); w = wr
        def ring(t, wide, deep, off=0.0): return [w + d * t + back * (off + deep * math.copysign(abs(cs(q)) ** 0.6, cs(q))) + side * (wide * math.copysign(abs(sn(q)) ** 0.6, sn(q))) for q in (2 * math.pi * i / 8 for i in range(8))]
        ride(ath_loft([ring(-0.03, 0.036, 0.032), ring(0.012, 0.048, 0.035), ring(0.060, 0.062, 0.041, 0.004), ring(0.096, 0.058, 0.034, 0.002)], "yglove"), la)
        for i in range(4):
            k = w + side * ((i - 1.5) * 0.0305); kn = k + d * (0.102 - 0.004 * abs(i - 1.5)) + back * 0.020
            ride(tube([kn - d * 0.012, kn + d * 0.020 - back * 0.012, kn + d * 0.012 - back * 0.052, kn - d * 0.012 - back * 0.068], 0.0175, "yglove", 4, 1), la)
        fw = 1 if side.y < 0 else -1; th = w + d * 0.040 + side * (0.056 * fw); ride(tube([th - d * 0.01, th + d * 0.034 - back * 0.020, th + d * 0.056 - back * 0.052 - side * (0.012 * fw)], 0.0175, "yglove", 4, 1), la)
        ride(ath_loft([ring(0.006, 0.054, 0.015, 0.037), ring(0.054, 0.070, 0.018, 0.044), ring(0.108, 0.068, 0.019, 0.033), ring(0.120, 0.056, 0.014, 0.024)], "ybrass"), la)
    # ---- the crescents before his shoulders ----
    module("Chest"); CRES = []
    for x in (1, -1):
        n = V_((0.42 * x, -1, 0.10)).normalized(); a_ = n.cross(Z).normalized(); a_ = a_ if a_.x > 0 else -a_; b_ = (Z - n * n.z).normalized(); c = V_((0.226 * x, -0.200, 1.475)); CRES.append((c, a_, b_, n)); R_ = 0.112; K_ = 9; vs = []
        for i in range(K_ + 1):   # open above, horns up and a little inward
            q = rad(-146 + 292 * i / K_); wd = 0.074 * (cs(q / 1.66) ** 0.8) + 0.003; tilt = 0.22 * x
            for r, h in ((R_, 0.0), (R_ - wd * 0.14, 0.024), (R_ - wd * 0.86, 0.024), (R_ - wd, 0.0)): p = q + tilt; vs.append(c + (a_ * sn(p) - b_ * cs(p)) * r + n * h)
        ride(ath_mesh(vs, [(i * 4 + k, i * 4 + (k + 1) % 4, i * 4 + 4 + (k + 1) % 4, i * 4 + 4 + k) for i in range(K_) for k in range(4)] + [(0, 1, 2, 3), tuple(K_ * 4 + k for k in (3, 2, 1, 0))], "ypale"), "chest")
        ride(ath_turned(c - n * 0.045, c + n * 0.020, [(0.0, 0.034), (0.046, 0.034), (0.052, 0.026), (0.064, 0.008)], "ybrass", Z, 9), "chest")

    # ================ the pelt ================
    PR = [(1.56, 0.255, 0.185, 100), (1.44, 0.330, 0.226, 106), (1.25, 0.372, 0.258, 102), (1.05, 0.400, 0.288, 94), (0.85, 0.424, 0.322, 85), (0.62, 0.448, 0.360, 77), (0.40, 0.470, 0.392, 71), (0.10, 0.492, 0.420, 66)]
    def pelt(t, z, out=0.0):   # t: 0 at its left front edge, 1 at its right
        _, rx, ry, gap = between(PR, z); q = rad(gap + (360 - 2 * gap) * t); w = 0.020 * sn(t * 19 + 0.7) * min(1.0, (1.56 - z) / 0.5); return V_((sn(q) * (rx + w + out), -cs(q) * (ry + w + out), z))
    module("Coat"); rnd = lambda a, b: 0.5 + 0.5 * max(-1.0, min(1.0, _nz.noise(V_((a * 7.31 + 0.37, b * 3.77 + 0.71, 2.13))) * 1.9)); NL = 16; PT = 7; TUFT = []
    for k in range(PT):
        zt = 1.55 - 0.156 * k; rows, fo = [], []; C_ = NL * 2 + 1; slip = 0.5 * (k % 2)
        for j in range(3):
            r_ = []
            for i in range(C_):
                tip = i % 2 == 1; t = min(1.0, max(0.0, (i + (0.0 if i in (0, C_ - 1) else slip - 0.25)) / (C_ - 1))); L_ = rnd(i, k); wv = 0.050 * _nz.noise(V_((t * 7.0, k * 1.37, 3.3))) * (k > 0)
                if j == 0: r_.append(pelt(t, zt + (0.075 if k else 0.0), -0.004)); fo.append(-0.5)
                elif j == 1: r_.append(pelt(t, zt + wv - 0.090, 0.024 + 0.018 * tip * (0.5 + L_))); fo.append(0.6 if tip else -0.4)
                else: r_.append(pelt(min(1.0, max(0.0, t + 0.016 * (L_ - 0.5))), zt + wv - (0.175 + 0.105 * L_ if tip else 0.130 + 0.03 * L_), 0.030 + 0.026 * L_ if tip else 0.012)); fo.append(0.9 if tip else -0.6)
            rows.append(r_)
        bones(skin(rows, fo, "ypelt"), hung)
    # its ruff, round his neck and over his shoulders
    RF = [(0.0, 0.150, 0.140, 1.665), (0.35, 0.215, 0.180, 1.655), (0.70, 0.285, 0.215, 1.600), (1.0, 0.330, 0.245, 1.500)]
    def ruff(q, t, out=0.0):
        for a, b in zip(RF, RF[1:]):
            if t <= b[0] or b is RF[-1]: u = (t - a[0]) / (b[0] - a[0]); rx, ry, z = [a[i] + (b[i] - a[i]) * u for i in (1, 2, 3)]; return V_((sn(q) * (rx + out), -cs(q) * (ry + out), z + out * 0.7 - 0.05 * max(0.0, cs(q))))
    for k, (t0, t1, gap) in enumerate(((0.42, 0.92, 44), (0.0, 0.50, 34))):
        rows, fo = [], []; C_ = 31
        for j in range(3):
            r_ = []
            for i in range(C_):
                tip = i % 2 == 1; L_ = rnd(i + 40, k); q = rad(gap + (360 - 2 * gap) * i / (C_ - 1))
                if j == 0: r_.append(ruff(q, t0, 0.002)); fo.append(-0.4)
                elif j == 1: r_.append(ruff(q, t0 + (t1 - t0) * 0.55, 0.032 + 0.016 * tip)); fo.append(0.8 if tip else -0.6)
                else: r_.append(ruff(q, t1 + (0.20 * L_ if tip else -0.12), 0.036 if tip else 0.014)); fo.append(1.0 if tip else -1.0)
            rows.append(r_)
        ride(skin(rows, fo, "ypelt"), "chest")
    # its paws, at the two front corners
    CLAWS = []
    for s, x, t, zb in (("L", 1, 0.035, 0.300), ("R", -1, 0.965, 0.340)):
        a, b, c, e = pelt(t, 0.70, 0.020), pelt(t, 0.54, 0.040), pelt(t, zb + 0.10, 0.044), pelt(t, zb, 0.060); o_ = V_((e.x, e.y, 0)).normalized(); ac = Z.cross(o_)
        bones(tube([a, b, c], [0.050, 0.056, 0.052], "ypelt", 7, 1), hung)
        cc = e + o_ * 0.006; rg = [[cc + ac * (w * cs(q)) + o_ * (o2 + h * sn(q)) + Z * z for q in (2 * math.pi * i / 8 for i in range(8))] for z, w, h, o2 in ((0.105, 0.048, 0.044, -0.008), (0.050, 0.066, 0.052, 0.0), (0.000, 0.084, 0.052, 0.008), (-0.040, 0.082, 0.046, 0.012), (-0.066, 0.058, 0.030, 0.012))]
        bones(ath_loft(rg, "ypaw"), hung); CLAWS.append((cc, ac, o_))
        for i in range(4):
            u = (i - 1.5) * 0.040; p = cc + ac * u + o_ * (0.036 - 0.006 * abs(i - 1.5)) - Z * (0.030 - 0.010 * abs(i - 1.5)); bones(tube([p + Z * 0.022, p + o_ * 0.018 - Z * 0.010, p + o_ * 0.004 - Z * 0.040], [0.022, 0.023, 0.016], "ypaw", 5, 1), hung)
            q_ = p + o_ * 0.010 - Z * 0.030; bones(tube([q_, q_ - Z * 0.066], [0.015, 0.002], "yclaw", 4, 1), hung)
    # ---- the cloth it is sewn on, long below it: the seat colour ----
    module("Accent"); NC = 25; grid, fo = [], []
    for j, z in enumerate((1.50, 1.22, 0.94, 0.66, 0.40, 0.115)):
        row = []; amp = 0.018 * min(1.0, j / 4)
        for i in range(NC): t = i / (NC - 1); w = cs(i * math.pi) * amp; row.append(pelt(-0.012 + 1.024 * t, z + (0.018 * sn(t * 37) if j == 5 else 0), -0.012 + w)); fo.append(cs(i * math.pi) * 0.5 if amp else 0)
        grid.append(row)
    bones(skin(grid, fo, "accentcloth", False, True), hung)

    # ================ the shield on his back, a bite out of it ================
    module("Slung"); SN = V_((0.0, 1, 0.13)).normalized(); SA = V_((-1, 0, 0)); SU = SN.cross(SA).normalized(); SU = SU if SU.z > 0 else -SU; SC = V_((0.0, 0.352, 1.175)); SR = 0.262
    yb_shield(lambda x, y, z: SC + SA * x + SU * y + SN * z, SR, lambda o: ride(o, "chest"), dict(field="yfield", rim="ybrass", boss="ybrass", back="yleather"), SN)

    # ================ the head ================
    module("Helmet"); HX = V_((0, -0.020, 0)); NH = 12
    ath_turned(HX + Z * 1.60, HX + Z * 1.80, [(0.0, 0.085), (0.20, 0.110)], "ymail", FR, 8, caps=(False, False))
    ath_turned(HX + Z * 1.795, HX + Z * 2.2, [(0.0, 0.126), (-0.002, 0.146), (0.040, 0.148), (0.046, 0.138), (0.085, 0.137), (0.135, 0.118), (0.185, 0.082), (0.230, 0.047), (0.270, 0.026), (0.300, 0.019), (0.306, 0.031), (0.328, 0.031), (0.338, 0.018), (0.390, 0.004)], "ybrass", FR, NH)
    gr = [[HX + V_((sn(q) * (0.136 + o_), -cs(q) * (0.142 + o_), z)) for q in (rad(-64 + 128 * i / 8) for i in range(9))] for z, o_ in ((1.835, 0.004), (1.822, 0.034), (1.808, 0.052))]; sheet(gr, [0.0] * 27, "ybrass", 0.010)   # a short peak
    rows, fo = [], []   # mail behind and at the sides
    for z, r in ((1.805, 0.134), (1.74, 0.148), (1.67, 0.168), (1.615, 0.186)): rows.append([HX + V_((sn(q) * (r + 0.005 * (-1) ** i), -cs(q) * (r + 0.005 * (-1) ** i) + 0.004, z)) for i, q in enumerate(rad(62 + 236 * k / 18) for k in range(19))]); fo += [0.6 * (-1) ** i for i in range(19)]
    skin(rows, fo, "ymail")
    # the mask: a hawk's, its beak hooked
    FZ = [(1.822, 0.122, 0.128, 0.006), (1.788, 0.121, 0.128, 0.030), (1.750, 0.118, 0.126, 0.062), (1.712, 0.112, 0.120, 0.074), (1.676, 0.102, 0.108, 0.040), (1.640, 0.086, 0.092, 0.018), (1.612, 0.062, 0.072, 0.008)]
    AN = (-84, -64, -46, -30, -15, 0, 15, 30, 46, 64, 84); grid = [[HX + V_((sn(rad(a)) * rx, -cs(rad(a)) * ry - (k if a == 0 else k * 0.30 if abs(a) == 15 else 0), z)) for a in AN] for z, rx, ry, k in FZ]
    skin(grid, [0.0] * len(AN) * len(FZ), "ymask")
    b0 = HX + V_((0, -0.150, 1.752)); tube([b0, b0 + V_((0, -0.036, -0.022)), b0 + V_((0, -0.050, -0.058)), b0 + V_((0, -0.036, -0.094))], [0.030, 0.027, 0.018, 0.003], "ybrass", 6, 2)
    for x in (1, -1):   # cheek plates; a brow ridge over each eye
        g2 = [[HX + V_((sn(rad(a)) * r * x, -cs(rad(a)) * r, z)) for a in (52, 68, 84, 100)] for z, r in ((1.812, 0.142), (1.755, 0.143), (1.700, 0.137), (1.650, 0.120))]; g2[3] = [p.lerp(g2[3][1], 0.45) for p in g2[3]]; sheet(g2, [0.0] * 16, "ybrass", 0.012)
        tube([HX + V_((0.010 * x, -0.150, 1.782)), HX + V_((0.048 * x, -0.130, 1.806)), HX + V_((0.094 * x, -0.094, 1.812))], [0.014, 0.014, 0.007], "ybrass", 5, 1)
    # ---- the plume: the seat colour ----
    module("Accent"); T0 = HX + Z * 2.105
    for k, (dx, ln, r) in enumerate(((0.0, 1.0, 0.044), (0.040, 0.86, 0.034), (-0.036, 0.90, 0.034))):
        P_ = [V_((0, 0.0, 0.0)), V_((dx * 0.6, 0.035, 0.072)), V_((dx * 1.3, 0.125, 0.070)), V_((dx * 1.8, 0.205, -0.030 - 0.02 * k)), V_((dx * 2.2 + 0.02, 0.245, -0.180 * ln)), V_((dx * 2.4 + 0.045, 0.250, -0.350 * ln)), V_((dx * 2.2 + 0.075, 0.262, -0.490 * ln))]
        o = tube([T0 + p for p in P_], [0.016, r * 0.8, r * 1.1, r * 1.2, r * 1.15, r * 0.8, 0.004], "accent", 6, 1); ride(o, "head")

    # ================ the owl ================
    OWL = []
    def feather(a, b, w, n, m, bone):   # a broad blade from its root to its tip
        d = (b - a).normalized(); s_ = d.cross(n).normalized(); n = s_.cross(d).normalized(); L = (b - a).length; h = 0.007
        o = skin([[a + d * (L * t) + s_ * (w * k), a + d * (L * t) + n * (h * (t < 1)), a + d * (L * t) - s_ * (w * k)] for t, k in ((0.0, 0.35), (0.78, 1.05), (1.0, 0.12))], [0.0] * 9, m, False, True)
        for f in o.data.polygons: f.use_smooth = False
        return ride(o, bone)
    def owl(P, yaw, bone, spread):   # P: what it stands on
        R3 = Matrix.Rotation(yaw, 3, 'Z'); A = lambda x, y, z: P + R3 @ V_((x, y, z)); D = lambda x, y, z: (R3 @ V_((x, y, z))).normalized(); OWL.append((P, R3, bone))
        ride(ath_turned(A(0, 0.055, 0.020), A(0, -0.012, 0.275), [(0.0, 0.026), (0.030, 0.064), (0.085, 0.092), (0.150, 0.096), (0.205, 0.082), (0.250, 0.066), (0.264, 0.050)], "yfeather", D(0, -1, 0), 9), bone)
        H = A(0, -0.026, 0.322); ride(ath_loft([[H + R3 @ V_((rx * cs(q), y, rz * sn(q))) for q in (2 * math.pi * i / 10 for i in range(10))] for y, rx, rz in ((0.072, 0.030, 0.026), (0.050, 0.072, 0.062), (0.0, 0.092, 0.080), (-0.040, 0.088, 0.077), (-0.056, 0.076, 0.066))], "yfeather"), bone)
        for x in (1, -1):   # the two halves of its face, each a dish round an eye
            c = H + R3 @ V_((0.036 * x, -0.052, 0.004)); n = D(0.20 * x, -1, 0.0); ride(ath_turned(c, c + n, [(0.0, 0.050), (0.015, 0.046), (0.009, 0.020)], "ydisc", Z, 9), bone)
            ride(ath_turned(c + n * 0.004, c + n * 0.03, [(0.0, 0.021), (0.010, 0.019), (0.016, 0.008)], "yeye", Z, 8), bone); OWL[-1] += ((c + n * 0.02, n),)
            ride(tube([H + R3 @ V_((0.046 * x, -0.040, 0.056)), H + R3 @ V_((0.074 * x, -0.030, 0.090)), H + R3 @ V_((0.092 * x, -0.014, 0.128))], [0.024, 0.018, 0.003], "ywing", 4, 1), bone)
            ride(tube([A(0.040 * x, 0.020, 0.075), A(0.042 * x, 0.004, 0.036), A(0.040 * x, -0.006, 0.010)], [0.040, 0.030, 0.018], "yfeather", 6, 1), bone)   # a feathered shank, three talons
            for k in ((-1, 0, 1) if spread else (0,)): ride(tube([A(0.040 * x, 0.0, 0.012), A((0.040 + 0.012 * k) * x + 0.010 * k, -0.034, 0.012), A((0.040 + 0.016 * k) * x + 0.010 * k, -0.050, -0.016)], [0.013, 0.012, 0.003], "ybeak", 4, 1), bone)
        ride(tube([H + R3 @ V_((0, -0.062, 0.006)), H + R3 @ V_((0, -0.090, -0.008)), H + R3 @ V_((0, -0.088, -0.040))], [0.017, 0.014, 0.002], "ybeak", 6, 1), bone)
        ride(ath_turned(A(0, -0.004, 0.244), A(0, -0.010, 0.268), [(0.0, 0.064), (0.0, 0.076), (0.024, 0.074), (0.024, 0.060)], "ybrass", D(0, -1, 0), 9, caps=(False, False)), bone)   # its collar
        for k in (-1, 0, 1): feather(A(0.016 * k, 0.050, 0.060), A(0.050 * k, 0.115, -0.120), 0.034, D(0, 1, 0.35), "ywing", bone)
        for x in (1, -1):
            if spread:
                s0, w0 = A(0.070 * x, 0.012, 0.205), A(0.190 * x, 0.055, 0.330)
                ride(tube([s0, s0.lerp(w0, 0.55) + Z * 0.004, w0, w0 + R3 @ V_((0.02 * x, 0, 0.012))], [0.044, 0.042, 0.034, 0.012], "yfeather", 6, 1), bone)
                for k in range(5): a_ = rad(72 - 29 * k); l_ = 0.255 - 0.012 * abs(k - 1) - 0.010 * k; feather(w0 - Z * 0.008, w0 + R3 @ V_((cs(a_) * x * l_, 0.045 + 0.012 * k, sn(a_) * l_)), 0.036, D(0.12 * x, -1, 0.1), "ywing", bone)
                for k in range(3): p = w0.lerp(s0, 0.22 + 0.32 * k); feather(p, p + R3 @ V_(((0.105 - 0.030 * k) * x, 0.070, -0.205 + 0.012 * k)), 0.033, D(0.12 * x, -1, 0.1), "ywing", bone)
                for k in range(3): p = s0.lerp(w0, 0.20 + 0.34 * k) - R3 @ V_((0, 0.022, 0)); feather(p, p + R3 @ V_(((0.030 + 0.044 * k) * x, 0.014, -0.105 + 0.010 * k)), 0.036, D(0.12 * x, -1, 0.15), "yfeather", bone)
            else:
                ride(tube([A(0.066 * x, -0.022, 0.225), A(0.098 * x, 0.012, 0.165), A(0.092 * x, 0.050, 0.080), A(0.060 * x, 0.086, 0.0)], [0.030, 0.052, 0.046, 0.016], "yfeather", 7, 1, (D(1, 0, 0), 0.5)), bone)
                for k in range(3): feather(A(0.094 * x, 0.044 + 0.016 * k, 0.120 - 0.02 * k), A((0.050 - 0.012 * k) * x, 0.110 + 0.010 * k, -0.110 + 0.016 * k), 0.026, D(x, 0.4, 0), "ywing", bone)
    wl, dl = J["wrist.L"], (J["wrist.L"] - J["lowerarm01.L"]).normalized(); FT = wl + dl * 0.130 + V_((0, 0.020, 0.0))
    module("Familiar"); owl(V_((FT.x, FT.y, FT.z)), rad(8), "lowerarm.L", True)
    j0 = FT + V_((0.03, -0.02, 0.0)); ride(tube([j0 + Z * 0.02, j0 + V_((0.030, -0.045, -0.05)), wl + V_((0.050, -0.085, 0.0)), wl + V_((0.028, -0.055, -0.085))], 0.0070, "yrope", 4, 2), "lowerarm.L")   # its jess, to his cuff
    module("Perched"); owl(V_((0.262, 0.050, 1.672)), rad(6), "chest", False)
    print("OWL feet", tuple(round(q, 3) for q in FT))

    # ================ the paint ================
    C = psx_palette(ink="0c0a0a", brass="7c5c2a", brassd="463218", brassl="9e7c3a", steel="33373f", steeld="1a1c22", steell="4c525c", mail="34373d", maild="17181c", maill="6c7078", trim="5a2320", trimd="30100f", triml="84403a", leather="4a2e1c", leatherd="28170e", leatherl="74502f",
                    glove="33241a", gloved="1c130e", glovel="554030", rope="a8925c", roped="5c4826", ropel="c8b27a", pelt="8c8274", peltd="463e36", peltl="cfc6b4", claw="2c2622", clawd="14110f", clawl="75695a", field="22463f", fieldd="12262a", fieldl="3a6a5e",
                    pale="858b92", paled="484d54", palel="b8bec4", mask="2c2e34", maskd="141519", maskl="565b66", feather="5a402c", featherd="2e1f15", featherl="8a6a48", wing="3e2c20", wingd="1e1510", wingl="6c5038", disc="d6c6a2", discd="8c7452", discl="efe4c6", beak="2c2622", beakd="14110f", beakl="6c6052",
                    eye="f0a020", under="141110", mud="3e3024", rust="6a3a1c")
    def lit(c, n, ao, metal=False, p=None): return psx_lit(c, n, ao, metal, 0.0, p, C["mud"])
    def tone(k, n, ao, p, metal=False, hi=0.5, lo=-0.25): s_ = n.dot(PSX_LIGHT); return lit(C[k + "l"] if s_ > hi else (C[k] if s_ > lo else C[k + "d"]), n, ao, metal, p)
    def muddy(p, low): return p.z < low and _nz.noise(p * V_((13, 13, 8)) + V_((2, 7, 1))) > 0.22 + p.z * 1.6
    def f_brass(p, n, ao):
        if muddy(p, 0.13): return lit(C["mud"], n, ao, p=p)
        q = p - HX; r = math.hypot(q.x, q.y); a = math.degrees(math.atan2(q.x, -q.y))
        if p.z > 1.845 and r < 0.16 and p.z < 2.07:   # the helm: flutes to its point, a band under them
            u = abs((a * 12 / 360) % 1.0 - 0.5)
            return C["ink"] if u < 0.055 or p.z < 1.850 else tone("brass", n, ao, p, True, hi=0.35 if u > 0.30 else 0.62)
        if 1.79 < p.z < 1.845 and 0.140 < r < 0.153: return C["ink"] if (a / 24) % 1.0 < 0.10 or abs((a / 24) % 1.0 - 0.55) < 0.17 and abs(p.z - 1.817) < 0.009 else tone("brass", n, ao, p, True)   # its band of pierced panels
        if abs(p.x) > 0.36 and p.z > 1.0 and p.z < 1.52:   # the vambraces: engraved lines
            s = "L" if p.x > 0 else "R"; el, wr = J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; d = (wr - el).normalized(); t = (p - el).dot(d)
            if 0.062 < t < 0.200 and ((p - el) - d * t).length < 0.095: 
                if min(abs(t - 0.072), abs(t - 0.150)) < 0.0045: return C["ink"]
                if 0.080 < t < 0.142 and (abs(((t - 0.080) / 0.062) - 2 * abs((math.atan2(p.y - el.y, p.x - el.x) * 1.6) % 1.0 - 0.5)) < 0.13): return lit(C["brassd"], n, ao, p=p)
        return lit(C["brassd"], n, ao, p=p) if _nz.noise(p * 44) > 0.56 else tone("brass", n, ao, p, True)
    def f_scale(p, n, ao):
        if abs(p.x) > 0.24 and p.z > 1.15: return tone("brass", n, ao, p, True, hi=0.55)
        q = math.atan2(p.x / 0.32, -p.y / 0.30) % (2 * math.pi); best = None
        for k, zt in enumerate(TIERS):
            u = (q / (2 * math.pi) * NS - 0.5 * (k % 2)) % 1.0; e = abs(2 * u - 1); d = p.z - (zt - TH + 0.054 * e ** 1.6)
            if -0.006 < d < TH and (best is None or d < best[0]): best = (d, u, e, k)
        if best is None: return tone("brass", n, ao, p, True)
        d, u, e, k = best; dull = _nz.noise(V_((k * 3.1, math.floor(q / (2 * math.pi) * NS - 0.5 * (k % 2)) * 1.7, 0.5))) > 0.18
        if d < 0.011 or e > 0.93: return lit(C["brassd"] * 0.7, n, ao, p=p)
        if d < 0.024: return lit(C["brassl"], n, max(ao, 0.6), True, p)
        if d > 0.078: return lit(C["brassd"], n, ao, p=p)
        if abs(u - 0.5) < 0.07: return lit(C["brassl"], n, ao, p=p)
        return lit(C["brassd"].lerp(C["brass"], 0.5 if dull else 1.0), n, ao, True, p)
    def f_steel(p, n, ao):
        if p.z < 1.32 and abs(p.x) < 0.28:
            z = min(LAMES, key=lambda l: abs(p.z - l)); d = p.z - z
            if -0.012 < d < -0.002: return C["ink"]
            if -0.002 <= d < 0.014: return tone("brass", n, ao, p, True)
        if abs(p.x) > 0.20 and p.z > 1.40:   # the shoulder cops: flutes
            s = "L" if p.x > 0 else "R"; x = 1 if p.x > 0 else -1; ax = V_((x * 0.78, 0, 0.63)).normalized(); w_ = p - J[f"upperarm01.{s}"]; w_ -= ax * w_.dot(ax); b = ax.cross(FR); a = math.degrees(math.atan2(w_.dot(b), w_.dot(FR)))
            if abs((a / 30) % 1.0 - 0.5) < 0.07: return C["ink"]
        return lit(C["steell"], n, ao, True, p) if _nz.noise(p * V_((60, 60, 20))) > 0.60 else tone("steel", n, ao, p, True, hi=0.45)
    def f_mail(p, n, ao): a = math.atan2(p.x, -p.y) * 0.16; k = int(p.z / 0.018) % 2; return lit(C["maill"] if ((a / 0.022 + 0.5 * k) % 1.0) < 0.5 and (p.z / 0.018) % 1.0 > 0.35 else C["maild"], n, ao, p=p)
    def f_trim(p, n, ao):
        if p.z < 0.29:
            h = p.z - 0.222
            if muddy(p, 0.29): return lit(C["mud"], n, ao, p=p)
            if h < 0.010 or h > 0.040: return tone("brass", n, ao, p)
            return tone("trim", n, ao, p)
        u = abs(p.x); t = (p.z / 0.075) % 1.0; m_ = u - 0.0285
        return tone("brass", n, ao, p) if abs(m_) > 0.019 or math.hypot(m_, (t - 0.5) * 0.075) < 0.012 else (C["ink"] if abs(m_) > 0.015 else tone("trim", n, ao, p))
    def f_leather(p, n, ao): return lit(C["leatherd"], n, ao, p=p) if _nz.noise(p * 44) > 0.5 else tone("leather", n, ao, p)
    def f_rope(p, n, ao): return lit(C["roped"], n, ao, p=p) if ((p.x + 0.5 * p.z + 0.3 * p.y) * 34) % 1.0 < 0.30 and p.z > 1.385 else (tone("rope", n, ao, p) if (p.x * 90) % 1.0 > 0.3 or p.z > 1.385 else lit(C["roped"], n, ao, p=p))
    def f_pelt(p, n, ao):   # long hairs: dark at the root, pale at the ends of the locks
        a = math.atan2(p.x, -p.y); f = _nz.noise(V_((a * 26, p.z * 3.2, 1.0))) + 0.4 * _nz.noise(V_((a * 60, p.z * 6, 4.0)))
        c = C["pelt"].lerp(C["peltl"], min(1.0, f * 1.6)) if f > 0 else C["pelt"].lerp(C["peltd"], min(1.0, -f * 1.9))
        r = _nz.noise(p * 3.1 + V_((1, 5, 2)))   # and darker down the beast's back
        c = c.lerp(C["peltd"], 0.45 * max(0.0, 1 - abs(p.x) / 0.16)) if p.y > 0.1 else c
        return lit(c.lerp(C["leather"], 0.35) if r > 0.22 else c, n, ao, p=p)
    def f_paw(p, n, ao): return lit(C["peltd"] if _nz.noise(p * V_((40, 40, 12))) > 0.15 else C["pelt"], n, ao, p=p)
    def f_field(p, n, ao):
        q = p - SC; x, y = q.dot(SA), q.dot(SU); r = math.hypot(x, y); a = math.degrees(math.atan2(x, -y))
        if n.dot(SN) < 0: return lit(C["leather"], n, ao, p=p)
        if r < 0.100: return C["ink"] if r > 0.092 else tone("field", n, ao, p)
        if r < 0.205:   # rays, long and short, on a dark field
            u = abs((a / 30) % 1.0 - 0.5); w = 0.40 * (1 - (r - 0.10) / 0.105)
            if u < w: return tone("brass", n, ao, p, True) if u < w - 0.04 else C["ink"]
        if 0.212 < r < 0.220: return tone("brass", n, ao, p)
        if _nz.noise(p * V_((60, 14, 22))) > 0.52: return lit(C["fieldd"], n, ao, p=p)
        return tone("field", n, ao, p, hi=0.7)
    def f_pale(p, n, ao): return tone("pale", n, ao, p, True, hi=0.30)
    def f_mask(p, n, ao):
        q = p - HX; x, z = abs(q.x), p.z
        e = math.hypot((x - 0.056) / 0.027, (z - 1.776 - 0.16 * (x - 0.056)) / 0.0135)
        if e < 1.0: return C["ink"]
        if e < 1.42: return tone("brass", n, ao, p, True)
        if z < 1.70 and x > 0.020 and abs((z / 0.0165) % 1.0 - 0.5) < 0.17 and x < 0.075: return C["ink"]   # breathing slots
        if z < 1.622: return tone("brass", n, ao, p, True)
        return tone("mask", n, ao, p, True, hi=0.42)
    def o_at(p):
        P, R3, b, *eyes = min(OWL, key=lambda o: abs((p - o[0]).x)); return R3.transposed() @ (p - P), eyes
    def f_feather(p, n, ao):
        q, _ = o_at(p); u = (q.x * 26 + 0.5 * (math.floor(q.z * 26) % 2)) % 1.0; f = (q.z * 26) % 1.0 - 0.45 * abs(2 * u - 1) ** 2   # rows of round-ended feathers
        if q.y < 0.0 and q.z < 0.25 and abs(q.x) < 0.085:   # its breast: pale, barred
            return lit(C["featherl"] if f < 0.12 else C["discd"].lerp(C["disc"], 0.35), n, ao, p=p)
        return lit(C["featherd"] if f < 0.10 else (C["featherl"] if f < 0.30 else C["feather"]), n, ao, p=p)
    def f_wing(p, n, ao):
        q, _ = o_at(p); r = math.hypot(q.x, q.z - 0.30); return lit(C["feather"], n, ao, p=p) if (r * 13) % 1.0 < 0.26 else tone("wing", n, ao, p)
    def f_disc(p, n, ao):
        if p.z < 1.3: return tone("disc", n, ao, p)   # (the dagger's hilt)
        _, eyes = o_at(p); d = min((p - c).length for c, n_ in eyes)
        return lit(C["discd"] if d > 0.044 else (C["featherd"] if d < 0.027 else C["disc"]), n, ao, p=p)
    def f_eye(p, n, ao):
        _, eyes = o_at(p); c, d = min(eyes, key=lambda e: (p - e[0]).length); w_ = p - c; w_ -= d * w_.dot(d)
        return C["ink"] if w_.length < 0.0085 else (*C["eye"], 1)
    FN = dict(ybrass=f_brass, yscale=f_scale, ysteel=f_steel, ymail=f_mail, ytrim=f_trim, yleather=f_leather, yrope=f_rope, ypelt=f_pelt, ypaw=f_paw, yfield=f_field, ypale=f_pale, ymask=f_mask, yfeather=f_feather, ywing=f_wing, ydisc=f_disc, yeye=f_eye,
              yglove=lambda p, n, ao: tone("glove", n, ao, p), yclaw=lambda p, n, ao: tone("claw", n, ao, p, hi=0.2), ybeak=lambda p, n, ao: tone("beak", n, ao, p, hi=0.2), yunder=lambda p, n, ao: lit(C["under"], n, ao, p=p))
    def paint(m, p, n, ao, tx, ty): return FN[m.split(".")[0]](p, n, ao)
    PAINT = paint


def yb_shield(at, R_, done, m, front):   # a round shield with a round bite out of its upper edge; at: its own (across, up, out) to the figure's
    cs, sn = math.cos, math.sin; bx, by, br = R_ * 0.62, R_ * 0.74, R_ * 0.47; N_ = 26
    c0 = (-0.12 * R_, -0.16 * R_); line = []
    for i in range(N_):   # from a point inside it out to its edge, or to the bite's
        q = 2 * math.pi * i / N_; dx, dy = sn(q), cs(q); b = c0[0] * dx + c0[1] * dy; r = -b + math.sqrt(b * b - (c0[0] ** 2 + c0[1] ** 2) + R_ * R_)
        ex, ey = c0[0] - bx, c0[1] - by; b2 = ex * dx + ey * dy; k = b2 * b2 - (ex * ex + ey * ey) + br * br
        if k > 0 and -b2 - math.sqrt(k) > 0: r = min(r, -b2 - math.sqrt(k))
        line.append((c0[0] + dx * r, c0[1] + dy * r))
    dome = lambda x, y: 0.055 * (1 - (x * x + y * y) / (R_ * R_)); rows = []
    for f, o_ in ((0.0, 0.0), (0.60, 0.0), (1.0, 0.0), (1.0, -0.022), (0.05, -0.022)):
        rows.append([at(c0[0] + (x - c0[0]) * max(f, 0.02), c0[1] + (y - c0[1]) * max(f, 0.02), dome(c0[0] + (x - c0[0]) * f, c0[1] + (y - c0[1]) * f) + o_) for x, y in line])
    done(ath_loft(rows, m["field"]))
    P_ = [at(x, y, dome(x, y) - 0.008) for x, y in line]; rings = []   # the rim
    n = front.normalized()
    for i, p in enumerate(P_):
        d = (P_[(i + 1) % N_] - P_[i - 1]).normalized(); s = d.cross(n).normalized(); rings.append([p + (s * cs(q) + n * sn(q)) * 0.0175 for q in (2 * math.pi * k / 4 for k in range(4))])
    done(ath_loft(rings + rings[:1], m["rim"], (False, False)))
    for i in range(0, N_ - 1, 3):   # studs just within it
        x, y = line[i]; k = 0.905; x, y = c0[0] + (x - c0[0]) * k, c0[1] + (y - c0[1]) * k; p = at(x, y, dome(x, y)); done(ath_turned(p - n * 0.004, p + n, [(0.0, 0.0145), (0.015, 0.0060)], m["rim"], Vector((0.3, 0.1, 1)), 5, caps=(False, True)))
    p = at(0, 0, dome(0, 0)); done(ath_turned(p - n * 0.01, p + n, [(0.0, 0.070), (0.010, 0.070), (0.022, 0.052), (0.050, 0.040), (0.072, 0.010)], m["boss"], Vector((0.3, 0.1, 1)), 9))


FIG_SULTANATE["yuzbasi"] = yuzbasi
RAGDOLL.add("yuzbasi")
