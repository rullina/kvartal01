# Двор 01‑B · rullina/kvartal01

Все ресурсы для CourtyardNiva уже входят в rullina/kvartal01 на [610c445](https://github.com/rullina/kvartal01/tree/610c445122d4c872122ee41a1b73efd75d447bba). Исходные файлы, уведомления и авторство сохраняются. Новых пакетов нет.

| Ресурс | Источник и автор | Использование |
|---|---|---|
| Асфальт Asphalt024C, газон Grass004 и металл Metal041B | [Пары карт района](../assets/env/tex), [Lennart Demes, ambientCG](district.md) | CC0 1.0. При сборке альфа инвертируется из шероховатости в гладкость. Нормали импортируются локально. |
| Кладка, бетон, брусчатка, кроны, кора, скамейка, Kloofendal | [Геометрия и URP-материалы двора](../unity/Kvartal01/Assets/Kvartal/VisualDemo), [источники и лицензии](visual-demo.md) | Модели проекта. Карты Lennart Demes, скамейка Kirill Sannikov, HDRI Greg Zaal под CC0 1.0. |
| Дома, входы, гараж, хозяйственный навес, контейнер с блоками и фонарём, подстанция, теплотрасса, выбивалка, ограда ПО-2, дверь 203, парта и стулья | [Steps01_13](../unity/Kvartal01/Assets/Kvartal/Environment/Steps01_13) и [каталог](../docs/unity/environment-assets-catalog.md), [Gemini и ChatGPT](district.md) | Собственные материалы проекта. Для интерьера использованы `corridor2f_door_block_203`, `corridor2f_door_leaf_pivot0_v2` и `room203_school_desk_chair_set_v2`. Секции сгруппированы по материалам. |
| Небо, свет и проекция UV на грани | rullina/kvartal01, [DaylightSky и SandboxBoxUV из #136](https://github.com/rullina/kvartal01/tree/ddae77fae4d213b8437d484f593d2d499b1d35a2/unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox) | Шейдер под именем DemoYard, настройка света для высоты домов, развёртка в редакторе. |
| Расстановка, дополнительные фасады, пост диспетчера, износ асфальта и контактная тень Нивы | rullina/kvartal01, 01‑B, Codex, [DemoYard](../unity/Kvartal01/Assets/Kvartal/DemoYard) | Для личного проекта владельца. |

Вместо мостовой по всей ширине из #136 выбраны Asphalt024C для проезда и PavingStones138 для пешеходной полосы. Бетонные блоки и бак из каталога дают реальный габарит укрытия и место для фонаря. Сторонняя модель контейнера из старого района не понадобилась.
