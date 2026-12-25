# The Praetor (50 mm; flies; leads the Court), run inside make_figures.py after figures_court.py, whose parts it is made of. An original
# design from the owner's cues (2026-12-25): a hoofed, hard-muscled lord of the pit in black plate, one arm bare to swing a sword, a flame
# cupped in the other; two huge wings of thick folded flesh with toothed edges, that end above in hands and hold up its sign: an iron
# crescent round a burning keyhole. A helm that is all horns and spikes; chains and a skull at its belt; a heavy ringed tail.
PR_C = dict(skin="744a42", skind="32191a", skinl="9c6e5e", hoof="3a2f2a", hoofd="171210", hoofl="6a5a4a", wing="6c585c", wingd="2c1d24", wingl="94807e", raw="661812", rawd="260808", rawl="963222",
            bone="c2ac80", boned="6a5236", bonel="ecdcb0", horn="4a3e36", hornd="1c1614", hornl="b09a78", hide="33231e", hided="150e0c", hidel="5c4234",
            chain="5a5650", chaind="25211e", chainl="8c867c", bare="a4a29e", ironl="565660", ember="f0601a", emberl="f0a83c")


def pr_hand(wr, d, n, g, k, m, bone, loose=False, claws=None, seg=6):
    # a hand from a wrist: d along it, n out of its back, g along what it holds (the thumb's side); loose: cupped, its palm open
    d = d.normalized(); g = (g - d * g.dot(d)).normalized(); c = g.cross(d); n = c if c.dot(n) > 0 else -c
    at = lambda dd, nn, gg=0.0: wr + (d * dd + n * nn + g * gg) * k
    ct_loft([[at(dd, off + th * math.sin(q), w * math.copysign(abs(math.cos(q)) ** 0.7, math.cos(q))) for q in (2 * math.pi * i / 10 for i in range(10))] for dd, off, th, w in
             ((-0.03, 0.0, 0.030, 0.034), (0.0, 0.010, 0.026, 0.037), (0.04, 0.020, 0.019, 0.044), (0.078, 0.020, 0.016, 0.046), (0.092, 0.012, 0.010, 0.040))], m, bone, sharp=50, worn=False)
    for i in range(4):
        y = (i - 1.5) * 0.0225; r = 0.0125 if i in (1, 2) else 0.0115; s = (1.0 + 0.12 * (i - 1.5)) if loose else 1
        path = [(0.070, 0.018, y), (0.108, 0.010, y * 1.15), (0.134, -0.020, y * 1.3), (0.132, -0.060 * s, y * 1.3)] if loose else [(0.074, 0.020, y), (0.098, 0.004, y * 0.98), (0.092, -0.026, y * 0.95), (0.058, -0.040, y * 0.92), (0.034, -0.030, y * 0.9)]
        ct_tube([at(*p) for p in path], [r * j * k for j in ((1.05, 1.1, 1.0, 0.72) if loose else (1, 1.08, 1, 0.95, 0.7))], m, bone, seg, 2)
        if claws and loose: ct_horn([at(0.132, -0.052 * s, y * 1.3), at(0.124, -0.082 * s, y * 1.25), at(0.106, -0.104 * s, y * 1.2)], 0.0095 * k, claws, bone, 5, 3, 2)
        elif claws: ct_horn([at(0.044, -0.040, y * 0.9), at(0.018, -0.044, y * 0.88), at(-0.002, -0.034, y * 0.86)], 0.0085 * k, claws, bone, 5, 3, 2)
    th = [(0.004, 0.006, 0.036), (0.034, -0.014, 0.064), (0.062, -0.046, 0.070), (0.080, -0.072, 0.056)] if loose else [(0.004, 0.006, 0.036), (0.036, -0.012, 0.054), (0.070, -0.040, 0.046), (0.078, -0.050, 0.022)]
    ct_tube([at(*p) for p in th], [0.015 * k, 0.015 * k, 0.013 * k, 0.008 * k], m, bone, seg, 2)
    if claws: ct_horn([at(*p) for p in (((0.078, -0.068, 0.058), (0.092, -0.090, 0.044), (0.096, -0.108, 0.026)) if loose else ((0.074, -0.049, 0.026), (0.076, -0.056, 0.004), (0.070, -0.054, -0.014)))], 0.0095 * k, claws, bone, 5, 3, 2)
    return at


def pr_fused(make, m, bone, tris_, voxel=0.013, smooth=4, both=True):
    # what `make` builds, melted into one body of flesh, and (both) its mirror
    global CUR
    was = CUR; module("melt"); make(); parts = MODULES.pop("melt"); CUR = was
    vs, fs = [], []
    for o in parts:
        k = len(vs); vs += [v.co.copy() for v in o.data.vertices]; fs += [tuple(i + k for i in p.vertices) for p in o.data.polygons]; bpy.data.objects.remove(o)
    me = bpy.data.meshes.new("melt"); me.from_pydata(vs, [], fs); o = bpy.data.objects.new("melt", me); scn.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    r = o.modifiers.new("r", "REMESH"); r.mode = 'VOXEL'; r.voxel_size = voxel
    s = o.modifiers.new("s", "SMOOTH"); s.factor = 0.5; s.iterations = smooth
    dg = bpy.context.evaluated_depsgraph_get(); n = sum(len(p.vertices) - 2 for p in o.evaluated_get(dg).data.polygons)
    x = o.modifiers.new("d", "DECIMATE"); x.ratio = min(1.0, tris_ / max(1, n))
    out = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o)
    vs = [v.co.copy() for v in out.vertices]; fs = [tuple(p.vertices) for p in out.polygons]
    for x in ((1, -1) if both else (1,)): ct_solid([_V((v.x * x, v.y, v.z)) for v in vs], fs, m, bone, 75, worn=False)


def praetor():
    global UV_ANGLE, TEX_MOST
    ct_begin(**PR_C); UV_ANGLE = 76; TEX_MOST = {"Body": 1664, "Back": 1792, "Chest": 1024, "Hip": 1024, "Helmet": 1024, "Back2": 1280, "Accent": 1024, "Flame": 256}; TEX_SIZES.update(Back2=1024, Flame=256)
    IRON, SKIN, GOLD, CHAIN = ct_mat(ct_plate(rust=0.16, wear=1.2)), ct_mat(ct_flesh(veins=1.6)), ct_mat(ct_metal("gold")), ct_mat(ct_metal("chain"))
    BONE, HOOF, FUR, STRAP = ct_mat(ct_bone()), ct_mat(ct_metal("hoof")), ct_mat(ct_fur()), ct_mat(ct_strap)

    def pose(r):
        legs(r, L=(0.21, -0.17, 20), R=(-0.20, 0.13, 30), drop=0.02)
        human.aim(r, "spine03", P(0.0, -0.03, 1.4)); human.aim(r, "neck01", P(0.0, -0.085, 1.60))
        human.reach(r, "L", P(0.46, 0.06, 1.08), P(0.43, -0.29, 1.16)); human.reach(r, "R", P(-0.58, 0.04, 1.20), P(-0.58, -0.22, 1.47))

    def big(p, n, part):
        if part == "arm": return p + n * (0.012 if p.x > 0 else 0.014 + 0.026 * math.sin(math.pi * min(1.0, psx_arm(p)[1] * 0.5 + 0.18)) ** 2)
        if part == "leg": return p + n * 0.014
        k = sstep((p.z - 1.12) / 0.25); return _V((p.x * (1 + 0.20 * k), p.y * (1 + 0.16 * k), p.z)) + n * 0.006
    b, _, _ = ct_man(pose, "male-young-maxmuscle-averageweight", 6500, {"foot": SKIN, "shin": SKIN, "thigh": SKIN, "torso": SKIN, "hand": SKIN}, big)
    J = JOINTS; G = GROUND; X, Y = _V((1, 0, 0)), _V((0, 1, 0))
    KZ = min(J["lowerleg01.L"].z, J["lowerleg01.R"].z) - 0.03
    bm = bmesh.new(); bm.from_mesh(b.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z < KZ], context='FACES'); bm.to_mesh(b.data); bm.free()
    front = lambda z, y0=0.0, x=0.0, most=0.32: -(ct_reach(_V((x, y0, z)), -Y, most) or 0.14) + y0

    # ---- a goat's legs ----
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        kn, an, bone = J[f"lowerleg01.{s}"], J[f"foot.{s}"], f"lowerleg.{s}"; toe = _V((0.36 * x, -1, 0)).normalized(); tr = toe.cross(Z3).normalized(); H = kn.z - G
        at = lambda h, f, a=0.0: _V((kn.x + (an.x - kn.x) * (1 - h), kn.y + (an.y - kn.y) * (1 - h), G + H * h)) + toe * f + tr * a
        ct_tube([at(1.22, -0.03), at(1.04, 0.012), at(0.86, -0.004), at(0.68, -0.050), at(0.53, -0.105), at(0.36, -0.078), at(0.21, -0.020)], [0.050, 0.079, 0.076, 0.066, 0.049, 0.042, 0.050], SKIN, bone, 14, 4, flat=1.12,
                bumps=lambda j, q: 1 + 0.07 * math.sin(3 * q + 0.7) * math.sin(j * 0.32))
        ct_tube([at(0.60, -0.135), at(0.53, -0.158), at(0.47, -0.128)], [0.016, 0.026, 0.012], SKIN, bone, 8, 3)      # the hock's point
        for a in (-1, 1):   # a cloven hoof
            c = an * 1.0; c.z = 0; c = c + toe * 0.012 + tr * (a * 0.031)
            ring = lambda z, w, l, f: [c + Z3 * (G + z) + toe * (f + l * math.cos(q) * (1.25 if math.cos(q) > 0 else 0.75)) + tr * (a * 0.004 + w * math.sin(q) + a * 0.012 * max(0.0, math.cos(q)) * -1) for q in (2 * math.pi * i / 12 for i in range(12))]
            ct_loft([ring(0.118, 0.026, 0.040, -0.012), ring(0.098, 0.031, 0.050, 0.0), ring(0.050, 0.032, 0.062, 0.016), ring(0.0, 0.034, 0.074, 0.032)], HOOF, bone, sharp=50)
            ct_horn([at(0.25, -0.052, a * 0.026), at(0.19, -0.082, a * 0.032), at(0.13, -0.086, a * 0.034)], 0.014, HOOF, bone, 6, 3, 2)
        tufts = []
        for row, (h, n_, r) in enumerate(((0.36, 13, 0.046), (0.29, 14, 0.052), (0.235, 14, 0.056))):
            for i in range(n_):
                q = 2 * math.pi * (i + 0.5 * row) / n_; o = toe * math.cos(q) + tr * math.sin(q); f = -0.078 + (0.36 - h) * 0.40; tufts.append((at(h, f) + o * r * 0.9, o, (_V((0, 0, -1)) + o * 0.25).normalized()))
        ct_tufts(tufts, 0.105, 0.036, FUR, bone, seed=x)
        tufts = [(at(h, -0.115 - 0.02 * math.cos(i)) + tr * (0.030 * a), (-toe + tr * a * 0.6).normalized(), (_V((0, 0, -1)) - toe * 0.5).normalized()) for i, h in enumerate((0.74, 0.68, 0.62, 0.56, 0.50)) for a in (-1, 0, 1)]
        ct_tufts(tufts, 0.085, 0.034, FUR, bone, seed=x + 3)
    # ---- the tail ----
    tail = [(0.0, 0.10, HIPS.z + 0.02), (0.01, 0.23, HIPS.z - 0.06), (0.06, 0.38, 0.62 + G), (0.20, 0.52, 0.38 + G), (0.44, 0.52, 0.24 + G), (0.66, 0.36, 0.24 + G), (0.76, 0.12, 0.35 + G), (0.72, -0.08, 0.52 + G), (0.60, -0.14, 0.64 + G)]
    line = ct_tube(tail, [0.105, 0.100, 0.092, 0.084, 0.074, 0.062, 0.048, 0.032, 0.018], ct_mat(pr_wing), "pelvis", 12, 9, bumps=lambda j, q: (1.17 - 0.24 * ((j % 3) / 2.0)) * (1 + 0.05 * math.cos(2 * q)))
    ct_horn([line[-1] - (line[-1] - line[-4]) * 0.6, line[-1] + _V((-0.05, -0.01, 0.045)), line[-1] + _V((-0.075, 0.0, 0.125)), line[-1] + _V((-0.05, 0.0, 0.20))], 0.027, None, "pelvis", 8, 4, 4, flat=0.6)
    for i in range(6, len(line) - 6, 6):   # a keel of spines
        d = (line[i + 1] - line[i - 1]).normalized(); u = (Z3 - d * Z3.dot(d)).normalized(); r = 0.098 * (1 - i / len(line)) + 0.012; ct_horn([line[i] + u * r * 0.8, line[i] + u * (r + 0.022) - d * 0.0 + d * 0.012, line[i] + u * (r + 0.035) + d * 0.05], 0.017, HOOF, "pelvis", 6, 2, 2, flat=0.6)

    # ---- the arms: the right one bare, the left in plate ----
    sh, el, wr = J["upperarm01.L"], J["lowerarm01.L"], J["wrist.L"]; d = (wr - el).normalized()
    ct_loft(ct_fitted(sh, el, [(0.34, 0.0), (0.34, 0.016), (0.62, 0.012), (0.66, 0.020), (0.92, 0.014), (0.92, 0.0)], 0.004), IRON, "upperarm.L")
    ct_loft(ct_fitted(el, wr, [(0.10, 0.0), (0.10, 0.026), (0.34, 0.018), (0.36, 0.028), (0.60, 0.016), (0.62, 0.025), (0.93, 0.016), (0.99, 0.028), (1.0, 0.0)], 0.004), IRON, "lowerarm.L")
    o = (el - sh.lerp(wr, 0.5)).normalized(); c = el + o * 0.028; ct_turned(c, c + o, [(-0.045, 0.074), (0.0, 0.070), (0.030, 0.050), (0.055, 0.018), (0.085, 0.002)], IRON, "upperarm.L+lowerarm.L", 12, Z3, beak=0.3)
    palm = pr_hand(wr, _V((d.x, d.y, max(0.0, d.z * 0.5))), -Z3, X, 1.12, SKIN, "lowerarm.L", loose=True, claws=HOOF)
    hand = palm(0.082, -0.030)
    pr_hand(J["wrist.R"], J["wrist.R"] - J["lowerarm01.R"], _V((-1, -0.2, 0)), Z3 + _V((0, -0.1, 0)), 1.12, SKIN, "lowerarm.R", claws=HOOF)
    a, b_ = J["lowerarm01.R"], J["wrist.R"]
    ct_loft(ct_fitted(a, b_, [(0.72, 0.0), (0.72, 0.013), (0.80, 0.016), (0.95, 0.013), (0.95, 0.0)], 0.003), STRAP, "lowerarm.R")
    # ---- the flame (its own part, so that the page can put it out when that hand holds something) ----
    module("Flame"); FC = hand + _V((0, 0, 0))
    def flame(p, n, ao, e):
        q = p - FC; h = q.z / 0.30 + 0.20 * _nz.noise(p * 16); r = math.hypot(q.x, q.y); C = CT_C
        c = C["emberl"] if h + r * 3.5 < 0.42 else (C["ember"] if h < 0.62 else C["ember"].lerp(C["emberd"], min(1.0, (h - 0.62) * 2.4)))
        return (*c, 1.0)
    FM = ct_mat(flame)
    for i, (qx, qy, h, r, tw) in enumerate(((0, 0, 0.33, 0.044, 1), (0.030, 0.012, 0.23, 0.030, -1), (-0.030, 0.006, 0.25, 0.030, 1.3), (0.004, -0.030, 0.19, 0.028, -1.2), (-0.004, 0.030, 0.20, 0.026, 0.8))):
        c = FC + _V((qx, qy, -0.012)); w = lambda t: _V((qx * 0.5 * t + 0.030 * tw * math.sin(t * 4.6) * t ** 0.5, qy * 0.5 * t + 0.020 * math.sin(t * 5 + i) * t, h * t))
        ct_tube([c + w(t) for t in (0, 0.16, 0.36, 0.58, 0.80, 1.0)], [r * 0.45, r * 1.0, r * 0.95, r * 0.62, r * 0.30, 0.001], FM, "lowerarm.L", 7, 3)

    # ---- the cuirass: keeled, belly of lames ----
    module("Chest")
    lo_, hi_ = _V((0, 0.0, HIPS.z + 0.07)), _V((0, NECK.y + 0.02, NECK.z - 0.02)); rows = [(0.0, 0.0), (0.0, 0.034), (0.115, 0.024), (0.12, 0.036), (0.225, 0.024), (0.23, 0.038), (0.33, 0.026), (0.335, 0.046), (0.38, 0.034), (0.55, 0.024), (0.70, 0.020), (0.82, 0.020), (0.92, 0.014), (0.98, 0.004)]
    rings = ct_fitted(lo_, hi_, rows, 0.006, n=40, most=0.23, smooth=3)
    for (t, _), r in zip(rows, rings):
        for i in range(40): r[i] -= Y * ((0.030 * sstep(t / 0.3) * (1 - sstep((t - 0.72) / 0.25)) + 0.006) * max(0.0, math.cos(2 * math.pi * i / 40)) ** 7)
    def cuirass(p, n, ao, e, base=ct_plate(trim_=None, rust=0.18, wear=1.3, mud=0.0), C=CT_C):
        x = abs(p.x); z = p.z - ZE
        if p.y < 0 and z > -0.15:   # bands of gilt drawn down to a point on the breast
            for k in (0.0, 0.034):
                if abs(z - 0.075 + k - x * 0.95 + 0.02) < 0.0065 and 0.004 < x < 0.17: return psx_lit(C["goldl"] if n.dot(PSX_LIGHT) > 0.35 else C["gold"], n, ao, metal=True, p=p)
                if abs(z - 0.075 + k - x * 0.95 + 0.02) < 0.0095 and x < 0.17: return C["ink"]
        return base(p, n, ao, e)
    ZE = lo_.z + (hi_.z - lo_.z) * 0.60
    ct_loft(rings, ct_mat(cuirass), "chest", sharp=40)
    for k in (2, 4, 6): ct_studs([(rings[k - 1 if k > 2 else 1][i].lerp(rings[k][i], 0.45) , rings[k][i] - _V((0, 0, rings[k][i].z))) for i in (4, 8, 12, 28, 32, 36)], CHAIN, "chest", 0.009)
    zt = NECK.z
    def on(q, dz, up):   # on the cuirass: q round from the front
        u = _V((math.sin(q), -math.cos(q), 0)); z = zt + dz; k = min(range(1, len(rings) - 1), key=lambda i: abs(rings[i][0].z - z)); r = max((_V((v_.x, v_.y - lo_.lerp(hi_, 0.5).y, 0)).dot(u) for v_ in rings[k]))
        i = min(range(40), key=lambda i: abs(math.atan2(rings[k][i].x, -rings[k][i].y) - q)); w = rings[k][i]; return _V((w.x, w.y, z)) + u * up
    ct_chain([_V((-0.16, 0.0, zt + 0.02)), on(-0.75, -0.08, 0.020), on(-0.42, -0.14, 0.022), on(0.0, -0.20, 0.026), on(0.55, -0.24, 0.024), on(1.0, -0.26, 0.022), on(1.45, -0.27, 0.020), on(1.9, -0.27, 0.014)], 0.0125, CHAIN, "chest")
    ct_chain([_V((0.15, 0.0, zt + 0.02)), on(0.75, -0.07, 0.034), on(0.42, -0.12, 0.040), on(0.0, -0.17, 0.046), on(-0.55, -0.24, 0.034), on(-1.0, -0.30, 0.024), on(-1.45, -0.33, 0.020), on(-1.9, -0.34, 0.014)], 0.0125, CHAIN, "chest")
    c0 = NECK + _V((0, 0.0, -0.012))
    for k, (rx, ry, dz) in enumerate(((0.128, 0.118, 0.0), (0.110, 0.104, 0.030))): ct_chain([c0 + _V((rx * math.sin(q), -ry * math.cos(q), dz - 0.045 * math.cos(q) + 0.012 * math.sin(q * 2 + k))) for q in (2 * math.pi * i / 16 for i in range(17))], 0.0120, CHAIN, "chest")
    # one pauldron, on the arm in plate: four lames, riveted, a ridge down it
    c = J["upperarm01.L"] + _V((0.0, 0, -0.012))
    for R, a0, a1, drop in ((0.118, 62, 142, 0.060), (0.130, 40, 116, 0.038), (0.142, 14, 92, 0.016), (0.154, -40, 66, -0.004)):
        def P_(u, v, R=R, a0=a0, a1=a1, drop=drop):
            a = math.radians(a0 + (a1 - a0) * v); y = (u * 2 - 1) * 1.32; r = R * (1 + 0.16 * max(0, v - 0.6)) + 0.016 * (1 - abs(2 * u - 1)) ** 3
            return c + _V((math.sin(a) * math.cos(y) * r, math.sin(y) * R * 1.02, math.cos(a) * math.cos(y) * r - drop))
        _, _, g = ct_sheet(P_, 12, 5, IRON, "chest+upperarm.L", thick=0.011, inward=c)
        ct_studs([(g[4][i] + (g[4][i] - c).normalized() * 0.010, g[4][i] - c) for i in (1, 3, 9, 11)], CHAIN, "chest+upperarm.L", 0.0105)
    # the strap that holds it, round the bare shoulder's side
    ct_neck(SKIN, 0.088)

    # ---- hips: tassets, belt of chain, a skull, a curtain of chain ----
    module("Hip")
    for s, x in (("L", 1), ("R", -1)):
        for q0, wide, L, lift_ in ((0.62, 0.150, 0.30, 0.016), (1.62, 0.150, 0.27, 0.010), (2.45, 0.120, 0.24, 0.016)):
            u = _V((math.sin(q0) * x, -math.cos(q0), 0)); t = _V((-u.y, u.x, 0)); r0 = (ct_reach(_V((0, 0, HIPS.z + 0.04)), u, 0.35) or 0.16) + lift_; r1 = max((ct_reach(_V((0, 0, HIPS.z - dz)), u, 0.35) or 0) for dz in (0.03, 0.08, 0.13, 0.18)) + 0.024
            for k, (v0, v1, up) in enumerate(((0.40, 1.0, 0.0), (0.0, 0.52, 0.014))):
                def P_(a, v, v0=v0, v1=v1, up=up, k=k):
                    w = v0 + (v1 - v0) * v; aa = a * 2 - 1; out = r0 + (r1 + 0.035 - r0) * sstep(w * 1.3) + 0.05 * w + up + 0.030 * (1 - abs(aa)) - 0.045 * abs(aa) ** 2
                    return u * out + t * (aa * wide * (0.62 + 0.38 * w) * 0.72) + Z3 * (HIPS.z + 0.065 - L * w - ((0.045 * (1 - abs(aa)) if k == 0 else 0.018 * (1 - abs(aa))) if v > 0.99 else 0))
                ct_sheet(P_, 6, 4, IRON, f"pelvis+upperleg.{s}", thick=0.011, inward=(0, 0, HIPS.z - 0.1), sharp=24)
    bl = ct_fitted(_V((0, 0, HIPS.z - 0.02)), _V((0, 0, HIPS.z + 0.13)), [(0.42, 0.0), (0.42, 0.040), (0.80, 0.040), (0.80, 0.0)], 0.004, n=32); ct_loft(bl, STRAP, "pelvis")
    for dz, sw, up in ((0.012, 0.020, 0.018), (-0.020, -0.026, 0.024)):
        loop = [bl[1][i].lerp(bl[2][i], 0.5) for i in range(32)]; loop = [q + (_V((q.x, q.y, 0))).normalized() * up + Z3 * (dz + sw * math.sin(2 * math.pi * i / 32 * 2 + 0.6)) for i, q in enumerate(loop)]; ct_chain(loop + loop[:1], 0.0125, CHAIN, "pelvis")
    fy = min(q.y for q in bl[1]) - 0.018
    for i in range(7):   # the curtain
        x = -0.072 + 0.0240 * i; L = 0.40 + 0.09 * math.sin(i * 2.1) + 0.03 * math.sin(i * 5.0)
        ct_chain([_V((x, fy + 0.004, HIPS.z + 0.045)), _V((x * 1.05, fy - 0.030, HIPS.z - 0.10)), _V((x * 1.15, fy - 0.034, HIPS.z - 0.26)), _V((x * 1.2, fy - 0.026, HIPS.z + 0.02 - L))], 0.0092, CHAIN, "pelvis")
    pr_skull(_V((0.045, fy - 0.040, HIPS.z + 0.040)), _V((0.15, -1, -0.12)), 1.0, "pelvis")
    pr_skull(_V((-0.185, -0.155, HIPS.z - 0.035)), _V((-0.8, -0.8, -0.1)), 0.72, "pelvis")

    # ---- the helm ----
    module("Helmet"); hc, X_, U, F = ct_head()
    def maskp(p, n, ao, e, base=ct_plate(rust=0.12, mud=0, wear=1.4), C=CT_C):
        q = p - hc; a, u, f = abs(q.dot(X_)), q.dot(U), q.dot(F)
        if f > 0.02:
            ey = 0.004 + a * 0.42
            if 0.014 < a < 0.060 and abs(u - ey) < 0.0085 * min(1.0, (a - 0.012) / 0.014): return (*(C["emberl"] if abs(u - ey) < 0.0045 else C["ember"]), 1.0)
            if 0.010 < a < 0.068 and abs(u - ey) < 0.015: return C["ink"]
            if u < -0.034 and a < 0.058 and u > -0.112:   # slits like a row of teeth
                if (a / 0.0125) % 1.0 < 0.36 and abs(u + 0.072 + a * 0.2) < 0.026: return C["ink"]
        return base(p, n, ao, e)
    ct_skull(hc, X_, U, F, [(-0.155, 0.012, 0.100, 0.01, 0.020), (-0.135, 0.032, 0.108, 0.045, 0.008), (-0.085, 0.060, 0.114, 0.086, 0), (-0.03, 0.076, 0.108, 0.106, 0), (0.03, 0.084, 0.112, 0.112, 0), (0.034, 0.094, 0.126, 0.122, 0), (0.062, 0.092, 0.122, 0.120, 0), (0.066, 0.082, 0.102, 0.108, 0), (0.11, 0.056, 0.070, 0.082, -0.006), (0.128, 0.026, 0.034, 0.04, -0.01)], ct_mat(maskp), None, sharp=36)
    ct_tube([hc + F * 0.118 + U * 0.05, hc + F * 0.136 + U * 0.004, hc + F * 0.124 - U * 0.060, hc + F * 0.118 - U * 0.125], [0.012, 0.014, 0.011, 0.004], IRON, None, 6, 3)
    for x in (-1, 1):
        w = lambda a, u, f: hc + X_ * (x * a) + U * u + F * f
        ct_horn([w(0.045, 0.050, 0.085), w(0.130, 0.068, 0.085), w(0.225, 0.058, 0.060), w(0.315, 0.072, 0.030), w(0.385, 0.128, 0.010)], 0.046, None, None, 10, 13, 5, flat=0.62, power=0.62)   # the great horns, straight out
        ct_horn([w(0.060, 0.012, 0.060), w(0.125, -0.002, 0.062), w(0.195, -0.030, 0.050), w(0.250, -0.030, 0.036)], 0.028, None, None, 8, 9, 4, flat=0.6, power=0.7)
        for a, u, f, tall in ((0.105, 0.085, 0.086, 0.070), (0.155, 0.085, 0.079, 0.060), (0.205, 0.075, 0.066, 0.050), (0.255, 0.075, 0.050, 0.040)):    # thorns along them
            ct_horn([w(a, u - 0.012, f), w(a + 0.012, u + tall * 0.5, f), w(a + 0.032, u + tall, f - 0.004)], 0.0125, IRON, None, 5, 3, 2)
        for a, f, h, sp, r in ((0.030, 0.090, 0.275, 0.075, 0.021), (0.062, 0.060, 0.235, 0.135, 0.021), (0.078, 0.010, 0.215, 0.165, 0.020), (0.070, -0.050, 0.235, 0.120, 0.020), (0.040, -0.090, 0.27, 0.070, 0.019)):   # the crown: tall spikes that bow out and in again
            ct_horn([w(a, 0.050, f), w(a + sp * 0.75, 0.050 + h * 0.32, f * 1.15), w(a + sp, 0.050 + h * 0.68, f * 1.1), w(a + sp * 0.62, 0.050 + h, f * 0.9)], r, IRON, None, 7, 3, 4, flat=0.7, power=0.7)
    w = lambda a, u, f: hc + X_ * a + U * u + F * f
    ct_horn([w(0, 0.045, 0.108), w(0, 0.13, 0.142), w(0, 0.22, 0.128), w(0, 0.355, 0.085)], 0.024, IRON, None, 7, 3, 4, power=0.7); ct_horn([w(0, 0.10, 0.0), w(0, 0.24, 0.0), w(0, 0.38, -0.03)], 0.026, IRON, None, 7, 3, 4)

    # ---- the wings ----
    module("Back"); WING = ct_mat(pr_wing); by = (ct_reach(_V((0, NECK.y + 0.02, NECK.z - 0.10)), Y, 0.3) or 0.12) + NECK.y + 0.02; N = NECK.z; HZ = N + 0.80
    v = lambda a, b, c: _V((a, by + b, N + c))
    lead = ct_line([v(0.185, -0.045, 0.745), v(0.29, 0.01, 0.56), v(0.44, 0.07, 0.34), v(0.62, 0.10, 0.10), v(0.84, 0.03, -0.16), v(1.04, -0.09, -0.42)], 8)
    L_ = lambda t: lead[min(len(lead) - 1, int(t * (len(lead) - 1)))]
    EDGE = [v(0.98, -0.10, -0.42), v(0.86, -0.13, -0.38), v(0.73, -0.14, -0.30), v(0.60, -0.10, -0.24), v(0.47, -0.05, -0.23), v(0.35, 0.02, -0.28), v(0.25, 0.05, -0.36)]
    edge = ct_line(EDGE, 6)
    def fold(f):   # a fold runs from the arm down over the wing to its toothed edge
        e = edge[min(len(edge) - 1, int((0.03 + f * 0.97) * (len(edge) - 1)))]; a = L_(0.10 + 0.50 * (1 - f) ** 1.3); m1 = v(0.66 - 0.44 * f, 0.075 + 0.03 * math.sin(f * 9), 0.06 + 0.10 * f - 0.10 * f * f); m0 = a.lerp(m1, 0.5) + _V((0, 0.02, 0.03 - 0.05 * f))
        return [a, m0, m1, m1.lerp(e, 0.55) + _V((0.012 * math.sin(f * 17), -0.025, 0.0)), e]
    def flesh():
        ct_tube([p for p in lead[::5]] + [v(1.12, -0.16, -0.56)], [0.040, 0.060, 0.066, 0.078, 0.086, 0.076, 0.070, 0.056, 0.030, 0.012][:len(lead[::5]) + 1], WING, None, 12, 4, bumps=lambda j, q: 1 + 0.08 * math.sin(j * 0.55 + 2 * q))
        for i in range(9):
            f = i / 8; r = 0.050 + 0.014 * math.sin(i * 2.4); ct_tube(fold(f), [r * 0.7, r * 1.05, r * 1.15, r, r * 0.8], WING, None, 8, 5, bumps=lambda j, q, i=i: 1 + 0.16 * math.sin(j * 0.6 + i * 1.7))
        for sd in (-1, 1):   # smaller cords wandering across them, before and behind
            for i in range(9):
                f = i / 9; k = 0.13 * math.sin(i * 1.9 + sd); a, b2 = fold(f), fold(max(0, min(1, f + 0.10 + k))); lift_ = Y * (sd * 0.050)
                ct_tube([a[0] + lift_ * 0.5, a[1] + lift_ * 1.2, b2[2] + lift_ * 1.5, a[3] + lift_ * 1.35, b2[4] + lift_ * 0.6], [0.016, 0.034, 0.041, 0.034, 0.014], WING, None, 7, 6, bumps=lambda j, q, i=i: 1 + 0.18 * math.sin(j * 0.7 + i))
        ct_sheet(lambda u, w_: ct_line(fold(u), 3)[min(12, int(w_ * 12 + 0.5))], 14, 12, WING, None, thick=0.022, inward=v(0.5, -2, 0))
        ct_tube([v(-0.01, -0.035, -0.17), v(0.11, 0.01, -0.08), v(0.27, 0.075, 0.02), v(0.42, 0.08, 0.10)], [0.060, 0.080, 0.080, 0.05], WING, None, 10, 4); ct_tube([v(-0.01, -0.050, -0.25), v(0.13, 0.00, -0.28), v(0.27, 0.05, -0.28)], [0.050, 0.060, 0.045], WING, None, 10, 4)
        ct_tube([e + _V((0, 0.0, -0.004)) for e in EDGE], [0.030, 0.038, 0.040, 0.040, 0.038, 0.034, 0.024], WING, None, 8, 6, bumps=lambda j, q: 1 + 0.12 * math.sin(j * 1.3))   # the gum
    pr_fused(flesh, WING, "chest", 3900, voxel=0.012, smooth=3)
    # under the toothed lip the wing goes on: a ribbed curtain of flesh, its hem in long points
    HEM_ = [v(1.00, -0.06, -0.50), v(0.86, 0.02, -0.66), v(0.73, 0.06, -0.86), v(0.58, 0.07, -0.72), v(0.47, 0.09, -0.98), v(0.36, 0.08, -0.72), v(0.27, 0.09, -0.84), v(0.14, 0.05, -0.50)]
    top_ = ct_line([e + _V((0, 0.045, 0.05)) for e in EDGE] + [v(0.13, 0.06, -0.34)], 6); hem = [HEM_[min(6, int(t * 7))].lerp(HEM_[min(7, int(t * 7) + 1)], t * 7 - int(t * 7)) for t in (i / 28 for i in range(29))]
    def under():
        def S_(u, w_):
            a, b2 = top_[min(len(top_) - 1, int(u * (len(top_) - 1)))], hem[int(u * 28 + 0.5)]; return a.lerp(b2, w_) + Y * (0.050 * math.sin(math.pi * w_) + 0.022 * math.sin(u * 40) * w_)
        ct_sheet(S_, 28, 8, WING, None, thick=0.024, inward=v(0.5, -2, 0))
        for i in (0, 2, 4, 6):
            u = i / 7 if i else 0.02; ct_tube([S_(u, t) - Y * 0.004 for t in (0.0, 0.3, 0.6, 0.85, 1.0)], [0.034, 0.030, 0.024, 0.018, 0.007], WING, None, 7, 4)
        for i in range(24): u = (i + 0.5) / 24; ct_tube([S_(u, t) - Y * 0.012 for t in (0.05, 0.25, 0.48)], [0.016, 0.014, 0.004], WING, None, 5, 3)
    pr_fused(under, ct_mat(pr_raw), "chest", 1900, voxel=0.012, smooth=3)
    module("Back2")
    for x in (-1, 1):
        mir = lambda p: _V((p.x * x, p.y, p.z))
        for row, (n_, dy, dz, k) in enumerate(((22, -0.022, -0.020, 1.0), (17, 0.016, -0.018, 0.8))):   # the teeth: two rows
            for i in range(n_):
                t = (i + 0.6 + 0.2 * math.sin(i * 7)) / (n_ + 0.4); p = edge[int(t * (len(edge) - 1))]; tall = (0.062 + 0.030 * abs(math.sin(i * 2.7 + row))) * k * (1.15 - 0.5 * t); s_ = 0.02 * math.sin(i * 3.1)
                ct_horn([mir(p + _V((0, dy, dz + 0.012))), mir(p + _V((s_ * 0.5, dy - 0.014, dz - tall * 0.5))), mir(p + _V((s_, dy + 0.006, dz - tall)))], 0.0125 * k + 0.002, BONE, "chest", 5, 3, 2)
        ct_horn([mir(p) for p in (lead[-3], v(1.09, -0.13, -0.50), v(1.135, -0.19, -0.64), v(1.12, -0.25, -0.76))], 0.052, ct_mat(pr_gore, "gore"), "chest", 10, 4, 5, power=0.75)   # the wing's beak
        h = mir(v(0.150, -0.085, 0.800)); d = _V((-0.50 * x, -0.80, 0.28)).normalized(); g = _V((0.10 * x, 0, 1)); n = _V((x, -0.5, 0)).normalized(); wrist_ = h - d * 0.066 * 1.45 + n * 0.012
        pr_hand(wrist_, d, n, g, 1.45, WING, "chest", claws=HOOF, seg=7); ct_tube([mir(lead[4]), mir(lead[2]) - d * 0.01, mir(lead[0]) - d * 0.030, wrist_ - d * 0.01, wrist_ + d * 0.05], [0.050, 0.058, 0.060, 0.054, 0.044], WING, "chest", 10, 4)
    # ---- the sign they hold: a crescent, and in it a lock that burns ----
    o = _V((0, by - 0.085, HZ)); IRONB = ct_mat(ct_plate(rust=0.10, wear=2.0, mud=0))
    half = [(0.0, -0.140), (0.075, -0.118), (0.128, -0.062), (0.150, 0.0), (0.162, 0.09), (0.160, 0.19), (0.138, 0.29), (0.112, 0.40)]; ws_ = [0.040, 0.037, 0.030, 0.021, 0.024, 0.027, 0.020, 0.001]
    pts = [_V((-a, 0, z)) for a, z in half[:0:-1]] + [_V((a, 0, z)) for a, z in half]; wd = ws_[:0:-1] + ws_
    cl = ct_line(pts, 5); wl = [q.x for q in ct_line([(a, 0, 0) for a in wd], 5)]; rs = []
    for i, p in enumerate(cl):
        t = (cl[min(i + 1, len(cl) - 1)] - cl[max(i - 1, 0)]).normalized(); s_ = t.cross(Y); rs.append([o + p + s_ * max(0.0008, wl[i]), o + p - Y * min(0.017, 0.7 * wl[i] + 0.0006), o + p - s_ * max(0.0008, wl[i]), o + p + Y * min(0.017, 0.7 * wl[i] + 0.0006)])
    ct_loft(rs, IRONB, "chest", sharp=20)
    dc = o + Z3 * 0.155
    def lockp(p, n, ao, e, base=ct_plate("iron", rust=0.06, wear=1.0, mud=0), C=CT_C):
        a, z = p.x - dc.x, p.z - dc.z; r = math.hypot(a, z)
        if r < 0.10 and abs(n.y) > 0.4:
            hole = math.hypot(a, z - 0.018) < 0.023 or (-0.046 < z < 0.012 and abs(a) < 0.007 + (0.012 - z) * 0.17)
            if hole: return (*(C["emberl"] if math.hypot(a, z - 0.018) < 0.014 or (z < 0.0 and abs(a) < 0.006) else C["ember"]), 1.0)
            if math.hypot(a, z - 0.018) < 0.030 or (-0.054 < z < 0.012 and abs(a) < 0.014 + (0.012 - z) * 0.17): return C["ink"]
            if 0.058 < r < 0.074: return psx_lit(C["goldl"] if n.dot(PSX_LIGHT) > 0.1 else C["gold"], n, 1, metal=True, p=p)
            if 0.055 < r < 0.077: return C["ink"]
        return base(p, n, ao, e)
    ct_turned(dc + Y * 0.020, dc - Y * 0.020, [(0, 0.070), (0.004, 0.084), (0.034, 0.084), (0.040, 0.072), (0.036, 0.056)], ct_mat(lockp), "chest", 24, Z3)
    for i in range(12):
        q = 2 * math.pi * i / 12
        if i in (3, 9): continue
        u = _V((math.sin(q), 0, math.cos(q))); ct_horn([dc + u * 0.078, dc + u * 0.100, dc + u * (0.150 if i == 0 else 0.122)], 0.011, IRONB, "chest", 5, 2, 1)
    for x in (-1, 1): ct_tube([dc + X * x * 0.076, dc + X * x * 0.158 - Z3 * 0.004], [0.011, 0.011], IRONB, "chest", 6, 1)
    # ---- the seat colour: a torn loincloth before and behind ----
    module("Accent"); yb = max(q.y for q in bl[1])
    def loin(u, v_): return ((u * 2 - 1) * (0.105 + 0.030 * v_), fy + 0.014 - 0.038 * min(1, v_ * 2.2) + 0.012 * math.sin(u * 14) * min(1, v_ * 2) + 0.03 * v_ * v_, HIPS.z + 0.035 - 0.62 * v_ + (0.16 * abs(_nz.noise(_V((u * 5.0, 2, 5)))) if v_ > 0.99 else 0))
    ct_sheet(loin, 14, 9, "accentcloth", None, thick=0.009, inward=(0, 0, 0.7), sharp=60)
    for x in (-1, 1):
        def back(u, v_): return (x * (0.055 + 0.105 * u + 0.03 * v_), yb + 0.004 + 0.085 * min(1, v_ * 1.8) + 0.012 * math.sin(u * 13) * min(1, v_ * 2) - 0.045 * u, HIPS.z + 0.035 - (0.60 - 0.08 * u) * v_ + (0.18 * abs(_nz.noise(_V((u * 5.0, x, 9)))) if v_ > 0.99 else 0))
        ct_sheet(back, 8, 9, "accentcloth", None, thick=0.009, inward=(0, 0, 0.7), sharp=60)
    for s in ("L", "R"):   # what the page is told (web/src/anim/loadout.ts): where the fists are, in arm's lengths from the shoulder
        a, e_, w_ = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; q = (w_ - a) / ((e_ - a).length + (w_ - e_).length); print(f"REACH {s} {abs(q.x):.2f} {q.z:.2f} {-q.y:.2f}")


def pr_skull(c, way, k, bone):   # a man's skull, its jaw gone
    F = way.normalized(); X = F.cross(Z3).normalized() * -1; U = X.cross(F); U = U if U.z > 0 else -U
    def f(p, n, ao, e, base=ct_bone()):
        q = (p - c) / k; a, u, y = abs(q.dot(X)), q.dot(U), q.dot(F); C = CT_C
        if y > 0.01 and (math.hypot(a - 0.022, (u - 0.002) * 1.1) < 0.0145 or (a < 0.0075 - max(0, u + 0.030) * 0.4 and -0.038 < u < -0.014)): return C["ink"]
        if y > 0.01 and u < -0.046 and (a / 0.0085) % 1.0 < 0.22: return C["boned"]
        return base(p, n, ao, e)
    rings = [[c + (U * z + X * (w * math.sin(q)) + F * (y + (fr if math.cos(q) > 0 else bk) * math.cos(q))) * k for q in (2 * math.pi * i / 14 for i in range(14))] for z, w, fr, bk, y in
             ((-0.064, 0.022, 0.030, 0.012, 0.022), (-0.045, 0.030, 0.036, 0.024, 0.018), (-0.020, 0.040, 0.044, 0.044, 0.010), (0.004, 0.047, 0.048, 0.062, 0.002), (0.032, 0.052, 0.056, 0.066, 0), (0.058, 0.044, 0.046, 0.056, -0.004), (0.074, 0.022, 0.022, 0.028, -0.006))]
    ct_loft(rings, ct_mat(f), bone, sharp=60, worn=False)


def pr_wing(p, n, ao, e):   # thick dead flesh, ashen, bruised in its folds, going to raw red at the wing's end
    C = CT_C; s = n.dot(PSX_LIGHT) + 0.14 * _nz.noise(p * 15); far = sstep((abs(p.x) - 0.66) / 0.42) * sstep((p.z - 0.85) / 0.2) + 0.22 * _nz.noise(p * 9)
    v = abs(_nz.noise(p * 13 + _V((2, 8, 3)))); c = C["wingl"] if s > 0.60 else (C["wing"] if s > -0.05 else C["wing"].lerp(C["wingd"], 0.6))
    if ao < 0.66: c = c.lerp(C["wingd"], min(0.9, (0.66 - ao) * 2.6))
    if far > 0.25: c = c.lerp(C["rawl"] if s > 0.6 else (C["raw"] if ao > 0.45 else C["rawd"]), min(0.92, (far - 0.25) * 1.7))
    if v < 0.012 and _nz.noise(p * 4) > 0.05: c = c.lerp(C["raw"], 0.32)
    if _nz.noise(p * 7 + _V((4, 4, 1))) > 0.3: c = c.lerp(C["wingd"], 0.3)
    return psx_lit(c, n, max(ao, 0.5), p=p)


def pr_raw(p, n, ao, e):   # its inside: wet red before, going to dead flesh behind, at its root and down its points
    C = CT_C; s = n.dot(PSX_LIGHT); w = _nz.noise(_V((p.x * 42, p.y * 8, p.z * 2.6))) + 0.35 * _nz.noise(_V((p.x * 95, p.y * 20, p.z * 7))); g = _nz.noise(p * 8)
    c = C["rawd"] if ao < 0.5 or w < -0.32 else (C["rawl"].lerp(C["raw"], 0.4) if s > 0.45 and w > 0.16 else C["raw"].lerp(C["rawd"], 0.35 if w < 0.0 else 0.0))
    old = min(0.85, max(0.0, (GROUND + 1.02 - p.z) * 2.0) + 0.25 * g + (0.40 + 0.9 * max(0.0, p.z - GROUND - 1.02) if n.y > 0.1 else 0.0))
    if old > 0.05: c = c.lerp(C["wing"] if s > 0.5 and w > 0.0 else C["wing"].lerp(C["wingd"], 0.65), old)
    return psx_lit(c, n, max(ao, 0.5), p=p)


def pr_gore(p, n, ao, e):   # wet and red
    C = CT_C; s = n.dot(PSX_LIGHT); return psx_lit(C["rawl"] if s > 0.55 else (C["raw"] if _nz.noise(p * 30) > -0.25 else C["rawd"]), n, max(ao, 0.5), metal=True, p=p)


COURT["praetor"] = praetor; RAGDOLL.add("praetor")
