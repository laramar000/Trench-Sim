"""The Witchburner's Gavel of Justice (make_weapons.py: gavel): a judge's gavel as long as a cane, for one hand. The grip is at its foot, so he can
lean on it with its head on the ground, or swing it."""
import weapon_shapes as ws

loft, tube, box = ws.loft, ws.tube, ws.box
HEAD = 0.852


def gavel_of_justice():
    loft([(-0.088, 0, 0.0100, 0.0100), (-0.080, 0, 0.0290, 0.0290), (-0.052, 0, 0.0330, 0.0330), (-0.042, 0, 0.0170, 0.0170)], "brass", n=8)   # the pommel, under his palm
    loft([(-0.046, 0, 0.0180, 0.0180), (0.080, 0, 0.0190, 0.0190), (0.180, 0, 0.0170, 0.0170)], "leather", n=8)
    loft([(0.176, 0, 0.0170, 0.0170), (0.182, 0, 0.0290, 0.0290), (0.202, 0, 0.0290, 0.0290), (0.208, 0, 0.0170, 0.0170)], "brass", n=8)
    loft([(0.204, 0, 0.0200, 0.0200), (0.500, 0, 0.0220, 0.0220), (HEAD - 0.04, 0, 0.0260, 0.0260)], "wood", n=8)
    loft([(0.500, 0, 0.0190, 0.0190), (0.506, 0, 0.0300, 0.0300), (0.524, 0, 0.0300, 0.0300), (0.530, 0, 0.0190, 0.0190)], "brass", n=8)
    loft([(HEAD - 0.120, 0, 0.0230, 0.0230), (HEAD - 0.105, 0, 0.0330, 0.0330), (HEAD - 0.060, 0, 0.0400, 0.0400), (HEAD + 0.066, 0, 0.0340, 0.0340), (HEAD + 0.082, 0, 0.0150, 0.0150)], "iron", n=8)   # the socket, through the head
    prof = [(-0.172, 0.062), (-0.163, 0.078), (-0.118, 0.078), (-0.110, 0.066), (-0.055, 0.060), (0.0, 0.064)]
    for s in (-1, 1):   # the head: a turned barrel of black oak, an iron striking face at each end
        for (y0, r0), (y1, r1) in zip(prof, prof[1:]):
            tube((0, s * y0, HEAD), (0, s * y1, HEAD), r0, "steel" if y1 <= -0.110 else "wood", n=10, r1=r1)
        tube((0, s * 0.040, HEAD), (0, s * 0.054, HEAD), 0.0680, "brass", n=10)
    return dict(muzzle=(0, -0.172, HEAD), slung=(0, 0, 0.35))


GAVEL = {"gavel-of-justice": gavel_of_justice}
