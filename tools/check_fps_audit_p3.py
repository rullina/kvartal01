#!/usr/bin/env python3
"""Статическая сверка P3 (№20 прицел, №21 KEY_Q только в debug) и кэширования палитры из docs/fps-audit.md.

Запуск из корня репозитория:
    python3 tools/check_fps_audit_p3.py
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ERRORS: list[str] = []
CHECKS: list[str] = []


def check(cond: bool, msg: str) -> None:
    if cond:
        CHECKS.append(f"[OK]   {msg}")
    else:
        ERRORS.append(f"[FAIL] {msg}")


def read(rel: str) -> str:
    p = ROOT / rel
    if not p.exists():
        ERRORS.append(f"[FAIL] Файл не найден: {rel}")
        return ""
    return p.read_text(encoding="utf-8")


def verify_critique_palette_cache() -> None:
    settings = read("scripts/core/settings.gd")
    hud = read("scripts/hud.gd")
    dmg = read("scripts/core/damage.gd")

    check('"heat_cool"' in settings and '"heat_hot"' in settings and '"scope_dot"' in settings,
          "settings.gd: feedback_palette() покрывает шкалу перегрева ПКМ и точку оптики")
    check("var _palette: Dictionary = {}" in hud and "Settings.changed.connect(_sync_settings)" in hud,
          "hud.gd: палитра кэшируется в _palette по сигналу Settings.changed")
    check("_get_palette().scope_dot" in hud and "pal.heat_hot" in hud,
          "hud.gd: шкала перегрева ПКМ и точка оптики используют _get_palette()")
    check("func _get_palette() -> Dictionary:" in hud and "func _get_palette() -> Dictionary:" in dmg,
          "hud.gd и damage.gd: безопасный фоллбек _get_palette() до _ready()")
    check("var _palette: Dictionary = {}" in dmg and "Settings.changed.connect(_sync_palette)" in dmg,
          "damage.gd: палитра кэшируется в _palette по сигналу Settings.changed")


def verify_p3_20_crosshair() -> None:
    settings = read("scripts/core/settings.gd")
    panel = read("scripts/core/settings_panel.gd")
    hud = read("scripts/hud.gd")

    check('const CROSSHAIR_NAMES := ["Крест", "Точка", "Скрыть"]' in settings and "var crosshair := 0" in settings,
          "settings.gd: CROSSHAIR_NAMES и параметр crosshair (0..2)")
    check('"crosshair", 0, 0, 2' in settings and '"crosshair"' in settings,
          "settings.gd: crosshair сохраняется и загружается из user://settings.cfg")
    check("_change_crosshair" in panel and '"Прицел"' in panel,
          "settings_panel.gd: выбор стиля и скрытие прицела в UI")
    check("elif Settings.crosshair == 0:" in hud and "elif Settings.crosshair == 1:" in hud,
          "hud.gd: режимы прицела Крест (0), Точка (1) и Скрыть (2)")


def verify_p3_21_debug_slowmo() -> None:
    player = read("scripts/player.gd")
    panel = read("scripts/core/settings_panel.gd")

    m = re.search(r"KEY_Q:\s*\n\s*if OS\.is_debug_build\(\):", player)
    check(m is not None, "player.gd: замедление по KEY_Q доступно только при OS.is_debug_build()")
    check("if action == KEY_Q and not OS.is_debug_build(): continue" in panel,
          "settings_panel.gd: клавиша KEY_Q скрыта в релизной сборке")
    settings = read("scripts/core/settings.gd")
    check("func _active_actions() -> Array:" in settings,
          "settings.gd: _active_actions() исключает KEY_Q из активных биндов в релизе")
    check("return _codes.get(key, 0 if keys.has(key) else key)" in settings,
          "settings.gd: code() проверяет активный словарь keys вместо ACTIONS")
    t_pref = read("tests/preferences.gd")
    t_fb = read("tests/feedback.gd")
    t_q = read("tests/quality.gd")
    check("Settings.fps_floor" in t_pref and "Settings.colorblind" in t_pref and "Settings.crosshair" in t_pref,
          "tests/preferences.gd: покрывает fps_floor, colorblind и crosshair")
    check("downed_label" in t_fb and "Settings.colorblind" in t_fb,
          "tests/feedback.gd: покрывает синхронизацию downed_label и палитру дальтонизма")
    check("quality.fps_floor" in t_q, "tests/quality.gd: покрывает синхронизацию fps_floor")


def verify_audit_doc() -> None:
    audit = read("docs/fps-audit.md")
    for num in (20, 21):
        ok = bool(re.search(rf"^\|\s*{num}\s*\|\s*P3\s*→\s*\*\*сделано\*\*", audit, re.M))
        check(ok, f"docs/fps-audit.md: пункт №{num} отмечен как P3 → сделано")


def main() -> int:
    verify_critique_palette_cache()
    verify_p3_20_crosshair()
    verify_p3_21_debug_slowmo()
    verify_audit_doc()

    for line in CHECKS:
        print(line)
    for line in ERRORS:
        print(line, file=sys.stderr)
    print(f"\n[fps-audit-p3] passed={len(CHECKS)} failures={len(ERRORS)}")
    return 1 if ERRORS else 0


if __name__ == "__main__":
    sys.exit(main())
