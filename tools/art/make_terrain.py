#!/usr/bin/env python3
"""The terrain kit for the web page (web/src/kit.ts places the pieces): ruined walls, broken crowns, corner piers, rubble,
sandbags, dead trees, timber, crates, barrels and barbed wire, modelled in Blender with textures painted here in numpy.

    <python with bpy 5.1> tools/art/make_terrain.py [out.glb]        default: client/assets/terrain/kit.glb

Every piece is a named mesh node at the origin, in inches, standing on y = 0. All of them share one painted atlas (material
"atlas"); the nodes tile_<name> only carry the repeating textures for the big shapes round the table. Vertex colours hold
the shading that belongs to the piece itself (dark insides, dark undersides). Original designs, painted in the project's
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
SIZE = 512                   # the atlas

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
        self.at = {}
        self.x = self.y = self.row = 0

    def add(self, name, picture):
        h, w, _ = picture.shape
        pad = 2
        if self.x + w + 2 * pad > SIZE:
            self.x, self.y, self.row = 0, self.y + self.row, 0
        if self.y + h + 2 * pad > SIZE:
            raise SystemExit(f"the atlas is full at {name}")
        self.img[self.y:self.y + h + 2 * pad, self.x:self.x + w + 2 * pad] = np.pad(np.clip(picture, 0, 1), ((pad, pad), (pad, pad), (0, 0)), "edge")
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


def tile_concrete():
    img = flat(128, 128, 0x6f6b60) * (0.72 + 0.42 * noise(128, 128, 4, 4, 200))[..., None]
    for y in range(0, 128, 21):                      # marks of the shuttering boards
        img[y] *= 0.68
        img[(y + 1) % 128] = np.clip(img[(y + 1) % 128] * 1.12, 0, 1)
    mix(img, 0x2a251d, np.clip(noise(128, 128, 5, 4, 201) * 2.4 - 1.35, 0, 1) * 0.8)
    return speckle(img, 0.14, 202)


def tile_stone():
    img = flat(128, 128, 0x2f2a23)
    r = np.random.default_rng(210)
    for row in range(8):
        x = -int(r.integers(0, 14)) if row % 2 else 0
        start = x
        while x < 128 + start:
            w = int(r.integers(18, 34))
            if 128 + start - x - w < 12:
                w = 128 + start - x
            for off in (0, 128):
                stone_block(img, x + off, row * 16, x + off + w - 1, row * 16 + 15, 220 + row * 31 + x + 50, 0x746e60)
            x += w
    img *= (0.68 + 0.5 * noise(128, 128, 3, 4, 211))[..., None]
    return img


def tile_brick():
    img = bricks(128, 128, 230)
    img *= (0.68 + 0.5 * noise(128, 128, 3, 4, 231))[..., None]
    return img


TILES = {"brick": tile_brick(), "stone": tile_stone(), "concrete": tile_concrete(), "timber": boards(64, 64, 240, "x", 5, nails=False), "iron": paint_iron(64, 64, 250)}

# ---------------------------------------------------------------- modelling (x right, y up, z towards the viewer; inches)

bpy.ops.wm.read_factory_settings(use_empty=True)
SCRATCH = Path(tempfile.mkdtemp())


def material(name, picture):
    path = SCRATCH / f"{name}.png"
    Image.fromarray((posterise(picture) * 255).round().astype(np.uint8)).save(path, optimize=True)
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    tex = m.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(str(path))
    tex.interpolation = "Closest"
    shader = m.node_tree.nodes["Principled BSDF"]
    shader.inputs["Roughness"].default_value = 1
    m.node_tree.links.new(tex.outputs["Color"], shader.inputs["Base Color"])
    return m


ATLAS_MATERIAL = material("atlas", atlas.img)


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
    f.node(name.replace("storey", "far"))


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


def rough_patch(name, seed):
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
            uv = [atlas.uv("scree", v[0] / 2 + 0.5, 0.5 - v[2] / 2) for v in q]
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
for name, picture in TILES.items():
    p = Piece()
    p.face([(0, 0, 0), (0.01, 0, 0), (0.01, 0.01, 0), (0, 0.01, 0)], [(0, 0), (1, 0), (1, 1), (0, 1)])
    p.node(f"tile_{name}", material(name, picture))

OUT.parent.mkdir(parents=True, exist_ok=True)
bpy.ops.export_scene.gltf(filepath=str(OUT), export_format="GLB", export_yup=True, export_apply=True, export_animations=False, export_vertex_color="ACTIVE", export_all_vertex_colors=False, export_image_format="AUTO", export_materials="EXPORT")
print(f"KIT written: {OUT} {OUT.stat().st_size / 1024:.0f} KB")
if "--atlas" in sys.argv or len(sys.argv) > 2:
    Image.open(SCRATCH / "atlas.png").save(sys.argv[2])
