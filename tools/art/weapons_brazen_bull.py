"""The Brazen Bull's own weapons, made to its hand (figures_sultanate_brazen_bull.py): its guns, each a cast brass barrel in a cradle that its
fist goes into, with a hooked blade slung under it, and its hooked cleaver, drawn for what it carries (web/src/anim/loadout.ts, `own`). In
the manner and the frame of weapon_shapes.py; the page makes them to its size."""
import math

from weapons_sultanate import bronze_shovel
from weapon_shapes import ball, blade, box, loft, mesh, profile, tube

Y = 0.030   # the bore's height over the fist


def ring(z, r, w, m="brass", n=12):   # a hoop, its edges rounded
    loft([(z - w, Y, r, r), (z - w * 0.6, Y, r + 0.012, r + 0.012), (z + w * 0.6, Y, r + 0.012, r + 0.012), (z + w, Y, r, r)], m, n=n)


def gun(z1, r, barrel, bore="black", flutes=0, studs=True):
    """Its cradle (open behind: the forearm goes in), a barrel to z1, a clamp, and the blade under it."""
    n = 12
    outer, inner = [], []
    for z, k in ((-0.215, 0.140), (-0.195, 0.150), (0.060, 0.140), (0.085, 0.118)):   # the housing round the fist
        outer.append((z, k))
    vs = [(k * math.cos(2 * math.pi * (i + 0.5) / n), Y - 0.012 + k * math.sin(2 * math.pi * (i + 0.5) / n), z) for z, k in outer + [(0.060, 0.100), (-0.215, 0.124)] for i in range(n)]
    mesh(vs, [(j * n + i, j * n + (i + 1) % n, ((j + 1) % 6) * n + (i + 1) % n, ((j + 1) % 6) * n + i) for j in range(6) for i in range(n)], "brass")
    ring(-0.190, 0.148, 0.020, "brass")
    ring(-0.110, 0.138, 0.020, "iron")
    ring(0.050, 0.134, 0.020, "iron")
    for i in range(6):   # bolts round it
        a = math.pi * (i + 0.5) / 3
        ball((0.140 * math.cos(a), Y - 0.012 + 0.140 * math.sin(a), -0.045), 0.0190, "iron", n=6)
    tube((0, -0.085, 0), (0, 0.115, 0), 0.0170, "leather", n=7)   # what the fist holds
    loft([(0.070, Y, r * 1.10, r * 1.10), (0.095, Y, r * 1.18, r * 1.18), (0.135, Y, r * 1.18, r * 1.18), (0.150, Y, r, r), (z1 - 0.075, Y, r * 0.94, r * 0.94), (z1 - 0.055, Y, r * 1.20, r * 1.20), (z1 - 0.006, Y, r * 1.24, r * 1.24), (z1, Y, r * 1.16, r * 1.16)], barrel, n=8 if flutes else 14, smooth=not flutes)
    loft([(z1 - 0.010, Y, r * 1.0, r * 1.0), (z1 + 0.004, Y, r * 0.98, r * 0.98)], bore, n=12)
    for k in range(flutes):   # ribs cast along the barrel
        a = 2 * math.pi * k / flutes
        tube((r * 0.98 * math.cos(a), Y + r * 0.98 * math.sin(a), 0.140), (r * 0.94 * math.cos(a), Y + r * 0.94 * math.sin(a), z1 - 0.065), 0.0115, "brass", n=5)
    ring(z1 - 0.038, r * 1.22, 0.034, "brass", n=14)   # its mouth, bright from above
    if studs:
        for i in range(10):
            a = 2 * math.pi * i / 10
            ball(((r * 1.22 + 0.012) * math.cos(a), Y + (r * 1.22 + 0.012) * math.sin(a), z1 - 0.030), 0.0130, "iron", n=5)
    m = 0.150 + (z1 - 0.21) * 0.45
    ring(m, r * 1.02, 0.022, "iron")   # the clamp the blade hangs from
    low = Y - r * 1.05
    for z in (0.090, m):
        box((0, low - 0.016, z), (0.066, 0.085, 0.060), "brass")
        for s in (-1, 1):
            ball((s * 0.036, low - 0.030, z), 0.0130, "iron", n=6)
    # a rail bolted along the barrel's belly from the housing to the mouth, the blade let into it
    z0, zr = 0.060, z1 - 0.050
    box((0, low - 0.004, (z0 + zr) / 2), (0.060, 0.062, zr - z0), "brass")
    for k in range(4):
        for s in (-1, 1):
            ball((s * 0.032, low - 0.010, z0 + 0.030 + (zr - z0 - 0.060) * k / 3), 0.0130, "iron", n=6)
    blade([(z0 - 0.004, low - 0.010, low - 0.060), (z0 + 0.040, low - 0.010, low - 0.110), ((z0 + zr) / 2, low - 0.010, low - 0.145), (zr - 0.020, low - 0.010, low - 0.140), (z1 + 0.020, low - 0.030, low - 0.105), (z1 + 0.070, low - 0.050, low - 0.056)], half=0.0190, m="gore")
    tube((0, Y + r * 1.15, 0.110), (0, Y + r * 1.15 + 0.055, 0.095), 0.0150, "brass", n=7)   # the touch hole's pot
    ball((0, Y + r * 1.15 + 0.062, 0.093), 0.0190, "ember", n=7)
    return dict(muzzle=(0, Y, z1 + 0.003), slung=(0, 0.02, 0.05))


def bull_cannon():   # the siege gun: long, ribbed
    return gun(0.520, 0.100, "iron", flutes=8)


def bull_field_cannon():   # the same cut down, a shot box and a shield plate on it
    d = gun(0.410, 0.100, "iron", flutes=8)
    box((0, Y + 0.165, -0.030), (0.110, 0.075, 0.140), "brass")
    box((0, Y + 0.205, -0.030), (0.120, 0.014, 0.150), "iron")
    return d


def bull_bombard():   # a mortar: more mouth than barrel
    return gun(0.350, 0.128, "brass")


def bull_flame_cannon():   # a furnace throat, two fuel flasks, fire at the lip
    d = gun(0.430, 0.070, "irond", bore="ember")
    for z in (0.210, 0.250, 0.290, 0.330):
        ring(z, 0.076, 0.011)
    for s in (-1, 1):
        loft([(-0.110, Y + 0.095, 0.022, 0.022, s * 0.120), (-0.090, Y + 0.095, 0.046, 0.046, s * 0.120), (0.120, Y + 0.095, 0.046, 0.046, s * 0.120), (0.142, Y + 0.095, 0.020, 0.020, s * 0.120)], "cloth", n=10)
        for z in (-0.050, 0.080):
            loft([(z - 0.010, Y + 0.095, 0.050, 0.050, s * 0.120), (z + 0.010, Y + 0.095, 0.050, 0.050, s * 0.120)], "brass", n=10)
        tube((s * 0.120, Y + 0.095, 0.138), (s * 0.055, Y + 0.030, 0.215), 0.0115, "brass", n=6)
    return d


def bull_cleaver():
    """Its twin blade: two slabs of blade riveted either side of one thick haft, their ends hooked back like a flensing knife's."""
    tube((0, 0, -0.150), (0, 0, 0.150), 0.0230, "leather", n=8)
    loft([(-0.200, 0, 0.018, 0.018), (-0.185, 0, 0.036, 0.036), (-0.155, 0, 0.036, 0.036), (-0.140, 0, 0.024, 0.024)], "brass", n=8)
    loft([(0.120, 0, 0.030, 0.034), (0.140, 0, 0.040, 0.066), (0.180, 0, 0.040, 0.072), (0.200, 0, 0.032, 0.060)], "brass", n=8, square=0.6)
    for s in (-1, 1):   # (broad towards its end, a hook out of its back and a notch below the hook)
        x = s * 0.0150
        blade([(0.185, 0.050, -0.050), (0.235, 0.060, -0.095), (0.330, 0.066, -0.150), (0.430, 0.066, -0.190), (0.520, 0.070, -0.205), (0.590, 0.110, -0.180), (0.625, 0.205, -0.140), (0.650, 0.190, -0.080), (0.690, 0.080, -0.010), (0.715, 0.045, 0.030)], half=0.0125, x=x, m="gore")
        profile([(0.200, 0.040), (0.470, 0.046), (0.510, 0.022), (0.470, -0.004), (0.200, -0.012)], 0.0040, "brass").location.x += s * 0.0285
        for z in (0.250, 0.340, 0.430):
            ball((s * 0.0310, 0.018, z), 0.0145, "iron", n=6)
    return dict(muzzle=(0, 0.04, 0.700), slung=(0, 0, 0.10))


SHAPES = {"bull-cannon": bull_cannon, "bull-field-cannon": bull_field_cannon, "bull-bombard": bull_bombard, "bull-flame-cannon": bull_flame_cannon, "bull-cleaver": bull_cleaver, "bull-shovel": bronze_shovel}
