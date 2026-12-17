using System;
using System.Numerics;

namespace Kvartal.Core.Player
{
    /// <summary>Обзор, зум, FOV и тряска камеры от урона (scripts/player.gd). Высоту глаз даёт PlayerLocomotion.</summary>
    public sealed class PlayerView
    {
        public const double MouseSens = 0.00212;
        public const double MinPitch = -1.46;
        public const double MaxPitch = 1.43;
        public const double ArrowYawRate = 1.54;
        public const double ArrowPitchRate = 1.25;
        public const double BaseVerticalFov = 62.0;
        public const double ZoomFovDrop = 22.0;
        public const float MaxHurtKick = 0.048f;

        private double hurtKick;
        private double hurtTime;

        public double Yaw { get; set; }
        public double Pitch { get; set; }
        /// <summary>0 — от бедра, 1 — прицел.</summary>
        public double Zoom { get; private set; }
        public double HurtKick => hurtKick;

        /// <summary>
        /// Угол обзора текущего оружия по значению зума (view_angle(zoom)); null — оружия нет.
        /// </summary>
        public Func<double, double> WeaponViewAngle { get; set; }

        /// <summary>Масштаб чувствительности и стрелок от текущего зума (view_scale).</summary>
        public double ViewScale()
        {
            if (WeaponViewAngle == null)
                return 1.0;
            return Math.Tan(Deg2Rad(WeaponViewAngle(Zoom) * 0.5)) / Math.Tan(Deg2Rad(31.0));
        }

        /// <summary>Мышь: screenRelative в пикселях, factor — Settings.MouseFactor (X, Y с инверсией).</summary>
        public void MouseLook(Vector2 screenRelative, Vector2 factor)
        {
            double scale = ViewScale();
            double mx = screenRelative.X * factor.X * MouseSens * scale;
            double my = screenRelative.Y * factor.Y * MouseSens * scale;
            Yaw -= mx;
            Pitch = Math.Clamp(Pitch - my, MinPitch, MaxPitch);
        }

        /// <summary>
        /// Обзор стрелками и сглаживание зума. realDelta — реальный шаг; порядок как в Godot:
        /// стрелки используют зум прошлого такта.
        /// </summary>
        public void Tick(double realDelta, bool controlsEnabled, bool aimHeld, bool left, bool right, bool up, bool down)
        {
            double turn = controlsEnabled ? realDelta * ViewScale() : 0.0;
            Yaw += ((left ? 1.0 : 0.0) - (right ? 1.0 : 0.0)) * turn * ArrowYawRate;
            Pitch = Math.Clamp(Pitch + ((up ? 1.0 : 0.0) - (down ? 1.0 : 0.0)) * turn * ArrowPitchRate, MinPitch, MaxPitch);
            bool wantAim = aimHeld && WeaponViewAngle != null && controlsEnabled;
            double rate = wantAim ? 6.6 : 10.0;
            Zoom += ((wantAim ? 1.0 : 0.0) - Zoom) * (1.0 - Math.Exp(-realDelta * rate));
        }

        /// <summary>Урон: kick камеры (только при включённой тряске).</summary>
        public void Hurt(double amount, bool shake)
        {
            if (!shake)
                return;
            hurtKick = Math.Min(MaxHurtKick, hurtKick + 0.009 + Math.Min(amount, 40.0) * 0.0009);
            hurtTime = 0.0;
        }

        /// <summary>Тряска от взрыва; Godot добавляет её без обнуления фазы. closeness = 1 − d/(2r), обрезается в 0…1.</summary>
        public void BlastShake(double distance, double radius, bool shake)
        {
            if (!shake)
                return;
            double k = Math.Clamp(1.0 - distance / (radius * 2.0), 0.0, 1.0);
            hurtKick = Math.Min(MaxHurtKick, hurtKick + 0.02 * k);
        }

        /// <summary>Кадровое обновление (_process): угасание тряски в реальном времени. Возвращает вращение камеры (pitch, yaw отдельно у головы).</summary>
        public Vector3 CameraRotation(double realDelta, bool shake, Vector2 weaponKick)
        {
            hurtTime += realDelta;
            hurtKick = shake ? hurtKick * Math.Exp(-13.0 * realDelta) : 0.0;
            double pitchKick = hurtKick * Math.Cos(hurtTime * 39.0);
            double rollKick = hurtKick * 0.65 * Math.Sin(hurtTime * 54.0);
            return new Vector3((float)(Pitch + weaponKick.X + pitchKick), 0, (float)(weaponKick.Y + rollKick));
        }

        /// <summary>Вертикальный FOV камеры в градусах; horizontalFov — настройка Fov (94°).</summary>
        public double VerticalFov(double horizontalFov, double aspect)
        {
            double original = WeaponViewAngle != null ? WeaponViewAngle(Zoom) : BaseVerticalFov - ZoomFovDrop * Zoom;
            return VerticalFov(horizontalFov, aspect, original);
        }

        public static double VerticalFov(double horizontalFov, double aspect, double original)
        {
            double scale = Math.Tan(Deg2Rad(original * 0.5)) / Math.Tan(Deg2Rad(31.0));
            return Rad2Deg(2.0 * Math.Atan(Math.Tan(Deg2Rad(horizontalFov * 0.5)) * scale / Math.Max(aspect, 0.01)));
        }

        /// <summary>Поворот на точку (катсцены): d — вектор от камеры к точке.</summary>
        public void LookAt(Vector3 d)
        {
            Yaw = Math.Atan2(-d.X, -d.Z);
            Pitch = Math.Atan2(d.Y, new Vector2(d.X, d.Z).Length());
        }

        public void ResetLook(double yaw, double pitch)
        {
            Yaw = yaw;
            Pitch = pitch;
        }

        private static double Deg2Rad(double d) => d * Math.PI / 180.0;
        private static double Rad2Deg(double r) => r * 180.0 / Math.PI;
    }

    /// <summary>Здоровье игрока (scripts/player.gd::damage, apply_blast, bullet_hit).</summary>
    public sealed class PlayerHealth
    {
        public const double MaxHp = 100.0;

        public double Hp { get; private set; } = MaxHp;
        public bool IsDowned { get; private set; }
        public bool Invulnerable { get; set; }
        public Vector3 HitDirection { get; private set; }

        /// <summary>Возвращает фактически снятый урон (0 — игнорирован).</summary>
        public double Damage(double amount, Vector3? origin, Vector3 position, PlayerView view, bool shake, out bool becameDowned)
        {
            becameDowned = false;
            if (Invulnerable || IsDowned || amount <= 0.0)
                return 0;
            amount = Math.Min(Hp, amount);
            Hp -= amount;
            HitDirection = Vector3.Zero;
            if (origin.HasValue && IsFinite(origin.Value))
            {
                Vector3 d = origin.Value - position;
                if (d.LengthSquared() > 0)
                    HitDirection = Vector3.Normalize(d);
            }
            view?.Hurt(amount, shake);
            if (Hp <= 0.0)
            {
                IsDowned = true;
                becameDowned = true;
            }
            return amount;
        }

        /// <summary>Ударная волна: 35·power·(1−d/r), r = 9,5·max(power, 0,1), от точки на метр выше ног.</summary>
        public double Blast(Vector3 position, Vector3 blastPoint, double power, PlayerView view, bool shake, out bool becameDowned)
        {
            double r = 9.5 * Math.Max(power, 0.1);
            double d = Vector3.Distance(position + new Vector3(0, 1.0f, 0), blastPoint);
            double dealt = 0;
            becameDowned = false;
            if (d < r)
                dealt = Damage(Math.Round(35.0 * power * (1.0 - d / r), MidpointRounding.AwayFromZero), blastPoint, position, view, shake, out becameDowned);
            view?.BlastShake(d, r, shake);
            return dealt;
        }

        /// <summary>
        /// Исход пули (bullet_hit). Источники rifle/mg/yarik игрока не ранят; в присяде и лёжа пули выше головы пролетают мимо
        /// (в обоих случаях Godot возвращает true — пуля обработана). Hit — нужно вызвать Damage(damage, position − velocity).
        /// </summary>
        public static BulletOutcome ClassifyBullet(string source, double bulletY, double feetY, double crouch, double prone)
        {
            if (source == "rifle" || source == "mg" || source == "yarik")
                return BulletOutcome.Ignored;
            double headY = feetY + 1.75 - 0.58 * crouch - (1.75 - 0.5) * prone;
            return bulletY > headY ? BulletOutcome.Missed : BulletOutcome.Hit;
        }

        private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
    }

    public enum BulletOutcome
    {
        Ignored,
        Missed,
        Hit
    }
}
