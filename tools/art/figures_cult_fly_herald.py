# The Cult's Fly Herald (class C, 40 mm), on the owner's references as cues only (docs/art-pipeline.md). Run by make_figures.py in its own
# names, after figures_court.py (shapes, paints) and figures_sultanate_lion.py (Field: flesh as one skin round solids). Built in inches as
# drawn, the face toward -y; x > 0 is its own left. It hovers: only the tips of its toes come down to the ground in the file.


def fly_herald():
    # Fly Herald: a drowned-pale man grown into a fly. A humped trunk of lumps, a head that is nearly all eye with a long red lance for a
    # mouth, a sack of an abdomen slung under and behind it, legs that no longer carry anything, and between arm and leg a third pair, black
    # and thin, a fly's. What is ours: its wings are church windows, bone-pale tracery with panes in the seat colour, some of them broken
    # out; and rusted organ pipes have come up through its abdomen, by which it drones. It wears nothing.
    global UV_ANGLE, RIG_SKIN, TEX_MOST
    ct_begin(tex=512, body=30000, skin="515041", skind="26221f", skinl="696853", skinh="87866d", bruise="5c3a40", bruised="2c1a20", raw="8e1c18", rawd="3e0a0a", wet="c0342a", arm="656b55", hind="382e29", mould="3a3b2a", gut="c08a86", gutd="6a3440", gutl="e6bcae", bowel="7c5450", boweld="3a1c20", bowell="9c726a", ringr="b0545a", blood="7a100c", bloodd="2c0506",
             lance="b01c14", lanced="560a0a", lancel="d83a28", eye="16343a", eyed="050c10", eyel="58a8a4", chitin="2a2022", chitind="100b0d", chitinl="6e5a54", knob="5a302a", knobl="a8786a", vein="ab9a78", veind="684f40", veinl="cfc09a", rust="7a4022", rustd="34190f", rustl="b4703a", soot="0c0908")
    UV_ANGLE = 70; TEX_MOST = {"Body": 1536, "Helmet": 512, "Chest": 640, "Hip": 640, "Wings": 1024, "Accent": 768}
    C = CT_C; X, Y, Z = _V((1, 0, 0)), _V((0, 1, 0)), Z3; fast = bool(os.environ.get("FIG_FAST")); import random; rnd = random.Random(11)
    J = ct_joints((0.255, -0.095, 1.010), (0.400, -0.060, 0.770), (0.270, -0.345, 0.690), (0.140, -0.010, 0.640), (0.225, -0.215, 0.475), (0.200, 0.030, 0.215), (0, -0.215, 1.080), (0, -0.500, 1.190),
                  right={"lowerarm01": (-0.410, -0.075, 0.780), "wrist": (-0.285, -0.355, 0.735), "lowerleg01": (-0.240, -0.185, 0.430), "foot": (-0.205, 0.045, 0.160)})
    HX = _V((0.0, -0.365, 1.135)); hf = _V((0.0, -0.93, -0.36)).normalized(); hx = X; hu = hf.cross(X); hu = hu if hu.z > 0 else -hu; ax = (hx, hf, hu)
    hp = lambda a, u, f: HX + hx * a + hu * u + hf * f

    # ---- the flesh ----
    F = Field()
    F.ball((0, 0.060, 0.745), (0.180, 0.165, 0.150), "pelvis").ball((0, 0.010, 0.985), (0.240, 0.225, 0.190), "chest", 0.05).ball((0, 0.075, 1.060), (0.185, 0.170, 0.135), "chest", 0.04)
    F.ball((0.115, -0.150, 0.930), (0.125, 0.085, 0.105), "chest", 0.014).ball((-0.115, -0.150, 0.930), (0.125, 0.085, 0.105), "chest", 0.014)
    F.ball((0, -0.085, 0.755), (0.150, 0.110, 0.110), "pelvis", 0.02)
    # the abdomen: rings, each swollen over the next, slung down and back and drawn in under to its sting
    AB = [((0, 0.215, 0.690), (0.190, 0.120, 0.170)), ((0, 0.325, 0.600), (0.232, 0.135, 0.205)), ((0, 0.415, 0.480), (0.240, 0.140, 0.200)), ((0, 0.445, 0.345), (0.200, 0.140, 0.150)), ((0, 0.420, 0.230), (0.140, 0.115, 0.100))]
    way = [(_V(b[0]) - _V(a[0])).normalized() for a, b in zip(AB, AB[1:])] + [_V((0, -0.25, -1)).normalized()]
    for i, ((c, r), d) in enumerate(zip(AB, way)):
        n = X.cross(d).normalized(); F.ball(c, (r[0], r[1] * 0.80, r[2]), "pelvis", 0.030 if i == 0 else 0.010, tilt=(X, d, n))
    CORE = Field(); CORE.parts = list(F.parts)
    def lumps(o, dirs, size, bone, only=None):   # boils and swellings, crowded, no two alike
        own = Field(); own.parts = [q for q in F.parts if (only is None or q[2] in only)]
        for d in dirs:
            c = own.cast(_V(o), d, 0.0, 0.6); r = size * rnd.uniform(0.62, 1.25); n = own.normal(c); F.ball(c - n * r * 0.42, (r * rnd.uniform(0.95, 1.25), r * rnd.uniform(0.85, 1.1), r), bone, 0.007)
    ball_dirs = lambda n, keep: [d for d in (_V((math.sqrt(max(0, 1 - z * z)) * math.cos(2.39996 * i), math.sqrt(max(0, 1 - z * z)) * math.sin(2.39996 * i), z)) for i, z in ((i, 1 - 2 * (i + 0.5) / n) for i in range(n))) if keep(d)]
    lumps((0, 0.36, 0.50), ball_dirs(74, lambda d: d.y > -0.35 or d.z < -0.2), 0.062, "pelvis", {"pelvis"})
    lumps((0, 0.03, 1.00), ball_dirs(54, lambda d: d.z > -0.55 and not (abs(d.x) < 0.55 and d.y < -0.30)), 0.052, "chest", {"chest"})
    for i in range(6): F.ball((0.012 * (-1) ** i, 0.205 - 0.014 * (i - 2) ** 2 + 0.018 * i, 1.120 - 0.075 * i), (0.032, 0.034, 0.028), "chest" if i < 4 else "pelvis", 0.008)   # the backbone still shows
    # neck and head: rolls of skin, then sockets with hardly a skull behind them
    F.cone((0, -0.120, 1.040), hp(0, -0.01, -0.06), 0.120, 0.082, "chest", 0.03)
    for i in range(3): t = i / 2; c = _V((0, -0.165, 1.050)).lerp(hp(0, -0.02, -0.075), t); q = 0.112 - 0.018 * i; F.line([c + _V((q * math.sin(a), -0.02 + 0.030 * math.cos(a), q * 0.92 * math.cos(a) - 0.01)) for a in (2 * math.pi * k / 10 for k in range(11))], [0.026] * 11, "chest" if i < 2 else "head", 0.010)
    F.ball(hp(0, 0.010, -0.010), (0.096, 0.100, 0.090), "head", 0.02, tilt=ax).ball(hp(0, -0.045, 0.060), (0.060, 0.058, 0.052), "head", 0.02, tilt=ax)
    EYES = [(hp(0.094, 0.036, 0.034), 0.103), (hp(-0.090, 0.032, 0.038), 0.093)]
    for (c, r), x in zip(EYES, (1, -1)):
        F.ball(c - (hf * 0.020 + hx * x * -0.004), (r * 1.06,) * 3, "head", 0.016); d = (hx * x * 0.72 + hf * 0.55 + hu * 0.42).normalized(); s0 = d.orthogonal().normalized(); t0 = d.cross(s0)   # its lids: a thick, broken fold round each
        F.line([c + d * r * 0.12 + (s0 * math.cos(a) + t0 * math.sin(a)) * r * 1.02 for a in (2 * math.pi * k / 12 for k in range(13))], [0.0175 + 0.005 * math.sin(k * 2.4) for k in range(13)], "head", 0.006)
    for a, u, f, r in ((0.0, 0.088, -0.005, 0.034), (0.040, 0.100, -0.045, 0.030), (-0.038, 0.098, -0.050, 0.034), (0.0, 0.070, 0.050, 0.022), (0.02, 0.060, -0.09, 0.040), (-0.05, 0.035, -0.095, 0.034)): F.ball(hp(a, u, f), (r,) * 3, "head", 0.008)
    grubs = []
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"
        F.ball(sh + _V((0.012 * x, 0, 0.012)), (0.105, 0.105, 0.100), ua, 0.016).cone(sh, el, 0.088, 0.068, ua, 0.02)
        for t, a, r in ((0.18, 0.4, 0.060), (0.40, 2.1, 0.054), (0.50, -0.5, 0.056), (0.72, 1.2, 0.050), (0.30, -1.7, 0.050)): d, sd, f_ = ct_frame(sh, el); F.ball(sh.lerp(el, t) + (sd * math.cos(a) + f_ * math.sin(a)) * 0.048, (r,) * 3, ua, 0.006)
        lumps(sh + _V((0.012 * x, 0, 0.012)), ball_dirs(22, lambda d: d.x * x > -0.35 and d.z > -0.6), 0.046, ua, {ua})
        F.line([el, el.lerp(wr, 0.35), el.lerp(wr, 0.75), wr], [0.066, 0.078, 0.052, 0.034], la, 0.012)
        for t, a, r in ((0.10, 1.0, 0.052), (0.36, 2.6, 0.050), (0.45, -0.3, 0.052)): d, sd, f_ = ct_frame(el, wr); F.ball(el.lerp(wr, t) + (sd * math.cos(a) + f_ * math.sin(a)) * 0.040, (r,) * 3, la, 0.006)
        fw = (wr - el).normalized(); fw = (fw + _V((-0.15 * x, -0.2, -0.10))).normalized(); tr = fw.cross(_V((-0.3 * x, 0, 1))).normalized(); tr = tr if tr.x * x > 0 else -tr; up = tr.cross(fw); up = up if up.z > 0 else -up
        h = lambda f, t, z=0.0: wr + fw * f + tr * t + up * z
        F.ball(h(0.036, 0), (0.042, 0.046, 0.026), la, 0.03, tilt=(tr, fw, up))
        for i in range(4): j = i - 1.5; b = h(0.066 - 0.005 * j * j, j * 0.024); grubs.append(([b - fw * 0.012, b + fw * 0.034 + up * 0.010 + tr * j * 0.006, b + fw * 0.066 - up * 0.006 + tr * j * 0.012, b + fw * 0.076 - up * 0.034 + tr * j * 0.012], la))   # its fingers have gone to grubs
        grubs.append(([h(0.010, -0.030), h(0.034, -0.066), h(0.068, -0.076, -0.010), h(0.080, -0.066, -0.032)], la))
        # legs: hams, then sticks
        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; ul, ll = f"upperleg.{s}", f"lowerleg.{s}"
        F.cone(hip, hip.lerp(kn, 0.60), 0.118, 0.108, ul, 0.02).cone(hip.lerp(kn, 0.55), kn, 0.104, 0.052, ul, 0.02)
        for t, a, r in ((0.15, 0.3, 0.068), (0.35, 1.9, 0.066), (0.52, -0.6, 0.062), (0.62, 0.9, 0.060), (0.45, 3.1, 0.060)): d, sd, f_ = ct_frame(hip, kn); F.ball(hip.lerp(kn, t) + (sd * math.cos(a) + f_ * math.sin(a)) * 0.066, (r,) * 3, ul, 0.006)
        lumps(hip.lerp(kn, 0.42), ball_dirs(24, lambda d: d.x * x > -0.45), 0.048, ul, {ul})
        F.line([kn, kn.lerp(an, 0.30) + _V((0, 0.012, 0)), an], [0.050, 0.046, 0.024], ll, 0.016)
    BARE_ = Field(); BARE_.parts = list(F.parts)

    # ---- the cells eaten in it: hollows in clusters, dark within ----
    pits = []
    def cells(o, d, r, bones, spots, turn=0.0):
        own = Field(); own.parts = [q for q in BARE_.parts if q[2] in bones]; c = own.cast(_V(o), _V(d), 0.0, 0.6); n = own.normal(c); a = n.orthogonal().normalized(); b = n.cross(a); a, b = a * math.cos(turn) + b * math.sin(turn), b * math.cos(turn) - a * math.sin(turn)
        for u, v, k in spots:
            q = own.on(c + a * u * r + b * v * r); m = own.normal(q); pits.append((q, m, r * k))
    many = [(0, 0, 1.0), (1.75, 0.5, 0.72), (0.6, 1.75, 0.62), (-1.3, 1.1, 0.55), (-0.9, -1.45, 0.66), (1.1, -1.35, 0.48)]
    cells((0, 0.36, 0.50), (0.95, 0.25, 0.25), 0.037, {"pelvis"}, many, 0.4); cells((0, 0.36, 0.50), (-0.80, 0.70, 0.30), 0.040, {"pelvis"}, many, 1.7); cells((0, 0.36, 0.50), (0.25, 1.0, -0.15), 0.032, {"pelvis"}, many[:4], 2.2)
    cells((0, 0.02, 0.98), (-0.85, 0.35, 0.55), 0.028, {"chest"}, many[:4], 0.9); cells((0, 0.02, 0.98), (0.45, 0.85, 0.30), 0.030, {"chest"}, many[:5], 0.2)
    cells(J["upperleg01.L"].lerp(J["lowerleg01.L"], 0.5), (0.75, -0.6, 0.35), 0.030, {"upperleg.L"}, many[:3], 0.5); cells(J["lowerarm01.R"].lerp(J["wrist.R"], 0.35), (-0.6, -0.1, 0.8), 0.024, {"lowerarm.R"}, many[:3], 1.1); cells(J["upperarm01.L"], (0.6, -0.4, 0.7), 0.026, {"upperarm.L"}, many[:3], 2.0)
    CUT = Field()
    for q, m, r in pits: a = m.orthogonal().normalized(); CUT.ball(q + m * r * 0.1, (r * 0.92, r * 0.92, r * 1.5), "x", 0.003, tilt=(a, m.cross(a), m))
    for c, r in EYES: CUT.ball(c, (r * 1.01,) * 3, "head", 0.003)
    def skin_at(P):
        d = F.at(P); c = CUT.at(P); k = 0.007; h_ = _np.maximum(k - _np.abs(d + c), 0) / k; return _np.maximum(d, -c) + h_ * h_ * k * 0.25

    # which limb or trunk each spot belongs to: distances to arms, trunk, abdomen, legs on a grid, so creases can be drawn between them
    def group(q):
        if "arm" in q[2]: return 0
        if "leg" in q[2]: return 3
        return 2 if q[2] == "pelvis" and q[1][0][1] > 0.12 else 1
    G_LO, G_STEP = _np.array((-0.58, -0.56, 0.03)), 0.014
    axes = [_np.arange(a, b + G_STEP, G_STEP) for a, b in zip(G_LO, (0.58, 0.70, 1.36))]; shape = tuple(len(a) for a in axes)
    pts_ = _np.stack(_np.meshgrid(*axes, indexing="ij"), -1).reshape(-1, 3); layers = []
    for g in range(4):
        own = Field(); own.parts = [q for q in BARE_.parts if group(q) == g]; layers.append(own.at(pts_).reshape(shape))
    def groups(p):
        t = (_np.array((p.x, p.y, p.z)) - G_LO) / G_STEP; i = _np.clip(t.astype(int), 0, _np.array(shape) - 2); f = t - i; out = []
        for L in layers:
            c = L[i[0]:i[0] + 2, i[1]:i[1] + 2, i[2]:i[2] + 2]
            c = c[0] * (1 - f[0]) + c[1] * f[0]; c = c[0] * (1 - f[1]) + c[1] * f[1]; out.append(float(c[0] * (1 - f[2]) + c[1] * f[2]))
        return out

    def hide(p, n, ao, e):
        g = _nz.noise(p * 9) + 0.4 * _nz.noise(p * 27); s = n.dot(PSX_LIGHT) + 0.12 * g; near = 0.0; drip = False
        for q, m, r in pits:
            d = (p - q).length / r
            if d < 3.6 and p.z < q.z and math.hypot(p.x - q.x, p.y - q.y) < r * (0.40 + 0.25 * _nz.noise(p * 40)) and q.z - p.z < r * (2.6 + 3.0 * abs(_nz.noise(q * 31))): drip = True   # it weeps down
            if d > 2.9: continue
            deep = (p - q).dot(m) < -0.10 * r
            if d < 1.55 and deep and d < 1.6: return psx_lit(C["bloodd"] if (p - q).dot(m) < -0.40 * r else C["raw"], n, 1, p=p)
            near = max(near, sstep((2.35 + 0.6 * g - d) / 0.9))
        c = C["skin"].lerp(C["skinl"], sstep((s + 0.05) / 0.45)); c = c.lerp(C["skinh"], 0.85 * sstep((s - 0.42) / 0.4))
        c = c.lerp(C["skind"], 0.55 * sstep((-0.10 - s) / 0.6))
        ds = groups(p); own = min(range(4), key=lambda i: ds[i]); first, second = sorted(ds)[:2]
        if own == 0: c = c.lerp(C["arm"], 0.50).lerp(C["skinh"], 0.25 * sstep((s - 0.1) / 0.5))   # the arms stand out palest
        elif own == 2: c = c.lerp(C["hind"], 0.62)                                                  # the sack behind is the darkest
        m1 = _nz.noise(p * 11.0 + _V((8, 2, 4))) + 0.5 * _nz.noise(p * 29.0)
        if m1 > 0.08: c = c.lerp(C["mould"], min(0.70, (m1 - 0.08) * 2.2))       # mottled: grey-green rot
        elif m1 < -0.28: c = c.lerp(C["skinh"], min(0.40, (-0.28 - m1) * 1.4))
        if ao < 0.80: c = c.lerp(C["bruise"], min(0.85, (0.80 - ao) * 2.6))      # the folds between the swellings are livid
        if ao < 0.56: c = c.lerp(C["raw"].lerp(C["bruised"], 0.35), min(0.80, (0.56 - ao) * 2.8))   # and raw at the bottom
        b = _nz.noise(p * 4.6 + _V((3, 1, 7)))
        if b > 0.12: c = c.lerp(C["bruise"], min(0.60, (b - 0.12) * 2.6))
        v = abs(_nz.noise(p * 8.5 + _V((1, 5, 9))))
        if v < 0.042 and _nz.noise(p * 3.7) > -0.15: c = c.lerp(C["rawd"], 0.65)    # veins
        low = sstep((0.70 - p.z + 0.06 * g) / 0.46) if p.y > 0.16 else sstep((0.27 - p.z + 0.04 * g) / 0.16)
        c = c.lerp(C["bruised"], 0.78 * low)                                     # blood sinks: the hanging parts are dark
        for s_ in "LR":
            t = (p - J[f"wrist.{s_}"]).length / 0.15
            if t < 1.0 + 0.3 * g and abs(p.x) > 0.17 and p.y < -0.24: c = c.lerp(C["bruised"], 0.45)
        seam = sstep((0.034 - (second - max(first, -0.004))) / 0.022)
        if seam: c = c.lerp(C["bruised"].lerp(C["rawd"], 0.5), 0.92 * seam)        # a dark wet crease where limb meets body
        if near: c = c.lerp(C["raw"], 0.88 * near)
        if drip: c = c.lerp(C["rawd"].lerp(C["raw"], 0.5), 0.80)
        if (near > 0.4 or drip or seam > 0.6) and _nz.noise(p * 75.0) > 0.22 and s > 0.15: c = c.lerp(C["wet"], 0.75)   # it shines
        q = p - hp(0, -0.075, 0.06)
        if q.length < 0.155 + 0.02 * g and p.z < HX.z - 0.005 and n.y < 0.5 and n.z < 0.35: c = c.lerp(C["blood"], 0.85)      # what it has drunk, down its throat
        if -0.26 < p.y and p.y < -0.10 and p.z > 0.80 and n.z < 0.35 and n.y < 0 and abs(p.x) < 0.10 and _nz.noise(_V((p.x * 30, 2, p.z * 4))) > -0.05 + 2.0 * abs(p.x): c = c.lerp(C["blood"], 0.8)
        return psx_lit(c, n, max(ao, 0.60), metal=True, p=p)
    module("Body"); ln_mesh(skin_at, (-0.56, -0.54, 0.05), (0.56, 0.68, 1.34), 0.0092 if not fast else 0.015, 15000 if not fast else 9000, ct_mat(hide), None, 1)
    RIG_SKIN = (lambda P: BARE_.bones(P, 0.022), {"Body"})
    def grub(p, n, ao, e): s = n.dot(PSX_LIGHT); return psx_lit(C["gutl"] if s > 0.3 else (C["gut"] if s > -0.3 else C["gutd"]), n, max(ao, 0.6), metal=True, p=p)
    GRUB = ct_mat(grub); ring = lambda i, q: 1 + (0.13 if i % 2 else -0.06)
    for pts, bone in grubs: ct_tube(pts, [0.0165, 0.0185, 0.0165, 0.0085], GRUB, bone, 7, 3, bumps=ring)

    # ---- what is a fly's: feet, the third pair of limbs, the sting ----
    module("Hip")
    def chit(p, n, ao, e): s = n.dot(PSX_LIGHT); return psx_lit(C["chitinl"] if s > 0.55 else (C["chitin"] if s > -0.2 else C["chitind"]), n, max(ao, 0.6), metal=True, p=p)
    CH = ct_mat(chit)
    def knob(p, n, ao, e): s = n.dot(PSX_LIGHT); return psx_lit(C["knobl"] if s > 0.35 else (C["knob"] if s > -0.3 else C["chitind"]), n, max(ao, 0.65), metal=True, p=p)
    KN = ct_mat(knob)
    def hairs(a, b, r, k, bone, out):   # the bristles of a fly's leg
        for i in range(k): t = (i + 0.7) / k; q = a.lerp(b, t); d = ((b - a).normalized() * 0.9 + out * (1 if i % 2 else -0.8)).normalized(); ct_horn([q, q + d * r * 1.2, q + d * r * 2.6], r * 0.36, CH, bone, 4, 1, 1)
    for s, x in (("L", 1), ("R", -1)):
        an, kn = J[f"foot.{s}"], J[f"lowerleg01.{s}"]; ll = f"lowerleg.{s}"; low = 0.030 if s == "L" else 0.0
        ct_tube([an + (kn - an) * 0.42, an + (kn - an) * 0.12, an - Z * 0.018], [0.036, 0.029, 0.024], CH, ll, 8, 2)
        for a, L_, dz in ((-0.7, 0.066, 0.02), (0.1, 0.084, 0.0), (0.9, 0.062, 0.03), (3.0, 0.040, 0.06)):   # its toes hang: nothing stands on them
            d = _V((math.sin(a) * 0.9 + 0.1 * x, -math.cos(a), 0)); b = an - Z * 0.010; e = low + dz + 0.001; ct_horn([b, b + d * L_ * 0.62 - Z * (b.z - e) * 0.22, b + d * L_ - Z * (b.z - e) * 0.62, _V((b.x + d.x * L_ * 0.62, b.y + d.y * L_ * 0.62 + 0.02, e))], 0.0200, CH, ll, 6, 1, 3)
        hairs(an + (kn - an) * 0.40, an, 0.034, 4, ll, _V((x * 0.8, 0.5, 0)))
        # the thin black pair
        r0 = _V((0.200 * x, 0.030, 0.870)); k0 = _V((0.525 * x, 0.190, 1.045 - 0.03 * (x < 0))); k1 = _V((0.665 * x, 0.085, 0.715 + 0.03 * (x < 0))); t0 = _V((0.535 * x, -0.045, 0.495 + 0.06 * (x < 0)))
        out = (k0 - r0).normalized(); q = BARE_.cast(r0, out, 0.0, 0.5)   # where it comes out of the flesh
        ct_tube([q - out * 0.030, q + out * 0.018, q + out * 0.064, q + out * 0.104, q + out * 0.126], [0.062, 0.096, 0.086, 0.052, 0.030], KN, "chest", 9, 1, bumps=lambda i, a: 1 + 0.07 * math.cos(3 * a))
        ct_tube([q + out * 0.110, q.lerp(k0, 0.65) + Z * 0.020, k0], [0.032, 0.028, 0.021], CH, "chest", 8, 3)
        ct_tube([k0 - out * 0.022, k0, k0 + (k1 - k0).normalized() * 0.026], [0.022, 0.032, 0.020], KN, "chest", 8, 1); ct_tube([k0, k0.lerp(k1, 0.5) + X * x * 0.014, k1], [0.024, 0.021, 0.014], CH, "chest", 7, 3); ct_tube([k1, k1.lerp(t0, 0.6) + X * x * 0.010, t0], [0.016, 0.012, 0.007], CH, "chest", 6, 3)
        hairs(q.lerp(k0, 0.35), k0, 0.028, 4, "chest", Z); hairs(k0, k1, 0.030, 6, "chest", X * x)
        for a in (-0.5, 0.6): ct_horn([t0, t0 + _V((a * 0.03, -0.022, -0.022)), t0 + _V((a * 0.05, -0.012, -0.052))], 0.009, CH, "chest", 4, 1, 2)
    tail = [_V((0, 0.415, 0.180)), _V((0, 0.385, 0.120)), _V((0, 0.310, 0.075)), _V((0, 0.225, 0.090))]; ct_horn(tail, 0.050, CH, "pelvis", 9, 1, 4)
    for x in (1, -1): ct_horn([_V((0.075 * x, 0.410, 0.215)), _V((0.105 * x, 0.360, 0.150)), _V((0.085 * x, 0.290, 0.130))], 0.024, CH, "pelvis", 6, 1, 3)

    # ---- the pipes it drones by ----
    def iron(p, n, ao, e):
        s = n.dot(PSX_LIGHT); g = _nz.noise(p * 26) + 0.4 * _nz.noise(p * 70)
        for a, b in mouths:
            if (p - b).length < 0.038 and (p - b).dot((b - a).normalized()) < 0.004 and n.dot((b - a).normalized()) > 0.5 and (p - b).length < 0.0262: return C["soot"]
        c = C["rustl"] if s > 0.40 else (C["rust"] if s > -0.25 else C["rustd"]); return psx_lit(c.lerp(C["rustd"], 0.7) if g > 0.30 else c, n, max(ao, 0.6), metal=True, p=p)
    IRON = ct_mat(iron); mouths = []; ABF = Field(); ABF.parts = [q for q in BARE_.parts if q[2] == "pelvis"]
    for y, z, dy, dz, L_ in ((0.22, 0.62, 0.05, 1.0, 0.205), (0.34, 0.56, 0.45, 0.90, 0.165), (0.40, 0.46, 0.85, 0.55, 0.120)):
        for x in (1, -1):
            d = _V((0.62 * x, dy, dz)).normalized(); c = ABF.cast(_V((0.02 * x, y, z)), d, 0.0, 0.5); L2 = L_ * (1.0 if x > 0 else 0.86); a, b = c - d * 0.035, c + d * L2; mouths.append((a, b)); r = 0.0300
            ct_turned(a, b, [(0, r), (0.030, r * 1.28), (0.044, r * 1.28), (0.046, r), (L2 + 0.012, r * 0.96), (L2 + 0.013, r * 1.22), (L2 + 0.034, r * 1.30), (L2 + 0.035, r * 0.95), (L2 + 0.012, r * 0.80)], IRON, "pelvis", 10)

    # ---- the mouth and the eyes ----
    module("Helmet")
    def eye(p, n, ao, e):
        c, r = min(EYES, key=lambda q: abs((p - q[0]).length - q[1])); d = (p - c).normalized(); f = d.dot(_V((-0.30, -0.42, 0.86)).normalized()); a, b = d.dot(hx) * r / 0.0110, d.dot(hu) * r / 0.0110; row = math.floor(b); cell = math.hypot((a + 0.5 * (row % 2)) % 1 - 0.5, b % 1 - 0.5)
        if f > 0.965: return (*_V((0.88, 0.96, 0.92)), 1.0)
        base_ = C["eyel"] if f > 0.74 else (C["eye"].lerp(C["eyel"], 0.35) if f > 0.45 else (C["eye"] if f > -0.1 else C["eyed"])); return base_ if cell < 0.40 else base_.lerp(C["eyed"], 0.65)
    EYE = ct_mat(eye)
    for c, r in EYES: o = Field().ball(c, (r * 1.03,) * 3, "head"); v = _V((r * 1.2,) * 3); ln_mesh(o.at, tuple(c - v), tuple(c + v), r / 7, 420, EYE, "head", 0)
    def lance(p, n, ao, e):
        s = n.dot(PSX_LIGHT) + 0.2 * _nz.noise(p * 30); c = C["lancel"] if s > 0.42 else (C["lance"] if s > -0.35 else C["lanced"])
        return psx_lit(c if ao > 0.4 else C["lanced"], n, max(ao, 0.7), metal=True, p=p)
    LN = ct_mat(lance); root, tip = hp(0, -0.050, 0.060), _V((0.0, -0.740, 0.905))
    ct_tube([root, root.lerp(tip, 0.16), root.lerp(tip, 0.40), root.lerp(tip, 0.72), tip], [0.046, 0.034, 0.026, 0.017, 0.002], LN, "head", 9, 3, bumps=lambda i, q: 1 + 0.10 * math.cos(3 * q))
    dl = (tip - root).normalized()
    for t, a, L_ in ((0.24, 0.6, 0.050), (0.33, 2.7, 0.046), (0.42, 4.6, 0.040), (0.52, 1.5, 0.034), (0.60, 3.7, 0.030)): o = X * math.cos(a) + X.cross(dl) * math.sin(a); q = root.lerp(tip, t) + o * 0.014; ct_horn([q, q + o * L_ * 0.55 - dl * L_ * 0.35, q + o * L_ * 0.8 - dl * L_ * 1.1], 0.0105, LN, "head", 5, 1, 2)   # its barbs
    for i in range(7): a = math.pi * (0.10 + 1.8 * i / 6) - 1.41; o = X * math.sin(a) + hu * -math.cos(a); q = root + o * 0.026 - dl * 0.012; ct_horn([q, q + o * 0.040 + dl * 0.018, q + o * (0.046 + 0.012 * (i % 2)) + dl * 0.062], 0.0165, LN, "head", 5, 1, 3)   # and the torn lips round it

    # ---- what hangs out of it ----
    module("Chest")
    coils = []   # (point, how far along its coil): where the rings are painted
    def bowel(p, n, ao, e):
        q, t = min(coils, key=lambda c: (p - c[0]).length_squared); prev = min(coils, key=lambda c: (p - c[0]).length_squared if abs(c[1] - t) > 0.004 else 9.0); ab = prev[0] - q
        t += (prev[1] - t) * max(0.0, min(1.0, (p - q).dot(ab) / max(1e-9, ab.length_squared)))
        ring_ = (t / 0.036 + 0.18 * _nz.noise(p * 22)) % 1.0; s = n.dot(PSX_LIGHT) + 0.35 * _nz.noise(p * 38)
        c = C["boweld"] if s < -0.25 else (C["bowel"] if s < 0.45 else C["bowell"])
        if ring_ < 0.34: c = C["ringr"].lerp(C["boweld"], 0.45 if s < -0.25 else 0.0)          # ringed red-pink
        elif ring_ < 0.48 or ring_ > 0.93: c = c.lerp(C["bloodd"], 0.65)                     # the groove beside each ring
        if _nz.noise(p * 16 + _V((4, 4, 4))) > 0.24: c = c.lerp(C["bruised"], 0.65)
        return psx_lit(c, n, max(ao, 0.6), metal=True, p=p)
    GUT = ct_mat(bowel); W = lambda x_, y_, z_: _V((x_, y_, z_)); bead = lambda i, q: 1 + (0.13 if i % 3 == 0 else -0.05) + 0.07 * math.sin(i * 2.3 + 3 * q)
    def coil(pts, radii, bone):
        line = ct_tube(pts, radii, GUT, bone, 8, 4, bumps=bead); t = coils[-1][1] + 1.0 if coils else 0.0
        for a, b in zip(line, line[1:]):
            for k in range(4): coils.append((a.lerp(b, k / 4), t + (b - a).length * k / 4))
            t += (b - a).length
    coil([W(0.055, -0.235, 1.000), W(0.075, -0.290, 0.945), W(0.050, -0.300, 0.865), W(0.000, -0.270, 0.830), W(-0.045, -0.225, 0.800), W(-0.060, -0.150, 0.790)], [0.026, 0.028, 0.028, 0.028, 0.027, 0.024], "chest")
    coil([W(-0.050, -0.230, 0.990), W(-0.075, -0.282, 0.930), W(-0.040, -0.290, 0.870), W(0.010, -0.262, 0.850)], [0.024, 0.026, 0.025, 0.020], "chest")
    coil([W(-0.030, -0.165, 0.800), W(-0.065, -0.205, 0.745), W(-0.020, -0.220, 0.690), W(0.050, -0.212, 0.700), W(0.105, -0.180, 0.745), W(0.120, -0.120, 0.800)], [0.022, 0.026, 0.027, 0.027, 0.026, 0.022], "pelvis")

    # ---- the wings: windows ----
    def vein(p, n, ao, e):
        s = n.dot(PSX_LIGHT); g = _nz.noise(p * 14); c = C["veinl"] if s > 0.35 else (C["vein"] if s > -0.3 else C["veind"])
        if ao < 0.6: c = c.lerp(C["bruise"], min(0.7, (0.6 - ao) * 2.2))
        if g > 0.28: c = c.lerp(C["bruise"], 0.45)
        return psx_lit(c, n, max(ao, 0.65), metal=True, p=p)
    VE = ct_mat(vein)
    for x in (1, -1):
        R0 = _V((0.110 * x, 0.075, 1.125)); T0 = _V((0.680 * x, 0.430, 1.560)) if x > 0 else _V((-0.690, 0.390, 1.515)); L_ = (T0 - R0).length; d = (T0 - R0).normalized()
        bk = _V((-d.y * x, abs(d.x), 0)).normalized() + _V((0, 0, -0.26)); bk = (bk - d * bk.dot(d)).normalized(); no = d.cross(bk) * x; no = no if no.z > 0 else -no
        def at(u, w, up=0.0): return R0 + d * (u * L_) + bk * w + no * (up + 0.055 * math.sin(math.pi * u) - 0.55 * w * w)   # (bowed along its length and across)
        lead = lambda u: -0.075 * math.sin(math.pi * min(1, u * 1.02)) ** 0.8                              # its front edge and its back edge
        trail = lambda u: 0.034 + 0.355 * math.sin(math.pi * min(1.0, 0.06 + 0.92 * u) ** 1.35) ** 0.75
        ch = lambda u, v: lead(u) + (trail(u) - lead(u)) * v
        F_ = Field(); wing = "chest"; pt = lambda u, v, up=0.0: at(u, ch(u, v), up)
        F_.ball(R0, (0.075, 0.075, 0.060), wing).line([pt(u, 0.0) for u in (0, 0.15, 0.32, 0.50, 0.68, 0.84, 0.96, 1.0)], [0.046, 0.042, 0.034, 0.028, 0.024, 0.020, 0.016, 0.012], wing, 0.03)
        ribs = [[(0, 0.2), (0.25, 0.22), (0.55, 0.20), (0.90, 0.16)], [(0, 0.4), (0.22, 0.46), (0.52, 0.44), (0.80, 0.52), (0.955, 0.62)], [(0, 0.6), (0.18, 0.72), (0.45, 0.70), (0.72, 0.99)], [(0, 0.8), (0.16, 0.95), (0.42, 0.985)]]
        for r_ in ribs: F_.line([pt(*q) for q in r_], [0.030 - 0.018 * i / (len(r_) - 1) for i in range(len(r_))], wing, 0.022)
        rim = [(0.42, 0.99), (0.56, 0.99), (0.72, 0.99), (0.86, 0.98), (0.955, 0.80), (1.0, 0.1)]; F_.line([pt(*q) for q in rim], [0.012] * len(rim), wing, 0.012)
        for (u0, v0), (u1, v1) in (((0.30, 0.0), (0.33, 0.21)), ((0.62, 0.0), (0.60, 0.20)), ((0.40, 0.21), (0.36, 0.45)), ((0.68, 0.19), (0.70, 0.48)), ((0.34, 0.45), (0.30, 0.71)), ((0.58, 0.45), (0.60, 0.84)), ((0.84, 0.17), (0.86, 0.56))): F_.cone(pt(u0, v0), pt(u1, v1), 0.0115, 0.0115, wing, 0.022)   # leads between the panes
        for u, v, r in ((0.10, 0.1, 0.040), (0.20, 0.0, 0.040), (0.17, 0.5, 0.036), (0.35, 0.01, 0.032), (0.36, 0.45, 0.024), (0.55, 0.01, 0.030), (0.60, 0.20, 0.020), (0.70, 0.48, 0.022), (0.75, 0.02, 0.024), (0.31, 0.71, 0.024), (0.05, 0.7, 0.036)): F_.ball(pt(u, v, 0.006), (r,) * 3, wing, 0.010)
        P_ = [pt(u / 12, v / 4) for u in range(13) for v in range(5)] + [R0]; lo = tuple(min(q[i] for q in P_) - 0.085 for i in range(3)); hi = tuple(max(q[i] for q in P_) + 0.085 for i in range(3))
        module("Wings"); ln_mesh(F_.at, lo, hi, 0.0074 if not fast else 0.011, 3400, VE, wing, 1)
        # the panes: one sheet under the tracery, its hind part broken out in three places
        module("Accent"); broken = [(0.50, 0.99, 0.10, 0.23), (0.78, 0.86, 0.055, 0.15), (0.24, 0.99, 0.07, 0.17)] if x > 0 else [(0.64, 0.99, 0.085, 0.24), (0.36, 0.90, 0.045, 0.13), (0.88, 0.80, 0.045, 0.16)]
        def gone(u, v): return any(((u - a) / p_) ** 2 + ((v - b) / q_) ** 2 < 1 + 0.45 * _nz.noise(_V((u * 17, v * 9, x * 3))) for a, b, p_, q_ in broken)
        nu, nv = 44, 16; vs, fs, idx = [], [], {}
        def corner(i, j, side):
            if (i, j, side) not in idx: idx[(i, j, side)] = len(vs); u = 0.02 + 0.97 * i / nu; vs.append(pt(u, j / nv, 0.004 * side + 0.004 * _nz.noise(_V((u * 9, j * 0.4, x)))))
            return idx[(i, j, side)]
        keep = {(i, j) for i in range(nu) for j in range(nv) if not gone(0.02 + 0.97 * (i + 0.5) / nu, (j + 0.5) / nv)}
        for i, j in keep:
            q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; fs.append(tuple(corner(*a, 1) for a in q)); fs.append(tuple(corner(*a, -1) for a in reversed(q)))
            for (da, db), (a, b) in (((0, -1), (q[0], q[1])), ((1, 0), (q[1], q[2])), ((0, 1), (q[2], q[3])), ((-1, 0), (q[3], q[0]))):
                if (i + da, j + db) not in keep: fs.append((corner(*a, -1), corner(*b, -1), corner(*b, 1), corner(*a, 1)))
        ct_solid(vs, fs, "accent", wing, 60, worn=False)
    module("Body")


FIG_SULTANATE["fly-herald"] = fly_herald; RAGDOLL.add("fly-herald")
