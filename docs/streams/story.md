# Story

**Owner decision (2026-12-15) — The prologue takes place in daylight.** The prologue sets the time of day to `k=0.11` (`sky.set_time(0.11)`). The day-to-evening cycle starts at that daylight setting. Do not change the lighting.

**Owner decision (2026-12-15) — The player starts with an AK-74M and a PM. The starting loadout excludes the PKM.** See [weapons.md](https://github.com/rullina/kvartal01/blob/archive/godot/docs/streams/weapons.md).

## Unity migration

[rullina/kvartal01 #50](https://github.com/rullina/kvartal01/pull/50) added [free-roam arrival and exit](../unity/free-roam-arrival.md) to the shared project. Both ride branches were checked against 21 Godot frames and 389 C# checks passed. Connecting the host to the shared scene, running EditMode and Windows acceptance remain open. The scripted prologue stays a separate mode.

## U-80 and U-13 · Unity cutscenes and subtitles

The step 1 adapter connects the timeline, story overlay, choice card and recorded voice playback. Bootstrap still needs to connect `IStorySceneBridge`, controls and camera switching. [Adapter guide](../unity/story-cutscenes-adapter.md).
