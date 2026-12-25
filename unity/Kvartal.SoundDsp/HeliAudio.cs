using System;

namespace Kvartal.SoundDsp
{
    /// <summary>
    /// Rotor thump and turbine sound depend on RPM and damage (scripts/sound/heli_audio.gd). The host plays rotor_*, turbine_* and minigun.
    /// Only pitch and volume are computed here. Godot stores pitch_scale and volume_db as float32 node properties.
    /// </summary>
    public sealed class HeliAudio
    {
        public const float GunSilentDb = -80f;
        public const float GunFiringDb = 2f;

        public string Kind = "police";
        /// <summary>Target RPM in the range 0…1.2 (set_rpm).</summary>
        public double Rpm = 1.0;
        /// <summary>Damage in the range 0…1 (set_damage).</summary>
        public double Damage;

        public float RotorPitch = 1f, RotorDb = 0f;
        public float TurbinePitch = 1f, TurbineDb = 0f;

        double _rpm;
        double _t;

        public static string RotorClip(string kind) { return "rotor_" + kind; }
        public static string TurbineClip(string kind) { return "turbine_" + kind; }

        public void SetDamage(double k) { Damage = GdMath.Clamp(k, 0.0, 1.0); }

        public void Process(double dt)
        {
            _t += dt;
            _rpm = GdMath.MoveToward(_rpm, Rpm, dt * 0.6);
            double stumble = 1.0;
            if (Damage > 0.3)
                stumble = 1.0 - 0.06 * Damage * (0.5 + 0.5 * Math.Sin(_t * 7.3)) * (0.5 + 0.5 * Math.Sin(_t * 2.1));
            double rpmDb = GdMath.LinearToDb(GdMath.Clamp(_rpm, 0.001, 1.2));
            RotorPitch = (float)Math.Max(0.05, _rpm * stumble);
            RotorDb = (float)((Kind == "gunship" ? 2.0 : 0.0) + rpmDb);
            TurbinePitch = (float)Math.Max(0.05, 0.6 + 0.4 * _rpm + 0.25 * Damage);
            TurbineDb = (float)(-8.0 + rpmDb + 4.0 * Damage);
        }
    }
}
