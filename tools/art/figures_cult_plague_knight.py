# The Cult's Plague Knight (class B, 32 mm). Run by make_figures.py in its own names, after figures_court.py (the ct_ shapes). In metres, face toward -y.
#
# On the owner's references, cues only: a tall, thin knight in corroded lamed plate whose helm ends in a long drinking needle, hooked elbows, a torn cloak in
# two halves, a strip of written vellum. Ours: the helm is a gnat's head and no helmet with holes (two great faceted eyes that shine, a keeled brow, a pair of
# combed feelers swept back, palps either side of the needle); the cloak is cut as two folded, veined wings; the shoulder plates are wing cases that end in a
# hook; the breastplate is ribbed as a thorax over a wasp's waist; and on its back a glass cistern of what it has drunk. No mark or emblem on it.
# The seat colour is the wings and the ruff. No man's body is in it: every plate names the bone it rides (web/src/anim/plated.ts), the cloth names none and
# the page hangs it. Its hands are empty: the page arms it (web/src/anim/loadout.ts).


def plague_knight():
    global TEX_CAP, UV_ANGLE
    ct_begin(tex=768, pew="55543f", pewd="23231b", pewl="8a876a", rust="84401c", rustd="3a1a0c", gold="b08434", goldd="59401a", goldl="eccb78", vel="94804f", veld="5f4d2c", vell="b8a474", script="3a2014", gore="6e1410",
             mail="484a40", maild="161712", maill="7f8170", eye="a4c412", eyel="e8fa5c", eyed="54700a", vit="a81410", vitl="ff5a3c", vitd="3c0606", leather="4a2e1c", leatherd="24150c", leatherl="7c5230", horn="c8b070", hornd="6a5426", hornl="f4e6ac")
    TEX_CAP = {}; UV_ANGLE = 66
    C = CT_C; X, Y, Z = _V((1, 0, 0)), _V((0, 1, 0)), Z3; sn, cs, rad, pi = math.sin, math.cos, math.radians, math.pi; lerp = lambda a, b, t: a + (b - a) * t
    J = ct_joints((0.222, 0.010, 1.565), (0.345, 0.065, 1.265), (0.400, -0.095, 1.030), (0.095, 0.0, 1.030), (0.135, -0.115, 0.575), (0.150, -0.070, 0.105), (0, 0.0, 1.670), (0, -0.045, 2.000),
                  right={"lowerleg01": (-0.150, -0.030, 0.575), "foot": (-0.190, 0.095, 0.105)})

    # ---- the paints: three clear tones, few and broad marks (the low-resolution pass keeps no small ones) ----
    def pits(p):   # eaten through, here and there: round holes a texel or two wide, in patches
        if _nz.noise(p * 5.5 + _V((4, 1, 9))) < 0.10: return False
        k = p / 0.055; c = _V((math.floor(k.x), math.floor(k.y), math.floor(k.z))); h = _nz.noise(c * 3.17 + _V((0.4, 0.7, 0.2)))
        return h > 0.02 and (k - c - _V((0.5, 0.5, 0.5))).length < 0.27 + 0.22 * h
    def pewter(wear=1.0, dark=0.0):
        def f(p, n, ao, e):
            s = n.dot(PSX_LIGHT) + 0.10 * _nz.noise(p * 12)
            if pits(p): return C["rustd"]
            if ao < 0.34: return psx_lit(C["pewd"].lerp(C["rustd"], 0.5), n, 1, p=p)
            run = _nz.noise(_V((p.x * 15, p.y * 15, p.z * 3.5)) + _V((3, 8, 1))) + 0.4 * max(0.0, 0.8 - ao)
            if run > 0.36: return psx_lit(C["rust"] if run > 0.44 else C["rust"].lerp(C["pewd"], 0.5), n, max(ao, 0.6), p=p)
            c = C["pewl"] if s > 0.58 else (C["pew"] if s > -0.12 else C["pew"].lerp(C["pewd"], 0.75))
            if e < 0.011 * wear and s > -0.3: c = C["pewl"]
            if dark: c = c.lerp(C["pewd"], dark)
            return psx_lit(c, n, max(ao, 0.62), metal=True, p=p)
        return ct_mat(f)
    PLATE, LOW = pewter(), pewter(0.7, 0.30)
    def gold_(p, n, ao, e):
        s = n.dot(PSX_LIGHT); return psx_lit(C["goldl"] if s > 0.40 else (C["gold"] if s > -0.35 else C["goldd"]), n, max(ao, 0.7), metal=True, p=p)
    GOLD = ct_mat(gold_)
    def mail_(p, n, ao, e):
        side = abs(n.x) > abs(n.y); a = (p.y if side else p.x) / 0.036; k = p.z / 0.027; row = math.floor(k); q = (a + 0.5 * (row % 2)) % 1.0 - 0.5; h = k - row - 0.5; d = math.hypot(q, h)
        return C["maild"] if d < 0.18 or d > 0.52 else psx_lit(C["maill"] if h > 0 and n.dot(PSX_LIGHT) > -0.35 else C["mail"], n, max(ao, 0.6), metal=True, p=p)
    MAIL = ct_mat(mail_); STRAP = ct_mat(lambda p, n, ao, e: psx_lit(C["leatherl"] if e < 0.010 and n.dot(PSX_LIGHT) > -0.2 else C["leather"], n, max(ao, 0.6), p=p)); DARK = ct_mat(ct_dark)
    def rim(pts, r=0.0095, bone=None, closed=False, m=None, sides=4): return ct_bead(pts, r, m or GOLD, bone, closed, sides)
    def ring(c, u, w, r, n=16): return [c + (u * sn(2 * pi * i / n) + w * cs(2 * pi * i / n)) * r for i in range(n)]

    # ================ the legs: long and thin, a keel down every plate ================
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; toe = _V((0.30 * x, -1, 0)).normalized(); up, lo = f"upperleg.{s}", f"lowerleg.{s}"; both = f"{up}+{lo}"
        T, S = (kn - hip).length, (an - kn).length
        ct_turned(hip, kn, [(-0.03, 0.074), (0.08, 0.090), (T - 0.08, 0.062), (T + 0.02, 0.054)], MAIL, up, 14, toe)
        ct_turned(kn, an, [(-0.02, 0.054), (0.1, 0.060), (S * 0.8, 0.044), (S, 0.046)], MAIL, lo, 12, toe)
        for a0, a1, r0, r1 in ((0.10, 0.215, 0.094, 0.102), (0.195, 0.300, 0.086, 0.094), (0.280, T - 0.070, 0.077, 0.084)):   # three lames down the thigh
            ct_turned(hip, kn, [(a0, r0 - 0.016), (a0 + 0.004, r0), (a1 - 0.004, r1), (a1, r1 - 0.014)], PLATE, up, 18, toe, beak=0.20)
        ct_turned(kn, an, [(0.060, 0.058), (0.066, 0.076), (0.15, 0.088), (0.24, 0.074), (S - 0.085, 0.052), (S - 0.045, 0.058), (S - 0.012, 0.076), (S - 0.006, 0.058)], PLATE, lo, 18, toe, beak=0.34)
        d, sd, f = ct_frame(kn, an, toe); rim([kn + d * t + (sd * sn(q) + f * cs(q) * (1 + 0.34 * max(0.0, cs(q)) ** 5)) * r for t, r in ((0.066, 0.077),) for q in (2 * pi * i / 18 for i in range(18))], 0.009, lo, True)
        kf = (toe + Z * 0.10).normalized(); c = kn + kf * 0.036   # the knee: a dish drawn to a point above and below
        ct_turned(c, c + kf, [(-0.045, 0.074), (0.0, 0.080), (0.026, 0.066), (0.050, 0.036), (0.070, 0.006)], PLATE, both, 16, Z, beak=0.75)
        tr = kf.cross(Z).normalized(); vv = tr.cross(kf); rim([c + (tr * sn(q) + vv * cs(q) * (1 + 0.75 * max(0.0, cs(q)) ** 5)) * 0.081 for q in (2 * pi * i / 16 for i in range(16))], 0.0085, both, True)
        g = _V((an.x, an.y, 0)); tr = toe.cross(Z).normalized()   # the shoe: overlapping lames to a long thin point
        def sole(y, w, h, z0=0.0, n=11): return [g + toe * y + tr * (w * math.copysign(abs(cs(q)) ** 0.75, cs(q))) + Z * (z0 + h * max(0.0, sn(q)) ** 0.72 * (1 + 0.18 * max(0.0, sn(q)) ** 8)) for q in (pi * i / (n - 1) for i in range(n))]
        rows = [(-0.086, 0.028, 0.060), (-0.078, 0.044, 0.105), (-0.02, 0.053, 0.128), (0.035, 0.053, 0.118)]
        for y, w, h in ((0.037, 0.060, 0.106), (0.087, 0.062, 0.088), (0.137, 0.058, 0.068), (0.187, 0.046, 0.050)): rows += [(y, w - 0.008, h - 0.006), (y + 0.046, w, h - 0.004)]
        rows += [(0.250, 0.026, 0.032), (0.300, 0.012, 0.022, 0.004), (0.340, 0.003, 0.008, 0.014)]
        ct_loft([sole(*r) for r in rows], PLATE, lo, sharp=34)

    # ================ the arms, a hook at each elbow ================
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"; U, F = (el - sh).length, (wr - el).length; out_ = _V((x, 0.35, 0)); ub = f"{ua}+{la}"
        ct_turned(sh, el, [(-0.02, 0.056), (0.1, 0.060), (U, 0.048), (U + 0.02, 0.038)], MAIL, ua, 12)
        for a0, a1, r1 in ((0.115, 0.185, 0.066), (0.165, 0.235, 0.063), (0.215, U - 0.040, 0.060)): ct_turned(sh, el, [(a0, r1 - 0.022), (a0 + 0.004, r1 - 0.007), (a1 - 0.004, r1), (a1, r1 - 0.014)], PLATE, ua, 14, out_)
        ct_turned(el, wr, [(-0.02, 0.044), (0.08, 0.052), (F, 0.038)], MAIL, la, 12)
        ct_turned(el, wr, [(0.040, 0.046), (0.046, 0.060), (0.12, 0.062), (F - 0.10, 0.047), (F - 0.055, 0.045), (F - 0.012, 0.062), (F - 0.006, 0.048)], PLATE, la, 16, out_, beak=0.24)
        d, sd, f = ct_frame(el, wr, out_); rim([wr - d * 0.010 + (sd * sn(q) + f * cs(q) * (1 + 0.24 * max(0.0, cs(q)) ** 5)) * 0.064 for q in (2 * pi * i / 14 for i in range(14))], 0.0085, la, True)
        o_ = ((el - sh).normalized() - d).normalized(); o_ = (o_ + X * x * 0.55).normalized(); c = el + o_ * 0.018
        ct_turned(c, c + o_, [(-0.035, 0.062), (0.0, 0.068), (0.026, 0.052), (0.042, 0.024)], PLATE, ub, 14, Z, beak=0.3)
        ct_horn([c + o_ * 0.026, c + o_ * 0.085 + Z * 0.020, c + o_ * 0.120 + Z * 0.085, c + o_ * 0.105 + Z * 0.150], 0.026, GOLD, ub, 7, 3, 3, tip=0.003)
        ct_fist(s, LOW, la, 1.12)
        w_ = J[f"wrist.{s}"]; hd = FISTS[s][1]; side = hd.cross(Y).normalized() * 1.0; side = side if side.x * x > 0 else -side
        ct_sheet(lambda u, v: w_ + hd * lerp(-0.020, 0.105, v) + side * (0.052 - 0.020 * (2 * u - 1) ** 2 - 0.016 * v * v) + side.cross(hd) * ((2 * u - 1) * lerp(0.050, 0.030, v)), 6, 4, PLATE, la, 0.008, inward=w_)   # the plate on the back of the hand

    # ================ the trunk: a ribbed thorax, a wasp's waist of lames ================
    module("Chest")
    def thorax(z):   # half width, depth before and behind
        rows = [(1.020, 0.150, 0.118, 0.112), (1.090, 0.124, 0.100, 0.096), (1.150, 0.112, 0.094, 0.090), (1.230, 0.128, 0.110, 0.100), (1.330, 0.166, 0.142, 0.124), (1.440, 0.192, 0.152, 0.140), (1.530, 0.184, 0.132, 0.138), (1.600, 0.140, 0.098, 0.112), (1.650, 0.092, 0.076, 0.090)]
        z = min(rows[-1][0], max(rows[0][0], z)); i = max(k for k in range(len(rows) - 1) if rows[k][0] <= z + 1e-9); a, b = rows[i], rows[i + 1]; t = sstep((z - a[0]) / (b[0] - a[0])) * 0.4 + (z - a[0]) / (b[0] - a[0]) * 0.6
        return [lerp(a[k], b[k], t) for k in (1, 2, 3)]
    def skin(q, z, o=0.0, ridge=0.024):
        rx, yf, yb = thorax(z); c, s_ = cs(q), sn(q); return _V(((rx + o) * math.copysign(abs(s_) ** 0.88, s_), -((yf if c > 0 else yb) + o) * math.copysign(abs(c) ** 0.88, c) - (ridge if c > 0 else -0.010) * abs(c) ** 14, z))
    N = 40
    def rib(q, z):   # bowed ribs, a bright one and a deep one by turns, fading at the keel and the top
        a = abs((q + pi) % (2 * pi) - pi); k = sstep((a - 0.16) / 0.12) * sstep((1.9 - a) / 0.3) * sstep((z - 1.235) / 0.03) * sstep((1.475 - z) / 0.03); w = (z + 0.055 * a - 1.24) / 0.058
        return k * (0.5 - 0.5 * cs(2 * pi * w))
    zs = [1.195, 1.205] + [1.22 + 0.0145 * i for i in range(19)] + [1.50, 1.53, 1.56, 1.59, 1.615]
    plain = CT_FN[PLATE]
    def breast(p, n, ao, e):
        q = math.atan2(p.x, -p.y); k = rib(q, p.z); in_ = 1.235 < p.z < 1.475 and 0.2 < abs(q) < 1.75
        return psx_lit(C["pewd"].lerp(C["rustd"], 0.5), n, 1, p=p) if in_ and k < 0.22 else (psx_lit(C["pewl"], n, 1, metal=True, p=p) if in_ and k > 0.75 and n.dot(PSX_LIGHT) > -0.2 and not pits(p) else plain(p, n, ao, e))
    ct_loft([[skin(2 * pi * i / N, z, -0.020 if k == 0 else 0.004 + 0.018 * rib(2 * pi * i / N, z)) for i in range(N)] for k, z in enumerate(zs)], ct_mat(breast), "chest", sharp=36, worn=False)
    rim([skin(2 * pi * i / 24, 1.207, 0.006) for i in range(24)], 0.0105, "chest", True)
    for i, (z0, z1) in enumerate(((1.150, 1.205), (1.098, 1.160), (1.040, 1.108))):   # the waist
        ct_loft([[skin(2 * pi * k / 28, z, o, 0.018) for k in range(28)] for z, o in ((z1, -0.02), (z1 - 0.004, 0.0), (z0 + 0.004, 0.012), (z0, -0.006))], LOW, "chest:0.6+pelvis:0.4" if i < 2 else "pelvis", sharp=36)
    for a, z, r in ((1.571, 1.655, 0.108), (1.640, 1.712, 0.092)):   # the gorget
        ct_turned(_V((0, 0.006, a)), _V((0, 0.002, a + 1)), [(0, r - 0.012), (0.004, r + 0.012), (z - a - 0.004, r - 0.008), (z - a, r - 0.024)], PLATE, "chest", 18, beak=0.10)
        rim([_V((sn(q) * (r - 0.006), 0.004 - cs(q) * (r - 0.006) * (1 + 0.10 * max(0.0, cs(q)) ** 5), z)) for q in (2 * pi * i / 18 for i in range(18))], 0.0085, "chest", True)

    # ================ the shoulder plates: wing cases, a hook at the end of each ================
    module("Pauldrons")
    for s, x in (("L", 1), ("R", -1)):
        sh, el = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"]; ad = (el - sh).normalized(); up_ = -ad; o_ = (X * x - ad * ad.x * x).normalized(); fb = _V((0, -1, 0)); fb = (fb - ad * fb.dot(ad) - o_ * fb.dot(o_)).normalized(); c0 = sh - X * x * 0.020
        way = lambda f, t: (up_ * cs(f) + o_ * sn(f)) * cs(t) + fb * sn(t); ua = f"upperarm.{s}"
        for f0, f1, R, tip, b in ((62, 104, 0.106, 0.0, ua), (34, 82, 0.116, 0.0, ua), (-44, 58, 0.126, 0.062, f"{ua}:0.6+chest:0.4")):
            def shell(u, v):
                t = (2 * u - 1) * rad(84); f = rad(lerp(f0, f1, v)); mid = max(0.0, 1 - abs(2 * u - 1) * 1.15); r = R + 0.012 * v * v + 0.014 * max(0.0, 1 - abs(2 * u - 1) * 4) + (tip * 0.75 * sstep((v - 0.45) / 0.55) * mid ** 1.5)
                return c0 + way(f, t) * r * 1.0 + (o_ * 1.05 + Z * 0.55) * (tip * mid ** 1.6 * sstep((v - 0.5) / 0.5)) + fb * 0.010 * sn(t)
            _, e, g = ct_sheet(shell, 14, 9 if tip else 4, PLATE, b, 0.010, inward=c0, sharp=44)
            rim(e, 0.0100, b, True)
        ct_studs([(c0 + way(rad(8), rad(t)) * 0.137, way(rad(8), rad(t))) for t in (-52, 52)], GOLD, f"{ua}:0.6+chest:0.4", 0.019)

    # ================ the helm: a gnat's head ================
    module("Helmet")
    hu = _V((0, -0.10, 1.0)).normalized(); hf = _V((0, -1.0, -0.20)); hf = (hf - hu * hf.dot(hu)).normalized(); O = _V((0, -0.022, 1.800)); H = lambda a, u, f: O + X * a + hu * u + hf * f
    prof = [(-0.128, 0.030, 0.034, 0.012), (-0.118, 0.066, 0.072, 0.012), (-0.080, 0.100, 0.108, 0.010), (-0.030, 0.112, 0.122, 0.008), (0.030, 0.108, 0.118, 0.004), (0.080, 0.088, 0.094, -0.006), (0.120, 0.064, 0.068, -0.018), (0.158, 0.044, 0.048, -0.028), (0.176, 0.040, 0.043, -0.032)]
    ct_loft([[H(w * sn(q), z + h * cs(q) * (1 + 0.12 * max(0.0, cs(q)) ** 10), f) for q in (2 * pi * i / 22 for i in range(22))] for f, w, h, z in prof], PLATE, "head", sharp=34, worn=False)
    ct_turned(H(0, -0.135, -0.012), H(0, 0.10, -0.012), [(0, 0.060), (0.005, 0.088), (0.055, 0.104), (0.075, 0.090)], LOW, "head", 18)   # the neck of the helm
    crest = [H(0, z + h * 1.12, f) for f, w, h, z in prof[1:]]; rim(crest, 0.0145, "head")
    def eye_(p, n, ao, e):   # six-sided cells, each its own shade, dark between them
        c, d, u, w = eyes[0 if p.x > 0 else 1]; q = p - c; a, b = q.dot(w) / 0.036, q.dot(u) / 0.036; best = []
        for i in range(-4, 5):
            for j in range(-4, 5): best.append((math.hypot(a - i - 0.5 * (j % 2), b - j * 0.866), i, j))
        best.sort(); (d0, i, j), d1 = best[0], best[1][0]
        if d1 - d0 < 0.24: return C["eyed"].lerp(C["ink"], 0.45)
        k = _nz.noise(_V((i * 2.3, j * 3.1, 0.5))) + 0.55 * (b * 0.036 / 0.08)
        return (*(C["eyel"] if k > 0.42 else (C["eye"] if k > -0.30 else C["eye"].lerp(C["eyed"], 0.6))), 1.0)
    EYE = ct_mat(eye_); eyes = []
    for x in (1, -1):   # the eyes: facets of glass, one flat pane each, in a brass ring
        c = H(0.074 * x, 0.022, 0.046); d = (X * x * 0.86 + hf * 0.52 + hu * 0.14).normalized(); u = hu - d * hu.dot(d); u.normalize(); w = u.cross(d); eyes.append((c, d, u, w))
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0); vs = [c + u * v.co.x * 0.084 + w * v.co.y * 0.070 + d * v.co.z * 0.062 for v in bm.verts]; fs = [tuple(v.index for v in f.verts) for f in bm.faces]; bm.free()
        ct_solid(vs, fs, EYE, "head", 5, flat=True)
        rim([c - d * 0.006 + u * cs(q) * 0.086 + w * sn(q) * 0.073 for q in (2 * pi * i / 18 for i in range(18))], 0.0125, "head", True)
        a0 = H(0.030 * x, 0.108, 0.060); line = [a0, H(0.052 * x, 0.165, 0.085), H(0.092 * x, 0.225, 0.045), H(0.130 * x, 0.250, -0.050), H(0.150 * x, 0.225, -0.150)]   # a feeler, combed
        path = ct_tube(line, [0.016, 0.014, 0.012, 0.010, 0.005], GOLD, "head", 6, 4)
        for i in range(3, len(path) - 1, 2):
            p = path[i]; t = (path[i + 1] - path[i - 1]).normalized(); o = (X * x * 0.9 + hu * 0.30 - t * (X * x * 0.9 + hu * 0.30).dot(t)).normalized(); L = 0.060 * sn(pi * min(1, (i + 2) / len(path))) + 0.014
            ct_horn([p, p + o * L * 0.6 + t * L * 0.35, p + o * L + t * L * 0.9], 0.0088, GOLD, "head", 5, 3, 1, tip=0.003)
        b = H(0.030 * x, -0.046, 0.158); ct_tube([b, b + hf * 0.075 + X * x * 0.026 - hu * 0.006, b + hf * 0.150 + X * x * 0.030 - hu * 0.034, b + hf * 0.200 + X * x * 0.018 - hu * 0.066], [0.017, 0.017, 0.013, 0.004], LOW, "head", 7, 3)   # a palp
    n0 = H(0, -0.030, 0.166)
    at = lambda t: n0 + hf * 0.46 * t - hu * (0.045 * t + 0.060 * t * t)
    def needle(p, n, ao, e):
        t = (p - n0).dot(hf) / 0.46; s = n.dot(PSX_LIGHT)
        if t + 0.10 * _nz.noise(p * 40) > 0.50: return psx_lit(C["vitl"] if s > 0.45 else (C["vit"] if s > -0.4 else C["vitd"]), n, 1, True, p=p)
        return psx_lit(C["pewl"] if s > 0.1 else C["pew"], n, 1, metal=True, p=p)
    ct_tube([at(i / 6) for i in range(7)], [0.031, 0.026, 0.023, 0.020, 0.017, 0.012, 0.002], ct_mat(needle), "head", 8, 2)
    for t, r in ((0.02, 0.040), (0.20, 0.032), (0.38, 0.029)): a, d_, f_ = ct_frame(at(t), at(t + 0.02), Z); rim(ring(at(t), d_, f_, r - 0.004, 10), 0.0085, "head", True)

    # ================ on its back: the cistern, fed by two pipes ================
    module("Back")
    c = _V((0, 0.205, 1.500)); t_ = _V((0, 0.10, -1.0)).normalized()   # (hung from its neck, down)
    def glass(p, n, ao, e):
        s = n.dot(PSX_LIGHT); h = (p - c).dot(t_)
        if (h - 0.012) % 0.072 < 0.020: return psx_lit(C["leatherd"], n, 1, True, p=p)
        if n.dot(_V((-0.45, 0.80, 0.40)).normalized()) > 0.93: return psx_lit(C["vitl"], n, 1, True, p=p)
        return psx_lit(C["vit"] if s > -0.6 else C["vitd"].lerp(C["vit"], 0.4), n, 1, True, p=p)
    ct_turned(c, c + t_, [(0.0, 0.034), (0.03, 0.056), (0.09, 0.080), (0.15, 0.086), (0.21, 0.076), (0.27, 0.050), (0.315, 0.022), (0.345, 0.004)], ct_mat(glass), "chest", 14, Y, sharp=70)
    ct_turned(c - t_ * 0.040, c, [(0, 0.022), (0.006, 0.036), (0.034, 0.040), (0.048, 0.050), (0.054, 0.044)], GOLD, "chest", 12, Y)
    _, w_, v_ = ct_frame(c, c + t_, Y); rim(ring(c + t_ * 0.150, w_, v_, 0.087, 14), 0.0095, "chest", True)
    ct_block(_V((0, 0.150, 1.365)), (0.11, 0.07, 0.10), LOW, "chest", bevel=0.014)
    for x in (1, -1): ct_tube([c - t_ * 0.030 + X * 0.012 * x, c - t_ * 0.090 + X * 0.045 * x + Y * 0.010, _V((0.078 * x, 0.140, 1.655)), _V((0.062 * x, 0.060, 1.700))], [0.017] * 4, STRAP, "chest", 7, 4)

    # ================ the hips: a belt, long lamed petals over mail, the vellum ================
    module("Hip")
    hoop = lambda z, o, n=28: [skin(2 * pi * i / n, z, o, 0.012) for i in range(n)]
    ct_loft([hoop(1.052, 0.004), hoop(1.050, 0.018), hoop(1.012, 0.024), hoop(1.008, 0.006)], STRAP, "pelvis", sharp=40)
    p = skin(0, 1.030, 0.020, 0.012); ct_turned(p + Y * 0.010, p - Y, [(0, 0.044), (0.014, 0.041), (0.020, 0.026), (0.034, 0.018), (0.040, 0.004)], GOLD, "pelvis", 10, Z)
    def flare(q, z, o): b = skin(q, 1.025, 0.0, 0.0); k = (1.025 - z); d = _V((b.x, b.y, 0)).normalized(); return _V((b.x, b.y, z)) + d * (o + k * 0.24)
    for x, s in ((1, "L"), (-1, "R")):
        for a0, a1, z1, b in ((24, 74, 0.700, f"pelvis+upperleg.{s}"), (70, 122, 0.640, f"pelvis:0.6+upperleg.{s}:0.4"), (118, 162, 0.715, "pelvis")):
            n = 4; L = (1.026 - z1) / n; o1 = 0.012 if a0 != 70 else 0.026
            for j in reversed(range(n)):
                z_a, z_b = 1.030 - L * j, 1.030 - L * (j + 1) - 0.022; am, hw = (a0 + a1) / 2, (a1 - a0) / 2 * (1.0, 1.04, 0.98, 0.80)[j]
                def lame(u, v): t = 2 * u - 1; w = hw * (1 - (0.16 * v if j < 3 else 0.10 * v)); z = lerp(z_a, z_b, v) - (0.012 if j < 3 else 0.060) * v * (1 - abs(t)) ** 1.0 + 0.0; return flare(rad((am + t * w) * x), z, o1 + 0.011 * v + 0.012 * max(0.0, 1 - abs(t) * 3) + 0.003 * (n - j))
                _, e, g = ct_sheet(lame, 6, 2, PLATE, b, 0.009, inward=(0, 0, 0.85), sharp=34)
                rim([e[k] for k in range(len(e))] if j == n - 1 else [_V(q_) for q_ in g[-1]], 0.0088, b, j == n - 1)
    module("Robe")
    def skirt(u, v): q = (u * 2 - 1) * pi; z1 = 0.755 + 0.018 * (int(u * 40 + 0.5) % 2); z = lerp(1.030, z1, v); return flare(q, z, -0.012 - 0.030 * v)
    ct_sheet(skirt, 40, 4, MAIL, None, 0.010, inward=(0, 0, 0.9), sharp=60, worn=False)
    def vellum(p, n, ao, e):   # rows of crooked strokes that say nothing
        s = n.dot(PSX_LIGHT); z = p.z / 0.058; row = math.floor(z); v = z - row; col = p.x / 0.034 + 0.4 * (row % 2); k = math.floor(col); h = col - k; r = _nz.noise(_V((k * 3.7, row * 5.1, 0.5)))
        low = sstep((0.60 - p.z) / 0.16) + 0.5 * _nz.noise(p * 16)
        if low > 0.62: return psx_lit(C["gore"], n, 1, p=p)
        if e > 0.016 and 0.22 < v < 0.78 and r > -0.12 and ((h < 0.36) if r > 0.12 else (0.36 < v < 0.60)): return psx_lit(C["script"], n, 1, p=p)
        return psx_lit(C["vell"] if s > 0.3 else (C["vel"] if s > -0.45 else C["veld"]), n, max(ao, 0.7), p=p)
    def strip(u, v):
        t = 2 * u - 1; w = 0.066 + 0.030 * v; z = lerp(1.015, 0.430, v) - (0.040 * abs(_nz.noise(_V((u * 4.4, 2, 3)))) if v > 0.99 else 0); b = flare(0, max(z, 0.60), 0.026 + 0.004 * cs(t * pi)); return _V((t * w, b.y - 0.012 * sn(v * 5) * v, z))
    ct_sheet(strip, 8, 14, ct_mat(vellum), None, 0.010, inward=(0, 0, 0.8), sharp=60)

    # ================ the seat colour: a ruff, and the cloak cut as two folded wings, eaten through ================
    module("Body")
    def pierced(P, nu, nv, holes, bone=None, thick=0.010, inward=(0, 0, 1.0)):   # a cloth with cells left out of it, closed round each
        g = [_V(P(i / nu, j / nv)) for j in range(nv + 1) for i in range(nu + 1)]; M_ = nu + 1; cell = {(i, j) for i in range(nu) for j in range(nv)} - holes; nr = []
        for j in range(nv + 1):
            for i in range(M_):
                k = (g[j * M_ + min(i + 1, nu)] - g[j * M_ + max(i - 1, 0)]).cross(g[min(j + 1, nv) * M_ + i] - g[max(j - 1, 0) * M_ + i]); nr.append(k.normalized() if k.length > 1e-12 else Y)
        m_ = (nv // 2) * M_ + nu // 2
        if nr[m_].dot(g[m_] - _V(inward)) < 0: nr = [-q for q in nr]
        K = len(g); vs = [p + q * thick for p, q in zip(g, nr)] + g; fs = []
        for i, j in sorted(cell):
            a, b, c_, d_ = j * M_ + i, j * M_ + i + 1, (j + 1) * M_ + i + 1, (j + 1) * M_ + i; fs += [(a, b, c_, d_), (d_ + K, c_ + K, b + K, a + K)]
            for (o, u, w) in (((i, j - 1), a, b), ((i + 1, j), b, c_), ((i, j + 1), c_, d_), ((i - 1, j), d_, a)):
                if o not in cell: fs.append((u, w, w + K, u + K))
        used = sorted({k for f in fs for k in f}); at_ = {k: i for i, k in enumerate(used)}
        return ct_solid([vs[k] for k in used], [tuple(at_[k] for k in f) for f in fs], "accentcloth", bone, 60, worn=False)
    def ruff(u, v): q = u * 2 * pi; k = 0.5 + 0.5 * cs(q * 9); r = lerp(0.098, 0.196, v); return _V((sn(q) * r * 1.08, 0.012 - cs(q) * r * 0.94, 1.668 - 0.112 * v ** 1.5 + 0.020 * k * v - (0.026 * abs(_nz.noise(_V((sn(q) * 4, cs(q) * 4, 1)))) if v > 0.9 else 0)))
    ct_sheet(ruff, 36, 4, "accentcloth", "chest", 0.010, inward=(0, 0, 1.2), sharp=70)
    NU, NV = 14, 22
    for x in (1, -1):
        def wing(u, v):   # u: from the spine out; v: down
            wide = lerp(0.150, 0.330, sstep(v / 0.60)) * (1 - 0.62 * sstep((v - 0.70) / 0.30) ** 1.6); mid = 0.112 + 0.115 * v + 0.030 * sn(v * pi); z = 1.600 - 1.200 * v + 0.10 * (2 * u - 1) ** 2 * sstep((v - 0.8) / 0.2)
            t = 2 * u - 1; q = mid + t * wide / 2; y = 0.128 + 0.175 * sstep(v / 0.9) - 0.10 * max(0.0, t) ** 2 * (0.35 + 0.65 * (1 - v)) + 0.016 * sstep(v / 0.25) * cs(u * 5 * 2 * pi) + 0.012 * sn(v * 7 + x)
            if v > 0.99 or u in (0, 1): z += 0.016 * _nz.noise(_V((u * 9, v * 13, x * 3)))
            return _V((q * x, y, z))
        rnd = {(9, 16), (10, 16), (9, 17), (4, 18), (4, 17), (11, 12), (7, 20)} if x > 0 else {(10, 17), (10, 18), (5, 16), (6, 16), (6, 17), (11, 13), (8, 20)}
        pierced(wing, NU, NV, rnd)
        rim([_V(wing(1, v / 11)) for v in range(12)], 0.011, None, m="accentcloth")   # the stout leading vein


COURT["plague-knight"] = plague_knight; RAGDOLL.add("plague-knight")
