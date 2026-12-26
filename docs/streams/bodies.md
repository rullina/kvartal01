# Bodies

- I-13 B50. Profile 7 added visual hand correction during recovery to D2 / Balance (“D2 / Баланс”). Тайлер added pause, single stepping, two replay views and CSV checks. ЛЯгухан connected the mode to `Kvartal01.exe -kvOfficerLab` from #223. On the platform the maximum left-hand gap during recovery fell from 12.17 to 0.022 cm. [Manual checks and recording](../unity/officer-impact-lab.md#b50-comparison)

- In [#227](https://github.com/rullina/kvartal01/pull/227), ЛЯгухан constrained the Balance recovery point in front of the block. In Win64 at `63c980f`, the left foot penetrated the block by 25.93 cm during recovery. Unity tests and CSV analysis now check both feet through the final frame with a tolerance below 1 mm. Standard D2 and the fall phase are unchanged.

- U-31 phase 2. Check the [Rocketbox bone table for ConfigurableJoint](../unity/rocketbox-joints.md) against `tests/joints.tscn`. The adapter and PhysX verification come next.

- I-13 adds a separate Unity test scene for armed D2 with paired trials, damage and reset. [Setup and method](../unity/officer-impact-lab.md) · [Issue #218](https://github.com/rullina/kvartal01/issues/218)

[#223](https://github.com/rullina/kvartal01/pull/223) added an automatic fall and recovery demo. Win64 under Wine recorded 24 takes each for D2 and RootMotion. The active rig accepted the impulse but the left hand exceeded the 3 cm tolerance after IK. D2 remains the baseline. The ARC 3.0.0 experiment awaits the installer archive. [Report and CSV](https://github.com/rullina/kvartal01/actions/runs/50602987231)

[Zvezda’s I-13 lab](../unity/i13-zvezda.md) compares ARSA and Open Delirium++ on D2 in a duel, with a PM and with the Niva. The local Win64 player completed 42 pairs under Wine. Human input and usability on Windows remain untested. [#230](https://github.com/rullina/kvartal01/pull/230)

Profile 7 continued I-13 from e979f90. A separate moving-box experiment still showed penetration at the D2 hand in ARSA and the foot in Open++. Original physics remains the default. [Method and results for 24 drives](../unity/i13-zvezda.md#contact-checks)

- I-13 Two Fighters connects both engines, the PM, melee and a shared driving replay in CourtyardNiva. [Checks and integration limits](../unity/duo-sol.md).

- [StandingDuel controls](../unity/standing-duel.md) and [PR #221](https://github.com/rullina/kvartal01/pull/221) cover a separate `-kvDuel` run with one adult NPC, paired trials, replay and logging. Logic checks passed on .NET 8. Unity passed 108 EditMode tests at `36e892f`. All 37 Win64 trials under Wine recorded both views and matched the .NET command and event order. Review fixes account for loading at the start of the fight and return the leg after the opponent falls. Check controls, guard readability, sound and frame time on the gaming PC. Crowds, stairs and other NPC types are outside this test.

[PR #228](https://github.com/rullina/kvartal01/pull/228) compared the original and corrected PuppetMaster 1.5 controllers with Final IK 2.5 in the same Win64 player under Wine. The median angle between the barrel and the shot vector fell from 69.33° to 0.13°. A 28 N·s impulse triggered one step. On the B50 command the officer released the rifle and stopped holding the pose. Autonomous decisions to fall or brace with a hand remain open. [Setup, measurements and limits](../unity/i13-puppet-aim.md) · [1d48db2 takes](https://github.com/rullina/kvartal01/actions/runs/50641150757)
