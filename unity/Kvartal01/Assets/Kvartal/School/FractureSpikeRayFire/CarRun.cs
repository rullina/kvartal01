// Правила заезда без Unity. Один экземпляр живёт от старта до R.
using System;

namespace Kvartal.School.Fracture.SpikeRayFire
{
    internal sealed class CarRun
    {
        public const float Threshold = 6f; // м/с по нормали, не скорость по спидометру
        public const float Crawl = 2f;
        public int ImpactFrame { get; private set; } = -1;
        public int BreakFrame { get; private set; } = -1;
        public float ImpactSpeed { get; private set; }
        public int PeakBodies { get; private set; }
        public float ContactMs { get; private set; }
        public float BreakMs { get; private set; }

        public static float NextSpeed(float speed, int pedal, bool brake, bool crawl, float dt)
        {
            float target = brake ? 0 : pedal * (crawl ? Crawl : pedal < 0 ? 9f : 24f);
            float rate = brake || speed * pedal < 0 || (crawl && Math.Abs(speed) > Crawl)
                ? 15f : pedal == 0 ? 2f : 7f;
            return speed + Math.Sign(target - speed) * Math.Min(Math.Abs(target - speed), rate * dt);
        }

        // Screen sampling is only a smoke test, not a visual-quality metric.
        public static bool FrameLooksVisible(int range, int brightPercent, int errorPinkPercent) =>
            range >= 40 && brightPercent >= 5 && errorPinkPercent < 5;

        public bool Hit(int frame, float normalSpeed)
        {
            if (ImpactFrame >= 0 || normalSpeed < Threshold) return false;
            ImpactFrame = frame;
            ImpactSpeed = normalSpeed;
            return true;
        }

        public void Sample(int frame, float previousFrameMs, int dynamicFragments)
        {
            if (ImpactFrame < 0) return;
            PeakBodies = Math.Max(PeakBodies, dynamicFragments);
            if (BreakFrame < 0 && dynamicFragments > 0) BreakFrame = frame;
            // В Update интервал unscaledDeltaTime относится к только что закончившемуся кадру.
            if (frame == ImpactFrame + 1) ContactMs = previousFrameMs;
            if (BreakFrame >= 0 && frame == BreakFrame + 1) BreakMs = previousFrameMs;
        }
    }
}

