#!/usr/bin/env python3
"""Автотест сверки параметров Godot (.gdshader) <-> C# (GodotShaders.cs) <-> Unity (.shader).
Зеркалит ShaderTableTests из WorldTests.cs и дополнительно проверяет:
  1. Совпадение имён, типов (ParamKind) и флага instance между .gdshader (+ #include) и GodotShaders.cs
     (служебные hint_depth_texture / hint_screen_texture пропускаются, как в WorldTests.cs).
  2. Наличие всех свойств "_" + name в блоке Properties каждого .shader.
  3. Совпадение hint_range(min, max) из .gdshader с Range(min, max) в .shader и R(name, min, max) в GodotShaders.cs для ВСЕХ шейдеров таблицы.
  4. Совпадение числовых и векторных значений по умолчанию (= 0.86, vec2/vec3/vec4) между .gdshader и Properties в .shader.
  5. Наличие прохода DepthNormals и директивы _SCREEN_SPACE_OCCLUSION у всех освещаемых шейдеров (SSAO_REQUIRED).
Использование: python3 tools/unity-shaders/check_parity.py
Код возврата 0 — все проверки пройдены."""
import glob, math, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
REFERENCE = os.path.join(REPO, "tests", "reference")
SHADERS_ROOT = os.path.join(REPO, "unity", "Kvartal01", "Assets", "Kvartal", "Shaders")
GODOT_SHADERS_CS = os.path.join(REPO, "unity", "Kvartal01", "Assets", "Kvartal", "World", "GodotShaders.cs")

# Освещаемые шейдеры, для которых проход DepthNormals и _SCREEN_SPACE_OCCLUSION обязательны
SSAO_REQUIRED = {
    "Kvartal/Env/Ground",
    "Kvartal/Env/City",
    "Kvartal/Env/CityRoof",
    "Kvartal/Env/Stadium",
    "Kvartal/Env/Foliage",
    "Kvartal/Env/LeafCard",
    "Kvartal/Env/Glass",
    "Kvartal/School/Wall",
    "Kvartal/School/Props",
    "Kvartal/School/Floor",
    "Kvartal/School/Curtain",
}

def read_gdshader(rel_path):
    full = os.path.join(REFERENCE, rel_path + ".txt")
    src = open(full, encoding="utf-8").read()
    def inc(m):
        p = m.group(1)
        if p.startswith("res://"):
            p = p[6:]
        return read_gdshader(p)
    return re.sub(r'^\s*#include\s+"([^"]+)"', inc, src, flags=re.M)

def parse_gd_default(gtype, raw):
    if not raw:
        return None
    raw = raw.strip()
    if gtype in ("float", "int"):
        try:
            return (float(raw),)
        except ValueError:
            return None
    m = re.match(r"vec([234])\(([^)]+)\)", raw)
    if m:
        dim = int(m.group(1))
        nums = [float(x.strip()) for x in m.group(2).split(",")]
        if len(nums) == 1:
            nums = nums * dim
        return tuple(nums)
    return None

def parse_unity_default(raw):
    raw = raw.strip()
    if raw.startswith("(") and raw.endswith(")"):
        try:
            return tuple(float(x.strip()) for x in raw[1:-1].split(","))
        except ValueError:
            return None
    try:
        return (float(raw),)
    except ValueError:
        return None

def defaults_match(gd_val, un_val):
    if gd_val is None or un_val is None:
        return True
    n = min(len(gd_val), len(un_val))
    return all(math.isclose(gd_val[i], un_val[i], abs_tol=1e-4) for i in range(n))

def parse_gd_uniforms(src):
    out = {}
    rx = re.compile(
        r'^\s*(instance\s+)?uniform\s+(\w+)\s+(\w+)(?:\s*:\s*([^=;]+))?(?:\s*=\s*([^;]+))?;',
        re.M,
    )
    for m in rx.finditer(src):
        inst = bool(m.group(1))
        gtype = m.group(2)
        name = m.group(3)
        hints = (m.group(4) or "").strip()
        default_raw = (m.group(5) or "").strip()
        if "hint_depth_texture" in hints or "hint_screen_texture" in hints:
            continue
        if gtype == "sampler2D":
            kind = "NormalTexture" if "hint_normal" in hints else "Texture"
        elif gtype in ("float", "int"):
            kind = "Float"
        elif gtype in ("vec2", "vec3", "vec4"):
            if "source_color" in hints and not inst:
                kind = "Color"
            else:
                kind = "Vector"
        else:
            kind = gtype
        rng = None
        rm = re.search(r"hint_range\(\s*([-0-9.]+)\s*,\s*([-0-9.]+)", hints)
        if rm:
            rng = (float(rm.group(1)), float(rm.group(2)))
        out[name] = {
            "kind": kind,
            "instance": inst,
            "range": rng,
            "default": parse_gd_default(gtype, default_raw),
        }
    return out

def parse_cs_table(cs_text):
    city_m = re.search(r"static ShaderParam\[\]\s+CityParams\(\)\s*\{(.*?)\}", cs_text, re.S)
    city_body = city_m.group(1) if city_m else ""

    def parse_params(body):
        params = {}
        for m in re.finditer(r'\b([FRVCTN])\(\s*"(\w+)"(?:\s*,\s*([-0-9.]+)f?\s*,\s*([-0-9.]+)f?)?\s*\)', body):
            fn, nm, lo, hi = m.group(1), m.group(2), m.group(3), m.group(4)
            kmap = {"F": "Float", "R": "Float", "V": "Vector", "C": "Color", "T": "Texture", "N": "NormalTexture"}
            rng = (float(lo), float(hi)) if fn == "R" and lo is not None else None
            params[nm] = {"kind": kmap[fn], "instance": False, "range": rng}
        for m in re.finditer(
            r'new\s+ShaderParam\(\s*"(\w+)"\s*,\s*ParamKind\.(\w+)\s*,\s*(true|false)(?:\s*,\s*(true|false)\s*,\s*([-0-9.]+)f?\s*,\s*([-0-9.]+)f?)?\s*\)',
            body,
        ):
            nm, kind, inst = m.group(1), m.group(2), m.group(3) == "true"
            rng = (float(m.group(5)), float(m.group(6))) if m.group(4) == "true" else None
            params[nm] = {"kind": kind, "instance": inst, "range": rng}
        return params

    city_params = parse_params(city_body)
    infos = []
    for m in re.finditer(
        r'new\s+ShaderInfo\(\s*"([^"]+)"\s*,\s*"([^"]+)"\s*,\s*(CityParams\(\)|new\[\]\s*\{.*?\})\s*\)',
        cs_text,
        re.S,
    ):
        gpath, ushader, pexpr = m.group(1), m.group(2), m.group(3)
        ps = dict(city_params) if pexpr.startswith("CityParams") else parse_params(pexpr)
        infos.append((gpath, ushader, ps))
    return infos

def index_unity_shaders():
    idx = {}
    for p in glob.glob(os.path.join(SHADERS_ROOT, "**", "*.shader"), recursive=True):
        txt = open(p, encoding="utf-8").read()
        m = re.search(r'Shader\s+"([^"]+)"', txt)
        if m:
            idx[m.group(1)] = (p, txt)
    return idx

def parse_unity_properties(txt):
    pm = re.search(r"Properties\s*\{(.*?)\n\s*\}", txt, re.S)
    if not pm:
        return {}
    props = {}
    for line in pm.group(1).splitlines():
        m = re.match(r'\s*(?:\[[^\]]+\]\s*)*(_\w+)\s*\("[^"]*",\s*(Range\([^)]+\)|[^)]+)\)\s*=\s*(.+)$', line)
        if not m:
            continue
        pname, ptype, pdef = m.group(1), m.group(2).strip(), m.group(3).strip()
        rng = None
        rm = re.match(r"Range\(\s*([-0-9.]+)\s*,\s*([-0-9.]+)\s*\)", ptype)
        if rm:
            rng = (float(rm.group(1)), float(rm.group(2)))
        props[pname] = {"type": ptype, "range": rng, "default": parse_unity_default(pdef)}
    return props

def main():
    cs_text = open(GODOT_SHADERS_CS, encoding="utf-8").read()
    infos = parse_cs_table(cs_text)
    unity_idx = index_unity_shaders()
    errors = []

    for gpath, ushader, cs_params in infos:
        rel_gd = gpath[6:] if gpath.startswith("res://") else gpath
        gd_src = read_gdshader(rel_gd)
        gd_u = parse_gd_uniforms(gd_src)

        if ushader not in unity_idx:
            errors.append(f"[{ushader}] не найден .shader файл")
            continue
        upath, utxt = unity_idx[ushader]
        uprops = parse_unity_properties(utxt)

        if set(gd_u.keys()) != set(cs_params.keys()):
            errors.append(f"[{ushader}] расхождение списка uniform: gd={sorted(gd_u)} vs cs={sorted(cs_params)}")
        for nm, gu in gd_u.items():
            if nm not in cs_params:
                continue
            cp = cs_params[nm]
            if gu["kind"] != cp["kind"] or gu["instance"] != cp["instance"]:
                errors.append(f"[{ushader}] {nm}: gd=({gu['kind']}, inst={gu['instance']}) vs cs=({cp['kind']}, inst={cp['instance']})")
            prop = "_" + nm
            if prop not in uprops:
                errors.append(f"[{ushader}] отсутствует свойство {prop} в {os.path.basename(upath)}")
                continue
            if gu["range"] is not None:
                if uprops[prop]["range"] != gu["range"]:
                    errors.append(f"[{ushader}] {prop}: диапазон gd={gu['range']} vs unity={uprops[prop]['range']}")
                if cp["range"] != gu["range"]:
                    errors.append(f"[{ushader}] {nm}: диапазон gd={gu['range']} не зафиксирован в GodotShaders.cs ({cp['range']})")
            if not defaults_match(gu["default"], uprops[prop]["default"]):
                errors.append(f"[{ushader}] {prop}: дефолт gd={gu['default']} vs unity={uprops[prop]['default']}")

        has_dn = bool(re.search(r'LightMode"\s*=\s*"DepthNormals"', utxt))
        has_ssao = "_SCREEN_SPACE_OCCLUSION" in utxt
        if ushader in SSAO_REQUIRED:
            if not has_dn:
                errors.append(f"[{ushader}] отсутствует проход DepthNormals")
            if not has_ssao:
                errors.append(f"[{ushader}] отсутствует #pragma _SCREEN_SPACE_OCCLUSION в ForwardLit")

        dn_tag = "DepthNormals+SSAO" if (has_dn and has_ssao) else ("special/no-DN" if ushader not in SSAO_REQUIRED else "MISSING-DN")
        print(f"{ushader:<24} params={len(gd_u):<2}  {dn_tag:<20} OK")

    # Проверяем, что все .gdshader в репозитории внесены в GodotShaders.cs
    all_gd = sorted(
        "res://" + os.path.relpath(p, REFERENCE)[:-4].replace(os.sep, "/")
        for p in glob.glob(os.path.join(REFERENCE, "**", "*.gdshader.txt"), recursive=True)
    )
    in_table = {gpath for gpath, _, _ in infos}
    for g in all_gd:
        if g not in in_table:
            errors.append(f"[coverage] {g} отсутствует в GodotShaders.cs")

    if errors:
        print("\nОШИБКИ СВЕРКИ:")
        for e in errors:
            print("  -", e)
        sys.exit(1)
    print(f"\nСверка пройдена: {len(infos)} шейдеров в таблице, 0 ошибок.")
    sys.exit(0)

main()
