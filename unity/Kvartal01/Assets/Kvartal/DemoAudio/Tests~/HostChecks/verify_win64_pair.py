#!/usr/bin/env python3
"""Run CourtyardNiva twice on a disposable Win64 copy, preserving only the two smoke reports."""
import argparse
import os
from pathlib import Path
import shutil
import stat
import subprocess
import sys
import tempfile

from verify_win64_player_log import CLIPS, SHA, verify


def ordinary(path, directory=False):
    info = path.lstat()
    valid = stat.S_ISDIR if directory else stat.S_ISREG
    if not valid(info.st_mode) or getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT:
        raise ValueError("expected an ordinary " + ("folder" if directory else "file") + " for " + path.name)


def check_build(build, sha):
    if not SHA.fullmatch(sha):
        raise ValueError("provide the full 40-character revision from build.txt")
    ordinary(build, True)
    for root, dirs, files in os.walk(build):
        for item in dirs:
            ordinary(Path(root) / item, True)
        for item in files:
            ordinary(Path(root) / item)
    manifest = (build / "build.txt").read_text(encoding="utf-8-sig")
    if "CourtyardNiva.unity" not in manifest or f"sha={sha}" not in manifest:
        raise ValueError("unexpected build.txt, scene or revision")
    bank = Path("Kvartal01_Data") / "StreamingAssets" / "Kvartal05E"
    for path in [build / "Kvartal01.exe", *(build / bank / f for f in (*CLIPS, "NOTICE.txt"))]:
        if not path.is_file() or not path.stat().st_size:
            raise ValueError("missing or empty " + path.name)
    return bank


def check_pair(build, sha, output):
    bank = check_build(build, sha)
    if output == build or build in output.parents:
        raise ValueError("keep smoke reports outside the build")
    output.mkdir(parents=True, exist_ok=False)
    with tempfile.TemporaryDirectory(prefix="05e-", dir=output) as scratch:
        copy = Path(scratch) / "Win64"
        shutil.copytree(build, copy)
        for name, missing in (("stock", ()), ("without-pads", ("pads.wav",))):
            for filename in missing:
                (copy / bank / filename).rename(Path(scratch) / filename)
            report = output / name
            report.mkdir()
            log = report / "Player.log"
            subprocess.run([str(copy / "Kvartal01.exe"), "-force-d3d11", "-screen-fullscreen", "0",
                            "-screen-width", "1024", "-screen-height", "720", "-logFile", str(log),
                            "-nivaCheck", str(report), "-nivaRevision", sha],
                           check=True, timeout=240, cwd=copy)
            with log.open(encoding="utf-8-sig", errors="replace") as stream:
                loaded, fallback = verify(stream, missing, sha)
            print(f"PASS {name} {sha} loaded={sorted(loaded)} fallback={sorted(fallback)}")
    print("Two fresh Win64 Player logs verified. Playback and audibility remain separate checks.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("build", type=Path, help="trusted local Win64 build containing Kvartal01.exe")
    parser.add_argument("--sha", required=True, help="full SHA from build.txt")
    parser.add_argument("--output", required=True, type=Path, help="new local directory for the two logs and route captures")
    opts = parser.parse_args()
    if sys.platform != "win32":
        parser.error("run on Windows x64 with a trusted local build")
    try:
        check_pair(opts.build.resolve(strict=True), opts.sha, opts.output.resolve())
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        parser.exit(1, f"FAIL: {error}\n")


if __name__ == "__main__":
    main()
