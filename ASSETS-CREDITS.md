# Build 32

Code builds the new cases, glove and radio. Evacuation audio reuses existing sounds and a synthesized creak. Rocketbox actors and clips were already in the project. No new downloads.

# Build 31

scripts/arrival/niva.gd generates the body, lighting and drive-by animation. Scene reuses project models, materials and sounds. Sources below and in credits/. No new external assets.

# Map sources

| Asset | Author | License | Link |
|---|---|---|---|
| District building layout (blocks_data.gd) | OpenStreetMap contributors | ODbL 1.0 | https://www.openstreetmap.org/copyright |
| Textures Asphalt024C, Concrete034, Plaster001, Bricks105, CorrugatedSteel005, PavingStones138, Grass004, Ground054, Rubber004, Rust009, Metal041B, Bark014 | ambientCG (Lennart Demes) | CC0 1.0 | https://ambientcg.com/ |
| LeafSet022, LeafSet024, LeafSet010 combined into leaves_*.png canopy atlases | ambientCG (Lennart Demes) | CC0 1.0 | https://ambientcg.com/ |
| HDRI kloppenheim_01_puresky | Greg Zaal, Poly Haven | CC0 1.0 | https://polyhaven.com/a/kloppenheim_01_puresky |
| HDRI kloofendal_overcast_puresky | Greg Zaal, Poly Haven | CC0 1.0 | https://polyhaven.com/a/kloofendal_overcast_puresky |
| Bench painted_wooden_bench | Kirill Sannikov, Poly Haven | CC0 1.0 | https://polyhaven.com/a/painted_wooden_bench |
| VAZ-2107 model (assets/env/props/vaz2107/2107.glb) | FeliksNovoselskyi (discover3d/FeliksNovoselskyi__Godot-3d-car repository) | Available free on GitHub. No license stated. Personal game. | https://github.com/discover3d/FeliksNovoselskyi__Godot-3d-car |
| Trash bin (assets/env/props/container/garbage.glb) | AkiraNim (CLTCrossing, SimpleTown pack) | Available free on GitHub. No license stated. Personal game. | https://github.com/AkiraNim/CLTCrossing |
# People assets

| Asset | Author | License | Link |
|---|---|---|---|
| Human models Male_Adult_01/03/04/06/07/08/09/10/12/13/18, Female_Adult_01/02/04/07/13/17, Police_Male_01/02/03, Security_Male_01 (FBX and textures downscaled to 1024 px) | Microsoft (Microsoft Rocketbox Avatar Library) | MIT | https://github.com/microsoft/Microsoft-Rocketbox |
| Animations including m/f idle, walk, run, run_fast, crouch_idle, idle_nervous (baked into rocketbox_anims.res with root motion removed) | Microsoft (Microsoft Rocketbox) | MIT | https://github.com/microsoft/Microsoft-Rocketbox |

Code generates blood, muzzle flashes and rifles (AKS-74U for PPS, AR rifle with red dot for SWAT).
Since delivery 3, external models take priority with procedural fallback for missing files.
- assets/characters/weapons/pps_aks74u.glb — “AKS-74U”, jeandiz, Sketchfab uid f290460c6a3649e985dc9460d31d5490 (downloaded by the Vehicles team. Uses only the assembled model without suppressor or cartridges)
- assets/characters/weapons/swat_rifle.glb — “HK 416 A7”, r4m, Sketchfab uid a16768f0ffa24737a4fe324a411cfbd9 (cartridges on stand removed at load)
Shared sounds from `res://audio/sfx/` (scream0..7, panic, far, metal, hit).
# School sources

No external assets. Code generates all geometry, materials (wall, floor and curtain shaders), posters, world map and periodic table.
Labels use the built-in Godot font.
# Sound credits
No external assets. tools/sound/synth.py synthesizes all new sounds (audio/sound/*.wav)
using a port of kvartal/heli/src/heli-audio.js under project terms.
Remaining sounds reuse res://audio/sfx/*.mp3 and res://audio/voice/*.mp3.
# Sketchfab vehicle downloads (sign-in required)

Cloud downloads require sign-in. Use the links below. All listings use CC Attribution 4.0 (CC-BY), allowing game use
with author credit (CREDITS.md entries below). Download **glTF** (zip) or **GLB**.
Extract unchanged into these locations. The loader detects any .glb/.gltf filename.

| Vehicle | Project folder |
|---|---|
| PPS UAZ | `res://assets/vehicles/uaz/` |
| SWAT armored vehicle | `res://assets/vehicles/swat/` |
| Police helicopter | `res://assets/vehicles/heli_police/` |
| Attack helicopter | `res://assets/vehicles/heli_gunship/` |

## First choices
1. **PPS UAZ** — “Uaz 459 police low poly”, K1RY8A, ~10k triangles, police livery included.
   https://sketchfab.com/3d-models/uaz-459-police-low-poly-dc1cae342936483e9797f99066d2de2f
2. **SWAT armored vehicle** — “Russian GAZ TIGR”, 42manako, ~42k triangles, dark armored car.
   https://sketchfab.com/3d-models/russian-gaz-tigr-05422a53305843828f8150e37a645fe9
3. **Police helicopter** — “Cedric-EC135 Waving-190 Rotor”, PatrickBiani, ~20k triangles (EC135).
   https://sketchfab.com/3d-models/cedric-ec135-waving-190-rotor-09fbae3edc0a44bea7dbb7ed7644df6b
4. **Attack helicopter** — “Russian Mil Mi-35M”, 42manako, ~74k triangles (within 80k budget).
   https://sketchfab.com/3d-models/russian-mil-mi-35m-cf353814ef14488599336f752b85d5d4

## Alternatives
- UAZ — “Uaz-469”, Yo.Ri, ~12k — https://sketchfab.com/3d-models/uaz-469-70c8691c6fb64b859fbfc16babfa2c5f
  (no livery, keep the project’s police patrol markings ПОЛИЦИЯ/ППС), “uaz 469”, Okopchi, ~48k —
  https://sketchfab.com/3d-models/uaz-469-1f58a38deb854829bd1b1ba1c15555d0
- Armored vehicle — “Armored Van Security Vehicle”, zainzafar, ~18k —
  https://sketchfab.com/3d-models/armored-van-security-vehicle-a1b3a0b5726c489eb8453b7805a59f42 ;
  “Russian KamAZ-63968 Typhoon”, 42manako, ~25k —
  https://sketchfab.com/3d-models/russian-kamaz-63968-typhoon-7917e553c5cd4ccaa64629fa025c1fbf
- Police helicopter — “Police Helicopter 1 (Unity3D)”, r34maxpro, ~13k —
  https://sketchfab.com/3d-models/police-helicopter-1-unity3d-1413af2d442c4b729d7ba2ec3500872e
- Attack helicopter — “Russian Ka-52 Alligator”, 42manako, ~20k —
  https://sketchfab.com/3d-models/russian-ka-52-alligator-9b31733ceed24be49b2f621487b35ea9

Licenses checked via Sketchfab API on 15 December (all `by`). Recheck each listing at download.
Excluded NonCommercial/ShareAlike models and game rips.

## CREDITS.md entries (include downloaded models only)
- «Uaz 459 police low poly» — K1RY8A — CC BY 4.0 — https://sketchfab.com/3d-models/uaz-459-police-low-poly-dc1cae342936483e9797f99066d2de2f
- «Russian GAZ TIGR» — 42manako — CC BY 4.0 — https://sketchfab.com/3d-models/russian-gaz-tigr-05422a53305843828f8150e37a645fe9
- «Cedric-EC135 Waving-190 Rotor» — PatrickBiani — CC BY 4.0 — https://sketchfab.com/3d-models/cedric-ec135-waving-190-rotor-09fbae3edc0a44bea7dbb7ed7644df6b
- «Russian Mil Mi-35M» — 42manako — CC BY 4.0 — https://sketchfab.com/3d-models/russian-mil-mi-35m-cf353814ef14488599336f752b85d5d4
# Vehicle credits

No external assets in the original set. Code generates models (PPS UAZ, SWAT armored car, helicopters), smoke, glow and soot textures
and rotor sounds using primitives, FastNoiseLite and AudioStreamGenerator synthesis.
Geometry and parameters ported from our kvartal-12 and kvartal/heli/src/*.js.
Siren, engine, explosion and metal sounds come from shared project res://audio/sfx/.

## External models (delivery 4, Sketchfab, downloaded with user token for personal game only, no publication)
- assets/vehicles/uaz — «UAZ-469 1973», zhe_kan, uid 027fa204… (190k tris)
- assets/vehicles/swat — “GAZ-2330 Tigr”, 42manako, ripped from Squad, uid 2b3a105c… (82k)
- assets/vehicles/heli_police — «Airbus EC135», CloudHub OmniTeam, uid a37ebfbf… (201k)
- assets/vehicles/heli_gunship — “Mi-35M”, 42manako, ripped from Call to Arms, uid cf353814… (74k)
- assets/weapons/aks74u — “AKS-74U”, jeandiz, uid f290460c6a3649e985dc9460d31d5490 (2 copies, assembled at x≈0 and disassembled at x≈150, plus cartridges. Units cm, barrel along −Z)
- assets/weapons/hk416 — “HK 416 A7”, r4m, uid a16768f0ffa24737a4fe324a411cfbd9 (cm, barrel along X)
# Weapons credits
- Bolt Action Rifle 7.62 — Mateusz Sadek, Poly Haven (https://polyhaven.com/a/bolt_action_rifle_7_62), CC0.
- PKM machine gun viewmodel — “PKM Machine Gun” by Li Zheng, Sketchfab uid 79bc67a78b434e65950f0257fe5f09a5, CC BY 4.0 (assets/weapons/mg/pkm.glb, downloaded with user token). If absent mg.gd builds the earlier procedural model.
