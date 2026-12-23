#!/usr/bin/env python3
"""The Dragon of Scenario VI for the web page (web/src/dragon.ts draws it): client/assets/units/dragon.glb.

    <python with bpy 5.1> tools/art/make_dragon.py [out.glb]        FAST=1: small sheets, to check the shape

An original design: a starved siege beast that broke its harness. Ash-grey hide over bare ribs with a furnace showing
through the cracks of its throat and chest, an iron face plate and collar with snapped chains, lances left in its flank,
barbed wire dragged round a leg and the tail, torn wings, and on its back what is left of the iron fighting platform it
carried. In inches as drawn, standing on y = 0 and facing +z, its feet and body inside its 120 mm base. The platform is a
flat iron plate PLATE_TOP above the ground, over the middle of the base: models that climb the beast stand there.

The body is one skin (lofts fused by a voxel remesh, ribs and spine pressed in, then reduced); horns, teeth, claws, wings
and iron are pieces of their own. Everything is painted here in numpy in the project's PSX style (square texels, ink
lines, hard light bands, grime, 15-bit colour; a texel with alpha 0.5 glows). Skinned to a skeleton with two looping
motions, "idle" and "down". The same run always gives the same file.
"""
import io
import json
import math
import os
import struct
import sys
from pathlib import Path

import bpy    # before bmesh, which it provides
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else ROOT / "client/assets/units/dragon.glb"
FAST = bool(os.environ.get("FAST"))
RNG = np.random.default_rng(1916)
PLATE_TOP = 2.9
bpy.ops.wm.read_factory_settings(use_empty=True)


def V(*a): return np.array(a, float)
def unit(v): v = np.asarray(v, float); return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
def smooth(e0, e1, x): t = np.clip((np.asarray(x, float) - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- noise (value noise in 3D, repeatable)
LAT = RNG.random((32, 32, 32))
def noise(P, scale=1.0, octaves=3, seed=0):
    P = np.asarray(P, float) * scale + 17.3 * seed + 100
    out, amp, tot = 0.0, 1.0, 0.0
    for _ in range(octaves):
        i = np.floor(P).astype(int); f = P - i; f = f * f * (3 - 2 * f)
        v = 0
        for dx in (0, 1):
            for dy in (0, 1):
                for dz in (0, 1):
                    w = (f[..., 0] if dx else 1 - f[..., 0]) * (f[..., 1] if dy else 1 - f[..., 1]) * (f[..., 2] if dz else 1 - f[..., 2])
                    v = v + w * LAT[(i[..., 0] + dx) % 32, (i[..., 1] + dy) % 32, (i[..., 2] + dz) % 32]
        out = out + v * amp; tot += amp; amp *= 0.5; P = P * 2.03 + 5.1
    return out / tot


# ---------------------------------------------------------------- curves
class Curve:
    """A Catmull-Rom curve through control points (x, y, z, half width, half height); p counts control points."""
    def __init__(self, pts, per=14):
        self.c = np.array([list(q) + [q[3]] * (5 - len(q)) for q in pts], float)
        self.n = len(self.c)
        self.p = np.linspace(0, self.n - 1, (self.n - 1) * per + 1)
        self.q = self.at(self.p)
        t = np.gradient(self.q[:, :3], axis=0); self.t = unit(t)

    def at(self, p):
        p = np.atleast_1d(np.asarray(p, float)); i = np.clip(np.floor(p).astype(int), 0, self.n - 2); f = (p - i)[:, None]
        g = lambda k: self.c[np.clip(i + k, 0, self.n - 1)]
        a, b, c, d = g(-1), g(0), g(1), g(2)
        out = 0.5 * ((2 * b) + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f ** 2 + (3 * b - a - 3 * c + d) * f ** 3)
        out[:, 3:] = np.maximum(b[:, 3:] * (1 - f) + c[:, 3:] * f, 0.004)
        return out


UP = V(0, 0, 1)
def frames(T, up=UP):
    side = np.cross(T, up); bad = np.linalg.norm(side, axis=1) < 0.15
    side[bad] = np.cross(T[bad], V(0, 1, 0)); side = unit(side)
    for i in range(1, len(side)):
        if side[i] @ side[i - 1] < 0: side[i] = -side[i]
    return side, unit(np.cross(side, T))


def loft(C, T, w, h, seg=12, up=UP, tip=True):
    """A tube round centres C with half widths w and heights h, closed at both ends. Returns vertices, faces."""
    s, u = frames(np.asarray(T, float), up); a = np.arange(seg) / seg * 2 * math.pi
    ring = C[:, None] + s[:, None] * (np.cos(a)[None, :, None] * w[:, None, None]) + u[:, None] * (np.sin(a)[None, :, None] * h[:, None, None])
    n = len(C); v = np.concatenate([ring.reshape(-1, 3), [C[0], C[-1]]]); f = []
    for i in range(n - 1):
        for k in range(seg):
            k2 = (k + 1) % seg; f += [(i * seg + k, i * seg + k2, (i + 1) * seg + k2, (i + 1) * seg + k)]
    for k in range(seg):
        k2 = (k + 1) % seg; f += [(n * seg, k2, k), (n * seg + 1, (n - 1) * seg + k, (n - 1) * seg + k2)]
    return v, f


def tube(curve, seg=12, up=UP): return loft(curve.q[:, :3], curve.t, curve.q[:, 3], curve.q[:, 4], seg, up)


def cone(a, b, r, seg=7, bend=None, flat=1.0, rings=5, up=UP, power=0.85):
    """A horn, claw, tooth or spine from a to its point b, bowed by bend."""
    a, b = np.asarray(a, float), np.asarray(b, float); t = np.linspace(0, 1, rings + 1)
    c = a + (b - a) * t[:, None] + (0 if bend is None else np.asarray(bend) * (np.sin(t * math.pi))[:, None])
    rr = np.maximum(r * (1 - t) ** power, 0.002)
    return loft(c, unit(np.gradient(c, axis=0)), rr, rr * flat, seg, up)


SPINE = Curve([(0.10, -1.72, 4.02, .26, .29), (0.09, -1.40, 3.80, .26, .31), (0.04, -1.00, 3.27, .29, .36), (0, -0.70, 2.68, .40, .50),
               (0, -0.15, 2.06, .74, .84), (0, 0.55, 2.00, .66, .74), (0, 1.05, 1.92, .47, .54), (0, 1.45, 1.80, .55, .56),
               (0.05, 1.90, 1.45, .35, .38), (0.45, 2.22, 0.95, .26, .28), (1.15, 2.15, 0.50, .20, .21), (1.82, 1.62, 0.30, .155, .16),
               (2.18, 0.90, 0.22, .115, .12), (2.22, 0.12, 0.24, .08, .085), (1.98, -0.52, 0.40, .04, .045)])
SPINE_BONES = [("head", 0, 0.35), ("neck3", 0.35, 1.2), ("neck2", 1.2, 2.2), ("neck1", 2.2, 3.4), ("chest", 3.4, 5.4), ("pelvis", 5.4, 8.0),
               ("tail1", 8.0, 9.2), ("tail2", 9.2, 10.3), ("tail3", 10.3, 11.4), ("tail4", 11.4, 12.5), ("tail5", 12.5, 14)]
CURVES = [("spine", SPINE, SPINE_BONES)]
LEGS, ARMS = {}, {}
for s, n in ((-1, "R"), (1, "L")):
    fwd = 0.16 if s > 0 else -0.10   # one forefoot ahead of the other
    fore = Curve([(.50 * s, -.15, 2.15, .40, .42), (.92 * s, .10, 1.56, .30, .31), (1.10 * s, .20, 1.18, .19, .20), (1.13 * s, -.16 - fwd * .5, .76, .155, .16),
                  (1.10 * s, -.46 - fwd, .40, .12, .13), (1.10 * s, -.58 - fwd, .15, .16, .13)])
    hind = Curve([(.40 * s, 1.40, 1.75, .46, .50), (.82 * s, 1.02, 1.46, .40, .42), (1.08 * s, .76, 1.10, .25, .27), (1.09 * s, 1.18, .74, .16, .17),
                  (1.04 * s, 1.58, .48, .115, .125), (1.06 * s, 1.40, .15, .15, .13)])
    arm = Curve([(.36 * s, .20, 2.42, .24, .26), (.78 * s, .52, 2.98, .165, .18), (1.34 * s, .92, 3.55, .12, .125), (1.50 * s, .42, 4.18, .095, .10), (1.52 * s, -.12, 4.74, .085, .085)])
    LEGS[n] = (fore, hind); ARMS[n] = arm
    CURVES += [(f"fore{n}", fore, [(f"uparm{n}", 0, 2), (f"forearm{n}", 2, 4.4), (f"paw{n}", 4.4, 5)]),
               (f"hind{n}", hind, [(f"thigh{n}", 0, 2), (f"shin{n}", 2, 4), (f"foot{n}", 4, 5)]),
               (f"arm{n}", arm, [(f"wingarm{n}", 0, 2), (f"wingfore{n}", 2, 4)])]

J = {"root": V(0, 0, 0)}   # joints
PARENT = {"root": None, "pelvis": "root", "chest": "pelvis", "ribs": "chest", "neck1": "chest", "neck2": "neck1", "neck3": "neck2", "head": "neck3", "jaw": "head",
          "tail1": "pelvis", "tail2": "tail1", "tail3": "tail2", "tail4": "tail3", "tail5": "tail4"}
for b, p in dict(pelvis=7, chest=5.2, ribs=4.4, neck1=3.2, neck2=2, neck3=1, head=0.15, tail1=8, tail2=9, tail3=10, tail4=11.2, tail5=12.4).items(): J[b] = SPINE.at(p)[0, :3]
for n in "RL":
    fore, hind = LEGS[n]; arm = ARMS[n]
    for b, c, p, par in (("uparm", fore, 0, "chest"), ("forearm", fore, 2, "uparm"), ("paw", fore, 4.4, "forearm"), ("thigh", hind, 0.2, "pelvis"), ("shin", hind, 2, "thigh"),
                         ("foot", hind, 4, "shin"), ("wingarm", arm, 0, "chest"), ("wingfore", arm, 2, "wingarm"), ("hand", arm, 4, "wingfore"), ("web", arm, 4, "hand")):
        J[b + n] = c.at(p)[0, :3]; PARENT[b + n] = par + (n if par not in ("chest", "pelvis") else "")
BONES = list(PARENT); BI = {b: i for i, b in enumerate(BONES)}

QC = np.concatenate([c.q for _, c, _ in CURVES]); QT = np.concatenate([c.t for _, c, _ in CURVES])
QP = np.concatenate([c.p for _, c, _ in CURVES]); QI = np.concatenate([np.full(len(c.p), i) for i, (_, c, _) in enumerate(CURVES)])


def nearest(P):
    """For each point the curve sample it belongs to (by distance against the limb's own thickness)."""
    out = np.empty(len(P), int)
    for k in range(0, len(P), 4000):
        d = np.linalg.norm(P[k:k + 4000, None] - QC[None, :, :3], axis=2) / (np.maximum(QC[:, 3], QC[:, 4]) + 0.05)[None]
        out[k:k + 4000] = d.argmin(1)
    return out


def curve_weights(P, near):
    W = np.zeros((len(P), len(BONES)))
    for ci, (_, _, bones) in enumerate(CURVES):
        m = QI[near] == ci; p = QP[near][m]; w = np.zeros((m.sum(), len(BONES)))
        for name, a, b in bones:
            lo = 1.0 if a == 0 else smooth(a - .45, a + .45, p); hi = 1.0 if (name, a, b) == bones[-1] else 1 - smooth(b - .45, b + .45, p)
            w[:, BI[name]] = np.maximum(w[:, BI[name]], lo * hi)
        W[m] = w / np.maximum(w.sum(1, keepdims=True), 1e-6)
    return W


# ---------------------------------------------------------------- the skin: fused lofts
def to_object(name, v, f):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(map(float, q)) for q in v], [], [tuple(map(int, q)) for q in f]); me.update()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    return o


def modify(o, kind, **kw):
    m = o.modifiers.new("m", kind)
    for k, v in kw.items(): setattr(m, k, v)
    bpy.ops.object.modifier_apply(modifier="m")


def arrays(o):
    me = o.data; me.calc_loop_triangles()
    v = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", v)
    t = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get("vertices", t)
    return v.reshape(-1, 3).astype(float), t.reshape(-1, 3)


def vertex_normals(v, t):
    fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); n = np.zeros_like(v)
    for k in range(3): np.add.at(n, t[:, k], fn)
    return unit(n)


def toes(ankle, ends, r):
    out = []
    for e in ends:
        a, b = np.asarray(ankle, float), np.asarray(e, float); mid = (a + b) / 2 + V(0, 0, .09)
        out.append(Curve([(*a, r), (*mid, r * 1.0), (*b, r * .72)], per=6))
    return out


pieces, CLAWS = [], []
for name, c, _ in CURVES: pieces.append(tube(c, 24 if name == "spine" else 18))
for n, s in (("R", -1), ("L", 1)):
    for c, bone, back in ((LEGS[n][0], f"paw{n}", 1), (LEGS[n][1], f"foot{n}", 1)):
        a = c.at(5)[0, :3]
        ends = [a + V(-.26 * s, -.42, -.075), a + V(.02 * s, -.52, -.075), a + V(.30 * s, -.38, -.075), a + V(.10 * s, .28, -.08)]
        for e, tc in zip(ends, toes(a, ends, .105)):
            pieces.append(tube(tc, 10)); d = unit(e - a); d[2] = 0; d = unit(d)
            CLAWS.append((e + d * -.02 + V(0, 0, .025), e + d * .20 + V(0, 0, -.068), .055, V(0, 0, .05), bone))
vs, fs, off = [], [], 0
for v, f in pieces: vs.append(v); fs += [tuple(i + off for i in q) for q in f]; off += len(v)
body = to_object("skin", np.concatenate(vs), fs)
modify(body, 'REMESH', mode='VOXEL', voxel_size=0.05 if FAST else 0.032)
modify(body, 'SMOOTH', factor=0.5, iterations=5)
v, t = arrays(body); n_ = vertex_normals(v, t); near = nearest(v)
on_spine = QI[near] == 0; p = QP[near]; rad = unit(v - QC[near, :3])
side, top = frames(QT.copy()); top = np.where((QI == 0)[:, None], top, UP)
upness = (rad * top[near]).sum(1); upness = np.where(on_spine, upness, n_[:, 2] * .3)
# ribs pressed out of the flanks, a sunken waist, the knuckles of the spine, cords down the neck and muscles on the limbs
flank = np.where(on_spine, smooth(3.3, 3.9, p) * (1 - smooth(5.6, 6.4, p)) * smooth(-.75, -.35, upness) * (1 - smooth(.45, .8, upness)), 0)
ribs = np.sin((v[:, 1] * 1.0 + v[:, 2] * .35) * 2 * math.pi / .235)
d = flank * (.042 * np.sign(ribs) * np.abs(ribs) ** .6 - .02)
ridge = np.where(on_spine, smooth(.88, .99, upness), 0)
d += ridge * .05 * (.5 + .5 * np.cos(p * 2 * math.pi * 3))
cord = np.where(on_spine, (1 - smooth(2.9, 3.6, p)) * np.exp(-((upness - .1) / .22) ** 2), 0)
d += cord * .035 - np.where(on_spine, (1 - smooth(2.9, 3.5, p)) * np.exp(-((upness + .35) / .2) ** 2), 0) * .03
limb = (~on_spine) & (p < 3.2)
d += np.where(limb, .03 * (noise(v, 3.4, 2, 3) - .5) * 2, 0) + .012 * (noise(v, 7, 2, 4) - .5) * 2
v = v + n_ * d[:, None]
body.data.vertices.foreach_set("co", v.astype(np.float32).ravel()); body.data.update()
modify(body, 'SMOOTH', factor=0.35, iterations=1)
_, t = arrays(body)
modify(body, 'DECIMATE', ratio=(6000 if FAST else 15000) / len(t))
bv, bt = arrays(body); bv[:, 2] = np.maximum(bv[:, 2], 0.0)
bn = vertex_normals(bv, bt); bnear = nearest(bv); BW = curve_weights(bv, bnear)
# weights run together where limbs join the trunk
nb = [set() for _ in bv]
for a, b, c in bt: nb[a] |= {b, c}; nb[b] |= {a, c}; nb[c] |= {a, b}
for _ in range(6 if FAST else 14): BW = np.array([BW[i] * .4 + BW[list(q)].mean(0) * .6 if q else BW[i] for i, q in enumerate(nb)])
bp, bs = QP[bnear], QI[bnear] == 0
bup = np.where(bs, (unit(bv - QC[bnear, :3]) * top[bnear]).sum(1), -9)
breath = np.where(bs, smooth(3.4, 4.2, bp) * (1 - smooth(5.6, 6.6, bp)) * (1 - smooth(.5, .85, bup)), 0) * .9
BW[:, BI["ribs"]] += BW[:, BI["chest"]] * breath; BW[:, BI["chest"]] *= 1 - breath
BODY_TREE = KDTree(len(bv))
for i, q in enumerate(bv): BODY_TREE.insert(q, i)
BODY_TREE.balance()
SKIN = BVHTree.FromPolygons([tuple(q) for q in bv], [tuple(map(int, q)) for q in bt])
def like_body(P): return np.array([BW[BODY_TREE.find(q)[1]] for q in P])
def rigid(P, bone): w = np.zeros((len(P), len(BONES))); w[:, BI[bone]] = 1; return w
def on_skin(o_, d_, lift=0.0):   # where a ray meets the hide
    h = SKIN.ray_cast(Vector(o_), Vector(unit(d_)))
    return None if h[0] is None else (np.array(h[0]) + np.array(h[1]) * lift, np.array(h[1]))


# ---------------------------------------------------------------- parts
PARTS = []   # dict(v, t, w, mat, sheet, crease)
def triangles(f):
    out = []
    for q in f:
        for k in range(1, len(q) - 1): out.append((q[0], q[k], q[k + 1]))
    return np.array(out, int)
def part(vf, mat, sheet, w, crease=50.0):
    v, f = vf; v = np.asarray(v, float); t = triangles(f)
    if isinstance(w, str): w = rigid(v, w)
    elif w is None: w = like_body(v)
    elif w.ndim == 1: w = np.repeat(w[None], len(v), 0)
    PARTS.append(dict(v=v, t=t, w=w, mat=mat, sheet=sheet, crease=crease))


def at_body(q): return BW[BODY_TREE.find(q)[1]]
def ico(c, r, scale=(1, 1, 1), seg=8, rings=5):
    a = np.linspace(-1, 1, rings + 2)[:, None] * math.pi / 2; z = np.sin(a[:, 0]); rr = np.maximum(np.cos(a[:, 0]), .02)
    C = np.asarray(c, float) + np.stack([0 * z, 0 * z, z * r * scale[2]], 1)
    return loft(C, np.repeat(UP[None], len(z), 0), rr * r * scale[0], rr * r * scale[1], seg, V(0, 1, 0))
def box(c, size, axes=np.eye(3)):
    s = np.array([(x, y, z) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)], float) * np.asarray(size) / 2
    return np.asarray(c) + s @ axes, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
def wire(P, r, seg=5):
    P = np.asarray(P, float); T = unit(np.gradient(P, axis=0)); rr = np.full(len(P), r); return loft(P, T, rr, rr, seg)


half = bv[bt].mean(1)   # the skin goes on two sheets: the front (neck, chest, forelegs) and the rest
front = np.isin(QI[nearest(half)], [i for i, (n, _, _) in enumerate(CURVES) if n.startswith("fore")]) | ((QI[nearest(half)] == 0) & (QP[nearest(half)] < 4.6))
for sheet, m in (("Front", front), ("Rear", ~front)):
    ids, inv = np.unique(bt[m], return_inverse=True)
    PARTS.append(dict(v=bv[ids], t=inv.reshape(-1, 3), w=BW[ids], mat="hide", sheet=sheet, crease=180, n=bn[ids]))

# the head, in its own frame
HO = SPINE.at(0)[0, :3]; HF = unit(V(.10, -.80, -.58)); HR = unit(np.cross(HF, UP)); HU = np.cross(HR, HF)
def H(t, r, u): return HO + HF * t + HR * r + HU * u
def skull(sections, seg=22, rings=26, jaw=False):
    k = np.array(sections, float); t = np.linspace(k[0, 0], k[-1, 0], rings)
    w, hi, lo, sq = [np.interp(t, k[:, 0], k[:, i]) for i in (1, 2, 3, 4)]
    for a in (w, hi, lo): a[1:-1] = (a[:-2] + 2 * a[1:-1] + a[2:]) / 4
    a = np.arange(seg) / seg * 2 * math.pi; v, f = [], []
    for i in range(rings):
        c, s = np.cos(a), np.sin(a); e = 2 / sq[i]; x = np.sign(c) * np.abs(c) ** e * w[i]; y = np.sign(s) * np.abs(s) ** e
        y = np.where(y > 0, y * hi[i], -y * lo[i]); v += [(t[i], x[j], y[j]) for j in range(seg)]
    v = np.array(v)
    for i in range(rings - 1):
        for j in range(seg): j2 = (j + 1) % seg; f.append((i * seg + j, i * seg + j2, (i + 1) * seg + j2, (i + 1) * seg + j))
    v = np.concatenate([v, [(t[0], 0, 0), (t[-1] + .015, 0, (hi[-1] + lo[-1]) / 2)]])
    for j in range(seg): j2 = (j + 1) % seg; f += [(rings * seg, j2, j), (rings * seg + 1, (rings - 1) * seg + j, (rings - 1) * seg + j2)]
    return v, f
def bump(v, c, r, d):   # press the head's surface out (or in) round a point
    c = np.asarray(c, float); w = np.exp(-(((v - c) / np.asarray(r)) ** 2).sum(1)); g = v - V(0, 0, 0); g = np.stack([0 * v[:, 0], v[:, 1], v[:, 2]], 1); v += unit(g) * (w * d)[:, None]
hv, hf = skull([(-.12, .24, .25, -.24, 2.2), (.08, .30, .27, -.17, 2.4), (.24, .31, .27, -.10, 2.5), (.38, .24, .20, -.07, 2.5), (.60, .165, .135, -.055, 2.6), (.80, .15, .125, -.06, 2.6), (.94, .13, .10, -.08, 2.4), (1.02, .06, .04, -.05, 2)])
for s in (-1, 1):
    bump(hv, (.27, .27 * s, .17), (.13, .09, .06), .07)      # brow
    bump(hv, (.36, .23 * s, .07), (.09, .09, .055), -.075)   # eye socket
    bump(hv, (.22, .30 * s, -.03), (.18, .1, .05), .055)     # cheekbone
    bump(hv, (.58, .17 * s, .02), (.16, .08, .05), -.03)     # hollow cheek
    bump(hv, (.88, .10 * s, .10), (.06, .05, .05), .035)     # nostril rim
HEADV = hv.copy()
part((H(hv[:, 0:1], hv[:, 1:2], hv[:, 2:3]) if False else HO + hv[:, 0:1] * HF + hv[:, 1:2] * HR + hv[:, 2:3] * HU, hf), "head", "Front", "head", 65)
OPEN = math.radians(24); JC, JS = math.cos(OPEN), math.sin(OPEN)
def Jw(q):   # the open jaw, turned down about its hinge
    q = np.atleast_2d(np.asarray(q, float)); x, z = q[:, 0] - .08, q[:, 2] + .13
    return HO + (.08 + x * JC + z * JS)[:, None] * HF + q[:, 1:2] * HR + (-.13 - x * JS + z * JC)[:, None] * HU
jv, jf = skull([(-.02, .20, -.06, -.26, 2.2), (.12, .245, -.08, -.27, 2.4), (.35, .19, -.10, -.235, 2.5), (.65, .125, -.10, -.20, 2.6), (.84, .11, -.095, -.215, 2.4), (.93, .05, -.12, -.17, 2)], 18, 20)
part((Jw(jv), jf), "jaw", "Front", "jaw", 65)
J["jaw"] = Jw((.08, 0, -.13))[0]
part((Jw(np.array([(.2 + i * .085, 0, -.075 + .03 * math.sin(i * .7)) for i in range(8)])), []) if False else loft(Jw([(.12 + i * .085, 0, -.075 + .035 * math.sin(i * .75)) for i in range(9)]), np.repeat(unit(Jw((1, 0, 0)) - Jw((0, 0, 0))), 9, 0), np.array([.08, .085, .085, .08, .075, .065, .05, .035, .01]), np.array([.03] * 8 + [.008]), 8, HU), "gum", "Bone", "jaw", 70)
for s in (-1, 1):
    part(ico(H(.365, .205 * s, .075), .045), "eye", "Bone", "head", 180)
    for i in range(10):   # upper teeth: fangs at the front and one behind
        t = .34 + i * .066; w = np.interp(t, [.34, .6, .8, .94, 1.0], [.225, .15, .135, .11, .05]); L = (.10, .12, .10, .15, .10, .09, .11, .10, .20, .13)[i]
        part(cone(H(t, w * s, -.03), H(t + .015, w * s * .97, -.06 - L), .026 if L < .14 else .034, 6, HF * -.015, rings=4, power=.7), "tooth", "Bone", "head")
    for i in range(9):
        t = .32 + i * .066; w = np.interp(t, [.3, .6, .8, .92], [.18, .11, .10, .06]); L = (.08, .10, .08, .10, .08, .09, .10, .17, .10)[i]
        part(cone(Jw((t, w * s, -.12))[0], Jw((t, w * s * 1.02, -.09 + L))[0], .024 if L < .14 else .032, 6, rings=4, power=.7), "tooth", "Bone", "jaw")
    # horns: one swept back whole, the other snapped and capped with iron
    P = [H(.10, .17 * s, .18), H(-.12, .32 * s, .34), H(-.42, .44 * s, .44), H(-.74, .46 * s, .62), H(-.96, .40 * s, .92), H(-1.02, .34 * s, 1.20)]
    R = [.105, .10, .085, .066, .042, .006]
    if s < 0: P, R = P[:3], R[:3]
    hc = Curve([(*q, r) for q, r in zip(P, R)], per=9); q = hc.q; ring = 1 + .10 * np.abs(np.sin(hc.p * math.pi * 3.5))
    part(loft(q[:, :3], hc.t, q[:, 3] * ring, q[:, 4] * ring, 10), "horn", "Bone", "head", 60)
    if s < 0:
        e, d = P[2], hc.t[-1]; part(loft(np.array([e - d * .10, e - d * .09, e + d * .03, e + d * .05]), np.repeat(d[None], 4, 0), np.array([.10, .108, .10, .05]), np.array([.10, .108, .10, .05]), 10), "iron", "Iron", "head", 40)
    for t0, r0, u0, d_, L, r in ((.05, .28, .02, (-.5, .8, .05), .42, .055), (.0, .22, -.14, (-.6, .7, -.45), .30, .045), (.24, .29, .19, (-.7, .5, .55), .26, .042)):
        a = H(t0, r0 * s, u0); d = unit(HF * d_[0] + HR * d_[1] * s + HU * d_[2]); part(cone(a - d * .04, a + d * L, r, 7, HU * .05), "horn", "Bone", "head", 60)
    a = Jw((.82, .05 * s, -.20))[0]; part(cone(a, a - HU * .20 - HF * .10, .035, 6), "horn", "Bone", "jaw")
    a = Jw((.5, .10 * s, -.21))[0]; part(cone(a, a - HU * .14 - HF * .10 + HR * .06 * s, .03, 6), "horn", "Bone", "jaw")
# the iron face plate, riveted over brow and snout
g = []; tt = np.linspace(.12, .92, 15); aa = np.radians(np.linspace(-62, 62, 13))
order = np.arange(26 * 22).reshape(26, 22); ts = HEADV[order[:, 0], 0]
def over_head(t, a, lift):   # a point over the skull at t along it, a from its crown
    x = np.interp(t, ts, HEADV[order[:, 0], 1]); z = np.interp(t, ts, HEADV[order[:, 5], 2]) * .98; e = 2 / 2.5
    return HO + HF * t + HR * (np.sign(np.sin(a)) * abs(np.sin(a)) ** e * (x + lift)) + HU * (abs(np.cos(a)) ** e * (z + lift))
def plate(lift): return np.array([over_head(t, a * (1 - .25 * smooth(.3, .5, t)) * (.62 if .29 < t < .44 else 1), lift + (.03 if abs(a) < .05 else 0)) for t in tt for a in aa])
n = len(aa); vv = np.concatenate([plate(.055), plate(.02)]); m = len(tt) * n; ff = []
for i in range(len(tt) - 1):
    for j in range(n - 1): k = i * n + j; ff += [(k, k + n, k + n + 1, k + 1), (m + k, m + k + 1, m + k + n + 1, m + k + n)]
rim = [i * n for i in range(len(tt))] + [(len(tt) - 1) * n + j for j in range(1, n)] + [i * n + n - 1 for i in range(len(tt) - 2, -1, -1)] + list(range(n - 2, 0, -1))
for a, b in zip(rim, rim[1:] + rim[:1]): ff.append((a, m + a, m + b, b))
part((vv, ff), "iron", "Iron", "head", 38)
for i in (0, 2, 7, 10, 14):
    for a in (-1, 1): c = over_head(tt[i], aa[-2] * a * (1 - .25 * smooth(.3, .5, tt[i])), .06); part(ico(c, .02, seg=6, rings=2), "rivet", "Iron", "head", 180)
part(cone(H(.16, 0, .30), H(.02, 0, .74), .05, 6, HF * .06), "iron", "Iron", "head", 40)

for a, b, r, bend, bone in CLAWS: part(cone(a, b, r, 7, bend, rings=5), "horn", "Bone", bone, 60)
# spines down the neck, the rump and the tail (none where the platform sits), and a blade on the tail's tip
for q in np.concatenate([np.arange(.5, 3.3, .32), np.arange(6.5, 13.6, .33)]):
    c = SPINE.at(q)[0]; i = np.argmin(np.abs(SPINE.p - q)); hit = on_skin(c[:3], top[i])
    if hit is None: continue
    L = np.interp(q, [.5, 1.5, 3.2, 6.5, 8, 11, 13.6], [.30, .44, .34, .26, .34, .22, .10]) * (.85 + .3 * RNG.random()); back = QT[i]
    part(cone(hit[0] - hit[1] * .05, hit[0] + top[i] * L + back * L * .75, L * .30, 7, top[i] * L * .10 - back * L * .12, flat=1, rings=4, up=side[i]), "horn", "Bone", at_body(hit[0]), 60)
tip = SPINE.q[-1, :3]; td = SPINE.t[-1]; ts_, tu_ = frames(td[None]); blade = np.array([tip - td * .10, tip + td * .06, tip + td * .16, tip + td * .52])
part(loft(blade, np.repeat(td[None], 4, 0), np.array([.03, .15, .12, .004]), np.array([.03, .035, .03, .004]), 8), "horn", "Bone", "tail5", 40)

# ---- wings: finger bones and torn sheets between them
def bez(a, b, c, n=16): t = np.linspace(0, 1, n)[:, None]; return (1 - t) ** 2 * np.asarray(a) + 2 * t * (1 - t) * np.asarray(b) + t * t * np.asarray(c)
for nme, s in (("R", -1), ("L", 1)):
    arm = ARMS[nme]; wrist = arm.at(4)[0, :3]; X = V(s, 1, 1)
    tips = [(V(2.50, .72, 4.72), V(2.15, .02, 5.12)), (V(2.62, 1.55, 3.72), V(2.20, .52, 4.72)), (V(2.28, 2.12, 2.82), V(1.95, .95, 4.25)), (V(1.55, 2.28, 2.12), V(1.62, 1.20, 3.60))]
    if s < 0: tips[1] = (V(2.45, 1.30, 3.95), tips[1][1])   # a finger broken short
    bones = [bez(wrist, b * X, a * X) for a, b in tips]
    for k, q in enumerate(bones):
        r = np.linspace(.055, .014, len(q)) * (1 + .5 * np.exp(-((np.linspace(0, 1, len(q)) - .42) / .05) ** 2)); T = unit(np.gradient(q, axis=0))
        part(loft(q, T, r, r, 7), "fingerbone", "Wings", f"hand{nme}" if k < 2 else f"web{nme}", 70)
        part(cone(q[-1] - T[-1] * .02, q[-1] + T[-1] * .16, .026, 6), "horn", "Bone", f"hand{nme}" if k < 2 else f"web{nme}")
    part(cone(wrist, wrist + V(.10 * s, -.42, .26), .06, 7, V(0, 0, .08)), "horn", "Bone", f"wingfore{nme}")
    body_edge = np.concatenate([arm.at(np.linspace(4, .4, 12))[:, :3], [V(.42 * s, .85, 2.42), V(.36 * s, 1.15, 2.32), V(.30 * s, 1.42, 2.22)]])
    body_edge = np.array([body_edge[int(i)] * (1 - i % 1) + body_edge[min(int(i) + 1, 14)] * (i % 1) for i in np.linspace(0, 14, 16)])
    bw = np.array([curve_weights(q[None], nearest(q[None]))[0] if i < 11 else at_body(q) for i, q in enumerate(body_edge)])
    rows = bones + [body_edge]; rw = [rigid(q, f"hand{nme}" if k < 2 else f"web{nme}") for k, q in enumerate(bones)] + [bw]
    for k in range(4):
        A, B, wa, wb = rows[k], rows[k + 1], rw[k], rw[k + 1]; nu, nv = 27, 15; u = np.linspace(0, 1, nu); w_ = np.linspace(0, 1, nv)
        I = lambda q, x: np.stack([np.interp(x, np.linspace(0, 1, len(q)), q[:, c]) for c in range(q.shape[1])], 1)
        deep = .30 if k < 3 else .20; P, Wt, live = np.empty((nu, nv, 3)), np.empty((nu, nv, len(BONES))), np.ones((nu, nv), bool)
        rag = noise(np.stack([w_ * 9, 0 * w_ + k * 3.7, 0 * w_ + s], 1), 1, 2, 11) - .35
        for j, c in enumerate(w_):
            end = 1 - deep * math.sin(math.pi * c) ** .8 - max(0, rag[j]) * .35 * math.sin(math.pi * c) ** .5
            x = u * end; a, b = I(A, x), I(B, x); P[:, j] = a * (1 - c) + b * c; Wt[:, j] = I(wa, x) * (1 - c) + I(wb, x) * c
        N = np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1)); N = unit(N); N *= np.sign((N @ V(-s, .6, .2)).mean() or 1)
        P += N * (.16 * np.sin(w_ * math.pi)[None] * smooth(.05, .8, u)[:, None] + .02 * (noise(P, 5, 2, 21) - .5))[..., None]
        hole = noise(P, 2.1, 2, 31 + k) + .22 * smooth(.35, 1, u)[:, None]; hole = np.where((w_ < .08)[None] | (w_ > .92)[None] | (u < .3)[:, None], 0, hole); live = hole < .79
        idx = np.arange(nu * nv).reshape(nu, nv); f1 = []
        for i in range(nu - 1):
            for j in range(nv - 1):
                c = [idx[i, j], idx[i + 1, j], idx[i + 1, j + 1], idx[i, j + 1]]; on = [live.flat[q] for q in c]
                if all(on): f1.append(tuple(c))
                elif sum(on) == 3: f1.append(tuple(q for q, o in zip(c, on) if o))
        used = np.unique(np.concatenate([np.array(q) for q in f1])); mp = -np.ones(nu * nv, int); mp[used] = np.arange(len(used))
        Pv, Nv, Wv = P.reshape(-1, 3)[used], N.reshape(-1, 3)[used], Wt.reshape(nu * nv, -1)[used]; f1 = [tuple(mp[list(q)]) for q in f1]
        flip = np.cross(Pv[f1[0][1]] - Pv[f1[0][0]], Pv[f1[0][2]] - Pv[f1[0][0]]) @ Nv[f1[0][0]] < 0
        for sg in (1, -1):
            part((Pv + Nv * .007 * sg, [q[::-1] if flip == (sg > 0) else q for q in f1]), "web", "Wings", Wv, 180)
            uv = np.stack([np.repeat(u, nv), np.tile(w_, nu)], 1)[used]; PARTS[-1]["uv"] = uv

# ---- the ruined fighting platform, its straps, and what else was left in the beast
def slab(poly, z0, z1): n = len(poly); v = [(*q, z0) for q in poly] + [(*q, z1) for q in poly]; return np.array(v), [tuple(range(n))[::-1], tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
px, y0, y1 = .43, -.32, .92
part(slab([(-px, y0 + .12), (-px + .12, y0), (px - .12, y0), (px, y0 + .12), (px, y1 - .30), (px - .16, y1 - .22), (px - .10, y1 - .05), (.05, y1), (-px + .12, y1), (-px, y1 - .12)], PLATE_TOP - .05, PLATE_TOP), "iron", "Iron", "chest", 35)
for y in (y0 + .16, y1 - .22):   # bearers under it, down to the hide
    part(box((0, y, PLATE_TOP - .12), (px * 1.7, .12, .15)), "wood", "Iron", "chest", 35)
for x, y, h in ((-px + .04, y0 + .14, .46), (px - .04, y0 + .14, .20), (-px + .04, y1 - .14, .30), (-px + .04, .30, .38)):
    part(loft(np.array([(x, y, PLATE_TOP - .03), (x, y, PLATE_TOP + h * .7), (x - .03, y + .02, PLATE_TOP + h)]), np.repeat(UP[None], 3, 0), np.array([.026, .024, .010]), np.array([.026, .024, .010]), 6, V(0, 1, 0)), "iron", "Iron", "chest", 50)
part(wire([(-px + .04, y0 + .14, PLATE_TOP + .30), (-px + .035, .0, PLATE_TOP + .29), (-px + .04, .30, PLATE_TOP + .28), (-px + .02, .52, PLATE_TOP + .20), (-px - .06, .66, PLATE_TOP + .10)], .018, 5), "iron", "Iron", "chest", 60)
for x in (-1, 1):
    for y in (y0 + .16, .30, y1 - .30): part(ico((x * (px - .07), y, PLATE_TOP), .026, (1, 1, .6), 6, 2), "rivet", "Iron", "chest", 180)
def band(y, w, th=.03, n=40):   # a strap round the trunk, laid on the hide
    a = np.linspace(0, 2 * math.pi, n, endpoint=False); c = V(0, y, 1.95); inn, outw = [], []
    for sgn in (-1, 1):
        for q in a:
            d_ = V(math.cos(q), 0, math.sin(q)); best = None
            h_ = SKIN.ray_cast(Vector(c + d_ * 2.2 + V(0, sgn * w / 2, 0)), Vector(-d_))
            P_ = np.array(h_[0]) if h_[0] is not None else c + d_ * .7
            R_ = min(np.linalg.norm((P_ - c)[[0, 2]]), .98); inn.append(c + V(0, sgn * w / 2, 0) + d_ * (R_ - .01)); outw.append(c + V(0, sgn * w / 2, 0) + d_ * (R_ + th))
    v = np.array(inn + outw); f = []
    for i in range(n):
        j = (i + 1) % n; A, B, C, D = i, n + i, 2 * n + i, 3 * n + i; A2, B2, C2, D2 = j, n + j, 2 * n + j, 3 * n + j
        f += [(C, C2, D2, D), (A, C, C2, A2)[::-1], (B, D, D2, B2)]
    return v, f
part(band(-.02, .13), "leather", "Iron", None, 40); part(band(.70, .13), "leather", "Iron", None, 40)

def link(c, d, up, L=.075, r=.013):
    a = np.linspace(0, 2 * math.pi, 10, endpoint=False); s_ = unit(np.cross(d, up)); P = c + d * (np.cos(a) * L)[:, None] + s_ * (np.sin(a) * L * .55)[:, None]
    T = unit(np.roll(P, -1, 0) - np.roll(P, 1, 0)); n2 = unit(np.cross(d, s_)); v, f = [], []
    for i in range(10):
        o_ = unit(P[i] - c); v += [P[i] + o_ * r, P[i] + n2 * r, P[i] - o_ * r, P[i] - n2 * r]
    for i in range(10):
        for k in range(4): j = (i + 1) % 10; f.append((i * 4 + k, i * 4 + (k + 1) % 4, j * 4 + (k + 1) % 4, j * 4 + k)[::-1])
    return np.array(v), f
def chain(P, w):
    P = np.asarray(P, float); s_ = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]); n = max(2, int(s_[-1] / .115))
    q = np.stack([np.interp(np.linspace(0, s_[-1], n), s_, P[:, k]) for k in range(3)], 1); T = unit(np.gradient(q, axis=0))
    for i in range(n): part(link(q[i], T[i], V(1, .3, .1) if i % 2 else V(-.2, 1, .6)), "chain", "Iron", w, 60)
# collar, with its spikes and two snapped chains
cp = 2.55; cc = SPINE.at(cp)[0]; ci = np.argmin(np.abs(SPINE.p - cp)); cd, cs, cu = SPINE.t[ci], side[ci], top[ci]
a = np.linspace(0, 2 * math.pi, 26, endpoint=False); rr = []
for q in a:
    d_ = cs * math.cos(q) + cu * math.sin(q); h = max((on_skin(cc[:3] + cd * o_, d_) or (cc[:3] + d_ * .42, 0))[0] @ d_ - (cc[:3] @ d_) for o_ in (-.09, 0, .09)); rr.append(h + .012)
rr = np.array(rr); v, f = [], []
for o_, l_ in ((-.09, 0), (-.10, .05), (0, .065), (.10, .05), (.09, 0)):
    v += [cc[:3] + cd * o_ + (cs * math.cos(q) + cu * math.sin(q)) * (r + l_) for q, r in zip(a, rr)]
for k in range(4):
    for i in range(26): j = (i + 1) % 26; f.append((k * 26 + i, k * 26 + j, (k + 1) * 26 + j, (k + 1) * 26 + i)[::-1])
collar_w = at_body(cc[:3] + cs * .4); part((np.array(v), f), "iron", "Iron", collar_w, 35)
for i in range(0, 26, 3):
    d_ = cs * math.cos(a[i]) + cu * math.sin(a[i]); b_ = cc[:3] + d_ * (rr[i] + .05); part(cone(b_, b_ + d_ * .24, .045, 6, rings=2), "iron", "Iron", collar_w, 40)
for sg, drop in ((-1, 1.15), (1, .62)):
    b_ = cc[:3] + (cs * sg * .75 - cu * .66) * (rr.mean() + .06); chain([b_, b_ + V(sg * .10, -.12, -.30 * drop), b_ + V(sg * .13, -.16, -.75 * drop), b_ + V(sg * .20, -.13, -1.15 * drop)], collar_w)
b_ = V(px - .04, y0 + .14, PLATE_TOP + .02); chain([b_, b_ + V(.18, -.05, -.02), b_ + V(.42, -.10, -.35), b_ + V(.47, -.12, -.85)], rigid(np.zeros((1, 3)), "chest")[0])
# lances left in it
def lance(o_, d_, L, pen=None):
    h = on_skin(o_, d_)
    if h is None: return
    d_ = unit(d_); w = at_body(h[0]); b0 = h[0] + d_ * .15; e = h[0] - d_ * L
    part(wire([b0, h[0], (h[0] + e) / 2, e], .030, 7), "wood", "Iron", w, 60)
    for k in range(3): j = unit(RNG.normal(size=3)) * .02; part(cone(e + j + d_ * .03, e + j - d_ * (.10 + .08 * k), .012, 4, rings=2), "wood", "Iron", w, 60)
    if pen:   # a rag of the pennant it flew
        k = np.linspace(0, 1, 9); g = V(0, 0, -1); v = []
        s_ = unit(V(d_[0], d_[1], 0) * -1 + 1e-6); base = e + d_ * .10
        for i, q in enumerate(k):
            for j, z in enumerate((0, .33, .66, 1.0)):
                fall = (.42 if j else 0) * z * (.7 + .5 * noise(V(i * .9, j * .2, 3)[None], 1, 1)[0]); v.append(base + d_ * q * .34 + g * fall + V(.03 * math.sin(i * 1.7 + j), .03 * math.cos(i * 1.3 + j * 2), 0))
        f = [(i * 4 + j, i * 4 + j + 1, i * 4 + j + 5, i * 4 + j + 4) for i in range(8) for j in range(3)]; v = np.array(v); nn = unit(np.cross(d_, g))
        part((v + nn * .005, f), "cloth", "Iron", w, 180); part((v - nn * .005, [q[::-1] for q in f]), "cloth", "Iron", w, 180)
lance((1.9, .9, 3.3), (-.72, -.12, -.62), .95, True); lance((-1.6, 1.35, 3.1), (.62, -.10, -.75), .80); lance((-1.5, -.9, 3.0), (.62, .45, -.60), .62); lance((-1.2, 1.9, 2.6), (.55, -.35, -.6), .45)
# barbed wire round a foreleg and the tail
def wound(curve, p0, p1, turns, seed):
    q = np.linspace(p0, p1, int(turns * 16)); c = curve.at(q); T = unit(np.gradient(c[:, :3], axis=0)); s_, u_ = frames(T); out = []
    for i in range(len(q)):
        a_ = i / 16 * 2 * math.pi; d_ = s_[i] * math.cos(a_) + u_[i] * math.sin(a_); h = on_skin(c[i, :3], d_); r = (h[0] - c[i, :3]) @ d_ if h else c[i, 3]; out.append(c[i, :3] + d_ * (min(r, c[i, 3] * 1.7) + .014))
    out = np.array(out); part(wire(out, .010, 4), "wire", "Iron", None, 80)
    for i in range(3, len(out) - 2, 5):
        d_ = unit(np.cross(out[i + 1] - out[i], out[i] - c[i, :3])); e = unit(out[i] - c[i, :3])
        for z in (d_, -d_ * .5 + e): part(cone(out[i], out[i] + unit(z) * .065, .010, 3, rings=1), "wire", "Iron", at_body(out[i]), 80)
wound(LEGS["R"][0], 2.3, 4.2, 5, 1); wound(SPINE, 10.2, 11.7, 6, 2)

# ---------------------------------------------------------------- shading that belongs to the shape: how closed in each point is
allv = np.concatenate([q["v"] for q in PARTS]); offs = np.cumsum([0] + [len(q["v"]) for q in PARTS]); allt = np.concatenate([q["t"] + o_ for q, o_ in zip(PARTS, offs)])
TREE = BVHTree.FromPolygons([tuple(q) for q in allv], [tuple(map(int, q)) for q in allt])
DIRS = unit(RNG.normal(size=(12 if FAST else 40, 3)))
for q in PARTS:
    if "n" not in q: q["n"] = vertex_normals(q["v"], q["t"])
    ao = np.empty(len(q["v"]))
    for i, (o_, nn) in enumerate(zip(q["v"], q["n"])):
        ds = DIRS[DIRS @ nn > .1]; o2 = Vector(o_ + nn * .02); hit = 0.0
        for d_ in ds:
            h = TREE.ray_cast(o2, Vector(d_), .9)
            if h[0] is not None: hit += 1 - h[3] / .9 * .6
            elif d_[2] < 0 and o_[2] + d_[2] * .9 < 0: hit += .55
        ao[i] = 1 - hit / max(1, len(ds))
    q["ao"] = np.clip(ao, 0, 1)


# ---------------------------------------------------------------- painting
def C(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], float) / 255
def mix(a, b, k): k = np.asarray(k, float)[..., None] if np.ndim(k) else k; return a * (1 - k) + b * k
# scales: cells round scattered seeds on the skin, small on the head, throat and feet, large on the back
def scale_size(P, near):
    i, p = QI[near], QP[near]; s = np.where(i == 0, np.interp(p, [0, 2, 3.5, 5, 8, 11, 14], [.055, .075, .11, .125, .11, .07, .035]), np.interp(p, [0, 2, 4, 5], [.115, .085, .055, .05])); return s
tri = np.concatenate([bv[bt]]); area = np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1) / 2
pick = RNG.choice(len(tri), 60000, p=area / area.sum()); r1, r2 = np.sqrt(RNG.random((2, 60000))); r2 = r2 ** 2
cand = tri[pick, 0] * (1 - r1)[:, None] + tri[pick, 1] * (r1 * (1 - r2))[:, None] + tri[pick, 2] * (r1 * r2)[:, None]
cn = nearest(cand); cs_ = scale_size(cand, cn); grid, keep = {}, []
for i, (q, r) in enumerate(zip(cand, cs_)):   # none nearer than its own size
    k = tuple(np.floor(q / .13).astype(int)); ok = True
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                for j in grid.get((k[0] + dx, k[1] + dy, k[2] + dz), ()):
                    if ((cand[j] - q) ** 2).sum() < (r * .86) ** 2: ok = False; break
                if not ok: break
            if not ok: break
        if not ok: break
    if ok: grid.setdefault(k, []).append(i); keep.append(i)
SEED, SFLOW, SSIZE = cand[keep], QT[cn[keep]], cs_[keep]; SRAND = RNG.random((len(keep), 3))
STREE = KDTree(len(SEED))
for i, q in enumerate(SEED): STREE.insert(q, i)
STREE.balance(); print(f"DRAGON skin {len(bt)} triangles, {len(SEED)} scales")
LIGHT = unit(V(-.35, -.45, .82))


def lit(c, N, ao, hard=1.0):   # painted light: three bands, and the dark where surfaces close in
    s = N @ LIGHT; band_ = np.where(s > .55, 1.12, np.where(s > -.05, .94, .70)); return c * (1 + (band_ - 1) * hard)[:, None] * (.42 + .58 * ao)[:, None]


def paint_hide(P, N, ao, part_, extra, px):
    near = nearest(P[::1]) if len(P) < 5000 else None
    # each texel's nearest seeds
    n = len(P); i1 = np.empty(n, int); d1, d2 = np.empty(n), np.empty(n)
    for k in range(n):
        a, b = STREE.find_n(P[k], 2); i1[k], d1[k], d2[k] = a[1], a[2], b[2]
    size = SSIZE[i1]; flow = SFLOW[i1]; flow = unit(flow - N * (flow * N).sum(1, keepdims=True)); along = ((P - SEED[i1]) * flow).sum(1) / size
    edge = (d2 - d1) / size; rnd = SRAND[i1]
    up_, back_, ember_, mud_, thin_ = extra[:, 0], extra[:, 1], extra[:, 2], extra[:, 3], extra[:, 4]
    big = noise(P, 1.3, 3, 1); mid = noise(P, 5, 2, 2); fine = noise(P, 26, 2, 5)
    c = mix(C("5a6266"), C("70705f"), smooth(.4, .65, big)); c = mix(c, C("2a3036"), smooth(.25, .8, back_) * .85)
    belly = smooth(.25, .75, up_); c = mix(c, C("b3a284"), belly * .9)
    c = mix(c, C("7c4a3a"), smooth(.58, .72, noise(P, 2.3, 2, 8)) * (1 - belly) * .55)   # raw patches
    c = c * (.80 + .36 * rnd[:, :1]) * (1 + (.06 * (rnd[:, 1:2] - .5)) * V(1, 0, -1))
    # each scale: a lit front, a shadow at its tail end where the next lies over it, an ink line round it
    c = c * (1.0 - .30 * smooth(.05, .55, along) + .26 * smooth(-.05, -.40, along))[:, None]
    c = mix(c, c * 1.35, (np.abs(along + .28) < .07) * (edge > .3) * .8)                  # the light caught on its lip
    c = mix(c, C("12100f"), (1 - smooth(.10, .10 + 1.6 * px / size.mean(), edge)) * .88)
    c = mix(c, C("cfc4a6"), (rnd[:, 2] > .955) * (edge > .16) * .55)                        # a few bare, bone-pale scales
    c = c * (1 + .10 * (fine - .5) + .16 * (mid - .5))[:, None]
    # scars, old blood, mud up the legs
    for k, (o_, d_, L) in enumerate(((V(.70, -.2, 2.2), V(.1, .8, -.5), .34), (V(-.6, .5, 2.2), V(0, .6, -.8), .30), (V(.3, -1.0, 3.2), V(.2, .4, -.9), .26), (V(-.72, 1.1, 1.6), V(0, .8, .3), .3), (V(-.55, -.1, 2.35), V(0, .7, -.7), .33))):
        d_ = unit(d_); q = P - o_; a = q @ d_; w = np.linalg.norm(np.cross(q, d_), axis=1) + .02 * (mid - .5) + np.abs(a) / L * .015
        near_ = np.abs(a) < L; c = mix(c, C("d09a86"), (near_ & (w < .035)) * .9); c = mix(c, C("4a0f0c"), near_ & (w < .016)); c = mix(c, C("2a0c0a"), (near_ & (np.abs(a / L * 6 % 1 - .5) < .10) & (w < .075)) * .8)
    c = mix(c, C("56120d"), smooth(.60, .66, noise(P, 3.1, 3, 14)) * smooth(.55, .62, fine * .5 + mid * .5) * .85)
    c = mix(c, C("4a3a28") * (.8 + .5 * fine)[:, None], smooth(.0, .5, mud_ - (1 - mid) * .55) * .92)
    c = lit(c, N, ao)
    # the furnace inside: cracks between the scales of throat, chest and rib gaps, hottest in the middle
    vein = 1 - smooth(.05, .20, edge); heat = np.clip(ember_ * 1.5 - (1 - smooth(.35, .62, noise(P, 2.6, 2, 40))) * .9, 0, 1)
    glow = (vein * heat) > .42; hot = mix(C("d8420c"), C("ffc24a"), smooth(.55, 1.0, vein * heat)); c = np.where(glow[:, None], hot, mix(c, C("7a2408"), np.clip(heat * .55 * (1 - vein * .3), 0, 1)))
    return c, glow


def paint_head(P, N, ao, mat, extra, px):   # hide drawn tight over the skull; local coordinates in extra
    t, r, u = extra[:, 0], extra[:, 1], extra[:, 2]; mid = noise(P, 7, 2, 2); fine = noise(P, 30, 2, 5); s = np.abs(r)
    c = mix(C("565e60"), C("2c3236"), smooth(.05, .25, u) * .8); c = mix(c, C("b8a888"), smooth(.5, .7, mid) * .35)
    cell = noise(P, 21, 1, 9); c = c * (.86 + .3 * (cell > .5))[:, None]; c = mix(c, C("14110f"), (np.abs(cell - .5) < .035) * .8)
    if mat == "head":
        eye = np.hypot((t - .365) / .115, (u - .075) / .062); c = mix(c, C("0c0808"), 1 - smooth(.75, 1.05, eye)); c = mix(c, C("9c5a40"), (np.abs(eye - 1.15) < .13) * .7)
        c = mix(c, C("0c0808"), (np.hypot((t - .90) / .045, (u - .085) / .028) < 1) * (s > .03))
        gum = smooth(-.025, -.045, u) * (t > .2); inside = (N @ HU < -.55) & (u < -.02) & (t > .12)
        for k in range(5): c = mix(c, C("1a1412"), (np.abs(t - (.50 + k * .085) - .1 * (u - .03)) < .006) * (u < .07) * (u > -.05) * .8)   # wrinkled lip
    else:
        gum = smooth(-.135, -.115, u) * (t > .15); inside = (N @ unit(Jw((0, 0, 1)) - Jw((0, 0, 0)))[0] > .5) & (u > -.16)
        c = mix(c, C("b8a888"), smooth(-.19, -.25, u) * .7)
    c = mix(c, C("8e3a30"), gum * .85); c = np.where(inside[:, None], mix(C("5a1814"), C("2a0a08"), smooth(.35, .1, t)), c)
    c = mix(c, C("5a100c"), smooth(.56, .62, noise(P, 6, 3, 14)) * smooth(.3, .5, t) * smooth(.06, -.05, u) * .9)
    c = lit(c * (1 + .16 * (fine - .5))[:, None], N, ao); glow = inside & (t < .34) & (mid > .42)
    return np.where(glow[:, None], mix(C("d8420c"), C("ffb23c"), smooth(.45, .7, mid)), c), glow


def paint(mat, P, N, ao, extra, px):
    none = np.zeros(len(P), bool); mid = noise(P, 8, 2, 2); fine = noise(P, 40, 2, 5)
    if mat == "hide": return paint_hide(P, N, ao, mat, extra, px)
    if mat in ("head", "jaw"): return paint_head(P, N, ao, mat, extra, px)
    if mat == "eye": k = N @ HF; slit = np.abs((P - P.mean(0)) @ HF) < .007; return np.where(slit[:, None], C("2a0800"), mix(C("ff7a14"), C("ffe08a"), smooth(.0, .8, 1 - np.abs(k)))), ~slit
    if mat == "gum": return lit(mix(C("6a201c"), C("9a4438"), mid), N, ao), none
    if mat in ("horn", "tooth", "fingerbone"):
        tipk = extra[:, 0]   # 0 root .. 1 point
        if mat == "tooth": c = mix(C("8a6a3e"), C("e2d8ba"), smooth(.1, .6, tipk)); c = mix(c, C("5a100c"), smooth(.45, .1, tipk) * (mid > .45) * .8)
        elif mat == "horn":
            c = mix(C("a89a7c"), C("4a4238"), smooth(.25, .95, tipk)); c = c * (.84 + .28 * (np.sin(tipk * 46 + 4 * mid) > .1))[:, None]; c = mix(c, C("1c1814"), (np.abs(np.sin(tipk * 23 + 2 * mid)) < .10) * .6); c = mix(c, C("2a2018"), smooth(.16, .0, tipk) * .8)
        else: c = mix(C("4c4c48"), C("8c7c64"), smooth(.4, .6, mid)); c = mix(c, C("2a2a2a"), (np.abs(np.sin(tipk * 40)) < .12) * .6)
        streak = noise(P * V(1, 1, 1), 30, 2, 17); c = c * (.88 + .26 * streak)[:, None]
        return lit(c, N, ao), none
    if mat == "web":
        u, w = extra[:, 0], extra[:, 1]; c = mix(C("7a4638"), C("4a2b28"), smooth(.35, .65, noise(P, 1.8, 3, 1))); c = mix(c, C("a5785c"), smooth(.55, .8, noise(P, 2.7, 2, 6)) * .5)
        q = w + .05 * (noise(np.stack([u * 5, w * 7, 0 * u], 1), 1, 2, 3) - .5); c = mix(c, C("34201e"), smooth(.86, 1.0, u) * .8)
        for k in (1 / 6, 2 / 6, .5, 4 / 6, 5 / 6):   # veins running out from the wrist, forking
            sp = k + .06 * np.sin(u * 9 + k * 20) * u; c = mix(c, C("2c1614"), (np.abs(q - sp) < .013) * .85); c = mix(c, C("b4806a"), (np.abs(q - sp - .022) < .008) * .5)
            fk = sp + np.maximum(0, u - .45) * .22; c = mix(c, C("341a17"), ((np.abs(q - fk) < .008) & (u > .45)) * .8)
        c = mix(c, C("1c100f"), (np.minimum(w, 1 - w) < .035) * .7); c = c * (1 + .28 * (np.abs(np.sin((u * 15 + .6 * np.sin(w * 6)) * math.pi)) < .18) * -.6)[:, None]   # creases across
        c = mix(c, C("5a100c"), smooth(.60, .66, noise(P, 4, 3, 14)) * .8); return lit(c * (.9 + .22 * fine)[:, None], N, ao, .8), none
    if mat in ("iron", "rivet", "chain", "wire"):
        c = mix(C("4a4c50"), C("34363a"), smooth(.4, .6, mid)); rust = smooth(.50, .62, noise(P, 4.5, 3, 12)); c = mix(c, C("7c4222"), rust * .85); c = mix(c, C("a35a2a"), rust * (fine > .58) * .7)
        c = mix(c, C("9ea2a6"), ((fine > .66) & (mid > .5)) * .8)
        if mat == "iron" and extra.shape[1] > 1:   # the platform's deck: chequered tread, scorched, blooded where a man fell
            deck = (np.abs(P[:, 2] - PLATE_TOP) < .012) & (np.abs(P[:, 0]) < .46) & (N[:, 2] > .8)
            a_, b_ = (P[:, 0] + P[:, 1]) * 9, (P[:, 0] - P[:, 1]) * 9; stud = (np.abs(a_ % 1 - .5) < .33) & (np.abs(b_ % 1 - .5) < .13) & ((np.floor(a_) + np.floor(b_)) % 2 == 0) | (np.abs(b_ % 1 - .5) < .33) & (np.abs(a_ % 1 - .5) < .13) & ((np.floor(a_) + np.floor(b_)) % 2 == 1)
            c = mix(c, C("8a8c8c"), deck & stud); c = np.where((deck & ~stud)[:, None], c * .72, c); seam = deck & ((np.abs(P[:, 1] - .30) < .010) | (np.abs(P[:, 0]) < .008)); c = mix(c, C("0e0c0b"), seam * .9)
            c = mix(c, C("4a0e0a"), deck * smooth(.55, .62, noise(P, 3, 3, 71)) * .8)
        if mat == "rivet": c = c * 1.25
        s = unit(N + V(0, 0, .0)) @ unit(LIGHT + V(0, -.4, .3)); return mix(lit(c, N, ao), C("c8ccd0"), (s > .965) * .55), none
    if mat == "wood": g = noise(P * V(1, 1, 1), 34, 2, 6); c = mix(C("6a4a2c"), C("3e2a1a"), smooth(.42, .58, g)); c = mix(c, C("4a0f0c"), smooth(.55, .62, mid) * .7); return lit(c, N, ao), none
    if mat == "leather":
        c = mix(C("4e3322"), C("33211a"), mid); y = P[:, 1]; off_ = np.minimum(np.abs(y + .02), np.abs(y - .70)); c = mix(c, C("9a7e58"), ((np.abs(off_ - .045) < .006) & ((P[:, 0] * 9 + P[:, 2] * 9) % 1 < .55)) * .9); c = mix(c, C("15100d"), off_ > .057); return lit(c, N, ao), none
    c = mix(C("7a1c18"), C("3e120f"), smooth(.35, .65, mid)); c = mix(c, C("b8a888"), (np.abs(noise(P, 3, 1, 9) - .5) < .04) * .7); return lit(c * (.88 + .25 * fine)[:, None], N, ao), none


def extras(q):   # what each material's painter reads, per vertex
    P, m = q["v"], q["mat"]
    if m == "hide":
        near = nearest(P); i, p = QI[near], QP[near]; r = unit(P - QC[near, :3]); up_ = (r * top[near]).sum(1); sp = i == 0
        belly = np.where(sp, smooth(-.35, -.85, up_), np.where(p < 3, smooth(.1, .8, -(r * np.sign(P[:, :1] + 1e-9) * V(1, 0, 0)).sum(1)) * .6, 0))
        back = np.where(sp, smooth(.1, .9, up_), smooth(.0, .9, r[:, 2]) * .6)
        ember = np.where(sp, (1 - smooth(4.6, 5.8, p)) * smooth(.5, 1.0, p) * smooth(.35, -.55, up_), 0) * (.55 + .45 * np.exp(-((p - 3.5) / .9) ** 2))
        mud = np.where(sp, smooth(8.5, 11, p) * .55, 0) + smooth(.75, .0, P[:, 2]); return np.stack([belly, back, ember, mud, p], 1)
    if m == "head": return HEADV[:len(P)]
    if m == "jaw": return jv[:len(P)]
    if m == "web": return q["uv"]
    if m in ("horn", "tooth", "fingerbone"):
        c = P[-2:]; ax = c[1] - c[0]; L = (ax @ ax) or 1; return np.stack([np.clip((P - c[0]) @ ax / L, 0, 1), 0 * P[:, 0]], 1)
    return np.zeros((len(P), 2))


def corner_normals(v, t, crease):
    fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); fu = unit(fn); at = [[] for _ in v]
    for i, q in enumerate(t):
        for k in q: at[k].append(i)
    out = np.empty((len(t), 3, 3)); lim = math.cos(math.radians(crease))
    for i, q in enumerate(t):
        for k in range(3): a = at[q[k]]; m = [j for j in a if fu[j] @ fu[i] >= lim]; out[i, k] = fn[m].sum(0) if m else fn[i]
    return unit(out)


SIZES = {"Front": 2048, "Rear": 2048, "Wings": 2048, "Bone": 1024, "Iron": 1024}
MESHES = []
for sheet, size in SIZES.items():
    if FAST: size //= 4
    ps = [q for q in PARTS if q["sheet"] == sheet]; o_ = np.cumsum([0] + [len(q["v"]) for q in ps])
    v = np.concatenate([q["v"] for q in ps]); t = np.concatenate([q["t"] + k for q, k in zip(ps, o_)]); w = np.concatenate([q["w"] for q in ps]); ao = np.concatenate([q["ao"] for q in ps])
    cn_ = np.concatenate([np.stack([q["n"][q["t"]]], 0)[0] if q["crease"] >= 179 else corner_normals(q["v"], q["t"], q["crease"]) for q in ps])
    owner = np.concatenate([np.full(len(q["t"]), k) for k, q in enumerate(ps)])
    ob = to_object(sheet, v, t); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True, margin_method='FRACTION', margin=4 / size, shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT')
    uv = np.empty(len(ob.data.uv_layers.active.data) * 2, np.float32); ob.data.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 3, 2).astype(float)
    lv = np.empty(len(ob.data.loops), np.int32); ob.data.loops.foreach_get("vertex_index", lv); assert (lv.reshape(-1, 3) == t).all()
    # which face, and where on it, every texel shows
    face = np.full((size, size), -1, int); bary = np.zeros((size, size, 3), np.float32); score = np.full((size, size), -9., np.float32); q = uv * size
    for i in range(len(t)):
        a, b, c = q[i]; d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-9: continue
        x0, y0_ = np.maximum(np.floor(q[i].min(0)).astype(int) - 1, 0); x1, y1_ = np.minimum(np.ceil(q[i].max(0)).astype(int) + 1, size)
        X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0_, y1_) + .5)
        l1 = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Y - c[1])) / d; l2 = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Y - c[1])) / d; l3 = 1 - l1 - l2
        # inside, or up to about a texel outside (so an edge never samples empty sheet); the innermost claim wins
        k = np.minimum(np.minimum(l1, l2), l3); reach = np.sqrt(abs(d)); mm = (k * reach > -1.0) & (np.minimum(k, 0) > score[y0_:y1_, x0:x1])
        face[y0_:y1_, x0:x1][mm] = i; score[y0_:y1_, x0:x1][mm] = np.minimum(k, 0)[mm]; bary[y0_:y1_, x0:x1][mm] = np.clip(np.stack([l1, l2, l3], 2), 0, 1)[mm]
    img = np.zeros((size, size, 4)); fl = face.ravel(); have = np.nonzero(fl >= 0)[0]; f_ = fl[have]; bb = bary.reshape(-1, 3)[have]; bb /= bb.sum(1, keepdims=True)
    P = (v[t[f_]] * bb[..., None]).sum(1); N = unit((cn_[f_] * bb[..., None]).sum(1)); A = (ao[t[f_]] * bb).sum(1); rgb = np.zeros((len(have), 4)); rgb[:, 3] = 1
    ar = np.linalg.norm(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), axis=1).sum() / 2; e1, e2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; ua = np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]).sum() / 2
    dens = size * math.sqrt(ua / ar); own = owner[f_]
    order_ = np.argsort(own, kind="stable"); cut = np.searchsorted(own[order_], np.arange(len(ps) + 1))
    for k, pq in enumerate(ps):
        m = order_[cut[k]:cut[k + 1]]
        if not len(m): continue
        ex = extras(pq); E = (ex[t[f_[m]] - o_[k]] * bb[m][..., None]).sum(1)
        c, g = paint(pq["mat"], P[m], N[m], A[m], E, 1 / dens); rgb[m, :3] = np.clip(c, 0, 1); rgb[m, 3] = np.where(g, .5, 1)
    rgb[:, :3] = np.round(rgb[:, :3] * 31) / 31; flat = img.reshape(-1, 4); flat[have] = rgb
    for _ in range(4):   # grown past each island
        e = img[..., 3] == 0
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            sh = np.roll(img, (dy, dx), (0, 1)); m = e & (sh[..., 3] > 0) & (img[..., 3] == 0); img[m] = sh[m]
    img[img[..., 3] == 0] = (.2, .2, .2, 1)
    png = io.BytesIO(); Image.fromarray((img[::-1] * 255 + .5).astype(np.uint8), "RGBA").save(png, "PNG", optimize=True)
    key = np.concatenate([t.reshape(-1, 1), np.round(uv.reshape(-1, 2) * 65536), np.round(cn_.reshape(-1, 3) * 512)], 1)
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); ids = t.reshape(-1)[first]
    W = w[ids]; best = np.argsort(-W, 1)[:, :4]; bw_ = np.take_along_axis(W, best, 1); bw_[bw_ < .01] = 0; bw_ /= bw_.sum(1, keepdims=True); best[bw_ == 0] = 0
    MESHES.append(dict(name=sheet, v=v[ids], n=cn_.reshape(-1, 3)[first], uv=uv.reshape(-1, 2)[first], j=best, w=bw_, i=inv.reshape(-1), png=png.getvalue()))
    print(f"DRAGON {sheet}: {len(t)} triangles, {size} px, {dens:.0f} texels an inch, {len(png.getvalue()) // 1024} KB")

# ---------------------------------------------------------------- motion: every pose is a turn for each bone, over the resting shape
def qmul(a, b): ax, ay, az, aw = a; bx, by, bz, bw = b; return V(aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz)
def turn(axis, deg): a = math.radians(deg) / 2; x = unit(axis) * math.sin(a); return V(x[0], x[1], x[2], math.cos(a))
def rot(q, v): x = V(*q[:3]); return v + 2 * np.cross(x, np.cross(x, v) + q[3] * v)
def inv(q): return V(-q[0], -q[1], -q[2], q[3])
def aim(a, b):   # the shortest turn from one direction to another
    a, b = unit(a), unit(b); c = np.cross(a, b); d = a @ b; q = V(*c, 1 + d); return q / np.linalg.norm(q)
XA, YA, ZA = np.eye(3)
def idle(t):   # t: 0..1 over the loop
    w = lambda k, ph=0.0: math.sin(2 * math.pi * (k * t + ph)); g = {}
    g["neck1"] = qmul(turn(XA, 2.2 * w(1)), turn(ZA, 4 * w(1, .1))); g["neck2"] = qmul(turn(XA, 2.6 * w(1, -.08)), turn(ZA, 6 * w(1, .05))); g["neck3"] = qmul(turn(XA, 2.6 * w(1, -.16)), turn(ZA, 7 * w(1)))
    g["head"] = qmul(turn(XA, -3 * w(1, -.2) + 1.2 * w(3)), turn(ZA, 5 * w(1, -.05))); g["jaw"] = turn(HR, 5 * w(2, .1) + 3)
    for i in range(1, 6): g[f"tail{i}"] = qmul(turn(ZA, (1.2, 1.6, 2.2, 5, 9)[i - 1] * w(1, -.07 * i)), turn(XA, (0, 0, 0, 1.5, 6)[i - 1] * (w(2, -.1 * i) - .2)))
    for n, s in (("R", -1), ("L", 1)):
        g[f"wingarm{n}"] = turn(YA, -s * 2.6 * w(2, .04)); g[f"wingfore{n}"] = turn(YA, -s * 2.4 * w(2, -.04)); g[f"hand{n}"] = turn(ZA, s * 3.5 * w(2, -.12)); g[f"web{n}"] = turn(ZA, s * 3 * w(2, -.22))
    return g, V(0, 0, 0), 1 + .04 * w(2)
def bend(a, m, c, lift):   # a two-bone limb whose root has moved by lift, its far end kept where it was: the turns of both bones
    a2 = a + lift; L1, L2 = np.linalg.norm(m - a), np.linalg.norm(c - m); d = c - a2; D = min(np.linalg.norm(d), L1 + L2 - 1e-3); u = unit(d); x = (L1 * L1 - L2 * L2 + D * D) / (2 * D)
    out = m - a - u * ((m - a) @ u) + V(np.sign(a[0]) * .5, 0, .12); out = unit(out - u * (out @ u)); m2 = a2 + u * x + out * math.sqrt(max(0, L1 * L1 - x * x)); return aim(m - a, m2 - a2), aim(c - m, a2 + u * D - m2)
def down(t):   # fallen on its belly, neck along the ground, wings spread out; barely breathing
    w = lambda k, ph=0.0: math.sin(2 * math.pi * (k * t + ph)); lift = V(0, 0, -.98); W = {b: V(0, 0, 0, 1) for b in BONES}
    W["neck1"] = qmul(turn(ZA, 12), turn(XA, 52)); W["neck2"] = qmul(turn(ZA, 28), turn(XA, 66)); W["neck3"] = qmul(turn(ZA, 48), turn(XA, 50)); W["head"] = qmul(turn(ZA, 58), qmul(turn(XA, 24 + .8 * w(1)), turn(YA, 10))); W["jaw"] = qmul(W["head"], turn(HR, -9 + 1.5 * w(1)))
    for i in range(1, 6): W[f"tail{i}"] = turn(XA, (-14, -10, 0, 0, 0)[i - 1] - (0, 0, 0, 0, 14)[i - 1])
    for n, s in (("R", -1), ("L", 1)):
        W[f"uparm{n}"], W[f"forearm{n}"] = bend(J[f"uparm{n}"], J[f"forearm{n}"], J[f"paw{n}"], lift); W[f"thigh{n}"], W[f"shin{n}"] = bend(J[f"thigh{n}"], J[f"shin{n}"], J[f"foot{n}"], lift)
        k = 1 + .02 * w(1)
        W[f"wingarm{n}"] = turn(YA, s * 46 * k); W[f"wingfore{n}"] = qmul(turn(ZA, s * 8), turn(YA, s * 78 * k)); W[f"hand{n}"] = qmul(turn(ZA, s * 16), turn(YA, s * 74 * k)); W[f"web{n}"] = qmul(turn(ZA, s * 10), turn(YA, s * 66 * k))
    g = {b: qmul(inv(W[PARENT[b]]), W[b]) for b in BONES if PARENT[b]}; return g, lift, 1 + .022 * w(1)

# ---------------------------------------------------------------- the file (Blender's z up and -y forward become glTF's y up and +z forward)
def gl(P): P = np.asarray(P, float); return np.stack([P[..., 0], P[..., 2], -P[..., 1]], -1)
blob = bytearray(); views, accs = [], []
def view(data, target=None):
    while len(blob) % 4: blob.append(0)
    views.append({"buffer": 0, "byteOffset": len(blob), "byteLength": len(data), **({"target": target} if target else {})}); blob.extend(data); return len(views) - 1
def acc(a, kind, typ, target=None, bounds=False):
    a = np.asarray(a, kind); d = {"bufferView": view(a.tobytes(), target), "componentType": {"f4": 5126, "u1": 5121, "u2": 5123, "u4": 5125}[np.dtype(kind).str[1:]], "count": len(a), "type": typ}
    if bounds: d["min"] = np.atleast_1d(a.min(0)).tolist(); d["max"] = np.atleast_1d(a.max(0)).tolist()
    accs.append(d); return len(accs) - 1
doc = {"asset": {"version": "2.0", "generator": "Trenches make_dragon.py"}, "scene": 0, "samplers": [{"magFilter": 9728, "minFilter": 9984}], "images": [], "textures": [], "materials": [], "meshes": [], "nodes": []}
for i, b in enumerate(BONES):
    par = PARENT[b]; doc["nodes"].append({"name": b, "translation": gl(J[b] - (J[par] if par else 0)).tolist()}); kids = [BI[c] for c in BONES if PARENT[c] == b]
    if kids: doc["nodes"][-1]["children"] = kids
ibm = np.repeat(np.eye(4)[None], len(BONES), 0); ibm[:, 3, :3] = -gl(np.array([J[b] for b in BONES])); doc["skins"] = [{"joints": list(range(len(BONES))), "inverseBindMatrices": acc(ibm.reshape(-1, 16), "<f4", "MAT4"), "skeleton": 0}]
for k, m in enumerate(MESHES):
    doc["images"].append({"name": f"dragon-{m['name']}", "mimeType": "image/png", "bufferView": view(m["png"])}); doc["textures"].append({"sampler": 0, "source": k})
    doc["materials"].append({"name": f"dragon{m['name']}", "pbrMetallicRoughness": {"baseColorTexture": {"index": k}, "metallicFactor": 0, "roughnessFactor": 1}})
    doc["meshes"].append({"name": m["name"], "primitives": [{"attributes": {"POSITION": acc(gl(m["v"]), "<f4", "VEC3", 34962, True), "NORMAL": acc(gl(m["n"]), "<f4", "VEC3", 34962),
        "TEXCOORD_0": acc(np.stack([m["uv"][:, 0], 1 - m["uv"][:, 1]], 1), "<f4", "VEC2", 34962), "JOINTS_0": acc(m["j"], "|u1", "VEC4", 34962), "WEIGHTS_0": acc(m["w"], "<f4", "VEC4", 34962)},
        "indices": acc(m["i"], "<u4", "SCALAR", 34963), "material": k}]})
    doc["nodes"].append({"name": m["name"], "mesh": k, "skin": 0})
doc["scenes"] = [{"nodes": [0] + list(range(len(BONES), len(BONES) + len(MESHES)))}]; doc["animations"] = []
for name, pose, secs, keys in (("idle", idle, 9.0, 37), ("down", down, 5.0, 13)):
    time = acc(np.linspace(0, secs, keys), "<f4", "SCALAR", bounds=True); frames_ = [pose(i / (keys - 1)) for i in range(keys)]; an = {"name": name, "samplers": [], "channels": []}
    def track(b, path, data, typ): an["samplers"].append({"input": time, "output": acc(data, "<f4", typ), "interpolation": "LINEAR"}); an["channels"].append({"sampler": len(an["samplers"]) - 1, "target": {"node": BI[b], "path": path}})
    for b in BONES:   # every bone in both, so changing from one motion to the other leaves nothing behind
        if b not in ("root", "ribs"): qs = np.array([f[0].get(b, V(0, 0, 0, 1)) for f in frames_]); track(b, "rotation", np.concatenate([gl(qs[:, :3]), qs[:, 3:]], 1), "VEC4")
    track("root", "translation", np.array([gl(f[1]) for f in frames_]), "VEC3"); track("ribs", "scale", np.array([[f[2], f[2], 1 + (f[2] - 1) * .4] for f in frames_]), "VEC3")
    doc["animations"].append(an)
while len(blob) % 4: blob.append(0)
doc.update(buffers=[{"byteLength": len(blob)}], bufferViews=views, accessors=accs)
text = json.dumps(doc, separators=(",", ":")).encode(); text += b" " * (-len(text) % 4)
OUT.write_bytes(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(blob)) + struct.pack("<I4s", len(text), b"JSON") + text + struct.pack("<I4s", len(blob), b"BIN\0") + bytes(blob))
P = np.concatenate([m["v"] for m in MESHES]); low = P[P[:, 2] < 1.5]
print(f"DRAGON {sum(len(m['i']) // 3 for m in MESHES)} triangles, {OUT.stat().st_size / 1048576:.1f} MiB, x {P[:, 0].min():.2f}..{P[:, 0].max():.2f} y {P[:, 1].min():.2f}..{P[:, 1].max():.2f} height {P[:, 2].max():.2f}, reach below 1.5 in {np.hypot(low[:, 0], low[:, 1]).max():.2f}")
