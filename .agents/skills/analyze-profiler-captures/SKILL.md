---
name: analyze-profiler-captures
description: "Analyze Unity Profiler captures for frame spikes, CPU or GPU time and allocations. No FPS claims from stills."
---

# Profiler captures

Use an existing matching capture when possible. For supplied results skip live setup. Compare tails and medians under matched builds, hardware, workloads and profiling flags. Child time is included in the parent. Trace waits to the producing thread. For live operations follow the relevant [backend section](references/pipeline-backend.md) and installed `Documentation~/commands/profiling-and-memory.md`. Confirm the target, project version, `unity status`, `unity command diagnostics` support for `profiler_session` and baseline `unity command console status`. Report missing support. Do not upgrade on your own.

## Before loading

Opening a capture replaces the Editor's Profiler history. Warn the owner and obtain acceptance before `--confirm true`. Preview with `--dry-run`. Confirm scope separately for recording, changing Play Mode or auto-tick, building and launching. Preserve prior state. If unknown, settle how to restore it before changing it. Avoid project edits. Back up affected files outside the project before any authorized edits.

For recording, verify the target and reproduce the slow action. Include GPU data explicitly for GPU questions. GC call stacks affect timing. Follow the backend's recording, interruption and recovery instructions.

## Find the cost

Keep the returned `sessionId`. A repeated open can reuse an existing session. Compare spikes with the median and frame budget. Distinguish `cpuFrameMs` from `mainActiveMs` and `renderActiveMs`. Check VSync and frame caps. Use the affected frame and thread, or aggregate across frames for recurring cost. Rank GC separately.

Use [marker interpretation](references/interpretation.md) for attribution, waits, sample ownership, GPU trust and GC. Trace the expensive work through wrappers and children. Do not turn a wait, missing sample, invalid GPU timing or recording overhead into a bottleneck claim. Use `sampleId` only on its original frame and thread. Respect `objectsFrom`. Never match recorded entity IDs to a live Editor.

## Close and report

Even on failure close only sessions created for this task with `unity command diagnostics profiler_close --session <id>`. Verify `closed`. Leave reused sessions alone. Restore recording state and check for new console errors. Closing a session does not restore replaced frames.

Report the conclusion, limits, changed state, leftover files and next check. Include capture and marker evidence needed to reproduce the finding. For GPU results give source, GPU vs frame time, trust (`measured`, `estimated` or `unavailable`) and reason.
