"""The Plague Knight's own polearm and sword (make_weapons.py plague-knight): original designs. Broad pale heads, to be seen from high over the
table. Shapes as in weapon_shapes.py; the stuffs "edge", "eaten" and "gilt" are weapons_cult.py's."""
import math

import weapon_shapes as ws


def _claw(points, r):   # a jointed insect's leg in brass, ending in a point
    for i, (a, b) in enumerate(zip(points, points[1:])):
        ws.tube(a, b, r * (1 - 0.18 * i), "gilt", n=6, r1=r * (1 - 0.18 * (i + 1)) if i < len(points) - 2 else 0.0020)


def stinger_glaive():
    # A long needle for thrusting, under it two broad blades cut as a gnat's wings, a jointed claw behind.
    ws.haft(-0.62, 0.74, 0.0185, "woodd")
    ws.wrap(-0.095, 0.095, 0.0225)
    ws.wrap(-0.430, -0.270, 0.0225)
    for z in (-0.180, 0.180, 0.420):
        ws.loft([(z - 0.014, 0, 0.0200, 0.0200), (z, 0, 0.0255, 0.0255), (z + 0.014, 0, 0.0200, 0.0200)], "gilt", n=8)
    ws.loft([(0.640, 0, 0.0210, 0.0210), (0.655, 0, 0.0300, 0.0300), (0.720, 0, 0.0290, 0.0290), (0.760, 0, 0.0230, 0.0230), (0.800, 0, 0.0280, 0.0280), (0.830, 0, 0.0220, 0.0220)], "gilt", n=8)
    ws.loft([(0.820, 0, 0.0200, 0.0220), (0.980, 0, 0.0170, 0.0190), (1.160, 0, 0.0110, 0.0125), (1.290, 0, 0.0015, 0.0015)], "edge", n=6, smooth=False)   # the needle
    wing = [(0.700, -0.030, -0.052), (0.735, -0.022, -0.118), (0.800, -0.020, -0.172), (0.890, -0.020, -0.196), (0.980, -0.024, -0.186), (1.060, -0.048, -0.150), (1.110, -0.084, -0.112), (1.120, -0.092, -0.098)]
    for a in (-0.95, 0.95):   # a pair of them, spread, so that one shows its flat from wherever it is looked at
        for o in (ws.blade(wing, "eaten", 0.0125), ws.blade([(z, lo + 0.036, lo - 0.006) for z, _, lo in wing[1:-1]], "edge", 0.0090)):
            for v in o.data.vertices:   # (the weapon's x and y are Blender's x and z here)
                x, y = v.co.x, v.co.z
                v.co.x, v.co.z = x * math.cos(a) - y * math.sin(a), x * math.sin(a) + y * math.cos(a)
    for z0, k in ((0.710, 1.0),):
        _claw([(0, 0.018, z0), (0, 0.018 + 0.072 * k, z0 + 0.030), (0, 0.018 + 0.120 * k, z0 - 0.022 * k), (0, 0.018 + 0.128 * k, z0 - 0.100 * k)], 0.0125)
    return dict(off=(0, 0, -0.340), muzzle=(0, 0, 1.29), slung=(0, 0, 0.0))


def stinger_sword():
    # A thrusting sword as broad at the root as a hand, drawn out to a needle; saw teeth down its back; a brass guard of two curled feelers.
    ws.hilt(m="leather", pommel="gilt", guard_=0.030, gm="gilt")
    for s in (-1, 1):
        _claw([(0, 0, 0.040), (0, s * 0.060, 0.046), (0, s * 0.098, 0.082), (0, s * 0.092, 0.130)], 0.0115)
    ribs = [(0.050, 0.030, -0.030), (0.080, 0.044, -0.046), (0.150, 0.046, -0.050), (0.300, 0.036, -0.040), (0.480, 0.024, -0.026), (0.660, 0.012, -0.013), (0.800, 0.001, -0.001)]
    ws.blade(ribs, "edge", 0.0110)
    for i in range(6):   # the teeth
        z = 0.150 + 0.066 * i
        y = 0.046 - 0.072 * (z - 0.150)
        ws.profile([(z, y - 0.010), (z + 0.050, y - 0.012), (z - 0.004, y + 0.022 - 0.0015 * i)], 0.0050, "edge")
    for s in (-1, 1):
        ws.box((s * 0.0085, 0, 0.230), (0.0060, 0.012, 0.260), "black")
    return dict(muzzle=(0, 0, 0.80), slung=(0, 0, 0.10))


SHAPES = {"stinger-glaive": stinger_glaive, "stinger-sword": stinger_sword}   # weapons/plague-knight.glb: only it carries them (`own` in web/src/anim/loadout.ts)
