# Каталог идей · Квартал 01

Отправная точка: [Godot-исходники 306f887](https://github.com/rullina/kvartal01/tree/306f8876292e67c30eadc08cc65a255c08264e1c). Дата: 2026-12-18.

Начальный аудит, не исчерпывающий; приоритеты предложены, решения владельца не выставлены.

[Мастер-промпт](../unity/MASTER-PROMPT.md) · [Интерактивный каталог](ideas.html) · [Карта](kvartal01-map.html) · [Объявление #118](https://github.com/rullina/kvartal01/issues/118)

Решения владельца: оставить / отложить / убрать. **Приоритеты предложены, статус согласования — отдельный.** Для изменения отправь ID и решение в #118. Не означает факт реализации.

## P0 · Сначала

### 🏘️ I-01 · Район и архитектура
**Мир и обстановка · Переиспользовать контент · Решение не принято**

- Зачем: Знакомая планировка района, двора и здания; сохраняем узнаваемость, а не процедурный генератор Godot.
- Источник (След в исходниках): [scripts/district/blocks_data.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/district/blocks_data.gd), [scripts/district/district.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/district/district.gd), [tools/unity-export/district/export_geometry.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/tools/unity-export/district/export_geometry.gd)
- Unity: Взять координаты, готовые меши и экспорт, собрать сцены/префабы Unity.
- Приёмка: В браузере кадров виден узнаваемый квартал; игровые проходы доступны.

### 🧱 I-02 · Модели, материалы и текстуры
**Мир и обстановка · Переиспользовать контент · Решение не принято**

- Зачем: Мир выглядит настоящим: фасады, интерьер, рельеф, мебель и покрытия.
- Источник (След в исходниках): [assets/env/props](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/assets/env/props), [assets/env/tex](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/assets/env/tex), [docs/streams/map.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/map.md)
- Unity: Переиспользовать FBX/OBJ/GLB и PBR-карты; материалы настроить под URP. Сравнить с лучшими доступными пакетами.
- Приёмка: Крупные и средние планы без розовых материалов, неверного масштаба и растянутых текстур.

### 🚙 I-03 · Качественная модель Нивы
**Мир и обстановка · Переиспользовать контент · Решение не принято**

- Зачем: Узнаваемая машина с салоном, окнами и читаемыми приборами.
- Источник (След в исходниках): [assets/vehicles/niva/niva_v2.glb](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/assets/vehicles/niva/niva_v2.glb), [scripts/vehicles/drive/cabin.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/drive/cabin.gd)
- Unity: Оценить имеющийся GLB и альтернативы; импортировать раздельные части и материалы, при необходимости заменить с согласованием.
- Приёмка: Машина видна снаружи и из салона; приборы и окна читаются.

### 🌤️ I-04 · Свет и визуальное качество
**Мир и обстановка · Реализовать нативно · Решение не принято**

- Зачем: Свет, материалы, небо и тени дают хорошую картинку без переноса чужих шейдеров.
- Источник (След в исходниках): [scripts/district/sky_cycle.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/district/sky_cycle.gd), [scripts/light/beams.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/light/beams.gd)
- Unity: Unity URP / Volume / освещение / туман; повторно использовать HDRI и карты, если подходят.
- Приёмка: В реальном Win64 цветной контрастный кадр без чёрного/розового экрана, видно сцену и объекты.

### 🎮 I-05 · Управление и камера от первого лица
**Взаимодействие · Реализовать нативно · Решение не принято**

- Зачем: Управление ощущается отзывчиво; игрок проходит двери и лестницы без застреваний.
- Источник (След в исходниках): [scripts/player.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/player.gd), [docs/fps-rules.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/fps-rules.md)
- Unity: Unity CharacterController или проверенный FPS-контроллер, не копировать значения автоматически.
- Приёмка: Ходьба, поворот, бег, присед, проход по тестовой комнате; отзывчивый ввод.

### 🚗 I-06 · Управляемая Нива и смена камеры
**Взаимодействие · Реализовать нативно · Решение не принято**

- Зачем: Не просто модель: игрок садится в машину, едет, останавливается и выходит.
- Источник (След в исходниках): [scripts/vehicles/drive/chassis.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/drive/chassis.gd), [scripts/vehicles/drive/seat.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/drive/seat.gd)
- Unity: Нативная физика автомобиля, Rigidbody/подходящий контроллер; повторно использовать пригодную логику только после проверки.
- Приёмка: На полигоне проходит заезд, остановка, смена вида и безопасная высадка.

### 🔲 I-07 · Разбиваемая стена
**Физика окружения · Реализовать нативно · Решение не принято**

- Зачем: От удара стена меняется, крупные обломки движутся и оседают.
- Источник (След в исходниках): [scripts/school/dwall.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/dwall.gd), [scripts/school/world_breaker.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/world_breaker.gd)
- Unity: Использовать разрешённый RayFire или штатную реализацию; не переводить Godot-сетку ячеек автоматически.
- Приёмка: На видимой тестовой площадке лёгкий контакт не ломает стену; сильный — даёт физические обломки; сброс восстанавливает.

### 🪟 I-08 · Стекло и осколки
**Физика окружения · Реализовать нативно · Решение не принято**

- Зачем: Стекло разбивается на видимые осколки, а не просто исчезает.
- Источник (След в исходниках): [scripts/school/glass.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/glass.gd)
- Unity: Prefab с целой и разбитой версией, визуальные частицы и ограниченные физические осколки.
- Приёмка: В нейтральной тестовой сцене окно разбивается, осколки падают, сброс восстанавливает.

### 🛠️ I-09 · Столкновения с предметами
**Физика окружения · Реализовать нативно · Решение не принято**

- Зачем: Мебель и лёгкие предметы имеют вес, их можно толкнуть и уронить.
- Источник (След в исходниках): [scripts/school/furniture_physics.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/furniture_physics.gd), [scripts/school/world_breaker.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/world_breaker.gd)
- Unity: Повторно использовать модели; Rigidbody, коллайдеры, сон тел и сброс Unity.
- Приёмка: Несколько предметов физически реагируют, оседают и возвращаются при сбросе.

### ✅ I-10 · Самостоятельный запуск и видимая проверка
**Качество и производство · Реализовать нативно · Решение не принято**

- Зачем: Агент проверяет свой результат, владелец не чинит каждую сборку вручную.
- Источник (Ориентир владельца + исходники): [docs/unity/status.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/unity/status.md), [https://github.com/rullina/kvartal01/pull/116](https://github.com/rullina/kvartal01/pull/116), [https://github.com/rullina/kvartal01/pull/117](https://github.com/rullina/kvartal01/pull/117)
- Unity: CI и выделенный совместимый Windows-раннер с активацией; локальный EXE, отчёт, кадры и автозапуск.
- Приёмка: Сборка нужного SHA, не пропущенная Unity, старт Windows Player, кадр и взаимодействие подтверждены; не выдавать зелёный .NET за Unity.

### 🔎 I-25 · Профессиональный отбор ассетов
**Качество и производство · Отдельно согласовать · Решение не принято**

- Зачем: Не тратить время на посредственные пакеты: выбрать лучшие под стиль и бюджет, платность не фильтр.
- Источник (Правило владельца): [AGENTS.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/AGENTS.md), решение владельца 18.12.2026
- Unity: Отдельная задача на каждый набор: сравнить несколько вариантов, превью/качество/совместимость/право использования, протестировать один локально.
- Приёмка: Есть короткий сравнительный отчёт, рекомендация и подтверждение владельца до дорогой интеграции.

## P1 · Лицо игры

### 🎯 I-11 · Отклик попаданий по материалам
**Взаимодействие · Реализовать нативно · Решение не принято**

- Зачем: Видно, что объект получил попадание: отметка, звук и эффект поверхности различимы.
- Источник (След в исходниках): [scripts/ballistics.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/ballistics.gd), [docs/fps-rules.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/fps-rules.md)
- Unity: Согласовать общий интерфейс реакции; Unity Decal Projector/частицы/пул; проверить на инертных мишенях.
- Приёмка: Отметки и отклик различимы на нескольких материалах без провала FPS.

### 🩹 I-12 · Декали на персонажах
**Персонажи и физика · Реализовать нативно · Решение не принято**

- Зачем: След попадания остаётся привязан к движущейся модели, а не зависает в воздухе.
- Источник (Ориентир владельца + исходники): [scripts/actors/gore.gd:71–83](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/gore.gd#L71-L83), [scripts/actors/hitbox.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/hitbox.gd)
- Unity: Разобраться с декалями на skinned mesh и костными привязками; выбрать совместимый готовый пакет или нативный подход.
- Приёмка: На нейтральном взрослом тестовом персонаже отметка остаётся при анимации и падении.

### 🦴 I-13 · Процедурная физическая реакция (Euphoria как ориентир)
**Персонажи и физика · Реализовать нативно · Решение не принято**

- Зачем: Живые реакции на физическое воздействие, мягкий переход между анимацией и ragdoll; ориентир владельца, не клон технологии.
- Источник (Ориентир владельца + исходники): [scripts/actors/pose_fx.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/pose_fx.gd), [scripts/actors/actor.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/actor.gd), [docs/streams/people.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/people.md)
- Unity: Animator, физические суставы, подходящий ассет active ragdoll или собственная реализация; сравнить решения на манекенах.
- Приёмка: Повторные толчки дают читаемые разнообразные реакции; падение и восстановление плавные.

### 🩸 I-14 · Кровь и устойчивые следы
**Персонажи и физика · Реализовать нативно · Решение не принято**

- Зачем: Визуальные следы завершённого действия остаются на поверхности и персонаже (ориентир владельца; только вымышленные взрослые).
- Источник (Ориентир владельца + исходники): [scripts/actors/gore.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/gore.gd), [scripts/arrival/splatter.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/arrival/splatter.gd)
- Unity: Выбрать качественный VFX/декали с пулом и бюджетом, без копирования конкретных эффектов из игр.
- Приёмка: В изолированном тесте следы стабильно привязаны к поверхности; сброс и предел количества работают.

### 🧍 I-15 · Физическое оседание тел и лимиты
**Персонажи и физика · Реализовать нативно · Решение не принято**

- Зачем: Тела взаимодействуют с окружением, прекращают дрожать и не тормозят сцену.
- Источник (След в исходниках): [scripts/actors/body_manager.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/body_manager.gd), [scripts/actors/ragdoll_freezer.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/ragdoll_freezer.gd), [scripts/actors/actor_pool.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/actor_pool.gd)
- Unity: На Unity использовать сон тел, пул объектов, сохранение позы и ограничение активной физики.
- Приёмка: На нейтральных манекенах позы сохраняются, повторное воздействие реагирует, нагрузка ограничена.

### 🛞 I-17 · Накопительные повреждения Нивы
**Взаимодействие · Реализовать нативно · Решение не принято**

- Зачем: Машина постепенно получает видимые повреждения, а салон и управление остаются читаемыми.
- Источник (След в исходниках): [scripts/vehicles/niva/damage.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/niva/damage.gd), [scripts/vehicles/niva/effects.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/vehicles/niva/effects.gd)
- Unity: Проверить готовые автомобильные damage-пакеты и простые состояния материалов/деталей; не копировать весь деформатор.
- Приёмка: После столкновений повреждения накапливаются, в тесте машина продолжает управляться; сброс чистый.

### 🔥 I-18 · Огонь, дым и локальная разрушаемость
**Физика окружения · Реализовать нативно · Решение не принято**

- Зачем: Яркий пожар, потолок горит сильнее пола, стены участвуют, пламя из окон; проход остаётся возможным.
- Источник (Ориентир владельца + исходники): [scripts/school/fire/fire_grid.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/fire_grid.gd), [scripts/school/fire/fire_windows.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/fire_windows.gd), [scripts/school/fire/fire_floor.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/fire_floor.gd), [scripts/school/fire/smoke_flow.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/fire/smoke_flow.gd)
- Unity: Подобрать VFX и нативное управление распространением; сделать отдельную сцену, не переносить сетку без причины.
- Приёмка: Видно развитие огня и дым; сохранена проходимость, частичное разрушение и лимиты проверены.

### 🚪 I-19 · Двери и проходимые проёмы
**Физика окружения · Реализовать нативно · Решение не принято**

- Зачем: Физически понятные двери: открываются, реагируют на воздействие, не блокируют игрока ошибочно.
- Источник (След в исходниках): [scripts/school/door_leaf.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/door_leaf.gd), [scripts/school/door_use.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/school/door_use.gd)
- Unity: Переиспользовать модели; префаб петли/состояния/коллайдеры, интеграция со сценой.
- Приёмка: Можно открыть и пройти, разрушенная дверь не оставляет невидимый блокер, сброс работает.

### 🔊 I-20 · Звук машин, шагов и пространства
**Звук и постановка · Переиспользовать контент · Решение не принято**

- Зачем: Мотор меняется с движением, разные поверхности и помещения звучат по-разному; голос не теряется.
- Источник (След в исходниках): [scripts/sound/car/audio.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/sound/car/audio.gd), [scripts/sound/footsteps.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/sound/footsteps.gd), [scripts/sound/buses.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/sound/buses.gd)
- Unity: Сравнить имеющиеся записи и альтернативы; AudioMixer, 3D AudioSource, звук по событиям и поверхностям.
- Приёмка: В наушниках различимы мотор/тормоза/контакты и шаги; нет резких пиков; голос отдельно регулируется.

### 🕺 I-21 · Модели людей и анимации
**Персонажи и физика · Переиспользовать контент · Решение не принято**

- Зачем: Выразительные взрослые персонажи, естественная локомоция, совместимые скелеты и одежда.
- Источник (След в исходниках): [assets/characters](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/assets/characters), [docs/streams/anim.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/anim.md), [docs/streams/people.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/people.md)
- Unity: Сравнить текущие модели и Humanoid-совместимые альтернативы; переносить подходящие исходные модели/клипы, не .res.
- Приёмка: Модели без сломанных материалов, ригов и деформаций; переходы анимаций корректны.

## P2 · Расширение

### 🧩 I-16 · Отдельные физические части персонажа
**Персонажи и физика · Отдельно согласовать · Решение не принято**

- Зачем: Отделяемые части вымышленного персонажа как отдельная визуальная механика; владелец назвал направление, объём и необходимость ещё согласовать.
- Источник (Ориентир владельца + исходники): [scripts/arrival/limb.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/arrival/limb.gd)
- Unity: Сначала отдельно утвердить художественные границы, собрать только изолированный тест на модульном манекене после согласования.
- Приёмка: Части корректно восстанавливаются при сбросе, другие экземпляры модели не меняются.

### 🎬 I-22 · Свободное вступление и постановка
**Звук и постановка · Отдельно согласовать · Решение не принято**

- Зачем: Поездка, переход к свободному управлению и сцена без лишнего ожидания; точный сюжет — решение владельца.
- Источник (След в исходниках): [scripts/arrival/free_roam.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/arrival/free_roam.gd), [scripts/story/cutscenes/timeline.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/story/cutscenes/timeline.gd), [HANDOFF.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/HANDOFF.md)
- Unity: Переиспользовать план и игровые места; Unity Timeline/Cinemachine, только согласованные сцены.
- Приёмка: Можно пропустить постановку и вернуться к управлению без потерянных объектов и ввода.

### 💬 I-23 · Ярик — голос, лидер, сопровождение
**Звук и постановка · Отдельно согласовать · Решение не принято**

- Зачем: Ярик ведёт игрока, не перекрывает проход; записи голоса владельца и субтитры.
- Источник (След в исходниках): [scripts/yarik/yarik_leader.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/yarik/yarik_leader.gd), [docs/streams/story.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/docs/streams/story.md), [AGENTS.md](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/AGENTS.md)
- Unity: Согласовать сцену и реплики, сохранить оригинальные записи; нативные анимации и навигация.
- Приёмка: Спутник следует согласованному маршруту и не мешает управлению; голос/субтитры воспроизводятся.

### 💾 I-24 · Меню, настройки и контрольные точки
**Качество и производство · Реализовать нативно · Решение не принято**

- Зачем: Удобная пауза, настройки, продолжение после перезапуска.
- Источник (След в исходниках): [scripts/core/checkpoint_store.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/core/checkpoint_store.gd), [scripts/core/settings.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/core/settings.gd), [scripts/core/menu.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/core/menu.gd)
- Unity: Unity UI и сохранения значений; не переносить Godot UI-дерево.
- Приёмка: Пауза/продолжение, чувствительность, громкость и восстановление тестовой точки работают.

## P3 · Резерв

### 🧭 I-26 · Навигация и реакции NPC
**Персонажи и физика · Отдельно согласовать · Решение не принято**

- Зачем: Персонажи ориентируются в пространстве и изменяют поведение при событиях, не блокируют игрока.
- Источник (След в исходниках): [scripts/actors/police_ai.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/police_ai.gd), [scripts/actors/crowd.gd](https://github.com/rullina/kvartal01/blob/306f8876292e67c30eadc08cc65a255c08264e1c/scripts/actors/crowd.gd)
- Unity: Сначала согласовать игровые роли и сценарий; нативная навигация/анимации и безопасные нейтральные тесты.
- Приёмка: В отдельной тестовой сцене персонажи обходят препятствия и не застревают.

