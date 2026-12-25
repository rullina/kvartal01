# I-13 · Shared base for five chats

[Atlas Live diagram](https://rullina.github.io/kvartal01/#development?team=work-i13-zvezda) · [Journal #203](https://github.com/rullina/kvartal01/issues/203) · [Original PR #230](https://github.com/rullina/kvartal01/pull/230) · [Build and baseline measurements](i13-zvezda.md).

The coordinator uses Astra · High. Each worker branches from **bodies/i13-p7-base**, built on 4fd8104. Splitting the five workstreams into partial classes preserved baseline results. The owner gives each chat one task. Only the coordinator liaises with PR #230.

| Workstream | Model | Branch | Primary file in unity/Kvartal01/Assets/Kvartal/Zvezda |
|---|---|---|---|
| ARSA | Astra · High | bodies/i13-p7-arsa | NativeBody.Arsa.cs and tools/unity-i13/impulse.rs |
| Open Delirium++ | Astra · High | bodies/i13-p7-open | NativeBody.Open.cs |
| PM | Sol · High | bodies/i13-p7-pm | Bench.Pistol.cs |
| Duel | Sol · High | bodies/i13-p7-duel | Bench.Duel.cs |
| Capture and report | Sol · High | bodies/i13-p7-film | Bench.Capture.cs |

Each chat maintains its own issue-NUMBER record in #203. Omit node I-13 from the assignment command. All five tasks can start immediately and produce results without the other branches. Generate the report on the baseline first, then repeat on the coordinator’s build.

Work in your own files. Place new partial class files in the Zvezda root with a unique task prefix and .meta files. Put editor tests in Zvezda/Tests/Editor and utilities in tools/unity-i13/SUFFIX, where SUFFIX matches your branch ending. Keep new materials and reports in a separate working directory. Commit only source, tests and a short docs/unity/i13-p7-SUFFIX.md note. For new sources use credits/i13-p7-SUFFIX.md.

During parallel work, the coordinator owns Bench.cs, Runs.cs, NativeBody.cs, Officer.cs, CarStudy.cs, .asmdef files, scenarios, shared adapters, build scripts, board, status, map and integration branch. If you need a shared interface, send a separate file with the proposed exact signature and check. Prepare your part independently. Supply board results in BOARD-UPDATE.md separately from the patch.

Use separate Win64 copies, Runs outputs and DLL directories. Start the baseline build with -kvI13. Without this flag CourtyardNiva must still open. Keep input, chassis speed, seed and step identical across control runs. Enable extensions with separate flags. The coordinator integrates and verifies the combined build. Each chat delivers a separate commit, a patch against the base and measurements. Do not merge individually into main or change original PR #230. Report the owner’s manual checks separately.
