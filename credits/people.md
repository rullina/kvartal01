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

## Манекен #122

[rullina/kvartal01](https://github.com/rullina/kvartal01) · [сравнение и условия](../docs/unity/character-reaction.md). Геометрия, цвета, анимация и рисунок следов созданы процедурно для проекта. Массы и профили взяты из собственной таблицы `Actors/Bodies/rocketbox-joint-map.json`. Файлы Microsoft Rocketbox, PuppetMaster и Active Ragdolls в сцену не импортированы.
