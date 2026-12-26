# Isolated ARSA test at the model edge across two resets

This test runs the original C# `NativeBody.DuoArsa` against native Linux ARSA without changing gameplay. Keep D2.1 local. The DuoFighter profile uses 1.78 m, 75 kg, `muscle=1` and `seed=1301`. The constructor warms up for 45 fixed steps.

## Linux

Build ARSA as described in `docs/unity/duo-arsa.md`. Run from the Kvartal01 root with Python 3, NumPy, SciPy, .NET 8 and a library that exports `kv_duo_arsa_part`.

```sh
set -eu
repo=$PWD
t=$repo/tools/unity-i13/duo-arsa/reset-edge
# Set ARSA_LINUX to the absolute path of the directory created by duo-arsa/build.py.
: "${ARSA_LINUX:?set ARSA_LINUX to the native library directory}"
output=$(mktemp -d)
python3 "$t/prepare.py" "$repo" "$ARSA_LINUX/libarsa_c_abi.so" "$output"
dotnet build "$t/EdgeProbe.csproj" -c Release -p:GameRepo="$repo" --disable-build-servers
LD_LIBRARY_PATH="$ARSA_LINUX" dotnet "$t/bin/Release/net8.0/EdgeProbe.dll" "$output/rays.csv" > "$output/adapter.csv"
LD_LIBRARY_PATH="$ARSA_LINUX" dotnet "$t/bin/Release/net8.0/EdgeProbe.dll" "$output/rays.csv" > "$output/repeat.csv"
cmp "$output/adapter.csv" "$output/repeat.csv"
sha256sum "$output/"{rays,adapter}.csv   # bash
```

`rays.csv` uses Unity axes and metres relative to the fighter’s origin. Positive `d2_margin` and `native_margin` values measure how far inside the XY projection the point lies. They do not measure distance along the ray.

- The capsule radius of 0.095 m and axial half-length of 0.015 m apply only to this profile. ARSA supplies the native capsule’s orientation and centres. The test reconstructs the D2 sphere analytically from the bind hierarchy and the torso chain in `Officer.Apply`.
- The test runs without PhysX. For rays that miss D2, it substitutes a control point at the centre’s depth. In normal gameplay such calls never reach the adapter.
- `adapter.csv` has one row per case, frame and reset combination. The test hashes all 17 × 7 floats before contact and again one step later. It also disturbs the previous body before `Dispose`. A typical miss leaves HP unchanged.

This test excludes the vehicle and courtyard world, Unity scenes and B key input.

## Separate Unity scene check (not run here)

Use a **disposable test copy only**. Copy `UnityEdgeObserver.cs` from this directory into `Assets/Kvartal/Zvezda/` in the Unity project. Rebuild Win64 and install the native plugins with the standard `tools/unity-i13/native.py` script. In the regular project the observer stays outside Assets and leaves the release unchanged. In a test player it stays idle without `-duoEdgeAudit`.

```
Kvartal01.exe -kvDuo -duoTrace -duoEdgeAudit -logFile edge.log
```

Do not add `-duoCheck`. Leave the vehicle, camera and fighters untouched. Allow at least 30 fixed ticks in each of the three scenes.

1. Wait at least 30 frames (0.5 s of simulation), then press B.
2. Wait for the new courtyard and at least 30 more frames, then press B again.
3. Allow the third scene to complete at least 30 fixed ticks. Use B for both resets. Do not use the F2 panel’s **Reset** button. The flag alone does not prove that the diagnostic ran.

```sh
python3 tools/unity-i13/duo-arsa/reset-edge/check_scene.py edge.log scene.csv
```

Expect exactly two `KV-RANGE RESET` events, three distinct scene handles and 63 rows (3 generations × 3 ticks × 7 rays). Each world-space ray must stay identical across generations.

| Exit code | Meaning |
|---|---|
| 0 | Results for the selected rays stayed unchanged and geometry matched within 0.01 mm. |
| 2 | Measured drift. This alone does not establish a bug. |
| Other errors | Invalid or incomplete run. |

The fields record the PhysX hit on the head’s specific `SphereCollider`, whether it was the nearest hit among fighters, the bounds and Transform centres, the native head centre and rotation, and the actual ARSA index. This test excludes courtyard collisions, the camera, the D1 shot path, the history of a particular user shot and overall manual acceptance.
