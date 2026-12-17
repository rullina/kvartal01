#!/usr/bin/env python3
"""Запускает статические сверки аудита FPS. Для игровых проверок нужен движок."""

from __future__ import annotations

import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCRIPTS = [
    "tools/check_fps_audit_p0.py",
    "tools/check_fps_audit_p1.py",
    "tools/check_fps_audit_p2.py",
    "tools/check_fps_audit_p3.py",
    "tools/check_gdscript_syntax.py",
    "tools/check_unity_footsteps.py",
]


def main() -> int:
    failed = 0
    for rel in SCRIPTS:
        res = subprocess.run(
            [sys.executable, "-X", "utf8", str(ROOT / rel)],
            cwd=ROOT,
            encoding="utf-8",
            capture_output=True,
        )
        summary = [ln for ln in res.stdout.splitlines() if ln.startswith("[fps-audit-")]
        tag = summary[-1] if summary else f"[{rel}] rc={res.returncode}"
        print(tag)
        if res.returncode != 0:
            failed += 1
            if res.stderr:
                print(res.stderr, file=sys.stderr)
    print(f"\n[fps-audit-all] suites={len(SCRIPTS)} failed_suites={failed}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
