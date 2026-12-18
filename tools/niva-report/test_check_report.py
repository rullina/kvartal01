"""Black-box tests for the standalone NivaPilotSmoke report (synthetic data only)."""
import functools
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import unittest
import zlib


CHECKER = Path(__file__).with_name("check_report.py").resolve()
SHA = "0123456789abcdef0123456789abcdef01234567"
OTHER = "b" * 40
WIDTH, HEIGHT = 640, 360
SAMPLES = (WIDTH * HEIGHT + 16) // 17


def chunk(name, data):
    return struct.pack(">I", len(data)) + name + data + struct.pack(">I", zlib.crc32(name + data))


@functools.lru_cache(maxsize=8)
def frame(tint, width=WIDTH, height=HEIGHT, broken=False):
    # 32 quantized color buckets. Both views differ; neither contains magenta.
    row = bytes(channel for x in range(width)
                for channel in (16 * (x % 16), 64 + 16 * ((x // 16) % 2), tint))
    scanlines = (b"\0" + row) * height
    stream = b"invalid zlib stream" if broken else zlib.compress(scanlines)
    header = struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) +
            chunk(b"IDAT", stream) + chunk(b"IEND", b""))


def capture(name):
    return [f"OK rendered frame {name}",
            f"FRAME {name} {WIDTH}x{HEIGHT} color_buckets=32 magenta=0/{SAMPLES}",
            f"OK nonblank frame without widespread missing shaders {name}"]


# Exact event order from NivaPilotSmoke.cs at 1603141. Values below are a
# fixture, not a Unity run. The left angle is not printed as a PASS field.
EVENTS = [
    f"START sha={SHA} Unity=6000.3.30f1 OS=Windows Server 2022 renderer=Test renderer API=Direct3D 11",
    "OK start beside driver door",
    "OK standalone pilot walker found",
    "OK cannot enter through passenger side",
    "OK seat, exterior camera and four wheel contacts",
    "OK forward acceleration and displacement",
    *capture("exterior.png"),
    "OK cabin view and exit blocked while driving",
    *capture("cabin.png"),
    "OK visible scale markings tachometer=12 speedometer=15",
    "OK right input turns chassis right",
    "OK brake to a stop and return to exterior",
    "OK exit on foot and vehicle remains parked",
    "OK can re-enter the parked vehicle",
    "OK forward speed for left-turn test",
    "OK left input turns chassis left",
    f"PASS sha={SHA} travel_m=25.54 pre_brake_mps=7.20 heading_deg=17.8",
]


class NivaReportCLI(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.log = self.root / "player.log"
        for name, tint in (("exterior.png", 96), ("cabin.png", 112)):
            (self.root / name).write_bytes(frame(tint))
        self.write_events(EVENTS)

    def write_events(self, events):
        rows = ["Unity player: synthetic test fixture", *("KV-NIVA " + e for e in events)]
        self.log.write_text("\n".join(rows) + "\n", encoding="utf-8")

    def invoke(self, expected, sha=SHA):
        cmd = [sys.executable, str(CHECKER), str(self.root), "--sha", sha]
        p = subprocess.run(cmd, capture_output=True, encoding="utf-8", timeout=10)
        self.assertEqual(p.returncode, expected, p.stdout + p.stderr)
        if expected == 0:
            self.assertTrue(p.stdout.startswith("OK:"), p.stdout)
            self.assertIn("GPU/FPS not verified", p.stdout)
        elif expected == 1:
            self.assertTrue(p.stderr.startswith("ERROR:"), p.stderr)

    def test_complete_ordered_report(self):
        self.invoke(0)

    def test_sha_must_be_full_hex(self):
        self.invoke(2, SHA[:7])

    def test_requested_sha_must_match(self):
        self.invoke(1, OTHER)

    def test_each_endpoint_must_match_sha(self):
        for i in (0, -1):
            with self.subTest(index=i):
                events = EVENTS.copy()
                events[i] = events[i].replace(SHA, OTHER)
                self.write_events(events)
                self.invoke(1)

    def test_start_pass_missing_or_duplicated(self):
        for tag, events in (("no start", EVENTS[1:]), ("no pass", EVENTS[:-1]),
                            ("two starts", [EVENTS[0], *EVENTS]),
                            ("two passes", [*EVENTS, EVENTS[-1]])):
            with self.subTest(tag):
                self.write_events(events)
                self.invoke(1)

    def test_fail_cannot_coexist_with_pass(self):
        self.write_events([*EVENTS[:-1], "FAIL cannot enter through passenger side", EVENTS[-1]])
        self.invoke(1)

    def test_required_steps_missing_or_duplicated(self):
        for step in ("OK cannot enter through passenger side", "OK left input turns chassis left",
                     "OK rendered frame cabin.png", capture("exterior.png")[1]):
            i = EVENTS.index(step)
            for tag, add in (("missing", []), ("duplicate", [step, step])):
                with self.subTest(step=step, mutation=tag):
                    self.write_events(EVENTS[:i] + add + EVENTS[i + 1:])
                    self.invoke(1)

    def test_events_out_of_order(self):
        events = EVENTS.copy()
        i = events.index("OK left input turns chassis left")
        events[i-1], events[i] = events[i], events[i-1]
        self.write_events(events)
        self.invoke(1)

    def test_impossible_report_metrics(self):
        for old, new in (("heading_deg=17.8", "heading_deg=7.9"),
                         ("heading_deg=17.8", "heading_deg=-17.8"),
                         ("pre_brake_mps=7.20", "pre_brake_mps=-1.00"),
                         ("travel_m=25.54", "travel_m=nan"),
                         ("color_buckets=32", "color_buckets=29"),
                         (f"magenta=0/{SAMPLES}", f"magenta=0/{SAMPLES-1}"),
                         (f"magenta=0/{SAMPLES}", f"magenta=136/{SAMPLES}"),
                         ("tachometer=12", "tachometer=7")):
            with self.subTest(change=new):
                self.write_events([e.replace(old, new) for e in EVENTS])
                self.invoke(1)

    def test_pass_angle_was_rounded_after_the_drive_check(self):
        self.write_events([e.replace("heading_deg=17.8", "heading_deg=8.0") for e in EVENTS])
        self.invoke(0)

    def test_missing_log_or_images(self):
        for name in ("player.log", "exterior.png", "cabin.png"):
            with self.subTest(file=name):
                path = self.root / name
                original = path.read_bytes()
                path.unlink()
                try:
                    self.invoke(1)
                finally:
                    path.write_bytes(original)

    def test_invalid_images(self):
        path = self.root / "cabin.png"
        good = path.read_bytes()
        bad_crc = good[:-1] + bytes([good[-1] ^ 1])
        for tag, data in (("bad CRC", bad_crc), ("truncated", good[:-3]),
                          ("bad compressed data", frame(112, broken=True)),
                          ("IHDR does not match FRAME", frame(112, width=WIDTH + 1))):
            with self.subTest(tag):
                path.write_bytes(data)
                self.invoke(1)


if __name__ == "__main__":
    unittest.main()
