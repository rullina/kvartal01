#!/usr/bin/env python3
"""Текстовые проверки выбранных .gd и .gdshader файлов из аудита FPS.

Проверяет кодировку, концы строк, баланс скобок и простых строк,
дубли объявлений функций и смешанные отступы. Синтаксис проверяет импорт Godot.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent

GD_FILES = [
    "scripts/school/school.gd",
    "scripts/school/strafe.gd",
    "scripts/core/settings.gd",
    "scripts/core/settings_panel.gd",
    "scripts/quality.gd",
    "scripts/hud.gd",
    "scripts/core/damage.gd",
    "scripts/player.gd",
    "scripts/sound/footsteps.gd",
    "scripts/sound/weather.gd",
    "tests/preferences.gd",
    "tests/feedback.gd",
    "tests/quality.gd",
    "tests/footsteps.gd",
]
SHADER_FILES = [
    "scripts/core/damage.gdshader",
]

ERRORS: list[str] = []
CHECKS: list[str] = []


def check(cond: bool, msg: str) -> None:
    if cond:
        CHECKS.append(f"[OK]   {msg}")
    else:
        ERRORS.append(f"[FAIL] {msg}")


def scan_brackets(src: str, is_shader: bool = False) -> tuple[bool, str]:
    stack: list[str] = []
    pairs = {")": "(", "]": "[", "}": "{"}
    i = 0
    n = len(src)
    line = 1
    in_str: str | None = None
    in_line_comment = False
    in_block_comment = False

    while i < n:
        ch = src[i]
        nxt = src[i + 1] if i + 1 < n else ""

        if in_line_comment:
            if ch == "\n":
                in_line_comment = False
                line += 1
            i += 1
            continue

        if in_block_comment:
            if ch == "*" and nxt == "/":
                in_block_comment = False
                i += 2
                continue
            if ch == "\n":
                line += 1
            i += 1
            continue

        if in_str:
            if ch == "\\":
                i += 2
                continue
            if ch == in_str:
                in_str = None
            elif ch == "\n":
                return False, f"unterminated string at line {line}"
            i += 1
            continue

        if not is_shader and ch == "#":
            in_line_comment = True
            i += 1
            continue
        if is_shader and ch == "/" and nxt == "/":
            in_line_comment = True
            i += 2
            continue
        if is_shader and ch == "/" and nxt == "*":
            in_block_comment = True
            i += 2
            continue

        if ch in ('"', "'"):
            in_str = ch
            i += 1
            continue

        if ch == "\n":
            line += 1
        elif ch in "([{":
            stack.append(ch)
        elif ch in ")]}":
            if not stack or stack[-1] != pairs[ch]:
                return False, f"unmatched '{ch}' at line {line}"
            stack.pop()
        i += 1

    if in_str:
        return False, "unterminated string at EOF"
    if in_block_comment:
        return False, "unterminated block comment at EOF"
    if stack:
        return False, f"unclosed '{stack[-1]}' at EOF"
    return True, "ok"


def check_gd(rel: str) -> None:
    p = ROOT / rel
    if not p.exists():
        check(False, f"{rel}: файл не найден")
        return
    raw = p.read_bytes()
    check(b"\r" not in raw, f"{rel}: переводы строк LF")
    src = raw.decode("utf-8")
    ok, detail = scan_brackets(src, is_shader=False)
    check(ok, f"{rel}: баланс скобок и кавычек ({detail})")

    seen_funcs: set[str] = set()
    dup_funcs: list[str] = []
    mixed_indent: list[int] = []
    depth = 0
    for idx, line in enumerate(src.splitlines(), 1):
        if depth == 0 and (re.match(r"^\t+ +[^\s]", line) or re.match(r"^ +\t+[^\s]", line)):
            mixed_indent.append(idx)
        # Разбираем строку с учётом кавычек и экранирования, чтобы '#' и скобки в строках не сбивали глубину.
        in_str: str | None = None
        i = 0
        while i < len(line):
            ch = line[i]
            if in_str:
                if ch == "\\":
                    i += 2
                    continue
                if ch == in_str:
                    in_str = None
            else:
                if ch == "#":
                    break
                if ch in ('"', "'"):
                    in_str = ch
                elif ch in "([{":
                    depth += 1
                elif ch in ")]}":
                    depth = max(0, depth - 1)
            i += 1
        m = re.match(r"^(?:static\s+)?func\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(", line)
        if m:
            name = m.group(1)
            if name in seen_funcs:
                dup_funcs.append(name)
            seen_funcs.add(name)
    check(not dup_funcs, f"{rel}: нет дублей func ({dup_funcs})")
    check(not mixed_indent, f"{rel}: нет смешанных tab/space отступов ({mixed_indent})")


def check_shader(rel: str) -> None:
    p = ROOT / rel
    if not p.exists():
        check(False, f"{rel}: файл не найден")
        return
    raw = p.read_bytes()
    check(b"\r" not in raw, f"{rel}: переводы строк LF")
    src = raw.decode("utf-8")
    ok, detail = scan_brackets(src, is_shader=True)
    check(ok, f"{rel}: баланс скобок и кавычек ({detail})")
    check("shader_type canvas_item;" in src and "void fragment()" in src, f"{rel}: объявлены shader_type и fragment()")


def main() -> int:
    for rel in GD_FILES:
        check_gd(rel)
    for rel in SHADER_FILES:
        check_shader(rel)
    for line in CHECKS:
        print(line)
    for line in ERRORS:
        print(line, file=sys.stderr)
    print(f"\n[fps-audit-godot-text] passed={len(CHECKS)} failures={len(ERRORS)}")
    return 1 if ERRORS else 0


if __name__ == "__main__":
    sys.exit(main())
