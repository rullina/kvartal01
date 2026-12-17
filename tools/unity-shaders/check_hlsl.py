#!/usr/bin/env python3
"""Проверка шейдеров квартала (unity/Kvartal01/Assets/Kvartal/Shaders/**/*.shader) компилятором glslangValidator без Unity.
Для каждого .shader берёт HLSLINCLUDE и HLSLPROGRAM каждого прохода, подставляет заглушку URP (urp_shim.hlsl) вместо
пакетов Unity, собирает единый файл и компилирует точку входа (#pragma vertex / fragment) в SPIR-V.
Для прохода DepthNormals дополнительно проверяет вариант с _GBUFFER_NORMALS_OCT.
Ловит ошибки синтаксиса и типов, но НЕ заменяет компиляцию в Unity: настоящие функции URP здесь заглушки.
Использование: python3 tools/unity-shaders/check_hlsl.py   (нужен glslangValidator: apt-get install glslang-tools)
Код возврата 0 — все проходы собрались."""
import glob, os, re, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
SHADERS_ROOT = os.path.join(HERE, "..", "..", "unity", "Kvartal01", "Assets", "Kvartal", "Shaders")

def inline(text, base):
    """Раскрывает #include: пакеты Unity → заглушка (один раз), локальные файлы → их текст."""
    seen = set()
    def rec(t, b):
        def sub(m):
            inc = m.group(1)
            if inc.startswith("Packages/"):
                if "shim" in seen: return ""
                seen.add("shim")
                return open(os.path.join(HERE, "urp_shim.hlsl"), encoding="utf-8").read()
            p = os.path.normpath(os.path.join(b, inc))
            if p in seen: return ""
            seen.add(p)
            return rec(open(p, encoding="utf-8").read(), os.path.dirname(p))
        return re.sub(r'^\s*#include\s+"([^"]+)"', sub, t, flags=re.M)
    return rec(text, base)

def passes(src):
    shared = "\n".join(re.findall(r"HLSLINCLUDE(.*?)ENDHLSL", src, re.S))
    for m in re.finditer(r"Name\s+\"([^\"]+)\".*?HLSLPROGRAM(.*?)ENDHLSL", src, re.S):
        yield m.group(1), shared, m.group(2)

def compile_stage(code, entry, stage_flag, extra_defines=()):
    with tempfile.NamedTemporaryFile("w", suffix=".hlsl", delete=False, encoding="utf-8") as f:
        f.write(code); tmp = f.name
    cmd = ["glslangValidator", "-D", "-V", "-e", entry, "-S", stage_flag, "-o", os.devnull]
    for d in extra_defines:
        cmd.append("-D" + d)
    cmd.append(tmp)
    r = subprocess.run(cmd, capture_output=True, text=True)
    os.unlink(tmp)
    return r

def main():
    bad = 0
    shader_files = sorted(glob.glob(os.path.join(SHADERS_ROOT, "**", "*.shader"), recursive=True))
    for path in shader_files:
        rel = os.path.relpath(path, SHADERS_ROOT)
        src = open(path, encoding="utf-8").read()
        base = os.path.dirname(path)
        for name, shared, prog in passes(src):
            ents = dict(re.findall(r"#pragma\s+(vertex|fragment)\s+(\w+)", prog))
            code = re.sub(r"^\s*#pragma[^\n]*\n", "", shared + "\n" + prog, flags=re.M)
            code = inline(code, base)
            variants = [("", ())]
            if name == "DepthNormals" and "_GBUFFER_NORMALS_OCT" in prog:
                variants.append(("[OCT]", ("_GBUFFER_NORMALS_OCT=1",)))
            for vtag, defs in variants:
                for stage, flag in (("vertex", "vert"), ("fragment", "frag")):
                    if vtag and stage == "vertex":
                        continue
                    r = compile_stage(code, ents[stage], flag, defs)
                    ok = r.returncode == 0
                    label = name + vtag
                    print("%-34s %-18s %-8s %s" % (rel, label, stage, "OK" if ok else "ОШИБКА"))
                    if not ok:
                        bad += 1
                        print("\n".join(("    " + l) for l in (r.stdout + r.stderr).splitlines()[:25]))
    print("итого ошибок: %d" % bad)
    sys.exit(1 if bad else 0)

main()
