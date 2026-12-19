# Ассеты потока «Люди»

| Что | Автор | Лицензия | Ссылка |
|---|---|---|---|
| Модели людей: Male_Adult_01/03/04/06/07/08/09/10/12/13/18, Female_Adult_01/02/04/07/13/17, Police_Male_01/02/03, Security_Male_01 (FBX + текстуры, уменьшены до 1024 px) | Microsoft (Microsoft Rocketbox Avatar Library) | MIT | https://github.com/microsoft/Microsoft-Rocketbox |
| Анимации: m/f idle, walk, run, run_fast, crouch_idle, idle_nervous и др. (запечены в rocketbox_anims.res, корневое движение вырезано) | Microsoft (Microsoft Rocketbox) | MIT | https://github.com/microsoft/Microsoft-Rocketbox |

Для I-21 взяты `Male_Adult_01`, его карты цвета и нормалей, а также `m_idle_neutral_01` и `m_walk_neutral` из `rocketbox_anims.res` проекта rullina/kvartal01 на `f10b434`. Godot 4.6.2 и Blender 4.3.2 собрали один FBX с двумя клипами. [Версия Microsoft Rocketbox и MIT](https://github.com/microsoft/Microsoft-Rocketbox/blob/0943055db6ec570bcef9f2c8b41c9e5467c808f9/LICENSE.md) · [Текст уведомления Microsoft](demo-reactions.md#уведомление-microsoft)

Кровь, вспышки выстрела, автоматы (АКС-74У для ППС, AR-винтовка с коллиматором для SWAT) — процедурные (код).
С сдачи 3 используются внешние модели (процедурные остаются запасным вариантом, если файла нет):
- assets/characters/weapons/pps_aks74u.glb — «AKS-74U», jeandiz, Sketchfab uid f290460c6a3649e985dc9460d31d5490 (скачал поток «Техника»; берётся только собранный экземпляр, без ПБС и патронов)
- assets/characters/weapons/swat_rifle.glb — «HK 416 A7», r4m, Sketchfab uid a16768f0ffa24737a4fe324a411cfbd9 (патроны на подставке вырезаются при загрузке)
Звуки — общие из `res://audio/sfx/` (scream0..7, panic, far, metal, hit).

## Манекен #122

[rullina/kvartal01](https://github.com/rullina/kvartal01) · [сравнение и условия](../docs/unity/character-reaction.md). Геометрия, цвета, анимация и рисунок следов созданы процедурно для проекта. Массы и профили взяты из собственной таблицы `Actors/Bodies/rocketbox-joint-map.json`. Файлы Microsoft Rocketbox, PuppetMaster и Active Ragdolls в сцену не импортированы.
