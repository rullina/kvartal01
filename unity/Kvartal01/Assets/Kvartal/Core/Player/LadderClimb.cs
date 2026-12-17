using System;
using System.Numerics;

namespace Kvartal.Core.Player
{
    /// <summary>Зона пожарной лестницы (группа "ladder", метаданные bottom/top/exit/facing).</summary>
    public readonly struct LadderZone
    {
        public Vector3 Bottom { get; }
        public Vector3 Top { get; }
        public Vector3 Exit { get; }
        /// <summary>Куда смотрит лестница; по умолчанию Godot Vector3.FORWARD = (0, 0, -1).</summary>
        public Vector3 Facing { get; }

        public LadderZone(Vector3 bottom, Vector3 top, Vector3 exit, Vector3? facing = null)
        {
            Bottom = bottom;
            Top = top;
            Exit = exit;
            Facing = facing ?? new Vector3(0, 0, -1);
        }
    }

    public readonly struct LadderStepResult
    {
        /// <summary>true — лестница забрала управление, обычное движение в этом такте пропускается.</summary>
        public bool Handled { get; }
        public Vector3 Position { get; }
        public bool RungSound { get; }

        public LadderStepResult(bool handled, Vector3 position, bool rungSound)
        {
            Handled = handled;
            Position = position;
            RungSound = rungSound;
        }
    }

    /// <summary>Лазание (scripts/player.gd::_ladder_step): W вверх, S вниз, наверху — плавный выход на крышу.</summary>
    public sealed class LadderClimb
    {
        public const double ClimbSpeed = 2.3;
        public const double ExitDuration = 0.55;
        public const double RungInterval = 0.61;

        private double exitTime = -1;
        private Vector3 exitFrom;
        private LadderZone? zone;

        public bool Climbing { get; private set; }
        public bool Exiting => exitTime >= 0;
        public LadderZone? Zone => zone;
        /// <summary>Накопленный «шаг» покачивания (в Godot — общее поле steps игрока).</summary>
        public double Steps { get; set; }
        /// <summary>Накопитель шагов (walk_acc).</summary>
        public double WalkAcc { get; set; }
        /// <summary>Скорость игрока после этого такта лестницы: ноль (в Godot velocity = ZERO).</summary>
        public bool ZeroVelocity { get; private set; }

        public void Reset()
        {
            Climbing = false;
            zone = null;
            exitTime = -1;
        }

        public LadderStepResult Tick(double gameDelta, Vector3 position, double yaw, bool controlsEnabled,
            bool up, bool down, LadderZone? overlapping)
        {
            ZeroVelocity = false;
            if (exitTime >= 0)
            {
                exitTime += gameDelta / ExitDuration;
                Vector3 exit = zone.Value.Exit;
                double k = SmoothStep(Math.Min(exitTime, 1.0));
                Vector3 p = Vector3.Lerp(exitFrom, exit, (float)k) + new Vector3(0, (float)(Math.Sin(k * Math.PI) * 0.35), 0);
                if (exitTime >= 1.0)
                {
                    exitTime = -1;
                    Climbing = false;
                    ZeroVelocity = true;
                }
                return new LadderStepResult(true, p, false);
            }

            zone = overlapping;
            if (zone == null || !controlsEnabled)
            {
                Climbing = false;
                return new LadderStepResult(false, position, false);
            }

            LadderZone ladder = zone.Value;
            if (!Climbing)
            {
                var look = new Vector3((float)-Math.Sin(yaw), 0, (float)-Math.Cos(yaw));
                if (up && Vector3.Dot(look, ladder.Facing) > 0.3f)
                    Climbing = true;
                else
                    return new LadderStepResult(false, position, false);
            }

            double dir = (up ? 1.0 : 0.0) - (down ? 1.0 : 0.0);
            double y = Math.Clamp(position.Y + dir * ClimbSpeed * gameDelta, ladder.Bottom.Y, ladder.Top.Y);
            var from = new Vector3(ladder.Bottom.X, 0, ladder.Bottom.Z);
            var to = new Vector3(ladder.Top.X, 0, ladder.Top.Z);
            Vector3 hp = Vector3.Lerp(from, to, 0.35f);
            var next = new Vector3(Lerp(position.X, hp.X, 0.2f), (float)y, Lerp(position.Z, hp.Z, 0.2f));
            ZeroVelocity = true;
            bool rung = false;
            if (dir != 0.0)
            {
                Steps += gameDelta * 6.0;
                WalkAcc += gameDelta * 2.3;
                if (WalkAcc > RungInterval)
                {
                    WalkAcc = 0.0;
                    rung = true;
                }
            }

            if (y >= ladder.Top.Y - 0.01 && up)
            {
                exitTime = 0.0;
                exitFrom = next;
            }
            else if (y <= ladder.Bottom.Y + 0.01 && down)
            {
                Climbing = false;
            }
            return new LadderStepResult(true, next, rung);
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static double SmoothStep(double x) => x * x * (3.0 - 2.0 * x);
    }
}
