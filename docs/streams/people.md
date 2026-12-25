# People

- In Unity the [NavMeshActor adapter and navigation references](../unity/navigation.md) connect police and crowd commands to NavMeshAgent. Unity route checks on a PC remain open.
- For M2 / I-21, rullina/kvartal01 now has an adult `CivilianHumanoid` with a Rocketbox model and two U-30 clips. [Sandbox NPC integration and PlayMode](../unity/civilian-humanoid.md)
- In `CourtyardNiva`, the civilian mesh stays visible during hit reactions, falls and recovery. SWAT turns toward the target when aiming and maintains that heading in cover. [Issue #196](https://github.com/rullina/kvartal01/issues/196)

## Reactions and marks in Unity

[Demo #122](../unity/character-reaction.md) uses one neutral mannequin with the Actors/Bodies joint map. The turn and response checks cover a region weighted to two bones. Use `-kvReactionDemo` for an isolated Win64 run and `-kvReactionCheck` to record frames and measurements. [PR #126](https://github.com/rullina/kvartal01/pull/126). Porting to clothed models and crowds remains a separate task.

## Neutral passage · I-26

`NavigationPassage` tests two agents on a native NavMesh. In the open hall both pass to the left of the stand. If the passage closes while they move, they reroute from their current positions through the right passage. A standalone Win64 player under Wine confirmed both routes and both arrivals at revision `40fa27c`. [Scene and commands](../unity/navigation-passage.md) · [Player log](https://github.com/rullina/kvartal01/actions/runs/50474462639/job/155742640361)
