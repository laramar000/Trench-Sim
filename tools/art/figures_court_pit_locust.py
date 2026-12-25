# The Pit Locust, run inside make_figures.py with the Court's shared shapes and paints (figures_court.py). Original design.


def pit_locust():
    # Pit Locust (oval base): no insect but a low war-beast on all fours. A skinned hound's head whose mouth splits into two lower
    # jaws, one within the other; a mane of fire rising through a crooked iron crown; bells under a ragged beard; black fluted
    # plate; three pairs of wings with steel feathers; a saw down each foreleg; a tail of rings ending in a red sting. A
    # saddle-cloth in the seat colour. Built in inches as drawn, the muzzle toward -y, the feet about the middle of the base.
    ct_begin(skin="b07468", skind="5c2422", skinl="dcb0a0", iron="35333a", irond="19171b", ironl="645f64", bare="aca6a0", bared="625d5c", hide="2c2523", hided="100d0d", hidel="62554e",
             horn="4a4440", hornd="201c1a", hornl="b4aca0", gold="7e5628", goldd="3c2612", goldl="c09250", blood="7c1410", bloodd="3a0806", bone="c4b48c", boned="6a4c34", bonel="ece0c0", gum="8a2a28", gumd="2c0808")
    TEX_MOST.update(Body=1024, Tail=1152, Limbs=1408, Pauldrons=1280, Chest=1152, Helmet=1536, HelmetMane=1152, Back=1408, Accent=768)   # (much of it is hidden, and it is downloaded)
    J = ct_joints((0.250, -0.36, 0.700), (0.400, -0.235, 0.440), (0.365, -0.565, 0.135), (0.170, 0.46, 0.620), (0.330, 0.300, 0.400), (0.330, 0.560, 0.09), (0, -0.60, 0.800), (0, -0.98, 0.98),
                  right={"lowerarm01": (-0.410, -0.110, 0.445), "wrist": (-0.385, -0.375, 0.135), "lowerleg01": (-0.325, 0.350, 0.385), "foot": (-0.330, 0.640, 0.09)})
    global HIPS, WARP; HIPS = _V((0, 0.42, 0.62)); RIG_PTS["hips"] = HIPS.copy()
    WARP = lambda name, p: _V((p.x, p.y, p.z - 0.085 * sstep((p.z - 0.10) / 0.42)))   # crouched: the legs a little shorter than they were built
    X = _V((1, 0, 0))

    def glare(base, low=0.55):   # raw red between the plates, in every deep crease
        def f(p, n, ao, e):
            if ao < low - 0.12 and _nz.noise(p * 22) > -0.35: return CT_C["bloodd"].lerp(CT_C["blood"], 0.45 if _nz.noise(p * 50) > 0 else 0.1)
            return base(p, n, ao, e)
        return f
    def bloody(base, at, far):   # caked in blood round a place
        def f(p, n, ao, e):
            k = min((p - q).length for q in at) / far + 0.45 * _nz.noise(p * 15) + 0.2 * _nz.noise(p * 50)
            if k < 0.75: return psx_lit(CT_C["blood"] if n.dot(PSX_LIGHT) + 0.6 * _nz.noise(p * 36) > 0.1 else CT_C["bloodd"], n, ao, metal=k < 0.45, p=p)
            return base(p, n, ao, e)
        return f
    paws = [J["wrist.L"] - Z3 * 0.09, J["wrist.R"] - Z3 * 0.09]; paws = [q + _V((0, -0.09, 0)) for q in paws]
    IRON = ct_mat(glare(ct_plate(mud=0.35, etch=0.35))); RIM = ct_mat(glare(ct_plate(trim_="gold", mud=0.2, etch=0.3)))
    ARMS = ct_mat(bloody(glare(ct_plate(mud=0.3)), paws, 0.17)); GOLD = ct_mat(ct_metal())
    RAW = ct_mat(ct_flesh("skin", blood=0.05)); MEAT = ct_mat(glare(ct_flesh("skin", blood=0.25), 0.9)); CLAW = ct_mat(ct_metal("horn")); HAIR = ct_mat(ct_fur())
    up_ = Z3

    def oval(y, z, w, h, tilt=0.0, n=30, low=0.85, sq=0.92, flute=0.0, k=9):
        out = []
        for i in range(n):
            q = 2 * math.pi * i / n; s, c = math.sin(q), math.cos(q); r = 1 + flute * (abs(math.sin(q * k / 2)) - 0.5)
            out.append(_V((w * r * math.copysign(abs(s) ** sq, s), y + tilt * h * c, z + h * r * math.copysign(abs(c) ** sq, c) * (1 if c > 0 else low))))
        return out

    # ---- the trunk: a core, then lames lapping backward ----
    module("Body")
    core = [(-0.66, 0.79, 0.13, 0.14), (-0.55, 0.755, 0.22, 0.23), (-0.36, 0.735, 0.245, 0.255), (-0.12, 0.70, 0.21, 0.22), (0.12, 0.665, 0.165, 0.18), (0.36, 0.645, 0.165, 0.18), (0.56, 0.655, 0.15, 0.16), (0.70, 0.685, 0.09, 0.10)]
    ct_loft([oval(*c) for c in core], MEAT, None, sharp=60, worn=False)
    seg = [(-0.20, 0.728, 0.252, 0.262), (-0.06, 0.700, 0.228, 0.238), (0.07, 0.676, 0.206, 0.216), (0.19, 0.660, 0.190, 0.202)]
    for i, (y, z, w, h) in enumerate(seg):
        ct_loft([oval(y - 0.05, z + 0.012, w * 0.90, h * 0.90, -0.14), oval(y - 0.045, z + 0.010, w * 0.97, h * 0.97, -0.14), oval(y + 0.03, z, w * 1.0, h * 1.0, -0.12), oval(y + 0.075, z - 0.004, w * 1.045, h * 1.045, -0.10), oval(y + 0.092, z - 0.006, w * 1.05, h * 1.05, -0.10), oval(y + 0.092, z - 0.006, w * 0.92, h * 0.92, -0.10)],
                IRON, "chest" if i < 2 else "pelvis+chest", sharp=32)
        for x in (-1, 1): ct_studs([(_V((x * w * 0.92 * math.sin(q), y + 0.035 - 0.11 * h * math.cos(q), z + h * 1.0 * math.cos(q))), _V((x * math.sin(q), 0, math.cos(q)))) for q in (0.55, 0.95, 1.35, 1.75)], GOLD, "chest" if i < 2 else "pelvis+chest", 0.0085)
        b = _V((0, y + 0.03 - 0.10 * h, z + h * 0.98)); ct_horn([b - Z3 * 0.02, b + _V((0, 0.02, 0.05)), b + _V((0, 0.075, 0.095 - 0.006 * i))], 0.030, None, "chest" if i < 2 else "pelvis+chest", 6, 3, 3, flat=0.6)
    # the rump
    ct_loft([oval(0.30, 0.655, 0.178, 0.190, -0.1), oval(0.32, 0.655, 0.192, 0.204, -0.1), oval(0.45, 0.655, 0.200, 0.212, -0.08), oval(0.57, 0.668, 0.180, 0.190, -0.05), oval(0.62, 0.675, 0.172, 0.180, -0.05), oval(0.62, 0.675, 0.14, 0.15, -0.05)], IRON, "pelvis", sharp=32)
    for y, z in ((0.40, 0.862), (0.53, 0.850)): b = _V((0, y, z)); ct_horn([b - Z3 * 0.02, b + _V((0, 0.02, 0.045)), b + _V((0, 0.07, 0.082))], 0.028, None, "pelvis", 6, 3, 3, flat=0.6)

    # ---- the tail ----
    module("Tail")
    path = ct_line([_V((0, 0.60, 0.675)), _V((0.01, 0.78, 0.690)), _V((0.035, 0.96, 0.735)), _V((0.045, 1.13, 0.825)), _V((0.03, 1.26, 0.945))], 3)
    for i, (a, b) in enumerate(zip(path, path[1:])):
        k = 1 - i / (len(path) - 1); r = 0.062 + 0.090 * k; L = (b - a).length
        ct_turned(a, b, [(-0.015, r * 0.66), (-0.005, r * 0.84), (L * 0.5, r * 0.96), (L * 1.02, r * 1.13), (L * 1.14, r * 1.12), (L * 1.10, r * 0.80)], IRON, "pelvis", 14, _V((0, 0, 1)), sharp=32, wide=1.06, beak=0.08)
        d, s_, f_ = ct_frame(a, b, Z3); q = a + d * L * 0.7 + f_ * r * 1.0
        ct_horn([q - f_ * 0.015, q + f_ * 0.030 + d * 0.012, q + f_ * (0.040 + 0.025 * k) + d * 0.055], 0.020, None, "pelvis", 6, 3, 3, flat=0.6)
        for x in (-1, 1): q = a + d * L * 0.8 + s_ * x * r * 1.05 - f_ * r * 0.3; ct_horn([q - s_ * x * 0.015, q + s_ * x * 0.025 + d * 0.02, q + s_ * x * 0.035 + d * 0.06], 0.015, None, "pelvis", 5, 3, 2)
    T = path[-1]; dt = (path[-1] - path[-2]).normalized()
    line = [T - dt * 0.03, T + dt * 0.05, T + dt * 0.13 + _V((0, 0.01, 0.015)), T + dt * 0.22 + _V((-0.01, 0.005, 0.05)), T + dt * 0.30 + _V((-0.02, -0.02, 0.12))]
    def sting(p, n, ao, e):
        t = max(0.0, min(1.0, (p - T).length / 0.36)); C = CT_C; g = _nz.noise(_V((p.x * 60, p.y * 14, p.z * 14)))
        c = C["bloodd"].lerp(C["blood"], min(1, t * 3)) if t < 0.3 else C["blood"].lerp(_V((0.62, 0.075, 0.04)), min(1, (t - 0.3) * 2))
        if n.dot(PSX_LIGHT) > 0.55 or g > 0.45: c = c.lerp(_V((0.85, 0.32, 0.20)), 0.45)
        return psx_lit(c, n, ao, metal=True, p=p)
    ct_tube(line, [0.050, 0.058, 0.044, 0.024, 0.002], ct_mat(sting), "pelvis", 10, 4)

    # ---- limbs ----
    def fluted(c, ax, prof, m, bone, front, seg=36, flutes=9, deep=0.05, wide=1.0, a0=0.0):   # a dome beaten into flutes, prof = [(along, radius, how fluted)]
        d, s, f = ct_frame(c, c + ax, front)
        return ct_loft([[c + d * t + (s * math.sin(q) * wide + f * math.cos(q)) * r * (1 + deep * fl * (abs(math.cos(q * flutes / 2 + a0)) - 0.6)) for q in (2 * math.pi * i / seg for i in range(seg))] for t, r, fl in prof], m, bone, sharp=30)
    def paw(w, fwd, bone, m, k=1.0):   # an iron paw: four toes, each of two lames and a claw
        w = _V((w.x, w.y, 0)); fwd = fwd.normalized(); tr = fwd.cross(Z3).normalized()
        def pad(y, ww, h, z0=0.004): return [w + (fwd * y + tr * (ww * math.copysign(abs(math.cos(q)) ** 0.75, math.cos(q))) + Z3 * (z0 + h * (0.5 + 0.5 * math.sin(q)))) * k for q in (2 * math.pi * i / 14 for i in range(14))]
        ct_loft([pad(-0.075, 0.035, 0.075), pad(-0.055, 0.062, 0.105), pad(0.0, 0.075, 0.120), pad(0.045, 0.082, 0.085), pad(0.05, 0.070, 0.070)], m, bone)
        for i in range(4):
            j = i - 1.5; o = (fwd + tr * j * 0.24).normalized(); b = w + (fwd * (0.035 - 0.006 * j * j) + tr * j * 0.043) * k; h = 0.030 * k
            at = lambda y, z: b + o * y * k + Z3 * z * k
            ct_tube([at(-0.01, 0.050), at(0.030, 0.062), at(0.060, 0.045)], [h * 0.85, h * 0.98, h * 0.80], m, bone, 6, 1, worn=True, sharp=45)
            ct_tube([at(0.045, 0.042), at(0.080, 0.040), at(0.100, 0.026)], [h * 0.70, h * 0.82, h * 0.60], m, bone, 6, 1, worn=True, sharp=45)
            ct_horn([at(0.090, 0.034), at(0.128, 0.040), at(0.160, 0.022), at(0.172, 0.003)], 0.0175 * k, CLAW, bone, 5, 4, 1)
    for s, x in (("L", 1), ("R", -1)):
        module("Limbs")
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"
        U, F = (el - sh).length, (wr - el).length; front = _V((x * 0.8, -0.6, 0.2))
        ct_turned(sh, el, [(-0.05, 0.08), (0.03, 0.135), (U * 0.6, 0.112), (U, 0.080)], MEAT, ua, 14)
        ct_turned(sh, el, [(0.05, 0.150), (0.07, 0.166), (0.15, 0.158), (0.165, 0.150), (0.16, 0.12)], IRON, ua, 18, front, beak=0.10, sharp=30)
        ct_turned(sh, el, [(0.13, 0.128), (0.15, 0.142), (0.225, 0.128), (0.24, 0.132), (0.235, 0.09)], IRON, ua, 18, front, beak=0.12, sharp=30)
        ct_turned(el, wr, [(-0.02, 0.06), (0.05, 0.085), (F * 0.6, 0.066), (F, 0.055)], MEAT, la, 12)
        d, sd, f = ct_frame(el, wr, _V((x * 0.9, -0.35, 0.2)))
        ct_turned(el, wr, [(0.015, 0.095), (0.030, 0.118), (0.060, 0.112), (0.13, 0.100), (0.14, 0.104), (0.145, 0.092), (F - 0.12, 0.080), (F - 0.115, 0.088), (F - 0.105, 0.080), (F - 0.03, 0.078), (F + 0.01, 0.094), (F + 0.025, 0.092), (F + 0.01, 0.06)], ARMS, la, 18, f, beak=0.22, sharp=30)
        for t, r in ((0.09, 0.030), (0.165, 0.026), (0.235, 0.022)):   # barbs up the ridge of the bracer
            b = el + d * t + f * (0.112 - 0.10 * t); ct_horn([b - f * 0.02, b + f * 0.028 - d * 0.020, b + f * 0.040 - d * 0.070], r, None, la, 6, 3, 3, flat=0.5)
        out = _V((x * 0.55, 0.75, 0.25)).normalized(); c = el + out * 0.030                                      # the elbow: a cop, a fan of three blades
        ct_turned(c, c + out, [(-0.04, 0.100), (-0.01, 0.112), (0.03, 0.096), (0.06, 0.056), (0.068, 0.02)], IRON, f"{ua}+{la}", 16, Z3, sharp=30)
        for j in (-1, 0, 1):
            w_ = (out + Z3 * (0.55 + 0.45 * j)).normalized(); ct_horn([c + w_ * 0.05, c + w_ * 0.11 + _V((0, 0.01, 0)), c + w_ * (0.17 - 0.015 * abs(j)) + _V((0, 0.035, 0.01))], 0.030, None, f"{ua}+{la}", 6, 3, 3, flat=0.35)
        paw(wr, _V((x * 0.10, -1, 0)), la, ARMS, 1.12)
        # the saw: rooted along the outside of the bracer, its teeth down and back, its point beyond the elbow
        a = wr + _V((x * 0.090, 0.0, 0.035)); b = el + _V((x * 0.165, 0.235, 0.105)); dd = (b - a).normalized(); L = (b - a).length; nn = _V((x, 0, 0)); nn = (nn - dd * nn.dot(dd)).normalized(); tt = nn.cross(dd).normalized()
        if tt.z > 0: tt = -tt
        N = 8; prof = []   # (along, top edge, tooth edge)
        for i in range(N):
            t0 = i / N; wd = 0.062 + 0.022 * math.sin(math.pi * t0 ** 0.8); prof += [(t0 + 0.002, wd * 0.72), (t0 + 0.55 / N, wd * 0.80), (t0 + 0.93 / N, wd * 1.55)]
        vs, fs = [], []
        for t0, w0 in prof + [(1.0, 0.02), (1.07, -0.045)]:
            o = a + dd * L * t0; top = -0.034 - 0.018 * t0 * t0; bow = nn * (0.014 * math.sin(math.pi * min(1, t0)))
            tp = o + bow + tt * (top if t0 <= 1 else -0.055); lo = o + bow + tt * w0; md = o + bow + tt * (0.012 if t0 < 1.01 else -0.05); th = 0.0135 if t0 < 1.01 else 0.003
            vs += [tp, md + nn * th, lo, md - nn * th]
        R = len(vs) // 4; fs = [(j * 4 + i, j * 4 + (i + 1) % 4, j * 4 + 4 + (i + 1) % 4, j * 4 + 4 + i) for j in range(R - 1) for i in range(4)] + [(3, 2, 1, 0), tuple(R * 4 - 4 + i for i in range(4))]
        ct_solid(vs, fs, ct_mat(bloody(ct_plate(mud=0.0, wear=1.3), [a.lerp(b, t0) + tt * 0.08 for t0 in (0.0, 0.12, 0.25, 0.4, 0.55, 0.7, 0.85)], 0.080)), la, 28)
        for t0 in (0.06, 0.24, 0.42):   # its two clamps
            q = a + dd * L * t0; ct_block(q - nn * 0.022, (0.030, 0.090, 0.056), IRON, la, (dd, tt, nn), 0.006); ct_studs([(q + nn * 0.007, nn)], GOLD, la, 0.011)

        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; ul, ll = f"upperleg.{s}", f"lowerleg.{s}"
        ct_tube([hip + _V((-x * 0.03, 0.03, 0.02)), hip.lerp(kn, 0.35) + _V((x * 0.01, 0.03, 0)), kn], [0.11, 0.125, 0.075], MEAT, ul, 14, 4)
        ho = an + _V((0, 0.105, 0.155))                                                                       # the hock, behind and above the paw
        ct_tube([kn, kn.lerp(ho, 0.5) + _V((0, 0.012, -0.012)), ho], [0.070, 0.070, 0.045], MEAT, ll, 12, 3); ct_tube([ho, ho.lerp(an, 0.6), an], [0.045, 0.045, 0.045], MEAT, ll, 10, 3)
        fr = _V((x * 0.6, -0.5, 0.6)); T_ = (kn - hip).length
        ct_turned(hip, kn, [(0.09, 0.130), (0.105, 0.150), (0.19, 0.128), (0.205, 0.132), (0.20, 0.09)], IRON, ul, 18, fr, beak=0.15, sharp=30)
        ct_turned(hip, kn, [(0.18, 0.108), (0.195, 0.120), (T_ - 0.01, 0.098), (T_ + 0.01, 0.102), (T_ + 0.0, 0.07)], IRON, ul, 18, fr, beak=0.18, sharp=30)
        kf = _V((x * 0.35, -0.9, 0.15)).normalized(); c = kn + kf * 0.030                                         # the knee, drawn to a prow
        ct_turned(c, c + kf, [(-0.05, 0.098), (-0.02, 0.112), (0.03, 0.092), (0.075, 0.045), (0.105, 0.006)], IRON, f"{ul}+{ll}", 14, Z3, beak=0.45, sharp=30)
        S = (ho - kn).length; bk = _V((x * 0.9, -0.3, -0.2))
        ct_turned(kn, ho, [(0.03, 0.080), (0.045, 0.096), (0.13, 0.094), (0.14, 0.100), (0.145, 0.086), (S - 0.07, 0.068), (S - 0.045, 0.076), (S - 0.05, 0.05)], IRON, ll, 18, bk, beak=0.22, sharp=30)
        o_ = _V((0, 0.8, 0.45)).normalized(); ct_turned(ho - o_ * 0.03, ho + o_, [(-0.02, 0.060), (0.0, 0.068), (0.04, 0.052), (0.06, 0.02)], IRON, ll, 12, Z3, sharp=30); ct_horn([ho + o_ * 0.02, ho + o_ * 0.075 + Z3 * 0.02, ho + o_ * 0.11 + Z3 * 0.075], 0.030, None, ll, 7, 4, 3)
        G = (an - ho).length; ct_turned(ho, an, [(0.02, 0.050), (0.035, 0.062), (G * 0.5, 0.058), (G * 0.52, 0.066), (G - 0.02, 0.060), (G, 0.066), (G, 0.04)], IRON, ll, 16, _V((0, -1, 0)), beak=0.2, sharp=30)
        paw(_V((an.x, an.y - 0.02, 0)), _V((x * 0.14, -1, 0)), ll, IRON, 1.02)
        # ---- the great domes over shoulder and haunch ----
        module("Pauldrons")
        ax = _V((x * 0.86, -0.12, 0.42)).normalized(); c = _V((x * 0.150, -0.36, 0.770))
        fluted(c, ax, [(-0.039, 0.295, 0), (-0.031, 0.311, 0), (-0.009, 0.308, 0), (0.002, 0.288, 0.2), (0.083, 0.260, 1.0), (0.132, 0.216, 1.0), (0.165, 0.160, 0.8), (0.174, 0.132, 0), (0.189, 0.125, 0), (0.205, 0.088, 0), (0.213, 0.044, 0)], RIM, "chest", Z3, wide=0.92, flutes=16, deep=0.10, seg=64)
        b = c + ax * 0.204; ct_horn([b - ax * 0.02, b + ax * 0.055 + _V((0, 0.02, 0.01)), b + ax * 0.10 + _V((0, 0.06, 0.05))], 0.044, None, "chest", 8, 6, 4)
        dn, sd_, ff = ct_frame(c, c + ax, Z3)
        ct_studs([(c + ax * 0.004 + (sd_ * math.sin(q) * 0.92 + ff * math.cos(q)) * 0.300, (sd_ * math.sin(q) + ff * math.cos(q) + ax).normalized()) for q in (2 * math.pi * i / 14 for i in range(14))], GOLD, "chest", 0.010)
        ax = _V((x * 0.95, -0.10, 0.28)).normalized(); c = hip + _V((x * -0.020, -0.005, 0.015))
        fluted(c, ax, [(0.030, 0.196, 0), (0.036, 0.210, 0), (0.054, 0.206, 0), (0.062, 0.190, 0.2), (0.115, 0.166, 1.0), (0.145, 0.125, 0.8), (0.152, 0.098, 0), (0.164, 0.092, 0), (0.174, 0.05, 0)], RIM, f"pelvis+{ul}", Z3, wide=1.06, flutes=14, deep=0.10, seg=56)
        ct_studs([(c + ax * 0.172, ax)], GOLD, f"pelvis+{ul}", 0.030)
    # ---- the hump between the wings, the neck's collar of plate ----
    module("Chest")
    for i, (y, z, w, h) in enumerate(((-0.60, 0.795, 0.215, 0.205), (-0.48, 0.775, 0.245, 0.252), (-0.345, 0.755, 0.262, 0.282))):
        ct_loft([oval(y - 0.05, z, w * 0.88, h * 0.88, -0.10), oval(y - 0.045, z, w * 0.96, h * 0.96, -0.10), oval(y + 0.06, z, w * 1.03, h * 1.03, -0.12), oval(y + 0.125, z - 0.004, w * 1.07, h * 1.07, -0.14), oval(y + 0.140, z - 0.004, w * 1.07, h * 1.07, -0.14), oval(y + 0.140, z - 0.004, w * 0.9, h * 0.9, -0.14)], IRON, "chest", sharp=30)
        b = _V((0, y + 0.07 - 0.12 * h, z + h * 1.01)); ct_horn([b - Z3 * 0.02, b + _V((0, 0.02, 0.055)), b + _V((0, 0.08, 0.105))], 0.032, None, "chest", 6, 3, 3, flat=0.6)
    ct_tube([_V((0, -0.52, 0.80)), _V((0, -0.64, 0.825)), _V((0, -0.76, 0.86))], [0.175, 0.150, 0.125], MEAT, "chest+head", 16, 4)

    # ---- the head ----
    module("Helmet"); K = 1.30
    pitch = math.radians(9); F = _V((0, -math.cos(pitch), math.sin(pitch))); U = _V((0, math.sin(pitch), math.cos(pitch))); hc = _V((0, -0.800, 0.915))
    at = lambda x_, u, f_: hc + (X * x_ + U * u + F * f_) * K
    def skull_row(f_, w, h, lo, brow=0.0, n=26, sq=0.8):
        r = []
        for i in range(n):
            q = 2 * math.pi * i / n; s, c = math.sin(q), math.cos(q)
            r.append(at(w * math.copysign(abs(s) ** sq, s), (h if c > 0 else lo) * math.copysign(abs(c) ** sq, c) + brow * max(0.0, 1 - abs(abs(q if q < math.pi else 2 * math.pi - q) - 0.85) / 0.45), f_))
        return r
    eyes = [at(x * 0.074, 0.058, 0.113) for x in (-1, 1)]
    def face(p, n, ao, e, base=ct_flesh("skin", blood=0.02)):
        q = p - hc; a, u, f_ = q.x / K, q.dot(U) / K, q.dot(F) / K; C = CT_C; az = abs(a)
        de = min((p - y).length for y in eyes)
        if de < 0.036: return C["gumd"]
        if u < -0.030 and n.dot(U) < -0.45: return psx_lit(C["gum"] if abs(math.sin(f_ * 70)) > 0.35 else C["gumd"], n, ao, p=p)       # the ridged palate
        lip = u + 0.040 + 0.006 * _nz.noise(p * 40)
        if lip < 0.016: return psx_lit(C["gum"].lerp(C["skind"], 0.3), n, ao, metal=True, p=p)                                       # raw lips
        if 0.10 < f_ < 0.255 and u > 0 and math.sin(f_ * 125 + az * 38 + 1.2 * _nz.noise(p * 14)) < -0.80 and az > 0.022: return psx_lit(C["skind"].lerp(C["gum"], 0.35), n, ao, p=p)   # the snarl's folds
        k = _nz.noise(p * 13 + _V((3, 3, 9)))
        if de < 0.062 + 0.02 * k or k > 0.30: return psx_lit(C["skind"].lerp(C["gum"], 0.55), n, ao, metal=True, p=p)                        # flayed patches
        return base(p, n, ao, e)
    FACE = ct_mat(face)
    ct_loft([skull_row(*r) for r in ((-0.170, 0.070, 0.070, 0.06), (-0.140, 0.120, 0.120, 0.09), (-0.06, 0.142, 0.145, 0.085), (0.02, 0.140, 0.145, 0.060, 0.012), (0.060, 0.134, 0.120, 0.048, 0.036), (0.085, 0.120, 0.090, 0.046, 0.014), (0.110, 0.110, 0.084, 0.046), (0.135, 0.107, 0.094, 0.047),
             (0.152, 0.103, 0.083, 0.047), (0.178, 0.104, 0.093, 0.049), (0.194, 0.099, 0.081, 0.049), (0.222, 0.099, 0.090, 0.049), (0.240, 0.093, 0.079, 0.048), (0.262, 0.087, 0.086, 0.046), (0.288, 0.070, 0.074, 0.038), (0.302, 0.040, 0.046, 0.020))], FACE, None, sharp=70, worn=False)
    for x, y in zip((-1, 1), eyes): sphere(tuple(y + X * x * 0.003), 0.0205 * K, ct_mat(lambda p, n, ao, e: (*(CT_C["emberl"] if _nz.noise(p * 60) > -0.1 else CT_C["ember"]), 1.0), f"cteye{x}"), seg=8, rings=6)
    for x in (-1, 1):
        ct_tube([at(x * 0.022, 0.080, 0.150), at(x * 0.052, 0.094, 0.122), at(x * 0.092, 0.100, 0.092), at(x * 0.128, 0.086, 0.046)], [0.014, 0.030, 0.034, 0.014], FACE, None, 8, 3)       # the brow, knotted down over the eye
        ct_tube([at(x * 0.030, -0.030, 0.150), at(x * 0.050, 0.000, 0.215), at(x * 0.040, 0.004, 0.275), at(x * 0.018, -0.004, 0.306)], [0.020, 0.062, 0.058, 0.026], FACE, None, 10, 3)       # the heavy cloven lip
        ct_tube([at(x * 0.118, -0.028, 0.110), at(x * 0.128, 0.004, 0.060), at(x * 0.134, 0.030, 0.000)], [0.014, 0.036, 0.022], FACE, None, 8, 3)                                            # the cheekbone
    def muzzle(p, n, ao, e):   # a cat's nose: a black wedge, a slit curling up each side
        q = p - hc; az, u = abs(q.x / K), q.dot(U) / K; C = CT_C
        if abs(az - 0.026 - 0.35 * (u - 0.045)) < 0.0075 and 0.024 < u < 0.060 and n.dot(F) > 0.05 or az < 0.0030 and u < 0.045: return C["ink"]
        return psx_lit(C["skind"].lerp(C["ink"], 0.55 if _nz.noise(p * 60) > -0.1 else 0.8), n, ao, metal=True, p=p)
    ct_loft([[at(w * a, u, f_) for a, u in ((-1, hi), (-0.55, hi + 0.010), (0, hi + 0.004), (0.55, hi + 0.010), (1, hi), (0.80, hi - 0.024), (0.34, lo_), (0, lo_ - 0.006), (-0.34, lo_), (-0.80, hi - 0.024))] for f_, w, hi, lo_ in ((0.225, 0.034, 0.060, 0.030), (0.285, 0.052, 0.068, 0.008), (0.314, 0.050, 0.060, 0.006), (0.328, 0.036, 0.050, 0.014))], ct_mat(muzzle), None, sharp=60, worn=False)
    TOOTH = ct_mat(lambda p, n, ao, e: psx_lit(CT_C["boned"] if ao < 0.45 or _nz.noise(p * 60) > 0.42 else (CT_C["bonel"] if n.dot(PSX_LIGHT) > 0.3 else CT_C["bone"]), n, ao, metal=True, p=p))
    def teeth(place, way, sizes):   # place(t) -> (root, outward), t -1..1 round the mouth from corner to corner; sizes = [(t, length, thickness, how far out)]
        for t, L, r, o_ in sizes:
            for x in ((-1, 1) if t > 0 else (1,)):
                b, o = place(t * x); w = way + o * o_ + X * 0.06 * math.sin(t * 40 + x); ct_horn([b - way * 0.012, b + w * L * 0.5 + o * o_ * L * 0.3, b + (way + o * o_ * 0.5) * L], r, TOOTH, None, 5, 2, 2)
    def arch(t, w0, w1, long, back):   # round a jaw: along the front, then back up each side
        a = min(1.0, abs(t) / 0.35) * math.pi / 2; s = max(0.0, (abs(t) - 0.35) / 0.65); sx = 1 if t >= 0 else -1
        return sx * (w1 * math.sin(a) + (w0 - w1) * s), long - w1 * (1 - math.cos(a)) * 0.8 - (long - back) * s, _V((sx * math.sin(a), math.cos(a) * (1 - s), 0)).normalized()
    def upper(t): x_, f_, o = arch(t, 0.108, 0.072, 0.280, 0.070); return at(x_, -0.036, f_), X * o.x + F * o.y
    teeth(upper, -U, [(0.10, 0.052, 0.0125, 0.15), (0.26, 0.060, 0.014, 0.2), (0.40, 0.130, 0.024, 0.28), (0.52, 0.060, 0.015, 0.2), (0.62, 0.078, 0.017, 0.2), (0.72, 0.060, 0.016, 0.2), (0.82, 0.056, 0.015, 0.2), (0.92, 0.040, 0.013, 0.2)])
    # two lower jaws hinged at one place, the lesser within the greater
    hinge = at(0, -0.045, 0.015)
    def jaw(deg, w0, w1, long, deep, m, bone_, curl=0.0):
        a = math.radians(deg); jf = F * math.cos(a) - U * math.sin(a); ju = U * math.cos(a) + F * math.sin(a); rows = []
        g = lambda x_, u, f_: hinge + (X * x_ + ju * (u + curl * max(0, f_ / long) ** 2) + jf * f_) * K
        for f_, w, th in ((-0.03, w0 * 0.80, deep * 0.9), (0.03, w0, deep), (long * 0.35, w0 * 0.93 + w1 * 0.07, deep), (long * 0.65, (w0 + w1) / 2, deep * 0.9), (long * 0.88, w1 * 1.02, deep * 1.0), (long * 0.98, w1 * 0.75, deep * 0.85), (long * 1.02, w1 * 0.3, deep * 0.4)):
            r = []
            for i in range(20):
                q = 2 * math.pi * i / 20; s, c = math.sin(q), math.cos(q); r.append(g(w * math.copysign(abs(s) ** 0.75, s), (-deep * 0.30 + 0.35 * deep * (abs(s) ** 3) if c > 0 else 0) - (th if c < 0 else 0) * abs(c) ** 0.8, f_))
            rows.append(r)
        ct_loft(rows, m, bone_, sharp=70, worn=False)
        def place(t): x_, f_, o = arch(t, w0 * 0.90, w1 * 0.86, long * 0.95, 0.05); return g(x_, -0.004, f_), X * o.x + jf * o.y
        return place, ju, jf, g
    def inner(p, n, ao, e):
        C = CT_C; k = _nz.noise(p * 24); c = C["gum"] if k > -0.1 else C["gumd"].lerp(C["gum"], 0.35)
        if n.dot(PSX_LIGHT) > 0.6 and k > 0.15: c = c.lerp(C["skinl"], 0.4)
        return psx_lit(c, n, ao, metal=True, p=p)
    GUM = ct_mat(inner)
    pl, ju, jf, g = jaw(36, 0.096, 0.058, 0.205, 0.040, GUM, None)
    teeth(pl, ju, [(0.12, 0.036, 0.011, 0.1), (0.30, 0.062, 0.0155, 0.15), (0.45, 0.040, 0.012, 0.1), (0.57, 0.044, 0.013, 0.1), (0.69, 0.038, 0.013, 0.1), (0.82, 0.030, 0.012, 0.1)])
    ct_tube([g(0, 0.0, 0.03), g(0, 0.018, 0.11), g(0.008, 0.020, 0.18), g(0.02, -0.008, 0.245), g(0.03, -0.055, 0.280)], [0.040, 0.043, 0.040, 0.032, 0.012], ct_mat(lambda p, n, ao, e: psx_lit(CT_C["blood"].lerp(CT_C["gum"], 0.5) if _nz.noise(p * 50) > -0.2 else CT_C["bloodd"], n, ao, metal=True, p=p)), None, 9, 4, flat=0.42)      # the tongue
    def chin(p, n, ao, e, base=ct_flesh("skin", blood=0.12)):
        q = (p - hinge); d_ = q.dot(ju2) / K
        if n.dot(ju2) > 0.35: return inner(p, n, ao, e)
        if d_ > -0.020: return psx_lit(CT_C["gum"].lerp(CT_C["skind"], 0.4), n, ao, metal=True, p=p)
        return base(p, n, ao, e)
    a2 = math.radians(66); ju2 = U * math.cos(a2) + F * math.sin(a2)
    pl2, _, jf2, g2 = jaw(66, 0.122, 0.090, 0.268, 0.060, ct_mat(chin), None, curl=0.035)
    teeth(pl2, ju2, [(0.13, 0.062, 0.0165, 0.2), (0.62, 0.062, 0.016, 0.25), (0.75, 0.050, 0.015, 0.25), (0.87, 0.040, 0.014, 0.25)])
    for x in (-1, 1):   # tusks: a great pair curling up and out from the chin, a lesser behind
        b = g2(x * 0.076, 0.005, 0.236); ct_horn([b - ju2 * 0.02, b + ju2 * 0.075 + X * x * 0.040 + jf2 * 0.028, b + ju2 * 0.150 + X * x * 0.050 + jf2 * 0.015, b + ju2 * 0.205 + X * x * 0.020 - jf2 * 0.015], 0.030, TOOTH, None, 9, 5)
        b = g2(x * 0.100, 0.005, 0.160); ct_horn([b - ju2 * 0.02, b + ju2 * 0.060 + X * x * 0.038, b + ju2 * 0.115 + X * x * 0.030], 0.021, TOOTH, None, 8, 4)
        for w, r in ((0.02, 0.014), (0.07, 0.011), (0.115, 0.009)):   # sinews at the corners of the mouth
            ct_tube([at(x * 0.108, -0.030, 0.015 + w), at(x * 0.112, -0.090, 0.018 + w * 0.75), g2(x * 0.112, -0.01, 0.03 + w * 0.8)], [r * 1.3, r * 0.75, r * 1.3], GUM, None, 6, 3)
        ct_sheet(lambda u, v, x=x: at(x * (0.112 - 0.012 * u), -0.03, -0.05 + 0.085 * u).lerp(g2(x * (0.112 - 0.01 * u), -0.01, -0.015 + 0.075 * u), v) - F * (0.030 * math.sin(math.pi * v) * u), 4, 6, FACE, None, thick=0.008, inward=tuple(at(0, -0.06, 0)))
    ct_tube([at(0, -0.06, -0.09), at(0, -0.085, -0.01), at(0, -0.10, 0.03)], [0.095, 0.085, 0.02], ct_mat(lambda p, n, ao, e: CT_C["gumd"]), None, 12, 3)       # the gullet, dark
    # ---- the crown, crooked on its brow ----
    cu = (U + X * 0.13 - F * 0.26).normalized(); cx = (X - cu * X.dot(cu)).normalized(); cf = cu.cross(cx) * -1; cf = cf if cf.dot(F) > 0 else -cf; cc = at(0, 0.122, -0.030)
    ring = [[cc + cu * u + (cx * math.sin(q) * 0.136 + cf * math.cos(q) * 0.128) * r * K for q in (2 * math.pi * i / 30 for i in range(30))] for u, r in ((-0.022, 0.97), (-0.024, 1.05), (-0.010, 1.08), (0.014, 1.06), (0.026, 1.09), (0.028, 0.98))]
    ct_loft(ring + ring[:1], GOLD, None, caps=(False, False), sharp=30)
    for i in range(10):   # thorns, no two alike; one is broken
        q = 2 * math.pi * i / 10; o = (cx * math.sin(q) + cf * math.cos(q)).normalized(); b = cc + (cx * math.sin(q) * 0.136 + cf * math.cos(q) * 0.128) * 1.03 * K + cu * 0.012; h = (0.110 if i % 2 == 0 else 0.062) * (0.45 if i == 8 else 1.0)
        ct_tube([b, b + cu * h * 0.5 + o * 0.018, b + cu * h + o * 0.012 - F * 0.01], [0.021, 0.013, 0.001 if i != 8 else 0.009], GOLD, None, 5, 3, worn=True, sharp=30)
        if i % 2 == 0: ct_studs([(b - cu * 0.008 + o * 0.008, o)], ct_mat(lambda p, n, ao, e: psx_lit(CT_C["blood"], n, 1, metal=True, p=p), "ctgem"), None, 0.015)
    # ---- the mane of fire ----
    module("HelmetMane")
    roots, tongues = [], []
    near = []
    def fire(p, n, ao, e):
        if not near:
            from mathutils.kdtree import KDTree
            near.append(KDTree(len(roots)))
            for i, q in enumerate(roots): near[0].insert(q, i)
            near[0].balance()
        t = tongues[near[0].find(p)[1]]; C = CT_C
        t += 0.10 * _nz.noise(p * 26); g_ = _nz.noise(_V((p.x * 38, p.y * 9, p.z * 9)))
        if ao < 0.40 and t > 0.12: return (*C["emberd"], 1.0)
        c = _V((1.0, 0.72, 0.20)).lerp(C["ember"], min(1, t / 0.32)) if t < 0.32 else (C["ember"].lerp(_V((0.72, 0.075, 0.015)), (t - 0.32) / 0.38) if t < 0.70 else _V((0.72, 0.075, 0.015)).lerp(_V((0.12, 0.012, 0.008)), min(1, (t - 0.70) / 0.30)))
        if g_ > 0.28: c = c.lerp(_V((1.0, 0.62, 0.16)), 0.45)
        elif g_ < -0.32: c = c.lerp(C["emberd"], 0.55)
        return (c[0], c[1], c[2], 1.0)
    FIRE = ct_mat(fire)
    def tongue(b, d, L, r, curl, side):
        pts = [b - d * 0.03, b + d * L * 0.28 + side * L * 0.05, b + d * L * 0.58 - side * L * 0.06 + curl * L * 0.10, b + d * L * 0.84 + side * L * 0.05 + curl * L * 0.26, b + d * L + side * L * 0.14 + curl * L * 0.46]
        l_ = ct_tube(pts, [r * 0.85, r * 1.15, r * 0.95, r * 0.52, 0.0015], FIRE, None, 6, 3, up=side, flat=0.55)
        for i, q in enumerate(l_): roots.append(q); tongues.append(i / (len(l_) - 1))
    back = -F * 0.62 + U * 0.78
    for row, (f_, cnt, L, r, lean) in enumerate(((0.070, 5, 0.23, 0.036, 0.15), (0.015, 7, 0.32, 0.044, 0.35), (-0.055, 7, 0.38, 0.050, 0.60), (-0.120, 7, 0.36, 0.050, 0.90), (-0.175, 6, 0.30, 0.046, 1.20))):
        for i in range(cnt):
            q = math.radians(-78 + 156 * i / (cnt - 1) + 7 * math.sin(row * 2.1 + i)); o = X * math.sin(q) + U * math.cos(q); b = at(0, 0.0, f_) + o * (0.115 if row else 0.095) * K
            d = (o * 0.55 + U * 0.75 - F * lean).normalized(); k = 0.82 + 0.34 * abs(math.sin(i * 2.7 + row * 1.9)); k *= 1 - 0.35 * abs(math.sin(q)) ** 3
            tongue(b, d, L * k, r, -F * 0.6 + U * 0.35, (X * math.cos(q) - U * math.sin(q)) * (1 if (i + row) % 2 else -1))
    # ---- the ragged beard, down the neck's sides and under the jaw ----
    k = 0
    for row in range(4):
        for i in range(13):
            q = math.radians(-128 + 256 * i / 12 + 8 * (row % 2)); q = math.pi + q * 0.78; o = X * math.sin(q) + Z3 * math.cos(q); y = -0.700 + 0.050 * row
            b = _V((0, y, 0.835 + 0.010 * row)) + _V((o.x * (0.150 + 0.012 * row), 0, o.z * (0.140 + 0.012 * row))); L = 0.23 + 0.10 * abs(math.sin(k * 1.7)); k += 1; sw = 0.05 * math.sin(k * 2.3)
            if abs(o.x) > 0.8: L *= 1.15
            ct_tube([b - o * 0.012, b + o * 0.030 - Z3 * L * 0.30 + _V((0, sw * 0.4, 0)), b + o * 0.030 - Z3 * L * 0.68 + _V((sw * 0.5, sw, 0)), b + o * 0.012 - Z3 * L + _V((sw, 0.02 + sw, 0))], [0.026, 0.028, 0.019, 0.002], HAIR, None, 4, 2, flat=0.6)
    # ---- the bells at its throat, on a collar of chain ----
    module("Chest")
    BELL = ct_mat(ct_metal())
    loop = [_V((0.205 * math.sin(q), -0.665 + 0.055 * math.cos(q) - 0.02 * (1 - math.cos(q)) * 0.5, 0.735 + 0.20 * math.cos(q) * (1 if math.cos(q) > 0 else 1.15))) for q in (2 * math.pi * i / 28 for i in range(29))]
    ct_chain(loop, 0.0155, CLAW, "chest+head")
    for bx, by, bz, k in ((0.0, -0.775, 0.462, 1.30), (0.118, -0.752, 0.500, 1.05), (-0.122, -0.752, 0.492, 1.12)):
        a = _V((bx, by, bz)); ax = _V((bx * 0.8, -0.16, -1)).normalized()
        ct_tube([a - ax * 0.065, a + ax * 0.01], [0.012, 0.012], CLAW, "chest+head", 6, 1)
        ct_turned(a, a + ax, [(0.0, 0.018 * k), (0.008 * k, 0.034 * k), (0.030 * k, 0.045 * k), (0.075 * k, 0.052 * k), (0.092 * k, 0.062 * k), (0.108 * k, 0.074 * k), (0.114 * k, 0.073 * k), (0.105 * k, 0.055 * k), (0.03 * k, 0.03 * k)], BELL, "chest+head", 16, sharp=35)
        ct_turned(a, a + ax, [(0.020 * k, 0.006), (0.100 * k, 0.006), (0.106 * k, 0.015 * k), (0.120 * k, 0.019 * k), (0.133 * k, 0.012 * k)], CLAW, "chest+head", 7, sharp=80)   # its clapper, on a stem

    # ---- the wings ----
    module("Back")
    def quill(p, n, ao, e, base=ct_plate(mud=0.0, wear=1.1)):   # barbs cut slantwise into the steel
        if e > 0.006 and abs(_nz.noise(p * 6)) < 0.30 and math.sin((p.y * 0.5 + p.z) * 330 + abs(p.x) * 120) < -0.80: return psx_lit(CT_C["irond"], n, ao, metal=True, p=p)
        if _nz.noise(p * 5 + _V((2, 2, 2))) + (0.25 - abs(p.x)) * 1.1 > 0.42: return psx_lit(CT_C["bloodd"].lerp(CT_C["rust"], 0.4), n, ao, metal=True, p=p)
        return base(p, n, ao, e)
    QUILL = ct_mat(quill)
    def feather(b, d, L, w, nn):
        side = nn.cross(d).normalized(); vs = []; rows = ((0, 0.60), (0.40, 1.0), (0.86, 0.86), (1.0, 0.06))
        for t, k in rows:
            o = b + d * L * t + nn * (0.030 * L * math.sin(math.pi * t) - 0.05 * L * t * t); q = w * k / 2; h = 0.0075 * (1 - 0.6 * t); vs += [o + side * q, o + nn * h, o - side * q, o - nn * h]
        R = len(rows); ct_solid(vs, [(j * 4 + i, j * 4 + (i + 1) % 4, j * 4 + 4 + (i + 1) % 4, j * 4 + 4 + i) for j in range(R - 1) for i in range(4)] + [(3, 2, 1, 0), tuple(R * 4 - 4 + i for i in range(4))], QUILL, None, 24)
    def steel_wing(S, W, Tp, n_, count, long, w, x):   # shoulder, wrist, the point its leading edge aims at; feathers in two rows either side of the arm
        lead = ct_line([S, W, Tp], 10); tot = len(lead) - 1; tips = (Tp - W).normalized(); nn = _V(n_).normalized(); tr = nn.cross((W - S).normalized()).normalized()
        if tr.y * 0.9 - tr.z * 0.5 < 0: tr = -tr
        for i in range(count):
            t = i / (count - 1); f_ = t * 0.94 * tot; j = min(tot - 1, int(f_)); b = lead[j].lerp(lead[j + 1], f_ - j); a = math.radians(74 - 64 * t ** 0.8); d = (tips * math.cos(a) + tr * math.sin(a)).normalized()
            L = long * (0.55 + 0.45 * math.sin(math.pi * (0.18 + 0.52 * t))); off = nn * (0.0042 * (i % 2) + 0.002 * i / count - 0.003)
            feather(b + off - d * 0.01, d, L, w, nn)
        for face_ in (-1, 1):
            for i in range(count - 1):
                t = (i + 0.5) / (count - 1); f_ = t * 0.90 * tot; j = min(tot - 1, int(f_)); b = lead[j].lerp(lead[j + 1], f_ - j); a = math.radians(70 - 58 * t); d = (tips * math.cos(a) + tr * math.sin(a)).normalized()
                feather(b + nn * face_ * (0.013 + 0.003 * (i % 2)) - d * 0.008, d, long * 0.40 * (0.8 + 0.2 * math.sin(math.pi * t)), w * 0.86, nn * face_)
        r = w * 0.40; ct_tube([S - (W - S) * 0.10, S.lerp(W, 0.5) - tr * 0.012, W, W.lerp(Tp, 0.55), Tp], [r * 1.35, r * 1.10, r * 0.92, r * 0.62, r * 0.12], RIM, None, 10, 5, up=nn, flat=0.75, worn=False, sharp=40)
        for t in (0.14, 0.30, 0.46, 0.62):   # bands round the arm
            j = int(t * tot); a_, b_ = lead[j], lead[j + 1]; q = r * (1.42 - 0.9 * t); ct_turned(a_, b_, [(-0.012, q * 0.8), (-0.010, q * 1.05), (0.010, q * 1.05), (0.012, q * 0.8)], GOLD, None, 12, nn, sharp=30)
        q = lead[tot // 2]; ct_horn([q, q - tr * 0.045 + tips * 0.01, q - tr * 0.085 - tips * 0.02], r * 0.62, None, None, 6, 4, 3)
        ct_turned(S - nn * 0.02 - (W - S).normalized() * 0.05, S + (W - S), [(-0.02, r * 1.5), (0.0, r * 2.0), (0.035, r * 1.9), (0.055, r * 1.4)], IRON, None, 14, nn, sharp=30)      # its socket
    for x in (-1, 1):
        v = lambda a, b, c: _V((x * a, b, c))
        steel_wing(v(0.115, -0.265, 1.000), v(0.235, -0.105, 1.330), v(0.400, 0.300, 1.760), v(0.90, -0.28, 0.02), 12, 0.50, 0.076, x)
        steel_wing(v(0.165, -0.120, 0.930), v(0.375, 0.130, 1.110), v(0.640, 0.560, 1.300), v(0.72, -0.30, 0.42), 11, 0.42, 0.070, x)
        steel_wing(v(0.195, 0.030, 0.850), v(0.350, 0.210, 0.905), v(0.560, 0.490, 0.930), v(0.45, -0.20, 0.80), 8, 0.27, 0.058, x)

    # ---- the seat colour: a saddle-cloth over the loins, torn along its hem ----
    module("Accent")
    def cap(u, v, up=0.0):
        a = -118 + 236 * u; q = math.radians(max(-86, min(86, a))); y = 0.075 + 0.245 * v; r = 0.236 - 0.075 * v + 0.012 * v * v + up; z0 = 0.678 - 0.02 * v
        fall = max(0.0, abs(a) - 86) / 32; sx = 1 if a > 0 else -1; side = abs(a) / 118
        x_, z_ = r * math.sin(q), z0 + r * 0.98 * math.cos(q)
        if fall > 0: x_ += sx * (0.010 + 0.022 * fall + 0.012 * math.sin(v * 15) * fall); z_ -= 0.250 * fall * (0.86 + 0.28 * abs(math.sin(v * 7.3 + sx)))
        return (x_ + sx * 0.008 * math.sin(v * 15) * side, y, z_)
    ct_sheet(cap, 34, 8, "accentcloth", "pelvis", thick=0.010, inward=(0, 0.2, 0.60), sharp=60)
    module("Chest")
    for v_ in (0.0, 1.0): ct_tube([_V(cap(0.08 + 0.84 * i / 32, v_, 0.012)) for i in range(33)], [0.0095] * 33, GOLD, "pelvis", 6, 1)
