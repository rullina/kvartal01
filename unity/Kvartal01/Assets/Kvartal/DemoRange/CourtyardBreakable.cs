using Kvartal.Contracts;
using UnityEngine;
using MarkedSection = Kvartal.School.Destruction.MarkedSection;
using SectionStage = Kvartal.School.Destruction.SectionStage;

namespace Kvartal.DemoRange
{
    [DisallowMultipleComponent]
    public sealed class CourtyardBreakable : MonoBehaviour, IBulletTarget, IDamageable, IFlammable
    {
        CourtyardDestruction owner;
        MarkedSection section;
        GameObject lower, upper, cracks;
        Rigidbody body;
        Material finish;
        Vector3 start;
        Quaternion rotation;

        public bool IsAlive => section != null && section.IsAlive;
        public double Health => section.Health;
        public SectionStage Stage => section.Stage;

        internal void Bind(CourtyardDestruction scene, GameObject basePart, GameObject top,
            GameObject damageMarks, Material material)
        {
            owner = scene;
            lower = basePart;
            upper = top;
            cracks = damageMarks;
            finish = material;
            body = GetComponent<Rigidbody>();
            section = new MarkedSection(body != null);
            start = transform.localPosition;
            rotation = transform.localRotation;
            cracks.SetActive(false);
        }

        public bool BulletHit(BulletHitInfo info)
        {
            if (info == null) return false;
            if (!IsAlive) return true;
            var hit = new DamageInfo(info.Damage, DamageKind.Bullet, source: info.Source);
            Vector3 point = UnityAxes.ToUnity(info.Position);
            Vector3 travel = UnityAxes.ToUnity(info.Velocity).normalized;
            if (!Apply(hit, point, travel)) return false;
            // Keep the shared impact sound, without leaving a stationary decal in a breach.
            Services.Sfx.Impact(info.Position, section.IsProp ? SurfaceKinds.Wood : SurfaceKinds.Brick);
            return true;
        }

        public void TakeDamage(in DamageInfo damage)
        {
            Vector3 center = section.IsProp ? transform.position :
                (upper.activeSelf ? upper : lower).transform.position;
            var direction = damage.HasOrigin ? (center - UnityAxes.ToUnity(damage.Origin)).normalized : Vector3.up;
            Apply(damage, center, direction);
        }

        public bool ApplyFire(double amount)
        {
            if (!IsAlive || !section.IsProp) return false;
            TakeDamage(new DamageInfo(amount, DamageKind.Fire, source: "fire"));
            return !IsAlive;
        }

        bool Apply(in DamageInfo damage, Vector3 point, Vector3 direction)
        {
            if (!isActiveAndEnabled || !owner || !owner.isActiveAndEnabled) return false;
            var previous = Stage;
            if (!section.Apply(damage)) return false;
            if (body && IsAlive && damage.Kind != DamageKind.Fire)
                body.AddForceAtPosition(direction * Mathf.Min(4f, (float)damage.Amount * .09f), point, ForceMode.Impulse);

            if (previous != Stage)
            {
                cracks.SetActive(Stage == SectionStage.Cracked || Stage == SectionStage.UpperGone);
                if (upper) upper.SetActive(IsAlive && Stage != SectionStage.UpperGone);
                lower.SetActive(IsAlive);
                owner.Chips.Burst(point, direction, finish, false);
            }
            if (section.IsProp) owner.NotifyProp(this, damage);
            return true;
        }

        internal void Restore()
        {
            section.Reset();
            lower.SetActive(true);
            if (upper) upper.SetActive(true);
            cracks.SetActive(false);
            if (!body) return;
            transform.SetLocalPositionAndRotation(start, rotation);
            body.position = transform.position;
            body.rotation = transform.rotation;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
        }
    }
}
