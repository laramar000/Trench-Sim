# The Sultanate's Assassin (class B, 32 mm, 2026-12-30). Run by make_figures.py in its own names, after figures_sultanate.py and the Sapper's
# file (whose g_*, s_*, sg_* and sp_* helpers it uses); it takes the place of the first one there, made without the owner's pictures.
#
# On the owner's references, cues only: a wound head cloth with a long loose tail, a face hidden behind metal, broad studded shoulders, a cuirass of
# ribs, shaggy fur at the hips, lamed arms and legs, a torn dark cloak. This project's own is that he is a thief of time: a sundial for a brooch, a sand
# glass let into his breastbone, more of them at his belt, a brass dial at his hip, their sand and his eyes alight; the keeled mask; the winged shoulders.
# The seat colour is his head cloth, its tail and the rag at his hip. Empty hands: the page arms him. Every plate names its bone (web/src/anim/plated.ts).
SGC.update(psx_palette(night="4a5059", nightd="272b31", nightl="6c757f", copper="76492a", copperd="3e2414", smithm="6f757a", smithmd="3a3f45", smithml="a3abb0", copperl="a87444", bronze="4e3a2a", bronzed="261a12", bronzel="7d6146", char="35333a", chard="1e1d22", charl="4f4d57", ash="8b8272", ashd="5b5446", ashl="b0a692",
                       wolf="6b6259", wolfd="3c362f", wolfl="9a9082", jet="2c2a2b", jetd="191819", jetl="48454a", tanh="5c4029", tanhd="38261a", tanhl="7e5c3c"))
SGC.update(sandg=Vector((0.98, 0.50, 0.08)), sandgl=Vector((1.0, 0.70, 0.22)), sandgd=Vector((0.80, 0.28, 0.04)))

def assassin():
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 900; PAINT = sg_paint
    TEX_SIZES = {"Body": 512, "Chest": 1024, "Helmet": 768, "Robe": 1024, "Pauldrons": 768, "Greave": 768, "Hip": 768}
    V = Vector; Z = V((0, 0, 1)); sn, cs, rad = math.sin, math.cos, math.radians
    st = sgm(sp_steel("night", wear=0.25), "4a5059"); cu = sgm(sp_steel("bronze", wear=0.0), "4e3a2a"); rim = sgm(sp_flat("copper", 0.7), "76492a"); jet = sgm(s_hide("jet"), "2c2a2b"); lea = sgm(s_hide("tanh"), "5c4029")
    ashc = sgm(s_wool("ash", mud=0.0), "8b8272"); ink = sgm(s_ink, "1c1a17"); fc = sgm(s_face, "cfc4b0"); glow = sgm(s_glow("sandg"), "ffa030"); wolf = sgm(s_fur("wolf"), "6b6259"); trous = sgm(s_wool("char", folds=1, mud=0.5), "35333a")
    sk = sgm(sg_body(s_hide("jet"), s_wool("char", mud=0), s_wool("char"), s_hide("jet"), s_hide("jet"), s_hide("jet"), s_wool("ash", mud=0)), "2c2a2b")
    sg_man("averagemuscle-minweight", 5, 1000, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, jet, arms_out=0.03, lean=0.17)
    hb = bpy.data.objects["human"]; toes = {}
    for s, x in (("L", 1), ("R", -1)):
        a = JOINTS[f"foot.{s}"]; vs = [v.co.copy() for v in hb.data.vertices if v.co.x * x > 0 and v.co.z < a.z]; t = max(vs, key=lambda q: (q - a).to_2d().length if q.y < a.y else 0)
        d = V((t.x - a.x, t.y - a.y, 0)).normalized(); toes[s] = (a, d, max((q - a).dot(d) for q in vs), min(q.z for q in vs))
    toeless_feet(sk); H = SgHead(); pants = []
    for s, x in (("L", 1), ("R", -1)):   # close trousers, folded, into the greaves
        h, k, a = JOINTS[f"upperleg01.{s}"] + Z * 0.03, JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; rs = []
        for j, (t, r_) in enumerate(((0.0, 0.088), (0.18, 0.090), (0.36, 0.086), (0.54, 0.080), (0.72, 0.073), (0.88, 0.067), (1.0, 0.065), (1.1, 0.064), (1.24, 0.060))):
            c = h.lerp(k, t) if t <= 1 else k.lerp(a, t - 1); d = (k - h).normalized().lerp((a - k).normalized(), sstep((t - 0.8) / 0.4)).normalized(); f_ = (V((0, -1, 0)) - d * -d.y).normalized(); sd = f_.cross(d)
            rs.append([c + (sd * sn(q) + f_ * cs(q)) * r_ * (1 + 0.05 * sn(q * 4 + j * 1.3 + x)) for q in (2 * math.pi * i / 12 for i in range(12))])
        pants.append(g_loft(rs, trous, None, caps=(False, False), sharp=80))
    bpy.context.view_layer.update()
    def rail(pts, r, m, bone=None, closed=False, sides=4): return g_bead(pts, r, m, bone, closed, sides)

    # ================ legs: pointed shoes of plate, lamed shins, winged knees, plates down the thighs ================
    module("Greave"); plates = []
    for s, x in (("L", 1), ("R", -1)):
        h, k, a = JOINTS[f"upperleg01.{s}"], JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; lb, ub = f"lowerleg.{s}", f"upperleg.{s}"; _, fd, ln, fz = toes[s]; sd = Z.cross(fd); g = V((a.x, a.y, fz)); rings = []
        for t, z, w, hh in ((ln - 0.15, 0.046, 0.055, 0.050), (ln - 0.09, 0.038, 0.058, 0.041), (ln - 0.03, 0.031, 0.052, 0.033), (ln + 0.02, 0.026, 0.034, 0.025), (ln + 0.058, 0.026, 0.014, 0.013), (ln + 0.075, 0.034, 0.003, 0.003)):
            rings.append([g + fd * t + Z * max(z + sn(q) * hh, 0.001) + sd * cs(q) * w for q in (2 * math.pi * i / 8 for i in range(8))])
        g_loft(rings, st, lb, caps=(False, True), sharp=50)
        for r_ in rings[:3]: rail([p + Z * 0.002 for p in r_ if p.z > fz + 0.012], 0.0075, rim, lb, sides=3)
        L = (k - a).length; b0 = a - Z * 0.02; d = (k - b0).normalized(); fr = (fd - d * fd.dot(d)).normalized()
        g_turn(b0, k, [(0.0, 0.050), (0.06, 0.046), (0.12, 0.049), (0.22, 0.061), (L * 0.80, 0.062), (L * 0.88, 0.059)], jet, lb, 11, fr, caps=(False, False), sharp=70)
        _, u1, u2 = g_frame(b0, k, fr); rnd_ = lambda t, r, q, kl=0.0: b0 + d * t + (u1 * sn(q) + u2 * cs(q)) * (r + kl * max(0.0, cs(q)) ** 6)
        for t0, t1, r0, r1 in ((0.05, 0.155, 0.051, 0.059), (0.135, 0.245, 0.056, 0.069), (0.225, L * 0.86, 0.065, 0.069)):   # keeled lames, each over the one under it, their lower edges drawn down to a point
            A = [rad(-92 + 184 * i / 8) for i in range(9)]; lo = [rnd_(t0 - 0.026 * max(0.0, 1 - abs(q)), r0 + 0.006, q, 0.012) for q in A]; hi = [rnd_(t1, r1, q, 0.012) for q in A]
            g_loft([lo, hi], st, lb, closed=False, thick=0.008, sharp=40); rail(lo, 0.0085, rim, lb)
        c = k + fr * 0.050; bn = f"{ub}+{lb}"; ot = Z.cross(fr).normalized(); ot = ot if ot.x * x > 0 else -ot
        g_turn(c, c + fr, [(-0.035, 0.068), (0.006, 0.066), (0.028, 0.045), (0.050, 0.006)], st, bn, 8, Z); g_turn(c, c + fr, [(-0.024, 0.071), (-0.010, 0.075), (0.002, 0.069)], rim, bn, 8, Z, caps=(False, False))
        w0 = c - fr * 0.03 + ot * 0.053; g_mesh([w0 + Z * 0.040, w0 - Z * 0.046, w0 + ot * 0.040 - fr * 0.050 - Z * 0.022, w0 + ot * 0.052 - fr * 0.078 + Z * 0.040, w0 + ot * 0.034 - fr * 0.032 + Z * 0.036], [(0, 1, 2, 3, 4)], cu, bn, thick=0.012)   # its wing
        d = (h - k).normalized(); fr = V((0.30 * x, -1, 0)); _, u1, u2 = g_frame(k, h, fr); th = lambda t, r, q: k + d * t + (u1 * sn(q) + u2 * cs(q)) * (r + 0.010 * max(0.0, cs(q)) ** 6)
        for t0, t1, r0, r1 in ((0.075, 0.180, 0.076, 0.083), (0.160, 0.275, 0.084, 0.092)):
            A = [rad(-74 + 148 * i / 8) for i in range(9)]; lo = [th(t0 - 0.024 * max(0.0, 1 - abs(q)), r0 + 0.008, q) for q in A]; hi = [th(t1, r1, q) for q in A]
            g_loft([lo, hi], st, ub, closed=False, thick=0.008, sharp=40); rail(lo, 0.0085, rim, ub); g_studs([(th(t0 + 0.034, r0 + 0.009, q), (u1 * sn(q) + u2 * cs(q))) for q in (-0.95, 0.95)], rim, ub, 0.012); plates.append(scn.collection.objects[-3])

    # ================ the trunk: a black jack, a cuirass of ribs ================
    module("Chest"); under, _ = sg_shell([(0.98, 0.014), (1.08, 0.012), (1.18, 0.014), (1.28, 0.014), (1.36, 0.012), (1.41, 0.006)], jet, "chest", 22)
    for z in (1.028, 1.068, 1.108): rail(sg_ring(z, 16, 0.009, (-118, 118)), 0.015, lea if z != 1.068 else jet, "chest")   # the belly: padded rolls
    bpy.context.view_layer.update(); lap = [under]; AZ = (7, 20, 34, 50, 68, 88, 108, 128); SEC = ((-0.021, -0.004), (-0.013, 0.010), (0.002, 0.015), (0.012, 0.006), (0.015, -0.004))
    for zc in (1.342, 1.292, 1.242, 1.194, 1.150):
        for x in (1, -1):
            rs = []
            for j, a in enumerate(AZ):   # up and out from the breastbone, then round and down to the back
                z = zc + 0.052 * sn(rad(min(a, 90) * 1.3)) - 0.050 * max(0, (a - 60) / 68) - 0.032; z = min(z, 1.385); c = sg_mid(z); d = V((sn(rad(a * x)), -cs(rad(a)), 0)); R_ = sg_ring(z, 72, 0.017); at = (a * x / 5) % 72; i_ = int(at); p = R_[i_].lerp(R_[(i_ + 1) % 72], at - i_); k_ = 0.5 if j in (0, 7) else 1.0
                rs.append([p + Z * (u * (0.7 + 0.3 * k_)) + d * (o * k_ + 0.002) for u, o in SEC])
            lap.append(g_loft(rs, cu, "chest", sharp=65))
    # the breastbone: a keeled blade of steel, a sand glass let into its head
    rs = []; X = V((1, 0, 0))
    for z, w in ((1.368, 0.030), (1.33, 0.040), (1.26, 0.034), (1.17, 0.026), (1.10, 0.017), (1.066, 0.004)): p, d = sg_front(z, 0, 0.026, [under]); rs.append([p - X * w - d * 0.016, p - X * w * 0.7 + d * 0.006, p + d * 0.022, p + X * w * 0.7 + d * 0.006, p + X * w - d * 0.016])
    g_loft(rs, st, "chest", sharp=30); rail([r[0] + V((0, -0.010, 0)) for r in rs] + [r[-1] + V((0, -0.010, 0)) for r in rs[::-1][1:]], 0.0075, rim, "chest")
    def glass(c, up, out, s, bone):   # a sand glass: two brass caps, posts, the bulbs with their lit sand
        up = up.normalized(); out = (out - up * out.dot(up)).normalized(); sd_ = up.cross(out)
        for a, b in ((c - up * s, c), (c + up * s, c)): g_turn(a, b, [(0, s * 0.62), (s * 0.24, s * 0.62), (s * 0.28, s * 0.4)], rim, bone, 7, out)
        g_turn(c - up * s * 0.76, c + up, [(0, s * 0.46), (s * 0.34, s * 0.44), (s * 0.76, s * 0.11), (s * 1.18, s * 0.44), (s * 1.52, s * 0.46)], glow, bone, 7, out, caps=(False, False))
        for q in (-1.0, 1.0, 3.1): e = (sd_ * sn(q) + out * cs(q)) * s * 0.53; rail([c - up * s * 0.8 + e, c + up * s * 0.8 + e], s * 0.085, rim, bone, sides=3)
    p, d = sg_front(1.312, 0, 0.046, [under]); glass(p + d * 0.008, Z, d, 0.040, "chest")
    r = [sg_ring(z, 8, o, (128, 232)) for z, o in ((1.10, 0.020), (1.22, 0.026), (1.35, 0.022))]; lap.append(g_loft(r, st, "chest", closed=False, thick=0.010)); bpy.context.view_layer.update()   # the back plate, seen when the cloak swings

    # ================ arms ================
    for s, x in (("L", 1), ("R", -1)):
        sg_sleeve(s, trous, 0.05, 1.10, 0.068, 0.062, 0.05, n=10, bone=f"upperarm.{s}"); scn.collection.objects[-1].modifiers.clear(); e, w = JOINTS[f"lowerarm01.{s}"], JOINTS[f"wrist.{s}"]; b = f"lowerarm.{s}"; ot = V((x, 0.1, 0.0)); d, u1, u2 = g_frame(e, w, ot); L = (w - e).length
        sg_bracer(s, jet, None, 0.10, 0.98, 0.052, 0.043, seg=9).modifiers.clear()
        P_ = lambda t, r, q: e + d * t + (u1 * sn(q) + u2 * cs(q)) * r
        for t0, t1, r0, r1 in ((0.76, 1.02, 0.048, 0.053), (0.50, 0.80, 0.053, 0.058), (0.20, 0.55, 0.058, 0.059)):   # lames on the outside, each drawn to a point toward the hand
            A = [rad(-112 + 224 * i / 8) for i in range(9)]; hi = [P_(t0 * L, r0 + 0.004, q) for q in A]; lo = [P_(t1 * L + 0.018 * max(0.0, 1 - abs(q)), r1 - 0.002, q) for q in A]; g_loft([hi, lo], st, b, closed=False, thick=0.007, sharp=40); rail(lo, 0.0078, rim, b)
        c = e + u2 * 0.030 - d * 0.012; g_turn(c, c + u2, [(0.0, 0.056), (0.022, 0.049), (0.040, 0.026), (0.074, 0.003)], st, b, 8, d); g_turn(c, c + u2, [(-0.004, 0.056), (0.006, 0.061), (0.016, 0.056)], rim, b, 8, d, caps=(False, False))   # the elbow, spiked

    # ================ shoulders: broad studded wings over two lames ================
    module("Pauldrons")
    for s, x in (("L", 1), ("R", -1)):
        j0, j1 = JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"]; ad = (j1 - j0).normalized(); ot = V((x, 0, 0)); ot = (ot - ad * ot.dot(ad)).normalized(); up = -ad; fb = ot.cross(up).normalized(); fb = -fb if fb.y > 0 else fb; C = j0 + ad * 0.032 - V((x, 0, 0)) * 0.014; u = f"upperarm.{s}"
        way = lambda f, t: ((up * cs(f) + ot * sn(f)) * cs(t) + fb * sn(t)); far = []
        for f in (-12, 18, 48, 76, 96):
            for t in (-58, -30, 0, 30, 58):
                w = way(rad(f), rad(t)); at = _cast([hb], C + w * 0.17, -w, 0.0)
                if at is not None and (at - C).dot(w) > 0: far.append((at - C).dot(w))
        R = min(0.108, max(far + [0.090]) + 0.010); print("PAD", s, round(R, 3)); ts = [rad(v) for v in (-88, -66, -44, -22, 0, 22, 44, 66, 88)]
        pt = lambda f, t, o=0.0: C + way(rad(f), t) * (R + o) + fb * 0.016 * sn(t)
        g = [[pt(f, t, o + 0.010 * max(0.0, 1 - abs(t) / 0.5) * (f > 0)) for t in ts] for f, o in ((-48, -0.004), (-20, 0.004), (12, 0.008), (42, 0.006), (70, 0.004))]
        g.append([pt(92 + 14 * max(0.0, 1 - abs(t) / 0.8) - 10 * abs(sn(t)) ** 3, t, 0.020) for t in ts])   # its lower edge flares, drawn to a point
        g_loft(g, st, u, closed=False, thick=0.010, sharp=48); rail([r_[0] for r_ in g] + g[-1][1:-1] + [r_[-1] for r_ in reversed(g)] + g[0][1:-1][::-1], 0.0100, rim, u, True)
        rail([q_ + way(rad(72), t) * 0.004 for q_, t in zip(g[4], ts)][1:-1], 0.0075, rim, u, sides=3)
        g_studs([(pt(f, rad(t), 0.006), way(rad(f), rad(t))) for f, t in ((44, -46), (44, 46), (8, -40), (8, 40), (30, 0))], rim, u, 0.016)
        for t0, t1, r0, r1 in ((0.010, 0.078, R - 0.006, R + 0.002),):
            hi = [C + ad * t0 + (ot * cs(q) + fb * sn(q)) * r0 for q in ts]; lo = [C + ad * (t1 + 0.022 * max(0.0, 1 - abs(q) / 0.8)) + (ot * cs(q) + fb * sn(q)) * r1 for q in ts]
            g_loft([hi, lo], st, u, closed=False, thick=0.008, sharp=60); rail(lo, 0.0095, rim, u)

    # ================ hips: shaggy fur in two tiers, the belt, sand glasses, a dial ================
    module("Hip"); n = 28
    def tier(z0, z1, o0, o1, seed):
        r_ = _rnd.Random(seed); rs = []
        for j, t in enumerate((0, 0.3, 0.65, 1.0)):
            row = []
            for i in range(n):
                q = 360 * i / n; z = z0 + (z1 - z0) * t; c = sg_mid(max(z, 0.90)); d = V((sn(rad(q)), -cs(rad(q)), 0)); c = V((c.x, c.y, z)); at = _cast([hb, *pants], c + d * 0.6, -d, 0.0); ln_ = min(max((at - c).length if at is not None else 0.17, 0.135), 0.220)
                row.append(c + d * (ln_ + o0 + (o1 - o0) * t + (0.012 if (i + j) % 2 else -0.004)) - Z * ((0.040 if i % 2 else -0.012) * (j == 3) + r_.uniform(0, 0.016) * (j > 1)))
            rs.append(row)
        for j in (1, 2, 3): rs[j] = [p.lerp((rs[j][i - 1] + rs[j][(i + 1) % n]) / 2, 0.25) for i, p in enumerate(rs[j])]
        return g_loft(rs, wolf, "pelvis", caps=(False, False), sharp=80, thick=0.012)
    f1 = tier(0.985, 0.905, 0.008, 0.012, 3); bpy.context.view_layer.update(); tv, tf = [], []; r_ = _rnd.Random(5)   # over it the shag: locks laid round, each a curved wedge
    for z0, k_, ln_, o_ in ((0.925, 17, 0.095, 0.010), (0.968, 19, 0.095, 0.020)):
        for i in range(k_):
            q = 360 * (i + 0.5 * (z0 > 0.95) + r_.uniform(-0.2, 0.2)) / k_; c = sg_mid(max(z0, 0.92)); c.z = z0; d = V((sn(rad(q)), -cs(rad(q)), 0)); at = _cast([f1], c + d * 0.6, -d, 0.0) or c + d * 0.2; sd = Z.cross(d); L_ = ln_ * r_.uniform(0.8, 1.2); sw = r_.uniform(-0.022, 0.022); b = len(tv); p0 = at + d * o_
            for t, w, o2 in ((0.0, 0.030, 0.0), (0.45, 0.027, 0.014), (0.78, 0.016, 0.014)): m0 = p0 - Z * L_ * t + d * o2 + sd * sw * t * t; tv += [m0 - sd * w - d * 0.012, m0 + d * 0.012, m0 + sd * w - d * 0.012]
            tv.append(p0 - Z * L_ + d * 0.004 + sd * sw); tf += [(b + 3 * j_ + e, b + 3 * j_ + e + 1, b + 3 * j_ + e + 4, b + 3 * j_ + e + 3) for j_ in range(2) for e in range(2)] + [(b + 3 * j_ + 2, b + 3 * j_, b + 3 * j_ + 3, b + 3 * j_ + 5) for j_ in range(2)] + [(b + 6, b + 7, b + 9), (b + 7, b + 8, b + 9), (b + 8, b + 6, b + 9), (b, b + 1, b + 2)]
    f2 = g_mesh(tv, tf, wolf, "pelvis", 60); bpy.context.view_layer.update()
    belt, br = sg_shell([(0.968, 0.032), (0.976, 0.044), (1.022, 0.040), (1.030, 0.024)], lea, "pelvis", 22); bpy.context.view_layer.update()
    for q in (br[1], br[2]): rail([p + (p - sg_mid(p.z)).normalized() * 0.002 for p in q], 0.0075, jet, "pelvis", True, 3)
    at_belt = lambda a, z, o: sg_front(z, a, o, [belt])
    p, d = at_belt(4, 0.998, 0.0); g_turn(p - d * 0.008, p + d, [(0, 0.056), (0.014, 0.053), (0.020, 0.040), (0.016, 0.036)], rim, "pelvis", 10, Z); g_turn(p, p + d, [(0.0, 0.038), (0.012, 0.030), (0.028, 0.004)], st, "pelvis", 8, Z)
    for a, z in ((-58, 0.912), (-34, 0.906)):   # hung close under the belt, a strap over it
        p, d = sg_front(z, a, 0.024, [f1, f2, *pants]); q0, _ = at_belt(a, 1.018, 0.006); q1, _ = at_belt(a, 0.980, 0.008); rail([q0 + Z * 0.008 - d * 0.012, q0, q1, p + Z * 0.050], 0.0105, jet, "pelvis"); glass(p, Z, d, 0.044, "pelvis")
    p, d = sg_front(0.885, 76, 0.030, [f1, f2, *pants]); t, _ = at_belt(76, 1.0, 0.006); sd = Z.cross(d).normalized(); C_, D_ = p.copy(), d.copy()   # the dial: a graduated ring, a smaller one off its middle, its rule
    def dial(p_, n_, ao):
        q = p_ - C_; u_, v_ = q.dot(sd), q.dot(Z); h_ = math.hypot(u_, v_) / 0.072; an = math.degrees(math.atan2(u_, v_)) % 30
        if n_.dot(D_) < 0.5: return sl("copperd", p_, n_, ao)
        if (0.72 < h_ < 0.92 and an < 8) or 0.64 < h_ < 0.72 or abs(math.hypot(u_, v_ + 0.018) - 0.026) < 0.004: return SGC["ink"]
        return sl(tone("copper", n_, 0.3), p_, n_, 1.0, metal=True)
    g_turn(p - d * 0.022, p + d, [(0, 0.072), (0.030, 0.072), (0.034, 0.066)], sgm(dial, "8a5a34"), "pelvis", 14, Z); rail([p + d * 0.018 - Z * 0.052 + sd * 0.03, p + d * 0.018 + Z * 0.052 - sd * 0.03], 0.007, st, "pelvis", sides=3); g_turn(p + d * 0.010, p + d, [(0, 0.014), (0.016, 0.011), (0.02, 0.003)], st, "pelvis", 6, Z)
    rail([p + Z * 0.070 + d * 0.004, (p + Z * 0.08).lerp(t, 0.5) + d * 0.012, t], 0.010, jet, "pelvis")
    # the rag of the seat colour: from the belt over his left thigh, torn
    NX, NZ = 5, 8; c = sg_mid(0.95); P = [[None] * NX for _ in range(NZ + 1)]
    for i in range(NX):
        u_ = i / (NX - 1) - 0.5; w = 0.0
        for j in range(NZ + 1):
            z = 0.972 - 0.27 * j / NZ - (0.05 * (i % 2) - 0.02 * i if j == NZ else 0); q, d = sg_front(z, 44 + u_ * (34 + 6 * j / NZ), 0.0, [f1, f2, *pants, *plates]); w = max(w - 0.030, min((q - V((c.x, c.y, z))).to_2d().length, 0.40)); P[j][i] = V((c.x, c.y, z)) + d * (w + 0.018 + 0.007 * (-1) ** i * min(1, j / 3))
    o = g_loft(P, "accentcloth", None, closed=False, thick=0.010, sharp=80); ride(o, "upperleg.L"); th_ = RIG_BONES.index("upperleg.L") + 1; ride_ = o.data.attributes["bone"].data   # with the thigh it lies on, so that no stride goes through it
    if "pelvis" not in RIG_BONES: RIG_BONES.append("pelvis")
    if "pelvis+upperleg.L" not in RIG_BONES: RIG_BONES.append("pelvis+upperleg.L")
    for v in o.data.vertices: ride_[v.index].value = RIG_BONES.index("pelvis") + 1 if v.co.z > 0.95 else RIG_BONES.index("pelvis+upperleg.L") + 1 if v.co.z > 0.89 else th_

    # ================ the cloak: from under his scarf, torn into long tails ================
    module("Robe"); NC = 25; ROW = [(1.440, 0.095), (1.40, 0.130), (1.32, 0.155), (1.20, 0.172), (1.05, 0.192), (0.92, 0.215), (0.80, 0.240), (0.68, 0.265), (0.56, 0.290), (0.44, 0.312)]
    cut = [0.0, 0.10, 0.20, 0.05, 0.16, 0.02, 0.13, 0.26, 0.08, 0.0, 0.17, 0.06, 0.22, 0.03, 0.12, 0.0, 0.19, 0.09, 0.27, 0.05, 0.15, 0.01, 0.14, 0.30, 0.22]
    y0 = sg_mid(1.2).y + 0.01; own = [hb, *lap, f1, f2, belt, *pants]; G = []; last = [0.0] * NC
    for j, (z, r0) in enumerate(ROW):   # it falls close between the shoulders and swings out behind him, to his left
        t = j / (len(ROW) - 1); row = []; a0, a1 = 116 - 22 * t, 244 - 2 * t; far = []
        for i in range(NC):
            q = rad(a0 + (a1 - a0) * i / (NC - 1)); d = V((sn(q), -cs(q), 0)); c = V((0, y0, z)); hit = [(at - c).length for e in (-0.05, -0.02, 0.02, 0.05) for at in [_cast(own, c + Z * e + d * 0.7, -d, 0.0)] if at is not None and z < 1.38 and (at - c).length < 0.42]; far.append(max([r0, last[i]] + [h_ + 0.030 for h_ in hit]))
        last = [max(far[max(i - 1, 0):i + 2]) for i in range(NC)]
        for i in range(NC):
            u_ = i / (NC - 1); q = rad(a0 + (a1 - a0) * u_); d = V((sn(q), -cs(q), 0)); z_ = z + cut[i] * sstep((t - 0.62) / 0.38) + 0.10 * t * t * sstep(1 - u_ * 1.6)
            row.append(V((0, y0, z_)) + d * (last[i] + (0.006 + 0.030 * t) * (1 + sn(u_ * math.pi * 9 + 0.7 * sn(u_ * 7)))) + V((0.09 * t * t, 0.07 * t * t, 0)))
        G.append(row)
    clw = s_wool("char", folds=1, mud=0.6)
    def s_cloak(p, n_, ao):   # his device in worn bone paint on the back, a dial in few broad strokes, that reads across the table; the torn foot frays pale
        a_, v_ = p.x - 0.012, (p.z - 1.08) * 0.92; h_ = math.hypot(a_, v_)
        if p.y > y0 + 0.06 and h_ < 0.150 and (h_ < 0.105 or _nzs.noise(p * 22) < 0.45):
            m0, m1 = sorted((abs(a_), abs(v_))); by = lambda x_, z_, l_: 0 < a_ * x_ + v_ * z_ < l_ and abs(a_ * z_ - v_ * x_) < 0.014
            if h_ > 0.112 or (m0 < 0.013 and m1 > 0.078) or by(0.0, 1.0, 0.070) or by(-0.87, -0.5, 0.055): return sl("ash", p, n_, ao)
        if _nzs.noise(V((p.x * 40, p.y * 40, p.z * 9))) > 0.5 and p.z < 0.70: return sl("charl", p, n_, ao)
        return clw(p, n_, ao)
    o = g_loft(G, sgm(s_cloak, "35333a"), None, closed=False, thick=0.012, sharp=80); ride(o, "chest"); at_ = o.data.attributes["bone"].data
    for v in o.data.vertices:   # the trunk's down to the hips (else an arm that hangs close drags it along); below that the page hangs it
        if v.co.z < 0.80: at_[v.index].value = 0

    # ================ the head: scarf, keeled mask, wound cloth ================
    module("Helmet"); ny = NECK.y
    for z, r0, f_, tl in ((1.412, 0.128, 0.031, 0.4), (1.446, 0.110, 0.029, 2.4), (1.476, 0.100, 0.025, 4.6)): rail([V((sn(q) * r0, ny - 0.014 - cs(q) * r0 * 1.02, z - 0.026 * cs(q) + 0.016 * sn(q + tl))) for q in (2 * math.pi * k / 16 for k in range(16))], f_, ashc, "head", True, 6)
    US = [0.072, 0.050, 0.030, 0.012, -0.006, -0.028, -0.054, -0.082, -0.108, -0.132, -0.150]; NB = 14; g = []
    rr = lambda u_: 0.106 if u_ > -0.03 else 0.106 - 0.044 * ((-0.03 - u_) / 0.12) ** 1.3
    F = lambda x, u_, o=0.0: H(x, u_, 1.12 * math.sqrt(max(rr(u_) ** 2 - x * x, 0.0)) + 0.036 * math.exp(-(x / 0.022) ** 2) * sstep((0.06 - u_) / 0.07) * (1.0 if u_ > -0.09 else max(0.35, 1 - (-0.09 - u_) / 0.09)) + o)
    base = sp_steel("smithm", wear=0.15)
    for u_ in US:
        xs = [rr(u_) * sn(rad(-76 + 152 * i / NB)) for i in range(NB + 1)]; g.append([F(x_, u_, -0.016 * math.exp(-((abs(x_) - 0.046) / 0.028) ** 2 - ((u_ - 0.004 - 0.20 * abs(x_)) / 0.016) ** 2)) for x_ in xs])
    g_loft(g, sgm(base, "868c8f"), "head", closed=False, thick=0.008, sharp=38); rail([r[0] for r in g] + g[-1][1:-1] + [r[-1] for r in g][::-1], 0.0095, rim, "head")
    for x in (1, -1):   # the eyes: narrow, slanted, lit; a copper brow over each
        g_mesh([F(x * a_, b, -0.010) for a_, b in ((0.020, 0.001), (0.046, 0.019), (0.074, 0.026), (0.070, 0.013), (0.044, 0.002))], [(0, 1, 2, 3, 4)], glow, "head", thick=0.004)
        g_mesh([F(x * a_, b, -0.014) for a_, b in ((0.012, -0.007), (0.018, 0.010), (0.046, 0.030), (0.082, 0.036), (0.078, 0.004), (0.044, -0.010))], [(0, 1, 2, 3, 4, 5)], ink, "head", thick=0.004)
        rail([F(x * a_, b, 0.003) for a_, b in ((0.006, 0.012), (0.024, 0.026), (0.050, 0.041), (0.082, 0.046))], [0.009, 0.0105, 0.010, 0.006], rim, "head")
    for x in (1, -1):   # breathing slits, a fan of three under each cheek
        for k_ in range(3): a_, u0, u1_ = 0.024 + 0.0175 * k_, -0.050 + 0.006 * k_, -0.096 + 0.014 * k_; g_mesh([F(x * (a_ + e), u_, 0.0015) for e, u_ in ((-0.0045, u0), (0.0045, u0 + 0.002), (0.0032, u1_ + 0.003), (-0.0032, u1_))], [(0, 1, 2, 3)], ink, "head", thick=0.003)
    rail([F(0, u_, 0.002) for u_ in (0.056, 0.02, -0.02, -0.06, -0.10, -0.145)], [0.006, 0.008, 0.008, 0.007, 0.006, 0.004], rim, "head")   # its keel
    H.turn([(0.03, 0.106, -0.006), (-0.04, 0.108, -0.010), (-0.10, 0.104, -0.012), (-0.17, 0.100, -0.012)], ashc, 14, 1.06, arc=(62, 298), thick=0.010, cap=False)   # the cloth over his nape
    # the wound cloth: turns crossed over the brow, a low crown gathered at the back
    for i, (u_, r, f_, ph, tl) in enumerate(((0.080, 0.110, 0.025, 0.0, 0.014), (0.098, 0.113, 0.024, 2.0, 0.030), (0.108, 0.113, 0.024, 4.6, 0.032), (0.126, 0.104, 0.025, 0.9, 0.028), (0.140, 0.092, 0.025, 3.7, 0.026))): rail(H.ring(u_, r, 18, 1.10, tilt=tl, ph=ph, fw=-0.004 - 0.004 * i), f_, "accentcloth", "head", True, 6)
    H.turn([(0.11, 0.100, -0.012), (0.165, 0.080, -0.018), (0.188, 0.045, -0.022), (0.194, 0.006, -0.024)], "accentcloth", 14)
    kn = H(-0.070, 0.090, -0.112); g_ball(kn, 0.036, "accentcloth", "head", (1, 1, 1.1), 8, 5)
    for ln_, dx, w0, ph in ((0.50, 0.16, 0.042, 0.0), (0.36, -0.09, 0.032, 1.9)):   # its two loose ends: out from the knot, then down his back, turning over as they hang
        rows = []; K = 12; c = kn.copy()
        for j in range(K):
            t = j / (K - 1); a_ = rad(-22 - 56 * sstep(t * 1.5) + 26 * sn(t * 7.0 + ph) * t); way_ = V((dx * (0.5 + sn(t * 4.2 + ph)), cs(a_), sn(a_))).normalized(); c = c + way_ * (ln_ / (K - 1)); tw = 0.9 * sn(t * 5.0 + ph); w = w0 * (0.40 + 0.75 * sstep(t * 2.6)) * (1 - 0.35 * t)
            ax = (V((1, 0, 0)) * cs(tw) + way_.cross(V((1, 0, 0))) * sn(tw)).normalized(); nn = way_.cross(ax).normalized()
            rows.append([c + ax * w * e + nn * 0.010 * (-1) ** m_ + way_ * 0.030 * ((m_ % 2) * 1.6 - 0.4) * (j == K - 1) for m_, e in enumerate((-1, -0.35, 0.35, 1))])
        g_loft(rows, "accentcloth", "head", closed=False, thick=0.009, sharp=80)
    # the sundial he wears for a brooch, over his right brow
    q = rad(-24); d = (H.a * sn(q) + H.f * cs(q) + H.u * 0.15).normalized(); c = H(0.140 * sn(q), 0.104, 0.140 * 1.1 * cs(q) - 0.004); g_turn(c, c + d, [(-0.012, 0.036), (0.004, 0.036), (0.010, 0.030), (0.007, 0.024)], rim, "head", 10, H.u); g_turn(c + d * 0.004, c + d, [(0, 0.024), (0.006, 0.020), (0.008, 0.003)], glow, "head", 8, H.u)
    _, e1, e2 = g_frame(c, c + d, H.u)
    for k_ in range(8): a_ = 2 * math.pi * (k_ + 0.5) / 8; w_ = e1 * sn(a_) + e2 * cs(a_); g_turn(c + w_ * 0.032, c + w_ * 0.06, [(0, 0.0085), (0.024 if k_ % 2 else 0.016, 0.001)], rim, "head", 4, d)
    module("Body")


FIG_SULTANATE["assassin"] = assassin; RAGDOLL.add("assassin")
