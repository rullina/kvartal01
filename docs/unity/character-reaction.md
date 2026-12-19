# Стенд реакций в общей сборке Win64

Распакуйте архив целиком и откройте PowerShell в каталоге с `Kvartal01.exe`.

| Команда | Что откроется |
|---|---|
| `.\Kvartal01.exe` | Двор PlayableSandbox из [#130](https://github.com/rullina/kvartal01/pull/130) |
| `.\Kvartal01.exe -kvReactionDemo` | Манекен из [#126](https://github.com/rullina/kvartal01/pull/126) |

На стенде серия начинается автоматически. Клавиши **1–3** меняют ракурс, **пробел** даёт толчок, **F** запускает падение, **R** очищает следы, **Enter** повторяет серию. Цветная метка на торсе следует за кожей. По разметке пола можно проследить положение второго следа.

Сцена, скрипты, GUID и проверки взяты из `c71099b`. Двор стоит первым в списке включённых сцен. Существующий обработчик в `ReactionDemo.Launch` загружает стенд по ключу. [Исходная проверка, кадры и происхождение материалов](https://github.com/rullina/kvartal01/blob/c71099b798033ab7e339e7c91ba4c38367cf5894/docs/unity/character-reaction.md).

## Автопроверки одного плеера

```powershell
.\Kvartal01.exe -kvSandboxCheck -logFile sandbox.log
.\Kvartal01.exe -kvReactionCheck -kvReactionOut capture -logFile reaction.log
```

Дождитесь выхода каждого процесса. Успешный прогон двора пишет `KV-SANDBOX PASS 2/2` в `sandbox.log`. Проверка стенда сохраняет три ракурса для девяти моментов, измерения в `capture/samples.csv` и итог `failures=0` в `capture/result.txt`.
