# Realistic Blood VFX 4.0 · Hivemind

[Asset Store 334130](https://assetstore.unity.com/packages/slug/334130) · [Owner-supplied package](https://github.com/rullina/assets/releases/tag/hivemind-realistic-blood-vfx-334130) · asset bank 0292.
SHA-256 `59669967ad8a02e937fccb3fdb29ff7b70bd26924672aed66f8ce56363d33a7b`.
Licensed project use only. Keep source and generated vendor files outside Git.

Run `python3 -B tools/demo-compare/stage_hivemind.py path/to/Realistic.Blood.VFX.v4.0.unitypackage` with Python 3.11+ on a clean checkout before opening Unity 6000.3.30f1. The Win64 arena workflow stages the same files.

The arena adapts two URP PS_SplatterDirectional prefabs, CellSpot, four splatter masks from the BulletHit graphs and the SmokeBurst 8×8 sheet. It replaces the demo material with a URP pass, blends mist frames, omits collision decals and looping, and controls emission, motion and lifetime per hit. No HDRP settings, demo scripts or VFX Graph dependency. The room still draws its own skin wounds.
