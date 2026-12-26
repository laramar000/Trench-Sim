# The Sultanate's Sapper, on the owner's references as cues only (docs/art-pipeline.md). Run by make_figures.py inside its own names, after
# figures_sultanate.py, whose shapes and painters it uses (it takes the place of the first Sapper there). Every plate names the bone it rides
# (web/src/anim/plated.ts); the coat, its piping and the pale skirt under it name none, so the page hangs them.
SGC.update(psx_palette(smith="5f6468", smithd="33373b", smithl="868c8f", tan="7c5a38", tand="4c3520", tanl="a07c52", bark="4a3526", barkd="2c1f16", barkl="6c5038",
                       pale="c0b190", paled="8a7d62", palel="dccfae", gold="8a662a", goldd="4d3713", goldl="b8944a", pitch="313130", pitchd="1b1b1a", pitchl="52524f", cord="a48a58", cordd="6a5632", cordl="c6ad78",
                       lensc="7fa89a", lenscl="e6f6e8", lenscd="30463f"))
def sp_steel(k="smith", line=None, wear=0.35):   # bold plate: three clear tones, few marks; line(p): a dark seam
    def f(p, n, ao):
        s = n.dot(PSX_LIGHT)
        if line and line(p): return sl(k + "d", p, n, 0.5)
        g = _nzs.noise(p * 9) + 0.35 * _nzs.noise(p * 40)
        c = SGC[k + "l"] if s > 0.72 else (SGC[k] if s > -0.15 else SGC[k].lerp(SGC[k + "d"], 0.7))
        if g > 0.42: c = c.lerp(SGC[k + "d"], 0.45)
        elif g < -0.5 and s > -0.2: c = c.lerp(SGC[k + "l"], 0.4)
        if _nzs.noise(Vector((p.x * 30, p.y * 30, p.z * 5))) > 0.8 - 0.4 * wear: c = c.lerp(SGC["rust"], 0.35)
        return sl(c, p, n, max(ao, 0.5), metal=True)
    return f
def sp_out(o, axis):   # an open sheet's faces turned to look away from the line through `axis` (a point, a way)
    c, d = axis; me = o.data; f0 = sum((f.normal.dot((f.center - c) - d * (f.center - c).dot(d)) for f in me.polygons))
    if f0 < 0: me.flip_normals()
    return o
def sp_flat(k, hi=0.6, lo=-0.3):   # one colour in three tones, a little soiled
    def f(p, n, ao): c = SGC[tone(k, n, hi, lo)]; return sl(c.lerp(SGC[k + "d"], 0.35) if _nzs.noise(p * 14) > 0.4 else c, p, n, ao)
    return f

def sapper():
    # Sapper (class A, 25 mm): a siege digger in plate. A fluted pointed helm with a peak, cheek plates and lames down the nape; a leather mask with
    # round pale glasses, a filter before and a drum at each cheek; a keeled cuirass, round shoulder plates, laced steel tassets over the open
    # knee-length coat (the seat colour, piped in gold) and a pale skirt; a baldric, round charges and a powder flask at the belt, a coil of
    # match cord, a satchel with a mine strapped to it; tall buttoned boots with curled steel toes. Empty hands.
    global BODY_BUDGET, PAINT, TEX_SIZES; BODY_BUDGET = 720; PAINT = sg_paint; TEX_SIZES = {"Body": 512, "Chest": 1024, "Helmet": 512, "Coat": 512, "Pauldrons": 512, "Hip": 512, "Greave": 512, "Back": 512}
    Z = Vector((0, 0, 1)); hb = lambda: bpy.data.objects["human"]
    st = sgm(sp_steel(), "83888c"); rim = sgm(sp_steel("smith", wear=0), "b4b9bb"); gd = sgm(sp_flat("gold", 0.35), "a5803a"); tan = sgm(sp_flat("tan"), "7c5a38"); bark = sgm(sp_flat("bark"), "4a3526"); pit = sgm(sp_flat("pitch"), "35353a"); cord = sgm(lambda p, n, ao: sl("cordd" if ((p.x + p.y * 1.3 + p.z) / 0.017) % 1.0 < 0.3 else tone("cord", n), p, n, ao), "a48a58")
    sk = sgm(sg_body(sp_flat("pitch"), sp_flat("pitch"), sp_flat("bark"), sp_flat("bark"), sp_flat("tan"), sp_flat("bark"), sp_flat("bark")), "4a3526"); fc = sgm(sp_flat("tan"), "7c5a38")
    sg_man("averagemuscle-averageweight", 2, 1000, {k: sk for k in ("foot", "shin", "thigh", "torso", "hand")}, fc, tan, bulk=0.012, lean=0.04)
    toes = {}
    for s, x in (("L", 1), ("R", -1)):   # which way each foot points, and where it ends
        a = JOINTS[f"foot.{s}"]; vs = [v.co.copy() for v in hb().data.vertices if v.co.x * x > 0 and v.co.z < 0.07]; t = max(vs, key=lambda q: (q - a).to_2d().length if q.y < a.y else 0)
        d = Vector((t.x - a.x, t.y - a.y, 0)).normalized(); toes[s] = (a, d, max((q - a).dot(d) for q in vs))
    toeless_feet(sk); pants = sg_salvar(bark, 0.86)
    # ---- boots: tall, buttoned down the outside, a curled steel toe ----
    module("Greave")
    for s, x in (("L", 1), ("R", -1)):
        k, a = JOINTS[f"lowerleg01.{s}"], JOINTS[f"foot.{s}"]; L = (k - a).length; b = f"lowerleg.{s}"; a0 = a - Z * 0.02; prof = [(0.0, 0.062), (0.05, 0.06), (0.1, 0.062), (0.18, 0.078), (0.235, 0.084), (0.262, 0.087)]
        sp_out(g_turn(a0, k, prof, tan, b, 12, caps=(False, False), sharp=80), (a0, (k - a0).normalized()))
        d, u1, u2 = g_frame(a0, k)
        for t, r in ((0.258, 0.09), (0.055, 0.066)): g_bead([a0 + d * t + (u1 * math.sin(q) + u2 * math.cos(q)) * r for q in (2 * math.pi * i / 12 for i in range(12))], 0.0105, bark, b, closed=True, sides=4)
        o_ = (Vector((x, -0.25, 0)) - d * Vector((x, -0.25, 0)).dot(d)).normalized(); g_studs([(a0 + d * t + o_ * (0.066 + 0.019 * min(1, max(0, (t - 0.07) / 0.13))), o_) for t in (0.095, 0.14, 0.185, 0.23)], gd, b, 0.013)
        a_, fd, ln = toes[s]; sd = Z.cross(fd); g = Vector((a_.x, a_.y, 0)); rings = []
        for t, z, w, h, tilt in ((ln - 0.115, 0.036, 0.057, 0.043, 0), (ln - 0.06, 0.033, 0.057, 0.037, 0), (ln - 0.01, 0.03, 0.045, 0.031, 0.1), (ln + 0.025, 0.034, 0.03, 0.024, 0.5), (ln + 0.047, 0.055, 0.019, 0.017, 1.0), (ln + 0.045, 0.083, 0.012, 0.011, 1.6), (ln + 0.027, 0.096, 0.006, 0.006, 2.5)):
            c = g + fd * t + Z * z; up = Z * math.cos(tilt) - fd * math.sin(tilt); rings.append([c + sd * math.cos(q) * w + up * math.sin(q) * h for q in (2 * math.pi * i / 8 for i in range(8))])
        for r_ in rings[:3]:
            for p in r_: p.z = max(p.z, 0.001)
        g_loft(rings, st, b, caps=(False, True), sharp=60); g_bead([p for p in rings[0] if p.z > 0.004], 0.007, rim, b, sides=4)
    # ---- cloth: the pale skirt before, the coat open over it, piped ----
    H = SgHead(); module("Coat"); hm = {}
    pale = s_wool("pale", folds=1, mud=0.42)
    def skirt(p, n, ao):
        if 0.425 < p.z < 0.475: return sl("gold" if ((p.x / 0.03) % 1.0 < 0.5) != (p.z > 0.45) else "goldd", p, n, ao)
        return pale(p, n, ao)
    front = sg_panel(sgm(skirt, "c0b190"), [1.02, 0.92, 0.81, 0.7, 0.59, 0.49, 0.4], (0.12, 0.17), 0.014, pants, cols=6, wave=0.012)
    module("Body"); coat = sg_coat("accentcloth", 0.4, 0.285, 21, 1.005, [*pants, front], 120, 0.0, r_top=0.16, seed=3)
    for o in (coat, front):   # their tops are the hips' (a hand hanging close would drag them along); below that the page hangs them
        ride(o, "pelvis"); at = o.data.attributes["bone"].data
        for v in o.data.vertices:
            if (o.matrix_world @ v.co).z < 0.8: at[v.index].value = 0
    bm = bmesh.new(); bm.from_mesh(coat.data); mw = coat.matrix_world; zs = [v.co.z for v in bm.verts]; hi = max(zs) - 0.05
    bed = [e for e in bm.edges if e.is_boundary and max(v.co.z for v in e.verts) < hi]; nb = {}
    for e in bed:
        for v, w in ((e.verts[0], e.verts[1]), (e.verts[1], e.verts[0])): nb.setdefault(v, []).append(w)
    chain = []   # the longest run of open edge below the top
    for e0 in (v for v in nb if len(nb[v]) == 1):
        run = [e0]
        while True:
            nx = [w for w in nb[run[-1]] if w not in run]
            if not nx: break
            run.append(nx[0])
        if len(run) > len(chain): chain = run
    pts = [mw @ v.co for v in chain]; bm.free(); print("PIPING", len(pts))
    pts = [p for i, p in enumerate(pts) if i in (0, len(pts) - 1) or (p - pts[i - 1]).length > 0.004]
    md = sg_mid(0.8); pts = [p + Vector((p.x - md.x, p.y - md.y, 0)).normalized() * 0.007 - Z * (0.004 if p.z < 0.5 else 0) for p in pts]   # (its thickness grows outward)
    module("Coat"); g_bead(pts, 0.013, gd, None, sides=4)
    # ---- sleeves of the coat, forearm plates ----
    module("Chest"); u_arm = lambda s: f"upperarm.{s}"
    for s in ("L", "R"):
        sg_sleeve(s, "accentcloth", 0.05, 0.96, 0.078, 0.1, 0.035, 12, cuff=gd, bone=u_arm(s))
        sg_bracer(s, st, None, 0.14, 0.97, 0.064, 0.05); e, w = JOINTS[f"lowerarm01.{s}"], JOINTS[f"wrist.{s}"]; d, sd, f = g_frame(e.lerp(w, 0.5), w); g_bead([e.lerp(w, 0.55) + (sd * math.sin(q) + f * math.cos(q)) * 0.062 for q in (2 * math.pi * i / 12 for i in range(12))], 0.009, tan, f"lowerarm.{s}", closed=True, sides=4)
    # ---- cuirass: a keel down the breast, a rolled neck and waist ----
    keel = lambda o, k: (lambda a: o + k * max(0.0, math.cos(a)) ** 5)
    zs = [(1.03, keel(0.036, 0.0)), (1.06, keel(0.024, 0.008)), (1.13, keel(0.022, 0.02)), (1.22, keel(0.022, 0.026)), (1.31, keel(0.02, 0.018)), (1.375, keel(0.016, 0.006)), (1.415, keel(0.006, 0.0))]
    side = lambda p: abs(p.z - 1.085) < 0.006 or abs(p.z - 1.14) < 0.006 or (p.z < 1.3 and abs(abs(p.x) - 0.165) < 0.005)
    cu, rr = sg_shell(zs, sgm(sp_steel(line=side), "83888c"), "chest", 24); sp_out(cu, (sg_mid(1.2), Z))
    for q in (rr[0], rr[-1]): g_bead(q, 0.0125, rim, "chest", closed=True, sides=4)
    nk = NECK.copy(); sp_out(g_turn(Vector((0, nk.y, 1.385)), Vector((0, nk.y - 0.012, 1.5)), [(0, 0.125), (0.04, 0.1), (0.085, 0.094)], st, "chest", 16, caps=(False, False)), (nk, Z)); g_bead([Vector((0.096 * math.sin(q), nk.y - 0.009 - 0.096 * math.cos(q), 1.47)) for q in (2 * math.pi * i / 16 for i in range(16))], 0.01, gd, "chest", closed=True, sides=4)
    # ---- the baldric over it, its buckle ----
    bl = sg_baldric(bark, -1, 1.04, 0.027, 0.006, [cu], 0.012, 30); p, d, nr = min((q for q in bl if q[1].y < -0.5), key=lambda q: abs(q[0].z - 1.27)); tn = d.cross(nr).normalized()
    c = p + d * 0.012; sq = [c + nr * a * 0.04 + tn * b_ * 0.03 for a, b_ in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; g_bead(sq, 0.0095, gd, "chest", closed=True, sides=5); g_bead([c - tn * 0.03, c + tn * 0.034 + d * 0.004], 0.007, gd, "chest", sides=4)
    # ---- shoulder plates ----
    module("Pauldrons")
    base = sp_steel()
    for s, x in (("L", 1), ("R", -1)):   # a round crown over the shoulder, two lames down the arm from under it
        j0, j1 = JOINTS[f"upperarm01.{s}"], JOINTS[f"lowerarm01.{s}"]; ad = (j1 - j0).normalized(); C = j0 + ad * 0.03 - Vector((x, 0, 0)) * 0.012; ot = Vector((x, 0, 0.0)); ot = (ot - ad * ot.dot(ad)).normalized(); up = -ad; fb = ot.cross(up).normalized()
        if fb.y > 0: fb = -fb
        way = lambda f, t: ((up * math.cos(f) + ot * math.sin(f)) * math.cos(t) + fb * math.sin(t)); fs = [math.radians(v) for v in (-42, -12, 18, 48, 76, 100)]; ts = [math.radians(v) for v in (-82, -58, -30, 0, 30, 58, 82)]; far = []
        for f in fs[1:]:
            for t in ts[1:-1]:
                w = way(f, t); at = _cast([hb()], C + w * 0.17, -w, 0.0)
                if at is not None and (at - C).dot(w) > 0: far.append((at - C).dot(w))
        R = min(0.138, max(far + [0.104]) + 0.012); print("PAD", s, round(R, 3)); u = u_arm(s)
        g = [[C + way(f, t) * (R + (0.007 if f == fs[-1] else 0)) + fb * (0.012 * math.sin(t)) for t in ts] for f in fs]
        g_loft(g, st, u, closed=False, thick=0.009, sharp=70); g_bead([r_[0] for r_ in g] + g[-1][1:-1] + [r_[-1] for r_ in reversed(g)] + g[0][1:-1][::-1], 0.0105, rim, u, closed=True, sides=4)
        g_studs([(C + way(math.radians(82), t) * (R + 0.005) + fb * (0.012 * math.sin(t)), way(math.radians(82), t)) for t in (math.radians(v) for v in (-55, -28, 0, 28, 55))], gd, u, 0.014)
        for t0, t1, r0, r1 in ((0.008, 0.062, R - 0.006, R + 0.002), (0.052, 0.1, R - 0.012, R - 0.003)):
            g = [[C + ad * t + (ot * math.cos(q) + fb * math.sin(q)) * r_ for q in ts] for t, r_ in ((t0, r0), (t1, r1))]
            g_loft(g, st, u, closed=False, thick=0.008, sharp=70); g_bead([g[0][0], *g[1], g[0][-1]], 0.009, rim, u, sides=4)
    # ---- belt, tassets of five lames a side ----
    module("Hip"); sg_shell([(0.992, 0.056), (1.002, 0.067), (1.046, 0.067), (1.054, 0.036)], bark, "pelvis", 22)
    p, d = sg_front(1.024, 0, 0.068); sd = Z.cross(d); g_box(p + d * 0.004, (0.07, 0.014, 0.056), gd, "pelvis", (sd, d, Z), 0.006); g_box(p + d * 0.01, (0.042, 0.01, 0.03), bark, "pelvis", (sd, d, Z), 0.003)
    def belt_at(a, z, out): r_ = sg_ring(z, 36, out); return r_[int(round(a / 10)) % 36]
    for s, x in (("L", 1), ("R", -1)):
        a = math.radians(54 * x); d = Vector((math.sin(a), -math.cos(a), 0)); sd = Vector((math.cos(a), math.sin(a), 0)); c0 = sg_mid(1.0); K = 2.4; zs = [0.985, 0.905, 0.825, 0.745, 0.665, 0.585]; ws = [0.098, 0.116, 0.126, 0.128, 0.122, 0.104]
        def need(z, w):
            hs = []
            for u in (-1, -0.6, -0.2, 0.2, 0.6, 1):
                q = Vector((c0.x, c0.y, z)) + sd * (u * w); at = _cast([hb(), coat, *pants], q + d * (0.27 if z > 0.8 else 0.5), -d, 0.0); hs.append(((at - q).dot(d) if at is not None else 0.1) + K * (u * w) ** 2)
            return max(hs) + 0.016
        far = [need(z, w) for z, w in zip(zs, ws)]; far[0] = max(far[0], (belt_at(54 * x, 0.99, 0.05) - c0).dot(d)); lo, up_ = far[0], max(far[-1], far[-2]); far = [max(f, lo + (up_ - lo) * i / 5) for i, f in enumerate(far)]
        P_ = lambda z, w, f, u: Vector((c0.x, c0.y, z)) + sd * (u * w) + d * (f - K * (u * w) ** 2)
        us = [-1, -0.52, 0, 0.52, 1]; b = f"pelvis+upperleg.{s}"
        for j in range(5):
            top, bot = [P_(zs[j] + 0.012, ws[j], far[j] - 0.002, u) for u in us], [P_(zs[j + 1] + (0.022 * u * u if j == 4 else 0), ws[j + 1], far[j + 1] + 0.018, u) for u in us]
            g_mesh([*top, *bot], [(i, i + 1, i + 6, i + 5) for i in range(4)], st, b, 80, thick=0.008); g_bead([top[0], *bot, top[-1]], 0.0095, rim, b, sides=3)
            g_studs([(P_((zs[j] + zs[j + 1]) / 2, ws[j], (far[j] + far[j + 1]) / 2 + 0.008, u), d) for u in (-0.72, 0.72)], gd, b, 0.0125)
        for u in (-0.6, 0.6): g_bead([belt_at(54 * x + 30 * u, 1.02, 0.069), P_(0.985, ws[0], far[0] + 0.01, u), P_(0.955, ws[0], far[0] + 0.014, u)], 0.013, bark, "pelvis", sides=4)   # their straps
    # ---- at the belt: two round charges, a powder flask, a coil of match, a satchel and its mine ----
    skirts = [coat, front]
    def hung(a, z, r): p, d = sg_front(z, a, r, skirts); t = sg_front(1.0, a, 0.07)[0]; return Vector((p.x, p.y, z)), d, t
    for a in (-29, -5):
        c, d, t = hung(a, 0.905, 0.055); g_ball(c, 0.056, pit, "pelvis", (1, 1, 1), 10, 6); g_turn(c + Z * 0.049, c + Z, [(0, 0.022), (0.014, 0.022), (0.018, 0.012)], gd, "pelvis", 8, d); g_bead([c + Z * 0.055, c.lerp(t, 0.6) + d * 0.012 + Z * 0.03, t + Z * 0.012], 0.0075, cord, "pelvis", sides=5); None
    c, d, t = hung(20, 0.9, 0.034); g_turn(c - Z * 0.06, c + Z, [(0, 0.012), (0.012, 0.036), (0.045, 0.044), (0.075, 0.03), (0.1, 0.014), (0.118, 0.013), (0.122, 0.018), (0.136, 0.016)], gd, "pelvis", 10, d, wide=1.0); g_bead([c + Z * 0.075, t], 0.007, bark, "pelvis", sides=4)
    p, d = sg_front(0.9, 104, 0.03, skirts); sd = Z.cross(d).normalized(); p = Vector((p.x, p.y, 0.9)) + d * 0.01
    for i, (rx, rz) in enumerate(((0.058, 0.09), (0.05, 0.076))): g_bead([p + d * (0.012 * i) + sd * math.sin(q) * rx + Z * math.cos(q) * rz for q in (2 * math.pi * j / 14 for j in range(12))], 0.017, cord, "pelvis", closed=True, sides=4)
    g_bead([p + d * 0.05 + Z * 0.06, p + d * 0.046 + Z * 0.1, belt_at(100, 1.02, 0.069)], 0.012, bark, "pelvis", sides=4)
    module("Back"); p, d = sg_front(0.94, 180, 0.012, skirts); c = Vector((0, p.y + 0.02, 0.94)); sat = sgm(s_wool("cord", mud=0.1), "a48a58"); X = Vector((1, 0, 0)); g_box(c, (0.24, 0.085, 0.16), sat, "pelvis", bevel=0.02); g_box(c + Vector((0, 0.008, 0.045)), (0.25, 0.09, 0.08), tan, "pelvis", bevel=0.014)
    m0 = c + Vector((0, 0.052, -0.012)); g_turn(m0, m0 + Vector((0, 1, 0)), [(-0.01, 0.07), (0.018, 0.07), (0.03, 0.055), (0.034, 0.026), (0.046, 0.024), (0.05, 0.004)], pit, "pelvis", 14, Z); g_bead([m0 + Vector((math.sin(q) * 0.071, 0.012, math.cos(q) * 0.071)) for q in (2 * math.pi * i / 14 for i in range(14))], 0.0085, gd, "pelvis", closed=True, sides=4)
    for x in (-0.085, 0.085): g_box(c + Vector((x, 0.05, 0.02)), (0.022, 0.014, 0.12), bark, "pelvis", bevel=0.003); g_box(c + Vector((x, 0.057, 0.0)), (0.034, 0.012, 0.026), gd, "pelvis", bevel=0.003)
    # ---- the mask ----
    module("Helmet"); H.turn([(0.07, 0.094), (0.03, 0.099), (-0.02, 0.1), (-0.06, 0.095), (-0.1, 0.086), (-0.15, 0.076)], tan, 18, 1.1, cap=False)
    def lens(p, n, ao): q = H.of(p); return SGC["lenscl"] if 0.004 < q[1] - 0.25 * abs(q[0]) < 0.014 else (SGC["lensc"] if q[1] > -0.012 else SGC["lensc"].lerp(SGC["lenscd"], 0.5))
    lm = sgm(lens, "8fb0a4")
    for x in (1, -1):
        cc = H(0.042 * x, -0.012, 0.09); d = (H.f + H.a * 0.32 * x).normalized(); g_turn(cc, cc + d, [(0, 0.043), (0.022, 0.042), (0.027, 0.036)], pit, "head", 12, H.u); g_turn(cc + d * 0.016, cc + d, [(0, 0.036), (0.011, 0.028), (0.014, 0.003)], lm, "head", 10, H.u)
        cc = H(0.05 * x, -0.092, 0.075); d = (H.f * 0.62 + H.a * 0.78 * x - H.u * 0.12).normalized(); g_turn(cc, cc + d, [(0, 0.026), (0.022, 0.026), (0.024, 0.037), (0.062, 0.037), (0.066, 0.03)], st, "head", 12, H.u)
    a, d = H(0, -0.08, 0.085), (H.f - H.u * 0.22).normalized(); e_ = H.a.cross(d).normalized()
    def grille(p, n, ao): q = p - a; return SGC["ink"] if n.dot(d) > 0.7 and abs(q.dot(H.a)) < 0.022 and (q.dot(e_) / 0.0135) % 1.0 < 0.42 and abs(q.dot(e_)) < 0.02 else base(p, n, ao)
    g_turn(a, a + d, [(0, 0.045), (0.03, 0.042), (0.05, 0.03), (0.054, 0.034), (0.078, 0.034), (0.082, 0.028)], sgm(grille, "83888c"), "head", 12, H.u)
    # ---- the helm: twelve flutes drawn up, leaning, to a spike ----
    N = 24; tw = 1.1; prof = [(0.045, 0.119), (0.085, 0.121), (0.125, 0.115), (0.165, 0.099), (0.2, 0.076), (0.23, 0.05), (0.255, 0.028), (0.275, 0.016)]
    fl = lambda q, u: abs(math.cos(6 * q + tw * 6 * (u - 0.045)))   # 1 on a ridge, 0 in the groove
    def flute(p, n, ao):
        a_, u, f = H.of(p); q = math.atan2(a_, f / 1.12); r = fl(q, u)
        if u > 0.06 and r < 0.42: return sl("smithd", p, n, 0.5)
        return sl("smithl", p, n, 1.0, metal=True) if r > 0.86 and n.dot(PSX_LIGHT) > -0.1 else base(p, n, ao)
    rs = []
    for u, r in prof:
        k = 0.075 * sstep((u - 0.05) / 0.05) * min(1.0, r / 0.06); rs.append([H(r * (1 + k * (fl(q, u) - 0.5)) * math.sin(q), u, r * 1.12 * (1 + k * (fl(q, u) - 0.5)) * math.cos(q)) for q in (2 * math.pi * i / N - tw * (u - 0.045) for i in range(N))])
    g_loft(rs, sgm(flute, "83888c"), "head", caps=(False, True), sharp=24)
    g_ball(H(0, 0.283, 0), 0.023, gd, "head", (1, 1, 0.8), 10, 6); g_turn(H(0, 0.29, 0), H(0, 0.4, 0), [(0, 0.014), (0.03, 0.011), (0.105, 0.0025)], rim, "head", 8)
    H.turn([(0.022, 0.128), (0.062, 0.13), (0.069, 0.122)], gd, 20, cap=False); g_studs([(H(0.129 * math.sin(q), 0.046, 0.1445 * math.cos(q)), H.a * math.sin(q) + H.f * math.cos(q)) for q in (2 * math.pi * (i + 0.5) / 8 for i in range(8))], rim, "head", 0.013)
    pk = [math.radians(-68 + 136 * i / 10) for i in range(11)]; inn = [H(0.124 * math.sin(q), 0.034, 0.139 * math.cos(q)) for q in pk]; out = [H(0.137 * math.sin(q), 0.018 - 0.006 * math.cos(q), 0.139 * math.cos(q) + 0.05 * max(0, math.cos(q)) ** 0.7 + 0.004) for q in pk]
    g_mesh([*inn, *out], [(i, i + 1, i + 12, i + 11) for i in range(10)], st, "head", 80, thick=0.008); g_bead(out, 0.008, rim, "head")
    for i in range(3): H.turn([(0.03 - 0.042 * i, 0.121 + 0.01 * i), (-0.018 - 0.042 * i, 0.134 + 0.013 * i)], st, 12, arc=(104, 256), thick=0.008, cap=False); g_bead(H.ring(-0.018 - 0.042 * i, 0.135 + 0.013 * i, 12, arc=(104, 256)), 0.0085, rim, "head", sides=3)
    for x in (1, -1):
        qa, qb = 62, 104; pt = lambda t, u, r: H(r * math.sin(math.radians(t) * x), u, r * 1.12 * math.cos(math.radians(t)))
        ring = [[pt(qa + (qb - qa) * i / 4, 0.03, 0.123) for i in range(5)], [pt(qa + 2 + (qb - qa - 2) * i / 4, -0.03, 0.127) for i in range(5)], [pt(qa + 8 + (qb - qa - 12) * i / 4, -0.075, 0.123) for i in range(5)], [pt(qa + 16 + (qb - qa - 30) * i / 4, -0.108, 0.114) for i in range(5)]]
        g_loft(ring, st, "head", closed=False, thick=0.008, sharp=80); g_bead([r[0] for r in ring] + ring[-1][1:-1] + [r[-1] for r in reversed(ring)], 0.0085, rim, "head", sides=3); g_studs([(pt(83, -0.01, 0.13), H.a * x)], gd, "head", 0.014)
    module("Body")


FIG_SULTANATE["sapper"] = sapper
