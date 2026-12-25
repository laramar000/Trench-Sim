"""The shapes of the weapons (make_weapons.py builds and paints them): original designs, in the figures' chunky PSX manner.

Each function draws one weapon in metres in its own frame: the hand that holds it at the origin, +z the way it points, +y up (an
axe's edge is down, at -y), +x the left side of one who holds it. It returns what the page needs to know: `off` where the
other hand goes, `muzzle` its tip, `slung` the point that sits on the body when it is carried, `hinge` where a chain hangs from.
A shield is held at its grip too: its face looks along +z, its top is +y.
"""
import math

import bpy
from mathutils import Vector

BIG = 1.12   # a little over life size, so a weapon reads from the table's camera
MATS = {}
PARTS = []


def mat(name):
    if name not in MATS:
        MATS[name] = bpy.data.materials.new(name)
    return MATS[name]


def B(p):  # the weapon's frame to Blender's (exported y up: x, z, -y)
    return Vector((p[0], -p[2], p[1]))



def mesh(verts, faces, m, smooth=True):
    me = bpy.data.meshes.new("part")
    me.from_pydata([B(Vector(v) * BIG) for v in verts], [], faces)
    me.materials.append(mat(m))
    o = bpy.data.objects.new("part", me)
    bpy.context.scene.collection.objects.link(o)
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


# -- parts the guns share --
def guard(z=0.0, y=-0.010, long=0.070, deep=0.026):   # a trigger guard
    profile([(z - 0.012, y), (z - 0.002, y - deep + 0.002), (z + long - 0.014, y - deep), (z + long, y), (z + long - 0.008, y), (z + long - 0.018, y - deep + 0.006), (z + 0.002, y - deep + 0.007), (z - 0.004, y)], 0.005, "steel")


def band(z, y, hw, hh, m="iron", w=0.009, square=0.35):
    loft([(z - w, y, hw, hh), (z + w, y, hw, hh)], m, n=8, square=square)


def barrel(z0, z1, y, r0, r1, m="steel", n=8):
    loft([(z0, y, r0, r0), (z1, y, r1, r1)], m, n=n)


def bolt(z, y):   # a bolt and its handle, down the right side
    tube((0, y, z - 0.045), (0, y, z), 0.0105, "steel", n=6)
    tube((-0.012, y, z + 0.004), (-0.050, y - 0.020, z - 0.004), 0.0062, "steel", n=5)
    loft([(z - 0.014, y - 0.024, 0.005, 0.005, -0.054), (z - 0.003, y - 0.024, 0.0105, 0.0105, -0.054), (z + 0.008, y - 0.024, 0.005, 0.005, -0.054)], "steel", n=6)


def bead(z, y, h=0.014):   # a front sight
    profile([(z - 0.012, y), (z + 0.008, y), (z + 0.004, y + h), (z - 0.004, y + h)], 0.0024, "steel")


def stock(fore, m="wood", butt=-0.40, drop=0.030, deep=0.058, thick=1.0):   # butt, wrist and fore-end in one
    t = thick
    loft([(butt, -drop, 0.019 * t, deep * 0.92), (butt + 0.02, -drop + 0.001, 0.022 * t, deep), (butt * 0.5, -drop * 0.25, 0.021 * t, deep * 0.72), (-0.09, 0.010, 0.0180 * t, 0.028), (-0.03, 0.008, 0.0175 * t, 0.025),
          (0.03, 0.022, 0.021 * t, 0.027), (0.12, 0.026, 0.023 * t, 0.029), (fore * 0.62, 0.029, 0.021 * t, 0.024), (fore - 0.03, 0.033, 0.0175 * t, 0.020), (fore, 0.036, 0.013 * t, 0.015)], m, n=8, square=0.35)
    loft([(butt - 0.013, -drop, 0.020 * t, deep * 0.95), (butt + 0.006, -drop, 0.0235 * t, deep * 1.02)], "iron", n=8, square=0.35)


def grip(z=-0.012, y=0.005, m="woodd", long=0.10):   # a pistol grip
    profile([(z + 0.034, y), (z - 0.030, y + 0.004), (z - 0.052, y - long * 0.92), (z - 0.006, y - long), (z + 0.010, y - 0.035)], 0.0125, m)


def link(p, q, k, r=0.0060, m="iron"):   # one link of a chain, every other turned
    a, b = Vector(p), Vector(q)
    d = (b - a).normalized()
    u = d.cross(Vector((0, 1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0))).normalized()
    v = d.cross(u)
    s, t = (u, v) if k % 2 else (v, u)
    e = (b - a).length * 0.10
    verts = [c + s * (i * w) + t * (j * r * 0.45) for c, w in ((a - d * e, r * 0.75), (a.lerp(b, 0.25), r * 1.5), (a.lerp(b, 0.75), r * 1.5), (b + d * e, r * 0.75)) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    faces = [(n * 4 + i, n * 4 + (i + 1) % 4, n * 4 + 4 + (i + 1) % 4, n * 4 + 4 + i) for n in range(3) for i in range(4)]
    mesh(verts, faces + [(0, 1, 2, 3), (12, 13, 14, 15)], m)


def chain(points, r=0.0060, step=0.030, m="iron"):
    pts = [Vector(p) for p in points]
    k = 0
    for a, b in zip(pts, pts[1:]):
        n = max(1, round((b - a).length / step))
        for i in range(n):
            link(a.lerp(b, i / n), a.lerp(b, (i + 1) / n), k, r, m)
            k += 1


def ball(c, r, m, n=8, spikes=0, long=0.03, tip="steel"):
    c = Vector(c)
    loft([(c.z - r, c.y, r * 0.35, r * 0.35, c.x), (c.z - r * 0.6, c.y, r * 0.82, r * 0.82, c.x), (c.z, c.y, r, r, c.x), (c.z + r * 0.6, c.y, r * 0.82, r * 0.82, c.x), (c.z + r, c.y, r * 0.35, r * 0.35, c.x)], m, n=n)
    for i in range(spikes):
        t = math.acos(1 - 2 * (i + 0.5) / spikes)
        a = i * 2.39996
        d = Vector((math.sin(t) * math.cos(a), math.sin(t) * math.sin(a), math.cos(t)))
        tube(c + d * r * 0.85, c + d * (r + long), r * 0.24, tip, n=4, r1=0.0012)


def blade(ribs, m="blade", half=0.006, x=0.0):
    """A blade of diamond section through ribs (z, y of its back, y of its edge)."""
    verts, faces = [], []
    for z, top, low in ribs:
        k = min(1.0, abs(top - low) / 0.03)
        verts += [(x, top, z), (x + half * k, (top + low) / 2, z), (x, low, z), (x - half * k, (top + low) / 2, z)]
    for j in range(len(ribs) - 1):
        for i in range(4):
            faces.append((j * 4 + i, j * 4 + (i + 1) % 4, (j + 1) * 4 + (i + 1) % 4, (j + 1) * 4 + i))
    n = (len(ribs) - 1) * 4
    return mesh(verts, faces + [(0, 1, 2, 3), (n, n + 1, n + 2, n + 3)], m, smooth=False)


def haft(z0, z1, r, m="wood", n=8, foot=True):   # a pole, its foot shod in iron
    loft([(z0, 0, r * 0.92, r * 0.92), ((z0 + z1) / 2, 0, r, r), (z1, 0, r * 0.95, r * 0.95)], m, n=n)
    if foot:
        loft([(z0 - 0.030, 0, r * 0.5, r * 0.5), (z0 - 0.018, 0, r * 1.18, r * 1.18), (z0 + 0.035, 0, r * 1.12, r * 1.12)], "iron", n=n)


def wrap(z0, z1, r, m="leather", n=8):
    loft([(z0, 0, r * 0.9, r * 0.9), (z0 + 0.010, 0, r, r), (z1 - 0.010, 0, r, r), (z1, 0, r * 0.9, r * 0.9)], m, n=n)


# -- guns --
def bolt_action_rifle():
    # The line's rifle: one long stock almost to the muzzle, two bands, a turned-down bolt, a bare inch of barrel with its lug.
    stock(0.60)
    loft([(0.17, 0.050, 0.015, 0.013), (0.19, 0.056, 0.0175, 0.016), (0.55, 0.054, 0.0145, 0.013), (0.565, 0.050, 0.012, 0.010)], "wood", n=6)   # the handguard
    loft([(-0.035, 0.040, 0.015, 0.013), (-0.01, 0.047, 0.0185, 0.0195), (0.14, 0.049, 0.0185, 0.0195), (0.175, 0.049, 0.016, 0.016)], "steel", n=8)
    barrel(0.17, 0.755, 0.049, 0.0125, 0.0088)
    bolt(-0.005, 0.050)
    box((0, -0.010, 0.095), (0.024, 0.036, 0.070), "steel")
    guard()
    for z in (0.33, 0.575):
        band(z, 0.042, 0.0215, 0.0285)
    band(0.735, 0.046, 0.0115, 0.0145, w=0.012)
    bead(0.735, 0.058)
    profile([(0.155, 0.066), (0.215, 0.066), (0.210, 0.075), (0.160, 0.082)], 0.0065, "steel")   # the rear sight's leaf
    return dict(off=(0, 0.022, 0.330), muzzle=(0, 0.049, 0.755), slung=(0, 0.02, 0.05), lug=(0, 0.030, 0.735))


def semi_automatic_rifle():
    # A self-loader: a square steel body with a cocking slide, a stubby magazine, a ribbed wooden grip, a gas tube over the barrel.
    loft([(-0.385, -0.026, 0.019, 0.054), (-0.365, -0.025, 0.022, 0.058), (-0.20, -0.004, 0.021, 0.040), (-0.085, 0.012, 0.0185, 0.027), (-0.02, 0.012, 0.0185, 0.027), (0.05, 0.020, 0.020, 0.024)], "wood", n=8, square=0.35)
    loft([(-0.400, -0.026, 0.020, 0.056), (-0.380, -0.026, 0.0235, 0.0595)], "iron", n=8, square=0.35)
    loft([(-0.055, 0.038, 0.016, 0.018), (-0.035, 0.042, 0.021, 0.028), (0.235, 0.042, 0.021, 0.028), (0.250, 0.042, 0.018, 0.022)], "steel", n=8, square=0.85, smooth=False)
    box((-0.024, 0.052, 0.095), (0.010, 0.012, 0.070), "iron")
    tube((-0.026, 0.052, 0.055), (-0.052, 0.052, 0.050), 0.0060, "steel", n=5)                              # the cocking handle
    profile([(0.095, 0.020), (0.170, 0.020), (0.178, -0.070), (0.108, -0.074)], 0.0125, "steel")            # the magazine
    guard(long=0.082)
    loft([(0.245, 0.032, 0.021, 0.023), (0.26, 0.032, 0.0235, 0.026), (0.47, 0.034, 0.0215, 0.023), (0.485, 0.035, 0.018, 0.018)], "wood", n=8, square=0.35)
    for z in (0.29, 0.33, 0.37, 0.41, 0.45):
        band(z, 0.033, 0.0245, 0.0268, "woodd", w=0.006)
    barrel(0.24, 0.735, 0.046, 0.0125, 0.0092)
    barrel(0.47, 0.660, 0.066, 0.0075, 0.0075, n=6)
    band(0.655, 0.056, 0.0125, 0.0215, "steel", w=0.013)
    loft([(0.728, 0.046, 0.0125, 0.0125), (0.790, 0.046, 0.0140, 0.0140)], "iron", n=8)
    bead(0.660, 0.074)
    box((0, 0.076, 0.205), (0.016, 0.014, 0.030), "steel")
    return dict(off=(0, 0.018, 0.350), muzzle=(0, 0.046, 0.790), slung=(0, 0.02, 0.05), lug=(0, 0.028, 0.735))


def automatic_rifle():
    # A walking-fire gun: a deep steel body, a long curved magazine below, a finned barrel, legs folded beside it, a pistol grip.
    loft([(-0.375, -0.022, 0.020, 0.056), (-0.355, -0.020, 0.024, 0.060), (-0.22, 0.006, 0.022, 0.040), (-0.10, 0.026, 0.020, 0.028), (-0.05, 0.030, 0.019, 0.026)], "wood", n=8, square=0.45)
    loft([(-0.390, -0.022, 0.021, 0.058), (-0.370, -0.022, 0.0255, 0.0615)], "iron", n=8, square=0.45)
    loft([(-0.070, 0.034, 0.018, 0.024), (-0.050, 0.040, 0.0245, 0.036), (0.245, 0.040, 0.0245, 0.036), (0.265, 0.042, 0.020, 0.026)], "steel", n=8, square=0.9, smooth=False)
    grip()
    guard(0.022, 0.004, 0.058)
    profile([(0.105, 0.012), (0.175, 0.012), (0.188, -0.065), (0.212, -0.135), (0.150, -0.152), (0.118, -0.075)], 0.0145, "steel")
    box((-0.028, 0.050, 0.10), (0.010, 0.016, 0.095), "iron")
    tube((-0.018, 0.060, 0.19), (-0.056, 0.060, 0.19), 0.0070, "steel", n=5)
    loft([(0.255, 0.034, 0.024, 0.026), (0.275, 0.034, 0.028, 0.031), (0.420, 0.034, 0.026, 0.028), (0.440, 0.036, 0.021, 0.021)], "wood", n=8, square=0.45)
    barrel(0.26, 0.80, 0.048, 0.0140, 0.0105)
    for z in (0.465, 0.495, 0.525, 0.555):
        loft([(z - 0.005, 0.048, 0.0215, 0.0215), (z + 0.005, 0.048, 0.0215, 0.0215)], "steel", n=8)
    loft([(0.790, 0.048, 0.0125, 0.0125), (0.805, 0.048, 0.0180, 0.0180), (0.865, 0.048, 0.0155, 0.0155)], "iron", n=8)
    for s in (-1, 1):
        tube((s * 0.014, 0.034, 0.770), (s * 0.024, 0.010, 0.470), 0.0060, "iron", n=5)
        tube((s * 0.024, 0.010, 0.490), (s * 0.026, 0.006, 0.455), 0.0100, "iron", n=5)
    band(0.765, 0.044, 0.0185, 0.0185, w=0.012, square=0)
    bead(0.745, 0.058)
    box((0, 0.082, 0.02), (0.018, 0.016, 0.040), "steel")
    return dict(off=(0, 0.012, 0.345), muzzle=(0, 0.048, 0.865), slung=(0, 0.03, 0.05), lug=(0, 0.028, 0.780))


def submachine_gun():
    # A trench sweeper: a short wooden stock, a barrel in a pierced jacket, a snail drum out to the left.
    stock(0.215, butt=-0.34, drop=0.024, deep=0.052, thick=1.02)
    loft([(-0.045, 0.050, 0.014, 0.014), (-0.035, 0.050, 0.0195, 0.0195), (0.215, 0.050, 0.0195, 0.0195), (0.225, 0.050, 0.0215, 0.0215), (0.240, 0.050, 0.0215, 0.0215)], "steel", n=10)
    loft([(0.235, 0.050, 0.0205, 0.0205), (0.415, 0.050, 0.0205, 0.0205), (0.425, 0.050, 0.0130, 0.0130)], "steel", n=8)
    for z in (0.262, 0.302, 0.342, 0.382):   # its holes
        for a in range(8):
            t = 2 * math.pi * a / 8
            box((math.cos(t) * 0.0186, 0.050 + math.sin(t) * 0.0186, z + 0.010 * (a % 2)), (0.0072, 0.0072, 0.020), "black")
    barrel(0.42, 0.450, 0.050, 0.0085, 0.0085)
    tube((0.015, 0.046, 0.130), (0.090, 0.036, 0.130), 0.0145, "steel", n=6)                                  # the drum and its neck
    tube((0.082, 0.022, 0.130), (0.122, 0.018, 0.130), 0.0480, "steel", n=12)
    tube((0.120, 0.018, 0.130), (0.130, 0.017, 0.130), 0.0190, "iron", n=8)
    tube((-0.018, 0.054, 0.055), (-0.048, 0.052, 0.055), 0.0060, "steel", n=5)
    guard()
    bead(0.405, 0.069)
    box((0, 0.074, 0.075), (0.012, 0.014, 0.026), "steel")
    return dict(off=(0, 0.022, 0.185), muzzle=(0, 0.050, 0.450), slung=(0, 0.02, 0.02))


def shotgun():
    # A trench gun: one wide barrel over its tube of shells, a ribbed slide, a heat guard pierced along the top.
    loft([(-0.365, -0.030, 0.020, 0.054), (-0.345, -0.029, 0.023, 0.058), (-0.18, -0.006, 0.021, 0.038), (-0.075, 0.010, 0.0185, 0.026), (-0.02, 0.014, 0.0185, 0.025)], "wood", n=8, square=0.35)
    loft([(-0.380, -0.030, 0.021, 0.056), (-0.360, -0.030, 0.0245, 0.0595)], "leather", n=8, square=0.35)
    loft([(-0.045, 0.024, 0.016, 0.020), (-0.020, 0.036, 0.0215, 0.034), (0.175, 0.038, 0.0215, 0.034), (0.190, 0.038, 0.019, 0.030)], "steel", n=8, square=0.8, smooth=False)
    box((-0.021, 0.046, 0.105), (0.006, 0.022, 0.070), "black")
    barrel(0.185, 0.690, 0.054, 0.0160, 0.0150, n=10)
    barrel(0.185, 0.600, 0.018, 0.0130, 0.0130)
    loft([(0.595, 0.018, 0.0155, 0.0155), (0.620, 0.018, 0.0155, 0.0155)], "iron", n=8)
    loft([(0.275, 0.016, 0.021, 0.020), (0.285, 0.016, 0.026, 0.024), (0.445, 0.016, 0.026, 0.024), (0.455, 0.016, 0.021, 0.020)], "wood", n=8)
    for z in (0.305, 0.335, 0.365, 0.395, 0.425):
        loft([(z - 0.006, 0.016, 0.0285, 0.0265), (z + 0.006, 0.016, 0.0285, 0.0265)], "woodd", n=8)
    box((0, 0.076, 0.440), (0.022, 0.007, 0.330), "steel")
    for z in (0.33, 0.39, 0.45, 0.51, 0.57):
        box((0, 0.0800, z), (0.011, 0.003, 0.034), "black")
    band(0.590, 0.036, 0.0205, 0.0375, w=0.010, square=0.2)
    bead(0.675, 0.068)
    guard(y=0.004)
    return dict(off=(0, 0.016, 0.350), muzzle=(0, 0.054, 0.690), slung=(0, 0.02, 0.05), lug=(0, 0.018, 0.620))


def automatic_shotgun():
    # The same trade, faster: a slab-sided body, a round drum of shells under it, a fat barrel with a cut brake, a steel stock.
    for y0, y1 in ((0.030, 0.012), (0.004, -0.062)):
        tube((0, y0, -0.045), (0, y1, -0.325), 0.0085, "steel", n=6)
    loft([(-0.345, -0.026, 0.017, 0.056), (-0.318, -0.026, 0.019, 0.060)], "leather", n=8, square=0.6)
    loft([(-0.070, 0.026, 0.020, 0.030), (-0.050, 0.034, 0.0265, 0.044), (0.225, 0.034, 0.0265, 0.044), (0.245, 0.036, 0.022, 0.034)], "steel", n=8, square=0.9, smooth=False)
    grip(m="woodd")
    guard(0.022, -0.006, 0.056)
    tube((-0.034, -0.052, 0.150), (0.034, -0.052, 0.150), 0.0660, "steel", n=12)
    for s in (-1, 1):
        tube((s * 0.033, -0.052, 0.150), (s * 0.040, -0.052, 0.150), 0.0480, "iron", n=12)
        tube((s * 0.039, -0.052, 0.150), (s * 0.046, -0.052, 0.150), 0.0140, "brass", n=8)
    barrel(0.24, 0.600, 0.048, 0.0190, 0.0175, n=10)
    loft([(0.590, 0.048, 0.0200, 0.0200), (0.600, 0.048, 0.0255, 0.0255), (0.665, 0.048, 0.0255, 0.0255), (0.675, 0.048, 0.0215, 0.0215)], "iron", n=10)
    for a in range(5):
        t = 2 * math.pi * (a + 0.5) / 5
        box((math.cos(t) * 0.0225, 0.048 + math.sin(t) * 0.0225, 0.632), (0.010, 0.010, 0.036), "black")
    loft([(0.250, 0.018, 0.024, 0.022), (0.262, 0.018, 0.028, 0.026), (0.415, 0.020, 0.027, 0.024), (0.428, 0.022, 0.022, 0.019)], "wood", n=8, square=0.4)
    band(0.44, 0.036, 0.0225, 0.0330, w=0.010, square=0.3)
    tube((0.020, 0.058, 0.120), (0.052, 0.058, 0.120), 0.0070, "steel", n=5)
    box((0, 0.082, 0.04), (0.016, 0.012, 0.050), "steel")
    return dict(off=(0, 0.004, 0.335), muzzle=(0, 0.048, 0.675), slung=(0, 0.03, 0.05), lug=(0, 0.026, 0.58))


def heavy_shotgun():
    # A wall-breaker: two barrels side by side as thick as pipes, bound in brass, a square breech and a short stock.
    loft([(-0.345, -0.032, 0.025, 0.060), (-0.325, -0.030, 0.029, 0.065), (-0.17, -0.004, 0.025, 0.042), (-0.065, 0.014, 0.022, 0.030), (-0.02, 0.018, 0.022, 0.030)], "wood", n=8, square=0.45)
    loft([(-0.362, -0.032, 0.026, 0.062), (-0.340, -0.032, 0.0305, 0.067)], "iron", n=8, square=0.45)
    loft([(-0.050, 0.020, 0.024, 0.024), (-0.020, 0.036, 0.045, 0.040), (0.140, 0.040, 0.050, 0.042), (0.155, 0.044, 0.046, 0.036)], "steel", n=8, square=0.8, smooth=False)
    for s in (-1, 1):
        loft([(0.145, 0.050, 0.0290, 0.0290, s * 0.0255), (0.30, 0.050, 0.0250, 0.0250, s * 0.0255), (0.640, 0.050, 0.0235, 0.0235, s * 0.0255), (0.650, 0.050, 0.0265, 0.0265, s * 0.0255), (0.690, 0.050, 0.0265, 0.0265, s * 0.0255)], "steel", n=10)
        loft([(0.6895, 0.050, 0.0185, 0.0185, s * 0.0255), (0.6925, 0.050, 0.0185, 0.0185, s * 0.0255)], "black", n=10)
        profile([(-0.020, 0.068), (-0.052, 0.090), (-0.040, 0.096), (0.004, 0.076)], 0.0060, "iron").location.x = s * 0.022 * BIG
    for z in (0.225, 0.470):
        band(z, 0.050, 0.0560, 0.0310, "brass", w=0.014, square=0.5)
    loft([(0.245, 0.020, 0.030, 0.022), (0.258, 0.018, 0.037, 0.027), (0.440, 0.020, 0.035, 0.024), (0.452, 0.024, 0.028, 0.018)], "wood", n=8, square=0.4)
    guard(long=0.080, y=0.0)
    return dict(off=(0, 0.004, 0.340), muzzle=(0, 0.050, 0.692), slung=(0, 0.03, 0.05))


def _jezzail(z1, r0, r1, inlay, bands, crook=0.045):   # the hill gun: a thin crooked butt, a very long barrel tied to a slim stock
    loft([(-0.40, -0.075 - crook * 0.6, 0.017, 0.048), (-0.375, -0.072 - crook * 0.5, 0.020, 0.054), (-0.29, -0.050, 0.0185, 0.036), (-0.19, -0.018, 0.0175, 0.026), (-0.10, 0.004, 0.017, 0.022), (-0.02, 0.012, 0.0175, 0.022),
          (0.05, 0.022, 0.0205, 0.026), (0.14, 0.026, 0.0205, 0.026), (z1 * 0.5, 0.030, 0.017, 0.019), (z1 * 0.82, 0.034, 0.013, 0.013)], "woodd", n=8, square=0.3)
    loft([(-0.418, -0.075 - crook * 0.62, 0.018, 0.050), (-0.396, -0.074 - crook * 0.6, 0.0215, 0.056)], inlay, n=8, square=0.3)
    loft([(-0.30, -0.053, 0.0198, 0.0385), (-0.27, -0.044, 0.0198, 0.0360)], inlay, n=8, square=0.3)
    loft([(-0.012, 0.048, r0 * 1.10, r0 * 1.10), (0.10, 0.048, r0 * 1.12, r0 * 1.12), (0.12, 0.048, r0, r0), (z1 - 0.03, 0.048, r1, r1), (z1 - 0.02, 0.048, r1 * 1.35, r1 * 1.35), (z1, 0.048, r1 * 1.35, r1 * 1.35)], "steel", n=8)
    for i in range(bands):
        z = 0.20 + (z1 * 0.80 - 0.20) * i / (bands - 1)
        band(z, 0.041, max(r0, 0.017) * 1.22 - 0.004 * i / bands, 0.0265 - 0.006 * i / bands, inlay, w=0.007, square=0.2)
    flintlock(0.055)
    guard(y=-0.006)


def flintlock(z, side=-1):   # a lock plate, its pan and its cock with the flint in it
    x = side * 0.0225
    box((x, 0.030, z), (0.007, 0.030, 0.110), "steel")
    box((x * 1.30, 0.046, z + 0.026), (0.014, 0.010, 0.026), "iron")
    profile([(z - 0.026, 0.024), (z - 0.012, 0.024), (z - 0.014, 0.050), (z - 0.002, 0.066), (z + 0.012, 0.064), (z + 0.012, 0.074), (z - 0.010, 0.078), (z - 0.026, 0.056)], 0.0050, "steel").location.x = x * 1.45 * BIG
    box((x * 1.45, 0.069, z + 0.017), (0.009, 0.008, 0.012), "bone")
    profile([(z + 0.030, 0.050), (z + 0.040, 0.050), (z + 0.034, 0.080), (z + 0.026, 0.078)], 0.0070, "steel").location.x = x * 1.30 * BIG


def jezzail():
    _jezzail(0.96, 0.0165, 0.0095, "brass", 4)
    wrap_y(0.235, 0.330, 0.036, 0.0235, 0.0260)
    return dict(off=(0, 0.014, 0.300), muzzle=(0, 0.048, 0.96), slung=(0, 0.02, 0.06))


def wrap_y(z0, z1, y, hw, hh, m="canvas"):
    loft([(z0, y, hw * 0.9, hh * 0.9), (z0 + 0.012, y, hw, hh), (z1 - 0.012, y, hw, hh), (z1, y, hw * 0.9, hh * 0.9)], m, n=8, square=0.25)


def masterwork_jezzail():
    # As good as the hill gun is made: bone and brass from butt to muzzle, a flared mouth, a red tassel at the wrist.
    _jezzail(1.02, 0.0175, 0.0105, "brass", 7)
    for z in (-0.235, -0.160, 0.175):
        band(z, {-0.235: -0.032, -0.160: -0.010, 0.175: 0.028}[z], 0.0195 if z < 0 else 0.0215, {-0.235: 0.0315, -0.160: 0.0255, 0.175: 0.0265}[z], "bone", w=0.011, square=0.3)
    loft([(0.985, 0.048, 0.0130, 0.0130), (1.045, 0.048, 0.0220, 0.0220), (1.055, 0.048, 0.0205, 0.0205)], "brass", n=8)
    box((0, 0.078, 0.02), (0.012, 0.022, 0.012), "brass")
    tube((0, -0.020, -0.120), (0.004, -0.055, -0.126), 0.0060, "brass", n=6)
    tube((0.004, -0.052, -0.126), (0.007, -0.120, -0.130), 0.0085, "cloth", n=6, r1=0.0150)
    return dict(off=(0, 0.014, 0.300), muzzle=(0, 0.048, 1.055), slung=(0, 0.02, 0.06))


def siege_jezzail():
    # The one fired off a wall: a barrel like a drainpipe on a deep stock, iron all along, an iron hook below to take the kick.
    stock(0.72, "woodd", butt=-0.40, drop=0.050, deep=0.066, thick=1.35)
    loft([(-0.030, 0.062, 0.030, 0.030), (0.14, 0.062, 0.030, 0.030), (0.16, 0.062, 0.0265, 0.0265), (0.98, 0.062, 0.0205, 0.0205), (0.995, 0.062, 0.0280, 0.0280), (1.05, 0.062, 0.0280, 0.0280)], "steel", n=8)
    loft([(1.0495, 0.062, 0.0165, 0.0165), (1.053, 0.062, 0.0165, 0.0165)], "black", n=8)
    for z in (0.20, 0.37, 0.54, 0.70):
        band(z, 0.048, 0.0325, 0.0430, "iron", w=0.012)
    profile([(0.60, 0.030), (0.66, 0.030), (0.655, -0.030), (0.625, -0.075), (0.600, -0.070), (0.615, -0.030)], 0.0110, "iron")
    flintlock(0.045)
    guard(y=-0.006, long=0.078)
    wrap_y(0.255, 0.330, 0.044, 0.0335, 0.0440, "leather")
    return dict(off=(0, 0.002, 0.295), muzzle=(0, 0.062, 1.053), slung=(0, 0.03, 0.06))


def musket():
    # An old smoothbore: stocked to the muzzle, three brass bands, a ramrod under it, a flint lock.
    stock(0.80, butt=-0.42, drop=0.042)
    loft([(-0.010, 0.050, 0.0175, 0.0175), (0.12, 0.050, 0.0170, 0.0170), (0.88, 0.050, 0.0115, 0.0115), (0.885, 0.050, 0.0135, 0.0135), (0.900, 0.050, 0.0135, 0.0135)], "steel", n=8)
    for z in (0.28, 0.52, 0.77):
        band(z, 0.042, 0.0225 - 0.006 * z, 0.0280 - 0.010 * z, "brass", w=0.010)
    tube((0, 0.014, 0.42), (0, 0.026, 0.86), 0.0045, "steel", n=5)
    flintlock(0.050)
    guard(y=-0.006)
    bead(0.86, 0.061, 0.008)
    return dict(off=(0, 0.020, 0.340), muzzle=(0, 0.050, 0.90), slung=(0, 0.02, 0.05), lug=(0, 0.030, 0.86))


def arquebus():
    # A matchlock out of a cellar: a plank of a stock, an eight-sided barrel, a serpent holding a lit cord that is wound round the wrist.
    loft([(-0.36, -0.045, 0.020, 0.042), (-0.33, -0.043, 0.025, 0.050), (-0.12, 0.000, 0.024, 0.030), (0.0, 0.014, 0.024, 0.027), (0.10, 0.022, 0.025, 0.028), (0.55, 0.026, 0.021, 0.021), (0.57, 0.028, 0.017, 0.016)], "woodd", n=8, square=0.85, smooth=False)
    loft([(-0.030, 0.056, 0.0225, 0.0225), (0.13, 0.056, 0.0225, 0.0225), (0.15, 0.056, 0.0190, 0.0190), (0.72, 0.056, 0.0165, 0.0165), (0.73, 0.056, 0.0215, 0.0215), (0.765, 0.056, 0.0215, 0.0215)], "iron", n=8, smooth=False)
    loft([(0.7645, 0.056, 0.0125, 0.0125), (0.768, 0.056, 0.0125, 0.0125)], "black", n=8)
    for z in (0.22, 0.45):
        band(z, 0.040, 0.0270, 0.0370, "iron", w=0.011)
    profile([(0.075, 0.020), (0.090, 0.022), (0.098, 0.055), (0.080, 0.088), (0.050, 0.094), (0.036, 0.082), (0.046, 0.078), (0.068, 0.078), (0.082, 0.052)], 0.0050, "iron").location.x = -0.0270 * BIG
    tube((-0.0270, 0.090, 0.040), (-0.0290, 0.080, 0.012), 0.0060, "canvas", n=5)
    tube((-0.0290, 0.081, 0.013), (-0.0290, 0.077, 0.002), 0.0068, "ember", n=5)
    wrap_y(-0.115, -0.055, 0.004, 0.0275, 0.0335)
    guard(y=-0.006)
    return dict(off=(0, 0.010, 0.300), muzzle=(0, 0.056, 0.768), slung=(0, 0.02, 0.05))


def blunderbuss():
    # A short thunderer: a brass bell of a barrel, a fat stock, a flint lock.
    stock(0.300, butt=-0.34, drop=0.038, deep=0.056, thick=1.2)
    loft([(-0.015, 0.052, 0.0240, 0.0240), (0.10, 0.052, 0.0235, 0.0235), (0.12, 0.052, 0.0200, 0.0200), (0.32, 0.052, 0.0215, 0.0215), (0.42, 0.052, 0.0300, 0.0300), (0.475, 0.052, 0.0480, 0.0480), (0.488, 0.052, 0.0480, 0.0480)], "brass", n=10)
    loft([(0.4875, 0.052, 0.0390, 0.0390), (0.4915, 0.052, 0.0390, 0.0390)], "black", n=10)
    for z in (0.125, 0.330):
        loft([(z - 0.007, 0.052, 0.0255, 0.0255), (z + 0.007, 0.052, 0.0255, 0.0255)], "iron", n=10)
    band(0.285, 0.040, 0.0250, 0.0310, "iron", w=0.009)
    flintlock(0.045)
    guard(y=-0.006)
    return dict(off=(0, 0.020, 0.220), muzzle=(0, 0.052, 0.49), slung=(0, 0.02, 0.05))


def punt_gun():
    # Made to clear a marsh of birds: a gun as long as its carrier, a mouth like a bucket, roped and chained to a baulk of timber.
    loft([(-0.42, -0.040, 0.026, 0.058), (-0.39, -0.038, 0.031, 0.064), (-0.18, -0.002, 0.029, 0.044), (-0.06, 0.012, 0.025, 0.032), (0.04, 0.020, 0.032, 0.036), (0.50, 0.024, 0.031, 0.034), (0.60, 0.030, 0.024, 0.024)], "woodd", n=8, square=0.6)
    loft([(-0.440, -0.040, 0.027, 0.060), (-0.415, -0.040, 0.0325, 0.0665)], "iron", n=8, square=0.6)
    loft([(-0.05, 0.074, 0.036, 0.036), (0.16, 0.074, 0.040, 0.040), (0.18, 0.074, 0.035, 0.035), (1.08, 0.074, 0.0285, 0.0285), (1.18, 0.074, 0.0400, 0.0400), (1.20, 0.074, 0.0400, 0.0400)], "iron", n=10)
    loft([(1.1995, 0.074, 0.0310, 0.0310), (1.2035, 0.074, 0.0310, 0.0310)], "black", n=10)
    for z in (0.24, 0.50):
        band(z, 0.052, 0.0410, 0.0640, "iron", w=0.014, square=0.3)
    wrap_y(0.295, 0.420, 0.050, 0.0400, 0.0640, "canvas")
    profile([(-0.03, 0.10), (-0.075, 0.132), (-0.058, 0.140), (0.002, 0.112)], 0.0085, "steel")
    for z in (0.78, 0.98):
        loft([(z - 0.010, 0.074, 0.0365, 0.0365), (z + 0.010, 0.074, 0.0365, 0.0365)], "brass", n=10)
    guard(y=-0.010, long=0.085, deep=0.032)
    return dict(off=(0, -0.012, 0.355), muzzle=(0, 0.074, 1.203), slung=(0, 0.03, 0.10))


def halberd_gun():
    # A gun hung under an axe: a hand cannon's barrel bound to a pole, a broad blade below the muzzle and a spike beyond it.
    loft([(-0.52, 0, 0.0165, 0.0165), (0.40, 0, 0.0180, 0.0180), (0.62, 0, 0.0170, 0.0170)], "woodd", n=8)
    loft([(-0.55, 0, 0.0100, 0.0100), (-0.535, 0, 0.0205, 0.0205), (-0.48, 0, 0.0200, 0.0200)], "iron", n=8)
    loft([(0.02, 0.036, 0.0215, 0.0215), (0.14, 0.036, 0.0215, 0.0215), (0.155, 0.036, 0.0180, 0.0180), (0.66, 0.036, 0.0160, 0.0160), (0.67, 0.036, 0.0205, 0.0205), (0.70, 0.036, 0.0205, 0.0205)], "steel", n=8)
    loft([(0.6995, 0.036, 0.0125, 0.0125), (0.703, 0.036, 0.0125, 0.0125)], "black", n=8)
    for z in (0.19, 0.36, 0.52):
        band(z, 0.018, 0.0230, 0.0400, "iron", w=0.010, square=0.2)
    profile([(0.030, 0.042), (-0.040, 0.076), (-0.028, 0.086), (0.045, 0.056)], 0.0060, "steel")
    guard(z=-0.005, y=-0.014, deep=0.030)
    profile([(0.500, -0.010), (0.640, -0.010), (0.690, -0.060), (0.735, -0.170), (0.640, -0.205), (0.520, -0.195), (0.425, -0.150), (0.480, -0.060)], 0.0060, "blade")
    blade([(0.60, 0.012, -0.012), (0.66, 0.020, -0.022), (0.98, 0.001, -0.001)], "blade", 0.010)
    profile([(0.515, 0.055), (0.560, 0.055), (0.545, 0.130), (0.525, 0.135)], 0.0070, "iron")
    wrap(0.215, 0.335, 0.0215)
    wrap(-0.085, 0.0, 0.0205)
    return dict(off=(0, 0, 0.275), muzzle=(0, 0.036, 0.703), slung=(0, 0, 0.0))


def anti_materiel_rifle():
    # For holing engines: a body like a girder, a box of shells on top, a slotted jacket bound with iron round the barrel, a great square brake, folded feet.
    for s in (-1, 1):
        tube((s * 0.016, 0.040, -0.05), (s * 0.016, 0.034, -0.35), 0.0125, "steel", n=6)
    loft([(-0.392, -0.008, 0.030, 0.092), (-0.372, 0.000, 0.034, 0.096), (-0.345, 0.004, 0.030, 0.084)], "leather", n=8, square=0.7)
    loft([(-0.348, 0.006, 0.034, 0.088), (-0.332, 0.010, 0.030, 0.070)], "iron", n=8, square=0.8, smooth=False)
    box((0, 0.056, -0.20), (0.046, 0.026, 0.130), "leather")
    loft([(-0.090, 0.040, 0.026, 0.034), (-0.065, 0.048, 0.039, 0.054), (0.330, 0.048, 0.039, 0.054), (0.355, 0.050, 0.030, 0.040)], "steel", n=8, square=0.9, smooth=False)
    for s in (-1, 1):
        box((s * 0.041, 0.030, 0.130), (0.010, 0.016, 0.360), "iron")
    grip(m="woodd", y=0.006)
    guard(0.022, 0.000, 0.060)
    profile([(0.140, 0.095), (0.285, 0.095), (0.298, 0.205), (0.158, 0.198)], 0.0290, "steel")
    band(0.212, 0.142, 0.0330, 0.0600, "iron", w=0.009, square=0.9)
    loft([(0.345, 0.052, 0.0340, 0.0340), (0.365, 0.052, 0.0380, 0.0380), (0.740, 0.052, 0.0350, 0.0350), (0.755, 0.052, 0.0260, 0.0260)], "steel", n=8)
    for z in (0.545, 0.610, 0.675):
        for s in (-1, 1):
            box((s * 0.0325, 0.062, z), (0.010, 0.018, 0.040), "black")
        box((0, 0.0865, z), (0.018, 0.008, 0.040), "black")
    for z in (0.500, 0.735):
        band(z, 0.052, 0.0400, 0.0400, "iron", w=0.012)
    loft([(0.745, 0.052, 0.0220, 0.0220), (1.03, 0.052, 0.0190, 0.0190)], "steel", n=8)
    loft([(1.015, 0.052, 0.0250, 0.0250), (1.030, 0.052, 0.0430, 0.0350), (1.145, 0.052, 0.0430, 0.0350), (1.160, 0.052, 0.0350, 0.0280)], "iron", n=8, square=0.9, smooth=False)
    for s in (-1, 1):
        for z in (1.060, 1.112):
            box((s * 0.0415, 0.052, z), (0.007, 0.040, 0.026), "black")
        tube((s * 0.018, 0.014, 0.505), (s * 0.026, 0.004, 0.830), 0.0095, "iron", n=5)
        box((s * 0.027, 0.000, 0.842), (0.022, 0.022, 0.042), "iron")
    profile([(1.095, 0.085), (1.115, 0.085), (1.112, 0.112), (1.100, 0.112)], 0.0060, "iron")
    loft([(0.360, 0.006, 0.026, 0.024), (0.372, 0.004, 0.033, 0.030), (0.474, 0.006, 0.032, 0.028), (0.486, 0.010, 0.026, 0.020)], "wood", n=8, square=0.4)
    tube((-0.036, 0.066, 0.02), (-0.090, 0.050, 0.02), 0.0095, "steel", n=6)
    box((-0.094, 0.049, 0.02), (0.022, 0.024, 0.024), "iron")
    return dict(off=(0, -0.006, 0.420), muzzle=(0, 0.052, 1.16), slung=(0, 0.04, 0.10))


def machine_gun():
    # Carried and fired from the hip: a water jacket ribbed along its length, a box of belt on the left, a grip above and one behind.
    loft([(-0.130, 0.030, 0.028, 0.040), (-0.110, 0.036, 0.036, 0.058), (0.215, 0.036, 0.036, 0.058), (0.235, 0.040, 0.030, 0.046)], "steel", n=8, square=0.9, smooth=False)
    grip(z=-0.010, y=-0.018, m="woodd", long=0.095)
    guard(0.022, -0.022, 0.060)
    loft([(0.225, 0.046, 0.040, 0.040), (0.240, 0.046, 0.052, 0.052), (0.690, 0.046, 0.052, 0.052), (0.710, 0.046, 0.040, 0.040)], "steel", n=12)
    for z in (0.29, 0.37, 0.45, 0.53, 0.61):
        loft([(z - 0.010, 0.046, 0.0565, 0.0565), (z + 0.010, 0.046, 0.0565, 0.0565)], "steel", n=12)
    barrel(0.70, 0.780, 0.046, 0.0140, 0.0130)
    loft([(0.765, 0.046, 0.0150, 0.0150), (0.835, 0.046, 0.0270, 0.0270), (0.840, 0.046, 0.0240, 0.0240)], "iron", n=8)
    box((0.073, -0.012, 0.085), (0.080, 0.115, 0.165), "iron")                                             # the box, its belt climbing into the breech
    box((0.073, 0.047, 0.085), (0.086, 0.012, 0.172), "steel")
    for i, (x, y) in enumerate(((0.064, 0.058), (0.052, 0.066), (0.039, 0.070))):
        box((x, y, 0.085), (0.016, 0.014, 0.066), "brass")
    for z in (0.02, 0.17):                                                                                  # a carrying handle
        box((0, 0.108, z), (0.012, 0.040, 0.014), "iron")
    tube((0, 0.130, 0.0), (0, 0.130, 0.190), 0.0150, "wood", n=8)
    tube((0, 0.000, 0.330), (0, -0.095, 0.330), 0.0155, "wood", n=8, r1=0.0185)                            # and one below for the left hand
    band(0.330, 0.046, 0.0590, 0.0590, "iron", w=0.013, square=0)
    tube((0, 0.030, -0.125), (0, 0.030, -0.190), 0.0200, "steel", n=8)
    loft([(-0.225, 0.024, 0.024, 0.044), (-0.185, 0.026, 0.026, 0.048)], "leather", n=8, square=0.6)
    bead(0.665, 0.096)
    return dict(off=(0, -0.055, 0.330), muzzle=(0, 0.046, 0.840), slung=(0, 0.03, 0.15))


def grenade_launcher():
    # A bomb thrower for one man: a short barrel wide as a fist, a turning cylinder with six chambers, a wooden stock.
    stock(0.10, butt=-0.34, drop=0.034, deep=0.056, thick=1.2)
    loft([(-0.030, 0.050, 0.020, 0.026), (-0.010, 0.056, 0.027, 0.040), (0.050, 0.056, 0.027, 0.040)], "steel", n=8, square=0.8, smooth=False)
    loft([(0.045, 0.040, 0.066, 0.066), (0.055, 0.040, 0.076, 0.076), (0.205, 0.040, 0.076, 0.076), (0.215, 0.040, 0.066, 0.066)], "steel", n=12, smooth=False)
    for i in range(6):
        t = 2 * math.pi * i / 6 + math.pi / 2
        loft([(0.2140, 0.040 + math.sin(t) * 0.043, 0.0200, 0.0200, math.cos(t) * 0.043), (0.2190, 0.040 + math.sin(t) * 0.043, 0.0190, 0.0190, math.cos(t) * 0.043)], "brass" if i else "black", n=8)
    loft([(0.215, 0.083, 0.030, 0.030), (0.235, 0.083, 0.033, 0.033), (0.480, 0.083, 0.031, 0.031), (0.490, 0.083, 0.037, 0.037), (0.530, 0.083, 0.037, 0.037)], "steel", n=10)
    loft([(0.5295, 0.083, 0.0255, 0.0255), (0.533, 0.083, 0.0255, 0.0255)], "black", n=10)
    box((0, 0.117, 0.130), (0.026, 0.020, 0.190), "iron")
    tube((0, 0.040, 0.215), (0, 0.040, 0.345), 0.0120, "steel", n=6)
    loft([(0.245, 0.036, 0.022, 0.024), (0.258, 0.034, 0.028, 0.030), (0.400, 0.036, 0.027, 0.028), (0.412, 0.040, 0.022, 0.021)], "wood", n=8, square=0.4)
    band(0.425, 0.066, 0.0350, 0.0520, "iron", w=0.012, square=0.2)
    guard(y=-0.006, long=0.062)
    profile([(0.40, 0.112), (0.42, 0.112), (0.418, 0.165), (0.402, 0.165)], 0.0140, "iron")
    return dict(off=(0, 0.016, 0.325), muzzle=(0, 0.083, 0.533), slung=(0, 0.03, 0.08))


def _flamer(big):   # its fuel rides under it: nothing to trail behind a figure
    k = 1.3 if big else 1.0
    loft([(-0.115, 0.020, 0.018, 0.024), (-0.095, 0.024, 0.026 * k, 0.034 * k), (0.190, 0.024, 0.026 * k, 0.034 * k), (0.210, 0.026, 0.020, 0.026)], "steel", n=8, square=0.85, smooth=False)
    grip(z=-0.010, y=-0.004 if not big else -0.012, m="leather")
    guard(0.022, -0.008 * k, 0.056)
    end = 0.70 if not big else 0.80
    barrel(0.20, end - 0.12, 0.034, 0.0135 * k, 0.0120 * k)
    loft([(end - 0.135, 0.034, 0.0130 * k, 0.0130 * k), (end - 0.120, 0.034, 0.0250 * k, 0.0250 * k), (end - 0.015, 0.034, 0.0290 * k, 0.0290 * k), (end, 0.034, 0.0360 * k, 0.0360 * k), (end + 0.012, 0.034, 0.0360 * k, 0.0360 * k)], "iron", n=10)
    loft([(end + 0.0115, 0.034, 0.0270 * k, 0.0270 * k), (end + 0.0150, 0.034, 0.0270 * k, 0.0270 * k)], "black", n=10)
    tube((0, 0.034 - 0.040 * k, end - 0.14), (0, 0.034 - 0.044 * k, end + 0.010), 0.0060, "brass", n=5)      # the pilot light
    tube((0, 0.034 - 0.044 * k, end + 0.009), (0, 0.034 - 0.040 * k, end + 0.030), 0.0070, "ember", n=5, r1=0.0020)
    band(end - 0.100, 0.034 - 0.022 * k, 0.0120 * k, 0.0270 * k, "iron", w=0.007, square=0.3)
    band(end - 0.030, 0.034 - 0.024 * k, 0.0120 * k, 0.0270 * k, "iron", w=0.007, square=0.3)
    return k, end


def _bottle(x, y, z0, z1, r, m="cloth"):
    loft([(z0 - 0.020, y, r * 0.55, r * 0.55, x), (z0, y, r, r, x), (z1 - 0.030, y, r, r, x), (z1, y, r * 0.55, r * 0.55, x), (z1 + 0.022, y, r * 0.30, r * 0.30, x)], m, n=10)
    for z in (z0 + 0.030, z1 - 0.060):
        loft([(z - 0.007, y, r * 1.06, r * 1.06, x), (z + 0.007, y, r * 1.06, r * 1.06, x)], "iron", n=10)


def flamethrower():
    # A lance of brass and iron, its bottle of fuel slung under the barrel, a small flame always lit at the mouth.
    _flamer(False)
    _bottle(0, -0.052, 0.120, 0.420, 0.0460)
    for z in (0.150, 0.360):
        band(z, 0.000, 0.0170, 0.0420, "iron", w=0.010, square=0.3)
    tube((0, -0.046, 0.440), (0, 0.020, 0.500), 0.0080, "brass", n=6)
    loft([(-0.300, -0.006, 0.018, 0.050), (-0.280, -0.004, 0.022, 0.054), (-0.180, 0.012, 0.020, 0.032), (-0.100, 0.020, 0.018, 0.024)], "wood", n=8, square=0.4)
    wrap_y(0.225, 0.330, 0.034, 0.0200, 0.0200, "leather")
    return dict(off=(0, 0.030, 0.280), muzzle=(0, 0.034, 0.715), slung=(0, 0.0, 0.10))


def heavy_flamethrower():
    # The same, for one who does not mean to stop: two great bottles, a mouth like a funnel, a bar across the top to carry it by.
    _flamer(True)
    for s in (-1, 1):
        _bottle(s * 0.056, -0.060, 0.060, 0.440, 0.0560)
        tube((s * 0.050, -0.056, 0.460), (s * 0.008, 0.020, 0.530), 0.0095, "brass", n=6)
    band(0.130, -0.040, 0.1150, 0.0290, "iron", w=0.013, square=0.9)
    band(0.350, -0.040, 0.1150, 0.0290, "iron", w=0.013, square=0.9)
    for z in (0.150, 0.360):
        box((0, 0.082, z), (0.014, 0.080, 0.016), "iron")
    tube((0, 0.124, 0.125), (0, 0.124, 0.385), 0.0160, "leather", n=8)
    tube((-0.006, 0.050, 0.02), (-0.052, 0.060, 0.02), 0.0140, "brass", n=8)                                  # a gauge
    loft([(-0.225, 0.016, 0.026, 0.052), (-0.200, 0.018, 0.028, 0.056), (-0.105, 0.022, 0.022, 0.030)], "leather", n=8, square=0.6)
    return dict(off=(0, 0.124, 0.255), muzzle=(0, 0.034, 0.815), slung=(0, 0.0, 0.15))


def rocket():
    # A tube with a bulb of explosive at its mouth.
    loft([(-0.42, 0.050, 0.044, 0.044), (-0.40, 0.050, 0.032, 0.032), (-0.30, 0.050, 0.0260, 0.0260), (0.55, 0.050, 0.0260, 0.0260), (0.57, 0.050, 0.030, 0.030), (0.60, 0.050, 0.030, 0.030)], "steel", n=10)
    loft([(0.595, 0.050, 0.0200, 0.0200), (0.66, 0.050, 0.0240, 0.0240), (0.74, 0.050, 0.0560, 0.0560), (0.84, 0.050, 0.0560, 0.0560), (0.94, 0.050, 0.0200, 0.0200), (0.965, 0.050, 0.0090, 0.0090)], "canvas", n=10)
    loft([(0.775, 0.050, 0.0585, 0.0585), (0.800, 0.050, 0.0585, 0.0585)], "cloth", n=10)
    grip(y=0.028)
    guard(0.022, 0.026, 0.056)
    loft([(0.090, 0.050, 0.030, 0.030), (0.100, 0.050, 0.036, 0.036), (0.300, 0.050, 0.036, 0.036), (0.310, 0.050, 0.030, 0.030)], "wood", n=8)
    tube((0, 0.020, 0.235), (0, -0.060, 0.225), 0.0150, "wood", n=8)
    box((0.021, 0.086, 0.02), (0.010, 0.050, 0.030), "iron")
    return dict(off=(0, -0.020, 0.230), muzzle=(0, 0.050, 0.965), slung=(0, 0.05, 0.0))


# -- pistols --
def automatic_pistol():
    # A pistol that will not stop: a square body with its magazine ahead of the trigger, a long thin barrel, a round broom-handle grip.
    loft([(-0.050, 0.052, 0.0110, 0.014), (-0.035, 0.054, 0.0165, 0.022), (0.105, 0.052, 0.0165, 0.024), (0.115, 0.052, 0.0135, 0.018)], "steel", n=8, square=0.9, smooth=False)
    barrel(0.110, 0.265, 0.060, 0.0095, 0.0080)
    loft([(0.250, 0.060, 0.0110, 0.0110), (0.270, 0.060, 0.0110, 0.0110)], "iron", n=8)
    profile([(0.062, 0.032), (0.106, 0.032), (0.112, -0.052), (0.070, -0.052)], 0.0110, "steel")
    box((0, -0.054, 0.091), (0.026, 0.008, 0.050), "iron")
    tube((0, 0.036, -0.012), (0, -0.064, -0.030), 0.0165, "wood", n=8, r1=0.0205)
    tube((0, -0.062, -0.030), (0, -0.072, -0.032), 0.0175, "iron", n=8)
    profile([(0.006, 0.020), (0.012, 0.006), (0.050, 0.004), (0.064, 0.030), (0.056, 0.030), (0.046, 0.011), (0.018, 0.012), (0.012, 0.022)], 0.0040, "steel")
    profile([(-0.040, 0.066), (-0.060, 0.080), (-0.050, 0.088), (-0.024, 0.074)], 0.0050, "iron")
    bead(0.258, 0.070, 0.010)
    box((0, 0.080, 0.03), (0.010, 0.008, 0.040), "iron")
    return dict(muzzle=(0, 0.060, 0.270), slung=(0, 0.03, 0.03))


def silenced_pistol():
    # A murderer's tool: a small flat frame behind a silencer as long again, bound in cloth so that it does not shine.
    loft([(-0.030, 0.050, 0.0125, 0.015), (-0.022, 0.052, 0.0150, 0.0195), (0.078, 0.052, 0.0150, 0.0195), (0.086, 0.052, 0.0130, 0.016)], "steel", n=8, square=0.9, smooth=False)
    loft([(0.080, 0.058, 0.0130, 0.0130), (0.092, 0.058, 0.0220, 0.0220), (0.265, 0.058, 0.0220, 0.0220), (0.275, 0.058, 0.0165, 0.0165)], "steel", n=10)
    loft([(0.110, 0.058, 0.0240, 0.0240), (0.118, 0.058, 0.0248, 0.0248), (0.205, 0.058, 0.0248, 0.0248), (0.213, 0.058, 0.0240, 0.0240)], "leather", n=10)
    loft([(0.2745, 0.058, 0.0075, 0.0075), (0.2775, 0.058, 0.0075, 0.0075)], "black", n=8)
    profile([(0.034, 0.040), (0.016, 0.042), (-0.026, 0.040), (-0.036, 0.018), (-0.048, -0.054), (-0.004, -0.060), (0.006, -0.010), (0.014, 0.022)], 0.0115, "steel")
    for s in (-1, 1):
        profile([(0.008, 0.026), (-0.024, 0.028), (-0.031, 0.010), (-0.040, -0.046), (-0.010, -0.050), (0.000, -0.008)], 0.0045, "leather").location.x = s * 0.0135 * BIG
    profile([(0.004, 0.010), (0.014, 0.002), (0.050, 0.000), (0.062, 0.036), (0.056, 0.036), (0.046, 0.006), (0.020, 0.007), (0.008, 0.017)], 0.0035, "steel")
    return dict(muzzle=(0, 0.058, 0.2775), slung=(0, 0.03, 0.02))


def tormentor_chain():
    # A chain thrown like a harpoon: a bound handle, coils of hooked links in the fist, a barbed iron dart at the end.
    loft([(-0.085, 0, 0.0100, 0.0100), (-0.075, 0, 0.0200, 0.0200), (-0.060, 0, 0.0150, 0.0150), (0.075, 0, 0.0155, 0.0155), (0.090, 0, 0.0220, 0.0220), (0.105, 0, 0.0170, 0.0170)], "woodd", n=8)
    wrap(-0.055, 0.070, 0.0185)
    chain([(0, 0, 0.100), (0, -0.030, 0.150), (0, -0.100, 0.150), (0, -0.165, 0.110), (0, -0.175, 0.045), (0, -0.130, 0.020), (0.012, -0.085, 0.060), (0.014, -0.110, 0.130), (0.016, -0.190, 0.170), (0.016, -0.290, 0.165)], r=0.0075)
    profile([(0.150, -0.285), (0.180, -0.285), (0.190, -0.340), (0.215, -0.330), (0.190, -0.390), (0.165, -0.450), (0.140, -0.390), (0.115, -0.330), (0.140, -0.340)], 0.0070, "iron").location.x = 0.016 * BIG
    for p, d in (((0, -0.100, 0.156), (0, 0.010, 0.030)), ((0, -0.170, 0.075), (0, -0.026, 0.014)), ((0.016, -0.215, 0.170), (0.020, 0.004, 0.018))):
        tube(p, (p[0] + d[0], p[1] + d[1], p[2] + d[2]), 0.0050, "steel", n=4, r1=0.0010)
    return dict(muzzle=(0.016, -0.45, 0.165), slung=(0, -0.05, 0.05), hinge=(0, -0.010, 0.115))


GUNS = {"sniper-rifle": sniper_rifle, "bolt-action-rifle": bolt_action_rifle, "semi-automatic-rifle": semi_automatic_rifle, "automatic-rifle": automatic_rifle, "submachine-gun": submachine_gun,
        "shotgun": shotgun, "automatic-shotgun": automatic_shotgun, "heavy-shotgun": heavy_shotgun, "jezzail": jezzail, "masterwork-jezzail": masterwork_jezzail, "siege-jezzail": siege_jezzail,
        "musket": musket, "arquebus": arquebus, "blunderbuss": blunderbuss, "punt-gun": punt_gun, "halberd-gun": halberd_gun, "anti-materiel-rifle": anti_materiel_rifle, "machine-gun": machine_gun,
        "grenade-launcher": grenade_launcher, "flamethrower": flamethrower, "heavy-flamethrower": heavy_flamethrower, "rocket-propelled-grenade": rocket,
        "pistol": pistol, "automatic-pistol": automatic_pistol, "silenced-pistol": silenced_pistol, "tormentor-chain": tormentor_chain}


# -- one-handed --
def hilt(z0=-0.085, z1=0.045, r=0.0155, m="leather", pommel="iron", guard_=0.075, gm="iron"):   # pommel, bound grip, cross-guard
    loft([(z0 - 0.034, 0, r * 0.7, r * 0.7), (z0 - 0.024, 0, r * 1.45, r * 1.45), (z0 - 0.006, 0, r * 1.45, r * 1.45), (z0, 0, r * 0.8, r * 0.8)], pommel, n=8)
    loft([(z0 - 0.002, 0, r * 0.85, r * 0.95), ((z0 + z1) / 2, 0, r, r * 1.15), (z1, 0, r * 0.85, r * 0.95)], m, n=8)
    if guard_:
        loft([(z1 - 0.003, 0, 0.012, guard_ * 0.94), (z1 + 0.004, 0, 0.015, guard_), (z1 + 0.012, 0, 0.012, guard_ * 0.94)], gm, n=6, square=0.6)


def sword_axe():
    # An infantry hanger: a broad straight blade with a groove down it, an iron cross and a round pommel.
    hilt()
    blade([(0.052, 0.022, -0.024), (0.10, 0.023, -0.026), (0.42, 0.020, -0.027), (0.52, 0.016, -0.022), (0.605, -0.004, -0.008)], "blade", 0.0075)
    for s in (-1, 1):
        box((s * 0.0066, -0.002, 0.215), (0.0030, 0.007, 0.290), "irond")
    return dict(muzzle=(0, 0, 0.605), slung=(0, 0, 0.10))


def trench_knife():
    # A knuckle knife: a brass guard round the fingers with four bosses, a short blade with two edges.
    loft([(-0.070, 0, 0.0120, 0.0140), (-0.010, 0, 0.0145, 0.0165), (0.052, 0, 0.0120, 0.0140)], "wood", n=8)
    profile([(0.060, 0.022), (0.060, -0.050), (0.044, -0.062), (-0.062, -0.060), (-0.082, -0.046), (-0.082, 0.020), (-0.066, 0.020), (-0.066, -0.040), (-0.054, -0.046), (0.036, -0.047), (0.046, -0.040), (0.046, 0.022)], 0.0095, "brass")
    for z in (-0.050, -0.022, 0.006, 0.034):
        tube((0, -0.055, z), (0, -0.074, z), 0.0095, "brass", n=5, r1=0.0025)
    tube((0, 0, -0.078), (0, 0, -0.100), 0.0125, "iron", n=6, r1=0.0040)
    blade([(0.058, 0.018, -0.018), (0.19, 0.0165, -0.0165), (0.27, 0.0010, -0.0010)], "blade", 0.0070)
    return dict(muzzle=(0, 0, 0.270), slung=(0, 0, 0.05))


def _curved(points, half, m="blade"):   # (z, y, half depth) along a curve
    ribs = []
    for i, (z, y, w) in enumerate(points):
        a, b = points[max(0, i - 1)], points[min(len(points) - 1, i + 1)]
        dz, dy = b[0] - a[0], b[1] - a[1]
        d = math.hypot(dz, dy) or 1
        ribs.append(((z - dy / d * w, y + dz / d * w), (z + dy / d * w, y - dz / d * w), w))
    verts, faces = [], []
    for (tz, ty), (lz, ly), w in ribs:
        k = min(1.0, w / 0.012)
        verts += [(0, ty, tz), (half * k, (ty + ly) / 2, (tz + lz) / 2), (0, ly, lz), (-half * k, (ty + ly) / 2, (tz + lz) / 2)]
    for j in range(len(ribs) - 1):
        faces += [(j * 4 + i, j * 4 + (i + 1) % 4, j * 4 + 4 + (i + 1) % 4, j * 4 + 4 + i) for i in range(4)]
    n = (len(ribs) - 1) * 4
    return mesh(verts, faces + [(0, 1, 2, 3), (n, n + 1, n + 2, n + 3)], m, smooth=False)


def shotel():
    # A blade bent like a sickle, to reach round a shield.
    hilt(m="wood", pommel="brass", guard_=0.034, gm="brass")
    _curved([(0.052, 0.000, 0.016), (0.13, 0.012, 0.0165), (0.22, 0.040, 0.018), (0.32, 0.060, 0.020), (0.42, 0.050, 0.022), (0.50, 0.008, 0.021), (0.545, -0.055, 0.016), (0.555, -0.120, 0.0015)], 0.0065)
    return dict(muzzle=(0, -0.120, 0.555), slung=(0, 0, 0.10))


def kilij():
    # A sabre that widens toward its point.
    hilt(m="bone", pommel="brass", guard_=0.052, gm="brass")
    _curved([(0.052, 0.000, 0.017), (0.18, 0.004, 0.0165), (0.32, 0.022, 0.0170), (0.42, 0.046, 0.0200), (0.47, 0.062, 0.0265), (0.55, 0.098, 0.0200), (0.605, 0.128, 0.0015)], 0.0070)
    return dict(muzzle=(0, 0.128, 0.605), slung=(0, 0, 0.10))


def misericordia():
    # A mercy-giver: a long four-sided spike with a brass disc for a guard and a ring at its end.
    loft([(-0.070, 0, 0.0110, 0.0110), (-0.010, 0, 0.0145, 0.0145), (0.046, 0, 0.0110, 0.0110)], "leather", n=8)
    loft([(0.044, 0, 0.034, 0.034), (0.050, 0, 0.040, 0.040), (0.058, 0, 0.034, 0.034)], "brass", n=8)
    loft([(-0.098, 0, 0.0100, 0.0100), (-0.090, 0, 0.0195, 0.0195), (-0.074, 0, 0.0195, 0.0195), (-0.068, 0, 0.0110, 0.0110)], "brass", n=8)
    loft([(0.056, 0, 0.0165, 0.0165), (0.075, 0, 0.0125, 0.0125), (0.24, 0, 0.0090, 0.0090), (0.385, 0, 0.0008, 0.0008)], "steel", n=4, smooth=False)
    return dict(muzzle=(0, 0, 0.385), slung=(0, 0, 0.05))


def sacrificial_blade():
    # A butcher's leaf with a wave in its edge, its haft wrapped in red.
    hilt(m="cloth", pommel="bone", guard_=0.040)
    blade([(0.052, 0.014, -0.020), (0.10, 0.016, -0.034), (0.16, 0.018, -0.024), (0.22, 0.022, -0.046), (0.28, 0.024, -0.032), (0.335, 0.026, -0.044), (0.405, 0.022, 0.018)], "blade", 0.0075)
    for z in (0.10, 0.14, 0.18):
        for s in (-1, 1):
            box((s * 0.0062, 0.000, z), (0.0030, 0.018, 0.006), "blood")
    return dict(muzzle=(0, 0.020, 0.405), slung=(0, 0, 0.08))


def blasphemous_staff():
    # A black rod with a caged coal at its head, thorns of iron about it.
    loft([(-0.33, 0, 0.0130, 0.0130), (0.0, 0, 0.0155, 0.0155), (0.40, 0, 0.0145, 0.0145)], "woodd", n=8)
    loft([(-0.36, 0, 0.006, 0.006), (-0.34, 0, 0.0170, 0.0170), (-0.30, 0, 0.0165, 0.0165)], "iron", n=8)
    wrap(-0.075, 0.070, 0.0190)
    loft([(0.385, 0, 0.0180, 0.0180), (0.40, 0, 0.0290, 0.0290), (0.415, 0, 0.0240, 0.0240)], "iron", n=8)
    ball((0, 0, 0.452), 0.0400, "ember", n=8)
    for i in range(5):
        a = 2 * math.pi * i / 5
        c, s = math.cos(a), math.sin(a)
        for p, q, r, r1 in (((0.020, 0.405), (0.056, 0.450), 0.0075, 0.0070), ((0.056, 0.447), (0.050, 0.520), 0.0070, 0.0060), ((0.050, 0.517), (0.075, 0.590), 0.0060, 0.0010)):
            tube((c * p[0], s * p[0], p[1]), (c * q[0], s * q[0], q[1]), r, "iron", n=4, r1=r1)
    return dict(muzzle=(0, 0, 0.58), slung=(0, 0, 0.05))


def donkeys_jawbone():
    # The jaw of an ass, its teeth still in it, bound with cord where it is held.
    _curved([(-0.110, 0.030, 0.026), (-0.070, 0.006, 0.0185), (0.00, -0.004, 0.0170), (0.09, 0.000, 0.0230), (0.18, 0.006, 0.0300), (0.27, 0.014, 0.0270), (0.35, 0.030, 0.0200), (0.40, 0.046, 0.0130)], 0.0150, "bone")
    profile([(-0.130, 0.040), (-0.090, 0.024), (-0.075, 0.070), (-0.095, 0.112), (-0.120, 0.090), (-0.140, 0.098), (-0.142, 0.060)], 0.0085, "bone")
    for i in range(7):
        z = 0.110 + i * 0.036
        y = -0.024 + max(0, i - 2) * 0.0065
        profile([(z - 0.013, y + 0.012), (z + 0.013, y + 0.012), (z + 0.010, y - 0.020), (z, y - 0.012), (z - 0.010, y - 0.021)], 0.0105, "bone")
    wrap_y(-0.050, 0.062, -0.003, 0.0205, 0.0225, "leather")
    return dict(muzzle=(0, 0.045, 0.41), slung=(0, 0, 0.10))


def flail_scourge():
    # A short haft with three chains and three spiked weights: it hangs from the hand until it is swung.
    haft(-0.14, 0.245, 0.0155)
    wrap(-0.085, 0.070, 0.0190)
    loft([(0.230, 0, 0.0200, 0.0200), (0.240, 0, 0.0255, 0.0255), (0.262, 0, 0.0220, 0.0220)], "iron", n=8)
    for x, z, k in ((-0.030, 0.262, 0.235), (0.032, 0.250, 0.275), (0.0, 0.285, 0.195)):
        chain([(x * 0.3, 0.0, 0.258), (x * 0.9, -0.030, z + 0.010), (x, -k, z + 0.006)], r=0.0068)
        ball((x, -k - 0.028, z + 0.006), 0.0280, "iron", n=7, spikes=9, long=0.022)
    return dict(muzzle=(0, -0.27, 0.27), slung=(0, 0, 0.08), hinge=(0, 0, 0.255))


def headtaker():
    # A one-handed cleaver as deep as a spade, its edge eaten, a hook at the end of its back.
    hilt(m="leather", pommel="iron", guard_=0.030)
    profile([(0.050, 0.016), (0.110, 0.020), (0.500, 0.034), (0.560, 0.075), (0.545, 0.030), (0.560, -0.060), (0.470, -0.092), (0.405, -0.082), (0.390, -0.096), (0.240, -0.074), (0.130, -0.052), (0.105, -0.022), (0.050, -0.018)], 0.0058, "blade")
    for z in (0.14, 0.20):
        tube((-0.0075, 0.004, z), (0.0075, 0.004, z), 0.0110, "black", n=8)
    for s in (-1, 1):
        box((s * 0.0050, 0.016, 0.330), (0.0065, 0.018, 0.340), "iron")
    return dict(muzzle=(0, -0.02, 0.56), slung=(0, 0, 0.12))


def bayonet():
    # A long sword bayonet: fixed under the muzzle of a rifle, or held as it is.
    loft([(-0.080, 0, 0.0110, 0.0165), (0.030, 0, 0.0110, 0.0150)], "wood", n=6, square=0.6)
    profile([(0.030, 0.034), (0.040, 0.034), (0.042, -0.036), (0.028, -0.044), (0.022, -0.034), (0.030, -0.028)], 0.0085, "iron")
    loft([(0.030, 0.036, 0.0140, 0.0140), (0.044, 0.036, 0.0140, 0.0140)], "iron", n=8)
    blade([(0.040, 0.014, -0.014), (0.34, 0.012, -0.013), (0.42, 0.008, 0.006)], "blade", 0.0060)
    return dict(muzzle=(0, 0, 0.42), slung=(0, 0, 0.05))


# -- two-handed: `off` is the lower hand --
def great_hammer_maul():
    # A siege maul: a block of iron with bevelled faces and a spike behind it, strapped to a long ash haft.
    haft(-0.42, 0.66, 0.0190)
    wrap(-0.100, 0.090, 0.0225)
    wrap(-0.390, -0.270, 0.0225)
    h = 0.665
    for y0, y1, w in ((-0.165, -0.150, 0.92), (-0.150, -0.075, 1.0), (-0.075, 0.050, 0.72)):
        box((0, (y0 + y1) / 2, h), (0.110 * w, y1 - y0 + 0.001, 0.115 * w), "iron" if w < 1 else "steel")
    tube((0, 0.048, h), (0, 0.175, h), 0.0320, "steel", n=4, r1=0.0020)
    loft([(h - 0.075, 0, 0.0260, 0.0300), (h + 0.066, 0, 0.0260, 0.0300), (h + 0.078, 0, 0.0170, 0.0200)], "iron", n=8, square=0.4)
    for s in (-1, 1):
        box((s * 0.0205, 0, h - 0.150), (0.0060, 0.026, 0.170), "iron")
    return dict(off=(0, 0, -0.330), muzzle=(0, -0.16, h), slung=(0, 0, 0.05))


def great_sword_axe():
    # A sword for two hands: a long bound grip, side rings, a leather-wrapped shoulder above the cross, a yard and more of blade.
    loft([(-0.385, 0, 0.0130, 0.0130), (-0.370, 0, 0.0300, 0.0300), (-0.335, 0, 0.0300, 0.0300), (-0.322, 0, 0.0150, 0.0150)], "iron", n=8)
    loft([(-0.325, 0, 0.0145, 0.0165), (-0.150, 0, 0.0180, 0.0200), (0.060, 0, 0.0150, 0.0175)], "leather", n=8)
    band(-0.135, 0, 0.0205, 0.0225, "iron", w=0.006, square=0)
    loft([(0.056, 0, 0.0130, 0.150), (0.066, 0, 0.0170, 0.160), (0.078, 0, 0.0130, 0.150)], "iron", n=6, square=0.6)
    for s in (-1, 1):
        ball((0, s * 0.158, 0.067), 0.0180, "iron", n=6)
    loft([(0.076, 0, 0.0095, 0.0210), (0.180, 0, 0.0095, 0.0210)], "leather", n=6, square=0.4)
    profile([(0.178, 0.022), (0.196, 0.062), (0.206, 0.024), (0.206, -0.024), (0.196, -0.062), (0.178, -0.022)], 0.0080, "steel")
    blade([(0.180, 0.030, -0.030), (0.62, 0.027, -0.027), (0.98, 0.021, -0.021), (1.09, 0.001, -0.001)], "blade", 0.0085)
    for s in (-1, 1):
        box((s * 0.0074, 0, 0.480), (0.0030, 0.010, 0.500), "irond")
    return dict(off=(0, 0, -0.240), muzzle=(0, 0, 1.09), slung=(0, 0, 0.15))


def polearm():
    # A bill for keeping men away: a long point, a hooked blade below it and a fluke behind, langets riveted down the pole.
    haft(-0.52, 0.80, 0.0165)   # (held near its foot: a longer one goes through the shoulder in a cut)
    wrap(-0.085, 0.085, 0.0200)
    wrap(-0.410, -0.270, 0.0200)
    loft([(0.770, 0, 0.0200, 0.0200), (0.880, 0, 0.0230, 0.0230), (0.900, 0, 0.0160, 0.0160)], "iron", n=8)
    blade([(0.890, 0.016, -0.016), (0.930, 0.030, -0.030), (1.20, 0.001, -0.001)], "blade", 0.0110)
    profile([(0.800, -0.014), (0.880, -0.014), (0.905, -0.070), (0.960, -0.120), (0.965, -0.150), (0.900, -0.140), (0.830, -0.150), (0.770, -0.120), (0.800, -0.070)], 0.0060, "blade")
    profile([(0.825, 0.014), (0.870, 0.014), (0.860, 0.070), (0.830, 0.125), (0.826, 0.070)], 0.0070, "blade")
    for s in (-1, 1):
        box((s * 0.0185, 0, 0.690), (0.0050, 0.018, 0.200), "iron")
    return dict(off=(0, 0, -0.340), muzzle=(0, 0, 1.20), slung=(0, 0, 0.0))


def lochaber_axe():
    # A long cleaver's blade, taller than it is deep, hung on two sockets, a hook at the top to pull a rider down.
    haft(-0.52, 0.80, 0.0175)
    wrap(-0.085, 0.085, 0.0210)
    wrap(-0.410, -0.280, 0.0210)
    profile([(0.420, -0.045), (0.500, -0.050), (0.800, -0.050), (0.930, -0.036), (0.985, -0.070), (0.930, -0.140), (0.760, -0.172), (0.560, -0.160), (0.440, -0.110)], 0.0065, "blade")
    for z in (0.535, 0.765):
        box((0, -0.030, z), (0.024, 0.055, 0.048), "iron")
        band(z, 0, 0.0225, 0.0225, "iron", w=0.026, square=0)
    _curved([(0.79, 0.000, 0.0140), (0.87, 0.004, 0.0120), (0.930, 0.030, 0.0110), (0.945, 0.075, 0.0100), (0.915, 0.115, 0.0080), (0.870, 0.120, 0.0010)], 0.0080, "iron")
    return dict(off=(0, 0, -0.340), muzzle=(0, -0.06, 0.985), slung=(0, 0, 0.0))


def tank_splitter_sword():
    # A slab for opening armour: a blade a hand and a half wide, chisel-ended, its back a girder drilled with holes.
    loft([(-0.400, 0, 0.0200, 0.0200), (-0.385, 0, 0.0330, 0.0330), (-0.345, 0, 0.0330, 0.0330), (-0.335, 0, 0.0180, 0.0180)], "iron", n=6, smooth=False)
    loft([(-0.340, 0, 0.0170, 0.0180), (-0.140, 0, 0.0195, 0.0210), (0.075, 0, 0.0170, 0.0190)], "leather", n=8)
    box((0, 0, 0.088), (0.052, 0.200, 0.036), "iron")
    profile([(0.100, 0.055), (0.950, 0.055), (1.030, -0.075), (0.900, -0.095), (0.300, -0.095), (0.150, -0.080), (0.100, -0.050)], 0.0095, "blade")
    box((0, 0.046, 0.520), (0.034, 0.036, 0.840), "iron")
    for z in (0.30, 0.42, 0.54, 0.66, 0.78):
        tube((-0.0185, 0.046, z), (0.0185, 0.046, z), 0.0105, "black", n=8)
    for z in (0.150, 0.215):
        for s in (-1, 1):
            ball((s * 0.0120, -0.020, z), 0.0090, "iron", n=6)
    return dict(off=(0, 0, -0.255), muzzle=(0, -0.06, 1.03), slung=(0, 0, 0.15))


def anti_tank_hammer():
    # A shaped charge for a hammer head: a steel drum with a copper-coloured cone in its face and fins behind, a guard ring on the pole.
    haft(-0.44, 0.64, 0.0195, "steel")
    wrap(-0.100, 0.090, 0.0235)
    wrap(-0.395, -0.265, 0.0235)
    h = 0.64
    tube((0, -0.115, h), (0, 0.080, h), 0.0720, "cloth", n=10)
    tube((0, -0.150, h), (0, -0.112, h), 0.0800, "steel", n=10, r1=0.0740)
    tube((0, -0.1505, h), (0, -0.120, h), 0.0640, "brass", n=10, r1=0.0100)
    for i in range(3):
        a = 2 * math.pi * (i + 0.25) / 3
        tube((math.cos(a) * 0.066, -0.148, h + math.sin(a) * 0.066), (math.cos(a) * 0.060, -0.205, h + math.sin(a) * 0.060), 0.0085, "iron", n=5, r1=0.0040)
    for y in (-0.060, 0.045):
        tube((0, y - 0.008, h), (0, y + 0.008, h), 0.0765, "iron", n=10)
    tube((0, 0.078, h), (0, 0.120, h), 0.0560, "iron", n=10, r1=0.0300)
    for i in range(4):
        a = math.pi / 4 + math.pi / 2 * i
        box((math.cos(a) * 0.036, 0.135, h + math.sin(a) * 0.036), (0.010, 0.080, 0.010), "steel")
    loft([(0.150, 0, 0.0200, 0.0200), (0.160, 0, 0.0480, 0.0480), (0.172, 0, 0.0200, 0.0200)], "iron", n=10)
    return dict(off=(0, 0, -0.330), muzzle=(0, -0.20, h), slung=(0, 0, 0.05))


def executioners_axe():
    # The headsman's: one great bearded blade, a square poll behind it, a black haft.
    haft(-0.42, 0.72, 0.0190, "woodd")
    wrap(-0.100, 0.090, 0.0225, "leather")
    wrap(-0.390, -0.270, 0.0225, "leather")
    profile([(0.555, -0.020), (0.690, -0.020), (0.720, -0.070), (0.800, -0.170), (0.770, -0.225), (0.640, -0.258), (0.500, -0.248), (0.390, -0.205), (0.400, -0.180), (0.490, -0.140), (0.545, -0.080)], 0.0075, "blade")
    box((0, 0.004, 0.622), (0.052, 0.066, 0.140), "iron")
    box((0, 0.052, 0.622), (0.042, 0.040, 0.078), "iron")
    for s in (-1, 1):
        box((s * 0.0075, -0.110, 0.622), (0.0045, 0.110, 0.034), "iron")
    return dict(off=(0, 0, -0.330), muzzle=(0, -0.20, 0.66), slung=(0, 0, 0.05))


def forked_abyssal_sword():
    # A black sword that parts into two points, a notch worn red between them.
    loft([(-0.370, 0, 0.0040, 0.0040), (-0.340, 0, 0.0260, 0.0260), (-0.312, 0, 0.0150, 0.0150)], "iron", n=6, smooth=False)
    loft([(-0.315, 0, 0.0145, 0.0165), (-0.140, 0, 0.0180, 0.0200), (0.060, 0, 0.0155, 0.0180)], "cloth", n=8)
    profile([(0.055, 0.030), (0.020, 0.110), (0.045, 0.165), (0.060, 0.105), (0.095, 0.035), (0.095, -0.035), (0.060, -0.105), (0.045, -0.165), (0.020, -0.110), (0.055, -0.030)], 0.0130, "iron")
    blade([(0.090, 0.040, -0.040), (0.30, 0.036, -0.036), (0.56, 0.046, -0.046)], "irond", 0.0110)
    for s in (-1, 1):
        _curved([(0.545, s * 0.027, 0.0190), (0.72, s * 0.042, 0.0190), (0.88, s * 0.052, 0.0160), (1.02, s * 0.040, 0.0010)], 0.0095, "irond")
        box((s * 0.0098, 0, 0.330), (0.0030, 0.010, 0.380), "ember")
    return dict(off=(0, 0, -0.235), muzzle=(0, 0, 1.02), slung=(0, 0, 0.15))


def great_flail_scourge():
    # A thresher's pole with a spiked beam hanging on a chain from its end.
    haft(-0.44, 0.60, 0.0185)
    wrap(-0.100, 0.090, 0.0220)
    wrap(-0.395, -0.265, 0.0220)
    loft([(0.565, 0, 0.0210, 0.0210), (0.580, 0, 0.0270, 0.0270), (0.620, 0, 0.0230, 0.0230)], "iron", n=8)
    chain([(0, 0, 0.615), (0, -0.030, 0.640), (0, -0.140, 0.640)], r=0.0085, step=0.036)
    tube((0, -0.135, 0.640), (0, -0.150, 0.640), 0.0280, "iron", n=8)
    tube((0, -0.150, 0.640), (0, -0.420, 0.640), 0.0310, "wood", n=8, r1=0.0390)
    for y in (-0.185, -0.375):
        tube((0, y - 0.013, 0.640), (0, y + 0.013, 0.640), 0.0410, "iron", n=8)
    for j, y in enumerate((-0.225, -0.280, -0.335)):
        for i in range(4):
            a = math.pi / 2 * i + (math.pi / 4) * (j % 2)
            c, s = math.cos(a), math.sin(a)
            tube((c * 0.030, y, 0.640 + s * 0.030), (c * 0.075, y, 0.640 + s * 0.075), 0.0105, "steel", n=4, r1=0.0010)
    return dict(off=(0, 0, -0.330), muzzle=(0, -0.42, 0.64), slung=(0, 0, 0.05), hinge=(0, 0, 0.615))


def hellblade():
    # A sword still hot from the forge: a jagged dark blade with fire running down its middle.
    loft([(-0.360, 0, 0.0060, 0.0060), (-0.335, 0, 0.0280, 0.0280), (-0.305, 0, 0.0150, 0.0150)], "irond", n=6, smooth=False)
    loft([(-0.308, 0, 0.0145, 0.0165), (-0.140, 0, 0.0180, 0.0200), (0.060, 0, 0.0155, 0.0180)], "leather", n=8)
    profile([(0.055, 0.030), (0.050, 0.120), (0.100, 0.150), (0.085, 0.095), (0.095, 0.035), (0.095, -0.035), (0.085, -0.095), (0.100, -0.150), (0.050, -0.120), (0.055, -0.030)], 0.0130, "irond")
    profile([(0.090, 0.036), (0.250, 0.044), (0.290, 0.066), (0.330, 0.040), (0.500, 0.044), (0.545, 0.068), (0.585, 0.038), (0.780, 0.036), (1.000, 0.000), (0.820, -0.040), (0.700, -0.042), (0.655, -0.068), (0.615, -0.042), (0.430, -0.046), (0.390, -0.070), (0.350, -0.044), (0.090, -0.036)], 0.0075, "irond")
    for s in (-1, 1):
        x = s * 0.0078
        profile([(0.110, 0.010), (0.260, 0.014), (0.400, 0.006), (0.560, 0.015), (0.700, 0.007), (0.900, 0.001), (0.700, -0.010), (0.560, -0.005), (0.400, -0.014), (0.260, -0.006), (0.110, -0.012)], 0.0016, "ember").location.x = x * BIG
    return dict(off=(0, 0, -0.230), muzzle=(0, 0, 1.0), slung=(0, 0, 0.15))


def coin_hammer():
    # Greed's own: a mould of melted coin for a head, coins standing out of it, more nailed along the haft.
    haft(-0.42, 0.64, 0.0190, "woodd")
    wrap(-0.100, 0.090, 0.0225)
    wrap(-0.390, -0.270, 0.0225)
    h = 0.64
    tube((0, -0.175, h), (0, 0.120, h), 0.0660, "brass", n=8)
    for y in (-0.175, -0.120, 0.060, 0.112):
        tube((0, y - 0.011, h), (0, y + 0.011, h), 0.0760, "brass", n=12)
    for i in range(14):   # the coins
        a, y = i * 2.4, -0.095 + (i % 5) * 0.034
        c, s = math.cos(a), math.sin(a)
        tube((c * 0.058, y, h + s * 0.058), (c * 0.074, y + 0.006, h + s * 0.074), 0.0220, "brass", n=8)
    loft([(h - 0.085, 0, 0.0260, 0.0260), (h + 0.080, 0, 0.0260, 0.0260)], "iron", n=8)
    for z, s in ((0.24, 1), (0.31, -1), (0.38, 1), (0.46, -1)):
        tube((s * 0.012, 0, z), (s * 0.0245, 0, z), 0.0185, "brass", n=8)
    return dict(off=(0, 0, -0.330), muzzle=(0, -0.175, h), slung=(0, 0, 0.05))


def abyssal_claws():
    # Three hooked blades on a bar across the knuckles, one set for each hand.
    tube((-0.045, 0, 0.0), (0.045, 0, 0.0), 0.0120, "leather", n=6)
    for s in (-1, 1):
        tube((s * 0.045, 0, 0.0), (s * 0.045, 0.012, 0.052), 0.0085, "iron", n=5)
    box((0, 0.012, 0.055), (0.112, 0.026, 0.020), "iron")
    for x in (-0.040, 0.0, 0.040):
        _curved([(0.055, 0.012, 0.0130), (0.14, 0.024, 0.0130), (0.24, 0.022, 0.0115), (0.32, 0.000, 0.0085), (0.37, -0.032, 0.0008)], 0.0060, "irond").location.x = x * BIG
    return dict(muzzle=(0, -0.03, 0.37), slung=(0, 0, 0.1))


def shovel():
    # The digger's tool, and what it is used for when they get in: a T handle, a riveted socket, a pressed blade with a worn lip.
    loft([(-0.34, 0, 0.0150, 0.0150), (0.0, 0, 0.0165, 0.0165), (0.34, 0, 0.0165, 0.0165)], "wood", n=8)
    tube((-0.058, 0, -0.350), (0.058, 0, -0.350), 0.0165, "wood", n=8)
    band(-0.335, 0, 0.0200, 0.0200, "iron", w=0.018, square=0)
    loft([(0.255, 0, 0.0190, 0.0190), (0.340, 0, 0.0215, 0.0215), (0.400, 0, 0.0300, 0.0120)], "iron", n=8)
    verts, faces = [], []
    ribs = ((0.365, 0.082, 0.004), (0.385, 0.098, 0.006), (0.500, 0.100, 0.012), (0.590, 0.090, 0.014), (0.660, 0.045, 0.010), (0.685, 0.004, 0.006))
    for side in (0.0045, -0.0045):   # the pan is hollow along its middle
        for z, w, dip in ribs:
            verts += [(x * w, -dip * (1 - abs(x)) * 1.6 + side + 0.006, z) for x in (-1, -0.45, 0.45, 1)]
    n = len(ribs) * 4
    for j in range(len(ribs) - 1):
        for i in range(3):
            a = j * 4 + i
            faces += [(a, a + 1, a + 5, a + 4), (n + a, n + a + 4, n + a + 5, n + a + 1)]
        faces += [(j * 4, j * 4 + 4, n + j * 4 + 4, n + j * 4), (j * 4 + 3, n + j * 4 + 3, n + j * 4 + 7, j * 4 + 7)]
    e = (len(ribs) - 1) * 4
    faces += [(0, n, n + 1, 1), (1, n + 1, n + 2, 2), (2, n + 2, n + 3, 3), (e, e + 1, n + e + 1, n + e), (e + 1, e + 2, n + e + 2, n + e + 1), (e + 2, e + 3, n + e + 3, n + e + 2)]
    mesh(verts, faces, "blade")
    return dict(off=(0, 0, -0.250), muzzle=(0, 0, 0.685), slung=(0, 0, 0.0))


# -- shields: the grip at the origin, the face along +z --
def plate(outline, bow, thick, m, z=0.055, back="iron", rows=6):
    """A sheet bowed across its width, cut to rows of (y, half width); its back a few millimetres behind."""
    verts, faces = [], []
    cols = 7
    for off in (0.0, -thick):
        for y, w in outline:
            for i in range(cols):
                t = -1 + 2 * i / (cols - 1)
                verts.append((t * w, y, z + off - bow * (t * w) ** 2 / 0.09))
    n = len(outline) * cols
    front = [(j * cols + i, j * cols + i + 1, (j + 1) * cols + i + 1, (j + 1) * cols + i) for j in range(len(outline) - 1) for i in range(cols - 1)]
    faces += front + [tuple(n + k for k in reversed(f)) for f in front]
    rim = [i for i in range(cols)] + [j * cols + cols - 1 for j in range(1, len(outline))] + [(len(outline) - 1) * cols + i for i in range(cols - 2, -1, -1)] + [j * cols for j in range(len(outline) - 2, 0, -1)]
    faces += [(rim[k], rim[(k + 1) % len(rim)], n + rim[(k + 1) % len(rim)], n + rim[k]) for k in range(len(rim))]
    return mesh(verts, faces, m)


def at_face(x, y, bow, z=0.055):
    return (x, y, z - bow * x * x / 0.09)


def straps(z=0.049):   # the bar in the fist and a strap for the forearm
    tube((-0.052, 0, 0), (0.052, 0, 0), 0.0135, "leather", n=8)
    for s in (-1, 1):
        tube((s * 0.052, 0, 0), (s * 0.060, 0, z), 0.0085, "iron", n=5)


def trench_shield():
    # Boiler plate cut square with its corners off, a view slit, two riveted bars across it and the paint knocked from its edges.
    bow = 0.030
    plate([(-0.350, 0.150), (-0.320, 0.190), (0.270, 0.200), (0.330, 0.180), (0.360, 0.120)], bow, 0.010, "plate")
    for y in (-0.190, 0.090):
        plate([(y - 0.026, 0.197), (y + 0.026, 0.197)], bow, 0.014, "iron", z=0.063)
        for x in (-0.165, -0.055, 0.055, 0.165):
            ball(at_face(x, y, bow, 0.064), 0.0115, "iron", n=6)
    plate([(0.232, 0.080), (0.258, 0.080)], bow, 0.004, "black", z=0.057)
    plate([(0.264, 0.094), (0.282, 0.094)], bow, 0.010, "iron", z=0.066)
    plate([(-0.052, 0.070), (-0.030, 0.088), (0.030, 0.088), (0.052, 0.070)], bow, 0.016, "iron", z=0.074)
    straps()
    return dict(muzzle=(0, 0.36, 0.055), slung=(0, 0, 0.0))


def heavy_ballistic_shield():
    # A door of armour: chin to shin, two plates lapped, a glass port in an iron frame, a rail to rest a gun on.
    bow = 0.045
    plate([(-0.560, 0.190), (-0.530, 0.215), (-0.080, 0.225)], bow, 0.014, "plate", z=0.062)
    plate([(-0.120, 0.232), (0.310, 0.225), (0.385, 0.205), (0.430, 0.140)], bow, 0.016, "plate", z=0.074)
    for y in (-0.470, -0.100, 0.075):
        plate([(y - 0.022, 0.222), (y + 0.022, 0.222)], bow, 0.022, "iron", z=0.082)
        for x in (-0.190, -0.064, 0.064, 0.190):
            ball(at_face(x, y, bow, 0.083), 0.0130, "iron", n=6)
    plate([(0.190, 0.108), (0.318, 0.108)], bow, 0.020, "iron", z=0.086)
    plate([(0.212, 0.086), (0.296, 0.086)], bow, 0.004, "glass", z=0.0885)
    for x in (-0.030, 0.030):
        box(at_face(x, 0.254, bow, 0.090), (0.010, 0.090, 0.010), "iron")
    tube((-0.120, 0.408, 0.068), (0.120, 0.408, 0.068), 0.0170, "iron", n=6)
    straps(0.062)
    return dict(muzzle=(0, 0.43, 0.06), slung=(0, 0, 0.0))


def holy_icon_shield():
    # A pointed shield faced in brass: a rayed disc over a small arched panel, painted red and pale; no known saint or sign.
    bow = 0.040
    plate([(-0.420, 0.012), (-0.330, 0.085), (-0.180, 0.160), (0.020, 0.205), (0.230, 0.205), (0.290, 0.170), (0.305, 0.060)], bow, 0.013, "cloth")
    for a, b in (((-0.420, 0.0), (-0.330, 0.085)), ((-0.330, 0.085), (-0.180, 0.160)), ((-0.180, 0.160), (0.020, 0.205)), ((0.020, 0.205), (0.230, 0.205)), ((0.230, 0.205), (0.290, 0.170)), ((0.290, 0.170), (0.303, 0.0))):
        for s in (-1, 1):
            tube(at_face(s * a[1], a[0], bow, 0.054), at_face(s * b[1], b[0], bow, 0.054), 0.0125, "brass", n=5)
    for i in range(12):   # the rays
        t = 2 * math.pi * (i + 0.5) / 12
        c, s = math.cos(t), math.sin(t)
        long = 0.150 if i % 2 else 0.115
        tube((c * 0.060, 0.115 + s * 0.060, 0.060 - bow * 0.03), (c * long, 0.115 + s * long, 0.060 - bow * (c * long) ** 2 / 0.09), 0.0085, "brass", n=4, r1=0.0040)
    tube((0, 0.115, 0.052), (0, 0.115, 0.070), 0.0720, "brass", n=16)
    tube((0, 0.115, 0.069), (0, 0.115, 0.074), 0.0520, "bone", n=16)
    tube((0, 0.115, 0.073), (0, 0.115, 0.079), 0.0230, "brass", n=8)
    profile([(0.050, -0.330), (0.050, -0.120), (0.060, -0.120), (0.060, -0.330)], 0.022, "brass")
    straps()
    return dict(muzzle=(0, 0.30, 0.055), slung=(0, 0, 0.0))


def fire_shield():
    # A black iron round with coals behind a grating, horns of flame-cut plate standing off its rim.
    bow = 0.045
    rows = [(math.sin(t) * 0.235, math.cos(t) * 0.235) for t in [math.pi * (-0.5 + k / 8) for k in range(9)]]
    plate([(y, max(0.012, w)) for y, w in rows], bow, 0.013, "irond")
    for i in range(10):
        t = 2 * math.pi * (i + 0.5) / 10
        c, s = math.cos(t), math.sin(t)
        p = at_face(c * 0.222, s * 0.222, bow, 0.052)
        tube(p, (c * 0.310 + s * 0.030, s * 0.310 - c * 0.030, p[2] + 0.018), 0.0210, "iron", n=4, r1=0.0012)
        q = 2 * math.pi * (i + 1.5) / 10
        tube(p, at_face(math.cos(q) * 0.222, math.sin(q) * 0.222, bow, 0.052), 0.0125, "iron", n=5)
    tube((0, 0, 0.050), (0, 0, 0.062), 0.1050, "ember", n=12)
    for x in (-0.066, -0.022, 0.022, 0.066):
        h = math.sqrt(0.110 ** 2 - x * x)
        tube((x, -h, 0.068), (x, h, 0.068), 0.0070, "iron", n=5)
    for i in range(12):
        t, q = 2 * math.pi * i / 12, 2 * math.pi * (i + 1) / 12
        tube((math.cos(t) * 0.110, math.sin(t) * 0.110, 0.064), (math.cos(q) * 0.110, math.sin(q) * 0.110, 0.064), 0.0120, "iron", n=5)
    straps()
    return dict(muzzle=(0, 0.23, 0.055), slung=(0, 0, 0.0))


# -- what is thrown: the body in the fist --
def _stick(m, head, n=10):   # a can on a wooden stick
    loft([(-0.235, 0, 0.0125, 0.0125), (-0.05, 0, 0.0130, 0.0130)], "wood", n=6)
    loft([(-0.252, 0, 0.0120, 0.0120), (-0.246, 0, 0.0155, 0.0155), (-0.228, 0, 0.0155, 0.0155)], "iron", n=6)
    loft([(-0.055, 0, 0.0200, 0.0200), (-0.045, 0, head, head), (0.060, 0, head, head), (0.070, 0, head * 0.8, head * 0.8)], m, n=n)


def frag_grenades():
    # A cast iron egg cut into squares, a brass fuse and its lever.
    loft([(-0.048, 0, 0.012, 0.012), (-0.040, 0, 0.026, 0.026), (-0.010, 0, 0.034, 0.034), (0.020, 0, 0.031, 0.031), (0.040, 0, 0.018, 0.018)], "iron", n=8, smooth=False)
    for z in (-0.026, -0.004, 0.018):
        loft([(z - 0.003, 0, 0.0345, 0.0345), (z + 0.003, 0, 0.0345, 0.0345)], "irond", n=8)
    loft([(0.038, 0, 0.0145, 0.0145), (0.060, 0, 0.0145, 0.0145), (0.066, 0, 0.0100, 0.0100)], "brass", n=6)
    profile([(0.066, 0.008), (0.066, 0.022), (0.030, 0.034), (-0.030, 0.044), (-0.032, 0.038), (0.026, 0.028), (0.052, 0.014)], 0.0060, "steel")
    return dict(slung=(0, 0, 0.0))


def gas_grenades():
    _stick("plate", 0.0340)   # two pale rings on a can: this one is not to be breathed
    for z in (-0.020, 0.030):
        loft([(z - 0.006, 0, 0.0350, 0.0350), (z + 0.006, 0, 0.0350, 0.0350)], "bone", n=10)
    loft([(0.066, 0, 0.0180, 0.0180), (0.085, 0, 0.0150, 0.0150)], "brass", n=8)
    return dict(slung=(0, 0, -0.02))


def incendiary_grenades():
    _stick("cloth", 0.0330)
    loft([(0.066, 0, 0.0240, 0.0240), (0.080, 0, 0.0200, 0.0200)], "iron", n=8)
    loft([(-0.030, 0, 0.0342, 0.0342), (-0.018, 0, 0.0342, 0.0342)], "iron", n=10)
    return dict(slung=(0, 0, -0.02))


def holy_grenade():
    # A brass orb ribbed like a lantern, wax-sealed, a rayed stud for its pin.
    ball((0, 0, 0), 0.0370, "brass", n=10)
    for i in range(3):
        a = math.pi * i / 3
        pts = [(math.cos(t) * math.cos(a) * 0.0385, math.cos(t) * math.sin(a) * 0.0385, math.sin(t) * 0.0385) for t in [2 * math.pi * k / 10 for k in range(11)]]
        for p, q in zip(pts, pts[1:]):
            tube(p, q, 0.0042, "iron", n=4)
    loft([(0.034, 0, 0.0170, 0.0170), (0.050, 0, 0.0150, 0.0150)], "cloth", n=8)
    ball((0, 0, 0.064), 0.0120, "brass", n=6, spikes=6, long=0.012, tip="brass")
    return dict(slung=(0, 0, 0.0))


def molotov_cocktail():
    loft([(-0.110, 0, 0.0300, 0.0300), (-0.100, 0, 0.0350, 0.0350), (0.020, 0, 0.0350, 0.0350), (0.055, 0, 0.0140, 0.0140), (0.095, 0, 0.0130, 0.0130), (0.100, 0, 0.0160, 0.0160), (0.110, 0, 0.0160, 0.0160)], "bottle", n=8)
    loft([(-0.060, 0, 0.0360, 0.0360), (-0.010, 0, 0.0360, 0.0360)], "bone", n=8)
    tube((0, 0, 0.100), (0.004, 0.010, 0.145), 0.0125, "canvas", n=5, r1=0.0085)
    tube((0.004, 0.010, 0.143), (0.006, 0.022, 0.175), 0.0120, "ember", n=5, r1=0.0010)
    return dict(slung=(0, 0, 0.0))


def satchel_charge():
    # A canvas bag of blocks with a cord and a twist igniter, thrown by its strap.
    loft([(-0.012, -0.200, 0.085, 0.075), (0.060, -0.200, 0.085, 0.075)], "sack", n=8, square=0.9, smooth=False)
    box((0, -0.135, 0.026), (0.176, 0.030, 0.088), "sack")
    box((0, -0.180, 0.068), (0.164, 0.075, 0.010), "sack")
    for x in (-0.045, 0.045):
        box((x, -0.185, 0.073), (0.018, 0.090, 0.008), "leather")
        box((x, -0.215, 0.078), (0.022, 0.018, 0.006), "brass")
    for s in (-1, 1):
        tube((s * 0.082, -0.140, 0.024), (s * 0.026, 0.000, 0.006), 0.0085, "leather", n=5)
    tube((-0.030, 0, 0.005), (0.030, 0, 0.005), 0.0105, "leather", n=6)
    tube((0.030, -0.125, 0.050), (0.052, -0.095, 0.085), 0.0050, "bone", n=5)
    tube((0.052, -0.095, 0.085), (0.060, -0.080, 0.105), 0.0085, "brass", n=6)
    return dict(slung=(0, -0.10, 0.0))


def demonic_aura_grenade():
    # A small skull of black iron, the light in it leaking from the eyes.
    loft([(-0.038, 0.004, 0.018, 0.020), (-0.022, 0.006, 0.032, 0.034), (0.006, 0.006, 0.035, 0.036), (0.030, 0.000, 0.028, 0.032), (0.042, -0.006, 0.018, 0.022)], "irond", n=8)
    loft([(-0.004, -0.030, 0.021, 0.014), (0.036, -0.032, 0.017, 0.013)], "bone", n=6, square=0.6)
    for s in (-1, 1):
        ball((s * 0.0145, 0.004, 0.036), 0.0095, "ember", n=6)
        tube((s * 0.022, 0.034, -0.006), (s * 0.036, 0.062, -0.020), 0.0085, "iron", n=4, r1=0.0010)
    tube((0, 0.036, -0.010), (0, 0.058, -0.010), 0.0090, "brass", n=6)
    return dict(slung=(0, 0, 0.0))


def warcross():
    # A four-armed iron cutter with flared, sharpened ends, thrown to come back or not at all.
    for i in range(4):
        a = math.pi / 2 * i
        c, s = math.cos(a), math.sin(a)
        pts = [(0.010, 0.013), (0.075, 0.012), (0.120, 0.046), (0.134, 0.0), (0.120, -0.046), (0.075, -0.012), (0.010, -0.013)]
        profile([(u * c - v * s, u * s + v * c) for u, v in pts], 0.0075, "blade")
    tube((-0.013, 0, 0), (0.013, 0, 0), 0.0270, "brass", n=8)
    return dict(slung=(0, 0, 0.0), muzzle=(0, 0, 0.134))


BLADES = {"trench-club": trench_club, "sword-axe": sword_axe, "trench-knife": trench_knife, "shotel": shotel, "kilij": kilij, "misericordia": misericordia, "sacrificial-blade": sacrificial_blade,
          "blasphemous-staff": blasphemous_staff, "donkeys-jawbone": donkeys_jawbone, "flail-scourge": flail_scourge, "headtaker": headtaker, "bayonet": bayonet,
          "great-hammer-maul": great_hammer_maul, "great-sword-axe": great_sword_axe, "polearm": polearm, "lochaber-axe": lochaber_axe, "tank-splitter-sword": tank_splitter_sword,
          "anti-tank-hammer": anti_tank_hammer, "executioners-axe": executioners_axe, "forked-abyssal-sword": forked_abyssal_sword, "great-flail-scourge": great_flail_scourge,
          "hellblade": hellblade, "coin-hammer": coin_hammer, "abyssal-claws": abyssal_claws, "shovel": shovel}
def _bomb(body, rings, burns):
    # A mortar bomb held up by its tail boom: a fat body, a nose cap, four tin fins under the fist.
    loft([(-0.070, 0, 0.0130, 0.0130), (0.075, 0, 0.0145, 0.0145), (0.110, 0, 0.0330, 0.0330), (0.150, 0, 0.0490, 0.0490), (0.250, 0, 0.0520, 0.0520), (0.310, 0, 0.0400, 0.0400), (0.345, 0, 0.0220, 0.0220)], body, n=10)
    for z in rings[1]:
        loft([(z - 0.008, 0, 0.0535, 0.0535), (z + 0.008, 0, 0.0535, 0.0535)], rings[0], n=10)
    loft([(0.340, 0, 0.0240, 0.0240), (0.365, 0, 0.0210, 0.0210), (0.380, 0, 0.0120, 0.0120)], "brass", n=8)
    for i in range(4):
        a = math.pi / 2 * i + math.pi / 4
        c, s = math.cos(a), math.sin(a)
        mesh([(c * u - s * t, s * u + c * t, z) for t in (-0.0025, 0.0025) for u, z in ((0.008, -0.045), (0.050, -0.070), (0.050, -0.130), (0.008, -0.110))],
             [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "iron", smooth=False)
    loft([(-0.130, 0, 0.0540, 0.0540), (-0.112, 0, 0.0540, 0.0540)], "iron", n=10)
    if burns:   # the fuse is lit
        for x, y, h in ((0.0, 0.0, 0.085), (0.013, 0.008, 0.055), (-0.012, 0.006, 0.060), (0.002, -0.014, 0.050)):
            tube((x, y, 0.372), (x * 1.6, y * 1.6 + 0.004, 0.372 + h), 0.0135, "ember", n=5, r1=0.0010)
    return dict(slung=(0, 0, 0.120), muzzle=(0, 0, 0.40))


def infernal_bomb():
    return _bomb("irond", ("cloth", (0.175, 0.235)), True)


def gas_bombs():
    return _bomb("plate", ("bone", (0.165, 0.200, 0.235)), False)


OTHERS = {"infernal-bomb": infernal_bomb, "gas-bombs": gas_bombs, "trench-shield": trench_shield, "heavy-ballistic-shield": heavy_ballistic_shield, "holy-icon-shield": holy_icon_shield, "fire-shield": fire_shield,
          "frag-grenades": frag_grenades, "gas-grenades": gas_grenades, "incendiary-grenades": incendiary_grenades, "holy-grenade": holy_grenade, "molotov-cocktail": molotov_cocktail,
          "satchel-charge": satchel_charge, "demonic-aura-grenade": demonic_aura_grenade, "warcross": warcross}
WEAPONS = {**GUNS, **BLADES, **OTHERS}
