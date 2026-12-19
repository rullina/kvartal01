using System;
using Kvartal.Contracts;

namespace Kvartal.Story.Yarik
{
    /// <summary>Крышка люка, к которой привязано вздрагивание (hatch.lid_pivot.rotation.z).</summary>
    public interface ILidPivot
    {
        float RotationZ { get; set; }
    }

    /// <summary>
    /// Порт scripts/yarik/yarik_lid.gd: крышка люка как щит. Пули вертолёта по ней звенят, крышка вздрагивает.
    /// Дырку и искры рисует Ballistics (поэтому <see cref="BulletHit"/> возвращает false).
    /// Реализует общие контракты <see cref="IBulletTarget"/> и <see cref="ISurface"/> из Kvartal.Contracts.
    /// </summary>
    public sealed class LidShield : IBulletTarget, ISurface
    {
        public const string Surface = SurfaceKinds.Metal;

        readonly ILidPivot _pivot;
        readonly ISfxService _sfx;
        float _kick;
        float _base;
        Vec3 _fallback;

        public string SurfaceMeta => Surface;
        public bool IsVehicle => false;

        public int Hits { get; private set; }
        public event Action<BulletHitInfo> Struck;

        public LidShield(ILidPivot pivot, ISfxService sfx, Vec3 position)
        {
            _pivot = pivot; _sfx = sfx; _fallback = position;
        }

        public float Kick => _kick;

        /// <summary>Попадание пули (IBulletTarget). false: дырку и искры рисует Ballistics.</summary>
        public bool BulletHit(BulletHitInfo info)
        {
            if (_pivot == null) return false;
            var hit = info ?? new BulletHitInfo { Position = _fallback };
            Hits++;
            Struck?.Invoke(hit);
            if (_kick < 0.001f) _base = _pivot.RotationZ;
            _kick = Math.Min(_kick + 0.9f, 1.6f);
            _sfx?.PlayAt(Surface, hit.Position, -8.0f);
            return false;
        }

        /// <summary>Каждый кадр. timeMs — Time.get_ticks_msec(): фаза дрожания.</summary>
        public void Tick(float dt, double timeMs)
        {
            if (_pivot == null || _kick <= 0f) return;
            _kick = Math.Max(0f, _kick - dt * 5.0f);
            _pivot.RotationZ = _base + 0.025f * _kick * (float)Math.Sin(timeMs * 0.06);
            if (_kick <= 0f) _pivot.RotationZ = _base;
        }
    }
}
