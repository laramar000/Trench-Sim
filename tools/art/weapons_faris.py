"""The Mamluk Faris's own weapons (figures_sultanate_mamluk_faris.py), drawn for the common ones he carries (web/src/anim/loadout.ts, `own`): a great
curved sword, a glaive, a saddle axe and a two-lobed hide shield. In the manner and the frame of weapon_shapes.py."""
import math

import weapon_shapes as ws
from weapon_shapes import _curved, haft, loft, mesh, profile, straps, tube, wrap


def rider_greatsword():
    # Broad as a hand, bent back and swelling toward its point; a gilt spine let into it with lozenges, never letters.
    loft([(-0.372, 0, 0.0110, 0.0110), (-0.360, 0, 0.0300, 0.0300), (-0.325, 0, 0.0330, 0.0330), (-0.308, 0, 0.0170, 0.0170)], "brass", n=8)
    loft([(-0.312, 0, 0.0205, 0.0225), (-0.130, 0, 0.0235, 0.0255), (0.050, 0, 0.0210, 0.0235)], "leather", n=8)
    loft([(-0.140, 0, 0.0270, 0.0290), (-0.120, 0, 0.0270, 0.0290)], "brass", n=8)
    loft([(0.040, 0, 0.0260, 0.0360), (0.070, 0, 0.0360, 0.0660), (0.105, 0, 0.0330, 0.0640)], "brass", n=8, square=0.5)
    for s in (-1, 1):   # the guard's arms bend toward the blade, a leaf at each end
        tube((0, s * 0.040, 0.070), (0, s * 0.125, 0.082), 0.0250, "brass", n=6, r1=0.0200)
        profile([(0.074, s * 0.112), (0.096, s * 0.108), (0.140, s * 0.140), (0.146, s * 0.172), (0.104, s * 0.160)], 0.0210, "brass")
    _curved([(0.095, 0.000, 0.060), (0.360, 0.000, 0.063), (0.620, 0.014, 0.074), (0.780, 0.034, 0.094), (0.860, 0.050, 0.116), (0.960, 0.082, 0.094), (1.060, 0.124, 0.054), (1.130, 0.162, 0.002)], 0.0260)
    _curved([(0.100, 0.006, 0.0200), (0.360, 0.006, 0.0200), (0.620, 0.020, 0.0200), (0.760, 0.036, 0.0150), (0.810, 0.044, 0.0020)], 0.0310, "irond")
    for z, y in ((0.200, 0.006), (0.320, 0.006), (0.440, 0.009), (0.560, 0.015), (0.680, 0.026)):
        profile([(z - 0.042, y), (z, y + 0.0220), (z + 0.042, y), (z, y - 0.0220)], 0.0300, "brass")
    return dict(off=(0, 0, -0.230), muzzle=(0, 0.162, 1.13), slung=(0, 0, 0.15))


def rider_glaive():
    # A long back-curved blade on a banded pole, two horns under it, a tuft of pale horsehair below them.
    haft(-0.52, 0.74, 0.0240, "wood")
    wrap(-0.095, 0.095, 0.0280)
    for z in (-0.300, 0.280, 0.420):
        loft([(z - 0.016, 0, 0.0300, 0.0300), (z + 0.016, 0, 0.0300, 0.0300)], "brass", n=8)
    loft([(0.480, 0, 0.0580, 0.0580), (0.560, 0, 0.0600, 0.0600), (0.640, 0, 0.0420, 0.0420), (0.670, 0, 0.0270, 0.0270)], "bone", n=9, smooth=False)
    loft([(0.655, 0, 0.0350, 0.0350), (0.690, 0, 0.0390, 0.0390), (0.720, 0, 0.0330, 0.0360), (0.800, 0, 0.0280, 0.0460)], "brass", n=8)
    for s in (-1, 1):
        tube((0, s * 0.015, 0.705), (0, s * 0.075, 0.722), 0.0200, "brass", n=5, r1=0.0170)
        tube((0, s * 0.075, 0.722), (0, s * 0.105, 0.785), 0.0170, "brass", n=5, r1=0.0030)
    _curved([(0.770, 0.000, 0.048), (0.880, -0.004, 0.066), (1.000, 0.004, 0.084), (1.090, 0.022, 0.078), (1.170, 0.052, 0.046), (1.230, 0.086, 0.002)], 0.0260)
    pen = [(0.460, 0.024), (0.462, 0.170), (0.440, 0.330), (0.375, 0.215), (0.300, 0.300), (0.290, 0.160), (0.300, 0.024)]   # a swallow-tailed pennon, with a slow wave in it
    wave = lambda y, o: 0.030 * math.sin(y * 16) + o
    vs = [(wave(y, o), -y, z) for o in (0.006, -0.006) for z, y in pen]; n = len(pen)
    mesh(vs, [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, n + i, n + (i + 1) % n, (i + 1) % n) for i in range(n)], "field", smooth=False)
    return dict(off=(0, 0, -0.330), muzzle=(0, 0.086, 1.23), slung=(0, 0, 0.0))


def saddle_axe():
    # A rider's axe: a steel-shod haft, a half moon of a blade, a beak behind.
    loft([(-0.185, 0, 0.0110, 0.0110), (-0.176, 0, 0.0230, 0.0230), (-0.150, 0, 0.0230, 0.0230), (-0.142, 0, 0.0150, 0.0150)], "brass", n=8)
    loft([(-0.145, 0, 0.0220, 0.0235), (0.480, 0, 0.0205, 0.0225)], "wood", n=8)
    wrap(-0.120, 0.080, 0.0260)
    for z in (0.160, 0.250):
        loft([(z - 0.010, 0, 0.0260, 0.0280), (z + 0.010, 0, 0.0260, 0.0280)], "brass", n=8)
    loft([(0.325, 0, 0.0310, 0.0330), (0.350, 0, 0.0350, 0.0380), (0.450, 0, 0.0350, 0.0380), (0.475, 0, 0.0310, 0.0330)], "brass", n=8, square=0.5)
    tube((0, 0, 0.475), (0, 0, 0.545), 0.0150, "steel", n=6, r1=0.0015)
    outer = [(0.215, -0.120), (0.255, -0.168), (0.320, -0.196), (0.400, -0.204), (0.480, -0.196), (0.545, -0.168), (0.585, -0.120)]   # a half moon
    inner = [(0.520, -0.126), (0.470, -0.098), (0.440, -0.028), (0.360, -0.028), (0.330, -0.098), (0.280, -0.126)]
    n, m = len(outer), len(inner)
    vs = [(0, y, z) for z, y in outer] + [(x, y, z) for x in (-0.0230, 0.0230) for z, y in inner]
    fs = []
    for o in (n, n + m):   # each side: from the edge to the thick of it
        side = list(range(n)) + [o + i for i in range(m)]
        fs.append(tuple(side))
    fs += [(n + i, n + i + 1, n + m + i + 1, n + m + i) for i in range(m - 1)] + [(n - 1, n, n + m), (0, n + m - 1, n + 2 * m - 1)]
    mesh(vs, fs, "blade", smooth=False)
    profile([(0.372, 0.028), (0.430, 0.028), (0.418, 0.085), (0.380, 0.150), (0.384, 0.085)], 0.0200, "blade")
    return dict(muzzle=(0, -0.10, 0.560), slung=(0, 0, 0.20))


def lobed_shield():
    # Two ovals of pale hide grown into one, notched at head and foot; a gilt rim, four bosses with tassels, a steel star in the middle.
    W, A, H_ = 0.086, 0.138, 0.305   # how far apart the ovals are; each one's half width and half height
    n = 28

    def edge(q):   # from the middle to the outline
        dx, dy = abs(math.sin(q)), math.cos(q)
        a = dx * dx / (A * A) + dy * dy / (H_ * H_)
        b = -dx * W / (A * A)
        return (-b + math.sqrt(b * b - a * (W * W / (A * A) - 1))) / a

    line = [(math.sin(2 * math.pi * i / n) * edge(2 * math.pi * i / n), math.cos(2 * math.pi * i / n) * edge(2 * math.pi * i / n)) for i in range(n)]
    face = lambda x, y, o=0.0: 0.092 - 0.75 * x * x - 0.26 * y * y + o
    vs, fs = [], []
    for f, o in ((0.03, 0.0), (0.42, 0.0), (0.74, 0.0), (1.0, 0.0), (1.0, -0.020), (0.03, -0.020)):
        vs += [(x * f, y * f, face(x * f, y * f, o)) for x, y in line]
    fs = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(5) for i in range(n)] + [tuple(range(n)), tuple(5 * n + i for i in range(n))]
    mesh(vs, fs, "parch")
    for i in range(n):
        (x0, y0), (x1, y1) = line[i], line[(i + 1) % n]
        tube((x0, y0, face(x0, y0, -0.008)), (x1, y1, face(x1, y1, -0.008)), 0.0165, "brass", n=4)
    for x in (-0.118, 0.118):
        for y in (-0.135, 0.145):
            z = face(x, y)
            loft([(z - 0.004, y, 0.036, 0.036, x), (z + 0.008, y, 0.034, 0.034, x), (z + 0.024, y, 0.016, 0.016, x), (z + 0.030, y, 0.003, 0.003, x)], "brass", n=8)
            tube((x, y - 0.026, z + 0.010), (x, y - 0.105, face(x, y - 0.105, 0.012)), 0.0080, "cloth", n=5, r1=0.0170)
    z = face(0, 0)
    pts = [((0.094 if i % 2 == 0 else 0.056) * math.sin(math.pi * i / 8), (0.094 if i % 2 == 0 else 0.056) * math.cos(math.pi * i / 8)) for i in range(16)]
    mesh([(0, 0, z + 0.030)] + [(x, y, z + 0.006) for x, y in pts] + [(x, y, z - 0.012) for x, y in pts], [(0, 1 + i, 1 + (i + 1) % 16) for i in range(16)] + [(1 + i, 17 + i, 17 + (i + 1) % 16, 1 + (i + 1) % 16) for i in range(16)] + [tuple(range(17, 33))], "steel", smooth=False)
    loft([(z + 0.016, 0, 0.030, 0.030), (z + 0.034, 0, 0.026, 0.026), (z + 0.050, 0, 0.010, 0.010), (z + 0.068, 0, 0.002, 0.002)], "brass", n=8)
    straps(0.070)
    return dict(muzzle=(0, 0.30, 0.055), slung=(0, 0, 0.0))


def stout(make, by, long, slung=None):
    """A common gun, thicker by the one and as long by the other: his own make of it, that is seen from across a table."""
    def made():
        told = make()
        for o in ws.PARTS:
            for v in o.data.vertices:
                v.co.x *= by
                v.co.y *= long   # (as built: x, -z, y)
                v.co.z *= by
        return {k: (p[0] * by, p[1] * by, p[2] * long) if isinstance(p, tuple) and len(p) == 3 else p for k, p in told.items()} | ({"slung": slung} if slung else {})
    return made


SHAPES = {"rider-jezzail": stout(ws.jezzail, 1.5, 0.94, (0, 0.03, -0.16)), "rider-pistol": stout(ws.pistol, 1.2, 1.0), "rider-greatsword": rider_greatsword, "rider-glaive": rider_glaive, "saddle-axe": saddle_axe, "lobed-shield": lobed_shield}
