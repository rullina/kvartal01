using System;

namespace Kvartal.Game.Checks
{
    internal static class WildlifeEvidence
    {
        internal const string Flag = "-kvWildlifeProof";

        internal static bool Exclusive(string[] args) =>
            Array.IndexOf(args, Flag) >= 0 && Array.IndexOf(args, Flag) == Array.LastIndexOf(args, Flag) &&
            !Array.Exists(args, a => a == "-kvGameReplay" || a == "-kvCombatProof" || a == "-kvBench" ||
                a == "-nivaCheck" || a == "-kvYarikCheck" || a == "-batchmode" || a == "-nographics");

        internal static void Require(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException(reason);
        }

        internal static void Bleed(double biteHp, double hp, int hits, int pulses, float initial, float stain)
        {
            Require(hits == 1 && pulses == 1 && hp > 0 && Math.Abs(biteHp - hp - .4) < .001,
                "expected one dog wound and its first 0.4 HP pulse");
            Require(initial > 0 && stain > initial && stain <= 1, "player stain did not grow");
        }

        internal static void Treatment(double held, double remainingAtPress, int clots, int pulses,
            double hpAtPress, double hp, bool bleeding)
        {
            Require(held >= 2 && held < 2.2 && remainingAtPress > held + 1 &&
                clots == 1 && pulses == 3 && !bleeding && Math.Abs(hpAtPress - hp - .8) < .001,
                "missing timed first aid, natural clot, or incorrect HP");
        }

        internal static void Impact(int shot, string source, double loss, double before, double hp,
            int shots, int contacts, int impacts, int wounds, bool dead)
        {
            bool arrow = shot == 1;
            Require((arrow || shot == 2) && source == (arrow ? "arrow" : "bolt") &&
                shots == shot && contacts == shot && impacts == shot && wounds == shot,
                "shot, source, contact, damage or wound count mismatch");
            Require(before > 0 && loss > 0 && Math.Abs(before - hp - loss) < .001 &&
                (arrow ? !dead && hp > 0 && loss == 50 : dead && hp == 0 && loss <= 65),
                "expected full bow torso damage followed by lethal bolt");
        }
    }
}
