"""Weapons of the Pilgrims' hirelings that are drawn for the one who carries them (make_weapons.py: sister)."""
import weapon_shapes as ws

loft = ws.loft


def mercy_blade():
    # The Battlefield Sister's own misericordia: a long thin blade, its spine raised on both sides, a small drooping guard, a ring for a pommel.
    loft([(-0.072, 0, 0.0120, 0.0135), (-0.010, 0, 0.0150, 0.0170), (0.048, 0, 0.0120, 0.0135)], "leather", n=8)
    loft([(-0.104, 0, 0.0080, 0.0100), (-0.094, 0, 0.0150, 0.0220), (-0.076, 0, 0.0150, 0.0220), (-0.068, 0, 0.0110, 0.0120)], "brass", n=8)
    loft([(0.046, 0, 0.0130, 0.0480), (0.054, 0, 0.0165, 0.0540), (0.066, 0, 0.0130, 0.0440)], "brass", n=8)
    loft([(0.062, 0, 0.0085, 0.0230), (0.090, 0, 0.0080, 0.0250), (0.340, 0, 0.0070, 0.0215), (0.430, 0, 0.0065, 0.0205)], "blade", n=4, square=0, smooth=False)
    loft([(0.430, 0, 0.0065, 0.0205), (0.540, 0, 0.0055, 0.0180), (0.620, 0, 0.0040, 0.0130), (0.680, 0, 0.0006, 0.0008)], "blade", n=4, square=0, smooth=False)
    loft([(0.420, 0.004, 0.0062, 0.0010), (0.490, 0.002, 0.0078, 0.0080), (0.570, 0, 0.0064, 0.0125), (0.632, 0, 0.0046, 0.0100), (0.655, 0, 0.0020, 0.0040)], "blood", n=4, smooth=False)   # it has been used
    return dict(muzzle=(0, 0, 0.680), slung=(0, 0, 0.10))


SISTER = {"mercy-blade": mercy_blade}
