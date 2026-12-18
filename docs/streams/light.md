# Свет

**Статус:** в работе

- **Цикл теперь «день → вечер»** (k = 0 день, 0.68 золотой час, 1 вечерние сумерки), а не «ночь → утро». Профиль — ресурс `scripts/light/day_evening_cycle.gd` (ключевые кадры, старт `start_time`, длительность `transition_minutes` = 6 мин, пороги фонарей). `sky_cycle.gd` берёт из него солнце, небо, туман, ambient, экспозицию; уличные фонари днём выключены, к вечеру включаются каскадно (`lamp_on_min..lamp_on_max`) и разгораются плавно; прожекторы стадиона днём на 25%, к вечеру на 100%. Дождь днём слабый (0.35), к вечеру 0.75; `sky.rain_k` читает звук дождя в `game.gd`.
- `look` в `sky_cycle.gd` теперь задаёт дневные значения (fog_mul, vfog, contrast…), к вечеру они смешиваются с ключевыми кадрами. Флаг `--old` в `look.tscn` больше не даёт кадры «до сборки 21».
- Запечённые лучи: `scripts/light/beams.gd` + `assets/env/beam.gdshader`. Лучи сделаны прозрачными и мягкими по краям: в шейдере `alpha`, `density`, `edge_fade`, `edge_pow` ≥ 2.4, `ALPHA` выводится отдельно. `LightBeams` — `Resource` с `@export`-параметрами (`beam_alpha`, `beam_density`, пиковые мощности по типам).
- Тест-стенд: `tests/look.tscn` (`--ks --views --old --school --nobeams --set=key:val`).
- Не проверено: реальная видеокарта и Windows.

**Следующий шаг:** сравнить класс и коридор до и после (`--school --views=9,10 --ks=0,1`), проверить засветку у окон.

## Материалы URP (U-20…U-22)

- Пакет Gemini 2 за шаги 1–6 включает 15 шейдеров для окружения, школы и экранного эффекта, таблицу материалов и проход DepthNormals для SSAO. [Коммит пакета](https://github.com/rullina/kvartal01/commit/036558a08a717276f896150780476f2dee912f85) · [Таблица параметров](../unity/env-shaders.md).
- Linux: glslang с заглушкой URP — 107 стадий, сверка Godot ↔ URP — 15 из 15, .NET 8 — 49 тестов World в обычном прогоне и 40 AdapterCheck. На свежей выгрузке сопоставлены 30 из 30 шейдерных материалов. FullExportTests ждёт 168 мешей при фактических 169 и падает так же на main.
- Следующий шаг на ПК — импорт полной выгрузки в Unity 6 URP, проверка Forward+, SSAO, Opaque Texture, визуального паритета и FPS.

## Дневной свет в PlayableSandbox (I-02, I-04)

- Материалы двора, дневное небо и геометрия деревьев перенесены в игровую сцену из `ce756f1` в rullina/kvartal01. [Исходная ветка](https://github.com/rullina/kvartal01/commit/ce756f1af385bab8b4df14ac540785d523c734f0)
- Win64 на Windows Server 2022 прошёл проверку движения, паузы, стекла и сброса. Кадры подтверждают целое окно, разбитие и восстановление. [Прогон Windows](https://github.com/rullina/kvartal01/actions/runs/50293197517)
- На интеграционной ревизии `dd2ecd2` тот же сценарий прошёл прямой запуск, два игровых прохода и разбитие с восстановлением окна через ввод Windows. Проверка корректирует наведение по видимому стеклу. [ZIP Win64](https://github.com/rullina/kvartal01/actions/runs/50293620594/artifacts/17223574976) · [Журналы и кадры](https://github.com/rullina/kvartal01/actions/runs/50295202357/artifacts/17226512670) · [PR #136](https://github.com/rullina/kvartal01/pull/136)
