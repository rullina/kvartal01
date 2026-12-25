# I-13 · Звезда

Локальное сравнение в rullina/kvartal01. Сборка, D2, ПМ, «Нива» и записи остаются в рабочей среде владельца. В Git идут исходники адаптера и тесты.

* [ARSA](https://github.com/thecapibara/ARSA/tree/f93b0d864304123d0ca2f792dc8d5a20e5de368a) · Apache-2.0. Сохранены LICENSE и NOTICE. К C ABI добавлены три функции в tools/unity-i13/impulse.rs для уже разрешённого контакта и двух вариантов геометрии кузова, включая кинематические тела. Решатель не менялся.
* [Open Delirium++](https://github.com/lucsss86/Open-Delirium-PlusPlus/tree/2ff3653bf97b6edf44e1572fbdea45a8fd4b871c) от lucsss86 на основе Delirium Physics 0.9.3 PVCPC. GPL-3.0-only, дополнительное разрешение для Unreal на Unity не распространяется. Сохранены LICENSE и CREDITS.md. Применён готовый SDK/bin/windows/delirium_physics.dll с собственными данными hybrid. Приватное использование. Разрешение на распространение связки с Unity и на публикацию материалов не установлено.
* [D2](https://github.com/rullina/kvartal01/tree/525e908/unity/Kvartal01/Assets/Kvartal/DemoReactions), Police_Male_02 и карты материалов из assets/characters. [ПМ, руки](../unity/Kvartal01/Assets/Kvartal/DemoPistol/CREDITS.txt), DemoAudio, [Нива](niva-pilot.txt), [Courtyard](visual-demo.md). Источник моделей и кода для сравнения — rullina/kvartal01, 525e908. Локальный плеер Courtyard 76927f3 с исходными уведомлениями.
* Геометрия перчаток по FighterSkin из [StandingDuel #221](https://github.com/rullina/kvartal01/pull/221) на b92ef64. Боевая логика стенда отдельная.
* [DejaVu Sans](https://dejavu-fonts.github.io/), растр символов для подсказок из DejaVuSans.ttf. [Уведомление Bitstream Vera и DejaVu](i13-font.txt).
* [D2 и Microsoft Rocketbox](demo-reactions.md), [звуки](demo-audio-05.md). Локальный вариант использует процедурные сигналы DemoAudio.
