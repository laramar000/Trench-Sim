"""The Sultanate's own weapons, and the surgeon's saw: shapes in the manner and the frame of weapon_shapes.py (make_weapons.py
builds them into client/assets/weapons/sultanate.glb). The Bull's guns are made to its size by the page (loadout.ts, `big`)."""
import math

from weapon_shapes import (B, BIG, PARTS, _curved, ball, band, barrel, box, flintlock, grip, guard, haft, hilt, loft, mat, mesh, pistol, plate, profile, straps, tube, wrap, wrap_y)


def alaybozan():
    # A squat scatter gun: an eight-sided barrel that swells to a brass mouth, a down-curved butt bound in brass, inlaid with bone.
    loft([(-0.300, -0.074, 0.021, 0.050), (-0.270, -0.066, 0.025, 0.052), (-0.150, -0.020, 0.021, 0.030), (-0.060, 0.008, 0.021, 0.026), (0.050, 0.018, 0.026, 0.031), (0.300, 0.022, 0.024, 0.026), (0.330, 0.026, 0.018, 0.018)], "wood", n=8, square=0.3)
    loft([(-0.318, -0.078, 0.022, 0.050), (-0.290, -0.071, 0.0268, 0.0545)], "brass", n=8, square=0.3)
    loft([(-0.010, 0.054, 0.0250, 0.0250), (0.120, 0.054, 0.0245, 0.0245), (0.135, 0.054, 0.0205, 0.0205), (0.360, 0.054, 0.0225, 0.0225)], "steel", n=8, smooth=False)
    loft([(0.355, 0.054, 0.0255, 0.0255), (0.375, 0.054, 0.0255, 0.0255), (0.440, 0.054, 0.0340, 0.0340), (0.500, 0.054, 0.0560, 0.0560), (0.518, 0.054, 0.0590, 0.0590), (0.522, 0.054, 0.0480, 0.0480)], "brass", n=12)
    loft([(0.5215, 0.054, 0.0470, 0.0470), (0.5235, 0.054, 0.0470, 0.0470)], "black", n=12)
    for z in (0.170, 0.290):
        band(z, 0.040, 0.0275, 0.0365, "brass", w=0.011)
    for s in (-1, 1):
        for z, y in ((-0.215, -0.044), (-0.180, -0.030), (0.215, 0.022), (0.245, 0.022)):
            box((s * 0.0235, y, z), (0.0040, 0.016, 0.016), "bone")
    wrap_y(0.190, 0.272, 0.018, 0.0275, 0.0285, "leather")
    flintlock(0.045)
    guard(y=-0.006)
    return dict(off=(0, 0.012, 0.232), muzzle=(0, 0.054, 0.523), slung=(0, 0.02, 0.05))


def assassins_dagger():
    # A thin black-gripped blade with a slight curve, a fuller down it and a ring to draw it by.
    hilt(-0.070, 0.045, 0.0135, pommel="iron", guard_=0.038, gm="iron")
    for i in range(8):
        a, b = 2 * math.pi * i / 8, 2 * math.pi * (i + 1) / 8
        tube((0, 0.020 * math.sin(a), -0.105 + 0.020 * math.cos(a)), (0, 0.020 * math.sin(b), -0.105 + 0.020 * math.cos(b)), 0.0050, "steel", n=5)
    _curved([(0.050, 0.000, 0.0145), (0.110, -0.002, 0.0160), (0.180, 0.001, 0.0150), (0.260, 0.012, 0.0115), (0.330, 0.028, 0.0010)], 0.0060)
    for s in (-1, 1):
        box((s * 0.0058, 0.000, 0.120), (0.0020, 0.0050, 0.110), "black")
    return dict(muzzle=(0, 0.028, 0.330), slung=(0, 0, 0.06))


def golden_khanjar():
    # A chief's dagger: a gilt waisted hilt with a red stone, a broad blade that hooks upward to its point.
    loft([(-0.090, 0, 0.0300, 0.0300), (-0.078, 0, 0.0330, 0.0330), (-0.055, 0, 0.0170, 0.0170), (-0.010, 0, 0.0145, 0.0145), (0.030, 0, 0.0190, 0.0230), (0.052, 0, 0.0200, 0.0340), (0.060, 0, 0.0150, 0.0300)], "brass", n=10)
    ball((0, 0, -0.092), 0.0150, "blood", n=8)
    for s in (-1, 1):
        ball((s * 0.0185, 0, 0.044), 0.0085, "blood", n=6)
    for z in (-0.038, -0.022, -0.006):
        loft([(z - 0.003, 0, 0.0185, 0.0185), (z + 0.003, 0, 0.0185, 0.0185)], "bone", n=10)
    _curved([(0.056, 0.000, 0.0260), (0.120, -0.010, 0.0270), (0.190, -0.010, 0.0240), (0.250, 0.010, 0.0200), (0.295, 0.045, 0.0150), (0.315, 0.095, 0.0010)], 0.0075)
    _curved([(0.056, 0.000, 0.0070), (0.120, -0.010, 0.0070), (0.190, -0.010, 0.0060), (0.250, 0.010, 0.0040)], 0.0098, "brass")
    return dict(muzzle=(0, 0.095, 0.315), slung=(0, 0, 0.05))


def bow_of_the_mountain():
    # A horn bow taller than most who would draw it, bent back at its tips; half drawn, a long iron-headed arrow on the string.
    GZ = 0.40
    limb = [(0.00, 0.000), (0.10, 0.012), (0.24, -0.018), (0.40, -0.098), (0.52, -0.190), (0.60, -0.245), (0.665, -0.245), (0.715, -0.205)]
    for s in (-1, 1):
        for (y0, z0), (y1, z1), r in zip(limb, limb[1:], (0.0200, 0.0215, 0.0205, 0.0180, 0.0150, 0.0125, 0.0110)):
            tube((0, s * y0, GZ + z0), (0, s * y1, GZ + z1), r, "wood" if r < 0.0208 else "woodd", n=7, r1=r * 0.94)
            tube((0, s * y0, GZ + z0 - r * 0.75), (0, s * y1, GZ + z1 - r * 0.75), r * 0.62, "bone", n=5, r1=r * 0.58)
        for y, z in ((0.155, 0.0), (0.33, -0.058), (0.475, -0.150), (0.60, -0.245)):
            ball((0, s * y, GZ + z), 0.0255 if y < 0.5 else 0.0190, "brass", n=8)
        tube((0, s * 0.690, GZ - 0.226), (0, 0, 0.0), 0.0040, "canvas", n=4)
    tube((0, -0.070, GZ + 0.004), (0, 0.070, GZ + 0.004), 0.0250, "leather", n=8)
    tube((0.004, 0.012, -0.012), (0.004, 0.026, 0.600), 0.0062, "wood", n=6)
    loft([(0.595, 0.026, 0.0085, 0.0085, 0.004), (0.620, 0.026, 0.0100, 0.0220, 0.004), (0.700, 0.028, 0.0010, 0.0010, 0.004)], "steel", n=4, smooth=False)
    for a in (90, 210, 330):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        mesh([(0.004, 0.0135, 0.020), (0.004 + 0.030 * c, 0.0135 + 0.030 * s, 0.012), (0.004 + 0.030 * c, 0.0150 + 0.030 * s, 0.085), (0.004, 0.0165, 0.130)], [(0, 1, 2, 3)], "cloth")
        mesh([(0.0055, 0.0135, 0.020), (0.0055 + 0.030 * c, 0.0135 + 0.030 * s, 0.012), (0.0055 + 0.030 * c, 0.0150 + 0.030 * s, 0.085), (0.0055, 0.0165, 0.130)], [(3, 2, 1, 0)], "cloth")
    return dict(off=(0, 0, GZ), muzzle=(0, 0.028, 0.700), slung=(0, 0, 0.30))


def vivisector():
    # A field surgeon's engine: a motor in a cage at the heel, a driven shaft, a toothed wheel in a guard, and two jaws to hold what it cuts.
    tube((0, 0, -0.330), (0, 0, 0.520), 0.0170, "steel", n=8)
    wrap(-0.085, 0.085, 0.0215)
    wrap(0.255, 0.365, 0.0215)
    loft([(-0.420, -0.012, 0.030, 0.036), (-0.405, -0.012, 0.046, 0.054), (-0.215, -0.012, 0.046, 0.054), (-0.200, -0.012, 0.028, 0.034)], "plate", n=8, square=0.6)
    for z in (-0.385, -0.350, -0.315, -0.280, -0.245):
        loft([(z - 0.006, -0.012, 0.051, 0.059), (z + 0.006, -0.012, 0.051, 0.059)], "iron", n=8, square=0.6)
    tube((0.030, 0.045, -0.250), (0.030, 0.092, -0.330), 0.0120, "irond", n=7)
    tube((-0.030, -0.040, -0.215), (-0.036, -0.030, 0.480), 0.0065, "black", n=5)
    grip(z=0.150, y=-0.010, m="leather", long=0.085)
    c = (0.0, 0.0, 0.640)
    n = 20
    vs, fs = [(-0.0050, c[1], c[2]), (0.0050, c[1], c[2])], []
    for i in range(n * 2):   # the wheel's teeth
        a = math.pi * i / n
        r = 0.140 if i % 2 else 0.116
        vs += [(-0.0040, c[1] + r * math.sin(a), c[2] + r * math.cos(a)), (0.0040, c[1] + r * math.sin(a), c[2] + r * math.cos(a))]
    for i in range(n * 2):
        a, b = 2 + 2 * i, 2 + 2 * ((i + 1) % (n * 2))
        fs += [(0, a, b), (1, b + 1, a + 1), (a, a + 1, b + 1, b)]
    mesh(vs, fs, "blade", smooth=False)
    tube((-0.024, 0, 0.640), (0.024, 0, 0.640), 0.0330, "brass", n=10)
    for s in (-1, 1):
        box((s * 0.0190, 0, 0.560), (0.0090, 0.030, 0.150), "iron")
        profile([(0.500, s * 0.020), (0.560, s * 0.080), (0.640, s * 0.150), (0.760, s * 0.155), (0.840, s * 0.095), (0.850, s * 0.070), (0.815, s * 0.082), (0.750, s * 0.128), (0.650, s * 0.128), (0.585, s * 0.070), (0.530, s * 0.015)], 0.0090, "steel").location.x = 0.021
    loft([(0.480, 0, 0.026, 0.030), (0.500, 0, 0.032, 0.036), (0.540, 0, 0.032, 0.036), (0.552, 0, 0.024, 0.028)], "brass", n=8)
    box((0.0055, -0.080, 0.700), (0.0030, 0.050, 0.040), "blood")
    for o in PARTS:   # held by the forward grip, the other hand at the motor
        o.location += B((0, 0, -0.310 * BIG))
    return dict(off=(0, 0, -0.310), muzzle=(0, 0, 0.470), slung=(0, 0, -0.23))


def _cannon(z1, r, rings, m="brass", mouth=1.35, bore=0.72, cy=0.095):   # a gun's barrel, thick at the breech, its mouth swelled
    loft([(-0.170, cy, r * 0.35, r * 0.35), (-0.150, cy, r * 0.62, r * 0.62), (-0.125, cy, r * 0.40, r * 0.40), (-0.110, cy, r * 1.15, r * 1.15), (0.140, cy, r * 1.12, r * 1.12), (0.155, cy, r * 0.98, r * 0.98),
          (z1 - 0.110, cy, r * 0.84, r * 0.84), (z1 - 0.030, cy, r * mouth, r * mouth), (z1, cy, r * mouth, r * mouth)], m, n=14)
    loft([(z1 - 0.002, cy, r * bore, r * bore), (z1 + 0.003, cy, r * bore, r * bore)], "black", n=14)
    for z in rings:
        k = 1.20 if z < 0.15 else 1.02
        loft([(z - 0.013, cy, r * k, r * k), (z - 0.007, cy, r * (k + 0.07), r * (k + 0.07)), (z + 0.007, cy, r * (k + 0.07), r * (k + 0.07)), (z + 0.013, cy, r * k, r * k)], "iron", n=14)


def _fist(r):   # what the Bull holds it by: a bar under the breech in two iron cheeks
    tube((0, 0, -0.075), (0, 0, 0.075), 0.0190, "leather", n=8)
    for z in (-0.085, 0.085):
        box((0, 0.020, z), (0.038, 0.090 - r * 0.2, 0.018), "iron")


def flame_cannon():
    # A gun that throws fire: a brass throat with cooling rings, a fuel drum either side, a pilot flame at the lip.
    _cannon(0.480, 0.052, (-0.090, 0.120, 0.215, 0.250, 0.285, 0.320), mouth=1.55, bore=1.20)
    _fist(0.052)
    for s in (-1, 1):
        loft([(-0.120, 0.095, 0.030, 0.030, s * 0.098), (-0.100, 0.095, 0.044, 0.044, s * 0.098), (0.110, 0.095, 0.044, 0.044, s * 0.098), (0.130, 0.095, 0.030, 0.030, s * 0.098)], "cloth", n=10)
        for z in (-0.070, 0.080):
            loft([(z - 0.009, 0.095, 0.047, 0.047, s * 0.098), (z + 0.009, 0.095, 0.047, 0.047, s * 0.098)], "iron", n=10)
        tube((s * 0.098, 0.095, 0.125), (s * 0.044, 0.095, 0.205), 0.0110, "brass", n=6)
    loft([(0.440, 0.095, 0.050, 0.050), (0.488, 0.095, 0.058, 0.058), (0.505, 0.095, 0.020, 0.020)], "ember", n=10)
    tube((0, 0.160, 0.300), (0, 0.180, 0.485), 0.0080, "iron", n=6)
    ball((0, 0.180, 0.500), 0.0170, "ember", n=7)
    return dict(muzzle=(0, 0.095, 0.500), slung=(0, 0.02, 0.05))


def thunder_bombard():
    # A mortar carried like a pistol: more mouth than barrel, hooped with iron, studs round its lip.
    _cannon(0.330, 0.086, (-0.090, 0.030, 0.120, 0.205), m="irond", mouth=1.25, bore=0.98, cy=0.125)
    _fist(0.086)
    loft([(0.292, 0.125, 0.1090, 0.1090), (0.300, 0.125, 0.1130, 0.1130), (0.318, 0.125, 0.1130, 0.1130), (0.326, 0.125, 0.1090, 0.1090)], "brass", n=14)
    for i in range(10):
        a = 2 * math.pi * i / 10
        ball((0.111 * math.cos(a), 0.125 + 0.111 * math.sin(a), 0.309), 0.0120, "steel", n=6)
    tube((0, 0.215, -0.050), (0, 0.255, -0.075), 0.0110, "brass", n=7)
    ball((0, 0.262, -0.079), 0.0135, "ember", n=6)
    return dict(muzzle=(0, 0.125, 0.333), slung=(0, 0.02, 0.05))


def titan_twin_blade():
    # Two sword blades as broad as a door plank on one haft, side by side, their points hooked apart.
    haft(-0.300, 0.140, 0.0230, "wood")
    wrap(-0.100, 0.100, 0.0275)
    loft([(-0.345, 0, 0.022, 0.022), (-0.325, 0, 0.040, 0.040), (-0.290, 0, 0.040, 0.040), (-0.275, 0, 0.026, 0.026)], "brass", n=8)
    loft([(0.110, 0, 0.034, 0.050), (0.135, 0, 0.040, 0.112), (0.205, 0, 0.040, 0.120), (0.235, 0, 0.030, 0.105)], "brass", n=8, square=0.6)
    for s in (-1, 1):
        _curved([(0.190, s * 0.062, 0.0420), (0.420, s * 0.062, 0.0400), (0.640, s * 0.066, 0.0440), (0.790, s * 0.080, 0.0500), (0.880, s * 0.110, 0.0360), (0.965, s * 0.158, 0.0015)], 0.0130)
        _curved([(0.200, s * 0.062, 0.0100), (0.420, s * 0.062, 0.0095), (0.640, s * 0.066, 0.0080), (0.740, s * 0.074, 0.0010)], 0.0155, "iron")
        for z in (0.150, 0.190):
            ball((0.040, s * 0.075, z), 0.0110, "iron", n=6)
            ball((-0.040, s * 0.075, z), 0.0110, "iron", n=6)
    box((0, 0, 0.460), (0.020, 0.070, 0.026), "brass")
    return dict(muzzle=(0, 0.11, 0.960), slung=(0, 0, 0.12))


def _grand(z1):
    _cannon(z1, 0.066, (-0.090, 0.120, 0.300, 0.450), mouth=1.38, bore=0.86)
    _fist(0.066)
    for s in (-1, 1):   # the lugs it once lay on a wall by, and lifting rings
        tube((s * 0.060, 0.095, 0.215), (s * 0.118, 0.095, 0.215), 0.0220, "brass", n=8)
        tube((s * 0.022, 0.160, 0.030), (s * 0.022, 0.202, 0.045), 0.0090, "iron", n=6)
    tube((-0.030, 0.202, 0.045), (0.030, 0.202, 0.045), 0.0100, "iron", n=6)
    for s in (-1, 1):
        box((s * 0.0640, 0.095, 0.380), (0.0120, 0.050, 0.060), "bone")


def grand_cannon():
    # A siege gun off a rampart, on two folding legs and a spade so that it can be set down and laid.
    _grand(0.760)
    for s in (-1, 1):
        tube((s * 0.050, 0.050, 0.560), (s * 0.085, -0.120, 0.330), 0.0130, "iron", n=6)
        box((s * 0.086, -0.128, 0.322), (0.040, 0.014, 0.050), "steel")
    box((0, 0.042, 0.560), (0.120, 0.024, 0.034), "iron")
    profile([(-0.100, 0.070), (-0.160, 0.085), (-0.290, 0.062), (-0.360, 0.030), (-0.355, -0.050), (-0.320, -0.055), (-0.260, 0.010), (-0.100, 0.022)], 0.0150, "wood")
    return dict(muzzle=(0, 0.095, 0.765), slung=(0, 0.02, 0.15))


def mobile_grand_cannon():
    # The same gun cut down for the arm: shorter, a shield at its waist, a box of shot at the breech.
    _grand(0.600)
    profile([(0.205, -0.050), (0.222, -0.050), (0.232, 0.215), (0.205, 0.215)], 0.1300, "plate")
    for s in (-1, 1):
        for y in (-0.030, 0.195):
            ball((s * 0.112, y, 0.232), 0.0110, "iron", n=6)
    box((0.100, 0.095, -0.040), (0.070, 0.110, 0.130), "plate")
    box((0.100, 0.156, -0.040), (0.076, 0.016, 0.136), "iron")
    return dict(muzzle=(0, 0.095, 0.605), slung=(0, 0.02, 0.12))


def wall_shard_kalkan():
    # A piece of a fortress wall borne as a shield: dressed stone in courses, one merlon left standing, held in an iron cradle.
    bow = 0.030
    plate([(-0.440, 0.120), (-0.400, 0.190), (-0.220, 0.215)], bow, 0.075, "stone", z=0.085)
    plate([(-0.215, 0.232), (-0.010, 0.226)], bow, 0.080, "stone", z=0.088)
    plate([(-0.004, 0.214), (0.190, 0.222)], bow, 0.075, "stone", z=0.084)
    for x, w, h in ((-0.145, 0.066, 0.330), (0.140, 0.074, 0.385)):   # the merlons
        loft([(0.008, 0.255 + (h - 0.330) / 2, w, h / 2 - 0.095, x), (0.083, 0.255 + (h - 0.330) / 2, w, h / 2 - 0.095, x)], "stone", n=4, square=1.0, smooth=False)
    for y in (-0.300, 0.090):
        plate([(y - 0.022, 0.236), (y + 0.022, 0.236)], bow, 0.018, "iron", z=0.118)
        for x in (-0.180, -0.060, 0.060, 0.180):
            ball((x, y, 0.114 - 0.030 * (x / 0.22) ** 2), 0.0160, "brass", n=6)
    loft([(0.075, -0.110, 0.080, 0.080), (0.112, -0.110, 0.074, 0.074), (0.132, -0.110, 0.030, 0.030)], "brass", n=12)
    straps()
    return dict(muzzle=(0, 0.42, 0.085), slung=(0, 0, 0.0))


def bronze_shovel():
    # A stoker's shovel for a thing of the Bull's size: a square bronze pan on a bound haft.
    haft(-0.420, 0.420, 0.0200, "wood")
    wrap(-0.085, 0.085, 0.0245)
    tube((0, -0.060, -0.425), (0, 0.060, -0.425), 0.0190, "wood", n=8)
    loft([(0.380, 0, 0.030, 0.026), (0.480, 0, 0.034, 0.024)], "iron", n=8)
    vs, fs = [], []
    for z, w, d in ((0.440, 0.040, 0.010), (0.470, 0.120, 0.020), (0.700, 0.128, 0.026), (0.790, 0.110, 0.012)):
        vs += [(-w, d + 0.035, z), (-w * 0.92, d - 0.020, z), (w * 0.92, d - 0.020, z), (w, d + 0.035, z), (w * 0.97, d + 0.035, z), (w * 0.88, d - 0.008, z), (-w * 0.88, d - 0.008, z), (-w * 0.97, d + 0.035, z)]
    for j in range(3):
        fs += [(j * 8 + i, j * 8 + (i + 1) % 8, j * 8 + 8 + (i + 1) % 8, j * 8 + 8 + i) for i in range(8)]
    fs += [tuple(range(8)), tuple(range(24, 32))]
    mesh(vs, fs, "brass", smooth=False)
    return dict(muzzle=(0, 0, 0.790), slung=(0, 0, 0.10))


def sapper_shield():
    # The Sapper's own: a dished round of planks bound in steel, a brass boss, a ring of heavy studs round it.
    n = 20
    dish = lambda q: 0.100 - 0.055 * q * q   # its face, q from the middle to the rim
    loft([(dish(q) - (0.010 if k == 0 else 0), 0, 0.265 * q, 0.265 * q) for k, q in ((0, 0.02), (0, 0.5), (0, 0.97), (1, 0.97), (1, 0.7), (1, 0.4), (1, 0.05))], "wood", n=n)
    loft([(0.028, 0, 0.268, 0.268), (0.030, 0, 0.283, 0.283), (0.050, 0, 0.287, 0.287), (0.062, 0, 0.270, 0.270), (0.064, 0, 0.236, 0.236), (0.056, 0, 0.234, 0.234)], "steel", n=n)
    loft([(0.086, 0, 0.098, 0.098), (0.100, 0, 0.096, 0.096), (0.104, 0, 0.070, 0.070)], "steel", n=14)
    loft([(0.098, 0, 0.068, 0.068), (0.118, 0, 0.058, 0.058), (0.134, 0, 0.034, 0.034), (0.142, 0, 0.012, 0.012), (0.160, 0, 0.001, 0.001)], "brass", n=12)
    for i in range(8):
        a = 2 * math.pi * (i + 0.5) / 8
        ball((0.168 * math.cos(a), 0.168 * math.sin(a), dish(0.63)), 0.0190, "brass", n=7)
    for i in range(12):
        a = 2 * math.pi * i / 12
        ball((0.258 * math.cos(a), 0.258 * math.sin(a), 0.0635), 0.0120, "iron", n=6)
    loft([(0.021, 0, 0.250, 0.250), (0.030, 0, 0.262, 0.262)], "wood", n=n)   # its back: boards, two battens
    for x in (-0.120, 0.120):
        box((x, 0, 0.018), (0.030, 0.400, 0.012), "iron")
    straps(0.024)
    return dict(muzzle=(0, 0.287, 0.05), slung=(0, 0, 0.0))


SAPPER = {"studded-shield": sapper_shield}   # weapons/sapper.glb: only he carries it (web/src/anim/loadout.ts, `own`)


SHAPES = {"alaybozan": alaybozan, "assassins-dagger": assassins_dagger, "golden-khanjar": golden_khanjar, "bow-of-the-mountain": bow_of_the_mountain, "vivisector": vivisector, "flame-cannon": flame_cannon,
          "thunder-bombard": thunder_bombard, "titan-twin-blade": titan_twin_blade, "grand-cannon": grand_cannon, "mobile-grand-cannon": mobile_grand_cannon, "wall-shard-kalkan": wall_shard_kalkan, "bronze-shovel": bronze_shovel}


def round_shield():
    # The Janissary's shield, drawn for the plain one he carries: a domed round of eight leaves, dyed and steel by turns, brass seams between them, a rolled
    # brass rim, a great fluted boss.
    R, dome = 0.300, 0.062
    def at(r, q, off=0.0):
        return (r * math.sin(q), r * math.cos(q), 0.046 + dome * (1 - (r / R) ** 2) + off)
    rs = (0.085, 0.160, 0.235, 0.292)
    for k in range(8):   # the leaves: two faces wide, a hand's breadth of back behind them
        a, vs, n = math.pi / 4 * (k - 0.5), [], 3
        for off in (0.0, -0.012):
            vs += [at(r, a + math.pi / 4 * i / (n - 1), off) for r in rs for i in range(n)]
        m_ = len(rs) * n
        fs = [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(len(rs) - 1) for i in range(n - 1)]
        rim = [0, 1, 2, 5, 8, 11, 10, 9, 6, 3]
        mesh(vs, fs + [tuple(m_ + i for i in reversed(f)) for f in fs] + [(a_, b_, m_ + b_, m_ + a_) for a_, b_ in zip(rim, rim[1:] + rim[:1])], "cloth" if k % 2 else "steel")
        for r0, r1 in zip(rs, rs[1:]):
            tube(at(r0, a, 0.002), at(r1, a, 0.002), 0.0085, "brass", n=4)
        ball(at(0.205, a + math.pi / 8, 0.002), 0.0170, "brass", n=6)
    n = 24
    vs = [at(R + dr, 2 * math.pi * i / n, dz) for dr, dz in ((-0.020, 0.008), (0.002, 0.012), (0.012, -0.004), (-0.004, -0.018), (-0.022, -0.012)) for i in range(n)]
    mesh(vs, [(j * n + i, j * n + (i + 1) % n, ((j + 1) % 5) * n + (i + 1) % n, ((j + 1) % 5) * n + i) for j in range(5) for i in range(n)], "brass")
    loft([(0.078, 0, 0.104, 0.104), (0.090, 0, 0.104, 0.104)], "wood", n=16)
    loft([(0.090, 0, 0.098, 0.098), (0.112, 0, 0.092, 0.092), (0.118, 0, 0.070, 0.070)], "brass", n=16)
    loft([(0.110, 0, 0.066, 0.066), (0.142, 0, 0.056, 0.056), (0.162, 0, 0.026, 0.026), (0.200, 0, 0.003, 0.003)], "steel", n=8, smooth=False)
    straps()
    return dict(muzzle=(0, 0.30, 0.055), slung=(0, 0, 0.0))


JANISSARY = {"round-shield": round_shield}


def hour_knife():
    # The Assassin's own make of his dagger: a bright blade that hooks forward to its point, a dark fuller, brass hours let into its side, a horn grip
    # under a bow that guards the knuckles, a spike for a pommel.
    loft([(-0.150, 0, 0.0020, 0.0020), (-0.105, 0, 0.0100, 0.0100), (-0.092, 0, 0.0190, 0.0190), (-0.080, 0, 0.0150, 0.0150)], "brass", n=7)
    loft([(-0.082, 0, 0.0140, 0.0160), (-0.050, 0, 0.0165, 0.0190), (-0.015, 0, 0.0145, 0.0165), (0.030, 0, 0.0165, 0.0185), (0.050, 0, 0.0150, 0.0180)], "horn", n=8)
    loft([(0.046, 0, 0.0200, 0.0400), (0.056, 0, 0.0220, 0.0460), (0.066, 0, 0.0140, 0.0340)], "brass", n=8)
    bow = [(0.056, -0.042), (0.040, -0.064), (-0.010, -0.070), (-0.060, -0.052), (-0.088, -0.016)]
    for (z0, y0), (z1, y1) in zip(bow, bow[1:]):
        tube((0, y0, z0), (0, y1, z1), 0.0075, "brass", n=5)
    _curved([(0.060, 0.000, 0.0250), (0.110, 0.012, 0.0265), (0.170, 0.018, 0.0290), (0.230, 0.008, 0.0290), (0.290, -0.018, 0.0250), (0.340, -0.056, 0.0180), (0.372, -0.098, 0.0010)], 0.0080, "bright")
    _curved([(0.062, 0.014, 0.0060), (0.110, 0.026, 0.0060), (0.170, 0.032, 0.0060), (0.230, 0.024, 0.0050), (0.270, 0.008, 0.0010)], 0.0100, "steel")
    for z, y in ((0.095, 0.018), (0.135, 0.025), (0.175, 0.028), (0.215, 0.023)):
        for s in (-1, 1):
            box((s * 0.0098, y, z), (0.0030, 0.0130, 0.0130), "brass")
    return dict(muzzle=(0, -0.098, 0.372), slung=(0, 0, 0.06))


def bright_pistol():
    # His pistol: the common one, its steel polished, to stand out from his dark clothes.
    made = pistol()
    for o in PARTS:
        if o.data.materials[0].name in ("steel", "iron"):
            o.data.materials[0] = mat("bright")
    return made


ASSASSIN = {"hour-knife": hour_knife, "bright-pistol": bright_pistol}
