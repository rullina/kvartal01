# Сборка 32

Новые кофры, перчатка и радиостанция построены в коде. Аудиоряд эвакуации использует существующие звуки и синтезированный скрип. Актёры и клипы Rocketbox уже входили в проект. Новых загрузок не было.

# Сборка 31

Кузов, свет и анимация проезда собраны программно в scripts/arrival/niva.gd. Для сцены использованы уже имеющиеся в проекте модели, материалы и звуки. Список источников ниже и в credits/. Новых внешних ресурсов нет.

# Поток «Карта» — источники

| Что | Автор | Лицензия | Ссылка |
|---|---|---|---|
| Планировка домов квартала (blocks_data.gd) | OpenStreetMap contributors | ODbL 1.0 | https://www.openstreetmap.org/copyright |
| Текстуры Asphalt024C, Concrete034, Plaster001, Bricks105, CorrugatedSteel005, PavingStones138, Grass004, Ground054, Rubber004, Rust009, Metal041B, Bark014 | ambientCG (Lennart Demes) | CC0 1.0 | https://ambientcg.com/ |
| Листья для атласов крон: LeafSet022, LeafSet024, LeafSet010 (атласы leaves_*.png собраны из них) | ambientCG (Lennart Demes) | CC0 1.0 | https://ambientcg.com/ |
| HDRI kloppenheim_01_puresky | Greg Zaal, Poly Haven | CC0 1.0 | https://polyhaven.com/a/kloppenheim_01_puresky |
| HDRI kloofendal_overcast_puresky | Greg Zaal, Poly Haven | CC0 1.0 | https://polyhaven.com/a/kloofendal_overcast_puresky |
| Скамейка painted_wooden_bench | Kirill Sannikov, Poly Haven | CC0 1.0 | https://polyhaven.com/a/painted_wooden_bench |
| Модель ВАЗ-2107 (assets/env/props/vaz2107/2107.glb) | FeliksNovoselskyi (репозиторий discover3d/FeliksNovoselskyi__Godot-3d-car) | свободно выложена на GitHub, лицензия не указана; игра личная | https://github.com/discover3d/FeliksNovoselskyi__Godot-3d-car |
| Мусорный контейнер (assets/env/props/container/garbage.glb) | AkiraNim (CLTCrossing, пак SimpleTown) | свободно выложена на GitHub, лицензия не указана; игра личная | https://github.com/AkiraNim/CLTCrossing |
# Ассеты потока «Люди»

| Что | Автор | Лицензия | Ссылка |
|---|---|---|---|
| Модели людей: Male_Adult_01/03/04/06/07/08/09/10/12/13/18, Female_Adult_01/02/04/07/13/17, Police_Male_01/02/03, Security_Male_01 (FBX + текстуры, уменьшены до 1024 px) | Microsoft (Microsoft Rocketbox Avatar Library) | MIT | https://github.com/microsoft/Microsoft-Rocketbox |
| Анимации: m/f idle, walk, run, run_fast, crouch_idle, idle_nervous и др. (запечены в rocketbox_anims.res, корневое движение вырезано) | Microsoft (Microsoft Rocketbox) | MIT | https://github.com/microsoft/Microsoft-Rocketbox |

Кровь, вспышки выстрела, автоматы (АКС-74У для ППС, AR-винтовка с коллиматором для SWAT) — процедурные (код).
С сдачи 3 используются внешние модели (процедурные остаются запасным вариантом, если файла нет):
- assets/characters/weapons/pps_aks74u.glb — «AKS-74U», jeandiz, Sketchfab uid f290460c6a3649e985dc9460d31d5490 (скачал поток «Техника»; берётся только собранный экземпляр, без ПБС и патронов)
- assets/characters/weapons/swat_rifle.glb — «HK 416 A7», r4m, Sketchfab uid a16768f0ffa24737a4fe324a411cfbd9 (патроны на подставке вырезаются при загрузке)
Звуки — общие из `res://audio/sfx/` (scream0..7, panic, far, metal, hit).
# Поток «Школа» — источники

Внешних ассетов нет: вся геометрия, материалы (шейдеры стен, полов, штор), плакаты, карта мира и таблица
Менделеева сгенерированы кодом. Шрифт надписей — встроенный шрифт Godot.
# CREDITS — поток «Звук»
Внешних ассетов нет. Все новые звуки (audio/sound/*.wav) синтезированы скриптом tools/sound/synth.py
(порт синтеза из kvartal/heli/src/heli-audio.js), лицензия — как у проекта.
Остальные звуки — уже имеющиеся res://audio/sfx/*.mp3 и res://audio/voice/*.mp3.
# Модели техники: что скачать (Sketchfab, нужен вход в аккаунт)

Скачать без входа из облака нельзя, поэтому ниже ссылки. Все — CC Attribution 4.0 (CC-BY): можно в игре,
нужен автор в титрах (строки для CREDITS.md даны). Формат при скачивании: **glTF** (zip) или **GLB**.
Куда положить (распаковать как есть, имя файла любое .glb/.gltf — загрузчик найдёт сам):

| Машина | Папка в проекте |
|---|---|
| УАЗ ППС | `res://assets/vehicles/uaz/` |
| Броневик SWAT | `res://assets/vehicles/swat/` |
| Вертолёт полиции | `res://assets/vehicles/heli_police/` |
| Ударный вертолёт | `res://assets/vehicles/heli_gunship/` |

## Рекомендую (основной выбор)
1. **УАЗ ППС** — «Uaz 459 police low poly», K1RY8A, ~10 тыс. треуг., уже в полицейской раскраске.
   https://sketchfab.com/3d-models/uaz-459-police-low-poly-dc1cae342936483e9797f99066d2de2f
2. **Броневик SWAT** — «Russian GAZ TIGR», 42manako, ~42 тыс. треуг., тёмный бронеавтомобиль.
   https://sketchfab.com/3d-models/russian-gaz-tigr-05422a53305843828f8150e37a645fe9
3. **Вертолёт полиции** — «Cedric-EC135 Waving-190 Rotor», PatrickBiani, ~20 тыс. треуг. (EC135).
   https://sketchfab.com/3d-models/cedric-ec135-waving-190-rotor-09fbae3edc0a44bea7dbb7ed7644df6b
4. **Ударный вертолёт** — «Russian Mil Mi-35M», 42manako, ~74 тыс. треуг. (в бюджете 80 тыс.).
   https://sketchfab.com/3d-models/russian-mil-mi-35m-cf353814ef14488599336f752b85d5d4

## Запасные варианты
- УАЗ: «Uaz-469», Yo.Ri, ~12 тыс. — https://sketchfab.com/3d-models/uaz-469-70c8691c6fb64b859fbfc16babfa2c5f
  (без раскраски, наши надписи ПОЛИЦИЯ/ППС останутся); «uaz 469», Okopchi, ~48 тыс. —
  https://sketchfab.com/3d-models/uaz-469-1f58a38deb854829bd1b1ba1c15555d0
- Броневик: «Armored Van Security Vehicle», zainzafar, ~18 тыс. —
  https://sketchfab.com/3d-models/armored-van-security-vehicle-a1b3a0b5726c489eb8453b7805a59f42 ;
  «Russian KamAZ-63968 Typhoon», 42manako, ~25 тыс. —
  https://sketchfab.com/3d-models/russian-kamaz-63968-typhoon-7917e553c5cd4ccaa64629fa025c1fbf
- Вертолёт полиции: «Police Helicopter 1 (Unity3D)», r34maxpro, ~13 тыс. —
  https://sketchfab.com/3d-models/police-helicopter-1-unity3d-1413af2d442c4b729d7ba2ec3500872e
- Ударный: «Russian Ka-52 Alligator», 42manako, ~20 тыс. —
  https://sketchfab.com/3d-models/russian-ka-52-alligator-9b31733ceed24be49b2f621487b35ea9

Лицензии проверены по API Sketchfab 15.12 (все `by`); на странице модели при скачивании стоит глянуть ещё раз.
Отброшены: модели с NonCommercial/ShareAlike и «рипы» из игр.

## Строки для CREDITS.md (вписать для тех, что скачаны)
- «Uaz 459 police low poly» — K1RY8A — CC BY 4.0 — https://sketchfab.com/3d-models/uaz-459-police-low-poly-dc1cae342936483e9797f99066d2de2f
- «Russian GAZ TIGR» — 42manako — CC BY 4.0 — https://sketchfab.com/3d-models/russian-gaz-tigr-05422a53305843828f8150e37a645fe9
- «Cedric-EC135 Waving-190 Rotor» — PatrickBiani — CC BY 4.0 — https://sketchfab.com/3d-models/cedric-ec135-waving-190-rotor-09fbae3edc0a44bea7dbb7ed7644df6b
- «Russian Mil Mi-35M» — 42manako — CC BY 4.0 — https://sketchfab.com/3d-models/russian-mil-mi-35m-cf353814ef14488599336f752b85d5d4
# CREDITS — поток «Техника»

Внешних ассетов нет. Модели (УАЗ ППС, броневик SWAT, вертолёты), текстуры дыма/свечения/гари
и звук винтов — сгенерированы кодом (примитивы, FastNoiseLite, синтез AudioStreamGenerator).
Геометрия и параметры портированы из нашего же kvartal-12 и kvartal/heli/src/*.js.
Звуки сирены, мотора, взрыва, металла — из общего res://audio/sfx/ (уже в проекте).

## Внешние модели (сдача 4, Sketchfab, скачаны по токену пользователя; игра личная, не публикуется)
- assets/vehicles/uaz — «UAZ-469 1973», zhe_kan, uid 027fa204… (190k tris)
- assets/vehicles/swat — «GAZ-2330 Tigr», 42manako, рип из Squad, uid 2b3a105c… (82k)
- assets/vehicles/heli_police — «Airbus EC135», CloudHub OmniTeam, uid a37ebfbf… (201k)
- assets/vehicles/heli_gunship — «Mi-35M», 42manako, рип из Call to Arms, uid cf353814… (74k)
- assets/weapons/aks74u — «AKS-74U», jeandiz, uid f290460c6a3649e985dc9460d31d5490 (в файле 2 копии: собранная у x≈0 и разобранная у x≈150, + патроны; см, ствол вдоль −Z)
- assets/weapons/hk416 — «HK 416 A7», r4m, uid a16768f0ffa24737a4fe324a411cfbd9 (см, ствол вдоль X)
# Weapons credits
- Bolt Action Rifle 7.62 — Mateusz Sadek, Poly Haven (https://polyhaven.com/a/bolt_action_rifle_7_62), CC0.
- PKM machine gun viewmodel — «PKM Machine Gun» by Li Zheng, Sketchfab uid 79bc67a78b434e65950f0257fe5f09a5, CC BY 4.0 (assets/weapons/mg/pkm.glb, скачан по токену пользователя). Без файла mg.gd строит прежнюю процедурную модель.
