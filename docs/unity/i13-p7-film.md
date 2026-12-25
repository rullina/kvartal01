# I-13 · Paired recordings and offline report

[Task #235](https://github.com/rullina/kvartal01/issues/235) · [Team workflow](i13-team.md) · [Lab method](i13-zvezda.md) · [Sources](../../credits/i13-zvezda.md).

## Capture and interpretation

`-pairs -film` captures the first take of `clean`, `counter`, `series`, `miss`, `direct80`, `edge80`, `direct30` and `pass`. The first image follows the first step. Subsequent captures include every fifth frame, the action, first contact and the end. `-exchange` keeps the original cadence, capturing every five steps over the first 240 steps of free exchange.

The side and oblique cameras capture the same current pose with identical A/B framing rules. The gameplay camera continues handling input. The stop condition in `CapturePair` mirrors `Runs.Batch`. Final frame capture and summary row output occur on the same step. If integration changes the stop condition, check both locations.

`Runs/film` stores two tracks per take and a `capture.csv` listing frame, step, revision and filename for every JPEG. Frame N shows the state after step N−1. Tracks distinguish a missing file, a read error and a step between scheduled captures. During playback, intermediate steps show the number of the preceding image actually displayed. Contact synchronization gives each track its own zero. For a miss use `action` as zero.

`cars.csv` and `segments.csv` are separate from scripted pair footage. The table’s `depth_m` samples the D2 point at step end. Compute peaks independently from `display_m` and `raw_m`. Use only the last substep per group for Open++ LEAD and all substeps for ARSA. Read D2 slot and native part numbers from the current track.

## Repeat on the integrated version

Use a separate copy of the integration branch with patch #235 applied. Requirements include licensed Unity 6000.3.30f1 with Windows Build Support, Wine with Xvfb, Python 3.10+, Cargo and MinGW-w64. On Windows run the same four modes from the player directory using the [method](i13-zvezda.md). Pass the capture revision with `-filmRevision=<full SHA>`.

```bash
REPO=$(pwd)
REVISION=$(git rev-parse HEAD)
# Set paths for the editor, a new Win64 copy and a results directory outside Git.
: "${UNITY:?}" "${WIN64:?}" "${DELIVERY:?}"
mkdir -p "$WIN64" "$DELIVERY"
(
  cd "$REPO/unity/Kvartal01"
  "$UNITY" -batchmode -nographics -quit -projectPath "$PWD" -buildTarget Win64 \
    -executeMethod Kvartal.Vehicles.Pilot.Editor.NivaPilotBuild.BuildCourtyardWin64 \
    -kvRouteSource "$REVISION" -logFile "$DELIVERY/build.log"
  cp -a Build/Win64/. "$WIN64/"
)
rustup target add x86_64-pc-windows-gnu
python3 tools/unity-i13/native.py "$WIN64" "$DELIVERY/native"
WINEPREFIX="$DELIVERY/wine-prefix" tools/unity-i13/film/run-win64.sh "$WIN64" "$REVISION"
RUNS="$WIN64/Runs"
python3 tools/unity-i13/film/report.py "$RUNS" "$DELIVERY/I13.html" \
  --revision "$REVISION" --require-complete
CHROMIUM=/usr/bin/chromium node tools/unity-i13/film/verify.cjs --recorded "$DELIVERY/I13.html" "$RUNS"
python3 tools/unity-ci/check_repo.py guard
python3 tools/unity-status/build_status.py --check
```

The script runs `-probe`, `-pairs`, `-pairs -film`, `-exchange` and `-carStudy` separately. It compares `pairs.csv` byte for byte before and after enabling capture and runs the standard 84 + 24 checks. `report.py` matches each CSV’s rows to `I13` lines in the corresponding log under `Runs`. Strict mode requires both tracks and both views for every selected take, a matching SHA and the final frame. Omit `--require-complete` to generate a report with explicit gaps. Browser checks require Playwright. Check launch without arguments and entry into CourtyardNiva separately.

## Handoff verification

The control report uses the [GameCI #230 log](https://github.com/rullina/kvartal01/actions/runs/50657253369/job/156312031172). Player SHA `9e617daae7e29856cc28755e579d3f54adf4b1b6`. All 84 `pairs.csv` runs were reconstructed from log lines. Standard `check.py` and log comparison passed. This CI run also records two successful `I13 PROBE` checks and a successful 16.07 m CourtyardNiva drive.

| Take · seed 1301 | ARSA | Open++ |
|---|---|---|
| Clean straight punch | Contact at 40, slot 11, part 3 | Contact at 37, slot 12, part 12 |
| PM · burst | Three hits, contact at 59, slot 10, part 2 | Three hits, contact at 59, slot 10, part 10 |
| PM · miss | action 52, no contact | action 52, no contact |
| Niva · straight 80 | 79.97 km/h, step 722, D2 depth 31.69 cm | 79.97 km/h, step 722, D2 depth 17.71 cm |
| Niva · near pass | action 0, no contact | action 0, no contact |

These data come from the earlier player. The verification environment lacked Unity, Wine, a separate Win64 copy and the coordinator’s backup kit. The new code still needs a build, actual JPGs from both views, free exchange, 24 `carStudy` trials, `check_cars.py`, comparison with recording enabled and a repeat after integration.

The offline HTML was checked in desktop Chromium without network access using control rows. Test JPEGs and samples also covered both images, a gap and LEAD peak calculation. Materials, build, DLLs, frames and report remain with the owner outside Git.
