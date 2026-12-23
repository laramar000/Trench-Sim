#!/usr/bin/env python3
"""Makes figure files smaller without changing one pixel: each PNG inside is written again as small as it goes. Blender's
own PNGs of these dithered, few-coloured textures are two to three times larger than they need be (PNG's row filters,
which it always uses, spoil the dither's repeats).

    python3 tools/art/pack_glb.py <file.glb> ...
"""
import io
import struct
import sys
import zlib
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "web"))
from optimise_assets import read_glb, write_glb  # noqa: E402


def smaller(png: bytes) -> bytes:
    image = Image.open(io.BytesIO(png)).convert("RGBA")
    px = np.asarray(image)
    if (px[..., 3] == 255).all():
        px = px[..., :3]
    h, w, channels = px.shape
    rows = np.pad(px.reshape(h, -1), ((0, 0), (1, 0))).tobytes()   # a 0 before each row: no filter
    chunk = lambda kind, body: struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))
    made = (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2 if channels == 3 else 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b""))
    if Image.open(io.BytesIO(made)).convert("RGBA").tobytes() != image.tobytes():
        raise ValueError("a PNG did not round-trip")
    return min(png, made, key=len)


def pack(data: bytes) -> bytes:
    doc, blob = read_glb(data)
    pictures = {image["bufferView"] for image in doc.get("images", []) if image.get("mimeType") == "image/png"}
    out = bytearray()
    for index, view in enumerate(doc["bufferViews"]):
        start = view.get("byteOffset", 0)
        body = blob[start:start + view["byteLength"]]
        if index in pictures:
            body = smaller(body)
        out += b"\x00" * (-len(out) % 4)
        view["byteOffset"], view["byteLength"] = len(out), len(body)
        out += body
    doc["buffers"][0]["byteLength"] = len(out)
    return write_glb(doc, bytes(out))


if __name__ == "__main__":
    for name in sys.argv[1:]:
        path = Path(name)
        before = path.read_bytes()
        after = pack(before)
        if len(after) < len(before):
            path.write_bytes(after)
        print(f"{path.name}: {len(before) / 1e6:.1f} -> {min(len(after), len(before)) / 1e6:.1f} MB")
