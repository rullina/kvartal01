using System;

namespace Kvartal.Story.Yarik
{
    /// <summary>
    /// Trigger discipline from scripts/yarik/yarik_gun.gd: raise the pistol, fire bursts of 2-4, rest, reload.
    /// The engine picks the target, checks line of sight, turns the body and spawns the bullet.
    /// </summary>
    public sealed class YarikGunLogic
    {
        public const double Damage = 36.0;
        public const float BulletSpeed = 330f;
        public const double BulletGravity = 6.0;
        public const double BulletDrag = 0.08;
        public const int Magazine = 8;
        public const float ReloadTime = 1.45f;
        public const float Range = 75f;
        public const float MaxYawError = 0.22f;
        /// <summary>Yaw error allowed while running, when only the wing turns.</summary>
        public const float MaxWingError = 0.9f;

        readonly IRandom _rng;
        float _cooldown, _rest = 0.4f, _reload, _noTarget = 9f;
        int _burst;

        public YarikGunLogic(IRandom rng) { _rng = rng ?? throw new ArgumentNullException(nameof(rng)); }

        public int Ammo { get; private set; } = Magazine;
        public bool Reloading => _reload > 0f;
        /// <summary>Seconds since the last target; large before the first one.</summary>
        public float SinceTarget => _noTarget;
        /// <summary>Wing pose: 0 lowered, 1 stretched out with the pistol.</summary>
        public float ArmAim { get; private set; }
        /// <summary>Barrel elevation above the horizon, radians.</summary>
        public float ArmElevation { get; private set; } = -0.85f;
        /// <summary>Wing turn relative to the body, radians.</summary>
        public float ArmYaw { get; private set; }
        /// <summary>Shots left in the current burst after the last shot.</summary>
        public int BurstLeft => _burst;

        /// <summary>
        /// One physics step. <paramref name="elevation"/> and <paramref name="yawError"/> describe the direction to the
        /// target from the muzzle and the body. Returns true when a bullet leaves the barrel on this step.
        /// </summary>
        public bool Tick(float dt, bool hasTarget, float elevation = 0f, float yawError = 0f, bool bodyTurn = true)
        {
            _cooldown = Math.Max(0f, _cooldown - dt);
            _rest = Math.Max(0f, _rest - dt);
            if (_reload > 0f)
            {
                _reload -= dt;
                ArmElevation = Lerp(ArmElevation, -1.1f, Math.Min(1f, dt * 8f));
                ArmAim = MoveToward(ArmAim, 0.8f, dt * 6f);
                if (_reload <= 0f) Ammo = Magazine;
                return false;
            }
            if (!hasTarget)
            {
                _noTarget += dt;
                _burst = 0;
                ArmElevation = Lerp(ArmElevation, -0.85f, Math.Min(1f, dt * 4f));
                ArmAim = MoveToward(ArmAim, _noTarget < 3f ? 0.55f : 0f, dt * 3f);
                ArmYaw = Lerp(ArmYaw, 0f, Math.Min(1f, dt * 6f));
                return false;
            }
            _noTarget = 0f;
            ArmYaw = Lerp(ArmYaw, Clamp(yawError, -0.9f, 0.9f), 0.5f);
            ArmElevation = Clamp(elevation, -0.9f, 1f);
            ArmAim = MoveToward(ArmAim, 1f, dt * 6f);
            float limit = bodyTurn ? MaxYawError : MaxWingError;
            if (ArmAim < 0.9f || Math.Abs(yawError) > limit || _cooldown > 0f || _rest > 0f) return false;
            if (Ammo <= 0) { _reload = ReloadTime; return false; }
            if (_burst <= 0) _burst = 2 + _rng.NextInt(3);
            Ammo--;
            _burst--;
            if (_burst <= 0) _rest = 0.55f + 0.95f * _rng.NextFloat();
            else _cooldown = 0.2f + 0.16f * _rng.NextFloat();
            return true;
        }

        /// <summary>Angular spread in radians. It grows with distance and in the middle of a burst.</summary>
        public float Sigma(float distance)
        {
            float sigma = 0.011f + distance * 0.00045f;
            return _burst > 0 && _burst < 3 ? sigma * 1.25f : sigma;
        }

        /// <summary>Roughly normal value around zero, as in the Godot original.</summary>
        public float Gauss() => (_rng.NextFloat() + _rng.NextFloat() + _rng.NextFloat() - 1.5f) * 1.6f;

        /// <summary>Metres to aim above the target so that gravity brings the bullet onto it.</summary>
        public static float Drop(float distance)
        {
            float t = distance / BulletSpeed;
            return (float)(0.5 * BulletGravity * t * t);
        }

        static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float MoveToward(float from, float to, float step) =>
            Math.Abs(to - from) <= step ? to : from + Math.Sign(to - from) * step;
    }
}
