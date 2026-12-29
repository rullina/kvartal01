---
name: fix-3d-physics-collisions
description: "Diagnose Unity 3D PhysX contacts, triggers, tunneling or raycast misses. Exclude Physics2D and DOTS."
metadata:
  required_editor_version: ">=6000.3"
---

# Diagnose 3D physics

Identify the failing pair or query, Unity version, expected event, motion and observed result. For an explanation, answer from the evidence without editing. For a requested fix, reproduce in the target project and check the competing cause most likely to change the fix. An available editor is not permission to modify it. Keep a rollback point. Use Unity CLI or Pipeline only for live checks.

Select by symptom. Check the relevant manual or API for the installed version when behavior or a proposed change depends on it. Use the installed docs or substitute the editor’s major.minor (e.g. `6000.3`) in the references. If the version, scene or reproduction is missing, name the uncertainty. Avoid a diagnosis by keyword or tool count.

- [Contact or pass-through](references/collision-checklist.md) — separate physical response, reported contact and callback receipt. For `CharacterController.Move` check `OnControllerColliderHit`. For a launch on spawn check initial overlap and joint constraints.
- [Trigger](references/trigger-checklist.md) — two kinematic triggers are a valid pair. Check layers and overrides, receiver, signature and actual crossing during simulation. Contact Pairs Mode is not a trigger fix.
- [Raycast](references/raycast-checklist.md) — check origin, target, filtering and timing before changing settings.
- [Stopped motion, stale pose, visual gap or Player-only failure](references/other-symptoms.md) — inspect state and simulation steps before changing code.
- [Temporary contact probe](references/collision-debugger.md) only if requested or unresolved and within scope. Do not add permanent logging.

Change only the demonstrated cause. Preserve deliberate filters, architecture and timing. Restore diagnostic settings and remove only your probes. For a runtime fix, check compilation and console, reproduce in Play Mode or the affected Player and verify the requested behavior plus a nearby case. Exit the mode you started, restore state and check the console again. Report evidence, gaps, changes and side effects. A changed field alone proves no fix.
