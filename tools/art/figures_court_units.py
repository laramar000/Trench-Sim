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


exec(compile(open(os.path.join(HERE, "figures_court_pit_locust.py")).read(), "figures_court_pit_locust.py", "exec"), globals())   # pit_locust


exec(compile(open(os.path.join(HERE, "figures_court_fallen_saint.py")).read(), os.path.join(HERE, "figures_court_fallen_saint.py"), "exec"), globals())

COURT = {"hell-knight": hell_knight, "praetor": praetor, "chain-fiend": chain_fiend, "sorcerer": sorcerer, "pit-locust": pit_locust, "fallen-saint": fallen_saint}
RAGDOLL.update(COURT)
exec(compile(open(os.path.join(HERE, "figures_court_sorcerer.py")).read(), os.path.join(HERE, "figures_court_sorcerer.py"), "exec"), globals())   # the Sorcerer, made again
