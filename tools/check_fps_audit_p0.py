#!/usr/bin/env python3
"""Статическая сверка констант, геометрии и контрактов P0 из docs/fps-audit.md.

Запуск из корня репозитория:
    python3 tools/check_fps_audit_p0.py

Проверяет без запуска Godot:
  - Пункт 1 (school): размеры проёмов в вызовах D1, D2 и _ext в school.gd,
    выражения для размеров наличников и зазор относительно капсулы игрока.
  - Пункт 2 (core): настройки (FOV 70-110, чувствительность, инверсия Y, громкость,
    субтитры, перенос клавиш, user://settings.cfg) и отсутствие зашитой клавиши B в hud.gd.
  - Пункт 3 (core): пауза по KEY_ESCAPE через get_tree().paused и PROCESS_MODE_ALWAYS.
  - Пункт 5 (core): порог LOW_HP, признаки визуальной и звуковой обратной связи
    и сигнатура player.damage(amount, origin).
  - Статусы P0 в docs/fps-audit.md.
"""

from __future__ import annotations

import ast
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


def parse_const(src: str, name: str) -> float | None:
    m = re.search(rf"^const\s+{re.escape(name)}\s*:=\s*([0-9.]+)", src, re.M)
    return float(m.group(1)) if m else None


def eval_num(expr: str, env: dict[str, float]) -> float:
    node = ast.parse(expr.strip(), mode="eval").body

    def _eval(n):
        if isinstance(n, ast.Constant) and isinstance(n.value, (int, float)):
            return float(n.value)
        if isinstance(n, ast.Name) and n.id in env:
            return env[n.id]
        if isinstance(n, ast.UnaryOp) and isinstance(n.op, ast.USub):
            return -_eval(n.operand)
        if isinstance(n, ast.BinOp):
            l, r = _eval(n.left), _eval(n.right)
            if isinstance(n.op, ast.Add):
                return l + r
            if isinstance(n.op, ast.Sub):
                return l - r
            if isinstance(n.op, ast.Mult):
                return l * r
            if isinstance(n.op, ast.Div):
                return l / r
        raise ValueError(f"Unsupported expression: {expr}")

    return _eval(node)


def verify_p0_1_doors() -> None:
    school = read("scripts/school/school.gd")
    player = read("scripts/player.gd")
    if not school or not player:
        return

    f1 = parse_const(school, "F1")
    f2 = parse_const(school, "F2")
    door_w = parse_const(school, "DOOR_W")
    door_h = parse_const(school, "DOOR_H")

    # Капсула игрока в player.gd: radius = 0.29 => диаметр 0.58 м
    m_rad = re.search(r"radius\s*=\s*([0-9.]+)", player)
    check(door_w is not None and door_w >= 1.2, f"school.gd: DOOR_W={door_w} >= 1.2 м")
    check(door_h is not None and door_h >= 2.3, f"school.gd: DOOR_H={door_h} >= 2.3 м")
    if m_rad and door_w is not None:
        capsule_d = float(m_rad.group(1)) * 2.0
        check(door_w >= 2.0 * capsule_d, f"school.gd: DOOR_W={door_w} >= 2 * диаметр капсулы ({capsule_d:.2f} м)")
    else:
        check(False, "player.gd и school.gd: для сверки зазора нужны радиус капсулы и DOOR_W")

    if None in (f1, f2, door_w, door_h):
        check(False, "school.gd: для сверки проёмов нужны F1, F2, DOOR_W и DOOR_H")
        return
    env = {"F1": f1, "F2": f2, "DOOR_W": door_w, "DOOR_H": door_h}

    # Проверка всех D1.call(...) и D2.call(...)
    d_calls = re.findall(r"(D[12])\.call\(([^)]+)\)", school)
    d_raw = len(re.findall(r"D[12]\.call\(", school))
    check(len(d_calls) == d_raw and len(d_calls) >= 12, f"school.gd: разобраны все {len(d_calls)}/{d_raw} внутренних дверей D1/D2")
    for kind, raw_args in d_calls:
        parts = [x.strip() for x in raw_args.split(",")]
        c = eval_num(parts[0], env)
        w = eval_num(parts[1], env) if len(parts) >= 2 else env["DOOR_W"]
        h = eval_num(parts[2], env) if len(parts) >= 3 else env["DOOR_H"]
        is_toilet = abs(c - 4.3) < 0.05
        if is_toilet:
            check(
                0.9 <= w <= 1.0 and h >= 2.3,
                f"school.gd: дверь подсобки/туалета {kind}({c}) = {w:.2f}x{h:.2f} м (норма 0.9–1.0 x >=2.3)",
            )
        else:
            check(
                w >= 1.2 and h >= 2.3,
                f"school.gd: боевая/сюжетная дверь {kind}({c}) = {w:.2f}x{h:.2f} м (норма >=1.2x2.3)",
            )

    # Проверка наружных дверей в _ext(...)
    ext_doors = re.findall(r"_ext\([^\n]+,\s*\[\s*\[([^\]]+)\]\s*\]\s*\)", school)
    check(len(ext_doors) == 2, f"school.gd: найдено {len(ext_doors)} наружных двери (_ext)")
    for raw in ext_doors:
        parts = [x.strip() for x in raw.split(",")]
        c = eval_num(parts[0], env)
        w = eval_num(parts[1], env)
        y0 = eval_num(parts[2], env)
        y1 = eval_num(parts[3], env)
        h = y1 - y0
        check(
            w >= 1.2 and h >= 2.3 - 1e-6,
            f"school.gd: наружная дверь c={c} = {w:.2f}x{h:.2f} м (норма >=1.2x2.3)",
        )

    # Проверка синхронности косяков и створок в _door_frames
    m_leaf = re.search(r"elif\s+h\.size\.x\s*<=\s*([0-9.]+)\s+and\s+h\.size\.y\s*<=\s*([0-9.]+)", school)
    check(
        m_leaf is not None and float(m_leaf.group(1)) >= env["DOOR_W"] and float(m_leaf.group(2)) >= env["DOOR_H"],
        "school.gd: пределы размеров в _door_frames включают DOOR_W и DOOR_H",
    )
    check(
        "c + b.x * (h.size.x * 0.5 + 0.04)" in school and "c + Vector3(0, h.size.y + 0.04, 0)" in school,
        "school.gd: наличники в _door_frames вычисляются динамически от h.size.x и h.size.y",
    )


def verify_p0_2_settings() -> None:
    settings = read("scripts/core/settings.gd")
    panel = read("scripts/core/settings_panel.gd")
    hud = read("scripts/hud.gd")
    check('const FILE := "user://settings.cfg"' in settings, "settings.gd: хранение в user://settings.cfg")
    check('"fov", 94, 70, 110' in settings, "settings.gd: диапазон FOV 70–110° (дефолт 94°)")
    check("var sensitivity" in settings and "var invert_y" in settings and "var subtitles" in settings,
          "settings.gd: чувствительность, инверсия Y и субтитры присутствуют")
    check("func bind_key(" in settings and "func key_name(" in settings,
          "settings.gd: перенос клавиш и отображение имён клавиш")
    check('"Master"' in settings and '"Voice"' in settings and '"Music"' in settings,
          "settings.gd: регулировка громкости по шинам")
    check("Settings.fov" in panel and "Settings.sensitivity" in panel and "_bind" in panel,
          "settings_panel.gd: UI настроек FOV, чувствительности и клавиш")
    check(
        "Settings.key_name(KEY_B)" in hud and 'B — начать заново' not in hud,
        "hud.gd: экран смерти использует Settings.key_name(KEY_B) вместо зашитой клавиши B",
    )


def verify_p0_3_pause() -> None:
    menu = read("scripts/core/menu.gd")
    check("process_mode = Node.PROCESS_MODE_ALWAYS" in menu, "menu.gd: работает при паузе дерева")
    check("KEY_ESCAPE" in menu and "get_tree().paused = true" in menu and "get_tree().paused = false" in menu,
          "menu.gd: пауза и снятие паузы по Esc через get_tree().paused")
    check("game.player.held = false" in menu and "game.player.aim = false" in menu,
          "menu.gd: сброс зажатых кнопок при входе в паузу")


def verify_p0_5_damage_feedback() -> None:
    dmg = read("scripts/core/damage.gd")
    shader = read("scripts/core/damage.gdshader")
    player = read("scripts/player.gd")
    check("const LOW_HP := 30.0" in dmg, "damage.gd: порог низкого здоровья LOW_HP = 30.0")
    check("func _draw_arrows(" in dmg and "screen_direction(" in dmg,
          "damage.gd: 2D-стрелки направления урона на краях экрана")
    check("func _heartbeat(" in dmg and 'heartbeat.bus = "UI"' in dmg,
          "damage.gd: пульс-звук при низком здоровье на шине UI")
    check("mix(scene, vec3(gray), critical" in shader and "smoothstep(" in shader,
          "damage.gdshader: обесцвечивание и виньетка по краям")
    check("func damage(amount: float, origin := Vector3.INF)" in player,
          "player.gd: damage(amount, origin) передаёт источник урона")
    # Текстовая сверка известных однострочных вызовов. Разлитой огонь не имеет точечного источника.
    no_origin: list[str] = []
    for gd in sorted((ROOT / "scripts").rglob("*.gd")):
        rel = gd.relative_to(ROOT).as_posix()
        for idx, line in enumerate(gd.read_text(encoding="utf-8").splitlines(), 1):
            m = re.search(r"\b(?:player\.)?damage\((.+)", line)
            if not m or line.lstrip().startswith(("func ", "#", "set_damage", "reset_damage")):
                continue
            if "func " in line or "set_damage(" in line or "reset_damage(" in line:
                continue
            if "," not in m.group(1) and rel != "scripts/school/fire/exposure.gd":
                no_origin.append(f"{rel}:{idx}")
    check(not no_origin, f"damage(): однострочные вызовы без origin вне разлитого огня ({', '.join(no_origin) or 'нет'})")


def verify_audit_doc() -> None:
    audit = read("docs/fps-audit.md")
    for num in (1, 2, 3, 5):
        ok = bool(re.search(rf"^\|\s*{num}\s*\|\s*P0\s*→\s*\*\*сделано\*\*", audit, re.M))
        check(ok, f"docs/fps-audit.md: пункт №{num} отмечен как P0 → сделано")
    ok4 = bool(re.search(r"^\|\s*4\s*\|\s*P0→отложено", audit, re.M))
    check(ok4, "docs/fps-audit.md: пункт №4 оставлен в статусе P0→отложено")


def main() -> int:
    verify_p0_1_doors()
    verify_p0_2_settings()
    verify_p0_3_pause()
    verify_p0_5_damage_feedback()
    verify_audit_doc()

    for line in CHECKS:
        print(line)
    for line in ERRORS:
        print(line, file=sys.stderr)
    print(f"\n[fps-audit-p0] passed={len(CHECKS)} failures={len(ERRORS)}")
    return 1 if ERRORS else 0


if __name__ == "__main__":
    sys.exit(main())
