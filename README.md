# Kvartal 01

Personal, non-commercial game development project based in Kazakhstan. Russian is my preferred working language. Real-world locations are used as references for fictional game environments. Agents must [work in English](AGENTS.md#ai-optimized-english).

Goal: an open-world first-person game in one district. Today it is separate demos; the [roadmap](docs/ROADMAP.md) moves them into one game, starting with phase P1.

This desktop game uses [Unity 6000.3.30f1](unity/Kvartal01/ProjectSettings/ProjectVersion.txt) with URP. In the demo, walk across the courtyard, get into the Niva, drive and get out again. The goal is to move freely between the courtyard, building and street.

**[Play or open the project](START-HERE.md)** · [Atlas](docs/map/kvartal01-map.html) · [Roadmap](docs/ROADMAP.md) · [Journal](https://github.com/rullina/kvartal01/issues/203)

## Development

Start with the [project rules](AGENTS.md). Work in [unity/Kvartal01](unity/Kvartal01/). Go straight to the file if you know it.

| Task | Start here |
|---|---|
| See state, plan and next task | [Roadmap](docs/ROADMAP.md) |
| Find the code and checks for a change | [Project map](PROJECT.md) |
| Build the demo or test the drive | [Courtyard and Niva](docs/unity/courtyard-niva-demo.md) |
| Check migration history | [Milestones](docs/unity-board.md) · [Unity handoff](docs/HANDOFF.md) |
| Select assets or check terrain | [Selection rules](docs/agents/assets.md) · [Asset bank](https://github.com/rullina/assets) · [Tavda Atlas](https://github.com/rullina/map) |
| Prepare changes for the team | [Pull requests](CONTRIBUTING.md) |

## Skills

[Foundation 1.6.0](.agents/skills/fundament/SKILL.md) · [Research 1.0.0](.agents/skills/research/SKILL.md) · [Benchmark](.agents/skills/poligon/SKILL.md) · [All skills](.agents/skills/)

[Original game archive](https://github.com/rullina/kvartal01/tree/archive/godot) · [Reference data and re-export](tests/reference/README.md). The `main` branch is sufficient for Unity work.
