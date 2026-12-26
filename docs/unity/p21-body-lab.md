# P2.1 · Enemy body physics

Recommended model and effort — Astra High. Follow [AGENTS.md](../../AGENTS.md).
Work alone in rullina/kvartal01. Leave DemoCompare unchanged. Coordinate any
shared edit in [#203](https://github.com/rullina/kvartal01/issues/203) first.

Build one private desktop Win64 player. Treat ARSA and Open Delirium++ as
full game modules and release candidates. Require both in this comparison.
Use Unity PhysX as the baseline. Farabi chooses after playing. Leave the PR in draft.

- Use a separate scene and module with a floor, stairs, wall and scripted or drivable Niva.
  Send all four colliders to both native engines. Cite source for API limits and test the closest alternative.
- Match the fighter, mass and inputs across engines. Include sliders for the civilian
  (75 kg) and armored fighter (110 kg), an engine selector and restart.
- Keep balance after a light push. Fall after a heavy push and stand on the actual
  surface clear of walls. On leg hits buckle the knee, bend and reach for the wound.
  React locally to arm and torso hits. At suitable speed fold around the bumper,
  roll onto the hood and subtract the transferred momentum from the car.
- Test 1, 10, 40 and 80 fighters. Show FPS, disable VSync, log frame times by engine
  and count. Use fixed steps and prevent jumps and tunneling at low frame rates.
- Automate stairs, wall, impact, leg hit and recovery on every engine. Report failures,
  timings, recommendations and gaps in real Windows testing. Supply controls and
  one private Win64 ZIP. Keep paid source assets and licensed binaries out of Git.
  Never publish this test player or attach it to a public artifact.

## Release terms

The [pinned license](https://github.com/lucsss86/Open-Delirium-PlusPlus/blob/2ff3653bf97b6edf44e1572fbdea45a8fd4b871c/LICENSE)
specifies GPL-3.0-only. Section 2 permits private use and modification without
conveyance. Sections 5 and 6 govern conveying covered works and corresponding
source. The additional permission covers free Unreal Engine combinations only.
It excludes third-party game data. Use the SDK's own character.
Check the actual distribution arrangement and applicable permissions before
shipping a Unity combination. Engine selection alone does not determine release rights.
See [physics](../../credits/demo-compare/README.md), [fighters](../../credits/demo-compare-models.md)
and [Niva](../../credits/niva-pilot.txt).
