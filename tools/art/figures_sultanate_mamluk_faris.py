# The Mamluk Faris (class B, 32 mm, 2026-12-30; one body for his three kits). Run by make_figures.py in its own names, after figures_sultanate.py and
# figures_sultanate_sapper.py (whose g_*, s_*, sg_* and sp_* helpers it uses); it takes the place of the first one there, which was made without the
# owner's pictures. Every plate names the bone it rides (web/src/anim/plated.ts); the coat, its lamellar skirts and the cloak name none: the page hangs them.
#
# On the owner's references, cues only: a broad slave-knight in full harness, a spiked helm over a hidden face, a cloak, laced armour, a sash, a long gun on his
# back. This project's own: he is a horseman whose horse is dead, and he wears it. Its face plate is his left shoulder and its tail hangs from his helm; spurs at
# his heels, the reins and bells at his hip; a swollen, fluted helm with two arched eyes and a leaf-ended nose bar over a mail curtain; a mirror plate
# with an eight-pointed star. The seat colour is the horsetail, the cloak and the sash. Empty hands: the page arms him (web/src/anim/loadout.ts).
def mamluk_faris():
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 760; PAINT = sg_paint
    TEX_SIZES = {"Body": 512, "Chest": 1024, "Helmet": 768, "Coat": 1024, "Robe": 512, "Pauldrons": 640, "Hip": 768, "KitScabbard": 256, "KitHolsters": 256, "density": 360}
    V_ = Vector; Z = V_((0, 0, 1)); cs, sn_, rad_ = math.cos, math.sin, math.radians; TAU = 2 * math.pi; hb = lambda: bpy.data.objects["human"]
    hx = lambda h: V_(tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)))
    SGC.update({k: hx(h) for k, h in dict(fst="828d93", fstd="30373c", fstl="cbd4d7", dk="4b555c", dkd="171a1d", dkl="87939a", fgd="a67a2c", fgdd="573b16", fgdl="d6b060", grn="2c6657", grnd="102b26", grnl="4a8f7b",
        saf="7b5a2b", safd="463115", safl="997341", fle="5a3822", fled="301d11", flel="845832", lac="8a2a1c", lacd="4d130d", lacl="a64030", mlk="4e575c", mlkd="25292c", mlkl="818b90", vial="3a4a42", viall="5d7065", viald="1c2622").items()})
    st = sgm(sp_steel("fst", wear=0.12), "a2abb0"); gd = sgm(sp_flat("fgd", 0.25), "c8963a"); lea = sgm(sp_flat("fle"), "5a3822"); ink = sgm(s_ink, "1c1a17"); drk = sgm(sp_steel("dk", wear=0.2), "59646b"); lac = sgm(sp_flat("lac"), "a8321f")
    def rings_(p, n, ao, u=None):   # mail in links big enough to live through the low-resolution pass
        a = (math.atan2(p.x, -p.y) * 0.17 if u is None else u) / 0.036; k = p.z / 0.028; row = math.floor(k); q = (a + 0.5 * (row % 2)) % 1.0 - 0.5; h = k - row - 0.5; d = math.hypot(q, h)
        return SGC["mlkd"] if d < 0.2 or d > 0.52 else sl("mlkl" if h > 0 and n.dot(PSX_LIGHT) > -0.35 else "mlk", p, n, 1.0, metal=True)
    def rings_arm(p, n, ao):
        x = "L" if p.x > 0 else "R"; e, w, h = JOINTS[f"lowerarm01.{x}"], JOINTS[f"wrist.{x}"], JOINTS[f"upperarm01.{x}"]; best = None
        for a, b, o in ((h, e, 0.0), (e, w, (e - h).length)):
            d = (b - a).normalized(); t = min(max((p - a).dot(d), -0.1 if o == 0 else 0.0), (b - a).length); q = p - a - d * t
            if best is None or q.length < best[0]: best = (q.length, o + t, d, q)
        _, t, d, q = best; f = (V_((0, -1, 0)) - d * -d.y).normalized(); return rings_(V_((0, 0, t)), n, ao, math.atan2(q.dot(f.cross(d)), q.dot(f)) * 0.085)
    ml = sgm(rings_, "3e4143"); mla = sgm(rings_arm, "3e4143"); saf = sgm(s_wool("saf", folds=1, mud=0.35), "9a7430")
    sk = sgm(sg_body(rings_, rings_arm, sp_flat("saf"), sp_flat("fle"), sp_flat("fle"), sp_flat("fle"), rings_), "3e4143")
    sg_man("maxmuscle-averageweight", 2, 760, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, ink, lea, bulk=0.016, arms_out=0.05, lean=0.01)
    toes = {}
    for s, x in (("L", 1), ("R", -1)):
        a = JOINTS[f"foot.{s}"]; vs = [v.co.copy() for v in hb().data.vertices if v.co.x * x > 0 and v.co.z < 0.07]; t = max(vs, key=lambda q: (q - a).to_2d().length if q.y < a.y else 0)
        d = V_((t.x - a.x, t.y - a.y, 0)).normalized(); toes[s] = (a, d, max((q - a).dot(d) for q in vs))
    toeless_feet(sk); pants = sg_salvar(saf, 0.90, 1.12); H = SgHead()
    def rail(pts, r, m, bone=None, closed=False, sides=0): return g_bead(pts, r, m, bone, closed, sides or (3 if not isinstance(r, (list, tuple)) and r < 0.0095 else 4))
    def ringp(c, u1, u2, r, n): return [c + (u1 * sn_(TAU * i / n) + u2 * cs(TAU * i / n)) * r for i in range(n)]

    # ================ riding boots: steel shins, knee cups, pointed steel toes, spurs ================
    module("Hip")
    for s, x in (("L", 1), ("R", -1)):
        k, a = JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; a0 = a - Z * 0.02; L = (k - a0).length; b = f"lowerleg.{s}"; fr = V_((0.24 * x, -1, 0)).normalized(); d, u1, u2 = g_frame(a0, k, fr)
        sp_out(g_turn(a0, k, [(0.0, 0.060), (0.06, 0.060), (0.14, 0.072), (0.24, 0.084), (L * 0.86, 0.086), (L * 0.9, 0.098)], lea, b, 11, fr, caps=(False, False), sharp=80), (a0, d))
        pr = [(0.055, 0.070), (0.14, 0.085), (0.24, 0.096), (L * 0.84, 0.094)]
        g_loft([[a0 + d * t + (u1 * sn_(q) + u2 * cs(q)) * (r + 0.014 * max(0.0, cs(q)) ** 8) for q in (rad_(-72 + 24 * i) for i in range(7))] for t, r in pr], st, b, closed=False, thick=0.009, sharp=30)   # keeled
        for t, r in (pr[0], pr[-1]): rail([a0 + d * t + (u1 * sn_(q) + u2 * cs(q)) * (r + 0.004 + 0.014 * max(0.0, cs(q)) ** 8) for q in (rad_(-72 + 24 * i) for i in range(7))], 0.0100, gd, b)
        for i in (-72, 72): rail([a0 + d * t + (u1 * sn_(rad_(i)) + u2 * cs(rad_(i))) * r for t, r in pr], 0.0085, gd, b)
        c = k + fr * 0.092; bn = f"upperleg.{s}+lowerleg.{s}"
        g_turn(c, c + fr, [(-0.05, 0.096), (0.004, 0.090), (0.030, 0.056), (0.050, 0.008)], st, bn, 9, Z); _, k1, k2 = g_frame(c, c + fr, Z); rail(ringp(c - fr * 0.030, k1, k2, 0.095, 10), 0.0105, gd, bn, True)
        a_, fd, ln = toes[s]; sd = Z.cross(fd); g = V_((a_.x, a_.y, GROUND)); rings = []
        for t, z, w, h, tilt in ((-0.058, 0.045, 0.050, 0.047, 0), (0.0, 0.050, 0.058, 0.052, 0), (ln - 0.075, 0.037, 0.058, 0.041, 0), (ln - 0.018, 0.030, 0.046, 0.031, 0.1), (ln + 0.018, 0.030, 0.026, 0.021, 0.4), (ln + 0.046, 0.046, 0.008, 0.008, 0.8)):
            c = g + fd * t + Z * z; up = Z * cs(tilt) - fd * sn_(tilt); rings.append([c + sd * cs(q) * w + up * sn_(q) * h for q in (TAU * i / 8 for i in range(8))])
        for r_ in rings:
            for p in r_: p.z = max(p.z, GROUND + 0.001)
        g_loft(rings, st, b, sharp=50)
        for i in (1, 2, 3): rail([p + Z * 0.002 for p in rings[i] if p.z > GROUND + 0.004], 0.0085, gd, b)
        hl = g - fd * 0.052 + Z * 0.062   # the spur: a yoke round the heel, a shank, a wheel
        rail([hl + fd * 0.055 + sd * 0.056, hl - fd * 0.004 + sd * 0.034, hl - fd * 0.018, hl - fd * 0.004 - sd * 0.034, hl + fd * 0.055 - sd * 0.056], 0.0095, gd, b); rail([hl - fd * 0.016, hl - fd * 0.050 + Z * 0.012], 0.0095, gd, b)
        w = hl - fd * 0.066 + Z * 0.016; g_plate([w + (fd * cs(TAU * i / 12) + Z * sn_(TAU * i / 12)) * (0.030 if i % 2 == 0 else 0.013) for i in range(12)], sd, 0.009, gd, b)

    # ================ the coat, split to ride in; over it a skirt of laced steel plates at either hip ================
    grs = sgm(s_wool("grn", folds=0, mud=0.0), "2b5f52"); green = s_wool("grn", folds=1, hem=None, mud=0.35)
    co = sg_coat(sgm(green, "2b5f52"), 0.39, 0.320, 40, 1.0, pants, 170, 0.0, r_top=0.180)
    module("Coat"); y_ = sg_mid(1.0).y
    bm = bmesh.new(); bm.from_mesh(co.data); nb = {}   # the braid: along its open edges and foot
    for e in bm.edges:
        if e.is_boundary and max(v.co.z for v in e.verts) < 0.95:
            for v, w in ((e.verts[0], e.verts[1]), (e.verts[1], e.verts[0])): nb.setdefault(v, []).append(w)
    best = []
    for e0 in (v for v in nb if len(nb[v]) == 1):
        run, seen = [e0], {e0}
        while True:
            nx = [w for w in nb[run[-1]] if w not in seen]
            if not nx: break
            run.append(nx[0]); seen.add(nx[0])
        if len(run) > len(best): best = run
    pts = [co.matrix_world @ v.co for v in best]; bm.free(); keep_ = [pts[0]]
    for p in pts[1:]:
        if (p - keep_[-1]).length > 0.040: keep_.append(p)
    print("BRAID", len(keep_)); rail([p + V_((p.x, p.y - y_, 0)).normalized() * 0.007 for p in keep_], 0.0150, gd)
    under = [co, *pants]; bpy.context.view_layer.update()
    ROWS = [(1.000, 0.905), (0.920, 0.815), (0.830, 0.725), (0.740, 0.632)]
    def lap(p, n, ao):   # a plate: a bright foot, a red lace across its head
        zr = [r for r in ROWS if r[1] - 0.01 <= p.z <= r[0] + 0.01]; z0, z1 = zr[0] if zr else ROWS[-1]; t = (z0 - p.z) / (z0 - z1)
        if 0.24 < t < 0.36: return sl("lac", p, n, 1.0)
        return sl("fstl" if t > 0.86 else ("fst" if n.dot(PSX_LIGHT) > -0.35 else "fstd"), p, n, max(ao, 0.6), metal=True)
    lp = sgm(lap, "8d969b"); under = list(MODULES["Coat"]) + pants; dg_ = {}
    def off(z, q):   # how far out the skirt is there, or a little to either side: the plates bridge its folds
        k_ = (round(z, 3), round(q / 4))
        if k_ not in dg_: p, _ = sg_front(z, k_[1] * 4, 0, under); dg_[k_] = min(max((V_((p.x, p.y, z)) - V_((0, y_, z))).length, 0.17), 0.36)
        return dg_[k_]
    def reach(z, q): return max(off(z, q + e) for e in (-14, -7, 0, 7, 14))
    for x in (1, -1):
        for j, (z0, z1) in enumerate(ROWS):
            a0, a1, k = 36 - 2 * j, (132 if x > 0 else 172), (6 if x > 0 else 8)
            for i in range(k):
                am = a0 + (a1 - a0) * (i + 0.5) / k; hw = (a1 - a0) / k * 0.5 * 0.90; co_ = []
                for z, o in ((z0, 0.012), (z1, 0.030)):
                    for q in (am - hw, am + hw):
                        ln = reach(z, q * x); d = V_((sn_(rad_(q * x)), -cs(rad_(q * x)), 0)); co_.append(V_((0, y_, z)) + d * (ln + o))
                o_ = V_((sn_(rad_(am * x)), -cs(rad_(am * x)), 0)); f = [co_[0], co_[1], co_[3], co_[2]]
                g_mesh([p + o_ * 0.006 for p in f] + [p - o_ * 0.006 for p in f], [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], lp if j < 3 else lp, None, 20)
        # their gilt foot
        z = ROWS[-1][1]; rl = []
        for i in range(7 if x > 0 else 10):
            q = rad_((30 + (102 * i / 6 if x > 0 else 142 * i / 9)) * x); ln = reach(z, math.degrees(q)); rl.append(V_((0, y_, z)) + V_((sn_(q), -cs(q), 0)) * (ln + 0.032))
        rail(rl, 0.0135, gd)

    # ================ the trunk: five laced courses, a mirror plate before and behind, straps over the shoulders ================
    module("Chest"); C5 = [(1.040, 1.118), (1.112, 1.190), (1.184, 1.262), (1.256, 1.334), (1.328, 1.395)]; TW = 0.050
    def course(p, n, ao):   # tall plates, a seam between them, a red lace
        j = min(range(5), key=lambda i: abs(p.z - sum(C5[i]) / 2)); v = (p.z - C5[j][0]) / (C5[j][1] - C5[j][0]); u = (math.atan2(p.x, -p.y) * 0.19 / TW + 0.5 * (j % 2)) % 1.0
        if u < 0.17: return SGC["dkd"]
        return sl("dkl" if v < 0.24 else "dk", p, n, max(ao, 0.55), metal=True)
    cm = sgm(course, "59646b"); trunk = []
    for j, (z0, z1) in enumerate(C5): o, r = sg_shell([(z0, 0.040), (z1, 0.024 if j < 4 else 0.010)], cm, "chest", 20, thick=0.010); trunk.append(o)
    bpy.context.view_layer.update()
    for s in ("L", "R"):
        sg_sleeve(s, grs, 0.05, 1.12, 0.092, 0.088, 0.05, n=10, bone=None); w = 0.95; b = f"lowerarm.{s}"; sg_bracer(s, st, None, 0.16, w, 0.074, 0.056, seg=10); e, wr = JOINTS[f"lowerarm01.{s}"], JOINTS[f"wrist.{s}"]
        d, sd, f = g_frame(e, wr)
        for t, r in ((0.16, 0.076), (0.52, 0.074), (w, 0.058)): rail(ringp(e.lerp(wr, t), sd, f, r, 10), 0.0100, gd, b, True)
        o_ = V_((1 if s == "L" else -1, 0.25, 0)); o_ = (o_ - d * o_.dot(d)).normalized(); c = e + o_ * 0.036   # the elbow's cup, drawn out to a point
        g_turn(c, c + (o_ - d * 0.25).normalized(), [(-0.02, 0.068), (0.012, 0.062), (0.036, 0.036), (0.066, 0.004)], st, b, 8, d)
    def mirror(a, z, r, bone="chest"):
        p, d = sg_front(z, a, 0.0, trunk); d = (d + Z * 0.06).normalized(); C = p - d * 0.004; u1 = Z.cross(d).normalized(); u2 = d.cross(u1)
        def f(q, n, ao):
            w = q - C; u, v = w.dot(u1), w.dot(u2); h = math.hypot(u, v) / r
            return sl("fst", q, n, ao, metal=True) if h > 0.70 or n.dot(d) < 0.4 else sl("fgdd", q, n, 1.0)
        g_turn(C, C + d, [(0, r), (0.016, r * 0.97), (0.026, r * 0.80), (0.026, r * 0.02)], sgm(f, "8d969b"), bone, 16, Z, sharp=30); rail(ringp(C + d * 0.012, u1, u2, r, 16), 0.0135, gd, bone, True)
        star = [C + d * 0.030 + (u1 * sn_(TAU * i / 16) + u2 * cs(TAU * i / 16)) * r * (0.72 if i % 2 == 0 else 0.44) for i in range(16)]
        g_mesh([C + d * 0.052, *star], [(0, 1 + i, 1 + (i + 1) % 16) for i in range(16)], st, bone, 10); g_turn(C + d * 0.040, C + d * 0.1, [(0, r * 0.24), (0.014, r * 0.20), (0.022, 0.004)], gd, bone, 8, Z)
        return C, d, u1, u2
    C, d, u1, u2 = mirror(0, 1.222, 0.106)
    def strap(q0, q1, n=6, w=0.021):   # a strap laid on the armour between two points (degrees, height)
        ps = []
        for i in range(n + 1):
            t = i / n; p, dd = sg_front(q0[1] + (q1[1] - q0[1]) * t, q0[0] + (q1[0] - q0[0]) * t, 0.007, trunk); ps.append((p, dd))
        rs = []
        for i, (p, dd) in enumerate(ps): t = (ps[min(i + 1, n)][0] - ps[max(i - 1, 0)][0]).normalized(); sd = t.cross(dd).normalized(); rs.append([p - sd * w - dd * 0.012, p - sd * w + dd * 0.006, p + sd * w + dd * 0.006, p + sd * w - dd * 0.012])
        g_loft(rs, lea, "chest", sharp=30); return ps
    for x in (1, -1): strap((22 * x, 1.31), (33 * x, 1.40), 3); strap((36 * x, 1.21), (78 * x, 1.19), 4); q = sg_front(1.335, 24 * x, 0.014, trunk); g_studs([q], gd, "chest", 0.018)
    g_bead([p + Z * 0.0 for p in sg_ring(1.402, 16, 0.012)], 0.016, lea, "chest", True, 5)

    # ================ sash, belt, five rounds, a powder flask, the reins ================
    module("Body"); sg_shell([(0.995 + 0.074 * i / 5, 0.046 + (0.012 if i % 2 else 0.0)) for i in range(6)], "accentcloth", "pelvis", 20)
    module("Coat"); pn = sg_panel("accentcloth", [0.99, 0.90, 0.80, 0.70, 0.60, 0.50, 0.41], (0.082, 0.098), 0.020, [o for o in MODULES["Coat"]] + pants, cols=6, wave=0.007, sweep=0.0); P0 = [pn.matrix_world @ v.co for v in pn.data.vertices]
    rail([p + V_((-0.002, -0.004, 0)) for p in P0[0::7]] + [p + V_((0, -0.004, -0.003)) for p in P0[-7:]][1:-1] + [p + V_((0.002, -0.004, 0)) for p in P0[6::7]][::-1], 0.0125, gd)
    module("Hip"); bl, _ = sg_shell([(0.948, 0.044), (0.955, 0.058), (1.000, 0.058), (1.007, 0.044)], lea, "pelvis", 18); bpy.context.view_layer.update()
    p, d = sg_front(0.978, 0, 0.058); g_turn(p - d * 0.01, p + d, [(0, 0.056), (0.016, 0.052), (0.022, 0.034), (0.034, 0.028), (0.044, 0.004)], gd, "pelvis", 8, Z, sharp=30)
    glow = sgm(sp_flat("vial"), "3a4a42")   # (dull: a lit green read as something stray)
    for i in range(5):   # the alchemical rounds, in loops
        p, d = sg_front(0.978, -24 - 11.5 * i, 0.076, [bl]); g_turn(p - Z * 0.060, p + Z, [(0, 0.0165), (0.010, 0.0185), (0.086, 0.0185)], gd, "pelvis", 6, d); g_turn(p + Z * 0.024, p + Z, [(0, 0.0170), (0.018, 0.0150), (0.034, 0.004)], glow, "pelvis", 6, d); g_box(p + Z * 0.0 + d * 0.012, (0.043, 0.020, 0.022), lea, "pelvis", (Z.cross(d).normalized(), d, Z), 0.004)
    a = 100; p, d = sg_front(0.93, -a, 0.10, [bl, co]); sd = Z.cross(d).normalized(); ax = (d * 0.0 + Z * -0.9 + sd * 0.3).normalized()   # the flask: a horn bound in brass
    q0 = p + Z * 0.05; g_bead(g_curve([q0, q0 + ax * 0.07 + d * 0.006, q0 + ax * 0.14 + sd * 0.02, q0 + ax * 0.19 + sd * 0.065], 2), [0.034, 0.036, 0.034, 0.030, 0.024, 0.017, 0.010], sgm(sp_flat("cream"), "c8bca0"), "pelvis", sides=7); g_turn(q0 - ax * 0.018, q0 + ax, [(0, 0.030), (0.012, 0.039), (0.03, 0.039)], gd, "pelvis", 8, d)
    p, d = sg_front(0.965, 74, 0.075, [bl]); sd = Z.cross(d).normalized()   # the reins, coiled, a bit's ring on them
    for k_, (w, h, o) in enumerate(((0.050, 0.120, 0.0), (0.036, 0.095, 0.016))): rail([p + d * (o + 0.05 + 0.012 * k_) - Z * (h * 1.0) + sd * (w * sn_(TAU * i / 12)) + Z * (h * cs(TAU * i / 12)) for i in range(12)], 0.0125, lea if k_ else lac, "pelvis", True)
    q = p + d * 0.075 - Z * 0.02; rail(ringp(q, sd, Z, 0.030, 8), 0.0100, st, "pelvis", True)

    # what tells one loadout from another from behind and from the side; the page shows the one that goes with his weapons (loadout.ts: shows)
    module("KitScabbard"); p, d = sg_front(0.93, 84, 0.040, [bl, *MODULES["Coat"]]); q0 = p + Z * 0.10; ax = V_((d.x * 0.10, 0.62, -0.80)).normalized(); up_ = d.cross(ax).normalized()   # his great sword's empty scabbard, behind his left hip
    SC = [(0.0, 0.050, 0.0), (0.18, 0.050, 0.004), (0.36, 0.056, 0.016), (0.50, 0.068, 0.034), (0.60, 0.062, 0.056), (0.68, 0.030, 0.078)]; ctr = lambda t, w, c: q0 + ax * t + up_ * c
    g_loft([[ctr(t, w, c) + up_ * (cs(TAU * i / 8) * w) + d * (sn_(TAU * i / 8) * 0.020) for i in range(8)] for t, w, c in SC], sgm(sp_flat("cream"), "c8bca0"), "pelvis", sharp=30)
    for t, w, c, h in ((0.0, 0.050, 0.0, 0.040), (0.24, 0.052, 0.007, 0.026), (0.60, 0.062, 0.056, 0.070)): g_loft([[ctr(t + e, w, c + (0.02 if e > 0.05 else 0)) + up_ * (cs(TAU * i / 8) * (w + 0.007) * (0.62 if e > 0.05 else 1)) + d * (sn_(TAU * i / 8) * 0.027) for i in range(8)] for e in (0.0, h)], gd, "pelvis", sharp=30)
    module("KitHolsters")   # two long saddle holsters, a fur flap on each, for the one with pistols
    fur = sgm(sp_flat("cream"), "c8bca0")
    for a in (106, -118):
        p, d = sg_front(0.93, a, 0.075, [bl, *MODULES["Coat"]]); sd = Z.cross(d).normalized(); ax = (Z * -0.96 + sd * (0.16 if a > 0 else -0.16) + d * 0.10).normalized(); q0 = p + Z * 0.045; s2 = ax.cross(d).normalized()
        g_loft([[q0 + ax * t + s2 * (cs(TAU * i / 8) * w) + d * (sn_(TAU * i / 8) * h) for i in range(8)] for t, w, h in ((0.0, 0.062, 0.036), (0.12, 0.060, 0.036), (0.26, 0.044, 0.030), (0.34, 0.036, 0.026))], lea, "pelvis", sharp=40)
        g_loft([[q0 + ax * t + s2 * (cs(TAU * i / 8) * w) + d * (sn_(TAU * i / 8) * h + 0.004) for i in range(8)] for t, w, h in ((-0.030, 0.050, 0.030), (0.0, 0.074, 0.046), (0.075, 0.078, 0.050), (0.105, 0.066, 0.044))], fur, "pelvis", sharp=40)
        g_loft([[q0 + ax * t + s2 * (cs(TAU * i / 8) * w) + d * (sn_(TAU * i / 8) * h) for i in range(8)] for t, w, h in ((0.31, 0.044, 0.034), (0.365, 0.038, 0.030))], gd, "pelvis", sharp=40)

    # ================ the shoulders: three lames on his right, his horse's face plate on his left ================
    module("Pauldrons"); global psx_shell; was = psx_shell; psx_shell = lambda *a, **k: None   # (only where the plates lie: they are drawn here)
    try: PLS = {"R": arm_plates("R", [st], plates=((0.036, -0.035, 0.115), (0.022, 0.055, 0.085), (0.008, 0.120, 0.090)), room=0.026), "L": arm_plates("L", [st], plates=((0.024, -0.030, 0.110), (0.012, 0.060, 0.085), (0.004, 0.120, 0.085)), room=0.022)}
    finally: psx_shell = was
    for s, PL in PLS.items():
        for k_, pl in enumerate(PL):
            an = [-pl[6] + 2 * pl[6] * i / 8 for i in range(9)]; bn = ("chest+upperarm." if k_ == 0 else "upperarm.") + s
            g_loft([[plate_point(pl, t, a, o)[0] for a in an] for t, o in (((0.0, -0.032), (0.3, 0.0), (1.0, 0.004)) if k_ == 0 else ((0.0, -0.004), (1.0, 0.004)))], st, bn, closed=False, thick=0.010, sharp=50); rail([plate_point(pl, 1.0, a, 0.005)[0] for a in an], 0.0135, gd, bn)
        if s == "R": g_studs([plate_point(pl, 0.55, a, 0.002) for pl in PL[:2] for a in (-54, 54)], gd, "upperarm.R", 0.015); c, u = plate_point(PL[0], 0.50, 0, 0.0); _, q1, q2 = g_frame(c, c + u, PL[0][1]); g_turn(c, c + u, [(-0.004, 0.044), (0.010, 0.040), (0.018, 0.024), (0.030, 0.018), (0.046, 0.002)], gd, "chest+upperarm.R", 8, PL[0][1], sharp=30)
    # the horse's face: long, keeled, two hooded eyes, ears, a spike at the brow. It lies down the arm, its brow at the neck.
    pl = PLS["L"][0]; ad, sd, up = pl[1], pl[2], pl[3]; o0, un = plate_point(pl, 0.0, 0, 0.030); wy = (ad * 0.96 - up * 0.28).normalized(); nr = (up - wy * up.dot(wy)).normalized(); sd = wy.cross(nr).normalized(); b = "chest+upperarm.L"; o0 = o0 - wy * 0.050 + nr * 0.004
    CH = [(0.0, 0.040, 0.000), (0.030, 0.062, 0.014), (0.080, 0.074, 0.024), (0.125, 0.070, 0.028), (0.185, 0.050, 0.028), (0.250, 0.040, 0.022), (0.300, 0.047, 0.012), (0.330, 0.034, 0.000)]
    F = lambda t, x, o=0.0: (lambda w, h: o0 + wy * t + sd * x + nr * (h + 0.030 - 0.055 * abs(x / 0.074) ** 1.7 + (0.012 if abs(x) < 0.004 else 0) + o))(*[a + (b_ - a) * f for (a, b_), f in ((lambda i: (((CH[i][1], CH[i + 1][1]), (t - CH[i][0]) / (CH[i + 1][0] - CH[i][0])), ((CH[i][2], CH[i + 1][2]), (t - CH[i][0]) / (CH[i + 1][0] - CH[i][0]))))(min(max(i for i in range(len(CH)) if CH[i][0] <= t + 1e-9), len(CH) - 2)))])
    XS = (-1, -0.66, -0.3, 0, 0.3, 0.66, 1); g_loft([[F(t, w * x) for x in XS] for t, w, _ in CH], st, b, closed=False, thick=0.012, sharp=24)
    rail([F(t, -w, 0.002) for t, w, _ in CH] + [F(CH[-1][0], 0, 0.002)] + [F(t, w, 0.002) for t, w, _ in CH][::-1] + [F(0, 0, 0.002)], 0.0125, gd, b, True)
    for x in (1, -1):
        c = F(0.104, x * 0.042, 0.012); nn = (nr + sd * x * 0.75).normalized(); e1 = (wy - nn * wy.dot(nn)).normalized(); e2 = nn.cross(e1); ey = [c + (e1 * cs(TAU * i / 8) * 0.034 + e2 * sn_(TAU * i / 8) * 0.023) for i in range(8)]
        g_mesh([c + nn * 0.006, *[p + nn * 0.004 for p in ey]], [(0, 1 + i, 1 + (i + 1) % 8) for i in range(8)], ink, b, thick=0.005); rail([p + nn * 0.006 for p in ey], 0.0095, gd, b, True)
        g_mesh([F(0.006, x * 0.020, 0.0), F(0.034, x * 0.056, 0.0), F(0.0, x * 0.052, 0.074), F(0.030, x * 0.030, 0.012)], [(0, 1, 2), (1, 3, 2), (3, 0, 2), (0, 3, 1)], st, b, 20)   # an ear
        g_mesh([F(0.300, x * 0.020, 0.004), F(0.316, x * 0.030, 0.004), F(0.306, x * 0.036, 0.004), F(0.290, x * 0.030, 0.004)], [(0, 1, 2, 3)], ink, b, thick=0.005)   # a nostril
    c = F(0.052, 0, 0.0); g_turn(c, c + nr, [(-0.004, 0.026), (0.010, 0.022), (0.018, 0.013), (0.066, 0.002)], gd, b, 7, wy)

    # ================ the cloak: from both shoulders down his back, a chain across the collar ================
    module("Robe"); bpy.context.view_layer.update(); NC = 25; CR = [(1.430, 0.125, 0.002), (1.36, 0.165, 0.008), (1.24, 0.195, 0.015), (1.08, 0.222, 0.022), (0.90, 0.250, 0.029), (0.70, 0.274, 0.036), (0.52, 0.292, 0.042), (0.36, 0.306, 0.047)]
    y0 = sg_mid(1.2).y; own = [hb(), *trunk, bl, *MODULES["Coat"]]; grid = []; PL_ = lambda t: (lambda u: 1 - 4 * abs(u - 0.5) if u < 0.75 else -1 + 4 * (u - 0.75))((t * 4.0 + 0.10 * sn_(t * 11)) % 1.0)   # four pleats, sharp-edged
    for j, (z, r0, amp) in enumerate(CR):
        row = []; a0, a1 = 114 - 2 * j / 7, 206 - 14 * j / 7   # (from his left shoulder: his right back stays bare plate)
        for i in range(NC):
            t = i / (NC - 1); q = rad_(a0 + (a1 - a0) * t); d = V_((sn_(q), -cs(q), 0)); c = V_((0, y0, z)); at = _cast(own, c + d * 0.7, -d, 0.0); ln = max(r0, min((at - c).length + 0.026, 0.40) if at is not None and z < 1.3 else 0); row.append([c + d * (ln + amp * (1 + PL_(t))) + Z * ((0.014 * sn_(t * 23)) if j == 7 else 0), d, ln])
        if grid:
            for k_, c_ in enumerate(row):
                w = grid[-1][k_][2]
                if c_[2] < w: c_[0] = c_[0] + c_[1] * (w - c_[2]); c_[2] = w
        grid.append(row)
    G = [[c[0] for c in r] for r in grid]; g_loft(G, "accentcloth", None, closed=False, thick=0.014, sharp=35)
    ed = [r[0] for r in G] + G[-1][1:-1] + [r[-1] for r in G][::-1]; rail([p + V_((p.x, p.y - y0, 0)).normalized() * -0.004 for p in ed], 0.0150, gd)
    module("Chest"); g_bead([p - Z * 0.004 for p in G[0]], 0.020, "accentcloth", "chest", sides=5); cl = []
    for x, e in ((1, G[0][0]), (-1, G[0][-1])):   # over each shoulder to a clasp at the collarbone
        p, d = sg_front(1.372, 34 * x, 0.012, trunk); top = V_((0.105 * x, y0 - 0.01, 0)); at = _cast([hb(), *trunk], V_((top.x, top.y, 1.9)), V_((0, 0, -1)), 0.024); g_bead(g_curve([e, at if at is not None else V_((top.x, top.y, 1.47)), p + Z * 0.012], 3), 0.022, "accentcloth", "chest", sides=5)
        dd = (d + Z * 0.35).normalized(); g_turn(p, p + dd, [(-0.004, 0.036), (0.014, 0.033), (0.020, 0.018), (0.028, 0.003)], gd, "chest", 8, Z, sharp=30); cl.append(p + dd * 0.012)
    rail([cl[1].lerp(cl[0], t) + V_((0, -0.022 * sn_(math.pi * t), -0.034 * sn_(math.pi * t))) for t in (0, 0.2, 0.4, 0.6, 0.8, 1.0)], 0.0110, gd, "chest")

    # ================ the head: mail to the eyes, a steel half mask, the fluted helm, the tail ================
    module("Helmet"); sg_veil(H, ml, -0.215, 0.106, 0.085, n=16, top=0.03, rows=4)
    R = 0.118; US = (0.052, 0.030, 0.008, -0.016, -0.040); AN = [-84 + 14 * i for i in range(13)]   # the half mask, the eyes sunk in it
    G2 = lambda a, u: math.exp(-((abs(a) - 27) / 13) ** 2 - ((u - 0.008) / 0.017) ** 2)
    g_loft([[H((R - 0.026 * G2(a, u)) * sn_(rad_(a)), u, (R - 0.026 * G2(a, u)) * 1.13 * cs(rad_(a))) for a in AN] for u in US], st, "head", closed=False, sharp=40); FP = lambda a, u, o=0.0: H((R + o) * sn_(rad_(a)), u, (R + o) * 1.13 * cs(rad_(a)))
    rail([FP(a, -0.040 - 0.010 * (1 - (a / 84) ** 2), 0.002) for a in AN], 0.0100, gd, "head")
    for x in (1, -1):
        ey = [FP(x * a, u, 0.000) for a, u in ((9, 0.004), (17, 0.021), (30, 0.026), (43, 0.017), (49, 0.004), (38, -0.010), (22, -0.011))]; g_mesh([p + H.f * 0.002 for p in ey], [tuple(range(7))], ink, "head", thick=0.004)
        g_bead([FP(x * a, u, o) for a, u, o in ((5, 0.022, 0.010), (16, 0.037, 0.013), (30, 0.043, 0.013), (45, 0.034, 0.011), (58, 0.010, 0.006), (62, -0.012, 0.003))], [0.0100, 0.0135, 0.0140, 0.0125, 0.0095, 0.0050], gd, "head", sides=5)   # the brow, arched and running down past the eye
        # a cheek plate over the mail
        ck = [[FP(x * a, u, 0.012 + 0.10 * max(0.0, -0.04 - u)) for a in (a0_, (a0_ + a1_) / 2, a1_)] for u, a0_, a1_ in ((-0.030, 44, 96), (-0.075, 40, 92), (-0.120, 44, 82), (-0.150, 54, 66))]; g_loft(ck, st, "head", closed=False, thick=0.010, sharp=50); rail([r[0] for r in ck] + [ck[-1][1]] + [r[2] for r in ck][::-1], 0.0095, gd, "head")
    nb_ = [(0.080, 0.012, 0.020), (0.030, 0.011, 0.026), (-0.020, 0.012, 0.034), (-0.048, 0.027, 0.036), (-0.070, 0.022, 0.034), (-0.098, 0.002, 0.026)]   # the nose bar, ending in a leaf
    N_ = lambda x, u, o: H(x, u, R * 1.13 + o); g_loft([[N_(-w, u, o), N_(0, u, o + 0.013), N_(w, u, o), N_(0, u, o - 0.012)] for u, w, o in nb_], gd, "head", sharp=20)
    # the helm: swollen above its band, twelve flutes that lean round it
    nf = 12; prof = [(0.050, 0.121, 0.0), (0.080, 0.137, 0.05), (0.120, 0.146, 0.10), (0.160, 0.140, 0.10), (0.200, 0.114, 0.08), (0.232, 0.076, 0.05), (0.256, 0.040, 0.0), (0.268, 0.026, 0.0)]; rs = []
    for j, (u, r, am) in enumerate(prof): rs.append([H(r * (1 - (am if i % 2 else 0)) * sn_(q), u, -0.004 + r * (1 - (am if i % 2 else 0)) * 1.08 * cs(q)) for i in range(nf * 2) for q in [TAU * i / (nf * 2) + j * 0.115]])
    def flute(p, n, ao):   # bright steel, a gilt thread in every other hollow
        a, u, f = H.of(p); j = min(range(len(prof) - 1), key=lambda i: abs(u - (prof[i][0] + prof[i + 1][0]) / 2)); jj = j + min(1.0, max(0.0, (u - prof[j][0]) / (prof[j + 1][0] - prof[j][0]))); q = (math.atan2(a, (f + 0.004) / 1.08) - jj * 0.115) % TAU / TAU * nf; h = q % 1.0
        if abs(h - 0.5) < 0.17: return sl("fgd" if int(q) % 2 == 0 else "fstd", p, n, 1.0)
        return sl("fstl" if n.dot(PSX_LIGHT) > 0.35 else ("fst" if n.dot(PSX_LIGHT) > -0.3 else "fstd"), p, n, max(ao, 0.7), metal=True)
    g_loft(rs, sgm(flute, "a2abb0"), "head", caps=(False, True), sharp=20)
    H.turn([(0.036, 0.122), (0.044, 0.132), (0.072, 0.133), (0.080, 0.122)], gd, 18, cap=False); g_studs([(FP(a, 0.058, 0.014), H.a * sn_(rad_(a)) + H.f * cs(rad_(a))) for a in (-72, -48, -24, 24, 48, 72)], st, "head", 0.0135)
    c = H(0, 0.262, -0.004); g_turn(c, c + H.u, [(0, 0.034), (0.012, 0.036), (0.022, 0.018), (0.050, 0.015), (0.062, 0.026), (0.074, 0.024), (0.086, 0.012)], gd, "head", 8, H.f)
    # the horse's tail: up out of its socket, over and down behind
    for x0, dn, wd, ph in ((0.0, 0.0, 1.0, 0.0), (0.026, 0.045, 0.62, 1.0), (-0.026, 0.075, 0.62, 2.2)):   # three locks
        P5 = g_curve([H(x0 * 0.2, 0.335, -0.004), H(x0 * 0.5, 0.388, -0.022), H(x0 * 0.9, 0.402 - 0.1 * abs(x0), -0.078), H(x0 * 1.3, 0.350, -0.145), H(x0 * 1.7, 0.250, -0.190), H(x0 * 2.0 + 0.008 * sn_(ph), 0.130, -0.208), H(x0 * 2.1 + 0.014 * sn_(ph), 0.010 + dn, -0.218), H(x0 * 1.6, -0.110 + dn * 1.6, -0.226)], 2); W5 = [0.013, 0.024, 0.032, 0.037, 0.040, 0.043, 0.045, 0.046, 0.046, 0.044, 0.042, 0.038, 0.032, 0.021, 0.003]; rs = []
        for i, p in enumerate(P5):
            t = (P5[min(i + 1, len(P5) - 1)] - P5[max(i - 1, 0)]).normalized(); o_ = H.a.cross(t).normalized(); w = W5[i] * wd; rs.append([p + (H.a * sn_(q) + o_ * cs(q) * 0.72) * w * (1.0 if k % 2 == 0 else 0.72) for k in range(8) for q in [TAU * k / 8 + 0.07 * i + ph]])
        g_loft(rs, "accentcloth", "head", sharp=20)
    # his own trunk and thighs are nowhere seen: taken away, or what lies by his hands would be pulled along by them
    bm = bmesh.new(); bm.from_mesh(hb().data); gone = {v for v in bm.verts if 0.50 < v.co.z < 1.37 and not (v.co.z > 0.85 and psx_arm(v.co)[2] < 0.10 and psx_arm(v.co)[1] > 0.10 and abs(v.co.x) > 0.17)}
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v in gone for v in f.verts)], context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS'); bm.to_mesh(hb().data); bm.free()
    global RIG_OFF_ARMS; RIG_OFF_ARMS = {"Coat", "Robe", "Accent"}
    module("Body")


FIG_SULTANATE["mamluk-faris"] = mamluk_faris
