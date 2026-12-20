"""Produce one offline Russian report and the I-13 trial table."""
import argparse
import base64
import html
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from officer_lab_report import angle, csv_text, dataset, display, media, vector, yes
from verify_comparison import compare


def read(folder):
    settings, rows, checks, performance, frames, events = dataset(folder)
    indexed = {row["id"]: row for row in rows}
    for name, row in indexed.items():
        active = [f for f in frames[name] if int(f["tick"]) >= 0 and yes(f, "grip_required")]
        row["grip_before_ik_cm_required"] = round(max((float(f["grip_before_ik_cm"]) for f in active), default=0), 3)
        row["grip_after_ik_cm_required"] = round(max((float(f["grip_after_ik_cm"]) for f in active), default=0), 3)
        row["accepted_balance_impulse_ns"] = round(sum(math.hypot(*vector(e, "vector")) for e in events[name]
                                                       if e["detail"] == "balance"), 3) if row["method"] == "A" else ""
        row["lowest_pelvis_cm"] = round(100 * min(float(f["pelvis_y"]) for f in frames[name] if int(f["tick"]) >= 0), 3)
    return settings, indexed, checks, performance, frames, events


def pair_results(data):
    _, rows, _, _, frames, events = data
    usable = []
    differences = []
    for name, row in rows.items():
        if not yes(row, "block"):
            continue
        open_name = name.replace("-block", "-open")
        first = next(e for e in events[name] if e["kind"] == "input")
        second = next(e for e in events[open_name] if e["kind"] == "input")
        before = max(math.dist(vector(a, "pelvis"), vector(b, "pelvis"))
                     for a, b in zip(frames[name], frames[open_name]) if int(a["tick"]) < 0)
        impact = math.dist(vector(first, "point"), vector(second, "point"))
        if yes(first, "flag") and yes(second, "flag") and max(before, impact) <= .001:
            usable.append((open_name, name))
        else:
            causes = []
            if not yes(first, "flag") or not yes(second, "flag"):
                causes.append("начальное пересечение")
            if before > .001:
                causes.append(f"расхождение таза до воздействия {display(round(before * 1000, 1))} мм")
            if impact > .001:
                causes.append(f"расхождение точек воздействия {display(round(impact * 1000, 1))} мм")
            differences.append(f"{name[:3]} ({', '.join(causes)})")
    return usable, differences


def table_row(*values):
    return "<tr>" + "".join(f"<td>{display(value)}</td>" for value in values) + "</tr>"


def summary_rows(rows):
    columns = ("variant", "id", "accepted_balance_impulse_ns", "corrective_step_ms", "foot_block_solver_ticks",
               "lowest_pelvis_cm", "grip_before_ik_cm_required", "grip_after_ik_cm_required", "max_aim_delta_deg",
               "aim_return_ms", "max_root_step_cm", "hits", "fall_commands", "control_return_ms", "forbidden_shots")
    for row in rows:
        yield table_row(*(row[key] for key in columns))


def playback(folder, data, output):
    settings, _, _, _, frames, _ = data
    player = media(settings, folder, output, frames)
    for trial, captured in player["video"].items():
        control = frames["B-control" if trial.startswith("B") else "A01-control"]
        trace = player["traces"].get(trial)
        if trace is None:
            trace = [[round(float(frame["pelvis_x"]) * 100, 2), round(float(frame["grip_after_ik_cm"]), 2),
                      round(angle(vector(frame, "axis"), vector(ref, "axis")), 2)]
                     for frame, ref in zip(frames[trial], control)]
        captured["trace"] = [sample[:3] + [round(float(f["grip_before_ik_cm"]), 2)]
                             for sample, f in zip(trace, frames[trial])]
    return player["video"]


def write_report(d2, rootmotion, output, ci, demo_ci):
    compare(d2, rootmotion)
    left, right = read(d2), read(rootmotion)
    rows = [*left[1].values(), *right[1].values()]
    csv = csv_text(rows)
    output.mkdir(parents=True, exist_ok=True)
    (output / "i13-trials.csv").write_text(csv, encoding="utf-8-sig", newline="")
    settings_json = json.dumps({"d2": left[0], "rootmotion": right[0], "run": ci,
                                "packages": {"PuppetMaster": "1.5", "Final IK": "2.5"}},
                               ensure_ascii=False, indent=2) + "\n"
    (output / "i13-settings.json").write_text(settings_json, encoding="utf-8")

    pairs, excluded = pair_results(right)
    candidate = right[1]
    opening = candidate["A01-open"]
    blocked = candidate["A01-block"]
    ordinary = candidate["A01-control"]
    grip = max(row["grip_after_ik_cm_required"] for row in candidate.values())
    faults = sum(row["screening_fault"] for row in candidate.values())
    root_shots = sum(row["forbidden_shots"] for row in candidate.values())
    steps = sum(bool(candidate[blocked_id]["corrective_step_ms"] or candidate[open_id]["corrective_step_ms"])
                for open_id, blocked_id in pairs)
    verdict = ("D2 остаётся исходной точкой. RootMotion принял воздействие, а преимущества по шагу, хвату и возврату управления вместе не подтвердились."
               if grip > 3 or faults or steps == 0 or len(pairs) < 5 else
               "В этой матрице RootMotion показал реактивное изменение шага с хватом в пределах допуска. Следующий замер нужен на ПК владельца.")
    flaws = (f"В пригодных для сравнения парах изменение постановки стопы относительно контроля отмечено в {steps} из {len(pairs)}. "
             f"Тиков физического контакта стоп с тумбой в A01 у RootMotion {blocked['foot_block_solver_ticks']}. "
             f"Критерии скачка таза, проникновения или запрещённого выстрела сработали в {faults} дублях RootMotion.")
    if excluded:
        flaws += f" За допуском 1 мм или с исходным пересечением оказались {', '.join(excluded)}. Эти замеры сохранены в CSV."
    support_names = {"left": "левая стопа", "right": "правая стопа", "both": "обе стопы", "none": "без опоры"}
    for name in ("A03-open", "A04-open"):
        d2_support = left[1][name]["support_at_input"]
        candidate_support = candidate[name]["support_at_input"]
        if d2_support != candidate_support:
            flaws += (f" В {name} фаза клипа совпала. Опора перед импульсом у D2 — {support_names[d2_support]}, "
                      f"у RootMotion — {support_names[candidate_support]}.")
    b_rows = []
    for name in ("B-control", "B49", "B50", "B-series", "B-rise", "B-dead"):
        baseline = left[1][name]
        active = candidate[name]
        b_rows.append(table_row(name, f"{baseline['hits']} / {active['hits']}",
                                f"{baseline['fall_commands']} / {active['fall_commands']}",
                                f"{display(baseline['control_return_ms'])} / {display(active['control_return_ms'])}",
                                f"{display(baseline['max_aim_deviation_first_reaction_deg'])} / {display(active['max_aim_deviation_first_reaction_deg'])}"))
    settings = right[0]
    facts = [
        ("Редактор и плеер", f"Unity {settings['unity']} · {settings['resolution']} · {settings['graphics']}"),
        ("Риг", f"{len(settings['bones'])} костей, {settings['segmentCount']} тел, {settings['bodyMass']:g} кг"),
        ("Аватар", f"{settings['avatar']} · isValid {settings['avatarValidity']} · isHuman {settings['avatarHuman']}"),
        ("Физика", f"60 Гц, решатель {settings['solverPosition']} / {settings['solverVelocity']}, трение {settings['floorDynamicFriction']:g}"),
    ]
    if right[3] and left[3]:
        for label, data in (("D2 p50 / p95 / p99", left), ("RootMotion p50 / p95 / p99", right)):
            sizes = " / ".join(display(float(data[3][0][key])) for key in ("p50_ms", "p95_ms", "p99_ms"))
            facts.append((label, f"{sizes} мс · B50 без записи видео"))
    check_names = {"camera_shift": "смена камеры", "reset_1": "первый сброс", "before_second_reset": "падение перед повторным сбросом", "reset_2": "повторный сброс"}
    checks = ", ".join(f"{check_names.get(row['id'], row['id'])} — {'OK' if yes(row, 'passed') else 'сбой'}" for row in right[2])
    render = (rootmotion / "renderer.txt").read_text() if (rootmotion / "renderer.txt").exists() else ""
    device = next((line.split(":", 1)[1].strip() for line in render.splitlines() if line.startswith("OpenGL renderer string:")), "рендер Wine")
    report = output / "index.html"
    media_payload = {"d2": playback(d2, left, report), "rootmotion": playback(rootmotion, right, report)}
    data = {
        "VERDICT": verdict,
        "IMPACT": (f"В A01 к груди приложены {display(opening['accepted_balance_impulse_ns'])} Н·с в свободном дубле и "
                   f"{display(blocked['accepted_balance_impulse_ns'])} Н·с с тумбой. Штатный кинематический D2 принял 0 Н·с."),
        "BALANCE": flaws,
        "GRIP": (f"В спокойной стойке RootMotion зазор до опоры левой кисти достигал {display(ordinary['grip_before_ik_cm_required'])} см до IK "
                 f"и {display(ordinary['grip_after_ik_cm_required'])} см после. Винтовка закреплена на правой кисти. "
                 "Final IK корректирует положение левой кисти на изображении после шага PhysX."),
        "GAME": (f"Команды падения выдаёт штатный обработчик попаданий. В опытах A он отключён. "
                 f"В опытах B у RootMotion зарегистрировано {root_shots} запрещённых выстрелов. "
                 "Восстановление управления фиксируется по состоянию игры, возврат оси ствола — по траектории."),
        "HIGHLIGHTS": (f"В B49 D2 устойчив, а управление вернулось через {display(left[1]['B49']['control_return_ms'])} мс. "
                       f"В B-rise зазор RootMotion при требуемом хвате достиг {display(candidate['B-rise']['grip_after_ik_cm_required'])} см. "
                       f"В B50 корень RootMotion переместился за один тик на {display(candidate['B50']['max_root_step_cm'])} см, "
                       f"максимальный сдвиг видимого таза за тик составил {display(candidate['B50']['max_pelvis_step_cm'])} см."),
        "CHECKS": checks,
        "DEVICE": f"{settings['cpu']}, {device}, Wine. Нативный прогон на ПК владельца остаётся открытым.",
        "RUN_LINK": ci,
        "DEMO_LINK": demo_ci,
        "REVISION": settings["source"][:12],
    }
    subs = {key: html.escape(value, quote=True) for key, value in data.items()}
    subs.update({"TRIALS": "\n".join(summary_rows(rows)), "GAME_TRIALS": "\n".join(b_rows),
                 "SETTINGS": "".join(f"<div><dt>{html.escape(k)}</dt><dd>{html.escape(v)}</dd></div>" for k, v in facts),
                 "CSV": "data:text/csv;charset=utf-8;base64," + base64.b64encode(csv.encode("utf-8-sig")).decode("ascii"),
                 "SETTINGS_JSON": "data:application/json;base64," + base64.b64encode(settings_json.encode()).decode("ascii"),
                 "MEDIA": json.dumps(media_payload, ensure_ascii=False, separators=(",", ":")).replace("<", "\\u003c")})
    template = Path(__file__).with_suffix(".html").read_text(encoding="utf-8")
    for key, value in subs.items():
        template = template.replace("{{" + key + "}}", value)
    report.write_text(template, encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("d2", type=Path)
    parser.add_argument("rootmotion", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--ci", required=True)
    parser.add_argument("--demo-ci", required=True)
    args = parser.parse_args()
    write_report(args.d2, args.rootmotion, args.output, args.ci, args.demo_ci)


if __name__ == "__main__":
    main()
