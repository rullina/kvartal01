using System;

namespace Kvartal.SoundDsp
{
    /// <summary>
    /// Rain and wind volume and pitch from scripts/sound/weather.gd (`_process`). The host raycasts for the surface under each point
    /// and the roof overhead, supplying SpotSurface[i] and covered. Volume and pitch use float32 like Godot node properties.
    /// </summary>
    public sealed class WeatherMix
    {
        public const int SpotCount = 4;

        public double Rain;
        public double Wind;
        public float BedRainDb = -80f, BedRainPitch = 1f;
        public string BedRainBus = "Ambience";
        public float[] SpotDb = { -80f, -80f, -80f, -80f };
        public float[] SpotPitch = { 1f, 1f, 1f, 1f };
        public string[] SpotSurface = { "asphalt", "asphalt", "asphalt", "asphalt" };
        public float PuddleDb = -80f;
        public float BedWindDb = -80f, BedWindPitch = 1f;
        public double Gust;
        public double GustTarget;

        double _coverK;

        public double CoverK { get { return _coverK; } }

        public void SetRain(double k) { Rain = GdMath.Clamp(k, 0.0, 1.0); }

        public void SetWind(double k) { Wind = GdMath.Clamp(k, 0.0, 1.0); }

        /// <param name="listenerY">Listener height (float32 like Vector3.y).</param>
        /// <param name="covered">A roof is overhead according to a raycast within the last 0.4 s.</param>
        public void Process(double dt, float listenerY, bool covered, GodotRandom random)
        {
            _coverK = GdMath.MoveToward(_coverK, covered ? 1.0 : 0.0, dt * 2.5);
            double rk = Rain;
            double rainDb = GdMath.LinearToDb(Math.Max(rk, 0.0001));
            BedRainDb = (float)GdMath.Lerp(BedRainDb, rainDb - 20.0 + 3.0 * _coverK, Math.Min(1.0, dt * 3.0));
            BedRainBus = _coverK > 0.5 ? "Rain_Roof" : "Ambience";
            BedRainPitch = (float)GdMath.Lerp(1.0, 0.85, _coverK);
            bool anyWater = false;
            for (int i = 0; i < SpotCount; i++)
            {
                string s = SpotSurface[i];
                double db;
                double target = (SurfaceTables.SurfDb.TryGetValue(s, out db) ? db : -9.0) + rainDb - 8.0 * _coverK;
                SpotDb[i] = (float)GdMath.Lerp(SpotDb[i], target, Math.Min(1.0, dt * 4.0));
                double pitch;
                SpotPitch[i] = (float)(SurfaceTables.SurfPitch.TryGetValue(s, out pitch) ? pitch : 1.0);
                if (s == "water")
                    anyWater = true;
            }
            double puddleTarget = anyWater ? rainDb - 24.0 : -80.0;
            PuddleDb = (float)GdMath.Lerp(PuddleDb, puddleTarget, Math.Min(1.0, dt * 2.0));
            // Gusts vary slowly and randomly, growing stronger at higher elevations.
            if (Math.Abs(Gust - GustTarget) < 0.03)
                GustTarget = random.RandfRangeGlobal(0.0, 1.0);
            Gust = GdMath.MoveToward(Gust, GustTarget, dt * random.RandfRangeGlobal(0.08, 0.3));
            double height = GdMath.Clamp((listenerY - 2.0) / 14.0, 0.0, 1.0);
            double wdb = GdMath.LinearToDb(Math.Max(Wind, 0.0001)) - 17.0 + 7.0 * Gust + 5.0 * height - 6.0 * _coverK;
            BedWindDb = (float)GdMath.Lerp(BedWindDb, wdb, Math.Min(1.0, dt * 2.0));
            BedWindPitch = (float)(0.9 + 0.2 * Gust);
        }
    }
}
