#!/usr/bin/env python3
"""Builds the weapons a figure can be given in play (docs/art-pipeline.md, "Weapons"): one file, one sheet of texture, one
mesh node a weapon, in the figures' painted PSX look. Original designs.

    /path/to/python-with-bpy tools/art/make_weapons.py [out.glb] [--px 1024]      (default client/assets/weapons/armoury.glb)

Each weapon is drawn in metres in its own frame: the hand that holds it at the origin, +z the way it points, +y up, +x the
left side of one who holds it. What the page needs to know is written on its node (glTF extras): `off` where the other hand
goes, `muzzle` where a shot leaves, `slung` the point that sits on the body when it is carried.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector, noise
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
ARGS = [a for a in sys.argv[1:] if not a.startswith("--")]
OUT = ARGS[0] if ARGS and ARGS[0].endswith(".glb") else os.path.join(HERE, "..", "..", "client", "assets", "weapons", "armoury.glb")
PX = int(sys.argv[sys.argv.index("--px") + 1]) if "--px" in sys.argv else 1024
BIG = 1.12   # a little over life size, so a weapon reads from the table's camera

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene

# The figures' colours (make_figures.py: WW1, KIT), lifted as there for the game's dim light.
HEX = dict(wood="4f3a26", woodd="35261a", woodl="6a4e32", steel="3b3c3a", steell="6b6e6d", steeld="232424", iron="4b4c4d", ironl="7a7c7c",
           irond="2c2d2e", rust="5e3a22", rustd="3e2617", brass="7a6533", brassl="b89d58", brassd="4a3b1c", leather="3e2d1f", leatherl="5e4632",
           leatherd="261b12", canvas="7e7250", canvasl="a09369", canvasd="4e4632", glass="1a2630", glassl="6f93a3", ink="14120e", mud="3a3125",
           blood="4a1510")
C = {k: Vector(tuple(min(1.0, int(h[i:i + 2], 16) / 255 * 1.25) for i in (0, 2, 4))) for k, h in HEX.items()}
MATS = {}


def mat(name):
    if name not in MATS:
        MATS[name] = bpy.data.materials.new(name)
    return MATS[name]


def B(p):  # the weapon's frame to Blender's (exported y up: x, z, -y)
    return Vector((p[0], -p[2], p[1]))


PARTS = []


def mesh(verts, faces, m, smooth=True):
    me = bpy.data.meshes.new("part")
    me.from_pydata([B(Vector(v) * BIG) for v in verts], [], faces)
    me.materials.append(mat(m))
    o = bpy.data.objects.new("part", me)
    scn.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    for p in me.polygons:
        p.use_smooth = smooth
    PARTS.append(o)
    return o


def loft(rings, m, n=8, square=0.0, smooth=True):
    """A shape drawn through rings (z, y, half width, half height[, x]) along the weapon; square: 0 round .. 1 a box with its corners cut."""
    verts, faces = [], []
    for r in rings:
        z, y, hw, hh = r[:4]
        x = r[4] if len(r) > 4 else 0.0
        for i in range(n):
            a = 2 * math.pi * (i + 0.5) / n
            c, s = math.cos(a), math.sin(a)
            k = 1.0 / max(abs(c), abs(s)) * 0.93 if square else 1.0
            k = 1 + (k - 1) * square
            verts.append((x + c * k * hw, y + s * k * hh, z))
    for j in range(len(rings) - 1):
        for i in range(n):
            k = (i + 1) % n
            faces.append((j * n + i, j * n + k, (j + 1) * n + k, (j + 1) * n + i))
    faces += [tuple(range(n)), tuple((len(rings) - 1) * n + i for i in range(n))]
    return mesh(verts, faces, m, smooth)


def tube(a, b, r, m, n=8, r1=None):
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    u = d.cross(Vector((0, 1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0))).normalized()
    v = d.cross(u)
    verts = []
    for p, q in ((a, r), (b, r if r1 is None else r1)):
        for i in range(n):
            t = 2 * math.pi * (i + 0.5) / n
            verts.append(p + (u * math.cos(t) + v * math.sin(t)) * q)
    return mesh(verts, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [tuple(range(n)), tuple(range(n, 2 * n))], m)


def box(c, s, m):
    c, s = Vector(c), Vector(s) / 2
    verts = [c + Vector((x * s.x, y * s.y, z * s.z)) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
    return mesh(verts, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], m, smooth=False)


def profile(points, half, m):
    """A flat plate cut to an outline of (z, y) points."""
    n = len(points)
    verts = [(x, y, z) for x in (-half, half) for z, y in points]
    return mesh(verts, [tuple(range(n)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], m, smooth=False)


# ---- the weapons ----
def sniper_rifle():
    # A long bolt-action for one who shoots far: a walnut stock with a raised cheek rest, a brass telescope set high over an open
    # receiver, a heavy barrel with a slotted brake, canvas bound round the fore-end, a bipod folded under it.
    loft([(-0.43, -0.030, 0.021, 0.056), (-0.41, -0.028, 0.024, 0.062), (-0.20, -0.004, 0.022, 0.044), (-0.12, 0.010, 0.019, 0.030), (-0.05, 0.006, 0.018, 0.026),
          (0.02, 0.020, 0.021, 0.027), (0.10, 0.026, 0.024, 0.030), (0.30, 0.030, 0.022, 0.026), (0.50, 0.034, 0.018, 0.021), (0.56, 0.037, 0.014, 0.016)], "wood", n=8, square=0.35)
    loft([(-0.445, -0.030, 0.022, 0.060), (-0.425, -0.030, 0.0245, 0.064)], "iron", n=8, square=0.35)                    # the butt plate
    loft([(-0.36, 0.026, 0.017, 0.012), (-0.34, 0.036, 0.020, 0.020), (-0.21, 0.040, 0.020, 0.018), (-0.19, 0.030, 0.015, 0.010)], "leather", n=6)   # the cheek rest
    loft([(-0.03, 0.044, 0.016, 0.014), (-0.01, 0.050, 0.019, 0.021), (0.17, 0.052, 0.019, 0.021), (0.20, 0.052, 0.017, 0.017)], "steel", n=8)      # the receiver
    loft([(0.19, 0.054, 0.0145, 0.0145), (0.34, 0.054, 0.012, 0.012), (0.92, 0.054, 0.0095, 0.0095)], "steel", n=8)     # the barrel
    loft([(0.90, 0.054, 0.012, 0.012), (0.91, 0.054, 0.0175, 0.0175), (0.985, 0.054, 0.0175, 0.0175), (1.0, 0.054, 0.013, 0.013)], "iron", n=8)     # its brake
    tube((0, 0.050, -0.045), (0, 0.050, -0.01), 0.011, "steel", n=6)                                                      # the bolt, its handle down the right side
    tube((-0.012, 0.052, 0.012), (-0.052, 0.030, 0.004), 0.0065, "steel", n=5)
    loft([(-0.008, 0.026, 0.005, 0.005, -0.056), (0.004, 0.026, 0.011, 0.011, -0.056), (0.016, 0.026, 0.005, 0.005, -0.056)], "steel", n=6)
    box((0, -0.012, 0.115), (0.022, 0.044, 0.075), "steel")                                                              # the magazine
    profile([(-0.012, -0.010), (-0.002, -0.034), (0.056, -0.036), (0.070, -0.010), (0.062, -0.010), (0.052, -0.030), (0.002, -0.029), (-0.004, -0.010)], 0.005, "steel")   # the trigger guard
    # the telescope, on two rings
    loft([(-0.075, 0.118, 0.017, 0.017), (-0.060, 0.118, 0.021, 0.021), (-0.020, 0.118, 0.021, 0.021), (0.000, 0.118, 0.0135, 0.0135), (0.185, 0.118, 0.0135, 0.0135),
          (0.215, 0.118, 0.024, 0.024), (0.290, 0.118, 0.024, 0.024)], "brass", n=10)
    loft([(0.286, 0.118, 0.0205, 0.0205), (0.2935, 0.118, 0.0205, 0.0205)], "glass", n=10)
    loft([(-0.0790, 0.118, 0.0135, 0.0135), (-0.072, 0.118, 0.0135, 0.0135)], "glass", n=8)
    tube((0, 0.128, 0.09), (0, 0.148, 0.09), 0.010, "brass", n=6)                                                         # its turret
    for z in (0.02, 0.155):
        box((0, 0.085, z), (0.016, 0.045, 0.018), "iron")
        loft([(z - 0.009, 0.118, 0.0175, 0.0175), (z + 0.009, 0.118, 0.0175, 0.0175)], "iron", n=8)
    loft([(0.33, 0.032, 0.0265, 0.0310), (0.345, 0.032, 0.0280, 0.0325), (0.455, 0.035, 0.0255, 0.0290), (0.47, 0.035, 0.0235, 0.0270)], "canvas", n=8, square=0.35)   # the binding
    for z in (0.225, 0.535):
        loft([(z - 0.009, 0.036 if z < 0.4 else 0.042, 0.0235 if z < 0.4 else 0.0185, 0.0305 if z < 0.4 else 0.0245), (z + 0.009, 0.036 if z < 0.4 else 0.042, 0.0235 if z < 0.4 else 0.0185, 0.0305 if z < 0.4 else 0.0245)], "iron", n=8, square=0.35)
    for s in (-1, 1):   # the bipod's legs, folded forward under the barrel
        tube((s * 0.010, 0.022, 0.545), (s * 0.013, 0.026, 0.80), 0.0055, "iron", n=5)
        tube((s * 0.013, 0.026, 0.795), (s * 0.013, 0.026, 0.825), 0.009, "iron", n=5, r1=0.006)
    return dict(off=(0, 0.022, 0.395), muzzle=(0, 0.054, 1.0), slung=(0, 0.02, 0.05))


def pistol():
    # A service pistol: a straight slab grip with wooden plates, a slim round barrel ahead of a square frame, a stud at the butt.
    loft([(-0.030, 0.052, 0.0135, 0.016), (-0.022, 0.054, 0.016, 0.0205), (0.085, 0.054, 0.016, 0.0205), (0.093, 0.053, 0.014, 0.018)], "steel", n=8, square=0.9, smooth=False)
    loft([(0.088, 0.060, 0.0115, 0.0115), (0.100, 0.060, 0.0090, 0.0090), (0.185, 0.060, 0.0080, 0.0080)], "steel", n=8)
    loft([(0.176, 0.060, 0.0105, 0.0105), (0.192, 0.060, 0.0105, 0.0105)], "iron", n=8)
    profile([(0.170, 0.066), (0.190, 0.066), (0.186, 0.079), (0.178, 0.079)], 0.0022, "steel")                            # the front sight
    profile([(-0.034, 0.066), (-0.046, 0.084), (-0.036, 0.088), (-0.018, 0.072)], 0.0045, "steel")                        # the hammer
    profile([(0.036, 0.040), (0.018, 0.042), (-0.026, 0.040), (-0.040, 0.020), (-0.052, -0.058), (-0.006, -0.066), (0.006, -0.010), (0.014, 0.022)], 0.0115, "steel")
    for s in (-1, 1):
        profile([(0.010, 0.028), (-0.026, 0.030), (-0.034, 0.012), (-0.044, -0.050), (-0.012, -0.056), (0.000, -0.008)], 0.0045, "wood").location.x = s * 0.0135 * BIG
    profile([(0.004, 0.010), (0.014, 0.002), (0.052, 0.000), (0.066, 0.036), (0.060, 0.036), (0.048, 0.006), (0.020, 0.007), (0.008, 0.017)], 0.0035, "steel")
    loft([(-0.040, -0.064, 0.006, 0.008), (-0.032, -0.064, 0.006, 0.008)], "iron", n=6)                                   # the lanyard stud
    return dict(muzzle=(0, 0.060, 0.192), slung=(0, 0.03, 0.02))


def trench_club():
    # A raider's club: a turned ash haft bound in leather where it is held, a thong, and a cast iron head with rows of studs.
    loft([(-0.145, 0, 0.010, 0.010), (-0.135, 0, 0.020, 0.020), (-0.112, 0, 0.021, 0.021), (-0.100, 0, 0.0145, 0.0145), (0.10, 0, 0.0150, 0.0150), (0.24, 0, 0.0170, 0.0170), (0.33, 0, 0.0195, 0.0195)], "wood", n=8)
    loft([(-0.092, 0, 0.0175, 0.0175), (-0.080, 0, 0.0190, 0.0190), (0.070, 0, 0.0190, 0.0190), (0.082, 0, 0.0170, 0.0170)], "leather", n=8)
    loft([(0.285, 0, 0.0230, 0.0230), (0.300, 0, 0.0270, 0.0270), (0.315, 0, 0.0230, 0.0230)], "iron", n=8)               # the collar
    loft([(0.318, 0, 0.0240, 0.0240), (0.335, 0, 0.0370, 0.0370), (0.420, 0, 0.0400, 0.0400), (0.440, 0, 0.0330, 0.0330), (0.452, 0, 0.0180, 0.0180)], "iron", n=8)   # the head
    for j, z in enumerate((0.348, 0.378, 0.408)):
        for i in range(6):
            a = 2 * math.pi * (i + 0.5 * (j % 2)) / 6
            c, s = math.cos(a), math.sin(a)
            tube((c * 0.034, s * 0.034, z), (c * 0.062, s * 0.062, z), 0.0095, "steel", n=4, r1=0.0012)
    tube((0, 0, 0.445), (0, 0, 0.492), 0.0110, "steel", n=5, r1=0.0014)
    for a, b in (((0, -0.018, -0.120), (0.012, -0.050, -0.135)), ((0.012, -0.050, -0.135), (0.004, -0.092, -0.128)), ((0.004, -0.092, -0.128), (-0.012, -0.056, -0.114)), ((-0.012, -0.056, -0.114), (0, -0.018, -0.120))):
        tube(a, b, 0.0035, "leather", n=4)
    return dict(muzzle=(0, 0, 0.492), slung=(0, 0, 0.27))


WEAPONS = {"sniper-rifle": sniper_rifle, "pistol": pistol, "trench-club": trench_club}

# ---- built, laid out on one sheet ----
built = {}
for i, (name, make) in enumerate(WEAPONS.items()):
    PARTS = []
    extras = make()
    bpy.ops.object.select_all(action='DESELECT')
    for o in PARTS:
        o.select_set(True)
    bpy.context.view_layer.objects.active = PARTS[0]
    bpy.ops.object.join()
    o = bpy.context.object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    o.name = o.data.name = name
    for k, v in extras.items():
        o[k] = [round(x * BIG, 5) for x in v]
    built[name] = o
bpy.ops.object.select_all(action='DESELECT')
for o in built.values():
    o.select_set(True)
bpy.context.view_layer.objects.active = next(iter(built.values()))
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.quads_convert_to_tris()
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.01)
bpy.ops.uv.select_all(action='SELECT')
bpy.ops.uv.average_islands_scale()
bpy.ops.uv.pack_islands(rotate=True, margin_method='FRACTION', margin=5 / PX, shape_method='CONCAVE')
bpy.ops.object.mode_set(mode='OBJECT')

# ---- painted, texel by texel ----
LIGHT = Vector((-0.35, -0.55, 0.76)).normalized()


def lit(c, n, ao, metal=False, p=None, grime=0.0):   # as the figures' psx_lit: three hard bands, a hot glint, mottling, grime
    s = n.dot(LIGHT)
    k = 1.2 if s > 0.62 else (1.0 if s > 0.0 else 0.74)
    if metal and s > 0.86:
        k = 1.55
    k *= 0.7 if ao < 0.45 else (0.86 if ao < 0.7 else 1.0)
    k *= 1.0 + 0.05 * noise.noise(p * 60.0) + 0.05 * noise.noise(p * 210.0) + 0.05 * noise.noise(p * 12.0)
    if grime and noise.noise(p * 22.0 + Vector((5, 5, 5))) > 0.55 - grime:
        c = c.lerp(C["mud"], 0.5)
    return Vector([min(1.0, v * k) for v in c])


def paint(m, p, n, ao, edge):
    """p: the point in Blender's frame, metres. edge: how far the nearest hard edge is."""
    s = n.dot(LIGHT)
    along = -p.y   # the weapon's z
    if edge < 0.0011 and m not in ("glass", "canvas"):   # a worn edge catches the light on top, an ink line under
        return lit(C[{"wood": "woodl", "leather": "leatherl"}.get(m, m + "l")], n, 1.0, True, p) if s > -0.1 else C["ink"]
    if m == "wood":
        g = math.sin(noise.noise(Vector((p.x * 60, p.y * 7, p.z * 60))) * 8.0 + p.z * 90)
        c = C["woodd"] if g > 0.82 else (C["woodl"] if g < -0.75 or s > 0.7 else C["wood"])
        return lit(c, n, ao, p=p, grime=0.08)
    if m in ("steel", "iron"):
        if m == "iron" and noise.noise(p * 70) > 0.46:
            return lit(C["rust"] if noise.noise(p * 190) > 0 else C["rustd"], n, ao, p=p)
        if noise.noise(Vector((p.x * 90, p.y * 420, p.z * 90))) > 0.62:   # scratches
            return lit(C[m + "l"], n, ao, True, p)
        return lit(C[m + "l"] if s > 0.72 else (C[m] if s > -0.3 else C[m + "d"]), n, ao, True, p)
    if m == "brass":
        if noise.noise(p * 55) > 0.52:
            return lit(C["brassd"], n, ao, p=p)
        return lit(C["brassl"] if s > 0.5 else (C["brass"] if s > -0.25 else C["brassd"]), n, ao, True, p)
    if m in ("leather", "canvas"):   # wound on: turns with a dark seam between them
        w = 0.020 if m == "leather" else 0.024
        t = ((along + 0.35 * (p.x + p.z)) / w) % 1.0
        if t < 0.13:
            return C["ink"] if m == "leather" else C["canvasd"] * 0.6
        c = C[m + "l"] if t < 0.36 and s > -0.2 else (C[m + "d"] if t > 0.86 else C[m])
        if m == "canvas" and (int(p.x * 900) + int(p.y * 900) + int(p.z * 900)) % 2:
            c = c * 0.92
        return lit(c, n, ao, p=p, grime=0.16)
    if m == "glass":
        return C["glassl"] if (p.x * 0.7 + p.z - 0.132 * BIG) > 0.004 else C["glass"]
    return C["ink"]


sheet = [None] * (PX * PX)
for name, o in built.items():
    me = o.data
    fk = {}
    for f in me.polygons:
        for k in f.edge_keys:
            fk.setdefault(k, []).append(f)
    pts = []
    for (a, b), fs in fk.items():
        if len(fs) == 2 and fs[0].normal.dot(fs[1].normal) < 0.72 and fs[0].area + fs[1].area > 4e-5:
            va, vb = me.vertices[a].co, me.vertices[b].co
            if (vb - va).length < 0.008:
                continue
            k = max(1, int((vb - va).length / 0.0012))
            pts += [va.lerp(vb, i / k) for i in range(k + 1)]
    tree = KDTree(max(1, len(pts)))
    for i, q in enumerate(pts):
        tree.insert(q, i)
    tree.balance()
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [tuple(f.vertices) for f in me.polygons])
    import random
    rnd = random.Random(7)
    dirs = [Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized() for _ in range(28)]
    around = {}

    def open_sky(p, n):   # how much of the way out is open within a hand's breadth
        key = (round(p.x * 300), round(p.y * 300), round(p.z * 300), round(n.x * 2), round(n.y * 2), round(n.z * 2))
        if key not in around:
            ds = [d if d.dot(n) > 0 else -d for d in dirs]
            around[key] = 1 - sum(1 for d in ds if bvh.ray_cast(p + n * 0.0015, d, 0.05)[0] is not None) / len(ds)
        return around[key]
    uv = me.uv_layers.active.data
    names = [m.name for m in me.materials]
    normals = me.corner_normals
    texels = 0
    for f in me.polygons:
        a, b, c = [Vector((uv[l].uv.x * PX, uv[l].uv.y * PX)) for l in f.loop_indices]
        d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y)
        if abs(d) < 1e-9:
            continue
        vs = [me.vertices[i].co for i in f.vertices]
        ns = [normals[l].vector for l in f.loop_indices]
        m = names[f.material_index]
        for ty in range(max(0, int(min(a.y, b.y, c.y)) - 1), min(PX, int(max(a.y, b.y, c.y)) + 2)):
            for tx in range(max(0, int(min(a.x, b.x, c.x)) - 1), min(PX, int(max(a.x, b.x, c.x)) + 2)):
                ux, uy = tx + 0.5, ty + 0.5
                l1 = ((b.y - c.y) * (ux - c.x) + (c.x - b.x) * (uy - c.y)) / d
                l2 = ((c.y - a.y) * (ux - c.x) + (a.x - c.x) * (uy - c.y)) / d
                l3 = 1 - l1 - l2
                t = ty * PX + tx
                inside = min(l1, l2, l3) >= 0
                if not inside and (min(l1, l2, l3) < -0.6 or sheet[t] is not None):
                    continue
                p = vs[0] * l1 + vs[1] * l2 + vs[2] * l3
                n = (ns[0] * l1 + ns[1] * l2 + ns[2] * l3).normalized()
                sheet[t] = paint(m, p, n, open_sky(p, n), tree.find(p)[2] if pts else 1.0)
                texels += inside
    zs = [-v.co.y for v in me.vertices]
    print(f"WEAPON {name} {len(me.polygons)} triangles, {texels} texels, {max(zs) - min(zs):.2f} m long", flush=True)

todo = [t for t in range(PX * PX) if sheet[t] is None]
for _ in range(4):   # past each island's edge
    grow = {}
    for t in todo:
        if sheet[t] is None:
            for q in (t - 1, t + 1, t - PX, t + PX):
                if 0 <= q < PX * PX and sheet[q] is not None:
                    grow[t] = sheet[q]
                    break
    for t, c in grow.items():
        sheet[t] = c
BAYER = (0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5)   # PSX ordered dither, then 15-bit colour
px = np.ones((PX * PX, 4), np.float32)
for t, c in enumerate(sheet):
    dz = (BAYER[(t // PX % 4) * 4 + t % 4] / 16 - 0.47) / 31
    px[t, :3] = [0.1, 0.1, 0.1] if c is None else [round(max(0.0, min(1.0, c[k] + dz)) * 31) / 31 for k in range(3)]
img = bpy.data.images.new("armoury", PX, PX, alpha=False)
img.pixels.foreach_set(px.reshape(-1))
img.update()
img.pack()
m = bpy.data.materials.new("armoury")
m.use_nodes = True
bsdf = m.node_tree.nodes["Principled BSDF"]
bsdf.inputs["Roughness"].default_value = 1.0
tn = m.node_tree.nodes.new("ShaderNodeTexImage")
tn.image = img
tn.interpolation = 'Closest'
m.node_tree.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
for o in built.values():
    o.data.materials.clear()
    o.data.materials.append(m)
    for f in o.data.polygons:
        f.material_index = 0
os.makedirs(os.path.dirname(os.path.abspath(OUT)), exist_ok=True)
bpy.ops.object.select_all(action='DESELECT')
for o in built.values():
    o.select_set(True)
bpy.ops.export_scene.gltf(filepath=os.path.abspath(OUT), export_format='GLB', export_yup=True, use_selection=True, export_extras=True)
sys.path.insert(0, HERE)
import pack_glb  # noqa: E402
import subprocess  # noqa: E402
subprocess.run([sys.executable, pack_glb.__file__, os.path.abspath(OUT)], check=True)
print(f"wrote {os.path.abspath(OUT)}, {os.path.getsize(OUT) // 1024} KB")
