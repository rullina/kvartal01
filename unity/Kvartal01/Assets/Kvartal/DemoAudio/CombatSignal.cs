using System;

namespace Kvartal.DemoAudio
{
    // Original mono fallbacks. Render once at setup, never in the firing or contact callback.
    internal static class CombatSignal
    {
        internal const int Rate = 48000;
        const int Ms = Rate / 1000;
        const double RadiansPerHz = 2 * Math.PI / Rate;

        internal static float[] Render(CombatCue cue)
        {
            var sound = new Sound();
            return sound.Render(cue);
        }

        sealed class Sound
        {
            float[] pcm;
            uint seed = 0x3ea95c27;

            double Random01()
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                return seed / (double)uint.MaxValue;
            }

            // Times in ms. A noise impulse between two one-pole cutoffs models friction and debris.
            void Burst(double start, double level, double lowHz, double highHz, double decay, double rise = .1)
            {
                double slow = 0, fast = 0, band = 0;
                double a = 1 - Math.Exp(-RadiansPerHz * lowHz);
                double b = 1 - Math.Exp(-RadiansPerHz * highHz);
                double gain = level * Math.Sqrt(Rate / (highHz - lowHz));
                double fall = Math.Exp(-1 / (decay * Ms));
                int first = (int)(start * Ms), end = Math.Min(pcm.Length, first + (int)(7 * decay * Ms));
                for (int i = first; i < end; i++)
                {
                    double noise = Random01() * 2 - 1;
                    slow += a * (noise - slow);
                    fast += b * (noise - fast);
                    band += b * (fast - slow - band);
                    pcm[i] += (float)(band * gain * Math.Min(1, (i - first) / (rise * Ms)));
                    gain *= fall;
                }
            }

            // Damped mode, evaluated by recurrence to keep synthesis off the transcendental hot path.
            void Ring(double start, double level, double hz, double decay)
            {
                double r = Math.Exp(-1 / (decay * Ms));
                double a = 2 * r * Math.Cos(hz * RadiansPerHz), b = r * r;
                double y = 0, prev = -level * Math.Sin(hz * RadiansPerHz) / r;
                int first = (int)(start * Ms), end = Math.Min(pcm.Length, first + (int)(7 * decay * Ms));
                for (int i = first; i < end; i++)
                {
                    pcm[i] += (float)y;
                    double next = a * y - b * prev;
                    prev = y;
                    y = next;
                }
            }

            void Click(double at, double gain, double hz)
            {
                Burst(at, gain, 900, 10500, 2);
                Ring(at, gain * .84, hz, 6);
                Ring(at, gain * .39, hz * 2.31, 9);
            }

            void MagazineOut()
            {
                Click(0, .66, 1520);
                Click(22, .44, 740);
                Burst(34, .26, 620, 5600, 51, 29);
                Click(136, .28, 2340);
            }

            void MagazineIn(int start)
            {
                Click(start, .42, 790);
                Burst(start + 8, .32, 450, 5100, 86, 76);
                Burst(start + 205, .94, 85, 800, 11);
                Click(start + 210, 1, 1090);
                Click(start + 219, .52, 2370);
            }

            void Reflection(float[] dry, int start, double level, double cutoff)
            {
                double filtered = 0, c = 1 - Math.Exp(-RadiansPerHz * cutoff);
                for (int i = 0; i < dry.Length; i++)
                {
                    filtered += c * (dry[i] - filtered);
                    pcm[start * Ms + i] += (float)(filtered * level);
                }
            }

            void Shot(CombatCue cue)
            {
                bool swat = cue == CombatCue.Reply;
                pcm = new float[155 * Ms];
                // Pressure pulse, crack, then a slower low-frequency body.
                Ring(0, 1.65, swat ? 380 : 230, 2.8);
                Burst(0, 1.4, 1700, 12700, swat ? 4.1 : 2.2);
                Burst(.3, .89, 440, swat ? 5100 : 3100, 11);
                Burst(1, .89, 95, swat ? 960 : 580, 17, 1.2);
                Burst(2, .55, 58, swat ? 370 : 224, 28, 2);
                if (cue == CombatCue.Pistol) return;

                // The service delays the PM reflection. The reply travels as a single spatial source.
                float[] dry = pcm;
                int start = swat ? 68 : 0;
                double gain = swat ? .29 : 1;
                pcm = new float[(start + 410) * Ms];
                if (swat) Reflection(dry, 0, 1, 5900);
                Reflection(dry, start, gain, 3150);
                Reflection(dry, start + 19, -.52 * gain, 2200);
                Reflection(dry, start + 47, .32 * gain, 1200);
                Reflection(dry, start + 91, .18 * gain, 860);
                Burst(start + 10, .24 * gain, 140, 1500, 77, 24);
            }

            internal float[] Render(CombatCue cue)
            {
                switch (cue)
                {
                    case CombatCue.Pistol:
                    case CombatCue.Reflection:
                    case CombatCue.Reply:
                        Shot(cue);
                        break;
                    case CombatCue.Mechanism:
                        pcm = new float[106 * Ms];
                        Click(0, .84, 1760);
                        Burst(3, .28, 380, 6500, 12);
                        Click(27, 1, 890);
                        Click(31, .58, 2530);
                        break;
                    case CombatCue.Reload:
                        // D1 sends one generic reload. Only the separate Slide cue implies slide motion.
                        pcm = new float[1280 * Ms];
                        MagazineOut();
                        Burst(310, .13, 200, 3300, 125, 82);
                        Burst(677, .18, 320, 4200, 110, 94);
                        MagazineIn(950);
                        break;
                    case CombatCue.MagOut:
                        pcm = new float[272 * Ms];
                        MagazineOut();
                        break;
                    case CombatCue.MagIn:
                        pcm = new float[330 * Ms];
                        MagazineIn(0);
                        break;
                    case CombatCue.Slide:
                        pcm = new float[235 * Ms];
                        Click(0, .48, 1790);
                        Burst(3, .49, 480, 5800, 56, 29);
                        Click(78, .65, 2210);
                        Click(126, 1, 880);
                        Burst(126, .86, 110, 910, 12);
                        break;
                    case CombatCue.Casing:
                        pcm = new float[485 * Ms];
                        // One ground contact with progressively softer and closer rebounds.
                        double level = 1, gap = 136, contact = 0;
                        for (int i = 0; i < 5; i++)
                        {
                            Burst(contact, .65 * level, 810, 8900, 1.7);
                            Ring(contact, level * .39, 1630, 8);
                            Ring(contact, level * (.4 + Random01() * .4), 3940, 26);
                            Ring(contact, level * .46, 6385, 18);
                            Ring(contact, level * .22, 8970, 10);
                            level *= .62;
                            contact += gap;
                            gap *= .72;
                        }
                        break;
                    case CombatCue.PlayerHit:
                        // Blunt body impact with a short fabric snap, no vocal layer.
                        pcm = new float[215 * Ms];
                        Burst(0, .52, 640, 5200, 6);
                        Ring(0, .89, 152, 12);
                        Burst(1, .96, 80, 510, 22, 2);
                        Ring(4, .77, 84, 32);
                        Burst(18, .26, 390, 2150, 33, 11);
                        break;
                    case CombatCue.VehicleDamage:
                        // Chassis knock followed by sheet metal flex and loose trim.
                        pcm = new float[390 * Ms];
                        Burst(0, .91, 100, 1340, 15);
                        Ring(0, .86, 111, 42);
                        Ring(2, .54, 319, 43);
                        Burst(7, .62, 280, 4600, 44, 8);
                        Ring(24, .34, 645, 55);
                        for (int i = 0; i < 6; i++)
                            Click(50 + i * 26 + Random01() * 18, .31 - .04 * i, 860 + 430 * Random01());
                        break;
                    case CombatCue.Wood:
                        pcm = new float[208 * Ms];
                        Burst(0, .8, 180, 1450, 17);
                        Ring(0, 1, 324, 21);
                        Ring(0, .48, 773, 11);
                        for (int i = 0; i < 9; i++) Burst(Random01() * 67, .4, 930, 6500, 3);
                        break;
                    case CombatCue.Metal:
                        pcm = new float[370 * Ms];
                        Burst(0, 1, 180, 8400, 6);
                        Ring(0, .67, 734, 61);
                        Ring(0, .51, 1697, 48);
                        Ring(0, .38, 3350, 37);
                        break;
                    case CombatCue.Stone:
                        pcm = new float[240 * Ms];
                        Burst(0, 1, 330, 8100, 11);
                        Burst(0, .86, 96, 630, 18);
                        for (int i = 0; i < 20; i++) Burst(Random01() * 151, .17, 270, 3400, 5);
                        break;
                    case CombatCue.Glass:
                        pcm = new float[920 * Ms];
                        Burst(0, 1, 340, 8700, 32);
                        Ring(0, .56, 1480, 28);
                        for (int i = 0; i < 70; i++)
                        {
                            double t = Random01();
                            double at = 7 + 720 * t * t, hz = 1620 + 4900 * Random01();
                            Ring(at, .36 * (1 - t), hz, 14 + Random01() * 39);
                            Burst(at, .19 * (1 - t), 1600, 11000, 4);
                        }
                        break;
                    case CombatCue.Step:
                        pcm = new float[276 * Ms];
                        Burst(0, .94, 52, 260, 32, 3);
                        Burst(2, .41, 300, 2200, 23, 2);
                        Burst(64, .63, 100, 690, 35, 8);
                        Burst(79, .25, 690, 3800, 29, 13);
                        break;
                    case CombatCue.Gear:
                        pcm = new float[260 * Ms];
                        Burst(0, .29, 680, 4600, 53, 21);
                        Click(18, .24, 1650);
                        Click(73, .16, 2200);
                        break;
                    default: throw new ArgumentOutOfRangeException(nameof(cue));
                }

                // Soft saturation keeps the body audible under the transient. Leave headroom for the mixer.
                float peak = 0, bass = 0;
                float highPass = 1 - (float)Math.Exp(-RadiansPerHz * 24);
                for (int i = 0; i < pcm.Length; i++)
                {
                    float x = pcm[i];
                    x /= 1 + Math.Abs(x);
                    bass += highPass * (x - bass);
                    float fade = Math.Min(1, (pcm.Length - 1 - i) / (12f * Ms));
                    pcm[i] = fade * (x - bass);
                    peak = Math.Max(peak, Math.Abs(pcm[i]));
                }
                float gain = .9f / peak;
                for (int i = 0; i < pcm.Length; i++) pcm[i] *= gain;
                return pcm;
            }
        }
    }
}
