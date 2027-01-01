# The Cult's Amalgam (class E, 60 mm), on the owner's references as cues only (docs/art-pipeline.md). Run by make_figures.py in its own
# names, after figures_court.py (shapes, paints) and figures_sultanate_lion.py (Field: flesh as one skin round solids). Built in inches as
# drawn, the face toward -y; x > 0 is its own left.


def amalgam():
    # Amalgam: a company of the dead grown into one body, and all it was armed with grown in too. Two legs twisted out of many, each on
    # three men's feet; a belly torn open like a second jaw, ribs for teeth, its bowels and a belt of rounds hanging out; the right arm a
    # sheaf of gun barrels, the left three men's arms wound together with a blade in each fist. What is ours: it has no head but a siege
    # mortar, risen up its throat until the gums closed round the muzzle; the helmets of the men it is made of still sit on them where they
    # sank into its hide; half a gun carriage's wheel stands out of its back; and it still carries their colours, torn, on a broken staff
    # (the seat colour, with the shroud over its left shoulder and the rags at its loins).
    global UV_ANGLE, RIG_SKIN, TEX_MOST
    ct_begin(tex=512, body=30000, skin="75605a", skind="3e2e2e", skinl="947e76", skinh="ab978d", ochre="765a4e", ochrel="95796a", mauve="6c575b", mauvel="8c767a", seam="3a1618", bruise="5a4346", bruised="32201f", raw="7c1816", rawd="3a080a", gum="66403e", gumd="3e2424", guml="866058",
             gut="6e2a32", gutd="3c1018", gutl="925058", blood="640a08", bloodd="260304", face="a29288", faced="5c4a46", facel="bcaca0", mud="282019", tooth="ac9870", toothd="7a5c34", toothl="d2c69e", helm="593a28", helmd="2a1a12", helml="805636",
             gun="6a3f25", gund="301c13", gunl="9a5e30", iron="2a2b30", irond="121316", ironl="50525a", brass="9a6e26", brassd="4e3412", brassl="e0b252", rustm="74401f", rustmd="381d10", rustml="9e5e2a", wood="4c3420", woodd="2c1c10", woodl="6e5032", blade="8c8e90", bladed="4a4c50", bladel="d4d8da", gas="b8d83a", gasl="f0ffa0", gasd="4c6a14", soot="0a0908", boot="2a211a", bootd="120e0b", bootl="4c3e30", wrap="7a6c50", glass="101414")
    UV_ANGLE = 82; TEX_MOST = {"Body": 1792, "Helmet": 768, "Weapon": 640, "Chest": 768, "Hip": 640, "Back": 1024, "Accent": 896, "Dead": 896}
    C = CT_C; X, Y, Z = _V((1, 0, 0)), _V((0, 1, 0)), Z3; fast = bool(os.environ.get("FIG_FAST")); import random; rnd = random.Random(5); W = lambda a, b, c: _V((a, b, c))
    J = ct_joints((0.500, 0.020, 1.400), (0.800, -0.060, 1.020), (0.770, -0.360, 0.720), (0.270, 0.040, 0.760), (0.370, -0.130, 0.420), (0.390, -0.060, 0.120), (0, -0.240, 1.440), (0, -0.640, 1.700),
                  right={"upperarm01": (-0.500, 0.020, 1.370), "lowerarm01": (-0.780, 0.060, 1.040), "wrist": (-0.680, -0.360, 1.000), "upperleg01": (-0.270, 0.080, 0.760), "lowerleg01": (-0.370, 0.080, 0.430), "foot": (-0.400, 0.230, 0.120)})
    m0, m1 = W(0, -0.200, 1.440), W(0.010, -0.660, 1.720); hf = (m1 - m0).normalized(); hx = X; hu = hx.cross(hf); hu = hu if hu.z > 0 else -hu    # the mortar's line
    hp = lambda a, u, f: m1 + hx * a + hu * u + hf * f

    # ---- the flesh ----
    F = Field()
    F.ball((0, 0.090, 0.840), (0.360, 0.290, 0.230), "pelvis").ball((0, -0.080, 1.020), (0.400, 0.340, 0.280), "chest", 0.08).ball((0, 0.080, 1.330), (0.500, 0.390, 0.310), "chest", 0.10).ball((0.050, 0.170, 1.560), (0.380, 0.310, 0.230), "chest", 0.08)
    F.ball((0.500, 0.040, 1.430), (0.290, 0.270, 0.260), "upperarm.L", 0.05).ball((-0.480, 0.040, 1.390), (0.260, 0.260, 0.240), "upperarm.R", 0.05)
    F.ball((0.200, -0.270, 1.260), (0.210, 0.130, 0.170), "chest", 0.02).ball((-0.210, -0.260, 1.240), (0.200, 0.130, 0.180), "chest", 0.02)
    F.cone(m0, m0.lerp(m1, 0.50), 0.250, 0.185, "chest", 0.06)
    def lumps(o, dirs, size, bone, only=None, k=0.010):   # swellings, no two alike
        own = Field(); own.parts = [q for q in F.parts if (only is None or q[2] in only)]
        for d in dirs:
            c = own.cast(_V(o), d, 0.0, 0.9); r = size * rnd.uniform(0.55, 1.35); n = own.normal(c); F.ball(c - n * r * 0.45, (r * rnd.uniform(0.95, 1.3), r * rnd.uniform(0.85, 1.1), r), bone, k)
    ball_dirs = lambda n, keep: [d for d in (_V((math.sqrt(max(0, 1 - z * z)) * math.cos(2.39996 * i), math.sqrt(max(0, 1 - z * z)) * math.sin(2.39996 * i), z)) for i, z in ((i, 1 - 2 * (i + 0.5) / n) for i in range(n))) if keep(d)]
    lumps((0, 0.08, 1.30), ball_dirs(60, lambda d: d.y > 0.05 and d.z > -0.6), 0.085, "chest", {"chest"})
    lumps((0, 0.05, 0.90), ball_dirs(40, lambda d: abs(d.x) > 0.62 and d.z > -0.6), 0.075, "pelvis", {"pelvis", "chest"})
    lumps((0.50, 0.04, 1.43), ball_dirs(30, lambda d: d.x > 0.1 or d.y > 0.5), 0.070, "upperarm.L", {"upperarm.L"}); lumps((-0.48, 0.04, 1.39), ball_dirs(26, lambda d: d.x < -0.1 or d.y > 0.5), 0.062, "upperarm.R", {"upperarm.R"})
    grubs = []; faces = []; mouths = []
    def hand(wr, fw, up, bone, k=1.0, curl=0.3, spread=1.0):   # a dead man's hand
        fw = _V(fw).normalized(); up = _V(up); up = (up - fw * up.dot(fw)).normalized(); tr = fw.cross(up)
        F.ball(wr + fw * 0.040 * k, (0.034 * k, 0.040 * k, 0.018 * k), bone, 0.02, tilt=(tr, fw, up))
        for i in range(4):
            j = i - 1.5; b = wr + fw * (0.066 - 0.004 * j * j) * k + tr * j * 0.017 * k; f2 = (fw + tr * j * 0.20 * spread).normalized(); L_ = (0.066 - 0.007 * abs(j - 0.3)) * k
            grubs.append(([b - f2 * 0.012, b + f2 * L_ * 0.45 + up * 0.006, b + f2 * L_ * 0.85 - up * curl * L_ * 0.5, b + f2 * L_ * 1.05 - up * curl * L_ * 1.1], bone, 0.0115 * k))
        b = wr + fw * 0.022 * k + tr * 0.026 * k; grubs.append(([b, b + (tr + fw * 0.6).normalized() * 0.034 * k, b + (tr * 0.55 + fw).normalized() * 0.066 * k], bone, 0.0125 * k))
    def limb(a, b, c, bone, r=0.050, up=(0, 0, 1), k=1.0, curl=0.3, spread=1.2):   # a man's arm hanging out of it
        a, b, c = _V(a), _V(b), _V(c); F.line([a, a.lerp(b, 0.5), b, b.lerp(c, 0.35), c], [r * 1.15, r, r * 0.76, r * 0.84, r * 0.50], bone, 0.022); hand(c, c - b, up, bone, k, curl, spread)
    # the right arm: three men's arms about a sheaf of guns
    def twist(a, b, ra, rb, turns, n, r, bone, ph=0.0, grow=1.0):
        d, s_, f_ = ct_frame(a, b); out = []
        for i in range(n):
            pts = []
            for t in (0, 0.2, 0.4, 0.6, 0.8, 1.0): q = ph + 2 * math.pi * (i / n + turns * t); R_ = ra + (rb - ra) * t; pts.append(a.lerp(b, t) + (s_ * math.cos(q) + f_ * math.sin(q)) * R_)
            F.line(pts, [r * (1.0 + 0.22 * math.sin(2.2 * t + i)) * (1 + (grow - 1) * t / 5) for t in range(6)], bone, 0.012); out.append(pts)
        return out
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"; big = 1.10 if s == "L" else 1.0
        F.cone(sh, el, 0.190 * big, 0.130 * big, ua, 0.06); twist(sh.lerp(el, 0.10), el, 0.140 * big, 0.100 * big, 0.38 * x, 5, 0.070, ua, 0.4)
        F.ball(el, (0.135 * big,) * 3, la, 0.04); F.cone(el, el.lerp(wr, 0.8), 0.110 * big, 0.080 * big, la, 0.04); twist(el, wr, 0.100 * big, 0.078 * big, 0.40 * x, 3 if s == "L" else 4, 0.070 if s == "L" else 0.058, la, 1.2)
        # legs: thighs and shins of several men wound together
        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; ul, ll = f"upperleg.{s}", f"lowerleg.{s}"
        F.cone(hip, kn, 0.185, 0.135, ul, 0.07); twist(hip + Z * 0.02, kn, 0.150, 0.120, 0.24 * x, 5, 0.084, ul, 0.9)
        F.ball(kn, (0.150, 0.150, 0.120), ll, 0.05).cone(kn, W(an.x, an.y, 0.06), 0.130, 0.110, ll, 0.04); twist(kn + Z * 0.02, W(an.x, an.y, 0.06), 0.105, 0.115, 0.22 * x, 5, 0.064, ll, 0.3, 1.0)
        lumps(kn, ball_dirs(12, lambda d: d.y < 0.4 and abs(d.z) < 0.6), 0.048, ll, {ll})
    CORE = Field(); CORE.parts = list(F.parts)

    # cords of hide stretched over it, from one body to the next
    def cord(pts, r, bone, k=0.020, up=0.0):
        own = Field(); own.parts = CORE.parts; line = [own.on(p, up) for p in ct_line([_V(p) for p in pts], 4)]; n = len(line) - 1; F.line(line, [r * (0.75 + 0.5 * abs(2 * i / n - 1)) for i in range(n + 1)], bone, k)
    for pts, r, b in (([(0.10, -0.36, 1.36), (0.28, -0.34, 1.40), (0.48, -0.24, 1.40), (0.66, -0.16, 1.22)], 0.034, "chest"), ([(0.16, -0.42, 1.24), (0.34, -0.32, 1.30), (0.52, -0.20, 1.30)], 0.026, "chest"), ([(-0.12, -0.38, 1.34), (-0.30, -0.33, 1.36), (-0.50, -0.22, 1.32), (-0.70, -0.12, 1.16)], 0.032, "chest"),
                      ([(-0.18, -0.40, 1.16), (-0.36, -0.28, 1.22), (-0.52, -0.16, 1.20)], 0.026, "chest"), ([(0.34, -0.22, 0.98), (0.36, -0.14, 0.82), (0.34, -0.16, 0.62)], 0.034, "pelvis"), ([(-0.36, -0.20, 0.98), (-0.38, -0.08, 0.82), (-0.36, -0.06, 0.60)], 0.034, "pelvis"),
                      ([(0.42, 0.10, 1.12), (0.42, 0.14, 0.92), (0.36, 0.12, 0.70)], 0.036, "pelvis"), ([(-0.40, 0.16, 1.12), (-0.42, 0.18, 0.92), (-0.36, 0.20, 0.70)], 0.036, "pelvis"), ([(0.10, 0.50, 1.30), (0.16, 0.46, 1.06), (0.20, 0.34, 0.80)], 0.036, "chest"), ([(-0.14, 0.48, 1.20), (-0.16, 0.44, 1.02), (-0.22, 0.36, 0.76)], 0.036, "chest")):
        cord(pts, r, b)
    # the throat and the gums: the hide has climbed the mortar and closed round its muzzle in a thick lip
    for i in range(9):
        a = 2 * math.pi * i / 9 + 0.2; o = hx * math.cos(a) + hu * math.sin(a); b = m0 + o * 0.25 + hf * 0.02
        F.line([b, m0.lerp(m1, 0.42) + o * 0.196, hp(0, 0, -0.10) + o * 0.186, hp(0, 0, -0.030) + o * 0.186], [0.046, 0.032, 0.026, 0.034], "head", 0.018)
    F.line([hp(0, 0, -0.028) + (hx * math.cos(a) + hu * math.sin(a)) * 0.192 for a in (2 * math.pi * i / 22 for i in range(23))], [0.047 + 0.009 * math.sin(i * 2.6) for i in range(23)], "head", 0.016)
    F.line([hp(0, 0, -0.105) + (hx * math.cos(a) + hu * math.sin(a)) * 0.178 for a in (2 * math.pi * i / 18 for i in range(19))], [0.034 + 0.008 * math.sin(i * 2.1) for i in range(19)], "head", 0.016)

    # ---- the men in it: arms, heads ----
    limb((0.40, -0.20, 1.08), (0.50, -0.42, 0.98), (0.42, -0.58, 0.86), "chest", 0.046, (0.3, -0.6, 0.6))                      # one reaches out under the left arm
    limb((-0.36, -0.22, 0.96), (-0.44, -0.36, 0.82), (-0.40, -0.44, 0.64), "pelvis", 0.044, (-0.6, -0.6, 0.0))                  # one hangs by the right hip
    limb((0.44, 0.24, 1.16), (0.62, 0.40, 1.04), (0.66, 0.44, 0.86), "chest", 0.046, (0.6, 0.6, 0.2))                           # one behind
    limb((0.30, 0.02, 1.74), (0.36, -0.06, 1.90), (0.30, -0.20, 1.98), "chest", 0.044, (0.0, -0.3, 1.0), curl=0.6, spread=1.6)  # and one out of the hump, still reaching for the light
    limb((-0.42, 0.32, 1.08), (-0.52, 0.50, 0.96), (-0.44, 0.56, 0.80), "chest", 0.044, (-0.5, 0.8, 0.0))
    def back(c, way, bone, k=1.0):   # a man face down in it: his backbone, his ribs, his shoulder blades
        way = _V(way).normalized(); own = Field(); own.parts = CORE.parts; c = _V(c); n = own.normal(own.on(c)); way = (way - n * way.dot(n)).normalized(); sd = n.cross(way)
        for i in range(8): q = own.on(c + way * (0.030 * (i - 3.5)) * k, 0.006); F.ball(q, (0.0190 * k, 0.0150 * k, 0.0190 * k), bone, 0.010, tilt=(sd, way, n))
        for x in (1, -1):
            for i in range(5): o = c + way * (0.036 * (i - 2.6)) * k; F.line([own.on(o + sd * x * 0.022 * k, 0.002), own.on(o + sd * x * 0.068 * k - way * 0.008 * k, 0.010 * k), own.on(o + sd * x * 0.112 * k - way * 0.034 * k, 0.002)], [0.0125 * k, 0.0140 * k, 0.0095 * k], bone, 0.010)
            q = own.on(c + way * 0.118 * k + sd * x * 0.072 * k, 0.004); F.ball(q, (0.040 * k, 0.056 * k, 0.018 * k), bone, 0.014, tilt=((sd - way * 0.35 * x).normalized(), (way + sd * 0.35 * x).normalized(), n))
    back((0.020, 0.020, 1.780), (0.25, 0.90, 0.2), "chest", 1.75); back((0.02, 0.46, 1.34), (-0.25, 0.1, 1.0), "chest", 1.75); back((0.44, -0.10, 0.60), (0.1, 0.0, 1.0), "upperleg.L", 0.9); back((-0.44, 0.24, 0.62), (-0.1, 0.2, 1.0), "upperleg.R", 0.9)
    HEADS = [  # where, the way it faces, the way its crown points, how far out it stands, what is on it
        (0.255, -0.400, 1.330, (0.40, -0.90, 0.00), (0.20, -0.25, 1.0), "mask"), (-0.300, -0.330, 1.440, (-0.40, -0.90, -0.15), (-0.25, -0.15, 1.0), "bowl"), (0.700, 0.060, 1.560, (0.90, -0.25, 0.10), (0.45, 0.10, 1.0), "bowl"),
        (-0.260, 0.130, 1.690, (-0.75, -0.55, 0.30), (-0.35, 0.10, 1.0), "spike"), (0.170, 0.420, 1.660, (0.30, 0.95, 0.10), (0.10, 0.45, 1.0), "bowl"), (-0.660, 0.080, 1.500, (-0.85, 0.35, 0.1), (-0.50, 0.10, 1.0), "mask"), (-0.120, -0.470, 0.960, (-0.10, -0.95, 0.20), (0.75, -0.20, 0.7), "bare")]
    heads = []
    for hx_, hy_, hz_, look, crown, kind in HEADS:
        look = _V(look).normalized(); up = _V(crown); up = (up - look * up.dot(look)).normalized(); sd = up.cross(look).normalized(); c = _V((hx_, hy_, hz_)); bone = "chest" if abs(hx_) < 0.5 else ("upperarm.L" if hx_ > 0 else "upperarm.R")
        if kind != "bare": c = CORE.on(c, 0.012)
        else: c = _V((hx_, hy_, hz_))
        F.ball(c, (0.074, 0.084, 0.092), bone, 0.02, tilt=(sd, look, up)).ball(c + look * 0.030 - up * 0.052, (0.050, 0.052, 0.048), bone, 0.02, tilt=(sd, look, up))
        F.cone(c - up * 0.07 - look * 0.02, CORE.on(c - up * 0.17, -0.03), 0.060, 0.090, bone, 0.05); heads.append((c, look, up, sd, bone, kind)); faces.append((c, look, up, kind))
        if kind != "mask": mouths.append((c + look * 0.086 - up * 0.052, look, up, sd))
    BARE_ = Field(); BARE_.parts = list(F.parts)

    # ---- what is torn open ----
    CUT = Field(); CUT.ball((0.0, -0.470, 0.985), (0.190, 0.230, 0.270), "x", 0.02).ball((0.02, -0.40, 0.80), (0.130, 0.200, 0.120), "x", 0.03)
    for c, look, up, sd in mouths: CUT.ball(c, (0.024, 0.040, 0.034), "x", 0.004, tilt=(sd, look, up))
    CUT.cone(hp(0, 0, -0.30), hp(0, 0, 0.20), 0.140, 0.140, "x", 0.004)
    pits = []
    def cells(o, d, r, bones, turn=0.0, many=6):   # holes eaten in it, in clusters
        own = Field(); own.parts = [q for q in BARE_.parts if q[2] in bones]; c = own.cast(_V(o), _V(d), 0.0, 0.9); n = own.normal(c); a = n.orthogonal().normalized(); b = n.cross(a); a, b = a * math.cos(turn) + b * math.sin(turn), b * math.cos(turn) - a * math.sin(turn)
        for u, v, k in [(0, 0, 1.0), (1.85, 0.5, 0.72), (0.6, 1.85, 0.62), (-1.4, 1.2, 0.60), (-1.0, -1.5, 0.70), (1.1, -1.45, 0.52)][:many]: q = own.on(c + a * u * r + b * v * r); pits.append((q, own.normal(q), r * k))
    cells((0.50, 0.04, 1.43), (0.75, -0.65, 0.25), 0.040, {"upperarm.L"}, 0.3); cells((0, 0.08, 1.35), (-0.45, 0.80, 0.20), 0.044, {"chest"}, 1.0, 5); cells(J["upperleg01.L"].lerp(J["lowerleg01.L"], 0.6), (0.5, -0.8, 0.1), 0.040, {"upperleg.L"}, 0.8, 5)
    cells(J["lowerarm01.R"], (-0.8, -0.3, 0.6), 0.032, {"lowerarm.R"}, 1.9, 4); cells(J["lowerleg01.R"], (-0.5, -0.8, 0.1), 0.036, {"lowerleg.R"}, 1.2, 4); cells((0, 0.1, 1.5), (-0.30, 0.10, 1.0), 0.036, {"chest"}, 0.2, 4)
    for q, m, r in pits: a = m.orthogonal().normalized(); CUT.ball(q + m * r * 0.1, (r * 0.92, r * 0.92, r * 1.5), "x", 0.003, tilt=(a, m.cross(a), m))
    def skin_at(P):
        d = F.at(P); c = CUT.at(P); k = 0.012; h_ = _np.maximum(k - _np.abs(d + c), 0) / k; return _np.maximum(_np.maximum(d, -c) + h_ * h_ * k * 0.25, 0.002 - P[:, 2])

    BELLY = _V((0, -0.44, 0.96))
    def hide(p, n, ao, e):
        g = _nz.noise(p * 8) + 0.4 * _nz.noise(p * 25); s = n.dot(PSX_LIGHT) + 0.12 * g
        f = (p - hp(0, 0, 0)).dot(hf); rad = ((p - hp(0, 0, 0)) - hf * f).length
        if f > -0.145 and rad < 0.27:                                       # the gums
            if rad < 0.150: return C["soot"]
            c = C["guml"] if s > 0.45 else (C["gum"] if s > -0.25 else C["gumd"]); return psx_lit(c.lerp(C["skin"], 0.75 * sstep((-0.075 - f + 0.02 * g) / 0.05)), n, max(ao, 0.65), p=p)
        for c, look, up, sd in mouths:
            q = p - c
            if (q.dot(sd) / 0.024) ** 2 + (q.dot(up) / 0.034) ** 2 < 1.0 and -0.05 < q.dot(look) < 0.012: return C["bloodd"]
        for q, m, r in pits:
            d = (p - q).length / r
            if d < 1.55 and (p - q).dot(m) < -0.10 * r: return psx_lit(C["bloodd"] if (p - q).dot(m) < -0.40 * r else C["raw"], n, 1, p=p)
            if d < 2.2 + 0.3 * g: return psx_lit(C["raw"].lerp(C["skin"], sstep((d - 1.1) / 1.2)), n, max(ao, 0.6), p=p)
        for c, look, up, kind in faces:                                     # the faces are paler than what they sank into
            q = p - c
            if q.length < 0.125 and q.dot(look) > -0.05:
                k = sstep((0.125 - q.length) / 0.03); b = C["facel"] if s > 0.5 else (C["face"] if s > -0.2 else C["faced"]); c2 = b if ao > 0.5 else b.lerp(C["bruise"], 0.5)
                if q.dot(up) < -0.05 and abs(_nz.noise(_V((p.x * 40, p.y * 40, p.z * 6)))) < 0.16: c2 = c2.lerp(C["blood"], 0.7)
                if k > 0.35: return psx_lit(c2, n, max(ao, 0.65), p=p)
        tone = _nz.noise(p * 2.3 + _V((5, 2, 1))) + 0.08 * _nz.noise(p * 6)  # many men: many colours of dead skin
        edge = min(abs(tone - 0.17), abs(tone + 0.19)); lit = 0.85 * sstep((s + 0.02) / 0.50)
        c = C["skin"].lerp(C["skinl"], lit)      # one hide runs into the next: hard-edged blotches read as camouflage
        for k_, w_ in (("ochre", sstep((tone - 0.05) / 0.28)), ("mauve", sstep((-tone - 0.07) / 0.28))): c = c.lerp(C[k_].lerp(C[k_ + "l"], lit), w_)
        c = c.lerp(C["skinh"], 0.70 * sstep((s - 0.55) / 0.4))
        if edge < 0.020: c = c.lerp(C["seam"], 0.40 * sstep((0.020 - edge) / 0.016))      # and raw seams where one was joined to the next
        c = c.lerp(C["skind"], 0.60 * sstep((-0.10 - s) / 0.6))
        if ao < 0.82: c = c.lerp(C["bruise"], min(0.65, (0.82 - ao) * 1.8))
        if ao < 0.60: c = c.lerp(C["raw"].lerp(C["bruised"], 0.55), min(0.65, (0.60 - ao) * 2.0))
        v = abs(_nz.noise(p * 7.0 + _V((1, 5, 9))))
        if v < 0.028 and _nz.noise(p * 3.1) > -0.05: c = c.lerp(C["bruise"], 0.40 * sstep((0.028 - v) / 0.020))
        in_ = (p - BELLY); t = math.sqrt((in_.x / 0.27) ** 2 + (in_.z / 0.36) ** 2)
        if p.y < -0.05 and t < 1.35 + 0.25 * g:                              # its belly: raw round the tear, black-red within
            deep = float(CUT.at(_np.array([[p.x, p.y, p.z]]))[0]) < 0.012
            if deep and t < 1.15: return psx_lit(C["raw"] if ao > 0.75 and g > -0.1 else (C["rawd"] if ao > 0.45 else C["bloodd"]), n, max(ao, 0.6), metal=g > 0.2, p=p)
            c = c.lerp(C["blood"], 0.85 * sstep((1.35 + 0.25 * g - t) / 0.30))
        if p.y < -0.12 and p.z < 0.86 and abs(p.x) < 0.42 and _nz.noise(_V((p.x * 24, p.y * 10, p.z * 3))) > 0.08 + 0.9 * abs(p.x) * abs(p.x) + 0.5 * max(0, 0.45 - p.z): c = c.lerp(C["blood"], 0.80)   # what has run from it
        low = sstep((0.30 - p.z + 0.06 * g) / 0.22); c = c.lerp(C["mud"], 0.65 * low)
        return psx_lit(c, n, max(ao, 0.60), p=p)
    module("Body"); ln_mesh(skin_at, (-1.08, -0.86, -0.02), (1.08, 0.78, 2.10), 0.0115 if not fast else 0.020, 27000 if not fast else 12000, ct_mat(hide), None, 1)
    RIG_SKIN = (lambda P: BARE_.bones(P, 0.030), {"Body"})
    def fingers(p, n, ao, e): s = n.dot(PSX_LIGHT); return psx_lit(C["skinh"] if s > 0.4 else (C["skinl"] if s > -0.2 else C["skin"]), n, max(ao, 0.6), p=p)
    FG = ct_mat(fingers)
    for pts, bone, r in grubs: ct_tube(pts, [r, r * 1.05, r * 0.95, r * 0.6][:len(pts)], FG, bone, 6, 2)

    # ---- paints for what it swallowed ----
    muzzles = []
    def metal(tone, blood=0.0, rust=0.30, wear=0.004):
        def f(p, n, ao, e):
            s = n.dot(PSX_LIGHT); g = _nz.noise(p * 22) + 0.4 * _nz.noise(p * 60)
            if any((p - m).length < 1.9 * r_ and (p - m).dot(d_) > -1.4 * r_ for m, d_, r_ in muzzles): return psx_lit(C["ironl"] if s > 0.55 else (C["iron"] if s > -0.25 else C["irond"]), n, max(ao, 0.65), metal=True, p=p)
            if e < wear and g > -0.25: return psx_lit(C[tone + "l"], n, max(ao, 0.7), metal=True, p=p)
            c = C[tone + "l"] if s > 0.55 else (C[tone] if s > -0.25 else C[tone + "d"])
            if g > 0.5 - rust: c = c.lerp(C["rustml"] if s > 0.3 else C["rustm"], 0.62)
            if blood and _nz.noise(p * 13 + _V((4, 4, 4))) > 0.45 - blood: c = C["blood"] if s > 0 else C["bloodd"]
            return psx_lit(c, n, max(ao, 0.62), metal=True, p=p)
        return ct_mat(f)
    GUN, IRON, HELM, BRASS, BLADE = metal("gun", rust=0.10), metal("rustm", rust=0.1, wear=0.005), metal("helm", rust=0.10), metal("brass", rust=0.0), metal("blade", blood=0.20, rust=0.10, wear=0.006)
    def timber(p, n, ao, e):
        s = n.dot(PSX_LIGHT); g = _nz.noise(_V((p.x * 50, p.y * 50, p.z * 12))); c = C["woodl"] if s > 0.45 or e < 0.004 else (C["wood"] if s > -0.3 else C["woodd"]); return psx_lit(c.lerp(C["woodd"], 0.6) if g > 0.25 else c, n, max(ao, 0.6), p=p)
    WOOD = ct_mat(timber); DARK = ct_mat(ct_dark)
    def barrel(a, b, r, m, bone, flare=1.25, seg=12, bands=()):   # a gun's barrel, bored
        L_ = (b - a).length; prof = [(0, r)]
        for t in bands: prof += [(L_ * t - 0.012, r), (L_ * t - 0.011, r * 1.22), (L_ * t + 0.011, r * 1.22), (L_ * t + 0.012, r)]
        muzzles.append((b, (b - a).normalized(), r * flare)); prof += [(L_ - r * 1.5, r), (L_ - r * 1.45, r * flare), (L_, r * flare), (L_ + 0.001, r * 0.70)]; ct_turned(a, b, prof, m, bone, seg, caps=(True, False)); d = (b - a).normalized(); ct_turned(b - d * r * 2.0, b + d * 0.001, [(0, r * 0.71), (r * 2.0, r * 0.71)], DARK, bone, seg, caps=(True, False))

    # ---- the mortar in its throat, and its teeth ----
    module("Helmet")
    def mortar(p, n, ao, e):
        q = p - m1; f = q.dot(hf); rad = (q - hf * f).length
        if rad < 0.126 and f < -0.004:                                       # down the bore: gas, alight
            g = _nz.noise(p * 16)
            if f < -0.20: return (*(C["gasl"] if rad < 0.060 + 0.03 * g else C["gas"]), 1.0)
            if f < -0.135 + 0.03 * g: return (*C["gasd"], 1.0)
            return C["gund"]
        s = n.dot(PSX_LIGHT); g = _nz.noise(p * 24)
        if f > 0.085: return psx_lit(C["ironl"] if s > 0.6 else (C["iron"] if s > -0.2 else C["irond"]), n, max(ao, 0.65), metal=True, p=p)     # the rim
        c = C["gunl"] if s > 0.5 or e < 0.004 else (C["gun"] if s > -0.2 else C["gund"]); return psx_lit(c.lerp(C["rustm"], 0.6) if g > 0.22 else c, n, max(ao, 0.65), metal=True, p=p)
    ct_turned(hp(0, 0, -0.26), hp(0, 0, 0.19), [(0, 0.150), (0.345, 0.150), (0.346, 0.188), (0.435, 0.188), (0.450, 0.176), (0.450, 0.108), (0.435, 0.100), (0.040, 0.100), (0.038, 0.0)], ct_mat(mortar), "head", 26, caps=(True, False))
    def tooth(p, n, ao, e):
        q = p - m1; k = (q - hf * q.dot(hf)).length; s = n.dot(PSX_LIGHT); c = (C["toothl"] if s > 0.1 else C["tooth"]).lerp(C["toothd"], sstep((k - 0.135) / 0.045)); return psx_lit(c, n, max(ao, 0.7), metal=True, p=p)
    TOOTH = ct_mat(tooth)
    for i in range(13):
        a = 2 * math.pi * (i + 0.18 * math.sin(i * 3.1)) / 13; o = hx * math.cos(a) + hu * math.sin(a); L_ = 1.0 + 0.28 * math.sin(i * 2.3); ct_horn([hp(0, 0, -0.030) + o * 0.214, hp(0, 0, 0.018) + o * 0.205, hp(0, 0, 0.018 + 0.030 * L_) + o * 0.178, hp(0, 0, 0.018 + 0.040 * L_) + o * (0.168 - 0.018 * L_)], 0.024, TOOTH, "head", 7, 1, 3)

    # ---- the belly's ribs and bowels ----
    module("Chest")
    def ribs(p, n, ao, e): s = n.dot(PSX_LIGHT); k = sstep((-p.y - 0.36) / 0.16); return psx_lit((C["toothl"] if s > 0.2 else C["tooth"]).lerp(C["blood"], 0.75 * (1 - k)), n, max(ao, 0.6), metal=True, p=p)
    RIB = ct_mat(ribs)
    for x in (1, -1):
        for i in range(6):
            z = 1.185 - 0.078 * i; w = 0.200 * math.sqrt(max(0.2, 1 - ((z - 0.985) / 0.29) ** 2)); o = 0.012 * math.sin(i * 2.7 + x); root = BARE_.cast(_V((x * w, 0.0, z)), _V((0, -1, 0)), 0.0, 0.8)
            y = root.y; ct_horn([W(x * (w + 0.045), y + 0.090, z + 0.012), W(x * (w + 0.012), y - 0.030, z + 0.006), W(x * (w * 0.74), y - 0.095 + o, z - 0.012), W(x * (w * 0.36 + 0.012), y - 0.108 + o, z - 0.040 + o)], 0.0270, RIB, "chest", 7, 1, 4, power=0.6)
    def gut(p, n, ao, e): s = n.dot(PSX_LIGHT); c = C["gutl"] if s > 0.45 else (C["gut"] if s > -0.25 else C["gutd"]); return psx_lit(c if ao > 0.5 else C["gutd"], n, max(ao, 0.6), metal=True, p=p)
    GUT = ct_mat(gut); bead = lambda i, q: 1 + 0.10 * math.sin(i * 1.7)
    for pts, r, bone in (([(-0.10, -0.32, 0.98), (-0.13, -0.42, 0.90), (-0.06, -0.47, 0.83), (0.05, -0.46, 0.82), (0.11, -0.40, 0.88), (0.10, -0.30, 0.94)], 0.040, "chest"), ([(0.10, -0.30, 1.06), (0.12, -0.40, 1.01), (0.03, -0.45, 0.93), (-0.05, -0.42, 0.98), (-0.09, -0.32, 1.05)], 0.038, "chest"),
                         ([(-0.12, -0.24, 0.86), (-0.13, -0.38, 0.76), (-0.08, -0.42, 0.62), (0.00, -0.40, 0.56), (0.07, -0.41, 0.63), (0.06, -0.40, 0.76), (0.12, -0.26, 0.84)], 0.038, "pelvis"), ([(0.02, -0.28, 0.82), (0.03, -0.41, 0.74), (0.11, -0.42, 0.66), (0.15, -0.36, 0.56), (0.13, -0.33, 0.45), (0.15, -0.34, 0.37)], 0.032, "pelvis")):
        ct_tube(pts, [r * 0.9] + [r] * (len(pts) - 2) + [r * 0.75], GUT, bone, 8, 3, bumps=bead)

    # ---- the guns its right arm has become ----
    module("Weapon"); wr = J["wrist.R"]; aim = _V((0.10, -1.0, -0.06)).normalized(); gx = aim.cross(Z).normalized(); gu = gx.cross(aim).normalized(); gu = gu if gu.z > 0 else -gu; G = lambda a, u, f: wr + gx * a + gu * u + aim * f; la = "lowerarm.R"
    ct_block(G(0, 0.005, 0.005), (0.150, 0.200, 0.150), GUN, la, (gx, aim, gu), 0.016); barrel(G(0, 0.010, 0.02), G(0, 0.010, 0.700), 0.058, GUN, la, 0.62, 14, (0.24, 0.42, 0.60, 0.78))    # the great one, jacketed
    for a, u, f, r in ((0.088, 0.055, 0.520, 0.026), (-0.090, 0.050, 0.560, 0.026), (0.080, -0.062, 0.440, 0.030), (-0.080, -0.066, 0.470, 0.024)): barrel(G(a * 0.9, u * 0.9, 0.0), G(a, u, f), r, IRON if r == 0.030 else GUN, la, 1.35, 10, (0.45,))
    ct_turned(G(0.0, 0.100, 0.02), G(0.0, 0.158, 0.02), [(0, 0.085), (0.010, 0.095), (0.042, 0.095), (0.052, 0.080)], HELM, la, 16)                     # a drum of rounds on top
    for i in range(6): a = i * math.pi / 3; ct_block(G(0.055 * math.cos(a), 0.158, 0.02 + 0.055 * math.sin(a)), (0.016, 0.044, 0.010), GUN, la, ((gx * math.cos(a) + aim * math.sin(a)), (aim * math.cos(a) - gx * math.sin(a)), gu), 0.003)
    ct_turned(G(0, 0.010, 0.250), G(0, 0.010, 0.275), [(0, 0.115), (0.001, 0.128), (0.024, 0.128), (0.025, 0.115)], IRON, la, 14)                          # the hoop that holds them together
    ct_block(G(0, 0.082, 0.640), (0.012, 0.020, 0.034), GUN, la, (gx, aim, gu), 0.003)
    module("Hip")
    # the belt that feeds it: out of the belly, up to the breech
    way = ct_line([(-0.060, -0.360, 0.900), (-0.140, -0.500, 0.780), (-0.260, -0.520, 0.700), (-0.400, -0.480, 0.720), (-0.520, -0.440, 0.830), tuple(G(-0.02, -0.10, 0.045))], 24); at = [way[0]]
    for q in way[1:]:
        if (q - at[-1]).length >= 0.0265: at.append(q)
    share = lambda i: sstep((i / (len(at) - 2) - 0.25) / 0.6); on_ = lambda k: "lowerarm.R" if k > 0.98 else ("chest" if k < 0.02 else f"chest:{1 - k:.2f}+lowerarm.R:{k:.2f}"); web = []
    for i, a in enumerate(at):   # the canvas that holds the rounds: it gives as the arm goes out
        d = (at[min(i + 1, len(at) - 1)] - at[max(i - 1, 0)]).normalized(); s_ = d.cross(_V((0.25, -1, 0.35))).normalized(); o = d.cross(s_); web.append([a + s_ * x_ * 0.030 + o * y_ * 0.0045 for x_, y_ in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    strip = ct_loft(web, ct_mat(ct_strap), "chest", sharp=40, worn=False); mark = strip.data.attributes["bone"]
    for i in range(len(at)):
        b = on_(share(i))
        if b not in RIG_BONES: RIG_BONES.append(b)
        for j in range(4): mark.data[i * 4 + j].value = RIG_BONES.index(b) + 1
    mark.data[len(at) * 4 + 1].value = RIG_BONES.index("lowerarm.R") + 1 if "lowerarm.R" in RIG_BONES else 0
    for i, (a, b) in enumerate(zip(at, at[1:])):
        d = (b - a).normalized(); s_ = d.cross(_V((0.25, -1, 0.35))).normalized(); o = d.cross(s_); c = (a + b) / 2; bone = on_(share(i))
        ct_turned(c - s_ * 0.044, c + s_ * 0.050, [(0, 0.0125), (0.056, 0.0125), (0.066, 0.0080), (0.094, 0.0015)], BRASS, bone, 6)

    # ---- the blades in its left fists ----
    wl = J["wrist.L"]; el = J["lowerarm01.L"]; fw = (wl - el).normalized(); la = "lowerarm.L"; own = _V((1, 0, 0)); own = (own - fw * own.dot(fw)).normalized(); up = own.cross(fw); up = up if up.z > 0 else -up
    def steel(g0, d, flat, prof, thick, bone):   # a blade: prof = [(along, edge, back)]
        d = d.normalized(); flat = (flat - d * flat.dot(d)).normalized(); w = d.cross(flat).normalized(); rings = [[g0 + d * t + w * a, g0 + d * t + w * (a * 0.3 + b * 0.7) + flat * thick, g0 + d * t + w * b + flat * thick * 0.5, g0 + d * t + w * b - flat * thick * 0.5, g0 + d * t + w * (a * 0.3 + b * 0.7) - flat * thick] for t, a, b in prof]; ct_loft(rings, BLADE, bone, sharp=30); return d, w
    KN = [(own * 0.105 + up * 0.020, (0.42, -0.70, -0.24)), (own * -0.095 + up * 0.030, (-0.30, -0.80, -0.20)), (up * -0.085 + own * 0.010, (0.08, -0.62, -0.62))]
    ends = []
    for i, (o, d) in enumerate(KN):
        d = _V(d).normalized(); a = wl - fw * 0.05 + o * 0.5; c = wl + fw * 0.055 + o; ends.append((c, d))
    kinds = [("sabre", [(0, -0.030, 0.026), (0.10, -0.028, 0.026), (0.24, -0.018, 0.040), (0.36, 0.006, 0.060), (0.44, 0.040, 0.078), (0.47, 0.082, 0.084)]), ("saw", [(0, -0.026, 0.026), (0.30, -0.026, 0.026), (0.36, -0.014, 0.026), (0.42, 0.018, 0.024)]), ("cleaver", [(0, -0.026, 0.024), (0.06, -0.030, 0.026), (0.065, -0.085, 0.026), (0.28, -0.098, 0.026), (0.31, -0.050, 0.020)])]
    for (c, d), (k, prof) in zip(ends, kinds):
        side = d.cross(Z).normalized(); fl = side if k != "cleaver" else X; grip = c - d * 0.075
        ct_turned(grip, c + d * 0.075, [(0, 0.0205), (0.010, 0.025), (0.020, 0.0160), (0.150, 0.0160)], WOOD, la, 8); ct_block(c + d * 0.080, (0.085, 0.026, 0.026), IRON, la, (d.cross(fl).normalized(), fl, d), 0.005); steel(c + d * 0.085, d, fl, prof, 0.0085, la)
        # the fist on it
        n_ = (c - wl).normalized(); n_ = (n_ - d * n_.dot(d)).normalized(); t_ = d.cross(n_)
        for j in range(4): b = c + d * (0.040 - 0.027 * j); ct_tube([b - n_ * 0.040 + t_ * 0.006, b - n_ * 0.010 + t_ * 0.036, b + n_ * 0.026 + t_ * 0.026, b + n_ * 0.030 - t_ * 0.006, b + n_ * 0.006 - t_ * 0.026], [0.0155, 0.0165, 0.0160, 0.0150, 0.0100], FG, la, 6, 2)
        ct_tube([wl - fw * 0.02 + (c - wl) * 0.35, c - n_ * 0.030, c - n_ * 0.022 - t_ * 0.012 + d * 0.030], [0.046, 0.040, 0.024], FG, la, 8, 3)

    # ---- the helmets, sunk in it with the men who wore them ----
    module("Dead")
    def lens(p, n, ao, e): return C["facel"] if n.dot(PSX_LIGHT) > 0.93 else (C["glass"].lerp(C["gunl"], 0.35) if n.dot(PSX_LIGHT) > 0.5 else C["glass"])
    LENS = ct_mat(lens)
    def rubber(p, n, ao, e): s = n.dot(PSX_LIGHT); return psx_lit(C["bootl"] if s > 0.45 else (C["boot"] if s > -0.3 else C["bootd"]), n, max(ao, 0.6), metal=True, p=p)
    RUB = ct_mat(rubber)
    for i, (c, look, up, sd, bone, kind) in enumerate(heads):
        if kind == "bare" or i in (2, 4): continue      # two of them have lost theirs
        face_c = c; c = c - up * 0.018                  # pulled down into the hide
        def ring(z, w, l, dx=0.0, n=20, brim=0.0): return [c + up * (z + brim * abs(math.sin(q)) ** 1.5) + sd * (w * math.sin(q)) + look * (dx + l * math.cos(q)) for q in (2 * math.pi * i / n for i in range(n))]
        if kind == "bowl": rows = [ring(0.030, 0.090, 0.098), ring(0.016, 0.142, 0.158, 0.004, brim=-0.014), ring(0.024, 0.146, 0.162, 0.004, brim=-0.014), ring(0.046, 0.098, 0.106), ring(0.086, 0.088, 0.096), ring(0.118, 0.060, 0.066), ring(0.130, 0.024, 0.026)]
        elif kind == "mask": rows = [ring(-0.030, 0.094, 0.100, -0.010), ring(-0.026, 0.116, 0.124, -0.016), ring(-0.016, 0.116, 0.124, -0.016), ring(0.030, 0.096, 0.106), ring(0.080, 0.090, 0.100), ring(0.116, 0.064, 0.072), ring(0.130, 0.026, 0.030)]
        else: rows = [ring(0.000, 0.090, 0.098), ring(-0.002, 0.108, 0.130, 0.008), ring(0.008, 0.108, 0.130, 0.008), ring(0.030, 0.094, 0.102), ring(0.084, 0.084, 0.092), ring(0.116, 0.056, 0.062), ring(0.128, 0.030, 0.032)]
        ct_loft(rows, HELM, bone, sharp=40)
        if kind == "spike": ct_turned(c + up * 0.122, c + up * 0.240, [(0, 0.032), (0.012, 0.032), (0.014, 0.016), (0.030, 0.020), (0.044, 0.013), (0.118, 0.001)], BRASS, bone, 8); ct_block(c + look * 0.106 + up * 0.050, (0.050, 0.012, 0.044), BRASS, bone, (sd, look, up), 0.006)
        if kind == "mask":
            c = face_c
            for x in (1, -1): b = c + look * 0.072 + sd * 0.038 * x - up * 0.012; ld = (look + sd * 0.35 * x).normalized(); ct_turned(b, b + ld * 0.026, [(0, 0.030), (0.020, 0.030), (0.026, 0.024)], RUB, bone, 10); ct_turned(b + ld * 0.020, b + ld * 0.030, [(0, 0.022), (0.008, 0.021), (0.010, 0.010)], LENS, bone, 10)
            ct_turned(c + look * 0.060 - up * 0.058, c + look * 0.118 - up * 0.072, [(0, 0.044), (0.030, 0.038), (0.058, 0.030)], RUB, bone, 10); ct_turned(c + look * 0.110 - up * 0.070, c + look * 0.170 - up * 0.086, [(0, 0.036), (0.008, 0.040), (0.050, 0.040), (0.058, 0.034)], IRON, bone, 12)
    # the feet it stands on: a boot, a bare one, a boot
    for s, x in (("L", 1), ("R", -1)):
        an = J[f"foot.{s}"]; ll = f"lowerleg.{s}"
        for k, (a, out, L_, boot) in enumerate(((-0.75, 0.085, 0.215, True), (0.10, 0.100, 0.200, s == "R"), (0.95, 0.085, 0.215, s == "L"), (2.3, 0.070, 0.19, True))):
            d = _V((math.sin(a) * x, -math.cos(a), 0)); t_ = d.cross(Z); o = W(an.x, an.y, 0) + d * out; m = RUB if boot else FG
            def sole(y, w, h, n=10, o=o, d=d, t_=t_): return [o + d * y + t_ * (w * math.copysign(abs(math.cos(q)) ** 0.6, math.cos(q))) + Z * (0.001 + h * max(0.0, math.sin(q)) ** 0.7) for q in (math.pi * i / (n - 1) for i in range(n))]
            ct_loft([sole(-0.05, 0.030, 0.10), sole(0.00, 0.042, 0.130), sole(0.040, 0.043, 0.105), sole(0.085, 0.047, 0.072), sole(0.125, 0.049, 0.054), sole(0.155, 0.040, 0.044), sole(0.170, 0.022, 0.030)] if boot else [sole(-0.04, 0.026, 0.09), sole(0.01, 0.034, 0.105), sole(0.060, 0.036, 0.070), sole(0.110, 0.043, 0.042), sole(0.130, 0.040, 0.034)], m, ll, sharp=60)
            if boot: ct_loft([sole(-0.055, 0.036, 0.016), sole(0.05, 0.049, 0.016), sole(0.125, 0.055, 0.016), sole(0.176, 0.030, 0.016)], WOOD, ll, sharp=50)
            else:
                for j in range(5): b = o + d * 0.120 + t_ * (j - 2) * 0.0175 + Z * 0.016; ct_tube([b, b + d * 0.022 + Z * 0.004, b + d * (0.044 - 0.004 * abs(j - 1)) - Z * 0.006], [0.0135, 0.0125, 0.0080], FG, ll, 6, 2)

    # ---- on its back: the wheel, the guns, the colours on their staff ----
    module("Back"); TR = Field(); TR.parts = [q for q in BARE_.parts if q[2] == "chest"]
    wc = TR.cast(_V((0, 0.10, 1.30)), _V((-0.62, 0.70, 0.05)), -0.02, 0.9); wn = _V((-0.40, 0.55, 0.62)).normalized(); wa = wn.cross(Z).normalized(); wb = wn.cross(wa); wb = wb if wb.z > 0 else -wb; R_ = 0.330
    wp = lambda q, r, h=0.0: wc + (wa * math.cos(q) + wb * math.sin(q)) * r + wn * h; N_ = 34
    arcs = [i for i in range(6, N_ + 3)]
    for r0, r1, h, m in ((R_ - 0.055, R_ - 0.004, 0.024, WOOD), (R_ - 0.006, R_ + 0.012, 0.030, IRON)): ct_loft([[wp(2 * math.pi * i / N_, r0, -h), wp(2 * math.pi * i / N_, r1, -h), wp(2 * math.pi * i / N_, r1, h), wp(2 * math.pi * i / N_, r0, h)] for i in arcs], m, "chest", sharp=35)
    for i in range(10):
        q = 2 * math.pi * (i + 0.5) / 10; long = R_ - 0.04 if not 0.5 < q < 1.0 else 0.17; ct_turned(wp(q, 0.04), wp(q, long), [(0, 0.021), (long * 0.5, 0.0165), (long - 0.04, 0.0195)], WOOD, "chest", 7)
    ct_turned(wp(0, 0, -0.05), wp(0, 0, 0.085), [(0, 0.062), (0.050, 0.062), (0.051, 0.070), (0.085, 0.070), (0.086, 0.052), (0.120, 0.044), (0.135, 0.030)], IRON, "chest", 14)
    for a, b, r, m, bands in (((-0.18, 0.20, 1.50), (-0.52, 0.34, 2.02), 0.052, GUN, (0.45, 0.62, 0.80)), ((0.02, 0.24, 1.55), (-0.13, 0.48, 2.16), 0.030, GUN, (0.6, 0.8)), ((0.36, 0.20, 1.42), (0.62, 0.66, 1.74), 0.044, IRON, (0.55, 0.78))): barrel(_V(a), _V(b), r, m, "chest", 1.30, 12, bands)
    # a plate off some trench wall, riveted to its right shoulder, and a chain thrown over the hump
    PS = Field(); PS.parts = [q for q in CORE.parts if q[2] in ("upperarm.R", "chest")]; pc = W(-0.47, 0.04, 1.36); pn = _V((-0.34, -0.42, 0.86)).normalized(); pa = pn.cross(_V((0.2, -1, 0))).normalized(); pb = pn.cross(pa)
    rows = [[(PS.cast(pc + pa * (u - 0.5) * 0.36 + pb * (v - 0.5) * 0.36, pn, 0.0, 0.6) - pc).dot(pn) for u in (0, 0.25, 0.5, 0.75, 1)] for v in (0, 0.25, 0.5, 0.75, 1)]; hi = max(map(max, rows))
    plate = lambda u, v, up=0.0: pc + pa * (u - 0.5) * (0.36 - 0.03 * v) + pb * (v - 0.5) * 0.36 + pn * (hi + 0.004 + up - 0.115 * ((2 * u - 1) ** 2) - 0.100 * ((2 * v - 1) ** 2))
    ct_sheet(plate, 8, 8, metal("gun", rust=0.32, wear=0.007), "upperarm.R", 0.020, sharp=40, inward=tuple(pc)); ct_sheet(lambda u, v: plate(0.30 + 0.40 * u, 0.34 + 0.12 * v, 0.020), 5, 2, DARK, "upperarm.R", 0.014, sharp=30, inward=tuple(pc))
    ct_studs([(plate(a, b, 0.020), pn) for a, b in ((0.07, 0.07), (0.36, 0.06), (0.64, 0.06), (0.93, 0.07), (0.07, 0.36), (0.07, 0.65), (0.93, 0.36), (0.93, 0.65), (0.07, 0.93), (0.36, 0.94), (0.64, 0.94), (0.93, 0.93))], GUN, "upperarm.R", 0.013)
    ct_chain([BARE_.on(_V(q), 0.012) for q in ct_line([(-0.30, -0.10, 1.62), (-0.10, 0.06, 1.78), (0.12, 0.14, 1.80), (0.26, 0.30, 1.66), (0.22, 0.44, 1.46), (0.06, 0.50, 1.24)], 5)], 0.0125, GUN, "chest")
    # a rifle, butt in the air
    a, b = W(-0.38, 0.16, 1.45), W(-0.80, 0.30, 1.82); d = (b - a).normalized(); s_ = d.cross(Y).normalized(); u_ = s_.cross(d)
    ct_loft([[a.lerp(b, t) + u_ * (p_ * h + o) + s_ * (q_ * w) for p_, q_ in ((1, 1), (1, -1), (-1, -1), (-1, 1))] for t, h, w, o in ((0.0, 0.024, 0.018, 0), (0.45, 0.024, 0.018, 0), (0.55, 0.020, 0.018, -0.01), (0.66, 0.022, 0.018, -0.018), (0.80, 0.044, 0.020, -0.026), (1.0, 0.062, 0.021, -0.034))], WOOD, "chest", sharp=40); ct_block(a.lerp(b, 0.44) + u_ * 0.022, (0.026, 0.17, 0.030), GUN, "chest", (s_, d, u_), 0.005); ct_tube([a.lerp(b, 0.44) + u_ * 0.03, a.lerp(b, 0.46) + s_ * 0.05 + u_ * 0.03], [0.009, 0.010], GUN, "chest", 6, 1)
    # the colours
    p0, p1 = W(0.10, 0.36, 1.40), W(0.600, 0.420, 2.200); d = (p1 - p0).normalized(); ct_turned(p0, p1, [(0, 0.021), ((p1 - p0).length, 0.019)], WOOD, "chest", 8)
    ct_turned(p1 - d * 0.02, p1 + d * 0.12, [(0, 0.026), (0.02, 0.026), (0.022, 0.016), (0.034, 0.034), (0.060, 0.030), (0.140, 0.001)], BRASS, "chest", 8, wide=0.5)
    module("Accent")
    def torn(P, nu, nv, bone, holes, hem, thick=0.010, th=0.0):   # a cloth with a torn hem and shot through: hem(u) -> how much of its length is left
        vs, fs, idx = [], [], {}
        def corner(i, j, k):
            if (i, j, k) not in idx: idx[(i, j, k)] = len(vs); u, v = i / nu, j / nv; p = P(u, v * hem(u)); n = (P(u + 0.01, v * hem(u)) - P(u - 0.01, v * hem(u))).cross(P(u, v * hem(u) + 0.01) - P(u, v * hem(u) - 0.01)); vs.append(p + n.normalized() * thick * (k - 0.5))
            return idx[(i, j, k)]
        keep = {(i, j) for i in range(nu) for j in range(nv) if not any((((i + 0.5) / nu - a) / r) ** 2 + (((j + 0.5) / nv - b) / q) ** 2 < 1 + 0.9 * _nz.noise(_V((i * 0.9, j * 0.7, a * 9))) for a, b, r, q in holes)}
        for i, j in keep:
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; fs.append(tuple(corner(*a, 1) for a in q)); fs.append(tuple(corner(*a, 0) for a in reversed(q)))
            for (da, db), (a, b) in (((0, -1), (q[0], q[1])), ((1, 0), (q[1], q[2])), ((0, 1), (q[2], q[3])), ((-1, 0), (q[3], q[0]))):
                if (i + da, j + db) not in keep: fs.append((corner(*a, 0), corner(*b, 0), corner(*b, 1), corner(*a, 1)))
        return ct_solid(vs, fs, "accentcloth", bone, 60, worn=False)
    jag = lambda k, a: (lambda u: 1 - a * abs(_nz.noise(_V((u * 5.3 + k, k * 1.7, 0.5)))) * 1.6 - 0.05 * abs(math.sin(u * 23 + k)))
    # hung from the staff, blown back over its shoulder
    def flag(u, v): q = p0.lerp(p1, 0.42 + 0.55 * u); return q + _V((0.10, 0.18, 0)) * v * (1 - 0.3 * u) - Z * (0.62 * v + 0.10 * v * v) + _V((-0.35, 0.94, 0)) * (0.040 * max(0, v) ** 0.6 * math.sin(u * 13 + 2.2 * v)) + X * 0.22 * v * (0.5 - u) * -0.8
    torn(flag, 22, 16, "chest", [(0.66, 0.42, 0.07, 0.14), (0.27, 0.70, 0.10, 0.07)], jag(2.0, 0.55))
    SH = Field(); SH.parts = list(BARE_.parts)
    sc = W(0.53, 0.06, 1.37); ax = _V((0.80, 0.10, -0.42)).normalized()
    # (how far the hide lies from its middle, smoothed, so that the cloth lies over the hollows)
    HIT = {}; nu_, nv_ = 40, 60; raw = _np.zeros((nu_ + 1, nv_ + 1))
    for i in range(0, nu_ + 1, 2):
        for j in range(0, nv_ + 1, 2):
            u, v = i / nu_, j / nv_; th = math.radians(-34 + 196 * v); w = (u - 0.5) * (0.38 + 0.05 * math.sin(v * 9)); e1 = _V((-0.05, -1, 0.0)); e1 = (e1 - ax * e1.dot(ax)).normalized(); e2 = e1.cross(ax); e2 = e2 if e2.z > 0 else -e2; dr = e1 * math.cos(th) + e2 * math.sin(th); o = sc + ax * w; raw[i, j] = (SH.cast(o, dr, 0.0, 0.62) - o).length
    raw[1::2, ::2] = (raw[:-1:2, ::2] + raw[2::2, ::2]) / 2; raw[:, 1::2] = (raw[:, :-1:2] + raw[:, 2::2]) / 2; sm = raw.copy()
    for _ in range(14): p_ = _np.pad(sm, 1, mode="edge"); sm = _np.maximum(raw, (p_[2:, 1:-1] + p_[:-2, 1:-1] + p_[1:-1, 2:] + p_[1:-1, :-2]) / 4)
    HIT = {(i, j): float(sm[i, j]) for i in range(nu_ + 1) for j in range(nv_ + 1)}
    def cloth_(u, v):
        a, b = max(0, min(nu_, u * nu_)), max(0, min(nv_, v * nv_)); i, j = min(nu_ - 1, int(a)), min(nv_ - 1, int(b)); s0, t0 = a - i, b - j; r = (HIT[(i, j)] * (1 - s0) + HIT[(i + 1, j)] * s0) * (1 - t0) + (HIT[(i, j + 1)] * (1 - s0) + HIT[(i + 1, j + 1)] * s0) * t0
        th = math.radians(-34 + 196 * v); w = (u - 0.5) * (0.38 + 0.05 * math.sin(v * 9)); e1 = _V((-0.05, -1, 0.0)); e1 = (e1 - ax * e1.dot(ax)).normalized(); e2 = e1.cross(ax); e2 = e2 if e2.z > 0 else -e2; return sc + ax * w + (e1 * math.cos(th) + e2 * math.sin(th)) * (r + 0.017 + 0.009 * math.sin(u * 21 + 3 * v))
    torn(cloth_, 20, 32, None, [(0.34, 0.24, 0.17, 0.045), (0.70, 0.80, 0.10, 0.09)], lambda u: 1 - 0.10 * abs(_nz.noise(_V((u * 6, 3, 1)))))
    RIG_SKIN = (lambda P: BARE_.bones(P, 0.030), {"Body", "Accent"})
    # rags at its loins
    for x0, y0, z0, w, L_, out, k in ((0.20, 0, 0.70, 0.20, 0.36, (0.35, -1, 0), 1.0), (-0.16, 0, 0.72, 0.17, 0.30, (-0.2, -1, 0), 4.0), (0.10, 0, 0.74, 0.26, 0.42, (0.15, 1, 0), 7.0), (-0.20, 0, 0.72, 0.18, 0.32, (-0.4, 1, 0), 9.0)):
        out = _V(out).normalized(); sd = Z.cross(out); pins = [CORE.cast(_V((x0, 0.05, z0 + 0.10 - 0.05 * math.sin(math.pi * i / 7))) + sd * (i / 7 - 0.5) * w, out, 0.004, 0.8) for i in range(8)]   # (each thread of it starts on the hide)
        most = max(q.dot(out) for q in pins)
        def rag(u, v, pins=pins, out=out, sd=sd, L_=L_, k=k, most=most):
            t = max(0.0, min(6.999, u * 7)); i = int(t); q = pins[i].lerp(pins[i + 1], t - i); return q + out * ((most + 0.02 - q.dot(out)) * sstep(v / 0.35) + 0.010 + 0.012 * v * math.sin(u * 11 + k + 1.5 * v)) - Z * L_ * v
        torn(rag, 7, 9, "pelvis", [], jag(k, 0.6))
    module("Body")


FIG_SULTANATE["amalgam"] = amalgam; RAGDOLL.add("amalgam")
