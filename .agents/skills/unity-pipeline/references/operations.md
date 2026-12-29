# Pipeline operations

Read the relevant heading only. Confirm support and arguments against the installed version. Examples grant no permission to change assets or run another target. Use a reversible copy for scene edits and remove temporary probes and overrides.

## Runtime method reload

Change gameplay code in a **running** game with no domain reload. The game must be live: enter
Editor Play Mode (`unity command editor.playmode start`) or run a dev Player with the runtime
Pipeline driver enabled (Project Settings > Pipeline > Runtime). Two backends:

- `script.methodreload reload` loads a compiled assembly: Editor Play Mode and Mono desktop dev
  builds only. The reloaded body may touch only **public** members of its type.
- `script.methodreload reload_editor` and `reload_player` run the edited IL through an
  interpreter, in the Editor or in connected dev Players, **including IL2CPP**. They accept a C#
  subset, and `reload_player` needs the Editor running.

1. **Before entering Play Mode**, tag the method `[MethodReload]` (`using Unity.Pipeline.MethodReload;`,
   assembly `Unity.Pipeline.Attributes`, auto-referenced) and recompile. The reload hook is
   compiled into the method, so tagging it while the game runs has no effect: exit Play Mode,
   recompile, and enter it again. A tagged method is `public`, instance or static, and returns
   `void` or `IEnumerator` (a running coroutine keeps its old body; new `StartCoroutine` calls get
   the new one).
2. With the game running, edit the method body on disk.
3. Apply (re-run to iterate):
   ```bash
   unity command script.methodreload reload --filename Assets/Spinner.cs
   unity command script.methodreload reload_player Assets/Scripts/Player.cs   # device, IL2CPP too
   ```
   `--pdb` on `reload` emits a source-mapped PDB so IDE breakpoints bind (compiles unoptimized).

`unity command script.methodreload status` shows active overrides.

## Bulk construction: `script run` (the builder pattern)

For bulk work — creating many objects, wiring fields, generating content — put the code in a
**versioned project script** and run a named static entry point with `script run`. No domain
reload, no code carried through the protocol; iterating costs an in-memory compile (< ~2s), not
a 15–20s recompile.

```bash
# 1. Write the builder OUTSIDE Assets/ (so the write triggers no asset import / domain reload),
#    e.g. AgentScripts/Build.cs:  public static class Build { public static int All() { ... } }
# 2. Run it — relative paths resolve against the project root (the parent of Assets/):
unity command script run --file AgentScripts/Build.cs --entry Build.All
# 3. Iterate: edit the file, re-run. Useful extras:
unity command script run --file AgentScripts/Build.cs --dry-run   # compile-only check: diagnostics, nothing loaded or executed
unity command script run --file AgentScripts/Build.cs --entry Build.All --args '[3, "Green"]'
```

Rules of thumb:

- **Code goes in files on disk.** Never ship multi-line escaped C# strings through `script eval`:
  write the file, then run it with `script run` (a named entry point, with arguments) or
  `script eval --file` (a script: `using` lines, declarations, `await`; see C# eval).
- Compiles see the project's **active editor defines** (`UNITY_EDITOR`, version/platform symbols);
  `--defines` appends extra symbols on top.
- Entry points may be `async Task`/`Task<T>` — they are awaited asynchronously (the editor keeps
  pumping, so awaits resuming on Unity's context work naturally) and `Task<T>.Result` is returned.
  The wait is bounded by `--timeout` (seconds, default 60); on expiry the task keeps running detached.
- Runtime exceptions come back with `file:line` mapped to your source (a source-mapped PDB is
  always emitted for executing runs; they compile unoptimized).
- `--mode hotpatch` instead applies `[MethodReload]` in-place method replacements (delegates to
  `script.methodreload reload`); `entry`/`args`/`dry-run` are rejected there and `references`/`defines` don't apply.

## C# eval (Editor or dev Player)

`script eval` compiles C# as a script: `using` lines, top-level methods and types, and `await`. The
value of `return x;` or of a trailing expression is the result. It targets the Editor by default;
add `--runtime <process name>` to run it in a dev Player. Put anything longer than a line or two in
a file.

```bash
unity command script eval "return 2 + 2;"
unity command script eval "return UnityEngine.Time.timeScale;" --runtime MyGame
# A .cs file on disk. Keep it outside Assets/, where Unity would compile it as project source:
unity command script eval --file AgentScripts/Scratch.cs
unity command script eval --file AgentScripts/Scratch.cs --dry-run          # compile only
unity command script eval "return EditorSceneManager.GetActiveScene().name;" --auto-import   # adds missing usings
unity command script eval "return UnityEditor.LogEntries.GetCount();" --internals             # Editor internal APIs
```

- `await Wait.Until(() => condition)` waits without blocking the Editor; `Wait.For(asyncOperation)`
  and `Wait.ForImport(assetPath)` cover operations and imports. Submit a long wait with `--detach`,
  then `unity job wait <job-id>`.
- A failed eval exits 6 with an `errorCode`:

  | `errorCode` | Cause | Resolution |
  |-------------|-------|------------|
  | `COMPILATION_ERROR` | The code doesn't compile; each error has its line and column. | Fix the code at those lines; `--auto-import` adds missing usings. |
  | `RUNTIME_EXCEPTION` | The code threw; the result has the exception and stack trace. | Fix the failing line the stack trace names. |
  | `TIMEOUT` | The code ran past `--timeout`. | Raise `--timeout`, or submit with `--detach` and `unity job wait`. |
  | `INVALID_COMMAND_ARGS` | The arguments are invalid or conflict. | Fix the command line. |

## Authoring scenes, GameObjects, prefabs and assets

The `scene`, `gameobject`, `component`, `prefab` and `asset` groups edit content directly, with no
script. Objects are addressed by a handle (globalId, path, guid, instanceId or hierarchy path), and
each result returns one to chain into the next call. Scene edits are undoable and blocked in Play
Mode. For many objects, use `gameobject create_many` or a `script run` builder.

```bash
unity command scene get_hierarchy                                   # the active scene's objects
unity command gameobject create --name Enemy --primitive cube
unity command component add --target <handle> --type Rigidbody
unity command component set_properties --target <handle> --type Rigidbody --properties '{"m_Mass":2}'
unity command prefab create --source <handle> --path Prefabs/Enemy
unity command scene save
```

## Play Mode and multiplayer

```bash
unity command editor.playmode start    # enter Play Mode (also pause, stop)
```

`editor.playmode start` runs the main Editor's open scene: **one** instance, never Multiplayer Play
Mode (MPPM) virtual players, even if configured.

**MPPM scenarios.** Run a scenario with the scenario commands, never with `editor.playmode start`,
which fights MPPM's play-mode guard:

```bash
unity command editor.playmode list_scenarios
unity command editor.playmode set_active_scenario --path Assets/Settings/PlayMode/2Players.asset  # only while Idle
unity command editor.playmode start_scenario
unity command editor.playmode get_scenario_status     # poll: players launch asynchronously
unity command editor.playmode stop_scenario
```

- They need Unity 6000.3+ and the `com.unity.multiplayer.playmode` package; otherwise they are
  compiled out. Run `unity command editor.playmode` and check `start_scenario` is listed first.
- Each virtual player (clone) is a **separate Unity project** at `<project>/Library/VP/<vpId>` with
  its own server. Wait for its `get_scenario_status` entry to show `reachable: true` (`Launching`
  is slow, `UnexpectedlyStopped` is dead), then address it with that entry's `projectPath`. There
  is no forwarding command: run tests on the clone itself, preserving its auto-tick setting.
  ```bash
  unity command --project-path <mainProject>/Library/VP/<vpId> test run --mode playmode --async-tests true
  unity command --project-path <mainProject>/Library/VP/<vpId> test status   # repeat until done
  ```

**Multiplayer Roles** (client/server stripping, Unity 6000.6+). Nothing is stripped until roles are
enabled with `settings.multiplayer_roles set`. Assign roles with the `multiplayer.role` commands,
not by reflecting over `EditorMultiplayerRolesManager` in `script eval`; run
`unity command multiplayer.role` to check the group is listed.

## Screen capture (Editor)

Capture a view to a PNG to check a visual result.

```bash
unity command capture game_view --output-path Screenshots/hud.png   # what the Game window shows, incl. overlay UI
unity command capture scene_view --max-resolution 512             # the scene only (camera render), inline, longest edge capped
unity command capture editor_window --window Inspector --output-path Screenshots/inspector.png   # any open Editor window
```

Without `--output-path` the image comes back inline (base64). A relative path resolves from the
project root. `editor_window` and `scene_view --source screen` briefly front a background tab and
don't work in batchmode.
