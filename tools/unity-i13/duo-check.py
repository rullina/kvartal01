"""Check the simultaneous CourtyardNiva probe without mistaking a missing launch for success."""
import re
import sys
from pathlib import Path

def check(path):
    lines = path.read_text(encoding="utf-8-sig", errors="replace").splitlines()
    if any("DUO FAILED" in s or "Exception:" in s for s in lines):
        raise ValueError(f"{path}: exception in Unity")
    contacts = [s for s in lines if s.startswith("DUO CONTACT ")]
    expected = [f"DUO CONTACT tick={tick} engine={name} shot={shot} slot=10 ok=True "
                for tick,shot in [(8,True),(28,False)] for name in ["ARSA","Open Delirium++"]]
    if len(contacts) != 4 or not all(c.startswith(e) for c,e in zip(contacts,expected)):
        raise ValueError(f"{path}: missing, rejected or repeated contact")
    rigs = [s for s in lines if s.startswith("DUO RIG ")]
    arms = {(engine, arm) for engine in ("ARSA", "Open Delirium++") for arm in ("14", "18")}
    # Scalar F3 fields follow the player culture; Vector3 separators below do not.
    measurement = r"([0-9]+[.,][0-9]+)"
    for line in rigs:
        match = re.fullmatch(rf"DUO RIG engine=(.+) arm=(\d+) upper={measurement} wrist={measurement}", line)
        if not match or match.groups()[:2] not in arms:
            raise ValueError(f"{path}: unknown or repeated arm measurement")
        arms.remove(match.groups()[:2])
        # Unity checks the strict limits before rounding measurements to millimetres.
        upper, wrist = (float(value.replace(",", ".")) for value in match.groups()[2:])
        if upper > .09 or wrist > .13:
            raise ValueError(f"{path}: D2 arm outside native pose")
    if arms:
        raise ValueError(f"{path}: incomplete D2 rig check")
    events = [s for s in lines if s.startswith(("DUO START ", "DUO STAND ", "DUO OK "))]
    if len(events) != 3 or not events[0].startswith("DUO START "):
        raise ValueError(f"{path}: incomplete session")
    def positions(line, prefix):
        v = r"\((-?\d+\.\d+), (-?\d+\.\d+), (-?\d+\.\d+)\)"
        match = re.fullmatch(prefix + " arsa=" + v + " open=" + v, line)
        if not match:
            raise ValueError(f"{path}: unexpected event {line}")
        return tuple(map(float, match.groups()))
    x1,h1,_,x2,h2,_ = positions(events[1], "DUO STAND tick=180")
    if x1 >= x2 or min(h1,h2) < .5:
        raise ValueError(f"{path}: invalid initial pose")
    end = positions(events[2], "DUO OK tick=250")
    if min(end[2],end[5]) < .15:
        raise ValueError(f"{path}: missing response after side swap")
    return end

if __name__ == "__main__":
    if len(sys.argv) < 2:
        raise SystemExit("usage: python duo-check.py duo.log [repeat.log ...]")
    for arg in sys.argv[1:]:
        result = check(Path(arg))
        print(f"{arg}: PASS 250 ticks, ARSA dz={result[2]}, Open++ dz={result[5]}")
