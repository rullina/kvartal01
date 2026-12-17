#!/usr/bin/env python3
"""Список glb/gltf с расширениями KHR и рекомендациями для импорта в Unity (glTFast).

Читает только JSON-часть файла (без Pillow, без Godot): расширения (used/required),
какие материалы их используют, число мешей, скинов, анимаций, текстур, встроенные изображения.

  python3 tools/unity-assets/glb_report.py [--out DIR] [--strict]

Пишет DIR/glb.md и DIR/glb.json. --strict: код 1, если есть required-расширение без заметки о поддержке.
Поддержка расширений в glTFast здесь описана по документации и не проверена в Unity (в облаке его нет):
проверка на реальных моделях остаётся за задачами U-30, U-40, U-50.
"""
import argparse
import json
import os
import struct

from common import REPO, mb, out_dir, rel, walk, write_json, write_text

NOTES = {
    "KHR_materials_specular": (
        "Блик диэлектрика (specularFactor/Color). Влияние малое; если glTFast в выбранной версии игнорирует "
        "расширение, материал останется корректным по базовому цвету и шероховатости. Проверить на модели."
    ),
    "KHR_materials_transmission": (
        "Стекло/прозрачность без альфы (УАЗ). В URP нужен Opaque Texture, в HDRP — Refraction. "
        "Если вид неудачен, заменить стёкла материалом Transparent вручную."
    ),
    "KHR_materials_pbrSpecularGlossiness": (
        "Устаревшее расширение (pkm, fp_pistol). Рекомендация: переэкспортировать в metallic-roughness "
        "(Blender: glTF 2.0 экспорт) либо проверить, что glTFast в выбранной версии читает его; "
        "иначе цвет и гладкость будут потеряны."
    ),
}


def read_gltf(path):
    """JSON glTF, размеры бинарных чанков (для .glb), встроенные изображения."""
    full = os.path.join(REPO, path)
    with open(full, "rb") as f:
        head = f.read(12)
        if head[:4] == b"glTF":
            clen, ctype = struct.unpack("<II", f.read(8))
            if ctype != 0x4E4F534A:
                raise ValueError("первый чанк не JSON")
            return json.loads(f.read(clen)), True
    return json.load(open(full, encoding="utf-8")), False


def describe(path):
    j, binary = read_gltf(path)
    used = j.get("extensionsUsed", [])
    required = j.get("extensionsRequired", [])
    per_mat = {}
    for m in j.get("materials", []):
        for ext in m.get("extensions", {}):
            per_mat.setdefault(ext, []).append(m.get("name", "?"))
    images = j.get("images", [])
    embedded = sum(1 for i in images if "bufferView" in i)
    return {
        "path": path,
        "size": os.path.getsize(os.path.join(REPO, path)),
        "binary": binary,
        "generator": j.get("asset", {}).get("generator", ""),
        "extensionsUsed": used,
        "extensionsRequired": required,
        "materials_by_extension": per_mat,
        "counts": {
            "meshes": len(j.get("meshes", [])),
            "materials": len(j.get("materials", [])),
            "textures": len(j.get("textures", [])),
            "images": len(images),
            "embedded_images": embedded,
            "skins": len(j.get("skins", [])),
            "animations": len(j.get("animations", [])),
            "animation_names": [a.get("name", "") for a in j.get("animations", [])],
        },
    }


def render(items):
    exts = {}
    for it in items:
        for e in it["extensionsUsed"]:
            exts.setdefault(e, []).append(it["path"])
    L = ["# glb/gltf: расширения и состав", "",
         "Репозиторий: rullina/kvartal01. Создан `tools/unity-assets/glb_report.py` (U-02). Поддержка в glTFast не проверена в Unity.", "",
         "Файлов: %d, с расширениями: %d." % (len(items), sum(1 for i in items if i["extensionsUsed"])), "",
         "## Расширения", ""]
    if not exts:
        L.append("Нет.")
    for e in sorted(exts):
        L.append("### `%s` (%d файл.)" % (e, len(exts[e])))
        L.append("")
        L.append(NOTES.get(e, "Заметки нет: проверить вручную."))
        L.append("")
        L += ["- `%s`" % p for p in exts[e]]
        L.append("")
    req = [(i["path"], e) for i in items for e in i["extensionsRequired"]]
    if req:
        L += ["## Обязательные расширения (required)", "",
              "Загрузчик без поддержки такого расширения отказывается открыть файл целиком, поэтому эти модели проверять в Unity первыми.", ""]
        L += ["- `%s`: `%s`" % r for r in req]
        L.append("")
    L += ["## Файлы", "",
          "| Файл | МБ | Расширения | required | Мешей | Материалов | Скинов | Анимаций | Встроенных картинок |",
          "|---|---|---|---|---|---|---|---|---|"]
    for it in items:
        c = it["counts"]
        L.append("| `%s` | %s | %s | %s | %d | %d | %d | %d | %d |" % (
            it["path"], mb(it["size"]),
            ", ".join(e.replace("KHR_materials_", "") for e in it["extensionsUsed"]) or "—",
            ", ".join(it["extensionsRequired"]) or "—",
            c["meshes"], c["materials"], c["skins"], c["animations"], c["embedded_images"]))
    anim = [i for i in items if i["counts"]["animations"]]
    L += ["", "## Анимации внутри glb (в Unity станут клипами)", ""]
    for it in anim:
        L.append("- `%s`: %s" % (it["path"], ", ".join(it["counts"]["animation_names"])))
    if not anim:
        L.append("Нет.")
    L.append("")
    return "\n".join(L)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--out")
    ap.add_argument("--strict", action="store_true")
    args = ap.parse_args()
    items = []
    errors = []
    for path, _ in walk():
        if os.path.splitext(path)[1].lower() in (".glb", ".gltf"):
            try:
                items.append(describe(path))
            except Exception as e:
                errors.append("%s: %s" % (path, e))
    out = out_dir(args.out)
    write_json(os.path.join(out, "glb.json"), {"files": items, "errors": errors})
    write_text(os.path.join(out, "glb.md"), render(items) + ("\n## Ошибки чтения\n\n" + "\n".join("- " + e for e in errors) + "\n" if errors else ""))
    unknown_required = [(i["path"], e) for i in items for e in i["extensionsRequired"] if e not in NOTES]
    print("файлов: %d, ошибок чтения: %d, required без заметки: %d, результат: %s" % (len(items), len(errors), len(unknown_required), out))
    return 1 if (errors or (args.strict and unknown_required)) else 0


if __name__ == "__main__":
    raise SystemExit(main())
