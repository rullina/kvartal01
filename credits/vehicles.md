# Vehicle credits

No external assets in the original set. Code generates models (PPS UAZ, SWAT armored car, helicopters), smoke, glow and soot textures
and rotor sounds using primitives, FastNoiseLite and AudioStreamGenerator synthesis.
Geometry and parameters ported from our kvartal-12 and kvartal/heli/src/*.js.
Siren, explosion and metal sounds come from shared project res://audio/sfx/.

## External models (delivery 4, Sketchfab, downloaded with user token for personal game only, no publication)
- assets/vehicles/uaz — «UAZ-469 1973», zhe_kan, uid 027fa204… (190k tris)
- assets/vehicles/swat — “GAZ-2330 Tigr”, 42manako, ripped from Squad, uid 2b3a105c… (82k)
- assets/vehicles/heli_police — «Airbus EC135», CloudHub OmniTeam, uid a37ebfbf… (201k)
- assets/vehicles/heli_gunship — “Mi-35M”, 42manako, ripped from Call to Arms, uid cf353814… (74k)
- assets/weapons/aks74u — “AKS-74U”, jeandiz, uid f290460c6a3649e985dc9460d31d5490 (2 copies, assembled at x≈0 and disassembled at x≈150, plus cartridges. Units cm, barrel along −Z)
- assets/weapons/hk416 — “HK 416 A7”, r4m, uid a16768f0ffa24737a4fe324a411cfbd9 (cm, barrel along X)

## Drivable Niva

| Asset | Author and source | Terms and changes |
| --- | --- | --- |
| 3D body, interior and wheels (`assets/vehicles/niva/niva_v2.glb`) | Greg McKechnie (`@mckechniegreg6`), [Lada Niva (Sketchfab)](https://sketchfab.com/3d-models/lada-niva-26ebf5872bce4ff4ad2baee41882d6b2), uid `26ebf5872bce4ff4ad2baee41882d6b2` | **CC BY 4.0** (`http://creativecommons.org/licenses/by/4.0/`). Converted to Godot meters (`+Y` up, `−Z` forward, 2.20 m wheelbase), aligned wheels with `spec.gd` hubs, adjusted door and hatch hinges, separated windows and lights, repainted body beige `#9e8b64` and removed blue door patch. |
| Body, wheels, trunk (procedural fallback) | Project team, [original model](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/arrival/niva.gd) | Internal project materials. Full automatic procedural geometry fallback if `niva_v2.glb` is missing. |
| Visual assembly, 1P interior, cumulative damage and effects | Project team, [Niva module](https://github.com/rullina/kvartal01/tree/archive/godot/scripts/vehicles/niva) and [driving module](https://github.com/rullina/kvartal01/tree/archive/godot/scripts/vehicles/drive) | PBR materials, `InteriorRig` animation, vertex deformation, cracks, debris, steam, smoke and sparks. |
| Engine, wheels, impacts and mechanisms | [Recordings, authors and licenses](sound.md#cars) | Field recording excerpts in `audio/cars/`. Selection uses telemetry and contact impulses. |

Reviewed listings for [Niva 1600, marcteuber](https://sketchfab.com/3d-models/lada-niva-1600-2121-f6f344ba44464afcaecd6e73ac59f50b) (CC BY, earlier version), [2121 tuning, Uragan27](https://sketchfab.com/3d-models/lada-niva-2121-tuning-75389b8a92be4c26a8f5ddd466180c98) (CC BY, tuned), [bendich scan](https://sketchfab.com/3d-models/niva-vaz-2121-4ac105ff8b0d46db81297fbf31bc2fab) (CC BY-NC-SA, part separation unverified), [racing loops](https://opengameart.org/content/racing-car-engine-sound-loops) and [engine start](https://opengameart.org/content/car-engine-start-up-02) (CC0). None imported.
