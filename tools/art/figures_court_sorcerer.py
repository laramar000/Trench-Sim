# The Court's Sorcerer (50 mm; flies), run inside make_figures.py after figures_court_units.py and in place of the first one there.
# An original design: a starved thing with a bare skull, a ladder of ribs and its bowels out over its sash; two great horns closing on an
# iron triangle that hangs before a mane of fire; six arms. The two its skeleton moves hold what the page gives it (as built: a dagger
# and a pouch, modules Weapon and Weapon2, which the page takes away or hangs at its belt); the other four ride its chest: a burning
# sword, a crescent blade, a slab with a sign of its own, a finger raised. Its robe swells at the hips, as if over crossed knees, and
# ends in rags over a few skulls. sc_ marks what is its own.


def sc_skull(c, X, U, F, k, m, bone, n=20, rows=14, gape=0.0, jaw=True):
    # a bare skull k times a man's, looking along F: turned about U, its hollows pressed in; more points in front than behind
    prof = [(0.118, 0.012, 0.012, 0.014, -0.012), (0.110, 0.040, 0.042, 0.048, -0.012), (0.090, 0.060, 0.064, 0.074, -0.012), (0.060, 0.071, 0.078, 0.088, -0.012), (0.030, 0.071, 0.083, 0.086, -0.010), (0.010, 0.067, 0.083, 0.078, -0.008),
            (-0.010, 0.064, 0.081, 0.066, -0.004), (-0.030, 0.058, 0.080, 0.050, 0.0), (-0.050, 0.047, 0.080, 0.036, 0.004), (-0.068, 0.041, 0.079, 0.028, 0.006), (-0.088, 0.039, 0.074, 0.026, 0.006), (-0.100, 0.034, 0.070, 0.022, 0.006), (-0.110, 0.026, 0.062, 0.012, 0.008), (-0.114, 0.008, 0.040, 0.0, 0.012)]
    if not jaw: prof = prof[:10] + [(-0.070, 0.030, 0.060, 0.020, 0.006)]
    line = ct_line([(a, b, c_) for a, b, c_, _, _ in prof], 2) if rows > 14 else [_V(p[:3]) for p in prof]
    more = ct_line([(d, e, 0) for _, _, _, d, e in prof], 2) if rows > 14 else [_V((p[3], p[4], 0)) for p in prof]
    g = lambda x, u, x0, u0, sx, su: math.exp(-(((abs(x) - x0) / sx) ** 2 + ((u - u0) / su) ** 2))
    rings = []
    for a, b in zip(line, more):
        u, w, fr = a.x, a.y, a.z; bk, y = b.x, b.y; r = []
        for i in range(n):
            q = 2 * math.pi * i / n; q -= 0.55 * math.sin(q); cs, sn = math.cos(q), math.sin(q); x = w * sn; z = y + (fr if cs > 0 else bk) * math.copysign(abs(cs) ** 0.86, cs)
            if cs > 0:
                z -= 0.036 * g(x, u, 0.030, 0.006, 0.0155, 0.0165) + 0.024 * g(x, u, 0.0, -0.026, 0.0085, 0.017)      # sockets, the nose
                z += 0.010 * g(x, u, 0.028, 0.030, 0.026, 0.008) + 0.007 * g(x, u, 0.0, -0.058, 0.026, 0.012)          # brow, the teeth's arch
                x += math.copysign(0.009 * g(x, u, 0.052, -0.020, 0.018, 0.010) - 0.010 * g(x, u, 0.045, -0.050, 0.02, 0.014), x)     # cheekbones, the hollows under them
                z -= 0.012 * g(x, u, 0.0, -0.078, 0.034, 0.0045)
            x -= math.copysign(0.007 * g(x, u, 0.070, 0.022, 0.02, 0.022), x) if abs(cs) < 0.75 else 0
            uu = u - (gape * sstep((-0.076 - u) / 0.006) if gape else 0)
            r.append(c + (X * x + U * uu + F * z) * k)
        rings.append(r)
    return ct_loft(rings, m, bone, sharp=75, worn=False)


def sc_skull_paint(c, X, U, F, k, tone="bone", eyes=False, gape=0.0):
    def f(p, n, ao, e):
        C = CT_C; q = (p - c) / k; x, u, z = q.dot(X), q.dot(U), q.dot(F)
        if z > 0.02:
            d = math.hypot((abs(x) - 0.030) / 0.0175, (u - 0.006) / 0.0175)
            if eyes and math.hypot(abs(x) - 0.030, u - 0.003) < 0.0068: return (*(C["emberl"] if math.hypot(abs(x) - 0.030, u - 0.003) < 0.004 else C["ember"]), 1.0)
            if d < 1.0: return C["ink"] if d < 0.86 else C["soot"].lerp(C["bloodd"], 0.5)
            if -0.044 < u < -0.012 and abs(x) < 0.0045 + (-0.012 - u) * 0.18: return C["ink"]
            if abs(x) < 0.036:
                if -0.080 - gape < u < -0.074: return C["ink"]
                if (-0.076 < u < -0.054 or -0.098 - gape < u < -0.078 - gape):
                    if abs(((x * (1 + 3 * abs(x))) / 0.0088) % 1.0 - 0.5) > 0.40: return C["ink"]
                    return psx_lit(C[tone + "l"].lerp(C["gold"], 0.22), n, 1.0, p=p)
        s = n.dot(PSX_LIGHT) + 0.15 * _nz.noise(p * 40 / k); b = _nz.noise(_V((x * 30, z * 30, u * 9)) + _V((4, 1, 2)))
        if abs(_nz.noise(q * 24 + _V((3, 3, 3)))) < 0.010 and u > 0.03: return psx_lit(C[tone + "d"], n, ao, p=p)
        if b + 0.35 * _nz.noise(q * 60) > 0.50 or ao < 0.30: return psx_lit(C[tone + "d"].lerp(C["blood"], 0.30), n, max(ao, 0.6), p=p)
        return psx_lit(C[tone + "l"] if s > 0.5 else (C[tone] if s > -0.15 else C[tone].lerp(C[tone + "d"], 0.7)), n, max(ao, 0.6), p=p)
    return f


def sc_arm(sh, el, wr, m, bones, seg=9, k=1.0):
    # a long starved arm: a hard knot of shoulder, a strip of biceps, the elbow's knob, cords running to a thin wrist
    d1, s1, f1 = ct_frame(sh, el); d2, s2, f2 = ct_frame(el, wr); L1, L2 = (el - sh).length, (wr - el).length
    ct_tube([sh - d1 * 0.045, sh, sh + d1 * L1 * 0.22, sh.lerp(el, 0.5) + f1 * 0.005, sh.lerp(el, 0.8), el, el + d2 * 0.02], [0.036 * k, 0.057 * k, 0.045 * k, 0.041 * k, 0.029 * k, 0.034 * k, 0.026 * k], m, bones[0], seg, 3, bumps=lambda j, q: 1 + 0.11 * math.sin(q * 2 + 0.7 + j * 0.05) + 0.05 * math.sin(q * 5 + j * 0.1))
    ct_tube([el - d2 * 0.025, el, el + d2 * L2 * 0.22, el.lerp(wr, 0.5), el.lerp(wr, 0.78), wr + d2 * 0.012], [0.022 * k, 0.033 * k, 0.039 * k, 0.031 * k, 0.021 * k, 0.023 * k], m, bones[1], seg, 3, bumps=lambda j, q: 1 + 0.10 * math.sin(q * 3 + j * 0.09) + 0.05 * math.sin(q * 6 + 1))
    for i, a in enumerate((0.4, 2.3, 4.2)):   # cords and a vein over them
        o = lambda t, r, a=a: el.lerp(wr, t) + (s2 * math.sin(a + t * 1.4) + f2 * math.cos(a + t * 1.4)) * r * k
        ct_tube([o(0.05, 0.031), o(0.3, 0.036), o(0.6, 0.027), o(0.95, 0.021)], [0.003 * k, 0.0065 * k, 0.0060 * k, 0.003 * k], m, bones[1], 4, 2)
    o1 = lambda t, r: sh.lerp(el, t) + (f1 * 0.9 + s1 * 0.4).normalized() * r * k
    ct_tube([o1(0.1, 0.045), o1(0.4, 0.043), o1(0.75, 0.031)], [0.003 * k, 0.006 * k, 0.003 * k], m, bones[0], 4, 2)


def sc_hand(wr, d, n, m, claws, bone, curls, k=1.0, thumb=0.75, spread=0.10, side=1):
    # a bony hand along d, its back towards n: curls: how far each finger is shut (0 straight .. 1 round a haft), the first by the thumb
    d = d.normalized(); n = (n - d * n.dot(d)).normalized(); g = n.cross(d) * side; at = lambda dd, nn, gg=0.0: wr + (d * dd + n * nn + g * gg) * k
    rings = []
    for dd, off, th, w in ((-0.02, 0.0, 0.020, 0.023), (0.01, 0.002, 0.018, 0.027), (0.05, 0.005, 0.016, 0.038), (0.082, 0.004, 0.012, 0.041), (0.092, 0.001, 0.007, 0.036)):
        rings.append([at(dd, off + th * math.sin(q), w * math.copysign(abs(math.cos(q)) ** 0.75, math.cos(q))) for q in (2 * math.pi * i / 10 for i in range(10))])
    ct_loft(rings, m, bone, sharp=55, worn=False)
    for i, c in enumerate(curls):
        y = (1.5 - i) * 0.0205; L = (0.050, 0.056, 0.052, 0.042)[i]; p = at(0.080, 0.003, y); u = d + g * (1.5 - i) * spread; pts = [p]; a = 0.0
        for j, part in enumerate((1.0, 0.72, 0.52)):
            a += math.radians((62, 88, 58)[j] * c + 5); p = p + (u.normalized() * math.cos(a) - n * math.sin(a)) * L * part * k; pts.append(p)
        ct_tube(pts, [0.0118 * k, 0.0108 * k, 0.0100 * k, 0.0070 * k], m, bone, 6, 3, bumps=lambda j, q: 1 + (0.16 if j % 3 == 0 else -0.05))
        v = (pts[-1] - pts[-2]).normalized(); ct_horn([pts[-1] - v * 0.010 * k, pts[-1] + v * 0.014 * k, pts[-1] + v * 0.036 * k - n * 0.006 * k], 0.0078 * k, claws, bone, 5, 3, 2)
    t = [at(0.012, -0.004, 0.024), at(0.040, -0.014, 0.046 - 0.004 * thumb), at(0.062, -0.022 - 0.022 * thumb, 0.052 - 0.020 * thumb), at(0.076, -0.024 - 0.034 * thumb, 0.050 - 0.042 * thumb)]
    ct_tube(t, [0.0140 * k, 0.0125 * k, 0.0108 * k, 0.0070 * k], m, bone, 6, 3); v = (t[-1] - t[-2]).normalized(); ct_horn([t[-1] - v * 0.008 * k, t[-1] + v * 0.026 * k], 0.0075 * k, claws, bone, 5, 3, 2)
    return at(0.062, -0.024)      # where a haft goes through it (its line: g)


def sc_flame(b, way, L, w, m, bone, lean=_V((0, 0, 0)), seed=0.0, across=None, sides=6, flat=0.42):
    # one tongue of fire: broad low down, licking to and fro, its tip thrown over
    way = way.normalized(); s = (across or way.cross(_V((0, 1, 0.01)))); s = (s - way * s.dot(way)).normalized(); o_ = way.cross(s); a = 1 if math.sin(seed * 2.7) > 0 else -1; pts = []
    for t, o in ((-0.06, 0), (0.16, 0.05), (0.36, 0.02), (0.56, -0.06), (0.74, -0.05), (0.89, 0.04), (1.0, 0.13)): pts.append(b + way * L * t + s * o * a * L + o_ * L * 0.05 * math.sin(t * 5 + seed) * t + lean * t * t * L)
    ct_tube(pts, [w * 0.50, w * 0.95, w * 1.05, w * 0.80, w * 0.50, w * 0.24, 0.001], m, bone, sides, 2, up=o_, flat=flat)


def sc_fire(c, L, up=_V((0, 0, 1))):   # hot at its root and in its heart, red at the tips: every texel lights itself
    def f(p, n, ao, e):
        C = CT_C; t = (p - c).dot(up) / L + 0.30 * _nz.noise(_V((p.x * 48, p.y * 48, p.z * 7))) + 0.10 * _nz.noise(p * 60)
        if t < 0.10: return (*C["emberl"].lerp(C["bonel"], 0.55), 1.0)
        if t < 0.34: return (*C["emberl"], 1.0)
        if t < 0.52: return (*C["emberl"].lerp(C["ember"], 0.50), 1.0)
        if t < 0.80: return (*C["ember"], 1.0)
        return (*C["ember"].lerp(C["emberd"], 0.55 if t < 0.98 else 0.95), 1.0)
    return f


def sorcerer():
    ct_begin(cloth="28252b", clothd="100e12", clothl="4a4650", skin="a39487", skind="54362f", skinl="cfc2ac", blood="7a1712", bloodd="3c0a08", bone="b9a88a", horn="33271f", hornd="140e0b", hornl="7e6850", steel="6a6866", steeld="2e2c2c", steell="b0aca4", marble="77736e", marbled="3a3735", marblel="a5a099",
             gut="96302a", gutd="4a0f10", gutl="bd5848", ember="ff6414", emberl="ffae34", emberd="b4200a", web="3c2226", webd="1c0e11", webl="64383a")
    ct_joints((0.165, -0.005, 1.330), (0.350, 0.035, 1.120), (0.445, -0.190, 1.020), (0.085, 0.0, 1.00), (0.150, -0.110, 0.62), (0.100, 0.0, 0.16), (0, 0.0, 1.575), (0, -0.045, 1.86))
    J = JOINTS
    def skin(p, n, ao, e):   # ash-pale at the breast, flayed and bloody towards the hands
        C = CT_C; s = n.dot(PSX_LIGHT) + 0.12 * _nz.noise(p * 18); far = sstep((math.hypot(p.x, p.y * 0.5) - 0.24) / 0.30); r = _nz.noise(_V((p.x * 26, p.y * 26, p.z * 15))) + 0.45 * _nz.noise(p * 70)
        c = C["skinl"] if s > 0.55 else (C["skin"] if s > -0.1 else C["skin"].lerp(C["skind"], 0.38))
        if r + far * 1.25 > 0.62: c = (C["blood"].lerp(C["gutl"], 0.28) if s > 0.5 else (C["blood"] if s > -0.1 else C["bloodd"]))
        elif r + far * 1.25 > 0.50: c = c.lerp(C["blood"], 0.5)
        if ao < 0.6: c = c.lerp(C["skind"].lerp(C["bloodd"], 0.5), min(0.85, (0.6 - ao) * 2.0))
        if abs(_nz.noise(_V((p.x * 13, p.y * 13, p.z * 9)) + _V((1, 5, 9)))) < 0.008: c = c.lerp(C["bloodd"], 0.5)
        return psx_lit(c, n, max(ao, 0.6), p=p)
    def raw(p, n, ao, e):   # what is between the ribs and in the belly
        C = CT_C; s = n.dot(PSX_LIGHT); g = _nz.noise(_V((p.x * 20, p.y * 20, p.z * 60)))
        return psx_lit(C["bloodd"] if g > 0.1 or ao < 0.5 else (C["blood"] if s > 0 else C["bloodd"]), n, max(ao, 0.5), p=p)
    def gut(p, n, ao, e):
        C = CT_C; s = n.dot(PSX_LIGHT) + 0.12 * _nz.noise(p * 50)
        if s > 0.93: return psx_lit(C["gutl"].lerp(C["bonel"], 0.35), n, 1, p=p)
        if ao < 0.42 or abs(_nz.noise(p * 32)) < 0.05: return psx_lit(C["gutd"], n, max(ao, 0.6), p=p)
        return psx_lit(C["gutl"] if s > 0.45 else (C["gut"] if s > -0.2 else C["gutd"]), n, max(ao, 0.6), p=p)
    def robe(p, n, ao, e):   # heavy black cloth: the light on its ridges only, blood run down its front, burnt at its edges
        C = CT_C; s = n.dot(PSX_LIGHT); lw = sstep((0.75 - p.z) / 0.6) ** 1.6
        if n.x * (p.x + 0.12 * lw) + n.y * (p.y - 0.11 * lw) < -0.02 * abs(n.z) - 0.01 and e > 0.004: return C["soot"]      # (its lining)
        if e < 0.0045: return C["ink"]
        if p.y < 0.05 and abs(p.x + 0.02 * math.sin(p.z * 17)) < 0.075 + 0.05 * _nz.noise(_V((p.x * 40, 0, p.z * 3))) and _nz.noise(_V((p.x * 55, 3, p.z * 4))) > -0.05 - p.z * 0.2 and p.z < 1.0: return psx_lit(C["blood"] if s > 0.1 else C["bloodd"], n, max(ao, 0.6), p=p)
        k = s + 0.10 * _nz.noise(_V((p.x * 60, p.y * 60, p.z * 3))) - (0.5 if ao < 0.5 else 0.0)
        c = C["cloth"].lerp(C["clothl"], 0.75 * sstep((k - 0.45) / 0.4)) if k > 0.1 else C["clothd"].lerp(C["cloth"], sstep((k + 0.5) / 0.6))
        if e < 0.022 and _nz.noise(p * 34) > e * 26 - 0.25: c = C["soot"] if _nz.noise(p * 50) < 0.38 else C["emberd"].lerp(C["soot"], 0.55)
        return psx_lit(c, n, max(ao, 0.6), p=p)
    SKIN, RAW, GUT, ROBE, GOLD, IRON, STRAP = ct_mat(skin), ct_mat(raw), ct_mat(gut), ct_mat(robe), ct_mat(ct_metal()), ct_mat(ct_plate(rust=0.2, mud=0)), ct_mat(ct_strap)
    CLAW = ct_mat(ct_metal("horn"))

    # ---- the robe: out over the hips and crossed knees, in under them, then down in rags blown to its right ----
    module("Robe")
    PROF = ct_line([(1.085, 0.128, 0), (1.045, 0.160, 0), (0.975, 0.262, 0), (0.885, 0.312, 0), (0.780, 0.292, 0), (0.660, 0.236, 0), (0.520, 0.212, 0), (0.380, 0.222, 0), (0.250, 0.240, 0), (0.120, 0.250, 0)], 3); NP = len(PROF) - 1
    def skirt(u, v, hem=True, out=0.0, seed=1.0):
        q = (2 * math.pi * u) % (2 * math.pi) - math.pi; f = v * NP; i = min(NP - 1, int(f)); pr = PROF[i].lerp(PROF[i + 1], f - i); z, r = pr.x, pr.y; low = sstep((0.75 - z) / 0.6)
        lap = math.exp(-((z - 0.870) / 0.115) ** 2); knee = math.exp(-((abs(q) - 1.10) / 0.42) ** 2)
        r += lap * (0.090 * knee - 0.075 * math.exp(-(q / 0.50) ** 2)) + out                                  # the knees, the dip of the lap between them
        kx, kz = (abs(q) - 1.10) * 0.33, z - 0.885; kd = math.hypot(kx, kz); r += 0.025 * math.sin(math.atan2(kz, kx) * 7 + 0.8 * math.sin(kd * 20)) * sstep((kd - 0.03) / 0.09) * sstep((0.36 - kd) / 0.12) * (1 if z < 1.03 else 0.3)      # folds that run out from the knees
        amp = min(1, v * 3.5) * (0.008 + 0.024 * low); r += amp * (math.sin(q * 11 + 2.2 * math.sin(z * 6 + seed)) + 0.6 * math.sin(q * 19 + z * 9 + seed * 2))
        r += 0.012 * lap * math.sin((z - 0.10 * math.cos(q * 1.4)) * 62) * (1 - knee * 0.8) * max(0.0, math.cos(q))       # the cloth's swags across the lap
        if hem and v > 0.93: z += 0.30 * max(0.0, _nz.noise(_V((math.sin(q) * 6.1, math.cos(q) * 5.1, seed))) + 0.30) * (v - 0.93) / 0.07
        return (math.sin(q) * r * 1.02 - 0.120 * low ** 1.6 - 0.02 * low * math.sin(z * 9), -math.cos(q) * r * (0.86 - 0.05 * low) + 0.110 * low ** 1.5, z)
    ct_sheet(skirt, 80, 22, ROBE, None, thick=0.010, inward=(0, 0, 0.6), sharp=62)
    def strip(q0, z0, L, w, blow, seed, curl=0.05):   # a torn length of it hanging from the lap's edge, blown aside
        def P_(u, v):
            u0 = (q0 + (u - 0.5) * w * (1 - 0.45 * v) + math.pi) / (2 * math.pi); vv = min(range(NP * 4), key=lambda i: abs(ct_at(PROF, i / 4).x - z0)) / (NP * 4); a = _V(skirt(u0, vv, False, -0.014 + 0.024 * min(1, v * 6), 1.0)); o = _V((a.x, a.y, 0)).normalized()
            hold = _V(skirt(u0, min(0.99, vv + 0.14 * min(1, v * 3)), False, 0.016, 1.0)); t = min(1, v * 2.2)
            q = a.lerp(hold, t) if v < 0.45 else hold
            q = _V((q.x, q.y, z0 - L * v)); q += blow * v ** 1.6 * L + o * (0.022 + curl * math.sin(v * 5.5 + seed + u * 1.6)) * min(1, v * 3) + o * 0.013 * math.sin(u * 13 + seed) * min(1, 0.3 + v)
            if v > 0.86: q.z += 0.34 * L * max(0.0, _nz.noise(_V((u * 5.3, seed * 3.1, 1.0))) + 0.25) * (v - 0.86) / 0.14
            return tuple(q)
        return P_
    for q0, z0, L, w, blow, seed in ((-1.75, 0.885, 0.60, 0.85, _V((-0.38, 0.10, 0)), 1.0), (-2.5, 0.90, 0.72, 0.80, _V((-0.22, 0.24, 0)), 2.0), (2.12, 0.90, 0.70, 0.72, _V((-0.04, 0.24, 0)), 3.0), (1.42, 0.885, 0.50, 0.55, _V((-0.10, 0.16, 0)), 4.0), (-1.05, 0.79, 0.52, 0.55, _V((-0.30, 0.0, 0)), 5.0), (0.85, 0.79, 0.44, 0.50, _V((-0.06, 0.0, 0)), 6.0)):
        ct_sheet(strip(q0, z0, L, w, blow, seed), 9, 10, ROBE, None, thick=0.008, inward=(0, 0, z0 - L * 0.5), sharp=62)

    # ---- the trunk ----
    module("Body")
    def trunk(z, rx, yf, yb, cy=0.0, n=26, sq=0.95): return ct_hoop(z, rx, yf, yb, n=n, cy=cy, sq=sq)
    ct_loft([trunk(*r) for r in ((1.03, 0.110, 0.030, 0.085, 0.01), (1.10, 0.105, 0.012, 0.085, 0.01), (1.17, 0.112, 0.030, 0.090, 0.01), (1.23, 0.132, 0.092, 0.096, 0.0), (1.32, 0.146, 0.104, 0.100, 0.0), (1.42, 0.144, 0.094, 0.098, 0.0), (1.50, 0.115, 0.066, 0.082, 0.005), (1.55, 0.060, 0.045, 0.060, 0.005))], RAW, "chest", sharp=70, worn=False)
    def side(z):   # the cage's half width and depths at a height
        rows = ((1.17, 0.118, 0.080, 0.094), (1.23, 0.139, 0.104, 0.102), (1.32, 0.153, 0.114, 0.106), (1.42, 0.150, 0.103, 0.104), (1.50, 0.118, 0.074, 0.088), (1.56, 0.07, 0.05, 0.062))
        for a, b in zip(rows, rows[1:]):
            if z <= b[0]: t = max(0.0, (z - a[0]) / (b[0] - a[0])); return [a[i] + (b[i] - a[i]) * t for i in (1, 2, 3)]
        return rows[-1][1:]
    for x in (1, -1):
        for i in range(8):   # ribs: from the spine round the flank, down and forward to the breastbone; the lowest two stop short
            zb = 1.500 - i * 0.036; drop = 0.030 + 0.011 * i; end = (0.14, 0.14, 0.14, 0.15, 0.18, 0.30, 0.55, 0.95)[i]; pts = []
            for t in (0.0, 0.16, 0.33, 0.5, 0.67, 0.84, 1.0):
                q = math.pi - 0.10 - (math.pi - 0.10 - end) * t; z = zb - drop * math.sin(min(1.0, t * 1.25) * math.pi / 2) * 1.5 + (0.030 * max(0, t - 0.7) / 0.3 * (1 if i < 6 else 0)); w, f, b = side(z)
                pts.append(_V((x * w * math.sin(q), -(f if math.cos(q) > 0 else b) * math.cos(q), z)))
            ct_tube(pts, [0.010, 0.0125, 0.0125, 0.0120, 0.0120, 0.0115, 0.0085], SKIN, "chest", 6, 2, flat=1.35)
        ct_tube([_V((0.008 * x, -0.066, 1.515)), _V((0.075 * x, -0.075, 1.535)), _V((0.150 * x, -0.020, 1.535)), _V((0.185 * x, 0.02, 1.530))], [0.015, 0.012, 0.014, 0.012], SKIN, "chest", 7, 4)                             # collarbone
        ct_tube([_V((0.030 * x, -0.098, 1.445)), _V((0.090 * x, -0.105, 1.435)), _V((0.150 * x, -0.060, 1.455)), _V((0.190 * x, 0.005, 1.500))], [0.010, 0.030, 0.030, 0.020], SKIN, "chest", 9, 4, flat=0.55)             # a wasted breast
        ct_tube([_V((0.018 * x, 0.030, 1.640)), _V((0.055 * x, 0.045, 1.585)), _V((0.120 * x, 0.045, 1.555)), _V((0.185 * x, 0.030, 1.535))], [0.018, 0.028, 0.026, 0.020], SKIN, "chest", 8, 4)                             # neck to shoulder
        ct_sheet(lambda u, v, x=x: (x * (0.045 + 0.115 * u * (1 - 0.55 * v)), 0.098 + 0.026 * math.sin(math.pi * u) - 0.030 * u * u, 1.520 - 0.190 * v - 0.02 * u), 6, 7, SKIN, "chest", thick=0.014, inward=(0, 0, 1.42), sharp=60, worn=False)   # shoulder blade
        ct_tube([_V((0.045 * x, 0.108, 1.495)), _V((0.110 * x, 0.120, 1.505)), _V((0.175 * x, 0.065, 1.525))], [0.008, 0.012, 0.010], SKIN, "chest", 6, 4)
        ct_tube([_V((0.165 * x, 0.030, 1.510)), _V((0.178 * x, 0.040, 1.420)), _V((0.168 * x, 0.015, 1.330)), _V((0.135 * x, 0.030, 1.215)), _V((0.105 * x, 0.045, 1.110))], [0.030, 0.034, 0.034, 0.018, 0.010], SKIN, "chest", 9, 4)     # the flank its lower arms grow from
        ct_tube([_V((0.105 * x, -0.030, 1.185)), _V((0.098 * x, -0.050, 1.120)), _V((0.112 * x, -0.055, 1.050))], [0.012, 0.016, 0.020], SKIN, "chest", 7, 4)                                                            # the torn wall of the belly
        ct_tube([_V((0.090 * x, 0.060, 1.215)), _V((0.050 * x, 0.082, 1.120)), _V((0.060 * x, 0.085, 1.040))], [0.020, 0.026, 0.026], SKIN, "chest", 8, 4)
    ct_tube([_V((0, -0.074, 1.520)), _V((0, -0.105, 1.44)), _V((0, -0.120, 1.34)), _V((0, -0.116, 1.275))], [0.015, 0.014, 0.015, 0.006], SKIN, "chest", 7, 4)      # breastbone
    for i in range(15):   # the spine's knobs
        z = 1.620 - i * 0.040; y = 0.062 + 0.050 * sstep((1.62 - z) / 0.12) - 0.018 * sstep((1.25 - z) / 0.1); c = _V((0, y, z)); ct_tube([c - _V((0, 0.02, -0.004)), c + _V((0, 0.006, 0)), c + _V((0, 0.024, -0.012))], [0.018, 0.015, 0.005], SKIN, "chest", 6, 2)
    ct_tube([_V((0, 0.02, 1.52)), _V((0, 0.012, 1.600)), _V((0, -0.010, 1.685))], [0.052, 0.033, 0.034], SKIN, "chest+head", 10, 4, bumps=lambda j, q: 1 + 0.10 * math.sin(q * 5))
    # what has come out of it
    path = [(0.045, -0.045, 1.215), (-0.050, -0.075, 1.200), (-0.078, -0.080, 1.165), (-0.020, -0.105, 1.158), (0.055, -0.100, 1.165), (0.082, -0.092, 1.130), (0.030, -0.122, 1.118), (-0.045, -0.118, 1.122), (-0.085, -0.105, 1.085), (-0.030, -0.140, 1.072), (0.040, -0.142, 1.080), (0.088, -0.125, 1.045), (0.050, -0.205, 1.012),
            (-0.020, -0.225, 1.018), (-0.070, -0.250, 0.985), (-0.040, -0.278, 0.940), (0.025, -0.280, 0.945), (0.052, -0.284, 0.900), (0.020, -0.278, 0.850), (-0.030, -0.284, 0.845), (-0.042, -0.298, 0.790), (-0.005, -0.302, 0.745), (0.022, -0.300, 0.700)]
    girth = [0.022] + [0.0255] * 14 + [0.024, 0.023, 0.022, 0.021, 0.020, 0.018, 0.015, 0.006]; lumps = lambda j, q: 1 + 0.085 * math.sin(j * 1.9) + 0.05 * math.sin(q * 3 + j)
    ct_tube(path[:14], girth[:14], GUT, "chest+pelvis", 8, 4, bumps=lumps)
    module("Robe"); ct_tube(path[12:], girth[12:], GUT, None, 8, 4, bumps=lumps); module("Body")      # what hangs over the sash swings with the robe
    ct_tube([(0.075, -0.050, 1.195), (0.100, -0.080, 1.160), (0.045, -0.085, 1.190), (0.0, -0.070, 1.175), (-0.095, -0.060, 1.130), (-0.060, -0.080, 1.055)], [0.018] * 6, GUT, "chest+pelvis", 8, 4)

    # ---- six arms ----
    pose = {}
    for s in ("L", "R"):
        sc_arm(J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"], SKIN, (f"upperarm.{s}", f"lowerarm.{s}")); ct_fist(s, SKIN, f"lowerarm.{s}", 0.80, claws=CLAW)
    for k, sh, el, wr in (("sword", (-0.172, 0.030, 1.505), (-0.415, 0.075, 1.500), (-0.585, -0.030, 1.735)), ("hook", (-0.178, 0.055, 1.415), (-0.430, 0.120, 1.290), (-0.695, 0.000, 1.330)),
                          ("sign", (0.172, 0.030, 1.505), (0.400, 0.070, 1.545), (0.465, -0.020, 1.850)), ("slab", (0.178, 0.055, 1.415), (0.420, 0.120, 1.245), (0.640, -0.060, 1.215))):
        pose[k] = [_V(v) for v in (sh, el, wr)]; sc_arm(*pose[k], SKIN, ("chest", "chest"))
    fold = (1.0, 1.0, 1.0, 1.0)
    w = pose["sword"]; dS = (w[2] - w[1]).normalized(); hS = sc_hand(w[2], _V((-0.45, -0.35, 0.55)), _V((-0.5, -0.1, -0.6)), SKIN, CLAW, "chest", fold)
    w = pose["hook"]; hH = sc_hand(w[2], _V((-1, -0.25, 0.10)), _V((0, 0.2, 1)), SKIN, CLAW, "chest", (0.8, 0.9, 1.0, 1.0))
    w = pose["sign"]; sc_hand(w[2], _V((0.10, -0.05, 1)), _V((0.1, 1, 0.05)), SKIN, CLAW, "chest", (0.0, 0.95, 1.0, 1.0), side=1, thumb=1.0)
    w = pose["slab"]; hT = sc_hand(w[2], _V((0.55, -0.60, 0.10)), _V((0, 0, -1)), SKIN, CLAW, "chest", (0.45, 0.45, 0.45, 0.45), thumb=0.3)
    for k, t in (("sword", 0.86), ("hook", 0.86), ("sign", 0.86), ("slab", 0.84)):   # an iron cuff on each, a ring of chain left on it
        el, wr = pose[k][1:]; ct_turned(el.lerp(wr, t - 0.05), el.lerp(wr, t + 0.05), [(0, 0.029), (0.004, 0.033), (0.024, 0.033), (0.028, 0.029)], IRON, "chest", 12, sharp=40)
    for s in ("L", "R"): el, wr = J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ct_turned(el.lerp(wr, 0.76), wr, [(0, 0.029), (0.004, 0.033), (0.024, 0.033), (0.028, 0.029)], IRON, f"lowerarm.{s}", 12, sharp=40)

    # ---- what the four hold ----
    module("Chest")
    U = _V((-0.10, -0.06, 1)).normalized(); A = _V((1, 0, 0)); A = (A - U * A.dot(U)).normalized(); N = U.cross(A)        # the sword: its line, its breadth, its flat
    pt = lambda x, t, y=0.0: hS + A * x + U * t + N * y
    ct_turned(pt(0, -0.085), pt(0, 0.075), [(0, 0.012), (0.01, 0.013), (0.08, 0.015), (0.16, 0.012)], STRAP, "chest", 10); ct_turned(pt(0, -0.115), pt(0, -0.08), [(0, 0.004), (0.006, 0.017), (0.022, 0.021), (0.034, 0.010)], GOLD, "chest", 10)
    ct_tube([pt(-0.125, 0.125), pt(-0.085, 0.085), pt(0, 0.078), pt(0.085, 0.085), pt(0.125, 0.125)], [0.005, 0.011, 0.016, 0.011, 0.005], GOLD, "chest", 8, 4)
    rows = [(0.075, 0.028), (0.14, 0.026), (0.28, 0.029), (0.43, 0.034), (0.51, 0.032), (0.575, 0.018), (0.625, 0.001)]
    BLADE = ct_mat(ct_plate("steel", rust=0.05, mud=0)); ct_loft([[pt(-w_, t), pt(-w_ * 0.4, t, -0.0065), pt(w_ * 0.4, t, -0.0065), pt(w_, t), pt(w_ * 0.4, t, 0.0065), pt(-w_ * 0.4, t, 0.0065)] for t, w_ in rows], BLADE, "chest", sharp=20)
    FIRES = ct_mat(sc_fire(pt(0.0, 0.0), 0.11, -A))
    for i in range(8):
        t = 0.12 + i * 0.054; sc_flame(pt(-0.012, t), -A * 0.62 + U * 0.80 + N * 0.10 * math.sin(i * 2.1), 0.150 + 0.040 * math.sin(i * 1.7 + 1), 0.030, FIRES, "chest", U * 0.45, i + 0.6, across=A * 0.8 + U * 0.6, flat=0.36)
    for i in range(4): sc_flame(pt(0.014, 0.17 + i * 0.105), A * 0.45 + U * 0.9, 0.075 + 0.02 * (i % 2), 0.015, FIRES, "chest", U * 0.3, i + 2.2, across=A)
    # the crescent: a moon of iron, held by the grip across its middle, its horns outward
    o = hH + _V((-0.085, -0.02, 0.0)); X_ = _V((-1, -0.10, 0.12)).normalized(); Z_ = _V((0.12, -0.12, 1)).normalized(); Z_ = (Z_ - X_ * Z_.dot(X_)).normalized(); Y_ = X_.cross(Z_); rings = []
    for i in range(23):
        t = i / 22; a = math.radians(-148 + 296 * t) + math.pi; w_ = 0.034 * math.sin(math.pi * t) ** 0.7 + 0.0008; R0 = 0.118 + w_ * 0.35; dr = X_ * math.cos(a) + Z_ * math.sin(a); c = o + X_ * 0.0 + dr * R0
        rings.append([c + dr * w_ * 0.65, c + Y_ * 0.007 * min(1, w_ * 60), c - dr * w_ * 0.65, c - Y_ * 0.007 * min(1, w_ * 60)])
    ct_loft(rings, BLADE, "chest", sharp=20)
    ct_tube([hH + Z_ * -0.060, hH, hH + Z_ * 0.060], [0.012, 0.013, 0.012], STRAP, "chest", 8, 3)
    for sg in (-1, 1): ct_tube([hH + Z_ * 0.056 * sg, hH + Z_ * 0.072 * sg - X_ * 0.004, o - X_ * 0.098 + Z_ * 0.078 * sg], [0.014, 0.012, 0.008], GOLD, "chest", 7, 3)
    # the slab: a weathered stone with a round head, the sign cut in it and alight
    cT = hT + _V((0.035, -0.012, 0.205)); XT = _V((0.96, 0.28, -0.05)).normalized(); ZT = _V((0.10, 0.10, 1)); ZT = (ZT - XT * ZT.dot(XT)).normalized(); YT = XT.cross(ZT)      # YT: out of its face, towards who reads it
    def slab(p, n, ao, e):
        C = CT_C; q = p - cT; x, z = q.dot(XT) / 0.105, q.dot(ZT) / 0.105; front = n.dot(YT) > 0.6
        if front:
            ring = abs(math.hypot(x, z - 0.72) - 0.36); gapd = z - 0.72 < -0.16 and abs(x) < 0.22       # an open ring, a stroke falling from its heart, two bars each shorter than the last, one hooked; three pits
            on = (ring < 0.055 and not gapd) or (abs(x) < 0.055 and -1.15 < z < 0.80) or (abs(z + 0.05 - 0.35 * abs(x)) < 0.055 and abs(x) < 0.62) or (abs(z + 0.50 - 0.35 * abs(x)) < 0.055 and abs(x) < 0.42) \
                or (abs(math.hypot(x - 0.24, z + 1.10) - 0.24) < 0.055 and z < -1.08) or min(math.hypot(x + 0.52, z + 0.95), math.hypot(x + 0.36, z + 1.22), math.hypot(x - 0.62, z + 0.62)) < 0.075
            if on: return (*(C["emberl"] if _nz.noise(p * 60) > 0.15 else C["ember"]), 1.0)
            if 0.80 < abs(x) < 0.85 or (z > 0.35 and abs(math.hypot(x, z - 0.42) - 0.83) < 0.03): return psx_lit(C["marbled"], n, ao, p=p)
        if e < 0.004 + 0.004 * _nz.noise(p * 50): return psx_lit(C["marblel"], n, ao, p=p)
        g = _nz.noise(p * 22) + 0.5 * _nz.noise(p * 70); s = n.dot(PSX_LIGHT)
        if abs(_nz.noise(p * 9 + _V((4, 2, 8)))) < 0.02: return psx_lit(C["marbled"], n, ao, p=p)
        return psx_lit(C["marbled"] if g > 0.58 or ao < 0.4 else (C["marblel"] if s > 0.55 and g < -0.35 else C["marble"]), n, max(ao, 0.6), p=p)
    SLAB = ct_mat(slab); edge = [(-0.100, -0.165), (-0.035, -0.170), (0.045, -0.162), (0.102, -0.168), (0.106, -0.05), (0.104, 0.060)] + [(0.103 * math.cos(a), 0.062 + 0.106 * math.sin(a)) for a in (math.pi * i / 10 for i in range(1, 10))] + [(-0.104, 0.060), (-0.108, 0.01), (-0.097, -0.02), (-0.105, -0.06)]
    ct_loft([[cT + XT * x * k + ZT * z * k + YT * y for x, z in edge] for y, k in ((-0.022, 0.94), (-0.016, 1.0), (0.016, 1.0), (0.022, 0.94))], SLAB, "chest", sharp=34)

    # ---- the sash (the seat's colour), its girdle ----
    module("Hip")
    def hoop(z, k, wob=0.0, n=30): return [_V((math.sin(q) * k, -math.cos(q) * k * 0.84 + 0.0, z + wob * math.cos(q))) for q in (2 * math.pi * i / n for i in range(n))]
    for z, k in ((1.030, 0.172), (1.052, 0.160)): ct_bead(hoop(z, k, -0.018), 0.0095, GOLD if z > 1.04 else STRAP, "pelvis", sides=7)
    def sash(u, v):
        q = 2 * math.pi * u; k = 0.150 + 0.030 * v + 0.007 * math.sin(v * 9 + q * 2); return (math.sin(q) * k, -math.cos(q) * k * 0.84, 1.098 - 0.062 * v - 0.016 * math.cos(q) + 0.006 * math.sin(q * 3))
    ct_sheet(sash, 36, 5, "accentcloth", "pelvis", thick=0.012, inward=(0, 0, 1.06), sharp=70)
    def tail(q0, z0, L, w, blow, seed):
        def P_(u, v):
            z = z0 - L * v; qq = q0 + (u - 0.5) * w; i = min(range(NP * 4), key=lambda i: abs(ct_at(PROF, i / 4).x - z)); a = _V(skirt((qq + math.pi) / (2 * math.pi), i / (NP * 4), False, 0.040, 1.0)); lo = max(0.0, 0.80 - z)
            r_ = _V((a.x, a.y, 0)).normalized()
            p_ = a + r_ * (0.012 * math.sin(u * 11 + v * 3 + seed) + 0.03 * lo) + blow * lo * 0.25; p_.z = z
            if v > 0.99: p_.z += 0.16 * abs(_nz.noise(_V((u * 5, seed, 2))))
            return tuple(p_)
        return P_
    for q0, z0, L, w, blow, seed in ((0.0, 1.055, 0.74, 0.62, _V((-0.10, 0, 0)), 1.0), (math.pi * 0.93, 1.06, 0.80, 0.80, _V((-0.12, 0.1, 0)), 2.0)): ct_sheet(tail(q0, z0, L, w, blow, seed), 12, 18, "accentcloth", None, thick=0.009, inward=(0, 0, 0.7), sharp=62)

    # ---- the head ----
    module("Helmet"); hc = _V((0, -0.050, 1.745)); X, U_, F = _V((1, 0, 0)), _V((0, 0.16, 1)).normalized(), _V((0, -1, 0.16)).normalized()
    sc_skull(hc, X, U_, F, 1.06, ct_mat(sc_skull_paint(hc, X, U_, F, 1.06, eyes=True, gape=0.012)), None, n=34, rows=28, gape=0.012)
    for x in (-1, 1):   # two horns that close to a broken ring
        pts = [hc + X * x * a + U_ * u + F * f for a, u, f in ((0.040, 0.050, -0.02), (0.105, 0.070, -0.02), (0.205, 0.115, -0.02), (0.272, 0.225, -0.005), (0.268, 0.350, 0.02), (0.200, 0.455, 0.045), (0.105, 0.505, 0.055))]
        ct_horn(pts, 0.043, None, None, 10, 22, 4, power=0.62)
        for i, j in ((1, 0.047), (2, 0.0425)): d = (pts[i + 1] - pts[i - 1]).normalized(); ct_turned(pts[i] - d * 0.012, pts[i] + d * 0.012, [(0, j - 0.006), (0.004, j), (0.020, j), (0.024, j - 0.006)], GOLD, None, 14, sharp=40)
    # the triangle, point down, on two chains from the horns
    tc = hc + U_ * 0.262 + F * 0.035; tri = [tc + X * 0.082 + U_ * 0.052, tc - X * 0.082 + U_ * 0.052, tc - U_ * 0.092]; HOT = ct_mat(ct_glow(2.2))
    for a, b in zip(tri, tri[1:] + tri[:1]):
        d = (b - a).normalized(); ct_loft([[p + (F * f + d.cross(F) * g_) for f, g_ in ((0.010, 0.010), (0.010, -0.010), (-0.010, -0.010), (-0.010, 0.010))] for p in (a - d * 0.012, b + d * 0.012)], IRON, None, sharp=30)
        q0, q1 = a.lerp(tc, 0.26), b.lerp(tc, 0.26); ct_tube([q0, q1], [0.0055, 0.0055], HOT, None, 5, 2)
    for x, c in ((1, tri[0]), (-1, tri[1])): ct_chain([c + X * x * 0.006, hc + X * x * 0.160 + U_ * 0.318, hc + X * x * 0.250 + U_ * 0.345 + F * 0.010], 0.0062, IRON, None)
    MANE = ct_mat(sc_fire(hc + U_ * 0.02 - F * 0.03, 0.42, (U_ - F * 0.25).normalized()))
    for i in range(26):   # the mane: from the brow over the crown and down the nape, every other tongue turned edge on
        a = (i * 0.618 % 1.0) * 2 - 1; back = i / 25; b = hc + X * a * 0.056 + U_ * (0.090 - 0.120 * max(0, back - 0.45) - 0.030 * a * a) + F * (0.022 - 0.085 * back)
        way = U_ * (1.0 - 0.40 * back) + X * a * 0.40 - F * (0.05 + 0.70 * back); L = (0.33 - 0.11 * abs(a) - 0.09 * back) * (1 + 0.20 * math.sin(i * 2.9))
        sc_flame(b, way, L, 0.046 - 0.010 * back, MANE, None, U_ * 0.30, i * 1.3 + 0.4, across=X if i % 3 else F * 0.8 + X * 0.6)

    # ---- the skulls it hangs over: each on one leg's bone, so that none is pulled about ----
    module("Limbs")
    for i, (x, y, z, yaw, tilt, roll, k) in enumerate(((-0.215, -0.160, 0.066, -24, 6, 5, 1.00), (-0.030, -0.215, 0.068, 10, 4, -4, 1.08), (0.150, -0.135, 0.062, 38, 8, 8, 0.96), (0.130, 0.085, 0.064, 128, 4, -8, 1.02), (-0.090, 0.215, 0.066, 188, 6, 4, 1.04), (-0.300, 0.060, 0.062, -100, 5, 6, 0.94),
                                                         (-0.125, -0.085, 0.160, -8, 14, 20, 0.98), (0.045, -0.070, 0.165, 20, 12, -14, 1.00), (-0.060, 0.080, 0.165, 170, 10, 12, 1.00), (-0.205, 0.190, 0.060, 215, 5, -24, 0.90))):
        R = Euler((math.radians(tilt), math.radians(roll), math.radians(yaw))).to_matrix(); x_, u_, f_ = R @ _V((1, 0, 0)), R @ _V((0, 0, 1)), R @ _V((0, -1, 0)); c = _V((x, y, z + 0.004))
        sc_skull(c, x_, u_, f_, k, ct_mat(sc_skull_paint(c, x_, u_, f_, k)), "lowerleg.L" if x > -0.08 else "lowerleg.R", n=18, jaw=False)

    # ---- in its two free hands: the dagger, the pouch ----
    module("Weapon"); s = "R"; f, d = FISTS[s]; g = _V((-0.25, -0.80, 0.45)).normalized(); f = f + _V((0, 0, -0.004))
    ct_turned(f - g * 0.065, f + g * 0.055, [(0, 0.013), (0.012, 0.010), (0.06, 0.0125), (0.12, 0.010)], STRAP, None, 8); a = g.cross(Z3).normalized(); n = g.cross(a)
    ct_tube([f + g * 0.058 - a * 0.050, f + g * 0.054, f + g * 0.058 + a * 0.050], [0.006, 0.011, 0.006], GOLD, None, 7, 3)
    ct_loft([[f + g * t + a * w_ , f + g * t + n * 0.006, f + g * t - a * w_, f + g * t - n * 0.006] for t, w_ in ((0.055, 0.020), (0.12, 0.024), (0.20, 0.015), (0.265, 0.001))], BLADE, None, sharp=20)
    module("Weapon2"); f, d = FISTS["L"]
    ct_chain([f + _V((0, -0.01, 0.01)), f + _V((0.004, -0.018, -0.085))], 0.0068, IRON, None); t = f + _V((0.004, -0.018, -0.085))
    ct_tube([t + Z3 * 0.022, t - Z3 * 0.004, t - Z3 * 0.030, t - Z3 * 0.075, t - Z3 * 0.120, t - Z3 * 0.142], [0.030, 0.017, 0.040, 0.060, 0.050, 0.012], STRAP, None, 14, 4, bumps=lambda j, q: 1 + 0.10 * math.sin(q * 5 + j * 0.2)); ct_bead([t - Z3 * 0.004 + _V((math.sin(q), math.cos(q), 0)) * 0.020 for q in (2 * math.pi * i / 10 for i in range(10))], 0.006, GOLD, None)


if os.environ.get("SC_LOOK"):   # the shapes alone, in seconds (no textures, no bones)
    _made = sorcerer
    def sorcerer():
        _made(); bpy.ops.object.select_all(action="DESELECT")
        for k, parts in MODULES.items():
            if not parts: continue
            for o in parts: o.select_set(True)
            bpy.context.view_layer.objects.active = parts[0]; bpy.ops.object.join(); j = parts[0]; j.name = k; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); j.select_set(False)
            j.data.materials.clear(); print("LOOK", k, sum(len(f.vertices) - 2 for f in j.data.polygons), flush=True)
        for o in list(scn.objects):
            if o.name not in MODULES: bpy.data.objects.remove(o)
        top = max(v.co.z for o in scn.objects for v in o.data.vertices); print("LOOK top", top)
        for o in scn.objects: o.scale = (1.2 / top,) * 3
        bpy.ops.export_scene.gltf(filepath=os.environ["SC_LOOK"], export_format="GLB"); os._exit(0)


def ct_at(line, f): i = min(len(line) - 2, int(f)); return line[i].lerp(line[i + 1], f - i)


COURT["sorcerer"] = sorcerer; RAGDOLL.add("sorcerer")
