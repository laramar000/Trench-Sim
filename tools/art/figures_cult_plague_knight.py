# The Cult's Plague Knight (class B, 32 mm). Run by make_figures.py in its own names, after figures_court.py (the ct_ shapes). In metres, face toward -y.
#
# On the owner's references, cues only: a tall, thin knight in corroded lamed plate; a round closed helm of rusted iron, punched with breathing holes, drawn
# out into a long barbed needle with wire hung on it, over a high lamed neck; hooked elbows, a torn cloak in two halves, a strip of vellum. Ours: the cloak is
# cut as two folded, veined wings; the shoulder plates are wing cases, sloping down over the arms; the breastplate is ribbed as a thorax over a wasp's waist; and out of
# its back grows a gnat's belly, swollen with what it has drunk. No mark or emblem on it. The rust is thickest on the head and thins down the armour.
# The seat colour is the wings and the ruff. No man's body is in it: every plate names the bone it rides (web/src/anim/plated.ts), the cloth names none and
# the page hangs it. Its hands are empty: the page arms it (web/src/anim/loadout.ts).


def plague_knight():
    global TEX_CAP, UV_ANGLE
    ct_begin(tex=768, pew="5a513e", pewd="261d16", pewl="7e735a", iron="4a2315", irond="1f0d08", ironl="6c3820", ironw="a07850", rust="84401c", rustd="3a1a0c", gold="b08434", goldd="59401a", goldl="eccb78", vel="94804f", veld="5f4d2c", vell="b8a474", gore="6e1410",
             mail="484a40", maild="161712", maill="7f8170", vit="a81410", vitl="ff5a3c", vitd="3c0606", leather="4a2e1c", leatherd="24150c", leatherl="7c5230", horn="c8b070", hornd="6a5426", hornl="f4e6ac")
    TEX_CAP = {}; UV_ANGLE = 66
    C = CT_C; X, Y, Z = _V((1, 0, 0)), _V((0, 1, 0)), Z3; sn, cs, rad, pi = math.sin, math.cos, math.radians, math.pi; lerp = lambda a, b, t: a + (b - a) * t
    J = ct_joints((0.222, 0.010, 1.565), (0.345, 0.065, 1.265), (0.400, -0.095, 1.030), (0.095, 0.0, 1.030), (0.135, -0.115, 0.575), (0.150, -0.070, 0.105), (0, 0.0, 1.670), (0, -0.045, 2.000),
                  right={"lowerleg01": (-0.150, -0.030, 0.575), "foot": (-0.190, 0.095, 0.105)})

    hu = _V((0, -0.10, 1.0)).normalized(); hf = _V((0, -1.0, -0.20)); hf = (hf - hu * hf.dot(hu)).normalized(); O = _V((0, -0.030, 1.868)); H = lambda a, u, f: O + X * a + hu * u + hf * f   # the head's own axes
    # ---- the paints: three clear tones, few and broad marks (the low-resolution pass keeps no small ones) ----
    def pewter(wear=1.0, dark=0.0):
        def f(p, n, ao, e):
            s = n.dot(PSX_LIGHT) + 0.10 * _nz.noise(p * 12)
            if ao < 0.34: return psx_lit(C["pewd"].lerp(C["rustd"], 0.5), n, 1, p=p)
            run = _nz.noise(_V((p.x * 9, p.y * 9, p.z * 4.5)) + _V((3, 8, 1))) + 0.12 * _nz.noise(p * 34) + 0.4 * max(0.0, 0.8 - ao)
            if run > 0.40: return psx_lit(C["rust"] if run > 0.47 else C["rust"].lerp(C["pewd"], 0.5), n, max(ao, 0.6), p=p)
            c = C["pewl"] if s > 0.58 else (C["pew"] if s > -0.12 else C["pew"].lerp(C["pewd"], 0.75))
            if e < 0.011 * wear and s > -0.3: c = C["pewl"]
            if dark: c = c.lerp(C["pewd"], dark)
            red = 0.62 * sstep((p.z - 1.24 + 0.10 * _nz.noise(p * 7)) / 0.42) * (1 - 0.6 * sstep((abs(p.x) - 0.13) / 0.12))   # redder toward the head
            if red > 0.02: c = c.lerp(C["ironl"] if s > 0.58 else (C["iron"] if s > -0.12 else C["irond"]), red)
            return psx_lit(c, n, max(ao, 0.62), metal=True, p=p)
        return ct_mat(f)
    PLATE, LOW, CASE = pewter(), pewter(0.7, 0.30), pewter(1.0, 0.45)
    def rusted(holes=False):   # the helm's iron, red-brown; lit from above in one clear tone, so the dome and the needle are seen from high
        def f(p, n, ao, e):
            s = n.dot(PSX_LIGHT) + 0.16 * _nz.noise(p * 16)
            if holes:
                q = p - O; a, el = math.atan2(abs(q.x), q.dot(hf)), math.asin(max(-1, min(1, q.dot(hu) / q.length))); j = round(el / 0.235); k = (a / 0.272) + 0.5 * (j % 2); i = round(k); h = math.hypot((k - i) * 0.272 * cs(el), el - j * 0.235)
                in_ = ((a - 1.02) / 0.80) ** 2 + ((el - 0.10) / 0.72) ** 2
                if in_ < 1.0 and h < 0.083: return C["ink"].lerp(C["irond"], 0.25)
                if in_ < 1.0 and h < 0.115 and s > 0.1: return psx_lit(C["ironl"], n, 1, metal=True, p=p)
            if ao < 0.34: return psx_lit(C["irond"], n, 1, p=p)
            c = C["ironl"] if s > 0.46 else (C["iron"] if s > -0.18 else C["irond"].lerp(C["iron"], 0.25))
            if _nz.noise(p * 13 + _V((5, 2, 7))) + 0.3 * _nz.noise(p * 40) > 0.24: c = c.lerp(C["irond"], 0.5)   # scabs
            if e < 0.008 and s > 0.0: c = C["ironw"].lerp(c, 0.35)
            return psx_lit(c, n, max(ao, 0.66), metal=True, p=p)
        return ct_mat(f)
    IRON, HOLED = rusted(), rusted(True)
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
            ct_turned(hip, kn, [(a0, r0 - 0.016), (a0 + 0.004, r0), (a1 - 0.004, r1), (a1, r1 - 0.014)], PLATE, up, 18, toe, beak=0.10)
        ct_turned(kn, an, [(0.060, 0.058), (0.066, 0.076), (0.15, 0.088), (0.24, 0.074), (S - 0.085, 0.052), (S - 0.045, 0.058), (S - 0.012, 0.076), (S - 0.006, 0.058)], PLATE, lo, 18, toe, beak=0.34)
        d, sd, f = ct_frame(kn, an, toe); rim([kn + d * t + (sd * sn(q) + f * cs(q) * (1 + 0.34 * max(0.0, cs(q)) ** 5)) * r for t, r in ((0.066, 0.077),) for q in (2 * pi * i / 18 for i in range(18))], 0.009, lo, True, PLATE)
        kf = (toe + Z * 0.10).normalized(); c = kn + kf * 0.036   # the knee: a dish drawn to a point above and below
        ct_turned(c, c + kf, [(-0.045, 0.074), (0.0, 0.080), (0.026, 0.066), (0.050, 0.036), (0.070, 0.006)], PLATE, both, 16, Z, beak=0.25)
        tr = kf.cross(Z).normalized(); vv = tr.cross(kf); rim([c + (tr * sn(q) + vv * cs(q) * (1 + 0.25 * max(0.0, cs(q)) ** 5)) * 0.081 for q in (2 * pi * i / 16 for i in range(16))], 0.0085, both, True, PLATE)
        g = _V((an.x, an.y, 0)); tr = toe.cross(Z).normalized()   # the shoe: overlapping lames to a long thin point
        def sole(y, w, h, z0=0.0, n=11): return [g + toe * y + tr * (w * math.copysign(abs(cs(q)) ** 0.75, cs(q))) + Z * (z0 + h * max(0.0, sn(q)) ** 0.72 * (1 + 0.18 * max(0.0, sn(q)) ** 8)) for q in (pi * i / (n - 1) for i in range(n))]
        rows = [(-0.086, 0.028, 0.060), (-0.078, 0.044, 0.105), (-0.02, 0.053, 0.128), (0.035, 0.053, 0.118)]
        for y, w, h in ((0.037, 0.060, 0.106), (0.087, 0.062, 0.088), (0.137, 0.058, 0.068), (0.187, 0.046, 0.050)): rows += [(y, w - 0.008, h - 0.006), (y + 0.046, w, h - 0.004)]
        rows += [(0.250, 0.026, 0.032), (0.300, 0.012, 0.022, 0.004), (0.340, 0.003, 0.008, 0.014)]
        ct_loft([sole(*r) for r in rows], PLATE, lo, sharp=34)

    # ================ the arms, a hook at each elbow ================
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"; U, F = (el - sh).length, (wr - el).length; out_ = _V((x, 0.35, 0)); ub = f"{ua}+{la}"
        ct_turned(sh, el, [(-0.02, 0.056), (0.1, 0.060), (U, 0.048), (U + 0.02, 0.038)], MAIL, ua, 12)
        for a0, a1, r1 in ((0.115, 0.215, 0.066), (0.195, U - 0.040, 0.061)): ct_turned(sh, el, [(a0, r1 - 0.022), (a0 + 0.004, r1 - 0.007), (a1 - 0.004, r1), (a1, r1 - 0.014)], PLATE, ua, 14, out_)
        ct_turned(el, wr, [(-0.02, 0.044), (0.08, 0.052), (F, 0.038)], MAIL, la, 12)
        ct_turned(el, wr, [(0.040, 0.046), (0.046, 0.060), (0.12, 0.062), (F - 0.10, 0.047), (F - 0.055, 0.045), (F - 0.012, 0.062), (F - 0.006, 0.048)], PLATE, la, 16, out_, beak=0.24)
        d, sd, f = ct_frame(el, wr, out_); rim([wr - d * 0.010 + (sd * sn(q) + f * cs(q) * (1 + 0.24 * max(0.0, cs(q)) ** 5)) * 0.064 for q in (2 * pi * i / 14 for i in range(14))], 0.0085, la, True)
        o_ = ((el - sh).normalized() - d).normalized(); o_ = (o_ + X * x * 0.55).normalized(); c = el + o_ * 0.018
        ct_turned(c, c + o_, [(-0.035, 0.062), (0.0, 0.068), (0.026, 0.052), (0.042, 0.024)], PLATE, ub, 14, Z, beak=0.3)
        ct_tube([c - o_ * 0.012 - Z * 0.020, c + o_ * 0.055 + Z * 0.004, c + o_ * 0.110 + Z * 0.060, c + o_ * 0.120 + Z * 0.130], [0.062, 0.050, 0.030, 0.004], PLATE, ub, 9, 4, flat=0.8, worn=True, sharp=40)   # the hook: one piece with the elbow's plate, as broad as it at the root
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
        a = abs((q + pi) % (2 * pi) - pi); k = sstep((a - 0.16) / 0.12) * sstep((1.9 - a) / 0.3) * sstep((z - 1.235) / 0.03) * sstep((1.475 - z) / 0.03); w = (z + 0.085 * a - 1.252) / 0.092
        return k * (0.5 - 0.5 * cs(2 * pi * w))
    zs = [1.195, 1.205] + [1.22 + 0.0145 * i for i in range(19)] + [1.50, 1.53, 1.56, 1.59, 1.615]
    plain = CT_FN[PLATE]
    def breast(p, n, ao, e):   # (the ribs are for the light to find: only their hollows are darkened)
        q = math.atan2(p.x, -p.y); k = rib(q, p.z); in_ = 1.25 < p.z < 1.46 and 0.26 < abs(q) < 1.6
        return psx_lit(C["pew"].lerp(C["pewd"], 0.55), n, 1, p=p) if in_ and k < 0.16 else plain(p, n, ao, e)
    ct_loft([[skin(2 * pi * i / N, z, -0.020 if k == 0 else 0.004 + 0.018 * rib(2 * pi * i / N, z)) for i in range(N)] for k, z in enumerate(zs)], ct_mat(breast), "chest", sharp=36, worn=False)
    rim([skin(2 * pi * i / 24, 1.207, 0.006) for i in range(24)], 0.0105, "chest", True)
    for i, (z0, z1) in enumerate(((1.120, 1.205), (1.040, 1.132))):   # the waist
        ct_loft([[skin(2 * pi * k / 28, z, o, 0.018) for k in range(28)] for z, o in ((z1, -0.02), (z1 - 0.004, 0.0), (z0 + 0.004, 0.012), (z0, -0.006))], LOW, "chest:0.6+pelvis:0.4" if i < 1 else "pelvis", sharp=36)
    for a, z, r0, r1, b in ((1.560, 1.650, 0.124, 0.100, "chest"), (1.632, 1.700, 0.108, 0.090, "chest"), (1.684, 1.744, 0.097, 0.083, "chest:0.6+head:0.4"), (1.728, 1.792, 0.089, 0.078, "chest:0.3+head:0.7")):   # the high neck: lames, each drawn down to a point in front
        def lame(z_, r, dip): return [_V((sn(q) * r, 0.004 - 0.022 * (z_ - 1.56) / 0.23 - cs(q) * r * (1 + 0.16 * max(0.0, cs(q)) ** 6), z_ - dip * max(0.0, cs(q)) ** 5)) for q in (2 * pi * i / 24 for i in range(24))]
        ct_loft([lame(a, r0 - 0.012, 0.034), lame(a + 0.003, r0 + 0.004, 0.034), lame(a + 0.016, r0 + 0.002, 0.030), lame(z - 0.004, r1, 0.012), lame(z, r1 - 0.016, 0.010)], IRON, b, sharp=34)

    # ================ the shoulder plates: wing cases, sloping down over the arms ================
    module("Pauldrons")
    for s, x in (("L", 1), ("R", -1)):
        sh, el = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"]; ad = (el - sh).normalized(); up_ = -ad; o_ = (X * x - ad * ad.x * x).normalized(); fb = _V((0, -1, 0)); fb = (fb - ad * fb.dot(ad) - o_ * fb.dot(o_)).normalized(); c0 = sh - X * x * 0.020
        way = lambda f, t: (up_ * cs(f) + o_ * sn(f)) * cs(t) + fb * sn(t); ua = f"upperarm.{s}"
        for f0, bend, down, R, b in ((58, 0.34, 0.215, 0.104, f"{ua}:0.9+chest:0.1"), (-46, 0.62, 0.120, 0.124, f"{ua}:0.6+chest:0.4")):   # over the shoulder, then straight down the arm to a blunt point: the under one a lame longer
            def shell(u, v):
                q = 2 * u - 1; t = q * rad(80 - 14 * v); mid = 1 - abs(q) ** 1.4; k = min(1.0, v / bend); d = max(0.0, (v - bend) / (1 - bend))
                r = R + 0.012 * max(0.0, 1 - abs(q) * 4) + 0.016 * d; return c0 + way(rad(lerp(f0, 90, k)), t) * r + ad * d * down * (0.52 + 0.48 * mid)
            _, e, g = ct_sheet(shell, 14, 10 if f0 < 0 else 6, CASE, b, 0.010, inward=c0 + ad * 0.04, sharp=44)
            if f0 < 0: rim(e, 0.0110, b, True)
        ct_studs([(c0 + way(rad(8), rad(t)) * 0.135, way(rad(8), rad(t))) for t in (-52, 52)], GOLD, f"{ua}:0.6+chest:0.4", 0.019)

    # ================ the helm: a round iron head drawn out into a needle ================
    module("Helmet")
    def dome(a, el, o=0.0): return H((0.118 + o) * sn(a) * cs(el), (0.128 + o) * sn(el), (0.132 + o) * cs(a) * cs(el))   # a: round from the front; el: up
    ct_loft([[dome(2 * pi * i / 28, rad(el)) for i in range(28)] for el in (-68, -52, -36, -20, -4, 12, 28, 44, 60, 74, 84)], HOLED, "head", sharp=60, worn=False)
    ct_bead([dome(0, rad(el), 0.003) for el in range(-14, 90, 13)] + [dome(pi, rad(el), 0.012) for el in range(86, 20, -13)], 0.0105, IRON, "head", False, 5)   # a low comb from the needle's root over the crown
    def cap(u, v):   # the plate over the back of the skull, its edge drawn out behind to a small peak
        t = 2 * u - 1; k = max(0.0, 1 - abs(t) * 2.2) ** 1.5 * sstep((v - 0.35) / 0.65); a = pi + t * rad(82 - 8 * v)
        return dome(a, rad(lerp(80, 12 + 10 * (1 - abs(t)), v)), 0.007) - hf * 0.070 * k + hu * 0.004 * k
    _, e_, g_ = ct_sheet(cap, 16, 6, IRON, "head", 0.010, inward=O, sharp=44); rim([_V(q_) for q_ in g_[-1]], 0.0085, "head", m=IRON)
    def nape(u, v):   # under it the guard of the neck and jaw, straight down, turned out at its foot
        t = 2 * u - 1; a = pi + t * rad(92 - 22 * v); k = 1 - 0.13 * sn(v * pi) + 0.06 * sstep((v - 0.8) / 0.2)
        return H(0.119 * sn(a) * k, lerp(0.074, -0.128, v), 0.130 * cs(a) * k)
    _, e_, g_ = ct_sheet(nape, 18, 6, IRON, "head", 0.010, inward=O, sharp=44); rim(e_, 0.0080, "head", True, IRON)
    n0 = H(0, -0.034, 0.036); nd = (hf * 0.90 - hu * 0.34).normalized(); nu_ = X.cross(nd).normalized(); nu_ = nu_ if nu_.z > 0 else -nu_; LN = 0.670
    at = lambda t: n0 + nd * LN * t + nu_ * (0.030 * sn(pi * t))   # the needle: long, a little bowed
    def needle(p, n, ao, e):
        t = (p - n0).dot(nd) / LN; s = n.dot(PSX_LIGHT) + 0.12 * _nz.noise(_V((p.x * 30, p.y * 9, p.z * 30)))
        if t + 0.06 * _nz.noise(p * 40) > 0.80: return psx_lit(C["vit"] if s > -0.1 else C["vitd"], n, 1, True, p=p)
        return psx_lit(C["ironw"].lerp(C["ironl"], 0.72) if s > 0.56 else C["ironl"] if s > 0.10 else (C["iron"] if s > -0.35 else C["irond"]), n, 1, metal=True, p=p)
    ct_tube([at(t) for t in (0, 0.09, 0.17, 0.27, 0.42, 0.60, 0.80, 1.0)], [0.078, 0.074, 0.053, 0.041, 0.033, 0.027, 0.019, 0.002], ct_mat(needle), "head", 10, 3)
    wide = lambda t: lerp(0.041, 0.018, (t - 0.27) / 0.53)
    for t, q, L in ((0.30, 20, 0.070), (0.35, 200, 0.064), (0.46, -30, 0.064), (0.50, 165, 0.060), (0.61, 25, 0.058), (0.66, 205, 0.052), (0.76, -20, 0.048)):   # the barbs, leaning to the point
        o_ = nu_ * cs(rad(q)) + X * sn(rad(q)); c = at(t) + o_ * wide(t) * 0.6; ct_horn([c, c + o_ * L * 0.6 + nd * L * 0.12, c + o_ * L * 1.15 + nd * L * 0.42], 0.0135, None, "head", 5, 0, 2, tip=0.002, colour="pew")
    WIRE = ct_mat(lambda p, n, ao, e: psx_lit(C["pew"] if n.dot(PSX_LIGHT) > 0 else C["irond"], n, 1, p=p))
    for t0, t1, d, x in ((0.40, 0.58, 0.062, 0.012), (0.52, 0.80, 0.100, -0.012), (0.62, 0.74, 0.050, 0.010)):   # wire caught on it, in loops
        a, b = at(t0), at(t1); ct_tube([a, a.lerp(b, 0.22) - Z * d * 0.8 + X * x, a.lerp(b, 0.55) - Z * (d + 0.02) + X * x, a.lerp(b, 0.85) - Z * d * 0.6, b], [0.0058] * 5, WIRE, "head", 5, 3)
    c = at(0.52).lerp(at(0.80), 0.50) - Z * 0.108 - X * 0.012; ct_tube([c, c - Z * 0.050 + X * 0.004, c - Z * 0.085, c - Z * 0.105, c - Z * 0.122], [0.0058, 0.0055, 0.006, 0.0125, 0.003], WIRE, "head", 6, 2)   # an end of it, and what hangs there
    ct_tube([H(0.020, -0.105, 0.075), H(0.024, -0.150, 0.120), H(0.022, -0.200, 0.115), H(0.012, -0.235, 0.070)], [0.0135] * 4, STRAP, "head:0.6+chest:0.4", 7, 4)   # a hose from the jaw into the neck

    # ================ out of its back: a gnat's belly, full of blood ================
    module("Back")
    line = ct_line([(0, 0.060, 1.470), (0, 0.170, 1.440), (0, 0.262, 1.330), (0, 0.300, 1.180), (0, 0.290, 1.030), (0, 0.250, 0.915)], 7); R_ = [v.x for v in ct_line([(r_, 0, 0) for r_ in (0.092, 0.096, 0.112, 0.116, 0.080, 0.008)], 7)]; n_ = len(line)
    SEG = 5.0; seg = lambda i: i / (n_ - 1) * SEG   # five rings of a body: each swells, and is drawn in where it meets the next
    from mathutils.kdtree import KDTree
    near = KDTree(n_); [near.insert(q_, i) for i, q_ in enumerate(line)]; near.balance()
    def belly(p, n, ao, e):
        s = n.dot(PSX_LIGHT); i = near.find(p)[1]; up = n.dot(_V((0, 0.94, 0.34))); f = seg(i) + 0.10 * _nz.noise(p * 14)
        if (f % 1.0 < 0.10 or f % 1.0 > 0.93) and f > 0.5: return psx_lit(C["vitd"], n, 1, True, p=p)
        if s > 0.74 and up > 0.3: return psx_lit(C["vitl"], n, 1, True, p=p)
        return psx_lit(C["vit"] if s > -0.25 else C["vit"].lerp(C["vitd"], 0.6), n, 1, True, p=p)
    rings = []
    for i, q_ in enumerate(line):
        d = (line[min(i + 1, n_ - 1)] - line[max(i - 1, 0)]).normalized(); w = X; v_ = w.cross(d).normalized(); k = 1 - 0.13 * abs(cs(pi * seg(i))) ** 6
        rings.append([q_ + (w * cs(a) * 1.04 + v_ * sn(a)) * R_[i] * k for a in (2 * pi * j / 16 for j in range(16))])
    ct_loft(rings, ct_mat(belly), "chest", sharp=80, worn=False)
    for g0, g1, hw, m in ((0.05, 1.12, 112, PLATE), (1.02, 1.92, 50, PLATE), (2.02, 2.90, 38, PLATE), (3.02, 3.72, 28, PLATE)):   # shell over the top of it, each plate lapped on the next, narrower as they go down
        def shell(u, v):
            f = lerp(g0, g1 + 0.14 * (1 - (2 * u - 1) ** 2), v) / SEG * (n_ - 1); i = min(n_ - 2, int(f)); t = f - i; q_ = line[i].lerp(line[i + 1], t); d = (line[i + 1] - line[i]).normalized(); v_ = X.cross(d).normalized(); v_ = v_ if v_.y + v_.z > 0 else -v_
            a = (2 * u - 1) * rad(hw) * (1 - 0.22 * v * v); return q_ + (X * sn(a) * 1.04 + v_ * cs(a)) * (lerp(R_[i], R_[i + 1], t) + 0.004 + 0.012 * v)
        ct_sheet(shell, 12, 4, m, "chest", 0.009, inward=line[int((g0 + g1) / 2 / SEG * (n_ - 1))], sharp=50)

    # ================ the hips: a belt, long lamed petals over mail, the vellum ================
    module("Hip")
    hoop = lambda z, o, n=28: [skin(2 * pi * i / n, z, o, 0.012) for i in range(n)]
    ct_loft([hoop(1.052, 0.004), hoop(1.050, 0.018), hoop(1.012, 0.024), hoop(1.008, 0.006)], STRAP, "pelvis", sharp=40)
    p = skin(0, 1.030, 0.020, 0.012); ct_turned(p + Y * 0.010, p - Y, [(0, 0.044), (0.014, 0.041), (0.020, 0.026), (0.034, 0.018), (0.040, 0.004)], GOLD, "pelvis", 10, Z)
    def flare(q, z, o): b = skin(q, 1.025, 0.0, 0.0); k = (1.025 - z); d = _V((b.x, b.y, 0)).normalized(); return _V((b.x, b.y, z)) + d * (o + k * 0.17)
    for x, s in ((1, "L"), (-1, "R")):
        for a0, a1, z1, b in ((24, 74, 0.700, f"pelvis+upperleg.{s}"), (70, 122, 0.640, f"pelvis:0.6+upperleg.{s}:0.4"), (118, 162, 0.715, "pelvis")):
            n = 3; L = (1.026 - z1) / n; o1 = 0.012 if a0 != 70 else 0.026
            for j in reversed(range(n)):
                z_a, z_b = 1.030 - L * j, 1.030 - L * (j + 1) - 0.022; am, hw = (a0 + a1) / 2, (a1 - a0) / 2 * (1.0, 1.02, 0.90)[j]
                def lame(u, v): t = 2 * u - 1; w = hw * (1 - (0.10 * v)); z = lerp(z_a, z_b, v) - (0.012 if j < n - 1 else 0.034) * v * (1 - abs(t)) ** 1.0 + 0.0; return flare(rad((am + t * w) * x), z, o1 + 0.011 * v + 0.012 * max(0.0, 1 - abs(t) * 3) + 0.003 * (n - j))
                _, e, g = ct_sheet(lame, 6, 2, PLATE, b, 0.009, inward=(0, 0, 0.85), sharp=34)
                rim([_V(q_) for q_ in g[-1]], 0.0088, b, m=PLATE)
    module("Robe")
    def skirt(u, v): q = (u * 2 - 1) * pi; z1 = 0.755 + 0.018 * (int(u * 40 + 0.5) % 2); z = lerp(1.030, z1, v); return flare(q, z, -0.012 - 0.030 * v)
    ct_sheet(skirt, 40, 4, MAIL, None, 0.010, inward=(0, 0, 0.9), sharp=60, worn=False)
    def vellum(p, n, ao, e):   # creased, and soaked from the hem up in long runs
        s = n.dot(PSX_LIGHT); low = sstep((0.62 - p.z) / 0.16) + 0.55 * _nz.noise(_V((p.x * 26, 2, p.z * 5)))
        if low > 0.42: return psx_lit(C["gore"], n, 1, p=p)
        if abs(_nz.noise(_V((p.x * 22, 7, p.z * 3)))) < 0.05: return psx_lit(C["veld"].lerp(C["vel"], 0.5), n, 1, p=p)
        return psx_lit(C["vell"] if s > 0.3 else (C["vel"] if s > -0.45 else C["veld"]), n, max(ao, 0.7), p=p)
    def strip(u, v):
        t = 2 * u - 1; w = 0.066 + 0.030 * v; z = lerp(1.015, 0.430, v) - (0.040 * abs(_nz.noise(_V((u * 4.4, 2, 3)))) if v > 0.99 else 0); b = flare(0, max(z, 0.60), 0.026 + 0.004 * cs(t * pi)); return _V((t * w, b.y - 0.012 * sn(v * 5) * v, z))
    ct_sheet(strip, 8, 14, ct_mat(vellum), None, 0.010, inward=(0, 0, 0.8), sharp=60)

    # ================ the seat colour: a ruff, and the cloak cut as two folded wings, eaten through ================
    module("Body")
    def ruff(u, v): q = u * 2 * pi; k = 0.5 + 0.5 * cs(q * 9); r = lerp(0.098, 0.196, v); return _V((sn(q) * r * 1.08, 0.012 - cs(q) * r * 0.94, 1.632 - 0.092 * v ** 1.5 + 0.020 * k * v - (0.026 * abs(_nz.noise(_V((sn(q) * 4, cs(q) * 4, 1)))) if v > 0.9 else 0)))
    ct_sheet(ruff, 36, 4, "accentcloth", "chest", 0.010, inward=(0, 0, 1.2), sharp=70)
    for x in (1, -1):
        def hem(u):   # how far down each strip of it hangs: three torn points, the longest without
            k = abs(((u * 3.0 + 0.10 * x) % 1.0) - 0.5) * 2; return 0.70 + 0.34 * sstep(u / 0.75) - 0.30 * k ** 1.15 - 0.07 * abs(((u * 10.5 + 0.3 * x) % 1.0) - 0.5) * 2 - 0.05 * _nz.noise(_V((u * 7, x * 3, 1)))
        def wing(u, v):   # a wing folded down its back: narrow at the shoulder, spread below, parted from the other for the belly; u: from the spine out, v: down
            d = v * hem(u); a = lerp(-0.02, 0.40, u ** 0.9) - 0.05 * sstep((d - 0.75) / 0.3); L = 1.20 * d; b = lerp(0.034, 0.200, u)
            fold = cs(u * 3.0 * 2 * pi + 0.9 * x + 0.8 * d); deep = 0.010 + 0.040 * sstep(d / 0.6)
            q = b + sn(a) * L + 0.030 * sstep((d - 0.1) / 0.5) + 0.012 * sn(d * 6 + x) * d
            y = 0.135 - 0.075 * u ** 2 * (1 - 0.75 * d) + 0.150 * sstep(d / 0.8) + 0.055 * d * d + deep * fold - 0.10 * u ** 3 * sstep((d - 0.2) / 0.6)
            return _V((q * x, y, 1.612 - cs(a) * L + 0.012 * (1 - v) * cs(u * 6 * pi)))
        ct_sheet(wing, 30, 18, "accentcloth", None, 0.010, inward=(0, 0, 1.0), sharp=70, worn=False)
        for u0 in (1.0, 0.655 - 0.030 * x, 0.325 - 0.030 * x): rim([_V(wing(u0, v / 14)) + Y * (0.0 if u0 == 1.0 else 0.008) for v in range(15 if u0 == 1.0 else 14)], 0.0125 if u0 == 1.0 else 0.0095, None, m="accentcloth")   # its veins

COURT["plague-knight"] = plague_knight; RAGDOLL.add("plague-knight")
