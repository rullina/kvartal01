using System;
using Kvartal.Contracts;

namespace Kvartal.Sound
{
    /// <summary>Shot plan (sound.gd shot). Time in seconds, volume in dB.</summary>
    public struct ShotPlan
    {
        public bool Far;           // beyond 180 m, only a muted "far" report
        public string Clip;        // "far" or "report"
        public double DelaySeconds;
        public double VolumeDb;
        public double Pitch;
        public bool HasTail;       // courtyard echo tail (_shot_space)
        public double TailVolumeDb;
        public double TailPitch;
    }

    /// <summary>Surface impact plan (sound.gd impact).</summary>
    public struct ImpactPlan
    {
        public string Clip;
        public double VolumeDb;
        public bool Ricochet;
        public string RicochetClip;
        public double RicochetVolumeDb;
        public double RicochetMaxDb;
    }

    /// <summary>Deterministic explosion plan (sound.gd explosion) without random pitch or debris variation.</summary>
    public struct ExplosionPlan
    {
        public double DelaySeconds;
        public double PowerClamped;
        public double BoomVolumeDb;
        public double SubBoomVolumeDb;
        public double TailVolumeDb;
        public double TailPitch;
        public string TailName;
        public int DebrisCount;
        public bool TriggersConcussion;
        public double ConcussionDelaySeconds;
        public double ConcussionStrength;
    }

    /// <summary>
    /// Engine-independent sound selection rules from scripts/sound/sound.gd. SfxTable supplies values.
    /// Kvartal.Contracts supplies coordinates and surfaces.
    /// </summary>
    public sealed class SfxRouting
    {
        public const double FarShotDistance = 180.0;
        public const double RicochetDistance = 65.0;
        public const double WhizDistance = 6.0;
        public const double HitConfirmMinMs = 40.0;
        public const double FarShotBoostDb = 4.0;
        public const double FarShotPitchScale = 0.8;
        public const double ExplosionMinPower = 0.3;
        public const double ExplosionMaxPower = 3.0;
        public const double ExplosionConcussionRadiusPerPower = 28.0;
        public const double ExplosionConcussionDelayOffset = 0.12;
        public const double ExplosionSubBoomDb = 9.0;
        public const double ExplosionTailDb = 6.0;
        public const double ExplosionTailPitch = 0.7;

        readonly SfxTable table;

        public SfxRouting(SfxTable table)
        {
            if (table == null) throw new ArgumentNullException("table");
            this.table = table;
        }

        public SfxTable Table { get { return table; } }

        /// <summary>Try exact profile name, then strip trailing digits, then use the prefix before "_", then the default profile.</summary>
        public SfxProfile Profile(string name)
        {
            name = name ?? "";
            var p = table.Find(name);
            if (p != null) return p;
            p = table.Find(name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'));
            if (p != null) return p;
            int us = name.IndexOf('_');
            p = table.Find(us < 0 ? name : name.Substring(0, us));
            return p ?? table.@default;
        }

        public bool IsUi(string name) { return table.ui_sounds.Contains(name); }

        public bool IsLoop(string name) { return table.loops.Contains(name); }

        /// <summary>Play routes interface sounds to UI, remaps World to Near and otherwise uses the profile bus.</summary>
        public string PlayBus(string name)
        {
            if (IsUi(name)) return "UI";
            string bus = Profile(name).bus;
            return bus == "World" ? "Near" : bus;
        }

        /// <summary>
        /// Weather intensity 0..1 for Sfx.play("rain"/"wind", volume_db, loop=true) (sound.gd:149-152).
        /// </summary>
        public static double WeatherLoopLevel(string name, double volumeDb)
        {
            if (name == "rain") return Clamp(DbToLinear(volumeDb + 6.0), 0.0, 1.0);
            if (name == "wind") return Clamp(DbToLinear(volumeDb + 14.0), 0.0, 1.0);
            return 0.0;
        }

        /// <summary>Hit confirmation clip key uses head → hit_head, kill → hit_kill, otherwise hit_tick.</summary>
        public static string HitConfirmClip(string kind)
        {
            if (kind == "head") return "hit_head";
            if (kind == "kill") return "hit_kill";
            return "hit_tick";
        }

        public const double HitConfirmVolumeDb = -4.0;

        /// <summary>Allow at least 40 ms between sounds. If playback is allowed, record the time and return true.</summary>
        public bool HitConfirmGate(double nowMs, ref double lastMs)
        {
            if (nowMs - lastMs < HitConfirmMinMs) return false;
            lastMs = nowMs;
            return true;
        }

        public static double HurtVolumeDb(double amount)
        {
            return Clamp(-8.0 + amount * 0.25, -8.0, 0.0);
        }

        public ShotPlan Shot(Vec3 pos, Vec3 listener, string kind, double volumeDb)
        {
            var k = table.FindShot(kind ?? "") ?? table.FindShot("rifle");
            double d = pos.DistanceTo(listener);
            double delay = d / table.constants.SPEED_OF_SOUND;
            var plan = new ShotPlan { DelaySeconds = delay };
            if (d > FarShotDistance)
            {
                plan.Far = true;
                plan.Clip = "far";
                plan.VolumeDb = k.db + volumeDb + FarShotBoostDb;
                plan.Pitch = k.pitch * FarShotPitchScale;
                return plan;
            }
            plan.Clip = "report";
            plan.VolumeDb = k.db + volumeDb;
            plan.Pitch = k.pitch;
            plan.HasTail = true;
            plan.TailVolumeDb = k.db + k.tail_db + volumeDb;
            plan.TailPitch = k.pitch;
            return plan;
        }

        /// <summary>Explosion plan from sound.gd explosion includes delay, volumes, debris count, concussion threshold and strength.</summary>
        public ExplosionPlan Explosion(Vec3 pos, Vec3 listener, double power = 1.0)
        {
            double d = pos.DistanceTo(listener);
            double delay = d / table.constants.SPEED_OF_SOUND;
            double pw = Clamp(power, ExplosionMinPower, ExplosionMaxPower);
            double concRadius = ExplosionConcussionRadiusPerPower * pw;
            bool conc = d < concRadius;
            return new ExplosionPlan
            {
                DelaySeconds = delay,
                PowerClamped = pw,
                BoomVolumeDb = 8.0 + 6.0 * Math.Log(pw) / Math.Log(10.0),
                SubBoomVolumeDb = ExplosionSubBoomDb,
                TailVolumeDb = ExplosionTailDb,
                TailPitch = ExplosionTailPitch,
                TailName = "boom",
                DebrisCount = 3 + (int)(pw * 3.0),
                TriggersConcussion = conc,
                ConcussionDelaySeconds = conc ? delay + ExplosionConcussionDelayOffset : 0.0,
                ConcussionStrength = conc ? 1.0 - d / concRadius : 0.0,
            };
        }

        public ImpactPlan Impact(Vec3 pos, Vec3 listener, string surface, double volumeDb)
        {
            surface = surface ?? SurfaceKinds.Stone;
            string nm = ImpactClip(surface);
            double db = volumeDb + (nm == SurfaceKinds.Stone ? -4.0 : -2.0);
            if (nm == SurfaceKinds.Water) db -= 8.0;
            var plan = new ImpactPlan { Clip = nm, VolumeDb = db };
            if (pos.DistanceTo(listener) < RicochetDistance && IsRicochetSurface(surface))
            {
                plan.Ricochet = true;
                plan.RicochetClip = nm == SurfaceKinds.Metal ? "ricochet_metal" : "ricochet_wall";
                plan.RicochetVolumeDb = db - 6.0;
                plan.RicochetMaxDb = -4.0;
            }
            return plan;
        }

        public ImpactPlan Impact(Vec3 pos, Vec3 listener, ISurface surface, double volumeDb)
        {
            return Impact(pos, listener, SurfaceKinds.ForImpact(surface), volumeDb);
        }

        public static string ImpactClip(string surface)
        {
            switch (surface)
            {
                case SurfaceKinds.Metal: return SurfaceKinds.Metal;
                case SurfaceKinds.Glass: return SurfaceKinds.Glass;
                case SurfaceKinds.Stone: return SurfaceKinds.Stone;
                case SurfaceKinds.Concrete: return SurfaceKinds.Stone;
                case SurfaceKinds.Brick: return SurfaceKinds.Stone;
                case SurfaceKinds.Wood: return SurfaceKinds.Fence;
                case SurfaceKinds.Fence: return SurfaceKinds.Fence;
                case SurfaceKinds.Flesh: return "hit";
                case SurfaceKinds.Water: return SurfaceKinds.Water;
                case SurfaceKinds.Car: return SurfaceKinds.Metal;
                default: return SurfaceKinds.Stone;
            }
        }

        static bool IsRicochetSurface(string s)
        {
            return s == SurfaceKinds.Metal
                || s == SurfaceKinds.Car
                || s == SurfaceKinds.Stone
                || s == SurfaceKinds.Concrete
                || s == SurfaceKinds.Brick
                || s == SurfaceKinds.Wall;
        }

        /// <summary>Bullets passing the ear whistle and crack only within 6 m.</summary>
        public static bool WhizAudible(Vec3 pos, Vec3 listener) { return pos.DistanceTo(listener) < WhizDistance; }

        static double DbToLinear(double db) { return Math.Pow(10.0, db / 20.0); }
        static double Clamp(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }
}
