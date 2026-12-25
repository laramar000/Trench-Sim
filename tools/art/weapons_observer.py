"""The Observer's own polearm (make_weapons.py observer): a long spear, its iron head a leaf with barbs swept back. Shapes as in weapon_shapes.py."""
import weapon_shapes as ws


def barbed_spear():
    # Held behind its middle: it hangs low and slantwise before its bearer.
    ws.loft([(-0.86, 0, 0.0090, 0.0090), (-0.845, 0, 0.0230, 0.0230), (-0.760, 0, 0.0230, 0.0230), (-0.750, 0, 0.0185, 0.0185)], "iron", n=7)
    ws.loft([(-0.760, 0, 0.0180, 0.0180), (0.620, 0, 0.0180, 0.0180)], "wood", n=7)
    ws.loft([(-0.110, 0, 0.0215, 0.0215), (0.110, 0, 0.0215, 0.0215)], "leather", n=8)
    ws.loft([(0.560, 0, 0.0220, 0.0220), (0.580, 0, 0.0260, 0.0260), (0.610, 0, 0.0230, 0.0230), (0.740, 0, 0.0170, 0.0170)], "iron", n=8)
    ws.blade([(0.690, 0.014, -0.014), (0.745, 0.052, -0.052), (0.790, 0.055, -0.055), (0.990, 0.001, -0.001)], "blade", 0.0150)
    for s in (-1, 1):   # two pairs of barbs, one across the other
        ws.profile([(0.700, s * 0.012), (0.660, s * 0.012), (0.585, s * 0.078), (0.655, s * 0.050)], 0.0085, "blade")
        ws.mesh([(s * 0.012, -0.008, 0.640), (s * 0.012, 0.008, 0.640), (s * 0.012, 0.008, 0.600), (s * 0.012, -0.008, 0.600), (s * 0.066, 0, 0.535)], [(0, 1, 2, 3), (0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], "blade", smooth=False)
    return dict(off=(0, 0, -0.300), muzzle=(0, 0, 0.99), slung=(0, 0, 0.0))


SPEAR = {"barbed-spear": barbed_spear}
