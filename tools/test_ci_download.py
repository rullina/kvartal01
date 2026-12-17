"""Настоящие curl, sha256sum и unzip. Локальный HTTP-сервер вместо GitHub, без установки."""
import hashlib
from http.server import BaseHTTPRequestHandler, HTTPServer
import io
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import threading
import time
import unittest
import zipfile

import ci_report


class Download(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        tools = self.root / "tools"
        tools.mkdir()
        for name in ("ci-common.sh", "ci-stage.sh"):
            shutil.copyfile(Path(__file__).with_name(name), tools / name)
        archive = io.BytesIO()
        with zipfile.ZipFile(archive, "w") as package:
            package.writestr("Godot_v4.6.2-stable_linux.x86_64", b"fixture")
        self.data = archive.getvalue()
        digest = hashlib.sha256(self.data).hexdigest()
        (tools / "godot-linux.sha256").write_text(f"{digest}  godot.zip\n")

        # Подменяем только адрес. Аргументы повтора задаёт сам ci-stage.sh.
        curl = self.root / "curl"
        curl.write_text('''#!/bin/bash
[[ ${!#} == https://github.com/godotengine/godot/releases/download/4.6.2-stable/Godot_v4.6.2-stable_linux.x86_64.zip ]] || exit 99
exec "$CURL_BIN" -q --noproxy 127.0.0.1 "${@:1:$#-1}" "$LOCAL_URL"
''')
        curl.chmod(0o755)
        sudo = self.root / "sudo"
        sudo.write_text('#!/bin/sh\ntest "$1" = install && test "$(cat "$3")" = fixture && touch installed\n')
        sudo.chmod(0o755)

    def simulate(self, codes, expected_exit, *, corrupt=False, truncated=False, retry_after=None):
        calls = []
        content = b"wrong bytes" if corrupt else self.data

        class Handler(BaseHTTPRequestHandler):
            def log_message(self, *args):
                pass

            def do_GET(self):
                code = codes[len(calls)] if len(calls) < len(codes) else 418
                calls.append(code)
                body = content if code == 200 else b"HTTP error"
                self.send_response(code)
                self.send_header("Content-Length", str(len(body) + int(truncated)))
                if retry_after is not None:
                    self.send_header("Retry-After", str(retry_after))
                self.end_headers()
                self.wfile.write(body)

        with HTTPServer(("127.0.0.1", 0), Handler) as server:
            thread = threading.Thread(target=server.serve_forever, args=(0.05,), daemon=True)
            thread.start()
            env = dict(os.environ, PATH=f'{self.root}:{os.environ["PATH"]}', CURL_BIN=shutil.which("curl"),
                       LOCAL_URL=f"http://127.0.0.1:{server.server_port}/godot.zip", RUNNER_TEMP=str(self.root),
                       GITHUB_JOB="smoke", GODOT_VERSION="4.6.2")
            try:
                result = subprocess.run(["bash", "tools/ci-stage.sh", "setup"], cwd=self.root, env=env,
                                        capture_output=True, timeout=20)
            finally:
                server.shutdown()
                thread.join()
        self.assertEqual(result.returncode, expected_exit, result.stdout + result.stderr)
        self.assertEqual(calls, codes)
        self.assertFalse((self.root / "godot.zip").exists())
        self.assertEqual((self.root / "installed").exists(), expected_exit == 0)
        return ci_report.collect(self.root / "godot-ci", "smoke", time.time())

    def test_http_504_then_success(self):
        report = self.simulate([504, 200], 0)
        self.assertTrue(all(s["status"] == "passed" for s in report["stages"][:4]))
        summary = ci_report.markdown(report)
        self.assertIn("удалась после повтора", summary)
        self.assertIn("504", summary)

    def test_permanent_failure(self):
        for code in (403, 404):
            with self.subTest(code=code):
                report = self.simulate([code], 22)
                self.assertIn(str(code), ci_report.markdown(report))
                self.assertTrue(all(s["status"] == "not_run" for s in report["stages"][1:]))

    def test_retries_stop(self):
        report = self.simulate([503, 504, 502], 22)
        self.assertEqual(report["stages"][0]["code"], 22)
        self.assertEqual(report["stages"][1]["status"], "not_run")

    def test_retry_after_exceeds_budget(self):
        report = self.simulate([429], 22, retry_after=600)
        self.assertIn("429", ci_report.markdown(report))
        self.assertEqual(report["stages"][0]["result"], 22)
        self.assertEqual(report["stages"][1]["status"], "not_run")

    def test_incomplete_transfer_is_removed(self):
        report = self.simulate([200], 18, truncated=True)
        self.assertEqual(report["stages"][0]["code"], 18)
        self.assertEqual(report["stages"][1]["status"], "not_run")

    def test_wrong_checksum_stops_before_unzip(self):
        report = self.simulate([200], 1, corrupt=True)
        download, checksum, unpack = report["stages"][:3]
        self.assertEqual(download["status"], "passed")
        self.assertEqual((checksum["status"], checksum["code"]), ("failed", 1))
        self.assertIn("SHA-256 архива", ci_report.markdown(report))
        self.assertEqual(unpack["status"], "not_run")


if __name__ == "__main__":
    unittest.main()
