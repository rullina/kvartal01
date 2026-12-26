# Unity asset conversion pipeline (U-02)

In rullina/kvartal01, U-02 (issue #14) prepares files in `assets/` and `audio/` that Unity cannot consume directly. Regenerate output in `tools/unity-assets/out/` by default. Never commit it. Use Python 3 with Pillow and NumPy for `channels.py` and Godot 4.6.2 for clips.

| Script | Purpose | Recorded checks |
|---|---|---|
| `report.py` | Report sizes, files over 50 MB, unsupported `.res`, `.tres` and `.gdshader*` files, non-power-of-two textures, WAVs and broken `.gltf` links. Use `--strict` in CI. | 539 files, 402.9 MB, none over 50 MB |
| `channels.py` | Deterministically convert 12 `*_albedo_rough.png` textures. URP uses `*_albedo_smooth.png` with alpha = 1 − roughness. HDRP uses `*_albedo.png` and `*_mask.png` with R metallic, G occlusion, B detail and A smoothness. | Compared channels pixel by pixel with source |
| `glb_report.py` | Check 21 glb/gltf files for KHR extensions and materials using them, skins and animations. Include glTFast support notes. | Ran |
| `rocketbox.py` | Map 55 Unity Humanoid bones to `Bip01 …`, check 21 FBX files and tabulate materials following `actor.gd`. | All 21 models passed |
| `godot/export_clips.gd` in the archive | Export `rocketbox_anims.res` and `rocketbox_combat.res` clips as per-bone JSON curves plus the model skeleton. | Headless Godot 4.6.2 exported 14 + 43 clips and an 81-bone skeleton. Two runs produced identical files (~11.5 MB JSON). All clip bones appeared in the skeleton and Humanoid map. |
| `run_all.sh`, `test_pipeline.py` | Run the pipeline in sequence, exporting clips only with `GODOT` set. Run checks without Godot and expect `[unity_assets] failures=0`. | Both ran |
| `unity-editor/*.cs` | Import FBX as Humanoid, validate avatars, create Rocketbox materials, import JSON clips and configure textures. | **Uncompiled** in the original cloud environment without Unity |

## Run

```sh
python3 tools/unity-assets/report.py            # out/report.md, report.json
python3 tools/unity-assets/channels.py          # out/textures/{urp,hdrp}/, manifest.json
python3 tools/unity-assets/glb_report.py        # out/glb.md, glb.json
python3 tools/unity-assets/rocketbox.py         # out/rocketbox.json, rocketbox.md
python3 tools/unity-assets/test_pipeline.py
```

For clip re-export, use the [archived exporter](https://github.com/rullina/kvartal01/tree/archive/godot/tools/unity-assets). Import the project first with `godot --headless --import` (7+ minutes initially). When using `run_all.sh` with `GODOT` set, point `KVARTAL_GODOT_ARCHIVE` at the archive checkout containing `project.godot`.

## Integrate after U-00

1. Copy `unity-editor/*.cs` into `Assets/Kvartal/**/Editor/` in a separate Editor assembly.
2. Place `rocketbox.json`, `textures/*`, `clips_*.json` and `skeleton.json` alongside. Paths in the table start at the repository root (`assets/characters/...`). `RocketboxMaterials.AssetRoot` maps them to a Unity folder.
3. Under **Kvartal/Assets**, choose **Check Rocketbox Avatars**, **Create Rocketbox Materials**, **Import Clips from JSON** and **Compare Rest Poses (Godot vs Unity)**. If Unity maps bones incorrectly, use **Apply Explicit Humanoid Mapping** and recheck the avatars.
4. For batchmode use `-executeMethod Kvartal.Assets.Editor.ClipImporter.BatchImport -clipsDir <directory> -outDir <directory under Assets>`.

## Decisions and open checks

- **Roughness.** Godot packs roughness into the alpha of `*_albedo_rough.png`. Unity needs `smoothness = 1 − roughness`. Godot sets metallic in material code, so default to 0. Override with `channels.py --metallic name=value`.
- **Normals.** The 373 `.import` files with `normal_map_invert_y=false` use OpenGL normals as Unity does. `TextureImportSettings.cs` only needs to set Texture Type to Normal map.
- **GLB.** pkm and fp_pistol declare deprecated `KHR_materials_pbrSpecularGlossiness` in `extensionsRequired`. Loaders without support cannot fully open these files. Prefer re-exporting as metallic-roughness. URP transmission for the UAZ (`KHR_materials_transmission`) depends on Opaque Texture. glTFast support comes from documentation and remains unverified in Unity.
- **Clips.** Export Generic curves per bone. U-30 handles Humanoid retargeting for all 21 models by baking muscle curves through `HumanPoseHandler` or importing original FBX/glTF animations from a Humanoid rig. Licensing keeps Kevin Iglesias source material outside Git. Quaternius uses CC0.
- **Axes.** Godot is right-handed and Unity left-handed. This pipeline mirrors X by default. Verify the conversion in Unity with the rest-pose check.
- **Excluded formats.** U-20, U-21 and U-23 rewrite shaders (`*.gdshader`) and navigation meshes (`*.tres`) separately.
- **Size.** No source file exceeded 50 MB. Keep `out/` untracked.
