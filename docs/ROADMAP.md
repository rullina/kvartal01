# Kvartal 01 roadmap

[rullina/kvartal01](https://github.com/rullina/kvartal01) · [Atlas](map/kvartal01-map.html) · [Ideas](map/ideas.md)

## Goal as of 19 December 2026

Build one Unity sandbox with a courtyard, driveway and a placeholder school populated by adult NPCs. Players choose when to enter, explore, test character and object physics, return to the Niva and drive away. Collisions physically damage the car.

The plan excludes the scripted sequence after entering the classroom. Omit evacuation, Yarik’s loudspeaker announcement, roll call, the scripted police arrival and related transitions. Keep the F1 officer as the courtyard reaction test.

## Sandbox milestones

- **M0 · Stabilize F1.** The owner ran Win64 and reported one bug. The officer jumped to a different position on standing up. [#161](https://github.com/rullina/kvartal01/pull/161) brought the grip fix into [#160](https://github.com/rullina/kvartal01/pull/160). [#162](https://github.com/rullina/kvartal01/pull/162) brought in the D2 and U-30 fixes. A live officer must rise where they fell. An incapacitated officer must stay down. Reset must restore the initial courtyard.
- **M1 · Courtyard and school.** Connect the yard, driveway and walkable interior. Start with room 203, the corridor and the door. Players must be able to enter and leave at any time, return to the parked Niva, get in and drive away.
- **M2 · Adult NPCs and physics.** Add several adult test characters indoors. Keep passages clear and transitions from animation to physics stable. Check reactions, windows, doors, props and reset in the same scene.
- **M3 · Niva damage.** Connect [U-52](unity/niva-damage-adapter.md). Light and heavy impacts must cause different amounts of cumulative damage at the contact point. Use the same car in the shared scene for the control run, repeat impact and reset.
- **M4 · Win64 acceptance.** Complete two consecutive runs in one build. Cover entry and exit, adult NPCs, sandbox interactions, boarding, collisions, driving away and restoring the initial state. Record SHA, controls, sound and FPS on the owner’s PC.

[Ideas and references](map/ideas.md) include reactions to kicks for every adult NPC, a chase across Russian off-road terrain and towing or lifting a vehicle with a cable. These ideas have no milestone yet. Require high, stable FPS when accepting physics and effects.

Maintain the Tavda map separately in [rullina/map](https://github.com/rullina/map). L-23 and L-24 working conditions await a separate decision. Follow [AGENTS.md](../AGENTS.md) in the meantime.

[Archived migration plan, 17 December](https://github.com/rullina/kvartal01/blob/archive/godot/docs/archive/ROADMAP-2026-12-17.md)
