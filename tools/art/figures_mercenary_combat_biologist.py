# The Combat Biologist, a mercenary of the Principality and the Sultanate (32 mm, 2026-12-30). Run by make_figures.py in its own names, after
# figures_pilgrims_anti_tank_hunter.py (whose ath_mesh, ath_loft and ath_turned it uses). It takes the place of the first one in figures_sultanate.py.
#
# On the owner's references, cues only: a stooped surgeon in a hooded, sealed suit, a great domed visor over a breather, hoses, a tank, a long polearm.
# This project's own: the oilskin is old mustard under a black rubber apron, stiff with blood at its foot; the visor is dark glass with a lamp burning
# low inside it, in a heavy brass ring; and the tank is the one bold thing on the back, a bell jar as tall as his trunk, lit from within, with the horned
# skull and curled spine of his last prize hanging in it. The seat colour is his shoulder cape. Empty hands: the page gives him his surgeon's glaive
# (weapons_biologist.py, web/src/anim/loadout.ts). No man's body is in it: every part is laid over joints set here and names the bone it rides.


def combat_biologist():
    global BODY_BUDGET, TEX_SIZES, PAINT, NECK, HIPS, HEAD_AXIS, JOINTS
    BODY_BUDGET = 9000; TEX_SIZES = {**{n_: 512 for n_ in ("Body", "Accent", "Helmet", "Chest", "Back", "Robe", "Hip")}, "density": 420}
    from mathutils import noise as _nz
    V_ = Vector; Z = V_((0, 0, 1)); FR = V_((0, -1, 0)); cs, sn, rad = math.cos, math.sin, math.radians
    for k_, c_ in dict(bsuit="8a7038", blining="2a2620", brubber="24262a", bapron="2c2c30", bbrass="8a6a30", biron="4b4a48", bvisor="20343a", bjar="8fae3a", bleather="4a301e", bboot="26241f", bhose="1f2022", bsteel="7a7c7c", bbind="a08e64", bwrap="9a8a66").items(): M[k_] = mat(k_, c_, 0.3, 18)
    M.setdefault("accent", mat("accent", "808080"))
    def lean(z): return -0.085 * (max(0.0, z - 0.98) / 0.62) ** 1.25   # he stoops: how far ahead his trunk is at a height
    JOINTS = {}   # ---- the joints ----
    for s, x in (("L", 1), ("R", -1)):
        JOINTS.update({f"upperarm01.{s}": V_((0.245 * x, lean(1.46), 1.465)), f"lowerarm01.{s}": V_((0.350 * x, -0.030, 1.180)), f"wrist.{s}": V_((0.345 * x, -0.185, 0.965)),
                       f"upperleg01.{s}": V_((0.105 * x, 0.0, 0.95)), f"lowerleg01.{s}": V_((0.130 * x, -0.02 - 0.05 * x, 0.52)), f"foot.{s}": V_((0.145 * x, 0.02 - 0.085 * x, 0.09))})
    J = JOINTS; NECK = V_((0, -0.070, 1.550)); HIPS = V_((0, 0, 0.95)); HEAD_AXIS = Z.copy(); HC = V_((0, -0.130, 1.728))
    RIG_PTS.update({k: v.copy() for k, v in J.items()}); RIG_PTS.update(neck=NECK.copy(), headtop=V_((0, -0.12, 1.90)), hips=HIPS.copy())
    # ---- shapes ----
    def bones(o, f):   # each point's own bone
        for b in {f(v.co) for v in o.data.vertices}:
            if b not in RIG_BONES: RIG_BONES.append(b)
        at = o.data.attributes.new("bone", 'FLOAT', 'POINT')
        for v, d in zip(o.data.vertices, at.data): d.value = RIG_BONES.index(f(v.co)) + 1
        return o
    def leg(p):
        s = "L" if p.x > 0 else "R"; k = "upperleg" if p.z > 0.52 else "lowerleg"
        return f"{k}.L+{k}.R" if abs(p.x) < 0.05 else f"{k}.{s}"
    def hung(p): return "chest" if p.z > 1.18 else ("chest+pelvis" if p.z > 1.06 else ("pelvis" if p.z > 0.90 else leg(p)))
    def sheet(grid, m, thick, inner=None):   # rows of points, its thickness inward, one closed piece; inner: the lining's stuff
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
        return o
    def tube(pts, r, m, sides=7, sm=3):   # one smooth pipe through points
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
    def slab(c, size, ax, m, bev=0.008):   # a block with chamfered edges along the axes ax
        import bmesh as _bm
        bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object
        for v in o.data.vertices: v.co = c + ax[0] * (v.co.x * size[0]) + ax[1] * (v.co.y * size[1]) + ax[2] * (v.co.z * size[2])
        o.data.update(); bm = _bm.new(); bm.from_mesh(o.data); _bm.ops.recalc_face_normals(bm, faces=bm.faces)
        _bm.ops.bevel(bm, geom=list(bm.edges), offset=bev, segments=1, affect='EDGES'); bm.to_mesh(o.data); bm.free(); return add(o, m)
    def between(rows, z):   # a table of heights (falling), read at z
        z = max(rows[-1][0], min(rows[0][0], z))
        for a, b in zip(rows, rows[1:]):
            if b[0] <= z <= a[0]: t = (a[0] - z) / (a[0] - b[0]); return [u + (v - u) * t for u, v in zip(a, b)]
    XYZ = (V_((1, 0, 0)), V_((0, 1, 0)), Z)

    # ================ the trunk: a loose sealed suit, bloused over the belt ================
    TR = [(1.60, 0.100, 0.100, 0.100), (1.555, 0.165, 0.130, 0.130), (1.49, 0.215, 0.165, 0.155), (1.40, 0.228, 0.186, 0.168), (1.28, 0.226, 0.196, 0.172), (1.16, 0.222, 0.196, 0.170), (1.075, 0.226, 0.194, 0.172), (1.03, 0.200, 0.170, 0.155), (0.94, 0.200, 0.170, 0.158)]
    def trunk(q, z, out=0.0):   # q: round from the front to its left
        _, rx, rf, rb = between(TR, z); c = cs(q); return V_((sn(q) * (rx + out), lean(z) - c * ((rf if c > 0 else rb) + out), z))
    module("Chest"); N = 24; rings = []
    for z, *_r in TR: rings.append([trunk(2 * math.pi * i / N, z, 0.007 * sn(i * 2.6 + z * 21) if 1.05 < z < 1.5 else 0) for i in range(N)])
    ride(ath_loft(rings, "bsuit"), "chest")
    module("Hip")
    ride(ath_loft([[trunk(2 * math.pi * i / N, z, o_) for i in range(N)] for z, o_ in ((1.062, 0.0), (1.058, 0.036), (0.990, 0.040), (0.986, 0.004))], "bleather", (False, False)), "pelvis")

    # ================ the coat's skirts, open before his legs ================
    SK = [(1.03, 0.200, 0.172, 0.0), (0.90, 0.232, 0.206, 0.007), (0.72, 0.270, 0.246, 0.016), (0.54, 0.304, 0.282, 0.024), (0.44, 0.322, 0.302, 0.028), (0.345, 0.336, 0.318, 0.032)]
    def skirt(q, z, out=0.0, dp=1.0): _, rx, ry, d = between(SK, z); w = sn(q * 7 + 1.4 * (1 - z)) * d * dp; return V_((sn(q) * (rx + w + out), -cs(q) * (ry + w + out) + 0.012, z))
    module("Robe"); NC = 43; grid = []
    for j, (z, *_r) in enumerate(SK):
        row = []; g = 6 + 30 * (j / 5) ** 1.1
        for i in range(NC): t = i / (NC - 1); p = skirt(rad(g + (360 - 2 * g) * t), z); p.z += (0.10 * max(0.0, 1 - min(t, 1 - t) / 0.10) ** 1.5 + 0.05 * abs(_nz.noise(V_((i * 0.8, 2, 7)))) + (0.016 if i % 3 == 0 else 0)) if j == 5 else 0; row.append(p)
        grid.append(row)
    bones(sheet(grid, "bsuit", 0.012, "blining"), lambda p: "pelvis" if p.z > 0.92 else leg(p))

    # ================ the rubber apron: throat to shin, over coat and suit ================
    AP = [(1.450, 27, 0.014), (1.415, 34, 0.017), (1.30, 45, 0.016), (1.17, 50, 0.018), (1.075, 50, 0.020), (1.045, 48, 0.012), (1.00, 48, 0.012), (0.93, 45, 0.022), (0.84, 41, 0.028), (0.72, 36, 0.034), (0.60, 32, 0.038), (0.525, 29, 0.040)]
    module("Chest"); grid = []
    for z, h, o_ in AP:
        grid.append([])
        for i in range(11): u = i / 5 - 1; q = rad(h * u); zz = z + (0.035 * abs(u) ** 3 if z < 0.55 else 0); grid[-1].append(trunk(q, zz, o_) if z > 0.99 else skirt(q, zz, o_ + 0.008 * cs(u * 7) * (1 - z), 0.35))
    bones(sheet(grid, "bapron", 0.013), hung)
    hem = [[skirt(rad(29 * u), 0.525 + 0.035 * abs(u) ** 3, 0.046 + 0.008 * cs(u * 7) * 0.475, 0.35) for u in (i / 5 - 1 for i in range(11))]]
    for x in (1, -1):   # its edge is bound in pale hide, down each side and round the foot
        pts = [skirt(rad(h * x), z, o_ + 0.004 + 0.008 * cs(7) * (1 - z), 0.35) + (Z * 0.035 if z < 0.55 else Z * 0) for z, h, o_ in AP if z < 0.95]; bones(ribbon(pts, FR.cross(Z), 0.026, 0.020, "bbind"), hung)
    bones(ribbon(hem[0], Z, 0.030, 0.020, "bbind"), leg)
    # one broad band round chest and tank, and its buckle
    BZ = 1.255
    ride(ath_loft([[trunk(2 * math.pi * i / N, z, o_) for i in range(N)] for z, o_ in ((BZ + 0.030, 0.0), (BZ + 0.028, 0.030), (BZ - 0.028, 0.030), (BZ - 0.030, 0.0))], "bleather", (False, False)), "chest")
    ride(slab(trunk(0, BZ, 0.034), (0.090, 0.022, 0.078), XYZ, "bbrass", 0.010), "chest"); ride(slab(trunk(0, BZ, 0.046), (0.044, 0.016, 0.034), XYZ, "brubber", 0.005), "chest")
    module("Hip"); ride(slab(trunk(0, 1.024, 0.044), (0.084, 0.022, 0.070), XYZ, "bbrass", 0.010), "pelvis")
    # his instruments: a roll at the right hip, three steel handles standing out of it
    q = rad(-62); nrm = V_((sn(q), -cs(q), 0)); acr = Z.cross(nrm).normalized(); AX = (acr, nrm, Z); KC = skirt(q, 0.900, 0.050, 0.0); pb = "pelvis"
    ride(slab(KC, (0.160, 0.062, 0.190), AX, "bleather", 0.014), pb); ride(ribbon([KC + Z * 0.09, trunk(q, 1.03, 0.042)], acr, 0.07, 0.012, "bleather"), pb)
    for x, h, r in ((-0.048, 0.060, 0.0150), (0.0, 0.088, 0.0165), (0.048, 0.048, 0.0150)):
        a = KC + acr * x + nrm * 0.022 + Z * 0.070; ride(ath_turned(a, a + Z, [(0, r * 0.8), (h * 0.5, r * 0.75), (h, r), (h + 0.022, r), (h + 0.030, r * 0.5)], "bsteel", nrm, 7), pb)

    # ================ the arms, and rubber gauntlets to the elbow ================
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"; U, F = (el - sh).length, (wr - el).length; d = (wr - el).normalized(); O = V_((x, 0, 0.15)).normalized()
        FISTS[s] = (wr + d * 0.045, d)
        ride(ath_turned(sh, el, [(-0.040, 0.030), (-0.025, 0.062), (0.02, 0.084), (0.10, 0.092), (0.17, 0.088), (0.23, 0.092), (U + 0.02, 0.080), (U + 0.05, 0.050)], "bsuit", O, 12), ua)
        ride(ath_turned(el, wr, [(-0.030, 0.050), (-0.025, 0.086), (0.0, 0.098), (0.014, 0.100), (0.030, 0.088), (0.060, 0.076), (F - 0.07, 0.056), (F - 0.02, 0.050), (F + 0.01, 0.044)], "brubber", O, 12), la)
        back = (V_((x, 0.15, 0)) - d * V_((x, 0.15, 0)).dot(d)).normalized(); side = d.cross(back).normalized(); w = wr
        def ring(t, wide, deep, off=0.0): return [w + d * t + back * (off + deep * math.copysign(abs(cs(q)) ** 0.6, cs(q))) + side * (wide * math.copysign(abs(sn(q)) ** 0.6, sn(q))) for q in (2 * math.pi * i / 8 for i in range(8))]
        ride(ath_loft([ring(-0.03, 0.040, 0.036), ring(0.012, 0.050, 0.038), ring(0.058, 0.060, 0.042, 0.004), ring(0.092, 0.056, 0.034, 0.002)], "brubber"), la)
        for i in range(4):
            c = w + side * ((i - 1.5) * 0.0290); kn = c + d * (0.098 - 0.004 * abs(i - 1.5)) + back * 0.018
            ride(tube([kn - d * 0.012, kn + d * 0.016 - back * 0.008, kn + d * 0.012 - back * 0.046, kn - d * 0.022 - back * 0.058], 0.0195, "brubber", 5, 1), la)
        fw = 1 if side.y < 0 else -1; th = w + d * 0.036 + side * (0.054 * fw); ride(tube([th - d * 0.01, th + d * 0.030 - back * 0.018, th + d * 0.052 - back * 0.046 - side * (0.012 * fw)], 0.0175, "brubber", 5, 1), la)
        # ---- waders and boots ----
        hp, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; ul, ll = f"upperleg.{s}", f"lowerleg.{s}"; S = (an - kn).length; T = (kn - hp).length; toe = V_((0.30 * x, -1, 0)).normalized()
        ride(ath_turned(hp, kn, [(0.0, 0.085), (0.10, 0.098), (T, 0.080), (T + 0.05, 0.055)], "bwrap", toe, 9), ul)
        ride(ath_turned(kn, an, [(-0.07, 0.050), (-0.03, 0.086), (0.0, 0.084), (0.10, 0.082), (S * 0.62, 0.072)], "bwrap", toe, 10), ll)
        ride(ath_turned(kn, an, [(S * 0.50, 0.070), (S * 0.50, 0.092), (S * 0.58, 0.094), (S * 0.62, 0.084), (S * 0.80, 0.072), (S + 0.03, 0.066)], "bboot", toe, 10), ll)
        g = V_((an.x, an.y, 0)); tr = toe.cross(Z)
        def sole(y, wd, h): return [g + toe * y + tr * (wd * math.copysign(abs(cs(q)) ** 0.7, cs(q))) + Z * (h * max(0.0, sn(q)) ** 0.8) for q in (math.pi * i / 6 for i in range(7))]
        ride(ath_loft([sole(*r) for r in ((-0.100, 0.042, 0.060), (-0.088, 0.062, 0.115), (0.0, 0.066, 0.150), (0.055, 0.068, 0.125), (0.115, 0.074, 0.098), (0.180, 0.072, 0.082), (0.225, 0.052, 0.062), (0.245, 0.024, 0.030))], "bboot"), ll)

    # ================ the head: hood, brass ring, dome, breather ================
    module("Helmet"); TILT = rad(-7); ax = V_((0, -cs(TILT), sn(TILT))); up = V_((0, sn(TILT), cs(TILT))); NH = 18   # he looks a little down
    def at(t, a, b, q, dz=0.0): return HC + ax * t + V_((1, 0, 0)) * (a * sn(q)) + up * (b * cs(q) + dz)   # q: from the top round
    def cowl(t, a, b, dz=0.0, brow=0.0, wob=0.0, peak=0.0): return [at(t + brow * max(0.0, cs(q)) ** 1.5, a * (1 + wob * sn(5 * q + t * 30)), b * (1 + wob * sn(5 * q + t * 30)) * (1 + peak * max(0.0, cs(q)) ** 6), q, dz) for q in (2 * math.pi * i / NH for i in range(NH))]
    def hoop(t, a, b, dz=0.0, wob=0.0): return [at(t, a * (1 + wob * sn(3 * q + t * 40)), b * (1 + wob * sn(3 * q + t * 40)), q, dz) for q in (2 * math.pi * i / NH for i in range(NH))]
    ath_loft([cowl(0.060, 0.128, 0.142, 0, 0.055), cowl(0.080, 0.150, 0.164, 0, 0.060, 0.0, 0.05), cowl(0.050, 0.163, 0.176, 0.002, 0.045, 0.012, 0.10), cowl(-0.010, 0.166, 0.182, 0.006, 0.02, 0.03, 0.16), cowl(-0.080, 0.156, 0.172, 0.014, 0, 0.045, 0.20), cowl(-0.145, 0.126, 0.142, 0.026, 0, 0.05, 0.24),
              cowl(-0.205, 0.084, 0.098, 0.048, 0, 0.04, 0.22), cowl(-0.255, 0.046, 0.052, 0.058), cowl(-0.290, 0.014, 0.016, 0.040)], "bsuit")   # its peak sags behind
    ring_ = [(0.066, 0.122), (0.100, 0.123), (0.110, 0.130), (0.106, 0.142), (0.088, 0.147), (0.070, 0.142)]; ath_loft([hoop(t, r, r * 1.09) for t, r in ring_], "bbrass", (False, False))
    for k in range(8):   # its bolts
        q = 2 * math.pi * (k + 0.5) / 8; c = at(0.106, 0.134, 0.146, q); ath_turned(c, c + ax, [(-0.006, 0.012), (0.008, 0.012), (0.013, 0.005)], "bbrass", up, 6)
    ath_loft([hoop(0.088 + 0.118 * sn(e), 0.124 * cs(e), 0.135 * cs(e), 0.012 * sn(e)) for e in (rad(a) for a in (0, 18, 36, 54, 70, 84))], "bvisor")
    KL = [at(0.092 + 0.118 * sn(e) + 0.004, 0, 0.137 * cs(e), 0, 0.012 * sn(e)) for e in (rad(a) for a in (4, 22, 42, 64, 86))]; KL += [at(0.092 + 0.118 * sn(e) + 0.004, 0, -0.137 * cs(e), 0, 0.012 * sn(e)) for e in (rad(a) for a in (66, 46, 28))]
    ribbon(KL, V_((1, 0, 0)), 0.026, 0.020, "bbrass")   # a brass keel parts the glass in two
    bd = (ax * 0.86 - Z * 0.51).normalized(); bc = HC + ax * 0.125 - up * 0.112   # the breather: a snout with a drum either side
    ath_turned(bc - bd * 0.03, bc + bd, [(0.0, 0.074), (0.060, 0.070), (0.066, 0.056), (0.095, 0.054), (0.100, 0.066), (0.146, 0.066), (0.156, 0.052), (0.157, 0.006)], "biron", up, 12)
    for x in (1, -1):
        c = bc + bd * 0.034 + V_((0.050 * x, 0, 0.004)); dd = V_((x, -0.45, 0.0)).normalized(); ath_turned(c, c + dd, [(0.0, 0.036), (0.024, 0.036), (0.026, 0.050), (0.062, 0.050), (0.070, 0.034)], "bbrass", up, 10)
    # ================ the seat colour: a shoulder cape, shut at the throat ================
    module("Accent"); CP = [(1.640, 0.120, 0.115, 0.0), (1.606, 0.180, 0.158, 0.003), (1.572, 0.270, 0.190, 0.005), (1.515, 0.352, 0.222, 0.009), (1.430, 0.392, 0.246, 0.015), (1.335, 0.410, 0.262, 0.022)]; NM = 45; grid = []
    for j, (z, rx, ry, d) in enumerate(CP):
        row = []
        for i in range(NM):
            q = 2 * math.pi * i / (NM - 1) + 1e-4; w = d * sn(q * 11 + 0.6 * sn(q * 3)); c = cs(q); rag = 0.020 * abs(_nz.noise(V_((i * 0.7, 3, 3)))) if j == 5 else 0; high = 0.040 * abs(sn(q)) ** 3 * (j / 5) + 0.05 * max(0, -c) ** 2 * (j / 5)
            row.append(V_((math.copysign(abs(sn(q)) ** 0.86, sn(q)) * (rx + w), lean(z) - math.copysign(abs(c) ** 0.80, c) * (ry + w + (0.006 if c > 0 else -0.018)), z + rag + high)))
        grid.append(row)
    def caped(p): s = "L" if p.x > 0 else "R"; return f"chest+upperarm.{s}" if abs(p.x) > 0.255 else "chest"
    CAPE = bones(sheet(grid, "accentcloth", 0.012), caped)

    module("Chest"); grid = []   # the hood's own skirt of oilskin lies over it, in folds, cut to a point behind
    for j, (z, rx, ry, d) in enumerate(((1.665, 0.118, 0.112, 0.0), (1.640, 0.158, 0.146, 0.006), (1.606, 0.205, 0.180, 0.010), (1.560, 0.262, 0.206, 0.012))):
        row = []
        for i in range(37): q = 2 * math.pi * i / 36 + 1e-4; c = cs(q); w = d * sn(q * 8); z_ = z - (0.0 if c > 0 else 0.085 * abs(c) ** 5 if j == 3 else 0.02 * abs(c) ** 5 if j == 2 else 0); row.append(V_((sn(q) * (rx + w), lean(z_) - math.copysign(abs(c) ** 0.85, c) * (ry + w + (0.030 if j == 3 else 0.012) * (1 if c > 0 else 0.3)), z_ + 0.014)))
        grid.append(row)
    COWL = ride(sheet(grid, "bsuit", 0.012), "chest")

    # ================ the bell jar on his back ================
    module("Back"); JY = 0.272; JR = 0.142; JA = V_((0, JY, 0.985)); NJ = 18
    ath_turned(JA, JA + Z, [(0.0, 0.112), (0.020, 0.150), (0.075, 0.156), (0.088, 0.146), (0.100, 0.150), (0.122, 0.150), (0.126, 0.138)], "bbrass", V_((0, 1, 0)), NJ, caps=(True, False))   # its foot
    ath_turned(JA, JA + Z, [(0.112, JR), (0.24, JR), (0.36, JR), (0.48, JR), (0.545, JR * 0.96), (0.600, JR * 0.80), (0.640, JR * 0.52), (0.655, JR * 0.22)], "bjar", V_((0, 1, 0)), NJ, caps=(False, True))   # the glass
    ath_turned(JA, JA + Z, [(0.520, JR * 0.97), (0.520, JR + 0.012), (0.548, JR + 0.010), (0.548, JR * 0.95)], "bbrass", V_((0, 1, 0)), NJ, caps=(False, False))   # one hoop
    ath_turned(JA, JA + Z, [(0.640, 0.062), (0.664, 0.062), (0.670, 0.040), (0.700, 0.040), (0.706, 0.052), (0.728, 0.052), (0.734, 0.020)], "bbrass", V_((0, 1, 0)), 10)   # its valve
    slab(V_((0, 0.142, 1.245)), (0.300, 0.170, 0.420), XYZ, "bleather", 0.020)   # the plate it stands against
    for bz in (BZ, 1.115):   # two straps, straight from his sides round the glass: nothing shows between him and it
        for x in (1, -1): ribbon([V_((0.226 * x, 0.030, bz)), V_((0.196 * x, 0.150, bz)), V_((0.158 * x, JY - 0.005, bz)), V_((0.112 * x, JY + 0.110, bz)), V_((0.0, JY + 0.158, bz))], Z, 0.060, 0.016, "bleather")
        slab(V_((0, JY + 0.166, bz)), (0.070, 0.020, 0.074), XYZ, "bbrass", 0.008)
    from mathutils.bvhtree import BVHTree   # and two over the cape, laid on it, from the chest band to the jar's hoop
    sv, sf = [], []
    for o_ in (CAPE, COWL): k = len(sv); sv += [v.co.copy() for v in o_.data.vertices]; sf += [tuple(k + i for i in f.vertices) for f in o_.data.polygons]
    lay = BVHTree.FromPolygons(sv, sf)
    for x in (1, -1):
        pts = [trunk(rad(38) * x, BZ - 0.01, 0.040)]
        for a in (-13, 2, 20, 42, 68, 92, 116, 136):
            d = V_((0, -cs(rad(a)), sn(rad(a)))); c = V_((0.168 * x, lean(1.45) + 0.02, 1.42)); h = lay.ray_cast(c + d * 0.6, -d)[0]
            if h is not None: pts.append(h + d * 0.010)
        pts.append(V_((0.112 * x, JY - 0.080, JA.z + 0.534))); ribbon(pts, V_((1, 0, 0)), 0.046, 0.014, "bleather")
    # two hoses from the drums, round the hood, to the valve
    module("Chest")
    for x in (1, -1):
        e = bc + bd * 0.034 + V_((0.050 * x, 0, 0.004)) + V_((x, -0.45, 0.0)).normalized() * 0.060; v = JA + Z * 0.686
        port = v + V_((0.036 * x, 0, 0)); ride(ath_turned(port, port + V_((x, -0.25, 0)), [(0.0, 0.026), (0.034, 0.026), (0.036, 0.038), (0.060, 0.038), (0.064, 0.026)], "bbrass", Z, 9), "chest")
        o = tube([e, e + V_((0.026 * x, 0.020, -0.004)), V_((0.186 * x, -0.170, 1.648)), V_((0.190 * x, -0.050, 1.672)), V_((0.176 * x, 0.080, 1.690)), V_((0.150 * x, 0.190, 1.682)), port + V_((0.056 * x, -0.014, 0))], 0.0225, "bhose", 7, 4)
        bones(o, lambda p: "head" if p.y < -0.19 else ("chest+head" if p.y < -0.06 else "chest"))

    # ================ the paint ================
    C = psx_palette(ink="0c0b0a", suit="6d5f3a", suitd="453b24", suitl="8b7b4f", lining="25211c", liningd="151210", liningl="3a342b", rubber="202326", rubberd="101214", rubberl="3b4247", apron="34363c", aprond="1f2024", apronl="4a4d54", blood="56120d", bloodd="2b0907",
                    brass="7d5f2a", brassd="453216", brassl="b8954c", iron="4c4b48", irond="272623", ironl="85837c", steel="8a8d8c", steeld="4c4e4e", steell="c9ccc8", leather="4a301e", leatherd="28180e", leatherl="74502f", boot="242220", bootd="121110", bootl="3a3732",
                    wrap="8c7f60", wrapd="4e4532", wrapl="a89a76", bind="8f7f58", bindd="5e5238", bindl="ab9a70", hose="26272a", hosed="0f1011", hosel="565b60", glass="0c1417", glassl="b9d2d2", glassm="1c3036", lamp="b8601a", lampl="e09a3c", lampd="5a260c", fluid="56681c", fluidl="7f9034", fluidd="2e3a10", bone="cfc6a0", boned="5e5a34", mud="40311f")
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def tone(k, n, ao, p, metal=False, grime=0.0, hi=0.5, lo=-0.25): s_ = n.dot(PSX_LIGHT); return lit(C[k + "l"] if s_ > hi else (C[k] if s_ > lo else C[k + "d"]), n, ao, metal, grime, p)
    def muddy(p, top): return p.z < top and _nz.noise(p * V_((13, 13, 9)) + V_((2, 7, 1))) > 0.85 * p.z / top - 0.35
    def bled(p, lo, hi): return _nz.noise(V_((p.x * 9, p.y * 9, p.z * 9 + 3))) > -0.80 + 1.3 * (p.z - lo) / (hi - lo)   # soaked at the foot, run and spattered above
    def f_suit(p, n, ao):
        if p.z > 1.52:   # the hood: one sewn seam over it, folds where it is gathered
            if abs(p.x) < 0.007 and p.z > 1.70: return lit(C["suitd"], n, ao, p=p)
            f = 0.75 * _nz.noise(V_((p.x * 6, p.y * 6, p.z * 26)))
        elif p.z > 1.0: f = 0.8 * _nz.noise(V_((p.x * 9, p.y * 9, p.z * 17 + abs(p.x) * 20)))   # creases of a stiff cloth: pulled to the shoulders above, hung below
        else: f = 0.9 * sn(math.atan2(p.x, -p.y) * 7 + 1.4 * (1 - p.z)) * 0.5 + 0.10 * _nz.noise(V_((p.x * 9, p.y * 9, p.z * 3)))
        if f > 0.36: return lit(C["suitl"], n, ao, p=p)
        if f < -0.36: return lit(C["suitd"], n, ao, p=p)
        return tone("suit", n, ao, p, grime=0.0, hi=0.72, lo=-0.45)
    def f_apron(p, n, ao):
        if p.z < 1.0 and bled(p, 0.50, 0.80): return lit(C["blood"] if n.dot(PSX_LIGHT) > 0.05 else C["bloodd"], n, ao, p=p)
        return tone("apron", n, ao, p, False, hi=2)
    def f_rubber(p, n, ao):
        d_ = min((p - J["wrist.L"]).length, (p - J["wrist.R"]).length)
        if d_ < 0.16 and _nz.noise(p * 11) > -0.34 + d_ * 2.6: return lit(C["blood"], n, ao, p=p)
        return tone("rubber", n, ao, p, hi=0.6)
    def f_visor(p, n, ao):   # dark glass: the sky high on one side of it, a lamp burning low inside
        e = p - HC; u = e.x / 0.124; v = (e.dot(up) - 0.006) / 0.135; l = math.hypot(u, v)
        if math.hypot((u + 0.40) / 0.21, (v - 0.46) / 0.17) < 1 and u + v < 0.20: return (*C["glassl"], 1)
        k = math.hypot(u, v - 0.34)   # its light lies in a crescent along the foot of the glass
        if v < -0.10 and k > 0.86: return (*(C["lampl"] if k > 1.06 else C["lamp"] if k > 0.96 else C["lampd"]), 0.5)
        return (*(C["glassm"] if l > 0.80 else C["glass"]), 1)
    def f_jar(p, n, ao):   # seen from behind and from either side: a horned skull, a curled spine under it
        a = math.atan2(p.x, p.y - JY); z = p.z - JA.z; best = min((a - k for k in (0.0, 1.95, -1.95)), key=abs); u = best * JR / 1.12; z = 0.415 + (z - 0.415) / 1.12
        if z > 0.60: return (*C["fluidl"], 0.5)
        sk = math.hypot(u / 0.052, (z - 0.415) / 0.048); jaw = abs(u) < 0.030 and 0.342 < z < 0.390
        if math.hypot((abs(u) - 0.022) / 0.0145, (z - 0.405) / 0.017) < 1: return (*C["ink"], 1)
        if sk < 1 or jaw: return (*(C["boned"] if jaw and abs(u) % 0.014 < 0.004 else C["bone"]), 1)
        hx = abs(u) - 0.048; hz = z - 0.432
        if 0 < hx + 0.006 and abs(math.hypot(hx - 0.004, hz - 0.034) - 0.034) < 0.0125 and hx > -0.004: return (*C["bone"], 1)
        t = (0.345 - z) / 0.180
        if 0 < t < 1:   # the spine, ribs off it
            c = 0.030 * sn(t * 3.6)
            if abs(u - c) < 0.0125: return (*(C["boned"] if (z * 40) % 1 < 0.3 else C["bone"]), 1)
            if t < 0.62 and (z * 26) % 1 < 0.42 and abs(u - c) < 0.046: return (*C["boned"], 1)
        if math.hypot(u / 0.112, (z - 0.400) / 0.112) < 1: return (*C["fluidd"], 0.5)   # it hangs in its own murk
        return (*(C["fluidd"] if z < 0.165 else C["fluid"]), 0.5)
    def f_brass(p, n, ao): return tone("brass", n, ao, p, True, hi=0.35)
    def f_hose(p, n, ao): return C["hosed"] if ((p.y + 0.6 * p.z) * 34) % 1.0 < 0.34 else tone("hose", n, ao, p, True, hi=0.3)
    def f_boot(p, n, ao): return tone("boot", n, ao, p, True)
    def f_wrap(p, n, ao): return lit(C["wrapd"], n, ao, p=p) if ((p.z + 0.25 * p.x) / 0.062) % 1.0 < 0.24 else tone("wrap", n, ao, p, hi=0.6)   # bands of canvas wound round
    FN = dict(bwrap=f_wrap, bbind=lambda p, n, ao: tone("bind", n, ao, p), bsuit=f_suit, bapron=f_apron, brubber=f_rubber, bvisor=f_visor, bjar=f_jar, bbrass=f_brass, bhose=f_hose, bboot=f_boot, blining=lambda p, n, ao: tone("lining", n, ao, p), biron=lambda p, n, ao: tone("iron", n, ao, p, True, hi=0.35),
              bsteel=lambda p, n, ao: tone("steel", n, ao, p, True, hi=0.3), bleather=lambda p, n, ao: tone("leather", n, ao, p, grime=0.08))
    def paint(m, p, n, ao, tx, ty): return FN.get(m.split(".")[0], f_suit)(p, n, ao)
    PAINT = paint


RAGDOLL.add("combat-biologist"); FIG_SULTANATE["combat-biologist"] = combat_biologist
