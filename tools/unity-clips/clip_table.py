#!/usr/bin/env python3
"""Таблица клипов Rocketbox → Humanoid (U-30) и проверка, что ни одна ссылка на клип не потеряна.

  python3 tools/unity-clips/clip_table.py build   # перезаписать docs/unity/clip-table.csv и .md
  python3 tools/unity-clips/clip_table.py check   # проверить без записи (код 1 при расхождении)

Источники:
  tests/vectors/clips.json  выгрузка из Godot (tools/unity-clips/export_clips.sh): клипы обеих библиотек
                            и то, какие клипы реально выбирают actor.gd, body.gd и толпа;
  scripts/**/*.gd           статический обход: каждая строка "rb/…", "cb/…", "crowd/…" и имена клипов
                            в трёх потребителях (actor.gd, weapons/body.gd, arrival/audience.gd);
  tools/unity-assets/rocketbox.py  карта Humanoid (какие кости клипа Unity перенесёт, а какие нет).

check падает, если: ссылка на клип указывает на несуществующий клип; в проекте появился новый скрипт,
который подключает библиотеки клипов; в коде появилось новое место, где имя клипа собирается из частей,
или оно перестало выдавать ожидаемые клипы; клип с кривым именем для Unity; таблица в Git устарела.
Зависит только от Python 3, Godot не нужен."""
import csv
import glob
import io
import json
import os
import re
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "unity-assets"))
VECTORS = os.path.join(ROOT, "tests", "vectors", "clips.json")
CSV_OUT = os.path.join(ROOT, "docs", "unity", "clip-table.csv")
MD_OUT = os.path.join(ROOT, "docs", "unity", "clip-table.md")

# Скрипты, которые подключают библиотеки клипов Rocketbox. Любой другой с add_animation_library / rocketbox_*.res — ошибка.
CONSUMERS = {
    "scripts/actors/actor.gd": ("rb", "cb"),
    "scripts/weapons/body.gd": ("cb",),
    "scripts/arrival/audience.gd": ("rb",),   # внутри толпы библиотека rb называется "crowd"
}
# Не потребители, а источники/чужие анимации: объяснение, почему они не в таблице.
NOT_CONSUMERS = {
    "scripts/actors/tools/bake_anims.gd": "собирает rocketbox_anims.res из FBX (источник библиотеки)",
    "scripts/weapons/viewmodel.gd": "анимации оружия из собственных glb-моделей, не Rocketbox",
    "unity/Kvartal01/Assets/Kvartal/DemoReactions/Rig/Source~/extract.gd": "офлайн-выгрузка клипов Rocketbox в D2Swat.d2swat для демо-стенда SWAT (не игровой потребитель Godot)",
}
# Для каждого потребителя: как читать голое имя клипа без префикса библиотеки.
BARE_LIB = {"scripts/actors/actor.gd": "cb", "scripts/weapons/body.gd": "cb", "scripts/arrival/audience.gd": "crowd"}

# Места, где имя клипа собирается из частей (их имена выдаёт Godot, см. clips.json). Ожидаемое множество задано явно:
# новая сборка имени или потерянный клип ломают проверку.
DYNAMIC = [
    {"file": "scripts/actors/actor.gd", "literal": "cb/%s_%s", "what": "стойка с автоматом: ar/crouch/kneel × aim/shoot",
     "expect": ["cb/%s_%s" % (a, b) for a in ("ar", "crouch", "kneel") for b in ("aim", "shoot")]},
    {"file": "scripts/actors/actor.gd", "literal": "cb/", "what": "смерть (death_a…d) и реакция на попадание (hit_*)",
     "expect": ["cb/death_a", "cb/death_b", "cb/death_c", "cb/death_d", "cb/hit_a", "cb/hit_b", "cb/hit_chest", "cb/hit_head"]},
    {"file": "scripts/weapons/body.gd", "literal": "cb/", "what": "тело игрока: клип по скорости и направлению",
     "expect": ["cb/crouch_idle", "cb/crouch_walk", "cb/idle", "cb/sprint"]
     + ["cb/run_" + d for d in ("forward", "backward", "left", "right", "forwardleft", "forwardright", "backwardleft", "backwardright")]
     + ["cb/walk_" + d for d in ("forward", "backward", "left", "right", "forwardleft", "forwardright", "backwardleft", "backwardright")]},
    {"file": "scripts/arrival/audience.gd", "literal": "crowd/f_", "what": "толпа: женский префикс (клипы rb с f_)",
     "expect": ["crowd/f_idle_nervous_01", "crowd/f_run_neutral"]},
    {"file": "scripts/arrival/audience.gd", "literal": "crowd/m_", "what": "толпа: мужской префикс (клипы rb с m_)",
     "expect": ["crowd/m_idle_nervous_01", "crowd/m_run_neutral"]},
]
ACTOR_RB_LITERAL_LIB = "rb"
UNITY_NAME_OK = re.compile(r"^[A-Za-z][A-Za-z0-9_]*$")


def read(path):
    with open(os.path.join(ROOT, path), encoding="utf-8") as f:
        return f.read()


def gd_strings(text):
    """(номер строки, текст литерала) для всех строковых литералов GDScript вне комментариев."""
    out = []
    for no, line in enumerate(text.split("\n"), 1):
        i, n = 0, len(line)
        while i < n:
            c = line[i]
            if c == "#":
                break
            if c in "\"'":
                j = i + 1
                buf = []
                while j < n and line[j] != c:
                    if line[j] == "\\" and j + 1 < n:
                        j += 1
                    buf.append(line[j])
                    j += 1
                out.append((no, "".join(buf)))
                i = j + 1
                continue
            i += 1
    return out


def scan_consumers():
    """Все .gd, где подключаются библиотеки клипов; сверка со списками CONSUMERS и NOT_CONSUMERS."""
    problems, found = [], []
    for path in sorted(glob.glob(os.path.join(ROOT, "**", "*.gd"), recursive=True)):
        rel = os.path.relpath(path, ROOT).replace(os.sep, "/")
        if rel.startswith((".godot/", "tools/unity-clips/", "tools/unity-assets/")) or rel.startswith("tests/"):
            continue
        with open(path, encoding="utf-8") as f:
            text = f.read()
        if re.search(r"add_animation_library|rocketbox_(anims|combat)\.res|AnimationPlayer", text):
            found.append(rel)
            if rel not in CONSUMERS and rel not in NOT_CONSUMERS:
                problems.append("новый скрипт работает с анимациями, его нет в таблице: %s" % rel)
    for rel in list(CONSUMERS) + list(NOT_CONSUMERS):
        if rel not in found:
            problems.append("в списке потребителей клипов нет такого файла (переименован?): %s" % rel)
    return problems


def scan_refs():
    """Ссылки на клипы из кода: литералы с префиксом библиотеки и имена клипов без префикса."""
    refs, sites = [], []
    for rel in CONSUMERS:
        for no, lit in gd_strings(read(rel)):
            m = re.match(r"^(rb|cb|crowd)/(.*)$", lit)
            if m:
                lib, rest = m.group(1), m.group(2)
                if re.fullmatch(r"[a-z][a-z0-9_]*[a-z0-9]", rest):
                    refs.append({"file": rel, "line": no, "ref": lit})
                else:
                    sites.append({"file": rel, "line": no, "literal": lit})
    return refs, sites


def lib_clips(vec):
    out = {}
    for lib in ("rb", "cb"):
        out[lib] = {c["name"]: c for c in vec["libs"][lib]["clips"]}
    return out


def humanoid_bones():
    import rocketbox  # tools/unity-assets/rocketbox.py: карта Humanoid → Bip01
    return set(rocketbox.build_map().values())


def observed(vec):
    """Какие клипы реально выбирает код (по выгрузке Godot): {имя с префиксом: множество моделей/потребителей}."""
    names = vec["names"]
    letters = "abcdefghijklmnopqrstuvwxyz"
    users = {}

    def add(clip, who):
        users.setdefault(clip, set()).add(who)

    for variant, loco in vec["locomotion"].items():
        for ch in set(loco["cells"]):
            add(names[letters.index(ch)], variant)
    for variant, ids in vec["idle"].items():
        for clip in ids.values():
            add(clip, variant)
    for deaths in vec["deaths"]:
        add("cb/" + deaths[3], "actor (смерть)")
    for _, _, clip in vec["react"]:
        add("cb/" + clip, "actor (реакция на попадание)")
    for r in vec["body_pick"]["cells"]:
        add("cb/" + r[0], "Police_Male_02 (тело игрока)")
    for tail in vec["crowd_clips"]:
        for variant in vec["models"]["civilian"]:
            pre = "f_" if variant.startswith("Female") else "m_"
            add("crowd/" + pre + tail, variant + " (толпа)")
    return users


def resolve(ref, clips):
    """'rb/m_walk_neutral' → (lib, имя в файле); crowd/ читает библиотеку rb. None, если такого клипа нет."""
    lib, name = ref.split("/", 1)
    real = "rb" if lib == "crowd" else lib
    return (real, name) if name in clips[real] else None


def build(vec):
    """Строки таблицы и список проблем."""
    problems = scan_consumers()
    clips = lib_clips(vec)
    hum = humanoid_bones()
    refs, sites = scan_refs()
    users = observed(vec)
    usage = {}   # (lib, name) -> {"users": set, "refs": set, "dyn": set}

    def slot(key):
        return usage.setdefault(key, {"users": set(), "refs": set()})

    # 1. все прямые литералы должны указывать на существующие клипы
    for r in refs:
        hit = resolve(r["ref"], clips)
        if hit is None:
            problems.append("%s:%d ссылается на несуществующий клип %s" % (r["file"], r["line"], r["ref"]))
            continue
        slot(hit)["refs"].add("%s:%d" % (r["file"], r["line"]))
    # 2. места со сборкой имени из частей: найдены ровно те, что ожидаются, и выдают ожидаемое множество
    seen = {(s["file"], s["literal"]): s["line"] for s in sites}
    declared = {(d["file"], d["literal"]) for d in DYNAMIC}
    for key in sorted(set(seen) - declared):
        problems.append("%s:%d новое место, где имя клипа собирается из частей (%r): добавьте в DYNAMIC и в выгрузку клипов" % (key[0], seen[key], key[1]))
    for d in DYNAMIC:
        key = (d["file"], d["literal"])
        if key not in seen:
            problems.append("%s: пропало место сборки имени клипа %r (переписано?): обновите DYNAMIC" % key)
            continue
        got = sorted(c for c in users if resolve(c, clips) and _site_matches(d, c))
        if got != sorted(d["expect"]):
            problems.append("%s:%d (%s): код выбирает %s, ожидалось %s" % (d["file"], seen[key], d["what"], got, sorted(d["expect"])))
        for c in d["expect"]:
            hit = resolve(c, clips)
            if hit is None:
                problems.append("%s:%d (%s): клипа %s нет в библиотеке" % (d["file"], seen[key], d["what"], c))
            else:
                slot(hit)["refs"].add("%s:%d" % (d["file"], seen[key]))
    # 3. всё, что выбирает код во время работы, существует; кто использует
    for clip, who in sorted(users.items()):
        hit = resolve(clip, clips)
        if hit is None:
            problems.append("код выбирает несуществующий клип %s (%s)" % (clip, sorted(who)))
            continue
        slot(hit)["users"] |= who
    # 4. строки таблицы
    rows = []
    for lib in ("rb", "cb"):
        for name in sorted(clips[lib]):
            c = clips[lib][name]
            u = usage.get((lib, name), {"users": set(), "refs": set()})
            bones = set(c["bones"])
            extra = sorted(bones - hum)
            unity = "%s_%s" % (lib, name)
            if not UNITY_NAME_OK.match(unity):
                problems.append("имя клипа %s не годится для Unity: %s" % (name, unity))
            meta = c["meta"]
            rows.append({
                "library": lib, "godot_name": name, "unity_name": unity, "length_s": "%.4f" % c["length"],
                "loop": {0: "none", 1: "linear", 2: "pingpong"}.get(c["loop"], str(c["loop"])),
                "tracks": c["tracks"], "bones": len(bones),
                "non_humanoid_bones": ";".join(b.replace("Bip01 ", "") for b in extra),
                "speed": meta.get("speed", ""),
                "used_by": "; ".join(sorted(u["users"])),
                "refs": "; ".join(sorted(u["refs"])),
                "status": "used" if (u["users"] or u["refs"]) else "unused",
            })
    return rows, problems


def _site_matches(d, clip):
    """Какие выбранные клипы принадлежат месту сборки (по префиксу и файлу-потребителю)."""
    lit = d["literal"]
    if d["file"].endswith("body.gd"):
        return clip.startswith("cb/") and clip in set(d["expect"])
    if d["file"].endswith("audience.gd"):
        return clip.startswith(lit)
    if lit == "cb/%s_%s":
        return re.match(r"^cb/(ar|crouch|kneel)_(aim|shoot)$", clip) is not None
    return re.match(r"^cb/(death_[a-d]|hit_(head|chest|a|b))$", clip) is not None


def to_csv(rows):
    buf = io.StringIO(newline="")
    cols = list(rows[0].keys())
    w = csv.DictWriter(buf, fieldnames=cols, lineterminator="\n")
    w.writeheader()
    for r in rows:
        w.writerow(r)
    return buf.getvalue()


def to_md(rows, vec):
    used = [r for r in rows if r["status"] == "used"]
    unused = [r for r in rows if r["status"] == "unused"]
    lines = ["# Таблица клипов Rocketbox → Humanoid (U-30)", "",
             "Репозиторий: rullina/kvartal01. Генерируется командой `python3 tools/unity-clips/clip_table.py build` из `tests/vectors/clips.json` "
             "(выгрузка из Godot %s) и обхода скриптов. Полная таблица: [clip-table.csv](clip-table.csv). Вручную не править." % vec["godot"], "",
             "Клипов: %d (rb %d, cb %d); используются кодом: %d, не используются: %d." % (
                 len(rows), sum(r["library"] == "rb" for r in rows), sum(r["library"] == "cb" for r in rows), len(used), len(unused)), "",
             "Имя клипа в Unity: `<библиотека>_<имя в Godot>` (слэш в имени ассета нельзя). Библиотека `rb` — `rocketbox_anims.res` "
             "(у толпы она называется `crowd`), `cb` — `rocketbox_combat.res`.", "",
             "## Клипы, которые код использует", "",
             "| Клип в Unity | Длина, с | Кто использует | Где в коде | Дорожки вне Humanoid (в CSV поимённо) |", "|---|---|---|---|---|"]
    for r in used:
        lines.append("| `%s` | %s | %s | %s | %s |" % (r["unity_name"], r["length_s"], _short(r["used_by"]), r["refs"] or "—", _extra(r["non_humanoid_bones"])))
    lines += ["", "## Клипы, которые ни один скрипт не выбирает", "",
              "Остаются в библиотеках и в конвейере (U-02 выгружает все), но в Unity-вариант игры могут не входить до решения владельца направления.", ""]
    lines += ["- `%s`" % r["unity_name"] for r in unused]
    lines.append("")
    return "\n".join(lines)


def _extra(bones):
    items = [b for b in bones.split(";") if b]
    root = "Bip01" in items
    face = [b for b in items if b != "Bip01"]
    parts = (["корень Bip01"] if root else []) + (["лицо: %d" % len(face)] if face else [])
    return ", ".join(parts) or "—"


def _short(users):
    items = [u for u in users.split("; ") if u]
    models = [u for u in items if "(" not in u]
    rest = [u for u in items if "(" in u]
    s = ""
    if models:
        s = "моделей: %d (%s)" % (len(models), ", ".join(models)) if len(models) <= 4 else "моделей: %d" % len(models)
    return "; ".join(x for x in [s] + rest if x) or "—"


def main(argv):
    mode = argv[1] if len(argv) > 1 else "check"
    if mode not in ("build", "check"):
        print(__doc__)
        return 2
    with open(VECTORS, encoding="utf-8") as f:
        vec = json.load(f)
    rows, problems = build(vec)
    text_csv, text_md = to_csv(rows), to_md(rows, vec)
    if mode == "build":
        if problems:
            print("\n".join(problems))
            return 1
        with open(CSV_OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write(text_csv)
        with open(MD_OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write(text_md)
        print("clip_table: записано %d строк в docs/unity/clip-table.csv и .md" % len(rows))
        return 0
    for path, text in ((CSV_OUT, text_csv), (MD_OUT, text_md)):
        old = None
        if os.path.exists(path):
            with open(path, encoding="utf-8") as f:
                old = f.read()
        if old != text:
            problems.append("%s устарел: запустите python3 tools/unity-clips/clip_table.py build" % os.path.relpath(path, ROOT))
    if problems:
        print("clip_table: расхождения:")
        print("\n".join("  - " + p for p in problems))
        return 1
    print("clip_table: OK — %d клипов, потерянных ссылок нет" % len(rows))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
