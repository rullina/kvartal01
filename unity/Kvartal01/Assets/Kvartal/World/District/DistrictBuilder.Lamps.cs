using System;

namespace Kvartal.World.District
{
    public sealed partial class DistrictBuilder
    {
        // ------------------------------------------------------------ Lamps (_bulb(), _lamp(), _lamps())

        /// <summary>Roof ladder location from district.gd constants, used to place two wall lamps.</summary>
        const double LadderX = -17.16, LadderZ = -4.5;

        int lampCount;

        static LampBulb Bulb(V3 pos, V3 size, Rgba col, double energy, double rotX = 0.0) => new LampBulb
        {
            Size = size, Color = col, Energy = energy, Local = new Xf(Basis3.RotX(rotX), pos),
        };

        /// <summary><c>_lamp()</c> creates "Street" (downward spotlight and bulb) or "Wall" (omnidirectional light, rotY). Name = type + preceding lamp count.</summary>
        void Lamp(V3 at, string kind, double radius, double rotY = 0.0)
        {
            var l = new LampSpec { Name = kind + lampCount, Kind = kind };
            lampCount++;
            Rgba warm = new Rgba(1.0f, 0.72f, 0.42f);
            if (kind == "Street")
            {
                l.Local = Xf.At(at);
                l.Lights.Add(new LampLight
                {
                    Spot = true, Energy = 9.0, Range = 24.0, Angle = 62.0, Attenuation = 0.8, FogEnergy = 1.4, Color = warm, Shadow = false,
                    Local = new Xf(Basis3.RotX(-Math.PI / 2), new V3(0, -0.15, 0)),
                });
                l.Bulbs.Add(Bulb(new V3(0, -0.1, 0), new V3(0.5, 0.06, 0.24), new Rgba(1f, 0.93f, 0.8f), 8.0));
                l.ColliderSize = new V3(0.55, 0.3, 0.9);
            }
            else
            {
                l.Local = new Xf(Basis3.RotY(rotY), at);
                l.Lights.Add(new LampLight
                {
                    Spot = false, Energy = 3.0, Range = Math.Abs(radius) * 1.2, Attenuation = 1.2, FogEnergy = 0.8, Color = warm,
                    Local = Xf.At(0, -0.2, 0),
                });
                l.Bulbs.Add(Bulb(V3.Zero, new V3(0.5, 0.12, 0.22), new Rgba(1f, 0.93f, 0.8f), 6.0));
                l.ColliderSize = new V3(0.6, 0.3, 0.4);
            }
            sink.Lamp(l);
        }

        /// <summary>The "lamps" stage adds 11 street lamps (33.5 m spacing), 5 wall lamps, 2 by the ladder, 4 floodlight masts with 2 lights each and 10 bulbs without advancing rnd().</summary>
        public void Lamps()
        {
            sink.BeginStage("lamps");
            double x = -181.0;
            while (x <= 154.0)
            {
                Lamp(new V3(x, 8.09, 39.87 + x * 0.029), "Street", 17);
                x += 33.5;
            }
            foreach (double[] p in new[] { new[] { 15.0, 3.94, 15.04, 10 }, new[] { -152.0, 3.97, 23.61, 12 }, new[] { -28.62, 8.17, -3.2, 9 },
                         new[] { -23.0, 3.2, -11.3, 15 }, new[] { 13.0, 5.03, -23.6, 14 } })
                Lamp(new V3(p[0], p[1], p[2]), "Wall", p[3]);
            foreach (double h in new[] { 2.93, 7.42 })
            {
                var w = new Xf(Basis3.RotY(-Math.PI / 2), new V3(LadderX, 0, LadderZ)).Apply(new V3(-0.87, h - 0.086, 0.84 - 0.71));
                Lamp(w, "Wall", 6.6, Math.PI / 2);
            }
            // stadium floodlights (4 masts with 2 lights each)
            int n = 0;
            foreach (double[] xz in new[] { new[] { -66.5, -53.0 }, new[] { 0.5, -53.0 }, new[] { -66.5, -7.5 }, new[] { 0.5, -7.5 } })
            {
                double mx = xz[0], mz = xz[1];
                double sgn = mz < -30 ? 1.0 : -1.0;
                Beam(new V3(mx, 0, mz), new V3(mx, 12, mz), 0.32, C("#344453"), true, MatKind.Metal);
                Solid(mx, mz, 0.4, 0.4, 0, 11.4, "post");
                Box(mx, 12, mz, 2.87, 1.19, 0.16, C("#28313c"), 0, MatKind.Metal);
                var l = new LampSpec { Name = "Flood" + n, Kind = "Flood", Flood = true, Local = Xf.At(mx, 12, mz + 0.1 * sgn), ColliderSize = new V3(2.9, 1.2, 0.5) };
                n++;
                V3 aim = new V3(-33, 0, -30).Lerp(new V3(mx + (mx < -33 ? 14 : -14), 0, mz + 12 * sgn), 0.3);
                foreach (double i in new[] { -1.0, 1.0 })
                {
                    V3 lp = new V3(i * 0.68, 0, 0);
                    // look_at_from_position aims from the world point (fixture + light) toward the target, excluding parent rotation.
                    V3 dir = (aim + new V3(i * 4, 0, 0)) - (l.Local.O + lp);
                    l.Lights.Add(new LampLight
                    {
                        Spot = true, Energy = 6.5, Range = 55.0, Angle = 38.0, Attenuation = 0.6, FogEnergy = 0.7, Shadow = i > 0.0,
                        Color = new Rgba(0.78f, 0.9f, 1.0f), Local = new Xf(Basis3.LookingAt(dir, V3.Up), lp),
                    });
                }
                for (int i = -2; i <= 2; i++)
                    foreach (double j in new[] { -1.0, 1.0 })
                        l.Bulbs.Add(Bulb(new V3(i * 0.536, j * 0.255, 0.1 * sgn), new V3(0.47, 0.41, 0.06), new Rgba(0.9f, 0.97f, 1.0f), 9.0, 0.31 * sgn));
                sink.Lamp(l);
            }
        }
    }
}
