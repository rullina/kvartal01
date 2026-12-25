# Standing duel · I-13

[Task #219](https://github.com/rullina/kvartal01/issues/219) · [Scene](../../unity/Kvartal01/Assets/Kvartal/StandingDuel/StandingDuel.unity) · [Code and checks](../../unity/Kvartal01/Assets/Kvartal/StandingDuel) · [Model and sound](../../credits/standing-duel.md)

## First exchange on PC

Open `unity/Kvartal01` in Unity 6000.3.30f1, open `Assets/Kvartal/StandingDuel/StandingDuel.unity` and press Play. For Win64, [build the courtyard from source](courtyard-niva-demo.md#сборка-и-проверка) in a full clone of rullina/kvartal01 containing these changes. Run this in PowerShell from the game root.

```powershell
.\unity\Kvartal01\Build\Win64\Kvartal01.exe -kvDuel
```

You wear blue gloves. Let the opponent approach and hold F to guard your head. When the red glove bounces off, release F and counter with the left mouse button. If the opponent lifts a knee, try C or step back. Missed punches retract more slowly during a combination. You can cancel during the windup.

| Control | Action |
|---|---|
| WASD, mouse | Move with inertia, aim straight punches freely in direction and height |
| Left / right mouse button | Lead / rear straight punch |
| E | Rear kick to the body. Requires support on the lead foot |
| F / C | Hold for high / low guard. Raising and lowering take time |
| Q | Cancel before the limb starts moving forward |
| Space | Step in the WASD direction or backward without directional input |
| R | Full reset, including after a stoppage or fall |
| T / left Shift | Replay the last input from the start / play at quarter speed during replay |
| V | Switch between first person and a fixed side camera |
| F3 / F4 | Show contact color and zone / explain the opponent’s decision |
| F9 | Save CSV to `Application.persistentDataPath`. On Windows the path starts with `%USERPROFILE%\AppData\LocalLow` |
| Esc / Enter | Pause to adjust field of view, sensitivity and camera response / resume |
| Backspace while paused | Return to a freshly loaded courtyard in Win64. In the editor, exit Play mode |

Without arguments the game starts in CourtyardNiva. The lab loads in Single mode without PlayerAdapter or the weapon PlayerInputSource. It uses Input System. With both Unity handlers enabled it also reads built-in clicks. In this configuration under Wine, Input System received mouse rotation while only the built-in handler received clicks. Each step takes one strike command. The view uses the zero-zoom PlayerView formula, 94° horizontally. Exiting unloads lab input and restores normal scene controls. Vehicle and player positions in the courtyard do not persist between runs.

## How contact works

The model steps every 10 ms using Unity axes and meters. Both fighters receive commands before contact resolution. D2 bones supply the link lengths for each two-link arm and leg. Torso position and shoulder rotation move the chain origin. Reach is limited. The support foot stays in world space. A step moves one support point. At wide separation, the pelvis lowers to keep the legs within reach. Fighters never snap toward each other. Stance centers stay at least 0.58 m apart.

During the active interval, the solver finds the first intersection between a moving fist or ankle sphere and the opponent’s chains of moving spheres. It checks relative speed, incidence angle, first zone and support. Moving forearms and gloves can intercept a strike. A loose guard lets part of the impact through. A flag consumes the strike at first contact. The solver computes both candidates before applying consequences. An early strong hit interrupts a later strike. Simultaneous contacts both count. Loss of support or depleted health stops the round. No hit counter triggers a fall.

Shapes contact only geometry owned by another fighter, even on the same layer. Layers 30 and 31 separate full and local meshes for the cameras. Scenery colliders are disabled. The global PhysX matrix stays unchanged. The ankle represents the leg, with no separate toe or boot-tip test. Body zones approximate the figure, leaving outer uniform pockets beyond the zones. Falls are procedural. The lab excludes active ragdolls, recovery, grabs, clinches and ground fighting. A circular boundary limits movement in the ring. There is one adult opponent type. I-27 remains open.

## What the opponent sees

A separate Sight object stores distance, direction and visible shoulder, torso, hand and foot motion. Decisions use a delayed observation and the opponent’s own pose. The NPC cannot read current player input, attack phase or future contacts. Prediction can raise a high guard before windup. A reaction may choose the wrong level or step back. Counters follow visible limb retraction. The NPC senses its own loss of support and hits received immediately.

Set Rules on the DuelScene component before the round starts.

| Parameter and default | Effect of increasing it |
|---|---|
| Perception 0.135 s | NPC notices movement changes later. History holds up to 1 s |
| RaiseTime 0.155 s | Both fighters raise and lower their guard more slowly |
| Mistake 0.22 | Reactive blocks more often choose the opposite level |
| FatigueCost 0.17 | Combinations reduce accuracy, support and retraction speed more |
| Rest 0.24 per second | Stamina recovers faster during pauses |
| Recovery 1 | Limb takes longer to retract. Misses add a 1.32 multiplier |
| Power 1 | Same contact causes more damage, recoil and support loss |
| Stability 1 | Less balance loss, unchanged health rule |
| Acceleration 13 m/s², StepSpeed 2.55 m/s | Faster direction changes and longer evasive steps |

## Why this approach

In Exchange the standard D2 rifle pose attaches the weapon to the hand. Kinematic segments before a fall and the [#218 lab](https://github.com/rullina/kvartal01/issues/218) combination threshold cannot establish which fist broke through a guard. In the [#218 run](https://github.com/rullina/kvartal01/actions/runs/50574488961), D2 lacked a Humanoid Avatar. Impulses of 8, 28 and 72 N·s logged ignored_kinematic. This lab reuses the skeleton, materials, segment lengths and two-link solver approach. Contact stops extension at the meeting point, so the glove in first person can be compared with the side view of the same body. A fixed-endpoint clip would require the same correction on an early block.

In both directions the Exchange control uses identical commands, stance and bone lengths but allows the arm to finish its motion without collision response. In .NET 8 trajectories matched through 0.49 s. After contact at 0.491 s the guard yielded 8.7 cm relative to the chest. At 0.56 s the fist had advanced 16.0 cm along the attack from the initial stance with blocking and 53.5 cm in the control. This comparison covers two D2 calculation modes and excludes packaged animation. See compare.csv and the graph below the recording for each step.

The [rullina/assets catalog](https://github.com/rullina/assets/blob/e5f0f2208e25d0a22240a76348192c76e76f37b8/credits/unity-assets-bank-all-in-one.md) lists Universal Fighting Engine 2 (0529), PuppetMaster (0074) and Final IK (0154). The first provides a fighting-game framework. The others offer physical recovery and pose correction. The [RootMotion release](https://github.com/rullina/assets/releases/tag/final_lk_puppet) includes PuppetMaster 1.5 and Final IK 2.5 installers. The [first check](https://github.com/rullina/kvartal01/actions/runs/50598142306) downloaded and unpacked them, then compilation stopped because UnityEngine.DirectorModule was missing. After enabling the built-in Director module in a [separate run](https://github.com/rullina/kvartal01/actions/runs/50599800022), Unity 6000.3.30f1 loaded PuppetMaster and LimbIK. No external packages were measured on Exchange. Automatic setup for [Active Ragdoll Creator 3.0.0](https://assetstore.unity.com/packages/tools/physics/active-ragdoll-creator-universal-character-242757) requires Humanoid and Animation Rigging. The next comparison should test whether more natural staggering preserves the interception point and a stationary support foot.

## Reproduction

```powershell
dotnet run -c Release --project unity/Kvartal01/Assets/Kvartal/StandingDuel/Tests~ -- .\logic.csv .\compare.csv
.\unity\Kvartal01\Build\Win64\Kvartal01.exe -kvDuelProof "$PWD\duel-output"
```

.NET 8 replays 37 recordings with time updates at 24, 60 and 144 Hz. It checks identical outcomes, reversed processing order, the support foot, arm length, interruption, reset and reaction delay. EditMode separately tests the scene, guard and loss of support. Every four ticks Win64 combines two 640×360 camera views into one JPEG. It writes frame ranges to frames.csv, events to duel.csv and mixed contact audio to mix.s16le. Pre-capture timing uses one camera, 50 warmup frames and 250 samples of four model steps each.

In duel.csv, Reset stores initial distance, seed and parameters. Stances are symmetric along Z and the player faces +Z. Actor 0 is blue, 1 red. Input changes commands until the next row for that side. Its timestamp marks step start. Start marks the first windup step. Raise and Ready mark the start and end of guard raising. Contact and Effect mark the collision and target response. Control marks the return of control. Speed is relative in m/s, alignment is the cosine of the angle to the normal, and force and damage use game units. Contact records point and direction. Sort entries within a step by time_s.

Blue starts in A and red in B. Mirrored AI trials swap controller assignments too. Guard-level and distance trials script both fighters. An autonomous opponent responds in Continue, Feint, Counter and Escape. Round-A records continuous manual input through the model console in slow motion, then replays it in Win64 with an autonomous NPC. Native gaming PC behavior, mouse feel, headphone sound and GPU cost require separate checks. Recommended for PC acceptance testing — Sol · High.

## Review page

Local recordings require Python 3, FFmpeg with VP9 and Opus, and ffprobe. The first command encodes one file per trial. The second embeds both cameras, audio and CSV in one HTML file. For an extracted `standing-duel` artifact the runner already completed the first command. Specify the revision used for capture.

```powershell
py -3 tools/unity-demo/encode_duel.py .\duel-output
py -3 tools/unity-demo/standing_duel.py .\duel-output .\standing-duel.html (git rev-parse --short HEAD)
```

The page assumes these scenarios and default settings. After changing a trial or coefficients, check explanations and timecodes against the new CSV. `closing_m_s` stores speed along the normal and `speed_m_s` stores relative speed magnitude. Timeline markers jump to the first recorded frame after an event. The exact log time appears separately.
