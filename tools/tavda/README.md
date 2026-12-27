# Tavda · offline release tools

Work in the game repository. Keep Map read-only. Use a local Git clone with all required objects. Python 3.12 with NumPy builds the data. Verification uses the standard library and Git. Nothing here downloads data, opens Unity, runs a game or changes a Map checkout.

| Reviewed input | Value |
| --- | --- |
| Kvartal 01 base | `1b298e6a95f1ab893800a23f08ecf8329a29c399` |
| Map main pin | `308c627be6149702612258d82ec5e3fb83acad2b` |
| Unity and URP | 6000.3.30f1 · 17.3.0 |
| Canonical index SHA-256 | `dd15d57d1f8ddc0027a349c22b0fbb27bbbf8e02d8aed3763bd6497b584d30af` |
| Coverage | 24 connected 300 m cells · 227 site IDs · 18 detailed Kirova lots |
| Layout | Unity metres · X east · Y up · Z south · H = 44 + Y |

`release.json` is the readable manifest. Its canonical UTF-8 serialization becomes `index.json`. Hash the compact version with its trailing LF. The exporter reads 131 Git objects at the exact commit and compares the entire result with the manifest. Each object has a source path, Git object ID, byte count and SHA-256. Native winding and module origins remain intact. Never translate a cell origin a second time.

## Verify and stage locally

Run from the game repository root. Replace the paths with a private source clone and a **new** destination. Keep previous folders for rollback. Use the same procedure with a second empty destination to repeat the export.

```powershell
$source = 'D:/private/Map'
$release = 'D:/private/Win64/Tavda'
python -B tools/tavda/test_verify_release.py -v
python -B tools/tavda/pack.py $source
python -B tools/tavda/pack.py $source --output $release
python -B tools/tavda/verify_release.py check tools/tavda/release.json $release --source $source
```

Expect 80 payload files and one canonical index. An incomplete export has no valid index. The verifier rejects unexpected files, corrupt bytes, links, missing sources and inconsistent IDs. Never install a failed export. Keep the folder beside its matching Win64 executable or at the Unity project root for local tests. Never put the generated files in Assets, StreamingAssets, version control or CI artifacts.

## Review a different commit

Use the proposed full 40-character Map commit, after confirming it on upstream main. Verify that all blobs exist locally. A proposal cannot install a playable package. This example uses a fresh review file outside the repository.

```powershell
python -B tools/tavda/pack.py $source --candidate $commit --proposal D:/private/proposal.json
python -B tools/tavda/verify_release.py diff tools/tavda/release.json D:/private/proposal.json --source $source
```

Review every changed source, terrain boundary, module origin, site ID, date, license, anchor and collision rule. New fields or new formats require explicit adapter review. Keep current and previous versions separate. After review, update the exporter pin, readable manifest, verifier anchor, tests and game reader digest together. Repeat both exports, run the full route and verify the candidate in a separate game folder. Never select a version by reading a branch at runtime.

## Roll back

Launch the original game with no district switch, or open the previous verified game with its matching Tavda directory. Preserve both copies. The following read-only command checks a **distinct** earlier release and reports the reverse diff. If the current folder is damaged, use `check` on the earlier pair alone.

```powershell
python -B tools/tavda/verify_release.py rollback $oldLock $oldRoot $newLock $newRoot --source $source
```

## Interpretation and rights

The school exterior uses the dated reference in the manifest. Kirova has mixed dates. Labels that contain question marks remain uncertain. The Q05 study flag is preserved. The export does not include detached school-floor studies, historical swaps, survey cameras, debug bootstraps or Map project settings. IDs identify source sites. They imply no approved entrance, interior or gameplay transition.

Private use only. Map data © OpenStreetMap contributors, ODbL 1.0. See [OpenStreetMap copyright](https://www.openstreetmap.org/copyright). Keep `TERRAIN_ATTRIBUTION.md` beside the data. Ground materials use five reviewed Poly Haven CC0 diffuse textures. The 30 Kirova base textures are original procedural materials. Source records are in `docs/District16/materials.json`, `docs/District18/TERRAIN_ATTRIBUTION.md`, `docs/Q02/row-inputs.json` and `docs/Q02/T06_SOURCE_CHECK.md` at the Map pin. No redistribution of source caches, licensed game assets or private bundles.
