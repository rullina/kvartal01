# I-13 · D2 duel · #234

Sol · High · base `2f5afcf122c81cd8ba0ade37b064d163acdf466e`. [rullina/kvartal01 task](https://github.com/rullina/kvartal01/issues/234) · [Win64 method](i13-zvezda.md) · [sources](../../credits/i13-zvezda.md).

## Contact in scene 1

Straight punches and counters account for both fighters’ displacement over one 1/60 s tick. A straight punch uses D2 target sphere centers and radii. The earliest intersection wins. The native body receives impulse 11 for a straight punch or 3 for a blocked strike after that tick’s pose calculation. The next body step computes the reaction. In free exchanges the first reaction sample shifted from 0.017 to 0.033 s in ARSA and from 0.050 to 0.067 s in Open++.

An NPC counter compares the left hand trajectory with the player’s head trajectory and, when guarding, both visible glove trajectories. Combined radii are still 23.5 cm for the head and 16.3 cm for a glove. The first contact counts. Raising the gloves cannot create contact through an instantaneous pose change alone. Count at most one impact per straight punch ID and one `reply@` or `parry@` per `attack@`. In CSV, `swing@` stores the straight punch ID, `attack@` the start step and NPC hand slot#native, and `block@` the step and ID of the blocked straight punch.

## Paired Win64 runs

Verified on standalone Win64 Mono Unity 6000.3.30f1 from Courtyard `76927f3` under Wine 11.0 with D3D11 software rendering. Two player copies shared a SHA-256-verified source ZIP and identical DLLs for both engines. Seeds 1301–1303 produced identical results. The notation `step:slot#native` identifies player contact.

| Trial | Contacts / points before → after per engine | ARSA before and after | Open++ before and after |
|---|---|---|---|
| clean | 1/12 → 1/12 | `40:11#3` | `37:12#12` |
| step | 0/0 → 0/0 | miss | miss |
| guard | 1/0 → 1/0 | `35:19#9` | `33:19#19` |
| counter | 2/12 → 2/12 | `35:19#9`, `101:11#3` | `33:19#19`, `98:12#12` |

`clean` hit the `head` zone on both engines, at the neck for ARSA (slot 11) and the head for Open++ (slot 12). In `counter` the guard stopped the first straight punch and the second scored 12 points. The first NPC counter starts at step 51. ARSA intercepts it with a glove at 59 both before and after. Open++ now intercepts at 60 instead of 59. Neither engine counted the subsequent attempts starting at 114, 177 and 240.

## Free exchange, seed 1301

Counters began at 22, 85, 156 and 219 on both versions and engines. Temporary pose and step diagnostics supplied the full baseline list. Contacts came from standard `exchange.csv`. Both versions miss at 22 and 85.

| Engine | NPC hand slot#native | Start → contact before | Start → contact after |
|---|---|---|---|
| ARSA | `16#7` | `156 → parry@166`, `219 → reply@229` | `156 → reply@166`, `219 → reply@229` |
| Open++ | `16#16` | `156 → miss`, `219 → reply@229` | `156 → reply@166`, `219 → reply@229` |

At step 166 ARSA came within 19.46 cm of the old nominal guard point. The nearest visible glove was about 17.3 cm away against a combined radius of 16.3 cm. The head was about 21.4 cm away. On that step Open++ was 24.72 cm from the old guard point and 22.4 cm from the head. Neither glove made contact. Both attacks therefore now count as head hits. `received` includes hits and blocks. ARSA stayed at 2 and Open++ rose from 1 to 2.

Player straight punches start at 49, 99 and 184 in free exchange. Both versions produce 3 contacts and 24 points per engine. ARSA retains `56:12#4`, `102:19#9` (blocked), `188:12#4`. Open++ retains `53:12#12`, `101:20#20` (blocked), `185:12#12`. No attack scored twice in the tested pairs or free exchange.

## Input and first-person view

Interactive checks ran in a Win64 window under Wine, separately from CSV checks. Coverage included WASD, both mouse axes, left-click straight punches, guarding with F and the right mouse button, lowering gloves on release and repeating after B. ARSA and Open++ counted a straight punch after closing distance. In slow-motion Open++ while retreating, the glove extended short of the opponent and the counter stayed at 0/0. Raised gloves show the guard. Misses have no dedicated indicator and the incoming counter combines hits and blocks.

No human ran the test on native Windows. The full GameCI build, standard launch without `-kvI13`, EditMode import in the editor, PC sound and FPS remain open.

## Repeat the checks

Prepare Win64 for each version using the documented method. The standalone copy uses `Courtyard.exe` and the full build uses `Kvartal01.exe`. These commands target the standalone copy under Wine with a display.

```bash
# From the root of the selected rullina/kvartal01 revision
python3 tools/unity-i13/native.py "$WIN64" "$NATIVE_SRC"
python3 tools/unity-i13/pack.py "$WIN64"
python3 tools/unity-i13/compile.py "$WIN64" "$NATIVE_SRC/ARSA" "$NATIVE_SRC/Open-Delirium-PlusPlus"

# From each player directory, separately for before and after
for mode in probe pairs carStudy exchange; do
  xvfb-run -a wine Courtyard.exe -force-d3d11 -screen-fullscreen 0 \
    -screen-width 640 -screen-height 360 -kvI13 "-$mode" -logFile "$mode.log"
done

# From the root of the corrected revision
for RUNS in "$BEFORE_RUNS" "$AFTER_RUNS"; do
  python3 tools/unity-i13/check.py "$RUNS/pairs.csv"
  python3 tools/unity-i13/check_cars.py "$RUNS"
done
python3 tools/unity-i13/duel/check.py "$BEFORE_RUNS" "$AFTER_RUNS"
cmp "$BEFORE_RUNS/cars.csv" "$AFTER_RUNS/cars.csv"
cmp "$BEFORE_RUNS/segments.csv" "$AFTER_RUNS/segments.csv"
python3 tools/unity-ci/check_repo.py guard
python3 tools/unity-status/build_status.py --check
```

Both versions passed `-probe`, 84 `-pairs` runs, 24 `-carStudy` trials and 2 `-exchange` runs. All 60 non-duel rows in `pairs.csv` matched. `cars.csv` and `segments.csv` matched byte for byte. Five geometry tests passed on .NET 8 with NUnit and the player’s UnityEngine module. The repository guard and status check passed.
