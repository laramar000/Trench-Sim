"""The Court's own weapons (make_weapons.py's group "court"): original designs, in the frame and with the parts of weapon_shapes.py."""
import math

from mathutils import Vector

import weapon_shapes as ws
from weapon_shapes import ball, band, barrel, box, chain, grip, guard, haft, loft, profile, tube, wrap


def snake(points, radii, m="scale", n=8, sub=5):
    """A smooth round body through points; radii: one a point, or (across, up)."""
    pts, rs = [Vector(p) for p in points], [r if isinstance(r, tuple) else (r, r) for r in radii]
    line, thick = [], []
    for i in range(len(pts) - 1):
        a, b, c, d = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
        for k in range(sub):
            t = k / sub
            line.append(0.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
            thick.append(tuple(rs[i][j] + (rs[i + 1][j] - rs[i][j]) * t for j in (0, 1)))
    line.append(pts[-1]); thick.append(rs[-1])
    verts, side = [], None
    for i, p in enumerate(line):
        d = (line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized()
        side = (d.cross(Vector((0, 1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0))) if side is None else side - d * side.dot(d)).normalized()
        up = side.cross(d)
        for k in range(n):
            a = 2 * math.pi * (k + 0.5) / n
            verts.append(p + side * math.cos(a) * thick[i][0] + up * math.sin(a) * thick[i][1])
    faces = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(len(line) - 1) for i in range(n)]
    return ws.mesh(verts, faces + [tuple(range(n)), tuple((len(line) - 1) * n + i for i in range(n))], m)


def serpent(z, y, k=1.0, x=0.0, m="brass"):
    """A serpent's open jaws round a muzzle at (x, y, z): a flat skull, a dropped jaw, fangs, eyes that burn."""
    def at(p):
        return (x + p[0] * k, y + p[1] * k, z + p[2] * k)
    snake([at((0, 0.010, -0.075)), at((0, 0.020, -0.035)), at((0, 0.026, 0.010)), at((0, 0.018, 0.058)), at((0, 0.008, 0.085))],
          [(0.024 * k, 0.020 * k), (0.041 * k, 0.026 * k), (0.043 * k, 0.020 * k), (0.028 * k, 0.012 * k), (0.012 * k, 0.005 * k)], m, n=8, sub=3)
    snake([at((0, -0.012, -0.050)), at((0, -0.030, -0.010)), at((0, -0.045, 0.030)), at((0, -0.050, 0.060))], [(0.024 * k, 0.014 * k), (0.030 * k, 0.011 * k), (0.022 * k, 0.008 * k), (0.009 * k, 0.004 * k)], m, n=8, sub=3)
    for s in (-1, 1):
        tube(at((s * 0.017, 0.010, 0.056)), at((s * 0.015, -0.022, 0.066)), 0.0055 * k, "bone", n=5, r1=0.0008)
        tube(at((s * 0.014, -0.044, 0.040)), at((s * 0.013, -0.022, 0.046)), 0.0045 * k, "bone", n=5, r1=0.0008)
        ball(at((s * 0.033, 0.034, 0.012)), 0.0085 * k, "ember", n=6)
        tube(at((s * 0.030, 0.036, -0.020)), at((s * 0.046, 0.058, -0.066)), 0.0085 * k, m, n=5, r1=0.0010)       # a horn behind each eye


def ophidian_rifle():
    # A long rifle made like a serpent: a black scaled body winds round the barrel from the butt and swallows the muzzle.
    loft([(-0.43, -0.052, 0.018, 0.050), (-0.41, -0.050, 0.022, 0.058), (-0.30, -0.022, 0.020, 0.030), (-0.20, -0.012, 0.019, 0.026), (-0.09, 0.008, 0.018, 0.028), (-0.03, 0.006, 0.0175, 0.025),
          (0.04, 0.022, 0.022, 0.029), (0.16, 0.028, 0.024, 0.030), (0.34, 0.032, 0.020, 0.023), (0.42, 0.036, 0.014, 0.015)], "woodd", n=8, square=0.35)
    loft([(-0.445, -0.052, 0.019, 0.054), (-0.422, -0.052, 0.0235, 0.061)], "brass", n=8, square=0.35)
    loft([(-0.05, 0.048, 0.016, 0.015), (-0.03, 0.052, 0.021, 0.024), (0.17, 0.052, 0.021, 0.024), (0.20, 0.052, 0.018, 0.018)], "steel", n=8, square=0.5)
    barrel(0.19, 0.93, 0.056, 0.0150, 0.0115)
    ws.bolt(-0.01, 0.055)
    guard(0.0, -0.012, 0.070)
    # its tail along the butt, then coils up the barrel
    snake([(0.0, -0.105, -0.40), (0.020, -0.085, -0.36), (0.0245, -0.050, -0.30), (0.022, -0.020, -0.22), (0.021, 0.012, -0.12), (0.027, 0.030, -0.02), (0.031, 0.040, 0.10), (0.030, 0.040, 0.20)],
          [0.003, 0.009, 0.012, 0.014, 0.015, 0.016, 0.017, 0.018], n=7)
    coil = [(0.030, 0.040, 0.20)]
    for i in range(1, 27):
        a, z = -0.35 + i * 2 * math.pi / 8, 0.20 + i * 0.0255
        r = 0.0300 - 0.004 * i / 26
        coil.append((r * math.cos(a), 0.054 + r * math.sin(a), z))
    snake(coil, [0.018] * 14 + [0.0175 - 0.0002 * i for i in range(13)], n=7, sub=2)
    serpent(0.925, 0.056, 1.15)
    tube((0, 0.056, 0.90), (0, 0.056, 0.985), 0.0125, "steel", n=8)
    loft([(-0.045, 0.112, 0.015, 0.015), (-0.030, 0.112, 0.022, 0.022), (0.020, 0.112, 0.014, 0.014), (0.110, 0.112, 0.014, 0.014), (0.140, 0.112, 0.026, 0.026), (0.200, 0.112, 0.026, 0.026)], "brass", n=10)   # the sight: an eye
    loft([(0.196, 0.112, 0.0215, 0.0215), (0.204, 0.112, 0.0180, 0.0180)], "ember", n=10)
    for z in (0.02, 0.115):
        box((0, 0.084, z), (0.014, 0.040, 0.016), "brass")
    for z in (0.235, 0.395):
        band(z, 0.036, 0.0245, 0.0290, "brass")
    return dict(off=(0, 0.020, 0.330), muzzle=(0, 0.056, 0.985), slung=(0, 0.02, 0.05))


def serpent_assault_gun():
    # Two serpents side by side, spitting by turns: short fat scaled barrels, a drum between them, a flask of venom on top.
    loft([(-0.200, 0.030, 0.030, 0.046), (-0.180, 0.034, 0.042, 0.062), (0.180, 0.036, 0.046, 0.066), (0.215, 0.040, 0.040, 0.052)], "irond", n=8, square=0.85, smooth=False)
    loft([(-0.420, -0.030, 0.019, 0.056), (-0.400, -0.028, 0.023, 0.062), (-0.290, 0.004, 0.020, 0.036), (-0.190, 0.026, 0.020, 0.032)], "woodd", n=8, square=0.35)
    loft([(-0.432, -0.030, 0.020, 0.058), (-0.412, -0.030, 0.0245, 0.065)], "brass", n=8, square=0.35)
    grip(z=-0.010, y=-0.022, m="woodd", long=0.098)
    guard(0.024, -0.026, 0.062)
    for s in (-1, 1):
        snake([(s * 0.030, 0.046, 0.16), (s * 0.034, 0.048, 0.24), (s * 0.036, 0.038, 0.36), (s * 0.036, 0.046, 0.50), (s * 0.038, 0.050, 0.600)], [0.026, 0.031, 0.029, 0.026, 0.024], n=8, sub=4)
        tube((s * 0.038, 0.050, 0.55), (s * 0.038, 0.050, 0.685), 0.0125, "steel", n=8)
        serpent(0.632, 0.050, 0.98, s * 0.040)
    for z in (0.262, 0.432):   # yokes that hold the pair
        loft([(z - 0.012, 0.043, 0.074, 0.038), (z + 0.012, 0.043, 0.074, 0.038)], "brass", n=8, square=0.55)
    tube((0, -0.085, 0.105), (0, -0.085, 0.185), 0.0740, "irond", n=14)                                    # the drum
    for z in (0.100, 0.183):
        tube((0, -0.085, z), (0, -0.085, z + 0.008), 0.0790, "brass", n=14)
    tube((0, -0.085, 0.186), (0, -0.085, 0.205), 0.0230, "brass", n=8)
    for i in range(6):
        a = math.pi / 3 * i
        ball((math.cos(a) * 0.055, -0.085 + math.sin(a) * 0.055, 0.190), 0.0075, "brass", n=5)
    loft([(-0.120, 0.138, 0.012, 0.012), (-0.105, 0.138, 0.034, 0.034), (0.075, 0.138, 0.034, 0.034), (0.095, 0.138, 0.016, 0.016), (0.125, 0.138, 0.016, 0.016)], "venom", n=10)   # the flask, lying in a brass cradle
    for z in (-0.112, -0.015, 0.078):
        tube((0, 0.138, z - 0.007), (0, 0.138, z + 0.007), 0.0375, "brass", n=10)
        box((0, 0.108, z), (0.020, 0.040, 0.014), "brass")
    snake([(0, 0.138, 0.120), (0, 0.142, 0.165), (0, 0.112, 0.215), (0, 0.074, 0.235)], [0.010, 0.010, 0.010, 0.011], "leather", n=6, sub=4)
    tube((0, 0.010, 0.345), (0, -0.092, 0.330), 0.0165, "woodd", n=8, r1=0.0190)                            # the fore grip
    tube((0, 0.020, 0.345), (0, 0.000, 0.344), 0.0230, "brass", n=8)
    return dict(off=(0, -0.045, 0.337), muzzle=(0, 0.050, 0.700), slung=(0, 0.03, 0.12))


def bound_gatling_gun():
    # Six barrels turned by something shut in the breech: a riveted iron cage with a furnace glow behind its bars and a skull bolted on
    # its lid, chains wound round all of it.
    loft([(-0.165, 0.030, 0.034, 0.040), (-0.140, 0.034, 0.062, 0.070), (0.190, 0.034, 0.066, 0.074), (0.215, 0.034, 0.052, 0.058)], "ember", n=8, square=0.55)
    for z in (-0.150, 0.020, 0.200):
        loft([(z - 0.018, 0.034, 0.076, 0.084), (z + 0.018, 0.034, 0.076, 0.084)], "irond", n=8, square=0.55)
    for i in range(10):   # the bars of the cage
        a = 2 * math.pi * (i + 0.5) / 10
        c, s = math.cos(a), math.sin(a)
        k = 1 + (1 / max(abs(c), abs(s)) * 0.93 - 1) * 0.55
        tube((c * k * 0.068, 0.034 + s * k * 0.076, -0.150), (c * k * 0.068, 0.034 + s * k * 0.076, 0.200), 0.0095, "iron", n=5)
    tube((0, 0.034, 0.205), (0, 0.034, 0.250), 0.0640, "irond", n=12)
    for i in range(6):
        a = math.pi / 3 * i
        x, y = math.cos(a) * 0.040, 0.034 + math.sin(a) * 0.040
        tube((x, y, 0.235), (x, y, 0.835), 0.0165, "steel", n=7)
        tube((x, y, 0.815), (x, y, 0.850), 0.0190, "iron", n=7)
        tube((x, y, 0.846), (x, y, 0.8515), 0.0105, "black", n=6)
    tube((0, 0.034, 0.24), (0, 0.034, 0.80), 0.0190, "irond", n=6)
    for z in (0.405, 0.600, 0.785):
        tube((0, 0.034, z - 0.013), (0, 0.034, z + 0.013), 0.0640, "irond", n=12)
        for i in range(6):
            a = math.pi / 3 * (i + 0.5)
            ball((math.cos(a) * 0.063, 0.034 + math.sin(a) * 0.063, z), 0.0070, "iron", n=5)
    loop = []
    for i in range(33):   # chains wound round barrels and breech
        a = i * 2 * math.pi / 8 + 0.4
        r = 0.066 if i < 9 or i > 24 else 0.071
        loop.append((math.cos(a) * r, 0.034 + math.sin(a) * r, 0.285 + i * 0.0145))
    chain(loop[:26], r=0.0070, step=0.034)
    grip(z=-0.030, y=-0.040, m="woodd", long=0.095)
    guard(0.004, -0.044, 0.060)
    tube((0, -0.030, 0.330), (0, -0.115, 0.330), 0.0170, "woodd", n=8, r1=0.0200)
    tube((0, 0.034, 0.316), (0, 0.034, 0.344), 0.0660, "irond", n=12)
    for s in (-1, 1):
        box((s * 0.034, 0.140, -0.090), (0.012, 0.075, 0.014), "iron")
        box((s * 0.034, 0.140, 0.135), (0.012, 0.075, 0.014), "iron")
        tube((s * 0.034, 0.176, -0.105), (s * 0.034, 0.176, 0.150), 0.0105, "iron", n=6)
    # the skull on the lid, looking ahead
    snake([(0, 0.128, 0.020), (0, 0.154, 0.026), (0, 0.158, 0.070), (0, 0.140, 0.104)], [(0.020, 0.020), (0.033, 0.032), (0.031, 0.030), (0.020, 0.014)], "bone", n=8, sub=3)
    box((0, 0.120, 0.092), (0.030, 0.018, 0.032), "bone")
    for s in (-1, 1):
        ball((s * 0.0135, 0.151, 0.0985), 0.0090, "ember", n=6)
    tube((-0.078, 0.034, 0.090), (-0.105, 0.034, 0.090), 0.0150, "iron", n=8)                                # the crank
    box((-0.108, 0.000, 0.090), (0.010, 0.086, 0.020), "iron")
    tube((-0.112, -0.038, 0.090), (-0.160, -0.038, 0.090), 0.0120, "woodd", n=7)
    for i in range(7):   # the belt, down out of the feed
        box((0.082 + 0.006 * math.sin(i * 0.6), 0.040 - 0.026 * i, 0.075), (0.017, 0.021, 0.076), "brass")
    box((0.082, 0.052, 0.075), (0.030, 0.034, 0.092), "irond")
    return dict(off=(0, -0.070, 0.330), muzzle=(0, 0.034, 0.850), slung=(0, 0.03, 0.15))


def torture_instrument():
    # A tormentor's catch-pole: a spiked iron collar that springs shut on a neck, a hook to drag by, a brand kept hot at its foot.
    haft(-0.60, 0.60, 0.0175, "woodd", foot=False)
    wrap(-0.100, 0.095, 0.0215)
    wrap(-0.430, -0.270, 0.0215)
    loft([(0.480, 0, 0.0205, 0.0205), (0.500, 0, 0.0250, 0.0250), (0.610, 0, 0.0230, 0.0230), (0.635, 0, 0.0160, 0.0160)], "irond", n=8)
    c, r = 0.800, 0.150
    ring = [(0, math.sin(a) * r, c - math.cos(a) * r) for a in (math.radians(d) for d in range(-148, 149, 12))]
    snake(ring, [0.0085] + [0.0150] * (len(ring) - 2) + [0.0085], "irond", n=6, sub=1)
    for d in range(-120, 121, 30):   # its teeth, inward
        a = math.radians(d)
        o = Vector((0, math.sin(a), -math.cos(a)))
        q = Vector((0, 0, c)) + o * r
        tube(q - o * 0.008, q - o * 0.066, 0.0105, "steel", n=5, r1=0.0012)
        if abs(d) in (30, 90):
            tube(q + o * 0.008, q + o * 0.040, 0.0095, "steel", n=5, r1=0.0012)
    for s in (-1, 1):   # sprung horns that guide a neck in
        snake([ring[0 if s < 0 else -1], (0, s * 0.105, 0.965), (0, s * 0.155, 1.030)], [0.011, 0.009, 0.002], "steel", n=5, sub=3)
        tube((0, 0, 0.600), (0, s * 0.108, 0.688), 0.0100, "iron", n=6)
    snake([(0, -0.015, 0.500), (0, -0.075, 0.510), (0, -0.130, 0.470), (0, -0.128, 0.405), (0, -0.090, 0.380)], [0.013, 0.012, 0.010, 0.007, 0.001], "steel", n=6, sub=4)   # the drag hook
    chain([(0, 0.022, 0.520), (0.012, 0.060, 0.440), (0.016, 0.052, 0.340), (0, 0.020, 0.270)], r=0.0070, step=0.032)
    tube((0, 0, 0.255), (0, 0, 0.285), 0.0240, "iron", n=8)
    loft([(-0.690, 0, 0.0110, 0.0110), (-0.660, 0, 0.0140, 0.0140), (-0.600, 0, 0.0230, 0.0230), (-0.560, 0, 0.0200, 0.0200)], "irond", n=8)
    tube((0, 0, -0.715), (0, 0, -0.690), 0.0420, "ember", n=8)                                                # the brand: a ring and a bar
    box((0, 0, -0.722), (0.105, 0.018, 0.018), "ember")
    return dict(off=(0, 0, -0.350), muzzle=(0, 0, 1.03), slung=(0, 0, 0.05))


def iron_maiden_flail():
    # A casket of iron spikes swung on a chain: shaped like a hooded mourner, its doors ajar on a glow, a grave's cross-nails for studs.
    haft(-0.46, 0.60, 0.0190, "woodd")
    wrap(-0.100, 0.090, 0.0225)
    wrap(-0.400, -0.270, 0.0225)
    loft([(0.545, 0, 0.0220, 0.0220), (0.565, 0, 0.0290, 0.0290), (0.620, 0, 0.0250, 0.0250)], "irond", n=8)
    chain([(0, 0, 0.612), (0, -0.030, 0.640), (0, -0.150, 0.640)], r=0.0100, step=0.040)
    h = 0.640

    def body(rows, m, n=10, smooth=False):   # rings down the casket: (y, half width, half depth)
        verts = [(math.copysign(abs(math.sin(a)) ** 0.8, math.sin(a)) * w, y, h + math.copysign(abs(math.cos(a)) ** 0.8, math.cos(a)) * d) for y, w, d in rows for a in (2 * math.pi * (i + 0.5) / n for i in range(n))]
        faces = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(len(rows) - 1) for i in range(n)]
        ws.mesh(verts, faces + [tuple(range(n)), tuple((len(rows) - 1) * n + i for i in range(n))], m, smooth=smooth)
    body([(-0.150, 0.012, 0.012), (-0.170, 0.036, 0.034), (-0.205, 0.056, 0.050), (-0.245, 0.058, 0.052), (-0.270, 0.050, 0.046), (-0.290, 0.082, 0.062), (-0.330, 0.096, 0.072), (-0.420, 0.086, 0.070), (-0.520, 0.060, 0.056), (-0.535, 0.050, 0.046)], "irond")
    for y, w, d in ((-0.288, 0.086, 0.066), (-0.400, 0.094, 0.077), (-0.505, 0.070, 0.064)):
        body([(y + 0.010, w, d), (y - 0.010, w, d)], "iron")
    ws.mesh([(x, y, h + z) for x, y, z in ((-0.030, -0.182, 0.050), (0.030, -0.182, 0.050), (0.036, -0.215, 0.060), (0.020, -0.252, 0.062), (-0.020, -0.252, 0.062), (-0.036, -0.215, 0.060), (0, -0.215, 0.074))],
            [(0, 1, 6), (1, 2, 6), (2, 3, 6), (3, 4, 6), (4, 5, 6), (5, 0, 6)], "bone")                                                                   # a smooth blank mask in the hood
    box((0, -0.395, h + 0.070), (0.016, 0.190, 0.020), "ember")                                                 # the doors, ajar
    for s in (-1, 1):
        for y in (-0.320, -0.362, -0.440, -0.478):
            tube((s * 0.048, y, h + 0.050), (s * 0.062, y, h + 0.108), 0.0095, "steel", n=5, r1=0.0012)
            tube((s * 0.048, y, h - 0.050), (s * 0.062, y, h - 0.108), 0.0095, "steel", n=5, r1=0.0012)
        for y in (-0.335, -0.425, -0.480):
            tube((s * 0.070, y, h), (s * 0.135, y - 0.004, h), 0.0110, "steel", n=5, r1=0.0012)
    tube((0, -0.530, h), (0, -0.600, h), 0.0180, "steel", n=6, r1=0.0014)
    return dict(off=(0, 0, -0.335), muzzle=(0, -0.60, h), slung=(0, 0, 0.05), hinge=(0, 0, 0.610))


def jaws_of_iron():
    # A gin trap to be thrown: two toothed half-hoops half shut round a hot plate, on a hub, with a trail of chain.
    tube((0, 0, 0.085), (0, 0, 0.105), 0.0440, "irond", n=10)
    tube((0, 0, 0.104), (0, 0, 0.112), 0.0280, "ember", n=8)
    box((0, 0, 0.088), (0.235, 0.026, 0.016), "iron")
    for s in (-1, 1):
        hoop = []
        for i in range(13):
            a = math.pi * i / 12
            hoop.append((math.cos(a) * 0.108, s * math.sin(a) * 0.075, 0.098 + math.sin(a) * 0.082))
        snake(hoop, [0.0095] * 13, "iron", n=6, sub=1)
        for i in range(1, 12):
            q = Vector(hoop[i])
            d = Vector((-q.x * 0.35, -s * 0.050, 0.030)).normalized()
            tube(q, q + d * 0.040, 0.0100, "steel", n=4, r1=0.0010)
        ball((s * 0.110, 0, 0.094), 0.0170, "irond", n=6)
        snake([(s * 0.040, 0, 0.086), (s * 0.085, 0, 0.060), (s * 0.108, 0, 0.082)], [0.008, 0.010, 0.007], "steel", n=5, sub=3)
    tube((0, 0, 0.085), (0, 0, 0.030), 0.0120, "iron", n=7)
    chain([(0, 0, 0.034), (0, 0, -0.030), (0.006, -0.045, -0.060), (0.004, -0.130, -0.050)], r=0.0070, step=0.030)
    return dict(slung=(0, 0, 0.085), muzzle=(0, 0, 0.18))


def bow_of_lethe():
    # A hunting bow of two black horns on an iron grip, bone at the tips; the string and the arrow on it are a cold light.
    snake([(0, -0.070, 0.004), (0, -0.030, 0), (0, 0.030, 0), (0, 0.070, 0.004)], [(0.017, 0.020), (0.0155, 0.018), (0.0155, 0.018), (0.017, 0.020)], "leather", n=8, sub=2)
    for s in (-1, 1):
        ring = [(0, s * 0.062, 0.002), (0, s * 0.150, 0.045), (0, s * 0.300, 0.050), (0, s * 0.440, -0.040), (0, s * 0.545, -0.130), (0, s * 0.625, -0.110), (0, s * 0.665, -0.040)]
        snake(ring, [(0.020, 0.022), (0.021, 0.026), (0.019, 0.023), (0.016, 0.019), (0.012, 0.014), (0.009, 0.010), (0.002, 0.002)], "horn", n=8, sub=5)
        for y, z, r in ((0.085, 0.014, 0.027), (0.215, 0.053, 0.0265), (0.520, -0.110, 0.0165)):
            tube((0, s * (y - 0.008), z - 0.002), (0, s * (y + 0.008), z + 0.003), r, "irond", n=8)
        for y, z in ((0.150, 0.066), (0.255, 0.074), (0.350, 0.050)):   # barbs along its back
            tube((0, s * y, z - 0.006), (0, s * (y + 0.030), z + 0.050), 0.0095, "bone", n=5, r1=0.0010)
        tube((0, s * 0.560, -0.140), (0, 0, -0.300), 0.0042, "ghost", n=4)
        tube((0, s * 0.545, -0.128), (0, s * 0.572, -0.150), 0.0100, "bone", n=5)
    tube((0, 0.028, -0.302), (0, 0.030, 0.330), 0.0068, "ghost", n=5)                                           # the arrow
    ws.mesh([(0, 0.030, 0.470), (0.030, 0.030, 0.345), (0, 0.052, 0.350), (-0.030, 0.030, 0.345), (0, 0.008, 0.350), (0, 0.030, 0.325)], [(0, 1, 2), (0, 2, 3), (0, 3, 4), (0, 4, 1), (5, 2, 1), (5, 3, 2), (5, 4, 3), (5, 1, 4)], "ghost", smooth=False)
    for i in range(3):
        a = 2 * math.pi * i / 3 + math.pi / 2
        c, s = math.cos(a), math.sin(a)
        ws.mesh([(c * 0.004, 0.028 + s * 0.004, -0.180), (c * 0.036, 0.028 + s * 0.036, -0.225), (c * 0.036, 0.028 + s * 0.036, -0.290), (c * 0.004, 0.028 + s * 0.004, -0.265), (c * 0.004 + 0.003, 0.028 + s * 0.004, -0.222)],
                [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (3, 2, 1, 0)], "ghost", smooth=False)
    return dict(muzzle=(0, 0.030, 0.470), slung=(0, 0, 0))


def barbed_sword():
    # The Praetor's own sword: a yard of black iron eaten into barbs along both edges, a star of spikes for its cross, its grip bound in chain.
    loft([(-0.150, 0, 0.0040, 0.0040), (-0.118, 0, 0.0230, 0.0230), (-0.098, 0, 0.0250, 0.0250), (-0.080, 0, 0.0130, 0.0130)], "iron", n=6, smooth=False)
    loft([(-0.085, 0, 0.0145, 0.0165), (0.0, 0, 0.0170, 0.0190), (0.056, 0, 0.0145, 0.0165)], "leather", n=8)
    for z in (-0.062, -0.030, 0.002, 0.034):
        band(z, 0, 0.0195, 0.0215, "iron", w=0.0045, square=0)
    ball((0, 0, 0.070), 0.0230, "iron", n=6)
    for s in (-1, 1):
        ws.blade([(0.050, s * 0.020 + 0.012, s * 0.020 - 0.012), (0.064, s * 0.075 + 0.008, s * 0.075 - 0.008), (0.100, s * 0.128 + 0.001, s * 0.128 - 0.001)], "iron", 0.0100)
        ws.blade([(0.082, s * 0.012 + 0.010, s * 0.012 - 0.010), (0.130, s * 0.052 + 0.006, s * 0.052 - 0.006), (0.175, s * 0.075 + 0.001, s * 0.075 - 0.001)], "iron", 0.0080)
        tube((s * 0.012, 0, 0.070), (s * 0.062, 0, 0.082), 0.0100, "iron", n=5, r1=0.0010)
    ws.blade([(0.080, 0.020, -0.020), (0.160, 0.027, -0.025), (0.300, 0.025, -0.028), (0.480, 0.026, -0.024), (0.680, 0.021, -0.023), (0.860, 0.017, -0.016), (1.000, 0.001, -0.001)], "blade", 0.0095)
    for z, s, k in ((0.215, 1, 1.0), (0.270, -1, 1.1), (0.355, 1, 1.15), (0.430, -1, 1.0), (0.515, 1, 1.05), (0.595, -1, 1.0), (0.675, 1, 0.9), (0.750, -1, 0.85), (0.825, 1, 0.7)):
        profile([(z + 0.052 * k, s * 0.012), (z + 0.020 * k, s * 0.030), (z - 0.026 * k, s * (0.030 + 0.027 * k)), (z - 0.006 * k, s * 0.026), (z - 0.010 * k, s * 0.012)], 0.0050, "blade")   # barbs, swept back
    for s in (-1, 1):
        box((s * 0.0088, 0, 0.360), (0.0030, 0.008, 0.440), "ember")
    return dict(muzzle=(0, 0, 1.000), slung=(0, 0, 0.10))


PRAETOR = {"barbed-sword": barbed_sword}
COURT = {"ophidian-rifle": ophidian_rifle, "serpent-assault-gun": serpent_assault_gun, "bound-gatling-gun": bound_gatling_gun, "torture-instrument": torture_instrument,
         "iron-maiden-flail": iron_maiden_flail, "jaws-of-iron": jaws_of_iron, "bow-of-lethe": bow_of_lethe}
