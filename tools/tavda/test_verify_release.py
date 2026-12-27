"""Offline CLI tests. Payload bytes are opaque stand-ins, never playable packs."""

import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


HERE = Path(__file__).resolve().parent
CLI = HERE / "verify_release.py"
ASSETS = "Assets/StreamingAssets/"
LAND = (
    "grass_ground_diff_1k.jpg", "asphalt_02_diff_2k.jpg", "stony_dirt_path_diff_1k.jpg",
    "sandy_gravel_diff_1k.jpg", "rough_concrete_diff_1k.jpg",
)


def canonical(doc):
    return (json.dumps(doc, sort_keys=True, ensure_ascii=False, separators=(",", ":")) + "\n").encode()


def sha(data):
    return hashlib.sha256(data).hexdigest()


def release(folder, revision, *, move_ground=False):
    """Return (lock, root) for a privately staged two-cell, one-lot fixture."""
    root = folder / f"pack-{revision}"
    root.mkdir()
    lock = folder / f"lock-{revision}.json"
    sources = []

    def source(path, version=0):
        data = f"{path}@{version}".encode()
        blob = hashlib.sha1(f"blob {len(data)}\0".encode() + data).hexdigest()
        sources.append(dict(path=path, blob=blob, bytes=len(data), sha256=sha(data)))
        return data

    def payload(name, data):
        (root / name).write_bytes(data)
        return dict(file=name, size=len(data), sha=sha(data))

    source("ProjectSettings/ProjectVersion.txt")
    source("Packages/manifest.json")
    source("docs/Q02/row-inputs.json")
    source("docs/Q02/T06_SOURCE_CHECK.md")
    source("docs/District16/materials.json")
    source(ASSETS + "quarters/district.json")
    source(ASSETS + "Kirova/sites.json", revision)
    source(ASSETS + "Kirova/row.bytes", revision)
    cells = []
    for n in (1, 2):
        prefix = f"q{n:02}_"
        shift = int(n == 2 and move_ground)
        source(ASSETS + "quarters/" + prefix + "override.json", shift)
        cache = prefix + "ground.bytes"
        source(ASSETS + "quarters/" + cache, shift)
        module = dict(cache=cache, origin_world=[5 + shift, 0, 10*n - 5], triangles=1, vertices=3)
        cells.append(dict(id=f"Q{n:02}", bounds=[0, 10*n - 10, 10 + shift, 10*n], properties=[100+n],
                          preview=False, studyOnly=False, modules=[module], data=payload(f"Q{n:02}.kvt", b"cell")))
    lot = dict(feature=102, label="50", triangles=1, yaw_y_deg=45.0,
               origin_world=[5 + revision, 0, 15], data=payload("K102.kvt", f"lot-{revision}".encode()))
    notice = payload("TERRAIN_ATTRIBUTION.md", source("docs/District18/TERRAIN_ATTRIBUTION.md"))
    textures = [payload(name, source(ASSETS + "textures/" + name)) for name in LAND]
    doc = dict(
        format=2, gameBase="1b298e6a95f1ab893800a23f08ecf8329a29c399", map=str(revision)*40,
        unity="6000.3.30f1", urp="17.3.0",
        coordinates="Local Unity metres. X east, Y up, Z south. H=44+Y. Apply each origin once. Native winding.",
        variant="Q01 exterior, mixed-date Kirova Q2P1 row, base quarters elsewhere. No detached interiors or historical swaps.",
        attribution="Map data © OpenStreetMap contributors, ODbL 1.0. https://www.openstreetmap.org/copyright",
        rights="Personal local game only. Keep terrain notices. No redistribution of game packages or source caches.",
        anchors=dict(entrance=1, footway=2, gate=3, kirova=4, school=5, street=6),
        dates=dict(historicalSwaps="Excluded", interiors="Excluded", kirova="Mixed", schoolReference="2024-09-20"),
        cells=cells, lots=[lot], notice=notice, textures=textures,
        terrain=payload("district.kvt", b"shifted" if move_ground else b"ground"),
        floor=payload("floor.kvt", b"floor"),
        sources=sorted(sources, key=lambda record: record["path"]),
    )
    if move_ground:
        doc["rights"] += " Review before local use."
        doc["attribution"] += " Synthetic sample."
    lock.write_text(json.dumps(doc, indent=2), encoding="utf-8")
    (root / "index.json").write_bytes(canonical(doc))
    return lock, root


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(dir=HERE)
        self.addCleanup(temp.cleanup)
        self.base = Path(temp.name)
        self.old, self.previous = release(self.base, 1)
        self.new, self.current = release(self.base, 2)
        self.rollback = ("rollback", self.old, self.previous, self.new, self.current)

    def cli(self, *args, valid=True):
        result = subprocess.run([sys.executable, "-B", CLI, *args], capture_output=True, timeout=60)
        self.assertEqual(result.returncode, 0 if valid else 1, result)
        self.assertNotIn(b"Traceback", result.stderr)
        if valid:
            return json.loads(result.stdout)

    def test_review_site_changes(self):
        doc = json.loads(self.new.read_bytes())
        doc["dates"]["schoolReference"] = "2025-02-17"
        doc["anchors"]["gate"] = 42
        doc["cells"][0]["studyOnly"] = True
        self.new.write_bytes(canonical(doc))
        changes = self.cli("diff", self.old, self.new)["changes"]
        after = {(c["section"], c["key"]): c["after"] for c in changes}
        self.assertEqual(after["metadata", "dates"]["schoolReference"], "2025-02-17")
        self.assertEqual(after["metadata", "anchors"]["gate"], 42)
        self.assertIs(after["cells", "Q01"]["studyOnly"], True)

    def test_frozen_manifest(self):
        status = self.cli("check", HERE / "release.json")
        self.assertEqual([status[k] for k in ("sources", "cells", "lots", "properties", "payloads")],
                         [131, 24, 18, 227, 80])
        self.assertFalse(status["runtimeVerified"])

    def test_upgrade(self):
        expected = sha((self.current / "index.json").read_bytes())
        for args in [(self.new,), (self.new, self.current)]:
            self.assertEqual(self.cli("check", *args)["indexSha256"], expected)
        changes = self.cli("diff", self.old, self.new)["changes"]
        for change in changes:
            self.assertIn("key", change)
            self.assertNotEqual(change["before"], change["after"])
        self.assertTrue({"sources", "lots", "payloads"} <= {c["section"] for c in changes})
        self.assertIn("K102.kvt", [c["key"] for c in changes if c["section"] == "payloads"])
        self.assertFalse(self.cli("diff", self.new, self.new)["changes"])

    def test_review_ground_and_rights(self):
        lock, _ = release(self.base, 3, move_ground=True)
        changes = self.cli("diff", self.new, lock)["changes"]
        after = {(c["section"], c["key"]): c["after"] for c in changes}
        self.assertEqual(after["cells", "Q02"]["bounds"], [0, 10, 11, 20])
        self.assertEqual(after["modules", "q02_ground.bytes"]["origin_world"], [6, 0, 15])
        self.assertIn("Review before local use.", after["metadata", "rights"])
        self.assertIn("Synthetic sample.", after["metadata", "attribution"])

    def test_rollback_read_only(self):
        def snapshot():
            return {p: p.read_bytes() for p in self.base.rglob("*") if p.is_file()}
        before = snapshot()
        self.assertEqual(self.cli(*self.rollback)["targetMap"], "1"*40)
        self.assertEqual(snapshot(), before)

    def test_mixed_current_payload(self):
        (self.current / "K102.kvt").write_bytes((self.previous / "K102.kvt").read_bytes())
        self.cli(*self.rollback, valid=False)

    def test_stale_geometry_hash(self):
        doc = json.loads(self.new.read_bytes())
        doc["lots"][0]["data"] = json.loads(self.old.read_bytes())["lots"][0]["data"]
        self.new.write_bytes(canonical(doc))
        self.cli("diff", self.old, self.new, valid=False)

    def test_conflicting_blob(self):
        doc = json.loads(self.new.read_bytes())
        record = next(s for s in doc["sources"] if s["path"] == ASSETS + "quarters/district.json")
        self.assertIn(record, json.loads(self.old.read_bytes())["sources"])
        record["sha256"] = sha(b"stale")
        self.new.write_bytes(canonical(doc))
        self.cli("diff", self.old, self.new, valid=False)

    def test_duplicate_json_key(self):
        self.new.write_bytes(b'{"format":2,' + canonical(json.loads(self.new.read_bytes()))[1:])
        self.cli("check", self.new, valid=False)

    def test_corrupt_rollback_target(self):
        (self.previous / "floor.kvt").write_bytes(b"spoof")
        self.cli(*self.rollback, valid=False)

    def test_stale_index(self):
        (self.current / "index.json").write_bytes((self.previous / "index.json").read_bytes())
        self.cli("check", self.new, self.current, valid=False)

    def test_noncanonical_index(self):
        (self.current / "index.json").write_bytes(self.new.read_bytes())
        self.cli("check", self.new, self.current, valid=False)

    def test_extra_payload(self):
        (self.current / "Q03.kvt").write_bytes(b"orphan")
        self.cli("check", self.new, self.current, valid=False)

    def test_same_map_different_lock(self):
        doc = json.loads(self.new.read_bytes())
        doc["map"] = "1"*40
        self.new.write_bytes(canonical(doc))
        self.cli("diff", self.old, self.new, valid=False)

    def test_bad_lock(self):
        mutations = {
            "parent path": lambda d: d["sources"][0].update(path="../outside"),
            "windows path": lambda d: d["lots"][0]["data"].update(file=r"..\K102.kvt"),
            "duplicate property": lambda d: d["cells"][0]["properties"].append(102),
            "duplicate module": lambda d: d["cells"][0]["modules"].append(d["cells"][0]["modules"][0]),
            "duplicate lot": lambda d: d["lots"].append(d["lots"][0]),
            "nonfinite": lambda d: d["lots"][0].update(yaw_y_deg=float("nan")),
            "invalid bounds": lambda d: d["cells"][0].update(bounds=[0, 0, 0, 10]),
            "missing origin": lambda d: d["lots"][0].pop("origin_world"),
            "stale notice": lambda d: d["notice"].update(sha=sha(b"other")),
        }
        original = self.new.read_bytes()
        for case, mutate in mutations.items():
            with self.subTest(case=case):
                doc = json.loads(original)
                mutate(doc)
                self.new.write_bytes(canonical(doc))
                self.cli("check", self.new, valid=False)


if __name__ == "__main__":
    unittest.main()
