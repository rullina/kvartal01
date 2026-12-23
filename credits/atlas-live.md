# Иллюстрации плана разработки

Для Атласа Live в Blender 4.3.2 подготовлены три иллюстрации. Для двора использована [Lada Niva](https://sketchfab.com/3d-models/lada-niva-26ebf5872bce4ff4ad2baee41882d6b2) автора Greg McKechnie (@mckechniegreg6) по [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Взята [игровая модель](../assets/vehicles/niva/niva_v2.glb). Для рендера изменены цвет кузова, материалы, свет и ракурс. [Подробности о модели](vehicles.md).

Два манекена и наушники смоделированы для плана. Эти изображения иллюстрируют направления работы. Они не показывают результат игрового теста.

Шрифты [Manrope](https://github.com/google/fonts/tree/main/ofl/manrope) и [Oswald](https://github.com/google/fonts/tree/main/ofl/oswald) распространяются по SIL Open Font License 1.1. [Лицензия Manrope](../docs/map/manrope-LICENSE.txt) · [Лицензия Oswald](../docs/map/oswald-LICENSE.txt).

Сборщик встраивает три изображения WebP, два шрифта WOFF2 и тексты лицензий в автономный HTML.

В интерактивной студии используются 17 низкополигональных моделей и композиций, созданных для плана в Blender 4.3.2. [Исходник геометрии и освещения](../docs/map/studio/models.py) создаёт в том числе отдельный автомобиль. Для компьютеров без WebGL [генератор статичных видов](../docs/map/studio/stills.cjs) сохраняет пять ракурсов этих же моделей. Макеты школы и района условные. Изображения и геометрия с сайтов-референсов в студию не входят.
