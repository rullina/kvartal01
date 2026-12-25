# Тела

- I-13 B50. Profile 7 added visual hand correction during recovery to “D2 / Баланс”. Тайлер added pause, single stepping, two replay views and CSV checks. ЛЯгухан connected the mode to `Kvartal01.exe -kvOfficerLab` from #223. On the platform the maximum left-hand gap during recovery fell from 12.17 to 0.022 cm. [Manual checks and recording](../unity/officer-impact-lab.md#сравнение-b50)

- In [#227](https://github.com/rullina/kvartal01/pull/227), ЛЯгухан constrained the Balance recovery point in front of the block. In Win64 at `63c980f`, the left foot penetrated the block by 25.93 cm during recovery. Unity tests and CSV analysis now check both feet through the final frame with a tolerance below 1 mm. Standard D2 and the fall phase are unchanged.

- Перенос U-31, фаза 2: [таблица костей Rocketbox для ConfigurableJoint](../unity/rocketbox-joints.md), сверка в `tests/joints.tscn`. Адаптер и проверка PhysX остаются следующим этапом.

- Для I-13 добавлен отдельный Unity-стенд вооружённого D2 с парными прогонами, уроном и сбросом. [Запуск и методика](../unity/officer-impact-lab.md) · [Задача #218](https://github.com/rullina/kvartal01/issues/218)

В [PR #223 rullina/kvartal01](https://github.com/rullina/kvartal01/pull/223) стенд запускает показ падения и подъёма. В Win64 через Wine записаны по 24 дубля D2 и RootMotion. Активный риг принял импульс, а зазор левой кисти после IK вышел за допуск 3 см. D2 остаётся исходным вариантом. Опыт с ARC 3.0.0 ждёт установочного архива. [Отчёт и CSV](https://github.com/rullina/kvartal01/actions/runs/50602987231)

[Стенд I-13 · Звезда](../unity/i13-zvezda.md) сравнивает ARSA и Open Delirium++ на D2 в поединке, с ПМ и с «Нивой». В локальном плеере Win64 под Wine завершены 42 пары. Ввод человека и удобство на Windows пока не проверены. [rullina/kvartal01 #230](https://github.com/rullina/kvartal01/pull/230)

Профиль 7 продолжил I-13 от e979f90. В отдельном опыте с движущимися коробками ARSA остаётся пересечение у руки D2, Open++ — у стопы. Исходная физика оставлена режимом по умолчанию. [Методика и результаты 24 заездов](../unity/i13-zvezda.md#проверка-контактов--профиль-7)

- I‑13 «Два бойца». В CourtyardNiva подключены оба движка, ПМ, ближний бой и общий повтор поездки. [Проверки и границы интеграции](../unity/duo-sol.md).

- [StandingDuel controls](../unity/standing-duel.md) and [PR #221](https://github.com/rullina/kvartal01/pull/221) cover a separate `-kvDuel` run with one adult NPC, paired trials, replay and logging. Logic checks passed on .NET 8. Unity passed 108 EditMode tests at `36e892f`. All 37 Win64 trials under Wine recorded both views and matched the .NET command and event order. Review fixes account for loading at the start of the fight and return the leg after the opponent falls. Check controls, guard readability, sound and frame time on the gaming PC. Crowds, stairs and other NPC types are outside this test.

[PR #228](https://github.com/rullina/kvartal01/pull/228) compared the original and corrected PuppetMaster 1.5 controllers with Final IK 2.5 in the same Win64 player under Wine. The median angle between the barrel and the shot vector fell from 69.33° to 0.13°. A 28 N·s impulse triggered one step. On the B50 command the officer released the rifle and stopped holding the pose. Autonomous decisions to fall or brace with a hand remain open. [Setup, measurements and limits](../unity/i13-puppet-aim.md) · [1d48db2 takes](https://github.com/rullina/kvartal01/actions/runs/50641150757)
