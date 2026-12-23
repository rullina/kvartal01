# Скамейка во дворе · I-02 и I-04

[rullina/kvartal01 · #121](https://github.com/rullina/kvartal01/issues/121) · [Отбор ассетов #124](https://github.com/rullina/kvartal01/issues/124) · [Замысел](https://github.com/rullina/kvartal01/blob/f955f47/docs/map/ideas.md)

[Скачать Win64](https://github.com/rullina/kvartal01/actions/runs/50214891248/artifacts/17190269036) · [Кадры и полный журнал](https://github.com/rullina/kvartal01/actions/runs/50214891248/artifacts/17190684066) · [Сборка и запуск](https://github.com/rullina/kvartal01/actions/runs/50214891248)

Два ракурса с одной камеры. Слева показан исходный вариант этого же участка с палитрой двора #113. Справа — материалы URP с картами нормалей, дневным светом и отражением неба. Снимки получены в плеере Windows на [`f834822`](https://github.com/rullina/kvartal01/commit/f8348228254f807c1be8c6aa93f1c867bae4c8fa). Нажмите на снимок для просмотра в полном размере.

| План | До | После |
|---|---|---|
| Средний | [![Скамейки у фасада до настройки](visual-demo/medium-before.png)](visual-demo/medium-before.png) | [![Кирпичная кладка и тени деревьев](visual-demo/medium-after.png)](visual-demo/medium-after.png) |
| Крупный | [![Поверхность сиденья до настройки](visual-demo/close-before.png)](visual-demo/close-before.png) | [![Потёртая кромка, дерево и рельеф брусчатки](visual-demo/close-after.png)](visual-demo/close-after.png) |

## Как посмотреть

В [сцене Courtyard](../../unity/Kvartal01/Assets/Kvartal/VisualDemo/Courtyard.unity) клавиша **1** возвращает средний план, **2** показывает потёртости вблизи. **Пробел** переключает исходный и итоговый вид на месте. При запуске виден итоговый средний план. Никакие ассеты из других веток и файлы карты не нужны.

- **В редакторе** откройте `unity/Kvartal01` в Unity 6000.3.30f1. Выберите **Kvartal → Visual Demo → Открыть двор (URP)** и нажмите Play. Меню проверяет активный URP и не меняет настройки Player или Quality. Если у текущего уровня качества другой конвейер, выберите уровень с URP. На свежем проекте без URP сначала отдельно выполните **Kvartal → Подготовить проект (URP, настройки игрока)**, затем откройте двор.
- **В Windows** распакуйте весь архив Courtyard-Win64 и откройте `Courtyard.exe`. Для повторной съёмки в папке с EXE выполните `.\Courtyard.exe -force-d3d11 -kvVisualCapture -logFile player.log`. Плеер запишет четыре PNG в `Captures` рядом с EXE и закроется.
- **Для отдельной сборки** выберите **Kvartal → Visual Demo → Собрать отдельный Win64** с установленным модулем Windows Build Support (Mono). Либо запустите команду ниже из корня rullina/kvartal01 в PowerShell с путём к редактору в `$env:UNITY`. Результат — `unity/Kvartal01/Build/VisualDemo/Courtyard.exe`. Порядок сцен в общих Build Settings сохраняется.

```powershell
& $env:UNITY -batchmode -quit -projectPath "$PWD/unity/Kvartal01" -buildTarget Win64 -executeMethod Kvartal.VisualDemo.Editor.DemoBuild.Win64 -logFile "$PWD/courtyard-build.log"
```

## Материалы и свет

| Элемент | Решение и причина |
|---|---|
| Камера | В обеих парах одна Camera, вертикаль 62,2° и горизонталь около 94° при 16:9. Средний план с высоты глаз 1,59 м, детальный с 1,09 м. Позиции в метрах (−1,02 / 1,59 / −2,24) и (0,96 / 1,09 / −0,81). Дальняя плоскость 10 м ограничивает объём теней этим двором |
| Исходный вид | Для поверхностей — URP Lit с ровными цветами на основе #113, гладкость 0,22. У направленного света поворот (50°, −30°, 0°), интенсивность 1. Равномерное заполнение. Листья сохраняют маску для честного сравнения силуэтов |
| Свет двора | Один Directional Light под 35° к горизонту, азимут 46°, интенсивность 1,75, цвет #FFF4E4. Просветы в листве дают и свет, и тень на дереве. Три цвета окружения задают холодный свет сверху и тёплый рефлекс снизу. Статичный день без смены времени и автоэкспозиции |
| Скамейки | Две копии одной сетки с исходной развёрткой. Цвет sRGB, гладкость в альфе из 1 − ARM.G. Из ARM.R получена линейная карта затенения. Нормали OpenGL, сила 0,88, металличность 0 |
| Камень | Повтор брусчатки 2,2 м, кладки 1,6 м, бетона 2,5 м. Координаты по размеру граней. В альфе цвета 1 − шероховатость, как в [конвертере проекта](../../tools/unity-assets/channels.py). Гладкость умножена на 0,84 для мощения и на 0,80 для кирпича, чтобы камень оставался матовым. Нормали в режиме Normal Map, трилинейная фильтрация, анизотропия 8 |
| Фон | Цоколь и борта клумб используют разные оттенки одного бетона. Рамы и решётки — простые материалы. Стёкла непрозрачные, за ними нет интерьера. Кроны и кусты — двусторонние плоскости с отсечением альфы 0,4. Участок спроектирован под два ракурса |
| Окна и контуры | Для бликов используется кубическая карта Kloofendal Overcast с интенсивностью 0,46. Сглаживание MSAA ×4 применяется на копии URP в этой сцене, чтобы уменьшить ступеньки на решётках |

## Выбор участка и ассетов

Основа — `main` на `306f887`. Ориентир — западная скамейка в [PlayableSandbox, #113](https://github.com/rullina/kvartal01/blob/5ea7a79/unity/Kvartal01/Assets/Kvartal/Scenes/PlayableSandbox.unity) у x = −5,70 м, z = −1 м. Берём длину места, высоту глаз и палитру простых материалов. Переносим начало координат к скамейке. Для проверки нужны краска на дереве, швы кладки и рельеф камня под косым светом. Один статичный фрагмент без привязки к карте, рига, звука и игровой физики. В кадре с нескольких метров достаточно исходной сетки без смены LOD.

| Вариант | Проверка исходника | Решение |
|---|---|---|
| Bench seat и две опоры из #113 | Три бокса, 2,34 × 0,50 × 0,48 м. URP Lit Wood и Concrete с ровным цветом | Палитра для сравнения. Вблизи нет фактуры |
| [yard_bench_concrete_planter_v2](../../unity/Kvartal01/Assets/Kvartal/Environment/Steps01_13/assets/yard_bench_concrete_planter_v2) | OBJ 107 КиБ, 532 треугольника, семь материалов. С клумбой 3,40 × 1,02 × 1,32 м. Дерево 256² без карты нормалей | Запасной модуль для среднего плана, [превью №31](environment-assets-preview.jpg) |
| [Painted Wooden Bench](../../assets/env/props/bench) | glTF, сетка 25 КиБ, 677 вершин, 630 треугольников, 1,165 × 0,889 × 0,497 м. Атлас UV внутри 0…1, три JPEG 1024² около 1,9 МиБ | Основной вариант. Два экземпляра со сдвигом ±0,60 м, как в [district.gd, bench](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/district/district.gd#L678). Красная краска с потёртостями и исходная нормаль GL |

Все три варианта уже есть в проекте. Доплат и новых разрешений для выбранных файлов не нужно. Платные пакеты в эту проверку не загружались. [Авторы и условия](../../credits/visual-demo.md).

Брусчатка PavingStones138 даёт видимые швы и мох у ножек. Asphalt024C оставляет только мелкую зернистость, его стоит использовать на проезде. Для стены выбран Bricks105 с читаемыми рядами, для обрамления — более спокойный Concrete034. Периоды взяты из [ground.gdshader](https://github.com/rullina/kvartal01/blob/archive/godot/assets/env/ground.gdshader#L61) и [district.gd](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/district/district.gd#L234). Высота солнца и цвет света выбраны по [day_evening_cycle.gd](https://github.com/rullina/kvartal01/blob/archive/godot/scripts/light/day_evening_cycle.gd#L12).

Исходный вид пилота — те же модели и ракурсы, упрощённые материалы двора и его свет. Он нужен для проверки вклада материалов и освещения. Саму сцену #113 не меняем.

## Проверка 18 декабря 2026

Редактор Unity 6000.3.30f1 в GameCI на Ubuntu собрал отдельный Win64 Mono из `Assets/Kvartal/VisualDemo/Courtyard.unity`. В сборке только эта сцена. [Проверка импорта](../../unity/Kvartal01/Assets/Kvartal/VisualDemo/Editor/DemoBuild.cs) открывает её, проверяет 13 объектов с сетками, ссылки на URP Lit, габарит скамеек, нормали и тангенты. Статическая геометрия содержит 9 248 треугольников с учётом обеих скамеек.

[Windows Server 2022 в Actions](https://github.com/rullina/kvartal01/actions/runs/50214891248) запустил `Courtyard.exe -force-d3d11 -force-driver-type-warp -screen-fullscreen 0 -screen-width 960 -screen-height 540 -noaudio -kvVisualCapture -logFile Captures/player.log`. Камера снимала в RenderTexture 1600 × 900. Из журнала плеера на `f8348228254f807c1be8c6aa93f1c867bae4c8fa` приведены все строки проверки.

```text
KV-VISUAL Unity 6000.3.30f1 WindowsPlayer Microsoft Basic Render Driver Direct3D11 Kvartal_URP(Clone) (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset) Linear
KV-VISUAL reflection=Kloofendal (UnityEngine.Cubemap), MSAA request=4
KV-VISUAL medium-before (-1.02, 1.59, -2.24) (0.13859, 0.20989, -0.03007, 0.96739) 62.2°
KV-VISUAL mean=98.2 sigma=31.3 pink=0
KV-VISUAL medium-after (-1.02, 1.59, -2.24) (0.13859, 0.20989, -0.03007, 0.96739) 62.2°
KV-VISUAL mean=86.4 sigma=40.7 pink=0
KV-VISUAL close-before (0.96, 1.09, -0.81) (0.24584, -0.27027, 0.07159, 0.92811) 62.2°
KV-VISUAL mean=90.4 sigma=21.5 pink=0
KV-VISUAL close-after (0.96, 1.09, -0.81) (0.24584, -0.27027, 0.07159, 0.92811) 62.2°
KV-VISUAL mean=78.6 sigma=39.7 pink=0
KV-VISUAL PASS 4/4
```

В каждой паре совпадают положение, поворот и угол обзора. На среднем плане видны швы между камнями, ряды кирпича и пятна света от кроны. На крупном читаются волокна и потёртая кромка. Проверка отклоняет слишком тёмные, светлые или однородные кадры и кадры с долей ярко-розовых пикселей от 0,1% (R и B выше 200, G ниже 45). Во всех четырёх PNG таких пикселей 0. В демонстрации нет заглушек Unity. Вспомогательный просмотр геометрии в Blender в сравнение не входит.

Рендер программный. Раннер сообщил об отсутствии звукового устройства и аппаратного декодирования видео. В пилоте нет аудио и видео. FPS на видеокарте и нажатия физических клавиш не проверялись. Срок хранения архивов Actions — 14 дней с момента запуска. PNG оставлены рядом с этой страницей.
