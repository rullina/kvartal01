#!/usr/bin/env python3
"""Текстовые сверки шага по дереву, стеклу и гравию в Godot и Unity.

Проверяет исходники, настройки проектов и известные конфликты с векторами.
Сборка C# и выполнение тестов проверяются отдельными командами dotnet.
"""

from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SURFACE_KINDS = "unity/Kvartal01/Assets/Kvartal/Contracts/Surfaces.cs"
CS_STRING = r'"(?:[^"\\\r\n]|\\.)*"'
CS_TOKEN = re.compile(
    r'@"(?:[^"]|"")*"|'
    rf"{CS_STRING}|'(?:[^'\\\r\n]|\\.)*'|"
    r"(?P<comment>//[^\r\n]*|/\*[\s\S]*?\*/)|"
    r"(?<![\w.])(?:(?:global::)?Kvartal\.Contracts\.)?SurfaceKinds\s*\.\s*(?P<kind>\w+)\b"
)
CS_FILES = [
    "unity/Kvartal.SoundDsp/FootstepsMix.cs",
    "unity/Kvartal.SoundDsp/SurfaceTables.cs",
    "unity/Kvartal01/Assets/Kvartal/Core/Player/Adapter/PlayerFootsteps.cs",
    "unity/Kvartal.SoundDsp.Tests/WorldTests.cs",
    "unity/Stubs~/AdapterCheck/PlayerFootstepsTests.cs",
]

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
        check(False, f"{rel}: файл не найден")
        return ""
    return p.read_text(encoding="utf-8")


def scan_cs_brackets(src: str) -> tuple[bool, str]:
    stack: list[str] = []
    pairs = {")": "(", "]": "[", "}": "{"}
    i, n, line = 0, len(src), 1
    in_str: str | None = None
    in_verbatim = False
    in_line_comment = False
    in_block_comment = False

    while i < n:
        ch = src[i]
        nxt = src[i + 1] if i + 1 < n else ""

        if in_line_comment:
            if ch == "\n":
                in_line_comment = False
                line += 1
            i += 1
            continue
        if in_block_comment:
            if ch == "*" and nxt == "/":
                in_block_comment = False
                i += 2
                continue
            if ch == "\n":
                line += 1
            i += 1
            continue
        if in_verbatim:
            if ch == '"' and nxt == '"':
                i += 2
                continue
            if ch == '"':
                in_verbatim = False
            elif ch == "\n":
                line += 1
            i += 1
            continue
        if in_str:
            if ch == "\\":
                i += 2
                continue
            if ch == in_str:
                in_str = None
            elif ch == "\n":
                return False, f"unterminated string at line {line}"
            i += 1
            continue

        if ch == "/" and nxt == "/":
            in_line_comment = True
            i += 2
            continue
        if ch == "/" and nxt == "*":
            in_block_comment = True
            i += 2
            continue
        if ch == "@" and nxt == '"':
            in_verbatim = True
            i += 2
            continue
        if ch in ('"', "'"):
            in_str = ch
            i += 1
            continue
        if ch == "\n":
            line += 1
        elif ch in "([{":
            stack.append(ch)
        elif ch in ")]}":
            if not stack or stack[-1] != pairs[ch]:
                return False, f"unmatched '{ch}' at line {line}"
            stack.pop()
        i += 1

    if in_str or in_verbatim:
        return False, "unterminated string at EOF"
    if in_block_comment:
        return False, "unterminated block comment at EOF"
    if stack:
        return False, f"unclosed '{stack[-1]}' at EOF"
    return True, "ok"


def check_cs_syntax() -> None:
    for rel in CS_FILES:
        p = ROOT / rel
        if not p.exists():
            check(False, f"{rel}: файл не найден")
            continue
        raw = p.read_bytes()
        check(b"\r" not in raw, f"{rel}: переводы строк LF")
        src = raw.decode("utf-8")
        ok, detail = scan_cs_brackets(src)
        check(ok, f"{rel}: баланс скобок и кавычек C# ({detail})")


def normalize_surfaces(src: str, literals: dict[str, str]) -> str:
    def replace_token(match: re.Match[str]) -> str:
        if match["comment"] is not None:
            return " "
        kind = match["kind"]
        return literals.get(kind, match[0]) if kind is not None else match[0]

    return CS_TOKEN.sub(replace_token, src)


def read_surface_literals() -> dict[str, str]:
    src = normalize_surfaces(read(SURFACE_KINDS), {})
    declarations = re.findall(rf'\bconst\s+string\s+((?:{CS_STRING}|[^;"])+);', src)
    assignment = rf'(?:^|,)\s*(\w+)\s*=\s*({CS_STRING})(?=\s*(?:,|$))'
    literals: dict[str, str] = {}
    for declaration in declarations:
        for name, literal in re.findall(assignment, declaration):
            literals[name] = literal
    return literals


def check_parity() -> None:
    literals = read_surface_literals()
    fmix = normalize_surfaces(read("unity/Kvartal.SoundDsp/FootstepsMix.cs"), literals)
    st = normalize_surfaces(read("unity/Kvartal.SoundDsp/SurfaceTables.cs"), literals)
    pf = read("unity/Kvartal01/Assets/Kvartal/Core/Player/Adapter/PlayerFootsteps.cs")
    wt = read("unity/Kvartal.SoundDsp.Tests/WorldTests.cs")
    pft = read("unity/Stubs~/AdapterCheck/PlayerFootstepsTests.cs")
    wmix = read("unity/Kvartal.SoundDsp/WeatherMix.cs")

    variants = re.search(r"\bVariants\s*=\s*[^;{]*\{(.*?)\};", fmix, re.DOTALL)
    variants_body = variants[1] if variants else ""
    variant_counts = set(re.findall(rf"\{{\s*({CS_STRING})\s*,\s*(\d+)\s*\}}", variants_body))
    for kind, cnt in (("grass", 4), ("metal", 4), ("water", 3), ("wood", 4), ("glass", 4), ("gravel", 4)):
        check((f'"{kind}"', str(cnt)) in variant_counts, f"FootstepsMix.cs: Variants содержит {kind}={cnt}")

    for alias in ('case "wood":', 'case "parquet": return "wood";', 'case "glass":', 'case "shards": return "glass";',
                  'case "gravel":', 'case "dirt":', 'case "soil": return "gravel";'):
        check(alias in fmix, f"FootstepsMix.cs: KindOf содержит {alias}")

    groups = re.search(r"\bGroupNames\s*=\s*\{([^}]*)\}", st)
    group_names = set(re.findall(CS_STRING, groups[1])) if groups else set()
    for grp in ('"wood"', '"parquet"', '"glass"', '"gravel"', '"dirt"'):
        check(grp in group_names, f"SurfaceTables.cs: GroupNames содержит {grp}")
    name_tokens = set(re.findall(rf"\bnm\.Contains\(\s*({CS_STRING})\s*\)", st))
    for token in ('"parquet"', '"паркет"', '"wood"', '"plank"', '"доск"',
                  '"glass"', '"стекл"', '"оскол"',
                  '"gravel"', '"грави"', '"dirt"', '"земл"'):
        check(token in name_tokens, f"SurfaceTables.cs: SurfaceOf проверяет подстроку {token}")

    check("SurfDb.TryGetValue" in wmix and "SurfPitch.TryGetValue" in wmix,
          "WeatherMix.cs: предусмотрен резервный путь для покрытия без параметров дождя")
    check("FootstepsMix.KindOf(SurfaceTables.SurfaceOf" in pf,
          "PlayerFootsteps.cs: делегирует в SurfaceTables.SurfaceOf и FootstepsMix.KindOf")
    check("ExtendedSurfacesAndFootstepsMatchGodot" in wt,
          "WorldTests.cs: добавлен тест ExtendedSurfacesAndFootstepsMatchGodot")
    check("ExtendedSurfaceStepsPlayNewClips" in pft,
          "PlayerFootstepsTests.cs: добавлен тест ExtendedSurfaceStepsPlayNewClips")


def check_csproj_contract() -> None:
    dsp = read("unity/Kvartal.SoundDsp/Kvartal.SoundDsp.csproj")
    dsp_tests = read("unity/Kvartal.SoundDsp.Tests/Kvartal.SoundDsp.Tests.csproj")
    adapter_tests = read("unity/Stubs~/AdapterCheck/Kvartal.AdapterCheck.csproj")
    check("<LangVersion>9.0</LangVersion>" in dsp and "<TargetFramework>netstandard2.1</TargetFramework>" in dsp
          and "<TreatWarningsAsErrors>true</TreatWarningsAsErrors>" in dsp,
          "Kvartal.SoundDsp.csproj: C# 9.0, netstandard2.1 и TreatWarningsAsErrors=true")
    check("<LangVersion>9.0</LangVersion>" in dsp_tests and "<TargetFramework>net8.0</TargetFramework>" in dsp_tests,
          "Kvartal.SoundDsp.Tests.csproj: C# 9.0 + net8.0")
    check("<LangVersion>9.0</LangVersion>" in adapter_tests and "<TargetFramework>net8.0</TargetFramework>" in adapter_tests,
          "Kvartal.AdapterCheck.csproj: C# 9.0 + net8.0 (кортежи C# 7+ валидны)")


def check_vectors_no_regression() -> None:
    vec_path = ROOT / "tests/vectors/sound.json"
    if not vec_path.exists():
        check(False, "tests/vectors/sound.json не найден")
        return
    data = json.loads(vec_path.read_text(encoding="utf-8"))
    substrings = {
        "wood": ("parquet", "паркет", "wood", "plank", "доск"),
        "glass": ("glass", "стекл", "оскол"),
        "gravel": ("gravel", "грави", "dirt", "земл"),
    }
    collisions = []
    for name, expected in data["weather"]["surface_of"]:
        if name.startswith("meta:") or name.startswith("parent:"):
            continue
        low = name.lower()
        for surface, tokens in substrings.items():
            if expected != surface and any(token in low for token in tokens):
                collisions.append((name, surface, expected))
    check(not collisions, f"tests/vectors/sound.json: нет коллизий новых подстрок с существующими векторами ({collisions})")

    new_kinds = {"wood": "wood", "parquet": "wood", "glass": "glass", "shards": "glass",
                 "gravel": "gravel", "dirt": "gravel", "soil": "gravel"}
    conflicts = [kind for kind, expected in data["footsteps"]["kind_of"].items()
                 if kind in new_kinds and expected != new_kinds[kind]]
    check(not conflicts, f"tests/vectors/sound.json: нет расходящихся ожиданий в footsteps.kind_of ({conflicts})")


def main() -> int:
    check_cs_syntax()
    check_parity()
    check_csproj_contract()
    check_vectors_no_regression()

    for line in CHECKS:
        print(line)
    for line in ERRORS:
        print(line, file=sys.stderr)
    print(f"\n[fps-audit-unity-footsteps] passed={len(CHECKS)} failures={len(ERRORS)}")
    return 1 if ERRORS else 0


if __name__ == "__main__":
    sys.exit(main())
