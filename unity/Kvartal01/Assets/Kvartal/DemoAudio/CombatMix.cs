using System;
using Kvartal.Contracts;

namespace Kvartal.DemoAudio
{
    public enum CombatCue
    {
        Pistol, Mechanism, Reflection, Reload, MagOut, MagIn, Slide, Casing,
        Wood, Metal, Stone, Glass, Step, Gear, Reply, PlayerHit, VehicleDamage
    }

    internal enum CombatBus { Guns, YardShots, Impacts, Foley }

    // Maxima before distance attenuation. Reserve headroom for the existing five sources.
    internal readonly struct CombatMix
    {
        internal const float EventBudget = .52f, CourtyardTrim = .55f;
        internal readonly CombatBus Bus;
        internal readonly float Gain, Delay, Range;

        CombatMix(CombatBus bus, float gain, float range = 0, float delay = 0)
        {
            Bus = bus;
            Gain = gain;
            Range = range;
            Delay = delay;
        }

        internal static CombatMix For(CombatCue cue, bool sprint = false)
        {
            switch (cue)
            {
                case CombatCue.Pistol:     return new CombatMix(CombatBus.Guns, .30f);
                case CombatCue.Mechanism:  return new CombatMix(CombatBus.Guns, .065f, 0, .028f);
                case CombatCue.Reflection: return new CombatMix(CombatBus.YardShots, .075f, 45, .082f);
                case CombatCue.Reload:     return new CombatMix(CombatBus.Guns, .45f);
                case CombatCue.MagOut:
                case CombatCue.MagIn:
                case CombatCue.Slide:      return new CombatMix(CombatBus.Guns, .09f);
                case CombatCue.Casing:     return new CombatMix(CombatBus.Foley, .07f, 16);
                case CombatCue.Wood:
                case CombatCue.Metal:
                case CombatCue.Stone:      return new CombatMix(CombatBus.Impacts, .14f, 45);
                case CombatCue.Glass:      return new CombatMix(CombatBus.Impacts, .26f, 45);
                case CombatCue.Step:       return new CombatMix(CombatBus.Foley, sprint ? .13f : .10f, 28);
                case CombatCue.Gear:       return new CombatMix(CombatBus.Foley, sprint ? .036f : .028f, 28, .036f);
                case CombatCue.Reply:      return new CombatMix(CombatBus.Guns, .20f, 70);
                case CombatCue.PlayerHit: return new CombatMix(CombatBus.Impacts, .28f);
                case CombatCue.VehicleDamage: return new CombatMix(CombatBus.Impacts, .24f, 38);
                default: throw new ArgumentOutOfRangeException(nameof(cue));
            }
        }

        // Ignore continuous, directionless health drain. A lethal loss always gets a final onset.
        internal static bool HitLevel(double lostHp, bool directional, bool fatal, out float db)
        {
            db = 0;
            if (!(lostHp > 0) || double.IsInfinity(lostHp)) return false;
            if (fatal) return true;
            if (!directional) return false;
            db = -10f * (1f - (float)Math.Min(1, lostHp / 30));
            return true;
        }

        internal static float HitPan(float side) =>
            Mix.Finite(side) ? .65f * Math.Max(-1, Math.Min(1, side)) : 0;

        // Positive input cannot exceed the category ceiling.
        internal static float Level(float db) =>
            Mix.Finite(db) ? (float)Math.Pow(10, Math.Min(db, 0) / 20.0) : 0;

        internal static float Trim(float sum) => sum > EventBudget ? EventBudget / sum : 1f;

        internal static CombatCue? Contact(string surface)
        {
            switch (surface)
            {
                case SurfaceKinds.Wood:
                case SurfaceKinds.Fence: return CombatCue.Wood;
                case SurfaceKinds.Metal:
                case SurfaceKinds.Car: return CombatCue.Metal;
                case null:
                case "":
                case SurfaceKinds.Stone:
                case SurfaceKinds.Concrete:
                case SurfaceKinds.Brick:
                case SurfaceKinds.Wall:
                case SurfaceKinds.Asphalt: return CombatCue.Stone;
                default: return null;
            }
        }

        internal static CombatCue? Local(string key)
        {
            switch (key)
            {
                case "metal": return CombatCue.Reload;
                case "pm_mag_out": return CombatCue.MagOut;
                case "pm_mag_in": return CombatCue.MagIn;
                case "pm_slide": return CombatCue.Slide;
                default: return null;
            }
        }

        internal static CombatCue? Spatial(string key)
        {
            switch (key)
            {
                case "glass_break": return CombatCue.Glass;
                case "vehicle_damage": return CombatCue.VehicleDamage;
                case "casing": return CombatCue.Casing;
                case "swat_step":
                case "swat_sprint": return CombatCue.Step;
                default: return null;
            }
        }
    }
}
