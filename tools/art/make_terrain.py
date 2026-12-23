#!/usr/bin/env python3
"""The terrain kit for the web page (web/src/kit.ts places the pieces): ruined walls, broken crowns, corner piers, rubble,
sandbags, dead trees, wire, chapels, pillboxes, graves, statues, guns, wrecks, shell holes and trench works, modelled in Blender with textures painted here in numpy.

    <python with bpy 5.1> tools/art/make_terrain.py [out.glb]        default: client/assets/terrain/kit.glb

Every piece is a named mesh node at the origin, in inches, standing on y = 0. All of them share one painted atlas (material
"atlas"; texels with an alpha under three quarters glow in the High graphics, as on the figures). Vertex colours hold the
shading that belongs to the piece itself (dark insides, dark undersides). Original designs, painted in the project's
PSX style: small textures, square texels, 15-bit colour, grime painted in. The same run always gives the same kit.
"""
import math
import random
import sys
import tempfile
from pathlib import Path

import bpy    # before bmesh, which it provides
import bmesh
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else ROOT / "client/assets/terrain/kit.glb"
RNG = np.random.default_rng(1917)
RND = random.Random(1917)
PX = 64                      # painted texels an inch
SIZE = 1024                  # the atlas

# ---------------------------------------------------------------- painting


def hexed(value):
    return np.array([(value >> 16) & 255, (value >> 8) & 255, value & 255], float) / 255


def noise(h, w, cells, octaves=3, seed=0, wrap=True):
    """Smooth noise 0..1, repeating at the edges."""
    rng = np.random.default_rng(seed + 77)
    out, total = np.zeros((h, w)), 0.0
    for o in range(octaves):
        cy, cx = max(1, round(cells * h / max(h, w) * 2 ** o)), max(1, round(cells * w / max(h, w) * 2 ** o))
        lat = rng.random((cy, cx))
        y, x = np.arange(h) / h * cy, np.arange(w) / w * cx
        y0, x0 = y.astype(int), x.astype(int)
        fy, fx = y - y0, x - x0
        fy, fx = (fy * fy * (3 - 2 * fy))[:, None], (fx * fx * (3 - 2 * fx))[None, :]
        at = lambda a, b: lat[np.ix_(a % cy, b % cx)]
        v = (at(y0, x0) * (1 - fx) + at(y0, x0 + 1) * fx) * (1 - fy) + (at(y0 + 1, x0) * (1 - fx) + at(y0 + 1, x0 + 1) * fx) * fy
        out += v * 0.5 ** o
        total += 0.5 ** o
    return out / total


def joined(field, seed):
    """The field made to run into the next panel: towards its left and right edges every panel of a kind follows one profile."""
    h, w = field.shape
    x = np.arange(w)
    pull = np.clip(1 - np.minimum(x, w - 1 - x) / 14, 0, 1) ** 1.5
    shared = noise(h, 8, 5, 3, 900 + seed + h)[:, :1]
    return field * (1 - pull) + shared * pull


def flat(h, w, colour):
    return np.ones((h, w, 3)) * hexed(colour)


def speckle(img, amount, seed=1):
    img *= 1 + (np.random.default_rng(seed).random(img.shape[:2])[..., None] - 0.5) * amount
    return img


def mix(img, colour, mask):
    c = hexed(colour) if isinstance(colour, int) else colour
    m = np.clip(mask, 0, 1)[..., None]
    img[:] = img * (1 - m) + c * m


BRICKS = [0x6b5043, 0x62483c, 0x735846, 0x554035, 0x776250, 0x5e4a40, 0x685749]


def bricks(h, w, seed, bw=16, bh=8, palette=BRICKS, mortar=0x39312a, sooty=0.5):
    """Painted brick courses: one texel of mortar, a lit upper edge, a dark lower one, the odd brick burnt or missing."""
    rng = np.random.default_rng(seed)
    img = flat(h, w, mortar)
    for row in range(math.ceil(h / bh)):
        y1 = h - row * bh           # courses are counted from the foot
        shift = (row % 2) * bw // 2
        for col in range(-1, w // bw + 1):
            x0 = col * bw + shift
            key = (row, col % (w // bw))
            r = np.random.default_rng(seed * 1009 + key[0] * 71 + key[1] * 7)
            c = hexed(palette[r.integers(len(palette))]) * (0.82 + 0.34 * r.random())
            if r.random() < 0.07 * sooty * 2:
                c = c * 0.5
            a, b, l, t = max(0, x0), min(w, x0 + bw - 1), max(0, y1 - bh), max(0, y1 - 1)
            if b <= a or t <= l:
                continue
            img[l:t, a:b] = c
            img[l:l + 1, a:b] = c * 1.22
            img[t - 1:t, a:b] = c * 0.72
            if x0 >= 0:
                img[l:t, a:a + 1] = c * 1.1
            if r.random() < 0.3:    # a chipped corner
                n = r.integers(1, 4)
                img[l:l + n, max(a, b - n):b] = c * 0.6
    return speckle(img, 0.2, seed)


def streaks(img, x0, x1, y, length, strength, seed, colour=0x1c1712):
    """Dirt washed down from a ledge."""
    r = np.random.default_rng(seed)
    h = img.shape[0]
    for x in range(max(0, x0), min(img.shape[1], x1)):
        n = int(length * (0.3 + 0.7 * r.random()))
        for k in range(n):
            if 0 <= y + k < h:
                img[y + k, x] = img[y + k, x] * (1 - strength * (1 - k / n)) + hexed(colour) * strength * (1 - k / n)


def soot(img, x0, x1, y, rise, strength, seed):
    """Smoke that came out of an opening and up the wall."""
    h, w, _ = img.shape
    yy, xx = np.mgrid[0:h, 0:w]
    up = np.clip((y - yy) / rise, 0, 1)
    mid, half = (x0 + x1) / 2, (x1 - x0) / 2 + 2
    side = np.clip(1.25 - np.abs(xx - mid) / (half * (1 + up * 0.5)), 0, 1)
    m = np.where(yy <= y, (1 - up) * side, 0) * (0.65 + 0.6 * noise(h, w, 7, 3, seed))
    mix(img, 0x14100d, m * strength)


def grime(img, seed, foot=True):
    h, w, _ = img.shape
    img *= (0.76 + 0.42 * joined(noise(h, w, 3, 3, seed), 1))[..., None]
    if foot:
        yy = np.arange(h)[:, None] / h
        wave = joined(noise(h, w, 9, 2, seed + 5), 2)
        mix(img, 0x2e2519, np.clip((yy - 0.74 + (wave - 0.5) * 0.22) * 4, 0, 1) * 0.75)
        mix(img, 0x3a3d25, np.clip((yy - 0.6 + (joined(noise(h, w, 6, 3, seed + 9), 3) - 0.5) * 0.6) * 2.4, 0, 1) * 0.28)


def plaster(img, seed, cover, colour=0x897f6b):
    """Render still clinging to the brick: pale, cracked, with a shadow under its broken edge."""
    h, w, _ = img.shape
    n = noise(h, w, 4, 4, seed)
    keep = joined(np.clip((n - np.quantile(n, 1 - cover)) * 2 + 0.5, 0, 1), 4) > 0.5
    face = flat(h, w, colour) * (0.8 + 0.34 * noise(h, w, 5, 3, seed + 3))[..., None]
    speckle(face, 0.12, seed)
    r = np.random.default_rng(seed + 8)
    for _ in range(max(2, h * w // 2600)):           # cracks wander down and across
        x, y, way = r.random() * w, r.random() * h * 0.7, r.random() * 3.1
        for _ in range(int(r.integers(12, 34))):
            way += (r.random() - 0.5) * 1.1
            x, y = x + math.cos(way), y + abs(math.sin(way)) * 0.9
            if 0 <= x < w and 0 <= y < h:
                face[int(y), int(x)] *= 0.55
    below = np.roll(keep, 1, 0) & ~keep
    above = keep & ~np.roll(keep, 1, 0)
    img[keep] = face[keep]
    img[below] *= 0.45
    img[above] = np.clip(img[above] * 1.2, 0, 1)


def stone_block(img, x0, y0, x1, y1, seed, colour=0x7f7a6b):
    r = np.random.default_rng(seed)
    x0, y0, x1, y1 = max(0, x0), max(0, y0), min(img.shape[1], x1), min(img.shape[0], y1)
    if x1 <= x0 or y1 <= y0:
        return
    c = hexed(colour) * (0.84 + 0.3 * r.random())
    part = np.ones((y1 - y0, x1 - x0, 3)) * c
    part *= 1 + (r.random(part.shape[:2])[..., None] - 0.5) * 0.2
    part[0] *= 1.25
    part[-1] *= 0.6
    part[:, 0] *= 1.12
    part[:, -1] *= 0.7
    img[y0:y1, x0:x1] = part


def boards(h, w, seed, along="x", count=4, palette=(0x5d4a35, 0x6a543b, 0x4e3e2d, 0x73603f), nails=True):
    """Rough planks with grain, dark gaps and rust-stained nails."""
    if along == "y":
        return np.transpose(boards(w, h, seed, "x", count, palette, nails), (1, 0, 2)).copy()
    r = np.random.default_rng(seed)
    img = np.zeros((h, w, 3))
    edges = [round(i * h / count) for i in range(count + 1)]
    for i in range(count):
        a, b = edges[i], edges[i + 1]
        c = hexed(palette[r.integers(len(palette))]) * (0.8 + 0.35 * r.random())
        rows = b - a
        img[a:b] = c
        for y in range(a, b):
            run = np.repeat(r.random(w // 6 + 2), 6)[:w]
            img[y] *= (0.86 + 0.28 * run)[:, None] * (0.9 + 0.2 * r.random())
        if rows > 3:
            img[a] *= 1.2
            img[b - 1] = hexed(0x15100c)
        if nails and rows > 4:
            for x in (3, w - 4):
                img[(a + b) // 2, x] = hexed(0x2a1a12)
                img[min(h - 1, (a + b) // 2 + 1), x] *= 0.7
    return img


def dark_opening(h, w, seed, bars=True, boarded=False):
    """What shows in a window: a black room, a broken sash with a shard or two, or boards nailed across."""
    r = np.random.default_rng(seed)
    img = flat(h, w, 0x0f0c0a)
    img[: h // 4] *= 0.6
    mix(img, 0x2b231b, np.clip(np.linspace(-0.6, 0.55, h), 0, 1)[:, None] * np.ones((h, w)))
    if bars:
        wood = hexed(0x4a3a2a)
        img[:, w // 2 - 1:w // 2 + 1] = wood
        img[h // 2:h // 2 + 2, : int(w * (0.55 if r.random() < 0.5 else 1))] = wood * 0.9
        img[:, :2], img[:, -2:], img[:2], img[-2:] = wood * 0.9, wood * 0.7, wood * 0.6, wood * 1.1
        for _ in range(2):          # dull glass left in a corner
            cx, cy = (3 if r.random() < 0.5 else w // 2 + 2), (3 if r.random() < 0.5 else h // 2 + 3)
            for k in range(int(r.integers(4, 9))):
                img[min(h - 3, cy + k), cx:min(w - 2, cx + 8 - k)] = hexed(0x39423f)
    if boarded:
        for k in range(3):
            y = int(h * (0.16 + 0.29 * k))
            slope = (r.random() - 0.5) * 0.35
            c = hexed([0x6a543b, 0x5d4a35, 0x73603f][k]) * (0.8 + 0.3 * r.random())
            for x in range(w):
                yy = int(y + (x - w / 2) * slope)
                a, b = max(0, yy), min(h, yy + 7)
                img[a:b, x] = c * (0.88 + 0.24 * r.random())
                if 0 <= yy < h:
                    img[yy, x] = c * 1.25
                if 0 <= yy + 7 < h:
                    img[yy + 7, x] = hexed(0x080605)
    return img


# Wall panels: 1.5" wide on a grid of 1/8". A storey is 2" high (128 texels), a crown up to 1" (64 texels).
W, STOREY, CROWN, CELL, THICK = 1.5, 2.0, 1.0, 0.125, 0.16
COLS = 12


def storey_window(seed, boarded, render):
    img = bricks(128, 96, seed)
    plaster(img, seed, render)
    grime(img, seed)
    x0, x1, y0, y1 = 32, 64, 40, 88              # texels from the top left: 0.5" x 0.75"
    soot(img, x0, x1, y0, 40, 0.0 if boarded else 0.85, seed)
    streaks(img, x0 - 2, x1 + 2, y1 + 5, 26, 0.5, seed)
    img[y0:y1, x0:x1] = dark_opening(y1 - y0, x1 - x0, seed, not boarded, boarded)
    return img, (4, 8, 5, 11), (x0, y0, x1, y1)   # open cells: columns, rows from the foot


def storey_door(seed):
    img = bricks(128, 96, seed)
    plaster(img, seed, 0.3)
    grime(img, seed)
    x0, x1, y0, y1 = 32, 64, 32, 128
    soot(img, x0, x1, y0, 28, 0.6, seed)
    door = boards(y1 - y0, x1 - x0, seed, "y", 4, (0x4a3c2c, 0x54442f, 0x3f3325), False)
    for y in (12, 70):                               # iron straps
        door[y:y + 4] = hexed(0x2c2622)
        door[y] = hexed(0x574638)
    door[:, 24:] *= np.linspace(1, 0.35, 8)[None, :, None]
    door[44:49, 5:8] = hexed(0x6b5a3a)
    mix(door, 0x2b2015, np.clip(np.linspace(-2.2, 0.8, y1 - y0), 0, 1)[:, None] * np.ones((y1 - y0, x1 - x0)))
    img[y0:y1, x0:x1] = door
    return img, (4, 8, 0, 12), (x0, y0, x1, y1)


def storey_blank(seed, render):
    img = bricks(128, 96, seed)
    plaster(img, seed, render)
    grime(img, seed)
    r = np.random.default_rng(seed)
    for _ in range(9):                               # a burst across the wall: bullet pocks
        x, y = int(8 + r.random() * 80), int(30 + r.random() * 50)
        img[y - 1:y + 2, x - 1:x + 2] *= 0.45
        img[y - 2, x - 1:x + 2] = np.clip(img[y - 2, x - 1:x + 2] * 1.35, 0, 1)
    return img, None, None


def storey_hole(seed):
    """A shell went through: a ragged hole with scorched edges."""
    img = bricks(128, 96, seed)
    plaster(img, seed, 0.45)
    grime(img, seed)
    yy, xx = np.mgrid[0:128, 0:96]
    d = np.hypot((xx - 50) / 27, (yy - 58) / 25)
    mix(img, 0x120e0b, np.clip(1.75 - d, 0, 1) * 0.85)
    img[d < 0.95] = hexed(0x0d0a08)
    return img, "hole", (20, 30, 80, 86)


def crown_paint(seed, render):
    img = bricks(64, 96, seed)
    plaster(img, seed, render)
    grime(img, seed, False)
    mix(img, 0x17120e, np.clip(noise(64, 96, 5, 3, seed + 21) * 1.5 - 0.62, 0, 1) * 0.8)
    return img


# How high each of a crown's twelve columns still stands (in eighths of an inch), and what is open below that.
CROWNS = {
    "crown_window": ([8, 8, 7, 7, 1, 1, 1, 1, 6, 7, 5, 4], 0.45),
    "crown_slope": ([8, 8, 7, 7, 6, 5, 5, 3, 3, 2, 1, 1], 0.2),
    "crown_low": ([2, 3, 3, 1, 1, 2, 4, 3, 2, 1, 1, 2], 0.5),
    "crown_peak": ([2, 3, 5, 6, 7, 8, 8, 8, 6, 4, 4, 2], 0.3),
    "crown_notch": ([5, 6, 6, 4, 2, 1, 1, 3, 5, 7, 7, 6], 0.15),
}


class Atlas:
    """Packs the painted pictures in rows with a border of repeated edge texels, so nothing bleeds in from its neighbour."""

    def __init__(self):
        self.img = np.zeros((SIZE, SIZE, 3)) + hexed(0x3a3128)
        self.alpha = np.ones((SIZE, SIZE))
        self.at = {}
        self.x = self.y = self.row = 0

    def add(self, name, picture, alpha=1.0):
        h, w, _ = picture.shape
        pad = 2
        if self.x + w + 2 * pad > SIZE:
            self.x, self.y, self.row = 0, self.y + self.row, 0
        if self.y + h + 2 * pad > SIZE:
            raise SystemExit(f"the atlas is full at {name}")
        self.img[self.y:self.y + h + 2 * pad, self.x:self.x + w + 2 * pad] = np.pad(np.clip(picture, 0, 1), ((pad, pad), (pad, pad), (0, 0)), "edge")
        self.alpha[self.y:self.y + h + 2 * pad, self.x:self.x + w + 2 * pad] = alpha
        self.at[name] = (self.x + pad, self.y + pad, w, h)
        self.x += w + 2 * pad
        self.row = max(self.row, h + 2 * pad)

    def uv(self, name, s, t):
        """s to the right, t upwards, both 0..1 in the picture; Blender's v runs up."""
        x, y, w, h = self.at[name]
        s, t = min(1, max(0, s)), min(1, max(0, t))
        return ((x + 0.02 + s * (w - 0.04)) / SIZE, 1 - (y + 0.02 + (1 - t) * (h - 0.04)) / SIZE)


def posterise(img):
    """15-bit colour, as the figures' textures: a light ordered pattern hides the steps."""
    order = (np.array([[0, 2], [3, 1]]) + 0.5) / 4 - 0.5
    h, w, _ = img.shape
    return np.clip(np.round(np.clip(img, 0, 1) * 31 + np.tile(order, (h // 2 + 1, w // 2 + 1))[:h, :w, None] * 0.6), 0, 31) / 31


atlas = Atlas()
PANELS = {}
for name, (picture, opening, box) in {
    "storey_window": storey_window(11, False, 0.35),
    "storey_boarded": storey_window(23, True, 0.5),
    "storey_door": storey_door(35),
    "storey_blank": storey_blank(41, 0.62),
    "storey_hole": storey_hole(57),
}.items():
    atlas.add(name, picture)
    PANELS[name] = (opening, box)
for i, (name, (_, render)) in enumerate(CROWNS.items()):
    atlas.add(name, crown_paint(61 + i * 6, render))


def paint_inside():
    img = flat(128, 96, 0x6f6757) * (0.75 + 0.4 * noise(128, 96, 4, 4, 5))[..., None]
    under = bricks(128, 96, 6)
    n = noise(128, 96, 5, 4, 15)
    img[n > 0.56] = under[n > 0.56]
    img[90:92] *= 0.5
    grime(img, 16)
    return speckle(img, 0.14, 3)


def paint_raw():
    """Broken brick ends: what a torn wall shows."""
    r = np.random.default_rng(8)
    img = flat(64, 64, 0x33291f)
    for y in range(0, 64, 8):
        x = -int(r.integers(0, 8))
        while x < 64:
            w = int(r.integers(7, 14))
            c = hexed([0x6a5042, 0x5a4438, 0x74604e, 0x614a3d][r.integers(4)]) * (0.7 + 0.4 * r.random())
            a, b = max(0, x), min(64, x + w - 1)
            if b > a:
                img[y:y + 7, a:b] = c
                img[y, a:b] = c * 1.2
                img[y + 6, a:b] = c * 0.6
            x += w
    return speckle(img, 0.35, 9)


def paint_stone():
    img = flat(32, 128, 0x2e2a23)
    x = 0
    for i, w in enumerate((38, 28, 34, 28)):
        stone_block(img, x, 0, x + w - 1, 31, 90 + i, 0x676154)
        x += w
    img *= (0.72 + 0.45 * noise(32, 128, 8, 3, 91))[..., None]
    return img


def paint_beam():
    img = boards(24, 128, 101, "x", 1, (0x57442f,), False)
    r = np.random.default_rng(102)
    for _ in range(9):                               # splits along the grain
        y, x, n = r.integers(3, 21), r.integers(0, 100), r.integers(10, 40)
        img[y, x:x + n] = hexed(0x1d150e)
        img[y - 1, x:x + n] = np.clip(img[y - 1, x:x + n] * 1.2, 0, 1)
    mix(img, 0x15100c, np.clip(noise(24, 128, 5, 3, 103) * 2 - 1.15, 0, 1) * 0.9)
    return img


def paint_end():
    yy, xx = np.mgrid[0:16, 0:16]
    d = np.hypot(xx - 7, yy - 8)
    img = flat(16, 16, 0x6b563c) * (0.8 + 0.25 * np.cos(d * 2.1))[..., None]
    return speckle(img, 0.2, 5)


def paint_bag():
    """Sacking: a coarse weave, a stitched seam along the side, a mud line and creases by the tied ends."""
    h, w = 48, 80
    img = flat(h, w, 0x73664a)
    yy, xx = np.mgrid[0:h, 0:w]
    img *= np.where((xx // 1 + yy // 1) % 2 == 0, 1.05, 0.93)[..., None]
    img *= (0.74 + 0.5 * noise(h, w, 4, 4, 120))[..., None]
    for k, x in enumerate((3, 6, 9, w - 4, w - 7, w - 10)):
        img[:, x] *= 0.68 + 0.05 * (k % 3)
        img[:, x + 1] = np.clip(img[:, x + 1] * 1.1, 0, 1)
    img[h // 2 - 1:h // 2] *= 0.55
    for x in range(4, w - 4, 5):
        img[h // 2 - 3:h // 2 + 2, x] = hexed(0x3b3020)
    mix(img, 0x33281b, np.clip(noise(h, w, 5, 3, 121) * 2.2 - 1.25, 0, 1) * 0.8)
    # The lower half of the wrap is the underside: damp and dark.
    mix(img, 0x2b2217, np.clip((np.abs(yy / h - 0.25) * -8 + 1.7), 0, 1) * 0.75)
    return img


def paint_rock():
    img = flat(64, 64, 0x6d675a) * (0.6 + 0.75 * noise(64, 64, 6, 4, 130))[..., None]
    crack = np.abs(noise(64, 64, 4, 3, 131) - 0.5) < 0.018
    img[crack] *= 0.5
    return speckle(img, 0.2, 132)


def paint_scree(n=128, seed=140):
    """Trodden rubble: mud with broken brick, stone and splinters pressed into it, seen from above."""
    img = flat(n, n, 0x453726) * (0.6 + 0.75 * noise(n, n, 5, 4, seed))[..., None]
    r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:n, 0:n]
    lies = noise(n, n, 3, 2, seed + 4)                # the brick lies in drifts
    for k in range(230):
        x, y, a, b, t = r.random() * n, r.random() * n, 2 + r.random() * 5, 1.5 + r.random() * 2.6, r.random() * math.pi
        if lies[int(y), int(x)] < 0.36 + 0.3 * r.random():
            continue
        dx, dy = (xx - x + n / 2) % n - n / 2, (yy - y + n / 2) % n - n / 2
        u, v = dx * math.cos(t) + dy * math.sin(t), -dx * math.sin(t) + dy * math.cos(t)
        inside = (np.abs(u) < a) & (np.abs(v) < b)
        shadow = (np.abs(u - 0.8) < a) & (np.abs(v - 1.2) < b) & ~inside
        c = hexed([0x5a4337, 0x654d3f, 0x575044, 0x625b4d, 0x4c3a2e, 0x4e402d][r.integers(6)]) * (0.68 + 0.4 * r.random())
        img[shadow] *= 0.5
        img[inside] = c
        img[inside & (v < -b + 1.1)] = np.clip(c * 1.25, 0, 1)
    mix(img, 0x33281e, np.clip(noise(n, n, 6, 3, seed + 7) * 2.2 - 1.0, 0, 1) * 0.7)     # mud washed over it
    return speckle(img, 0.16, seed)


def paint_bark():
    img = flat(64, 48, 0x40362b)
    ridge = np.sin(np.arange(48) / 48 * math.pi * 14 + 2.4 * noise(64, 48, 4, 3, 150))
    img *= (0.85 + 0.35 * ridge)[..., None]
    img *= (0.7 + 0.6 * noise(64, 48, 6, 3, 151))[..., None]
    mix(img, 0x100d0a, np.clip(noise(64, 48, 3, 3, 152) * 2.4 - 1.2, 0, 1) * 0.85)
    return speckle(img, 0.25, 153)


def paint_iron(h=48, w=64, seed=160):
    img = flat(h, w, 0x4a3c33) * (0.65 + 0.6 * noise(h, w, 5, 4, seed))[..., None]
    mix(img, 0x7a4526, np.clip(noise(h, w, 6, 4, seed + 1) * 2.6 - 1.2, 0, 1) * 0.8)
    return speckle(img, 0.22, seed)


def paint_barrel():
    img = paint_iron(48, 64, 165)
    for y in (1, 15, 31, 45):
        img[y:y + 2] = np.clip(img[y:y + 2] * 1.55 + 0.03, 0, 1)
        img[min(47, y + 2)] *= 0.4
    streaks(img, 0, 64, 17, 12, 0.4, 166, 0x7a4526)
    return img


def paint_crate():
    img = boards(48, 48, 170, "x", 5, (0x6a5539, 0x5d4a33, 0x75613f))
    frame = boards(48, 6, 171, "y", 1, (0x54432e,), False)
    img[:, :6], img[:, -6:] = frame, frame * 0.85
    top = boards(6, 48, 172, "x", 1, (0x54432e,), False)
    img[:6], img[-6:] = top, top * 0.8
    img[6] *= 0.45
    img[:, 6] *= 0.55
    for y, x in ((2, 2), (2, 45), (45, 2), (45, 45)):
        img[y, x] = hexed(0x8a7a5c)
    grime(img, 173, False)
    return img


def paint_planks():
    img = boards(96, 96, 180, "x", 8)
    mix(img, 0x17110c, np.clip(noise(96, 96, 4, 3, 181) * 2 - 1.1, 0, 1) * 0.8)
    grime(img, 182, False)
    return img


for name, picture in {
    "inside": paint_inside(), "scree": paint_scree(), "planks": paint_planks(),
    "stone": paint_stone(), "beam": paint_beam(), "raw": paint_raw(), "rock": paint_rock(), "bark": paint_bark(),
    "bag": paint_bag(), "iron": paint_iron(), "barrel": paint_barrel(), "crate": paint_crate(), "end": paint_end(),
    "dark": flat(16, 16, 0x0d0a08),
}.items():
    atlas.add(name, picture)


# ---------------------------------------------------------------- the war's other buildings and leavings (2026-12-23)


def ashlar(h, w, seed, course=16, colour=0x6d685b, wide=(18, 34)):
    """Dressed stone in courses. The blocks end with the panel, so two side by side share a joint."""
    img = flat(h, w, 0x25211b)
    r = np.random.default_rng(seed)
    for row in range(math.ceil(h / course)):
        y1, x = h - row * course, 0
        first = True
        while x < w:
            n = int(r.integers(*wide)) // (2 if first and row % 2 else 1)
            if w - x - n < 9:
                n = w - x
            stone_block(img, x, y1 - course, x + n - 1, y1 - 1, seed * 53 + row * 17 + x, colour)
            x, first = x + n, False
    img *= (0.74 + 0.42 * joined(noise(h, w, 4, 4, seed + 3), 5))[..., None]
    return img


def lichen(img, seed, amount=0.5, colour=0x4c4e2f):
    h, w, _ = img.shape
    mix(img, colour, np.clip(joined(noise(h, w, 7, 4, seed), 6) * 2.6 - 1.35, 0, 1) * amount)


def arch_mask(h, w, x0, x1, top, foot):
    """A pointed (lancet) opening: two arcs meeting over the middle."""
    yy, xx = np.mgrid[0:h, 0:w]
    half, mid, spring = (x1 - x0) / 2, (x0 + x1 - 1) / 2, top + (x1 - x0) * 0.8
    lean = np.clip((spring - yy) / (spring - top), 0, 1)
    return (np.abs(xx - mid) <= half * np.sqrt(np.clip(1 - lean ** 1.7, 0, 1))) & (yy >= top) & (yy < foot)


GLASS = [0x3d1f1c, 0x1f2b36, 0x3f3a1c, 0x24331f, 0x33202e, 0x4a4632]


def storey_lancet(seed):
    img = ashlar(128, 96, seed)
    lichen(img, seed)
    grime(img, seed)
    x0, x1, y0, y1 = 32, 64, 24, 96
    soot(img, x0, x1, y0 + 8, 24, 0.6, seed)
    streaks(img, x0, x1, y1 + 4, 24, 0.5, seed)
    r = np.random.default_rng(seed)
    pane = flat(y1 - y0, x1 - x0, 0x0c0a09)
    for j in range(0, y1 - y0, 9):                    # leaded glass; most of it was blown in
        for i in range(0, x1 - x0, 8):
            if r.random() < 0.55:
                c = hexed(GLASS[r.integers(len(GLASS))]) * (0.9 + 0.7 * r.random())
                pane[j + 1:j + 9, i + 1:i + 8] = c
                pane[j + 1:j + 3, i + 1:i + 5] = np.clip(c * 1.6, 0, 1)
    pane[:, 15:17] = hexed(0x565144)
    img[y0:y1, x0:x1] = np.where(arch_mask(128, 96, x0, x1, y0, y1)[y0:y1, x0:x1, None], pane, hexed(0x4b463a))
    return img


def storey_niche(seed):
    img = ashlar(128, 96, seed)
    lichen(img, seed)
    grime(img, seed)
    mix(img, 0x14110d, arch_mask(128, 96, 32, 64, 28, 108) * 0.86)
    return img


def storey_frame(seed, window):
    """A framed house: black timbers with daub between, falling out."""
    img = flat(128, 96, 0x857a63) * (0.72 + 0.4 * joined(noise(128, 96, 4, 4, seed), 7))[..., None]
    speckle(img, 0.16, seed)
    lost = joined(np.clip((noise(128, 96, 5, 4, seed + 2) - 0.6) * 9, 0, 1), 8)
    lath = flat(128, 96, 0x2a2119)
    lath[::4] = hexed(0x5b4933)
    lath[1::4] = hexed(0x47392a)
    img[lost > 0.5] = lath[lost > 0.5]
    img[(np.roll(lost, 1, 0) > 0.5) & (lost <= 0.5)] *= 1.2
    grime(img, seed)
    if window:
        img[44:80, 36:60] = dark_opening(36, 24, seed)
        soot(img, 36, 60, 44, 30, 0.75, seed)
    return img


def concrete(h, w, seed, colour=0x6f6b60):
    img = flat(h, w, colour) * (0.72 + 0.42 * joined(noise(h, w, 4, 4, seed), 9))[..., None]
    for y in range(0, h, 16):                         # the marks of the boards it was poured in
        img[y] *= 0.68
        img[min(h - 1, y + 1)] = np.clip(img[min(h - 1, y + 1)] * 1.12, 0, 1)
    mix(img, 0x2a251d, np.clip(joined(noise(h, w, 5, 4, seed + 1), 10) * 2.4 - 1.35, 0, 1) * 0.7)
    r = np.random.default_rng(seed)
    for _ in range(h * w // 700):                     # splinter marks
        x, y, n = int(4 + r.random() * (w - 10)), int(4 + r.random() * (h - 10)), int(r.integers(1, 4))
        img[y:y + n, x:x + n] *= 0.5
        img[y - 1, x:x + n] = np.clip(img[y - 1, x:x + n] * 1.4, 0, 1)
    return speckle(img, 0.14, seed)


def storey_slit(seed):
    img = concrete(128, 96, seed)
    grime(img, seed)
    img[48:64, 8:88] = hexed(0x0b0908)
    soot(img, 8, 88, 48, 20, 0.7, seed)
    streaks(img, 4, 92, 64, 34, 0.55, seed)
    streaks(img, 20, 40, 66, 44, 0.45, seed + 1, 0x5e3a22)
    return img


def storey_concrete(seed):
    img = concrete(128, 96, seed)
    d = np.hypot((np.mgrid[0:128, 0:96][1] - 60) / 20, (np.mgrid[0:128, 0:96][0] - 46) / 17) + (noise(128, 96, 9, 3, seed) - 0.5) * 0.9
    mix(img, 0x3f3a32, (d < 1) * 0.8)                   # a bite out of it, with the bars showing
    for x in (48, 58, 68):
        img[34:60, x:x + 2] = np.where((d < 0.95)[34:60, x:x + 2, None], hexed(0x6b3f25), img[34:60, x:x + 2])
    streaks(img, 46, 72, 62, 40, 0.5, seed, 0x5e3a22)
    grime(img, seed)
    return img


def draw_skull(img, x, y, s, r):
    """One skull seen from the front, `s` texels across, its crown at y."""
    h, w, _ = img.shape
    c = hexed([0x9a8f73, 0x887d63, 0xa59a80, 0x776c55][r.integers(4)]) * (0.75 + 0.3 * r.random())
    for j in range(int(s * 1.15)):
        for i in range(s):
            u, v = (i + 0.5) / s * 2 - 1, (j + 0.5) / s * 2 - 1
            inside = u * u + v * v < 1 if v < 0.3 else abs(u) < 0.62 and v < 1.25
            if not inside or not (0 <= y + j < h):
                continue
            k = c * (1.18 - 0.3 * (v + 1) / 2 - 0.25 * max(0, u))
            if (abs(abs(u) - 0.42) < 0.24 and abs(v - 0.12) < 0.25) or (abs(u) < 0.1 and 0.35 < v < 0.62):
                k = hexed(0x14100c)
            elif v > 0.85 and i % 2 == 0:
                k = c * 0.45
            img[y + j, (x + i) % w] = k


def bones_wall(h, w, seed):
    """An ossuary wall: courses of skulls between courses of thigh bones laid end on."""
    img = flat(h, w, 0x1c1712)
    r = np.random.default_rng(seed)
    y, k = 0, 0
    while y < h:
        if k % 2 == 0:
            for x in range(0, w, 16):
                draw_skull(img, x + 1, y + int(r.integers(0, 2)), 14, r)
            y += 17
        else:
            for row in range(2):
                for x in range(0, w, 8):
                    c = hexed([0x8b8068, 0x776c55, 0x968b72][r.integers(3)]) * (0.7 + 0.35 * r.random())
                    yy, xx = np.mgrid[0:7, 0:7]
                    knob = np.minimum(np.hypot(xx - 2, yy - 3), np.hypot(xx - 5, yy - 3)) < 2.1
                    a, b = y + row * 7, (x + row * 4) % w
                    if a + 7 <= h and b + 7 <= w:
                        img[a:a + 7, b:b + 7][knob] = c
                        img[a, b:b + 7][knob[1]] = c * 1.2
            y += 15
        k += 1
    img *= (0.68 + 0.5 * joined(noise(h, w, 4, 3, seed + 1), 11))[..., None]
    return speckle(img, 0.12, seed)


def tin(h, w, seed):
    """Corrugated iron: painted waves, rust from the edges and the nail holes."""
    x = np.arange(w)
    img = flat(h, w, 0x57544c) * (0.72 + 0.36 * np.sin(x / 6 * 2 * math.pi))[None, :, None]
    img *= (0.75 + 0.4 * noise(h, w, 4, 3, seed))[..., None]
    mix(img, 0x6e3c21, np.clip(noise(h, w, 5, 4, seed + 1) * 2.6 - 1.05, 0, 1) * 0.85)
    for y in range(8, h, 34):
        for q in range(4, w, 18):
            img[y, q] = hexed(0x15100c)
            streaks(img, q, q + 1, y + 1, 14, 0.6, seed + q + y, 0x7a4526)
    mix(img, 0x2e2519, np.clip(np.linspace(-3, 1, h), 0, 1)[:, None] * np.ones((h, w)) * 0.7)
    return speckle(img, 0.14, seed)


def stakes_paint(h, w, seed, count=7):
    img = np.zeros((h, w, 3))
    r = np.random.default_rng(seed)
    bark = paint_bark()
    for k in range(count):
        a, b = round(k * w / count), round((k + 1) * w / count)
        off = int(r.integers(0, 24))
        strip = np.tile(bark, (h // 64 + 1, 2, 1))[:h, off:off + b - a] * (1.05 + 0.4 * r.random())
        img[:, a:b] = strip * np.sin(np.linspace(0.35, 2.8, b - a))[None, :, None]
    grime(img, seed)
    return img


def flags(n, seed, colour=0x6a6558, big=24):
    """Flagstones seen from above, with weeds and mud in the joints, one or two gone."""
    img = flat(n, n, 0x2b241b)
    r = np.random.default_rng(seed)
    y = 0
    while y < n:
        x, h = 0, big
        while x < n:
            w = int(r.integers(big - 6, big + 12))
            w = n - x if n - x - w < 10 else w
            if r.random() > 0.1:
                stone_block(img, x, y, x + w - 1, y + h - 1, seed * 31 + x * 7 + y, colour)
            x += w
        y += h
    img *= (0.7 + 0.45 * noise(n, n, 4, 4, seed + 1))[..., None]
    for _ in range(4):
        x, yy, way = r.random() * n, r.random() * n, r.random() * 6
        for _ in range(40):
            way += (r.random() - 0.5) * 0.9
            x, yy = x + math.cos(way), yy + math.sin(way)
            img[int(yy) % n, int(x) % n] *= 0.5
    mix(img, 0x3a3123, np.clip(noise(n, n, 4, 3, seed + 2) * 2.4 - 1.2, 0, 1) * 0.8)
    return img


def cobbles(n, seed):
    img = flat(n, n, 0x201b15)
    r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:n, 0:n]
    for row in range(n // 8):
        for col in range(n // 8):
            cx, cy = col * 8 + 4 + (row % 2) * 4, row * 8 + 4
            dx, dy = (xx - cx + n / 2) % n - n / 2, yy - cy
            d = np.hypot(dx / 3.7, dy / 3.5)
            c = hexed([0x5f5b51, 0x6b665a, 0x534f47, 0x655c4e][r.integers(4)]) * (0.75 + 0.4 * r.random())
            m = d < 1
            img[m] = (c * (1.25 - 0.45 * d - 0.03 * (dx + dy))[..., None])[m]
    img *= (0.7 + 0.45 * noise(n, n, 3, 3, seed))[..., None]
    mix(img, 0x3a2e20, np.clip(noise(n, n, 4, 3, seed + 1) * 2.6 - 1.25, 0, 1) * 0.85)
    return speckle(img, 0.1, seed)


def mosaic(n, seed):
    """A chapel floor: a worn eight-pointed star in tile, no sign of any order."""
    yy, xx = np.mgrid[0:n, 0:n]
    u, v = (xx + 0.5) / n * 2 - 1, (yy + 0.5) / n * 2 - 1
    star = np.minimum(np.maximum(np.abs(u), np.abs(v)), (np.abs(u) + np.abs(v)) / 1.414)
    img = flat(n, n, 0x6f695a)
    for hi, c in ((0.9, 0x35302a), (0.82, 0x7a7260), (0.62, 0x4a2e25), (0.5, 0x7d7257), (0.34, 0x2f3130), (0.2, 0x7c6a3c)):
        img[star < hi] = hexed(c)
    img[(xx % 4 == 0) | (yy % 4 == 0)] *= 0.72
    img *= (0.72 + 0.4 * np.random.default_rng(seed).random((n // 4 + 1, n // 4 + 1)).repeat(4, 0).repeat(4, 1)[:n, :n])[..., None]
    lost = noise(n, n, 4, 4, seed + 1)
    mix(img, 0x3a3123, np.clip((lost - 0.55) * 9, 0, 1) * 0.92)
    return speckle(img, 0.12, seed)


def churned(n, seed):
    """Broken ground: black wet clods, pale stone and brick turned up. Darker and harsher than the ground round it, so it shows."""
    v = noise(n, n, 6, 4, seed)
    img = flat(n, n, 0x33271b) * (0.4 + 1.25 * v)[..., None]
    lit = np.clip((v - np.roll(np.roll(v, 1, 0), 1, 1)) * 14, -0.45, 0.7)
    img *= (1 + lit)[..., None]
    r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:n, 0:n]
    lies = noise(n, n, 4, 3, seed + 6)
    for _ in range(n * n // 90):
        x, y, a, b, t = r.random() * n, r.random() * n, 1.0 + r.random() * 2.8, 0.9 + r.random() * 1.5, r.random() * math.pi
        if lies[int(y), int(x)] < 0.42 + 0.3 * r.random():
            continue
        dx, dy = (xx - x + n / 2) % n - n / 2, (yy - y + n / 2) % n - n / 2
        p, q = dx * math.cos(t) + dy * math.sin(t), -dx * math.sin(t) + dy * math.cos(t)
        inside = (np.abs(p) < a) & (np.abs(q) < b)
        c = hexed([0x54392c, 0x5c4234, 0x605a4d, 0x6c6658, 0x463f36, 0x4f3e2b][r.integers(6)]) * (0.75 + 0.45 * r.random())
        img[np.roll(np.roll(inside, 1, 0), 1, 1)] *= 0.45
        img[inside] = c
        img[inside & (q < -b + 1)] = np.clip(c * 1.3, 0, 1)
    return speckle(img, 0.18, seed)


def crater_paint(n, seed):
    """A shell hole from above: black in the middle, streaked clay sides, a crust of thrown earth, rays of it outside."""
    yy, xx = np.mgrid[0:n, 0:n]
    u, v = (xx + 0.5) / n * 2 - 1, (yy + 0.5) / n * 2 - 1
    d, a = np.hypot(u, v), np.arctan2(v, u)
    img = churned(n, seed)
    ray = 0.5 + 0.5 * np.sin(a * 17 + 5 * noise(n, n, 4, 3, seed + 1)) * np.sin(a * 7 + 2)
    side = np.clip((0.66 - d) / 0.4, 0, 1)
    img *= (1.25 - 1.05 * side + 0.35 * np.exp(-((d - 0.66) / 0.1) ** 2) * 1.4)[..., None]
    img *= (0.75 + 0.5 * ray * np.clip(d * 1.6, 0, 1))[..., None]
    mix(img, 0x0e0b08, np.clip((0.34 - d) / 0.2, 0, 1) * 0.85)
    return img


def marble(n, seed, colour=0x8c877a):
    img = flat(n, n, colour) * (0.66 + 0.5 * noise(n, n, 4, 4, seed))[..., None]
    img[np.abs(noise(n, n, 4, 3, seed + 1) - 0.5) < 0.016] *= 0.6
    mix(img, 0x34301f, np.clip(noise(n, n, 5, 3, seed + 2) * 2.4 - 1.2, 0, 1) * 0.7)
    return speckle(img, 0.14, seed)


def grave_paint(seed):
    """A headstone: a plain cross cut in it, lines worn past reading, moss at the foot."""
    img = marble(64, seed)[:, :48].copy()
    for y in range(10, 30):
        img[y, 22:26] *= 0.5
        img[y, 26] = np.clip(img[y, 26] * 1.3, 0, 1)
    img[15:18, 16:32] *= 0.5
    r = np.random.default_rng(seed)
    for y in (36, 41, 46, 51):
        for x in range(10, 38):
            if r.random() < 0.6:
                img[y:y + 2, x] *= 0.62
    grime(img, seed)
    return img


def plate(h, w, seed, colour=0x4a4841):
    """Armour plate: riveted seams, scorch, chipped edges bright, rust running from the rivets."""
    img = flat(h, w, colour) * (0.7 + 0.45 * noise(h, w, 4, 4, seed))[..., None]
    mix(img, 0x5f3821, np.clip(noise(h, w, 5, 4, seed + 1) * 2.5 - 1.2, 0, 1) * 0.8)
    for x in (0, w // 2):
        img[:, x] = hexed(0x15120e)
        img[:, (x + 1) % w] = np.clip(img[:, (x + 1) % w] * 1.4, 0, 1)
    for y in range(4, h, 9):
        for x in (4, w // 2 - 4, w // 2 + 4, w - 4):
            img[y:y + 2, x:x + 2] = np.clip(img[y:y + 2, x:x + 2] * 1.6 + 0.04, 0, 1)
            img[y + 2, x:x + 2] *= 0.35
            streaks(img, x, x + 1, y + 3, 7, 0.5, seed + x + y, 0x7a4526)
    return speckle(img, 0.14, seed)


def track_paint():
    img = paint_iron(32, 64, 340) * 0.75
    for x in range(0, 64, 8):
        img[:, x] = hexed(0x0c0a08)
        img[:, x + 1:x + 3] = np.clip(img[:, x + 1:x + 3] * 1.7 + 0.03, 0, 1)
    return img


def wattle(h, w, seed):
    """Willow woven round stakes: a trench side, a gabion."""
    img = np.zeros((h, w, 3))
    r = np.random.default_rng(seed)
    for row in range(h // 4):
        c = hexed([0x5a4a33, 0x6a573a, 0x4b3d2a][r.integers(3)]) * (0.8 + 0.35 * r.random())
        x = np.arange(w)
        over = np.sin((x / 8 + (row % 2)) * math.pi)
        img[row * 4:row * 4 + 4] = (c * (0.72 + 0.42 * over)[:, None])[None]
        img[row * 4] *= 1.25
        img[row * 4 + 3] *= 0.4
    grime(img, seed)
    return speckle(img, 0.18, seed)


def earth_paint(n, seed):
    img = flat(n, n, 0x493a28) * (0.55 + 0.85 * noise(n, n, 6, 4, seed))[..., None]
    r = np.random.default_rng(seed)
    for _ in range(n * n // 160):
        x, y, s = int(r.integers(0, n - 4)), int(r.integers(1, n - 4)), int(r.integers(1, 4))
        img[y:y + s, x:x + s + 1] = hexed([0x6c6656, 0x5c4c36, 0x2a2118][r.integers(3)]) * (0.8 + 0.4 * r.random())
        img[y + s, x:x + s + 1] *= 0.5
    return speckle(img, 0.2, seed)


def turf(n, seed):
    img = flat(n, n, 0x3c3a24) * (0.55 + 0.8 * noise(n, n, 6, 4, seed))[..., None]
    r = np.random.default_rng(seed)
    for _ in range(n * n // 14):
        x, y = int(r.integers(0, n)), int(r.integers(2, n))
        img[y - 2:y, x] = hexed([0x55512f, 0x6a6039, 0x2c2b1a, 0x4a4a2a][r.integers(4)]) * (0.8 + 0.4 * r.random())
    mix(img, 0x3a2d1e, np.clip(noise(n, n, 4, 3, seed + 1) * 2.4 - 1.15, 0, 1) * 0.85)
    return img


def skull_face():
    img = flat(24, 24, 0x8f8469)
    draw_skull(img, 0, 0, 24, np.random.default_rng(3))
    return img


def bone_paint():
    img = flat(24, 48, 0x8f8469) * (0.7 + 0.45 * noise(24, 48, 5, 3, 360))[..., None]
    mix(img, 0x3a2d1e, np.clip(noise(24, 48, 4, 3, 361) * 2 - 1, 0, 1) * 0.7)
    return speckle(img, 0.14, 362)


def cloth_paint(seed, colour):
    img = flat(64, 48, colour) * (0.68 + 0.4 * noise(64, 48, 3, 3, seed))[..., None]
    img *= (0.85 + 0.2 * np.sin(np.arange(48) / 48 * 18 + 3 * noise(64, 48, 3, 2, seed + 1)))[..., None]
    mix(img, 0x241b12, np.clip(noise(64, 48, 4, 3, seed + 2) * 2.2 - 1.05, 0, 1) * 0.8)
    return speckle(img, 0.12, seed)


def brass_paint():
    img = flat(32, 32, 0x6b5a30) * (0.6 + 0.65 * noise(32, 32, 4, 4, 370))[..., None]
    mix(img, 0x2f4034, np.clip(noise(32, 32, 5, 3, 371) * 2.4 - 1.2, 0, 1) * 0.7)
    return speckle(img, 0.16, 372)


for name, picture in {
    "storey_ashlar": (lambda a: (lichen(a, 300), grime(a, 300), a)[2])(ashlar(128, 96, 300)),
    "storey_lancet": storey_lancet(301), "storey_niche": storey_niche(302),
    "storey_frame": storey_frame(303, False), "storey_framed_window": storey_frame(304, True),
    "storey_slit": storey_slit(305), "storey_concrete": storey_concrete(306),
    "storey_bones": bones_wall(128, 96, 307), "storey_tin": tin(128, 96, 308), "storey_stakes": stakes_paint(128, 96, 309),
    "churned": churned(128, 320), "crater": crater_paint(128, 321), "earth": earth_paint(128, 322),
    "flags": flags(96, 323), "cobbles": cobbles(96, 324), "mosaic": mosaic(96, 325), "turf": turf(96, 326),
    "slab": concrete(96, 96, 327), "brickface": bricks(96, 96, 328),
    "crown_stone": ashlar(64, 96, 310), "crown_concrete": concrete(64, 96, 311),
    "plate": plate(64, 96, 330), "wattle": wattle(64, 64, 331), "marble": marble(64, 332), "grave": grave_paint(333),
    "shroud": cloth_paint(334, 0x77705e), "canvas": cloth_paint(335, 0x4a4a34), "banner": cloth_paint(336, 0x2b2320),
    "track": track_paint(), "bone": bone_paint(), "brass": brass_paint(), "skull": skull_face(),
}.items():
    atlas.add(name, picture)


def drift(n, seed, colour, low, contrast=0.35):
    """What the sky lays on everything: snow, ash or soot, seen from above."""
    v = noise(n, n, 4, 4, seed)
    img = flat(n, n, colour) * (1 - contrast + contrast * 1.5 * v)[..., None]
    mix(img, low, np.clip(noise(n, n, 5, 3, seed + 1) * 2.4 - 1.35, 0, 1) * 0.6)
    return speckle(img, 0.08, seed)


def roof_paint(seed):
    """Slates in courses, a few slipped or gone."""
    img = flat(64, 64, 0x15120f)
    r = np.random.default_rng(seed)
    for row in range(8):
        for col in range(-1, 8):
            if r.random() < 0.1:
                continue
            x0, y0 = col * 8 + (row % 2) * 4, row * 8 + int(r.random() < 0.15) * 2
            c = hexed([0x3d3f42, 0x35363a, 0x494844, 0x2f3033][r.integers(4)]) * (0.85 + 0.35 * r.random())
            a, b = max(0, x0), min(64, x0 + 7)
            if b > a:
                img[y0:min(64, y0 + 8), a:b] = c
                img[min(63, y0 + 7), a:b] = c * 0.45
                img[y0:min(64, y0 + 8), a] = c * 1.25
    lichen(img, seed, 0.4)
    return speckle(img, 0.15, seed)


for name, picture in {"snow": drift(64, 390, 0x9ea3aa, 0x7b808a, 0.24), "ash": drift(64, 392, 0x5f5b55, 0x35322e), "soot": drift(64, 394, 0x1f1b18, 0x0d0b0a, 0.5), "slates": roof_paint(396)}.items():
    atlas.add(name, picture)
# Candle flame and ember: they glow in the High graphics (an alpha under three quarters is the figures' own mark for it).
for name, colour in {"flame": 0xffb347, "ember": 0xc8421a}.items():
    p = flat(12, 12, colour)
    p *= (0.75 + 0.4 * noise(12, 12, 3, 2, 380))[..., None]
    atlas.add(name, p, 0.5)


# ---------------------------------------------------------------- modelling (x right, y up, z towards the viewer; inches)

bpy.ops.wm.read_factory_settings(use_empty=True)
SCRATCH = Path(tempfile.mkdtemp())


def material(name, picture, alpha):
    path = SCRATCH / f"{name}.png"
    Image.fromarray((np.dstack([posterise(picture), alpha]) * 255).round().astype(np.uint8)).save(path, optimize=True)
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    tex = m.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(str(path))
    tex.interpolation = "Closest"
    shader = m.node_tree.nodes["Principled BSDF"]
    shader.inputs["Roughness"].default_value = 1
    m.node_tree.links.new(tex.outputs["Color"], shader.inputs["Base Color"])
    return m


ATLAS_MATERIAL = material("atlas", atlas.img, atlas.alpha)


class Piece:
    """Faces with their own texture corners, shade and smoothing."""

    def __init__(self):
        self.faces = []

    def face(self, points, uv, shade=1.0, smooth=False):
        shades = shade if isinstance(shade, (list, tuple)) else [shade] * len(points)
        self.faces.append(([tuple(p) for p in points], uv, shades, smooth))

    def box(self, x0, y0, z0, x1, y1, z1, side, end=None, shade=1.0, skip="", along="x", tilt=None):
        """A box; its long sides carry `side` scaled to the painting's own density, its ends `end`."""
        end = end or side
        c = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
        if tilt:
            c = [tilt(p) for p in c]
        sides = {"f": (4, 5, 6, 7), "b": (1, 0, 3, 2), "r": (5, 1, 2, 6), "l": (0, 4, 7, 3), "t": (7, 6, 2, 3), "u": (0, 1, 5, 4)}
        dims = {"f": (x1 - x0, y1 - y0), "b": (x1 - x0, y1 - y0), "r": (z1 - z0, y1 - y0), "l": (z1 - z0, y1 - y0), "t": (x1 - x0, z1 - z0), "u": (x1 - x0, z1 - z0)}
        ends = {"x": "rl", "y": "tu", "z": "fb"}[along]
        for k, ids in sides.items():
            if k in skip:
                continue
            name = end if k in ends else side
            _, _, pw, ph = atlas.at[name]
            a, b = dims[k]
            flip = k not in ends and ((along == "y") or (along == "z" and k in "rltu" and k in "tu"))
            if flip:
                a, b = b, a
            s1, t1 = min(1, a * PX / pw), min(1, b * PX / ph)
            s0, t0 = RND.random() * (1 - s1), RND.random() * (1 - t1)
            uv = [atlas.uv(name, s0 + s1 * i, t0 + t1 * j) for i, j in ((0, 0), (1, 0), (1, 1), (0, 1))]
            if flip:
                uv = uv[1:] + uv[:1]
            sh = shade * (0.62 if k == "u" else 1.0)
            self.face([c[i] for i in ids], uv, sh)

    def add(self, other, move):
        for pts, uv, shade, smooth in other.faces:
            self.faces.append(([move(p) for p in pts], uv, shade, smooth))

    def node(self, name, mat=ATLAS_MATERIAL):
        verts, index, faces, seen = [], {}, [], set()
        for pts, *_ in self.faces:
            ids = []
            for p in pts:
                k = tuple(round(c, 4) for c in p)
                if k not in index:
                    index[k] = len(verts)
                    verts.append((p[0], -p[2], p[1]))        # Blender stands on z
                ids.append(index[k])
            if frozenset(ids) in seen:                       # the back of a two-sided sliver has corners of its own
                ids = list(range(len(verts), len(verts) + len(pts)))
                verts.extend((q[0], -q[2], q[1]) for q in pts)
            seen.add(frozenset(ids))
            faces.append(ids)
        good = [i for i, f in enumerate(faces) if len(set(f)) == len(f)]
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(verts, [], [faces[i] for i in good])
        mesh.materials.append(mat)
        uvs = mesh.uv_layers.new(name="UVMap")
        colours = mesh.color_attributes.new("Shade", "FLOAT_COLOR", "CORNER")
        n = 0
        for poly, i in zip(mesh.polygons, good):
            _, uv, shade, smooth = self.faces[i]
            poly.use_smooth = smooth
            for k in range(len(uv)):
                uvs.data[n].uv = uv[k]
                colours.data[n].color = (shade[k],) * 3 + (1,)
                n += 1
        mesh.color_attributes.active_color = colours
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.triangulate(bm, faces=bm.faces, quad_method="BEAUTY", ngon_method="BEAUTY")
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        size = [max(v[i] for v in verts) - min(v[i] for v in verts) for i in range(3)]
        print(f"KIT {name}: {len(mesh.polygons)} triangles, {size[0]:.2f} x {size[2]:.2f} x {size[1]:.2f}")
        return obj


def shell(piece, name, solid, height, loose):
    """A panel of wall from the cells still standing: painted front, plastered back, torn brick where it broke off. The broken
    edge is knocked out of line and flat runs are joined, so the wall reads as masonry and not as a staircase."""
    rows = round(height / CELL)
    is_solid = lambda c, r: 0 <= c < COLS and 0 <= r < rows and solid[r][c]
    bm = bmesh.new()
    made = {}
    r = random.Random(name)
    shift = {}

    def vert(c, row, back):
        k = (c, row, back)
        if k not in made:
            around = [is_solid(c - 1, row - 1), is_solid(c, row - 1), is_solid(c - 1, row), is_solid(c, row)]
            dx = dy = 0.0
            if loose(c, row) and not all(around) and 0 < c < COLS and row > 0:
                if (c, row) not in shift:
                    shift[(c, row)] = ((r.random() - 0.5) * 0.06, (r.random() - 0.62) * 0.07)
                dx, dy = shift[(c, row)]
                if back:
                    dx, dy = dx * 0.4 + (r.random() - 0.5) * 0.04, dy - r.random() * 0.03
            x, y = c * CELL - W / 2 + dx, min(height, row * CELL + dy)
            made[k] = bm.verts.new((x, y, -THICK if back else 0.0))
        return made[k]

    edge_faces = []
    for row in range(rows):
        for c in range(COLS):
            if not is_solid(c, row):
                continue
            for back in (False, True):
                q = [vert(c, row, back), vert(c + 1, row, back), vert(c + 1, row + 1, back), vert(c, row + 1, back)]
                bm.faces.new(q[::-1] if back else q)
            for dc, dr, a, b in ((-1, 0, (c, row + 1), (c, row)), (1, 0, (c + 1, row), (c + 1, row + 1)), (0, 1, (c + 1, row + 1), (c, row + 1)), (0, -1, (c, row), (c + 1, row))):
                if is_solid(c + dc, row + dr) or (dr == -1 and row == 0):
                    continue
                f = bm.faces.new([vert(*b, False), vert(*a, False), vert(*a, True), vert(*b, True)])
                edge_faces.append(f)
    bm.normal_update()
    bmesh.ops.dissolve_limit(bm, angle_limit=0.02, verts=bm.verts[:], edges=bm.edges[:], use_dissolve_boundaries=False)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], ngon_method="BEAUTY")
    bm.normal_update()
    for f in bm.faces:
        pts = [tuple(v.co) for v in f.verts]
        if all(p[2] > -1e-5 for p in pts):
            piece.face(pts, [atlas.uv(name, p[0] / W + 0.5, p[1] / height) for p in pts])
        elif all(p[2] < -THICK + 1e-5 for p in pts):
            piece.face(pts, [atlas.uv("inside", 0.5 - p[0] / W, p[1] / STOREY) for p in pts], 0.72)
        else:
            up = abs(f.normal.y) > 0.6
            uv = [atlas.uv("raw", (p[0] + W / 2) % 1.6 / 1.6 if up else (p[2] + THICK) / 1.0 + 0.2, (p[2] + THICK) + 0.3 if up else p[1] / STOREY) for p in pts]
            piece.face(pts, uv, 0.8 if f.normal.y > 0 else 0.55)
    bm.free()


def panel(name):
    opening, box = PANELS[name]
    rows = round(STOREY / CELL)
    solid = [[True] * COLS for _ in range(rows)]
    if opening == "hole":
        ragged = [0.1, -0.12, 0.16, 0.0, 0.13, -0.08, 0.12, -0.15, 0.06, 0.14, -0.1, 0.05]
        for row in range(rows):
            for c in range(COLS):
                a = math.hypot((c + 0.5 - 6.25) / 3.1, (row + 0.5 - 8.75) / 3.1)
                if a < 0.95 + ragged[(c * 5 + row * 7) % 12]:
                    solid[row][c] = False
    elif opening:
        c0, c1, r0, r1 = opening
        for row in range(r0, r1):
            for c in range(c0, c1):
                solid[row][c] = False
        if name == "storey_door":                      # the arch's shoulders
            solid[r1 - 1][c0] = solid[r1 - 1][c1 - 1] = True
    p = Piece()
    shell(p, name, solid, STOREY, (lambda c, r: True) if opening == "hole" else (lambda c, r: False))
    # What shows through the opening, set back in the wall: the same painting, so a far building can be a flat picture of it.
    if box:
        x0, y0, x1, y1 = box
        a, b = x0 / PX - W / 2, x1 / PX - W / 2
        lo, hi = STOREY - y1 / PX, STOREY - y0 / PX
        z = -THICK * 0.72
        uv = [atlas.uv(name, x0 / 96, 1 - y1 / 128), atlas.uv(name, x1 / 96, 1 - y1 / 128), atlas.uv(name, x1 / 96, 1 - y0 / 128), atlas.uv(name, x0 / 96, 1 - y0 / 128)]
        p.face([(a, lo, z), (b, lo, z), (b, hi, z), (a, hi, z)], uv)
        dark = [atlas.uv("dark", *q) for q in ((0, 0), (1, 0), (1, 1), (0, 1))]
        p.face([(b, lo, z - 0.01), (a, lo, z - 0.01), (a, hi, z - 0.01), (b, hi, z - 0.01)], dark)
        if name in ("storey_window", "storey_boarded"):
            p.box(a - 0.09, hi - 0.01, -0.06, b + 0.09, hi + 0.12, 0.05, "stone")                     # lintel
            p.box(a - 0.07, lo - 0.07, -0.08, b + 0.07, lo + 0.01, 0.075, "stone")                    # sill
            if name == "storey_window":                 # one shutter hangs, the other is gone
                p.box(a - 0.27, lo + 0.03, 0.0, a - 0.02, hi - 0.02, 0.035, "planks", along="y", tilt=lambda q: (q[0] - (q[1] - lo) * 0.09, q[1] - (q[0] - a) * 0.09, q[2]))
        elif name == "storey_door":
            for x in (a - 0.09, b):                     # jambs
                p.box(x, 0, -0.06, x + 0.09, hi - 0.06, 0.045, "stone", along="y")
            for k in range(5):                          # the arch, in wedge stones
                t0, t1 = math.pi * (k / 5), math.pi * ((k + 1) / 5)
                mid, base, inner, outer = (a + b) / 2, hi - 0.16, 0.26, 0.4
                ring = lambda t, q, z: (mid + math.cos(t) * q, base + math.sin(t) * q * 0.72, z)
                s0, s1 = k / 5, (k + 0.9) / 5
                uvq = [atlas.uv("stone", s0, 0.2), atlas.uv("stone", s1, 0.2), atlas.uv("stone", s1, 0.9), atlas.uv("stone", s0, 0.9)]
                f = [ring(t0, inner, 0.05), ring(t0, outer, 0.05), ring(t1, outer, 0.05), ring(t1, inner, 0.05)]
                w = [ring(t0, inner, -0.06), ring(t0, outer, -0.06), ring(t1, outer, -0.06), ring(t1, inner, -0.06)]
                p.face(f, uvq, 1.0 if k % 2 else 0.88)
                p.face([f[1], w[1], w[2], f[2]], uvq, 0.95)
                p.face([f[0], f[3], w[3], w[0]], uvq, 0.6)
            p.box(a - 0.1, 0, -0.02, b + 0.1, 0.06, 0.1, "stone")                                     # the step
    p.node(name)
    # The flat picture of the same panel, for the town in the distance.
    f = Piece()
    f.face([(-W / 2, 0, 0), (W / 2, 0, 0), (W / 2, STOREY, 0), (-W / 2, STOREY, 0)], [atlas.uv(name, *q) for q in ((0, 0), (1, 0), (1, 1), (0, 1))])
    f.face([(W / 2, 0, 0), (-W / 2, 0, 0), (-W / 2, STOREY, 0), (W / 2, STOREY, 0)], [atlas.uv("inside", *q) for q in ((0, 0), (1, 0), (1, 1), (0, 1))], 0.6)
    f.node(name.replace("storey_", "far_"))


def crown(name):
    heights, _ = CROWNS[name]
    rows = round(CROWN / CELL)
    p = Piece()
    shell(p, name, [[r < heights[c] for c in range(COLS)] for r in range(rows)], CROWN, lambda c, r: not (name == "crown_window" and 4 <= c <= 8 and r <= 6))
    if name == "crown_window":
        p.box(-0.32, 0.06, -0.09, 0.32, 0.14, 0.06, "stone")
    p.node(name)


def pier(name, height, broken):
    """A corner of the building: long and short stones laid turn about, wider than the wall."""
    p = Piece()
    y, k = 0.0, 0
    r = random.Random(name)
    while y < height - 0.05:
        h = min(0.25, height - y)
        a, b = (0.17, 0.13) if k % 2 else (0.13, 0.17)
        if broken and y > height * 0.55:
            a *= 0.94 - 0.25 * r.random()
        j = lambda: (r.random() - 0.5) * 0.012
        p.box(-a + j(), y + 0.004, -b + j(), a + j(), y + h - 0.004, b + j(), "stone", shade=0.86 + 0.2 * r.random(), skip="u")
        y += h
        k += 1
    p.node(name)


def lump(radius, seed, squash=(1, 1, 1), rough=0.25, detail=1, cut=None):
    """A stone: a ball knocked flat on random sides."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=detail, radius=radius)
    r = random.Random(seed)
    planes = []
    for _ in range(7):
        n = np.array([r.gauss(0, 1) for _ in range(3)])
        planes.append((n / np.linalg.norm(n), radius * (0.62 + 0.3 * r.random())))
    for v in bm.verts:
        co = np.array(v.co) * (1 + (r.random() - 0.5) * rough)
        for n, d in planes:
            over = co @ n - d
            if over > 0:
                co = co - n * over
        v.co = co * np.array(squash)
    if cut:
        bmesh.ops.dissolve_limit(bm, angle_limit=cut, verts=bm.verts[:], edges=bm.edges[:])
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    out = [[tuple(v.co) for v in f.verts] for f in bm.faces]
    bm.free()
    return out


def stone_faces(p, faces, tex, lift, density=1.0, base=1.0):
    for pts in faces:
        n = np.cross(np.subtract(pts[1], pts[0]), np.subtract(pts[2], pts[0]))
        ax = int(np.argmax(np.abs(n)))
        u, v = [(2, 1), (0, 2), (0, 1)][ax]
        uv = [atlas.uv(tex, 0.5 + q[u] * density, 0.5 + q[v] * density) for q in pts]
        p.face([(q[0], q[1] + lift, q[2]) for q in pts], uv, [base * min(1.05, max(0.45, 0.62 + (q[1] + lift) * 1.8)) for q in pts])


def rubble():
    for i in range(3):
        p = Piece()
        faces = lump(0.5, 300 + i, (1, 0.72, 0.8), 0.3, 1, 0.3)
        low = min(q[1] for f in faces for q in f)
        stone_faces(p, faces, "rock", -low - 0.06, 0.9)
        p.node(f"stone_{i}")
    # Brick ends, a few to a heap: laid as they fell.
    r = random.Random(41)
    for i in range(2):
        p = Piece()
        for k in range(5 if i else 3):
            a, tip, turn = r.random() * 6.28, (r.random() - 0.5) * 0.7, (r.random() - 0.5) * 0.5
            x, z = (r.random() - 0.5) * 0.42, (r.random() - 0.5) * 0.3
            lx, ly, lz = 0.07 + r.random() * 0.055, 0.05, 0.055

            def place(q, a=a, tip=tip, turn=turn, x=x, z=z, k=k):
                X, Y, Z = q
                X, Y = X * math.cos(tip) - Y * math.sin(tip), X * math.sin(tip) + Y * math.cos(tip)
                Y, Z = Y * math.cos(turn) - Z * math.sin(turn), Y * math.sin(turn) + Z * math.cos(turn)
                return (X * math.cos(a) + Z * math.sin(a) + x, max(0, Y + 0.05 + (0.06 if k > 2 else 0)), -X * math.sin(a) + Z * math.cos(a) + z)
            p.box(-lx, -ly, -lz, lx, ly, lz, "raw", shade=0.75 + 0.35 * r.random(), tilt=place, skip="u")
        p.node(f"bricks_{i}")


def mound(name, height_at, n=9, size=1.0, tex="scree", dark=0.5):
    """A heap over a square of ground: a displaced sheet that comes down to the ground at its edge."""
    p = Piece()
    pt = lambda i, j: ((i / n - 0.5) * size, height_at(i / n * 2 - 1, j / n * 2 - 1, i, j), (j / n - 0.5) * size)
    top = max(pt(i, j)[1] for i in range(n + 1) for j in range(n + 1))
    for i in range(n):
        for j in range(n):
            q = [pt(i, j + 1), pt(i + 1, j + 1), pt(i + 1, j), pt(i, j)]
            if max(v[1] for v in q) <= 0.0:
                continue
            uv = [atlas.uv(tex, v[0] / size + 0.5, 0.5 - v[2] / size) for v in q]
            shade = [dark + (1.05 - dark) * min(1, max(0, v[1] / top)) for v in q]
            for tri in ((0, 1, 2), (0, 2, 3)):
                p.face([q[k] for k in tri], [uv[k] for k in tri], [shade[k] for k in tri])
    return p


def heaps():
    r = random.Random(77)
    jag = {(i, j): r.random() for i in range(12) for j in range(12)}

    def fill(u, v, i, j):              # what lies inside a gutted building: fallen in from the walls, lowest in the middle
        return 0.72 + 0.16 * (abs(u) ** 2) + (jag[(i, j)] - 0.5) * 0.24
    p = mound("heap", fill, 6, 1.0, dark=0.35)
    for k in range(7):
        x, z, a = (r.random() - 0.5) * 0.8, (r.random() - 0.5) * 0.8, r.random() * 3.14
        s = 0.06 + r.random() * 0.05
        tip = (r.random() - 0.5) * 0.9
        p.box(-s, 0, -0.06, s, 0.09, 0.06, "raw", shade=0.9, skip="u", tilt=lambda q, x=x, z=z, a=a, tip=tip: (x + q[0] * math.cos(a) + q[2] * math.sin(a), 0.76 + q[1] + q[0] * tip, z - q[0] * math.sin(a) + q[2] * math.cos(a)))
    p.node("heap")

    def pile(u, v, i, j):              # a heap of its own, round, running out to nothing
        d = math.hypot(u, v)
        edge = 0.86 + 0.13 * math.sin(math.atan2(v, u) * 3 + 1) * 0.6
        return max(0.0, (1 - (d / edge) ** 1.4)) * (0.82 + 0.36 * jag[(i, j)]) - (0.02 if d >= edge else 0)
    mound("pile", pile, 9, 1.0).node("pile")


def rough_patch(name, seed, tex="scree"):
    """A yard and a half of ground broken up by shelling: an uneven sheet of brick and mud just proud of the earth. Models stand on
    the ground itself, so it stays thin, and its edge is torn so two side by side run together."""
    r = random.Random(seed)
    n = 8
    wob = {(i, j): ((r.random() - 0.5) * 0.12, r.random(), (r.random() - 0.5) * 0.12) for i in range(n + 1) for j in range(n + 1)}
    p = Piece()

    def pt(i, j):
        dx, h, dz = wob[(i, j)]
        rim = i in (0, n) or j in (0, n)
        if rim:                         # stay inside the square; the torn edge only goes inwards
            dx = abs(dx) * (4.5 if i == 0 else -4.5 if i == n else 0)
            dz = abs(dz) * (4.5 if j == 0 else -4.5 if j == n else 0)
            if i in (0, n) and j in (0, n):
                dx, dz = dx + (0.22 if i == 0 else -0.22), dz + (0.22 if j == 0 else -0.22)
        return ((i / n - 0.5) * 2 + dx, 0.004 if rim else 0.02 + 0.05 * h, (j / n - 0.5) * 2 + dz)
    for i in range(n):
        for j in range(n):
            q = [pt(i, j + 1), pt(i + 1, j + 1), pt(i + 1, j), pt(i, j)]
            uv = [atlas.uv(tex, v[0] / 2 + 0.5, 0.5 - v[2] / 2) for v in q]
            shade = [0.62 if v[1] < 0.01 else 0.8 + v[1] * 4 for v in q]
            for tri in ((0, 1, 2), (0, 2, 3)):
                p.face([q[k] for k in tri], [uv[k] for k in tri], [shade[k] for k in tri])
    p.node(name)


def bag(name, seed, ears):
    """A filled sandbag: fat in the middle, squared off where it is stitched, flattened by its neighbours. 0.6 x 0.22 x 0.3."""
    r = random.Random(seed)
    rings, around = 7, 9
    p = Piece()
    phase = r.random() * 6

    def pt(i, k):
        s = i / (rings - 1) * 2 - 1
        t = k / around * 2 * math.pi
        fat = 0.42 + 0.58 * max(0.0, 1 - abs(s) ** 5) ** 0.5
        c, sn = math.cos(t), math.sin(t)
        sq = lambda v: math.copysign(abs(v) ** 0.62, v)
        z = 0.148 * fat ** 0.5 * sq(c)
        y = 0.108 * fat * sq(sn)
        y += 0.012 * math.sin(s * 5 + phase) + (r.random() - 0.5) * 0.008
        return (math.copysign(abs(s) ** 0.8, s) * 0.29 + 0.01 * math.sin(t * 2 + phase), y, z)
    grid = [[pt(i, k) for k in range(around)] for i in range(rings)]
    for i in range(rings - 1):
        for k in range(around):
            q = [grid[i][k], grid[i + 1][k], grid[i + 1][(k + 1) % around], grid[i][(k + 1) % around]]
            uv = [atlas.uv("bag", (i + a) / (rings - 1), (k + b) / around) for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))]
            p.face(q, uv, [min(1.15, 0.85 + v[1] * 2.6) for v in q], True)
    for i, turn in ((0, 1), (rings - 1, -1)):
        ring = grid[i] if turn > 0 else grid[i][::-1]
        p.face(ring, [atlas.uv("bag", 0.03, 0.3 + 0.03 * k) for k in range(around)], 0.6, True)
    if ears:                                           # the tied neck, tucked down
        p.box(0.275, -0.045, -0.035, 0.31, 0.02, 0.04, "bag", shade=0.5)
    p.node(name)


def timber():
    r = random.Random(12)

    def split_beam(name, length, h, d, tex, splinter):
        """A length of timber along x, one end sawn, the other torn into splinters."""
        p = Piece()
        body = length / 2 - (0.12 if splinter else 0)
        p.box(-length / 2, -h / 2, -d / 2, body, h / 2, d / 2, tex, "end", along="x", skip="r" if splinter else "")
        if splinter:
            for k in range(3):
                a, b = -h / 2 + k * h / 3, -h / 2 + (k + 1) * h / 3
                tip = body + 0.04 + 0.08 * r.random()
                y, z = (a + b) / 2, (r.random() - 0.5) * d * 0.5
                base = [(body, a, d / 2), (body, a, -d / 2), (body, b, -d / 2), (body, b, d / 2)]
                for m in range(4):
                    q = [base[m], base[(m + 1) % 4], (tip, y, z)]
                    p.face(q, [atlas.uv("end", 0.1, 0.1), atlas.uv("end", 0.9, 0.1), atlas.uv("end", 0.5, 0.9)], 1.1)
        p.node(name)
    split_beam("beam", 1.0, 0.1, 0.1, "beam", False)           # stretched to length where it is used
    split_beam("beam_torn", 1.0, 0.1, 0.1, "beam", True)
    split_beam("plank", 1.0, 0.035, 0.16, "beam", False)
    split_beam("plank_torn", 1.0, 0.035, 0.16, "beam", True)

    # A frame of boards 1" x 1" for a tower's side: planks with gaps, nailed over darkness, one hanging loose.
    p = Piece()
    dark = [atlas.uv("dark", *q) for q in ((0, 0), (1, 0), (1, 1), (0, 1))]
    p.face([(-0.5, 0, -0.05), (0.5, 0, -0.05), (0.5, 1, -0.05), (-0.5, 1, -0.05)], dark)
    for k in range(5):
        y = 0.015 + k * 0.198
        lean = [0, 0.02, -0.012, 0.0, 0.015][k]
        a, b = (-0.5, 0.5) if k != 2 else (-0.5, 0.36)
        p.box(a, y, -0.045, b, y + 0.165, -0.008 + 0.008 * (k % 2), "planks", "end", shade=0.85 + 0.2 * r.random(), skip="b", tilt=lambda q, lean=lean: (q[0], min(1, max(0, q[1] + q[0] * lean)), q[2]))
    p.node("boarding")

    # A deck 1" x 1": boards laid along x with dark gaps between.
    p = Piece()
    for k in range(5):
        z = -0.5 + k * 0.2
        p.box(-0.5, 0, z + 0.008, 0.5, 0.05 - 0.008 * (k % 2), z + 0.192, "planks", "end", shade=0.82 + 0.25 * r.random(), skip="u")
    p.node("deck")

    # Duckboards 1.2" x 0.5": slats across two runners, trodden into the mud.
    p = Piece()
    for z in (-0.16, 0.13):
        p.box(-0.6, 0, z, 0.6, 0.03, z + 0.05, "beam", "end", shade=0.7)
    for k in range(9):
        if k == 6:
            continue
        x = -0.585 + k * 0.133
        lean = (r.random() - 0.5) * 0.1
        p.box(x, 0.03, -0.25, x + 0.098, 0.055, 0.25, "beam", "end", shade=0.85 + 0.3 * r.random(), along="z", skip="u", tilt=lambda q, lean=lean: (q[0] + q[2] * lean, q[1], q[2]))
    p.node("duckboard")

    # A ladder 0.46" wide and 1" high (it repeats up the side), and the crate.
    p = Piece()
    for x in (-0.23, 0.17):
        p.box(x, 0, -0.03, x + 0.06, 1, 0.03, "beam", "end", along="y", skip="tu")
    for k in range(5):
        p.box(-0.2, 0.08 + k * 0.2, -0.02, 0.2, 0.115 + k * 0.2, 0.022, "beam", "end", shade=1.05, skip="rl")
    p.node("ladder")
    p = Piece()
    whole = [(0, 0), (1, 0), (1, 1), (0, 1)]
    c = lambda x, y, z: (x * 0.24, y * 0.42, z * 0.2)
    for q in ([(-1, 0, 1), (1, 0, 1), (1, 1, 1), (-1, 1, 1)], [(1, 0, -1), (-1, 0, -1), (-1, 1, -1), (1, 1, -1)], [(1, 0, 1), (1, 0, -1), (1, 1, -1), (1, 1, 1)], [(-1, 0, -1), (-1, 0, 1), (-1, 1, 1), (-1, 1, -1)], [(-1, 1, 1), (1, 1, 1), (1, 1, -1), (-1, 1, -1)]):
        p.face([c(*v) for v in q], [atlas.uv("crate", *s) for s in whole], [0.7 if v[1] == 0 else 1.05 for v in q])
    for y in (0.0, 0.34):                              # battens standing proud
        p.box(-0.255, y, -0.215, 0.255, y + 0.07, 0.215, "beam", shade=0.9, skip="u")
    p.node("crate")


def tube(p, path, radii, tex, sides, shade=1.0, cap=True, turn=0.0, repeat=1.0, smooth=True):
    """A round limb along a path."""
    path = [np.array(q, float) for q in path]
    rings = []
    prev = None
    for i, q in enumerate(path):
        d = path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]
        d /= np.linalg.norm(d)
        if prev is None:
            prev = np.cross(d, (0.3, 0.2, 0.9))
        a = prev - d * (prev @ d)
        a /= np.linalg.norm(a)
        prev = a
        b = np.cross(d, a)
        rings.append([q + (a * math.cos(turn + 2 * math.pi * k / sides) + b * math.sin(turn + 2 * math.pi * k / sides)) * radii[i] for k in range(sides)])
    for i in range(len(rings) - 1):
        for k in range(sides):
            m = (k + 1) % sides
            v0, v1 = i / (len(rings) - 1), (i + 1) / (len(rings) - 1)
            if repeat > 1:
                v0, v1 = 0.05, 0.95
            s = shade if not callable(shade) else 1.0
            quad = [rings[i][k], rings[i][m], rings[i + 1][m], rings[i + 1][k]]
            sh = [shade(q) for q in quad] if callable(shade) else s
            p.face(quad, [atlas.uv(tex, k / sides, v0), atlas.uv(tex, (k + 1) / sides, v0), atlas.uv(tex, (k + 1) / sides, v1), atlas.uv(tex, k / sides, v1)], sh, smooth)
    if cap:
        p.face(rings[-1], [atlas.uv("end", 0.5 + 0.45 * math.cos(6.28 * k / sides), 0.5 + 0.45 * math.sin(6.28 * k / sides)) for k in range(sides)], 1.0 if not callable(shade) else 1.05)
    return rings


def barrel():
    p = Piece()
    n = 10
    ring = lambda y, q: [(math.cos(2 * math.pi * k / n) * q, y, -math.sin(2 * math.pi * k / n) * q) for k in range(n)]
    ys = [(0, 0.145), (0.16, 0.15), (0.17, 0.162), (0.19, 0.162), (0.2, 0.15), (0.33, 0.15), (0.34, 0.162), (0.36, 0.162), (0.37, 0.15), (0.52, 0.145)]
    for (y0, a), (y1, b) in zip(ys, ys[1:]):
        lo, hi = ring(y0, a), ring(y1, b)
        for k in range(n):
            m = (k + 1) % n
            q = [lo[k], lo[m], hi[m], hi[k]]
            p.face(q, [atlas.uv("barrel", s, t) for s, t in ((k / n, y0 / 0.52), ((k + 1) / n, y0 / 0.52), ((k + 1) / n, y1 / 0.52), (k / n, y1 / 0.52))], [0.65 if v[1] < 0.05 else 1.05 for v in q], True)
    lid, rim = ring(0.495, 0.13), ring(0.52, 0.145)
    for k in range(n):
        m = (k + 1) % n
        p.face([rim[k], rim[m], lid[m], lid[k]], [atlas.uv("iron", s, 0.5) for s in (0, 0.1, 0.1, 0)], 0.7)
    p.face(lid, [atlas.uv("iron", 0.5 + 0.4 * math.cos(6.28 * k / n), 0.5 + 0.4 * math.sin(6.28 * k / n)) for k in range(n)], 0.75)
    p.node("barrel")


def wire():
    """An inch of concertina wire along x (coils of 0.2" radius resting on the ground) with barbs, and the screw picket it hangs from."""
    p = Piece()
    r = random.Random(99)
    coils, steps, rad = 5, 9, 0.19
    pts = []
    for i in range(coils * steps + 1):
        t = i / steps * 2 * math.pi
        q = rad * (0.93 + 0.1 * math.sin(i * 1.7))
        pts.append((i / (coils * steps) - 0.5 + 0.05 * math.sin(t), rad + 0.012 + q * math.sin(t), q * math.cos(t)))
    tube(p, pts, [0.012] * len(pts), "iron", 3, 1.25, False, repeat=2, smooth=False)
    for i in range(2, len(pts) - 1, 3):                # barbs: two crossed slivers
        c = np.array(pts[i])
        for _ in range(2):
            d = np.array([r.gauss(0, 1) for _ in range(3)])
            d = d / np.linalg.norm(d) * 0.05
            e = np.cross(d, (0.3, 1, 0.2))
            e = e / np.linalg.norm(e) * 0.012
            a, b, m = c + d, c - d, [atlas.uv("iron", 0.2, 0.2), atlas.uv("iron", 0.3, 0.2), atlas.uv("iron", 0.3, 0.3)]
            for tri in ((a, c + e, c - e), (b, c - e, c + e)):
                p.face(tri, m, 1.3)
                p.face(tri[::-1], m, 1.3)
    p.node("wire")
    p = Piece()
    tube(p, [(0, 0, 0), (0.006, 0.2, 0), (-0.004, 0.42, 0.006)], [0.022, 0.02, 0.017], "iron", 5, 1.0)
    for y in (0.17, 0.36):                             # its eyes for the strands
        loop = [(0.02 + 0.03 * math.cos(a), y + 0.03 * math.sin(a), 0) for a in np.linspace(math.pi, -math.pi, 7)]
        tube(p, loop, [0.009] * 7, "iron", 3, 1.1, False, smooth=False)
    p.node("picket")


def tree(name, seed, height, lean):
    """A shelled tree: bark burnt black, the top torn off, a few limbs left, roots gripping the mud."""
    r = random.Random(seed)
    p = Piece()
    shade = lambda q: min(1.05, 0.62 + q[1] / height * 0.55)
    path, radii = [], []
    n = 7
    x = z = 0.0
    for i in range(n):
        t = i / (n - 1)
        path.append((x, t * height, z))
        radii.append(0.2 * (1 - t) ** 0.8 * (1.55 if i == 0 else 1) + 0.055)
        x += lean * height / n + (r.random() - 0.5) * 0.18
        z += (r.random() - 0.5) * 0.22
    top = tube(p, path, radii, "bark", 7, shade, False)
    crown_at = np.mean(top[-1], axis=0)
    for k in range(7):                                 # torn, pale splinters
        a, b = top[-1][k], top[-1][(k + 1) % 7]
        tip = (np.array(a) + np.array(b)) / 2 + (crown_at - (np.array(a) + np.array(b)) / 2) * 0.35 + np.array([0, 0.12 + 0.3 * r.random(), 0])
        for tri in ((a, b, tip), (b, a, tip)):
            p.face(tri, [atlas.uv("end", 0.1, 0.1), atlas.uv("end", 0.9, 0.1), atlas.uv("end", 0.5, 0.9)], 1.15)

    def limb(start, way, length, radius, depth):
        pts, rad, q, d = [np.array(start)], [radius], np.array(start), np.array(way, float)
        d /= np.linalg.norm(d)
        steps = 4 if depth else 3
        for i in range(steps):
            d = d + np.array([r.gauss(0, 0.24), 0.16 + r.gauss(0, 0.16), r.gauss(0, 0.24)])
            d /= np.linalg.norm(d)
            q = q + d * length / steps
            pts.append(q)
            rad.append(radius * (1 - (i + 1) / steps * 0.82))
        tube(p, pts, rad, "bark", 5 if depth else 3, shade, depth > 0)
        if depth:
            for i in range(1, steps + 1):
                if r.random() < 0.85:
                    side = np.array([r.gauss(0, 1), 0.35, r.gauss(0, 1)])
                    limb(pts[i], d + side * 0.8, length * (0.35 + 0.25 * r.random()), rad[i] * 0.7 + 0.006, depth - 1)
    a = r.random() * 6
    for i in range(5):
        t = 0.42 + 0.115 * i
        k = min(n - 1, int(t * (n - 1)))
        a += 2.1 + r.random() * 0.8
        limb(np.array(path[k]), (math.cos(a), 0.45 + 0.3 * r.random(), math.sin(a)), height * (0.34 - 0.13 * t) * (0.8 + 0.5 * r.random()), radii[k] * 0.55, 1)
    for k in range(5):                                 # roots
        a = k * 1.26 + r.random() * 0.5
        d = np.array([math.cos(a), 0, math.sin(a)])
        tube(p, [d * 0.12 + (0, 0.3, 0), d * 0.32 + (0, 0.1, 0), d * (0.5 + 0.2 * r.random()) + (0, -0.02, 0)], [0.09, 0.07, 0.02], "bark", 4, shade, False)
    p.node(name)


for name in PANELS:
    panel(name)
for name in CROWNS:
    crown(name)
pier("pier", 2.0, False)
pier("pier_broken", 1.0, True)
# A course of stone 1" long: the footing of a wall and the band between two storeys.
footing = Piece()
footing.face([(-0.5, 0, 0.14), (0.5, 0, 0.14), (0.5, 0.13, 0.12), (-0.5, 0.13, 0.12)], [atlas.uv("stone", *q) for q in ((0, 0.1), (0.5, 0.1), (0.5, 0.6), (0, 0.6))], [0.6, 0.6, 1, 1])
footing.face([(-0.5, 0.13, 0.12), (0.5, 0.13, 0.12), (0.5, 0.17, 0.0), (-0.5, 0.17, 0.0)], [atlas.uv("stone", *q) for q in ((0.5, 0.6), (1, 0.6), (1, 1), (0.5, 1))], 1.05)
footing.node("footing")
band = Piece()
band.box(-0.5, -0.045, -0.04, 0.5, 0.045, 0.045, "stone", skip="rlb")
band.node("band")
rubble()
heaps()
rough_patch("rough_0", 1)
rough_patch("rough_1", 2)
bag("bag_0", 1, True)
bag("bag_1", 2, False)
timber()
barrel()
wire()
tree("tree_0", 5, 5.2, 0.05)
tree("tree_1", 21, 4.0, -0.12)
tree("tree_2", 33, 2.6, 0.2)


# ---------------------------------------------------------------- the war's other buildings and leavings: shapes


def turned(at=(0, 0, 0), yaw=0.0, pitch=0.0, roll=0.0, scale=1.0):
    """A move for Piece.box(tilt=...) and Piece.add: scaled, rolled about z, pitched about x, turned about y, then put down."""
    cy, sy, cp, sp, cr, sr = math.cos(yaw), math.sin(yaw), math.cos(pitch), math.sin(pitch), math.cos(roll), math.sin(roll)

    def move(q):
        x, y, z = q[0] * scale, q[1] * scale, q[2] * scale
        x, y = x * cr - y * sr, x * sr + y * cr
        y, z = y * cp - z * sp, y * sp + z * cp
        x, z = x * cy + z * sy, -x * sy + z * cy
        return (x + at[0], y + at[1], z + at[2])
    return move


def quad(p, a, b, c, d, tex, shade=1.0, s=(0, 1), t=(0, 1)):
    p.face([a, b, c, d], [atlas.uv(tex, *q) for q in ((s[0], t[0]), (s[1], t[0]), (s[1], t[1]), (s[0], t[1]))], shade)


def lathe(p, profile, tex, sides, shade=1.0, squash=1.0, move=None, smooth=True, wrap=1.0):
    """Rings of (height, radius) round the y axis."""
    move = move or (lambda q: q)
    rings = [[move((math.cos(2 * math.pi * k / sides) * r, y, -math.sin(2 * math.pi * k / sides) * r * squash)) for k in range(sides)] for y, r in profile]
    lo, hi = profile[0][0], profile[-1][0]
    span = max(1e-6, max(q[0] for q in profile) - min(q[0] for q in profile))
    base = min(q[0] for q in profile)
    for i in range(len(profile) - 1):
        v0, v1 = (profile[i][0] - base) / span, (profile[i + 1][0] - base) / span
        if v0 == v1:
            v0, v1 = i / len(profile), (i + 1) / len(profile)
        for k in range(sides):
            m = (k + 1) % sides
            sh = shade((profile[i][0], profile[i + 1][0])) if callable(shade) else shade
            f = [rings[i][k], rings[i][m], rings[i + 1][m], rings[i + 1][k]]
            uv = [atlas.uv(tex, *q) for q in ((k / sides * wrap % 1, v0), ((k + 1) / sides * wrap % 1.0001, v0), ((k + 1) / sides * wrap % 1.0001, v1), (k / sides * wrap % 1, v1))]
            if len({tuple(round(c, 5) for c in q) for q in f}) == 4:
                p.face(f, uv, sh, smooth)
            elif profile[i + 1][1] < 1e-4:
                p.face(f[:3], uv[:3], sh, smooth)
            elif profile[i][1] < 1e-4:
                p.face([f[0], f[2], f[3]], [uv[0], uv[2], uv[3]], sh, smooth)


def robed(p, height, tex="marble", move=None, wings=False, head=True, halo=False):
    """A weathered statue of a hooded, robed figure with its hands joined. No face: the weather has had it."""
    move = move or (lambda q: q)
    h = height
    prof = [(0, 0.24), (0.06, 0.25), (0.2, 0.2), (0.42, 0.165), (0.62, 0.185), (0.76, 0.2), (0.82, 0.13)]
    folds = lambda y, k: 1 + (0.09 if k % 2 else -0.05) * (1 - y)
    n = 10
    ring = lambda y, r: [move((math.cos(2 * math.pi * k / n) * r * folds(y, k) * h, y * h, -math.sin(2 * math.pi * k / n) * r * 0.78 * folds(y, k) * h)) for k in range(n)]
    rings = [ring(*q) for q in prof]
    for i in range(len(prof) - 1):
        for k in range(n):
            m = (k + 1) % n
            quad(p, rings[i][k], rings[i][m], rings[i + 1][m], rings[i + 1][k], tex, 0.72 if k % 2 else 1.0, (k / n, (k + 1) / n), (prof[i][0], prof[i + 1][0]))
    p.face(rings[-1], [atlas.uv(tex, 0.5 + 0.3 * math.cos(k), 0.5 + 0.3 * math.sin(k)) for k in range(n)], 0.9)
    if head:
        hood = [(0.80, 0.075), (0.86, 0.105), (0.93, 0.095), (1.0, 0.03)]
        lathe(p, [(y * h, r * h) for y, r in hood], tex, 7, 1.0, 1.05, move)
        # The shadow in the hood, and the joined hands.
        quad(p, *[move((x * h, y * h, 0.1 * h)) for x, y in ((-0.05, 0.84), (0.05, 0.84), (0.04, 0.94), (-0.04, 0.94))], "dark")
    p.box(-0.045 * h, 0.52 * h, 0.12 * h, 0.045 * h, 0.7 * h, 0.2 * h, tex, shade=1.05, tilt=move)
    for s in (-1, 1):
        p.box(-0.12 * h, -0.035 * h, -0.035 * h, 0.1 * h, 0.04 * h, 0.035 * h, tex, shade=0.9, tilt=lambda q, s=s: move(turned((s * 0.12 * h, 0.6 * h, 0.1 * h), yaw=s * 0.9, roll=-0.3)((q[0] * s, q[1], q[2]))))
    if halo:
        c, r0, r1 = 0.92 * h, 0.13 * h, 0.17 * h
        for k in range(12):
            a, b = 2 * math.pi * k / 12, 2 * math.pi * (k + 1) / 12
            pts = lambda z: [move((math.cos(t) * r, c + math.sin(t) * r, z)) for t, r in ((a, r0), (a, r1), (b, r1), (b, r0))]
            quad(p, *pts(-0.05 * h), "brass", 1.1)
            quad(p, *pts(-0.055 * h)[::-1], "brass", 0.6)
    if wings:
        for s in (-1, 1):
            tips = [(0.06, 0.55), (0.12, 0.8), (0.3, 1.02), (0.4, 0.86), (0.38, 0.6), (0.3, 0.4), (0.2, 0.3), (0.1, 0.38)]
            for z0, sh in ((-0.13, 1.0), (-0.16, 0.6)):
                pts = [move((s * x * h, y * h, (z0 - x * 0.16) * h)) for x, y in tips]
                order = pts if (s > 0) == (z0 < -0.14) else pts[::-1]
                p.face(order, [atlas.uv(tex, 0.2 + x, y - 0.3) for x, y in (tips if order is pts else tips[::-1])], sh)
            for k in range(3):                        # feathers in relief
                x = 0.16 + k * 0.075
                p.box(-0.02 * h, 0, -0.01 * h, 0.03 * h, (0.42 - k * 0.05) * h, 0.012 * h, tex, shade=0.85, tilt=lambda q, x=x, s=s, k=k: move((s * (x * h + q[0]), (0.42 + k * 0.03) * h + q[1], (-0.12 - x * 0.16) * h + q[2])))


# ---- wall panels in other materials (1.5" wide, 2" high; crowns up to 1")

def shaped_panel(name, tex, is_open, extra=None, far=None, height=STOREY, inside="inside"):
    """A panel with cells left out, the same painting set back in the opening, and whatever stands proud of it."""
    rows = round(height / CELL)
    p = Piece()
    solid = [[not is_open(c, r) for c in range(COLS)] for r in range(rows)]
    shell(p, tex, solid, height, lambda c, r: False)
    if any(not v for row in solid for v in row):
        z = -THICK * 0.72
        cells = [(c, r) for r in range(rows) for c in range(COLS) if is_open(c, r)]
        c0, c1, r0, r1 = min(c for c, _ in cells), max(c for c, _ in cells) + 1, min(r for _, r in cells), max(r for _, r in cells) + 1
        a, b, lo, hi = c0 * CELL - W / 2, c1 * CELL - W / 2, r0 * CELL, r1 * CELL
        s, t = (c0 / COLS, c1 / COLS), (r0 * CELL / height, r1 * CELL / height)
        quad(p, (a, lo, z), (b, lo, z), (b, hi, z), (a, hi, z), tex, 1.0, s, t)
        quad(p, (b, lo, z - 0.01), (a, lo, z - 0.01), (a, hi, z - 0.01), (b, hi, z - 0.01), "dark")
    if extra:
        extra(p)
    p.node(name)
    if far:
        f = Piece()
        quad(f, (-W / 2, 0, 0), (W / 2, 0, 0), (W / 2, height, 0), (-W / 2, height, 0), tex)
        quad(f, (W / 2, 0, 0), (-W / 2, 0, 0), (-W / 2, height, 0), (W / 2, height, 0), "inside", 0.6)
        f.node(far)


def lancet_extra(p):
    """The pointed arch in cut stone, its sill, and what is left of the mullion."""
    half, spring, top = 0.27, 1.1, 1.66
    for s in (-1, 1):
        p.box(s * 0.31 - 0.045, 0.46, -0.05, s * 0.31 + 0.045, spring, 0.05, "marble", shade=0.95, along="y")
        last = (half + 0.04, spring)
        for k in range(1, 4):
            t = k / 3
            q = ((half + 0.04) * (1 - t ** 1.7), spring + (top - spring) * t)
            mid, d = ((last[0] + q[0]) / 2, (last[1] + q[1]) / 2), math.atan2(q[1] - last[1], (q[0] - last[0]) * s)
            n = math.hypot(q[0] - last[0], q[1] - last[1]) / 2 + 0.02
            p.box(-n, -0.045, -0.05, n, 0.045, 0.05, "marble", shade=0.9 + 0.05 * k, tilt=turned((s * mid[0], mid[1], 0), roll=d))
            last = q
    p.box(-0.4, 0.42, -0.06, 0.4, 0.5, 0.075, "marble")
    p.box(-0.022, 0.5, -0.09, 0.022, 1.45, -0.04, "marble", along="y", shade=0.85)


def niche_extra(p):
    p.box(-0.33, 0.24, -0.06, 0.33, 0.33, 0.1, "marble")
    for s in (-1, 1):
        p.box(s * 0.3 - 0.04, 0.33, -0.05, s * 0.3 + 0.04, 1.35, 0.04, "marble", along="y", shade=0.95)
        p.box(-0.22, -0.045, -0.05, 0.22, 0.045, 0.07, "marble", tilt=turned((s * 0.17, 1.47, 0), roll=-s * 0.75))
    robed(p, 0.95, "marble", turned((0, 0.33, -0.02), scale=1.0), halo=False)


def frame_extra(window):
    def make(p):
        beam = lambda x0, y0, x1, y1: p.box(x0, y0, -0.02, x1, y1, 0.035, "beam", "end", along="y" if y1 - y0 > x1 - x0 else "x", shade=0.8)
        for x in (-0.75, -0.26 if window else -0.06, 0.63) + ((0.19,) if window else ()):
            beam(x, 0.0, x + 0.11, 2.0)
        for y in (0.0, 0.93, 1.88):
            beam(-0.75, y, 0.75, y + 0.11)
        for a, b, way in ((-0.72, 0.1, 1),) if window else ((-0.62, 0.1, 1), (0.55, 1.05, -1)):
            n = 0.42
            p.box(-n, -0.04, -0.02, n, 0.04, 0.025, "beam", "end", shade=0.72, tilt=turned((a + way * 0.26, b + 0.42, 0), roll=way * 1.05))
    return make


def slit_extra(p):
    p.box(-0.7, 1.24, -0.04, 0.7, 1.36, 0.14, "slab")        # the brow over the slit
    p.box(-0.68, 0.9, -0.04, 0.68, 0.98, 0.07, "slab", shade=0.9)
    p.box(-0.03, 0.98, -0.1, 0.03, 1.25, -0.05, "iron", along="y")


def rods(p, seed, xs, base, tall):
    r = random.Random(seed)
    for x in xs:
        bend, up = (r.random() - 0.5) * 0.3, tall * (0.5 + 0.5 * r.random())
        tube(p, [(x, base - 0.05, -0.08), (x + bend * 0.3, base + up * 0.6, -0.08), (x + bend, base + up, -0.08 + bend * 0.4)], [0.014] * 3, "iron", 3, 1.1, False)


def bones_extra(p):
    skull = skull_faces()
    r = random.Random(5)
    for y in (0.62, 1.36):
        p.box(-0.75, y - 0.05, -0.02, 0.75, y, 0.12, "stone")
        for k in range(6):
            p.add(skull, turned((-0.62 + k * 0.25, y, 0.03), yaw=(r.random() - 0.5) * 0.7, scale=0.95 + 0.15 * r.random()))


def skull_faces():
    """A skull 0.2" across, looking along z."""
    p = Piece()
    face = lambda pts, uv, sh: p.face(pts, [atlas.uv("skull", *q) for q in uv], sh)
    w, d = 0.1, 0.13
    jaw, brow, top = 0.0, 0.12, 0.2
    A = [(-0.055, jaw, 0.09), (0.055, jaw, 0.09), (w * 0.95, brow, 0.095), (-w * 0.95, brow, 0.095), (-0.06, top, 0.055), (0.06, top, 0.055)]
    B = [(-0.05, jaw + 0.04, -0.06), (0.05, jaw + 0.04, -0.06), (w, brow, -d * 0.8), (-w, brow, -d * 0.8), (-0.055, top, -0.06), (0.055, top, -0.06)]
    face([A[0], A[1], A[2], A[3]], ((0.2, 0), (0.8, 0), (0.98, 0.62), (0.02, 0.62)), 1.0)
    face([A[3], A[2], A[5], A[4]], ((0.02, 0.62), (0.98, 0.62), (0.75, 0.97), (0.25, 0.97)), 1.1)
    plain = ((0.4, 0.8), (0.6, 0.8), (0.6, 0.95), (0.4, 0.95))
    for q, sh in (((A[4], A[5], B[5], B[4]), 1.15), ((A[1], B[1], B[2], A[2]), 0.75), ((B[0], A[0], A[3], B[3]), 0.8), ((A[2], B[2], B[5], A[5]), 0.95), ((B[3], A[3], A[4], B[4]), 0.95), ((B[1], B[0], B[3], B[2]), 0.6), ((B[2], B[3], B[4], B[5]), 0.8)):
        face(list(q), plain, sh)
    return p


def tin_extra(tall):
    def make(p):
        r = random.Random(round(tall * 10))
        for k, x in enumerate((-0.45, 0.02, 0.48)):
            lean, top = (r.random() - 0.5) * 0.07, tall * (0.8 + 0.2 * r.random()) if tall < 1.5 else tall
            p.box(-0.27, 0, -0.012, 0.27, top, 0.012, "storey_tin", shade=0.85 + 0.2 * r.random(), along="z", tilt=turned((x, 0, 0.015 + 0.02 * (k % 2)), roll=lean))
        for x in (-0.68, 0.0, 0.62):
            p.box(x, 0, -0.12, x + 0.09, tall * (0.75 + 0.25 * r.random()) if tall < 1.5 else tall, -0.03, "beam", "end", along="y", shade=0.8)
        if tall > 1.5:
            for y in (0.5, 1.5):
                p.box(-0.75, y, 0.03, 0.75, y + 0.09, 0.07, "beam", "end", shade=0.9)
    return make


def stakes(name, tall, pointed):
    """A palisade: split trunks side by side."""
    p = Piece()
    r = random.Random(name)
    for k in range(7):
        x, q = -0.75 + (k + 0.5) * W / 7, W / 7 * 0.56
        up = tall * (0.62 + 0.38 * r.random()) if pointed else tall
        s = (k / 7, (k + 1) / 7)
        ring = [(x + math.cos(a) * q, -0.06 + math.sin(a) * q * 0.9) for a in (0.4, 1.57, 2.74, 4.2, 5.2)]
        for i in range(5):
            (x0, z0), (x1, z1) = ring[(i + 1) % 5], ring[i]
            body = up - (0.22 if pointed else 0)
            quad(p, (x0, 0, z0), (x1, 0, z1), (x1, body, z1), (x0, body, z0), "storey_stakes", 0.95 if i < 2 else 0.6, s, (0, min(1, body / 2)))
            if pointed:
                p.face([(x0, body, z0), (x1, body, z1), (x, up, -0.06)], [atlas.uv("end", *u) for u in ((0.1, 0.1), (0.9, 0.1), (0.5, 0.9))], 1.0 if i < 2 else 0.7)
    for y in ((0.55, 1.5) if not pointed else (0.12,)):
        p.box(-0.75, y, 0.05, 0.75, y + 0.09, 0.11, "beam", "end", shade=0.85)
    p.node(name)
    if not pointed:
        f = Piece()
        quad(f, (-W / 2, 0, 0), (W / 2, 0, 0), (W / 2, STOREY, 0), (-W / 2, STOREY, 0), "storey_stakes")
        quad(f, (W / 2, 0, 0), (-W / 2, 0, 0), (-W / 2, STOREY, 0), (W / 2, STOREY, 0), "storey_stakes", 0.6)
        f.node("far_stakes")


def shaped_crown(name, tex, heights, extra=None):
    p = Piece()
    shell(p, tex, [[r < heights[c] for c in range(COLS)] for r in range(round(CROWN / CELL))], CROWN, lambda c, r: True)
    if extra:
        extra(p)
    p.node(name)


def bare_frame(name, seed, tall):
    """The top of a framed house with its daub gone: studs and a burnt plate."""
    p = Piece()
    r = random.Random(seed)
    p.box(-0.75, 0, -0.1, 0.75, 0.1, 0.03, "beam", "end", shade=0.75)
    for x in (-0.75, -0.3, 0.12, 0.62):
        up = tall * (0.35 + 0.65 * r.random())
        p.box(x, 0.1, -0.09, x + 0.11, up, 0.02, "beam", "end", along="y", shade=0.7, tilt=lambda q, l=(r.random() - 0.5) * 0.12: (q[0] + q[1] * l, q[1], q[2]))
    p.box(-0.45, -0.04, -0.03, 0.45, 0.04, 0.03, "beam", "end", shade=0.7, tilt=turned((-0.2, tall * 0.42, -0.03), roll=0.55))
    p.node(name)


def other_walls():
    arch = lambda c, r: 4 <= c < 8 and 4 <= r < 12 or c in (5, 6) and r == 12
    shaped_panel("ashlar_blank", "storey_ashlar", lambda c, r: False, None, "far_ashlar")
    shaped_panel("ashlar_window", "storey_lancet", arch, lancet_extra, "far_lancet")
    shaped_panel("ashlar_niche", "storey_niche", lambda c, r: 4 <= c < 8 and 3 <= r < 11 or c in (5, 6) and r == 11, niche_extra)
    shaped_crown("ashlar_crown_0", "crown_stone", [6, 8, 7, 5, 4, 4, 2, 3, 5, 4, 2, 1])
    shaped_crown("ashlar_crown_1", "crown_stone", [2, 1, 2, 3, 3, 1, 2, 1, 1, 3, 2, 2])
    shaped_crown("ashlar_crown_2", "crown_stone", [8, 8, 6, 1, 1, 1, 1, 1, 1, 6, 8, 7], lambda p: [p.box(-0.2, -0.05, -0.05, 0.2, 0.05, 0.05, "marble", tilt=turned((s * 0.34, 0.62, -0.02), roll=-s * 0.95)) for s in (-1, 1)])
    shaped_crown("ashlar_gable", "crown_stone", [1, 2, 4, 5, 7, 8, 8, 7, 5, 4, 2, 1])
    shaped_panel("frame_blank", "storey_frame", lambda c, r: False, frame_extra(False), "far_frame")
    shaped_panel("frame_window", "storey_framed_window", lambda c, r: False, frame_extra(True), "far_framed")
    bare_frame("frame_crown_0", 3, 1.0)
    bare_frame("frame_crown_1", 8, 0.7)
    shaped_panel("concrete_blank", "storey_concrete", lambda c, r: False, None, "far_concrete")
    shaped_panel("concrete_slit", "storey_slit", lambda c, r: 1 <= c < 11 and 8 <= r < 10, slit_extra)
    shaped_crown("concrete_crown_0", "crown_concrete", [8, 7, 7, 6, 4, 3, 3, 4, 6, 6, 5, 3], lambda p: rods(p, 1, (-0.18, 0.0, 0.55), 0.4, 0.4))
    shaped_crown("concrete_crown_1", "crown_concrete", [2, 3, 3, 4, 6, 7, 5, 3, 2, 2, 1, 1], lambda p: rods(p, 2, (-0.5, 0.35, 0.6), 0.2, 0.5))
    shaped_panel("bones_blank", "storey_bones", lambda c, r: False, bones_extra, "far_bones")
    shaped_crown("bones_crown_0", "storey_bones", [5, 6, 7, 7, 6, 8, 7, 5, 4, 4, 3, 4])
    shaped_crown("bones_crown_1", "storey_bones", [2, 3, 2, 2, 4, 3, 1, 2, 3, 4, 4, 3])
    p = Piece()
    tin_extra(STOREY)(p)
    p.node("tin_blank")
    for i, tall in enumerate((1.0, 0.6)):
        p = Piece()
        tin_extra(tall)(p)
        p.node(f"tin_crown_{i}")
    stakes("stakes_blank", STOREY, False)
    stakes("stakes_crown_0", 1.0, True)
    stakes("stakes_crown_1", 0.75, True)
    # A stepped buttress 3" high, its back at z = 0.
    p = Piece()
    for y0, y1, d, w in ((0, 1.05, 0.3, 0.19), (1.05, 1.95, 0.2, 0.16), (1.95, 2.6, 0.11, 0.13)):
        n = max(2, round((y1 - y0) / 0.26))
        for k in range(n):
            a = y0 + (y1 - y0) * k / n
            p.box(-w - 0.008 * (k % 2), a + 0.004, 0, w + 0.008 * ((k + 1) % 2), a + (y1 - y0) / n - 0.004, d, "stone", shade=0.85 + 0.07 * (k % 3), skip="bu")
        p.face([(-w - 0.02, y1, d + 0.03), (w + 0.02, y1, d + 0.03), (w + 0.02, y1 + 0.13, 0), (-w - 0.02, y1 + 0.13, 0)], [atlas.uv("marble", *q) for q in ((0, 0), (1, 0), (1, 1), (0, 1))], 1.1)
    p.node("buttress")


# ---- faces and tops: 1" square coverings for anything solid (a gun platform, a tower, a wagon, the sides of a bed)

def coverings():
    r = random.Random(71)
    for name, tex in (("ashlar", "crown_stone"), ("concrete", "slab"), ("brick", "brickface"), ("tin", "storey_tin"), ("wattle", "wattle"), ("plate", "plate"), ("earth", "earth"), ("bones", "storey_bones")):
        p = Piece()
        t = (0, 1) if name not in ("tin", "bones") else (0.3, 0.8)
        s = (0, 1) if name in ("concrete", "brick", "wattle", "plate", "earth") else (0, 0.667)
        quad(p, (-0.5, 0, -0.03), (0.5, 0, -0.03), (0.5, 1, -0.03), (-0.5, 1, -0.03), tex, [0.72, 0.72, 1, 1], s, t)
        if name == "ashlar":                            # a few blocks stand proud
            for _ in range(3):
                x, y = -0.5 + r.random() * 0.6, round(r.random() * 3) * 0.25
                p.box(x, y + 0.01, -0.03, x + 0.36, min(1, y + 0.24), 0.0, "stone", skip="b", shade=0.95)
        elif name == "wattle":
            for x in (-0.36, 0.02, 0.38):
                p.box(x, 0, -0.03, x + 0.07, 1, 0.0, "beam", "end", along="y", skip="b", shade=0.85)
        elif name == "plate":
            for x in (-0.5, -0.03):
                p.box(x, 0, -0.03, x + 0.06, 1, -0.006, "iron", along="y", skip="b", shade=1.1)
            p.box(-0.5, 0.92, -0.03, 0.5, 1, 0.0, "iron", skip="b", shade=1.1)
        elif name == "concrete":
            p.box(-0.5, 0.86, -0.03, 0.5, 1, 0.0, "slab", skip="b")
        elif name == "earth":
            for _ in range(3):
                stone_faces(p, [[(a * 0.16 + x, b * 0.12 + y, c * 0.05 - 0.03) for a, b, c in f] for x, y in ((r.random() - 0.5, 0.2 + r.random() * 0.6),) for f in lump(0.5, r.randint(1, 99), (1, 0.8, 0.9), 0.3, 1, 0.3)], "rock", 0, 0.9)
        p.node(f"face_{name}")
    for name, tex, bump in (("flags", "flags", 0.0), ("cobbles", "cobbles", 0.0), ("slab", "slab", 0.0), ("mosaic", "mosaic", 0.0), ("plate", "plate", 0.0), ("earth", "earth", 0.03), ("turf", "turf", 0.035), ("churned", "churned", 0.05), ("snow", "snow", 0.0), ("ash", "ash", 0.0), ("soot", "soot", 0.0)):
        p = Piece()
        n = 5 if bump else 1
        jag = {(i, j): 0 if i in (0, n) or j in (0, n) else (r.random() - 0.5) * bump for i in range(n + 1) for j in range(n + 1)}
        for i in range(n):
            for j in range(n):
                q = [(i, j + 1), (i + 1, j + 1), (i + 1, j), (i, j)]
                p.face([(a / n - 0.5, jag[(a, b)], b / n - 0.5) for a, b in q], [atlas.uv(tex, a / n, 1 - b / n) for a, b in q], [1 + jag[(a, b)] * 6 for a, b in q])
        if name == "flags":                             # two stones heaved up by the frost
            for x, z, a in ((-0.2, 0.18, 0.05), (0.26, -0.22, -0.04)):
                p.box(-0.17, -0.02, -0.15, 0.17, 0.03, 0.15, "marble", shade=0.8, skip="u", tilt=turned((x, 0, z), yaw=a * 5, roll=a))
        p.node(f"top_{name}")


# ---- parapets: 1" long along x, 1" high (scaled to the piece), about 0.3" deep, both sides good

def jagged(name, tex, heights, depth, raw="raw", seed=1):
    p = Piece()
    r = random.Random(seed)
    n = len(heights) - 1
    xs = [i / n - 0.5 for i in range(n + 1)]
    for i in range(n):
        x0, x1, a, b = xs[i], xs[i + 1], heights[i], heights[i + 1]
        for z, flip, sh in ((depth / 2, False, 1.0), (-depth / 2, True, 0.8)):
            pts, uv = [(x0, 0, z), (x1, 0, z), (x1, b, z), (x0, a, z)], [(i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, b), (i / n, a)]
            p.face(pts[::-1] if flip else pts, [atlas.uv(tex, *q) for q in (uv[::-1] if flip else uv)], [0.7 * sh, 0.7 * sh, sh, sh] if not flip else [sh, sh, 0.7 * sh, 0.7 * sh])
        p.face([(x0, a, depth / 2), (x1, b, depth / 2), (x1, b, -depth / 2), (x0, a, -depth / 2)], [atlas.uv(raw, *q) for q in ((i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, 0.4), (i / n, 0.4))], 1.05)
    for x, h, s in ((-0.5, heights[0], -1), (0.5, heights[-1], 1)):
        q = [(x, 0, -s * depth / 2), (x, 0, s * depth / 2), (x, h, s * depth / 2), (x, h, -s * depth / 2)]
        p.face(q if s < 0 else q, [atlas.uv(raw, *u) for u in ((0, 0), (0.4, 0), (0.4, h), (0, h))], 0.7)
    for _ in range(3):                                 # loose ones along the top
        i = r.randrange(n)
        p.box(-0.07, 0, -0.05, 0.07, 0.09, 0.05, "raw" if raw == "raw" else "rock", shade=1.0, skip="u", tilt=turned(((xs[i] + xs[i + 1]) / 2, min(0.9, (heights[i] + heights[i + 1]) / 2 - 0.02), (r.random() - 0.5) * 0.1), yaw=r.random() * 3, roll=(r.random() - 0.5) * 0.6))
    p.node(name)


def parapets():
    r = random.Random(91)
    jagged("edge_brick_0", "brickface", [0.9, 1, 0.95, 0.7, 0.72, 0.5, 0.55, 0.85, 0.9], 0.24)
    jagged("edge_brick_1", "brickface", [0.9, 0.6, 0.55, 0.3, 0.35, 0.3, 0.6, 0.95, 0.9], 0.24)
    jagged("edge_ashlar_0", "crown_stone", [0.92, 0.95, 1, 0.98, 0.75, 0.74, 0.9, 0.95, 0.92], 0.28, "rock")
    jagged("edge_ashlar_1", "crown_stone", [0.92, 0.7, 0.68, 0.4, 0.38, 0.45, 0.8, 0.95, 0.92], 0.28, "rock")
    jagged("edge_concrete", "slab", [0.95, 0.98, 0.98, 0.8, 0.6, 0.62, 0.8, 0.95, 0.95], 0.3, "rock")
    # Dry stone: rough blocks laid up by hand.
    for i in range(2):
        p = Piece()
        for row in range(3):
            n = 4 if row < 2 else 3
            for k in range(n):
                if row == 2 and r.random() < 0.25:
                    continue
                x, y = -0.5 + (k + 0.5) / n + (0.06 if row % 2 else -0.02), (row + 0.5) / 3
                faces = lump(0.5, 700 + i * 20 + row * 5 + k, (1.12 / n, 0.38, 0.3), 0.18, 1, 0.45)
                stone_faces(p, [[(max(-0.5, min(0.5, q[0] + x)), min(1, max(0, q[1] + y)), q[2]) for q in f] for f in faces], "rock", 0, 0.9, 0.95 + 0.1 * (k % 2))
        p.node(f"edge_rocks_{i}")
    # Logs between stakes.
    p = Piece()
    for k in range(3):
        q = 0.17
        tube(p, [(-0.5, (k + 0.5) / 3, 0.01 * (k % 2)), (0.5, (k + 0.5) / 3, -0.01)], [q, q * 0.94], "bark", 7, 1.2, True)
        ring = [(-0.5, (k + 0.5) / 3 + math.sin(a) * q, -math.cos(a) * q) for a in np.linspace(0, 2 * math.pi, 7, endpoint=False)]
        p.face(ring, [atlas.uv("end", 0.5 + 0.45 * math.cos(a), 0.5 + 0.45 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 7, endpoint=False)], 1.0)
    for x in (-0.3, 0.33):
        p.box(x, 0, 0.12, x + 0.07, 0.98, 0.18, "beam", "end", along="y")
    p.node("edge_logs")
    # Two gabions: willow baskets of earth.
    p = Piece()
    for k, x in enumerate((-0.25, 0.25)):
        lathe(p, [(0, 0.225), (0.5, 0.245), (0.94, 0.235)], "wattle", 9, 1.0, 0.75, turned((x, 0, 0)), wrap=2)
        top = [(x + math.cos(a) * 0.235, 0.94, -math.sin(a) * 0.176) for a in np.linspace(0, 2 * math.pi, 9, endpoint=False)]
        for a, b in zip(top, top[1:] + top[:1]):
            p.face([a, b, (x, 1.0 - 0.06 * k, 0)], [atlas.uv("earth", 0.5 + q[0] * 0.8, 0.5 + q[2] * 0.8) for q in (a, b, (x, 0, 0))], [0.75, 0.75, 1.1])
    p.node("edge_gabions")
    # Boards and doors nailed to posts.
    p = Piece()
    for k in range(4):
        y, lean = 0.02 + k * 0.235, (r.random() - 0.5) * 0.05
        p.box(-0.5 + 0.05 * (k == 2), y, 0.03, 0.5 - 0.08 * (k == 1), y + 0.2, 0.065, "planks", "end", shade=0.8 + 0.3 * r.random(), tilt=lambda q, l=lean: (q[0], min(1, max(0, q[1] + q[0] * l)), q[2]))
    for x in (-0.44, 0.02, 0.38):
        p.box(x, 0, -0.07, x + 0.09, 0.97, 0.03, "beam", "end", along="y", shade=0.9)
    p.node("edge_boards")
    p = Piece()
    for x, lean in ((-0.26, 0.05), (0.24, -0.04)):
        p.box(-0.27, 0, -0.012, 0.27, 0.94, 0.012, "storey_tin", along="z", tilt=turned((x, 0, 0.03), roll=lean))
    for x in (-0.42, 0.36):
        p.box(x, 0, -0.08, x + 0.08, 0.98, 0.0, "beam", "end", along="y")
    p.node("edge_tin")
    # Graveyard railings on a stone kerb, a bar or two bent.
    p = Piece()
    p.box(-0.5, 0, -0.09, 0.5, 0.18, 0.09, "stone")
    for k in range(6):
        x, lean = -0.44 + k * 0.175, 0.0 if k != 3 else 0.22
        p.box(x, 0.18, -0.016, x + 0.032, 0.9, 0.016, "iron", along="y", skip="tu", tilt=lambda q, l=lean: (q[0] + (q[1] - 0.18) * l, q[1], q[2]))
        t = (x + 0.016 + 0.72 * lean, 1.0, 0)
        b = [(x - 0.014 + 0.72 * lean, 0.88, 0.02), (x + 0.046 + 0.72 * lean, 0.88, 0.02), (x + 0.046 + 0.72 * lean, 0.88, -0.02), (x - 0.014 + 0.72 * lean, 0.88, -0.02)]
        for m in range(4):
            p.face([b[m], b[(m + 1) % 4], t], [atlas.uv("iron", *q) for q in ((0.2, 0.2), (0.4, 0.2), (0.3, 0.4))], 1.1)
    for y in (0.3, 0.76):
        p.box(-0.5, y, -0.022, 0.5, y + 0.045, 0.022, "iron", skip="rl", shade=1.1)
    p.node("edge_rails")
    # Banked earth: from the parapet's inner side down to the floor. z runs inward from 0 to 1.
    p = Piece()
    n = 5
    rows = [(0.0, 1.0), (0.22, 0.8), (0.6, 0.3), (1.0, 0.0)]
    jag = {(i, k): (r.random() - 0.5) * 0.14 for i in range(n + 1) for k in range(4)}
    pt = lambda i, k: (i / n - 0.5, max(0, min(1, rows[k][1] + (jag[(i, k)] if 0 < k < 3 and 0 < i < n else 0))), rows[k][0])
    for i in range(n):
        for k in range(3):
            q = [pt(i, k + 1), pt(i + 1, k + 1), pt(i + 1, k), pt(i, k)]
            p.face(q, [atlas.uv("earth", v[0] + 0.5, v[2]) for v in q], [0.65 + 0.4 * v[1] for v in q])
    p.node("bank")


# ---- what lies about

def graves():
    for i, prof in enumerate(([(-0.17, 0), (0.17, 0), (0.17, 0.4), (0.12, 0.5), (0, 0.55), (-0.12, 0.5), (-0.17, 0.4)], [(-0.17, 0), (0.17, 0), (0.17, 0.24), (0.06, 0.3), (-0.02, 0.24), (-0.17, 0.36)])):
        p = Piece()
        for z, flip in ((0.045, False), (-0.045, True)):
            pts = [(x, y, z) for x, y in prof]
            uv = [atlas.uv("grave", x / 0.36 + 0.5, y / 0.56) for x, y in prof]
            p.face(pts[::-1] if flip else pts, uv[::-1] if flip else uv, 0.85 if flip else 1.0)
        for k in range(1, len(prof)):
            (x0, y0), (x1, y1) = prof[k], prof[(k + 1) % len(prof)]
            quad(p, (x0, y0, 0.045), (x0, y0, -0.045), (x1, y1, -0.045), (x1, y1, 0.045), "marble", 1.05 if y1 >= 0.2 else 0.8, (0, 0.2), (0, 0.4))
        p.node(f"grave_{i}")
    p = Piece()                                        # a cross cut in stone, on a step
    p.box(-0.15, 0, -0.1, 0.15, 0.08, 0.1, "marble", shade=0.9)
    p.box(-0.045, 0.08, -0.04, 0.045, 0.66, 0.04, "marble", along="y")
    p.box(-0.17, 0.4, -0.038, 0.17, 0.49, 0.038, "marble", shade=1.05)
    p.node("grave_cross")
    p = Piece()                                        # two boards nailed together, a helmet hung on it
    p.box(-0.035, 0, -0.02, 0.035, 0.6, 0.02, "beam", "end", along="y")
    p.box(-0.16, 0.39, 0.015, 0.16, 0.46, 0.045, "beam", "end", tilt=turned((0, 0, 0), roll=0.06))
    lathe(p, [(0.56, 0.115), (0.585, 0.085), (0.64, 0.06), (0.665, 0.0)], "iron", 8, 1.0, 1.15)
    p.node("grave_wood")
    p = Piece()                                        # the mound over it, 0.4 x 0.9 along z
    n = 6
    r = random.Random(15)
    for i in range(n):
        for k in range(4):
            def pt(a, b):
                s, t = a / n * 2 - 1, b / 4 * 2 - 1
                fall = max(0, 1 - s ** 4) * max(0, 1 - t * t)
                return (t * 0.2, 0.14 * fall ** 0.6 * (0.85 + 0.3 * random.Random(a * 9 + b).random()), s * 0.45)
            q = [pt(i + 1, k), pt(i + 1, k + 1), pt(i, k + 1), pt(i, k)]
            p.face(q, [atlas.uv("earth", v[0] + 0.5, v[2] + 0.5) for v in q], [0.7 + 2.4 * v[1] for v in q])
    p.node("mound")
    p = Piece()                                        # a table tomb with the lid shifted, 0.5 x 1.0 along z, 0.42 high
    p.box(-0.24, 0, -0.48, 0.24, 0.06, 0.48, "marble", shade=0.8)
    p.box(-0.2, 0.06, -0.42, 0.2, 0.32, 0.42, "grave", shade=0.85, skip="u")
    p.box(-0.23, 0.32, -0.47, 0.23, 0.4, 0.47, "marble", tilt=turned((0.05, 0, 0.03), yaw=0.12))
    robed(p, 0.8, "marble", lambda q: turned((0.05, 0.385, 0.4), yaw=0.12, pitch=-math.pi / 2)((q[0] * 0.8, q[1], q[2] * 0.45)))
    p.node("tomb")
    p = Piece()                                        # a coffin, lid prised off, its tenant at home: 0.32 x 0.86
    out = [(-0.09, -0.43), (0.09, -0.43), (0.16, -0.18), (0.1, 0.43), (-0.1, 0.43), (-0.16, -0.18)]
    for k in range(6):
        (x0, z0), (x1, z1) = out[k], out[(k + 1) % 6]
        quad(p, (x1, 0, z1), (x0, 0, z0), (x0, 0.17, z0), (x1, 0.17, z1), "planks", 0.8, (0, 0.6), (0, 0.18))
        quad(p, (x0 * 0.85, 0.04, z0 * 0.93), (x1 * 0.85, 0.04, z1 * 0.93), (x1 * 0.85, 0.17, z1 * 0.93), (x0 * 0.85, 0.17, z0 * 0.93), "planks", 0.35, (0, 0.6), (0, 0.18))
        quad(p, (x0, 0.17, z0), (x0 * 0.85, 0.17, z0 * 0.93), (x1 * 0.85, 0.17, z1 * 0.93), (x1, 0.17, z1), "beam", 1.1, (0, 0.5), (0, 0.4))
    p.face([(x * 0.85, 0.045, z * 0.93) for x, z in out[::-1]], [atlas.uv("shroud", x * 2 + 0.5, z + 0.5) for x, z in out[::-1]], 0.6)
    p.add(skull_faces(), turned((0, 0.05, -0.27), pitch=-1.2, scale=0.75))
    for x, z, a in ((0.0, 0.1, 1.5), (0.04, 0.22, 1.7), (-0.05, -0.05, 0.3)):
        p.box(-0.13, 0.05, -0.012, 0.13, 0.075, 0.012, "bone", tilt=turned((x, 0, z), yaw=a), skip="u")
    p.node("coffin")
    p = Piece()                                        # one wrapped in a blanket and roped: 0.26 x 0.95 along z
    lathe(p, [(-0.47, 0.03), (-0.42, 0.075), (-0.26, 0.095), (-0.05, 0.125), (0.2, 0.1), (0.4, 0.07), (0.47, 0.05)], "shroud", 7, 0.95, 0.8, lambda q: (q[0], max(0.0, q[2] + 0.085), q[1]))
    for z in (-0.3, 0.02, 0.28):
        lathe(p, [(z - 0.015, 0.118), (z + 0.015, 0.118)], "beam", 7, 0.7, 0.86, lambda q: (q[0], max(0.0, q[2] + 0.085), q[1]))
    p.node("shroud")


def bones():
    skull_faces().node("skull")
    r = random.Random(31)
    for name, n, wide, up in (("bones", 9, 0.32, 0.1), ("bone_heap", 26, 0.42, 0.34)):
        p = Piece()
        if up > 0.2:
            p.add(mound_of("earth", 0.9, 0.3, 6), lambda q: q)
        for k in range(n):
            a, d = r.random() * 6.28, r.random() * wide
            y = max(0.0, up * (1 - d / wide)) * (0.9 if up > 0.2 else 0.3)
            if k % 3 == 0:
                p.add(skull_faces(), turned((math.cos(a) * d, y, math.sin(a) * d), yaw=r.random() * 6.28, roll=(r.random() - 0.5) * 0.9, pitch=-r.random() * 0.6, scale=0.75 + 0.2 * r.random()))
            else:
                n1 = 0.1 + 0.06 * r.random()
                p.box(-n1, 0, -0.014, n1, 0.028, 0.014, "bone", shade=0.95, skip="u", tilt=turned((math.cos(a) * d, y + 0.01, math.sin(a) * d), yaw=r.random() * 3.14, roll=(r.random() - 0.5) * 0.5))
        p.node(name)


def mound_of(tex, size, up, n, seed=5):
    r = random.Random(seed)
    jag = {(i, j): r.random() for i in range(n + 1) for j in range(n + 1)}
    return mound("_", lambda u, v, i, j: max(0.0, 1 - math.hypot(u, v) ** 1.5) * up * (0.8 + 0.4 * jag[(i, j)]) - 0.001, n, size, tex, 0.55)


def holy():
    p = Piece()                                        # a saint on a plinth: 1.3" high
    p.box(-0.26, 0, -0.26, 0.26, 0.1, 0.26, "marble", shade=0.85, skip="u")
    p.box(-0.21, 0.1, -0.21, 0.21, 0.32, 0.21, "grave", shade=0.95, skip="u")
    p.box(-0.24, 0.32, -0.24, 0.24, 0.38, 0.24, "marble", skip="u")
    robed(p, 0.92, "marble", turned((0, 0.38, 0)), halo=True)
    p.node("saint")
    p = Piece()
    robed(p, 1.0, "marble", wings=True)
    p.node("angel")
    p = Piece()                                        # the same saint thrown down and broken at the waist, lying along x
    robed(p, 0.92, "marble", lambda q: turned((0.35, 0.17, 0), roll=math.pi / 2 - 0.12, pitch=0.0)((q[0], q[1] - 0.1, q[2])), head=False)
    stone_faces(p, [[(q[0] * 0.24 - 0.62, q[1], q[2] * 0.24 + 0.16) for q in f] for f in lump(0.5, 811, (1, 0.45, 1), 0.2, 1, 0.3)], "marble", 0.1, 0.9)
    p.box(0.42, 0, -0.24, 0.62, 0.42, 0.24, "marble", shade=0.85, tilt=turned((0.05, 0, 0), roll=-0.3))
    p.node("saint_fallen")
    p = Piece()                                        # candles in their own wax
    r = random.Random(61)
    p.add(mound_of("shroud", 0.34, 0.05, 4, 7), lambda q: q)
    for k in range(6):
        x, z, h = (r.random() - 0.5) * 0.2, (r.random() - 0.5) * 0.2, 0.07 + 0.12 * r.random()
        p.box(x - 0.016, 0.02, z - 0.016, x + 0.016, h, z + 0.016, "bone", along="y", skip="u", shade=1.35)
        t = (x, h + 0.055, z)
        for (ax, az), (bx, bz) in (((-0.014, 0.014), (0.014, 0.014)), ((0.014, 0.014), (0.014, -0.014)), ((0.014, -0.014), (-0.014, -0.014)), ((-0.014, -0.014), (-0.014, 0.014))):
            p.face([(x + ax, h, z + az), (x + bx, h, z + bz), t], [atlas.uv("flame", *q) for q in ((0.1, 0.1), (0.9, 0.1), (0.5, 0.9))], 1.5)
    p.node("candles")
    p = Piece()                                        # a wayside shrine: a gabled box on a post, a small figure in it: 1.1" high
    p.box(-0.16, 0, -0.12, 0.16, 0.42, 0.12, "stone", shade=0.9, skip="u")
    p.box(-0.21, 0.42, -0.16, 0.21, 0.47, 0.16, "marble")
    for s in (-1, 1):
        p.box(s * 0.18 - 0.025, 0.47, -0.13, s * 0.18 + 0.025, 0.86, 0.13, "beam", "end", along="y", shade=0.9)
        p.box(-0.17, -0.02, -0.17, 0.17, 0.02, 0.17, "planks", shade=0.85, tilt=turned((s * 0.11, 0.95, 0), roll=-s * 0.75))
    quad(p, (-0.16, 0.47, -0.11), (0.16, 0.47, -0.11), (0.16, 0.9, -0.11), (-0.16, 0.9, -0.11), "planks", 0.45)
    robed(p, 0.34, "marble", turned((0, 0.47, -0.02)))
    p.node("shrine")
    p = Piece()                                        # a cracked bell, tipped over: 0.7" across
    ring = [(0, 0.3), (0.03, 0.335), (0.1, 0.27), (0.24, 0.215), (0.38, 0.185), (0.44, 0.13), (0.46, 0.0)]
    move = turned((-0.12, 0.27, 0), roll=-1.2)
    lathe(p, ring, "brass", 11, 1.0, 1.0, move)
    lathe(p, [(0.4, 0.0), (0.2, 0.17), (0, 0.29)], "brass", 11, 0.35, 1.0, move)
    p.box(-0.05, 0.44, -0.03, 0.05, 0.54, 0.03, "iron", tilt=move)
    p.node("bell")
    p = Piece()                                        # an altar slab with a cloth over it, cracked: 1.1 x 0.45
    p.box(-0.42, 0, -0.16, 0.42, 0.36, 0.16, "grave", shade=0.85, skip="u")
    p.box(-0.55, 0.36, -0.22, 0.55, 0.44, 0.22, "marble")
    p.box(-0.2, 0.2, -0.228, 0.2, 0.448, 0.228, "shroud", along="z")
    p.node("altar")
    p = Piece()                                        # a broken pew: 1.0 along x
    for s in (-0.45, 0.4):
        p.box(s, 0, -0.14, s + 0.05, 0.42, 0.14, "planks", "end", along="y", shade=0.85)
    p.box(-0.45, 0.17, -0.12, 0.45, 0.21, 0.12, "planks", "end")
    p.box(-0.45, 0.24, -0.15, 0.45, 0.42, -0.11, "planks", "end", shade=0.95)
    p.node("pew")
    p = Piece()                                        # a pole with a torn black banner: 2.2" high
    tube(p, [(0, 0, 0), (0.02, 1.1, 0), (0, 2.2, 0)], [0.03, 0.027, 0.02], "bark", 5, 1.2)
    p.box(-0.32, 1.98, -0.015, 0.32, 2.02, 0.015, "beam", "end")
    edge = [0.75, 0.62, 0.9, 0.66, 0.84, 0.5]
    for k in range(5):
        x0, x1 = -0.3 + k * 0.12, -0.3 + (k + 1) * 0.12
        z = lambda i: 0.03 + 0.03 * math.sin(i * 2)
        for flip in (False, True):
            q = [(x0, 2 - edge[k], z(k) * 1.8), (x1, 2 - edge[k + 1], z(k + 1) * 1.8), (x1, 1.98, z(k + 1)), (x0, 1.98, z(k))]
            uv = [atlas.uv("banner", *v) for v in ((k / 5, 0), ((k + 1) / 5, 0), ((k + 1) / 5, 1), (k / 5, 1))]
            p.face(q[::-1] if flip else q, uv[::-1] if flip else uv, 0.7 if flip else 1.1)
    p.node("banner")


def wheel_faces(radius, spokes=8, wide=0.07):
    """A spoked gun wheel standing in the xy plane, its middle at the origin."""
    p = Piece()
    n = 14
    for k in range(n):
        a, b = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        P = lambda t, r, z: (math.cos(t) * r, math.sin(t) * r, z)
        r0, r1, z = radius * 0.86, radius, wide / 2
        quad(p, P(a, r1, z), P(a, r1, -z), P(b, r1, -z), P(b, r1, z), "iron", 1.0)
        quad(p, P(a, r0, z), P(a, r1, z), P(b, r1, z), P(b, r0, z), "beam", 0.95, (0, 0.3), (0.1, 0.9))
        quad(p, P(b, r0, -z), P(b, r1, -z), P(a, r1, -z), P(a, r0, -z), "beam", 0.8, (0, 0.3), (0.1, 0.9))
        quad(p, P(b, r0, z), P(b, r0, -z), P(a, r0, -z), P(a, r0, z), "beam", 0.6, (0, 0.3), (0.1, 0.9))
    for k in range(spokes // 2):
        p.box(-radius * 0.88, -0.018, -0.018, radius * 0.88, 0.018, 0.018, "beam", tilt=turned(roll=math.pi * k / (spokes // 2) + 0.2), skip="rl")
    lathe(p, [(-wide, 0.05), (-wide, 0.06), (wide, 0.06), (wide, 0.0)], "iron", 6, 1.0, 1.0, lambda q: (q[0], q[2], q[1]))
    return p


def guns():
    w = wheel_faces(0.3)
    w.node("wheel")
    p = Piece()                                        # a field gun, muzzle along +x: 2.3 long, 0.75 high
    for s in (-1, 1):
        p.add(w, turned((0, 0.3, s * 0.3)))
        p.box(-1.25, 0.0, s * 0.05 - 0.035, 0.05, 0.09, s * 0.05 + 0.035, "iron", tilt=turned((0, 0, 0), yaw=0) if False else (lambda q, s=s: (q[0], q[1] + max(0, (q[0] + 1.2) * 0.22), q[2] - s * (q[0]) * 0.02)))
    p.box(-1.32, 0, -0.12, -1.16, 0.12, 0.12, "iron", shade=0.9)
    lathe(p, [(-0.45, 0.0), (-0.45, 0.085), (-0.15, 0.09), (0.1, 0.075), (0.62, 0.05), (0.9, 0.045), (0.9, 0.06), (0.97, 0.06), (0.97, 0.025), (0.85, 0.0)], "plate", 8, 1.0, 1.0, lambda q: (q[1], 0.42 + q[0] + q[1] * 0.1, q[2]))
    p.box(-0.36, 0.28, -0.05, 0.3, 0.36, 0.05, "iron", tilt=lambda q: (q[0], q[1] + q[0] * 0.1, q[2]))
    p.box(0.1, 0.14, -0.26, 0.13, 0.74, 0.26, "plate", along="x", tilt=lambda q: (q[0] - (q[1] - 0.14) * 0.18, q[1], q[2]))
    p.node("fieldgun")
    p = Piece()                                        # a water-cooled machine gun on its tripod, muzzle +x: 0.9 long
    tube(p, [(-0.3, 0.33, 0), (0.0, 0.35, 0)], [0.05, 0.05], "iron", 6, 0.9)
    tube(p, [(0.0, 0.35, 0), (0.42, 0.375, 0)], [0.06, 0.06], "plate", 8, 1.05)
    tube(p, [(0.42, 0.375, 0), (0.55, 0.385, 0)], [0.022, 0.03], "iron", 5, 1.1)
    for x, z in ((0.3, 0.2), (0.3, -0.2), (-0.45, 0)):
        tube(p, [(-0.02, 0.3, 0), (x, 0.0, z)], [0.022, 0.02], "iron", 4, 1.0, False)
    p.box(-0.12, 0.0, 0.14, 0.12, 0.15, 0.3, "crate", shade=0.8)
    p.node("machinegun")
    p = Piece()                                        # a trench mortar on its plate, barrel up: 0.6 high
    p.box(-0.2, 0, -0.2, 0.2, 0.05, 0.2, "plate")
    tube(p, [(-0.08, 0.05, 0), (0.18, 0.58, 0)], [0.085, 0.08], "plate", 9, 1.0, False)
    ring = [(0.18 + math.cos(a) * 0.07, 0.58 - math.cos(a) * 0.035, math.sin(a) * 0.075) for a in np.linspace(0, 2 * math.pi, 9, endpoint=False)]
    p.face(ring[::-1], [atlas.uv("dark", 0.5, 0.5)] * 9, 0.6)
    for s in (-1, 1):
        tube(p, [(0.12, 0.45, 0), (0.33, 0.0, s * 0.17)], [0.018] * 2, "iron", 4, 1.0, False)
    p.node("mortar")
    p = Piece()                                        # shells stood in rows: 0.6 x 0.35
    for i in range(5):
        for j in range(3):
            if (i, j) in ((4, 0), (3, 2)):
                continue
            m = turned((-0.24 + i * 0.12, 0, -0.12 + j * 0.12))
            lathe(p, [(0, 0.045), (0.2, 0.045), (0.3, 0.03), (0.36, 0.0)], "brass" if (i + j) % 3 else "iron", 6, 0.95, 1.0, m)
    p.node("shells")
    p = Piece()                                        # stores under a tarpaulin: 0.9 x 0.6 x 0.45
    r = random.Random(17)
    n, m = 7, 5
    hgt = {(i, j): (0.0 if i in (0, n) or j in (0, m) else 0.36 + (0.1 if i < 4 else -0.06) + (r.random() - 0.5) * 0.05) for i in range(n + 1) for j in range(m + 1)}
    pt = lambda i, j: ((i / n - 0.5) * (0.9 if hgt[(i, j)] == 0 else 0.82) * (1.0 + (0.05 if (i + j) % 2 else 0)), hgt[(i, j)], (j / m - 0.5) * (0.62 if hgt[(i, j)] == 0 else 0.6) * (1 + (0.06 if (i + j) % 2 else 0)))
    for i in range(n):
        for j in range(m):
            q = [pt(i, j + 1), pt(i + 1, j + 1), pt(i + 1, j), pt(i, j)]
            p.face(q, [atlas.uv("canvas", a / n, b / m) for a, b in ((i, j + 1), (i + 1, j + 1), (i + 1, j), (i, j))], [0.6 + v[1] * 1.1 for v in q])
    for x in (-0.18, 0.2):
        p.box(x, 0.0, -0.33, x + 0.02, 0.475, 0.33, "beam", along="z", shade=1.0, skip="lrub")
    p.node("tarpaulin")
    p = Piece()                                        # a limber or cart with a wheel off: 1.3 long
    p.add(w, turned((-0.1, 0.27, 0.34), roll=0.4))
    p.add(w, turned((0.45, 0.03, -0.62), pitch=-math.pi / 2 + 0.06))
    tilt = turned((0, 0.2, 0), pitch=-0.3)
    p.box(-0.55, 0.0, -0.26, 0.5, 0.05, 0.26, "planks", "end", tilt=tilt)
    for z in (-0.26, 0.23):
        p.box(-0.55, 0.05, z, 0.5, 0.24, z + 0.035, "planks", "end", shade=0.9, tilt=tilt)
    p.box(-0.55, 0.05, -0.23, -0.515, 0.24, 0.23, "planks", "end", along="z", tilt=tilt)
    p.box(0.5, 0.0, -0.04, 1.05, 0.06, 0.04, "beam", "end", tilt=turned((0, 0.18, 0), roll=-0.18))
    p.node("cart")


def landship():
    """A burnt-out landship of no particular army: 4.4 long along x, 2.3 wide, 1.55 high. The tracks run right round the sides."""
    p = Piece()
    side = [(-2.05, 0.35), (-1.7, 0.02), (1.35, 0.02), (2.15, 0.62), (2.1, 0.86), (1.5, 1.12), (-1.2, 1.06), (-2.0, 0.72)]
    for s in (-1, 1):
        zo, zi = s * 1.12, s * 0.72
        n = len(side)
        for k in range(n):
            (x0, y0), (x1, y1) = side[k], side[(k + 1) % n]
            long = math.hypot(x1 - x0, y1 - y0)
            m = max(1, round(long / 0.8))
            for i in range(m):
                a, b = i / m, (i + 1) / m
                A, B = (x0 + (x1 - x0) * a, y0 + (y1 - y0) * a), (x0 + (x1 - x0) * b, y0 + (y1 - y0) * b)
                q = [(A[0], A[1], max(zo, zi)), (A[0], A[1], min(zo, zi)), (B[0], B[1], min(zo, zi)), (B[0], B[1], max(zo, zi))]
                p.face(q, [atlas.uv("track", *u) for u in ((0, 0), (0, 1), (long / m / 0.9, 1), (long / m / 0.9, 0))], 0.95)
        for z, flip, sh in ((zo, s < 0, 0.95), (zi, s > 0, 0.6)):
            pts = [(x, y, z) for x, y in side]
            uv = [atlas.uv("plate", x / 4.4 + 0.5, y / 1.2) for x, y in side]
            p.face(pts[::-1] if flip else pts, uv[::-1] if flip else uv, sh)
        for x in (-1.3, -0.6, 0.1, 0.8, 1.4):          # rollers
            lathe(p, [(0, 0.17), (0.05, 0.17), (0.05, 0.0)], "iron", 8, 0.9, 1.0, lambda q, x=x, s=s, z=zo: (x + q[0], 0.3 + q[2], z + s * q[1]) if s > 0 else (x - q[0], 0.3 + q[2], z + s * q[1]))
        p.box(-0.55, 0.42, s * 1.12 if s > 0 else -1.4, 0.45, 0.92, 1.4 if s > 0 else -1.12, "plate", shade=0.9, tilt=lambda q, s=s: (q[0] * (0.8 if abs(q[2]) > 1.2 else 1), q[1], q[2]))
        tube(p, [(0.1, 0.68, s * 1.35), (0.75, 0.7 + 0.1 * s, s * 1.52)], [0.07, 0.05], "iron", 6, 1.0)
    p.box(-1.45, 0.3, -0.72, 1.55, 1.2, 0.72, "plate", shade=0.95, skip="u")
    p.box(-1.2, 1.2, -0.52, 0.55, 1.36, 0.52, "plate", shade=1.0, skip="u")
    p.box(0.2, 1.2, -0.42, 1.15, 1.55, 0.42, "plate", shade=1.05, skip="u", tilt=lambda q: (q[0] - (0.12 if q[0] > 0.8 and q[1] > 1.3 else 0), q[1], q[2]))
    for z in (-0.2, 0.2):
        quad(p, (1.055, 1.34, z + 0.12), (1.055, 1.34, z - 0.12), (1.04, 1.44, z - 0.12), (1.04, 1.44, z + 0.12), "dark")
    # The hole that finished it, and the hatch blown open.
    hole = [(-0.75 + math.cos(a) * (0.26 + 0.07 * math.sin(a * 3)), 1.365, math.sin(a) * (0.24 + 0.05 * math.cos(a * 4))) for a in np.linspace(0, 2 * math.pi, 11, endpoint=False)]
    p.face(hole[::-1], [atlas.uv("dark", 0.5, 0.5)] * 11)
    for k in range(0, 11, 2):
        a, b, c = np.array(hole[k]), np.array(hole[(k + 1) % 11]), np.array([-0.75, 1.36, 0])
        tip = (a + b) / 2 + ((a + b) / 2 - c) * 0.3 + (0, 0.1, 0)
        p.face([a, b, tip], [atlas.uv("iron", *q) for q in ((0.1, 0.1), (0.3, 0.1), (0.2, 0.4))], 1.2)
        p.face([b, a, tip], [atlas.uv("iron", *q) for q in ((0.1, 0.1), (0.3, 0.1), (0.2, 0.4))], 0.7)
    p.box(-0.02, 0, -0.2, 0.02, 0.36, 0.2, "plate", tilt=turned((-0.2, 1.33, 0.1), roll=0.35))
    tube(p, [(-1.5, 1.05, 0.4), (-1.9, 1.15, 0.4), (-2.0, 1.3, 0.42)], [0.06, 0.06, 0.05], "iron", 6, 0.9)
    p.node("landship")


def obstacles():
    r = random.Random(23)
    p = Piece()                                        # a hedgehog of three girders: 0.5 high
    for yaw, pitch in ((0, 0.75), (2.1, 0.75), (4.2, 0.75)):
        m = turned((0, 0.26, 0), yaw=yaw, roll=pitch)
        for a, b in (((-0.38, -0.05, -0.012), (0.38, 0.05, 0.012)), ((-0.38, 0.04, -0.045), (0.38, 0.055, 0.045)), ((-0.38, -0.055, -0.045), (0.38, -0.04, 0.045))):
            p.box(*a, *b, "iron", tilt=m, shade=1.0)
    p.node("hedgehog")
    p = Piece()                                        # a cheval-de-frise 1" long: a beam bristling with sharpened stakes
    p.box(-0.5, 0.2, -0.05, 0.5, 0.3, 0.05, "beam", "end")
    for k in range(7):
        x, way = -0.45 + k * 0.15, 1 if k % 2 else -1
        for s in (-1, 1):
            tip = (x + (r.random() - 0.5) * 0.06, 0.25 + s * 0.24 * (1 if s > 0 else 1), way * s * 0.24)
            base = np.array((x, 0.25, 0))
            tube(p, [base, base + (np.array(tip) - base) * 0.8, tip], [0.022, 0.02, 0.003], "bark", 4, 1.2, False)
    p.node("cheval")
    p = Piece()                                        # a stump, split: 0.6 high
    lathe(p, [(0, 0.3), (0.05, 0.22), (0.2, 0.17), (0.42, 0.155)], "bark", 8, lambda y: 0.7 + y[0], 1.0)
    top = [(math.cos(a) * 0.155, 0.42, -math.sin(a) * 0.155) for a in np.linspace(0, 2 * math.pi, 8, endpoint=False)]
    for k in range(8):
        a, b = top[k], top[(k + 1) % 8]
        tip = ((a[0] + b[0]) * 0.36, 0.42 + 0.05 + 0.2 * r.random(), (a[2] + b[2]) * 0.36)
        for tri in ((a, b, tip), (b, a, tip)):
            p.face(tri, [atlas.uv("end", *q) for q in ((0.1, 0.1), (0.9, 0.1), (0.5, 0.9))], 1.1)
    p.face(top, [atlas.uv("end", 0.5 + x * 3, 0.5 + z * 3) for x, _, z in top], 0.8)
    for k in range(5):
        a = k * 1.3 + 0.4
        d = np.array([math.cos(a), 0, math.sin(a)])
        tube(p, [d * 0.15 + (0, 0.14, 0), d * 0.34 + (0, 0.05, 0), d * (0.45 + 0.12 * r.random()) + (0, -0.02, 0)], [0.07, 0.05, 0.015], "bark", 4, 0.9, False)
    p.node("stump")
    p = Piece()                                        # a fallen trunk 1" long with stubs of limbs (stretched where it is used)
    tube(p, [(-0.5, 0.15, 0), (0, 0.155, 0.02), (0.5, 0.13, 0)], [0.15, 0.14, 0.115], "bark", 8, 1.1, True)
    for x, a in ((-0.2, 0.9), (0.15, 2.3), (0.33, 0.4)):
        tube(p, [(x, 0.2, 0), (x + 0.05, 0.2 + math.sin(a) * 0.2, math.cos(a) * 0.24)], [0.045, 0.02], "bark", 4, 1.0)
    ring = [(-0.5, 0.15 + math.sin(a) * 0.15, -math.cos(a) * 0.15) for a in np.linspace(0, 2 * math.pi, 8, endpoint=False)]
    p.face(ring, [atlas.uv("end", 0.5 + 0.45 * math.cos(a), 0.5 + 0.45 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 8, endpoint=False)], 1.05)
    p.node("trunk")
    p = Piece()                                        # a slab of concrete thrown up on end, its bars out: 1.0 x 0.6 x 0.8 thick 0.14
    p.box(-0.5, -0.07, -0.32, 0.36, 0.07, 0.32, "slab", tilt=turned((0, 0.2, 0), roll=0.36, yaw=0.0), shade=0.95)
    for z in (-0.2, 0.0, 0.21):
        tube(p, [turned((0, 0.2, 0), roll=0.36)(q) for q in ((0.33, 0, z), (0.48, 0.02, z), (0.58, -0.05 + 0.1 * r.random(), z + 0.05))], [0.014] * 3, "iron", 3, 1.1, False)
    p.node("slab_fallen")
    p = Piece()                                        # a signboard at a crossing, nothing legible: 0.9 high
    p.box(-0.03, 0, -0.03, 0.03, 0.85, 0.03, "beam", "end", along="y")
    for y, a, l in ((0.68, 0.12, 0.3), (0.52, -0.1, 0.26)):
        p.box(-l * 0.3, -0.055, 0.03, l, 0.055, 0.055, "planks", "end", tilt=turned((0, y, 0), roll=a))
    p.node("sign")
    p = Piece()                                        # sleepers and rails, 1" of track along x, 0.7 wide
    for x in (-0.36, -0.02, 0.32):
        p.box(x, 0, -0.35, x + 0.12, 0.035, 0.35, "beam", "end", along="z", shade=0.8, skip="u")
    for z in (-0.22, 0.19):
        p.box(-0.5, 0.035, z, 0.5, 0.085, z + 0.035, "iron", skip="rlu", shade=1.15)
    p.node("rails")


def craters():
    """A shell hole, 2" across (scaled to size), rim 1 high: thrown-up lip, clay sides, black middle. Its floor is the ground."""
    r = random.Random(88)
    p = Piece()
    n = 18
    prof = [(0.0, 0.03), (0.3, 0.05), (0.5, 0.34), (0.64, 0.98), (0.78, 0.55), (0.97, 0.0)]
    jag = {(i, k): (r.random(), r.random()) for i in range(len(prof)) for k in range(n)}

    def pt(i, k):
        k %= n
        rad, y = prof[i]
        a = 2 * math.pi * (k + (0.5 if i % 2 else 0)) / n
        j, m = jag[(i, k)]
        rad *= 1 + ((j - 0.5) * 0.13 if 0 < i < 5 else -0.14 * j if i == 5 else 0)
        y *= 0.72 + 0.28 * m
        return (math.cos(a) * rad, y, -math.sin(a) * rad)
    lit = [0.6, 0.7, 0.85, 1.25, 1.1, 0.8]
    for i in range(len(prof) - 1):
        for k in range(n):
            q = [pt(i, k), pt(i, k + 1), pt(i + 1, k + 1), pt(i + 1, k)] if i else [pt(0, k), pt(1, k), pt(1, k + 1)]
            sh = [lit[i], lit[i], lit[i + 1], lit[i + 1]] if i else [lit[0], lit[1], lit[1]]
            q, sh = (q[::-1], sh[::-1]) if i else (q, sh)
            if i:
                q, sh = [pt(i + 1, k), pt(i + 1, k + 1), pt(i, k + 1), pt(i, k)], [lit[i + 1]] * 2 + [lit[i]] * 2
            else:
                q, sh = [pt(1, k), pt(1, k + 1), (0, prof[0][1], 0)], [lit[1], lit[1], lit[0]]
            p.face(q, [atlas.uv("crater", v[0] / 2 + 0.5, 0.5 - v[2] / 2) for v in q], sh, True)
    p.node("crater")
    p = Piece()                                        # standing water: a ragged disc 2" across, laid flat (dress.ts gives it its own shine)
    ring = [(math.cos(2 * math.pi * k / 16) * (0.86 + 0.14 * r.random()), 0, -math.sin(2 * math.pi * k / 16) * (0.86 + 0.14 * r.random())) for k in range(16)]
    p.face(ring, [atlas.uv("dark", 0.5, 0.5)] * 16)
    p.node("pool")


def trenchwork():
    p = Piece()                                        # a dugout's mouth, 1.0 wide, 1" high: props, lintel, steps going down in the dark
    quad(p, (-0.32, 0, 0.004), (0.32, 0, 0.004), (0.32, 0.86, 0.004), (-0.32, 0.86, 0.004), "dark")
    for x in (-0.42, 0.3):
        p.box(x, 0, 0, x + 0.12, 0.88, 0.1, "beam", "end", along="y")
    p.box(-0.5, 0.86, 0, 0.5, 0.98, 0.12, "beam", "end")
    for k in range(3):
        p.box(-0.3, 0.0, 0.0, 0.3, 0.1 + 0.0 * k, 0.05, "planks", shade=0.6 - 0.15 * k) if k == 0 else None
    p.box(0.02, 0.0, 0.0, 0.3, 0.8, 0.035, "canvas", along="z", shade=0.8, tilt=lambda q: (q[0] + (0.8 - q[1]) * 0.12, q[1], q[2] + (0.8 - q[1]) * 0.05))
    p.node("dugout")
    p = Piece()                                        # a prop against a trench side: 1" high
    p.box(-0.05, 0, 0.0, 0.05, 1.0, 0.08, "beam", "end", along="y", skip="b")
    p.node("prop")
    p = Piece()                                        # a tent-peg row of screw stakes and strung wire, 1" along x, 0.4 high
    for k in range(3):
        a, b = (-0.5, 0.36, 0.0), (0.5, 0.36, 0.0)
        y = (0.12, 0.25, 0.37)[k]
        tube(p, [(-0.5, y, 0.0), (0.0, y - 0.03, 0.02 * (k - 1)), (0.5, y, 0.0)], [0.008] * 3, "iron", 3, 1.4, False)
        for x in (-0.36, -0.12, 0.13, 0.37):
            for d in ((0.03, 0.035, 0), (0.0, 0.035, 0.03)):
                c = np.array((x + 0.04 * k, y - 0.015, 0.0))
                p.face([c + d, c - d, c + (0.012, 0, 0.012)], [atlas.uv("iron", *q) for q in ((0.2, 0.2), (0.4, 0.2), (0.3, 0.4))], 1.4)
                p.face([c - d, c + d, c - (0.012, 0, 0.012)], [atlas.uv("iron", *q) for q in ((0.2, 0.2), (0.4, 0.2), (0.3, 0.4))], 1.4)
    p.node("wire_strands")


def small_bag():
    """A sandbag for the long rows: fewer sides than bag_0, the same size."""
    r = random.Random(5)
    p = Piece()
    around = 6
    s_at, fat = [-1, -0.72, 0.72, 1], [0.5, 1.0, 0.96, 0.46]
    grid = []
    for s, f in zip(s_at, fat):
        ring = []
        for k in range(around):
            t = (k + 0.5) / around * 2 * math.pi
            sq = lambda v: math.copysign(abs(v) ** 0.6, v)
            ring.append((s * 0.295, 0.112 * f * sq(math.sin(t)) + (r.random() - 0.5) * 0.012, 0.15 * f ** 0.5 * sq(math.cos(t))))
        grid.append(ring)
    for i in range(3):
        for k in range(around):
            m = (k + 1) % around
            q = [grid[i][k], grid[i + 1][k], grid[i + 1][m], grid[i][m]]
            uv = [atlas.uv("bag", *v) for v in ((i / 3, k / around), ((i + 1) / 3, k / around), ((i + 1) / 3, (k + 1) / around), (i / 3, (k + 1) / around))]
            p.face(q, uv, [min(1.15, 0.85 + v[1] * 2.6) for v in q], True)
    for ring in (grid[0], grid[-1][::-1]):
        p.face(ring, [atlas.uv("bag", 0.03, 0.3 + 0.03 * k) for k in range(around)], 0.6, True)
    p.node("bag_2")


def camp():
    """More of what an army and a dead village leave: shelter, fire, water, the machinery of both."""
    r = random.Random(131)
    p = Piece()                                        # a well with its windlass, 0.6 across, 1.0 high
    for row in range(3):
        for k in range(9):
            a = 2 * math.pi * (k + 0.5 * (row % 2)) / 9
            p.box(-0.1, 0, -0.045, 0.1, 0.105, 0.045, "stone", shade=0.8 + 0.25 * r.random(), skip="u", tilt=turned((math.sin(a) * 0.25, row * 0.11, math.cos(a) * 0.25), yaw=a))
    p.face([(math.cos(a) * 0.21, 0.2, -math.sin(a) * 0.21) for a in np.linspace(0, 2 * math.pi, 9, endpoint=False)], [atlas.uv("dark", 0.5, 0.5)] * 9)
    for s in (-1, 1):
        p.box(s * 0.28 - 0.03, 0, -0.03, s * 0.28 + 0.03, 0.92, 0.03, "beam", "end", along="y")
        p.box(-0.36, -0.015, 0, 0.36, 0.015, 0.24, "planks", shade=0.9, tilt=turned((0, 0.98, 0), pitch=s * 0.6) if s > 0 else (lambda q: turned((0, 0.98, 0), pitch=-0.6)((q[0], q[1], -q[2]))))
    tube(p, [(-0.3, 0.72, 0), (0.3, 0.72, 0)], [0.035, 0.035], "bark", 5, 1.1)
    p.node("well")
    p = Piece()                                        # a brazier of coals on three legs, 0.4 high
    for k in range(3):
        a = 2 * math.pi * k / 3
        tube(p, [(math.cos(a) * 0.16, 0, math.sin(a) * 0.16), (math.cos(a) * 0.09, 0.2, math.sin(a) * 0.09)], [0.014, 0.014], "iron", 4, 1, False)
    lathe(p, [(0.14, 0.09), (0.32, 0.15)], "iron", 8, 0.85)
    lathe(p, [(0.32, 0.145), (0.16, 0.085)], "iron", 8, 0.5)
    for k in range(9):
        a, d = r.random() * 6.28, r.random() * 0.1
        p.box(-0.032, 0, -0.03, 0.032, 0.05, 0.03, "ember" if k % 3 else "flame", shade=1.0, skip="u", tilt=turned((math.cos(a) * d, 0.27 + r.random() * 0.03, math.sin(a) * d), yaw=a, roll=r.random() * 0.5))
    p.node("brazier")
    p = Piece()                                        # a ridge tent of patched canvas, half down: 1.0 x 0.8 x 0.62
    n = 5
    for s in (-1, 1):
        for k in range(n):
            x0, x1 = -0.5 + k / n, -0.5 + (k + 1) / n
            sag = lambda x: 0.6 - 0.16 * (1 - (2 * x) ** 2) - (0.16 if x > 0.3 else 0)
            out = lambda x: 0.36 + 0.05 * math.sin(x * 17)
            q = [(x0, 0, s * out(x0)), (x1, 0, s * out(x1)), (x1, sag(x1), 0), (x0, sag(x0), 0)]
            uv = [(k / n, 0), ((k + 1) / n, 0), ((k + 1) / n, 1), (k / n, 1)]
            p.face(q if s > 0 else q[::-1], [atlas.uv("canvas", *u) for u in (uv if s > 0 else uv[::-1])], [0.75, 0.75, 1.1, 1.1] if s > 0 else [1.1, 1.1, 0.75, 0.75])
    p.face([(-0.499, 0, 0.36), (-0.499, 0.6, 0), (-0.499, 0, -0.36)], [atlas.uv("dark", 0.5, 0.5)] * 3)
    tube(p, [(-0.51, 0, 0), (-0.51, 0.62, 0)], [0.02, 0.02], "bark", 4, 1.1)
    p.node("tent")
    p = Piece()                                        # an iron cage hung on a gibbet, somebody still in it: 1.35 high
    p.box(-0.35, 0, -0.04, -0.27, 1.32, 0.04, "beam", "end", along="y")
    p.box(-0.35, 1.24, -0.035, 0.14, 1.31, 0.035, "beam", "end")
    p.box(-0.17, -0.025, -0.025, 0.17, 0.025, 0.025, "beam", "end", tilt=turned((-0.2, 1.12, 0), roll=0.78))
    for k in range(6):
        a = 2 * math.pi * k / 6
        tube(p, [(0.05, 1.12, 0), (0.05 + math.cos(a) * 0.13, 1.0, math.sin(a) * 0.13), (0.05 + math.cos(a) * 0.14, 0.62, math.sin(a) * 0.14), (0.05, 0.5, 0)], [0.011] * 4, "iron", 3, 1.1, False)
    p.box(0.04, 1.1, -0.008, 0.06, 1.26, 0.008, "iron", along="y")
    p.add(skull_faces(), turned((0.05, 0.8, 0.01), yaw=0.3, roll=0.25, scale=0.7))
    for k in range(4):
        p.box(-0.09, 0, -0.012, 0.09, 0.024, 0.012, "bone", shade=0.95, tilt=turned((0.05, 0.62 + k * 0.035, 0), yaw=k * 1.1, roll=0.3 * (k % 2)))
    p.node("gibbet")
    p = Piece()                                        # a wayside cross of rough timber, leaning: 1.3 high
    lean = turned((0, 0, 0), roll=0.07)
    p.box(-0.05, 0, -0.045, 0.05, 1.3, 0.045, "beam", "end", along="y", tilt=lean)
    p.box(-0.34, 0.86, -0.05, 0.34, 0.95, 0.05, "beam", "end", tilt=lean)
    for k in range(5):
        a = 1.2 * k
        stone_faces(p, [[(q[0] * 0.16 + math.cos(a) * 0.13, q[1] * 0.12, q[2] * 0.16 + math.sin(a) * 0.13) for q in f] for f in lump(0.5, 900 + k, (1, 0.8, 0.9), 0.3, 1, 0.3)], "rock", 0.045, 0.9)
    for k in range(4):                                 # wire wound round it
        lathe(p, [(0.5 + k * 0.07, 0.078), (0.512 + k * 0.07, 0.078)], "iron", 5, 1.2, 1.0, lean)
    p.node("cross_wayside")
    p = Piece()                                        # part of a roof that came down whole: rafters under slates, 1.0 x 1.0, 0.5 high
    slope = turned((0, 0.02, 0.5), pitch=0.46)
    for i in range(4):
        for j in range(4):
            if (i, j) in ((3, 3), (0, 3), (3, 2)):
                continue
            quad(p, *[slope((x, 0.03, z)) for x, z in ((-0.5 + i / 4, -j / 4), (-0.5 + (i + 1) / 4, -j / 4), (-0.5 + (i + 1) / 4, -(j + 1) / 4), (-0.5 + i / 4, -(j + 1) / 4))], "slates", 1.15, (i / 4, (i + 1) / 4), (j / 4, (j + 1) / 4))
    for x in (-0.44, -0.12, 0.2, 0.44):
        p.box(x - 0.03, -0.03, -1.04, x + 0.03, 0.025, 0.0, "beam", "end", along="z", shade=0.85, tilt=slope)
    for z in (-0.3, -0.78):
        p.box(-0.5, 0.0, z, 0.5, 0.028, z + 0.05, "beam", "end", shade=0.8, tilt=slope)
    p.node("roof_fallen")
    p = Piece()                                        # steps going up to nothing: 0.6 wide, 0.9 long along x, 0.7 high
    for k in range(5):
        p.box(-0.45 + k * 0.18, 0, -0.3 + 0.03 * (k == 3), 0.45 - 0.1 * (k == 4), 0.14 * (k + 1), 0.3 - 0.06 * (k == 4), "stone", shade=0.8 + 0.06 * k, skip="u")
    p.node("steps")
    p = Piece()                                        # a chimney stack left standing: 0.42 across, 2" high and a pot
    for k in range(8):
        y, w = k * 0.25, 0.21 - (0.03 if k > 2 else 0)
        p.box(-w, y, -w * 0.8, w, y + 0.25, w * 0.8, "raw", shade=0.75 + 0.08 * (k % 3), skip="u")
    p.box(-0.23, 1.75, -0.19, 0.23, 1.83, 0.19, "stone")
    p.box(-0.12, 0.02, 0.14, 0.12, 0.42, 0.172, "dark", skip="b")
    lathe(p, [(2.0, 0.075), (2.22, 0.06)], "brass", 7, 0.8)
    p.node("chimney")
    p = Piece()                                        # railway wheels on an axle, for the wagons: gauge 1.2 along z, 0.5 across
    for s in (-1, 1):
        lathe(p, [(0, 0.0), (0, 0.23), (0.03, 0.23), (0.03, 0.26), (0.05, 0.26), (0.05, 0.06), (0.09, 0.05), (0.09, 0.0)], "iron", 12, 1.05, 1.0, lambda q, s=s: (q[0], 0.26 + q[2] * s, s * (0.6 + q[1])))
    tube(p, [(0, 0.26, -0.6), (0, 0.26, 0.6)], [0.04, 0.04], "iron", 6, 0.8, False)
    p.node("bogie")
    p = Piece()                                        # split logs stacked between stakes: 0.9 x 0.4 x 0.4
    for row, n in enumerate((4, 3, 2)):
        for k in range(n):
            z, y, q = (k - (n - 1) / 2) * 0.125, 0.065 + row * 0.11, 0.064
            tube(p, [(-0.44 + 0.04 * r.random(), y, z), (0.44 - 0.04 * r.random(), y, z)], [q, q * 0.93], "bark", 6, 1.15, True)
            ring = [(-0.42, y + math.sin(a) * q * 0.95, z - math.cos(a) * q * 0.95) for a in np.linspace(0, 2 * math.pi, 6, endpoint=False)]
            p.face(ring, [atlas.uv("end", 0.5 + 0.45 * math.cos(a), 0.5 + 0.45 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 6, endpoint=False)], 1.0)
    p.node("logpile")
    p = Piece()                                        # an iron bedstead, sprung: 0.45 x 1.0 along z
    for z, h in ((-0.48, 0.45), (0.48, 0.32)):
        for x in (-0.2, -0.07, 0.07, 0.2):
            p.box(x - 0.012, 0 if abs(x) > 0.1 else 0.14, z - 0.012, x + 0.012, h, z + 0.012, "iron", along="y", skip="tu", shade=1.15)
        p.box(-0.21, h - 0.02, z - 0.015, 0.21, h + 0.01, z + 0.015, "iron", shade=1.2)
    p.box(-0.2, 0.13, -0.48, 0.2, 0.2, 0.46, "shroud", along="z", tilt=lambda q: (q[0], q[1] - 0.05 * (1 - (q[0] / 0.2) ** 2), q[2]))
    p.node("bedstead")


def beyond():
    """The big things on the skyline: made at the size of a figure's world, scaled up where they stand."""
    r = random.Random(151)
    p = Piece()                                        # a telegraph pole, 5" high, a wire or two hanging
    tube(p, [(0, 0, 0), (0.05, 2.5, 0), (0.02, 5, 0)], [0.09, 0.08, 0.06], "bark", 6, 1.1)
    for y, l in ((4.6, 0.7), (4.2, 0.55)):
        p.box(-l, y, -0.05, l, y + 0.1, 0.05, "beam", "end", tilt=lambda q, y=y: (q[0], q[1] + (0.12 * q[0] if y < 4.5 else 0), q[2]))
        for x in (-0.9, -0.45, 0.45, 0.9):
            p.box(x * l - 0.03, y + 0.1, -0.03, x * l + 0.03, y + 0.21, 0.03, "marble", along="y", skip="u")
    tube(p, [(0.63, 4.75, 0), (0.9, 3.0, 0.2), (1.4, 0.05, 0.5)], [0.012] * 3, "iron", 3, 0.8, False)
    p.node("pole")
    p = Piece()                                        # a crashed biplane, nose down, tail up: 5 across the wings
    down = turned((0, 0.95, 0), roll=-0.42, yaw=0.0)
    body = [(-2.2, 0.08), (-1.2, 0.2), (0.2, 0.3), (1.0, 0.33), (1.35, 0.26), (1.4, 0.0)]
    lathe(p, body, "canvas", 8, 1.05, 1.0, lambda q: down((q[1], q[0], q[2])))
    for y, a in ((-0.22, 0.05), (0.62, -0.03)):
        for s in (-1, 1):
            if y > 0 and s < 0:
                long, sag = 1.5, 0.5                   # one top wing has folded
            else:
                long, sag = 2.4, 0.04
            pts = [(0.75, y, 0), (0.75, y - sag, s * long), (0.05, y - sag, s * long), (-0.05, y, 0)]
            m = [down(q) for q in pts]
            order = m if s < 0 else m[::-1]
            uv = [atlas.uv("shroud", *u) for u in ((0, 0), (0, 1), (1, 1), (1, 0))]
            uv = uv if s < 0 else uv[::-1]
            p.face(order[::-1], uv[::-1], 1.0)
            p.face([(q[0], q[1] - 0.04, q[2]) for q in order], uv, 0.6)
            for k in range(1, 4):                      # ribs showing through the cloth
                z = s * long * k / 4
                p.box(-0.04, -0.03, -0.02, 0.76, 0.03, 0.02, "beam", shade=0.8, tilt=lambda q, z=z, y=y, sag=sag, long=long: down((q[0], q[1] + y - sag * abs(z) / long, q[2] + z)))
    for z in (-1.4, 1.4):
        for x in (0.1, 0.65):
            tube(p, [down((x, -0.22, z)), down((x, 0.6 - (0.45 if z < 0 else 0.02), z))], [0.025, 0.025], "beam", 4, 0.9, False)
    for pts in ([(-2.2, 0.05, 0), (-1.75, 0.1, 0), (-1.9, 0.75, 0), (-2.35, 0.65, 0)], [(-1.75, 0.08, -0.7), (-1.75, 0.08, 0.7), (-2.2, 0.08, 0.6), (-2.2, 0.08, -0.6)]):
        m = [down(q) for q in pts]
        for f in (m, m[::-1]):
            p.face(f, [atlas.uv("banner", *u) for u in ((0, 0), (1, 0), (1, 1), (0, 1))], 1.3)
    p.box(1.38, -0.85, -0.05, 1.44, 0.75, 0.05, "beam", "end", along="y", tilt=down)
    w = wheel_faces(0.27, 6, 0.06)
    for s in (-1, 1):
        p.add(w, lambda q, s=s: down((q[0] + 0.85, q[1] - 0.75, q[2] + s * 0.5)))
        tube(p, [down((0.85, -0.75, s * 0.5)), down((0.6, -0.25, s * 0.2))], [0.03, 0.03], "iron", 4, 1, False)
    p.node("biplane")
    p = Piece()                                        # a four-sided spire, its slates half gone: 2 across, 5 high
    n = 8
    for side in range(4):
        m = turned((0, 0, 0), yaw=side * math.pi / 2)
        for k in range(n):
            a, b = 1 - k / n * 0.96, 1 - (k + 1) / n * 0.96
            for j in range(4):
                if r.random() < 0.14 + 0.05 * k * (side == 1):
                    continue
                s0, s1 = j / 2 - 1, (j + 1) / 2 - 1
                quad(p, *[m(q) for q in ((s0 * a, k * 5 / n, a), (s1 * a, k * 5 / n, a), (s1 * b, (k + 1) * 5 / n, b), (s0 * b, (k + 1) * 5 / n, b))], "slates", 1.1 - 0.1 * (side % 2))
        for k in range(n):                             # the timbers inside show where they are gone
            a, b = (1 - k / n * 0.96) * 0.95, (1 - (k + 1) / n * 0.96) * 0.95
            quad(p, *[m(q) for q in ((-a, k * 5 / n, a), (a, k * 5 / n, a), (b, (k + 1) * 5 / n, b), (-b, (k + 1) * 5 / n, b))], "dark" if k % 2 else "beam", 0.45)
    p.box(-0.04, 4.9, -0.04, 0.04, 5.9, 0.04, "iron", along="y")
    p.box(-0.26, 5.45, -0.03, 0.26, 5.53, 0.03, "iron")
    p.node("spire")
    p = Piece()                                        # a water tank on a trestle: 5.4 high
    for sx in (-1, 1):
        for sz in (-1, 1):
            tube(p, [(sx * 0.95, 0, sz * 0.95), (sx * 0.62, 3.6, sz * 0.62)], [0.09, 0.075], "bark", 5, 1.1, False)
    for y in (1.1, 2.3, 3.45):
        k = 0.95 - 0.33 * y / 3.6
        for a in range(4):
            m = turned((0, y, 0), yaw=a * math.pi / 2)
            p.box(-k, -0.05, k - 0.04, k, 0.05, k + 0.04, "beam", "end", tilt=m, shade=0.9)
            if y < 3:
                p.box(-k * 1.15, -0.035, k - 0.05, k * 1.15, 0.035, k, "beam", "end", tilt=lambda q, m=m, a=a: m((q[0], q[1] + q[0] * 0.55 * (1 if a % 2 else -1) + 0.55, q[2] - 0.05)), shade=0.8)
    lathe(p, [(3.6, 0.0), (3.6, 0.95), (4.15, 0.98), (4.75, 0.95)], "barrel", 14, 1.0, 1.0, wrap=3)
    lathe(p, [(4.75, 1.08), (5.35, 0.0)], "slates", 14, 1.05, 1.0, wrap=3)
    for k in range(3):
        a = 0.6 + 0.12 * k
        p.box(-0.09, 0, 0.0, 0.09, 0.25, 0.03, "dark", tilt=turned((math.sin(a) * 0.96, 3.75 + k * 0.17, math.cos(a) * 0.96), yaw=a, roll=0.3))
    p.node("tank")
    p = Piece()                                        # a windmill's cap and sails, for a tower 1.0 across: sails 4 long, torn
    lathe(p, [(0, 0.62), (0.3, 0.58), (0.62, 0.32), (0.75, 0.0)], "slates", 10, 1.0, 1.0, wrap=2)
    tube(p, [(0, 0.25, 0.2), (0, 0.3, 0.95)], [0.08, 0.07], "bark", 6, 1.0)
    for k in range(4):
        m = turned((0, 0.3, 0.86), roll=k * math.pi / 2 + 0.35)
        long = 2.1 if k != 2 else 1.0
        p.box(0, -0.035, -0.03, long, 0.035, 0.03, "beam", "end", tilt=m)
        for j in range(3, int(long * 6)):
            p.box(j / 6 - 0.012, -0.02, -0.012, j / 6 + 0.012, 0.42, 0.012, "beam", along="y", tilt=m, shade=0.8, skip="tu")
        if k in (0, 3):
            quad(p, *[m(q) for q in ((0.5, 0, 0.02), (1.3, 0, 0.02), (1.2, 0.4, 0.02), (0.5, 0.4, 0.02))], "shroud", 1.0)
            quad(p, *[m(q) for q in ((0.5, 0.4, 0.01), (1.2, 0.4, 0.01), (1.3, 0, 0.01), (0.5, 0, 0.01))], "shroud", 0.7)
    p.node("sails")
    p = Piece()                                        # a searchlight on its carriage: 1.1 high
    p.box(-0.35, 0.18, -0.25, 0.35, 0.26, 0.25, "plate")
    for sx in (-1, 1):
        p.add(wheel_faces(0.17, 6, 0.05), turned((sx * 0.25, 0.17, 0.28)))
        p.add(wheel_faces(0.17, 6, 0.05), turned((sx * 0.25, 0.17, -0.28)))
        p.box(sx * 0.3 - 0.02, 0.26, -0.04, sx * 0.3 + 0.02, 0.75, 0.04, "iron", along="y")
    lathe(p, [(-0.2, 0.0), (-0.2, 0.22), (0.18, 0.28), (0.18, 0.24), (0.1, 0.0)], "iron", 12, 1.0, 1.0, lambda q: turned((0, 0.75, 0), pitch=-0.5)((q[0], q[2], q[1])))
    p.node("searchlight")


other_walls()
coverings()
for i, seed in enumerate((511, 512)):
    rough_patch(f"torn_{i}", seed, "churned")
for name in ("snow", "ash", "soot"):                  # a torn sheet of what the sky laid, for flat floors
    rough_patch(f"drift_{name}", 520, name)
parapets()
graves()
bones()
holy()
guns()
landship()
obstacles()
craters()
trenchwork()
small_bag()
camp()
beyond()

OUT.parent.mkdir(parents=True, exist_ok=True)
bpy.ops.export_scene.gltf(filepath=str(OUT), export_format="GLB", export_yup=True, export_apply=True, export_animations=False, export_vertex_color="ACTIVE", export_all_vertex_colors=False, export_image_format="AUTO", export_materials="EXPORT")
print(f"KIT written: {OUT} {OUT.stat().st_size / 1024:.0f} KB")
if "--atlas" in sys.argv or len(sys.argv) > 2:
    Image.open(SCRATCH / "atlas.png").save(sys.argv[2])
