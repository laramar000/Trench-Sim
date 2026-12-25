# The Court's Chain Fiend (docs/art-pipeline.md), run by figures_court.py, whose shared parts (ct_) it is made of.


def chain_fiend():
    # Chain Fiend (32 mm; redone 2026-12-25 on the owner's references, an original design): squat, very broad and fat, its belly
    # held in by hoops of black, bloodied plate, pale scarred flesh above them. A flayed ram's head sunk between the shoulders, two
    # great curls and two upright horns, one sawn off and capped; one towering shoulder plate; chains drawn from an iron ring over
    # chest and back; skulls and bones at its belt; cloven, clawed feet. The rags are in the seat colour.
    ct_begin(tex=1024, skin="9c7c74", skind="54363a", skinl="c4a596", horn="5c4636", hornd="2a1c16", hornl="b89c78", bone="a88670", boned="54302a", bonel="d8bfa2", iron="2c2a2e", irond="141216", ironl="55535a")
    CT_C.update(psx_palette(chain="5c5854", chaind="262120", chainl="8c867e", brass="6e4a26", brassd="301c10", brassl="a67a44"))
    def bloodied(base, much=0.0, low=0.0):   # blood run down over it, thicker low down
        def f(p, n, ao, e):
            g = _nz.noise(_V((p.x * 17, p.y * 17, p.z * 4.2)) + _V((8, 1, 5))) + 0.35 * _nz.noise(p * 58)
            if g > 0.60 - much - low * max(0.0, 1 - p.z / 0.9):
                return psx_lit(CT_C["blood"] if g > 0.68 - much and n.dot(PSX_LIGHT) > -0.1 else CT_C["bloodd"], n, ao, p=p)
            return base(p, n, ao, e)
        return f
    IRON, TRIM = ct_mat(bloodied(ct_plate(rust=0.22), 0.10, 0.08)), ct_mat(bloodied(ct_plate(trim_="brass", rust=0.22, etch=0.35), 0.12, 0.05))
    SKIN, CHAIN, BRASS, STRAP, DARK = ct_mat(ct_flesh(blood=0.17, veins=2.2)), ct_mat(ct_metal("chain")), ct_mat(ct_metal("brass")), ct_mat(ct_strap), ct_mat(ct_dark)
    HIDE, BONE = ct_mat(ct_fur("hide")), ct_mat(bloodied(ct_bone(), 0.10))
    J = ct_joints((0.345, 0.0, 1.300), (0.505, 0.035, 1.010), (0.530, -0.175, 0.755), (0.170, 0.075, 0.640), (0.245, -0.045, 0.385), (0.262, 0.00, 0.125), (0, 0.02, 1.400), (0, -0.20, 1.70),
                  right={"lowerleg01": (-0.235, 0.0, 0.385), "foot": (-0.268, 0.115, 0.125)})

    # ---- the trunk: one round surface that all it wears is laid on; q: round from the front to its left ----
    ROWS = [(0.54, 0.185, 0.14, 0.17), (0.61, 0.265, 0.235, 0.225), (0.70, 0.325, 0.320, 0.250), (0.82, 0.357, 0.378, 0.255), (0.94, 0.362, 0.390, 0.252), (1.05, 0.342, 0.352, 0.245), (1.13, 0.330, 0.305, 0.250), (1.22, 0.332, 0.285, 0.265), (1.31, 0.318, 0.245, 0.272), (1.39, 0.270, 0.190, 0.262), (1.46, 0.195, 0.120, 0.222), (1.51, 0.10, 0.05, 0.16)]
    def rad(z):
        z = max(ROWS[0][0], min(ROWS[-1][0], z)); i = max(k for k in range(len(ROWS) - 1) if ROWS[k][0] <= z); a, b = ROWS[i], ROWS[i + 1]; t = (z - a[0]) / (b[0] - a[0]); p, q = ROWS[max(i - 1, 0)], ROWS[min(i + 2, len(ROWS) - 1)]
        return [0.5 * (2 * a[k] + (b[k] - p[k]) * t + (2 * p[k] - 5 * a[k] + 4 * b[k] - q[k]) * t * t + (3 * a[k] - p[k] - 3 * b[k] + q[k]) * t ** 3) for k in (1, 2, 3)]
    def skin_(q, z):
        rx, yf, yb = rad(z); sn, cs = math.sin(q), math.cos(q); q = math.atan2(sn, cs); g = lambda a, b, s, h: math.exp(-((abs(q) - a) / s) ** 2 - ((z - b) / h) ** 2)
        k = 1 + 0.15 * g(0.52, 1.205, 0.36, 0.055) - 0.07 * g(0.45, 1.118, 0.6, 0.018) - 0.05 * g(0, 1.23, 0.13, 0.07) + 0.10 * g(2.45, 1.30, 0.32, 0.07) - 0.07 * g(3.14, 1.2, 0.16, 0.16) \
            + 0.055 * g(2.1, 1.02, 0.7, 0.03) - 0.045 * g(2.1, 1.085, 0.7, 0.014) + 0.06 * g(2.2, 1.14, 0.6, 0.03) - 0.04 * g(2.1, 0.955, 0.7, 0.014)
        return _V((rx * k * math.copysign(abs(sn) ** 0.92, sn), -(yf if cs > 0 else yb) * k * math.copysign(abs(cs) ** 0.92, cs), z))
    def on(q, z, off=0.0):   # a point so far off the skin
        p = skin_(q, z); n = (skin_(q + 0.03, z) - skin_(q - 0.03, z)).cross(skin_(q, z + 0.01) - skin_(q, z - 0.01)).normalized()
        return p + (n if n.dot(p - _V((0, 0, z))) > 0 else -n) * off
    module("Body")
    ct_loft([[skin_(2 * math.pi * i / 40, z) for i in range(40)] for z in (0.60, 0.70, 0.84, 0.95, 0.975, 1.02, 1.06, 1.085, 1.11, 1.13, 1.16, 1.20, 1.24, 1.28, 1.32, 1.36, 1.40, 1.44, 1.48)], SKIN, "chest", sharp=80, worn=False)
    ct_tube([(0, 0.010, 1.24), (0, 0.030, 1.36), (0, -0.040, 1.46), (0, -0.15, 1.52)], [0.170, 0.205, 0.170, 0.125], SKIN, "chest+head", 18, 4, bumps=lambda j, q: 1 + 0.035 * math.cos(6 * q))      # a bull's neck
    for z, y, r in ((1.500, 0.130, 0.036), (1.450, 0.198, 0.038), (1.388, 0.244, 0.037), (1.318, 0.262, 0.034), (1.250, 0.252, 0.030)): sphere((0, y, z), r, SKIN, (0.8, 0.8, 1), 8, 6); ride(bpy.context.object, "chest")      # its spine
    module("Chest")
    # the belly's hoops, one lapped over the next; the topmost runs up to a point under the breasts
    def hoop(zt, zb, wide, off, bone, m=TRIM, bulge=0.012, nu=30, nv=4, lap=0.0):
        def P(u, v):
            q = math.radians((u * 2 - 1) * wide); a = zt(q) if callable(zt) else zt; b = zb(q) if callable(zb) else zb
            return on(q, a + (b - a) * v, off + bulge * math.sin(math.pi * v) + lap * v + 0.022 * max(0.0, math.cos(q)) ** 60)
        r_ = ct_sheet(P, nu, nv, m, bone, thick=0.013, inward=(0, 0, 0.9), sharp=48); e = [q + (q - _V((0, 0, q.z))).normalized() * 0.008 for q in r_[2][-1]]
        ct_tube(e, [0.0135] * len(e), IRON, bone, 5, 1); return r_
    dip = lambda q: 0.045 * max(0.0, math.cos(q)) ** 2
    hoop(0.745, lambda q: 0.625 - dip(q) * 0.3, 128, 0.004, "pelvis", lap=0.006)
    hoop(0.885, lambda q: 0.725 - dip(q), 128, 0.012, "pelvis+chest", lap=0.014)
    top_ = lambda q: 1.045 + 0.060 * max(0.0, math.cos(q)) ** 10 + 0.030 * math.exp(-((abs(q) - 1.0) / 0.35) ** 2)
    _, _, g = hoop(top_, lambda q: 0.865 - dip(q), 124, 0.022, "chest", lap=0.018, nv=5, nu=36)
    ct_studs([(g[0][i] + (g[0][i] - _V((0, 0, g[0][i].z))).normalized() * 0.014 - Z3 * 0.030, g[0][i] - _V((0, 0, g[0][i].z))) for i in range(2, 36, 4)], BRASS, "chest", 0.011)
    for a in (-44, 0, 44):   # staves riveted down over the hoops, as on a cask
        zs = [top_(math.radians(a)) - 0.012, 1.00, 0.95, 0.90, 0.872, 0.862, 0.80, 0.735 - dip(math.radians(a)) * 0.8]; of = [0.036, 0.047, 0.055, 0.061, 0.064, 0.056, 0.052, 0.056]
        def stave(u, v, a=a): k = v * 7; j = min(6, int(k)); t = k - j; return on(math.radians(a) + (u * 2 - 1) * 0.075, zs[j] + (zs[j + 1] - zs[j]) * t, of[j] + (of[j + 1] - of[j]) * t - 0.007 + 0.006 * (1 - abs(2 * u - 1)) + (0.012 if a == 0 else 0))
        ct_sheet(stave, 2, 7, IRON, "chest", thick=0.010, inward=(0, 0, 0.9), sharp=40)
        ct_studs([(stave(0.5, k / 7) + (stave(0.5, k / 7) - _V((0, 0, zs[k]))).normalized() * 0.010, stave(0.5, k / 7) - _V((0, 0, zs[k]))) for k in (1, 2, 3, 6)], BRASS, "chest", 0.012)
    for z, off in ((0.80, 0.008), (0.975, 0.016)):   # straps that draw it shut behind
        pts = [on(math.radians(a), z, off) for a in range(116, 246, 8)]; ct_tube(pts, [0.026] * len(pts), STRAP, "chest", 6, 1, flat=0.35, up=_V((0, 1, 0)))
        ct_sheet(lambda u, v: on(math.pi + (u * 2 - 1) * 0.12, z + (0.5 - v) * 0.072, off + 0.005), 3, 2, IRON, "chest", thick=0.010, inward=(0, 0, z))
    # the ring under its breasts, and the chains drawn from it over the shoulders and round to the back
    c = on(0, 1.075, 0.045); o = _V((0, -1, 0.12)).normalized(); d_, s_, f_ = ct_frame(c, c + o, Z3)
    ct_tube([c + (s_ * math.sin(k) + f_ * math.cos(k)) * 0.050 for k in (2 * math.pi * i / 14 for i in range(15))], [0.0125] * 15, CHAIN, "chest", 7, 1)
    def path(*at): return [on(math.radians(a), z, off) for a, z, off in at]
    CH = 0.0128
    ct_chain(path((-9, 1.120, 0.030), (-20, 1.18, 0.018), (-32, 1.26, 0.016), (-46, 1.34, 0.016), (-72, 1.405, 0.022), (-110, 1.425, 0.022), (-140, 1.38, 0.018), (-160, 1.28, 0.016), (-180, 1.17, 0.016), (-205, 1.06, 0.018), (-225, 1.00, 0.020)), CH, CHAIN, "chest")
    ct_chain(path((9, 1.120, 0.030), (20, 1.18, 0.018), (32, 1.26, 0.016), (46, 1.34, 0.016), (72, 1.405, 0.022), (110, 1.425, 0.022), (140, 1.38, 0.018), (160, 1.28, 0.028), (180, 1.17, 0.034), (205, 1.06, 0.018), (225, 1.00, 0.020)), CH, CHAIN, "chest")
    ct_chain(path((-14, 1.070, 0.038), (-34, 1.115, 0.020), (-60, 1.15, 0.016), (-90, 1.17, 0.014), (-125, 1.17, 0.012), (-155, 1.18, 0.012), (-178, 1.175, 0.018)), CH, CHAIN, "chest")
    ct_chain(path((14, 1.070, 0.038), (34, 1.115, 0.020), (60, 1.15, 0.016), (90, 1.17, 0.014), (125, 1.17, 0.012), (155, 1.18, 0.012), (178, 1.175, 0.018)), CH, CHAIN, "chest")

    # ---- the legs ----
    module("Body")
    TOE = {"L": _V((0.34, -1, 0)).normalized(), "R": _V((-0.50, -1, 0)).normalized()}
    for s, x in (("L", 1), ("R", -1)):
        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; toe = TOE[s]; up, lo = f"upperleg.{s}", f"lowerleg.{s}"; S = (an - kn).length
        ct_tube([hip + _V((-0.01 * x, -0.03, 0.03)), hip.lerp(kn, 0.4) + _V((0.01 * x, -0.015, 0)), kn + _V((0, 0, 0.02)), kn - Z3 * 0.03], [0.150, 0.150, 0.112, 0.095], HIDE, up, 16, 4)
        ct_tube([kn + Z3 * 0.02, kn.lerp(an, 0.4), an + Z3 * 0.01, _V((an.x, an.y, 0.06))], [0.100, 0.100, 0.078, 0.075], HIDE, lo, 14, 3)
        ct_turned(kn, an, [(0.035, 0.095), (0.035, 0.122), (0.05, 0.128), (0.12, 0.124), (S - 0.075, 0.103), (S - 0.04, 0.120), (S - 0.030, 0.124), (S - 0.030, 0.095)], TRIM, lo, 20, toe, beak=0.14)
        kf = (toe + Z3 * 0.15).normalized(); c = kn + kf * 0.055      # the knee: a blunt dish with a stub of horn
        ct_turned(c, c + kf, [(-0.03, 0.098), (0.005, 0.104), (0.035, 0.086), (0.056, 0.045), (0.060, 0.015)], IRON, f"{up}+{lo}", 14, Z3, beak=0.2)
        ct_horn([c + kf * 0.045, c + kf * 0.085 + Z3 * 0.006, c + kf * 0.105 + Z3 * 0.040], 0.024, None, f"{up}+{lo}", 7, 4, 3)
        # the foot: a stub of hide, split in two great claws, a third inside and a spur behind
        o = _V((an.x, an.y, 0)); tr = toe.cross(Z3).normalized()
        ct_tube([o - toe * 0.085 + Z3 * 0.045, o - toe * 0.03 + Z3 * 0.060, o + toe * 0.05 + Z3 * 0.052, o + toe * 0.115 + Z3 * 0.034], [0.045, 0.080, 0.092, 0.070], HIDE, lo, 12, 3, flat=0.70)
        for i, r, L in ((-0.55, 0.054, 1.06), (0.55, 0.054, 1.06), (1.30, 0.027, 0.6), (-1.30, 0.027, 0.6)):
            b = o + toe * (0.075 if abs(i) < 1 else 0.02) + tr * (i * 0.062) + Z3 * 0.042; d = (toe + tr * i * 0.32).normalized()
            ct_horn([b, b + d * 0.065 * L + Z3 * 0.012, b + d * 0.125 * L - Z3 * 0.006, b + d * 0.165 * L - Z3 * 0.036], r, None, lo, 8, 5, 3)
        b = o - toe * 0.075 + Z3 * 0.052; ct_horn([b, b - toe * 0.035 + Z3 * 0.004, b - toe * 0.060 - Z3 * 0.030], 0.024, None, lo, 6, 3, 2)
        d, sd, f = ct_frame(kn, an, toe)   # fetlocks: locks of hair over the foot, out from under the greave
        ct_tufts([(an + Z3 * 0.012 + (sd * math.sin(k) + f * math.cos(k)) * 0.082, sd * math.sin(k) + f * math.cos(k), (Z3 * -1 + (sd * math.sin(k) + f * math.cos(k)) * 0.45).normalized()) for k in (2 * math.pi * i / 12 for i in range(12))], 0.075, 0.034, HIDE, lo, seed=3)

    # ---- the arms: the right bare, wound in chain; the left in plate ----
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"; F = (wr - el).length; U = (el - sh).length; fd = (wr - el).normalized()
        ct_tube([sh + _V((-0.13 * x, 0.015, 0.035)), sh + _V((-0.02 * x, 0, 0.020)), sh.lerp(el, 0.30) + _V((0.012 * x, 0, 0)), sh.lerp(el, 0.62), el, el + (el - sh).normalized() * 0.015], [0.100, 0.132, 0.126, 0.106, 0.083, 0.060], SKIN, ua, 16, 3, bumps=lambda j, q: 1 + 0.045 * math.cos(2 * q + 0.8) * math.sin(min(1, j / 13) * math.pi) + 0.02 * math.cos(5 * q))
        ct_tube([el - fd * 0.03, el.lerp(wr, 0.10), el.lerp(wr, 0.35), el.lerp(wr, 0.75), wr + fd * 0.012], [0.068, 0.092, 0.099, 0.074, 0.058], SKIN, la, 14, 3, bumps=lambda j, q: 1 + 0.05 * math.cos(2 * q))
        side = _V((x, 0.3, 0))
        if s == "L":
            ct_turned(sh, el, [(0.16, 0.10), (0.16, 0.128), (0.18, 0.133), (0.235, 0.124), (0.25, 0.130), (0.255, 0.09)], TRIM, ua, 18, side)
            out = ((el - sh).normalized() - fd).normalized(); c = el + out * 0.040
            ct_turned(c, c + out, [(-0.05, 0.104), (-0.01, 0.106), (0.025, 0.084), (0.045, 0.045), (0.05, 0.015)], IRON, f"{ua}+{la}", 14, Z3, beak=0.2)
            ct_horn([c + out * 0.035, c + out * 0.085 + Z3 * 0.012, c + out * 0.115 + Z3 * 0.045], 0.026, None, f"{ua}+{la}", 7, 4, 3)
            ct_turned(el, wr, [(0.065, 0.08), (0.065, 0.111), (0.085, 0.117), (0.15, 0.113), (F - 0.09, 0.088), (F - 0.07, 0.094), (F - 0.01, 0.108), (F - 0.005, 0.098), (F - 0.02, 0.05)], TRIM, la, 20, side, beak=0.12)
        else:
            ct_chain(ct_helix(el, wr, 0.085, F - 0.105, 2.6, lambda t: 0.110 - 0.022 * t), 0.0120, CHAIN, la)
            ct_turned(el, wr, [(F - 0.075, 0.05), (F - 0.075, 0.080), (F - 0.065, 0.086), (F - 0.055, 0.079), (F - 0.02, 0.077), (F - 0.012, 0.084), (F - 0.002, 0.080), (F - 0.002, 0.045)], IRON, la, 16, side)      # a shackle, its links hanging
            q = wr - fd * 0.040 + _V((x * 0.075, 0.01, -0.02)); ct_chain([q, q - Z3 * 0.09, q - Z3 * 0.20 + _V((0.01, 0.01, 0))], 0.0100, CHAIN, la)
            ct_turned(sh, el, [(0.135, 0.10), (0.135, 0.132), (0.145, 0.138), (0.175, 0.134), (0.185, 0.126), (0.185, 0.09)], IRON, ua, 18, side)      # an iron band sunk in the flesh
            dd, sd, f = ct_frame(sh, el, side); ct_studs([(sh + dd * 0.160 + (sd * math.sin(k) + f * math.cos(k)) * 0.137, sd * math.sin(k) + f * math.cos(k)) for k in (2 * math.pi * i / 10 for i in range(10))], BRASS, ua, 0.010)
        ct_fist(s, IRON if s == "L" else SKIN, la, 1.32, claws=ct_mat(ct_metal("horn")))

    # ---- the one great shoulder plate, on its left ----
    module("Pauldrons")
    c = J["upperarm01.L"] + _V((0.005, 0.0, 0.0)); bone = "chest+upperarm.L"
    def lame(R, a0, a1, w, drop, flare, nv=6):
        def P(u, v):
            a = math.radians(a0 + (a1 - a0) * v); y = (u * 2 - 1) * math.radians(w); k = R * (1 + flare * max(0.0, v - 0.6) ** 1.4) + 0.022 * (1 - abs(2 * u - 1)) ** 2
            sq = 1 + 0.10 * abs(math.sin(2 * y)) ** 2      # squared at its corners
            return c + _V((math.sin(a) * math.cos(y) * k * sq, math.sin(y) * R * 1.06 * sq, math.cos(a) * math.cos(y) * k * sq - drop))
        return ct_sheet(P, 14, nv, TRIM, bone, thick=0.015, inward=c)
    lame(0.158, 50, 132, 78, 0.070, 0.35); lame(0.176, 25, 112, 80, 0.034, 0.45); _, _, g = lame(0.198, -27, 88, 84, 0.0, 0.60, 7)
    ct_studs([(g[6][i] + (g[6][i] - c).normalized() * 0.016, g[6][i] - c) for i in range(1, 14, 3)], BRASS, bone, 0.013)
    def guard(u, v):   # the wall that stands up from its inner edge, beside the head
        b = g[0][2 + min(10, int(round(u * 10)))]; h = 0.115 * v * min(1.0, 3.5 * min(u, 1 - u) + 0.30)
        return b + _V((0.050 * v, 0.02 * (2 * u - 1) * v, h + 0.004)) + _V((0, 0, -0.02))
    ct_sheet(guard, 10, 3, TRIM, bone, thick=0.015, inward=(0, 0, 1.5))
    for i, j, L, r in ((4, 3, 0.8, 0.030), (7, 2, 1.0, 0.036), (10, 3, 0.8, 0.030)):   # three stubs of horn bolted through it
        q = g[j][i]; n_ = (q - c).normalized(); ct_turned(q, q + n_, [(0.0, r * 1.5), (0.022, r * 1.4), (0.026, r)], BRASS, bone, 9)
        ct_horn([q, q + n_ * 0.06 * L + Z3 * 0.01, q + n_ * 0.10 * L + Z3 * 0.05 * L, q + n_ * 0.11 * L + Z3 * 0.10 * L], r, None, bone, 8, 6, 3)
    ct_tube([on(math.radians(a), z, off) for a, z, off in ((72, 1.385, 0.010), (58, 1.36, 0.010), (42, 1.33, 0.010), (26, 1.30, 0.010), (10, 1.265, 0.010), (-8, 1.23, 0.010), (-26, 1.20, 0.010), (-42, 1.17, 0.010), (-60, 1.14, 0.010), (-78, 1.11, 0.010), (-98, 1.06, 0.012))], [0.028] * 11, STRAP, "chest", 6, 1, flat=0.32, up=Z3)      # the strap that holds it on

    # ---- the belt and what hangs from it ----
    module("Hip")
    BZ = lambda q: 0.640 - 0.045 * max(0.0, math.cos(q)) ** 2
    ring = lambda up, off: [on(q, BZ(q) + up, off) for q in (2 * math.pi * i / 36 for i in range(36))]
    ct_loft([ring(-0.030, 0.0), ring(-0.030, 0.040), ring(0.030, 0.036), ring(0.034, 0.0)], STRAP, "pelvis", caps=(False, False))
    ct_studs([(on(q, BZ(q), 0.040), on(q, BZ(q), 0.1) - on(q, BZ(q), 0)) for q in (2 * math.pi * (i + 0.5) / 18 for i in range(18))], BRASS, "pelvis", 0.012)
    ct_chain([on(math.radians(a), BZ(math.radians(a)) - 0.030 - 0.040 * abs(math.sin(math.radians(a * 3))), 0.056) for a in range(-176, 177, 8)], 0.0105, CHAIN, "pelvis")
    for s, x in (("L", 1), ("R", -1)):   # a great keeled plate over each thigh, a smaller behind it
        for q0, wide, L, off, stand in ((0.98, 0.52, 0.285, 0.060, 0.085), (1.95, 0.44, 0.21, 0.050, 0.055)):
            def P(u, v):
                q = q0 + (u * 2 - 1) * wide * (1 + 0.10 * v); b = on(x * q, 0.665, off); n = _V((b.x, b.y, 0)).normalized(); k = 1 - abs(2 * u - 1)
                return b + n * (stand * math.sin(v * 1.5) + 0.034 * k) - Z3 * (v * L * (0.74 + 0.26 * k))
            _, _, g = ct_sheet(P, 8, 5, TRIM, f"pelvis+upperleg.{s}", thick=0.014, inward=(0, 0, 0.6), sharp=24)
            ct_studs([(g[1][i] + (g[1][i] - _V((0, 0, g[1][i].z))).normalized() * 0.013, g[1][i] - _V((0, 0, g[1][i].z))) for i in (1, 4, 7)], BRASS, f"pelvis+upperleg.{s}", 0.012)
    def skull(c, r, f, tilt=0.0):   # a man's skull, hung by its crown
        f = f.normalized(); sd = f.cross(Z3).normalized(); u_ = (Z3 + sd * tilt).normalized(); sd = f.cross(u_).normalized()
        def paint(p, n, ao, e, base=bloodied(ct_bone(), 0.16)):
            q = p - c; a, u, k = abs(q.dot(sd)) / r, q.dot(u_) / r, q.dot(f) / r
            if k > 0.2:
                if ((a - 0.36) / 0.23) ** 2 + ((u + 0.10) / 0.24) ** 2 < 1: return CT_C["ink"]
                if a < 0.11 * (1 + (-0.30 - u) * 2) and -0.62 < u < -0.32: return CT_C["ink"]
                if abs(u + 0.90) < 0.035 and a < 0.42: return CT_C["ink"]
                if -1.06 < u < -0.76 and a < 0.42 and (a / 0.13) % 1.0 < 0.2: return CT_C["boned"]
            return base(p, n, ao, e)
        rows = [(1.0, 0.25, 0.25, 0.25), (0.88, 0.58, 0.55, 0.62), (0.5, 0.86, 0.80, 1.0), (0.1, 0.86, 0.84, 1.02), (-0.18, 0.76, 0.74, 0.88), (-0.45, 0.68, 0.80, 0.45), (-0.72, 0.50, 0.78, 0.15), (-1.05, 0.44, 0.74, 0.05), (-1.16, 0.30, 0.55, 0.0)]
        ct_loft([[c + u_ * z * r + sd * (w * r * math.sin(k)) + f * ((fr if math.cos(k) > 0 else bk) * r * math.cos(k)) for k in (2 * math.pi * i / 14 for i in range(14))] for z, w, fr, bk in rows], ct_mat(paint), "pelvis", sharp=75)
        ct_tube([c + u_ * r * 0.9, c + u_ * r * 1.2], [0.012, 0.010], CHAIN, "pelvis", 6, 1)
    def shank(a, b, r):   # a long bone, knuckled at both ends
        L = (b - a).length; ct_turned(a, b, [(0, r * 0.8), (0.010, r * 1.8), (0.026, r * 1.7), (0.045, r), (L - 0.045, r * 0.9), (L - 0.026, r * 1.6), (L - 0.010, r * 1.8), (L, r * 0.8)], BONE, "pelvis", 8, wide=1.25)
    hang = lambda a, dz, off: on(math.radians(a), BZ(math.radians(a)), off) + Z3 * dz
    skull(hang(0, -0.105, 0.098), 0.068, _V((0, -1, -0.05)), 0.05); skull(hang(-21, -0.070, 0.092), 0.058, _V((-0.35, -1, 0)), -0.22); skull(hang(22, -0.075, 0.092), 0.058, _V((0.38, -1, 0)), 0.25)
    for a, L, k in ((-30, 0.23, -0.05), (-10.5, 0.24, 0.02), (11, 0.22, -0.02), (31, 0.21, 0.05)): p = hang(a, -0.030, 0.062); shank(p, p + _V((k, 0.0, -L)), 0.0115)
    for a, L in ((-15, 0.29), (5, 0.30), (17, 0.25)): p = hang(a, -0.02, 0.050); ct_chain([p, p - Z3 * L * 0.5, p - Z3 * L], 0.0095, CHAIN, "pelvis")
    skull(hang(128, -0.080, 0.078), 0.056, _V((0.9, 0.7, 0)), 0.2)
    p = hang(-128, -0.02, 0.060); ct_chain([p, p - Z3 * 0.1, p - Z3 * 0.20], 0.0100, CHAIN, "pelvis"); p = hang(-140, -0.02, 0.062); shank(p, p + _V((-0.03, 0.02, -0.21)), 0.012)

    # ---- the head: a flayed ram's, an iron plate nailed over its brow ----
    module("Helmet")
    hc = _V((0, -0.215, 1.545)); F = _V((0, -1, -0.30)).normalized(); X = _V((1, 0, 0)); U = X.cross(F).normalized(); U = U if U.z > 0 else -U
    K = 1.16; at = lambda f, x, u: hc + (F * f + X * x + U * u) * K
    def face(p, n, ao, e, base=bloodied(ct_bone(), 0.20)):
        q = (p - hc) / K; a, u, f = abs(q.dot(X)), q.dot(U), q.dot(F); C = CT_C
        if ((f - 0.082) / 0.034) ** 2 + ((u - 0.026) / 0.024) ** 2 < 1 and a > 0.045: return C["ink"]                      # the sockets
        if ((f - 0.222) / 0.028) ** 2 + ((u + 0.018) / 0.020) ** 2 < 1 and a > 0.012: return C["ink"]        # the nostrils
        if a > 0.03 and abs(_nz.noise(_V((q.dot(F) * 22, u * 60, 3)))) < 0.10: return psx_lit(C["blood"], n, ao, p=p)       # bared sinew along the jaw
        return base(p, n, ao, e)
    FACE = ct_mat(face)
    def snout(rows, m, n=18, sq=0.85): return ct_loft([[at(f, w * math.copysign(abs(math.sin(k)) ** sq, math.sin(k)), u + (hu if math.cos(k) > 0 else hd) * math.copysign(abs(math.cos(k)) ** sq, math.cos(k))) for k in (2 * math.pi * i / n for i in range(n))] for f, u, w, hu, hd in rows], m, None, sharp=60)
    snout([(-0.135, 0.0, 0.050, 0.05, 0.05), (-0.105, 0.0, 0.098, 0.088, 0.085), (-0.03, 0.005, 0.118, 0.108, 0.090), (0.040, 0.005, 0.116, 0.098, 0.075), (0.072, 0.000, 0.096, 0.086, 0.055), (0.105, -0.006, 0.086, 0.078, 0.048), (0.150, -0.016, 0.072, 0.070, 0.042), (0.195, -0.028, 0.068, 0.062, 0.036), (0.228, -0.036, 0.064, 0.052, 0.032), (0.248, -0.044, 0.044, 0.034, 0.022)], FACE)
    snout([(-0.05, -0.085, 0.080, 0.03, 0.02), (0.02, -0.100, 0.082, 0.030, 0.024), (0.09, -0.112, 0.062, 0.020, 0.022), (0.155, -0.124, 0.058, 0.016, 0.026), (0.205, -0.126, 0.052, 0.016, 0.026), (0.226, -0.124, 0.028, 0.010, 0.014)], FACE, 14)      # the jaw, agape
    snout([(-0.02, -0.072, 0.074, 0.03, 0.03), (0.08, -0.078, 0.058, 0.03, 0.026), (0.20, -0.088, 0.040, 0.022, 0.022)], DARK, 10)
    CT_C.update(psx_palette(tooth="cfc09a", toothd="7a6040", toothl="efe6c8")); TOOTH = ct_mat(ct_bone("tooth"))
    for x in (-1, 1):
        for f, w, L in ((0.226, 0.018, 0.034), (0.208, 0.048, 0.056), (0.178, 0.056, 0.030), (0.148, 0.060, 0.030), (0.118, 0.068, 0.028)):
            b = at(f, x * w, -0.066 + (0.208 - f) * 0.10); ct_turned(b, b - U, [(-0.01, 0.0125), (L * 0.5, 0.0105), (L, 0.001)], TOOTH, None, 5)
        for f, w, L in ((0.208, 0.016, 0.030), (0.192, 0.044, 0.052), (0.160, 0.050, 0.026), (0.130, 0.054, 0.026)):
            b = at(f, x * w, -0.114); ct_turned(b, b + U, [(-0.01, 0.0120), (L * 0.5, 0.0100), (L, 0.001)], TOOTH, None, 5)
        e_ = at(0.080, x * 0.076, 0.024); EYE = "eye" if "eye" in M else ct_mat(lambda p, n, ao, e: (*CT_C["ember"], 1.0) if n.dot(PSX_LIGHT) < 0.6 else (*CT_C["emberl"], 1.0), "eye"); sphere(tuple(e_), 0.021, EYE, seg=8, rings=6)
        ct_tube([at(0.030, x * 0.112, 0.045), at(0.075, x * 0.100, 0.060), at(0.118, x * 0.070, 0.046), at(0.135, x * 0.048, 0.032)], [0.018, 0.026, 0.020, 0.008], FACE, None, 7, 3)      # the brow's ridge
        ct_tube([at(0.010, x * 0.108, -0.030), at(0.060, x * 0.098, -0.014), at(0.110, x * 0.076, -0.016)], [0.016, 0.020, 0.010], FACE, None, 7, 3)
        # the ram's curl: out of the side of the skull, back, down, forward and out again
        pts = []
        for i in range(17):
            t = i / 16; a = math.radians(62 + 470 * t); r = 0.118 * (1 - 0.66 * t); h = r * math.cos(a) - 0.055; pts.append(at(-0.020 + 0.68 * h, x * (0.080 + 0.055 * min(1, t * 5) + 0.095 * t - 0.62 * min(h, 0.03)), 0.022 + r * math.sin(a)))
        ct_turned(at(-0.02, x * 0.06, 0.085), at(-0.03, x * 0.14, 0.13), [(0, 0.05), (0.03, 0.060), (0.045, 0.056), (0.05, 0.03)], IRON, None, 12)
        ct_horn(pts, 0.062, None, None, 10, 30, 2, tip=0.005, power=0.75)
    # the upright horns; its left was sawn off, and capped
    ct_horn([at(0.000, -0.045, 0.075), at(-0.005, -0.075, 0.150), at(-0.040, -0.112, 0.235), at(-0.045, -0.105, 0.325), at(0.000, -0.065, 0.395)], 0.044, None, None, 11, 24, 5)
    ct_horn([at(0.000, 0.045, 0.075), at(-0.005, 0.070, 0.135), at(-0.025, 0.095, 0.190), at(-0.040, 0.112, 0.235)], 0.044, None, None, 11, 14, 4, tip=0.022, power=0.6)
    a, b = at(-0.022, 0.090, 0.180), at(-0.044, 0.116, 0.245); ct_turned(a, b, [(0, 0.030), (0.002, 0.041), (0.012, 0.043), (0.050, 0.037), (0.066, 0.034), (0.076, 0.012)], BRASS, None, 11)
    ct_sheet(lambda u, v: at(0.135 - 0.150 * v, (u * 2 - 1) * (0.022 + 0.052 * v), 0.062 + 0.056 * sstep(v * 1.25) - 0.030 * (2 * u - 1) ** 2 * (0.4 + v)), 6, 6, TRIM, None, thick=0.012, inward=tuple(hc), sharp=50)
    ct_studs([(at(0.115 - 0.05 * i, x * (0.018 + 0.015 * i), 0.076 + 0.018 * i), U) for i in range(3) for x in (-1, 1)], BRASS, None, 0.010)
    ct_tube([at(0.246 + 0.022 * math.sin(k), 0.034 * math.cos(k), -0.056 - 0.034 * math.sin(k)) for k in (math.pi * 2 * i / 12 for i in range(13))], [0.0085] * 13, CHAIN, None, 6, 1)      # a ring through the nose

    # ---- rags in the seat colour ----
    module("Accent")
    for sg, w, L in ((-1, 0.120, 0.400), (1, 0.190, 0.450)):
        def rag(u, v):
            k = 2 * u - 1; b = on((0 if sg < 0 else math.pi) + k * (0.42 if sg < 0 else 0.72) * -sg, 0.60 if sg < 0 else 0.625, 0.022)
            z = b.z - L * v + (0.13 * abs(_nz.noise(_V((u * 6.3, sg * 2.0, 5)))) if v > 0.99 else 0)
            return (b.x * (1 + 0.18 * v), b.y + sg * (0.035 * min(1, v * 2) + (0.075 * v if sg > 0 else 0.0) + 0.016 * math.sin(u * 17 + sg) * min(1, v * 2)), z)
        ct_sheet(rag, 16, 8, "accentcloth", None, thick=0.009, inward=(0, 0, 0.3), sharp=60)


def ct_helix(a, b, t0, t1, turns, r, n=12):   # points wound round a limb between two distances along it; r(0..1): how far out
    d, s, f = ct_frame(a, b); N = int(turns * n); return [a + d * (t0 + (t1 - t0) * i / N) + (s * math.sin(2 * math.pi * i / n) + f * math.cos(2 * math.pi * i / n)) * r(i / N) for i in range(N + 1)]
