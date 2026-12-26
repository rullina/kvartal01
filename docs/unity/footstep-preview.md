# I-20 · Unity footstep preview

This standalone [I-20 preview](https://github.com/rullina/kvartal01/blob/map/unity-ideas-first/docs/map/ideas.md#i-20--звук-машин-шагов-и-пространства) in [rullina/kvartal01](https://github.com/rullina/kvartal01) adds AudioSource playback of real footstep samples for the selected player in a neutral scene. [Atlas](https://github.com/rullina/kvartal01/blob/map/reaction-122/docs/map/kvartal01-map.html) already tracks the sound logic. The courtyard, main scene, builds and global Sfx stay unchanged.

## Run in the Editor

1. Open `unity/Kvartal01` from a full clone in Unity 6000.3.30f1. Choose [Open the footstep preview](editor-menus.md#previews-and-checks) in the Kvartal menu. Unity prompts you to save modified scenes. Cancel to leave the project and open scene unchanged.
2. Press Play. In the Game window, use W/↑ to cross green grass, gray metal and ochre gravel. S/↓ moves back, Shift runs and left Ctrl or C quiets footsteps while crouching. The camera looks down the path to isolate surface and level changes.
3. Listen through headphones at a comfortable volume. Expect distinct steps on each surface, a change at each boundary and silence while stationary. Compare walking, running and crouching on the same surface. The overlay shows the last clip and level sent to AudioSource. It cannot confirm audibility or mix approval.
4. Record the SHA and results for all three surfaces. Note sharp peaks, silence or sounds you cannot distinguish. Leave I-20 open. The scene excludes engine and brake sounds, room acoustics and separate voice volume control.

The generator uses 12 existing WAVs at `audio/sfx/step_{grass,metal,gravel}[0–3].wav`. See [provenance and license](../../credits/sound.md#player-footsteps-by-surface). It imports local copies, materials and the scene only under the ignored `Assets/Kvartal/Sound/FootstepPreview/Generated/` directory. No WAVs were added to Git. It skips the older `boot`, `land` and `rung` samples. A missing WAV stops generation before the open scene changes. No global AudioMixer is required.

## Recorded evidence

- `dotnet test unity/Kvartal.SoundDsp.Tests` passed 29/29 tests. The checks tied four variants per surface to the 12 WAVs in the clone and verified headers, distinct contents and linear walking, running and crouching levels.
- Unity adapter tests with stubs passed 41/41, including existing surface and sample selection checks.
- A separate stub run of `PlayerFootstepsTests` passed 5/5. All three surfaces route steps exclusively to local output. Disabling it restores global Sfx without duplicate playback.
- This branch had no Unity Editor or Win64 run at the time. Audible differences, balance, physical keyboard input and FPS remained unverified.
