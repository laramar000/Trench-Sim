#!/usr/bin/env python3
"""Web art (docs/web.md, P6): copies client/assets to <out> for the page, with every figure's PNG textures re-encoded as
lossless WebP (EXT_texture_webp). Lossless: not one pixel changes, the files are about half the size. The Godot client keeps
using client/assets as it is; nothing in the repository is rewritten. Run again, it only makes what has changed.

    python3 tools/web/optimise_assets.py <out-dir>
"""
import hashlib
import io
import json
import multiprocessing
import struct
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "client" / "assets"


def read_glb(data: bytes):
    magic, version, _length = struct.unpack("<4sII", data[:12])
    if magic != b"glTF" or version != 2:
        raise ValueError("not a glTF 2 binary")
    offset, doc, blob = 12, None, b""
    while offset < len(data):
        size, kind = struct.unpack("<I4s", data[offset:offset + 8])
        body = data[offset + 8:offset + 8 + size]
        if kind == b"JSON":
            doc = json.loads(body)
        elif kind == b"BIN\x00":
            blob = body
        offset += 8 + size
    return doc, blob


def write_glb(doc, blob: bytes) -> bytes:
    text = json.dumps(doc, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    blob += b"\x00" * (-len(blob) % 4)
    total = 12 + 8 + len(text) + 8 + len(blob)
    return (struct.pack("<4sII", b"glTF", 2, total) + struct.pack("<I4s", len(text), b"JSON") + text
            + struct.pack("<I4s", len(blob), b"BIN\x00") + blob)


def to_webp(png: bytes) -> bytes:
    image = Image.open(io.BytesIO(png))
    image.load()
    out = io.BytesIO()
    image.save(out, "WEBP", lossless=True, quality=100, method=6, exact=True)
    packed = out.getvalue()
    # Lossless means exactly the same pixels; check, and keep the PNG if it is not smaller.
    again = Image.open(io.BytesIO(packed))
    if again.convert("RGBA").tobytes() != image.convert("RGBA").tobytes():
        raise ValueError("WebP did not round-trip")
    return packed if len(packed) < len(png) else b""


def repack(data: bytes) -> bytes:
    doc, blob = read_glb(data)
    images = doc.get("images", [])
    if not images:
        return data
    changed = False
    replaced: dict[int, bytes] = {}
    for index, image in enumerate(images):
        if image.get("mimeType") != "image/png" or "bufferView" not in image:
            continue
        view = doc["bufferViews"][image["bufferView"]]
        start = view.get("byteOffset", 0)
        packed = to_webp(blob[start:start + view["byteLength"]])
        if packed:
            replaced[image["bufferView"]] = packed
            image["mimeType"] = "image/webp"
            changed = True
    if not changed:
        return data
    # Every texture that used a PNG now names its WebP image through the extension (required: there is no fallback).
    webp = {i for i, image in enumerate(images) if image.get("mimeType") == "image/webp"}
    for texture in doc.get("textures", []):
        source = texture.get("source")
        if source in webp:
            texture.setdefault("extensions", {})["EXT_texture_webp"] = {"source": source}
            del texture["source"]
    for name in ("extensionsUsed", "extensionsRequired"):
        names = doc.setdefault(name, [])
        if "EXT_texture_webp" not in names:
            names.append("EXT_texture_webp")
    # A new binary chunk: every buffer view in order, 4-byte aligned, the images' views swapped for the WebP bytes.
    out = bytearray()
    for index, view in enumerate(doc["bufferViews"]):
        start = view.get("byteOffset", 0)
        body = replaced.get(index, blob[start:start + view["byteLength"]])
        out += b"\x00" * (-len(out) % 4)
        view["byteOffset"] = len(out)
        view["byteLength"] = len(body)
        out += body
    doc["buffers"][0]["byteLength"] = len(out)
    return write_glb(doc, bytes(out))


def make(job: tuple[Path, Path]) -> tuple[int, int, str]:
    path, target = job
    target.parent.mkdir(parents=True, exist_ok=True)
    data = path.read_bytes()
    before, problem = len(data), ""
    if path.suffix == ".glb":
        try:
            data = repack(data)
        except (ValueError, KeyError) as error:
            problem = f"kept as it is: {path.name}: {error}"
    target.write_bytes(data)
    return before, len(data), problem


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    out = Path(sys.argv[1]).resolve()
    # What each file in <out> was made from: only new and changed art is made again, and art that is gone goes.
    record = out / ".sources.json"
    known = json.loads(record.read_text()) if record.exists() else {}
    sources = {p.relative_to(SOURCE).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(SOURCE.rglob("*")) if p.is_file()}
    if out.exists():
        for old in out.rglob("*"):
            if old.is_file() and old != record and old.relative_to(out).as_posix() not in sources:
                old.unlink()
    jobs = [(SOURCE / name, out / name) for name, made in sources.items() if known.get(name) != made or not (out / name).exists()]
    before = after = 0
    with multiprocessing.Pool() as pool:
        for was, now, problem in pool.imap_unordered(make, jobs):
            before += was
            after += now
            if problem:
                print(problem)
    out.mkdir(parents=True, exist_ok=True)
    record.write_text(json.dumps(sources, indent=0))
    print(f"art: {len(jobs)} of {len(sources)} files made, {before / 1048576:.1f} MiB -> {after / 1048576:.1f} MiB")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
