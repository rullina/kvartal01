#!/usr/bin/env python3
"""Check an extracted, standalone NivaPilotSmoke report without launching Unity."""
import argparse
from pathlib import Path
import re
import struct
import sys
import zlib


PNG = b"\x89PNG\r\n\x1a\n"
MAX_PNG = 64 * 1024 * 1024
MAX_INFLATED = 128 * 1024 * 1024
DEPTHS = {0: (1, 2, 4, 8, 16), 2: (8, 16), 3: (1, 2, 4, 8), 4: (8, 16), 6: (8, 16)}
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


def check_rows(path, chunks, layout):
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
            check_rows(path, chunks, layout)
            return size
        elif saw_idat:
            ended_idat = True
    raise ValueError(f"{path.name}: missing or truncated IEND")


SHA = r"[0-9a-fA-F]{40}"
START = re.compile(r"START sha=(" + SHA + r")(?:\s+.*)?")
FRAME = re.compile(r"FRAME (exterior\.png|cabin\.png) (\d+)x(\d+) "
                   r"color_buckets=(\d+) magenta=(\d+)/(\d+)")
DIALS = re.compile(r"OK visible scale markings tachometer=(\d+) speedometer=(\d+)")
PASS = re.compile(r"PASS sha=(" + SHA + r") travel_m=(\d+\.\d{2}) "
                  r"pre_brake_mps=(\d+\.\d{2}) heading_deg=(\d+\.\d)")
# Order emitted by NivaPilotSmoke.Start / Capture on revision 1603141.
EVENTS = (
    "START",
    "OK start beside driver door",
    "OK standalone pilot walker found",
    "OK cannot enter through passenger side",
    "OK seat, exterior camera and four wheel contacts",
    "OK forward acceleration and displacement",
    "OK rendered frame exterior.png",
    "FRAME exterior.png",
    "OK nonblank frame without widespread missing shaders exterior.png",
    "OK cabin view and exit blocked while driving",
    "OK rendered frame cabin.png",
    "FRAME cabin.png",
    "OK nonblank frame without widespread missing shaders cabin.png",
    "DIALS",
    "OK right input turns chassis right",
    "OK brake to a stop and return to exterior",
    "OK exit on foot and vehicle remains parked",
    "OK can re-enter the parked vehicle",
    "OK forward speed for left-turn test",
    "OK left input turns chassis left",
    "PASS",
)


def sha_argument(value):
    if not re.fullmatch(SHA, value):
        raise argparse.ArgumentTypeError("expected exactly 40 hexadecimal digits")
    return value.lower()


def valid_event(kind, line, sha, sizes):
    if kind == "START":
        m = START.fullmatch(line)
        return bool(m and m[1].lower() == sha)
    if kind.startswith("FRAME "):
        m = FRAME.fullmatch(line)
        if not m or kind != "FRAME " + m[1]:
            return False
        w, h, buckets, pink, samples = map(int, m.groups()[1:])
        return (sizes[m[1]] == (w, h) and w >= 640 and h >= 360
                and samples == (w * h + 16) // 17
                and 30 <= buckets <= min(samples, 4096) and pink * 100 < samples)
    if kind == "DIALS":
        m = DIALS.fullmatch(line)
        w, h = sizes["cabin.png"]
        return bool(m and all(8 <= int(count) <= w * h for count in m.groups()))
    if kind == "PASS":
        m = PASS.fullmatch(line)
        if not m or m[1].lower() != sha:
            return False
        # F2 travel/speed are later measurements, not the >2 acceleration sample.
        # F1 rounds a signed turn just above 8 degrees to the string "8.0".
        distance, speed, turn = map(float, m.groups()[1:])
        return (distance < float("inf") and speed < float("inf") and 8.0 <= turn <= 180.0)
    return line == kind


def check(directory, sha):
    sizes = {name: png_info(directory / name) for name in ("exterior.png", "cabin.png")}
    pos = 0
    with (directory / "player.log").open(encoding="utf-8-sig") as file:
        for number, line in enumerate(file, 1):
            # Other Unity/graphics diagnostics are not smoke-test evidence.
            match = re.search(r"\bKV-NIVA\s+(.+)", line)
            if not match:
                continue
            entry = match[1].strip()
            if entry.upper().startswith("FAIL"):
                raise ValueError(f"player.log:{number}: {entry[:180]}")
            if pos == len(EVENTS):
                raise ValueError(f"player.log:{number}: extra KV-NIVA event after PASS")
            step = EVENTS[pos]
            if not valid_event(step, entry, sha, sizes):
                raise ValueError(f"player.log:{number}: expected valid {step}; got {entry[:180]}")
            pos += 1
    if pos != len(EVENTS):
        raise ValueError(f"player.log: incomplete report; missing {EVENTS[pos]}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("report_dir", type=Path, help="directory with player.log and both PNGs")
    parser.add_argument("--sha", required=True, type=sha_argument, help="expected full build SHA")
    args = parser.parse_args()
    try:
        check(args.report_dir, args.sha)
    except (OSError, ValueError) as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 1
    print(f"OK: standalone NivaPilot report for {args.sha}; both PNGs, "
          "logged frame metrics, ordered door/steering checks and PASS; GPU/FPS not verified")
    return 0


if __name__ == "__main__":
    sys.exit(main())
