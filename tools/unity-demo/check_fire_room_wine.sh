#!/usr/bin/env bash
set -euo pipefail

if (( $# != 3 )); then
  echo "Usage: $0 /path/to/FireRoom.exe SOURCE_SHA /path/to/report-root" >&2
  exit 2
fi

player=$(realpath "$1")
revision=$2
mkdir -p -- "$3"
report=$(mktemp -d "$(realpath "$3")/fire-room.XXXXXXXX")
log="$report/player.log"
win_report="Z:${report//\//\\}"

cd -- "$(dirname "$player")"
wine "./$(basename "$player")" -force-d3d11 -screen-fullscreen 0 -screen-width 960 -screen-height 540 \
  -logFile "$win_report\\player.log" -kvFireRoomCheck -kvFireRevision "$revision" &
pid=$!

cleanup() {
  local status=$?
  trap - EXIT
  xdotool keyup w s r >/dev/null 2>&1 || true
  if kill -0 "$pid" 2>/dev/null; then kill "$pid" 2>/dev/null || true; fi
  if (( status != 0 )) && [[ -f "$log" ]]; then tail -n 90 "$log" >&2; fi
  exit "$status"
}
trap cleanup EXIT

await_marker() {
  local marker=$1 deadline=$((SECONDS + $2))
  until grep -Fq -- "$marker" "$log" 2>/dev/null; do
    if (( SECONDS >= deadline )) || ! kill -0 "$pid" 2>/dev/null; then
      echo "FireRoom: did not observe '$marker' in $log" >&2
      return 1
    fi
    sleep .1
  done
}

await_marker "KV-FIRE-WIN64 READY sha=$revision scene=FireRoom" 60
window=$(timeout 12s xdotool search --sync --onlyvisible --name 'Kvartal01|FireRoom' | sed -n '1p')
xdotool windowfocus --sync "$window"

for pass in 1 2; do
  await_marker "KV-FIRE-WIN64 pass=$pass walk-in" 15
  xdotool keydown w
  await_marker "KV-FIRE-WIN64 pass=$pass inside" 15
  xdotool keyup w

  await_marker "KV-FIRE-WIN64 pass=$pass walk-out" 35
  xdotool keydown s
  await_marker "KV-FIRE-WIN64 pass=$pass reset" 15
  xdotool keyup s keydown r
  await_marker "KV-FIRE-WIN64 pass=$pass restored" 10
  xdotool keyup r
done

wait "$pid"
grep -Fq "KV-FIRE-WIN64 PASS sha=$revision scene=FireRoom passes=2" "$log"
grep '^KV-FIRE-WIN64' "$log" | tr -d '\r'
