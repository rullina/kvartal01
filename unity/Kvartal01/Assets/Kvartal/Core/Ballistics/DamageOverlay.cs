using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>Накопитель красной вспышки HUD (hurt в hud.gd): +0.25+урон/48, не больше 1, спадает 1.4 в секунду.</summary>
    public sealed class HurtMeter
    {
        public double Value { get; private set; }

        public void Add(double amount) => Value = Math.Min(1.0, Value + 0.25 + amount / 48.0);

        public void Tick(double dt) => Value = Math.Max(0.0, Value - dt * 1.4);

        public void Reset() => Value = 0.0;
    }

    /// <summary>
    /// Логика красного края и стрелок урона (scripts/core/damage.gd). Рисует и играет uGUI-слой в Unity (U-13):
    /// отсюда он берёт, какие стрелки показать, насколько красный край и когда ударить пульс.
    /// Шейдер damage.gdshader и сам синтез звука сердца в этот порт не входят.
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

        /// <summary>Пора сыграть удар сердца: громкость в дБ. Подписчик запускает звук.</summary>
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

        /// <summary>Игрок получил урон amount с направлением from (PlayerHealth.HitDirection).</summary>
        public void OnHit(double amount, Vec3 from)
        {
            if (!from.IsFinite || from.LengthSquared < 0.0001f) return;
            for (int i = impacts.Count - 1; i >= 0; i--)
                if (from.Dot(impacts[i].Direction) > 0.93) impacts.RemoveAt(i);
            if (impacts.Count == MaxImpacts) impacts.RemoveAt(0);
            impacts.Add(new Impact { Direction = from, Time = Fade, Strength = Math.Clamp(amount / 35.0, 0.0, 1.0) });
        }

        /// <summary>
        /// Кадр интерфейса. dt в секундах реального времени (при замедлении делится на timeScale),
        /// hurt — HurtMeter.Value, hp — здоровье игрока, visible — виден ли игрок и слой в дереве.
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
        /// Направление удара на экране: мировой вектор, повёрнутый на -yaw, берётся по осям (x, z) и нормируется.
        /// Результат (x вправо, y вниз) в экранных осях Godot: вперёд = (0, -1).
        /// </summary>
        public static (float X, float Y) ScreenDirection(Vec3 world, double yaw)
        {
            Vec3 v = world.RotatedAroundY(-yaw);
            float len = (float)Math.Sqrt(v.X * v.X + v.Z * v.Z);
            return len == 0f ? (0f, 0f) : (v.X / len, v.Z / len);
        }

        /// <summary>Геометрия одной стрелки (_draw_arrows) для слоя размера size пикселей.</summary>
        public static bool TryArrow(Impact impact, double yaw, float width, float height, out Arrow arrow)
        {
            arrow = default;
            var (dx, dy) = ScreenDirection(impact.Direction, yaw);
            if (Math.Abs(dx) < 1e-5f && Math.Abs(dy) < 1e-5f) return false;
            float hx = width * 0.5f, hy = height * 0.5f;
            float radius = Math.Min((hx - 84f) / Math.Max(0.001f, Math.Abs(dx)), (hy - 95f) / Math.Max(0.001f, Math.Abs(dy)));
            float tipX = hx + dx * radius, tipY = hy + dy * radius;
            float sx = dy, sy = -dx; // orthogonal() в Godot: (y, -x)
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
