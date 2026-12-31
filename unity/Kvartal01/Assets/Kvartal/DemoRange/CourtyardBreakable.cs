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
        StationFixture stand;
        MarkedSection section;
        GameObject lower, upper, cracks;
        Rigidbody body;
        Material finish;
        Vector3 start;
        Quaternion rotation;

        public bool IsAlive => stand?.State.IsAlive ?? (section != null && section.IsAlive);
        public double Health => stand?.State.Health ?? section.Health;
        public SectionStage Stage => stand?.State.Stage ?? section.Stage;
        public int RemainingCells => stand?.State.Grid.Remaining ?? 0;
        bool Active => isActiveAndEnabled && owner && owner.isActiveAndEnabled;

        internal void BindStand(CourtyardDestruction scene, FractureKind kind, Vector3 center,
            Vector3 size, Material material, Material detail, BoxCollider paneBox = null)
        {
            owner = scene;
            body = GetComponent<Rigidbody>();
            start = transform.localPosition;
            rotation = transform.localRotation;
            stand = new StationFixture(this, scene, kind, center, size, material, detail, paneBox);
        }

        void OnDestroy() => stand?.Dispose();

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

        internal void Ram(float mass, float normalSpeed, Vector3 origin, Vector3 point)
        {
            if (stand != null)
            {
                if (Active && IsAlive) stand.Ram(mass, normalSpeed, origin, point);
                return;
            }
            if (!isActiveAndEnabled || !owner || !owner.isActiveAndEnabled ||
                !section.TryRam(mass, normalSpeed, Time.fixedTimeAsDouble, UnityAxes.ToCore(origin), out var hit)) return;
            if (Apply(hit, point, (point - origin).normalized))
                Services.Sfx.Impact(UnityAxes.ToCore(point), SurfaceKinds.Brick);
        }

        public bool BulletHit(BulletHitInfo info)
        {
            if (info == null) return false;
            if (!IsAlive) return true;
            if (stand != null) return Active && stand.Projectile(info);
            var hit = new DamageInfo(info.Damage, DamageKind.Bullet, source: info.Source);
            Vector3 point = UnityAxes.ToUnity(info.Position);
            Vector3 travel = UnityAxes.ToUnity(info.Velocity).normalized;
            if (!Apply(hit, point, travel)) return false;
            // Keep the shared impact sound, without leaving a stationary decal in a breach.
            Kvartal.DemoPistol.D1Impact.PlayContact(info, section.IsProp ? SurfaceKinds.Wood : SurfaceKinds.Brick);
            return true;
        }

        public void TakeDamage(in DamageInfo damage)
        {
            if (stand != null)
            {
                if (Active && IsAlive) stand.Damage(damage);
                return;
            }
            Vector3 center = section.IsProp ? transform.position :
                (upper.activeSelf ? upper : lower).transform.position;
            var direction = damage.HasOrigin ? (center - UnityAxes.ToUnity(damage.Origin)).normalized : Vector3.up;
            Apply(damage, center, direction);
        }

        public bool ApplyFire(double amount)
        {
            if (!IsAlive || (stand != null ? stand.State.Kind != FractureKind.Crate : !section.IsProp)) return false;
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
                if (body && !IsAlive)
                    owner.Chips.Splinter(GetComponent<BoxCollider>(), body.linearVelocity, direction, finish);
                else
                    owner.Chips.Burst(point, direction, finish, false);
                lower.SetActive(IsAlive);
            }
            if (section.IsProp) owner.NotifyProp(this, damage);
            return true;
        }

        internal void Restore()
        {
            if (stand != null)
            {
                stand.Reset();
                if (body) gameObject.SetActive(true);
            }
            else
            {
                section.Reset();
                lower.SetActive(true);
                if (upper) upper.SetActive(true);
                cracks.SetActive(false);
            }
            if (!body) return;
            transform.SetLocalPositionAndRotation(start, rotation);
            body.position = transform.position;
            body.rotation = transform.rotation;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
        }
    }
}
