"""Run against a clean imported Godot worktree at the pinned revision."""
import argparse, json, os, subprocess, shutil, tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
PIN = "9ecc86c7140791e254ae2bcfbd655150d6579f03"
parser = argparse.ArgumentParser()
parser.add_argument("source", type=Path)
parser.add_argument("actions", nargs="+", choices=["doors", "layout", "review", "shot", "export", "test", "source", "straight", "source-straight"])
parser.add_argument("--godot", default="godot")
parser.add_argument("--out", type=Path, default=HERE/"Unity/Assets/StreamingAssets/203")
args = parser.parse_args()
src, out = args.source.resolve(), args.out.resolve()
out.mkdir(exist_ok=True, parents=True)
def git(*a):
    return subprocess.check_output(["git",*a],cwd=src,text=True).strip()

if git("rev-parse","HEAD") != PIN or git("diff","--name-only","HEAD","--","scripts","tests","scenes","assets","project.godot"):
    raise SystemExit("Use a clean Godot worktree at "+PIN)
if not subprocess.check_output([args.godot,"--version"],text=True).startswith("4.6.2."):
    raise SystemExit("Godot 4.6.2 required")

def read(name):
    return (HERE/"godot"/name).read_text(encoding="utf-8")

def script(action):
    if action != "shot":
        return read(("test" if action in ("layout","source","straight","source-straight") else action)+".gd.inc")+read("helpers.gd.inc")
    original = (src/"tests/shots.gd").read_text(encoding="utf-8")
    hook = '\timg.save_png("%s/%s.png" % [out, p.id])'
    assert original.count(hook) == 1
    return (original.replace(hook, hook+"\n"+read("camera.gd.inc"))
            .replace('\t\tawait _shoot(p)', '''\t\tawait _shoot(p)
		var extra: Dictionary = p.duplicate()
		extra.id = "room_203_overview"
		extra.yaw = -0.63
		extra.pitch = -0.08
		await _shoot(extra)''') + read("helpers.gd.inc"))

for action in args.actions:
    # Unique disposable files. The game's code and shot definitions stay intact.
    with tempfile.NamedTemporaryFile(dir=src,prefix="slice203_"+action) as temp:
        name=Path(temp.name).name
    gd, scene = [src/(name+ext) for ext in (".gd",".tscn")]
    try:
        gd.write_text(script(action),encoding="utf-8")
        scene.write_text((src/"tests/shots.tscn").read_text(encoding="utf-8")
                         .replace("tests/shots.gd",gd.name), encoding="utf-8")
        opts = ["--resolution","1024x576","--fixed-fps","60"] if action in ("shot","review") else ["--headless","--fixed-fps","60"]
        cmd = [args.godot,"--path",str(src),*opts,"--audio-driver","Dummy",scene.name,
               "--","--shots="+out.as_posix(),"--only=room_203","--quality=3","--nomouse","--mode="+action]
        if action=="layout":
            cmd.append(str(HERE/"Unity/Assets/Layout203.json"))
        proc = subprocess.run(cmd,cwd=src,timeout=1800 if action in ("shot","review") else 180,
                              capture_output=True,text=True,encoding="utf-8",errors="replace")
        log = proc.stdout+proc.stderr
        print(log,flush=True)
        # The full game can retain one resource at shutdown, after both captures.
        # Keep the diagnostic visible. Never suppress a render error or a failed exit.
        errors = log
        if action=="shot" and "[shots] done: 2 points" in proc.stdout:
            errors = errors.replace("ERROR: 1 resources still in use at exit (run with --verbose for details).", "", 1)
        if proc.returncode or any(e in errors.upper() for e in ("SCRIPT ERROR","PARSE ERROR","ERROR:")):
            raise SystemExit("Godot "+action+" failed")
        if action=="shot":
            for label in ("room_203","room_203_overview"):
                if not (out/(label+".png")).stat().st_size or json.loads((out/(label+".json")).read_bytes())["id"]!=label:
                    raise SystemExit("Incomplete capture: "+label)
    finally:
        for item in (gd,scene,gd.with_suffix(".gd.uid")):
            item.unlink(missing_ok=True)
    if action=="export":
        doc=json.loads((out/"slice.json").read_bytes())
        for path in {m["asset"] for m in doc["materials"] if m.get("asset")}:
            assert path.startswith("res://assets/satire/") and ".." not in path
            dst=out/path[6:]
            dst.parent.mkdir(exist_ok=True,parents=True)
            shutil.copyfile(src/path[6:],dst)
