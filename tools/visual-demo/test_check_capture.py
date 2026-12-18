"""Black-box checks for the standalone courtyard capture validator (stdlib only)."""
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import unittest
import zlib


CHECKER = Path(__file__).with_name("check_capture.py").resolve()
NAMES = ("medium-before", "medium-after", "close-before", "close-after")
VIEWS = ("(-1.02, 1.59, -2.24) (0.13859, 0.20989, -0.03007, 0.96739)",
         "(0.96, 1.09, -0.81) (0.24584, -0.27027, 0.07159, 0.92811)")
POSES = tuple(f"KV-VISUAL {name} {VIEWS[i // 2]} 62.2°" for i, name in enumerate(NAMES))
PASS = "KV-VISUAL PASS 4/4"


def chunk(kind, data):
    return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))


def png(seed, width=3, height=2, level=6, invalid_stream=False):
    # Filter byte 0 precedes each row of 8-bit RGB pixels.
    rows = b"".join(b"\0" + bytes((seed + 11 * x + 23 * y) % 256 for x in range(width * 3))
                    for y in range(height))
    header = struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0)
    stream = b"invalid zlib stream" if invalid_stream else zlib.compress(rows, level)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) +
            chunk(b"IDAT", stream) + chunk(b"IEND", b""))


class CaptureCLI(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.frames = self.root / "frames"
        self.frames.mkdir()
        self.log = self.root / "player.log"
        for i, name in enumerate(NAMES):
            self.frame(name).write_bytes(png(i * 40))
        self.write_log([*POSES, PASS])

    def frame(self, name):
        return self.frames / f"{name}.png"

    def write_log(self, lines):
        self.log.write_text("\n".join(lines) + "\n", encoding="utf-8")

    def invoke(self, expected, *args):
        if not args:
            args = ("--frames", str(self.frames))
        p = subprocess.run([sys.executable, str(CHECKER), *args, "--log", str(self.log)], capture_output=True,
                           encoding="utf-8", timeout=10)
        self.assertEqual(p.returncode, expected, p.stdout + p.stderr)
        if expected == 0:
            self.assertTrue(p.stdout.startswith("OK:"), p.stdout)
            self.assertIn("GPU/FPS not verified", p.stdout)
        elif expected == 1:
            self.assertTrue(p.stderr.startswith("ERROR:"), p.stderr)

    def test_valid(self):
        self.invoke(0)

    def test_positional_directory(self):
        self.invoke(0, str(self.frames))

    def test_two_directories_is_usage_error(self):
        self.invoke(2, str(self.frames), "--frames", str(self.frames))

    def test_missing_frame(self):
        self.frame("close-after").unlink()
        self.invoke(1)

    def test_bad_crc_and_truncated_image(self):
        path = self.frame("close-after")
        good = path.read_bytes()
        bad_crc = bytearray(good)
        bad_crc[-1] ^= 1  # IEND CRC
        for tag, image in (("bad CRC", bad_crc), ("incomplete IEND", good[:-3])):
            with self.subTest(tag):
                path.write_bytes(image)
                self.invoke(1)

    def test_invalid_stream_even_with_correct_crc(self):
        self.frame("close-after").write_bytes(png(120, invalid_stream=True))
        self.invoke(1)

    def test_different_compression_same_scanlines(self):
        coarse = png(80, level=0)
        compact = png(80, level=9)
        self.assertNotEqual(coarse, compact)
        self.frame("close-before").write_bytes(coarse)
        self.frame("close-after").write_bytes(compact)
        self.invoke(1)

    def test_frame_dimensions_must_match(self):
        self.frame("medium-after").write_bytes(png(40, width=4))
        self.invoke(1)

    def test_identical_pair_is_not_a_comparison(self):
        self.frame("close-after").write_bytes(self.frame("close-before").read_bytes())
        self.invoke(1)

    def test_camera_must_match_within_pair(self):
        for old, new in (("-1.02", "-1.52"), ("0.13859", "0.33859"), ("62.2°", "72.2°")):
            with self.subTest(field=old):
                changed = list(POSES)
                changed[1] = changed[1].replace(old, new)
                self.write_log([*changed, PASS])
                self.invoke(1)

    def test_exactly_one_line_per_view(self):
        for tag, lines in (("missing", POSES[:-1]), ("duplicate", (*POSES, POSES[0]))):
            with self.subTest(tag):
                self.write_log([*lines, PASS])
                self.invoke(1)

    def test_exactly_one_complete_pass(self):
        for tag, tail in (("missing", []), ("wrong count", ["KV-VISUAL PASS 3/4"]),
                          ("duplicate", [PASS, PASS]), ("contradictory status", ["KV-VISUAL FAIL", PASS])):
            with self.subTest(tag):
                self.write_log([*POSES, *tail])
                self.invoke(1)


if __name__ == "__main__":
    unittest.main()
