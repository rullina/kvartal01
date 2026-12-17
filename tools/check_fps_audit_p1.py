#!/usr/bin/env python3
"""Статическая сверка констант, аудио-ассетов и контрактов P1 (№6–12) из docs/fps-audit.md.

Запуск из корня репозитория:
    python3 tools/check_fps_audit_p1.py
"""

from __future__ import annotations

import math
import re
import struct
import sys
import wave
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


def verify_p1_6_checkpoints() -> None:
    store = read("scripts/core/checkpoint_store.gd")
    check('"run": "Коридор"' in store and '"defense": "Кабинет 203"' in store and '"stairs": "Главная лестница"' in store,
          "checkpoint_store.gd: контрольные точки для лестницы, коридора и обороны 203")
    check("HASH_SHA256" in store and 'const FILE := "user://checkpoint.save"' in store,
          "checkpoint_store.gd: слот user://checkpoint.save с SHA-256")
    check((ROOT / "tests/checkpoint.tscn").exists(), "tests/checkpoint.tscn существует")


def verify_p1_7_objectives() -> None:
    obj = read("scripts/core/objectives.gd")
    check('"ЦЕЛЬ"' in obj and "func _draw_marker(" in obj and "Settings.marker" in obj,
          "objectives.gd: постоянная плашка ЦЕЛЬ и отключаемая 3D-метка")


def verify_p1_8_help_overlay() -> None:
    hud = read("scripts/hud.gd")
    panel = read("scripts/core/settings_panel.gd")
    check("info.text" not in hud, "hud.gd: постоянная плашка справки info.text отсутствует в бою")
    check('"Управление"' in panel and "Settings.ACTIONS" in panel,
          "settings_panel.gd: справка и перенос клавиш вынесены в паузу/настройки")


def verify_p1_9_ui_scale() -> None:
    proj = read("project.godot")
    settings = read("scripts/core/settings.gd")
    check('window/stretch/mode="canvas_items"' in proj and 'window/stretch/aspect="expand"' in proj,
          "project.godot: включены canvas_items и expand для масштабирования HUD")
    check("func _scale_ui()" in settings and "content_scale_size" in settings,
          "settings.gd: динамическое масштабирование UI под размер окна")


def verify_p1_10_fps_floor() -> None:
    quality = read("scripts/quality.gd")
    settings = read("scripts/core/settings.gd")
    panel = read("scripts/core/settings_panel.gd")
    m = re.search(r"^const\s+FPS_FLOOR\s*:=\s*([0-9.]+)", quality, re.M)
    val = float(m.group(1)) if m else 0.0
    check(50.0 <= val <= 55.0, f"quality.gd: дефолт FPS_FLOOR={val} в диапазоне 50–55")
    check("var fps_floor := FPS_FLOOR" in quality and "if fps < fps_floor" in quality,
          "quality.gd: используется динамический порог fps_floor")
    check('"--fps-floor="' in quality, "quality.gd: поддерживается CLI-ключ --fps-floor= для замеров")
    check("var fps_floor := 50" in settings and '"fps_floor", 50, 30, 60' in settings and '"fps_floor"' in settings,
          "settings.gd: fps_floor (30–60, дефолт 50) сохраняется в user://settings.cfg")
    check("Settings.fps_floor" in panel and "Порог авто-качества" in panel,
          "settings_panel.gd: слайдер порога авто-качества (FPS) в настройках")


def verify_p1_11_footsteps() -> None:
    fs = read("scripts/sound/footsteps.gd")
    weather = read("scripts/sound/weather.gd")
    expected = {"grass": 4, "metal": 4, "water": 3, "wood": 4, "glass": 4, "gravel": 4}
    for kind, count in expected.items():
        check(f'"{kind}": {count}' in fs, f"footsteps.gd: поверхность {kind} имеет {count} варианта")
        for i in range(count):
            wav_path = ROOT / f"audio/sfx/step_{kind}{i}.wav"
            if not wav_path.exists():
                check(False, f"WAV отсутствует: {wav_path.name}")
                continue
            with wave.open(str(wav_path), "rb") as w:
                ch, sw, sr, nframes = w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes()
                raw = w.readframes(nframes)
            dur = nframes / float(sr) if sr else 0.0
            samples = struct.unpack(f"<{nframes}h", raw) if sw == 2 and ch == 1 else ()
            peak = max((abs(s) for s in samples), default=0) / 32767.0
            rms = math.sqrt(sum(s * s for s in samples) / max(1, len(samples))) / 32767.0
            check(
                ch == 1 and sw == 2 and sr == 44100 and dur > 0.2 and 0.06 < rms < 0.8 and peak <= 0.99,
                f"WAV {wav_path.name}: mono 44.1kHz {dur:.2f}s peak={peak:.2f} rms={rms:.3f}",
            )
    check('"wood", "parquet": return "wood"' in fs and '"glass", "shards": return "glass"' in fs and '"gravel", "dirt", "soil": return "gravel"' in fs,
          "footsteps.gd: kind_of() маппит wood/parquet, glass/shards, gravel/dirt/soil")
    check('"parquet"' in weather and '"glass"' in weather and '"gravel"' in weather,
          "weather.gd: surface_of() распознаёт wood/parquet, glass, gravel/dirt")


def verify_audit_doc() -> None:
    audit = read("docs/fps-audit.md")
    for num in (6, 7, 8, 9, 10, 11, 12):
        ok = bool(re.search(rf"^\|\s*{num}\s*\|\s*P1\s*→\s*\*\*сделано\*\*", audit, re.M))
        check(ok, f"docs/fps-audit.md: пункт №{num} отмечен как P1 → сделано")


def main() -> int:
    verify_p1_6_checkpoints()
    verify_p1_7_objectives()
    verify_p1_8_help_overlay()
    verify_p1_9_ui_scale()
    verify_p1_10_fps_floor()
    verify_p1_11_footsteps()
    verify_audit_doc()

    for line in CHECKS:
        print(line)
    for line in ERRORS:
        print(line, file=sys.stderr)
    print(f"\n[fps-audit-p1] passed={len(CHECKS)} failures={len(ERRORS)}")
    return 1 if ERRORS else 0


if __name__ == "__main__":
    sys.exit(main())
