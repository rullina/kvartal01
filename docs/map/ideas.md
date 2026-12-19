# Замысел · Квартал 01

Идеи по [Godot-исходникам 306f887](https://github.com/rullina/kvartal01/tree/306f8876292e67c30eadc08cc65a255c08264e1c); аудит ограничений и ориентиров: [75329ad](https://github.com/rullina/kvartal01/tree/75329ad3aea627d50a84d4cbb30804b4a6bc52b9). Дата: 2026-12-19.

Каталог объединяет исходные идеи, подтверждённые ориентиры владельца и план вех песочницы.

[Мастер-промпт](../unity/MASTER-PROMPT.md) · [Интерактивный Замысел](kvartal01-map.html#zamysel) · [Атлас](kvartal01-map.html) · [Объявление #118](https://github.com/rullina/kvartal01/issues/118)

Решения владельца: оставить / отложить / убрать. **Приоритет и решение владельца указаны отдельно.** Запрос на пересмотр ограничения сохраняется в карточке. После подтверждения отмены карточка удаляется из каталога. Для изменения отправь ID и решение в #118; локальные пожелания не попадают в репозиторий сами.

## Идеи (29)

### I-01 · Район и архитектура
**Мир и обстановка · P0 · Отложить/пересмотреть**

- Смысл: Знакомая планировка района, двора и здания; сохраняем узнаваемость, а не процедурный генератор Godot.
- Подход: Переиспользовать контент · След в исходниках
- Unity: Взять координаты, готовые меши и экспорт, собрать сцены/префабы Unity.
- Приёмка: В браузере кадров виден узнаваемый квартал; игровые проходы доступны.
- Заметка владельца: Я позже загружу карту. Над ней работает гемини · 18.12: карта Тавды ведётся в rullina/map, перенесём позже, пока не трогаем
- Источники: [scripts/district/blocks_data.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/district/blocks_data.gd), [scripts/district/district.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/district/district.gd), [tools/unity-export/district/export_geometry.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/tools/unity-export/district/export_geometry.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-02 · Модели, материалы и текстуры
**Мир и обстановка · P0 · Оставить**

- Смысл: Мир выглядит настоящим: фасады, интерьер, рельеф, мебель и покрытия.
- Подход: Переиспользовать контент · След в исходниках
- Unity: Переиспользовать FBX/OBJ/GLB и PBR-карты; материалы настроить под URP. Сравнить с лучшими доступными пакетами.
- Приёмка: Крупные и средние планы без розовых материалов, неверного масштаба и растянутых текстур.
- Источники: [assets/env/props](https://github.com/rullina/kvartal01/tree/306f8876292e67c30eadc08cc65a255c08264e1c/assets/env/props), [assets/env/tex](https://github.com/rullina/kvartal01/tree/306f8876292e67c30eadc08cc65a255c08264e1c/assets/env/tex), [docs/streams/map.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/map.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-03 · Качественная модель Нивы
**Мир и обстановка · P0 · Оставить**

- Смысл: Узнаваемая машина с салоном, окнами и читаемыми приборами.
- Подход: Переиспользовать контент · След в исходниках
- Unity: Оценить имеющийся GLB и альтернативы; импортировать раздельные части и материалы, при необходимости заменить с согласованием.
- Приёмка: Машина видна снаружи и из салона; приборы и окна читаются.
- Источники: [assets/vehicles/niva/niva_v2.glb](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/assets/vehicles/niva/niva_v2.glb), [scripts/vehicles/drive/cabin.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/drive/cabin.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-04 · Свет и визуальное качество
**Мир и обстановка · P0 · Оставить**

- Смысл: Свет, материалы, небо и тени дают хорошую картинку без переноса чужих шейдеров.
- Подход: Реализовать нативно · След в исходниках
- Unity: Unity URP / Volume / освещение / туман; повторно использовать HDRI и карты, если подходят.
- Приёмка: В реальном Win64 цветной контрастный кадр без чёрного/розового экрана, видно сцену и объекты.
- Источники: [scripts/district/sky_cycle.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/district/sky_cycle.gd), [scripts/light/beams.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/light/beams.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-05 · Управление и камера от первого лица
**Взаимодействие · P0 · Оставить**

- Смысл: Управление ощущается отзывчиво; игрок проходит двери и лестницы без застреваний.
- Подход: Реализовать нативно · След в исходниках
- Unity: Unity CharacterController или проверенный FPS-контроллер, не копировать значения автоматически.
- Приёмка: Ходьба, поворот, бег, присед, проход по тестовой комнате; отзывчивый ввод.
- Источники: [scripts/player.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/player.gd), [docs/fps-rules.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/fps-rules.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-06 · Управляемая Нива и смена камеры
**Взаимодействие · P0 · Оставить**

- Смысл: Не просто модель: игрок садится в машину, едет, останавливается и выходит.
- Подход: Реализовать нативно · След в исходниках
- Unity: Нативная физика автомобиля, Rigidbody/подходящий контроллер; повторно использовать пригодную логику только после проверки.
- Приёмка: Игрок по своему выбору выходит из «Школы», садится в припаркованную Ниву, уезжает, останавливается и снова выходит.
- Источники: [scripts/vehicles/drive/chassis.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/drive/chassis.gd), [scripts/vehicles/drive/seat.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/drive/seat.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-07 · Разбиваемая стена
**Физика окружения · P0 · Оставить**

- Смысл: От удара стена меняется, крупные обломки движутся и оседают.
- Подход: Реализовать нативно · След в исходниках
- Unity: Использовать разрешённый RayFire или штатную реализацию; не переводить Godot-сетку ячеек автоматически.
- Приёмка: На видимой тестовой площадке лёгкий контакт не ломает стену; сильный — даёт физические обломки; сброс восстанавливает.
- Источники: [scripts/school/dwall.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/dwall.gd), [scripts/school/world_breaker.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/world_breaker.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-08 · Стекло и осколки
**Физика окружения · P0 · Оставить**

- Смысл: Стекло разбивается на видимые осколки, а не просто исчезает.
- Подход: Реализовать нативно · След в исходниках
- Unity: Prefab с целой и разбитой версией, визуальные частицы и ограниченные физические осколки.
- Приёмка: В нейтральной тестовой сцене окно разбивается, осколки падают, сброс восстанавливает.
- Источники: [scripts/school/glass.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/glass.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-12 · Декали на персонажах
**Персонажи и физика · P0 · Оставить**

- Смысл: След попадания остаётся привязан к движущейся модели, а не зависает в воздухе.
- Подход: Реализовать нативно · Ориентир владельца + исходники
- Unity: На стенде #122 пигмент записывается в UV торса. На сгибе сравниваем вершину BakeMesh с положением, рассчитанным по двум костям.
- Приёмка: На нейтральном взрослом тестовом персонаже отметка остаётся при анимации и падении.
- Источники: [scripts/actors/gore.gd:71–83](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/gore.gd#L71-L83), [scripts/actors/hitbox.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/hitbox.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), [https://github.com/rullina/kvartal01/pull/126](https://github.com/rullina/kvartal01/pull/126)

### I-13 · Процедурная физическая реакция (Euphoria как ориентир)
**Персонажи и физика · P0 · Оставить**

- Смысл: Живые реакции на физическое воздействие, мягкий переход между анимацией и ragdoll; ориентир владельца, не клон технологии.
- Подход: Реализовать нативно · Ориентир владельца + исходники
- Unity: На стенде #122 анимация и PhysX используют один риг из 14 тел. После двух толчков манекен падает и встаёт из фактической позы.
- Приёмка: Живой NPC плавно встаёт с места падения без скачка; выведенный из строя остаётся лежать. Повторный запуск восстанавливает начальное состояние.
- Источники: [scripts/actors/pose_fx.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/pose_fx.gd), [scripts/actors/actor.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/actor.gd), [docs/streams/people.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/people.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), [https://github.com/rullina/kvartal01/pull/126](https://github.com/rullina/kvartal01/pull/126)

### I-14 · Кровь и устойчивые следы
**Персонажи и физика · P0 · Оставить**

- Смысл: Визуальные следы завершённого действия остаются на поверхности и персонаже (ориентир владельца; только вымышленные взрослые).
- Подход: Реализовать нативно · Ориентир владельца + исходники
- Unity: На стенде #122 луч находит пол, и метка закрепляется на поверхности. R убирает следы и с пола, и с торса.
- Приёмка: В изолированном тесте следы стабильно привязаны к поверхности и сбрасываются между прогонами.
- Источники: [scripts/actors/gore.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/gore.gd), [scripts/arrival/splatter.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/arrival/splatter.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), [https://github.com/rullina/kvartal01/pull/126](https://github.com/rullina/kvartal01/pull/126)

### I-17 · Накопительные повреждения Нивы
**Взаимодействие · P0 · Оставить**

- Смысл: Машина постепенно получает видимые повреждения, а салон и управление остаются читаемыми.
- Подход: Реализовать нативно · След в исходниках
- Unity: Проверить готовые автомобильные damage-пакеты и простые состояния материалов/деталей; не копировать весь деформатор.
- Приёмка: В общем Win64-билде лёгкий и сильный удары дают разный результат в месте контакта; повреждения копятся до сброса сцены.
- Источники: [scripts/vehicles/niva/damage.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/niva/damage.gd), [scripts/vehicles/niva/effects.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/niva/effects.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-09 · Столкновения с предметами
**Физика окружения · P1 · Отложить/пересмотреть**

- Смысл: Мебель и лёгкие предметы имеют вес, их можно толкнуть и уронить.
- Подход: Реализовать нативно · След в исходниках
- Unity: Повторно использовать модели; Rigidbody, коллайдеры, сон тел и сброс Unity.
- Приёмка: Несколько предметов физически реагируют, оседают и возвращаются при сбросе.
- Источники: [scripts/school/furniture_physics.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/furniture_physics.gd), [scripts/school/world_breaker.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/world_breaker.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-10 · Самостоятельный запуск и видимая проверка
**Качество и производство · P1 · Отложить/пересмотреть**

- Смысл: Агент проверяет свой результат, владелец не чинит каждую сборку вручную.
- Подход: Реализовать нативно · Ориентир владельца + исходники
- Unity: Совместимый Windows-раннер, сборка Win64, автозапуск, отчёт и кадры.
- Приёмка: Сборка нужного SHA, не пропущенная Unity, старт Windows Player, кадр и взаимодействие подтверждены; не выдавать зелёный .NET за Unity.
- Источники: [docs/unity/status.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/unity/status.md), [https://github.com/rullina/kvartal01/pull/116](https://github.com/rullina/kvartal01/pull/116), [https://github.com/rullina/kvartal01/pull/117](https://github.com/rullina/kvartal01/pull/117), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-15 · Физическое оседание тел
**Персонажи и физика · P1 · Отложить/пересмотреть**

- Смысл: Тела взаимодействуют с окружением, прекращают дрожать и не тормозят сцену.
- Подход: Реализовать нативно · След в исходниках
- Unity: В Unity использовать сон тел, пул объектов и сохранение позы.
- Приёмка: На нейтральных манекенах сохраняются позы, повторное воздействие снова приводит тела в движение.
- Источники: [scripts/actors/body_manager.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/body_manager.gd), [scripts/actors/ragdoll_freezer.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/ragdoll_freezer.gd), [scripts/actors/actor_pool.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/actor_pool.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-18 · Огонь, дым и локальная разрушаемость
**Физика окружения · P1 · Оставить**

- Смысл: Яркий пожар, который со временем распространяется между элементами виртуального окружения. Потолок, стены и окна участвуют в эффекте, проход остаётся возможным.
- Подход: Реализовать нативно · Ориентир владельца + исходники
- Unity: Подобрать VFX и нативное управление распространением; сделать отдельную сцену, не переносить сетку без причины.
- Приёмка: В одной сцене видно, как огонь с течением времени переходит на соседние элементы. Дым, локальные разрушения и проходимость проверяются отдельно.
- Источники: [scripts/school/fire/fire_grid.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/fire_grid.gd), [scripts/school/fire/fire_windows.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/fire_windows.gd), [scripts/school/fire/fire_floor.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/fire_floor.gd), [scripts/school/fire/smoke_flow.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/smoke_flow.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), Интервью с владельцем 19.12.2026

### I-20 · Звук машин, шагов и пространства
**Звук и постановка · P1 · Оставить**

- Смысл: Мотор меняется с движением, разные поверхности и помещения звучат по-разному; голос не теряется.
- Подход: Переиспользовать контент · След в исходниках
- Unity: Сравнить имеющиеся записи и альтернативы; AudioMixer, 3D AudioSource, звук по событиям и поверхностям.
- Приёмка: В наушниках различимы мотор/тормоза/контакты и шаги; нет резких пиков; голос отдельно регулируется.
- Источники: [scripts/sound/car/audio.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/sound/car/audio.gd), [scripts/sound/footsteps.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/sound/footsteps.gd), [scripts/sound/buses.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/sound/buses.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-21 · Модели людей и анимации
**Персонажи и физика · P1 · Оставить**

- Смысл: В условной «Школе» находятся взрослые тестовые NPC. Их модели и анимации нужны для проверки движения и физических реакций.
- Подход: Переиспользовать контент · След в исходниках
- Unity: Сравнить текущие модели и Humanoid-совместимые альтернативы; переносить подходящие исходные модели/клипы, не .res.
- Приёмка: Несколько взрослых NPC в интерьере используют рабочий риг, анимацию и реакцию на физические воздействия; вход и выход остаются проходимыми.
- Источники: [assets/characters](https://github.com/rullina/kvartal01/tree/306f8876292e67c30eadc08cc65a255c08264e1c/assets/characters), [docs/streams/anim.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/anim.md), [docs/streams/people.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/people.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-25 · Профессиональный отбор ассетов
**Качество и производство · P1 · Отложить/пересмотреть**

- Смысл: Не тратить время на посредственные пакеты: выбрать лучшие под стиль и бюджет, платность не фильтр.
- Подход: Отдельно согласовать · Правило владельца
- Unity: Отдельная задача на каждый набор: сравнить несколько вариантов, превью/качество/совместимость/право использования, протестировать один локально.
- Приёмка: Есть короткий сравнительный отчёт, рекомендация и подтверждение владельца до дорогой интеграции.
- Заметка владельца: Авторское право тоже. И даже наличие в интернете каких то ассетов. Мы можем найти что угодно, потому что проект не публичный и никуда не выкладывается. Свобода творчества и креативность.. Если надо выйду на улицу и запишу лол в своей студии так как я обладаю неограниченным бюджетом и актерами.
- Источники: [AGENTS.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/AGENTS.md), решение владельца 18.12.2026, [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-27 · Пинок с реакцией любого NPC
**Персонажи и физика · P1 · Оставить**

- Смысл: Игрок может пнуть любого взрослого NPC, доступного для контакта. Персонаж заметно реагирует своим телом, сохраняя собственную модель.
- Подход: Отдельно согласовать · Правило владельца
- Unity: Использовать общую систему телесных реакций для всех ролей NPC. Первую проверку провести на гражданском и бойце SWAT.
- Приёмка: Контакт даёт видимый отклик обоих NPC, сохраняет их внешний вид и повторяется после сброса сцены.
- Заметка владельца: Владелец запросил возможность пнуть любого NPC. Веха реализации пока не назначена.
- Источники: Интервью с владельцем 19.12.2026

### I-11 · Отклик попаданий по материалам
**Взаимодействие · P2 · Отложить/пересмотреть**

- Смысл: Видно, что объект получил попадание: отметка, звук и эффект поверхности различимы.
- Подход: Реализовать нативно · След в исходниках
- Unity: Согласовать общий интерфейс реакции; Unity Decal Projector/частицы/пул; проверить на инертных мишенях.
- Приёмка: Отметки и отклик различимы на нескольких материалах без провала FPS.
- Источники: [scripts/ballistics.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/ballistics.gd), [docs/fps-rules.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/fps-rules.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-16 · Отдельные физические части персонажа
**Персонажи и физика · P2 · Оставить**

- Смысл: Отделяемые части вымышленных взрослых персонажей как отдельная визуальная механика. Владелец назвал GTA VI ориентиром эффекта.
- Подход: Отдельно согласовать · Ориентир владельца + исходники
- Unity: Сначала отдельно утвердить художественные границы, собрать только изолированный тест на модульном манекене после согласования.
- Приёмка: Части корректно восстанавливаются при сбросе, другие экземпляры модели не меняются.
- Источники: [scripts/arrival/limb.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/arrival/limb.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), Интервью с владельцем 19.12.2026

### I-19 · Двери и проходимые проёмы
**Физика окружения · P2 · Отложить/пересмотреть**

- Смысл: Физически понятные двери: открываются, реагируют на воздействие, не блокируют игрока ошибочно.
- Подход: Реализовать нативно · След в исходниках
- Unity: Переиспользовать модели; префаб петли/состояния/коллайдеры, интеграция со сценой.
- Приёмка: Можно открыть и пройти, разрушенная дверь не оставляет невидимый блокер, сброс работает.
- Источники: [scripts/school/door_leaf.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/door_leaf.gd), [scripts/school/door_use.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/door_use.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-22 · Свободное вступление и постановка
**Звук и постановка · P2 · Отложить/пересмотреть**

- Смысл: Поездка, переход к свободному управлению и сцена без лишнего ожидания; точный сюжет — решение владельца.
- Подход: Отдельно согласовать · След в исходниках
- Unity: Переиспользовать план и игровые места; Unity Timeline/Cinemachine, только согласованные сцены.
- Приёмка: Можно пропустить постановку и вернуться к управлению без потерянных объектов и ввода.
- Заметка владельца: 19.12: свободное исследование входит в песочницу. Постановка после входа в кабинет, эвакуация, объявление Ярика и сценарный приезд полиции исключены.
- Источники: [scripts/arrival/free_roam.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/arrival/free_roam.gd), [scripts/story/cutscenes/timeline.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/story/cutscenes/timeline.gd), [HANDOFF.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/HANDOFF.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-23 · Ярик — голос, лидер, сопровождение
**Звук и постановка · P2 · Отложить/пересмотреть**

- Смысл: Ярик ведёт игрока, не перекрывает проход; записи голоса владельца и субтитры.
- Подход: Отдельно согласовать · След в исходниках
- Unity: Согласовать сцену и реплики, сохранить оригинальные записи; нативные анимации и навигация.
- Приёмка: Спутник следует согласованному маршруту и не мешает управлению; голос/субтитры воспроизводятся.
- Заметка владельца: 19.12: реплика Ярика через громкоговоритель исключена из песочницы. Записи и образ персонажа сохраняются для отдельно согласованного использования.
- Источники: [scripts/yarik/yarik_leader.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/yarik/yarik_leader.gd), [docs/streams/story.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/story.md), [AGENTS.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/AGENTS.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-24 · Меню, настройки и контрольные точки
**Качество и производство · P2 · Оставить**

- Смысл: Удобная пауза, настройки, продолжение после перезапуска.
- Подход: Реализовать нативно · След в исходниках
- Unity: Unity UI и сохранения значений; не переносить Godot UI-дерево.
- Приёмка: Пауза/продолжение, чувствительность, громкость и восстановление тестовой точки работают.
- Источники: [scripts/core/checkpoint_store.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/core/checkpoint_store.gd), [scripts/core/settings.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/core/settings.gd), [scripts/core/menu.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/core/menu.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### I-28 · Погоня по российскому бездорожью
**Взаимодействие · P2 · Оставить**

- Смысл: На грунтовых дорогах российской глубинки машина может увязнуть в грязи. Одна из идей для игрового маршрута — погоня по такой местности.
- Подход: Отдельно согласовать · Правило владельца
- Unity: Проверить влияние грунта на движение и читаемость пробуксовки на короткой тестовой дороге. Затем оценить, как потеря сцепления влияет на темп игрового маршрута.
- Приёмка: На одном маршруте заметна разница между плотным грунтом и глубокой грязью. Изменение сцепления ощущается в управлении и меняет ход погони.
- Заметка владельца: Владелец подтвердил MudRunner как ориентир по грязи и застреванию. Веха реализации пока не назначена.
- Источники: Интервью с владельцем 19.12.2026

### I-29 · Буксировка и подъём машины тросом
**Взаимодействие · P2 · Оставить**

- Смысл: Машину можно вытянуть или приподнять тросом по примеру RV There Yet?
- Подход: Отдельно согласовать · Правило владельца
- Unity: Сравнить решения для игровых тросов и лебёдок с управляемой Нивой.
- Приёмка: В тестовой сцене натяжение троса заметно меняет положение машины. Можно освободить застрявшее авто и повторить испытание после сброса.
- Заметка владельца: Веха реализации пока не назначена.
- Источники: Интервью с владельцем 19.12.2026

### I-26 · Навигация и реакции NPC
**Персонажи и физика · P3 · Оставить**

- Смысл: Персонажи ориентируются в пространстве и изменяют поведение при событиях, не блокируют игрока.
- Подход: Отдельно согласовать · След в исходниках
- Unity: Сначала согласовать игровые роли и сценарий; нативная навигация/анимации и безопасные нейтральные тесты.
- Приёмка: В отдельной тестовой сцене персонажи обходят препятствия и не застревают.
- Источники: [scripts/actors/police_ai.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/police_ai.gd), [scripts/actors/crowd.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/crowd.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

## Хотелки (11)

### W-01 · Красивая рабочая демка, а не стенд
**Мир и обстановка · P0 · Оставить**

- Смысл: Владелец хочет красивую графику и работающую сцену, а не чёрный экран или один серый куб.
- Связанные идеи: I-01, I-02, I-04, I-06, I-07, I-10
- Источники: Разговор 18.12.2026, [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-07 · Ассеты без ценового фильтра
**Качество и производство · P0 · Оставить**

- Смысл: Тщательный отдельный поиск, любые варианты, включая платные и разрешённые владельцем материалы; использовать лучший подходящий вариант.
- Связанные идеи: I-25
- Источники: Разговор 18.12.2026, [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-09 · Два живых визуальных документа
**Качество и производство · P0 · Оставить**

- Смысл: Атлас показывает прогресс, Замысел хранит идеи, пожелания, ограничения и референсы. Владелец добавляет, проверяет и меняет своё решение.
- Связанные идеи: 
- Источники: Разговор 18.12.2026, [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-10 · Свободная физическая песочница
**Качество и производство · P0 · Оставить**

- Смысл: В одной Unity-сцене есть двор, условная «Школа» со взрослыми NPC и Нива с накопительными повреждениями. Можно войти, выйти, проверять механики, сесть в машину и уехать в любой момент.
- Связанные идеи: I-05, I-06, I-13, I-17, I-19, I-21
- Источники: Решение владельца 19.12.2026, [docs/ROADMAP.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/ROADMAP.md)

### W-11 · Высокий и стабильный FPS
**Качество и производство · P0 · Оставить**

- Смысл: Владелец хочет высокий FPS одновременно с выразительной физикой. Принимать эффекты по времени кадра на обычном игровом маршруте и в моменты пиковой нагрузки от тел, машин, огня и обломков.
- Связанные идеи: I-10, I-13, I-17, I-18, I-27, I-28, I-29
- Источники: Интервью с владельцем 19.12.2026, [https://github.com/rullina/kvartal01/blob/main/docs/fps-rules.md](https://github.com/rullina/kvartal01/blob/main/docs/fps-rules.md)

### W-02 · Нива: внешность, салон и приборы
**Взаимодействие · P1 · Оставить**

- Смысл: Качественная узнаваемая модель, видимые окна и приборная панель.
- Связанные идеи: I-03, I-06, I-17
- Источники: Предыдущие пожелания владельца, [docs/streams/vehicles.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/vehicles.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-03 · Постепенные повреждения автомобиля
**Взаимодействие · P1 · Оставить**

- Смысл: Визуально накапливающиеся повреждения машины; боковые стёкла разбиваются, лобовое ведёт себя иначе, машина остаётся управляемой в сцене.
- Связанные идеи: I-17
- Источники: Предыдущие пожелания владельца, [scripts/vehicles/niva/damage.gd](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/scripts/vehicles/niva/damage.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-04 · Реалистичные физические реакции и следы
**Персонажи и физика · P1 · Оставить**

- Смысл: Владелец назвал Max Payne 3, Euphoria, декали на телах, визуальные последствия и отделяемые части вымышленных персонажей. Объём и художественные границы отдельно.
- Связанные идеи: I-12, I-13, I-14, I-15, I-16
- Источники: Разговор 18.12.2026, [scripts/actors/gore.gd](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/scripts/actors/gore.gd), [scripts/actors/pose_fx.gd](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/scripts/actors/pose_fx.gd), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-05 · Яркий пожар, горящие стены и окна
**Физика окружения · P1 · Оставить**

- Смысл: Больше огня; потолок горит сильнее и быстрее пола, стены участвуют, языки пламени из окон, остаётся проходимость.
- Связанные идеи: I-18
- Источники: Пожелание владельца 15.12.2026, [docs/streams/school.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/school.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-06 · Звуки автомобиля ярче и выразительнее
**Звук и постановка · P1 · Отложить/пересмотреть**

- Смысл: Столкновения должны звучать ярче и громче, переключение передач — не чрезмерно громко. Сравнить имеющиеся варианты.
- Связанные идеи: I-20
- Источники: Предыдущий отзыв владельца о звуках, [docs/streams/sound.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/sound.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### W-08 · Агент проверяет сам
**Качество и производство · P1 · Оставить**

- Смысл: Самостоятельно собирать, запускать и проверять демку через GitHub Actions/доступный Windows-раннер, чтобы владелец не исправлял каждую сборку вручную.
- Связанные идеи: I-10
- Источники: Хендофф RayFire и разговор 18.12.2026, [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

## Ограничения (16)

### L-01 · Владелец решает сюжет
**Сюжет и постановка · Правило владельца · Оставить**

- Смысл: Сюжетные изменения, реплики и сцены не утверждаются моделью. SCENARIO.md — черновики.
- Предложение: Защищает замысел владельца; сохранить правило.
- Источники: [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [HANDOFF.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/HANDOFF.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-02 · Возраст персонажей и границы сценария
**Персонажи · Правило владельца · Оставить**

- Смысл: В документах зафиксированы только взрослые персонажи; новые спорные сюжетные сцены требуют отдельного решения.
- Предложение: Не превращать технические прототипы в новые сюжетные эпизоды.
- Источники: [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/fps-rules.md:157](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L157), [docs/streams/school.md:12](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/school.md#L12), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-03 · Старый район — не новый уровень по умолчанию
**Мир · Правило владельца · Отложить/пересмотреть**

- Смысл: Карта одна, старая. Не менять её на новую без решения владельца.
- Предложение: Узнаваемые места сохраняются; улучшать графику и удобство проходов.
- Заметка владельца: С картой пока ничего не делаем я потом скину · 18.12: карта Тавды ведётся в rullina/map, перенесём позже, пока не трогаем
- Источники: [docs/streams/map.md:3–7](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/map.md#L3-L7), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-04 · Лечение и аптечки отложены
**Геймплей · Владелец отложил · Оставить**

- Смысл: Владелец 16 декабря отложил лечение, 17 декабря подтвердил: аптечки пока не нужны. Вариант с кукурузными палочками — шутка/идея, не утверждён.
- Предложение: Не считать отсутствие лечения окончательным запретом; вернуться по команде владельца.
- Источники: [docs/fps-audit.md:33](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-audit.md#L33), [docs/fps-audit.md:77–79](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-audit.md#L77-L79), [docs/fps-rules.md:167](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L167), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-05 · Пролог днём
**Мир · Правило владельца · Оставить**

- Смысл: Решение владельца от 15 декабря: начало днём, затем время переходит к вечеру.
- Предложение: Сохранять направление света и времени, пока владелец не меняет его.
- Источники: [docs/streams/story.md:11](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/streams/story.md#L11), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-06 · Ярик — только голос владельца
**Звук и постановка · Правило владельца · Оставить**

- Смысл: Озвучка от владельца, без синтетической замены; субтитры должны оставаться.
- Предложение: Оставить текстовую заглушку, пока нет записей. Сохранять характер речи.
- Источники: [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [HANDOFF.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/HANDOFF.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-122 · Три точки контакта на манекене
**Персонажи и физика · Решение / совет разработчика · Решение не принято**

- Смысл: Для проверки привязки следов в #122 Codex выбрал один риг с приводами PhysX, три заданные точки на торсе и контрастный пигмент. Так можно измерить сдвиг при одинаковых ударах. Произвольное попадание в одежду, поведение жидкости и баланс на неровной опоре этот опыт не проверяет.
- Предложение: При подключении одетых актёров проверить определение UV в месте контакта, перенос анимации и удержание равновесия. Выбор привода и меток можно пересмотреть после сравнения на персонаже.
- Источники: [https://github.com/rullina/kvartal01/issues/122](https://github.com/rullina/kvartal01/issues/122), [https://github.com/rullina/kvartal01/pull/126](https://github.com/rullina/kvartal01/pull/126), [https://github.com/rullina/kvartal01/blob/c71099b798033ab7e339e7c91ba4c38367cf5894/docs/unity/character-reaction.md](https://github.com/rullina/kvartal01/blob/c71099b798033ab7e339e7c91ba4c38367cf5894/docs/unity/character-reaction.md)

### L-14 · URP/HDRP: выбор не высечен в камне
**Качество · Решение / совет разработчика · Оставить**

- Смысл: Документ рендер-пайплайна прямо называет выбор URP рекомендацией и оставляет решение владельцу после эксперимента.
- Предложение: Не запрещать альтернативу по старой рекомендации; выбрать увидев качество и FPS.
- Источники: [docs/unity/render-pipeline.md:3–9](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/render-pipeline.md#L3-L9), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-19 · Старый CI допускает публикацию сборок Unity
**Производство · Рекомендация свода · Отложить/пересмотреть**

- Смысл: В docs/unity/ci.md описаны предварительные релизы и артефакты Unity.
- Предложение: Сверить текущий workflow и согласовать порядок публикации сборок.
- Источники: [docs/unity/ci.md:17–18](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/ci.md#L17-L18), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-20 · Нет обязательного построчного паритета
**Производство · Правило владельца · Оставить**

- Смысл: 18 декабря владелец изменил подход: Godot — справочник идеи, модели и данные используем, механику строим нативно.
- Предложение: Старая отметка «не портировано» не означает отказ от идеи. Не удалять старые работы; полезные части оставить.
- Источники: [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118), [docs/unity/MASTER-PROMPT.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/MASTER-PROMPT.md)

### L-21 · Непроверенные результаты — не готовая игра
**Производство · Правило владельца · Отложить/пересмотреть**

- Смысл: Файловая проверка или dotnet со заглушками не подтверждает реальную Unity, картинку, FPS и звук.
- Предложение: Различать реальные логи, кадры, принятые сборки и моделирование; фиксировать версию и SHA.
- Источники: [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/unity/ci.md:35–36](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/ci.md#L35-L36), [docs/unity/niva-damage-adapter.md:23–26](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/niva-damage-adapter.md#L23-L26), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-22 · Новый контент и платные ассеты: сначала осмотр
**Производство · Правило владельца · Оставить**

- Смысл: Владелец требует отдельный этап поиска и отбора ассетов любой платности с необходимыми разрешениями.
- Предложение: Сравнить альтернативы и проверить в движке; не принимать решение по цене или первой рекламной картинке.
- Источники: [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/unity/MASTER-PROMPT.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/unity/MASTER-PROMPT.md), [https://github.com/rullina/kvartal01/issues/118](https://github.com/rullina/kvartal01/issues/118)

### L-23 · Один ствол: веха = играбельная сборка
**Производство · Решение / совет разработчика · Решение не принято**

- Смысл: Предложено моделью 18.12.2026: main = игра. Одна веха = одна ветка unity/mN-<тема> и один PR интеграции с одним ведущим исполнителем; новых стендов вне общей сцены не делаем (кроме проверки ассета до покупки), баги идут списком в тот же PR.
- Предложение: Подтвердить или скорректировать рабочий процесс до старта М1. Пока действует текущий AGENTS.md.
- Источники: [docs/ROADMAP.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/ROADMAP.md), Разговор 18.12.2026

### L-24 · Отчётность по итогам вехи, а не на каждый шаг
**Производство · Решение / совет разработчика · Решение не принято**

- Смысл: Предложено моделью 18.12.2026: обновлять Атлас, Замысел и ROADMAP один раз по итогам вехи, а не после каждого мелкого шага и PR, чтобы не тратить время на документацию вместо игры.
- Предложение: Подтвердить или скорректировать частоту обновления документов. Пока действует текущий AGENTS.md.
- Источники: [docs/ROADMAP.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/ROADMAP.md), Разговор 18.12.2026

### L-25 · Свободный вход в «Школу» без сюжетного сценария
**Сюжет и постановка · Правило владельца · Оставить**

- Смысл: Здание и взрослые NPC служат тестированию физики. Убраны эвакуация, объявление Ярика по громкоговорителю, перекличка и сценарный приезд полиции.
- Предложение: Вход и выход доступны в любой последовательности. Посадка в машину и выезд не требуют выполнения сюжетных действий.
- Источники: Решение владельца 19.12.2026, [docs/ROADMAP.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/ROADMAP.md)

### L-26 · Только компьютер
**Качество и производство · Правило владельца · Оставить**

- Смысл: Игра, инструменты, Атлас и Замысел рассчитаны на компьютер. Телефоны и планшеты исключены из целевых платформ.
- Предложение: Проверять на компьютере в настольной среде. Исключить проверки на телефонах, мобильную эмуляцию и мобильные сборки из ручной приёмки и CI.
- Источники: Решение владельца 19.12.2026, [https://github.com/rullina/kvartal01/blob/main/AGENTS.md](https://github.com/rullina/kvartal01/blob/main/AGENTS.md)

## Референсы (13)

### R-01 · Max Payne 3
**Персонажи и физика · Ориентир · Оставить**

- Смысл: Владельцу нравятся поведение NPC, телесные реакции и видимые повреждения на моделях.
- Берём: Выразительный отклик персонажа, связанный с его текущим движением. Повреждения и следы остаются на модели при смене позы.
- Не переносим: Не воспроизводить точные сцены, персонажей и эффекты конкретной игры. Разрешённые владельцем материалы оцениваем отдельно по общему правилу поиска ассетов.
- Что не нравится / неизвестно: Отрицательные качества владелец ещё не назвал.
- Источники: Разговор 18.12.2026, https://github.com/rullina/assets/blob/main/credits/asset-wishlist.md#ориентиры-владельца, Интервью с владельцем 19.12.2026

### R-02 · Euphoria (технологический ориентир)
**Персонажи и физика · Ориентир · Оставить**

- Смысл: Владелец отметил ощущение ragdoll на Euphoria в GTA IV.
- Берём: Плавное сочетание анимации и физической реакции; сравнивать готовые решения active ragdoll и нативные суставы.
- Не переносим: Не требуется буквальное воспроизведение технологии или её исходников.
- Что не нравится / неизвестно: Отдельно оценить, где реакция выглядит неестественной.
- Источники: Разговор 18.12.2026, [scripts/actors/pose_fx.gd](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/scripts/actors/pose_fx.gd), Интервью с владельцем 19.12.2026

### R-03 · GTA IV
**Персонажи и физика · Ориентир · Оставить**

- Смысл: Владельцу нравятся поведение ragdoll на Euphoria и повреждения машин.
- Берём: Ощущение веса тела и переход от анимации к физике. Для Нивы — вес кузова, заметная деформация и накопление повреждений при повторных столкновениях.
- Не переносим: Не превращать управление в медленное и неудобное; переносить ощущение, а не всю игру.
- Что не нравится / неизвестно: Субъективный минус ждёт владельца; скорость управления — проектная рекомендация.
- Источники: [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/fps-rules.md:3](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L3), [docs/fps-rules.md:81](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L81), https://github.com/rullina/assets/blob/main/credits/asset-wishlist.md#ориентиры-владельца, Интервью с владельцем 19.12.2026

### R-04 · Call of Duty
**Звук и постановка · Ориентир · Оставить**

- Смысл: Владельцу нравятся режиссура и постановка зрелищных сцен.
- Берём: Ритм оригинальных сцен, работа звука и камеры, читаемые акценты и возвращение управления игроку.
- Не переносим: Не копировать сюжет, постановку, реплики или персонажей.
- Что не нравится / неизвестно: Оценку того, что не нравится в серии, ещё нужно спросить у владельца.
- Источники: [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/fps-rules.md:3](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L3), Интервью с владельцем 19.12.2026

### R-05 · Battlefield
**Физика окружения · Ориентир · Оставить**

- Смысл: Владелец выделил разрушаемость Battlefield.
- Берём: Повреждения меняют вид и геометрию окружения. Игрок замечает последствия взаимодействия.
- Не переносим: Не переносить масштаб и структуру игры автоматически. Разрушаемость тестировать как собственную механику.
- Что не нравится / неизвестно: Минусы серии — не указаны владельцем.
- Источники: [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/fps-rules.md:3](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L3), Интервью с владельцем 19.12.2026

### R-06 · Hatred
**Мир и обстановка · Ориентир · Оставить**

- Смысл: Владельцу нравятся смелость и бесцензурность идеи.
- Берём: Прямой авторский тон и готовность идти на смелое творческое решение в рамках замысла владельца.
- Не переносим: Не копировать игровой сюжет, сцены или персонажей. Не считать мрачность обязательным правилом.
- Что не нравится / неизвестно: Оценку других свойств игры владелец не давал.
- Источники: [AGENTS.md](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/AGENTS.md), [docs/fps-rules.md:3](https://github.com/rullina/kvartal01/blob/75329ad3aea627d50a84d4cbb30804b4a6bc52b9/docs/fps-rules.md#L3), Интервью с владельцем 19.12.2026

### R-07 · GTA VI
**Качество и производство · Ориентир · Оставить**

- Смысл: Главный ориентир владельца для «Квартала 01» по цельности игры (закреплён в rullina/assets, коммит 0f683c2).
- Берём: Цельность мира, взаимодействие анимации, физики, света и материалов. Для I-16 — визуальный ориентир отделяемых частей вымышленных взрослых персонажей.
- Не переносим: Не переносим сцены, персонажей и карту.
- Что не нравится / неизвестно: Отрицательные качества владелец не называл.
- Источники: https://github.com/rullina/assets/blob/main/credits/asset-wishlist.md#ориентиры-владельца, https://github.com/rullina/assets/commit/0f683c2, Интервью с владельцем 19.12.2026

### R-08 · Ready or Not и Bodycam
**Взаимодействие · Ориентир · Оставить**

- Смысл: Владелец назвал обе игры референсами ощущения стрельбы и физики от первого лица.
- Берём: Игровой отклик от первого лица через звук, движение камеры и анимацию. Физические реакции делают взаимодействие ощущаемым.
- Не переносим: Конкретные уровни, интерфейсы и игровые сценарии.
- Что не нравится / неизвестно: Владелец не выделил конкретную сцену или параметры камеры.
- Источники: Интервью с владельцем 19.12.2026, https://store.steampowered.com/app/1144200/, https://store.steampowered.com/app/2406770/

### R-09 · Far Cry 2
**Физика окружения · Ориентир · Оставить**

- Смысл: Владельцу нравится распространение огня в окружении.
- Берём: Видимое изменение игрового окружения со временем после появления огня.
- Не переносим: Географию и оформление мира Far Cry 2.
- Что не нравится / неизвестно: Конкретная сцена и скорость распространения для нашего проекта ещё не выбраны.
- Источники: Интервью с владельцем 19.12.2026, https://store.steampowered.com/app/19900/

### R-10 · MudRunner
**Взаимодействие · Ориентир · Оставить**

- Смысл: Владелец подтвердил MudRunner как ориентир грязи и застревающей техники.
- Берём: Потерю сцепления, застревание и влияние состояния дороги на движение машины. Оригинальный контекст — погоня по российской глубинке.
- Не переносим: Готовые трассы и задания.
- Что не нравится / неизвестно: Параметры грунта и длина маршрута для «Квартала 01» ещё не определены.
- Источники: Подтверждение владельца 19.12.2026, https://store.steampowered.com/app/675010/

### R-11 · RV There Yet?
**Взаимодействие · Ориентир · Оставить**

- Смысл: Владелец отметил, как машину можно поднимать тросами.
- Берём: Игровую механику вытягивания и подъёма машины с помощью троса.
- Не переносим: Готовые карты, задачи и транспорт игры.
- Что не нравится / неизвестно: Условия использования троса в «Квартале 01» ещё не определены.
- Источники: Интервью с владельцем 19.12.2026, https://store.steampowered.com/app/3949040/

### R-12 · BeamNG.drive
**Взаимодействие · Ориентир · Оставить**

- Смысл: Владельцу нравятся повреждения автомобилей.
- Берём: Читаемую накопительную деформацию в месте контакта и разницу между лёгким касанием и сильным ударом.
- Не переносим: Чужие модели автомобилей и точную реализацию физического движка.
- Что не нравится / неизвестно: Точная глубина автомобильной симуляции для проекта ещё не утверждена.
- Источники: Интервью с владельцем 19.12.2026, https://store.steampowered.com/app/284160/

### R-13 · Teardown
**Физика окружения · Ориентир · Оставить**

- Смысл: Владелец подтвердил Teardown как ориентир разрушаемого воксельного мира.
- Берём: Локальные разрушения с фактическим изменением формы и доступных проходов.
- Не переносим: Воксельный стиль, уровни и сюжет игры.
- Что не нравится / неизвестно: Масштаб разрушаемости для нашей сцены ещё предстоит выбрать.
- Источники: Подтверждение владельца 19.12.2026, https://store.steampowered.com/app/1167630/

