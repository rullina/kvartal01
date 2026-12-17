using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>
    /// MonoBehaviour крышки-щита люка (<see cref="LidShield"/>): реализует <see cref="IBulletTarget"/>
    /// для прямой стыковки с UnityBulletWorld, переводит попадания пуль в <see cref="LidShield.OnBulletHit"/>
    /// (возвращает false, чтобы Ballistics рисовал дырки и искры) и дрожит в Update.
    /// </summary>
    public sealed class UnityLidShieldBehaviour : MonoBehaviour, IBulletTarget
    {
        LidShield _shield;

        public LidShield Shield => _shield;
        public string Surface => LidShield.Surface;

        public void Bind(Transform lidPivot, ISfx sfx)
        {
            var pivot = new UnityLidPivot(lidPivot != null ? lidPivot : transform);
            _shield = new LidShield(pivot, sfx, YarikAxes.ToStory(transform.position));
        }

        /// <summary>Прямой контракт <see cref="IBulletTarget"/> (координаты в info уже в осях Godot/Contracts).</summary>
        public bool BulletHit(BulletHitInfo info)
        {
            if (_shield == null || info == null) return false;
            var pos = new Kvartal.Story.Vec3((float)info.Position.X, (float)info.Position.Y, (float)info.Position.Z);
            return _shield.OnBulletHit(new BulletHit(pos));
        }

        public bool OnBulletHit(Vector3 unityHitPosition)
        {
            if (_shield == null) return false;
            return _shield.OnBulletHit(new BulletHit(YarikAxes.ToStory(unityHitPosition)));
        }

        public void Step(float deltaTime, double timeMs)
        {
            _shield?.Tick(deltaTime, timeMs);
        }

        void Update() => Step(Time.deltaTime, Time.timeAsDouble * 1000.0);
    }
}
