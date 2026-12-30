# The Sultanate's Alchemical Lion (class D, 50 mm), on the owner's references as cues only (docs/art-pipeline.md). Run by make_figures.py
# in its own names, after figures_court.py, whose shapes and paints it uses. Built in inches as drawn, the face toward -y.
# Its flesh is one skin round muscles given as solids (LN_FLESH: a distance field each part of which names its bone), so straps,
# discs and locks are laid on it by asking that field, and each point is bound to the bones its muscles belong to (RIG_SKIN).
import numpy as _np


class Field:
    # solids blended into one: (kind, numbers, bone, how softly it melts into what came before)
    def __init__(self): self.parts = []
    def cone(self, a, b, ra, rb, bone, k=0.03): self.parts.append(("cone", (_np.array(a, float), _np.array(b, float), ra, rb), bone, k)); return self
    def ball(self, c, r, bone, k=0.03, tilt=None):   # an ellipsoid; tilt: its own three axes
        self.parts.append(("ball", (_np.array(c, float), _np.array(r, float), None if tilt is None else _np.array([list(t) for t in tilt], float)), bone, k)); return self
    def line(self, pts, radii, bone, k=0.03):
        for a, b, ra, rb in zip(pts, pts[1:], radii, radii[1:]): self.cone(a, b, ra, rb, bone, k)
        return self
    def one(self, part, P):
        kind, v = part[0], part[1]
        if kind == "cone":
            a, b, ra, rb = v; ab = b - a; t = _np.clip(((P - a) @ ab) / max(1e-9, ab @ ab), 0, 1); return _np.linalg.norm(P - a - t[:, None] * ab, axis=1) - (ra + (rb - ra) * t)
        c, r, ax = v; q = P - c
        if ax is not None: q = q @ ax.T
        k0 = _np.linalg.norm(q / r, axis=1); k1 = _np.linalg.norm(q / (r * r), axis=1); return k0 * (k0 - 1) / _np.maximum(k1, 1e-9)
    def at(self, P):
        d = None
        for p in self.parts:
            e = self.one(p, P)
            if d is None: d = e; continue
            k = p[3]; h = _np.maximum(k - _np.abs(d - e), 0) / k; d = _np.minimum(d, e) - h * h * k * 0.25
        return d
    def bones(self, P, soft=0.035):   # each point's share of each bone
        names = sorted({p[2] for p in self.parts}); near = _np.full((len(P), len(names)), 9.0)
        for p in self.parts: i = names.index(p[2]); near[:, i] = _np.minimum(near[:, i], self.one(p, P))
        w = _np.exp(-(near - near.min(1, keepdims=True)) / soft); w /= w.sum(1, keepdims=True); w[w < 0.04] = 0; w /= w.sum(1, keepdims=True)
        return names, w
    def f(self, p): return float(self.at(_np.array([[p.x, p.y, p.z]]))[0])
    def normal(self, p, h=0.006):
        P = _np.array([[p.x, p.y, p.z]] * 6); P[0, 0] += h; P[1, 0] -= h; P[2, 1] += h; P[3, 1] -= h; P[4, 2] += h; P[5, 2] -= h; v = self.at(P)
        return _V((v[0] - v[1], v[2] - v[3], v[4] - v[5])).normalized()
    def on(self, p, up=0.0):   # the nearest place on the skin, `up` off it
        p = _V(p)
        for _ in range(8): p = p - self.normal(p) * self.f(p) * 0.9
        return p + self.normal(p) * up
    def cast(self, o, d, up=0.0, far=0.9):   # from outside, inward: the first skin met on the way from o + d * far to o
        o, d = _V(o), _V(d).normalized(); n = 240; T = _np.linspace(far, 0, n); v = self.at(_np.array(o)[None, :] + T[:, None] * _np.array(d)[None, :]); hit = _np.nonzero(v < 0)[0]
        return o + d * ((T[hit[0]] if len(hit) else 0.05) + up)


def ln_skin(fn, lo, hi, step):
    # the surface where fn(points) = 0, by surface nets: one point a crossed cell, one face a crossed edge
    ax = [_np.arange(a, b + step, step) for a, b in zip(lo, hi)]; n = [len(a) for a in ax]; G = _np.stack(_np.meshgrid(*ax, indexing="ij"), -1).reshape(-1, 3)
    D = _np.concatenate([fn(G[i:i + 400000]) for i in range(0, len(G), 400000)]).reshape(n); S = D < 0
    m = [k - 1 for k in n]; summ = _np.zeros(m + [3]); cnt = _np.zeros(m)
    for a in range(3):
        for u in (0, 1):
            for w in (0, 1):
                o = [0, 0, 0]; b_, c_ = [x for x in range(3) if x != a]; o[b_], o[c_] = u, w; e = list(o); e[a] = 1
                s0 = tuple(slice(o[i], o[i] + m[i]) for i in range(3)); s1 = tuple(slice(e[i], e[i] + m[i]) for i in range(3)); d0, d1 = D[s0], D[s1]; x = (d0 < 0) != (d1 < 0)
                t = _np.where(x, d0 / _np.where(d0 == d1, 1, d0 - d1), 0); pt = _np.zeros(m + [3]); pt[..., a] = t; pt[..., b_] = u; pt[..., c_] = w; summ += pt * x[..., None]; cnt += x
    ids = -_np.ones(m, int); act = cnt > 0; ids[act] = _np.arange(act.sum()); cell = _np.stack(_np.nonzero(act), -1); vs = (cell + summ[act] / cnt[act][:, None]) * step + _np.array(lo); fs = []
    for a in range(3):
        b_, c_ = (a + 1) % 3, (a + 2) % 3; s0 = [slice(None)] * 3; s1 = [slice(None)] * 3; s0[a] = slice(0, -1); s1[a] = slice(1, None); A, B_ = S[tuple(s0)], S[tuple(s1)]
        for flip, X in ((False, A & ~B_), (True, ~A & B_)):
            I = _np.stack(_np.nonzero(X), -1); I = I[(I[:, b_] > 0) & (I[:, c_] > 0) & (I[:, b_] < m[b_]) & (I[:, c_] < m[c_])]
            def cid(db, dc): J_ = I.copy(); J_[:, b_] -= db; J_[:, c_] -= dc; return ids[J_[:, 0], J_[:, 1], J_[:, 2]]
            q = _np.stack([cid(1, 1), cid(0, 1), cid(0, 0), cid(1, 0)], -1); fs.append(q[:, ::-1] if flip else q)
    return vs, _np.concatenate(fs)


def ln_mesh(fn, lo, hi, step, tris_, m, bone=None, smooth=2, sharp=180, worn=False):   # that surface, brought down to a number of triangles
    vs, fs = ln_skin(fn, lo, hi, step); me = bpy.data.meshes.new("ln"); me.from_pydata(vs.tolist(), [], fs.tolist()); o = bpy.data.objects.new("ln", me); scn.collection.objects.link(o)
    if smooth: s = o.modifiers.new("s", "SMOOTH"); s.factor = 0.5; s.iterations = smooth
    d = o.modifiers.new("d", "DECIMATE"); d.ratio = min(1.0, tris_ / max(1, 2 * len(fs))); out = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o)
    return ct_solid([v.co.copy() for v in out.vertices], [tuple(p.vertices) for p in out.polygons], m, bone, sharp, worn=worn)


def ln_segment(q, a, b): ab = b - a; t = max(0.0, min(1.0, (q - a).dot(ab) / ab.length_squared)); return (q - a - ab * t).length


LN_V = lambda x, y: _V((x, y, 0))
def ln_poly(q, pts, w, closed=True): return any(ln_segment(q, LN_V(*a), LN_V(*b)) < w for a, b in zip(pts, pts[1:] + (pts[:1] if closed else [])))
def ln_sign(kind, u, v, w):
    # the circles cut in its hide, our own: u, v from -1 to 1 across the mark, w half a line's width
    r = math.hypot(u, v); a = math.atan2(u, v); q = LN_V(u, v)
    if kind == "work":     # a double ring with eight studs; in it a triangle on its point, a drop in that, a bar across
        if abs(r - 0.97) < w or abs(r - 0.76) < w * 0.8: return True
        if 0.76 < r < 0.97 and abs((a / (math.pi / 4) + 0.5) % 1 - 0.5) < 0.09: return True
        return ln_poly(q, [(0, -0.72), (0.62, 0.36), (-0.62, 0.36)], w) or math.hypot(u, v + 0.02) < 0.13 or ln_poly(q, [(-0.3, 0.6), (0.3, 0.6)], w, False)
    if kind == "flask":    # a triangle over a cup, two horns to it
        return ln_poly(q, [(0, 0.95), (0.6, -0.1), (-0.6, -0.1)], w) or (abs(math.hypot(u, v + 0.1) - 0.62) < w and v < -0.1) or ln_poly(q, [(0, 0.45), (0, -0.7)], w, False) or ln_poly(q, [(-0.3, -0.98), (0.3, -0.98)], w, False)
    # "sun": a ring with a lozenge in it, seven short rays outside
    if abs(r - 0.62) < w: return True
    if 0.7 < r < 0.98 and abs((a / (2 * math.pi / 7) + 0.5) % 1 - 0.5) * r < 0.075: return True
    return ln_poly(q, [(0, 0.42), (0.3, 0), (0, -0.42), (-0.3, 0)], w) or r < 0.09


def alchemical_lion():
    # Alchemical Lion: a beast made in a workshop, hunched on its knuckles like a great ape: flayed, pallid hide over far too much
    # muscle, small crouched hind legs, a shaggy black mane from the brow to the loins, a beard caked in blood. Over its face an
    # old brass mask with a cat's brow and muzzle; the real jaw hangs open under it. Brass discs strapped on shoulder, back and
    # haunch, plates hanging at the waist, the makers' circles cut in its arms. The seat colour: a torn cloth over the loins, a
    # rag round one arm.
    global UV_ANGLE, HIPS, RIG_SKIN, TEX_MOST
    ct_begin(tex=512, body=40000, skin="96788a", skind="4e2a3c", skinl="bda2ae", raw="7c2830", rawd="3c0e18", vein="5c4468", blood="640e0c", bloodd="2e0606", mark="5e0a10", gold="5e4322", goldd="2e200f", goldl="8a6a3a", verd="46503c",
             hide="2c2422", hided="110d0d", hidel="5c4e46", horn="38302e", hornd="161212", hornl="84766a", bone="c0ac86", boned="6e5236", bonel="e8dcb8", leather="3a2418", leatherd="1a100b", leatherl="5e4028", gum="7a1c22", ember="ff7a1c", emberl="ffcf70", ruff="5e4431", ruffd="2a1a12", ruffl="a58560")
    UV_ANGLE = 70; TEX_MOST = {"Body": 1280, "Helmet": 768, "HelmetMane": 1536, "Mane": 1792, "Chest": 1088, "Accent": 448}   # (about as many texels to an inch on each: they are all shrunk alike afterwards)
    C = CT_C; X, Y, Z = _V((1, 0, 0)), _V((0, 1, 0)), Z3
    J = ct_joints((0.43, -0.14, 1.20), (0.750, -0.02, 0.77), (0.54, -0.25, 0.17), (0.21, 0.40, 0.58), (0.47, 0.10, 0.46), (0.43, 0.46, 0.12), (0, -0.38, 1.18), (0, -0.84, 1.26),
                  right={"lowerarm01": (-0.745, 0.05, 0.78), "wrist": (-0.605, -0.15, 0.17), "foot": (-0.43, 0.51, 0.12), "lowerleg01": (-0.48, 0.13, 0.46)})
    HIPS = _V((0, 0.38, 0.64)); RIG_PTS["hips"] = HIPS.copy()
    for s in "LR": RIG_PTS[f"wrist.{s}"] = J[f"lowerarm01.{s}"].lerp(J[f"wrist.{s}"], 0.77)   # (the page's hand is a third of a forearm beyond this: in the wrist)

    # ---- the flesh ----
    T = Field()   # the trunk
    T.ball((0, -0.12, 1.02), (0.36, 0.33, 0.34), "chest").ball((0, 0.00, 1.24), (0.38, 0.28, 0.23), "chest", 0.08).ball((0, 0.20, 0.80), (0.25, 0.32, 0.23), "pelvis", 0.10).ball((0, 0.41, 0.68), (0.26, 0.23, 0.22), "pelvis", 0.06)
    for x in (1, -1):
        T.ball((0.17 * x, -0.33, 1.00), (0.19, 0.13, 0.17), "chest", 0.012)                      # breast
        T.cone((0.28 * x, 0.10, 1.12), (0.19 * x, 0.28, 0.80), 0.15, 0.08, "chest", 0.014)        # the broad muscle of the back
        T.cone((0.10 * x, 0.10, 1.38), (0.36 * x, -0.06, 1.33), 0.12, 0.13, "chest", 0.04)        # neck to shoulder
        T.cone((0.055 * x, 0.16, 1.24), (0.06 * x, 0.50, 0.83), 0.09, 0.05, "chest", 0.03)   # either side of the spine
        for i in range(4): T.cone((0.30 * x, -0.12 + 0.085 * i, 0.90 - 0.012 * i), (0.20 * x, -0.20 + 0.085 * i, 0.74), 0.034, 0.02, "chest" if i < 2 else "pelvis", 0.02)   # ribs
    T.line(ct_line([(0, 0.58, 0.78), (0.02, 0.74, 0.81), (0.10, 0.84, 0.72), (0.20, 0.84, 0.58), (0.28, 0.76, 0.50)], 3), [0.050 - 0.0024 * i for i in range(13)], "pelvis", 0.04)   # the tail, brought round one haunch
    LN_FLESH = Field(); LN_FLESH.parts = list(T.parts); F = LN_FLESH; claws = []
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]; ua, la = f"upperarm.{s}", f"lowerarm.{s}"; d = (el - sh).normalized(); e = (wr - el).normalized()
        out = _V((x, 0.1, 0.35)); out = (out - d * out.dot(d)).normalized(); fr = d.cross(out) * 1.0; fr = fr if fr.y < 0 else -fr; ab = lambda t, o=0.0, f=0.0: sh.lerp(el, t) + out * o + fr * f
        F.cone(ab(-0.05), ab(0.95), 0.175, 0.12, ua, 0.08)
        F.cone(ab(-0.12, 0.05, 0.10), ab(0.48, 0.075, 0.05), 0.132, 0.040, ua, 0.010).cone(ab(-0.14, 0.09, -0.01), ab(0.54, 0.105, 0.0), 0.132, 0.038, ua, 0.010).cone(ab(-0.10, 0.05, -0.12), ab(0.46, 0.08, -0.06), 0.125, 0.040, ua, 0.010)   # the shoulder's three heads
        F.line([ab(0.22, -0.02, 0.09), ab(0.55, -0.02, 0.115), ab(0.95, 0.0, 0.06)], [0.06, 0.122, 0.05], ua, 0.010)                        # before
        F.line([ab(0.18, 0.02, -0.10), ab(0.55, 0.03, -0.115), ab(0.98, 0.02, -0.06)], [0.07, 0.122, 0.06], ua, 0.010)                       # behind
        o2 = _V((x, 0.0, 0.2)); o2 = (o2 - e * o2.dot(e)).normalized(); f2 = e.cross(o2); f2 = f2 if f2.y < 0 else -f2; ac = lambda t, o=0.0, f=0.0: el.lerp(wr, t) + o2 * o + f2 * f
        F.cone(ac(0), ac(1.0), 0.145, 0.112, la, 0.05).ball(el + _V((0.02 * x, 0.075, 0.02)), (0.075, 0.07, 0.08), la, 0.03)
        F.line([ac(-0.12, 0.05, 0.05), ac(0.24, 0.085, 0.05), ac(0.62, 0.05, 0.03), ac(0.98, 0.02, 0.02)], [0.080, 0.145, 0.104, 0.054], la, 0.009)       # the forearm's great bellies
        F.line([ac(0.0, 0.03, -0.07), ac(0.28, 0.03, -0.095), ac(0.65, 0.02, -0.055), ac(0.98, 0.0, -0.03)], [0.066, 0.126, 0.088, 0.05], la, 0.009)
        F.line([ac(0.02, -0.05, 0.04), ac(0.26, -0.075, 0.045), ac(0.62, -0.045, 0.03), ac(0.95, -0.02, 0.01)], [0.066, 0.122, 0.088, 0.05], la, 0.009)
        # the hand, spread flat on the ground
        fw = _V((0.10 * x, -1, 0)).normalized(); tr = _V((-fw.y, fw.x, 0)) * x; w0 = _V((wr.x, wr.y, 0)); big_ = 1.24; h = lambda f, t, z: w0 + fw * f * big_ + tr * t * big_ + Z * z * (1.12 if z > 0.004 else 1)
        F.cone(h(-0.02, 0, 0.17), h(0.05, 0, 0.09), 0.10, 0.085, la, 0.04).ball(h(0.075, 0.0, 0.068), (0.165, 0.148, 0.070), la, 0.04)
        for i in range(4):
            j = i - 1.5; ff = (fw + tr * j * 0.27).normalized(); b = h(0.115 - 0.010 * j * j, j * 0.067, 0.0); at = lambda f, z, b=b, ff=ff: b + ff * f + Z * z; big = 1.22 if i in (1, 2) else 1.10
            F.line([at(-0.09, 0.115), at(0.0, 0.103)], [0.022, 0.038 * big], la, 0.025).line([at(0.0, 0.100), at(0.060 * big, 0.098), at(0.115 * big, 0.050)], [0.040 * big, 0.036 * big, 0.033 * big], la, 0.012)
            claws.append(([at(0.108 * big, 0.056), at(0.148 * big, 0.066), at(0.188 * big, 0.044), at(0.206 * big, 0.003)], 0.034, la))
        th = lambda f, t, z: h(f, -t, z); F.line([th(0.0, 0.09, 0.085), th(0.055, 0.150, 0.070), th(0.105, 0.170, 0.045)], [0.052, 0.045, 0.037], la, 0.015); claws.append(([th(0.10, 0.168, 0.05), th(0.140, 0.178, 0.056), th(0.172, 0.180, 0.034), th(0.186, 0.178, 0.003)], 0.030, la))
        # ---- the hind leg, folded under it ----
        hip, kn, an = J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"], J[f"foot.{s}"]; ul, ll = f"upperleg.{s}", f"lowerleg.{s}"
        F.cone(hip, kn, 0.165, 0.105, ul, 0.06).ball(hip.lerp(kn, 0.45) + _V((0.05 * x, 0.04, 0.05)), (0.14, 0.18, 0.13), ul, 0.012).cone(hip.lerp(kn, 0.2) + _V((0, 0, -0.08)), kn + _V((0, 0.03, -0.04)), 0.09, 0.06, ul, 0.02).ball(kn + _V((0.01 * x, -0.03, 0.01)), (0.075, 0.07, 0.075), ll, 0.03)
        F.line([kn, kn.lerp(an, 0.4) + _V((0.015 * x, 0.035, 0.01)), an + _V((0, 0.02, 0.05))], [0.085, 0.092, 0.062], ll, 0.03).cone(an + _V((0, 0.02, 0.05)), an + _V((0, 0.04, -0.055)), 0.062, 0.058, ll, 0.03)
        fw = _V((0.30 * x, -1, 0)).normalized(); tr = _V((-fw.y, fw.x, 0)); w0 = _V((an.x, an.y, 0)); h = lambda f, t, z: w0 + fw * f + tr * t + Z * z
        F.cone(h(0.0, 0, 0.085), h(0.13, 0, 0.055), 0.064, 0.054, ll, 0.04).cone(h(0.13, -0.04, 0.052), h(0.13, 0.04, 0.052), 0.050, 0.050, ll, 0.03)
        for i in range(4):
            j = i - 1.5; ff = (fw + tr * j * 0.18).normalized(); b = h(0.15 - 0.008 * j * j, j * 0.044, 0.0); at = lambda f, z, b=b, ff=ff: b + ff * f + Z * z
            F.line([at(0, 0.055), at(0.045, 0.062), at(0.085, 0.034)], [0.030, 0.029, 0.026], ll, 0.012); claws.append(([at(0.078, 0.040), at(0.105, 0.046), at(0.130, 0.030), at(0.142, 0.003)], 0.019, ll))
    # veins and cords standing on the arms
    B0 = Field(); B0.parts = list(F.parts); NT = Field(); NT.parts = [p for p in F.parts if not (p[2] == "pelvis" and p[0] == "cone" and p[1][2] < 0.0505) and "arm" not in p[2] and "lower" not in p[2]]   # (NT: without its tail and arms)
    veins = []
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]
        for pts, r in (([sh + _V((0.10 * x, -0.26, -0.02)), sh.lerp(el, 0.5) + _V((0.06 * x, -0.22, 0.06)), sh.lerp(el, 0.85) + _V((0.0, -0.22, 0)), el.lerp(wr, 0.25) + _V((-0.10 * x, -0.16, 0)), el.lerp(wr, 0.55) + _V((-0.02 * x, -0.16, 0.0)), el.lerp(wr, 0.85) + _V((0.06 * x, -0.12, 0.03))], 0.013),
                       ([el.lerp(wr, 0.05) + _V((0.2 * x, -0.02, 0.03)), el.lerp(wr, 0.35) + _V((0.2 * x, 0.05, 0)), el.lerp(wr, 0.6) + _V((0.16 * x, 0.0, 0)), el.lerp(wr, 0.92) + _V((0.14 * x, -0.03, 0))], 0.011),
                       ([sh.lerp(el, 0.05) + _V((0.22 * x, -0.05, 0.14)), sh.lerp(el, 0.45) + _V((0.2 * x, 0.06, 0.12)), sh.lerp(el, 0.8) + _V((0.2 * x, 0.02, 0.08))], 0.011)):
            line = [B0.on(q) for q in ct_line(pts, 5)]; veins.append(line)
            for a, b in zip(line, line[1:]): F.cone(a, b, r, r, B0.bones(_np.array([list(a)]))[0][int(B0.bones(_np.array([list(a)]))[1][0].argmax())], 0.012)
    from mathutils.kdtree import KDTree
    vt = KDTree(sum(map(len, veins)) * 6); k_ = 0
    for l_ in veins:
        for a, b in zip(l_, l_[1:]):
            for i in range(6): vt.insert(a.lerp(b, i / 6), k_); k_ += 1
    vt.balance()

    # the circles cut in it: (kind, limb from, to, share along it, the way it looks, half its size)
    marks = []
    def mark(kind, a, b, t, look, size):
        d = (b - a).normalized(); look = _V(look); look = (look - d * look.dot(d)).normalized(); c = a.lerp(b, t); r = (B0.cast(c, look, far=0.4) - c).length; marks.append((kind, c, d, look, d.cross(look).normalized(), r, size))
    for s, x in (("L", 1), ("R", -1)):
        sh, el, wr = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"], J[f"wrist.{s}"]
        mark("work" if x > 0 else "sun", el, wr, 0.36, (0.50 * x, -0.85, 0.15), 0.150); mark("flask", el, wr, 0.88, (0.25 * x, -0.95, 0.3), 0.095)
        mark("sun" if x > 0 else "work", sh, el, 0.66, (0.45 * x, -0.65, 0.45), 0.120); mark("flask" if x > 0 else "sun", el, wr, 0.42, (0.80 * x, 0.65, 0.1), 0.115)
    hands = [J["wrist.L"] + _V((0, -0.10, -0.12)), J["wrist.R"] + _V((0, -0.10, -0.12))]; FACE = _V((0, -0.72, 0.95))

    def hide(p, n, ao, e):
        for kind, c, d, look, side, r, size in marks:
            q = p - c; v = q.dot(d)
            if abs(v) > size * 1.25 or q.dot(look) < 0 or n.dot(look) < -0.1: continue
            u = math.atan2(q.dot(side), q.dot(look)) * r
            if abs(u) > size * 1.25: continue
            if ln_sign(kind, u / size, -v / size, 0.0095 / size): return psx_lit(C["mark"] if _nz.noise(p * 60) < 0.25 else C["blood"], n, max(ao, 0.6), p=p)
            if math.hypot(u, v) < size * 1.08 and _nz.noise(p * 22) > -0.1: ao = min(ao, 0.8)
        g = _nz.noise(p * 14) + 0.45 * _nz.noise(p * 45); near = min((p - q).length for q in hands)
        k = near / 0.36 + 0.5 * g                                             # its hands and wrists in blood, runs up the arm
        if k < 0.60: return psx_lit(C["blood"] if n.dot(PSX_LIGHT) + 0.7 * _nz.noise(p * 34) > 0.15 else C["bloodd"], n, max(ao, 0.45), metal=k < 0.3, p=p)
        if (p - FACE).length < 0.42 and _nz.noise(_V((p.x * 22, p.y * 22, p.z * 5))) > -0.1 + (p - FACE).length: return psx_lit(C["bloodd"], n, ao, p=p)
        # muscle: strands along the limb it belongs to, the skin gone from between them
        a, b = LIMB(p); d = (b - a).normalized(); q = p - a; al = q.dot(d); across = q - d * al
        w = _nz.noise(_V((across.x * 34, across.y * 34, across.z * 34)) + _V((al * 5, 0, 3))); s = n.dot(PSX_LIGHT) + 0.10 * _nz.noise(p * 20)
        c = C["skinl"] if s > 0.60 else (C["skin"] if s > -0.05 else C["skin"].lerp(C["skind"], 0.6))
        raw = _nz.noise(p * 5.5 + _V((4, 1, 8))) + 0.3 * _nz.noise(p * 17)
        if ao < 0.62: c = c.lerp(C["rawd"] if ao < 0.45 else C["raw"], 0.75)
        elif raw > 0.22: c = (C["raw"] if w > -0.15 else C["rawd"]).lerp(c, 0.25 if raw > 0.38 else 0.5)
        elif w > 0.32: c = c.lerp(C["raw"], 0.55)
        elif w < -0.42: c = c.lerp(C["skinl"], 0.5)
        if k < 0.95: c = c.lerp(C["blood"], 0.55 * (0.95 - k) / 0.35 + 0.1)
        v_ = vt.find(p)[2]
        if v_ < 0.012: c = C["skinl"].lerp(C["vein"], 0.55 if _nz.noise(p * 30) > -0.2 else 0.85)
        elif v_ < 0.021: c = c.lerp(C["skind"], 0.6)
        if p.z < 0.16 and _nz.noise(p * 26) > 0.2: c = c.lerp(C["mud"], 0.6)
        return psx_lit(c, n, max(ao, 0.6), p=p)
    LIMBS = [(J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"]) for s in "LR"] + [(J[f"lowerarm01.{s}"], J[f"wrist.{s}"]) for s in "LR"] + [(J[f"upperleg01.{s}"], J[f"lowerleg01.{s}"]) for s in "LR"] + [(J[f"lowerleg01.{s}"], J[f"foot.{s}"]) for s in "LR"] + [(_V((0, -0.3, 1.1)), _V((0, 0.5, 0.8)))]
    def LIMB(p): return min(LIMBS, key=lambda l: ln_segment(p, *l) - (0.2 if l is LIMBS[-1] else 0))
    HIDE = ct_mat(hide); module("Body"); step = 0.0135 if not os.environ.get("FIG_FAST") else 0.018
    rough = lambda P: F.at(P) + 0.0035 * _np.sin(P[:, 0] * 47 + 3 * _np.sin(P[:, 2] * 19)) * _np.sin(P[:, 1] * 41 + P[:, 2] * 53)
    ln_mesh(lambda P: _np.maximum(rough(P), 0.002 - P[:, 2]), (-1.02, -0.98, -0.03), (1.02, 1.0, 1.58), step, 17000, HIDE, None, 1)
    RIG_SKIN = (lambda P: F.bones(P), {"Body"})
    CLAW = ct_mat(ct_metal("horn"))
    for pts, r, bone in claws: ct_horn(pts, r, None, bone, 7, 5, 3)

    # ---- the head: the beast's own jaws, and the mask over the rest ----
    HX = _V((0, -0.62, 1.10)); hf = _V((0.13, -0.97, -0.20)).normalized(); hu = _V((-0.07, -0.20, 0.975)); hu = (hu - hf * hu.dot(hf)).normalized(); hx = hu.cross(hf) * -1; hx = hx if hx.x > 0 else -hx
    hp = lambda a, u, f: HX + hx * a + hu * u + hf * f; ax = (hx, hf, hu)
    module("Helmet")
    def meat(p, n, ao, e):
        if n.z < -0.2 or ao < 0.5: return psx_lit(C["bloodd"], n, 1, p=p)
        return psx_lit(C["gum"].lerp(C["bloodd"], 0.6) if _nz.noise(p * 40) > 0.0 else (C["blood"] if _nz.noise(p * 19) > -0.1 else C["skind"]), n, ao, metal=_nz.noise(p * 24) > 0.3, p=p)
    MEAT = ct_mat(meat); S = Field()
    S.ball(hp(0, 0.02, 0.0), (0.155, 0.17, 0.165), "head", tilt=ax).cone(hp(0, -0.035, 0.08), hp(0, -0.05, 0.225), 0.095, 0.068, "head", 0.05)
    for x in (1, -1): S.line([hp(0.135 * x, -0.10, 0.00), hp(0.122 * x, -0.255, 0.11), hp(0.062 * x, -0.285, 0.240)], [0.055, 0.046, 0.040], "head", 0.03)
    S.cone(hp(-0.05, -0.285, 0.245), hp(0.05, -0.285, 0.245), 0.040, 0.040, "head", 0.03).ball(hp(0, -0.235, 0.14), (0.060, 0.12, 0.022), "head", 0.03, tilt=ax)   # the tongue lies between
    ln_mesh(S.at, (-0.24, -0.95, 0.74), (0.24, -0.40, 1.36), 0.0105, 2600, MEAT, "head", 1)
    def tooth_(p, n, ao, e):   # yellow at the root, blood between
        g = _nz.noise(p * 50); u = abs((p - HX).dot(hu) + 0.175) / 0.09; c = C["bonel"].lerp(C["bone"], min(1, u)) if g > -0.3 else C["bone"].lerp(C["boned"], min(1, u) * 0.7)
        return psx_lit(C["blood"] if u > 0.85 and g > -0.1 else c, n, max(ao, 0.6), p=p)
    TT_ = ct_mat(tooth_); TOOTH = lambda pts, r: ct_horn(pts, r, TT_, "head", 6, 2, 3)
    for x in (1, -1):
        TOOTH([hp(0.066 * x, -0.085, 0.248), hp(0.076 * x, -0.17, 0.283), hp(0.070 * x, -0.262, 0.272)], 0.031)      # the long fangs under the mask
        TOOTH([hp(0.088 * x, -0.262, 0.240), hp(0.118 * x, -0.180, 0.272), hp(0.128 * x, -0.085, 0.262)], 0.030)     # and the tusks that rise outside them
        for i, (a, f) in enumerate(((0.022, 0.275), (0.092, 0.175), (0.108, 0.125))): TOOTH([hp(a * x, -0.09, f), hp(a * x, -0.125, f), hp(a * x, -0.150 + 0.01 * i, f - 0.004)], 0.014)
        for i, (a, f) in enumerate(((0.018, 0.268), (0.050, 0.264), (0.112, 0.165), (0.122, 0.115))): TOOTH([hp(a * x, -0.258, f), hp(a * x, -0.215, f + 0.003), hp(a * x, -0.185, f)], 0.015)
    M_ = Field()   # the mask: a cat's brow, cheeks and muzzle beaten out of one sheet
    M_.ball(hp(0, 0.045, 0.015), (0.200, 0.195, 0.205), "head", tilt=ax).cone(hp(0, 0.06, 0.17), hp(0, 0.008, 0.268), 0.050, 0.034, "head", 0.035).cone(hp(-0.026, 0.004, 0.282), hp(0.026, 0.004, 0.282), 0.020, 0.020, "head", 0.015)
    for x in (1, -1): M_.ball(hp(0.046 * x, -0.046, 0.232), (0.060, 0.072, 0.046), "head", 0.010, tilt=ax)   # the lip's two halves
    for x in (1, -1):
        M_.line([hp(0.020 * x, 0.075, 0.215), hp(0.085 * x, 0.110, 0.195), hp(0.165 * x, 0.165, 0.110)], [0.026, 0.032, 0.018], "head", 0.022)   # brows, drawn up
        M_.line([hp(0.055 * x, -0.03, 0.235), hp(0.125 * x, -0.020, 0.170), hp(0.185 * x, 0.030, 0.060)], [0.026, 0.030, 0.018], "head", 0.025)  # cheeks
    M_.line([hp(0, 0.06, 0.225), hp(0, 0.17, 0.165), hp(0, 0.255, 0.04)], [0.020, 0.024, 0.016], "head", 0.018)                                 # the comb over its crown
    M_.line([hp(0.200 * math.sin(a), 0.045 + 0.196 * math.cos(a), -0.040) for a in (math.radians(-125 + 250 * i / 20) for i in range(21))], [0.017] * 21, "head", 0.012)   # its rolled rim
    E = Field()
    for x in (1, -1): E.cone(hp(0.052 * x, 0.030, 0.27), hp(0.122 * x, 0.064, 0.225), 0.018, 0.021, "head", 0.01).cone(hp(0.052 * x, 0.030, 0.17), hp(0.122 * x, 0.064, 0.125), 0.018, 0.021, "head", 0.01).cone(hp(0.087 * x, 0.047, 0.24), hp(0.087 * x, 0.047, 0.14), 0.026, 0.026, "head", 0.02)
    N_ = Field()
    for x in (1, -1): N_.cone(hp(0.016 * x, -0.014, 0.33), hp(0.030 * x, -0.006, 0.285), 0.0085, 0.0085, "head", 0.01)
    HU, HF, H0 = _np.array(hu), _np.array(hf), _np.array(HX)
    def mask_at(P):
        d = M_.at(P); shell = _np.maximum(d, -(d + 0.022)); up = (P - H0) @ HU; f = (P - H0) @ HF
        low = -0.080 + 0.10 * _np.clip(-f / 0.12, -1, 0.6) * 0 - up                              # its lower edge
        back = -0.055 - f                                                                        # open behind
        return _np.maximum.reduce([shell, low, back, -E.at(P), -N_.at(P)])
    eyes = [hp(0.087 * x, 0.046, 0.154) for x in (1, -1)]
    def brass(p, n, ao, e):   # old brass: green in the hollows, bright where hands and weather rub it, blood at the mouth
        s = n.dot(PSX_LIGHT); g = _nz.noise(p * 13) + 0.4 * _nz.noise(p * 44); u = (p - HX).dot(hu); r = math.hypot(p.x, 0)
        if p.y < -0.45 and u < 0.02 and _nz.noise(_V((p.x * 45, p.y * 20, p.z * 9))) > 0.15 + u * 4: return psx_lit(C["blood"] if g > -0.1 else C["bloodd"], n, ao, p=p)
        if e < 0.0045: return psx_lit(C["goldl"], n, ao, metal=True, p=p)
        if 0.012 < e < 0.018 and ao > 0.4: return psx_lit(C["goldd"], n, ao, p=p)
        if ao < 0.45: return psx_lit(C["goldd"].lerp(C["verd"], 0.35), n, ao, p=p)
        c = C["goldl"] if s > 0.72 and g > -0.35 else (C["gold"] if s > -0.2 else C["goldd"])
        c = c.lerp(C["goldd"], 0.55 * sstep((g - 0.05) / 0.5)); fine = _nz.noise(p * 85)
        if g < -0.42: c = c.lerp(C["verd"], 0.4)
        if fine > 0.5: c = c.lerp(C["goldd"], 0.4)
        return psx_lit(c, n, max(ao, 0.6), metal=True, p=p)
    BRASS = ct_mat(brass)
    ln_mesh(mask_at, (-0.25, -0.95, 0.90), (0.25, -0.52, 1.42), 0.0062, 6000, BRASS, "head", 1, sharp=42, worn=True)
    rv = []   # rivets round its rim and over the brow
    for a in (-95, -65, -35, 35, 65, 95): a = math.radians(a); d = (hx * math.sin(a) + hu * math.cos(a)); rv.append((M_.cast(hp(0, 0.045, 0.005), d, 0.001, 0.4), d))
    for x in (1, -1): rv += [(M_.cast(hp(a * x, 0.045 + u, 0.0), hf, 0.001, 0.4), hf + hx * x * 0.4) for a, u in ((0.045, 0.115), (0.10, 0.10))]
    ct_studs(rv, BRASS, "head", 0.0115)
    EYE = ct_mat(lambda p, n, ao, e: (*C["emberl"], 1.0) if min((p - q).length for q in eyes) < 0.013 else ((*C["ember"], 1.0) if min((p - q).length for q in eyes) < 0.024 else C["ink"]))
    for x in (1, -1): b = hp(0.087 * x, 0.047, 0.122); o = Field().ball(b, (0.046, 0.030, 0.034), "head", tilt=ax); ln_mesh(o.at, tuple(b - _V((0.06, 0.06, 0.06))), tuple(b + _V((0.06, 0.06, 0.06))), 0.012, 160, EYE, "head", 0)

    # ---- the mane, the beard, the ruff down its back ----
    locks = []   # (its line, its width, its share of light)
    def fur(p, n, ao, e):
        _, i, _ = ft.find(p); l, t, side = fl[i]; h = _nz.noise(_V((l * 7.7, 1, 2))); q = side.dot(p); st = _nz.noise(_V((q * 120, t * 2.2, l * 3.1))); s = n.dot(PSX_LIGHT)
        if locks[l][2] == "ruff": c = C["ruffd"].lerp(C["ruff"], min(1, 0.2 + t * 1.8)) if st < 0 else C["ruff"].lerp(C["ruffl"], min(1.0, 0.15 + t * 0.9 + 0.5 * h))   # (about its face, lighter: the head parts from the neck)
        else: c = C["hided"].lerp(C["hide"], min(1, t * 2.0)) if st < 0 else C["hide"].lerp(C["hidel"], min(0.6, 0.1 + t * 0.5 + 0.4 * h))
        if s < -0.25: c = c.lerp(C["hided"], 0.5)
        if locks[l][2] == "beard" and _nz.noise(p * 11) + 0.7 - 2.4 * (FACE.z - 0.06 - p.z) > 0.25: c = (C["blood"] if st > -0.1 else C["bloodd"]).lerp(c, 0.2)
        return psx_lit(c, n, max(ao, 0.5), p=p)
    FUR = ct_mat(fur)
    rnd = lambda i, k: 0.5 + 0.5 * _nz.noise(_V((i * 3.17 + 0.5, k * 5.3 + 0.2, 0.7)))
    def lock(root, go, long, w, bone, kind="mane", off=None, down=0.35, field=None, lift=0.035):   # one shaggy lock: from the root the way it goes, falling, lying on what is under it
        i = len(locks); pts = [root]; d = go.normalized(); n = 5; side = d.cross(off or Z).normalized() if d.cross(off or Z).length > 0.05 else X
        for k in range(n):
            jig = _V((_nz.noise(_V((i * 1.7, k, 0))), _nz.noise(_V((i * 1.7, k, 5))), _nz.noise(_V((i * 1.7, k, 9))))) * 0.55
            d = (d + _V((0, 0, -down)) + jig).normalized(); q = pts[-1] + d * long / n
            if field is not None:
                h = field.f(q); want = lift * (0.7 + 1.5 * rnd(i, 8)) * (1.0 + 0.6 * k / n)
                if h < want: q = q + field.normal(q) * (want - h)
            pts.append(q)
        line = pts; rs = [w * r for r in (0.75, 1.0, 0.92, 0.72, 0.42, 0.03)]; vs = []; N = 5; sd = side
        for k, (q, r) in enumerate(zip(line, rs)):
            dd = (line[min(k + 1, len(line) - 1)] - line[max(0, k - 1)]).normalized(); sd = (sd - dd * sd.dot(dd)).normalized(); up = sd.cross(dd)
            vs += [q + sd * math.cos(a) * r + up * math.sin(a) * r * 0.62 for a in (2 * math.pi * j / N for j in range(N))]
        fs = [(k * N + j, k * N + (j + 1) % N, (k + 1) * N + (j + 1) % N, (k + 1) * N + j) for k in range(len(line) - 1) for j in range(N)] + [tuple(range(N))]
        locks.append((line, sd, kind)); ct_solid(vs, fs, FUR, bone, 80, worn=False)
    MF = Field()   # what the mane lies on: the body, the skull and a pad between them
    MF.parts = [p for p in T.parts if p[2] == "chest"] + [q for q in B0.parts if q[2].startswith("upperarm")]
    PAD = Field(); PAD.ball((0, -0.34, 1.20), (0.29, 0.24, 0.27), "chest").ball((0, -0.08, 1.38), (0.30, 0.28, 0.17), "chest", 0.1)
    HP = Field(); HP.ball(hp(0, 0.03, -0.115), (0.235, 0.15, 0.225), "head", tilt=ax).ball(hp(0, -0.20, -0.03), (0.165, 0.13, 0.14), "head", 0.06, tilt=ax)
    MF.parts += PAD.parts
    def under(tone): return ct_mat(lambda p, n, ao, e: psx_lit(C["hided"] if _nz.noise(_V((p.x * 70, p.y * 12, p.z * 40))) < 0.2 else C["hide"], n, max(ao, 0.5), p=p))
    module("Mane"); ln_mesh(PAD.at, (-0.40, -0.66, 0.70), (0.40, 0.26, 1.62), 0.022, 700, under(0), "chest", 0)
    n_ = 0
    # over the shoulders and down the back, row on row, the hindmost first
    RF = Field(); RF.parts = [p for p in T.parts if p[2] == "chest"] + PAD.parts   # (where they root: never on an arm)
    for row in range(11):   # (a crest over neck and hump only: the bare back shows behind it)
        t = row / 10; y = 0.13 - 0.56 * t; half = 0.07 + 0.24 * min(1.0, t * 1.5) ** 0.8; long = 0.20 + 0.10 * min(1, t * 1.6); cnt = max(4, int(half * 2 / 0.058) + 1)
        for i in range(cnt):
            u = 2 * (i + 0.5 * (row % 2)) / (cnt - 0.5) - 1; n_ += 1; u += 0.16 * (rnd(n_, 1) - 0.5); xx = half * u; low = y > 0.26
            q = T.cast(_V((xx * 0.5, y, 0.75)), _V((xx * 0.5, 0, 0.4)), -0.012) if low else RF.cast(_V((xx * 0.35, y, 1.0)), _V((xx * 0.9, 0.04, 0.42 + 0.05 * (1 - abs(u)))), -0.012)
            lock(q, _V((0.75 * u, 0.80, 0.55 - 0.6 * abs(u))), long * (0.7 + 0.8 * rnd(n_, 2)), 0.031 * (0.75 + 0.6 * rnd(n_, 3)), "pelvis+chest" if low else "chest", down=0.30, field=T if low else MF, lift=0.022)
    # down before the shoulders, over the breast
    for row, (z, half) in enumerate(((1.06, 0.22), (1.13, 0.25), (1.21, 0.27), (1.29, 0.28))):
        for i in range(13):
            u = 2 * i / 12 - 1; n_ += 1; q = RF.cast(_V((0, -0.05, z)), _V((half * u, -0.34 - 0.08 * (1 - abs(u)), 0)), -0.012); lock(q, _V((0.9 * u, -0.45 * (1 - abs(u)) - 0.05, -0.35)), (0.19 + 0.02 * row) * (0.7 + 0.7 * rnd(n_, 2)), 0.032 * (0.75 + 0.6 * rnd(n_, 3)), "chest", down=0.42, field=MF, lift=0.022)
    ft = None
    module("HelmetMane"); ln_mesh(HP.at, (-0.30, -0.80, 0.74), (0.30, -0.34, 1.44), 0.022, 600, under(0), "head", 0)
    # round the mask: a ring of locks swept back from its edge, three deep
    for ring, (f, rx, ru, long, cnt) in enumerate(((-0.20, 0.215, 0.215, 0.30, 22), (-0.15, 0.225, 0.220, 0.30, 24), (-0.10, 0.220, 0.215, 0.28, 26), (-0.055, 0.205, 0.205, 0.23, 28), (-0.025, 0.196, 0.200, 0.15, 30))):
        for i in range(cnt):
            a = math.radians(-128 + 256 * (i + 0.5 * (ring % 2)) / (cnt - 0.5)); n_ += 1; q = hp(math.sin(a) * rx, 0.045 + math.cos(a) * ru, f); out = hx * math.sin(a) + hu * math.cos(a); lock(q, out * 0.95 - hf * (0.35 + 0.75 * max(0.0, math.cos(a))), long * (0.75 + 0.6 * rnd(n_, 2)), 0.033 * (0.8 + 0.5 * rnd(n_, 3)), "head", "ruff", off=hf, down=0.24 + 0.06 * ring)
    # the beard, from the cheeks round under the jaw
    for ring, (f, u0, wide, long, cnt) in enumerate(((-0.02, -0.17, 0.17, 0.34, 11), (0.05, -0.225, 0.150, 0.38, 11), (0.11, -0.27, 0.125, 0.38, 10), (0.17, -0.30, 0.095, 0.34, 9), (0.225, -0.312, 0.065, 0.27, 7), (0.262, -0.312, 0.042, 0.18, 5))):
        for i in range(cnt): u = 2 * i / (cnt - 1) - 1; n_ += 1; lock(hp(wide * u, u0 + 0.05 * u * u, f), _V((0.30 * u, -0.12 + 0.04 * ring, -1)), long * (0.7 + 0.7 * rnd(n_, 2)), 0.030 * (0.85 + 0.4 * rnd(n_, 3)), "head", "beard", off=hf, down=0.2)
    # ears through the mane: a cat's, torn
    for x in (1, -1):
        b = hp(0.150 * x, 0.200, -0.050); up = (hu * 0.85 + hx * 0.45 * x).normalized(); sd = (hx * x - up * up.dot(hx * x)).normalized(); fr = hf * 1.0
        def ear(p, n, ao, e, b=b, up=up, sd=sd):
            q = p - b; u, v = abs(q.dot(sd)) / 0.075, q.dot(up) / 0.15; st = _nz.noise(_V((q.dot(sd) * 110, v * 2, 3)))
            if n.dot(hf) > 0.1 and u < 0.62 * (1 - v) + 0.05: return psx_lit(C["skind"].lerp(C["hided"], 0.5), n, ao, p=p)
            return psx_lit(C["ruffd"] if st < -0.1 else C["ruff"], n, max(ao, 0.6), p=p)
        ct_sheet(lambda u, v: b + up * (0.165 * v - 0.05) + sd * ((u - 0.5) * 0.150 * (1 - v ** 1.7)) - fr * (0.045 * (1 - (2 * u - 1) ** 2) * (1 - v)), 6, 5, ct_mat(ear), "head", 0.026, sharp=70)
        for k, (o, f) in enumerate(((-0.07, 0.02), (-0.03, 0.03), (0.02, 0.03), (0.06, 0.02))): n_ += 1; lock(b + sd * o - up * 0.055 + hf * f, up * 0.9 + sd * o * 6 + hf * 0.15, 0.10 + 0.03 * rnd(n_, 2), 0.022, "head", "ruff", off=hf, down=0.05)   # tufts at its root
    # hair at the elbows and the end of the tail
    module("Mane")
    for s, x in (("L", 1), ("R", -1)):
        el, wr = J[f"lowerarm01.{s}"], J[f"wrist.{s}"]
        for i in range(11): n_ += 1; q = F.on(el.lerp(wr, -0.06 + 0.60 * rnd(n_, 4)) + _V((0.16 * x * (rnd(n_, 5) * 1.6 - 0.4), 0.16, 0.0)), -0.012); lock(q, _V((0.25 * x, 0.45, -0.7)), 0.12 + 0.10 * rnd(n_, 2), 0.022, f"lowerarm.{s}", down=0.35, field=F, lift=0.012)
    for i in range(8): a = 2 * math.pi * i / 8; n_ += 1; lock(_V((0.265 + 0.014 * math.cos(a), 0.775, 0.515 + 0.014 * math.sin(a))), _V((0.5 + 0.25 * math.cos(a), -0.55, -0.55 + 0.3 * math.sin(a))), 0.19, 0.028, "pelvis", down=0.12)
    fl = []; pts_ = []
    for i, (line, sd, _) in enumerate(locks):
        for k, (a, b) in enumerate(zip(line, line[1:])):
            for j in range(3): pts_.append(a.lerp(b, j / 3)); fl.append((i, (k + j / 3) / (len(line) - 1), sd))
    ft = KDTree(len(pts_))
    for i, q in enumerate(pts_): ft.insert(q, i)
    ft.balance()

    # ---- brass and leather ----
    module("Chest"); STRAP = ct_mat(ct_strap); rounds = []
    def disc_paint(c, d, r, kind):   # raised work on a disc: a rim, a ring of beads, a sun or a triangle of our own
        t = d.orthogonal().normalized(); t = (Z - d * Z.dot(d)); t = t.normalized() if t.length > 0.2 else Y.copy(); s_ = t.cross(d)
        def f(p, n, ao, e):
            q = p - c; u, v = q.dot(s_) / r, q.dot(t) / r; h = math.hypot(u, v); a = math.atan2(u, v); dark = False
            if n.dot(d) > 0.2:
                if 0.80 < h < 0.84 or 0.60 < h < 0.64: dark = True
                elif 0.64 < h < 0.80: dark = abs((a / (2 * math.pi / 14)) % 1 - 0.5) > 0.36
                elif kind == "sun" and h < 0.60: dark = h > 0.30 and abs((a / (2 * math.pi / 8) + 0.5) % 1 - 0.5) > 0.30 * (1.25 - h) or 0.22 < h < 0.27
                elif kind == "tri" and h < 0.60: dark = ln_poly(LN_V(u, v), [(0, 0.50), (0.45, -0.28), (-0.45, -0.28)], 0.055) or h < 0.10
            if dark: return psx_lit(C["goldd"], n, ao, p=p)
            return brass(p, n, ao, e)
        return ct_mat(f)
    def disc(c, d, r, bone, kind, dome=0.045, th=0.030):
        d = d.normalized(); ct_turned(c, c + d, [(-th, r * 0.93), (0.0, r), (0.012, r * 0.99), (0.016, r * 0.86), (0.010, r * 0.82), (0.010 + dome * 0.45, r * 0.55), (0.010 + dome, r * 0.22), (0.026 + dome, r * 0.18), (0.034 + dome, r * 0.05)], disc_paint(c, d, r, kind), bone, 28, Z if abs(d.z) < 0.9 else -Y, sharp=36)
        t = d.orthogonal().normalized(); w = d.cross(t); ct_studs([(c + d * 0.012 + (t * math.cos(q) + w * math.sin(q)) * r * 0.925, d) for q in (2 * math.pi * i / 12 for i in range(12))], BRASS, bone, 0.0095)
    def band(field, pts, width, bone, m=None, up=0.011, thick=0.014, closed=False, n=5):   # a strap laid on the skin along points near it
        line = ct_line([field.on(p) for p in pts], n, closed); line = [field.on(p, up) for p in line]; line = line + line[:1] if closed else line; g = []
        for i, p in enumerate(line):
            a, b = (line[i - 1] if i else line[-2 if closed else 0]), (line[i + 1] if i + 1 < len(line) else line[1 if closed else -1]); nn = field.normal(p); sd = nn.cross((b - a).normalized()).normalized()
            g.append([field.on(p + sd * width * k, up) for k in (-0.5, 0, 0.5)])
        L = len(line) - 1; ct_sheet(lambda u, v: g[int(round(v * L))][int(round(u * 2))], 2, L, m or STRAP, bone, thick, sharp=50, inward=tuple(line[L // 2] - field.normal(line[L // 2]) * 0.2)); return line
    def pad(c, d, r, bone, deep): d = d.normalized(); ct_turned(c, c + d, [(-deep, r * 0.80), (-deep * 0.5, r * 1.0), (-0.030, r * 1.09), (-0.012, r * 1.09), (-0.010, r * 0.9)], STRAP, bone, 24, Z if abs(d.z) < 0.9 else -Y, sharp=40)   # the leather it is riveted to
    def buckle(field, p, along, bone, w=0.085):   # a brass frame on a strap, with its tongue
        n = field.normal(p); q = field.on(p, 0.030); a = (along - n * along.dot(n)).normalized(); b = n.cross(a)
        for o in (-1, 1): ct_tube([q + a * o * 0.034 - b * w / 2, q + a * o * 0.034 + b * w / 2], [0.010, 0.010], BRASS, bone, 5, 1); ct_tube([q + b * o * w / 2 - a * 0.034, q + b * o * w / 2 + a * 0.034], [0.010, 0.010], BRASS, bone, 5, 1)
        ct_tube([q - a * 0.034, q + a * 0.040 + n * 0.006], [0.007, 0.006], BRASS, bone, 5, 1)
    HF_ = Field(); HF_.parts = [p for p in B0.parts if p[2] in ("chest", "upperarm.L", "upperarm.R") or (p[2] == "pelvis" and any(p is q for q in NT.parts))]   # what its harness lies on
    ENAMEL = []   # rings of the seat colour let into the discs
    UP = Field(); UP.parts = [p for p in B0.parts if p[2] in ("chest", "upperarm.L", "upperarm.R")]
    for s, x in (("L", 1), ("R", -1)):
        sh, el = J[f"upperarm01.{s}"], J[f"lowerarm01.{s}"]; ua = f"upperarm.{s}"; only_ = Field(); only_.parts = [p for p in B0.parts if p[2] == ua]
        # the great disc on the shoulder, and the strap that holds it round the arm
        look = _V((0.80 * x, -0.45, 0.42)).normalized(); c = only_.cast(sh.lerp(el, 0.14), look, 0.030, 0.5); r_ = 0.185 if x > 0 else 0.170; pad(c, look, r_, ua, 0.10); disc(c, look, r_, ua, "sun" if x > 0 else "tri", 0.05, 0.030); ENAMEL.append((c, look, r_, ua))
        d = (el - sh).normalized(); a_ = (look - d * look.dot(d)).normalized(); b_ = d.cross(a_)
        for t_, w_ in ((0.30, 0.066), (0.06, 0.058)) if x > 0 else ((0.26, 0.066), (0.04, 0.058)):   # two straps round the arm, one through the armpit
            mid = sh.lerp(el, t_); band(only_, [only_.cast(mid, a_ * math.cos(q) + b_ * math.sin(q), 0, 0.4) for q in (2 * math.pi * i / 10 for i in range(10))], w_, ua, up=0.014, closed=True, n=3)
        buckle(only_, only_.cast(sh.lerp(el, 0.30 if x > 0 else 0.26), _V((0.25 * x, 0.9, 0.35)), 0, 0.4), d.cross(_V((0, 1, 0))), ua)
        # a small one lower on the outside of the arm
        fo = Field(); fo.parts = [p for p in B0.parts if p[2] == f"lowerarm.{s}"]; el, wr = J[f"lowerarm01.{s}"], J[f"wrist.{s}"]
    BK = Field(); BK.parts = list(T.parts)
    look = _V((-0.03, 0.66, 0.75)).normalized(); c = BK.cast(_V((-0.01, 0.10, 1.05)), look, 0.034, 0.7); pad(c, look, 0.185, "chest", 0.09); disc(c, look, 0.185, "chest", "sun", 0.055, 0.03); ENAMEL.append((c, look, 0.185, "chest"))     # between its shoulders, on the bare back
    for x in (1, -1):   # its harness: over each shoulder, and down to the belt
        up_ = [HF_.cast(_V((0, 0.05, 1.05)), _V((x * a, b, z)), 0, 0.7) for a, b, z in ((0.10, 0.60, 0.72), (0.30, 0.40, 0.80), (0.50, 0.12, 0.85), (0.62, -0.25, 0.70))]; band(HF_, up_, 0.066, "chest", up=0.020, n=4)
        dn_ = [HF_.cast(_V((0, y, 0.95)), _V((x * a, 0.25, 1)), 0, 0.7) for a, y in ((0.20, 0.08), (0.29, 0.13), (0.36, 0.19))]; band(HF_, dn_, 0.060, "chest", up=0.020, n=4)
    for x in (1, -1):
        band(HF_, [HF_.cast(_V((0, 0.10, 1.02)), _V((x * a, b, z)), 0, 0.6) for a, b, z in ((0.10, 0.62, 0.70), (0.55, 0.50, 0.50), (0.85, 0.32, 0.15), (0.80, 0.10, -0.25), (0.55, -0.15, -0.70), (0.15, -0.30, -0.95))], 0.056, "chest", up=0.018, n=3)   # its two straps, round under the arms
        hb_ = f"upperleg.{'L' if x > 0 else 'R'}"; lg = Field(); lg.parts = [p for p in B0.parts if p[2] == hb_]; hip, kn = J[f"upperleg01.{hb_[-1]}"], J[f"lowerleg01.{hb_[-1]}"]
        look = _V((0.86 * x, -0.05, 0.50)).normalized(); c = lg.cast(hip.lerp(kn, 0.45), look, 0.012, 0.4); disc(c, look, 0.095, hb_, "tri", 0.028, 0.035)
        dl = (kn - hip).normalized(); al = (look - dl * look.dot(dl)).normalized(); bl = dl.cross(al); band(lg, [lg.cast(hip.lerp(kn, 0.45), al * math.cos(q) + bl * math.sin(q), 0, 0.4) for q in (2 * math.pi * i / 10 for i in range(10))], 0.048, hb_, up=0.010, closed=True, n=3)
    # the belt, and what hangs from it
    waist = Field(); waist.parts = [p for p in T.parts if p[2] == "pelvis"][:2] + [p for p in T.parts if p[2] == "pelvis" and p[0] == "cone"][:0]
    TT = Field(); TT.parts = [p for p in T.parts[:-12]]
    ring = [TT.cast(_V((0, 0.255, 0.82)), _V((math.sin(q), 0.10 * math.cos(q), math.cos(q))), 0, 0.5) for q in (2 * math.pi * i / 18 for i in range(18))]
    belt = band(TT, ring, 0.070, "pelvis", closed=True, n=3, up=0.010, thick=0.018)
    def plaque(top, look, w, h, bone, kind):   # a plate on two links, hanging down
        look = look.normalized(); t = Z.cross(look).normalized(); dn = -Z; c = top + dn * (h / 2 + 0.03)
        def f(p, n, ao, e):
            q = p - c; u, v = q.dot(t) / (w / 2), q.z / (h / 2)
            if n.dot(look) > 0.3 and (0.70 < max(abs(u), abs(v)) < 0.80 or (max(abs(u), abs(v)) < 0.7 and ln_sign(kind, u / 0.62, v / 0.62, 0.11))): return psx_lit(C["goldd"], n, ao, p=p)
            return brass(p, n, ao, e)
        ct_block(c, (w, 0.022, h), ct_mat(f), bone, (t, look, Z), 0.008)
        for a in (-0.3, 0.3): ct_tube([top + t * w * a + Z * 0.004 - look * 0.030, c + t * w * a + Z * h * 0.42], [0.011, 0.011], BRASS, bone, 5, 1)
    for x in (1, -1):
        for q, w, h, kind in ((62, 0.115, 0.15, "flask"), (96, 0.125, 0.18, "sun"), (128, 0.105, 0.14, "flask")):
            a = math.radians(q) * x; d = _V((math.sin(a), 0, math.cos(a))); b = TT.cast(_V((0, 0.225, 0.82)), d, 0.040, 0.5); lk = _V((d.x, -0.25, 0)); plaque(b, lk, w, h, "pelvis", kind)
    # on its breast, under the beard's edge: a square and a round, on a cord
    for x, y, z, kind in ((0.27, -0.42, 0.98, "flask"), (-0.27, -0.42, 0.98, "sun")):
        p = UP.cast(_V((x * 0.7, 0, z)), _V((x * 0.6, y, 0)), 0.052, 0.8); lk = _V((x * 0.9, -0.42, 0.05)).normalized()
        if x > 0: plaque(p + _V((0, 0, 0.13)), lk, 0.145, 0.18, "chest", kind)
        else: disc(p, lk, 0.090, "chest", "tri", 0.02, 0.045)
    # ---- the seat colour: a torn cloth over the loins, a rag on the right arm ----
    module("Accent")
    def loin(u, v):
        w = 2 * u - 1; a = math.radians(w * (76 + 9 * math.sin(v * 15 + 2 * (w > 0)))); y = 0.25 + (0.30 + 0.03 * math.sin(u * 37)) * v
        return NT.cast(_V((0, y, 0.72)), _V((math.sin(a), 0.0, math.cos(a))), 0.064 - 0.022 * v + 0.007 * math.sin(u * 44 + v * 3), 0.5)
    ct_sheet(loin, 26, 8, "accentcloth", "pelvis", 0.011, sharp=60, inward=(0, 0.42, 0.62))
    for c, d, r, bone in ENAMEL:   # enamel let into the brass, between its two rims
        ct_turned(c, c + d, [(0.006, r * 0.815), (0.0205, r * 0.805), (0.0325, r * 0.625), (0.010, r * 0.615)], "accentcloth", bone, 28, Z if abs(d.z) < 0.9 else -Y, caps=(False, False), sharp=50)
    # the cloth its mask is bound on with: across the brow, knotted at either side, the ends hanging before the mane
    brow = [M_.cast(hp(0, 0.045, 0.045), hx * math.sin(a) + hu * math.cos(a), 0, 0.4) for a in (math.radians(-104 + 208 * i / 12) for i in range(13))]; band(M_, brow, 0.075, "head", "accentcloth", up=0.016, thick=0.012, n=2)
    for x, L_ in ((1, 0.40), (-1, 0.33)):
        k0 = M_.cast(hp(0, 0.045, 0.045), hx * x * 0.97 - hu * 0.24, 0.018, 0.4); ct_block(k0, (0.050, 0.060, 0.062), "accentcloth", "head", (hf, hx, hu), 0.016)
        for j in (0, 1): ct_sheet(lambda u, v, j=j, x=x, L_=L_, k0=k0: k0 + hx * x * (0.020 + 0.075 * math.sin(v * 1.9)) + (hx * x * 0.85 + hf * 0.52) * ((u - 0.5) * (0.060 + 0.050 * v) + 0.055 * (j - 0.5) * v * 2) + hf * (0.030 + 0.030 * j + 0.012 * math.sin(v * 8 + 2 * j)) - Z * ((L_ - 0.09 * j) * v + (0.035 * abs(2 * u - 1) if v > 0.99 else 0)), 3, 8, "accentcloth", "head", 0.010, sharp=60, inward=tuple(k0 - hf))
    sh, el = J["upperarm01.R"], J["lowerarm01.R"]; arm = Field(); arm.parts = [p for p in B0.parts if p[2] == "upperarm.R"]; d, s_, f_ = ct_frame(sh, el)
    for t, w, up in ((0.50, 0.095, 0.010), (0.64, 0.080, 0.018)):
        band(arm, [arm.cast(sh.lerp(el, t + 0.03 * math.sin(q)), s_ * math.sin(q) + f_ * math.cos(q), 0, 0.4) for q in (2 * math.pi * i / 10 for i in range(10))], w, "upperarm.R", "accentcloth", up=up, closed=True, n=3)
    k0 = arm.cast(sh.lerp(el, 0.55), _V((-0.5, -0.8, 0.2)), 0.02, 0.4)
    for j in (0, 1):
        ct_sheet(lambda u, v, j=j: arm.on(k0 + _V((-0.03 + 0.07 * j - 0.03 * v * (1 - 2 * j), -0.02, -0.24 * v)) + X * (u - 0.5) * (0.05 + 0.025 * v), 0.02 + 0.03 * v + 0.006 * math.sin(v * 9 + j)), 2, 6, "accentcloth", "upperarm.R", 0.010, sharp=60, inward=tuple(sh.lerp(el, 0.7)))
    module("Body")


FIG_SULTANATE["alchemical-lion"] = alchemical_lion
