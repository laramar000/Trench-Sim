# The Sultanate's Alchemist (class B, 32 mm, 2026-12-30). Run by make_figures.py in its own names, after figures_sultanate.py (whose g_*, s_* and
# sg_* helpers it uses); it takes the place of the first one there, which was made without the owner's pictures. Every plate names the bone it rides
# (web/src/anim/plated.ts); the open skirt, its braid, the scaled lappet and its seals name none, so the page hangs them.
#
# On the owner's references, cues only: a silver face for a mask, a red hood, spiked shoulders, bronze plate, a column of seals down the front, a
# burning flask held up. This project's own: the peaked hood, the flame-shaped jewel at the brow, the glass flask of glowing liquor in its cage, the
# five signs (sun, moon, drop, wheel, waves), the little still at the small of the back with its coiled pipe, the vials at the left hip.
# The seat colour is the hood, the skirt and the shoulder cloth. The flask is a part of its own ("Flask"), with the fingers round it, so that the page
# can take it away when that hand holds something (`palm` in web/src/anim/loadout.ts).
def al_man(sk, hand, head):   # weight on the right leg, the left ahead; the right arm hangs, the left forearm is raised, its palm up
    def pose(r):
        human.aim(r, "spine03", P(0, -0.004, 1.4))
        legs(r, L=(0.135, -0.15, 14), R=(-0.12, 0.09, 24), drop=0.006)
        human.reach(r, "R", P(-0.37, 0.03, 1.13), P(-0.35, -0.15, 0.94)); human.reach(r, "L", P(0.35, -0.05, 1.15), P(0.385, -0.235, 1.33))
    human_body(pose, dress={k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, head=head, mitts=hand, shape="male-young-averagemuscle-averageweight", tris=900)
    hb = bpy.data.objects["human"]
    for v in hb.data.vertices:
        if 0.95 < v.co.z < 1.5: v.co += v.normal * 0.012
    hb.data.update(); bpy.context.view_layer.update()
def al_edge(cloth, below):   # the longest open edge of a cloth under its top, as a run of points, a little out from it
    bm = bmesh.new(); bm.from_mesh(cloth.data); mw = cloth.matrix_world; hi = max(v.co.z for v in bm.verts) - below; nb = {}
    for e in bm.edges:
        if e.is_boundary and max(v.co.z for v in e.verts) < hi:
            for v, w in ((e.verts[0], e.verts[1]), (e.verts[1], e.verts[0])): nb.setdefault(v, []).append(w)
    best = []
    for e0 in (v for v in nb if len(nb[v]) == 1):
        run, seen = [e0], {e0}
        while True:
            nx = [w for w in nb[run[-1]] if w not in seen]
            if not nx: break
            run.append(nx[0]); seen.add(nx[0])
        if len(run) > len(best): best = run
    pts = [mw @ v.co for v in best]; bm.free()
    return [p for i, p in enumerate(pts) if i in (0, len(pts) - 1) or (p - pts[i - 1]).length > 0.004]

def alchemist():
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 760; PAINT = sg_paint
    TEX_SIZES = {"Body": 512, "Chest": 1024, "Helmet": 768, "Coat": 256, "Lappet": 640, "Slung": 256, "Hip": 512, "Back": 512, "Flask": 384, "density": 360}
    V_ = Vector; Z = V_((0, 0, 1)); cs, sn_, rad_ = math.cos, math.sin, math.radians; hb = lambda: bpy.data.objects["human"]; TAU = 2 * math.pi
    hx = lambda h: V_(tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)))
    SGC.update({k: hx(h) for k, h in dict(bron="7c5530", brond="3c2715", bronl="ae8048", gold="ac8038", goldd="5c3d18", goldl="dcb866", blue="35495a", blued="1a2731", bluel="587084", silv="b9c0c4", silvd="6b737a", silvl="f2f5f4",
        pewt="8b9196", pewtd="34393e", pewtl="c9cfd2", slat="2c3238", slatd="171b20", slatl="48525b", lea="5c3a22", lead="331f12", leal="85592f", glas="35584e", glasd="1a2f2b", glasl="9cc7b4", vgr="3fae5a", vam="e08a24", vvi="8b4fc0").items()})
    bz, bl = sp_steel("bron", wear=0.12), sp_steel("blue", wear=0.15)
    br = sgm(bz, "9c6c36"); st = sgm(bl, "425868"); gd = sgm(sp_flat("gold", 0.3), "c08e34"); sv = sgm(sp_flat("silv", 0.45, -0.2), "b9c0c4"); lea = sgm(sp_flat("lea"), "5c3a22"); ink = sgm(s_ink, "1c1a17"); slt = sgm(sp_flat("slat"), "2c3238")
    sk = sgm(sg_body(sp_flat("slat"), sp_flat("slat"), sp_flat("slat"), sp_flat("slat"), bz, bz, sp_flat("slat")), "2c3238"); al_man(sk, br, ink)
    toes = {}
    for s, x in (("L", 1), ("R", -1)):
        a = JOINTS[f"foot.{s}"]; vs = [v.co.copy() for v in hb().data.vertices if v.co.x * x > 0 and v.co.z < 0.07]; t = max(vs, key=lambda q: (q - a).to_2d().length if q.y < a.y else 0)
        d = V_((t.x - a.x, t.y - a.y, 0)).normalized(); toes[s] = (a, d, max((q - a).dot(d) for q in vs))
    toeless_feet(sk); H = SgHead()
    def rail(pts, r, m, bone=None, closed=False, sides=0): return g_bead(pts, r, m, bone, closed, sides or (3 if not isinstance(r, list) and r < 0.0098 else 4))
    def ringp(c, u1, u2, r, n, a0=0.0, a1=TAU): k = n if a1 - a0 > 6.2 else n - 1; return [c + (u1 * sn_(a0 + (a1 - a0) * i / k) + u2 * cs(a0 + (a1 - a0) * i / k)) * r for i in range(n)]
    def spike(p, d, r, h, m, bone): g_turn(p - d * 0.006, p + d, [(0, r * 1.25), (0.012, r), (h * 0.5, r * 0.55), (h, 0.0015)], m, bone, 6, caps=(False, True), sharp=60)

    # ================ legs: greaves, knees, thigh plates, curled steel toes ================
    module("Chest")
    for s, x in (("L", 1), ("R", -1)):
        h, k, a = JOINTS[f"upperleg01.{s}"], JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; b = f"lowerleg.{s}"; a0 = a - Z * 0.02; L = (k - a0).length; fr = V_((0.24 * x, -1, 0)).normalized(); d, u1, u2 = g_frame(a0, k, fr)
        prof = [(0.03, 0.062), (0.07, 0.06), (0.16, 0.076), (0.25, 0.086), (L - 0.055, 0.076)]
        sp_out(g_turn(a0, k, prof, st, b, 12, fr, caps=(False, False), sharp=80), (a0, d))
        sp_out(g_turn(a0, k, [(t, r + 0.011) for t, r in prof], br, b, 6, fr, arc=(-64, 64), sharp=80, thick=0.008), (a0, d))
        for t, r in (prof[0], prof[-1]): rail(ringp(a0 + d * t, u1, u2, r + 0.013, 12), 0.0095, gd, b, True)
        for q in (-64, 64): rail([a0 + d * t + (u1 * sn_(rad_(q)) + u2 * cs(rad_(q))) * (r + 0.012) for t, r in prof], 0.008, gd, b)
        kn = f"upperleg.{s}+lowerleg.{s}"; c = k + fr * 0.046   # the knee: a fluted cup, a round wing at its outer side
        g_turn(c, c + fr, [(-0.03, 0.088), (0.012, 0.082), (0.036, 0.052), (0.05, 0.01)], br, kn, 10, Z); rail(ringp(c - fr * 0.012, g_frame(c, c + fr, Z)[1], g_frame(c, c + fr, Z)[2], 0.088, 12), 0.0095, gd, kn, True)
        o_ = V_((x, 0.12, 0)).normalized(); w = k + o_ * 0.074; g_turn(w, w + o_, [(-0.012, 0.062), (0.006, 0.058), (0.012, 0.03), (0.024, 0.006)], br, kn, 9, Z)
        t0 = h.lerp(k, 0.34); dt, t1, t2 = g_frame(t0, k, V_((0.3 * x, -1, 0)).normalized()); LT = (k - t0).length; bt = f"upperleg.{s}"
        tp = [(0.0, 0.108), (LT * 0.4, 0.104), (LT * 0.8, 0.09)]; sp_out(g_turn(t0, k, tp, br, bt, 8, V_((0.3 * x, -1, 0)).normalized(), arc=(-86, 86), sharp=80, thick=0.009), (t0, dt))
        E = [t0 + dt * tp[0][0] + (t1 * sn_(q) + t2 * cs(q)) * (tp[0][1] + 0.002) for q in (rad_(-86 + 172 * i / 8) for i in range(9))]; F_ = [t0 + dt * tp[2][0] + (t1 * sn_(q) + t2 * cs(q)) * (tp[2][1] + 0.002) for q in (rad_(-86 + 172 * i / 8) for i in range(9))]
        rail(E, 0.009, gd, bt); rail(F_, 0.009, gd, bt)
        for v in (0.16, 0.36): rail([t0 + dt * (LT * (v + dv)) + (t1 * sn_(q) + t2 * cs(q)) * (0.113 - 0.012 * v) for q, dv in ((-0.8, 0), (-0.4, 0.1), (0, 0.24), (0.4, 0.1), (0.8, 0))], 0.0085, gd, bt)   # two chevrons
        a_, fd, ln = toes[s]; sd = Z.cross(fd); g = V_((a_.x, a_.y, 0)); rings = []
        for t, z, w_, h_, tilt in ((-0.052, 0.045, 0.05, 0.05, 0), (0.0, 0.05, 0.056, 0.055, 0), (ln - 0.07, 0.036, 0.057, 0.04, 0), (ln - 0.01, 0.03, 0.045, 0.031, 0.1), (ln + 0.022, 0.034, 0.03, 0.024, 0.5), (ln + 0.042, 0.055, 0.019, 0.017, 1.0), (ln + 0.04, 0.08, 0.012, 0.011, 1.6), (ln + 0.024, 0.092, 0.005, 0.005, 2.5)):
            c = g + fd * t + Z * z; up = Z * cs(tilt) - fd * sn_(tilt); rings.append([c + sd * cs(q) * w_ + up * sn_(q) * h_ for q in (TAU * i / 8 for i in range(8))])
        for r_ in rings[:4]:
            for p in r_: p.z = max(p.z, 0.001)
        g_loft(rings, br, b, caps=(True, True), sharp=60)
        for i, t in ((2, 0), (3, 0)): rail([p + V_((0, 0, 0.002)) for p in rings[i] if p.z > 0.004], 0.007, gd, b)

    # ================ the skirt: open over the left leg, braided ================
    module("Coat"); y_ = sg_mid(1.0).y
    keep = lambda a, z: not (rad_(-17) < math.remainder(a, TAU) < rad_(58))
    coat = cloth_cone(0, y_, 1.0, 0.17, 0.165, 0.315, "accentcloth", sy=0.86, keep=keep, ragged=0.0, rnd=_rnd.Random(4), tris=170, rows=8, thick=0.01)
    # the lappet: bronze scales on leather, five seals down it
    sc_w, sc_h = 0.044, 0.044
    def scales(p, n, ao):
        row = math.floor(p.z / sc_h); u = (p.x / sc_w + 0.5 * (row % 2)) % 1.0 - 0.5; v = p.z / sc_h - row; low = 0.30 * (1 - math.sqrt(max(0.0, 1 - (2 * u) ** 2)))   # each scale round at its foot
        if v < low + 0.16 or abs(u) > 0.46: return SGC["brond"] * 0.62
        return sl("bronl" if v < low + 0.42 else "bron", p, n, 1.0, metal=True)
    module("Lappet"); LX = -0.012; lap = sg_panel(sgm(scales, "9c6c36"), [1.02, 0.94, 0.85, 0.76, 0.67, 0.58, 0.49, 0.4, 0.31, 0.24], (0.098, 0.112), 0.016, [coat], cols=6, wave=0.0, sweep=0.0)
    for v in lap.data.vertices: v.co.x += LX
    lap.data.update(); bpy.context.view_layer.update(); nl = 7; P0 = [lap.matrix_world @ v.co for v in lap.data.vertices]
    def on_lap(z, x):   # a point on the lappet's front, and the way out of it
        dg = bpy.context.evaluated_depsgraph_get(); ev = lap.evaluated_get(dg); ok, at, nr, _ = ev.ray_cast(V_((x, -1.4, z)), V_((0, 1, 0))); return (at, (nr if nr.y < 0 else -nr)) if ok else (V_((x, -0.2, z)), V_((0, -1, 0)))
    rail([p + V_((-0.004, -0.003, 0)) for p in P0[0::nl]] + [p + V_((0, -0.003, -0.004)) for p in P0[-nl:]][1:-1] + [p + V_((0.004, -0.003, 0)) for p in P0[nl - 1::nl]][::-1], 0.0115, gd)
    signs = {}
    def seal_paint(p, n, ao):   # a pewter seal: a bright edge, a dark field for its raised sign
        i = min(signs, key=lambda k: (signs[k][0] - p).length); c, d = signs[i]; ux = Z.cross(d).normalized(); uz = d.cross(ux); u, v = (p - c).dot(ux) / 0.071, (p - c).dot(uz) / 0.071; h = math.hypot(u, v)
        if h > 0.98 or n.dot(d) < 0.35: return sl("pewtd", p, n, ao)
        if h > 0.78: return sl("goldl" if v > -0.2 else "gold", p, n, 1.0)
        return sl("pewtd", p, n, 1.0)
    sm = sgm(seal_paint, "8b9196"); SZ = (0.915, 0.765, 0.615, 0.465, 0.325)
    for i, z in enumerate(SZ):   # (each of fewer than 25 points, so that it hangs whole with the lappet)
        at, d = on_lap(z, LX); d = (d + V_((0, -0.6, 0))).normalized(); signs[i] = (at + d * 0.02, d); g_turn(at - d * 0.004, at + d, [(0, 0.072), (0.02, 0.066)], sm, None, 11, Z, caps=(False, True), sharp=30)
    SGC.update(sign=SGC["pewtl"], signd=SGC["pewt"], signl=SGC["silvl"]); sgn = sgm(sp_flat("sign", 0.8, -0.3), "c9cfd2")
    for i, (c, d) in signs.items():   # the signs, each raised on its seal (small pieces too): the sun, the moon, a drop, a wheel, water
        ux = Z.cross(d).normalized(); uz = d.cross(ux); at = lambda u, v, o=0.004: c + (ux * u + uz * v) * 0.071 + d * o
        def fan(pts, o=0.012): g_mesh([at(0 if i != 3 else sum(u for u, _ in pts) / len(pts), 0 if i != 3 else sum(v for _, v in pts) / len(pts), o), *[at(u, v) for u, v in pts]], [(0, 1 + k, 1 + (k + 1) % len(pts)) for k in range(len(pts))], sgn, None, 30)
        def strip(a, b_): g_mesh([at(*q) for q in a] + [at(*q) for q in b_], [(k, k + 1, len(a) + k + 1, len(a) + k) for k in range(len(a) - 1)], sgn, None, 30)
        if i == 0: fan([((0.76 if k % 2 == 0 else 0.34) * sn_(TAU * k / 16), (0.76 if k % 2 == 0 else 0.34) * cs(TAU * k / 16)) for k in range(16)])
        elif i == 1:   # (a crescent: a round's outer edge, and a smaller round's, set to the right)
            qs = [rad_(v) for v in range(40, 321, 28)]; m_ = len(qs) - 1; strip([(0.72 * sn_(q), 0.72 * cs(q), 0.008) for q in qs], [(0.24 + 0.50 * sn_(q_), 0.52 * cs(q_), 0.005) for q_ in (rad_(26 + 308 * k / m_) for k in range(m_ + 1))])
        elif i == 2: fan([(0, 0.78), (0.2, 0.32), (0.44, -0.08), (0.44, -0.4), (0.2, -0.68), (-0.2, -0.68), (-0.44, -0.4), (-0.44, -0.08), (-0.2, 0.32)])
        elif i == 3:
            for k in range(4): a = TAU * k / 4 + 0.785; fan([(sn_(a + e) * q, cs(a + e) * q) for e, q in ((-0.6, 0.30), (-0.6, 0.72), (0, 0.76), (0.6, 0.72), (0.6, 0.30), (0, 0.2))], 0.009)
        else:
            for v0 in (0.32, 0.0, -0.32): w_ = math.sqrt(0.52 - v0 * v0); us_ = [-w_ + 2 * w_ * k / 6 for k in range(7)]; strip([(u, v0 + 0.1 + (0.09 if k % 2 else -0.05), 0.006) for k, u in enumerate(us_)], [(u, v0 - 0.08 + (0.09 if k % 2 else -0.05), 0.006) for k, u in enumerate(us_)])
    for i in range(4):   # the links between them
        a, b_ = signs[i][0] - Z * 0.066, signs[i + 1][0] + Z * 0.066; m = (a + b_) / 2 - signs[i][1] * 0.006; g_box(m, (0.03, 0.02, (a - b_).length + 0.016), gd, None, bevel=0.004)
    # the braid down the skirt's edges and round its foot
    module("Coat"); pts = al_edge(coat, 0.05); print("BRAID", len(pts)); pts = [p + V_((p.x, p.y - y_, 0)).normalized() * 0.008 - Z * (0.004 if p.z < 0.24 else 0) for p in pts]; rail(pts, 0.0145, gd)
    for o in (coat, lap):   # their tops are the hips'; below that the page hangs them
        ride(o, "pelvis"); at = o.data.attributes["bone"].data
        for v in o.data.vertices:
            if (o.matrix_world @ v.co).z < 0.84: at[v.index].value = 0

    # ================ the trunk: a keeled breastplate, a back plate, lames at the belly ================
    module("Chest"); keel = lambda o, k: (lambda a: o + k * max(0.0, cs(a)) ** 5)
    zs = [(1.15, keel(0.03, 0.006)), (1.19, keel(0.036, 0.016)), (1.26, keel(0.04, 0.024)), (1.33, keel(0.032, 0.016)), (1.385, keel(0.016, 0.002)), (1.415, keel(-0.02, 0))]
    # blue steel under a bronze yoke, the line between them a pointed arch
    arch = lambda p: 1.225 + 0.10 * min(1.0, abs(p.x) / 0.13) ** 1.6
    def breast(p, n, ao):
        if p.y > 0.03: return bz(p, n, ao)
        e = p.z - arch(p); return bz(p, n, ao) if e > 0 or p.z < 1.178 else bl(p, n, ao)
    cu, rr = sg_shell(zs, sgm(breast, "9c6c36"), "chest", 24); sp_out(cu, (sg_mid(1.2), Z)); bpy.context.view_layer.update()
    rail(rr[0], 0.012, gd, "chest", True)
    def on_cu(x, z, o=0.004):
        at = _cast([cu], V_((x, -1.0, z)), V_((0, 1, 0)), o); return at if at is not None else V_((x, -0.15, z))
    rail([on_cu(x, arch(V_((x, 0, 0)))) for x in (-0.15, -0.115, -0.08, -0.045, -0.018, 0.0, 0.018, 0.045, 0.08, 0.115, 0.15)], 0.0095, gd, "chest")
    for x in (1, -1):   # two tendrils up from the keel, curling in, each with a leaf
        rail(g_curve([on_cu(x * a, b) for a, b in ((0.004, 1.262), (0.036, 1.278), (0.078, 1.312), (0.096, 1.350), (0.076, 1.374), (0.052, 1.358), (0.060, 1.338))], 2), [0.0095] * 10 + [0.0085, 0.0075, 0.0065], gd, "chest")
        rail([on_cu(x * a, b) for a, b in ((0.05, 1.29), (0.085, 1.282), (0.115, 1.296))], [0.009, 0.0085, 0.003], gd, "chest")
    p = on_cu(0, 1.325, 0.0); g_turn(p + V_((0, 0.004, 0)), p + V_((0, -1, 0.1)), [(0, 0.03), (0.012, 0.026), (0.017, 0.016)], gd, "chest", 8, Z); 
    gem = sgm(s_glow("ember") if "ember" in SGC else sp_flat("vam"), "e08a24"); g_turn(p + V_((0, -0.008, 0)), p + V_((0, -1, 0.1)), [(0, 0.018), (0.012, 0.012), (0.017, 0.002)], gem, "chest", 6, Z)
    for i, (z0, z1, o0, o1) in enumerate(((1.105, 1.165, 0.034, 0.026), (1.062, 1.12, 0.038, 0.028), (1.02, 1.078, 0.042, 0.03))):   # three lames, each lapping the one under it, pointed at the front
        dip = lambda a: 0.024 * max(0.0, cs(a)) ** 6; r0, r1 = sg_ring(z0, 24, o0), sg_ring(z1, 24, o1)
        for j, q in enumerate(r0): q.z -= dip(TAU * j / 24)
        sp_out(g_loft([r0, r1], st if i % 2 else br, "chest" if i < 2 else "pelvis", caps=(False, False), sharp=80), (sg_mid(z0), Z)); rail(r0, 0.009, gd, "chest" if i < 2 else "pelvis", True)
    # the throat: three rings of bronze, and the darkness inside the hood
    nk = NECK.copy(); nz = [(1.405, 0.112), (1.45, 0.094), (1.45, 0.1), (1.488, 0.086), (1.488, 0.092), (1.53, 0.08), (1.60, 0.075)]
    g_loft([[V_((r * sn_(q), nk.y - 0.014 - 0.9 * r * cs(q) - (z - 1.405) * 0.12, z)) for q in (TAU * i / 14 for i in range(14))] for z, r in nz], br, "chest", caps=(False, False), sharp=50)
    for z, r in ((1.412, 0.113), (1.45, 0.101), (1.488, 0.093)): rail([V_((r * sn_(q), nk.y - 0.014 - 0.9 * r * cs(q) - (z - 1.405) * 0.12, z)) for q in (TAU * i / 14 for i in range(14))], 0.0075, gd, "chest", True)

    # ================ arms ================
    for s, x in (("L", 1), ("R", -1)):
        sh, e, w = JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"], JOINTS[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"; d = (e - sh).normalized(); big = 1.0 if s == "L" else 1.1
        sp_out(g_turn(sh, e, [(0.04, 0.07), (0.14, 0.072), (0.235, 0.062)], st, ua, 12, caps=(False, False), sharp=80), (sh, d)); _, a1, a2 = g_frame(sh, e); rail(ringp(sh + d * 0.232, a1, a2, 0.063, 12), 0.0095, gd, ua, True)
        fd, sd, f = g_frame(e, w); LA = (w - e).length; vp = [(0.035, 0.064 * big), (0.09, 0.069 * big), (LA * 0.62, 0.062 * big), (LA * 0.8, 0.054 * big), (LA + 0.012, 0.066 * big)]
        sp_out(g_turn(e, w, vp, br, la, 12, caps=(False, False), sharp=60, thick=0.006), (e, fd))
        for t, r in (vp[0], vp[3], vp[4]): rail(ringp(e + fd * t, sd, f, r + 0.003, 12), 0.0095, gd, la, True)
        out = V_((x, 0.45, -0.1)); out = (out - fd * out.dot(fd)).normalized()   # the elbow's cup, its spike
        c = e + out * 0.03; g_turn(c, c + out, [(-0.022, 0.072), (0.02, 0.064), (0.042, 0.036), (0.05, 0.008)], br, la, 9, fd); rail(ringp(c - out * 0.008, *g_frame(c, c + out, fd)[1:], 0.073, 12), 0.0085, gd, la, True); spike(c + out * 0.046, out, 0.016, 0.05, gd, la)
        # the back of the hand: a plate over the fist with studs (three spikes on the right, the fighting one)
        F, dd = FISTS[s]; o2 = V_((x, -0.25, 0.1)) if s == "R" else V_((0.6, 0.9, -0.5)); o2 = (o2 - dd * o2.dot(dd)).normalized(); sd2 = dd.cross(o2).normalized()
        g = [[F + dd * t + (o2 * cs(q) + sd2 * sn_(q)) * r for q in (rad_(v) for v in (-78, -40, 0, 40, 78))] for t, r in ((-0.045, 0.054), (0.0, 0.056), (0.038, 0.05))]; g_loft(g, br, la, closed=False, thick=0.008, sharp=70); rail(g[-1], 0.008, gd, la)
        if s == "R":
            for v in (-42, 0, 42): q = rad_(v); u_ = o2 * cs(q) + sd2 * sn_(q); spike(F + dd * 0.012 + u_ * 0.054, u_, 0.014, 0.042, gd, la)

    # ================ shoulders: a round crown, two lames, three spikes ================
    module("Chest")
    def pad_paint(C, ad, R):   # a bronze crown with a blue field let into it
        def f_(p, n, ao): q = p - C; t = q.dot(ad); return bl(p, n, ao) if -R * 0.42 < t < R * 0.02 and q.length > R * 0.8 else bz(p, n, ao)
        return f_
    for s, x in (("L", 1), ("R", -1)):
        j0, j1 = JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"]; ad = (j1 - j0).normalized(); C = j0 + ad * 0.03 - V_((x, 0, 0)) * 0.004; ot = V_((x, 0, 0)); ot = (ot - ad * ot.dot(ad)).normalized(); up = -ad; fb = ot.cross(up).normalized(); fb = -fb if fb.y > 0 else fb; u = f"upperarm.{s}"
        way = lambda f, t: ((up * cs(f) + ot * sn_(f)) * cs(t) + fb * sn_(t)); fs = [rad_(v) for v in (-40, -14, 14, 42, 70, 98)]; ts = [rad_(v) for v in (-84, -58, -30, 0, 30, 58, 84)]; R = 0.152; m = sgm(pad_paint(C, ad, R), "9c6c36")
        g = [[C + way(f, t) * (R + (0.012 if f == fs[-1] else 0)) for t in ts] for f in fs]
        g_loft(g, m, u, closed=False, thick=0.010, sharp=70); rail([r_[0] for r_ in g] + g[-1][1:-1] + [r_[-1] for r_ in reversed(g)] + g[0][1:-1][::-1], 0.0135, gd, u, True)
        rail([C + way(rad_(60), t) * (R + 0.004) for t in ts], 0.0085, gd, u)
        for f, t, r_, h_ in ((34, -44, 0.028, 0.105), (44, 0, 0.032, 0.135), (34, 44, 0.028, 0.105)): d = way(rad_(f), rad_(t)); spike(C + d * R, d, r_, h_, gd, u)
        for i, (t0, t1, r0, r1) in enumerate(((0.012, 0.07, R - 0.01, R + 0.001), (0.056, 0.112, R - 0.022, R - 0.012))):
            g = [[C + ad * t + (ot * cs(q) + fb * sn_(q)) * r_ for q in ts] for t, r_ in ((t0, r0), (t1, r1))]; g_loft(g, st if i == 0 else br, u, closed=False, thick=0.008, sharp=70); rail([g[0][0], *g[1], g[0][-1]], 0.0095, gd, u)

    # ================ belt, the plate at the right hip, vials at the left ================
    module("Hip"); sg_shell([(0.965, 0.034), (0.975, 0.052), (1.02, 0.052), (1.03, 0.036)], lea, "pelvis", 22); skirts = [coat, lap]
    def belt_at(a, out=0.056, z=0.998): return sg_front(z, a, out)
    c, d = belt_at(-3, 0.05); g_box(c + d * 0.004, (0.1, 0.02, 0.05), gd, "pelvis", (Z.cross(d).normalized(), d, Z), 0.008)
    for a in (-48, 78):   # shield-shaped tassets: bronze, a blue field, a raised stem
        A = rad_(a); d = V_((sn_(A), -cs(A), 0)); sd = V_((cs(A), sn_(A), 0)); c0 = sg_mid(1.0); big = 1.0 if a < 0 else 0.84; rows = []; K = 1.7
        zz = [0.99, 0.90, 0.80, 0.71, 0.645]; ww = [0.105, 0.122, 0.118, 0.082, 0.02]; zz = [0.99 - (0.99 - z) * big for z in zz]; ww = [w_ * big for w_ in ww]; far = []
        for z, w_ in zip(zz, ww):
            hs = [0.15]
            for u_ in (-1, -0.5, 0, 0.5, 1):
                q = V_((c0.x, c0.y, z)) + sd * (u_ * w_); at = _cast([hb(), *skirts], q + d * 0.55, -d, 0.0)
                if at is not None: hs.append((at - q).dot(d) + K * (u_ * w_) ** 2)
            far.append(max(max(hs) + 0.02, far[-1] if far else 0))
        P_ = lambda i, u_, o=0.0: V_((c0.x, c0.y, zz[i])) + sd * (u_ * ww[i]) + d * (far[i] + o - K * (u_ * ww[i]) ** 2); us = (-1, -0.5, 0, 0.5, 1); b = f"pelvis+upperleg.{'R' if a < 0 else 'L'}"
        def tass(p, n, ao, c0=c0, d=d, sd=sd, zz=zz, ww=ww): u_ = abs((p - c0).dot(sd)); w_ = np.interp(-p.z, [-z for z in zz], ww); return bl(p, n, ao) if u_ < w_ - 0.032 and p.z < zz[0] - 0.05 * 1 and p.z > zz[-1] + 0.04 else bz(p, n, ao)
        g_mesh([P_(i, u_) for i in range(5) for u_ in us], [(j * 5 + i, j * 5 + i + 1, j * 5 + i + 6, j * 5 + i + 5) for j in range(4) for i in range(4)], sgm(tass, "9c6c36"), b, 80, thick=0.009)
        rail([P_(i, -1, 0.003) for i in range(5)] + [P_(i, 1, 0.003) for i in range(4, -1, -1)] + [P_(0, 0, 0.003)], 0.0115, gd, b, True)
        rail([P_(i, 0, 0.006) for i in range(1, 5)], 0.009, gd, b)
        for x in (1, -1): rail([P_(3, 0, 0.006), P_(2, 0.30 * x, 0.007), P_(1, 0.56 * x, 0.006), P_(1, 0.25 * x, 0.008) + Z * 0.02], [0.008, 0.009, 0.008, 0.005], gd, b)
        for u_ in (-0.6, 0.6): rail([belt_at(a + 26 * u_ * big, 0.056)[0], P_(0, u_, 0.012), P_(0, u_, 0.012) - Z * 0.03], 0.012, lea, "pelvis")
    def vial_paint(k): return sgm(lambda p, n, ao: sl(k, p, n, 1.0) if n.dot(PSX_LIGHT) < 0.75 else sl("silvl", p, n, 1.0), "3fae5a")
    for a, k in ((26, "vgr"), (40, "vam"), (54, "vvi")):   # three stoppered vials in loops at the left front
        SGC[k + "d"] = SGC[k] * 0.55; c, d = sg_front(0.92, a, 0.03, skirts); t = belt_at(a, 0.058)[0]; ax = (t - V_((c.x, c.y, 0.90))).normalized(); q = V_((c.x, c.y, 0.88)) + d * 0.012
        g_turn(q, q + Z, [(0, 0.012), (0.01, 0.024), (0.06, 0.024), (0.076, 0.013)], vial_paint(k), "pelvis", 7, d); g_turn(q + Z * 0.074, q + Z, [(0, 0.016), (0.022, 0.016)], gd, "pelvis", 6, d); rail([q + Z * 0.09, t + d * 0.004], 0.0085, lea, "pelvis")

    # ================ behind: a little still on its bracket, its pipe coiled and led round to the right hip ================
    module("Back"); bpy.context.view_layer.update(); p, d = sg_front(1.075, 180, 0.0, [cu, coat]); y0 = max(p.y, sg_front(1.13, 180, 0.0, [cu])[0].y); c = V_((0, y0 + 0.068, 1.07)); X = V_((1, 0, 0)); cop = sgm(sp_steel("bron", wear=0.4), "9c6c36")
    g_turn(c - X * 0.135, c + X, [(0, 0.03), (0.012, 0.055), (0.04, 0.066), (0.23, 0.066), (0.258, 0.055), (0.27, 0.03)], cop, "pelvis", 12, Z, sharp=60)
    for x in (-0.085, 0.0, 0.085): rail(ringp(c + X * x, V_((0, 1, 0)), Z, 0.0675, 12), 0.0105, gd, "pelvis", True)
    for x in (-0.05, 0.05): g_box(V_((x, y0 + 0.012, 1.02)), (0.03, 0.05, 0.11), lea, "pelvis", bevel=0.005)
    e0 = c + V_((0.045, 0.02, 0.058)); g_turn(e0, e0 + Z, [(0, 0.024), (0.03, 0.02), (0.036, 0.03), (0.048, 0.03), (0.052, 0.012)], gd, "pelvis", 8)   # its cap
    e0 = c + V_((-0.05, 0.068, 0.0)); g_turn(e0 - V_((0, 0.008, 0)), e0 + V_((0, 1, 0)), [(0, 0.032), (0.014, 0.03), (0.018, 0.022)], gd, "pelvis", 9, Z); g_turn(e0 + V_((0, 0.006, 0)), e0 + V_((0, 1, 0)), [(0, 0.021), (0.008, 0.018), (0.012, 0.004)], gem, "pelvis", 7, Z)   # a window on its fire
    hose = sgm(lambda p, n, ao: sl("slatd" if ((p.x * 0.7 + p.y * 0.9 + p.z) / 0.03) % 1.0 < 0.4 else tone("slat", n), p, n, ao), "2c3238")
    q0 = c - X * 0.13; far_ = sg_front(0.80, -118, 0.04, skirts)[0]; mid_ = sg_front(0.86, -146, 0.04, skirts)[0]; en = sg_front(0.985, -92, 0.062)[0]; up2 = sg_front(0.86, -96, 0.05, skirts)[0]
    rail(g_curve([q0, q0 - X * 0.045 - Z * 0.01, V_((min(mid_.x, q0.x - 0.05), mid_.y + 0.02, 0.93)), V_((mid_.x - 0.02, mid_.y, 0.82)), V_((far_.x, far_.y, 0.765)), V_((up2.x, up2.y, 0.84)), en], 3), 0.0185, hose, "pelvis", sides=6)
    g_turn(q0 + X * 0.004, q0 - X, [(0, 0.03), (0.022, 0.028)], gd, "pelvis", 8, Z); g_box(en, (0.05, 0.05, 0.045), gd, "pelvis", bevel=0.01)

    # ================ the head: the silver face, the peaked hood ================
    module("Helmet"); US = [0.112, 0.09, 0.068, 0.05, 0.034, 0.02, 0.006, -0.01, -0.028, -0.046, -0.060, -0.073, -0.086, -0.102, -0.118]; NB = 14; g = []
    def rad(u): return 0.104 - (0.02 * ((u - 0.05) / 0.062) ** 2 if u > 0.05 else 0) - (0.034 * ((-0.03 - u) / 0.09) ** 1.4 if u < -0.03 else 0)
    def relief(x, u):
        G2 = lambda cx, cu, wx, wu: math.exp(-((abs(x) - cx) / wx) ** 2 - ((u - cu) / wu) ** 2)
        return 0.012 * G2(0.036, 0.034, 0.028, 0.010) - 0.020 * G2(0.038, 0.007, 0.019, 0.014) + 0.009 * G2(0.05, -0.028, 0.02, 0.016) + 0.012 * G2(0, -0.108, 0.022, 0.012) + 0.011 * G2(0, -0.066, 0.02, 0.007) + 0.012 * G2(0, -0.082, 0.017, 0.007) - 0.008 * G2(0, -0.096, 0.03, 0.006) - 0.006 * G2(0.03, -0.074, 0.008, 0.01)
    for u in US:
        r = rad(u); g.append([H(r * sn_(a), u, 1.12 * r * cs(a) + relief(r * sn_(a), u)) for a in (rad_(-78 + 156 * i / NB) for i in range(NB + 1))])
    def face(p, n, ao):
        a_, u, f = H.of(p)
        if abs(abs(a_) - 0.04) < 0.0055 and -0.055 < u < -0.004: return SGC["silvd"] * 0.7           # a dark line down from each eye
        if u < -0.0735 and u > -0.0765 and abs(a_) < 0.024: return SGC["silvd"] * 0.5                    # between its lips
        s = n.dot(PSX_LIGHT); c = SGC["silvl"] if s > 0.5 else (SGC["silv"] if s > -0.1 else SGC["silvd"]); return sl(c, p, n, max(ao, 0.8), metal=True)
    fm = sgm(face, "b9c0c4"); g_loft(g, fm, "head", closed=False, sharp=60); rail([r[0] for r in g] + g[-1][1:-1] + [r[-1] for r in g][::-1], 0.009, gd, "head")
    F = lambda x, u, o=0.0: H(x, u, 1.12 * math.sqrt(max(rad(u) ** 2 - x * x, 0)) + relief(x, u) + o)
    g_loft([[F(-w, u, 0.0), F(0, u, o), F(w, u, 0.0), F(0, u, -0.012)] for u, w, o in ((0.036, 0.009, 0.010), (0.010, 0.010, 0.018), (-0.018, 0.0135, 0.030), (-0.034, 0.018, 0.036), (-0.043, 0.015, 0.014))], fm, "head", sharp=30)
    for x in (1, -1):   # the eyes' slits, heavy lids over them
        g_mesh([F(x * a, b, 0.0015) for a, b in ((0.017, 0.004), (0.034, 0.014), (0.054, 0.013), (0.066, 0.005), (0.050, -0.003), (0.032, -0.004))], [(0, 1, 2, 3, 4, 5)], ink, "head", thick=0.004)
        rail([F(x * a, b, o) for a, b, o in ((0.012, 0.024, 0.006), (0.036, 0.035, 0.005), (0.062, 0.030, 0.004), (0.078, 0.016, 0.002))], [0.006, 0.0075, 0.007, 0.004], fm, "head")
    rail([F(x, 0.066 - 9 * x * x, 0.004) for x in (-0.085, -0.055, -0.026, 0, 0.026, 0.055, 0.085)], 0.0095, gd, "head")   # a gilt band at the brow, its jewel a flame
    q = F(0, 0.05, 0.004); g_plate([q + H.a * a + H.u * b for a, b in ((0, -0.012), (0.017, 0.006), (0.014, 0.024), (0.004, 0.034), (0.0, 0.056), (-0.007, 0.036), (-0.015, 0.024), (-0.017, 0.006))], H.f, 0.02, gem, "head")
    # the hood: from a peak over the brow round the head and down to the shoulders, a point down the back
    NH = 20; ROW = [(0.176, 0.012, 0.098, 60), (0.168, 0.055, 0.056, 40), (0.140, 0.092, 0.022, 42), (0.095, 0.118, 0.002, 47), (0.035, 0.129, -0.006, 50), (-0.035, 0.129, -0.008, 52), (-0.10, 0.126, -0.008, 52), (-0.155, 0.138, -0.010, 48), (-0.20, 0.160, -0.016, 44)]; G = []
    for j, (u, r, fc, gap) in enumerate(ROW): G.append([H(r * sn_(q) * (1 + 0.03 * (j > 3) * sn_(q * 6 + j * 0.5)), u, fc + r * 1.12 * cs(q)) for q in (rad_(gap + (360 - 2 * gap) * i / NH) for i in range(NH + 1))])
    g_loft(G, "accentcloth", "head", closed=False, thick=0.012, sharp=80); rail([r[0] for r in G][::-1] + [r[-1] for r in G], 0.0125, gd, "head"); rail(G[-1], 0.0125, gd, "head")
    module("Body"); bpy.context.view_layer.update(); n = 10; T = []   # its tail: down the back plate to a point over the still
    for j, z in enumerate((1.455, 1.40, 1.34, 1.27, 1.205)):
        w_ = (0.125, 0.14, 0.125, 0.085, 0.012)[j]; row = []
        for i in range(n + 1):
            u_ = 2 * i / n - 1; x = u_ * w_; at = _cast([cu, hb()], V_((x, 1.0, z)), V_((0, -1, 0)), 0.0); y = max((at.y if at is not None else 0.05) + 0.028 + 0.006 * cs(u_ * 7), (T[-1][i].y - 0.012) if T else 0); row.append(V_((x, y, z)))
        T.append(row)
    g_loft(T, "accentcloth", "chest", closed=False, thick=0.010, sharp=80); rail([r[0] + V_((0, 0.006, 0)) for r in T] + [r[-1] + V_((0, 0.006, 0)) for r in T][::-1], 0.0115, gd, "chest")

    # ================ the flask, held up on the left palm, and the fingers round it ================
    module("Flask"); la = "lowerarm.L"; Fi, fd = FISTS["L"]; ax = (Z + V_((0.05, 0.02, 0))).normalized(); B0 = Fi + ax * 0.040 + V_((0.0, -0.006, 0)); BC = B0 + ax * 0.075; liq = 0.088
    SGC.update(fir=hx("f8700c"), firl=hx("ffb834"), fird=hx("cc2f06"))
    def liquor(p, n, ao, B0=B0, liq=liq, ax=ax):
        h = (p - B0).dot(ax) + 0.006 * _nzs.noise(p * 30)
        if n.dot(V_((-0.45, -0.75, 0.5))) > 0.9: return (*SGC["firl"].lerp(V_((1, 1, 1)), 0.5), 1.0)
        if h < liq: g_ = _nzs.noise(p * 26); c = SGC["firl"] if h > liq - 0.016 else (SGC["fir"].lerp(SGC["firl"], 0.45) if g_ > 0.1 else (SGC["fir"] if g_ > -0.35 else SGC["fird"])); return (c[0], c[1], c[2], 1.0)
        return sl("glasl" if n.dot(PSX_LIGHT) > 0.45 else "glas", p, n, 1.0)
    fp = [(0.0, 0.044), (0.012, 0.062), (0.044, 0.086), (0.078, 0.090), (0.112, 0.076), (0.138, 0.046), (0.156, 0.028), (0.222, 0.025), (0.230, 0.036), (0.246, 0.036), (0.250, 0.024)]
    g_turn(B0, B0 + ax, fp, sgm(liquor, "ff8a14"), la, 12, sharp=80)
    _, b1, b2 = g_frame(B0, B0 + ax)
    for t, r in ((0.140, 0.047), (0.240, 0.037)): rail(ringp(B0 + ax * t, b1, b2, r, 10), 0.0095, gd, la, True)
    for q in (rad_(v) for v in (45, 135, 225, 315)): rail([B0 + ax * t + (b1 * sn_(q) + b2 * cs(q)) * (r + 0.002) for t, r in ((0.004, 0.056), (0.044, 0.087), (0.078, 0.091), (0.112, 0.077), (0.140, 0.047))], 0.0065, gd, la)
    top = B0 + ax * 0.246
    def fire(p, n, ao, ax=ax): h = (p - top).dot(ax) / 0.19 + 0.12 * _nzs.noise(p * 24); r = ((p - top) - ax * (p - top).dot(ax)).length; c = SGC["firl"] if h < 0.34 else (SGC["fir"] if h < 0.68 else SGC["fird"]); return (c[0], c[1], c[2], 1.0)
    fr_ = sgm(fire, "ff8a14")
    def tongue(o, h, r, sway, ph):   # one tongue: fat low down, drawn out to a curling point
        g_loft([[o + ax * (h * t) + V_((sway[0] * t * t + 0.012 * sn_(t * 6 + ph), sway[1] * t * t, 0)) + (b1 * sn_(q) + b2 * cs(q)) * (r * k_) for q in (TAU * i / 6 for i in range(6))] for t, k_ in ((0, 0.55), (0.12, 0.95), (0.28, 1.0), (0.48, 0.74), (0.7, 0.42), (0.88, 0.18), (1.0, 0.03))], fr_, la, sharp=80)
    tongue(top - ax * 0.008, 0.20, 0.036, (0.03, 0.03), 0.0); tongue(top + b1 * 0.016, 0.125, 0.021, (0.045, 0.0), 1.5); tongue(top - b1 * 0.018, 0.105, 0.02, (-0.03, 0.03), 3.0)
    for q, r_ in ((rad_(150), 0.0145), (rad_(112), 0.0145), (rad_(74), 0.014), (rad_(36), 0.013), (rad_(-100), 0.0165)):   # four fingers and the thumb
        o_ = b1 * sn_(q) + b2 * cs(q); rail([Fi + o_ * 0.026, B0 + ax * 0.002 + o_ * 0.068, B0 + ax * 0.034 + o_ * 0.098, B0 + ax * 0.072 + o_ * 0.102], [r_ * 1.15, r_ * 1.1, r_, r_ * 0.6], br, la, sides=5)
    # another, stoppered, at the left hip behind the plate: seen when the first is not
    module("Slung"); p, d = sg_front(0.90, 112, 0.0, skirts); S0 = V_((p.x, p.y, 0.80)) + d * 0.074; ax = Z; B0 = S0; liq = 0.075
    g_turn(S0, S0 + Z, [(t * 0.86, r * 0.82) for t, r in fp[:8]], sgm(lambda p, n, ao, b=S0.copy(): liquor(p, n, ao, b, 0.07, Z), "ff8a14"), "pelvis", 10, sharp=80); _, b1, b2 = g_frame(S0, S0 + Z)
    g_turn(S0 + Z * 0.186, S0 + Z, [(0, 0.028), (0.034, 0.026)], lea, "pelvis", 7); rail(ringp(S0 + Z * 0.120, b1, b2, 0.040, 9), 0.0098, gd, "pelvis", True)
    for q in (rad_(v) for v in (45, 135, 225, 315)): rail([S0 + Z * t * 0.86 + (b1 * sn_(q) + b2 * cs(q)) * (r * 0.82 + 0.002) for t, r in ((0.004, 0.056), (0.044, 0.087), (0.078, 0.091), (0.112, 0.077), (0.140, 0.047))], 0.0065, gd, "pelvis")
    rail([S0 + Z * 0.165 + d * 0.01, S0 + Z * 0.165 - d * 0.03, belt_at(108, 0.056)[0]], 0.0125, lea, "pelvis")
    module("Body")


FIG_SULTANATE["alchemist"] = alchemist
