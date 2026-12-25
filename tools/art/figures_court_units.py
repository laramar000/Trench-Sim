# The Court's figures themselves; what they share is in figures_court.py, which runs this file.


def hell_knight():
    # Hell Knight (class C, 40 mm): a knight whose armour is all there is of it. Black plate with gilt borders over a furnace: fire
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
        ct_sheet(P, 12, 9, "accentcloth", "pelvis", thick=0.010, inward=(0, 0, 0.7), sharp=60)
    tab(-1)
    def cape(u, v):   # hung from under the pauldrons across the back, torn at its hem
        a = (u * 2 - 1); x = a * (0.205 + 0.175 * v ** 0.8); z = 1.70 - 1.18 * v - 0.05 * (1 - abs(a)) * (1 - v)
        if v > 0.99: z += 0.16 * abs(_nz.noise(_V((u * 6.3, 4.4, 2)))) + 0.05 * abs(a)
        y = 0.232 + 0.045 * math.sin(math.pi * min(1, v * 2.2)) * (1 - a * a) + 0.15 * v ** 1.6 + 0.028 * math.sin(u * 23) * min(1.0, 0.15 + v * 1.2) - 0.10 * abs(a) ** 2.2
        return (x, y, z)
    ct_sheet(cape, 24, 14, "accentcloth", "chest", thick=0.012, inward=(0, 0, 1.2), sharp=60)
    module("Chest")
    for x in (-1, 1):   # what holds the cape: gilt bosses and a chain between them
        c = _V((x * 0.175, 0.188, 1.70)); ct_turned(c, c + _V((0, 1, 0.3)), [(-0.02, 0.035), (0.03, 0.035), (0.045, 0.02), (0.05, 0.005)], GOLD, "chest", 10, Z3)
    ct_chain([_V((-0.17, 0.235, 1.70)), _V((-0.08, 0.262, 1.645)), _V((0.08, 0.262, 1.645)), _V((0.17, 0.235, 1.70))], 0.0085, GOLD, "chest")


COURT = {"hell-knight": hell_knight}
RAGDOLL.update(COURT)
