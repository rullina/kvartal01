# I-13: граница 17 → 10 у модели Open

Дополнительный тест к [штатному Probe](../../../docs/unity/duo-open.md), не замена Unity и не изменение игры. На позе seed 1301 после 45 шагов точка — реальный центр виртуальной части 17. Проверяются перестановка осей Unity/SDK по позе, ответ SDK nearest=10, независимые отказы Shot/Punch с исходным slot=17 и совпадение с покоем для всех 21 трансформов и 8 полей опоры на шагах 0…120. HP остаётся 200, task=0. Это не запись луча, мирового клика или коллайдера исторического Win64-плеера.

Нужны x64 .NET 8 SDK, Open SDK из commit `2ff3653bf97b6edf44e1572fbdea45a8fd4b871c` с LICENSE и CREDITS.md и NUnit/NUnitLite 3.13.3. NuGet используется по умолчанию. Для автономной сборки задайте `NUNIT_ROOT` с распакованными пакетами: `nunit/lib/netstandard2.0/nunit.framework.dll`, `nunitlite/lib/netstandard2.0/nunitlite.dll`. Библиотеки проверяются по SHA-256 (отдельные хеши для Win64 и Linux).

- Windows PowerShell x64: `.\Run-Win64.ps1 -OpenSdk C:\src\Open-Delirium-PlusPlus`. Временный каталог снаружи checkout. Штатный Probe, специальный тест и адресный набор Explicit NUnit запускаются в отдельных процессах дважды. Сверяются штатный steps.csv и оба дополнительных CSV.
- Дополнительный Linux x64 прогон: `bash run-linux.sh /path/to/Open-Delirium-PlusPlus /path/to/new-output`. Запускаются **специальный тест и NUnit**, не Win64 Probe. Требуются bash, coreutils, python3.
- Оба сценария пишут `centres.csv` (21 центр, координаты Unity-local/SDK и выбранная часть), `rejection-steps.csv` (покой, отказ Shot, отказ Punch: 7 623 строки данных), отчёты NUnit и логи. Отдельный управляемый тест 16 некорректных входов запрещает любые P/Invoke и не доказывает физический результат сам по себе. Плагины не попадают в Assets.
