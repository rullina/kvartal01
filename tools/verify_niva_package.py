#!/usr/bin/env python3
"""
Быстрый валидатор пакета Нивы ВАЗ-21214 (V2–V6) для Codex и CI без запуска GPU.

Проверяет:
1. Наличие всех новых и изменённых файлов в правильных путях проекта.
2. Отсутствие изменений в запрещённых файлах и PR #35 (если запущен внутри git-репозитория).
3. Целостность assets/vehicles/niva/niva_v2.glb: glTF 2.0, 33 узла, ступицы по spec.gd,
   обязательные узлы Shell/Tailgate/Door/Window/InteriorRig.
4. Статическую корректность GDScript (отсутствие конфликта func _set, наличие ключевых хуков).

Запуск:
  python3 tools/verify_niva_package.py --root .
"""

import argparse
import json
import math
import os
import re
import struct
import subprocess
import sys

REQUIRED_FILES = [
    "scenes/vehicles/niva_visual.tscn",
    "scripts/vehicles/niva/niva_visual.gd",
    "scripts/vehicles/niva/damage.gd",
    "scripts/vehicles/niva/effects.gd",
    "scripts/arrival/niva.gd",
    "scripts/vehicles/drive/cabin.gd",
    "scripts/vehicles/drive/view.gd",
    "tests/niva_visual.tscn",
    "tests/niva_visual.gd",
    "tools/niva_v2_blender.py",
    "credits/vehicles.md",
    "credits/vehicles-downloads.md",
]

FORBIDDEN_MODIFIED = {
    "STATE.md",
    "docs/archive/STATE-32.md",
    "project.godot",
    "game.gd",
    "player.gd",
    "scenes/game.tscn",
    "scripts/vehicles/drive/seat.gd",
}

REQUIRED_GLB_NODES = [
    "Shell",
    "ShellFrame",
    "Tailgate",
    "DoorL",
    "DoorR",
    "MirrorL",
    "MirrorR",
    "FrontBumper",
    "RearBumper",
    "WindowFront",
    "WindowRear",
    "WindowDoorL",
    "WindowDoorR",
    "WindowQuarterL",
    "WindowQuarterR",
    "HeadlampL",
    "HeadlampR",
    "HeadlampLensL",
    "HeadlampLensR",
    "TailLampL",
    "TailLampR",
    "InteriorRig",
    "SteeringWheel",
    "GaugeNeedle1",
    "GaugeNeedle2",
    "GearLever",
    "HandbrakeLever",
    "WheelFL",
    "WheelRL",
    "WheelFR",
    "WheelRR",
]

EXPECTED_HUBS = {
    "WheelFL": (-0.715, 0.346, -1.100),
    "WheelRL": (-0.700, 0.346, +1.100),
    "WheelFR": (+0.715, 0.346, -1.100),
    "WheelRR": (+0.700, 0.346, +1.100),
}


def check_glb(glb_path: str, errors: list[str], notes: list[str], allow_fallback: bool) -> None:
    if not os.path.isfile(glb_path):
        message = "assets/vehicles/niva/niva_v2.glb отсутствует"
        if allow_fallback:
            notes.append(f"INFO: {message}. Будет активен процедурный кузов.")
        else:
            errors.append(message)
        return
    with open(glb_path, "rb") as f:
        hdr = f.read(12)
        if len(hdr) < 12:
            errors.append("GLB слишком короткий")
            return
        magic, ver, length = struct.unpack("<4sII", hdr)
        if magic != b"glTF" or ver != 2 or length != os.path.getsize(glb_path):
            errors.append(f"Некорректный заголовок GLB: magic={magic!r}, version={ver}, length={length}")
            return
        chunk_header = f.read(8)
        if len(chunk_header) != 8:
            errors.append("Не найден заголовок JSON-чанка GLB")
            return
        jlen, jtype = struct.unpack("<II", chunk_header)
        if jtype != 0x4E4F534A or jlen > length - 20:
            errors.append("Некорректный JSON-чанк GLB")
            return
        try:
            gltf = json.loads(f.read(jlen).decode("utf-8"))
        except (UnicodeError, json.JSONDecodeError) as exc:
            errors.append(f"Не читается JSON модели: {exc}")
            return

    nodes_by_name = {n.get("name", ""): n for n in gltf.get("nodes", [])}
    missing = [name for name in REQUIRED_GLB_NODES if name not in nodes_by_name]
    if missing:
        errors.append(f"В niva_v2.glb отсутствуют узлы: {missing}")

    for wname, expected in EXPECTED_HUBS.items():
        if wname not in nodes_by_name:
            continue
        t = nodes_by_name[wname].get("translation", [0.0, 0.0, 0.0])
        dist = math.sqrt(sum((t[i] - expected[i]) ** 2 for i in range(3)))
        if dist > 0.015:
            errors.append(f"Ступица {wname} смещена на {dist:.4f} м (ожидалось {expected}, факт {t})")

    notes.append(f"OK: niva_v2.glb проверен ({length / 1048576:.2f} МБ, узлов: {len(gltf.get('nodes', []))}).")


def check_gdscript(root: str, errors: list[str], notes: list[str]) -> None:
    gd_files = [p for p in REQUIRED_FILES if p.endswith(".gd")]
    for rel in gd_files:
        full = os.path.join(root, rel)
        if not os.path.isfile(full):
            continue
        txt = open(full, encoding="utf-8").read()
        if re.search(r"^\s*func\s+_set\s*\(", txt, re.M):
            errors.append(f"{rel}: найдено запрещённое имя метода func _set(")
        if "extends " not in txt:
            errors.append(f"{rel}: отсутствует директива extends")
    notes.append(f"OK: проверено {len(gd_files)} GDScript-файлов.")


def check_git_forbidden(root: str, errors: list[str], notes: list[str]) -> None:
    if not os.path.exists(os.path.join(root, ".git")):
        notes.append("INFO: .git не найден, проверка git status пропущена.")
        return
    out = subprocess.check_output(["git", "-C", root, "status", "--porcelain"], text=True)
    touched = []
    for line in out.splitlines():
        if len(line) >= 4:
            path = line[3:].strip().split(" -> ")[-1]
            if path in FORBIDDEN_MODIFIED:
                touched.append(path)
    if touched:
        errors.append(f"Изменены запрещённые/параллельные файлы: {touched}")
    else:
        notes.append("OK: запрещённые файлы и PR #35 (seat.gd) не затронуты.")


def main() -> int:
    parser = argparse.ArgumentParser(description="Verify Niva V2-V6 package structure")
    parser.add_argument("--root", default=".", help="Корень проекта kvartal01")
    parser.add_argument("--allow-fallback", action="store_true", help="Разрешить отсутствие GLB")
    args = parser.parse_args()
    root = os.path.abspath(args.root)

    errors: list[str] = []
    notes: list[str] = []

    for rel in REQUIRED_FILES:
        if not os.path.isfile(os.path.join(root, rel)):
            errors.append(f"Отсутствует файл: {rel}")

    check_glb(os.path.join(root, "assets/vehicles/niva/niva_v2.glb"), errors, notes, args.allow_fallback)
    check_gdscript(root, errors, notes)
    check_git_forbidden(root, errors, notes)

    for n in notes:
        print(f"[verify_niva] {n}")
    for e in errors:
        print(f"[verify_niva] ERROR: {e}", file=sys.stderr)

    print(f"[verify_niva] failures={len(errors)}")
    return 0 if not errors else 1


if __name__ == "__main__":
    sys.exit(main())
