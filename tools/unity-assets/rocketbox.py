#!/usr/bin/env python3
"""Rocketbox для Unity: карта Humanoid-костей и таблица материалов.

1. Для каждого `assets/characters/*/*.fbx` читает имена костей Bip01 прямо из бинарного FBX
   и проверяет, что все кости из карты Humanoid на месте (иначе Avatar в Unity не соберётся).
2. Строит таблицу «модель -> материалы -> текстуры» по правилам `scripts/actors/actor.gd`
   (`_apply_materials`): в FBX-файлах `.tga` нет, текстуры лежат рядом как `<материал>_color.jpg|png`
   и `<материал>_normal.jpg|png`.

  python3 tools/unity-assets/rocketbox.py [--out DIR]

Пишет DIR/rocketbox.json (читает Editor-скрипт unity-editor/RocketboxTools.cs) и DIR/rocketbox.md.
Код выхода 1, если у модели не хватает кости или текстуры.
"""
import argparse
import glob
import os
import re

from common import REPO, out_dir, rel, write_json, write_text

CHAR_DIR = os.path.join(REPO, "assets", "characters")

# HumanBodyBones (имя в Unity) -> кость Rocketbox. Руки/ноги левые и правые строятся ниже.
CORE = {
    "Hips": "Bip01 Pelvis",
    "Spine": "Bip01 Spine",
    "Chest": "Bip01 Spine1",
    "UpperChest": "Bip01 Spine2",
    "Neck": "Bip01 Neck",
    "Head": "Bip01 Head",
    "Jaw": "Bip01 MJaw",
}
SIDES = {"Left": "L", "Right": "R"}
LIMBS = {
    "Shoulder": "Clavicle",
    "UpperArm": "UpperArm",
    "LowerArm": "Forearm",
    "Hand": "Hand",
    "UpperLeg": "Thigh",
    "LowerLeg": "Calf",
    "Foot": "Foot",
    "Toes": "Toe0",
}
EYES = {"Left": "Bip01 LEye", "Right": "Bip01 REye"}
# Пальцы: Finger0 = большой, 1 = указательный, 2 = средний, 3 = безымянный, 4 = мизинец.
# Суффиксы костей: Finger1 (проксимальная), Finger11, Finger12.
FINGERS = {"Thumb": 0, "Index": 1, "Middle": 2, "Ring": 3, "Little": 4}
PHALANX = (("Proximal", ""), ("Intermediate", "1"), ("Distal", "2"))
OPTIONAL = {"Jaw", "LeftEye", "RightEye", "UpperChest"}  # без них Humanoid всё равно собирается


def build_map():
    m = dict(CORE)
    for side, ch in SIDES.items():
        for hum, rb in LIMBS.items():
            m["%s%s" % (side, hum)] = "Bip01 %s %s" % (ch, rb)
        m["%sEye" % side] = EYES[side]
        for finger, n in FINGERS.items():
            names = ["Bip01 %s Finger%d" % (ch, n), "Bip01 %s Finger%d1" % (ch, n), "Bip01 %s Finger%d2" % (ch, n)]
            for (phal, _), bone in zip(PHALANX, names):
                m["%s%s%s" % (side, finger, phal)] = bone
    return m


def fbx_bones(path):
    data = open(path, "rb").read()
    return sorted(set(b.decode("latin-1") for b in re.findall(rb"Bip01[ A-Za-z0-9_]*", data)))


def fbx_materials(path):
    data = open(path, "rb").read()
    return sorted(set(m.decode() for m in re.findall(rb"([A-Za-z0-9_]+)\x00\x01Material", data)))


def find_tex(folder, base):
    for ext in (".jpg", ".png"):
        if os.path.exists(os.path.join(folder, base + ext)):
            return rel(os.path.join(folder, base + ext))
    return None


def material_rules(name):
    """Те же правила, что в actor.gd::_apply_materials, плюс гладкость Unity = 1 - шероховатость."""
    rough = 0.82
    if name.endswith("_head"):
        rough = 0.62
    if name.endswith(("_pistol", "_equipment", "_helmet")):
        rough = 0.5
    cutout = name.endswith("_opacity")
    return {
        "roughness": rough,
        "smoothness": round(1.0 - rough, 4),
        "normal_scale": 0.8,
        "cutout": cutout,
        "alpha_cutoff": 0.45 if cutout else 0.0,
        "double_sided": cutout,
    }


def describe(fbx):
    folder = os.path.dirname(fbx)
    model = os.path.basename(folder)
    bones = fbx_bones(fbx)
    hmap = build_map()
    missing_bones = sorted(b for h, b in hmap.items() if b not in bones and h not in OPTIONAL)
    missing_optional = sorted(h for h, b in hmap.items() if b not in bones and h in OPTIONAL)
    mats = []
    problems = []
    for name in fbx_materials(fbx):
        # опечатка в FBX Police_Male_03 («equpiment») — как в actor.gd
        base = name.replace("equpiment", "equipment")
        color = find_tex(folder, base + "_color")
        normal = find_tex(folder, base + "_normal")
        if not color:
            problems.append("нет текстуры цвета для материала " + name)
        entry = {"name": name, "albedo": color or "", "normal": normal or ""}  # пустая строка вместо null: так читает JsonUtility
        entry.update(material_rules(base))
        mats.append(entry)
    for b in missing_bones:
        problems.append("нет кости " + b)
    return {
        "model": model,
        "fbx": rel(fbx),
        "bones_total": len(bones),
        "missing_optional": missing_optional,
        "materials": mats,
        "problems": problems,
    }


def render(models, hmap):
    L = ["# Rocketbox для Unity", "",
         "Репозиторий: rullina/kvartal01. Создан `tools/unity-assets/rocketbox.py` (U-02). Читает FBX напрямую, Unity не запускался.", "",
         "Моделей: %d, с проблемами: %d." % (len(models), sum(1 for m in models if m["problems"])), "",
         "## Модели и материалы", "", "| Модель | Костей Bip01 | Материалы | Проблемы |", "|---|---|---|---|"]
    for m in models:
        L.append("| %s | %d | %s | %s |" % (m["model"], m["bones_total"],
                                           ", ".join(x["name"] + (" (вырез)" if x["cutout"] else "") for x in m["materials"]),
                                           "; ".join(m["problems"]) or "—"))
    L += ["", "## Карта Humanoid (Unity → Rocketbox)", "", "| Unity | Rocketbox |", "|---|---|"]
    L += ["| %s | `%s` |" % (k, v) for k, v in sorted(hmap.items())]
    L.append("")
    return "\n".join(L)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--out")
    args = ap.parse_args()
    fbxs = sorted(glob.glob(os.path.join(CHAR_DIR, "*", "*.fbx")))
    models = [describe(f) for f in fbxs]
    hmap = build_map()
    out = out_dir(args.out)
    humanoid_list = [{"human": k, "bone": v} for k, v in sorted(hmap.items())]  # список: JsonUtility в Unity не читает словари
    write_json(os.path.join(out, "rocketbox.json"), {"humanoid": hmap, "humanoid_list": humanoid_list, "models": models})
    write_text(os.path.join(out, "rocketbox.md"), render(models, hmap))
    bad = [m for m in models if m["problems"]]
    print("моделей: %d, с проблемами: %d, результат: %s" % (len(models), len(bad), out))
    for m in bad:
        print(" ", m["model"], "; ".join(m["problems"]))
    return 1 if bad else 0


if __name__ == "__main__":
    raise SystemExit(main())
