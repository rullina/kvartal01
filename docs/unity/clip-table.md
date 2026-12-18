# Таблица клипов Rocketbox → Humanoid (U-30)

Репозиторий: rullina/kvartal01. Генерируется командой `python3 tools/unity-clips/clip_table.py build` из `tests/vectors/clips.json` (выгрузка из Godot 4.6.2-stable (official)) и обхода скриптов. Полная таблица: [clip-table.csv](clip-table.csv). Вручную не править.

Клипов: 57 (rb 14, cb 43); используются кодом: 47, не используются: 10.

Имя клипа в Unity: `<библиотека>_<имя в Godot>` (слэш в имени ассета нельзя). Библиотека `rb` — `rocketbox_anims.res` (у толпы она называется `crowd`), `cb` — `rocketbox_combat.res`.

## Клипы, которые код использует

| Клип в Unity | Длина, с | Кто использует | Где в коде | Дорожки вне Humanoid (в CSV поимённо) |
|---|---|---|---|---|
| `rb_f_idle_nervous_01` | 46.1667 | моделей: 6; Female_Adult_01 (толпа); Female_Adult_02 (толпа); Female_Adult_04 (толпа); Female_Adult_07 (толпа); Female_Adult_13 (толпа); Female_Adult_17 (толпа) | scripts/actors/actor.gd:775; scripts/arrival/audience.gd:147 | корень Bip01, лицо: 25 |
| `rb_f_idle_neutral_01` | 15.5333 | моделей: 6 | scripts/actors/actor.gd:777 | корень Bip01, лицо: 19 |
| `rb_f_run_fast_01` | 0.7000 | моделей: 6 | scripts/actors/actor.gd:813 | корень Bip01 |
| `rb_f_run_neutral` | 0.8333 | моделей: 6; Female_Adult_01 (толпа); Female_Adult_02 (толпа); Female_Adult_04 (толпа); Female_Adult_07 (толпа); Female_Adult_13 (толпа); Female_Adult_17 (толпа) | scripts/actors/actor.gd:809; scripts/arrival/audience.gd:147 | корень Bip01 |
| `rb_f_walk_neutral` | 1.2333 | моделей: 6 | scripts/actors/actor.gd:805 | корень Bip01, лицо: 3 |
| `rb_m_crouch_idle` | 6.8667 | моделей: 21 | scripts/actors/actor.gd:571; scripts/actors/actor.gd:794; scripts/actors/actor.gd:803; unity/Kvartal01/Assets/Kvartal/DemoReactions/Rig/Source~/extract.gd:9 | корень Bip01, лицо: 4 |
| `rb_m_idle_look_around_01` | 4.6333 | моделей: 4 (Male_Adult_04, Male_Adult_06, Male_Adult_08, Male_Adult_13) | scripts/actors/actor.gd:777; unity/Kvartal01/Assets/Kvartal/DemoReactions/Rig/Source~/extract.gd:6 | корень Bip01, лицо: 25 |
| `rb_m_idle_nervous_01` | 30.9000 | моделей: 15; Male_Adult_01 (толпа); Male_Adult_03 (толпа); Male_Adult_04 (толпа); Male_Adult_06 (толпа); Male_Adult_07 (толпа); Male_Adult_08 (толпа); Male_Adult_09 (толпа); Male_Adult_10 (толпа); Male_Adult_12 (толпа); Male_Adult_13 (толпа); Male_Adult_18 (толпа) | scripts/actors/actor.gd:775; scripts/arrival/audience.gd:147 | корень Bip01, лицо: 25 |
| `rb_m_idle_neutral_01` | 11.6667 | моделей: 11 | scripts/actors/actor.gd:777; scripts/actors/actor.gd:778 | корень Bip01, лицо: 23 |
| `rb_m_run_fast_01` | 0.6000 | моделей: 15 | scripts/actors/actor.gd:813 | корень Bip01 |
| `rb_m_run_neutral` | 0.7667 | моделей: 15; Male_Adult_01 (толпа); Male_Adult_03 (толпа); Male_Adult_04 (толпа); Male_Adult_06 (толпа); Male_Adult_07 (толпа); Male_Adult_08 (толпа); Male_Adult_09 (толпа); Male_Adult_10 (толпа); Male_Adult_12 (толпа); Male_Adult_13 (толпа); Male_Adult_18 (толпа) | scripts/actors/actor.gd:809; scripts/arrival/audience.gd:147 | корень Bip01, лицо: 4 |
| `rb_m_walk_fast_01` | 1.0667 | моделей: 4 (Police_Male_01, Police_Male_02, Police_Male_03, Security_Male_01) | scripts/actors/actor.gd:805 | корень Bip01, лицо: 6 |
| `rb_m_walk_neutral` | 1.0667 | моделей: 11 | scripts/actors/actor.gd:805 | корень Bip01, лицо: 1 |
| `cb_ar_aim` | 2.3333 | моделей: 4 (Police_Male_01, Police_Male_02, Police_Male_03, Security_Male_01) | scripts/actors/actor.gd:800; unity/Kvartal01/Assets/Kvartal/DemoReactions/Rig/Source~/extract.gd:10 | корень Bip01, лицо: 25 |
| `cb_ar_shoot` | 0.8000 | моделей: 2 (Police_Male_01, Police_Male_02) | scripts/actors/actor.gd:800 | корень Bip01, лицо: 25 |
| `cb_crouch_aim` | 2.3333 | моделей: 4 (Police_Male_01, Police_Male_02, Police_Male_03, Security_Male_01) | scripts/actors/actor.gd:800 | корень Bip01, лицо: 25 |
| `cb_crouch_idle` | 2.9333 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_crouch_shoot` | 0.8000 | моделей: 2 (Police_Male_01, Police_Male_02) | scripts/actors/actor.gd:800 | корень Bip01, лицо: 25 |
| `cb_crouch_walk` | 2.0000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_death_a` | 0.7333 | actor (смерть) | scripts/actors/actor.gd:633 | корень Bip01, лицо: 25 |
| `cb_death_b` | 0.6667 | actor (смерть) | scripts/actors/actor.gd:633 | корень Bip01, лицо: 25 |
| `cb_death_c` | 1.5667 | actor (смерть) | scripts/actors/actor.gd:633 | корень Bip01, лицо: 25 |
| `cb_death_d` | 2.4000 | actor (смерть) | scripts/actors/actor.gd:633 | корень Bip01, лицо: 25 |
| `cb_hit_a` | 0.6333 | actor (реакция на попадание) | scripts/actors/actor.gd:633 | корень Bip01, лицо: 25 |
| `cb_hit_b` | 0.8667 | actor (реакция на попадание) | scripts/actors/actor.gd:633 | корень Bip01, лицо: 25 |
| `cb_hit_chest` | 0.3333 | моделей: 4 (Female_Adult_01, Male_Adult_01, Police_Male_01, Police_Male_02); actor (реакция на попадание) | scripts/actors/actor.gd:633 | корень Bip01, лицо: 25 |
| `cb_hit_head` | 0.4333 | actor (реакция на попадание) | scripts/actors/actor.gd:633 | корень Bip01, лицо: 25 |
| `cb_idle` | 2.7000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_kneel_aim` | 2.3333 | моделей: 4 (Police_Male_01, Police_Male_02, Police_Male_03, Security_Male_01) | scripts/actors/actor.gd:800 | корень Bip01, лицо: 25 |
| `cb_kneel_shoot` | 0.8000 | моделей: 2 (Police_Male_01, Police_Male_02) | scripts/actors/actor.gd:800 | корень Bip01, лицо: 25 |
| `cb_run_backward` | 0.6000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_run_backwardleft` | 0.6000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_run_backwardright` | 0.6000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_run_forward` | 0.6000 | моделей: 4 (Police_Male_01, Police_Male_02, Police_Male_03, Security_Male_01); Police_Male_02 (тело игрока) | scripts/actors/actor.gd:807; scripts/weapons/body.gd:119; unity/Kvartal01/Assets/Kvartal/DemoReactions/Rig/Source~/extract.gd:8 | корень Bip01, лицо: 25 |
| `cb_run_forwardleft` | 0.6000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_run_forwardright` | 0.6000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_run_left` | 0.6000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_run_right` | 0.6000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_sprint` | 0.6667 | моделей: 17; Police_Male_02 (тело игрока) | scripts/actors/actor.gd:811; scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_walk_backward` | 0.8000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_walk_backwardleft` | 0.8000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_walk_backwardright` | 0.8000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_walk_forward` | 0.8000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119; unity/Kvartal01/Assets/Kvartal/DemoReactions/Rig/Source~/extract.gd:7 | корень Bip01, лицо: 25 |
| `cb_walk_forwardleft` | 0.8000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_walk_forwardright` | 0.8000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_walk_left` | 0.8000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |
| `cb_walk_right` | 0.8000 | Police_Male_02 (тело игрока) | scripts/weapons/body.gd:119 | корень Bip01, лицо: 25 |

## Клипы, которые ни один скрипт не выбирает

Остаются в библиотеках и в конвейере (U-02 выгружает все), но в Unity-вариант игры могут не входить до решения владельца направления.

- `rb_m_idle_angry_01`
- `cb_ar_reload`
- `cb_idle_mil`
- `cb_jog`
- `cb_kneel`
- `cb_knockback`
- `cb_pistol_aim`
- `cb_pistol_reload`
- `cb_pistol_shoot`
- `cb_roll`
