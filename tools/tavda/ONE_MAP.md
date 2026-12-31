# Tavda game for local Windows play

Use the original Тавда district for gameplay and temporary fixtures. The Win64 package starts in `Tavda.unity` without flags. The school exterior and the surrounding city use one streamed world, one player and one inventory. The game has no campaign objectives or checkpoint files. A missing district blocks play. This desktop build and its captures stay local under the [art terms](../../credits/local-game-art.md) and [map terms](../../credits/tavda.md).

## Build and package

1. Start from the verified Unity sources and approved art in an isolated Unity 6000.3.30f1 project. Match the script, asmdef and metadata files to the source commit. Keep all 77 approved art inputs. Record material conversions separately from the originals.
2. Run EditMode tests for Win64. Build with `-batchmode -quit -buildTarget Win64 -executeMethod Kvartal.Game.Editor.GameBuild.BuildOneMapWithLocalArt -kvRouteSource <full-source-SHA>`. Verify exit 0 and the player receipt. The generator reuses the existing player, cameras and services. It destroys the temporary course and checks the empty world root before saving the single Tavda scene. The player defines KVARTAL_GAME, KVARTAL_SCHOOL and KVARTAL_ONE_MAP. The standalone [school](SCHOOL.md) remains a comparison fixture only.
3. Use Python 3.12+ with NumPy. Run `python -X utf8 -B -m unittest discover -s tools/tavda -p "test*.py"` and `python -B tools/tavda/one_map.py <Build/Win64> <district-Win64> <stand-Win64> <fresh-target> <full-source-SHA>`. The district input contains the pinned Tavda folder and tavda.md. The stand input provides the two locked native libraries, fixture mesh and attribution files. The packer takes the four managed bridge assemblies from the current Unity build. It refuses an existing destination, mismatched scene or substituted sidecar. Keep the entire output together.
4. Check the package against the pinned Map source `308c627be6149702612258d82ec5e3fb83acad2b`. The index and 80 payloads include 24 terrain cells, 63 modules and 18 lots. Preserve the district scale, coordinates and terrain. The street plan uses that same data. A loaded cell has no guarantee of walkability at every position.
5. Start Kvartal01.exe. Require `KV-ONE READY` with matching runtime and baked commits, `scene=Tavda` and `KV-TAVDA ONLY course=0 road=0 mission=0 saves=False encounters=-1 stand=False`. Reject recoveries, fallback logs and checkpoint activity. Test missing data in a separate copy without Tavda. Batch mode must log `KV-ONE OFFLINE` and exit 2.

## Offline vehicle checks

From the repository root, use .NET 8 or later. Each check builds the production source directly.

```sh
dotnet run -c Release --project "unity/Kvartal01/Tests~/Drive"
dotnet run -c Release --project "unity/Kvartal01/Tests~/SchoolMud"
dotnet run -c Release --project "unity/Kvartal01/Tests~/Niva"
dotnet test "unity/Kvartal01/Tests~/NivaUnity"
dotnet test "unity/Stubs~/AdapterCheck"
```

The soil test covers both axles, forward and reverse travel, low range, contact loss, rut depth and sleep. Check body roll, the actual terrain, pedestrian recovery and frame times in Win64.

## Desktop verification

Give each process a fresh GUID-N folder through KVARTAL_SETTINGS_DIR and a separate `-logFile`. Keep one Unity editor or player active at a time. Verify cleanup and exit. Use a normal launch for keyboard, mouse, map, both vehicle cameras, pause, restart, stand and engine selection.

For scripted checks run `-kvGameReplay play -kvOneRoute <name>`. Add `-kvReplayScreenshots` in a rendered player for captures. Require `KV-ONE VERIFIED`, `KV-ONE END test=<name>`, zero recoveries and exit 0.

| Check | Scope |
| --- | --- |
| map | Local and full plan, eight destinations, live car locations, pause and return |
| walk, forward | Uninterrupted foot loop and a walk to the Niva, drive across the cell boundary, park, find the same vehicle after explicit shortcuts and drive back |
| stream | Visit all cells using test positions and check unloading |
| lane, fit, arsenal, carry | Select and reset rigs, check placement, test pistol, rifle and knife, preserve ammunition through map visits |
| people, team, animals | Adult movement, companion orders, alert and response, approach, injury and treatment |
| damage, cars | Direct projectiles through the simulation onto material samples, tyres and engines. Check adjacent targets and independent repairs |
| sound | With `-kvReplayTiming`, query mixer output during pistol and bow tests |

Run forward again with `-kvReplayTiming` in a rendered window. Keep startup, focus loss, route changes and long frames visible. Use timing.csv only from real-time tests. The accelerated tests supply functional checks only.

The stand creates a fresh PhysX mannequin when shown or restored. A disabled and reactivated rig can retain a different joint frame. The replay restores the standalone t=0 fixed tick at first reveal. Run side and far controls again with `-kvCycleLane` for three engine and stow cycles before the shot. Keep these additional runs separate from the scored cases.

For the 75 projectile runs use the [school protocol](SCHOOL.md#school-projectile-comparison) in this game, with the full district and matching game SHA in every log. Pass `-kvShots physx`, `-kvShots arsa` or `-kvShots open` explicitly. Verify native probe, contact and grab evidence. PhysX still runs the city, cars, other actors, scenery queries and clearance. The two native worlds own only the selected stand mannequin and its contacts. A completed observation can still fail a stability threshold.

## Local Win64 measurements at a418098

All 75 isolated checks finished with exit 0. Each triplet used the same logged aim frame and XYZ origin. The aim point followed the intended part on each rig. Each engine received 13 arrow tests including a lower-energy stagger, plus 12 bolt tests. Four additional PhysX runs confirmed both negative controls with both weapons after three switch and stow cycles.

| Condition | PhysX | ARSA | Open Delirium++ |
| --- | --- | --- | --- |
| First contact, intended part only | 25/25 | 25/25 | 25/25 |
| Held through the sample window | 8/8 | 8/8 | 4/8 |
| Stable under all three limits | 8/8 | 2/8 | 0/8 |
| Rejected side and far walls | 4/4 | 4/4 | 4/4 |
| Comparable pickup | 13/13 | 13/13 | 13/13 |
| Pickup after an actual hold | 6/6 | 6/6 | 3/3 |
| Held first, then released on removal | 2/2 | 2/2 | 1/2 |
| Reset without a refund | 2/2 | 2/2 | 2/2 |

PhysX attachment drift was 0.8–2.3 mm. ARSA passed both leg cases. In six torso holds the free part moved only 13.1–17.6 mm. Open drifted 79.7–88.7 mm with arrows. Its bolt support distances of 378.8–405.9 mm exceeded the available 348 mm. A successful pickup after a missing hold cannot demonstrate release from a wall. Keep PhysX as the default for this fixture. The comparison does not rank whole-world physics.

## Desktop coverage at a418098

The Unity 6000.3.30f1 Win64 packaging check inspects the serialized scene entry in globalgamemanagers and requires only level0. A correct text receipt alone cannot pass. The 28 offline packer and map tests include stale and extra scenes. Reassembly under the stricter check preserved all 343 player file hashes.

The district and road coordinates match the pinned source. Rendering composes each stroke in map coordinates before applying the display transform. Verify both plan views at 1280 × 720, 1920 × 1080, 1024 × 768 and 2048 × 864. Retain the GPU captures. Sample both route colours on the surveyed centreline, check for road pixels above the map and check the north arrow. Validate the navigator during a drive in Full HD. Test-only slots from an old build must retain their contents through restart. Never reuse personal saves.

The package holds 105 Win64 logs. It covers 75 scored cases, four extra negative controls after switching, 14 district scenarios, a timed drive, four ordinary Windows input sessions, three more map checks plus the Full HD drive, and three deliberately incomplete launches. The last three exited 2 with the expected errors. Four normal launches exercised actual Windows input, including a restart with two legacy test slots. The 75 projectile outcomes and logged drift measurements matched 6cf88b1 after the map fix.

A rendered 1280 × 720 drive on the RTX 3060 and i5-13500 sampled 10160 frame intervals over 84.981 s. The mean was 119.56 FPS with a 120 FPS cap. P95 was 8.37 ms, the maximum was 45.97 ms and 2 frames exceeded 33.33 ms. The interval starts 18 frames after entering Q01 and ends at dismount. The full export also covers the start and return. Results only describe this route. Mixer signal was checked without subjective listening. Owner play and acceptance are separate.

Run python -B verify.py from the extracted package for checksums and python -B audit.py for an independent reading of the logs. The checks work offline without the Unity Editor.

## Игроку

Игра начинается у школы № 1 на Пушкина, 29. Клавиша M открывает карту, Tab меняет масштаб. Выберите место цифрой от 1 до 8. Нажмите пробел для подсказки направления или Enter для перехода пешком. У машин метка следует за водительской дверью.

F2 открывает школьный полигон, F11 возвращает к школе. На полигоне F4 меняет движок манекена, F8 ставит или снимает стену, F9 сбрасывает опыт. На карте также можно выбрать материалы, животных и группу бойцов. При уходе оборудование убирается. Нажмите Esc для паузы и списка клавиш.
