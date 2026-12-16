# Анимации

**Статус:** в работе

- 43 клипа в библиотеке `cb` на скелете Bip01: ar_aim/shoot/reload, присед и колено, hit_*, death_a..d, sprint, run/walk в 8 направлениях, pistol, roll, knockback. Лежат в `assets/characters/anims/rocketbox_combat.res`.
- Источники: Kevin Iglesias «Human Soldier Animations FREE» (бесплатно, в том числе коммерчески, без перепродажи, поэтому сырые FBX не коммитим) и Quaternius Universal Animation Library (CC0).
- Ретаргет: `scripts/actors/tools/retarget.gd`, запускается без окна.
- Смерть: состояние «dying» проигрывает клип, потом передаёт тело регдоллу. Капсула остаётся с `collision_mask 1|4`, иначе падает сквозь пол.
- Скорости sprint/jog/crouch_walk подобраны на глаз (6.0 / 3.6 / 1.5). Женские модели используют мужской мокап.
- Не проверено: Windows и реальная видеокарта.

**Следующий шаг:** уточняет владелец направления.
