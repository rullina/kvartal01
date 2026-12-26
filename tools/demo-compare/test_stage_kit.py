import hashlib
import subprocess
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

import stage_kit


class KitStagingTests(unittest.TestCase):
    def setUp(self):
        directory = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.root = directory / "repo"
        self.kit = directory / stage_kit.KIT_NAME
        self.model = stage_kit.MODELS + "/Model.asset"
        with zipfile.ZipFile(self.kit, "w") as archive:
            archive.writestr("Project/" + self.model, b"model")
            archive.writestr("Project/" + stage_kit.BRIDGE, b"bridge")
            archive.writestr("Project/unrelated.txt", b"unrelated")
        self.payload = self.kit.read_bytes()
        self.enterContext(patch.object(stage_kit, "KIT_SHA256", hashlib.sha256(self.payload).hexdigest()))
        script = self.root / "tools" / "demo-compare" / "stage_kit.py"
        self.enterContext(patch.object(stage_kit, "__file__", str(script)))

    def run_cli(self, *arguments):
        with patch.object(stage_kit.sys, "argv", ["stage_kit.py", *map(str, arguments)]):
            return stage_kit.main()

    def mock_downloads(self, *responses):
        attempts = []

        def download(args, *, check):
            command, release, download, tag, repo_flag, repo, pattern_flag, pattern, dir_flag, directory = args
            self.assertEqual(
                (command, release, download, repo_flag, repo, pattern_flag, pattern, dir_flag),
                ("gh", "release", "download", "--repo", "rullina/assets", "--pattern", stage_kit.KIT_NAME, "--dir"),
            )
            self.assertTrue(check)
            payload = responses[len(attempts)]
            attempts.append((tag, directory))
            Path(directory, stage_kit.KIT_NAME).write_bytes(payload or b"partial download")
            if payload is None:
                raise subprocess.CalledProcessError(1, args)

        self.enterContext(patch.object(stage_kit.subprocess, "run", side_effect=download))
        return attempts

    def assert_staged(self):
        self.assertEqual((self.root / self.model).read_bytes(), b"model")
        self.assertEqual((self.root / stage_kit.BRIDGE).read_bytes(), b"bridge")
        self.assertFalse((self.root / "unrelated.txt").exists())

    def test_local_archive(self):
        self.assertEqual(self.run_cli(self.kit), 0)
        self.assert_staged()

    def test_rejects_changed_local_archive(self):
        self.kit.write_bytes(b"changed")
        self.assertEqual(self.run_cli(self.kit), 1)
        self.assertFalse(self.root.exists())

    def test_prefers_durable_release(self):
        attempts = self.mock_downloads(self.payload)
        self.assertEqual(self.run_cli("--download"), 0)
        self.assertEqual([tag for tag, _ in attempts], ["democompare-model-kit-v1"])
        self.assert_staged()

    def test_stages_into_the_selected_checkout(self):
        other_root = self.root.with_name("source-checkout")
        self.mock_downloads(self.payload)
        self.assertEqual(self.run_cli("--download", "--root", other_root), 0)
        self.assertFalse(self.root.exists())
        self.assertEqual((other_root / self.model).read_bytes(), b"model")

    def test_falls_back_after_failed_download(self):
        attempts = self.mock_downloads(None, self.payload)
        self.assertEqual(self.run_cli("--download"), 0)
        self.assertEqual([tag for tag, _ in attempts], list(stage_kit.KIT_TAGS))
        self.assertNotEqual(attempts[0][1], attempts[1][1])
        self.assert_staged()

    def test_falls_back_after_invalid_hash(self):
        attempts = self.mock_downloads(b"invalid", self.payload)
        self.assertEqual(self.run_cli("--download"), 0)
        self.assertEqual([tag for tag, _ in attempts], list(stage_kit.KIT_TAGS))
        self.assert_staged()

    def test_neither_source_stages_unverified_files(self):
        attempts = self.mock_downloads(b"invalid", None)
        self.assertEqual(self.run_cli("--download"), 1)
        self.assertEqual([tag for tag, _ in attempts], list(stage_kit.KIT_TAGS))
        self.assertFalse(self.root.exists())


if __name__ == "__main__":
    unittest.main()
