# Automated Win64 release for the courtyard demo

In rullina/kvartal01, [Unity Courtyard · Win64 release](../../.github/workflows/courtyard-release.yml) runs on `main` after changes to the demo or its build process. It also supports manual runs from `main`. **Pull requests never publish.**

The workflow stages a separate Unity project with only the courtyard scene, approved assets, courtyard scripts, URP and Input System. It leaves the full game's assets, scenes, Resources and packages, Godot and other release channels untouched. If an asset checksum changes, stop publication until the source is verified and the list updated. The ZIP contains the [credits](../../credits/visual-demo.md) and full source commit SHA.

The workflow publishes a GitHub prerelease tagged `unity-courtyard-<SHA>` with the ZIP and SHA-256 only after verifying the source SHA and running the Player on Windows Server 2022. The Player must exit successfully and log `KV-VISUAL PASS 4/4`. This smoke test uses software D3D11 without audio. It establishes nothing about FPS, physical GPU behavior or sound. The workflow leaves `main-latest` and `unity-main-latest` unchanged.
