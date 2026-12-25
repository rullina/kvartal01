using Kvartal.Contracts;
using System;

namespace Kvartal.SoundDsp
{
    /// <summary>RPM sample banks, throttle lift and rev limiter from scripts/sound/car/engine.gd.</summary>
    public sealed class EngineMix
    {
        struct Anchor { public double Rpm; public string Clip; public Anchor(double rpm, string clip) { Rpm = rpm; Clip = clip; } }

        static readonly Anchor[] Petrol =
        {
            new Anchor(870.0, Clips.Idle), new Anchor(1530.0, Clips.Low), new Anchor(2430.0, Clips.Pull),
            new Anchor(4200.0, Clips.Power), new Anchor(5490.0, Clips.Redline),
        };
        static readonly Anchor[] Coasting = { new Anchor(2460.0, Clips.Coast), new Anchor(3810.0, Clips.Overrun) };
        static readonly Anchor[] Diesel =
        {
            new Anchor(815.0, Clips.DieselIdle), new Anchor(1800.0, Clips.DieselPull), new Anchor(3000.0, Clips.DieselHigh),
        };

        public static readonly Vec3 Bonnet = new Vec3(0f, 0.72f, -1.19f);

        public double Rpm = 850.0;
        public double LoadFactor;
        public double CutTime;

        /// <param name="kind">"niva", "uaz" or "swat" (diesel).</param>
        public void Mix(IAudioOut o, string kind, double dt, double target, double gas, double shift, double gain)
        {
            Rpm = GdMath.Lerp(Rpm, target, 1.0 - Math.Exp(-dt * 27.0));
            double clutch = 1.0 - GdMath.Smoothstep(0.02, 0.32, shift);
            LoadFactor = GdMath.Lerp(LoadFactor, gas * clutch, 1.0 - Math.Exp(-dt * 14.0));
            // Audio-only rev limiter. The gearbox usually shifts first.
            double limit = GdMath.Smoothstep(5800.0, 6010.0, Rpm) * LoadFactor;
            CutTime = limit > 0.0 ? (CutTime + dt) % 0.115 : 0.0;
            double cut = limit * GdMath.Smoothstep(0.0, 0.025, CutTime) * (1.0 - GdMath.Smoothstep(0.06, 0.105, CutTime));
            double pitch = Rpm * (0.993 + 0.014 * LoadFactor - 0.048 * cut);
            double db = -11.5 + 5.5 * LoadFactor + 3.5 * GdMath.Smoothstep(900.0, 4700.0, Rpm) - 3.0 * (1.0 - clutch);
            gain *= GdMath.DbToLinear(db - 10.0 * cut);
            if (kind == "swat")
            {
                Bank(o, Diesel, pitch, gain);
                return;
            }
            if (kind == "uaz")
                pitch *= 0.93;
            double coast = GdMath.Smoothstep(1450.0, 2460.0, Rpm) * (1.0 - LoadFactor);
            Bank(o, Petrol, pitch, gain * Math.Sqrt(1.0 - coast));
            Bank(o, Coasting, pitch, gain * Math.Sqrt(coast) * 0.85);
        }

        void Bank(IAudioOut o, Anchor[] bank, double pitch, double gain)
        {
            // Crossfade adjacent samples while keeping the sum of squared amplitudes constant.
            double left = 1.0;
            for (int i = 0; i < bank.Length; i++)
            {
                double anchor = bank[i].Rpm;
                double right = 0.0;
                if (i + 1 < bank.Length)
                    right = GdMath.Smoothstep(anchor, bank[i + 1].Rpm, Rpm);
                o.Layer(bank[i].Clip, Bonnet, gain * Math.Sqrt(Math.Max(0.0, left - right)), pitch / anchor);
                left = right;
            }
        }
    }
}
