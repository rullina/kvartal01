using System;

namespace Kvartal.Story.Yarik
{
    /// <summary>Крышка люка, к которой привязано вздрагивание (hatch.lid_pivot.rotation.z).</summary>
    public interface ILidPivot
    {
        float RotationZ { get; set; }
    }

    /// <summary>Информация о попадании (Ballistics.bullet_hit).</summary>
    public readonly struct BulletHit
    {
        public readonly Vec3 Position;
        public BulletHit(Vec3 position) { Position = position; }
    }

    /// <summary>
    /// Порт scripts/yarik/yarik_lid.gd: крышка люка как щит. Пули вертолёта по ней звенят, крышка вздрагивает.
    /// Дырку и искры рисует Ballistics (поэтому <see cref="OnBulletHit"/> возвращает false).
    /// </summary>
    public sealed class LidShield
    {
        public const string Surface = "metal";

        readonly ILidPivot _pivot;
        readonly ISfx _sfx;
        float _kick;
        float _base;
        Vec3 _fallback;

        public int Hits { get; private set; }
        public event Action<BulletHit> Struck;

        public LidShield(ILidPivot pivot, ISfx sfx, Vec3 position)
        {
            _pivot = pivot; _sfx = sfx; _fallback = position;
        }

        public float Kick => _kick;

        /// <summary>Попадание пули. false: дырку и искры рисует Ballistics.</summary>
        public bool OnBulletHit(BulletHit info)
        {
            if (_pivot == null) return false;
            Hits++;
            Struck?.Invoke(info);
            if (_kick < 0.001f) _base = _pivot.RotationZ;
            _kick = Math.Min(_kick + 0.9f, 1.6f);
            _sfx?.Play("metal", -8.0f, info.Position);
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
