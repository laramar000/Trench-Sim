# The Cult's Plague Thrall (class A, 25 mm), on the owner's references as cues only (docs/art-pipeline.md). Run by make_figures.py in its own
# names, after figures_court.py (shapes, paints) and figures_sultanate_lion.py (Field: flesh as one skin round solids). Built in inches as
# drawn, the face toward -y; x > 0 is its own left.


def plague_thrall():
    # Plague Thrall: one of the plague pit's dead, got up again. A stooped, swollen man of tallow-pale flesh: a great hanging belly burst down
    # the front, its bowels out in loops; a growth like a second head over the left shoulder, riddled with holes; the bald head thrust out in
    # front of it, all but swallowed, with one huge fly's eye and a jaw that has dropped to the breast. One arm swollen, one starved, both
    # reaching. The seat colour: what is left of its winding sheet, over the right shoulder and round the loins, tied with grave rope.
    global UV_ANGLE, RIG_SKIN, TEX_MOST
    ct_begin(tex=512, body=30000, skin="7f785e", skind="474034", skinl="9f9776", skinh="cdc5a0", bruise="6b4a58", bruised="33222c", raw="80241e", rawd="440e0e", gut="9e3a34", gutd="4e1216", gutl="cf7c66", blood="6a0f0c", bloodd="2a0506",
             pus="b8902e", pusl="dcbc58", pusd="6a4414", eye="16323a", eyed="050c10", eyel="4fa0a0", bone="c6b48c", boned="74583a", bonel="ece0bc", rope="7a6444", roped="34281a", ropel="a89068", linen="8a7c62", linend="42382a", linenl="b0a282", nail="3a2e26")
    UV_ANGLE = 70; TEX_MOST = {"Body": 1408, "Helmet": 384, "Chest": 640, "Accent": 768}
    C = CT_C; X, Y, Z = _V((1, 0, 0)), _V((0, 1, 0)), Z3; fast = bool(os.environ.get("FIG_FAST"))
    J = ct_joints((0.235, -0.01, 0.93), (0.390, 0.03, 0.70), (0.350, -0.195, 0.520), (0.105, 0.03, 0.56), (0.150, -0.085, 0.32), (0.155, -0.070, 0.075), (-0.040, -0.085, 1.00), (-0.060, -0.235, 1.200),
                  right={"upperarm01": (-0.225, -0.02, 0.92), "lowerarm01": (-0.360, 0.03, 0.70), "wrist": (-0.335, -0.220, 0.60), "lowerleg01": (-0.150, 0.03, 0.32), "foot": (-0.160, 0.130, 0.075)})
    HX = _V((-0.078, -0.205, 1.085)); hf = _V((-0.10, -0.95, -0.30)).normalized(); hu = _V((0.10, -0.28, 0.95)); hu = (hu - hf * hu.dot(hf)).normalized(); hx = hu.cross(hf); hx = hx if hx.x > 0 else -hx; ax = (hx, hf, hu)
    hp = lambda a, u, f: HX + hx * a + hu * u + hf * f

    # ---- the flesh ----
    F = Field()
    F.ball((0, 0.05, 0.58), (0.165, 0.135, 0.12), "pelvis").ball((0.015, -0.085, 0.70), (0.248, 0.232, 0.190), "pelvis", 0.05).ball((0.03, -0.170, 0.572), (0.215, 0.165, 0.130), "pelvis", 0.03)   # the belly, and the apron of it over the thighs
    F.ball((0, -0.01, 0.87), (0.205, 0.150, 0.135), "chest", 0.05).ball((0.0, 0.075, 0.93), (0.205, 0.120, 0.125), "chest", 0.05)
    F.ball((0.085, -0.135, 0.850), (0.095, 0.060, 0.068), "chest", 0.012).ball((-0.095, -0.130, 0.840), (0.092, 0.060, 0.062), "chest", 0.012)      # slack breasts
    for z, x, r in ((0.80, 0.19, 0.038), (0.735, 0.205, 0.040)):   # rolls at its flanks
        for s_ in (1, -1): F.line([(x * s_ * 0.7, -0.17, z - 0.02), (x * s_ * 1.02, -0.05, z), (x * s_ * 0.72, 0.09, z + 0.03)], [r * 0.6, r, r * 0.6], "pelvis" if z < 0.77 else "chest", 0.014)
    F.cone((-0.175, 0.035, 0.955), (0.0, 0.045, 1.020), 0.085, 0.090, "chest", 0.03)                        # its hunched back
    for i in range(7): t = i / 6; F.ball((-0.035 + 0.030 * t, 0.205 - 0.022 * abs(2 * t - 0.7) - 0.025 * t, 1.000 - 0.335 * t), (0.030, 0.032, 0.022), "chest" if i < 5 else "pelvis", 0.010)   # its backbone, knob by knob
    for i in range(3):
        for s_ in (1, -1): z = 0.900 - 0.062 * i; F.line([(-0.02 + 0.045 * s_, 0.170 - 0.012 * i, z), (0.125 * s_, 0.135, z - 0.020), (0.195 * s_, 0.045, z - 0.050)], [0.020, 0.027, 0.016], "chest", 0.010)   # and its ribs
    # the growth over the left shoulder
    grow = [((0.205, 0.070, 1.015), 0.128), ((0.290, -0.020, 0.965), 0.086), ((0.105, 0.135, 1.020), 0.092), ((0.275, 0.130, 0.945), 0.086), ((0.195, -0.055, 1.000), 0.062)]
    for c, r in grow: F.ball(c, (r, r, r * 0.95), "chest", 0.022)
    F.ball((-0.215, 0.0, 0.925), (0.085, 0.085, 0.080), "upperarm.R", 0.04)
    # neck and skull; the jaw has dropped
    F.cone((-0.03, 0.00, 1.00), hp(0, -0.02, -0.05), 0.095, 0.078, "chest", 0.04).line([(-0.165, -0.045, 0.985), (-0.120, -0.135, 0.965), (-0.030, -0.150, 0.945), (0.060, -0.105, 0.960), (0.120, -0.040, 0.98)], [0.040, 0.044, 0.044, 0.040, 0.030], "chest", 0.012).ball(hp(0, 0.020, -0.012), (0.083, 0.103, 0.090), "head", 0.02, tilt=ax).ball(hp(0, -0.050, 0.035), (0.062, 0.058, 0.062), "head", 0.03, tilt=ax)
    F.line([hp(0.055, -0.055, 0.02), hp(0.046, -0.135, 0.055), hp(0.0, -0.160, 0.078), hp(-0.046, -0.135, 0.055), hp(-0.055, -0.055, 0.02)], [0.024, 0.021, 0.022, 0.021, 0.024], "head", 0.02)
    F.ball(hp(0.060, 0.030, 0.020), (0.040, 0.050, 0.044), "head", 0.02, tilt=ax)                       # the lump that has closed the other eye
    claws = []
    for s, x, fat in (("L", 1, 1.0), ("R", -1, 0.66)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"
        F.cone(sh, el, 0.082 * (0.55 + 0.45 * fat), 0.060 * (0.45 + 0.55 * fat), ua, 0.022); F.line([el, el.lerp(wr, 0.45), wr], [0.060 * (0.5 + 0.5 * fat), 0.078 * fat, 0.044 * (0.4 + 0.6 * fat)], la, 0.018)
        if s == "L": F.ball(el.lerp(wr, 0.55) + _V((0.035, 0.01, -0.025)), (0.052, 0.056, 0.052), la, 0.014)
        k = 1.12 if s == "L" else 1.0; d = (wr - el).normalized(); fw = (d + _V((0, -0.25, -0.25 if s == "L" else 0.10))).normalized(); tr = fw.cross(_V((-0.35 * x, 0, 1))).normalized(); tr = tr if tr.x * x > 0 else -tr; up = tr.cross(fw); up = up if up.z > 0 else -up
        h = lambda f, t, z=0.0: wr + (fw * f + tr * t + up * z) * k
        F.ball(h(0.042, 0), (0.046 * k, 0.050 * k, 0.026 * k), la, 0.03, tilt=(tr, fw, up))
        for i in range(4):
            j = i - 1.5; g = (fw + tr * j * 0.24).normalized(); L_ = (0.062, 0.076, 0.074, 0.056)[i] * k; b = h(0.074 - 0.006 * j * j, j * 0.026); m = b + g * L_ * 0.55 + up * 0.012; e = b + g * L_ - up * 0.018
            F.line([b, m, e], [0.0165 * k, 0.0155 * k, 0.0125 * k], la, 0.010); claws.append(([e - up * 0.002, e + g * 0.020 - up * 0.016, e + g * 0.024 - up * 0.040], 0.0125 * k, la))
        b = h(0.018, -0.040); m = h(0.050, -0.074); e = h(0.086, -0.078, -0.014); F.line([b, m, e], [0.018 * k, 0.017 * k, 0.013 * k], la, 0.010); claws.append(([e, e + fw * 0.018 - up * 0.014, e + fw * 0.020 - up * 0.034], 0.0125 * k, la))
        # legs: one swollen like a trunk, one wasted
        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; ul, ll = f"upperleg.{s}", f"lowerleg.{s}"; g = 1.0 if s == "R" else 0.82
        F.cone(hip, kn, 0.108, 0.068 * g, ul, 0.04).line([kn, kn.lerp(an, 0.35) + _V((0, 0.018, 0)), an], [0.066 * g, 0.074 * g, 0.050 * g], ll, 0.03)
        fw = _V((0.35 * x, -1, 0)).normalized(); tr = _V((-fw.y, fw.x, 0)); w0 = _V((an.x, an.y, 0))
        F.cone(an, w0 + Z * 0.040, 0.050 * g + 0.004, 0.050, ll, 0.03).cone(w0 + Z * 0.036 + fw * 0.02, w0 + fw * 0.085 + Z * 0.026, 0.046, 0.034, ll, 0.03)
        for i in range(4): j = i - 1.5; q = w0 + fw * (0.092 - 0.006 * j * j) + tr * j * 0.023; F.cone(q + Z * 0.022, q + (fw + tr * j * 0.15) * 0.028 + Z * 0.015, 0.0165, 0.0145, ll, 0.010)
    BARE_ = Field(); BARE_.parts = list(F.parts)

    from mathutils import Quaternion
    # ---- what the sickness has opened ----
    pits = []   # (middle, outward, half width)
    def pit(o, d, r, bone, turn=0.0, long=1.35):   # an uneven hole eaten into the flesh, its edge only a little swollen; a small one beside it
        own = Field(); own.parts = [q for q in BARE_.parts if q[2] == bone or (bone in ("pelvis", "chest") and q[2] in ("pelvis", "chest"))]; c = own.cast(o, d, 0.0, 0.5); n = own.normal(c); a = n.orthogonal().normalized(); a = Quaternion(n, turn) @ a; b = n.cross(a); F.ball(c - n * r * 1.35, (r * 1.62,) * 3, bone, 0.03)
        q = BARE_.on(c + a * r * 1.65 + b * r * 0.75)
        for m, k in ((c, 1.0), (q, 0.42)): h_ = Field(); h_.ball(m - n * r * 0.25 * k, (r * long * k, r * 0.86 * k, r * 1.7 * k), "x", 0.004, tilt=(a, b, n)); pits.append((m, n, r * k, h_))
    G0 = _V((0.205, 0.070, 1.005))
    for d, r, t in (((0.42, -0.88, 0.30), 0.036, 0.3), ((-0.05, 0.60, 0.95), 0.036, 1.9), ((0.90, 0.05, 0.62), 0.036, 1.0), ((0.35, 0.95, 0.20), 0.044, 2.6)): pit(G0, d, r, "chest", t)
    pit((0.02, -0.08, 0.68), (0.95, -0.42, 0.42), 0.036, "pelvis", 0.8, 1.6); pit((0.02, -0.08, 0.64), (-0.90, -0.62, -0.12), 0.030, "pelvis", 2.2, 1.5)
    pit((0.0, 0.05, 0.655), (0.80, 0.80, 0.0), 0.030, "pelvis", 1.2, 1.5); pit(J["upperleg01.R"].lerp(J["lowerleg01.R"], 0.72), (-0.75, -0.65, 0), 0.025, "upperleg.R", 0.4, 1.6); pit(J["lowerarm01.L"].lerp(J["wrist.L"], 0.40), (0.55, -0.35, 0.75), 0.025, "lowerarm.L", 1.5, 1.6)
    WOUND = _V((0.0, -0.305, 0.640)); wn = _V((0.0, -1.0, 0.12)).normalized()
    lip = [WOUND + _V(((0.098 + 0.012 * math.sin(3 * q + 1)) * math.sin(q), 0, (0.142 + 0.016 * math.sin(4 * q)) * math.cos(q))) for q in (2 * math.pi * i / 18 for i in range(18))]; lip = [BARE_.cast(_V((q.x * 0.6, -0.08, q.z)), _V((q.x * 0.5, -1, 0)), 0, 0.5) for q in lip]
    for a, b in zip(lip, lip[1:] + lip[:1]): F.cone(a, b, 0.019, 0.019, "pelvis", 0.022)   # its torn edge, swollen and turned back
    CUT = Field(); CUT.ball(WOUND + _V((0, 0.02, 0)), (0.086, 0.150, 0.130), "pelvis")
    for c, n, r, h_ in pits: CUT.parts += h_.parts
    MAW = Field(); MAW.line([hp(0.0, -0.040, 0.115), hp(0.0, -0.085, 0.095), hp(0, -0.120, 0.085)], [0.030, 0.036, 0.030], "head", 0.02); CUT.parts += MAW.parts
    EYES = [(hp(-0.040, 0.040, 0.050), 0.071), (hp(0.046, 0.082, 0.060), 0.023)]   # one great eye, and one that is coming
    for c, r in EYES: F.ball(c, (r * 1.10,) * 3, "head", 0.018); CUT.ball(c + (c - HX).normalized() * r * 0.35, (r * 1.0,) * 3, "head", 0.004)

    def skin_at(P):
        d = F.at(P); fold = _np.sin(P[:, 2] * 105 + 14 * P[:, 0] ** 2 * 10 + 2.2 * _np.sin(P[:, 0] * 13 + P[:, 1] * 9)); near = _np.exp(-((P[:, 2] - 0.70) / 0.17) ** 2)
        d = d + 0.0042 * fold * near; c = CUT.at(P); k = 0.008; h_ = _np.maximum(k - _np.abs(d + c), 0) / k; return _np.maximum(_np.maximum(d, -c) + h_ * h_ * k * 0.25, 0.001 - P[:, 2])

    holes = pits; sores = []
    def hide(p, n, ao, e):
        s = n.dot(PSX_LIGHT) + 0.10 * _nz.noise(p * 16); g = _nz.noise(p * 9) + 0.4 * _nz.noise(p * 27); tint = 0.0
        for c, _, r, h_ in holes:
            if (p - c).length > r * 3.2: continue
            d = h_.f(p) + 0.004 * g
            if d < 0.0035: return psx_lit(C["bloodd"], n, 1, p=p)
            if d < 0.0105: return psx_lit(C["raw"], n, max(ao, 0.7), metal=True, p=p)
            if d < 0.034: tint = max(tint, 0.8 * (1 - (d - 0.0105) / 0.0235))
        for c, r in sores: tint = max(tint, 0.95 * sstep((1.75 + 0.3 * g - (p - c).length / r) / 0.7))
        q = p - WOUND; w = math.sqrt((q.x / 0.086) ** 2 + (q.z / 0.130) ** 2)
        if p.y < -0.12 and w < 1.55:
            if w < 0.98 : return psx_lit(C["bloodd"], n, 1, p=p)
            if w < 1.20 + 0.10 * g: return psx_lit(C["raw"] if ao > 0.5 else C["rawd"], n, max(ao, 0.7), metal=True, p=p)
        m = MAW.f(p)
        if m < 0.003: return psx_lit(C["bloodd"], n, 1, p=p)
        if m < 0.013: return psx_lit(C["raw"], n, max(ao, 0.7), p=p)
        # blood run down from the wound and the jaw
        if p.y < -0.10 and p.z < 0.62 and _nz.noise(_V((p.x * 34, 1, p.z * 4))) > -0.10 + 0.9 * max(0.0, abs(p.x) / 0.07 - 0.75) + 1.2 * max(0.0, 0.30 - p.z): return psx_lit(C["blood"], n, max(ao, 0.6), p=p)
        if p.y < -0.11 and 0.66 < p.z < 0.99:   # from the jaw: a smear, and three runs out of it, none as long as the next
            x_ = p.x + 0.045 + 0.007 * _nz.noise(_V((3, 1, p.z * 22)))
            if any(abs(x_ - a) < w_ * min(1.0, max(0.0, (p.z - z_) / 0.03) + 0.35) and p.z > z_ for a, w_, z_ in ((0.0, 0.040 + 0.010 * g, 0.895), (-0.022, 0.0095, 0.80), (0.010, 0.013, 0.735), (0.034, 0.0085, 0.845))): return psx_lit(C["blood"], n, max(ao, 0.6), p=p)
        t_ = s + 0.10 * g; c = C["skin"].lerp(C["skinl"], sstep((t_ - 0.15) / 0.5)) if t_ > 0.15 else C["skin"].lerp(C["skind"], 0.38 * sstep((0.15 - t_) / 0.6))   # (the tones run into one another)
        for s_ in "LR":   # hands and feet: black with the death that began there
            t = min((p - J[f"wrist.{s_}"]).length / 0.16 + (0.35 if p.y > J[f"wrist.{s_}"].y + 0.02 else 0), 2) if abs(p.x) > 0.2 else 2
            if t < 1.0 + 0.25 * g: c = c.lerp(C["bruised"], 0.62)
        if p.z < 0.17 + 0.05 * g: c = c.lerp(C["bruised"], 0.70)
        head = (p - HX).length < 0.125
        if not head:
            b = _nz.noise(p * 5.2 + _V((3, 1, 7)))
            grown = sstep((0.24 - (p - G0).length) / 0.07); c = c.lerp(C["bruise"], 0.50 * grown)                              # the growth is darker than the man, so that his head parts from it
            hang = sstep((p.y - 0.02) / 0.08) * sstep((p.z - 0.50) / 0.08) * (1 - grown); c = c.lerp(C["skinh"], 0.70 * hang * sstep((ao - 0.55) / 0.3)); c = c.lerp(C["bruise"], 0.55 * hang * sstep((0.10 - _nz.noise(p * 9 + _V((8, 2, 1))) - 2.2 * (ao - 0.8)) / 0.25) * 0.8)                                  # its back: bone pale under the skin, blood settled between
            if b > 0.16: c = c.lerp(C["bruise"], min(0.75, (b - 0.10) * 3.2))
            if p.z < 0.60 and p.z > 0.17: c = c.lerp(C["bruise"], 0.28)
            if n.z < -0.35: c = c.lerp(C["bruised"], 0.45)
        elif s > -0.2: c = c.lerp(C["skinh"], 0.60)
        if tint > 0: c = c.lerp(C["bruise"].lerp(C["raw"], 0.45), tint)
        if ao < 0.60: c = c.lerp(C["bruised"], min(0.75, (0.60 - ao) * 2.4))
        if J["foot.L"].z + 0.02 < p.z < 0.30 and p.x > 0.05:   # grave linen round the left shin
            t = p.z * 30 + 1.3 * math.sin(math.atan2(p.y + 0.07, p.x - 0.155)); t -= math.floor(t); c = C["linend"] if t < 0.22 else (C["linenl"] if s > 0.35 else C["linen"])
            if g > 0.32: c = c.lerp(C["blood"], 0.6)
        return psx_lit(c, n, max(ao, 0.62), p=p)
    module("Body"); ln_mesh(skin_at, (-0.50, -0.50, -0.02), (0.50, 0.36, 1.26), 0.0095 if not fast else 0.012, 8200, ct_mat(hide), None, 1)
    RIG_SKIN = (lambda P: BARE_.bones(P, 0.028), {"Body", "Accent"})
    NAIL = ct_mat(lambda p, n, ao, e: psx_lit(C["nail"], n, ao, metal=True, p=p))
    for pts, r, bone in claws: ct_horn(pts, r, NAIL, bone, 5, 1, 2)

    # ---- the eye, the teeth ----
    module("Helmet")
    def eye(p, n, ao, e):
        c, r = min(EYES, key=lambda q: abs((p - q[0]).length - q[1])); d = (p - c).normalized(); f = (_V((-0.45, -0.55, 0.75)).normalized()).dot(d); a, b = d.dot(hx) * r / 0.0105, d.dot(hu) * r / 0.0105; row = math.floor(b); cell = math.hypot((a + 0.5 * (row % 2)) % 1 - 0.5, b % 1 - 0.5)
        if f > 0.972: return (*_V((0.85, 0.95, 0.90)), 1.0) if r > 0.04 else C["eyel"]
        base_ = C["eyel"] if f > 0.72 else (C["eye"] if f > 0.05 else C["eyed"]); return base_ if cell < 0.40 else base_.lerp(C["eyed"], 0.6)
    EYE = ct_mat(eye)
    for c, r in EYES:
        o = Field().ball(c, (r,) * 3, "head"); v = _V((r * 1.2,) * 3); ln_mesh(o.at, tuple(c - v), tuple(c + v), r / 6, 260 if r > 0.04 else 80, EYE, "head", 0)
    TOOTH = ct_mat(lambda p, n, ao, e: psx_lit(C["bonel"] if n.dot(PSX_LIGHT) > -0.4 else C["bone"], n, 1, p=p))
    for a, u, l in ((-0.030, -0.030, -0.052), (0.0, -0.026, -0.034), (0.030, -0.030, -0.056)): ct_horn([hp(a, u, 0.090), hp(a, u + l * 0.6, 0.100), hp(a, u + l, 0.098)], 0.0145, TOOTH, "head", 5, 1, 2)
    for a, u, l in ((-0.026, -0.146, 0.046), (0.022, -0.148, 0.042)): ct_horn([hp(a, u, 0.076), hp(a, u + l * 0.6, 0.084), hp(a, u + l, 0.082)], 0.0145, TOOTH, "head", 5, 1, 2)

    # ---- its bowels, its boils, the rope ----
    module("Chest")
    def gut(p, n, ao, e):
        s = n.dot(PSX_LIGHT); w = _nz.noise(p * 38); c = C["gutl"] if s > 0.62 else (C["gut"] if s > -0.15 else C["gutd"])
        if ao < 0.5: c = C["gutd"]
        elif w > 0.30: c = c.lerp(C["blood"], 0.6)
        return psx_lit(c, n, max(ao, 0.6), metal=True, p=p)
    GUT = ct_mat(gut); W = lambda a, f, z: _V((a, WOUND.y - f, WOUND.z + z)); beads = lambda i, q: 1 + 0.10 * math.sin(i * 1.9)
    ct_tube([W(0.030, -0.12, 0.060), W(0.020, -0.075, 0.030), W(-0.035, -0.045, 0.026), W(-0.056, -0.015, -0.012), W(-0.010, 0.020, -0.022), W(0.050, 0.008, -0.012), W(0.056, 0.012, -0.060), W(0.0, 0.040, -0.072), W(-0.050, 0.000, -0.070)], [0.026] * 9, GUT, "pelvis", 7, 3, bumps=beads)   # up out of the dark, across, and over the lower lip
    ct_tube([W(-0.045, -0.02, -0.055), W(-0.062, 0.050, -0.095), W(-0.066, 0.052, -0.185), W(-0.030, 0.050, -0.245), W(0.012, 0.050, -0.190), W(0.004, 0.045, -0.100), W(0.0, -0.03, -0.060)], [0.025, 0.026, 0.026, 0.026, 0.025, 0.026, 0.024], GUT, "pelvis", 7, 3, bumps=beads)
    ct_tube([W(0.015, -0.02, -0.065), W(0.036, 0.055, -0.090), W(0.048, 0.056, -0.140), W(0.074, 0.040, -0.150), W(0.080, 0.022, -0.100), W(0.050, -0.03, -0.055)], [0.023, 0.024, 0.024, 0.024, 0.023, 0.022], GUT, "pelvis", 7, 3, bumps=beads)
    def boil(p, n, ao, e): s = n.dot(PSX_LIGHT); return psx_lit(C["pusl"] if s > 0.45 else (C["pus"] if s > -0.2 and ao > 0.45 else C["pusd"]), n, max(ao, 0.7), metal=True, p=p)
    BOIL = ct_mat(boil)
    def boils(o, d, bone, size, many):   # matter coming up through the skin: low heads of every size, sunk in a sore
        c = BARE_.cast(o, d, 0, 0.5); n = BARE_.normal(c); t = n.orthogonal().normalized(); w = n.cross(t)
        for i in range(many):
            a = 2.4 * i; r = size * (1.0, 0.62, 0.78, 0.45, 0.55, 0.38)[i % 6]; q = BARE_.on(c + (t * math.cos(a) + w * math.sin(a)) * size * (0 if i == 0 else 0.95 + 0.16 * i)); q = q - BARE_.normal(q) * r * 0.48
            sphere(tuple(q), r, BOIL, seg=8, rings=6); ride(bpy.context.object, bone); sores.append((q, r * 1.25))
    boils(G0, (-0.50, -0.45, 0.85), "chest", 0.032, 6); boils(J["lowerarm01.R"].lerp(J["wrist.R"], 0.35), (-0.7, 0.1, 0.7), "lowerarm.R", 0.024, 4)
    TR = Field(); TR.parts = [p for p in BARE_.parts if p[2] in ("pelvis", "chest")]
    ropel = lambda p, n, ao, e: psx_lit(C["roped"] if math.sin((p.x + p.y * 0.6) * 170 + p.z * 210) < -0.35 or ao < 0.4 else (C["ropel"] if n.dot(PSX_LIGHT) > 0.3 else C["rope"]), n, max(ao, 0.6), p=p)
    ROPE = ct_mat(ropel)

    # ---- the winding sheet ----
    module("Accent")
    HIPF = Field(); HIPF.parts = [p for p in BARE_.parts if p[2] == "pelvis" or p[2].startswith("upperleg")]
    waist = lambda a: _V((0.0 + math.sin(a), -math.cos(a), 0)); ztop = lambda a: 0.640 - 0.115 * max(0.0, math.cos(a)) ** 0.7 + 0.01 * math.sin(a * 3)
    def loin(u, v):   # round the hips from one side of the wound, behind, to the other, lower at the back
        a = math.radians(72 + 216 * u); back = 0.5 - 0.5 * math.cos(a); L_ = 0.10 + 0.17 * back + v ** 2 * (0.040 * _nz.noise(_V((u * 9, 2, 5))) + 0.022 * math.sin(u * 23)); z = ztop(a) - L_ * v
        o = _V((0.0, 0.03 - 0.06 * max(0, math.cos(a)), z)); top_ = HIPF.cast(_V((0, o.y, ztop(a))), waist(a), 0.012, 0.42); here = HIPF.cast(o, waist(a), 0.014, 0.42); r = max((here - o).length * (1 if v < 0.9 else 1.0), (top_ - _V((0, o.y, ztop(a)))).length * (1 - 0.12 * v))
        return o + waist(a) * (r + 0.030 * (0.15 + 0.85 * v) * abs(math.sin(a * 5.5 + 0.9 * math.sin(v * 2))) ** 0.7 - 0.006)
    ct_sheet(loin, 46, 6, "accentcloth", None, 0.010, sharp=60, inward=(0, 0.03, 0.50))
    SHF = Field(); NECK_ = [p for p in BARE_.parts if p[0] == "cone" and p[2] == "chest" and abs(p[1][0][2] - 1.0) < 1e-6]; SHF.parts = [p for p in BARE_.parts if not any(p is q for q in NECK_) and p[2] in ("chest", "upperarm.R") or (p[2] == "pelvis" and p[0] == "ball")]
    def shawl(u, v, up=0.0):   # over the right shoulder, from the breast to the small of the back; u from the neck outward
        w = math.radians(-14 + 214 * v); wide = -2 * sstep((v - 0.45) / 0.4); t = math.radians(wide + (68 - wide) * u); hang = min(1.0, abs(v - 0.40) / 0.45)
        w += (0.13 * math.sin(u * 5.1 + 0.6) + 0.10 * _nz.noise(_V((u * 4.1, 3, 1)))) * max(0.0, abs(v - 0.4) / 0.6 - 0.5) * (2.0 if v > 0.4 else -1.6)   # (its hem runs unevenly, in long tongues)
        d = _V((-math.sin(t), -math.cos(w) * math.cos(t), math.sin(w) * math.cos(t))); o = _V((-0.105 - 0.030 * u, 0.0, 0.870))
        run = u * 4.6 + 0.35 * math.sin(v * 4) + 0.5 * (v - 0.4); crease = abs(math.sin(math.pi * run)) ** 0.7; cross = 0.006 * math.sin(v * 17 + 5 * u) * (1 - hang)
        return SHF.cast(o, d, 0.006 + up + 0.022 * (0.35 + 0.65 * hang) * crease + cross, 0.45)   # deep folds, lying on the flesh between them
    ct_sheet(shawl, 30, 16, "accentcloth", None, 0.012, sharp=60, inward=(-0.08, 0.0, 0.86))
    ct_tube([shawl(0.0, v / 11, 0.010) for v in range(12)], [0.006, 0.015, 0.021, 0.025, 0.026, 0.026, 0.026, 0.024, 0.023, 0.020, 0.015, 0.006], "accentcloth", None, 6, 2, bumps=lambda i, q: 1 + 0.22 * math.sin(3 * q + i * 0.9))   # its edge, rolled thick at the neck
    module("Chest")
    belt = [HIPF.cast(_V((0, 0.03 - 0.06 * max(0, math.cos(a)), ztop(a) - 0.022)), waist(a), 0.026, 0.42) for a in (math.radians(62 + 236 * i / 26) for i in range(27))]
    ct_tube(belt, [0.0155] * len(belt), ROPE, "pelvis", 6, 1)
    module("Body")


FIG_SULTANATE["plague-thrall"] = plague_thrall; RAGDOLL.add("plague-thrall")
