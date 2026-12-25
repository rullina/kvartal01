# 04-D2 · Courtyard demo officer

[rullina/kvartal01](https://github.com/rullina/kvartal01) · [D1 source revision](https://github.com/rullina/kvartal01/tree/d60e5f3919ed865e3a801f09f0c7582e3c8d4e74/assets/characters) · [export](https://github.com/rullina/kvartal01/blob/archive/godot/unity/Kvartal01/Assets/Kvartal/DemoReactions/Rig/Source~/extract.gd)

For the owner's personal build. Never distribute raw assets or converted clips separately. Keep author credits and the MIT text below when delivering the build to the owner.

## Model and motion

- **Microsoft Rocketbox Avatar Library** by Microsoft. [Source](https://github.com/microsoft/Microsoft-Rocketbox) · [MIT](https://github.com/microsoft/Microsoft-Rocketbox/blob/0943055db6ec570bcef9f2c8b41c9e5467c808f9/LICENSE.md) · [project credits](people.md). Uses Police_Male_02, six materials with color and normal maps, skeleton, m_idle_look_around_01 and m_crouch_idle from `anims/rocketbox_anims.res` (Git blob `444863bbb996ff8fbffce4bab81c33faace191ad`). Source FBX SHA-256 `4eaef4f8a4043cc72f20c68e0515fb1616ec07a6ef11cd74916b9b7d7eb6cdf4`. The source project downscaled textures.
- **Human Soldier Animations FREE** v2.0, Kevin Iglesias. [Source and author terms](https://kevdev.itch.io/human-soldier-animations-free) · [project credits](animations.md). Project records specify the Standard Unity Asset Store EULA. Use only within the project. No resale or separate redistribution. Uses retargeted walk_forward, run_forward and ar_aim from `anims/rocketbox_combat.res` (Git blob `3673cfc2151f576142f925e1d5ba644ddfd5e07b`). No source FBXs included.
- **[HK 416 A7 (free download)](https://sketchfab.com/3d-models/hk-416-a7-free-download-a16768f0ffa24737a4fe324a411cfbd9)** — [r4m](https://sketchfab.com/r4m), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Author, URL and license appear in `asset.extras` of the original `weapons/swat_rifle.glb`, SHA-256 `072ba303f2a3986c7c49a6bed1c21b29a79ceaab0f72ca0bd9d989c920a037ec`. Removed the display stand with cartridges, adjusted axes, scale and attachment point, and packed roughness and metallic maps for URP.

Godot 4.7.2 export converts meshes and skeleton to Unity axes, retains weights and samples five clips at 30 Hz. Unity takes finger poses from ar_aim and aligns both hands with the weapon using IK. Source snapshot `Rig/Resources/D2Swat.d2swat` has SHA-256 `9fcfaa359a4c2b2fb1b35130593793f0e40d86fce488e272051ff713db47bd14`.

## Microsoft notice

```text
MIT License

Copyright (c) 2020 Microsoft

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```
