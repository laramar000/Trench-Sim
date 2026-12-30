"""The Combat Biologist's own vivisector (make_weapons.py biologist): a surgeon's knife the length of a man's arm on a pole. Shapes as in weapon_shapes.py."""
import math

import weapon_shapes as ws


def surgeons_glaive():
    # One broad bellied blade ground bright, saw teeth down its back, a blunt hook to hold what it opens, and a phial of what it drinks caged under its
    # collar: four iron bars run past the glass from the pole to the head, so that nowhere does the one seem to come away from the other.
    ws.haft(-0.780, 0.480, 0.0270, "wood")
    for z in (-0.360, 0.240):
        ws.loft([(z - 0.022, 0, 0.0310, 0.0310), (z + 0.022, 0, 0.0310, 0.0310)], "iron", n=8)
    ws.loft([(-0.130, 0, 0.0280, 0.0280), (-0.120, 0, 0.0300, 0.0300), (0.120, 0, 0.0300, 0.0300), (0.130, 0, 0.0280, 0.0280)], "leather", n=8)
    ws.loft([(0.400, 0, 0.0300, 0.0300), (0.420, 0, 0.0360, 0.0360), (0.440, 0, 0.0480, 0.0480), (0.478, 0, 0.0480, 0.0480)], "brass", n=9)
    ws.loft([(0.470, 0, 0.0370, 0.0370), (0.600, 0, 0.0370, 0.0370)], "venom", n=9)
    for x, y in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        ws.box((x * 0.041, y * 0.041, 0.535), (0.020, 0.020, 0.150), "steel")
    ws.loft([(0.594, 0, 0.0490, 0.0490), (0.636, 0, 0.0490, 0.0490), (0.700, 0, 0.0330, 0.0440), (0.760, 0, 0.0230, 0.0440)], "brass", n=9)
    ws.blade([(0.700, 0.044, -0.044), (0.750, 0.054, -0.100), (0.820, 0.060, -0.170), (0.930, 0.066, -0.208), (1.050, 0.068, -0.200), (1.150, 0.068, -0.146), (1.230, 0.066, -0.050), (1.280, 0.062, 0.056)], "honed", 0.0190)
    teeth = []
    for i in range(5):
        z = 0.860 + i * 0.072
        teeth += [(z, 0.056), (z + 0.014, 0.108), (z + 0.064, 0.056)]
    ws.profile([(0.860, 0.036)] + teeth + [(1.220, 0.036)], 0.0095, "honed")
    ws._curved([(0.660, 0.020, 0.0220), (0.700, 0.084, 0.0215), (0.750, 0.142, 0.0200), (0.820, 0.170, 0.0180), (0.872, 0.148, 0.0140)], 0.0150, "steel")
    a = math.radians(48)   # the blade turned on its pole, half to the front: its breadth is seen from before him and from beside him
    for o in ws.PARTS:
        for v in o.data.vertices:
            x, y = v.co.x, v.co.z
            v.co.x, v.co.z = x * math.cos(a) - y * math.sin(a), x * math.sin(a) + y * math.cos(a)
    return dict(off=(0, 0, -0.320), muzzle=(0, 0.03, 1.27), slung=(0, 0, 0.0))


GLAIVE = {"surgeons-glaive": surgeons_glaive}
