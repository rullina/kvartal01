# Звук

## Боевой микс

Три оригинальных моноэффекта в `audio/sound/` созданы для «Квартала 01» с нуля, без записей и сторонних семплов. Лицензия этих трёх WAV — [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).

| Файл | Как получен звук |
| --- | --- |
| `whizz.wav` | Пролёт, полосовой шум и быстрое понижение тона |
| `ricochet_wall.wav` | Короткий свист и шумовые импульсы осыпи |
| `ricochet_metal.wav` | Более длинный свист и три затухающих металлических резонанса |

## Ранее добавленные звуки

Остальные WAV в `audio/sound/` синтезированы скриптом `tools/sound/synth.py` (порт из `kvartal/heli/src/heli-audio.js`). Лицензия — как у проекта. Звуки `audio/sfx/` и записи `audio/voice/` использованы без изменений. CC0 выше относится только к трём новым эффектам.

## Машины

Исходники взяты из HQ-превью Freesound. В Git хранятся только обработанные фрагменты в `audio/cars/`. Все фрагменты сведены в моно для позиционирования, подрезаны, отфильтрованы и выровнены по уровню. У моторных петель подогнана скорость по частоте вспышек, стыки выбраны по корреляции и сведены кроссфейдом. Это подбор по характеру звучания, точной записи ВАЗ-21214 в банке нет.

| Файлы WAV | Запись и автор | Лицензия |
| --- | --- | --- |
| idle, low, pull | [Lada 1500 Combi, 1981, перегазовки перед капотом](https://freesound.org/people/YleArkisto/sounds/254221/) · YleArkisto, 1983 | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| power, redline, coast, overrun | [Renault 19, карбюраторный C2J, разгон и выбег под капотом](https://freesound.org/people/lovretta/sounds/141240/) · lovretta | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| diesel_idle | [Peugeot 406 Diesel Car Star Rev Stop](https://freesound.org/people/the_bloke33/sounds/75362/) · the_bloke33 | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) |
| diesel_pull, diesel_high | [VW New Beetle TDI](https://freesound.org/people/Evilmikie/sounds/448217/) · Evilmikie | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| pads | [Car Brakes sqeak screech squeal stop](https://freesound.org/people/WavJunction.com/sounds/456764/) · WavJunction.com | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| corner | [Chrysler LHS tire squeal 04](https://freesound.org/people/audible-edge/sounds/71739/) · audible-edge | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| skid | [Golf II, торможение на асфальте](https://freesound.org/people/Soundholder/sounds/425861/) · Soundholder | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) |
| hand_up, hand_down | [Ручник Lada 1500 Combi, салон](https://freesound.org/people/YleArkisto/sounds/316885/) · YleArkisto, 1983 | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| tap | [Удары по кузову пустого автомобиля](https://freesound.org/people/harrisonlace/sounds/798843/) · harrisonlace | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| dent | [Hood Impact, хлопок капота в паркинге](https://freesound.org/people/LPA134/sounds/329516/) · LPA134 | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| crush, crush_cab | Реальное столкновение Peugeot 406 и Ford Ka, [снаружи](https://freesound.org/people/PauliusI/sounds/346299/) и [из салона](https://freesound.org/people/PauliusI/sounds/346300/) · PauliusI | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| glass | [Стекло фары в гараже](https://freesound.org/people/tonu.muzic/sounds/877216/) · tonu.muzic | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| scrape | [Dragging Metal Against Metal 2](https://freesound.org/people/F.M.Audio/sounds/620427/) · F.M.Audio | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| start | [Запуск Lada 1500 Combi](https://freesound.org/people/YleArkisto/sounds/254221/) · YleArkisto | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| stop | [Остановка Lada 1500 Combi](https://freesound.org/people/YleArkisto/sounds/255126/) · YleArkisto | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| door | [Subaru Justy, открытие двери крупным планом](https://freesound.org/people/iainmccurdy/sounds/643122/) · iainmccurdy | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| shut | [Посадка в Lada 1500 Combi](https://freesound.org/people/YleArkisto/sounds/255122/) · YleArkisto | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| shift, select | [Коробка ИЖ-412, микрофон под машиной](https://freesound.org/people/Mihacappy/sounds/880991/) · Mihacappy | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| asphalt | [Cars in Motion, rough asphalt](https://freesound.org/people/Soundholder/sounds/425530/) · Soundholder | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) |
| wet | [Car driving on wet road](https://freesound.org/people/tymur_hryhorian/sounds/768514/) · tymur_hryhorian | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| grass | [Трение покрышки горного велосипеда о траву](https://freesound.org/people/KevinDuffy1234/sounds/340186/) · KevinDuffy1234 | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| gravel | [Автомобиль на гравийной обочине, запись у колеса](https://freesound.org/people/UnplugTheFridge/sounds/529225/) · UnplugTheFridge | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| bump | [Suzuki Alto, неровности асфальта из салона](https://freesound.org/people/orlandorizo/sounds/591079/) · orlandorizo | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |
| spring | [Car Suspension Creak](https://freesound.org/people/nmscher/sounds/86234/) · nmscher | [CC0](https://creativecommons.org/publicdomain/zero/1.0/) |

При отборе сравнивались спектр, равномерность уровня, наличие постороннего мотора и возможность вырезать чистый цикл. Например, [скрип из Чикаго](https://freesound.org/people/IEDLabs/sounds/82321/) оказался слишком резким, а [запись аварии из салона Škoda](https://freesound.org/people/softwalls/sounds/449062/) перегружена. Взяты отдельные записи одного удара с двух микрофонов. Для травы выбрана реальная шина, в [альтернативной петле](https://freesound.org/people/BBoz87/sounds/816446/) автор использовал полотенце. Перечисленные альтернативы в поставку не входят.

## Личные записи Gemini (опционально, не включены в Git)

* car_hit_med_0 — Pole Position Production, Mercedes Benz dropped 1m on concrete.
* car_hit_med_1 и car_hit_heavy_0 — Pole Position Production, Peugeot 106 dropped 5m on metal plates.
* car_hit_heavy_1 — Pole Position Production, Peugeot 106 dropped 10m on metal plates.
* car_glass_break_0 — BluezoneCorp, Broken Glass, BC0274 glass impact break 002.

Источники указаны в credits/sound.md пакета Gemini: [GDC 2017 bundle](https://archive.org/details/game-audio-gdcpart-3), [GDC 2023 bundle](https://archive.org/details/gdc-2023-game-audio-bundle). Условия [Sonniss](https://sonniss.com/gdc-bundle-license/). Игра может использовать уже полученные владельцем OGG из локальной папки; эти отдельные записи в открытый репозиторий не загружаются.

## Шаги игрока по покрытиям

`audio/sfx/step_grass0..3.wav`, `step_metal0..3.wav`, `step_water0..2.wav` синтезированы скриптом `tools/sound/steps.py` для «Квартала 01», без записей и сторонних семплов, лицензия CC0 1.0. Плитка и асфальт используют прежние `boot0/1.mp3`.

Файлы `audio/sfx/step_wood0..3.wav`, `step_glass0..3.wav` и `step_gravel0..3.wav` синтезированы Gemini для проекта скриптом `tools/sound/steps.py` с фиксированными начальными числами. Внешних записей и семплов нет. Лицензия синтезированных шагов — CC0 1.0.
