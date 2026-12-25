# The Court's figures themselves; what they share is in figures_court.py, which runs this file.


def hell_knight():
    # Hell Knight (40 mm): a knight whose armour is all there is of it. Black plate with gilt borders over a furnace: fire
    # shows between the lames of its waist, at its joints and behind the visor of a prow-faced helm with two great horns. High
    # flared pauldrons with a horn on each, a long tabard and a torn cape in the seat colour, talons on its iron shoes.
    ct_begin()
    J = ct_joints((0.335, 0.0, 1.655), (0.505, 0.055, 1.37), (0.545, -0.12, 1.095), (0.135, 0.0, 1.04), (0.225, -0.09, 0.575), (0.285, -0.01, 0.11), (0, 0.0, 1.80), (0, -0.03, 2.16),
                  right={"lowerleg01": (-0.215, -0.02, 0.575), "foot": (-0.29, 0.13, 0.11)})
    IRON, FIRE, GOLD, STRAP, DARK = ct_mat(ct_plate(trim_="gold")), ct_mat(ct_glow()), ct_mat(ct_metal()), ct_mat(ct_strap), ct_mat(ct_dark)
    PLAIN = ct_mat(ct_plate())
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; toe = _V((0.32 * x, -1, 0)).normalized(); up, lo = f"upperleg.{s}", f"lowerleg.{s}"
        T, S = (kn - hip).length, (an - kn).length
        ct_turned(hip, kn, [(-0.02, 0.09), (0.10, 0.118), (T - 0.06, 0.082), (T + 0.02, 0.072)], FIRE, up, 14, toe)                   # the fire inside
        ct_turned(hip, kn, [(0.02, 0.120), (0.07, 0.142), (0.17, 0.140), (0.20, 0.146), (0.205, 0.128)], IRON, up, 20, toe, beak=0.10)
        ct_turned(hip, kn, [(0.215, 0.124), (0.24, 0.130), (0.33, 0.112), (0.365, 0.118), (0.37, 0.100)], IRON, up, 20, toe, beak=0.12)
        ct_turned(kn, an, [(-0.02, 0.072), (0.1, 0.09), (S * 0.8, 0.06), (S, 0.06)], FIRE, lo, 14, toe)
        ct_turned(kn, an, [(0.055, 0.092), (0.075, 0.108), (0.15, 0.122), (0.24, 0.110), (S - 0.12, 0.082), (S - 0.06, 0.080), (S - 0.035, 0.098), (S - 0.028, 0.080)], IRON, lo, 20, toe, beak=0.28)
        d, sd, f = ct_frame(kn, an, toe)
        for t in (0.12, 0.20):   # straps' studs down the calf
            ct_studs([(kn + d * t + (sd * math.sin(q) + f * math.cos(q)) * 0.12, sd * math.sin(q) + f * math.cos(q)) for q in (-1.9, -1.3, 1.3, 1.9)], GOLD, lo, 0.009)
        kf = (toe + _V((0, 0, 0.12))).normalized(); c = kn + kf * 0.052                                                             # the knee cop: a pointed dish, a spike curling up from it
        ct_turned(c, c + kf, [(-0.035, 0.108), (0.005, 0.112), (0.035, 0.092), (0.058, 0.05), (0.062, 0.02)], IRON, f"{up}+{lo}", 16, Z3, beak=0.45)
        ct_horn([c + kf * 0.045, c + kf * 0.10 + Z3 * 0.03, c + kf * 0.125 + Z3 * 0.095], 0.026, None, f"{up}+{lo}", 7, 5)
        side = _V((x, 0, 0.1)).normalized(); ct_sheet(lambda u, v, kn=kn, x=x, d=d, sd=sd, f=f: kn + (sd * math.sin((u * 2 - 1) * 0.75 + x * 1.45) + f * math.cos((u * 2 - 1) * 0.75 + x * 1.45)) * (0.10 + 0.045 * math.sin(math.pi * u)) + d * ((v - 0.5) * 0.17 * (0.35 + 0.65 * math.sin(math.pi * u))), 8, 4, IRON, f"{up}+{lo}", inward=kn)   # its fan-shaped wing
        ct_sabaton(an, toe, PLAIN, lo, w=0.075, long=0.25, high=0.145)

        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"
        U, F = (el - sh).length, (wr - el).length
        ct_turned(sh, el, [(-0.02, 0.07), (0.1, 0.085), (U, 0.066), (U + 0.02, 0.05)], FIRE, ua, 12)
        ct_turned(sh, el, [(0.10, 0.092), (0.13, 0.102), (0.22, 0.098), (0.25, 0.106), (0.255, 0.088)], IRON, ua, 18)
        ct_turned(el, wr, [(-0.02, 0.058), (0.08, 0.08), (F, 0.05)], FIRE, la, 12)
        d, sd, f = ct_frame(el, wr, _V((x, 0.3, 0)))
        ct_turned(el, wr, [(0.05, 0.088), (0.075, 0.104), (0.15, 0.100), (F - 0.07, 0.072), (F - 0.055, 0.080), (F + 0.005, 0.100), (F + 0.012, 0.090), (F + 0.0, 0.06)], IRON, la, 18, _V((x, 0.3, 0)), beak=0.2)
        for t, r in ((0.10, 0.026), (0.175, 0.021), (0.24, 0.016)):   # fins down the bracer
            b = el + d * t + f * (0.115 - t * 0.09); ct_horn([b - f * 0.02, b + f * 0.03 - d * 0.02, b + f * 0.055 - d * 0.065], r, None, la, 6, 3, 3, flat=0.55)
        out = ((el - sh).normalized() - d).normalized(); c = el + out * 0.035
        ct_turned(c, c + out, [(-0.03, 0.090), (0.0, 0.094), (0.03, 0.076), (0.05, 0.04), (0.053, 0.015)], IRON, f"{ua}+{la}", 14, Z3, beak=0.3)
        ct_horn([c + out * 0.04, c + out * 0.085 + Z3 * 0.012, c + out * 0.13 + Z3 * 0.045], 0.024, None, f"{ua}+{la}", 7, 5)
        ct_fist(s, PLAIN, la, 1.3)
    # ---- the trunk ----
    module("Chest")
    ct_loft([ct_hoop(0.93, 0.15, 0.12, 0.13), ct_hoop(1.05, 0.17, 0.135, 0.145), ct_hoop(1.2, 0.175, 0.14, 0.14), ct_hoop(1.36, 0.22, 0.18, 0.17), ct_hoop(1.5, 0.2, 0.15, 0.15)], FIRE, "pelvis+chest")
    for z, w, k in ((1.075, 0.222, 0), (1.145, 0.216, 1), (1.215, 0.226, 2)):   # the belly's lames, fire between them
        ct_loft([ct_hoop(z - 0.030, w - 0.030, 0.148, 0.150, ridge=0.03), ct_hoop(z - 0.028, w + 0.006, 0.182, 0.180, ridge=0.03), ct_hoop(z + 0.012, w - 0.010, 0.168, 0.165, ridge=0.028), ct_hoop(z + 0.024, w - 0.04, 0.140, 0.140, ridge=0.02)], IRON, "pelvis+chest")
    def breast(p, n, ao, e, base=ct_plate(trim_="gold"), C=CT_C):
        x, z = abs(p.x), p.z
        if p.y < -0.05 and 1.30 < z < 1.60:   # fire behind the breast, seen through slots cut like ribs, four a side
            k = (z - 1.335 + x * 0.42) / 0.058; i = math.floor(k); q = (k - i) * 0.058; far = 0.175 - 0.022 * abs(i - 2)
            if 0 <= i <= 3 and 0.020 < x < far:
                w = 0.0115 * min(1.0, (far - x) / 0.05 + 0.25)
                if abs(q - 0.029) < w: return (*(C["emberl"] if abs(q - 0.029) < w * 0.5 and _nz.noise(p * 26) > -0.35 else C["ember"]), 1.0)
                if abs(q - 0.029) < w + 0.006: return C["soot"]
            if x < 0.009: return psx_lit(C["goldl"] if n.dot(PSX_LIGHT) > 0.2 else C["gold"], n, ao, metal=True, p=p)
        elif p.y > 0.05:
            if x < 0.006: return C["ink"]
            for i in range(4):
                if abs(z - 1.36 - 0.085 * i + x * 0.5) < 0.004: return C["ink"]
        return base(p, n, ao, e)
    ct_loft([ct_hoop(1.255, 0.225, 0.150, 0.150, ridge=0.03), ct_hoop(1.250, 0.258, 0.196, 0.190, ridge=0.045), ct_hoop(1.33, 0.300, 0.232, 0.205, ridge=0.055), ct_hoop(1.45, 0.338, 0.252, 0.222, ridge=0.055), ct_hoop(1.56, 0.335, 0.235, 0.226, ridge=0.035),
             ct_hoop(1.66, 0.275, 0.182, 0.205, ridge=0.012), ct_hoop(1.72, 0.185, 0.140, 0.165)], ct_mat(breast), "chest", sharp=48)
    # the gorget: a tall collar standing off the neck, higher behind, fire down inside it
    ct_loft([ct_hoop(1.69, 0.185, 0.160, 0.165), ct_hoop(1.76, 0.165, 0.160, 0.160, dip=0.02), ct_hoop(1.845, 0.195, 0.196, 0.200, dip=0.05), ct_hoop(1.852, 0.186, 0.186, 0.190, dip=0.05), ct_hoop(1.76, 0.140, 0.135, 0.135, dip=0.02)], IRON, "chest", caps=(False, False))
    ct_loft([ct_hoop(1.72, 0.13, 0.12, 0.12), ct_hoop(1.79, 0.13, 0.12, 0.12)], FIRE, "chest")
    # the fauld: hoops that flare over the hips, split at the sides over the thighs
    for z, w, h in ((1.055, 0.235, 0.07), (0.995, 0.262, 0.075)):
        ct_loft([ct_hoop(z, w - 0.012, 0.185, 0.185, ridge=0.02), ct_hoop(z - h, w + 0.022, 0.222, 0.222, ridge=0.03), ct_hoop(z - h - 0.004, w + 0.008, 0.208, 0.208, ridge=0.03), ct_hoop(z - 0.01, w - 0.03, 0.165, 0.165)], IRON, "pelvis", caps=(False, False))
    for s, x in (("L", 1), ("R", -1)):
        for r0, z0, z1, a0, a1 in ((0.262, 0.93, 0.70, 28, 116), (0.282, 0.95, 0.80, 22, 122)):
            def P(u, v, r0=r0, z0=z0, z1=z1, a0=a0, a1=a1, x=x):
                q = math.radians(a0 + (a1 - a0) * u); r = r0 + 0.075 * math.sin(v * 1.4); z = z0 + (z1 - z0) * v * (0.72 + 0.28 * math.sin(math.pi * u))
                return (x * r * math.sin(q), -(r - 0.045) * math.cos(q), z)
            _, rim, _ = ct_sheet(P, 10, 4, IRON, f"pelvis+upperleg.{s}", inward=(0, 0, 0.85))
    ct_bead(ct_hoop(1.062, 0.232, 0.180, 0.180), 0.021, STRAP, "pelvis", sides=6)
    # the buckle: a horned ring of brass, a coal in it
    b = _V((0, -0.212, 1.055)); ct_turned(b, b + _V((0, -1, 0)), [(-0.01, 0.055), (0.012, 0.058), (0.018, 0.048), (0.010, 0.036)], GOLD, "pelvis", 14, Z3); ct_turned(b, b + _V((0, -1, 0)), [(0, 0.037), (0.014, 0.030), (0.02, 0.012)], FIRE, "pelvis", 12, Z3)
    for x in (-1, 1): ct_horn([b + _V((x * 0.045, -0.008, 0.02)), b + _V((x * 0.095, -0.016, 0.035)), b + _V((x * 0.10, -0.018, 0.09))], 0.016, GOLD, "pelvis", 6, 3, 3)
    # ---- the pauldrons ----
    module("Pauldrons")
    for s, x in (("L", 1), ("R", -1)):
        c = J[f"upperarm01.{s}"] + _V((0.02 * x, 0, -0.01)); bone = f"chest+upperarm.{s}"
        def lame(R, a0, a1, w, drop, flare, k):
            # a plate over the shoulder from its inner edge (a0, degrees from straight up, outward) to its outer (a1)
            def P(u, v):
                a = math.radians(a0 + (a1 - a0) * v); y = (u * 2 - 1) * math.radians(w * (0.92 + 0.08 * math.cos(3 * u)))
                r = R * (1 + flare * max(0.0, v - 0.55) ** 1.5) ; pk = 0.03 * (1 - abs(2 * u - 1)) ** 2
                return c + _V((x * math.sin(a) * math.cos(y) * (r + pk), math.sin(y) * R * 1.02, math.cos(a) * math.cos(y) * (r + pk) * 0.96 - drop))
            return ct_sheet(P, 14, 6, IRON, bone, thick=0.013, inward=c)
        lame(0.150, 40, 150, 78, 0.06, 0.25, 2); lame(0.172, 10, 118, 82, 0.03, 0.30, 1); _, rim, g = lame(0.194, -52, 84, 86, 0.0, 0.42, 0)
        mid = g[3][7]; o = (mid - c).normalized()
        for t, L, r in ((3, 1.0, 0.034), (1, 0.62, 0.024), (5, 0.55, 0.022)):   # the horns that stand on it
            q = g[t][7]; n_ = (q - c).normalized()
            ct_horn([q - n_ * 0.01, q + n_ * 0.07 * L + Z3 * 0.02 * L, q + n_ * 0.11 * L + Z3 * 0.10 * L, q + n_ * 0.10 * L + Z3 * 0.19 * L], r, None, bone, 7, 8)
        ct_studs([(g[5][i] + (g[5][i] - c).normalized() * 0.012, (g[5][i] - c)) for i in range(1, 14, 2)], GOLD, bone, 0.0095)
        # a raised crest round its inner edge guards the neck
        ct_sheet(lambda u, v: g[0][min(14, int(u * 14 + 0.001))] + _V((-0.012 * x * v, 0, 0.085 * v * math.sin(math.pi * u) ** 0.6 + 0.004)), 14, 2, IRON, bone, thick=0.012, inward=c)
    # ---- the helm ----
    module("Helmet")
    hc = _V((0, -0.022, 0)); n_ = 24
    def hring(z, r, beak, y=0.0): return [hc + _V((r * math.sin(q), y - r * 1.05 * math.cos(q) - beak * max(0.0, math.cos(q)) ** 6, z - 0.03 * beak * 10 * max(0.0, math.cos(q)) ** 3 * (1 if z < 1.9 else 0))) for q in (2 * math.pi * i / n_ for i in range(n_))]
    ES = 1.965
    def helm(p, n, ao, e, base=ct_plate(trim_=None, etch=0.6), C=CT_C):
        q = p - hc; a = math.degrees(math.atan2(q.x, -q.y)); az = abs(a)
        slant = ES + 0.00055 * az
        if abs(p.z - slant) < 0.0125 and 5 < az < 58: return (*(C["emberl"] if abs(p.z - slant) < 0.006 else C["ember"]), 1.0)
        if abs(p.z - slant) < 0.019 and 3 < az < 62: return C["soot"]
        if az < 40 and 1.835 < p.z < 1.925 and q.y < 0:
            k = (az / 7.0) % 1.0
            if az > 5 and k < 0.42 and p.z < 1.925 - az * 0.0012: return (*C["emberd"].lerp(C["ember"], 0.35), 1.0) if ao > 0.5 else C["soot"]
        if az < 3.4: return psx_lit(C["goldl"] if n.dot(PSX_LIGHT) > 0.3 else C["gold"], n, ao, metal=True, p=p)
        if abs(p.z - slant - 0.032) < 0.008 and az < 75: return psx_lit(C["goldl"] if n.dot(PSX_LIGHT) > 0.3 else C["gold"], n, ao, metal=True, p=p)
        return base(p, n, ao, e)
    ct_loft([hring(1.78, 0.100, 0.03), hring(1.80, 0.112, 0.055), hring(1.87, 0.124, 0.062), hring(1.94, 0.130, 0.050), hring(ES + 0.03, 0.134, 0.040), hring(2.03, 0.128, 0.026), hring(2.09, 0.105, 0.014, 0.006), hring(2.135, 0.068, 0.006, 0.012), hring(2.158, 0.028, 0, 0.018)], ct_mat(helm), None, sharp=50)
    ct_bead([hc + _V((0, -r - 0.004, z)) for z, r in ((1.98, 0.175), (2.035, 0.160), (2.095, 0.124), (2.142, 0.072), (2.166, 0.0), (2.145, -0.055), (2.095, -0.100), (2.03, -0.130), (1.95, -0.137))], 0.013, GOLD, None, closed=False)
    for x in (-1, 1):   # the horns: out, down a little, then up and forward
        b = hc + _V((x * 0.115, 0.0, 2.035))
        ct_tube([b - _V((x * 0.03, 0, 0)), b + _V((x * 0.02, 0, 0.004))], [0.048, 0.043], GOLD, None, 10, 1)
        ct_horn([b - _V((x * 0.02, 0, 0)), b + _V((x * 0.085, 0.02, 0.012)), b + _V((x * 0.155, 0.005, 0.085)), b + _V((x * 0.165, -0.045, 0.19)), b + _V((x * 0.125, -0.10, 0.285))], 0.040, None, None, 9, 13)
    # ---- the cloth in the seat colour ----
    module("Accent")
    def fold(q, v): return 0.016 * math.sin(q) * min(1.0, v * 1.6)
    def tab(front):
        def P(u, v):
            w = 0.098 + 0.03 * v; x = (u * 2 - 1) * w; z = 1.03 - 0.60 * v
            if v > 0.99: z += 0.05 * abs(_nz.noise(_V((u * 7, front, 2)))) * 2 - 0.05 * (1 - abs(2 * u - 1))
            y = 0.236 + 0.055 * min(1.0, v * 2.4) + fold(u * 13 + front, v) + (0.02 * v if front < 0 else 0.05 * v)
            return (x, front * y, z)
        ct_sheet(P, 12, 9, "accentcloth", None, thick=0.010, inward=(0, 0, 0.7), sharp=60)
    tab(-1)
    def cape(u, v):   # hung from under the pauldrons across the back, torn at its hem
        a = (u * 2 - 1); x = a * (0.205 + 0.175 * v ** 0.8); z = 1.70 - 1.18 * v - 0.05 * (1 - abs(a)) * (1 - v)
        if v > 0.99: z += 0.16 * abs(_nz.noise(_V((u * 6.3, 4.4, 2)))) + 0.05 * abs(a)
        y = 0.232 + 0.045 * math.sin(math.pi * min(1, v * 2.2)) * (1 - a * a) + 0.15 * v ** 1.6 + 0.028 * math.sin(u * 23) * min(1.0, 0.15 + v * 1.2) - 0.10 * abs(a) ** 2.2
        return (x, y, z)
    ct_sheet(cape, 24, 14, "accentcloth", None, thick=0.012, inward=(0, 0, 1.2), sharp=60)
    module("Chest")
    for x in (-1, 1):   # what holds the cape: gilt bosses and a chain between them
        c = _V((x * 0.175, 0.188, 1.70)); ct_turned(c, c + _V((0, 1, 0.3)), [(-0.02, 0.035), (0.03, 0.035), (0.045, 0.02), (0.05, 0.005)], GOLD, "chest", 10, Z3)
    ct_chain([_V((-0.17, 0.235, 1.70)), _V((-0.08, 0.262, 1.645)), _V((0.08, 0.262, 1.645)), _V((0.17, 0.235, 1.70))], 0.0085, GOLD, "chest")


def praetor():
    # Praetor (50 mm; flies; leads the Court): a prince of the pit come to govern. A tall, hard-muscled body the grey of cold
    # ash, a moulded black breastplate edged in gilt, a kilt of studded straps, greaves; two great bat's wings half spread; a blank gilt
    # mask, its eyes two burning slits, under ram's horns and a crown of black thorns; a mantle and a long loincloth in the seat colour.
    ct_begin(skin="7d6a68", skind="3a2b2e", skinl="a89490")
    PLATE, GOLD, SKIN, STRAP, FIRE = ct_mat(ct_plate(trim_="gold", etch=0.8)), ct_mat(ct_metal()), ct_mat(ct_flesh(veins=1.2)), ct_mat(ct_strap), ct_mat(ct_glow())
    WEB, HIDE, IRON = ct_mat(ct_web), ct_mat(ct_flesh("hide", veins=0)), ct_mat(ct_plate())
    CT_C.update(psx_palette(hide="33201e", hided="150c0c", hidel="5a3a32"))
    def pose(r):
        legs(r, L=(0.17, -0.10, 14), R=(-0.17, 0.13, 26), drop=0.0)
        human.aim(r, "spine03", P(0.0, -0.02, 1.4)); human.aim(r, "neck01", P(0.0, -0.055, 1.62))
        human.reach(r, "L", P(0.36, 0.05, 1.12), P(0.40, -0.13, 0.90)); human.reach(r, "R", P(-0.36, 0.05, 1.12), P(-0.40, -0.13, 0.90))
    def big(p, n, part):
        if part == "arm": return p + n * 0.012
        if part == "leg": return p + n * 0.008
        k = sstep((p.z - 1.12) / 0.25); return _V((p.x * (1 + 0.14 * k), p.y * (1 + 0.10 * k), p.z)) + n * 0.004
    ct_man(pose, "male-young-maxmuscle-averageweight", 9000, {"foot": SKIN, "shin": SKIN, "thigh": SKIN, "torso": SKIN, "hand": SKIN}, big)
    J = JOINTS; G = GROUND
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        kn, an = J[f"lowerleg01.{s}"], J[f"foot.{s}"]; el, wr = J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; toe = _V((0.32 * x, -1, 0)).normalized()
        ct_loft(ct_fitted(kn, an, [(0.10, -0.012), (0.10, 0.006), (0.16, 0.012), (0.45, 0.010), (0.80, 0.010), (0.97, 0.020), (0.985, 0.0)], 0.004, front=toe), PLATE, f"lowerleg.{s}")
        kf = (toe + _V((0, 0, 0.1))).normalized(); c = kn + kf * 0.035
        ct_turned(c, c + kf, [(-0.03, 0.070), (0.0, 0.074), (0.025, 0.060), (0.042, 0.03), (0.045, 0.01)], PLATE, f"upperleg.{s}+lowerleg.{s}", 14, Z3, beak=0.5)
        ct_sabaton(_V((an.x, an.y, 0)), toe, SKIN, f"lowerleg.{s}", w=0.052, long=0.20, high=0.105, lift=G)
        ct_loft(ct_fitted(el, wr, [(0.22, -0.01), (0.22, 0.010), (0.28, 0.012), (0.70, 0.009), (0.93, 0.013), (0.95, 0.0)], 0.004, front=_V((x, 0.3, 0))), PLATE, f"lowerarm.{s}")
        d, sd, f = ct_frame(el, wr, _V((x, 0.3, 0)))
        for t in (0.09, 0.15): b = el + d * t + f * 0.048; ct_horn([b - f * 0.01, b + f * 0.03, b + f * 0.045 - d * 0.045], 0.015, None, f"lowerarm.{s}", 6, 3, 3, flat=0.6)
        ct_fist(s, SKIN, f"lowerarm.{s}", 0.92, claws=ct_mat(ct_metal("horn")))
        sh = J[f"upperarm01.{s}"]; ct_loft(ct_fitted(sh, el, [(0.60, -0.006), (0.60, 0.006), (0.68, 0.006), (0.68, -0.006)], 0.003), GOLD, f"upperarm.{s}")   # an arm ring
    module("Chest")
    def cuirass(p, n, ao, e, base=ct_plate(trim_="gold"), C=CT_C):
        x, z = abs(p.x), p.z
        if p.y < 0:   # the moulded breast: gilt lines under the pectorals and down the middle, a burning eye in a sunburst
            q = _V((p.x, 0, z - ZE)); r = q.length; a = math.atan2(q.z, q.x)
            if r < 0.020: return (*(C["emberl"] if abs(q.x) < 0.0045 else C["ember"]), 1.0) if abs(q.z) < 0.0125 * (1 - (q.x / 0.022) ** 2) else psx_lit(C["goldd"], n, ao, p=p)
            if r < 0.028 or r < 0.036 + 0.034 * max(0.0, math.cos(a * 6)) ** 6: return psx_lit(C["goldl"] if n.dot(PSX_LIGHT) > 0.2 else C["gold"], n, ao, metal=True, p=p) if r > 0.022 else C["ink"]
            for hx, hz, r1 in ((0.068, ZE - 0.045, 0.068), (0.0, ZE - 0.13, 0.0)):   # under each breast, and the ribs' arch below
                if r1 and abs(math.hypot(x - hx, z - hz) - r1) < 0.0032 and z < hz + 0.004: return psx_lit(C["gold"] if n.dot(PSX_LIGHT) > -0.1 else C["goldd"], n, ao, metal=True, p=p)
            if x < 0.0032 and z < ZE - 0.075: return psx_lit(C["gold"], n, ao, metal=True, p=p)
            for k in (0, 1, 2):
                if abs(z - (ZE - 0.155 - 0.055 * k) + 0.25 * x * x / 0.09 + 0.06 * x) < 0.0024 and x < 0.075: return C["ink"]
        return base(p, n, ao, e)
    lo_, hi_ = _V((0, 0.0, HIPS.z + 0.08)), _V((0, NECK.y + 0.02, NECK.z - 0.015)); ZE = lo_.z + (hi_.z - lo_.z) * 0.80
    ct_loft(ct_fitted(lo_, hi_, [(0.0, 0.0), (0.0, 0.018), (0.15, 0.024), (0.35, 0.026), (0.55, 0.018), (0.70, 0.016), (0.82, 0.016), (0.92, 0.012), (0.98, 0.006)], 0.006, n=36, most=0.21, smooth=3), ct_mat(cuirass), "chest", sharp=44)
    # the kilt: a belt, then two rows of studded straps that follow the thighs
    ct_loft(ct_fitted(_V((0, 0, HIPS.z - 0.02)), _V((0, 0, HIPS.z + 0.10)), [(0.35, 0.0), (0.35, 0.022), (0.85, 0.022), (0.85, 0.0)], 0.004, n=32), PLATE, "pelvis")
    studs = []
    for row, (z0, z1, k0) in enumerate(((HIPS.z + 0.04, HIPS.z - 0.27, 18), (HIPS.z + 0.045, HIPS.z - 0.13, 17))):
        for i in range(k0):
            q = 2 * math.pi * (i + 0.5 * row) / k0
            if math.cos(q) > 0.955: continue
            u = _V((math.sin(q), -math.cos(q), 0)); base = _V((0, 0, HIPS.z + 0.01)); r = (ct_reach(base, u, 0.3) or 0.15) + 0.014 + 0.012 * row; t = _V((u.y, -u.x, 0)) * -1; w = r * math.pi / k0 * 1.02
            def P_(a, v, u=u, t=t, r=r, w=w, z0=z0, z1=z1): return u * (r + 0.075 * v ** 0.8 * (1.0 if row == 0 else 0.72)) + t * ((a * 2 - 1) * w * (1 + 0.1 * v)) + Z3 * (z0 + (z1 - z0) * v - (0.022 * (1 - abs(2 * a - 1)) if v > 0.99 else 0))
            side = "L" if u.x > 0 else "R"; ct_sheet(P_, 2, 4, STRAP, f"pelvis+upperleg.{side}", thick=0.007, inward=(0, 0, z0 - 0.1))
            studs += [(_V(P_(0.5, v)) + u * 0.009, u) for v in ((0.45, 0.72, 0.95) if row == 0 else (0.5, 0.9))]
    ct_studs(studs, GOLD, None, 0.0085)   # (bound as the straps under them are)
    fy = -(ct_reach(_V((0, 0, HIPS.z + 0.045)), _V((0, -1, 0)), 0.3) or 0.14); bc = _V((0, fy - 0.026, HIPS.z + 0.052))
    ct_turned(bc, bc + _V((0, -1, 0)), [(-0.012, 0.040), (0.010, 0.040), (0.016, 0.032), (0.008, 0.022)], GOLD, "pelvis", 14, Z3); ct_turned(bc, bc + _V((0, -1, 0)), [(0, 0.023), (0.012, 0.016), (0.015, 0.004)], FIRE, "pelvis", 10, Z3)
    # low pauldrons of three lames, each with a gilt border
    for s, x in (("L", 1), ("R", -1)):
        c = J[f"upperarm01.{s}"] + _V((-0.005 * x, 0, -0.012)); 
        for R, a0, a1, drop in ((0.098, 40, 128, 0.045), (0.108, 15, 104, 0.022), (0.120, -35, 78, 0.0)):
            def P_(u, v, R=R, a0=a0, a1=a1, drop=drop):
                a = math.radians(a0 + (a1 - a0) * v); y = (u * 2 - 1) * 1.32; r = R * (1 + 0.25 * max(0, v - 0.6)) + 0.012 * (1 - abs(2 * u - 1)) ** 2
                return c + _V((x * math.sin(a) * math.cos(y) * r, math.sin(y) * R * 1.05, math.cos(a) * math.cos(y) * r - drop))
            _, _, g = ct_sheet(P_, 12, 5, PLATE, f"chest+upperarm.{s}", thick=0.010, inward=c)
        q = g[2][6]; o = (q - c).normalized(); ct_horn([q - o * 0.01, q + o * 0.05 + Z3 * 0.01, q + o * 0.075 + Z3 * 0.065, q + o * 0.06 + Z3 * 0.12], 0.022, None, f"chest+upperarm.{s}", 7, 7)
    ct_neck(SKIN, 0.060)
    # ---- the head: a blank gilt mask ----
    module("Helmet"); hc, X, U, F = ct_head()
    def maskp(p, n, ao, e, base=ct_metal("gold"), C=CT_C):
        q = p - hc; a, u, f = q.dot(X), q.dot(U), q.dot(F); az = abs(a)
        if f < 0.012: return base_h(p, n, ao, e)
        ey = 0.018 + az * 0.30
        if abs(u - ey) < 0.0068 * min(1.0, (az - 0.010) / 0.012) and 0.012 < az < 0.062: return (*(C["emberl"] if abs(u - ey) < 0.0035 else C["ember"]), 1.0)
        if abs(u - ey) < 0.0115 and 0.008 < az < 0.068: return C["ink"]
        if az < 0.0022 and u > 0.02: return C["ink"]
        if 0.052 < az < 0.0545 or abs(u + 0.078) < 0.0015: return C["goldd"]
        if u < -0.030 and az < 0.032:   # five breathing holes, in a cross
            for hx, hz in ((0, -0.05), (0.014, -0.05), (0, -0.064), (0, -0.036)):
                if math.hypot(az - hx, u - hz) < 0.0036: return C["ink"]
        return base(p, n, ao, e)
    base_h = ct_plate(trim_=None)
    ct_skull(hc, X, U, F, [(-0.125, 0.026, 0.080, 0.02, 0.012), (-0.112, 0.044, 0.096, 0.055, 0.004), (-0.07, 0.066, 0.104, 0.086, 0), (-0.02, 0.078, 0.102, 0.104, 0), (0.03, 0.083, 0.106, 0.110, 0), (0.075, 0.077, 0.098, 0.106, -0.002), (0.11, 0.056, 0.074, 0.082, -0.006), (0.128, 0.026, 0.036, 0.04, -0.01)], ct_mat(maskp), None)
    ct_tube([hc + F * 0.100 + U * 0.045, hc + F * 0.122 - U * 0.006, hc + F * 0.112 - U * 0.024], [0.007, 0.013, 0.006], GOLD, None, 6, 3)      # the ridge of a nose, nothing more
    crown = [hc + U * (0.052 + 0.012 * math.cos(q)) + X * (0.094 * math.sin(q)) + F * (0.118 * math.cos(q) - 0.002) for q in (2 * math.pi * i / 24 for i in range(24))]
    ct_bead(crown, 0.0105, IRON, None, sides=6); ct_bead([q + U * (0.012 * math.sin(i * 1.6)) + (q - hc).normalized() * 0.006 for i, q in enumerate(crown)], 0.007, IRON, None)
    for i in range(0, 24, 2):
        q = crown[i]; o = (q - hc - U * 0.05).normalized(); tall = 0.115 if i == 0 else (0.085 if i in (2, 22, 4, 20) else 0.055)
        if i in (6, 18): continue
        ct_horn([q, q + U * tall * 0.5 + o * 0.018, q + U * tall + o * 0.012], 0.0105, IRON, None, 5, 3, 3)
    for x in (-1, 1):   # ram's horns: back, round and forward again
        b = hc + X * (x * 0.070) + U * 0.055 - F * 0.02
        ct_horn([b, b + X * (x * 0.055) + U * 0.045 - F * 0.03, b + X * (x * 0.105) + U * 0.02 - F * 0.085, b + X * (x * 0.125) - U * 0.055 - F * 0.085, b + X * (x * 0.125) - U * 0.105 - F * 0.02, b + X * (x * 0.135) - U * 0.095 + F * 0.055, b + X * (x * 0.165) - U * 0.04 + F * 0.09], 0.036, None, None, 9, 30, 4, power=0.7)
    # ---- the wings ----
    module("Back")
    zs = NECK.z - 0.10; by = (ct_reach(_V((0, NECK.y + 0.02, zs)), _V((0, 1, 0)), 0.3) or 0.12) + NECK.y + 0.02
    for x in (-1, 1):
        v = lambda a, b, c: _V((x * a, by + b, zs + c))
        ct_wing(x, v(0.07, -0.01, 0.0), v(0.36, 0.16, 0.30), v(0.62, 0.20, 0.74), [v(1.02, 0.18, 0.18), v(0.86, 0.26, -0.28), v(0.58, 0.28, -0.52), v(0.30, 0.22, -0.58)], v(0.05, 0.02, -0.30), HIDE, WEB, r=0.030, claw=None, seed=2 + x)
    # ---- the seat colour: a mantle off one shoulder and the loincloth ----
    module("Accent")
    def loin(u, v): return ((u * 2 - 1) * (0.070 + 0.025 * v), fy - 0.034 - 0.050 * min(1, v * 2.2) - 0.012 * math.sin(u * 12) * min(1, v * 2), HIPS.z + 0.030 - 0.56 * v + (0.045 * (abs(2 * u - 1)) if v > 0.99 else 0))
    ct_sheet(loin, 10, 9, "accentcloth", None, thick=0.009, inward=(0, 0, 0.7), sharp=60)
    c0 = _V((0, NECK.y + 0.012, 0))   # a mantle wound twice round the neck, its end thrown back over the shoulder
    for z, rx, ry, r_, tilt in ((-0.040, 0.142, 0.130, 0.030, 0.10), (0.002, 0.118, 0.112, 0.026, -0.06)):
        loop = [c0 + _V((rx * math.sin(q), -ry * math.cos(q), NECK.z + z + tilt * rx * math.sin(q) - 0.030 * math.cos(q))) for q in (2 * math.pi * i / 20 for i in range(20))]
        ct_tube(loop + loop[:1], [r_ * (1 + 0.16 * math.sin(i * 2.3)) for i in range(20)] + [r_], "accentcloth", "chest", 10, 3, flat=1.25, bumps=lambda j, q: 1 + 0.13 * math.sin(q * 3 + j * 0.22))
    def tail(u, v): return (-0.085 + (u * 2 - 1) * (0.040 + 0.030 * v) - 0.03 * v, NECK.y + 0.150 + 0.045 * math.sin(math.pi * min(1, v * 1.6)) * 0.6 + 0.012 * math.sin(u * 11), NECK.z - 0.03 - 0.40 * v + (0.05 * abs(_nz.noise(_V((u * 6, 1, 1)))) if v > 0.99 else 0))
    ct_sheet(tail, 8, 8, "accentcloth", "chest", thick=0.009, inward=(0, 0, NECK.z - 0.2), sharp=60)


def shadow_hunter():
    # Shadow Hunter (32 mm; infiltrator): what stalks for the Court. Lean, in black leather bound close with straps; a beast's
    # long skull over its hood for a face, two cold lights in the sockets, branching antlers; a pelt over the shoulders; a cloak in the
    # seat colour that falls in two tails; a quiver of cold arrows on its back.
    ct_begin(hide="4a3e34", hided="1c1612", hidel="7a6a56", leather="2a211c", leatherd="120d0b", leatherl="4a3a2e", bone="b4a68a")
    LEATHER = None; STRAP, BONE, FUR, GHOST, IRON, DARK = ct_mat(ct_strap), ct_mat(ct_bone()), ct_mat(ct_fur()), ct_mat(ct_ghost), ct_mat(ct_plate()), ct_mat(ct_dark)
    def suit(p, n, ao, e):   # black leather: panels sewn down the limbs, bindings round shin and forearm, a laced breast
        C = CT_C; s = n.dot(PSX_LIGHT); sd, al, ad = psx_arm(p)
        c = C["leatherl"] if s > 0.68 else (C["leather"] if s > -0.1 else C["leatherd"]); arm = ad < 0.09 and al > 0.2
        if not arm and p.z > HIPS.z + 0.06 and p.y < 0:
            if abs(p.x) < 0.004: return C["ink"]
            if abs(p.x) < 0.030 and abs(abs(p.x) - 0.5 * ((p.z * 34) % 1.0) * 0.06) < 0.004: return psx_lit(C["hidel"], n, ao, p=p)
        z = al * 9 if arm else p.z * 24
        if (arm and al > 1.05) or p.z < HIPS.z - 0.46:
            q = (z + 0.35 * math.sin(p.x * 60 + p.y * 40)) % 1.0
            if q < 0.16: return C["ink"]
            return psx_lit(C["hide"] if q > 0.75 and s > 0 else C["hided"].lerp(C["hide"], 0.45), n, ao, p=p)
        if _nz.noise(p * 14) > 0.4: c = c.lerp(C["leatherd"], 0.6)
        if ao < 0.6: c = c.lerp(C["leatherd"], 0.6)
        return psx_lit(c, n, max(ao, 0.6), metal=True, p=p)
    LEATHER = ct_mat(suit)
    def pose(r):
        legs(r, L=(0.15, -0.20, 12), R=(-0.15, 0.17, 30), drop=0.05, heel={"R": 0.05})
        human.aim(r, "spine03", P(0.0, -0.10, 1.4)); human.aim(r, "neck01", P(0.0, -0.19, 1.60))
        human.reach(r, "L", P(0.33, 0.02, 1.12), P(0.35, -0.20, 0.96)); human.reach(r, "R", P(-0.33, 0.06, 1.12), P(-0.35, -0.12, 0.92))
    ct_man(pose, "male-young-averagemuscle-minweight", 7000, {"foot": LEATHER, "shin": LEATHER, "thigh": LEATHER, "torso": LEATHER, "hand": LEATHER}, lambda p, n, part: p + n * 0.006)
    J = JOINTS; G = GROUND; TOE = {"L": _V((0.2, -1, 0)).normalized(), "R": _V((-0.5, -1, 0)).normalized()}
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        kn, an, hip = J[f"lowerleg01.{s}"], J[f"foot.{s}"], J[f"upperleg01.{s}"]; el, wr = J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; toe = TOE[s]; lift_ = an.z - (0.085 if s == "L" else 0.085)
        ct_sabaton(_V((an.x, an.y, 0)), toe, LEATHER, f"lowerleg.{s}", w=0.045, long=0.18, high=0.095, lift=max(G, lift_) if s == "R" else G)
        ct_loft(ct_fitted(kn, an, [(0.80, -0.004), (0.80, 0.012), (0.90, 0.014), (0.90, -0.004)], 0.002, front=toe), STRAP, f"lowerleg.{s}")
        ct_loft(ct_fitted(kn, an, [(0.02, -0.01), (0.02, 0.012), (0.12, 0.014), (0.13, -0.004)], 0.002, front=toe), STRAP, f"lowerleg.{s}")
        d_, sd_, f_ = ct_frame(kn, an, toe); L_ = (an - kn).length
        def shin(u, v):   # a shin plate cut from a blade bone, bound on by the straps
            o = kn + d_ * (L_ * (-0.10 + 0.72 * v)); q = (u * 2 - 1) * 0.95 * (1 - 0.55 * v ** 2); w = sd_ * math.sin(q) + f_ * math.cos(q); return o + w * ((ct_reach(kn + d_ * max(0.02, L_ * (-0.10 + 0.72 * v)), w, 0.2) or 0.05) + 0.015)
        ct_sheet(shin, 6, 6, BONE, f"lowerleg.{s}", thick=0.009, inward=tuple(kn.lerp(an, 0.3)))
        ct_loft(ct_fitted(el, wr, [(0.35, -0.006), (0.35, 0.010), (0.60, 0.009), (0.92, 0.009), (0.93, -0.004)], 0.002, front=_V((x, 0.3, 0))), STRAP, f"lowerarm.{s}")
        ct_fist(s, LEATHER, f"lowerarm.{s}", 0.80, claws=ct_mat(ct_metal("horn")))
    module("Hip")   # two crossed belts, pouches, leather tails over the thighs
    for t0, tilt in ((0.055, 0.045), (0.075, -0.05)):
        ring = ct_fitted(_V((0, 0, HIPS.z - 0.02)), _V((0, 0, HIPS.z + 0.13)), [(t0 / 0.15, 0.002), (t0 / 0.15, 0.014), (t0 / 0.15 + 0.20, 0.014), (t0 / 0.15 + 0.20, 0.002)], 0.002, n=28)
        ct_loft([[p + Z3 * tilt * math.sin(2 * math.pi * i / 28) for i, p in enumerate(r)] for r in ring], STRAP, "pelvis")
    for a_, w, L in ((0, 0.075, 0.42), (32, 0.048, 0.25), (-32, 0.048, 0.28), (62, 0.052, 0.30), (98, 0.052, 0.36), (-62, 0.052, 0.34), (-98, 0.052, 0.28), (134, 0.052, 0.38), (-134, 0.052, 0.33), (180, 0.060, 0.40)):
        q = math.radians(a_); u_ = _V((math.sin(q), -math.cos(q), 0)); r = (ct_reach(_V((0, 0, HIPS.z + 0.02)), u_, 0.3) or 0.14) + 0.012; t = _V((-u_.y, u_.x, 0))
        ct_sheet(lambda u, v: u_ * (r + 0.050 * v ** 0.7) + t * ((u * 2 - 1) * w * (1.1 - 0.35 * v)) + Z3 * (HIPS.z + 0.045 - L * v * (1 - 0.18 * abs(2 * u - 1))), 4, 5, LEATHER, "pelvis" if abs(a_) > 150 or a_ == 0 else f"pelvis+upperleg.{'L' if a_ > 0 else 'R'}", thick=0.007, inward=(0, 0, HIPS.z - 0.2))
    for x, y in ((0.135, -0.075), (-0.150, 0.02)):
        u_ = _V((x, y, 0)).normalized(); r = (ct_reach(_V((0, 0, HIPS.z + 0.06)), u_, 0.3) or 0.14) + 0.036
        ct_block(u_ * r + Z3 * (HIPS.z + 0.035), (0.065, 0.036, 0.075), STRAP, "pelvis", ax=(_V((-u_.y, u_.x, 0)), u_, Z3)); ct_studs([(u_ * (r + 0.019) + Z3 * (HIPS.z + 0.045), u_)], BONE, "pelvis", 0.008)
    module("Chest")
    ct_neck(LEATHER, 0.050)
    ct_loft(ct_fitted(_V((0, 0.0, HIPS.z + 0.07)), NECK - _V((0, 0, 0.03)), [(0.0, 0.0), (0.0, 0.012), (0.25, 0.012), (0.5, 0.012), (0.75, 0.010), (0.95, 0.006)], 0.003, n=30, most=0.19, smooth=6), LEATHER, "chest")      # a jerkin
    ct_tube(ct_wound(_V((0, 0.0, HIPS.z + 0.14)), NECK - _V((0, 0, 0.06)), 0.5, 0.026, phase=2.2, n=20), [0.013] * 11, STRAP, "chest", 6, 2, flat=0.55)      # the quiver's strap, over the breast
    pts = []
    for j, (z, lean) in enumerate(((-0.105, 0.03), (-0.065, 0.02), (-0.025, 0.0), (0.012, -0.02))):   # the pelt: rows of locks from the shoulders to the neck
        k_ = 40 - 5 * j; c = _V((0, NECK.y + 0.02 - 0.0 * j, NECK.z + z))
        for i in range(k_):
            q = 2 * math.pi * (i + 0.5 * (j % 2)) / k_; u_ = _V((math.sin(q), -math.cos(q) * 0.9, 0)); r = min(ct_reach(c, u_, 0.3) or 0.12, 0.205 - 0.035 * j) + 0.012
            pts.append((c + u_ * r, (u_ + Z3 * 0.5).normalized(), (u_ * (0.5 - 0.1 * j) - Z3 * 0.85).normalized()))
    ct_tufts(pts, 0.085, 0.036, FUR, "chest")
    # ---- the head: a hood, and a stag's skull worn over it ----
    module("Helmet"); hc, X, U, F = ct_head(); F2 = (F * 0.86 - U * 0.5).normalized(); U2 = X.cross(F2); U2 = U2 if U2.dot(U) > 0 else -U2
    at = lambda f, u, a=0.0: hc + F2 * f + U2 * u + X * a
    ES = [(at(0.066, 0.048, x * 0.052), x) for x in (-1, 1)]
    def skull(p, n, ao, e, base=ct_bone()):
        C = CT_C
        for c, x in ES:
            q = p - c; r = math.sqrt((q.dot(F2) / 0.027) ** 2 + (q.dot(U2) / 0.020) ** 2)
            if q.dot(X) * x > -0.03:
                if r < 0.36: return (*(C["ghostl"] if r < 0.2 else C["ghost"]), 1.0)
                if r < 1.0: return C["ink"]
                if r < 1.22: return psx_lit(C["boned"], n, ao, p=p)
        q = p - hc; f, u, a = q.dot(F2), q.dot(U2), q.dot(X)
        if f > 0.162 and abs(abs(a) - 0.009) < 0.006 and u > -0.02: return C["ink"]                                  # the nostrils
        if abs(a) < 0.0016 and f > 0.02 or abs(u - 0.004 - 0.1 * abs(a)) < 0.0016 and f > 0.10: return C["boned"]       # its seams
        if f > 0.09 and u < -0.022 and (f * 85) % 1.0 < 0.25: return C["ink"]                                          # the teeth
        return base(p, n, ao, e)
    def ring(f, w, top_, bot, n=16): return [at(f, (top_ if math.sin(q) > 0 else bot) * abs(math.sin(q)) ** 0.8 * (1 if math.sin(q) > 0 else -1), w * math.copysign(abs(math.cos(q)) ** 0.8, math.cos(q))) for q in (2 * math.pi * i / n for i in range(n))]
    ct_loft([ring(-0.030, 0.060, 0.090, -0.01), ring(0.010, 0.077, 0.096, 0.012), ring(0.050, 0.071, 0.078, 0.022), ring(0.082, 0.052, 0.056, 0.030), ring(0.115, 0.039, 0.043, 0.032), ring(0.150, 0.031, 0.032, 0.030), ring(0.176, 0.027, 0.020, 0.024), ring(0.188, 0.014, 0.010, 0.012)], ct_mat(skull), None, sharp=55)
    ct_horn_ = lambda pts, r: ct_horn(pts, r, None, None, 7, 14, 3, colour="hide", power=0.65)
    for x in (-1, 1):   # antlers
        r0 = at(-0.005, 0.088, x * 0.045); v = lambda a, u, f, x=x, r0=r0: r0 + X * (x * a) + U * u + F * f
        beam = [v(0, -0.01, 0), v(0.045, 0.060, -0.045), v(0.115, 0.130, -0.075), v(0.150, 0.225, -0.040), v(0.130, 0.315, 0.020)]
        ct_horn_(beam, 0.021); ct_horn_([v(0.020, 0.030, -0.02), v(0.045, 0.050, 0.05), v(0.050, 0.110, 0.095)], 0.014)
        ct_horn_([v(0.100, 0.118, -0.070), v(0.175, 0.150, -0.055), v(0.215, 0.225, -0.030)], 0.0135); ct_horn_([v(0.146, 0.205, -0.050), v(0.200, 0.262, -0.055), v(0.215, 0.325, -0.030)], 0.0115)
        ct_tube([v(-0.004, -0.012, 0), v(0.004, 0.006, -0.004)], [0.028, 0.023], BONE, None, 8, 1)
    # ---- the quiver ----
    module("Back")
    y0 = NECK.y + 0.02 + (ct_reach(_V((0, NECK.y + 0.02, NECK.z - 0.16)), _V((0, 1, 0)), 0.3) or 0.11); qa, qb = _V((0.11, NECK.y + 0.300, NECK.z - 0.42)), _V((-0.085, NECK.y + 0.215, NECK.z + 0.02)); qd = (qb - qa).normalized()
    ct_turned(qa, qb, [(0, 0.030), (0.01, 0.040), (0.10, 0.045), (0.11, 0.049), (0.13, 0.049), (0.14, 0.046), ((qb - qa).length - 0.05, 0.053), ((qb - qa).length - 0.04, 0.060), ((qb - qa).length, 0.060), ((qb - qa).length - 0.002, 0.050), ((qb - qa).length - 0.05, 0.046)], STRAP, None, 14)
    for i, (a_, b_) in enumerate(((0.0, 0.0), (0.024, 0.012), (-0.022, 0.014), (0.010, -0.024), (-0.016, -0.018))):
        side = qd.cross(_V((0, 1, 0))).normalized(); o = qb + side * a_ + _V((0, 1, 0)) * b_; tip = o + qd * (0.115 + 0.02 * _nz.noise(_V((i * 1.7, 2, 2)))) + side * a_ * 0.5
        ct_tube([o - qd * 0.06, tip], [0.0045, 0.0045], GHOST, None, 5, 1)
        for h in range(3):
            w = (side * math.cos(h * 2.094 + i) + _V((0, 1, 0)) * math.sin(h * 2.094 + i)); ct_solid([tip - qd * 0.070, tip - qd * 0.058 + w * 0.020, tip - qd * 0.012 + w * 0.020, tip - qd * 0.004, tip - qd * 0.035 + side.cross(qd) * 0.002], [(0, 1, 2, 3), (0, 3, 2, 1)], GHOST, None, worn=False, flat=True)
    for t in (0.10, 0.34): o = qa + qd * t; ct_tube([o - _V((0, 0.03, 0)), o - _V((0, 0.115, 0))], [0.016, 0.022], STRAP, None, 6, 1)          # what holds it to the back
    # ---- the cloak and the hood, in the seat colour ----
    module("Accent")
    def cloak(sx):
        def P_(u, v):   # u from the outer edge to the middle of the back, where the two halves meet at the top; two tails
            q = math.radians(sx * (70 + (110 - 2.2 * min(1, v * 6)) * u)); c = _V((0, NECK.y + 0.015, 0)); z = NECK.z - 0.045 - v * (0.86 + 0.16 * math.sin(math.pi * u)) * (0.62 + 0.38 * u ** 0.7 if u < 0.6 else 0.94 - 0.55 * max(0, u - 0.75))
            if v > 0.99: z += 0.10 * abs(_nz.noise(_V((u * 6.1, sx * 3.0, 2))))
            r = 0.150 + 0.020 * v + 0.115 * v ** 1.3 + 0.013 * math.sin((1 - u) * 19) * min(1.0, v * 2 + 0.2); back = 0.10 * v
            return c + _V((math.sin(q) * r * 1.22, -math.cos(q) * r * 1.0 + back + 0.012, z))
        ct_sheet(P_, 14, 12, "accentcloth", None, thick=0.009, inward=(0, NECK.y, NECK.z - 0.3), sharp=60)
    cloak(1); cloak(-1)
    def hood(u, v):   # hoops from ear to ear, from over the brow round to the nape
        b_ = math.pi * u; ph = math.radians(52 - 172 * v); R = 0.152 - 0.012 * math.cos(2 * ph) + 0.006 * math.sin(v * 14); w = 0.106 + 0.010 * v
        return hc - U * 0.040 - F * 0.025 + X * (w * math.cos(b_)) + (U * math.cos(ph) + F * math.sin(ph) * 0.92) * (R * math.sin(b_) ** 0.8) - U * (0.055 * abs(math.cos(b_)) ** 3)
    ct_sheet(hood, 18, 12, "accentcloth", "head", thick=0.010, inward=tuple(hc - F * 0.03), sharp=60)
    ct_cowl(_V((0, NECK.y - 0.005, NECK.z)), (hc - NECK) * 1.0, [(0.035, 0.125, 0.120, 0.032, 0.012), (0.078, 0.104, 0.108, 0.026, -0.010)], "accentcloth")


def chain_fiend():
    # Chain Fiend (32 mm): a soul sold down the river, still in its irons. Gaunt and bent, wound in the chains that hold it: hooks
    # stand in its back, a spiked collar, shackles with their links hanging, an iron cage for a head with teeth of iron; rags in the seat colour.
    ct_begin(skin="a08c80", skind="5c403c", skinl="c8b4a4")
    CHAIN = ct_mat(ct_metal("chain")); CT_C.update(psx_palette(chain="55524e", chaind="241f1d", chainl="78736c"))
    SKIN, IRON, STRAP, FIRE = ct_mat(ct_flesh(blood=0.16, veins=1.5)), ct_mat(ct_plate(rust=0.34)), ct_mat(ct_strap), ct_mat(ct_glow())
    def pose(r):
        legs(r, L=(0.19, -0.18, 24), R=(-0.18, 0.16, 32), drop=0.10)
        human.aim(r, "spine03", P(0.0, -0.32, 1.34)); human.aim(r, "neck01", P(0.0, -0.50, 1.46))
        human.reach(r, "L", P(0.38, -0.16, 1.02), P(0.36, -0.42, 0.88)); human.reach(r, "R", P(-0.38, -0.12, 1.02), P(-0.38, -0.34, 0.82))
    def slops(p, n, ao, e, skin=ct_flesh(blood=0.16, veins=1.5), cloth=ct_cloth("leather", fold=40, dirt=0.8, low=GROUND)):   # what is left of its breeches
        knee = HIPS.z - 0.40 + 0.05 * math.sin(math.atan2(p.y, abs(p.x) - 0.17) * 5) + 0.05 * _nz.noise(p * 17)
        return CT_C["ink"] if abs(p.z - knee) < 0.004 else (cloth(p, n, ao, e) if p.z > knee else skin(p, n, ao, e))
    SLOPS = ct_mat(slops)
    def gaunt(p, n, part):
        if part == "arm": return p + n * 0.006
        return p + n * (0.004 if part == "leg" else 0.010 * sstep((p.z - HIPS.z - 0.16) / 0.12))
    ct_man(pose, "male-old-maxmuscle-minweight", 8000, {"foot": SKIN, "shin": SKIN, "thigh": SLOPS, "torso": SKIN, "hand": SKIN}, gaunt)
    J = JOINTS; G = GROUND; TOE = {"L": _V((0.42, -1, 0)).normalized(), "R": _V((-0.55, -1, 0)).normalized()}
    TU = (NECK - HIPS).normalized(); BK = TU.cross(_V((1, 0, 0))).normalized(); BK = BK if BK.y > 0 else -BK
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        kn, an, hip = J[f"lowerleg01.{s}"], J[f"foot.{s}"], J[f"upperleg01.{s}"]; sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; toe = TOE[s]
        ct_sabaton(_V((an.x, an.y, 0)), toe, SKIN, f"lowerleg.{s}", w=0.052, long=0.19, high=0.095, lift=G)
        for a, b, t, bone, r in ((kn, an, 0.80, f"lowerleg.{s}", 0.020), (el, wr, 0.78, f"lowerarm.{s}", 0.022), (sh, el, 0.55, f"upperarm.{s}", 0.016)):   # shackles: a band, its flange, bolts
            L = (b - a).length; dt = 0.022 / L * 1.4; f = ct_fitted(a, b, [(t - dt, -0.004), (t - dt, r), (t - dt * 0.6, r), (t - dt * 0.55, r - 0.007), (t + dt * 0.55, r - 0.007), (t + dt * 0.6, r), (t + dt, r), (t + dt, -0.004)], 0.002, n=18); ct_loft(f, IRON, bone)
            ct_studs([(f[3][i].lerp(f[4][i], 0.5), f[3][i] - a.lerp(b, t)) for i in range(0, 18, 3)], CHAIN, bone, 0.0085)
        ct_fist(s, SKIN, f"lowerarm.{s}", 1.0, claws=ct_mat(ct_metal("horn")))
        q = wr.lerp(el, 0.22) - Z3 * 0.055; ct_chain([q + Z3 * 0.012, q - Z3 * 0.09, q - Z3 * 0.19 + _V((x * 0.02, 0.02, 0))], 0.0085, CHAIN, f"lowerarm.{s}")      # links that hang from the wrist
        q = an + (kn - an) * 0.2 + _V((x * 0.055, 0.02, 0)); ct_chain([q, _V((q.x + x * 0.05, q.y + 0.07, G + 0.016)), _V((q.x + x * 0.08, q.y + 0.17, G + 0.014)), _V((q.x + x * 0.03, q.y + 0.25, G + 0.014))], 0.0085, CHAIN, f"lowerleg.{s}")
        ct_chain(ct_wound(hip.lerp(kn, 0.45), hip.lerp(kn, 0.85), 2, 0.011, n=14), 0.0085, CHAIN, f"upperleg.{s}")
        ct_chain(ct_wound(sh.lerp(el, 0.10), sh.lerp(el, 0.42), 1.6, 0.010, n=14), 0.0080, CHAIN, f"upperarm.{s}")
    module("Chest")
    a, b = HIPS + TU * 0.10, NECK - TU * 0.05
    ct_chain(ct_wound(a, b, 3.2, 0.013, n=20, phase=0.6, sway=0.03), 0.0105, CHAIN, "chest"); ct_chain(ct_wound(a + TU * 0.04, b - TU * 0.02, 2.2, 0.026, n=20, phase=3.4, sway=-0.075), 0.0105, CHAIN, "chest")
    ct_neck(SKIN, 0.062, 0.02)
    # the collar: iron, and spiked
    ax = (FACE_BOX["mid"] - NECK).normalized(); cr = NECK + ax * 0.008; ct_turned(cr - ax * 0.025, cr + ax * 0.03, [(0, 0.066), (0, 0.092), (0.012, 0.096), (0.045, 0.092), (0.055, 0.086), (0.055, 0.066)], IRON, "chest", 18)
    d, sd, f = ct_frame(cr, cr + ax)
    for i in range(9):
        u_ = sd * math.sin(2 * math.pi * i / 9 + 0.35) + f * math.cos(2 * math.pi * i / 9 + 0.35); ct_horn([cr + u_ * 0.085, cr + u_ * 0.12, cr + u_ * 0.155 + ax * 0.008], 0.014, CHAIN, "chest", 6, 2, 1)
    # hooks through the back, their chains drawn down to the belt
    for x, t in ((-1, 0.86), (1, 0.86), (-1, 0.62), (1, 0.62)):
        o = HIPS.lerp(NECK, t); u_ = (BK + _V((x * 0.62, 0, 0))).normalized(); q = o + u_ * (min(ct_reach(o, u_, 0.3) or 0.12, 0.2))
        ct_tube([q - u_ * 0.02 - TU * 0.03, q + u_ * 0.012 - TU * 0.035, q + u_ * 0.050 - TU * 0.01, q + u_ * 0.052 + TU * 0.03, q + u_ * 0.030 + TU * 0.055], [0.004, 0.010, 0.012, 0.011, 0.010], CHAIN, "chest", 7, 3)
        ct_tube([q + u_ * (0.030 + 0.016 * math.cos(k)) + TU * (0.068 + 0.016 * math.sin(k)) for k in (2 * math.pi * i / 8 for i in range(9))], [0.0055] * 9, CHAIN, "chest", 5, 1)
        e = HIPS + TU * 0.05 + (BK + _V((x * 0.75, 0, 0))).normalized() * 0.17
        ct_chain([q + u_ * 0.040 + TU * 0.070, q + u_ * 0.075 + TU * 0.02, q.lerp(e, 0.55) + u_ * 0.055, e], 0.0085, CHAIN, "chest")
    module("Hip")
    f = ct_fitted(_V((0, 0, HIPS.z - 0.02)), _V((0, 0, HIPS.z + 0.10)), [(0.35, 0.0), (0.35, 0.020), (0.80, 0.020), (0.80, 0.0)], 0.004, n=28); ct_loft(f, STRAP, "pelvis"); ct_studs([(f[1][i].lerp(f[2][i], 0.5), f[1][i] - _V((0, 0, f[1][i].z))) for i in range(0, 28, 2)], CHAIN, "pelvis", 0.010)
    # ---- the head: a riveted cage, barred over the eyes, with a jaw of iron teeth ----
    module("Helmet"); hc, X, U, F = ct_head()
    def cage(p, n, ao, e, base=ct_plate(rust=0.36)):
        q = p - hc; a, u, f = q.dot(X), q.dot(U), q.dot(F); C = CT_C; az = abs(a)
        if f > 0.0 and 0.002 < u < 0.046 and az < 0.074:   # the window, with bars across it
            if u < 0.007 or u > 0.041 or az > 0.069: return psx_lit(C["chainl"], n, ao, metal=True, p=p)
            if (az / 0.0225 + 0.5) % 1.0 < 0.30: return psx_lit(C["chain"], n, ao, metal=True, p=p)
            if abs(az - 0.034) < 0.0085 and abs(u - 0.024) < 0.0075: return (*(C["emberl"] if abs(u - 0.024) < 0.004 else C["ember"]), 1.0)
            return C["ink"]
        if (abs(az - 0.003) < 0.002 and f < 0) or abs(u - 0.058) < 0.002: return C["ink"]
        if abs(u - 0.069) < 0.007 and ((math.atan2(a, f) * 5) % 1.0) < 0.22: return psx_lit(C["chainl"], n, ao, metal=True, p=p)
        return base(p, n, ao, e)
    ct_skull(hc, X, U, F, [(-0.075, 0.050, 0.045, 0.075, 0), (-0.065, 0.077, 0.080, 0.098, 0), (-0.02, 0.086, 0.106, 0.112, 0), (0.05, 0.088, 0.110, 0.114, 0), (0.052, 0.094, 0.116, 0.120, 0), (0.084, 0.092, 0.114, 0.118, 0), (0.086, 0.084, 0.104, 0.108, 0), (0.118, 0.062, 0.078, 0.084, -0.004), (0.134, 0.026, 0.034, 0.036, -0.006)], ct_mat(cage), None, sharp=40)
    ct_tube([hc + U * 0.128, hc + U * 0.150], [0.012, 0.010], CHAIN, None, 8, 1); ct_tube([hc + U * (0.168 + 0.022 * math.sin(k)) + X * 0.022 * math.cos(k) for k in (2 * math.pi * i / 12 for i in range(13))], [0.0065] * 13, CHAIN, None, 6, 1)      # the ring it is led by
    def jaw(ang, up, r, k0=0.0):   # a half hoop round the front of the face, hinged at the ears
        return [hc + X * (math.sin(q) * (0.104 + k0)) + F * (math.cos(q) * r) + U * (up - 0.030 * math.cos(q) * ang) for q in (math.radians(-100 + 200 * i / 20) for i in range(21))]
    for ang, up, sgn in ((-0.1, -0.026, -1), (1.9, -0.052, 1)):
        h = jaw(ang, up, 0.150); ct_tube(h, [0.013] * 21, IRON, None, 7, 1, flat=1.3)
        for i in range(5, 16):
            o = h[i]; ct_horn([o - F * 0.002, o + U * 0.017 * sgn - F * 0.003, o + U * 0.036 * sgn - F * 0.010], 0.0105, CHAIN, None, 5, 2, 1)
    for x in (-1, 1): c = hc + X * (x * 0.090) - U * 0.038 - F * 0.022; ct_turned(c, c + X * x, [(0, 0.030), (0.022, 0.030), (0.028, 0.022), (0.032, 0.008)], CHAIN, None, 10)
    # ---- rags ----
    module("Accent")
    fy = -(ct_reach(_V((0, 0, HIPS.z + 0.045)), _V((0, -1, 0)), 0.3) or 0.13); by = ct_reach(_V((0, 0, HIPS.z + 0.045)), _V((0, 1, 0)), 0.3) or 0.13
    for sg, y0, w, L in ((-1, -fy, 0.105, 0.50), (1, by, 0.135, 0.62)):
        def rag(u, v, sg=sg, y0=y0, w=w, L=L):
            z = HIPS.z + 0.030 - L * v
            if v > 0.99: z += 0.17 * abs(_nz.noise(_V((u * 5.3, sg * 2.0, 5))))
            return ((u * 2 - 1) * (w + 0.035 * v), sg * (y0 + 0.030 + 0.065 * min(1, v * 2.0) + (0.07 * v if sg > 0 else 0.02 * v) + 0.013 * math.sin(u * 15 + sg) * min(1, v * 2) - 0.045 * (2 * u - 1) ** 2), z)
        ct_sheet(rag, 14, 9, "accentcloth", None, thick=0.008, inward=(0, 0, HIPS.z - 0.3), sharp=60)


def fallen_saint():
    # Fallen Saint (60 mm; three arms): a colossus thrown down from a cathedral's front and got up again. Pale stone skin split
    # over fire, a smooth stone face bound across the eyes with a nailed gilt band, the ring that stood behind its head broken and hung
    # with a wing's charred stumps; one great pauldron, a harness of iron, a long torn robe with the seat colour over it. The third arm
    # stands out from under its right shoulder.
    ct_begin(skin="a89f92", skind="4e4640", skinl="d4ccbc", cloth="3a2c28", clothd="1a1312", clothl="5a463e")
    def cracks(p, n):
        v = abs(_nz.noise(p * 4.6 + _V((2, 8, 5))) + 0.4 * _nz.noise(p * 13)); w = _nz.noise(p * 2.2 + _V((5, 5, 1))); C = CT_C
        if w > -0.10:
            if v < 0.011: return (*C["emberl"], 1.0)
            if v < 0.022: return (*C["ember"], 1.0)
            if v < 0.040: return C["emberd"].lerp(C["ink"], 0.6)
        elif v < 0.010: return C["skind"].lerp(C["ink"], 0.5)
        return None
    SKIN, PLATE, GOLD, STRAP, IRON = ct_mat(ct_flesh(veins=0, marks=cracks)), ct_mat(ct_plate(trim_="gold", etch=0.8)), ct_mat(ct_metal()), ct_mat(ct_strap), ct_mat(ct_plate(rust=0.25))
    ROBE, FEATHER, FIRE = ct_mat(ct_cloth(border="gold", dirt=0.9, low=0.15, fold=44)), ct_mat(ct_fur("char")), ct_mat(ct_glow())
    CT_C.update(psx_palette(char="2a2422", chard="0f0c0c", charl="5a4a40", chain="55524e", chaind="241f1d", chainl="78736c")); CHAIN = ct_mat(ct_metal("chain"))
    def pose(r):
        legs(r, L=(0.21, -0.12, 20), R=(-0.21, 0.14, 30), drop=0.03)
        human.aim(r, "spine03", P(0.0, -0.08, 1.4)); human.aim(r, "neck01", P(0.0, -0.13, 1.60))
        human.reach(r, "L", P(0.42, -0.02, 1.14), P(0.46, -0.24, 0.95)); human.reach(r, "R", P(-0.42, -0.02, 1.16), P(-0.46, -0.24, 1.02))
    def giant(p, n, part):
        if part == "arm": return p + n * 0.026
        if part == "leg": return p + n * 0.020
        k = sstep((p.z - 1.08) / 0.24); return _V((p.x * (1 + 0.20 * k), p.y * (1 + 0.22 * k), p.z)) + n * 0.010
    ct_man(pose, "male-young-maxmuscle-maxweight", 9000, {"foot": SKIN, "shin": SKIN, "thigh": SKIN, "torso": SKIN, "hand": SKIN}, giant)
    J = JOINTS; G = GROUND; TOE = {"L": _V((0.34, -1, 0)).normalized(), "R": _V((-0.5, -1, 0)).normalized()}
    module("Body")
    for s, x in (("L", 1), ("R", -1)):
        kn, an = J[f"lowerleg01.{s}"], J[f"foot.{s}"]; el, wr = J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; toe = TOE[s]
        ct_sabaton(_V((an.x, an.y, 0)), toe, SKIN, f"lowerleg.{s}", claw=False, w=0.070, long=0.215, high=0.120, lift=G)
        ct_loft(ct_fitted(kn, an, [(0.72, -0.004), (0.72, 0.020), (0.76, 0.022), (0.78, 0.014), (0.92, 0.014), (0.94, 0.022), (0.98, 0.020), (0.98, -0.004)], 0.002, front=toe), IRON, f"lowerleg.{s}")
        ct_loft(ct_fitted(el, wr, [(0.42, -0.004), (0.42, 0.016), (0.47, 0.018), (0.49, 0.010), (0.86, 0.010), (0.88, 0.020), (0.95, 0.020), (0.95, -0.004)], 0.002, front=_V((x, 0.3, 0))), PLATE if s == "L" else IRON, f"lowerarm.{s}")
        ct_fist(s, SKIN, f"lowerarm.{s}", 1.12)
        q = wr.lerp(el, 0.25) + _V((x * 0.055, 0, -0.02)); ct_chain([q, q - Z3 * 0.10, q - Z3 * 0.22], 0.011, CHAIN, f"lowerarm.{s}")
    # the third arm: from the ribs behind and below the right shoulder
    module("Limbs")
    S, E, W = _V((-0.17, 0.10, NECK.z - 0.27)), _V((-0.520, 0.200, NECK.z - 0.42)), _V((-0.640, -0.085, NECK.z - 0.27)); fd = (W - E).normalized()
    ct_tube([S + _V((0.08, -0.02, 0.02)), S.lerp(E, 0.12), S.lerp(E, 0.42) + Z3 * 0.012, S.lerp(E, 0.72), E - (E - S).normalized() * 0.012], [0.105, 0.098, 0.082, 0.070, 0.058], SKIN, "chest", 16, 5, bumps=lambda j, q: 1 + 0.09 * max(0, math.sin(q)) * math.sin(min(1, j / 14) * math.pi) + 0.05 * math.cos(3 * q))
    ct_tube([E + (E - W).normalized() * 0.03, E.lerp(W, 0.08), E.lerp(W, 0.35), E.lerp(W, 0.72), W + fd * 0.01], [0.045, 0.062, 0.070, 0.052, 0.041], SKIN, "chest", 16, 5, bumps=lambda j, q: 1 + 0.06 * math.cos(2 * q))
    d, sd, f = ct_frame(E, W, _V((-1, 0.2, 0))); L = (W - E).length
    ct_turned(E, W, [(0.50 * L, 0.05), (0.50 * L, 0.078), (0.55 * L, 0.080), (0.57 * L, 0.069), (0.86 * L, 0.060), (0.88 * L, 0.072), (0.95 * L, 0.070), (0.95 * L, 0.04)], IRON, "chest", 18, _V((-1, 0.2, 0)))
    JOINTS["wrist.T"] = W; FISTS["T"] = (W + fd * 0.045, fd); ct_fist("T", SKIN, "chest", 1.12); del FISTS["T"]; del JOINTS["wrist.T"]
    print("THIRD hand", tuple(W + fd * 0.045), "way", tuple(fd), "ground", G)     # (loadout.ts: where it holds what it holds)
    ct_loft([[S + _V((0.055, -0.01, 0.01)) - ((E - S).normalized() * t) * -1 + (ct_frame(S, E)[1] * math.sin(q) + ct_frame(S, E)[2] * math.cos(q)) * r for q in (2 * math.pi * i / 18 for i in range(18))] for t, r in ((0.0, 0.118), (0.02, 0.132), (0.055, 0.128), (0.06, 0.10))], IRON, "chest")     # an iron collar where it was let in
    # ---- the harness, the pauldron ----
    module("Chest"); ct_neck(SKIN, 0.082, 0.05)
    a, b = _V((0, 0.0, HIPS.z + 0.10)), NECK - _V((0, 0, 0.05))
    for ph in (2.45, -0.70):   # two straps crossing over the breast and the back
        pts = [p for p in ct_wound(a, b, 0.5, 0.012, n=36, phase=ph)]; ct_tube(pts, [0.030] * len(pts), STRAP, "chest", 6, 1, flat=0.30, up=None)
        ct_studs([(p + (p - _V((0, 0, p.z))).normalized() * 0.010, p - _V((0, 0, p.z))) for p in pts[1::2]], GOLD, "chest", 0.012)
    f_ = ct_fitted(_V((0, 0, HIPS.z - 0.01)), _V((0, 0, HIPS.z + 0.16)), [(0.20, 0.0), (0.20, 0.026), (0.32, 0.030), (0.68, 0.030), (0.80, 0.026), (0.80, 0.0)], 0.006, n=34, smooth=4); ct_loft(f_, PLATE, "pelvis")
    ct_studs([(f_[2][i].lerp(f_[3][i], 0.5) + (f_[2][i] - _V((0, 0, f_[2][i].z))).normalized() * 0.002, f_[2][i] - _V((0, 0, f_[2][i].z))) for i in range(0, 34, 2)], GOLD, "pelvis", 0.013)
    c = J["upperarm01.L"] + _V((0.004, 0, -0.015))
    for R, a0, a1, drop in ((0.140, 50, 142, 0.075), (0.152, 28, 122, 0.045), (0.164, 6, 102, 0.020), (0.180, -48, 78, 0.0)):
        def P_(u, v, R=R, a0=a0, a1=a1, drop=drop):
            a = math.radians(a0 + (a1 - a0) * v); y = (u * 2 - 1) * 1.34; r = R * (1 + 0.22 * max(0, v - 0.6)) + 0.016 * (1 - abs(2 * u - 1)) ** 2; return c + _V((math.sin(a) * math.cos(y) * r, math.sin(y) * R * 1.05, math.cos(a) * math.cos(y) * r - drop))
        _, _, g = ct_sheet(P_, 14, 5, PLATE, "chest+upperarm.L", thick=0.013, inward=c)
    q = g[1][7]; o = (q - c).normalized()                                                                # a little stone saint's niche: a gilt spire on the pauldron
    for k_, (dx, h_) in enumerate(((0, 0.20), (-0.045, 0.12), (0.045, 0.12))):
        b0 = g[1][7 + (3 if dx > 0 else (-3 if dx < 0 else 0))]; o0 = (b0 - c).normalized(); ct_turned(b0 - o0 * 0.02, b0 + Z3 * h_, [(0, 0.028), (0.03, 0.028), (0.035, 0.020), (h_ * 0.55, 0.017), (h_ * 0.58, 0.024), (h_ * 0.64, 0.020), (h_ + 0.015, 0.002)], GOLD, "chest+upperarm.L", 8)
    ct_loft(ct_fitted(J["upperarm01.R"], J["lowerarm01.R"], [(0.45, -0.004), (0.45, 0.014), (0.56, 0.014), (0.56, -0.004)], 0.002), IRON, "upperarm.R")
    # ---- the head ----
    module("Helmet"); hc, X, U, F = ct_head(); hc = hc + U * 0.012
    def face(p, n, ao, e, base=ct_flesh(veins=0, marks=cracks)):
        q = p - hc; a_, u, f = q.dot(X), q.dot(U), q.dot(F); az = abs(a_); C = CT_C
        if f > 0.02 and u < 0.0 and abs(az - 0.032 - 0.004 * math.sin(u * 90)) < 0.0055 * (1 + 0.5 * math.sin(u * 60)) and u > -0.105: return psx_lit(C["goldl"] if n.dot(PSX_LIGHT) > 0.1 else C["gold"], n, ao, metal=True, p=p)     # gilt run down from under the band
        return base(p, n, ao, e)
    ct_skull(hc, X, U, F, [(-0.125, 0.030, 0.076, 0.03, 0.006), (-0.108, 0.050, 0.092, 0.060, 0), (-0.06, 0.070, 0.100, 0.090, 0), (0.0, 0.080, 0.100, 0.106, 0), (0.05, 0.083, 0.098, 0.110, 0), (0.095, 0.070, 0.082, 0.096, -0.004), (0.122, 0.044, 0.052, 0.060, -0.008), (0.132, 0.016, 0.018, 0.02, -0.01)], ct_mat(face), None)
    ct_tube([hc + F * 0.094 + U * 0.030, hc + F * 0.116 - U * 0.026, hc + F * 0.104 - U * 0.040], [0.008, 0.015, 0.006], SKIN, None, 7, 3)
    band = [[hc + U * (u_ + 0.004 * math.cos(q)) + X * (r * 0.086 * math.sin(q)) + F * (r * (0.106 if math.cos(q) > 0 else 0.116) * math.cos(q)) for q in (2 * math.pi * i / 26 for i in range(26))] for u_, r in ((0.002, 0.95), (0.002, 1.05), (0.012, 1.08), (0.040, 1.08), (0.050, 1.05), (0.050, 0.95))]
    ct_loft(band, GOLD, None)
    for i in (0, 3, 6, 9, 13, 17, 20, 23): p0 = band[2][i].lerp(band[3][i], 0.5); o = (p0 - hc - U * 0.026).normalized(); ct_turned(p0 - o * 0.01, p0 + o, [(0, 0.007), (0.026, 0.006), (0.027, 0.013), (0.034, 0.011), (0.036, 0.003)], IRON, None, 7)      # nails through it
    # ---- the broken ring, and what is left of its wings ----
    module("Back")
    zc = hc.z + 0.03; yb = NECK.y + 0.235; ring = lambda r, y=0.0: [_V((math.sin(math.radians(t)) * r, yb + y, zc + math.cos(math.radians(t)) * r)) for t in range(-150, 101, 8)]
    for r, th, m in ((0.300, 0.021, GOLD), (0.232, 0.012, GOLD)): ct_tube(ring(r), [th * 0.6] + [th] * (len(ring(r)) - 2) + [th * 0.5], m, None, 8, 1)
    for t in range(-140, 100, 20):
        d_ = _V((math.sin(math.radians(t)), 0, math.cos(math.radians(t)))); o = _V((0, yb, zc)); ct_tube([o + d_ * 0.226, o + d_ * 0.305], [0.009, 0.009], GOLD, None, 6, 1); L_ = 0.115 if (t // 20) % 2 else 0.065
        ct_turned(o + d_ * 0.300, o + d_ * 0.5, [(0, 0.020), (0.02, 0.022), (L_, 0.002)], GOLD, None, 6)
    for x in (-0.09, 0.09): ct_tube([_V((x, NECK.y + 0.13, NECK.z - 0.10)), _V((x * 1.3, yb - 0.01, NECK.z - 0.02)), _V((x * 2.1, yb, zc - 0.215))], [0.020, 0.018, 0.016], IRON, None, 8, 4)     # two iron stays let into its back
    for x, k_ in ((1, 1.0), (-1, 0.62)):
        S_ = _V((0.085 * x, NECK.y + 0.13, NECK.z - 0.20)); E_ = S_ + _V((0.30 * x, 0.20, 0.20)) * k_; W_ = E_ + _V((0.30 * x, 0.06, -0.05)) * k_
        ct_tube([S_ - _V((0, 0.05, 0)), S_.lerp(E_, 0.5) + Z3 * 0.02, E_], [0.050, 0.042, 0.034], SKIN, None, 10, 4); ct_tube([E_ - (W_ - E_) * 0.08, E_.lerp(W_, 0.5), W_], [0.036, 0.028, 0.012], SKIN, None, 9, 4)
        n_ = 15 if x > 0 else 9
        for i in range(n_):   # charred quills, some snapped off
            t = (i + 0.5) / n_; b0 = S_.lerp(E_, 0.25 + 0.75 * t * 2) if t < 0.5 else E_.lerp(W_, (t - 0.5) * 2); L_ = (0.26 + 0.30 * math.sin(math.pi * (0.25 + 0.6 * t))) * (0.45 if i in (3, 8, 11) else 1.0) * (0.75 + 0.25 * k_); dn = (_V((x * (0.10 + 0.75 * t), 0.10, -1.0))).normalized(); sd_ = _V((0.95, 0.30 * x, x * 0.1 * t)).normalized(); w = 0.040
            ct_sheet(lambda u, v: b0 + dn * (L_ * v) + sd_ * ((u * 2 - 1) * w * (0.55 + 0.75 * math.sin(math.pi * min(1, v * 0.9 + 0.05))) * (1 - 0.55 * v ** 4)) + _V((0, 0.018 * (1 - (2 * u - 1) ** 2) + 0.010 * (i % 3) + 0.05 * v * v, -0.02 * (1 - abs(2 * u - 1)) * (v > 0.99))), 2, 5, FEATHER, None, thick=0.006, sharp=70, inward=None)
    # ---- the robe, and the seat colour over it ----
    module("Robe")
    AR = [[0.0] * 53 for _ in range(13)]
    for j in range(13):
        for i in range(53): q_ = math.radians(34 + 292 * i / 52); AR[j][i] = max(ct_outer(q_, HIPS.z + 0.075 - (HIPS.z - G - 0.10) * j / 12, (0, 0), 0.026), (AR[j - 1][i] + 0.007) if j else 0.0)
    for _ in range(3): AR = [[max(r_[i] * 0.97, (r_[max(i - 1, 0)] + 2 * r_[i] + r_[min(i + 1, 52)]) / 4) for i in range(53)] for r_ in AR]
    def robe(u, v):
        q = math.radians(34 + 292 * u); r = AR[int(round(v * 12))][int(round(u * 52))] + 0.017 * (1 + math.sin(u * 52)) * min(1, v * 1.5 + 0.1)
        z = HIPS.z + 0.075 - (HIPS.z - G - 0.10) * v
        if v > 0.99: z += 0.20 * abs(_nz.noise(_V((u * 9, 1.5, 7))))
        return (math.sin(q) * r, -math.cos(q) * r, z)
    ct_sheet(robe, 52, 12, ROBE, None, thick=0.012, inward=(0, 0, HIPS.z - 0.3), sharp=60)
    module("Accent")
    fy = -(ct_reach(_V((0, 0, HIPS.z + 0.05)), _V((0, -1, 0)), 0.35) or 0.16)
    def tab(u, v): return ((u * 2 - 1) * (0.115 + 0.03 * v), fy - 0.048 - 0.075 * min(1, v * 2) + 0.014 * math.sin(u * 15) * min(1, v * 2) + 0.05 * (2 * u - 1) ** 2, HIPS.z + 0.03 - 0.74 * v + (0.14 * abs(_nz.noise(_V((u * 5, 9, 2)))) if v > 0.99 else 0))
    ct_sheet(tab, 14, 10, "accentcloth", None, thick=0.011, inward=(0, 0, HIPS.z - 0.3), sharp=60)
    base_ = ct_wound(a, b - Z3 * 0.02, 0.5, 0.030, n=40, phase=-0.65)         # a sash from the left hip over the right shoulder, falling behind
    d2 = _V((0, 0, 1)); ct_sheet(lambda u, v: base_[min(20, int(round(v * 20)))] + d2 * ((u - 0.5) * 0.15) + (base_[min(20, int(round(v * 20)))] - _V((0, 0, base_[min(20, int(round(v * 20)))].z))).normalized() * (0.010 * math.sin(u * 13)), 7, 20, "accentcloth", "chest", thick=0.011, inward=(0, 0, HIPS.z + 0.3), sharp=60)


def sorcerer():
    # Sorcerer (50 mm; flies): the Court's voice. Nothing stands under its robes: they end in rags over empty air. A tall fan of
    # a collar ribbed with bone, a hood with only embers in it, a crown of horns with candles burning on them, sleeves like bells, long
    # hands, a chained book; two worn wings folded down its back like a mantle; the collar's lining and the stole in the seat colour.
    ct_begin(cloth="241c2c", clothd="0f0b14", clothl="42364e", skin="6e6468", skind="332a2e", skinl="968c8c", web="3a2634", webd="180e16", webl="5e4250")
    J = ct_joints((0.165, 0.02, 1.50), (0.315, 0.06, 1.24), (0.335, -0.20, 1.12), (0.085, 0.0, 1.00), (0.095, -0.03, 0.62), (0.095, 0.05, 0.20), (0, 0.0, 1.60), (0, -0.05, 1.92))
    def runes(p, n, ao, e):   # a hem of gilt signs: plain strokes, no letters
        a = math.atan2(p.x, -(p.y - 0.02)) * 9; h = p.z
        for z0 in (0.98 - 0.0,):
            if abs(h - z0) < 0.0: return None
        return None
    ROBE, UNDER, GOLD, BONE, SKIN, STRAP = ct_mat(ct_cloth(border="gold", fold=50, dirt=0.0)), ct_mat(ct_cloth("web", fold=70, dirt=0.0)), ct_mat(ct_metal()), ct_mat(ct_bone()), ct_mat(ct_flesh()), ct_mat(ct_strap)
    WEB, FIRE, DARK, WAX = ct_mat(ct_web), ct_mat(ct_glow(1.8)), ct_mat(ct_dark), ct_mat(ct_bone("marble")); HIDE = ct_mat(ct_flesh("web", veins=0))
    # ---- the robes ----
    module("Robe")
    def bell(q0, q1, z0, z1, r0, r1, r2, folds, seed, back, amp=0.020, rag=0.24):   # out from the waist (r0) to its widest (r1), then in again to its rags (r2)
        def P_(u, v):
            q = math.radians(q0 + (q1 - q0) * u); r = r0 + (r1 - r0) * sstep(v / 0.62) if v < 0.62 else r1 + (r2 - r1) * ((v - 0.62) / 0.38) ** 1.3
            r += amp * math.sin(q * folds + 1.4 * math.sin(v * 5 + seed)) * min(1, 0.15 + v * 1.4); z = z0 + (z1 - z0) * v
            if v > 0.99: z += rag * max(0.0, _nz.noise(_V((math.sin(q) * 4.3, math.cos(q) * 4.3, seed))) + 0.35)
            return (math.sin(q) * r * 1.06, -math.cos(q) * r + back * v ** 2.2, z)
        return P_
    ct_sheet(bell(-180, 180, 1.05, 0.0, 0.125, 0.215, 0.105, 9, 3.0, 0.34, 0.020, 0.34), 64, 14, UNDER, None, thick=0.010, inward=(0, 0, 0.6), sharp=60)
    ct_sheet(bell(24, 336, 1.09, 0.20, 0.150, 0.265, 0.235, 9, 7.0, 0.25, 0.026, 0.30), 60, 13, ROBE, None, thick=0.012, inward=(0, 0, 0.7), sharp=60)
    ct_sheet(bell(40, 320, 1.10, 0.60, 0.165, 0.262, 0.300, 9, 7.0, 0.08, 0.026, 0.16), 60, 8, ROBE, None, thick=0.012, inward=(0, 0, 0.9), sharp=60)
    ct_sheet(lambda u, v: ((u * 2 - 1) * (0.135 + 0.05 * v), 0.155 + 0.115 * v ** 1.2 + 0.016 * math.sin(u * 17) * min(1, v * 2 + 0.1) - 0.05 * (2 * u - 1) ** 2, 1.50 - 0.80 * v + (0.16 * abs(_nz.noise(_V((u * 6, 2, 2)))) if v > 0.99 else 0)), 16, 10, ROBE, "chest", thick=0.010, inward=(0, 0, 1.1), sharp=60)     # a half cape between the wings
    module("Body")
    ct_loft([ct_hoop(z, w, yf, yb, cy=cy, sq=0.95) for z, w, yf, yb, cy in ((1.00, 0.135, 0.105, 0.11, 0.0), (1.10, 0.140, 0.112, 0.115, 0.0), (1.22, 0.150, 0.118, 0.120, 0.0), (1.36, 0.180, 0.130, 0.130, 0.0), (1.47, 0.190, 0.125, 0.130, 0.01), (1.55, 0.150, 0.100, 0.115, 0.01), (1.61, 0.085, 0.075, 0.085, 0.0))], ROBE, "chest", sharp=60)
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; d = (wr - el).normalized()
        ct_tube([sh + _V((-0.05 * x, 0, 0.03)), sh + _V((0.012 * x, 0, 0.0)), sh.lerp(el, 0.5), el], [0.075, 0.086, 0.074, 0.072], ROBE, f"upperarm.{s}", 14, 4, bumps=lambda j, q: 1 + 0.05 * math.sin(q * 5 + j * 0.5))
        def sleeve(u, v, k=1.0):   # opens like a bell and hangs from the wrist
            q = 2 * math.pi * u; o = el.lerp(wr, -0.10 + 0.98 * v); sd = d.cross(Z3).normalized(); up = sd.cross(d); r = (0.066 + 0.060 * v ** 1.7) * k * (1 + 0.07 * math.sin(q * 6 + v * 3) * v)
            hang = max(0.0, -math.cos(q)) ** 1.5 * 0.20 * v ** 2.2
            return o + sd * (math.sin(q) * r) + up * (math.cos(q) * r) - Z3 * hang - d * (0.05 * max(0.0, math.cos(q)) * v)
        ct_sheet(sleeve, 24, 8, ROBE, f"lowerarm.{s}", thick=0.009, inward=tuple(el.lerp(wr, 0.5)), sharp=60)
        ct_tube([el, el.lerp(wr, 0.5), wr + d * 0.01], [0.034, 0.032, 0.024], SKIN, f"lowerarm.{s}", 10, 3)
        ct_fist(s, SKIN, f"lowerarm.{s}", 0.86, claws=ct_mat(ct_metal("horn")))
        for t in (0.80, 0.90): ct_bead([el.lerp(wr, t) + (d.cross(Z3).normalized() * math.sin(q) + d.cross(Z3).normalized().cross(d) * math.cos(q)) * 0.032 for q in (2 * math.pi * i / 12 for i in range(12))], 0.0065, GOLD, f"lowerarm.{s}")
    # ---- a wide sash, its knots, the book ----
    module("Hip")
    for i, (z, r) in enumerate(((1.045, 0.153), (1.080, 0.156), (1.115, 0.153))): ct_tube([_V((math.sin(q) * r * 1.02, -math.cos(q) * r * 0.82, z + 0.012 * math.sin(q * 2 + i))) for q in (2 * math.pi * k / 20 for k in range(21))], [0.021] * 21, STRAP, "pelvis", 8, 2, flat=1.1)
    ct_chain([_V((0.150, -0.075, 1.09)), _V((0.255, -0.090, 0.99)), _V((0.285, -0.085, 0.905))], 0.0080, GOLD, "pelvis"); ct_chain([_V((0.165, 0.060, 1.09)), _V((0.265, 0.050, 0.99)), _V((0.290, 0.030, 0.905))], 0.0080, GOLD, "pelvis")
    o = _V((0.300, -0.030, 0.815)); ax = (_V((0, -1, 0)), _V((1, 0, 0.12)).normalized(), _V((0, -1, 0)).cross(_V((1, 0, 0.12)).normalized()))
    ct_block(o, (0.150, 0.046, 0.190), WAX, "pelvis", ax=ax, bevel=0.006)
    for sg in (-1, 1): ct_block(o + ax[1] * 0.028 * sg, (0.164, 0.012, 0.206), STRAP, "pelvis", ax=ax, bevel=0.005)
    for a_ in (-1, 1):
        for b_ in (-1, 1): ct_block(o + ax[1] * 0.034 + ax[0] * 0.066 * a_ + ax[2] * 0.087 * b_, (0.036, 0.008, 0.036), GOLD, "pelvis", ax=ax, bevel=0.003)
    ct_turned(o + ax[1] * 0.030, o + ax[1] * 0.06, [(0, 0.034), (0.010, 0.034), (0.014, 0.026), (0.010, 0.020)], GOLD, "pelvis", 12, Z3); sphere(tuple(o + ax[1] * 0.038), 0.017, FIRE, seg=8, rings=6); ride(bpy.context.object, "pelvis")
    # ---- the collar and the breast ----
    module("Chest"); ct_tube([NECK - Z3 * 0.05, NECK + _V((0, -0.015, 0.06)), NECK + _V((0, -0.025, 0.14))], [0.060, 0.044, 0.044], SKIN, "chest+head", 10, 3)
    cc = _V((0, 0.045, 1.53))
    def fan(u, v, off=0.0):   # an upright fan from shoulder to shoulder behind the head, flaring back
        a = math.radians(-112 + 224 * u); k = 0.105 + (0.285 + 0.035 * abs(math.cos(a * 3.5))) * v; y = 0.045 + 0.13 * v ** 1.3 - 0.13 * abs(math.sin(a)) ** 2 * (1 - 0.2 * v) - off
        return (math.sin(a) * k * 1.0, cc.y + y, cc.z + math.cos(a) * k * 0.98 + 0.05 * v)
    ct_sheet(lambda u, v: fan(u, v, 0.0), 28, 6, ROBE, "chest", thick=0.010, inward=(0, -0.2, 1.65), sharp=60)
    for i in range(8):   # its ribs
        u = i / 7; ct_tube([_V(fan(u, v, -0.012)) for v in (0.0, 0.35, 0.7, 1.0, 1.13)], [0.015, 0.012, 0.010, 0.008, 0.002], BONE, "chest", 6, 3)
    for z, x, r in ((1.44, 0, 0.030),): c = _V((x, -0.128, z)); ct_turned(c, c + _V((0, -1, 0)), [(-0.01, r), (0.010, r), (0.016, r * 0.8), (0.010, r * 0.62)], GOLD, "chest", 14, Z3); sphere(tuple(c + _V((0, -0.010, 0))), r * 0.55, FIRE, seg=8, rings=6); ride(bpy.context.object, "chest")
    for x in (-1, 1): ct_chain([_V((x * 0.150, -0.075, 1.52)), _V((x * 0.090, -0.128, 1.47)), _V((x * 0.032, -0.140, 1.442))], 0.0075, GOLD, "chest")
    # ---- the hood and the crown ----
    module("Helmet"); hc = _V((0, -0.035, 1.765)); X, U, F = _V((1, 0, 0)), _V((0, 0.05, 1)).normalized(), _V((0, -1, 0.05)).normalized()
    def void(p, n, ao, e):
        q = p - hc; C = CT_C
        for x, u, r in ((0.026, 0.008, 0.0095), (0.040, 0.030, 0.0060), (0.018, -0.014, 0.0050)):
            d_ = math.hypot(abs(q.x) - x, (q.dot(U) - u) * 1.6)
            if q.dot(F) > 0 and d_ < r: return (*(C["emberl"] if d_ < r * 0.6 else C["ember"]), 1.0)
        return C["soot"]
    ct_skull(hc, X, U, F, [(-0.11, 0.030, 0.045, 0.05, 0), (-0.06, 0.060, 0.074, 0.08, 0), (0.0, 0.070, 0.082, 0.09, 0), (0.06, 0.062, 0.070, 0.085, 0), (0.10, 0.030, 0.036, 0.045, 0)], ct_mat(void), None)
    def hood(u, v):
        b_ = math.pi * u; ph = math.radians(60 - 185 * v); R = 0.128 + 0.016 * math.cos(ph) ** 2 + 0.030 * max(0, math.cos(ph - 0.5)) ** 8 + 0.004 * math.sin(v * 14); w = 0.092 + 0.022 * v
        return hc - U * 0.045 - F * 0.012 + X * (w * math.cos(b_)) + (U * math.cos(ph) + F * math.sin(ph) * 0.92) * (R * math.sin(b_) ** 0.75) - U * (0.085 * abs(math.cos(b_)) ** 3)
    ct_sheet(hood, 20, 14, ROBE, None, thick=0.011, inward=tuple(hc - F * 0.02), sharp=60)
    crown = [hc + U * (0.086 + 0.018 * math.cos(q)) + X * (0.098 * math.sin(q)) + F * (0.106 * math.cos(q) - 0.026) for q in (2 * math.pi * i / 22 for i in range(22))]
    ct_bead(crown, 0.0120, GOLD, None, sides=6)
    for i, tall in ((3, 0.10), (19, 0.10), (5, 0.20), (17, 0.20), (8, 0.13), (14, 0.13)):   # horns: the middle pair tall and swept back, a candle on each of the others
        q = crown[i]; o = (q - hc - U * 0.086); o = o.normalized()
        if tall > 0.15: ct_horn([q - U * 0.01, q + o * 0.075 + U * 0.075, q + o * 0.110 + U * 0.185 - F * 0.02, q + o * 0.070 + U * 0.300 - F * 0.070], 0.023, None, None, 8, 16, 4)
        else:
            t = q + U * tall * 0.55 + o * 0.045; ct_horn([q - U * 0.01, q + o * 0.035 + U * 0.020, t], 0.014, None, None, 7, 6, 3, tip=0.009)
            ct_turned(t - Z3 * 0.006, t + Z3, [(0, 0.018), (0.008, 0.021), (0.010, 0.0135), (tall * 0.5, 0.0125), (tall * 0.5 + 0.006, 0.006)], WAX, None, 9); f0 = t + Z3 * (tall * 0.5)
            ct_turned(f0, f0 + Z3, [(0.0, 0.003), (0.012, 0.0095), (0.024, 0.007), (0.046, 0.001)], FIRE, None, 7)
    # ---- the wings, folded ----
    module("Back")
    for x in (-1, 1):
        v = lambda a, b, c: _V((x * a, 0.15 + b, 1.42 + c)); ct_wing(x, v(0.06, -0.02, 0.0), v(0.25, 0.12, 0.24), v(0.40, 0.13, 0.52), [v(0.66, 0.16, -0.12), v(0.58, 0.22, -0.52), v(0.42, 0.26, -0.80), v(0.24, 0.24, -0.86)], v(0.06, 0.05, -0.38), HIDE, WEB, r=0.024, claw=None, seed=8 + x, sag=0.30, ragged=0.16, billow=0.06, rows=12)
    # ---- the seat colour ----
    module("Accent")
    ct_sheet(lambda u, v: fan(0.03 + 0.94 * u, 0.04 + 0.90 * v, 0.020), 26, 6, "accentcloth", "chest", thick=0.006, inward=(0, 0.6, 1.65), sharp=60)
    def stole(u, v):
        w = 0.052 + 0.030 * v; z = 1.050 - 0.78 * v; y = -0.150 - 0.105 * math.sin(min(1.0, v * 1.25) * 1.57) + 0.05 * v ** 3 + 0.010 * math.sin(u * 11) * min(1, v * 2)
        return ((u * 2 - 1) * w, y, z + (0.07 * abs(2 * u - 1) if v > 0.99 else 0))
    ct_sheet(stole, 8, 11, "accentcloth", None, thick=0.010, inward=(0, 0, 0.7), sharp=60)
    for x in (-1, 1):
        ct_sheet(lambda u, v: (x * (0.150 - 0.105 * v ** 0.8 + (u - 0.5) * 0.062), -0.062 - 0.080 * min(1, v * 1.8) + 0.012 * max(0, v - 0.6) + 0.02 * abs(x * (u - 0.5)) * 0, 1.555 - 0.49 * v), 4, 8, "accentcloth", "chest", thick=0.009, inward=(0, 0.05, 1.3), sharp=60)


def pit_locust():
    # Pit Locust (oval base; flies): a war-beast out of the smoke. A locust the size of a horse in black plate, a scorpion's tail
    # over it, two pairs of smoky wings; its face a smooth porcelain mask, a woman's hair blowing behind, a crown of beaten gold;
    # under the mask, the jaws. A caparison in the seat colour, with a gilt hem.
    ct_begin(skin="4a3a2a", skind="1c1410", skinl="7a6244", web="6a5238", webd="2a1e14", webl="a08454", hide="241a16", hided="0c0808", hidel="4a362a", marble="c4bcae", marbled="7c7268", marblel="ece6d8")
    J = ct_joints((0.150, -0.44, 0.70), (0.400, -0.66, 0.84), (0.400, -0.86, 0.16), (0.155, 0.06, 0.66), (0.360, 0.52, 1.02), (0.430, 0.40, 0.03), (0, -0.52, 0.86), (0, -0.78, 1.10))
    global HIPS; HIPS = _V((0, 0.10, 0.68)); RIG_PTS["hips"] = HIPS.copy()
    def shell(p, n, ao, e, base=ct_flesh(veins=0)):   # a hard shell: banded, pitted, pale along each edge
        C = CT_C
        if e < 0.006: return psx_lit(C["skinl"], n, ao, metal=True, p=p)
        if e < 0.012: return C["ink"]
        g = _nz.noise(p * 30); s = n.dot(PSX_LIGHT); c = C["skinl"].lerp(C["skin"], 0.5) if s > 0.55 else (C["skin"] if s > -0.15 else C["skind"])
        if g > 0.42: c = C["skind"]
        if abs(_nz.noise(_V((p.x * 6, p.y * 20, p.z * 6)))) < 0.03: c = c.lerp(C["skind"], 0.6)
        return psx_lit(c, n, max(ao, 0.55), metal=True, p=p)
    SHELL, PLATE, GOLD, IRON, FIRE = ct_mat(shell), ct_mat(ct_plate(trim_="gold", mud=0.0)), ct_mat(ct_metal()), ct_mat(ct_plate()), ct_mat(ct_glow())
    SOFT, HAIR, WEB = ct_mat(ct_flesh("skin", veins=0)), ct_mat(ct_fur()), ct_mat(ct_web); CLAW = ct_mat(ct_metal("horn"))
    up = Z3
    def oval(y, z, w, h, tilt=0.0, n=22, low=0.85): return [_V((w * math.sin(q), y + tilt * h * math.cos(q), z + h * math.cos(q) * (1 if math.cos(q) > 0 else low))) for q in (2 * math.pi * i / n for i in range(n))]
    module("Body")
    ct_loft([oval(-0.62, 0.78, 0.10, 0.11), oval(-0.52, 0.77, 0.17, 0.18), oval(-0.36, 0.74, 0.20, 0.21), oval(-0.10, 0.71, 0.19, 0.20), oval(0.12, 0.69, 0.16, 0.17)], SOFT, "chest", sharp=60)
    # the hind body: rings that lie one over the next, tapering up into the tail
    seg = [(0.06, 0.690, 0.185, 0.185), (0.19, 0.675, 0.180, 0.180), (0.32, 0.665, 0.168, 0.168), (0.45, 0.668, 0.150, 0.150), (0.57, 0.690, 0.128, 0.128), (0.68, 0.735, 0.106, 0.106)]
    for i, (y, z, w, h) in enumerate(seg):
        ct_loft([oval(y - 0.02, z, w * 0.80, h * 0.80), oval(y - 0.012, z, w * 1.00, h * 1.0, 0.10), oval(y + 0.06, z, w * 1.03, h * 1.03, 0.12), oval(y + 0.125, z + 0.004 * i, w * 1.04, h * 1.04, 0.14), oval(y + 0.128, z + 0.004 * i, w * 0.86, h * 0.86, 0.14)], SHELL, "pelvis", sharp=40)
        for x in (-1, 1): ct_horn([_V((x * w * 0.90, y + 0.08, z - h * 0.35)), _V((x * w * 1.25, y + 0.12, z - h * 0.55)), _V((x * w * 1.30, y + 0.17, z - h * 0.95))], 0.017, None, "pelvis", 6, 4, 3)
    module("Tail")
    path = ct_line([_V((0, 0.78, 0.765)), _V((0, 0.96, 0.90)), _V((0, 1.02, 1.12)), _V((0, 0.92, 1.33)), _V((0, 0.72, 1.45)), _V((0, 0.52, 1.46))], 2)
    for i, (a, b) in enumerate(zip(path, path[1:])):
        r = 0.088 - 0.0042 * i; L = (b - a).length; ct_turned(a, b, [(-0.01, r * 0.62), (0.004, r * 0.86), (L * 0.45, r), (L * 0.88, r * 1.10), (L * 0.92, r * 0.80)], SHELL, "pelvis", 14, _V((0, -0.5, -1)), sharp=36)
        d, s_, f_ = ct_frame(a, b, _V((0, -1, 0.3))); o = -f_; q = a + d * L * 0.7 + o * r * 0.9; ct_horn([q, q + o * 0.05 + d * 0.01, q + o * 0.075 + d * 0.045], 0.015, None, "pelvis", 6, 3, 3)
    T_ = path[-1]; ct_tube([T_ + _V((0, 0.02, 0)), T_ + _V((0, -0.05, 0.005)), T_ + _V((0, -0.13, -0.02)), T_ + _V((0, -0.19, -0.075))], [0.045, 0.082, 0.070, 0.030], SHELL, "pelvis", 12, 4)      # the bulb and its sting
    ct_horn([T_ + _V((0, -0.165, -0.045)), T_ + _V((0, -0.245, -0.12)), T_ + _V((0, -0.265, -0.225)), T_ + _V((0, -0.225, -0.315))], 0.034, CLAW, "pelvis", 8, 4)
    # ---- legs ----
    module("Limbs")
    def leg(pts, radii, bones, spikes, x, foot=True):
        for (a, b), (r0, r1), bn in zip(zip(pts, pts[1:]), radii, bones):
            L = (b - a).length; ct_turned(a, b, [(-0.01, r0 * 0.6), (0.02, r0 * 0.9), (L * 0.22, r0 * 1.12), (L * 0.6, (r0 + r1) / 2), (L - 0.02, r1), (L + 0.005, r1 * 0.7)], SHELL, bn, 12, _V((x, 0, 0.2)), wide=0.86)
            sphere(tuple(b), r1 * 1.02, SOFT, seg=8, rings=6); ride(bpy.context.object, bn)
        a, b = pts[-2], pts[-1]; d, sd, f = ct_frame(a, b, _V((0, 1, 0.2)))
        for t in spikes: q = a.lerp(b, t); r = radii[-1][0] * 0.8; ct_horn([q + f * r * 0.6, q + f * (r + 0.045) + d * 0.02, q + f * (r + 0.060) + d * 0.055], 0.0105, None, bones[-1], 5, 2, 2)
        if foot:
            for k in (-1, 0, 1): o = _V((x * 0.25 + 0.45 * k, -1, 0)).normalized(); ct_horn([b + Z3 * 0.012, b + o * 0.05 + Z3 * 0.030, b + o * 0.105 - Z3 * (b.z - 0.004)], 0.017, CLAW, bones[-1], 6, 3, 3)
    for s, x in (("L", 1), ("R", -1)):
        h, k, f = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]
        ct_tube([h + _V((-0.03 * x, -0.02, 0)), h.lerp(k, 0.18), h.lerp(k, 0.45), h.lerp(k, 0.8), k], [0.075, 0.108, 0.088, 0.046, 0.044], SHELL, f"upperleg.{s}", 14, 4, flat=1.35)       # the great thigh
        d, sd, f_ = ct_frame(h, k, _V((0, 0, 1)))
        for t in (0.35, 0.5, 0.65, 0.8): q = h.lerp(k, t) + f_ * (0.115 - 0.09 * t); ct_horn([q, q + f_ * 0.035 + d * 0.01, q + f_ * 0.05 + d * 0.035], 0.013, None, f"upperleg.{s}", 5, 2, 2)
        leg([k, f], [(0.040, 0.024)], [f"lowerleg.{s}"], (0.3, 0.42, 0.54, 0.66, 0.78), x)
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]
        leg([sh, el, wr], [(0.058, 0.040), (0.042, 0.026)], [f"upperarm.{s}", f"lowerarm.{s}"], (0.35, 0.5, 0.65), x, foot=False)
        for k_ in (-1, 1): d = (wr - el).normalized(); o = _V((0.6 * k_, -1, 0)).normalized(); ct_horn([wr, wr + d * 0.07 + o * 0.03, wr + d * 0.14 + o * 0.015], 0.022, CLAW, f"lowerarm.{s}", 7, 3, 3)
        leg([_V((x * 0.170, -0.18, 0.66)), _V((x * 0.460, -0.12, 0.86)), _V((x * 0.560, -0.22, 0.04))], [(0.054, 0.038), (0.040, 0.024)], ["chest", "chest"], (0.35, 0.5, 0.65), x)
    # ---- plate on the breast ----
    module("Chest")
    for i, (y, z, w, h) in enumerate(((-0.58, 0.775, 0.185, 0.185), (-0.44, 0.760, 0.215, 0.215))):
        def P_(u, v, y=y, z=z, w=w, h=h):   # hoops open below
            q = math.radians(-128 + 256 * u); k = 1 + 0.10 * math.sin(math.pi * v) + 0.05 * v; return (w * k * math.sin(q), y + 0.20 * v - 0.06 * math.cos(q), z + h * k * math.cos(q))
        ct_sheet(P_, 24, 4, PLATE, "chest", thick=0.013, inward=(0, y + 0.1, z), sharp=50)
    for x in (-1, 1):
        for i, (y, r) in enumerate(((-0.46, 0.030), (-0.32, 0.024))): q = _V((x * 0.205, y + 0.02, 0.845 + 0.01 * i)); ct_horn([q, q + _V((x * 0.07, 0.01, 0.04)), q + _V((x * 0.095, 0.03, 0.13))], r, None, "chest", 7, 6)
    ct_tube([_V((0, -0.55, 0.82)), _V((0, -0.66, 0.90)), _V((0, -0.72, 0.965))], [0.105, 0.085, 0.070], SOFT, "chest+head", 12, 4)
    # ---- the head ----
    module("Helmet"); HK = 1.38; E0 = len(CT_EDGES); hc = _V((0, -0.800, 1.030)); X, U, F = _V((1, 0, 0)), _V((0, -0.22, 1)).normalized(), _V((0, -1, -0.22)).normalized()
    def mask(p, n, ao, e, base=ct_bone("marble")):
        q = (p - hc) / HK; a, u, f = q.dot(X), q.dot(U), q.dot(F); az = abs(a); C = CT_C
        if f < -0.012: return psx_lit(C["skind"], n, ao, p=p)
        ey = 0.012 - 0.10 * (az - 0.040)
        r = math.hypot((az - 0.042) / 0.024, (u - ey) / 0.0095)
        if r < 0.55: return (*(C["emberl"] if r < 0.3 else C["ember"]), 1.0)
        if r < 1.0: return C["ink"]
        if u < ey and abs(az - 0.042 - 0.1 * (ey - u)) < 0.0028 and u > -0.085: return C["ink"]                 # a black tear drawn down from each
        if abs(q.x - 0.02 * math.sin(u * 40)) < 0.0012 and u > 0.05: return C["marbled"]
        return base(p, n, ao, e)
    ct_skull(hc, X, U, F, [(-0.128, 0.022, 0.082, 0.0, 0.006), (-0.110, 0.044, 0.102, 0.03, 0), (-0.065, 0.074, 0.110, 0.07, 0), (-0.01, 0.092, 0.110, 0.095, 0), (0.045, 0.096, 0.108, 0.105, 0), (0.095, 0.080, 0.092, 0.098, -0.004), (0.128, 0.050, 0.056, 0.064, -0.008), (0.140, 0.018, 0.020, 0.024, -0.010)], ct_mat(mask), None)
    ct_tube([hc + F * 0.104 + U * 0.028, hc + F * 0.128 - U * 0.030, hc + F * 0.114 - U * 0.046], [0.007, 0.0145, 0.006], ct_mat(ct_bone("marble")), None, 7, 3)
    for x in (-1, 1):   # the jaws below
        ct_horn([hc - U * 0.115 + X * (x * 0.045) + F * 0.01, hc - U * 0.165 + X * (x * 0.090) + F * 0.055, hc - U * 0.215 + X * (x * 0.065) + F * 0.115, hc - U * 0.235 + X * (x * 0.012) + F * 0.130], 0.026, CLAW, None, 8, 4)
        ct_horn([hc - U * 0.105 + X * (x * 0.025), hc - U * 0.180 + X * (x * 0.040) + F * 0.03, hc - U * 0.205 + X * (x * 0.015) + F * 0.06], 0.018, CLAW, None, 6, 3)
        ct_tube([hc + U * 0.105 + X * (x * 0.035) + F * 0.045, hc + U * 0.24 + X * (x * 0.10) + F * 0.13, hc + U * 0.30 + X * (x * 0.20) + F * 0.05, hc + U * 0.28 + X * (x * 0.30) - F * 0.08], [0.010, 0.0075, 0.006, 0.003], SHELL, None, 6, 5)     # feelers
    crown = [[hc + U * (u_ - 0.010 * math.cos(q)) + X * (r * 0.092 * math.sin(q)) + F * (r * 0.102 * math.cos(q) - 0.004) for q in (2 * math.pi * i / 24 for i in range(24))] for u_, r in ((0.070, 0.98), (0.070, 1.07), (0.108, 1.10), (0.108, 1.00))]
    ct_loft(crown, GOLD, None)
    for i in range(0, 24, 3): q = crown[2][i]; o = (q - hc - U * 0.108).normalized(); t = 0.085 if i % 6 == 0 else 0.055; ct_turned(q - U * 0.012 - o * 0.004, q + U, [(0, 0.017), (t * 0.55, 0.011), (t * 0.62, 0.016), (t * 0.72, 0.012), (t + 0.012, 0.001)], GOLD, None, 6)
    tufts = []
    for j in range(5):   # the hair, streaming back over the neck
        for i in range(17):
            q = math.radians(-105 + 210 * i / 16 + 6 * (j % 2)); o = (X * math.sin(q) + U * math.cos(q)).normalized(); p0 = hc - F * (0.030 + 0.036 * j) + o * (0.088 + 0.010 * j) - U * (0.012 * j); tufts.append((p0, o, (-F * 0.9 + o * 0.12 - Z3 * (0.12 + 0.10 * j)).normalized()))
    ct_tufts(tufts, 0.27, 0.034, HAIR, None)
    for o in MODULES["Helmet"]:   # a great face for its body
        for v in o.data.vertices: v.co = hc + (v.co - hc) * HK
        o.data.update()
    CT_EDGES[:] = [(([hc + (v - hc) * HK for v in vs]) if i >= E0 else vs, es) for i, (vs, es) in enumerate(CT_EDGES)]
    # ---- the wings ----
    module("Back")
    for x in (-1, 1):
        for (S, Tp, w, lift, seed) in ((_V((x * 0.10, -0.34, 0.945)), _V((x * 0.74, 0.52, 1.52)), 0.23, 0.03, 1), (_V((x * 0.12, -0.20, 0.925)), _V((x * 0.90, 0.66, 1.00)), 0.25, 0.0, 2)):
            d = (Tp - S).normalized(); sd = d.cross(_V((x * 0.9, 0, 0.55) if seed == 1 else (x * -0.30, 0, 1))).normalized() * -x; nn = sd.cross(d).normalized()
            if nn.z < 0: nn = -nn
            def P_(u, v):   # u across from the leading edge, v along: a leaf, creased along its veins
                k = math.sin(math.pi * min(1, 0.06 + 0.94 * v ** 0.75)) ** 0.6 * (1.0 if v < 0.98 else 0.4); b_ = -0.35 * w * k + 1.45 * w * k * u + (0.0 if v < 0.02 else 0.020 * abs(_nz.noise(_V((v * 9, seed, x)))) * (u > 0.99))
                return S.lerp(Tp, v) + sd * b_ * (1 if True else 0) + nn * (0.05 * math.sin(math.pi * v) + 0.007 * math.cos(u * 26) - 0.06 * u * v) + Z3 * lift * v
            ct_sheet(P_, 10, 14, WEB, None, thick=0.005, sharp=75)
            for u_, r in ((0.0, 0.013), (0.24, 0.008), (0.48, 0.007), (0.72, 0.006)): ct_tube([_V(P_(u_, v)) for v in (0.0, 0.2, 0.45, 0.7, 0.92)], [r * 1.4, r * 1.1, r, r * 0.7, r * 0.3], SHELL, None, 6, 3)
    # ---- the caparison ----
    module("Accent")
    def cap(u, v):   # over the back from side to side, behind the wings' roots
        q = math.radians(-92 + 184 * u); y = -0.12 + 0.50 * v; r = 0.222 - 0.012 * v + 0.010 * math.sin(v * 17) * abs(math.sin(q)); drop = max(0.0, abs(math.degrees(q)) - 62) / 40
        z = 0.690 + r * math.cos(q) - 0.10 * drop + (0.03 * abs(math.sin(v * 9.4)) if abs(2 * u - 1) > 0.99 else 0); return (r * math.sin(q) * (1 + 0.10 * drop), y, z)
    ct_sheet(cap, 26, 12, "accentcloth", "pelvis+chest", thick=0.010, inward=(0, 0.1, 0.68), sharp=60)
    module("Chest")
    for v in (0.0, 1.0): ct_tube([_V(cap(i / 26, v)) + (_V(cap(i / 26, v)) - _V((0, cap(0, v)[1], 0.69))).normalized() * 0.012 for i in range(27)], [0.011] * 27, GOLD, "pelvis+chest", 6, 1)


COURT = {"hell-knight": hell_knight, "praetor": praetor, "shadow-hunter": shadow_hunter, "chain-fiend": chain_fiend, "sorcerer": sorcerer, "pit-locust": pit_locust, "fallen-saint": fallen_saint}
RAGDOLL.update(COURT)
exec(compile(open(os.path.join(HERE, "figures_court_sorcerer.py")).read(), os.path.join(HERE, "figures_court_sorcerer.py"), "exec"), globals())   # the Sorcerer, made again
