using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>HUD red flash accumulator (hurt in hud.gd). Add 0.25 + damage/48, cap at 1 and decay by 1.4 per second.</summary>
    public sealed class HurtMeter
    {
        public double Value { get; private set; }

        public void Add(double amount) => Value = Math.Min(1.0, Value + 0.25 + amount / 48.0);

        public void Tick(double dt) => Value = Math.Max(0.0, Value - dt * 1.4);

        public void Reset() => Value = 0.0;
    }

    /// <summary>
    /// Red vignette and damage arrows from scripts/core/damage.gd. Unity uGUI (U-13) handles rendering and audio
    /// using this logic for arrow visibility, edge redness and heartbeat timing.
    /// This port excludes damage.gdshader and heartbeat synthesis.
    /// </summary>
    public sealed class DamageOverlay
    {
        public const double Fade = 1.1;
        public const double LowHp = 30.0;
        public const int MaxImpacts = 4;

        public struct Impact
        {
            public Vec3 Direction;
            public double Time;
            public double Strength;
        }

        readonly List<Impact> impacts = new List<Impact>();

        public IReadOnlyList<Impact> Impacts => impacts;
        public double Critical { get; private set; }
        public double Pulse { get; private set; }
        public double BeatTime { get; private set; }
        public bool EdgeVisible { get; private set; }
        public bool ArrowsVisible { get; private set; }

        /// <summary>Signal a heartbeat with volume in dB. The subscriber plays it.</summary>
        public event Action<double> Heartbeat;

        public void Reset()
        {
            impacts.Clear();
            EdgeVisible = false;
            ArrowsVisible = false;
            StopBeat();
        }

        void StopBeat()
        {
            Critical = 0.0; BeatTime = 0.0; Pulse = 0.0;
        }

        /// <summary>Record damage amount and incoming direction (from) for PlayerHealth.HitDirection.</summary>
        public void OnHit(double amount, Vec3 from)
        {
            if (!from.IsFinite || from.LengthSquared < 0.0001f) return;
            for (int i = impacts.Count - 1; i >= 0; i--)
                if (from.Dot(impacts[i].Direction) > 0.93) impacts.RemoveAt(i);
            if (impacts.Count == MaxImpacts) impacts.RemoveAt(0);
            impacts.Add(new Impact { Direction = from, Time = Fade, Strength = Math.Clamp(amount / 35.0, 0.0, 1.0) });
        }

        /// <summary>
        /// UI frame. dt uses real seconds (divide by timeScale during slow motion).
        /// hurt = HurtMeter.Value, hp = player health, visible = player and layer visible in the tree.
        /// </summary>
        public void Update(double dt, double hurt, double hp, bool isDowned, bool visible = true, double timeScale = 1.0)
        {
            dt /= Math.Max(0.001, timeScale);
            if (!visible || isDowned)
            {
                if (EdgeVisible || ArrowsVisible || Critical > 0.0) Reset();
                return;
            }
            if (hp <= LowHp)
            {
                Critical = Lerp(0.38, 1.0, 1.0 - hp / LowHp);
                BeatTime -= dt;
                if (BeatTime <= 0.0)
                {
                    BeatTime = Lerp(0.90, 0.48, Critical);
                    Pulse = 1.0;
                    Heartbeat?.Invoke(Lerp(-15.0, -6.0, Critical));
                }
                Pulse = Math.Max(0.0, Pulse - dt * 4.1);
            }
            else if (Critical > 0.0)
            {
                StopBeat();
            }
            EdgeVisible = hurt > 0.0 || Critical > 0.0;
            for (int i = impacts.Count - 1; i >= 0; i--)
            {
                Impact it = impacts[i];
                it.Time -= dt;
                if (it.Time <= 0.0) impacts.RemoveAt(i);
                else impacts[i] = it;
            }
            ArrowsVisible = impacts.Count > 0;
        }

        /// <summary>
        /// Rotate the world hit direction by -yaw and normalize its (x, z) projection.
        /// Return Godot screen coordinates (x right, y down) with forward = (0, -1).
        /// </summary>
        public static (float X, float Y) ScreenDirection(Vec3 world, double yaw)
        {
            Vec3 v = world.RotatedAroundY(-yaw);
            float len = (float)Math.Sqrt(v.X * v.X + v.Z * v.Z);
            return len == 0f ? (0f, 0f) : (v.X / len, v.Z / len);
        }

        /// <summary>Geometry of one arrow (_draw_arrows) for a layer with the given pixel dimensions.</summary>
        public static bool TryArrow(Impact impact, double yaw, float width, float height, out Arrow arrow)
        {
            arrow = default;
            var (dx, dy) = ScreenDirection(impact.Direction, yaw);
            if (Math.Abs(dx) < 1e-5f && Math.Abs(dy) < 1e-5f) return false;
            float hx = width * 0.5f, hy = height * 0.5f;
            float radius = Math.Min((hx - 84f) / Math.Max(0.001f, Math.Abs(dx)), (hy - 95f) / Math.Max(0.001f, Math.Abs(dy)));
            float tipX = hx + dx * radius, tipY = hy + dy * radius;
            float sx = dy, sy = -dx; // Godot orthogonal() gives (y, -x).
            float k = (float)(0.76 + 0.35 * impact.Strength);
            float fade = (float)Smoothstep(0.0, 0.48, impact.Time);
            arrow = new Arrow
            {
                Tip = (tipX, tipY), Direction = (dx, dy), Scale = k, Fade = fade,
                Left = (tipX - dx * 25f * k + sx * 47f * k, tipY - dy * 25f * k + sy * 47f * k),
                Right = (tipX - dx * 25f * k - sx * 47f * k, tipY - dy * 25f * k - sy * 47f * k),
                Dot = (tipX - dx * 20f * k, tipY - dy * 20f * k),
                DotRadius = 4f * k,
                OuterWidth = 14f * k,
                InnerWidth = 9f * k,
                OuterAlpha = fade * 0.86f,
                InnerAlpha = fade,
            };
            return true;
        }

        public struct Arrow
        {
            public (float X, float Y) Tip, Direction, Left, Right, Dot;
            public float Scale, Fade, DotRadius, OuterWidth, InnerWidth, OuterAlpha, InnerAlpha;
        }

        static double Lerp(double a, double b, double t) => a + (b - a) * t;

        static double Smoothstep(double from, double to, double x)
        {
            if (from == to) return x < from ? 0.0 : 1.0;
            double t = Math.Clamp((x - from) / (to - from), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }
    }
}
