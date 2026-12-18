"""Offline contract tests for the two-demo packer. Never run or extract EXEs."""
import hashlib
import json
from pathlib import Path
import stat
import tempfile
import unittest
from zipfile import BadZipFile, ZIP_STORED, ZipFile, ZipInfo

import pack_demo as pack


def digest(raw):
    return hashlib.sha256(raw).hexdigest()


def write_zip(path, files):
    with ZipFile(path, "w", compression=ZIP_STORED) as archive:
        for name, data in files.items():
            archive.writestr(name, data)


def fake_player(stem, label):
    # Not executable: these bytes solely stand in for opaque packaged files.
    return {
        stem + ".exe": b"synthetic executable placeholder " + label,
        "UnityPlayer.dll": b"synthetic dll " + label,
        stem + "_Data/globalgamemanagers": b"config " + label,
        stem + "_Data/Managed/nested/a.dat": b"\x00\x01\xfe" + label,
        "Licenses/nested/notice.txt": b"test license\n" + label,
    }


class PackBundleTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.courtyard = self.root / "court artifact.zip"
        self.niva = self.root / "niva artifact.zip"
        self.refs = [("Courtyard", "Courtyard.exe", self.courtyard),
                     ("Niva", "NivaPilot.exe", self.niva)]
        self.payloads = [fake_player("Courtyard", b"C"), fake_player("NivaPilot", b"N")]
        self.sources = []
        for i, (folder, exe, path) in enumerate(self.refs):
            write_zip(path, self.payloads[i])
            self.sources.append(dict(folder=folder, exe=exe, sha256="", bytes=0,
                                     source_sha="ab"[i] * 40, artifact_id=str(1100 + i)))
            self.repin(i)
        self.templates = self.root / "templates"
        self.templates.mkdir()
        (self.templates / "Start-Demo.cmd").write_bytes(
            b'@rem synthetic template, never executed\r\n'
            b'@rem "%~dp0Courtyard\\Courtyard.exe"\r\n'
            b'@rem "%~dp0Niva\\NivaPilot.exe"\r\n')
        (self.templates / "README.md").write_bytes(b"synthetic README\n")
        self.output = self.root / "output.zip"

    def repin(self, i):
        raw = self.refs[i][2].read_bytes()
        self.sources[i].update(sha256=digest(raw), bytes=len(raw))

    def build(self, output=None):
        pack.pack_bundle(self.courtyard, self.niva, output or self.output,
                         self.sources, self.templates)

    def test_inventory_layout_and_original_bytes(self):
        inputs = [p.read_bytes() for _, _, p in self.refs]
        self.build()
        with ZipFile(self.output) as z:
            self.assertIsNone(z.testzip())
            expected = {f"{folder}/{name}": data
                        for i, (folder, _, _) in enumerate(self.refs)
                        for name, data in self.payloads[i].items()}
            expected.update({p.name: p.read_bytes() for p in self.templates.iterdir()})
            # Directory entries are optional; manifest entries are regular files only.
            names = [entry.filename for entry in z.infolist() if not entry.is_dir()]
            self.assertCountEqual(names, [*expected, "manifest.json"])
            manifest = json.loads(z.read("manifest.json"))
            rows = {r["path"]: r for r in manifest["files"]}
            self.assertEqual(len(rows), len(manifest["files"]))
            self.assertEqual(set(rows), set(expected))
            for name, raw in expected.items():
                with self.subTest(path=name):
                    self.assertEqual(z.read(name), raw)
                    self.assertEqual(rows[name]["bytes"], len(raw))
                    self.assertEqual(rows[name]["sha256"], digest(raw))
            sources = {r["folder"]: r for r in manifest["sources"]}
            self.assertEqual(set(sources), {"Courtyard", "Niva"})
            for want in self.sources:
                got = sources[want["folder"]]
                for key in ("folder", "exe", "sha256", "source_sha", "artifact_id"):
                    self.assertEqual(got[key], want[key])
        self.assertEqual([p.read_bytes() for _, _, p in self.refs], inputs)

    def test_shipped_launcher_targets_the_bundled_players(self):
        # Check the shipped template, not just a synthetic launcher. Do not execute it.
        self.templates = Path(__file__).resolve().parent
        self.build()
        with ZipFile(self.output) as z:
            cmd = z.read("Start-Demo.cmd")
            self.assertEqual(cmd, (self.templates / "Start-Demo.cmd").read_bytes())
            self.assertEqual(z.read("README.md"), (self.templates / "README.md").read_bytes())
            text = cmd.decode("ascii").lower()
            for folder, exe, _ in self.refs:
                here = f'pushd "%~dp0{folder.lower()}"'
                self.assertIn(here, text)
                block = text.split(here, 1)[1].split("popd", 1)[0]
                self.assertIn(f'start "" /wait ".\\{exe.lower()}"', block)
                self.assertIn(folder + "/" + exe, z.namelist())

    def test_repeat_is_byte_deterministic(self):
        self.build()
        other = self.root / "second.zip"
        self.build(other)
        self.assertEqual(self.output.read_bytes(), other.read_bytes())

    def test_common_parent_stripped_but_internal_paths_preserved(self):
        files = self.payloads[1]
        write_zip(self.niva, {"release/" + k: v for k, v in files.items()})
        self.repin(1)
        self.build()
        with ZipFile(self.output) as z:
            self.assertEqual(z.read("Niva/NivaPilot.exe"), files["NivaPilot.exe"])
            inner = "NivaPilot_Data/Managed/nested/a.dat"
            self.assertEqual(z.read("Niva/" + inner), files[inner])
            self.assertFalse(any(n.startswith("Niva/release/") for n in z.namelist()))

    def test_sha_mismatch(self):
        self.sources[1]["sha256"] = "0" * 64
        with self.assertRaises(ValueError):
            self.build()
        self.assertFalse(self.output.exists())

    def test_output_must_not_overwrite_either_input(self):
        for _, _, path in self.refs:
            with self.subTest(path=path.name):
                original = path.read_bytes()
                with self.assertRaises(ValueError):
                    self.build(path)
                self.assertEqual(path.read_bytes(), original)

    def test_invalid_inputs_cannot_replace_previous_package(self):
        self.build()
        first = self.output.read_bytes()
        self.sources[1]["sha256"] = "0" * 64
        with self.assertRaises(ValueError):
            self.build()
        self.assertEqual(self.output.read_bytes(), first)

    def test_size_mismatch(self):
        self.sources[0]["bytes"] += 1
        with self.assertRaises(ValueError):
            self.build()
        self.assertFalse(self.output.exists())

    def test_damaged_source_member(self):
        # The recorded ZIP hash matches this local fixture; its own CRC does not.
        data = self.courtyard.read_bytes()
        old = self.payloads[0]["Courtyard.exe"]
        self.assertEqual(data.count(old), 1)
        self.courtyard.write_bytes(data.replace(old, b"x" + old[1:]))
        self.repin(0)
        with self.assertRaises((ValueError, BadZipFile, OSError)):
            self.build()
        self.assertFalse(self.output.exists())

    def test_missing_unity_layout(self):
        for part in ("exe", "dll", "data"):
            with self.subTest(part=part):
                files = dict(self.payloads[1])
                if part == "exe":
                    del files["NivaPilot.exe"]
                elif part == "dll":
                    del files["UnityPlayer.dll"]
                else:
                    files = {k: v for k, v in files.items() if not k.startswith("NivaPilot_Data/")}
                write_zip(self.niva, files)
                self.repin(1)
                with self.assertRaises(ValueError):
                    self.build()
                self.assertFalse(self.output.exists())

    def test_reject_ambiguous_names_in_memory(self):
        # Pure path-policy checks: deliberately do not create or extract such ZIPs.
        for value in ("../note.txt", "/note.txt", "C:/note.txt", "AUX.txt",
                      "folder/CON", "folder/name.", "folder/name ", "bad?.txt"):
            with self.subTest(path=value), self.assertRaises(ValueError):
                pack.validate_name(value)

    def test_reject_link_metadata_in_memory(self):
        info = ZipInfo("note.txt")
        info.create_system = 3
        info.external_attr = (stat.S_IFLNK | 0o777) << 16
        with self.assertRaises(ValueError):
            pack.validate_info(info)

    def test_reject_case_collision_in_memory(self):
        infos = []
        for name, raw in self.payloads[0].items():
            info = ZipInfo(name)
            info.file_size = len(raw)
            infos.append(info)
        # Prove this is a viable input set before adding the case collision.
        pack.validate_members(infos, self.sources[0])
        alias = ZipInfo("UNITYPLAYER.DLL")
        alias.file_size = 1
        with self.assertRaises(ValueError):
            pack.validate_members([*infos, alias], self.sources[0])


if __name__ == "__main__":
    unittest.main()
