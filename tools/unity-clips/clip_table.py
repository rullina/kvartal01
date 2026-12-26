#!/usr/bin/env python3
"""Map Rocketbox clips to Humanoid (U-30) and detect broken clip references.

  python3 tools/unity-clips/clip_table.py build   # Rewrite docs/unity/clip-table.csv and .md
  python3 tools/unity-clips/clip_table.py check   # Read only. Exit 1 for mismatches.

Sources
  tests/vectors/clips.json  Both clip libraries and runtime selections exported by
                            tools/unity-clips/export_clips.sh in the archived Godot project.
  tests/reference/**/*.gd.txt  Check for new consumers and scan the actor, player body
                               and crowd snapshots for rb/, cb/ and crowd/ references.
  tools/unity-assets/rocketbox.py  Humanoid mapping of bones Unity can and cannot retarget.

Fail for missing clips, new scripts attaching clip libraries, new dynamic names,
changes to the expected set of generated names, invalid Unity clip names
or stale tracked tables.
Requires only Python 3. Runs without Godot."""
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

# Reject add_animation_library or rocketbox_*.res in scripts outside this list.
CONSUMERS = {
    "scripts/actors/actor.gd": ("rb", "cb"),
    "scripts/weapons/body.gd": ("cb",),
    "scripts/arrival/audience.gd": ("rb",),   # The crowd calls rb "crowd".
}
REFERENCE = os.path.join(ROOT, "tests", "reference")
# Resolve bare clip names in each consumer.
BARE_LIB = {"scripts/actors/actor.gd": "cb", "scripts/weapons/body.gd": "cb", "scripts/arrival/audience.gd": "crowd"}

# Dynamic clip names come from Godot (clips.json). Check each construction site
# against its explicit set so new sites and missing clips fail validation.
DYNAMIC = [
    {"file": "scripts/actors/actor.gd", "literal": "cb/%s_%s", "what": "rifle stance: ar/crouch/kneel × aim/shoot",
     "expect": ["cb/%s_%s" % (a, b) for a in ("ar", "crouch", "kneel") for b in ("aim", "shoot")]},
    {"file": "scripts/actors/actor.gd", "literal": "cb/", "what": "death (death_a…d) and hit reaction (hit_*)",
     "expect": ["cb/death_a", "cb/death_b", "cb/death_c", "cb/death_d", "cb/hit_a", "cb/hit_b", "cb/hit_chest", "cb/hit_head"]},
    {"file": "scripts/weapons/body.gd", "literal": "cb/", "what": "player body clip by speed and direction",
     "expect": ["cb/crouch_idle", "cb/crouch_walk", "cb/idle", "cb/sprint"]
     + ["cb/run_" + d for d in ("forward", "backward", "left", "right", "forwardleft", "forwardright", "backwardleft", "backwardright")]
     + ["cb/walk_" + d for d in ("forward", "backward", "left", "right", "forwardleft", "forwardright", "backwardleft", "backwardright")]},
    {"file": "scripts/arrival/audience.gd", "literal": "crowd/f_", "what": "female crowd prefix (rb clips with f_)",
     "expect": ["crowd/f_idle_nervous_01", "crowd/f_run_neutral"]},
    {"file": "scripts/arrival/audience.gd", "literal": "crowd/m_", "what": "male crowd prefix (rb clips with m_)",
     "expect": ["crowd/m_idle_nervous_01", "crowd/m_run_neutral"]},
]
ACTOR_RB_LITERAL_LIB = "rb"
UNITY_NAME_OK = re.compile(r"^[A-Za-z][A-Za-z0-9_]*$")


def read(path):
    with open(os.path.join(REFERENCE, path + ".txt"), encoding="utf-8") as f:
        return f.read()


def gd_strings(text):
    """Yield (line number, literal text) for GDScript string literals outside comments."""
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
    """Check clip consumer snapshots against the animation table."""
    problems, found = [], []
    for path in sorted(glob.glob(os.path.join(REFERENCE, "**", "*.gd.txt"), recursive=True)):
        rel = os.path.relpath(path, REFERENCE).replace(os.sep, "/")[:-4]
        with open(path, encoding="utf-8") as f:
            text = f.read()
        if re.search(r"add_animation_library|rocketbox_(anims|combat)\.res|AnimationPlayer", text):
            found.append(rel)
            if rel not in CONSUMERS:
                problems.append("new animation script missing from the table: %s" % rel)
    for rel in CONSUMERS:
        if rel not in found:
            problems.append("missing clip consumer file (renamed?): %s" % rel)
    return problems


def scan_refs():
    """Collect library-prefixed and bare clip references from code."""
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
    import rocketbox  # tools/unity-assets/rocketbox.py maps Humanoid to Bip01.
    return set(rocketbox.build_map().values())


def observed(vec):
    """Map each prefixed clip name selected in the Godot export to its models and consumers."""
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
        add("cb/" + deaths[3], "actor (death)")
    for _, _, clip in vec["react"]:
        add("cb/" + clip, "actor (hit reaction)")
    for r in vec["body_pick"]["cells"]:
        add("cb/" + r[0], "Police_Male_02 (player body)")
    for tail in vec["crowd_clips"]:
        for variant in vec["models"]["civilian"]:
            pre = "f_" if variant.startswith("Female") else "m_"
            add("crowd/" + pre + tail, variant + " (crowd)")
    return users


def resolve(ref, clips):
    """Resolve rb/m_walk_neutral to (library, file name). crowd/ uses rb. Return None if absent."""
    lib, name = ref.split("/", 1)
    real = "rb" if lib == "crowd" else lib
    return (real, name) if name in clips[real] else None


def build(vec):
    """Return table rows and problems."""
    problems = scan_consumers()
    clips = lib_clips(vec)
    hum = humanoid_bones()
    refs, sites = scan_refs()
    users = observed(vec)
    usage = {}   # (lib, name) -> {"users": set, "refs": set, "dyn": set}

    def slot(key):
        return usage.setdefault(key, {"users": set(), "refs": set()})

    # 1. Check direct references.
    for r in refs:
        hit = resolve(r["ref"], clips)
        if hit is None:
            problems.append("%s:%d references missing clip %s" % (r["file"], r["line"], r["ref"]))
            continue
        slot(hit)["refs"].add("%s:%d" % (r["file"], r["line"]))
    # 2. Require exactly the expected dynamic sites and generated names.
    seen = {(s["file"], s["literal"]): s["line"] for s in sites}
    declared = {(d["file"], d["literal"]) for d in DYNAMIC}
    for key in sorted(set(seen) - declared):
        problems.append("%s:%d new dynamic clip name (%r). Update DYNAMIC and the clip export" % (key[0], seen[key], key[1]))
    for d in DYNAMIC:
        key = (d["file"], d["literal"])
        if key not in seen:
            problems.append("%s: dynamic clip site %r disappeared (rewritten?). Update DYNAMIC" % key)
            continue
        got = sorted(c for c in users if resolve(c, clips) and _site_matches(d, c))
        if got != sorted(d["expect"]):
            problems.append("%s:%d (%s): code selects %s, expected %s" % (d["file"], seen[key], d["what"], got, sorted(d["expect"])))
        for c in d["expect"]:
            hit = resolve(c, clips)
            if hit is None:
                problems.append("%s:%d (%s): clip %s missing from library" % (d["file"], seen[key], d["what"], c))
            else:
                slot(hit)["refs"].add("%s:%d" % (d["file"], seen[key]))
    # 3. Check every runtime selection and identify its consumers.
    for clip, who in sorted(users.items()):
        hit = resolve(clip, clips)
        if hit is None:
            consumers = [_display_user(user) for user in sorted(who)]
            problems.append("code selects missing clip %s (%s)" % (clip, consumers))
            continue
        slot(hit)["users"] |= who
    # 4. Build table rows.
    rows = []
    for lib in ("rb", "cb"):
        for name in sorted(clips[lib]):
            c = clips[lib][name]
            u = usage.get((lib, name), {"users": set(), "refs": set()})
            bones = set(c["bones"])
            extra = sorted(bones - hum)
            unity = "%s_%s" % (lib, name)
            if not UNITY_NAME_OK.match(unity):
                problems.append("invalid Unity name for clip %s: %s" % (name, unity))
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
    """Match selected clips to construction sites by prefix and consumer file."""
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
        users = "; ".join(_display_user(u) for u in r["used_by"].split("; "))
        w.writerow({**r, "used_by": users})
    return buf.getvalue()


def to_md(rows, vec):
    used = [r for r in rows if r["status"] == "used"]
    unused = [r for r in rows if r["status"] == "unused"]
    lines = ["# Rocketbox clips for Unity Humanoid (U-30)", "",
             "Do not edit this file by hand. In rullina/kvartal01, run `python3 tools/unity-clips/clip_table.py build` "
             "to regenerate it and the [full table](clip-table.csv) from `tests/vectors/clips.json` "
             "(Godot %s export) and the script scan." % vec["godot"], "",
             "Of %d clips (rb %d, cb %d), the code uses %d and leaves %d unused." % (
                 len(rows), sum(r["library"] == "rb" for r in rows), sum(r["library"] == "cb" for r in rows), len(used), len(unused)), "",
             "Unity asset names cannot contain slashes. Use `<library>_<Godot name>`. "
             "`rb` maps to `rocketbox_anims.res` (called `crowd` in the crowd scripts) and `cb` to `rocketbox_combat.res`.", "",
             "## Clips used in code", "",
             "| Unity clip | Length (s) | Used by | Source | Non-Humanoid tracks (names in CSV) |", "|---|---|---|---|---|"]
    for r in used:
        lines.append("| `%s` | %s | %s | %s | %s |" % (r["unity_name"], r["length_s"], _short(r["used_by"]), r["refs"] or "—", _extra(r["non_humanoid_bones"])))
    lines += ["", "## Clips no script selects", "",
              "These clips stay in the libraries and pipeline. U-02 exports them all. "
              "The Unity game may omit them pending the workstream owner's decision.", ""]
    lines += ["- `%s`" % r["unity_name"] for r in unused]
    lines.append("")
    return "\n".join(lines)


def _extra(bones):
    items = [b for b in bones.split(";") if b]
    root = "Bip01" in items
    face = [b for b in items if b != "Bip01"]
    parts = (["Bip01 root"] if root else []) + (["%d facial" % len(face)] if face else [])
    return ", ".join(parts) or "—"


# Keep legacy rows readable. Only the parenthesized role is display text.
_ROLE_NAMES = {
    "смерть": "death",
    "реакция на попадание": "hit reaction",
    "тело игрока": "player body",
    "толпа": "crowd",
}


def _display_user(user):
    name, sep, role = user.rpartition(" (")
    if not sep or not role.endswith(")"):
        return user
    label = _ROLE_NAMES.get(role[:-1])
    return f"{name} ({label})" if label else user


def _short(users):
    items = [u for u in users.split("; ") if u]
    models = [u for u in items if "(" not in u]
    rest = [_display_user(u) for u in items if "(" in u]
    s = ""
    if models:
        s = "%d models (%s)" % (len(models), ", ".join(models)) if len(models) <= 4 else "%d models" % len(models)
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
        print("clip_table: wrote %d rows to docs/unity/clip-table.csv and .md" % len(rows))
        return 0
    for path, text in ((CSV_OUT, text_csv), (MD_OUT, text_md)):
        old = None
        if os.path.exists(path):
            with open(path, encoding="utf-8") as f:
                old = f.read()
        if old != text:
            problems.append("%s is stale. Run python3 tools/unity-clips/clip_table.py build" % os.path.relpath(path, ROOT))
    if problems:
        print("clip_table: mismatches:")
        print("\n".join("  - " + p for p in problems))
        return 1
    print("clip_table: OK — %d clips, no broken references" % len(rows))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
