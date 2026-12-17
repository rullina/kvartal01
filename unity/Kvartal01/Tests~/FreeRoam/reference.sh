#!/bin/sh
set -eu
cd "$(dirname "$0")/../../../.."
dir=unity/Kvartal01/Tests~/FreeRoam
case "$(godot --version)" in 4.6.2.*) ;; *) echo "Use Godot 4.6.2" >&2; exit 1 ;; esac
log=$(mktemp)
trap 'rm -f "$log"' EXIT
probe() {
    name=$1
    shift
    if ! timeout 420 godot --headless --path . --fixed-fps 60 -s "res://$dir/reference.gd" \
        -- --arrival --nomouse --noload --skip-check "$@" >"$log" 2>&1 ||
        grep -Eiq 'SCRIPT ERROR|Parse Error' "$log" || ! grep -q '^\[u81-vector\] ' "$log"; then
        tail -40 "$log" >&2
        exit 1
    fi
    sed -n 's/^\[u81-vector\] //p' "$log" | python3 -c 'import sys,json; print("[\n"+",\n".join("  "+json.dumps(r) for r in json.load(sys.stdin))+"\n]")' > "$dir/$name.json"
    echo "Godot PASS $name"
}
probe drive
probe skip --probe-skip
