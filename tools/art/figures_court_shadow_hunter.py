# The Shadow Hunter, reworked on the owner's references as cues only (2026-12-25), and the parts made for it (sh_...). Run by
# figures_court.py, with its parts at hand. No emblem or face here is taken from anywhere.
SH_SKULLS = []   # (middle, across, up, forward, radius) of each skull, for its paint


def sh_raw(tone="raw", tendon=0.5, wet=1.0):   # flayed muscle: strands along it, pale tendons, black between them
    def f(p, n, ao, e):
        C = CT_C; s = n.dot(PSX_LIGHT) + 0.1 * _nz.noise(p * 22); g = _nz.noise(_V((p.x * 30, p.y * 30, p.z * 6.5))); h = _nz.noise(_V((p.x * 44, p.y * 44, p.z * 9)) + _V((4, 1, 7)))
        if abs(g) < 0.045 or ao < 0.36: return psx_lit(C[tone + "d"].lerp(C["ink"], 0.35), n, max(ao, 0.5), p=p)
        if h > 0.62 - 0.22 * tendon: return psx_lit(C[tone + "p"] if s > 0.1 else C[tone + "l"], n, ao, metal=wet > 0.5 and s > 0.4, p=p)
        return psx_lit(C[tone + "l"] if s > 0.55 else (C[tone] if s > -0.15 else C[tone + "d"]), n, max(ao, 0.5), metal=wet > 0.5 and s > 0.62, p=p)
    return f


def sh_sinew(pts, radii, m, bone, strands=5, twist=1.6, sub=4, sides=9, seed=0.0, thick=0.36):   # an arm of ropes: a core, and strands wound along it
    line = ct_tube(pts, [r * 0.86 for r in radii], m, bone, sides, sub); rs = ct_line([(r, 0, 0) for r in radii], sub); side = None; fr = []
    for i, p in enumerate(line):
        d = (line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized()
        if side is None: side = d.orthogonal()
        side = (side - d * side.dot(d)).normalized(); fr.append((side.copy(), side.cross(d)))
    N = len(line) - 1
    for k in range(strands):
        a0 = 2 * math.pi * k / strands + seed; tw = twist * (1 + 0.5 * math.sin(k * 2.1 + seed)); path = []
        for i, p in enumerate(line):
            a = a0 + tw * i / N; u, w = fr[i]; path.append(p + (u * math.cos(a) + w * math.sin(a)) * rs[i].x * (0.80 + 0.10 * math.sin(i * 1.3 + k)))
        ct_tube(path, [rs[i].x * thick * (0.75 + 0.35 * math.sin(math.pi * i / N)) for i in range(N + 1)], m, bone, 5, 1)
    return line


def sh_skullmat(tone="bone"):
    base = ct_bone(tone)
    def f(p, n, ao, e):
        c, X, U, F, r = min(SH_SKULLS, key=lambda k: (k[0] - p).length_squared); q = (p - c) / r; a, u, w = abs(q.dot(X)), q.dot(U), q.dot(F); C = CT_C
        if w > 0.25:
            if math.hypot(a - 0.36, u - 0.02) < 0.235: return C["ink"]
            if a < 0.13 * (0.15 - u) / 0.3 + 0.03 and -0.32 < u < -0.12: return C["ink"]
            if -0.70 < u < -0.50 and a < 0.42: return C["ink"] if abs(u + 0.6) < 0.025 or (a * 9) % 1 < 0.25 else psx_lit(C[tone + "l"], n, ao, p=p)
        return base(p, n, ao, e)
    return f


def sh_skull(c, r, F, m, bone=None, U=Z3, n=12):
    F = F.normalized(); X = U.cross(F).normalized(); U = F.cross(X); SH_SKULLS.append((c, X, U, F, r))
    ct_skull(c, X, U, F, [(z * r, w * r, a * r, b * r, y * r) for z, w, a, b, y in ((-0.92, 0.26, 0.30, 0.10, 0.45), (-0.74, 0.40, 0.42, 0.22, 0.42), (-0.42, 0.50, 0.55, 0.42, 0.30), (-0.22, 0.68, 0.80, 0.72, 0.06), (0.08, 0.74, 0.84, 0.90, 0), (0.42, 0.78, 0.86, 0.98, -0.02), (0.78, 0.55, 0.58, 0.72, -0.05), (0.98, 0.20, 0.2, 0.25, -0.05))], m, bone, n)


def sh_disc(c, n, R, m, rim, bone, seg=18):   # a round boss
    n = n.normalized(); ct_turned(c, c + n, [(-0.004, R * 0.9), (0.0, R), (0.014, R), (0.017, R * 0.86), (0.013, R * 0.80), (0.022, R * 0.52), (0.030, R * 0.42), (0.027, R * 0.34), (0.050, R * 0.16), (0.055, 0.002)], m, bone, seg)
    u = n.orthogonal().normalized(); w = n.cross(u); ct_studs([(c + (u * math.cos(q) + w * math.sin(q)) * R * 0.66 + n * 0.017, n) for q in (2 * math.pi * i / 8 for i in range(8))], rim, bone, R * 0.085)


def sh_front(x, z, back=False, y0=0.12):   # where the skin is, seen from the front (or the back)
    s = 1 if back else -1; h = CT_BODY["tree"].ray_cast(_V((x, s * 0.9, z)), _V((0, -s, 0)), 1.2); return h[0].y if h[0] is not None else s * y0


SH_EYES = []


def sh_eye(tone="ivoryk"):
    def f(p, n, ao, e):
        C = CT_C; c, F, r = min(SH_EYES, key=lambda k: (k[0] - p).length_squared); q = (p - c).normalized().dot(F)
        if q > 0.955: return C["ink"]
        if q > 0.80: return (*C["emberl"], 1.0) if q > 0.86 else C["ember"].lerp(C["ink"], 0.35)
        return psx_lit(C["bonel"] if _nz.noise(p * 60) > -0.2 else C["blood"].lerp(C["bone"], 0.5), n, ao, metal=True, p=p)
    return f


def sh_set_eye(c, F, r, eye, lid, bone=None):
    F = F.normalized(); SH_EYES.append((c, F, r)); u = F.orthogonal().normalized(); u = (Z3 - F * Z3.dot(F)).normalized() if abs(F.z) < 0.9 else u; w = F.cross(u)
    ct_turned(c - F * r * 0.3, c + F * r, [(0, r * 0.95), (r * 0.5, r * 0.98), (r * 0.9, r * 0.72), (r * 1.15, r * 0.35), (r * 1.25, r * 0.02)], eye, bone, 10)
    ring = [c + (w * math.cos(q) * 1.45 + u * math.sin(q) * 0.80) * r + F * r * 0.42 for q in (2 * math.pi * i / 12 for i in range(13))]; ct_tube(ring, [r * 0.30] * 13, lid, bone, 5, 1)


def shadow_hunter():
    # Shadow Hunter (32 mm): it hides its face from everyone. A tall smooth hood of flesh, shut; a pale ridged mantle with thorns; a cloak that is
    # alive, eyes open in its lining; black armour cast as muscle; mail and chains from the belt. Its left arm has grown into a bow, the arrow
    # with it, a barbed bone on a string of sinew: that is the weapon it always has, so the page draws no other bow in that hand (loadout.ts, grown).
    global DENSITY_OF; DENSITY_OF = 720   # (its cloak alone is as big as a man: a file for a phone to fetch)
    ct_begin(tex=640, steell="8c8e92", steeld="2c2d30", raw="5c1a19", rawd="260a0b", rawl="8a322d", rawp="c08472", pale="b08a80", paled="5e3a38", palel="d8bcae", ivoryk="6a5c4c", ivorykd="2a221c", ivorykl="b8a888", chain="55504a", chaind="1f1c1a", chainl="8c867c")
    RAW, PALE, PLATE, IRON, GOLD, CHAIN, STRAP, DARK, BONE = ct_mat(sh_raw()), ct_mat(ct_flesh("pale", blood=0.10, veins=0.9)), ct_mat(ct_plate(rust=0.05, wear=1.2)), ct_mat(ct_metal("steel")), ct_mat(ct_metal()), ct_mat(ct_metal("chain")), ct_mat(ct_strap), ct_mat(ct_dark), ct_mat(ct_bone())
    SH_SKULLS.clear(); SH_EYES.clear(); SKULL, EYE = ct_mat(sh_skullmat()), ct_mat(sh_eye())
    def pose(r):
        legs(r, L=(0.13, -0.13, 22), R=(-0.14, 0.13, 28), drop=0.02)
        human.aim(r, "spine03", P(0.0, -0.02, 1.4)); human.aim(r, "neck01", P(0.02, -0.06, 1.60))
        human.reach(r, "L", P(0.40, -0.17, 1.43), P(0.58, -0.36, 1.45)); human.reach(r, "R", P(-0.31, 0.05, 1.14), P(-0.36, -0.12, 0.93))
    def thew(p, n, part): return p + n * (0.004 if part != "torso" else 0.007)
    ct_man(pose, "male-young-maxmuscle-minweight", 3600, {"foot": RAW, "shin": PLATE, "thigh": PLATE, "torso": PLATE, "hand": RAW}, thew)
    J = JOINTS; G = GROUND; N = NECK; H = HIPS; TOE = {"L": _V((0.37, -1, 0)).normalized(), "R": _V((-0.48, -1, 0)).normalized()}
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; toe = TOE[s]; up, lo = f"upperleg.{s}", f"lowerleg.{s}"
        o = _V((an.x, an.y, G)); tr = toe.cross(Z3).normalized(); FT = lambda y, a=0.0, z=0.0, o=o, toe=toe, tr=tr: o + toe * y + tr * a + Z3 * z   # bare feet: a high instep, a heel, four long toes
        ct_loft([[FT(y, w_ * math.copysign(abs(math.cos(q)) ** 0.8, math.cos(q)), h_ * max(0.0, math.sin(q)) ** 0.8) for q in (math.pi * i / 11 for i in range(12))] for y, w_, h_ in ((-0.085, 0.018, 0.030), (-0.075, 0.034, 0.055), (-0.040, 0.040, 0.105), (0.0, 0.040, 0.112), (0.045, 0.043, 0.080), (0.090, 0.048, 0.050), (0.115, 0.044, 0.030))], RAW, lo, sharp=60)
        for i, k in ((-1.5, 0.85), (-0.5, 1.0), (0.5, 0.97), (1.5, 0.8)):
            a0 = i * 0.022; f_ = 1 + 0.16 * i * 0.0; ct_tube([FT(0.045, a0 * 0.7, 0.060), FT(0.095, a0, 0.044), FT(0.130 * f_, a0 * 1.25, 0.034), FT(0.095 + 0.062 * k, a0 * 1.4, 0.016)], [0.013, 0.0155, 0.0145, 0.012], RAW, lo, 7, 3)
            ct_horn([FT(0.090 + 0.062 * k, a0 * 1.4, 0.022), FT(0.120 + 0.062 * k, a0 * 1.5, 0.026), FT(0.143 + 0.066 * k, a0 * 1.55, 0.004)], 0.0115, None, lo, 6, 4, 3, colour="ivoryk")
        ct_loft([[p + (toe * 0.020 * max(0, math.cos(2 * math.pi * i / 22)) ** 6) for i, p in enumerate(rg)] for rg in ct_fitted(kn, an, [(0.10, -0.004), (0.10, 0.012), (0.14, 0.016), (0.45, 0.011), (0.82, 0.010), (0.88, 0.016), (0.88, -0.004)], 0.003, front=toe)], PLATE, lo)
        ct_loft(ct_fitted(hip, kn, [(0.42, -0.004), (0.42, 0.010), (0.46, 0.013), (0.84, 0.011), (0.87, 0.015), (0.87, -0.004)], 0.003, front=toe), PLATE, up)
        kf = (toe + Z3 * 0.12).normalized(); c = kn + kf * 0.036; ct_turned(c, c + kf, [(-0.03, 0.062), (0.0, 0.066), (0.022, 0.050), (0.036, 0.018), (0.038, 0.004)], PLATE, f"{up}+{lo}", 12, Z3, beak=0.7)
        d, sd, f = ct_frame(kn, an, toe)
    el, wr = J["lowerarm01.R"], J["wrist.R"]; F_ = (wr - el).length   # the right arm: bare, rings of iron wound up the forearm
    d_, s_, f_ = ct_frame(el, wr); p = []
    for i in range(6 * 14 + 1): q = 2 * math.pi * i / 14; o = el.lerp(wr, 0.12 + 0.74 * i / 84); u = s_ * math.sin(q) + f_ * math.cos(q); p.append(o + u * (min(ct_reach(o, u, 0.2) or 0.040, 0.058) + 0.006))
    ct_tube(p, [0.0085] * len(p), IRON, "lowerarm.R", 5, 1); ct_fist("R", RAW, "lowerarm.R", 0.92, claws=ct_mat(ct_metal("horn")))
    sh = J["upperarm01.R"]; ct_loft(ct_fitted(sh, el, [(0.55, -0.003), (0.55, 0.010), (0.62, 0.013), (0.88, 0.010), (0.92, -0.003)], 0.003), PLATE, "upperarm.R")
    # ---- the grown arm ----
    module("Limbs"); sh, el, wr = J["upperarm01.L"], J["lowerarm01.L"], J["wrist.L"]; d = (wr - el).normalized(); side = d.cross(Z3).normalized(); up = side.cross(d); g = wr + d * 0.045
    sh_sinew([sh.lerp(el, 0.25), sh.lerp(el, 0.6), el], [0.052, 0.056, 0.050], RAW, "upperarm.L", 5, 1.2); sh_sinew([el - d * 0.02, el.lerp(wr, 0.35), el.lerp(wr, 0.75), wr + d * 0.01], [0.050, 0.062, 0.054, 0.050], RAW, "lowerarm.L", 6, 1.8, seed=1)
    for t, a, k in ((0.25, 0.4, 1.0), (0.45, 2.3, 0.85), (0.62, 1.1, 1.0), (0.80, 2.8, 0.8), (0.50, -0.7, 0.9)):   # nails driven into it
        o = el.lerp(wr, t); u = up * math.sin(a) + side * math.cos(a); ct_tube([o + u * 0.02, o + u * 0.105 * k], [0.0055, 0.0065], IRON, "lowerarm.L", 5, 1); ct_turned(o + u * 0.103 * k, o + u * 0.115 * k, [(0, 0.004), (0.001, 0.017), (0.009, 0.015), (0.010, 0.001)], IRON, "lowerarm.L", 7)
    B = None; module("Weapon"); at = lambda f, u, s=0.0: g + d * f + up * u + side * s
    sh_sinew([at(-0.07, 0), at(-0.01, 0.0), at(0.06, 0.0), at(0.14, 0)], [0.050, 0.074, 0.064, 0.030], RAW, B, 7, 1.6, seed=2)                      # the knot that was a hand
    hi = [at(0.0, 0.02), at(0.045, 0.13), at(0.040, 0.27), at(-0.02, 0.44), at(-0.13, 0.62), at(-0.27, 0.77), at(-0.38, 0.855)]; lo_ = [at(0.0, -0.02), at(0.050, -0.12), at(0.035, -0.25), at(-0.04, -0.39), at(-0.15, -0.50), at(-0.245, -0.545)]
    a = sh_sinew(hi[:5], [0.062, 0.058, 0.050, 0.038, 0.024], RAW, B, 6, 2.2, seed=0.5); b = sh_sinew(lo_[:5], [0.062, 0.054, 0.044, 0.032, 0.018], RAW, B, 6, 2.2, seed=1.5)
    ct_horn([hi[3], hi[4], hi[5], hi[6]], 0.034, None, B, 9, 26, 5, tip=0.003, flat=0.75, colour="ivoryk", power=0.7); ct_horn([lo_[2].lerp(lo_[3], 0.7), lo_[4], lo_[5]], 0.027, None, B, 8, 14, 5, tip=0.003, flat=0.75, colour="ivoryk", power=0.7)
    for line, k in ((a, 0.35), (a, 0.6), (a, 0.85), (b, 0.45), (b, 0.75)):   # splinters of bone out of its back
        o = line[int(k * (len(line) - 1))]; t_ = (line[min(len(line) - 1, int(k * (len(line) - 1)) + 1)] - o).normalized(); ct_horn([o, o + d * 0.055 + t_ * 0.015, o + d * 0.085 + t_ * 0.05], 0.015, None, B, 5, 2, 2, colour="ivoryk")
    nock = at(-0.255, 0.070); tipf = at(0.50, 0.070)    # the arrow, laid over the arm; the string of sinew that is drawn back to it
    for q in (hi[5].lerp(hi[6], 0.3), lo_[4].lerp(lo_[5], 0.6)): ct_tube([q, nock], [0.0052, 0.0052], ct_mat(ct_flesh("pale", blood=0.5)), B, 5, 1)
    ax = (tipf - nock).normalized(); L = (tipf - nock).length; s2 = ax.cross(Z3).normalized(); u2 = s2.cross(ax)
    ct_tube([nock - ax * 0.015, nock + ax * L * 0.35, nock + ax * L * 0.62, nock + ax * (L - 0.19)], [0.010, 0.013, 0.015, 0.018], BONE, B, 7, 3, bumps=lambda j, q: 1 + 0.12 * math.sin(j * 1.7 + q))
    row = lambda z, w_, h: [nock + ax * z + s2 * w_, nock + ax * z + u2 * h, nock + ax * z - s2 * w_, nock + ax * z - u2 * h]
    ct_loft([row(L - 0.21, 0.010, 0.014), row(L - 0.185, 0.016, 0.052), row(L - 0.11, 0.013, 0.032), row(L - 0.04, 0.008, 0.015), row(L, 0.001, 0.001)], BONE, B)
    for z, k in ((L - 0.18, 1.0), (L - 0.245, 0.85), (L - 0.30, 0.65)):
        for q in (math.pi / 2, -math.pi / 2, 0, math.pi): o = nock + ax * z; w_ = s2 * math.cos(q) + u2 * math.sin(q); ct_horn([o, o + w_ * 0.045 * k - ax * 0.015, o + w_ * 0.075 * k - ax * 0.075 * k], 0.013 * k, None, B, 5, 2, 2, colour="ivoryk")
    for q in (0.5, 2.6, 4.2): o = nock + ax * 0.02; w_ = s2 * math.cos(q) + u2 * math.sin(q); ct_sheet(lambda u, v, o=o, w_=w_: o + ax * (0.11 * u - 0.035 * v) + w_ * (0.004 + 0.040 * v * (1 - 0.5 * u)), 3, 2, PALE, B, thick=0.004)
    for k, (f_, a_) in enumerate(((0.10, 1.2), (0.13, 0.5), (0.115, 1.9), (0.09, 2.5), (0.12, -0.4), (0.10, 3.4), (0.13, 4.2))):   # small fingers that hold it
        w_ = side * math.cos(a_) + up * math.sin(a_); o = at(f_ - 0.05, 0) + w_ * 0.04; ct_tube([o, o + w_ * 0.035 + d * 0.035, o + w_ * 0.025 + d * 0.075, o + w_ * -0.002 + d * 0.098], [0.015, 0.013, 0.010, 0.004], RAW, B, 6, 3)
    # ---- the breast, the belt and what falls from it ----
    module("Chest")
    Z0, Z1 = H.z + 0.075, N.z - 0.045
    def cast(x, z):   # the muscle its armour is cast as, in metres off the plain shell: breast, six of the belly, ribs
        a = abs(x); g = lambda v, w: math.exp(-(v / w) ** 2); h = 0.0; up = z - (N.z - 0.170)
        pec = 1 - ((a - 0.074) / 0.072) ** 2 - ((up - 0.015) / 0.062) ** 2; h = max(h, 0.024 * math.sqrt(max(0.0, pec)))
        for k in range(4): t_ = 1 - (abs(a - 0.034) / 0.031) ** 3 - (abs(z - (N.z - 0.258 - 0.054 * k + 0.12 * a)) / 0.027) ** 3; h = max(h, 0.017 * max(0.0, t_) ** 0.45)
        for k in range(4): t_ = 1 - (abs(a - 0.108) / 0.036) ** 2 - ((z - (N.z - 0.262 - 0.036 * k + 0.55 * (a - 0.108))) / 0.0155) ** 2; h = max(h, 0.013 * max(0.0, t_) ** 0.5)
        return h
    def castmat(p, n, ao, e, base=ct_plate(rust=0.05, wear=0.8)):
        if p.y > N.y - 0.01: return base(p, n, ao, e)
        h = cast(p.x, p.z); C = CT_C
        if h < 0.0035 and abs(p.x) < 0.15 and Z0 + 0.02 < p.z < N.z - 0.10: return psx_lit(C["ink"].lerp(C["irond"], 0.5), n, ao, p=p)
        if h > 0.0125 and n.dot(PSX_LIGHT) > 0.35: return psx_lit(C["bared"].lerp(C["ironl"], 0.5), n, ao, metal=True, p=p)
        return base(p, n, ao, e)
    CAST = ct_mat(castmat); rows = []
    for j in range(31):
        z = Z0 + (Z1 - Z0) * j / 30; o = _V((0, N.y * 0.4, z)); m_ = 60; rg = [min(ct_reach(o, _V((math.sin(2 * math.pi * i / m_), -math.cos(2 * math.pi * i / m_), 0)), 0.21) or 0.17, 0.185) for i in range(m_)]
        for _ in range(3): rg = [(rg[i - 1] + 2 * rg[i] + rg[(i + 1) % m_]) / 4 for i in range(m_)]
        rows.append([o + _V((math.sin(q), -math.cos(q), 0)) * (r_ + 0.006 + (cast(math.sin(q) * r_, z) if math.cos(q) > 0.05 else 0)) for r_, q in ((rg[i], 2 * math.pi * i / m_) for i in range(m_))])
    ct_loft(rows, CAST, "chest", sharp=80, worn=False)
    def scale(o, u, t, w_, m, bone):   # one leaf of the mail, hung from its top
        ct_solid([o + t * w_ + Z3 * w_ * 0.8, o - t * w_ + Z3 * w_ * 0.8, o - t * w_ * 0.96 - Z3 * w_ * 0.8 + u * 0.008, o - Z3 * w_ * 1.75 + u * 0.011, o + t * w_ * 0.96 - Z3 * w_ * 0.8 + u * 0.008, o + u * 0.014], [(0, 1, 5), (1, 2, 5), (2, 3, 5), (3, 4, 5), (4, 0, 5)], m, bone, worn=False, flat=True)
    for j, (n_, dz) in enumerate(((7, -0.098), (6, -0.124), (3, -0.150))):   # a collar of leaves
        for i in range(n_): x = (i - (n_ - 1) / 2) * 0.030; z = N.z + dz + 4.2 * x * x; scale(_V((x, sh_front(x, z) - 0.030 - 0.003 * (2 - j), z)), _V((x * 2, -1, 0.1)).normalized(), _V((1, x * 2, 0)).normalized(), 0.0165, GOLD if (i + j) % 3 else IRON, "chest")
    module("Hip"); ct_loft(ct_fitted(_V((0, 0, H.z - 0.02)), _V((0, 0, H.z + 0.13)), [(0.25, 0.0), (0.25, 0.013), (0.62, 0.015), (0.62, 0.0)], 0.004, n=28), STRAP, "pelvis")
    R = lambda q, z: ct_outer(q, z, (0, 0), 0.0)
    sh_skull(_V((0.0, -R(0, H.z + 0.045) - 0.034, H.z + 0.040)), 0.036, _V((0, -1, -0.1)), SKULL, "pelvis", n=10)
    def scales(q0, q1, rows, top, narrow, lean=0.0):   # mail of leaves, a pointed fall
        for j in range(rows):
            w = 1 - narrow * j / rows; n_ = max(1, int((q1 - q0) * w / 9))
            for i in range(n_):
                q = math.radians((q0 + q1) / 2 + lean * j + ((i + 0.5 * (j % 2) - n_ / 2 + 0.25)) * 9); u = _V((math.sin(q), -math.cos(q), 0)); t = _V((math.cos(q), math.sin(q), 0)); z = top - 0.031 * j; o = u * (max(R(q, z), R(q, top)) + 0.030 + 0.0012 * j) + Z3 * z
                scale(o, u, t, 0.0175, GOLD if _nz.noise(o * 23) < 0.32 else IRON, None)
    scales(-62, 88, 5, H.z + 0.024, 0.45, 1.0); scales(-6, 52, 10, H.z + 0.020, 0.75, 0.5)
    for i in range(14):   # the chains, in two depths, longest over the left leg
        q = math.radians(-20 + 6.1 * i); r = max(R(q, H.z - 0.05), R(q, H.z - 0.15), 0.12) + 0.006 + 0.011 * (i % 2); u = _V((math.sin(q), -math.cos(q), 0)); z0 = H.z - 0.03; L_ = 0.50 + 0.09 * math.sin(i * 2.1) - 0.012 * abs(i - 7); ct_chain([u * r + Z3 * z0, u * (r + 0.035) + Z3 * (z0 - L_ * 0.5), u * (r + 0.045) + Z3 * (z0 - L_)], 0.0078, CHAIN, None)
    module("Accent")   # the seat colour: a cloth under the chains, before and behind
    for sg in (0, math.pi):
        def cloth(u, v, sg=sg):
            q = sg + (0.20 if sg == 0 else 0) + (u - 0.5) * (1.45 - 0.55 * v); z = H.z + 0.04 - (0.64 - 0.16 * abs(2 * u - 1)) * v; r = max(R(q, H.z - 0.05), R(q, H.z - 0.15)) + 0.002 + 0.024 * v + 0.007 * math.sin(u * 22) * v
            if v > 0.99: z += 0.07 * abs(_nz.noise(_V((u * 7, sg, 3))))
            return _V((math.sin(q) * r, -math.cos(q) * r, z))
        ct_sheet(cloth, 10, 8, "accentcloth", None, thick=0.007, inward=(0, 0, H.z - 0.3), sharp=60)
    # ---- the mantle and the hood ----
    module("Back"); M = 44
    def mantle(zf, rx, ry, k):
        o = []
        for i in range(M):
            q = 2 * math.pi * i / M; c, s_ = math.cos(q), math.sin(q); L_, R_ = max(0, s_) ** 3, max(0, -s_) ** 3; wave = 0.012 * k * math.sin(9 * q + 1) + 0.006 * k * math.sin(17 * q)
            fr = max(0.0, c) ** 1.6; o.append(_V((s_ * (rx + wave), N.y + 0.01 - c * (ry + wave) , N.z + zf + (0.050 * L_ - 0.055 * R_ + 0.085 * fr - 0.055 * max(0, -c) ** 2 + 0.016 * math.sin(5 * q + 0.6)) * k)))
        return o
    ct_loft([mantle(0.055, 0.062, 0.066, 0), mantle(0.020, 0.095, 0.095, 0.1), mantle(-0.025, 0.165, 0.120, 0.3), mantle(-0.075, 0.232, 0.145, 0.6), mantle(-0.135, 0.264, 0.172, 0.9), mantle(-0.190, 0.276, 0.186, 1.2), mantle(-0.202, 0.272, 0.182, 1.25), mantle(-0.180, 0.254, 0.166, 1.2), mantle(-0.10, 0.225, 0.135, 0.8), mantle(-0.03, 0.14, 0.10, 0.3)], PALE, "chest", caps=(False, False))
    for i in range(22):   # its ridges run up to the throat
        q = 2 * math.pi * (i + 0.5) / 22; i_ = q / (2 * math.pi) * M; pts = []
        for ring_ in (mantle(-0.186, 0.277, 0.188, 1.2), mantle(-0.135, 0.266, 0.174, 0.9), mantle(-0.075, 0.234, 0.147, 0.6), mantle(-0.025, 0.167, 0.122, 0.3), mantle(0.020, 0.096, 0.096, 0.1)): a_ = ring_[int(i_) % M].lerp(ring_[(int(i_) + 1) % M], i_ % 1); pts.append(a_ + Z3 * 0.003)
        ct_tube(pts, [0.007, 0.014 + 0.004 * (i % 2), 0.016, 0.013, 0.007], PALE, "chest", 6, 3)
    for x in (-1, 1):
        for a_, r_, z, h in ((0.200, 0.03, -0.045, 0.115), (0.232, -0.06, -0.085, 0.085), (0.225, 0.095, -0.085, 0.090), (0.165, 0.10, -0.030, 0.075)): o = _V((x * a_, N.y + r_, N.z + z + (0.02 if x > 0 else 0))); ct_horn([o, o + _V((x * h * 0.5, r_ * 0.2, h * 0.45)), o + _V((x * h * 0.62, r_ * 0.3, h * 1.1))], 0.019, None, "chest", 6, 5, 3, colour="ivoryk")
    module("Helmet"); hc, X, U, F = ct_head()
    HD = [(-0.245, 0.088, 0.066, 0.100), (-0.225, 0.108, 0.094, 0.116), (-0.185, 0.120, 0.112, 0.120), (-0.150, 0.112, 0.116, 0.116), (-0.10, 0.099, 0.114, 0.111), (-0.045, 0.093, 0.115, 0.110), (0.010, 0.091, 0.115, 0.112), (0.060, 0.085, 0.108, 0.108), (0.105, 0.074, 0.092, 0.098), (0.145, 0.060, 0.070, 0.084), (0.180, 0.043, 0.044, 0.066), (0.205, 0.026, 0.020, 0.046), (0.218, 0.010, 0.002, 0.026)]
    HL = ct_line([(a, b, c) for a, b, c, _ in HD], 2); HB = ct_line([(d, 0, 0) for *_, d in HD], 2); rings = []; NH = 46
    def shut(s_, z):   # two lapels of skin drawn together over where a face would be: a ridge either side of a black slit
        b_ = sstep((0.062 - z) / 0.09); gap = 0.05 + 0.24 * sstep((0.02 - z) / 0.20); w_ = gap + 0.20; g = lambda v, k: math.exp(-(v / k) ** 2)
        return b_ * (0.020 * g(abs(s_) - w_, 0.17) + 0.012 * g(s_ - w_ * 0.5, 0.10) - 0.050 * (1 - sstep((abs(s_ + 0.02) - gap * 0.55) / (gap * 0.7)))) + 0.006 * g(abs(s_) - 0.86, 0.12) * sstep((0.02 - z) / 0.1)
    for (z, w, f_), b_ in zip(HL, HB):
        rg = []
        for i in range(NH):
            q = 2 * math.pi * i / NH; c, s_ = math.cos(q), math.sin(q); y = c * (f_ if c > 0 else b_.x) + (shut(s_, z) if c > 0 else 0); fold = 0.006 * math.sin(7 * q + 40 * z) * sstep((-z - 0.05) / 0.10)
            z_ = z - 0.030 * max(0.0, c) * math.exp(-((abs(s_) - 0.45) / 0.25) ** 2) * sstep((-z - 0.12) / 0.08)   # the lapels end in two points
            rg.append(hc + U * z_ + X * (s_ * (w + fold)) + F * (y - fold * c - 0.10 * max(0, z - 0.1)))
        rings.append(rg)
    def hoodmat(p, n, ao, e, base=ct_flesh("pale", blood=0.0, veins=0.7)):
        q = p - hc; s_, z = q.dot(X) / 0.092, q.dot(U)
        gap = 0.05 + 0.24 * sstep((0.02 - z) / 0.20); d_ = abs(s_ + 0.02) - gap * sstep((0.055 - z) / 0.05)
        if q.dot(F) > 0.02 and z < 0.055:   # nothing is seen within; its lips are raw
            if d_ < -0.02: return CT_C["ink"]
            if d_ < 0.035 + 0.03 * _nz.noise(p * 40): return psx_lit(CT_C["raw"].lerp(CT_C["paled"], 0.4), n, ao, p=p)
        return base(p, n, ao, e)
    ct_loft(rings, ct_mat(hoodmat), "head", sharp=80, worn=False)
    ct_cowl(_V((0, N.y + 0.002, N.z)), (hc - N) * 1.0, [(0.022, 0.116, 0.104, 0.030, 0.010), (0.056, 0.106, 0.092, 0.025, -0.012)], PALE)
    # ---- the living cloak ----
    module("Robe"); g_ = lambda v, k: math.exp(-(v / k) ** 2)
    def cloak(u, v, off=0.0):   # u from its left edge round the back to its right one; the edges swing open below, so that its lining shows
        op = sstep(v / 0.62); W0, W1 = math.radians(50 + 47 * op), math.radians(310 - 40 * op); q = W0 + (W1 - W0) * u; s_, c = math.sin(q), math.cos(q); L_, R_ = max(0, s_), max(0, -s_)
        r = 0.150 + 0.045 * v ** 0.5 + v ** 1.15 * (0.150 + 0.205 * L_ ** 1.5 + 0.125 * R_ ** 1.5) + off + min(1, v * 3) * (0.026 * _nz.noise(_V((u * 11, v * 5, 2.0))) + 0.014 * math.sin(u * 40 + 2.5 * math.sin(v * 6)))
        z = N.z - 0.09 - (0.95 + 0.05 * math.sin(u * 19)) * v * (1 - 0.13 * L_ ** 3 - 0.08 * R_ ** 3)
        if v > 0.99: z += 0.13 * abs(_nz.noise(_V((u * 7.3, 5.1, 0))))
        return _V((s_ * r * 1.04, N.y + 0.02 - c * r * (0.88 + 0.05 * v), z))
    HIDE = ct_flesh("pale", blood=0.13, veins=1.0); LIN = sh_raw()
    def cloth_(p, n, ao, e): return HIDE(p, n, ao, e) if n.x * p.x + n.y * (p.y - N.y - 0.05) > 0 else LIN(p, n, ao, e)
    HIDEM = ct_mat(cloth_); ct_sheet(cloak, 46, 14, HIDEM, None, thick=0.020, inward=(0, N.y, N.z - 0.5), sharp=70, worn=False)
    for i in range(17):   # its folds, thick as gut, and what swells in them
        u0 = 0.05 + 0.90 * (i + 0.5) / 17; w = lambda k: _nz.noise(_V((i * 2.3, k * 0.9, 4.0))); K = 9; pts = [cloak(min(0.985, max(0.015, u0 + 0.045 * w(k))), 0.05 + 0.92 * k / K, 0.006) for k in range(K + 1)]
        ct_tube(pts, [0.010] + [0.017 + 0.028 * max(0, w(k + 30) + 0.25) for k in range(1, K)] + [0.012], HIDEM, None, 6, 2)
    for i in range(26):
        u0 = (0.09 + 0.618034 * i) % 0.92 + 0.04; v0 = 0.20 + 0.74 * ((0.37 + 0.754878 * i) % 1.0); o = cloak(u0, v0, 0.004); r_ = 0.030 + 0.042 * abs(_nz.noise(_V((i * 1.7, 3, 3)))); n_ = _V((o.x, o.y - N.y - 0.05, 0)).normalized()
        if abs(u0 - 0.5) < 0.09 and v0 < 0.42: continue   # (the reliquary hangs there)
        ct_tube([o + Z3 * r_ * 2.2 - n_ * 0.012, o + n_ * r_ * 0.10 + Z3 * r_ * 0.9, o + n_ * r_ * 0.22 - Z3 * r_ * 0.4, o - Z3 * r_ * 1.9 - n_ * 0.012], [r_ * 0.35, r_ * 0.85, r_, r_ * 0.35], HIDEM, None, 8, 2)
    for i, (ua, ub, va, vb) in enumerate(((0.01, 0.20, 0.36, 0.30), (0.02, 0.24, 0.47, 0.52), (0.01, 0.22, 0.60, 0.55), (0.02, 0.24, 0.70, 0.76), (0.01, 0.22, 0.83, 0.80), (0.03, 0.22, 0.92, 0.94), (0.99, 0.84, 0.42, 0.46), (0.99, 0.82, 0.58, 0.55), (0.98, 0.83, 0.70, 0.74), (0.99, 0.84, 0.86, 0.84))):   # coils of gut in its lining
        pts = []
        for k in range(8): t = k / 7; o = cloak(ua + (ub - ua) * t, va + (vb - va) * t + 0.022 * math.sin(k * 1.9 + i)); pts.append(o + _V((-o.x, N.y + 0.05 - o.y, 0)).normalized() * 0.012)
        ct_tube(pts, [0.008] + [0.018 + 0.006 * math.sin(k * 2.3 + i) for k in range(1, 7)] + [0.008], RAW, None, 6, 2)
    for u0, sgn in ((0.0, 1), (1.0, -1)):   # its edges, rolled
        ct_tube([cloak(u0, 0.03 + 0.95 * k / 9, 0.004) for k in range(10)], [0.013 + 0.010 * abs(_nz.noise(_V((k * 1.1, u0 * 5, 1)))) for k in range(10)], RAW, None, 6, 3)
        for v0, hh in ((0.55, 0.10), (0.80, 0.13), (0.97, 0.11)): o = cloak(u0, v0); t = (cloak(abs(u0 - 0.03), v0) - o).normalized(); ct_tube([o + t * 0.02, o - t * hh * 0.5 + Z3 * -0.01, o - t * hh * 0.8 + Z3 * 0.03, o - t * hh * 0.7 + Z3 * 0.075], [0.022, 0.018, 0.012, 0.003], RAW, None, 6, 3)
    for u0, v0, r in ((0.045, 0.40, 0.030), (0.125, 0.415, 0.024), (0.080, 0.535, 0.041), (0.175, 0.545, 0.028), (0.030, 0.655, 0.030), (0.125, 0.665, 0.035), (0.060, 0.775, 0.040), (0.165, 0.785, 0.026), (0.110, 0.880, 0.030), (0.965, 0.50, 0.030), (0.905, 0.63, 0.034), (0.960, 0.655, 0.024), (0.935, 0.79, 0.033)):   # the eyes in its lining
        o = cloak(u0, v0); du = cloak(u0 + 0.02, v0) - cloak(u0 - 0.02, v0); dv = cloak(u0, v0 + 0.03) - cloak(u0, v0 - 0.03); n_ = du.cross(dv).normalized(); n_ = n_ if n_.dot(_V((-o.x, N.y - o.y, 0))) > 0 else -n_
        sh_set_eye(o + n_ * 0.018, (n_ + _V((0, -0.7, 0.1))).normalized(), r, EYE, RAW)
    # ---- the skull it carries on its back ----
    c = cloak(0.5, 0.12); c.y += 0.034; lean = lambda x, y, z: c + _V((x, y - 0.30 * z, z))   # it leans as the cloak under it does
    ct_block(lean(0, -0.020, 0), (0.150, 0.044, 0.190), DARK, "chest", ax=(_V((1, 0, 0)), _V((0, 1, 0.30)).normalized(), _V((0, -0.30, 1)).normalized())); sh_skull(lean(0, 0.026, 0.005), 0.054, _V((0, 1, -0.12)), SKULL, "chest", n=12)
    for x in (-1, 1): ct_turned(lean(x * 0.078, 0.012, -0.10), lean(x * 0.078, 0.012, 0.115), [(0, 0.004), (0.004, 0.016), (0.02, 0.011), (0.10, 0.009), (0.18, 0.011), (0.195, 0.017), (0.215, 0.002)], GOLD, "chest", 8)
    ct_tube([lean(-0.090, 0.012, 0.095), lean(-0.045, 0.014, 0.125), lean(0, 0.014, 0.165), lean(0.045, 0.014, 0.125), lean(0.090, 0.012, 0.095)], [0.010] * 5, GOLD, "chest", 6, 3); ct_tube([lean(-0.088, 0.012, -0.095), lean(0.088, 0.012, -0.095)], [0.011, 0.011], GOLD, "chest", 6, 1)
    for x in (-0.045, 0.0, 0.045): ct_chain([lean(x, 0.018, -0.10), lean(x, 0.030, -0.19 - 0.03 * (x == 0))], 0.0075, CHAIN, None)


COURT["shadow-hunter"] = shadow_hunter; RAGDOLL.update(COURT)
