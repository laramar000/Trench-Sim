# The Sultanate's Janissary (class B, 32 mm, 2026-12-25). Run by make_figures.py in its own names, after figures_sultanate.py (whose
# g_*, s_* and sg_* helpers it uses); it takes the place of the first one there, which was made without the owner's pictures.
#
# On the owner's references, cues only: a tall red felt cap with a white plume in a jewelled mount, a gilded face for a mask, mail under a steel
# breastplate, one steel pauldron, a spotted pelt over the other shoulder with a cloak under it, a baldric, a pouched belt, a skirted red coat, tall boots.
# This project's own: the broad moustached mask, the stepped brow plate, the lames of the belly, the round boss that holds the pelt, the eight-leaved shield.
# The seat colour is his cap (its flap down his nape) and his sash. He stands with empty hands: the page arms him (web/src/anim/loadout.ts).
def janissary():
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 900; PAINT = sg_paint
    TEX_SIZES = {"Body": 512, "Chest": 1024, "Helmet": 768, "Coat": 1024, "Robe": 1024, "Pauldrons": 512, "Greave": 512, "Hip": 512}
    V_ = Vector; Z = V_((0, 0, 1)); cs, sn_, rad_ = math.cos, math.sin, math.radians
    SGC.update({k: V_(tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))) for k, h in dict(
        jred="7a1f1b", jredd="471110", jredl="a33a2c", gold="b8862c", goldd="6a4616", goldl="ecc668", pelt="c9a878", peltd="96754a", peltl="e6d0a4", spot="2b1b12",
        plate="737a80", plated="444a50", platel="a9b1b6", jhide="6e4526", jhided="432813", jhidel="93623a", jboot="3e2a1d", jbootd="271910", jbootl="5e4230", dusk="354557", duskd="1f2a37", duskl="54687d", maild="17191b", maill="8b9498", mail="4c5154").items()})
    # ---- stuffs: bold and few ----
    def rings_(p, n, ao, u=None):   # mail in links big enough to live through the low-resolution pass
        a = (math.atan2(p.x, -p.y) * 0.17 if u is None else u) / 0.034; k = p.z / 0.026; row = math.floor(k); q = (a + 0.5 * (row % 2)) % 1.0 - 0.5; h = k - row - 0.5; d = math.hypot(q, h)
        if d < 0.2 or d > 0.52: return SGC["maild"] * 0.75
        return sl("maill" if h > 0.0 and n.dot(PSX_LIGHT) > -0.35 else "mail", p, n, 1.0, metal=True)
    def rings_arm(p, n, ao):   # its rows round the arm
        x = "L" if p.x > 0 else "R"; e, w, h = JOINTS[f"lowerarm01.{x}"], JOINTS[f"wrist.{x}"], JOINTS[f"upperarm01.{x}"]; best = None
        for a, b, o in ((h, e, 0.0), (e, w, (e - h).length)):
            d = (b - a).normalized(); t = min(max((p - a).dot(d), -0.1 if o == 0 else 0.0), (b - a).length); q = p - a - d * t
            if best is None or q.length < best[0]: best = (q.length, o + t, d, q)
        _, t, d, q = best; f = (V_((0, -1, 0)) - d * -d.y).normalized(); return rings_(V_((0, 0, t)), n, ao, math.atan2(q.dot(f.cross(d)), q.dot(f)) * 0.085)
    gd = sgm(s_metal("gold", wear=0.2), "b8862c"); st = sgm(s_metal("plate", wear=0.35), "737a80"); ml = sgm(rings_, "3e4143"); mla = sgm(rings_arm, "3e4143"); lea = sgm(s_hide("jhide"), "6e4526")
    dk = sgm(s_hide("jboot"), "3e2a1d"); wh = sgm(s_wool("creaml", mud=0.0), "d2c6a6"); fc = sgm(s_face, "cfc4b0"); ink = sgm(s_ink, "1c1a17")
    def s_pelt(p, n, ao):   # a cat's: dark spots, each its own size, on tawny fur lit along its lie
        d, at = _nzs.voronoi(p * 13.5); h = _nzs.noise(at[0] * 7.1); w = _nzs.noise(V_((p.x * 60, p.y * 60, p.z * 18)))
        if d[0] < 0.36 + 0.08 * h: return sl("spot", p, n, 1.0)
        return sl("peltl" if w > 0.22 else ("pelt" if w > -0.3 else "peltd"), p, n, ao)
    pelt = sgm(s_pelt, "c9a878")
    def s_gem(k):
        def f(p, n, ao): s = n.dot(PSX_LIGHT); return SGC[k + "l"] if s > 0.55 else (SGC[k] if s > 0 else SGC[k + "d"])
        return f
    SGC.update(ruby=V_((0.78, 0.06, 0.08)), rubyl=V_((1.0, 0.55, 0.5)), rubyd=V_((0.4, 0.02, 0.05)), jade=V_((0.1, 0.55, 0.42)), jadel=V_((0.6, 0.98, 0.82)), jaded=V_((0.03, 0.27, 0.22)))
    ruby = sgm(s_gem("ruby"), "c01018"); jade = sgm(s_gem("jade"), "1a8c6b")
    sk = sgm(sg_body(rings_, rings_arm, s_wool("dusk", mud=0.4), s_hide("jboot"), s_hide("jhide"), s_hide("jboot"), rings_), "3e4143")
    sg_man("maxmuscle-averageweight", 1, 900, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, lea, bulk=0.012, arms_out=0.035, lean=0.0)
    toeless_feet(sk); hb = bpy.data.objects["human"]; pants = sg_salvar(sgm(s_wool("dusk", folds=1, mud=0.4), "2f3a48"), 0.86, 1.14); H = SgHead()

    def bare(o):   # one skin only: its back is never seen
        o.modifiers.clear(); return o
    def rail(pts, r, m, bone=None, closed=False): return g_bead(pts, r, m, bone, closed, 4)

    # ================ tall boots, knee plates ================
    module("Greave")
    for s in ("L", "R"):
        k, a = JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; L = (k - a).length; b0 = a - Z * 0.035; b = f"lowerleg.{s}"
        bare(g_turn(b0, k, [(0.0, 0.058), (0.05, 0.061), (0.1, 0.058), (0.24, 0.078), (L * 0.88, 0.082), (L * 0.91, 0.098), (L * 1.0, 0.104), (L * 1.0, 0.085)], dk, b, 11, caps=(False, False), sharp=70))
        fr = V_((0.22 if s == "L" else -0.22, -1, 0)).normalized(); _, u1, u2 = g_frame(b0, k, fr); d = (k - b0).normalized()
        g_turn(b0 + d * 0.07, k, [(0.0, 0.066), (0.05, 0.070), (0.12, 0.084), (0.245, 0.088)], st, b, 5, fr, arc=(-58, 58), thick=0.008)   # a steel shin
        for t, r in ((0.07, 0.067), (0.315, 0.088)): g_bead([b0 + d * t + (u1 * sn_(q) + u2 * cs(q)) * r for q in (rad_(-60 + 24 * i) for i in range(6))], 0.0085, gd, b, sides=4)
        for t in (0.13, 0.25): g_bead([b0 + d * t + (u1 * sn_(q) + u2 * cs(q)) * (0.066 + 0.06 * t) for q in (rad_(62 + 236 * i / 6) for i in range(7))], 0.0085, lea, b, sides=4)
        c = k + fr * 0.058; bn = f"upperleg.{s}+lowerleg.{s}"
        g_turn(c, c + fr, [(-0.03, 0.078), (0.008, 0.074), (0.03, 0.046), (0.044, 0.008)], st, bn, 8, Z); g_turn(c, c + fr, [(-0.022, 0.082), (-0.006, 0.086), (0.004, 0.078)], gd, bn, 8, Z, caps=(False, False))

    # ================ the coat's skirt, the mail over it ================
    hm = {}; co = sg_coat(sgm(s_wool("jred", folds=1, stripe=("gold", 1.0, 0.0), hem=hm, mud=0.45), "7a1f1b"), 0.385, 0.290, 13, 1.0, pants, 150, 0.0, r_top=0.175)
    module("Hip"); n = 22; rings = []   # the mail shirt's skirt, scalloped
    for z, o in ((1.0, 0.024), (0.93, 0.030), (0.85, 0.036)):
        r = []
        for i in range(n):
            q = 360 * i / n; low = (0.018 if i % 2 else -0.012) if z < 0.86 else 0; p, d = sg_front(z, q, o, [co, *pants] if z < 0.99 else []); c = sg_mid(z); ln = min(max((p - c).length, 0.16), 0.255)
            r.append(c + d * ln + Z * low)
        rings.append(r)
    for j in range(1, len(rings)): rings[j] = [(rings[j][i - 1] + 2 * rings[j][i] + rings[j][(i + 1) % n]) / 4 + Z * (rings[j][i].z - (rings[j][i - 1].z + 2 * rings[j][i].z + rings[j][(i + 1) % n].z) / 4) for i in range(n)]
    sk_ml = g_loft(rings, ml, None, caps=(False, False), sharp=80, thick=0.010); bpy.context.view_layer.update()

    # ================ the trunk ================
    module("Chest"); shirt, _ = sg_shell([(0.99, 0.016), (1.1, 0.016), (1.2, 0.016), (1.3, 0.015), (1.385, 0.010)], ml)
    ARMS = {}
    for s in ("L", "R"):
        sg_sleeve(s, mla, 0.05, 1.12, 0.084, 0.080, 0.03, n=10, bone=None); ARMS[s] = bare(bpy.context.scene.collection.objects[-1])
        w = 0.93; bare(sg_bracer(s, st, None, 0.2, w, 0.066, 0.052, seg=10)); e, wr = JOINTS[f"lowerarm01.{s}"], JOINTS[f"wrist.{s}"]
        d, sd, f = g_frame(e, wr)
        for t, r in ((0.2, 0.067), (w, 0.053)): rail([e.lerp(wr, t) + (sd * sn_(q) + f * cs(q)) * r for q in (2 * math.pi * i / 10 for i in range(10))], 0.0085, gd, f"lowerarm.{s}", True)
        o_ = V_((1 if s == "L" else -1, 0, 0)); o_ = (o_ - d * o_.dot(d)).normalized()
        g_turn(e - d * 0.012 + o_ * 0.03, e + o_, [(0.0, 0.060), (0.028, 0.052), (0.046, 0.026), (0.052, 0.006)], st, f"lowerarm.{s}", 8, d)   # the elbow's cup
        bare(g_turn(e.lerp(wr, 0.93), wr, [(0.0, 0.055), (0.018, 0.058), (0.05, 0.047)], lea, f"lowerarm.{s}", 8, caps=(False, False)))
    # the breastplate: keeled, over three belly lames, gilt at every edge
    def keel(a): return 0.024 * math.exp(-((math.degrees(a)) / 15) ** 2)
    zs = [(1.145, 0.036), (1.19, 0.040), (1.25, 0.042), (1.31, 0.036), (1.355, 0.026)]; A = 58; nn = 10
    grid = [sg_ring(z, nn, (lambda a, o=o: o + keel((a + math.pi) % (2 * math.pi) - math.pi)), (-A * k, A * k)) for (z, o), k in zip(zs, (1.0, 1.05, 1.05, 0.95, 0.72))]
    for i, p in enumerate(grid[-1]): p.z -= 0.030 * cs(rad_(-90 + 180 * i / nn)) ** 2
    bp = g_loft(grid, st, "chest", closed=False, thick=0.012, sharp=50)
    edge = grid[0] + [r[-1] for r in grid[1:-1]] + grid[-1][::-1] + [r[0] for r in grid[1:-1]][::-1]; rail(edge, 0.0105, gd, "chest", True)
    lm = [bp]
    for i, (z0, z1) in enumerate(((1.092, 1.150), (1.040, 1.100))):
        r = [sg_ring(z0, 8, 0.040, (-52, 52)), sg_ring(z1, 8, 0.028, (-52, 52))]; lm.append(g_loft(r, st, "chest", closed=False, thick=0.010)); g_bead(r[0], 0.0075, gd, "chest", sides=4)
    bpy.context.view_layer.update()
    g_studs([(p, d) for z in (1.1, 1.05) for a in (-40, 40) for p, d in [sg_front(z + 0.012, a, 0.002, lm)]], gd, "chest", 0.010)
    # the back plate, plain, and the shirt's laced collar
    r = [sg_ring(z, 8, o, (128, 232)) for z, o in ((1.08, 0.024), (1.2, 0.028), (1.33, 0.024))]; bk = g_loft(r, st, "chest", closed=False, thick=0.010); g_bead(r[0], 0.0075, gd, "chest", sides=4)
    bpy.context.view_layer.update()

    # ================ sash, belt, pouches ================
    module("Body"); sg_sash(z0=0.985, z1=1.052, out=0.034, tails=1, skirts=[co, *pants, sk_ml])
    module("Hip"); bl, _ = sg_shell([(0.935, 0.034), (0.943, 0.048), (0.997, 0.048), (1.005, 0.034)], lea, "pelvis", 20)
    p, d = sg_front(0.970, 0, 0.053); sd = Z.cross(d).normalized(); g_turn(p - d * 0.006, p + d, [(0, 0.047), (0.012, 0.044), (0.017, 0.030)], gd, "pelvis", 8, Z); g_turn(p + d * 0.008, p + d, [(0, 0.026), (0.010, 0.020), (0.014, 0.004)], ruby, "pelvis", 6, Z)
    for a, w, h in ((-56, 0.076, 0.098), (-31, 0.062, 0.086), (30, 0.062, 0.086)):
        p, d = sg_front(0.955, a, 0.072); sd = Z.cross(d).normalized(); ax = (sd, d, Z); g_box(p - Z * 0.012, (w, 0.050, h), lea, "pelvis", ax, 0.010); g_box(p + d * 0.005 + Z * (h * 0.2 - 0.012), (w + 0.007, 0.054, h * 0.42), dk, "pelvis", ax, 0.009); g_studs([(p + d * 0.032 + Z * 0.0, d)], gd, "pelvis", 0.011)
    # ================ the baldric: from the steel shoulder to the left hip, powder charges on it ================
    module("Chest"); pts = sg_baldric(lea, 1, 1.02, 0.024, 0.012, objs=[shirt, *lm, bk], th=0.010); ob = scn.collection.objects[-1]; me = ob.data; m_ = len(pts); mid = sum((q[0] for q in pts), V_()) / m_
    ds = [(q[0] - mid).length for q in pts]; md = [sorted(ds[(i + k) % m_] for k in range(-3, 4))[3] for i in range(m_)]; md = [min(a, b) if pts[i][0].z > 1.30 else a for i, (a, b) in enumerate(zip(ds, md))]
    for i, (p, d, nr) in enumerate(pts):   # (where a ray met his neck it is drawn in to its neighbours; behind, it goes under the cloak)
        mv = (mid - p).normalized() * (ds[i] - md[i] + (0.055 if d.y > 0.05 and p.z > 1.22 else 0.0)); pts[i] = (p + mv, d, nr)
        for r in ([i, m_] if i == 0 else [i]):
            for k in range(4): me.vertices[r * 4 + k].co += mv
    fr = [q for q in pts if q[1].y < -0.75]
    for i in range(1, len(fr) - 1, 1):
        p, d, nr = fr[i]
        if 1.14 < p.z < 1.36: t = (fr[i + 1][0] - fr[i - 1][0]).normalized(); up = nr if nr.z > 0 else -nr; q = p + d * 0.016; g_turn(q - up * 0.038, q + up, [(0, 0.012), (0.006, 0.016), (0.05, 0.016), (0.056, 0.011), (0.076, 0.010)], gd if i % 2 else wh, "chest", 7, d)

    # ================ the steel shoulder (his right) ================
    module("Pauldrons")
    global psx_shell; was = psx_shell; psx_shell = lambda *a, **k: None   # (only where the plates lie: they are drawn here, lighter)
    try: PL = arm_plates("R", [st], plates=((0.034, -0.035, 0.105), (0.020, 0.05, 0.085), (0.006, 0.115, 0.090)), room=0.024)
    finally: psx_shell = was
    for k_, pl in enumerate(PL):
        an = [-pl[6] + 2 * pl[6] * i / 8 for i in range(9)]
        g_loft([[plate_point(pl, t, a, o)[0] for a in an] for t, o in (((0.0, -0.030), (0.3, 0.0), (1.0, 0.004)) if k_ == 0 else ((0.0, -0.004), (1.0, 0.004)))], st, None, closed=False, thick=0.010, sharp=50)
        rail([plate_point(pl, 1.0, a, 0.004)[0] for a in an], 0.0125, gd)
    g_studs([plate_point(pl, 0.62, a, 0.001) for pl in PL[:2] for a in (-62, -22, 22, 62)], gd, None, 0.012)
    # a raised guard to the neck
    rim = [plate_point(PL[0], 0.12, a, -0.016)[0] for a in range(-50, 51, 20)]; up_ = [q + Z * (0.012 + 0.062 * cs(rad_(a * 1.6))) + V_((0.012, 0, 0)) for q, a in zip(rim, range(-50, 51, 20))]
    g_loft([rim, up_], st, None, closed=False, thick=0.010, sharp=60); rail(up_, 0.0105, gd)

    # ================ the pelt over his left shoulder, the cloak under it ================
    bpy.context.view_layer.update(); under = [hb, shirt, bk, ARMS["L"], *lm]
    sh = JOINTS["upperarm01.L"]; O = V_((sh.x * 0.62, sg_mid(1.36).y + 0.012, sh.z - 0.055)); NA = 18; AZ = [-24 + 226 * i / (NA - 1) for i in range(NA)]; EL = (72, 54, 36, 18, 2, -16, -34)
    grid = []
    for j, el in enumerate(EL):
        row = []
        for i, az in enumerate(AZ):   # 0 the front, 90 his left, 180 the back
            jag = (4 if i % 2 else -4) if j == len(EL) - 1 else 0; e_ = rad_(el + jag - (8 * sn_(rad_(az - 60)) if j > 3 else 0)); d = V_((sn_(rad_(az)) * cs(e_), -cs(rad_(az)) * cs(e_), sn_(e_)))
            at = _cast(under, O + d * 0.42, -d, 0.0); ln = (at - O).length if at is not None else 0.13
            row.append((d, min(max(ln, 0.105), 0.250)))
        grid.append(row)
    for _ in range(2):   # smoothed: fur bridges the hollows
        ls = [[c[1] for c in r] for r in grid]
        grid = [[(c[0], max(c[1], (ls[max(j - 1, 0)][i] + ls[min(j + 1, len(ls) - 1)][i] + ls[j][max(i - 1, 0)] + ls[j][min(i + 1, NA - 1)]) / 4)) for i, c in enumerate(r)] for j, r in enumerate(grid)]
    P = [[O + d * (ln + 0.030 + 0.012 * j / 6 + 0.004 * sn_(i * 2.3 + j * 1.9)) for i, (d, ln) in enumerate(r)] for j, r in enumerate(grid)]
    for _ in range(4):   # its edge at the neck lies even
        for r in P[:2]: r[1:-1] = [(r[i - 1] + 2 * r[i] + r[i + 1]) / 4 for i in range(1, NA - 1)]
    module("Back"); mant = g_loft(P, pelt, "chest", closed=False, thick=0.024, sharp=80)
    g_bead([p - Z * 0.006 for p in P[0]], [0.006, 0.018] + [0.026] * (NA - 4) + [0.018, 0.006], pelt, "chest", sides=5); bpy.context.view_layer.update()
    # its boss, high on the breast, a cord across to the baldric
    c, d = sg_front(1.325, 12, -0.004, [mant, *lm]); d = (d + Z * 0.25).normalized(); g_turn(c, c + d, [(0, 0.043), (0.012, 0.040), (0.018, 0.026)], gd, "chest", 9, Z); g_turn(c + d * 0.014, c + d, [(0, 0.022), (0.010, 0.017), (0.014, 0.003)], ruby, "chest", 6, Z)
    # the cloak: from under the pelt down his back to the calf, its two edges of the same fur
    module("Robe"); NC = 21; CR = [(1.435, 0.118, 0.0), (1.36, 0.162, 0.002), (1.24, 0.200, 0.004), (1.08, 0.232, 0.010), (0.90, 0.268, 0.018), (0.70, 0.300, 0.026), (0.50, 0.328, 0.033), (0.32, 0.352, 0.038)]; grid = []
    y0 = sg_mid(1.2).y; own = [hb, shirt, bk, co, sk_ml, bl]
    for j, (z, r0, amp) in enumerate(CR):
        row = []; a0, a1 = 112 - 5 * j / 7, 226 + 8 * j / 7
        for i in range(NC):
            t = i / (NC - 1); q = rad_(a0 + (a1 - a0) * t); d = V_((sn_(q), -cs(q), 0)); c = V_((0, y0, z)); at = _cast(own, c + d * 0.7, -d, 0.0); ln = max(r0, min((at - c).length + 0.026, 0.40) if at is not None and z < 1.3 else 0)
            row.append([c + d * (ln + amp * sn_(t * math.pi * 7 + 0.5 * sn_(t * 9))) + Z * ((0.012 * sn_(t * 23)) if j == 7 else 0), d, ln])
        if grid:   # it never goes back in as it falls
            for k_, c_ in enumerate(row):
                w = grid[-1][k_][2]
                if c_[2] < w: c_[0] = c_[0] + c_[1] * (w - c_[2]); c_[2] = w
        grid.append(row)
    G = [[c[0] for c in r] for r in grid]
    rail(G[0], 0.0105, gd)
    clw = s_wool("dusk", folds=1, mud=0.55)
    def s_cloak(p, n, ao):   # by where it is on the sheet: fur at its edges and its foot, slate between, a gilt braid where they meet
        jj = (1.36 - p.z) / (1.36 - 0.32); a0, a1 = 112 - 5 * jj, 226 + 8 * jj; a = math.degrees(math.atan2(p.x, -(p.y - y0))) % 360; r = math.hypot(p.x, p.y - y0)
        e = min(rad_(a - a0) * r, rad_(a1 - a) * r, p.z - 0.32) + 0.004 * _nzs.noise(p * 30)
        if e < 0.066: return s_pelt(p, n, ao)
        if e < 0.084: return sl("gold", p, n, ao, metal=True)
        return clw(p, n, ao)
    g_loft(G, sgm(s_cloak, "2f3a48"), None, closed=False, thick=0.014, sharp=80)

    # ================ the head: mail, the gilt face, the cap ================
    module("Helmet"); bare(sg_veil(H, ml, -0.215, 0.102, 0.075, n=16, top=0.05, rows=4))
    US = [0.066, 0.044, 0.026, 0.008, -0.012, -0.034, -0.056, -0.080, -0.104, -0.128, -0.150]; NB = 12; g = []
    def rad(u): return 0.110 if u > -0.03 else 0.110 - 0.030 * ((-0.03 - u) / 0.12) ** 1.5
    for u in US:
        row = []
        for i in range(NB + 1):
            a = rad_(-74 + 148 * i / NB); r = rad(u); x = r * sn_(a); f = 1.14 * r * cs(a); G2 = lambda cx, cu, wx, wu: math.exp(-((abs(x) - cx) / wx) ** 2 - ((u - cu) / wu) ** 2)
            f += 0.016 * G2(0.038, 0.034, 0.032, 0.011) - 0.022 * G2(0.040, 0.006, 0.020, 0.013) + 0.010 * G2(0.055, -0.034, 0.022, 0.018) + 0.012 * G2(0.0, -0.118, 0.026, 0.018) - 0.010 * G2(0.0, -0.088, 0.03, 0.009)
            row.append(H(x, u, f))
        g.append(row)
    bare(g_loft(g, gd, "head", closed=False, sharp=60)); rail([r[0] for r in g] + g[-1][1:-1] + [r[-1] for r in g][::-1], 0.0095, gd, "head")
    F = lambda x, u, o=0.0: H(x, u, 1.14 * math.sqrt(max(rad(u) ** 2 - x * x, 0)) + o)
    g_loft([[F(-w, u, 0.0), F(0, u, o), F(w, u, 0.0), F(0, u, -0.012)] for u, w, o in ((0.040, 0.010, 0.014), (0.010, 0.0115, 0.020), (-0.020, 0.015, 0.034), (-0.036, 0.021, 0.040), (-0.046, 0.017, 0.016))], gd, "head", sharp=30)   # nose
    for x in (1, -1):
        g_mesh([F(x * a, b, o) for a, b, o in ((0.019, 0.006, 0.000), (0.034, 0.017, 0.001), (0.053, 0.015, 0.002), (0.064, 0.006, 0.003), (0.050, -0.003, 0.002), (0.032, -0.003, 0.001))], [(0, 1, 2, 3, 4, 5)], ink, "head", thick=0.004)   # the eyes' slits
        g_bead([F(x * a, b, o) for a, b, o in ((0.006, -0.056, 0.012), (0.026, -0.062, 0.015), (0.048, -0.062, 0.013), (0.066, -0.048, 0.010), (0.076, -0.030, 0.006))], [0.011, 0.0125, 0.011, 0.008, 0.004], gd, "head", sides=5)   # a moustache, turned up
        g_bead([F(x * a, b, o) for a, b, o in ((0.012, 0.030, 0.010), (0.036, 0.043, 0.012), (0.062, 0.038, 0.009), (0.080, 0.022, 0.004))], [0.007, 0.0095, 0.0085, 0.005], gd, "head", sides=5)   # brows
    g_mesh([F(a, b, -0.001) for a, b in ((-0.030, -0.080), (0.0, -0.075), (0.030, -0.080), (0.020, -0.090), (-0.020, -0.090))], [(0, 1, 2, 3, 4)], ink, "head", thick=0.004)   # its mouth
    # the cap: straight and tall, wider at its flat crown, its flap down his nape
    n = 16; prof = [(0.055, 0.112, 0.0), (0.12, 0.105, -0.002), (0.20, 0.102, -0.005), (0.282, 0.108, -0.010), (0.314, 0.111, -0.013), (0.326, 0.102, -0.014), (0.328, 0.05, -0.014)]
    g_loft([[H(r * sn_(q), u + 0.012 * (cs(q)) * (u > 0.2), f + 1.1 * r * cs(q)) for q in (2 * math.pi * i / n for i in range(n))] for u, r, f in prof], "accentcloth", "head", caps=(False, True), sharp=60)
    fl = []
    for u, r, h_ in ((0.075, 0.108, 60), (0.040, 0.120, 66), (-0.04, 0.128, 66), (-0.12, 0.140, 62), (-0.20, 0.172, 56)): fl.append([H(r * sn_(q), u, -0.010 + 1.08 * r * cs(q) + 0.008 * cs(i * math.pi)) for i in range(9) for q in [rad_(180 - h_ + 2 * h_ * i / 8)]])
    g_loft(fl, "accentcloth", "head", closed=False, thick=0.012, sharp=80); rail(fl[-1], 0.0105, gd, "head")
    H.turn([(0.048, 0.119), (0.056, 0.124), (0.082, 0.123), (0.090, 0.116)], gd, 16, cap=False)
    st_ = [(-58, 0.112), (-40, 0.112), (-39, 0.142), (-21, 0.142), (-20, 0.178), (0, 0.200), (20, 0.178), (21, 0.142), (39, 0.142), (40, 0.112), (58, 0.112)]   # the stepped brow plate
    bot, top = [H(0.121 * sn_(rad_(a)), 0.078, 0.121 * 1.12 * cs(rad_(a))) for a, _ in st_], [H(0.118 * sn_(rad_(a)), u, 0.118 * 1.12 * cs(rad_(a))) for a, u in st_]
    g_loft([bot, top], gd, "head", closed=False, thick=0.010, sharp=30)
    for a, u, k_ in ((-31, 0.106, jade), (31, 0.106, jade), (0, 0.112, ruby)):
        dr = (H.a * sn_(rad_(a)) + H.f * cs(rad_(a))).normalized(); c = H(0.119 * sn_(rad_(a)), u, 0.119 * 1.12 * cs(rad_(a))); r = 0.022 if a else 0.028; g_turn(c, c + dr, [(0, r), (0.012, r * 0.72), (0.017, 0.003)], k_, "head", 6, H.u)
    c = H(0, 0.165, 0.128); g_turn(c, c + H.u, [(-0.03, 0.012), (0.0, 0.020), (0.045, 0.015), (0.075, 0.024), (0.092, 0.020), (0.096, 0.012)], gd, "head", 8, H.f)   # the plume's socket
    fe = s_wool("creaml", mud=0.0)
    Q = H(0, 0.235, 0.132)
    def s_plume(p, n, ao): q = p - Q; t, w = q.dot(H.u), abs(q.dot(H.a)); return SGC["creamd"] if w < 0.006 or ((t - w * 0.9) / 0.048) % 1.0 < 0.26 else sl(SGC["creaml"].lerp(V_((1, 1, 0.96)), 0.55), p, n, 1.0)
    pw = sgm(s_plume, "e8e0cc"); vs = []; PR = [(0.0, 0.008, 0.0), (0.03, 0.030, 0.0), (0.045, 0.024, 0.002), (0.085, 0.044, 0.004), (0.10, 0.034, 0.005), (0.14, 0.044, 0.007), (0.155, 0.032, 0.007), (0.195, 0.032, 0.004), (0.205, 0.022, 0.002), (0.255, 0.002, -0.012)]   # notched like a leaf
    for t, w, b in [(t * 1.12, w * 1.12, b) for t, w, b in PR]: vs += [Q + H.u * t + H.f * b - H.a * w, Q + H.u * (t - 0.012) + H.f * (b + 0.012), Q + H.u * t + H.f * b + H.a * w]
    g_mesh(vs, [(j * 3 + i, j * 3 + i + 1, j * 3 + i + 4, j * 3 + i + 3) for j in range(len(PR) - 1) for i in range(2)], pw, "head", 40, thick=0.010)
    module("Body")


FIG_SULTANATE["janissary"] = janissary
