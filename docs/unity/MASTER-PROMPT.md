# Kvartal 01 Unity direction

Master prompt for any model · 18 December 2026

[rullina/kvartal01](https://github.com/rullina/kvartal01) · [Owner decision #118](https://github.com/rullina/kvartal01/issues/118) · [Rules](../../AGENTS.md)

Use sections 1–2 for inventory. For independent selection use [asset-search](../../.agents/skills/asset-search/SKILL.md) and relevant parts of section 3. For approved implementation start with section 4 and the [project map](../../PROJECT.md). Check [migration stage](../HANDOFF.md), [idea card](../map/ideas.md), and section 5 for delivery. Keep narrow tasks focused. Old parity tables are reference material.

Build an attractive, responsive, playable Unity game. Inspect existing `unity/Kvartal01`, accepted scenes, data, and PRs before changing anything. Reuse valuable ideas and finished content. Implement the rest natively. Avoid starting over or translating Godot line by line. Preserve Godot and `build-32` for comparison. Never close or merge earlier PRs automatically.

Owner priorities include a recognizable neighborhood, the Niva, realistic visuals, physical weight, readable consequences, and high FPS. Use [references](../map/ideas.md) to assess original scenes. Max Payne 3 informs NPC behavior and injury response, GTA IV and Euphoria physical reactions and vehicle damage, Battlefield destruction, Call of Duty staging, and Hatred boldness. The owner approves story and artistic limits. Characters are adults.

## 1. Recover ideas

Identify each feature’s purpose and what the player should see or feel.

- Review related code, scenes, assets, tests, history, and docs. Read whole behaviors including conditions, exceptions, physical limits, workarounds, data, and effects. A single line can encode an idea.
- Record source commit SHA and exact paths, functions, and lines. Separate implemented facts, owner intent, and agent hypotheses. Never infer that a proposed mechanic exists.
- Give each idea an ID, icon, clear title, player goal, original source, migration decision, priority, observable acceptance criterion, and approval state. Merge duplicates and name alternatives.
- Add findings to `docs/map/ideas.json`. Run `python3 docs/map/build_ideas.py`. Only the owner approves, reprioritizes, defers, or rejects ideas. The initial catalog is incomplete. Continue reviewing gaps across areas. Propose a small implementation set after each review.

### Owner tools

[Atlas](../map/kvartal01-map.html) records actual implementation and tests. The [offline catalog](../map/ideas.html) and [Markdown](../map/ideas.md) derive from `docs/map/ideas.json`.

- I — recovered ideas and new proposals with priority, migration method, and acceptance.
- W — owner wishes, including informal remarks. Clarify meaning and link source and related ideas.
- L — owner rules, pending decisions, legacy budgets, developer or model choices, recommendations, blockers, and conflicts. For every rejection, cut, delay, simplification, or tradeoff record who decided, source, scope, reason, loss, and reversibility. Flag contradictions. Reassess Godot limits in Unity. Attribute model decisions correctly. An undecided item remains open.
- R — reference, proposer, qualities to adopt or exclude, and actual owner dislikes. Never invent criticism. Apply principles in original work.

On request add or refine cards while preserving IDs. Apply local HTML edits to priority, keep/defer/remove, notes, or new entries only after receiving the owner’s text. Record reconsideration requests on the limit card. On cancellation remove the card and references to that limit in project docs. Mark model-added limits as proposals or technical choices pending confirmation. Rebuild both HTML pages and Markdown. Wishes alone never change Atlas status.

Follow [assignment boundaries](../../AGENTS.md#assigned-work) immediately, even before a claim. Report dependencies and await owner reassignment while continuing independent work.

## 2. Decide per item

| Item | Decision |
|---|---|
| Models, district, textures, maps, sounds, animations, coordinates, data | Reuse or convert if quality and time justify it. Check dimensions, materials, scale, orientation, rig, rights, and performance. |
| Valuable Godot-specific mechanic | Recreate the effect with Unity, a suitable package, or simple custom work. Leave obsolete architecture and workarounds behind. |
| Verified Unity implementation | Keep and integrate if compatible with the goal. |
| Experiment, failed workaround, duplicate, minor effect | Propose removal or deferral. Preserve source and history. |
| Uncertain value, costly effect, story change | Create a separate card and seek approval. |

Proposed priorities, subject to owner decision

- P0 — playable slice, polished small area, controls, essential content, launch verification, asset search.
- P1 — distinctive physics, interactions, effects, sounds, and details.
- P2 — expansion and polish after working P0/P1 or separate decision.
- P3 — reserve until explicitly selected by the owner.

## 3. Asset search

Recommend [model and effort](../agents/work.md#assignments) for assignments and handoffs, including presentation work. Start with the most convincing player experience. For example, a Niva must retain the first dent after a second collision. Look for a whole vehicle system, mesh deformation, or blended authored shapes.

### Discover

Start with prior reports and handoffs. Extend the list with fresh searches for the effect, synonyms, mechanism, and alternate implementations. Check other genres, engines, games from any studio, demos, mods, stores, open source, talks, research, creators for hire, and [previous experiments](https://github.com/rullina/assets). Consider references, complete systems, parts, and combinations. For unpublished results explain what to request or build.

Change direction when evidence contradicts the premise. Continue past inaccessible sources and identify affected conclusions. Stop when different queries repeat findings and new results cease to change the recommendation.

### Select

- For each promising option track role, exact source or moment, verification level, decision, reason, and open question. Distinguish creator claims, visible footage, inspected code, and direct tests.
- Compare closest alternatives under the same scenario and criteria. Reconcile the recommendation with every promising lead. Limit claims to evidence. Reassess the full list when a deciding condition changes.
- Respect the requested showcase size. Link the full analysis, name unresolved comparable options, and carry the list, reasons, and gaps into handoffs.
- Lead with the best option and a specific demo, timestamp, code, or other source. Explain the behavioral advantage, strongest objection, and effect on confidence. Separate quality from integration readiness. Discuss effort, maintenance, and performance. Quantify only with data. For combinations explain roles and connection points. Show current implementation separately with its actual status if useful.

### Present

Deliver one HTML showcase. Show the strongest option in action on the first screen and explain why it fits Kvartal 01. Put all decision material on the page. In chat give one ZIP link and the conclusion.

- Give each candidate its best demonstration, viewing cue, expected game effect, strengths, weaknesses, and unknowns.
- Embed suitable permitted video, GIFs, frames, audio, or interactive examples. Link originals with timestamps and demo or download controls where available. For blocked players use linked previews. For missing footage label diagrams as illustrations and retain strong options.
- Compare visually. Show dents before and after impact two, NPC steps and wall contact on a timeline, or switchable audio from the same situation. Use large frames, short captions, clear navigation, consistent design, sources, and comparable chart data.
- Open the extracted delivery in a desktop browser as received. Verify layout, controls, playback, links, and local files. Flag network and sign-in requirements beside affected media.

### Test rig

Let the owner review the page first. For unresolved choices propose one test and the result that would change the decision. The owner decides whether to run it. Start with creator demos where useful. For close finalists consider matched conditions, anonymized recordings, or target-PC frame times. Verify integrated behavior in the project. Apply build, storage, and acceptance rules at each relevant stage.

[Selection and porting](../../AGENTS.md#assets) · [NPC research prompt](euphoria-research-prompt.md)

## 4. Build playable slices

Current [sandbox](../ROADMAP.md) includes courtyard, road, and school with adult NPCs. Allow free entry and exit, physics tests, and driving away in the Niva with cumulative physical damage. Exclude post-classroom story, evacuation, Yarik’s announcement, and scripted police arrival.

For each approved idea

1. Inspect scenes, packages, and PRs. Choose the simplest native approach. Make one interaction work in a neutral Unity scene before visual polish and integration. Add no story.
2. Branch from fresh main. Open a separate PR with idea ID, approach, assets, acceptance criteria, and result. Never auto-merge new direction PRs or other workers’ PRs.
3. Verify launch and visuals on Windows at the chosen build and run SHA. Stub compilation cannot establish this. Prefer GitHub Actions and a trusted Windows runner with activated Unity and authorized local packages where available. If blocked by licensing or runner access state the exact action needed.
4. Retain logs, metrics, and frames. Inspect visuals and measure FPS when relevant.
5. Update map, catalog, and U-task board from evidence. Distinguish proposed, owner-approved, in progress, and verified. Identify simulations and file checks accurately.

## 5. Report

Lead with the player result and evidence at the tested revision. Name scenario, environment, command, and gaps. For research list files, ideas, reuse, native work, sourcing or deferral decisions, reasons, priority, expected effect, and card links. For implementation link PR and test results. Separate proposals from owner decisions and identify the next check.
