#!/usr/bin/env python3
"""Verify the stored VisualDemo evidence, not the renderer or image quality."""
import argparse
import hashlib
import math
from pathlib import Path
import re
import struct
import sys
import zlib


NAMES = ("medium-before", "medium-after", "close-before", "close-after")
PNG = b"\x89PNG\r\n\x1a\n"
MAX_PNG = 64 * 1024 * 1024
MAX_INFLATED = 128 * 1024 * 1024
DEPTHS = {0: (1, 2, 4, 8, 16), 2: (8, 16), 3: (1, 2, 4, 8), 4: (8, 16), 6: (8, 16)}
NUM = r"([-+]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][-+]?\d+)?)"


def vector(n):
    return r"\(\s*" + r"\s*,\s*".join([NUM] * n) + r"\s*\)"


POSE = re.compile(r"(" + "|".join(NAMES) + r")\s+" + vector(3) + r"\s+" +
                  vector(4) + r"\s+" + NUM + r"\s*°")


ADAM7 = ((0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4),
         (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2))


def row_layout(w, h, color, depth, interlace):
    """Return (row count, filtered row length) for nonempty PNG passes."""
    bpp = {0: 1, 2: 3, 3: 1, 4: 2, 6: 4}[color] * depth
    layout = []
    for x, y, dx, dy in ADAM7 if interlace else ((0, 0, 1, 1),):
        if x < w and y < h:
            row_pixels = (w - x + dx - 1) // dx
            layout.append(((h - y + dy - 1) // dy, 1 + (row_pixels * bpp + 7) // 8))
    return layout


def row_digest(path, chunks, layout):
    expected = sum(rows * stride for rows, stride in layout)
    if expected > MAX_INFLATED:
        raise ValueError(f"{path.name}: inflated PNG exceeds 128 MiB")
    inflater = zlib.decompressobj()
    raw = bytearray()
    try:
        for chunk in chunks:
            raw.extend(inflater.decompress(chunk, expected + 1 - len(raw)))
            if len(raw) > expected or inflater.unused_data or inflater.unconsumed_tail:
                raise ValueError(f"{path.name}: excess image data")
    except zlib.error as exc:
        raise ValueError(f"{path.name}: invalid IDAT zlib stream") from exc
    if not inflater.eof or len(raw) != expected:
        raise ValueError(f"{path.name}: incomplete IDAT image data")
    pos = 0
    for rows, stride in layout:
        end = pos + rows * stride
        if max(raw[pos:end:stride]) > 4:
            raise ValueError(f"{path.name}: invalid PNG row filter")
        pos = end
    return hashlib.sha256(raw).digest()


def png_info(path):
    """Validate PNG container, zlib stream and filtered rows; do not unfilter pixels."""
    if path.stat().st_size > MAX_PNG:
        raise ValueError(f"{path.name}: exceeds 64 MiB limit")
    data = path.read_bytes()
    if not data.startswith(PNG):
        raise ValueError(f"{path.name}: invalid PNG signature")
    pos = len(PNG)
    size = None
    chunks = []
    layout = []
    saw_idat = ended_idat = False
    while pos + 12 <= len(data):
        length, kind = struct.unpack_from(">I4s", data, pos)
        end = pos + 8 + length
        if end + 4 > len(data):
            raise ValueError(f"{path.name}: truncated {kind!r}")
        chunk = memoryview(data)[pos + 8:end]
        crc, = struct.unpack_from(">I", data, end)
        if zlib.crc32(chunk, zlib.crc32(kind)) != crc:
            raise ValueError(f"{path.name}: CRC mismatch in {kind!r}")
        pos = end + 4
        if size is None and kind != b"IHDR":
            raise ValueError(f"{path.name}: first chunk must be IHDR")
        if kind == b"IHDR":
            if size is not None or length != 13:
                raise ValueError(f"{path.name}: invalid IHDR")
            w, h, depth, color, comp, filt, interlace = struct.unpack(">IIBBBBB", chunk)
            if (not 0 < w < 2**31 or not 0 < h < 2**31 or
                    depth not in DEPTHS.get(color, ()) or comp or filt or interlace > 1):
                raise ValueError(f"{path.name}: invalid IHDR fields")
            size = w, h
            layout = row_layout(w, h, color, depth, interlace)
        elif kind == b"IDAT":
            if ended_idat:
                raise ValueError(f"{path.name}: nonconsecutive IDAT chunks")
            saw_idat = True
            chunks.append(chunk)
        elif kind == b"IEND":
            if length or pos != len(data) or not saw_idat:
                raise ValueError(f"{path.name}: invalid IEND or no IDAT data")
            return size, row_digest(path, chunks, layout)
        elif saw_idat:
            ended_idat = True
    raise ValueError(f"{path.name}: missing or truncated IEND")


def check_log(path):
    poses = {}
    passed = False
    with path.open(encoding="utf-8-sig") as file:
        for line_num, line in enumerate(file, 1):
            # Unity log lines may include timestamps or platform prefixes.
            match = re.search(r"\bKV-VISUAL\s+(.+)", line)
            if not match:
                continue
            entry = match[1].strip()
            tag = entry.split()[0] if entry else ""
            if tag.lower().startswith("fail"):
                raise ValueError(f"log:{line_num}: {entry}")
            if tag == "PASS":
                if entry != "PASS 4/4" or passed or set(poses) != set(NAMES):
                    raise ValueError(f"log:{line_num}: premature, invalid or duplicate PASS")
                passed = True
            elif tag.startswith(("medium-", "close-")):
                rec = POSE.fullmatch(entry)
                if not rec or tag in poses or passed:
                    raise ValueError(f"log:{line_num}: invalid or duplicate camera record: {tag}")
                pose = tuple(float(n) for n in rec.groups()[1:])
                if not all(map(math.isfinite, pose)) or not 0 < pose[-1] < 180:
                    raise ValueError(f"log:{line_num}: invalid camera values")
                poses[tag] = pose
    missing = [name for name in NAMES if name not in poses]
    if missing:
        raise ValueError("log: missing camera records: " + ", ".join(missing))
    if not passed:
        raise ValueError("log: missing KV-VISUAL PASS 4/4")
    for view in ("medium", "close"):
        if poses[view + "-before"] != poses[view + "-after"]:
            raise ValueError(f"log: {view} camera position, rotation or FOV differs")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("capture_dir", nargs="?", type=Path)
    parser.add_argument("--frames", type=Path, help="alternative to positional capture_dir")
    parser.add_argument("--log", required=True, type=Path, help="Unity player.log (UTF-8)")
    args = parser.parse_args()
    if (args.capture_dir is None) == (args.frames is None):
        parser.error("specify either capture_dir or --frames DIR, not both")
    directory = args.frames or args.capture_dir
    try:
        frames = {name: png_info(directory / (name + ".png")) for name in NAMES}
        dims = {size for size, _ in frames.values()}
        if len(dims) != 1:
            raise ValueError("PNG dimensions differ")
        for view in ("medium", "close"):
            if frames[view + "-before"][1] == frames[view + "-after"][1]:
                raise ValueError(f"{view}: identical inflated PNG scanlines")
        check_log(args.log)
    except (OSError, ValueError) as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 1
    w, h = dims.pop()
    print(f"OK: 4 PNG containers ({w}x{h}), distinct inflated scanlines per pair, "
          "matching logged cameras and PASS 4/4; GPU/FPS not verified")
    return 0


if __name__ == "__main__":
    sys.exit(main())
