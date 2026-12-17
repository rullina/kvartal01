# URP или HDRP для Unity 6000.3 · исследование от 17.12.2026

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Закрывает шаг 2 этапа 1 из [ROADMAP.md](../ROADMAP.md). Это предложение, решает владелец. Метки: **[док]** сверено с документацией Unity, **[форум]** сообщение на форуме Unity (слабый источник), **[моё]** вывод или знание без ссылки, проверять. Unity, Windows и RTX 3060 здесь не запускались: ни одной цифры FPS на нашем железе нет.

## Главное

1. **Текущий срез 203 сидит на Built-in, а не на URP/HDRP** [моё, по `tools/unity203` в ветке `origin/unity/room203`]: `Room.shader` и `Glass.shader` написаны как CGPROGRAM и `surface surf Standard`, в `Packages/manifest.json` нет ни одного пакета SRP. Built-in в 6.5 помечен устаревшим и уйдёт в Unity 7, поэтому мигрировать придётся в любом случае, а замеры 203 на Built-in не отвечают на вопрос «URP или HDRP».
2. **HDRP в режиме поддержки** [док]: Unity пишет, что новых функций для HDRP не планируется, только стабильность и критические ошибки. В Unity 7 HDRP объявят устаревшим, держать будут до конца первого LTS Unity 7 (оценка конец 2027), потом удалят. Поддержка до конца 2029 (2030 с Enterprise). Развитие идёт только в URP.
3. **Рекомендация: URP, Forward+, Unity 6.7 LTS** (вышла 9.12.2026), если эксперимент ниже не покажет, что HDRP выигрывает по картинке явно и держит бюджет. Это расходится с предложением «HDRP» в ROADMAP, там оно было сделано до сверки со стратегией Unity на 2026. Версию редактора стоит поднять с 6000.3.30f1 на 6.7 LTS: в 6.3 у URP нет SSR, GTAO и динамической GI (см. таблицу), они появились в 6.7. Проект ещё мал, переход сейчас дешёвый.
4. HDRP остаётся честным кандидатом именно по картинке «из коробки»: объёмный туман, SSR, SSGI, контактные тени, SSS для кожи, ткань и волосы, вода. Но это путь с известным концом, а перенос HDRP→URP Unity обещает упростить лишь к концу 2027.

## Сравнение

| Критерий | URP | HDRP |
|---|---|---|
| Статус | Главная инвестиция Unity, единственный конвейер Unity 7 [док: [стратегия](https://unity.com/topics/render-pipelines-strategy-for-2026), [путь к единому конвейеру](https://discussions.unity.com/t/the-path-to-a-single-render-pipeline-in-unity-7/1737908)] | Поддержка без новых функций, удаление после первого LTS Unity 7 |
| Освещение | 6.3: базовый PBR, запечённый свет и пробы. Динамической GI нет (Enlighten прекращён после Unity 6). 6.7: Surface Cache GI без запекания, SSR, GTAO, DLSS 4.5 [док: [Unity 6.7 LTS](https://unity.com/blog/unity-6.7-lts-is-now-available), [80.lv](https://80.lv/articles/unity-6-7-lts-is-out-now-with-real-time-bounce-lighting-without-baking), [путь](https://discussions.unity.com/t/the-path-to-a-single-render-pipeline-in-unity-7/1737908)]. Зрелость 6.7-функций не проверена | Физические единицы света, SSGI, APV, IES, прямоугольные и трубчатые лампы [док: [HDRP 17.3](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.3/manual/HDRP-Features.html)] |
| Тени | Каскады, мягкие края. Нет контактных теней и смешивания каскадов | PCF/PCSS, контактные и микротени, смешивание каскадов, кэш теней, тени от прямоугольных ламп [док: [сравнение 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/render-pipelines/choose-a-render-pipeline/feature-comparison)] |
| Отражения | Пробы. SSR нет (6.3), есть в 6.7. Планарных нет | SSR, планарные пробы, SSR-преломление [док: сравнение 6.3] |
| Объёмный туман | Только экспоненциальный и линейный. Объёмный (volumetric) обещан в 7.x (2027) [док: путь]. До этого: Fullscreen Pass своими руками или пакет с Asset Store [моё] | Объёмный туман, локальные объёмы, объёмные облака [док: сравнение 6.3] |
| Кожа, ткань, волосы, глаза | Только базовый PBR и clear coat | SSS, анизотропия, ткань, волосы, глаза [док: сравнение 6.3] |
| Декали | Только на непрозрачных | На непрозрачных и прозрачных [док: сравнение 6.3] |
| Огни в кадре | Forward+: 256 на камеру, без лимита на объект. Forward: 1 направленный + до 8 на объект | Без лимита на объект, 63 на тайл/кластер [док: сравнение 6.3] |
| Апскейл | STP, FSR 1; DLSS в 6.7 | DLSS, STP, FSR 1 и 2 |
| Стоимость на RTX 3060 | Измерений нет. Форум: пустая сцена 2080 Ti, около 0,5 мс против 2 мс у HDRP [форум: [тема](https://discussions.unity.com/t/fps-comparison-for-built-in-urp-hdrp/944587)]. HDRP имеет более высокую базовую цену, на реальной сцене разница нужна из замера | Отчёт о росте нагрузки render thread в HDRP при переходе 6.2→6.3 (3,3→6,0 мс), без ответа Unity [форум: [тема](https://discussions.unity.com/t/hdrp-performance-regression-after-upgrading-from-unity-6-2-to-6-3/1691742)] |
| GPU Resident Drawer | Есть, требует Forward+, SRP Batcher, compute shaders, Mesh Renderer [док: [GRD 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/reduce-rendering-work-on-cpu/gpu-resident-drawer)] | В найденной документации 6.3 описан только для URP, для HDRP не подтверждено |
| Shader Graph | Да, шаблоны, свой свет через Unlit, Terrain | Да, Lit/StackLit/Fabric и др. [док: [Unity 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/whats-new/unity63.md)] |
| Платформы | Все | Windows/консоли. Нам хватает |
| Исходники | C#, GitHub, расширяемый | C#, GitHub, сложнее расширять [док: [выбор конвейера](https://docs.unity.com/en-us/engine/6000.3/manual/render-pipelines/choose-a-render-pipeline/pipeline)] |

## Cloth и PhysX

Компонент Cloth работает только вместе с Skinned Mesh Renderer, одностороннее взаимодействие, коллайдеры только сфера и капсула, самоколлизия по вершинам [док: [Cloth](https://docs.unity.com/en-us/engine/6000.6/manual/physics-section/physics-overview/class-cloth.md)]. В описании нет привязки к конвейеру, поэтому он одинаков в URP и HDRP [моё, подтвердить пилотом]. Разница в ткани только во внешнем виде: HDRP имеет шейдер Fabric, в URP делается через Shader Graph. PhysX-инструменты (WheelCollider, ragdoll, физматериалы) к рендеру не привязаны. Сторонние пакеты ткани (Obi и др.) перед покупкой проверить на поддержку выбранного конвейера [моё].

## Перенос из Godot

- **Материалы StandardMaterial3D** [моё]: albedo, roughness, metallic, normal, emission ложятся и в URP Lit, и в HDRP Lit. Различие в упаковке: Unity использует гладкость (1 − roughness), в HDRP отдельная Mask Map (R металл, G AO, B маска деталей, A гладкость), в URP гладкость в альфе металл-карты или альфе альбедо. Нужен один скрипт-упаковщик. Наши текстуры `assets/env/tex/*_albedo_rough.png` хранят roughness в альфе, её придётся инвертировать. Отдельно: `Room.shader` в 203 переключает режимы материала (штукатурка, плитка, штора) по `_Mode`, его придётся переписать в Shader Graph целиком.
- **`assets/env/*.gdshader`** (445 строк в 9 файлах, всё переписывается руками, автоконвертера нет):
  - `ground`, `stadium`, `city_body.gdshaderinc`: мировая проекция PBR-текстур, лужи, круги от капель (`k_ripples` в `common.gdshaderinc`), мокрый блеск, `INSTANCE_CUSTOM` для окон. Shader Graph + MaterialPropertyBlock или GPU-инстансинг. Работает в обоих конвейерах.
  - `foliage`, `leafcard`: ветер в вершинах, backlight, alpha cut. Shader Graph, у HDRP есть «транслюцентность», в URP приблизительно.
  - `glass`: металличность 0,7, свечение окон ночью. Тривиально.
  - `beam`: аддитивные «запечённые» лучи света по глубине, `fog_disabled`. Нужна Depth Texture, работает в обоих. Это наш обходной путь вместо объёмного тумана, в URP до 2027 он остаётся основным.
  - `sky`: процедурное небо + два HDRI по времени суток. В URP это свой Skybox-материал; в HDRP стандартные HDRI/физическое небо проще, но свой цикл суток всё равно писать [моё, не проверено].
- **Свет**: в Godot у нас точечные лампы с энергией (в 203 их две плюс окна). В HDRP придётся пересчитать в люмены и настроить экспозицию, в URP интенсивность ближе к Godot. Это одно из главных скрытых трудозатрат HDRP [моё].
- **Дождь и ночь**: частицы дождя через VFX Graph или Particle System в обоих [моё]. В HDRP ночь и туман проще (экспозиция, объёмный туман), в URP ночь держится на запечённом свете, эмиссии окон, лучах `beam` и Bloom.
- **GPU Resident Drawer** нужен для кварталов с тысячами одинаковых коробок (`city`, деревья MultiMesh). Для 203 мало что даст.

## Зависимости и риск последующей миграции

- Пакеты: URP: `com.unity.render-pipelines.universal` + Shader Graph + core; HDRP: `…high-definition` + core + config. Оба в одном проекте использовать нельзя [док: выбор конвейера].
- Материалы, свет и Volume-профили между URP и HDRP несовместимы, шейдеры Shader Graph переносятся частично, кастомные HLSL нет. Чем больше своих шейдеров и настроек освещения, тем дороже смена. Поэтому решать сейчас, пока шейдеров ещё нет.
- Риск URP: нужные картинке функции (SSR, GTAO, GI) появились только в 6.7 и могут оказаться сырыми; объёмный туман ещё не вышел.
- Риск HDRP: конец жизни в Unity 7 и выход игры из «горячего» пути обновлений; проверенный переход HDRP→URP обещан к концу 2027 [док: путь].
- Наш горизонт: игра личная и ей достаточно версии, которая работает. Удалять HDRP начнут не раньше конца 2027 + поддержка до 2029. Если проект ближайшие 1–2 года живёт на одной версии редактора, риск HDRP умеренный.

## Эксперимент на кабинете 203 (1–2 дня на вариант)

Основа: `tools/unity203` из `origin/unity/room203` (импорт `slice.json`/`mesh.bin`, Run203.ps1, камеры из `reference/`). Ветки `unity/room203-urp`, `unity/room203-hdrp`.

1. **Варианты**: B) URP на 6000.3.30f1 (Forward+, GRD); C) URP на 6.7 LTS (GTAO, SSR, Surface Cache GI); D) HDRP на 6000.3.30f1. A) Built-in оставить только как точку отсчёта.
2. **Порт**: заменить в `SliceImport.cs` `Shader.Find("Kvartal/Room"/"Kvartal/Glass")` на материалы из Shader Graph (режимы штукатурка, плитка с `Finishes203`, штора, стекло, подпись доски); пакет конвертера материалов не годится для `Kvartal/Room`, только для Standard. Свет: 2 точечных лампы + эмиссия окон, HDRP в люменах.
3. **Сцены** (одни и те же камеры 62,205° из `reference`): (а) штатный ракурс и обзор двери; (б) ночь: свет выключен в классе, горит коридор, туман, дождь за окном; (в) нагрузка: 30 сидячих персонажей с Skinned Mesh, шторы на Cloth, вид через коридор. Разрешения 1920×1080 и 2560×1440, нативно и с апскейлом.
4. **Метрики** (60 с по фиксированному пути, Release-сборка Win64, RTX 3060, DX12 и DX11/Vulkan):
   - медиана и 99-й процентиль кадра в мс (CPU и GPU раздельно: Frame Timing Manager, Unity Profiler, PresentMon); VRAM; draw calls и SetPass;
   - время импорта и сборки, размер сборки, число вариантов шейдеров;
   - трудозатраты порта в часах и число правок вне шейдеров;
   - картинка: пары с Godot-кадрами `reference/room_203*.png`; слепая оценка владельца 1–5 по пунктам: мягкие и контактные тени, отражение на линолеуме и стекле, свет в коридоре через дверь, ночное окно, читаемость материалов.
5. **Правило решения**:
   - Бюджет: 99-й процентиль не больше 16,6 мс при 1440p в сцене (в), и медиана не выше 10 мс при 1080p в сцене (а): запас на всю школу и 74 человека.
   - HDRP выбираем, только если в слепой оценке выигрывает минимум на 1 балл по большинству пунктов, укладывается в бюджет и добавляет не больше 3–4 мс к лучшему URP.
   - Если URP на 6.7 держит бюджет и отстаёт по картинке не больше чем на 0,5 балла: URP.
   - Если URP 6.7 нестабилен (SSR/GTAO/GI дают артефакты на стене, стекле, двери): URP 6.3 с запечённым светом и пробами как запасной путь, туман через `beam` и Fullscreen Pass.
6. **Что записать**: результаты в `tools/unity203/RESULTS.md`, статус в `docs/unity-board.html` (`kvartal-board-state`), как велит AGENTS.md. Не проверено без ПК владельца: всё из пп. 3–5.

## Источники

[Стратегия конвейеров на 2026](https://unity.com/topics/render-pipelines-strategy-for-2026) · [Путь к единому конвейеру в Unity 7](https://discussions.unity.com/t/the-path-to-a-single-render-pipeline-in-unity-7/1737908) · [Сравнение конвейеров, 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/render-pipelines/choose-a-render-pipeline/feature-comparison) · [Выбор конвейера, 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/render-pipelines/choose-a-render-pipeline/pipeline) · [Что нового в 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/whats-new/unity63.md) · [GPU Resident Drawer, 6.3](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/reduce-rendering-work-on-cpu/gpu-resident-drawer) · [HDRP 17.3 функции](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.3/manual/HDRP-Features.html) · [URP SSR (превью)](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494) · [URP GTAO (превью)](https://discussions.unity.com/t/preview-of-urp-ground-truth-ambient-occlusion-gtao/1724061/1) · [Unity 6.7 LTS](https://unity.com/blog/unity-6.7-lts-is-now-available) · [Cloth](https://docs.unity.com/en-us/engine/6000.6/manual/physics-section/physics-overview/class-cloth.md)
