# Kvartal 01 project map

[Rules and delivery](AGENTS.md) · [Roadmap and system states](docs/ROADMAP.md) · [Atlas](docs/map/kvartal01-map.html)

Unity 6000.3.30f1, URP, desktop. Current loop includes the daylight courtyard, free roam, school with adult NPCs, and driving the Niva. Verify each feature against code and checks on the active branch.

## Routes

Start at the named file if known. Otherwise choose one row. Paths are relative to [Assets/Kvartal](unity/Kvartal01/Assets/Kvartal/). Run commands from the repository root.

| Area | Sources | First check |
|---|---|---|
| Game build (one Win64 player) and game-wide behaviour | `Game/` | [Build and verify](docs/unity/courtyard-niva-demo.md#build-and-verify) |
| Courtyard, entry, camera, exit | `VisualDemo/Courtyard.unity`, `Vehicles/NivaPilot/NivaPilot.cs`, `DemoVehicleTests/` | [Walk, drive, walk](docs/unity/courtyard-niva-demo.md). Free roam — `dotnet run -c Release --project unity/Kvartal01/Tests~/FreeRoam` |
| Tavda district, private Map pin, rollback | `Vehicles/NivaPilot/Tavda/` | [Play and verify](docs/unity/tavda.md) · [Export the pin](tools/tavda/README.md) |
| Niva damage | `Vehicles/Niva/NivaDamage.cs`, [logic](docs/unity/niva-damage-port.md), [Unity adapter](docs/unity/niva-damage-adapter.md) | `dotnet run -c Release --project unity/Kvartal01/Tests~/Niva` |
| Player and state | `Core/Player/`, `Core/State/`, `Core/StateUnity/` | `dotnet test unity/Kvartal01/Tests~/Player` or `dotnet test unity/Kvartal01/Tests~/CoreState` |
| NPCs and reactions | `Actors/`, `DemoReactions/`, [AI](docs/unity/ai-port.md) | AI — `dotnet run -c Release --project unity/Kvartal01/Tests~/AI`. I-13 — [rig requirements](docs/unity/i13-team.md) |
| School, destruction, district | `School/Destruction/`, `School/Fire/`, `World/District/` | `dotnet test unity/Kvartal01/Tests~/Destruction` or `dotnet test unity/Kvartal01/Tests~/District`. Fire — `dotnet run -c Release --project unity/Kvartal01/Tests~/Fire` |
| Sound | `DemoAudio/`, `Sound/`, [audio](docs/unity/sound-port.md) | `dotnet run -c Release --project unity/Kvartal01/Tests~/Sound`. DSP — `dotnet test unity/Kvartal.SoundDsp.Tests` |
| Weapons and story | `Weapons/`, `DemoPistol/`, `Story/` | `dotnet test unity/tests/Kvartal.Weapons.Tests` or `dotnet test unity/Kvartal.Story.Tests` |

Other commands — [.NET checks](.github/workflows/dotnet.yml). Logic tests cannot verify scenes. For gameplay exercise the scene or adapter and check [FPS rules](docs/fps-rules.md) and [audit](docs/fps-audit.md). For import, build, or Win64 see [Unity CI](docs/unity/ci.md). [First PC launch](START-HERE.md).

## Other work

- [Atlas, roadmap and ideas](docs/map/UPDATE.md) — edit [data](docs/map/atlas.json) or [ideas](docs/map/ideas.json). Run `python docs/map/build.py`, then `python docs/map/build.py --check`. The build generates the Atlas, `docs/ROADMAP.md` and the catalog.
- Migration history — [handoff](docs/HANDOFF.md), [status](docs/unity-board.html), [idea requirements and auto-merge restrictions](docs/unity/MASTER-PROMPT.md).
- [Asset selection and porting](docs/agents/assets.md), [credits](credits/), [assets](https://github.com/rullina/assets), [story drafts](SCENARIO.md).
- [Godot archive](https://github.com/rullina/kvartal01/tree/archive/godot) and [Unity test references](tests/reference/README.md).
- [Standing rules](AGENTS.md) and [project audit on request](.agents/skills/project-audit/SKILL.md). Update affected paths and commands here with the code.
