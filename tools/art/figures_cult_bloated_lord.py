# The Cult's Bloated Lord (class D, 50 mm). Run by make_figures.py in its own names, after figures_court.py (the ct_ shapes) and
# figures_sultanate_lion.py (Field: flesh as one skin round solids that each name their bone, and ln_mesh). In metres, his face toward -y;
# x > 0 is his own left.
#
# On the owner's references, cues only: a giant in a robe to the ground, his shoulders swollen to a mountain of sores, a small horned brass helm
# sunk before them, one starved arm in a long bronze sleeve and one bloated, rot running off him. Ours: the helm (a bell with a barred, lit
# face and a stag beetle's jaws for horns), the tabernacle let into his belly, its two doors standing open on the grubs that live in the light
# there, the great comb of open cells on his right shoulder, and the dish hung at his hip that catches what it sheds (he has no servants to
# hold it: the owner). The seat colour is his mantle and cowl, and the stole down his robe. His hands are empty: the page arms him.
import numpy as _np


def bloated_lord():
    global UV_ANGLE, HIPS, RIG_SKIN, TEX_MOST, ACCENT_LIFT
    ct_begin(tex=512, body=60000, skin="565b36", skind="262b1a", skinl="767a4a", sore="5a2a1e", sored="341a18", pus="5e341c", pusl="86602c", pusd="32180c", meat="4a1a14", meatd="220a08",
             verd="3e5646", verdd="22322a", verdl="506c5a", bronze="4c381a", bronzed="1e1408", gold="5e481c", goldd="2a1e0a", goldl="927838", grub="9c8862", grubd="604630", leather="34261a", leatherd="1a120a", leatherl="4e3a28",
             horn="6a5020", hornd="30220c", hornl="a4863e", bone="a89a70", boned="5e4e2c", bonel="bea660", robe="22241c", robed="11120d", robel="323428", glow="b87824", glowl="d8ac54", mud="2e261c")
    ACCENT_LIFT = lambda p: 0.72
    UV_ANGLE = 70; TEX_MOST = {"Body": 2048, "Helmet": 768, "Chest": 1024, "Pauldrons": 640, "Hip": 640, "Robe": 1280, "Accent": 1024}
    C = CT_C; X, Y, Z = _V((1, 0, 0)), _V((0, 1, 0)), Z3; sn_, cs, rad_, pi = math.sin, math.cos, math.radians, math.pi; nz = _nz.noise
    J = ct_joints((0.480, 0.020, 2.000), (0.700, 0.060, 1.545), (0.690, -0.190, 1.130), (0.185, 0.020, 1.180), (0.225, -0.090, 0.640), (0.235, -0.060, 0.100), (0, -0.090, 2.110), (0, -0.260, 2.600),
                  right={"upperarm01": (-0.500, 0.000, 1.980), "lowerarm01": (-0.730, 0.010, 1.500), "wrist": (-0.690, -0.270, 1.090), "foot": (-0.250, 0.050, 0.100), "lowerleg01": (-0.235, -0.030, 0.640)})
    HIPS = _V((0, 0.0, 1.180)); RIG_PTS["hips"] = HIPS.copy()

    # ---- the paints: few and bold, for the low-resolution pass ----
    def verd_(p, n, ao, e):
        s = n.dot(PSX_LIGHT); g = nz(p * 8) + 0.35 * nz(p * 26)
        if e < 0.015: return psx_lit(C["goldl"] if s > 0.3 else (C["gold"] if s > -0.2 else C["goldd"]), n, max(ao, 0.8), metal=True, p=p)
        if e < 0.022 or ao < 0.35: return psx_lit(C["bronzed"], n, 1, p=p)
        c = C["goldl"] if s > 0.35 else (C["gold"] if s > -0.3 else C["goldd"])
        if abs(nz(p * 24 + _V((2, 5, 1)))) < 0.075: c = c.lerp(C["bronzed"], 0.75)   # the chasing: dark scrolls cut into it
        if g < -0.55: c = c.lerp(C["verd"], 0.7)
        return psx_lit(c, n, max(ao, 0.6), metal=True, p=p)
    VERD = ct_mat(verd_)
    def gold_(p, n, ao, e):
        s = n.dot(PSX_LIGHT); g = nz(p * 18); c = C["goldl"] if s > 0.35 else (C["gold"] if s > -0.3 else C["goldd"])
        if abs(nz(p * 26 + _V((7, 1, 3)))) < 0.07: c = c.lerp(C["bronzed"], 0.6)
        return psx_lit(c.lerp(C["verd"], 0.6) if g < -0.55 else c, n, max(ao, 0.6), metal=True, p=p)
    GOLD = ct_mat(gold_)
    STRAP = ct_mat(lambda p, n, ao, e: psx_lit(C["leatherl"] if e < 0.012 else (C["leather"] if nz(p * 18) < 0.35 else C["leatherd"]), n, max(ao, 0.6), p=p))
    def pus_(p, n, ao, e):
        s = n.dot(PSX_LIGHT); return psx_lit(C["pusl"] if s > 0.72 else (C["pus"] if s > -0.20 else C["pusd"]), n, 1, p=p)
    PUS = ct_mat(pus_)
    heads = []   # (each grub's head end, set where they are laid)
    def grub_(p, n, ao, e):
        c = C["grub"] if n.dot(PSX_LIGHT) > -0.1 else C["grubd"]; d = min(((p - h).length for h in heads), default=1.0)
        if d < 0.040: c = C["hornd"].lerp(C["grubd"], 0.25)
        elif (d / 0.034) % 1.0 < 0.30: c = c.lerp(C["meat"], 0.55)   # the rings between its segments
        return psx_lit(c, n, max(ao, 0.7), p=p)
    GRUB = ct_mat(grub_)

    # ================ the flesh ================
    F = Field(); b = F.ball
    b((0, -0.105, 1.480), (0.465, 0.420, 0.345), "chest").ball((0, 0.030, 1.870), (0.430, 0.290, 0.300), "chest", 0.10).ball((0, 0.170, 2.030), (0.360, 0.220, 0.210), "chest", 0.10)      # belly, chest, the hump
    b((0, -0.010, 1.200), (0.325, 0.265, 0.160), "pelvis", 0.06).cone((0, 0.00, 2.120), (0, -0.150, 2.330), 0.155, 0.115, "chest", 0.06).cone((0, -0.130, 2.290), (0, -0.190, 2.400), 0.100, 0.090, "head", 0.03)
    for x in (1, -1):
        b((0.215 * x, -0.190, 1.890), (0.215, 0.105, 0.120), "chest", 0.050)                                              # his breasts, slack over the belly
        b((0.385 * x, 0.060, 1.650), (0.140, 0.220, 0.140), "chest", 0.030).ball((0.385 * x, 0.040, 1.395), (0.130, 0.230, 0.125), "chest", 0.020)    # rolls at his flanks
        b((0.170 * x, 0.235, 1.720), (0.170, 0.110, 0.180), "chest", 0.020)
        s = "L" if x > 0 else "R"; hp, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]
        F.cone(hp, kn, 0.150, 0.105, f"upperleg.{s}", 0.05).cone(kn, an, 0.110, 0.085, f"lowerleg.{s}", 0.05).ball(an + _V((0.02 * x, -0.130, -0.030)), (0.105, 0.200, 0.075), f"lowerleg.{s}", 0.05)
        for i in range(4): b(an + _V((x * (-0.055 + 0.052 * i), -0.330 + 0.018 * i, -0.055)), (0.032, 0.050, 0.038), f"lowerleg.{s}", 0.014)
    b((0.020, -0.110, 1.265), (0.370, 0.320, 0.105), "chest", 0.020)                                                           # the last fold, over his girdle
    # the left arm: bloated, knotted, heavier the lower it goes
    sh, el, wr = J["upperarm01.L"], J["lowerarm01.L"], J["wrist.L"]; ua, la = "upperarm.L", "lowerarm.L"
    F.cone(sh, el, 0.150, 0.115, ua, 0.06).ball(sh + _V((0.030, 0, 0.030)), (0.190, 0.200, 0.195), ua, 0.030).ball(sh.lerp(el, 0.55) + _V((0.045, 0.01, 0)), (0.135, 0.145, 0.150), ua, 0.022)
    F.cone(el, wr, 0.115, 0.115, la, 0.04)
    for t, o, r in ((0.10, (0.055, 0.050, 0.0), 0.120), (0.36, (0.050, -0.030, 0.045), 0.125), (0.52, (-0.040, 0.040, -0.03), 0.120), (0.72, (0.045, 0.030, 0.0), 0.122), (0.92, (0.0, -0.020, 0.030), 0.112)): b(el.lerp(wr, t) + _V(o), (r, r, r), la, 0.016)
    # the right: starved, above its sleeve of bronze
    shr, elr, wrr = J["upperarm01.R"], J["lowerarm01.R"], J["wrist.R"]
    F.cone(shr, elr, 0.085, 0.062, "upperarm.R", 0.05).line([shr.lerp(elr, 0.3) + _V((0, -0.04, 0)), shr.lerp(elr, 0.62) + _V((0, -0.052, 0)), elr + _V((0, -0.02, 0))], [0.035, 0.052, 0.03], "upperarm.R", 0.012).cone(elr, wrr, 0.068, 0.050, "lowerarm.R", 0.03)
    # the comb on the right shoulder: lobes run together, up past his head
    for c, r in (((-0.600, 0.090, 2.120), (0.330, 0.310, 0.330)), ((-0.390, 0.200, 2.330), (0.230, 0.220, 0.210)), ((-0.780, 0.180, 2.260), (0.210, 0.210, 0.210)), ((-0.800, -0.050, 2.010), (0.200, 0.220, 0.230)), ((-0.520, -0.150, 2.200), (0.215, 0.180, 0.200)),
                 ((-0.700, 0.300, 2.010), (0.230, 0.180, 0.230)), ((-0.420, 0.300, 2.060), (0.220, 0.170, 0.230))): b(c, r, "chest", 0.024)
    B0 = Field(); B0.parts = list(F.parts)
    MC = _V((-0.600, 0.090, 2.120)); cells = []; boils = []
    def cell(c, d, r):   # an open cell: its lip swollen, a pit in it, rot standing in the pit
        q = B0.cast(_V(c), _V(d), 0, 0.9); nn = B0.normal(q); bn = B0.bones(_np.array([list(q)])); bn = bn[0][int(bn[1][0].argmax())]; F.ball(q - nn * 0.25 * r, (1.30 * r,) * 3, bn, 0.022); cells.append((q + nn * 0.62 * r, nn, r))
    for d, r in (((-0.30, -0.45, 0.95), 0.070), ((-0.85, -0.30, 0.55), 0.104), ((0.25, 0.20, 1.0), 0.078), ((-0.55, 0.55, 0.85), 0.122), ((-1.0, 0.45, 0.10), 0.066), ((-0.45, -1.0, 0.25), 0.092), ((0.05, 1.0, 0.20), 0.108), ((-0.60, 1.0, -0.25), 0.062), ((-1.0, -0.25, -0.20), 0.052), ((0.42, -0.30, 1.0), 0.052)): cell(MC, d, r)
    for c, d, r in ((sh, (0.8, -0.35, 0.75), 0.062), (sh, (0.9, 0.6, 0.2), 0.052), (el.lerp(wr, 0.35), (1, -0.35, 0.5), 0.056), (el.lerp(wr, 0.75), (0.8, 0.7, 0.2), 0.050), (_V((0.12, 0, 1.55)), (1, -0.55, 0.0), 0.058), (_V((-0.10, 0, 1.52)), (-0.7, -0.75, -0.15), 0.050), (_V((0.12, 0, 1.75)), (0.35, 1, 0.0), 0.062), (_V((-0.1, 0, 1.55)), (-0.35, 1, -0.05), 0.052)): cell(c, d, r)
    for c, d, r in ((MC, (-0.62, -0.05, 1.0), 0.046), (MC, (-0.1, 0.62, 1.0), 0.044), (MC, (-0.75, -0.75, 0.35), 0.040), (MC, (-1, 0.12, 0.42), 0.046), (MC, (0.0, -0.75, 0.75), 0.042), (sh, (0.3, -0.7, 0.75), 0.042), (sh, (0.5, 0.35, 1), 0.044), (el, (1, 0.1, 0.1), 0.046), (el.lerp(wr, 0.55), (0.9, -0.7, 0.1), 0.040), (_V((0.10, 0, 1.90)), (0.35, -1, 0.35), 0.042), (_V((-0.05, 0, 1.45)), (-1, -0.45, 0.2), 0.044), (_V((0.1, 0, 1.40)), (0.55, -1, -0.1), 0.040)):
        q = B0.cast(_V(c), _V(d), -0.25 * r, 0.9); bn = B0.bones(_np.array([list(q)])); F.ball(q, (r, r, r), bn[0][int(bn[1][0].argmax())], 0.012); boils.append((q, r))
    # the tabernacle: an arched hole in his belly
    TB, TW, TH = _V((0, 0, 1.470)), 0.150, 0.170   # its middle, half its width, how high its sides stand above that (the arch is on top)
    def arch(x, z): return _np.where(z > TB.z + 0.03, _np.hypot(x, (z - TB.z - 0.03) * 0.92) - TW, _np.maximum(_np.abs(x) - TW, TB.z - TH - z))
    CP = _np.array([list(c) for c, _, _ in cells]); CR = _np.array([r for _, _, r in cells])
    def skin_at(P):
        d = F.at(P)
        for c, r in zip(CP, CR): e = -(_np.linalg.norm(P - c, axis=1) - r); k = 0.018; h = _np.maximum(k - _np.abs(d - e), 0) / k; d = _np.maximum(d, e) + h * h * k * 0.25
        return _np.maximum(d, -_np.maximum(arch(P[:, 0], P[:, 2]), P[:, 1] + 0.290))
    def hide(p, n, ao, e):
        s = n.dot(PSX_LIGHT) + 0.10 * nz(p * 14)
        if p.y < -0.20 and float(arch(_np.array([p.x]), _np.array([p.z]))[0]) < 0.004:   # in the tabernacle: light
            if p.y > -0.312: return (*(C["glowl"] if nz(p * 16) > 0.05 else C["glow"]), 1.0)
            return psx_lit(C["meatd"] if p.y < -0.40 else C["pusd"], n, 1, p=p)
        for (c, cn, r) in cells:
            t = (p - c).length / r
            if t < 1.04:
                q = (p - c).dot(cn) / r   # (-1 at the bottom of the pit)
                if q < -0.66: g_ = nz(p * 15 + _V((3, 3, 0))); return psx_lit(C["pusl"] if g_ > 0.45 else (C["pus"] if g_ > -0.05 else C["pus"].lerp(C["pusd"], 0.55)), n, 1, p=p)
                if q < -0.50: return psx_lit(C["pusd"], n, 1, p=p)
                return psx_lit(C["meat"] if q > -0.28 else C["meatd"], n, 1, p=p)
            if t < 1.30: return psx_lit(C["sore"], n, 1, p=p)
            if t < 1.48 + 0.2 * nz(p * 20): return psx_lit(C["skin"].lerp(C["sore"], 0.45), n, max(ao, 0.7), p=p)
        for q, r in boils:
            t = (p - q).length / r
            if t < 1.08 and n.dot((p - q).normalized()) > 0.6: return psx_lit(C["pusl"] if n.dot(_V((-0.25, -0.45, 0.85)).normalized()) > 0.75 else C["pus"], n, 1, p=p)
            if t < 1.6: return psx_lit(C["sore"].lerp(C["skin"], 0.2), n, 1, p=p)
        c = C["skin"].lerp(C["skinl"], 0.8 * sstep((s - 0.15) * 1.8)).lerp(C["skind"], 0.65 * sstep((0.05 - s) * 1.6))
        fist = p.x > 0.5 and p.z < 1.25
        if fist: ao = max(ao, 0.75)
        if ao < 0.62: c = c.lerp(C["sored"].lerp(C["skind"], 0.4), min(0.9, (0.62 - ao) * 3.0))
        else:
            m_ = nz(p * 3.0 + _V((4, 4, 1))) + 0.15 * nz(p * 19); c = c.lerp(C["sored"], 0.30 * sstep((m_ - 0.05) * 2.2)).lerp(C["skinl"], 0.25 * sstep((-m_ - 0.1) * 2.5))   # soft bruises: hard-edged ones read as camouflage
        w = el.lerp(wr, 0.55); low = (p - w).length
        if ao >= 0.62: c = c.lerp(C["skind"], 0.45 * sstep((nz(p * 8.5 + _V((9, 2, 6))) - 0.12) * 3.0))
        if p.x > 0.5 and p.z < 1.45: c = c.lerp(C["sored"], min(0.18, (1.45 - p.z) * 0.6))   # the swollen arm darkens a little to its hand
        if p.z < 0.3: c = c.lerp(C["mud"], 0.45)
        return psx_lit(c, n, max(ao, 0.7), p=p)
    HIDE = ct_mat(hide); module("Body"); step = 0.0125 if not os.environ.get("FIG_FAST") else 0.018
    ln_mesh(skin_at, (-1.10, -0.56, 0.0), (0.98, 0.62, 2.64), step, 17000, HIDE, None, 1)
    RIG_SKIN = (lambda P: F.bones(P, 0.024), {"Body"})
    ct_fist("L", HIDE, "lowerarm.L", 2.0, claws=ct_mat(ct_bone("horn")), seg=7); ct_fist("R", HIDE, "lowerarm.R", 1.45)

    # ================ the tabernacle's frame, doors and grubs ================
    module("Chest"); face = lambda x, z, up=0.0: F.cast(_V((x, 0.0, z)), -Y, up, 0.7)
    def out(k, w): return [(-w, TB.z - TH - (w - TW))] + [(-w, TB.z - TH * 0.4)] + [(w * cs(a), TB.z + 0.03 + w * 1.087 * sn_(a)) for a in (pi - pi * i / 10 for i in range(11))] + [(w, TB.z - TH * 0.4), (w, TB.z - TH - (w - TW))]
    fr = [out(0, w) for w in (TW - 0.004, TW + 0.052)]; yf = [min(face(x, z).y for x, z in ((fr[1][i][0], fr[1][i][1]), fr[0][i])) - 0.012 for i in range(len(fr[0]))]
    inner = [_V((x, yf[i], z)) for i, (x, z) in enumerate(fr[0])]; outer = [_V((x, yf[i] + 0.02, z)) for i, (x, z) in enumerate(fr[1])]; N = len(inner)
    ct_loft([[inner[i] + Y * 0.10, inner[i] - Y * 0.012, outer[i] - Y * 0.006, outer[i] + Y * 0.07] for i in range(N)], GOLD, "chest", sharp=40)
    ct_tube([outer[-1] + _V((0.035, -0.010, 0.012)), _V((0, min(yf) - 0.030, TB.z - TH - 0.026)), outer[0] + _V((-0.035, -0.010, 0.012))], [0.034, 0.036, 0.034], GOLD, "chest", 8, 4)   # the sill
    ct_horn([_V((0, yf[N // 2] - 0.004, fr[1][N // 2][1] - 0.01)), _V((0, yf[N // 2] - 0.02, fr[1][N // 2][1] + 0.05)), _V((0, yf[N // 2] - 0.02, fr[1][N // 2][1] + 0.115))], 0.030, GOLD, "chest", 6, 1, 2)
    for x in (1, -1):   # the doors, swung wide: ribbed bronze, their hinges on the frame
        hy = min(yf[1], yf[-2]) - 0.006; dv = _V((0.64 * x, -0.77, 0)).normalized(); w_ = TW * 0.98
        def door(u, v, x=x):
            a = w_ * u; hgt = TB.z + 0.03 + math.sqrt(max(0.0, TW ** 2 - (TW - a) ** 2)) * 1.05 if u < 1 else TB.z + 0.03 + TW * 1.05
            z = TB.z - TH + 0.006 + (hgt - (TB.z - TH + 0.006)) * v; return _V((x * (TW + 0.012), hy, z)) + dv * a
        ct_sheet(door, 6, 7, VERD, "chest", 0.018, inward=(-x * 1.0, -1.6, 1.47)); nrm = dv.cross(Z) * x
        for z in (-0.105, 0.045): ct_turned(_V((x * (TW + 0.012), hy, TB.z + z)), _V((x * (TW + 0.012), hy, TB.z + z + 0.05)), [(0, 0.018), (0.05, 0.018)], GOLD, "chest", 8)
        for z in (-0.09, 0.05):
            c = _V((x * (TW + 0.012), hy, TB.z + z)) + dv * w_ * 0.55
            for k in (1, -1): ct_studs([(c + dv.cross(Z) * k * 0.012, dv.cross(Z) * k)], GOLD, "chest", 0.026)
    for pts, r in ((((-0.115, 0.02), (-0.05, -0.02), (0.02, -0.075), (0.085, -0.095)), 0.040), (((0.100, 0.075), (0.055, 0.03), (0.055, -0.03), (0.115, -0.05)), 0.036), (((-0.06, 0.145), (0.0, 0.115), (0.045, 0.145)), 0.031), (((-0.120, -0.115), (-0.05, -0.128), (0.02, -0.140)), 0.036)):   # the grubs
        L = len(pts); heads.append(_V((pts[0][0], -0.360, TB.z + pts[0][1]))); ct_tube([_V((x, -0.360 - 0.03 * sn_(pi * i / (L - 1)), TB.z + z)) for i, (x, z) in enumerate(pts)], [r * (0.55 + 0.5 * sn_(pi * (i + 0.6) / L)) for i in range(L)], GRUB, "chest", 8, 5, bumps=lambda j, q: 0.90 + 0.14 * (j % 2))
    # what runs over the sill and down his belly, and off the comb
    for x, z1, r in ((-0.075, 1.150, 0.020), (0.020, 1.070, 0.024), (0.085, 1.185, 0.017)):
        yy = min(yf) - 0.050; ct_tube([_V((x, yy + 0.03, TB.z - TH + 0.012)), _V((x, yy - 0.014, TB.z - TH - 0.03)), _V((x, yy - 0.006, (TB.z - TH + z1) / 2)), _V((x, yy + 0.002, z1 + 0.03)), _V((x, yy + 0.002, z1))], [r * 0.9, r, r * 0.65, r * 1.05, r * 0.3], PUS, "chest", 7, 3)
    drip = Field(); drip.parts = [p for p in F.parts if p[2] == "chest"]
    for x, y, L_, r in ((-0.870, 0.050, 0.26, 0.030), (-0.760, 0.330, 0.34, 0.034), (-0.620, 0.290, 0.62, 0.042), (-0.900, -0.120, 0.18, 0.024), (-0.540, 0.360, 0.22, 0.026)):
        q = drip.cast(_V((x, y, 2.05)), -Z, -0.030, 0.6); ct_tube([q + Z * 0.02, q - Z * L_ * 0.15, q - Z * L_ * 0.55, q - Z * L_ * 0.88, q - Z * L_], [r * 1.7, r, r * 0.55, r * 0.95, r * 0.25], PUS, "chest", 7, 4)

    # ================ the helm: a bell with a barred face, a stag beetle's jaws for horns ================
    module("Helmet"); hf = _V((0, -0.97, -0.24)).normalized(); hu = _V((0, -0.24, 0.97)).normalized(); hx = X.copy(); HC = _V((0, -0.215, 2.400))
    HP = [(-0.205, 0.178, 0.196, 0.176), (-0.190, 0.186, 0.204, 0.184), (-0.165, 0.170, 0.190, 0.168), (-0.080, 0.148, 0.176, 0.146), (0.020, 0.146, 0.172, 0.146), (0.070, 0.143, 0.164, 0.144), (0.125, 0.126, 0.140, 0.128), (0.165, 0.094, 0.104, 0.096), (0.190, 0.052, 0.058, 0.054), (0.200, 0.020, 0.022, 0.020)]
    def at_(u):
        for a, b_ in zip(HP, HP[1:]):
            if u <= b_[0]: t = max(0.0, (u - a[0]) / max(1e-6, b_[0] - a[0])); return [a[k] + (b_[k] - a[k]) * t for k in (1, 2, 3)]
        return HP[-1][1:]
    def hs_(a, u, off=0.0): w, f_, bk = at_(u); r = f_ if cs(a) > 0 else bk; return HC + hu * u + hx * (sn_(a) * (w + off)) + hf * (cs(a) * (r + off))
    def helm(p, n, ao, e):
        q = p - HC; u, x_, y_ = q.dot(hu), q.dot(hx), q.dot(hf)
        if y_ > 0.04 and -0.118 < u < 0.040 + 0.030 * cs(x_ * 16) and abs(x_) < 0.100:   # five slots, lit from within
            t = abs((x_ / 0.040) - round(x_ / 0.040)) * 0.040
            return ((*(C["glowl"] if t < 0.0075 else C["glow"]), 1.0) if u > -0.095 + 0.02 * abs(round(x_ / 0.040)) else C["meatd"]) if t < 0.0125 else psx_lit(C["goldd"], n, 1, metal=True, p=p)
        s = n.dot(PSX_LIGHT); g = nz(p * 11) + 0.35 * nz(p * 32)
        if g < -0.50: return psx_lit(C["verd"], n, ao, p=p)
        c = C["goldl"] if s > 0.30 else (C["gold"] if s > -0.3 else C["goldd"]); return psx_lit(c.lerp(C["bronze"], 0.40) if g > 0.48 else c, n, max(ao, 0.7), metal=True, p=p)
    HELM = ct_mat(helm); n = 32
    ct_loft([[hs_(2 * pi * i / n, r[0]) for i in range(n)] for r in HP], HELM, "head", sharp=50, worn=False)
    for u, r_ in ((-0.196, 0.018), (0.082, 0.017)): ct_bead([hs_(2 * pi * i / n, u, 0.004) for i in range(n)], r_, VERD, "head", True, 6)
    for a in (rad_(-39), rad_(39)): ct_tube([hs_(a, u, 0.004) for u in (0.075, 0.02, -0.06, -0.14, -0.19)], [0.014] * 5, VERD, "head", 6, 2)
    ct_turned(HC + hu * 0.19, HC + hu, [(0, 0.030), (0.03, 0.022), (0.05, 0.034), (0.075, 0.024), (0.085, 0.006)], VERD, "head", 10)
    for x in (1, -1):   # the jaws: out from the temples, up, and forward to meet before him; three teeth within
        jp = [HC + hx * (x * a) + hu * c + hf * d for a, c, d in ((0.105, 0.075, 0.0), (0.225, 0.120, -0.010), (0.330, 0.230, 0.020), (0.345, 0.365, 0.090), (0.250, 0.475, 0.170), (0.125, 0.530, 0.225))]
        hn = ct_mat(lambda p, nn, ao, e, x=x: psx_lit(C["hornl"].lerp(C["bonel"], 0.4) if nn.dot(PSX_LIGHT) > 0.15 else (C["hornl"] if nn.dot(PSX_LIGHT) > -0.4 else C["horn"]), nn, 1, metal=True, p=p) if (p - HC).dot(hu) > 0.235 + 0.02 * nz(p * 20) else psx_lit(C["horn"] if nn.dot(PSX_LIGHT) > -0.1 else C["hornd"], nn, 1, metal=True, p=p))
        ct_tube(jp, [0.052, 0.050, 0.046, 0.040, 0.030, 0.006], hn, "head", 9, 5, flat=0.8); ct_turned(jp[0], jp[1], [(-0.01, 0.074), (0.035, 0.070), (0.050, 0.055)], GOLD, "head", 12)
        jl = ct_line(jp, 8)
        for i, L_ in ((18, 0.120), (24, 0.150), (30, 0.095)): q = jl[i]; to = (HC + hu * (0.30 + 0.004 * i) + hf * 0.12 - q); to = (to - (jl[i + 1] - jl[i]).normalized() * to.dot((jl[i + 1] - jl[i]).normalized())).normalized(); ct_horn([q, q + to * L_ * 0.6 + hu * 0.012, q + to * L_ + hu * 0.035], 0.034, hn, "head", 6, 1, 2)

    # ================ the bronze sleeve of his starved arm ================
    module("Pauldrons"); L = (wrr - elr).length; d, sd, f_ = ct_frame(elr, wrr)
    prof = [(0.015, 0.070), (0.012, 0.106)]
    for i in range(4): t0 = 0.012 + (L - 0.05) * i / 4; t1 = 0.012 + (L - 0.05) * (i + 1) / 4; prof += [(t0 + 0.012, 0.116 + 0.004 * i), (t1 - 0.004, 0.103 + 0.006 * i), (t1, 0.106 + 0.006 * i)]
    prof += [(L - 0.006, 0.156), (L + 0.004, 0.160), (L + 0.004, 0.144), (L - 0.05, 0.088)]
    ct_turned(elr, wrr, prof, VERD, "lowerarm.R", 18)
    for t, r in ((0.018, 0.113), (L, 0.158)): ct_bead([elr + d * t + (sd * sn_(q) + f_ * cs(q)) * r for q in (2 * pi * i / 18 for i in range(18))], 0.0150, GOLD, "lowerarm.R", True)

    # ================ the girdle, its chains and the dish ================
    module("Hip"); G = Field(); G.parts = [p for p in F.parts if p[2] in ("chest", "pelvis")]
    def gird(q, z, up=0.0): return _V((sn_(q) * (0.352 + up), -0.018 - cs(q) * (0.292 + up), z + 0.018 * cs(q)))
    ct_loft([[gird(2 * pi * i / 34, z, u) for i in range(34)] for z, u in ((1.120, -0.03), (1.116, 0.020), (1.150, 0.030), (1.200, 0.026), (1.204, -0.03))], VERD, "pelvis", caps=(False, False))
    for z in (1.118, 1.202): ct_bead([gird(2 * pi * i / 34, z, 0.024) for i in range(34)], 0.0150, GOLD, "pelvis")
    ct_studs([(gird(rad_(a), 1.160, 0.032), _V((sn_(rad_(a)), -cs(rad_(a)), 0))) for a in range(35, 330, 24)], GOLD, "pelvis", 0.024)
    CH = ct_mat(ct_metal("gold"))
    for a0, a1, sag in ((28, 82, 0.13), (82, 150, 0.16), (-28, -88, 0.14)):
        ct_chain([gird(rad_(a0 + (a1 - a0) * t), 1.110 - sag * 4 * t * (1 - t), 0.050 + 0.045 * sn_(pi * t)) for t in (0, 0.2, 0.4, 0.6, 0.8, 1)], 0.0165, CH, "pelvis")
    DC = _V((-0.600, 0.330, 1.020)); hook = _V((-0.590, 0.322, 1.265)); R_ = 0.185   # the dish, on a bracket from the girdle, under the longest string of rot
    root = gird(rad_(-133), 1.160, 0.015); ct_tube([root, root.lerp(hook, 0.55) + Z * 0.055, hook + Z * 0.02, hook + _V((-0.02, 0.012, -0.012))], [0.028, 0.025, 0.021, 0.014], VERD, "pelvis", 7, 4)
    ct_turned(DC + Z * 0.035, DC - Z, [(-0.004, R_ - 0.016), (-0.010, R_ + 0.004), (0.004, R_ + 0.010), (0.045, R_ * 0.86), (0.085, R_ * 0.50), (0.098, 0.030), (0.120, 0.022), (0.128, 0.004)], VERD, "pelvis", 22, caps=(False, True)); ct_bead([DC + _V((cs(q) * R_, sn_(q) * R_, 0.040)) for q in (2 * pi * i / 22 for i in range(22))], 0.0165, GOLD, "pelvis")
    broth = lambda p, n, ao, e: psx_lit(C["pus"] if nz(p * 13 + _V((2, 0, 0))) > 0.14 else C["pusd"], n, 1, p=p)
    ct_turned(DC + Z * 0.026, DC + Z * 2, [(-0.02, R_ - 0.02), (0, R_ - 0.012), (0.005, R_ * 0.5)], ct_mat(broth), "pelvis", 20)
    for i in range(3): q = rad_(100 + 120 * i); ct_chain([DC + _V((cs(q) * R_, sn_(q) * R_, 0.045)), hook - Z * 0.005], 0.0115, CH, "pelvis")

    # ================ the robe ================
    module("Robe")
    def cloth_(p, n, ao, e):
        s = n.dot(PSX_LIGHT); h = max(0.0, 1 - p.z / 0.55); g = nz(p * 7) + 0.4 * nz(p * 22)
        c = C["robel"] if s > 0.45 and ao > 0.6 else (C["robe"] if s > -0.25 and ao > 0.45 else C["robed"])
        if h > 0 and g > 0.70 - h * 1.05: c = c.lerp(C["mud"], 0.75)
        if nz(_V((p.x * 9, p.y * 9, p.z * 1.6)) + _V((5, 1, 0))) > 0.40 and p.y < 0 and p.z < 1.1: c = c.lerp(C["pusd"], 0.55)   # what has run down it
        return psx_lit(c, n, max(ao, 0.6), p=p)
    CLOTH = ct_mat(cloth_)
    def tatter(u, seed, deep, k_=5.0): k = (u * k_ + seed) % 1.0; return deep * (abs(2 * k - 1) ** 1.3) * (0.45 + 0.8 * abs(nz(_V((math.floor(u * k_ + seed) * 2.7, seed, 0)))))
    def robe(u, v, up=0.0):
        a = pi + 2 * pi * u; q = v ** 0.85; back = max(0.0, -cs(a)); hem = 0.085 - 0.065 * back + tatter(u, 0.3, 0.090, 15); z = 1.150 - (1.150 - hem) * v; fold = 13 + 0 * u
        rx, ry = 0.350 + 0.175 * q, 0.288 + 0.200 * q + 0.120 * back * v * v; k = 1 + (0.030 + 0.085 * v) * (abs(sn_(a * fold / 2 + 0.6 * sn_(a * 3))) ** 0.7 * 2 - 1); return _V((sn_(a) * (rx * k + up), -0.018 - cs(a) * (ry * k + up), z))
    ct_sheet(robe, 118, 12, CLOTH, None, 0.014, sharp=60, inward=(0, 0, 0.6))
    def stole(u, v):   # the seat colour, down the front of him
        w = 2 * u - 1; z = 1.150 - (0.930 - tatter(u, 0.5, 0.110, 4)) * v; half = 0.120 + 0.050 * v; q = v ** 0.85; return _V((half * w, -0.018 - (0.300 + 0.232 * q) - 0.028 + 0.055 * (half * w / 0.35) ** 2 - 0.020 * sn_(w * 5.5 + v * 1.6) * (0.3 + v), z))
    ct_sheet(stole, 18, 11, "accentcloth", None, 0.014, sharp=70, inward=(0, 0.2, 0.7))

    # ================ the mantle and cowl: the seat colour, over his back and his left shoulder ================
    module("Chest"); U = Field(); U.parts = [p for p in F.parts if p[2] == "chest"]; O = _V((0.02, 0.02, 1.900))
    def mantle(u, v):
        az = rad_(-37 + 85 * u)   # round from his back to his left: 0 straight behind, 90 at his left
        el_ = 74 - 74 * min(1.0, v / 0.55); h = _V((sn_(az) * cs(rad_(el_)), cs(az) * cs(rad_(el_)), sn_(rad_(el_)))); fold = 0.024 * (1 + sn_(u * 34 + 1.3 * sn_(u * 9))) * min(1.0, 0.25 + v * 1.3)
        if v <= 0.55: return U.cast(O, h, 0.026 + fold, 1.1)
        t = (v - 0.55) / 0.45; hh = _V((sn_(az), cs(az), 0)); top = (U.cast(O, hh, 0, 1.1) - O).length; long = (0.74 - 0.26 * max(0.0, u - 0.55) / 0.45) - tatter(u, 0.2, 0.20, 7); z = O.z - long * t
        r = max(top * 0.97, (U.cast(_V((O.x, O.y, z)), hh, 0, 1.1) - _V((O.x, O.y, z))).length); return _V((O.x, O.y, z)) + hh * (r + 0.030 + fold * (1 + 0.8 * t) + 0.03 * t)
    ct_sheet(mantle, 60, 18, "accentcloth", "chest", 0.014, sharp=70, inward=tuple(O))
    nk = _V((0, -0.075, 2.170)); d, sd, f_ = ct_frame(nk, nk + _V((0, -0.42, 1)))
    for i_, (z, rx, ry, r_) in enumerate(((-0.030, 0.262, 0.262, 0.050), (0.026, 0.222, 0.230, 0.048))):
        loop = [nk + d * (z - 0.030 * cs(q) + 0.014 * sn_(3 * q + i_ * 2)) + sd * (rx * sn_(q)) + f_ * (ry * cs(q)) for q in (pi - 0.15 + (2 * pi + 0.3) * i / 28 for i in range(29))]
        ct_tube(loop, [r_ * (1 + 0.24 * sn_(i * 1.7 + i_ * 2)) for i in range(29)], "accentcloth", "chest", 10, 2, flat=1.25, bumps=lambda j, q: 1 + 0.20 * sn_(q * 3 + j * 0.30))
    module("Body")


FIG_CULT = {**globals().get("FIG_CULT", {}), "bloated-lord": bloated_lord}   # (another file may have made it first)
RAGDOLL.update(FIG_CULT)
