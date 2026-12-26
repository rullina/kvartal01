# I-13 · Courtyard for two D2 fighters (#288)

Base `18677ba2370f1c256646716164fa2c7f77b18440` verified against `origin/bodies/i13-camera-check`. Unity 6000.3.30f1, URP.

The coordinator calls `Kvartal.I13.DuoYard.Install(courtyard, out left, out right)` after loading the standard `CourtyardNiva` scene and before placing D2. Pass the daytime courtyard (“Дневной двор”) root with its direct child courtyard (“Двор”). The method returns world-space foot positions. Both D2 fighters face −Z in standard courtyard coordinates. The left and right markers `DuoYard/D2 слева` and `DuoYard/D2 справа` coincide with the returned points and already have 180° Y rotation. Calling again on the same root returns the same points and reuses installed geometry. The coordinator connects this module in the `-kvDuo` launch path.

## Geometry

Coordinates use Unity meters relative to the standard root. Asphalt is flush with the courtyard at Y = 0. The joint overlaps the original courtyard by 2 mm.

| Section | Base | After Install |
| --- | --- | --- |
| Main courtyard | 16.8 × 24.8 | 16.8 × 24.8 |
| South end clearance | 4.8 | 7.0 |
| Driveway | 5.0 × 16.0, Z from −28.3 to −12.3 | 7.0 × 26.002, Z from −38.4 to −12.398 |
| Turning area | 11.0 × 6.0, Z from −34.3 to −28.3 | 32.0 × 22.0, Z from −60.4 to −38.4 |
| Clearance between side barriers | No side barriers | 31.6 |
| Inner face of south barrier | Z = −34.09 | Z = −60.20 |
| South facade at original anchor | Z = −36 | Z = −65 |

The Niva uses its standard 1.58 × 1.18 × 3.53 m collider. Chassis specifications give overall dimensions of 1.68 × 1.64 × 3.74 m. New sections use identical dimensions for the mesh and BoxCollider. Asphalt and concrete come from the courtyard. The lawn extends beyond the turning area. The south facade, utility shelter and trees near the parking area moved to clear the driveway. The entrance path retains its original triangles and material.

| Position | X | Y | Z | Facing |
| --- | ---: | ---: | ---: | --- |
| Left, ARSA | −2.25 | 0 | −3.00 | −Z |
| Right, Open Delirium++ | +2.25 | 0 | −3.00 | −Z |

The points are 4.5 m apart. Each has 2 m of flat fall space in all four directions. Each straight acceleration lane runs along +Z from Z = −30 to Z = −3 at the corresponding D2’s X. The standard Niva at X = 0 leaves both lanes clear. The nearby walking approach reference is (0, 0, −8).

## Isolated check

Run in a separate clone with source assets and a licensed editor. The test uses the standard courtyard generator and creates its usual Generated assets. Entry and exit use the same NivaPilot input path as the standard smoke test. NivaPilot test input replaces window keystrokes. Wheels, chassis, body collider and PhysX use the normal fixed step. The standard CharacterController handles the walking check.

```sh
Unity -batchmode -projectPath "$PWD/unity/Kvartal01" \
  -runTests -testPlatform EditMode -testFilter Kvartal.I13.Tests.DuoYardCourseTests \
  -testResults "$PWD/duo-yard-results.xml" -logFile "$PWD/duo-yard-unity.log"
```

Run the same EditMode tests in the repository.

```sh
gh workflow run unity.yml -R rullina/kvartal01 --ref duo/yard -f build=false
```

At `18b34a8a7a825f410dbff93e080e0dd3f9c5f047`, 125 of 125 main project EditMode tests passed. The separate courtyard test passed entry, reversing, turning, stopping, exit and the walk to both markers. [Unity GameCI](https://github.com/rullina/kvartal01/actions/runs/50952711568/job/157295918523)

At the fixed PhysX step the reverse turn reached 178.4°. Peak speed while steering was 3.03 m/s. The body path radius in XZ was 4.37 m from three points in the middle of the arc at heading changes of roughly 35°, 90° and 145°. Steering began at (0, 0, −42.030), the car stopped at (8.467, −0.005, −45.042) and the player exited at (9.978, 0.035, −44.942).

## Repeat the route in the combined player

1. Launch `Kvartal01.exe -kvDuo`. Walk from the west-side start to the driver’s door near (−1.5, 0, −9). Press **E**.
2. Reverse down the middle of the driveway with **S** at about 10–11 km/h. Continue roughly 3.6 m past the narrow section into the turning area, to Z ≈ −42.
3. Hold **D** through a 180° turn and modulate **S** to stay near 7 km/h. Complete the turn in one continuous reverse maneuver. The car’s nose should face −Z at the end.
4. Stop with **Space**. Press **E** and verify the player exits beside the stopped car in the same scene.
5. From the door, walk around the north side of the car. Reach X ≈ 0 in the turning area, return via the driveway to (0, 0, −8) and approach each position in turn.
6. In standard `Kvartal01.exe` repeat entry and driving to the old turning area. For `-kvI13` follow the standard procedure for that build.

EditMode checks geometry, standard Niva physics and unobstructed walking. Visual review and Win64 window input require the coordinator’s `-kvDuo` build.
