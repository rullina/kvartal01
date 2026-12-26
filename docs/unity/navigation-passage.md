# Unity passage test (I-26)

Two agents walk to their markers on a native NavMesh in a neutral exhibition hall. In the first run they pass to the left of the display. In the second, a trolley blocks that route after they start moving. They wait for the mesh to update, replan from their current positions and reach the same goals through the right passage.

The scene uses the existing `NavMeshActor`, standard colliders and dynamic obstacle carving via `NavMeshObstacle`. Colored capsules represent the agents. The civilian prefab is a separate I‑21 step. See [U‑32 navigation](navigation.md) and [rullina/kvartal01 ideas](../map/ideas.md).

In Unity 6000.3.30f1 with URP, open the passage test with **Kvartal → Навигация → Открыть проверку прохода** and press Play. **R** repeats both runs. To build for Win64, select **Kvartal → Навигация → Собрать проверку прохода Win64**. Unity writes `Build/NavigationPassage/NavigationPassage.exe` in the project.

## Checks

In EditMode, `NavigationPassageTests` bakes the mesh from the same colliders and checks that unobstructed routes pass to the left of the display.

For Win64 acceptance, build with `Kvartal.Actors.Navigation.Sandbox.Editor.NavigationPassageBuilder.BuildWin64` and `-kvNavigationSource <SHA>`. Run the player with `-kvNavigationCheck -kvNavigationRevision <SHA>` using the same SHA. It checks actual crossings of both passages, arrival of both agents and preservation of their positions during replanning. It logs the result and exact revision on `KV-NAV-SANDBOX` lines.
