# Поток «Школа» — источники

Внешних ассетов нет: вся геометрия, материалы (шейдеры стен, полов, штор), плакаты, карта мира и таблица
Менделеева сгенерированы кодом. Шрифт надписей — встроенный шрифт Godot.

## Unity

- RayFire 2.13 — RayFire Studios. Пакет владельца, лицензия RayFire 2 EULA (`Assets/RayFire/Info/License.txt`). [Unity Asset Store](https://assetstore.unity.com/packages/tools/game-toolkits/rayfire-2-342492).

## Кабинеты 203 и 204, сборка 12

- assets/satire/portrait.png и map.png — статичные изображения, сгенерированные для школьной сатиры в этом проекте. Карта вымышленная.
- assets/satire/banner.png и screen0.png … screen6.png — оригинальная вёрстка через tools/school_ui.cjs, Node.js, @napi-rs/canvas и DejaVu Sans. При запуске игры нужны только готовые текстуры.
- Звук школьного селектора синтезируется в scripts/school/demo.gd. Текст реплики предоставил владелец.

## Пожар

- [Fireplace Sound Loop](https://opengameart.org/content/fireplace-sound-loop) — PagDev, [CC0](https://creativecommons.org/publicdomain/zero/1.0/). Из fire.wav сделан `audio/school/fireplace.ogg` для позиционного звука. Моно, срез частот ниже 60 Гц, компрессия пиков и кодирование Vorbis. Выбрана петля 29,26 с с большим перепадом между фоном и пиками. Сравнивали с пятисекундной [Fire Loop](https://opengameart.org/content/fire-loop) Iwan Gabovitch (qubodup), CC BY 3.0, в игру она не включена.
- Пламя — собственный процедурный шейдер с FastNoiseLite. Дым, искры и гарь используют общие процедурные текстуры проекта из `scripts/fx/fx_lib.gd`.

## Двери

Звуки дверей `audio/sfx/door_open.ogg`, `door_creak.ogg`, `door_shut.ogg` собраны из готовых записей (моно, Vorbis, ffmpeg):
- [100 CC0 Metal and Wood SFX](https://opengameart.org/content/100-cc0-metal-and-wood-sfx) — Barina, [CC0](https://creativecommons.org/publicdomain/zero/1.0/): `door_open_01` (щелчок ручки в `door_open`), `wood_close_02` (удар закрытой двери, `door_shut`).
- [Creaky light wooden door](https://opengameart.org/content/creaky-light-wooden-door) — HaelDB, [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/): скрип 0–1,45 с (в `door_open`) и 3,4–4,05 с (`door_creak`).
Рассматривали также [Door open, door close](https://opengameart.org/content/door-open-door-close) (looneybits, CC0) и [Door Open, Door Close SET](https://opengameart.org/content/door-open-door-close-set) (LitmusDragon, CC0): длинные нарезки с несколькими звуками, для коротких событий неудобны.

## Радио спецназа в обороне 203

Тексты и обработка для «Квартала 01». Файлы `audio/voice/assault_*.ogg` созданы локально с [Piper](https://github.com/OHF-Voice/piper1-gpl) 1.9.2 (OHF-Voice, GPL-3.0) и сведены в моно 22,05 кГц. В игру входят только звуковые дорожки. Модели русской речи из [rhasspy/piper-voices](https://huggingface.co/rhasspy/piper-voices), наборы [OHF-Voice](https://github.com/OHF-Voice/voice-datasets) с лицензией CC0 по карточкам моделей.

- [ru_RU-denis-medium](https://huggingface.co/rhasspy/piper-voices/blob/main/ru/ru_RU/denis/medium/MODEL_CARD) — go, pair, cover, lost, flash, back, contact.
- [ru_RU-dmitri-medium](https://huggingface.co/rhasspy/piper-voices/blob/main/ru/ru_RU/dmitri/medium/MODEL_CARD) — move, side, smoke, hold, wound, down, window.

Синтез использован только для рации противника. Реплики Ярика ждут записи владельца.

## Кабинет 203 в Unity

- [White Stucco](https://polyhaven.com/a/white_stucco) — Amal Kumar, Poly Haven, [CC0](https://polyhaven.com/license). Светлая штукатурка с мелким зерном сохраняет двухцветную окраску стен. Сравнивали с White Plaster 02, Grey Plaster 03, Painted Plaster Wall и Plastered Wall 05.
- [Linoleum Brown](https://polyhaven.com/a/linoleum_brown) — Rob Tuytel, Poly Haven, [CC0](https://polyhaven.com/license). Тёплый пол кабинета с неброским рисунком. У Old Linoleum Flooring 01 и Terrazzo Tiles узор заметно контрастнее.

В `tools/unity203/Unity/Assets/Finishes` лежат исходные карты цвета, нормалей OpenGL и шероховатости 1024×1024. Повтор обеих поверхностей занимает 2×2 м.

## Окружение Unity, шаги 1–13

Процедурные OBJ, MTL и PNG для rullina/kvartal01 (интерьеры, коридор, лестницы, крыша и школьный двор), автор пакета — Gemini, доработка при приёмке — ChatGPT. Собственные материалы проекта. [Каталог и превью](../docs/unity/environment-assets-catalog.md).
