"""The Yuzbasi's round shield with a bite out of its edge, as it is on his arm (figures_sultanate_yuzbasi.py has it slung on his back):
drawn for the trench shield he carries (web/src/anim/loadout.ts, `own`). In the manner and the frame of weapon_shapes.py."""
import math

from weapon_shapes import ball, loft, mesh, straps, tube

R = 0.262


def outline(n=28):   # the edge, seen from a point inside it: the circle, or the bite's where that comes first
    bx, by, br = R * 0.62, R * 0.74, R * 0.47
    cx, cy = -0.12 * R, -0.16 * R
    out = []
    for i in range(n):
        q = 2 * math.pi * i / n
        dx, dy = math.sin(q), math.cos(q)
        b = cx * dx + cy * dy
        r = -b + math.sqrt(b * b - (cx * cx + cy * cy) + R * R)
        ex, ey = cx - bx, cy - by
        b2 = ex * dx + ey * dy
        k = b2 * b2 - (ex * ex + ey * ey) + br * br
        if k > 0 and -b2 - math.sqrt(k) > 0:
            r = min(r, -b2 - math.sqrt(k))
        out.append((cx + dx * r, cy + dy * r))
    return out, (cx, cy)


def bitten_shield():
    line, (cx, cy) = outline()
    n = len(line)
    z = lambda x, y, o=0.0: 0.052 + 0.055 * (1 - (x * x + y * y) / (R * R)) + o
    vs, fs = [], []
    for f, o in ((0.02, 0.0), (0.60, 0.0), (1.0, 0.0), (1.0, -0.022), (0.02, -0.022)):
        for x, y in line:
            x, y = cx + (x - cx) * f, cy + (y - cy) * f
            vs.append((x, y, z(x, y, o)))
    fs = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(4) for i in range(n)] + [tuple(range(n)), tuple(4 * n + i for i in range(n))]
    mesh(vs, fs, "field")
    for i in range(n):
        (x0, y0), (x1, y1) = line[i], line[(i + 1) % n]
        tube((x0, y0, z(x0, y0, -0.008)), (x1, y1, z(x1, y1, -0.008)), 0.0165, "brass", n=4)
        if i % 2 == 0:
            x, y = cx + (x0 - cx) * 0.905, cy + (y0 - cy) * 0.905
            ball((x, y, z(x, y, 0.002)), 0.0120, "brass", n=5)
    for i in range(12):   # its rays
        a = math.radians(30 * i + 15)
        d, s = (math.sin(a), -math.cos(a)), (math.cos(a), math.sin(a))
        if i in (4, 5):
            continue   # (where the bite is)
        pts = [(d[0] * r + s[0] * w, d[1] * r + s[1] * w) for r, w in ((0.098, -0.017), (0.098, 0.017), (0.200, 0.002), (0.200, -0.002))]
        mesh([(x, y, z(x, y, h)) for h in (0.007, -0.004) for x, y in pts], [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "brass", smooth=False)
    c = z(0, 0)
    loft([(c - 0.01, 0, 0.070, 0.070), (c + 0.010, 0, 0.070, 0.070), (c + 0.022, 0, 0.052, 0.052), (c + 0.044, 0, 0.044, 0.044), (c + 0.062, 0, 0.028, 0.028), (c + 0.072, 0, 0.008, 0.008)], "brass", n=12)
    straps()
    return dict(muzzle=(0, 0.26, 0.055), slung=(0, 0, 0.0))


SHAPES = {"bitten-shield": bitten_shield}
