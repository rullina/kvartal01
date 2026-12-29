# Kvartal 01

Personal, non-commercial desktop game based in Kazakhstan. Real locations inform fictional environments. Use [Russian for the owner and narrative, English for engineering](AGENTS.md#ai-optimized-english).

An open-world first-person game set in one district.

This desktop game uses [Unity 6000.3.30f1](unity/Kvartal01/ProjectSettings/ProjectVersion.txt) with URP. In the demo, walk across the courtyard, get into the Niva, drive and get out again. The goal is to move freely between the courtyard, building and street.

**[Play or open the project](START-HERE.md)** · [Game design](docs/DESIGN.md)

## Development

Start with the [project rules](AGENTS.md). Work in [unity/Kvartal01](unity/Kvartal01/). Go straight to the file if you know it.

| Task | Start here |
|---|---|
| Check game constraints and known limits | [Gameplay and physics](docs/DESIGN.md#foundation) |
| Find the code and checks for a change | [Project map](PROJECT.md) |
| Build the demo or test the drive | [Courtyard and Niva](docs/unity/courtyard-niva-demo.md) |
| Check migration history | [Unity evidence](docs/unity/status.md) · [Unity handoff](docs/HANDOFF.md) |
| Select assets or check terrain | [Selection rules](docs/agents/assets.md) · [Asset bank](https://github.com/rullina/assets) · [Tavda map](https://github.com/rullina/map) |
| Propose a change | [Pull requests](CONTRIBUTING.md) |

## Skills

[Foundation 1.6.0](.agents/skills/fundament/SKILL.md) · [Research 1.0.0](.agents/skills/research/SKILL.md) · [Benchmark](.agents/skills/poligon/SKILL.md) · [All skills](.agents/skills/)

[Original game archive](https://github.com/rullina/kvartal01/tree/archive/godot) · [Reference data and re-export](tests/reference/README.md). The `main` branch is sufficient for Unity work.
