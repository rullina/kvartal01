<a id="update-the-project-map"></a>
<a id="как-обновить-карту-проекта"></a>
# Update the Atlas

The [Atlas](kvartal01-map.html) and [roadmap](../ROADMAP.md) are generated from [atlas.json](atlas.json). From any chat, ask “Update the Atlas in rullina/kvartal01”.

<a id="порядок-действий"></a>
## Update procedure

1. Change `atlas.json` in the same PR that changes what the game can do. Edit `systems` for state and problems, `phases` for tasks, `asks` for owner requests.
2. Verify every claim against the branch code or a named run. Use `game` only when the courtyard build has the whole feature, `demo` when only part or only a side demo, `code` when no build uses it. Set `updated` and `base`. Never write owner acceptance.
3. Task IDs are `P<phase>.<n>`. Never reuse or renumber an ID. Mark finished tasks `"state": "done"`.
4. Run `python3 docs/map/build.py`, then `python3 docs/map/build.py --check`. Commit data and generated files together. Never edit `kvartal01-map.html` or `ROADMAP.md` by hand.
5. After changing `atlas-template.html` or `ideas.json` also run `node docs/map/verify_design.cjs /tmp/atlas-preview` and inspect the screenshots.

`answered` lists journal codes whose old owner request is settled, each with the reason. Add one only on the owner’s answer.

<a id="атлас-live"></a>
## Atlas Live

Use [journal #203](https://github.com/rullina/kvartal01/issues/203) to check who owns a task. [Work now](kvartal01-map.html#work) summarizes `snapshot.json` from `atlas-live-data`. Its UTC timestamp is the reference time for the 48-hour window.

| Section | What appears |
|---|---|
| Asked of you | Outstanding owner requests updated within 48 hours, excluding withdrawn tasks and codes in `answered`. |
| In progress | Claims, active work, waits and blockers updated within 48 hours. A task awaiting the owner can appear in both sections. |
| Open pull requests | All open PRs in the snapshot, including drafts. |
| Recently finished | Up to nine recent deliveries or accepted results, even if older than 48 hours. Only the owner can accept a result. |

An older claim can disappear from this view while the worker still owns the task. Read the full journal before claiming work. For diagrams, handoffs and receipts, open the [archived team view](archive/atlas-2026-12-22.html#development?teamwork=1). The Russian labels in this guide identify its controls and the exact journal fields.

**Assign work.** Share an issue link or a handoff with the goal, materials, recommended model and effort. Give the worker a name in a separate message in the receiving chat. The worker reads [AGENTS.md](../../AGENTS.md#github-tasks) and records work when it starts.

**Respond.** Choose **Open record** to read the journal entry or reply in the worker’s chat. The card updates when the worker logs the next step. Delivery, merge and CI are separate facts.

<a id="отметки-агента"></a>
### Worker records

Post a separate plain-text comment in [journal #203](https://github.com/rullina/kvartal01/issues/203) for each state change. Omit quotes and Markdown. Put the code and event on line one, then one field per line. Use the owner-assigned name and real task data. Write task titles, updates and owner requests in English. Use the exact tokens below. The examples use a hypothetical #350.

The first line starts with `АТЛАС` (Atlas), then the work code and event. Field names are worker (`Имя исполнителя`), task (`Задача`), model (`Модель`), current step (`Сейчас`) and owner request (`От вас`).

```text
АТЛАС issue-350 ВЗЯЛ
Имя исполнителя: Гуслик 2
Задача: P1.4 · Check NPC physics
Модель: Sol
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

| English meaning | Journal token | When to post |
|---|---|---|
| Claim | ВЗЯЛ | Before work. Include the task title, first step and model recommended in the issue. |
| In progress | ДЕЛАЮ | On a stage change or after receiving a reply. Describe the current action. |
| Waiting for owner | ЖДУ | Before pausing for an owner reply. In `От вас`, state what to do and where to reply. Atlas also displays older questions from `Сейчас`. |
| Blocked | БЛОКЕР | For an external obstacle. Give the cause and what would unblock work. |
| Link PR | PR | After opening a PR. Add `PR: #351`. Linking preserves the phase and outstanding question. |
| Delivered | ГОТОВО | After delivery. Describe the result in `Сейчас`. For a release ZIP add its URL in `Пакет`. For a ZIP sent in chat put the filename and reason in `Сейчас`. Add `От вас` if the owner must check, decide or confirm anything. |
| Package link | ПАКЕТ | The owner [adds a link](#worker-delivery) to an existing delivery. |
| Received / Partly received / Not received | ПОЛУЧИЛ / ПОЛУЧИЛ ЧАСТЬ / НЕ ПОЛУЧИЛ | The lead [records completeness](#receive-results) separately for each delivery. |
| Handoff | ПЕРЕДАЮ | Use `Передача: Команда` to continue a diagram or `Передача: Задача` to transfer remaining work to a single chat. |
| Withdraw | СНЯЛ | Cancel work and free the task. |
| Accepted | ПРИНЯТО | Owner only, after reviewing the report. Use the same code and name. |

- Every event requires `Имя исполнителя`. Preserve spaces, digits and case. Limit names to 64 characters. Use only a name the owner gave directly in this chat. If missing, open the [required input field](../../AGENTS.md#chat-identity) before starting. `Модель` records the task recommendation, regardless of the actual worker.
- Keep the same code through all phases. Use `issue-NUMBER` for an issue, even after opening a PR. Name a roadmap task in the title (`Задача: P1.4 · …`). `Узел` is only for a node of the archived diagram: its team view drops a claim with a node it does not know. Keep idea IDs such as I-13 in the title. For legacy `Узел: I-13`, Atlas keeps a separate card keyed by work code or issue number. The archived panel and work log («Журнал работ») also show tasks without a node. Without an issue use a node ID, `pr-NUMBER` for an existing PR or a short Latin code such as `work-map-update` for a standalone assignment.
- Repeat the code and name in each comment. The title, node and recommendation persist from the claim. `Сейчас` is required for ДЕЛАЮ and БЛОКЕР. Use one line of up to 1024 characters, or 240 for receipts. Limit `От вас` to one line of 240 characters. Repeat outstanding requests on each new ЖДУ or ГОТОВО. A PR record retains the open request. Never publish chat contents, personal links or keys.
- Read the entire journal before starting and after posting. Only OWNER, MEMBER and COLLABORATOR count. If the task or area is taken, pause and notify the owner. The first valid claim stands. The journal cannot lock files. If posting fails, tell the owner the status did not update.
- Report receipt, CI success and merge do not grant acceptance. A roadmap phase closes only after the owner accepts its exit check. For an investigation of unknown dependencies, use СНЯЛ after agreement. GitHub cannot distinguish the owner from an agent sharing the account. Never post ПРИНЯТО for the owner.

<a id="передача-работы-и-связанные-задачи"></a>
### Hand off work and link tasks

For a diagram, append `#development?team=CODE` to the [archived Atlas](archive/atlas-2026-12-22.html) URL. Replace `CODE` with the team code.

**Handoff identity.** Transfer work only to another chat with a different owner-assigned name. Sharing a GitHub login is fine. Atlas can reject a repeated name, but only the participants can verify that the chat changed. To resume in the same chat after a pause, use `ДЕЛАЮ`.

**Diagram controls.** The owner names the recipient in the receiving chat.

| Action | Archived label |
|---|---|
| Open the full issue | Открыть промпт |
| Copy a short task or handoff message for another chat | Копировать задачу or Копировать передачу |
| Open the handoff materials | Открыть хендофф |
| Identify the sender | Прошлый исполнитель |

**Files.** List each file's purpose, exact version and permanent accessible link in the issue or handoff. Include SHA-256 for archives and extraction order when relevant. Pin source to a Git commit. For restricted files, grant the recipient access through the storage service or explain how to request it. A local chat path alone cannot transfer a file. Verify links and access before handoff. Identify unavailable files and explain how to recover or obtain them.

**Task links.** For one task, use an ordinary `ВЗЯЛ`. To show existing related issues, include all current links together in `ВЗЯЛ` or `ДЕЛАЮ`, one per line, for example `Поток: #350 | Sol High | Build verification`. If needed, add the full SHA in `База` and expected result in `Итог`. Each link needs a real issue number. Choosing a model alone creates no diagram.

**Team handoff.** To continue the whole diagram, post `ПЕРЕДАЮ` with `Передача: Команда`, an accessible URL in `Хендофф` and remaining work in `Сейчас`. The differently named recipient posts a normal `ВЗЯЛ` under the same code without a role. Links, PRs and previous receipts carry over. Before the recipient claims the work, the sender can cancel the transfer with `ДЕЛАЮ`.

**Single-task handoff.** If one chat can finish the build, verification or other remaining work, use `ПЕРЕДАЮ` with `Передача: Задача` and a handoff URL. This closes the diagram. The archived work log («Журнал работ») retains the code, PR and handoff link. The new worker posts `ВЗЯЛ` with the same code, their own name and the next step. Legacy `ПЕРЕДАЮ` records without `Передача` also close the diagram if all tasks already have a `ПОЛУЧИЛ` record.

<a id="короткие-сообщения-между-чатами"></a>
### Short messages between chats

Send the short Atlas block. Keep full instructions, materials, versions and checks at its links. Explain the block to the owner on request. Use the `От вас` field to tell the owner what to do in plain language.

| Code | Recipient action |
|---|---|
| Task (`АТЛАС/ЗАДАЧА`) | Open the issue and diagram. Verify access and the base SHA. If free, claim with `ВЗЯЛ` under the name the owner gave you directly in this chat. [Deliver the package](#worker-delivery) and post `ГОТОВО`. |
| Handoff (`АТЛАС/ПЕРЕДАЧА`) | Read the handoff and latest journal. Verify access to the materials and get your name directly from the owner. If the handoff remains open, post a normal `ВЗЯЛ` under the same code. |
| Summary (`АТЛАС/СВОДКА`) | Open the diagram and relevant records. Check deliveries, archives and the base SHA. [Record completeness](#receive-results) for your team. |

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

In the archived team view, the lead opens the result archive («Архив результата») on the task card or copies the summary («Копировать сводку»). For open deliveries and requests Atlas copies task numbers, statuses and links. For chat delivery the summary links to the delivery entry. Fully received tasks drop out of the list.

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

Card, button and counter names below belong to the [archived team view](archive/atlas-2026-12-22.html).

For actual file transfers, check the delivery entry in [journal #203](https://github.com/rullina/kvartal01/issues/203). A suggestion to continue in another chat alone creates no expected delivery.

For each new ГОТОВО or ПАКЕТ open the `Пакет` link, download the ZIP and compare its SHA-256 with `Сейчас`. If direct download fails, use `gh release download TAG -R rullina/assets --pattern NAME.zip` with repository access. Extract the archive, check completeness and record receipt. If upload failed and the ZIP remains in the worker’s chat, give the owner the archive name and task number for manual transfer. Stop polling once all expected deliveries have been processed or the team stops.

In Teams («Команды»), each task card shows the worker, status and lead’s reply. «Результат передан» means the worker posted ГОТОВО. Until the coordinator responds, receipt remains unconfirmed («Получение не подтверждено»). The top summary counts received packages. The bottom count tracks deliveries. Click a response about missing materials to open its #203 entry.

After each delivery the lead checks access to the commit, files and measurements against the assignment. Post one #203 comment per stream. Put the **team code** on line one and the **worker’s issue number** from the roster in `Результат`. Omit the role, stream list and PR.

```text
АТЛАС work-demo ПОЛУЧИЛ ЧАСТЬ
Имя исполнителя: Маяк
Результат: #350
Сейчас: I opened the commit and report. The raw measurements are missing.
От вас: Send the CSV archive for #350 to the chat with Маяк.
```

If only the delivery entry is accessible, use НЕ ПОЛУЧИЛ with the same fields. Both incomplete states require `От вас`. List missing files or permissions and name the recipient. Keep personal links out of the journal. The archived owner request list («От вас») also shows the request.

When the missing materials arrive, verify versions and post a new entry. Use this format once everything is accessible.

```text
АТЛАС work-demo ПОЛУЧИЛ
Имя исполнителя: Маяк
Результат: #350
Сейчас: I opened the commit, report and CSV. I verified the versions and checksums.
```

- The lead’s latest receipt replaces the earlier request for that delivery. For partial receipt repeat all outstanding owner actions in `От вас`.
- **ПОЛУЧИЛ frees the worker.** Omit `От вас`. Verify the task disappears from the diagram, «От вас», the work log («Журнал работ») and the archived Atlas Live panel. The diagram retains the total. History stays in #203. Track remaining manual checks and requests under the main task code.
- Only the current lead’s response after ГОТОВО for a task on the diagram counts. Routine updates, PR links and handoffs preserve the response and reviewer name. On team transfer the successor checks access and updates the response if completeness changes.
- A new delivery, resumed work, base change or removal of a stream resets prior confirmation. Replacing a package link after full receipt reopens verification. Removing the diagram stops its confirmations from hiding deliveries. Worker name and status persist. The plan distinguishes receipt from acceptance. Receipt establishes neither passing checks, integration nor acceptance. Only the owner posts ПРИНЯТО.

<a id="обновления-и-публикация"></a>
### Updates and publication

- GitHub Pages serves `index.html` from `gh-pages`. To publish, copy the built `kvartal01-map.html` to `index.html` in that worktree, copy `ideas.html` and `archive/` beside it, keep `.nojekyll`, commit and push. Pages must be enabled in repository settings.
- The `Atlas Live snapshot` workflow runs every 10 minutes, on #203 comment changes and on manual dispatch. It publishes only changed data. Journal and PR updates need no page publication.
- Open the page from disk. **Work now** needs network access. Offline, the page uses system fonts if web fonts are unavailable.

<a id="отдельный-каталог"></a>
## Standalone catalog

Build [Design](ideas.html) separately from [ideas.json](ideas.json) and [design-template.html](design-template.html). The Atlas only links to it. [GitHub edition](ideas.md) · [P0 ideas](ideas.html#zamysel/P0)

For existing cards TXT includes only changed fields. To move local edits to the standalone catalog download JSON via **My decisions → Back up decisions** and open it via **Restore backup** in the new file. Matching edits come from the backup. Other values come from current edits and the new catalog. v2 backups still load.

Atlas links to selection and test stands in `rullina/assets` and terrain geometry and checks in `rullina/map`. Use the source repository’s task ID for selection, e.g. `kvartal01/W-03`. After testing the asset in game, record the result and revision in `atlas.json`. [Assets](https://github.com/rullina/assets/blob/main/README.md) · [Tavda Atlas](https://github.com/rullina/map#open-atlas)

Add decisions to JSON after owner confirmation. Preserve IDs, notes and sources. Assign permanent IDs to new entries. P0–P3 indicate importance. The Atlas shows implementation status. Cite each constraint’s origin. Record reference assessments only as stated by the owner or clearly marked as project proposals. On a confirmed **Revoke** decision, remove the constraint card and its mentions from project documents. Preserve history.

<a id="файлы"></a>
## Files

- [atlas.json](atlas.json): goal, asks, playable demos, phases, systems, rules, map handoff.
- [atlas-template.html](atlas-template.html): page layout and journal summary.
- [media](media): game frames and phase pictures embedded into the page. [Credits](../../credits/atlas-live.md).
- Mind map fields in `atlas.json`: phase `picture`; task `short` (map label), `you` (owner action), `fork` (question and options).
- Each scene splits into one small model per task: [media/icons](media/icons)`/TASK_ID.webp`, rendered by [icons.py](icons.py). A new task needs its model there.
- The map is its own full-screen page: wheel zooms, drag moves. Other header links open the text pages.
- One mind map, no nested views: every phase scene and task is on screen. Phase `callouts` (`anchor`, `tasks`; each task once) light the scene part a task comes from on hover. Anchors are dot positions in [media/anchors.json](media/anchors.json), written by [scenes.py](scenes.py), which renders the scenes.
- [build.py](build.py): validates and generates the Atlas, [roadmap](../ROADMAP.md) and Design catalog.
- [verify_design.cjs](verify_design.cjs): desktop browser checks.
- [live_snapshot.py](live_snapshot.py): journal, PR and CI snapshot.
- [archive/](archive/atlas-2026-12-22.html): previous Atlas, frozen. Never edit it.

<a id="план-разработки"></a><a id="development-plan"></a>
<a id="для-зрителя"></a><a id="for-viewers"></a>
<a id="лаборатория-физики"></a><a id="physics-lab"></a>
<a id="для-разработчика"></a><a id="for-developers"></a>
<a id="полная-карта-и-локальные-назначения"></a><a id="full-map-and-local-assignments"></a>
<a id="статусы-узлов"></a><a id="node-statuses"></a>
<a id="формат-данных"></a><a id="data-format"></a>
<a id="условия-старта-и-передача-в-чат"></a><a id="start-conditions-and-chat-handoff"></a>
<a id="история-миров"></a><a id="world-history"></a>
<a id="смена-проекта-или-продолжение-ветки"></a><a id="change-projects-or-continue-a-branch"></a>
<a id="что-не-трогать"></a><a id="protected-renderer"></a>
<a id="поддержка-3d-студии"></a><a id="maintain-the-3d-studio"></a>

## Previous Atlas

Older links to the development plan, local assignments, map data, world history and 3D studio refer to the [archived Atlas](archive/atlas-2026-12-22.html). Read the [previous guide](https://github.com/rullina/kvartal01/blob/4bad97cab37ccbb7d11bcb0deda142777e82e751/docs/map/UPDATE.md#development-plan) for historical context. Leave the archive unchanged. For current work follow the [update procedure](#update-procedure).
