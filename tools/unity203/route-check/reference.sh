#!/bin/sh
# Godot 4.6.2, after import. Use a separate slot for every launch.
set -eu
cd "$(dirname "$0")/../../.."
case "$(godot --version)" in
    4.6.2.*) ;;
    *) echo 'Use Godot 4.6.2' >&2; exit 1 ;;
esac
log=$(mktemp)
trap 'rm -f "$log"' EXIT
probe() {
    if ! timeout 420 godot --headless --path . --fixed-fps 60 -s res://tools/unity203/route-check/reference.gd \
        -- --menu --nomouse --noload "$@" >"$log" 2>&1 ||
        grep -Eiq 'SCRIPT ERROR|Parse Error' "$log" || ! grep -q '^\[probe\] PASS$' "$log"; then
        cat "$log" >&2
        exit 1
    fi
    grep '^\[probe\]' "$log"
}
probe
probe --via103
probe --skip-probe
probe --skip-probe --via103
