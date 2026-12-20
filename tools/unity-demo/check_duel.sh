#!/usr/bin/env bash
# Called inside a dedicated Xvfb display. Exercise the actual Input System and the normal entry point.
set -euo pipefail
report=$1
player=$2
win_report="Z:${report//\//\\}"
log="$report/keys.log"
wine "$player" -force-d3d11 -screen-fullscreen 0 -screen-width 800 -screen-height 450 \
  -kvDuel -kvDuelKeys -logFile "$win_report\keys.log" &
pid=$!
trap 'tail -n 55 "$log" || true' EXIT

observe() {
  for i in {1..160}; do
    if grep -Fq "KV-DUEL $1" "$log" 2>/dev/null; then return; fi
    kill -0 "$pid"
    sleep 0.15
  done
  echo "Нет события $1" >&2
  exit 1
}
press() {
  xdotool keydown "$1"
  sleep .18
  xdotool keyup "$1"
}
observe RESET
window=$(xdotool search --onlyvisible --name '^Kvartal01' | tail -1)
xdotool windowfocus --sync "$window"
sleep .6
for button in 1 3; do
  press r
  sleep .25
  xdotool mousedown "$button"
  sleep .2
  xdotool mouseup "$button"
  if [ "$button" = 1 ]; then observe 'INPUT Start Jab'; else observe 'INPUT Start Cross'; fi
done
press r
press e
observe 'INPUT Start Kick'
press r
xdotool keydown f
observe 'INPUT Ready None 1 0'
xdotool keyup f
press r
xdotool keydown c
observe 'INPUT Ready None 0 1'
xdotool keyup c
press r
press space
observe 'INPUT Step'
press v
observe 'VIEW Side'
press t
observe REPLAY
press v
observe 'VIEW Eyes'
test "$(grep -Fc 'KV-DUEL RESET' "$log")" -ge 6
xdotool key Alt+F4
wait "$pid"
echo 'KV-DUEL INPUT PASS'
