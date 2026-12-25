# School sources

No external assets. Code generates all geometry, materials (wall, floor and curtain shaders), posters, world map and periodic table.
Labels use the built-in Godot font.

## Unity

- RayFire 2.13 — RayFire Studios. Owner package under RayFire 2 EULA (`Assets/RayFire/Info/License.txt`). [Unity Asset Store](https://assetstore.unity.com/packages/tools/game-toolkits/rayfire-2-342492).

## Rooms 203 and 204, build 12

- assets/satire/portrait.png and map.png — stills generated for school satire in this project. Fictional map.
- assets/satire/banner.png and screen0.png … screen6.png — original layouts via tools/school_ui.cjs, Node.js, @napi-rs/canvas and DejaVu Sans. Only final textures required at runtime.
- scripts/school/demo.gd synthesizes the school intercom sound. The owner supplied the line.

## Fire

- [Fireplace Sound Loop](https://opengameart.org/content/fireplace-sound-loop) — PagDev, [CC0](https://creativecommons.org/publicdomain/zero/1.0/). Converted fire.wav to `audio/school/fireplace.ogg` for positional audio. Mono, low cut below 60 Hz, peak compression and Vorbis encoding. Chose the 29.26 s loop for its large background-to-peak range. Compared with five-second [Fire Loop](https://opengameart.org/content/fire-loop) by Iwan Gabovitch (qubodup), CC BY 3.0, excluded from game.
- Flames use an original procedural shader with FastNoiseLite. Smoke, sparks and soot share project procedural textures from `scripts/fx/fx_lib.gd`.

## Doors

Door sounds `audio/sfx/door_open.ogg`, `door_creak.ogg`, `door_shut.ogg` use existing recordings (mono, Vorbis, ffmpeg).
- [100 CC0 Metal and Wood SFX](https://opengameart.org/content/100-cc0-metal-and-wood-sfx) — Barina, [CC0](https://creativecommons.org/publicdomain/zero/1.0/). `door_open_01` (handle click in `door_open`), `wood_close_02` (closed-door impact, `door_shut`).
- [Creaky light wooden door](https://opengameart.org/content/creaky-light-wooden-door) — HaelDB, [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/). Creak at 0–1.45 s (in `door_open`) and 3.4–4.05 s (`door_creak`).
Also considered [Door open, door close](https://opengameart.org/content/door-open-door-close) (looneybits, CC0) and [Door Open, Door Close SET](https://opengameart.org/content/door-open-door-close-set) (LitmusDragon, CC0). Both long compilations were awkward for short events.

## SWAT radio during defense of 203

Scripts and processing for Kvartal 01. Created `audio/voice/assault_*.ogg` locally with [Piper](https://github.com/OHF-Voice/piper1-gpl) 1.9.2 (OHF-Voice, GPL-3.0) and mixed to 22.05 kHz mono. Game includes only audio tracks. Russian speech models from [rhasspy/piper-voices](https://huggingface.co/rhasspy/piper-voices), [OHF-Voice](https://github.com/OHF-Voice/voice-datasets) sets under CC0 per model cards.

- [ru_RU-denis-medium](https://huggingface.co/rhasspy/piper-voices/blob/main/ru/ru_RU/denis/medium/MODEL_CARD) — go, pair, cover, lost, flash, back, contact.
- [ru_RU-dmitri-medium](https://huggingface.co/rhasspy/piper-voices/blob/main/ru/ru_RU/dmitri/medium/MODEL_CARD) — move, side, smoke, hold, wound, down, window.

Only enemy radio uses speech synthesis. Yarik's lines await owner recordings.

## Unity room 203

- [White Stucco](https://polyhaven.com/a/white_stucco) — Amal Kumar, Poly Haven, [CC0](https://polyhaven.com/license). Light fine-grained plaster retains two-tone walls. Compared with White Plaster 02, Grey Plaster 03, Painted Plaster Wall and Plastered Wall 05.
- [Linoleum Brown](https://polyhaven.com/a/linoleum_brown) — Rob Tuytel, Poly Haven, [CC0](https://polyhaven.com/license). Warm classroom floor with a subtle pattern. Old Linoleum Flooring 01 and Terrazzo Tiles have stronger contrast.

`tools/unity203/Unity/Assets/Finishes` holds original 1024×1024 color, OpenGL normal and roughness maps. Both surfaces tile every 2×2 m.

## Unity environment, steps 1–13

Gemini created the procedural OBJ, MTL and PNG pack for rullina/kvartal01 interiors, corridor, stairs, roof and schoolyard. ChatGPT refined it during acceptance. Original project materials. [Catalog and previews](../docs/unity/environment-assets-catalog.md).
