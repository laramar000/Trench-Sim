# The Fallen Saint, reworked on the owner's references as cues only (2026-12-25), and the parts made for it (cl_...). Run by figures_court.py,
# with its parts at hand. No emblem, face or heraldry here is taken from anywhere.


def cl_raw(tone="raw", tendon=0.5, wet=1.0):   # flayed muscle: strands along it, pale tendons, black between them (little shade: an arm built in the lee of a shield is lifted out of it)
    def f(p, n, ao, e):
        C = CT_C; s = n.dot(PSX_LIGHT) + 0.1 * _nz.noise(p * 22); g = _nz.noise(_V((p.x * 30, p.y * 30, p.z * 6.5))); h = _nz.noise(_V((p.x * 44, p.y * 44, p.z * 9)) + _V((4, 1, 7)))
        if abs(g) < 0.045: return psx_lit(C[tone + "d"].lerp(C["ink"], 0.35), n, max(ao, 0.7), p=p)
        if h > 0.62 - 0.22 * tendon: return psx_lit(C[tone + "p"] if s > 0.1 else C[tone + "l"], n, max(ao, 0.7), metal=wet > 0.5 and s > 0.4, p=p)
        return psx_lit(C[tone + "l"] if s > 0.55 else (C[tone] if s > -0.15 else C[tone + "d"]), n, max(ao, 0.7), metal=wet > 0.5 and s > 0.62, p=p)
    return f


def cl_sinew(pts, radii, m, bone, strands=5, twist=1.6, sub=3, sides=7, seed=0.0, thick=0.36):   # an arm of ropes: a core, and strands wound along it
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
        ct_tube(path, [rs[i].x * thick * (0.75 + 0.35 * math.sin(math.pi * i / N)) for i in range(N + 1)], m, bone, 4, 1, sharp=100)
    return line


def cl_limb(a, b, m, bone, n=5, r=0.015, turns=0.35, out=0.002, seed=0.0):   # strands lying along a limb of the body
    for k in range(n): p = ct_wound(a, b, turns, out, n=12, phase=2 * math.pi * k / n + seed); ct_tube(p, [r * (0.5 + 0.7 * math.sin(math.pi * i / (len(p) - 1))) for i in range(len(p))], m, bone, 5, 1, sharp=85)


def cl_front(x, z, back=False, y0=0.12):   # where the skin is, seen from the front (or the back)
    s = 1 if back else -1; h = CT_BODY["tree"].ray_cast(_V((x, s * 0.9, z)), _V((0, -s, 0)), 1.2); return h[0].y if h[0] is not None else s * y0


CL_SKULLS = []


def cl_skullmat(tone="bone"):
    base = ct_bone(tone)
    def f(p, n, ao, e):
        c, X, U, F, r = min(CL_SKULLS, key=lambda k: (k[0] - p).length_squared); q = (p - c) / r; a, u, w = abs(q.dot(X)), q.dot(U), q.dot(F); C = CT_C
        if w > 0.25:
            if math.hypot(a - 0.36, u - 0.02) < 0.235: return C["ink"]
            if a < 0.13 * (0.15 - u) / 0.3 + 0.03 and -0.32 < u < -0.12: return C["ink"]
            if -0.70 < u < -0.50 and a < 0.42: return C["ink"] if abs(u + 0.6) < 0.025 or (a * 9) % 1 < 0.25 else psx_lit(C[tone + "l"], n, ao, p=p)
        return base(p, n, ao, e)
    return f


def cl_skull(c, r, F, m, bone=None, U=Z3, n=12):
    F = F.normalized(); X = U.cross(F).normalized(); U = F.cross(X); CL_SKULLS.append((c, X, U, F, r))
    ct_skull(c, X, U, F, [(z * r, w * r, a * r, b * r, y * r) for z, w, a, b, y in ((-0.92, 0.26, 0.30, 0.10, 0.45), (-0.74, 0.40, 0.42, 0.22, 0.42), (-0.42, 0.50, 0.55, 0.42, 0.30), (-0.22, 0.68, 0.80, 0.72, 0.06), (0.08, 0.74, 0.84, 0.90, 0), (0.42, 0.78, 0.86, 0.98, -0.02), (0.78, 0.55, 0.58, 0.72, -0.05), (0.98, 0.20, 0.2, 0.25, -0.05))], m, bone, n)


CL_DEAD = []


def cl_deadskin(tone="pale"):   # skin over bare ribs, hollow bellies
    base = ct_flesh(tone, blood=0.25, veins=0.6)
    def f(p, n, ao, e):
        c, h, F = min(CL_DEAD, key=lambda k: (k[0] - p - Z3 * k[1] * 0.5).length_squared); q = (p - c) / h; x = abs(q.dot(Z3.cross(F))); C = CT_C
        if x < 0.088 and -0.33 < q.z < -0.125:
            if x < 0.010: return psx_lit(C[tone + "l"] if (q.z * 55) % 1 > 0.4 else C[tone + "d"], n, ao, p=p)
            if ((q.z + x * 0.55) * 34) % 1.0 < 0.42: return C["ink"].lerp(C[tone + "d"], 0.45)
        if x < 0.06 and -0.41 < q.z < -0.33 and q.dot(F) > 0: return C[tone + "d"].lerp(C["ink"], 0.35)
        if q.z < -0.93 or abs(q.z + 0.70) < 0.018: return psx_lit(C[tone + "d"], n, ao, p=p)
        return base(p, n, ao, e)
    return f


def cl_corpse(p, h, F, m, bone, seed=0):   # a small gaunt body, hung by the neck
    CL_DEAD.append((p.copy(), h, F.copy()))
    X = _V((0, 0, 1)).cross(F).normalized(); at = lambda x, z, f=0.0: p + X * (x * h) + Z3 * (z * h) + F * (f * h); w = lambda k: _nz.noise(_V((seed * 3.7, k * 1.9, 0.4)))
    cl_skull(at(0.02 * w(1), -0.02, 0.04) , 0.062 * h, (F + X * w(2) * 1.2 - Z3 * 0.5).normalized(), SK_[0], bone, n=9)
    ct_tube([at(0, -0.06), at(0, -0.13, 0.01), at(0, -0.24, 0.03), at(0, -0.35, 0.0), at(0, -0.42, 0.0), at(0, -0.47)], [0.022 * h, 0.072 * h, 0.088 * h, 0.040 * h, 0.066 * h, 0.03 * h], m, bone, 8, 2, up=F, flat=0.8, sharp=70)
    for s in (-1, 1):
        b = 0.02 * w(3 + s); ct_tube([at(0.07 * s, -0.13), at(0.125 * s, -0.17), at((0.135 + b) * s, -0.31, 0.02), at((0.12 + 2 * b) * s, -0.45, 0.05), at((0.115 + 2 * b) * s, -0.52, 0.05)], [0.022 * h, 0.030 * h, 0.020 * h, 0.017 * h, 0.010 * h], m, bone, 5, 2, sharp=85)
        k = 0.05 * w(7 + s); ct_tube([at(0.04 * s, -0.44), at(0.055 * s, -0.55, 0.03 + k), at((0.05 + k) * s, -0.70, 0.05 + k), at((0.045 + k) * s, -0.86, 0.0), at((0.045 + k) * s, -0.97, 0.03), at((0.05 + k) * s, -1.0, 0.06)], [0.040 * h, 0.031 * h, 0.030 * h, 0.019 * h, 0.017 * h, 0.010 * h], m, bone, 5, 2, sharp=85)


SK_ = [None]


def cl_fist(name, wrist, elbow, m, bone, k=1.0, grip=_V((0, -1, 0)), claws=None):   # a hand on an arm that is not the skeleton's own
    d = (wrist - elbow).normalized(); JOINTS["wrist." + name] = wrist; FISTS[name] = (wrist + d * 0.045, d); ct_fist(name, m, bone, k, grip, claws); del FISTS[name]; del JOINTS["wrist." + name]; return d


def cl_disc(c, n, R, m, rim, bone, seg=18):   # a round boss
    n = n.normalized(); ct_turned(c, c + n, [(-0.004, R * 0.9), (0.0, R), (0.014, R), (0.017, R * 0.86), (0.013, R * 0.80), (0.022, R * 0.52), (0.030, R * 0.42), (0.027, R * 0.34), (0.050, R * 0.16), (0.055, 0.002)], m, bone, seg)
    u = n.orthogonal().normalized(); w = n.cross(u); ct_studs([(c + (u * math.cos(q) + w * math.sin(q)) * R * 0.66 + n * 0.017, n) for q in (2 * math.pi * i / 8 for i in range(8))], rim, bone, R * 0.085)


def cl_plate(c, n, up, w, h, m, bone, bow=0.25, point=0.0, thick=0.012):   # a bowed shield plate: point: how far its foot is drawn to a tip
    n = n.normalized(); up = (up - n * up.dot(n)).normalized(); x = up.cross(n)
    def P(u, v):
        a = 2 * u - 1; k = 1 - point * max(0, v - 0.45) / 0.55 * 0.98; return c + x * (a * w * 0.5 * k) + up * (h * (0.5 - v)) - n * (bow * w * a * a * k * k)
    return ct_sheet(P, 6, 6, m, bone, thick=thick, inward=c - n)


def fallen_saint():
    # Fallen Saint (60 mm): a flayed colossus, broader than it is tall to the shoulder, on armoured legs. A shrine is let into its breast with a
    # small pale figure huddled in it; two shrouded masts stand from its back, bound to its neck with chain; shields hang over its right side.
    # Two of its five arms are its own for good (a cluster of censers, a sheaf of broken blades); three hold what it is given.
    ct_begin(tex=1024, raw="431412", rawd="1b0707", rawl="69241f", rawp="96604f", gold="79592a", goldd="35260f", goldl="a98746", cloth="37343c", clothd="17151a", clothl="565260", pale="b9a99a", paled="6b5548", palel="ddd0c0", chain="4a443c", chaind="1c1916", chainl="7d7467", ivoryk="5a5148", ivorykd="241e1a", ivorykl="a89a80", wood="4a3626", woodd="20160e", woodl="6e543a")
    TEX_SIZES["density"] = 480; TEX_SIZES["most"] = {"Robe": 1024, "Limbs": 1408, "Back": 1536, "Body": 1792, "Accent": 1024, "Chest": 1792, "Helmet": 896}
    RAW, PLATE, IRON, GOLD, CHAIN, STRAP = ct_mat(cl_raw()), ct_mat(ct_plate(trim_="gold", etch=1.0, rust=0.2)), ct_mat(ct_plate(rust=0.32)), ct_mat(ct_metal()), ct_mat(ct_metal("chain")), ct_mat(ct_strap)
    SHROUD, PALE, INK, SKULL, WOOD, FIRE = ct_mat(ct_cloth(dirt=0.8, low=0.9, fold=52)), ct_mat(ct_flesh("pale", blood=0.10)), ct_mat(ct_dark), ct_mat(cl_skullmat()), ct_mat(ct_bone("wood")), ct_mat(ct_glow())
    CL_SKULLS.clear(); CL_DEAD.clear(); SK_[0] = SKULL; DEAD = ct_mat(cl_deadskin())
    def pose(r):
        legs(r, L=(0.20, -0.14, 20), R=(-0.21, 0.12, 28), drop=0.03)
        human.aim(r, "spine03", P(0.0, -0.10, 1.4)); human.aim(r, "neck01", P(0.0, -0.17, 1.58))
        human.reach(r, "L", P(0.40, -0.06, 1.12), P(0.38, -0.32, 0.98)); human.reach(r, "R", P(-0.40, -0.06, 1.12), P(-0.38, -0.32, 0.98))
    def giant(p, n, part):
        if part == "arm": return p + n * (0.014 + 0.008 * _nz.noise(p * 22))
        if part == "leg": return p + n * 0.020
        k = sstep((p.z - 1.02) / 0.24); return _V((p.x * (1 + 0.42 * k), p.y * (1 + 0.38 * k), p.z)) + n * (0.012 + 0.012 * abs(_nz.noise(_V((p.x * 14, p.y * 14, p.z * 5)))))
    ct_man(pose, "male-young-maxmuscle-maxweight", 4000, {"foot": RAW, "shin": RAW, "thigh": RAW, "torso": RAW, "hand": RAW}, giant)
    J = JOINTS; G = GROUND; TOE = {"L": _V((0.34, -1, 0)).normalized(), "R": _V((-0.5, -1, 0)).normalized()}; N = NECK; H = HIPS
    YB = max(cl_front(x, z, True) for x in (-0.1, 0, 0.1) for z in (N.z - 0.1, N.z - 0.2, N.z - 0.3))
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; toe = TOE[s]; up, lo = f"upperleg.{s}", f"lowerleg.{s}"
        ct_loft(ct_fitted(hip, kn, [(0.28, -0.004), (0.28, 0.024), (0.33, 0.028), (0.84, 0.022), (0.88, 0.028), (0.88, -0.004)], 0.004, front=toe), PLATE, up)
        d, sd, f = ct_frame(kn, an, toe); L = (an - kn).length
        ct_loft([[p + f * 0.03 * max(0, math.cos(2 * math.pi * i / 22)) ** 6 for i, p in enumerate(rg)] for rg in ct_fitted(kn, an, [(0.18, -0.004), (0.18, 0.020), (0.23, 0.026), (0.45, 0.020), (0.80, 0.018), (0.88, 0.026), (0.95, 0.040), (0.95, 0.0)], 0.004, front=toe)], PLATE, lo)
        kf = (toe + Z3 * 0.1).normalized(); c = kn + kf * 0.055; ct_turned(c, c + kf, [(-0.05, 0.105), (0.0, 0.112), (0.035, 0.092), (0.06, 0.045), (0.064, 0.01)], IRON, f"{up}+{lo}", 16, Z3, beak=0.4)
        ct_sabaton(_V((an.x, an.y, 0)), toe, IRON, lo, claw=False, w=0.076, long=0.245, high=0.135, lift=G)
        cl_limb(sh, el, RAW, f"upperarm.{s}", 5, 0.021, seed=x); cl_limb(el, wr, RAW, f"lowerarm.{s}", 5, 0.017, seed=x)
        ct_fist(s, RAW, f"lowerarm.{s}", 1.12)
        ct_loft(ct_fitted(el, wr, [(0.78, -0.004), (0.78, 0.012), (0.80, 0.018), (0.92, 0.018), (0.94, 0.012), (0.94, -0.004)], 0.004), IRON, f"lowerarm.{s}")
    # ---- the arms that are not the skeleton's ----
    module("Limbs")
    def arm(S, E, W, r, seed, m=RAW):
        cl_sinew([S, S.lerp(E, 0.35) + Z3 * 0.015, S.lerp(E, 0.75), E], [r * 1.35, r * 1.2, r * 0.95, r * 0.85], m, "chest", 5, 1.5, seed=seed); cl_sinew([E, E.lerp(W, 0.3), E.lerp(W, 0.7), W], [r * 0.86, r * 0.98, r * 0.75, r * 0.60], m, "chest", 5, 1.9, seed=seed + 1)
        ct_tube([E - (W - E).normalized() * 0.03, E, E + (W - E).normalized() * 0.03], [r * 0.4, r * 0.95, r * 0.5], m, "chest", 8, 3)
    # a hand held high at its left, censers hanging from it on a chain
    S, E, W = _V((0.26, 0.06, N.z - 0.10)), _V((0.60, 0.10, N.z - 0.07)), _V((0.83, -0.10, N.z + 0.07)); arm(S, E, W, 0.066, 0.4); d = cl_fist("C", W, E, RAW, "chest", 1.15)
    def censer(p, n, ao, e, base=ct_metal("chain")):
        for c_, k_ in CEN:
            q = p - c_; u = -q.z / k_
            if 0.055 < u < 0.085 and q.length < 0.2 and math.hypot(q.x, q.y) < 0.075 * k_: return (*CT_C["ember"], 1.0) if (math.atan2(q.x, q.y) * 5 / math.pi) % 1 < 0.45 else CT_C["ink"]
        return base(p, n, ao, e)
    CEN = []; CENSER = ct_mat(censer); g = W + d * 0.045 - Z3 * 0.03
    for i, (dx, dy, dz, k) in enumerate(((0.0, 0.0, 0.50, 1.25), (0.075, 0.02, 0.36, 1.0), (-0.075, 0.01, 0.38, 1.05), (0.01, -0.075, 0.27, 0.95), (0.02, 0.075, 0.30, 0.9))):
        o = g + _V((dx, dy, -dz)); CEN.append((o, k)); ct_chain([g + _V((dx * 0.1, dy * 0.1, 0.02)), g + _V((dx * 0.9, dy * 0.9, -dz * 0.6)), o + Z3 * 0.02], 0.0085, CHAIN, "chest", n=5)
        ct_turned(o, o - Z3, [(t * k, r * k) for t, r in ((-0.02, 0.006), (0.0, 0.012), (0.012, 0.030), (0.035, 0.040), (0.040, 0.056), (0.050, 0.062), (0.090, 0.060), (0.098, 0.066), (0.106, 0.052), (0.135, 0.030), (0.150, 0.014), (0.175, 0.004))], CENSER, "chest", 12)
    # the third hand that holds a weapon: from the ribs at its left, out ahead
    S, E, W = _V((0.22, 0.0, N.z - 0.30)), _V((0.56, 0.02, N.z - 0.47)), _V((0.66, -0.26, N.z - 0.47)); arm(S, E, W, 0.054, 2.2); fd = cl_fist("T", W, E, RAW, "chest", 1.12)
    print("THIRD hand", tuple(W + fd * 0.045), "way", tuple(fd), "ground", G)     # (loadout.ts: where it holds what it holds)
    # a sheaf of broken blades and spears, held point down at its right
    S, E, W = _V((-0.26, 0.06, N.z - 0.10)), _V((-0.62, 0.10, N.z - 0.24)), _V((-0.74, -0.14, N.z - 0.36)); arm(S, E, W, 0.072, 3.1); wd = (W - E).normalized(); dn = (_V((-0.10, -0.08, -1.0))).normalized(); cl_fist("B", W, E, RAW, "chest", 1.35, grip=dn); g = W + wd * 0.055
    for i in range(15):
        a = i * 2.39996; r = 0.010 + 0.040 * math.sqrt(i / 15); u = dn.orthogonal().normalized(); w = dn.cross(u); o = g + (u * math.cos(a) + w * math.sin(a)) * r; sp = (u * math.cos(a) + w * math.sin(a)); dd = (dn + sp * 0.10).normalized()
        L = (o.z - G - 0.03) * (0.98 - 0.42 * ((i * 7) % 15) / 15); t = _V((math.cos(i * 1.7), math.sin(i * 1.7), 0)); t = (t - dd * t.dot(dd)).normalized(); q = dd.cross(t); wide = 0.030 + 0.010 * math.sin(i); up_ = 0.12 + 0.22 * ((i * 5) % 7) / 7
        row = lambda z, k: [o + dd * z + t * wide * k, o + dd * z + q * 0.009, o + dd * z - t * wide * k * 0.8, o + dd * z - q * 0.009]
        ct_loft([row(-up_, 0.15), row(-up_ + 0.03, 0.55), row(0, 0.6), row(L * 0.25, 1.0), row(L * 0.55, 1.05 + 0.2 * math.sin(i * 3)), row(L * 0.58, 0.8), row(L * 0.85, 0.72), row(L, 0.06)], (IRON, WOOD, IRON, PLATE)[i % 4] if i % 4 != 3 else IRON, "chest")
    ct_chain([g + _V((math.sin(q) * 0.075, -math.cos(q) * 0.075, 0)) + dn * (0.16 + 0.012 * q) for q in (0.5 * i for i in range(20))], 0.010, CHAIN, "chest", n=5)
    # ---- the shrine in its breast ----
    module("Chest"); ct_neck(RAW, 0.080, 0.05)
    z0, z1, hw = H.z + 0.20, N.z - 0.09, 0.098; yf = min(cl_front(x, z) for x in (-0.06, 0, 0.06) for z in (z0 + 0.05, (z0 + z1) / 2, z1 - 0.06)) - 0.012; deep = 0.058
    def arch(k, y, grow=0.0):   # k 0..1 round a pointed arch, foot to foot
        a = k * 2 if k <= 0.5 else (1 - k) * 2; sx = -1 if k <= 0.5 else 1; hs = 0.52; w = hw + grow
        if a < hs: return _V((sx * w, y, z0 - grow * 0.6 + (z1 - z0) * 0.55 * a / hs))
        b = (a - hs) / (1 - hs); return _V((sx * w * math.cos(b * math.pi / 2) ** 0.85, y, z0 + (z1 - z0) * (0.55 + 0.45 * math.sin(b * math.pi / 2) ** 0.9 * (1 + 0.12 * b)) + grow * b))
    K = 28; front = [arch(i / K, yf - deep) for i in range(K + 1)]; inner = [arch(i / K, yf, -0.012) for i in range(K + 1)]; mid_ = _V((0, yf, (z0 + z1) / 2))
    ct_solid(inner + [mid_], [(i, i + 1, K + 1) for i in range(K)] + [(K, 0, K + 1)], INK, "chest", worn=False)                                      # its dark back
    ct_sheet(lambda u, v: arch(u, yf - deep * v, -0.012 * (1 - v)), K, 2, RAW, "chest", thick=0.030, inward=mid_, worn=False)                          # its wall
    ct_solid([_V((x, y, z0 + dz)) for x in (-hw, hw) for y, dz in ((yf, 0), (yf - deep - 0.02, 0), (yf - deep - 0.02, -0.04), (yf, -0.04))], [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (0, 3, 2, 1), (4, 5, 6, 7)], GOLD, "chest")
    ct_tube([arch(i / K, yf - deep - 0.006, 0.010) for i in range(K + 1)], [0.017] * (K + 1), GOLD, "chest", 8, 1); ct_tube([arch(i / K, yf - deep + 0.012, 0.034) for i in range(K + 1)], [0.012] * (K + 1), GOLD, "chest", 6, 1)
    for i in range(3, K - 2, 3): p = arch(i / K, yf - deep, 0.036); q = arch(i / K, yf - deep, 0.085); ct_horn([p, p.lerp(q, 0.5), q + _V((0, -0.012, 0.01))], 0.013, GOLD, "chest", 5, 2, 1)
    for i in range(22):   # ropes of muscle running in to its frame from all over the breast
        k = (i + 0.5) / 22; a = arch(k, yf - deep + 0.022, 0.030); o = _V((a.x, 0, a.z - (z0 + z1) / 2)); o.normalize(); b = a + o * (0.17 + 0.05 * math.sin(i * 2.3)); b.z = min(max(b.z, H.z + 0.10), N.z + 0.0); m_ = a.lerp(b, 0.5); fb = cl_front(b.x, b.z)
        ct_tube([a, _V((m_.x, min(cl_front(m_.x, m_.z) - 0.018, a.y * 0.55 + fb * 0.45), m_.z)), _V((b.x, fb + 0.006, b.z))], [0.026, 0.036, 0.013], RAW, "chest", 6, 2)
    # the one inside it: sat with its knees drawn up, its arms round its shins, its head sunk on them
    c = _V((0, yf - 0.030, z0 + 0.002)); hd = c + _V((0.010, -0.030, 0.178)); cl_skull(hd, 0.036, _V((0.25, -1, -0.30)), ct_mat(cl_skullmat("pale")), "chest", n=12)
    ct_tube([c + _V((0, 0.010, 0.012)), c + _V((0, 0.018, 0.07)), c + _V((0, 0.010, 0.125)), c + _V((0.003, -0.008, 0.155)), c + _V((0.008, -0.022, 0.170))], [0.046, 0.046, 0.052, 0.032, 0.014], PALE, "chest", 10, 3, flat=0.7, up=_V((0, 1, 0)))
    for x in (-1, 1):
        ct_tube([c + _V((x * 0.030, 0.004, 0.020)), c + _V((x * 0.036, -0.030, 0.065)), c + _V((x * 0.030, -0.052, 0.112))], [0.023, 0.021, 0.016], PALE, "chest", 7, 3); ct_tube([c + _V((x * 0.030, -0.053, 0.118)), c + _V((x * 0.030, -0.047, 0.060)), c + _V((x * 0.024, -0.040, 0.012)), c + _V((x * 0.024, -0.062, 0.007))], [0.017, 0.015, 0.010, 0.006], PALE, "chest", 7, 3)
        ct_tube([c + _V((x * 0.050, 0.002, 0.135)), c + _V((x * 0.068, -0.026, 0.095)), c + _V((x * 0.050, -0.066, 0.078)), c + _V((x * -0.010, -0.074, 0.080 + 0.008 * x))], [0.015, 0.013, 0.011, 0.007], PALE, "chest", 6, 3)
    # ropes from the neck and the flanks out to the masts: what makes it so broad
    MX, MY, MZ = 0.41, YB + 0.02, N.z + 0.40
    for x in (-1, 1):
        for i, (a, m_, b, r) in enumerate((((0.07, 0.04, 0.02), (0.20, 0.10, 0.05), (MX - 0.03, MY, 0.02), 0.050), ((0.05, 0.10, 0.03), (0.20, 0.17, 0.12), (MX - 0.02, MY + 0.02, 0.16), 0.036), ((0.24, 0.02, -0.12), (0.34, 0.06, -0.10), (MX, MY - 0.02, -0.12), 0.052), ((0.20, 0.06, -0.52), (0.33, 0.10, -0.34), (MX + 0.01, MY, -0.18), 0.045), ((0.16, 0.10, -0.60), (0.27, 0.15, -0.42), (MX - 0.04, MY + 0.03, -0.24), 0.038))):
            ct_tube([_V((x * a[0], a[1], N.z + a[2])), _V((x * m_[0], m_[1], N.z + m_[2])), _V((x * b[0], b[1], N.z + b[2]))], [r * 1.1, r, r * 0.7], RAW, "chest", 8, 5, bumps=lambda j, q, i=i: 1 + 0.16 * math.sin(3 * q + i + j * 0.12))
    ct_loft(ct_fitted(_V((0, 0, H.z - 0.01)), _V((0, 0, H.z + 0.16)), [(0.20, 0.0), (0.20, 0.026), (0.32, 0.030), (0.62, 0.030), (0.72, 0.026), (0.72, 0.0)], 0.006, n=30, smooth=4), PLATE, "pelvis")
    # ---- what hangs over its right side: bosses and plates taken off the dead ----
    module("Pauldrons")
    sR = J["upperarm01.R"]
    cl_plate(_V((-0.235, cl_front(-0.22, N.z - 0.10) - 0.075, N.z - 0.115)), _V((-0.35, -1, 0.25)), _V((0.25, 0, 1)), 0.20, 0.27, PLATE, "chest", 0.20, 0.9)
    cl_plate(_V((-0.375, -0.055, N.z - 0.045)), _V((-1, -0.55, 0.55)), _V((0.4, 0, 1)), 0.19, 0.29, PLATE, "chest", 0.28, 0.0)
    cl_plate(_V((-0.42, 0.10, N.z - 0.19)), _V((-1, 0.1, 0.25)), _V((0.15, 0, 1)), 0.21, 0.34, IRON, "chest", 0.25, 0.8)
    for c, n_, R in (((-0.300, cl_front(-0.24, N.z - 0.27) - 0.085, N.z - 0.285), (-0.45, -1, 0.05), 0.088), ((-0.44, -0.075, N.z - 0.235), (-1, -0.6, 0.1), 0.075), ((0.255, cl_front(0.22, N.z - 0.07) - 0.055, N.z - 0.075), (0.30, -1, 0.3), 0.092)): cl_disc(_V(c), _V(n_), R, PLATE, GOLD, "chest")
    for q, z, w, h, pt in ((-62, -0.10, 0.17, 0.34, 0.0), (-100, -0.13, 0.19, 0.36, 0.85), (-28, -0.19, 0.12, 0.30, 0.8), (64, -0.12, 0.17, 0.32, 0.8), (102, -0.12, 0.19, 0.36, 0.0)):   # and tassets of them round the hips
        a = math.radians(q); u = _V((math.sin(a), -math.cos(a), 0)); r = ct_outer(a, H.z + z, (0, 0), 0.045); cl_plate(u * r + Z3 * (H.z + z), (u + Z3 * 0.18), Z3, w, h, PLATE if pt == 0 else IRON, f"pelvis+upperleg.{'L' if q > 0 else 'R'}", 0.22, pt)
        if pt == 0: cl_disc(u * (r + 0.014) + Z3 * (H.z + z + 0.02), u + Z3 * 0.18, 0.055, GOLD, IRON, f"pelvis+upperleg.{'L' if q > 0 else 'R'}", 14)
    # ---- the helm ----
    module("Helmet"); hc, X, U, F = ct_head(); hc = hc + U * 0.02
    def helm(p, n, ao, e, base=ct_plate(trim_="gold", etch=0.7)):
        q = p - hc; a, u, f = abs(q.dot(X)), q.dot(U), q.dot(F); C = CT_C
        if f > 0.03:
            if abs(u - 0.012 - a * 0.30) < 0.0075 and 0.012 < a < 0.064: return (*C["emberl"], 1.0) if 0.025 < a < 0.050 else C["ink"]
            if a < 0.0045 and u < 0.0: return C["ink"]
            if u < -0.025 and 0.014 < a < 0.046 and (u * 55) % 1 < 0.36: return C["ink"]
        return base(p, n, ao, e)
    HELM = ct_mat(helm); ct_skull(hc, X, U, F, [(-0.150, 0.022, 0.120, 0.05, 0.0), (-0.120, 0.052, 0.128, 0.085, 0), (-0.05, 0.080, 0.128, 0.105, 0), (0.0, 0.088, 0.122, 0.112, 0), (0.014, 0.096, 0.134, 0.118, 0), (0.026, 0.090, 0.118, 0.112, 0), (0.07, 0.080, 0.098, 0.104, 0), (0.115, 0.054, 0.062, 0.074, 0), (0.150, 0.020, 0.022, 0.026, 0), (0.165, 0.004, 0.004, 0.004, 0)], HELM, "head", 26, sharp=40)
    ct_tube([hc + F * 0.122 + U * 0.02, hc + F * 0.104 + U * 0.065, hc + F * 0.052 + U * 0.132, hc + U * 0.165, hc - F * 0.075 + U * 0.115], [0.009, 0.011, 0.012, 0.012, 0.006], GOLD, "head", 6, 3)
    for x in (-1, 1):   # two horns that rise apart and curl back in to face each other
        h_ = [hc + X * (x * a) + U * b + F * c_ for a, b, c_ in ((0.055, 0.085, 0.0), (0.105, 0.165, 0.005), (0.172, 0.265, 0.0), (0.182, 0.375, -0.005), (0.128, 0.455, -0.005), (0.066, 0.450, 0.0), (0.058, 0.402, 0.004))]
        ct_horn(h_, 0.050, None, "head", 10, 40, 5, tip=0.004, flat=0.7, colour="ivoryk", power=0.45)
    # ---- the masts, their shrouds, and what is slung between them ----
    module("Back")
    for x in (-1, 1):
        top = _V((x * MX, MY, MZ)); foot = _V((x * (MX - 0.02), MY, N.z - 0.42))
        ct_tube([foot, foot.lerp(top, 0.3), foot.lerp(top, 0.60), foot.lerp(top, 0.80), top - Z3 * 0.05, top + _V((x * 0.012, -0.012, 0.015)), top + _V((x * 0.030, -0.040, 0.050)), top + _V((x * 0.040, -0.075, 0.052))], [0.105, 0.125, 0.104, 0.084, 0.108, 0.092, 0.050, 0.008], SHROUD, "chest", 18, 4, sharp=70, bumps=lambda j, q, x=x: 1 + 0.14 * math.sin(5 * q + 0.30 * j + x) + 0.06 * math.sin(9 * q - 0.2 * j))
        for i in range(6):   # its torn ends, blown outward
            zz = MZ - 0.06 - 0.105 * i; o = _V((x * (MX + 0.05), MY + 0.02 * (i % 2), zz)); L = 0.17 + 0.07 * math.sin(i * 1.9 + x)
            ct_sheet(lambda u, v, o=o, L=L, i=i: o + _V((x * (L * v * 0.75 + 0.01), 0.05 * math.sin(v * 3 + i) + 0.07 * (u - 0.5) + 0.02 * math.sin(u * 9 + v * 4), -L * v * v * 0.9 - (0.17 * u) * (1 - 0.75 * v))), 4, 5, SHROUD, "chest", thick=0.007, sharp=70)
        loop = [_V((x * MX, MY, 0)) + _V((math.sin(q) * 0.112, -math.cos(q) * 0.112, MZ - 0.10 - 0.030 * q)) for q in (0.55 * i for i in range(25))]; ct_chain(loop, 0.0135, CHAIN, "chest", n=5)
        for i, (z_, sag) in enumerate(((-0.13, 0.10), (-0.20, 0.07), (-0.29, 0.03))):   # from the masts in to the neck, before and behind
            a = _V((x * (MX - 0.09), MY - 0.03, MZ + z_)); b = N + _V((x * 0.075, 0.02 + 0.05 * i, 0.05 - 0.03 * i)); ct_chain([a, a.lerp(b, 0.5) - Z3 * sag, b], 0.0135, CHAIN, "chest", n=5)
    for i, z_ in enumerate((N.z + 0.06, N.z + 0.02)): ct_chain([N + _V((math.sin(q) * 0.115, 0.03 - math.cos(q) * 0.125, z_ - N.z - 0.02 * math.cos(q))) for q in (2 * math.pi * k / 16 for k in range(17))], 0.0125, CHAIN, "chest", n=5)
    YC = lambda x, z: MY + 0.13 - 0.55 * x * x + 0.05 * sstep((N.z - z) / 0.4)
    hang = [(-0.32, -0.02), (-0.165, 0.045), (0.0, -0.01), (0.165, 0.05), (0.32, 0.0)]; zt = N.z - 0.20
    for i, (x, dz) in enumerate(hang):   # five gaunt dead on a chain across its back
        cl_corpse(_V((x, YC(x, zt) + 0.050, zt + dz)), 0.50 + 0.04 * math.sin(i * 2), _V((x * 0.9, 1, 0)).normalized(), DEAD, "chest", i + 1)
        ct_chain([_V((x + 0.05 * s_, YC(x, zt) + 0.075 + 0.015 * (s_ == 0), zt + dz - 0.13 - 0.035 * abs(s_))) for s_ in (-1.6, -0.8, 0, 0.8, 1.6)], 0.0085, CHAIN, "chest", n=5)
    for a, b, sag in ((-0.42, 0.0, 0.10), (0.0, 0.42, 0.10), (-0.42, -0.14, 0.05), (0.14, 0.42, 0.05), (-0.30, 0.30, 0.16)):
        pts = [_V((a + (b - a) * t, YC(a + (b - a) * t, N.z) + 0.022, (N.z + 0.10 if abs(a + (b - a) * t) > 0.3 else N.z + 0.03) - sag * 4 * t * (1 - t) - 0.03)) for t in (k / 8 for k in range(9))]; ct_chain(pts, 0.0125, CHAIN, "chest", n=5)
        for k in (2, 5): cl_skull(pts[k] + _V((0.0, 0.030, -0.035)), 0.040, _V((0.2 * math.sin(k + a * 9), 1, -0.1)), SKULL, "chest", n=9)
    for x in (-1, 1): cl_disc(_V((x * MX, MY + 0.105, MZ - 0.30)), _V((x * 0.2, 1, 0.1)), 0.070, PLATE, GOLD, "chest", 16)
    # ---- the cloak in the seat colour, and the tendrils that trail under it ----
    module("Accent")
    def cloak(u, v):
        x = (2 * u - 1) * (0.45 + 0.05 * v); z = N.z + 0.04 + 0.13 * abs(2 * u - 1) ** 2 - (0.74 + 0.03 * math.sin(u * 7)) * v
        if v > 0.99: z += 0.16 * abs(_nz.noise(_V((u * 8, 3.5, 1))))
        return (x, YC(x, z) + 0.016 * math.sin(u * 40 + v) * min(1, v * 3 + 0.2), z)
    ct_sheet(cloak, 34, 10, "accentcloth", "chest", thick=0.011, inward=(0, -0.2, N.z - 0.3), sharp=60)
    fy = min(cl_front(x, H.z + 0.02) for x in (-0.05, 0, 0.05)) - 0.045
    ct_sheet(lambda u, v: ((u * 2 - 1) * (0.082 + 0.02 * v), fy - 0.05 * min(1, v * 2) + 0.012 * math.sin(u * 13) * min(1, v * 2), H.z + 0.03 - 0.60 * v + (0.12 * abs(_nz.noise(_V((u * 5, 9, 2)))) if v > 0.99 else 0)), 10, 9, "accentcloth", None, thick=0.011, inward=(0, 0, H.z - 0.3), sharp=60)
    module("Robe")
    for i in range(30):
        t = (i % 15 + 0.5) / 15; row = i // 15; q = math.radians(76 + 208 * t + 5 * row); w = lambda k: _nz.noise(_V((i * 1.7, k * 2.3, 0.7))); u = _V((math.sin(q), -math.cos(q), 0)); side = _V((-u.y, u.x, 0)); r0 = 0.20 + 0.05 * row; low = G + 0.03 + 0.20 * abs(w(9)) + (0.10 if row else 0.0); zt_ = H.z + 0.20 - 0.05 * row
        pts = [u * (r0 + (0.17 + 0.10 * abs(w(k))) * (k / 6) ** 0.7) + side * (0.09 * w(k + 20) * min(1, k / 2)) + Z3 * (zt_ + (low - zt_) * k / 6) for k in range(6)]; pts.append(pts[-1] + u * 0.07 + side * 0.10 * (1 if w(3) > 0 else -1) + Z3 * 0.035)
        ct_tube(pts, [0.040, 0.044, 0.040, 0.034, 0.027, 0.018, 0.003], RAW, None, 5, 2, sharp=85)
