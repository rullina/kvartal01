# Project tools

Choose tools independently. Use direct search for simple lookups. Prefer Serena for precise definitions and references during refactoring, Graphify for cross-module dependencies. Reuse configured tools. When the benefit justifies setup, including in Cloud, run only the needed command from the repository root. Never install on startup or for handoffs.

- `python3 .agents/nav.py serena ROOT FILE SYMBOL` takes a source root, a file relative to it and a name such as `Type/method`. Specify e.g. `--language python` if needed. Without a configured project it uses a temporary source snapshot which may omit dependencies. For overloads use the exact name path returned by the language server. Check reflection, Unity bindings and conditional compilation separately.
- `python3 .agents/nav.py graphify DIR` extracts a local code graph. Scope it to a source directory. The last two lines give graph and CLI paths. Use `CLI explain NAME --graph GRAPH`. Reuse only for matching sources including local edits. A graph can attach calls to the wrong overload. Confirm callers with Serena or compiler checks before a refactor.

The [launcher](nav.py) installs only the selected tool in a reusable isolated environment outside the checkout. Use Python 3.11.5–3.14, preferably 3.12. Check trust, project limits and registry access. Never change network settings or send source to external services. If installation or a language server is unavailable or results are incomplete, use source search, compiler checks or tests and report gaps.

For a chat transition use [one continuation](skills/task-handoff/SKILL.md). No navigation tools are required.
