#!/usr/bin/env python3
"""Builds the weapons a figure can be given in play (docs/art-pipeline.md, "Weapons"): one file and one sheet of texture for
the guns, one for the blades, one for shields and grenades, one for the straps and holsters they are worn in; one mesh node a weapon, in the figures' painted PSX look.

    /path/to/python-with-bpy tools/art/make_weapons.py [guns|blades|others|straps|court|praetor|observer|sultanate|sister|gavel|yuzbasi|sapper|janissary|bull|assassin|alchemist|biologist|faris|cult|plague-knight ...] [--out folder] [--px 2048]

The shapes are in weapon_shapes.py. What the page needs to know is written on each node (glTF extras).
"""
import math
import os
import sys

GROUPS = {"guns": "armoury", "blades": "blades", "others": "shields", "straps": "straps", "court": "court", "praetor": "praetor", "observer": "observer", "sultanate": "sultanate", "sister": "sister", "gavel": "gavel", "yuzbasi": "yuzbasi", "sapper": "sapper", "janissary": "round-shield", "bull": "brazen-bull", "assassin": "assassin", "alchemist": "alchemist", "biologist": "biologist", "faris": "faris", "cult": "cult", "plague-knight": "plague-knight"}   # the group, its file
asked = [a for a in sys.argv[1:] if a in GROUPS] or list(GROUPS)
if len(asked) > 1:   # one process each: they paint side by side
    import subprocess
    rest = [a for a in sys.argv[1:] if a not in GROUPS]
    sys.exit(max(p.wait() for p in [subprocess.Popen([sys.executable, os.path.abspath(__file__), g, *rest]) for g in asked]))

import bpy
import numpy as np
from mathutils import Vector, noise
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
FOLDER = sys.argv[sys.argv.index("--out") + 1] if "--out" in sys.argv else os.path.join(HERE, "..", "..", "client", "assets", "weapons")
OUT = os.path.join(FOLDER, GROUPS[asked[0]] + ".glb")
PX = int(sys.argv[sys.argv.index("--px") + 1]) if "--px" in sys.argv else {"others": 1024, "straps": 256, "praetor": 512, "sister": 256, "observer": 256, "gavel": 512, "yuzbasi": 512, "sapper": 512, "janissary": 512, "bull": 1024, "plague-knight": 1024, "assassin": 256, "alchemist": 512, "biologist": 256, "faris": 1024}.get(asked[0], 2048)

bpy.ops.wm.read_factory_settings(use_empty=True)
import weapon_straps  # noqa: E402
import weapon_shapes as ws  # noqa: E402  (after the scene is empty: it draws into it)
import weapons_court  # noqa: E402
import weapons_observer  # noqa: E402
import weapons_biologist  # noqa: E402
import weapons_sultanate  # noqa: E402
import weapons_pilgrims  # noqa: E402
import weapons_pilgrims_gavel  # noqa: E402
import weapons_yuzbasi  # noqa: E402
import weapons_brazen_bull  # noqa: E402
import weapons_alchemist  # noqa: E402
import weapons_faris  # noqa: E402
import weapons_cult  # noqa: E402
import weapons_cult_plague_knight  # noqa: E402

BIG = ws.BIG

# The figures' colours (make_figures.py: WW1, KIT), lifted as there for the game's dim light.
HEX = dict(wood="4f3a26", woodd="35261a", woodl="6a4e32", steel="3b3c3a", steell="6b6e6d", steeld="232424", iron="4b4c4d", ironl="7a7c7c",
           irond="2c2d2e", rust="5e3a22", rustd="3e2617", brass="7a6533", brassl="b89d58", brassd="4a3b1c", leather="3e2d1f", leatherl="5e4632",
           leatherd="261b12", canvas="7e7250", canvasl="a09369", canvasd="4e4632", glass="1a2630", glassl="6f93a3", ink="14120e", mud="3a3125",
           blood="4a1510", cloth="5b241c", clothl="7d3a2c", clothd="35130f", field="22463f", fieldl="3a6a5e", fieldd="12262a", bone="b7a985", bonel="d8cca8", boned="7c6f52", parch="b7a985", parchl="d8cca8", parchd="7c6f52",
           ember="d8641c", emberl="ffc05a", emberd="7a2210", plate="4d5238", platel="6f7552", plated="2f3322", bottle="33452e", bottlel="6e8a5c", bottled="1c2919", black="100e0c", sack="7e7250",
           scale="2c3430", scalel="55665a", scaled="141816", venom="4c7a24", venoml="b4e04a", venomd="24400f", stone="6e6756", stonel="8f8872", stoned="4a4539", ghost="8fc4d8", ghostl="e2f6ff", horn="2a2426", hornl="5a4c4a", hornd="141012",
           blade="6c6f6e", bladel="a9aba6", bladed="464948", bright="868b8a", brightl="b9bebb", brightd="565b5c",
           gleam="a3a8a9", gleaml="e6eaea", gleamd="6d7375")
HEX |= weapons_cult.HEX
C = {k: Vector(tuple(min(1.0, int(h[i:i + 2], 16) / 255 * 1.25) for i in (0, 2, 4))) for k, h in HEX.items()}

# ---- built, laid out on one sheet ----
built = {}
for name, make in {"alchemist": weapons_alchemist.ALCHEMIST, "guns": ws.GUNS, "blades": ws.BLADES, "others": ws.OTHERS, "straps": weapon_straps.STRAPS, "court": weapons_court.COURT, "praetor": weapons_court.PRAETOR, "observer": weapons_observer.SPEAR, "sultanate": weapons_sultanate.SHAPES, "sister": weapons_pilgrims.SISTER, "gavel": weapons_pilgrims_gavel.GAVEL, "yuzbasi": weapons_yuzbasi.SHAPES, "sapper": weapons_sultanate.SAPPER, "janissary": weapons_sultanate.JANISSARY, "bull": weapons_brazen_bull.SHAPES, "assassin": weapons_sultanate.ASSASSIN, "biologist": weapons_biologist.GLAIVE, "faris": weapons_faris.SHAPES, "cult": weapons_cult.CULT, "plague-knight": weapons_cult_plague_knight.SHAPES}[asked[0]].items():
    ws.PARTS.clear()
    extras = make()
    bpy.ops.object.select_all(action='DESELECT')
    for o in ws.PARTS:
        o.select_set(True)
    bpy.context.view_layer.objects.active = ws.PARTS[0]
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
bpy.ops.uv.pack_islands(rotate=True, margin_method='FRACTION', margin=3 / PX, shape_method='CONCAVE')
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
    own = weapons_cult.paint(m, p, n, ao, C, lit, s)
    if own is not None:
        return own
    if m == "ember":   # it lights itself: hot in the hollows, crusted on the outside
        g = noise.noise(p * 70) + 0.5 * noise.noise(p * 180)
        return C["emberl"] if g > 0.22 else (C["ember"] if g > -0.28 else C["emberd"])
    if m == "black":
        return C["black"]
    if m in ("hide", "hided"):   # plain leather, rubbed pale where it bends
        c = C["leatherl"] if m == "hide" else C["leather"]
        return lit(c.lerp(C["woodl"], 0.4) if edge < 0.003 else (C["leather"] if noise.noise(p * 60) > 0.35 else c), n, ao, p=p, grime=0.12)
    if m == "ghost":   # a cold light
        return C["ghostl"] if noise.noise(p * 90) > -0.1 else C["ghost"]
    if m == "venom":   # lit from within, bubbles in it
        g = noise.noise(p * 55) + 0.4 * noise.noise(p * 160)
        return C["venoml"] if g > 0.25 or n.dot(Vector((-0.5, -0.2, 0.84))) > 0.9 else (C["venom"] if g > -0.3 else C["venomd"])
    if m == "scale":   # rows of scales, each lit on its upper edge, brass flecks in a diamond down the back
        u, v = along / 0.0085, math.atan2(p.z - 0.05, p.x) * 3.4
        r = math.floor(u)
        q = (v + 0.5 * (r % 2)) % 1.0 - 0.5
        h = u - r
        if abs(q) > 0.40 - 0.25 * h or h < 0.14:
            return C["scaled"]
        if abs(((along / 0.075) % 1.0) - 0.5) + abs(q) * 0.25 < 0.17:
            return lit(C["brass"], n, ao, True, p)
        return lit(C["scalel"] if h > 0.62 and s > -0.3 else C["scale"], n, ao, True, p)
    if m == "horn":   # ridged across, polished along the middle
        g = math.sin(p.z * 520 + 2.5 * noise.noise(p * 30))
        return lit(C["hornd"] if g < -0.55 else (C["hornl"] if s > 0.35 and g > 0 else C["horn"]), n, ao, True, p)
    if m == "blood":
        return C["blood"]
    if m == "gore":   # a butcher's blade: blood run back from its end over ground steel
        if edge < 0.004:
            return lit(C["bladel"], n, 1.0, True, p)
        g = noise.noise(Vector((p.x * 16, p.y * 9, p.z * 26))) + 0.4 * noise.noise(p * 60)
        if g > 1.25 - along * 1.6:
            return lit(C["blood"] if g < 1.55 - along * 1.6 else C["clothd"], n, ao, True, p)
        return lit(C["bladel"].lerp(C["blade"], 0.25) if noise.noise(p * 34) > -0.1 else C["bladel"].lerp(C["blade"], 0.6), n, ao, True, p)
    if m == "blade":   # ground bright along the edge, dull and marked behind it
        if edge < 0.0032:
            return lit(C["bladel"], n, 1.0, True, p)
        if noise.noise(Vector((p.x * 60, p.y * 60, p.z * 60))) > 0.52:
            return lit(C["rust"].lerp(C["blade"], 0.45), n, ao, p=p)
        if noise.noise(Vector((p.x * 90, p.y * 30, p.z * 400))) > 0.55:
            return lit(C["bladel"].lerp(C["blade"], 0.5), n, ao, True, p)
        return lit(C["blade"] if s > -0.35 else C["bladed"].lerp(C["blade"], 0.4), n, ao, True, p)
    if m == "bright":   # polished steel
        return lit(C["brightl"] if s > 0.45 else (C["bright"] if s > -0.75 else C["brightd"]), n, 1.0, True, p) * (1.2 if s < 0 else 1.0)
    if m == "gleam":   # gleaming: pale all over, white along the edge
        if edge < 0.0045:
            return lit(C["gleaml"], n, 1.0, True, p)
        return lit(C["gleam"] if s > -0.35 else C["gleamd"].lerp(C["gleam"], 0.5), n, ao, True, p)
    if m == "honed":   # steel kept bright all over, brightest at the edge
        return lit(C["bladel"] if edge < 0.010 or s > 0.3 else C["bladel"].lerp(C["blade"], 0.35), n, 1.0, True, p)
    if m == "sack":
        c = C["canvasl"] if s > 0.6 else (C["canvas"] if s > -0.4 else C["canvasd"])
        return lit(c * (0.90 if (int(p.x * 700) + int(p.y * 700) + int(p.z * 700)) % 2 else 1.0), n, ao, p=p, grime=0.20)
    if edge < 0.0011 and m not in ("glass", "canvas", "cloth", "scale", "horn"):   # a worn edge catches the light on top, an ink line under
        return lit(C[{"woodd": "wood", "irond": "iron", "plate": "steell"}.get(m, m + "l")], n, 1.0, True, p) if s > -0.1 else C["ink"]
    if m in ("wood", "woodd"):
        g = math.sin(noise.noise(Vector((p.x * 60, p.y * 7, p.z * 60))) * 8.0 + p.z * 90)
        a, b, d = ("woodl", "wood", "woodd") if m == "wood" else ("wood", "woodd", "ink")
        c = C[d] if g > 0.82 else (C[a] if g < -0.75 or s > 0.7 else C[b])
        return lit(c, n, ao, p=p, grime=0.08)
    if m == "irond":   # blackened, scaled by the fire
        g = noise.noise(p * 60)
        return lit(C["steeld"] if g < 0.25 else C["irond"], n, ao, True, p)
    if m == "plate":   # painted sheet, chipped to bare steel, streaked with rust from the top down
        if noise.noise(Vector((p.x * 45, p.y * 45, p.z * 45))) > 0.44:
            return lit(C["steel"] if noise.noise(p * 130) > -0.1 else C["rust"], n, ao, True, p)
        if noise.noise(Vector((p.x * 80, p.y * 80, p.z * 5))) > 0.50:
            return lit(C["rustd"].lerp(C["plate"], 0.45), n, ao, p=p)
        return lit(C["platel"] if s > 0.6 else (C["plate"] if s > -0.35 else C["plated"]), n, ao, p=p, grime=0.14)
    if m == "stone":   # dressed blocks, mortar between, chipped and mossy
        r = math.floor(p.z / 0.085)
        u, v = (p.x / 0.13 + 0.5 * (r % 2)) % 1.0, (p.z / 0.085) % 1.0
        if u < 0.05 or v < 0.07:
            return lit(C["stoned"] * 0.6, n, ao, p=p)
        g = noise.noise(p * 38) + 0.5 * noise.noise(p * 120)
        if edge < 0.004 and s > -0.2:
            return lit(C["stonel"], n, 1.0, p=p)
        return lit(C["stoned"] if g > 0.42 else (C["bottle"].lerp(C["stone"], 0.55) if noise.noise(p * 14) > 0.4 else (C["stonel"] if s > 0.6 or g < -0.45 else C["stone"])), n, ao, p=p, grime=0.10)
    if m == "parch":   # pale oiled hide: broad soft stains, grubby toward its edge
        g = noise.noise(p * 9.0) + 0.3 * noise.noise(p * 24.0)
        c = C["bone"].lerp(C["boned"], max(0.0, min(1.0, 0.35 + 0.8 * g)))
        return lit(c * (0.80 if ao < 0.55 else 1.0), n, 1.0, p=p)
    if m == "bone":
        g = noise.noise(Vector((p.x * 50, p.y * 16, p.z * 50)))
        return lit(C["boned"] if g > 0.34 or ao < 0.5 else (C["bonel"] if s > 0.5 else C["bone"]), n, ao, p=p)
    if m == "field":
        return lit(C["fieldd"] if noise.noise(p * Vector((60, 22, 14))) > 0.52 else (C["fieldl"] if s > 0.7 else (C["field"] if s > -0.3 else C["fieldd"])), n, ao, p=p)
    if m == "cloth":   # paint or dyed cloth: flat colour, dulled and stained
        g = noise.noise(p * 40)
        return lit(C["clothd"] if g > 0.42 else (C["clothl"] if s > 0.6 and g < 0.1 else C["cloth"]), n, ao, p=p, grime=0.10)
    if m == "bottle":
        return C["bottlel"] if n.dot(Vector((-0.5, -0.2, 0.84))) > 0.86 else lit(C["bottle"] if s > -0.2 else C["bottled"], n, ao, p=p)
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
        return C["glassl"] if (n.z > 0.5 or noise.noise(Vector((p.x * 30 + p.z * 30, 0, 0))) > 0.18) else C["glass"]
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
img = bpy.data.images.new("weapons", PX, PX, alpha=False)
img.pixels.foreach_set(px.reshape(-1))
img.update()
img.pack()
m = bpy.data.materials.new("weapons")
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
