# People assets

| Asset | Author | License | Link |
|---|---|---|---|
| Human models Male_Adult_01/03/04/06/07/08/09/10/12/13/18, Female_Adult_01/02/04/07/13/17, Police_Male_01/02/03, Security_Male_01 (FBX and textures downscaled to 1024 px) | Microsoft (Microsoft Rocketbox Avatar Library) | MIT | https://github.com/microsoft/Microsoft-Rocketbox |
| Animations including m/f idle, walk, run, run_fast, crouch_idle, idle_nervous (baked into rocketbox_anims.res with root motion removed) | Microsoft (Microsoft Rocketbox) | MIT | https://github.com/microsoft/Microsoft-Rocketbox |

I-21 uses `Male_Adult_01`, its color and normal maps, plus `m_idle_neutral_01` and `m_walk_neutral` from `rocketbox_anims.res` in rullina/kvartal01 at `f10b434`. Godot 4.6.2 and Blender 4.3.2 produced one FBX with two clips. [Microsoft Rocketbox version and MIT](https://github.com/microsoft/Microsoft-Rocketbox/blob/0943055db6ec570bcef9f2c8b41c9e5467c808f9/LICENSE.md) · [Microsoft notice](demo-reactions.md#microsoft-notice)

Code generates blood, muzzle flashes and rifles (AKS-74U for PPS, AR rifle with red dot for SWAT).
Since delivery 3, external models take priority with procedural fallback for missing files.
- assets/characters/weapons/pps_aks74u.glb — “AKS-74U”, jeandiz, Sketchfab uid f290460c6a3649e985dc9460d31d5490 (downloaded by the Vehicles team. Uses only the assembled model without suppressor or cartridges)
- assets/characters/weapons/swat_rifle.glb — “HK 416 A7”, r4m, Sketchfab uid a16768f0ffa24737a4fe324a411cfbd9 (cartridges on stand removed at load)
Shared sounds from `res://audio/sfx/` (scream0..7, panic, far, metal, hit).

## Mannequin #122

[rullina/kvartal01](https://github.com/rullina/kvartal01) · [comparison and terms](../docs/unity/character-reaction.md). Project code generates geometry, colors, animation and mark patterns. Masses and profiles come from the project's `Actors/Bodies/rocketbox-joint-map.json` table. No Microsoft Rocketbox, PuppetMaster or Active Ragdolls files imported into the scene.
