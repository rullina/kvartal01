using Kvartal.Contracts;
using System;

namespace Kvartal.SoundDsp
{
    /// <summary>The Unity adapter plays the sound after DelaySeconds (Tween.tween_interval in Godot).</summary>
    public struct ScheduledShot
    {
        public double DelaySeconds;
        public string Clip;
        public Vec3 At;
        public double Db;
    }

    /// <summary>Doors, ignition key, starter and gear changes from scripts/sound/car/mechanics.gd.</summary>
    public sealed class MechanicsMix
    {
        public static readonly Vec3 Bonnet = new Vec3(0f, 0.72f, -1.19f);
        public static readonly Vec3 Boot = new Vec3(0f, 0.85f, 1.81f);
        static readonly Vec3 Gearbox = new Vec3(0f, 0.68f, -0.21f);

        public const double CrankSeconds = 1.68;
        public const double StartDelay = 0.43;
        public const double LatchDelay = 0.66;

        public int Gear;
        public double Crank;

        /// <summary>Play the opening sound immediately at −3 dB. When closing, also play the slam after 0.66 s at −7 dB.</summary>
        public ScheduledShot? Door(IAudioOut o, Vec3 at, bool close)
        {
            o.Shot(Clips.Door, at, -3.0, 1.0, Buses.Cars);
            if (!close)
                return null;
            return new ScheduledShot { DelaySeconds = LatchDelay, Clip = Clips.Shut, At = at, Db = -7.0 };
        }

        /// <summary>Turning the key on schedules "start" after 0.43 s. Turning it off plays "stop" immediately.</summary>
        public ScheduledShot? Key(IAudioOut o, bool on)
        {
            Crank = on ? CrankSeconds : 0.0;
            if (on)
                return new ScheduledShot { DelaySeconds = StartDelay, Clip = Clips.Start, At = Bonnet, Db = -5.0 };
            o.Shot(Clips.Stop, Bonnet, -10.0, 1.0, Buses.Cars);
            return null;
        }

        /// <returns>Engine volume multiplier that attenuates the engine while the starter cranks.</returns>
        public double Drive(IAudioOut o, int current, double dt)
        {
            if (Gear != 0 && Gear != current)
            {
                bool up = current > Gear && Gear > 0;
                o.Shot(up ? Clips.Shift : Clips.Select, Gearbox, up ? -14.0 : -16.0, current < 0 ? 0.90 : 1.0, Buses.Cars);
            }
            Gear = current;
            Crank = Math.Max(0.0, Crank - dt);
            return 1.0 - GdMath.Smoothstep(0.04, 0.60, Crank);
        }
    }
}
