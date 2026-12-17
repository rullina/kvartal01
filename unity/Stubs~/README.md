# Заглушки UnityEngine для CI (U-00b)

В облаке и в CI Unity нет, а адаптеры (`MonoBehaviour`, `Physics.Raycast`, `UnityEngine.Vector3`) надо хотя бы собирать. Здесь два проекта:

| Папка | Что |
|---|---|
| `UnityEngine/` | `Kvartal.UnityStubs.dll`: минимальные `UnityEngine`, `UnityEngine.Profiling`, `Unity.Profiling`, `UnityEditor`. Только то, что используют адаптеры репозитория |
| `AdapterCheck/` | сборка адаптеров (`Contracts`, `Core/Ballistics`, `Parity`) с `UNITY_5_3_OR_NEWER` против заглушек и NUnit-тесты поверх |

```
cd unity/Stubs~/AdapterCheck && dotnet test
```

## Что заглушки делают настояще

- **Математика**: `Vector3`, `Quaternion` (`Euler` в порядке Z, X, Y; `LookRotation`; умножение на вектор), `Mathf`. От неё зависят перевод осей Godot→Unity и камеры паритетного стенда, поэтому формулы как в Unity (`ParityMathTests` проходят на них).
- **Иерархия объектов**: `GameObject`, `AddComponent`, `GetComponentInParent` (в том числе по интерфейсу), `Transform.parent`, `IsChildOf`, `FindObjectsByType`, уничтоженный объект равен `null`.
- **`JsonUtility`** через System.Text.Json (публичные поля, лишние ключи игнорируются). Отличие: `ToJson` экранирует не-ASCII и пишет публичные свойства.
- **`Physics.RaycastNonAlloc`** отдаёт то, что положил тест в `Physics.Handler`. Без обработчика лучи ничего не находят.

## Чего заглушки не умеют (и тесты на них этого не проверяют)

Физику, рендер, звук, ввод, сцены, жизненный цикл (`Awake`/`Start`/`Update` не вызываются: тест зовёт нужный метод через `StubScene.Invoke`), корутины (тест гонит их руками), Editor, Input System, uGUI/TMP, URP/HDRP, `ScreenCapture` (кадр подкладывает тест), счётчики профайлера. Зелёные тесты здесь значат «адаптер собирается и его логика на подставных данных верна», а не «работает в Unity».

## Как добавить адаптер

1. Если нужного типа нет в заглушках, добавить его в `UnityEngine/` с сигнатурой как в Unity (только нужные члены, без выдумок). Нельзя придумывать члены, которых нет в Unity: адаптер соберётся здесь и сломается в редакторе.
2. Добавить папку адаптера в `Compile` файла `AdapterCheck/Kvartal.AdapterCheck.csproj`.
3. Написать тест рядом (`AdapterCheck/*Tests.cs`).
4. Новые API Unity сверять с документацией Unity 6 (6000.3), в облаке сверить нечем.
