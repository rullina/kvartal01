# I-13 · Стенд вооружённого бойца

В стенде rullina/kvartal01 используются модель, клипы и винтовка уже импортированного D2. Версии, авторы, условия использования и изменения перечислены в [учёте D2](demo-reactions.md). Площадка и метки сделаны в проекте примитивами Unity.

| Кандидат | Версия по источнику | Что использовано |
| --- | --- | --- |
| Active Ragdoll Creator | 3.0.0 | Описание установки на Humanoid и перечень возможностей из профиля 7. Установочный пакет не найден, импорт не выполнялся. [Unity Asset Store](https://assetstore.unity.com/packages/tools/physics/active-ragdoll-creator-universal-character-242757) |
| PuppetMaster | 1.5 | Пакет из банка rullina/assets, запись 0074. В отдельной копии I-13 управляет 14 физическими сегментами D2. [Релиз владельца](https://github.com/rullina/assets/releases/tag/final_lk_puppet) · [Unity Asset Store](https://assetstore.unity.com/packages/tools/physics/puppetmaster-48977) |
| Final IK | 2.5 | Пакет из банка rullina/assets, запись 0154. `LimbIK` корректирует визуальную левую кисть после PhysX. [Релиз владельца](https://github.com/rullina/assets/releases/tag/final_lk_puppet) · [Unity Asset Store](https://assetstore.unity.com/packages/tools/animation/final-ik-14290) · [RootMotion](https://www.root-motion.com/puppetmasterdox/html/page7.html) |

PuppetMaster и Final IK импортированы в Unity 6000.3.30f1 со встроенным модулем Director 1.0.0. Сборка и прогоны на риге D2 выполнены в экспериментальной ветке. Версия ARC указана по профилю 7. [Импорт RootMotion](https://github.com/rullina/kvartal01/actions/runs/50599800022) · [Прогон Win64](https://github.com/rullina/kvartal01/actions/runs/50601559031) · [Профиль 7](https://github.com/rullina/assets/releases/download/euphoria-lab-v1/euphoria-research-profile-7.html)

Кадры опыта сняты в сцене I-13. Внешние демонстрации использованы как контекст из [#213](https://github.com/rullina/kvartal01/issues/213).
