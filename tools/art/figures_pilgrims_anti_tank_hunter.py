# The Anti-Tank Hunter, a mercenary of the Pilgrims and the Principality (40 mm, 2026-12-25). Run by make_figures.py in its own names.
#
# On the owner's references, cues only: a very tall, starved, long-limbed grey man, bare above the waist, his ribs standing out; an iron helm with
# no eyes, only breathing holes, sunk forward between his shoulders; belts of heavy rounds about his waist and hanging before it; shield-shaped
# plates over his thighs and plate on his legs. This project's own: the keeled helm with its brow band and slanted rows of holes, the leather
# shoulder pad his gun lies on, the riveted iron over his fists (he fights with them), and the tally of killed engines scratched on a thigh plate.
# The seat colour is the rag round his neck, its tail down his back, and the torn cloth behind his hips. His hands are empty: the page gives him
# the gun (web/src/anim/loadout.ts). Few, chunky shapes; the ribs, rust and rivets are painted as every figure's are.


def ath_mesh(vs, fs, m, thick=0.0):
    import bmesh as _bm
    me = bpy.data.meshes.new("ath"); me.from_pydata([tuple(v) for v in vs], [], fs); me.validate()
    bm = _bm.new(); bm.from_mesh(me); _bm.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    for p_ in me.polygons: p_.use_smooth = True
    o = bpy.data.objects.new("ath", me); scn.collection.objects.link(o)
    if thick: s_ = o.modifiers.new("sol", "SOLIDIFY"); s_.thickness = thick; s_.offset = 1
    return add(o, m)


def ath_loft(rings, m, caps=(True, True)):
    n = len(rings[0]); vs = [v for r in rings for v in r]
    fs = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(len(rings) - 1) for i in range(n)]
    if caps[0]: fs.append(tuple(range(n))[::-1])
    if caps[1]: fs.append(tuple((len(rings) - 1) * n + i for i in range(n)))
    return ath_mesh(vs, fs, m)


def ath_turned(a, b, prof, m, front, n=10, keel=0.0, flat=1.0, caps=(True, True)):   # rings (how far along from a, radius) round the line a to b, a keel down its front
    d = (b - a).normalized(); f = (front - d * front.dot(d)).normalized(); s = d.cross(f)
    def at(t, r, q): c, k = math.cos(q), max(0.0, math.cos(q)); return a + d * t + (f * c * (1 + keel * k ** 5) + s * math.sin(q) * flat) * r
    return ath_loft([[at(t, r, 2 * math.pi * i / n) for i in range(n)] for t, r in prof], m, caps)


def ath_rounds(at, long, r, m="round"):   # cartridges: (middle, the way they point), five-sided, all one part
    vs, fs, n = [], [], 5
    for c, d in at:
        d = d.normalized(); u = d.cross(Vector((0.3, 0.2, 1))).normalized(); w = d.cross(u); k = len(vs)
        for t, q in ((-0.5, 1.0), (0.14, 1.0), (0.24, 0.66)):
            vs += [c + d * (t * long) + (u * math.cos(2 * math.pi * i / n) + w * math.sin(2 * math.pi * i / n)) * r * q for i in range(n)]
        vs.append(c + d * long * 0.5)
        fs += [(k + j * n + i, k + j * n + (i + 1) % n, k + (j + 1) * n + (i + 1) % n, k + (j + 1) * n + i) for j in range(2) for i in range(n)]
        fs += [(k + 2 * n + i, k + 2 * n + (i + 1) % n, k + 3 * n) for i in range(n)] + [tuple(k + i for i in range(n))[::-1]]
    return ath_mesh(vs, fs, m)


ATH_PLATE = [(-0.092, 0.0), (0.092, 0.0), (0.118, -0.09), (0.106, -0.26), (0.0, -0.40), (-0.106, -0.26), (-0.118, -0.09)]   # a thigh plate's outline
def ath_edge(x, z):   # how far inside that outline a point lies
    c = ATH_PLATE; e = 9.0
    for (x0, z0), (x1, z1) in zip(c, c[1:] + c[:1]): l = math.hypot(x1 - x0, z1 - z0); e = min(e, ((x - x0) * (z1 - z0) - (z - z0) * (x1 - x0)) / l)
    return e
def ath_half(z):   # and its half width at a height
    c = [ATH_PLATE[i] for i in (1, 2, 3, 4)]
    for (x0, z0), (x1, z1) in zip(c, c[1:]):
        if z >= z1: return x0 + (x1 - x0) * (z0 - z) / (z0 - z1)
    return 0.0


def anti_tank_hunter():
    global BODY_BUDGET, TEX_SIZES, PAINT
    BODY_BUDGET = 3400; TEX_SIZES = {"Body": 1024, "Accent": 1024, "Helmet": 768, "Chest": 512, "Hip": 1408}
    from mathutils import noise as _nz
    import random as _random
    rnd = _random.Random(1917); V_ = Vector; Z = V_((0, 0, 1))
    for k_, c_ in (("flesh", "8a8c88"), ("rib", "8a8c88"), ("knob", "8a8c88"), ("hose", "26282c"), ("greave", "3c3e42"), ("fistplate", "3c3e42"), ("cuff", "3c3e42"), ("helm", "3c3e42"), ("visor", "6a5030"), ("band", "6a5030"),
                   ("tasset", "3c3e42"), ("tassetrim", "6a5030"), ("round", "a07c38"), ("belt", "3a2618"), ("pad", "3a2618"), ("straps", "3a2618"), ("wrap", "6a5c46")): M.setdefault(k_, mat(k_, c_, 0.3, 18))
    LEG = {}
    def pose(r):
        for b in r.data.bones: b.inherit_scale = 'NONE'
        for s in ("L", "R"):   # long in the limb
            for b, k in (("upperarm01", 1.27), ("upperarm02", 1.27), ("lowerarm01", 1.32), ("lowerarm02", 1.32), ("upperleg01", 1.27), ("upperleg02", 1.27), ("lowerleg01", 1.32), ("lowerleg02", 1.32)):
                r.pose.bones[f"{b}.{s}"].scale = (0.94, k, 0.94)
        bpy.context.view_layer.update()
        human.aim(r, "spine03", P(0.0, -0.15, 1.40)); human.aim(r, "spine01", P(0.0, -0.20, 1.66))
        human.aim(r, "neck01", P(0.0, -0.34, 1.60)); human.aim(r, "head", P(0.0, -0.40, 1.80))   # sunk forward, the face a little down
        for s, x, y, toe in (("L", 0.20, -0.10, 16), ("R", -0.18, 0.12, 30)):   # a wide, planted stance; the knee over the toes
            hip = human.world(r, f"upperleg01.{s}", "head"); T = (human.world(r, f"lowerleg01.{s}", "head") - hip).length; S = (human.world(r, f"foot.{s}", "head") - human.world(r, f"lowerleg01.{s}", "head")).length
            LEG.setdefault("z", hip.z - 0.965 * (T + S)); A = V_((x, y, LEG["z"])); a_ = math.radians(toe) * (1 if s == "L" else -1); f = V_((math.sin(a_), -math.cos(a_), 0)); LEG[s] = f
            v = A - hip; D = min(v.length, 0.999 * (T + S)); u = v.normalized(); a = (T * T - S * S + D * D) / (2 * D); b = (f - u * f.dot(u)).normalized(); K = hip + u * a + b * math.sqrt(max(0.0, T * T - a * a))
            for bn in ("upperleg01", "upperleg02"): human.aim(r, f"{bn}.{s}", K)
            for bn in ("lowerleg01", "lowerleg02"): human.aim(r, f"{bn}.{s}", A)
        human.reach(r, "R", P(-0.40, 0.03, 1.10), P(-0.44, -0.12, 0.80)); human.reach(r, "L", P(0.39, 0.03, 1.09), P(0.42, -0.10, 0.78))
    human_body(pose, coat=False, head=None, mitts="flesh", shape="male-young-averagemuscle-minweight", tris=1500,
               dress={"foot": "boots", "shin": "boots", "thigh": "hose", "torso": "flesh", "hand": "flesh"})
    human_ = bpy.data.objects["human"]
    for o in [o for o in MODULES["Body"] if o is not human_]: MODULES["Body"].remove(o); bpy.data.objects.remove(o)   # (his own fists, below)
    for v in human_.data.vertices:   # starved: the belly drawn in under the ribs
        k = math.exp(-((v.co.z - 1.10) / 0.075) ** 2)
        if abs(v.co.x) < 0.2: v.co.x *= 1 - 0.14 * k; v.co.y = v.co.y * (1 - 0.10 * k) + (0.028 * k if v.co.y < 0 else 0)
    human_.data.update()
    def surf(o_, d_, out=0.0):
        ok, at, *_ = human_.ray_cast(o_, d_.normalized()); return None if not ok else at - d_.normalized() * out
    J = JOINTS; FLOOR_ = J["foot.L"].z - 0.085
    # ---- the ribs, the collarbones, the backbone: a little proud, the rest is painted ----
    RIBS = []
    for sx in (1, -1):
        for i in range(6):
            pts = []
            for k in range(7):   # from beside the breastbone out and down round the side
                a = math.radians(16 + 15.5 * k); z = 1.405 - 0.040 * i - 0.052 * math.sin(math.radians(90) * k / 6); u = V_((math.sin(a) * sx, -math.cos(a), 0)); c = V_((0, -0.03, z))
                at = surf(c + u * 0.5, -u, 0.0025)
                if at is not None and abs(at.x) < 0.185: pts.append(at)
            if len(pts) > 3: RIBS.append(pts); hose(pts, 0.0100, "rib", sides=4)
        n0, s0 = V_((0.022 * sx, 0, 0)), J["upperarm01.L" if sx > 0 else "upperarm01.R"]
        pts = [surf(V_((x_ * sx, -0.6, 1.455 + 0.02 * t)), V_((0, 1, 0)), 0.002) for t, x_ in ((0, 0.025), (0.5, 0.075), (1, 0.13))]
        if all(pts): RIBS.append(pts); hose(pts, 0.012, "rib", sides=4)
    for i in range(9):
        at = surf(V_((0, 0.7, 1.05 + 0.050 * i)), V_((0, -1, 0)), -0.004)
        if at is not None: sphere(tuple(at), 0.015, "knob", (0.9, 0.9, 1.1), 6, 4)
    # ---- the neck ----
    fb = FACE_BOX; hc = fb["mid"]; ax, up, fw = fb["ax"], fb["up"], fb["fwd"]
    n1 = hc - up * 0.10 - fw * 0.085; ath_turned(NECK - V_((0, 0, 0.05)), n1, [(0.0, 0.075), (0.06, 0.060), ((n1 - NECK).length + 0.05, 0.052)], "flesh", V_((0, -1, 0)), 8)
    # ---- the fists, ironed over ----
    for s, x in (("L", 1), ("R", -1)):
        w = FISTS[s][0] - FISTS[s][1] * 0.045; d = FISTS[s][1]; e = J[f"lowerarm01.{s}"]; back = (V_((x, 0.15, 0)) - d * V_((x, 0.15, 0)).dot(d)).normalized(); side = d.cross(back).normalized()   # back: of the hand, outward; side: across the knuckles
        def ring(t, wide, deep, off=0.0): return [w + d * t + back * (off + deep * math.copysign(abs(math.cos(q)) ** 0.6, math.cos(q))) + side * (wide * math.copysign(abs(math.sin(q)) ** 0.6, math.sin(q))) for q in (2 * math.pi * i / 8 for i in range(8))]
        ath_loft([ring(-0.02, 0.026, 0.021), ring(0.012, 0.034, 0.025), ring(0.055, 0.047, 0.031, 0.004), ring(0.082, 0.044, 0.026, 0.002)], "flesh")
        for i in range(4):   # the fingers, folded under
            c = w + side * ((i - 1.5) * 0.0235); kn = c + d * (0.088 - 0.004 * abs(i - 1.5)) + back * 0.016
            bar(kn - d * 0.012, kn + d * 0.016 - back * 0.012, 0.0145, "flesh", 5); bar(kn + d * 0.014 - back * 0.008, kn + d * 0.004 - back * 0.054, 0.0135, "flesh", 5)
        th = w + d * 0.035 - side * 0.044 * (1 if (side.y > 0) else -1); bar(th, th + d * 0.042 - back * 0.040, 0.0135, "flesh", 5)
        ath_loft([ring(0.020, 0.040, 0.012, 0.028), ring(0.050, 0.054, 0.014, 0.034), ring(0.098, 0.055, 0.017, 0.026), ring(0.108, 0.046, 0.012, 0.020)], "fistplate")
        for i in range(4): c = w + side * ((i - 1.5) * 0.026) + d * 0.092 + back * 0.036; sphere(tuple(c), 0.0115, "fistplate", seg=6, rings=4)
        F = (w - e).length; ath_turned(e, w, [(F - 0.125, 0.040), (F - 0.120, 0.050), (F - 0.030, 0.043), (F - 0.022, 0.046), (F - 0.012, 0.038)], "cuff", back, 9, caps=(False, False))
        ath_turned(e, w, [(F - 0.205, 0.034), (F - 0.195, 0.0445), (F - 0.12, 0.041), (F - 0.115, 0.034)], "wrap", back, 8, caps=(False, False))
    # ---- the legs: greaves and iron shoes ----
    me_ = human_.data; import bmesh as _bm   # (nothing of the leg under them)
    slot = [i for i, m_ in enumerate(me_.materials) if m_.name.startswith("boots")]; bm = _bm.new(); bm.from_mesh(me_); _bm.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in slot], context='FACES'); bm.to_mesh(me_); bm.free()
    KNEE = {}
    for s, x in (("L", 1), ("R", -1)):
        kn, an, hip = J[f"lowerleg01.{s}"], J[f"foot.{s}"], J[f"upperleg01.{s}"]; toe = LEG[s]; S = (an - kn).length; T = (kn - hip).length; KNEE[s] = kn
        ride(ath_turned(kn, an, [(0.02, 0.050), (0.03, 0.066), (0.12, 0.074), (0.24, 0.066), (S * 0.62, 0.057), (S - 0.10, 0.044), (S - 0.05, 0.045), (S - 0.005, 0.062), (S + 0.0, 0.045)], "greave", toe, 10, keel=0.22), f"lowerleg.{s}")
        g = V_((an.x, an.y, FLOOR_)); tr = toe.cross(Z).normalized()
        def sole(y, w, h): return [g + toe * y + tr * (w * math.copysign(abs(math.cos(q)) ** 0.7, math.cos(q))) + Z * (h * max(0.0, math.sin(q)) ** 0.8) for q in (math.pi * i / 6 for i in range(7))]
        rows = [(-0.075, 0.030, 0.055), (-0.066, 0.042, 0.090), (0.0, 0.048, 0.112), (0.045, 0.050, 0.098), (0.046, 0.055, 0.103), (0.095, 0.057, 0.076), (0.096, 0.052, 0.070), (0.145, 0.052, 0.054), (0.146, 0.046, 0.048), (0.195, 0.034, 0.034), (0.235, 0.010, 0.016)]
        ride(ath_loft([sole(*q) for q in rows], "greave"), f"lowerleg.{s}")
        module("Hip")
        ride(ath_turned(hip, kn, [(T - 0.200, 0.058), (T - 0.195, 0.082), (T - 0.09, 0.074), (T - 0.085, 0.066)], "greave", toe, 10, keel=0.14, caps=(False, False)), f"upperleg.{s}")
        ride(ath_turned(hip, kn, [(T - 0.110, 0.060), (T - 0.105, 0.080), (T - 0.035, 0.078), (T - 0.03, 0.064)], "greave", toe, 10, keel=0.18, caps=(False, False)), f"upperleg.{s}+lowerleg.{s}")
        kf = (toe + V_((0, 0, 0.12))).normalized(); c = kn + kf * 0.034   # the knee: a keeled cop, a wing at its outer side
        ride(ath_turned(c, c + kf, [(-0.045, 0.070), (0.0, 0.080), (0.030, 0.062), (0.052, 0.030), (0.060, 0.006)], "greave", Z, 10, keel=0.30), f"upperleg.{s}+lowerleg.{s}")
        o_ = (tr * x * (1 if tr.x > 0 else -1)).normalized(); c = kn + o_ * 0.062 - toe * 0.004
        ride(ath_turned(c, c + o_, [(-0.012, 0.050), (0.0, 0.056), (0.010, 0.040), (0.014, 0.010)], "greave", Z, 8, keel=0.15), f"upperleg.{s}+lowerleg.{s}")
        module("Body")
    # ---- the waist: a broad belt, a belt of rounds over it, three ends of it hanging before ----
    module("Hip")
    def waist(q, z, out): u = V_((math.sin(q), -math.cos(q), 0)); at = surf(V_((0, 0.0, z)) + u * 0.6, -u, out); return at if at is not None and at.xy.length < 0.24 else V_((0.16 * math.sin(q), -0.12 * math.cos(q), z))
    N = 16; WZ = 0.985
    rims = [[waist(2 * math.pi * i / N, WZ + dz, o_) for i in range(N)] for dz, o_ in ((-0.040, 0.002), (-0.038, 0.020), (0.036, 0.020), (0.040, 0.002))]
    ride(ath_loft(rims, "belt", (False, False)), "pelvis")
    ride(ath_rounds([(waist(2 * math.pi * i / 26, WZ + 0.004, 0.034), Z + V_((0, 0, 0))) for i in range(26)], 0.088, 0.0165), "pelvis")
    HANG = []
    for x0, n, tilt, out in ((-0.050, 11, -0.012, 0.050), (0.048, 13, 0.010, 0.050), (0.0, 17, 0.0, 0.066)):
        top = waist(0, WZ - 0.02, out); line = [V_((x0 + tilt * math.sin(i * 0.5), top.y - 0.026 * math.sin(min(1.0, i / 7) * 1.5), top.z - 0.0285 * i)) for i in range(n)]; HANG.append(line)
        b = [q + V_((sx * 0.026, 0.012, 0)) for q in line for sx in (-1, 1)]; ride(ath_mesh(b, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n - 1)], "belt", 0.006), "pelvis")
        ride(ath_rounds([(q, V_((1 if (i + (x0 > 0)) % 1 == 0 else -1, 0, 0.10 * math.sin(i * 1.9 + x0 * 40)))) for i, q in enumerate(line)], 0.086, 0.0142), "pelvis")
    # ---- the thigh plates ----
    TAS = []
    for x in (1, -1):
        a = math.radians(47); nrm = V_((math.sin(a) * x, -math.cos(a), 0.0)); acr = nrm.cross(Z).normalized() * 1.0; acr = acr if acr.x > 0 else -acr; dwn = (V_((0, 0, -1)) + nrm * 0.20).normalized()
        o0 = waist(a * x, WZ - 0.015, 0.045); TAS.append((o0, acr, dwn, nrm, x)); K, R_ = 6, 7; vs = []
        for j in range(R_ + 1):
            z = -0.40 * j / R_ * 0.985; h = max(ath_half(z), 0.004)
            for i in range(K + 1): t = (i / K * 2 - 1); vs.append(o0 + acr * (t * h) - dwn * z + nrm * (0.040 * (1 - (t * h / 0.118) ** 2) - 0.012 + 0.030 * math.sin(math.pi * -z / 0.40)))
        o = ath_mesh(vs, [(j * (K + 1) + i, j * (K + 1) + i + 1, (j + 1) * (K + 1) + i + 1, (j + 1) * (K + 1) + i) for j in range(R_) for i in range(K)], "tasset", 0.012)
        ring_ = [vs[i] for i in range(K + 1)] + [vs[j * (K + 1) + K] for j in range(1, R_ + 1)] + [vs[j * (K + 1)] for j in range(R_ - 1, 0, -1)]
        side = "L" if x > 0 else "R"; ride(o, f"pelvis+upperleg.{side}")
        for p_, q_ in zip(ring_, ring_[1:] + ring_[:1]): ride(bar(p_ + nrm * 0.004, q_ + nrm * 0.004, 0.0105, "tassetrim", 4), f"pelvis+upperleg.{side}")
        for t in (-0.055, 0.055): c = o0 + acr * t + nrm * 0.026 + Z * 0.012; b = box(tuple(c), (0.030, 0.014, 0.085), "straps"); b.rotation_euler = (0, 0, math.atan2(acr.y, acr.x)); ride(b, "pelvis")
    # ---- the pad on the right shoulder and its strap ----
    module("Chest")
    vs = []; K, R_ = 6, 6
    for j in range(R_ + 1):
        for i in range(K + 1):
            xx, yy = -0.075 - 0.105 * i / K, J["upperarm01.R"].y - 0.070 + 0.145 * j / R_; at = surf(V_((xx, yy, 2.2)), V_((0, 0, -1)), 0.010); vs.append(at if at is not None and at.z > 1.30 else V_((xx, yy, 1.36)))
    lo = max(v.z for v in vs) - 0.150; vs = [V_((v.x, v.y, max(v.z, lo))) for v in vs]
    PAD = ath_mesh(vs, [(j * (K + 1) + i, j * (K + 1) + i + 1, (j + 1) * (K + 1) + i + 1, (j + 1) * (K + 1) + i) for j in range(R_) for i in range(K)], "pad", 0.022); ride(PAD, "chest")
    PC = sum(vs, V_()) / len(vs)
    rim = [vs[i] for i in range(K + 1)] + [vs[j * (K + 1) + K] for j in range(1, R_ + 1)] + [vs[R_ * (K + 1) + i] for i in range(K - 1, -1, -1)] + [vs[j * (K + 1)] for j in range(R_ - 1, 0, -1)]
    for p_, q_ in zip(rim, rim[1:] + rim[:1]): ride(bar(p_ + Z * 0.016, q_ + Z * 0.016, 0.0095, "straps", 4), "chest")
    for a0, a1 in ((-46, 52), (-134, -232)):   # the strap: over the breast and the back, to the left side of the belt
        pts, b = [], []
        for i in range(11):
            q = math.radians(a0 + (a1 - a0) * i / 10); u = V_((math.sin(q), -math.cos(q), 0)); z = 1.40 - 0.39 * i / 10; fr, bk = (surf(V_((0, 0.8 * k, z)), V_((0, -k, 0))) for k in (-1, 1)); at = surf(V_((0, (fr.y + bk.y) / 2, z)) + u * 0.6, -u, 0.009)
            if at is not None and abs(at.x) < 0.19 and (not pts or (at - pts[-1]).length < 0.12): pts.append(at)
        for i, p_ in enumerate(pts):
            d = (pts[min(len(pts) - 1, i + 1)] - pts[max(0, i - 1)]).normalized(); w_ = d.cross(V_((p_.x, p_.y + 0.02, 0)).normalized()).normalized() * 0.018; b += [p_ - w_, p_ + w_]
        ride(ath_mesh(b, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(pts) - 1)], "straps", 0.010), "chest")
    # ---- the helm ----
    module("Helmet")
    n_ = 12; hc2 = hc - fw * 0.065
    def hr(u_, rx, rf, rb, keel=0.0, lean=0.0): return [hc2 + up * u_ + ax * (rx * math.sin(q)) + fw * ((rf if math.cos(q) > 0 else rb) * math.cos(q) + keel * max(0.0, math.cos(q)) ** 6 + lean) for q in (2 * math.pi * i / n_ for i in range(n_))]
    ath_loft([hr(-0.150, 0.085, 0.078, 0.120), hr(-0.152, 0.098, 0.090, 0.140), hr(-0.085, 0.090, 0.092, 0.112), hr(0.0, 0.092, 0.100, 0.108), hr(0.060, 0.090, 0.098, 0.106), hr(0.105, 0.074, 0.078, 0.090), hr(0.138, 0.045, 0.044, 0.058), hr(0.148, 0.014, 0.014, 0.020)], "helm")
    ath_loft([hr(0.022, 0.092, 0.100, 0.108), hr(0.022, 0.104, 0.114, 0.119, 0.012), hr(0.056, 0.102, 0.112, 0.117, 0.012), hr(0.056, 0.088, 0.098, 0.106)], "band", (False, False))   # the brow band
    vs = []; K = 8; US = (0.030, -0.02, -0.075, -0.125, -0.172)   # the faceplate: keeled, longer at its chin
    for j, u_ in enumerate(US):
        for i in range(K + 1):
            q = math.radians(-74 + 148 * i / K); c = max(0.0, math.cos(q)); vs.append(hc2 + up * (u_ - (0.028 * c ** 3 if j == 4 else 0)) + ax * (0.104 * math.sin(q)) + fw * (0.106 * math.cos(q) + (0.030 + 0.012 * math.sin(math.pi * j / 4)) * c ** 5 - (0.012 if j == 4 else 0)))
    ath_mesh(vs, [(j * (K + 1) + i, j * (K + 1) + i + 1, (j + 1) * (K + 1) + i + 1, (j + 1) * (K + 1) + i) for j in range(4) for i in range(K)], "visor", 0.010)
    crest = [hc2 + up * u_ + fw * f_ for u_, f_ in ((0.060, 0.118), (0.108, 0.088), (0.142, 0.040), (0.153, -0.010), (0.138, -0.064), (0.098, -0.100), (0.056, -0.116))]
    b = [q for c in crest for q in (c - ax * 0.013 - (c - hc2 - up * 0.03).normalized() * 0.006, c + (c - hc2 - up * 0.03).normalized() * 0.018, c + ax * 0.013 - (c - hc2 - up * 0.03).normalized() * 0.006)]
    ath_mesh(b, [(3 * i + k, 3 * i + k + 1, 3 * i + k + 4, 3 * i + k + 3) for i in range(len(crest) - 1) for k in (0, 1)] + [(0, 2, 1), (3 * len(crest) - 3, 3 * len(crest) - 2, 3 * len(crest) - 1)], "band")   # a low comb
    for sx in (-1, 1):   # the bolts the faceplate turns on
        c = hc2 + ax * (0.100 * sx) - up * 0.006 + fw * 0.028; o_ = (ax * sx + fw * 0.1).normalized(); ath_turned(c, c + o_, [(-0.01, 0.024), (0.010, 0.024), (0.016, 0.014)], "band", up, 7)
    # ---- the rag round the neck, its tail down the back; the cloth behind the hips ----
    module("Body")
    nk = NECK + V_((0, 0.012, 0)); rows = []
    for k, (rx, ry, z, y) in enumerate(((0.074, 0.074, 0.050, -0.030), (0.108, 0.104, 0.052, -0.018), (0.128, 0.120, 0.006, -0.012), (0.120, 0.112, -0.032, -0.012), (0.080, 0.080, -0.030, -0.010))):
        rows.append([nk + V_((math.sin(q) * (rx + 0.008 * math.sin(q * 5 + k * 1.7)), y - math.cos(q) * ry, z - 0.030 * math.cos(q) + 0.010 * math.sin(q * 3 + k))) for q in (2 * math.pi * i / 14 for i in range(14))])
    ath_loft(rows, "accentcloth", (False, False))
    vs = []; last = 0.0   # its tail, laid down the back a little to the left
    for j in range(9):
        z = 1.455 - 0.048 * j; at = surf(V_((0.045, 0.7, z)), V_((0, -1, 0)), 0.022); last = max(last - 0.004, at.y if at is not None else last)
        for i in range(8): t = i / 7 - 0.5; f_ = math.cos(i * math.pi); vs.append(V_((0.050 - 0.004 * j + t * (0.115 + 0.007 * j), last + 0.010 * f_ - 0.10 * t * t, z - (0.05 * abs(_nz.noise(V_((i * 1.3, 7, 1)))) + 0.02 * (i % 3) if j == 8 else 0))))
    ath_mesh(vs, [(j * 8 + i, j * 8 + i + 1, (j + 1) * 8 + i + 1, (j + 1) * 8 + i) for j in range(8) for i in range(7)], "accentcloth", 0.009)
    hb = [waist(math.radians(a), WZ - 0.02, 0.030) for a in (118, 140, 160, 180, 200, 220, 242)]
    vs = []; R_ = 8
    for j in range(R_ + 1):   # hung by hand in deep folds: it must hang clear of the legs
        for i in range(13):
            t = i / 2; k = min(5, int(t)); p0 = hb[k].lerp(hb[k + 1], t - k); o_ = V_((p0.x, p0.y - 0.0, 0)).normalized(); v = j / R_; f_ = math.cos(i * math.pi) * (0.5 + 0.5 * v); long_ = 0.50 + 0.05 * math.sin(i * 2.3) - (0.07 * abs(_nz.noise(V_((i * 0.9, 3, 1)))) if j == R_ else 0)
            vs.append(p0 + o_ * (0.004 + 0.030 * v + 0.014 * f_) - Z * long_ * v)
    ath_mesh(vs, [(j * 13 + i, j * 13 + i + 1, (j + 1) * 13 + i + 1, (j + 1) * 13 + i) for j in range(R_) for i in range(12)], "accentcloth", 0.009)

    # ---- the paint ----
    C = psx_palette(**{**WW1, **KIT, **dict(flesh="777970", fleshd="464845", fleshl="9c9d90", vein="4a5058", wound="5c2a26", hose="24262a", hosed="121316", hosel="3c3f45", plate="3a3a3a", plated="1e1e1f", platel="565653", bare="8a8880",
                    bronze="57412a", bronzed="2e2216", bronzel="826339", case="6e5426", cased="3c2d14", casel="8a6c34", lead="5a4a44", hide="46301e", hided="22160e", hidel="6c4c30", rag="6a5c46", ragd="45391f")})
    def lit(c, n, ao, metal=False, grime=0.0, p=None): return psx_lit(c, n, ao, metal, grime, p, C["mud"])
    def iron(p, n, ao, k="plate", low=0.0):   # dark plate: streaks of rust, chips worn bright, mud low down
        s = n.dot(PSX_LIGHT)
        if low > 0 and _nz.noise(p * 11) + 0.4 * _nz.noise(p * 40) > 0.62 - 0.75 * low: return lit(C["mud"], n, ao, p=p)
        if _nz.noise(V_((p.x * 34, p.y * 34, p.z * 6))) > 0.44: return lit(C["rust"] if _nz.noise(p * 80) > 0 else C["rustd"], n, ao, p=p)
        if _nz.noise(p * 55) > 0.60: return lit(C["bare"], n, ao, metal=True, p=p)
        return lit(C[k + "l"] if s > 0.62 else (C[k] if s > -0.2 else C[k + "d"]), n, ao, metal=True, p=p)
    def along(p, a, b): d = b - a; return (p - a).dot(d) / d.length
    def paint(m, p, n, ao, tx, ty):
        base = m.split(".")[0]; s_ = n.dot(PSX_LIGHT); x, y, z = p.x, p.y, p.z
        if base in ("flesh", "rib", "knob"):
            sd, t, da = psx_arm(p); arm = t > 0.12 and abs(x) > 0.165
            if not arm and z < NECK.z:
                if base == "flesh" and y < 0.02 and 1.10 < z < 1.42:   # between the ribs it is dark; under their arch the belly falls away
                    a = abs(math.degrees(math.atan2(x, -(y + 0.03)))); k = (a - 16) / 15.5; zr = z + 0.052 * math.sin(math.radians(90) * max(0.0, min(1.0, k / 6)))
                    if a > 13:
                        f = ((1.405 - zr) / 0.040) % 1.0
                        if zr > 1.185 and 0.32 < f < 0.68: return lit(C["fleshd"], n, ao, p=p)
                    elif a < 4 and z > 1.21: return lit(C["fleshd"], n, ao, p=p)
                if base == "flesh" and y < 0 and 0.99 < z < 1.20:   # the belly's sinews
                    arch = 1.225 - 0.9 * abs(x)
                    if z > arch - 0.030 and z < arch and abs(x) > 0.012: return lit(C["fleshd"], n, ao, p=p)   # the hollow under the ribs
                    if abs(x) < 0.005 and z > 1.03 or abs(abs(x) - 0.066 - 0.012 * _nz.noise(p * 14)) < 0.008 or abs(z - 1.095 - 0.10 * abs(x) - 0.006 * _nz.noise(p * 20)) < 0.0045 and abs(x) < 0.05: return lit(C["fleshd"].lerp(C["flesh"], 0.35), n, ao, p=p)
                if base == "flesh" and y > 0.02:   # the back: shoulder blades, the furrow of the spine, old lashes
                    if abs(x) < 0.020: return lit(C["fleshd"], n, ao, p=p)
                    if 1.22 < z < 1.42 and abs(abs(x) - (0.060 + 0.25 * (1.42 - z))) < 0.007: return lit(C["fleshd"], n, ao, p=p)
                    if 1.05 < z < 1.38 and abs(((z - x * 0.7 + 0.02 * _nz.noise(p * 12)) * 16) % 1.0 - 0.5) < 0.035 and _nz.noise(p * 9) > 0.0: return lit(C["wound"], n, ao, p=p)
            if arm and base == "flesh":   # long muscles and veins down the arm
                v = _nz.noise(V_((x * 30, y * 30, z * 5)) + V_((3, 1, 4)))
                if abs(v) < 0.045 and t < 1.7: return lit(C["fleshd"], n, ao, p=p)
                if abs(_nz.noise(V_((x * 18, y * 18, z * 7)) + V_((9, 1, 2)))) < 0.030: return lit(C["vein"], n, ao, p=p)
                if t > 1.93 and _nz.noise(p * 30) > -0.1: return lit(C["mud"].lerp(C["fleshd"], 0.4), n, ao, p=p)
            if _nz.noise(p * 8 + V_((3, 1, 2))) > 0.50: return lit(C["fleshd"].lerp(C["vein"], 0.5), n, ao, p=p)   # blotches
            if _nz.noise(p * 26 + V_((8, 1, 2))) > 0.66: return lit(C["wound"], n, ao, p=p)
            return lit(C["fleshl"] if s_ > (0.45 if base != "flesh" else 0.62) else (C["flesh"] if s_ > -0.15 else C["fleshd"]), n, ao, grime=0.12, p=p)
        if base == "hose":   # quilted breeches, their seams
            f = (z * 17 + abs(x) * 3) % 1.0
            return lit(C["hosed"] if f < 0.16 else (C["hosel"] if f < 0.32 and s_ > -0.1 else C["hose"]), n, ao, p=p)
        if base == "greave":
            low = max(0.0, 1 - (z - FLOOR_) / 0.42); s = "L" if x > 0 else "R"; kn, an, hip = J[f"lowerleg01.{s}"], J[f"foot.{s}"], J[f"upperleg01.{s}"]; S = (an - kn).length; t = along(p, kn, an); T = (kn - hip).length
            if z > FLOOR_ + 0.14:
                for q in ((0.036, S - 0.055) if t > 0.03 else ()):   # a rolled edge, ink under it
                    if abs(t - q) < 0.006: return C["ink"]
                if 0.10 < t < S - 0.09 and 0.0 < (t - 0.17) % 0.16 < 0.022 and n.dot(LEG[s]) < 0.45: return lit(C["hide"], n, ao, p=p) if 0.004 < (t - 0.17) % 0.16 < 0.018 else C["ink"]   # straps
                if t < -0.03:
                    u = along(p, hip, kn)
                    if min(abs(u - q) for q in (T - 0.185, T - 0.095, T - 0.043)) < 0.005: return C["ink"]
            return iron(p, n, ao, low=low * 0.8)
        if base in ("fistplate", "cuff"):
            if base == "cuff":
                s = "L" if x > 0 else "R"; w = FISTS[s][0] - FISTS[s][1] * 0.045; t = -(p - w).dot(FISTS[s][1])
                if min(abs(t - 0.034), abs(t - 0.112)) < 0.0045: return C["ink"]
            return iron(p, n, ao)
        if base == "wrap": return lit(C["ragd"] if (z * 46 + x * 9) % 1.0 < 0.22 else C["rag"], n, ao, grime=0.3, p=p)
        if base == "helm":
            q = p - hc2; u = q.dot(up); a = math.degrees(math.atan2(q.dot(ax), q.dot(fw)))
            if u < -0.128 and abs(a) > 60: return C["ink"] if u > -0.134 else lit(C["platel"], n, ao, metal=True, p=p)
            if abs(u + 0.070) < 0.004 and abs(a) > 60: return C["ink"]   # the neck plate's seam
            if -0.128 < u < -0.08 and abs(a) > 75 and abs(u + 0.10) < 0.007 and (a / 22) % 1.0 < 0.3: return C["platel"]
            return iron(p, n, ao)
        if base == "visor":
            q = p - hc2; u = q.dot(up); a = math.degrees(math.atan2(q.dot(ax), q.dot(fw))); b = abs(a)
            if n.dot(q) < 0: return C["ink"]
            if b > 68 or u < -0.166 - 0.028 * max(0.0, math.cos(math.radians(a))) ** 3 + 0.008: return lit(C["bronzel"], n, ao, metal=True, p=p) if b < 71 else C["ink"]
            if abs(b - 64) < 2.5: return C["ink"]
            for r_ in range(4):   # slanted rows of holes, falling away from the keel
                uu = -0.022 - 0.031 * r_ - b * 0.0005; k = round((b - 14) / 13); c_ = 14 + 13 * k
                if 0 <= k <= 3 - (r_ == 3) - (r_ == 0) and (r_, k) != (1, 0):
                    dd = math.hypot((b - c_) * 0.0019, u - uu)
                    if dd < 0.0070: return C["ink"]
                    if dd < 0.0098 and u < uu: return lit(C["bronzel"], n, ao, metal=True, p=p)
            if _nz.noise(V_((x * 40, y * 40, z * 7))) > 0.40 and u < -0.05: return lit(C["rustd"], n, ao, p=p)
            return lit(C["bronzel"] if s_ > 0.62 else (C["bronze"] if s_ > -0.2 else C["bronzed"]), n, ao, metal=True, p=p)
        if base in ("band", "tassetrim"):
            if base == "band":
                q = p - hc2; u = q.dot(up); a = math.degrees(math.atan2(q.dot(ax), q.dot(fw)))
                if abs(u - 0.039) < 0.0065 and (a / 24) % 1.0 < 0.28: return C["bronzel"]
                if abs(u - 0.039) < 0.0095 and -0.06 < (a / 24) % 1.0 < 0.34 : return C["bronzed"]
            if _nz.noise(p * 38) > 0.42: return lit(C["bronzed"], n, ao, p=p)
            return lit(C["bronzel"] if s_ > 0.45 else (C["bronze"] if s_ > -0.3 else C["bronzed"]), n, ao, metal=True, p=p)
        if base == "tasset":
            o0, acr, dwn, nrm, sx = min(TAS, key=lambda q: abs(q[0].x - x)); q = p - o0; a = q.dot(acr); d = q.dot(dwn); e = ath_edge(a, -d)
            if n.dot(nrm) < -0.1: return lit(C["hided"], n, ao, p=p)
            if e < 0.016: return C["ink"]
            if 0.024 < e < 0.029: return lit(C["plated"], n, ao, p=p)
            if 0.029 < e < 0.033: return lit(C["platel"], n, ao, metal=True, p=p)
            if sx > 0 and -0.050 < a < 0.055 and 0.09 < d < 0.24:   # the tally: strokes in fives, one a plate
                r_ = 0 if d < 0.16 else 1; dd = d - (0.095 + 0.075 * r_); k = (a + 0.045 + 0.08 * (dd - 0.027)) / 0.021
                if 0 < dd < 0.055 and (0 <= k <= (4 if r_ == 0 else 2.6)) and abs(k - round(k)) < 0.17: return lit(C["bone"], n, ao, p=p)
                if r_ == 0 and abs(dd - 0.012 - (a + 0.045) * 0.40) < 0.0042 and -0.050 < a < 0.050: return lit(C["bone"], n, ao, p=p)
            if sx < 0 and abs(d - 0.13 - a * 0.9) < 0.004 and -0.05 < a < 0.06: return lit(C["bare"], n, ao, metal=True, p=p)   # a shot's long scar
            if sx < 0 and math.hypot(a + 0.035, d - 0.215) < 0.019: return C["ink"] if math.hypot(a + 0.035, d - 0.215) < 0.010 else lit(C["bare"], n, ao, metal=True, p=p)   # and a dent
            return iron(p, n, ao, low=max(0.0, (d - 0.24) / 0.3))
        if base == "round":
            best = min((abs((p - q).z) + 0.2 * abs(p.x - q.x), q, True) for line in HANG for q in line) if z < WZ - 0.075 or (abs(x) < 0.10 and y < -0.17 and z < WZ - 0.04) else None
            t = (x - best[1].x) / 0.086 if best else (z - WZ - 0.004) / 0.088
            if t > 0.17: return lit(C["bare"] if s_ > 0.55 else C["lead"], n, ao, metal=True, p=p)
            if abs(t + 0.40) < 0.03: return C["ink"]
            if _nz.noise(p * 34) > 0.5: return lit(C["cased"], n, ao, p=p)
            return lit(C["casel"] if s_ > 0.40 else (C["case"] if s_ > -0.35 else C["cased"]), n, ao, p=p)
        if base in ("belt", "pad", "straps"):
            if base == "pad" and n.z > 0.2 and ((x * 24) % 1.0 < 0.12 or (y * 24) % 1.0 < 0.12): return lit(C["hided"], n, ao, p=p)   # quilted
            if _nz.noise(p * 40) > 0.48: return lit(C["hidel"], n, ao, p=p)
            return lit(C["hidel"] if s_ > 0.66 else (C["hide"] if s_ > -0.2 else C["hided"]), n, ao, grime=0.15, p=p)
        r_ = psx_kit(C, base, p, n, ao)
        return r_ if r_ is not None else lit(C.get(base, C["hide"]), n, ao, p=p)
    PAINT = paint


RAGDOLL.add("anti-tank-hunter")
