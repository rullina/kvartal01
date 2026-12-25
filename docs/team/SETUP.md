# Add a contributor account

## 1. Repository access belongs to the owner

1. Open `rullina/kvartal01` on GitHub. Under Settings → Collaborators → Add people, select the new login and grant Write.
2. For an AI session such as Claude Code or Codex, grant write access to `rullina/kvartal01` through its GitHub app or connector.
3. For a standing reviewer, add the current path and login to `.github/CODEOWNERS`.
4. Assign a workstream by creating an issue under Issues → New → Task with the workstream label.

## 2. Set up Unity on the PC

```sh
git clone https://github.com/rullina/kvartal01.git
cd kvartal01
```

The main project is `unity/Kvartal01`. Use Unity 6000.3.30f1. Follow the [first-run guide](../unity/first-run.md) to check the environment or the [courtyard and Niva guide](../unity/courtyard-niva-demo.md#сборка-и-проверка) to build and play through the route.

## 3. Give an AI assistant a task

Paste this prompt into the assistant's chat.

> In rullina/kvartal01, read `AGENTS.md`. Use `PROJECT.md` to locate code or tests. If resuming the migration, check `docs/HANDOFF.md`. Then register the task in journal #203 under the name I give you. Task — <desired result in the game>. Work on `<workstream>/<task>`, run the workstream tests and open a PR into `main`.

Original prompt for reference

> Репозиторий rullina/kvartal01. Прочитай `AGENTS.md`. Если нужен путь к коду или тесту, найди его в `PROJECT.md`. При продолжении переноса сверь `docs/HANDOFF.md`. Затем в журнале #203 отметь задачу под именем, которое я дам. Задача: <что должно получиться в игре>. Работай в ветке `<направление>/<название>`, прогони тесты направления, открой PR в main.

## 4. Label every issue and PR

Use the relevant workstream label from `people`, `anim`, `bodies`, `vehicles`, `school`, `light`, `map`, `yarik`, `story`, `sound`, `weapons` or `core`.

## 5. Repository boundaries

- Store builds and third-party package assets in an owner-approved location accessible to recipients.
- Never push directly to `main`.
- Keep engine caches out of Git. Builds and ZIP archives may be committed within the 50 MB file limit.
