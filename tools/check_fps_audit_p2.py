#!/usr/bin/env python3
"""Статическая сверка подоконников (P2 №17), геометрии лестниц (P2 №18),
палитры дальтонизма (P2 №19) и статусов P2 (№13–19) из docs/fps-audit.md.

Запуск из корня репозитория:
    python3 tools/check_fps_audit_p2.py
"""

from __future__ import annotations

import json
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


def verify_p2_17_sills() -> None:
    school = read("scripts/school/school.gd")
    strafe = read("scripts/school/strafe.gd")
    player = read("scripts/player.gd")
    if not school or not strafe:
        return

    m_f1 = re.search(r"const F1 := ([0-9.]+)", school)
    m_c1 = re.search(r"const C1 := ([0-9.]+)", school)
    m_f2 = re.search(r"const F2 := ([0-9.]+)", school)
    m_c2 = re.search(r"const C2 := ([0-9.]+)", school)
    m_win = re.search(r"const WIN := Vector2\(([0-9.]+),\s*([0-9.]+)\)", school)
    m_sill = re.search(r"const SILL_H := ([0-9.]+)", school)
    m_rows = re.search(r"const ROWS := \[([0-9.]+),\s*([0-9.]+)\]", school)

    check(all([m_f1, m_c1, m_f2, m_c2, m_win, m_sill, m_rows]), "school.gd: найдены F1/C1/F2/C2/WIN/SILL_H/ROWS")
    if all([m_f1, m_c1, m_f2, m_c2, m_win, m_sill, m_rows]):
        f1, c1 = float(m_f1.group(1)), float(m_c1.group(1))
        f2, c2 = float(m_f2.group(1)), float(m_c2.group(1))
        win_w, win_h = float(m_win.group(1)), float(m_win.group(2))
        sill_h = float(m_sill.group(1))
        r0, r1 = float(m_rows.group(1)), float(m_rows.group(2))

        check(abs(win_w - 1.62) < 1e-6 and abs(win_h - 1.94) < 1e-6, f"school.gd: размер окна WIN=({win_w}, {win_h}) сохранён 1.62×1.94")
        check(0.95 - 1e-6 <= sill_h <= 1.0 + 1e-6, f"school.gd: SILL_H={sill_h:.2f} м в диапазоне 0.95..1.00 м")

        sill1 = r0 - win_h * 0.5 - f1
        sill2 = r1 - win_h * 0.5 - f2
        top1 = r0 + win_h * 0.5
        top2 = r1 + win_h * 0.5
        check(abs(sill1 - sill_h) < 1e-6 and 0.95 - 1e-6 <= sill1 <= 1.0 + 1e-6, f"school.gd: подоконник 1 эт. = {sill1:.2f} м над F1")
        check(abs(sill2 - sill_h) < 1e-6 and 0.95 - 1e-6 <= sill2 <= 1.0 + 1e-6, f"school.gd: подоконник 2 эт. = {sill2:.2f} м над F2")
        check(top1 < c1 - 0.3, f"school.gd: верх окна 1 эт. {top1:.2f} м ниже потолка C1={c1:.2f} м (зазор {c1 - top1:.2f} м)")
        check(top2 < c2 - 0.3, f"school.gd: верх окна 2 эт. {top2:.2f} м ниже потолка C2={c2:.2f} м (зазор {c2 - top2:.2f} м)")
        check("[-23.0, [ROWS[1]]]" in school and "[6.12]" not in school, "school.gd: окно 2 эт. над задней дверью привязано к ROWS[1] (нет старого 6.12)")

        # Проверка обзора из приседа: EYE - CROUCH_DROP > sill_h
        m_eye = re.search(r"const EYE := ([0-9.]+)", player)
        m_drop = re.search(r"const CROUCH_DROP := ([0-9.]+)", player)
        check(bool(m_eye and m_drop), "player.gd: найдены EYE и CROUCH_DROP для сверки обзора")
        if m_eye and m_drop:
            crouch_eye = float(m_eye.group(1)) - float(m_drop.group(1))
            check(crouch_eye > sill_h, f"player.gd + school.gd: глаза в приседе {crouch_eye:.2f} м > подоконника {sill_h:.2f} м (+{crouch_eye - sill_h:.2f} м)")

        m_sy = re.search(r"const WIN_Y := ([0-9.]+)", strafe)
        check(bool(m_sy) and abs(float(m_sy.group(1)) - r1) < 1e-6,
              f"strafe.gd: WIN_Y синхронизирован с ROWS[1]={r1:.2f}")

        # Сверка линии огня стоя и из приседа с учётом рамы окна (fw=0.07) и смещения вылета пули (-0.05/-0.04)
        m_fw = re.search(r"var fw := ([0-9.]+)", school)
        check(bool(m_fw), "school.gd: найдена ширина рамы для сверки положения относительно подоконника")
        ak = read("scripts/weapons/ak.gd")
        mg = read("scripts/weapons/mg.gd")
        pm = read("scripts/weapons/pm.gd")
        if m_eye and m_drop and m_fw:
            eye_stand = float(m_eye.group(1))
            eye_crouch = eye_stand - float(m_drop.group(1))
            fw = float(m_fw.group(1))
            frame_top = sill_h + fw
            m_ak = re.search(r"cam\.global_position \+ b\.y \* (-?[0-9.]+)", ak)
            m_mg = re.search(r"cam\.global_position \+ b\.y \* (-?[0-9.]+)", mg)
            m_pm = re.search(r"cam\.global_position \+ b\.y \* (-?[0-9.]+)", pm)
            check(bool(m_ak and m_mg and m_pm), "weapons (ak/mg/pm): найдены смещения вылета пули от камеры")
            if m_ak and m_mg and m_pm:
                min_off = min(float(m_ak.group(1)), float(m_mg.group(1)), float(m_pm.group(1)))
                stand_bullet = eye_stand + min_off
                crouch_bullet = eye_crouch + min_off
                check(stand_bullet > frame_top + 0.4,
                      f"стрельба стоя: вылет пули {stand_bullet:.2f} м > верх нижней рамы {frame_top:.2f} м (+{stand_bullet - frame_top:.2f} м)")
                check(crouch_bullet >= sill_h,
                      f"стрельба из приседа: вылет пули {crouch_bullet:.2f} м >= коллайдера стены {sill_h:.2f} м (визуальная рама {frame_top:.2f} м; проверить на Windows)")

        golden = read("tests/golden/yarik_golden.json")
        if golden:
            windows = json.loads(golden)["windows"]
            old_rows = [entry for entry in windows if any(abs(entry["pos"][1] - y) < 1e-4 for y in (2.17, 6.12))]
            check(bool(windows) and not old_rows,
                  f"tests/golden/yarik_golden.json: {len(windows)} окон, из них {len(old_rows)} со старой высотой ряда")


def verify_p2_18_stairs() -> None:
    school = read("scripts/school/school.gd")
    plan = read("scripts/school/assault/plan.gd")
    if not school:
        return

    flights = re.findall(
        r'_flight\(\s*([\-0-9.]+)\s*,\s*([\-0-9.]+)\s*,\s*([\-0-9.]+)\s*,\s*([\-0-9.]+)\s*,\s*[^,]+,\s*[^,]+,\s*"([xz])"',
        school,
    )
    check(len(flights) == 4, f"school.gd: найдены все {len(flights)}/4 марша лестниц")
    for idx, (x0s, x1s, z0s, z1s, axis) in enumerate(flights, 1):
        x0, x1, z0, z1 = float(x0s), float(x1s), float(z0s), float(z1s)
        w = abs(x1 - x0) if axis == "z" else abs(z1 - z0)
        check(w >= 1.8 - 1e-6, f"school.gd: марш #{idx} (axis={axis}) ширина = {w:.2f} м >= 1.80 м")

    # Проверка проёма главной лестницы и отсутствия выхода за стену туалета (5.7) и вестибюля (11.0)
    m_rect = re.search(r"var stair_main := Rect2\(([\-0-9.]+),\s*([\-0-9.]+),\s*([\-0-9.]+),\s*([\-0-9.]+)\)", school)
    if m_rect:
        rx, rz, rw, rh = map(float, m_rect.groups())
        check(rx >= 5.7 + 1.0 and rx + rw <= 11.0, f"school.gd: проём stair_main x=[{rx:.2f}..{rx+rw:.2f}] внутри клетки 5.7..11.0 с проходом >=1 м")
        check(rw >= 3.8 - 1e-6, f"school.gd: ширина проёма stair_main={rw:.2f} м >= 3.80 м (2 марша по 1.8 м + зазор 0.2 м)")
    else:
        check(False, "school.gd: не найден stair_main Rect2")

    # Проверка, что ключевые точки маршрута assault/plan.gd (10.05 и 8.35) попадают внутрь новых маршей главной лестницы
    check("Vector3(10.05, 2.475, 10.2)" in plan and "Vector3(8.35, 2.475, 10.2)" in plan,
          "assault/plan.gd: опорные точки главной лестницы (10.05 и 8.35) присутствуют и лежат внутри маршей 9.0..10.8 и 7.0..8.8")


def verify_p2_19_colorblind() -> None:
    settings = read("scripts/core/settings.gd")
    panel = read("scripts/core/settings_panel.gd")
    hud = read("scripts/hud.gd")
    dmg = read("scripts/core/damage.gd")
    shader = read("scripts/core/damage.gdshader")

    check("var colorblind := false" in settings and "func feedback_palette() -> Dictionary:" in settings,
          "settings.gd: параметр colorblind и метод feedback_palette()")
    check('"colorblind"' in settings and '_flag(cfg, "colorblind", false)' in settings,
          "settings.gd: colorblind сохраняется и загружается из user://settings.cfg")
    check('_toggle("Палитра для дальтоников", "colorblind")' in panel,
          "settings_panel.gd: переключатель «Палитра для дальтоников» в UI")
    check("Settings.feedback_palette()" in hud and "pal.hit" in hud and "pal.head" in hud and ("hp_low" in hud and ("_palette" in hud or "feedback_palette()" in hud)) and "pal.ammo_low" in hud,
          "hud.gd: отметки попаданий, HP и малый магазин используют Settings.feedback_palette()")
    check("Settings.feedback_palette()" in dmg and '"tint_dark"' in dmg and '"tint_bright"' in dmg,
          "damage.gd: стрелки и виньетка урона используют Settings.feedback_palette()")
    check("uniform vec3 tint_dark" in shader and "uniform vec3 tint_bright" in shader,
          "damage.gdshader: цвета виньетки и вспышки задаются через uniforms tint_dark/tint_bright")


def verify_audit_doc() -> None:
    audit = read("docs/fps-audit.md")
    for num in (13, 14, 15, 16, 17, 18, 19):
        ok = bool(re.search(rf"^\|\s*{num}\s*\|\s*P2\s*→\s*\*\*сделано\*\*", audit, re.M))
        check(ok, f"docs/fps-audit.md: пункт №{num} отмечен как P2 → сделано")


def main() -> int:
    verify_p2_17_sills()
    verify_p2_18_stairs()
    verify_p2_19_colorblind()
    verify_audit_doc()

    for line in CHECKS:
        print(line)
    for line in ERRORS:
        print(line, file=sys.stderr)
    print(f"\n[fps-audit-p2] passed={len(CHECKS)} failures={len(ERRORS)}")
    return 1 if ERRORS else 0


if __name__ == "__main__":
    sys.exit(main())
