using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>
    /// Hatch lid shield MonoBehaviour (<see cref="LidShield"/>) implements <see cref="IBulletTarget"/>
    /// for UnityBulletWorld, forwards hits to <see cref="LidShield.BulletHit"/>
    /// (returning false so Ballistics draws holes and sparks) and shakes in Update.
    /// </summary>
    public sealed class UnityLidShieldBehaviour : MonoBehaviour, IBulletTarget
    {
        LidShield _shield;

        public LidShield Shield => _shield;
        public string Surface => LidShield.Surface;

        public void Bind(Transform lidPivot, ISfxService sfx)
        {
            var pivot = new UnityLidPivot(lidPivot != null ? lidPivot : transform);
            _shield = new LidShield(pivot, sfx, YarikAxes.ToStory(transform.position));
        }

        /// <summary>Direct <see cref="IBulletTarget"/> contract. Coordinates in info already use Godot/Contracts axes.</summary>
        public bool BulletHit(BulletHitInfo info)
        {
            if (_shield == null || info == null) return false;
            return _shield.BulletHit(info);
        }

        public bool OnBulletHit(Vector3 unityHitPosition)
        {
            if (_shield == null) return false;
            return _shield.BulletHit(new BulletHitInfo { Position = YarikAxes.ToStory(unityHitPosition) });
        }

        public void Step(float deltaTime, double timeMs)
        {
            _shield?.Tick(deltaTime, timeMs);
        }

        void Update() => Step(Time.deltaTime, Time.timeAsDouble * 1000.0);
    }
}
