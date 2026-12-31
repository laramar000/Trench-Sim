# The Cult's Corpse Guard (class B, 32 mm). Run by make_figures.py in its own names, after figures_court.py (the ct_ shapes) and
# figures_sultanate_lion.py (Field: flesh as one skin round solids that each name their bone, and ln_mesh). In metres, his face toward -y.
#
# On the owner's references, cues only: a big dead man, bare to the waist, his skin pallid and sore; old bronze armour gone green on his legs and one
# arm; a closed helm; a ragged tabard and skirt. Ours: the helm (a riveted dome over a keeled face, lit from within), the great worm that lives
# in his back and looks over his right shoulder, the hole in his side with the ribs across it, the cracked bell at his belt. The seat colour is his
# cowl with the rag of a cape, the tabard and the skirt. His hands are empty: the page arms him (web/src/anim/loadout.ts, weapons_cult.py).
import numpy as _np


def corpse_guard():
    global UV_ANGLE, HIPS, RIG_SKIN, TEX_MOST, ACCENT_LIFT
    ct_begin(tex=512, body=60000, skin="a59aa6", skind="55435c", skinl="ddd3d0", sore="a8324a", sored="5a1026", pus="d8b83c", pusl="fff09a", meat="8c1f24", meatd="34070c", bone="d2c39c", boned="86704a", bonel="f2e8c8",
             verd="38695a", verdd="1c3c35", verdl="5f9d86", bronze="7a4422", bronzed="33220f", gold="a87626", goldd="553812", goldl="d2a247", worm="b08a62", wormd="4a2a22", worml="dcc294", leather="4a2f1f", leatherd="24160e", leatherl="775034",
             iron="4a4c4e", irond="222426", ironl="8c9092", glow="c6f04a", glowl="f6ffc0")
    ACCENT_LIFT = lambda p: 0.78   # (his cloth lies in deep folds: at the table the seat colour has to be seen)
    UV_ANGLE = 70; TEX_MOST = {"Body": 1536, "Helmet": 768, "Chest": 1024, "Pauldrons": 768, "Back": 768, "Robe": 768, "Accent": 1024}
    C = CT_C; X, Y, Z = _V((1, 0, 0)), _V((0, 1, 0)), Z3; sn_, cs, rad_, pi = math.sin, math.cos, math.radians, math.pi
    J = ct_joints((0.345, 0.015, 1.530), (0.520, 0.060, 1.250), (0.555, -0.140, 1.015), (0.150, 0.0, 0.985), (0.235, -0.135, 0.555), (0.255, -0.050, 0.100), (0, -0.050, 1.620), (0, -0.140, 1.985),
                  right={"lowerleg01": (-0.245, -0.050, 0.555), "foot": (-0.275, 0.100, 0.100)})
    HIPS = _V((0, 0.0, 0.985)); RIG_PTS["hips"] = HIPS.copy()

    # ---- the paints: few and bold, for the low-resolution pass ----
    def verd(bright=0.0):   # bronze gone green, rubbed to gold along every edge, rust and brown where it is thin
        def f(p, n, ao, e):
            s = n.dot(PSX_LIGHT); g = _nz.noise(p * 9) + 0.35 * _nz.noise(p * 30)
            if e < 0.0125: return psx_lit(C["gold"] if s > 0.0 else C["goldd"], n, max(ao, 0.8), metal=True, p=p)
            if e < 0.019: return psx_lit(C["bronzed"], n, 1, p=p)
            if ao < 0.40: return psx_lit(C["bronzed"], n, 1, p=p)
            if g > 0.24 + bright: return psx_lit(C["bronze"], n, ao, metal=True, p=p)
            c = C["verdl"] if s > 0.60 or g < -0.42 else (C["verd"] if s > -0.30 else C["verdd"])
            return psx_lit(c, n, max(ao, 0.6), p=p)
        return ct_mat(f)
    VERD = verd()
    def gold_(p, n, ao, e):
        s = n.dot(PSX_LIGHT); g = _nz.noise(p * 26); c = C["goldl"] if s > 0.35 else (C["gold"] if s > -0.3 else C["goldd"])
        return psx_lit(c.lerp(C["verd"], 0.55) if g < -0.40 else c, n, max(ao, 0.6), metal=True, p=p)
    GOLD = ct_mat(gold_)
    OLD = ct_mat(lambda p, n, ao, e: psx_lit(C["gold"] if n.dot(PSX_LIGHT) > 0.25 else C["goldd"], n, max(ao, 0.6), metal=True, p=p))   # the rims: duller than the helm, which is to be seen first
    def strap_(p, n, ao, e): return psx_lit(C["leatherl"] if e < 0.010 else (C["leather"] if _nz.noise(p * 22) < 0.35 else C["leatherd"]), n, max(ao, 0.6), p=p)
    STRAP = ct_mat(strap_)
    IRON = ct_mat(ct_metal("iron")); BONE = ct_mat(lambda p, n, ao, e: psx_lit(C["bonel"] if n.dot(PSX_LIGHT) > 0.3 else (C["bone"] if n.dot(PSX_LIGHT) > -0.4 else C["boned"]), n, max(ao, 0.7), p=p))
    MEAT = ct_mat(lambda p, n, ao, e: psx_lit(C["meat"] if _nz.noise(p * 34) > -0.1 and ao > 0.45 else C["meatd"], n, 1, metal=_nz.noise(p * 40) > 0.3, p=p))

    # ================ the flesh ================
    F = Field(); boils = []; BX, BY, BR_ = 1.27, 1.30, 1.24   # how much broader and deeper his trunk is than a big man's, and its muscles
    W = lambda p: _V((p[0] * BX, p[1] * BY, p[2]))
    class trunk:
        def ball(self, c, rad, bone, *k): F.ball(W(c), (rad[0] * BX, rad[1] * BY, rad[2] * 1.06), bone, *k); return self
        def cone(self, a, b, r0, r1, bone, *k): F.cone(W(a), W(b), r0 * BR_, r1 * BR_, bone, *k); return self
    T_ = trunk()
    T_.ball((0, 0.015, 1.390), (0.255, 0.170, 0.215), "chest").ball((0, -0.012, 1.150), (0.200, 0.156, 0.170), "chest", 0.08).ball((0, 0.010, 1.000), (0.185, 0.145, 0.110), "pelvis", 0.06)
    F.cone((0, 0.02, 1.52), (0, -0.075, 1.72), 0.135, 0.098, "chest", 0.05).cone((0, -0.06, 1.68), (0, -0.10, 1.78), 0.080, 0.075, "head", 0.03)
    for x in (1, -1):
        T_.ball((0.115 * x, -0.105, 1.445), (0.125, 0.072, 0.092), "chest", 0.014)                             # breast
        T_.cone((0.06 * x, 0.06, 1.62), (0.235 * x, 0.04, 1.565), 0.070, 0.078, "chest", 0.04)                   # neck to shoulder
        T_.cone((0.185 * x, 0.075, 1.44), (0.115 * x, 0.075, 1.17), 0.105, 0.060, "chest", 0.02)                 # the back's broad muscle
        T_.cone((0.038 * x, 0.150, 1.50), (0.040 * x, 0.120, 1.05), 0.050, 0.040, "chest", 0.02)               # beside the spine
        for i in range(3): T_.cone((0.196 * x, -0.045 - 0.010 * i, 1.335 - 0.058 * i), (0.105 * x, -0.128 + 0.004 * i, 1.300 - 0.058 * i), 0.026, 0.018, "chest", 0.032)   # ribs
        for i in range(2): T_.ball((0.052 * x, -0.142, 1.288 - 0.064 * i), (0.037, 0.026, 0.027), "chest", 0.010)
    for s in "LR": F.cone(J[f"upperleg01.{s}"].lerp(J[f"lowerleg01.{s}"], 0.22), J[f"upperleg01.{s}"].lerp(J[f"lowerleg01.{s}"], 0.36), 0.124, 0.120, f"upperleg.{s}", 0.05)   # his thighs in their breeches: seen when he lies with the skirt thrown open
    ARM = {}
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"; d = (el - sh).normalized(); e = (wr - el).normalized(); k = 1.36 if x < 0 else 0.92   # (the left lies inside its armour)
        o = _V((x, 0.1, 0.35)); o = (o - d * o.dot(d)).normalized(); f = _V((0, -1, 0)); f = (f - d * f.dot(d) - o * f.dot(o)).normalized(); g = 1.30 if x < 0 else 0.45; ab = lambda t, a=0.0, b=0.0: sh.lerp(el, t) + o * (a * g) + f * (b * g)
        F.cone(ab(-0.05), ab(0.98), 0.088 * k, 0.058 * k, ua, 0.05).ball(ab(0.03, 0.026, 0.022), (0.092 * k, 0.092 * k, 0.105 * k), ua, 0.014).ball(ab(0.05, 0.020, -0.040), (0.080 * k, 0.080 * k, 0.095 * k), ua, 0.012)
        F.line([ab(0.32, -0.004, 0.034), ab(0.62, -0.002, 0.048), ab(0.98, 0, 0.026)], [0.034 * k, 0.058 * k, 0.028 * k], ua, 0.008).line([ab(0.25, 0.012, -0.036), ab(0.58, 0.012, -0.046), ab(0.95, 0, -0.026)], [0.036 * k, 0.055 * k, 0.030 * k], ua, 0.008)
        o2 = _V((x, 0.2, 0.2)); o2 = (o2 - e * o2.dot(e)).normalized(); f2 = e.cross(o2); f2 = f2 if f2.y < 0 else -f2; ac = lambda t, a=0.0, b=0.0: el.lerp(wr, t) + (o2 * a + f2 * b) * k
        F.cone(ac(0), ac(1.02), 0.058 * k, 0.036 * (1.25 if x < 0 else 1.0), la, 0.03).line([ac(-0.02, 0.018, 0.010), ac(0.30, 0.030, 0.012), ac(0.72, 0.012, 0.004)], [0.038 * k, 0.058 * k, 0.034], la, 0.008).line([ac(0.02, -0.014, -0.012), ac(0.32, -0.026, -0.012), ac(0.75, -0.010, 0.0)], [0.036 * k, 0.050 * k, 0.030], la, 0.008)
        ARM[s] = (sh, el, wr, o, f, ab, ac)
    B0 = Field(); B0.parts = list(F.parts); TR = Field(); TR.parts = [p for p in F.parts if p[2] in ("chest", "pelvis")]
    # sores over his right shoulder, arm and breast: a few large ones, some small beside them
    sh, el, wr, o, f, ab, ac = ARM["R"]
    for c, dr, r in ((ab(0.04), (-0.60, -0.50, 0.62), 0.050), (ab(0.34), (-0.95, -0.35, 0.1), 0.038), (ab(0.66), (-0.8, -0.6, 0.1), 0.028), (ac(0.36), (-0.9, 0.0, 0.4), 0.032),
                     (_V((-0.13, 0, 1.44)), (-0.25, -1, 0.28), 0.040), (_V((-0.15, 0, 1.30)), (-0.85, -0.7, 0), 0.028)):
        q = B0.cast(c, _V(dr), -0.35 * r, 0.4); boils.append((q, r)); b_ = B0.bones(_np.array([list(q)])); F.ball(q, (r, r, r), b_[0][int(b_[1][0].argmax())], 0.012)
    WR_ = _V((-0.090, 0.208, 1.305)); wax = _V((-0.33, 0.62, 0.70)).normalized(); wa = wax.cross(X).normalized(); wb = wax.cross(wa)   # where the worm comes out: the flesh swollen and torn round it
    for i in range(9): a_ = 2 * pi * i / 9; F.ball(WR_ + (wa * cs(a_) + wb * sn_(a_)) * 0.112, (0.046 + 0.011 * (i % 2),) * 3, "chest", 0.022)
    HOLE = _V((0.150, -0.195, 1.225)); HR = _V((0.082, 0.108, 0.096))   # what is gone from his left side
    def inside(p): q = p - HOLE; return math.sqrt((q.x / HR.x) ** 2 + (q.y / HR.y) ** 2 + (q.z / HR.z) ** 2)
    def seat(p, n, ao, e):   # his breeches (flat colour: they face the ground until he lies on his back)
        return C["leatherd"] if abs(p.x + 0.006 * _nz.noise(p * 30)) < 0.008 or abs(p.y - 0.05) < 0.007 else C["leather"].lerp(C["leatherl"], 0.8 if _nz.noise(p * 12) > -0.1 else 0.3)
    SEAT = ct_mat(seat)
    def hide(p, n, ao, e):
        s = n.dot(PSX_LIGHT) + 0.10 * _nz.noise(p * 16); h = inside(p)
        if p.z < 0.985 and abs(p.x) < 0.34 and (abs(p.x) < 0.30 or p.z < 0.90): return seat(p, n, ao, e)
        if h < 1.06: return psx_lit(C["meat"] if _nz.noise(p * 30) > 0.0 and h > 0.80 else C["meatd"], n, 1, p=p)
        if h < 1.30: return psx_lit(C["sore"], n, 1, p=p)
        w = (p - WR_).length + 0.018 * _nz.noise(p * 24)
        if w < 0.205: return psx_lit(C["meatd"] if w < 0.108 else (C["meat"] if w < 0.150 or _nz.noise(p * 40) > 0.25 else C["sore"].lerp(C["skind"], 0.3)), n, 1, metal=w < 0.15, p=p)
        q, r = min(boils, key=lambda b: (p - b[0]).length - b[1]); t = (p - q).length / r
        if t < 1.08 and n.dot((p - q).normalized()) > 0.55:
            k = max(0.0, n.dot(_V((-0.25, -0.45, 0.85)).normalized())); return psx_lit(C["pusl"] if k > 0.80 else C["pus"], n, 1, p=p)
        if t < 1.55: return psx_lit(C["sored"] if t < 1.16 else C["sore"].lerp(C["skind"], 0.25), n, 1, p=p)
        c = C["skinl"] if s > 0.42 else (C["skin"] if s > -0.15 else C["skin"].lerp(C["skind"], 0.65))
        if ao < 0.62: c = c.lerp(C["skind"], min(0.9, (0.62 - ao) * 3.2))
        elif _nz.noise(p * 7 + _V((4, 4, 1))) > 0.36: c = c.lerp(C["skind"], 0.38)      # lividity
        return psx_lit(c, n, max(ao, 0.7), p=p)
    HIDE = ct_mat(hide); module("Body"); step = 0.0088 if not os.environ.get("FIG_FAST") else 0.013
    P0, P1 = _np.array(HOLE), _np.array(HR)
    def skin_at(P):
        q = (P - P0) / P1; h = (_np.linalg.norm(q, axis=1) - 1) * 0.066
        return _np.maximum.reduce([F.at(P), -h, 0.985 - P[:, 2] + 0.0 * P[:, 0]]) if False else _np.maximum(F.at(P), -h)
    keep = Field(); keep.parts = [p for p in F.parts if p[2] != "head"]
    ln_mesh(skin_at, (-0.76, -0.40, 0.70), (0.76, 0.42, 1.80), step, 10350, HIDE, None, 1)
    RIG_SKIN = (lambda P: F.bones(P, 0.022), {"Body"})
    ct_fist("R", HIDE, "lowerarm.R", 1.30)
    # the ribs across the hole
    RIB = ct_mat(lambda p, n, ao, e: psx_lit(C["bone"] if n.dot(PSX_LIGHT) > 0.35 and _nz.noise(p * 50) < 0.3 else C["boned"], n, max(ao, 0.6), p=p))
    for i, z in enumerate((1.275, 1.228, 1.180)):
        a = [HOLE + _V((-0.106, -0.006, z - HOLE.z + 0.006)), _V((0.150, -0.226 + 0.010 * i, z)), HOLE + _V((0.094, 0.070, z - HOLE.z + 0.016))]; ct_tube(a, [0.0105, 0.0150, 0.0120], RIB, "chest", 6, 3, flat=1.5)

    # ================ the legs: bronze from hip to toe ================
    def rim(pts, r, bone, m=None, closed=False): ct_bead(pts, r, m or OLD, bone, closed, 5)
    def lame(a, b, t0, t1, r0, r1, bone, front, arc=360, th=0.016, bulge=0.016, keel=0.0, n=20, up=0.0):   # a plate round part of a limb, its lower edge rolled
        d, s, f = ct_frame(a, b, front); A = rad_(arc / 2)
        def P(u, v):
            q = -A + 2 * A * u; r = r0 + (r1 - r0) * v + bulge * sn_(pi * v) + keel * math.exp(-(q / 0.30) ** 2); return a + d * (t0 + (t1 - t0) * v + up * abs(q / A) ** 2 * (1 - v)) + (s * sn_(q) + f * cs(q)) * r
        o_, edge, g = ct_sheet(P, n, 4, VERD, bone, th, inward=tuple(a + d * (t0 + t1) / 2)); rim([p + ((p - (a + d * (p - a).dot(d))).normalized()) * th * 0.6 for p in g[-1]], 0.0140, bone); return g
    for s, x in (("L", 1), ("R", -1)):
        hp, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; ul, ll = f"upperleg.{s}", f"lowerleg.{s}"; T, S = (kn - hp).length, (an - kn).length
        fr = _V((0.30 * x, -1, 0)).normalized(); DK = ct_mat(ct_dark, "ctdark") if "ctdark" not in CT_FN else "ctdark"
        ct_turned(hp - Z * 0.0, kn, [(-0.03, 0.105), (0.10, 0.124), (T - 0.03, 0.088)], STRAP, ul, 12, fr); ct_turned(kn, an, [(-0.02, 0.084), (S, 0.066)], STRAP, ll, 10, fr)
        lame(hp, kn, 0.23, 0.36, 0.146, 0.128, ul, fr, 250, up=0.03); lame(hp, kn, 0.10, 0.25, 0.168, 0.148, ul, fr, 235, up=0.05)
        # the greave: keeled, its calf behind
        ct_turned(kn, an, [(0.045, 0.090), (0.052, 0.126), (0.15, 0.147), (0.26, 0.126), (S - 0.07, 0.092), (S - 0.035, 0.098), (S - 0.030, 0.076)], VERD, ll, 20, fr, beak=0.26, sharp=34)
        d, sd, f_ = ct_frame(kn, an, fr); rim([kn + d * (S - 0.036) + (sd * sn_(q) + f_ * cs(q) * (1 + 0.26 * max(0, cs(q)) ** 5)) * 0.100 for q in (2 * pi * i / 16 for i in range(16))], 0.0145, ll, closed=True)
        # the knee: a domed cop with a wing outward
        kf = (fr + Z * 0.22).normalized(); ku = (Z - kf * kf.z).normalized(); kx = ku.cross(kf); kx = kx if kx.x * x > 0 else -kx; kc = kn + kf * 0.020; bn = f"{ul}+{ll}"
        ct_loft([[kc + kf * h + (kx * sn_(q) * r * 1.04 + ku * cs(q) * r * 1.12) for q in (2 * pi * i / 16 for i in range(16))] for h, r in ((-0.036, 0.114), (0.040, 0.119), (0.082, 0.097), (0.108, 0.055), (0.118, 0.015))], VERD, bn)
        rim([kc + kf * 0.038 + (kx * sn_(q) * 1.04 + ku * cs(q) * 1.12) * 0.123 for q in (2 * pi * i / 18 for i in range(18))], 0.0145, bn, closed=True)
        fan = [kn + kx * 0.118 + kx * (r * sn_(a)) * 0.35 + (ku * cs(a) * 1.0 - kf * (0.55 - 0.45 * sn_(a)) * 0.6) * r for a, r in ((rad_(20 + 28 * i), (0.100, 0.130, 0.112, 0.130, 0.100, 0.088)[i]) for i in range(6))]
        ct_solid([p + kx * h for h in (-0.007, 0.007) for p in fan + [kn + kx * 0.106 - kf * -0.02]], [tuple(range(7)), tuple(range(13, 6, -1))] + [(i, (i + 1) % 7, 7 + (i + 1) % 7, 7 + i) for i in range(7)], VERD, bn, 30)
        ct_studs([(kc + kf * 0.116, kf)], GOLD, bn, 0.020)
        ct_sabaton(an, _V((0.34 * x, -1, 0)), VERD, ll, claw=False, w=0.112, long=0.285, high=0.158)

    # ================ the waist: lames under a broad belt ================
    module("Chest")
    wring = lambda z, up, n=28: [TR.cast(_V((0, 0.005, z)), _V((sn_(q), -cs(q), 0)), up, 0.5) for q in (2 * pi * i / n for i in range(n))]
    for z0, z1, u0, u1 in ((1.060, 1.150, 0.030, 0.015), (0.985, 1.075, 0.042, 0.026)):
        a, m_, b = wring(z1, u1), wring((z0 + z1) / 2, (u0 + u1) / 2 + 0.008), wring(z0, u0)
        for r in (a, m_, b):
            for _ in range(2): r[:] = [(r[i - 1] + 2 * r[i] + r[(i + 1) % 28]) / 4 for i in range(28)]
        for i, p in enumerate(a): p.z += 0.030 * max(0.0, cs(2 * pi * i / 28)) ** 6   # drawn up to a point before
        ct_loft([a, m_, b, [p * 1.0 + _V((-p.x, -p.y, 0)) * 0.10 for p in b]], VERD, "chest:0.5000+pelvis:0.5000" if z1 > 1.1 else "pelvis", caps=(False, False)); rim([p + Z * 0.002 for p in a], 0.0140, "chest:0.5000+pelvis:0.5000" if z1 > 1.1 else "pelvis", closed=True)
    BR = [(0.220, 0.182)]; belt = lambda q, z, up=0.0: _V((sn_(q) * (0.284 + up), 0.004 - cs(q) * (0.238 + up), z))
    ct_loft([[belt(2 * pi * i / 30, z, u) for i in range(30)] for z, u in ((0.930, -0.014), (0.934, 0.010), (0.990, 0.012), (0.994, -0.014))], STRAP, "pelvis", caps=(False, False))
    ct_loft([[_V((sn_(q) * a, 0.004 - cs(q) * b, z)) for q in (2 * pi * i / 18 for i in range(18))] for z, a, b in ((0.950, 0.276, 0.230), (0.905, 0.262, 0.219), (0.865, 0.205, 0.180), (0.838, 0.095, 0.095))], SEAT, "pelvis", caps=(False, True), sharp=70)   # the seat of his breeches, up under the belt: seen when he lies with the skirt thrown open
    bc = belt(0, 0.962, 0.008); ct_turned(bc, bc - Y, [(-0.01, 0.078), (0.012, 0.080), (0.024, 0.071), (0.020, 0.054), (0.040, 0.040), (0.052, 0.012)], GOLD, "pelvis", 16, Z)
    ct_studs([(belt(rad_(a), 0.962, 0.012), _V((sn_(rad_(a)), -cs(rad_(a)), 0))) for a in (-150, -125, -75, -50, -30, 30, 50, 75, 125, 150)], GOLD, "pelvis", 0.0165)
    # the bell, cracked, on his left hip; a flat case behind the right
    bt = belt(rad_(62), 0.935, 0.055); bd = -Z; BF = _V((sn_(rad_(62)), -cs(rad_(62)), 0))
    ct_tube([belt(rad_(62), 0.985, 0.022), bt + BF * 0.012 + Z * 0.018, bt - Z * 0.006], [0.012, 0.012, 0.012], STRAP, "pelvis", 6, 3)
    crack = lambda p, n, ao, e: psx_lit(C["bronzed"], n, 1, p=p) if abs((p - bt).dot(X.cross(BF)) * 0 + (p - bt).dot(Z.cross(BF)) - 0.010 * sn_((p.z - bt.z) * 90)) < 0.0075 and (p - bt).dot(BF) > 0 and p.z < bt.z - 0.045 else gold_(p, n, ao, e)
    ct_turned(bt, bt + bd, [(-0.004, 0.012), (0.004, 0.030), (0.022, 0.040), (0.072, 0.050), (0.100, 0.066), (0.112, 0.070), (0.110, 0.054), (0.070, 0.036)], ct_mat(crack), "pelvis", 16, BF)
    pb = belt(rad_(-128), 0.930, 0.034); pn = _V((sn_(rad_(-128)), -cs(rad_(-128)), 0)); pt = Z.cross(pn); ct_block(pb, (0.120, 0.060, 0.100), STRAP, "pelvis", (pt, pn, Z), 0.012); ct_block(pb + Z * 0.026 + pn * 0.006, (0.128, 0.064, 0.050), STRAP, "pelvis", (pt, pn, Z), 0.012); ct_studs([(pb + pn * 0.040, pn)], GOLD, "pelvis", 0.016)

    # ================ his left arm, in armour ================
    module("Pauldrons"); sh, el, wr, o, f, ab, ac = ARM["L"]; pc = sh + _V((0.016, -0.004, -0.034))
    def cap(ph, th, R): return pc + _V((sn_(ph) * cs(th) * 1.04, sn_(th) * 1.10, cs(ph) * cs(th))) * R
    for p0, p1, R, T0, bone in ((96, 122, 0.170, 60, "upperarm.L"), (66, 101, 0.183, 66, "upperarm.L"), (-30, 72, 0.198, 70, "chest:0.3000+upperarm.L:0.7000")):
        nv = 9 if p0 < 0 else 3; _, edge, g = ct_sheet(lambda u, v: cap(rad_(p0 + (p1 - p0) * v), rad_(T0 * (2 * u - 1)), R + 0.010 * sn_(pi * v) * (nv == 3)), 14, nv, VERD, bone, 0.017, inward=tuple(pc))
        rim([p + (p - pc).normalized() * 0.009 for p in g[-1]], 0.0155, bone)
        if p0 < 0:
            low, top = g[0], [p + _V((-0.030, 0, 0.075 * cs(rad_(90 * (2 * i / 14 - 1))) + 0.004)) for i, p in enumerate(g[0])]   # a guard standing up before the neck
            ct_sheet(lambda u, v: low[int(round(u * 14))].lerp(top[int(round(u * 14))], v), 14, 2, VERD, bone, 0.012, inward=(1, 0, 1.6)); rim(top, 0.0155, bone)
            c = cap(rad_(28), 0, R + 0.014); dr = (c - pc).normalized(); ct_turned(c, c + dr, [(-0.014, 0.060), (0.012, 0.060), (0.024, 0.044), (0.020, 0.032), (0.052, 0.020), (0.070, 0.003)], GOLD, bone, 14, Y)
    ct_turned(sh, el, [(0.13, 0.080), (0.135, 0.106), ((el - sh).length - 0.05, 0.096), ((el - sh).length - 0.045, 0.074)], VERD, "upperarm.L", 16)
    d, sd, f_ = ct_frame(sh, el); oe = (el - (sh + wr) / 2).normalized()
    ct_turned(el - oe * 0.012, el + oe, [(-0.02, 0.104), (0.028, 0.106), (0.066, 0.076), (0.090, 0.034), (0.098, 0.006)], VERD, "upperarm.L+lowerarm.L", 16, d); rim([el + oe * 0.010 + (d * cs(q) + d.cross(oe) * sn_(q)) * 0.110 for q in (2 * pi * i / 16 for i in range(16))], 0.0140, "upperarm.L+lowerarm.L", closed=True)
    L2 = (wr - el).length; ct_turned(el, wr, [(0.050, 0.075), (0.052, 0.104), (0.12, 0.108), (L2 - 0.065, 0.082), (L2 - 0.030, 0.098), (L2 - 0.026, 0.062)], VERD, "lowerarm.L", 16); d, sd, f_ = ct_frame(el, wr)
    for t, r in ((0.056, 0.106), (L2 - 0.031, 0.100)): rim([el + d * t + (sd * sn_(q) + f_ * cs(q)) * r for q in (2 * pi * i / 16 for i in range(16))], 0.0140, "lowerarm.L", closed=True)
    ct_fist("L", IRON, "lowerarm.L", 1.30)
    sh, el, wr, o, f, ab, ac = ARM["R"]; ct_turned(el, wr, [(L2 * 0.70, 0.062), (L2 * 0.72, 0.076), (L2 * 0.95, 0.070), (L2 * 0.97, 0.054)], STRAP, "lowerarm.R", 14)

    # ================ the worm ================
    module("Back"); path = [_V(p) for p in ((-0.040, 0.120, 1.235), (-0.100, 0.255, 1.330), (-0.175, 0.285, 1.500), (-0.235, 0.225, 1.690), (-0.268, 0.090, 1.830), (-0.276, -0.050, 1.862), (-0.272, -0.160, 1.810), (-0.266, -0.215, 1.750))]
    wl = ct_line(path, 8); long = [0.0]
    for a, b in zip(wl, wl[1:]): long.append(long[-1] + (b - a).length)
    from mathutils.kdtree import KDTree
    wt = KDTree(len(wl)); [wt.insert(q, i) for i, q in enumerate(wl)]; wt.balance(); SEG = 0.062
    fine = ct_line(path, 24); fl = [0.0]
    for a, b in zip(fine, fine[1:]): fl.append(fl[-1] + (b - a).length)
    ft = KDTree(len(fine)); [ft.insert(q, i) for i, q in enumerate(fine)]; ft.balance()
    def worm(p, n, ao, e):
        t = (fl[ft.find(p)[1]] / SEG) % 1.0; s = n.dot(PSX_LIGHT)
        g = fl[ft.find(p)[1]] / fl[-1] + 0.05 * _nz.noise(p * 30)
        if t < 0.30 or t > 0.90: return psx_lit(C["wormd"], n, 1, p=p)
        if g < 0.26: return psx_lit(C["meat"] if s > -0.2 else C["meatd"], n, 1, metal=True, p=p)   # raw where it comes out of him
        return psx_lit(C["worml"] if s > 0.50 and t > 0.45 else (C["worm"] if s > -0.35 else C["wormd"]), n, max(ao, 0.7), metal=s > 0.8, p=p)
    WORM = ct_mat(worm); N = len(fine); rings = []; side = None
    for i in range(0, N, 3):
        q = fine[i]; dd = (fine[min(i + 1, N - 1)] - fine[max(i - 1, 0)]).normalized(); side = dd.cross(Z) if side is None else side; side = (side - dd * side.dot(dd)).normalized(); up = side.cross(dd); t = fl[i] / fl[-1]
        r = 0.070 + 0.042 * sn_(min(1, t * 1.5) * pi * 0.62) - 0.010 * max(0, t - 0.75) / 0.25; r *= 0.80 + 0.24 * abs(sn_(pi * fl[i] / SEG)) ** 0.7; rings.append([q + (side * cs(a) + up * sn_(a)) * r for a in (2 * pi * j / 12 for j in range(12))])
    ct_loft(rings, WORM, "chest", sharp=70, worn=False)
    for a0, l_, w0 in ((0.4, 0.17, 0.020), (2.2, 0.23, 0.024), (3.7, 0.15, 0.018), (5.2, 0.21, 0.022)):   # the skin of his back drawn up it in strings
        P_ = []
        for h in range(5):
            i = min(N - 2, int(N * (0.07 + l_ * h / 4))); q = fine[i]; dd = (fine[i + 1] - fine[i - 1]).normalized(); u1 = (X - dd * dd.x).normalized(); u2 = dd.cross(u1); a_ = a0 + 0.25 * h; P_.append(q + (u1 * cs(a_) + u2 * sn_(a_)) * (0.108 - 0.010 * h if h < 2 else 0.090))
        ct_tube(P_, [w0 * (1 - 0.17 * h) for h in range(5)], MEAT, "chest", 6, 3)
    he, hd = fine[-1], (fine[-1] - fine[-4]).normalized(); hd = (hd + _V((0.02, -0.55, 0.20))).normalized(); hs = hd.cross(Z).normalized(); hu_ = hs.cross(hd)
    ct_loft([[he + hd * t + (hs * cs(a) + hu_ * sn_(a)) * r for a in (2 * pi * j / 14 for j in range(14))] for t, r in ((-0.05, 0.070), (0.0, 0.112), (0.034, 0.128), (0.066, 0.116), (0.060, 0.092))], ct_mat(lambda p, n, ao, e: psx_lit(C["sore"] if (p - he).dot(hd) > 0.012 else C["wormd"], n, 1, metal=True, p=p)), "chest", caps=(True, False), sharp=70, worn=False)
    ct_loft([[he + hd * t + (hs * cs(a) + hu_ * sn_(a)) * r for a in (2 * pi * j / 14 for j in range(14))] for t, r in ((0.056, 0.094), (0.005, 0.004))], ct_mat(lambda p, n, ao, e: C["meatd"]), "chest", caps=(False, True), sharp=70, worn=False)
    for j in range(8): a = 2 * pi * (j + 0.5) / 8; u = hs * cs(a) + hu_ * sn_(a); ct_horn([he + hd * 0.040 + u * 0.106, he + hd * 0.098 + u * 0.092, he + hd * 0.116 + u * 0.046], 0.0205, BONE, "chest", 5, 2, 2)

    # ================ the helm ================
    module("Helmet"); hf = _V((0, -0.985, -0.17)).normalized(); hu = _V((0, -0.17, 0.985)).normalized(); hx = X.copy(); HC = _V((0, -0.125, 1.800))
    HP = [(-0.165, 0.104, 0.150, 0.100), (-0.150, 0.110, 0.158, 0.108), (-0.080, 0.121, 0.166, 0.122), (0.0, 0.127, 0.158, 0.130), (0.052, 0.129, 0.150, 0.134), (0.054, 0.129, 0.150, 0.134), (0.100, 0.121, 0.138, 0.128), (0.140, 0.100, 0.112, 0.106), (0.168, 0.066, 0.074, 0.070), (0.182, 0.028, 0.032, 0.030)]
    def at_(u):
        for a, b in zip(HP, HP[1:]):
            if u <= b[0]: t = max(0.0, (u - a[0]) / max(1e-6, b[0] - a[0])); return [a[k] + (b[k] - a[k]) * t for k in (1, 2, 3)]
        return HP[-1][1:]
    def hs_(a, u, off=0.0):   # its outside: a, round from the front
        w, fr_, bk = at_(u); k = 0.020 * math.exp(-(math.atan2(sn_(a), cs(a)) / 0.22) ** 2) * (1 if u < 0.052 else 0.3); r = (fr_ if cs(a) > 0 else bk); return HC + hu * u + hx * (sn_(a) * (w + off)) + hf * (cs(a) * (r + off) + k)
    def helm(p, n, ao, e):
        q = p - HC; u, x_, y_ = q.dot(hu), q.dot(hx), q.dot(hf)
        if y_ > 0.03 and n.dot(hf) > -0.1:
            ax_ = abs(x_)
            if 0.004 < u < 0.040 and 0.016 < ax_ < 0.104:
                m = abs(u - 0.022); return (*C["glowl"], 1.0) if m < 0.009 and 0.030 < ax_ < 0.080 else ((*C["glow"], 1.0) if m < 0.0135 and ax_ < 0.094 else C["ink"])
            for a, b in ((0.040, -0.052), (0.068, -0.052), (0.040, -0.086), (0.068, -0.086), (0.040, -0.120)):
                if math.hypot(ax_ - a, u - b) < 0.0105: return C["ink"]
        s = n.dot(PSX_LIGHT); g = _nz.noise(p * 13) + 0.35 * _nz.noise(p * 38)
        if g < -0.62: return psx_lit(C["verd"], n, ao, p=p)
        c = C["goldl"] if s > 0.42 else (C["gold"] if s > -0.25 else C["goldd"]); return psx_lit(c.lerp(C["bronze"], 0.40) if g > 0.45 else c, n, max(ao, 0.65), metal=True, p=p)
    HELM = ct_mat(helm); n = 30
    ct_loft([[hs_(2 * pi * i / n, r[0]) for i in range(n)] for r in HP], HELM, "head", sharp=50, worn=False)
    band_ = lambda u, a0, a1, w, off, m, k=20: ct_sheet(lambda s, v: hs_(rad_(a0 + (a1 - a0) * s), u + w * (v - 0.5), off), k, 1, m, "head", 0.010, inward=tuple(HC))
    band_(0.062, -180, 180, 0.034, 0.004, VERD, 30)                                                                        # the brow band
    ct_studs([(hs_(rad_(a), 0.062, 0.016), hs_(rad_(a), 0.062, 0.1) - hs_(rad_(a), 0.062)) for a in range(-160, 181, 40)], GOLD, "head", 0.0135)
    rim([hs_(2 * pi * i / n, -0.158, 0.004) for i in range(n)], 0.0130, "head", VERD, True)
    ct_tube([hs_(0, u, 0.004) for u in (0.046, 0.0, -0.06, -0.12, -0.155)], [0.012, 0.016, 0.0165, 0.014, 0.012], VERD, "head", 6, 2)                      # the keel of its face
    cr = [(hs_(0, u, 0.0)) for u in (0.085, 0.120, 0.150, 0.172)] + [HC + hu * 0.184] + [hs_(pi, u, 0.0) for u in (0.172, 0.150, 0.115, 0.080)]                 # a low comb over its crown
    ct_sheet(lambda u, v: cr[int(round(v * 8))] + (cr[int(round(v * 8))] - (HC + hu * 0.03)).normalized() * ((-0.006, 0.034)[int(u)] * (0.35 + 0.65 * sn_(pi * (v * 0.86 + 0.07)))), 1, 8, VERD, "head", 0.016, inward=(1, 0, 1.9))

    # ================ the seat colour ================
    module("Robe")
    def tatter(u, seed, deep):   # how far up a hem is torn
        k = (u * 5.0 + seed) % 1.0; return deep * (abs(2 * k - 1) ** 1.3) * (0.55 + 0.65 * abs(_nz.noise(_V((math.floor(u * 5 + seed) * 2.7, seed, 0)))))
    def tab(u, v):
        w = 2 * u - 1; z = 0.952 - (0.640 - tatter(u, 0.5, 0.15)) * v; half = 0.128 + 0.055 * v; return _V((half * w + 0.018 * sn_(v * 4), -0.246 - 0.060 * sn_(v * pi * 0.55) - 0.028 * sn_(w * 4.6 + v * 2.2) * (0.3 + v), z))
    ct_sheet(tab, 16, 10, "accentcloth", None, 0.012, sharp=70, inward=(0, 0.2, 0.7))
    def skirt(u, v):
        a = rad_(66 + 228 * u); z = 0.955 - (0.700 - tatter(u * 1.8, 0.2, 0.20)) * v; r = 1 + 0.21 * sn_(u * 2 * pi * 4.5 + 0.6) * v ** 0.8; return _V((sn_(a) * (0.288 + 0.125 * v) * r, 0.006 - cs(a) * (0.244 + 0.175 * v) * r, z))
    ct_sheet(skirt, 42, 9, "accentcloth", None, 0.012, sharp=70, inward=(0, 0, 0.6))
    module("Chest"); nk = _V((0, -0.035, 1.600)); d, sd, f_ = ct_frame(nk, nk + _V((0, -0.22, 1)))
    for i_, (z, rx, ry, r_) in enumerate(((-0.040, 0.226, 0.218, 0.040), (0.004, 0.198, 0.200, 0.041), (0.046, 0.160, 0.166, 0.034))):   # the cowl's three rolls, slack and creased: their ends lapped behind, under the cape
        loop = [nk + d * (z - (0.030 + 0.007 * i_) * cs(q) + 0.012 * sn_(3 * q + i_ * 2)) + sd * (rx * sn_(q)) + f_ * (ry * cs(q)) for q in (pi - 0.15 + (2 * pi + 0.3) * i / 26 for i in range(27))]
        ct_tube(loop, [r_ * (1 + 0.24 * sn_(i * 1.7 + i_ * 2)) for i in range(27)], "accentcloth", "chest", 10, 2, flat=1.25, bumps=lambda j, q: 1 + 0.24 * sn_(q * 3 + j * 0.30))
    UP = Field(); UP.parts = [p_ for p_ in F.parts if p_[2] in ("chest", "pelvis")]
    def cape(u, v):
        x_ = 0.012 + 0.318 * u + 0.02 * v; z = 1.590 - (0.560 - tatter(u, 0.3, 0.16)) * v; q = UP.cast(_V((x_ * 0.55, 0, min(z, 1.52))), _V((x_ * 0.45, 0.25, max(0, z - 1.52) * 1.2)), 0.020, 0.5); y = min(max(q.y, 0.262 if v > 0.25 else 0.0), 0.296) if x_ < 0.29 else q.y; return _V((x_, y + 0.040 * sn_(u * 17 + 0.5) * min(1.0, 0.25 + v * 1.4) + 0.045 * v + 0.012, z))
    ct_sheet(cape, 30, 10, "accentcloth", "chest", 0.012, sharp=70, inward=(0.1, -0.1, 1.35))
    module("Body")


FIG_CULT = {**globals().get("FIG_CULT", {}), "corpse-guard": corpse_guard}   # (another file may have made it first)
RAGDOLL.update(FIG_CULT)
