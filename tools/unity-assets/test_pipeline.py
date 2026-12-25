"""Run U-02 pipeline checks from the repository root with python3 -I tools/unity-assets/test_pipeline.py

Print [unity_assets] failures=N. Godot is optional for this check. Test clips separately as described in the README.
"""
import os
import sys
import tempfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import channels
import glb_report
import numpy as np
import report
import rocketbox
from PIL import Image

failures = []


def check(cond, msg):
    if not cond:
        failures.append(msg)
        print("FAIL:", msg)


files = report.build()
check(len(files) > 500, "в отчёте слишком мало файлов: %d" % len(files))
check(not [f for f in files if f["size"] > report.LIMIT_BYTES], "есть файл больше 50 МБ")
check(not [f for f in files if f["kind"] == "unknown"], "есть нераспознанный формат")

srcs = channels.sources()
check(len(srcs) == 12, "ожидалось 12 текстур albedo_rough, найдено %d" % len(srcs))
with tempfile.TemporaryDirectory() as tmp:
    for f in srcs:
        name = f[: -len(channels.SUFFIX)]
        arr = channels.load_rgba(os.path.join(channels.SRC, f))
        channels.convert(name, arr, "both", 0.0, tmp)
        urp = np.asarray(Image.open(os.path.join(tmp, "textures", "urp", name + "_albedo_smooth.png")))
        mask = np.asarray(Image.open(os.path.join(tmp, "textures", "hdrp", name + "_mask.png")))
        check((urp[..., :3] == arr[..., :3]).all(), name + ": цвет изменился")
        check((urp[..., 3] == 255 - arr[..., 3]).all(), name + ": гладкость не равна 1 - шероховатость")
        check((mask[..., 3] == urp[..., 3]).all() and (mask[..., 1] == 255).all(), name + ": неверная Mask Map")

items = [glb_report.describe(p) for p, _ in __import__("common").walk() if p.endswith((".glb", ".gltf"))]
check(len(items) == 21, "ожидалось 21 glb/gltf, найдено %d" % len(items))
check(all(e in glb_report.NOTES for i in items for e in i["extensionsRequired"]), "required-расширение без заметки о поддержке")

hmap = rocketbox.build_map()
check(len(hmap) == 55, "карта Humanoid: %d костей вместо 55" % len(hmap))
check(len(set(hmap.values())) == len(hmap), "карта Humanoid: одна кость Rocketbox назначена дважды")
models = [rocketbox.describe(f) for f in sorted(__import__("glob").glob(os.path.join(rocketbox.CHAR_DIR, "*", "*.fbx")))]
check(len(models) == 21, "ожидалось 21 модель Rocketbox, найдено %d" % len(models))
for m in models:
    check(not m["problems"], "%s: %s" % (m["model"], "; ".join(m["problems"])))

print("[unity_assets] failures=%d" % len(failures))
sys.exit(1 if failures else 0)
