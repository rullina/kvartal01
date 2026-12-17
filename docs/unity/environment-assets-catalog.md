# Сводный каталог 39 3D-комплексов окружения «Квартал 01»

- **Репозиторий:** https://github.com/rullina/kvartal01
- **Охват:** Шаги 1–13 (`kvartal01_step01`..`kvartal01_step13`), дата ревизии `2026-12-17`.
- **Статус проверки Unity:** геометрия проверена программно (0 вырожденных треугольников, конечные координаты, корректные индексы UV и согласованные нормали, опора `Y_min = 0.000` у всех базовых/v2-сборок, кроме намеренного дверного зазора `0.023` м у `corridor2f_door_leaf_pivot0_v2`). **Импорт в Unity 6 URP на Windows/RTX, настройка материалов/PhysX и замеры FPS не запускались.**

## Импорт и приёмка

[Контактный лист 41 модели](environment-assets-preview.jpg) снят в Blender из OBJ с базовыми цветами MTL в условном масштабе.

1. Открыть `unity/Kvartal01` в Unity 6000.3.30f1 с URP и дождаться импорта исходников из `Assets/Kvartal/Environment/Steps01_13`.
2. В Unity запустить **Tools → Kvartal01 → Setup Imported Environment Pack (Unity 6 URP)**. Инструмент создаёт локальные материалы и префабы в `Assets/Generated/KvartalEnvironment`. Сверить число префабов (41), число боксов (118, в том числе два триггера) и предупреждения о материалах в Console.
3. Проверить совпадение мешей и боксов на лестнице, крыльце и полотне двери 203, включая два поворотных бокса, масштаб, ориентацию осей, прозрачность, эмиссию и цвета. Карты шероховатости идут в пакете, URP-материалы пока используют скалярный smoothness.
4. Собрать выбранные префабы в тестовой сцене, проверить PhysX, освещение и FPS под Windows. Крепление отдельно размещённого полотна через HingeJoint, ткань и привязка к разрушаемости настраиваются при сборке сцены. Исходный блок двери уже содержит запечённое полотно.

При приёмке исправлены геометрические привязки коллайдеров отдельного полотна, подиума и мачты. Координаты в OBJ сохранены.

## Сводные показатели

- **Всего финальных комплексов:** 39 (из них 32 обновлены напрямую до `v2`, 1 разделён в `v2` на 2 отдельных префаба — `stadium_podium_only_v2` + `stadium_floodlight_mast_only_v2`, 1 в `base` с отдельным компаньон-префабом полотна `corridor2f_door_leaf_pivot0_v2`, и 5 актуальны в версии `base`, включая 3 комплекса Шага 13).
- **Суммарный бюджет треугольников (актуальные версии 39 комплексов):** 29 422 tris (плюс 212 tris отдельного префаба `corridor2f_door_leaf_pivot0_v2` для `HingeJoint`).
- **Коллайдеры (`colliders` в `.meta.json`):** 39/39 комплексов.
- **Привязка к карточкам и спецификациям:** `u23b-fracture-data` — 39/39, `u20-district-data` — 18/39, `SCENARIO.md` — 9/39, `cloth203` — 1/39.
- **Распределение по зонам:** `corridor_2f` (3), `district_residential` (8), `room_203` (6), `school_roof` (3), `stadium` (4), `stairwell_roof` (3), `yard_entries` (9), `yard_facade` (3).

## Полная таблица комплексов (1–39)

| # | Шаг | Зона | ID комплекса | Актуальная версия | Tris | Габариты (Ш×В×Г) | Назначение / роль | Коллайдеры | Разрушаемость / материалы | Привязка к карточкам |
|---:|:---:|---|---|---|---:|---|---|---|---|---|
| 1 | 01 | `room_203` | `room203_barricade_desk_cluster` | v2 (Шаг 2) | 1060 | 1.50×1.11×1.75 м | `tactical_low_cover_barricade` | Да (3 Box) | furniture:`barricade_desk`, 330 hp, breakup 6 | `u23b-fracture-data` |
| 2 | 01 | `room_203` | `room203_chalkboard_wall_unit` | v2 (Шаг 2) | 896 | 3.17×2.55×0.43 м | `classroom_front_wall_focal_prop` | Да (5 Box) | разбиваемая лампа (proposed) | `u23b-fracture-data` |
| 3 | 01 | `room_203` | `room203_school_desk_chair_set` | v2 (Шаг 2) | 672 | 0.97×0.83×1.22 м | `classroom_desk_and_chairs_set (взрослый масштаб, без поля role в meta)` | Да (9 Box) | furniture:`school_desk`/`school_chair` (unbreakable, dynamic) | `u23b-fracture-data` |
| 4 | 02 | `room_203` | `room203_bookcase_cabinet_wall` | v2 (Шаг 3) | 1164 | 1.20×1.85×0.54 м | `high_cover_furniture_breakable_glass` | Да (3 Box) | разбиваемые субмеши (2) | `u23b-fracture-data` |
| 5 | 02 | `room_203` | `room203_teacher_desk_radio_kit` | v2 (Шаг 3) | 1344 | 1.25×1.30×1.92 м | `story_focal_prop_radio_broadcast` | Да (4 Box) | материалы: `wood_furniture`, `metal_case` | `u23b-fracture-data`, `SCENARIO.md` |
| 6 | 02 | `room_203` | `room203_window_tulle_bay` | v2 (Шаг 3) | 1096 | 1.92×2.96×0.50 м | `combat_window_and_cloth203_anchor` | Да (4 Box) | разбиваемое стекло (4) | `u23b-fracture-data`, `cloth203` |
| 7 | 03 | `corridor_2f` | `corridor2f_door_block_203` | base (Шаг 3) + компаньон `corridor2f_door_leaf_pivot0_v2` (Шаг 4) | 560 (+212 полотно v2) | 1.49×2.64×0.56 м (полотно v2: 1.22×2.31×0.18 м) | `combat_story_door_block` | Да (4 Box блока + 1 Box полотна) | furniture:`door_leaf` (HingeJoint, выбиваемая) | `u23b-fracture-data` |
| 8 | 03 | `corridor_2f` | `corridor2f_fire_cabinet_bench` | v2 (Шаг 4) | 766 | 2.15×1.80×0.43 м | `corridor_props_and_destructible_bench` | Да (3 Box) | furniture:`bench`; разбиваемые субмеши (1) | `u23b-fracture-data` |
| 9 | 03 | `corridor_2f` | `corridor2f_wall_bay_panelled` | base (Шаг 3) | 360 | 4.00×3.60×1.26 м | `modular_corridor_wall_4m` | Да (2 Box) | разбиваемые субмеши (1) | `u23b-fracture-data` |
| 10 | 04 | `stairwell_roof` | `stairwell_flight_landing_185` | v2 (Шаг 5) | 804 | 1.85×2.53×4.45 м | `modular_concrete_stair_flight` | Да (4 Box) | материалы: `concrete_slab`, `metal_frame` | `u23b-fracture-data` |
| 11 | 04 | `stairwell_roof` | `stairwell_roof_hatch_assembly` | v2 (Шаг 5) | 1054 | 2.32×4.18×1.42 м | `story_roof_access_ladder_hatch` | Да (4 Box, из них 1 trigger) | материалы: `concrete_slab`, `metal_heavy_bulletproof` | `u23b-fracture-data`, `SCENARIO.md` |
| 12 | 04 | `stairwell_roof` | `stairwell_utility_door_panel` | v2 (Шаг 5) | 484 | 1.74×2.55×0.73 м | `utility_door_and_power_cutoff_panel` | Да (2 Box) | материалы: `metal_frame` | `u23b-fracture-data`, `SCENARIO.md` |
| 13 | 05 | `yard_entries` | `yard_panel_building_entry_canopy` | v2 (Шаг 6) | 630 | 4.68×3.10×1.64 м | `residential_panel_building_entrance` | Да (3 Box) | furniture:`bench` | `u23b-fracture-data` |
| 14 | 05 | `yard_entries` | `yard_school_main_entrance_porch` | v2 (Шаг 6) | 854 | 3.94×3.60×2.62 м | `school_main_entrance_porch` | Да (3 Box) | разбиваемые субмеши (2) | `u23b-fracture-data`, `SCENARIO.md` |
| 15 | 05 | `yard_entries` | `yard_tactical_cover_containers_blocks` | v2 (Шаг 6) | 764 | 2.83×4.48×1.65 м | `yard_cover_and_lighting_cluster` | Да (3 Box) | furniture:`blocks` (split 4) | `u20-district-data`, `u23b-fracture-data` |
| 16 | 06 | `stadium` | `stadium_bleacher_section_74` | v2 (Шаг 7) | 2360 | 4.20×2.62×3.48 м | `modular_stadium_bleacher_24_seats` | Да (4 Box) | сиденья `plastic_destructible` | `u23b-fracture-data`, `SCENARIO.md` |
| 17 | 06 | `stadium` | `stadium_podium_mic_floodlight` | v2 (Шаг 7, сплит: `stadium_podium_only_v2` + `stadium_floodlight_mast_only_v2`) | 488 | подиум 2.54×1.60×1.60 м; мачта 1.72×5.33×0.68 м | `story_finale_podium_and_floodlight` | Да (4 Box на два префаба) | материалы: `wood_furniture`, `metal_heavy_bulletproof` | `u23b-fracture-data`, `SCENARIO.md` |
| 18 | 06 | `stadium` | `stadium_scoreboard_74_74` | base (Шаг 6) | 254 | 3.94×4.63×0.64 м | `story_finale_scoreboard_landmark` | Да (3 Box) | материалы: `metal_heavy_bulletproof`, `scoreboard_led_74` | `u23b-fracture-data`, `SCENARIO.md` |
| 19 | 07 | `school_roof` | `roof_antenna_broadcast_rig` | v2 (Шаг 8) | 588 | 2.27×4.62×2.08 м | `story_roof_broadcast_antenna` | Да (3 Box) | материалы: `metal_heavy_bulletproof` | `u23b-fracture-data`, `SCENARIO.md` |
| 20 | 07 | `school_roof` | `roof_destructible_supply_cluster` | v2 (Шаг 8) | 660 | 2.26×0.99×1.98 м | `destructible_roof_props_cluster` | Да (3 Box) | furniture:`roof_crate`/`roof_felt`/`roof_pallet` | `u23b-fracture-data` |
| 21 | 07 | `school_roof` | `roof_vent_shaft_parapet` | v2 (Шаг 8) | 300 | 3.64×1.78×1.76 м | `rooftop_low_and_high_combat_cover` | Да (3 Box) | материалы: `brick_exterior`, `metal_frame` | `u23b-fracture-data` |
| 22 | 08 | `yard_facade` | `facade_fire_escape_ladder_school` | v2 (Шаг 9) | 1932 | 1.30×5.47×1.29 м | `exterior_fire_escape_ladder` | Да (2 Box, из них 1 trigger) | материалы: `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 23 | 08 | `yard_facade` | `yard_school_fence_gate_section` | v2 (Шаг 9) | 784 | 5.78×2.06×0.91 м | `school_perimeter_fence_and_gate` | Да (3 Box) | материалы: `brick_exterior`, `metal_frame` | `u20-district-data`, `u23b-fracture-data` |
| 24 | 08 | `yard_facade` | `yard_sidewalk_curb_road_lamp` | v2 (Шаг 9) | 496 | 4.00×5.15×2.65 м | `modular_road_curb_and_utility_pole` | Да (3 Box) | материалы: `concrete_slab` | `u20-district-data`, `u23b-fracture-data` |
| 25 | 09 | `district_residential` | `district_bus_stop_shelter_night` | v2 (Шаг 10) | 442 | 4.54×2.98×1.99 м | `night_bus_stop_landmark` | Да (3 Box) | разбиваемые субмеши (2) | `u20-district-data`, `u23b-fracture-data` |
| 26 | 09 | `district_residential` | `district_panel_facade_balcony_bay` | v2 (Шаг 10) | 544 | 4.20×5.60×1.32 м | `modular_5storey_panel_facade` | Да (2 Box) | материалы: `concrete_slab` | `u20-district-data`, `u23b-fracture-data` |
| 27 | 09 | `district_residential` | `district_transformer_substation_tp` | v2 (Шаг 10) | 622 | 4.02×3.60×3.42 м | `yard_high_cover_substation` | Да (1 Box) | материалы: `brick_exterior`, `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 28 | 10 | `district_residential` | `district_press_kiosk_night` | v2 (Шаг 11) | 338 | 2.82×3.02×2.27 м | `night_kiosk_landmark_cover` | Да (1 Box) | разбиваемые субмеши (1) | `u20-district-data`, `u23b-fracture-data` |
| 29 | 10 | `district_residential` | `district_road_sign_parking_barrier` | v2 (Шаг 11) | 598 | 3.40×2.80×1.20 м | `street_signage_and_parking_barrier` | Да (2 Box) | материалы: `metal_hollow_thin` | `u20-district-data`, `u23b-fracture-data` |
| 30 | 10 | `district_residential` | `district_telecom_cabinet_payphone` | v2 (Шаг 11) | 360 | 2.20×2.09×0.88 м | `street_utility_and_landmark_prop` | Да (3 Box) | материалы: `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 31 | 11 | `yard_entries` | `yard_bench_concrete_planter` | v2 (Шаг 12) | 532 | 3.40×1.02×1.32 м | `courtyard_seating_and_low_cover` | Да (2 Box) | материалы: `wood_furniture`, `concrete_slab` | `u20-district-data`, `u23b-fracture-data` |
| 32 | 11 | `yard_entries` | `yard_dumpster_enclosure_canopy` | v2 (Шаг 12) | 790 | 4.26×2.78×2.52 м | `courtyard_waste_bay_cover` | Да (4 Box) | материалы: `metal_hollow_thin`, `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 33 | 11 | `yard_entries` | `yard_entrance_mailboxes_intercom` | v2 (Шаг 12) | 522 | 2.60×2.70×0.48 м | `entrance_vestibule_detail_module` | Да (2 Box) | материалы: `metal_hollow_thin` | `u20-district-data`, `u23b-fracture-data` |
| 34 | 12 | `yard_entries` | `entry_electrical_panel_landing` | v2 (Шаг 13) | 458 | 2.80×2.84×1.00 м | `stairwell_landing_electrical_module` | Да (2 Box) | материалы: `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 35 | 12 | `yard_entries` | `yard_carpet_beater_drying_rack` | v2 (Шаг 13) | 816 | 2.93×2.21×1.20 м | `courtyard_landmark_prop` | Да (3 Box) | материалы: `metal_hollow_thin` | `u20-district-data`, `u23b-fracture-data` |
| 36 | 12 | `yard_entries` | `yard_metal_garage_box` | v2 (Шаг 13) | 466 | 3.30×2.54×5.21 м | `yard_high_cover_garage` | Да (1 Box) | материалы: `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 37 | 13 | `district_residential` | `district_heating_pipes_supports` | base (Шаг 13) | 680 | 4.60×3.20×1.18 м | `overhead_heating_pipeline_landmark` | Да (3 Box) | материалы: `concrete_slab`, `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 38 | 13 | `district_residential` | `district_po2_concrete_fence_bay` | base (Шаг 13) | 948 | 4.32×2.67×0.86 м | `iconic_po2_perimeter_high_cover` | Да (1 Box) | материалы: `concrete_slab` | `u20-district-data`, `u23b-fracture-data` |
| 39 | 13 | `stadium` | `stadium_football_goal_net` | base (Шаг 13) | 936 | 3.08×2.04×1.12 м | `stadium_field_goal_landmark` | Да (3 Box) | материалы: `metal_hollow_thin` | `u23b-fracture-data`, `SCENARIO.md` |

## Примечания ревизии

1. `room203_school_desk_chair_set` (Шаг 1 / v2 в Шаге 2): в `.meta.json` отсутствует ключ `role` (рекомендуется добавить `classroom_desk_and_chairs_set` при импорте).
2. `corridor2f_door_block_203` (Шаг 3): дверная коробка остаётся в `base`, а для физики `HingeJoint` в Шаге 4 выпущен отдельный префаб полотна `corridor2f_door_leaf_pivot0_v2` (212 tris, pivot в `(0,0,0)`, намеренный зазор `ground_y_min = 0.023` м).
3. `stadium_podium_mic_floodlight` (Шаг 6): в Шаге 7 разделён на два независимых префаба `stadium_podium_only_v2` (328 tris) и `stadium_floodlight_mast_only_v2` (160 tris) для гибкой расстановки на стадионе.
4. 3 комплекса Шага 13 (`district_heating_pipes_supports`, `district_po2_concrete_fence_bay`, `stadium_football_goal_net`) находятся в версии `base` и ожидают прохода самокритики в Шаге 14.
