using Kvartal.Contracts;
using System;

namespace Kvartal.SoundDsp
{
    /// <summary>Отложенный звук: адаптер Unity запускает его через DelaySeconds (в Godot — Tween.tween_interval).</summary>
    public struct ScheduledShot
    {
        public double DelaySeconds;
        public string Clip;
        public Vec3 At;
        public double Db;
    }

    /// <summary>scripts/sound/car/mechanics.gd: двери, ключ и стартёр, переключения передач.</summary>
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

        /// <summary>Дверь: сразу «открыть» -3 дБ, при закрытии через 0,66 с «захлопнуть» -7 дБ.</summary>
        public ScheduledShot? Door(IAudioOut o, Vec3 at, bool close)
        {
            o.Shot(Clips.Door, at, -3.0, 1.0, Buses.Cars);
            if (!close)
                return null;
            return new ScheduledShot { DelaySeconds = LatchDelay, Clip = Clips.Shut, At = at, Db = -7.0 };
        }

        /// <summary>Ключ: включение запускает отложенный «start» через 0,43 с, выключение сразу даёт «stop».</summary>
        public ScheduledShot? Key(IAudioOut o, bool on)
        {
            Crank = on ? CrankSeconds : 0.0;
            if (on)
                return new ScheduledShot { DelaySeconds = StartDelay, Clip = Clips.Start, At = Bonnet, Db = -5.0 };
            o.Shot(Clips.Stop, Bonnet, -10.0, 1.0, Buses.Cars);
            return null;
        }

        /// <returns>Множитель громкости двигателя: пока крутится стартёр, двигатель приглушён.</returns>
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
