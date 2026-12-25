# Unity test references

Open `unity/Kvartal01` on `main`. Routine checks need no Godot installation.

- `scripts/` holds text fixtures for district, controls, animation, curtains, scenarios and destruction tests.
- Tests compare material parameters in `assets/` and the shaders in `scripts/` with HLSL and the C# table.
- `tools/unity-parity/check_parity.py` reads `parity.json` for expected output and arguments from `tools/ci-smoke.sh` and `tools/regression.sh`, plus 17 IDs from `tests/shots/`.
- Find ready-to-use .NET data in `tests/vectors/` and `tests/golden/`.

Source on [archive/godot](https://github.com/rullina/kvartal01/tree/archive/godot) at [85414f0](https://github.com/rullina/kvartal01/tree/85414f0968d64612cda87f8b70aae4a21064368a). For any `.txt` fixture, remove the `tests/reference/` prefix and `.txt` suffix to recover its original path.

## Re-export

Legacy instructions referencing `scripts/`, `scenes/` or `project.godot`, Godot commands and the original exporters apply to the archive. Create a separate worktree next to the main checkout.

```sh
git fetch origin refs/heads/archive/godot
git worktree add --detach ../kvartal01-godot 85414f0968d64612cda87f8b70aae4a21064368a
```

Follow the [startup guide](https://github.com/rullina/kvartal01/blob/archive/godot/docs/archive/README-32.md) there. Copy only the data you need and compare it with the saved references. For frame comparisons, pass existing frames to `Run-Parity.ps1` via `-GodotShots` or the absolute archive path via `-GodotProject`. For clip export with `run_all.sh`, set `KVARTAL_GODOT_ARCHIVE` to that absolute path.
