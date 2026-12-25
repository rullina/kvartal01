# Kvartal 01 FPS lab handoff

**Task `work-fps-viewmodels`. Previous worker Босс. Recommended model Sol · High.** Read the [project rules](https://github.com/rullina/kvartal01/blob/main/AGENTS.md) and [Atlas claim](https://github.com/rullina/kvartal01/issues/203#issuecomment-8020916483). The owner names the new chat. After receiving the name and checking the journal, continue under the same task code.

## Goal

Build a standalone lab in Unity 6000.3.30f1 with URP 17.3.0. Use one game camera to switch between the M1911, AKX200 carbine and Dubinin knife. Keep the same KINEMATION tactical gloves and sleeves visible throughout. Check weight transfer, finger placement, knife fit, tactical and empty reloads and how clearly shots read. Start in isolation. Leave DemoCompare branches, the shared courtyard, existing game scenes, story and gameplay rules unchanged.

## Base and assets

- `rullina/kvartal01` project `unity/Kvartal01`. Starting base `a65be1a675968c2a2b13f3ab7048a8246cea85e2`, branch `unity/fps-viewmodel-lab`.
- The owner uploaded both files to [FPS Animation Pro 1.3.0 and Unity knife](https://github.com/rullina/assets/releases/tag/fps-animation-pro-1.3.0). Download with `gh release download fps-animation-pro-1.3.0 --repo rullina/assets --pattern FPS.Animation.Pro.1.3.0.zip --pattern knife_fps_animations.unitypackage`. Use only the nested `.unitypackage` from the FPS ZIP. Ignore external shortcuts and the wrapper ReadMe.
- SHA-256 values are `cf8623807189c65e56e32b45bf4a62b2c51430c46003efabf691c74dd135ecb1` for the FPS ZIP, `cfa883ae27256e502c7f7fc609092e036464dd5d44d0c66c27ea475a9df85c66` for the nested Unity package and `0713fdcd0cbcaeef4f39485ac57915b032b3c112c6e566b23c259699590ddd22` for the knife package. Keep sources and derived 3D files local and out of Git. Cite [KINEMATION](https://assetstore.unity.com/packages/package/308611) and [Artyom Dubinin](https://www.fab.com/listings/ccff0d84-8219-4daf-9859-348b393b3d83). The knife author requests replacing the demo sounds with licensed audio.

## Verified at handoff

- Checked release SHA-256 values and ZIP CRC. Both Unity packages were readable. Use `gzip.open` and `tarfile` streaming mode `r|` for the older Pro package. Inventory the first line of `pathname` and ignore the second metadata line `00`.
- Confirmed Pro assets include `Assets/KINEMATION/FPSAnimationPack/Character/SK_Arms_Mono.fbx`, `Animations/M1911/Weapon/M1911.FBX`, `Animations/AK/Weapon/AK-200.FBX`, arm clips `A_FP_M1911_Idle`, `A_FP_AKX_Idle`, `Reload_Tac`, `Reload_Empty` and separate weapon animations. AK includes four original shot WAVs. The M1911 folder contains reload sounds. Follow the author's prefab references for the shot. The FPSPlayer prefab camera uses `(0.012, 1.654, 0.06)` and FOV 80.
- The knife uses `Art/Character/Animations/AS_Hands_{idle,draw,inspect}.fbx`, `Art/Weapon/Mesh/SKM_Knife.fbx` and its animations. Blender import showed a `weapon_r` socket. The 67- and 63-bone skeletons share 48 names but differ in finger hierarchy. The first retargeting pass records rest-pose orientation differences and takes position and rotation from the animated knife skeleton. Blender 4.3.2 exported a draft inspection FBX on Pro gloves. Grip and inspection accuracy still require Unity verification.
- The sole draft component `Assets/Kvartal/FpsViewmodelLab/FpsViewmodelLab.cs` targets item switching, clip sampling, knife hand alignment and local audio. At handoff the scene builder, model bindings and materials were incomplete. No scene used the component. Unity compilation, PR and build were pending.
- Cloud lacked the Unity editor. Verify natively in Unity 6000.3.30f1 on an authorized machine or trusted GameCI. The vendor's knife scene requires Cinemachine, absent from the game manifest. Prefer selective visual imports and a custom adapter to adding vendor dependencies to the main project.

## Next steps

1. Confirm the current branch and base. Create a separate single-camera comparison scene. Connect models and clips to the draft component or replace it with a verified solution in the same scope. First display the M1911 and AKX200 on the stock Pro rig. Then add the knife. Check socket, finger and fold placement at the start, middle and end of inspection. Confirm the correct pose on startup, after switching and at clip end.
2. Check imports in EditMode. Run `1 → 2 → 3 → 1` in Play Mode on one camera. Save three frames and results for tactical and empty reloads. Check sound, recoil and tracers through separate game events. Only test gameplay integration and Win64 after confirming the lab. Follow [FPS rules](https://github.com/rullina/kvartal01/blob/main/docs/fps-rules.md) and [Unity CI](https://github.com/rullina/kvartal01/blob/main/docs/unity/ci.md).

The portable ZIP contains this prompt, the draft C# and scripts for package inventory and Blender. They expect extracted sources in the working directory. The ZIP excludes game archives.
