"""DemoCompare E3. Local-only, stdlib, Python 3.10+. Never certifies gameplay."""
import argparse
import hashlib
import json
import os
import platform
import re
import shutil
import stat
import struct
import subprocess
import sys
import tempfile
from datetime import datetime, timezone
from pathlib import Path, PureWindowsPath

CASES = {
    "arsa": ("-kvDemoCompare",), "open": ("-kvDemoCompare",),
    "no-arsa": ("-kvDemoCompare",), "no-open": ("-kvDemoCompare",),
    "yard": (), "duo": ("-kvDuo",),
}
SHA = re.compile(r"[0-9a-f]{64}")
GIT = re.compile(r"[0-9a-f]{40}")
PROJECT_VERSION = "unity/Kvartal01/ProjectSettings/ProjectVersion.txt"


def require(ok, detail):
    if not ok:
        raise ValueError(detail)


def digest(p):
    h = hashlib.sha256()
    with p.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def checked_tape(p):
    value = digest(p)
    sidecar = Path(str(p) + ".sha256")
    require(sidecar.read_text(encoding="ascii").strip() == value, "E1 tape/sidecar mismatch")
    return value


def safe_rel(s):
    require(isinstance(s, str) and s and "\\" not in s, "use relative slash-separated paths")
    w = PureWindowsPath(s)
    require(not w.drive and not w.root and
            all(x not in ("", ".", "..") and not x.endswith((" ", ".")) and
                not any(ord(c) < 32 or c in '<>:"|?*' for c in x)
                and not PureWindowsPath(x).is_reserved() for x in s.split("/")),
            "invalid build-relative path")
    return s


def no_link(p):
    st = p.lstat()
    require(not stat.S_ISLNK(st.st_mode) and not
            (getattr(st, "st_file_attributes", 0) & 0x400), "links/reparse points not supported")
    return st


def inventory(root):
    """Include all regular files, even hidden files. Never follow a junction."""
    require(stat.S_ISDIR(no_link(root).st_mode), "not a build directory")
    hashes = {}
    def walk(folder):
        for p in folder.iterdir():
            mode = no_link(p).st_mode
            if stat.S_ISDIR(mode):
                walk(p)
            else:
                require(stat.S_ISREG(mode), "not a regular build file")
                hashes[safe_rel(p.relative_to(root).as_posix())] = digest(p)
    walk(root)
    return hashes


def amd64_image(p):
    with p.open("rb") as f:
        require(f.read(2) == b"MZ", "player is not PE")
        f.seek(60)
        off = int.from_bytes(f.read(4), "little")
        f.seek(off)
        require(f.read(6) == b"PE\x00\x00\x64\x86", "expected AMD64 PE player")


def fingerprint(lock):
    return hashlib.sha256(json.dumps(lock, sort_keys=True, ensure_ascii=True,
                                     separators=(",", ":")).encode("ascii")).hexdigest()


def check_lock(lock):
    require(isinstance(lock, dict) and lock.get("schema") == "kv.e3.build-lock/1", "unknown lock")
    require(GIT.fullmatch(lock["source"]) and SHA.fullmatch(lock["tapeSha256"]), "bad source/tape hash")
    require(isinstance(lock["files"], dict) and lock["files"] and all(
        safe_rel(k) and SHA.fullmatch(v) for k, v in lock["files"].items()), "bad file digest")
    paths = list(lock["files"])
    require(len(set(k.casefold() for k in paths)) == len(paths), "ambiguous Windows paths")
    exe = safe_rel(lock["player"])
    require(exe in paths and exe.lower().endswith(".exe"), "missing player")
    require(isinstance(lock["unityVersion"], str) and lock["unityVersion"].strip(), "missing editor version")
    require(set(lock["sdks"]) == {"arsa", "open"}, "need ARSA and Open")
    stamp = safe_rel(lock["sourceStamp"])
    require(stamp in paths and stamp.casefold() != exe.casefold(), "missing build source stamp")
    claimed = {exe.casefold(), stamp.casefold()}
    for sdk in lock["sdks"].values():
        require(isinstance(sdk["version"], str) and sdk["version"].strip(), "missing SDK version")
        files = sdk["files"]
        require(isinstance(files, list) and files, "missing SDK files")
        for k in files:
            require(k in paths and k.casefold() not in claimed, "missing or overlapping SDK file")
            claimed.add(k.casefold())
    return lock


def write_new(path, data):
    with path.open("x", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, sort_keys=True, indent=2)
        f.write("\n")


def under(path, root):
    return path.resolve().is_relative_to(root.resolve())


def seal(a):
    repo = a.repo.resolve()
    def git(*args):
        return subprocess.check_output(["git", "-C", str(repo), *args], text=True).strip()
    require(GIT.fullmatch(a.source) and git("rev-parse", "HEAD") == a.source, "source SHA mismatch")
    require(not git("status", "--porcelain=v1", "--untracked-files=all"), "source checkout is not clean")
    inputs = ("unity/Kvartal01/Assets/Kvartal/DemoCompare/Host", "tools/demo-compare/replay",
              "docs/unity/demo-compare/acceptance")
    for path in inputs:
        require(git("ls-tree", "-r", "--name-only", "HEAD", "--", path), "missing integration input: " + path)
    stamp = safe_rel(a.source_stamp)
    require((a.build / stamp).read_text(encoding="utf-8-sig").strip() == a.source,
            "build-time source stamp differs from checkout")
    ver = re.search(r"^m_EditorVersion: ([^\s]+)$", git("show", "HEAD:" + PROJECT_VERSION), re.M)
    require(ver, "cannot establish project editor version")
    require(not under(a.out, a.build) and not under(a.tape, a.build), "keep lock and tape outside build")
    lock = dict(schema="kv.e3.build-lock/1", source=a.source, sourceStamp=stamp, unityVersion=ver[1],
                tapeSha256=checked_tape(a.tape), files=inventory(a.build), player=safe_rel(a.exe),
                sdks={s: {"version": getattr(a, s + "_version"), "files": getattr(a, s)}
                      for s in ("arsa", "open")})
    check_lock(lock)
    amd64_image(a.build / lock["player"])
    write_new(a.out, lock)
    print("LOCKED (build/source provenance must be checked against the build log):", fingerprint(lock))


def exclusions(lock, case):
    return sorted(lock["sdks"][case[3:]]["files"]) if case.startswith("no-") else []


def evidence_argv(lock, case):
    return [lock["player"], *CASES[case], "-logFile", "<case>/Player.log"]


def stage(lock, build, tape, dest, case):
    """An empty destination is essential, also for the second run after restart."""
    check_lock(lock)
    require(case in CASES, "unknown case")
    require(not under(dest, build) and not under(build, dest), "case directory overlaps build")
    require(not dest.exists(), "will not reuse a case directory")
    require(inventory(build) == lock["files"], "build differs from lock")
    require(checked_tape(tape) == lock["tapeSha256"], "input tape differs from lock")
    excluded = set(exclusions(lock, case))
    dest.mkdir()
    player_dir = dest / "Player"
    expected = {k: v for k, v in lock["files"].items() if k not in excluded}
    # Preserve empty directories as well as files. Only designated SDK files
    # disappear in negative controls; the sealed source folder is never edited.
    def omit(directory, entries):
        relative = Path(directory).relative_to(build)
        return [name for name in entries if (relative / name).as_posix() in excluded]
    shutil.copytree(build, player_dir, ignore=omit, copy_function=shutil.copyfile)
    require(inventory(player_dir) == expected, "copy or negative-control SDK inventory differs")
    target = dest / "input" / tape.name
    target.parent.mkdir()
    shutil.copyfile(tape, target)
    shutil.copyfile(str(tape) + ".sha256", str(target) + ".sha256")
    require(checked_tape(target) == lock["tapeSha256"], "staged tape differs")
    return player_dir / lock["player"], target, sorted(excluded)


def win64():
    return os.name == "nt" and struct.calcsize("P") == 8 and platform.machine().upper() in ("AMD64", "X86_64")


def worker(args):
    # Dedicated short-lived process. Assign THIS worker before spawning the player,
    # so the player and descendants inherit the job without a creation race.
    import ctypes
    from ctypes import wintypes as w
    k = ctypes.WinDLL("kernel32", use_last_error=True)
    def fn(name, result, *params):
        f = getattr(k, name)
        f.argtypes, f.restype = params, result
        return f
    class Basic(ctypes.Structure):
        _fields_ = [("processTime", ctypes.c_int64), ("jobTime", ctypes.c_int64),
                    ("flags", w.DWORD), ("minWS", ctypes.c_size_t), ("maxWS", ctypes.c_size_t),
                    ("maxProcesses", w.DWORD), ("affinity", ctypes.c_size_t),
                    ("priority", w.DWORD), ("scheduling", w.DWORD)]
    class Extended(ctypes.Structure):
        _fields_ = [("basic", Basic), ("io", ctypes.c_uint64 * 6), ("memory", ctypes.c_size_t * 4)]
    job = fn("CreateJobObjectW", w.HANDLE, w.LPVOID, w.LPCWSTR)(None, None)
    ext = Extended()
    ext.basic.flags = 0x2000  # JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
    if not job or not fn("SetInformationJobObject", w.BOOL, w.HANDLE, ctypes.c_int,
                         w.LPVOID, w.DWORD)(job, 9, ctypes.byref(ext), ctypes.sizeof(ext)):
        raise ctypes.WinError(ctypes.get_last_error())
    proc = fn("GetCurrentProcess", w.HANDLE)()
    if not fn("AssignProcessToJobObject", w.BOOL, w.HANDLE, w.HANDLE)(job, proc):
        raise ctypes.WinError(ctypes.get_last_error())  # fail closed, never launch uncontained
    p = subprocess.Popen(args, cwd=Path(args[0]).parent, close_fds=True,
                         stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    # job handle is not inherited; OS closes our last handle on worker exit.
    print(json.dumps({"playerPid": p.pid, "playerExit": p.wait()}))


def run_case(a):
    require(win64(), "BLOCKED: native Windows x64 and a 64-bit x64 Python are required")
    require(1 <= a.timeout <= 86400, "timeout must be 1..86400 seconds")
    lock = check_lock(json.loads(a.lock.read_text(encoding="utf-8")))
    require(not under(a.out, a.build), "output must be outside the sealed build")
    require(not under(a.build, a.out), "sealed build must not be inside output")
    a.out.mkdir(parents=True, exist_ok=True)
    dest = (a.out / (a.case + "-" + str(a.round))).resolve()
    dest.mkdir()  # never overwrite previous evidence
    result = {"schema": "kv.e3.case/1", "case": a.case, "round": a.round,
              "source": lock["source"], "lockId": fingerprint(lock), "tapeSha256": lock["tapeSha256"],
              "platform": platform.platform(), "checks": "NOT_ASSESSED", "execution": "NOT_STARTED",
              "startedUtc": datetime.now(timezone.utc).isoformat()}
    try:
        with tempfile.TemporaryDirectory(dir=dest) as tmp:
            exe, tape, excluded = stage(lock, a.build, a.tape, Path(tmp) / "case", a.case)
            amd64_image(exe)
            result["excluded"] = excluded
            log = dest / "Player.log"
            args = [str(exe), *CASES[a.case], "-logFile", str(log)]
            result["argv"] = evidence_argv(lock, a.case)
            print("Case:", a.case, "round", a.round, "mode flags:", list(CASES[a.case]), flush=True)
            print("In DemoCompare select the requested backend and replay this input in the GUI:")
            print(tape, "\nSave output evidence OUTSIDE the temporary player, in", dest, flush=True)
            try:
                child = subprocess.run([sys.executable, __file__, "_worker", *args],
                                       stdout=subprocess.PIPE, text=True, timeout=a.timeout, check=True)
                result.update(json.loads(child.stdout))
                result["execution"] = "EXITED"
            except subprocess.TimeoutExpired:
                result["execution"] = "TIMEOUT"
                raise ValueError("timeout; worker job terminated")
            if log.is_file():
                result["logSha256"] = digest(log)
            require(checked_tape(tape) == lock["tapeSha256"], "tape or sidecar changed during run")
            require("logSha256" in result and log.stat().st_size, "missing current player log")
            require(result["playerExit"] == 0, "nonzero player exit; inspect locally")
    except BaseException:
        result["execution"] = {"TIMEOUT": "TIMEOUT", "NOT_STARTED": "BLOCKED"}.get(
            result["execution"], "FAILED")
        raise
    finally:
        result["endedUtc"] = datetime.now(timezone.utc).isoformat()
        write_new(dest / "case.json", result)
    print("Process exited. Gameplay, native/refusal evidence and physical observations NOT ASSESSED.")


def inventory_cases(out, lock):
    """Show missing/failing execution separately from behavior; never auto-pass."""
    lock = check_lock(lock)
    incomplete = 0
    for n in (1, 2):
        for name in CASES:
            folder = out / (name + "-" + str(n))
            record = folder / "case.json"
            state = "NOT_RUN"
            if record.is_file():
                r = json.loads(record.read_text(encoding="utf-8"))
                require(r.get("schema") == "kv.e3.case/1" and r.get("case") == name and r.get("round") == n and
                        r.get("lockId") == fingerprint(lock) and r.get("source") == lock["source"] and
                        r.get("tapeSha256") == lock["tapeSha256"], "mismatched case record: " + name)
                state = r.get("execution")
                require(state in {"EXITED", "FAILED", "TIMEOUT", "BLOCKED"}, "invalid execution state")
                if state == "EXITED":
                    require(r.get("argv") == evidence_argv(lock, name) and
                            r.get("excluded") == exclusions(lock, name), "incorrect mode or SDK exclusions")
                    log = folder / "Player.log"
                    require(type(r.get("playerExit")) is int and r["playerExit"] == 0 and
                            type(r.get("playerPid")) is int and r["playerPid"] > 0 and
                            log.is_file() and log.stat().st_size > 0 and
                            digest(log) == r.get("logSha256"), "unverified process log")
            elif folder.exists():
                state = "INTERRUPTED"
            print(n, name, state, "behavior: NOT_ASSESSED", sep="\t")
            incomplete += state != "EXITED"
    return incomplete


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__)
    subs = p.add_subparsers(dest="cmd", required=True)
    subs.add_parser("plan")
    s = subs.add_parser("seal", help="lock an already-built, clean, trusted player folder")
    for k in ("repo", "build", "tape", "out"):
        s.add_argument("--" + k, required=True, type=Path)
    for k in ("source", "source-stamp", "exe", "arsa-version", "open-version"):
        s.add_argument("--" + k, required=True)
    for sdk in ("arsa", "open"):
        s.add_argument("--" + sdk, action="append", required=True, help="one relative SDK file; repeat as needed")
    r = subs.add_parser("run")
    for k in ("build", "tape", "lock", "out"):
        r.add_argument("--" + k, required=True, type=Path)
    r.add_argument("--case", required=True, choices=list(CASES))
    r.add_argument("--round", required=True, type=int, choices=(1, 2))
    r.add_argument("--timeout", type=int, default=900)
    report = subs.add_parser("inventory", help="summarize process evidence; does not assess behavior")
    report.add_argument("--out", required=True, type=Path)
    report.add_argument("--lock", required=True, type=Path)
    a = p.parse_args(argv)
    if a.cmd == "plan":
        for n in (1, 2):
            for case, flags in CASES.items():
                print(n, case, " ".join(flags) or "(default)", "NOT_RUN", sep="\t")
    elif a.cmd == "inventory":
        count = inventory_cases(a.out, json.loads(a.lock.read_text(encoding="utf-8")))
        require(count == 0, f"{count}/12 processes not confirmed; inspect outstanding rows")
    elif a.cmd == "seal":
        seal(a)
    else:
        run_case(a)


if __name__ == "__main__":
    try:
        if sys.argv[1:2] == ["_worker"]:
            require(win64(), "Windows x64 required")
            worker(sys.argv[2:])
        else:
            main()
    except (ValueError, OSError, KeyError, TypeError, subprocess.SubprocessError) as error:
        sys.exit(str(error) or type(error).__name__)
