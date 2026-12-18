# Дневной двор PlayableSandbox

[rullina/kvartal01](https://github.com/rullina/kvartal01) · [Материалы и свет #129](https://github.com/rullina/kvartal01/tree/d385d22/unity/Kvartal01/Assets/Kvartal/VisualDemo) · [Игровая сцена #130](https://github.com/rullina/kvartal01/pull/130)

| Использование | Автор и источник | Лицензия |
|---|---|---|
| Краска, нормали и затенение сиденья | Kirill Sannikov, Poly Haven · [Painted Wooden Bench](https://polyhaven.com/a/painted_wooden_bench) | [CC0 1.0](https://polyhaven.com/license) |
| Дорожка, ограда, клумбы и опоры | Lennart Demes, ambientCG · [PavingStones138](https://ambientcg.com/view?id=PavingStones138), [Bricks105](https://ambientcg.com/view?id=Bricks105), [Concrete034](https://ambientcg.com/view?id=Concrete034) | [CC0 1.0](https://docs.ambientcg.com/license/) |
| Кора и атлас листвы | Lennart Demes, ambientCG · [Bark014](https://ambientcg.com/view?id=Bark014), [LeafSet022](https://ambientcg.com/view?id=LeafSet022), [LeafSet024](https://ambientcg.com/view?id=LeafSet024), [LeafSet010](https://ambientcg.com/view?id=LeafSet010) | [CC0 1.0](https://docs.ambientcg.com/license/) |
| Газон из [исходного района](district.md) | Lennart Demes, ambientCG · [Grass004](https://ambientcg.com/view?id=Grass004) | [CC0 1.0](https://docs.ambientcg.com/license/) |
| Небо и карта отражений | Greg Zaal, Poly Haven · [Kloofendal Overcast (Pure Sky)](https://polyhaven.com/a/kloofendal_overcast_puresky) | [CC0 1.0](https://polyhaven.com/license) |

Для обзора из двора у моделей деревьев из #129 совмещены стыки стволов и уплотнены кроны. Отдельные плоскости для теней перед камерой пилота и скрытые за оградой кусты исключены. Сиденье использует участки атласа дерева на исходной форме из #130. Для газона взяты файлы `assets/env/tex/grass_*`, альфа преобразована из шероховатости в гладкость через [channels.py](../tools/unity-assets/channels.py). Небо и отражения используют одну кубическую карту из #129.
