# Layered validation

Use separate checks where independent paths or failure costs justify them. Keep the invariant in its owning component. Check untrusted input at entry, and protect an irreversible operation at the last point where the real target and permissions are known. Do not duplicate a parser or validation rule at every call site.

Example — a missing workspace path can resolve to the current directory. Reject empty inputs before resolving paths. In tests, initialize a unique temporary workspace before constructing the object. Just before writing, verify the resolved destination is inside that workspace. Test an ordinary path, a missing path and an outside destination without touching real data.

For each additional guard identify a failure that gets through without it. Remove redundant checks. Use existing diagnostics or temporary sanitized probes only when needed.
