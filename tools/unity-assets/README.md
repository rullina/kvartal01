# tools/unity-assets: конвейер конвертации ассетов для Unity (U-02)

Репозиторий: rullina/kvartal01. Задача U-02 из плана переноса на Unity (заявка в issue #14).
Скрипты читают `assets/` и `audio/` и готовят всё, что Unity не прочтёт как есть. Результаты по умолчанию идут в `tools/unity-assets/out/` (в Git не кладутся, пересоздаются). Нужны Python 3 с Pillow и NumPy (для `channels.py`) и Godot 4.6.2 (для клипов).

| Скрипт | Что делает | Проверено |
|---|---|---|
| `report.py` | Отчёт по файлам: размеры, файлы больше 50 МБ, что Unity не прочтёт (`.res`, `.tres`, `.gdshader*`), текстуры не степень двойки, WAV, битые ссылки `.gltf`. `--strict` для CI | запущен: 539 файлов, 402,9 МБ, больше 50 МБ нет |
| `channels.py` | 12 текстур `*_albedo_rough.png` в URP (`*_albedo_smooth.png`: альфа = 1 − шероховатость) и HDRP (`*_albedo.png` + `*_mask.png`: R металл, G окклюзия, B деталь, A гладкость). Детерминированно | запущен, каналы сверены попиксельно с исходником |
| `glb_report.py` | 21 glb/gltf: расширения KHR, какие материалы их используют, скины, анимации, заметки по поддержке в glTFast | запущен |
| `rocketbox.py` | Карта Humanoid (55 костей Unity → `Bip01 …`), проверка 21 FBX, таблица материалов по правилам `actor.gd` | запущен: 21 модель без проблем |
| `godot/export_clips.gd` | Клипы из `rocketbox_anims.res` и `rocketbox_combat.res` в JSON (кривые по костям) и скелет модели | запущен на Godot 4.6.2 headless: 14 + 43 клипа, скелет 81 кость, два запуска дают одинаковые файлы (~11,5 МБ JSON), все кости клипов есть в скелете и в карте Humanoid |
| `run_all.sh`, `test_pipeline.py` | Все скрипты подряд (клипы при заданном `GODOT`); проверки `[unity_assets] failures=0` без Godot | запущены |
| `unity-editor/*.cs` | Editor-скрипты Unity: импорт FBX как Humanoid, проверка аватаров, материалы Rocketbox, клипы из JSON, настройки текстур | **не компилировались**: Unity в облаке не запускается |

## Запуск

```sh
python3 tools/unity-assets/report.py            # out/report.md, report.json
python3 tools/unity-assets/channels.py          # out/textures/{urp,hdrp}/, manifest.json
python3 tools/unity-assets/glb_report.py        # out/glb.md, glb.json
python3 tools/unity-assets/rocketbox.py         # out/rocketbox.json, rocketbox.md
python3 tools/unity-assets/test_pipeline.py
```

Для повторной выгрузки клипов открой [экспортёр в архиве](https://github.com/rullina/kvartal01/tree/archive/godot/tools/unity-assets). Нужен импортированный проект (`godot --headless --import`, первый раз 7+ минут).

## Как это встроится в Unity-проект (после U-00)

1. Скопировать `unity-editor/*.cs` в `Assets/Kvartal/**/Editor/` (отдельная сборка Editor).
2. Положить рядом результаты: `rocketbox.json`, `textures/*`, `clips_*.json`, `skeleton.json`. Пути в таблице идут от корня репозитория (`assets/characters/...`), константа `RocketboxMaterials.AssetRoot` привязывает их к папке в Unity.
3. Меню `Kvartal/Assets/…`: «Проверить аватары Rocketbox», «Создать материалы Rocketbox», «Импортировать клипы из JSON», «Проверить покой скелета».
4. Batchmode: `-executeMethod Kvartal.Assets.Editor.ClipImporter.BatchImport -clipsDir <папка> -outDir <папка в Assets>`.

## Что решено и что открыто

- **Шероховатость.** В Godot `*_albedo_rough.png` хранит шероховатость в альфе; Unity хочет гладкость, `smoothness = 1 − roughness`. Металличность в Godot задаёт код материала, а не текстура, поэтому по умолчанию 0 (`channels.py --metallic имя=значение` меняет).
- **Нормали** (373 `.import` с `normal_map_invert_y=false`): формат OpenGL, как в Unity. Нужно только выставить Texture Type = Normal map (делает `TextureImportSettings.cs`).
- **glb.** `KHR_materials_pbrSpecularGlossiness` (pkm, fp_pistol) устарел и объявлен **обязательным** (`extensionsRequired`), поэтому без поддержки в загрузчике файл не откроется целиком: лучше переэкспортировать в metallic-roughness. `KHR_materials_transmission` (УАЗ) в URP зависит от Opaque Texture. Поддержка в glTFast описана по документации, в Unity не проверена.
- **Клипы.** Клипы выгружаются как Generic-кривые по костям. Humanoid-ретаргет (общие клипы на 21 модель) делает U-30: запечь мышечные кривые через `HumanPoseHandler` либо импортировать исходные FBX/glTF-анимации с Humanoid-рига. Сырьё Kevin Iglesias не в Git (лицензия), Quaternius CC0.
- **Оси.** Godot правосторонний, Unity левосторонний; по умолчанию зеркало по X. Корректность проверяет «Проверить покой скелета» (в Unity).
- **Шейдеры** (`*.gdshader`) и навмеши (`*.tres`) не переносятся: их переписывают задачи U-20, U-21, U-23.
- **Правило 50 МБ.** Ни один исходный файл не превышает; результаты скриптов в `out/` не коммитятся.
