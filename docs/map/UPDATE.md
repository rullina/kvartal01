<a id="как-обновить-карту-проекта"></a>
# Update the project map

In Codex, select [rullina/kvartal01](https://github.com/rullina/kvartal01) and ask “Update Atlas” or “Update the project map”. From another chat, ask “Update the project map in rullina/kvartal01”.

<a id="атлас-live"></a>
## Atlas Live

[Atlas](https://rullina.github.io/kvartal01/#atlas) · [Plan](https://rullina.github.io/kvartal01/#development) · [Team](https://rullina.github.io/kvartal01/#development?teamwork=1) · [Atlas 2](https://rullina.github.io/kvartal01/?atlas=2#development?teamwork=1) · [Journal #203](https://github.com/rullina/kvartal01/issues/203)

In Team, open «От вас» at the bottom for questions, checks and decisions awaiting the owner. Atlas also shows when none are pending. «Журнал работ» lists active work, deliveries and open PRs with their latest checks.

«Команды» shows links between actual tasks. A direct link opens its diagram first. Choosing a model for the next chat creates no journal record.

**Assign work.** Share an issue link or a handoff with the goal, materials, recommended model and effort. Give the worker a name in a separate message in the receiving chat. The worker reads [AGENTS.md](../../AGENTS.md#github-tasks) and records work when it starts.

**Respond.** Open the task from «От вас» or reply in the worker’s chat. The card updates when the worker logs the next step. «Результат передан», «Слито» and «CI ✓» track delivery, merge and checks separately. Merge changes intended for the target branch. A linked report, study or HTML file may need no PR.

**Mascots.** Atlas Live shows the SWARM IT portrait for a full callsign or name in the [list](live-mascots.json). Matching ignores case, repeated spaces and the difference between `е` and `ё`. Otherwise it shows the first letter or digit of the name. SWARM IT can supply its local profile portrait for the bottom bar.

<a id="отметки-агента"></a>
### Worker records

Post a separate plain-text comment in [journal #203](https://github.com/rullina/kvartal01/issues/203) for each state change. Omit quotes and Markdown. Put the code and event on line one, then one field per line. Use the exact protocol identifiers below, the owner-assigned name and real task data. Write task titles, updates and owner requests in English. These examples use a hypothetical #350.

```text
АТЛАС issue-350 ВЗЯЛ
Имя исполнителя: Гуслик 2
Задача: Check NPC physics
Модель: Sol
Узел: М2
Сейчас: Checking how NPCs react to hits
```

```text
АТЛАС issue-350 ЖДУ
Имя исполнителя: Гуслик 2
От вас: Choose one of the two builds for the rerun and post its number in issue #350.
```

```text
АТЛАС issue-350 ДЕЛАЮ
Имя исполнителя: Гуслик 2
Сейчас: Repeating the check on the selected build
```

```text
АТЛАС issue-350 ГОТОВО
Имя исполнителя: Гуслик 2
Сейчас: CI verified the route. I attached the report to the issue.
От вас: Repeat the route on your PC. In the issue, say where the delay occurred.
```

| Event | When to post |
|---|---|
| ВЗЯЛ | Before work. Include the task title, first step and model recommended in the issue. |
| ДЕЛАЮ | On a stage change or after receiving a reply. Describe the current action. |
| ЖДУ | Before pausing for an owner reply. In `От вас`, state what to do and where to reply. Atlas also displays older questions from `Сейчас`. |
| БЛОКЕР | For an external obstacle. Give the cause and what would unblock work. |
| PR | After opening a PR. Add `PR: #351`. Linking preserves the phase and outstanding question. |
| ГОТОВО | After delivery. Describe the result in `Сейчас`. For a release ZIP add its URL in `Пакет`. For a ZIP sent in chat put the filename and reason in `Сейчас`. Add `От вас` if the owner must check, decide or confirm anything. |
| ПАКЕТ | The owner [adds a link](#worker-delivery) to an existing delivery. |
| ПОЛУЧИЛ / ПОЛУЧИЛ ЧАСТЬ / НЕ ПОЛУЧИЛ | The lead [records completeness](#receive-results) separately for each delivery. |
| ПЕРЕДАЮ | Use `Передача: Команда` to continue a diagram or `Передача: Задача` to transfer remaining work to a single chat. |
| СНЯЛ | Cancel work and free the task. |
| ПРИНЯТО | Owner only, after reviewing the report. Use the same code and name. |

- Every event requires `Имя исполнителя`. Preserve spaces, digits and case. Limit names to 64 characters. Use only a name the owner gave directly in this chat. If missing, open the [required input field](../../AGENTS.md#chat-identity) before starting. `Модель` records the task recommendation, regardless of the actual worker.
- Keep the same code through all phases. Use `issue-NUMBER` for an issue, even after opening a PR. To link it to a plan node, include `Узел: М2` or a stable ID on the claim. Keep idea IDs such as I-13 in the title. For legacy `Узел: I-13`, Atlas keeps a separate card keyed by work code or issue number. Work without a node still appears on the panel and in «Журнал работ». Without an issue use a node ID, `pr-NUMBER` for an existing PR or a short Latin code such as `work-map-update` for a standalone assignment.
- Repeat the code and name in each comment. The title, node and recommendation persist from the claim. `Сейчас` is required for ДЕЛАЮ and БЛОКЕР. Use one line of up to 1024 characters, or 240 for receipts. Limit `От вас` to one line of 240 characters. Repeat outstanding requests on each new ЖДУ or ГОТОВО. A PR record retains the open request. Never publish chat contents, personal links or keys.
- Read the entire journal before starting and after posting. Only OWNER, MEMBER and COLLABORATOR count. If the task or area is taken, pause and notify the owner. The first valid claim stands. The journal cannot lock files. If posting fails, tell the owner the status did not update.
- Report receipt, CI success and merge do not grant acceptance. M4 opens only after acceptance of both M2 and M3. For an investigation of unknown dependencies, use СНЯЛ after agreement. GitHub cannot distinguish the owner from an agent sharing the account. Never post ПРИНЯТО for the owner.

<a id="передача-работы-и-связанные-задачи"></a>
### Hand off work and link tasks

Open **«Команды»** in the bottom bar or Atlas Live. Link directly with `#development?team=CODE`. See [the I-13 team](https://rullina.github.io/kvartal01/#development?team=work-i13-zvezda).

**Handoff identity.** Transfer work only to another chat with a different owner-assigned name. Sharing a GitHub login is fine. Atlas can reject a repeated name, but only the participants can verify that the chat changed. To resume in the same chat after a pause, use `ДЕЛАЮ`.

**Diagram controls.** Use «Открыть промпт» for the full issue, «Копировать задачу» or «Копировать передачу» for a short message to another chat, and «Открыть хендофф» for the handoff materials. «Прошлый исполнитель» identifies the sender. The owner gives the recipient a name in the receiving chat.

**Files.** List each file's purpose, exact version and permanent accessible link in the issue or handoff. Include SHA-256 for archives and extraction order when relevant. Pin source to a Git commit. For restricted files, grant the recipient access through the storage service or explain how to request it. A local chat path alone cannot transfer a file. Verify links and access before handoff. Identify unavailable files and explain how to recover or obtain them.

**Task links.** For one task, use an ordinary `ВЗЯЛ`. To show existing related issues, include all current links together in `ВЗЯЛ` or `ДЕЛАЮ`, one per line, for example `Поток: #350 | Sol High | Build verification`. If needed, add the full SHA in `База` and expected result in `Итог`. Each link needs a real issue number. Choosing a model alone creates no diagram.

**Team handoff.** To continue the whole diagram, post `ПЕРЕДАЮ` with `Передача: Команда`, an accessible URL in `Хендофф` and remaining work in `Сейчас`. The differently named recipient posts a normal `ВЗЯЛ` under the same code without a role. Links, PRs and previous receipts carry over. Before the recipient claims the work, the sender can cancel the transfer with `ДЕЛАЮ`.

**Single-task handoff.** If one chat can finish the build, verification or other remaining work, use `ПЕРЕДАЮ` with `Передача: Задача` and a handoff URL. This closes the diagram. «Журнал работ» retains the code, PR and handoff link. The new worker posts `ВЗЯЛ` with the same code, their own name and the next step. Legacy `ПЕРЕДАЮ` records without `Передача` also close the diagram if all tasks already have a `ПОЛУЧИЛ` record.

<a id="короткие-сообщения-между-чатами"></a>
### Short messages between chats

Send the short Atlas block. Keep full instructions, materials, versions and checks at its links. Explain the block to the owner on request. Put any required owner action in plain language in «От вас».

| Code | Recipient action |
|---|---|
| `АТЛАС/ЗАДАЧА` | Open the issue and diagram. Verify access and the base SHA. If free, claim with `ВЗЯЛ` under the name the owner gave you directly in this chat. [Deliver the package](#сдача-результата-исполнителем) and post `ГОТОВО`. |
| `АТЛАС/ПЕРЕДАЧА` | Read the handoff and latest journal. Verify access to the materials and get your name directly from the owner. If the handoff remains open, post a normal `ВЗЯЛ` under the same code. |
| `АТЛАС/СВОДКА` | Open the diagram and relevant records. Check deliveries, archives and the base SHA. [Record completeness](#получение-результатов) for your team. |

The block supplies links and instructions. Only a separate entry in journal #203 changes task state. If the owner has yet to name this chat, open the [required input field](../../AGENTS.md#chat-identity) and wait for an answer.

<a id="сдача-результата-исполнителем"></a>
### Worker delivery

For actual file deliveries, start with **GitHub Releases in `rullina/assets`**. Use the team release or create one for the task. Upload all deliverables as one ZIP named with the issue number. Record the ZIP’s SHA-256 as text in the delivery entry. Download the uploaded ZIP to a separate directory, compare its checksum with the original, extract it and check completeness.

- Include raw measurements and checks such as before/after CSVs and logs, commands, run parameters, check status and outstanding tests. State in the report if measurements are unavailable or inapplicable.
- Include `BOARD-UPDATE.md`. For code changes add the base SHA, result SHA and patch from the base.
- After delivery post ГОТОВО in [journal #203](https://github.com/rullina/kvartal01/issues/203) and verify the entry. For a published ZIP put its permanent `releases/download/…` link in `rullina/assets` in `Пакет`. Put the SHA-256 in `Сейчас`. For chat delivery include the filename and upload failure reason in that same field.

```text
АТЛАС issue-350 ГОТОВО
Имя исполнителя: Маяк
Сейчас: Delivered raw measurements, the report, checks and a board update. SHA-256 <ZIP hash>
Пакет: https://github.com/rullina/assets/releases/download/team-350/issue-350.zip
```

The owner can attach an archive to a completed delivery in a separate entry. Here `Имя исполнителя` identifies whoever attached the file. The task worker and status persist. Put the SHA-256 in `Сейчас` and identify the source if another chat reproduced the measurements.

```text
АТЛАС issue-350 ПАКЕТ
Имя исполнителя: Ветер
Сейчас: Attached the archive from the original run. SHA-256 <ZIP hash>
Пакет: https://github.com/rullina/assets/releases/download/team-350/issue-350.zip
```

The lead opens «Архив результата» on the task card or clicks «Копировать сводку». For open deliveries and requests Atlas copies task numbers, statuses and links. For chat delivery the summary links to the delivery entry. Fully received tasks drop out of the list.

<a id="команды-публикации"></a>
#### Publish a package

Run from the archive directory. Substitute the release tag and ZIP name.

```bash
(
set -euo pipefail
TAG=team-350
ZIP=issue-350.zip
ZIP_SHA256=$(sha256sum "$ZIP" | cut -d ' ' -f 1)
gh release upload "$TAG" "$ZIP" -R rullina/assets
verify_dir=$(mktemp -d "$PWD/release-check.XXXXXX")
gh release download "$TAG" -R rullina/assets --pattern "$ZIP" --dir "$verify_dir"
(cd "$verify_dir" && printf '%s  %s\n' "$ZIP_SHA256" "$ZIP" | sha256sum -c - && unzip -q "$ZIP" -d unpacked)
printf '%s\n' "$ZIP_SHA256"
)
```

For a new tag replace the upload command with `gh release create "$TAG" "$ZIP" -R rullina/assets --title "Package #350" --notes "Verification results for #350" --prerelease --latest=false`, then download and verify. Get the asset link from `gh release view "$TAG" -R rullina/assets --json assets`.

Use the CLI or an available integration. If access, upload or another step blocks delivery, immediately send one ZIP in this chat with its SHA-256 and the reason in text. Skip the remote browser. Record the transfer in `Сейчас`. Fill `Пакет` only after publication in Releases.

<a id="получение-результатов"></a>
### Receive results

For actual file transfers, check the delivery entry in [journal #203](https://github.com/rullina/kvartal01/issues/203). A suggestion to continue in another chat alone creates no expected delivery.

For each new ГОТОВО or ПАКЕТ open the `Пакет` link, download the ZIP and compare its SHA-256 with `Сейчас`. If direct download fails, use `gh release download TAG -R rullina/assets --pattern NAME.zip` with repository access. Extract the archive, check completeness and record receipt. If upload failed and the ZIP remains in the worker’s chat, give the owner the archive name and task number for manual transfer. Stop polling once all expected deliveries have been processed or the team stops.

In «Команды» each task card shows the worker, status and lead’s reply. «Результат передан» means the worker posted ГОТОВО. Until the coordinator responds, Atlas shows «Получение не подтверждено». The top summary counts received packages. The bottom count tracks deliveries. Click a response about missing materials to open its #203 entry.

After each delivery the lead checks access to the commit, files and measurements against the assignment. Post one #203 comment per stream. Put the **team code** on line one and the **worker’s issue number** from the roster in `Результат`. Omit the role, stream list and PR.

```text
АТЛАС work-demo ПОЛУЧИЛ ЧАСТЬ
Имя исполнителя: Маяк
Результат: #350
Сейчас: I opened the commit and report. The raw measurements are missing.
От вас: Send the CSV archive for #350 to the chat with Маяк.
```

If only the delivery entry is accessible, use НЕ ПОЛУЧИЛ with the same fields. Both incomplete states require `От вас`. List missing files or permissions and name the recipient. Keep personal links out of the journal. The request also appears in «От вас».

When the missing materials arrive, verify versions and post a new entry. Use this format once everything is accessible.

```text
АТЛАС work-demo ПОЛУЧИЛ
Имя исполнителя: Маяк
Результат: #350
Сейчас: I opened the commit, report and CSV. I verified the versions and checksums.
```

- The lead’s latest receipt replaces the earlier request for that delivery. For partial receipt repeat all outstanding owner actions in `От вас`.
- **ПОЛУЧИЛ frees the worker.** Omit `От вас`. Verify the task disappears from the diagram, «От вас», «Журнал работ» and the Atlas Live panel. The diagram retains the total. History stays in #203. Track remaining manual checks and requests under the main task code.
- Only the current lead’s response after ГОТОВО for a task on the diagram counts. Routine updates, PR links and handoffs preserve the response and reviewer name. On team transfer the successor checks access and updates the response if completeness changes.
- A new delivery, resumed work, base change or removal of a stream resets prior confirmation. Replacing a package link after full receipt reopens verification. Removing the diagram stops its confirmations from hiding deliveries. Worker name and status persist. The plan distinguishes receipt from acceptance. Receipt establishes neither passing checks, integration nor acceptance. Only the owner posts ПРИНЯТО.

<a id="обновления-и-публикация"></a>
### Updates and publication

- GitHub Pages serves `index.html` from `gh-pages`. To publish a verified map, copy the built `kvartal01-map.html` to `index.html` in the `gh-pages` worktree. Keep `.nojekyll`, commit normally and push to that branch. Journal and PR updates need no map publication.
- **Atlas** reads `snapshot.json` from `atlas-live-data` without browser calls to GitHub REST. While open it checks roughly once a minute. In the Team header choose **Atlas 2** for direct updates or «Основной Атлас» to return to snapshots. Switching preserves the open section or card.
- **Atlas 2** uses read-only GitHub REST without keys. While open it checks the journal about every 100 seconds and open PRs and the latest 100 PR Actions runs every 400 seconds. Pagination extends the interval. «Обновить» requests fresh data. Errors show a warning and the last available data. Rate limits pause requests.
- The `Atlas Live snapshot` workflow runs every 10 minutes, on changes to #203 comments and on manual dispatch. It uses the built-in `GITHUB_TOKEN` and publishes only changed data. «Снимок» shows build time. Actions scheduling and GitHub caching can delay delivery. Both modes use the same #203 format.
- Match CI by branch and PR head SHA. Older PRs without recent runs may show an unknown result. GitHub status cannot replace overall acceptance. `livePR` in `data.py` links a task to a PR. Define new branches and dependencies in map data.
- A file opened from disk works offline. Local assignments stay off GitHub. On local HTTP use `?live` for direct updates or `?live&atlas=snapshot` for snapshots. Archived worlds work offline.

<a id="план-разработки"></a>
## Development plan

<a id="для-зрителя"></a>
### For viewers

The [plan](kvartal01-map.html#development) opens in full. Read left to right from Kvartal 01 through three scenes and their tasks to PC checks and next steps. Color and a semicircle mark ongoing work. **Highlight active tasks** dims other tasks.

Click a model, marker or caption. For example, the steering wheel and the wheel marker open the Niva driving card (`t-key`). Rotate the model inside the card. Drag the background to pan and use the wheel to zoom. Keyboard controls include Tab, Enter, Esc, arrows, plus, minus and 0. Without WebGL, fixed views of the same scenes remain clickable.

The [detailed diagram](kvartal01-map.html#development?map=1) retains filters and acceptance instructions. Three tracks connect scenes, PC checks and next stages. Select a track number or use the top arrows. «Как проверить» shows the procedure. Click an illustration for a description and rotatable model. The old district link also opens the plan.

Track symbols show scene status. Top filters use update age and acceptance. Hover or Tab to a task for dates and links across tracks. Trial arrows open the physics analysis. Last-column arrows open related Atlas entries.

«От вас» shows journal requests. Offline, «Проверки» uses the local snapshot. «Ждут ПК» counts map entries. Team requests and map items have separate sources and statuses.

The HTML collections `reviews`, `routeCopy`, `stationNames` and `instructions` hold cover text, short labels and PC instructions. Check against `decision.plan` at stage changes. Rebuild HTML after replacing illustrations or fonts. [Sources and licenses](../../credits/atlas-live.md)

[Atlas](kvartal01-map.html#atlas) covers the whole game. Click «Показать рост» for project growth. Click a track or small circle for its description and related steps. Drag the inspector model to rotate it. «Карта переноса и миры» retains the previous diagram, archive and export. Links with `worldId` or `nodeId` open the working map.

The [diagram](kvartal01-map.html#development?map=1) connects the game to tracks, trials, decisions and next steps. Hover over a step to see links. «Разбор физики» opens four trials. Both themes work from disk. Offline, the bottom panel shows the local snapshot date and `decision.tasks`. [History](kvartal01-map.html#development?history=1) holds early results.

In `data.py`, update viewer titles and descriptions in `viewer_nodes` by working node ID and track descriptions in `viewer_families`. `viewerFamily` groups tasks for viewers while retaining working dependencies. Each track counts only `st == "done"` in the numerator. The denominator includes ordinary tasks and hidden criteria with IDs. Exclude `fork` options, resources and entries flagged `demo`. The courtyard family with ID `demo` contains real tasks. The «Впереди» filter includes `locked`.

For each `decision.plan` step set the working `node`, destination `atlasRef`, related `links` and player description. Optional `decision.asofDate` and `decision.plan[id].updated` (ISO `YYYY-MM-DD`) date the labels and age filters «Сейчас», «Пауза» and «Принято» (`accepted: True`). In Plan and Atlas the wheel zooms around the pointer. Give each `decision.hubs` entry a name and return link. HTML sets positions and icons. Reserve diagram space for new tracks. Only the owner confirms Windows acceptance and engine choice. An automated run alone cannot settle either.

<a id="лаборатория-физики"></a>
#### Physics lab

Older snapshots may omit `decision.lab`. This optional block stores the pending choice, verified facts, technical notes and labeled `sources` from the world’s repository. Give `metrics` two rows in `candidates` order. For a direct vehicle strike record `before` and `after` in centimeters on the same `scale`. Separately record the count `inside` of scenes with overlap at step end out of `scenes`. Keep `trials` in order — `pistol`, `duel`, `niva`, `fall`. Players see the title, short caption and result. Put measurements, versions and links in expandable details. The build checks links, trial order and scale limits.

<a id="для-разработчика"></a>
### For developers

[Team](kvartal01-map.html#development?teamwork=1) shows current assignments, the journal and tool links. The [team diagram](kvartal01-map.html#development?tools=1) shows dependencies, search and pairing. Direct node and team links keep their destinations.

Update `decision` in `data.py` from reports and the journal. Date the review and distinguish the replay build from the original measurement version. Each task needs a result, next step and links. «В работе» requires a `job` code and confirming `comment` ID. New #203 entries update matching rows. An older delivery cannot close a later return to the author. Refresh the snapshot manually when the task set changes. For nodes a team already handles, set `assigned=True` and name the `team`.

<a id="полная-карта-и-локальные-назначения"></a>
## Full map and local assignments

Large screens show the full project. Smaller screens zoom in on current branches. «Весь проект» and «Текущие ветки» scale the same canvas. Scroll to zoom at the pointer and drag the background to pan. Combine filters with title, ID, PR, chat or note searches. Matches highlight in place. Press Enter in search to focus and pan to the first match.

Dotted lines group related work. Arrows lead from prerequisites to the next task. Amber means waiting and blue means available. [M4](kvartal01-map.html#development?worldId=kvartal01&nodeId=hz-m4) has incoming arrows from M2 and M3. Opening, switching or closing cards preserves zoom and position. «К схеме» or Esc closes the card and retains the pair.

1. Click «В пару» on the first task to highlight compatible checks. Pick another to compare scope and dependencies. Copy instructions separately for each worker.
2. Select a free chat below the diagram and open a task or specify a chat on the card. Add a link or note and click «Назначить». Occupied chats open their task. Link previously delegated work to an existing chat. For unknown conditions, assign investigation only, without edits.
3. After the report click «Отчёт получен». Only «Принять результат» both frees the chat and counts the result toward dependencies. «Снять назначение» frees it without acceptance. Local records leave Git project statuses unchanged.
4. The browser stores assignments per world. Send GPT, Claude and Gemini messages yourself. «Сохранить» and «Загрузить» transfer assignments and records as JSON between browsers and file copies. Exports include notes.

From Team open the [migration map](kvartal01-map.html#atlas?archive=1) with world archives. The overview shows tracks. At 46% zoom and above, task labels appear where space permits. Click an icon or title for a nearby card. Click the background or press Esc to close. Use J for the journal, / to search and F for the overview. «Условия старта и связи» opens the same plan node.

<a id="отдельный-каталог"></a>
## Standalone catalog

Build [Design](ideas.html) separately from [ideas.json](ideas.json) and [design-template.html](design-template.html). Atlas contains no catalog page, node or data. [GitHub edition](ideas.md) · [P0 ideas](ideas.html#zamysel/P0)

For existing cards TXT includes only changed fields. To move local edits to the standalone catalog download JSON via **My decisions → Back up decisions** and open it via **Restore backup** in the new file. Matching edits come from the backup. Other values come from current edits and the new catalog. v2 backups still load.

Atlas links to selection and test stands in `rullina/assets` and terrain geometry and checks in `rullina/map`. Use the source repository’s task ID for selection, e.g. `kvartal01/W-03`. After testing the asset in game, record the result and revision in the game’s Atlas. [Assets](https://github.com/rullina/assets/blob/main/README.md) · [Tavda Atlas](https://github.com/rullina/map#open-atlas)

Add decisions to JSON after owner confirmation. Preserve IDs, notes and sources. Assign permanent IDs to new entries. P0–P3 indicate importance. Atlas shows implementation status. Cite each constraint’s origin. Record reference assessments only as stated by the owner or clearly marked as project proposals. On a confirmed **Revoke** decision, remove the constraint card and its mentions from project documents. Preserve historical nodes and statuses.

<a id="файлы"></a>
## Files

- [data.py](data.py) defines tracks, tasks, actions and dependencies.
- [build.py](build.py) embeds map data into one offline HTML file and updates the standalone catalog files. The Atlas renderer lives in HTML.
- [live-mascots.webp](live-mascots.webp) stores SWARM IT portraits in an 8 × 4 grid. [live-mascots.json](live-mascots.json) follows the same order, left to right and top to bottom. The build embeds both. [SWARM IT revision](https://github.com/rullina/swarmitbrowser/tree/4dd3796143f08dcccec78a2eb51698b9e8090a6c/SwarmItBrowser)
- [frame.js](frame.js) captures `kvartal01-map.png` (menu → 203 and nearby tracks) and `kvartal01-map-all.png` (all tracks).

<a id="порядок-действий"></a>
## Update procedure

1. Run `git pull`. Branch from fresh `main` as `map/update-<date>`.
2. Collect evidence in this order.
   - Rebuild [Unity status](../unity/status.md) with `python3 tools/unity-status/build_status.py --refresh-prs` (requires `gh`).
   - Check merged, open and draft PRs with `gh api -X GET 'repos/rullina/kvartal01/pulls?state=all&per_page=100'`.
   - Review `kvartal-board-state` in the [board](../unity-board.html) and worker notes in issue #14.
   - Check tested and untested items in the PR description.
3. Edit [data.py](data.py) using the format below.
4. After map or catalog edits run `python3 docs/map/build.py` and `python3 docs/map/build.py --check`.
5. Update the `asof` date (“As of … 2026”) at the end of `data.py`. Rebuild and recheck after changing it.
6. Capture images with Node and Playwright. In Cloud use `export NODE_PATH=$(npm root -g)`.
   ```sh
   node docs/map/frame.js docs/map/kvartal01-map.png 220 -90 0.71
   node docs/map/frame.js docs/map/kvartal01-map-all.png 435 -95 0.30
   node docs/map/verify_design.cjs /tmp/atlas-preview
   node docs/map/verify_worlds.cjs /tmp/atlas-world-checks
   ```
   Inspect both PNGs. The map places labels on free sides of nodes. For a missing key label, check space around its node and adjust coordinates if needed.
7. Follow [AGENTS.md](../../AGENTS.md) and commit as `map: update map for <date>`. Open one map PR. Merge only after CI passes.

<a id="статусы-узлов"></a>
## Node statuses

| `st` | Map label | Use |
|---|---|---|
| `done` | Done | Verified at the required level. Unity work must have run in Unity and received acceptance. Godot references and documents also qualify. |
| `next` | Next step | Awaits the owner’s acceptance, secret or decision. Limit to two or three nodes. |
| `wip` | In progress | Intermediate result available. Check the journal separately for worker activity. |
| `after` | Merged | In `main`. Record passed checks and pending Unity checks. |
| `future` | Planned | Unstarted. |

Report honestly. Never mark Unity work `done` without running it in Unity. Assume Windows, GPU, FPS and headphone audio are untested unless verified. The owner decides the story. Dialogue in `SCENARIO.md` remains draft.

<a id="формат-данных"></a>
## Data format

In `data.py`, append to node list `N` with `node(...)`.

```python
node(id="u-new", fam="core", t="Short title", sub="U-12 · caption", st="after", ico="gun",
     size="key",            # Omit except on the family hub
     **{"from": ["c-player"]},   # Incoming map link
     a=-60, r=185,          # Optional angle and radius around the hub
     why="Purpose and scope.",
     ok="Verified.", no="Unverified.",
     pr=pr(48, 71))         # PR links
```

- Each track in `families` has one hub (`size="key"`) surrounded by other nodes. `rail: False` removes it from the top rail.
- Available `ico` values are `building folder door route systems check eye cloud pc car menu yard gun recoil reload sound sun person speech team wall glass chair spring gear film school lamp lock cube layers flame flag`.
- Add icons as `<symbol id="i-name" viewBox="0 0 40 40">` inside the HTML `<defs id="icons">` block.
- For hub criteria use `crit=[["text", 1, "hidden-node-id"], ...]`. A second element of `1` means complete.
- `build.py --check` rejects missing `from` targets.
- In the overview, `short` labels a family. Optionally add a large `i-hub-<family ID>` symbol. Otherwise the map uses the hub’s icon. List the main path in order in `DATA["route"]`. Each segment needs a `from` link.
- Each rim segment represents one task in its status color. The fraction counts `done` tasks, including the hub and hidden criteria with IDs. Skip `fork` options. Only a fully completed track gets green fill and a check mark. Orange marks the next step. The hub card shows its own status.

<a id="условия-старта-и-передача-в-чат"></a>
## Start conditions and chat handoff

In `data.py`, `branches` defines major forks. Center one to three tasks on each branch. `label` names it above the branch. `source` and `target` position nodes before and after the fork. Other nodes appear in track trees. `developmentPlan.work` holds analysis by node ID. The overview includes ordinary nodes even without analysis. Map status tracks project progress. Readiness applies only to the specified `action`.

- `needs` lists mandatory results from other tasks. An empty list means dependencies were checked and no external results are needed to start. Omit the field for unknown dependencies. `from` links give context only. Never infer work order from them.
- `result` identifies an available output of ongoing work, e.g. the F1 build. For completed nodes `st="done"` suffices. Set `acceptance` to the shared acceptance ID. Its requirements come from the same `needs` used for cards and pair comparisons.
- `assigned=True` marks delegated work. Put external requirements such as integration approval in `wait`. Either disables reassignment.
- `areas` defines assignment boundaries. Use consistent names and trailing slashes for directories. Include shared files, even documentation. Set `scene` for a shared scene. Leave `areas` empty if unknown. Comparison uses this snapshot without contacting GitHub.
- `check(...)` specifies a manual CourtyardNiva check without edits. Two such runs with different areas can use separate build copies. Never authorize parallel handoff for edits to the same scene, overlapping areas, result dependencies or incomplete data.

When a task changes or a report arrives, update its conditions, `ok`, `no` and source links. The build checks task references, duplicates and mandatory dependency cycles. Older snapshots with `gates` still load without turning their `parallel` list into recommendations.

<a id="история-миров"></a>
## World history

The [catalog](worlds.json) holds `schemaVersion`, one `currentWorldId`, `worlds` and explicit `transitions`. Each world has a permanent `id`, `title`, `repo` (`owner/repo`), `state`, coordinates `x`, `y` and `data`. `data: "current"` uses `data.py`. Other entries reference JSON snapshots in `worlds/`. Use verified information for `startedAt`, `endedAt` and `summary`. Format dates as `YYYY-MM-DD`.

<a id="смена-проекта-или-продолжение-ветки"></a>
### Change projects or continue a branch

1. Use a confirmed commit of the previous map. If preview statuses changed in the browser, reopen the committed HTML. Read statuses and criteria from `map-data`. Use the running layout for actual node and track coordinates `x`, `y`.
2. Create `worlds/<id>-<snapshot-date>.json` with `capturedAt`, `sourceCommit` (full SHA) and `data` for the confirmed snapshot date, source commit and complete map. Use exclusive creation (`wx` in Node.js or `x` in Python). Preserve earlier snapshots byte for byte.
3. Set the previous world to `archived` and name its snapshot in `data`. Add a world with `state: "active"`, `data: "current"` and set `currentWorldId` to its ID. Put approved project data in `data.py`. Snapshot each additional active branch. To resume, add a world with a new ID, retain the archive and record the link. Moving unfinished tasks requires a separate decision.
4. Specify `fromWorld`, `toWorld` and `kind` (`continuation` or `branch`). For confirmed transition points add `fromNode` and `toNode`. Explain with `date` and `note`. Link tasks as `kvartal01-map.html#atlas?worldId=<id>&nodeId=<node-id>`.
5. For an independent map add a world with its own snapshot and unused `x`, `y`. Keep existing world coordinates. The build checks sources against each world’s repository, actual route edges, snapshot paths and transition links.

Example transition for **test data**

```json
{
  "fromWorld": "test-a",
  "toWorld": "test-b",
  "kind": "continuation",
  "fromNode": "shared",
  "toNode": "shared"
}
```

To capture the actual layout, save `git show <full-SHA>:docs/map/kvartal01-map.html` to a temporary file. Open it with `?nointro#atlas?archive=1` in desktop Chromium. Wait for the map and run the following in that file’s console to obtain JSON for `data`. Each family takes its hub’s coordinates. Retain hidden criteria.

```js
const data = JSON.parse(document.querySelector('#map-data').textContent);
const { NB } = window.__map;
for (const node of data.nodes) ({ x: node.x, y: node.y } = NB[node.id]);
for (const family of data.families) {
  const members = data.nodes.filter(node => node.fam === family.id);
  const hub = members.find(node => NB[node.id].size !== 'task') || members[0];
  ({ x: family.x, y: family.y } = hub);
}
copy(JSON.stringify(data, null, 2));
```

Save only the map JSON in the snapshot. Run `python3 docs/map/build.py`, `python3 docs/map/build.py --check` and `node docs/map/verify_worlds.cjs /tmp/atlas-world-checks`. The test creates maps A, B and C in a temporary directory.

In «Все миры → История» search by name or repository for a hidden world and click «Вернуть на карту». This browser retains visibility, expansion, cameras and selected nodes. Git and the offline HTML store the catalog and snapshots. Drag in plain map JSON or an object containing `mapData` and embedded `atlasWorlds` for local import. Imported worlds remain in the current tab. «К текущему» returns to the working map.

<a id="что-не-трогать"></a>
## Protected renderer

Leave the HTML renderer untouched (everything between `<script>` and `</script>` except `map-data`). For a new map feature open a separate PR and recapture both images.

<a id="поддержка-3d-студии"></a>
## Maintain the 3D studio

The plan and cards use `data.py`. Rebuild HTML after editing status or text. A new `PLAN_LAYOUT` step prefixed `yard-`, `phys-` or `feel-` appears as a text label on its track. A model is optional. In `studio/scene.js`, `short` defines captions, `rows` positions labels relative to each row center and `portraits` selects card models. `PLAN_EDGES` connects checks to later stages.

Edit `studio/scene.html`, `studio/scene.css` and `studio/scene.js`. After geometry and lighting changes run these commands from the repository root with Blender 4.3.2 and Chromium with WebGL.

```sh
blender -b -t 2 --python-exit-code 1 -P docs/map/studio/models.py
node docs/map/studio/stills.cjs
```

To save the editable scene append `-- /path/Studio.blend` to the first command. Keep it outside Git. The second command captures stills via Playwright. Set `CHROME_BIN` to select the browser.

Run `python3 docs/map/build.py`, then `python3 docs/map/build.py --check`. The build embeds models and stills in the offline HTML. From disk verify hover labels, card opening and navigation to **Detailed diagram** and back.
