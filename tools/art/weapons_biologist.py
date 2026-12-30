"""The Combat Biologist's own vivisector (make_weapons.py biologist): a surgeon's knife the length of a man's arm on a pole. Shapes as in weapon_shapes.py."""
import math

import weapon_shapes as ws


def surgeons_glaive():
    # One broad bellied blade ground bright, saw teeth down its back, a blunt hook to hold what it opens, and a phial of what it drinks under its collar.
    ws.haft(-0.780, 0.700, 0.0190, "irond")
    ws.loft([(-0.120, 0, 0.0225, 0.0225), (-0.110, 0, 0.0245, 0.0245), (0.110, 0, 0.0245, 0.0245), (0.120, 0, 0.0225, 0.0225)], "leather", n=8)
    ws.loft([(0.440, 0, 0.0230, 0.0230), (0.450, 0, 0.0400, 0.0400), (0.474, 0, 0.0400, 0.0400), (0.480, 0, 0.0330, 0.0330)], "brass", n=9)
    ws.loft([(0.478, 0, 0.0350, 0.0350), (0.600, 0, 0.0350, 0.0350)], "venom", n=9)
    ws.loft([(0.596, 0, 0.0330, 0.0330), (0.604, 0, 0.0420, 0.0420), (0.632, 0, 0.0420, 0.0420), (0.690, 0, 0.0270, 0.0330), (0.720, 0, 0.0180, 0.0330)], "brass", n=9)
    ws.blade([(0.690, 0.030, -0.030), (0.735, 0.040, -0.070), (0.800, 0.046, -0.138), (0.900, 0.050, -0.166), (1.000, 0.052, -0.160), (1.090, 0.052, -0.116), (1.160, 0.050, -0.036), (1.205, 0.047, 0.044)], "blade", 0.0150)
    teeth = []
    for i in range(6):
        z = 0.845 + i * 0.052
        teeth += [(z, 0.046), (z + 0.010, 0.082), (z + 0.046, 0.046)]
    ws.profile([(0.845, 0.030)] + teeth + [(1.151, 0.030)], 0.0075, "steel")
    ws._curved([(0.655, 0.020, 0.0170), (0.690, 0.070, 0.0165), (0.735, 0.118, 0.0155), (0.795, 0.140, 0.0140), (0.840, 0.120, 0.0110)], 0.0120, "steel")
    a = math.radians(48)   # the blade turned on its pole, half to the front: its breadth is seen from before him and from beside him
    for o in ws.PARTS:
        for v in o.data.vertices:
            x, y = v.co.x, v.co.z
            v.co.x, v.co.z = x * math.cos(a) - y * math.sin(a), x * math.sin(a) + y * math.cos(a)
    return dict(off=(0, 0, -0.320), muzzle=(0, 0.02, 1.19), slung=(0, 0, 0.0))


GLAIVE = {"surgeons-glaive": surgeons_glaive}
