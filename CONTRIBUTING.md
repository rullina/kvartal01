# Contribute to Kvartal 01

Use the [project map](PROJECT.md) for source and test paths. [AGENTS.md](AGENTS.md) defines owner decisions and merge authority. Check local changes and overlapping PRs before editing.

```sh
git fetch origin main
# Use the requested base when specified.
git switch -c school/door-physics origin/main
# Edit, run the affected checks, then stage only your changes.
git commit -m "school: let a burst of fire break down doors"
git push -u origin school/door-physics
```

Open a PR into `main`. Include the result and evidence for the [affected checks](docs/agents/work.md#checks). Preserve licenses and credit sources in `credits/`. Follow the [file and merge rules](docs/agents/work.md#git).
