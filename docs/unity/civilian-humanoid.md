# М2 / I-21 · Гражданский NPC

В rullina/kvartal01 префаб лежит в `Assets/Kvartal/Actors/Civilian/CivilianHumanoid.prefab` внутри проекта `unity/Kvartal01`. Это взрослый Rocketbox `Male_Adult_01` с Humanoid Avatar и материалами URP. Animator смешивает `rb_m_idle_neutral_01` и `rb_m_walk_neutral` из таблицы U-30. Темп штатного шага взят из таблицы и составляет 1,402 м/с. [U-30](crowd-port.md#таблица-клипов-rocketbox--humanoid) · [Источники и MIT](../../credits/people.md)

## Подключение одного персонажа из #166

1. Добавьте ссылку на `Kvartal.Actors.Civilian` в `Kvartal.DemoRange.asmdef` и поле `civilianPrefab` типа `CivilianVisual` в `CourtyardRange`. Назначьте префаб в инспекторе или в `DemoRangeBuilder.Install` при генерации сцены. При обращении к типу `CivilianVisual` из генератора добавьте ту же ссылку в `Kvartal.DemoRange.Editor.asmdef`.
2. В `CourtyardRange.SpawnPhysicsParticipants` выберите один маркер, например «У двери». После `participant.Initialize()` создайте дочерний визуал через `Instantiate(civilianPrefab, participant.transform, false)` и спрячьте штатные `participant.Rig.Skins` (`skin.enabled = false`). В `Update` передавайте скорость, рассчитанную в `SwatActor.FixedUpdate`, через `civilian.SetPlanarSpeed(participant.Speed)`. При нулевой скорости Animator вернётся в покой. Положение и поворот задаёт `SwatActor`, а `Apply Root Motion` на визуале выключен.
3. При индивидуальном сбросе сначала вызовите `participant.ResetActor()`, затем `civilian.ResetPose()`. Полная перезагрузка двора заново создаёт экземпляр на маркере. При смене физической позы проверяйте `participant.Body.Down || participant.Body.Rising`. В этих состояниях включите штатные `Rig.Skins` и выключите дочерний гражданский визуал. При возврате в обычную стойку снова скройте `Rig.Skins`, включите гражданский визуал и один раз вызовите `ResetPose()` перед передачей скорости. [Песочница #166](https://github.com/rullina/kvartal01/pull/166)

## Проверка

В Unity 6000.3.30f1 откройте **Window → General → Test Runner → PlayMode** и запустите `Kvartal.Actors.Civilian.PlayMode`. Тест создаёт отдельную сцену, проходит стойку, ходьбу, поворот и торможение, проверяет высоту подошвы над плоскостью и сбрасывает первый экземпляр во время шага второго.

Запустите из корня rullina/kvartal01 с путём к редактору 6000.3.30f1 в переменной `UNITY`.

```sh
"$UNITY" -batchmode -projectPath "$PWD/unity/Kvartal01" -runTests \
  -testPlatform PlayMode -assemblyNames Kvartal.Actors.Civilian.PlayMode \
  -testResults "$PWD/i21-playmode.xml" -logFile "$PWD/i21-playmode.log"
```

Для PNG добавьте `-kvCivilianCapture "$PWD/i21-frames"` и запустите редактор с графическим устройством. В GameCI из корня ветки действует та же выборка.

```sh
gh workflow run unity.yml --repo rullina/kvartal01 --ref unity/i21-civilian-humanoid \
  -f civilian_playmode=true -f build=false
```

## Импорт

FBX содержит скелет, меш и два клипа. Для повторного экспорта после импорта исходного проекта в Godot 4.6.2 укажите абсолютные пути для промежуточного GLB и нового FBX. Blender 4.3.2 запекает клипы при 30 кадрах/с.

```sh
godot --headless --path . -s res://tools/unity-assets/civilian/export_civilian.gd -- "$GLB"
blender -b --python-exit-code 1 --python tools/unity-assets/civilian/blender_export.py -- "$GLB" "$FBX"
```

При обновлении меша сохраняйте `Male_Adult_01.fbx.meta` с картой Humanoid и настройками клипов. Флаги **Bake Into Pose** на повороте и позиции корня сохраняют управление перемещением за контроллером NPC.
