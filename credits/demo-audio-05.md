# 05-E and 05-E2 game audio sources

## 05-E courtyard and car

This change adds no audio files. The owner can assign existing local clips in the profile. [credits/sound.md](https://github.com/rullina/kvartal01/blob/610c445122d4c872122ee41a1b73efd75d447bba/credits/sound.md) at base commit `610c445122d4c872122ee41a1b73efd75d447bba` lists sources, direct author links, recordings and licenses. Preserve attribution, license and processing details when packaging files. The Win64 courtyard package uses six originals from the [checksum table](../docs/unity/reports/05-e-audio/local-wav-sources.tsv) with [NOTICE](demo-audio-05-win64-NOTICE.txt). No audio files are added to GitHub.

| Profile slot | Existing bank candidate | Attribution |
| --- | --- | --- |
| Engine | `audio/cars/idle.wav`, `low.wav`, `pull.wav` | YleArkisto, CC BY 4.0. Loops processed for the project from another Lada, distinct from this Niva. |
| Tires on asphalt | `audio/cars/asphalt.wav` | Soundholder, CC BY 3.0. Processed excerpt. |
| Tires on gravel | `audio/cars/gravel.wav` | UnplugTheFridge, CC0. Processed excerpt. |
| Braking | `audio/cars/pads.wav` | WavJunction.com, CC0. Processed excerpt. |
| Grass and gravel footsteps | `audio/sfx/step_grass0..3.wav`, `step_gravel0..3.wav` | CC0 1.0. Synthesized for this project. |
| Built-in previews | [`PreviewSignal.cs`](../unity/Kvartal01/Assets/Kvartal/DemoAudio/PreviewSignal.cs), module 05-E commit | Original synthesis for this module without recordings or external samples. No claim of field recording. |
| Courtyard ambience and hard-surface footstep | Owner clip with verified rights or original material | Distribution rights for `wind.mp3` and `boot0/1.mp3` remain unverified. Neither was ported. |

## 05-E2 shared scene events

The bank uses five existing mono WAVs from [rullina/kvartal01 at b8cd5e1](https://github.com/rullina/kvartal01/tree/b8cd5e1da83a1aca14348664728901a719c368ea/audio), all [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). Sources and authors were checked against [credits/sound.md at that revision](https://github.com/rullina/kvartal01/blob/b8cd5e1da83a1aca14348664728901a719c368ea/credits/sound.md). The builder checks originals against [SHA-256](../unity/Kvartal01/Assets/Kvartal/DemoAudio/CombatRecordingBank.cs) and packages them separately in `Kvartal05E2` with [NOTICE](demo-audio-05e2-NOTICE.txt). The six original courtyard WAVs remain in `Kvartal05E`. No new recordings entered Git.

| Files and source | Unity use |
| --- | --- |
| `audio/cars/glass.wav` · [tonu.muzic, headlight glass in a garage, #877216](https://freesound.org/people/tonu.muzic/sounds/877216/) | Window proxy. Trimmed silence before the first ring. Falling shards at 0.5–1.2 s remain in the clip. |
| `audio/cars/shift.wav`, `select.wav` · [Mihacappy, IZH-412 gearbox, #880991](https://freesound.org/people/Mihacappy/sounds/880991/) | Mechanical clicks stand in for PM recordings. Separate cuts cover firing, magazine removal, insertion and slide. The combined reload includes both magazine phases. A separate slide sound requires an animation event. |
| `audio/cars/dent.wav` · [LPA134, Hood Impact, #329516](https://freesound.org/people/LPA134/sounds/329516/) and `audio/sound/ricochet_metal.wav` · original Kvartal 01 synthesis | Metal hit proxy. A short hood impact and decaying resonances share one voice. |

The source bank already trimmed, converted to mono, filtered and leveled the car recordings. At runtime, in-memory processing selects excerpts, changes speed and filtering, smooths edges and mixes layers to 44.1 kHz mono with a 0.88 peak. Glass keeps its original pitch. Initial PCM assessment found a peak at 44 ms and separate shard transients in `glass.wav`. Synthetic `step_glass0.wav` lasts only 340 ms. `dent.wav` has more energy above 900 Hz than the duller `tap.wav`. `shift.wav` and `select.wav` contain several distinct short contacts.

PM, reflections, casing, wood, stone, return fire, SWAT footsteps and gear use original 05-E2 synthesis from [CombatSignal.cs](../unity/Kvartal01/Assets/Kvartal/DemoAudio/CombatSignal.cs) under project terms. It also covers unavailable bank slots. Synthesis uses no external samples or voices. None of the five WAVs are authentic PM or gear recordings.

Checked the audio catalog in [rullina/assets at f675dfe](https://github.com/rullina/assets/tree/f675dfe28243fdeaeda5e289b926852eaffe0480/credits) and [glass destruction references](https://github.com/rullina/assets/blob/f675dfe28243fdeaeda5e289b926852eaffe0480/credits/asset-wishlist.md). That revision contains no audio files. Delivery excludes third-party game banks, BOOM Destruction and the personal Sonniss pack. The builder skips the original game's `report.mp3`, `metal.mp3`, `glass.mp3` and `boot0/1.mp3` because credits lack sufficient attribution and terms.
