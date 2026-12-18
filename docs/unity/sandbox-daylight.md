# Дневной свет в PlayableSandbox

[rullina/kvartal01](https://github.com/rullina/kvartal01) · [Игровой двор #130](https://github.com/rullina/kvartal01/pull/130) · [Материалы #129](https://github.com/rullina/kvartal01/pull/129) · [Авторы ассетов](../../credits/sandbox-daylight.md)

## Двор с точки старта

| До · `d9f52f9` | После · `ce756f1` |
|---|---|
| [![Двор до переноса](evidence/sandbox-daylight/before.png)](evidence/sandbox-daylight/before.png) | [![Дневной двор](evidence/sandbox-daylight/after.png)](evidence/sandbox-daylight/after.png) |

Оба PNG сняты в окне `Kvartal01.exe` на Windows Server 2022 через D3D11 WARP. Сохранены исходные кадры `01-start.png`, 960 × 540. Перед снимком сценарий нажимает **B**. Игрок возвращается в (0, 0.055, −9), поворот головы и корпуса обнуляется. Глаза расположены на высоте 1,59 м относительно игрока, вертикальный угол обзора равен 62,2°. В обоих запусках использованы штатные камера, прицел и подсказки. В камере изменён только фон, чтобы показывать небо.

| Ревизия | Сборка Win64 Mono | Плеер и кадры |
|---|---|---|
| [d9f52f9](https://github.com/rullina/kvartal01/commit/d9f52f9b31faec57686c4106a662d3ea4e059a78) | [GameCI](https://github.com/rullina/kvartal01/actions/runs/50288881353) | [Запуск](https://github.com/rullina/kvartal01/actions/runs/50289721749) |
| [ce756f1](https://github.com/rullina/kvartal01/commit/ce756f1af385bab8b4df14ac540785d523c734f0) | [GameCI](https://github.com/rullina/kvartal01/actions/runs/50292019238) | [Запуск](https://github.com/rullina/kvartal01/actions/runs/50293197517) |

## Что перенесено

В [PlayableSandbox.unity](../../unity/Kvartal01/Assets/Kvartal/Scenes/PlayableSandbox.unity) используются семь материалов URP Lit, карты цвета, гладкости, нормалей и затенения сиденья, атлас листвы и отражения Kloofendal из `d385d22`. Имена, пути и GUID материалов и текстур пилота сохранены. Для газона добавлена трава Grass004 из района. Шейдер DaylightSky выводит ту же карту неба со сжатием ярких участков. Солнце повёрнуто на 35° по высоте и 46° по азимуту, интенсивность 1,75. Три цвета окружения и интенсивность отражений 0,46 совпадают с #129.

[SandboxBoxUV](../../unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/SandboxBoxUV.cs) при запуске рассчитывает UV и тангенты копий стандартного куба. Шаг повторения брусчатки 2,2 м, кирпича 1,6 м, бетона 2,5 м и травы 2,6 м. Для сиденья выбраны участки доски и кромки из атласа. Стволы находятся за оградой. Тени от листвы падают во двор. Для свободного обзора соединены стыки стволов и уплотнены кроны. Убраны отдельные плоскости, которые в пилоте имитировали тени листвы. У деревьев нет коллайдеров.

В сравнении с `d9f52f9` сохранены все 16 исходных компонентов MeshFilter, 14 компонентов BoxCollider сцены, CharacterController, игровые трансформы и четыре экземпляра префабов. Окно, мишень, оружие, ввод, сброс, список сцен, настройки сборки и пакеты остались без изменений.

## Проверка плеера

**Материалы видны в сборке Win64.** На первом кадре различимы швы брусчатки и кирпича, фактура газона, бетон бордюров и тени крон. В [журнале обычного запуска](evidence/sandbox-daylight/playable-player.log) нет ошибок шейдеров или загрузки материалов. Во всех девяти снимках этой сборки нет ярко-розовых пикселей с R и B выше 200 и G ниже 45. Проверены [ревизия](evidence/sandbox-daylight/revision.txt) и [идентификатор архива](evidence/sandbox-daylight/build-artifact.json).

**Игровая логика.** Unity 6000.3.30f1, URP Linear, Win64 Mono, PhysX 4.1.2. В [журнале двух проходов](evidence/sandbox-daylight/sandbox-player.log) результат `KV-SANDBOX PASS 2/2`. В обоих проходах игрок прошёл 3,15 м, пробежал 5,76 м и подпрыгнул на 0,93 м. На паузе смещение нулевое. После выстрелов по мишени и стеклу зарегистрированы одно попадание, 24 осколка и 6/40 патронов. Сброс вернул целое стекло и 8/40 патронов, обнулил попадания и убрал осколки.

**Ввод через окно Windows.** В отдельном запуске без `-kvSandboxCheck` сценарий подвёл игрока к окну, выстрелил по стеклу и нажал **B**. На кадрах видны расход одного патрона и восстановление стекла. В [журнале ввода](evidence/sandbox-daylight/input.log) разница синего и красного каналов в центре кадра изменилась с 61,6 до 18,8 и вернулась к 61,6.

| Целое стекло | После выстрела | После сброса и подхода |
|---|---|---|
| [![Целое стекло](evidence/sandbox-daylight/intact.png)](evidence/sandbox-daylight/intact.png) | [![Разбитое окно](evidence/sandbox-daylight/broken.png)](evidence/sandbox-daylight/broken.png) | [![Восстановленное стекло](evidence/sandbox-daylight/restored.png)](evidence/sandbox-daylight/restored.png) |

В пробной версии `8c62290` при повороте по таймеру измерение в центре кадра дважды пришлось мимо стекла ([первый запуск](https://github.com/rullina/kvartal01/actions/runs/50291130153), [повтор](https://github.com/rullina/kvartal01/actions/runs/50291438181)). На `ce756f1` штатный сценарий прошёл. Ввод, время поворота и пороги проверки сохранены. D3D11 WARP использует программный рендеринг. Скорость на физической видеокарте, звук и работу с физической мышью не проверяли.

[Проверки Godot 4.6.2](https://github.com/rullina/kvartal01/actions/runs/50292023103) на `ce756f1` завершились без ошибок импорта скриптов. Прошли 15 из 15 быстрых тестов и 51 из 51 теста полной регрессии. Пробный перенос одного коммита на копию `unity/first-playable-win64` (`e156015`) прошёл без конфликтов.

## Перенос в общую сборку

Один коммит включает ассеты, их привязку в сцене, развёртку и авторов. Отдельная сцена пилота и переключатель сравнения не требуются. Кадры и описание проверки можно оставить в этой ветке.

```sh
git fetch origin unity/playable-daylight
git cherry-pick ce756f1af385bab8b4df14ac540785d523c734f0
```

## Изменённые файлы

Пути приведены от корня проекта для коммита `ce756f1` относительно `d9f52f9`. Знак `+` отмечает новый файл, `↻` — изменённый.

<details>
<summary>Показать все 62 пути с метафайлами</summary>

```text
+ credits/sandbox-daylight.md
↻ unity/Kvartal01/Assets/Kvartal/Scenes/PlayableSandbox.unity
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/DaylightSky.shader
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/DaylightSky.shader.meta
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Materials/DaylightSky.mat
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Materials/DaylightSky.mat.meta
↻ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Materials/Grass.mat
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/SandboxBoxUV.cs
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/SandboxBoxUV.cs.meta
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Textures.meta
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Textures/Grass.png
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Textures/Grass.png.meta
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Textures/GrassNormal.jpg
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Textures/GrassNormal.jpg.meta
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Trees.meta
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Trees/Crowns.obj
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Trees/Crowns.obj.meta
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Trees/Trunks.obj
+ unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox/Trees/Trunks.obj.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Bark.mat
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Bark.mat.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Base.mat
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Base.mat.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Bench.mat
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Bench.mat.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Brick.mat
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Brick.mat.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Cement.mat
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Cement.mat.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Foliage.mat
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Foliage.mat.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Paving.mat
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Materials/Paving.mat.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Bark.png
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Bark.png.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/BarkNormal.jpg
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/BarkNormal.jpg.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Brick.png
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Brick.png.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/BrickNormal.jpg
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/BrickNormal.jpg.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Concrete.png
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Concrete.png.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/ConcreteNormal.jpg
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/ConcreteNormal.jpg.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Kloofendal.hdr
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Kloofendal.hdr.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Leaves.png
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Leaves.png.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Paint.png
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Paint.png.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/PaintAO.png
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/PaintAO.png.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/PaintNormal.jpg
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/PaintNormal.jpg.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Paving.png
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/Paving.png.meta
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/PavingNormal.jpg
+ unity/Kvartal01/Assets/Kvartal/VisualDemo/Textures/PavingNormal.jpg.meta
```

</details>
