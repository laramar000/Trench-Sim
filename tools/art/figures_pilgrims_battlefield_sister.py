# The Battlefield Sister, a mercenary nurse of the Pilgrims (25 mm, 2026-12-25). Run by make_figures.py in its own names, after
# figures_pilgrims_anti_tank_hunter.py (whose ath_mesh, ath_loft and ath_turned it uses).
#
# On the owner's references, cues only: upright and slender, a white veil over a closed visor, a white bodice and a long pleated skirt stained at the
# hem, a steel breastplate, hip plates in tiers, square red shoulder tabs, a medical case on a belt, arms folded, bloodied gauntlets. This project's
# own: the wedge visor with its breathing slots, the mantlet, the bandage rolls, the breathing canister, and her device, two slanting bars (a bandage's turns).
# The seat colour is her mantlet and the stole down her skirt. No body is in her: every part is laid over joints set here and names the bone it
# rides. Her hands are empty: the mercy blade is the weapon system's (weapons_pilgrims.py), laid in her right fist as her arms are folded here
# (`cups` and `raises` in web/src/anim/loadout.ts).


def battlefield_sister():
    global BODY_BUDGET, TEX_SIZES, PAINT, NECK, HIPS, HEAD_AXIS, JOINTS
    BODY_BUDGET = 9000; TEX_SIZES = {n_: 768 for n_ in ("Body", "Accent", "Helmet", "Chest", "Hip", "Robe", "Coat")}
    from mathutils import noise as _nz
    V_ = Vector; Z = V_((0, 0, 1)); X = V_((1, 0, 0)); cs, sn_, rad_ = math.cos, math.sin, math.radians
    for k_, c_ in dict(slinen="b8ae98", sskirt="b8ae98", sveil="c4bca8", slining="5a1c18", ssteel="6a6d70", sgaunt="6a6d70", svisor="6a6d70", sdark="0c0a0a", sleather="4a2e1c", sbrass="9a7630",
                       stab="7a1a16", scase="4a2e1c", sroll="c4bca8", stin="4c5638", sboot="2a221c").items(): M[k_] = mat(k_, c_, 0.3, 18)
    # ---- the joints ----
    JOINTS = {}
    ARM = {"R": (V_((-0.172, 0.0, 1.365)), V_((-0.212, -0.125, 1.125)), V_((0.085, -0.262, 1.212))), "L": (V_((0.172, 0.0, 1.365)), V_((0.212, -0.115, 1.095)), V_((-0.090, -0.272, 1.128)))}   # shoulder, elbow, fist
    for s, x in (("L", 1), ("R", -1)):
        sh, el, fi = ARM[s]; d = (fi - el).normalized()
        JOINTS.update({f"upperarm01.{s}": sh, f"lowerarm01.{s}": el, f"wrist.{s}": el + (fi + d * 0.043 - el) / 1.35, f"upperleg01.{s}": V_((0.085 * x, 0.0, 0.93)), f"lowerleg01.{s}": V_((0.088 * x, -0.050, 0.50)), f"foot.{s}": V_((0.090 * x, -0.080, 0.07))})
        FISTS[s] = (fi, d)   # (the page finds a fist 0.043 short of the hand bone, which is a third of the forearm past the wrist)
    NECK = V_((0, 0.0, 1.43)); HIPS = V_((0, 0, 0.93)); HEAD_AXIS = Z.copy()
    RIG_PTS.update({k: v.copy() for k, v in JOINTS.items()}); RIG_PTS.update(neck=NECK.copy(), headtop=V_((0, -0.01, 1.70)), hips=HIPS.copy())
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

    # ================ the skirt ================
    PL_ = 15; NR = PL_ * 4
    ROWS = [(1.060, 0.128, 0.108, 0.000, 0.002), (0.990, 0.162, 0.140, 0.000, 0.007), (0.880, 0.190, 0.168, 0.004, 0.012), (0.680, 0.214, 0.192, 0.012, 0.018), (0.440, 0.242, 0.222, 0.024, 0.025), (0.200, 0.278, 0.262, 0.040, 0.032), (0.055, 0.308, 0.296, 0.054, 0.037), (0.014, 0.306, 0.294, 0.054, 0.037)]
    module("Robe"); rings, fo = [], []
    for z, rx, ry, cy, dp in ROWS:
        r_ = []
        for i in range(NR):
            q = 2 * math.pi * i / NR; w = (1.0, 0.25, -1.0, 0.1)[i % 4]; k = dp * w * (0.75 + 0.35 * sn_(q * 3 + 1.0)); a = q + 0.10 * (1.06 - z)
            r_.append(V_((sn_(a) * (rx + k), cy - cs(a) * (ry + k), z + (0.012 * sn_(q * 5 + 2) if z < 0.03 else 0)))); fo.append(w * 0.9)
        rings.append(r_)
    rings.append([V_((p.x * 0.88, 0.054 + (p.y - 0.054) * 0.88, 0.06)) for p in rings[-1]]); fo += [-1.0] * NR
    bones(fold(ath_loft(rings, "sskirt"), fo), leg)
    def skirt(q, z, out=0.0): rx, ry, cy, dp = at_ring(ROWS, z); return V_((sn_(q) * (rx + dp + out), cy - cs(q) * (ry + dp + out), z))
    # ---- the stole down its front: the seat colour ----
    grid, fo = [], []
    for j in range(9):
        z = 1.02 - 0.80 * j / 8; row = []
        for i in range(7): u = -1 + i / 3; row.append(skirt((0.40 - 0.05 * j / 8) * u + 0.02, z - (0.045 * (1 - abs(u)) if j == 8 else 0), 0.012 + 0.006 * sn_(u * 5 + j * 0.5))); fo.append(0.8 * sn_(u * 5 + j * 0.5))
        grid.append(row)
    STOLE = grid; bones(sheet(grid, fo, "accentcloth", 0.010), leg)

    # ================ the trunk: a white bodice, a steel breastplate, a belt ================
    module("Body")
    TR = [(1.020, 0.134, 0.114, 0.0), (1.070, 0.128, 0.106, 0.0), (1.140, 0.134, 0.110, 0.0), (1.230, 0.152, 0.126, -0.002), (1.320, 0.162, 0.122, 0.0), (1.385, 0.142, 0.100, 0.0), (1.430, 0.075, 0.075, 0.0), (1.480, 0.060, 0.062, 0.0)]
    ride(fold(ath_loft([[round_(TR, 2 * math.pi * i / 20, r[0]) for i in range(20)] for r in TR], "slinen"), [0.0] * (20 * len(TR))), "chest")
    module("Chest")
    PLATE = [(1.340, 0.168, 0.138, 0.0), (1.290, 0.176, 0.158, 0.0), (1.235, 0.172, 0.160, 0.0), (1.170, 0.152, 0.136, 0.0), (1.110, 0.142, 0.122, 0.0), (1.075, 0.146, 0.128, 0.0)]
    rings = []
    for j, r in enumerate(PLATE):
        ring = []
        for i in range(24):
            q = 2 * math.pi * i / 24; p = round_(PLATE, q, r[0]); bust = 0.016 * (0.3, 0.9, 1.0, 0.4, 0, 0)[j] * max(0.0, 1 - ((abs(p.x) - 0.075) / 0.05) ** 2) * (cs(q) > 0.2); keel = 0.012 * max(0.0, cs(q)) ** 40
            p.y -= bust + keel
            if j == 0: p.z += 0.035 * abs(sn_(q)) ** 2 - 0.03 * max(0.0, cs(q)) ** 6
            ring.append(p)
        rings.append(ring)
    ride(ath_loft([[V_((p.x * 0.93, p.y * 0.93, p.z - 0.01)) for p in rings[0]]] + rings + [[V_((p.x * 0.9, p.y * 0.9, p.z + 0.01)) for p in rings[-1]]], "ssteel"), "chest")
    for z0, z1, out in ((1.090, 1.030, 0.010), (1.050, 0.985, 0.018)):   # two lames at the waist
        ride(ath_loft([[skirt(2 * math.pi * i / 20, z, o_) if z < 1.06 else round_(PLATE, 2 * math.pi * i / 20, z, o_) for i in range(20)] for z, o_ in ((z0, out - 0.012), (z0, out), (z1, out + 0.012), (z1 - 0.004, out + 0.004))], "ssteel"), "chest+pelvis" if z0 > 1.06 else "pelvis")
    B_ = [skirt(2 * math.pi * i / 24, 1.010 - 0.014 * cs(2 * math.pi * i / 24), 0.034) for i in range(25)]; ride(ribbon(B_, Z, 0.044, 0.014, "sleather"), "pelvis")
    bf = skirt(0.0, 0.998, 0.040); ride(slab(bf, (0.070, 0.016, 0.052), (X, V_((0, 1, 0)), Z), "sbrass", 0.006), "pelvis"); ride(slab(bf - V_((0, 0.007, 0)), (0.040, 0.012, 0.030), (X, V_((0, 1, 0)), Z), "sdark", 0.003), "pelvis")

    # ================ the arms, folded ================
    module("Body")
    HANDS = {}
    for s, x in (("L", 1), ("R", -1)):
        module("Body"); sh, el, fi = ARM[s]; d1, d2 = (el - sh).normalized(), (fi - el).normalized(); L1, L2 = (el - sh).length, (fi - el).length
        P_, R_, B2 = [], [], []   # the sleeve: full at the shoulder, gathered above the elbow, into the gauntlet
        for t, r in ((-0.06, 0.030), (0.03, 0.048), (0.20, 0.064), (0.40, 0.068), (0.60, 0.061), (0.80, 0.059), (0.93, 0.054)): P_.append(sh + d1 * (L1 * t)); R_.append(r); B2.append(f"upperarm.{s}")
        P_.append(el - (d2 - d1) * 0.012); R_.append(0.056); B2.append(f"upperarm.{s}+lowerarm.{s}")
        for t, r in ((0.16, 0.052), (0.34, 0.046)): P_.append(el + d2 * (L2 * t)); R_.append(r); B2.append(f"lowerarm.{s}")
        rings, fo = [], []; n = 10
        for i, p in enumerate(P_):
            d = (P_[min(i + 1, len(P_) - 1)] - P_[max(i - 1, 0)]).normalized(); u = (V_((x, 0, 0.3)) - d * V_((x, 0, 0.3)).dot(d)).normalized(); w_ = d.cross(u)
            rings.append([p + (u * cs(2 * math.pi * k / n) + w_ * sn_(2 * math.pi * k / n)) * R_[i] for k in range(n)]); fo += [0.6 * (-1) ** i + 0.3 * (-1) ** k for k in range(n)]
        o = fold(ath_loft(rings, "slinen"), fo)
        at = o.data.attributes.new("bone", 'FLOAT', 'POINT')
        for i, b in enumerate(B2):
            if b not in RIG_BONES: RIG_BONES.append(b)
            for k in range(n): at.data[i * n + k].value = RIG_BONES.index(b) + 1
        # the gauntlet: a flared cuff, a steel sleeve in two lames, an elbow cop
        ride(ath_turned(el, fi, [(L2 * 0.22, 0.048), (L2 * 0.20, 0.068), (L2 * 0.27, 0.066), (L2 * 0.42, 0.054), (L2 * 0.60, 0.049), (L2 * 0.61, 0.054), (L2 * 0.76, 0.046), (L2 * 0.80, 0.040), (L2 * 0.88, 0.034)], "sgaunt", Z, 12), f"lowerarm.{s}")
        e_ = (d1 - d2).normalized(); ride(ath_turned(el - e_ * 0.015, el + e_ * 0.066, [(0.0, 0.066), (0.030, 0.067), (0.058, 0.047), (0.072, 0.022), (0.081, 0.004)], "sgaunt", Z, 10), f"upperarm.{s}+lowerarm.{s}")
        # the hand: not in Body, where the page takes a loose piece by a fist for a thing held (regrip.ts: mitts), to be dropped in a fall
        module("Chest")
        if s == "R":   # a fist round the blade's grip
            g = V_((0.30, 0.0, 1.0)).normalized(); f = (d2 - g * d2.dot(g)).normalized(); b = g.cross(f)
            if b.y > 0: b = -b   # (b: away from her chest)
            ride(slab(fi - f * 0.022, (0.050, 0.058, 0.090), (f, b, g), "sgaunt", 0.013), f"lowerarm.{s}")
            for i in range(4):
                c = fi + g * (0.033 - 0.0225 * i); ride(tube([c + (f * cs(a) + b * sn_(a)) * 0.031 for a in (rad_(q) for q in (140, 80, 20, -40, -95))], [0.0135, 0.0145, 0.0145, 0.0135, 0.011], "sgaunt", 5, 1), f"lowerarm.{s}")
            ride(tube([fi - f * 0.020 + g * 0.030 - b * 0.02, fi + g * 0.050 - b * 0.026 + f * 0.004, fi + g * 0.052 + f * 0.024 - b * 0.004], [0.017, 0.016, 0.012], "sgaunt", 5, 2), f"lowerarm.{s}")
        else:   # laid open on the other forearm
            f = d2; g = V_((0, 0, 1)); g = (g - f * g.dot(f)).normalized(); b = f.cross(g).normalized()
            if b.y > 0: b = -b
            ride(slab(fi - f * 0.006, (0.075, 0.034, 0.080), (f, b, g), "sgaunt", 0.012), f"lowerarm.{s}")
            for i in range(4):
                c = fi + f * 0.028 + g * (0.031 - 0.021 * i); ride(tube([c, c + f * 0.030 + b * 0.002, c + f * 0.058 - b * 0.010, c + f * 0.074 - b * 0.032], [0.0135, 0.0140, 0.0130, 0.0100], "sgaunt", 5, 1), f"lowerarm.{s}")
            ride(tube([fi - f * 0.016 + g * 0.034, fi + f * 0.010 + g * 0.060, fi + f * 0.036 + g * 0.064 - b * 0.012], [0.017, 0.015, 0.011], "sgaunt", 5, 2), f"lowerarm.{s}")
        HANDS[s] = fi

    # ================ the mantlet: the seat colour ================
    MR = [(1.450, 0.092, 0.090, 0.0), (1.425, 0.166, 0.122, 0.004), (1.385, 0.222, 0.142, 0.006), (1.320, 0.248, 0.158, 0.008), (1.230, 0.260, 0.174, 0.012), (1.150, 0.270, 0.190, 0.016)]
    GAPM = (30, 34, 40, 50, 62, 76)
    def mantle(q, j, amp=1.0):
        z, rx, ry, cy = MR[j]; w = sn_(q * 9 + 0.5 * sn_(q * 4)) * (0.0, 0.002, 0.006, 0.011, 0.015, 0.018)[j] * amp; back = max(0.0, -cs(q)); return V_((sn_(q) * (rx + w), cy - cs(q) * (ry + w), z - 0.075 * back * (j / 5) ** 2)), w
    grid, fo = [], []; NM = 37
    for j in range(6):
        row = []
        for i in range(NM):
            q = rad_(GAPM[j] + (360 - 2 * GAPM[j]) * i / (NM - 1)); p, w = mantle(q, j); row.append(p); fo.append(max(-1, min(1, w * 60)))
        grid.append(row)
    def on_arm(p): s = "L" if p.x > 0 else "R"; return f"chest+upperarm.{s}" if abs(p.x) > 0.185 and p.y < 0.09 else "chest"
    module("Accent"); CAPE = grid; CAPE_O = bones(sheet(grid, fo, "accentcloth", 0.010), on_arm)
    module("Coat")
    for e in ([r[0] for r in grid[3:]], [r[-1] for r in grid[3:]]): bones(tube(e, 0.0085, "sveil", 5, 1), on_arm)
    bpy.context.view_layer.update()
    # ---- the white collar on her breast, a brass clasp with her device ----
    grid = []
    for z, out in ((1.462, 0.004), (1.440, 0.008), (1.410, 0.012), (1.380, 0.016), (1.355, 0.020)):
        j = max(0, min(4, sum(z < r[0] for r in MR) - 1)); row = []
        for i in range(13):
            q = rad_(-60 + 120 * i / 12); a = round_([(r[0], r[1], r[2], r[3]) for r in MR], q, max(z, 1.16)); b_ = round_(PLATE, q, z); r_ = max(math.hypot(a.x, a.y), math.hypot(b_.x, b_.y) + 0.012 if z < 1.36 else 0) + out * 0.5
            dn = z - 0.045 * cs(q) ** 2 * (1.462 - z) / 0.107; d = V_((a.x, a.y, 0)).normalized()
            for dz in (-0.012, 0.0, 0.012):   # over the mantlet's edges, folds and all
                ok, h_, _, _ = CAPE_O.ray_cast(V_((d.x * 0.6, d.y * 0.6, dn + dz)), -d)
                if ok and h_.dot(d) > 0: r_ = max(r_, h_.dot(d) + 0.021)
            row.append(V_((d.x * r_, d.y * r_, dn)))
        grid.append(row)
    ride(sheet(grid, [0.0] * 65, "sveil", 0.010), "chest")
    CL = V_((0.0, -0.165, 1.340)); bpy.context.view_layer.update()
    ok, h_, _, _ = MODULES["Coat"][-1].ray_cast(V_((0, -1, 1.340)), V_((0, 1, 0)))
    if ok: CL = h_ + V_((0, -0.008, 0))
    ride(slab(CL, (0.060, 0.018, 0.060), (X, V_((0, 1, 0)), Z), "sbrass", 0.007), "chest")
    # ---- the square tabs at her shoulders ----
    TABS = []
    for x in (1, -1):
        n = V_((x * 0.93, -0.30, 0.34)).normalized(); up = (Z - n * n.z).normalized(); sd = up.cross(n)
        ok, h_, _, _ = CAPE_O.ray_cast(V_((x * 0.225, -0.050, 1.31)) + n * 0.4, -n); c = (h_ if ok else V_((x * 0.25, -0.05, 1.31))) + n * 0.014
        ride(slab(c, (0.140, 0.016, 0.148), (sd, n, up), "stab", 0.006), f"chest+upperarm.{'L' if x > 0 else 'R'}"); TABS.append((c, sd, up, n))
        ride(ribbon([c + up * 0.070 + n * 0.004, c + up * 0.105 - n * 0.020, c + up * 0.150 - n * 0.075], sd, 0.040, 0.010, "sleather"), "chest")

    # ================ the head: a closed visor under a white veil ================
    module("Helmet"); FC = V_((0, -0.012, 1.572))
    prof = [(1.420, 0.050, 0.055), (1.436, 0.070, 0.088), (1.475, 0.086, 0.106), (1.545, 0.095, 0.112), (1.600, 0.095, 0.110), (1.655, 0.082, 0.098), (1.695, 0.050, 0.062), (1.706, 0.015, 0.020)]
    def face(q, z, out=0.0):   # a wedge: drawn out to an edge down its middle
        rx, ry = at_ring([(a, b, c) for a, b, c in prof], z); c_ = cs(q); return V_((sn_(q) * (rx + out), FC.y - c_ * (ry + out) - 0.022 * max(0.0, c_) ** 7 * (1 if z < 1.66 else 0.3), z))
    ath_loft([[face(2 * math.pi * i / 22, z) for i in range(22)] for z, _, _ in prof], "svisor")
    def patch(q0, q1, z0, z1, m, n=3, out=0.004): sheet([[face(q0 + (q1 - q0) * i / (n - 1), z, out) for i in range(n)] for z in (z0, z1)], [0.0] * (2 * n), m, 0.010)
    for x in (1, -1):
        patch(rad_(5) * x, rad_(58) * x, 1.594, 1.572, "sdark", 5)   # the eye slit, a rim over and under it
        for z in (1.601, 1.564): tube([face(rad_(q) * x, z, 0.004) for q in (0, 12, 26, 42, 60)], 0.0062, "svisor", 5, 1)
        for q in (13, 25, 37): patch(rad_(q - 3.4) * x, rad_(q + 3.4) * x, 1.540 - 0.0004 * q, 1.478 + 0.0006 * q, "sdark", 2)   # its breathing slots
    tube([face(0, z, 0.003) for z in (1.655, 1.60, 1.54, 1.48, 1.440)], [0.004, 0.0075, 0.0085, 0.008, 0.005], "svisor", 6, 1)
    # ---- the veil: over the brow, framing the visor, swept back over her shoulders and down her back ----
    module("Coat")
    VR = [(1.748, 0.001, 0.001, 0.001, 0.022, 0), (1.738, 0.056, 0.070, 0.058, 0.020, 0), (1.710, 0.094, 0.126, 0.088, 0.016, 0), (1.672, 0.116, 0.160, 0.110, 0.010, 0.4), (1.648, 0.123, 0.166, 0.116, 0.008, 22), (1.600, 0.127, 0.150, 0.120, 0.008, 42), (1.530, 0.129, 0.128, 0.124, 0.006, 54), (1.470, 0.132, 0.112, 0.128, 0.006, 66),
          (1.415, 0.150, 0.110, 0.138, 0.008, 90), (1.360, 0.166, 0.110, 0.156, 0.012, 112), (1.270, 0.178, 0.110, 0.182, 0.018, 122), (1.150, 0.186, 0.110, 0.206, 0.024, 128)]
    NV = 27; grid, fo = [], []
    for j, (z, rx, rf, rb, cy, gap) in enumerate(VR):
        row = []
        for i in range(NV):
            t = i / (NV - 1); q = rad_(gap + (360 - 2 * gap) * t); amp = 0.0 if j < 6 else (0.004, 0.006, 0.009, 0.012, 0.015, 0.018)[j - 6]; w = sn_(t * math.pi * 2 * 5.5 + 0.9) * amp
            f = rf if cs(q) > 0 else rb; p = V_((sn_(q) * (rx + w), cy - cs(q) * (f + w), z + (0.010 * sn_(t * 23) if j == 11 else 0)))
            if z < 1.46:   # clear of the mantlet under it
                m_ = round_(MR, q, max(z, 1.15)); need = math.hypot(m_.x, m_.y) + 0.026 - math.hypot(p.x, p.y)
                if z > 1.15 and need > 0: h = V_((p.x, p.y, 0)).normalized(); p += h * need
            row.append(p); fo.append(max(-1, min(1, w * 55)))
        grid.append(row)
    VEIL = grid; bones(sheet(grid, fo, "sveil", 0.011, "slining"), lambda p: "head" if p.z > 1.45 else ("chest+head" if p.z > 1.38 else "chest"))
    band = [face(rad_(q), 1.630 + 0.004 * abs(q) / 60, 0.012) for q in range(-75, 76, 15)]; ride(ribbon(band, Z, 0.050, 0.012, "sveil"), "head")
    BR = face(0, 1.632, 0.024); ride(slab(BR, (0.040, 0.014, 0.046), (X, V_((0, 1, 0)), Z), "sbrass", 0.005), "head")

    # ================ at her hips ================
    module("Hip"); TAS = []
    for x in (1, -1):   # tiers of plate, each hung from the one over it
        for j, (z0, z1, out, a0, a1) in enumerate(((1.000, 0.855, 0.020, 40, 122), (0.872, 0.790, 0.026, 38, 124), (0.806, 0.724, 0.032, 37, 125), (0.740, 0.655, 0.038, 36, 126))):
            n = 7 if j else 6; zs = (z0, z1) if j else (z0, (z0 + z1) / 2, z1); grid = []
            for zz in zs:
                t = (z0 - zz) / (z0 - z1); grid.append([skirt(rad_(a0 + (a1 - a0) * i / (n - 1)) * x, zz - (0.018 * abs(2 * i / (n - 1) - 1) ** 3 * -1 * t), out + 0.013 * t) for i in range(n)])
            ride(sheet(grid, [0.0] * (n * len(zs)), "ssteel", 0.012), "pelvis" if not j else f"pelvis+upperleg.{'L' if x > 0 else 'R'}"); TAS.append((z0, z1))
    # a slack second belt, low to her right, with the medical case; two rolls of bandage strapped on its lid
    S_ = []
    for i in range(29):
        q = 2 * math.pi * i / 28; S_.append(skirt(q, 0.932 - 0.032 * cs(q + rad_(125)), 0.026 + 0.012 * sn_(q) ** 2))
    ride(ribbon(S_, Z, 0.034, 0.012, "sleather"), "pelvis")
    qc = rad_(-140); n = V_((sn_(qc), -cs(qc), 0)); sd = Z.cross(n); CS = skirt(qc, 0.835, 0.058); CA = (sd, n, Z)
    def K(a, b, c): return CS + sd * a + n * b + Z * c
    hip = "pelvis"
    ride(slab(CS, (0.190, 0.090, 0.130), CA, "scase", 0.010), hip); ride(slab(K(0, 0.004, 0.062), (0.204, 0.106, 0.044), CA, "scase", 0.010), hip)
    ride(slab(K(0, 0.047, -0.016), (0.082, 0.010, 0.072), CA, "sroll", 0.004), hip)
    for a in (-0.066, 0.066): ride(ribbon([K(a, -0.045, 0.110), K(a, 0.030, 0.112), K(a, 0.062, 0.080), K(a, 0.060, 0.030), K(a, 0.052, -0.030)], sd, 0.022, 0.008, "sleather"), hip); ride(slab(K(a, 0.062, 0.020), (0.030, 0.012, 0.024), CA, "sbrass", 0.003), hip)
    ride(ath_turned(K(-0.080, 0.008, 0.112), K(0.080, 0.008, 0.112), [(0.0, 0.012), (0.0, 0.032), (0.076, 0.033), (0.080, 0.028), (0.084, 0.033), (0.160, 0.032), (0.160, 0.012)], "sroll", n, 9), hip)
    # the breathing canister at her left, behind the plates
    qc2 = rad_(143); n2 = V_((sn_(qc2), -cs(qc2), 0)); TN = skirt(qc2, 0.845, 0.058)
    ride(ath_turned(TN - Z * 0.085, TN + Z * 0.085, [(0.0, 0.040), (0.0, 0.050), (0.012, 0.052), (0.018, 0.047), (0.128, 0.047), (0.134, 0.053), (0.160, 0.053), (0.170, 0.036), (0.170, 0.010)], "stin", n2, 12), hip)
    ride(ribbon([TN - n2 * 0.020 + Z * 0.108, TN + n2 * 0.026 + Z * 0.092, TN + n2 * 0.055 + Z * 0.066, TN + n2 * 0.053, TN + n2 * 0.050 - Z * 0.075], Z.cross(n2), 0.026, 0.008, "sleather"), hip)
    module("Body")
    for s, x in (("L", 1), ("R", -1)):   # her toes, under the hem
        g = V_((0.085 * x, -0.055 if x > 0 else -0.035, 0)); f = V_((0.22 * x, -1, 0)).normalized(); tr = f.cross(Z)
        rows = [[g + f * y + tr * (w * math.copysign(abs(cs(q)) ** 0.7, cs(q))) + Z * (h * max(0.0, sn_(q)) ** 0.8) for q in (math.pi * i / 6 for i in range(7))] for y, w, h in ((0.06, 0.044, 0.09), (0.16, 0.048, 0.070), (0.235, 0.046, 0.056), (0.275, 0.030, 0.038), (0.285, 0.012, 0.018))]
        ride(ath_loft(rows, "sboot"), f"lowerleg.{s}")

    # ================ the paint ================
    C = psx_palette(ink="0c0a0a", linen="8f8772", linend="645c4b", linenl="aaa28c", veil="9a927e", veild="6e6656", veill="b6ae9a", lining="6a1814", liningd="3c0e0c", steel="43474c", steeld="282b2f", steell="646a70", rust="6a3e22", hide="54341f", hided="2f1d10", hidel="7a5432",
                    brass="9a7630", brassd="5e4418", brassl="d6b45e", red="6c1410", redd="420c0a", redl="82201a", cream="b0a584", mud="4a3626", mudd="2c2018", blood="420c0a", bloodd="280706", tin="4c5638", tind="333a26", tinl="66724a", boot="2a221c", bootd="181310", bootl="443830")
    def lit(c, n, ao, metal=False, p=None): return psx_lit(c, n, ao, metal, 0.0, p, C["mud"])
    def tone(k, n, ao, p, metal=False, hi=0.5, lo=-0.25): s_ = n.dot(PSX_LIGHT); return lit(C[k + "l"] if s_ > hi else (C[k] if s_ > lo else C[k + "d"]), n, ao, metal, p)
    def bars(u, v, k=1.0): return abs(v) < 0.044 * k and 0.010 * k < abs(u + v * 0.45) < 0.030 * k   # her device: two slanting bars
    SPOTS = [(0.17, 0.60, 0.050), (0.205, 0.50, 0.040), (0.165, 0.44, 0.030), (0.15, 0.72, 0.026), (-0.165, 0.56, 0.044), (-0.135, 0.46, 0.028), (-0.20, 0.40, 0.034), (0.23, 0.34, 0.032), (-0.13, 0.64, 0.022)]
    def spilt(p):   # old blood in broad gouts down the front, running
        e = 0.016 * _nz.noise(p * 26) + 0.010 * _nz.noise(p * 60); return p.y < 0.02 and any(math.hypot(p.x - x, (p.z - z) * (0.45 if p.z < z else 1.0)) + e < r for x, z, r in SPOTS)
    def f_skirt(p, n, ao):
        g = _nz.noise(p * V_((9, 9, 5)) + V_((2, 7, 1))) * 0.13 + _nz.noise(p * V_((30, 30, 12))) * 0.035
        if p.z < 0.085 + g * 0.5: return tone("mud", n, ao, p, lo=-0.1) if n.dot(PSX_LIGHT) < 0.5 else lit(C["mud"], n, ao, p=p)
        if spilt(p): return lit(C["blood"], n, ao, p=p)
        c = C["linenl"] if n.dot(PSX_LIGHT) > 0.45 else (C["linen"] if n.dot(PSX_LIGHT) > -0.2 else C["linend"])
        k = (0.36 + g - p.z) / 0.30
        return lit(c.lerp(C["mud"], max(0.0, min(0.72, k))), n, ao, p=p)
    def f_linen(p, n, ao): return tone("linen", n, ao, p, hi=0.42)
    def f_veil(p, n, ao):
        if p.z < 1.19 and _nz.noise(p * V_((14, 14, 8))) > 0.0: return lit(C["veil"].lerp(C["mud"], 0.45), n, ao, p=p)
        return tone("veil", n, ao, p, hi=0.40)
    def f_steel(p, n, ao):
        for z0, z1 in ((z, z_) for z, z_ in TAS[:4]):
            if p.z < 1.0 and abs(p.z - z1) < 0.012: return tone("steel", n, ao, p, True, hi=-0.4)
        if _nz.noise(p * V_((22, 22, 13))) > 0.44: return lit(C["rust"].lerp(C["steel"], 0.35), n, ao, p=p)
        if p.z > 1.10 and abs(p.z - 1.112) < 0.008: return lit(C["steeld"], n, ao, p=p)
        return tone("steel", n, ao, p, True, hi=0.42)
    def f_gaunt(p, n, ao):
        s = min(HANDS, key=lambda k: segd(p, ARM[k][1], ARM[k][2])[0]); t = (p - ARM[s][1]).dot((ARM[s][2] - ARM[s][1]).normalized()) / (ARM[s][2] - ARM[s][1]).length
        if _nz.noise(p * 22 + V_((3, 1, 8))) + (t - 0.80) * 1.3 > 0.12: return lit(C["blood"] if n.dot(PSX_LIGHT) > -0.1 else C["bloodd"], n, ao, p=p)
        return tone("steel", n, ao, p, True, hi=0.42)
    def f_visor(p, n, ao):
        if p.z < 1.468 and _nz.noise(p * 30) > 0.0: return lit(C["blood"].lerp(C["steeld"], 0.4), n, ao, p=p)
        return tone("steel", n, ao, p, True, hi=0.35)
    def f_brass(p, n, ao):
        if (p - CL).length < 0.05 and n.y < -0.7 and abs((p.x - CL.x) + (p.z - CL.z) * 0.6) < 0.008: return lit(C["brassd"], n, ao, p=p)   # one bar across the clasp
        return tone("brass", n, ao, p, True)
    def f_tab(p, n, ao):
        c, sd_, up, n_ = min(TABS, key=lambda t: (t[0] - p).length); q = p - c; u, v = q.dot(sd_), q.dot(up)
        if n.dot(n_) > 0.6:
            if max(abs(u) / 0.070, abs(v) / 0.074) > 0.82: return lit(C["cream"], n, ao, p=p)
            if bars(u, v): return lit(C["cream"], n, 1.0, p=p)
        return tone("red", n, ao, p, hi=0.75)
    def f_case(p, n, ao):
        q = p - CS; u, v = abs(q.dot(sd)), q.z
        if n.dot(Vector((sn_(qc), -cs(qc), 0))) > 0.6 and v < 0.04 and (u > 0.083 or v < -0.053): return lit(C["hidel"], n, ao, p=p)
        return lit(C["hided"], n, ao, p=p) if _nz.noise(p * 40) > 0.5 else tone("hide", n, ao, p)
    def f_roll(p, n, ao):
        q = p - CS; u = q.dot(sd)
        if q.z < 0.05: return lit(C["red"], n, ao, p=p) if abs(u + (q.z + 0.016) * 0.6) < 0.012 else tone("veil", n, ao, p)
        if n.dot(sd) ** 2 > 0.5: return lit(C["veild"], n, ao, p=p) if int((q - n * q.dot(n)).length * 160) % 2 else lit(C["veil"], n, ao, p=p)
        return tone("veil", n, ao, p) if (u * 40) % 1.0 > 0.2 else lit(C["veild"], n, ao, p=p)
    def f_tin(p, n, ao): return lit(C["tind"], n, ao, p=p) if n.z > 0.7 and int(math.atan2(p.x - TN.x, p.y - TN.y) * 2) % 2 else (lit(C["cream"], n, ao, p=p) if abs(p.z - TN.z - 0.030) < 0.008 else tone("tin", n, ao, p, True))
    FN = dict(slinen=f_linen, sskirt=f_skirt, sveil=f_veil, slining=(lambda p, n, ao: lit(C["lining"] if _nz.noise(p * V_((12, 12, 3))) > -0.1 else C["liningd"], n, ao, p=p)), ssteel=f_steel, sgaunt=f_gaunt, svisor=f_visor, sdark=(lambda p, n, ao: C["ink"]),
              sleather=(lambda p, n, ao: tone("hide", n, ao, p)), sbrass=f_brass, stab=f_tab, scase=f_case, sroll=f_roll, stin=f_tin, sboot=(lambda p, n, ao: tone("boot", n, ao, p)))
    def paint(m, p, n, ao, tx, ty): return FN[m.split(".")[0]](p, n, ao)
    PAINT = paint


RAGDOLL.add("battlefield-sister")
