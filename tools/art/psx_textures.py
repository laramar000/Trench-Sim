#!/usr/bin/env python3
"""The low-resolution PSX look for the textures of every finished unit figure (docs/art-pipeline.md, "Low-resolution
pass"). Textures and samplers only: no mesh, skeleton or UV changes. Each PNG inside has its painted texels spread into
the unused black round them, is shrunk by averaging, dithered to 128 colours of its own where
that changes no colour noticeably, its alpha kept as it is (0.5 marks glowing texels), and the samplers set to nearest. Terrain and scenery are not touched.

The scale is chosen per file, so everything ends up with about the same texels to an inch as drawn (TARGET: what the
Hell Knight had at 0.18, the look the owner approved). A figure that needs its own has it in SCALES. It never enlarges,
a picture already tiny (a swatch) stays as it is, and a file it has done is marked and skipped, so running it again
changes nothing. A rebuild by make_figures.py or make_dragon.py writes an unmarked file: run this again after one. To redo
a done file at another scale, start again from the full-size one in git with --from.

    python3 tools/art/psx_textures.py                                # every figure file
    python3 tools/art/psx_textures.py <file.glb> ...                 # these ones, rewritten in place (weapons too)
    python3 tools/art/psx_textures.py <file.glb>=0.2 ...             # at a scale of its own, this once
    python3 tools/art/psx_textures.py --from 6bd6dc6 <file.glb> ...  # from that commit's full-size file
"""
import io
import json
import math
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).resolve().parent))
from pack_glb import pack, read_glb, write_glb  # noqa: E402

ASSETS = Path(__file__).resolve().parents[2] / "client" / "assets"
TARGET = 114     # texels to an inch of the figure as drawn
COLOURS = 128
FAR = 20       # the furthest a texel's channel may be moved by the palette (of 255)
SWATCH = 64    # pictures this small are left as they are, and none is shrunk below it
MARK = "psxTexels"
NEAREST = 9728
# A figure's own scale in place of TARGET's: these lose their painted detail at the usual one (about 1.5 times it).
SCALES = {"goetic-warlock.glb": 0.16, "war-prophet.glb": 0.164, "brand-sworn-heavy-infantry.glb": 0.155,
          "lieutenant.glb": 0.16, "blind-marksman.glb": 0.143, "blind-marksman-bare.glb": 0.144,
          "heretic-priest.glb": 0.169, "sin-eater.glb": 0.184, "stigmatic-nun.glb": 0.16, "witchburner.glb": 0.16, "janissary.glb": 0.14, "alchemical-lion.glb": 0.6, "plague-knight.glb": 0.19}
KINDS = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDTHS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}


def inches(path: Path, heights: dict) -> float:
    """Inches as drawn (the catalogue's measure) to one unit of the file."""
    if path.parent.name == "weapons" and path.name == "brazen-bull.glb":
        return 1.40        # (made twice a man's size for it: loadout.ts, `big`)
    if path.parent.name == "weapons":
        return 0.70        # modelled in metres; a man is drawn 0.70 inches to the metre (web/src/anim/regrip.ts)
    if path.name == "dragon.glb":
        return 1 / 1.3     # drawn about one unit to the board's inch, not enlarged by a third like the figures
    if path.name == "blind-marksman-bare.glb":
        return 1.0
    return heights[path.name] / 1.2   # a figure's file is 1.2 tall


def values(doc, blob, index):
    a = doc["accessors"][index]
    v = doc["bufferViews"][a["bufferView"]]
    kind, width = KINDS[a["componentType"]], WIDTHS[a["type"]]
    item = kind().itemsize * width
    start = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    stride = v.get("byteStride", item)
    raw = np.frombuffer(blob, np.uint8, (a["count"] - 1) * stride + item, start)
    rows = np.lib.stride_tricks.sliding_window_view(raw, item)[::stride]
    return np.frombuffer(rows.tobytes(), kind).reshape(a["count"], width)


def picture(doc, blob, image):
    v = doc["bufferViews"][image["bufferView"]]
    start = v.get("byteOffset", 0)
    return Image.open(io.BytesIO(blob[start:start + v["byteLength"]]))


def triangles(doc, blob, sizes):
    """Every textured triangle set: the picture it uses, its corners in the file and on the picture (in texels)."""
    for mesh in doc["meshes"]:
        for p in mesh["primitives"]:
            material = doc["materials"][p["material"]] if "material" in p else {}
            texture = material.get("pbrMetallicRoughness", {}).get("baseColorTexture")
            if texture is None:
                continue
            source = doc["textures"][texture["index"]]["source"]
            at = values(doc, blob, p["attributes"]["POSITION"]).astype(np.float64)
            uv = values(doc, blob, p["attributes"]["TEXCOORD_0"]).astype(np.float64) * sizes[source]
            tri = (values(doc, blob, p["indices"])[:, 0] if "indices" in p else np.arange(len(at))).reshape(-1, 3)
            yield source, at[tri], uv[tri]


def padded(picture_: Image.Image, corners: list, steps: int) -> Image.Image:
    """The painted texels spread into the unused black round them, so that a shrunk texel at an island's edge takes the
    island's colour and not the black."""
    used = Image.new("1", picture_.size)
    draw = ImageDraw.Draw(used)
    for triangle in corners:
        draw.polygon([tuple(c) for c in triangle], fill=1, outline=1)
    done = np.array(used)
    px = np.array(picture_)
    for _ in range(steps):
        was = done.copy()
        for axis, way in ((0, 1), (0, -1), (1, 1), (1, -1)):
            take = ~done & np.roll(was, way, axis)
            px[take] = np.roll(px, way, axis)[take]
            done |= take
    return Image.fromarray(px)


def fewer_colours(rgb: Image.Image) -> Image.Image:
    """Dithered to COLOURS colours, but no small patch of colour (a lens, a painted cross, a seat marking) is lost: a
    texel the palette would move too far keeps its own colour."""
    own = np.array(rgb)
    made = np.array(rgb.quantize(COLOURS, dither=Image.Dither.FLOYDSTEINBERG).convert("RGB"))
    far = np.abs(made.astype(np.int16) - own).max(axis=2) > FAR
    made[far] = own[far]
    return Image.fromarray(made)


def density(data: bytes, unit: float) -> float:
    """Texels to an inch: the texels the triangles cover over the surface they cover, at the drawn size."""
    doc, blob = read_glb(data)
    sizes = [picture(doc, blob, image).size for image in doc["images"]]
    texels = area = 0.0
    for _, at, uv in triangles(doc, blob, sizes):
        area += np.linalg.norm(np.cross(at[:, 1] - at[:, 0], at[:, 2] - at[:, 0]), axis=1).sum() / 2
        c, d = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
        texels += np.abs(c[:, 0] * d[:, 1] - c[:, 1] * d[:, 0]).sum() / 2
    return math.sqrt(texels / area) / unit


def shrink(data: bytes, scale: float) -> bytes:
    doc, blob = read_glb(data)
    doc["asset"].setdefault("extras", {})[MARK] = TARGET
    for sampler in doc.get("samplers", []):
        sampler["magFilter"] = sampler["minFilter"] = NEAREST
    sizes = [picture(doc, blob, image).size for image in doc["images"]]
    corners = [[] for _ in sizes]
    for source, _, uv in triangles(doc, blob, sizes):
        corners[source].extend(uv)
    new = {}
    for index, image in enumerate(doc["images"]):
        was = picture(doc, blob, image)
        if scale >= 1 or max(was.size) <= SWATCH:
            continue
        full = padded(was.convert("RGBA"), corners[index], math.ceil(2 / scale))
        size = tuple(max(min(SWATCH, side), round(side * scale)) for side in was.size)
        # colour is averaged (nearest left dark speckle); alpha is picked, so a glow texel stays exactly 0.5
        alpha = full.getchannel("A").resize(size, Image.NEAREST)
        small = fewer_colours(full.convert("RGB").resize(size, Image.BOX)).convert("RGBA")
        small.putalpha(alpha)
        out = io.BytesIO()
        small.save(out, "PNG", optimize=True)
        new[image["bufferView"]] = out.getvalue()
    out = bytearray()
    for index, view in enumerate(doc["bufferViews"]):
        start = view.get("byteOffset", 0)
        body = new.get(index, blob[start:start + view["byteLength"]])
        out += b"\x00" * (-len(out) % 4)
        view["byteOffset"], view["byteLength"] = len(out), len(body)
        out += body
    doc["buffers"][0]["byteLength"] = len(out)
    return pack(write_glb(doc, bytes(out)))


def main() -> int:
    heights = {Path(e["file"]).name: e["height"] for e in json.loads((ASSETS / "catalog.json").read_text())["entries"].values()
               if isinstance(e, dict) and "height" in e}
    names = sys.argv[1:]
    ref = None
    if names[:1] == ["--from"]:
        ref, names = names[1], names[2:]
    asked = {}
    for name in names:
        file, _, own = name.partition("=")
        asked[Path(file).resolve()] = float(own) if own else None
    total = [0, 0]
    for path, own in (asked or dict.fromkeys(sorted(ASSETS.glob("units/*.glb")))).items():
        data = (subprocess.check_output(["git", "-C", str(ASSETS), "show", f"{ref}:./{path.relative_to(ASSETS).as_posix()}"])
                if ref else path.read_bytes())
        total[0] += len(data)
        if MARK in read_glb(data)[0]["asset"].get("extras", {}):
            total[1] += len(data)
            print(f"{path.name}: done before, left as it is")
            continue
        unit = inches(path, heights)
        was = density(data, unit)
        scale = min(1.0, own or SCALES.get(path.name) or TARGET / was)
        made = shrink(data, scale)
        path.write_bytes(made)
        total[1] += len(made)
        print(f"{path.name}: scale {scale:.3f}, {was:.0f} -> {density(made, unit):.0f} texels an inch, "
              f"{len(data) / 1e6:.2f} -> {len(made) / 1e6:.2f} MB")
    print(f"all: {total[0] / 1e6:.1f} -> {total[1] / 1e6:.1f} MB")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
