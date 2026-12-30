"""The Alchemist's own sword (make_weapons.py: alchemist)."""
import weapon_shapes as ws


def broad_sabre():
    # A broad bright sabre, widest near its clipped point: made wide so that it is seen from the game's high view.
    ws.loft([(-0.074, 0, 0.0150, 0.0170), (-0.010, 0, 0.0180, 0.0200), (0.048, 0, 0.0150, 0.0170)], "leather", n=8)
    ws.loft([(-0.108, 0, 0.0100, 0.0120), (-0.096, 0, 0.0230, 0.0260), (-0.078, 0, 0.0230, 0.0260), (-0.070, 0, 0.0130, 0.0140)], "brass", n=8)
    ws.loft([(0.044, 0, 0.0160, 0.0660), (0.056, 0, 0.0210, 0.0760), (0.070, 0, 0.0150, 0.0600)], "brass", n=8)
    ws._curved([(0.062, 0.000, 0.030), (0.16, 0.002, 0.030), (0.30, 0.012, 0.032), (0.42, 0.030, 0.038), (0.51, 0.050, 0.046), (0.58, 0.074, 0.038), (0.665, 0.116, 0.002)], 0.0110, "bright")
    return dict(muzzle=(0, 0.116, 0.665), slung=(0, 0, 0.10))


ALCHEMIST = {"broad-sabre": broad_sabre}
