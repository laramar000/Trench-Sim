"""The Cult's own weapons (make_weapons.py's group "cult"): original designs, as weapon_shapes.py's
(the same frame, the same helpers). Trench ironmongery that something has moved into: swollen flesh, sores and shell."""
import math

from mathutils import Vector, noise

from weapon_shapes import (_curved, ball, band, barrel, bead, blade, box, chain, grip, guard, haft, hilt, loft, mesh, profile, stock, tube, wrap)

HEX = dict(flesh="9a7f84", fleshl="c4aaa6", fleshd="5a3238", vein="6a3448", pus="c09c30", pusl="f0dc84", pusd="6e5418", chitin="37361f", chitinl="686538",
           chitind="1c1b10", maggot="b8ab84", maggotl="ded6b0", maggotd="7c6c48", gutter="6a1a1c", gutterl="a83a34", verdi="38695a", verdil="5f9d86", verdid="1c3c35", gilt="94702c", giltl="cda850", giltd="54391a")


def paint(m, p, n, ao, C, lit, s):
    """What make_weapons.py's paint() does not know: None if it does."""
    if m == "flesh":   # grey meat, veined, sore in the hollows
        g = noise.noise(p * 46)
        if abs(noise.noise(p * 34 + Vector((3, 9, 1)))) < 0.035:
            return lit(C["vein"], n, ao, p=p)
        if g > 0.50:
            return lit(C["pus"], n, 1.0, True, p)
        return lit(C["fleshd"] if ao < 0.55 or g < -0.42 else (C["fleshl"] if s > 0.55 else C["flesh"]), n, ao, p=p)
    if m == "pus":   # a sac near to bursting: lit from the top left, dark where it swells from
        return C["pusl"] if s > 0.80 else lit(C["pusd"] if ao < 0.55 or s < -0.35 else C["pus"], n, ao, True, p)
    if m == "chitin":   # shell: dark, oily, ringed
        if (noise.noise(p * 18) * 2 + p.y * 95) % 1.0 < 0.16:
            return lit(C["chitind"], n, ao, p=p)
        return lit(C["chitinl"] if s > 0.62 else (C["chitin"] if s > -0.3 else C["chitind"]), n, ao, True, p)
    if m == "maggot":
        if (p.y * 130 + p.x * 40) % 1.0 < 0.2:
            return lit(C["maggotd"], n, ao, p=p)
        return lit(C["maggotl"] if s > 0.5 else C["maggot"], n, ao, p=p)
    if m == "rust":   # iron nearly gone: scabs of rust, a little metal left
        g = noise.noise(p * 55) + 0.5 * noise.noise(p * 160)
        return lit(C["steel"] if g < -0.38 else (C["rustd"] if g > 0.30 or ao < 0.5 else C["rust"]), n, ao, g < -0.38, p)
    if m == "eaten":   # a blade's flat: pale iron, eaten into by rust
        g = noise.noise(p * 16) + 0.5 * noise.noise(p * 60)
        return lit(C["rust"] if g > 0.52 else (C["bladel"].lerp(Vector((1, 1, 0.95)), 0.35) if s > -0.2 else C["bladel"]), n, ao, g < 0.4, p)
    if m == "edge":   # ground bright: what is seen of a blade from above
        return lit(C["bladel"].lerp(Vector((1, 1, 0.95)), 0.7) if s > -0.1 else C["bladel"].lerp(Vector((1, 1, 0.95)), 0.3), n, 1.0, True, p)
    if m == "verdi":   # bronze gone green, brown where it is thin
        g = noise.noise(p * 14) + 0.4 * noise.noise(p * 50)
        return lit(C["giltd"] if g > 0.42 or ao < 0.4 else (C["verdil"] if s > 0.5 or g < -0.45 else (C["verdi"] if s > -0.35 else C["verdid"])), n, ao, p=p)
    if m == "gilt":
        return lit(C["giltl"] if s > 0.4 else (C["gilt"] if s > -0.35 else C["giltd"]), n, ao, True, p)
    if m == "gutter":
        return lit(C["gutterl"] if s > 0.6 or noise.noise(p * 90) > 0.5 else C["gutter"], n, ao, True, p)
    return None


def sac(c, r, m="pus", long=1.0, n=7):   # a round swelling
    x, y, z = c
    k = r * long
    loft([(z - k, y, r * 0.30, r * 0.30, x), (z - k * 0.62, y, r * 0.80, r * 0.80, x), (z, y, r, r, x), (z + k * 0.62, y, r * 0.80, r * 0.80, x), (z + k, y, r * 0.30, r * 0.30, x)], m, n=n)


def vine(points, r0, r1, m="flesh", n=6):   # a soft pipe through points, tapering
    pts = [Vector(p) for p in points]
    sm = []
    for i in range(len(pts) - 1):
        a, b, c, d = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
        for k in range(3):
            t = k / 3
            sm.append(0.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    sm.append(pts[-1])
    verts, faces, N = [], [], len(sm)
    u = (sm[1] - sm[0]).normalized().orthogonal().normalized()
    for i, q in enumerate(sm):
        d = (sm[min(i + 1, N - 1)] - sm[max(i - 1, 0)]).normalized()
        u = (u - d * u.dot(d)).normalized()
        v = d.cross(u)
        r = r0 + (r1 - r0) * i / (N - 1)
        verts += [q + (u * math.cos(2 * math.pi * k / n) + v * math.sin(2 * math.pi * k / n)) * r for k in range(n)]
    for i in range(N - 1):
        faces += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
    return mesh(verts, faces + [tuple(range(n)), tuple(range((N - 1) * n, N * n))], m)


def tooth(a, b, r, m="bone"):
    tube(a, b, r, m, n=4, r1=0.0010)


# -- guns --
def infested_rifle():
    # A line rifle that something nests in: the stock split and swollen, a brood sac where the magazine was, a bone-lipped muzzle.
    stock(0.50, "woodd", butt=-0.39)
    loft([(-0.34, -0.020, 0.028, 0.046), (-0.30, -0.012, 0.037, 0.054), (-0.23, -0.004, 0.036, 0.046), (-0.17, 0.004, 0.024, 0.030)], "flesh", n=8)   # the stock's swelling
    sac((0.030, 0.008, -0.26), 0.017)
    sac((-0.031, -0.010, -0.29), 0.013)
    loft([(-0.040, 0.044, 0.016, 0.015), (-0.015, 0.050, 0.0200, 0.0220), (0.140, 0.052, 0.0200, 0.0220), (0.170, 0.052, 0.016, 0.016)], "iron", n=8)
    barrel(0.16, 0.700, 0.052, 0.0130, 0.0100, "iron")
    loft([(0.055, -0.004, 0.022, 0.012), (0.075, -0.030, 0.034, 0.038), (0.110, -0.040, 0.037, 0.046), (0.150, -0.026, 0.030, 0.034), (0.175, -0.002, 0.018, 0.012)], "pus", n=8)    # the brood sac
    for x in (-1, 1):
        vine([(x * 0.024, 0.020, 0.060), (x * 0.040, -0.024, 0.090), (x * 0.026, -0.050, 0.130), (x * 0.020, 0.012, 0.185)], 0.0070, 0.0050)
    vine([(0.018, 0.040, 0.02), (0.034, 0.060, 0.12), (0.020, 0.078, 0.24), (-0.018, 0.070, 0.36), (-0.022, 0.040, 0.45), (0.010, 0.034, 0.54)], 0.0130, 0.0070)   # wound along the barrel
    vine([(-0.018, 0.034, 0.24), (0.004, 0.012, 0.35), (0.024, 0.044, 0.44), (0.0, 0.072, 0.54), (-0.016, 0.054, 0.63)], 0.0100, 0.0050)
    guard()
    tube((-0.012, 0.052, 0.010), (-0.052, 0.034, 0.004), 0.0062, "steel", n=5)
    loft([(0.655, 0.052, 0.013, 0.013), (0.680, 0.052, 0.026, 0.026), (0.725, 0.052, 0.024, 0.024), (0.735, 0.052, 0.013, 0.013)], "flesh", n=8)   # the muzzle's lips and teeth
    for k in range(6):
        a = 2 * math.pi * k / 6
        c, s = math.cos(a), math.sin(a)
        tooth((c * 0.020, 0.052 + s * 0.020, 0.715), (c * 0.024, 0.052 + s * 0.024, 0.775), 0.0065)
    return dict(off=(0, 0.018, 0.330), muzzle=(0, 0.052, 0.775), slung=(0, 0.02, 0.05), lug=(0, 0.026, 0.660))


def putrid_shotgun():
    # A sawn double gun grown together: two rust-eaten barrels in a sleeve of meat, a row of sores for its load along the top.
    loft([(-0.330, -0.036, 0.020, 0.050), (-0.310, -0.034, 0.024, 0.056), (-0.18, -0.012, 0.023, 0.038), (-0.08, 0.008, 0.020, 0.028), (-0.02, 0.012, 0.023, 0.028), (0.06, 0.022, 0.028, 0.030)], "woodd", n=8, square=0.35)
    loft([(-0.342, -0.036, 0.021, 0.052), (-0.322, -0.036, 0.0255, 0.0575)], "iron", n=8, square=0.35)
    loft([(-0.035, 0.038, 0.026, 0.022), (-0.010, 0.046, 0.036, 0.034), (0.085, 0.048, 0.038, 0.036), (0.110, 0.050, 0.036, 0.028)], "iron", n=8, square=0.6)
    for x in (-0.0215, 0.0215):
        tube((x, 0.054, 0.09), (x, 0.054, 0.560), 0.0215, "iron", n=8, r1=0.0205)
        tube((x, 0.054, 0.545), (x, 0.054, 0.580), 0.0265, "iron", n=8)
        tube((x, 0.054, 0.576), (x, 0.054, 0.5825), 0.0185, "black", n=8)
        profile([(-0.040, 0.066), (-0.058, 0.098), (-0.042, 0.102), (-0.014, 0.074)], 0.0055, "iron").location.x = x
    loft([(0.175, 0.034, 0.030, 0.022), (0.205, 0.034, 0.050, 0.044), (0.290, 0.038, 0.053, 0.048), (0.370, 0.040, 0.047, 0.040), (0.400, 0.044, 0.030, 0.024)], "flesh", n=9)
    for k, (z, r) in enumerate(((0.140, 0.019), (0.200, 0.024), (0.262, 0.026), (0.326, 0.022), (0.384, 0.015))):
        sac((0.010 * (-1) ** k, 0.080, z), r)
    for k, z in enumerate((0.440, 0.492)):   # roots gripping the barrels
        vine([(-0.046, 0.030, z), (-0.044, 0.078, z + 0.010), (0.0, 0.086, z - 0.006), (0.044, 0.078, z + 0.010), (0.046, 0.030, z)], 0.0090, 0.0060, n=5)
    guard(long=0.090)
    return dict(off=(0, 0.000, 0.290), muzzle=(0, 0.054, 0.5825), slung=(0, 0.02, 0.05), lug=(0, 0.024, 0.500))


def corruption_belcher():
    # A sprayer: a copper still full of bile slung under a wide nozzle that has grown lips, its bellows a lung.
    loft([(-0.200, 0.020, 0.020, 0.026), (-0.180, 0.022, 0.030, 0.036), (0.060, 0.026, 0.032, 0.038), (0.085, 0.030, 0.022, 0.026)], "iron", n=8, square=0.4)
    grip(0.0, 0.0)
    guard(0.022, -0.002, 0.060)
    loft([(-0.420, 0.010, 0.030, 0.034), (-0.390, 0.012, 0.068, 0.078), (-0.300, 0.018, 0.080, 0.090), (-0.220, 0.020, 0.062, 0.068), (-0.190, 0.022, 0.028, 0.030)], "flesh", n=9)    # the lung behind
    for z in (-0.355, -0.300, -0.245):
        band(z, 0.016, 0.078 if z < -0.26 else 0.070, 0.087 if z < -0.26 else 0.078, "irond", w=0.006, square=0)
    barrel(0.08, 0.480, 0.032, 0.0240, 0.0260, "brass")
    for z in (0.20, 0.30, 0.40):
        band(z, 0.032, 0.0315, 0.0315, "iron", w=0.008, square=0)
    loft([(0.470, 0.032, 0.026, 0.026), (0.520, 0.032, 0.046, 0.046), (0.600, 0.032, 0.066, 0.066), (0.625, 0.032, 0.058, 0.058), (0.600, 0.032, 0.036, 0.036)], "flesh", n=10)    # the mouth
    loft([(0.590, 0.032, 0.050, 0.050), (0.611, 0.032, 0.050, 0.050)], "gutter", n=10)
    for k in range(9):
        a = 2 * math.pi * k / 9
        c, s = math.cos(a), math.sin(a)
        tooth((c * 0.053, 0.032 + s * 0.053, 0.605), (c * 0.040, 0.032 + s * 0.040, 0.665), 0.0080)
    ball((0, -0.092, 0.210), 0.080, "brass", n=10)    # the still
    loft([(0.185, -0.092, 0.0825, 0.0825), (0.235, -0.092, 0.0825, 0.0825)], "iron", n=10)
    ball((0.052, -0.080, 0.262), 0.036, "glass", n=8)
    sac((-0.066, -0.060, 0.17), 0.026)
    sac((-0.046, -0.130, 0.25), 0.020)
    vine([(0, -0.030, 0.285), (0, -0.050, 0.345), (0.010, -0.010, 0.420), (0.0, 0.010, 0.480)], 0.0160, 0.0130, "gutter")
    vine([(-0.050, -0.040, 0.150), (-0.075, 0.020, 0.040), (-0.060, 0.040, -0.120), (-0.030, 0.030, -0.215)], 0.0130, 0.0130, "gutter")
    tube((0, 0.060, 0.330), (0, 0.120, 0.330), 0.0090, "iron", n=6)
    tube((-0.045, 0.122, 0.330), (0.045, 0.122, 0.330), 0.0130, "leather", n=7)
    return dict(off=(0, 0.004, 0.330), muzzle=(0, 0.032, 0.640), slung=(0, 0.02, 0.05))


def viscera_cannon():
    from weapon_shapes import BIG, PARTS
    first = len(PARTS)
    # A squat bombard that is loaded by hand from the gunner's own paunch: a gilt barrel like a bell, hooped in green bronze, a hopper of offal, ropes of gut.
    loft([(-0.300, 0.020, 0.024, 0.024), (-0.280, 0.022, 0.052, 0.052), (-0.200, 0.024, 0.064, 0.064), (-0.060, 0.030, 0.070, 0.070), (0.060, 0.034, 0.066, 0.066)], "gilt", n=10)
    grip(0.0, -0.028)
    guard(0.022, -0.030, 0.060)
    loft([(0.050, 0.034, 0.060, 0.060), (0.080, 0.034, 0.058, 0.058), (0.430, 0.034, 0.048, 0.048), (0.490, 0.034, 0.058, 0.058), (0.560, 0.034, 0.104, 0.104), (0.580, 0.034, 0.104, 0.104)], "gilt", n=12)
    loft([(0.570, 0.034, 0.086, 0.086), (0.5825, 0.034, 0.086, 0.086)], "gutter", n=12)
    loft([(0.575, 0.034, 0.064, 0.064), (0.5840, 0.034, 0.064, 0.064)], "black", n=12)
    for z in (0.075, 0.355, 0.480):
        band(z, 0.034, 0.066 if z < 0.3 else 0.061, 0.066 if z < 0.3 else 0.061, "verdi", w=0.020, square=0)
    for o in PARTS[first:]:   # the barrel, fat: it is seen from the table
        if o.data.materials[0].name.split(".")[0] in ("gilt", "gutter", "black", "verdi"):
            for q in o.data.vertices:   # (in Blender's frame, where up is z)
                q.co = Vector((q.co.x * 1.32, q.co.y, 0.034 * BIG + (q.co.z - 0.034 * BIG) * 1.32))
    mesh([(x * w, y, z0 + zz * d) for y, w, z0, d in ((0.080, 0.036, -0.090, 0.052), (0.190, 0.078, -0.090, 0.098)) for x, zz in ((-1, -1), (1, -1), (1, 1), (-1, 1))],    # the hopper
         [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (0, 1, 2, 3)], "verdi", smooth=False)
    for (x, y, z, r, m) in ((0.0, 0.186, -0.09, 0.052, "gutter"), (0.040, 0.192, -0.135, 0.032, "flesh"), (-0.036, 0.194, -0.040, 0.034, "flesh"), (-0.030, 0.196, -0.140, 0.026, "gutter"), (0.036, 0.200, -0.050, 0.024, "pus")):
        sac((x, y, z), r, m)
    tooth((0.012, 0.19, -0.10), (0.038, 0.262, -0.115), 0.0095)
    vine([(0.050, 0.196, -0.030), (0.090, 0.150, 0.030), (0.078, 0.060, 0.100), (0.066, -0.030, 0.190), (0.030, -0.050, 0.290), (-0.040, -0.010, 0.360), (-0.050, 0.060, 0.410)], 0.0170, 0.0130, "gutter")
    vine([(-0.060, 0.190, -0.140), (-0.098, 0.110, -0.170), (-0.082, 0.010, -0.130), (-0.070, -0.040, -0.030)], 0.0150, 0.0110, "flesh")
    sac((0.052, -0.018, -0.14), 0.026)
    tube((0, 0.080, 0.300), (0, 0.140, 0.300), 0.0100, "iron", n=6)
    tube((-0.055, 0.142, 0.300), (0.055, 0.142, 0.300), 0.0140, "leather", n=7)
    return dict(off=(0, -0.024, 0.300), muzzle=(0, 0.034, 0.5825), slung=(0, 0.02, 0.05))


def swarm_caster():
    # A hive on a stock: a paper nest in an iron cage, three reed barrels, things crawling out of them.
    loft([(-0.350, -0.030, 0.019, 0.050), (-0.330, -0.028, 0.023, 0.056), (-0.19, -0.004, 0.021, 0.036), (-0.09, 0.010, 0.018, 0.027), (0.02, 0.020, 0.024, 0.030)], "woodd", n=8, square=0.35)
    loft([(-0.362, -0.030, 0.020, 0.052), (-0.342, -0.030, 0.0245, 0.0575)], "brass", n=8, square=0.35)
    loft([(0.000, 0.034, 0.030, 0.030), (0.030, 0.040, 0.064, 0.064), (0.100, 0.044, 0.084, 0.084), (0.180, 0.044, 0.076, 0.076), (0.240, 0.042, 0.050, 0.050), (0.265, 0.042, 0.034, 0.034)], "maggot", n=10)    # the nest
    for k in range(6):   # its cage
        a = 2 * math.pi * (k + 0.5) / 6
        c, s = math.cos(a), math.sin(a)
        pts = [(c * r, 0.043 + s * r, z) for z, r in ((-0.010, 0.030), (0.032, 0.072), (0.100, 0.092), (0.182, 0.084), (0.262, 0.044))]
        for u, v in zip(pts, pts[1:]):
            tube(u, v, 0.0062, "iron", n=4)
    for a, z, r in ((0.6, 0.105, 0.084), (2.3, 0.150, 0.080), (4.0, 0.080, 0.078), (5.3, 0.165, 0.078)):   # its doors
        c, s = math.cos(a), math.sin(a)
        tube((c * r * 0.8, 0.044 + s * r * 0.8, z), (c * r * 1.05, 0.044 + s * r * 1.05, z), 0.0165, "chitin", n=7, r1=0.0120)
        tube((c * r * 1.04, 0.044 + s * r * 1.04, z), (c * r * 1.06, 0.044 + s * r * 1.06, z), 0.0090, "black", n=6)
    for x, y, z1 in ((0, 0.062, 0.640), (0.022, 0.026, 0.580), (-0.022, 0.026, 0.600)):
        tube((x, y, 0.250), (x, y, z1), 0.0155, "bone", n=7, r1=0.0125)
        tube((x, y, z1 - 0.012), (x, y, z1 + 0.012), 0.0190, "chitin", n=7)
        tube((x, y, z1 + 0.010), (x, y, z1 + 0.0135), 0.0110, "black", n=6)
    for z in (0.330, 0.500):
        band(z, 0.038, 0.044, 0.044, "leather", w=0.014, square=0)
    for x, y, z, r in ((0.030, 0.080, 0.44, 0.015), (-0.038, 0.050, 0.40, 0.013), (0.0, 0.090, 0.575, 0.015), (0.060, 0.110, 0.07, 0.015), (-0.062, 0.115, 0.15, 0.014)):   # flies as big as thumbs
        sac((x, y, z), r, "chitin", 1.6, n=6)
        for sx in (-1, 1):
            mesh([(x, y + r * 0.7, z + r * 0.6), (x + sx * r * 1.5, y + r * 1.3, z - r * 1.5), (x + sx * r * 0.3, y + r * 1.0, z - r * 2.2)], [(0, 1, 2)], "bone", smooth=False)
    grip(-0.02, 0.0)
    guard(0.004, 0.0, 0.060)
    return dict(off=(0, 0.010, 0.400), muzzle=(0, 0.062, 0.655), slung=(0, 0.03, 0.05))


# -- blades --
def plague_blade():
    # A broken-backed falchion eaten through with holes, the edge notched, bile running from a sore in the guard.
    hilt(m="leather", pommel="bone", guard_=0.062, gm="gilt")
    prof = [(0.052, 0.018, -0.024), (0.090, 0.022, -0.034), (0.130, 0.022, -0.030), (0.180, 0.026, -0.040), (0.240, 0.028, -0.042), (0.262, 0.028, -0.034), (0.330, 0.034, -0.054), (0.400, 0.040, -0.064),
            (0.420, 0.036, -0.050), (0.480, 0.036, -0.060), (0.545, 0.010, -0.058), (0.600, -0.040, -0.052)]
    prof = [(z * 1.12, hi * 1.45, lo * 1.75) for z, hi, lo in prof]
    blade(prof, "eaten", 0.0170)
    blade([(z, lo + 0.046, lo - 0.008) for z, _, lo in prof[:-1]] + [(0.685, -0.072, -0.100)], "edge", 0.0120)   # the ground edge
    for z, y, r in ((0.165, 0.004, 0.0095), (0.225, -0.006, 0.0075), (0.300, 0.008, 0.0125), (0.375, -0.010, 0.0100), (0.450, 0.006, 0.0120)):
        tube((-0.0125, y, z), (0.0125, y, z), r, "black", n=7)
    sac((0.0, 0.0, 0.058), 0.026, "flesh")
    for x, y, z, r in ((0.018, 0.014, 0.066, 0.013), (-0.018, -0.010, 0.070, 0.013), (0.008, 0.030, 0.128, 0.011), (-0.007, 0.036, 0.345, 0.014)):
        sac((x, y, z), r)
    vine([(0.008, 0.010, 0.070), (0.012, 0.024, 0.150), (-0.010, 0.030, 0.230), (-0.012, 0.034, 0.330)], 0.0080, 0.0035)
    return dict(muzzle=(0, -0.066, 0.685), slung=(0, 0, 0.10))


def plague_lords_axe():
    # A butcher's great axe on a haft of lashed bone: one broad crescent rotted into bays, a sac of bile behind it for a poll.
    haft(-0.52, 0.86, 0.0190, "bone")
    for z in (-0.40, -0.14, 0.12, 0.38):
        wrap(z, z + 0.110, 0.0225)
    loft([(0.520, 0, 0.026, 0.030), (0.540, 0, 0.034, 0.042), (0.780, 0, 0.034, 0.042), (0.800, 0, 0.026, 0.030)], "gilt", n=8, square=0.5)   # the socket
    edge = [(0.375, -0.225), (0.410, -0.262), (0.470, -0.285), (0.500, -0.262), (0.525, -0.296), (0.600, -0.316), (0.660, -0.322), (0.690, -0.290), (0.720, -0.318), (0.800, -0.306), (0.870, -0.270), (0.940, -0.205)]
    back = [(0.900, -0.150), (0.820, -0.110), (0.775, -0.030), (0.545, -0.030), (0.510, -0.110), (0.440, -0.150)]
    profile([(z, y * 0.90) for z, y in edge] + back, 0.0115, "eaten")
    n = len(edge)   # the ground edge, thin to nothing
    mesh([(x, y * 0.90, z) for x in (-0.0112, 0.0112) for z, y in edge] + [(0, y, z) for z, y in edge],
         [(i, i + 1, 2 * n + i + 1, 2 * n + i) for i in range(n - 1)] + [(n + i, n + i + 1, 2 * n + i + 1, 2 * n + i) for i in range(n - 1)], "edge", smooth=False)
    for z, y, r in ((0.590, -0.155, 0.026), (0.705, -0.190, 0.019), (0.655, -0.090, 0.014), (0.780, -0.170, 0.013)):   # eaten through
        tube((-0.0130, y, z), (0.0130, y, z), r, "black", n=8)
    ball((0, 0.074, 0.660), 0.066, "pus", n=9)
    vine([(0.030, 0.0, 0.560), (0.050, 0.070, 0.600), (0.056, 0.110, 0.670), (0.034, 0.050, 0.770)], 0.0110, 0.0080)
    vine([(-0.030, 0.0, 0.770), (-0.050, 0.080, 0.720), (-0.056, 0.105, 0.640), (-0.034, 0.030, 0.550)], 0.0110, 0.0080)
    tooth((0, 0.0, 0.850), (0, 0.0, 0.985), 0.0240)
    chain([(0.0, 0.030, 0.545), (0.022, 0.085, 0.470), (0.020, 0.060, 0.390), (0.018, 0.022, 0.340)], 0.0070, 0.032)
    return dict(off=(0, 0, -0.300), muzzle=(0, 0, 0.985), slung=(0, 0, 0.10))


def plague_shield():
    # A coffin lid carried as a pavise: green bronze staves in a gilt frame, a brood of eggs grown on its face.
    out = [(0.0, 0.415), (0.140, 0.360), (0.220, 0.205), (0.175, -0.395), (0.0, -0.425), (-0.175, -0.395), (-0.220, 0.205), (-0.140, 0.360)]
    def board(z0, z1, k, m):
        n = len(out)
        v = [(x * k, y * k, z) for z in (z0, z1) for x, y in out]
        mesh(v, [tuple(range(n)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)], m, smooth=False)
    board(0.052, 0.078, 0.955, "verdi")
    n = len(out)   # the rim
    rim = [(x * k, y * k, z) for k, z in ((1.0, 0.046), (1.0, 0.088), (0.90, 0.092), (0.90, 0.076)) for x, y in out]
    mesh(rim, [(j * n + i, j * n + (i + 1) % n, ((j + 1) % 4) * n + (i + 1) % n, ((j + 1) % 4) * n + i) for j in range(4) for i in range(n)], "gilt", smooth=False)
    for x in (-0.068, 0.068):   # the seams between the planks
        box((x, -0.02, 0.079), (0.006, 0.690, 0.004), "black")
    box((0, 0.255, 0.086), (0.405, 0.050, 0.018), "gilt")
    box((0, -0.300, 0.086), (0.385, 0.050, 0.018), "gilt")
    for x in (-0.180, -0.090, 0.090, 0.180):
        for y in (0.255, -0.300):
            tube((x * (1 if y > 0 else 0.9), y, 0.094), (x * (1 if y > 0 else 0.9), y, 0.108), 0.0120, "gilt", n=6, r1=0.0060)
    loft([(0.074, -0.030, 0.140, 0.170, 0.030), (0.092, -0.030, 0.128, 0.152, 0.030), (0.112, -0.030, 0.082, 0.100, 0.030)], "flesh", n=10)    # what has grown on it
    for x, y, r in ((0.020, 0.010, 0.050), (0.090, -0.040, 0.036), (-0.040, -0.060, 0.040), (0.050, -0.110, 0.034), (0.090, 0.050, 0.026), (-0.030, 0.050, 0.026), (0.0, -0.160, 0.021), (0.120, -0.110, 0.019), (-0.085, -0.005, 0.021)):
        sac((x, y, 0.112), r, "pus", 0.75, n=8)
    vine([(0.040, 0.110, 0.090), (0.075, 0.200, 0.098), (0.030, 0.280, 0.108), (0.060, 0.345, 0.088)], 0.0170, 0.0070)
    vine([(-0.060, -0.150, 0.090), (-0.110, -0.240, 0.098), (-0.080, -0.310, 0.108), (-0.110, -0.365, 0.086)], 0.0160, 0.0070)
    vine([(-0.070, 0.050, 0.092), (-0.130, 0.120, 0.092), (-0.170, 0.110, 0.088)], 0.0120, 0.0060)
    tube((0, -0.060, 0.0), (0, 0.060, 0.0), 0.0130, "leather", n=7)    # the grip behind
    for y in (-0.062, 0.062):
        tube((0, y, 0.0), (0, y, 0.055), 0.0110, "iron", n=6)
    return dict(muzzle=(0, 0.36, 0.055), slung=(0, 0, 0.040))


def parasite_grenades():
    # A stoppered jar of leeches, the lid wired down, one of them half out.
    loft([(-0.050, 0, 0.026, 0.026), (-0.040, 0, 0.040, 0.040), (0.040, 0, 0.043, 0.043), (0.062, 0, 0.034, 0.034), (0.072, 0, 0.028, 0.028)], "bottle", n=9)
    loft([(0.068, 0, 0.034, 0.034), (0.092, 0, 0.034, 0.034), (0.098, 0, 0.024, 0.024)], "iron", n=9)
    band(0.0, 0, 0.0445, 0.0445, "leather", w=0.007, square=0)
    vine([(0.036, 0.0, 0.050), (0.052, 0.012, 0.010), (0.036, 0.034, -0.030), (0.0, 0.050, -0.010), (-0.030, 0.040, 0.030)], 0.0110, 0.0060, "maggot")
    vine([(0.0, 0.026, 0.086), (0.010, 0.040, 0.120), (0.040, 0.036, 0.140), (0.056, 0.010, 0.120)], 0.0125, 0.0060, "maggot")
    vine([(-0.016, -0.020, 0.090), (-0.040, -0.034, 0.120), (-0.058, -0.010, 0.110)], 0.0110, 0.0055, "maggot")
    for x in (-1, 1):
        tube((x * 0.036, 0, 0.055), (x * 0.030, 0, 0.098), 0.0035, "brass", n=4)
    return dict(slung=(0, 0, 0.010), muzzle=(0, 0, 0.10))


CULT = {"infested-rifle": infested_rifle, "putrid-shotgun": putrid_shotgun, "corruption-belcher": corruption_belcher, "viscera-cannon": viscera_cannon, "swarm-caster": swarm_caster,
        "plague-blade": plague_blade, "plague-lords-axe": plague_lords_axe, "plague-shield": plague_shield, "parasite-grenades": parasite_grenades}
