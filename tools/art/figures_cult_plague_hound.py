# The Cult's Plague Hound (class F, 30 x 60 mm), on the owner's references as cues only (docs/art-pipeline.md). Run by make_figures.py
# in its own names, after figures_sultanate_lion.py, whose fields of flesh (Field, ln_mesh) it is made of, and figures_court.py, whose
# shapes and paints it uses. Built in inches as drawn, the face toward -y, along the length of its base.
FIG_CULT = {}


def plague_hound():
    # Plague Hound: a starved, blind dog, all legs, its hide a pale sack eaten into holes over bare ribs, its back bristling. A dog's
    # skull with sewn-up pits for eyes and torn ears; out of the open jaws comes a ringed, blood-dark lance of a tongue. Slung under the
    # drawn-in loins, a great sac of blood in a net of sinew. Ours: the ears and the jaws, the leper's bell at its throat, the collar and
    # the winding-sheet tied over its rump, which are the seat colour.
    global UV_ANGLE, HIPS, RIG_SKIN, TEX_MOST
    ct_begin(tex=512, body=40000, bruise="5e5a3a", skin="8e8263", skind="46382a", skinl="b3a67e", raw="7e261d", rawd="3e0e0e", sore="5a1210", blood="6a0f0c", bloodd="280506", sac="5c0d10", sacd="260407", sacl="a32a1c", net="b98a62",
             scab="3a2620", scabd="1a0f0d", bone="c4b083", boned="6e5637", bonel="e6d8b2", horn="2c2320", hornd="120d0c", hornl="6e5a48", gold="7a5a28", goldd="33240f", goldl="b8924c", leather="3a2418", leatherd="1a100b", leatherl="5e4028", mud="2e261e")
    UV_ANGLE = 70; TEX_MOST = {"Body": 1280, "Helmet": 896, "Hip": 768, "Chest": 640, "Accent": 640}
    C = CT_C; X, Y, Z = _V((1, 0, 0)), _V((0, 1, 0)), Z3
    # (left fore and right hind a stride ahead)
    J = ct_joints((0.150, -0.33, 0.73), (0.195, -0.27, 0.45), (0.170, -0.415, 0.125), (0.130, 0.50, 0.73), (0.205, 0.40, 0.45), (0.205, 0.66, 0.06), (0, -0.46, 0.84), (0, -0.90, 0.78),
                  right={"lowerarm01": (-0.195, -0.17, 0.46), "wrist": (-0.170, -0.225, 0.125), "lowerleg01": (-0.205, 0.32, 0.46), "foot": (-0.200, 0.48, 0.06)})
    HIPS = _V((0, 0.47, 0.76)); RIG_PTS["hips"] = HIPS.copy(); PAW = {s: J[f"wrist.{s}"].copy() for s in "LR"}
    for s in "LR": RIG_PTS[f"wrist.{s}"] = J[f"lowerarm01.{s}"].lerp(J[f"wrist.{s}"], 0.90)   # (the page's hand is a third of a forearm beyond this: in the paw)

    # ---- the flesh ----
    F = Field()
    F.ball((0, -0.27, 0.70), (0.150, 0.215, 0.205), "chest").ball((0, -0.17, 0.85), (0.100, 0.24, 0.125), "chest", 0.08).ball((0, -0.02, 0.77), (0.115, 0.20, 0.145), "chest", 0.08)            # a deep, narrow chest
    F.line(ct_line([(0, -0.05, 0.89), (0, 0.13, 0.945), (0, 0.32, 0.925), (0, 0.50, 0.82)], 3), [0.092, 0.086, 0.080, 0.076, 0.073, 0.073, 0.076, 0.084, 0.092, 0.098], "pelvis", 0.07)   # drawn-in loins, bowed up
    F.ball((0, 0.53, 0.76), (0.115, 0.135, 0.110), "pelvis", 0.06)
    F.line([(0, -0.36, 0.83), (0, -0.50, 0.845), (0, -0.62, 0.825)], [0.125, 0.092, 0.076], "chest", 0.06)                               # the neck
    for i in range(14): q = _V((0, -0.34 + 0.062 * i, 0)); q.z = F.cast(_V((0, q.y, 0.80)), Z, 0, 0.4).z; F.ball(q + _V((0, 0, -0.006)), (0.022, 0.024, 0.020), "chest" if q.y < 0.08 else "pelvis", 0.014)   # the knobs of its spine
    TR = Field(); TR.parts = list(F.parts); RIBS = []
    for x in (1, -1):
        F.cone((0.035 * x, -0.42, 0.775), (0.050 * x, -0.62, 0.785), 0.040, 0.028, "chest", 0.010).cone((0.052 * x, -0.31, 0.945), (0.105 * x, -0.38, 0.72), 0.046, 0.060, "chest", 0.012)   # cords of the neck, the shoulder blade
        for i in range(7):   # its ribs stand out, from the spine round and back
            y = -0.235 + 0.060 * i; l_ = [TR.cast(_V((0, y + 0.030 * math.sin(a * 1.1), 0.80)), _V((x * math.sin(a), 0, math.cos(a))), 0.000, 0.4) for a in (math.radians(20 + (150 - 9 * i) * k / 6) for k in range(7))]
            F.line(l_, [0.009, 0.0165, 0.0185, 0.0185, 0.0170, 0.0145, 0.008], "chest" if i < 5 else "pelvis", 0.006); RIBS.append(l_)
        F.cone((0.062 * x, 0.40, 0.905), (0.125 * x, 0.51, 0.77), 0.036, 0.050, "pelvis", 0.010).line([(0.050 * x, 0.18, 0.955), (0.070 * x, 0.32, 0.93), (0.074 * x, 0.42, 0.88)], [0.022, 0.030, 0.026], "pelvis", 0.010)                    # the hip bones, the cords of the loins
    tail = ct_line([(0, 0.62, 0.83), (0, 0.76, 0.94), (0.03, 0.90, 0.97), (0.09, 1.02, 0.90), (0.16, 1.09, 0.78)], 4)
    F.line(tail, [0.046 * (1 - i / (len(tail) - 1)) ** 0.8 + 0.009 for i in range(len(tail))], "pelvis", 0.03)
    claws = []; DARK = []   # (where its legs are caked)
    for s, x in (("L", 1), ("R", -1)):
        ua, la, ul, ll = f"upperarm.{s}", f"lowerarm.{s}", f"upperleg.{s}", f"lowerleg.{s}"; sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], PAW[s]
        F.ball(sh + _V((-0.012 * x, 0.0, 0.03)), (0.066, 0.092, 0.115), ua, 0.045).cone(sh + _V((-0.02 * x, 0, -0.02)), el, 0.070, 0.047, ua, 0.040).cone(sh + _V((0, 0.05, -0.02)), el + _V((0, 0.035, 0.03)), 0.052, 0.034, ua, 0.007).ball(el + _V((0, 0.028, 0.004)), (0.043, 0.048, 0.043), la, 0.015)
        F.line([el, el.lerp(wr, 0.35) + _V((0.004 * x, 0.010, 0)), el.lerp(wr, 0.8), wr], [0.046, 0.041, 0.030, 0.040], la, 0.020).line([el + _V((0.014 * x, -0.030, -0.01)), el.lerp(wr, 0.4) + _V((0.016 * x, -0.028, 0)), wr + _V((0.006 * x, -0.020, 0.03))], [0.026, 0.020, 0.011], la, 0.006).line([el + _V((0.0, 0.050, -0.01)), el.lerp(wr, 0.45) + _V((0, 0.040, 0)), wr + _V((0, 0.024, 0.02))], [0.022, 0.016, 0.011], la, 0.006)
        def paw(w0, fw, bone, big):
            fw = fw.normalized(); tr = _V((-fw.y, fw.x, 0)); h = lambda f, t, z: _V((w0.x, w0.y, 0)) + fw * f * big + tr * t * big + Z * z * big
            F.cone(h(0.0, 0, 0.105), h(0.045, 0, 0.050), 0.040 * big, 0.046 * big, bone, 0.02)
            for i in range(4):
                j = i - 1.5; ff = (fw + tr * j * 0.30).normalized(); b = h(0.055 - 0.010 * abs(j), j * 0.034, 0); at = lambda f, z, b=b, ff=ff: b + ff * f * big + Z * z * big
                F.line([at(-0.03, 0.052), at(0.020, 0.052), at(0.060, 0.026)], [0.022 * big, 0.0215 * big, 0.020 * big], bone, 0.008)
                claws.append(([at(0.062, 0.030), at(0.090, 0.036), at(0.116, 0.022), at(0.126, 0.002)], 0.0145 * big, bone))
            DARK.append(_V((w0.x, w0.y, 0.04)))
        paw(wr, _V((0.10 * x, -1, 0)), la, 1.0)
        hip, kn, ft_ = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; hock = _V((ft_.x, ft_.y + 0.075, 0.265))
        F.cone(hip, kn, 0.090, 0.055, ul, 0.03).ball(hip.lerp(kn, 0.34) + _V((0.014 * x, 0.030, 0)), (0.072, 0.112, 0.130), ul, 0.025).cone(hip + _V((0.02 * x, 0.05, -0.02)), kn + _V((0, 0.07, 0.035)), 0.070, 0.036, ul, 0.012).ball(kn + _V((0, -0.014, 0.004)), (0.046, 0.044, 0.050), ll, 0.010).line([hip + _V((0.055 * x, -0.045, 0.0)), hip.lerp(kn, 0.55) + _V((0.045 * x, -0.040, 0)), kn + _V((0.01 * x, -0.03, 0.03))], [0.045, 0.040, 0.022], ul, 0.007)
        F.line([kn, kn.lerp(hock, 0.45) + _V((0, 0.012, 0.004)), hock], [0.050, 0.041, 0.027], ll, 0.020).line([kn + _V((0.012 * x, 0.075, 0.03)), kn.lerp(hock, 0.5) + _V((0.004 * x, 0.030, 0.045)), hock + _V((0, 0.020, 0.030))], [0.024, 0.019, 0.013], ll, 0.007).cone(hock + _V((0, 0.018, 0.014)), hock + _V((0, -0.005, -0.02)), 0.026, 0.030, ll, 0.012)
        F.line([hock, hock.lerp(ft_, 0.6), ft_ + _V((0, 0.0, 0.03))], [0.030, 0.027, 0.034], ll, 0.015); paw(ft_ + _V((0, 0.01, 0)), _V((0.16 * x, -1, 0)), ll, 0.94)
    # holes eaten in the hide: few, big and deep (from where, the way they face, their size)
    HO = Field(); sores = []
    def hole(o, d, r, long=1.35):
        d = _V(d).normalized(); c = F.cast(_V(o), d, 0.0, 0.5); n = F.normal(c); t = (Z - n * Z.dot(n)); t = t.normalized() if t.length > 0.3 else (Y - n * Y.dot(n)).normalized(); u = t.cross(n)
        HO.ball(c - n * r * 0.10, (r * 0.92, r * long, r * 0.62), "chest", 0.001, tilt=(u, t, n)); sores.append((c, r))
    def eaten(o, d, r, long=1.35, by=()):   # one great hole and the small ones round it
        hole(o, d, r, long)
        for a, b, k in by: hole(_V(o) + _V((0, a, b)), d, k, 1.5)
    eaten((0.05, -0.37, 0.79), (0.9, -0.10, 0.45), 0.040, 1.5, ((0.062, 0.030, 0.016), (0.052, -0.046, 0.013), (-0.045, -0.050, 0.014)))      # the left shoulder
    eaten((-0.05, -0.33, 0.70), (-0.95, -0.05, 0.25), 0.036, 1.3, ((-0.040, 0.066, 0.018), (0.050, 0.050, 0.013)))                               # lower on the right
    eaten((0.05, 0.53, 0.70), (0.95, 0.12, 0.10), 0.042, 1.6, ((-0.058, -0.030, 0.017), (0.050, 0.040, 0.014)))                                  # the haunches
    eaten((-0.05, 0.50, 0.66), (-0.95, 0.05, 0.05), 0.034, 1.8, ((0.050, 0.045, 0.018), (-0.048, -0.050, 0.013)))
    eaten((0, -0.545, 0.84), (0.95, 0.0, 0.45), 0.021, 1.2); eaten((0, -0.56, 0.83), (-0.95, 0.0, 0.1), 0.024, 1.4)
    eaten(J["upperarm01.R"].lerp(J["lowerarm01.R"], 0.62), (-1, -0.2, 0.1), 0.024, 1.8); eaten(J["lowerleg01.L"].lerp(_V((0.205, 0.73, 0.265)), 0.42), (1, 0, 0.1), 0.019, 1.8); eaten(J["lowerarm01.L"].lerp(PAW["L"], 0.40), (1, -0.4, 0), 0.018, 2.0)
    def flesh_at(P): d = F.at(P); h = HO.at(P); k = 0.012; e = _np.maximum(k - _np.abs(d + h), 0) / k; return _np.maximum(d, -h) + e * e * k * 0.25
    from mathutils.kdtree import KDTree
    rl = [q for l_ in RIBS for q in ct_line(l_, 6)]; rt = KDTree(len(rl))
    for i, q in enumerate(rl): rt.insert(q, i)
    rt.balance()

    LIMBS = [(J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"]) for s in "LR"] + [(J[f"lowerarm01.{s}"], PAW[s]) for s in "LR"] + [(J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"]) for s in "LR"] + [(J[f"lowerleg01.{s}"], J[f"foot.{s}"]) for s in "LR"] + [(_V((0, -0.55, 0.8)), _V((0, 0.55, 0.8)))]
    def hide(p, n, ao, e):
        a, b = min(LIMBS, key=lambda l: ln_segment(p, *l) - (0.08 if l is LIMBS[-1] else 0)); d = (b - a).normalized(); q = p - a; al = q.dot(d); ac = q - d * al
        s = n.dot(PSX_LIGHT); g = _nz.noise(p * 13) + 0.4 * _nz.noise(p * 40); st = _nz.noise(_V((ac.x * 30, ac.y * 30, ac.z * 30)) + _V((al * 4, 0, 3)))
        hd = float(HO.at(_np.array([[p.x, p.y, p.z]]))[0])
        if hd < 0.0030: return psx_lit(C["bloodd"] if ao < 0.6 or g > 0.0 else C["sore"], n, max(ao, 0.5), metal=g < -0.3, p=p)      # in the hole: wet and dark
        if hd < 0.0085 + 0.003 * g: return psx_lit(C["raw"] if g > -0.35 else C["sore"], n, max(ao, 0.6), p=p)                            # its lip
        low = min((p - q_).length for q_ in DARK); k = low / 0.20 + 0.45 * g
        if k < 0.75: return psx_lit(C["scab"] if s > 0.1 or k > 0.6 else C["scabd"], n, max(ao, 0.5), p=p)                                    # feet black with old blood and mud
        if p.y > 0.66 and p.z > 0.72: t = (p.y - 0.66) / 0.30 + 0.4 * g; 
        else: t = 0
        c = C["skinl"] if s > 0.55 else (C["skin"] if s > -0.10 else C["skin"].lerp(C["skind"], 0.55))
        dr = rt.find(p)[2]; ribs = -0.25 < p.y < 0.19 and p.z < 0.95
        if ribs and 0.0185 < dr < 0.034 and rt.find(p)[0].z > 0.665: c = C["raw"].lerp(C["rawd"], 0.75 if ao < 0.75 or g > 0.2 else 0.25)      # raw between its ribs
        elif -0.66 < p.y < -0.46 and p.z > 0.70 and st > 0.05: c = c.lerp(C["raw"], 0.75)                                                 # the neck: raw cords
        elif ao < 0.55: c = c.lerp(C["rawd"], 0.6)
        elif abs(st) < 0.028 and g > -0.1: c = c.lerp(C["skind"], 0.5)                                                                  # the hide stretched in strings
        elif _nz.noise(p * 6.5 + _V((3, 8, 1))) > 0.12: c = c.lerp(C["bruise"], 0.28)
        elif st < -0.50: c = c.lerp(C["skinl"], 0.5)
        if t > 0.45: c = c.lerp(C["scab"], min(0.9, t))
        if k < 1.35: c = c.lerp(C["scab"], (1.35 - k) * 0.9)
        return psx_lit(c, n, max(ao, 0.6), p=p)
    HIDE = ct_mat(hide); module("Body"); step = 0.0085 if not os.environ.get("FIG_FAST") else 0.012
    ln_mesh(lambda P: _np.maximum(flesh_at(P), 0.001 - P[:, 2]), (-0.42, -0.74, -0.03), (0.42, 1.16, 1.12), step, 17000, HIDE, None, 1)
    def shares(P): return F.bones(P, 0.022)
    RIG_SKIN = (shares, {"Body"})
    for pts, r, bone in claws: ct_horn(pts, r, None, bone, 6, 5, 3)
    # the bristling back: thorns of its own spine, great over the shoulders, small behind
    def thorn(p, d, long, r, bone, back=0.35): d = d.normalized(); ct_horn([p - d * 0.02, p + d * long * 0.55, p + (d + Y * back).normalized() * long], r, None, bone, 6, 4, 2)
    for i in range(8):
        y = -0.385 + 0.078 * i; big = (0.110, 0.145, 0.165, 0.160, 0.145, 0.120, 0.100, 0.080)[i]; p = F.cast(_V((0, y, 0.80)), Z, -0.004, 0.4); thorn(p, _V((0.10 * (-1) ** i, 0.42, 1)), big, 0.021, "chest" if y < 0.10 else "pelvis", 0.45)
    for x in (1, -1):
        for y, a, big in ((-0.33, 0.62, 0.095), (-0.18, 0.60, 0.080), (0.02, 0.62, 0.060)): d = _V((a * x, 0, 0.8)).normalized(); thorn(F.cast(_V((0, y, 0.80)), d, -0.004, 0.4), d + Y * 0.20, big, 0.015, "chest" if y < 0 else "pelvis", 0.25)
        thorn(J[f"lowerarm01.{'L' if x > 0 else 'R'}"] + _V((0, 0.060, 0.012)), _V((0.1 * x, 1, 0.45)), 0.065, 0.016, f"lowerarm.{'L' if x > 0 else 'R'}", 0)
        s = "L" if x > 0 else "R"; f_ = J[f"foot.{s}"]; thorn(_V((f_.x, f_.y + 0.110, 0.285)), _V((0, 0.8, 0.8)), 0.055, 0.015, f"lowerleg.{s}", 0)
    for i in range(3, len(tail) - 2):
        d = (tail[i + 1] - tail[i - 1]).normalized(); u = (Z - d * Z.dot(d)).normalized(); w = d.cross(u); q = (u * 0.8 + w * (0.7 * (-1) ** i)).normalized(); r = 0.046 * (1 - i / (len(tail) - 1)) ** 0.8 + 0.009
        ct_horn([tail[i] + q * r * 0.6, tail[i] + q * (r + 0.025) + d * 0.015, tail[i] + q * (r + 0.042) + d * 0.042], 0.010, None, "pelvis", 5, 3, 2)
    ct_horn([tail[-2], tail[-1], tail[-1] + _V((0.045, 0.02, -0.075)), tail[-1] + _V((0.05, -0.02, -0.14))], 0.017, None, "pelvis", 6, 4, 3)

    # ---- the sac of blood under it, in its net ----
    module("Hip"); S = Field(); c0 = _V((0, 0.150, 0.475))
    S.ball(c0, (0.205, 0.190, 0.245), "pelvis").cone((0, 0.13, 0.66), (0, 0.13, 0.90), 0.110, 0.078, "pelvis", 0.12).ball(c0 + _V((0.06, -0.06, -0.09)), (0.150, 0.140, 0.150), "pelvis", 0.05)
    cords = []
    for i in range(8):   # down from the loins and round under it, crossing: a net grown into it
        a = 2 * math.pi * (i + 0.25) / 8; w = 0.50 * (-1) ** i
        cords.append(ct_line([S.cast(_V((0, 0.145, z)), _V((math.sin(a + w * t), math.cos(a + w * t), up)), 0.001, 0.45) for z, up, t in ((0.80, 0.1, -0.5), (0.68, 0.10, 0.0), (0.58, 0, 0.45), (0.48, -0.1, 0.95), (0.43, -0.70, 1.35), (0.42, -2.0, 1.6))], 4))
    S0 = Field(); S0.parts = list(S.parts)
    for l_ in cords: S.line(l_, [0.017 - 0.010 * k / (len(l_) - 1) for k in range(len(l_))], "pelvis", 0.010)
    pts_ = [a.lerp(b, k / 4) for l_ in cords for a, b in zip(l_, l_[1:]) for k in range(4)]; ct_ = KDTree(len(pts_))
    for i, q in enumerate(pts_): ct_.insert(q, i)
    ct_.balance()
    def sac(p, n, ao, e):   # wet and tight: lit from within low down, curled things dark in it
        s = n.dot(PSX_LIGHT); g = _nz.noise(p * 11) + 0.4 * _nz.noise(p * 33); d_ = ct_.find(p)[2] - 0.004 * (p.z - 0.45)
        if S0.f(p) > 0.0042: return psx_lit(C["net"] if g > -0.3 else C["raw"], n, max(ao, 0.7), p=p)
        if s > 0.84 and g > 0.0: return psx_lit(C["sacl"].lerp(C["bonel"], 0.45), n, 1, p=p)
        c = C["sac"].lerp(C["sacl"], max(0.0, min(1.0, 0.45 - (p.z - 0.40) * 2.0 + 0.5 * g))) if s > -0.45 else C["sac"]
        if _nz.noise(p * 8.5 + _V((2, 5, 1))) > 0.22: c = c.lerp(C["sacd"], 0.75)      # dark things in it
        if d_ < 0.022: c = c.lerp(C["sacd"], 0.55)
        if p.z > 0.66: c = c.lerp(C["raw"], 0.5)
        return psx_lit(c, n, max(ao, 0.62), metal=True, p=p)
    ln_mesh(S.at, (-0.27, -0.12, 0.17), (0.27, 0.40, 0.95), 0.0095, 7000, ct_mat(sac), "pelvis", 1)

    # ---- the head: a blind dog's, its tongue a lance ----
    HX = _V((0, -0.70, 0.815)); hf = _V((0.03, -1, -0.38)).normalized(); hu = _V((0, -0.38, 1)); hu = (hu - hf * hu.dot(hf)).normalized(); hx = hu.cross(hf) * -1; hx = hx if hx.x > 0 else -hx
    hp = lambda a, u, f: HX + hx * a + hu * u + hf * f; ax = (hx, hf, hu)
    module("Helmet"); K = Field()
    K.ball(hp(0, 0.012, -0.010), (0.112, 0.120, 0.092), "head", tilt=ax).line([hp(0, 0.022, 0.05), hp(0, 0.008, 0.15), hp(0, -0.004, 0.232)], [0.070, 0.050, 0.040], "head", 0.03)        # skull and muzzle
    K.line([hp(0, 0.030, 0.10), hp(0, 0.100, 0.0), hp(0, 0.075, -0.10)], [0.018, 0.022, 0.020], "head", 0.02).cone(hp(0, 0.0, -0.06), hp(0, -0.01, -0.17), 0.082, 0.075, "head", 0.04)                 # the crest, the nape
    for x in (1, -1): K.line([hp(0.035 * x, 0.060, 0.085), hp(0.085 * x, 0.062, 0.035), hp(0.108 * x, 0.030, -0.030)], [0.018, 0.024, 0.018], "head", 0.012).line([hp(0.045 * x, -0.018, 0.150), hp(0.092 * x, -0.022, 0.060), hp(0.105 * x, -0.010, -0.02)], [0.018, 0.024, 0.020], "head", 0.012)   # brow and cheek
    W = Field()   # the jaw, hanging wide
    jd = (hf * 0.72 - hu * 0.69).normalized(); jo = hp(0, -0.060, 0.02)
    for x in (1, -1): W.line([hp(0.080 * x, -0.030, 0.005), jo + hx * 0.070 * x + jd * 0.065, jo + hx * 0.034 * x + jd * 0.195], [0.032, 0.026, 0.021], "head", 0.01)
    W.cone(jo + hx * 0.030 + jd * 0.200, jo - hx * 0.030 + jd * 0.200, 0.022, 0.022, "head", 0.015)
    E = Field()
    for x in (1, -1): E.ball(hp(0.072 * x, 0.026, 0.078), (0.026, 0.034, 0.024), "head", 0.005, tilt=ax)       # sunk pits, no eyes
    for x in (1, -1): E.ball(hp(0.018 * x, 0.022, 0.268), (0.009, 0.014, 0.010), "head", 0.004, tilt=ax)
    pits = [hp(0.072 * x, 0.026, 0.078) for x in (1, -1)]
    def head_at(P): d = K.at(P); w = W.at(P); return _np.maximum(_np.minimum(d, w), -E.at(P))
    HC = _V(hp(0, 0, 0))
    def skull(p, n, ao, e):
        q = p - HC; a, u, f = q.dot(hx), q.dot(hu), q.dot(hf); s = n.dot(PSX_LIGHT); g = _nz.noise(p * 16) + 0.4 * _nz.noise(p * 52); pit = min((p - k).length for k in pits)
        if pit < 0.030: return psx_lit(C["bloodd"], n, 1, p=p) if abs(a) > 0.02 else C["bloodd"]
        if pit < 0.037: return psx_lit(C["sore"], n, ao, p=p)
        if 0.045 < abs(a) < 0.080 and u < 0.02 and 0.055 < f < 0.115 and u > -0.05 and _nz.noise(_V((f * 60, a * 60, 2))) > -0.05: return psx_lit(C["blood"], n, ao, p=p)   # what runs from them
        mouth = u < -0.028 - 0.10 * max(0.0, 0.10 - f)
        if mouth and n.dot(hu) < -0.15 and f > 0.0 and K.f(p) < 0.012: return psx_lit(C["blood"], n, max(ao, 0.6), metal=True, p=p)      # the roof of the mouth
        if W.f(p) < 0.006 and n.dot(jd.cross(hx)) * (1 if jd.cross(hx).dot(hu) > 0 else -1) > 0.35: return psx_lit(C["blood"], n, max(ao, 0.6), metal=True, p=p)
        c = C["bone"].lerp(C["bonel"], 0.55 if g > -0.1 else 0.2) if s > 0.45 else (C["skinl"].lerp(C["bone"], 0.6) if s > -0.15 else C["boned"])
        cr = abs(_nz.noise(p * 19 + _V((4, 2, 7)))); wear = max(0.0, 1 - ao) * 0.9 + max(0.0, 0.25 - (u - 0.02) * 4) * 0.5 + 0.35 * max(0.0, g)
        c = c.lerp(C["skind"], min(0.6, wear))                                                                                                  # stained in the hollows, bare along the crest
        if cr < 0.016 and _nz.noise(p * 9 + _V((1, 1, 6))) > 0.12: c = c.lerp(C["skind"], 0.6)                                                       # a few cracks
        if f > 0.215 + 0.02 * g and u > -0.03: c = C["scab"]                                                                                      # a black nose
        elif u < -0.012 + 0.012 * g and f > 0.02 and not mouth: c = c.lerp(C["raw"], 0.7)                                                          # gums
        elif ao < 0.5: c = c.lerp(C["skind"], 0.7)
        if f < -0.10: c = c.lerp(C["raw"], min(0.8, (-0.10 - f) / 0.06 + 0.3 * g + 0.2) if (-0.10 - f) / 0.06 + 0.3 * g + 0.2 > 0 else 0)
        return psx_lit(c, n, max(ao, 0.62), p=p)
    ln_mesh(head_at, (-0.17, -1.02, 0.52), (0.17, -0.50, 1.00), 0.0068, 5200, ct_mat(skull), "head", 1)
    TT_ = ct_mat(lambda p, n, ao, e: psx_lit(C["bonel"] if _nz.noise(p * 50) > -0.3 else C["bone"], n, max(ao, 0.75), p=p)); tooth = lambda pts, r: ct_horn(pts, r, TT_, "head", 5, 2, 2)
    for x in (1, -1):
        for f, a, long in ((0.225, 0.028, 0.072), (0.185, 0.040, 0.034), (0.150, 0.048, 0.040), (0.112, 0.056, 0.036), (0.075, 0.064, 0.030)): b = hp(a * x, -0.022, f); tooth([b, b - hu * long * 0.6 + hf * 0.004, b - hu * long], 0.0115 if long > 0.05 else 0.0095)
        for t, long in ((0.190, 0.062), (0.150, 0.032), (0.112, 0.034), (0.075, 0.028)): b = jo + hx * x * (0.034 + (0.195 - t) * 0.27) + jd * t; k = (hu * 0.8 + hf * 0.55).normalized(); tooth([b, b + k * long * 0.6, b + k * long], 0.0105 if long > 0.05 else 0.009)
    # the tongue: ringed, barbed, drawn out to a black needle
    tg = [hp(0, -0.040, 0.05), hp(0, -0.066, 0.17), hp(0.004, -0.115, 0.285), _V((0.010, -1.045, 0.535)), _V((0.012, -1.080, 0.395)), _V((0.008, -1.070, 0.250)), _V((0.0, -1.030, 0.120))]
    line = ct_line(tg, 14); long = [0.0]
    for a, b in zip(line, line[1:]): long.append(long[-1] + (b - a).length)
    tk = KDTree(len(line))
    for i, q in enumerate(line): tk.insert(q, i)
    tk.balance(); RINGS = 13
    def lance(p, n, ao, e):
        t = long[tk.find(p)[1]] / long[-1]; r = (t * RINGS) % 1; s = n.dot(PSX_LIGHT)
        if t > 0.80: return psx_lit(C["hornl"] if s > 0.6 else C["hornd"], n, 1, metal=True, p=p)
        if r < 0.24: return psx_lit(C["bloodd"], n, 1, p=p)
        return psx_lit(C["sacl"] if s > 0.35 else C["raw"].lerp(C["blood"], 0.4), n, max(ao, 0.7), metal=True, p=p).lerp(C["hornd"], max(0.0, (t - 0.62) / 0.18) * 0.6)
    side = None; rings = []; n_ = RINGS * 5
    for i in range(n_ + 1):
        t = i / n_; k = min(len(line) - 2, max(0, next((j for j, L_ in enumerate(long) if L_ >= t * long[-1]), len(long) - 1) - 1)); u = (t * long[-1] - long[k]) / max(1e-6, long[k + 1] - long[k]); p = line[k].lerp(line[k + 1], u); d = (line[min(k + 2, len(line) - 1)] - line[max(k - 1, 0)]).normalized()
        side = X if side is None else side; side = (side - d * side.dot(d)).normalized(); w = side.cross(d); r = (0.036 * (1 - t) ** 0.75 + 0.0015) * ((0.80, 1.06, 1.12, 1.06, 0.96)[i % 5] if t < 0.80 else 0.92)
        rings.append([p + (side * math.cos(q) + w * math.sin(q)) * r for q in (2 * math.pi * j / 8 for j in range(8))])
    ct_loft(rings, ct_mat(lance), "head", sharp=80, worn=False)
    for i in range(6): t = 0.34 + 0.075 * i; q = line[int(t * (len(line) - 1))]; d = (line[int(t * (len(line) - 1)) + 1] - q).normalized(); o = (X * (-1) ** i - d * d.dot(X) * (-1) ** i).normalized(); r = 0.036 * (1 - t) ** 0.75; ct_horn([q + o * r * 0.6, q + o * (r + 0.020) - d * 0.012, q + o * (r + 0.030) - d * 0.036], 0.0075, None, "head", 5, 3, 2)
    # ears: a hound's, laid out and back, torn
    for x in (1, -1):
        b = hp(0.092 * x, 0.050, -0.055); go = (hx * x * 0.78 - hf * 0.52 + hu * 0.34).normalized(); ac = hf * 0.80 + hx * x * 0.45; ac = (ac - go * ac.dot(go)).normalized(); no = go.cross(ac); no = no if no.dot(hu) > 0 else -no
        L_ = 0.205 if x > 0 else 0.180
        def ear(p, n, ao, e, b=b, go=go, no=no):
            v = (p - b).dot(go) / 0.2; g = _nz.noise(p * 40)
            if e < 0.008: return psx_lit(C["scab"], n, ao, p=p)
            if n.dot(no) > 0: return psx_lit((C["raw"] if g > -0.2 else C["blood"]).lerp(C["scabd"], 0.2 + 0.5 * v), n, max(ao, 0.6), p=p)
            return psx_lit(C["skin"] if g > -0.2 else C["skind"], n, max(ao, 0.6), p=p)
        def leaf(u, v, b=b, go=go, ac=ac, no=no, L_=L_, x=x):
            w = 0.068 * (0.55 + 1.5 * v) * (1 - v) ** 0.55 + 0.004; o = (u - 0.5) * 2; notch = 0.030 * max(0.0, 1 - abs(v - (0.55 if x > 0 else 0.70)) / 0.11) if u > 0.99 else 0
            return b + go * (L_ * v - 0.025) + ac * (o * w - notch) + no * (0.030 * o * o * (1 - v) - 0.055 * v * v)
        ct_sheet(leaf, 6, 9, ct_mat(ear), "head", 0.011, sharp=60)

    # ---- the seat colour: a collar and a torn sheet over the rump; a leper's bell ----
    BF = Field(); BF.parts = [p for p in F.parts if p[2] in ("chest", "pelvis")]; NK = Field(); NK.parts = [p for p in F.parts if p[2] == "chest"]
    module("Accent"); a_, b_ = _V((0, -0.455, 0.835)), _V((0, -0.56, 0.840)); d = (b_ - a_).normalized(); s1 = X; s2 = d.cross(s1)
    if s2.z < 0: s2 = -s2
    def collar(u, v): q = 2 * math.pi * u; dr = s1 * math.sin(q) + s2 * math.cos(q); o = a_ + d * (-0.035 + 0.105 * v); return NK.cast(o, dr, 0.012 + 0.008 * math.sin(math.pi * v) + 0.005 * math.sin(u * 44 + v * 5), 0.35)
    ct_sheet(collar, 26, 4, "accentcloth", "chest", 0.010, sharp=60, inward=tuple(a_ + s2 * -0.0))
    k0 = NK.cast(a_ + d * 0.015, (s1 * 0.95 + s2 * 0.25).normalized(), 0.022, 0.35); ct_block(k0, (0.050, 0.060, 0.055), "accentcloth", "chest", (d, s2, d.cross(s2)), 0.014)   # its knot, two ends hanging
    KF = Field(); KF.parts = NK.parts + [p for p in F.parts if p[2] == "upperarm.L"]
    for j in (0, 1): ct_sheet(lambda u, v, j=j: KF.on(k0 + _V((0.010, -0.012 - 0.050 * v + (0.055 - 0.02 * v) * j, -0.018 - (0.170 - 0.045 * j) * v)) + _V((0.25, 1, 0)).normalized() * (u - 0.5) * (0.040 + 0.030 * v), 0.014 + 0.010 * v + 0.004 * j), 3, 7, "accentcloth", "chest", 0.008, sharp=60, inward=(0, -0.2, 0.75))   # (down its neck, clear of the shoulder that swings behind)
    HB = Field(); HB.parts = [p for p in BF.parts if not (p[0] == "cone" and p[1][2] < 0.0465 and p[1][0][1] > 0.55)] + [p for p in F.parts if p[2] in ("upperleg.L", "upperleg.R")]   # (not its tail)
    def sheet(u, v):   # laid over loins and rump, longer on its left, the edge in rags
        w = 2 * u - 1; y = 0.235 + 0.385 * v + 0.018 * math.sin(u * 23) * v; a = math.radians(w * (104 if w > 0 else 88) + 5 * math.sin(v * 13)); rag = 0.10 * abs(math.sin(u * 31 + 1)) if v > 0.99 else 0
        y -= rag * 0.5; up = 0.016 + 0.010 * (1 + math.sin(u * 50 + v * 4)) * abs(w) ** 0.7; q = HB.cast(_V((0, y, 0.80)), _V((math.sin(a), 0, math.cos(a))), up, 0.45); return q
    ct_sheet(sheet, 34, 12, "accentcloth", "pelvis", 0.009, sharp=60, inward=(0, 0.42, 0.75))
    module("Chest"); ROPE = ct_mat(lambda p, n, ao, e: psx_lit(C["leatherl"] if math.sin((p.x + p.y * 0.6 + p.z) * 260) > -0.2 else C["leatherd"], n, max(ao, 0.7), p=p))
    LO = Field(); LO.parts = [p for p in TR.parts]
    CLO = lambda y, a, up: LO.cast(_V((0, y, 0.80)), _V((math.sin(a), 0, math.cos(a))), up, 0.45)
    ct_bead([CLO(0.275, 2 * math.pi * i / 36, 0.043 if abs(((i + 18) % 36) - 18) < 13 else 0.014) for i in range(36)], 0.0135, ROPE, "pelvis", True, 6)      # a rope round the loins ties it down
    bt = NK.cast(a_, -s2, 0.022, 0.35); bc = bt + _V((0, -0.022, -0.012)); bd = _V((0, -0.10, -1)).normalized(); BRASS = ct_mat(ct_metal("gold"))
    ct_turned(bc, bc + bd, [(-0.004, 0.012), (0.004, 0.030), (0.022, 0.043), (0.060, 0.050), (0.088, 0.060), (0.100, 0.072), (0.104, 0.066), (0.085, 0.045)], BRASS, "chest", 16, sharp=45)
    ct_tube([bc - bd * 0.045, bc - bd * 0.02 + X * 0.018, bc + bd * 0.004], [0.007, 0.007, 0.007], BRASS, "chest", 5, 3); ct_tube([bc - bd * 0.045, bc - bd * 0.02 - X * 0.018, bc + bd * 0.004], [0.007, 0.007, 0.007], BRASS, "chest", 5, 3)
    ct_tube([bc + bd * 0.03, bc + bd * 0.112], [0.010, 0.016], ct_mat(ct_metal("horn")), "chest", 6, 1)
    module("Body")


FIG_CULT["plague-hound"] = plague_hound
RAGDOLL |= set(FIG_CULT)
