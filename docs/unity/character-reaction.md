# Mannequin reactions and marks on skin and floor

[rullina/kvartal01 #122](https://github.com/rullina/kvartal01/issues/122) · [Selection #125](https://github.com/rullina/kvartal01/issues/125) · [I-12, I-13, I-14](https://github.com/rullina/kvartal01/blob/f955f47/docs/map/ideas.md#i-12--декали-на-персонажах)

## Nine moments in Unity Player

The mannequin turns and reacts to two pushes. A third impulse removes support. As the mannequin falls and gets up, the mark at the torso crease follows the skin. The ticks around the circle show that the floor marks stay in place.

| Standing · 0.50 s | First push · 1.34 s | Turn · 2.14 s |
|---|---|---|
| ![Initial stance](evidence/reaction-0581e7d/00-idle-1.png) | ![First marks on the torso and floor](evidence/reaction-0581e7d/01-impact-1.png) | ![Pigment stays on the crease during the turn](evidence/reaction-0581e7d/02-turn-2.png) |
| **Second push · 2.98 s** | **Fall · 4.70 s** | **On the floor · 5.82 s** |
| ![Second push from the other side](evidence/reaction-0581e7d/03-repeat-1.png) | ![Three marks during the fall](evidence/reaction-0581e7d/04-fall-2.png) | ![Overhead view after the fall](evidence/reaction-0581e7d/05-ground-3.png) |
| **Getting up · 6.50 s** | **Standing · 7.74 s** | **After reset** |
| ![Rising through a crouch](evidence/reaction-0581e7d/06-rise-2.png) | ![Mannequin standing clear of the floor marks](evidence/reaction-0581e7d/07-standing-1.png) | ![Clean torso and floor, original pose](evidence/reaction-0581e7d/08-reset-1.png) |

The [Win64 run](https://github.com/rullina/kvartal01/actions/runs/50215743008/job/154875219175) at [0581e7d](evidence/reaction-0581e7d/source.txt) used the same source tree as [cca5977](https://github.com/rullina/kvartal01/commit/cca5977b2272f4ac32156789cb37b0f26f586987). It ran on Unity 6000.3.30f1, Windows Server 2022, PhysX and Direct3D 11 WARP. This machine captured 1024 × 720 despite a request for 1280 × 720. The [artifact with 194 JPGs, 27 PNGs and Player.log](https://github.com/rullina/kvartal01/actions/runs/50215743008/artifacts/17191242301) had a 14-day retention period. The PNGs here are unprocessed originals.

- The first pair of marks remained visible in [all 21 sampled frames](evidence/reaction-0581e7d/samples.csv) from impact until reset. The count was zero before the first impact and after reset. The test used three predefined torso points and excluded arbitrary clothing contacts.
- The first torso point moved 1.641 m from its starting position. The [maximum difference](evidence/reaction-0581e7d/result.txt) between the BakeMesh vertex and the two-bone calculation was 0.0001 mm. The first floor mark drifted 0.0000 mm at the reported precision. Head joint height fell from 1.499 m to 0.114 m and returned to 1.499 m.
- Play the JPG sequence at 25 fps to judge smoothness. Audio and GPU performance were untested.

## Run the demo

Open `unity/Kvartal01` in Unity 6000.3.30f1. Select **Kvartal → Подготовить проект (URP, настройки игрока)** to prepare URP and player settings. Open `Assets/Kvartal/CharacterReactionDemo/CharacterReactionDemo.unity` and press Play. The scene creates the mannequin and lights at startup. To use the Player, choose **Kvartal → Build labs (Win64)** and run this command in `Build/Labs/Win64`.

```powershell
.\Kvartal01.exe -kvReactionDemo
```

A normal launch opens Boot. In the demo, watch the torso bend and the first orange mark relative to the floor markings. Two pushes from different directions precede a fall and recovery. A weak push leaves support in place. A strong push engages all 14 bodies. Another hit can land during recovery.

| Input | Action |
|---|---|
| 1, 2, 3 | Switch to front, right or upper-left view at any stage. |
| Space / F | Trigger a manual push / fall and pause the automatic sequence. |
| R | Clear pigment, restore the stance and stay in manual mode. |
| Enter | Reset and replay the automatic sequence. |

## Reproduce the check

```powershell
.\Kvartal01.exe -force-d3d11 -force-driver-type-warp -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -kvReactionCheck -kvReactionOut capture -logFile Player.log
```

On Windows omit `-force-driver-type-warp` for hardware rendering. Graphics output is required. [Manual CI](ci.md#manual-labs) with `labs=reaction` runs this Player check under Wine with software rendering. The job summary includes the build SHA, result and number of frames checked. The automated run disables manual input and exits with a nonzero code on failure.

- `motion/*.jpg` contains front views at 1/25 s intervals of game time. This sequence does not measure performance.
- `00-idle-1.png` … `08-reset-3.png` cover nine moments from three cameras each. Physics time pauses while the view changes.
- `samples.csv` records phase, head joint height, distance from the BakeMesh vertex to the two-bone prediction, drift of the first floor mark and color near the projected points. Occlusion from a given angle may hide the color in one frame.
- `result.txt` and `Player.log` hold the summary and log. Automated thresholds are 2 mm for skin and 1 mm for the floor. Mask 7 means all three views detected pigment over the sequence. After clearing, the check examines three UV areas, the mark count and whether the previous object is disabled.

## Baseline at 306f887

- [actor.gd:473–483](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/actors/actor.gd#L473-L483) applies impulse at the hit point and sends a share to the pelvis. [Recovery at lines 547–558](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/actors/actor.gd#L547-L558) and [pose_fx.gd:129–144](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/actors/pose_fx.gd#L129-L144) allow 1.15 s to blend with a snapshot of the physics pose.
- [gore.gd:71–98](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/actors/gore.gd#L71-L98) attaches a wound to a bone and grows a separate stain in world space. [splatter.gd:68–101](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/arrival/splatter.gd#L68-L101) uses a ray to find the surface. A rigid attachment can separate from the skin at bone boundaries.
- [Actors/Bodies](../../unity/Kvartal01/Assets/Kvartal/Actors/Bodies/) provides the 14-bone map, masses, limits, `Gore.WoundSize`, growth calculation and caps. `BodyManager.Track` and `RagdollFreezer` manage rest. Freezing is unsuitable for returning a live mannequin to standing. `NavMeshActor.SetPosture` changes navigation state. `Crowd/Logic` selects clips and computes poses. These adapters lacked a PhysX handoff and mark rendering.
- Linux checks with .NET 8.0.428 included `dotnet run -c Release --project unity/Kvartal01/Tests~/Bodies` (0 failures, fake bodies) and `dotnet test unity/Stubs~/AdapterCheck` (41/41, UnityEngine stubs, including navigation). Neither measured visual results.

## Test rig choice

The test required a neutral adult-sized figure in meters, one rig, torso deformation and a mark visible up close. It targeted Unity 6000.3.30f1, URP 17.3 and Win64. The comparison used published information on third-party packages without purchasing them or measuring them in the project.

| Option | Evidence at selection | Decision for #122 |
|---|---|---|
| [Microsoft Rocketbox](../../credits/people.md), MIT | The Godot project had a clothed FBX, textures, a .res library and a joint table. Unity Assets lacked the ported FBX and controller. | Reuse the mass and limit map. Clothing and facial details distract from a small mark. Leave retargeting for actor integration. |
| [PuppetMaster, RootMotion](https://assetstore.unity.com/packages/tools/physics/puppetmaster-48977) | The preview showed mannequins with physics colliders. The listing advertised URP for 6000.0 and 6000.4, USD 90 per seat and the Standard Unity Asset Store EULA. Support for 6000.3.30f1 and package access were unconfirmed. | Fallback for active balance and falls using existing clips. The package and its assets stayed out of Git. |
| [Active Ragdolls, Sergio Abreu](https://github.com/sergioabreu-g/active-ragdolls), Apache-2.0 | README and preview showed a simple mannequin, Unity 2020.1.9f1, two bodies, an Animator and rotations copied to joint drives. | The joint control principle is useful. This test needs neither a separate animated copy nor migration of the 2020 project. |
| [Decal Renderer Feature](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.0/manual/renderer-feature-decal-reference.html), Unity | Standard URP projection requires renderer setup. The projector volume alone cannot store deforming skin coordinates. | Suitable for surfaces. To keep the shared renderer unchanged, anchor mark geometry to the surface at the ray hit. |
| [ConfigurableJoint](https://docs.unity3d.com/6000.0/Documentation/Manual/class-ConfigurableJoint.html), Unity, with a custom mesh | Built-in angular limits, drives, impulse at a point and skinning | **Selected.** Use one rig. Animation sets local angles and PhysX takes over the current pose. Store color in torso UV space, including a region with two nonzero weights. |

Codex's technical choices for this test remain open to revision. The procedural stance and recovery from a pose snapshot do not simulate independent balance on uneven ground. Contrasting pigment tests mark stability. The test excludes fluid behavior, injuries and character art decisions. Euphoria serves as a reference for smoothness. This trial requires no additional owner decisions.
