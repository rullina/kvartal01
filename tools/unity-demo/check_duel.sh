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
trap 'grep -E "KV-DUEL|Exception|Error" "$log" | tail -n 90 || true' EXIT

observe() {
  for i in {1..200}; do
    if [ "$(grep -Fc "KV-DUEL $1" "$log" 2>/dev/null || true)" -ge "${2:-1}" ] 2>/dev/null; then return; fi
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
  sleep .09
}
reset_round() {
  local before
  before=$(grep -Fc 'KV-DUEL RESET' "$log")
  xdotool windowfocus --sync "$window"
  press r
  observe RESET "$((before + 1))"
  # Wait for a fresh focused update after this R, not the initial Awake or a previous run.
  for i in {1..80}; do
    if awk '/KV-DUEL RESET/{ready=0} /KV-DUEL LIVE/{ready=1} END{exit !ready}' "$log"; then return; fi
    sleep .1
  done
  echo "Сцена не принимает ввод" >&2
  exit 1
}
observe RESET
window=$(xdotool search --onlyvisible --name '^Kvartal01' | tail -1)
xdotool windowfocus --sync "$window"
xdotool mousemove --window "$window" 400 225
sleep 1
xdotool click 1
sleep .5
for button in 1 3; do
  if [ "$button" = 1 ]; then strike=Jab; else strike=Cross; fi
  before=$(grep -Fc "KV-DUEL INPUT Start $strike" "$log" || true)
  reset_round
  xdotool mousemove_relative -- 2 1
  xdotool mousedown "$button"
  sleep .28
  xdotool mouseup "$button"
  observe "INPUT Start $strike" "$((before + 1))"
done
reset_round
xdotool mousemove_relative -- 32 12
press w
observe 'MOVE'
observe 'LOOK'
import -window "$window" "$report/live.png"
reset_round
press e
observe 'INPUT Start Kick'
reset_round
xdotool keydown f
observe 'INPUT Ready None 1 0'
xdotool keyup f
reset_round
xdotool keydown c
observe 'INPUT Ready None 0 1'
xdotool keyup c
reset_round
press space
observe 'INPUT Step'
press v
observe 'VIEW Side'
sleep .55
press t
observe REPLAY
press v
observe 'VIEW Eyes'
reset_round
before=$(grep -Fc 'KV-DUEL PAUSED' "$log" || true)
press Escape
observe PAUSED "$((before + 1))"
import -window "$window" "$report/pause.png"
press BackSpace
observe 'EXIT CourtyardNiva'
wait "$pid"
echo 'KV-DUEL INPUT PASS'
