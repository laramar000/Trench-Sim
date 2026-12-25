# The Court's Hell Knight, run by figures_court_units.py with figures_court.py's names at hand.


def hk_plate(border="gold", etch=True, wear=1.0):
    # blackened steel, hammered and scarred: bright worn edges, a thin border and a groove inside it, old blood dried in every recess
    def f(p, n, ao, e):
        C = CT_C; s = n.dot(PSX_LIGHT) + 0.12 * _nz.noise(p * 22); w = _nz.noise(p * 30)
        if e < (0.0024 + 0.0024 * w) * wear: return psx_lit(C["bare"] if s > 0.0 else C["bared"], n, ao, metal=True, p=p)
        if border and e < 0.0088 and _nz.noise(p * 12 + _V((9, 3, 3))) < 0.34: return psx_lit(C[border + "l"] if s > 0.5 and w > -0.2 else (C[border] if s > -0.3 and w > -0.5 else C[border + "d"]), n, ao, metal=True, p=p)
        if border and e < 0.0112: return C["ink"]
        if etch and 0.0195 < e < 0.0222: return psx_lit(C["irond"], n, ao, p=p)
        gore = _nz.noise(p * 7.5 + _V((4, 8, 1))) + 0.45 * _nz.noise(_V((p.x * 42, p.y * 42, p.z * 9)))
        if gore > 0.52 - 0.80 * max(0.0, 0.85 - ao): return psx_lit(C["blood"] if _nz.noise(p * 60) > -0.1 else C["bloodd"], n, max(ao, 0.55), p=p)
        if e < 0.034 and _nz.noise(p * 70 + _V((3, 1, 7))) > 0.40 + e * 7: return psx_lit(C["bared"], n, ao, metal=True, p=p)     # chips by the edge
        if abs(_nz.noise(_V((p.x * 11 + p.z * 34, p.y * 11, p.z * 8)))) < 0.011 and _nz.noise(p * 6) > 0.05: return psx_lit(C["bared"], n, ao, metal=True, p=p)   # sword cuts
        run = _nz.noise(_V((p.x * 36, p.y * 36, p.z * 3.0))) + 0.3 * _nz.noise(p * 95)
        if run > 0.46 and _nz.noise(p * 4.3) > -0.05: return psx_lit(C["rust"] if run > 0.60 else C["rustd"], n, ao, p=p)
        c = C["ironl"] if s > 0.66 else (C["iron"] if s > -0.2 else C["irond"])
        c = c.lerp(C["irond"], 0.75 * max(0.0, min(1.0, 1.7 * (_nz.noise(p * 8) + 0.5 * _nz.noise(p * 27)))))                      # hammer marks
        low = max(0.0, (0.34 - p.z) / 0.34)
        if low > 0 and _nz.noise(p * 11) + 0.4 * _nz.noise(p * 40) > 0.62 - 0.5 * low: c = c.lerp(C["mud"], 0.7)
        return psx_lit(c, n, 1.0 if ao > 0.5 else 0.72, metal=True, p=p)
    return f


def hk_mail(size=0.021):
    # rings in rows, every other row turned half a ring; blood low down
    def f(p, n, ao, e):
        C = CT_C; side = abs(n.x) > abs(n.y); a = (p.y if side else p.x) / size; b = p.z / (size * 0.72); row = math.floor(b)
        x = (a + 0.5 * (row % 2)) % 1.0 - 0.5; y = b - row - 0.5; r = math.hypot(x, y * 0.72 + 0.10)
        if not 0.24 < r < 0.49: return C["ink"]
        s = n.dot(PSX_LIGHT); c = C["bare"] if y > 0.18 and s > -0.1 else (C["ironl"] if y > -0.15 else C["iron"])
        if _nz.noise(p * 6 + _V((1, 6, 2))) > 0.12: c = c.lerp(C["rust"] if _nz.noise(p * 14) > 0 else C["blood"], 0.55)
        return psx_lit(c, n, max(ao, 0.55), metal=True, p=p)
    return f


def hk_link(p, n, ao, e):
    C = CT_C; s = n.dot(PSX_LIGHT); g = _nz.noise(p * 19) + 0.4 * _nz.noise(p * 70)
    if g > 0.30: return psx_lit(C["rust"], n, ao, p=p)
    if g < -0.42: return psx_lit(C["blood"], n, ao, p=p)
    return psx_lit(C["bared"] if s > 0.35 else (C["ironl"] if s > -0.2 else C["iron"]), n, ao, metal=True, p=p)


def hk_chain(line, r, m, bone=None, step=0.078, turn=0):   # long forged links, every other turned; one that names no bone hangs as cloth does (a link is under 25 points: cloth.ts)
    at = [line[0]]
    for q in line[1:]:
        while (q - at[-1]).length >= step: at.append(at[-1] + (q - at[-1]).normalized() * step)
    vs, fs, K = [], [], 6
    for i, (a, b) in enumerate(zip(at, at[1:])):
        d = (b - a).normalized(); u = d.cross(_V((0, 1, 0))).normalized(); w = d.cross(u); t = 0.35 + (i + turn) % 2 * math.pi / 2; side = u * math.cos(t) + w * math.sin(t); other = d.cross(side); c = (a + b) / 2; k = len(vs)
        for j in range(K):
            q = 2 * math.pi * j / K; o = d * math.cos(q) * step * 0.68 + side * math.copysign(abs(math.sin(q)) ** 0.7, math.sin(q)) * r * 1.95; out = (d * math.cos(q) + side * math.sin(q)).normalized()
            vs += [c + o + (out * math.cos(h) + other * math.sin(h)) * r * 0.78 for h in (0.5, 2.594, 4.689)]
        fs += [(k + j * 3 + h, k + j * 3 + (h + 1) % 3, k + ((j + 1) % K) * 3 + (h + 1) % 3, k + ((j + 1) % K) * 3 + h) for j in range(K) for h in range(3)]
    ct_solid(vs, fs, m, bone, 80, worn=False); return at


def hell_knight():
    # Hell Knight (40 mm). Redesigned 2026-12-25 from the owner's references (cues only): a tall, narrow-waisted knight in full
    # fluted plate, blood dried in its joints; a great helm with one long burning slit under a crescent of two upswept horns; a cloak
    # that is a curtain of hanging chains over a torn lining in the seat colour, under a collar of fur; a mail skirt that comes to a
    # long point before; pointed iron shoes; a gaoler's open shackles at its belt.
    ct_begin(iron="35363c", irond="1b1b20", ironl="565860", bare="a6a6a6", bared="6e6c6a", rust="5a3222", rustd="38201a", gold="6b4c2a", goldd="352416", goldl="a37c4c", blood="5c1410", bloodd="33090a",
             hide="3a302a", hided="1a1412", hidel="6a5a4c", horn="3a302a", hornd="171211", hornl="9a8a70")
    global TEX_CAP; TEX_CAP = {"Body": 1536, "Chest": 1664, "Robe": 1024}   # (links are too small to show more)
    J = ct_joints((0.262, 0.005, 1.695), (0.360, 0.060, 1.378), (0.405, -0.095, 1.115), (0.105, 0.0, 1.10), (0.165, -0.075, 0.605), (0.200, -0.045, 0.11), (0, 0.0, 1.80), (0, -0.02, 2.15),
                  right={"lowerleg01": (-0.160, -0.020, 0.605), "foot": (-0.205, 0.085, 0.11)})
    IRON, PLAIN, GOLD, STRAP, DARK, MAIL, LINK, FUR = ct_mat(hk_plate()), ct_mat(hk_plate(None, etch=False, wear=0.55)), ct_mat(ct_metal()), ct_mat(ct_strap), ct_mat(ct_dark), ct_mat(hk_mail()), ct_mat(hk_link), ct_mat(ct_fur())
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        # ---- the leg ----
        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; toe = _V((0.30 * x, -1, 0)).normalized(); up, lo = f"upperleg.{s}", f"lowerleg.{s}"
        T, S = (kn - hip).length, (an - kn).length
        ct_turned(hip, kn, [(-0.03, 0.08), (0.08, 0.098), (T - 0.08, 0.070), (T + 0.02, 0.062)], MAIL, up, 14, toe)
        ct_turned(hip, kn, [(0.10, 0.088), (0.115, 0.107), (0.22, 0.103), (0.33, 0.088), (T - 0.095, 0.082), (T - 0.088, 0.070)], IRON, up, 18, toe, beak=0.16)
        ct_turned(kn, an, [(-0.02, 0.060), (0.1, 0.072), (S * 0.8, 0.048), (S, 0.05)], MAIL, lo, 12, toe)
        ct_turned(kn, an, [(0.075, 0.062), (0.080, 0.078), (0.15, 0.089), (0.22, 0.086), (0.34, 0.064), (S - 0.075, 0.056), (S - 0.045, 0.064), (S - 0.015, 0.079), (S - 0.010, 0.062)], IRON, lo, 18, toe, beak=0.30)
        d, sd, f = ct_frame(hip, kn, toe)
        for a_, r_, w_ in ((T - 0.115, 0.089, 0.052), (T - 0.075, 0.093, 0.050)):   # two lames over the knee, and two below it
            ct_turned(hip, kn, [(a_, r_ - 0.018), (a_ + 0.003, r_), (a_ + w_ - 0.004, r_ + 0.007), (a_ + w_, r_ - 0.010)], PLAIN, f"{up}+{lo}", 20, toe, beak=0.22)
        for a_, r_, w_ in ((0.075, 0.086, 0.045), (0.038, 0.090, 0.048)):
            ct_turned(kn, an, [(a_, r_ - 0.018), (a_ + 0.003, r_), (a_ + w_ - 0.004, r_ + 0.006), (a_ + w_, r_ - 0.010)], PLAIN, f"{up}+{lo}", 20, toe, beak=0.24)
        kf = (toe + _V((0, 0, 0.10))).normalized(); c = kn + kf * 0.042   # the knee: a keeled dish drawn to a point above and below, a fan at its outer side
        ct_turned(c, c + kf, [(-0.045, 0.080), (0.0, 0.085), (0.026, 0.070), (0.048, 0.040), (0.058, 0.012)], IRON, f"{up}+{lo}", 18, Z3, beak=0.55)
        def fan(u, v, kn=kn, x=x, d=d, sd=sd, f=f):
            q = (u * 2 - 1) * 0.72 + x * 1.35; o = sd * math.sin(q) + f * math.cos(q); h = 0.035 + 0.055 * math.sin(math.pi * u) ** 0.8
            return kn + o * (0.088 + 0.040 * math.sin(math.pi * u) + 0.006 * math.cos(v * 6 * math.pi)) + d * ((v * 2 - 1) * h)
        ct_sheet(fan, 10, 12, IRON, f"{up}+{lo}", thick=0.009, inward=kn)
        g = _V((an.x, an.y, 0)); tr = toe.cross(Z3).normalized()          # the iron shoe: narrow overlapping lames drawn out to a long point, a little upturned
        def sole(y, w, h, z0=0.0, n=13): return [g + toe * y + tr * (w * math.copysign(abs(math.cos(q)) ** 0.75, math.cos(q))) + Z3 * (z0 + h * max(0.0, math.sin(q)) ** 0.72 * (1 + 0.16 * max(0.0, math.sin(q)) ** 8)) for q in (math.pi * i / (n - 1) for i in range(n))]
        rows = [(-0.088, 0.030, 0.060), (-0.080, 0.045, 0.105), (-0.03, 0.055, 0.128), (0.035, 0.055, 0.120)]
        for y, w, h in ((0.037, 0.058, 0.104), (0.077, 0.061, 0.088), (0.117, 0.061, 0.072), (0.157, 0.056, 0.057), (0.197, 0.046, 0.044)): rows += [(y, w - 0.006, h - 0.004), (y + 0.036, w, h - 0.006)]
        rows += [(0.236, 0.036, 0.033), (0.285, 0.018, 0.026, 0.004), (0.325, 0.004, 0.010, 0.014)]
        ct_loft([sole(*r) for r in rows], PLAIN, lo, sharp=34)
        # ---- the arm ----
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"
        U, F = (el - sh).length, (wr - el).length
        ct_turned(sh, el, [(-0.02, 0.062), (0.1, 0.066), (U, 0.052), (U + 0.02, 0.04)], MAIL, ua, 12)
        ct_turned(sh, el, [(0.13, 0.060), (0.135, 0.073), (0.21, 0.071), (U - 0.075, 0.064), (U - 0.07, 0.052)], IRON, ua, 18)
        ct_turned(el, wr, [(-0.02, 0.046), (0.08, 0.058), (F, 0.040)], MAIL, la, 12)
        out_ = _V((x, 0.3, 0)); d, sd, f = ct_frame(el, wr, out_)
        ct_turned(el, wr, [(0.045, 0.055), (0.05, 0.070), (0.12, 0.071), (F - 0.115, 0.052), (F - 0.11, 0.045)], IRON, la, 20, out_, beak=0.18)
        ct_turned(el, wr, [(F - 0.150, 0.066), (F - 0.146, 0.079), (F - 0.09, 0.060), (F - 0.035, 0.050), (F + 0.005, 0.056), (F + 0.009, 0.044)], IRON, la, 20, out_, beak=0.30)   # the gauntlet's flared cuff
        for a_ in (0.045, 0.012): ct_turned(el, wr, [(a_, 0.058), (a_ + 0.003, 0.072), (a_ + 0.034, 0.075), (a_ + 0.038, 0.060)], PLAIN, f"{ua}+{la}", 18, out_)
        ct_turned(sh, el, [(U - 0.075, 0.056), (U - 0.072, 0.069), (U - 0.038, 0.073), (U - 0.034, 0.058)], PLAIN, f"{ua}+{la}", 18)
        o_ = ((el - sh).normalized() - d).normalized(); c = el + o_ * 0.022     # the elbow: a cone, and a wing round the crook's outer side
        ct_turned(c, c + o_, [(-0.035, 0.066), (0.0, 0.070), (0.028, 0.052), (0.052, 0.022), (0.060, 0.006)], IRON, f"{ua}+{la}", 16, Z3, beak=0.3)
        side = _V((x, 0, 0)); side = (side - o_ * side.dot(o_)).normalized(); v_ = o_.cross(side)
        ct_sheet(lambda u, v: el + (side * math.cos((u * 2 - 1) * 0.95) + v_ * math.sin((u * 2 - 1) * 0.95)) * (0.070 + 0.022 * math.sin(math.pi * u) + 0.004 * math.cos(v * 4 * math.pi)) + o_ * ((v * 2 - 1) * (0.018 + 0.052 * math.sin(math.pi * u)) + 0.010), 10, 8, IRON, f"{ua}+{la}", thick=0.008, inward=el)
        ct_fist(s, PLAIN, la, 1.14)
        n_ = (side * 1.0).normalized(); ct_studs([(wr + d * (0.094 * 1.0) + sd * ((i - 1.5) * 0.026) + n_ * 0.030, n_ + d * 0.5) for i in range(4)], PLAIN, la, 0.012)   # knuckles
    # ---- the trunk ----
    module("Chest")
    ct_loft([ct_hoop(1.02, 0.13, 0.10, 0.11), ct_hoop(1.12, 0.145, 0.105, 0.115), ct_hoop(1.25, 0.138, 0.102, 0.105), ct_hoop(1.36, 0.165, 0.12, 0.12)], MAIL, "pelvis+chest")
    def H(z, rx, yf, yb, k=0.0): return ct_hoop(z, rx, yf, yb, n=40, sq=0.90, ridge=k)
    ct_loft([H(1.268, 0.140, 0.105, 0.105, 0.01), H(1.262, 0.163, 0.130, 0.122, 0.020), H(1.325, 0.172, 0.146, 0.128, 0.026), H(1.42, 0.204, 0.176, 0.142, 0.030), H(1.52, 0.229, 0.192, 0.154, 0.030), H(1.61, 0.232, 0.178, 0.158, 0.022),
             H(1.69, 0.196, 0.140, 0.146, 0.010), H(1.75, 0.140, 0.108, 0.118), H(1.765, 0.105, 0.09, 0.10)], IRON, "chest", sharp=46)
    def body_r(z):   # the breast's own size at a height
        t = ((1.262, 0.163, 0.130, 0.020), (1.325, 0.172, 0.146, 0.026), (1.42, 0.204, 0.176, 0.030), (1.52, 0.229, 0.192, 0.030), (1.61, 0.232, 0.178, 0.022))
        for a, b in zip(t, t[1:]):
            if z <= b[0]: k = max(0.0, (z - a[0]) / (b[0] - a[0])); return [a[i] + (b[i] - a[i]) * k for i in (1, 2, 3)]
        return list(t[-1][1:])
    def plackart(u, v):   # a second plate over the belly, fluted like a shell, coming to a point on the breast
        q = (u * 2 - 1) * 1.36; a = abs(q); z = 1.258 + (0.265 * (1 - (a / 1.36) ** 0.8) + 0.045) * v; rx, yf, k = body_r(z); r = 1 + (0.026 + 0.050 * abs(math.sin(a * 10.4)) ** 0.7 * min(1.0, v * 4) * min(1.0, (1 - v) * 4 + 0.10)) * (1 if a < 1.3 else 0.5)
        return (rx * r * math.copysign(abs(math.sin(q)) ** 0.90, q), -(yf * r * abs(math.cos(q)) ** 0.90 + k * max(0.0, math.cos(q)) ** 14), z)
    ct_sheet(plackart, 72, 8, IRON, "chest", thick=0.007, inward=(0, 0, 1.35), sharp=30)
    ct_loft([H(1.70, 0.118, 0.110, 0.115), H(1.745, 0.118, 0.122, 0.112, 0.01), H(1.80, 0.104, 0.118, 0.098, 0.012), H(1.835, 0.114, 0.130, 0.106, 0.014), H(1.840, 0.104, 0.120, 0.098, 0.012), H(1.78, 0.085, 0.090, 0.080)], IRON, "chest", caps=(False, False))   # the gorget
    ct_loft([ct_hoop(1.72, 0.088, 0.085, 0.085), ct_hoop(1.90, 0.080, 0.078, 0.078)], DARK, "chest")
    for z, w, h in ((1.268, 0.152, 0.052), (1.222, 0.160, 0.055), (1.172, 0.175, 0.060)):   # the fauld's lames, out from the narrow waist
        ct_loft([H(z, w - 0.012, w * 0.76, w * 0.74, 0.008), H(z - 0.003, w, w * 0.82, w * 0.79, 0.014), H(z - h, w + 0.016, w * 0.90, w * 0.86, 0.016), H(z - h - 0.004, w + 0.004, w * 0.84, w * 0.80, 0.012)], IRON, "pelvis+chest" if z > 1.2 else "pelvis", caps=(False, False))
    # two pointed tassets a side, on straps over the thigh, one lapping the other
    for s, x in (("L", 1), ("R", -1)):
        for a0, a1, z0, z1, r0 in ((60, 128, 1.112, 0.860, 0.196), (17, 76, 1.118, 0.775, 0.214)):
            for j in range(3):   # of three lames, the lower over the upper
                def P(u, v, a0=a0, a1=a1, z0=z0, z1=z1, r0=r0, x=x, j=j):
                    t = (j + v * (1.16 if j < 2 else 1.0)) / 3; w = 1 - 0.05 * j; q = math.radians(a0 + (a1 - a0) * (0.5 + (u - 0.5) * w)); m_ = 1 - abs(2 * u - 1)
                    r = r0 + 0.050 * math.sin(t * 1.35) + 0.020 * m_ ** 2 + 0.0065 * j + 0.004 * v; edge = z1 + 0.095 * (1 - m_) ** 1.2
                    return (x * r * math.sin(q), -(r - 0.030) * math.cos(q) + 0.004, z0 + (edge - z0) * t)
                _, _, g_ = ct_sheet(P, 12, 3, IRON, f"pelvis+upperleg.{s}", thick=0.008, inward=(0, 0, 0.95), sharp=44)
                if j == 0: gr = g_
                else: ct_studs([(g_[1][i] + (g_[1][i] - _V((0, 0, g_[1][i].z))).normalized() * 0.008, g_[1][i] - _V((0, 0, g_[1][i].z))) for i in (1, 11)], GOLD, f"pelvis+upperleg.{s}", 0.007)
            for i in (3, 9):   # the straps they hang by
                p_ = gr[0][i]; o = _V((p_.x, p_.y, 0)).normalized(); t_ = o.cross(Z3); ct_block(p_ + o * 0.010 + Z3 * 0.002, (0.026, 0.014, 0.075), STRAP, "pelvis", (t_, o, Z3), 0.004); ct_studs([(p_ + o * 0.018 - Z3 * 0.022, o), (p_ + o * 0.018 + Z3 * 0.020, o)], GOLD, "pelvis", 0.008)
    # the belt, slung low before: iron plaques, a ring for a clasp, and what a gaoler carries
    bl = [_V((0.196 * math.sin(q), -0.170 * math.cos(q) - 0.010, 1.128 - 0.020 * math.cos(q))) for q in (2 * math.pi * i / 36 for i in range(36))]
    ct_bead(bl, 0.013, STRAP, "pelvis", sides=6)
    for i in range(36):
        if i % 3 == 0 and i: q = 2 * math.pi * i / 36; o = _V((math.sin(q), -math.cos(q), 0)); ct_block(bl[i] + o * 0.010, (0.036, 0.012, 0.040), GOLD, "pelvis", (o.cross(Z3), o, Z3), 0.005)
    b = bl[0] + _V((0, -0.010, 0)); hk_ring = lambda c, r, t, m, ax, bone: ct_bead([c + (ax[0] * math.cos(q) + ax[1] * math.sin(q)) * r for q in (2 * math.pi * i / 14 for i in range(14))], t, m, bone, sides=6)
    hk_ring(b, 0.040, 0.0095, GOLD, (_V((1, 0, 0)), Z3), "pelvis"); ct_studs([(b + _V((x * 0.055, -0.004, 0)), _V((0, -1, 0))) for x in (-1, 1)], GOLD, "pelvis", 0.014)
    def on_front(x, z): return _V((x, -0.200 - 0.075 * max(0.0, (1.12 - z) / 0.3), z))
    for x, z1 in ((0.052, 0.945), (-0.058, 0.985)):   # two short chains, an open shackle on each
        at = hk_chain(ct_line([_V((x * 0.9, -0.194, 1.105)), on_front(x * 1.15, (1.1 + z1) / 2) - _V((0, 0.018, 0)), on_front(x * 1.25, z1) - _V((0, 0.024, 0))], 8), 0.0062, GOLD, "pelvis", 0.034)
        c = at[-1] - Z3 * 0.034; ct_bead([c + _V((math.sin(q) * 0.034, 0, math.cos(q) * 0.034)) for q in (math.radians(-140 + 280 * i / 12) for i in range(13))], 0.0085, PLAIN, "pelvis", closed=False, sides=6)
    # ---- the shoulders: lames under a broad cap; the left has a guard standing up beside the neck ----
    module("Pauldrons")
    for s, x in (("L", 1), ("R", -1)):
        c = J[f"upperarm01.{s}"] + _V((0.012 * x, 0, -0.006)); bone = f"chest+upperarm.{s}"; big = 1.10 if s == "L" else 1.0
        def lame(R, a0, a1, w, drop, flare, c=c, x=x):
            def P(u, v):
                a = math.radians(a0 + (a1 - a0) * v); y = (u * 2 - 1) * math.radians(w * (0.80 + 0.20 * math.sin(math.pi * min(1.0, 0.25 + v))))
                pk = 0.014 * (1 - abs(2 * u - 1)) ** 2 * v; r = R * (1 + flare * max(0.0, v - 0.6) ** 1.4) + pk
                return c + _V((x * math.sin(a) * math.cos(y) * r, math.sin(y) * R * 1.08, math.cos(a) * math.cos(y) * r - drop))
            return ct_sheet(P, 16, 6, IRON, bone, thick=0.009, inward=c)
        el = J[f"lowerarm01.{s}"]; d, sd, f = ct_frame(c, el, _V((x, 0.0, 0)))
        for t0, t1, r0, a_ in ((0.115, 0.180, 0.083, 80), (0.068, 0.138, 0.096, 88), (0.012, 0.094, 0.110, 94)):   # three lames down the arm, open to the body, each coming to a low point
            def P(u, v, t0=t0, t1=t1, r0=r0, a_=a_, d=d, sd=sd, f=f):
                q = math.radians((u * 2 - 1) * a_); m_ = 1 - abs(2 * u - 1); r = r0 + 0.010 * v + 0.005 * m_
                return c + (f * math.cos(q) + sd * math.sin(q)) * r + d * (t0 + (t1 - t0) * v + 0.020 * v * m_)
            ct_sheet(P, 14, 3, IRON, bone, thick=0.008, inward=c + d * t0)
        _, _, g = lame(0.128 * big, -48, 88, 82, 0.0, 0.34)
        ct_studs([(g[5][i] + (g[5][i] - c).normalized() * 0.008, g[5][i] - c) for i in range(1, 16, 2)], GOLD, bone, 0.0075)
        # a round guard over the armpit
        o = _V((-0.35 * x, -1, 0.15)).normalized(); q = c + _V((-0.050 * x, -0.142, -0.080)); ct_turned(q, q + o, [(-0.012, 0.040), (-0.002, 0.052), (0.006, 0.052), (0.007, 0.042), (0.004, 0.036), (0.010, 0.022), (0.012, 0.004)], IRON, bone, 18, Z3)
        if s == "L":   # the upright guard
            ct_sheet(lambda u, v: g[1][int(u * 16 + 0.001)] + _V((0.030 * v - 0.012 * v * v, 0, (0.125 * v) * (0.35 + 0.65 * math.sin(math.pi * (0.12 + 0.76 * u)) ** 0.7))), 16, 4, IRON, bone, thick=0.009, inward=c + _V((0.2, 0, 0)))
        else:
            for t in (4, 8, 12): q = g[3][t]; n_ = (q - c).normalized(); ct_horn([q - n_ * 0.008, q + n_ * 0.030 + Z3 * 0.006, q + n_ * 0.052 + Z3 * 0.030], 0.017 if t == 8 else 0.013, PLAIN, bone, 6, 3, 3)
    # ---- the helm ----
    module("Helmet")
    hc = _V((0, -0.022, 0)); n_ = 32; ES = 2.005
    def hring(z, r, beak, slit=0.0, drop=0.0):
        pts = []
        for i in range(n_):
            q = 2 * math.pi * i / n_; a = math.degrees(math.atan2(math.sin(q), math.cos(q))); cq = max(0.0, math.cos(q)); r_ = r - slit * (1 if 6 < abs(a) < 62 else 0)
            pts.append(hc + _V((r_ * math.sin(q), -r_ * 1.10 * math.cos(q) - beak * cq ** 7, z - drop * cq ** 4 + 0.010 * (abs(a) / 90 if 1.96 < z < 2.06 else 0))))
        return pts
    def helm(p, n, ao, e, base=hk_plate(), C=CT_C):
        q = p - hc; a = math.degrees(math.atan2(q.x, -q.y)); az = abs(a); zz = p.z - 0.010 * az / 90
        if abs(zz - ES) < 0.0095 and 5 < az < 63: return (*(C["emberl"] if abs(zz - ES) < 0.0042 and az < 50 else C["ember"]), 1.0) if az < 58 else C["soot"]
        if az < 60 and 1.845 < p.z < 1.955 and q.y < 0:   # breathing holes: slots fanning down from the ridge
            k = (p.z - 1.845 + az * 0.0007) / 0.022; i = math.floor(k); y = (k - i - 0.5) * 0.022
            if 11 < az < 40 - 3 * abs(i - 2) and abs(y) < 0.0042 and 0 <= i <= 4: return C["soot"]
            if 9 < az < 42 - 3 * abs(i - 2) and abs(y) < 0.0066 and 0 <= i <= 4 and y < 0: return psx_lit(C["bared"], n, ao, metal=True, p=p)
        return base(p, n, ao, e)
    ct_loft([hring(1.800, 0.092, 0.020, 0, 0.055), hring(1.798, 0.104, 0.030, 0, 0.060), hring(1.86, 0.111, 0.046, 0, 0.030), hring(1.93, 0.115, 0.050, 0, 0.008), hring(1.965, 0.117, 0.046), hring(1.967, 0.125, 0.048), hring(ES - 0.012, 0.126, 0.046), hring(ES - 0.010, 0.126, 0.045, 0.014),
             hring(ES + 0.010, 0.126, 0.044, 0.014), hring(ES + 0.012, 0.126, 0.044), hring(2.047, 0.125, 0.038), hring(2.050, 0.116, 0.034), hring(2.09, 0.111, 0.022), hring(2.125, 0.104, 0.014), hring(2.140, 0.082, 0.006), hring(2.150, 0.040, 0)], ct_mat(helm), None, sharp=40)
    ct_bead([hc + _V((0, -r * 1.10 - k - 0.001, z)) for z, r, k in ((1.755, 0.104, 0.024), (1.835, 0.111, 0.044), (1.925, 0.115, 0.051), (1.99, 0.127, 0.050), (2.052, 0.124, 0.038), (2.092, 0.111, 0.023), (2.129, 0.101, 0.014), (2.147, 0.070, 0.004), (2.153, 0.0, 0), (2.141, -0.068, 0), (2.120, -0.104, 0), (2.050, -0.122, 0))], 0.0085, GOLD, None, closed=False)   # the keel
    ct_studs([(hc + _V((0.127 * math.sin(math.radians(a)), -0.127 * 1.10 * math.cos(math.radians(a)) - 0.046 * max(0.0, math.cos(math.radians(a))) ** 7, z + 0.010 * abs(a) / 90)), _V((math.sin(math.radians(a)), -math.cos(math.radians(a)), 0))) for a in list(range(18, 180, 23)) + [-a for a in range(18, 180, 23)] for z in (1.980, 2.034)], GOLD, None, 0.0062)
    for x in (-1, 1):   # the crescent: out from the temples, up, and in again at the points
        b = hc + _V((x * 0.112, 0.005, 2.058)); o = _V((x, 0, 0.32)).normalized()
        ct_turned(b - o * 0.01, b + o * 0.05, [(0.0, 0.046), (0.022, 0.047), (0.028, 0.041), (0.040, 0.041), (0.044, 0.034)], GOLD, None, 14)
        ct_horn([b, b + _V((x * 0.075, 0.004, 0.018)), b + _V((x * 0.135, -0.004, 0.085)), b + _V((x * 0.150, -0.016, 0.185)), b + _V((x * 0.115, -0.034, 0.290)), b + _V((x * 0.048, -0.052, 0.372))], 0.042, None, None, 12, 20, power=0.62)
    # ---- the cloak: its lining in the seat colour, the chains that hang over it, the fur ----
    def back(u, v):   # where the cloak lies: u -1..1 across, v 0 the collar .. 1 a hand over the ground
        a = u; w = 0.185 + 0.165 * min(1.2, v) ** 0.85; z = 1.735 - 1.23 * v - 0.030 * (1 - a * a) * (1 - v)
        y = 0.185 + 0.030 * math.sin(math.pi * min(1.0, v * 1.8)) * (1 - a * a) + 0.115 * v ** 1.5 - 0.085 * abs(a) ** 2.4 * (1 - 0.35 * v) + 0.014 * math.sin(a * 10.5) * min(1.0, v * 1.5)
        return _V((a * w - 0.045 * v ** 2, y, z))
    module("Accent")
    def lining(u, v):
        a = u * 2 - 1; t = v * 0.90
        if v > 0.99: t -= 0.17 * abs(_nz.noise(_V((u * 6.3, 4.4, 2)))) + 0.05 * abs(math.sin(u * 17))
        return back(a * 0.97, t)
    ct_sheet(lining, 26, 14, "accentcloth", None, thick=0.010, inward=(0, 0, 1.2), sharp=60)
    module("Robe")
    rows = ((13, 0.030, 1.04, 0.0), (10, 0.058, 0.80, 0.09))
    for k, (n, off, long, shift) in enumerate(rows):
        for i in range(n):
            a = ((i + 0.5) / n * 2 - 1) * (1.0 if k == 0 else 0.86) + 0.02 * math.sin(i * 7.7 + k); L = long * (0.80 + 0.70 * abs(_nz.noise(_V((i * 1.71 + k * 5.3, 2.2, 0.4)))))
            pts = []
            for j in range(26):
                v = 0.004 + L * j / 25; spread = 1 + 0.30 * v * (0.3 + abs(a)); q = back(a * spread, v); e_ = 1e-3
                o = (back(a + e_, v) - back(a - e_, v)).cross(back(a, v + e_) - back(a, max(0, v - e_))).normalized(); o = o if o.y > 0 else -o
                pts.append(q + o * off + _V((0.024 * math.sin(v * 5 + i * 2.1) * v, 0.012 * math.sin(v * 6 + i * 4.3) * v, 0)))
            hk_chain(pts, 0.0118, LINK, None, 0.082, i)
    module("Chest")
    # the mail skirt: a long point before, short behind, cut away under the tassets (it swings with the legs further than they do)
    def skirt(u, v):
        q = (u * 2 - 1) * math.pi; f_ = math.exp(-(q / 0.42) ** 2); z1 = 0.985 - 0.375 * f_ - 0.12 * sstep((abs(q) - 1.9) / 0.5) - 0.02 * (int(u * 48 + 0.5) % 2); z = 1.135 + (z1 - 1.135) * v; r = 0.166 + 0.046 * min(1.0, (1.135 - z) / 0.27)
        w = 0.008 * math.sin(q * 11) * min(1.0, v * 2); ry = r - 0.022 + (0.018 * v * f_)
        return ((r + w) * math.sin(q), -(ry + w) * math.cos(q), z)
    ct_sheet(skirt, 48, 10, MAIL, None, thick=0.010, inward=(0, 0, 1.0), sharp=70, worn=False)
    nk = _V((0, 0.018, 0)); arc = lambda t, r, up_: nk + _V((0.172 * r * math.sin(t), -0.150 * r * math.cos(t), 1.765 + 0.045 * (1 - math.cos(t)) / 2 + up_))   # t: round from the front
    rim = [arc(math.radians(48 + 264 * i / 24), 1.0, -0.012) for i in range(25)]
    ct_tube(rim, [0.016] + [0.040 + 0.004 * math.sin(i * 2.1) for i in range(23)] + [0.016], FUR, "chest", 8, 1, flat=0.8)
    locks = []
    for row, (r, up_, th) in enumerate(((0.84, 0.022, -0.4), (0.90, 0.034, -0.15), (0.96, 0.036, 0.0), (1.07, 0.030, 0.4), (1.22, 0.000, 0.8), (1.30, -0.030, 1.0))):
        for i in range(44):
            t = math.radians(47 + 266 * (i + 0.5 * (row % 2)) / 43); o = _V((math.sin(t), -math.cos(t), 0)); q = arc(t, r, up_)
            locks.append((q, (o * th + Z3 * (1.2 - abs(th))).normalized(), (o * (0.8 if row else -0.05) - Z3 * (0.50 * row - 0.42) + o.cross(Z3) * 0.35 * _nz.noise(q * 25)).normalized()))
    ct_tufts(locks, 0.100, 0.034, FUR, "chest", droop=0.6)
    for x in (-1, 1):   # the clasps of the collar and the chain across the throat of the breastplate
        t = math.radians(50 * x); c = arc(t, 1.04, -0.016); o = _V((0.35 * x, -1, 0.25)).normalized(); ct_turned(c, c + o, [(-0.02, 0.030), (0.018, 0.032), (0.026, 0.022), (0.034, 0.006)], GOLD, "chest", 12, Z3)
    a, b = arc(math.radians(50), 1.12, -0.024), arc(math.radians(-50), 1.12, -0.024); m_ = _V((0, -0.196, 1.660)); hk_chain(ct_line([a, a.lerp(m_, 0.5) + _V((0, -0.026, -0.016)), m_, b.lerp(m_, 0.5) + _V((0, -0.026, -0.016)), b], 8), 0.0066, GOLD, "chest", 0.036)
