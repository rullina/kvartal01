# Trace the first bad value

Start where the failure is observable. Work backward through arguments and state to the earliest place the contract fails. Compare the same boundary in a working run. If the stack is incomplete, capture a sanitized trace before the operation in a throwaway reproduction. Omit credentials and private paths. Prefer a breakpoint or existing trace over permanent logging.

Example — a test creates `.git` in the source directory. An empty working-directory argument resolved to the process directory. The test captured it before setup populated a temporary path. Move initialization after setup, reject the empty path and verify containment before any write.

For interference between tests, reproduce in a fresh fixture with and without the suspected predecessor. The optional `find-polluter.sh` invokes `npm test` for each path and ignores its exit code. Its final message cannot certify passing tests. Inspect its runner and glob first. Use it only with matching tooling and an initially absent sentinel in a disposable copy. Existing files, unsupported paths or order-dependent failures invalidate that result. Never remove an existing repository to make a test pass.
