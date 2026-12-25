# Kvartal 01 catalog of 39 3D environment assemblies

- **Repository** https://github.com/rullina/kvartal01
- **Scope** Steps 1–13 (`kvartal01_step01`..`kvartal01_step13`), reviewed `2026-12-17`.
- **Checks** Automated geometry checks found 0 degenerate triangles, finite coordinates, valid UV indices and consistent normals. All base/v2 assemblies rest at `Y_min = 0.000` except the intentional `0.023` m door gap on `corridor2f_door_leaf_pivot0_v2`. **Unity 6 URP import on Windows/RTX, material and PhysX setup and FPS measurements remain untested.**

## Import and acceptance

[Contact sheet of 41 models](environment-assets-preview.jpg) rendered in Blender from OBJs using basic MTL colors and illustrative scale.

1. Open `unity/Kvartal01` in Unity 6000.3.30f1 with URP and wait for sources to import from `Assets/Kvartal/Environment/Steps01_13`.
2. Run **Tools → Kvartal01 → Setup Imported Environment Pack (Unity 6 URP)**. The tool creates local materials and prefabs in `Assets/Generated/KvartalEnvironment`. Check for 41 prefabs, 118 boxes including two triggers and material warnings in Console.
3. Check mesh/box alignment on stairs, porch and door 203 leaf, including two rotated boxes. Verify scale, axis orientation, transparency, emission and colors. Pack includes roughness maps. URP materials still use scalar smoothness.
4. Assemble chosen prefabs in a test scene. Check PhysX, lighting and FPS on Windows. Configure HingeJoint for a separately placed door leaf, cloth and destruction bindings during scene assembly. Original door block already includes a baked leaf.

Acceptance corrected collider alignment on the separate door leaf, podium and mast. OBJ coordinates preserved.

## Totals

- **39 final assemblies** — 32 upgraded directly to `v2`, 1 split in `v2` into 2 prefabs (`stadium_podium_only_v2` + `stadium_floodlight_mast_only_v2`), 1 in `base` with separate companion door leaf `corridor2f_door_leaf_pivot0_v2` and 5 current at `base` including 3 from Step 13.
- **Triangle budget for current 39 assemblies** — 29,422 tris plus 212 tris in separate prefab `corridor2f_door_leaf_pivot0_v2` for `HingeJoint`.
- **Colliders** (`colliders` in `.meta.json`) — 39/39 assemblies.
- **Card and specification coverage** — `u23b-fracture-data` 39/39, `u20-district-data` 18/39, `SCENARIO.md` 9/39, `cloth203` 1/39.
- **By zone** — `corridor_2f` (3), `district_residential` (8), `room_203` (6), `school_roof` (3), `stadium` (4), `stairwell_roof` (3), `yard_entries` (9), `yard_facade` (3).

## Assemblies 1–39

| # | Step | Zone | Assembly ID | Current version | Tris | Dimensions (W×H×D) | Role | Colliders | Destruction / materials | Cards |
|---:|:---:|---|---|---|---:|---|---|---|---|---|
| 1 | 01 | `room_203` | `room203_barricade_desk_cluster` | v2 (Step 2) | 1060 | 1.50×1.11×1.75 m | `tactical_low_cover_barricade` | Yes (3 Box) | furniture:`barricade_desk`, 330 hp, breakup 6 | `u23b-fracture-data` |
| 2 | 01 | `room_203` | `room203_chalkboard_wall_unit` | v2 (Step 2) | 896 | 3.17×2.55×0.43 m | `classroom_front_wall_focal_prop` | Yes (5 Box) | breakable lamp (proposed) | `u23b-fracture-data` |
| 3 | 01 | `room_203` | `room203_school_desk_chair_set` | v2 (Step 2) | 672 | 0.97×0.83×1.22 m | `classroom_desk_and_chairs_set (adult scale, missing role field in metadata)` | Yes (9 Box) | furniture:`school_desk`/`school_chair` (unbreakable, dynamic) | `u23b-fracture-data` |
| 4 | 02 | `room_203` | `room203_bookcase_cabinet_wall` | v2 (Step 3) | 1164 | 1.20×1.85×0.54 m | `high_cover_furniture_breakable_glass` | Yes (3 Box) | breakable submeshes (2) | `u23b-fracture-data` |
| 5 | 02 | `room_203` | `room203_teacher_desk_radio_kit` | v2 (Step 3) | 1344 | 1.25×1.30×1.92 m | `story_focal_prop_radio_broadcast` | Yes (4 Box) | materials `wood_furniture`, `metal_case` | `u23b-fracture-data`, `SCENARIO.md` |
| 6 | 02 | `room_203` | `room203_window_tulle_bay` | v2 (Step 3) | 1096 | 1.92×2.96×0.50 m | `combat_window_and_cloth203_anchor` | Yes (4 Box) | breakable glass (4) | `u23b-fracture-data`, `cloth203` |
| 7 | 03 | `corridor_2f` | `corridor2f_door_block_203` | base (Step 3) + companion `corridor2f_door_leaf_pivot0_v2` (Step 4) | 560 (+212 leaf v2) | 1.49×2.64×0.56 m (leaf v2: 1.22×2.31×0.18 m) | `combat_story_door_block` | Yes (4 Box block + 1 Box leaf) | furniture:`door_leaf` (HingeJoint, can be knocked out) | `u23b-fracture-data` |
| 8 | 03 | `corridor_2f` | `corridor2f_fire_cabinet_bench` | v2 (Step 4) | 766 | 2.15×1.80×0.43 m | `corridor_props_and_destructible_bench` | Yes (3 Box) | furniture:`bench`, breakable submeshes (1) | `u23b-fracture-data` |
| 9 | 03 | `corridor_2f` | `corridor2f_wall_bay_panelled` | base (Step 3) | 360 | 4.00×3.60×1.26 m | `modular_corridor_wall_4m` | Yes (2 Box) | breakable submeshes (1) | `u23b-fracture-data` |
| 10 | 04 | `stairwell_roof` | `stairwell_flight_landing_185` | v2 (Step 5) | 804 | 1.85×2.53×4.45 m | `modular_concrete_stair_flight` | Yes (4 Box) | materials `concrete_slab`, `metal_frame` | `u23b-fracture-data` |
| 11 | 04 | `stairwell_roof` | `stairwell_roof_hatch_assembly` | v2 (Step 5) | 1054 | 2.32×4.18×1.42 m | `story_roof_access_ladder_hatch` | Yes (4 Box, including 1 trigger) | materials `concrete_slab`, `metal_heavy_bulletproof` | `u23b-fracture-data`, `SCENARIO.md` |
| 12 | 04 | `stairwell_roof` | `stairwell_utility_door_panel` | v2 (Step 5) | 484 | 1.74×2.55×0.73 m | `utility_door_and_power_cutoff_panel` | Yes (2 Box) | materials `metal_frame` | `u23b-fracture-data`, `SCENARIO.md` |
| 13 | 05 | `yard_entries` | `yard_panel_building_entry_canopy` | v2 (Step 6) | 630 | 4.68×3.10×1.64 m | `residential_panel_building_entrance` | Yes (3 Box) | furniture:`bench` | `u23b-fracture-data` |
| 14 | 05 | `yard_entries` | `yard_school_main_entrance_porch` | v2 (Step 6) | 854 | 3.94×3.60×2.62 m | `school_main_entrance_porch` | Yes (3 Box) | breakable submeshes (2) | `u23b-fracture-data`, `SCENARIO.md` |
| 15 | 05 | `yard_entries` | `yard_tactical_cover_containers_blocks` | v2 (Step 6) | 764 | 2.83×4.48×1.65 m | `yard_cover_and_lighting_cluster` | Yes (3 Box) | furniture:`blocks` (split 4) | `u20-district-data`, `u23b-fracture-data` |
| 16 | 06 | `stadium` | `stadium_bleacher_section_74` | v2 (Step 7) | 2360 | 4.20×2.62×3.48 m | `modular_stadium_bleacher_24_seats` | Yes (4 Box) | seats `plastic_destructible` | `u23b-fracture-data`, `SCENARIO.md` |
| 17 | 06 | `stadium` | `stadium_podium_mic_floodlight` | v2 (Step 7, split into `stadium_podium_only_v2` + `stadium_floodlight_mast_only_v2`) | 488 | podium 2.54×1.60×1.60 m, mast 1.72×5.33×0.68 m | `story_finale_podium_and_floodlight` | Yes (4 Box across two prefabs) | materials `wood_furniture`, `metal_heavy_bulletproof` | `u23b-fracture-data`, `SCENARIO.md` |
| 18 | 06 | `stadium` | `stadium_scoreboard_74_74` | base (Step 6) | 254 | 3.94×4.63×0.64 m | `story_finale_scoreboard_landmark` | Yes (3 Box) | materials `metal_heavy_bulletproof`, `scoreboard_led_74` | `u23b-fracture-data`, `SCENARIO.md` |
| 19 | 07 | `school_roof` | `roof_antenna_broadcast_rig` | v2 (Step 8) | 588 | 2.27×4.62×2.08 m | `story_roof_broadcast_antenna` | Yes (3 Box) | materials `metal_heavy_bulletproof` | `u23b-fracture-data`, `SCENARIO.md` |
| 20 | 07 | `school_roof` | `roof_destructible_supply_cluster` | v2 (Step 8) | 660 | 2.26×0.99×1.98 m | `destructible_roof_props_cluster` | Yes (3 Box) | furniture:`roof_crate`/`roof_felt`/`roof_pallet` | `u23b-fracture-data` |
| 21 | 07 | `school_roof` | `roof_vent_shaft_parapet` | v2 (Step 8) | 300 | 3.64×1.78×1.76 m | `rooftop_low_and_high_combat_cover` | Yes (3 Box) | materials `brick_exterior`, `metal_frame` | `u23b-fracture-data` |
| 22 | 08 | `yard_facade` | `facade_fire_escape_ladder_school` | v2 (Step 9) | 1932 | 1.30×5.47×1.29 m | `exterior_fire_escape_ladder` | Yes (2 Box, including 1 trigger) | materials `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 23 | 08 | `yard_facade` | `yard_school_fence_gate_section` | v2 (Step 9) | 784 | 5.78×2.06×0.91 m | `school_perimeter_fence_and_gate` | Yes (3 Box) | materials `brick_exterior`, `metal_frame` | `u20-district-data`, `u23b-fracture-data` |
| 24 | 08 | `yard_facade` | `yard_sidewalk_curb_road_lamp` | v2 (Step 9) | 496 | 4.00×5.15×2.65 m | `modular_road_curb_and_utility_pole` | Yes (3 Box) | materials `concrete_slab` | `u20-district-data`, `u23b-fracture-data` |
| 25 | 09 | `district_residential` | `district_bus_stop_shelter_night` | v2 (Step 10) | 442 | 4.54×2.98×1.99 m | `night_bus_stop_landmark` | Yes (3 Box) | breakable submeshes (2) | `u20-district-data`, `u23b-fracture-data` |
| 26 | 09 | `district_residential` | `district_panel_facade_balcony_bay` | v2 (Step 10) | 544 | 4.20×5.60×1.32 m | `modular_5storey_panel_facade` | Yes (2 Box) | materials `concrete_slab` | `u20-district-data`, `u23b-fracture-data` |
| 27 | 09 | `district_residential` | `district_transformer_substation_tp` | v2 (Step 10) | 622 | 4.02×3.60×3.42 m | `yard_high_cover_substation` | Yes (1 Box) | materials `brick_exterior`, `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 28 | 10 | `district_residential` | `district_press_kiosk_night` | v2 (Step 11) | 338 | 2.82×3.02×2.27 m | `night_kiosk_landmark_cover` | Yes (1 Box) | breakable submeshes (1) | `u20-district-data`, `u23b-fracture-data` |
| 29 | 10 | `district_residential` | `district_road_sign_parking_barrier` | v2 (Step 11) | 598 | 3.40×2.80×1.20 m | `street_signage_and_parking_barrier` | Yes (2 Box) | materials `metal_hollow_thin` | `u20-district-data`, `u23b-fracture-data` |
| 30 | 10 | `district_residential` | `district_telecom_cabinet_payphone` | v2 (Step 11) | 360 | 2.20×2.09×0.88 m | `street_utility_and_landmark_prop` | Yes (3 Box) | materials `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 31 | 11 | `yard_entries` | `yard_bench_concrete_planter` | v2 (Step 12) | 532 | 3.40×1.02×1.32 m | `courtyard_seating_and_low_cover` | Yes (2 Box) | materials `wood_furniture`, `concrete_slab` | `u20-district-data`, `u23b-fracture-data` |
| 32 | 11 | `yard_entries` | `yard_dumpster_enclosure_canopy` | v2 (Step 12) | 790 | 4.26×2.78×2.52 m | `courtyard_waste_bay_cover` | Yes (4 Box) | materials `metal_hollow_thin`, `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 33 | 11 | `yard_entries` | `yard_entrance_mailboxes_intercom` | v2 (Step 12) | 522 | 2.60×2.70×0.48 m | `entrance_vestibule_detail_module` | Yes (2 Box) | materials `metal_hollow_thin` | `u20-district-data`, `u23b-fracture-data` |
| 34 | 12 | `yard_entries` | `entry_electrical_panel_landing` | v2 (Step 13) | 458 | 2.80×2.84×1.00 m | `stairwell_landing_electrical_module` | Yes (2 Box) | materials `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 35 | 12 | `yard_entries` | `yard_carpet_beater_drying_rack` | v2 (Step 13) | 816 | 2.93×2.21×1.20 m | `courtyard_landmark_prop` | Yes (3 Box) | materials `metal_hollow_thin` | `u20-district-data`, `u23b-fracture-data` |
| 36 | 12 | `yard_entries` | `yard_metal_garage_box` | v2 (Step 13) | 466 | 3.30×2.54×5.21 m | `yard_high_cover_garage` | Yes (1 Box) | materials `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 37 | 13 | `district_residential` | `district_heating_pipes_supports` | base (Step 13) | 680 | 4.60×3.20×1.18 m | `overhead_heating_pipeline_landmark` | Yes (3 Box) | materials `concrete_slab`, `metal_heavy_bulletproof` | `u20-district-data`, `u23b-fracture-data` |
| 38 | 13 | `district_residential` | `district_po2_concrete_fence_bay` | base (Step 13) | 948 | 4.32×2.67×0.86 m | `iconic_po2_perimeter_high_cover` | Yes (1 Box) | materials `concrete_slab` | `u20-district-data`, `u23b-fracture-data` |
| 39 | 13 | `stadium` | `stadium_football_goal_net` | base (Step 13) | 936 | 3.08×2.04×1.12 m | `stadium_field_goal_landmark` | Yes (3 Box) | materials `metal_hollow_thin` | `u23b-fracture-data`, `SCENARIO.md` |

## Revision notes

1. `room203_school_desk_chair_set` (Step 1 / v2 in Step 2) lacks the key in `.meta.json`. For `role` add `classroom_desk_and_chairs_set` at import if possible.
2. `corridor2f_door_block_203` (Step 3) keeps the frame at `base`. For `HingeJoint` physics Step 4 added separate leaf prefab `corridor2f_door_leaf_pivot0_v2` (212 tris, pivot at `(0,0,0)`, intentional gap `ground_y_min = 0.023` m).
3. `stadium_podium_mic_floodlight` (Step 6) split in Step 7 into independent prefabs `stadium_podium_only_v2` (328 tris) and `stadium_floodlight_mast_only_v2` (160 tris) for flexible stadium placement.
4. 3 Step 13 assemblies (`district_heating_pipes_supports`, `district_po2_concrete_fence_bay`, `stadium_football_goal_net`) remain at `base` pending Step 14 self-review.
