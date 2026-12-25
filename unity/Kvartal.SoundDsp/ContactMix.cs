using Kvartal.Contracts;
using System;

namespace Kvartal.SoundDsp
{
    /// <summary>
    /// Body impacts by dv threshold, glass and sliding scrapes from scripts/sound/car/contact.gd.
    /// Keep the stock clips. Gemini recordings in `user://car_audio_gemini/` are optional in Godot, outside Git and excluded from the port.
    /// </summary>
    public sealed class ContactMix
    {
        public int Broken;
        public double Hold;
        public double Speed;
        public double Gain;
        public Vec3 Point = Vec3.Zero;
        public int Variant;
        public bool EstimateGlass = true;

        public static double ImpactDb(double dv)
        {
            // Keep light contact quiet so moderate and heavy collisions stand out.
            if (dv < 1.1)
                return GdMath.Lerp(-22.0, -10.0, GdMath.Smoothstep(0.12, 1.1, dv));
            if (dv < 3.65)
                return GdMath.Lerp(-9.0, -2.5, GdMath.Smoothstep(1.1, 3.65, dv));
            return GdMath.Lerp(-1.5, 3.0, GdMath.Smoothstep(3.65, 10.0, dv));
        }

        public void Hit(IAudioOut o, Vec3 at, Vec3 normal, double dv, double slide, bool inside)
        {
            bool side = Math.Abs(normal.Y) < 0.72;
            if (side && slide > 1.5)
            {
                // The chassis sends events at most once every 0.16 s. Extend the same loop.
                Hold = 0.22;
                Speed = slide;
                Point = at;
            }
            if (dv < 0.12)
                return;
            string clip = Clips.Tap;
            bool heavy = dv >= 3.65;
            if (heavy)
                clip = inside ? Clips.CrushCab : Clips.Crush;
            else if (dv >= 1.10)
                clip = Clips.Dent;
            double db = ImpactDb(dv);
            double pitch = 1.07 - 0.18 * GdMath.Smoothstep(0.1, 8.0, dv);
            if (dv >= 1.10)
                Variant += 1;
            o.Shot(clip, at, db, pitch, Buses.CarImpacts);
            // Estimate the sound for procedural bodywork from the impact side and force.
            if (!EstimateGlass || !side || dv < 5.2)
                return;
            int pane = Math.Abs(normal.X) > Math.Abs(normal.Z) ? (at.X > 0 ? 1 : 2) : (at.Z < 0 ? 4 : 8);
            if ((Broken & pane) != 0)
                return;
            Broken |= pane;
            if (pane == 4)
                return;
            var window = new Vec3((float)GdMath.Clamp(at.X, -0.74, 0.74), 1.16f, (float)GdMath.Clamp(at.Z, -0.65, 1.34));
            Glass(o, window, Math.Min(-3.0, db - 1.5), pitch);
        }

        public void Glass(IAudioOut o, Vec3 at, double db = -4.5, double pitch = 1.0)
        {
            o.Shot(Clips.Glass, at, db, pitch, Buses.CarImpacts);
        }

        public void Update(IAudioOut o, double dt)
        {
            Hold = Math.Max(0.0, Hold - dt);
            double level = Hold > 0 ? 0.68 * GdMath.Smoothstep(1.4, 9.0, Speed) : 0.0;
            Gain = GdMath.Lerp(Gain, level, 1.0 - Math.Exp(-dt * (level > Gain ? 32.0 : 15.0)));
            o.Layer(Clips.Scrape, Point, Gain, 0.69 + Math.Min(0.54, Speed / 26.0));
        }

        public void Stop()
        {
            Gain = 0.0;
            Hold = 0.0;
        }
    }
}
