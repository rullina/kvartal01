using System;
using Kvartal.Contracts;

namespace Kvartal.Story.Yarik
{
    /// <summary>Hatch lid whose rotation drives the shudder (hatch.lid_pivot.rotation.z).</summary>
    public interface ILidPivot
    {
        float RotationZ { get; set; }
    }

    /// <summary>
    /// Port of scripts/yarik/yarik_lid.gd. The hatch lid acts as a shield. Helicopter rounds make it ring and shudder.
    /// Ballistics draws the hole and sparks, so <see cref="BulletHit"/> returns false.
    /// Implements the shared <see cref="IBulletTarget"/> and <see cref="ISurface"/> contracts in Kvartal.Contracts.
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

        /// <summary>Handle a bullet hit (IBulletTarget). Return false so Ballistics draws the hole and sparks.</summary>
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

        /// <summary>Update each frame. timeMs from Time.get_ticks_msec() determines the phase of the shudder.</summary>
        public void Tick(float dt, double timeMs)
        {
            if (_pivot == null || _kick <= 0f) return;
            _kick = Math.Max(0f, _kick - dt * 5.0f);
            _pivot.RotationZ = _base + 0.025f * _kick * (float)Math.Sin(timeMs * 0.06);
            if (_kick <= 0f) _pivot.RotationZ = _base;
        }
    }
}
