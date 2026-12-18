"""Read-only structural check, complementary to Unity's native importer test."""
from pathlib import Path
import re, json, math
r = Path(__file__).resolve().parents[2]
paths = [p for p in r.rglob("*") if not any(x.endswith("~") for x in p.relative_to(r).parts)]
for p in paths:
    if p.suffix != ".meta":
        assert Path(str(p) + ".meta").is_file(), p
metas = [p for p in paths if p.suffix == ".meta"] + [r.with_suffix(".meta")]
def guid(path): return re.search(r"^guid: ([\da-f]{32})$", path.read_text(), re.M)[1]
guids = [guid(p) for p in metas]
assert len(guids) == len(set(guids)), "duplicate GUID"
assemblies = list(r.rglob("*.asmdef"))
for p in assemblies:
    assert json.loads(p.read_text())["name"]
presets = r / "Presets"
mixer_path = presets / "DemoAudio.mixer"
mixer = mixer_path.read_text()
p = (r / "Resources/Kvartal/DemoAudio/CourtyardPreview.asset").read_text()
objects = {i:body for i, body in re.findall(r"--- !u!\d+ &(\d+)\n(.*?)(?=--- !u!|\Z)", mixer, re.S)}
assert len(objects) == 10 # controller, root + 3 children, 4 attenuation nodes, snapshot
assert set(re.findall(r"\{fileID: (\d+)\}", mixer)) - {"0"} <= set(objects)
assert guid(r / "DemoAudioProfile.cs.meta") in p
mixer_guid = guid(presets / "DemoAudio.mixer.meta")
master = objects["24300002"]
for field, name in (("ambienceGroup","Ambience"), ("footstepsGroup","Footsteps"), ("vehicleGroup","Vehicle")):
    lookup = re.search(rf"{field}: \{{fileID: (\d+), guid: {mixer_guid}, type: 2\}}", p)
    target = lookup[1]
    assert f"m_Name: {name}\n" in objects[target]
    assert f"- {{fileID: {target}}}" in master
    effect = re.search(r"m_Effects:\n  - \{fileID: (\d+)\}", objects[target])[1]
    assert "m_EffectName: Attenuation" in objects[effect]
assert "previewWhenMissing: 1" in p
assert (r / "../../../../../credits/sound.md").resolve().name == "sound.md"
print(f"PASS structure: {len(guids)} unique asset/folder GUIDs; {len(assemblies)} asmdefs; profile and mixer GUID/fileIDs resolve; 3 routed buses + Master. Native import not run.")
