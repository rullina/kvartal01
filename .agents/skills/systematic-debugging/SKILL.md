---
name: systematic-debugging
description: "Trace an unexplained failure or regression. Use an applicable specialist first and reuse its evidence."
---

# Isolate the fault

For advice, explain without changing files. For a fix, preserve existing work. Prefer a failing test, otherwise record repeatable inputs, environment, expected and actual behavior before editing. Reuse a matching failure from this revision.

Trace the first wrong value or event to its source. Compare the nearest working case or recent change. Across components, check the failing boundary with sanitized inputs and outputs. For timing failures, measure frequency and wait on an observable condition. Never expose secrets, clear shared evidence or add permanent diagnostics without scope.

Test the most useful competing explanation by changing one factor. Once supported, make the smallest causal fix. Replay the original failure and adjacent regressions on the delivered revision. Remove temporary probes. Separate verified causes from hypotheses, mitigation and remaining gaps.

If a trial fails, use the new evidence to revise the hypothesis. Stop stacking changes when the same approach fails, the cause moves across boundaries or the next step changes scope. Reassess the design. Ask only for a necessary decision, access or authority. For external or unreproduced failures, give the discriminating next check instead of claiming a fix.

Use [backward tracing](root-cause-tracing.md), [layered validation](defense-in-depth.md) or [condition waits](condition-based-waiting.md) only for that problem.
