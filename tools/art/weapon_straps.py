"""What a carried weapon is worn in: drawn in the weapon's own frame (weapon_shapes.py), so it is laid on the body with it. The page
stretches each to the weapon it is for (web/src/anim/loadout.ts: WORN)."""
from weapon_shapes import box, loft


def holster():
    # A stiff leather holster over a pistol's barrel (from the guard at z 0.04 to the muzzle at 0.22), a strapped flap thrown back, a loop to the belt.
    loft([(0.030, 0.038, 0.030, 0.050), (0.060, 0.040, 0.030, 0.050), (0.150, 0.046, 0.027, 0.040), (0.230, 0.050, 0.024, 0.032), (0.245, 0.050, 0.018, 0.024)], "hide", n=8, square=0.7)
    loft([(0.040, 0.038, 0.0325, 0.054), (0.054, 0.039, 0.0325, 0.054)], "hided", n=8, square=0.7)
    loft([(0.150, 0.046, 0.0295, 0.043), (0.162, 0.047, 0.0290, 0.042)], "hided", n=8, square=0.7)
    box((0, 0.094, 0.050), (0.026, 0.014, 0.034), "brass")
    return dict(slung=(0, 0, 0))


def scabbard():
    # The mouth of a sheath: a band of leather round the blade, a second below it, joined by a strip (z from the hilt; half as wide as the blade).
    loft([(0.040, 0, 0.022, 0.052), (0.105, 0, 0.022, 0.052)], "hide", n=8, square=0.8)
    loft([(0.034, 0, 0.025, 0.056), (0.050, 0, 0.025, 0.056)], "brass", n=8, square=0.8)
    loft([(0.190, 0, 0.021, 0.048), (0.215, 0, 0.021, 0.048)], "hide", n=8, square=0.8)
    box((0.014, 0, 0.145), (0.010, 0.030, 0.100), "hided")
    box((-0.014, 0, 0.145), (0.010, 0.030, 0.100), "hided")
    return dict(slung=(0, 0, 0))


def frog():
    # A ring of leather a haft hangs through.
    loft([(-0.022, 0, 0.026, 0.026), (0.022, 0, 0.026, 0.026)], "hide", n=8, square=0.3)
    loft([(-0.006, 0, 0.029, 0.029), (0.008, 0, 0.029, 0.029)], "brass", n=8, square=0.3)
    return dict(slung=(0, 0, 0))


def strap():
    # A length of strap, for its leather: the page lays the ribbon round the body itself.
    box((0, 0, 0), (0.044, 0.010, 0.30), "hide")
    return dict(slung=(0, 0, 0))


STRAPS = {"holster": holster, "scabbard": scabbard, "frog": frog, "strap": strap}
