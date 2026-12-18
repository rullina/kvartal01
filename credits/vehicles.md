# CREDITS — поток «Техника»

Внешних ассетов нет. Модели (УАЗ ППС, броневик SWAT, вертолёты), текстуры дыма/свечения/гари
и звук винтов — сгенерированы кодом (примитивы, FastNoiseLite, синтез AudioStreamGenerator).
Геометрия и параметры портированы из нашего же kvartal-12 и kvartal/heli/src/*.js.
Звуки сирены, взрыва, металла — из общего res://audio/sfx/ (уже в проекте).

## Внешние модели (сдача 4, Sketchfab, скачаны по токену пользователя; игра личная, не публикуется)
- assets/vehicles/uaz — «UAZ-469 1973», zhe_kan, uid 027fa204… (190k tris)
- assets/vehicles/swat — «GAZ-2330 Tigr», 42manako, рип из Squad, uid 2b3a105c… (82k)
- assets/vehicles/heli_police — «Airbus EC135», CloudHub OmniTeam, uid a37ebfbf… (201k)
- assets/vehicles/heli_gunship — «Mi-35M», 42manako, рип из Call to Arms, uid cf353814… (74k)
- assets/weapons/aks74u — «AKS-74U», jeandiz, uid f290460c6a3649e985dc9460d31d5490 (в файле 2 копии: собранная у x≈0 и разобранная у x≈150, + патроны; см, ствол вдоль −Z)
- assets/weapons/hk416 — «HK 416 A7», r4m, uid a16768f0ffa24737a4fe324a411cfbd9 (см, ствол вдоль X)

## Управляемая Нива

| Что | Автор и источник | Условия и изменения |
| --- | --- | --- |
| 3D-модель кузова, салона и колёс (`assets/vehicles/niva/niva_v2.glb`) | Greg McKechnie (`@mckechniegreg6`), [Lada Niva (Sketchfab)](https://sketchfab.com/3d-models/lada-niva-26ebf5872bce4ff4ad2baee41882d6b2), uid `26ebf5872bce4ff4ad2baee41882d6b2` | Лицензия **CC BY 4.0** (`http://creativecommons.org/licenses/by/4.0/`). Переориентирована в метры Godot (`+Y` вверх, `−Z` перед, база 2,20 м), колёса выставлены по ступицам `spec.gd`, настроены петли дверей и багажника, разделены стёкла и оптика, кузов перекрашен в бежевый `#9e8b64` с удалением синей заплатки двери. |
| Кузов, колёса, багажник (процедурный fallback) | Команда проекта, [исходная модель](../scripts/arrival/niva.gd) | Внутренние материалы проекта. Сохранён полный автоматический откат на процедурную геометрию при отсутствии `niva_v2.glb`. |
| Визуальная сборка, салон 1P, накопительные повреждения и эффекты | Команда проекта, [модуль Нивы](../scripts/vehicles/niva/) и [модуль вождения](../scripts/vehicles/drive/) | PBR-материалы, анимация `InteriorRig`, вершинная деформация, трещины, обломки, пар, дым и искры. |
| Мотор, колёса, удары и механика | [Записи, авторы и лицензии](sound.md#машины) | Фрагменты полевых записей в `audio/cars/`. Выбор по телеметрии и импульсам контакта. |

При отборе по карточкам проверены [Niva 1600, marcteuber](https://sketchfab.com/3d-models/lada-niva-1600-2121-f6f344ba44464afcaecd6e73ac59f50b) (CC BY, более ранняя версия), [2121 tuning, Uragan27](https://sketchfab.com/3d-models/lada-niva-2121-tuning-75389b8a92be4c26a8f5ddd466180c98) (CC BY, тюнинг), [скан bendich](https://sketchfab.com/3d-models/niva-vaz-2121-4ac105ff8b0d46db81297fbf31bc2fab) (CC BY-NC-SA, не подтверждено разделение деталей) и варианты [гоночных петель](https://opengameart.org/content/racing-car-engine-sound-loops) и [запуска мотора](https://opengameart.org/content/car-engine-start-up-02) (CC0). Их содержимое не импортировалось.

## Заезд в стену в Unity

[RayFire 2.13](https://assetstore.unity.com/packages/tools/game-toolkits/rayfire-2-342492) от RayFire Studios, лицензия RayFire 2 EULA. Пакет владельца импортируется локально. Временный кузов и площадка собраны из примитивов Unity.
