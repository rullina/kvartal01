"""Offline checks of local Player packaging gates. No game assets required."""
import json
import struct
import tempfile
from pathlib import Path
import unittest

from one_map import BRIDGES, DATA, LIB, TAVDA_SCENE, scene


class OneMapPlayer(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.rev = "a" * 40
        self.text = f"Win64 Succeeded — {TAVDA_SCENE} sha={self.rev}"
        (self.root / LIB).mkdir(parents=True)
        (self.root / DATA / "level0").write_bytes(b"world")
        self.table = self.root / DATA / "globalgamemanagers"
        self.table.write_bytes(struct.pack("<II", 1, len(TAVDA_SCENE)) + TAVDA_SCENE.encode() + b"\0")
        (self.root / "build.txt").write_text(self.text, encoding="utf-8-sig")
        (self.root / "local-game-art.md").touch()
        (self.root / "Kvartal01.exe").touch()
        self.names = sorted(BRIDGES | {"Kvartal.Game.dll", "Kvartal.DemoPistol.dll"})
        for name in self.names:
            (self.root / LIB / name).touch()
        self.registration = self.root / DATA / "ScriptingAssemblies.json"
        self.registration.write_text(json.dumps({"names": self.names}))
        self.dll = self.root / LIB / "Kvartal.Game.dll"
        self.dll.write_bytes("KV-TAVDA ONLY".encode("utf-16-le"))

    def test_expected_player(self):
        self.assertEqual(scene(self.root, self.rev), self.text)

    def test_reject_extra_level(self):
        (self.root / DATA / "level1").write_bytes(b"other")
        with self.assertRaisesRegex(ValueError, "level0"):
            scene(self.root, self.rev)

    def test_reject_old_scene_with_new_receipt(self):
        path = b"Assets/Generated/CourtyardNiva.unity"
        self.table.write_bytes(struct.pack("<II", 1, len(path)) + path + b"\0")
        with self.assertRaisesRegex(ValueError, "sole player scene"):
            scene(self.root, self.rev)

    def test_reject_conflicting_scene_count(self):
        self.table.write_bytes(struct.pack("<I", 2) + self.table.read_bytes()[4:])
        with self.assertRaisesRegex(ValueError, "sole player scene"):
            scene(self.root, self.rev)

    def test_reject_second_scene_path(self):
        self.table.write_bytes(self.table.read_bytes() + b"Assets/Extra/School.unity\0")
        with self.assertRaisesRegex(ValueError, "sole player scene"):
            scene(self.root, self.rev)

    def test_reject_wrong_revision(self):
        for rev in (self.rev[:7], "b" * 40):
            with self.assertRaisesRegex(ValueError, "scene or source"):
                scene(self.root, rev)

    def test_reject_school_only(self):
        self.dll.write_bytes("KV-SCHOOL".encode("utf-16-le"))
        with self.assertRaisesRegex(ValueError, "KVARTAL_ONE_MAP"):
            scene(self.root, self.rev)

    def test_reject_unregistered_bridge(self):
        self.names.remove("Kvartal.DemoCompare.BackendOpen.dll")
        self.registration.write_text(json.dumps({"names": self.names}))
        with self.assertRaisesRegex(ValueError, "registration"):
            scene(self.root, self.rev)

    def test_reject_extra_lab(self):
        (self.root / LIB / "Kvartal.DemoCompare.Other.dll").touch()
        with self.assertRaisesRegex(ValueError, "comparison"):
            scene(self.root, self.rev)


if __name__ == "__main__":
    unittest.main()
