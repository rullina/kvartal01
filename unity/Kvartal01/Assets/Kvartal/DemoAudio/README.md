# 05-E2 · Combat audio for the shared Unity scene

The [rullina/kvartal01](https://github.com/rullina/kvartal01) module targets Unity 6000.3.30f1, URP 17.3.0 and Win64 Mono. Branch 05 continues [#158](https://github.com/rullina/kvartal01/pull/158). [Report and checks in #159](https://github.com/rullina/kvartal01/pull/159) · [Audio sources](../../../../../credits/demo-audio-05.md)

## Integration for 06

Reference `Kvartal.Contracts`, `Kvartal.DemoAudio` and, after connecting 04, `Kvartal.DemoReactions` from the shared scene adapter assembly. Call `Start` on one instance after courtyard binding and before enabling weapons. Pass the live `DemoAudioRig` from the NivaPilot session object. Keep the single existing AudioListener. Do not add lab-only D1BenchAudio.

```csharp
using Kvartal.Contracts;
using Kvartal.DemoAudio;
using Kvartal.DemoReactions;

public sealed class YardAudio
{
    CombatAudio audio;

    public void Start(DemoAudioRig rig)
    {
        audio = CombatAudio.Install(rig);
        audio.BindSwat<SwatSound>(e => e.Cue.ToString(), e => e.Position);
    }

    public void Reset()
    {
        if (audio && ReferenceEquals(Services.Sfx, audio)) audio.ResetScene();
    }

    public void Stop()
    {
        if (audio) audio.Uninstall();
        audio = null;
    }
}
```

Without module 04 omit its `using` and the `BindSwat` line. In another courtyard without automatic setup obtain the rig once through `DemoAudioRig.Install(owner, DemoAudioProfile.LoadCourtyard())` and pass walking and vehicle states as below.

- `CombatAudio.Install` saves `Services.Sfx` and calls `Services.Install(audio)`. Registration requires an explicit call. Reinstalling on the same rig with the same profile preserves playing clips. `BindSwat` replaces only its own subscription. Avoid duplicate shot, hit or window sound handlers.
- On restart reset session 03 and encounter 04, then call `YardAudio.Reset()`. This also stops delayed sources. `rig.ResetPlayback()` clears audio events too. No service swap or global bus reset required.
- On scene exit call `YardAudio.Stop()`. Disabling the component applies the same protection. The service removes its handler and restores its predecessor with `Services.Install(previous)` only if it still owns registration. Re-enabling alone does not reinstall the service. Rebind SWAT after replacing the entire event bus.
- Forward UI, voice, vehicle, unsupported sounds and commands to the previous implementation. `ResetScene()` also resets it. No voice generation. Never call `Services.Reset()` or `GameEvents.Reset()` here.

## Events and levels

`p` is a world position in meters on `Kvartal.Contracts.Vec3` axes. For Unity points use `UnityAxes.ToCore(world)`. The service reverses the conversion `(x, y, -z)` exactly once. Default levels are linear before distance loss at 0 dB input unless stated. A matching AudioClip field in a profile copy overrides bank and synthesis.

| Event | Services.Sfx call | Clip and origin | Group | Level | Sender |
|---|---|---|---|---|---|
| PM | `Shot(p, "pistol")` | Pistol synthesized. Mechanism uses select cuts. Reflection synthesizes four reflections | Guns × 2, YardShots | 0.30 / 0.065 / 0.075 at 0 / 28 / 82 ms | 03, one OnShot per accepted shot, p at camera |
| Reload | `Play("metal", -18f)` | Reload combines select and shift with magazine latch | Guns | 0.45 × 0.126 ≈ 0.057 | 03, ReloadStarted |
| Separate phases | `Play("pm_mag_out")`, `Play("pm_mag_in")`, `Play("pm_slide")` | MagOut, MagIn, Slide from select and shift | Guns | 0.09 each | Test calls only, awaiting 03 markers |
| Casing | `PlayAt("casing", p)` | Casing synthesizes contact and fading bounces | Foley | 0.07 | Test call only, awaiting 03 contact |
| Wood, fence | `Impact(p, "wood")` / `"fence"` | Wood synthesizes splinters | Impacts | 0.14 | 03, D1Impact.Show on matching tag |
| Metal, car | `Impact(p, "metal")` / `"car"` | Metal combines dent and ricochet_metal | Impacts | 0.14 | 03, D1Impact.Show |
| Stone, concrete, brick, wall, asphalt | `Impact(p, "stone")` / `"concrete"` / `"brick"` / `"wall"` / `"asphalt"` | Stone synthesizes impact and debris | Impacts | 0.14 | 03, D1Impact.Show |
| Glass | `PlayAt("glass_break", p, db)` | Glass uses glass.wav with falling shards in the same clip | Impacts | 0.26 × db gain, ≈0.164 at −4 dB | 04, DemoPane on break, p at window center |
| SWAT walk or sprint | `PlayAt("swat_step", p)` / `PlayAt("swat_sprint", p)` | Synthesized Step then Gear after 36 ms | Foley × 2 | 0.10 + 0.028 / 0.13 + 0.036 | 04, SwatCue.Step / SprintStep after distance traveled |
| SWAT reply | `Shot(p, "swat")` | Reply uses separate synthesis with reflections from 68 ms | Guns | 0.20 | 04, SwatCue.Reply after accepted shot, p at muzzle |
| Player hit | `audio.PlayerHit(lostHp, health.HitDirection, view.transform.right, health.Hp <= 0)` | Original 215 ms body impact and cloth snap | Impacts | 0.28, −10 to 0 dB by 30 HP lost | PlayerHealth.Hurt only |
| Vehicle damage | `PlayAt("vehicle_damage", p, db)` | Original 390 ms chassis knock and trim rattle | Impacts | 0.24 × dB gain | Damaging chassis contact, p at contact |

**03.** When splitting phases replace combined `Play("metal", -18f)` with three motion markers. Trigger on magazine removal, new magazine insertion and only on actual slide movement. Current combined clip lasts 1.28 s, latch click near 1.16 s. On interrupted reload stop the saved `ISoundHandle` with `Stop()`. At the casing's first actual ground contact call `Services.Sfx.PlayAt("casing", UnityAxes.ToCore(contact.point))` where `contact` is a `UnityEngine.ContactPoint`. Later bounces are already in the clip. No shot timer needed.

**04.** Keep one DemoPane call and reset the window via `ResetPane()`. `Impact(p, "glass")`, `GlassShattered` and `HitLanded` never trigger the ring. The officer already emits the three required signals. The service reads them only through subscription 06. Static pose, Alert and turning alone produce no steps. 03/04/06 still own AI response to ShotFired and hit delivery to IBulletTarget.

## Profile, Win64 and headroom

- `Resources/Kvartal/DemoAudio/Combat.asset` references Presets/DemoAudio.mixer groups. Copy the profile, assign preferably mono clips and pass it as the second Install argument. Use a new profile instance when references change. Empty fields try the bank then original synthesis. File reads and generation run during profile setup outside event handling.
- Editor uses five verified game WAVs. CourtyardNiva builds automatically include them and NOTICE in `StreamingAssets/Kvartal05E2`. For other scenes 06 can set `KV_DEMO_COMBAT_AUDIO=1` in the Win64 build environment. This enables event bank packaging only. Service installation remains explicit. `Kvartal05E` keeps six car and step WAVs separately. Missing recordings disable only dependent clips. A conflicting reserved folder or invalid NOTICE stops packaging.
- First two PM layers, reload and player hits are 2D. Player hits pan by up to 0.65 toward the source relative to the view at impact. Other sources use full 3D, no Doppler, linear attenuation beyond 1.5 m. Ranges are 16 m for casing, 28 m for steps and gear, 38 m for chassis damage, 70 m for reply, 45 m otherwise. Pitch variation leaves the game RNG untouched. Courtyard reflections use no wall geometry calculations.
- Reuse 12 AudioSources, replacing the oldest unprotected voice on overflow. Protect one player hit and one vehicle impact, retriggering after 80 and 120 ms respectively. Uninstall stops them. Removing the component frees the pool. Multiply input level by `10^(min(db,0)/20)`. Scale gains proportionally if their sum including delayed layers exceeds 0.52. While installed, apply 0.55 to the original five voices. Restore original level at uninstall. With unit clip peaks, standard 0 dB buses and master 1, estimated total gain bound is `0.83 × 0.55 + 0.52 = 0.9765`. Other sources excluded. Measure Unity output separately.

## Damage playback checks

- Take a hit from either side, turn 180° and repeat. The short thud should swap ears. A centered hit stays centered. Nonlethal directionless health drain stays silent. A lethal loss clears earlier combat cues and permits one final hit before reset.
- Compare a bump without damage to a damaging front-corner impact in each car, in cabin and chase views. Only a changed body or mechanical state triggers the chassis sound. Grinding the same contact should stay quiet. Bullets retain their surface impact.
- Pause during a burst. New combat events must not queue while paused. Resume, then restart during a hit and reload a checkpoint. Check for silent old tails, immediate first-hit feedback, unchanged master volume and a centered pistol. Repeat at zero master volume. Test on headphones and speakers.

## Verification for 07

1. From the root run `dotnet run -c Release --project unity/Kvartal01/Assets/Kvartal/DemoAudio/Tests~/HostChecks/Run.csproj`. In Test Runner run `Kvartal.DemoAudio.EditMode`. For output enable stereo, remove unrelated sources and run PlayMode `CombatAudioPlayback.StereoReplyDirectionDistanceAndCombinedOutput`. It checks cursor movement, channels at ±2 m, attenuation at 52 m and then sampled AudioListener peak. A mono 440 Hz reply test tone isolates distance effects from the shot waveform.
2. Check SHA in build.txt. Standard `KV-AUDIO 05E_WIN64_PLAYER` line must list all six names with empty fallback. `-nivaCheck` separately checks an isolated bank copy without pads.wav in the same process, then creates seven clips from five event WAVs. This check fires no shots. For two independent Windows runs use PowerShell from the root with a trusted local build path, full SHA and new log directory.

   ```powershell
   $checks = "unity/Kvartal01/Assets/Kvartal/DemoAudio/Tests~/HostChecks"
   $build = "D:\Kvartal\Win64"
   $sha = [regex]::Match((Get-Content -Raw "$build\build.txt"), 'sha=([0-9a-fA-F]{40})').Groups[1].Value
   python "$checks/verify_win64_pair.py" $build --sha $sha --output "D:\Kvartal\AudioReports\run-01"
   ```

3. After 06 integration double-click Win64 normally without arguments. In Player.log check `KV-PLAYABLE START mode=normal`, expected SHA, six loaded WAVs and `KV-AUDIO 05E2 bank=[…]` at install. Keep full logs with local paths private. First pass on headphones, second on speakers after reset. Each time walk the courtyard, enter Niva, compare cabin and exterior, brake, exit, stop and walk. Compare single and rapid shots, dry attack against flash frame, courtyard reflection, reload against magazine movement, three materials and one window break with falling shards. Verify reply originates at the officer's weapon and steps follow movement and fade with distance. Casing and separate phases need 03 calls.
4. Reset during a reflection on each pass. Verify no lingering audio, one AudioListener, same 5 + 12 sources and restored window can break again. On working output record Audio Profiler Master peaks with overlapping car, shot and glass. Record sync and clarity judgments separately.

---

## 05-E · Courtyard, walking and car audio

[Repository rullina/kvartal01](https://github.com/rullina/kvartal01). Unity 6000.3.30f1. Scene-scoped module. Leaves controls unchanged. Neutral DemoAudioRig alone leaves static services and existing Kvartal.Sound untouched. Standard scene loads shared profile from Resources.

## Start in CourtyardNiva

Standard `CourtyardNiva` binds audio on scene load. Press Play in the prepared courtyard with Niva or launch a normal build. No second listener, Inspector component or manual calls required. Checks use scene name and NivaPilot courtyard flag. Other scenes remain unaffected. Expect one ambience, footsteps and three car sources. Brake reads chassis state (pedal adjusted for current gear or handbrake) without keyboard access. Preview profile at `Resources/Kvartal/DemoAudio/CourtyardPreview.asset`. To hear recordings use the separate local profile below.

Standard courtyard walking and driving collision uses asphalt. Visible greenery is outside the walkable surface. For a different real floor collider assign `CourtyardAudioSurface` to its object with Grass or Gravel. Untagged surfaces sound hard. Visual color never establishes contact.

## Listen to repository recordings in Unity Editor

Outside Play Mode open **Kvartal → Audio 05-E → Link local WAV files**. This checks and assigns six existing recordings for engine, asphalt and gravel tires, braking and grass and gravel steps. Open CourtyardNiva and press Play. No downloads. Missing or corrupt WAVs are reported by filename without changing the default profile.

The resulting `Assets/Kvartal05ELocal/CourtyardLocal.asset` works only in Unity Editor. Git excludes the folder and .meta. Standard Win64 builds ignore the Editor profile. Local ambience and hard steps default to procedural audio. Unverified recordings stay excluded. Reimport preserves edits and existing recordings. If any of six recordings disappears, the command lists empty slots. “Restore” fills only these after source validation. Differing local files remain untouched. Restore original sound by moving the entire `Assets/Kvartal05ELocal` folder **outside Assets** and restarting the scene. [Source credits/demo-audio-05.md](../../../../../credits/demo-audio-05.md).

## Standard Win64 profile

For StandaloneWindows64 Unity includes up to six approved project WAVs with verified hashes and NOTICE in courtyard package Kvartal05E. Player ignores private `Assets/Kvartal05ELocal` and loads these slots only from local `StreamingAssets/Kvartal05E`, using synthesis for unavailable slots. Ambience and asphalt steps remain procedural. [Win64 handoff](../../../../../docs/unity/reports/05-e-audio/win64-profile.md) includes report, events and checks.

## Use outside CourtyardNiva

1. Reference `Kvartal.DemoAudio` in your adapter assembly. In Inspector assign **Resources/Kvartal/DemoAudio/CourtyardPreview.asset** to the `DemoAudioProfile` field (duplicate for customization). Reuse the one existing scene AudioListener.
2. During setup call `rig = DemoAudioRig.Install(gameObject, profile)` on one persistent scene object or use one DemoAudioRig component with that profile without Install. Never duplicate it on car and camera. First start preallocates five AudioSources and missing original preview clips. Normal walking/driving loop loads nothing.
3. Only in another neutral scene, pass these once per frame after movement and seat state update.

```csharp
// Parameter names represent your scene data, not new components.
rig.SampleWalker(soleWorldPosition, grounded, localOccupantSeated, footing);
rig.SampleVehicle(axleWorldPosition, hasDriver, signedSpeedMetresPerSecond,
    currentGear, actualBrakeCommand01, groundedWheelCount > 0,
    localListenerInCabin, roadBed);
```

**Walking.** Pass sole position in world meters. Use horizontal distance traveled, independent of keyboard input. Use `Footing.Hard` for stone/asphalt and unknown floors, `Grass` for grass, `Gravel` for gravel. Use known floor contact surface. Airborne or seated states silence even step tails. Call ResetPlayback after teleport or character change. A gap over 3 m per sample resets steps automatically. If #140 steps already play, keep **one** owner. Skip SampleWalker or disable previous footsteps for this character only.

**Vehicle.** Keep `hasDriver` identical for cabin driver and external camera. Vary `localListenerInCabin`. Send new state immediately after seat or view changes. Speed must be m/s (divide km/h by 3.6), gear numeric, brake from applied command independent of deceleration. Only engine runs at zero speed. After driver exit send `hasDriver = false`. Engine and tires stop, brake fades briefly at the last car position. Continue sampling until fade ends or call ResetPlayback if adapter stops immediately. `RoadBed.Loose` distinguishes gravel from asphalt. Cabin tires sound quieter and less spatial. Outside, all three sources sit at the car. Courtyard remains 2D and quieter in cabin.

## Clip replacement and levels

Profile ships without borrowed recordings. Empty slots play procedural wind, three short steps, engine, two rolling variants and brake. These are distinct test sounds pending final mix. Assign your AudioClip to replace any slot. `Preview When Missing = false` silences empty slots. Repository originals include `audio/cars/idle.wav`, `asphalt.wav`, `gravel.wav`, `pads.wav` in the same folder and `audio/sfx/step_grass0.wav`, `step_gravel0.wav` in the same folder. These paths sit outside Unity Assets. Verify rights before importing selected recordings into your local Assets folder and assigning them to a profile copy. [Credits and permissions](../../../../../credits/sound.md). Keep fallback for unverified ambience and footwear recordings. Prefer mono for spatial sources.

**Mixer** Master → Ambience / Footsteps / Vehicle. Preset references groups directly. Three fields accept your mixer. One ambience, one monophonic step, one engine, one tire source and one brake. Master/category trims range 0…1. Initial linear voice limits total 0.14 + 0.20 + 0.22 + 0.16 + 0.11 = 0.83. Explicit 05-E2 integration applies 0.55 as above. Bound covers only this module with source peaks ≤ 1, buses at 0 dB and no effect gain. Unity master remains unmeasured. Check left/right and distance outside, tires and quiet courtyard in cabin. Listen for surface transitions because replacement clips switch without crossfade. Brake recording plays once per braking interval with smooth attack and fade on release or before clip end. Sustained braking never retriggers. Standard scene requires rear wheel contact for handbrake sound.

## Checks

- From repository root run `dotnet run --project "unity/Kvartal01/Assets/Kvartal/DemoAudio/Tests~/HostChecks/Run.csproj"` with .NET 8. Uses Unity's source files. Motion, gain cap and PCM math tests cannot verify Unity operation.
- In Test Runner run EditMode `Kvartal.DemoAudio.EditMode` (profile import and groups) and PlayMode `Kvartal.DemoAudio.PlayMode` (five sources, real clips, coordinates, reinstall, reset and fading nonrepeating brake). PlayMode cursor check requires active audio output. Avoid -noaudio / -disable-audio.
- In the working scene check standing, stepping, jumping, entering, idle, short and long braking in motion, cabin/exterior views, exit and two consecutive resets. For two surfaces add a separate tagged collider since the standard walkable courtyard is asphalt. Keep exactly one ambience and original AudioListener. Listen for transitions and balance. Check peaks in Unity Audio Profiler. Owner confirms Windows result and mix.
- Automatic binding. `Kvartal.Vehicles.NivaPilot.AudioEditMode` tests a temporary neutral scene on normal Play Mode entry without real audio output. `Kvartal.Vehicles.NivaPilot.AudioPlayMode` checks scene limits, rebinding, double reset and unload. Prepared scene check runs if `Generated/CourtyardNiva.unity` already exists.
